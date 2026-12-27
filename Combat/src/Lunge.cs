using System;
using System.Collections.Generic;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Carries a man a short way towards an enemy, for the player and soldiers. He is placed a little further each tick, the way that was
    /// seen working in the game for Dodge Test. The way is fixed at the start; he stops short of the enemy, of everyone in his way, and of
    /// walls and steep ground. Nothing stays with him afterwards. Main thread only.
    /// </summary>
    public static class Lunge
    {
        private sealed class Going
        {
            public Agent Agent, Target;
            public Vec2 Way, From, TargetFrom;
            public float Length, EndsAt, Seconds, Began, Went, GapBefore;
            public string What;
        }

        private static readonly List<Going> All = new List<Going>();

        public static bool Carries(int agent)
        {
            foreach (Going g in All) if (g.Agent.Index == agent) return true;
            return false;
        }

        /// <param name="endsAt">Never closer to the target than this, middle to middle.</param>
        public static void Start(Agent agent, Agent target, float length, float endsAt, float seconds, float now, string what)
        {
            if (!(length > 0.02f) || Carries(agent.Index)) return;
            Vec2 way = target.Position.AsVec2 - agent.Position.AsVec2;
            float gap = way.Normalize();
            All.Add(new Going { Agent = agent, Target = target, Way = way, From = agent.Position.AsVec2, TargetFrom = target.Position.AsVec2, Length = length, EndsAt = endsAt, Seconds = seconds, Began = now, GapBefore = gap, What = what });
        }

        public static void Tick(Mission mission)
        {
            float now = mission.CurrentTime;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                Going g = All[i];
                string end;
                try { end = Go(mission, g, now); }
                catch (Exception e) { TestLog.Error(e); end = "an error"; }
                if (end == null) continue;
                All.RemoveAt(i);
                // A line for each soldier in a battle would be too much; StepAttacks counts theirs.
                if (!g.Agent.IsActive() || !g.Target.IsActive() || !g.Agent.IsMainAgent && !g.Target.IsMainAgent) continue;
                TestLog.Write(g.What + ": " + (g.Agent.IsMainAgent ? "you" : g.Agent.Name + " " + g.Agent.Index) + " went " + g.Went.ToString("0.00") + " of " + g.Length.ToString("0.00")
                    + " m, " + end + "; " + g.GapBefore.ToString("0.00") + " -> " + (g.Target.Position.AsVec2 - g.Agent.Position.AsVec2).Length.ToString("0.00") + " m from him; besides that he walked "
                    + ((g.Agent.Position.AsVec2 - g.From).DotProduct(g.Way) - g.Went).ToString("0.00") + " m, and the other came " + (g.TargetFrom - g.Target.Position.AsVec2).DotProduct(g.Way).ToString("0.00") + " m");
            }
        }

        /// <returns>Why it is over; null while it goes on.</returns>
        private static string Go(Mission mission, Going g, float now)
        {
            Agent agent = g.Agent;
            if (!agent.IsActive() || !g.Target.IsActive()) return "one of them is gone";
            if (!QuickStep.OnFeet(agent) || agent.IsInBeingStruckAction) return "cut short";
            float elapsed = now - g.Began, metres = Step.Travel(elapsed, g.Seconds, g.Length) - g.Went;
            Vec2 here = agent.Position.AsVec2;
            metres = Math.Min(metres, (g.Target.Position.AsVec2 - here).Length - g.EndsAt);
            if (metres > 0f)
            {
                Vec2 next = here + g.Way * metres;
                if (InTheWay(mission, agent, here, next)) return "somebody was in the way";
                if (!agent.CanMoveDirectlyToPosition(next)) return "something was in the way";
                Vec3 place = next.ToVec3(agent.Position.z);
                float ground = mission.Scene.GetGroundHeightAtPosition(place + Vec3.Up * Tuning.StepClimb);
                if (Math.Abs(ground - place.z) > Tuning.StepClimb) return "the ground was too steep";
                place.z = ground;
                agent.TeleportToPosition(place);
                g.Went += metres;
            }
            return elapsed >= g.Seconds ? "done" : null;
        }

        private static bool InTheWay(Mission mission, Agent agent, Vec2 here, Vec2 next)
        {
            var search = AgentProximityMap.BeginSearch(mission, next, Tuning.BodiesEnemy);
            for (; search.LastFoundAgent != null; AgentProximityMap.FindNext(mission, ref search))
            {
                Agent other = search.LastFoundAgent;
                if (ReferenceEquals(other, agent) || !other.IsActive() || Math.Abs(other.Position.z - agent.Position.z) > 2f) continue;
                Vec2 at = other.Position.AsVec2;
                if (Step.Bumps((at - here).Length, (at - next).Length, other.IsHuman && !other.IsEnemyOf(agent) ? Tuning.BodiesFriend : Tuning.BodiesEnemy)) return true;
            }
            return false;
        }

        /// <summary>He himself goes no further.</summary>
        public static void Halt(int agent) => All.RemoveAll(g => g.Agent.Index == agent);

        public static void Stop(Agent agent) => All.RemoveAll(g => ReferenceEquals(g.Agent, agent) || ReferenceEquals(g.Target, agent));

        public static void Reset() => All.Clear();
    }
}
