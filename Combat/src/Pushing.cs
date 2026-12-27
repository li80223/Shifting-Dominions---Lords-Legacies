using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>The player moves into an enemy: a nudge, a stagger, or a fall when he sprints. Main thread only.</summary>
    public static class Pushing
    {
        private static readonly Dictionary<int, float> Last = new Dictionary<int, float>();
        private static readonly List<Agent> Near = new List<Agent>();

        public static void Reset() => Last.Clear();
        public static void Forget(Agent agent) => Last.Remove(agent.Index);

        public static void Tick(Mission mission)
        {
            Agent player = Agent.Main;
            // A quick step into someone is no push.
            if (!Features.Push || QuickStep.Active || Agent.Main != null && Grappling.Binds(Agent.Main.Index) || player == null || !player.IsActive() || player.MountAgent != null || player.IsUsingGameObject) return;
            Vec2 velocity = player.Velocity.AsVec2;
            if (velocity.Length < Tuning.SprintFrom) return;

            // Collected first: a fall or a stagger must not disturb the search.
            Near.Clear();
            var search = AgentProximityMap.BeginSearch(mission, player.Position.AsVec2, Tuning.PushReach);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search)) Near.Add(search.LastFoundAgent);

            Vec2 ahead = velocity.Normalized();
            foreach (Agent victim in Near)
            {
                if (!victim.IsHuman || !victim.IsActive() || victim.MountAgent != null || victim.IsUsingGameObject || !victim.IsEnemyOf(player)) continue;
                Vec3 between = victim.Position - player.Position;
                if (between.z > 1f || between.z < -1f) continue;
                Vec2 to = between.AsVec2;
                if (to.Normalize() <= 0f || ahead.DotProduct(to) < Tuning.PushAhead) continue;
                if (Last.TryGetValue(victim.Index, out float last) && mission.CurrentTime - last < Tuning.PushAgain) continue;
                Push(player, victim, to, velocity, mission.CurrentTime);
            }
        }

        private static void Push(Agent player, Agent victim, Vec2 to, Vec2 velocity, float now)
        {
            PushSide side = OverhaulCombat.Push.SideOf(victim.GetMovementDirection().DotProduct(to));
            Agent.ActionStage stage = victim.GetCurrentActionStage(Fighter.UpperBody);
            bool braced = stage == Agent.ActionStage.Defend || stage == Agent.ActionStage.DefendParry;
            float ratio = OverhaulCombat.Push.Ratio((velocity - victim.Velocity.AsVec2).DotProduct(to), player.GetTotalMass(), Fighter.AthleticsOf(player),
                victim.GetTotalMass(), Fighter.AthleticsOf(victim), side, braced, Fighter.Attacks(victim) && Fighter.IsStab(victim, victim.GetCurrentActionDirection(Fighter.UpperBody))) * Exhaustion.Push(Exertion.Tired);
            PushResult wanted = OverhaulCombat.Push.Settle(ratio, Exertion.Sprinting, out bool stumbles);
            if (wanted == PushResult.Nothing && !stumbles) return;

            Last[victim.Index] = now;
            Exertion.Spend(Tuning.PushCost, now);
            PushResult result = OverhaulCombat.Push.Carry(wanted, Hooks.KnockDown == null ? null
                : () => Hooks.KnockDown(victim.Index, player.Index, Tuning.PushDownTime, false));
            if (result == PushResult.Nudge) Stagger(victim, to, 1);
            else if (result == PushResult.Stagger) Stagger(victim, to, wanted == PushResult.KnockDown ? 3 : 2);
            if (result != PushResult.Nothing) Grappling.Pushed(victim);
            if (stumbles) Stagger(player, -to, 1);
            TestLog.Show("push: " + result + (result != wanted ? " (he can't be knocked down now)" : "") + (stumbles ? ", you stumble" : "") + " (ratio " + ratio.ToString("0.00") + ", " + side + ")");
        }

        /// <summary>The game's own stagger steps, chosen by where the push sends him.</summary>
        public static void Stagger(Agent agent, Vec2 push, int strength)
        {
            Vec2 facing = agent.GetMovementDirection();
            float along = facing.DotProduct(push);
            ActionIndexCache action =
                along > 0.7f ? Pick(strength, ActionIndexCache.act_stagger_forward, ActionIndexCache.act_stagger_forward_2, ActionIndexCache.act_stagger_forward_3)
                : along < -0.7f ? Pick(strength, ActionIndexCache.act_stagger_backward, ActionIndexCache.act_stagger_backward_2, ActionIndexCache.act_stagger_backward_3)
                : facing.RightVec().DotProduct(push) > 0f ? Pick(strength, ActionIndexCache.act_stagger_right, ActionIndexCache.act_stagger_right_2, ActionIndexCache.act_stagger_right_3)
                : Pick(strength, ActionIndexCache.act_stagger_left, ActionIndexCache.act_stagger_left_2, ActionIndexCache.act_stagger_left_3);
            agent.SetActionChannel(0, action);
        }

        private static ActionIndexCache Pick(int strength, ActionIndexCache weak, ActionIndexCache middle, ActionIndexCache strong) =>
            strength >= 3 ? strong : strength == 2 ? middle : weak;
    }
}
