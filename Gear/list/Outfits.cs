using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using OverhaulGear.Rules;
using D = OverhaulDamage.Rules;

/// <summary>
/// What the Troop Armour module changes, under Gear's rules: bows against skill, how the new pieces stand up, price and tier of whole outfits,
/// and who wears the heaviest armour. Reads that module's built files; changes nothing there.
/// </summary>
static class Outfits
{
    static readonly string[] Pieces = { "Head", "Body", "Cape", "Gloves", "Leg" };
    const float Heaviest = 45f;

    static string Built([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "TroopArmour", "build", "OverhaulTroopArmour", "ModuleData"));

    public static void Write(string folder, List<GameItem> items, List<WeaponRow> weapons, List<ArmourRow> armours, List<Suit> suits, List<Troop> before)
    {
        if (!Directory.Exists(Built())) { Console.WriteLine("Troop Armour isn't built here: run its build.ps1 first."); return; }
        string[] files = Directory.GetFiles(Built(), "*.xml").OrderBy(f => f).ToArray();
        Dictionary<string, Troop> old = before.ToDictionary(t => t.Id);
        string Key(Troop t) => string.Join("|", t.Sets.Select(s => string.Join(",", s.OrderBy(e => e.Key).Select(e => e.Key + "=" + e.Value))));
        List<Troop> all = Troop.Load(files), changed = all.Where(t => !old.TryGetValue(t.Id, out Troop o) || Key(o) != Key(t)).ToList();
        Dictionary<string, GameItem> byId = items.ToDictionary(i => i.Id);
        Dictionary<string, ArmourRow> armour = armours.ToDictionary(a => a.Item.Id);
        var text = new StringBuilder($"# Troop Armour's outfits under Gear's rules\n\n{changed.Count} soldier types change.\n");

        text.AppendLine("\n## Bows\n\n| Soldier | Skill | Draws fully kg | Old bow | kg | Power | J | New bow | kg | Power | J | On cloth / leather / mail, old | New |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var better = new List<string>();
        var bows = weapons.Where(w => w.Class == "Bow").ToDictionary(w => w.Item.Id);
        foreach (Troop t in changed)
        {
            List<WeaponRow> Of(Troop who) => who.Sets.SelectMany(s => s.Values).Distinct().Where(bows.ContainsKey).Select(id => bows[id]).ToList();
            var was = Of(old[t.Id]); var now = Of(t);
            if (was.Select(b => b.Item.Id).ToHashSet().SetEquals(now.Select(b => b.Item.Id))) continue;
            string Hurts(WeaponRow b) => string.Join(" / ", new[] { 1, 2, 3 }.Select(i => $"{Hits.Try(b.Missile.With(Draw.Of(RangedList.Stats(b), t.Skill("Bow")).Power), suits[i].Piece).Damage:0}"));
            string Cells(WeaponRow b) { Draw d = Draw.Of(RangedList.Stats(b), t.Skill("Bow")); return $"{b.Item.Name} | {RangedList.Stats(b).DrawKg:0} | {d.Power:P0} | {b.Missile.Joules * d.Power:0}"; }
            // Only the bow that goes and the one that comes; he may have another in a different outfit.
            WeaponRow gone = was.First(b => !now.Contains(b)), come = now.FirstOrDefault(b => !was.Contains(b)) ?? now[0];
            text.AppendLine($"| {t.Name} | {t.Skill("Bow")} | {Draw.AbleKg(t.Skill("Bow")):0} | {Cells(gone)} | {Cells(come)} | {Hurts(gone)} | {Hurts(come)} |");
            Draw With(WeaponRow b) => Draw.Of(RangedList.Stats(b), t.Skill("Bow"));
            better.Add($"{t.Name}: " + string.Join(", ", bows.Values.Where(b => b.Item.ForSale && b.Item.Tier <= Math.Max(come.Item.Tier, gone.Item.Tier)).OrderByDescending(b => b.Missile.Joules * With(b).Power).Take(6)
                .Select(b => $"{b.Item.Name} (`{b.Item.Id}`, tier {b.Item.Tier}, {RangedList.Stats(b).DrawKg:0} kg) {b.Missile.Joules * With(b).Power:0} J at {With(b).Power:P0}")));
        }
        text.AppendLine("\nWhat would hit hardest in his hands, up to the tier of the old or new bow:\n\n" + string.Join("\n", better.Select(b => "- " + b)));
        text.AppendLine("\nStill below 70% of their bow's power after the change: " + string.Join(", ", all.Select(t => (t, Low: t.Sets.SelectMany(s => s.Values).Where(bows.ContainsKey).Select(id => Draw.Of(RangedList.Stats(bows[id]), t.Skill("Bow")).Power).DefaultIfEmpty(1f).Min())).Where(p => p.Low < 0.7f).Select(p => $"{p.t.Name} {p.Low:P0}").DefaultIfEmpty("nobody")) + ".");

        text.AppendLine("\n## New armour pieces\n\nBlows until the spot it is for is ruined, from the middle weapon of tier 4.\n\n| Piece | Slot | Points | kg | Tier | Price | The game's material | Counts as | Great axe | Great hammer | Axe | Mace | Sword | Instead of |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var hitters = Wearing.Hitters(weapons, 4).ToDictionary(h => h.Name, h => h.Blow);
        var pairs = changed.SelectMany(t => Pieces.SelectMany(slot => t.Sets.Where(s => s.ContainsKey(slot)).Select(s => s[slot]).Distinct()
            .Where(id => !old[t.Id].Sets.Any(s => s.TryGetValue(slot, out string was) && was == id))
            .Select(id => (New: id, Old: string.Join("+", old[t.Id].Sets.Where(s => s.ContainsKey(slot)).Select(s => s[slot]).Distinct().Where(o => !t.Sets.Any(s => s.TryGetValue(slot, out string n) && n == o))))))).ToList();
        string Row(string id, string instead)
        {
            if (!armour.TryGetValue(id, out ArmourRow a)) return $"| {id}: not found |";
            string B(string by) { float n = Wearing.Blows(hitters[by], Wearing.Of(a)); return n > 200f ? "-" : n.ToString("0.0"); }
            return $"| {a.Item.Name.Trim()} (`{id}`) | {a.Slot} | {a.Value:0} | {a.Kg:0.0} | {a.Item.Tier} | {a.Item.Price} | {a.Material} | {a.Piece.Material}{(a.Listed ? " (our table)" : "")} | {B("2h axe")} | {B("hammer")} | {B("axe")} | {B("mace")} | {B("sword")} | {instead} |";
        }
        foreach (var g in pairs.GroupBy(p => p.New)) text.AppendLine(Row(g.Key, string.Join(", ", g.SelectMany(p => p.Old.Split('+')).Where(o => o != "").Distinct())));
        text.AppendLine("\nWhat they replace:\n\n| Piece | Slot | Points | kg | Tier | Price | The game's material | Counts as | Great axe | Great hammer | Axe | Mace | Sword | |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (string id in pairs.SelectMany(p => p.Old.Split('+')).Where(o => o != "").Distinct()) text.AppendLine(Row(id, ""));

        text.AppendLine("\n## Whole outfits\n\nAverage over a type's outfits; the game's own prices. Loot: what one dead man's armour and arms bring by Gear's rules.\n\n| Soldier | Tier | Armour price | Armour tier | Weapon price | Weapon tier | Loot |\n|---|---|---|---|---|---|---|");
        foreach (Troop t in changed)
        {
            string Two(Func<Troop, float> of, string f) { float a = of(old[t.Id]), b = of(t); return a.ToString(f) == b.ToString(f) ? a.ToString(f) : $"{a.ToString(f)} → {b.ToString(f)}{(a > 0 && f == "0" ? $" ({b / a - 1f:+0%;-0%})" : "")}"; }
            IEnumerable<GameItem> In(Dictionary<string, string> s, bool armed) => s.Where(e => armed ? e.Key.StartsWith("Item") : Pieces.Contains(e.Key, StringComparer.OrdinalIgnoreCase)).Select(e => byId.TryGetValue(e.Value, out GameItem i) ? i : null).Where(i => i != null);
            float Gold(Troop who, bool armed) => who.Sets.Average(s => (float)In(s, armed).Sum(i => i.Price));
            float Tier(Troop who, bool armed) => who.Sets.Where(s => In(s, armed).Any()).Select(s => (float)In(s, armed).Average(i => Math.Max(1, i.Tier))).DefaultIfEmpty(0f).Average();
            float Loots(Troop who) => who.Sets.Average(s => In(s, true).Sum(i => OverhaulGear.Items.TryArm(i.Item, out ArmKind k) ? Tuning.DeadLeave * Supply.Price(k, Math.Max(1, i.Tier)) * Tuning.LootSellsFor : 0f)
                + (float)Spoils.Value(Spoils.Yield(new[] { (Dress.From(new List<IReadOnlyList<(Worn, int)>> { Dressed(s) }), 100, 0) }, true, 1f, () => 0.5f)) / 100f);
            IReadOnlyList<(Worn, int)> Dressed(Dictionary<string, string> s) => s.Where(e => Slots.ContainsKey(e.Key) && byId.ContainsKey(e.Value)).Select(e => (Slots[e.Key], Math.Max(1, byId[e.Value].Tier))).ToList();
            text.AppendLine($"| {t.Name} | {t.Tier} | {Two(x => Gold(x, false), "0")} | {Two(x => Tier(x, false), "0.0")} | {Two(x => Gold(x, true), "0")} | {Two(x => Tier(x, true), "0.0")} | {Two(Loots, "0")} |");
        }

        bool Heavy(Dictionary<string, string> s) => s.TryGetValue("Body", out string id) && armour.TryGetValue(id, out ArmourRow a) && a.Value >= Heaviest && a.Piece.Material is not (D.ArmourMaterial.Cloth or D.ArmourMaterial.Leather);
        // The body piece decides what "heaviest" is; what a chest really meets is body and shoulders together.
        float Chest(Dictionary<string, string> s) => new[] { "Body", "Cape" }.Sum(k => s.TryGetValue(k, out string id) && armour.TryGetValue(id, out ArmourRow a) ? a.Value : 0f);
        text.AppendLine($"\n## The heaviest: metal on the body with {Heaviest:0} points or more\n\n| Soldier | Tier | Outfits, before | After | Body and shoulders together, before | After |\n|---|---|---|---|---|---|");
        string Spread(Troop t) => $"{t.Sets.Min(Chest):0} to {t.Sets.Max(Chest):0}";
        foreach (Troop t in all.Where(t => t.Culture == "empire" || changed.Contains(t)).Where(t => t.Sets.Any(Heavy) || old[t.Id].Sets.Any(Heavy) || t.Sets.Max(Chest) >= Heaviest).OrderBy(t => t.Culture != "empire").ThenBy(t => t.Tier))
            text.AppendLine($"| {t.Name}{(changed.Contains(t) ? "" : " (unchanged)")} | {t.Tier} | {old[t.Id].Sets.Count(Heavy)} of {old[t.Id].Sets.Count} | {t.Sets.Count(Heavy)} of {t.Sets.Count} | {Spread(old[t.Id])} | {Spread(t)} |");
        var others = all.Where(t => t.Culture != "empire" && !changed.Contains(t) && t.Sets.Any(Heavy)).ToList();
        text.AppendLine($"\nOutside the Empire {others.Count} types still have it: " + string.Join(", ", others.Select(t => $"{t.Name} {t.Sets.Count(Heavy)}/{t.Sets.Count}")) + ".");
        File.WriteAllText(Path.Combine(folder, "outfits.md"), text.ToString());
        Console.WriteLine(text);
    }

    static readonly Dictionary<string, Worn> Slots = new Dictionary<string, Worn> { ["Head"] = OverhaulGear.Rules.Worn.Helmet, ["Body"] = OverhaulGear.Rules.Worn.BodyArmour, ["Cape"] = OverhaulGear.Rules.Worn.Shoulders, ["Gloves"] = OverhaulGear.Rules.Worn.Gloves, ["Leg"] = OverhaulGear.Rules.Worn.Boots };
}
