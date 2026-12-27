namespace OverhaulAutoResolve.Rules
{
    /// <summary>Every number of the battle model, in one place. All are first guesses. Arrays are indexed by the enum named beside them.</summary>
    public static class Tuning
    {
        // ---- Pace ----

        /// <summary>
        /// Seconds of close fighting that one round stands for (the game plays a round every 30 minutes of campaign time).
        /// Chosen so that 100 levies a side lose half their men about as fast as in the normal game: in some 6 hours.
        /// </summary>
        public static float RoundSeconds = 1.4f;
        /// <summary>Seconds between one man's blows, as in Damage's test duels, and between his shots.</summary>
        public static float HandEvery = 1.6f, ShotEvery = 6f;
        /// <summary>No group loses more than this share of its men in a round.</summary>
        public static float MostLostPerRound = 0.25f;
        /// <summary>Steps between unhurt and fallen that a unit's men are sorted into. More is finer and slower.</summary>
        public static int WoundLevels = 12;

        // ---- Who gets to fight ----

        /// <summary>Up to this many men can all reach the enemy. Beyond it the front grows more slowly than the army.</summary>
        public static float FrontMen = 20f, FrontPower = 0.7f;
        /// <summary>At most this many can strike, or shoot at, one enemy.</summary>
        public static float HandPerEnemy = 2f, ShotPerEnemy = 3f;
        /// <summary>Share of the men who fight hand to hand, and who shoot. Rows by Stage, columns by Arm.</summary>
        public static float[,] HandShare = { { 0f, 0f, 0.3f, 0f }, { 1f, 0.4f, 1f, 0.3f }, { 0.4f, 0.2f, 1f, 0.7f } };
        public static float[,] ShotShare = { { 0f, 1f, 0f, 1f }, { 0f, 0.6f, 0f, 0.7f }, { 0f, 0.5f, 0f, 0.7f } };
        /// <summary>How likely each Arm is to be the one struck, by hand and by shot.</summary>
        public static float[] HandExposure = { 1f, 0.4f, 1f, 0.4f }, ShotExposure = { 1f, 0.8f, 1f, 0.8f };
        /// <summary>How well each Arm fights on this ground. Rows by Ground.</summary>
        public static float[,] GroundFactor = { { 1f, 1f, 1.1f, 1.1f }, { 1f, 0.8f, 0.7f, 0.6f }, { 0.9f, 1.1f, 0.7f, 0.8f }, { 1f, 1.1f, 0.8f, 0.8f } };

        // ---- Skill, shields, morale, surprise ----

        /// <summary>Share of blows that get past the guard of an equal (as in Damage's duels), and how much a full step in training moves it.</summary>
        public static float PastGuard = 0.5f, TrainingWeight = 0.4f, LeastPast = 0.15f, MostPast = 0.85f;
        /// <summary>Share of shots that hit: untrained, and what full training adds. A shield stops its share of those.</summary>
        public static float ShotHits = 0.15f, ShotHitsTrained = 0.35f, ShieldStops = 0.5f;
        /// <summary>
        /// UNDECIDED. The one number to change how often shots hit, bows and crossbows alike: it multiplies the share above, before shields. 1 = as it stands,
        /// 27 of 100 for a man of skill 100. Damage reckons with the time between shots that hit (23.5 s), so tell it when this changes.
        /// </summary>
        public static float ShotAccuracy = 1f;
        /// <summary>At low morale men fight at this strength, and at full strength from the higher value on.</summary>
        public static float LowMorale = 20f, SteadyMorale = 50f, LowMoraleStrength = 0.7f;
        /// <summary>How much easier surprised men are to hit; their shields are down too. How long that lasts and how many are ready is Map's to say.</summary>
        public static float SurprisedPast = 0.25f;
        /// <summary>UNDECIDED. Only where somebody other than Map knows of a surprise and no more than that: how long it lasts, and the share of men ready.</summary>
        public static int PlainSurpriseRounds = 3;
        public static float PlainSurpriseReady = 0.4f;
        /// <summary>UNDECIDED. Rounds until men who weren't ready join in, where no surprise says how long: a long column, a landing.</summary>
        public static int ReadyingRounds = 1;

        // ---- Horse and shooters ----

        /// <summary>UNDECIDED. Rounds that the first charge lasts, and how much harder horsemen strike in it. Rows of ChargeFactor by Ground.</summary>
        public static int ChargeRounds = 2;
        public static float[] ChargeFactor = { 1.8f, 1.1f, 1.0f, 1.3f };
        /// <summary>UNDECIDED. A charge into men with spears keeps this share of its extra force, and spearmen strike the horsemen so much better.</summary>
        public static float ChargeIntoSpears = 0.2f, SpearsAgainstCharge = 1.6f;
        /// <summary>Shooters are only hard to reach while others stand before them: it takes this many men for each shooter.</summary>
        public static float ScreenPerShooter = 0.5f;
        /// <summary>UNDECIDED. How well men who flee are caught, by Arm.</summary>
        public static float[] Caught = { 1f, 1f, 0.4f, 0.3f };

        // ---- Without the Damage module: close to the game's own armour rule ----

        public static float ArmourHalf = 50f, Health = 100f, PlainSpread = 0.3f;
        /// <summary>
        /// The game's own numbers. Of a blow that armour has already softened, this share always gets through; from the rest armour takes
        /// off so much per point. Cut, pierce, blunt.
        /// </summary>
        public static float[] AlwaysThrough = { 0.1f, 0.25f, 0.6f }, TakenPerPoint = { 0.5f, 0.33f, 0.2f };
        /// <summary>UNDECIDED. Extra chance that any hit fells a man, whatever his armour: the price of a victory over weak enemies. 0 = none.</summary>
        public static float LuckyHit = 0f;

        // ---- UNDECIDED: a battle from start to end. The owner has settled none of these; change them here only ----

        /// <summary>Rounds of shooting and riding about before the lines meet, unless Map says otherwise.</summary>
        public static int SkirmishRounds = 2;
        /// <summary>After the skirmish a side that may leave does so when its chance of winning is below this.</summary>
        public static float LeaveBelow = 0.2f;
        /// <summary>Rounds that a beaten side is pursued (4 in the game), and one that leaves in good order after a skirmish.</summary>
        public static int PursuitRounds = 4, LeavingRounds = 1;
        /// <summary>No side gives up before this many rounds (8 in the game), and none fights on after the last number.</summary>
        public static int LeastRounds = 8, MostRounds = 400;
        /// <summary>Hours of campaign time per round, as in the game.</summary>
        public static float HoursPerRound = 0.5f;
        /// <summary>A battle that lasts longer than this many hours ends undecided, and both sides part. 0 = no limit.</summary>
        public static float LongestHours = 0f;

        // ---- UNDECIDED: morale and rout ----

        /// <summary>Morale lost when all of a side has fallen, and won when all of the enemy has. In between by share.</summary>
        public static float LossPain = 80f, KillGain = 40f;
        /// <summary>Morale lost when units that hold all of a side's men run. A side at the last value gives up (20 in the game).</summary>
        public static float PanicPain = 30f, BreakMorale = 20f;
        /// <summary>Share of its men a raw unit loses before it runs; what full training adds; and what morale 0 or 100 takes or adds.</summary>
        public static float UnitBreaks = 0.35f, UnitBreaksTrained = 0.45f, UnitBreaksMorale = 0.2f;
        /// <summary>A unit whose side is losing the smaller share of its men holds out this much longer.</summary>
        public static float WinningHolds = 0.15f;

        // ---- UNDECIDED: who lives, when the game isn't asked ----

        /// <summary>The game's rule: chance to die = 1 / (1 + this x level + surgeon). A troop's level is about 1 + 5 x tier.</summary>
        public static float SurvivalPerLevel = 0.02f;

        // ---- Without the Units module: training by tier, as Units gives newcomers ----

        public static float[] TrainingByTier = { 0.1f, 0.15f, 0.25f, 0.35f, 0.45f, 0.55f, 0.65f };

        // ---- UNDECIDED: strength for AI lords ----

        /// <summary>1 = a man's strength counts in full; less brings strong and weak men closer together.</summary>
        public static float StrengthPower = 1f;
        /// <summary>How surely the stronger side wins: chance = r^x / (1 + r^x), where r is how many times stronger it is.</summary>
        public static float OddsPower = 6f;

        // ---- UNDECIDED and OFF: our own sieges, raids and sea battles. While these are false the game's rules fight them ----

        public static bool OwnSieges = false, OwnRaids = false, OwnSeaBattles = false;

        /// <summary>Men who can fight at once on the ladders, at a gate that a ram has opened, from one tower, and in one breach.</summary>
        public static float LadderMen = 12f, GateMen = 15f, TowerMen = 12f, BreachMen = 30f;
        /// <summary>How well men fight while climbing a ladder, coming off a tower, and in a gate or breach.</summary>
        public static float OnLadder = 0.4f, OffTower = 0.8f, InBreach = 0.9f;
        /// <summary>What each wall level adds to the defenders' fighting on the wall; the shots a wall and the attackers' own shelters stop.</summary>
        public static float WallLevelHelps = 0.1f, WallCover = 0.7f, ShelterCover = 0.2f;
        /// <summary>Each of the attackers' engines takes this from the walls' cover, down to the least.</summary>
        public static float EngineOpens = 0.08f, LeastWallCover = 0.2f;
        /// <summary>The defenders leave the wall when they have lost this share of their men; earlier by so much for each breach.</summary>
        public static float WallHeld = 0.35f, BreachHurries = 0.1f;
        /// <summary>Men who can fight at once in the streets, and how much better those at home do there.</summary>
        public static float StreetMen = 60f, AtHome = 1.15f;

        /// <summary>The game's own help for a village's defenders.</summary>
        public static float VillageHelps = 1.25f;
        /// <summary>A village resists when its chance is at least this.</summary>
        public static float ResistsFrom = 0.15f;

        /// <summary>Rounds of shooting before ships lie side by side; men who can fight across one rail, for each size of the smaller ship.</summary>
        public static int ClosingRounds = 3;
        public static float RailMen = 10f;
        /// <summary>Cover of a ship's sides, and the share of a sunken ship's men who are lost with it.</summary>
        public static float ShipCover = 0.3f, Drowned = 0.5f;
        /// <summary>Share of a middling ship's hull that one engine breaks in a round, and one ramming.</summary>
        public static float EngineBreaks = 0.01f, RamBreaks = 0.15f;

        // ---- Watching only: our losses beside the game's, in the log. OFF ----

        /// <summary>Set for each campaign by whether the file watch-on.txt lies in the module's folder (Game/BattleWatch.cs). Not to be changed here.</summary>
        public static bool WatchBattles = false;
        /// <summary>New pairs of troops that Damage may be asked for in one tick; it works them out in the background. And battles worked out in one tick.</summary>
        public static int WatchPairsPerTick = 40, WatchBattlesPerTick = 1;
        /// <summary>How often a pair is asked again while Damage has no answer; and finished battles that may wait for their tick.</summary>
        public static int WatchMostTries = 600, WatchMostWaiting = 20;
        /// <summary>Battles logged in one session, and the most groups on both sides together. Larger ones are noted as skipped.</summary>
        public static int WatchMostBattles = 500, WatchMostGroups = 80;
        /// <summary>For reading a troop: how much the armour of each part counts in his average.</summary>
        public static float HeadPart = 0.2f, BodyPart = 0.4f, ArmPart = 0.2f, LegPart = 0.2f;
        /// <summary>The game's own: what a surgeon is worth in battles without the player.</summary>
        public static float SurgeonWithoutPlayer = 0.25f;

        // ---- Answering the game hit by hit ----

        /// <summary>The usual chance that one simulated hit fells a man. The game's own is 20 to 40%; keeping to that keeps experience the same.</summary>
        public static float UsualChance = 0.3f;
        /// <summary>Hits the game may be asked to simulate for one side in one round.</summary>
        public static int MostHits = 400;
    }
}
