using System;

namespace OverhaulDamage.Rules
{
    /// <summary>The game's numbers for how far shots stray.</summary>
    public struct AimStats
    {
        public float Inaccuracy, MovingPenalty, UnsteadyPenalty, TurningPenalty;
    }

    /// <summary>
    /// Damage's half of archery: puts Combat's spread on the game's numbers. Combat's figure has skill, draw weight, riding and
    /// wounds in it, so none of them may be counted again here.
    /// </summary>
    public static class Archery
    {
        /// <summary>
        /// Combat's figure in radians as far as we believe it; null when it has none, and the game's own aim stands. It is asked for each time and never
        /// remembered here: Combat works out a wound, a new weapon or exhaustion a moment after we hear of it.
        /// </summary>
        public static float? Believed(float? told) => told >= 0f && !float.IsInfinity(told.Value) ? Math.Min(Tuning.MostSpread, told.Value) : (float?)null;

        public static float InaccuracyFor(float spread) => spread * Tuning.InaccuracyPerRadian;

        /// <summary>What the game puts on top of its own plain figure: perks, banners, the sea.</summary>
        public static float Extras(float plain, float withExtras) =>
            plain > 0f && withExtras > 0f ? Math.Max(Tuning.LeastAimExtras, Math.Min(Tuning.MostAimExtras, withExtras / plain)) : 1f;

        /// <param name="visibleAim">The player, whose own aim already moves: his arrow flies where it points, so everything hidden goes.</param>
        public static AimStats Settle(in AimStats game, float spread, float extras, bool visibleAim) => new AimStats
        {
            Inaccuracy = visibleAim ? 0f : InaccuracyFor(spread) * extras,
            MovingPenalty = visibleAim ? 0f : game.MovingPenalty,
            UnsteadyPenalty = 0f,
            TurningPenalty = 0f
        };
    }

    /// <summary>
    /// What a bow or crossbow in this man's hands does to the game's own speeds. Factors; 1 = the game as it is. Mirrors IRangedPace in the contracts.
    /// </summary>
    public readonly struct ShotSpeeds
    {
        public readonly float Arrow, Draw, Reload;
        public ShotSpeeds(float arrow, float draw, float reload) { Arrow = Sound(arrow); Draw = Sound(draw); Reload = Sound(reload); }

        /// <summary>A shot's energy goes with the square of its speed. In a battle the game does this itself, so it is only for hits we work out without one.</summary>
        public float Energy => Arrow * Arrow;

        /// <summary>The engine must never be given a nonsensical speed.</summary>
        private static float Sound(float value) => value > 0f && !float.IsInfinity(value) ? value : 1f;
    }
}
