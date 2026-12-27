using OverhaulGear.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulGear
{
    /// <summary>The arms of everyone in the current battle, with their workmanship. Only filled while GearLogic runs.</summary>
    public static class BattleArms
    {
        public static readonly CarriedArms Arms = new CarriedArms();

        /// <summary>Starts following a man's slots. The game tells us at once when it puts something else into one.</summary>
        public static void Follow(int agent, MissionEquipment slots)
        {
            CarriedArms.Man man = Arms.Watch(agent, () => Read(slots));
            slots.OnWeaponSlotUpdated += man.Changed;
        }

        /// <summary>By slot (the game's EquipmentIndex, 0 to 4) and use, both in the game's order.</summary>
        private static PieceStats[][] Read(MissionEquipment slots)
        {
            var all = new PieceStats[(int)EquipmentIndex.NumAllWeaponSlots][];
            for (int slot = 0; slot < all.Length; slot++)
            {
                MissionWeapon piece = slots[slot];
                if (piece.IsEmpty) continue;
                all[slot] = new PieceStats[piece.WeaponsCount];
                for (int usage = 0; usage < all[slot].Length; usage++)
                    all[slot][usage] = Items.Read(piece.Item, piece.ItemModifier, piece.GetWeaponComponentDataForUsage(usage));
            }
            return all;
        }
    }
}
