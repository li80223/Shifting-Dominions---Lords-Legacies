using System;
using System.Collections.Generic;
using System.Globalization;

namespace OverhaulTechnology.Rules
{
    /// <summary>
    /// Everything we keep, as short lines of text: the game saves a list of strings by itself, so a save still opens without this module.
    /// Later versions only add fields at the end of a line, or new kinds of line.
    /// Version 1 had one craft per settlement; version 2 adds, behind it, days of peace and craft, ceiling and origin for each craft.
    /// </summary>
    public static class StateSave
    {
        private const string Header = "technology;2";

        public static List<string> Write(WorldStory story, IEnumerable<SettlementState> settlements, StoryTeller teller = null, Pressures pressures = null)
        {
            var lines = new List<string> { Header, Line("w", story.Branch, story.Reviews) };
            foreach (SettlementState s in settlements) lines.Add(Settlement(s));
            if (teller != null)
            {
                lines.Add(Line("t", teller.BranchDay, teller.LastDay));
                foreach (string id in teller.Done) lines.Add(Line("e", id));
                foreach (KeyValuePair<string, int> p in teller.Protected) lines.Add(Line("h", p.Key, p.Value));
            }
            // The reason comes last and loses its semicolons, so that it can't be taken for more fields.
            if (pressures != null)
                foreach (Pressure p in pressures.All) lines.Add(Line("p", p.Place, p.What, p.PerDay, p.DaysLeft, p.Reason.Replace(';', ',')));
            return lines;
        }

        /// <summary>Returns how many lines could not be read. The settlements in them start afresh.</summary>
        public static int Read(List<string> lines, out WorldStory story, out Dictionary<string, SettlementState> settlements) =>
            Read(lines, out story, out settlements, out _, out _);

        public static int Read(List<string> lines, out WorldStory story, out Dictionary<string, SettlementState> settlements, out StoryTeller teller, out Pressures pressures)
        {
            teller = new StoryTeller();
            pressures = new Pressures();
            story = new WorldStory();
            settlements = new Dictionary<string, SettlementState>();
            if (lines == null) return 0; // a save from before this module
            int bad = 0;
            foreach (string line in lines)
            {
                string[] f = (line ?? "").Split(';');
                if (f[0] == "technology") continue;
                if (f[0] == "w" && f.Length >= 3 && Known(f[1], out Branch branch) && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int reviews))
                    story = new WorldStory(branch, reviews);
                else if (f[0] == "s" && f.Length >= 6 && f[1].Length > 0 && Known(f[2], out SettlementKind kind)
                    && Number(f[3], out float craft) && Number(f[4], out float ceiling) && Number(f[5], out float devastation))
                    settlements[f[1]] = Detailed(f, kind, devastation) ?? new SettlementState(f[1], kind, craft, ceiling, devastation);
                else if (f[0] == "t" && f.Length >= 3 && Whole(f[1], out int since) && Whole(f[2], out int last))
                {
                    var read = new StoryTeller(since, last);
                    foreach (string id in teller.Done) read.Remember(id);
                    foreach (KeyValuePair<string, int> p in teller.Protected) read.Protect(p.Key, p.Value);
                    teller = read;
                }
                else if (f[0] == "e" && f.Length >= 2 && f[1].Length > 0) teller.Remember(f[1]);
                else if (f[0] == "h" && f.Length >= 3 && f[1].Length > 0 && Whole(f[2], out int until)) teller.Protect(f[1], until);
                else if (f[0] == "p" && f.Length >= 6 && Number(f[3], out float perDay) && Whole(f[4], out int days) && pressures.Change(f[1], f[2], perDay, days, f[5])) { }
                else bad++;
            }
            return bad;
        }

        /// <summary>
        /// Lines for the workshops and their orders, for a list of their own beside the one above. Names come last in a line and lose their semicolons.
        /// </summary>
        public static List<string> WriteShops(IEnumerable<Workshop> shops)
        {
            var lines = new List<string> { "workshops;1" };
            foreach (Workshop w in shops)
            {
                lines.Add(Line("k", w.Id, w.Kind, w.PlayerOwned ? 1 : 0, w.Capital, w.Choice.HasValue ? w.Choice.Value.ToString() : "-", w.Profit, w.LosingDays, w.DaysHere, w.State == ShopState.Closed ? 1 : 0, Plain(w.Owner)));
                foreach (Order o in w.Orders) lines.Add(Line("o", w.Id, o.Good, o.Wanted, o.Made, o.PriceEach, o.DaysLeft, Plain(o.Buyer)));
            }
            return lines;
        }

        /// <summary>Returns how many lines could not be read.</summary>
        public static int ReadShops(List<string> lines, out Dictionary<string, Workshop> shops)
        {
            shops = new Dictionary<string, Workshop>();
            if (lines == null) return 0;
            int bad = 0;
            foreach (string line in lines)
            {
                string[] f = (line ?? "").Split(';');
                if (f[0] == "workshops") continue;
                Good good = default;
                if (f[0] == "k" && f.Length >= 11 && f[1].Length > 0 && Known(f[2], out ShopKind kind) && Number(f[4], out float capital) && (f[5] == "-" || Known(f[5], out good))
                    && Number(f[6], out float profit) && Whole(f[7], out int losing) && Whole(f[8], out int here))
                {
                    var shop = new Workshop(f[1], kind, f[10], f[3] == "1", capital);
                    shop.Restore(f[5] == "-" ? (Good?)null : good, profit, losing, here, f[9] == "1");
                    shops[f[1]] = shop;
                }
                else if (f[0] == "o" && f.Length >= 8 && shops.TryGetValue(f[1], out Workshop owner) && Known(f[2], out good) && Number(f[3], out float wanted)
                    && Number(f[4], out float made) && Number(f[5], out float price) && Whole(f[6], out int days))
                    owner.Orders.Add(new Order { Good = good, Wanted = wanted, Made = made, PriceEach = price, DaysLeft = days, Buyer = f[7] });
                else bad++;
            }
            return bad;
        }

        private static string Plain(string name) => (name ?? "").Replace(';', ',');

        private const int FirstCraft = 7;

        private static string Settlement(SettlementState s)
        {
            var f = new object[FirstCraft + 3 * SettlementState.Fields];
            f[0] = "s"; f[1] = s.Id; f[2] = s.Kind; f[3] = s.Craft; f[4] = s.Ceiling; f[5] = s.Devastation; f[6] = s.PeaceDays;
            for (int i = 0; i < SettlementState.Fields; i++)
            {
                f[FirstCraft + i] = s.CraftOf((CraftField)i);
                f[FirstCraft + SettlementState.Fields + i] = s.CeilingOf((CraftField)i);
                f[FirstCraft + 2 * SettlementState.Fields + i] = s.OriginOf((CraftField)i);
            }
            return Line(f);
        }

        /// <summary>Null for a line of version 1, or one whose later fields are damaged: its first fields still count.</summary>
        private static SettlementState Detailed(string[] f, SettlementKind kind, float devastation)
        {
            const int n = SettlementState.Fields;
            if (f.Length < FirstCraft + 3 * n || !int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int peace)) return null;
            var all = new float[3][];
            for (int k = 0; k < 3; k++)
            {
                all[k] = new float[n];
                for (int i = 0; i < n; i++) if (!Number(f[FirstCraft + k * n + i], out all[k][i])) return null;
            }
            return new SettlementState(f[1], kind, all[0], all[1], all[2], devastation, peace);
        }

        private static string Line(params object[] fields)
        {
            var text = new string[fields.Length];
            for (int i = 0; i < fields.Length; i++) text[i] = fields[i] is float f ? f.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(fields[i], CultureInfo.InvariantCulture);
            return string.Join(";", text);
        }

        private static bool Known<T>(string text, out T value) where T : struct => Enum.TryParse(text, out value) && Enum.IsDefined(typeof(T), value);

        private static bool Whole(string text, out int value) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

        private static bool Number(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
