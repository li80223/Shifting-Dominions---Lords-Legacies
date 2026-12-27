using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OverhaulGear.Rules;
using TaleWorlds.Core;
using D = OverhaulDamage.Rules;

/// <summary>Every bow, crossbow, arrow and thrown weapon under Gear's ranged rules, who can use them, and what looks wrong.</summary>
static class RangedList
{
    public static RangedStats Stats(WeaponRow r) => OverhaulGear.Items.Ranged(r.Use);

    static ArrowKind Kind(WeaponRow r) => ArrowHead.KindOf(r.Item.Id, r.Item.Name, r.Use.ThrustDamageType == DamageTypes.Blunt);

    /// <summary>Damage's rules, with what an arrow's head changes.</summary>
    static float Hit(Blow blow, float power, ArrowHead head, Suit suit) => Hits.TryMissile(blow.With(joules: power, sharpness: head.Sharpness), head.Wound, suit.Piece);

    public static string Text(List<WeaponRow> weapons, List<Suit> suits, List<Troop> troops, Action<bool, string, string> check)
    {
        var text = new StringBuilder("# Ranged weapons under Gear's rules\n\n");
        var bows = weapons.Where(w => w.Class == "Bow" && !w.Siege).OrderBy(w => Stats(w).DrawKg).ToList();
        var crossbows = weapons.Where(w => w.Class == "Crossbow" && !w.Siege).OrderBy(w => Stats(w).DrawKg).ToList();
        var odd = new List<string>();
        string Full(WeaponRow w) => string.Join(" / ", suits.Select(s => $"{Hits.Try(w.Missile, s.Piece).Damage:0}"));

        text.AppendLine("## Bows\n\nDamage: full draw, middle arrow, on " + string.Join(", ", suits.Select(s => s.Name)) + ".\n");
        text.AppendLine("| Bow | Tier | J | Draw kg (pounds) | Skill to draw it fully | Power at skill 50 / 100 / 200 | Shake | Steady s | Breath a second | Ready s | Damage |\n|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (WeaponRow w in bows)
        {
            RangedStats b = Stats(w); Draw a = Draw.Of(b, 100);
            int need = Enumerable.Range(0, 331).FirstOrDefault(s => Draw.Of(b, s).Power >= 1f, -1);
            text.AppendLine($"| {w.Item.Name}{(w.Item.ForSale ? "" : " *")} | {w.Item.Tier} | {b.EnergyJ:0} | {b.DrawKg:0} ({b.DrawKg * 2.2046f:0}) | {(need < 0 ? "nobody" : need)} | {Draw.Of(b, 50).Power:P0} / {a.Power:P0} / {Draw.Of(b, 200).Power:P0} | {a.Shake:0.00} | {a.SteadySeconds:0.0} | {a.BreathHolding:0} | {a.ReadySeconds:0.0} | {Full(w)} |");
            if (need < 0) odd.Add($"{w.Item.Name}: no skill is enough to draw {b.DrawKg:0} kg");
        }
        text.AppendLine("\nShake, steady moment, breath and time at bow skill 100. * = not for sale.\n\n## Crossbows\n");
        text.AppendLine("| Crossbow | Tier | J | Draw kg (pounds) | Spanned by | Walking | Mounted | Reload s at skill 50 / 100 / 200 | Damage |\n|---|---|---|---|---|---|---|---|---|");
        foreach (WeaponRow w in crossbows)
        {
            RangedStats b = Stats(w);
            text.AppendLine($"| {w.Item.Name}{(w.Item.ForSale ? "" : " *")} | {w.Item.Tier} | {b.EnergyJ:0} | {b.DrawKg:0} ({b.DrawKg * 2.2046f:0}) | {b.Spanning} | {(b.ReloadWalking ? "yes" : "no")} | {(b.ReloadMounted ? "yes" : "no")} | {Draw.Of(b, 50).ReadySeconds:0.0} / {Draw.Of(b, 100).ReadySeconds:0.0} / {Draw.Of(b, 200).ReadySeconds:0.0} | {Full(w)} |");
        }

        var ammo = weapons.Where(w => w.Class is "Arrow" or "Bolt" && !w.Siege).OrderBy(w => w.Class).ThenBy(w => Kind(w)).ThenBy(w => w.Item.Tier).ToList();
        text.AppendLine("\n## Arrows and bolts\n\n| Name | Kind | Tier | In a quiver | Added J | g |\n|---|---|---|---|---|---|");
        foreach (WeaponRow w in ammo)
            text.AppendLine($"| {w.Item.Name}{(w.Item.ForSale ? "" : " *")} | {Kind(w)} | {w.Item.Tier} | {w.Use.MaxDataValue} | {w.Use.ThrustDamage * Tuning.JoulesPerRangedDamage:0.0} | {w.Kg * 1000:0} |");

        WeaponRow middle = weapons.Where(w => w.Ordinary && w.Class == "Bow").OrderBy(w => w.Missile.Joules).ThenBy(w => w.Item.Id).ToList() is var l ? l[l.Count / 2] : null, strong = bows.Last(b => b.Item.ForSale), bolt = crossbows.Last(b => b.Item.ForSale);
        text.AppendLine("\nThe same shot with each head, fully drawn:\n\n| Shot | Head | " + string.Join(" | ", suits.Select(s => s.Name)) + " |\n|---|---|" + string.Concat(suits.Select(_ => "---|")));
        foreach (WeaponRow w in new[] { middle, strong, bolt })
            foreach (ArrowKind k in new[] { ArrowKind.Plain, ArrowKind.Bodkin, ArrowKind.Broadhead })
                text.AppendLine($"| {w.Item.Name}, {w.Missile.Joules:0} J | {k} | " + string.Join(" | ", suits.Select(s => $"{Hit(w.Missile, 1f, ArrowHead.Of(k), s):0}")) + " |");

        // Who is given a bow he can't draw?
        var byId = weapons.Where(w => w.Class is "Bow" or "Crossbow").GroupBy(w => w.Item.Id).ToDictionary(g => g.Key, g => g.First());
        var archers = troops.Select(t => (Troop: t, Bow: t.Sets.SelectMany(s => s.Values).Where(byId.ContainsKey).Select(id => byId[id]).Where(w => w.Class == "Bow").OrderByDescending(w => Stats(w).DrawKg).FirstOrDefault())).Where(p => p.Bow != null).ToList();
        text.AppendLine($"\n## Soldiers and their bows\n\n{archers.Count} soldier types carry a bow. Their own skill, the heaviest bow they may get, no strength branch.\n\n| Soldier | Level | Bow skill | Bow | Effort | Power | On bare / leather / mail |\n|---|---|---|---|---|---|---|");
        foreach (var (t, w) in archers.OrderByDescending(p => Draw.Of(Stats(p.Bow), p.Troop.Skill("Bow")).Effort))
        {
            Draw d = Draw.Of(Stats(w), t.Skill("Bow"));
            text.AppendLine($"| {t.Name} | {t.Level} | {t.Skill("Bow")} | {w.Item.Name} | {d.Effort:0.00} | {d.Power:P0} | {Hits.Try(w.Missile.With(d.Power), suits[0].Piece).Damage:0} / {Hits.Try(w.Missile.With(d.Power), suits[2].Piece).Damage:0} / {Hits.Try(w.Missile.With(d.Power), suits[3].Piece).Damage:0} |");
        }
        int weak = archers.Count(p => Draw.Of(Stats(p.Bow), p.Troop.Skill("Bow")).Power < 0.7f);
        text.AppendLine($"\n{weak} of them get less than 70% of their bow's power.");

        // The game also gives each missile a speed. With the weight of the missile that is an energy too, and it should be near Damage's.
        text.AppendLine("\n## Energy from the game's own speed and weight, against Damage's\n\n| Weapon | Missile g | m/s | J by speed | J in Damage | Ratio |\n|---|---|---|---|---|---|");
        foreach (WeaponRow w in weapons.Where(w => w.Missile != null && !w.Siege && w.Item.ForSale).OrderBy(w => w.Class).ThenBy(w => w.Missile.Joules))
        {
            float speed = w.Use.MissileSpeed, joules = 0.5f * w.Missile.MassKg * speed * speed, ratio = joules / w.Missile.Joules;
            text.AppendLine($"| {w.Item.Name} ({w.Class}) | {w.Missile.MassKg * 1000:0} | {speed:0} | {joules:0} | {w.Missile.Joules:0} | {ratio:0.0} |");
            if (ratio < 0.5f || ratio > 2f) odd.Add($"{w.Item.Name} ({w.Class}): {joules:0} J by its speed and weight, {w.Missile.Joules:0} J by its damage");
        }
        foreach (WeaponRow w in bows.Where(w => w.Kg < 0.25f)) odd.Add($"{w.Item.Name}: weighs {w.Kg:0.0} kg with a draw of {Stats(w).DrawKg:0} kg");
        foreach (WeaponRow w in bows.Concat(crossbows).Where(w => w.Item.ForSale))
        {
            var better = (w.Class == "Bow" ? bows : crossbows).Where(o => o.Item.ForSale && o.Item.Tier <= w.Item.Tier - 2 && Stats(o).EnergyJ >= Stats(w).EnergyJ).ToList();
            if (better.Count > 0) odd.Add($"{w.Item.Name} (tier {w.Item.Tier}) is no stronger than {string.Join(", ", better.Select(o => $"{o.Item.Name} (tier {o.Item.Tier})"))}");
        }
        foreach (WeaponRow w in ammo.Where(w => w.Item.ForSale && w.Kg < 0.045f && w.Use.ThrustDamage >= 4)) odd.Add($"{w.Item.Name}: among the strongest, but only {w.Kg * 1000:0} g");
        text.AppendLine("\n## What looks wrong\n\n" + string.Join("\n", odd.Select(o => "- " + o)));

        check(bows.Concat(crossbows).All(w => Math.Abs(Stats(w).EnergyJ - w.Use.ThrustDamage * D.Tuning.JoulesPerMissileDamage) < 0.01f), "a bow's power is the one Damage reads from the item", "");
        check(bows.Where(b => b.Item.ForSale).All(w => Stats(w).DrawKg is > 20f and < 80f) && crossbows.All(w => Stats(w).DrawKg is > 80f and < 400f), "every draw weight is one that real bows and crossbows had", "");
        check(bows.All(w => Draw.Of(Stats(w), 300).Power == 1f), "a master can draw every bow fully", "");
        check(crossbows.Select(w => Stats(w).Spanning).Distinct().Count() == 3 && crossbows.All(w => !Stats(w).ReloadMounted || (w.Use.WeaponFlags & WeaponFlags.CantReloadOnHorseback) == 0), "all three ways to span a crossbow occur, and none is allowed in the saddle that the game forbids", "");
        float On(WeaponRow w, ArrowKind k, int suit) => Hit(w.Missile, 1f, ArrowHead.Of(k), suits[suit]);
        check(new[] { middle, strong, bolt }.All(w => On(w, ArrowKind.Broadhead, 0) > On(w, ArrowKind.Plain, 0) && On(w, ArrowKind.Plain, 0) > On(w, ArrowKind.Bodkin, 0)), "on a bare chest broad heads are best and points worst", "");
        check(On(strong, ArrowKind.Bodkin, 3) > On(strong, ArrowKind.Plain, 3) && On(strong, ArrowKind.Plain, 3) > On(strong, ArrowKind.Broadhead, 3), "on mail it is the other way round", "");
        check(ammo.Count(w => Kind(w) == ArrowKind.Bodkin) >= 4 && ammo.Any(w => Kind(w) == ArrowKind.Broadhead) && ammo.Any(w => Kind(w) == ArrowKind.Fire), "the names give every kind of arrow at least one item", "");
        check(archers.Count > 20, "soldiers with bows were found", archers.Count + "");
        return text.ToString();
    }
}
