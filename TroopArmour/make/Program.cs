using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;
using System.Xml.Linq;

using Outfit = System.Collections.Generic.Dictionary<string, string>;

static class Program
{
    static int Main(string[] args)
    {
        string bin = Path.Combine(Environment.GetEnvironmentVariable("GameFolder") is { Length: > 0 } f ? f
            : @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord", "bin", "Win64_Shipping_Client");
        AssemblyLoadContext.Default.Resolving += (c, n) => File.Exists(Path.Combine(bin, n.Name + ".dll")) ? c.LoadFromAssemblyPath(Path.Combine(bin, n.Name + ".dll")) : null;
        return Work.Run(args.Length > 0 ? args[0] : ".", args.Contains("--check-all"));
    }
}

static class Work
{
    static int _bad, _good;
    static Dictionary<string, Dictionary<string, Dictionary<string, int>>> _skills;
    static void Check(bool ok, string what) { if (ok) _good++; else { _bad++; Console.WriteLine("FAIL  " + what); } }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int Run(string root, bool all)
    {
        string build = Path.Combine(root, "build", "OverhaulTroopArmour");
        var games = Game.Kinds.ToDictionary(k => k, k => Read(Game.Characters(k, Array.Empty<string>())));
        var items = Game.Kinds.ToDictionary(k => k, Game.Items);

        _skills = Game.Kinds.ToDictionary(k => k, Game.Skills);

        Plan plan = Plan.Load(Path.Combine(root, "plan.json"));
        if (all)
        {
            string trial = Path.Combine(root, "build", "trial");
            foreach (string v in new[] { "A", "B" })
                foreach (string only in new[] { null, "armour", "unhorsing", "bows" })
                {
                    Plan p = Plan.Load(Path.Combine(root, "plan.json")); p.Cataphract = v;
                    foreach (string g in p.Groups.Keys.ToList()) p.Groups[g] = only == null || g == only;
                    int before = _bad; Make(p, root, trial, games, items); Console.WriteLine($"variant {v}, {only ?? "all parts"}: {(_bad == before ? "ok" : "FAILED")}");
                }
            Directory.Delete(trial, true);
        }
        string report = Make(plan, root, build, games, items);
        File.WriteAllText(Path.Combine(root, "build", "summary.md"), report);
        Console.WriteLine($"{_good} passed, {_bad} failed. Written: build\\OverhaulTroopArmour and build\\summary.md");
        return _bad == 0 ? 0 : 1;
    }

    static Dictionary<string, Troop> Read(XDocument d)
    {
        var all = new Dictionary<string, Troop>();
        foreach (XElement n in d.Root.Elements("NPCCharacter")) if (!all.TryAdd((string)n.Attribute("id"), new Troop(n))) throw new Exception("Twice in the merged data: " + n.Attribute("id"));
        return all;
    }

    static string Make(Plan plan, string root, string build, Dictionary<string, Dictionary<string, Troop>> games, Dictionary<string, Dictionary<string, Game.Item>> items)
    {
        var campaign = games["Campaign"]; var goods = items["Campaign"];
        var army = plan.Army(id => campaign[id], plan.Assumptions.SeasonedDays);
        var ten = plan.InTen(army);

        // A troop has one entry, in the file of the first part that changes it: a second entry would replace the first.
        if (Directory.Exists(build)) Directory.Delete(build, true);
        Directory.CreateDirectory(Path.Combine(build, "ModuleData"));
        var files = new List<(string Name, string[] Kinds)>();
        var changed = plan.Active().GroupBy(c => c.Troop).ToDictionary(g => g.Key, g => g.First().Group);
        foreach (string group in plan.Groups.Keys)
            foreach (var set in changed.Where(c => c.Value == group).Select(c => c.Key).GroupBy(id => string.Join(' ', Game.Kinds.Where(k => games[k].ContainsKey(id)))))
            {
                string[] kinds = set.Key.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                Check(kinds.Contains("Campaign"), "unknown troop: " + string.Join(", ", set)); if (!kinds.Contains("Campaign")) continue;
                foreach (string id in set) foreach (string k in kinds) Check(XNode.DeepEquals(games[k][id].Equipment, campaign[id].Equipment), $"{id} wears something else in {k}");
                string name = "troops_" + group + (kinds.Contains("CustomGame") ? "" : "_campaign");
                new XDocument(new XElement("NPCCharacters", set.Select(id => campaign[id].Entry(plan.Apply(campaign[id], ten))))).Save(Path.Combine(build, "ModuleData", name + ".xml"));
                files.Add((name, kinds));
            }
        XDocument sub = XDocument.Load(Path.Combine(root, "SubModule.xml"));
        sub.Root.Element("Xmls").ReplaceNodes(files.Select(f => new XElement("XmlNode", new XElement("XmlName", new XAttribute("id", "NPCCharacters"), new XAttribute("path", f.Name)),
            new XElement("IncludedGameTypes", f.Kinds.Select(k => new XElement("GameType", new XAttribute("value", k)))))));
        sub.Save(Path.Combine(build, "SubModule.xml"));

        // Every kind of game, merged again with our files last: only the planned pieces may differ.
        foreach (string kind in Game.Kinds)
        {
            var was = games[kind]; var stock = items[kind];
            var now = Read(Game.Characters(kind, files.Where(f => f.Kinds.Contains(kind)).Select(f => Path.Combine(build, "ModuleData", f.Name + ".xml"))));
            Check(was.Keys.ToHashSet().SetEquals(now.Keys), kind + ": troops added or lost");
            foreach (string id in was.Keys)
            {
                if (!changed.ContainsKey(id)) { Check(XNode.DeepEquals(was[id].Node, now[id].Node), $"{kind}: {id} changed, but isn't in the plan"); continue; }
                Troop a = was[id], b = now[id];
                Check(a.Rest() == b.Rest(), $"{kind}: {id}: something besides his battle outfits changed");
                Compare(plan, ten, kind, a, b, stock);
            }
        }

        var text = new StringBuilder("# Troop outfits as built\n\nMade by the generator from this PC's game files. Not in git.\n\n");
        double Share(Dictionary<string, double> x) => plan.Lords + ten.Sum(k => x.GetValueOrDefault(k.Key) * k.Value / 10.0);
        text.AppendLine($"Cataphract variant {plan.Cataphract}. Outfits in ten with the heaviest armour: {string.Join(", ", ten.Select(k => campaign[k.Key].Name + " " + k.Value))}.");
        if (plan.Groups["armour"]) text.AppendLine($"Estimated share of an Imperial lord's army: {Share(army):P1} seasoned, {string.Join(" to ", plan.Assumptions.RangeDays.Select(d => Share(plan.Army(id => campaign[id], d)).ToString("P1")))}.\n");
        string line = $"{plan.Cataphract}: {string.Join(", ", ten.Select(k => k.Key + " " + k.Value + "/10"))}: {Share(army):P2} seasoned; {string.Join(" to ", plan.Assumptions.RangeDays.Select(d => Share(plan.Army(id => campaign[id], d)).ToString("P2")))}";
        if (plan.Groups.Values.All(x => x)) Console.WriteLine(line);
        text.AppendLine("Helmet / body + shoulders / arms / legs, armour weight; average over the outfits.\n\n| Troop | Part | Before | After | Weight change |\n|---|---|---|---|---|");
        foreach (var (id, group) in changed)
        {
            Troop t = campaign[id]; var x = Mean(t.Worn(), goods); var y = Mean(plan.Apply(t, ten).Select(o => { var w = new Outfit(o); foreach (var (k, v) in t.Shared()) w[k] = v; return w; }), goods);
            text.AppendLine($"| {t.Name} T{t.Tier} | {group} | {Show(x)} | {Show(y)} | {y[4] - x[4]:+0.0;-0.0;0} kg |");
        }
        return text.ToString();
    }

    static readonly Dictionary<string, string> TypeOf = new() { ["Head"] = "HeadArmor", ["Body"] = "BodyArmor", ["Cape"] = "Cape", ["Gloves"] = "HandArmor", ["Leg"] = "LegArmor" };

    static void Compare(Plan plan, Dictionary<string, int> ten, string kind, Troop a, Troop b, Dictionary<string, Game.Item> stock)
    {
        List<Outfit> was = a.Worn(), now = b.Worn();
        bool keeps = plan.Groups["armour"] && ten.ContainsKey(a.Id);
        var mine = plan.Active().Where(c => c.Troop == a.Id).ToList();
        Check(now.Count == (keeps ? 10 : was.Count), $"{kind}: {a.Id}: number of outfits");
        int heavy = 0;
        for (int i = 0; i < now.Count; i++)
        {
            Outfit o = now[i];
            foreach (string item in o.Values) Check(stock.ContainsKey(item), $"{kind}: {a.Id}: no such item: {item}");
            foreach (var (slot, type) in TypeOf) if (o.TryGetValue(slot, out string item) && stock.TryGetValue(item, out var it)) Check(it.Type == type, $"{kind}: {a.Id}: {item} is no {type}");
            // Nearest old outfit: every difference must be a planned one.
            bool Planned(string slot, string old, string item) => mine.Any(c => (c.Set.TryGetValue(slot, out string s) && s == item) || (old != null && c.Swap.TryGetValue(old, out string w) && w == item));
            Check(was.Any(w => w.Keys.Union(o.Keys).All(slot => w.GetValueOrDefault(slot) == o.GetValueOrDefault(slot) || Planned(slot, w.GetValueOrDefault(slot), o.GetValueOrDefault(slot)))), $"{kind}: {a.Id}: outfit {i + 1} has an unplanned piece");
            if (stock.GetValueOrDefault(o.GetValueOrDefault("Body", "")) is { } body && body.Body >= plan.HeaviestBody) heavy++;
            foreach (string s in o.Where(p => p.Key.StartsWith("Item")).Select(p => p.Value))
                if (stock.GetValueOrDefault(s) is { Type: "Bow" } bow && mine.Any(c => c.Group == "bows"))
                {
                    int skill = (int?)b.Node.Descendants("skill").FirstOrDefault(x => (string)x.Attribute("id") == "Bow")?.Attribute("value") ?? -1;
                    string list = ((string)b.Node.Attribute("skill_template"))?.Replace("SkillSet.", "");
                    if (skill < 0 && list != null && _skills[kind].TryGetValue(list, out var known)) skill = known.GetValueOrDefault("Bow", -1);
                    Check(skill >= bow.Difficulty, $"{kind}: {a.Id}: {s} needs {bow.Difficulty}, he has {skill}");
                    var arrows = o.Values.Select(v => stock.GetValueOrDefault(v)).Where(v => v != null && v.Type == "Arrows").ToList();
                    Check(arrows.Count > 0 && arrows.All(v => v.Classes.Contains(bow.Ammo)), $"{kind}: {a.Id}: his arrows don't fit {s}");
                    Check(!o.ContainsKey("Horse"), $"{kind}: {a.Id}: rides, check {s} by hand");
                }
        }
        if (mine.Any(c => c.Group == "armour")) Check(heavy == (keeps ? ten[a.Id] : 0), $"{kind}: {a.Id}: {heavy} outfits in the heaviest armour");
        foreach (var c in mine) if (c.Outfits is { } n) Check(now.Count(o => o.Values.Any(c.Swap.ContainsValue)) == n, $"{kind}: {a.Id}: new weapon in the wrong number of outfits");
    }

    static double[] Mean(IEnumerable<Outfit> outfits, Dictionary<string, Game.Item> goods)
    {
        var all = outfits.Select(o => TypeOf.Keys.Where(o.ContainsKey).Select(s => goods[o[s]]).ToList()).ToList();
        return new[] { all.Average(o => o.Sum(i => i.Head)), all.Average(o => o.Sum(i => i.Body)), all.Average(o => o.Sum(i => i.Arms)), all.Average(o => o.Sum(i => i.Legs)), all.Average(o => o.Sum(i => i.Kg)) };
    }
    static string Show(double[] v) => $"{v[0]:0} / {v[1]:0} / {v[2]:0} / {v[3]:0}, {v[4]:0.0} kg";
}
