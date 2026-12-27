using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace OverhaulDamage
{
    /// <summary>What one troop does to another by our rules, from their equipment alone. Worked out once, in the background, and kept. Any thread.</summary>
    public static class TroopBook
    {
        private static TroopFigureBook _book = new TroopFigureBook(KitsOf);

        /// <summary>For a new game: its troops can be others under the same ids.</summary>
        internal static void Clear() { _book.Close(); _book = new TroopFigureBook(KitsOf); }

        /// <summary>False when a troop is unknown, the striker has no such weapon, or the figures aren't ready yet: ask again later.</summary>
        public static bool TryGet(string striker, string struck, bool shot, out TroopFigures figures)
        {
            figures = default;
            try
            {
                TroopFigureBook book = _book;
                bool known = book.TryGet(striker, struck, shot, out figures);
                // Messages belong on the thread that asks, not in the background.
                if (book.TakeError() is Exception e) HitLog.Error(e);
                return known;
            }
            catch (Exception e) { HitLog.Error(e); return false; }
        }

        private static List<TroopKit> KitsOf(string id)
        {
            BasicCharacterObject troop = MBObjectManager.Instance?.GetObject<BasicCharacterObject>(id);
            // Only the skill with his weapon and his athletics count; perks and leaders belong to a battle.
            return troop?.BattleEquipments?.Select(worn => Kit(worn, usage => troop.GetSkillValue(usage.RelevantSkill), troop.GetSkillValue(DefaultSkills.Athletics))).ToList();
        }

        public static TroopKit Kit(Equipment worn, Func<WeaponComponentData, int> skill, int athletics)
        {
            // The game's own rise of resistance with skill, as far as it is known without a man on the field.
            var kit = new TroopKit { Toughness = Math.Max(Tuning.LeastToughness, Math.Min(Tuning.MostToughness, (0.4f + 0.3f * athletics / Tuning.FullSkill) / Tuning.AverageResistance)) };
            Soldier.Dress(worn, kit.Armour, new float[7]);
            for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            {
                EquipmentElement element = worn[slot];
                WeaponComponentData usage = element.Item?.PrimaryWeapon;
                if (usage == null || usage.IsShield || usage.IsAmmo) continue;
                float hand = Math.Max(0f, Math.Min(1f, skill(usage) / Tuning.FullSkill));
                if (usage.IsRangedWeapon) Shot(kit, worn, element, usage, hand, skill(usage));
                else if (usage.IsMeleeWeapon) Blows(kit, element, usage, hand);
            }
            return kit;
        }

        /// <summary>Every weapon he carries is used equally often; one that cuts and stabs cuts twice for each stab.</summary>
        private static void Blows(TroopKit kit, EquipmentElement element, WeaponComponentData usage, float skill)
        {
            Weapon weapon = Weapons.Of(element.Item, usage, 0, -1, -1);
            Workmanship made = Weapons.Made(element.ItemModifier);
            bool swings = Weapons.Swings(usage), stabs = Weapons.Stabs(usage);
            if (!swings && !stabs) return;
            for (int i = 0; i < 3; i++)
            {
                kit.Hand.Add(swings && (i < 2 || !stabs) ? Weapons.Swing(weapon, usage, made, skill, Tuning.TroopSwingAt) : Weapons.Stab(weapon, usage, made, skill));
            }
        }

        private static void Shot(TroopKit kit, Equipment worn, EquipmentElement element, WeaponComponentData usage, float skill, float points)
        {
            EquipmentElement flies = element;
            WeaponComponentData head = usage;
            float damage = element.GetModifiedMissileDamageForUsage(0);
            if (!usage.IsConsumable)
            {
                // A bow without arrows shoots nothing.
                bool found = false;
                for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots && !found; slot++)
                {
                    WeaponComponentData other = worn[slot].Item?.PrimaryWeapon;
                    if (other == null || other.WeaponClass != usage.AmmoClass) continue;
                    found = true; flies = worn[slot]; head = other; damage += flies.GetModifiedMissileDamageForUsage(0);
                }
                if (!found) return;
                // In a battle the slower arrow does this. The game's flat rise with skill was never in these figures.
                if (Hooks.RangedPace?.Invoke(-1, element.Item.StringId, 0, points) is ShotSpeeds speeds) damage *= speeds.Energy;
            }
            // A throwing axe cuts: the game reads its swing for that.
            DamageTypes type = head.WeaponClass == WeaponClass.ThrowingAxe ? head.SwingDamageType : head.ThrustDamageType;
            if (type == DamageTypes.Invalid || damage <= 0f) return;
            Weapon weapon = Weapons.Of(flies.Item, head, 0, -1, -1);
            var kind = (DamageKind)(int)type;
            var shot = new Strike { Kind = kind, EnergyJ = damage * Tuning.JoulesPerMissileDamage, MassKg = weapon.WeightKg, Sharpness = kind == DamageKind.Blunt ? 0f : 0.5f + 0.5f * weapon.Condition, Skill = skill };
            // As in a battle: see HitInput.
            kit.Shots.Add(Hooks.Arrow?.Invoke(flies.Item.StringId) is ArrowPoint point ? shot.With(point) : shot);
        }
    }
}
