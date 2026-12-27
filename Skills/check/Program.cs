using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using OverhaulSkills.Rules;

/// <summary>Holds the rules against the real game: names in its libraries, and every soldier in its data files. Starts nothing and writes nothing.</summary>
class Program
{
    static int _failed;
    internal static void Check(bool ok, string what, string details = "")
    {
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + (ok || details == "" ? "" : ": " + details));
    }

    static string After(string[] args, string name) { int i = Array.IndexOf(args, name) + 1; return i < args.Length && !args[i].StartsWith("--") ? args[i] : null; }

    static readonly string[] Fighting = { "Soldier", "Mercenary", "Bandit", "CaravanGuard" };

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string game = Environment.GetEnvironmentVariable("GameFolder");
        if (string.IsNullOrEmpty(game)) game = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "GameFolder").Value;
        if (!Directory.Exists(game)) { Console.WriteLine("FAIL  the game isn't at " + game + "; set $env:GameFolder"); return 1; }

        Names(Path.Combine(game, "bin", "Win64_Shipping_Client"));
        var data = new GameData(game);
        Troops(data, args.Contains("--table"));
        if (args.Contains("--list")) ConvertedList.Write(data, After(args, "--list"));
        var custom = new GameData(game, true);
        Console.WriteLine($"\n      in custom battles, where the module works: {Soldiers(custom).Length} soldier types");
        MatchedList.Check(custom);
        Console.WriteLine($"      a slot filled twice in the files, counted once, soldiers only: {string.Join(", ", Soldiers(data).Select(t => t.Id).Where(data.Twice.Contains))}");
        Console.WriteLine($"\n      in a campaign, for later: {Soldiers(data).Length} soldier types");
        MatchedList.Check(data);
        if (args.Contains("--list")) { MatchedList.Write(custom, "matched-list.md", "in custom battles"); MatchedPage.Write(custom); MatchedList.Write(data, "matched-list-campaign.md", "in a campaign, where the module does nothing yet"); }
        if (args.Contains("--compare")) ConvertedList.Compare(custom, After(args, "--compare") ?? Path.Combine(game, "Modules", "OverhaulSkills", "Reports", "soldiers.csv"));
        Console.WriteLine(_failed == 0 ? "All checks passed" : _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    /// <summary>Public names only, read from the libraries' lists of types and members.</summary>
    static void Names(string bin)
    {
        HashSet<string> classes = Members(Path.Combine(bin, "TaleWorlds.Core.dll"), "WeaponClass");
        string[] unknown = WeaponSkills.Kinds.Where(k => !classes.Contains(k)).ToArray();
        Check(unknown.Length == 0, "every kind in our table is a weapon class of the game", string.Join(", ", unknown));
        string[] left = classes.Where(c => c != "value__" && c != "NumClasses" && WeaponSkills.Ours(c) == WeaponSkill.None).ToArray();
        string[] expected = { "Undefined", "Pick", "Cartridge", "Pistol", "Musket", "Banner" };
        Check(left.OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)), "only classes without a skill in the game are missing from it", string.Join(", ", left));

        HashSet<string> skills = Members(Path.Combine(bin, "TaleWorlds.Core.dll"), "DefaultSkills");
        Check(Enumerable.Range(WeaponSkills.First, WeaponSkills.Count - 1).All(i => skills.Contains("get_" + WeaponSkills.Slot((WeaponSkill)i))), "the six slots are skills of the game");

        // Three of the game's ids are spelled differently from its names.
        var spelling = new Dictionary<string, string> { ["PolearmSteadKiller"] = "SteedKiller", ["PolearmCounterweight"] = "CounterWeight", ["RidingNimbleStead"] = "NimbleSteed" };
        foreach (var group in PerkPlan.All.GroupBy(p => p.Skill))
        {
            string slot = group.Key == GameSkill.Blades ? "OneHanded" : group.Key == GameSkill.Blunt ? "TwoHanded" : group.Key == GameSkill.Spears ? "Polearm" : group.Key.ToString();
            var theirs = Members(Path.Combine(bin, "TaleWorlds.CampaignSystem.dll"), slot, "DefaultPerks").Where(m => m.StartsWith("get_")).Select(m => m.Substring(4)).ToHashSet();
            var ours = group.Select(p => spelling.TryGetValue(p.Id, out string name) ? name : p.Id.Substring(slot.Length)).ToHashSet();
            Check(theirs.SetEquals(ours), $"{group.Key}: the plan holds exactly the game's {theirs.Count} perks", string.Join(", ", theirs.Except(ours).Concat(ours.Except(theirs))));
        }
    }

    static HashSet<string> Members(string library, string type, string inside = null)
    {
        using var file = File.OpenRead(library);
        using var pe = new PEReader(file);
        MetadataReader r = pe.GetMetadataReader();
        foreach (TypeDefinitionHandle h in r.TypeDefinitions)
        {
            TypeDefinition t = r.GetTypeDefinition(h);
            if (r.GetString(t.Name) != type) continue;
            TypeDefinitionHandle outer = t.GetDeclaringType();
            if ((outer.IsNil ? null : r.GetString(r.GetTypeDefinition(outer).Name)) != inside) continue;
            return t.GetFields().Select(f => r.GetString(r.GetFieldDefinition(f).Name)).Concat(t.GetMethods().Select(m => r.GetString(r.GetMethodDefinition(m).Name))).ToHashSet();
        }
        return new HashSet<string>();
    }

    internal static int Skill(Troop t, string id) => t.Skills.TryGetValue(id, out int v) ? v : 0;
    internal static SkillSet Of(Troop t) => new SkillSet(Skill(t, "OneHanded"), Skill(t, "TwoHanded"), Skill(t, "Polearm"), Skill(t, "Bow"), Skill(t, "Crossbow"), Skill(t, "Throwing"));
    internal static string[] Carried(Troop t) => t.Gear.SelectMany(g => g).SelectMany(g => g.item.Kinds).Distinct().ToArray();

    internal static Recruit Today(Troop t)
    {
        Kit kit = KitOf(t);
        return new Recruit { Skills = Of(t), Level = t.Level, Athletics = Skill(t, "Athletics"), Riding = Skill(t, "Riding"), ArmourKg = kit.ArmourKg, Horse = kit.Horse, Carried = Carried(t) };
    }

    internal static Kit KitOf(Troop t)
    {
        string[] kinds = Carried(t);
        string[] armour = { "Head", "Body", "Leg", "Gloves", "Cape" };
        return new Kit
        {
            ArmourKg = t.Gear.Average(g => g.Where(x => armour.Contains(x.slot)).Sum(x => x.item.Kg)),
            Horse = t.Gear.Any(g => g.Any(x => x.item.Horse || x.slot == "Horse")),
            BowOrCrossbow = kinds.Contains("Bow") || kinds.Contains("Crossbow"),
            Thrown = kinds.Any(k => k == "Javelin" || k == "ThrowingAxe" || k == "ThrowingKnife"),
            Spear = t.Gear.SelectMany(g => g).Any(x => WeaponSkills.Ours(x.item.Kinds.FirstOrDefault()) == WeaponSkill.Spears)
        };
    }

    internal const string CommanderFile = "custombattlecharacters.xml";
    internal static Troop[] Soldiers(GameData data) =>
        data.Troops.Values.Where(t => Fighting.Contains(t.Occupation) && !t.Template && t.Gear.Count > 0 && t.File != "obsolete_characters.xml" && t.Skills.Count > 0).ToArray();
    internal static Troop[] Lords(GameData data) =>
        data.Troops.Values.Where(t => t.Occupation == "Lord" && t.Gear.Count > 0 && t.Skills.Count > 0 && t.File != CommanderFile).ToArray();
    internal static Troop[] Commanders(GameData data) => data.Troops.Values.Where(t => t.File == CommanderFile && t.Gear.Count > 0 && t.Skills.Count > 0).ToArray();

    static void Troops(GameData data, bool table)
    {
        Check(data.Items.Count > 500, $"read {data.Items.Count} items and {data.Troops.Count} characters from the game's files");
        string[] stripped = data.Merged.Where(m => m.Value.skills > data.Troops[m.Key].Skills.Count || m.Value.sets > 0 && data.Troops[m.Key].Gear.Count == 0).Select(m => m.Key).ToArray();
        Check(data.Merged.Count > 0 && stripped.Length == 0, $"the {data.Merged.Count} characters named by two modules keep their skills and gear", string.Join(", ", stripped));
        Troop[] all = Soldiers(data);
        Check(all.Length > 200, $"{all.Length} fighting soldier types with gear and skills", "too few: the files have changed");

        // What would happen without the conversion: his weapon looks in another slot.
        int apart = all.Count(t => Math.Abs(Skill(t, "OneHanded") - Skill(t, "TwoHanded")) >= 40);
        var lost = new List<(Troop t, string kind, int old, int raw)>();
        int worse = 0, changed = 0, better = 0;
        foreach (Troop t in all)
        {
            SkillSet old = Of(t), now = Conversion.Soldier(old, Carried(t));
            if (!now.Same(old)) changed++;
            bool gains = false;
            foreach (string kind in Carried(t).Where(k => WeaponSkills.Ours(k) != WeaponSkill.None && !WeaponSkills.IsShield(k)))
            {
                int was = old[WeaponSkills.Today(kind)], raw = old[WeaponSkills.Ours(kind)], becomes = now[WeaponSkills.Ours(kind)];
                if (raw <= was - 40) lost.Add((t, kind, was, raw));
                if (becomes < was) worse++;
                if (becomes >= was + 40) gains = true;
            }
            if (gains) better++;
        }
        Check(worse == 0, "after the conversion no soldier is worse with anything he carries", worse + " weapons");
        Console.WriteLine($"      {apart} of {all.Length} have one-handed and two-handed skill 40 or more apart");
        Console.WriteLine($"      without the conversion {lost.Select(l => l.t).Distinct().Count()} of {all.Length} would lose 40 or more with a weapon they carry");
        Console.WriteLine($"      the conversion changes {changed}; {better} gain 40 or more with one of their weapons");

        Troop[] lords = Lords(data);
        int lordsChanged = 0, lordsGain = 0, lordsWorse = 0;
        foreach (Troop t in lords)
        {
            SkillSet old = Of(t), now = Conversion.Hero(old, Carried(t));
            if (!now.Same(old)) lordsChanged++;
            if (now[WeaponSkill.Blades] + now[WeaponSkill.Blunt] >= old[WeaponSkill.Blades] + old[WeaponSkill.Blunt] + 20) lordsGain++;
            if (Carried(t).Any(k => WeaponSkills.Ours(k) != WeaponSkill.None && now[WeaponSkills.Ours(k)] < old[WeaponSkills.Today(k)] && !WeaponSkills.IsShield(k))) lordsWorse++;
        }
        Check(lordsWorse == 0, $"no lord is worse with what he carries ({lords.Length} lords, {lordsChanged} change, {lordsGain} gain 20 or more in all)");

        float[] kg = all.Select(t => KitOf(t).ArmourKg).OrderBy(x => x).ToArray();
        Console.WriteLine($"      armour of the soldiers, kg: lightest tenth {kg[kg.Length / 10]:0.0}, middle {kg[kg.Length / 2]:0.0}, heaviest tenth {kg[kg.Length * 9 / 10]:0.0}, most {kg[^1]:0.0}");
        var share = all.Select(t => Branches.StrengthShare(KitOf(t).ArmourKg)).ToArray();
        Console.WriteLine($"      branch on foot and mounted: {share.Count(s => s < 0.25f)} mostly agility, {share.Count(s => s >= 0.25f && s <= 0.75f)} mixed, {share.Count(s => s > 0.75f)} mostly strength");
        Check(share.Count(s => s < 0.25f) > all.Length / 8 && share.Count(s => s > 0.75f) > all.Length / 8, "both ends of the Athletics branch have at least an eighth of the soldiers");
        Troop[] riders = all.Where(t => KitOf(t).Horse).ToArray();
        Console.WriteLine($"      {riders.Length} riders: {riders.Count(t => Branches.ScoutShare(KitOf(t)) < 0.4f)} shock, {riders.Count(t => Math.Abs(Branches.ScoutShare(KitOf(t)) - 0.5f) <= 0.1f)} mixed, {riders.Count(t => Branches.ScoutShare(KitOf(t)) > 0.6f)} scout");
        if (data.MissingItems.Count > 0) Console.WriteLine($"      {data.MissingItems.Count} item names could not be found: {string.Join(", ", data.MissingItems.Take(8))}");
        if (table) Table(all);
    }

    static void Table(Troop[] all)
    {
        Console.WriteLine("\nid; one-handed; two-handed; polearm; blades; blunt; spears; armour kg; strength; agility; shock; scout; carries");
        foreach (Troop t in all.OrderBy(t => t.Culture).ThenBy(t => t.Id))
        {
            SkillSet o = Of(t), n = Conversion.Soldier(o, Carried(t));
            Kit kit = KitOf(t);
            Standing s = Branches.OfSoldier(Skill(t, "Athletics"), Skill(t, "Riding"), kit);
            Console.WriteLine($"{t.Id}; {o[WeaponSkill.Blades]}; {o[WeaponSkill.Blunt]}; {o[WeaponSkill.Spears]}; {n[WeaponSkill.Blades]}; {n[WeaponSkill.Blunt]}; {n[WeaponSkill.Spears]}; {kit.ArmourKg:0.0}; {s.Strength:0.00}; {s.Agility:0.00}; {s.Shock:0.00}; {s.Scout:0.00}; {string.Join(" ", Carried(t))}; {t.Level}; {t.Group}; {t.Occupation}; {t.Culture}; {(kit.Horse ? 1 : 0)}; {Skill(t, "Athletics")}; {Skill(t, "Riding")}; {o[WeaponSkill.Bow]}; {o[WeaponSkill.Crossbow]}; {o[WeaponSkill.Thrown]}");
        }
    }
}
