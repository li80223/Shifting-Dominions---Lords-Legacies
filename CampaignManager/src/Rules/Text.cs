using System;
using System.Globalization;
using System.Text;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>Numbers and fields as text, the same on every computer.</summary>
    internal static class Text
    {
        public static string N(float number) => number.ToString("0.0", CultureInfo.InvariantCulture);
        public static string Percent(float share) => ((int)Math.Round(share * 100)).ToString(CultureInfo.InvariantCulture) + "%";

        public static string Exact(float number) => number.ToString("R", CultureInfo.InvariantCulture);
        public static bool TryExact(string text, out float number) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && !float.IsNaN(number) && !float.IsInfinity(number);

        public static string Escape(string text) =>
            (text ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

        /// <summary>Nothing written comes back as null: to a reader, no place and an empty place are the same.</summary>
        public static string Unescape(string text)
        {
            if (text == "") return null;
            var plain = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\\' || i + 1 == text.Length) { plain.Append(text[i]); continue; }
                char next = text[++i];
                plain.Append(next == 't' ? '\t' : next == 'n' ? '\n' : next == 'r' ? '\r' : next);
            }
            return plain.ToString();
        }
    }

    /// <summary>
    /// Chance that depends only on the campaign, the day and the question. Loading an older save brings no other roll.
    /// </summary>
    public static class Roll
    {
        /// <summary>From 0 up to, but not including, 1.</summary>
        public static float Of(uint seed, float day, string question)
        {
            uint hash = 2166136261 ^ seed;
            void Mix(uint value) { hash = (hash ^ value) * 16777619; }
            Mix((uint)(int)Math.Floor(day));
            foreach (char c in question) Mix(c);
            // Final mixing, so that neighbouring days don't give neighbouring numbers.
            hash ^= hash >> 16; hash *= 0x85ebca6b; hash ^= hash >> 13; hash *= 0xc2b2ae35; hash ^= hash >> 16;
            return (hash >> 8) / 16777216f;
        }
    }
}
