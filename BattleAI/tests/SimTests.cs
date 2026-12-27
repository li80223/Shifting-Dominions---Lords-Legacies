using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void SimTests()
    {
        Commander L(string c, float t = 100) => new Commander { CultureId = c, Tactics = t };
        var armies = new (string Name, string Culture, Func<int, List<BattleUnit>> Make)[]
        {
            ("empire", "empire", t => Army(Shields(90, "empire", t), Pikes(30, "empire", t), Bows(30, "empire", t), Knights(50, "empire", t + 1))),
            ("vlandia", "vlandia", t => Army(Shields(75, "vlandia", t), Pikes(25, "vlandia", t), Bows(50, "vlandia", t), Knights(50, "vlandia", t))),
            ("khuzait", "khuzait", t => Army(HorseBows(120, "khuzait", t), Shields(60, "khuzait", t), Bows(20, "khuzait", t))),
            ("battania", "battania", t => Army(Men(120, "pb", "axe", "battania", t), Bows(80, "battania", t))),
            ("foot only", "sturgia", t => Army(Shields(200, "sturgia", t))),
            ("riders only", "khuzait", t => Army(HorseBows(200, "khuzait", t))),
        };
        const int seeds = 6;
        // The soldiers' numbers come from one counter, so the armies are made one by one and only the battles run side by side.
        var jobs = (from a in armies from b in armies from s in Enumerable.Range(0, seeds) select (A: a.Name, B: b.Name, S: new BattleSim(a.Make(3), L(a.Culture), b.Make(3), L(b.Culture), s))).ToList();
        var runs = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(j => (j.A, j.B, S: j.S.Run())).ToList();

        Console.WriteLine("33. Whole battles, 200 men a side, tier 3 (a crude field; says nothing about balance)");
        foreach (var a in armies)
        {
            var own = runs.Where(r => r.A == a.Name).ToList();
            Console.WriteLine($"      {a.Name,-12} wins {string.Join("  ", armies.Select(b => $"{b.Name} {own.Count(r => r.B == b.Name && r.S.Winner == 0)}/{seeds}"))}   {own.Average(r => r.S.Seconds) / 60:0.0} min, plans {string.Join("/", own.Select(r => r.S.Plans[0]).Distinct())}");
        }
        var stuck = runs.Where(r => r.S.Winner < 0).ToList();
        foreach (var r in stuck.GroupBy(r => (r.A, r.B))) Console.WriteLine($"      stuck: {r.Key} x{r.Count()}, left {r.First().S.Left(0):0.00} {r.First().S.Left(1):0.00}, doing {string.Join(" ", r.First().S.All.Where(b => b.Fights).GroupBy(b => (b.Side, b.Unit.Kind, b.Act.Move)).Select(g => g.Key + "x" + g.Count()))}");
        Check(stuck.Count == 0, "every battle ends");
        Check(runs.All(r => r.S.All.All(b => b.Men >= 0 && !float.IsNaN(b.X + b.Y) && b.Men <= b.Began)), "no impossible numbers");
        Check(runs.All(r => r.S.Winner < 0 || r.S.Winner > 1 || r.S.Left(1 - r.S.Winner) > 0), "no side dies to the last man");
        Check(runs.All(r => r.S.NewPlans <= 40), "nobody makes new plans without end");
        BattleSim Same() => new BattleSim(Army(Shields(100, "empire"), Knights(50, "empire")), L("empire"), Army(Shields(100, "vlandia"), Bows(50, "vlandia")), L("vlandia"), 3).Run();
        BattleSim one = Same(), two = Same();
        Check(one.Seconds == two.Seconds && one.Left(0) == two.Left(0) && one.Winner == two.Winner, "the same battle goes the same way twice");

        Console.WriteLine("34. Whole battles make sense");
        int Wins(Func<List<BattleUnit>> a, Func<List<BattleUnit>> b, string ca = "vlandia", string cb = "vlandia") => Enumerable.Range(0, 10).Sum(s => (new BattleSim(a(), L(ca), b(), L(cb), s).Run().Winner == 0 ? 1 : 0) + (new BattleSim(b(), L(cb), a(), L(ca), s).Run().Winner == 1 ? 1 : 0));
        int big = Wins(() => Army(Shields(200, "vlandia")), () => Army(Shields(100, "vlandia"))), good = Wins(() => Army(Shields(100, "vlandia", 5)), () => Army(Shields(100, "vlandia", 1))), even = Wins(() => Army(Shields(100, "vlandia")), () => Army(Shields(100, "vlandia")));
        int spears = Wins(() => Army(Pikes(100, "vlandia")), () => Army(Knights(100, "vlandia", 3)));
        Console.WriteLine($"      of 20: twice the men win {big}, tier 5 over tier 1 {good}, equals {even}, spears over knights {spears}");
        Check(big >= 18 && good >= 18 && even >= 4 && even <= 16, "numbers and training win; equals are open");
        var ham = Enumerable.Range(0, 10).Select(s => new BattleSim(Army(Shields(100, "empire", 5), Knights(50, "empire", 6)), L("empire"), Army(Shields(150, "vlandia")), L("vlandia"), s, Strategy.HammerAndAnvil).Run()).ToList();
        Check(ham.All(r => r.All.Where(b => b.Order.Job == Job.Hammer && b.Side == 0).All(b => b.Waited > 10)) && ham.Any(r => r.All.Any(b => b.Side == 0 && b.Mounted && b.Strikes > 0)), "a hammer waits first, and falls in the end");
        int Gone(int tier) => Enumerable.Range(0, 10).Sum(s => new BattleSim(Army(Shields(100, "vlandia", tier)), L("vlandia"), Army(Shields(100, "vlandia", 3)), L("vlandia"), s).Run().All.Where(b => b.Side == 0).Sum(b => b.Breakouts));
        int raw = Gone(1), best = Gone(6);
        Console.WriteLine($"      units leaving the plan in ten battles: tier 1 {raw}, tier 6 {best}");
        Check(raw > best, "recruits leave the plan more often than veterans");
    }
}
