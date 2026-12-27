using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OverhaulSkills.Rules;

/// <summary>
/// Step 1 of DESIGN.md §14: what the conversion does to every soldier and lord, as a file to read. It holds the game's own numbers, so it
/// goes into Skills\build, which stays out of git.
/// </summary>
static class ConvertedList
{
    const int Gain = 40;

    static readonly WeaponSkill[] Melee = { WeaponSkill.Blades, WeaponSkill.Blunt, WeaponSkill.Spears };
    static readonly Dictionary<string, string> Words = new Dictionary<string, string>
    {
        ["Dagger"] = "dagger", ["OneHandedSword"] = "sword", ["TwoHandedSword"] = "greatsword", ["Mace"] = "mace", ["TwoHandedMace"] = "great mace",
        ["OneHandedAxe"] = "axe", ["TwoHandedAxe"] = "great axe", ["OneHandedPolearm"] = "spear", ["TwoHandedPolearm"] = "long spear or pole blade", ["LowGripPolearm"] = "pike",
        ["Bow"] = "bow", ["Crossbow"] = "crossbow", ["Javelin"] = "javelin", ["ThrowingAxe"] = "throwing axe", ["ThrowingKnife"] = "throwing knife", ["Sling"] = "sling", ["Stone"] = "stone",
        ["SmallShield"] = "shield", ["LargeShield"] = "shield"
    };

    public static void Write(GameData data, string path)
    {
        path = Path.GetFullPath(path ?? Path.Combine("Skills", "build", "converted-list.md"));
        Troop[] soldiers = Program.Soldiers(data), lords = Program.Lords(data), commanders = Program.Commanders(data);
        var text = new StringBuilder();
        text.AppendLine("# Converted skills: every soldier and lord\n");
        text.AppendLine("Made by `dotnet run --project Skills\\check -- --list` from the installed game's files. It holds the game's own numbers: keep it out of git.\n");
        text.AppendLine("- **Now** is one-handed / two-handed / polearm. **New** is blades / blunt / spears. Changed numbers are bold.");
        text.AppendLine("- **Carries** lists every weapon from all his sets of battle gear; one man has only some of them.");
        text.AppendLine("- **Gains** names the weapons he gets 40 or more points better with. Bow, crossbow and thrown never change.");
        text.AppendLine("- **Branches,** for soldiers: 0 to 1, from athletics or riding and from what they wear and carry. Lords choose theirs by perks.\n");
        text.AppendLine("| | In all | Change | Gain 40 or more | Worse with a weapon they carry |\n|---|---|---|---|---|");
        foreach (var (name, group, hero) in new[] { ("Soldiers", soldiers, false), ("Lords", lords, true), ("Custom battle commanders", commanders, true) })
            text.AppendLine($"| {name} | {group.Length} | {group.Count(t => !New(t, hero).Same(Program.Of(t)))} | {group.Count(t => Gains(t, hero).Any())} | {group.Count(t => Worse(t, hero))} |");

        text.AppendLine("\n## Who gains 40 or more\n");
        Table(text, soldiers.Where(t => Gains(t, false).Any()), false);
        Table(text, lords.Concat(commanders).Where(t => Gains(t, true).Any()), true);
        foreach (var culture in soldiers.GroupBy(t => t.Culture ?? "none").OrderBy(g => g.Key))
        {
            text.AppendLine($"\n## Soldiers: {culture.Key}\n");
            Table(text, culture, false);
        }
        text.AppendLine("\n## Commanders in custom battles\n");
        Table(text, commanders, true);
        text.AppendLine("\n## Lords who change\n");
        Table(text, lords.Where(t => !New(t, true).Same(Program.Of(t))), true);
        text.AppendLine("\n## Lords who stay as they are\n");
        Table(text, lords.Where(t => New(t, true).Same(Program.Of(t))), true);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text.ToString());
        Console.WriteLine($"      list of {soldiers.Length} soldiers, {lords.Length} lords and {commanders.Length} commanders written to {path}");
    }

    /// <summary>Holds the list the module wrote in the running game against this one.</summary>
    public static void Compare(GameData data, string path)
    {
        if (!File.Exists(path)) { Program.Check(false, "there is no list from the game", path); return; }
        int seen = 0;
        var wrong = new List<string>();
        foreach (string[] row in File.ReadLines(path).Skip(1).Select(l => l.Split(',')).Where(r => r.Length >= 8))
        {
            if (!data.Troops.TryGetValue(row[0], out Troop t) || t.Gear.Count == 0) continue;
            seen++;
            bool hero = row[1] == "hero";
            Recruit man = hero ? new Recruit { Skills = New(t, true), Athletics = Program.Skill(t, "Athletics"), Riding = Program.Skill(t, "Riding") } : Matching.Soldier(Program.Today(t));
            SkillSet old = Program.Of(t), now = man.Skills;
            if (!Melee.Select(s => old[s]).Concat(Melee.Select(s => now[s])).SequenceEqual(row.Skip(2).Take(6).Select(int.Parse))) wrong.Add(row[0]);
            // Since 0.2.0. The game may round weights a little differently.
            else if (row.Length > 8)
            {
                float here = hero ? 0f : Matching.Strength(man);
                if (Math.Abs(here - float.Parse(row[8], System.Globalization.CultureInfo.InvariantCulture)) > 0.02f) wrong.Add(row[0] + " (strength)");
                else if (row.Length > 13 && !new[] { now[WeaponSkill.Bow], now[WeaponSkill.Crossbow], now[WeaponSkill.Thrown], man.Athletics, man.Riding }.SequenceEqual(row.Skip(9).Take(5).Select(int.Parse))) wrong.Add(row[0] + " (athletics, riding or ranged)");
            }
        }
        Program.Check(seen > 200 && wrong.Count == 0, $"the {seen} characters in the game's own list have the same numbers as here", $"{wrong.Count} differ: " + string.Join(", ", wrong.Take(15)));
    }

    static void Table(StringBuilder text, IEnumerable<Troop> troops, bool hero)
    {
        Troop[] all = troops.OrderBy(t => t.Level).ThenBy(t => t.Name).ThenBy(t => t.Id).ToArray();
        if (all.Length == 0) return;
        text.AppendLine(hero ? "| Name | Level | Now | New | Carries | Gains |\n|---|---|---|---|---|---|" : "| Name | Level | Now | New | Carries | Gains | Branches |\n|---|---|---|---|---|---|---|");
        foreach (Troop t in all)
        {
            SkillSet old = Program.Of(t), now = New(t, hero);
            text.AppendLine($"| {t.Name} (`{t.Id}`) | {(t.Level == 0 ? "" : t.Level.ToString())} | {string.Join(" / ", Melee.Select(s => old[s]))} | {string.Join(" / ", Melee.Select(s => now[s] == old[s] ? now[s].ToString() : "**" + now[s] + "**"))} | "
                + $"{string.Join(", ", Program.Carried(t).Where(Words.ContainsKey).Select(k => Words[k]).Distinct())} | {string.Join(", ", Gains(t, hero))} |" + (hero ? "" : $" {Far(t)} |"));
        }
        text.AppendLine();
    }

    /// <summary>How far along his branches a soldier is, by our rule: athletics and riding say how far, his gear says which way.</summary>
    static string Far(Troop t)
    {
        Standing s = Branches.OfSoldier(Program.Skill(t, "Athletics"), Program.Skill(t, "Riding"), Program.KitOf(t));
        return string.Join(", ", new[] { ("strength", s.Strength), ("agility", s.Agility), ("shock", s.Shock), ("scout", s.Scout) }.Where(b => b.Item2 >= 0.005f).Select(b => $"{b.Item1} {b.Item2:0.00}"));
    }

    static SkillSet New(Troop t, bool hero) => hero ? Conversion.Hero(Program.Of(t), Program.Carried(t)) : Conversion.Soldier(Program.Of(t), Program.Carried(t));

    static IEnumerable<string> Hands(Troop t) => Program.Carried(t).Where(k => WeaponSkills.Ours(k) != WeaponSkill.None && !WeaponSkills.IsShield(k));

    static IEnumerable<string> Gains(Troop t, bool hero)
    {
        SkillSet old = Program.Of(t), now = New(t, hero);
        return Hands(t).Select(k => (k, by: now[WeaponSkills.Ours(k)] - old[WeaponSkills.Today(k)])).Where(x => x.by >= Gain).Select(x => $"{(Words.TryGetValue(x.k, out string w) ? w : x.k)} +{x.by}");
    }

    static bool Worse(Troop t, bool hero)
    {
        SkillSet old = Program.Of(t), now = New(t, hero);
        return Hands(t).Any(k => now[WeaponSkills.Ours(k)] < old[WeaponSkills.Today(k)]);
    }
}
