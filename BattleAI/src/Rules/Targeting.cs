using System.Collections.Generic;
using System.Linq;

namespace OverhaulBattleAI.Rules
{
    /// <summary>
    /// Whose target is ours, so that every man we took from the game's own choice is given back, once and for certain. Knows no game types:
    /// it only says what has to be done.
    /// </summary>
    public sealed class Targeting
    {
        /// <summary>In an answer: the game chooses for him again.</summary>
        public const int GiveBack = -1;

        private readonly Dictionary<int, int> _held = new Dictionary<int, int>();

        public int Count => _held.Count;

        public bool Has(int man) => _held.ContainsKey(man);

        /// <param name="wanted">Everyone we decide for now, and his target; <see cref="GiveBack"/> = nobody near him. Whoever is missing is no longer ours.</param>
        /// <returns>What changed: a target to set, or a man to give back.</returns>
        public List<(int Man, int Target)> Next(IReadOnlyDictionary<int, int> wanted)
        {
            var orders = new List<(int, int)>();
            foreach (int man in _held.Keys.Where(m => !wanted.TryGetValue(m, out int t) || t < 0).OrderBy(m => m).ToList()) { _held.Remove(man); orders.Add((man, GiveBack)); }
            foreach (KeyValuePair<int, int> w in wanted.Where(w => w.Value >= 0).OrderBy(w => w.Key))
                if (!_held.TryGetValue(w.Key, out int now) || now != w.Value) { _held[w.Key] = w.Value; orders.Add((w.Key, w.Value)); }
            return orders;
        }

        /// <summary>He is gone from the field: nothing to give back.</summary>
        public void Forget(int man) => _held.Remove(man);

        public List<(int Man, int Target)> All() => Next(new Dictionary<int, int>());
    }
}
