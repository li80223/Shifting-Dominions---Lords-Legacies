using System;
using System.Collections.Concurrent;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using Flags = TaleWorlds.MountAndBlade.Agent.MovementControlFlag;

namespace OverhaulCombat
{
    /// <summary>What the player sees of the contest he is in, from his side.</summary>
    public struct ContestSight
    {
        public bool Mounted, OnTop, Falling, CanWrench, Armed;
        public Tier Own, His;
        /// <summary>-1 to 1, above 0 it is his. See Contest.OnMeter for the meter.</summary>
        public float Control;
        /// <summary>The breath, 0 to 1, of the one on top.</summary>
        public float Breath;
        /// <summary>Directions, see Dial: where the other pulls away to, where the player follows, where he pulls away to.</summary>
        public int ToFollow, Track, Escape;
        public CloseBlow Slash, Stab;
    }

    /// <summary>The newer hold (Rules/Contest.cs) in the battle. The reach and the closing hands are the same as in the older one.</summary>
    public static partial class Grappling
    {
        /// <summary>Everyone in such a hold: he changes no weapon meanwhile. Read by the engine's threads.</summary>
        private static readonly ConcurrentDictionary<int, bool> Contested = new ConcurrentDictionary<int, bool>();
        private static readonly MouseDial Mouse = new MouseDial();

        /// <summary>This man is in the newer hold; the player's mouse and WASD then belong to it.</summary>
        public static bool InContest(int agent) => Contested.ContainsKey(agent);

        private static void BeginContest(Pair pair, float now)
        {
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            pair.Contest = new Contest(Describe(a), KindOf(a), pair.Rules.BreathOf(true), Describe(b), KindOf(b), pair.Rules.BreathOf(false), now);
            Contested[a.Index] = Contested[b.Index] = true;
            if (pair.HasPlayer) Mouse.Reset();
            Tell(pair, "hold: WASD pulls away, the mouse follows him");
        }

        private static HeldWeapon KindOf(Agent agent)
        {
            WeaponComponentData weapon = Fighter.WeaponOf(agent);
            if (weapon == null) return HeldWeapon.Fist;
            return (Fighter.CanStab(agent) ? weapon.ThrustDamageType : weapon.SwingDamageType) == DamageTypes.Blunt || weapon.SwingDamageType == DamageTypes.Blunt ? HeldWeapon.Blunt : HeldWeapon.Blade;
        }

        private static void StepContest(Mission mission, Pair pair)
        {
            float now = mission.CurrentTime;
            Contest contest = pair.Contest;
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            Tier own = contest.TierOf(true), his = contest.TierOf(false);
            ContestInput seizer = ContestKeys(mission, pair, pair.Seizer, now), held = ContestKeys(mission, pair, pair.Held, now);
            float gap = a.IsActive() && b.IsActive() ? Gap(a, b) : 99f;
            ContestOutput o = gap > Tuning.HoldApart && gap < 99f ? contest.Break(ContestEnd.PulledApart) : contest.Step(seizer, held, now);

            Strike(pair, pair.Seizer, o.SeizerLands, now);
            Strike(pair, pair.Held, o.HeldLands, now);
            // A blow may have killed one of them; then everything is over already.
            if (!Pairs.Contains(pair)) return;
            if (o.SeizerDisarmed) Disarm(pair, pair.Seizer);
            if (o.HeldDisarmed) Disarm(pair, pair.Held);
            if (o.Phase == ContestPhase.Over) { EndContest(pair, o, now); return; }

            pair.MostControl = Math.Max(pair.MostControl, contest.Control);
            pair.LeastControl = Math.Min(pair.LeastControl, contest.Control);
            if (own != contest.TierOf(true) || his != contest.TierOf(false))
                TestLog.Write("hold: " + Name(a) + " " + own + " -> " + contest.TierOf(true) + ", " + Name(b) + " " + his + " -> " + contest.TierOf(false) + ", control " + contest.Control.ToString("0.00"));

            if (contest.Phase == ContestPhase.Standing) { KeepTogether(mission, pair, 0f, gap); Hands(pair, now); return; }
            pair.Seizer.Pose.Clear(a); pair.Held.Pose.Clear(b);
            pair.Seizer.Clip.Clear(a); pair.Held.Clip.Clear(b);
            Man top = contest.Mounts(true) ? pair.Seizer : pair.Held;
            Man below = pair.Other(top);
            if (o.Falls)
            {
                pair.MountedAt = now;
                // On the ground he can't be kept on a spot; the engine moves him as he falls.
                below.Agent.ClearTargetFrame();
                pair.NextFall = now;
                Tell(pair, (top.Agent.IsMainAgent ? "you bring " + Name(below.Agent) : Name(top.Agent) + " brings " + Name(below.Agent)) + " down");
            }
            // TEMPORARY, until there are animations for the takedown and the mount: he is knocked down again and again, and the other kneels in front of him.
            if (o.Mounts) top.Agent.SetCrouchMode(true);
            if (now >= pair.NextFall) KeepDown(pair, top, below, now);
            Vec2 place = pair.Middle + pair.Along * (pair.Apart * (top.Seizer ? -0.5f : 0.5f)), way = below.Agent.Position.AsVec2 - top.Agent.Position.AsVec2;
            if (way.Normalize() < 0.1f) way = top.Seizer ? pair.Along : -pair.Along;
            top.Agent.SetTargetPositionAndDirection(place, way.ToVec3());
        }

        private static void Hands(Pair pair, float now)
        {
            if (Features.HoldClips)
            {
                try
                {
                    if (HoldClip.Has(pair.Seizer.Agent, pair.Held.Agent))
                    {
                        foreach (Man man in new[] { pair.Seizer, pair.Held })
                        {
                            Man other = pair.Other(man);
                            man.Clip.Tick(man.Agent, man.Seizer ? 0 : 1, Strikes(pair, man, now) || man.Agent.IsInBeingStruckAction, other.Clip, other.Agent, now);
                        }
                        return;
                    }
                }
                catch (Exception e)
                {
                    Features.TurnOff(ref Features.HoldClips, "the hold's animation", e);
                }
            }
            if (!Features.HoldPoses) return;
            try
            {
                foreach (Man man in new[] { pair.Seizer, pair.Held })
                    man.Pose.Tick(man.Agent, pair.Other(man).Agent, Strikes(pair, man, now), pair.Contest.TrackOf(man.Seizer), now);
            }
            catch (Exception e)
            {
                pair.Seizer.Pose.Clear(pair.Seizer.Agent);
                pair.Held.Pose.Clear(pair.Held.Agent);
                Features.TurnOff(ref Features.HoldPoses, "the hands in the hold", e);
            }
        }

        /// <summary>His weapon arm belongs to a blow of his.</summary>
        private static bool Strikes(Pair pair, Man man, float now) => pair.Contest.BlowOf(man.Seizer) != CloseBlow.None || now < man.AskUntil || now < man.WaitUntil;

        private static string Say(Man man) => man.Clip.Begun + man.Clip.Refused > 0
            ? "animation begun " + man.Clip.Begun + " times, " + man.Clip.Refused + " refused, " + man.Clip.Lost + " cut short"
            : "no animation; " + man.Pose.Set + " set, " + man.Pose.Refused + " refused, at most " + man.Pose.FurthestOff.ToString("0.00") + " m from the wrist";

        private static void KeepDown(Pair pair, Man top, Man below, float now)
        {
            pair.NextFall = now + 0.25f;
            bool fell = false;
            // Damage makes him fall with a blow that does nothing; it isn't one of ours.
            _delivering = true;
            try { fell = Hooks.KnockDown?.Invoke(below.Agent.Index, top.Agent.Index, Tuning.MountDownTime, true) ?? false; }
            finally { _delivering = false; }
            if (fell) pair.Falls++;
            else if (pair.Falls == 0 && !pair.CantFall)
            {
                pair.CantFall = true;
                if (Hooks.FitnessOf(below.Agent.Index) > 0f) Pushing.Stagger(below.Agent, (below.Agent.Position - top.Agent.Position).AsVec2.Normalized(), 3);
                TestLog.Write("hold: Damage didn't make him fall (it isn't there, or he can't fall now); he only staggers");
            }
        }

        private static ContestInput ContestKeys(Mission mission, Pair pair, Man man, float now)
        {
            Agent agent = man.Agent;
            Contest contest = pair.Contest;
            var input = new ContestInput { Escape = Dial.None, Track = Dial.None, Roll = MBRandom.RandomFloat, Gone = IsOut(contest, man), Struck = man.Struck };
            man.Struck = false;
            if (input.Gone || input.Struck) return input;
            if (agent.IsMainAgent)
            {
                input.Escape = Dial.Of(_keys.X, _keys.Y, 0.3f);
                input.Track = Mouse.Direction;
                input.Strike = _keys.Blow || _keys.Stab;
                input.Stab = _keys.Stab;
                input.Disarm = _keys.Parry;
                input.Takedown = _keys.Takedown;
                input.LetGo = _keys.Grapple;
                if (_keys.Blow) man.From = _keys.BlowSide;
                return input;
            }
            bool free = man.Wish == HoldAct.LetGo || man.Wish == HoldAct.Push;
            if (!_led) free = Moment(mission, agent, pair.Other(man).Agent, 0f).SecondEnemy;
            man.From = MBRandom.RandomInt(3) == 0 ? Side.Up : MBRandom.RandomInt(2) == 0 ? Side.Left : Side.Right;
            return man.Contest.Decide(contest, man.Seizer, Fighter.SkillOf(agent, Fighter.WeaponOf(agent)), ShareOf(agent), Men.TiredOf(agent), free, contest.ToFollow(man.Seizer), now, () => MBRandom.RandomFloat);
        }

        /// <summary>Whoever is being brought down, or sat on, may lie on the ground; everybody else must stand.</summary>
        private static bool IsOut(Contest contest, Man man)
        {
            if (contest.Phase == ContestPhase.Standing || contest.Mounts(man.Seizer)) return IsGone(man);
            Agent agent = man.Agent;
            return !agent.IsActive() || agent.MountAgent != null || agent.IsInWater() || agent.IsMainAgent && !PlayerControls.On;
        }

        /// <summary>As Settle in the older hold: the engine's own attack first, else Damage does the hit.</summary>
        private static void Strike(Pair pair, Man man, CloseBlow landed, float now)
        {
            int index = man.Agent.Index;
            float lands = pair.Contest.LandsAt(man.Seizer);
            if (!float.IsNaN(lands) && lands != man.Blow)
            {
                man.Blow = lands;
                man.Kind = pair.Contest.BlowOf(man.Seizer);
                man.StruckFrom = man.Kind == CloseBlow.Stab ? Side.None : man.Kind == CloseBlow.HeadStrike || man.From == Side.None ? Side.Up : man.From;
                man.AskUntil = now + AskFor;
                man.EngineHit = false;
                Men.StrikesInHold(man.Agent, pair.Contest.ForceOf(man.Seizer), now);
            }
            if (Bound.ContainsKey(index)) Bound[index] = now < man.AskUntil ? AttackFrom(man.StruckFrom) : Flags.None;
            if (landed != CloseBlow.None && !man.EngineHit)
            {
                if (_engineHits == 0 && _engineMisses >= EngineTries) Deliver(pair, man, man.StruckFrom != Side.None);
                else man.WaitUntil = now + HitWait;
            }
            if (now > man.WaitUntil)
            {
                man.WaitUntil = float.NaN;
                _engineMisses++;
                Deliver(pair, man, man.StruckFrom != Side.None);
            }
        }

        private static void EndContest(Pair pair, in ContestOutput o, float now)
        {
            Agent a = pair.Seizer.Agent, b = pair.Held.Agent;
            bool down = !float.IsNaN(pair.MountedAt);
            Release(pair);
            Rests.Over(a.Index, b.Index, true, now);
            Tell(pair, "hold over: " + o.End + " after " + (now - pair.Began).ToString("0.0") + " s");
            TestLog.Write("  " + Name(a) + " against " + Name(b) + ": control from " + pair.LeastControl.ToString("0.00") + " to " + pair.MostControl.ToString("0.00")
                + "; stood " + pair.LeastGap.ToString("0.00") + " to " + pair.MostGap.ToString("0.00") + " m apart, at most " + pair.Off.ToString("0.00") + " m off their places; blows: "
                + pair.EngineHits + " by the engine, " + pair.OtherHits + " by Damage, " + pair.Lost + " that nobody carried out"
                + (down ? "; on the ground for " + (now - pair.MountedAt).ToString("0.0") + " s, knocked down " + pair.Falls + " times" : "") + "; hands: " + Say(pair.Seizer) + " / " + Say(pair.Held) + "; free again: " + Free(a) + ", " + Free(b));
            // Whoever lies there already gets up by himself.
            if (down) return;
            Vec2 apart = (b.Position - a.Position).AsVec2.Normalized();
            Carry(o.Seizer, a, b, -apart, now);
            Carry(o.Held, b, a, apart, now);
        }

        /// <summary>For the display. False when he is in no such hold.</summary>
        public static bool TrySee(int player, out ContestSight sight)
        {
            sight = default;
            Pair pair = PairOf(player);
            Contest contest = pair?.Contest;
            if (contest == null || contest.Phase == ContestPhase.Over) return false;
            Man man = pair.Of(player);
            bool mine = man.Seizer, top = contest.Mounts(mine), stabs = Fighter.CanStab(man.Agent);
            HeldWeapon kind = KindOf(man.Agent);
            sight = new ContestSight
            {
                Mounted = contest.Phase == ContestPhase.Mounted || contest.Phase == ContestPhase.Falling, Falling = contest.Phase == ContestPhase.Falling, OnTop = top,
                Own = contest.TierOf(mine), His = contest.TierOf(!mine), Control = contest.ControlOf(mine),
                Breath = ShareOf(top ? man.Agent : pair.Other(man).Agent),
                ToFollow = contest.ToFollow(mine), Track = Mouse.Direction, Escape = contest.EscapeOf(mine),
                CanWrench = contest.DisarmChance(mine) > 0f, Armed = kind != HeldWeapon.Fist, Slash = Contest.Kind(kind, stabs, false), Stab = Contest.Kind(kind, stabs, true)
            };
            return true;
        }
    }
}
