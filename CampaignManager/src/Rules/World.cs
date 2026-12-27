using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>A kingdom, or an independent clan with land.</summary>
    public sealed class Power
    {
        public readonly string Id;
        public readonly int Towns, Castles;
        /// <summary>The game's own measure of its soldiers.</summary>
        public readonly float Strength;

        public Power(string id, int towns, int castles, float strength)
        {
            Id = id; Towns = towns; Castles = castles; Strength = Math.Max(0, strength);
        }

        public float Land => Towns * Tuning.TownLand + Castles * Tuning.CastleLand;
    }

    public enum WorldState { Open, Narrowing, OneSided }

    /// <summary>One weekly look at the balance of power.</summary>
    public sealed class WorldReading
    {
        public readonly float Day;
        public readonly string Largest;
        public readonly float LargestShare;
        /// <summary>How many powers of equal size this world is worth: 1 / the sum of the squared shares. 0 when there are none.</summary>
        public readonly float EffectivePowers;

        /// <summary>Towns and castles whose owner changed in the past 12 weeks.</summary>
        public readonly int ChangedHands;

        public WorldReading(float day, string largest, float largestShare, float effectivePowers, int changedHands)
        {
            Day = day; Largest = largest; LargestShare = largestShare; EffectivePowers = effectivePowers; ChangedHands = changedHands;
        }

        public WorldReading(float day, IEnumerable<Power> powers, int changedHands = 0)
        {
            Day = day; ChangedHands = changedHands;
            List<Power> all = powers.ToList();
            float land = all.Sum(p => p.Land), strength = all.Sum(p => p.Strength), squares = 0;
            if (land <= 0 && strength <= 0) return;
            foreach (Power p in all)
            {
                // With no land or no soldiers anywhere, the other half says it all.
                float share = land <= 0 ? p.Strength / strength
                    : strength <= 0 ? p.Land / land
                    : (p.Land / land + p.Strength / strength) / 2;
                squares += share * share;
                if (share > LargestShare) { LargestShare = share; Largest = p.Id; }
            }
            EffectivePowers = 1 / squares;
        }

        /// <param name="expectedPowers">How many the present era calls for; Technology's story may lower it.</param>
        public WorldState Judge(float expectedPowers = Tuning.ExpectedPowers)
        {
            // A story that wants fewer than two powers wants unification, so one large realm is no fault then.
            bool uniting = expectedPowers < 2;
            if (EffectivePowers < expectedPowers * Tuning.OneSidedPowers || !uniting && LargestShare > Tuning.OneSidedShare)
                return WorldState.OneSided;
            return EffectivePowers < expectedPowers ? WorldState.Narrowing : WorldState.Open;
        }

        /// <summary>For the lasting verdict: it must get clearly better than the limit before it counts as good.</summary>
        internal Look LookOneSided(float expectedPowers)
        {
            if (Judge(expectedPowers) == WorldState.OneSided) return Look.Bad;
            bool uniting = expectedPowers < 2;
            return EffectivePowers >= expectedPowers * Tuning.OneSidedPowers * Tuning.ClearlyBetter && (uniting || LargestShare <= Tuning.OneSidedShare / Tuning.ClearlyBetter)
                ? Look.Good : Look.Between;
        }

        internal Look LookNarrow(float expectedPowers) =>
            Judge(expectedPowers) != WorldState.Open ? Look.Bad : EffectivePowers >= expectedPowers * Tuning.ClearlyBetter ? Look.Good : Look.Between;
    }
}
