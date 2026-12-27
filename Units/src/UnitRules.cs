using System;
using System.Collections.Generic;

namespace OverhaulUnits
{
    public enum UnitStyle
    {
        /// <summary>Trains by the day, waits for replacements and equipment.</summary>
        Drilled,
        /// <summary>Called up from the land: as drilled, but slower and less trained.</summary>
        Levied,
        /// <summary>Learns only by fighting; weak units fold together.</summary>
        Warband,
        /// <summary>Hired ready to fight.</summary>
        Hired
    }

    /// <summary>Every tuning number of the module.</summary>
    public static class UnitRules
    {
        /// <summary>How long an emptied unit, or men who are away, are remembered.</summary>
        public const double KeepDays = 20;

        /// <summary>A warband unit below this share of its full strength folds into another of its kind.</summary>
        public const double FoldBelow = 1 / 3.0;

        private const int DefaultFullStrength = 25;

        private static readonly Dictionary<string, (UnitStyle Style, int Full)> Cultures = new Dictionary<string, (UnitStyle, int)>
        {
            ["empire"] = (UnitStyle.Drilled, 30),
            ["vlandia"] = (UnitStyle.Levied, 25),
            ["aserai"] = (UnitStyle.Levied, 25),
            ["sturgia"] = (UnitStyle.Warband, 25),
            ["nord"] = (UnitStyle.Warband, 25),
            ["battania"] = (UnitStyle.Warband, 20),
            ["khuzait"] = (UnitStyle.Warband, 20),
            ["looters"] = (UnitStyle.Warband, 15),
            ["deserters"] = (UnitStyle.Warband, 15),
            ["sea_raiders"] = (UnitStyle.Warband, 15),
            ["mountain_bandits"] = (UnitStyle.Warband, 15),
            ["forest_bandits"] = (UnitStyle.Warband, 15),
            ["desert_bandits"] = (UnitStyle.Warband, 15),
            ["steppe_bandits"] = (UnitStyle.Warband, 15),
            ["southern_pirates"] = (UnitStyle.Warband, 15),
        };

        public static UnitStyle StyleOf(string cultureId, bool hired = false) =>
            hired ? UnitStyle.Hired : cultureId != null && Cultures.TryGetValue(cultureId, out var c) ? c.Style : UnitStyle.Levied;

        public static int FullStrength(string cultureId) =>
            cultureId != null && Cultures.TryGetValue(cultureId, out var c) ? c.Full : DefaultFullStrength;

        /// <summary>Training of men fresh from recruitment, by the tier of their troop.</summary>
        public static float StartTraining(int tier) => Clamp01(0.05f + 0.1f * tier);

        /// <summary>Training after some days of drill. Drill alone only goes so far, and warbands and hired men do none.</summary>
        public static float Drill(UnitStyle style, float training, double days, bool atDepot)
        {
            double rate, cap;
            switch (style)
            {
                case UnitStyle.Drilled: rate = atDepot ? 0.05 : 0.02; cap = 0.6; break;
                case UnitStyle.Levied: rate = atDepot ? 0.025 : 0.01; cap = 0.5; break;
                default: return training;
            }
            if (training >= cap || days <= 0) return training;
            return Clamp01((float)(cap - (cap - training) * Math.Pow(1 - rate, days)));
        }

        // Undecided from here to Blood, and used only by Advancement.

        /// <summary>
        /// Drill where the place matters: 0 = in the field, 1 = an ordinary depot, up to 2 = the best training ground. The same as
        /// <see cref="Drill"/> at 0 and 1; beyond that a little faster and a little further. captain: leadership of whoever leads the unit, 0 to 300.
        /// </summary>
        public static float DrillAt(UnitStyle style, float training, double days, double place, int captain = 0)
        {
            if (style != UnitStyle.Drilled && style != UnitStyle.Levied || days <= 0) return training;
            place = Math.Max(0, Math.Min(2, place));
            double field = style == UnitStyle.Drilled ? 0.02 : 0.01, depot = style == UnitStyle.Drilled ? 0.05 : 0.025;
            double rate = (place <= 1 ? field + (depot - field) * place : depot * (1 + 0.5 * (place - 1))) * (1 + CaptainBonus * Math.Max(0, Math.Min(300, captain)) / 300);
            double cap = (style == UnitStyle.Drilled ? 0.6 : 0.5) + 0.05 * Math.Max(0, place - 1);
            return training >= cap ? training : Clamp01((float)(cap - (cap - training) * Math.Pow(1 - rate, days)));
        }

        /// <summary>How much faster a unit drills under the best captain there is.</summary>
        public const double CaptainBonus = 0.5;

        /// <summary>How good a place is for training, for <see cref="DrillAt"/>: by what it can equip, and more with a training ground.</summary>
        public static double TrainingPlace(PlaceKind kind, int bestTier, bool ground) =>
            kind == PlaceKind.Village ? 0.25 : Math.Max(0.5, Math.Min(1.5, 1 + 0.25 * (bestTier - 3))) + (ground ? 0.5 : 0);

        /// <summary>Option, not used: units that neither drill nor fight get rusty after a while, down to what recruits of their tier know.</summary>
        public static float Rust(float training, int tier, double idleDays) =>
            Math.Min(training, Math.Max(StartTraining(tier), (float)(training - 0.002 * Math.Max(0, idleDays - 60))));

        /// <summary>Training after a battle. <paramref name="weight"/> is 0 for no fight to 1 for a hard one.</summary>
        public static float Blood(UnitStyle style, float training, double weight)
        {
            double gain = style == UnitStyle.Warband ? 0.08 : style == UnitStyle.Hired ? 0.03 : 0.04;
            return Clamp01((float)(training + (1 - training) * gain * Math.Max(0, Math.Min(1, weight))));
        }

        // ---- Promotion ----

        /// <summary>
        /// Training a unit needs before it can become a better troop: what men hired at that tier start with,
        /// and always at least one step more than men of its own tier start with.
        /// </summary>
        public static float TrainingFor(int tier, int nextTier) => StartTraining(Math.Max(nextTier, tier + 1));

        /// <summary>A warband unit this small rises as one; from a bigger one only the proven men step out.</summary>
        public const int SmallBand = 5;

        /// <summary>The fewest men who step out together.</summary>
        public const int FewestProven = 3;

        /// <summary>How many of a warband unit's men have proven themselves when it is ready.</summary>
        public static int Proven(int men) => Math.Max(FewestProven, (int)Math.Round(men / 5.0, MidpointRounding.AwayFromZero));

        /// <summary>How much better trained the proven men are than their unit. The unit is left with that much less between them.</summary>
        public const float ProvenLead = 0.05f;

        /// <summary>Promotions leave the player's purse at least this many days of the party's wages.</summary>
        public const int WageDaysKept = 5;

        /// <summary>A question about a unit's way that was put off comes back after this many days.</summary>
        public const double AskAgainDays = 5;

        // ---- Followers ----

        /// <summary>Share of the game's hiring price a follower asks for: cheap at first, the normal price for a great house.</summary>
        public static float FollowerPriceShare(int clanTier) => Math.Max(0.35f, Math.Min(1f, 0.35f + 0.1f * clanTier));

        /// <summary>Followers allowed beyond the game's own limit.</summary>
        public const int ExtraFollowers = 5;

        /// <summary>The most wanderers the follower list shows, nearest first.</summary>
        public const int FollowersListed = 20;

        // ---- Refilling losses (undecided: every number here is a suggestion) ----

        /// <summary>Men a place can send into the ranks when it has given none for long: by prosperity, or a village's hearths.</summary>
        public static double Manpower(PlaceKind kind, double wealth) =>
            Math.Max(0, wealth) / (kind == PlaceKind.Town ? 100 : kind == PlaceKind.Castle ? 60 : 25);

        /// <summary>Days until a place that has given all its men has as many again.</summary>
        public const double ManpowerDays = 40;

        /// <summary>Share of its men a place of another culture has for a unit; only the owner's own places give any.</summary>
        public const double ForeignShare = 1 / 3.0;

        /// <summary>Men one clan can keep at a place: replacements, trainees and wounded together.</summary>
        public static int DepotRoom(PlaceKind kind) => kind == PlaceKind.Town ? 90 : kind == PlaceKind.Castle ? 60 : 15;

        /// <summary>The best troop tier a place can fit out without delay, until Technology says.</summary>
        public static int PlaceTier(PlaceKind kind, double wealth)
        {
            if (kind == PlaceKind.Village) return 2;
            int tier = 1 + (int)(Math.Max(0, wealth) / (kind == PlaceKind.Town ? 1500 : 500));
            return Math.Min(tier, kind == PlaceKind.Town ? 5 : 4);
        }

        /// <summary>Replacements who come in each day for one unit.</summary>
        public static double GatherPerDay(UnitStyle style) => style == UnitStyle.Levied ? 5 : 3;

        /// <summary>Days each man needs before he can join, by the tier he has to fill and how far that is beyond the place.</summary>
        public static double ReadyDays(UnitStyle style, int tier, int placeTier) =>
            (style == UnitStyle.Levied ? 1 + tier : 2 + 2 * tier) + 5 * Math.Max(0, tier - placeTier);

        /// <summary>How much less trained a called-up man is than a volunteer of the same tier.</summary>
        public const float LevyRaw = 0.05f;

        /// <summary>Share of the game's recruiting price for a replacement.</summary>
        public static double ReplacementPrice(UnitStyle style, bool ownPlace) => (style == UnitStyle.Levied ? 0.6 : 1) * (ownPlace ? 0.75 : 1);

        /// <summary>Share of their wage that men at a depot cost each day.</summary>
        public const double DepotWage = 0.5;

        /// <summary>Average days until a wounded man at a depot is fit again, until Aftermath says (ICare.DaysToRecover). The last is fit after twice as long.</summary>
        public const double DepotRecovery = 5;

        /// <summary>
        /// Men of a group of wounded who are fit again each day, at this average. Infinity gives 0: nobody recovers for now.
        /// An answer that isn't a number counts as no answer; nothing is quicker than a day.
        /// </summary>
        public static double RecoverPerDay(int men, double averageDays) =>
            double.IsPositiveInfinity(averageDays) ? 0 : men / (2 * Math.Max(1, double.IsNaN(averageDays) ? DepotRecovery : averageDays));

        /// <summary>Share of the men at a depot who get away when it falls. The wounded don't.</summary>
        public const double EscapeShare = 0.5;

        /// <summary>Men nobody collects go home this many days after they were ready.</summary>
        public const double DepotKeepDays = 40;

        /// <summary>Scattered men of a broken warband find their way back up to this share of the most it ever had.</summary>
        public const double RegroupTo = 0.5;

        /// <summary>Quiet days before the first of them turns up.</summary>
        public const int RegroupRest = 3;

        /// <summary>Scattered men who come back each day.</summary>
        public static double RegroupPerDay(int clanTier, bool homeland) => (0.5 + 0.1 * Math.Max(0, clanTier)) * (homeland ? 1.5 : 1);

        /// <summary>Men who join weak warband units after a victory, per enemy who fell in a hard fight.</summary>
        public static double DriftPerFallen(int clanTier) => 0.04 * (1 + 0.15 * Math.Max(0, clanTier));

        /// <summary>Only units up to this tier take in men who drift in: strangers aren't champions.</summary>
        public const int DriftTier = 3;

        /// <summary>Days a paid company needs to find one new man.</summary>
        public const double HiredDaysPerMan = 2;

        /// <summary>Unpaid days after which a company stops looking for men, and after which it leaves.</summary>
        public const double HiredGrumble = 3, HiredLeave = 7;

        /// <summary>Option, not used: a beginner nearly free, a master at the full price, whatever the clan. bestSkill: 0 to 300.</summary>
        public static float FollowerPriceBySkill(int bestSkill) => Math.Max(0.15f, Math.Min(1f, 0.15f + 0.85f * bestSkill / 200f));

        /// <summary>Option, not used: the extra places go as the clan grows and units take over.</summary>
        public static int ExtraFollowersShrinking(int clanTier) => Math.Max(1, ExtraFollowers - Math.Max(0, clanTier));

        /// <summary>Option, not used: how many days' travel away a clan hears of people looking for a leader.</summary>
        public static double FollowerReachDays(int clanTier) => 2 + 1.5 * Math.Max(0, clanTier);

        /// <summary>Skill from which someone is worth naming for a role, and the travel time that halves their worth in a search.</summary>
        public const int RoleSkill = 40;
        public const double SearchHalfDays = 4;

        /// <summary>Chance of a follower event on a day that suits none, and how much a fitting moment adds. Small clans meet more people.</summary>
        public static double EventChance(int clanTier, bool moment) => Math.Max(0.02, 0.07 - 0.01 * clanTier) * (moment ? 3 : 1);

        /// <summary>Days between two follower events, and before the same one may happen again.</summary>
        public const double EventRest = 4, SameEventRest = 40;

        /// <summary>Days to finish a favour, and the most open at once.</summary>
        public const double FavourDays = 30;
        public const int FavoursAtOnce = 2;

        // ---- Ways to raise men (undecided: every number here is a suggestion) ----

        /// <summary>Clan tier at which each way opens.</summary>
        public const int BandsFrom = 1, UnitsFrom = 2, FullUnitsFrom = 3, StandingFrom = 5, CompaniesFrom = 2;

        /// <summary>Share of full strength a clan can raise at once.</summary>
        public static double RaiseShare(int clanTier) => clanTier < UnitsFrom ? 0 : clanTier < FullUnitsFrom ? 0.5 : 1;

        /// <summary>New units on order at the same time.</summary>
        public static int RaiseAtOnce(int clanTier) => clanTier < UnitsFrom ? 0 : 1 + (clanTier - UnitsFrom) / 2;

        /// <summary>The best troop tier a clan can raise as a whole unit; the place may allow less.</summary>
        public static int RaiseTier(int clanTier) => Math.Max(1, Math.Min(4, clanTier - 1));

        /// <summary>Fame a hard-won battle gives per hundred enemies fallen, and the most one battle can give.</summary>
        public const double FamePerHundred = 20, FameAtMost = 40;
        /// <summary>Fame above this counts for nothing.</summary>
        public const double FameCap = 100;
        /// <summary>Share of its fame a clan keeps after a defeat in which all its men fell.</summary>
        public const double FameAfterRout = 0.4;
        /// <summary>Days in which half of the fame is forgotten.</summary>
        public const double FameHalfLife = 20;
        /// <summary>Battles in which fewer enemies fell are nobody's talk.</summary>
        public const int FameLeastFallen = 15;

        /// <summary>Days after a band has come, or been offered, before another does.</summary>
        public const double BandRest = 6;
        /// <summary>Days an offer stands.</summary>
        public const double OfferDays = 3;

        /// <summary>Chance on a quiet day that a warband turns up.</summary>
        public static double BandChance(UnitStyle clanStyle, int clanTier, double fame) =>
            clanTier < BandsFrom ? 0 : Math.Min(0.25, (0.005 + 0.005 * clanTier + 0.0015 * fame) * (clanStyle == UnitStyle.Warband ? 1 : 0.25));

        /// <summary>Chance right after a victory, by what it added to the fame.</summary>
        public static double BandChanceAfter(UnitStyle clanStyle, int clanTier, double gained) =>
            clanTier < BandsFrom ? 0 : Math.Min(0.8, gained / FameAtMost * (clanStyle == UnitStyle.Warband ? 0.8 : 0.3));

        /// <summary>Share of a warband's full strength that turns up. luck: 0 to 1.</summary>
        public static double BandShare(int clanTier, double fame, double luck) =>
            Math.Min(1, 0.2 + 0.05 * clanTier + 0.002 * Math.Min(FameCap, fame) + 0.25 * luck);

        /// <summary>What a band wants when it joins: the ordinary recruiting price times this. Warband peoples follow a name, not a purse.</summary>
        public static double BandPrice(UnitStyle clanStyle) => clanStyle == UnitStyle.Warband ? 0.25 : 1;

        /// <summary>Price of a hired company for its first ten days, in days of its wage.</summary>
        public static double CompanyPrice(bool mercenaryClan) => mercenaryClan ? 15 : 25;

        // ---- Names ----

        private static readonly string[] First = { "Grey", "Black", "Red", "White", "Iron", "Storm", "Ash", "Frost", "Blood", "Pale", "Wild", "Silent" };
        private static readonly string[] Second = { "Wolves", "Ravens", "Boars", "Bears", "Hawks", "Hounds", "Serpents", "Stags", "Axes", "Spears", "Riders", "Brothers" };

        /// <summary>A name not yet taken: numbered companies for armies that keep lists, bynames for the rest.</summary>
        public static string NewName(UnitStyle style, int number, ICollection<string> taken)
        {
            if (style == UnitStyle.Drilled || style == UnitStyle.Levied)
                for (int i = 1; ; i++)
                {
                    string name = Ordinal(i) + " Company";
                    if (!taken.Contains(name)) return name;
                }
            int all = First.Length * Second.Length;
            for (int i = 0; ; i++)
            {
                int pick = (int)(((long)number * 37 + i) % all);
                string name = First[pick % First.Length] + " " + Second[pick / First.Length];
                if (i >= all) name += " " + (i / all + 1);
                if (!taken.Contains(name)) return name;
            }
        }

        public static string Ordinal(int n)
        {
            int tens = n % 100, ones = n % 10;
            string end = tens >= 11 && tens <= 13 ? "th" : ones == 1 ? "st" : ones == 2 ? "nd" : ones == 3 ? "rd" : "th";
            return n + end;
        }

        internal static float Clamp01(float v) => v < 0 || float.IsNaN(v) ? 0 : v > 1 ? 1 : v;
    }
}
