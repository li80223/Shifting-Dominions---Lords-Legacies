namespace OverhaulAftermath.Rules
{
    /// <summary>
    /// Every open choice of this module. All are UNDECIDED: the owner has settled none of them. The values here are our
    /// suggestions; DESIGN.md section 11 says what each one changes.
    /// </summary>
    public sealed class Choices
    {
        public static Choices Now = new Choices();

        /// <summary>Writes once a day what the game heals and what our rule would. Changes nothing in play. Off until the owner wants it.</summary>
        public bool LogHealing = false;

        // ---- Suggested: on ----

        /// <summary>UNDECIDED. Healing time depends on how many are wounded and how badly. Off: the game's fixed number of men a day.</summary>
        public bool HealByNumber = true;
        /// <summary>UNDECIDED. Resting in a camp or a village helps a little, without a perk.</summary>
        public bool RestHelps = true;
        /// <summary>UNDECIDED. Whoever retreats with too few healthy men to carry the badly wounded leaves some behind.</summary>
        public bool RetreatLeavesWounded = true;
        /// <summary>UNDECIDED. Companions and lords keep mild lasting injuries.</summary>
        public bool HeroesKeepInjuries = true;
        /// <summary>UNDECIDED. The player does too.</summary>
        public bool PlayerKeepsInjuries = true;

        // ---- Suggested: off ----

        /// <summary>UNDECIDED. Heroes also get lasting injuries in battles the player doesn't fight.</summary>
        public bool InjuriesInSimulatedBattles = false;
        /// <summary>UNDECIDED. Badly wounded men may die in the days after.</summary>
        public bool WoundedDieLater = false;
        /// <summary>UNDECIDED. Some of the badly wounded recover but never fight again, and go home.</summary>
        public bool UnfitRetire = false;
        /// <summary>UNDECIDED. Marching and fighting tire a party, and tired men heal more slowly.</summary>
        public bool PartiesTire = false;
        /// <summary>UNDECIDED. A surgeon can only look after so many men.</summary>
        public bool SurgeonHasLimits = false;
        /// <summary>UNDECIDED. The best care heals soldiers no faster than heroes.</summary>
        public bool CareHasLimit = false;
        /// <summary>UNDECIDED. Some of the men who got away after a retreat find their way back.</summary>
        public bool StragglersReturn = false;
        /// <summary>UNDECIDED. Sickness, as a state beside wounds. Campaign manager says where it starts.</summary>
        public bool Sickness = false;
    }

    /// <summary>Every number of this module. All are first guesses: nothing has been tried in the game.</summary>
    public static class Tuning
    {
        // ---- What the game counts as ordinary care, on the march without a surgeon ----

        /// <summary>The game's own healing for a party: this many men a day, however many are wounded.</summary>
        public const float GameMenPerDay = 5f;
        /// <summary>The same for wounded prisoners.</summary>
        public const float GamePrisonersPerDay = 1f;
        /// <summary>The game's own healing for each hero in a party, in health a day.</summary>
        public const float GameHeroHealthPerDay = 11f;

        // ---- Ordinary soldiers ----

        /// <summary>Average days until a man fights again with ordinary care.</summary>
        public static float LightDays = 3f, SeriousDays = 12f;
        /// <summary>Share taken as serious when nobody knows how the men were wounded.</summary>
        public static float SeriousShareUnknown = 0.5f;
        /// <summary>Never fewer than this share of the men the game would heal, so small bands and the last few don't take forever.</summary>
        public static float LeastOfGame = 0.4f, LeastOfGamePrisoners = 1f;
        /// <summary>Prisoners are looked after this well, where 1 = ordinary care.</summary>
        public static float PrisonerCare = 0.5f;

        /// <summary>Care in a camp and in a village, where the march is 1. A town's or castle's is in the game's number already.</summary>
        public static float CampCare = 1.2f, VillageCare = 1.4f;

        /// <summary>LogHealing: parties in the log each day, besides the player's.</summary>
        public static int LogParties = 10;

        // ---- After a battle ----

        /// <summary>Healthy men it takes to bring one badly wounded man along on a retreat.</summary>
        public static float BearersPerMan = 2f;
        /// <summary>Share of those left behind whom the enemy takes. The others get away and are lost to the party.</summary>
        public static float CaughtShare = 0.75f;

        // ---- Only with the choice of the same name ----

        /// <summary>WoundedDieLater: share of the badly wounded who die each day with ordinary care; better care divides it.</summary>
        public static float DeathsPerDay = 0.01f;
        /// <summary>The least care counted there, so that a starving party loses at most four times as many.</summary>
        public static float LeastCareForDeaths = 0.25f;
        /// <summary>UnfitRetire: share of the badly wounded who never fight again.</summary>
        public static float UnfitShare = 0.05f;
        /// <summary>SurgeonHasLimits: men who get the full care beyond the ordinary.</summary>
        public static float SurgeonMen = 60f;
        /// <summary>StragglersReturn: share of those who got away, and after how many days.</summary>
        public static float StragglerShare = 0.5f, StragglerDays = 5f;
        /// <summary>PartiesTire: 0 = rested, 1 = worn out. Gained a day on the march and in a hard battle, lost a day at rest.</summary>
        public static float TiredByMarch = 0.05f, TiredByBattle = 0.3f, RestedPerDay = 0.25f;
        /// <summary>What being worn out takes from the care, and from strength in battle.</summary>
        public static float TiredCare = 0.25f, TiredStrength = 0.1f;
        /// <summary>Sickness: share of the healthy who fall ill each day at full severity, days until a sick man is well with ordinary care, share of the sick who die each day.</summary>
        public static float SickPerDay = 0.06f, SickDays = 7f, SickDeathsPerDay = 0.01f;
        /// <summary>Days in which a sickness fades to half its severity by itself.</summary>
        public static float SicknessHalfDays = 4f;

        // ---- Heroes ----

        /// <summary>Chance that a felled hero is badly hurt when nobody knows his wounds.</summary>
        public static float InjuryChanceUnknown = 0.5f;

        /// <summary>Days an injury lasts with ordinary care.</summary>
        public static float LimbDays = 14f, InternalDays = 21f;
        /// <summary>Better care than this doesn't make an injury heal any faster.</summary>
        public static float MostCare = 4f;
        /// <summary>Strength or speed left while the injury heals, and with an old wound.</summary>
        public static float HealingStrength = 0.85f, OldWoundStrength = 0.95f;
        /// <summary>However many injuries he has, this much is left.</summary>
        public static float LeastStrength = 0.7f;
        /// <summary>Chance that an injury leaves an old wound, had it healed with ordinary care. Slower healing raises it, faster lowers it.</summary>
        public static float OldWoundChance = 0.2f, MostOldWoundChance = 0.5f;
        public static int MostOldWounds = 2;
    }
}
