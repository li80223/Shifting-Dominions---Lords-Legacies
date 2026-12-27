using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    /// <summary>The same fights with opponents from pairing and with the nearest enemy.</summary>
    static void PairedFights()
    {
        foreach (int many in new[] { 1, 3, 6, 12 }) foreach (bool pairs in new[] { false, true })
        {
            float third = 0, breaks = 0, quiet = 0, swings = 0, man = 0, near = 0, blows = 0; int free = 0, help = 0, main = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = true, Guards = true, Heeds = true, Pairs = pairs }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = 0.4f;
                for (int i = 0; i < many; i++) sim.Add(1, (i % 6 - Math.Min(many, 6) / 2f + 0.5f) * 1.2f, -8 - 1.2f * (i / 6));
                sim.Run(60, true); third = Math.Max(third, sim.OverTwo / sim.Time); breaks += sim.Breaks / 8f; quiet = Math.Max(quiet, sim.LongestQuiet); swings += sim.Swings; man += sim.ManSeconds; near += sim.NearSum / sim.Time / 8; blows += sim.BlowsAtLone / 8f; free += sim.FreeLooks; help += sim.HelpLooks; main += sim.MainLooks;
            }
            Console.WriteLine($"      {many,2} against one, {(pairs ? "paired " : "nearest")}: {swings * 60 / man:0.0} attacks a man and minute, {blows:0} blows at him; {breaks:0} pauses of 2 s, longest {quiet:0.0} s; a third man in reach {third:P1} of the time; main {main}, helping {help}, free {free}");
            if (pairs) Check(third < 0.02f && breaks >= (many == 1 ? 6 : 10) && quiet < 14 && blows > 8, $"{many} against one, paired: pauses, no third man, and they do fight");
        }
        foreach ((int a, int b) in new[] { (5, 5), (12, 12), (20, 20), (8, 5) })
        {
            float[] time = new float[2];
            foreach (bool pairs in new[] { false, true })
            {
                float swings = 0, man = 0; int changes = 0, over = 0, free = 0, help = 0, looks = 0;
                for (int seed = 0; seed < 8; seed++)
                {
                    var sim = new CrowdSim(seed) { Step = 1, SideMen = Math.Max(a, b), Tires = true, Guards = true, Heeds = true, Pairs = pairs };
                    for (int i = 0; i < a + b; i++) { bool first = i < a; int n = first ? i : i - a; sim.Add(first ? 1 : -1, (n % 10 - Math.Min(first ? a : b, 10) / 2f) * 1.5f, (first ? -1 : 1) * (5 + 1.5f * (n / 10))); }
                    sim.Run(500, true); time[pairs ? 1 : 0] += sim.Time / 8; if (sim.Time < 499) over++; swings += sim.Swings; man += sim.ManSeconds; changes += sim.Changes; free += sim.FreeLooks; help += sim.HelpLooks; looks += sim.FreeLooks + sim.HelpLooks + sim.MainLooks;
                }
                Console.WriteLine($"      {a} against {b}, {(pairs ? "paired " : "nearest")}: {time[pairs ? 1 : 0]:0} s, {over} of 8 end; {swings * 60 / man:0.0} attacks a man and minute; another opponent {changes * 60 / man:0.0} times a man and minute; helping {help / (float)looks:P0}, free {free / (float)looks:P0}");
                if (pairs) Check(over == 8 && time[1] < 2 * time[0], $"{a} against {b}, paired: it ends, and not much later");
            }
        }
    }

    static void OpponentTests()
    {
        const float sword = 1.01f;
        Console.WriteLine("48. A burst belongs to one opponent, and a blow needs a reason");
        Surroundings At(int foe, float gap, Func<Surroundings, Surroundings> change = null) => Near(sword, sword, gap, s => { s.Foe = foe; return change == null ? s : change(s); });
        Surroundings Open(Surroundings s) { s.Him.OpenSeconds = 1; return s; }
        Surroundings Breath(Surroundings s, float b) { s.Man.Winded = 1 - b; return s; }
        Engagement InBurst(int struck) { var e = new Engagement(); e.Next(At(1, 1.5f, Open), 0.25f); for (int i = 0; i < struck; i++) e.Next(At(1, 1.4f, s => { s.Struck = true; return s; }), 0.25f); return e; }

        // Another opponent in the middle of a burst.
        Engagement e = InBurst(1); bool was = e.Bursting && e.Guarding == Guarding.Attack; e.Next(At(2, 1.4f, s => Breath(s, 0.9f)), 0.25f);
        Check(was && !e.Bursting && e.Finished == 1 && e.Guarding == Guarding.DefendFirst, "another opponent in the middle of a burst: it ends, and he guards");
        e.Next(At(2, 1.5f, s => Breath(Open(s), 0.9f)), 0.25f);
        Check(e.Bursting && e.Guarding == Guarding.Attack, "a new one starts when the new man opens himself and he has the breath");
        e = InBurst(1); e.Next(At(2, 1.4f, s => Breath(s, 0.5f)), 0.25f); bool rests = e.Why == Cause.CatchingBreath; int soon = 0; for (int i = 0; i < 12; i++) { e.Next(At(2, 2.2f, s => Breath(s, 0.6f)), 0.25f); if (e.Guarding == Guarding.Attack) soon++; }
        Check(rests && soon == 0, "without the breath for it he rests first, whoever stands before him now");
        e = InBurst(1); e.Next(At(1, 1.4f), 0.25f); Check(e.Bursting, "the same opponent: the burst goes on");

        // His opponent dies: for a moment there is none, then the next.
        e = InBurst(1); e.Next(At(2, 1.9f, s => { s.Role = OpponentRole.Free; return Open(s); }), 0.25f);
        Check(!e.Bursting && !e.Going && e.Why == Cause.NoOpponent && e.Guarding == Guarding.DefendFirst, "his opponent dies: no blow at whoever happens to be near, even at an opening");
        int waits = 0; while (waits < 60 && e.Guarding == Guarding.DefendFirst) { e.Next(At(2, 1.5f, s => { s.Role = OpponentRole.Free; return s; }), 0.25f); waits++; }
        Check(waits * 0.25f is >= 2 and <= 4 && e.Guarding == Guarding.Threaten, $"left without one for {waits * 0.25f:0.0} s he may use an opening, or he would never answer");
        e = InBurst(1); e.Next(At(2, 2.6f, s => { s.Role = OpponentRole.Free; return s; }), 0.25f); e.Next(At(2, 1.5f, s => { s.Role = OpponentRole.Helper; return Open(s); }), 0.25f); Check(e.Bursting, "given a new one, also to help a friend, he fights again");

        // Two men close together, and the game can't make up its mind.
        foreach (float every in new[] { 0.25f, 0.5f, 1f, 2f })
        {
            e = new Engagement(); int began = 0, blows = 0; bool burst = false; float breath = 1;
            for (int i = 0; i < 240; i++)
            {
                int foe = (int)(i * 0.25f / every) % 2; bool strikes = e.Guarding == Guarding.Attack && i % 5 == 0; if (strikes) { blows++; breath = Math.Max(0, breath - 0.2f); } else breath = Math.Min(1, breath + 0.03f);
                e.Next(At(foe, e.Bursting ? 1.4f : 2.1f, s => { s.Struck = strikes; return Breath(s, breath); }), 0.25f); if (e.Bursting && !burst) began++; burst = e.Bursting;
            }
            Console.WriteLine($"      two enemies, another target every {every:0.00} s: {began} times a minute he goes in, {blows} blows");
            Check(began >= 3 && blows <= 20, "he neither freezes nor swings from one to the other");
        }

        // Reach, and the attacker from the side.
        e = new Engagement(); e.Next(At(1, 2.6f, Open), 0.25f); bool far = e.Bursting && e.Guarding == Guarding.DefendFirst; e.Next(At(1, 1.8f, s => { s.ClosesOnHim = 1.5f; return Open(s); }), 0.25f);
        Check(far && e.Guarding == Guarding.Attack, "on his way in he keeps his guard; he may strike when his next steps bring him within reach");
        e.Next(At(1, 1.7f), 0.25f); Check(e.Guarding == Guarding.Attack, "a step more between them doesn't take it back at once");
        e = InBurst(1); e.Next(At(1, 1.4f, s => { s.SideBlow = s.Threatened = true; return s; }), 0.25f); bool side = e.Guarding == Guarding.DefendFirst;
        e = new Engagement(); e.Next(At(1, 1.5f, s => { s.SideBlow = true; return Open(s); }), 0.25f); bool alsoOpen = e.Guarding == Guarding.DefendFirst; e.Next(At(1, 1.5f, Open), 0.25f);
        Check(side && alsoOpen && e.Guarding == Guarding.Attack, "someone strikes at him from the side: the guard first, and his turn goes on after it");
        Check(Enum.GetValues<Cause>().All(w => w == Cause.NoEnemyNear || w == Cause.OrderToCharge || (Burst.Guards(w, true, false) == Guarding.DefendFirst && Burst.Guards(w, true, true, false) == Guarding.DefendFirst && Burst.Guards(w, true, true, true, 0, true) == Guarding.DefendFirst)), "no hint to attack out of reach, without an opponent, or under a blow from the side");

        // A helper, and a man who only watches.
        Surroundings Helps(float gap, bool ready) => At(1, gap, s => { s.Role = OpponentRole.Helper; s.MainReady = ready; return Open(s); });
        e = new Engagement(); e.Next(Helps(1.6f, true), 0.25f); bool yields = e.Why == Cause.Threatens && !e.Bursting && e.Guarding != Guarding.Attack; e.Next(Helps(1.6f, false), 0.25f);
        Check(yields && e.Bursting, "a helper threatens while the main man stands ready, and strikes when he rests");
        e = new Engagement(); int held = 0; while (held < 60 && !e.Bursting) { e.Next(Helps(1.8f, true), 0.25f); held++; }
        Check(held * 0.25f is > 3 and < 6, $"a main man who never goes keeps his helper off for {held * 0.25f:0.0} s, no longer");
        e = InBurst(1); e.Next(At(1, 1.4f, s => { s.Role = OpponentRole.Helper; return s; }), 0.25f); Check(e.Bursting, "another role against the same enemy doesn't end the burst");
        e = new Engagement(); bool never = true; for (int i = 0; i < 80; i++) { e.Next(At(1, 1.7f, s => { s.Role = OpponentRole.Free; s.Watches = true; return Open(s); }), 0.25f); never &= !e.Going && e.Guarding == Guarding.DefendFirst; }
        Check(never, "a man without an opponent who watches one guards, however long, and takes no turn");
        e = new Engagement(); Footing near = e.Next(At(1, 1.5f, s => { s.Role = OpponentRole.Free; s.Watches = true; return s; }), 0.25f); Footing off = new Engagement().Next(At(1, 4.5f, s => { s.Role = OpponentRole.Free; s.Watches = true; return s; }), 0.25f);
        Check(near == Footing.Back && off == Footing.Free, "he keeps the ring: back when too near, up when far");

        // Targets are ours only as long as we decide.
        var t = new Targeting(); Dictionary<int, int> Want(params (int Man, int Target)[] w) => w.ToDictionary(x => x.Man, x => x.Target);
        Check(t.Next(Want((1, 9), (2, 8), (3, -1))).SequenceEqual(new[] { (1, 9), (2, 8) }) && t.Next(Want((1, 9), (2, 8), (3, -1))).Count == 0, "a target is set once, and nobody near means none");
        Check(t.Next(Want((1, 7), (3, -1))).SequenceEqual(new[] { (2, Targeting.GiveBack), (1, 7) }), "who is no longer ours (flees, rides, shoots, too far) is given back at once");
        Check(t.Next(Want((1, -1))).SequenceEqual(new[] { (1, Targeting.GiveBack) }) && t.Count == 0, "nobody near him any more: given back");
        t.Next(Want((1, 9), (2, 8), (4, 7))); t.Forget(4); Check(t.All().SequenceEqual(new[] { (1, Targeting.GiveBack), (2, Targeting.GiveBack) }) && t.All().Count == 0 && t.Count == 0, "switched off or over: everyone is given back, once, except who is gone");
        var dice = new Random(5); var sure = new Targeting(); var ours = new HashSet<int>(); bool all = true;
        for (int i = 0; i < 2000; i++)
        {
            var want = Enumerable.Range(0, 20).Where(_ => dice.Next(3) > 0).ToDictionary(m => m, _ => dice.Next(-1, 9));
            foreach ((int man, int target) in sure.Next(want)) all &= target >= 0 ? ours.Add(man) || ours.Contains(man) : ours.Remove(man);
            all &= ours.SetEquals(want.Where(w => w.Value >= 0).Select(w => w.Key));
        }
        Check(all, "2000 random changes: exactly those with a target from us are held");
        PairedFights();

        // Turns.
        var turns = new Turns(); Surroundings seen = default; turns.Tell(1, 0, true, true); turns.Leave(1, 0.1f); turns.Look(2, 0.2f, ref seen);
        Check(seen.Others == 0 && !seen.OtherBursts && seen.HisBreak, "who turns to someone else gives his turn back at once");
        Check(Opposing.Guess(true, true, true, false, 0, true) == OpponentChange.HeFell && Opposing.Guess(true, true, false, false, 6, true) == OpponentChange.OutOfReach && Opposing.Guess(true, true, false, false, 2, true) == OpponentChange.Attacked && Opposing.Guess(true, true, false, false, 2, false) == OpponentChange.Unknown && Opposing.Guess(false, true, false, false, 0, true) == OpponentChange.HadNone, "the log's guess why he turned to someone else");
    }
}
