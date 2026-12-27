using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>What an average man of a troop type carries. A troop has several sets of gear, so half a bow a man is possible.</summary>
    public sealed class Kit
    {
        private readonly SortedDictionary<(ArmKind Kind, int Tier), float> _perMan = new SortedDictionary<(ArmKind, int), float>();

        public IEnumerable<KeyValuePair<(ArmKind Kind, int Tier), float>> PerMan => _perMan;

        /// <summary>sets: the arms in each set of gear, all sets equally likely.</summary>
        public static Kit From(IReadOnlyList<IReadOnlyList<(ArmKind Kind, int Tier)>> sets)
        {
            var kit = new Kit();
            foreach (var set in sets)
                foreach (var arm in set)
                {
                    var key = (arm.Kind, ArmPile.Index(arm.Tier) + 1);
                    kit._perMan.TryGetValue(key, out float n); kit._perMan[key] = n + 1f / sets.Count;
                }
            return kit;
        }

        /// <summary>How many men of a unit should carry each kind. Rounded up, so that no set goes without.</summary>
        public Dictionary<ArmKind, int> Needed(int men) =>
            _perMan.GroupBy(p => p.Key.Kind).ToDictionary(g => g.Key, g => (int)Math.Ceiling(Math.Max(0, men) * g.Sum(p => p.Value) - 0.001f));

        /// <summary>The usual tier of each kind he carries; halfway between two counts as the lower.</summary>
        public Dictionary<ArmKind, int> Tiers() =>
            _perMan.GroupBy(p => p.Key.Kind).ToDictionary(g => g.Key, g => (int)Math.Ceiling(g.Sum(p => p.Key.Tier * p.Value) / g.Sum(p => p.Value) - 0.501f));

        /// <summary>The tier of an average arm; what a promotion asks for is the whole tier below. 0 without arms.</summary>
        public float Tier { get { float n = _perMan.Values.Sum(); return n <= 0f ? 0f : _perMan.Sum(p => p.Key.Tier * p.Value) / n; } }
    }

    /// <summary>What became of the men of one troop type on the losing side.</summary>
    public struct Fallen
    {
        public Kit Kit;
        public int Dead, Captured, Fled;
    }

    /// <summary>A single piece better than plain, for the player to find.</summary>
    public readonly struct Find
    {
        public readonly ArmKind Kind;
        public readonly int Tier;
        public readonly Workmanship Made;
        public Find(ArmKind kind, int tier, Workmanship made) { Kind = kind; Tier = tier; Made = made; }
    }

    /// <summary>What a won battle yields. By what the losers carried, not by a value as in the normal game.</summary>
    public static class Loot
    {
        /// <summary>Share of an arm of this kind that a man leaves behind for the winner.</summary>
        public static float Left(ArmKind kind, int dead, int captured, int fled) =>
            Math.Max(0, dead) * Tuning.DeadLeave + Math.Max(0, captured) * Tuning.CapturedLeave
            + Math.Max(0, fled) * (Tuning.ThrownAwayByFleeing.Contains(kind) ? Tuning.FleeingThrowAway : Tuning.FleeingDrop);

        /// <param name="holdsTheField">Whoever wins but has to go on at once finds nothing.</param>
        /// <param name="contribution">The winner's share of the victory, 0 to 1.</param>
        /// <param name="roll">Random numbers from 0 to 1; they only decide about the last arm of each kind.</param>
        public static ArmPile Yield(IEnumerable<Fallen> losers, bool holdsTheField, float contribution, Func<float> roll)
        {
            var pile = new ArmPile();
            if (!holdsTheField) return pile;
            float share = contribution > 0f ? Math.Min(1f, contribution) : 0f;
            var expected = new SortedDictionary<(ArmKind Kind, int Tier), float>();
            foreach (Fallen f in losers)
                foreach (var arm in f.Kit.PerMan)
                {
                    expected.TryGetValue(arm.Key, out float n);
                    expected[arm.Key] = n + arm.Value * Left(arm.Key.Kind, f.Dead, f.Captured, f.Fled) * share;
                }
            foreach (var e in expected)
            {
                int whole = (int)e.Value;
                pile.Add(e.Key.Kind, e.Key.Tier, whole + (roll() < e.Value - whole ? 1 : 0));
            }
            return pile;
        }

        /// <summary>
        /// Our own dead: their arms leave the ranks. Whoever holds the field finds most of them again, as spares. Returns how many came back.
        /// </summary>
        public static int OwnDead(Stock unit, ArmKind kind, int tier, int dead, bool holdsTheField)
        {
            int gone = unit.Break(kind, tier, dead), back = holdsTheField ? (int)(gone * Tuning.OwnFound + 0.5f) : 0;
            unit.AddSpares(kind, tier, back);
            return back;
        }

        /// <summary>
        /// The few pieces better than plain, taken out of the pile: a chance for each arm by its tier, so the best troops carry the best.
        /// </summary>
        public static List<Find> Finds(ArmPile pile, Func<float> roll)
        {
            var finds = new List<Find>();
            foreach (ArmKind kind in Arms.All)
                for (int tier = Tuning.TopTier; tier >= 1; tier--)
                    for (int n = pile[kind, tier]; n > 0; n--)
                    {
                        if (roll() >= Tuning.FineByTier[tier - 1]) continue;
                        float how = roll();
                        finds.Add(new Find(kind, tier, how < Tuning.LegendaryShare ? Workmanship.Legendary : how < Tuning.LegendaryShare + Tuning.MasterworkShare ? Workmanship.Masterwork : Workmanship.Fine));
                        pile.Take(kind, tier, 1);
                    }
            return finds;
        }

        /// <summary>What a trader gives for the pile.</summary>
        public static int Value(ArmPile pile)
        {
            float gold = 0f;
            foreach (ArmKind kind in Arms.All) for (int t = 1; t <= Tuning.TopTier; t++) gold += pile[kind, t] * Supply.Price(kind, t);
            return (int)(gold * Tuning.LootSellsFor);
        }
    }
}
