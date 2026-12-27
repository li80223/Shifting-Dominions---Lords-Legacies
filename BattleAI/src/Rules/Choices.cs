namespace OverhaulBattleAI.Rules
{
    /// <summary>Which weapon attacks in a hold a soldier tries.</summary>
    public enum HoldArms
    {
        /// <summary>Whatever he holds, as long as it does enough up close to be worth losing it.</summary>
        WhenWorthIt,
        /// <summary>Always, however long the weapon is.</summary>
        Always
    }

    /// <summary>Careful in a charge: never, only below <see cref="Tuning.IndividualsBelow"/> men on his own side, or always.</summary>
    public enum InCharge { Never, SmallFights, Always }

    /// <summary>
    /// Design questions that only the user can settle, each set to the answer we suggest. UNDECIDED: see "Options" in DESIGN.md.
    /// </summary>
    public static class Choices
    {
        /// <summary>The master switch of the only part that acts in the game. Off = the game moves everyone, and we only watch.</summary>
        public static bool CarefulSoldiers = true;
        /// <summary>
        /// Only when a charge makes men reckless (<see cref="CareInCharge"/>): whether they still don't press into a friend's back.
        /// </summary>
        public static bool SpacingInCharge = true;
        /// <summary>What makes men near an enemy walk. Home shows both in one battle.</summary>
        public static WalksBy WalksBy = WalksBy.Input;
        /// <summary>
        /// Whether soldiers near an enemy get their opponents from <see cref="Pairing"/>, or fight whomever the game picks. Home shows both.
        /// The user, 2026-12-26: pairing is a separate algorithm, and who has no opponent helps a friend if his place allows it.
        /// </summary>
        public static bool PairsMen = true;
        /// <summary>
        /// Our assumption, agreed with Combat: only one man at a time bursts at an enemy, the second threatens and takes over. False: two may
        /// burst at once.
        /// </summary>
        public static bool OneBurstAtATime = true;
        /// <summary>
        /// UNDECIDED, our suggestion with timed blocks: only one man strikes at an enemy at a time. The next one keeps out of reach, where he
        /// doesn't count as an attacker, and strikes once when the enemy stands open. False: he threatens from near.
        /// </summary>
        public static bool OneStriker = true;
        /// <summary>
        /// UNDECIDED, our suggestion with timed blocks: several men on one who is alone stay in front of him, and nobody sets off from his side or
        /// back. Only on small sides and out of close order: in a formation or a big battle an open flank is still an open flank.
        /// </summary>
        public static bool KeepsInFront = true;
        /// <summary>
        /// Decided by the user on 2026-12-26: always, in every battle. A charge only brings men to the enemy; close to him they fight carefully.
        /// This replaces the decision of 2026-12-25 that a charge overrides caution. Home still shows the old way, to compare.
        /// </summary>
        public const InCharge CareInChargeDecided = InCharge.Always;
        public static InCharge CareInCharge = CareInChargeDecided;
        /// <summary>UNDECIDED. Soldiers fight by the player's full lock-on rules. Nothing is built for it, so it has no effect yet.</summary>
        public static bool SoldiersLockOn = false;
        /// <summary>UNDECIDED. A unit obeys a direct order even when something tempts it. False: raw units can break out of that too.</summary>
        public static bool DirectOrdersHold = true;
        /// <summary>UNDECIDED. A commander knows his own culture's ways one step of Tactics earlier.</summary>
        public static bool CultureTeaches = true;
        /// <summary>UNDECIDED. Archers may shoot into a fight their friends are in, when many friends would be hit.</summary>
        public static bool Ruthless = false;
        /// <summary>UNDECIDED. Units that broke can come back.</summary>
        public static bool Rallying = true;
        /// <summary>UNDECIDED.</summary>
        public static HoldArms HoldAttacks = HoldArms.WhenWorthIt;
    }
}
