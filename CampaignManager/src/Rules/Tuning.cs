namespace OverhaulCampaignManager.Rules
{
    /// <summary>
    /// Every number of the module. All are first guesses until a recorder has shown how campaigns run by themselves.
    /// Days are those of a normal year (84 days). In the game's fast mode a year has 24; Calendar converts.
    /// </summary>
    public static class Tuning
    {
        // ---- Time ----
        /// <summary>A year, and also the 12 weeks over which change is measured.</summary>
        public const float Year = 84, Season = 84;

        // ---- The world ----
        public const float TownLand = 2, CastleLand = 1;
        /// <summary>How many real powers there should be until Technology's story says otherwise.</summary>
        public const float ExpectedPowers = 5;
        /// <summary>One-sided: this share of the expected powers is left, or one power holds more than this share of everything.</summary>
        public const float OneSidedPowers = 0.5f, OneSidedShare = 0.5f;
        /// <summary>How far past a limit counts as clearly better, and days it must last to raise and to end a verdict.</summary>
        public const float ClearlyBetter = 1.1f, WorldRaise = 21, WorldEnd = 28;
        /// <summary>A snowball: this share of the powers of 12 weeks ago is left, and fewer than this many times the expected ones.</summary>
        public const float SnowballTrend = 0.8f, SnowballBelow = 1.2f;
        /// <summary>A standstill: at most this many places changed hands in 12 weeks, for this long.</summary>
        public const int HardlyMoved = 1;
        public const float StandstillRaise = 84;
        /// <summary>How much each trouble matters, where a one-sided world is 1.</summary>
        public const float NarrowingConcern = 0.5f, SnowballConcern = 0.25f, StandstillConcern = 0.4f;

        // ---- A realm that can't recover ----
        /// <summary>Below this much land it never was a power.</summary>
        public const float OnceHadLand = 4;
        /// <summary>Share of its best land or strength, whichever is worse: dying, and recovered.</summary>
        public const float FadingLeft = 0.25f, RealmRecovered = 0.4f;
        public const float RealmRaise = 21, RealmEnd = 28;

        // ---- A player who can't recover ----
        /// <summary>Below this best strength there was nothing to lose yet.</summary>
        public const int OnceHadMen = 30;
        public const float FewMenLeft = 0.2f;
        /// <summary>Of the cost of getting back to half the best strength.</summary>
        public const float LittleGoldLeft = 0.25f;
        public const float DaysUntilRuined = 14;
        /// <summary>A rough price for a soldier, his gear and training, to judge what gold can bring back.</summary>
        public const float GoldPerMan = 150;
        /// <summary>What ends that verdict: either of these, for this long.</summary>
        public const float EnoughMen = 0.35f, EnoughGold = 0.5f, DaysUntilRecovered = 7;

        // ---- Limits on ourselves ----
        public const float QuietStart = 84;
        public const float BetweenLarge = 42;
        public const float BetweenSame = 84;
        public const float Warning = 5;
        /// <summary>What the "Harsh" setting makes of both pauses.</summary>
        public const float HarshPauses = 0.5f;
        /// <summary>Real days a warning lasts at least, also in fast mode.</summary>
        public const float LeastWarningInGameDays = 3;
        /// <summary>Quiet after a large event ends, after one of the story's, and how long one may be put off before it is dropped.</summary>
        public const float QuietAfter = 21, LongestWait = 14;
        /// <summary>The same settlement is left alone for two years.</summary>
        public const float BetweenSamePlace = 168;
        /// <summary>Points to spend: at the start, at most, and earned per 42 days.</summary>
        public const float BudgetStart = 1, BudgetMost = 4, BudgetPer42 = 1, HarshBudget = 2;
        /// <summary>Of the men the world lost in a season, how many may come back through us.</summary>
        public const float MenComeBack = 0.25f;
        /// <summary>Below this weight an event wouldn't help enough. And the weight of doing nothing.</summary>
        public const float LeastWeight = 0.05f, NothingWeight = 0.15f, HarshNothingWeight = 0.05f;
        /// <summary>A tool is fresh again after this long; just used, it still keeps this much of its weight.</summary>
        public const float FreshAgain = 336, StaleWeight = 0.25f;

        // ---- Unrest in conquered land ----
        public const float UnrestCost = 0.5f, UnrestHelp = 0.5f, UnrestDays = 28, UnrestPerDay = 0.5f;
        /// <summary>Conquered between these many days ago. Below this loyalty the game's own rebellion is at work already.</summary>
        public const float UnrestFrom = 14, UnrestUntil = 336, AlreadyRising = 25;

        // ---- New and returning kingdoms ----
        public const float RebelCost = 2.5f, RebelHelp = 1, RestoreHelp = 0.9f, RebelDays = 42;
        /// <summary>The game makes rebels an ordinary clan after this long.</summary>
        public const float RebelsAccepted = 30;
        /// <summary>Loyalty at which a second town is ready to join.</summary>
        public const float ReadyToRise = 35;
        /// <summary>Strength a new kingdom should have, against the average realm, and never less than the game needs to let it act.</summary>
        public const float NewKingdomStrength = 0.35f;
        public const int NewKingdomLeast = 600;

        // ---- Help for dying kingdoms ----
        public const float RealmHelpCost = 1, RealmHelp = 0.8f, RealmHelpDays = 28;
        /// <summary>Up to this share of its best strength.</summary>
        public const float RealmHelpUpTo = 0.4f;
        /// <summary>An ally gives this share of its own men, and only if it is this many times as strong.</summary>
        public const float AllyGives = 0.15f, AllyStronger = 1.5f;

        // ---- Saviours ----
        public const float SaviourCost = 1, SaviourDays = 14;
        /// <summary>Up to this share of the player's best strength, and at least this many men, or it isn't worth telling.</summary>
        public const float SaviourUpTo = 0.33f;
        public const int SaviourLeast = 8;

        // ---- Disease ----
        public const float CampCost = 0.5f, CampHelp = 0.2f, CampDays = 21;
        public const float CampedLong = 14, HungryLong = 3, ManyUntreated = 0.25f;
        /// <summary>Fewer men than this don't make a camp that breeds sickness.</summary>
        public const int CrowdedCamp = 60;
        public const float EpidemicCost = 2, EpidemicHelpLargest = 0.6f, EpidemicHelpOther = 0.2f, EpidemicDays = 84;
        public const float SiegeLong = 21, SackRecent = 21;
        /// <summary>Below this world wealth (Technology's dark age) no epidemic and no raiders.</summary>
        public const float TooPoor = 0.6f;
        /// <summary>How long one place is ill, the chance per week and link to pass it on, and how much of all places it may reach.</summary>
        public const float PlaceIllDays = 28, SpreadPerWeek = 0.12f, GatesClosed = 0.3f, MostPlaces = 0.33f;

        /// <summary>At full severity, the share of its men and wealth an ill place loses in a week.</summary>
        public const float EpidemicWeeklyLoss = 0.06f;
        /// <summary>Camp sickness: share of the men ill at first at full severity; then, per day, what is caught, who dies, who recovers, who is left behind.</summary>
        public const float FirstIll = 0.15f;
        public const float CatchMarching = 0.35f, CatchResting = 0.2f, CatchHealer = 0.12f;
        public const float DieMarching = 0.02f, DieResting = 0.008f, DieHealer = 0.004f;
        public const float HealMarching = 0.08f, HealResting = 0.15f, HealHealer = 0.2f;
        public const float LeftPerDay = 0.6f;

        // ---- Raiders ----
        public const float RaidCost = 2, RaidHelp = 0.7f, RaidDays = 42;
        public const int RaidLeast = 80;
        /// <summary>From this wealth on, a place may be called rich when the reason is told.</summary>
        public const float StillRich = 0.9f;
        /// <summary>Of the masterless men, how many follow one leader; and of the target realm's strength, the most that come.</summary>
        public const float RaidGather = 0.6f, RaidAgainst = 0.15f;
        /// <summary>A weight for land far from any edge, where only deserters can come from.</summary>
        public const float RaidInland = 0.5f;

        // ---- Growing pains, an alternative to events ----
        /// <summary>Free up to this many fair shares; then, at full strain, points of loyalty and share of strength lost.</summary>
        public const float StrainFreeShares = 1.5f, StrainLoyalty = 30, StrainUpkeep = 0.4f;

        // ---- History ----
        public const float KeepOrdinaryEvents = 84;
        public const int MostEvents = 5000;
    }
}
