using TaleWorlds.MountAndBlade;

namespace OverhaulDamage
{
    /// <summary>How open everyone was at the last tick, so that a blow doesn't profit from the opening it makes itself. Written on the main thread, read on any.</summary>
    internal static class Openings
    {
        // By agent number; NaN = Combat doesn't know him. Null until the first tick of a battle with Combat.
        private static volatile float[] _last;

        internal static void Tick(Mission mission)
        {
            if (mission?.Agents == null || Hooks.Open == null || !Rules.Tuning.OpeningsDecide) { _last = null; return; }
            float[] last = _last;
            int most = 0;
            foreach (Agent agent in mission.Agents) if (agent.Index > most) most = agent.Index;
            if (last == null || last.Length <= most)
            {
                last = new float[most + 64];
                for (int i = 0; i < last.Length; i++) last[i] = float.NaN;
            }
            foreach (Agent agent in mission.Agents) if (agent.IsHuman) last[agent.Index] = Hooks.Open(agent.Index) ?? float.NaN;
            _last = last;
        }

        internal static void Forget(int agent) { float[] last = _last; if (last != null && agent >= 0 && agent < last.Length) last[agent] = float.NaN; }

        internal static void Clear() => _last = null;

        /// <summary>0 = ready, 1 = wholly open, before the blow that is landing now. Null: Combat has nothing to say.</summary>
        internal static float? Of(int agent)
        {
            float? now = Hooks.Open?.Invoke(agent);
            float[] last = _last;
            // No tick yet: nothing to compare with.
            if (now == null || last == null || agent < 0) return now;
            float before = agent < last.Length ? last[agent] : float.NaN;
            return Rules.HitRules.OpenBefore(now, float.IsNaN(before) ? (float?)null : before);
        }
    }
}
