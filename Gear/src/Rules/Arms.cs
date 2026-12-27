using System;
using System.Collections.Generic;

namespace OverhaulGear.Rules
{
    /// <summary>
    /// The kinds of arms a unit counts. Finer than WeaponFamily, which wear uses: spears are told apart by hands, thrown arms by what they are.
    /// Saves use the names; add new ones at the end.
    /// </summary>
    public enum ArmKind { Dagger, Sword, GreatSword, Axe, Mace, GreatAxe, GreatHammer, Spear, LongSpear, Polearm, Javelin, ThrowingAxe, ThrowingKnife, Sling, Bow, Crossbow, Shield }

    /// <summary>Kinds that can stand in for each other: the same skill and the same hands. Daggers and slings only by their own kind.</summary>
    public enum ArmGroup { Daggers, Swords, GreatSwords, OneHandedBlunt, TwoHandedBlunt, OneHandedSpears, TwoHandedSpears, Thrown, Slings, Bows, Crossbows, Shields }

    /// <summary>One use of a weapon, in the words of the game's weapon classes.</summary>
    public struct ArmUse
    {
        /// <summary>The game's weapon class, for example "TwoHandedPolearm".</summary>
        public string Class;
        public bool TwoHanded, SwingCuts;
    }

    public static class Arms
    {
        public static readonly ArmKind[] All = (ArmKind[])Enum.GetValues(typeof(ArmKind));

        public static ArmGroup GroupOf(ArmKind kind)
        {
            switch (kind)
            {
                case ArmKind.Dagger: return ArmGroup.Daggers;
                case ArmKind.Sword: return ArmGroup.Swords;
                case ArmKind.GreatSword: return ArmGroup.GreatSwords;
                case ArmKind.Axe: case ArmKind.Mace: return ArmGroup.OneHandedBlunt;
                case ArmKind.GreatAxe: case ArmKind.GreatHammer: return ArmGroup.TwoHandedBlunt;
                case ArmKind.Spear: return ArmGroup.OneHandedSpears;
                case ArmKind.LongSpear: case ArmKind.Polearm: return ArmGroup.TwoHandedSpears;
                case ArmKind.Javelin: case ArmKind.ThrowingAxe: case ArmKind.ThrowingKnife: return ArmGroup.Thrown;
                case ArmKind.Sling: return ArmGroup.Slings;
                case ArmKind.Bow: return ArmGroup.Bows;
                case ArmKind.Crossbow: return ArmGroup.Crossbows;
                default: return ArmGroup.Shields;
            }
        }

        public static bool CanStandIn(ArmKind spare, ArmKind wanted) => GroupOf(spare) == GroupOf(wanted);

        /// <summary>
        /// What a weapon counts as. Its first use says what it is for, but one that can be thrown is thrown, and one that has a use in one
        /// hand counts as one-handed, because it goes with a shield. Not so glaives and their like: the game lets them be held in one hand, but
        /// a polearm that cuts is a two-handed weapon. False for ammunition, stones and siege engines.
        /// </summary>
        public static bool TryKind(IReadOnlyList<ArmUse> uses, out ArmKind kind)
        {
            kind = default;
            if (uses == null || uses.Count == 0) return false;
            foreach (ArmUse use in uses)
                switch (use.Class)
                {
                    case "Javelin": kind = ArmKind.Javelin; return true;
                    case "ThrowingAxe": kind = ArmKind.ThrowingAxe; return true;
                    case "ThrowingKnife": kind = ArmKind.ThrowingKnife; return true;
                }
            bool oneHand = false, cuts = false;
            foreach (ArmUse use in uses) { oneHand |= !use.TwoHanded; cuts |= use.SwingCuts; }
            switch (uses[0].Class)
            {
                case "Dagger": kind = ArmKind.Dagger; return true;
                case "OneHandedSword": case "TwoHandedSword": kind = oneHand ? ArmKind.Sword : ArmKind.GreatSword; return true;
                case "OneHandedAxe": case "TwoHandedAxe": kind = oneHand ? ArmKind.Axe : ArmKind.GreatAxe; return true;
                case "Mace": case "Pick": case "TwoHandedMace": kind = oneHand ? ArmKind.Mace : ArmKind.GreatHammer; return true;
                case "OneHandedPolearm": case "TwoHandedPolearm": case "LowGripPolearm": kind = cuts ? ArmKind.Polearm : oneHand ? ArmKind.Spear : ArmKind.LongSpear; return true;
                case "Bow": kind = ArmKind.Bow; return true;
                case "Crossbow": kind = ArmKind.Crossbow; return true;
                case "Sling": kind = ArmKind.Sling; return true;
                case "SmallShield": case "LargeShield": kind = ArmKind.Shield; return true;
                default: return false;
            }
        }
    }

    /// <summary>A number of arms by kind and tier: loot, a delivery, or what a troop type carries per man.</summary>
    public sealed class ArmPile
    {
        private readonly int[,] _count = new int[Arms.All.Length, Tuning.TopTier];

        public int this[ArmKind kind, int tier] => _count[(int)kind, Index(tier)];

        public int Total { get { int n = 0; foreach (int c in _count) n += c; return n; } }

        public int Of(ArmKind kind) { int n = 0; for (int t = 1; t <= Tuning.TopTier; t++) n += this[kind, t]; return n; }

        public void Add(ArmKind kind, int tier, int count) => _count[(int)kind, Index(tier)] += Math.Max(0, count);

        /// <summary>Takes up to so many; returns how many there really were.</summary>
        public int Take(ArmKind kind, int tier, int count)
        {
            int taken = Math.Max(0, Math.Min(count, this[kind, tier]));
            _count[(int)kind, Index(tier)] -= taken;
            return taken;
        }

        /// <summary>0 for an empty pile.</summary>
        public float AverageTier { get { int n = 0, sum = 0; foreach (ArmKind k in Arms.All) for (int t = 1; t <= Tuning.TopTier; t++) { n += this[k, t]; sum += this[k, t] * t; } return n == 0 ? 0f : (float)sum / n; } }

        /// <summary>Tiers outside 1 to 6 count as the nearest: a tool is a tier 1 weapon.</summary>
        internal static int Index(int tier) => Math.Max(1, Math.Min(Tuning.TopTier, tier)) - 1;
    }
}
