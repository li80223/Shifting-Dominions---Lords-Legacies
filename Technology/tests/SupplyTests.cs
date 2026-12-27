using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulTechnology.Rules;

static partial class Program
{
    static void Supplies()
    {
        var plain = new SupplyFacts(false, 2, 0);
        Console.WriteLine("13. What a place can supply");
        SettlementState town = Town();
        var golden = new Supply(town, plain);
        Check(golden.GearTier == 5 && golden.RepairTier == 6 && golden.TroopTier == 5 && golden.NobleTroops && golden.Horses, "in the golden age a middle town supplies nearly everything");
        Check(golden.GearTier == town.GearTier && golden.RepairTier == town.RepairTier && golden.TroopTier == town.TroopTier && golden.NobleTroops == town.NobleTroops, "and agrees with the settlement's own numbers");
        Check(golden.WhyNot(SupplyKind.Gear) == SupplyReason.NeverKnew && golden.WhyNot(SupplyKind.Repair) == SupplyReason.NotLimited, "what it never knew is told apart from what isn't limited");
        var siege = new Supply(town, new SupplyFacts(true, 2, 0));
        Check(siege.TroopTier == 1 && !siege.Horses && siege.GearTier == 5 && siege.WhyNot(SupplyKind.Troops) == SupplyReason.UnderSiege, "under siege no recruits or horses come in, but the smiths work on");
        Check(new Supply(town, new SupplyFacts(false, 1, 1)).WhyNot(SupplyKind.Horses) == SupplyReason.BreedersLooted
            && new Supply(town, new SupplyFacts(false, 0, 0)).WhyNot(SupplyKind.Horses) == SupplyReason.NoBreeders, "no horses: looted breeders are not the same as none");

        Console.WriteLine("14. Why it can't");
        town.Suffer(Blow.TakenDevastated);
        var sacked = new Supply(town, plain);
        SupplyLimit limit = sacked.Limits.First(l => l.Kind == SupplyKind.Gear);
        Check(sacked.GearTier == 1 && limit.Reason == SupplyReason.InRuins && limit.Without == 3, "after a sack the ruins are to blame, and rebuilding brings tier 3");
        for (int day = 0; day < 90; day++) town.Recover(true, Branch.Contest);
        var rebuilt = new Supply(town, plain);
        Check(rebuilt.WhyNot(SupplyKind.Gear) == SupplyReason.LostCraft && rebuilt.Limits.First(l => l.Kind == SupplyKind.Gear).Without == 5, "once rebuilt, lost craft is to blame");
        Check(rebuilt.Limits.All(l => l.Without >= l.Now), "no limit is ever better than its cure");

        Console.WriteLine("15. News");
        var book = new SupplyBook();
        var news = new List<SupplyChange>();
        bool inBook = true;
        book.Changed += c => { news.Add(c); inBook &= book.Of(c.SettlementId)[c.Kind] == c.New; };
        book.Update(new[] { golden });
        Check(news.Count == 0 && book.Of("nowhere") == null && book.Of(null) == null, "the first look is no news, and an unknown place has no answer");
        book.Update(new[] { sacked });
        Check(news.Any(c => c.Kind == SupplyKind.Gear && c.Old == 5 && c.New == 1 && c.Reason == SupplyReason.InRuins), "a sack is news, with old, new and why");
        Check(inBook, "whoever hears it finds the new number in the book");
        news.Clear(); book.Update(new[] { sacked });
        Check(news.Count == 0, "nothing new is no news");
        book.Update(new[] { rebuilt });
        Check(news.Any(c => c.Kind == SupplyKind.Gear && c.New > c.Old && c.Reason == SupplyReason.InRuins), "a gain names what held it back");
    }
}
