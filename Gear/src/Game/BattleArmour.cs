using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;
using TaleWorlds.Core;

namespace OverhaulGear
{
    /// <summary>The armour everyone in the current battle came with. Only filled while GearLogic runs; may be asked from any thread.</summary>
    public static class BattleArmour
    {
        /// <summary>Where a piece protects. Same order as in the contracts and as Damage's body parts.</summary>
        public enum Spot { Head, Neck, Chest, Abdomen, Shoulders, Arms, Legs }

        private static readonly ConcurrentDictionary<int, EquipmentElement[]> Men = new ConcurrentDictionary<int, EquipmentElement[]>();
        /// <summary>For men whose armour isn't whole: condition by slot, from the helmet on, and by spot. A slot without an entry is whole.</summary>
        private static readonly ConcurrentDictionary<int, float[][]> Starts = new ConcurrentDictionary<int, float[][]>();
        private const int First = (int)EquipmentIndex.Head, Last = (int)EquipmentIndex.Cape;

        public static void Follow(int agent, Equipment worn, float[][] start = null)
        {
            var pieces = new EquipmentElement[Last - First + 1];
            for (int i = 0; i < pieces.Length; i++) pieces[i] = worn[First + i];
            if (start == null) Starts.TryRemove(agent, out _); else Starts[agent] = start;
            Men[agent] = pieces;
        }

        public static void Forget(int agent) { Men.TryRemove(agent, out _); Starts.TryRemove(agent, out _); }
        public static void Clear() { Men.Clear(); Starts.Clear(); }

        /// <summary>How the spot is when the battle starts: 1 = as new, also for everyone we know nothing of.</summary>
        public static float Start(int agent, int slot, string itemId, Spot spot) =>
            slot >= First && slot <= Last && Starts.TryGetValue(agent, out float[][] start) && start[slot - First] != null
            && Men.TryGetValue(agent, out EquipmentElement[] pieces) && pieces[slot - First].Item?.StringId == itemId ? start[slot - First][(int)spot] : 1f;

        /// <summary>The very piece he came with; a plain one of that kind when we don't know him or he wears something else there by now.</summary>
        public static bool TryToughness(int agent, int slot, string itemId, Spot spot, out ArmourToughness toughness)
        {
            toughness = default;
            if (slot < First || slot > Last || string.IsNullOrEmpty(itemId)) return false;
            if (Men.TryGetValue(agent, out EquipmentElement[] pieces) && pieces[slot - First].Item?.StringId == itemId)
                return TryToughness(pieces[slot - First].Item, pieces[slot - First].ItemModifier, (EquipmentIndex)slot, spot, out toughness);
            return TryToughness(Items.Find(itemId), null, (EquipmentIndex)slot, spot, out toughness);
        }

        /// <summary>False where the piece has no armour points.</summary>
        public static bool TryToughness(ItemObject item, ItemModifier modifier, EquipmentIndex slot, Spot spot, out ArmourToughness toughness)
        {
            toughness = default;
            ArmorComponent armour = item?.ArmorComponent;
            if (armour == null || !TryWhere(slot, out Worn where) || !TryMade(item, slot, out ArmourMade made)) return false;
            float points = Points(armour, slot, spot);
            if (points <= 0f) return false;
            float best = Math.Max(Math.Max(armour.HeadArmor, armour.BodyArmor), Math.Max(armour.ArmArmor, armour.LegArmor));
            toughness = ArmourToughness.Of(made, where, points, best, item.Weight, (Workmanship)(int)(modifier?.ItemQuality ?? ItemQuality.Common));
            return true;
        }

        /// <summary>The points of a piece on every spot, in the order of Spot.</summary>
        public static float[] AllPoints(ItemObject item, EquipmentIndex slot)
        {
            var points = new float[OverhaulGear.Rules.WornPiece.Spots];
            // A spot counts only where the piece can be damaged, so nobody is billed for one Damage never wears.
            for (int i = 0; i < points.Length; i++) if (TryToughness(item, null, slot, (Spot)i, out _)) points[i] = Points(item.ArmorComponent, slot, (Spot)i);
            return points;
        }

        /// <summary>The item's own points there, before its modifier. Counted as Damage does: a helmet guards the neck with its head armour, anything else with its body armour.</summary>
        private static float Points(ArmorComponent armour, EquipmentIndex slot, Spot spot) =>
            spot == Spot.Head || spot == Spot.Neck && slot == EquipmentIndex.Head ? armour.HeadArmor
            : spot == Spot.Arms ? armour.ArmArmor : spot == Spot.Legs ? armour.LegArmor : armour.BodyArmor;

        /// <summary>Our table first, then the game's material. As in Damage, its plate on body and shoulders is scale unless the table says otherwise.</summary>
        private static bool TryMade(ItemObject item, EquipmentIndex slot, out ArmourMade made)
        {
            if (ArmourTable.TryGet(item.StringId, out made)) return true;
            switch (item.ArmorComponent.MaterialType)
            {
                case ArmorComponent.ArmorMaterialTypes.Cloth: made = ArmourMade.Cloth; return true;
                case ArmorComponent.ArmorMaterialTypes.Leather: made = ArmourMade.Leather; return true;
                case ArmorComponent.ArmorMaterialTypes.Chainmail: made = ArmourMade.Mail; return true;
                case ArmorComponent.ArmorMaterialTypes.Plate: made = slot == EquipmentIndex.Body || slot == EquipmentIndex.Cape ? ArmourMade.Scale : ArmourMade.Plate; return true;
                default: return false;
            }
        }

        /// <summary>The same for a piece that lies in the baggage: its type says where it is worn.</summary>
        public static bool TryMade(ItemObject item, out ArmourMade made)
        {
            made = default;
            return item?.ArmorComponent != null && TryMade(item, item.ItemType == ItemObject.ItemTypeEnum.BodyArmor ? EquipmentIndex.Body : item.ItemType == ItemObject.ItemTypeEnum.Cape ? EquipmentIndex.Cape : EquipmentIndex.Head, out made);
        }

        private static bool TryWhere(EquipmentIndex slot, out Worn where)
        {
            switch (slot)
            {
                case EquipmentIndex.Head: where = Worn.Helmet; return true;
                case EquipmentIndex.Body: where = Worn.BodyArmour; return true;
                case EquipmentIndex.Cape: where = Worn.Shoulders; return true;
                case EquipmentIndex.Gloves: where = Worn.Gloves; return true;
                case EquipmentIndex.Leg: where = Worn.Boots; return true;
                default: where = default; return false;
            }
        }
    }

    /// <summary>What Damage reported worn in this battle. Main thread. For the log only: nothing is kept afterwards.</summary>
    public static class WornTally
    {
        private static int _men, _spots, _ruined;
        private static readonly Dictionary<string, (int Spots, int Ruined, float Lost)> ByItem = new Dictionary<string, (int, int, float)>();

        public static void Clear() { _men = _spots = _ruined = 0; ByItem.Clear(); }

        public static void Add(IEnumerable<(string ItemId, float Condition)> spots)
        {
            _men++;
            foreach (var (item, condition) in spots)
            {
                _spots++;
                int ruined = condition > 0.001f ? 0 : 1;
                _ruined += ruined;
                string id = item ?? "?";
                ByItem.TryGetValue(id, out var of); ByItem[id] = (of.Spots + 1, of.Ruined + ruined, of.Lost + 1f - condition);
            }
        }

        public static string Line() => $"armour worn: {_spots} spots on {_men} men, {_ruined} of them ruined"
            + (ByItem.Count == 0 ? "." : "; most on " + string.Join(", ", ByItem.OrderByDescending(p => p.Value.Lost).ThenBy(p => p.Key, StringComparer.Ordinal).Take(5)
                .Select(p => FormattableString.Invariant($"{p.Key} ({p.Value.Spots} spots, {100f * p.Value.Lost / p.Value.Spots:0}% lost on average, {p.Value.Ruined} ruined)"))) + ".");
    }
}
