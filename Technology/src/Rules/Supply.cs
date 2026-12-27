using System;
using System.Collections.Generic;


namespace OverhaulTechnology.Rules
{
    public enum SupplyKind { Gear, Repair, Weapons, Armour, Bows, Troops, NobleTroops, Horses, SiegeWorks }

    public enum SupplyReason { NotLimited, NeverKnew, LostCraft, InRuins, UnderSiege, NoBreeders, BreedersLooted }

    /// <summary>What holds one kind of supply back, and how far it could go without that.</summary>
    public readonly struct SupplyLimit
    {
        public readonly SupplyKind Kind;
        public readonly int Now, Without;
        public readonly SupplyReason Reason;
        public SupplyLimit(SupplyKind kind, int now, int without, SupplyReason reason) { Kind = kind; Now = now; Without = without; Reason = reason; }
    }

    public readonly struct SupplyChange
    {
        public readonly string SettlementId;
        public readonly SupplyKind Kind;
        public readonly int Old, New;
        public readonly SupplyReason Reason;
        public SupplyChange(string settlementId, SupplyKind kind, int old, int now, SupplyReason reason)
        {
            SettlementId = settlementId; Kind = kind; Old = old; New = now; Reason = reason;
        }
    }

    /// <summary>What the game knows about a settlement today and we don't keep.</summary>
    public readonly struct SupplyFacts
    {
        public readonly bool Besieged;
        /// <summary>Villages bound to it that breed horses, and how many of those lie looted.</summary>
        public readonly int Breeders, BreedersLooted;
        public SupplyFacts(bool besieged, int breeders, int breedersLooted) { Besieged = besieged; Breeders = breeders; BreedersLooted = breedersLooted; }
    }

    /// <summary>What a settlement can supply today, as plain numbers: tiers from 0 to 6, or 0 and 1 for yes and no. Never changes once made.</summary>
    public sealed class Supply
    {
        public static readonly SupplyKind[] Kinds = (SupplyKind[])Enum.GetValues(typeof(SupplyKind));
        private readonly int[] _now = new int[Kinds.Length];

        public string SettlementId { get; }
        public float Devastation { get; }
        public IReadOnlyList<SupplyLimit> Limits { get; }

        public int this[SupplyKind kind] => _now[(int)kind];
        public int GearTier => this[SupplyKind.Gear];
        public int RepairTier => this[SupplyKind.Repair];
        public int TroopTier => this[SupplyKind.Troops];
        public bool NobleTroops => this[SupplyKind.NobleTroops] > 0;
        public bool Horses => this[SupplyKind.Horses] > 0;

        public Supply(SettlementState s, SupplyFacts facts)
        {
            SettlementId = s.Id;
            Devastation = s.Devastation;
            var limits = new List<SupplyLimit>();
            foreach (SupplyKind kind in Kinds)
            {
                int now = Of(kind, f => s.CraftOf(f) * (1f - s.Devastation), facts);
                int whole = Of(kind, s.CraftOf, facts), origin = Of(kind, s.OriginOf, facts);
                SupplyReason reason = SupplyReason.NotLimited;
                int without = now;
                bool besiegedOut = facts.Besieged && NeedsRoads(kind) && now > Floor(kind);
                if (besiegedOut) { without = now; now = Floor(kind); reason = SupplyReason.UnderSiege; }
                else if (kind == SupplyKind.Horses && now == 0 && facts.Breeders > 0 && facts.BreedersLooted >= facts.Breeders) { without = 1; reason = SupplyReason.BreedersLooted; }
                else if (kind == SupplyKind.Horses && facts.Breeders == 0) reason = SupplyReason.NoBreeders;
                else if (now < whole) { without = whole; reason = SupplyReason.InRuins; }
                else if (now < origin) { without = origin; reason = SupplyReason.LostCraft; }
                else if (now < Best(kind)) reason = SupplyReason.NeverKnew;
                _now[(int)kind] = now;
                if (reason != SupplyReason.NotLimited) limits.Add(new SupplyLimit(kind, now, without, reason));
            }
            Limits = limits;
        }

        public SupplyReason WhyNot(SupplyKind kind)
        {
            foreach (SupplyLimit limit in Limits) if (limit.Kind == kind) return limit.Reason;
            return SupplyReason.NotLimited;
        }

        private static int Of(SupplyKind kind, Func<CraftField, float> craft, SupplyFacts facts)
        {
            int Tier(CraftField f) => (int)(craft(f) + 0.0001f);
            int gear = (int)((craft(CraftField.Smithing) + craft(CraftField.Armour) + craft(CraftField.Bows)) / 3f + 0.0001f);
            int soldier = Math.Min(Tier(CraftField.Smithing), Tier(CraftField.Armour));
            switch (kind)
            {
                case SupplyKind.Gear: return gear;
                case SupplyKind.Repair: return gear == 0 ? 0 : Math.Min((int)Tuning.MaxCraft, gear + Tuning.RepairAhead);
                case SupplyKind.Weapons: return Tier(CraftField.Smithing);
                case SupplyKind.Armour: return Tier(CraftField.Armour);
                case SupplyKind.Bows: return Tier(CraftField.Bows);
                case SupplyKind.Troops: return Math.Max(1, soldier);
                case SupplyKind.NobleTroops: return soldier >= Tuning.NobleTroopsTier ? 1 : 0;
                case SupplyKind.SiegeWorks: return Tier(CraftField.Building);
                default: return facts.Breeders > facts.BreedersLooted && craft(CraftField.Horses) >= Tuning.HorsesFromCraft ? 1 : 0;
            }
        }

        private static bool NeedsRoads(SupplyKind kind) => kind == SupplyKind.Troops || kind == SupplyKind.NobleTroops || kind == SupplyKind.Horses;
        private static int Floor(SupplyKind kind) => kind == SupplyKind.Troops ? 1 : 0;
        private static int Best(SupplyKind kind) => kind == SupplyKind.NobleTroops || kind == SupplyKind.Horses ? 1 : (int)Tuning.MaxCraft;
    }

    /// <summary>
    /// The latest supply of every settlement. Update on the main thread; reading is safe on any thread, because a
    /// finished answer never changes. An unknown settlement gives null: use your own rule then.
    /// </summary>
    public sealed class SupplyBook
    {
        private volatile Dictionary<string, Supply> _all = new Dictionary<string, Supply>();

        /// <summary>One for each number that changed, after all of them are in the book.</summary>
        public event Action<SupplyChange> Changed;

        public Supply Of(string settlementId) => settlementId != null && _all.TryGetValue(settlementId, out Supply found) ? found : null;

        /// <summary>The first look at a settlement is no change.</summary>
        public void Update(IEnumerable<Supply> today)
        {
            Dictionary<string, Supply> old = _all;
            var next = new Dictionary<string, Supply>(old);
            var changes = new List<SupplyChange>();
            foreach (Supply now in today)
            {
                next[now.SettlementId] = now;
                if (!old.TryGetValue(now.SettlementId, out Supply before)) continue;
                foreach (SupplyKind kind in Supply.Kinds)
                    if (before[kind] != now[kind])
                        // A gain has no limit to blame: it names what held it back until now.
                        changes.Add(new SupplyChange(now.SettlementId, kind, before[kind], now[kind], now[kind] < before[kind] ? now.WhyNot(kind) : before.WhyNot(kind)));
            }
            _all = next;
            foreach (SupplyChange change in changes) Changed?.Invoke(change);
        }
    }
}
