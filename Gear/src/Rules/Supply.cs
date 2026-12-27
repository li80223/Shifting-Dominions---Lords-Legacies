using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    public enum Place { Village, Castle, Town }

    /// <summary>A settlement as a source of arms.</summary>
    public struct Source
    {
        public Place Place;
        public float Prosperity;
        /// <summary>What the Technology module says it can make, or -1 when nobody says: then our own rule counts.</summary>
        public int KnownTier;
        /// <summary>0 = whole, 1 = in ruins.</summary>
        public float Devastation;

        public int Tier => KnownTier >= 0 ? Math.Min(Tuning.TopTier, KnownTier) : Supply.GearTier(Place, Prosperity);
    }

    /// <summary>What was bought in one go.</summary>
    public sealed class Delivery
    {
        public readonly ArmPile Arms = new ArmPile();
        public int Arrows, Bolts, Gold;
    }

    /// <summary>What a settlement can make and sell to units, and how units take it.</summary>
    public static class Supply
    {
        /// <summary>While no Technology module says so.</summary>
        public static int GearTier(Place place, float prosperity)
        {
            if (place == Place.Village) return Tuning.VillageTier;
            if (place == Place.Castle) return Tuning.CastleTier;
            int tier = 1;
            foreach (float needed in Tuning.TownProsperityForTier) if (prosperity >= needed) tier++;
            return tier;
        }

        /// <summary>The best tier of this kind to be had there; 0 when they don't make it at all.</summary>
        public static int TierOf(Source source, ArmKind kind) =>
            source.Place < Tuning.MadeFrom[(int)kind] ? 0 : Math.Max(0, source.Tier);

        /// <summary>Arms a place can hand over in one day, whatever kind. Arrows count by the bundle.</summary>
        public static int PerDay(Source source) =>
            (int)(Tuning.ArmsPerDay[(int)source.Place] * (1f - PieceStats.Clamp(source.Devastation, 0f, 1f)) + 0.5f);

        public static int Price(ArmKind kind, int tier) => (int)Math.Round(Tuning.PriceByTier[ArmPile.Index(tier)] * Tuning.PriceOfKind[(int)kind]);

        /// <summary>
        /// One day's refill. Own spares first and free of charge. Then what men still lack is bought: the kind they should carry, or a relative
        /// that is made here, up to the tier the troop really carries (Stock.TierOf). What days and gold are left for goes into better arms for the poorest armed.
        /// </summary>
        public static Delivery Refill(Stock unit, int unitTier, Source source, int gold, int most = int.MaxValue)
        {
            var bought = new Delivery();
            int left = Math.Min(Math.Max(0, most), PerDay(source));
            unit.Refill(unitTier);

            // Those who lack most are served first.
            foreach (ArmGroup group in unit.Racks.Where(r => r.Value.Needed > 0).Select(r => Arms.GroupOf(r.Key)).Distinct().OrderByDescending(unit.Missing).ThenBy(g => g).ToList())
                foreach (ArmKind kind in unit.Racks.Where(r => Arms.GroupOf(r.Key) == group && r.Value.Needed > 0).OrderByDescending(r => r.Value.Needed - r.Value.Armed).Select(r => r.Key)
                    .Concat(Arms.All.Where(k => Arms.GroupOf(k) == group)).Distinct().ToList())
                    Buy(kind, Math.Min(unit.TierOf(kind, unitTier), TierOf(source, kind)), () => unit.Missing(group));
            unit.Refill(unitTier);

            // Arms well below the unit's tier are worth replacing; one step isn't.
            foreach (KeyValuePair<ArmKind, Rack> r in unit.Racks.Where(r => r.Value.Needed > 0).ToList())
            {
                int tier = Math.Min(unit.TierOf(r.Key, unitTier), TierOf(source, r.Key));
                Buy(r.Key, tier, () => Math.Max(0, unit.Racks.Where(o => o.Key == r.Key || Arms.GroupOf(o.Key) == Arms.GroupOf(r.Key) && o.Value.Needed == 0)
                    .Sum(o => o.Value.InUse.Take(Math.Max(0, tier - Tuning.WorthReplacing - 1)).Sum()) - r.Value.Spare[ArmPile.Index(tier)]));
            }
            unit.Improve(unitTier);
            return bought;

            void Buy(ArmKind kind, int tier, Func<int> wanted)
            {
                if (tier <= 0 || left <= 0) return;
                int price = Math.Max(1, Price(kind, tier)), n = Math.Min(Math.Min(wanted(), left), (gold - bought.Gold) / price);
                if (n <= 0) return;
                bought.Gold += n * price; left -= n;
                bought.Arms.Add(kind, tier, n);
                unit.AddSpares(kind, tier, n);
                unit.Refill(unitTier);
            }
        }

        /// <summary>
        /// Arrows or bolts, for a unit whose bows are of this tier, up to so many battles' worth. Points only where they can be forged, for units that are good enough to be given them;
        /// broad heads and plain ones anywhere. Doesn't touch the day's arms.
        /// </summary>
        public static Delivery RefillArrows(ArrowStock stock, int archers, int quiver, int unitTier, Source source, int gold, bool bolts = false)
        {
            var bought = new Delivery();
            int wanted = Math.Max(0, (int)(archers * quiver * Tuning.ReserveBattles) - stock.Total), bundles = (int)(PerDay(source) * Tuning.BundlesPerArm);
            int n = Math.Min(wanted, bundles * Tuning.Bundle);
            if (bolts && source.Place < Place.Castle) n = 0;
            bool points = unitTier >= Tuning.PointsFromTier && source.Tier >= Tuning.PointsFromTier;
            float price = points ? Tuning.PointPrice : Tuning.ArrowPrice;
            n = Math.Min(n, (int)(Math.Max(0, gold) / price));
            if (n <= 0) return bought;
            stock.Add(points ? ArrowKind.Bodkin : ArrowKind.Plain, n);
            bought.Gold = (int)Math.Ceiling(n * price);
            if (bolts) bought.Bolts = n; else bought.Arrows = n;
            return bought;
        }

        /// <summary>
        /// Turns loot into spares for these units, best trained or highest first in the list. First men without arms, then better arms for worse, then
        /// a reserve. What is left in the pile is for sale. Returns how many arms were taken.
        /// </summary>
        public static int FromLoot(ArmPile loot, IReadOnlyList<(Stock Unit, int Tier)> units)
        {
            int before = loot.Total;
            foreach (var (unit, tier) in units)
            {
                unit.Refill(tier);
                foreach (ArmGroup group in unit.Racks.Where(r => r.Value.Needed > 0).Select(r => Arms.GroupOf(r.Key)).Distinct().ToList())
                    foreach (ArmKind kind in Arms.All.Where(k => Arms.GroupOf(k) == group).OrderByDescending(k => unit[k].Needed).ToList())
                        foreach (int t in Stock.Order(unit.TierOf(kind, tier))) Move(unit, kind, t, unit.Missing(group));
                unit.Refill(tier);
            }
            foreach (var (unit, tier) in units)
                foreach (KeyValuePair<ArmKind, Rack> r in unit.Racks.Where(r => r.Value.Needed > 0).ToList())
                {
                    int own = unit.TierOf(r.Key, tier);
                    for (int t = ArmPile.Index(own) + 1; t > 1; t--) { Move(unit, r.Key, t, r.Value.InUse.Take(t - 1).Sum()); unit.Improve(tier); }
                    // A reserve of decent arms, so that the next battle doesn't empty the ranks.
                    int reserve = (int)Math.Ceiling(r.Value.Needed * Tuning.SpareShare);
                    for (int t = Tuning.TopTier; t >= Math.Max(1, own - Tuning.WorthReplacing); t--) Move(unit, r.Key, t, Math.Max(0, reserve - r.Value.Spare.Sum()));
                }
            return before - loot.Total;

            void Move(Stock unit, ArmKind kind, int t, int wanted) => unit.AddSpares(kind, t, loot.Take(kind, t, wanted));
        }
    }
}
