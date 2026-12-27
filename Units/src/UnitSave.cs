using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OverhaulUnits
{
    /// <summary>
    /// The store as short lines of text. The game already saves lists of strings for itself, so a save holds no types of ours
    /// and doesn't need the mod to be read.
    /// </summary>
    public static class UnitSave
    {
        private const string Head = "OverhaulUnits";
        private const int Version = 1;
        /// <summary>Fields every version has. Fields 13 (path) and 14 (blooded) came with promotion, 15 (peak) with regrouping.</summary>
        private const int Fields = 12;

        public static List<string> Write(UnitStore store)
        {
            var lines = new List<string> { string.Join("\t", Head, Version, store.NextNumber) };
            foreach (Unit u in store.All)
                lines.Add(string.Join("\t", new[]
                {
                    N(u.Number), u.PartyId, u.CultureId, u.TroopId, N(u.Men), N(u.Wounded), N(u.FullStrength),
                    u.Training.ToString("R", CultureInfo.InvariantCulture), N(u.GearTier), N(u.Away),
                    u.SinceDay.ToString("R", CultureInfo.InvariantCulture), UnitStore.Clean(u.Name),
                    UnitStore.Clean(u.Path), u.Blooded ? "1" : "0", N(u.Peak)
                }));
            return lines;
        }

        /// <summary>
        /// Replaces the store's contents. Returns how many lines could not be read; the next reconcile gives those men new units.
        /// </summary>
        public static int Read(UnitStore store, IList<string> lines)
        {
            var units = new Dictionary<int, Unit>();
            int next = 1, bad = 0;
            for (int i = 0; lines != null && i < lines.Count; i++)
            {
                string[] f = (lines[i] ?? "").Split('\t');
                if (i == 0 && f[0] == Head)
                {
                    if (f.Length < 3 || !I(f[2], out next)) bad++;
                    continue;
                }
                Unit u = One(f);
                if (u == null || units.ContainsKey(u.Number)) bad++;
                else units.Add(u.Number, u);
            }
            store.Restore(units.Values, next);
            return bad;
        }

        private static Unit One(string[] f)
        {
            // An earlier version has fewer fields, and a later one may add some at the end.
            if (f.Length < Fields || f[1].Length == 0 || f[3].Length == 0) return null;
            if (!I(f[0], out int number) || !I(f[4], out int men) || !I(f[5], out int wounded) || !I(f[6], out int full)
                || !float.TryParse(f[7], NumberStyles.Float, CultureInfo.InvariantCulture, out float training)
                || !I(f[8], out int gear) || !I(f[9], out int away)
                || !double.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out double since)) return null;
            if (number <= 0 || full <= 0 || men < 0 || men > full || wounded < 0 || wounded > men || away < 0 || double.IsNaN(since)) return null;
            return new Unit
            {
                Number = number, PartyId = f[1], CultureId = f[2], TroopId = f[3], Men = men, Wounded = wounded, FullStrength = full,
                Training = UnitRules.Clamp01(training), GearTier = gear, Away = Math.Min(away, full - men), SinceDay = since,
                Name = f[11].Length == 0 ? Unit.IdOf(number) : f[11],
                Path = f.Length > 12 ? f[12] : "", Blooded = f.Length > 13 && f[13] == "1",
                Peak = f.Length > 14 && I(f[14], out int peak) ? Math.Max(men, Math.Min(full, peak)) : men
            };
        }

        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        private static bool I(string text, out int n) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
    }
}
