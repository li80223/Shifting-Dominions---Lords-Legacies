using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static Weakness Steady => new Weakness { Loose = 0.2f };
    static Weakness Exposed => new Weakness { TurnedAway = 1, Busy = 1, Loose = 0.5f, Outnumbered = 0.5f };

    static Seen Foe(int id, UnitKind kind, float gap, Weakness look = default, bool comes = false, float held = 0, float help = 60, float luck = 0) =>
        new Seen { Id = id, Kind = kind, Gap = gap, Look = look, Comes = comes, HeldSeconds = held, HelpSeconds = help, Luck = luck };

    static Standards Way(UnitKind kind, string culture, float training = 0.45f, float shields = 0, float polearms = 0) =>
        new Standards(kind, culture, training, new Outfit { Shields = shields, Polearms = polearms });

    static void ConductTests()
    {
        Console.WriteLine("13. What a unit carries, and its shape");
        BattleUnit half = BattleUnit.WorkOut(Men(10, "p", "t", "empire", 3, s => { s.Shield = s.Agent % 2 == 0; s.Polearm = true; s.Armour = 0.4f; }))[0];
        Check(Math.Abs(half.Outfit.Shields - 0.5f) < 1e-5 && half.Outfit.Polearms == 1 && Math.Abs(half.Outfit.Armour - 0.4f) < 1e-5, "a unit knows what its men carry");
        Check(Way(UnitKind.Line, "empire", 0.5f, 1).ShapeFor(Pressure.Arrows) == Shape.ShieldWall && Way(UnitKind.Shock, "empire").ShapeFor(Pressure.Arrows) == Shape.Loose, "under arrows: shields close up, others spread out");
        Check(Way(UnitKind.HeavyCavalry, "empire", 0.6f).ShapeFor(Pressure.OwnCharge) == Shape.Wedge && Way(UnitKind.HeavyCavalry, "empire", 0.1f).ShapeFor(Pressure.OwnCharge) == Shape.Line, "trained cataphracts charge in a wedge");
        Check(Way(UnitKind.Spears, "empire", 0.6f, 0, 1).ShapeFor(Pressure.Surrounded) == Shape.Square && Way(UnitKind.Spears, "empire", 0.1f, 0, 1).ShapeFor(Pressure.Surrounded) == Shape.Swarm, "surrounded: drilled spears make a square, recruits a crowd");
        Check(Way(UnitKind.Shock, "battania", 0.15f).ShapeFor(Pressure.OwnCharge) == Shape.Swarm && Way(UnitKind.Shock, "empire", 0.15f).ShapeFor(Pressure.OwnCharge) == Shape.Line, "raw Battanians charge as a crowd, raw imperials in a line");

        Console.WriteLine("14. Steppe horsemen");
        var bow = new Own { Missiles = true };
        Act First1(Standards way, Own own, params Seen[] foes) => new Conduct(way).Next(own, foes, 0.5f);
        Standards steppe = Way(UnitKind.HorseArchers, "khuzait");
        Check(First1(steppe, bow, Foe(1, UnitKind.Line, 80, Steady)).Move == Move.Skirmish, "they circle and shoot at a steady line");
        Check(First1(steppe, new Own(), Foe(1, UnitKind.Line, 80, Steady)).Move == Move.WaitAside, "without arrows they keep away and wait");
        Check(First1(steppe, bow, Foe(1, UnitKind.Line, 80, Steady), Foe(2, UnitKind.Archers, 90, Exposed)) is { Move: Move.Strike, Target: 2 }, "they pick out the vulnerable unit");
        Check(First1(steppe, bow, Foe(2, UnitKind.Archers, 90, Exposed, help: 8)).Move != Move.Strike, "but not when help would be there before they are out");
        Check(First1(steppe, bow, Foe(2, UnitKind.Archers, 90, Exposed), Foe(3, UnitKind.HeavyCavalry, 50, Steady, comes: true)) is { Move: Move.Evade, Target: 3 }, "when heavy riders come they leave, however good the prey");
        Check(First1(steppe, bow, Foe(1, UnitKind.Line, 20, Steady, comes: true)).Move == Move.FeignFlight && First1(Way(UnitKind.HorseArchers, "khuzait", 0.15f), bow, Foe(1, UnitKind.Line, 20, Steady, comes: true)).Move == Move.Evade,
            "from foot, trained ones run on purpose, raw ones just run");
        var tempting = new Weakness { Busy = 1, TurnedAway = 1 };
        Check(First1(Way(UnitKind.HorseArchers, "khuzait", 0.05f), bow, Foe(1, UnitKind.Line, 80, tempting, luck: 1)).Move == Move.Strike && First1(Way(UnitKind.HorseArchers, "khuzait", 0.95f), bow, Foe(1, UnitKind.Line, 80, tempting, luck: 1)).Move == Move.Skirmish,
            "they attack what they believe to be weak: raw ones are fooled, the best are not");
        Check(Enumerable.Range(-10, 21).All(l => First1(Way(UnitKind.HorseArchers, "khuzait", 0.05f), bow, Foe(1, UnitKind.Line, 80, Steady, luck: l / 10f)).Move != Move.Strike), "not even the rawest attack a steady shield wall");

        Own Quiet(float q, bool arrows) => new Own { Missiles = arrows, QuietSeconds = q };
        float over = Tuning.EvadesPatiently + Tuning.PatienceWears;
        Check(First1(steppe, Quiet(30, false), Foe(1, UnitKind.Spears, 80, Steady)).Move == Move.WaitAside && First1(steppe, Quiet(over, false), Foe(1, UnitKind.Spears, 80, Steady, comes: true)).Move == Move.Strike, "after a long time in which nobody is hurt, even they attack");

        var last = new Conduct(steppe); var two = new[] { Foe(1, UnitKind.Line, 24, Steady, comes: true), Foe(2, UnitKind.Line, 20, Steady, comes: true) };
        Check(Enumerable.Range(0, 10).All(_ => last.Next(Quiet(over, false), two, 0.5f).Move == Move.Strike), "and then they go through with it, though a second unit comes");
        var empty = new Conduct(steppe); var calm = Enumerable.Range(0, 240).Select(_ => empty.Next(Quiet(0, false), new[] { Foe(1, UnitKind.Line, 80, Steady) }, 0.5f).Move).ToList();
        Check(calm[0] == Move.WaitAside && calm.Last() == Move.Strike, "out of arrows, they don't wait for ever while others fight");
        var bowmen = new Conduct(Way(UnitKind.Archers, "battania")); var chased = Enumerable.Range(0, 60).Select(_ => bowmen.Next(new Own { Missiles = true }, two, 0.5f).Move).ToList();
        Check(chased[0] == Move.Evade && chased.Last() == Move.Strike, "archers on foot back away for a while, then turn and fight");

        Console.WriteLine("15. A pass: in, out, in order again");
        List<Move> Ride(Standards way, Own own, Func<int, Seen[]> foes, int steps) { var c = new Conduct(way); return Enumerable.Range(0, steps).Select(i => { Own o = own; o.InContact = i >= 10 && i < 40; return c.Next(o, foes(i), 0.5f).Move; }).ToList(); }
        List<Move> light = Ride(steppe, bow, i => new[] { Foe(2, UnitKind.Archers, i < 10 ? 90 - 9 * i : i < 22 ? 1 : 5 * (i - 21), Exposed) }, 80);
        Check(light[0] == Move.Strike && light.Contains(Move.PullOut) && light.Contains(Move.FormUp) && light.LastIndexOf(Move.Strike) > light.IndexOf(Move.FormUp), "they strike, pull out, form up, and only then strike again");
        int hits = light.TakeWhile(m => m == Move.Strike).Count() - 10;
        List<Move> heavy = Ride(Way(UnitKind.HeavyCavalry, "empire"), new Own { Job = Job.Vanguard, Committed = true }, i => new[] { Foe(2, UnitKind.Archers, i < 10 ? 90 - 9 * i : i < 30 ? 1 : 5 * (i - 29), Exposed) }, 80);
        Check(hits > 0 && heavy.TakeWhile(m => m == Move.Strike).Count() - 10 > hits, "heavy riders stay in longer than light ones");
        Check(Way(UnitKind.HeavyCavalry, "empire", 0.9f).FormUpSeconds < Way(UnitKind.HeavyCavalry, "empire", 0.1f).FormUpSeconds, "trained riders are ready again sooner");
        Check(!Ride(steppe, bow, i => new[] { Foe(2, UnitKind.Line, 1, Exposed) }, 200).Skip(120).All(m => m == Move.PullOut), "a unit that can't get clear stops trying after a while");

        Console.WriteLine("16. Cataphracts in the plan");
        Standards cata = Way(UnitKind.HeavyCavalry, "empire", 0.6f);
        Own Has(Job job, bool now) => new Own { Job = job, Committed = now };
        var archers = Foe(1, UnitKind.Archers, 90, new Weakness { Loose = 0.8f });
        var spears = Foe(2, UnitKind.Spears, 70, new Weakness { Loose = 0.1f });
        Check(First1(cata, Has(Job.Vanguard, true), spears, archers) is { Move: Move.Strike, Target: 1 }, "as vanguard they break in at the loosest unit, not at the spears");
        Check(First1(cata, Has(Job.Hammer, true), spears, archers).Move == Move.WaitAside, "as hammer they wait while nobody holds the enemy");
        Check(First1(cata, Has(Job.Hammer, false), Foe(2, UnitKind.Line, 70, Exposed, held: 20)).Move == Move.WaitAside, "and while it isn't their phase, however good it looks");
        Check(First1(cata, Has(Job.Hammer, true), archers, Foe(2, UnitKind.Line, 70, new Weakness { Busy = 1 }, held: Tuning.HeldFor)) is { Move: Move.Strike, Target: 2 }, "they fall on the one who has been held long enough");
        var forgotten = new Conduct(cata);
        Check(Enumerable.Range(0, 300).Select(_ => forgotten.Next(Has(Job.Hammer, true), new[] { archers }, 0.5f).Move).ToList() is var w && w[100] == Move.WaitAside && w.Contains(Move.Strike), "a hammer whose chance never comes goes in the end");
        Own gone = Has(Job.Hammer, false); gone.OffPlan = true;
        Check(First1(cata, gone, archers).Move == Move.Strike, "once they break out of the plan they charge");
        Check(First1(cata, Has(Job.Hammer, false), Foe(3, UnitKind.HeavyCavalry, 40, Steady, comes: true)).Move == Move.Strike, "charged by riders, they meet them at the gallop");

        Console.WriteLine("17. Foot in the plan");
        Standards pikes = Way(UnitKind.Spears, "empire", 0.5f, 0, 1), wall = Way(UnitKind.Line, "empire", 0.5f, 1);
        Own touching = Has(Job.Anvil, true); touching.InContact = true;
        Check(First1(wall, Has(Job.Anvil, true), Foe(1, UnitKind.Line, 60, Steady)).Move == Move.Advance && First1(wall, touching, Foe(1, UnitKind.Line, 2, Exposed)).Move == Move.Hold, "the anvil goes up to the enemy, then stays, whatever tempts it");
        Check(First1(pikes, Has(Job.Line, false), Foe(1, UnitKind.HeavyCavalry, 50, Steady, comes: true)).Move == Move.Brace, "spears brace against riders");
        Check(First1(wall, Has(Job.Line, true), Foe(1, UnitKind.Line, 60, Steady)).Move == Move.Advance && First1(wall, Has(Job.Line, false), Foe(1, UnitKind.Line, 60, Steady)).Move == Move.Hold, "a line goes when it is its turn");
        Own offLine = Has(Job.Line, false); offLine.OffPlan = true;
        Check(First1(Way(UnitKind.Line, "battania", 0.1f, 1), offLine, Foe(1, UnitKind.Line, 60, Steady)).Move == Move.Strike && First1(wall, offLine, Foe(1, UnitKind.Line, 60, Steady)).Move == Move.Hold, "off the plan, Battanians run at the enemy and imperials stand");
        Standards shooters = Way(UnitKind.Archers, "vlandia");
        Check(First1(shooters, new Own { Job = Job.Shoot, Committed = true, Missiles = true }, Foe(1, UnitKind.Line, 70, Steady)).Move == Move.Shoot
            && First1(shooters, new Own { Job = Job.Shoot, Committed = true, Missiles = true }, Foe(1, UnitKind.Line, 20, Steady, comes: true)).Move == Move.Evade
            && First1(shooters, new Own { Job = Job.Shoot, Committed = true }, Foe(1, UnitKind.Line, 70, Exposed)).Move == Move.Strike, "archers shoot, make way for those who come, and help out when their arrows are gone");
        Check(First1(wall, Has(Job.Line, true), Foe(1, UnitKind.Line, 10) with { Runs = true }, Foe(2, UnitKind.Line, 60, Steady)).Target == 2, "those who run don't draw a line that has others to fight");

        Console.WriteLine("18. No situation without an answer");
        var jobs = Every<Job>().Select(j => (Job?)j).Append(null).ToArray();
        bool sane = true;
        foreach (UnitKind kind in Every<UnitKind>()) foreach (Job? job in jobs) for (int bits = 0; bits < 32; bits++)
        {
            var own = new Own { Job = job, Committed = (bits & 1) != 0, OffPlan = (bits & 2) != 0, Missiles = (bits & 4) != 0, InContact = (bits & 8) != 0 };
            var foes = (bits & 16) != 0 ? new Seen[0] : new[] { Foe(7, UnitKind.Line, 30, Steady, comes: true), Foe(8, UnitKind.HeavyCavalry, 30, Exposed) };
            var c = new Conduct(Way(kind, "aserai"));
            for (int i = 0; i < 6; i++) { Act a = c.Next(own, foes, 3); sane &= a.Target == -1 || foes.Any(f => f.Id == a.Target); }
            c.Next(own, new Seen[0], 1);
        }
        Check(sane, "every kind with every job, with and without enemies, names no enemy that isn't there");
        Check(new[] { Job.Reserve, Job.Vanguard, Job.Hammer }.All(j => First1(cata, Has(j, true), Foe(1, UnitKind.Spears, 900)).Move is Move.Strike or Move.WaitAside), "spears far away are an enemy too, if there is no other");
        float a1 = Dice.Of(1, 2, 3).Luck();
        Check(a1 == Dice.Of(1, 2, 3).Luck() && a1 != Dice.Of(1, 3, 2).Luck(), "luck about one enemy stays the same when he looks again");
        var dice = new Dice(5); var many = Enumerable.Range(0, 10000).Select(_ => dice.Next()).ToList();
        Check(Math.Abs(many.Average() - 0.5) < 0.02 && many.Min() >= 0 && many.Max() < 1, "and is fair on average");
    }
}
