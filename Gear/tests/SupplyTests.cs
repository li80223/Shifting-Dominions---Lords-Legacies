using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;

static class SupplyTests
{
    static Source Town(float prosperity = 4000f, int known = -1, float ruin = 0f) => new Source { Place = Place.Town, Prosperity = prosperity, KnownTier = known, Devastation = ruin };
    static readonly Source Village = new Source { Place = Place.Village, KnownTier = -1 };

    static Stock Unit(int men, int armed, int tier, params ArmKind[] kinds)
    {
        var s = new Stock();
        foreach (ArmKind k in kinds) { s[k].Needed = men; s[k].InUse[tier - 1] = armed; }
        return s;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("13. Refilling from settlements");
        check(Town().Tier == 5 && Town(known: 2).Tier == 2 && Town(known: 0).Tier == 0 && Town(known: 9).Tier == 6, "without Technology a middle town gives tier 5; with it, what it says");
        check(Tuning.MadeFrom.Length == Arms.All.Length && Tuning.PriceOfKind.Length == Arms.All.Length, "every kind has a maker and a price");
        check(Supply.TierOf(Village, ArmKind.Sword) == 0 && Supply.TierOf(Village, ArmKind.Spear) == 1 && Supply.TierOf(Town(), ArmKind.Crossbow) == 5, "a village makes spears but no swords");
        check(Supply.PerDay(Town(ruin: 0.5f)) == 20 && Supply.PerDay(Town(ruin: 1f)) == 0 && Supply.PerDay(Town(ruin: 7f)) == 0, "a ruined town makes little or nothing");
        check(Enumerable.Range(1, 5).All(t => Arms.All.All(k => Supply.Price(k, t) < Supply.Price(k, t + 1))), "better arms cost more");

        Stock unit = Unit(60, 50, 3, ArmKind.Spear, ArmKind.Shield);
        Delivery got = Supply.Refill(unit, 3, Town(), 100000);
        check(unit.ShareArmed == 1f && got.Arms.Total == 20 && got.Arms[ArmKind.Spear, 3] == 10, "a unit is whole again after a day in town, with arms of its own tier");
        check(got.Gold == 10 * Supply.Price(ArmKind.Spear, 3) + 10 * Supply.Price(ArmKind.Shield, 3), $"it pays for what it got ({got.Gold} gold for 20 men's gear)");
        check(Supply.Refill(unit, 3, Town(), 100000).Gold == 0, "and buys nothing it doesn't need");

        unit = Unit(100, 0, 3, ArmKind.Sword); got = Supply.Refill(unit, 3, Town(), 100000);
        check(got.Arms.Total == 40 && unit.ShareArmed == 0.4f, "one day isn't enough for a hundred swords");
        unit = Unit(100, 0, 3, ArmKind.Sword); got = Supply.Refill(unit, 3, Town(), 500);
        check(got.Gold <= 500 && got.Arms.Total == 500 / Supply.Price(ArmKind.Sword, 3), "nor is a small purse");
        unit = Unit(10, 0, 3, ArmKind.Sword); got = Supply.Refill(unit, 3, Village, 100000);
        check(got.Arms.Total == 0 && unit.ShareArmed == 0f, "swordsmen find nothing in a village");
        unit = Unit(4, 0, 3, ArmKind.Mace); got = Supply.Refill(unit, 3, Village, 100000);
        check(got.Arms[ArmKind.Axe, 1] == 4 && unit.ShareArmed == 1f, "mace men get axes there, of tier 1");
        got = Supply.Refill(unit, 3, Town(), 100000);
        check(got.Arms[ArmKind.Mace, 3] == 4 && unit.AverageTier == 3f && unit[ArmKind.Mace].Armed == 4 && unit[ArmKind.Axe].Spare[0] == 4, "and proper maces again in the next town");
        unit = Unit(30, 30, 1, ArmKind.Spear); got = Supply.Refill(unit, 4, Town(), 100000);
        check(unit.AverageTier == 4f && unit[ArmKind.Spear].Spare[0] == 30, "far too poor arms are replaced, and kept as spares");
        unit = Unit(30, 30, 3, ArmKind.Spear); check(Supply.Refill(unit, 4, Town(), 100000).Arms.Total == 0, "one tier too low isn't worth the gold");
        unit = Unit(30, 0, 5, ArmKind.Sword); Supply.Refill(unit, 5, Town(900f), 100000);
        check(unit.ShareArmed == 1f && unit.AverageTier == 3f, "in a poor town a good unit gets what there is, and its tier sinks");

        Kit poor = Kit.From(new[] { new[] { (ArmKind.Mace, 2), (ArmKind.Shield, 4) }, new[] { (ArmKind.Mace, 3), (ArmKind.Shield, 4) } });
        unit = new Stock(); unit.Carry(poor, 20); Supply.Refill(unit, 6, Town(9000f), 100000);
        check(unit[ArmKind.Mace].InUse[1] == 20 && unit[ArmKind.Shield].InUse[3] == 20, "a tier 6 troop that carries tier 2 maces and tier 4 shields gets just those, not tier 6");
        unit = new Stock(); unit.Carry(poor, 20); var fine = new ArmPile(); fine.Add(ArmKind.Mace, 6, 50); fine.Add(ArmKind.Mace, 2, 20); Supply.FromLoot(fine, new[] { (unit, 6) });
        check(unit[ArmKind.Mace].InUse[1] == 20 && unit.TierOf(ArmKind.Axe, 6) == 2 && unit.TierOf(ArmKind.Bow, 6) == 6, "loot goes by the same tier, and so does a relative");
        var book = new GearBook(); book.Stocks["u"] = unit; var again = new GearBook();
        check(GearSave.Read(again, GearSave.Write(book)) == 0 && again.Stocks["u"][ArmKind.Shield].Tier == 4 && GearSave.Read(again, new[] { "s;v;Mace;5;0,0,0,0,0,0;0,0,0,0,0,0" }) == 0 && again.Stocks["v"][ArmKind.Mace].Tier == 0, "the tier is saved, and a line without it still reads");

        var arrows = new ArrowStock(); got = Supply.RefillArrows(arrows, 40, 30, 3, Town(), 100000);
        check(arrows[ArrowKind.Bodkin] == 2000 && got.Arrows == 2000, "a town makes 2,000 arrows a day, with points for good units");
        got = Supply.RefillArrows(arrows, 40, 30, 3, Town(), 100000); check(arrows.Total == 3600, "up to three quivers a man");
        arrows = new ArrowStock(); got = Supply.RefillArrows(arrows, 40, 30, 3, Village, 10); check(arrows[ArrowKind.Plain] == 50 && got.Gold == 10, "a village has plain ones, as far as the money goes");
        check(Supply.RefillArrows(new ArrowStock(), 40, 20, 3, Village, 1000, true).Bolts == 0, "but no bolts");

        Console.WriteLine("14. Loot into spares");
        var loot = new ArmPile(); loot.Add(ArmKind.Spear, 3, 20); loot.Add(ArmKind.Spear, 1, 40); loot.Add(ArmKind.Bow, 3, 10);
        Stock first = Unit(40, 30, 3, ArmKind.Spear), second = Unit(40, 40, 1, ArmKind.Spear); int total = loot.Total + first.Total + second.Total;
        int taken = Supply.FromLoot(loot, new[] { (first, 3), (second, 2) });
        check(first.ShareArmed == 1f && first.AverageTier == 3f, "men without arms get the good ones first");
        check(loot[ArmKind.Bow, 3] == 10 && loot.Total + first.Total + second.Total == total && taken == 70 - loot.Total, $"spearmen take no bows, and nothing is lost ({loot.Total} left to sell)");
        check(first[ArmKind.Spear].Spare.Sum() <= 10 && second[ArmKind.Spear].Spare.Sum() <= 50, "each keeps a reserve, not a mountain");
        var random = new Random(9); bool whole = true;
        for (int i = 0; i < 3000 && whole; i++)
        {
            var pile = new ArmPile(); for (int j = 0; j < 12; j++) pile.Add(Arms.All[random.Next(Arms.All.Length)], random.Next(1, 7), random.Next(20));
            ArmKind a = Arms.All[random.Next(Arms.All.Length)], b = Arms.All[random.Next(Arms.All.Length)];
            Stock u = Unit(30, random.Next(31), random.Next(1, 7), a), v = Unit(20, random.Next(21), random.Next(1, 7), b, a);
            int n = pile.Total + u.Total + v.Total; float armed = u.ShareArmed;
            Supply.FromLoot(pile, new[] { (u, random.Next(1, 7)), (v, random.Next(1, 7)) });
            whole = n == pile.Total + u.Total + v.Total && u.ShareArmed >= armed;
            int gold = random.Next(3000), have = u.Total; Delivery d = Supply.Refill(u, random.Next(1, 7), Town(random.Next(6000)), gold);
            whole &= d.Gold <= gold && u.Total == have + d.Arms.Total && d.Arms.Total <= 40;
        }
        check(whole, "3,000 random units and piles: nothing appears or vanishes, nobody ends up worse armed, no purse is overdrawn");
    }
}
