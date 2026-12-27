using OverhaulGear.Rules;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace OverhaulGear
{
    /// <summary>Reads a weapon's stats from the game's items.</summary>
    public static class Items
    {
        /// <summary>A plain piece, as new. usage counts the item's uses in the game's order, from 0. False when there is no such item or use.</summary>
        public static bool TryPlain(string itemId, int usage, out PieceStats stats) =>
            TryPlain(Find(itemId), usage, out stats);

        public static bool TryPlain(ItemObject item, int usage, out PieceStats stats)
        {
            stats = default;
            var uses = item?.Weapons;
            if (uses == null || usage < 0 || usage >= uses.Count) return false;
            stats = Read(item, null, uses[usage]);
            return true;
        }

        /// <summary>One use of one piece; no modifier means plain work. Every weapon, shield and kind of ammunition has an answer.</summary>
        public static PieceStats Read(ItemObject item, ItemModifier modifier, WeaponComponentData usage) => PieceStats.From(Facts(item, modifier, usage));

        private static ItemFacts Facts(ItemObject item, ItemModifier modifier, WeaponComponentData usage) => new ItemFacts
        {
            WeightKg = item.Weight,
            LengthM = usage.GetRealWeaponLength(),
            CentreOfMassM = usage.CenterOfMass,
            Tier = (int)item.Tier + 1, // the game counts its tiers from 0
            Made = (Workmanship)(int)(modifier?.ItemQuality ?? ItemQuality.Common),
        };

        /// <summary>False for ammunition, banners, siege engines' stones and anything that isn't a weapon or shield.</summary>
        public static bool TryRead(EquipmentElement piece, WeaponComponentData usage, out WeaponStats stats)
        {
            stats = default;
            if (piece.Item == null || usage == null || !TryFamily(usage.WeaponClass, out WeaponFamily family)) return false;
            stats = new WeaponStats(family, Read(piece.Item, piece.ItemModifier, usage));
            return true;
        }

        /// <summary>A bow or crossbow by the item's id. False for anything else, slings too.</summary>
        public static bool TryRanged(string itemId, int usage, out RangedStats stats) => TryRanged(Find(itemId), usage, out stats);

        public static bool TryRanged(ItemObject item, int usage, out RangedStats stats)
        {
            stats = default;
            var uses = item?.Weapons;
            if (uses == null || usage < 0 || usage >= uses.Count || uses[usage].WeaponClass != WeaponClass.Bow && uses[usage].WeaponClass != WeaponClass.Crossbow) return false;
            stats = Ranged(uses[usage]);
            return true;
        }

        /// <summary>The kind of an arrow or bolt. False for anything else.</summary>
        public static bool TryArrow(string itemId, out ArrowKind kind) => TryArrow(Find(itemId), out kind);

        public static bool TryArrow(ItemObject item, out ArrowKind kind)
        {
            kind = default;
            WeaponComponentData arrow = item?.PrimaryWeapon;
            if (arrow == null || arrow.WeaponClass != WeaponClass.Arrow && arrow.WeaponClass != WeaponClass.Bolt) return false;
            // By id only: the names are translated.
            kind = ArrowHead.KindOf(item.StringId, null, arrow.ThrustDamageType == DamageTypes.Blunt);
            return true;
        }

        internal static ItemObject Find(string itemId) => string.IsNullOrEmpty(itemId) ? null : MBObjectManager.Instance?.GetObject<ItemObject>(itemId);

        /// <summary>Draw weight and the rest, for a bow or crossbow. Nothing sensible for other weapons.</summary>
        public static RangedStats Ranged(WeaponComponentData usage) => RangedStats.From(new RangedFacts
        {
            Crossbow = usage.WeaponClass == WeaponClass.Crossbow,
            // The game's names for the ways to hold them: a longbow, a light crossbow, and the light one's quick cousin.
            LongPull = usage.ItemUsage == "long_bow" || usage.ItemUsage == "crossbow_light" || usage.ItemUsage == "crossbow_fast",
            Damage = usage.ThrustDamage,
            NoReloadMounted = (usage.WeaponFlags & WeaponFlags.CantReloadOnHorseback) != 0,
        });

        /// <summary>What the whole weapon counts as in a unit's stock. False for ammunition, banners and anything that isn't a weapon or shield.</summary>
        public static bool TryArm(ItemObject item, out ArmKind kind)
        {
            var uses = new System.Collections.Generic.List<ArmUse>();
            if (item?.Weapons != null)
                foreach (WeaponComponentData use in item.Weapons)
                    uses.Add(new ArmUse { Class = use.WeaponClass.ToString(), TwoHanded = (use.WeaponFlags & WeaponFlags.NotUsableWithOneHand) != 0, SwingCuts = use.SwingDamage > 0 && use.SwingDamageType == DamageTypes.Cut });
            return Arms.TryKind(uses, out kind);
        }

        public static bool TryFamily(WeaponClass kind, out WeaponFamily family)
        {
            switch (kind)
            {
                case WeaponClass.Dagger: family = WeaponFamily.Dagger; return true;
                case WeaponClass.OneHandedSword: family = WeaponFamily.Sword; return true;
                case WeaponClass.TwoHandedSword: family = WeaponFamily.GreatSword; return true;
                case WeaponClass.OneHandedAxe: family = WeaponFamily.Axe; return true;
                case WeaponClass.TwoHandedAxe: family = WeaponFamily.GreatAxe; return true;
                case WeaponClass.Mace: case WeaponClass.Pick: family = WeaponFamily.Mace; return true;
                case WeaponClass.TwoHandedMace: family = WeaponFamily.GreatHammer; return true;
                case WeaponClass.OneHandedPolearm: case WeaponClass.TwoHandedPolearm: case WeaponClass.LowGripPolearm: family = WeaponFamily.Spear; return true;
                case WeaponClass.ThrowingAxe: case WeaponClass.ThrowingKnife: case WeaponClass.Javelin: family = WeaponFamily.Thrown; return true;
                case WeaponClass.Bow: family = WeaponFamily.Bow; return true;
                case WeaponClass.Crossbow: family = WeaponFamily.Crossbow; return true;
                case WeaponClass.Sling: family = WeaponFamily.Sling; return true;
                case WeaponClass.SmallShield: case WeaponClass.LargeShield: family = WeaponFamily.Shield; return true;
                default: family = default; return false;
            }
        }
    }
}
