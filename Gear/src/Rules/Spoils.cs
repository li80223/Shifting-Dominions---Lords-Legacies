using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>What a man has besides arms. Counted and valued only: no wear, and units keep no stock of it.</summary>
    public enum Worn { Helmet, BodyArmour, Shoulders, Gloves, Boots, Harness, Horse }

    /// <summary>What an average man of a troop type wears and rides, as Kit is for his arms.</summary>
    public sealed class Dress
    {
        private readonly SortedDictionary<(Worn Kind, int Tier), float> _perMan = new SortedDictionary<(Worn, int), float>();

        public IEnumerable<KeyValuePair<(Worn Kind, int Tier), float>> PerMan => _perMan;

        public static Dress From(IReadOnlyList<IReadOnlyList<(Worn Kind, int Tier)>> sets)
        {
            var dress = new Dress();
            foreach (var set in sets)
                foreach (var piece in set)
                {
                    var key = (piece.Kind, ArmPile.Index(piece.Tier) + 1);
                    dress._perMan.TryGetValue(key, out float n); dress._perMan[key] = n + 1f / sets.Count;
                }
            return dress;
        }
    }

    /// <summary>Pieces of armour, harness and horses, by kind and tier.</summary>
    public sealed class SpoilPile
    {
        private readonly int[,] _count = new int[Spoils.All.Length, Tuning.TopTier];

        public int this[Worn kind, int tier] => _count[(int)kind, ArmPile.Index(tier)];
        public void Add(Worn kind, int tier, int count) => _count[(int)kind, ArmPile.Index(tier)] += Math.Max(0, count);
        public int Of(Worn kind) => Enumerable.Range(1, Tuning.TopTier).Sum(t => this[kind, t]);
        public int Total => Spoils.All.Sum(Of);
    }

    /// <summary>Armour and horses from a won battle. The same conditions as for arms (Loot).</summary>
    public static class Spoils
    {
        public static readonly Worn[] All = (Worn[])Enum.GetValues(typeof(Worn));

        public static int Price(Worn kind, int tier) => (int)Math.Round(Tuning.PriceByTier[ArmPile.Index(tier)] * Tuning.PriceOfWorn[(int)kind]);

        /// <summary>Pieces the winner gets of what each of these men had. Whoever flees keeps his armour on and his horse under him.</summary>
        public static float Left(Worn kind, int dead, int captured) =>
            Math.Max(0, dead) * (kind >= Worn.Harness ? Tuning.DeadLeaveHorse : Tuning.DeadLeaveArmour)
            + Math.Max(0, captured) * (kind >= Worn.Harness ? Tuning.CapturedLeaveHorse : Tuning.CapturedLeave);

        /// <param name="roll">Random numbers from 0 to 1; they only decide about the last piece of each kind.</param>
        public static SpoilPile Yield(IEnumerable<(Dress Dress, int Dead, int Captured)> losers, bool holdsTheField, float contribution, Func<float> roll)
        {
            var pile = new SpoilPile();
            if (!holdsTheField) return pile;
            float share = contribution > 0f ? Math.Min(1f, contribution) : 0f;
            var expected = new SortedDictionary<(Worn Kind, int Tier), float>();
            foreach (var l in losers)
                foreach (var piece in l.Dress.PerMan)
                {
                    expected.TryGetValue(piece.Key, out float n);
                    expected[piece.Key] = n + piece.Value * Left(piece.Key.Kind, l.Dead, l.Captured) * share;
                }
            foreach (var e in expected)
            {
                int whole = (int)e.Value;
                pile.Add(e.Key.Kind, e.Key.Tier, whole + (roll() < e.Value - whole ? 1 : 0));
            }
            return pile;
        }

        /// <summary>What a trader gives for all of it. Horses keep more of their price than used armour.</summary>
        public static int Value(SpoilPile pile) =>
            (int)All.Sum(k => Enumerable.Range(1, Tuning.TopTier).Sum(t => pile[k, t] * Price(k, t)) * (k == Worn.Horse ? Tuning.HorseSellsFor : Tuning.LootSellsFor));
    }
}
