using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OverhaulSkills.Rules;
using TaleWorlds.Core;

namespace OverhaulSkills
{
    /// <summary>
    /// Switches the new weapon skills on for one game: everybody's numbers first, then the weapon list. Both or neither.
    /// The game builds all characters anew for the next game, so only the list has to be switched off again.
    /// </summary>
    public static class NewSkills
    {
        private static readonly FieldInfo Sheet = typeof(BasicCharacterObject).GetField("DefaultCharacterSkills", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("BasicCharacterObject.DefaultCharacterSkills");

        public static bool On { get; private set; }

        /// <summary>The game's own sheets, put back when the battle ends: matching a man twice would cost him twice.</summary>
        private static readonly List<KeyValuePair<BasicCharacterObject, object>> _before = new List<KeyValuePair<BasicCharacterObject, object>>();

        /// <summary>One line per character we looked at, for the report.</summary>
        public sealed class Row
        {
            public string Id;
            public bool Hero;
            public SkillSet Old, New;
            public int OldAthletics, OldRiding, Athletics, Riding;
            public float Strength;
        }

        public static IReadOnlyList<Row> Rows { get; private set; } = new Row[0];

        /// <summary>By character. Built whole before anyone can ask, and never changed, so battle threads may read it.</summary>
        private static volatile Dictionary<string, float> _strength = new Dictionary<string, float>();

        /// <summary>A soldier's strength branch, 0 to 1, by his type. 0 for heroes, whose perks aren't used yet, and for anyone we don't know.</summary>
        public static float StrengthOf(string id) => id != null && _strength.TryGetValue(id, out float strength) ? strength : 0f;

        internal static void Begin(Game game)
        {
            Start(game.ObjectManager.GetObjectTypeList<BasicCharacterObject>());
            Report.Soldiers(Rows);
        }

        /// <summary>Works everything out before it touches anyone, so a mistake halfway leaves the game as it was.</summary>
        public static void Start(IEnumerable<BasicCharacterObject> characters)
        {
            if (On) return;
            var rows = new List<Row>();
            var sheets = new List<KeyValuePair<BasicCharacterObject, MBCharacterSkills>>();
            foreach (BasicCharacterObject man in characters)
            {
                var sheet = (MBCharacterSkills)Sheet.GetValue(man);
                if (sheet == null) continue;
                SkillSet old = Read(sheet);
                string[] carried = Carried(man);
                var row = new Row { Id = man.StringId, Hero = man.IsHero, Old = old, OldAthletics = sheet.Skills.GetPropertyValue(DefaultSkills.Athletics), OldRiding = sheet.Skills.GetPropertyValue(DefaultSkills.Riding) };
                row.Athletics = row.OldAthletics; row.Riding = row.OldRiding;
                if (man.IsHero) row.New = Conversion.Hero(old, carried);
                else
                {
                    Recruit now = Matching.Soldier(Today(man, row, carried));
                    row.New = now.Skills; row.Athletics = now.Athletics; row.Riding = now.Riding; row.Strength = Matching.Strength(now);
                }
                rows.Add(row);
                if (!row.New.Same(old) || row.Athletics != row.OldAthletics || row.Riding != row.OldRiding) sheets.Add(new KeyValuePair<BasicCharacterObject, MBCharacterSkills>(man, With(sheet, row)));
            }
            foreach (var one in sheets)
            {
                _before.Add(new KeyValuePair<BasicCharacterObject, object>(one.Key, Sheet.GetValue(one.Key)));
                Sheet.SetValue(one.Key, one.Value);
            }
            WeaponList.SwitchOn();
            var strength = new Dictionary<string, float>();
            foreach (Row row in rows) if (row.Id != null) strength[row.Id] = row.Strength;
            _strength = strength;
            Rows = rows;
            On = true;
        }

        public static void End()
        {
            WeaponList.SwitchOff();
            foreach (var one in _before) Sheet.SetValue(one.Key, one.Value);
            _before.Clear();
            On = false;
            Rows = new Row[0];
            _strength = new Dictionary<string, float>();
            Fighters.Clear();
        }

        /// <summary>One armour weight per type, the average of its sets, so that his numbers stay the same whichever set a man wears.</summary>
        private static Recruit Today(BasicCharacterObject man, Row row, string[] carried)
        {
            bool horse = false;
            float kg = 0f;
            int sets = 0;
            foreach (Equipment set in man.BattleEquipments) { kg += set.GetTotalWeightOfArmor(true); sets++; horse |= set[EquipmentIndex.Horse].Item != null; }
            return new Recruit { Skills = row.Old, Level = man.Level, Athletics = row.OldAthletics, Riding = row.OldRiding, ArmourKg = sets == 0 ? 0f : kg / sets, Horse = horse, Carried = carried };
        }

        /// <summary>Every kind of weapon in all his sets of battle gear, counting each way a weapon can be used.</summary>
        public static string[] Carried(BasicCharacterObject man)
        {
            var kinds = new HashSet<string>();
            foreach (Equipment set in man.BattleEquipments)
                for (EquipmentIndex i = EquipmentIndex.WeaponItemBeginSlot; i < EquipmentIndex.NumAllWeaponSlots; i++)
                {
                    IEnumerable<WeaponComponentData> uses = set[i].Item?.Weapons;
                    if (uses != null) foreach (WeaponComponentData use in uses) kinds.Add(use.WeaponClass.ToString());
                }
            return kinds.ToArray();
        }

        /// <summary>The game's skill that holds one of ours.</summary>
        public static SkillObject Slot(WeaponSkill skill)
        {
            switch (skill)
            {
                case WeaponSkill.Blades: return DefaultSkills.OneHanded;
                case WeaponSkill.Blunt: return DefaultSkills.TwoHanded;
                case WeaponSkill.Spears: return DefaultSkills.Polearm;
                case WeaponSkill.Bow: return DefaultSkills.Bow;
                case WeaponSkill.Crossbow: return DefaultSkills.Crossbow;
                case WeaponSkill.Thrown: return DefaultSkills.Throwing;
                default: return null;
            }
        }

        private static SkillSet Read(MBCharacterSkills sheet)
        {
            var set = new SkillSet();
            for (int i = WeaponSkills.First; i < WeaponSkills.Count; i++) set[(WeaponSkill)i] = sheet.Skills.GetPropertyValue(Slot((WeaponSkill)i));
            return set;
        }

        /// <summary>A copy, because several soldier types share one sheet in the game's files.</summary>
        private static MBCharacterSkills With(MBCharacterSkills sheet, Row now)
        {
            var copy = new MBCharacterSkills { StringId = sheet.StringId };
            foreach (SkillObject skill in sheet.Skills.GetProperties()) copy.Skills.SetPropertyValue(skill, sheet.Skills.GetPropertyValue(skill));
            for (int i = WeaponSkills.First; i < WeaponSkills.Count; i++) copy.Skills.SetPropertyValue(Slot((WeaponSkill)i), now.New[(WeaponSkill)i]);
            copy.Skills.SetPropertyValue(DefaultSkills.Athletics, now.Athletics);
            copy.Skills.SetPropertyValue(DefaultSkills.Riding, now.Riding);
            return copy;
        }
    }
}
