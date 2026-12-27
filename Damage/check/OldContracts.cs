using System;
using System.Linq;
using System.Reflection;
using OverhaulDamage;
using OverhaulDamage.Rules;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

/// <summary>An older contracts library, as the game may have it: what it lacks is left out, and everything else connects. Names no contract itself.</summary>
static class OldContracts
{
    /// <param name="modules">The built Gear and Skills modules, by folder and name, or null.</param>
    public static void Run(MissionGameModels models, params (string folder, string name)[] modules)
    {
        Assembly bridge = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName("OverhaulDamage.Contracts"));
        bridge.GetType("OverhaulDamage.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
        Assembly library = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Overhaul.Contracts");
        Console.WriteLine("      contracts library " + library.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        bool Has(string name) => library.GetType("Overhaul.Contracts." + name) != null;
        bool Registered(string name) { object[] found = { null }; return (bool)library.GetType("Overhaul.Contracts.Services").GetMethod("TryGet").MakeGenericMethod(library.GetType("Overhaul.Contracts." + name, true)).Invoke(null, found); }
        if (Has("IBlowStrength")) Console.WriteLine("      it knows the strength of a blow, so that is connected");
        else Checks.Check(!Has("IBlowStrength") && !Has("ILandedBlows") && Hooks.BlowStrength == null, "this library knows neither the strength of a blow nor what it did, so the one stays empty and the other unpublished");
        string[] ours = { "IInjuries", "IKnockDowns", "ITroopBlows", "IHoldHits", "IHoldSwings", "IWeaponPhysics" };
        Checks.Check(ours.All(Registered), "all we publish is there: " + string.Join(", ", ours));
        Checks.Check(new object[] { Hooks.Defence, Hooks.Strain, Hooks.Pace, Hooks.Aim, Hooks.Arrow, Hooks.RangedPace, Hooks.WeaponStats, Hooks.Material, Hooks.Open }.All(h => h != null), "everything else we read is connected");
        Checks.Check(Hooks.Defence(1, 2) == null && Hooks.Strain(1, 2) == null && Hooks.Pace(1) == null && Hooks.Open(1) == null && Hooks.Aim(1) == null && Hooks.Arrow("a") == null && Hooks.RangedPace(1, "a", 0, 1f) == null && Hooks.WeaponStats("a", 0, 1, 0) == null && Hooks.Material("a") == null, "and answers when asked");
        Agent victim = Checks.Person(81, new Equipment()), by = Checks.Person(82, new Equipment());
        MissionWeapon mace = Checks.Weapon(WeaponClass.Mace, 2.1f, 72, 0.10f, 0.52f, 3.06f, 0.5f, DamageTypes.Blunt);
        float Blow() { Checks.Hit(victim, mace, BoneBodyPartType.Head, StrikeType.Swing, DamageTypes.Blunt, 24f, 0, attacker: by); return Checks.Pending(victim).Blow; }
        float with = Blow(); Tuning.TiredBlows = false; float without = Blow(); Tuning.TiredBlows = true;
        Checks.Check(with > 0f && with == without, $"a hit has all its force ({with:0} J)");

        foreach (var (folder, name) in modules)
        {
            if (folder == null) continue;
            var load = System.Runtime.Loader.AssemblyLoadContext.Default;
            Assembly module = load.LoadFromAssemblyPath(System.IO.Path.Combine(folder, name + ".dll"));
            string wrong = "";
            try { load.LoadFromAssemblyPath(System.IO.Path.Combine(folder, name + ".Contracts.dll")).GetType(name + ".Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null); }
            catch (Exception e) { wrong = ": " + (e.InnerException ?? e).Message; }
            Checks.Check(wrong == "", $"{name} {module.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]} connects to this library too" + wrong);
        }
        BattleLog.Run(models);
        Riders.Run(models);
    }
}
