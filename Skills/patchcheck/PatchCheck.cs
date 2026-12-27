using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Overhaul.Contracts;
using OverhaulSkills.Rules;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulSkills.PatchCheck
{
    /// <summary>
    /// Attaches our patches to the game's libraries and calls the patched methods, with Damage's stat model on top. A few made-up soldiers
    /// stand in for the game's. Throws at the first thing that is wrong.
    /// </summary>
    public static class Live
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Run and Lookup use the converted numbers, so that they show what the conversion and the lookup do on their own.</summary>
        public static void Run(Harmony harmony)
        {
            Tuning.Soldiers = SoldierNumbers.Converted;
            World();
            WeaponClass[] all = Enumerable.Range(0, (int)WeaponClass.NumClasses).Select(i => (WeaponClass)i).ToArray();
            Dictionary<WeaponClass, SkillObject> game = all.ToDictionary(c => c, WeaponComponentData.GetRelevantSkillFromWeaponClass);
            foreach (WeaponClass c in all) Same(NewSkills.Slot(WeaponSkills.Today(c.ToString())), game[c], "the table knows today's skill of " + c);

            WeaponList.Apply(harmony);
            GuardSkill.Apply(harmony);
            foreach (WeaponClass c in all) Same(game[c], new WeaponComponentData(null, c).RelevantSkill, "switched off, the game's skill for " + c);

            // Two soldiers share one sheet; only one of them carries a mace.
            var sheet = new MBCharacterSkills();
            sheet.Skills.SetPropertyValue(DefaultSkills.OneHanded, 130); sheet.Skills.SetPropertyValue(DefaultSkills.TwoHanded, 20); sheet.Skills.SetPropertyValue(DefaultSkills.Athletics, 77);
            BasicCharacterObject mace = Man("mace", sheet, false, WeaponClass.Mace, WeaponClass.LargeShield), sword = Man("sword", sheet, false, WeaponClass.OneHandedSword);
            var lordly = new MBCharacterSkills();
            lordly.Skills.SetPropertyValue(DefaultSkills.OneHanded, 200); lordly.Skills.SetPropertyValue(DefaultSkills.TwoHanded, 50);
            BasicCharacterObject lord = Man("lord", lordly, true, WeaponClass.Mace);
            NewSkills.Start(new[] { mace, sword, lord });

            foreach (WeaponClass c in all)
            {
                WeaponSkill ours = WeaponSkills.Ours(c.ToString());
                SkillObject expected = ours == WeaponSkill.None ? game[c] : NewSkills.Slot(ours);
                Same(expected, WeaponComponentData.GetRelevantSkillFromWeaponClass(c), "our skill for " + c);
                Same(expected, new WeaponComponentData(null, c).RelevantSkill, "our skill through the property, for " + c);
            }
            Same(DefaultSkills.TwoHanded, Item(WeaponClass.Mace).RelevantSkill, "our skill through the item");
            Same("130 130 77", Skills(mace), "the mace man's skills");
            Same("130 20 77", Skills(sword), "the sword man, who shares his sheet, is untouched");
            Same("50 200 0", Skills(lord), "the lord's skills");

            // The guard, asked below Damage's model.
            var below = new Below { Man = mace };
            var damage = new OverhaulDamage.StatModel();
            damage.Initialize(below);
            Same(130, below.Melee(WeaponClass.Mace, WeaponClass.LargeShield), "mace and shield");
            below.Man = lord;
            Same(200, below.Melee(WeaponClass.Mace, WeaponClass.LargeShield), "a lord's mace and shield");
            Same(200, below.Melee(WeaponClass.Mace, null), "a lord's mace alone");
            Same(50, below.Melee(WeaponClass.OneHandedSword, WeaponClass.LargeShield), "a lord's sword and shield");
            Same(50, below.Melee(WeaponClass.Bow, null), "a lord's bow, as in the game");
            Same(200, damage.GetEffectiveSkillForWeapon(null, new WeaponComponentData(null, WeaponClass.OneHandedAxe)), "an axe, asked through Damage's model");

            // The game's own caller, so that we see whether the patch reaches it too.
            float shield = below.BlockAbility(damage, WeaponClass.Mace, WeaponClass.LargeShield), alone = below.BlockAbility(damage, WeaponClass.Mace, null);
            float blade = below.BlockAbility(damage, WeaponClass.OneHandedSword, WeaponClass.LargeShield);
            Same(alone, shield, "the game's own code gives a lord with a mace the same guard with a shield as without");
            if (!(shield > blade)) throw new Exception("his mace guards no better than his sword: " + shield + " and " + blade);

            NewSkills.End();
            foreach (WeaponClass c in all) Same(game[c], new WeaponComponentData(null, c).RelevantSkill, "switched off again, the game's skill for " + c);
        }

        /// <summary>The matched numbers reach the game's own sheets, and go again when the battle ends.</summary>
        public static void Matched(Harmony harmony)
        {
            Tuning.Soldiers = SoldierNumbers.Matched;
            World();
            var sheet = new MBCharacterSkills();
            sheet.Skills.SetPropertyValue(DefaultSkills.OneHanded, 130); sheet.Skills.SetPropertyValue(DefaultSkills.TwoHanded, 20); sheet.Skills.SetPropertyValue(DefaultSkills.Athletics, 77);
            BasicCharacterObject veteran = Man("veteran", sheet, false, WeaponClass.Mace, WeaponClass.LargeShield), recruit = Man("recruit", sheet, false, WeaponClass.OneHandedSword), lord = Man("lord", sheet, true, WeaponClass.Mace);
            veteran.Level = 26; recruit.Level = 11; lord.Level = 26;
            NewSkills.Start(new[] { veteran, recruit, lord });
            Same("130 145 109", Skills(veteran), "a veteran's mace and athletics");
            Same("81 20 58", Skills(recruit), "a recruit who shares his sheet");
            Same("20 130 77", Skills(lord), "a lord is only converted");
            NewSkills.End();
            Same("130 20 77", Skills(veteran), "after the battle, the game's own numbers");
        }

        /// <summary>What other modules get through the contract, with made-up men on a made-up field. Runs after Run, which attaches the patches.</summary>
        public static void Lookup(Harmony harmony)
        {
            Tuning.Soldiers = SoldierNumbers.Converted;
            World();
            OverhaulSkills.Contracts.Bridge.Connect();
            // The game's Agent looks up animations in the engine when it is first used. There is no engine here, so for that moment it gets none.
            MethodInfo names = AccessTools.Method(typeof(MBAnimation), "GetActionCodeWithName");
            harmony.Patch(names, prefix: new HarmonyMethod(typeof(Live), nameof(NoAnimation)));
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Agent).TypeHandle);
            harmony.Unpatch(names, HarmonyPatchType.Prefix, harmony.Id);
            if (!Services.TryGet(out IFighterSkills skills)) throw new Exception("the contract isn't published");
            Same(false, skills.OfAgent(5, out _), "outside a custom battle nobody is known");

            var sheet = new MBCharacterSkills();
            sheet.Skills.SetPropertyValue(DefaultSkills.OneHanded, 130); sheet.Skills.SetPropertyValue(DefaultSkills.Bow, 200); sheet.Skills.SetPropertyValue(DefaultSkills.Athletics, 150);
            BasicCharacterObject mace = Man("mace", sheet, false, WeaponClass.LargeShield, WeaponClass.Mace), archer = Man("archer", sheet, false, WeaponClass.Arrow, WeaponClass.Bow, WeaponClass.OneHandedSword);
            BasicCharacterObject lord = Man("lord", sheet, true, WeaponClass.OneHandedSword);
            foreach (BasicCharacterObject man in new[] { archer, lord }) Armour(man, 30f);
            NewSkills.Start(new[] { mace, archer, lord });
            var damage = new OverhaulDamage.StatModel();
            damage.Initialize(new Below { Man = mace });
            new MissionGameModels(new GameModel[] { damage });

            var men = (Lineup<Agent>)typeof(Fighters).GetField("Men", Any).GetValue(null);
            Agent maceMan = OnField(5, mace, EquipmentIndex.Weapon1), bowman = OnField(6, archer, EquipmentIndex.None), leader = OnField(7, lord, EquipmentIndex.Weapon0), horse = OnField(8, null, EquipmentIndex.None);
            men.Enter(5, maceMan, true); men.Enter(6, bowman, true); men.Enter(7, leader, true); men.Enter(8, horse, false);

            Is(skills, 5, SkillGroup.Blunt, 130f, 0f, "a mace man without armour");
            Is(skills, 6, SkillGroup.Bow, 200f, 0.5f, "an archer in heavy armour with empty hands: his bow, not his arrows");
            Hold(bowman, EquipmentIndex.Weapon2);
            Is(skills, 6, SkillGroup.Blades, 130f, 0.5f, "the same archer with his sword drawn");
            Is(skills, 7, SkillGroup.Blades, 130f, 0f, "a hero has no strength yet, whatever he wears");
            Same(false, skills.OfAgent(8, out _), "a horse isn't known");
            Same(false, skills.OfAgent(99, out _), "nor a number nobody has");
            Same(false, skills.OfAgent(-1, out _), "nor a number below 0");
            Same(false, skills.OfTroop("archer", out _), "nothing for the map");
            skills.Claim((SkillEffect)~0);
            foreach (SkillEffect effect in Enum.GetValues(typeof(SkillEffect))) Same(0f, skills.Change(6, effect, SkillMoment.Swing | SkillMoment.HeadHit), "no change yet, claimed or not: " + effect);

            // Not made yet: he is known, but has no weapons.
            typeof(Agent).GetProperty("Equipment").SetValue(bowman, null);
            Is(skills, 6, SkillGroup.None, 0f, 0.5f, "a man who is still being made");
            // A mistake inside must not come out.
            typeof(MissionGameModels).GetProperty("Current").SetValue(null, null);
            Same(false, skills.OfAgent(5, out FighterSkill none), "an error gives false");
            Same(0f, none.Skill + none.Strength, "and nothing with it");
            if (typeof(Fighters).GetField("_error", Any).GetValue(null) == null) throw new Exception("the error isn't kept for the report");

            NewSkills.End();
            Same(false, skills.OfAgent(6, out _), "after the custom battle nobody is known");
            Same(false, men.TryGet(5, out _), "and the list is empty");
            if (typeof(Fighters).GetField("_error", Any).GetValue(null) != null) throw new Exception("the error is still there");
        }

        private static bool NoAnimation() => false;

        private static void Is(IFighterSkills skills, int number, SkillGroup group, float points, float strength, string who)
        {
            Same(true, skills.OfAgent(number, out FighterSkill f), who + ": known");
            Same(group, f.Group, who + ": group");
            Same(points, f.Skill, who + ": skill");
            if (Math.Abs(f.Strength - strength) > 0.001f) throw new Exception($"{who}: expected strength {strength}, found {f.Strength}");
            Same(0f, f.Agility + f.Shock + f.Scout + (int)f.Knacks, who + ": nothing else");
        }

        private static void Armour(BasicCharacterObject man, float kg)
        {
            var coat = new ItemObject("test_coat");
            typeof(ItemObject).GetProperty("Weight", Any).SetValue(coat, kg);
            foreach (Equipment set in man.BattleEquipments) set[EquipmentIndex.Body] = new EquipmentElement(coat);
        }

        /// <summary>An agent without an engine behind it: only what the lookup reads.</summary>
        private static Agent OnField(int number, BasicCharacterObject man, EquipmentIndex inHand)
        {
            var agent = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
            GC.SuppressFinalize(agent);
            typeof(Agent).GetField("<Index>k__BackingField", Any).SetValue(agent, number);
            typeof(Agent).GetField("_character", Any).SetValue(agent, man);
            if (man != null) typeof(Agent).GetProperty("Equipment").SetValue(agent, new MissionEquipment(man.BattleEquipments.First(), null));
            Hold(agent, inHand);
            return agent;
        }

        /// <summary>The engine keeps the slot in hand in its own memory; here we give it a piece of ours, never freed.</summary>
        private static void Hold(Agent agent, EquipmentIndex slot)
        {
            IntPtr at = System.Runtime.InteropServices.Marshal.AllocHGlobal(16);
            System.Runtime.InteropServices.Marshal.WriteInt64(at, (long)(int)slot);
            typeof(Agent).GetField("_primaryWieldedItemIndexPointer", Any).SetValue(agent, (UIntPtr)(ulong)at.ToInt64());
        }

        private static void World()
        {
            var game = (Game)FormatterServices.GetUninitializedObject(typeof(Game));
            GC.SuppressFinalize(game);
            var skills = (DefaultSkills)FormatterServices.GetUninitializedObject(typeof(DefaultSkills));
            foreach (FieldInfo field in typeof(DefaultSkills).GetFields(Any).Where(f => f.FieldType == typeof(SkillObject))) field.SetValue(skills, new SkillObject(field.Name));
            typeof(Game).GetProperty("DefaultSkills", Any).SetValue(game, skills);
            typeof(Game).GetField("_current", Any).SetValue(null, game);
        }

        private static ItemObject Item(WeaponClass kind)
        {
            var item = new ItemObject("test_" + kind);
            item.AddWeapon(new WeaponComponentData(item, kind), null);
            return item;
        }

        private static BasicCharacterObject Man(string id, MBCharacterSkills sheet, bool hero, params WeaponClass[] weapons)
        {
            var man = new BasicCharacterObject { StringId = id };
            var set = new Equipment(Equipment.EquipmentType.Battle);
            for (int i = 0; i < weapons.Length; i++) set[i] = new EquipmentElement(Item(weapons[i]));
            var roster = new MBEquipmentRoster();
            ((MBList<Equipment>)typeof(MBEquipmentRoster).GetField("_equipments", Any).GetValue(roster)).Add(set);
            typeof(BasicCharacterObject).GetField("_equipmentRoster", Any).SetValue(man, roster);
            typeof(BasicCharacterObject).GetField("_isBasicHero", Any).SetValue(man, hero);
            typeof(BasicCharacterObject).GetField("DefaultCharacterSkills", Any).SetValue(man, sheet);
            return man;
        }

        private static string Skills(BasicCharacterObject man) => man.GetSkillValue(DefaultSkills.OneHanded) + " " + man.GetSkillValue(DefaultSkills.TwoHanded) + " " + man.GetSkillValue(DefaultSkills.Athletics);

        private static void Same<T>(T expected, T found, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, found)) throw new Exception($"{what}: expected {expected}, found {found}");
        }

        /// <summary>Stands in for the custom battle's model, which needs a running battle. The method under test is the game's own, one class up.</summary>
        private sealed class Below : AgentStatCalculateModel
        {
            internal BasicCharacterObject Man;
            private WeaponComponentData _held, _other;

            internal int Melee(WeaponClass held, WeaponClass? other) => GetMeleeSkill(null, new WeaponComponentData(null, held), other == null ? null : new WeaponComponentData(null, other.Value));

            internal float BlockAbility(AgentStatCalculateModel top, WeaponClass held, WeaponClass? other)
            {
                _held = new WeaponComponentData(null, held);
                _other = other == null ? null : new WeaponComponentData(null, other.Value);
                var stats = new AgentDrivenProperties();
                top.UpdateAgentStats(null, stats);
                return stats.AIBlockOnDecideAbility;
            }

            public override void UpdateAgentStats(Agent agent, AgentDrivenProperties agentDrivenProperties)
            {
                var stand = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
                GC.SuppressFinalize(stand);
                // The guard comes first. Further down the game asks for his horse, which only a running battle can answer.
                try { SetAiRelatedProperties(stand, agentDrivenProperties, _held, _other); }
                catch (NullReferenceException) when (agentDrivenProperties.AIBlockOnDecideAbility > 0f) { }
            }

            public override int GetEffectiveSkill(Agent agent, SkillObject skill) => (agent?.Character ?? Man).GetSkillValue(skill);
            public override float GetDifficultyModifier() => 1f;
            public override void InitializeAgentStats(Agent agent, Equipment spawnEquipment, AgentDrivenProperties agentDrivenProperties, AgentBuildData agentBuildData) { }
            public override bool CanAgentRideMount(Agent agent, Agent targetMount) => true;
            public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon) => 1f;
            public override float GetEquipmentStealthBonus(Agent agent) => 0f;
            public override float GetSneakAttackMultiplier(Agent agent, WeaponComponentData weapon) => 1f;
            public override float GetKnockBackResistance(Agent agent) => 1f;
            public override float GetKnockDownResistance(Agent agent, StrikeType strikeType = StrikeType.Invalid) => 1f;
            public override float GetDismountResistance(Agent agent) => 1f;
            public override float GetBreatheHoldMaxDuration(Agent agent, float baseBreatheHoldMaxDuration) => baseBreatheHoldMaxDuration;
        }
    }
}
