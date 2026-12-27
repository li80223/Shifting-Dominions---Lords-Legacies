using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static List<BattleUnit> Army(params IEnumerable<Soldier>[] men) => BattleUnit.WorkOut(men.SelectMany(m => m));
    static IEnumerable<Soldier> Shields(int n, string c, int tier = 3) => Men(n, "p" + c, "shield", c, tier, s => s.Shield = true);
    static IEnumerable<Soldier> Pikes(int n, string c, int tier = 3) => Men(n, "p" + c, "pike", c, tier, s => s.Polearm = true);
    static IEnumerable<Soldier> Bows(int n, string c, int tier = 3) => Men(n, "p" + c, "bow", c, tier, s => s.Shoots = true);
    static IEnumerable<Soldier> Knights(int n, string c, int tier = 5) => Men(n, "p" + c, "knight", c, tier, s => { s.Mounted = true; s.Armour = 0.8f; });
    static IEnumerable<Soldier> HorseBows(int n, string c, int tier = 3) => Men(n, "p" + c, "horsebow", c, tier, s => { s.Mounted = true; s.Shoots = true; });

    static void PlanTests()
    {
        Console.WriteLine("19. Which ideas a commander has");
        Commander Lord(string c, float tactics) => new Commander { CultureId = c, Tactics = tactics };
        Strategy[] Known(Commander c) => Every<Strategy>().Where(s => Planning.Knows(c, s)).ToArray();
        Check(Known(Lord("battania", 0)).SequenceEqual(new[] { Strategy.AllForward }), "without Tactics it is all forward");
        Check(Known(Lord("vlandia", 300)).Length == 5 && Known(Lord("battania", 20)).Length == 3, "skill opens the rest, at 20 and 50");
        Check(Planning.Knows(Lord("khuzait", 20), Strategy.HarassAndDraw) && !Planning.Knows(Lord("empire", 20), Strategy.HarassAndDraw), "his own culture's way comes a step sooner");
        Host real = Host.Of(Army(Shields(100, "empire"), Bows(50, "empire")));
        float Off(float tactics) => Enumerable.Range(0, 200).Average(i => { var d = new Dice(i); return Math.Abs(Planning.Guess(real, Lord("x", tactics), ref d).Men - real.Men); });
        Check(Off(0) > Off(100) && Off(100) > 0 && Off(200) == 0, "the better he is, the nearer his guess of the enemy");
        Check(Math.Abs(real.Shooters - 1 / 3f) < 1e-3 && real.Men == 150, "he counts his own men right");

        Console.WriteLine("20. Which idea he picks");
        Strategy Pick(Commander c, List<BattleUnit> own, List<BattleUnit> foe, Ground g = default) => Planning.Choose(c, Host.Of(own), Host.Of(foe), g);
        var plain = new Ground { Open = 1 };
        List<BattleUnit> imperial = Army(Shields(120, "empire"), Bows(30, "empire"), Knights(50, "empire")), foot = Army(Shields(150, "vlandia"), Bows(50, "vlandia"));
        Check(Pick(Lord("empire", 100), imperial, foot, plain) == Strategy.HammerAndAnvil, "an empire with foot and cataphracts: hammer and anvil");
        Check(Pick(Lord("khuzait", 60), Army(HorseBows(120, "khuzait"), Shields(40, "khuzait")), foot, plain) == Strategy.HarassAndDraw, "a steppe army harasses");
        Check(Pick(Lord("vlandia", 40), Army(Knights(80, "vlandia"), Shields(100, "vlandia")), Army(Bows(100, "battania"), Shields(50, "battania")), plain) == Strategy.Vanguard, "many knights against few spears: vanguard");
        Check(Pick(Lord("vlandia", 40), Army(Knights(40, "vlandia"), Bows(60, "vlandia"), Shields(60, "vlandia")), Army(Pikes(200, "sturgia")), new Ground { Height = 1, Defending = true }) == Strategy.HoldAndShoot, "against a wood of spears, on a hill, with archers: hold and shoot");
        Check(Pick(Lord("empire", 300), Army(Shields(100, "empire")), foot) == Strategy.AllForward, "an idea he has no men for isn't one");
        Host f = Host.Of(foot);
        bool Kept(int knights) { Host o = Host.Of(Army(Shields(120, "vlandia"), Knights(knights, "vlandia"))); Commander c = Lord("vlandia", 100); Strategy fresh = Planning.Choose(c, o, f, plain); return Every<Strategy>().Any(s => s != fresh && Planning.Possible(s, o) && Planning.Choose(c, o, f, plain, s) == s); }
        Check(Enumerable.Range(1, 12).Any(i => Kept(i * 10)), "the plan he has counts for more, so he doesn't waver between two that are nearly as good");

        Console.WriteLine("21. Who does what");
        bool all = true, waits = true;
        foreach (Strategy s in Every<Strategy>()) foreach (var army in new[] { imperial, foot, Army(HorseBows(60, "khuzait"), Knights(30, "khuzait"), Pikes(60, "khuzait")), Army(Shields(5, "looters")) })
        {
            BattlePlan p = Planning.Assign(s, army, Lord("empire", 100));
            all &= p.Orders.Select(x => x.Unit).SequenceEqual(army);
            waits &= p.Orders.All(x => x.Job != Job.Hammer || x.CommitsIn == Phase.Strike);
            all &= p.Orders.Any(x => x.CommitsIn <= Phase.Strike);
        }
        Check(all && waits, "every unit has exactly one job, and a hammer always waits for the strike");
        BattlePlan ha = Planning.Assign(Strategy.HammerAndAnvil, imperial, Lord("empire", 100));
        Check(ha.Orders.Any(x => x.Job == Job.Hammer && x.Unit.Kind == UnitKind.HeavyCavalry) && ha.Orders.Count(x => x.Job == Job.Anvil) >= 2 && ha.Orders.Count(x => x.Job == Job.Reserve) == 1, "hammer and anvil: cataphracts, foot, and one unit in reserve");
        Check(Planning.Assign(Strategy.Vanguard, imperial, Lord("empire", 100)).Orders.Where(x => x.Unit.Kind == UnitKind.HeavyCavalry).All(x => x.Job == Job.Vanguard && x.CommitsIn == Phase.Approach), "vanguard: the same cataphracts go first");
        Check(Planning.Assign(Strategy.HoldAndShoot, Army(HorseBows(60, "khuzait"), Shields(30, "khuzait")), Lord("khuzait", 100)).Orders.Where(x => x.Unit.Kind == UnitKind.HorseArchers).All(x => x.Job == Job.Harass), "hold and shoot: horse archers shoot too");
        List<BattleUnit> riders = Army(Knights(25, "vlandia", 6), Men(25, "q", "squire", "vlandia", 2, s => { s.Mounted = true; s.Armour = 0.6f; }), Men(25, "r", "knave", "vlandia", 1, s => { s.Mounted = true; s.Armour = 0.6f; }), Shields(50, "vlandia"));
        Check(Planning.Assign(Strategy.HammerAndAnvil, riders, Lord("vlandia", 100)).Orders.Single(x => x.Job == Job.GuardFlank).Unit.TroopId == "knave", "the least trained riders aren't trusted with the waiting");

        Console.WriteLine("22. The course of a plan");
        var c1 = new Course(Strategy.HammerAndAnvil);
        Check(c1.Next(new Progress(), 1) == Phase.Deploy && c1.Next(new Progress { Formed = true }, 1) == Phase.Approach && c1.Next(new Progress { ContactSeconds = 1 }, 1) == Phase.Fix
            && c1.Next(new Progress { ContactSeconds = 3 }, 1) == Phase.Fix && c1.Next(new Progress { ContactSeconds = Tuning.HeldFor }, 1) == Phase.Strike && c1.Next(new Progress { EnemyBroken = 0.7f }, 1) == Phase.Pursue, "deploy, approach, fix, strike, pursue");
        var c2 = new Course(Strategy.HammerAndAnvil, Phase.Fix);
        Check(c2.Next(new Progress { ContactSeconds = 1, AnvilWavers = true }, 1) == Phase.Strike, "the hammer doesn't wait while the anvil breaks");
        bool ends = Every<Strategy>().All(s => { var c = new Course(s); for (int i = 0; i < 400; i++) c.Next(new Progress(), 1); return c.Phase >= Phase.Strike; });
        Check(ends, "no plan waits for ever, even if nothing happens at all");
        int Quiet(bool wants) { var c = new Course(Strategy.HoldAndShoot, Phase.Approach); int i = 0; while (c.Phase < Phase.Strike) c.Next(new Progress { QuietSeconds = i++, WantsTheFight = wants }, 1); return i; }
        Check(Quiet(true) < Quiet(false), "of two sides that both hold, the one that wants the fight goes first");

        Console.WriteLine("23. Second thoughts");
        int Think(float tactics) { var t = new SecondThoughts(); int i = 0; while (!t.Next(Reason.HammerDead, Lord("x", tactics), 1)) i++; return i; }
        Check(Think(200) < Think(0), "a good commander has a new plan sooner");
        var st = new SecondThoughts(); int plans = Enumerable.Range(0, 120).Count(_ => st.Next(Reason.WingGone, Lord("x", 200), 1));
        Check(plans >= 1 && plans <= 3, "and doesn't make one every moment");
        Check(!new SecondThoughts().Next(null, Lord("x", 200), 100), "nor without a reason");
        Check(SecondThoughts.Hears(false, false) && !SecondThoughts.Hears(true, false), "units that left the plan don't hear of the new one");

        Console.WriteLine("24. Leaving the plan and coming back");
        int Gone(int tier) { var b = new Breakout(BattleUnit.TrainingOf(tier), 0); b.Next(new[] { Temptation.EnemyRunsBeforeThem }, Obedience.Discipline(BattleUnit.TrainingOf(tier), "vlandia", false), 1); int i = 0; while (b.Off) { b.Next(new Temptation[0], 0.3f, 1); i++; } return i; }
        Check(Gone(6) == 0 && Gone(1) > 6 && Gone(2) <= Gone(1), "recruits run after a fleeing enemy and are gone for a while; veterans stay");
        Check(Command.Of(true, true, false, true) == Voice.Fear && Command.Of(false, true, true, true) == Voice.Direct && Command.Of(false, false, false, true) == Voice.Plan && Command.Of(false, false, true, true) == Voice.Habit,
            "fear beats a direct order, that beats the plan, and off the plan its habit speaks");
        Choices.DirectOrdersHold = false;
        Check(Command.Of(false, true, true, true) == Voice.Habit && Command.Of(false, true, false, true) == Voice.Direct, "option: raw units can break out of a direct order too");
        Choices.DirectOrdersHold = true;
    }
}
