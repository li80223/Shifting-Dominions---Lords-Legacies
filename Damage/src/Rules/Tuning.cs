namespace OverhaulDamage.Rules
{
    /// <summary>What an internal injury does to a man. Undecided.</summary>
    public enum InternalRule
    {
        /// <summary>Helpless for DisabledSeconds, then up again with little strength left.</summary>
        Recovers,
        /// <summary>Helpless for the rest of the battle, but awake: anyone can finish him, and he faints from the inner bleeding in the end.</summary>
        StaysDown,
        /// <summary>Unconscious at once.</summary>
        KnockedOut
    }

    /// <summary>Whether the player is spared some of it. Undecided.</summary>
    public enum PlayerRule
    {
        /// <summary>The same as everybody.</summary>
        Same,
        /// <summary>He is helpless for a shorter time (PlayerHelplessShare), everything else is the same.</summary>
        UpSooner,
        /// <summary>He is up sooner too, and a hit while he is down only does its damage; it doesn't knock him out.</summary>
        NotFinished
    }

    /// <summary>How fast two-handed axes and other heavy edges get through metal armour. Undecided.</summary>
    public enum HeavyEdgeRule { Fast, Middle, Slow }

    /// <summary>What knocks out a man who was only pushed over. Undecided.</summary>
    public enum PushedRule
    {
        /// <summary>Any hit that does damage, as with every other man on the ground.</summary>
        AnyHit,
        /// <summary>Only one to the head; other hits just do their damage.</summary>
        HeadOnly,
        /// <summary>None: a push is never more than a push.</summary>
        Never
    }

    /// <summary>What knocks out a man who is held down on the ground, in Combat's mount. Undecided.</summary>
    public enum MountedRule
    {
        /// <summary>Only a blow that would knock a standing man down or out, wherever it lands; anything less costs health as usual.</summary>
        StrongBlow,
        /// <summary>As with every other man on the ground: any hit to the head, when he was only pushed over.</summary>
        AsOthers
    }

    /// <summary>
    /// Every number that shapes the damage rules, in one place. Energies are joules, times are seconds, damage is hit points
    /// (a normal soldier has 100). Arrays are indexed by the enum named in their comment.
    /// </summary>
    public static class Tuning
    {
        // ---- Choices the user hasn't made yet: one setting each. DESIGN.md, "Options", compares them ----

        public static InternalRule InternalInjury = InternalRule.Recovers;
        public static PlayerRule Player = PlayerRule.Same;
        public static HeavyEdgeRule HeavyEdges = HeavyEdgeRule.Middle;
        public static PushedRule Pushed = PushedRule.HeadOnly;
        /// <summary>The same for the player and soldiers. UNDECIDED, the owner has still to choose.</summary>
        public static MountedRule Mounted = MountedRule.StrongBlow;

        /// <summary>For PlayerRule.UpSooner and NotFinished: share of the time on the ground.</summary>
        public static float PlayerHelplessShare = 0.5f;
        /// <summary>By HeavyEdgeRule, for a cut with this mass behind it (a two-handed axe has 2.2 kg, a sword 0.4) on mail, scale or plate:
        /// how much of the armour's resistance it meets, and how much of its blow still counts.</summary>
        public static float HeavyEdgeFromKg = 1f;
        public static float[] HeavyEdgeResist = { 0.5f, 1f, 1.5f }, HeavyEdgeBlow = { 1f, 1f, 0.4f };

        // ---- From the game's numbers to physics (game v1.5.7, CombatStatCalculator) ----

        /// <summary>The game's swing strength is 0.067 x the joules lost in the collision; thrusts and couched lances use 0.125.</summary>
        public static float SwingMagnitudePerJoule = 0.067f, ThrustMagnitudePerJoule = 0.125f;
        /// <summary>Bows, crossbows and thrown weapons: joules per point of the game's missile damage.</summary>
        public static float JoulesPerMissileDamage = 1.6f;
        /// <summary>
        /// Let the game add force to a hit for each point of weapon skill, on top of our better angles and gaps. Off since 0.12.0 (the owner,
        /// 2026-12-25). Bows go their own way: their rise goes only when Gear gives the arrow's speed. Crossbows never had one.
        /// </summary>
        public static bool GameSkillForce = false;
        /// <summary>The game's own rise of damage for each point of skill, in custom battles and campaigns. Not ours to tune: it is what we take out.</summary>
        public const float GameOneHandedPerSkill = 0.0015f, GameTwoHandedPerSkill = 0.0016f, GamePolearmPerSkill = 0.0007f, GameThrowingPerSkill = 0.0006f, GameBowPerSkill = 0.0011f;
        /// <summary>
        /// Undecided. The game gives a fully wound-up attack in the hand 15% more force. True lets it stay; false takes it out, on people, for the
        /// player and soldiers alike, with and without Combat.
        /// </summary>
        public static bool GameWindUpForce = true;
        /// <summary>The game's own bonus for it. Not ours to tune: it is the most we take out.</summary>
        public const float GameWindUpBonus = 1.15f;
        /// <summary>A swing or stab by hand has only the share of its force that Combat gives for the man's breath. False: always all of it.</summary>
        public static bool TiredBlows = true;
        /// <summary>
        /// A swing or stab by hand finds gaps by whether the victim is ready for it, once Combat says so. False, or nobody knows: as if this rule
        /// weren't there. Never for shots and couched lances; a blunt weapon needs no gap.
        /// </summary>
        public static bool OpeningsDecide = true;
        /// <summary>
        /// Strike.GapSeek against a man who is ready, and against one who is wholly open. In between it goes evenly; 0 is as without the rule.
        /// UNDECIDED, the owner has still to choose: -0.8 for the ready man makes fights in good armour longer (DESIGN.md, q and s).
        /// </summary>
        public static float ReadyGapSeek = -0.5f, OpenGapSeek = 5f;
        /// <summary>How much more of an opening a dagger's point finds than a sword's: 1 = twice as much. Only against a man who is open or held.</summary>
        public static float ShortPointSeek = 1f;
        /// <summary>Who can't guard or strike for this many seconds more is wholly open; for less, partly.</summary>
        public static float OpenFullyAt = 0.5f;
        /// <summary>From this far round, a blow comes from behind him: the cosine between where he looks and where the attacker stands.</summary>
        public static float BehindCosine = -0.3f;
        /// <summary>The damage factor of a good edge or point, which counts as sharpness 1.</summary>
        public static float GoodEdgeFactor = 3.6f, GoodPointFactor = 2.8f;
        public static float MinSharpness = 0.4f, MaxSharpness = 1.25f;
        /// <summary>How the mass of a weapon is spread along its length; decides how much of it is behind a hit.</summary>
        public static float MassSpread = 0.08f;
        /// <summary>Mass of the arm behind a thrust (as in the game) and of rider and horse behind a couched lance.</summary>
        public static float ArmKg = 2.5f, CouchedKg = 18f;

        /// <summary>
        /// A light weapon takes up less of the arm's push: a stab's energy is multiplied by kg / (kg + the first) x the second, and
        /// with both hands on the weapon by the third as well. Couched and braced lances aren't pushed by the arm, so they keep theirs.
        /// </summary>
        public static float StabHalfKg = 0.6f, StabScale = 1.4f, StabTwoHands = 1.25f;
        /// <summary>
        /// How much better or worse than a plain piece each workmanship is, and how much sharper one whole step makes an edge or point.
        /// By Workmanship: Poor, Inferior, Common, Fine, Masterwork, Legendary. The same steps as Gear's.
        /// </summary>
        public static float[] WorkmanshipStep = { -0.25f, -0.12f, 0f, 0.08f, 0.15f, 0.25f };
        public static float WorkmanshipEdge = 0.6f;

        // ---- Blows against a man who is held. All undecided ----

        /// <summary>
        /// Take Combat's stabs, swings and punches in a hold or mount. It asks only for those the engine didn't carry out itself. Off: they are refused,
        /// and nothing happens.
        /// </summary>
        public static bool HoldHits = true;
        /// <summary>Metres: a weapon up to this length always stabs in a hold, a longer one only when there is that much room.</summary>
        public static float HoldLongestStab = 0.6f;
        /// <summary>Metres from the shoulder to the man who is held: at least this much, else the distance between the two men less the second figure.</summary>
        public static float HoldRoomM = 0.5f, HoldBodiesM = 0.15f;
        /// <summary>Joules of a punch to the face. Too weak to knock anyone down or make him stagger.</summary>
        public static float PunchJ = 24f;
        /// <summary>
        /// Seconds. The engine may still carry out an attack that we have already dealt: its hit on the same man within the first is ignored. And one
        /// of its hits that cost no health, which Combat doesn't notice, stands for the blow Combat asks for within the second.
        /// </summary>
        public static float HoldEngineLate = 0.5f, HoldEngineEarly = 1.2f;
        /// <summary>Share of an ordinary stab's and swing's energy: there is no room to draw back.</summary>
        public static float HoldStabForce = 0.6f, HoldSwingForce = 0.4f;
        /// <summary>Seconds without a stab after which it counts as a new hold. A hold lasts 4 s at most, with a stab every 0.35 s.</summary>
        public static float HoldPause = 2f;
        /// <summary>Strike.GapSeek of the first stab, for each further one, at most, and on top for the face.</summary>
        public static float HoldGapFirst = 1f, HoldGapEach = 0.5f, HoldGapMost = 4f, HoldGapFace = 1f;

        // ---- One troop against another, for battles nobody plays ----

        /// <summary>Men struck down for each pair of troops, and hits after which one who still stands is left alone.</summary>
        public static int TroopTrials = 1500, TroopMostHits = 300;
        /// <summary>Seconds between two hits on the same man, during which he bleeds: hand to hand, hand to hand while he is on the
        /// ground, and by shots. Auto-resolve's own guesses; several archers at one man would make the last one shorter.</summary>
        public static float TroopHitEvery = 3.2f, TroopHitEveryDown = 1.6f, TroopShotEvery = 23.5f;
        /// <summary>Where on the weapon a swing lands, as a share of its length.</summary>
        public static float TroopSwingAt = 0.78f;
        /// <summary>
        /// For the guess how many hits a man still takes (Forecast), in metres: how far the swinging hand is ahead of the shoulder and to its side, and the
        /// other man's front ahead of his middle, as in the logged hits. Share of its force a stab with the shaft has, as in the game. Seconds between
        /// clean hits. What uneven hits waste. Ways a hit can go that
        /// are rarer than this are left out.
        /// </summary>
        public static float ForecastHandAheadM = 0.5f, ForecastHandAsideM = 0.35f, ForecastChestM = 0.2f, ForecastShaftStab = 0.15f, ForecastEvery = 3.2f, ForecastUneven = 0.9f, ForecastRarest = 0.003f;

        // ---- Archery: Combat supplies spread through IAim; without an answer the game's own aim stands ----

        /// <summary>Use Combat's spread for shots. Without Combat (or when it gives no figure), the game's own archery stands.</summary>
        public static bool CombatAims = true;
        /// <summary>Soldiers too, since 0.20.1. Off: Combat's spread is for the player only, and soldiers keep the game's own accuracy.</summary>
        public static bool CombatAimsSoldiers = true;
        /// <summary>The game's inaccuracy for one radian of spread. A guess: measure it with the shots at the wall.</summary>
        public static float InaccuracyPerRadian = 1f;
        /// <summary>Radians; limits to what we believe.</summary>
        public static float MostSpread = 0.35f;
        public static float LeastAimExtras = 0.25f, MostAimExtras = 4f;

        // ---- Hits in general ----

        /// <summary>Share of an edge's or point's energy lost to the worst angle. Skill halves it at most.</summary>
        public static float WorstAngleLoss = 0.45f;
        /// <summary>Limits to the share of a hit's force that an overpowered guard lets through.</summary>
        public static float LeastThroughGuard = 0.1f, MostThroughGuard = 0.9f;

        // ---- Reach: what a weapon can still do when the other man is too close for it ----

        /// <summary>A cut bites fully from this share of the weapon's length on; right at the grip only the least share is left.</summary>
        public static float CutFullBiteAt = 0.6f, CutLeastBite = 0.02f;
        /// <summary>
        /// The room a swing wants is the arm plus that same share of the weapon. With less than the first share of it nothing
        /// but the least is left; from the second on it has full force.
        /// </summary>
        public static float ArmM = 0.5f, SwingNoBiteAt = 0.8f, SwingFullBiteAt = 1.18f, SwingLeastBite = 0.02f;
        /// <summary>
        /// Close quarters, from middle to middle of the two men: the rules about room count in full up to the first and not at all from the second on.
        /// The same distances as Combat's CloseFull and CloseEnds, which make a long weapon slower there; that it hits weaker is ours alone.
        /// Bodies stop each other at about 1.1 m.
        /// </summary>
        public static float CloseFullM = 1.2f, CloseEndsM = 1.4f;
        /// <summary>A stab needs this much distance, as a share of the weapon's length, to bite at all and to bite fully.</summary>
        public static float ThrustNoBiteAt = 0.8f, ThrustFullBiteAt = 1.18f, ThrustLeastBite = 0.05f;
        /// <summary>A weapon up to the first length can always be drawn back far enough to stab, even in a hold; from the second on the rule above counts in full.</summary>
        public static float ThrustShortM = 0.6f, ThrustLongM = 0.9f;
        /// <summary>
        /// The engine's "distance on the weapon" seems to start this far beyond the grip: the game adds it for blocks, and for hits
        /// it lets the figure go this far below 0. Compare reported_m with length_m in hits.csv: a hit with the tip should show it.
        /// </summary>
        public static float ContactOffsetM = 0.2f;
        /// <summary>A swing that lands this close below an axe's head still counts as the head.</summary>
        public static float HeadGraceM = 0.15f;
        /// <summary>Where the edge begins, as a share of the length, for items the game doesn't build from pieces.</summary>
        public static float EdgeFromBlade = 0.1f, EdgeFromShafted = 0.75f;
        /// <summary>Height of the shoulder above the feet, from which the room is measured.</summary>
        public static float ShoulderM = 1.3f;

        // ---- Armour, by ArmourMaterial: None, Cloth, Leather, Mail, Plate, Scale; ScaleOverMail is worked out from its two layers ----

        /// <summary>Joules an edge must spend per point of armour to cut through.</summary>
        public static float[] CutResist = { 0f, 3f, 5f, 10f, 20f, 13f };
        /// <summary>Joules a point must spend per point of armour to get through.</summary>
        public static float[] PierceResist = { 0f, 1.6f, 2.4f, 3.4f, 6.5f, 3.6f };
        /// <summary>Scale against points only: a piece's armour points above the first count only for this share. Edges and blows meet the full value.</summary>
        public static float FullPoints = 25f, ShareAboveFull = 0.5f;
        /// <summary>
        /// Mail against arrows and bolts only (points with less than WidePointFromKg behind them): its armour points above the first
        /// count only for the share, so that strong bows and crossbows get through good mail and weak ones still don't. Stabs, thrown
        /// spears and lances meet mail in full: they get through well enough. A share of 1 = no such rule.
        /// </summary>
        public static float MailFullPoints = 20f, MailShareAboveFull = 0.5f;
        /// <summary>
        /// Undecided. A spearhead or a blade needs a wider hole between the scales than an arrow or bolt: stabs, thrown spears and
        /// swings that pierce meet this much more of scale's resistance. 1 = no such rule, 1.25 = suggested, 1.5 = scale nearly stops them.
        /// Counts from the first mass behind the point on, and no more from the second on: a couched or braced lance has a horse or the ground behind it.
        /// </summary>
        public static float WidePointOnScale = 1.25f, WidePointFromKg = 0.25f, WidePointUpToKg = 15f;
        /// <summary>
        /// Undecided. Scale over mail is as good as the better of the two at the piece's armour points, against each kind of hit by
        /// itself, plus this share of what the other one would do. 0 = only the better one; 0.25 = the second layer clearly helps.
        /// </summary>
        public static float SecondLayer = 0f;
        /// <summary>However many layers, some of a blow always gets through.</summary>
        public static float LayersAbsorbMost = 0.8f;
        /// <summary>The game files these as plain mail. Only until Gear's list can say it: then it goes there, and this goes.</summary>
        public static string[] ScaleOverMailItems = { "battania_mercenary_armor", "aserai_scale_armor_on_chain", "brass_lamellar_over_mail", "coat_of_plates_over_mail" };
        /// <summary>
        /// Thin armour gives way to a blade in the hand: a piece of fewer points than the first count resists less than its points say, by this power
        /// of its share of them (1 = no such rule). Not for arrows and bolts.
        /// </summary>
        public static float ThinBelow = 25f, ThinPower = 2f;
        /// <summary>Most of a blow's force the material can take up, and the armour value at which it takes half of that.</summary>
        public static float[] AbsorbMost = { 0f, 0.5f, 0.45f, 0.35f, 0.75f, 0.75f };
        public static float[] AbsorbHalfAt = { 1f, 15f, 20f, 35f, 25f, 25f };
        /// <summary>
        /// What ruins one spot of a piece, for each point of its armour: joules that do nothing however often, and joules above them, added up over the
        /// battle, after which it is ruined. An edge or point counts with its energy as it reaches the piece, and the blow behind any weapon counts by itself.
        /// By ArmourMaterial. Gear can give its own for each piece.
        /// </summary>
        public static float[] EdgeStartsAt = { 0f, 1f, 1.5f, 4f, 5f, 4f, 4f }, EdgeTakes = { 1f, 12f, 14f, 20f, 60f, 18f, 25f };
        public static float[] PointStartsAt = { 0f, 0.5f, 0.7f, 1f, 3f, 2f, 2.2f }, PointTakes = { 1f, 19f, 21f, 25f, 80f, 40f, 50f };
        public static float[] BluntStartsAt = { 0f, 0f, 4f, 2f, 1.8f, 1.5f, 1.5f }, BluntTakes = { 1f, float.PositiveInfinity, 60f, 60f, 16f, 14f, 18f };
        public static ArmourFailure[] FailsBy = { ArmourFailure.Cuts, ArmourFailure.Cuts, ArmourFailure.Cuts, ArmourFailure.RingsTorn, ArmourFailure.Dents, ArmourFailure.PlatesLost, ArmourFailure.PlatesLost };
        /// <summary>Share of its protection a ruined spot keeps. By ArmourMaterial: under lost scales there may still be mail.</summary>
        public static float[] KeepsRuined = { 0f, 0.1f, 0.1f, 0.1f, 0.3f, 0.1f, 0.4f };
        /// <summary>Lost scales and plates count this much against blows; against edges and points in full.</summary>
        public static float BlowsNoticeLostPlates = 0.5f;

        /// <summary>The rule up to 0.19: only edges and points wear, by the shares below, and a hit that just gets through as much as a huge one.</summary>
        public static bool OldWear = false;
        /// <summary>OldWear only. Wear from one hit that spends all the armour's resistance (0 = never wears, 1 = ruined at once).</summary>
        public static float[] CutWear = { 0f, 0.3f, 0.25f, 0.05f, 0.01f, 0.01f };
        public static float[] PierceWear = { 0f, 0.06f, 0.08f, 0.08f, 0.03f, 0.03f };
        /// <summary>OldWear only. Hits weaker than this share of the resistance leave no mark; wear stops at the maximum.</summary>
        public static float WearThreshold = 0.3f, MaxWear = 0.9f;

        /// <summary>
        /// Share of each body part a piece can cover at most.
        /// Rows by ArmourSlot (Head, Cape, Body, Gloves, Boots), columns by BodyPart (Head, Neck, Chest, Abdomen, Shoulders, Arms, Legs).
        /// </summary>
        public static float[,] SlotCover =
        {
            { 0.95f, 0.60f, 0f,    0f,    0f,    0f,    0f    },
            { 0f,    0.40f, 0.35f, 0f,    0.90f, 0.45f, 0f    },
            { 0f,    0.20f, 0.95f, 0.93f, 0.90f, 0.75f, 0.75f },
            { 0f,    0f,    0f,    0f,    0f,    0.65f, 0f    },
            { 0f,    0f,    0f,    0f,    0f,    0f,    0.70f },
        };
        /// <summary>Weak pieces also cover less: this share at value 0, all of it from the full value on. By BodyPart.</summary>
        public static float CoverAtZero = 0.5f;
        public static float[] FullCoverAt = { 40f, 40f, 40f, 40f, 40f, 18f, 18f };
        /// <summary>Armour value of a shield worn on the back (counts as leather).</summary>
        public static float ShieldOnBack = 30f;

        /// <summary>How much likelier than chance a cut or a thrust finds a gap, before skill (skill can double it).</summary>
        public static float CutGapSeeking = 1f, ThrustGapSeeking = 1.4f;
        /// <summary>Share of the energy left after squeezing past a piece that covers everything. Pieces that cover less cost less.</summary>
        public static float CutGapShare = 0.45f, PierceGapShare = 0.8f;

        // ---- Wounds: damage = scale x (joules that reached the body) ^ power ----

        public static float CutWoundScale = 3.2f, CutWoundPower = 0.62f;
        public static float PierceWoundScale = 3.3f, PierceWoundPower = 0.6f;
        /// <summary>
        /// The same for edges and points in the hand, and for thrown spears. Steeper: a clean, full blow through light armour puts a man down in one or two,
        /// while a glancing, rushed or tired one does far less. Arrows and bolts keep the figures above.
        /// </summary>
        public static float HandCutScale = 1f, HandCutPower = 0.85f, HandPierceScale = 2f, HandPiercePower = 0.85f;
        /// <summary>By BodyPart.</summary>
        public static float[] WoundByPart = { 1.5f, 2f, 1f, 1f, 0.8f, 0.55f, 0.65f };

        // ---- Concussion ----

        /// <summary>Mass a weapon has to move: light weapons pass on little of their energy as a blow.</summary>
        public static float BodyKg = 1.5f;
        /// <summary>Share of the energy felt as a blow. By DamageKind: Cut, Pierce, Blunt.</summary>
        public static float[] BlowShare = { 0.5f, 0.15f, 1f };
        /// <summary>Bruising: hit points per joule of blow that got through the armour. By BodyPart.</summary>
        public static float[] BruiseByPart = { 0.22f, 0.20f, 0.20f, 0.20f, 0.09f, 0.07f, 0.07f };

        // ---- Injuries ----

        /// <summary>Blow to the head (after armour) that knocks an average man down.</summary>
        public static float KnockDownBlow = 65f;
        /// <summary>Blow to the chest or belly (after armour) that injures an average man internally.</summary>
        public static float InternalBlow = 200f;
        /// <summary>
        /// Blows to the head and trunk add up: joules, after armour, that bring an average man down; blows too weak to count; and the seconds after
        /// which half of it has passed. The way through the heaviest armour with a hammer, a mace or a two-handed axe. A sword's blow never counts.
        /// </summary>
        public static float ShakenDown = 200f, ShakesFrom = 35f, ShakenHalfLife = 20f;
        /// <summary>Damage or blow that makes a man stagger; anything less is shrugged off.</summary>
        public static float StaggerWound = 10f, StaggerBlow = 25f;
        /// <summary>Wound (or bruise) that weakens an arm or leg for the rest of the battle.</summary>
        public static float WeakLimbDamage = 15f;

        public static float KnockDownSeconds = 4f, KnockDownSecondsPerJoule = 0.025f, KnockDownMostSeconds = 9f;
        /// <summary>A knock-down the game itself decided on (a horse charge, a kick, a tripped leg).</summary>
        public static float GameKnockDownSeconds = 2.5f;
        /// <summary>A push from the Combat module keeps a man down at least this long, and at most KnockDownMostSeconds.</summary>
        public static float PushLeastSeconds = 1f;
        // For a man who may choose how he gets up (Combat says who): the same for the player and soldiers. All undecided. 3.5 s once he can also cover himself and roll.
        /// <summary>Seconds on the ground after a throw or a blow, and after a push, a kick or a horse.</summary>
        public static float FallenSeconds = 2.5f, FallenPushSeconds = 2f;
        /// <summary>Another fall within so many seconds of standing up is one more in a row; after FallsInARow of them nobody can knock him down for SteadySeconds.</summary>
        public static float FallAgainWithin = 6f, SteadySeconds = 4f;
        public static int FallsInARow = 2;
        /// <summary>A man who gets up early is open until he stands, but never longer than this.</summary>
        public static float EarlyRiseMost = 3f;
        /// <summary>How long an internal injury leaves a man helpless; after that he can barely fight.</summary>
        public static float DisabledSeconds = 20f;
        /// <summary>Damage that counts as "another hit" on a helpless man (the game rounds it to a whole point).</summary>
        public static float FinishingDamage = 0.5f;

        // ---- Bleeding ----

        /// <summary>Hit points lost per second for each point of wound, and the seconds after which that has halved.</summary>
        public static float CutBleed = 0.018f, CutBleedHalfLife = 18f;
        public static float PierceBleed = 0.010f, PierceBleedHalfLife = 40f;
        public static float[] BleedByPart = { 1f, 2.5f, 1f, 1.2f, 0.9f, 0.9f, 1.2f };
        public static float MostBleedPerSecond = 3f;
        /// <summary>Internal bleeding does not stop, but ends in a faint, not in death.</summary>
        public static float InternalBleedPerSecond = 0.5f;
        /// <summary>Below this rate a wound has closed.</summary>
        public static float ClosedBelow = 0.05f;

        // ---- What injuries take away: 1 = nothing, 0 = everything ----

        /// <summary>Losing all 100 hit points to bleeding would take this share of a man's strength.</summary>
        public static float BloodLossWeakness = 0.8f;
        public static float WeakArmStrength = 0.7f, WeakLegSpeed = 0.7f, InternalStrength = 0.4f, LeastStrength = 0.25f;

        // ---- Riders: what throws them (Unhorse.cs). Pushes are kg m/s. All undecided ----

        /// <summary>False: the game's own rule, which goes by the damage and the kind of spear.</summary>
        public static bool SeatRules = true;
        /// <summary>The push that throws an average rider (riding 100) in light armour. The tests print what each weapon pushes.</summary>
        public static float SeatHold = 70f;
        /// <summary>The game's resistance that counts as average, and the limits to what riding does.</summary>
        public static float SeatAverage = 0.5f, SeatLeast = 0.7f, SeatMost = 1.6f;
        /// <summary>A man, and the armour an average rider wears. More weight sits firmer.</summary>
        public static float RiderKg = 80f, RiderUsualArmourKg = 10f;
        /// <summary>Seconds after which a shaken rider has recovered half of it.</summary>
        public static float SeatHalfLife = 3f;
        /// <summary>Pushes below this share of what throws him never count: arrows, bolts, light cuts.</summary>
        public static float SeatIgnores = 0.25f;
        /// <summary>By BodyPart.</summary>
        public static float[] SeatByPart = { 1f, 0.8f, 1f, 0.9f, 1f, 0.5f, 0.4f };
        /// <summary>A stab with a spear the game marks as able to unhorse (wings or hooks behind the head).</summary>
        public static float WingedPush = 1.25f;
        /// <summary>What a hook adds, up to which speed of the horse (m/s) in full, and from which on nothing.</summary>
        public static float HookPull = 35f, HookFullTo = 2f, HookNoneFrom = 6f;
        /// <summary>A rearing horse shakes its rider.</summary>
        public static float RearPush = 35f;
        /// <summary>One man dragging with his hands, and the speed above which the horse is gone.</summary>
        public static float DragPerSecond = 20f, DragUpTo = 1.5f;
        /// <summary>The strongest man counts as so many average ones; the longest time one call may stand for; and how long a man who no longer pulls still counts as helping.</summary>
        public static float DragStrongest = 2f, DragLongest = 0.25f, DragForgets = 0.3f;
        /// <summary>The game's own figure for a hook. Not ours to tune: it is what we take out.</summary>
        public const float GameHookBonus = 0.25f;

        // ---- Game side ----

        /// <summary>The game's knock-down resistance that counts as average toughness, and the limits.</summary>
        public static float AverageResistance = 0.5f, LeastToughness = 0.7f, MostToughness = 1.5f;
        /// <summary>The game adds this to knock-down perks for every head hit; our head rules already cover it.</summary>
        public static float GameHeadKnockDownBonus = 0.15f;
        public static float FullSkill = 300f;
        public static float BleedTickSeconds = 1f;
        /// <summary>How far through the game's fall-and-rise animation a man is lying down, and how slowly it runs while he stays down.</summary>
        public static float LyingAt = 0.35f, LyingSpeed = 0.02f;
        /// <summary>A thrown rider lies still at the end of the second part of his fall: from here on in it. Getting up is a part of its own.</summary>
        public static float RiderLyingAt = 0.7f;
        /// <summary>Where the game's animation goes on when he gets up early. Not above LyingAt: no jump. Not yet seen in the game.</summary>
        public static float RiseFrom = 0.5f;
        /// <summary>Seconds that getting up takes where the engine doesn't tell, and how much longer than expected it may take before we end the animation.</summary>
        public static float RiseSeconds = 1.2f, RiseGrace = 0.4f;
        /// <summary>A man held down on the ground never gets up before the hold ends, and lies at least this many seconds after it.</summary>
        public static float PinnedLeast = 1f;
        /// <summary>If the engine hasn't made a pushed man fall after this long, we play the fall ourselves.</summary>
        public static float FallStartsWithin = 0.25f;
        /// <summary>Writes every hit to Reports\hits-(time).csv and the rest of what happened to events-(time).csv, for tuning.</summary>
        public static bool LogHits = true;
        /// <summary>The newest battles whose files are kept, and the most lines of each file.</summary>
        public static int BattlesKept = 20, MostLogged = 200000;
    }
}
