using System;

namespace OverhaulDamage.Rules
{
    /// <summary>How a piece gives way. Same order as ArmourFailure in the contract proposed to Gear.</summary>
    public enum ArmourFailure { Cuts, RingsTorn, PlatesLost, Dents }

    /// <summary>What one kind of force does to a spot: joules that do nothing, and joules above them, added up, that ruin it.</summary>
    public readonly struct ArmourLimit
    {
        public readonly float StartsAtJ, TakesJ;
        public ArmourLimit(float startsAtJ, float takesJ) { StartsAtJ = startsAtJ; TakesJ = takesJ; }

        /// <summary>Share of the spot this force ruins: 0 = none of it. Without an upper limit.</summary>
        public float Loss(float force) => TakesJ > 0f && force > StartsAtJ ? (force - StartsAtJ) / TakesJ : 0f;
    }

    /// <summary>What one spot of one piece can take. From Gear, or by material from Tuning.</summary>
    public readonly struct ArmourToughness
    {
        public readonly ArmourLimit Edge, Point, Blunt;
        public readonly ArmourFailure Fails;
        /// <summary>Share of its protection a ruined spot keeps.</summary>
        public readonly float Keeps;

        public ArmourToughness(ArmourLimit edge, ArmourLimit point, ArmourLimit blunt, ArmourFailure fails, float keeps)
        {
            Edge = edge; Point = point; Blunt = blunt; Fails = fails; Keeps = Math.Max(0f, Math.Min(1f, keeps));
        }

        /// <summary>Damage's own figures, for when Gear says nothing.</summary>
        public static ArmourToughness Of(ArmourMaterial material, float value)
        {
            int m = (int)material;
            ArmourLimit Limit(float[] starts, float[] takes) => new ArmourLimit(starts[m] * value, takes[m] * value);
            return new ArmourToughness(Limit(Tuning.EdgeStartsAt, Tuning.EdgeTakes), Limit(Tuning.PointStartsAt, Tuning.PointTakes), Limit(Tuning.BluntStartsAt, Tuning.BluntTakes),
                Tuning.FailsBy[m], Tuning.KeepsRuined[m]);
        }
    }

    /// <summary>The one place that says what a blow does to armour. Changes nothing.</summary>
    public static class ArmourWear
    {
        /// <param name="piece">The spot that is hit.</param>
        /// <param name="edge">Joules at the edge or point as it reaches the piece; 0 for a blunt weapon, and when an outer piece has stopped it.</param>
        /// <param name="resist">Joules the piece asks for before the edge or point is through.</param>
        /// <param name="blow">Joules of the blow behind it as it reaches the piece.</param>
        /// <returns>What to add to its Wear.</returns>
        public static float From(ArmourPiece piece, DamageKind kind, float edge, float resist, float blow)
        {
            if (Tuning.OldWear)
            {
                float share = resist <= 0f ? 1f : Math.Min(1f, edge / resist);
                return kind == DamageKind.Blunt || edge <= 0f || share < Tuning.WearThreshold ? 0f : share * (kind == DamageKind.Cut ? Tuning.CutWear : Tuning.PierceWear)[(int)piece.Outside];
            }
            ArmourToughness takes = piece.Toughness;
            // An edge or point and the weight behind it each do their own harm: a heavy axe cuts scales and breaks them.
            return (kind == DamageKind.Cut ? takes.Edge.Loss(edge) : kind == DamageKind.Pierce ? takes.Point.Loss(edge) : 0f) + takes.Blunt.Loss(blow);
        }
    }
}
