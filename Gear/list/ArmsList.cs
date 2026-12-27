using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OverhaulGear.Rules;

/// <summary>What every soldier type carries, who can supply it, and what beating it yields.</summary>
static class ArmsList
{
    public static string Text(List<GameItem> items, List<Troop> troops, Action<bool, string, string> check)
    {
        var text = new StringBuilder("# Arms, supply and loot under Gear's rules\n\n");
        var arms = items.Select(i => (Item: i, Known: OverhaulGear.Items.TryArm(i.Item, out ArmKind k), Kind: k)).Where(a => a.Known).ToDictionary(a => a.Item.Id, a => (a.Item, a.Kind));
        text.AppendLine("## Items for sale by kind and tier\n\n| Kind | Swaps with | 1 | 2 | 3 | 4 | 5 | 6 |\n|---|---|---|---|---|---|---|---|");
        foreach (ArmKind k in Arms.All)
            text.AppendLine($"| {k} | {string.Join(", ", Arms.All.Where(o => o != k && Arms.CanStandIn(o, k)))} | " + string.Join(" | ", Enumerable.Range(1, 6).Select(t => arms.Values.Count(a => a.Kind == k && a.Item.ForSale && a.Item.Tier == t))) + " |");

        var kits = troops.Select(t => (Troop: t, Kit: Kit.From(t.Sets.Select(s => (IReadOnlyList<(ArmKind, int)>)s.Where(e => e.Key.StartsWith("Item") && arms.ContainsKey(e.Value)).Select(e => (arms[e.Value].Kind, Math.Max(1, arms[e.Value].Item.Tier))).ToList()).ToList()))).ToList();
        text.AppendLine($"\n## Soldiers ({kits.Count} types)\n\nArms per man, their average tier, what one dead man leaves (gold), and the value the normal game aims at for him.\n\n| Soldier | Level | Tier | Arms per man | Arms tier | Leaves | Normal game |\n|---|---|---|---|---|---|---|");
        float Leaves(Kit kit) => kit.PerMan.Sum(p => p.Value * Tuning.DeadLeave * Supply.Price(p.Key.Kind, p.Key.Tier) * Tuning.LootSellsFor);
        foreach (var (t, kit) in kits.OrderBy(k => k.Troop.Culture).ThenBy(k => k.Troop.Level).ThenBy(k => k.Troop.Id))
            text.AppendLine($"| {t.Name} | {t.Level} | {t.Tier} | " + string.Join(", ", kit.PerMan.GroupBy(p => p.Key.Kind).Select(g => $"{g.Key} {g.Sum(p => p.Value):0.##}")) + $" | {kit.Tier:0.0} | {Leaves(kit):0} | {7.25f * t.Level * t.Level:0} |");

        text.AppendLine("\n## By soldier tier\n\n| Tier | Types | Middle arms tier | Lowest-highest | A dead man leaves | Days in a tier 5 town to arm 60 from nothing | Gold for that | Tier then, above what they carry in the game (worst) | The same, going by the soldier's tier |\n|---|---|---|---|---|---|---|---|---|");
        var town = new Source { Place = Place.Town, KnownTier = 5 };
        foreach (var g in kits.Where(k => k.Kit.Tier > 0f).GroupBy(k => k.Troop.Tier).OrderBy(g => g.Key))
        {
            var bills = g.Select(k => Arm(k.Kit, 60, k.Troop.Tier, town)).ToList();
            text.AppendLine($"| {g.Key} | {g.Count()} | {Rows.Median(g.Select(k => k.Kit.Tier)):0.0} | {g.Min(k => k.Kit.Tier):0.0}-{g.Max(k => k.Kit.Tier):0.0} | {Rows.Median(g.Select(k => Leaves(k.Kit))):0} | {Rows.Median(bills.Select(b => (float)b.Days)):0} | {Rows.Median(bills.Select(b => (float)b.Gold)):0} | {Over(false)} | {Over(true)} |");
            string Over(bool byTroop) { var o = g.Select(k => Arm(k.Kit, 60, k.Troop.Tier, town, byTroop).Arms - k.Kit.Tier).ToList(); return $"{Rows.Median(o):+0.0;-0.0;0.0} ({o.Max():+0.0;-0.0;0.0})"; }
        }

        var never = new List<string>(); var village = new Source { Place = Place.Village, KnownTier = -1 }; int byVillage = 0;
        foreach (var (t, kit) in kits)
        {
            if (Arm(kit, 60, t.Tier, town).Share < 1f) never.Add(t.Id);
            if (Arm(kit, 60, t.Tier, village).Share >= 1f) byVillage++;
        }
        text.AppendLine($"\nA tier 5 town can arm {kits.Count - never.Count} of {kits.Count} types completely, a village {byVillage}.");

        // Horses aren't built by the list; their category in the game's files says roughly how good they are.
        var horses = GameFiles.HorseTiers();
        var slots = new Dictionary<string, Worn> { ["Head"] = Worn.Helmet, ["Body"] = Worn.BodyArmour, ["Cape"] = Worn.Shoulders, ["Gloves"] = Worn.Gloves, ["Leg"] = Worn.Boots, ["HorseHarness"] = Worn.Harness, ["Horse"] = Worn.Horse };
        var byId = items.ToDictionary(i => i.Id, i => Math.Max(1, i.Tier));
        var unworn = new HashSet<string>();
        Dress Wears(Troop t) => Dress.From(t.Sets.Select(s => (IReadOnlyList<(Worn, int)>)s.Where(e => slots.ContainsKey(e.Key)).Select(e =>
        {
            int tier = 1;
            if (!(e.Key == "Horse" ? horses : byId).TryGetValue(e.Value, out tier)) { unworn.Add(e.Value); tier = 1; }
            return (slots[e.Key], tier);
        }).ToList()).ToList());

        text.AppendLine("\n## Money from 100 beaten men: 40 dead, 20 captured, 40 fled\n\nMiddle soldier type, sold to a trader.\n\n| Tier | On foot: arms | Armour | Mounted types | Mounted: arms | Armour and harness | Horses |\n|---|---|---|---|---|---|---|");
        foreach (var g in kits.GroupBy(k => k.Troop.Tier).OrderBy(g => g.Key))
        {
            var sums = g.Select(k => { SpoilPile p = Spoils.Yield(new[] { (Wears(k.Troop), 40, 20) }, true, 1f, () => 0.5f); var h = new SpoilPile(); for (int t = 1; t <= 6; t++) h.Add(Worn.Horse, t, p[Worn.Horse, t]);
                return (Arms: (float)Loot.Value(Loot.Yield(new[] { new Fallen { Kit = k.Kit, Dead = 40, Captured = 20, Fled = 40 } }, true, 1f, () => 0.5f)), Horse: (float)Spoils.Value(h), All: (float)Spoils.Value(p)); }).ToList();
            var foot = sums.Where(s => s.Horse == 0f).ToList(); var riders = sums.Where(s => s.Horse > 0f).ToList();
            string M(List<(float Arms, float Horse, float All)> l, Func<(float Arms, float Horse, float All), float> f) => l.Count == 0 ? "-" : $"{Rows.Median(l.Select(f)):0}";
            text.AppendLine($"| {g.Key} | {M(foot, s => s.Arms)} | {M(foot, s => s.All)} | {riders.Count} | {M(riders, s => s.Arms)} | {M(riders, s => s.All - s.Horse)} | {M(riders, s => s.Horse)} |");
        }
        check(unworn.Count == 0, "everything soldiers wear and ride was found", string.Join(", ", unworn.Take(12)));

        var one = kits.Where(k => k.Troop.Tier == 3 && k.Kit.Tier > 0f).OrderBy(k => k.Troop.Id).ToList();
        text.AppendLine("\n## A victory over 100 tier 3 men: 40 dead, 20 captured, 40 fled\n\n| Losers | Loot | For sale |\n|---|---|---|");
        foreach (var (t, kit) in one)
        {
            ArmPile pile = Loot.Yield(new[] { new Fallen { Kit = kit, Dead = 40, Captured = 20, Fled = 40 } }, true, 1f, () => 0.5f);
            text.AppendLine($"| {t.Name} | " + string.Join(", ", Arms.All.Where(k => pile.Of(k) > 0).Select(k => $"{pile.Of(k)} {k}")) + $" | {Loot.Value(pile)} gold |");
        }

        check(kits.Count(k => k.Kit.Tier > 0f) > 150, "soldiers' arms were found", kits.Count(k => k.Kit.Tier > 0f) + "");
        var unknown = troops.SelectMany(t => t.Sets).SelectMany(s => s.Where(e => e.Key.StartsWith("Item")).Select(e => e.Value)).Distinct().Where(id => !arms.ContainsKey(id) && !items.Any(i => i.Id == id && i.Uses.Any(u => u.IsAmmo || u.WeaponClass is TaleWorlds.Core.WeaponClass.Stone or TaleWorlds.Core.WeaponClass.SlingStone))).ToList();
        check(unknown.Count == 0, "every weapon a soldier carries has a kind", string.Join(", ", unknown.Take(12)));
        var over = kits.Where(k => k.Kit.Tier > 0f && Arm(k.Kit, 60, k.Troop.Tier, town).Arms > k.Kit.Tier + 0.5f).Select(k => k.Troop.Id).ToList();
        check(over.Count == 0, "no refilled unit ends up more than half a tier above what it carries in the game", string.Join(", ", over.Take(12)));
        check(never.Count == 0, "a tier 5 town can arm every type of soldier", string.Join(", ", never.Take(12)));
        return text.ToString();

        (int Days, int Gold, float Share, float Arms) Arm(Kit kit, int men, int tier, Source from, bool byTroop = false)
        {
            var unit = new Stock(); if (byTroop) unit.Resize(kit.Needed(men)); else unit.Carry(kit, men);
            int days = 0, gold = 0;
            while (unit.ShareArmed < 1f && days < 60) { Delivery d = Supply.Refill(unit, tier, from, 1000000); if (d.Arms.Total == 0) break; days++; gold += d.Gold; }
            return (days, gold, unit.ShareArmed, unit.AverageTier);
        }
    }
}
