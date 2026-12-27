using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulGear.Rules;

static class ForgeAndLootTests
{
    static Source Town(int tier) => new Source { Place = Place.Town, KnownTier = tier };

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("15. Smithing");
        check(Tuning.MetalPerArm.Length == Arms.All.Length && Tuning.StepFrom.Length == 5 && Tuning.StepMost.Length == 5, "every kind and step has its numbers");
        check(Smithing.CanMake(ArmKind.Sword, 5, 5, Town(5)) == ForgeAnswer.Yes && Smithing.CanMake(ArmKind.Sword, 5, 6, Town(4)) == ForgeAnswer.PlaceTooPoor && Smithing.CanMake(ArmKind.Sword, 5, 4, Town(6)) == ForgeAnswer.MetalTooPoor && Smithing.CanMake(ArmKind.Bow, 1, 6, Town(6)) == ForgeAnswer.NotForged, "place and metal set the ceiling; bows aren't forged");
        var skills = Enumerable.Range(0, 34).Select(s => s * 10f).ToList();
        check(skills.All(s => Enumerable.Range(1, 6).All(t => Enumerable.Range(1, 6).All(m => { float[] c = Smithing.Chances(s, t, m); return c.Length == 6 && c.All(x => x >= 0f) && Math.Abs(c.Sum() - 1f) < 1e-5f; }))), "the chances always add up to one, and none is below zero");
        float Avg(float s, int t, int m) => Smithing.AverageWork(Smithing.Chances(s, t, m));
        check(skills.All(s => Enumerable.Range(1, 6).All(t => Avg(s + 10, t, t) >= Avg(s, t, t) && (t == 6 || Avg(s, t, t + 1) >= Avg(s, t, t) && Avg(s, t, t) >= Avg(s, t + 1, t + 1)))), "more skill, better metal and a lower tier never make it worse");
        float[] beginner = Smithing.Chances(20, 3, 3), able = Smithing.Chances(100, 3, 3), master = Smithing.Chances(300, 6, 6), best = Smithing.Chances(300, 3, 3);
        check(beginner[0] > 0.4f && able[2] > 0.5f, $"tier 3 at skill 20: {beginner[0]:P0} poor; at skill 100: {able[2]:P0} plain, {able[3] + able[4] + able[5]:P0} better");
        check(master[5] < 0.03f && best[5] > 0.1f && best[5] <= 0.15f, $"legendary at skill 300: {master[5]:P1} on tier 6, {best[5]:P0} on tier 3; never certain");
        check(Smithing.Chances(float.NaN, 9, -4).Sum() is > 0.999f and < 1.001f, "senseless numbers do no harm");
        var random = new Random(3); var seen = new int[6]; for (int i = 0; i < 100000; i++) seen[(int)Smithing.Roll(able, (float)random.NextDouble())]++;
        check(seen.Select((n, i) => Math.Abs(n / 100000f - able[i])).Max() < 0.01f && Smithing.Roll(able, 0f) == Workmanship.Poor && Smithing.Roll(able, 1f) == Workmanship.Legendary, "the dice follow the chances");
        check(Smithing.Learning(0) == 1f && Smithing.Learning(10) < 0.35f && Smithing.SeriesPrice(0) == 1f && Smithing.SeriesPrice(100) == Tuning.LeastSeriesPrice && Smithing.Remembered(8, 21) == 4f, "copies teach less and sell for less, until the town forgets");
        int lot = Smithing.Lot(ArmKind.Spear, 2, 2, 1000, 150, 1, Town(4)), swords = Smithing.Lot(ArmKind.Sword, 4, 4, 1000, 150, 1, Town(4));
        check(lot == 20 && swords == 3 && Smithing.Lot(ArmKind.Sword, 4, 4, 7, 150, 30, Town(4)) == 2 && Smithing.Lot(ArmKind.Sword, 5, 5, 99, 300, 9, Town(4)) == 0, $"a middling smith makes {lot} tier 2 spears or {swords} tier 4 swords a day, as far as the metal goes");
        check(Arms.All.Where(Smithing.IsForged).All(k => Enumerable.Range(1, 6).All(t => { int back = Smithing.Melt(k, t, 10, out int metal); return back < 10 * Tuning.MetalPerArm[(int)k] && metal <= Smithing.LeastMetal(t) && (t == 1 || metal < Smithing.LeastMetal(t)); })), "melting always loses metal and grade, so it is no source");

        Console.WriteLine("16. Loot");
        Kit spearmen = Kit.From(new[] { new[] { (ArmKind.Spear, 3), (ArmKind.Shield, 3) }, new[] { (ArmKind.Spear, 2), (ArmKind.Shield, 3), (ArmKind.Sword, 3) } });
        Dictionary<ArmKind, int> needed = spearmen.Needed(25);
        check(needed[ArmKind.Spear] == 25 && needed[ArmKind.Sword] == 13 && Math.Abs(spearmen.Tier - 2.8f) < 0.01f, "a troop's sets say what a unit needs");
        Func<float> none = () => 1f, dice = () => (float)random.NextDouble();
        ArmPile won = Loot.Yield(new[] { new Fallen { Kit = spearmen, Dead = 40, Captured = 20, Fled = 40 } }, true, 1f, none);
        check(won.Of(ArmKind.Spear) == 52 && won.Of(ArmKind.Shield) == 52 && won.Of(ArmKind.Sword) == 20 && won.Of(ArmKind.Bow) == 0, $"a hundred beaten spearmen leave {won.Of(ArmKind.Spear)} spears, {won.Of(ArmKind.Shield)} shields, {won.Of(ArmKind.Sword)} swords and no bows");
        check(won[ArmKind.Spear, 3] == 26 && won[ArmKind.Spear, 2] == 26, "of the tiers they carried");
        check(Loot.Yield(new[] { new Fallen { Kit = spearmen, Dead = 40 } }, false, 1f, dice).Total == 0 && Loot.Yield(new[] { new Fallen { Kit = spearmen, Dead = 40 } }, true, float.NaN, dice).Total == 0, "whoever doesn't hold the field, or did nothing, gets nothing");
        ArmPile fled = Loot.Yield(new[] { new Fallen { Kit = spearmen, Fled = 100 } }, true, 1f, none);
        check(fled.Of(ArmKind.Shield) == 35 && fled.Of(ArmKind.Sword) <= 3, "who runs throws away shield and spear and keeps his sword");
        double sum = 0; for (int i = 0; i < 20000; i++) sum += Loot.Yield(new[] { new Fallen { Kit = spearmen, Dead = 3 } }, true, 0.5f, dice).Total;
        check(Math.Abs(sum / 20000 - 3 * 0.5 * 0.5 * 2.5) < 0.05, "small numbers come out right on average");
        check(Enumerable.Range(0, 500).All(_ => { int d = random.Next(20), c = random.Next(20), f = random.Next(20); return Loot.Yield(new[] { new Fallen { Kit = spearmen, Dead = d, Captured = c, Fled = f } }, true, 1f, dice).Total <= 2.5f * (d + c + f) + 4; }), "never more than they had");

        var unit = new Stock(); unit[ArmKind.Spear].Needed = 40; unit[ArmKind.Spear].InUse[2] = 40;
        check(Loot.OwnDead(unit, ArmKind.Spear, 3, 10, true) == 8 && unit.Total == 38 && Loot.OwnDead(unit, ArmKind.Spear, 3, 10, false) == 0 && unit.Total == 28, "our own dead men's arms come back when we hold the field");

        var rich = new ArmPile(); rich.Add(ArmKind.Sword, 6, 10000); rich.Add(ArmKind.Sword, 1, 10000); int before = rich.Total; List<Find> finds = Loot.Finds(rich, dice);
        check(finds.Count is > 300 and < 500 && rich.Total + finds.Count == before && finds.All(f => f.Tier == 6 && f.Made > Workmanship.Common) && finds.Count(f => f.Made == Workmanship.Legendary) < 50, $"of 10,000 tier 6 swords {finds.Count} are better than plain, of tier 1 none");
        Dress rider = Dress.From(new[] { new[] { (Worn.Helmet, 4), (Worn.BodyArmour, 4), (Worn.Horse, 4) }, new[] { (Worn.BodyArmour, 3), (Worn.Horse, 4) } });
        SpoilPile spoils = Spoils.Yield(new[] { (rider, 40, 20) }, true, 1f, none);
        check(Tuning.PriceOfWorn.Length == Spoils.All.Length && spoils.Of(Worn.Horse) == 24 && spoils.Of(Worn.BodyArmour) == 34 && spoils.Of(Worn.Helmet) == 17 && spoils.Of(Worn.Boots) == 0, "40 dead and 20 captured riders leave 24 horses, 34 body armours, 17 helmets");
        check(Spoils.Yield(new[] { (rider, 40, 20) }, false, 1f, dice).Total == 0 && Spoils.Yield(new[] { (rider, -5, 0) }, true, 1f, dice).Total == 0 && Spoils.Yield(new[] { (rider, 40, 20) }, true, float.NaN, dice).Total == 0, "nothing without the field, the men or a share");
        sum = 0; for (int i = 0; i < 20000; i++) sum += Spoils.Yield(new[] { (rider, 3, 0) }, true, 0.5f, dice).Of(Worn.Horse);
        check(Math.Abs(sum / 20000 - 0.45) < 0.02 && Spoils.Value(new SpoilPile()) == 0 && Spoils.All.All(k => Enumerable.Range(1, 5).All(t => Spoils.Price(k, t) < Spoils.Price(k, t + 1))), "small numbers come out right on average, and a higher tier is worth more");
        check(Loot.Value(won) > 0 && Loot.Value(new ArmPile()) == 0, $"the hundred spearmen's arms bring {Loot.Value(won)} gold");
    }
}
