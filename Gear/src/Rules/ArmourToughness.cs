using System;

namespace OverhaulGear.Rules
{
    /// <summary>How a piece gives way. Same order as in the contracts.</summary>
    public enum ArmourFails { Cuts, RingsTorn, PlatesLost, Dents }

    /// <summary>What one spot takes of one kind of force.</summary>
    public readonly struct ArmourLimit
    {
        /// <summary>Joules that leave no mark, however often.</summary>
        public readonly float StartsAtJ;
        /// <summary>Joules above that, all blows together, until the spot is ruined. Infinity = never.</summary>
        public readonly float TakesJ;

        public ArmourLimit(float startsAtJ, float takesJ) { StartsAtJ = startsAtJ; TakesJ = takesJ; }

        public ArmourLimit Times(float factor) => new ArmourLimit(StartsAtJ * factor, float.IsInfinity(TakesJ) ? TakesJ : TakesJ * factor);

        /// <summary>Condition lost to one blow; 1 = all of it.</summary>
        public float Loss(float forceJ) => forceJ > StartsAtJ && TakesJ > 0f ? Math.Min(1f, (forceJ - StartsAtJ) / TakesJ) : 0f;
    }

    /// <summary>
    /// How much one spot of a piece of armour takes. Fixed figures, asked for once: the hit itself and the condition are Damage's.
    /// A blow has the joules of its edge or its point, and besides them those of the blow behind it, which Blunt takes.
    /// </summary>
    public readonly struct ArmourToughness
    {
        public readonly ArmourLimit Edge, Point, Blunt;
        public readonly ArmourFails Fails;
        /// <summary>Share of its protection that a ruined spot keeps.</summary>
        public readonly float Keeps;

        private ArmourToughness(ArmourLimit edge, ArmourLimit point, ArmourLimit blunt, ArmourFails fails, float keeps)
        {
            Edge = edge; Point = point; Blunt = blunt; Fails = fails; Keeps = keeps;
        }

        /// <param name="points">The plain item's armour points on this spot, without its workmanship.</param>
        /// <param name="best">Its points where it protects best, which its weight is held against.</param>
        /// <param name="where">Helmet, BodyArmour, Shoulders, Gloves or Boots.</param>
        public static ArmourToughness Of(ArmourMade made, Worn where, float points, float best, float weightKg, Workmanship work)
        {
            ArmourToughness perPoint = Tuning.ArmourTakes[(int)made];
            float factor = Math.Max(0f, points) * Solid(where, best, weightKg) * (1f + Tuning.WorkmanshipBonus[(int)work]);
            return new ArmourToughness(perPoint.Edge.Times(factor), perPoint.Point.Times(factor), perPoint.Blunt.Times(factor), perPoint.Fails, perPoint.Keeps);
        }

        /// <summary>
        /// Points already rise with weight and tier, so weight only tells whether a piece is heavy or light for its points: 1 = as usual.
        /// </summary>
        public static float Solid(Worn where, float best, float weightKg)
        {
            float usual = Tuning.UsualKgPerPoint[(int)where];
            return weightKg > 0f && best > 0f && usual > 0f ? PieceStats.Clamp((float)Math.Sqrt(weightKg / best / usual), Tuning.FlimsyArmour, Tuning.StoutArmour) : 1f;
        }

        /// <summary>One line of the table in Tuning, for one armour point.</summary>
        internal static ArmourToughness PerPoint(ArmourFails fails, float keeps, float edgeFrom, float edgeTakes, float pointFrom, float pointTakes, float bluntFrom, float bluntTakes) =>
            new ArmourToughness(new ArmourLimit(edgeFrom, edgeTakes), new ArmourLimit(pointFrom, pointTakes), new ArmourLimit(bluntFrom, bluntTakes), fails, keeps);
    }
}
