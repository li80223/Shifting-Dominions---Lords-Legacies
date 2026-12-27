using System;
using System.Collections.Generic;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>A man on the ground, or getting up, at this moment. Same as Fallen in the contract.</summary>
    public readonly struct FallenNow
    {
        public readonly FallReason Reason;
        /// <summary>Seconds until he starts to get up by himself; while he rises, until he can act again.</summary>
        public readonly float SecondsLeft;
        public readonly bool Rising;
        /// <summary>He may get up early now.</summary>
        public readonly bool MayAct;
        public FallenNow(FallReason reason, float secondsLeft, bool rising, bool mayAct) { Reason = reason; SecondsLeft = secondsLeft; Rising = rising; MayAct = mayAct; }

        // In one number, so that any thread reads it whole and without a lock: milliseconds, then the reason, then the two switches.
        internal long Packed => (long)(Math.Max(0f, Math.Min(99f, SecondsLeft)) * 1000f) << 8 | (long)Reason << 2 | (Rising ? 2L : 0L) | (MayAct ? 1L : 0L);
        internal static FallenNow From(long packed) => new FallenNow((FallReason)(int)(packed >> 2 & 63), (packed >> 8) / 1000f, (packed & 2) != 0, (packed & 1) != 0);
    }

    // How a man lies, gets up (early, if he may) and stands again. The game shows fall and rise as one animation; see HoldDown.
    public partial class InjuryLogic
    {
        private readonly Dictionary<int, bool> _isRise = new Dictionary<int, bool>();

        /// <summary>Safe on any thread; the default value for a man who isn't down.</summary>
        public static FallenNow FallenOf(int agent) => Soldiers.TryGet(agent, out Soldier soldier) && !soldier.Gone ? soldier.Fallen : default;

        /// <summary>Makes a standing man fall without a wound, and we decide how long he lies.</summary>
        public static bool TryBringDown(int victimAgent, int byAgent, FallReason reason) =>
            (reason == FallReason.Pushed || reason == FallReason.Thrown) && TryKnockDown(victimAgent, byAgent, Tuning.FallenPushSeconds, reason);

        /// <summary>He gets up before his time. False, and nothing happens, when he can't. Main thread only.</summary>
        public static bool TryRise(int agent)
        {
            try
            {
                if (Mission.Current?.GetMissionBehavior<InjuryLogic>() is InjuryLogic logic && Soldiers.TryGet(agent, out Soldier soldier) && !soldier.Gone && soldier.Agent.IsActive() && logic.MayRise(soldier))
                {
                    Injuries before = soldier.Body.Injuries;
                    if (!soldier.Body.RiseEarly()) return false;
                    logic.Update(soldier, before);
                    logic.Show(soldier);
                    return true;
                }
            }
            catch (Exception e) { HitLog.Error(e); }
            return false;
        }

        /// <summary>He lies still, and nobody holds him down.</summary>
        private bool MayRise(Soldier soldier) => soldier.Body.Choices && soldier.Slowed && soldier.Body.Phase == Phase.KnockedDown && !soldier.IsPinned();

        /// <summary>Each tick, for everyone something has happened to.</summary>
        private void Falls(Soldier soldier, float dt)
        {
            BodyState body = soldier.Body;
            Injuries before = body.Injuries;
            if (soldier.Held) soldier.IsPinned();
            body.Lie(dt);
            if (soldier.Held)
            {
                soldier.DownFor += dt;
                if (body.IsHelpless) HoldDown(soldier.Agent, soldier); else Update(soldier, before);
            }
            if (soldier.Rising) Rises(soldier, dt);
            if (soldier.Held || soldier.Rising || soldier.Fallen.Reason != FallReason.None) Show(soldier);
        }

        private void Show(Soldier soldier) => soldier.Fallen =
            soldier.Held ? new FallenNow(soldier.IsPinned() ? FallReason.Helpless : soldier.Body.Why, soldier.Body.LiesFor, false, MayRise(soldier))
            : soldier.Rising ? new FallenNow(soldier.FellBy, soldier.RiseLeft, true, false) : default;

        /// <summary>His time is up, or he won't wait for it.</summary>
        private void StartsToRise(Agent agent, Soldier soldier)
        {
            soldier.RisingFor = 0f; soldier.Jump = null; soldier.Note = null;
            soldier.Rising = IsRising(agent);
            if (!soldier.Rising) { Stood(soldier, "was on his feet already"); return; }
            // A thrown rider needs no jump: he lay at the end of one part of his fall, and the next is getting up.
            if (soldier.Body.RisesEarly && IsFalling(agent) && Tuning.RiseFrom > Tuning.LyingAt && agent.GetCurrentActionProgress(0) < Tuning.RiseFrom)
            {
                agent.SetCurrentActionProgress(0, Tuning.RiseFrom);
                soldier.Jump = Tuning.RiseFrom;
            }
            soldier.RiseLeft = soldier.RiseTakes = RiseLeft(agent);
        }

        private void Rises(Soldier soldier, float dt)
        {
            Agent agent = soldier.Agent;
            soldier.RisingFor += dt;
            if (!IsRising(agent)) { Stood(soldier, "by the game"); return; }
            soldier.RiseLeft = RiseLeft(agent);
            if (soldier.Jump is float to)
            {
                // Whether it took or not, the animation runs at its normal speed again, so he gets up either way.
                bool took = agent.GetCurrentActionProgress(0) >= to - 0.05f;
                soldier.Note = took ? ", the jump took" : ", the jump didn't take";
                soldier.Jump = null;
                soldier.RiseTakes = soldier.RisingFor + soldier.RiseLeft;
            }
            if (soldier.RisingFor < soldier.RiseTakes + Tuning.RiseGrace) return;
            // Longer than it can take: nobody stays stuck in it. As before for a man without the choices, whom the game lets go by itself.
            if (soldier.Body.Choices) agent.SetActionChannel(0, ActionIndexCache.act_none, true);
            Stood(soldier, soldier.Body.Choices ? "we ended the animation" : "still in the animation");
        }

        private void Stood(Soldier soldier, string how)
        {
            bool early = soldier.Body.RisesEarly;
            soldier.Rising = false; soldier.RiseLeft = 0f;
            soldier.Body.Stands();
            HitLog.Man("stands", null, soldier.Agent, FormattableString.Invariant(
                $"{soldier.FellBy}: lay {soldier.DownFor:0.00} s, rose {soldier.RisingFor:0.00} s ({soldier.RiseTakes:0.00} expected){(early ? ", early" : "")}{soldier.Note}, {how}, {(soldier.Agent.Position - soldier.FellAt).Length:0.00} m from where he fell"));
        }

        /// <summary>From the animation itself, so it is right again at each tick. The game has a method for an animation with its sequel, but that one never ends when a sequel leads back.</summary>
        private float RiseLeft(Agent agent)
        {
            ActionIndexCache action = agent.GetCurrentAction(0);
            MBActionSet set = agent.ActionSet;
            float whole = MBActionSet.GetActionAnimationDuration(set, in action), left = whole * (1f - agent.GetCurrentActionProgress(0));
            // A man on foot has one sequel at most, a rider up to four. Never more, so a circle can't catch us.
            ActionIndexCache last = action;
            for (int i = 0; i < 4; i++)
            {
                ActionIndexCache next = MBActionSet.GetActionAnimationContinueToAction(set, in last);
                if (next.Index < 0 || next.Index == last.Index || next.Index == action.Index || next == ActionIndexCache.act_none || !IsFall(next)) break;
                left += Math.Max(0f, MBActionSet.GetActionAnimationDuration(set, in next));
                last = next;
            }
            return whole > 0f && left >= 0f && left < 10f ? left : Tuning.RiseSeconds;
        }

        /// <summary>In one of the game's falls, on foot or off a horse, which all end with getting up.</summary>
        private bool IsRising(Agent agent) => IsFall(agent.GetCurrentAction(0));

        private bool IsFall(ActionIndexCache action)
        {
            if (!_isRise.TryGetValue(action.Index, out bool rise))
            {
                string name = action.GetName();
                _isRise[action.Index] = rise = name != null && (name.StartsWith("act_strike_fall_", StringComparison.Ordinal) || name.StartsWith(RiderFall, StringComparison.Ordinal));
            }
            return rise;
        }

        private const string RiderFall = "act_rider_only_fall_";
        private readonly Dictionary<int, bool> _riderLies = new Dictionary<int, bool>();

        /// <summary>
        /// The second part of a thrown rider's fall, after which he gets up. In the heavy fall more parts follow and we don't know in which of them he lies, so
        /// nothing holds him there: he gets up as the game does it.
        /// </summary>
        private bool RiderLies(Agent agent)
        {
            ActionIndexCache action = agent.GetCurrentAction(0);
            if (!_riderLies.TryGetValue(action.Index, out bool lies))
            {
                string name = action.GetName();
                _riderLies[action.Index] = lies = name != null && name.StartsWith(RiderFall, StringComparison.Ordinal) && name.EndsWith("_continue", StringComparison.Ordinal) && !name.Contains("_heavy");
            }
            return lies;
        }
    }
}
