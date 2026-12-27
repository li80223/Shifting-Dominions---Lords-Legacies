namespace OverhaulSkills.Rules
{
    /// <summary>Every number of the module. All of them are our suggestions, not the user's.</summary>
    public static class Tuning
    {
        /// <summary>Skill that counts as 1 in our rules and in what we tell other modules.</summary>
        public const float FullSkill = 300f;

        // ---- Soldiers matched to our combat (Matching.cs) ----

        /// <summary>Converted: as in 0.2.0. Matched: also brought into the bands below.</summary>
        public static SoldierNumbers Soldiers = SoldierNumbers.Matched;
        /// <summary>
        /// Skill with his main weapon by rank, 0 to 6. The bands don't overlap, because without the game's flat damage only the skill itself tells a
        /// veteran from a recruit: at skill 30 a soldier parries 10% of what he sees coming, at 170 a third.
        /// </summary>
        public static readonly (int Low, int High)[] MainBand = { (15, 30), (20, 40), (45, 65), (70, 100), (105, 140), (150, 190), (210, 260) };
        /// <summary>How much of what lies outside the band he keeps.</summary>
        public const float KeptOutside = 0.25f;
        /// <summary>Shares of the main band, by Job.</summary>
        public static readonly JobRow[] Jobs =
        {
            //          side   athletics  per kg  riding  least strength
            new JobRow(0.85f, 0.80f,      4f,     0f,     0.25f), // Line: shield men, and foot with a one-handed weapon alone
            new JobRow(0.85f, 0.85f,      4f,     0f,     0.50f), // TwoHands
            new JobRow(0.60f, 0.75f,      4f,     0f,     0.50f), // Archer
            new JobRow(0.60f, 0.75f,      4f,     0f,     0f),    // Crossbow: spanning needs no strength
            new JobRow(0.85f, 0.50f,      2.5f,   0.90f,  0f),    // Shock
            new JobRow(0.70f, 0.50f,      2.5f,   0.95f,  0f),    // Scout
        };
        /// <summary>For archers and mounted archers with a two-handed weapon, such as fians: they are meant to fight with it.</summary>
        public const float SideOfHybrid = 0.80f;

        /// <summary>Battle reports we keep; older ones are deleted.</summary>
        public const int BattlesKept = 20;

        // ---- A soldier's Athletics branch, from the weight of his armour and helmet ----

        /// <summary>Up to this weight he is all agility, from the second one on all strength; between them he is some of each.</summary>
        public const float LightArmourKg = 5f, HeavyArmourKg = 22f;

        // ---- A rider's Riding branch, from his weapons ----

        /// <summary>How much of a scout he is: 1 = all scout, 0 = all shock.</summary>
        public const float ScoutWithBow = 1f, ScoutWithThrown = 0.5f, ScoutWithNeither = 0f;

        /// <summary>A rider who shoots but also carries a spear or lance is this much less of a scout.</summary>
        public const float SpearTakesFromScout = 0.25f;

        // ---- Undecided questions of DESIGN.md §13, each with its suggested answer ----

        /// <summary>Question 2. False: only the branch with more picks counts, and nothing while they are level.</summary>
        public static bool MixBranches = true;
        /// <summary>Question 3. False: every soldier is half of each branch, whatever he wears and carries.</summary>
        public static bool SoldiersByGear = true;
        /// <summary>Question 4. False: melee perks that only add damage stay as the game has them, and nobody has a knack.</summary>
        public static bool KnacksForDamage = true;
        /// <summary>Question 6. False: the health at the top of Athletics stays.</summary>
        public static bool TopHealthGoes = true;
        /// <summary>Question 7. The riding skill at which nobody loses control in the saddle any more; the game has 100.</summary>
        public static float SaddleLossEndsAt = 200f;
        /// <summary>Question 9. The game's loss of damage in the saddle at riding 0. The game has 0.2; 0 because its loss of speed already softens the blow.</summary>
        public static float SaddleDamageLoss = 0f;
        /// <summary>Question 10. How much a full shock branch counts for thrown weapons in the saddle; scout always counts in full.</summary>
        public static float ShockForThrown = 1f;

        /// <summary>Question 12. False: Vigor counts in a throw beside the strength branch.</summary>
        public static bool VigorLeavesThrow = true;

        /// <summary>The game's own loss of speed in the saddle at riding 0.</summary>
        public const float SaddleSpeedLoss = 0.3f;

        // ---- What a full branch gives: about as much as 100 points of the skill. Shares; less than 0 = less of it ----

        public const float StrengthGuard = 0.10f, StrengthPush = 0.20f, StrengthHold = 0.20f, StrengthArmourBurden = -0.30f, StrengthDraw = 0.20f, StrengthThrown = 0.10f;
        public const float AgilityGuardSpeed = 0.10f, AgilityRecovery = -0.15f, AgilitySprint = 0.06f, AgilityStep = 0.10f, AgilityBreath = 0.15f, AgilityBreakFree = 0.20f;
        public const float ShockSpeed = 0.08f, ShockCharge = 0.25f, ScoutManoeuvre = 0.12f;
        // StrengthDraw is applied by Gear, which has the same number of its own (StrengthDraws). Keep them equal.
        /// <summary>Of the loss of control in the saddle that is left, for the branch's own weapons.</summary>
        public const float BranchSaddle = -0.50f;

        // ---- What a knack gives ----

        public const float KnackParrySeconds = 0.03f, KnackSweepSeconds = 0.02f;
        public const float KnackGuardSpeed = 0.10f, KnackGuardStrength = 0.10f, KnackGuardBreaking = 0.15f, KnackWindUp = -0.10f, KnackRecovery = -0.20f, KnackBreath = -0.25f;
        public const float KnackEdge = -0.25f, KnackGaps = 0.20f, KnackKnockDown = 0.15f, KnackCloseReach = -0.25f, KnackSaddle = -0.25f;
        /// <summary>Health, as a share, for the knacks that ask for it.</summary>
        public const float HurtBelow = 0.5f, FreshAbove = 0.9f;
        /// <summary>Metres per second that count as running, on foot and on a horse, for the knacks that ask for it.</summary>
        public const float RunningOnFoot = 3.5f, RunningOnHorse = 6f;

        // ---- Learning, an idea: shares of what the same blow teaches when it lands ----

        public const float LearnGuard = 0.25f, LearnParry = 0.5f, LearnSweep = 1f, LearnPush = 0.25f, LearnThrow = 1f;
        /// <summary>The same thing against the same man teaches this much of the time before.</summary>
        public const float LearnAgain = 0.5f;
    }

    /// <summary>One line of Tuning.Jobs. Side: his other weapons. AthleticsPerKg: the least he needs to carry his armour.</summary>
    public sealed class JobRow
    {
        public readonly float Side, Athletics, AthleticsPerKg, Riding, LeastStrength;
        public JobRow(float side, float athletics, float perKg, float riding, float leastStrength) { Side = side; Athletics = athletics; AthleticsPerKg = perKg; Riding = riding; LeastStrength = leastStrength; }
    }
}
