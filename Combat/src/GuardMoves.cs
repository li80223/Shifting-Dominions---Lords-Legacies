using System;
using System.Collections.Concurrent;
using TaleWorlds.MountAndBlade;

namespace OverhaulCombat
{
    /// <summary>
    /// Where every soldier's guard is, and how quickly his weapon moves it. The engine changes sides when it likes; we watch it do
    /// so and count the time ourselves. The guard of a player who is locked on comes from GuardDirection instead.
    /// Written on the main thread, read on any.
    /// </summary>
    public static class GuardMoves
    {
        private static readonly ConcurrentDictionary<int, GuardMove> Moves = new ConcurrentDictionary<int, GuardMove>();
        private static readonly ConcurrentDictionary<int, float> Paces = new ConcurrentDictionary<int, float>();
        private static Mission _mission;
        private static int _own = LockOn.None;

        // ---- Safe on any thread ----

        public static bool TryGet(int agent, out GuardMove move) => Moves.TryGetValue(agent, out move);

        /// <summary>For the speed of the guard animation, so that what one sees fits what counts. 1 = unchanged.</summary>
        public static float PaceOf(int agent) => Paces.TryGetValue(agent, out float pace) ? pace : 1f;

        // ---- Main thread ----

        public static void Tick(Mission mission)
        {
            if (!ReferenceEquals(mission, _mission)) { Reset(); _mission = mission; }
            if (!Features.GuardSpeed)
            {
                if (Moves.IsEmpty && Paces.IsEmpty) return;
                Reset();
                foreach (Agent agent in mission.Agents) if (agent.IsHuman && agent.IsActive()) agent.UpdateAgentProperties();
                return;
            }
            float now = mission.CurrentTime;
            foreach (Agent agent in mission.Agents)
            {
                if (!agent.IsHuman || agent.Index == _own || !agent.IsActive() || Features.LeavesOut("guard speed", agent.Index)) continue;
                try { See(agent, now); }
                catch (Exception e) { Features.Skip("guard speed", agent.Index, e); }
            }
        }

        private static void See(Agent agent, float now)
        {
                if (SoldierGuards.Fits(agent)) return;
                Side side = ToSide(agent.CurrentGuardMode);
                Moves.TryGetValue(agent.Index, out GuardMove move);
                if (side == move.To) return;
                bool byHand = agent.IsMainAgent && !GuardDirection.GameTurns;
                Moves[agent.Index] = move.Next(side, now, side == Side.None ? 0f : SecondsFor(agent), byHand);
        }

        /// <summary>The locked player's guard, as GuardDirection moves it.</summary>
        public static void Own(Agent player, GuardMove move)
        {
            _own = player.Index;
            if (Features.GuardSpeed) Moves[player.Index] = move;
        }

        /// <summary>The player has only short blocks: this is what one sees of them. What counts is the block itself.</summary>
        public static void OwnShort(Agent player, Side side, float now) { _own = player.Index; Soldier(player, side, now); }

        /// <summary>A soldier's guard by our own block, as SoldierGuards turns it.</summary>
        public static void Soldier(Agent man, Side side, float now)
        {
            Moves.TryGetValue(man.Index, out GuardMove move);
            if (side != move.To) Moves[man.Index] = move.Next(side, now, side == Side.None ? 0f : SecondsFor(man), false);
        }

        public static void Release() => _own = LockOn.None;

        /// <summary>Seconds this soldier needs now to move his guard to another side. Also keeps his animation at that pace.</summary>
        public static float SecondsFor(Agent agent)
        {
            Weapon guard = Fighter.GuardOf(agent);
            float skill = Fighter.SkillOf(agent, Fighter.WeaponOf(agent));
            // Wounds and breath reach the animation by other ways, so they are left out of the pace.
            float pace = GuardSpeed.Pace(GuardSpeed.Seconds(guard, skill));
            if (Math.Abs(pace - PaceOf(agent.Index)) > 0.02f)
            {
                Paces[agent.Index] = pace;
                agent.UpdateAgentProperties();
            }
            return GuardSpeed.Seconds(guard, skill, Hooks.FitnessOf(agent.Index) * (agent.IsMainAgent ? Exertion.GuardSpeedFactor : Exhaustion.GuardSpeed(Men.TiredOf(agent))));
        }

        public static void Forget(Agent agent)
        {
            Moves.TryRemove(agent.Index, out _);
            Paces.TryRemove(agent.Index, out _);
        }

        public static void Reset()
        {
            Moves.Clear();
            Paces.Clear();
            Release();
            _mission = null;
        }

        /// <summary>For the test log: how the guard stood when a stab came.</summary>
        public static string Timing(GuardMove move, float now, float skill)
        {
            if (move.To == Side.None) return "the guard was down";
            if (!move.IsSweep) return move.Covers(now) ? "the guard stood still" : "the guard was moving, but it wasn't a sweep";
            float off = move.SincePassing(now), window = GuardMove.Window(skill) * 0.5f;
            return Math.Abs(off) <= window ? "swept in time" : "swept " + (Math.Abs(off) - window).ToString("0.00") + " s too " + (off < 0f ? "late" : "early");
        }

        private static Side ToSide(Agent.GuardMode mode) =>
            mode == Agent.GuardMode.Up ? Side.Up : mode == Agent.GuardMode.Down ? Side.Down
            : mode == Agent.GuardMode.Left ? Side.Left : mode == Agent.GuardMode.Right ? Side.Right : Side.None;
    }
}
