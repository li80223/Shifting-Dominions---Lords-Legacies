namespace OverhaulUnits
{
    /// <summary>
    /// Chance worked out from the campaign, the day and what it is about, so that loading a save again doesn't change what happens.
    /// </summary>
    public static class Luck
    {
        /// <summary>0 up to, but not including, 1. The same for the same question.</summary>
        public static double Of(string campaign, int day, string about)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                foreach (char c in (campaign ?? "") + "|" + day.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + about) h = (h ^ c) * 1099511628211UL;
                h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33; h *= 0xc4ceb9fe1a85ec53UL; h ^= h >> 33;
                return (h >> 11) / (double)(1UL << 53);
            }
        }
    }
}
