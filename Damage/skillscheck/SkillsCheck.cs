using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace OverhaulDamage.SkillsCheck
{
    /// <summary>
    /// The built Skills module with its real patches, under our stat model and over the custom battle's: whichever skill a weapon uses, its flat
    /// rise of damage goes, once. Run by tools\patch-check.ps1, because Harmony needs the older .NET. Throws at the first thing that is wrong.
    /// </summary>
    public static class Live
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly int[] Levels = { 0, 90, 220, 300 };
        private static readonly WeaponClass[] Kinds =
        {
            WeaponClass.OneHandedSword, WeaponClass.TwoHandedSword, WeaponClass.Dagger, WeaponClass.OneHandedAxe, WeaponClass.TwoHandedAxe, WeaponClass.Mace, WeaponClass.TwoHandedMace,
            WeaponClass.OneHandedPolearm, WeaponClass.TwoHandedPolearm, WeaponClass.Bow, WeaponClass.Arrow, WeaponClass.Crossbow, WeaponClass.Bolt, WeaponClass.Javelin, WeaponClass.ThrowingAxe, WeaponClass.ThrowingKnife,
        };

        /// <summary>The custom battle's stats, for a man with these skills and perhaps a perk.</summary>
        private sealed class Man : CustomBattleAgentStatCalculateModel
        {
            internal int Blades, Blunt, Spears, Shots;
            internal float Perk;
            internal void All(int skill) { Blades = Blunt = Spears = Shots = skill; }
            public override int GetEffectiveSkill(Agent agent, SkillObject skill) => skill == DefaultSkills.OneHanded ? Blades : skill == DefaultSkills.TwoHanded ? Blunt : skill == DefaultSkills.Polearm ? Spears : Shots;
            public override float GetWeaponDamageMultiplier(Agent agent, WeaponComponentData weapon) => base.GetWeaponDamageMultiplier(agent, weapon) + Perk;
        }

        public static void Run(Harmony harmony)
        {
            var game = Bare<Game>(); var skills = Bare<DefaultSkills>();
            foreach (FieldInfo field in typeof(DefaultSkills).GetFields(Any).Where(f => f.FieldType == typeof(SkillObject))) field.SetValue(skills, new SkillObject(field.Name));
            typeof(Game).GetProperty("DefaultSkills", Any).SetValue(game, skills);
            typeof(Game).GetField("_current", Any).SetValue(null, game);

            var man = new Man(); IGameStarter starter = new BasicGameStarter();
            starter.AddModel(new DefaultStrikeMagnitudeModel()); starter.AddModel(new CustomAgentApplyDamageModel()); starter.AddModel(new DefaultAgentDecideKilledOrUnconsciousModel()); starter.AddModel(man);
            True(SubModule.Install(starter), "our models install");
            AgentStatCalculateModel ours = new MissionGameModels(starter.Models).AgentStatCalculateModel;
            True(ours is StatModel, "ours is on top");
            var agent = Bare<Agent>();

            Type list = Type.GetType("OverhaulSkills.WeaponList, OverhaulSkills", true);
            list.GetMethod("Apply", Any).Invoke(null, new object[] { harmony });
            var paced = (IDictionary)typeof(StatModel).GetField("Paced", Any).GetValue(null);
            foreach (bool on in new[] { false, true, false })
            {
                list.GetMethod(on ? "SwitchOn" : "SwitchOff", Any).Invoke(null, null);
                True((new WeaponComponentData(null, WeaponClass.Mace).RelevantSkill == DefaultSkills.TwoHanded) == on, "Skills moves the mace when it is on");
                foreach (bool gear in new[] { false, true })
                {
                    if (gear) paced[agent.Index] = agent; else paced.Clear();
                    foreach (WeaponClass kind in Kinds)
                        foreach (int skill in Levels)
                        {
                            string what = kind + " at " + skill + (on ? ", Skills on" : ", Skills off") + (gear ? ", Gear on" : ", Gear off");
                            man.All(skill); var use = new WeaponComponentData(null, kind);
                            bool bow = kind == WeaponClass.Bow || kind == WeaponClass.Arrow;
                            float had = man.GetWeaponDamageMultiplier(agent, use), left = bow && !gear ? 1f + Tuning.GameBowPerSkill * skill : 1f;
                            bool none = skill == 0 || kind == WeaponClass.Crossbow || kind == WeaponClass.Bolt;
                            True(none ? had == 1f : had > 1f, "the game adds force: " + what);
                            Same(left, ours.GetWeaponDamageMultiplier(agent, use), what);
                            man.Perk = 0.08f; Same(left + 0.08f, ours.GetWeaponDamageMultiplier(agent, use), "a perk stays: " + what); man.Perk = 0f;
                        }
                }
                paced.Clear();
            }
            // The Fian Champion, 90 with One Handed: Skills makes that 220 with Blades. A mace man with 90 blades and 220 blunt, the other way round.
            var sword = new WeaponComponentData(null, WeaponClass.OneHandedSword); var mace = new WeaponComponentData(null, WeaponClass.Mace);
            man.Blades = 90; man.Blunt = 220; float before = ours.GetWeaponDamageMultiplier(agent, sword), maceBefore = ours.GetWeaponDamageMultiplier(agent, mace);
            list.GetMethod("SwitchOn", Any).Invoke(null, null);
            float maceNow = ours.GetWeaponDamageMultiplier(agent, mace); man.Blades = 220; float now = ours.GetWeaponDamageMultiplier(agent, sword);
            Same(1f, before, "the Fian Champion's sword without Skills"); Same(before, now, "and with Skills"); Same(1f, maceBefore, "a mace without Skills"); Same(maceBefore, maceNow, "and with Skills");
            list.GetMethod("SwitchOff", Any).Invoke(null, null);
        }

        private static T Bare<T>() { var made = (T)FormatterServices.GetUninitializedObject(typeof(T)); GC.SuppressFinalize(made); return made; }
        private static void True(bool ok, string what) { if (!ok) throw new Exception("wrong: " + what); }
        private static void Same(float expected, float found, string what) { if (Math.Abs(expected - found) > 0.0001f) throw new Exception($"{what}: expected {expected}, found {found}"); }
    }
}
