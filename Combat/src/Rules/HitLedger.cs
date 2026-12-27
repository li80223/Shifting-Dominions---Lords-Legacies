using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace OverhaulCombat
{
    /// <summary>
    /// How the attacks now under way were met. One attack gets one answer per victim, however often the engine asks, and the answer
    /// is gone when the attack is over: an old block must never cancel a later hit. Safe on any thread; Sweep belongs to one.
    /// </summary>
    public sealed class HitLedger
    {
        private readonly struct Entry
        {
            public readonly Defence Defence;
            public readonly float Strain, Time;
            public Entry(Defence defence, float strain, float time) { Defence = defence; Strain = strain; Time = time; }

            /// <summary>A stopped attack is over at once. One that broke through still has to reach the body.</summary>
            public bool Lives(float now) =>
                now >= Time && now - Time <= (Blocking.Passes(Defence) ? Tuning.RememberBroken : Tuning.RememberStopped);
        }

        private readonly ConcurrentDictionary<long, Entry> _entries = new ConcurrentDictionary<long, Entry>();

        private static long Key(int attacker, int victim) => ((long)attacker << 32) | (uint)victim;

        public int Count => _entries.Count;

        /// <summary>A strain without end (no guard at all) is written down as the highest one, so that others can calculate with it.</summary>
        public void Record(int attacker, int victim, Defence defence, float strain, float now)
        {
            strain = float.IsNaN(strain) ? 0f : Math.Max(0f, Math.Min(Tuning.MostStrain, strain));
            _entries[Key(attacker, victim)] = new Entry(defence, strain, now);
        }

        public bool TryGet(int attacker, int victim, float now, out Defence defence, out float strain)
        {
            bool known = _entries.TryGetValue(Key(attacker, victim), out Entry entry) && entry.Lives(now);
            defence = known ? entry.Defence : Defence.Open;
            strain = known ? entry.Strain : 0f;
            return known;
        }

        /// <summary>Each tick: forget attacks that ran out, and those whose attacker is no longer swinging.</summary>
        public void Sweep(float now, Func<int, bool> swinging)
        {
            foreach (KeyValuePair<long, Entry> pair in _entries)
                if (!pair.Value.Lives(now) || (pair.Value.Time < now && !swinging((int)(pair.Key >> 32)))) _entries.TryRemove(pair.Key, out _);
        }

        /// <summary>A soldier is gone. His number may be given to someone else.</summary>
        public void Forget(int agent)
        {
            foreach (KeyValuePair<long, Entry> pair in _entries)
                if ((int)(pair.Key >> 32) == agent || (int)(uint)pair.Key == agent) _entries.TryRemove(pair.Key, out _);
        }

        public void Clear() => _entries.Clear();
    }
}
