using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using OverhaulDamage;
using OverhaulDamage.Rules;
using SandBox.GameComponents;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>
/// The game's flat rise of damage with weapon skill, which we take out: with the game's own models for custom battles and campaigns. With the
/// real Skills module it is tried in ..\skillscheck, because Harmony can't patch here.
/// </summary>
static class SkillForce
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly int[] Skills = { 0, 90, 220, 300 };
    static readonly (WeaponClass kind, float perPoint, string name)[] Kinds =
    {
        (WeaponClass.OneHandedSword, 0.0015f, "one-handed"), (WeaponClass.OneHandedAxe, 0.0015f, "one-handed axe"), (WeaponClass.Mace, 0.0015f, "mace"), (WeaponClass.TwoHandedSword, 0.0016f, "two-handed"), (WeaponClass.TwoHandedAxe, 0.0016f, "two-handed axe"),
        (WeaponClass.TwoHandedPolearm, 0.0007f, "polearm"), (WeaponClass.Javelin, 0.0006f, "javelin"), (WeaponClass.ThrowingAxe, 0.0006f, "throwing axe"), (WeaponClass.Arrow, 0.0011f, "arrow"), (WeaponClass.Bolt, 0f, "bolt"),
    };

    /// <summary>The campaign's model. What the game asks it for his skill is written down.</summary>
    class CampaignStats : SandboxAgentStatCalculateModel
    {
        public int Led;
        public override int GetEffectiveSkill(Agent agent, SkillObject skill) => agent.Character.GetSkillValue(skill) + Led;
    }

    static WeaponComponentData Use(WeaponClass kind) => new WeaponComponentData(null, kind);
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run(MissionGameModels custom)
    {
        Action done = WithRanged.Skills();
        Agent man = Checks.Person(51, new Equipment());
        AgentStatCalculateModel ours = custom.AgentStatCalculateModel, game = (AgentStatCalculateModel)Checks.Below(ours);
        bool added = true, gone = true, perk = true, back = true;
        foreach (var (kind, perPoint, _) in Kinds)
            foreach (int skill in Skills)
            {
                PlainStats.Everywhere = skill; WeaponComponentData use = Use(kind);
                float rise = 1f + perPoint * skill, left = kind == WeaponClass.Arrow ? rise : 1f;
                added &= Near(game.GetWeaponDamageMultiplier(man, use), rise); gone &= Near(ours.GetWeaponDamageMultiplier(man, use), left);
                PlainStats.Perk = 0.08f; perk &= Near(ours.GetWeaponDamageMultiplier(man, use), left + 0.08f); PlainStats.Perk = 0f;
                Tuning.GameSkillForce = true; back &= Near(ours.GetWeaponDamageMultiplier(man, use), rise); Tuning.GameSkillForce = false;
            }
        Checks.Check(added, "a custom battle adds force with skill as we know it, for ten kinds of weapons at skill 0, 90, 220 and 300; none for bolts");
        Checks.Check(gone, "with our rules that is gone, once and exactly, but for a bow without Gear");
        Checks.Check(perk, "a perk's 8% stays, no more and no less");
        Checks.Check(back, "Tuning.GameSkillForce brings it all back");
        Checks.Check(ours.GetWeaponDamageMultiplier(man, null) == 1f && Near(ours.GetWeaponDamageMultiplier(man, Use(WeaponClass.LargeShield)), 1f), "a fist and a shield have nothing to lose");

        // The Fian Champion: his sword counts as One Handed in the game (90), and as Blades with Skills (220). Its force is the same.
        MissionWeapon sword = Checks.Weapon(WeaponClass.OneHandedSword, 1.5f, 100, 0.12f, 0.3f, 3.6f, 3.3f, DamageTypes.Cut);
        float Blow(int skill) { PlainStats.Everywhere = PlainStats.Skill = skill; Checks.Hit(man, sword, BoneBodyPartType.Chest, StrikeType.Swing, DamageTypes.Cut, 20f * ours.GetWeaponDamageMultiplier(man, sword.CurrentUsageItem), 0, attacker: man); return Checks.Pending(man).Blow; }
        float low = Blow(90), high = Blow(220); Tuning.GameSkillForce = true; float lowBefore = Blow(90), highBefore = Blow(220); Tuning.GameSkillForce = false;
        Checks.Check(low > 0f && Near(low, high) && highBefore > 1.15f * lowBefore, $"the Fian Champion's sword hits equally hard at skill 90 and 220 ({low:0.0} J each; before {lowBefore:0.0} and {highBefore:0.0})");
        PlainStats.Skill = 0; PlainStats.Everywhere = 100;
        Campaigns(man);
        WithCombat.Forget(man); done();
    }

    static void Campaigns(Agent man)
    {
        // The campaign's own list of what skills do, and a soldier with one value in every weapon skill.
        FieldInfo running = typeof(Campaign).GetFields(Any).First(f => f.IsStatic && f.FieldType == typeof(Campaign)); object before = running.GetValue(null);
        T Bare<T>() { var made = (T)RuntimeHelpers.GetUninitializedObject(typeof(T)); GC.SuppressFinalize(made); return made; }
        var effects = Bare<DefaultSkillEffects>();
        foreach (FieldInfo f in typeof(DefaultSkillEffects).GetFields(Any).Where(f => f.FieldType == typeof(SkillEffect))) f.SetValue(effects, new SkillEffect(f.Name));
        typeof(DefaultSkillEffects).GetMethod("InitializeAll", Any).Invoke(effects, null);
        var campaign = Bare<Campaign>(); Checks.Set(campaign, "DefaultSkillEffects", effects); running.SetValue(null, campaign);
        var soldier = Bare<CharacterObject>(); var sheet = new MBCharacterSkills(); Checks.Set(soldier, "DefaultCharacterSkills", sheet);
        FieldInfo face = typeof(Agent).GetField("_character", Any); object noFace = face.GetValue(man); face.SetValue(man, soldier);
        MissionGameModels battle = MissionGameModels.Current;

        var game = new CampaignStats(); IGameStarter starter = new BasicGameStarter();
        starter.AddModel(new DefaultStrikeMagnitudeModel()); starter.AddModel(new CustomAgentApplyDamageModel()); starter.AddModel(new DefaultAgentDecideKilledOrUnconsciousModel()); starter.AddModel(game);
        bool installed = OverhaulDamage.SubModule.Install(starter); var models = new MissionGameModels(starter.Models);
        bool added = true, gone = true, led = true; string odd = "";
        foreach (var (kind, perPoint, name) in Kinds)
            foreach (int skill in Skills)
            {
                foreach (SkillObject s in new[] { DefaultSkills.OneHanded, DefaultSkills.TwoHanded, DefaultSkills.Polearm, DefaultSkills.Bow, DefaultSkills.Crossbow, DefaultSkills.Throwing }) sheet.Skills.SetPropertyValue(s, skill);
                float rise = 1f + perPoint * skill, had = game.GetWeaponDamageMultiplier(man, Use(kind)), has = models.AgentStatCalculateModel.GetWeaponDamageMultiplier(man, Use(kind));
                if (!Near(had, rise)) { added = false; odd += $" {name} {skill}: {had}"; }
                gone &= Near(has, kind == WeaponClass.Arrow ? rise : 1f);
                // A captain's perk that raises his men's skill counts in the game's rise, so it has to go with it.
                game.Led = 20; led &= Near(game.GetWeaponDamageMultiplier(man, Use(kind)), rise + 20f * perPoint) && Near(models.AgentStatCalculateModel.GetWeaponDamageMultiplier(man, Use(kind)), kind == WeaponClass.Arrow ? rise + 20f * perPoint : 1f); game.Led = 0;
            }
        Checks.Check(installed && added, "a campaign's own model adds the same" + odd);
        Checks.Check(gone, "and there it is gone as well");
        Checks.Check(led, "also what a captain's perk adds to a man's skill");
        face.SetValue(man, noFace); running.SetValue(null, before);
        typeof(MissionGameModels).GetFields(Any).Concat(typeof(MissionGameModels).BaseType.GetFields(Any)).First(f => f.IsStatic && f.FieldType == typeof(MissionGameModels)).SetValue(null, battle);
    }
}
