namespace OverhaulCombat
{
    /// <summary>When a man in a hold can lose his weapon.</summary>
    public enum DisarmBy
    {
        Never,
        /// <summary>The parry that breaks the hold.</summary>
        BreakingParry,
        /// <summary>Every parried blow in a hold.</summary>
        AnyParry
    }

    /// <summary>What the size of a bowman's shake follows.</summary>
    public enum ShakeFrom
    {
        /// <summary>Combat's skill table alone, whatever Gear says.</summary>
        Skill,
        /// <summary>The skill table, times how heavy the bow is for him.</summary>
        SkillAndBow,
        /// <summary>Gear's figure alone. Skill then hardly matters, and a master with a war bow shakes more than a beginner with a toy.</summary>
        Bow
    }

    /// <summary>Whose block it is.</summary>
    public enum BlockBy { Ours, Game }

    public enum ShieldCover
    {
        /// <summary>Only the side it is held to, like a weapon. Stabs from the front too.</summary>
        OwnSide,
        /// <summary>Its side, and blows from straight ahead on any side, though those strain it twice as much.</summary>
        Ahead,
        /// <summary>The whole front, as in the normal game.</summary>
        Front
    }

    /// <summary>What a weapon without a shield can do against a blow.</summary>
    public enum WeaponGuard
    {
        /// <summary>A short block for each press, that has to meet the blow in time. For soldiers too.</summary>
        Timed,
        /// <summary>The older way: held up as long as he likes, and worn down by blows.</summary>
        Held
    }

    /// <summary>Who turns the guard of a player who is locked on.</summary>
    public enum GuardTurns
    {
        /// <summary>It turns by itself towards the locked enemy's swings; a side the player chooses wins.</summary>
        ByItselfOrPlayer,
        /// <summary>Only the player's mouse.</summary>
        Player,
        /// <summary>Only by itself. Stabs still need the player's sweep.</summary>
        ByItself
    }

    /// <summary>What a soldier's wounds take from him in a hold. The player's take strength; his breath is kept all the time.</summary>
    public enum SoldierWounds { Breath, Strength, Both }

    /// <summary>
    /// Design questions that only the user can settle, each set to the answer we suggest. UNDECIDED: see "Options" in DESIGN.md.
    /// Numbers that go with them are in Tuning. The game uses Guard and DotAngle, StaminaReturns and Parries among them.
    /// </summary>
    public static class Choices
    {
        /// <summary>UNDECIDED. What makes a man lose his weapon in a hold.</summary>
        public static DisarmBy Disarm = DisarmBy.BreakingParry;

        /// <summary>UNDECIDED. With Both they would count twice, and more than the player's.</summary>
        public static SoldierWounds Wounds = SoldierWounds.Breath;

        /// <summary>
        /// Decided by the user: whoever is exhausted can still do everything, only worse. True brings back the older rule, in which a
        /// hold ends when one of the two runs out of breath, and nobody without breath can seize anyone.
        /// </summary>
        public static bool HoldEndsWhenEmpty = false;

        /// <summary>UNDECIDED. A little of the stamina for a battle comes back when he is out of the fighting for a while.</summary>
        public static bool StaminaReturns = true;

        /// <summary>UNDECIDED. Whether soldiers' parries are timed by our rule, or by the engine as before.</summary>
        public static SoldierParry Parries = SoldierParry.Timed;

        /// <summary>
        /// Decided by the user, 2026-12-26: on foot, melee and ranged combat require entering the ready stance (Q) at reduced speed,
        /// with breath, stamina, sprint and ranged aim active from the start. False brings back free movement.
        /// </summary>
        public static bool Stance = true;

        /// <summary>The user, 2026-12-26: "have block or attack engage lock on if you're on foot". On: either button takes the stance and locks on.</summary>
        public static bool ButtonsReady = true;

        /// <summary>UNDECIDED. Seconds until he can strike or guard when a button had to get him ready. With Q beforehand it costs nothing.</summary>
        public static float ReadyTakes = 0.3f;

        /// <summary>
        /// Decided by the user, 2026-12-26: our own block instead of the game's, for everyone on foot. Game brings back
        /// the older way in one step, in which the guard may turn by itself.
        /// </summary>
        public static BlockBy Block = BlockBy.Ours;

        /// <summary>Decided by the user, 2026-12-26: only his hand turns the guard. The others count only with BlockBy.Game.</summary>
        public static GuardTurns Guard = GuardTurns.Player;

        /// <summary>
        /// The user, 2026-12-26, about "No standing guard with a weapon. A block becomes a short, timed move that costs stamina": "Those close quarters rules
        /// sound good." The numbers below are UNDECIDED.
        /// </summary>
        public static WeaponGuard WeaponBlock = WeaponGuard.Timed;

        /// <summary>UNDECIDED. A block with an ordinary sword: seconds until it is there, for how long it counts, and until he can block again. Heavier weapons take longer.</summary>
        public static float BlockRises = 0.10f, BlockCounts = 0.35f, BlockRecovers = 0.35f;

        /// <summary>UNDECIDED. The first part of it, which turns the blow aside and leaves the attacker open; and what skill 300 adds. A stab needs this part, and only so much of it.</summary>
        public static float BlockParries = 0.10f, BlockParriesSkill = 0.06f, BlockStabs = 1f;

        /// <summary>UNDECIDED. Breath for a block, the part he gets back when it stops a blow that was easy to stop, and how much dearer it is on a worn guard.</summary>
        public static float BlockCosts = 6f, BlockReturns = 0.5f, BlockDearer = 1f;

        /// <summary>
        /// UNDECIDED, from 0.16.5. Seconds from the contact in which a man whose blow met a block in time can't begin another; he may block and isn't open. A blow that was as hard to
        /// stop as can be, or only just stopped, holds him up for HardRests of it. After a parry it is ParriedOpens, and there he is open. 0: off.
        /// </summary>
        public static float StoppedRests = 0.8f, HardRests = 0.5f;

        /// <summary>UNDECIDED, from 0.16.5. How often a master strikes back at once when his block has given him the initiative; a beginner 0.4 of that.</summary>
        public static float SoldiersAnswer = 0.8f;

        /// <summary>
        /// UNDECIDED, from 0.16.5. How far the mouse must go within about 0.12 s before a swing or a block changes its side, in the game's units; to the side he already has, 25 are enough.
        /// Until 0.16.4 it was 25 for every side. In the logs hands at rest and small corrections make 2 to 20 in one tick, and a real flick 45 to 195.
        /// </summary>
        public static float SideTurns = 60f;

        /// <summary>UNDECIDED, from 0.16.5. So many times further one way than the other, or the movement lies between two sides and the last one stays. 1: no border.</summary>
        public static float SideBorder = 1.4f;

        /// <summary>
        /// UNDECIDED, from 0.16.5. The player's block still stops a blow that comes so many seconds before it is up or after it is over: no parry, and no breath back.
        /// In a real duel three of his six failed blocks had been over for 0.04 to 0.08 s. Soldiers keep their own timing.
        /// </summary>
        public static float BlockRoom = 0.05f;

        /// <summary>UNDECIDED. What each block wears his guard by itself, and the part of its time that is gone when the guard is quite worn.</summary>
        public static float BlockWears = 0.25f, BlockTires = 0.7f;

        /// <summary>UNDECIDED. The part of a blow's usual wear that a short block takes when it stops one; and the part of the wait for the next block that is left after that.</summary>
        public static float BlockedWears = 0.5f, BlockFrees = 0.5f;

        /// <summary>UNDECIDED. Seconds a man stands open when he blocked too early, too late or on the wrong side and a blow landed. A block that nobody struck at costs only its breath.</summary>
        public static float MissedBlockOpens = 1f;

        /// <summary>UNDECIDED, asked for by Damage. After such a block others are told for this many seconds that he is open, so the next blow does more to him. He can block it again after the seconds above.</summary>
        public static float MissedBlockTells = 1.75f;

        /// <summary>UNDECIDED. Seconds a soldier is off when he times a block (a standard deviation), and what skill 300 takes away.</summary>
        public static float BlockOff = 0.16f, BlockOffSkill = 0.11f;

        /// <summary>UNDECIDED. Close quarters, middle to middle: full effect up to the first, none from the second on. Bodies stop each other at 1.11 m.</summary>
        public static float CloseFull = 1.2f, CloseEnds = 1.4f;

        /// <summary>UNDECIDED. A step with a blow ends at this part of the weapon's reach: outside close quarters for all but daggers, and still sure to touch.</summary>
        public static float StepEndsAt = 0.9f;

        /// <summary>UNDECIDED, from 0.16.3. The same for axes, maces and hammers: a little further out, so that the head lands and not the handle. In a real duel an axe of 0.81 m hit with its handle up to 1.31 m and with its blade from 1.35 m on.</summary>
        public static float StepEndsAtHead = 0.95f;

        /// <summary>
        /// UNDECIDED, from 0.16.5. Metres, middle to middle: during a swing with an axe, a mace or a hammer neither the step nor his own feet carry a man closer than this, unless the
        /// weapon is too short to reach from there. It never pushes him back. Of 67 axe swings in four battles the handle hit in 24 of 35 under 1.2 m, 7 of 17 up to 1.4 m and 0 of 15 beyond. 0: off.
        /// </summary>
        public static float HeadKeepsOff = 1.4f;

        /// <summary>Decided by the owner, 2026-12-26: no holding an attack. See Rules/OneSwing.cs for its numbers. Off: the game's way, drawn as long as the button is down.</summary>
        public static bool SwingsGo = true;

        /// <summary>UNDECIDED. Up close: the part of a block's time that is left to a long weapon, how much longer the longest one is drawn back, and how much quicker short weapons and stabs are.</summary>
        public static float CloseBlocks = 0.35f, CloseDraws = 0.6f, CloseQuickens = 0.45f;

        /// <summary>UNDECIDED. The part of his breath that comes back while he holds a shield up.</summary>
        public static float ShieldRecovers = 0.5f;

        /// <summary>UNDECIDED. What a shield stops besides the side it is held to.</summary>
        public static ShieldCover Shield = ShieldCover.Ahead;

        /// <summary>UNDECIDED. A right click that is let go at once and met nothing leaves him open. Holding it is a guard and costs nothing.</summary>
        public static bool TapMissOpens = true;

        /// <summary>UNDECIDED. How far the dot may be beside a man for Q to lock on to him, in radians: about 6 degrees, 1 m at 10 m.</summary>
        public static float DotAngle = 0.10f;

        /// <summary>UNDECIDED. A held guard never stops a grab; a parry timed to the closing hands does.</summary>
        public static bool ParryStopsGrab = true;

        /// <summary>UNDECIDED. Soldiers grab by a cautious rule of ours, as long as Battle AI doesn't decide it for them.</summary>
        public static bool SoldiersGrab = true;

        /// <summary>UNDECIDED. Only one soldier at a time reaches for a man, and after a failed try or a hold no soldier grabs him for this many seconds.</summary>
        public static float GrabRest = 6f;

        /// <summary>UNDECIDED. Seconds until a soldier whose own try failed tries again.</summary>
        public static float GrabRestOwn = 12f;

        /// <summary>UNDECIDED. A soldier whose blows armour stopped so many times in a row reaches for the man, although he isn't open; with a hammer, a heavy axe or anything in two hands it takes more. 0: never. Only with Damage, which says what armour stopped.</summary>
        public static int StopsToGrab = 1, StopsToGrabHeavy = 4;

        /// <summary>UNDECIDED. He then lunges, waits only so many seconds after a failed try, and tries a throw from these odds on. Two equal men with their breath stand at 0.29.</summary>
        public static bool StoppedLunges = true;
        public static float StoppedRest = 6f, StoppedThrows = 0.2f;

        /// <summary>UNDECIDED, from 0.16.5. A soldier throws only when he keeps the breath for one blow after it, or a friend is near enough to strike the man who falls.</summary>
        public static bool KeepsABlow = true;

        /// <summary>UNDECIDED. Breath for getting up early from the ground.</summary>
        public static float RiseCost = 15f;

        /// <summary>UNDECIDED. Soldiers get up early too, by skill and breath.</summary>
        public static bool SoldiersRise = true;

        /// <summary>UNDECIDED. The longest lunge with a grab, in metres. 0: he only reaches out.</summary>
        public static float GrabLunge = 1f;

        /// <summary>UNDECIDED. Soldiers lunge too. Battle AI brings them close before they grab, so they needn't.</summary>
        public static bool SoldiersLunge = false;

        /// <summary>UNDECIDED. Near the man he is locked on to the player moves with care: so many metres, and these shares of his full pace.</summary>
        public static float GuardedWithin = 5f, GuardedForward = 0.60f, GuardedSideways = 0.50f, GuardedBack = 0.45f;

        /// <summary>UNDECIDED. The part of his breath that comes back while a man runs; at a combat walk or standing all of it.</summary>
        public static float RunRecovers = 0.5f;

        /// <summary>UNDECIDED. The longest step a man takes with his blow towards an enemy just out of reach, in metres. 0: none.</summary>
        public static float StepIn = 1f;

        /// <summary>UNDECIDED. The player takes that step too, at the same cost.</summary>
        public static bool PlayerStepsIn = true;

        /// <summary>Off until we know that soldiers don't start a blow from that far by themselves: Battle AI may then ask us for one.</summary>
        public static bool SoldiersStepAttack = false;

        /// <summary>UNDECIDED. How fast blows wear down a held guard (0: never), and the part of it for a shield.</summary>
        public static float GuardWears = 1f, ShieldWears = 0.6f;

        /// <summary>UNDECIDED. The part that counts of a blow from another man than the one who struck last.</summary>
        public static float WearFromAnother = 0.35f;

        /// <summary>UNDECIDED. Seconds without a blow before a worn guard recovers. In a real battle a soldier's blows came 1.1 to 1.9 s apart.</summary>
        public static float WearRests = 3.5f;

        /// <summary>UNDECIDED. How hard the blow lands that breaks a worn guard: Damage lets 1 - 1/strain of its force through, so 2 means half.</summary>
        public static float BreaksWithStrain = 2f;

        /// <summary>
        /// UNDECIDED. Seconds a man stands open after a big mistake: his guard was broken, his blow was parried, or his parry met nothing. Seeing it, drawing
        /// back and striking takes about a second, so less than that is no use to anybody. An ordinary miss leaves him open for less (Tuning.RecoverMiss).
        /// A parried blow stays below that second: at 1.0 a patient man of skill 300 won three of four simulated duels against one who strikes in bursts, at 0.9 one of four.
        /// </summary>
        public static float BrokenOpens = 1.1f, ParriedOpens = 0.9f, MissedParryOpens = 1.1f;

        /// <summary>UNDECIDED. A blow's cost when it hits nothing, a guard, or a parry, in times its usual cost; and the part a hit gives back.</summary>
        public static float MissCosts = 1.5f, BlockedCosts = 1f, ParriedCosts = 2f, HitReturns = 0.2f;

        /// <summary>UNDECIDED. So many blows in a row are a burst: this many without skill, and at 300 BurstSkill more. Each one more without a pause costs this much more and is drawn back this much longer.</summary>
        public static int BurstBlows = 2, BurstSkill = 3;
        public static float HasteCosts = 0.2f, HasteWindsUp = 0.15f;

        /// <summary>UNDECIDED. Seconds from one blow to the next that count as a pause. In a real duel a soldier's blows came about 1.5 s apart.</summary>
        public static float Pause = 2.2f;

        /// <summary>UNDECIDED. A press on the attack button while he is still in his last blow counts only just before the end of it.</summary>
        public static bool FreshPress = true;

        /// <summary>
        /// Decided by the user, 2026-12-26: swings get slower and weaker as his breath goes. UNDECIDED: from how much breath on, and the part of their speed
        /// at none. From 0.16.5 this is only the strength, for the harm (its square) and for a guard; how slow he really swings is SwingTired.
        /// </summary>
        public static float SwingSlowsFrom = 100f, SwingAtZero = 0.75f;

        /// <summary>
        /// The owner, 2026-12-27: "Swings shouldn't be slow lumbering move throughs." UNDECIDED: the swing itself, from letting go to its end, so many times as fast as the game's, for a
        /// sword or anything lighter and for the heaviest. It never makes a blow harder. SwingSkill: a master so much more, a beginner so much less. 1, 1 and 0: as until 0.16.4.
        /// </summary>
        public static float SwingFaster = 1.30f, SwingFasterHeavy = 1.20f, SwingSkill = 0.04f;

        /// <summary>UNDECIDED, from 0.16.5. The part of his speed that is left without breath; and how much longer he then takes to start a swing and to get over it.</summary>
        public static float SwingTired = 0.88f, TiredStarts = 0.35f;

        /// <summary>
        /// Decided by the user, 2026-12-26: effort takes from the battle's stamina only when it leaves him without breath. UNDECIDED: this much for each
        /// point of breath that was missing.
        /// </summary>
        public static float DebtCosts = 1f;

        /// <summary>UNDECIDED. The quick step puts the body forward bit by bit instead of pushing it. Pushing is the safer of the two.</summary>
        public static bool StepPlaced = false;

        /// <summary>UNDECIDED. Seconds more until a man recovers whose edge or point armour has stopped.</summary>
        public static float BounceRecovers = 0.35f;

        /// <summary>UNDECIDED. Seconds others count a man as shaken by a blow that his armour stopped; a blow that wounds: Tuning.StruckTime.</summary>
        public static float StoppedShakes = 0.15f;

        /// <summary>UNDECIDED. Only when Damage doesn't tell: a cut or stab that takes no more health than this, before the game's difficulty setting, was stopped.</summary>
        public static float BounceHealth = 2f;

        /// <summary>UNDECIDED. Soldiers may hit the player while somebody holds him.</summary>
        public static bool StrikeHeldPlayer = true;

        /// <summary>UNDECIDED. Breath and the steady moment come from Gear in every case, once it says something.</summary>
        public static ShakeFrom Shake = ShakeFrom.SkillAndBow;

        /// <summary>UNDECIDED. Letting go before the full draw sends a weak arrow; otherwise it just comes off the string.</summary>
        public static bool LooseEarly = false;
    }
}
