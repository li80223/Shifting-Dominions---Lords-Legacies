using System;
using System.Collections.Generic;
using System.Globalization;

namespace OverhaulAftermath.Rules
{
    /// <summary>
    /// What we remember, as short lines of text. The game already saves lists of strings for itself, so a save holds no types of
    /// ours and doesn't need the mod to be read. Tiredness and sickness aren't saved yet: both are off.
    /// </summary>
    public static class AftermathSave
    {
        private const string Head = "OverhaulAftermath";
        private const int Version = 1;

        public static List<string> Write(IEnumerable<KeyValuePair<string, WoundedMen>> parties, IEnumerable<KeyValuePair<string, HeroInjuries>> heroes)
        {
            var lines = new List<string> { Head + "\t" + Version };
            foreach (var p in parties)
                if (p.Value.Total > 0) lines.Add(string.Join("\t", "party", p.Key, N(p.Value.Total), F(p.Value.Serious)));
            foreach (var h in heroes)
                foreach (HeroInjury i in h.Value.All)
                    lines.Add(string.Join("\t", "hero", h.Key, i.Kind, i.Stage, F(i.DaysLeft), F(i.Days), i.WasOrIsOld ? "1" : "0"));
            return lines;
        }

        /// <summary>Fills both lists anew. Returns how many lines could not be read; those wounded count as unknown again.</summary>
        public static int Read(IEnumerable<string> lines, IDictionary<string, WoundedMen> parties, IDictionary<string, HeroInjuries> heroes)
        {
            parties.Clear(); heroes.Clear();
            int bad = 0;
            foreach (string line in lines ?? new string[0])
            {
                string[] f = (line ?? "").Split('\t');
                if (f[0] == Head) continue;
                if (!(f[0] == "party" ? Party(f, parties) : f[0] == "hero" && Hero(f, heroes))) bad++;
            }
            return bad;
        }

        // A later version may add fields at the end.
        private static bool Party(string[] f, IDictionary<string, WoundedMen> parties)
        {
            if (f.Length < 4 || f[1].Length == 0 || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int total) || !Number(f[3], out float serious)) return false;
            parties[f[1]] = new WoundedMen(total, serious);
            return true;
        }

        private static bool Hero(string[] f, IDictionary<string, HeroInjuries> heroes)
        {
            if (f.Length < 7 || f[1].Length == 0 || !Named(f[2], out InjuryKind kind) || !Named(f[3], out InjuryStage stage)
                || !Number(f[4], out float left) || !Number(f[5], out float days)) return false;
            if (!heroes.TryGetValue(f[1], out HeroInjuries hero)) heroes[f[1]] = hero = new HeroInjuries();
            return hero.Restore(new HeroInjury(kind, stage, left, days, f[6] == "1"));
        }

        private static bool Named<T>(string text, out T value) where T : struct => Enum.TryParse(text, out value) && Enum.IsDefined(typeof(T), value);
        private static bool Number(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0f && !float.IsInfinity(value);
        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    }
}
