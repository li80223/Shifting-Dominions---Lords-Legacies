using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static PairMan P(int id, int side, float x, float y) => new PairMan { Id = id, Side = side, X = x, Y = y, Decides = true, ReachM = 1.7f, Fit = 1, AttackedBy = -1, Fights = -1 };
    static PairMan InPlace(PairMan m, float leash) { m.HasPlace = true; m.PlaceX = m.X; m.PlaceY = m.Y; m.LeashM = leash; return m; }
    static PairMan HitBy(PairMan m, int by) { m.AttackedBy = by; return m; }
    static PairMan Left(PairMan m, int fights) { m.Decides = false; m.Fights = fights; return m; }

    static void PairingTests()
    {
        Console.WriteLine("Pairing");
        Dictionary<int, Paired> Ask(Pairing p, float now, params PairMan[] men) => p.Update(men, now).ToDictionary(a => a.Man);
        bool Is(Paired a, int foe, PairRole role) => a.Opponent == foe && a.Role == role;

        // Side 0: ids from 1. Side 1: ids from 11. They meet along y.
        var p = new Pairing();
        var r = Ask(p, 0, P(1, 0, 0, 0), P(2, 0, 2, 0), P(11, 1, 0, 3), P(12, 1, 2, 3));
        Check(Is(r[1], 11, PairRole.Main) && Is(r[11], 1, PairRole.Main) && Is(r[2], 12, PairRole.Main) && Is(r[12], 2, PairRole.Main), "two against two: everyone has his own man, and they have each other");
        Check(r.Values.All(a => a.Changed && a.Began == PairCause.Met), "and that is told as new");
        r = Ask(p, 1, P(1, 0, 1.4f, 1), P(2, 0, 0.6f, 1), P(11, 1, 0, 3), P(12, 1, 2, 3));
        Check(Is(r[1], 11, PairRole.Main) && Is(r[2], 12, PairRole.Main) && !r[1].Changed && r[1].For == 1, "another enemy who comes nearer is no reason to change");

        r = Ask(p, 2, P(1, 0, 0, 1), P(2, 0, 2, 1), P(12, 1, 2, 3));
        Check(r[1].Ended == PairCause.Down && Is(r[1], 12, PairRole.Helper) && r[1].Helps == 2 && r[1].Began == PairCause.HelpsFriend, "his man falls: he helps his friend against the other");
        r = Ask(p, 3, P(1, 0, 0, 1), P(12, 1, 2, 3));
        Check(Is(r[1], 12, PairRole.Main) && r[1].Began == PairCause.TakesOver, "the friend falls: he takes the enemy over");

        p = new Pairing();
        r = Ask(p, 0, P(1, 0, 0, 0), P(2, 0, 1, 0), P(3, 0, 2, 0), P(4, 0, 3, 0), P(11, 1, 1, 2));
        Check(r.Values.Count(a => a.Opponent == 11 && a.Role == PairRole.Main) == 1 && r.Values.Count(a => a.Role == PairRole.Helper) == 1, "four against one: one has him, one helps");
        Check(r.Values.Where(a => a.Role == PairRole.Free && a.Man < 10).All(a => a.Opponent == -1 && a.Watches == 11) && r.Values.Count(a => a.Role == PairRole.Free) == 2, "the rest are free and watch him");
        PairingTuning.HelpersMost = 2;
        r = Ask(new Pairing(), 0, P(1, 0, 0, 0), P(2, 0, 1, 0), P(3, 0, 2, 0), P(4, 0, 3, 0), P(11, 1, 1, 2));
        Check(r.Values.Count(a => a.Role == PairRole.Helper) == 2, "how many help is a setting");
        PairingTuning.HelpersMost = 1;
        PairingTuning.HelpsFriends = false;
        r = Ask(new Pairing(), 0, P(1, 0, 0, 0), P(2, 0, 1, 0), P(11, 1, 1, 2));
        Check(r.Values.All(a => a.Role != PairRole.Helper), "and so is whether anyone does");
        PairingTuning.HelpsFriends = true;

        // 1 and 2 are each busy with a man of their own; 13 is the second one on 2, so 3 can help either.
        p = new Pairing();
        var two = new[] { P(1, 0, -3, 0), P(2, 0, 3, 0), P(3, 0, 0, 0), P(11, 1, -3, 1.5f), P(12, 1, 3, 1.5f), Left(P(13, 1, 4.5f, 0), 2) };
        r = Ask(p, 0, two);
        Check(r[2].Role == PairRole.Main && r[3].Role == PairRole.Main && r[2].Opponent + r[3].Opponent == 25, "two enemies go for one friend: the free man takes one of them off him");
        var tired = P(1, 0, -3, 0); tired.Fit = 0.2f;
        r = Ask(new Pairing(), 0, tired, P(2, 0, 3, 0), P(3, 0, 0, 0), P(11, 1, -3, 1.5f), P(12, 1, 3, 1.5f));
        Check(r[3].Helps == 1, "between two friends he helps the one who is worse off");
        var spent = P(2, 0, 2, 0); spent.Fit = 0.1f;
        r = Ask(new Pairing(), 0, P(1, 0, 0, 0), spent, P(11, 1, 0, 1.5f));
        Check(r[2].Role == PairRole.Free, "who can hardly stand doesn't go to help");

        // Formation: places decide.
        r = Ask(new Pairing(), 0, InPlace(P(1, 0, 0, 0), 1), InPlace(P(2, 0, 1, 0), 1), InPlace(P(3, 0, 5, 0), 1), P(11, 1, 0, 1.5f));
        Check(Is(r[1], 11, PairRole.Main) && Is(r[2], 11, PairRole.Helper) && r[3].Role == PairRole.Free, "in a formation the neighbour helps, a man farther along keeps his place");
        r = Ask(new Pairing(), 0, P(1, 0, 0, 0), P(3, 0, 5, 0), P(11, 1, 0, 1.5f));
        Check(Is(r[3], 11, PairRole.Helper), "in a charge the same man goes to help");
        r = Ask(new Pairing(), 0, InPlace(P(1, 0, 0, 0), 1), InPlace(P(2, 0, 0, -0.9f), 1), P(11, 1, 0, 1.5f));
        Check(r[2].Role == PairRole.Free, "the second rank doesn't press past the man in front");
        r = Ask(new Pairing(), 0, InPlace(P(2, 0, 0, -0.9f), 1), P(11, 1, 0, 1.5f));
        Check(Is(r[2], 11, PairRole.Main), "when that man is gone he has the enemy before him");

        // Losing him.
        p = new Pairing();
        Ask(p, 0, InPlace(P(1, 0, 0, 0), 1), P(11, 1, 0, 2));
        r = Ask(p, 1, InPlace(P(1, 0, 0, 0), 1), P(11, 1, 0, 4));
        Check(r[1].Opponent == 11, "an enemy who steps back for a moment stays his");
        Ask(p, 1.5f, InPlace(P(1, 0, 0, 0), 1), P(11, 1, 0, 4));
        r = Ask(p, 2.1f, InPlace(P(1, 0, 0, 0), 1), P(11, 1, 0, 4));
        Check(r[1].Opponent == -1 && r[1].Ended == PairCause.PlaceForbids && r[1].Watches == 11, "but he isn't followed out of the formation");
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 2));
        r = Ask(p, 1, P(1, 0, 0, 0), P(11, 1, 0, 8));
        bool kept = r[1].Opponent == 11;
        r = Ask(p, 2.1f, P(1, 0, 0, 0), P(11, 1, 0, 8));
        Check(kept && r[1].Ended == PairCause.TooFar, "nor chased for ever in the open");
        PairMan runs = P(11, 1, 0, 2); runs.Flees = true;
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 2));
        r = Ask(p, 0.2f, P(1, 0, 0, 0), runs);
        Check(r[1].Ended == PairCause.Fled && r[1].Opponent == -1, "one who flees is let go at once");
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 2));
        p.LetGo(1);
        r = Ask(p, 0.2f, InPlace(P(1, 0, 0, -9), 1), P(11, 1, 0, 2));
        Check(r[1].Ended == PairCause.LetGo && r[1].Opponent == -1, "a new order can end it");

        // Attacked by someone else.
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 3));
        r = Ask(p, 4, HitBy(P(1, 0, 0, 0), 12), P(11, 1, 0, 3), P(12, 1, 1.5f, 0));
        Check(Is(r[1], 12, PairRole.Main) && r[1].Began == PairCause.Attacked, "attacked by another while his own man keeps off, he turns to him");
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 1.5f));
        r = Ask(p, 4, HitBy(P(1, 0, 0, 0), 12), P(11, 1, 0, 1.5f), P(12, 1, 1.5f, 0));
        Check(r[1].Opponent == 11, "not while his own man could hit him");
        p = new Pairing();
        int turned = 0;
        for (int i = 0; i < 100; i++)
        {
            r = Ask(p, i * 0.25f, HitBy(P(1, 0, 0, 0), i / 2 % 2 == 0 ? 11 : 12), P(11, 1, 0, 2.5f), P(12, 1, 2.5f, 0));
            if (r[1].Changed) turned++;
        }
        Check(turned <= 10, $"two who strike at him by turns don't spin him round ({turned} turns in 25 s)");

        // Never reached.
        p = new Pairing();
        Ask(p, 0, P(1, 0, 0, 0), P(11, 1, 0, 5));
        r = Ask(p, 5.1f, P(1, 0, 0, 0), P(11, 1, 0, 5), Left(P(12, 1, 2, 0), -1));
        Check(Is(r[1], 12, PairRole.Main) && r[1].Began == PairCause.Nearer, "an enemy he never gets to is given up for one beside him");

        // Those left to the game.
        r = Ask(new Pairing(), 0, Left(P(1, 0, 0, 0), 11), P(2, 0, 1, 0), P(3, 0, 2, 0), P(11, 1, 0, 1.5f));
        Check(!r.ContainsKey(1) && Is(r[2], 11, PairRole.Helper) && r[2].Helps == 1 && r[3].Role == PairRole.Free, "the player gets no answer, but his man counts as his, and one friend helps");
        r = Ask(new Pairing(), 0, Left(P(1, 0, 0, -20), 11), P(2, 0, 1, 0), P(11, 1, 0, 1.5f));
        Check(Is(r[2], 11, PairRole.Main), "someone who is only on his way to an enemy doesn't count yet");

        // The order of the list, and a whole melee.
        var rnd = new Random(5);
        bool same = true, limits = true, sane = true;
        for (int t = 0; t < 200; t++)
        {
            var men = Enumerable.Range(0, 30).Select(i => { PairMan m = P(i, i % 2, (float)rnd.NextDouble() * 12, (float)rnd.NextDouble() * 12); if (i % 5 == 0) m = InPlace(m, 1); if (i % 7 == 0) m = Left(m, rnd.Next(30)); return m; }).ToArray();
            var a = new Pairing().Update(men, 0);
            var b = new Pairing().Update(men.Reverse(), 0);
            same &= a.SequenceEqual(b);
            foreach (var on in a.Where(x => x.Opponent >= 0).GroupBy(x => x.Opponent)) limits &= on.Count(x => x.Role == PairRole.Main) <= 1 && on.Count(x => x.Role == PairRole.Helper) <= 1;
            sane &= a.All(x => (x.Opponent < 0) == (x.Role == PairRole.Free) && (x.Opponent < 0 || x.Opponent % 2 != x.Man % 2) && (x.Role == PairRole.Helper) == (x.Helps >= 0) && (x.Helps < 0 || x.Helps % 2 == x.Man % 2));
        }
        Check(same, "the order in which the men are listed doesn't matter");
        Check(limits, "never more than one main man and one helper on anyone, in 200 random melees");
        Check(sane, "nobody fights a friend, and every helper has a friend to help");

        foreach (var (a, b) in new[] { (5, 5), (10, 5), (6, 1), (20, 20) })
        {
            var mine = Melee(a, b, true); var nearest = Melee(a, b, false);
            Console.WriteLine($"      {a} against {b}: changes per man and minute, enemy still up: {mine.Changes:0.0} paired, {nearest.Changes:0.0} nearest; most on one: {mine.Most} and {nearest.Most}; idle {mine.Idle:P0}; ends after {mine.Ends:0} s and {nearest.Ends:0} s");
            Check(mine.Ends < 600, $"{a} against {b} comes to an end");
            Check(mine.Most <= 2, $"{a} against {b}: never more than two at one man");
            if (Math.Min(a, b) > 1) Check(mine.Changes < nearest.Changes / 2, $"{a} against {b}: far fewer changes than by taking the nearest");
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var big = Enumerable.Range(0, 400).Select(i => { PairMan m = P(i, i % 2, i % 40, (i % 2) * 2 + i / 80); return i < 60 ? m : Left(m, (i + 1) % 400); }).ToArray();
        var fast = new Pairing();
        for (int i = 0; i < 50; i++) { foreach (var x in big.Take(60)) fast.LetGo(x.Id); fast.Update(big, i * 0.25f); }
        Console.WriteLine($"      60 men deciding among 400, all seeking anew: {clock.Elapsed.TotalMilliseconds / 50:0.0} ms an update");
    }

    /// <summary>Two crowds in the open. Walking, blows and wounds are made up: it shows who changes whom, never balance.</summary>
    static (float Changes, int Most, float Idle, float Ends) Melee(int a, int b, bool paired)
    {
        var rnd = new Random(3);
        var men = Enumerable.Range(0, a + b).Select(i => P(i, i < a ? 0 : 1, (i < a ? i : i - a) * 1.5f, i < a ? 0 : 8)).ToList();
        var health = men.ToDictionary(m => m.Id, _ => 1f);
        var target = men.ToDictionary(m => m.Id, _ => -1);
        var role = men.ToDictionary(m => m.Id, _ => PairRole.Free);
        var hit = men.ToDictionary(m => m.Id, _ => (By: -1, At: -9f));
        var pairing = new Pairing();
        int changes = 0, most = 0; float manSeconds = 0, idle = 0, t = 0;
        for (; t < 600 && men.Any(m => m.Side == 0) && men.Any(m => m.Side == 1); t += 0.1f)
        {
            for (int i = 0; i < men.Count; i++) { PairMan m = men[i]; m.AttackedBy = t - hit[m.Id].At < 1 ? hit[m.Id].By : -1; m.Fit = health[m.Id]; men[i] = m; }
            if ((int)(t * 10 + 0.5f) % 3 == 0)
            {
                var up = men.ToDictionary(m => m.Id);
                var next = paired ? pairing.Update(men, t).ToDictionary(x => x.Man, x => (x.Opponent, x.Role))
                    : men.ToDictionary(m => m.Id, m => (men.Where(f => f.Side != m.Side).OrderBy(f => Far(m, f)).First().Id, PairRole.Main));
                foreach (var n in next) { int old = target[n.Key]; if (old >= 0 && n.Value.Item1 >= 0 && old != n.Value.Item1 && up.ContainsKey(old)) changes++; target[n.Key] = n.Value.Item1; role[n.Key] = n.Value.Item2; }
                most = Math.Max(most, men.Where(m => target[m.Id] >= 0).GroupBy(m => target[m.Id]).Select(g => g.Count()).DefaultIfEmpty().Max());
            }
            manSeconds += men.Count * 0.1f; idle += men.Count(m => target[m.Id] < 0) * 0.1f;
            for (int i = 0; i < men.Count; i++)
            {
                PairMan m = men[i];
                int f = men.FindIndex(x => x.Id == target[m.Id]);
                float x = 0, y = 0;
                // Without anyone near he walks on to the nearest enemy, as in a charge, and stops behind the fight.
                if (f < 0) { PairMan near = men.Where(e => e.Side != m.Side).OrderBy(e => Far(m, e)).FirstOrDefault(); if (near.Fit > 0 && Far(m, near) > 4) { x = near.X - m.X; y = near.Y - m.Y; } }
                else if (Far(m, men[f]) > 1.6f) { x = men[f].X - m.X; y = men[f].Y - m.Y; }
                else if (rnd.NextDouble() < 0.05) { int id = men[f].Id; hit[id] = (m.Id, t); if (rnd.NextDouble() < 0.3) health[id] -= 0.34f; }
                float l = MathF.Sqrt(x * x + y * y); if (l > 0) { x *= 0.2f / l; y *= 0.2f / l; }
                foreach (PairMan o in men) { float d = Far(m, o); if (o.Id != m.Id && d < 0.9f && d > 0.01f) { x += (m.X - o.X) / d * 0.1f; y += (m.Y - o.Y) / d * 0.1f; } }
                m.X += x + ((float)rnd.NextDouble() - 0.5f) * 0.1f; m.Y += y + ((float)rnd.NextDouble() - 0.5f) * 0.1f; men[i] = m;
            }
            men.RemoveAll(m => health[m.Id] <= 0);
        }
        return (changes / manSeconds * 60, most, idle / manSeconds, t);
    }

    static float Far(PairMan a, PairMan b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
