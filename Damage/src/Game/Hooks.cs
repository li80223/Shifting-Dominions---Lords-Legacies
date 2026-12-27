using System;
using OverhaulDamage.Rules;

namespace OverhaulDamage
{
    /// <summary>
    /// Where other modules' information comes in. Empty unless OverhaulDamage.Contracts.dll fills them, so this library never
    /// needs the contracts library.
    /// </summary>
    public static class Hooks
    {
        /// <summary>Attacker index, victim index: how the hit was met, or null when nobody knows.</summary>
        public static Func<int, int, Defence?> Defence;
        /// <summary>Attacker index, victim index: the attack's load divided by the guard's strength, or null when nobody knows.</summary>
        public static Func<int, int, float?> Strain;
        /// <summary>Attacker index: share of its force his released blow has, 0 to 1, or null when nobody knows. For swings and stabs by hand.</summary>
        public static Func<int, float?> BlowStrength;
        /// <summary>Victim index: how open he is to a blow at this moment, 0 = ready and 1 = wholly open, or null when nobody knows.</summary>
        public static Func<int, float?> Open;
        /// <summary>Soldier index: whether another man has hold of him, or he of another. Null or false when nobody knows. Main thread only.</summary>
        public static Func<int, bool> InHold;
        /// <summary>Soldier index: whether he can choose to get up early. Null or false: the old times on the ground. Main thread only.</summary>
        public static Func<int, bool> FallenChoices;
        /// <summary>Soldier index: what sprinting and breath do to him, or null when nothing. Called from several threads.</summary>
        public static Func<int, Pace?> Pace;
        /// <summary>
        /// Item id, which of its uses, who holds it and in which slot (both -1 when it has left his hands): its physical stats, or
        /// null to work them out from the item. Called from several threads.
        /// </summary>
        public static Func<string, int, int, int, Weapon?> WeaponStats;
        /// <summary>Armour item id: what the piece is really made of, or null to go by how the game files it. Called from several threads.</summary>
        public static Func<string, ArmourMaterial?> Material;
        /// <summary>
        /// Soldier index (-1 for a troop's figures), equipment index, item id, spot: what this piece takes there before it is ruined, and its condition
        /// now (1 = as new, 0 = ruined), or null to go by its material and as new. Called from several threads.
        /// </summary>
        public static Func<int, int, string, BodyPart, (ArmourToughness toughness, float condition)?> Toughness;
        /// <summary>Item id of an arrow or bolt: what its head does, or null for a plain one and anything else. Called from several threads.</summary>
        public static Func<string, ArrowPoint?> Arrow;
        /// <summary>
        /// Soldier index (-1 for a troop's figures, where no man is meant), item id of a bow or crossbow, which of its uses, and his skill with
        /// it in the game's points: what it does to the game's speeds in his hands, or null when nobody knows. His strength is looked up behind
        /// this, anew each time. Called from several threads.
        /// </summary>
        public static Func<int, string, int, float, ShotSpeeds?> RangedPace;
        /// <summary>Soldier index: how far his shots stray in radians, or null for the game's own aim. Called from several threads.</summary>
        public static Func<int, float?> Aim;
    }

    /// <summary>Multipliers for one soldier; 1 = unchanged. Mirrors CombatPace in the contracts.</summary>
    public readonly struct Pace
    {
        public readonly float Move, Swing, Guard;

        public Pace(float move, float swing, float guard) { Move = Sound(move); Swing = Sound(swing); Guard = Sound(guard); }

        /// <summary>The engine must never be given a nonsensical speed.</summary>
        private static float Sound(float value) => value > 0f && !float.IsInfinity(value) ? value : 1f;
    }
}
