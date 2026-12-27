using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Overhaul.Contracts;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>
/// The strength the built Skills module gives a man, on its way through our bridge to a bow: Gear's own when --gear is given as well, otherwise
/// the stand-in. Skills' list of men is filled by hand, as the game would. Its patches don't run here; ..\skillscheck tries those.
/// </summary>
static class RealSkills
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    class Listener : IRangedPace
    {
        public IRangedPace Below; public float Skill, Strength;
        public bool TryGetPace(string itemId, int usage, float skill, float strength, out float arrowSpeed, out float drawSpeed, out float reloadSpeed) { Skill = skill; Strength = strength; return Below.TryGetPace(itemId, usage, skill, strength, out arrowSpeed, out drawSpeed, out reloadSpeed); }
    }

    static BasicCharacterObject Man(string id, bool hero, float armourKg)
    {
        var sheet = new MBCharacterSkills(); sheet.Skills.SetPropertyValue(DefaultSkills.Bow, 220); sheet.Skills.SetPropertyValue(DefaultSkills.Athletics, 220);
        EquipmentElement mail = Checks.Piece(ArmorComponent.ArmorMaterialTypes.Chainmail, body: 40); Checks.Set(mail.Item, "Weight", armourKg);
        var worn = new Equipment(Equipment.EquipmentType.Battle); worn[EquipmentIndex.Body] = mail;
        var sets = new MBEquipmentRoster(); ((TaleWorlds.Library.MBList<Equipment>)typeof(MBEquipmentRoster).GetField("_equipments", Any).GetValue(sets)).Add(worn);
        var man = new BasicCharacterObject { StringId = id };
        foreach (var (field, value) in new (string, object)[] { ("_equipmentRoster", sets), ("_isBasicHero", hero), ("DefaultCharacterSkills", sheet) }) typeof(BasicCharacterObject).GetField(field, Any).SetValue(man, value);
        return man;
    }

    public static void Run(string folder)
    {
        if (folder == null) { Console.WriteLine("      not tried with the real Skills module: add --skills <its build folder>"); return; }
        Assembly module = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulSkills.dll"));
        Console.WriteLine("      with the real Skills module, version " + module.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        Action done = WithRanged.Skills();
        Type skills = module.GetType("OverhaulSkills.NewSkills", true), fighters = module.GetType("OverhaulSkills.Fighters", true);
        AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulSkills.Contracts.dll")).GetType("OverhaulSkills.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
        bool withGear = Services.TryGet(out IRangedPace real);
        var pace = new Listener { Below = withGear ? real : new WithRanged.Pull() };
        if (withGear) Services.Unregister<IRangedPace>(); Services.Register<IRangedPace>(pace);

        MissionWeapon bow = WithRanged.Shooter("check_noble_bow", WeaponClass.Bow, WeaponClass.Arrow, 95);
        BasicCharacterObject soldier = Man("check_archer", false, 30f), lord = Man("check_lord", true, 30f), light = Man("check_light", false, 1f);
        Agent Field(int index, BasicCharacterObject who) { Agent a = RealCombat.Armed(index, bow); typeof(Agent).GetField("_character", Any).SetValue(a, who); return a; }
        Agent archer = Field(61, soldier), hero = Field(62, lord), thin = Field(63, light);
        AgentStatCalculateModel model = MissionGameModels.Current.AgentStatCalculateModel;
        const int Skill = 180;
        AgentDrivenProperties Stats(Agent man) { PlainStats.Skill = PlainStats.Everywhere = Skill; pace.Strength = -1f; var p = new AgentDrivenProperties(); model.UpdateAgentStats(man, p); return p; }

        AgentDrivenProperties off = Stats(archer); bool none = pace.Strength == 0f;
        skills.GetMethod("Start", Any).Invoke(null, new object[] { new[] { soldier, lord, light } });
        Stats(archer); bool early = pace.Strength == 0f;
        object list = Activator.CreateInstance(fighters.GetNestedType("Logic", Any), true); MethodInfo enters = list.GetType().GetMethod("OnAgentCreated");
        foreach (Agent man in new[] { archer, hero, thin }) enters.Invoke(list, new object[] { man });
        AgentDrivenProperties on = Stats(archer); float strength = pace.Strength, told = (float)skills.GetMethod("StrengthOf").Invoke(null, new object[] { "check_archer" });
        Checks.Check(none && early, "strength is 0 while Skills is off, and until it has the man on its list");
        Checks.Check(told > 0.3f && strength == told && pace.Skill == Skill, $"then its own figure arrives, {strength:0.00}, with the skill of his bow");
        Checks.Check(on.MissileSpeedMultiplier > off.MissileSpeedMultiplier, $"and {(withGear ? "with Gear's own bow" : "with a stand-in's bow")} his arrows fly faster: x {off.MissileSpeedMultiplier:0.00} to x {on.MissileSpeedMultiplier:0.00} at skill {Skill}");
        if (withGear && Services.TryGet(out IRangedWeapons ranged))
        {
            ranged.TryGetDraw("check_noble_bow", 0, Skill, strength, out BowDraw draw);
            Checks.Check(Math.Abs(on.MissileSpeedMultiplier * on.MissileSpeedMultiplier - draw.Power) < 0.0001f, $"the arrow has just the energy Gear means for that strength ({draw.Power:P0}), so it counts once");
        }
        Stats(hero); bool lordly = pace.Strength == 0f; Stats(thin);
        Checks.Check(lordly && pace.Strength < strength, $"a hero has 0 for now, and a lightly dressed archer less ({pace.Strength:0.00})");
        skills.GetMethod("End").Invoke(null, null); Stats(archer);
        Checks.Check(pace.Strength == 0f, "after the battle game ends it is 0 again");

        Services.Unregister<IFighterSkills>(); Services.Unregister<IRangedPace>(); if (withGear) Services.Register<IRangedPace>(real);
        foreach (Agent man in new[] { archer, hero, thin }) WithCombat.Forget(man);
        PlainStats.Skill = 0; PlainStats.Everywhere = 100; done();
    }
}
