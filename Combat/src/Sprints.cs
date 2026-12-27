using System;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Soldiers' sprints. Battle AI asks for one and asks again while it should go on; here is what it costs and what ends it. We only
    /// raise his top speed, through Damage, the same way as the player's. Main thread only.
    /// </summary>
    public static class Sprints
    {
        private sealed class Runner { public Agent Agent; public SprintRun Run; public bool Goes; }

        private static readonly Dictionary<int, Runner> All = new Dictionary<int, Runner>();
        private static readonly List<int> Done = new List<int>();
        private static readonly SprintCount Asked = new SprintCount();
        private static int _started;
        private static float _seconds, _metres;

        public static bool Is(int agent) => All.TryGetValue(agent, out Runner runner) && runner.Goes;

        public static bool TryStart(int agent, float seconds)
        {
            Mission mission = Mission.Current;
            if (mission == null) return false;
            float now = mission.CurrentTime;
            Agent soldier = mission.FindAgentWithIndex(agent);
            All.TryGetValue(agent, out Runner runner);
            if (!Asked.Add(!Features.Exhaustion || !Features.Sprint ? "turned down with F11" : !Features.SoldierSprint ? "switched off" : !Hooks.DamageIsThere ? "Damage isn't there"
                : soldier == null || soldier.IsMainAgent ? "not a soldier" : Hinders(soldier) is string why && why != "" ? why : runner != null && now < runner.Run.NotBefore ? "just struck" : "", now)) return false;
            if (runner == null) All[agent] = runner = new Runner { Agent = soldier };
            if (!runner.Run.Ask(seconds, now)) return false;
            if (!runner.Goes) { runner.Goes = true; _started++; Use(runner); }
            return true;
        }

        public static void Stop(int agent)
        {
            if (!All.TryGetValue(agent, out Runner runner) || !runner.Goes) return;
            runner.Run.Until = float.NegativeInfinity;
            End(runner);
        }

        private static bool Can(Agent man) => Hinders(man) == "";

        /// <summary>What keeps him from sprinting; empty when nothing does.</summary>
        private static string Hinders(Agent man) =>
            !man.IsActive() || !man.IsHuman || !QuickStep.OnFeet(man) ? "not on his feet"
            : man.IsInBeingStruckAction ? "being struck"
            : Grappling.Binds(man.Index) ? "in a hold"
            : Fighter.HasRangedInHand(man) && man.GetCurrentActionType(Fighter.UpperBody) == Agent.ActionCodeType.ReadyRanged ? "drawing a shot"
            : Lunge.Carries(man.Index) || Committing.Frozen(man, out _) || Fighter.SwingOf(man) != Swing.None ? "in a blow of his own" : "";

        public static void Tick(Mission mission, float dt)
        {
            float now = mission.CurrentTime;
            Done.Clear();
            foreach (KeyValuePair<int, Runner> one in All)
            {
                try { Go(one.Key, one.Value, now, dt); }
                catch (Exception e) { Features.Skip("soldiers' sprints", one.Key, e); Done.Add(one.Key); }
            }
            foreach (int agent in Done) All.Remove(agent);
        }

        private static void Go(int agent, Runner runner, float now, float dt)
        {
                Agent man = runner.Agent;
                if (!man.IsActive()) { Done.Add(agent); return; }
                if (man.IsInBeingStruckAction) runner.Run.Hit(now);
                if (!runner.Goes) { if (now >= runner.Run.NotBefore) Done.Add(agent); return; }
                if (!runner.Run.Goes(now) || man.IsMainAgent || !Features.Exhaustion || !Features.SoldierSprint || !Can(man)) { End(runner); return; }
                float speed = man.Velocity.AsVec2.Length;
                // Whoever stands or is stuck pays nothing.
                if (speed < Tuning.SprintFrom) return;
                Men.Spend(man, Tuning.SprintCost * dt, now);
                _seconds += dt;
                _metres += speed * dt;
        }

        private static void End(Runner runner)
        {
            runner.Goes = false;
            // The player's pace is Exertion's.
            if (runner.Agent.IsActive() && !runner.Agent.IsMainAgent) Use(runner);
        }

        private static void Use(Runner runner) => Exertion.UseFor(runner.Agent, Men.PaceOf(runner.Agent, runner.Goes));

        public static void Forget(int agent) => All.Remove(agent);

        public static void Reset()
        {
            if (_started > 0)
                TestLog.Write("soldiers' sprints: " + _started + ", " + _seconds.ToString("0.0") + " s on the move, " + (_seconds > 0f ? (_metres / _seconds).ToString("0.00") : "-") + " m/s on average");
            string asked = Asked.ToString();
            if (asked != "") TestLog.Write(asked);
            Asked.Clear();
            All.Clear();
            _started = 0;
            _seconds = _metres = 0f;
        }
    }
}
