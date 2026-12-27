using System;

namespace OverhaulGear.Rules
{
    /// <summary>Kinds of arms that can stand in for each other in a unit. Order matters: Tuning and saves use it. Add new ones at the end.</summary>
    public enum WeaponFamily { Dagger, Sword, GreatSword, Axe, GreatAxe, Mace, GreatHammer, Spear, Thrown, Bow, Crossbow, Sling, Shield }

    /// <summary>How well this one piece was made. Same order as the game's ItemQuality; Common is a piece without a modifier.</summary>
    public enum Workmanship { Poor, Inferior, Common, Fine, Masterwork, Legendary }

    /// <summary>What the game's item says about a weapon.</summary>
    public struct ItemFacts
    {
        public WeaponFamily Family;
        public float WeightKg, LengthM;
        /// <summary>From the hand to the point where the weapon balances, in metres.</summary>
        public float CentreOfMassM;
        /// <summary>1 to 6; 0 for tools and toys.</summary>
        public int Tier;
        public Workmanship Made;
    }

    /// <summary>
    /// The four numbers the user asked for, for one use of one piece: a weapon, a shield or ammunition.
    /// Condition is separate: it changes, these don't.
    /// </summary>
    public readonly struct PieceStats
    {
        public readonly float WeightKg, LengthM;
        /// <summary>0 = all the weight in the hand, 1 = all of it at the tip.</summary>
        public readonly float Balance;
        /// <summary>0 = crude, 1 = the best plain work. Workmanship can take a single piece below 0 or above 1.</summary>
        public readonly float Quality;

        public PieceStats(float weightKg, float lengthM, float balance, float quality)
        {
            WeightKg = weightKg; LengthM = lengthM; Balance = balance; Quality = quality;
        }

        /// <summary>
        /// Weight, length and balance are worked out exactly as Damage does today, so nothing jumps when Gear takes over.
        /// Workmanship moves quality and nothing else, by its full step on every tier: a piece minus the plain one is its workmanship.
        /// </summary>
        public static PieceStats From(ItemFacts item)
        {
            float balance = item.LengthM > 0f ? Clamp(item.CentreOfMassM / item.LengthM, 0f, 1f) : 0.5f;
            float quality = Clamp(item.Tier, 0, Tuning.TopTier) / Tuning.TopTier + Tuning.WorkmanshipBonus[(int)item.Made];
            return new PieceStats(item.WeightKg, item.LengthM, balance, quality);
        }

        internal static float Clamp(float value, float least, float most) => Math.Max(least, Math.Min(most, value));
    }

    /// <summary>The same, with the kind of weapon, which wear and spares depend on.</summary>
    public readonly struct WeaponStats
    {
        public readonly WeaponFamily Family;
        public readonly PieceStats Piece;
        public float WeightKg => Piece.WeightKg;
        public float LengthM => Piece.LengthM;
        public float Balance => Piece.Balance;
        public float Quality => Piece.Quality;

        public WeaponStats(WeaponFamily family, PieceStats piece) { Family = family; Piece = piece; }

        public static WeaponStats From(ItemFacts item) => new WeaponStats(item.Family, PieceStats.From(item));
    }
}
