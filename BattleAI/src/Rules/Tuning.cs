namespace OverhaulBattleAI.Rules
{
    /// <summary>Every tuning number of the module, except the tables per culture and per kind of unit in Doctrine.cs. All first guesses.</summary>
    public static class Tuning
    {
        // ---- Scale ----

        /// <summary>A side with fewer men than this fights as individuals.</summary>
        public const int IndividualsBelow = 40;
        /// <summary>Once it has chosen, a side needs this many men more or fewer to change its mind, so it doesn't flicker.</summary>
        public const int ScaleMargin = 10;
        /// <summary>The game gives a side eight ordinary formations. With more units than that, some must share one.</summary>
        public const int Formations = 8;

        // ---- Units worked out from the soldiers ----

        /// <summary>Training by troop tier: the same line as in the Units module, so its units and worked-out ones compare fairly.</summary>
        public const float TrainingBase = 0.05f, TrainingPerTier = 0.1f;
        /// <summary>Share of the best armour in the game from which riders count as heavy cavalry.</summary>
        public const float HeavyArmour = 0.5f;

        // ---- Keeping to the plan ----

        public const float DisciplineBase = 0.2f, DisciplineFromTraining = 0.6f;
        /// <summary>A captain who stands with his unit steadies it.</summary>
        public const float CaptainSteadies = 0.15f;

        // ---- A unit that runs itself ----

        /// <summary>How far a unit without any training can be wrong about how weak an enemy unit is.</summary>
        public const float UnitMisjudges = 0.25f;
        /// <summary>Seconds to be in order again after a charge: raw, and the best.</summary>
        public const float FormUpRaw = 14f, FormUpBest = 5f;
        /// <summary>Training for a wedge, a square, or a charge in order; and for running away on purpose.</summary>
        public const float DrillFrom = 0.35f, FeignsFrom = 0.45f;
        /// <summary>Share of long weapons that stops horses, and of shields that makes a wall.</summary>
        public const float BracesFrom = 0.4f, WallFrom = 0.6f;
        /// <summary>An enemy who comes is a threat from this near, in metres.</summary>
        public const float ThreatRidersM = 60f, ThreatFootM = 25f;
        /// <summary>Riders: metres per second at a gallop, seconds a light and a heavy pass last from the first contact on, and at most on the way in and out.</summary>
        public const float RidesAt = 9f, PassLight = 5f, PassHeavy = 9f, RideInAtMost = 25f, PullOutAtMost = 15f;
        /// <summary>Light riders are off again when help is this many seconds away. Then they ride until they are this many metres clear.</summary>
        public const float HelpMargin = 4f, ClearM = 50f;
        /// <summary>The hammer falls on an enemy who has been held this many seconds.</summary>
        public const float HeldFor = 6f;
        /// <summary>A hammer or flank guard whose phase has come, but whose chance has not, goes by itself after so many seconds.</summary>
        public const float WaitsAtMost = 120;
        /// <summary>A flank guard goes no farther than this. Foot with javelins or bows shoots at enemies this near while it waits.</summary>
        public const float GuardsWithinM = 80f, ShootsWithinM = 90f;
        /// <summary>Evading riders lose patience after so many seconds in which nobody was hurt; so many later they attack whoever is there.</summary>
        public const float EvadesPatiently = 40, PatienceWears = 60;
        /// <summary>Archers on foot back away from an enemy for at most so many seconds.</summary>
        public const float BacksAwayAtMost = 20;
        /// <summary>Archers without arrows join in from this much weakness on, instead of their usual 0.8.</summary>
        public const float EmptyQuiverStrikesAt = 0.5f;
        /// <summary>Where a charge breaks in: archers draw it, set spears keep it away, and so does each metre.</summary>
        public const float BreakShooters = 0.3f, BreakSpears = 1f, FarPerM = 0.003f;

        // ---- The commander ----

        /// <summary>Tactics at which the first and second set of ideas opens, as in the game; and from which he misjudges nothing.</summary>
        public const float TacticsFirst = 20, TacticsSecond = 50, TacticsSeesAll = 200;
        /// <summary>How wrong a commander without skill can be about the enemy.</summary>
        public const float CommanderMisjudges = 0.4f;
        /// <summary>Share of the army that an idea needs.</summary>
        public const float VanguardNeeds = 0.1f, HammerNeeds = 0.08f, AnvilNeeds = 0.25f, ShootersNeeded = 0.15f, EvadersNeeded = 0.3f;
        /// <summary>How much his culture's way and the plan he already has count.</summary>
        public const float CultureLeans = 0.15f, KeepsPlan = 0.2f;
        /// <summary>With this many units of foot, one is held back.</summary>
        public const int ReserveFrom = 4;
        /// <summary>Seconds a phase may last at most, and seconds of quiet after which the plan goes on: a side that wants the fight, and one that doesn't.</summary>
        public const float DeployAtMost = 40, ApproachAtMost = 240, FixAtMost = 45, QuietAttacker = 45, QuietDefender = 120;
        /// <summary>Everyone pursues once this share of the enemy's units flees.</summary>
        public const float PursuesFrom = 0.6f;
        /// <summary>Seconds before a poor and a good commander has a new plan, and until he thinks about another.</summary>
        public const float ReplanRaw = 25, ReplanBest = 5, ReplanAgain = 45;
        /// <summary>Seconds of calm until a unit is back in the plan, raw and best; and its mood, drawn once per battle.</summary>
        public const float ReturnRaw = 25, ReturnBest = 6, MoodMost = 0.1f;

        // ---- Morale of a unit, 0 to 1 ----

        public const float NerveBase = 0.55f, NerveFromTraining = 0.3f, NerveCaptain = 0.05f;
        /// <summary>What the best training takes off a shock.</summary>
        public const float NerveTrained = 0.6f;
        /// <summary>A unit that loses all its men loses this much, and each man counts more once half are gone.</summary>
        public const float NervePerLoss = 0.8f, NerveHalfGone = 1.4f;
        public const float ShakenBelow = 0.5f, WaversBelow = 0.3f, BreaksAt = 0.15f;
        /// <summary>Of its first nerve, what a unit with hardly a man left can still get back to.</summary>
        public const float CeilingLeast = 0.4f;
        /// <summary>The same shock again within so many seconds counts only this much.</summary>
        public const float ShockAgain = 10, ShockRepeated = 0.33f;
        /// <summary>Per second: in melee, outnumbered, under arrows without an answer; and back again when left alone, or while running with nobody after it.</summary>
        public const float WornContact = 0.002f, WornOutnumbered = 0.004f, WornArrows = 0.002f, NerveBack = 0.006f, NerveBackRunning = 0.015f;
        public const float CaptainRallies = 1.5f;
        /// <summary>A broken unit comes back when no enemy is within so many metres for so many seconds, its nerve is up to this, and enough of it is left.</summary>
        public const float RalliesBeyondM = 60, RalliesAfter = 10, RalliesAt = 0.35f, RalliesFromLeft = 0.3f;
        /// <summary>Only well-trained units come back a second time.</summary>
        public const float RalliesTwiceFrom = 0.55f;
        /// <summary>A unit that breaks shakes friends this near.</summary>
        public const float FearSpreadsM = 40;

        // ---- Shooting ----

        /// <summary>Metres at which a standing man is hit half the time, at skill 30, 100, 200 and 300. Copied from Combat's design, section 15.</summary>
        public static readonly float[] BowHalfM = { 15, 25, 45, 70 }, CrossbowHalfM = { 25, 33, 43, 52 }, ThrownHalfM = { 8, 12, 18, 25 };
        /// <summary>How far shots spread at that distance, in metres each way.</summary>
        public const float SpreadAtHalf = 0.366f;
        /// <summary>What a shield facing the archers stops.</summary>
        public const float ShieldsStop = 0.7f;
        /// <summary>Hits per arrow for which a trained unit shoots with a full quiver, and the share of it that is enough for a raw one.</summary>
        public const float WorthShot = 0.12f, OpensEarly = 0.3f;
        /// <summary>The farthest and nearest place a unit takes to shoot from, in metres.</summary>
        public const float ShootsFromMost = 150, ShootsFromLeast = 15;
        /// <summary>Discipline to keep the arrows on order, and to shoot together.</summary>
        public const float HoldsFireFrom = 0.4f, VolleysFrom = 0.45f;
        /// <summary>Closer than this a volley is too slow. An enemy who comes gets everything from this near.</summary>
        public const float VolleyLeastM = 30, LastShotsM = 25;
        /// <summary>From here on arrows fly high enough to pass over friends.</summary>
        public const float LobsFromM = 50;
        /// <summary>Share of hits on friends that is accepted, and by a ruthless commander.</summary>
        public const float FriendRisk = 0.1f, FriendRiskRuthless = 0.35f;
        /// <summary>The last arrows are kept for an enemy who comes.</summary>
        public const float LastArrows = 0.2f;
        /// <summary>Seconds between ranks; and the share of a unit that must be hit at once to frighten it.</summary>
        public const float RankEvery = 4, VolleyFrightens = 0.05f;

        // ---- Seizing on a weak enemy: how much each weakness counts, 1 in all ----

        public const float WeakTurnedAway = 0.25f, WeakBusy = 0.2f, WeakLoose = 0.15f, WeakShaken = 0.15f, WeakOutnumbered = 0.25f;

        // ---- Careful soldiers: distance ----

        /// <summary>A man hurts as far as his weapon is long plus this, measured from his middle.</summary>
        public const float ArmM = 0.7f;
        /// <summary>
        /// Inside an enemy's weapon: closer than this share of its length, plus half a body. From there it hardly bites any more.
        /// The share is Damage's own figure (Reach.cs, Tuning.ThrustNoBiteAt); if Damage changes it, change it here.
        /// </summary>
        public const float InsideShare = 0.6f, HalfBodyM = 0.2f;
        /// <summary>A weapon this much shorter is better once inside.</summary>
        public const float ShorterByM = 0.2f;
        /// <summary>A man waits this much farther away than the enemy can reach.</summary>
        public const float SafetyM = 0.3f;
        /// <summary>UNDECIDED, our assumption: a safe distance also counts the enemy's step, the player's too.</summary>
        public const bool MindsHisStep = true;
        /// <summary>How fast a man goes in, guard up, in metres per second.</summary>
        public const float GoesInAt = 2.5f;

        // ---- Careful soldiers: how good an opening a man wants, from 0 to 1 ----

        public const float CautionBase = 0.3f, CautionPerMetre = 0.35f;
        public const float CautionHurt = 0.3f, CautionWinded = 0.15f, CautionPerFoe = 0.1f;
        public const float BoldShield = 0.15f, BoldArmour = 0.2f, BoldPerFriend = 0.1f, BoldSkill = 0.2f;
        /// <summary>Friends beside him never bring his caution below this.</summary>
        public const float CautionOwnLife = 0.25f;
        /// <summary>However strong and well supported he is, a man who has only just met his enemy wants at least this much of an opening.</summary>
        public const float CautionLeast = 0.1f;
        /// <summary>Friends beside him, and enemies beyond the first, count up to this many.</summary>
        public const int NeighboursCount = 3;
        /// <summary>Added to his caution when his morale is gone, and in shock. Guesses, and nobody supplies either yet.</summary>
        public const float CautionMorale = 0.25f, CautionShock = 0.35f;
        /// <summary>Waiting wears caution down to nothing over this many seconds. The side that wants the fight has less patience.</summary>
        public const float PatienceSeconds = 12f, PatienceAttacker = 6f;

        // ---- Careful soldiers: openings ----

        public const float OpenTurnedAway = 0.8f, OpenBusy = 0.6f, OpenWinded = 0.4f;
        /// <summary>How far a man without any skill can be wrong about an opening.</summary>
        public const float Misjudges = 0.3f;

        // ---- Careful soldiers: a line ----

        /// <summary>A unit needs this much discipline to step back together without falling apart.</summary>
        public const float GivesGroundFrom = 0.5f;

        // ---- Careful soldiers in the game: one man among his friends ----

        /// <summary>Farther from an enemy than this, in metres, the game moves him alone. More than the ring of a spearman with his quick step (3.8).</summary>
        public const float CareFromM = 5f;
        /// <summary>Who has an enemy this near is watched, so that a running man is seen before he is through the ring.</summary>
        public const float LooksFromM = 6.5f;
        /// <summary>At most so many men think at the same time, and how much nearer to the player, in metres, another must be to take a man's turn. The first is a guess, to be measured.</summary>
        public const int ThinkersMost = 60;
        public const float KeepsAttentionM = 5f;
        /// <summary>Seconds between a man's thoughts, and between two looks at who has an enemy near. A decision that isn't renewed ends by itself.</summary>
        public const float ThinksEvery = 0.25f, LooksEvery = 0.5f, DecisionLasts = 0.6f;
        /// <summary>This far from his place in the formation, in metres, he does what the formation wants: in a close one, and in loose order.</summary>
        public const float OffPlaceTight = 1f, OffPlaceLoose = 2f;
        /// <summary>He comes no nearer to a friend's back than this, in metres from middle to middle; the second figure while that friend walks on.</summary>
        public const float BehindFriendM = 1.2f, OnHisHeelsM = 1f;
        /// <summary>That much more room before a man who stopped behind a friend sets off again.</summary>
        public const float SetsOffM = 0.5f;
        /// <summary>A friend this near behind him, in metres, makes a line of them.</summary>
        public const float LineWithinM = 2.5f;
        /// <summary>Friends on one enemy; further ones keep out.</summary>
        public const int AtMostOnOne = 3;
        /// <summary>He walks back for so many seconds at most.</summary>
        public const float BackAtMost = 1.5f;
        /// <summary>Slack around the distance at which he waits, so he doesn't twitch.</summary>
        public const float StandSlackM = 0.2f;
        /// <summary>He never means to come nearer than this, middle to middle: in 209 hits of the first battles no two men were closer than 1.11 m. And the share of his reach at which he hits well.</summary>
        public const float NearestM = 1.2f, HitsWellAt = 0.85f;
        /// <summary>How hard he steps in and back at a run; the pace may shorten it.</summary>
        public const float StepInInput = 0.9f, StepBackInput = 0.9f;

        // ---- Careful soldiers in the game: pace. UNDECIDED, all of it ----

        /// <summary>The combat walk as shares of a full run, the same as Combat's for the player.</summary>
        public const float WalkForwards = 0.6f, WalkSideways = 0.5f, WalkBackwards = 0.45f;
        /// <summary>Seconds without a reason to hurry before he slows down again, and how much of the way from walk to run he changes in a second.</summary>
        public const float PaceHolds = 0.75f, HasteChanges = 3f;
        /// <summary>He runs after an enemy who draws away this fast, in metres per second.</summary>
        public const float DrawsAwayAt = 0.5f;
        /// <summary>Near enough to strike with a quick step he comes on this slowly.</summary>
        public const float CreepInput = 0.3f;

        // ---- Careful soldiers in the game: breath and stamina, as Combat tells them. UNDECIDED, all of it. Shares of a fresh man ----

        /// <summary>Missing breath counts from the first figure on, and fully from the second.</summary>
        public const float WindedFrom = 0.5f, WindedFull = 0.85f;
        /// <summary>Stamina gone for the whole battle: how much better an opening he wants, and by how much longer he waits for it, when all is gone.</summary>
        public const float CautionSpent = 0.25f, PatienceSpent = 0.5f;
        /// <summary>
        /// THE COSTS OF A BLOW, copied from Combat 0.14.0 for a sword: what a blow takes of a full breath, how much more when it meets nothing (a
        /// parry costs double, a block nothing more), and what he keeps for his guard. Only used while Combat doesn't tell how many blows are left.
        /// </summary>
        public const float BlowCost = 0.20f, WastedCost = 0.10f, KeepsBreath = 0.1f;
        /// <summary>
        /// One rule for getting his breath back, after every burst and whenever he has no breath for a safe blow: so many seconds at least,
        /// until he has the third figure or nearly all that can come back, and the second at most.
        /// </summary>
        public const float RestsAtLeast = 4f, RestsAtMost = 6f, RestsUntil = 0.7f, RestsNearCap = 0.9f;
        /// <summary>Who has no breath for a single safe blow even then goes on defending, but only until here: two such men must not stare at each other for ever. Then not again for so many seconds, unless he bursts.</summary>
        public const float RestsGivesUp = 12f, RestsAgain = 6f;
        /// <summary>Metres farther out than usual while he does; and only an opening this good ends it early.</summary>
        public const float RestsFartherM = 0.4f, BreakOpening = 0.8f;
        /// <summary>Under a charge he sprints between these distances to the enemy, in metres; running away, while one is this near.</summary>
        public const float SprintFromM = 12f, SprintToM = 3f, SprintFleeM = 8f;
        /// <summary>The breath he wants before he starts to sprint in a charge, and at which he stops; the same for his life. Below 0.35 it hardly helps.</summary>
        public const float SprintBreath = 0.6f, SprintStops = 0.35f, FleeBreath = 0.35f, FleeStops = 0.15f;
        /// <summary>A sprint is asked for this many seconds at a time, a little longer than between two looks.</summary>
        public const float SprintSeconds = 0.8f;

        // ---- Careful soldiers in the game: bursts of blows. UNDECIDED, all of it ----

        /// <summary>
        /// With timed blocks the most is what his skill links (<see cref="LinksLeast"/>), and one more only to break a guard. The rest is for an older Combat.
        /// Blows he means to strike in one turn, if he has the breath; the most when that is sure to break a held guard; and the most for who can
        /// only stab.</summary>
        public const int BurstLeast = 2, BurstMost = 3, BurstStabs = 2, BlowsCounted = 6;
        /// <summary>He doesn't follow an enemy who gets farther than this out of his reach.</summary>
        public const float BurstFollowsM = 0.4f;
        /// <summary>Seconds without an opponent after which he may strike at an opening.</summary>
        public const float AloneFor = 3f;
        /// <summary>Seconds from one pairing to the next, and how long a helper who is ready waits for the main man to rest before he goes himself.</summary>
        public const float PairsEvery = 0.28f, HelperWaits = 4f;
        /// <summary>From here on a guard, his own or the enemy's, counts as nearly broken.</summary>
        public const float GuardNearlyGone = 0.7f;
        /// <summary>Seconds a guard is only held before it is worth hammering, and how good an opening it is: fresh, nearly broken, and when he can't break it in one burst.</summary>
        public const float GuardHeldFor = 1.5f, OpenGuard = 0.45f, OpenGuardWorn = 0.9f, OpenGuardHard = 0.2f;
        /// <summary>The last metres to where he wants to stand he goes slowly, or he runs on into reach until his next thought.</summary>
        public const float SlowsBeforeM = 0.8f;
        /// <summary>Seconds a guard counts as just broken.</summary>
        public const float BrokenFor = 0.6f;
        /// <summary>UNDECIDED, ours. Seconds an order to attack stays at least, so that a swing just begun isn't taken back.</summary>
        public const float HintHolds = 0.5f;
        /// <summary>Metres outside his own reach where the next man waits and threatens.</summary>
        public const float ThreatensFartherM = 0.4f;
        /// <summary>Seconds an enemy has to himself after one man's burst before the next man starts his.</summary>
        public const float BurstsApart = 2.5f;

        // ---- How long a swing takes, and how many he links: COPIED FROM COMBAT 0.16.5. ALL OF IT IS HERE; SwingTimes works it out for each man ----

        /// <summary>Seconds to draw back at middling skill: a dagger, a sword, a great axe. Without skill 1.35 times as long, at skill 300 less by the second figure; the engine never needs less than the third.</summary>
        public static readonly float[] DrawSeconds = { 0.153f, 0.304f, 0.4f };
        public const float DrawUnskilled = 1.35f, DrawSkill = 0.7f, DrawLeast = 0.24f;
        /// <summary>Seconds from letting go to the hit, and how much less at skill 300.</summary>
        public const float FliesSeconds = 0.28f, FliesSkill = 0.02f;
        /// <summary>Seconds after a hit before he can do anything else, for the same three weapons, by skill as above; and how many times as long after a miss.</summary>
        public static readonly float[] RecoverSeconds = { 0.088f, 0.2f, 0.265f };
        public const float RecoverUnskilled = 1.25f, RecoverSkill = 0.5f, MissRecovers = 2.77f;
        /// <summary>Without any breath all of it takes this much longer.</summary>
        public const float TiredTakes = 0.26f;
        /// <summary>Blows he links before they cost extra: without skill, and so many more at skill 300. After so many seconds without a blow a new row begins.</summary>
        public const int LinksLeast = 2, LinksSkill = 3;
        public const float RowEnds = 2.2f;
        /// <summary>Seconds that Combat's quick step takes. Its length comes from Combat for each man; without an answer there is none.</summary>
        public const float StepSeconds = 0.3f;
        /// <summary>Only until Combat tells who has the initiative: for so long the man whose blow was parried can't strike again.</summary>
        public const float ParryLeads = 0.9f;
        /// <summary>
        /// OURS, a guess from the first battles: how long the engine may take to begin a blow once he is in reach, between two blows, at a sudden
        /// chance, and with the way in. The blow itself comes on top.
        /// </summary>
        public const float BeginsNext = 1f, BeginsSingle = 0.7f, BeginsFirst = 2.7f, BeginsSet = 1.3f;

        // ---- Timed blocks: COPIED FROM THE FINISHED COMBAT 0.16.0. All of them are here and nowhere else ----

        /// <summary>
        /// Metres from middle to middle: up to the first figure it is as close as it gets, from the second on close quarters are over. In there a
        /// block with a sword or longer counts for only 35% of its time, a dagger's for all of it.
        /// </summary>
        public const float CloseFull = 1.2f, CloseFades = 1.4f;
        /// <summary>A block, of a full breath, half of it back when it stops an easy blow; and how long a man is open after one that failed.</summary>
        public const float BlockCost = 0.06f, BlockFailedOpen = 1f;
        /// <summary>
        /// Combat 0.16.2 tells of a man whose block failed that he is open for 1.75 s, but in the last part, the first figure, he can block again. A
        /// broken guard and a parry are told for 1.1 s at most, so more than the second figure, within the third after a hit, is a failed block.
        /// </summary>
        public const float ShakenSeconds = 0.75f, ShakenReads = 1.25f, ShakenAfterHit = 0.6f;
        /// <summary>
        /// A man on the ground, COPIED FROM COMBAT 0.16.3 (StepIn.DownBelow, EndsAtDown, BodiesEnemy), a guess until it is seen in the game: how far
        /// below the shoulder he lies, the part of the reach that is left where a step to him ends, and where bodies stop it.
        /// </summary>
        public const float LiesBelowM = 1.1f, DownEndsAt = 0.9f, BodiesM = 1.11f;
        /// <summary>UNDECIDED, ours. From how far beyond his reach a second man still comes for his one blow at a man on the ground.</summary>
        public const float JoinsFromM = 2f;
        /// <summary>
        /// UNDECIDED, ours. Damage tells when a man starts to get up; for so long after that he still can't answer. Its own estimate for the whole of
        /// it is 1.2 s, and half of that is safe to count on.
        /// </summary>
        public const float RisesSeconds = 0.6f;
        /// <summary>
        /// Axes, maces and hammers, and every weapon from the second figure on, bite in full only from here on, middle to middle: nearer they hit
        /// with the shaft (seen on 2026-12-26: shaft up to 1.31 m, blade from 1.35 m; Damage 0.20.0 gives all of the force back at 1.4 m).
        /// </summary>
        public const float HeadBitesFromM = 1.4f, LongFromM = 1.2f;
        /// <summary>UNDECIDED, ours. How good an opening that last part is: a blow does more harm then, but may meet a block.</summary>
        public const float OpenShaken = 0.5f;
        /// <summary>
        /// The chance that a soldier's block works, at skill 0, 100, 200 and 300: against one attacker, two or more, when he is exhausted, and
        /// against a stab. Only the tests use them.
        /// </summary>
        public static readonly float[] BlocksOne = { 0.38f, 0.52f, 0.66f, 0.83f }, BlocksTwo = { 0.16f, 0.29f, 0.45f, 0.56f }, BlocksSpent = { 0.06f, 0.16f, 0.33f, 0.42f }, BlocksStab = { 0.16f, 0.25f, 0.43f, 0.75f };
        /// <summary>Who swings at a man counts as an attacker when he reaches him with this to spare; who has a hint to attack or threaten him, within the second figure.</summary>
        public const float CountsBeyondM = 0.3f, CountsWithinM = 3f;

        /// <summary>UNDECIDED, ours. Up close blocks fail for both, so the shorter weapon wants in: the share of the usual caution against a longer one.</summary>
        public const float CautionShortTimed = 0.4f;
        /// <summary>UNDECIDED, ours. The share of his reach at which he strikes, instead of <see cref="HitsWellAt"/>: it is where Combat's step ends, outside close quarters.</summary>
        public const float HitsWellTimed = 0.9f;
        /// <summary>
        /// UNDECIDED, ours. Men who are several on one keep within this angle of where he looks, in degrees to each side, and go round to it with this
        /// much of a sideways step.
        /// </summary>
        public const float FrontDegrees = 75f, CirclesInput = 0.9f;

        // ---- Careful soldiers in the game: many against one ----

        /// <summary>Two go at one enemy at a time. When he has fewer friends near than it takes to give each of them two, the others make a ring.</summary>
        public const int AtMostGoing = 2;
        /// <summary>The ring is this far, in metres, outside both men's reach: room to get away when he comes at them.</summary>
        public const float RingM = 0.7f;
        /// <summary>Seconds between two who set off, so patience never runs out for everyone at once: without an opening, and with one. Someone always stands behind a lone man.</summary>
        public const float TurnsApart = 2.5f, TurnsApartOpen = 1.2f;
        /// <summary>By so much sooner, at most, one man's patience ends than another's. The share is fixed for a man and his enemy.</summary>
        public const float PatienceVaries = 0.5f;
        /// <summary>Seconds a man in the ring gives ground before he stands, once he is in reach.</summary>
        public const float RingBackAtMost = 4f;
        /// <summary>A man who came less than so many metres nearer in so many seconds is stuck behind the others and gives his turn away.</summary>
        public const float StuckAfter = 1.4f, StuckM = 0.3f;
        /// <summary>Nearer than this to a friend's back he makes room for him, when he has the second figure behind himself.</summary>
        public const float GivesWayM = 1f, RoomBehindM = 0.8f;
        /// <summary>His formation may walk this far past him before he leaves the ring around a man who is quite alone.</summary>
        public const float OffPlaceRing = 6f;
        /// <summary>Seconds he gets away after his own blow; and the share of his patience that is gone then, when it isn't about turns.</summary>
        public const float GetsOutSeconds = 1.5f, PatienceAfterBlow = 0.5f;

        // ---- Careful soldiers in the game: wounds. UNDECIDED, all four ----

        /// <summary>A heavy blow is this share of his full health, lost with less than so many seconds between the hits.</summary>
        public const float HeavyBlow = 0.25f, HeavyWithin = 3f;
        /// <summary>Seconds he keeps off after it, and how many of them he walks back at most.</summary>
        public const float BacksOffSeconds = 5f, BacksOffWalks = 2.5f;
        /// <summary>On a side of <see cref="IndividualsBelow"/> men a man steps back as he likes; from this many on he only stops pressing. Between them, bit by bit.</summary>
        public const int UnitsLeadFrom = 160;

        // ---- Committing to an attack ----

        /// <summary>The chance that a free man steps out of a stab: without any skill, and what mastery adds.</summary>
        public const float DodgeBase = 0.15f, DodgeFromSkill = 0.5f;
        /// <summary>What is left of it when he is busy with someone else, or winded.</summary>
        public const float DodgeBusy = 0.4f, DodgeWinded = 0.5f;
        /// <summary>How much of that chance a man without any skill sees. So raw men overcommit.</summary>
        public const float SeesDodge = 0.4f;
        /// <summary>A swing covers the sides, so stepping out of it is this much harder; but it is easier to block than a stab, so it is worth less.</summary>
        public const float SwingDodged = 0.4f, SwingWorth = 0.6f;
        /// <summary>What a miss costs: a second frozen counts 1. Further enemies add to it, friends who cover him take off.</summary>
        public const float MissPerFoe = 0.15f, MissPerFriend = 0.1f, MissLeast = 0.1f;
        /// <summary>He attacks when it is worth this much. Worn-out patience, or a charge, goes down to minus the second figure, below the worst attack there is.</summary>
        public const float AttackWorth = 0.2f, WorstWorth = 1f;

        // ---- Punishing an enemy who overcommitted ----

        /// <summary>Seconds before a man without any skill, and a master, acts on a miss.</summary>
        public const float ReactRaw = 0.5f, ReactMaster = 0.15f;
        /// <summary>With another enemy near, he goes no further than this for it, in metres.</summary>
        public const float ChasesM = 0.5f;

        // ---- Taking hold of an enemy: what speaks for it, from 0 to 1 ----

        public const float HoldWeapon = 0.3f, HoldOwnRisk = 0.2f, HoldShorter = 0.15f, HoldThrow = 0.7f, HoldArmour = 0.25f, HoldPerFriend = 0.1f, HoldLocked = 0.2f;
        public const int HoldFriendsCount = 2;
        /// <summary>What an enemy's mastery takes off, as he may counter. Nothing while he is locked in an attack.</summary>
        public const float HoldCounter = 0.25f;
        /// <summary>He takes hold from here on.</summary>
        public const float HoldFrom = 0.5f;
        /// <summary>A man more hurt than this doesn't try.</summary>
        public const float HoldFitness = 0.4f;
        /// <summary>In a hold he tries the throw from this chance on.</summary>
        public const float ThrowsFrom = 0.6f;

        // ---- Weapons in a hold ----

        /// <summary>What a weapon does up close: all of it up to the first length, the given share at the second, nothing from the third on; and bare hands. After Damage's Reach.cs.</summary>
        public const float UpCloseFullM = 0.6f, UpCloseSwordM = 1f, UpCloseNoneM = 1.6f, UpCloseSword = 0.2f, UpCloseFist = 0.15f;
        /// <summary>The chance to lose a caught weapon, and the length from which it is that high. Copied from Combat's Tuning.cs (DisarmMost, DisarmFullLength).</summary>
        public const float DisarmMost = 0.6f, DisarmFullM = 2f;
        /// <summary>How often a blow in a hold is expected to be caught: without skill, and what mastery adds.</summary>
        public const float HoldParryBase = 0.2f, HoldParrySkill = 0.5f;
        /// <summary>UNDECIDED, Combat's rule. Parries in a row before a weapon can be lost; the last of them breaks the hold. Copied from its HoldParriesToBreak and Choices.Disarm.</summary>
        public const int ParriesToDisarm = 2;
        /// <summary>An enemy whose last blow in a hold is no longer ago than this, in seconds, is still striking.</summary>
        public const float StrikesAgainWithin = 2f;
        /// <summary>He strikes when it is worth this much, and tries to catch a long weapon from this skill on.</summary>
        public const float HoldStrikesFrom = 0.05f, HoldCatchesFrom = 0.4f;
        /// <summary>A man without a weapon picks one up this near, when no enemy can be there first.</summary>
        public const float PicksUpWithinM = 3f, PicksUpClearM = 2f;

        // ---- Two men locked together: how many friends join in ----

        public const int PairStrikers = 2, PairCovers = 2;
    }
}
