using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using OverhaulGear.Rules;
using OverhaulSkills.Rules;
using Tuning = OverhaulGear.Rules.Tuning;
using D = OverhaulDamage.Rules;

/// <summary>Writes the two lists, the summary and the corrections, and checks them.</summary>
static class Report
{
    static int _failed, _passed;
    static void Check(bool ok, string what, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + (ok || detail == "" ? "" : ": " + detail));
    }

    static string Folder([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "build", "list"));

    public static int Run(string[] args)
    {
        List<GameItem> items = GameFiles.Load();
        List<WeaponRow> weapons = Rows.Weapons(items);
        List<ArmourRow> armours = Rows.Armours(items);
        Marks.Weapons(weapons);
        Marks.Armours(armours);
        List<Reference> reference = Reference.Choose(weapons);
        List<Suit> suits = Hits.Suits(armours);
        Parallel.ForEach(armours.Where(a => !a.Horse), a =>
        {
            var hits = reference.Select(r => Hits.Try(r.Blow, a.Piece, a.Part, 4000)).ToList();
            a.Damage = hits.Select(h => h.Damage).ToArray();
            a.Stopped = hits.Select(h => h.Stopped).ToArray();
        });
        string numbers = Numbers(), fixes = Fixes.Text(weapons, armours, suits);

        string folder = Folder();
        Directory.CreateDirectory(folder);
        List<string> weaponLines = WeaponCsv(weapons, suits), armourLines = ArmourCsv(armours, reference);
        File.WriteAllLines(Path.Combine(folder, "weapons.csv"), weaponLines, new UTF8Encoding(true));
        File.WriteAllLines(Path.Combine(folder, "armour.csv"), armourLines, new UTF8Encoding(true));
        string summary = Summary(weapons, armours, reference, suits);
        File.WriteAllText(Path.Combine(folder, "summary.md"), summary + MarkList(weapons, armours));
        File.WriteAllText(Path.Combine(folder, "fixes.md"), "# Corrections, before and after\n\n" + fixes);
        Console.WriteLine(summary);
        if (args.Contains("--fixes")) Console.WriteLine(fixes);

        List<Troop> troops = Troop.Load();
        Console.WriteLine("== Checks");
        string ranged = RangedList.Text(weapons, suits, troops, Check);
        File.WriteAllText(Path.Combine(folder, "ranged.md"), ranged);
        if (args.Contains("--ranged")) Console.WriteLine(ranged);
        string arms = ArmsList.Text(items, troops, Check);
        File.WriteAllText(Path.Combine(folder, "arms.md"), arms);
        if (args.Contains("--arms")) Console.WriteLine(arms);
        Check(GameFiles.Problems.Count == 0, "every weapon and armour piece in the files could be built", string.Join("; ", GameFiles.Problems));
        Check(items.Select(i => i.Id).Distinct().Count() == items.Count, "no two items share an id");
        List(weapons.Where(w => w.Kg <= 0f || w.Length <= 0f), "every weapon has a weight and a length");
        List(weapons.Where(w => w.HasStats && (w.Stats.Balance < 0f || w.Stats.Balance > 1f || w.Stats.Quality < 0f || w.Stats.Quality > 1f)), "balance and quality are within their limits");
        List(weapons.Where(w => w.Item.Crafted && (w.Use.CenterOfMass <= 0f || w.Use.CenterOfMass >= w.Length)), "no crafted weapon balances outside its own length");
        List(weapons.Where(w => !w.Shield && w.Skill == WeaponSkill.None), "every weapon use has a skill, shields apart");
        List(weapons.Where(w => w.UseName.Contains("BastardSword") && w.Skill != WeaponSkill.Blades), "a bastard sword is blades in every grip");
        List(weapons.Where(w => w.Melee && w.Item.Uses.Any(u => u.WeaponClass.ToString() == "Javelin") && w.Class.Contains("Polearm") && w.Skill != WeaponSkill.Spears), "a javelin in the hand is a spear");
        List(weapons.Where(w => w.Class == "OneHandedAxe" && w.Skill != WeaponSkill.Blunt), "an axe in the hand is blunt, throwing axes too");
        List(weapons.Where(w => w.Ordinary && w.Melee && !w.Shield && w.Swing == null && w.Thrust == null), "every melee use of an ordinary weapon can hurt");
        Check(armours.All(a => a.Material != D.ArmourMaterial.None), "every armour piece has a material");
        Check(reference.All(r => Hits.Try(r.Blow, null).Damage > Hits.Try(r.Blow, suits.Last().Piece).Damage), "lamellar helps against every reference hit");
        Check(weaponLines.Count == weapons.Count + 1 && armourLines.Count == armours.Count + 1 && weaponLines.Concat(armourLines).All(l => !l.Contains('\n')), "the spreadsheets have one line for each use and each piece");
        Check(weapons.Any(w => w.Marks.Count > 0) && armours.Any(a => a.Marks.Count > 0), "odd items are marked");
        Check(Numbers() == numbers, "undoing the corrections for the comparison left Damage's numbers as they were");
        WeaponRow dagger = Fixes.MiddleStab(weapons, "Dagger"), spear = Fixes.MiddleStab(weapons, "TwoHandedPolearm");
        Check(suits.All(s => Hits.Try(spear.Thrust, s.Piece).Damage > Hits.Try(dagger.Thrust, s.Piece).Damage), "a spear in both hands stabs harder than a dagger against every suit");
        Blow cut = reference.First(r => r.Name == "Sword cut").Blow;
        float[] made = Enum.GetValues<D.Workmanship>().Select(m => Hits.Try(cut.With(sharpness: Fixes.EdgeShare(m)), suits.First(s => s.Material == D.ArmourMaterial.Mail).Piece).Damage).ToArray();
        Check(made.Zip(made.Skip(1)).All(p => p.First < p.Second) && Fixes.EdgeShare(D.Workmanship.Common) == 1f, "each better workmanship cuts mail harder, and a plain piece is what the list shows");
        Check(armours.Count(a => a.Listed) == ArmourTable.Entries.Length && ArmourTable.Entries.All(e => armours.Any(a => a.Item.Id == e.ItemId && a.Piece?.Material == Rows.Named(e.Ours))), "every piece in Gear's armour table is in the list and counts as what the table says");
        Check(armours.Where(a => !a.Horse && !a.Listed).All(a => a.Piece.Material == Rows.ByRule(a).Material), "every other piece goes by Damage's own rule");
        float Hit(Reference r, ArmourRow a, D.ArmourMaterial m) => Hits.Try(r.Blow, new D.ArmourPiece(a.DamageSlot, a.Part, m, a.Value, listed: true), a.Part).Damage;
        Check(armours.Where(a => a.Piece?.Material == D.ArmourMaterial.ScaleOverMail).ToList() is { Count: 4 } both && both.All(a => reference.All(r => Hit(r, a, D.ArmourMaterial.ScaleOverMail) <= Math.Min(Hit(r, a, D.ArmourMaterial.Scale), Hit(r, a, D.ArmourMaterial.Mail)) + 0.1f)), "scale over mail is never worse than either layer alone, against every reference hit");
        // Arrows and bolts tell mail apart by what is behind the point; thrown weapons must stay on the other side of that line.
        Check(weapons.Where(w => w.Missile?.Kind == D.DamageKind.Pierce && !w.Siege).All(w => w.Missile.MassKg < D.Tuning.WidePointFromKg == w.Class is "Bow" or "Crossbow"), "only arrows and bolts are light enough for Damage's rule for mail; every thrown blade and spear is heavier");
        // What the owner asked for, on the game's own items: swords hardly wear good armour, great axes and hammers open it, light armour goes quickly.
        float Lasts(string hitter, string slot, D.ArmourMaterial material, int tier) => Wearing.Blows(Wearing.Hitters(weapons, tier).First(h => h.Name == hitter).Blow, Wearing.Of(Wearing.Middle(armours, slot, material, tier)));
        Check(Lasts("sword", "BodyArmor", D.ArmourMaterial.Mail, 6) > 20 && Lasts("sword", "BodyArmor", D.ArmourMaterial.Scale, 6) > 40 && Lasts("sword", "HeadArmor", D.ArmourMaterial.Plate, 4) > 100, "a one-handed sword needs dozens of blows to ruin a spot of good armour");
        Check(new[] { 4, 6 }.All(t => new[] { D.ArmourMaterial.Mail, D.ArmourMaterial.Scale }.All(m => Lasts("2h axe", "BodyArmor", m, t) < 8) && Lasts("hammer", "BodyArmor", D.ArmourMaterial.Scale, t) < 8 && Lasts("hammer", "HeadArmor", D.ArmourMaterial.Plate, t) < 8), "a great axe opens mail and scale, a great hammer scale and helmets, in fewer than 8");
        Check(new[] { D.ArmourMaterial.Cloth, D.ArmourMaterial.Leather, D.ArmourMaterial.Mail, D.ArmourMaterial.Scale }.All(m => Lasts("sword", "BodyArmor", m, 2) < 8), "on tier 2 a sword ruins a spot of any body armour in fewer than 8");
        if (args.Contains("--wear")) foreach (bool swing in new[] { true, false }) foreach (string line in Wearing.Table(weapons, armours, swing)) Console.WriteLine(line);
        if (args.Contains("--outfits")) Outfits.Write(folder, items, weapons, armours, suits, troops);
        Check(D.Tuning.WorkmanshipStep.SequenceEqual(Tuning.WorkmanshipBonus), "Damage and Gear give workmanship the same steps");
        Console.WriteLine($"{_passed} passed, {_failed} failed. Lists written to Gear\\build\\list");
        return _failed == 0 ? 0 : 1;

        void List(IEnumerable<WeaponRow> wrong, string what) { var l = wrong.ToList(); Check(l.Count == 0, what, string.Join(", ", l.Select(w => w.Item.Id + "/" + w.UseName))); }
    }

    static string Numbers() => string.Join("|", typeof(D.Tuning).GetFields().Select(f => f.GetValue(null) is Array a ? string.Join(",", a.Cast<object>()) : f.GetValue(null)?.ToString()));

    // ---- The spreadsheets ----

    static string Line(IEnumerable<object> cells) => string.Join(",", cells.Select(c =>
    {
        string s = c is float f ? (float.IsNaN(f) ? "" : f.ToString("0.###")) : c is bool b ? (b ? "yes" : "no") : c?.ToString() ?? "";
        return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }));

    static List<string> WeaponCsv(List<WeaponRow> rows, List<Suit> suits)
    {
        var lines = new string[rows.Count + 1];
        lines[0] = Line(new object[] { "id", "name", "file", "for sale", "use no", "use", "class", "skill", "hands", "tier", "weight kg", "length m", "balance", "balance is real", "quality" }
            .Concat(new[] { "swing", "thrust", "missile" }.SelectMany(b => new object[] { b + " kind", b + " J", b + " sharpness" }.Concat(suits.Select(s => (object)$"{b} damage: {s.Name}"))))
            .Concat(new object[] { "pieces in a stack", "shield hit points", "shield armour", "ammunition damage", "marks" }));
        Parallel.For(0, rows.Count, i =>
        {
            WeaponRow r = rows[i];
            var cells = new List<object> { r.Item.Id, r.Item.Name.Trim(), r.Item.File, r.Item.ForSale, r.UseIndex, r.UseName, r.Class, r.Shield ? "-" : r.Siege ? "siege" : r.Skill.ToString(), r.TwoHanded ? 2 : 1, r.Item.Tier, r.Kg, r.Length,
                r.HasStats ? r.Stats.Balance : float.NaN, r.HasStats && r.Item.Crafted, r.HasStats ? r.Stats.Quality : float.NaN };
            foreach (Blow b in new[] { r.Swing, r.Thrust, r.Missile })
            {
                cells.AddRange(b == null ? new object[] { "", "", "" } : new object[] { b.Kind, b.Joules, b.Sharpness });
                foreach (Suit s in suits) cells.Add(b == null ? "" : Hits.Try(b, s.Piece, D.BodyPart.Chest, 4000).Damage);
            }
            cells.AddRange(new object[] { r.Use.IsConsumable ? r.Use.MaxDataValue : "", r.Shield ? r.Use.MaxDataValue : "", r.Shield ? r.Use.BodyArmor : "", r.Ammunition ? r.Use.ThrustDamage : "", string.Join("; ", r.Marks) });
            lines[i + 1] = Line(cells);
        });
        return lines.ToList();
    }

    static List<string> ArmourCsv(List<ArmourRow> rows, List<Reference> reference)
    {
        var lines = new List<string> { Line(new object[] { "id", "name", "file", "for sale", "slot", "material", "counts as", "scale or lamellar by name", "tier", "weight kg", "head", "body", "arms", "legs", "tried on", "value there", "stops an edge up to J", "stops a point up to J", "share of a blow taken", "share covered" }
            .Concat(reference.Select(r => (object)$"damage: {r.Name}")).Concat(reference.Where(r => r.Blow.Kind != D.DamageKind.Blunt).Select(r => (object)$"stopped: {r.Name}")).Append("marks")) };
        foreach (ArmourRow r in rows)
        {
            var cells = new List<object> { r.Item.Id, r.Item.Name.Trim(), r.Item.File, r.Item.ForSale, r.Slot, r.Material, r.Piece?.Material.ToString() ?? "", r.Scales, r.Item.Tier, r.Kg, r.Armour.HeadArmor, r.Armour.BodyArmor, r.Armour.ArmArmor, r.Armour.LegArmor, r.Horse ? "" : r.Part.ToString(), r.Value };
            if (r.Horse) cells.AddRange(Enumerable.Repeat((object)"", 4 + reference.Count * 2 - 1));
            else
            {
                cells.AddRange(new object[] { r.Piece.ResistJ(D.DamageKind.Cut), r.Piece.ResistJ(D.DamageKind.Pierce), r.Piece.Absorb(1f), r.Piece.Cover });
                cells.AddRange(r.Damage.Cast<object>());
                cells.AddRange(reference.Select((x, i) => (x, i)).Where(p => p.x.Blow.Kind != D.DamageKind.Blunt).Select(p => (object)r.Stopped[p.i]));
            }
            cells.Add(string.Join("; ", r.Marks));
            lines.Add(Line(cells));
        }
        return lines;
    }

    // ---- The summary ----

    static string Range(IEnumerable<float> values, string format)
    {
        var v = values.ToList();
        return v.Count == 0 ? "-" : $"{Rows.Median(v).ToString(format)} ({v.Min().ToString(format)}-{v.Max().ToString(format)})";
    }

    static string Summary(List<WeaponRow> weapons, List<ArmourRow> armours, List<Reference> reference, List<Suit> suits)
    {
        var text = new StringBuilder("# Weapons and armour in the game's files\n\n");
        text.AppendLine($"{weapons.Select(w => w.Item).Distinct().Count()} weapons, shields and kinds of ammunition with {weapons.Count} uses, {armours.Count} armour pieces, single player and War Sails.");
        text.AppendLine("The tables count ordinary items only: for sale, tier 1 or better, no siege stones. Each number is the middle one, with the lowest and highest. The spreadsheets hold everything.\n");
        text.AppendLine("## Melee weapons\n\nDamage is the average chest hit by a man with skill 100 on " + string.Join(", ", suits.Select(s => s.Piece == null ? "a bare chest" : $"{s.Name} ({s.Material.ToString().ToLowerInvariant()} {s.Value:0})")) + ".\n");
        text.AppendLine("| Skill | Weapon | Uses | kg | m | Balance | Tier | Swing | Stab |\n|---|---|---|---|---|---|---|---|---|");
        foreach (var g in weapons.Where(w => w.Ordinary && w.Melee && w.HasStats).GroupBy(w => (w.Skill, w.Class)).OrderBy(g => g.Key.Skill).ThenBy(g => g.Key.Class))
            text.AppendLine($"| {g.Key.Skill} | {g.Key.Class} | {g.Count()} | {Range(g.Select(w => w.Kg), "0.00")} | {Range(g.Select(w => w.Length), "0.00")} | {Range(g.Where(w => w.Item.Crafted).Select(w => w.Balance), "0.00")} | {Range(g.Select(w => (float)w.Item.Tier), "0")} | {Against(g, w => w.Swing)} | {Against(g, w => w.Thrust)} |");
        text.AppendLine("\n## Bows, crossbows and thrown weapons\n\nBows and crossbows with the middle arrow or bolt.\n");
        text.AppendLine("| Skill | Weapon | Uses | kg | m | Tier | J | Damage |\n|---|---|---|---|---|---|---|---|");
        foreach (var g in weapons.Where(w => w.Ordinary && w.Missile != null).GroupBy(w => (w.Skill, w.Class)).OrderBy(g => g.Key.Skill).ThenBy(g => g.Key.Class))
            text.AppendLine($"| {g.Key.Skill} | {g.Key.Class} | {g.Count()} | {Range(g.Select(w => w.Kg), "0.00")} | {Range(g.Select(w => w.Length), "0.00")} | {Range(g.Select(w => (float)w.Item.Tier), "0")} | {Range(g.Select(w => w.Missile.Joules), "0")} | {Against(g, w => w.Missile)} |");
        text.AppendLine("\n## Ammunition and shields\n\n| Kind | Items | kg | m | Tier | Damage added | Hit points |\n|---|---|---|---|---|---|---|");
        foreach (var g in weapons.Where(w => w.Ordinary && (w.Ammunition || w.Shield) && w.Missile == null).GroupBy(w => w.Class).OrderBy(g => g.Key))
            text.AppendLine($"| {g.Key} | {g.Count()} | {Range(g.Select(w => w.Kg), "0.00")} | {Range(g.Select(w => w.Length), "0.00")} | {Range(g.Select(w => (float)w.Item.Tier), "0")} | {(g.First().Shield ? "-" : Range(g.Select(w => (float)w.Use.ThrustDamage), "0"))} | {(g.First().Shield ? Range(g.Select(w => (float)w.Use.MaxDataValue), "0") : "-")} |");

        text.AppendLine("\n## Armour\n\nOne piece alone, hit on the part it is for. Stopped = share of hits whose edge or point never reaches the body; bruises still count as damage.");
        text.AppendLine("The hits: " + string.Join(", ", reference.Select(r => $"{r.Name.ToLowerInvariant()} = {r.From}, {r.Blow.Joules:0} J")) + ".\n");
        text.AppendLine("| Slot | Material | Pieces | Value | kg | Stops an edge (J) | Stops a point (J) | " + string.Join(" | ", reference.Select(r => r.Name)) + " |\n|---|---|---|---|---|---|---|" + string.Concat(reference.Select(_ => "---|")));
        foreach (var g in armours.Where(a => a.Item.ForSale).GroupBy(a => (Order: Array.IndexOf(new[] { "HeadArmor", "Cape", "BodyArmor", "HandArmor", "LegArmor", "HorseHarness" }, a.Slot), a.Slot, Material: a.Piece?.Material ?? a.Material)).OrderBy(g => g.Key.Order).ThenBy(g => g.Key.Material))
            text.AppendLine($"| {g.Key.Slot} | {g.Key.Material} | {g.Count()} | {Range(g.Select(a => a.Value), "0")} | {Range(g.Select(a => a.Kg), "0.0")} | " + (g.First().Horse ? "- | - | " + string.Join(" | ", reference.Select(_ => "-")) :
                $"{Rows.Median(g.Select(a => a.Piece.ResistJ(D.DamageKind.Cut))):0} | {Rows.Median(g.Select(a => a.Piece.ResistJ(D.DamageKind.Pierce))):0} | " + string.Join(" | ", reference.Select((r, i) => $"{Rows.Median(g.Select(a => a.Damage[i])):0}" + (r.Blow.Kind == D.DamageKind.Blunt ? "" : $" ({Rows.Median(g.Select(a => a.Stopped[i])):P0})".Replace(" %", "%"))))) + " |");
        text.AppendLine($"\nMarked as odd: {weapons.Where(w => w.Marks.Count > 0).Select(w => w.Item).Distinct().Count()} weapons and shields, {armours.Count(a => a.Marks.Count > 0)} armour pieces (listed in summary.md and in the last column of the spreadsheets).");
        return text.ToString();

        string Against(IEnumerable<WeaponRow> group, Func<WeaponRow, Blow> blow)
        {
            var with = group.Where(w => blow(w) != null).ToList();
            return with.Count == 0 ? "-" : string.Join(" / ", suits.Select(s => Rows.Median(with.Select(w => Hits.Try(blow(w), s.Piece, D.BodyPart.Chest, 2000).Damage)).ToString("0")));
        }
    }

    static string MarkList(List<WeaponRow> weapons, List<ArmourRow> armours)
    {
        var text = new StringBuilder("\n# What looks wrong\n\nNothing was corrected.\n");
        foreach (bool sale in new[] { true, false })
        {
            text.AppendLine(sale ? "\n## Weapons for sale\n" : "\n## Weapons not for sale (practice, tools, quests)\n");
            foreach (var item in weapons.Where(w => w.Marks.Count > 0 && w.Item.ForSale == sale).GroupBy(w => w.Item))
                text.AppendLine($"- {item.Key.Name.Trim()} (`{item.Key.Id}`): " + string.Join("; ", item.GroupBy(w => string.Join("; ", w.Marks)).Select(g => $"{g.Key} [{string.Join(", ", g.Select(w => w.UseName))}]")));
            text.AppendLine(sale ? "\n## Armour for sale\n" : "\n## Armour not for sale\n");
            foreach (ArmourRow a in armours.Where(a => a.Marks.Count > 0 && a.Item.ForSale == sale)) text.AppendLine($"- {a.Item.Name.Trim()} (`{a.Item.Id}`, {a.Slot}, {a.Value:0}): {string.Join("; ", a.Marks)}");
        }
        return text.ToString();
    }
}
