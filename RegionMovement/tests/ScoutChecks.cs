using System;
using System.Collections.Generic;
using System.Linq;
using RegionMovement;

/// <summary>Knowledge, sneaking, detachments and big armies.</summary>
static class ScoutChecks
{
    public static void Run(RegionMap map, Region start, Region end)
    {
        Console.WriteLine();
        Console.WriteLine("-- Planned: scouting and big armies --");
        Knowing(map, start);
        Sneaking(map, start, end);
        Detachments(map, start, end);
        BigArmies(map);
    }

    private static void Knowing(RegionMap map, Region at)
    {
        Plan.Check("levels: something, about how many, everything", KnowledgeRules.Level(6, 10) == Intel.None && KnowledgeRules.Level(8, 10) == Intel.Presence
            && KnowledgeRules.Level(10, 10) == Intel.Size && KnowledgeRules.Level(16, 10) == Intel.Full);
        FieldParty lord = Plan.Party("lord", 100, at, 2), looters = Plan.Party("looters", 20, at, 2, culture: "looters");
        bool agree = true;
        foreach (bool night in new[] { false, true })
            foreach (FieldParty o in new[] { lord, looters })
                foreach (FieldParty l in new[] { lord, looters })
                    if (l.Sees(map, o, night) != KnowledgeRules.Look(map, l, o, night) >= Intel.Size) agree = false;
        Plan.Check("size known is the same as 'seen' in the running mod", agree);
        Plan.Check("a storm hides", KnowledgeRules.Look(map, looters, lord, false, Weather.Storm) <= KnowledgeRules.Look(map, looters, lord, false) && KnowledgeRules.WeatherSight(Weather.Storm) < 1);
        var guesses = Enumerable.Range(0, 200).Select(i => KnowledgeRules.GuessMen("p" + i, "lord", 100, Intel.Size)).ToList();
        Plan.Check($"guesses of 100 men run from {guesses.Min()} to {guesses.Max()}, average {guesses.Average():0}", guesses.Min() >= 70 && guesses.Max() <= 130 && Math.Abs(guesses.Average() - 100) < 5);
        Plan.Check("a guess doesn't flicker; full knowledge is exact", KnowledgeRules.GuessMen("a", "b", 87, Intel.Size) == KnowledgeRules.GuessMen("a", "b", 87, Intel.Size)
            && KnowledgeRules.GuessMen("a", "b", 87, Intel.Full) == 87 && KnowledgeRules.GuessMen("a", "b", 87, Intel.Presence) == 0);

        var book = new KnowledgeBook();
        book.Note("x", new Sighting { Level = Intel.Full, Block = 5, Hour = 0, Men = 100 });
        Plan.Check("knowledge fades step by step", book.Of("x", 5).Level == Intel.Full && book.Of("x", 10).Level == Intel.Size && book.Of("x", 20).Level == Intel.Presence && book.Of("x", 31).Level == Intel.None);
        book.Note("x", new Sighting { Level = Intel.Presence, Block = 6, Hour = 3 });
        Plan.Check("a vague report doesn't wipe out a good one", book.Of("x", 4).Block == 5);
        book.Note("x", new Sighting { Level = Intel.Presence, Block = 7, Hour = 20 });
        Plan.Check("until the good one has faded", book.Of("x", 21).Block == 7);
        Plan.Check("where it may be by now spreads", KnowledgeBook.CouldHaveMoved(book.Of("x", 20), 20) == 0 && KnowledgeBook.CouldHaveMoved(book.Of("x", 25), 25) == 3);
        var friend = new KnowledgeBook();
        book.TellTo(friend, 22, 10);
        bool early = friend.Of("x", 22).Level != Intel.None;
        book.TellTo(friend, 25, 10);
        Plan.Check("news travels at a rider's pace", !early && friend.Of("x", 25).Level == Intel.Presence);
        PlanSettings alone = PlanSettings.Current.Copy(), once = PlanSettings.Current.Copy();
        alone.Sharing = NewsSharing.Nobody; once.Sharing = NewsSharing.FactionAtOnce;
        Plan.Check("variants: nobody shares, or everyone at once", double.IsInfinity(KnowledgeRules.NewsHours(1, alone)) && KnowledgeRules.NewsHours(100, once) == 0);
        book.Forget(100);
        Plan.Check("old entries are dropped", book.Count == 0);
        PartyTraits t = lord.Traits;
        Plan.Check("tracks: big parties leave longer ones, rain washes them out, snow keeps them",
            KnowledgeRules.Tracks(t, 100, 11) == Intel.Presence && KnowledgeRules.Tracks(t, 20, 11) == Intel.None && KnowledgeRules.Tracks(t, 100, 11, Weather.Rain) == Intel.None
            && KnowledgeRules.Tracks(t, 100, 17, Weather.Snow) == Intel.Presence);
    }

    private static void Sneaking(RegionMap map, Region start, Region end)
    {
        List<int> plain = RegionRoute.Find(map, start.Id, end.Id);
        Region mid = map.Regions[plain[plain.Count / 2]];
        FieldParty small = Plan.Party("smugglers", 15, start, 0, PartyStance.Hiding), army = Plan.Party("army", 500, start, 0, beasts: 60);
        var guard = new[] { Plan.Party("watch", 60, mid, 10, PartyStance.Screening, 60, 25) };
        HashSet<int> forSmall = SneakRules.Watched(map, small, guard, true), forArmy = SneakRules.Watched(map, army, guard, true);
        List<int> way = SneakRules.Route(map, small, end.Id, forSmall, out int exposed);
        int before = plain.Count(b => forSmall.Contains(b));
        Console.WriteLine($"  One watch post at night finds 15 hiding men in {forSmall.Count} blocks, an army in {forArmy.Count}; the straight way crosses {before}, the sneaking way {exposed} ({plain.Count} against {way.Count} blocks)");
        Plan.Check("small hiding parties are found in fewer blocks than an army", forSmall.Count < forArmy.Count && forSmall.IsSubsetOf(forArmy));
        Plan.Check("a sneaking route goes through fewer watched blocks", before > 0 && exposed < before);
        Plan.Check("day is worse than night, and a storm better", SneakRules.Watched(map, small, guard, false).Count >= forSmall.Count && SneakRules.Watched(map, small, guard, true, Weather.Storm).Count <= forSmall.Count);
    }

    private static void Detachments(RegionMap map, Region start, Region end)
    {
        List<int> route = RegionRoute.Find(map, start.Id, end.Id);
        FieldParty home = Plan.Party("home", 200, start, 5, mounted: 60, scouts: 20);
        int goal = route[3];
        Plan.Check("too few, too many or too far is refused", DetachmentRules.Send(map, home, 2, goal, DetachmentTask.Watch, out _) == null
            && DetachmentRules.Send(map, home, 21, goal, DetachmentTask.Watch, out _) == null && DetachmentRules.Send(map, home, 10, end.Id, DetachmentTask.Watch, out _) == null);
        Detachment d = DetachmentRules.Send(map, home, 10, goal, DetachmentTask.Watch, out _);
        double reached = -1, atGoal = 0;
        for (double h = 0; h < 40 && !d.Home; h += 0.25)
        {
            DetachmentRules.Step(map, d, start.Id, 0.25);
            if (d.Block == goal) { atGoal += 0.25; if (reached < 0) reached = d.HoursOut; }
        }
        Console.WriteLine($"  10 mounted scouts sent 3 blocks out: there after {reached:0.0} h, watched {atGoal:0.0} h, home after {d.HoursOut:0.0} h");
        Plan.Check("it gets there, watches and is home in time", reached > 0 && atGoal > 5 && d.Home && d.HoursOut <= PlanSettings.Current.DetachmentHours + 1.5);
        Detachment one = DetachmentRules.Send(map, home, 10, goal, DetachmentTask.Watch, out _), many = DetachmentRules.Send(map, home, 10, goal, DetachmentTask.Watch, out _);
        DetachmentRules.Step(map, one, start.Id, 12);
        for (int i = 0; i < 1200; i++) DetachmentRules.Step(map, many, start.Id, 0.01);
        Plan.Check("big and small time steps agree", one.Block == many.Block && Math.Abs(one.HoursOut - many.HoursOut) < 0.01);
        one.Men = 6;
        DetachmentRules.Step(map, one, start.Id, 20);
        Plan.Check("it comes home after losing over a third", one.Task == DetachmentTask.Return && one.Home);
        Detachment w = DetachmentRules.Send(map, home, 10, goal, DetachmentTask.Watch, out _);
        Plan.Check("an army's detachment holds off 20 bandits by itself", ScoutingRules.BanditsHeldOff(w.Traits(), 1) >= 20);

        PartyTraits big = Plan.Party("a", 100, start, 0, PartyStance.Screening, 30, 30).Traits, few = Plan.Party("b", 100, start, 0, PartyStance.Marching, 0, 10).Traits;
        var rnd = new Random(5);
        var all = Enumerable.Range(0, 4000).Select(_ => DetachmentRules.Clash(big, few, 1, rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble(), rnd.NextDouble())).Where(c => c.Clash).ToList();
        Console.WriteLine($"  30 mounted scouts against 10 on foot: {all.Count / 4000.0:P0} clash in an hour, the 30 win {all.Count(c => c.AWins) / (double)all.Count:P0}, losing {all.Average(c => c.LostA):0.0} for {all.Average(c => c.LostB):0.0}");
        Plan.Check("the stronger screen usually wins", all.Count(c => c.AWins) > all.Count * 0.7 && all.Any(c => !c.AWins));
        PlanSettings bloodless = PlanSettings.Current.Copy();
        bloodless.ClashLoser = bloodless.ClashWinner = 0;
        ClashResult push = DetachmentRules.Clash(big, few, 1, 0, 0.5, 0, 0, bloodless);
        Plan.Check("variant: clashes that kill nobody still push a screen back", push.Clash && push.LostA == 0 && push.LostB == 0 && push.ScreenBrokenHours > 0);
        Plan.Check("no scouts, no clash", !DetachmentRules.Clash(big, new PartyTraits { Men = 50 }, 10, 0, 0, 0, 0).Clash);
    }

    private static void BigArmies(RegionMap map)
    {
        PartyTraits Of(int men) => new PartyTraits { Men = men, Mounted = men / 4, Beasts = men / 5, Scouts = 25 };
        double[] widths = map.Regions.Where(r => r != null && r.IsLand).SelectMany(r => r.Links).Where(l => l.CrossEdge > 0).Select(l => l.CrossEdge).OrderBy(w => w).ToArray();
        double narrow = widths[widths.Length / 10], usual = widths[widths.Length / 2];
        foreach (int men in new[] { 50, 100, 300, 600, 1500 })
        {
            PartyTraits t = Of(men);
            Console.WriteLine($"  {men,4} men: tail {BigArmyRules.TailHours(t):0.0} h, ready at contact {BigArmyRules.Ready(t, true, 0):P0}, an hour later {BigArmyRules.Ready(t, true, 1):P0}, orders x{BigArmyRules.OrderSlowness(men):0.00}, lost at a usual crossing {BigArmyRules.CrossingDelay(t, usual):0.0} h, at a narrow one {BigArmyRules.CrossingDelay(t, narrow):0.0} h");
        }
        Plan.Check("small parties notice none of it", BigArmyRules.Ready(Of(50), true, 0) == 1 && BigArmyRules.OrderSlowness(50) == 1 && BigArmyRules.CrossingDelay(Of(50), usual) == 0);
        Plan.Check("the bigger, the clumsier", new[] { 100, 300, 600, 1500 }.Zip(new[] { 300, 600, 1500, 3000 }, (a, b) => BigArmyRules.TailHours(Of(a)) < BigArmyRules.TailHours(Of(b))
            && BigArmyRules.Ready(Of(a), true, 0) > BigArmyRules.Ready(Of(b), true, 0) && BigArmyRules.OrderSlowness(a) < BigArmyRules.OrderSlowness(b)).All(x => x));
        Plan.Check("an army that stands, or was warned in time, is ready", BigArmyRules.Ready(Of(1500), false, 0) == 1 && BigArmyRules.Ready(Of(1500), true, 5) == 1);
        Plan.Check("a crossing never costs more than the cap", BigArmyRules.CrossingDelay(Of(5000), 0.01) == PlanSettings.Current.CrossingMost);
        PartyTraits whole = Of(1500), third = BigArmyRules.Column(whole, 3);
        Plan.Check("marching in three columns: readier and harder to see", third.Men == 500 && BigArmyRules.Ready(third, true, 0) > BigArmyRules.Ready(whole, true, 0)
            && ScoutingRules.Stealth(third, 0.5, 0) > ScoutingRules.Stealth(whole, 0.5, 0));
        Region plains = map.Regions.First(r => r != null && r.IsLand && r.PlainShare > 0.95 && r.Villages.Count == 0), desert = map.Regions.First(r => r != null && r.DesertShare > 0.95 && r.Villages.Count == 0);
        Plan.Check("a big army eats a block bare sooner, and deserts feed no one", BigArmyRules.ForageDays(plains, 1000) < BigArmyRules.ForageDays(plains, 100) && BigArmyRules.ForageDays(desert, 100) < BigArmyRules.ForageDays(plains, 100) / 3);
    }
}
