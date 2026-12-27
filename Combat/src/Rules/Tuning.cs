namespace OverhaulCombat
{
    /// <summary>Every tuning number of the module. Metres, kilograms, seconds, radians.</summary>
    public static class Tuning
    {
        // ---- Lock-on ----
        public const float LockRange = 35f;
        /// <summary>Further than the lock range, so a target on the edge doesn't flicker.</summary>
        public const float LockBreakRange = 42f;
        /// <summary>Half the angle in front of the player in which a new target is looked for.</summary>
        public const float LockHalfAngle = 1.05f;
        /// <summary>How long a target may be hidden behind something before the lock breaks.</summary>
        public const float LockHiddenGrace = 1.5f;
        /// <summary>Half as wide as a man counts for the dot.</summary>
        public const float DotBodyHalfWidth = 0.3f;
        /// <summary>Seconds between two looks at what is under the dot.</summary>
        public const float DotEvery = 0.1f;
        /// <summary>Looking 1 radian away from a target counts as much as this many metres of distance.</summary>
        public const float MetresPerRadian = 9f;
        /// <summary>Bonus, in metres, for an enemy who is attacking the player.</summary>
        public const float ThreatBonus = 2f;
        /// <summary>Shorter is a tap, longer is a hold.</summary>
        public const float HoldTime = 0.25f;

        // ---- Attacks ----
        /// <summary>The shortest time the stab is held ready before it is let go.</summary>
        public const float StabHold = 0.10f;
        /// <summary>Give up when the engine never readies the stab.</summary>
        public const float StabTimeout = 0.60f;
        /// <summary>A stab asked for during another attack waits this long for it to end.</summary>
        public const float StabBuffer = 0.45f;

        /// <summary>A bash needs the guard up first; give up when it doesn't come up.</summary>
        public const float BashTimeout = 0.40f;
        /// <summary>The guard stays up this long after the bash was asked for, so that the engine still sees a guard.</summary>
        public const float BashHold = 0.15f;

        // ---- Parry ----
        public const float ParryWindow = 0.20f;
        /// <summary>Added at skill 300.</summary>
        public const float ParryWindowSkill = 0.10f;
        /// <summary>A press this soon after the last one never parries, so tapping quickly doesn't work.</summary>
        public const float ParryCooldown = 0.50f;

        // ---- Moving the guard: seconds from one side to another ----
        public const float GuardMoveBase = 0.10f;
        /// <summary>For a one-handed weapon with an inertia of 1 kg m2 around the hand.</summary>
        public const float GuardMoveInertia = 0.30f;
        /// <summary>Two hands turn it this much harder.</summary>
        public const float GuardMoveTwoHanded = 2.5f;
        /// <summary>Added for weight near the tip, which is hard to stop again.</summary>
        public const float GuardMoveTopHeavy = 0.6f;
        /// <summary>One weapon in each hand has less far to go.</summary>
        public const float GuardMovePaired = 0.8f;
        /// <summary>A shield covers everything in front, and pays for it by coming up slowly.</summary>
        public const float GuardMoveShield = 0.30f, GuardMoveShieldPerKg = 0.03f;
        /// <summary>All of it takes this much longer at skill 0, and this much less at 300.</summary>
        public const float GuardMoveUnskilled = 1.1f, GuardMoveSkill = 0.3f;
        /// <summary>Lifting the guard from below, after an attack for example, as a part of moving it across.</summary>
        public const float GuardRaise = 0.6f;
        /// <summary>The time that leaves the game's own guard animation as it is, and the limits to changing it.</summary>
        public const float GuardPaceReference = 0.26f, GuardPaceLeast = 0.6f, GuardPaceMost = 1.4f;

        // ---- The engine and the guard's side ----
        /// <summary>The engine takes a new side only when the guard is raised, so we let go of it this long. Doubled when that wasn't enough.</summary>
        public const float GuardGap = 0.03f, GuardGapMost = 0.12f;
        /// <summary>A guard raised this long ago and still on another side has not turned.</summary>
        public const float GuardSettles = 0.15f;
        /// <summary>A mouse movement that came while the guard was still on its way counts this long.</summary>
        public const float FlickKeeps = 0.20f;
        /// <summary>The side the player chose stays this long after he let go of right mouse; then the guard turns by itself again.</summary>
        public const float GuardChoiceHolds = 1f;

        // ---- Stabs: turned aside only by a guard that passes at the right moment ----
        /// <summary>Around the middle of the sweep.</summary>
        public const float SweepWindow = 0.14f;
        /// <summary>Added at skill 300.</summary>
        public const float SweepWindowSkill = 0.06f;
        /// <summary>From the start of one sweep to the next that counts.</summary>
        public const float SweepAgain = 0.50f;
        public const float SweepCost = 4f;
        /// <summary>How often a soldier turns a stab he has his guard up for, with an ordinary sword; the second is added at skill 300.</summary>
        public const float StabChance = 0.05f, StabChanceSkill = 0.55f, StabChanceMost = 0.65f;
        /// <summary>A sideways mouse movement this long, in the game's units, within about this time. The units are a guess.</summary>
        public const float FlickDistance = 25f, FlickTime = 0.12f;

        // ---- Commitment: wind-up, release, recovery ----
        public const float WindUpBase = 0.10f, WindUpTurn = 0.35f, WindUpStabPerKg = 0.10f;
        /// <summary>All of it takes this much longer at skill 0, and this much less at 300.</summary>
        public const float WindUpUnskilled = 1.35f, WindUpSkill = 0.70f;
        /// <summary>The recovery at skill 0, and what 300 takes off it. At 150 both are as they were until 0.16.4.</summary>
        public const float RecoverUnskilled = 1.25f, RecoverSkill = 0.50f;
        /// <summary>What turns as easily as a sword gets the whole SwingFaster, what turns as hard as this only SwingFasterHeavy. See GuardSpeed.Turning.</summary>
        public const float SwingLight = 0.6f, SwingHeavy = 1.0f;
        /// <summary>After a hit. RecoverMiss: this many times longer when nobody was hit.</summary>
        public const float RecoverSwing = 0.05f, RecoverTurn = 0.25f, RecoverStab = 0.10f, RecoverStabPerMetre = 0.10f, RecoverMiss = 2.8f;
        /// <summary>Nobody stays frozen longer than this in one swing, whatever the engine shows.</summary>
        public const float ReleaseMost = 1.5f;
        /// <summary>The look may drift this far, in radians, before we put it back.</summary>
        public const float FacingSlack = 0.01f;
        /// <summary>An attack asked for while he is busy waits this long.</summary>
        public const float AttackBuffer = 0.45f;

        // ---- Blocking: load of the attack against strength of the guard ----
        /// <summary>Part of the weight that counts when it is all in the hand; the rest comes with balance.</summary>
        public const float LoadWeightInHand = 0.2f;
        public const float LoadTwoHanded = 1.3f;
        /// <summary>Only a shield has to stop a stab by strength, and there is little to stop.</summary>
        public const float LoadThrust = 0.5f;
        public const float GuardGrip = 17.6f;
        public const float GuardTwoHanded = 1.7f;
        public const float GuardPaired = 1.25f;
        public const float GuardBase = 0.7f;
        public const float GuardPerKg = 0.4f;
        /// <summary>A weapon at least this long gives its full guard.</summary>
        public const float GuardFullLength = 0.7f;
        public const float GuardShield = 70f;
        /// <summary>Above 1 the guard holds but is strained; above this it is beaten.</summary>
        public const float GuardLimit = 1.25f;
        /// <summary>The highest strain told to other modules; no guard at all counts as this.</summary>
        public const float MostStrain = 5f;
        /// <summary>How long the answer to a stopped attack is kept: the hit it belongs to follows at once, a new swing takes longer.</summary>
        public const float RememberStopped = 0.10f;
        /// <summary>The same for an attack that broke the guard and goes on to the body. It is also forgotten when the swing ends.</summary>
        public const float RememberBroken = 0.60f;

        // ---- Impact speed from the stats, in the game's own units (CombatStatCalculator) ----
        /// <summary>Swing speed stat for one radian per second (the game's CombatStatCalculator.SwingSpeedConst).</summary>
        public const float SwingStatPerRadian = 4.545455f;
        /// <summary>Thrust speed stat for one metre per second (CombatStatCalculator.ThrustSpeedConst).</summary>
        public const float ThrustStatPerMetre = 11.76471f;
        /// <summary>A swing turns around the shoulder, this far behind the grip (CombatStatCalculator.ArmLength).</summary>
        public const float SwingArm = 0.5f;
        /// <summary>The engine measures where a hit lands from this far behind the grip.</summary>
        public const float SwingContactOffset = 0.2f;

        // ---- Sprint and breath ----
        public const float SprintSpeed = 1.3f;
        /// <summary>He has to be on the move already, m/s; leaning on a wall is no sprint.</summary>
        public const float SprintFrom = 1.5f;
        public const float SprintCost = 8f;
        /// <summary>A hit ends a sprint, and this long he can't start another.</summary>
        public const float SprintAfterHit = 1.5f;
        public const float BreathFull = 100f;
        public const float BreathPerSecond = 12f;
        /// <summary>Seconds without spending before breath comes back.</summary>
        public const float BreathDelay = 1f;
        /// <summary>Out of breath until this much is back.</summary>
        public const float BreathRecovered = 25f;
        /// <summary>For a strain of 1.</summary>
        public const float BlockCost = 8f;
        public const float OverpoweredCost = 20f;
        public const float MissedParryCost = 8f;
        public const float ParryGain = 10f;
        /// <summary>The strength of a blow is known for so many seconds after it was let go.</summary>
        public const float ForceLasts = 3f;

        /// <summary>Seconds that the stamina bar flashes when effort without breath took some of it.</summary>
        public const float DigShows = 1.2f;

        /// <summary>Breath for a blow: this, and more for a heavy weapon; a stab costs a part of it.</summary>
        public const float SwingBase = 8f, SwingPerKg = 8f, StabCosts = 0.8f;
        public const float BashCost = 8f;
        /// <summary>A hit so soon after another end of the same man's blow against the same enemy is that same blow.</summary>
        public const float SameBlow = 0.4f;

        // ---- A guard worn down by blows ----
        public const float WearBase = 0.17f, WearPerStrain = 0.22f;
        /// <summary>A second, once it recovers.</summary>
        public const float WearRecovers = 0.4f;
        /// <summary>What a parry leaves of it.</summary>
        public const float WearAfterParry = 0.25f;

        // ---- Close quarters and timed blocks ----
        /// <summary>Metres of weapon: handy up close, awkward there, and as awkward as it gets.</summary>
        public const float CloseHandy = 0.5f, CloseAwkward = 0.9f, CloseLong = 1.8f;
        /// <summary>For each enemy more than one a soldier judges the time worse by this part.</summary>
        public const float BlockOffFoes = 0.35f;
        /// <summary>From letting go of a blow until it lands, as measured in duels; what a soldier reckons with.</summary>
        public const float BlowArrives = 0.345f;

        /// <summary>An attacker is one who could reach with this much to spare, or one who means it and is this near.</summary>
        public const float FoeSpare = 0.3f, FoeNear = 3f;
        /// <summary>After the press, a movement of the mouse still turns a block for so long, once. It then comes up anew.</summary>
        public const float BlockTurns = 0.18f;
        /// <summary>A soldier begins no blow of his own when he is about to block within so many seconds.</summary>
        public const float BlockSoon = 0.35f;

        public const float PushCost = 12f;
        /// <summary>Out of breath: strength of the guard, and speed of swings and guards.</summary>
        public const float WindedGuard = 0.6f, WindedSwing = 0.85f, WindedGuardSpeed = 0.8f;

        // ---- Exhaustion and the stamina for a battle (DESIGN.md section 6). All UNDECIDED. ----
        /// <summary>Below this much breath he is exhausted, the more the less is left.</summary>
        public const float ExhaustedFrom = 35f;
        /// <summary>Breath that comes back in a second, instead of BreathPerSecond: nothing in a burst, but quickly in a rest.</summary>
        public const float LastingPerSecond = 20f;
        /// <summary>The first moment of a rest gives less of that, a long one more: so much at once, more with each second, and at most.</summary>
        public const float CalmFirst = 0.8f, CalmGrows = 0.2f, CalmMost = 1.4f;
        /// <summary>Steps beyond a burst that still make a blow dearer.</summary>
        public const int HasteMost = 4;
        /// <summary>A press this short before he can move again already counts.</summary>
        public const float PressEarly = 0.15f;
        /// <summary>Seconds without spending before it does. Longer than the pause between two blows of a burst.</summary>
        public const float LastingDelay = 1.8f;
        /// <summary>Stamina never falls lower. Above ExhaustedFrom, so whoever gets a rest is clear again, if not for long.</summary>
        public const float CapLeast = 40f;
        /// <summary>Stamina comes back after this many seconds without effort or contact, this much a second, and at most this part of what was lost.</summary>
        public const float CapCalm = 10f, CapPerSecond = 0.1f, CapReturns = 0.5f;
        /// <summary>Completely exhausted: what is left of a sprint's gain, a push, a step, and the time to parry; and how much longer recovery takes.</summary>
        public const float TiredSprint = 0.3f, TiredPush = 0.7f, TiredStep = 0.7f, TiredTiming = 0.7f, TiredRecovery = 1.3f;

        // ---- Soldiers under the player's rules (DESIGN.md section 7). All UNDECIDED. ----
        /// <summary>Seconds from seeing an attack to parrying it; the second is taken off at skill 300.</summary>
        public const float SoldierReaction = 0.40f, SoldierReactionSkill = 0.20f;
        /// <summary>How often he parries what he saw in time, and how often he tries and is wrong. The second of each changes it at skill 300.</summary>
        public const float SoldierParry = 0.05f, SoldierParrySkill = 0.50f, SoldierMistime = 0.12f, SoldierMistimeSkill = 0.08f;
        // How a soldier picks the side of his guard. All UNDECIDED.
        /// <summary>How often he sees the right side, and what skill 300 adds.</summary>
        public const float EyesRight = 0.50f, EyesRightSkill = 0.36f;
        /// <summary>Completely exhausted he loses this part of it; each enemy more than one divides it.</summary>
        public const float EyesTired = 0.35f, EyesFoesWrong = 0.35f;
        /// <summary>His reaction this time, as parts of SoldierReaction; slower for each enemy more, and when the side changes under his eyes.</summary>
        public const float EyesQuickest = 0.8f, EyesSlowest = 1.7f, EyesFoesSlow = 0.25f, EyesFooled = 1.2f;
        /// <summary>A wrong guess is noticed after so many reactions more.</summary>
        public const float EyesCorrects = 2f;
        /// <summary>Seconds his guard stays up after the last sight of an attack.</summary>
        public const float EyesLinger = 0.35f;
        /// <summary>Middle to middle, within which an enemy threatens him.</summary>
        public const float EyesFar = 4.5f;
        /// <summary>Nobody else's wish for his guard lasts longer.</summary>
        public const float IntentMost = 2f;
        /// <summary>An enemy open for at least so many seconds is an opening.</summary>
        public const float IntentOpening = 0.25f;
        /// <summary>The engine shows no guard for so long although we asked: then he has none, whatever we wanted.</summary>
        public const float GuardUnseen = 0.2f;
        /// <summary>How long an attacker is shaken when we made the block and the engine has no figure for it.</summary>
        public const float StunByOurBlock = 0.25f;

        // Which blows a guard can meet at all: cosines of the angle between his look and the attacker. UNDECIDED.
        public const float GuardFront = 0.26f, ShieldFront = 0.0f, ShieldAhead = 0.77f;
        /// <summary>A shield held to another side stops what comes straight at him, but is strained so much more.</summary>
        public const float ShieldOffSide = 2f;

        /// <summary>A guess at how long a swing or stab goes on after it was let go, only for telling others when he is ready again.</summary>
        public const float ReleaseUsual = 0.35f;
        /// <summary>A guess at how long a hit takes a man out of the fight, for the same purpose.</summary>
        public const float StruckTime = 0.5f;
        /// <summary>Nobody is told to be open for longer.</summary>
        public const float OpenMost = 3f;
        /// <summary>Each man's weapon, athletics and exhaustion are looked at this often, in seconds. What he spends counts at once.</summary>
        public const float LookEvery = 0.5f;

        public const float StepCost = 15f;
        /// <summary>For a step at the enemy.</summary>
        public const float StepCloseCost = 20f;
        /// <summary>The breath bar goes away this long after the last effort, once breath is full.</summary>
        public const float BreathBarStays = 2f;

        // ---- Quick step ----
        public const float StepDistance = 2f;
        /// <summary>At the enemy: not enough to get past a long weapon in one step.</summary>
        public const float StepCloseDistance = 1.2f;
        public const float StepTime = 0.25f;
        /// <summary>From the start of one step to the next.</summary>
        public const float StepAgain = 0.6f;
        /// <summary>Less room than this is no step.</summary>
        public const float StepShortest = 0.5f;
        /// <summary>A step at the target ends this far from him, from middle to middle.</summary>
        public const float StepStandOff = 1.2f;
        /// <summary>Cosine of the angle from which a step counts as going at the target.</summary>
        public const float StepTowards = 0.7f;
        /// <summary>Metres per second per second. Keeps a misunderstanding with the engine from throwing the player away.</summary>
        public const float StepMostAcceleration = 160f;
        /// <summary>A step that went this much further than planned is stopped.</summary>
        public const float StepOvershoot = 1.5f;
        /// <summary>The highest step up or down, in metres per tick, when the body is placed directly.</summary>
        public const float StepClimb = 0.3f;

        /// <summary>Middle to middle, when bodies touch: enemies as measured in the game, friends by the size of the engine's bodies.</summary>
        public const float BodiesEnemy = 1.11f, BodiesFriend = 0.75f;
        /// <summary>So much further than Choices.GuardedWithin before he has his full pace again.</summary>
        public const float GuardedSlack = 0.5f;
        // ---- The step with a blow. All UNDECIDED. ----
        /// <summary>Reach beyond the weapon's length. In the logged hits an average weapon of 1.17 m reached 1.9 m nine times in ten.</summary>
        public const float StepInArm = 0.7f;
        /// <summary>The step never ends closer than this. See also Choices.StepEndsAt.</summary>
        public const float StepInLeast = 1.2f;
        /// <summary>Less than this isn't worth a step.</summary>
        public const float StepInWorth = 0.1f;
        public const float StepInTime = 0.25f;
        /// <summary>So long he stands still after the step before the blow goes.</summary>
        public const float StepInSettles = 0.05f;
        /// <summary>A soldier's blow never waits longer than this for our answer about the step.</summary>
        public const float StepInAnswer = 0.1f;
        /// <summary>For each metre: breath, and seconds longer to recover when the blow meets nothing.</summary>
        public const float StepInCost = 8f, StepInMiss = 0.2f;
        /// <summary>Metres per second towards him from which a man is on his way in.</summary>
        public const float StepInFrom = 0.4f;
        /// <summary>How far we look for the player's enemy when he is locked on to nobody.</summary>
        public const float StepInLooks = 4f;
        /// <summary>A blow we asked for that hasn't begun after so many seconds, or hasn't gone so long after its wind-up, is forgotten.</summary>
        public const float StepAskWait = 0.6f;
        /// <summary>Part of his breath below which a soldier doesn't strike back at once.</summary>
        public const float AnswerBreath = 0.25f;
        /// <summary>A soldier's sprint lasts no longer than this without being asked for again.</summary>
        public const float SprintAskMost = 2f;
        /// <summary>Metres per second from which a man runs. The game's own walk ends at 1.8.</summary>
        public const float RunsFrom = 2.6f;

        // ---- Push ----
        /// <summary>Closing speed at which two equal men balance out.</summary>
        public const float PushBalanceSpeed = 3f;
        public const float PushSide = 0.8f;
        public const float PushBack = 0.6f;
        public const float PushBraced = 1.3f;
        /// <summary>He points his weapon at the one who comes running.</summary>
        public const float PushPoint = 1.6f;
        public const float PushNudge = 0.9f;
        public const float PushStagger = 1.8f;
        public const float PushKnockDown = 2.2f;
        /// <summary>A sprinter who gets less than this out of it stumbles himself.</summary>
        public const float PushSprinterStumbles = 1.4f;
        /// <summary>From the middle of one man to the middle of the other, when they touch. Enemies never get closer than 1.11 m.</summary>
        public const float PushReach = 1.25f;
        /// <summary>Half the angle, as a cosine, in which he counts as being in the way.</summary>
        public const float PushAhead = 0.6f;
        /// <summary>The same man isn't pushed again sooner.</summary>
        public const float PushAgain = 1f;
        public const float PushDownTime = 2f;

        // ---- The hold as a contest (DESIGN.md section 14): all PROVISIONAL, the user has decided none of these numbers ----
        /// <summary>Metres from middle to middle: "approximately 1.15-1.25 metres apart" (the user, 2026-12-26).</summary>
        public const float ContestApart = 1.2f;
        /// <summary>What the man who took hold begins with, and seconds until they let go of each other.</summary>
        public const float ContestStart = 0.1f, ContestMost = 15f;
        /// <summary>Control a second by following an equally strong man perfectly; and what his strength may make of that.</summary>
        public const float ControlGain = 0.65f, ControlForceLeast = 0.5f, ControlForceMost = 1.8f;
        /// <summary>One step beside the right direction; a man who doesn't pull away; control a second that slips back when nobody follows.</summary>
        public const float FollowBeside = 0.4f, FollowIdle = 0.7f, ControlSlips = 0.08f;
        /// <summary>Control for each tier, and how far below it one keeps it.</summary>
        public const float TierOne = 0.35f, TierTwo = 0.75f, TierSlack = 0.12f;
        /// <summary>Seconds before he can pull away in another direction, its breath, and the breath a second of struggling at all.</summary>
        public const float EscapeHolds = 0.4f, EscapeTurnCost = 2f, ContestCost = 2f;
        /// <summary>Control that his own blow, and a failed try at the other's weapon, cost him; and what a weapon wrenched away gains.</summary>
        public const float BlowLoses = 0.08f, WrenchLoses = 0.06f, WrenchGains = 0.15f;
        /// <summary>A weapon of 2 m makes him gain control this much more slowly, a short blade not at all, in between by its length.</summary>
        public const float LongHinders = 0.3f;
        /// <summary>Wrenching a weapon away: its breath, and seconds until the next try.</summary>
        public const float WrenchCost = 6f, WrenchAgain = 1.2f;
        /// <summary>Bringing him down: seconds and breath; and the breath a second of sitting on him.</summary>
        public const float TakedownTime = 0.8f, TakedownCost = 15f, MountCost = 3f;
        /// <summary>The mouse: how far it moves from the middle to the edge of the dial, in the game's own count, and the part in the middle that is no direction.</summary>
        public const float TrackReach = 60f, TrackStill = 0.35f;
        /// <summary>Seconds in which a man goes into the hold's animation, or out of it for a blow.</summary>
        public const float HoldBlend = 0.2f;
        /// <summary>The temporary pose, metres: how far the arms lean the way he follows, and how far a hand reaches from its shoulder.</summary>
        public const float PoseLean = 0.08f, PoseArm = 0.62f;
        /// <summary>Longer than Damage allows, so he lies as long as it can; he is brought down again when he gets up.</summary>
        public const float MountDownTime = 10f;
        /// <summary>Soldiers: seconds until they follow, how often they go wrong; the second of each is taken off at skill 300. And how long they pull one way.</summary>
        public const float FollowReaction = 0.60f, FollowReactionSkill = 0.35f, FollowWrong = 0.45f, FollowWrongSkill = 0.35f, EscapeLeast = 0.7f, EscapeMost = 1.8f;
        /// <summary>Soldiers: the breath (0 to 1) they want before a takedown and before a blow, and the odds at which they go for a weapon.</summary>
        public const float TakedownBreath = 0.35f, HoldStrikeBreath = 0.12f, WrenchWorth = 0.25f;
        /// <summary>How often a soldier with the upper hand goes for the takedown instead of striking at once.</summary>
        public const float WantsDown = 0.6f;

        // ---- Grappling (DESIGN.md section 14) ----
        /// <summary>From the middle of one man to the middle of the other.</summary>
        public const float GrabReach = 1.5f;
        /// <summary>A lunge ends here. In 209 logged hits no two enemies were ever closer than 1.11 m: that is where the engine keeps bodies apart.</summary>
        public const float GrabArrives = 1.2f;
        /// <summary>More warning, and more breath, for each metre of the lunge.</summary>
        public const float GrabLungeTime = 0.15f, GrabLungeCost = 10f;
        /// <summary>Cosine of 35 degrees: whoever walks past the hands gets away.</summary>
        public const float GrabFacing = 0.82f;
        public const float GrabTime = 0.30f;
        public const float GrabMissCost = 10f;
        /// <summary>How long he stands open after a reach that met nothing, or a throw that failed.</summary>
        public const float GrabOpening = 0.6f;
        /// <summary>After a grapple neither man can be seized again, or seize, for this long.</summary>
        public const float GrabAgain = 2f;
        /// <summary>Slipping out as the hands close. The second is added at skill 300.</summary>
        public const float CounterWindow = 0.25f, CounterWindowSkill = 0.20f;
        /// <summary>A press this much before the hands close still counts.</summary>
        public const float CounterEarly = 0.10f;
        /// <summary>Soldiers: how often they try, and how long they need. The second changes it at skill 300.</summary>
        public const float CounterChance = 0.15f, CounterChanceSkill = 0.60f, CounterReaction = 0.45f, CounterReactionSkill = 0.20f;

        public const float HoldMost = 4f;
        /// <summary>Further apart than this, nobody holds anybody.</summary>
        public const float HoldApart = 1.9f;
        /// <summary>Breath per second, for pushing and for pulling.</summary>
        public const float HoldPushCost = 8f;
        /// <summary>Metres per second when one pushes an equal man who does nothing about it, and the most there is.</summary>
        public const float HoldPace = 1f, HoldPaceMost = 1.5f;
        public const float PushOffTime = 0.8f;
        /// <summary>Something must be in the way for this long before it ends a hold; one man brushing past doesn't.</summary>
        public const float HoldNoRoom = 0.4f;

        /// <summary>Part of his strength, and of his stand, that is left without any breath.</summary>
        public const float StrengthWinded = 0.5f, StandWinded = 0.4f;
        /// <summary>The man who is to be thrown has it easier.</summary>
        public const float StandAdvantage = 1.3f;
        /// <summary>A hero with Vigor 10 is this much stronger than one with 5.</summary>
        public const float VigorStrength = 0.15f;
        public const float ThrowSlope = 0.9f, ThrowLeast = 0.10f, ThrowMost = 0.90f;
        public const float ThrowCost = 20f, ThrowTime = 0.40f, ThrowDownTime = 2f;

        /// <summary>A blade up to this long has room in a hold; Damage says the same.</summary>
        public const float HoldShortBlade = 0.6f;
        /// <summary>The quickest there is, a dagger's; when in that time the blow lands; and how much slower each metre too much makes it.</summary>
        public const float HoldBlowQuickest = 0.35f, HoldBlowLands = 0.6f, HoldCramped = 0.5f;
        /// <summary>Blows in a hold are the same speed at every skill; skill shows in the parry.</summary>
        public const float HoldBlowSkill = 150f;
        public const float HoldBlowCost = 6f, HoldBlowCostPerMetre = 4f;
        public const float HoldPunch = 0.45f, HoldPunchCost = 4f;
        public const float HoldParryWindow = 0.10f, HoldParryWindowSkill = 0.05f, HoldParryAgain = 0.30f;
        public const int HoldParriesToBreak = 2;
        /// <summary>How often a soldier parries a blow in a hold; the second is added at skill 300.</summary>
        public const float HoldParryChance = 0.15f, HoldParryChanceSkill = 0.40f;
        /// <summary>UNDECIDED. For a weapon this long, by an equally strong man; two hands on it make it this much harder.</summary>
        public const float DisarmMost = 0.6f, DisarmFullLength = 2f, DisarmTwoHanded = 0.6f, DisarmForceMost = 1.5f;
        /// <summary>UNDECIDED. Soldiers who may strike at one held man at the same time.</summary>
        public const int HoldStrikers = 2;
        /// <summary>A soldier's own rule: from this much exhaustion on a man is an easy catch, and doesn't grab himself; how unhurt he must be; and the odds of a throw worth trying.</summary>
        public const float GrabTired = 0.5f, GrabFitness = 0.5f, GrabThrow = 0.5f;
        /// <summary>The game's armour points on the chest from which stabs up close pay; and how near a second enemy may be.</summary>
        public const float GrabArmour = 40f, GrabCrowd = 3f;
        /// <summary>Seconds a soldier remembers that armour stopped his blow; and from which balance and weight on a one-handed weapon is a heavy one.</summary>
        public const float StopsRemembered = 10f, GrabHeavyHead = 0.5f, GrabHeavyKg = 1.6f;

        // ---- Archery (DESIGN.md section 15; rules only, nothing in the game uses them yet) ----
        /// <summary>The skills the lists below are for; between them it goes in a straight line.</summary>
        internal static readonly float[] AimSkills = { 0f, 30f, 100f, 200f, 300f };
        /// <summary>UNDECIDED. Metres at which he hits a standing man half the time.</summary>
        internal static readonly float[] BowHalf = { 11f, 15f, 25f, 45f, 70f }, CrossbowHalf = { 22f, 25f, 33f, 43f, 52f }, ThrownHalf = { 6f, 8f, 12f, 18f, 25f };
        /// <summary>Straying by this many metres each way (one standard deviation) hits a man 0.5 m wide and 1.75 m tall half the time.</summary>
        public const float AimHalfWidth = 0.363f;
        /// <summary>Nothing makes it worse than this, in radians: about 9 degrees.</summary>
        public const float AimWorst = 0.16f;
        public const float AimWinded = 2f, AimSettled = 0.85f, AimFitnessLeast = 0.3f;
        /// <summary>A bow far too heavy for him: this much more shake, and this much more breath. Far too heavy is this much skill short.</summary>
        public const float AimTooHeavy = 0.5f, DrawTooHeavy = 0.4f, AimHeavySkill = 100f;
        /// <summary>UNDECIDED. Limits to what the bow itself does to the shake, by Gear's figure (1 = as heavy as he can draw).</summary>
        public const float AimBowLeast = 0.85f, AimBowMost = 1.5f;
        /// <summary>Held too long, the shake of a bow by Gear's figures ends here (Gear's MostShake).</summary>
        public const float AimBowGrown = 5f;
        /// <summary>Only for ShakeFrom.Bow: radians for a shake of 1. An ordinary archer's of skill 100.</summary>
        public const float AimBowShake = 0.0145f;
        /// <summary>The part of a horse's unrest that the best rider takes away.</summary>
        public const float AimRiding = 0.5f;
        /// <summary>How much wilder the arrow is while he draws, and at the end when his arms give out; and how long that takes.</summary>
        public const float DrawWild = 2.5f, FadeWild = 4f, FadeTime = 1.5f;
        /// <summary>From the full draw to the steady moment; the second is taken off at skill 300.</summary>
        public const float SettleTime = 1f, SettleTimeSkill = 0.5f;
        internal static readonly float[] SteadyTime = { 0.2f, 0.3f, 0.8f, 1.4f, 2f };
        /// <summary>Whole sways in a second. Each has two turns, so a beginner's arrow changes direction faster than he can react.</summary>
        internal static readonly float[] SwayPerSecond = { 2.5f, 2.25f, 1.5f, 0.9f, 0.5f };
        /// <summary>Seconds in which the shake follows when he starts to run, or stops.</summary>
        public const float ShakeFollows = 0.15f;
        /// <summary>Breath: for each draw, and for each second at full draw.</summary>
        public const float DrawCost = 5f;
        internal static readonly float[] DrawHoldCost = { 15f, 14f, 11f, 8f, 6f };
        public const float ThrownCost = 6f, ThrownHoldCost = 4f, SpanCost = 10f;
        /// <summary>UNDECIDED. The poorest chance of a hit worth an arrow: with a full quiver, and for the last one.</summary>
        public const float WorthFull = 0.08f, WorthLast = 0.30f;
    }
}
