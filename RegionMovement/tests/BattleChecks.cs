using System;
using System.Collections.Generic;
using System.Linq;
using RegionMovement;

/// <summary>Battles in stages.</summary>
static class BattleChecks
{
    private static FightForce Force(string id, double men, double horse = 0.2, double shooters = 0.2) =>
        new FightForce().Add(new Contingent { PartyId = id, Foot = men * (1 - horse - shooters), Shooters = men * shooters, Horse = men * horse });

    private static StagedBattle Battle(FightForce d, FightForce a, SurpriseLevel level = SurpriseLevel.None, PlanSettings s = null) =>
        new StagedBattle("b1", 1, d, a, EncounterKind.Attack, FightSide.Defender, FieldActions.Effect(level, s), s);

    private static StagedBattle Fight(StagedBattle b, Func<int, double> roll, int most = 200)
    {
        var losses = new PlainRound();
        for (int i = 0; i < most && b.Stage != FightStage.Over; i++) b.Step(losses, roll(i));
        return b;
    }

    public static void Run(RegionMap map, Region start)
    {
        Console.WriteLine();
        Console.WriteLine("-- Planned: battles in stages --");
        Stages();
        Outcomes();
        Joining(map, start);
        Telling(map, start);
    }

    private static void Stages()
    {
        FightForce d = Force("d", 100), a = Force("a", 100);
        StagedBattle b = Battle(d, a);
        b.Step(new PlainRound(), 0.5);
        double skirmish = d.Lost;
        Plan.Check("it opens with a skirmish, and few fall", b.Stage == FightStage.Skirmish && skirmish > 0 && skirmish < 2);
        a.Order = FightOrder.Press;
        b.Step(new PlainRound(), 0.5);
        Plan.Check("one side pressing brings on the main fight, at several times the losses", b.Stage == FightStage.Main && d.Lost - skirmish > 3 * skirmish);
        d.Order = FightOrder.Withdraw;
        b.Step(new PlainRound(), 0.5);
        Plan.Check("nobody can just walk out of the main fight", b.Stage == FightStage.Main && !b.MayWithdraw(FightSide.Defender));
        Fight(b, _ => 0.5);
        Plan.Check("later it can, and is pursued", b.End == FightEnd.Withdrew && b.Loser == FightSide.Defender && b.StageRounds == PlanSettings.Current.PursuitRounds && StageRules.LeavesDisorganised(b));

        FightForce shy = Force("d", 50);
        shy.Order = FightOrder.Withdraw;
        b = Fight(Battle(shy, Force("a", 200)), _ => 0.5);
        Plan.Check("from the skirmish a side slips off unharmed, even against odds", b.End == FightEnd.Disengaged && shy.Lost == 0 && !StageRules.LeavesDisorganised(b));
        b = Fight(Battle(Force("d", 100), Force("a", 100)), _ => 0.5);
        Plan.Check("two sides that only hold part after three hours", b.End == FightEnd.Standoff && b.Loser == FightSide.None && b.Rounds == PlanSettings.Current.SkirmishRounds);

        FightForce w1 = Force("d", 100), w2 = Force("a", 100);
        w1.Order = w2.Order = FightOrder.Withdraw;
        b = Fight(Battle(w1, w2), _ => 0.5);
        Plan.Check("when both withdraw, nobody has lost", b.End == FightEnd.Standoff && b.Loser == FightSide.None && w1.Lost == 0);

        FightForce caught = Force("d", 100);
        caught.Order = FightOrder.Withdraw;
        b = Battle(caught, Force("a", 60), SurpriseLevel.Full);
        Plan.Check("an ambush skips the skirmish; the surprised lose heart once and can't leave", b.Stage == FightStage.Main && caught.Morale == 50 - PlanSettings.Current.FullSurpriseMorale && !b.MayWithdraw(FightSide.Defender) && b.ReadyNow(FightSide.Defender) == 0.4);
        for (int i = 0; i < 4; i++) b.Step(new PlainRound(), 0.5);
        Plan.Check("surprise passes, and the rest come up", !b.StillSurprised(FightSide.Defender) && b.ReadyNow(FightSide.Defender) > 0.4);

        FightForce landed = Force("d", 100), fit = Force("d", 100), column = Force("d", 1500);
        landed.Ready = 0.6; column.Ready = 0.2; column.TailHours = 2;
        StagedBattle beach = Battle(landed, Force("a", 100)), march = Battle(column, Force("a", 1500)), usual = Battle(fit, Force("a", 100));
        beach.Attacker.Order = usual.Attacker.Order = march.Attacker.Order = FightOrder.Press;
        bool firstRound = beach.ReadyNow(FightSide.Defender) == 0.6;
        beach.Step(new PlainRound(), 0.5); usual.Step(new PlainRound(), 0.5);
        Plan.Check("a landing party fights its first round with 60%, and then with all", firstRound && beach.ReadyNow(FightSide.Defender) == 1 && beach.Attacker.Lost < usual.Attacker.Lost);
        bool rising = true;
        double all = march.AllReadyRounds(FightSide.Defender);
        for (int i = 0; i < 6; i++)
        {
            double expect = i >= all ? 1 : 0.2 + 0.8 * i / all;
            if (Math.Abs(march.ReadyNow(FightSide.Defender) - expect) > 1e-9) rising = false;
            march.Step(new PlainRound(), 0.5);
        }
        Plan.Check($"a long column comes up evenly, all of it after {all:0.0} rounds", rising && all > 3 && all < 4);

        bool always = true;
        foreach (SurpriseLevel level in new[] { SurpriseLevel.Half, SurpriseLevel.Full })
            foreach (FightSide side in new[] { FightSide.Defender, FightSide.Attacker })
            {
                // Neither side presses, which would otherwise leave them skirmishing.
                var trap = new StagedBattle("t", 1, Force("d", 100), Force("a", 100), EncounterKind.Ambush, side, FieldActions.Effect(level));
                if (trap.Stage != FightStage.Main) always = false;
                trap.Step(new PlainRound(), 0.5);
                if (trap.Stage != FightStage.Main) always = false;
            }
        Plan.Check("half or full, and whoever is surprised: the main fight from the first round", always);
        Plan.Check("a failed ambush opens with a skirmish like any attack", Battle(Force("d", 100), Force("a", 100), SurpriseLevel.None).Stage == FightStage.Skirmish);

        PlanSettings plain = PlanSettings.Current.Copy(), nights = PlanSettings.Current.Copy();
        plain.SkirmishStage = false; nights.PauseAtNight = true;
        Plan.Check("variant: no skirmish stage", Battle(Force("d", 100), Force("a", 100), s: plain).Stage == FightStage.Main);
        FightForce dn = Force("d", 100), an = Force("a", 100);
        an.Order = FightOrder.Press;
        b = Battle(dn, an, s: nights);
        for (int i = 0; i < 6; i++) b.Step(new PlainRound(), 0.5, night: true);
        Plan.Check("variant: no fighting at night, but time passes", b.Rounds == 0 && b.Hours == 3 && dn.Lost == 0);
    }

    private static void Outcomes()
    {
        (double wins, double lostA, double lostD, double hours) Many(double attackers, double defenders, SurpriseLevel level, bool pursue = true, double horse = 0.2)
        {
            var rnd = new Random(9);
            double wins = 0, la = 0, ld = 0, h = 0;
            const int n = 400;
            for (int i = 0; i < n; i++)
            {
                FightForce d = Force("d", defenders), a = Force("a", attackers, horse);
                a.Order = d.Order = FightOrder.Press; a.Pursues = pursue;
                StagedBattle b = Fight(Battle(d, a, level), _ => rnd.NextDouble());
                if (b.Loser == FightSide.Defender) wins++;
                la += a.Lost; ld += d.Lost; h += b.Hours;
            }
            return (wins / n, la / n, ld / n, h / n);
        }
        foreach (var (at, de) in new[] { (100, 100), (200, 100), (60, 100), (600, 500) })
            foreach (SurpriseLevel level in new[] { SurpriseLevel.None, SurpriseLevel.Half, SurpriseLevel.Full })
            {
                var r = Many(at, de, level);
                Console.WriteLine($"  {at,3} attack {de,3}, defender surprised: {level,-4} -> attacker wins {r.wins,4:P0}, loses {r.lostA,3:0}, defender {r.lostD,3:0}, {r.hours:0.0} h");
            }
        var even = Many(100, 100, SurpriseLevel.None); var full = Many(100, 100, SurpriseLevel.Full); var small = Many(60, 100, SurpriseLevel.Full); var smallFair = Many(60, 100, SurpriseLevel.None);
        Plan.Check("equal sides win about equally often", even.wins > 0.35 && even.wins < 0.65);
        Plan.Check("the bigger side wins, and surprise turns an even fight", Many(200, 100, SurpriseLevel.None).wins > 0.9 && full.wins > 0.9 && full.lostA < even.lostA);
        Plan.Check("an ambush gives 60 a chance against 100 that they don't have in the open", small.wins > smallFair.wins + 0.3);
        Plan.Check("pursuit costs the loser men, more so against horse", Many(200, 100, SurpriseLevel.None).lostD > Many(200, 100, SurpriseLevel.None, false).lostD + 1
            && Many(200, 100, SurpriseLevel.None, true, 0.7).lostD > Many(200, 100, SurpriseLevel.None, true, 0).lostD);
        FightForce x = Force("d", 100), y = Force("a", 90);
        x.Order = y.Order = FightOrder.Press;
        StagedBattle one = Fight(Battle(x, y), i => (i * 7 % 10) / 10.0);
        FightForce x2 = Force("d", 100), y2 = Force("a", 90);
        x2.Order = y2.Order = FightOrder.Press;
        StagedBattle two = Fight(Battle(x2, y2), i => (i * 7 % 10) / 10.0);
        Plan.Check("the same rolls give the same battle", one.Loser == two.Loser && one.Rounds == two.Rounds && x.Lost == x2.Lost);
        Plan.Check("no men appear or vanish", Math.Abs(x.Men + x.Lost - 100) < 1e-6 && Math.Abs(y.Men + y.Lost - 90) < 1e-6);
        Plan.Check("AI: presses when stronger, leaves when hopeless, holds for help", StageRules.Suggest(FightStage.Skirmish, 1.5, false) == FightOrder.Press
            && StageRules.Suggest(FightStage.Skirmish, 0.4, false) == FightOrder.Withdraw && StageRules.Suggest(FightStage.Skirmish, 0.4, true) == FightOrder.Hold
            && StageRules.Suggest(FightStage.Main, 0.3, false) == FightOrder.Withdraw && StageRules.Suggest(FightStage.Main, 0.6, false) == FightOrder.Press);
    }

    private static void Joining(RegionMap map, Region at)
    {
        Region next = map.Regions[at.Links.First(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand).To];
        double hours = StageRules.JoinHours(map, Plan.Party("friend", 100, next), at.Id);
        Plan.Check($"a friend next door joins after its crossing ({hours:0.0} h), one far away can't", hours > 0.3 && hours < 6
            && StageRules.JoinHours(map, Plan.Party("far", 100, map.Regions.Last(r => r != null && r.IsLand && r.SpotFaces.Length > 0)), at.Id) < 0);
        PlanSettings here = PlanSettings.Current.Copy();
        here.JoinFromNextBlock = false;
        Plan.Check("variant: only the same block joins", StageRules.JoinHours(map, Plan.Party("friend", 100, next), at.Id, here) < 0 && StageRules.JoinHours(map, Plan.Party("friend", 100, at), at.Id, here) == 0);
        FightForce d = Force("d", 100), a = Force("a", 130);
        d.Order = FightOrder.Hold;
        StagedBattle b = Battle(d, a);
        b.Join(FightSide.Defender, new Contingent { PartyId = "friend", Foot = 100, Arrives = 1 });
        b.Step(new PlainRound(), 0.5); b.Step(new PlainRound(), 0.5);
        bool notYet = d.Parties.Count == 1;
        b.Step(new PlainRound(), 0.5);
        Plan.Check("holding buys time for friends to arrive", notYet && d.Parties.Contains("friend") && d.Joined == 200 && d.Men > a.Men);

        var links = at.Links.Where(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand && map.Regions[l.To].SpotFaces.Length > 0).Select(l => l.To).ToList();
        int back = StageRules.RetreatBlock(map, at.Id, links[0], new int[0], new int[0]);
        Plan.Check("the beaten fall back to a neighbour, not towards the winner", links.Contains(back) && (links.Count == 1 || back != links[0]));
        Plan.Check("towards friends if there are any; surrounded, they are trapped", StageRules.RetreatBlock(map, at.Id, 0, new int[0], new[] { links.Last() }) == links.Last()
            && StageRules.RetreatBlock(map, at.Id, 0, links, new int[0]) == 0);
        FieldParty landed = Plan.Party("raiders", 100, at); landed.Disorganised = true;
        FieldParty column = Plan.Party("army", 1000, at, beasts: 200); column.Moving = true;
        Plan.Check("landing parties and long columns aren't all ready, warned ones are", StageRules.ReadyAtStart(landed) == PlanSettings.Current.DisorganisedReady
            && StageRules.ReadyAtStart(column) < 0.5 && StageRules.ReadyAtStart(column, 5) == 1);
    }

    private static void Telling(RegionMap map, Region at)
    {
        FightForce d = Force("d", 100), a = Force("a", 200);
        a.Order = d.Order = FightOrder.Press;
        var b = new StagedBattle("b7", at.Id, d, a, EncounterKind.Ambush, FightSide.Defender, FieldActions.Effect(SurpriseLevel.Half));
        BattleView View() => BattleView.Of(b, map, false);
        BattleBook.Set(b, View());
        Plan.Check("switched off, nobody is told anything", !BattleBook.TryGet("d", out _));
        PlanSettings before = PlanSettings.Current, on = before.Copy();
        on.PublishBattles = true;
        PlanSettings.Current = on;
        try
        {
            Plan.Check("switched on, both sides find their battle", BattleBook.TryGet("d", out BattleView v) && v.BattleId == "b7" && v.Surprised == FightSide.Defender && v.Surprise == 0.5f
                && v.SurpriseRounds == 1 && v.SurpriseMorale == 8 && v.DefenderReady == 0.7f && v.AttackerReady == 1 && Math.Abs(v.DefenderAllReady - 0.3f) < 1e-6 && v.AttackerAllReady == 0 && v.Fleeing == FightSide.None
                && BattleBook.TryGet("a", out _) && !BattleBook.TryGet("x", out _));
            var losses = new PlainRound();
            while (b.Stage == FightStage.Main) b.Step(losses, 0.5);
            BattleBook.Set(b, View());
            Plan.Check("in the pursuit it is the same battle, and says who flees", BattleBook.TryGet("a", out BattleView p) && p.BattleId == "b7" && p.Stage == FightStage.Pursuit && p.Fleeing == b.Loser && p.Fleeing != FightSide.None);
            Fight(b, _ => 0.5);
            BattleBook.Set(b, View());
            Plan.Check("once over it is gone", !BattleBook.TryGet("a", out _));
        }
        finally { PlanSettings.Current = before; BattleBook.Clear(); }
    }
}
