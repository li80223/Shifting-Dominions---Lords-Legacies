using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>One kind of armour piece: the item and its modifier, which the game keeps apart. Equal pieces of one kind can't be told apart.</summary>
    public readonly struct PieceKind : IEquatable<PieceKind>
    {
        public readonly string ItemId, Modifier;
        public PieceKind(string itemId, string modifier) { ItemId = itemId ?? ""; Modifier = modifier ?? ""; }
        public bool Equals(PieceKind other) => ItemId == other.ItemId && Modifier == other.Modifier;
        public override bool Equals(object other) => other is PieceKind kind && Equals(kind);
        public override int GetHashCode() => (ItemId ?? "").GetHashCode() * 31 + (Modifier ?? "").GetHashCode();
    }

    /// <summary>A piece on a hero, as the game has it now.</summary>
    public readonly struct WornSlot
    {
        public readonly string HeroId;
        public readonly int Slot;
        public readonly PieceKind Kind;
        public WornSlot(string heroId, int slot, PieceKind kind) { HeroId = heroId; Slot = slot; Kind = kind; }
    }

    /// <summary>One damaged piece. Whole ones have no record.</summary>
    public sealed class WornPiece
    {
        /// <summary>Body parts, in the order of the contracts: Head, Neck, Chest, Abdomen, Shoulders, Arms, Legs.</summary>
        public const int Spots = 7;

        /// <summary>Who it belongs to: the player's household, or a single lord. Loose pieces lie in that household's baggage or stash.</summary>
        public string Household;
        /// <summary>Null while nobody wears it.</summary>
        public string HeroId;
        public int Slot;
        public PieceKind Kind;
        /// <summary>By spot: 0 = whole, 1 = ruined.</summary>
        public readonly float[] Wear = new float[Spots];

        public float Total => Wear.Sum();
        public bool Whole => Wear.All(w => w <= 0f);
    }

    /// <summary>
    /// The damaged armour of heroes between battles. The game changes slots, baggage and stashes without telling us, so Match compares before
    /// anything is read. A record follows its kind of piece and never moves to another kind.
    /// </summary>
    public sealed class ArmourBook
    {
        private readonly List<WornPiece> _pieces = new List<WornPiece>();

        public IReadOnlyList<WornPiece> Pieces => _pieces;

        internal void Add(WornPiece piece) => _pieces.Add(piece);

        /// <summary>1 = as new. Also for whole pieces and those we know nothing of.</summary>
        public float Condition(string heroId, int slot, string itemId, int spot)
        {
            WornPiece piece = On(heroId, slot);
            return piece == null || piece.Kind.ItemId != itemId || spot < 0 || spot >= WornPiece.Spots ? 1f : 1f - piece.Wear[spot];
        }

        public WornPiece On(string heroId, int slot) => heroId == null ? null : _pieces.FirstOrDefault(p => p.HeroId == heroId && p.Slot == slot);

        /// <summary>
        /// After a battle: how a spot of the piece he wears stands now. A battle never mends, so the worse of the two counts, and saying it twice changes nothing.
        /// </summary>
        public void Set(string household, WornSlot worn, int spot, float condition)
        {
            if (string.IsNullOrEmpty(worn.HeroId) || string.IsNullOrEmpty(worn.Kind.ItemId) || spot < 0 || spot >= WornPiece.Spots || float.IsNaN(condition)) return;
            float wear = 1f - PieceStats.Clamp(condition, 0f, 1f);
            WornPiece piece = On(worn.HeroId, worn.Slot);
            if (piece != null && !piece.Kind.Equals(worn.Kind)) { TakeOff(piece); piece = null; }
            if (piece == null)
            {
                if (wear <= 0f) return;
                _pieces.Add(piece = new WornPiece { HeroId = worn.HeroId, Slot = worn.Slot, Kind = worn.Kind });
            }
            piece.Household = household ?? "";
            piece.Wear[spot] = Math.Max(piece.Wear[spot], wear);
        }

        /// <summary>
        /// Brings one household's records in line with what its heroes wear and what lies in its baggage and stashes. Damaged pieces that are gone
        /// (sold, lost, given away) are forgotten, the worst first. Of several equal pieces heroes wear the best: they can't be told apart, and nobody would choose the torn one.
        /// </summary>
        /// <param name="worn">Armour slots of every hero of the household that aren't empty.</param>
        /// <param name="loose">How many pieces of a kind it has besides those.</param>
        public void Match(string household, IEnumerable<WornSlot> worn, Func<PieceKind, int> loose)
        {
            household = household ?? "";
            var slots = new Dictionary<(string, int), PieceKind>();
            foreach (WornSlot s in worn) if (!string.IsNullOrEmpty(s.HeroId)) slots[(s.HeroId, s.Slot)] = s.Kind;

            foreach (WornPiece p in _pieces)
                if (p.HeroId != null && slots.TryGetValue((p.HeroId, p.Slot), out PieceKind now) && now.Equals(p.Kind)) p.Household = household;
                else if (p.HeroId != null && (p.Household == household || slots.Keys.Any(k => k.Item1 == p.HeroId))) { p.Household = household; TakeOff(p); }

            foreach (IGrouping<PieceKind, WornPiece> kind in _pieces.Where(p => p.Household == household).GroupBy(p => p.Kind).ToList())
            {
                List<(string HeroId, int Slot)> wearers = slots.Where(s => s.Value.Equals(kind.Key)).Select(s => s.Key).ToList();
                int copies = wearers.Count + Math.Max(0, loose(kind.Key));
                List<WornPiece> damaged = kind.OrderBy(p => p.Total).ToList();
                foreach (WornPiece gone in damaged.Skip(copies)) _pieces.Remove(gone);
                damaged = damaged.Take(copies).ToList();

                // Whole pieces have no record, so as many slots as there are whole ones stay without.
                int torn = Math.Max(0, wearers.Count - (copies - damaged.Count));
                List<WornPiece> on = damaged.Take(torn).ToList();
                foreach (WornPiece p in damaged.Skip(torn)) TakeOff(p);
                // Whoever wears one of these already keeps it; the rest go to the slots left over, those that had a damaged one first.
                var free = wearers.Where(w => !on.Any(p => p.HeroId == w.HeroId && p.Slot == w.Slot)).OrderBy(w => w.HeroId, StringComparer.Ordinal).ThenBy(w => w.Slot).ToList();
                foreach (WornPiece p in on.Where(p => p.HeroId == null)) { p.HeroId = free[0].HeroId; p.Slot = free[0].Slot; free.RemoveAt(0); }
            }
        }

        /// <summary>A hero is dead or gone for good, with what he wore.</summary>
        public void Forget(string heroId) { if (heroId != null) _pieces.RemoveAll(p => p.HeroId == heroId); }

        /// <summary>Items the game no longer knows, after a change of mods.</summary>
        public int DropUnknown(Func<string, bool> known) => _pieces.RemoveAll(p => !known(p.Kind.ItemId));

        /// <summary>
        /// Days on which somebody could look after it, on the march too. Needle and thread, a few rings or scales: only spots with light damage, and those until they are whole.
        /// </summary>
        public void MendInField(WornPiece piece, ArmourMade made, float days)
        {
            if (!(days > 0f)) return;
            for (int i = 0; i < WornPiece.Spots; i++)
                if (piece.Wear[i] <= Tuning.FieldMendsUpTo) piece.Wear[i] = Math.Max(0f, piece.Wear[i] - Tuning.FieldMendPerDay[(int)made] * days);
            if (piece.Whole) _pieces.Remove(piece);
        }

        /// <summary>What a smith does: everything on pieces up to his tier; on better ones only the worst of it. The price comes from Mending.Offer, before this.</summary>
        public void Mend(WornPiece piece, int pieceTier, int smithTier)
        {
            float leaves = Mending.Leaves(pieceTier, smithTier);
            for (int i = 0; i < WornPiece.Spots; i++) piece.Wear[i] = Math.Min(piece.Wear[i], leaves);
            if (piece.Whole) _pieces.Remove(piece);
        }

        private static void TakeOff(WornPiece piece) { piece.HeroId = null; piece.Slot = 0; }
    }

    /// <summary>What mending costs.</summary>
    public static class Mending
    {
        /// <summary>Wear that a smith can't take off. 1 = he can do nothing, 0 = as new.</summary>
        public static float Leaves(int pieceTier, int smithTier) => smithTier <= 0 ? 1f : smithTier >= pieceTier ? 0f : Tuning.PoorArmourRepairLeaves;

        /// <summary>
        /// Gold for one piece, 0 when there is nothing he can do. A share of its price, by how much of its protection he brings back:
        /// a ruined chest costs more than ruined sleeves.
        /// </summary>
        /// <param name="points">Armour points by spot; spots without any don't count.</param>
        public static int Offer(WornPiece piece, int price, IReadOnlyList<float> points, int pieceTier, int smithTier)
        {
            float leaves = Leaves(pieceTier, smithTier), all = 0f, back = 0f;
            for (int i = 0; i < WornPiece.Spots && i < points.Count; i++)
            {
                float p = Math.Max(0f, points[i]);
                all += p; back += p * Math.Max(0f, piece.Wear[i] - leaves);
            }
            return all <= 0f || back <= 0f ? 0 : Math.Max(1, (int)Math.Ceiling(Math.Max(0, price) * Tuning.ArmourRepairShare * back / all));
        }
    }
}
