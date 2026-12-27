using System;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// An alternative to events (DESIGN.md, section 15, option A): the larger a realm, the harder it is to hold, every day and
    /// for everyone, the player too. Not used by <see cref="Director"/>. UNDECIDED.
    /// </summary>
    public static class GrowingPains
    {
        /// <summary>0 up to one and a half fair shares of the world, then rising to 1 when one realm has it all.</summary>
        public static float Strain(float share, float expectedPowers)
        {
            if (expectedPowers < 2) return 0; // the story wants one realm
            float free = Math.Min(0.9f, Tuning.StrainFreeShares / expectedPowers);
            return Math.Max(0, Math.Min(1, (share - free) / (1 - free)));
        }

        /// <summary>What the loyalty of conquered foreign places tends to, in points less.</summary>
        public static float Loyalty(float strain) => Tuning.StrainLoyalty * strain;
        /// <summary>By how much the strength a realm can keep up is multiplied.</summary>
        public static float Upkeep(float strain) => 1 - Tuning.StrainUpkeep * strain;
    }
}
