using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OverhaulAutoResolve.Rules;

partial class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    // Rough soldiers, only for these tests.
    static readonly Troop Levy = new Troop { Id = "levy", Arm = Arm.Foot, Armour = 8, HandDamage = 35 };
    static readonly Troop Sword = new Troop { Id = "sword", Arm = Arm.Foot, Shield = true, Armour = 45, HandDamage = 45 };
    static readonly Troop Mace = new Troop { Id = "mace", Arm = Arm.Foot, Shield = true, Armour = 45, HandDamage = 45, Blunt = 1 };
    static readonly Troop Bow = new Troop { Id = "bow", Arm = Arm.Shooter, Armour = 12, HandDamage = 25, ShotDamage = 45 };
    static readonly Troop Lancer = new Troop { Id = "lancer", Arm = Arm.Horse, Armour = 40, HandDamage = 60 };

    static Group Unit(Troop troop, double men, float training = 0.3f, string id = null, string party = "p") =>
        new Group { Id = id ?? party + "/" + troop.Id, PartyId = party, Troop = troop, Men = men, Training = training };
    static Side Of(Who who, params Group[] groups) { var s = new Side { Who = who }; s.Groups.AddRange(groups); return s; }
    static Side Defender(params Group[] g) => Of(Who.Defender, g);
    static Side Attacker(params Group[] g) => Of(Who.Attacker, g);

    static readonly IBlows Blows = new PlainBlows();

    /// <summary>Average rounds until one side is down to this share of its men, and what is left.</summary>
    static (int rounds, double defender, double attacker) Fight(Side d, Side a, Situation at = null, double until = 0.02)
    {
        at = at ?? new Situation();
        double d0 = d.Men, a0 = a.Men; int round = 0;
        while (round < 2000 && d.Men > until * d0 && a.Men > until * a0)
        {
            at.Round = round++;
            Exchange onA = BattleRules.Strike(d, a, at, Blows), onD = BattleRules.Strike(a, d, at, Blows);
            BattleRules.Apply(a, onA); BattleRules.Apply(d, onD);
        }
        return (round, d.Men / d0, a.Men / a0);
    }
    static double Losses(Side by, Side on, Situation at = null)
    {
        Exchange e = BattleRules.Strike(by, on, at ?? new Situation(), Blows);
        return Enumerable.Range(0, on.Groups.Count).Sum(e.LossesOf);
    }

    static void Main(string[] args)
    {
        // Parts can run side by side: battles (with everything not named here), strength, invariants, tables. None named = all but the tables.
        string part = args.Length > 0 ? args[0] : "all";
        if (part == "tables") { Tables(); return; }
        if (part == "strength") { Strengths(); End(); }
        if (part == "invariants") { Invariants(); End(); }
        Console.WriteLine("Armour, training, numbers");
        var even = Fight(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)));
        Check(Math.Abs(even.defender - even.attacker) < 1e-9, "equal sides lose equally");
        Check(Fight(Defender(Unit(Sword, 100)), Attacker(Unit(Levy, 100))).defender > 0.4, "armoured men beat the same number of levies and keep many");
        Check(Fight(Defender(Unit(Levy, 100, 0.7f)), Attacker(Unit(Levy, 100, 0.2f))).defender > 0.3, "so do better trained ones");
        Check(Fight(Defender(Unit(Levy, 150)), Attacker(Unit(Levy, 100))).defender > 0.4, "and larger numbers");
        Check(Fight(Defender(Unit(Sword, 100)), Attacker(Unit(Sword, 100))).rounds > 1.1 * even.rounds, "armoured fights last longer than fights between levies");
        Exchange blunt = BattleRules.Strike(Defender(Unit(Mace, 100)), Attacker(Unit(Levy, 100)), new Situation(), Blows);
        Check(Math.Abs(blunt.SparedOf(0) - blunt.LossesOf(0)) < 1e-9 && blunt.LossesOf(0) > 0, "men felled by maces are never killed");
        Exchange cut = BattleRules.Strike(Defender(Unit(Sword, 100)), Attacker(Unit(Levy, 100)), new Situation(), Blows);
        Check(cut.SparedOf(0) == 0, "men felled by swords may die");

        Check(PlainBlows.Through(60, 40, 2) > PlainBlows.Through(60, 40, 1) && PlainBlows.Through(60, 40, 1) > PlainBlows.Through(60, 40, 0), "without Damage, armour stops cuts best and blunt blows least, as in the game");
        Troop pike = new Troop { Id = "pike", Arm = Arm.Foot, Spear = true, Armour = 8, HandDamage = 35 };
        double Charge(Troop on, bool charge, Ground ground = Ground.Open) => Losses(Defender(Unit(Lancer, 50)), Attacker(Unit(on, 100)), new Situation { Charge = charge, Ground = ground });
        Check(Charge(Levy, true) > 1.3 * Charge(Levy, false), "a first charge strikes harder");
        Check(Charge(pike, true) < 0.8 * Charge(Levy, true) && Charge(Levy, true, Ground.Crossing) < 0.7 * Charge(Levy, true), "but not into spears or across a river");

        Console.WriteLine("Losses fall unevenly");
        var mixed = Attacker(Unit(Levy, 50), Unit(Sword, 50), Unit(Bow, 50));
        Exchange uneven = BattleRules.Strike(Defender(Unit(Sword, 150)), mixed, new Situation(), Blows);
        Check(uneven.LossesOf(0) > 1.3 * uneven.LossesOf(1), "poorly armoured men in the same line fall faster");
        Check(uneven.LossesOf(2) < uneven.LossesOf(0), "archers behind the line fall slower than the levies in it");
        var twoUnits = Attacker(Unit(Levy, 30, 0.1f, "raw"), Unit(Levy, 30, 0.8f, "drilled"));
        var shares = new LossShares();
        for (int i = 0; i < 5; i++) { Exchange e = BattleRules.Strike(Defender(Unit(Sword, 60)), twoUnits, new Situation(), Blows); shares.Add(twoUnits, e); BattleRules.Apply(twoUnits, e); }
        Check(shares.Of("raw") > shares.Of("drilled") && Math.Abs(shares.Of("raw") + shares.Of("drilled") - 1) < 1e-5, $"of two units of one troop type, the raw one takes {shares.Of("raw"):P0} of the losses");
        Check(shares.Of("nobody") == 0, "a unit that wasn't there has no share");

        Console.WriteLine("Situation");
        var normal = Losses(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)));
        var ambush = new Situation { Surprised = Who.Attacker, SurpriseRounds = 3, AttackerReady = 0.4f };
        Check(Losses(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)), ambush) > 1.3 * normal && Losses(Attacker(Unit(Levy, 100)), Defender(Unit(Levy, 100)), ambush) < 0.5 * normal, "the surprised lose more and strike back less");
        ambush.Round = 3; ambush.AttackerReady = BattleRules.ReadyIn(3, 0.4f, true, 3);
        Check(Math.Abs(Losses(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)), ambush) - normal) < 1e-9, "but only in the first rounds");
        Check(Losses(Defender(Unit(Lancer, 50)), Attacker(Unit(Levy, 100)), new Situation { Ground = Ground.Forest }) < 0.8 * Losses(Defender(Unit(Lancer, 50)), Attacker(Unit(Levy, 100))), "horsemen do worse in a forest");
        Check(Losses(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)), new Situation { Stage = Stage.Skirmish }) == 0 && Losses(Defender(Unit(Bow, 100)), Attacker(Unit(Levy, 100)), new Situation { Stage = Stage.Skirmish }) > 0, "in a skirmish archers fight and footmen don't");
        var chase = new Situation { Stage = Stage.Pursuit, Fleeing = Who.Attacker };
        Check(Losses(Attacker(Unit(Levy, 100)), Defender(Unit(Lancer, 100)), chase) == 0 && Losses(Defender(Unit(Lancer, 100)), Attacker(Unit(Levy, 100)), chase) > 0, "those who flee don't strike back");
        var shaken = Defender(Unit(Levy, 100)); shaken.Morale = 15;
        Check(Losses(shaken, Attacker(Unit(Levy, 100))) < 0.8 * normal, "men with low morale fight worse");
        Check(Losses(Defender(), Attacker(Unit(Levy, 5))) == 0 && Losses(Defender(Unit(Levy, 5)), Attacker()) == 0 && Losses(Defender(Unit(Levy, 0)), Attacker(Unit(Levy, 5))) == 0, "nobody there, nothing happens");

        Console.WriteLine("Answering the game hit by hit (an imitation of its loop)");
        Imitate("one troop type a side", Defender(Unit(Levy, 80)), Attacker(Unit(Sword, 60)));
        Imitate("mixed parties", Defender(Unit(Levy, 60), Unit(Bow, 30), Unit(Mace, 25), Unit(Lancer, 10)), Attacker(Unit(Levy, 40, 0.2f, "a", "p1"), Unit(Sword, 40, 0.5f, "b", "p1"), Unit(Bow, 20, 0.3f, "c", "p2")));
        Imitate("a handful of men", Defender(Unit(Levy, 6)), Attacker(Unit(Lancer, 1), Unit(Levy, 4)));
        Imitate("three knights among many levies", Defender(Unit(Lancer, 3, 0.9f), Unit(Levy, 200, 0.1f)), Attacker(Unit(Levy, 150)));
        Imitate("a skirmish, where only 20 archers of 200 men fight", Defender(Unit(Bow, 20, 0.8f), Unit(Levy, 180)), Attacker(Unit(Levy, 60), Unit(Bow, 40)), Stage.Skirmish);
        var fleeing = new HitPlan(Attacker(Unit(Levy, 10)), Defender(Unit(Levy, 10)), BattleRules.Strike(Attacker(Unit(Levy, 10)), Defender(Unit(Levy, 10)), chase, Blows));
        Check(fleeing.Hits == 0, "a side that can't strike gets no hits");
        Check(!fleeing.TryGet("p", "levy", "p", "stranger", out _, out _), "men who weren't planned for are left to the game");

        Console.WriteLine("Pace and speed");
        int ours = Fight(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)), null, 0.5).rounds, normal100 = 0;
        // The normal game: men^0.6 hits a round for either side, about 30% of which fell a man.
        for (double men = 100; men > 50; men -= 0.3 * Math.Pow(men, 0.6)) normal100++;
        Check(Math.Abs(ours - normal100) <= 3, $"100 levies a side lose half their men in {ours} rounds; in the normal game about {normal100}");
        Side big1 = Defender(Enumerable.Range(0, 60).Select(i => Unit(new Troop { Id = "t" + i, Arm = (Arm)(i % 4), Armour = i, HandDamage = 40, ShotDamage = 30 }, 15, 0.3f, "d" + i, "p" + i / 10)).ToArray());
        Side big2 = Attacker(Enumerable.Range(0, 60).Select(i => Unit(new Troop { Id = "t" + i, Arm = (Arm)(i % 4), Armour = i, HandDamage = 40, ShotDamage = 30 }, 15, 0.3f, "a" + i, "q" + i / 10)).ToArray());
        void Round() { Exchange x = BattleRules.Strike(big1, big2, new Situation(), Blows), y = BattleRules.Strike(big2, big1, new Situation(), Blows); new HitPlan(big1, big2, x); new HitPlan(big2, big1, y); }
        for (int i = 0; i < 300; i++) Round();
        var clock = Stopwatch.StartNew(); for (int i = 0; i < 200; i++) Round();
        double ms = clock.Elapsed.TotalMilliseconds / 200;
        Check(ms < 5, $"a round between two armies of 900 men in 60 groups each takes {ms:0.00} ms");

        WholeBattles(); OneFigure(); Fallbacks(); UnitShares(); Special(); Watching();
        if (part == "all") { Strengths(); Invariants(); }
        End();
    }

    static void End()
    {
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        Environment.Exit(_failed == 0 ? 0 : 1);
    }

    /// <summary>
    /// One round the way the game plays it: random hits from both sides, each between two men picked at random, until the hits run out.
    /// Its average losses must be the ones the rules worked out.
    /// </summary>
    static void Imitate(string name, Side d, Side a, Stage stage = Stage.Main, int times = 20000)
    {
        var random = new Random(3);
        var at = new Situation { Stage = stage };
        // Some way into the battle, when men are falling.
        for (int i = 0; i < 6; i++)
        {
            Exchange x = BattleRules.Strike(d, a, at, Blows), y = BattleRules.Strike(a, d, at, Blows);
            BattleRules.Apply(a, x); BattleRules.Apply(d, y);
        }
        foreach (Group g in d.Groups.Concat(a.Groups)) g.Men = Math.Ceiling(g.Men);
        Exchange onA = BattleRules.Strike(d, a, at, Blows), onD = BattleRules.Strike(a, d, at, Blows);
        HitPlan planD = new HitPlan(d, a, onA), planA = new HitPlan(a, d, onD);
        var fell = new[] { new double[d.Groups.Count], new double[a.Groups.Count] };
        double knocked = 0;
        List<Group> Men(Side s) => s.Groups.SelectMany(g => Enumerable.Repeat(g, (int)g.Men)).ToList();
        for (int t = 0; t < times; t++)
        {
            var men = new[] { Men(d), Men(a) };
            var left = new[] { planD.Hits, planA.Hits };
            while (left[0] + left[1] > 0 && men[0].Count > 0 && men[1].Count > 0)
            {
                int s = random.NextDouble() < (double)left[0] / (left[0] + left[1]) ? 0 : 1, v = 1 - s;
                left[s]--;
                Group striker = men[s][random.Next(men[s].Count)]; int who = random.Next(men[v].Count); Group struck = men[v][who];
                (s == 0 ? planD : planA).TryGet(striker.PartyId, striker.Troop.Id, struck.PartyId, struck.Troop.Id, out float chance, out float ko);
                if (random.NextDouble() >= chance) continue;
                men[v].RemoveAt(who);
                fell[v][(v == 0 ? d : a).Groups.IndexOf(struck)]++;
                if (random.NextDouble() < ko) knocked++;
            }
        }
        double worst = 0, wanted = 0, got = 0, wantedOut = 0;
        for (int side = 0; side < 2; side++)
            for (int g = 0; g < fell[side].Length; g++)
            {
                Exchange e = side == 0 ? onD : onA;
                double want = e.LossesOf(g), have = fell[side][g] / times;
                wanted += want; got += have; wantedOut += e.SparedOf(g);
                // In small groups one man is a lot; count the error against at least a tenth of a man.
                worst = Math.Max(worst, Math.Abs(have - want) / Math.Max(0.1, want));
            }
        Check(worst < 0.1 && Math.Abs(knocked / times - wantedOut) < 0.1 * Math.Max(0.1, wantedOut),
            $"{name}: {wanted:0.0} men should fall in a round, {got:0.0} do, the worst group is off by {worst:P0} ({planD.Hits} and {planA.Hits} hits)");
    }
}
