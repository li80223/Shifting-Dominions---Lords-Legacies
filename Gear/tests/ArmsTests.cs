using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;

static class ArmsTests
{
    static ArmUse U(string kind, bool two = false, bool cuts = false) => new ArmUse { Class = kind, TwoHanded = two, SwingCuts = cuts };
    static ArmKind? Kind(params ArmUse[] uses) => Arms.TryKind(uses, out ArmKind k) ? k : (ArmKind?)null;

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("11. Kinds of arms");
        check(Kind(U("OneHandedPolearm"), U("TwoHandedPolearm", true)) == ArmKind.Spear && Kind(U("TwoHandedPolearm", true)) == ArmKind.LongSpear && Kind(U("OneHandedPolearm", false, true), U("TwoHandedPolearm", true, true)) == ArmKind.Polearm, "spears for one hand, for two, and bladed ones are told apart");
        check(Kind(U("TwoHandedSword", true), U("OneHandedSword")) == ArmKind.Sword && Kind(U("TwoHandedSword", true)) == ArmKind.GreatSword, "a sword that can be held in one hand goes with a shield");
        check(Kind(U("OneHandedPolearm"), U("Javelin")) == ArmKind.Javelin && Kind(U("Dagger"), U("ThrowingKnife")) == ArmKind.ThrowingKnife, "what can be thrown is thrown");
        check(Kind(U("Arrow")) == null && Kind(U("Boulder")) == null && Kind() == null && !Arms.TryKind(null, out _), "ammunition and stones aren't arms");
        check(Arms.CanStandIn(ArmKind.Mace, ArmKind.Axe) && Arms.CanStandIn(ArmKind.Polearm, ArmKind.LongSpear) && !Arms.CanStandIn(ArmKind.LongSpear, ArmKind.Spear) && !Arms.CanStandIn(ArmKind.GreatAxe, ArmKind.Axe) && !Arms.CanStandIn(ArmKind.Axe, ArmKind.Sword), "only the same skill and the same hands can stand in");
        check(Arms.All.Where(k => k != ArmKind.Dagger).All(k => !Arms.CanStandIn(ArmKind.Dagger, k)) && Arms.All.Where(k => k != ArmKind.Sling).All(k => !Arms.CanStandIn(k, ArmKind.Sling)), "daggers and slings only by their own kind");

        Console.WriteLine("12. A unit's stock");
        var unit = new Stock();
        unit[ArmKind.Axe].Needed = 20; unit[ArmKind.Axe].InUse[2] = 14; unit[ArmKind.Mace].Needed = 10; unit[ArmKind.Mace].InUse[2] = 10;
        unit.AddSpares(ArmKind.Axe, 1, 2); unit.AddSpares(ArmKind.Mace, 3, 3); unit.AddSpares(ArmKind.GreatAxe, 3, 50); unit.AddSpares(ArmKind.Sword, 3, 50);
        int all = unit.Total;
        check(unit.Refill(3) == 5 && unit[ArmKind.Axe].InUse[0] == 2 && unit[ArmKind.Mace].Armed == 13, "poorer axes go before good maces, then maces stand in");
        check(unit.Missing(ArmGroup.OneHandedBlunt) == 1 && Math.Abs(unit.ShareArmed - 29f / 30f) < 1e-6f && unit[ArmKind.GreatAxe].Spare[2] == 50, "great axes and swords don't help a shield man with an axe");
        unit.AddSpares(ArmKind.Axe, 3, 4); unit.Refill(3);
        check(unit.Missing(ArmGroup.OneHandedBlunt) == 0 && unit.Improve(3) == 2 && unit[ArmKind.Axe].InUse[0] == 0 && unit[ArmKind.Axe].Spare[0] == 2 && unit.Total == all + 4, "better spares are swapped in, and the poor ones kept");
        check(unit.Improve(3) == 0, "and that ends");
        unit.AddSpares(ArmKind.Axe, 6, 5);
        check(unit.Improve(3) == 0 && unit[ArmKind.Axe].Spare[5] == 5, "far better arms wait for a promotion");

        unit.Resize(new Dictionary<ArmKind, int> { [ArmKind.Axe] = 10, [ArmKind.Mace] = 10 });
        check(unit[ArmKind.Axe].Armed + unit[ArmKind.Mace].Armed == 20 && unit[ArmKind.Mace].Armed == 10 && unit.Total == all + 9, "when men leave, their arms stay as spares");
        Kit axemen = Kit.From(new[] { new[] { (ArmKind.Axe, 4), (ArmKind.Shield, 4) } });
        int before = unit.Total; float tier = unit.AverageTier;
        check(unit.CanEquip(axemen, 20, 20) == 0 && unit.TryEquip(axemen, 10, 20) == null && unit.Total == before && unit.AverageTier == tier && unit[ArmKind.Axe].Needed == 10, "without shields there is no promotion, and nothing is taken");
        unit.AddSpares(ArmKind.Shield, 4, 8); unit.AddSpares(ArmKind.Mace, 5, 7);
        check(unit.CanEquip(axemen, 20, 20) == 8 && unit.CanEquip(axemen, 5, 20) == 5 && unit.Total == before + 15 && unit.AverageTier == tier, "shields for eight: eight can be promoted, and asking takes nothing");
        check(unit.TryEquip(axemen, 9, 20) == null && unit.Total == before + 15, "nine can't, and then nobody is");
        Stock up = unit.TryEquip(axemen, 8, 20);
        check(up != null && up.ShareArmed == 1f && up.AverageTier >= 4f && up.Total == 16 && up.Total + unit.Total == before + 15, $"eight get arms of tier 4 or better (average {up.AverageTier:0.0})");
        check(unit[ArmKind.Axe].Needed + unit[ArmKind.Mace].Needed == 12 && unit.ShareArmed == 1f, "the twelve who stay keep theirs");

        Console.WriteLine("12b. Men move between units");
        var from = new Stock(); from[ArmKind.Spear].Needed = 40; from[ArmKind.Spear].Tier = 3; from[ArmKind.Spear].InUse[2] = 20; from[ArmKind.Spear].InUse[0] = 16; from.AddSpares(ArmKind.Spear, 2, 8); from.Arrows.Add(ArrowKind.Plain, 100);
        Stock part = from.Split(10, 40);
        check(part[ArmKind.Spear].Needed == 10 && part[ArmKind.Spear].InUse[2] == 5 && part[ArmKind.Spear].InUse[0] == 4 && part[ArmKind.Spear].Spare[1] == 2 && part.Arrows.Total == 25 && part[ArmKind.Spear].Tier == 3, "a quarter of the men take a quarter of the good arms, the poor ones, the spares and the arrows");
        check(from[ArmKind.Spear].Needed == 30 && from[ArmKind.Spear].Armed == 27 && from.Arrows.Total == 75, "the rest stays");
        from.Join(part); check(from[ArmKind.Spear].Needed == 40 && from.Total == 44 && from.Arrows.Total == 100 && from[ArmKind.Spear].InUse[2] == 20, "back together, all is as before");
        part = from.Split(99, 40); check(part.Total == 44 && from.Total == 0 && from[ArmKind.Spear].Needed == 0 && part.Split(0, 40).Total == 0 && part.Split(3, 0).Total == 0, "all men take everything; nobody takes nothing");

        var random = new Random(5); bool whole = true; string what = "";
        for (int i = 0; i < 20000 && whole; i++)
        {
            var s = i % 50 == 0 ? unit = new Stock() : unit;
            ArmKind k = Arms.All[random.Next(Arms.All.Length)]; int t = random.Next(1, 7), n = random.Next(12), total = s.Total, change = 0;
            switch (random.Next(7))
            {
                case 0: s.AddSpares(k, t, n); change = n; break;
                case 1: change = -s.Break(k, t, n); break;
                case 2: s.Refill(t); break;
                case 3: s.Improve(t); break;
                case 4: s.Resize(new Dictionary<ArmKind, int> { [k] = n, [ArmKind.Axe] = n / 2, [ArmKind.Mace] = 3 }); break;
                case 5: { Stock e = s.TryEquip(Kit.From(new[] { new[] { (k, t) }, new[] { (k, t), (ArmKind.Spear, 1) } }), n, n + random.Next(9)); change = e == null ? 0 : -e.Total; if (e != null && e.ShareArmed < 1f) change = 1 << 20; break; }
                default: { Stock e = s.Split(n, n + random.Next(9)); if (random.Next(2) == 0) s.Join(e); else change = -e.Total; break; }
            }
            whole = s.Total == total + change && s.Racks.All(r => r.Value.InUse.Concat(r.Value.Spare).All(v => v >= 0))
                && s.Racks.GroupBy(r => Arms.GroupOf(r.Key)).All(g => g.Sum(r => r.Value.Armed) <= g.Sum(r => r.Value.Needed));
            if (!whole) what = $" (step {i})";
        }
        check(whole, "20,000 random changes neither create nor lose an arm, nor arm a man twice" + what);
    }
}
