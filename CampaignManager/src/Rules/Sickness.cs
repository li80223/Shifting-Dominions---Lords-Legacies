using System;
using System.Collections.Generic;
using System.Linq;

namespace OverhaulCampaignManager.Rules
{
    /// <summary>What the player does about sick men in camp.</summary>
    public enum CampChoice { GoOn, Rest, LeaveSickBehind, PayHealer }

    /// <summary>Camp sickness in one party, day by day. Expected numbers, no chance in it.</summary>
    public sealed class CampCourse
    {
        /// <summary>Men who are well, ill, over it, dead, or left behind.</summary>
        public float Well, Ill, Recovered, Dead, Left;
        public int Day;

        public CampCourse(int men, float severity)
        {
            Ill = men * Tuning.FirstIll * severity;
            Well = men - Ill;
        }

        /// <summary>It always burns out: after three weeks whoever is still ill recovers.</summary>
        public bool Over => Ill < 0.5f || Day >= Tuning.CampDays;

        public void Next(CampChoice choice)
        {
            if (Over) return;
            Day++;
            if (choice == CampChoice.LeaveSickBehind) { Left += Ill * Tuning.LeftPerDay; Ill *= 1 - Tuning.LeftPerDay; }
            float all = Well + Ill + Recovered;
            float caught = all <= 0 ? 0 : Well * Ill / all * (choice == CampChoice.Rest ? Tuning.CatchResting : choice == CampChoice.PayHealer ? Tuning.CatchHealer : Tuning.CatchMarching);
            float died = Ill * (choice == CampChoice.GoOn ? Tuning.DieMarching : choice == CampChoice.PayHealer ? Tuning.DieHealer : Tuning.DieResting);
            float healed = Ill * (choice == CampChoice.PayHealer ? Tuning.HealHealer : choice == CampChoice.Rest ? Tuning.HealResting : Tuning.HealMarching);
            Well -= caught; Ill += caught - died - healed; Dead += died; Recovered += healed;
            if (Day >= Tuning.CampDays) { Recovered += Ill; Ill = 0; }
        }
    }

    /// <summary>An epidemic between settlements, week by week. It follows the roads; nobody aims it after it has begun.</summary>
    public sealed class EpidemicCourse
    {
        /// <summary>The day each place fell ill. Whoever has had it is safe from it.</summary>
        public readonly Dictionary<string, float> FellIll = new Dictionary<string, float>();
        public readonly HashSet<string> ClosedGates = new HashSet<string>();
        public readonly float Began, Severity;
        private readonly uint _seed;

        public EpidemicCourse(string place, float day, float severity, uint seed)
        {
            Began = day; Severity = severity; _seed = seed;
            FellIll[place] = day;
        }

        public bool IsIll(string place, float day) => FellIll.TryGetValue(place, out float since) && day - since < Tuning.PlaceIllDays;
        /// <summary>No later than its longest time plus one place's illness, because nothing spreads after the first.</summary>
        public bool Over(float day) => !FellIll.Values.Any(since => day - since < Tuning.PlaceIllDays);

        /// <summary>Call once a week. Returns the places that fell ill.</summary>
        public List<string> Spread(float day, IReadOnlyList<Place> places)
        {
            var fresh = new List<string>();
            if (day - Began >= Tuning.EpidemicDays - Tuning.PlaceIllDays) return fresh;
            Dictionary<string, Place> byId = places.ToDictionary(p => p.Id);
            foreach (string from in FellIll.Keys.Where(k => IsIll(k, day) && byId.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList())
                foreach (string to in byId[from].Links)
                {
                    if (FellIll.Count >= Math.Max(1, places.Count * Tuning.MostPlaces)) return fresh;
                    if (FellIll.ContainsKey(to) || !byId.TryGetValue(to, out Place p)) continue;
                    // Rich towns have the most traffic, and besieged or hungry ones the least resistance.
                    float chance = Tuning.SpreadPerWeek * (0.5f + Severity) * (p.IsTown ? 1.3f : 0.7f) * Math.Min(1.5f, p.Wealth)
                        * (p.FoodDays <= 0 || p.BesiegedDays > 0 ? 1.5f : 1) * (ClosedGates.Contains(to) || ClosedGates.Contains(from) ? Tuning.GatesClosed : 1);
                    if (Roll.Of(_seed, day, "epidemic " + from + ">" + to) >= chance) continue;
                    FellIll[to] = day;
                    fresh.Add(to);
                }
            return fresh;
        }

        /// <summary>Share of its men an ill place loses in a week, and of its wealth.</summary>
        public float WeeklyLoss => Tuning.EpidemicWeeklyLoss * Severity;
    }
}
