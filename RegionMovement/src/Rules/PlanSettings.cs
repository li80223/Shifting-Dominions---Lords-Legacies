namespace RegionMovement
{
    /// <summary>
    /// Every number and switch of the planned rules (this folder), in one place. All are first guesses.
    /// Nothing in the running mod uses these rules yet. To try a variant, pass a changed copy to a rule, or replace
    /// <see cref="Current"/> as a whole: worker threads may be reading it, so never edit it in place.
    /// The numbers of the rules already in play are in <see cref="ScoutingRules"/>.
    /// </summary>
    public sealed partial class PlanSettings
    {
        public static volatile PlanSettings Current = new PlanSettings();

        public PlanSettings Copy() => (PlanSettings)MemberwiseClone();

        // ---- Stances. Order: Marching, Screening, Hiding, Camped ----

        /// <summary>Travel speed.</summary>
        public double MarchSpeed = 1, ScreenSpeed = 0.9, HideSpeed = 0.6, CampSpeed = 0;
        /// <summary>How fast wounds and morale recover.</summary>
        public double MarchRest = 1, ScreenRest = 0.9, HideRest = 0.8, CampRest = 1.5;
        /// <summary>How hard the party is to surprise: added to the chance that an ambush fails to surprise it fully.</summary>
        public double MarchAlert = 0, ScreenAlert = 0.2, HideAlert = 0.1, CampAlert = -0.15;
        /// <summary>Hours until a new stance counts, and the extra hours for striking camp.</summary>
        public double MarchSetHours = 0, ScreenSetHours = 0.5, HideSetHours = 1, CampSetHours = 1, StrikeCampHours = 1;

        /// <summary>The AI hides in ground with at least this much cover, and only with this many men or fewer.</summary>
        public double AiHideCover = 0.45;
        public int AiHideMen = 150;
        /// <summary>The AI camps when this share of its men is wounded.</summary>
        public double AiCampWounded = 0.25;

        // ---- Ambush ----

        /// <summary>Cover the block must have (0.1 open, 0.9 thick forest). A disorganised target, such as one just landed on a beach, needs less.</summary>
        public double AmbushCover = 0.45, AmbushCoverDisorganised = 0.1;
        /// <summary>VARIANT: the ambusher must have been in the Hiding stance for this long. Off: being unseen is enough.</summary>
        public bool AmbushNeedsHiding = false;
        public double AmbushSetHours = 1;
        /// <summary>Chance of full surprise: base, plus up to this for being far better hidden than the target can see...</summary>
        public double AmbushBase = 0.35, AmbushHidden = 0.35;
        /// <summary>...plus up to this for lying in wait (full after so many hours), plus this against a disorganised target.</summary>
        public double AmbushPrepared = 0.2, AmbushPreparedHours = 4, AmbushDisorganised = 0.15;
        /// <summary>When full surprise fails, the chance that the target is still half surprised; otherwise it is an ordinary attack.</summary>
        public double AmbushHalf = 0.7;
        /// <summary>VARIANT: no dice. The chance above 0.5 is full surprise, above 0.25 half.</summary>
        public bool AmbushWithoutDice = false;

        /// <summary>What a full and a half surprise do: rounds they last, morale lost, share of the target's men ready to fight at the start.</summary>
        public int FullSurpriseRounds = 3, HalfSurpriseRounds = 1;
        public double FullSurpriseMorale = 23, HalfSurpriseMorale = 8, FullSurpriseReady = 0.4, HalfSurpriseReady = 0.7;

        // ---- Attack ----

        /// <summary>A screening party can order an attack on a party this many blocks away; anyone else only in its own block.</summary>
        public int ScreeningAttackReach = 1;

        // ---- Harass ----

        public int HarassReach = 1, HarassMinRaiders = 5;
        /// <summary>Raiders are the scouts or half the horsemen, whichever is more, but never more than this share of the men.</summary>
        public double HarassMaxShare = 0.33;
        /// <summary>What the target sends against them: its scouts, times their stance, plus this share of its horsemen.</summary>
        public double HarassHorseGuards = 0.25;
        /// <summary>Men the target loses per hour per square root of raiders, before its guards count; and the raiders' losses likewise.</summary>
        public double HarassHurt = 0.4, HarassRisk = 0.4;
        /// <summary>Most the target is slowed, and the share of raiders to its men that achieves it.</summary>
        public double HarassSlow = 0.4, HarassFullShare = 0.1;
        public double HarassMorale = 1.5;
        /// <summary>Chance per hour that the raiders are pinned and must fight, if the target's guards are as fast as they are.</summary>
        public double HarassPinned = 0.1;
        /// <summary>The target may halt and drive them off: its guards count this many times over.</summary>
        public double HarassDriveOff = 3;

        // ---- What the AI picks, by its strength against the target's ----

        public double AiAmbushStrength = 0.6, AiAttackStrength = 1.2, AiHarassStrength = 0.1;

        // ---- Knowledge ----

        /// <summary>Lookout divided by camouflage needed to know that something is there, and to know everything. Size is at 1: the "seen" of today.</summary>
        public double PresenceAt = 0.7, FullAt = 1.6;
        /// <summary>Hours without a new sighting until knowledge drops a step: from full, from size, from presence.</summary>
        public double FullFades = 6, SizeFades = 12, PresenceFades = 12;
        /// <summary>How far off the guess of a party's size can be.</summary>
        public double SizeError = 0.3;
        public double RainSight = 0.8, StormSight = 0.6, SnowSight = 0.85;
        /// <summary>VARIANT: who shares what they know. Riders carry news in this share of the hours a party would march.</summary>
        public NewsSharing Sharing = NewsSharing.FactionByRider;
        public double RiderHours = 0.5;
        /// <summary>Tracks: a party of 100 is noticed until they are about this old (hours), and what snow and rain do to them.</summary>
        public double TrackHours = 12, TrackSnow = 1.5, TrackRain = 0.4;

        // ---- Sneaking ----

        /// <summary>Extra hours a sneaking party walks to keep out of one watched block.</summary>
        public double SneakDetourHours = 8;

        // ---- Scout detachments and clashes ----

        public int DetachmentMin = 4;
        /// <summary>Hours a detachment can stay out, and its pace against a party's base speed, on foot and mounted.</summary>
        public double DetachmentHours = 24, DetachmentFoot = 1.2, DetachmentMounted = 1.7;
        /// <summary>It turns back after losing this share.</summary>
        public double DetachmentBreaks = 0.34;
        /// <summary>Scouts lost in a clash by the losers and the winners, and how long the losers' screen stays pulled in.</summary>
        public double ClashLoser = 0.25, ClashWinner = 0.08, ClashScreenHours = 4;
        public double ClashHorse = 0.5;

        // ---- Big armies. Bulk = men + 2 per beast + half per horse, as for camouflage ----

        /// <summary>Bulk that passes one point in an hour, and the bulk that marches as one body.</summary>
        public double ColumnPerHour = 1000, ColumnFree = 100;
        /// <summary>Hours it takes any party on the march to form up.</summary>
        public double FormUpHours = 0.5;
        /// <summary>Orders take longer by this much per doubling over 100 men, and per further party in the army.</summary>
        public double OrdersPerDoubling = 0.25, OrdersPerParty = 0.05;
        /// <summary>Bulk per hour through a crossing one map unit wide; queues up to the free hours don't count, and the most hours lost.</summary>
        public double CrossingPerHour = 700, CrossingFree = 0.5, CrossingMost = 2;
        /// <summary>Men-days of food in a block of plain; other ground against it; a village multiplies it.</summary>
        public double ForagePlain = 3000, ForageForest = 0.5, ForageDesert = 0.15, ForageSteppe = 0.6, ForageVillage = 2;

        // ---- Battles in stages. A round is 30 game minutes, as in the game ----

        public double RoundHours = 0.5;
        /// <summary>VARIANT off: no skirmish stage, every battle starts with the main fight, as in the game.</summary>
        public bool SkirmishStage = true;
        /// <summary>Rounds of skirmish before two sides that both only hold go their ways.</summary>
        public int SkirmishRounds = 6;
        /// <summary>Rounds of the main fight before a side may withdraw in order, and rounds of pursuit: the game's numbers.</summary>
        public int MainRounds = 8, PursuitRounds = 4;
        /// <summary>A side runs at this morale.</summary>
        public double BreakMorale = 20;
        /// <summary>Morale lost for losing all one's men, and the share of it won back for the enemy's losses.</summary>
        public double MoralePerLoss = 90, MoraleWonBack = 0.35;
        /// <summary>A disorganised side is ready to this share only, when its first stage begins.</summary>
        public double DisorganisedReady = 0.6;
        /// <summary>VARIANT: no fighting at night except surprises and pursuits; either side may slip off meanwhile.</summary>
        public bool PauseAtNight = false;
        /// <summary>VARIANT off: only parties in the same block can join a battle.</summary>
        public bool JoinFromNextBlock = true;

        /// <summary>The stand-in for losses, only until the game or Auto-resolve answers: men felled per round by n men = share x n^power.</summary>
        public double PlainLosses = 0.3, PlainPower = 0.6, PlainLuck = 0.3;
        public double SkirmishLosses = 0.35, SkirmishFoot = 0.1, PursuitLosses = 1.5, PursuitFoot = 0.2, SurprisedStrikes = 0.4, TrappedLosses = 1.5;

        /// <summary>The AI presses, holds or withdraws by its odds.</summary>
        public double AiPress = 1.0, AiWithdraw = 0.6, AiGiveUp = 0.35;

        /// <summary>
        /// Off: other modules are told nothing about battles. Even when on, there is nothing to tell until something in the game
        /// fills <see cref="BattleBook"/>.
        /// </summary>
        public bool PublishBattles = false;
    }
}
