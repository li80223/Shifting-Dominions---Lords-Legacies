using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// The player's quick step, all of it that touches the engine. Two ways to move him, because no part of the game shows either
    /// working on a player: a push that adds to his speed, or placing him a little further each tick. The log says how far he
    /// really went. Main thread only.
    /// </summary>
    public static class QuickStep
    {
        private static Vec2 _direction, _from;
        private static float _started = float.NegativeInfinity, _distance;

        public static bool Active { get; private set; }

        public static void Reset()
        {
            Active = false;
            _started = float.NegativeInfinity;
        }

        /// <summary>Space was pressed while locked on.</summary>
        public static void Start(Mission mission, Agent player, Agent target)
        {
            try
            {
                float now = mission.CurrentTime;
                if (Active || now - _started < Tuning.StepAgain || !CanStep(player) || Fighter.SwingOf(player) != Swing.None || Committing.Busy(player, now)) return;
                if (Exertion.Winded) { TestLog.Show("too winded for a step"); return; }

                Vec2 input = Fighter.MoveInput(player), ahead = player.LookDirection.AsVec2.Normalized();
                Step.Direction(input.x, input.y, out float right, out float forward);
                Vec2 direction = (ahead * forward + ahead.RightVec() * right).Normalized(), here = player.Position.AsVec2;
                float free = (player.FindLongestDirectMoveToPosition(here + direction * Tuning.StepDistance, true, true, out _) - here).Length;
                float toTarget = float.PositiveInfinity, towards = 0f;
                if (target != null)
                {
                    Vec2 to = target.Position.AsVec2 - here;
                    toTarget = to.Normalize();
                    towards = direction.DotProduct(to);
                }
                float distance = Step.Distance(free, toTarget, towards) * Exhaustion.Step(Exertion.Tired);
                if (distance <= 0f) { TestLog.Show("no room for a step"); return; }

                _direction = direction;
                _distance = distance;
                _from = here;
                _started = now;
                Active = true;
                Exertion.Spend(Step.Cost(towards), now);
            }
            catch (Exception e) { TurnOff(e); }
        }

        public static void Tick(Mission mission, float dt)
        {
            if (!Active) return;
            try
            {
                Agent player = Agent.Main;
                if (!Features.Step || player == null || !CanStep(player)) { End("cut short"); return; }
                float went = (player.Position.AsVec2 - _from).DotProduct(_direction), elapsed = mission.CurrentTime - _started;
                if (went > _distance * Tuning.StepOvershoot) { End("too far, stopped; went " + went.ToString("0.00") + " m"); return; }
                if (elapsed >= Tuning.StepTime) { End("went " + went.ToString("0.00") + " m"); return; }
                if (dt <= 0f) return;

                float speed = Step.SpeedAt(elapsed, _distance);
                if (Choices.StepPlaced) Place(mission, player, speed * dt);
                else
                {
                    float push = Step.Acceleration(speed, player.Velocity.AsVec2.DotProduct(_direction), dt);
                    player.AddAcceleration((_direction * push).ToVec3());
                }
            }
            catch (Exception e) { TurnOff(e); }
        }

        private static void Place(Mission mission, Agent player, float metres)
        {
            Vec2 next = player.Position.AsVec2 + _direction * metres;
            if (!player.CanMoveDirectlyToPosition(next)) { End("something was in the way"); return; }
            Vec3 place = next.ToVec3(player.Position.z);
            float ground = mission.Scene.GetGroundHeightAtPosition(place + Vec3.Up * Tuning.StepClimb);
            if (Math.Abs(ground - place.z) > Tuning.StepClimb) { End("the ground was too steep"); return; }
            place.z = ground;
            player.TeleportToPosition(place);
        }

        /// <summary>On his feet, on firm ground, and not already thrown about.</summary>
        private static bool CanStep(Agent player)
        {
            return OnFeet(player) && !player.IsInBeingStruckAction;
        }

        /// <summary>He stands on firm ground, and can fight. For grapples too.</summary>
        public static bool OnFeet(Agent agent)
        {
            if (!agent.IsActive() || agent.MountAgent != null || agent.IsUsingGameObject || !agent.IsOnLand()) return false;
            Agent.ActionCodeType legs = agent.GetCurrentActionType(0);
            return (legs < Agent.ActionCodeType.JumpAllBegin || legs >= Agent.ActionCodeType.JumpAllEnd) && legs != Agent.ActionCodeType.Fall && Hooks.FitnessOf(agent.Index) > 0f;
        }

        private static void End(string how)
        {
            Active = false;
            TestLog.Show("step " + (Choices.StepPlaced ? "(placed)" : "(pushed)") + ": " + how + " of " + _distance.ToString("0.00") + " m");
        }

        private static void TurnOff(Exception e)
        {
            Active = false;
            Features.TurnOff(ref Features.QuickStep, "the quick step", e);
        }
    }
}
