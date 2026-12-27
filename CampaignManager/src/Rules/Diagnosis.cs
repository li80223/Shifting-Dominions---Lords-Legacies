using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>One weekly look at one realm.</summary>
    public sealed class RealmReading
    {
        public readonly float Day;
        public readonly string Id;
        public readonly float Land, Strength;
        /// <summary>At best in the past year.</summary>
        public readonly float BestLand, BestStrength;

        public RealmReading(float day, string id, float land, float strength, float bestLand, float bestStrength)
        {
            Day = day; Id = id; Land = land; Strength = strength;
            BestLand = Math.Max(land, bestLand); BestStrength = Math.Max(strength, bestStrength);
        }

        public Look Look
        {
            get
            {
                if (BestLand < Tuning.OnceHadLand) return Look.Good; // never a real power, so nothing is dying
                float left = Math.Min(Land / BestLand, BestStrength <= 0 ? 0 : Strength / BestStrength);
                return left <= Tuning.FadingLeft ? Look.Bad : left >= Tuning.RealmRecovered ? Look.Good : Look.Between;
            }
        }
    }

    /// <summary>What is wrong with the campaign, if anything, judged from weeks of readings.</summary>
    public sealed class Diagnosis
    {
        public WorldState State;
        public WorldReading Now;
        /// <summary>Effective powers now against 12 weeks ago. 1 = no change, or too early to say.</summary>
        public float Trend = 1;
        /// <summary>Powers are vanishing fast.</summary>
        public bool Snowball;
        /// <summary>Many powers, and nothing changes hands.</summary>
        public bool Standstill;
        /// <summary>Realms that can't recover, by id.</summary>
        public List<string> Fading = new List<string>();
        public bool PlayerRuined;

        /// <summary>How badly the world needs something to happen, 0 to 1. The player's own trouble is not in it.</summary>
        public float Concern
        {
            get
            {
                float concern = State == WorldState.OneSided ? 1 : State == WorldState.Narrowing ? Tuning.NarrowingConcern : 0;
                if (Snowball) concern += Tuning.SnowballConcern;
                if (Standstill) concern = Math.Max(concern, Tuning.StandstillConcern);
                return Math.Min(1, concern);
            }
        }

        public static Diagnosis Of(IReadOnlyList<WorldReading> world, IReadOnlyList<PlayerReading> player,
            IEnumerable<RealmReading> realms, float expectedPowers)
        {
            var d = new Diagnosis();
            if (player != null) d.PlayerRuined = Player.CannotRecover(player);
            if (world == null || world.Count == 0) return d;
            d.Now = world[world.Count - 1];

            bool Lasts(Func<WorldReading, Look> look, float raise, float end) =>
                Latch.Holds(world.Select(r => new KeyValuePair<float, Look>(r.Day, look(r))), raise, end);

            if (Lasts(r => r.LookOneSided(expectedPowers), Tuning.WorldRaise, Tuning.WorldEnd)) d.State = WorldState.OneSided;
            else if (Lasts(r => r.LookNarrow(expectedPowers), Tuning.WorldRaise, Tuning.WorldEnd)) d.State = WorldState.Narrowing;

            WorldReading then = world.LastOrDefault(r => d.Now.Day - r.Day >= Tuning.Season);
            if (then != null && then.EffectivePowers > 0) d.Trend = d.Now.EffectivePowers / then.EffectivePowers;
            // A story that calls for fewer powers wants them to go.
            d.Snowball = d.Trend <= Tuning.SnowballTrend && d.Now.EffectivePowers < expectedPowers * Tuning.SnowballBelow;
            // Before the first season is over, places count as unmoved because nothing has had time to move.
            d.Standstill = expectedPowers >= 2 && Lasts(r => r.Day < Tuning.Season ? Look.Skip : r.ChangedHands <= Tuning.HardlyMoved ? Look.Bad : Look.Good,
                Tuning.StandstillRaise, 0);

            foreach (IGrouping<string, RealmReading> realm in (realms ?? Enumerable.Empty<RealmReading>()).GroupBy(r => r.Id))
            {
                List<RealmReading> looks = realm.OrderBy(r => r.Day).ToList();
                if (looks[looks.Count - 1].Day < d.Now.Day) continue; // gone already
                if (Latch.Holds(looks.Select(r => new KeyValuePair<float, Look>(r.Day, r.Look)), Tuning.RealmRaise, Tuning.RealmEnd)) d.Fading.Add(realm.Key);
            }
            return d;
        }

        /// <summary>In plain words, for the page with numbers.</summary>
        public string Words()
        {
            var parts = new List<string>();
            if (Now == null) return "nothing has been measured yet";
            parts.Add(State == WorldState.OneSided ? "the world is one-sided" : State == WorldState.Narrowing ? "the world is narrowing" : "the world is open");
            parts.Add($"{Text.N(Now.EffectivePowers)} real powers, the largest ({Now.Largest ?? "none"}) with {Text.Percent(Now.LargestShare)}");
            if (Snowball) parts.Add("powers are vanishing fast");
            if (Standstill) parts.Add("hardly anything has changed hands for a long time");
            if (Fading.Count > 0) parts.Add("close to extinction: " + string.Join(", ", Fading));
            if (PlayerRuined) parts.Add("the player can't recover alone");
            return string.Join("; ", parts);
        }
    }
}
