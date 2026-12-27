namespace OverhaulCombat
{
    /// <summary>Who counts as an attacker of a man. Someone who only watches him from the ring doesn't, though the engine calls him his target.</summary>
    public static class Foes
    {
        /// <param name="gap">Middle to middle.</param>
        /// <param name="weaponM">The attacker's weapon.</param>
        /// <param name="swings">He draws back or strikes at him right now.</param>
        /// <param name="means">Battle AI has told him to attack or threaten this man.</param>
        public static bool Counts(float gap, float weaponM, bool swings, bool means) =>
            swings || gap <= StepIn.Reach(weaponM) + Tuning.FoeSpare || means && gap <= Tuning.FoeNear;
    }
}
