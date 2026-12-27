using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>One kind of arm in a unit: how many are in use and how many lie spare, by tier. Index 0 is tier 1.</summary>
    public sealed class Rack
    {
        /// <summary>Men who should carry this kind.</summary>
        public int Needed;
        /// <summary>The tier of this kind that the troop type really carries. 0 = not known; then the unit's tier counts.</summary>
        public int Tier;
        public readonly int[] InUse = new int[Tuning.TopTier], Spare = new int[Tuning.TopTier];

        public int Armed => InUse.Sum();
        public int Total => Armed + Spare.Sum();
    }

    /// <summary>
    /// The generic arms of one unit, or of a whole party when the Units module is missing. Soldiers have no weapon of their own:
    /// one sword of a tier is as good as another, and a lost one is replaced from the spares.
    /// A man may carry a relative of what he should (Arms.CanStandIn), so who is missing something is counted by group.
    /// </summary>
    public sealed class Stock
    {
        private readonly SortedDictionary<ArmKind, Rack> _racks = new SortedDictionary<ArmKind, Rack>();

        /// <summary>The unit's arrows and bolts.</summary>
        public readonly ArrowStock Arrows = new ArrowStock(), Bolts = new ArrowStock();

        public IEnumerable<KeyValuePair<ArmKind, Rack>> Racks => _racks;

        public Rack this[ArmKind kind] => _racks.TryGetValue(kind, out Rack rack) ? rack : _racks[kind] = new Rack();

        /// <summary>
        /// What a man of this unit should have of this kind: the tier his troop type carries, not the troop's own. A relative goes by the kinds it
        /// stands in for. unitTier only counts when nobody said what the troop carries.
        /// </summary>
        public int TierOf(ArmKind kind, int unitTier)
        {
            if (_racks.TryGetValue(kind, out Rack own) && own.Needed > 0 && own.Tier > 0) return own.Tier;
            int known = Group(Arms.GroupOf(kind)).Where(r => r.Needed > 0).Select(r => r.Tier).DefaultIfEmpty(0).Max();
            return known > 0 ? known : unitTier;
        }

        /// <summary>Sets what these men should carry, by kind and tier, from what their troop type carries in the game.</summary>
        public void Carry(Kit kit, int men)
        {
            Resize(kit.Needed(men));
            foreach (KeyValuePair<ArmKind, int> t in kit.Tiers()) this[t.Key].Tier = t.Value;
        }

        private IEnumerable<Rack> Group(ArmGroup group) => _racks.Where(r => Arms.GroupOf(r.Key) == group).Select(r => r.Value);

        /// <summary>Men without any arm of this group who should have one.</summary>
        public int Missing(ArmGroup group) => Math.Max(0, Group(group).Sum(r => r.Needed) - Group(group).Sum(r => r.Armed));

        public int Total => _racks.Values.Sum(r => r.Total);

        /// <summary>Takes arms out of use: broken, or gone with the man who carried them. Returns how many there really were.</summary>
        public int Break(ArmKind kind, int tier, int count)
        {
            Rack rack = this[kind];
            int gone = Math.Max(0, Math.Min(count, rack.InUse[Index(tier)]));
            rack.InUse[Index(tier)] -= gone;
            return gone;
        }

        public void AddSpares(ArmKind kind, int tier, int count) => this[kind].Spare[Index(tier)] += Math.Max(0, count);

        /// <summary>
        /// Hands out spares to men without: first the kind they should carry, of the tier they should have (TierOf), then the nearest below, then the nearest
        /// above; only when none of that kind are left a relative, by the same rule. Returns how many got one.
        /// </summary>
        public int Refill(int unitTier)
        {
            int given = 0;
            foreach (ArmGroup group in _racks.Keys.Select(Arms.GroupOf).Distinct().ToList())
            {
                var racks = _racks.Where(r => Arms.GroupOf(r.Key) == group).ToList();
                foreach (var r in racks) given += Hand(r.Value, TierOf(r.Key, unitTier), Math.Min(Missing(group), Math.Max(0, r.Value.Needed - r.Value.Armed)));
                foreach (int tier in Order(racks.Max(r => TierOf(r.Key, unitTier))))
                    foreach (Rack rack in racks.Select(r => r.Value)) given += Hand(rack, tier, Missing(group), only: true);
            }
            return given;
        }

        private static int Hand(Rack rack, int unitTier, int wanted, bool only = false)
        {
            int given = 0;
            foreach (int tier in only ? new[] { unitTier } : Order(unitTier))
            {
                int take = Math.Min(wanted - given, rack.Spare[Index(tier)]);
                if (take <= 0) continue;
                rack.Spare[Index(tier)] -= take; rack.InUse[Index(tier)] += take; given += take;
            }
            return given;
        }

        /// <summary>The unit's own tier first, then the nearest below, then the nearest above.</summary>
        internal static IEnumerable<int> Order(int unitTier)
        {
            int own = Index(unitTier) + 1;
            return Enumerable.Range(1, Tuning.TopTier).OrderBy(t => t <= own ? own - t : Tuning.TopTier + t);
        }

        /// <summary>
        /// Swaps poorer arms in use for better spares, up to the tier they should have (TierOf); the poorer ones become spares. The same kind for the same kind, and
        /// what a man should carry for the relative that stood in for it. Returns how many.
        /// </summary>
        public int Improve(int unitTier)
        {
            int swapped = 0;
            foreach (KeyValuePair<ArmKind, Rack> r in _racks)
            {
                Rack good = r.Value;
                foreach (Rack bad in Group(Arms.GroupOf(r.Key)).OrderBy(b => b != good))
                    for (int better = Index(TierOf(r.Key, unitTier)); better > 0; better--)
                        for (int worse = 0; worse < better; worse++)
                        {
                            int n = Math.Min(good.Spare[better], bad.InUse[worse]);
                            if (bad != good) n = Math.Min(n, Math.Min(good.Needed - good.Armed, bad.Armed - bad.Needed));
                            if (n <= 0) continue;
                            good.Spare[better] -= n; good.InUse[better] += n; bad.InUse[worse] -= n; bad.Spare[worse] += n; swapped += n;
                        }
            }
            return swapped;
        }

        /// <summary>
        /// Men leave with nothing: their arms go to the spares, the worst first. Men who join only raise what is needed.
        /// needed: how many of the unit's men should now carry each kind.
        /// </summary>
        public void Resize(IReadOnlyDictionary<ArmKind, int> needed)
        {
            foreach (KeyValuePair<ArmKind, int> n in needed) this[n.Key].Needed = Math.Max(0, n.Value);
            foreach (KeyValuePair<ArmKind, Rack> r in _racks) if (!needed.ContainsKey(r.Key)) r.Value.Needed = 0;
            foreach (ArmGroup group in _racks.Keys.Select(Arms.GroupOf).Distinct())
            {
                int over = Group(group).Sum(r => r.Armed) - Group(group).Sum(r => r.Needed);
                for (int pass = 0; pass < 2; pass++) // first the kinds there are too many of
                    for (int t = 0; t < Tuning.TopTier; t++)
                        foreach (Rack rack in Group(group))
                        {
                            int back = Math.Max(0, Math.Min(Math.Min(over, rack.InUse[t]), pass == 0 ? rack.Armed - rack.Needed : over));
                            rack.InUse[t] -= back; rack.Spare[t] += back; over -= back;
                        }
            }
        }

        /// <summary>
        /// Men go: takes out what they carry and their share of the spares and arrows, evenly over the tiers, as a stock of its own. This stock keeps the
        /// rest. All men: everything. unitMen: how many the unit had before.
        /// </summary>
        public Stock Split(int men, int unitMen)
        {
            var gone = new Stock();
            double share = unitMen <= 0 ? 0 : Math.Max(0, Math.Min(men, unitMen)) / (double)unitMen;
            foreach (KeyValuePair<ArmKind, Rack> r in _racks)
            {
                Rack to = gone[r.Key];
                to.Tier = r.Value.Tier;
                to.Needed = Part(r.Value.Needed); r.Value.Needed -= to.Needed;
                Move(r.Value.InUse, to.InUse); Move(r.Value.Spare, to.Spare);
            }
            foreach (var (from, to) in new[] { (Arrows, gone.Arrows), (Bolts, gone.Bolts) })
                foreach (ArrowKind kind in (ArrowKind[])Enum.GetValues(typeof(ArrowKind)))
                {
                    to.Add(kind, from.Take(kind, Part(from[kind])));
                }
            // Rounding can leave a kind with one arm more than men.
            Settle(); gone.Settle();
            return gone;

            int Part(int n) => (int)Math.Floor(n * share + 0.5);
            void Move(int[] from, int[] to)
            {
                int sum = 0, moved = 0;
                for (int t = 0; t < from.Length; t++) { sum += from[t]; to[t] = Math.Min(from[t], Part(sum) - moved); moved += to[t]; from[t] -= to[t]; }
            }
        }

        /// <summary>Men come, with all they bring.</summary>
        public void Join(Stock other)
        {
            if (other == null || other == this) return;
            foreach (KeyValuePair<ArmKind, Rack> r in other._racks)
            {
                Rack own = this[r.Key], brought = r.Value;
                if (brought.Needed > 0 && brought.Tier > 0)
                    own.Tier = own.Needed <= 0 || own.Tier <= 0 ? brought.Tier : (int)Math.Ceiling((own.Tier * own.Needed + brought.Tier * brought.Needed) / (double)(own.Needed + brought.Needed) - 0.501);
                own.Needed += brought.Needed;
                for (int t = 0; t < Tuning.TopTier; t++) { own.InUse[t] += brought.InUse[t]; own.Spare[t] += brought.Spare[t]; }
            }
            foreach (ArrowKind kind in (ArrowKind[])Enum.GetValues(typeof(ArrowKind))) { Arrows.Add(kind, other.Arrows[kind]); Bolts.Add(kind, other.Bolts[kind]); }
            Settle();
        }

        private void Settle() => Resize(_racks.ToDictionary(r => r.Key, r => r.Value.Needed));

        /// <summary>
        /// For a promotion of some men, or all: what they need as the new troop, by kind and at least the tier he carries, from their own arms and the
        /// unit's spares. Never from the hands of those who stay. They leave their old arms as spares. The result is the men's new stock, for the unit they
        /// go to (Join). Null, and nothing changes, when there isn't enough for all of them.
        /// </summary>
        public Stock TryEquip(Kit troop, int men, int unitMen)
        {
            if (men <= 0 || men > unitMen) return null;
            Stock rest = Copy(), own = rest.Split(men, unitMen), equipped = new Stock();
            foreach (KeyValuePair<ArmKind, Rack> r in own._racks)
                for (int t = 0; t < Tuning.TopTier; t++) rest.AddSpares(r.Key, t + 1, r.Value.InUse[t] + r.Value.Spare[t]);
            equipped.Carry(troop, men);
            foreach (ArmGroup group in equipped._racks.Keys.Select(Arms.GroupOf).Distinct().ToList())
            {
                // The poorest that will do, so that better ones stay for the next promotion. Their own kind first, then what can stand in.
                List<ArmKind> kinds = Arms.All.Where(k => Arms.GroupOf(k) == group).ToList();
                int best = kinds.Where(k => equipped[k].Needed > 0).Select(k => equipped[k].Tier).DefaultIfEmpty(1).Max();
                foreach (ArmKind kind in kinds) Give(kind, equipped[kind].Tier, () => equipped[kind].Needed - equipped[kind].Armed);
                foreach (ArmKind kind in kinds) Give(kind, best, () => equipped.Missing(group));
                if (equipped.Missing(group) > 0) return null;
            }
            foreach (ArrowKind kind in (ArrowKind[])Enum.GetValues(typeof(ArrowKind))) { equipped.Arrows.Add(kind, own.Arrows[kind]); equipped.Bolts.Add(kind, own.Bolts[kind]); }
            _racks.Clear();
            foreach (KeyValuePair<ArmKind, Rack> r in rest._racks) _racks[r.Key] = r.Value;
            foreach (ArrowKind kind in (ArrowKind[])Enum.GetValues(typeof(ArrowKind))) { Arrows.Take(kind, Arrows[kind] - rest.Arrows[kind]); Bolts.Take(kind, Bolts[kind] - rest.Bolts[kind]); }
            return equipped;

            void Give(ArmKind kind, int least, Func<int> wanted)
            {
                for (int t = Index(least); t < Tuning.TopTier; t++)
                {
                    int n = Math.Max(0, Math.Min(rest[kind].Spare[t], wanted()));
                    rest[kind].Spare[t] -= n; equipped[kind].InUse[t] += n;
                }
            }
        }

        /// <summary>How many of these men could be promoted now, 0 to men. Changes nothing.</summary>
        public int CanEquip(Kit troop, int men, int unitMen)
        {
            for (int n = Math.Min(men, unitMen); n > 0; n--) if (Copy().TryEquip(troop, n, unitMen) != null) return n;
            return 0;
        }

        private Stock Copy()
        {
            var copy = new Stock();
            foreach (KeyValuePair<ArmKind, Rack> r in _racks)
            {
                Rack to = copy[r.Key];
                to.Needed = r.Value.Needed; to.Tier = r.Value.Tier;
                r.Value.InUse.CopyTo(to.InUse, 0); r.Value.Spare.CopyTo(to.Spare, 0);
            }
            foreach (ArrowKind kind in (ArrowKind[])Enum.GetValues(typeof(ArrowKind))) { copy.Arrows.Add(kind, Arrows[kind]); copy.Bolts.Add(kind, Bolts[kind]); }
            return copy;
        }

        /// <summary>Share of the men who have every arm they should carry, as far as the numbers tell. 1 for a unit that needs none.</summary>
        public float ShareArmed => _racks.GroupBy(r => Arms.GroupOf(r.Key)).Select(g => (Needed: g.Sum(r => r.Value.Needed), Armed: g.Sum(r => r.Value.Armed)))
            .Where(g => g.Needed > 0).Select(g => Math.Min(1f, (float)g.Armed / g.Needed)).DefaultIfEmpty(1f).Min();

        /// <summary>Average tier of what is in use; 0 when nothing is.</summary>
        public float AverageTier
        {
            get
            {
                int arms = _racks.Values.Sum(r => r.Armed);
                return arms == 0 ? 0f : (float)_racks.Values.Sum(r => r.InUse.Select((n, i) => n * (i + 1)).Sum()) / arms;
            }
        }

        private static int Index(int tier) => ArmPile.Index(tier);
    }
}
