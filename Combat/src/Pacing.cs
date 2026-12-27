using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The player's guarded pace: the engine's own speed limit on him while he is locked on and near that enemy. It is looked at anew each
    /// tick, so whatever ends the lock, a sprint, a step, a hold, a horse or our controls going off, also gives his speed back.
    /// Main thread only.
    /// </summary>
    public static class Pacing
    {
        private static Agent _slowed;
        private static float _share;
        private static bool _said;
        // How fast he really was: ahead, sideways, back; at the guarded pace and without it.
        private static readonly float[] Metres = new float[6], Seconds = new float[6];
        private static int _way = -1;
        private static float _since;

        public static void Tick(Mission mission, float dt)
        {
            try
            {
                Agent player = Agent.Main, target = PlayerControls.LockedOn;
                bool active = player != null && PlayerControls.On && player.IsActive() && player.MountAgent == null && !player.IsUsingGameObject;
                bool inStance = active && (Features.Stance
                    ? PlayerControls.InStance && (Fighter.HasMeleeInHand(player) || Fighter.HasRangedInHand(player)) && !PlayerControls.SprintOverridesStance
                    : target != null && target.IsActive() && Fighter.HasMeleeInHand(player) && GuardedPace.Near((target.Position.AsVec2 - player.Position.AsVec2).Length, _slowed != null) && !Exertion.Sprinting);
                bool wants = Features.Pace && active && inStance && !QuickStep.Active && !Lunge.Carries(player.Index) && !Grappling.Binds(player.Index);
                if (_slowed != null && (!wants || !ReferenceEquals(_slowed, player))) GiveBack();
                // A man who is down has Damage's own limit, which must stay.
                if (wants && Hooks.FitnessOf(player.Index) > 0f)
                {
                    Vec2 input = Fighter.MoveInput(player);
                    float share = GuardedPace.Share(input.x, input.y);
                    // Each tick, because others may have set it too.
                    player.SetMaximumSpeedLimit(share, true);
                    if (_slowed == null && !_said)
                    {
                        _said = true;
                        TestLog.Write("guarded pace: asked for " + share.ToString("0.00") + ", the engine has " + player.GetMaximumSpeedLimit().ToString("0.00"));
                    }
                    _slowed = player;
                    _share = share;
                }
                if (active && (Features.Stance ? PlayerControls.InStance : target != null)) Measure(player, dt, mission.CurrentTime);
            }
            catch (Exception e)
            {
                try { GiveBack(); } catch (Exception again) { TestLog.Error(again); }
                Features.TurnOff(ref Features.GuardedPace, "the guarded pace", e);
            }
        }

        private static void GiveBack()
        {
            Agent slowed = _slowed;
            _slowed = null;
            if (slowed != null && slowed.IsActive() && Hooks.FitnessOf(slowed.Index) > 0f) slowed.SetMaximumSpeedLimit(-1f, false);
        }

        /// <summary>Only once he has moved one way for a moment, so that starting up doesn't count.</summary>
        private static void Measure(Agent player, float dt, float now)
        {
            Vec2 input = Fighter.MoveInput(player);
            int way = player.MountAgent != null || Exertion.Sprinting || QuickStep.Active || input.Length < 0.3f ? -1
                : (Math.Abs(input.x) > Math.Abs(input.y) ? 1 : input.y > 0f ? 0 : 2) + (_slowed == null ? 3 : 0);
            if (way != _way) { _way = way; _since = now; return; }
            if (way < 0 || now - _since < 0.4f) return;
            Metres[way] += player.Velocity.AsVec2.Length * dt;
            Seconds[way] += dt;
        }

        /// <summary>The battle is over.</summary>
        public static void Reset()
        {
            string Speed(int i) => Seconds[i] < 0.3f ? "-" : (Metres[i] / Seconds[i]).ToString("0.00");
            float all = 0f;
            foreach (float s in Seconds) all += s;
            if (all > 0f)
                TestLog.Write("your speed while locked on, m/s ahead, sideways, back: guarded " + Speed(0) + ", " + Speed(1) + ", " + Speed(2) + "; full " + Speed(3) + ", " + Speed(4) + ", " + Speed(5));
            Array.Clear(Metres, 0, 6);
            Array.Clear(Seconds, 0, 6);
            _slowed = null;
            _said = false;
            _way = -1;
        }
    }
}
