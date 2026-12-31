// Tuning constants for foot-soldier rider seizing (IRiderDrag) in OverhaulCombat.
// Kept in a dedicated file so rider-drag numbers do not clash with shared Tuning.cs / Choices.cs.
namespace OverhaulCombat
{
    /// <summary>Provisional tuning numbers for pulling a rider off a horse on foot. All values are UNDECIDED until tested in the game.</summary>
    public static class RiderDragTuning
    {
        /// <summary>Middle-to-middle metres from which a footman can seize a rider, and the distance at which the grip tears free.</summary>
        public const float StartReachM = 2.0f, HoldBreakM = 2.6f;

        /// <summary>Minimum cosine of the angle between the footman's look direction and the rider (~50 degrees).</summary>
        public const float FacingMin = 0.65f;

        /// <summary>Horse speed (m/s) above which a rider cannot be seized; matches Damage's Tuning.DragUpTo.</summary>
        public const float MaxHorseSpeed = 1.5f;

        /// <summary>Seconds a brief TooFast reading is tolerated before the grip slips free.</summary>
        public const float TooFastGraceSeconds = 0.25f;

        /// <summary>Longest time (seconds) a single continuous pull can run before releasing automatically.</summary>
        public const float MaxHoldSeconds = 8.0f;

        /// <summary>Seconds after a pull ends before the same man can seize a rider again.</summary>
        public const float CooldownSeconds = 1.0f;

        /// <summary>Longest tick step (seconds) accepted in one update; matches Damage's Tuning.DragLongest.</summary>
        public const float MaxTickSeconds = 0.25f;

        /// <summary>Breath (out of 100) spent per second while pulling, minimum breath to begin, and floor below which the grip fails.</summary>
        public const float BreathPerSecond = 12f, StartBreathMin = 15f, HoldBreathMin = 1f;

        /// <summary>Pull strength for IRiderDrag (0 to 2): 1 = average fresh man, scaled down when winded and up with strength skill.</summary>
        public const float StrengthBase = 1.0f, StrengthTiredFloor = 0.45f, StrengthFromSkill = 0.50f, StrengthMax = 2.0f;

        /// <summary>Maximum foot soldiers allowed to drag the same rider simultaneously.</summary>
        public const int MaxDraggersPerRider = 4;

        /// <summary>Minimum breath share (0 to 1) an AI soldier needs before initiating or joining a rider drag.</summary>
        public const float SoldierMinBreathShare = 0.30f;

        /// <summary>
        /// Seconds of pulling an AI soldier allows for when he judges whether to begin (RiderDrag.PlannedStrength). Raise it when soldiers give up
        /// too many pulls; it depends on BreathPerSecond, MaxHoldSeconds and Damage's DragPerSecond and SeatHalfLife.
        /// </summary>
        public const float SoldierPlansForSeconds = 6.5f;

        /// <summary>Seconds between AI soldier polls for nearby slow/halted riders.</summary>
        public const float SoldierLookEvery = 0.25f;

        /// <summary>Fallback chest armour threshold (when IHitsNeeded is absent) above which a soldier's weapon counts as ineffective against a rider.</summary>
        public const float SoldierWeaponHardArmour = 35f;

        /// <summary>Clean hits needed (from Damage's IHitsNeeded) at or above which a soldier's weapon counts as ineffective against a rider.</summary>
        public const float SoldierHitsIneffective = 8f;

        /// <summary>Seconds that an end-of-drag status line stays visible on the player's HUD.</summary>
        public const float StatusStaysSeconds = 1.5f;
    }
}
