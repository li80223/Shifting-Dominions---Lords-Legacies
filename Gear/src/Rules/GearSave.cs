using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulGear.Rules
{
    /// <summary>One weapon a hero carries. The item's id is kept to notice when something else lies in that slot now.</summary>
    public sealed class Carried
    {
        public string HeroId, ItemId;
        public int Slot;
        public Condition Condition;
    }

    /// <summary>Everything the module remembers between battles.</summary>
    public sealed class GearBook
    {
        public readonly List<Carried> Heroes = new List<Carried>();
        /// <summary>Heroes' damaged armour.</summary>
        public readonly ArmourBook Armour = new ArmourBook();
        /// <summary>By unit id, or by party id without the Units module.</summary>
        public readonly SortedDictionary<string, Stock> Stocks = new SortedDictionary<string, Stock>(StringComparer.Ordinal);
    }

    /// <summary>
    /// The book as short lines of text. The game can save a list of strings by itself, so a save needs no types of ours and can
    /// be read without this mod. New fields go at the end of a line.
    /// </summary>
    public static class GearSave
    {
        private const string Header = "gear 1";

        public static List<string> Write(GearBook book)
        {
            var lines = new List<string> { Header };
            foreach (Carried c in book.Heroes)
                lines.Add(string.Join(";", "h", Escape(c.HeroId), c.Slot.ToString(CultureInfo.InvariantCulture), Escape(c.ItemId), c.Condition.Wear.ToString("R", CultureInfo.InvariantCulture)));
            // "w" for worn armour. An empty hero means it lies in the baggage; an id can't be empty otherwise.
            foreach (WornPiece p in book.Armour.Pieces)
                lines.Add(string.Join(";", new[] { "w", Escape(p.Household), Escape(p.HeroId), p.Slot.ToString(CultureInfo.InvariantCulture), Escape(p.Kind.ItemId), Escape(p.Kind.Modifier) }
                    .Concat(p.Wear.Select(w => w.ToString("R", CultureInfo.InvariantCulture)))));
            foreach (KeyValuePair<string, Stock> stock in book.Stocks)
                foreach (KeyValuePair<ArmKind, Rack> rack in stock.Value.Racks)
                    lines.Add(string.Join(";", "s", Escape(stock.Key), rack.Key, rack.Value.Needed.ToString(CultureInfo.InvariantCulture), Numbers(rack.Value.InUse), Numbers(rack.Value.Spare), rack.Value.Tier.ToString(CultureInfo.InvariantCulture)));
            foreach (KeyValuePair<string, Stock> stock in book.Stocks)
                foreach (bool bolts in new[] { false, true })
                    foreach (ArrowKind kind in Enum.GetValues(typeof(ArrowKind)))
                        if ((bolts ? stock.Value.Bolts : stock.Value.Arrows)[kind] is int n && n > 0)
                            lines.Add(string.Join(";", bolts ? "b" : "a", Escape(stock.Key), kind, n.ToString(CultureInfo.InvariantCulture)));
            return lines;
        }

        /// <summary>Fills an empty book. Returns how many lines made no sense; those are skipped, never fatal.</summary>
        public static int Read(GearBook book, IEnumerable<string> lines)
        {
            int bad = 0;
            foreach (string line in lines ?? Enumerable.Empty<string>())
                if (line != null && !line.StartsWith("gear ", StringComparison.Ordinal) && !TryRead(book, line.Split(';'))) bad++;
            return bad;
        }

        private static bool TryRead(GearBook book, string[] f)
        {
            if (f[0] == "h" && f.Length >= 5 && Count(f[2], out int slot) && float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float wear))
            {
                book.Heroes.Add(new Carried { HeroId = Unescape(f[1]), Slot = slot, ItemId = Unescape(f[3]), Condition = new Condition(wear) });
                return true;
            }
            if (f[0] == "w" && f.Length >= 6 + WornPiece.Spots && Count(f[3], out int armourSlot) && f[4].Length > 0)
            {
                string hero = Unescape(f[2]);
                var piece = new WornPiece { Household = Unescape(f[1]), HeroId = hero.Length == 0 ? null : hero, Slot = armourSlot, Kind = new PieceKind(Unescape(f[4]), Unescape(f[5])) };
                for (int i = 0; i < WornPiece.Spots; i++)
                {
                    if (!float.TryParse(f[6 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out float spot) || float.IsNaN(spot)) return false;
                    piece.Wear[i] = PieceStats.Clamp(spot, 0f, 1f);
                }
                if (piece.HeroId != null && book.Armour.On(piece.HeroId, piece.Slot) != null) return false;
                if (!piece.Whole) book.Armour.Add(piece);
                return true;
            }
            if (f[0] == "s" && f.Length >= 6 && Enum.TryParse(f[2], out ArmKind arm) && Enum.IsDefined(typeof(ArmKind), arm)
                && Count(f[3], out int needed) && Counts(f[4], out int[] inUse) && Counts(f[5], out int[] spare))
            {
                Stock stock = StockOf(book, Unescape(f[1]));
                Rack rack = stock[arm];
                rack.Needed = needed;
                rack.Tier = f.Length > 6 && Count(f[6], out int tier) ? Math.Min(Tuning.TopTier, tier) : 0;
                inUse.CopyTo(rack.InUse, 0); spare.CopyTo(rack.Spare, 0);
                return true;
            }
            if ((f[0] == "a" || f[0] == "b") && f.Length >= 4 && Enum.TryParse(f[2], out ArrowKind kind) && Enum.IsDefined(typeof(ArrowKind), kind) && Count(f[3], out int count))
            {
                Stock stock = StockOf(book, Unescape(f[1]));
                (f[0] == "a" ? stock.Arrows : stock.Bolts).Add(kind, count);
                return true;
            }
            return false;
        }

        private static Stock StockOf(GearBook book, string id) => book.Stocks.TryGetValue(id, out Stock stock) ? stock : book.Stocks[id] = new Stock();

        private static string Numbers(int[] values) => string.Join(",", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        private static bool Count(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        private static bool Counts(string text, out int[] values)
        {
            string[] parts = text.Split(',');
            values = new int[Tuning.TopTier];
            if (parts.Length != values.Length) return false;
            for (int i = 0; i < parts.Length; i++) if (!Count(parts[i], out values[i])) return false;
            return true;
        }

        private static string Escape(string id) => Uri.EscapeDataString(id ?? "");
        private static string Unescape(string id) => Uri.UnescapeDataString(id);
    }
}
