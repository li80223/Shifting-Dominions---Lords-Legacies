using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulTechnology.Rules;

static partial class Program
{
    static readonly Good[] AllGoods = (Good[])Enum.GetValues(typeof(Good));

    /// <summary>A market of a town with this prosperity, holding this share of the usual stock.</summary>
    static Market Shelves(float prosperity, float share)
    {
        var m = new Market();
        m.Consume(prosperity, 0f);
        foreach (Good g in new[] { Good.Ore, Good.Fibre, Good.Hides }) m.SetWorkNeed(g, 5f);
        foreach (Good g in AllGoods) { m.Take(g, 1e9f); m.Add(g, m.Enough(g) * share); }
        for (int i = 0; i < 60; i++) m.Reprice();
        return m;
    }

    static void Economy()
    {
        Console.WriteLine("16. Prices");
        Check(AllGoods.All(g => Tuning.Info(g).Value > 0f && Tuning.Info(g).Low < 1f && Tuning.Info(g).High > 1f), "every good has a value and a range around it");
        Market usual = Shelves(3400f, 1f), scarce = Shelves(3400f, 0.1f), empty = Shelves(3400f, 0f), full = Shelves(3400f, 50f);
        Check(AllGoods.All(g => Math.Abs(usual.Dearness(g) - 1f) < 0.01f), "the usual stock means the usual price");
        Check(AllGoods.All(g => scarce.Dearness(g) > 2.5f && full.Dearness(g) < 0.6f), "scarcity and plenty are both felt");
        Check(AllGoods.All(g => empty.Dearness(g) <= Tuning.Info(g).High + 0.001f && full.Dearness(g) >= Tuning.Info(g).Low - 0.001f), "but no price leaves its range, even on empty shelves");
        Tuning.Choice.NarrowGearPrices = true;
        Check(Near(Shelves(3400f, 0f).Dearness(Good.FineArmour), 1.3f) && Shelves(3400f, 0f).Dearness(Good.Ore) > 3f, "option: with the game's rule, gear is never dearer than 1.3 times");
        Tuning.Choice = new Options();

        Console.WriteLine("17. Using things up");
        Market peace = Shelves(3400f, 1f), war = Shelves(3400f, 1f);
        float ore = peace.Stock(Good.Ore);
        Check(Near(peace.Consume(3400f, 0f), 1f) && peace.Stock(Good.Ore) == ore, "people eat, and leave the workshops' ore alone");
        war.Consume(3400f, 1f);
        Check(war.Stock(Good.PlainWeapons) < peace.Stock(Good.PlainWeapons) && war.Need(Good.Horses) > peace.Need(Good.Horses), "war uses up arms and horses");
        Check(Shelves(3400f, 0f).Consume(3400f, 0f) == 0f, "empty shelves feed nobody");
        for (int i = 0; i < 500; i++) war.Consume(5000f, 1f);
        Check(AllGoods.All(g => war.Stock(g) >= 0f), "no stock falls below zero");
        Check(war.Take(Good.Tools, -5f) == 0f && war.Take(Good.Tools, 1e9f) < 1e6f, "and nobody takes what isn't there");

        Console.WriteLine("18. Caravans");
        var towns = new[] { Shelves(3400f, 3f), Shelves(3400f, 0.2f), Shelves(3400f, 0.2f) };
        float Days(int a, int b) => b == 2 || a == 2 ? 9f : 3f;
        var c = new Caravan(0);
        float all = AllGoods.Sum(g => towns[0].Stock(g));
        Check(Caravans.SetOut(c, towns, new[] { 0, 1, 2 }, Days) && c.To == 1 && c.DaysLeft == 3f + Tuning.CaravanStay, "a caravan takes the shorter of two equally good roads");
        Check(c.Cargo.Sum() <= Caravans.Load + 0.01f && c.Paid <= Caravans.Purse + 1f && Math.Abs(all - AllGoods.Sum(g => towns[0].Stock(g)) - c.Cargo.Sum()) < 0.1f, "carries no more than it can, and all of it left the shelves");
        Good most = AllGoods.OrderByDescending(g => c.Cargo[(int)g]).First();
        Check(Near(towns[1].Coming(most), c.Cargo[(int)most]), "the goal knows what is coming");
        float had = towns[1].Stock(most), brings = c.Cargo[(int)most];
        Caravans.Sell(c, towns[1]);
        Check(Math.Abs(towns[1].Stock(most) - had - brings) < 0.01f && c.Profit > 0f && towns[1].Coming(most) < 0.001f, "it sells all, at a profit");
        Check(!Caravans.SetOut(new Caravan(0), new[] { usual, usual }, new[] { 0, 1 }, Days), "without a price difference it stays");
        var robbed = new Caravan(0);
        Caravans.SetOut(robbed, towns, new[] { 2 }, Days);
        Caravans.Rob(robbed, towns[2]);
        Check(robbed.Profit < 0f && AllGoods.All(g => towns[2].Coming(g) < 0.001f), "a robbed caravan loses its goods, and nobody waits for them");
        float load = Caravans.Load; int count = Caravans.Count(50);
        Tuning.Choice.LongRoads = LongRoadAnswer.MoreCaravans;
        Check(Caravans.Load < load && Caravans.Count(50) == 64 && count == 50, "longer roads: bigger loads or more caravans, not both");
        Tuning.Choice = new Options();
    }

    static void Shops()
    {
        Console.WriteLine("19. Making things");
        Check(Tuning.Recipes.All(r => r.Labour > 0f && r.Uses.Count > 0 && r.Margin(new Market()) * Tuning.ShopLabour > Tuning.ShopWages), "at usual prices every trade pays its wages");
        SettlementState town = Town();
        Market m = Shelves(3400f, 1f);
        var smith = new Workshop("w1", ShopKind.Weaponsmith, "Ulf", false, 10000f);
        float ore = m.Stock(Good.Ore), fine = m.Stock(Good.FineWeapons), money = smith.Capital;
        smith.Work(town, m);
        Check(smith.State == ShopState.Working && m.Stock(Good.Ore) < ore && m.Stock(Good.FineWeapons) > fine && smith.Capital > money, "a weaponsmith turns ore into fine weapons, and earns by it");
        float oreBefore, orePrice;
        var ledger = new Workshop("w0", ShopKind.Weaponsmith, "Ulf", false, 0f);
        Market books = Shelves(3400f, 1f);
        ledger.Choose(Good.GoodWeapons);
        oreBefore = books.Stock(Good.Ore); orePrice = books.Price(Good.Ore);
        float toolsBefore = books.Stock(Good.Tools), shelfBefore = books.Stock(Good.GoodWeapons);
        ledger.Work(Town(), books);
        float sold = (books.Stock(Good.GoodWeapons) - shelfBefore) * books.Price(Good.GoodWeapons) * Tuning.ShopSellsAt;
        float costs = (oreBefore - books.Stock(Good.Ore)) * orePrice + (toolsBefore - books.Stock(Good.Tools)) * books.Price(Good.Tools) + Tuning.ShopLabour * Tuning.PieceWage(3) + Tuning.ShopWages;
        Check(sold > 0f && Math.Abs(ledger.Capital - (sold - costs)) < 1f, "the books balance: sales less materials, piece wages and upkeep");
        town.Suffer(Blow.TakenDevastated);
        fine = m.Stock(Good.FineWeapons);
        for (int i = 0; i < 5; i++) smith.Work(town, m);
        Check(m.Stock(Good.FineWeapons) == fine && smith.Making == Good.PlainWeapons, "after a sack only plain ones");
        Market bare = Shelves(3400f, 0f);
        smith.Work(Town(), bare);
        Check(smith.State == ShopState.NoMaterials && smith.MadeToday == 0f, "without ore it stands still");

        Console.WriteLine("20. The player's word");
        m = Shelves(3400f, 1f); town = Town();
        var mine = new Workshop("w2", ShopKind.Weaponsmith, "You", true, 10000f);
        Check(mine.Choose(Good.GoodWeapons) && !mine.Choose(Good.Cloth), "the player chooses among what the shop can do");
        mine.Work(town, m);
        Check(mine.Making == Good.GoodWeapons, "and it makes that, even if something else pays better");
        var order = new Order { Good = Good.FineWeapons, Wanted = 1f, PriceEach = 3000f, DaysLeft = 10, Buyer = "You" };
        Check(mine.Place(order, town) == OrderRefusal.None && mine.Place(new Order { Good = Good.Cloth, Wanted = 1f, DaysLeft = 5 }, town) == OrderRefusal.WrongShop, "it takes orders for its own goods only");
        var done = new List<Order>();
        float shelf = m.Stock(Good.FineWeapons);
        for (int i = 0; i < 3; i++) done.AddRange(mine.Work(town, m));
        Check(done.Count == 1 && done[0] == order && mine.Orders.Count == 0 && m.Stock(Good.FineWeapons) == shelf, "orders come first, and go to the buyer, not to the shelf");
        SettlementState ruined = Town(); ruined.Suffer(Blow.TakenDevastated);
        Check(mine.Place(new Order { Good = Good.FineWeapons, Wanted = 1f, DaysLeft = 5 }, ruined) == OrderRefusal.TownCannotMakeIt, "no order for what the town can't make");
        mine.Place(new Order { Good = Good.FineWeapons, Wanted = 100f, DaysLeft = 2 }, town);
        mine.Work(town, m); mine.Work(town, m);
        Check(mine.Orders.Count == 0, "an order not filled in time lapses");

        Console.WriteLine("21. Demand, and owners");
        var need = new float[Market.Goods];
        smith.AddNeed(town, m, need);
        var less = new float[Market.Goods];
        smith.AddNeed(ruined, m, less);
        Check(need[(int)Good.Ore] > 0f && need[(int)Good.Fibre] == 0f && less[(int)Good.Ore] < need[(int)Good.Ore], "a smith asks for ore, and for less in a ruined town");
        var weaver = new Workshop("w3", ShopKind.Weaver, "Ira", false, 10000f);
        Market noFibre = Shelves(3400f, 1f); noFibre.Take(Good.Fibre, 1e9f);
        foreach (Good g in new[] { Good.PlainWeapons, Good.GoodWeapons, Good.FineWeapons }) noFibre.Take(g, 1e9f);
        for (int i = 0; i < 30; i++) noFibre.Reprice();
        string what = null;
        for (int i = 0; i < 40 && what == null; i++) { weaver.Work(town, noFibre); what = weaver.OwnerDecides(town, noFibre); }
        Check(what == "changed" && weaver.Kind != ShopKind.Weaver, "a weaver without fibre changes trade after a bad month");
        var broke = new Workshop("w4", ShopKind.Weaver, "Ira", false, 3000f);
        what = null;
        for (int i = 0; i < 60 && what == null; i++) { broke.Work(town, bare); what = broke.OwnerDecides(town, bare); }
        Check(what == "closed" && broke.State == ShopState.Closed, "one who runs out of money closes");
        Check(broke.OwnerDecides(town, noFibre) == "opened", "and someone else opens it when there is money to be made");
        var yours = new Workshop("w5", ShopKind.Weaver, "You", true, 3000f);
        for (int i = 0; i < 100; i++) { yours.Work(town, bare); what = yours.OwnerDecides(town, bare); }
        Check(what == null && yours.Kind == ShopKind.Weaver && yours.Capital < 0f, "the player's shop runs up debts, but nobody else decides over it");

        mine.Place(new Order { Good = Good.FineWeapons, Wanted = 2f, Made = 0.5f, PriceEach = 3000f, DaysLeft = 9, Buyer = "A; B" }, town);
        List<string> kept = StateSave.WriteShops(new[] { mine, broke, yours });
        int bad = StateSave.ReadShops(kept, out Dictionary<string, Workshop> again);
        Workshop m2 = again["w2"];
        Check(bad == 0 && again.Count == 3 && m2.PlayerOwned && m2.Owner == "You" && m2.Choice == mine.Choice && m2.Capital == mine.Capital && m2.Profit == mine.Profit
            && m2.Orders.Count == 1 && m2.Orders[0].Made == 0.5f && m2.Orders[0].Buyer == "A, B" && StateSave.WriteShops(again.Values).SequenceEqual(StateSave.WriteShops(new[] { m2, again["w4"], again["w5"] })), "shops, choices and half-filled orders come back from a save");
        kept.Add("k;x"); kept.Add("o;nowhere;Tools;1;0;1;1;me");
        Check(StateSave.ReadShops(kept, out _) == 2 && StateSave.ReadShops(null, out again) == 0 && again.Count == 0, "damaged lines are skipped, and an old save has none");

        Console.WriteLine("22. The list in the menu");
        ShopRow row = ShopRow.Of(mine, ruined, m);
        Check(row.Yours && row.Choices.Count == 3 && row.Choices.Count(r => r.CanMake) == 1, "a row shows all three grades, and which the town can make");
        Check(row.Choices.First(r => r.Good == Good.FineWeapons).NeedsTier == 5 && row.Choices.All(r => r.TownTier == 1), "with the tier needed and the tier there is");
    }
}
