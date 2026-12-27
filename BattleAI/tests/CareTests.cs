using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    static void CareTests()
    {
        // First with a charge that makes men reckless, which is an option now; the decided way has a section of its own (47).
        Choices.CareInCharge = InCharge.Never;
        const float dagger = 0.54f, sword = 1.01f, spear = 1.79f;
        Surroundings S(float own, float his, float gap, Func<Surroundings, Surroundings> change = null)
        {
            var s = new Surroundings { Man = new Facing { OwnLength = own, HisLength = his, Gap = gap, Skill = 0.4f, HisSkill = 0.4f, Fitness = 1 }, HeFights = true, FriendAheadM = 99, FriendBehindM = 99 };
            return change == null ? s : change(s);
        }
        Surroundings Charge(Surroundings s) { s.Man.Charging = true; return s; }
        Surroundings InLine(Surroundings s, float off = 0) { s.HasPlace = s.Tight = true; s.Man.Friends = 2; s.OffPlaceM = off; return s; }
        (Footing, Cause) Once(Surroundings s) { var e = new Engagement(); return (e.Next(s, 0.25f), e.Why); }

        Console.WriteLine("35. The game stays in charge");
        Check(Once(S(sword, sword, 6)).Item1 == Footing.Free && Once(S(sword, sword, 1, s => { s.HeFights = false; return s; })).Item1 == Footing.Free, "no enemy near, or none to fear: the game moves him");
        Check(Once(InLine(S(sword, sword, 1.7f), 1.5f)) == (Footing.Free, Cause.BlockMovesOn), "when his block moves on, he goes with it");
        bool stays = true;
        foreach (float own in new[] { dagger, sword, spear }) foreach (float his in new[] { dagger, sword, spear }) for (int g = 3; g < 45; g++) { var e = new Engagement(); for (int i = 0; i < 80; i++) { Footing f = e.Next(InLine(S(own, his, g / 10f, s => { s.Him.TurnedAway = i % 20 > 10; return s; })), 0.25f); stays &= f == Footing.Free || f == Footing.Stand; } }
        Surroundings Lone(float gap) => InLine(S(sword, sword, gap, s => s)) is var l && (l.Man.Friends = 0) == 0 ? l : l;
        var behind = Lone(1.5f); behind.FriendBehindM = 1.5f;
        Check(Once(Lone(1.5f)) == (Footing.Back, Cause.TooClose) && Once(behind).Item1 == Footing.Stand, "a man alone is no line, whatever his formation is called: he steps back; with a man behind him he doesn't");
        Check(stays, "in a close line he is never sent forward or back, only kept from pressing");
        bool free = true;
        foreach (float own in new[] { dagger, sword, spear }) foreach (float his in new[] { dagger, sword, spear }) for (int g = 3; g < 45; g++) free &= Once(Charge(S(own, his, g / 10f, s => { s.Man.Fitness = 0.6f; s.Man.OtherFoes = 3; return s; }))) == (Footing.Free, Cause.OrderToCharge);
        Check(free, "a charge overrides his caution, also hurt and outnumbered: nobody supplies morale, exhaustion or shock, so the charge is the game's own");

        Console.WriteLine("36. Not into each other");
        Check(Once(S(sword, sword, 3, s => { s.FriendAheadM = 0.9f; return s; })) == (Footing.Stand, Cause.FriendAhead) && Once(Charge(S(sword, sword, 3, s => { s.FriendAheadM = 0.9f; return s; }))).Item1 == Footing.Stand, "he doesn't press into a friend's back, not even in a charge");
        Choices.SpacingInCharge = false;
        Check(Once(Charge(S(sword, sword, 3, s => { s.FriendAheadM = 0.9f; s.FriendsOnHim = 3; return s; }))) == (Footing.Free, Cause.OrderToCharge) && Once(S(sword, sword, 3, s => { s.FriendAheadM = 0.9f; return s; })).Item1 == Footing.Stand, "option: without spacing in a charge, only there he presses as the game does");
        Choices.SpacingInCharge = true;
        Check(Once(S(sword, sword, 3, s => { s.FriendAheadM = 1.1f; s.FriendAheadGoes = true; return s; })).Item2 != Cause.FriendAhead, "he follows a friend who goes forward himself");
        Check(Once(S(sword, sword, 3, s => { s.FriendAheadM = 0.7f; s.FriendAheadGoes = true; return s; })).Item2 == Cause.FriendAhead, "but not onto his heels");
        var creeps = new Engagement(); creeps.Next(S(sword, sword, 3, s => { s.FriendAheadM = 1.1f; return s; }), 0.25f);
        Check(creeps.Next(S(sword, sword, 3, s => { s.FriendAheadM = 1.3f; return s; }), 0.25f) == Footing.Stand && creeps.Next(S(sword, sword, 3, s => { s.FriendAheadM = 1.8f; return s; }), 0.25f) == Footing.Free, "nor does he creep up on him step by step");
        Check(Once(S(sword, sword, 3, s => { s.FriendAheadM = 1.8f; s.ClosesOnFriend = 4; return s; })).Item1 == Footing.Stand && Once(S(sword, sword, 2.9f, s => { s.ClosesOnHim = 5; return s; })).Item1 == Footing.Stand && Once(S(sword, sword, 2.9f)).Item1 == Footing.Free, "a running man stops in time");
        Check(Once(S(sword, sword, 2.6f, s => { s.FriendsOnHim = 3; return s; })) == (Footing.Stand, Cause.EnoughOnHim) && Once(S(sword, sword, 2.6f, s => { s.FriendsOnHim = 2; return s; })).Item2 != Cause.EnoughOnHim, "three on one enemy are enough");
        Check(Once(S(sword, sword, 1.2f, s => { s.FriendsOnHim = 3; return s; })).Item2 != Cause.EnoughOnHim, "but whoever is in the fight already stays in it");

        Console.WriteLine("37. Distance and openings");
        Check(Once(S(sword, spear, 2.8f)) == (Footing.Stand, Cause.Waiting) && Once(S(sword, spear, 2.3f)) == (Footing.Back, Cause.TooClose), "he waits outside a ready spear, and steps out of its reach");
        Check(Once(S(sword, spear, 2.3f, s => { s.FriendBehindM = 0.9f; return s; })).Item1 == Footing.Stand, "not into the man behind him");
        Check(Once(S(sword, spear, 2.8f, s => { s.Him.OpenSeconds = 0.5f; return s; })) == (Footing.In, Cause.SteppingIn) && Once(S(sword, sword, 2, s => { s.Him.Busy = true; return s; })).Item1 == Footing.In, "he steps in after a miss, or when a friend keeps the enemy busy");
        var going = new Engagement(); going.Next(S(sword, spear, 2.8f, s => { s.Him.OpenSeconds = 0.5f; return s; }), 0.25f);
        Check(going.Next(S(sword, spear, 2), 0.25f) == Footing.In && going.Next(S(sword, spear, 1.1f), 0.25f) == Footing.Free, "once he goes he goes all the way, and there the game lets him fight");
        going.Next(S(sword, spear, 2.8f, s => { s.Him.OpenSeconds = 0.5f; return s; }), 0.25f);
        Check(going.Next(S(sword, spear, 2.4f, s => { s.Hurt = true; return s; }), 0.25f) != Footing.In, "a hit makes him think again");
        int Backs(Surroundings s) { var e = new Engagement(); return Enumerable.Range(0, 60).Count(_ => e.Next(s, 0.25f) == Footing.Back); }
        int room = Backs(S(spear, dagger, 1)), fights = 0; var pressed = new Engagement(); for (int i = 0; i < 80; i++) { pressed.Next(InLine(S(spear, dagger, 1)), 0.25f); if (pressed.Guarding == Guarding.Attack) fights++; }
        Check(room is > 0 and <= 30 && fights is > 5 and < 60, $"a spearman with a dagger inside makes room in between ({room / 60f:P0} of the time), and gets his turns even where he can't ({fights / 80f:P0})");

        Console.WriteLine("38. Nobody stares");
        float Until(Surroundings s) { var e = new Engagement(); for (int i = 0; i < 400; i++) if (e.Next(s, 0.25f) == Footing.In || e.Why == Cause.FightingClose) return i * 0.25f; return 999; }
        Surroundings Wants(Surroundings s) { s.Man.Attacker = true; return s; }
        float calm = Until(S(sword, spear, 2.8f)), wants = Until(Wants(S(sword, spear, 2.8f)));
        Console.WriteLine($"      a swordsman before a ready spear goes in after {calm} s; on the side that attacks {wants} s");
        Check(calm <= Tuning.PatienceSeconds + 1 && wants < calm, "everyone goes in at last, sooner when he attacks");
        bool all = true;
        foreach (float own in new[] { dagger, sword, spear }) foreach (float his in new[] { dagger, sword, spear }) foreach (int l in new[] { -1, 0, 1 })
            all &= Until(S(own, his, Distance.StandsAt(S(own, his, 0).Man), s => { s.Luck = l; s.Man.Fitness = 0.3f; s.Man.OtherFoes = 3; return s; })) <= Tuning.PatienceSeconds + 1;
        Check(all, "whatever the weapons and the luck, hurt and outnumbered too");

        Console.WriteLine("38b. Low morale, exhaustion and shock");
        Facing Man(float morale, float spent, float shock) { Facing f = S(sword, spear, 2.8f).Man; f.LowMorale = morale; f.Exhaustion = spent; f.Shock = shock; return f; }
        Check(new[] { Man(1, 0, 0), Man(0, 1, 0), Man(0, 0, 1) }.All(f => Distance.Caution(f) > Distance.Caution(Man(0, 0, 0))) && Distance.Caution(Man(9, 9, 9)) <= 1 && Distance.Caution(Man(-9, 0, 0)) == Distance.Caution(Man(0, 0, 0)), "each adds to his caution, within bounds");

        Console.WriteLine("39. Steps and cost");
        (float X, float Y) Step1(Footing f, float x, float y, float tx = 0, float ty = 1) { Steering.Apply(f, ref x, ref y, tx, ty); return (MathF.Round(x, 3), MathF.Round(y, 3)); }
        Check(Step1(Footing.Stand, 0.5f, 0.8f) == (0.5f, 0) && Step1(Footing.Stand, 0, -0.5f) == (0, -0.5f) && Step1(Footing.Free, 0.3f, 1) == (0.3f, 1), "standing takes away the step forward and nothing else");
        Check(Step1(Footing.Back, 0, 1).Y < 0 && Step1(Footing.In, 0, 0).Y > 0 && Step1(Footing.Stand, 1, 0, 1, 0) == (0, 0), "back and in follow the enemy, also when he stands to the side");
        Steering.ToOwnFrame(1, 0, 0, 1, out float r, out float fw); Steering.ToOwnFrame(1, 0, 1, 0, out float r2, out float fw2);
        Check(r == 1 && fw == 0 && r2 == 0 && fw2 == 1, "looking north, east is to the right; looking east, it is ahead");
        List<int> picked = Attention.Pick(Enumerable.Range(0, 200).Select(i => (i, (float)i, i == 62)), 60);
        Check(picked.Count == 60 && picked.Contains(0) && picked.Contains(62) && !picked.Contains(59), "at most sixty think, the nearest to the player first, and nobody loses his turn over a metre");

        Console.WriteLine("40. A crowd meets a crowd (a line on paper)");
        // Men on a line walk at each other as the game would send them; one in front of the other. Only the feet are simulated.
        int Presses(bool care)
        {
            var men = Enumerable.Range(0, 12).Select(i => (Side: i < 6 ? 1 : -1, Y: i < 6 ? -4f - 1.2f * i : 4f + 1.2f * (i - 6), E: new Engagement(), V: 0f)).ToArray(); int crushed = 0;
            for (int t = 0; t < 160; t++)
                for (int i = 0; i < men.Length; i++)
                {
                    var m = men[i]; float foe = men.Where(o => o.Side != m.Side).Min(o => Math.Abs(o.Y - m.Y));
                    var before = men.Where(o => o.Side == m.Side && (o.Y - m.Y) * m.Side > 0).OrderBy(o => (o.Y - m.Y) * m.Side).ToList();
                    float ahead = before.Count > 0 ? (before[0].Y - m.Y) * m.Side : 99, his = before.Count > 0 ? before[0].V : 0;
                    float behind = men.Where(o => o.Side == m.Side && (m.Y - o.Y) * m.Side > 0).Select(o => (m.Y - o.Y) * m.Side).DefaultIfEmpty(99).Min();
                    Footing f = care ? m.E.Next(Charge(S(sword, sword, foe, s => { s.FriendAheadM = ahead; s.FriendBehindM = behind; s.ClosesOnFriend = m.V - his; s.ClosesOnHim = m.V; s.FriendAheadGoes = his > 1; return s; })), 0.25f) : Footing.Free;
                    float x = 0, y = foe > 0.75f && ahead > 0.4f ? 1 : 0; Steering.Apply(f, ref x, ref y, 0, 1);
                    if (ahead - y * 0.6f < 0.35f && y > 0) y = 0;
                    men[i].Y += y * 0.6f * m.Side; men[i].V = y * 2.4f; if (ahead < 0.8f && foe <= Tuning.CareFromM) crushed++;
                }
            return crushed;
        }
        Console.WriteLine($"      moments with a man near the enemy closer than 0.8 m to the back ahead: the game's way {Presses(false)}, with care {Presses(true)}");
        Check(Presses(true) * 2 < Presses(false), "with care they stand on each other's heels far less");
        Console.WriteLine("41. One man against many, and a small even fight (on paper)");
        float third = 0;
        // Per minute, averaged over eight fights.
        (float Near, int Most, float Entries, float Blows, float Quiet, float Fell) Alone(int many, float skill, bool care, bool charge = false, bool walks = false)
        {
            float near = 0, entries = 0, blows = 0, quiet = 0, fell = 0; int most = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Care = care, Charge = charge, LoneWalks = walks };
                CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = skill;
                for (int i = 0; i < many; i++) sim.Add(1, (i % 6 - Math.Min(many, 6) / 2f + 0.5f) * 1.2f, -8 - 1.2f * (i / 6));
                sim.Run(60, true);
                float per = 60 / sim.Time / 8; if (care && !charge && !walks) third = Math.Max(third, sim.OverTwo / sim.Time); near += sim.NearSum / sim.Time / 8; entries += sim.Entries * per; blows += sim.BlowsAtLone * per; quiet = Math.Max(quiet, sim.LongestQuiet); most = Math.Max(most, sim.NearMost); fell += sim.Men.Count(m => m.Health <= 0) / 8f;
            }
            return (near, most, entries, blows, quiet, fell);
        }
        void Show(string who, (float Near, int Most, float Entries, float Blows, float Quiet, float Fell) r) => Console.WriteLine($"      {who,-52} within reach {r.Near:0.0} on average, {r.Most} at most; steps in {r.Entries:0} a minute, blows at him {r.Blows:0} a minute, longest pause {r.Quiet:0.0} s, {r.Fell:0.0} fell");
        var alone = new Dictionary<(int, float, string), (float Near, int Most, float Entries, float Blows, float Quiet, float Fell)>();
        foreach (int many in new[] { 3, 6, 12 }) foreach (float skill in new[] { 0.4f, 0.9f })
        {
            string who = $"1 {(skill > 0.5f ? "skilled" : "average")} against {many}";
            void Take(string how, (float, int, float, float, float, float) r) { alone[(many, skill, how)] = r; Show(who + ", " + how, r); }
            Take("the game's way", Alone(many, skill, false)); Take("ordered to charge", Alone(many, skill, true, true)); Take("with care", Alone(many, skill, true)); Take("he walks at them", Alone(many, skill, true, false, true));
        }
        bool Every1(Func<(int Many, float Skill), bool> ok) => alone.Keys.Select(k => (k.Item1, k.Item2)).Distinct().All(ok);
        Check(Every1(k => alone[(k.Many, k.Skill, "with care")].Near < 1 && alone[(k.Many, k.Skill, "with care")].Most <= 3) && third < 0.02f, $"two at most within reach of a man who stands, less than one on average; a third only while another gets out, {third:P1} of the time at worst");
        Check(Every1(k => alone[(k.Many, k.Skill, "with care")].Blows < alone[(k.Many, k.Skill, "the game's way")].Blows * 0.5f), "less than half of the blows he gets the game's way");
        Check(Every1(k => alone[(k.Many, k.Skill, "with care")].Entries > 10 && alone[(k.Many, k.Skill, "with care")].Quiet < Tuning.PatienceSeconds), "but they keep coming, and never all wait for each other");
        Check(Every1(k => alone[(k.Many, k.Skill, "he walks at them")].Near < alone[(k.Many, k.Skill, "the game's way")].Near && alone[(k.Many, k.Skill, "he walks at them")].Most <= 4), "when he walks at them they give ground instead of closing around him");

        (float Lasts, float Ground, int Over) Even(int each, bool care, int sideMen, bool charge = false)
        {
            float lasts = 0, ground = 0; int over = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Care = care, SideMen = sideMen, Charge = charge };
                for (int i = 0; i < each * 2; i++) sim.Add(i < each ? 1 : -1, (i % each - each / 2f) * 1.5f, i < each ? -5 : 5);
                sim.Run(300, true);
                lasts += sim.Time / 8; ground += (sim.GroundA + sim.GroundB) / 16f; if (sim.Time < 299) over++;
            }
            return (lasts, ground, over);
        }
        var vanilla = Even(5, false, 5); var small = Even(5, true, 5); var large = Even(5, true, 400); var rush = Even(5, true, 5, true);
        Console.WriteLine($"      5 against 5: the game's way {vanilla.Lasts:0} s; with care {small.Lasts:0} s, each side gives ground {small.Ground:0} times; ordered to charge {rush.Lasts:0} s, {rush.Ground:0} times; the same ten men as part of an army {large.Lasts:0} s, {large.Ground:0} times");
        Check(small.Over == 8 && large.Over == 8 && rush.Over == 8, "every small fight comes to an end");
        Check(small.Lasts > vanilla.Lasts * 1.5f && small.Ground > 5, "it lasts longer, back and forth");
        Check(large.Ground < small.Ground / 2, "in a big battle a man hardly steps back by himself");

        Console.WriteLine("42. Turns, ring and wounds");
        Surroundings Many(Surroundings s, int others = 5, int going = 0, float since = 99) { s.Others = others; s.OthersGoing = going; s.SinceTurn = since; return s; }
        Surroundings Open(Surroundings s) { s.Him.OpenSeconds = 1; return s; }
        Check(Once(Many(Open(S(sword, sword, 2.4f)))).Item1 == Footing.In && Once(Many(Open(S(sword, sword, 2.4f)), going: 2)).Item2 == Cause.KeepsRing && Once(Many(Open(S(sword, sword, 2.4f)), going: 1, since: 0.5f)).Item2 == Cause.KeepsRing, "an opening is for two at most, one after the other");
        Check(Once(Many(S(sword, sword, 1.9f))) == (Footing.Back, Cause.GivingGround) && Once(Many(S(sword, sword, 1.9f, s => { s.FriendBehindM = 0.6f; return s; }))).Item1 == Footing.Stand, "the ring gives ground, not into the man behind");
        Check(Once(Many(S(sword, sword, 4.4f, s => { s.FriendAheadM = 0.9f; return s; }))).Item1 == Footing.Back, "and the man behind makes room");
        Check(Once(Many(S(sword, sword, 2.4f, s => { s.HisHelpers = 3; return s; }))).Item2 != Cause.KeepsRing && Once(Many(S(sword, sword, 2.4f), others: 1)).Item2 != Cause.KeepsRing, "no ring around someone with friends at his side, nor by two men");
        Check(Once(Many(S(spear, sword, 2.6f))).Item1 == Footing.Back, "a spearman without a turn doesn't strike from the ring either");
        Surroundings Walks(float off) => Many(S(sword, sword, 2.4f, s => { s.HasPlace = true; s.OffPlaceM = off; return s; }));
        Check(Once(Walks(4)).Item2 == Cause.KeepsRing && Once(Walks(7)).Item2 == Cause.BlockMovesOn && Once(Walks(float.MaxValue)).Item2 == Cause.BlockMovesOn, "a block that walks through one man doesn't drag the ring onto him; called back, they go");
        var one = new Engagement(); one.Next(Open(S(sword, sword, 2.1f)), 0.25f);
        int blows1 = 0; Footing after; do { after = one.Next(S(sword, sword, 1.3f, s => { s.Struck = true; return s; }), 0.25f); blows1++; } while (one.Going && blows1 < 9);
        Check(blows1 is >= 2 and <= 4 && after == Footing.Back && one.Why == Cause.GettingOut && one.Finished == blows1, "after his last blow he gets out, and his turn is free");

        Surroundings Hit(Surroundings s, float blow) { s.Blow = blow; s.Hurt = true; s.Man.Fitness = 1 - blow; return s; }
        Check(Once(Hit(S(sword, sword, 1.5f), 0.3f)) == (Footing.Back, Cause.BackingOff) && Once(Hit(S(sword, sword, 1.5f), 0.1f)).Item2 != Cause.BackingOff, "a heavy blow drives him back, a light one doesn't");
        var twice = new Engagement(); twice.Next(Hit(S(sword, sword, 1.5f), 0.15f), 0.25f); twice.Next(S(sword, sword, 1.5f), 0.25f); twice.Next(Hit(S(sword, sword, 1.5f), 0.15f), 0.25f);
        Check(twice.Why == Cause.BackingOff, "two lighter ones in a row do");
        var later = new Engagement(); later.Next(Hit(S(sword, sword, 1.5f), 0.3f), 0.25f); int still = 1; while (still < 200 && later.Next(Open(S(sword, sword, 2.4f)), 0.25f) != Footing.In) still++;
        Check(Math.Abs(still * 0.25f - Tuning.BacksOffSeconds) <= 0.5f, "he lets chances go by for a while, then comes back");
        Check(Once(InLine(Hit(S(sword, sword, 1.5f), 0.3f))) == (Footing.Stand, Cause.BackingOff) && Once(Hit(S(sword, sword, 1.5f, s => { s.SideMen = 400; return s; }), 0.3f)) == (Footing.Stand, Cause.BackingOff), "in a line, or in a big battle, he only stops pressing");
        Check(Scale.OwnJudgement(40) == 1 && Scale.OwnJudgement(100) is > 0.4f and < 0.6f && Scale.OwnJudgement(200) == 0, "from own judgement to the unit's, bit by bit");
        Check(Once(Hit(S(sword, sword, 1.5f, s => { s.Man.Fearless = true; return s; }), 0.3f)).Item2 != Cause.BackingOff, "the trait for later: he fights on");
        Check(Once(Charge(Hit(S(sword, sword, 1.5f), 0.7f))).Item2 == Cause.OrderToCharge, "option: in a reckless charge nobody backs off");
        Choices.CareInCharge = Choices.CareInChargeDecided;
        PaceTests();
        StepTests();
        BreathTests();
        BurstTests();
        ChargeTests();
        OpponentTests();
        var turns = new Turns(); Surroundings seen = default; turns.Tell(1, 0, true); turns.Tell(2, 0, false); turns.Look(3, 0.3f, ref seen);
        bool knows = seen.Others == 2 && seen.OthersGoing == 1 && Math.Abs(seen.SinceTurn - 0.3f) < 0.01f; turns.Look(3, 2, ref seen);
        Check(knows && seen.Others == 0 && seen.OthersGoing == 0 && turns.Empty(2), "a man who falls gives his turn back by himself");
    }

    static Surroundings Near(float own, float his, float gap, Func<Surroundings, Surroundings> change = null, float step = 0)
    {
        var s = new Surroundings { Man = new Facing { OwnLength = own, HisLength = his, Gap = gap, Skill = 0.4f, HisSkill = 0.4f, Fitness = 1 }, HeFights = true, FriendAheadM = 99, FriendBehindM = 99 };
        s.Man.OwnStep = Distance.StepAdds(own, step, Ends(own)); s.Man.HisStep = Distance.StepAdds(his, step, Ends(his));
        return change == null ? s : change(s);
    }

    /// <summary>Where Combat says its step ends.</summary>
    static float Ends(float length) => Math.Max(1.2f, Distance.Reach(length) * 0.85f);

    static void PaceTests()
    {
        const float sword = 1.01f;
        Console.WriteLine("43. Pace");
        (Pace, Cause) Once(Surroundings s) { var e = new Engagement(); e.Next(s, 0.25f); return (e.Pace, e.Why); }
        Surroundings Many(float gap, Func<Surroundings, Surroundings> change = null) { Surroundings s = Near(sword, sword, gap, change); s.Others = 5; s.SinceTurn = 99; s.OthersGoing = 2; return s; }
        Check(Once(Many(2.4f)) == (Pace.CombatWalk, Cause.KeepsRing) && Once(Many(4)) == (Pace.CombatWalk, Cause.ComingUp) && Once(Many(2)) == (Pace.CombatWalk, Cause.GivingGround), "he walks in the ring, up to it and back from it");
        Check(Once(Near(sword, sword, 2.2f, s => { s.Him.OpenSeconds = 1; return s; })) == (Pace.CombatWalk, Cause.SteppingIn), "and in, guard up");
        Check(Once(Near(sword, sword, 5.5f)).Item1 == Pace.AsTheGame && Once(Near(sword, sword, 2, s => { s.HasPlace = true; s.OffPlaceM = 9; return s; })) == (Pace.AsTheGame, Cause.BlockMovesOn), "a long gap, or his block moving on: the game's own pace");
        Check(new[] { 1.4f, 2.5f, 4, 6 }.All(g => Once(Near(sword, sword, g, s => { s.Man.Charging = true; return s; })).Item1 == (g > Tuning.CareFromM ? Pace.AsTheGame : Pace.CombatWalk)), "ordered to charge he walks near an enemy like anyone else");
        Check(Once(Many(4, s => { s.ClosesOnHim = -1; return s; })).Item1 == Pace.Run && Once(Many(2, s => { s.ClosesOnHim = 2; return s; })) == (Pace.CombatWalk, Cause.GivingGround), "he runs after an enemy who draws away, but gives ground at a walk");
        Check(Once(Near(sword, sword, 1.4f, s => { s.Struck = true; return s; })) == (Pace.Run, Cause.GettingOut) && Once(Near(sword, sword, 1.75f, s => { s.Struck = true; return s; })) == (Pace.CombatWalk, Cause.GettingOut), "out of reach after his blow he hurries, then walks");

        var e = new Engagement(); int changes = 0; Pace last = e.Pace;
        for (int i = 0; i < 80; i++) { e.Next(Many(4, s => { s.ClosesOnHim = -(i % 2); return s; }), 0.25f); if (e.Pace != last) { changes++; last = e.Pace; } }
        Check(changes <= 2, "an enemy who draws away and stops in turn doesn't make him flicker between a walk and a run");
        e = new Engagement(); e.Next(Many(2.4f), 0.25f);
        bool walked = e.Pace == Pace.CombatWalk; e.Next(Many(6), 0.25f); bool far = e.Pace == Pace.AsTheGame; e.Next(Many(2.4f), 1); e.Next(Many(2.4f), 1); e.Next(Many(6, s => { s.Man.Charging = true; return s; }), 0.25f);
        Check(walked && far && e.Pace == Pace.AsTheGame, "he is let go at once when the enemy is gone, in a charge too");

        (float X, float Y) Limit(float haste, float x, float y) { Paces.Limit(haste, ref x, ref y); return (MathF.Round(x, 2), MathF.Round(y, 2)); }
        Check(Limit(0, 0, 1) == (0, 0.6f) && Limit(0, 1, 0) == (0.5f, 0) && Limit(0, 0, -1) == (0, -0.45f) && Limit(1, 0.6f, -0.8f) == (0.6f, -0.8f) && Limit(0, 0.1f, 0.2f) == (0.1f, 0.2f), "a combat walk is 60% ahead, 50% aside and 45% back of a run, and a short step stays as it is");
        float haste = 1; int steps = 0; while (haste > 0 && steps < 99) { float next = Paces.Toward(haste, Pace.CombatWalk, 0.02f); if (haste - next > 0.07f) steps = 98; haste = next; steps++; }
        Check(steps is > 5 and < 40 && Paces.Toward(0.5f, Pace.AsTheGame, 9) == 1 && Paces.Toward(0, Pace.AsTheGame, 0.02f) > 0, "the change is smooth and takes a third of a second, and let go he gets back to his full pace by himself");
    }

    static void StepTests()
    {
        const float sword = 1.01f, great = 1.3f, spear = 1.79f;
        Console.WriteLine("44. The quick step counts as reach");
        var arms = new[] { ("sword", sword), ("two-hander", great), ("spear", spear) };
        bool same = true, wide = true, room = true;
        foreach (var (o, own) in arms) foreach (var (h, his) in arms)
        {
            Facing none = Near(own, his, 9).Man, with = Near(own, his, 9, null, 1).Man;
            same &= Distance.Reach(none) == own + 0.7f && Distance.HisReach(none) == his + 0.7f && Distance.StepAdds(own, 0, 1.45f) == 0;
            wide &= Distance.Outside(with) > Ends(his) + 1 && Distance.Ring(with) > Math.Max(Ends(his), Ends(own)) + 1;
            room &= Distance.Ring(with) + 1 < Tuning.CareFromM && Distance.Goal(with) >= 1.2f;
            Console.WriteLine($"      {o + " against " + h,-28} ring {Distance.Ring(with):0.0}  waits {Distance.StandsAt(with):0.0}  strikes from {Distance.Reach(with):0.0}, step ends {Ends(own):0.0}  gets out to {Distance.Outside(with) - Tuning.StandSlackM:0.0}   (no step: {Distance.Ring(none):0.0}, {Distance.StandsAt(none):0.0}, {Distance.Reach(none):0.0}, {Distance.Outside(none) - Tuning.StandSlackM:0.0})");
        }
        Check(same, "without a step nothing changes");
        Check(wide, "with it, ring and waiting distance are outside what either can reach with his step");
        Check(room, "the ring lies more than a metre inside the range where he is careful, and nobody means to come nearer than 1.2 m");
        Surroundings Open(Surroundings s) { s.Him.OpenSeconds = 1; return s; }
        var e = new Engagement(); float start = Distance.Reach(Near(sword, sword, 9, null, 1).Man);
        Check(e.Next(Near(sword, sword, start + 0.2f, Open, 1), 0.25f) == Footing.In && e.Next(Near(sword, sword, start - 0.05f, null, 1), 0.25f) == Footing.Creep && e.Why == Cause.SetToStrike, "he goes in only as far as his step carries, and sets himself there");
        int slow = 1; while (slow < 40 && e.Next(Near(sword, sword, 2.2f, null, 1), 0.25f) == Footing.Creep) slow++;
        Check(slow * 0.25f <= Tuning.BeginsSet + 0.25f && e.Next(Near(sword, sword, 2.2f, null, 1), 0.25f) == Footing.In, "if no blow comes from there, he goes on in as before");
        for (int i = 0; i < 4; i++) if (e.Going) e.Next(Near(sword, sword, 1.45f, s => { s.Struck = true; return s; }, 1), 0.25f);
        Check(e.Why == Cause.GettingOut && e.Next(Near(sword, sword, 2.2f, null, 1), 0.25f) == Footing.Back, "after his blow he gets out, past the enemy's step as well");
        var blocked = new Engagement(); blocked.Next(Near(sword, sword, 2.4f, s => { s.FriendAheadM = 1.9f; s.Him.OpenSeconds = 1; return s; }, 1), 0.25f);
        Check(blocked.Why != Cause.SetToStrike, "he doesn't count on a step with a friend in the way");
        float x = 0, y = 1; Steering.Apply(Footing.Creep, ref x, ref y, 0, 1);
        Check(Math.Abs(y - Tuning.CreepInput) < 0.001f, "creeping is slow, whatever the game wants");

        // Sixty seconds against one man, and five against five, with the step; once with an engine that only starts a blow in reach.
        foreach (bool early in new[] { true, false })
        {
            string how = early ? "blows start as far out as the step allows" : "the engine only swings in reach";
            foreach (int many in new[] { 1, 3, 6, 12 }) foreach (string he in new[] { "stands", "walks at them", "runs at them" })
            {
                float near = 0, quiet = 0, blows = 0, first = 0, end = 99, speed = 0, third = 0, reach = Distance.Reach(sword); int most = 0, starts = 0;
                for (int seed = 0; seed < 8; seed++)
                {
                    var sim = new CrowdSim(seed) { Step = 1, SwingsEarly = early, LoneWalks = he != "stands", LoneRuns = he == "runs at them" };
                    CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = 0.4f;
                    for (int i = 0; i < many; i++) sim.Add(1, (i % 6 - Math.Min(many, 6) / 2f + 0.5f) * 1.2f, -8 - 1.2f * (i / 6));
                    sim.Run(60, true);
                    near += sim.NearSum / sim.Time / 8; quiet = Math.Max(quiet, sim.LongestQuiet); blows += sim.BlowsAtLone * 60 / sim.Time / 8; most = Math.Max(most, sim.NearMost); if (he == "stands") third = Math.Max(third, sim.OverTwo / sim.Time);
                    first += sim.StartSum; starts += sim.Starts; end = Math.Min(end, sim.NearestEnd); speed += sim.SpeedSum / Math.Max(1, sim.SpeedLooks) / 8;
                }
                Console.WriteLine($"      {how}: {many} against one who {he}: within weapon reach {near:0.0}, {most} at most; {blows:0} blows a minute from {first / Math.Max(1, starts):0.0} m, steps end at {end:0.0} m or more, longest pause {quiet:0.0} s, soldiers go {speed:0.0} m/s");
                Check(end >= 1.09f && third < 0.02f && most <= (he == "stands" ? 3 : he == "walks at them" ? 4 : 5) && blows > 5, $"{many}, he {he}: nobody steps through him, no crush, and they keep striking");
                if (early && he == "stands") Check(first / starts > reach, $"{many}: blows start farther out than the weapon alone reaches");
            }
            float lasts = 0; int over = 0, changes = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, SwingsEarly = early, SideMen = 5 };
                for (int i = 0; i < 10; i++) sim.Add(i < 5 ? 1 : -1, (i % 5 - 2.5f) * 1.5f, i < 5 ? -5 : 5);
                sim.Run(300, true); lasts += sim.Time / 8; if (sim.Time < 299) over++; changes += sim.Men.Sum(m => m.PaceChanges);
            }
            Console.WriteLine($"      {how}: 5 against 5 lasts {lasts:0} s, a man changes his pace every {lasts * 80 / Math.Max(1, changes):0.0} s at most");
            Check(over == 8, "five against five with the step comes to an end");
        }
    }

    static void BreathTests()
    {
        const float sword = 1.01f;
        Console.WriteLine("45. Breath, stamina and sprint");
        Surroundings At(float gap, float breath, float his = 1, float cap = 1, int others = 0) => Near(sword, sword, gap, s => { s.Man.Winded = 1 - breath; s.Him.Winded = 1 - his; s.Man.Exhaustion = 1 - cap; s.Others = others; s.SinceTurn = 99; return s; });
        var e = new Engagement();
        Check(e.Next(At(1.9f, 0.2f), 0.25f) == Footing.Back && e.Why == Cause.CatchingBreath && e.Pace == Pace.CombatWalk && !e.Going, "out of breath before a fresher man he eases off at a walk");
        for (int i = 0; i < 18; i++) e.Next(At(2.4f, 0.5f), 0.25f);
        bool keeps = e.Why == Cause.CatchingBreath; e.Next(At(2.4f, 0.75f), 0.25f);
        Check(keeps && e.Why != Cause.CatchingBreath, "and comes back once he has it again, not at the first gasp");
        e = new Engagement(); int rests = 0; for (int i = 0; i < 240; i++) { e.Next(At(2.4f, 0.1f), 0.25f); if (e.Why == Cause.CatchingBreath) rests++; }
        Check(rests is > 120 and < 192, $"a man who never gets it back still fights: he rests {rests / 240f:P0} of a minute");
        int Until(Func<int, float> own, Func<int, float> cap) { var w = new Engagement(); for (int i = 0; i < 400; i++) { w.Next(At(2.1f, own(i), own(i), cap(i)), 0.25f); if (w.Bursting) return i; } return 400; }
        float back = Until(i => Math.Min(1, 0.05f + i * 0.04f), _ => 1) * 0.25f, never1 = Until(_ => 0.1f, _ => 1) * 0.25f, spent1 = Until(_ => 0.3f, _ => 0.3f) * 0.25f;
        Console.WriteLine($"      two spent men facing each other: one goes after {back:0.0} s when breath comes back, {never1:0.0} s when it never does, {spent1:0.0} s with hardly any stamina left");
        Check(back is >= 3 and <= 12 && never1 is >= 12 and <= 20 && spent1 is >= 3 and <= 12, "two spent men guard for a while, but don't stare at each other for ever");
        e = new Engagement(); Surroundings open = At(2.2f, 1, 1, 1, 5); open.Him.OpenSeconds = 1; e.Next(open, 0.25f); bool had = e.Going; open.Man.Winded = 0.8f; e.Next(open, 0.25f);
        Check(had && !e.Going && e.Why == Cause.CatchingBreath, "in a crowd he gives his turn to a friend");
        Facing fresh = At(2, 1).Man, spent = At(2, 1, 1, 0.4f).Man;
        Check(Distance.Caution(spent) > Distance.Caution(fresh) && Distance.Caution(At(2, 0.3f).Man) > Distance.Caution(At(2, 0.45f).Man) && Distance.Caution(At(2, 0.45f).Man) > Distance.Caution(fresh) && Distance.Caution(At(2, 0.7f).Man) == Distance.Caution(fresh), "with little stamina left he wants better openings, and breath counts bit by bit");
        Check(Distance.Opening(fresh, new Exposure { Winded = 0.9f }) > Distance.Caution(fresh) && Distance.Opening(fresh, new Exposure { Winded = 0.4f }) == 0, "an enemy out of breath is an opening");
        float Waits(float own, float his, float cap) { var w = new Engagement(); for (int i = 0; i < 200; i++) if (w.Next(At(2.1f, own, his, cap), 0.25f) == Footing.In) return i * 0.25f; return 99; }
        float calm = Waits(1, 1, 1), worn = Waits(0.4f, 1, 0.4f), both = Waits(0.2f, 0.2f, 0.4f);
        Console.WriteLine($"      a man waits {calm} s before a fresh enemy, {worn} s with his own stamina gone, {both} s when both are out of breath");
        Check(calm < worn && worn < 20 && both < 20, "worn out he picks his moment longer, but nobody waits for ever");
        var none = new Engagement(); none.Next(Near(sword, sword, 1.9f), 0.25f); Check(none.Why != Cause.CatchingBreath, "no word from Combat means a fresh man");

        bool Sprints(bool already, bool charging, bool flees, float gap, float breath, Footing footing = Footing.Free, Pace pace = Pace.AsTheGame) => Paces.Sprints(already, charging, flees, footing, pace, gap, breath);
        Check(Sprints(false, true, false, 10, 1) && !Sprints(false, true, false, 20, 1) && !Sprints(true, true, false, 2.5f, 1) && !Sprints(false, false, false, 10, 1), "he sprints the last stretch of a charge, and nowhere else in the fight");
        Check(!Sprints(false, true, false, 10, 0.5f) && Sprints(true, true, false, 10, 0.5f) && !Sprints(true, true, false, 10, 0.3f), "only with the breath for it, and without flickering");
        Check(Sprints(false, false, true, 5, 0.4f) && !Sprints(false, false, true, 5, 0.1f) && !Sprints(false, false, true, 9, 1), "for his life he spends nearly all of it");

        var stuck = new Engagement(); Footing held = stuck.Next((Near(sword, sword, 4.5f, s => { s.Man.Charging = true; s.FriendAheadM = 0.9f; return s; })), 0.25f);
        Check(stuck.Why == Cause.FriendAhead && !Sprints(false, true, false, 4.5f, 1, held, stuck.Pace) && !Sprints(true, true, false, 4.5f, 1, held, stuck.Pace) && !Sprints(true, true, false, 4.5f, 1, Footing.Free, Pace.CombatWalk), "nobody sprints while he is held up behind a friend, or walks");

        // The step only comes while he moves in: from where he sets off to his goal he never stops.
        e = new Engagement(); float gap = 2.7f, haste = 1, slowest = 99; Surroundings go = Near(sword, sword, gap, s => { s.Him.OpenSeconds = 1; return s; }, 1);
        for (int i = 0; i < 40 && gap > Ends(sword); i++)
        {
            go.Man.Gap = gap; Footing f = e.Next(go, 0.25f); if (gap <= Distance.Goal(go.Man)) break;
            for (int t = 0; t < 5; t++) { haste = Paces.Toward(haste, e.Pace, 0.05f); float x = 0, y = 0; Steering.Apply(f, ref x, ref y, 0, 1); Paces.Limit(haste, ref x, ref y); slowest = Math.Min(slowest, y * 4); gap -= y * 4 * 0.05f; }
        }
        Console.WriteLine($"      going in he moves at {slowest:0.0} m/s at the slowest (a run being 4); Combat's step needs 0.4");
        Check(slowest > 0.8f && gap <= Ends(sword) + 0.05f, "whoever has his turn keeps moving in, so his blow gets the step");

        (float Lasts, int Over, float Breath, float Tired, int Rests) Five(bool tires, bool knows)
        {
            float lasts = 0, breath = 0; int over = 0, rest = 0, looks = 0, blows = 0, tired = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, SideMen = 5, Tires = tires, KnowsBreath = knows };
                for (int i = 0; i < 10; i++) sim.Add(i < 5 ? 1 : -1, (i % 5 - 2.5f) * 1.5f, i < 5 ? -5 : 5);
                sim.Run(300, true); lasts += sim.Time / 8; if (sim.Time < 299) over++;
                breath += sim.BreathSum; looks += sim.BreathLooks; rest += sim.Men.Sum(m => m.Rests); blows += sim.Blows; tired += sim.TiredBlows;
            }
            return (lasts, over, breath / Math.Max(1, looks), tired / (float)Math.Max(1, blows), rest);
        }
        var never = Five(false, true); var blind = Five(true, false); var wise = Five(true, true);
        Console.WriteLine($"      5 against 5: nobody tires {never.Lasts:0} s; they tire and don't know it {blind.Lasts:0} s, {blind.Tired:P0} of blows while exhausted; they know it {wise.Lasts:0} s, {wise.Tired:P0}, breath {wise.Breath:P0} on average, {wise.Rests / 8f:0.0} rests a fight");
        Check(never.Over == 8 && wise.Over == 8 && wise.Tired <= blind.Tired, "small fights end with stamina too, with fewer blows struck exhausted");
        foreach (int many in new[] { 3, 6, 12 }) foreach (bool tires in new[] { false, true })
        {
            float near = 0, quiet = 0, blows = 0, third = 0, tired = 0, all = 0; int rest = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = tires }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = 0.4f;
                for (int i = 0; i < many; i++) sim.Add(1, (i % 6 - Math.Min(many, 6) / 2f + 0.5f) * 1.2f, -8 - 1.2f * (i / 6));
                sim.Run(60, true); near += sim.NearSum / sim.Time / 8; quiet = Math.Max(quiet, sim.LongestQuiet); blows += sim.BlowsAtLone * 60 / sim.Time / 8; third = Math.Max(third, sim.OverTwo / sim.Time); rest += sim.Men.Sum(m => m.Rests); tired += sim.TiredBlows; all += sim.Blows;
            }
            Console.WriteLine($"      {many} against one, {(tires ? "they tire" : "nobody tires")}: within reach {near:0.0}, {blows:0} blows a minute, longest pause {quiet:0.0} s, {rest / 8f:0.0} rests, {tired / Math.Max(1, all):P0} of blows while exhausted");
            Check(third < 0.02f && quiet < 14 && blows > 10, $"{many} against one, {(tires ? "tiring" : "not tiring")}: they take turns and keep coming");
        }
    }

    static void BurstTests()
    {
        const float sword = 1.01f;
        Console.WriteLine("46. Bursts of blows");
        Surroundings At(float gap, Func<Surroundings, Surroundings> change = null) => Near(sword, sword, gap, change);
        Surroundings Open(Surroundings s) { s.Him.OpenSeconds = 1; return s; }
        Surroundings Struck(Surroundings s) { s.Struck = true; return s; }
        (int Blows, Cause Why) Series(Func<Surroundings, Surroundings> start, Func<Surroundings, int, Surroundings> then)
        {
            var e = new Engagement(); e.Next(At(2, s => start(Open(s))), 0.25f);
            for (int i = 1; i < 12; i++) { e.Next(At(1.4f, s => then(Struck(start(s)), i)), 0.25f); if (e.Finished >= 0) return (e.Finished, e.Why); }
            return (99, e.Why);
        }
        Surroundings With(Surroundings s, float skill, float breath) { s.Man.Skill = skill; s.Man.Winded = 1 - breath; return s; }
        int raw = Series(s => With(s, 0, 1), (s, _) => s).Blows, good = Series(s => With(s, 1, 1), (s, _) => s).Blows, tired = Series(s => With(s, 0.4f, 0.45f), (s, _) => s).Blows;
        Console.WriteLine($"      a raw man strikes {raw} times in a turn, a master {good}, a man out of breath {tired}");
        Check(raw is 2 or 3 && good == 3 && tired == 1, "two or three blows in a turn, fewer when out of breath, never none");
        Check(Series(s => s, (s, i) => { s.Parried = i == 2; return s; }) == (2, Cause.GettingOut), "a parry ends it");
        Check(Series(s => s, (s, i) => { if (i == 2) { s.Blow = 0.3f; s.Hurt = true; } return s; }).Why == Cause.BackingOff, "a heavy blow ends it");
        Check(Series(s => With(s, 1, 1), (s, i) => { s.Hurt = i == 1; s.Blow = i == 1 ? 0.1f : 0; return s; }).Blows == 3, "a light one doesn't");
        Check(Series(s => With(s, 1, 1), (s, i) => { if (i >= 2) s.Man.Winded = 0.8f; return s; }).Blows == 2 && Series(s => With(s, 1, 1), (s, i) => { s.Threatened = i >= 2; return s; }).Blows == 2 && Series(s => With(s, 1, 1), (s, i) => { if (i >= 2) s.Man.GuardWear = 0.8f; return s; }).Blows == 2 && Series(s => With(s, 1, 1), (s, i) => { if (i >= 2) s.Man.Gap = 2.6f; return s; }).Blows == 2, "so do lost breath, a second enemy, his own guard nearly broken, and an enemy who gets away");
        var idle = new Engagement(); idle.Next(At(2, Open), 0.25f); int t = 0; while (idle.Bursting && t < 99) { idle.Next(At(1.4f), 0.25f); t++; }
        Check(t * 0.25f <= SwingTimes.First(new Facing { OwnLength = 1 }) + 0.25f, "if the game never swings, his turn ends all the same");

        Surroundings Turtle(Surroundings s, float held = 3, float wear = 0, float blow = 0, int? left = null) { s.Him.GuardHeld = held; s.Him.GuardWear = wear; s.Him.BlowWear = blow; s.Man.GoodBlows = left; return s; }
        (Footing, Cause) Once(Surroundings s) { var e = new Engagement(); return (e.Next(s, 0.25f), e.Why); }
        Check(Once(At(2, s => Turtle(s))).Item1 == Footing.In && Once(At(2, s => Turtle(s, 0.5f))).Item1 != Footing.In, "a guard that is only held is worth hammering, one that just went up isn't");
        Check(Once(At(2, s => Turtle(s, 3, 0, 0.3f, 4))).Item1 == Footing.In && Once(At(2, s => Turtle(s, 3, 0, 0.3f, 2))).Item1 != Footing.In && Once(At(2, s => Turtle(s, 3, 0.5f, 0.3f, 2))).Item1 == Footing.In, "but only if he can break it with the good blows he has left");
        Check(Burst.Needs(new Exposure { GuardWear = 0.1f, BlowWear = 0.3f }) == 3 && Burst.Needs(new Exposure { GuardWear = 0.95f, BlowWear = 0.3f }) == 1 && Burst.Needs(default) == 0, "blows needed: rounded up, unknown when nobody tells");
        Facing master = At(2, s => With(s, 1, 1)).Man, spent = master; spent.GoodBlows = 0;
        Check(Burst.Blows(master, new Exposure { GuardHeld = 3, BlowWear = 0.1f }) == 2 && Burst.Blows(At(2, s => { s.Man.GoodBlows = 4; return s; }).Man, new Exposure { GuardHeld = 3, BlowWear = 0.26f }) == 4 && Burst.Blows(spent, default) == 1, "a short try at a guard he can't break, enough blows for one he can, and a tired man still strikes once");

        Surroundings Spear(Surroundings s) { s.Man.OnlyStabs = true; return Turtle(s, 3, 0, 1); }
        Check(Once(At(2, Spear)).Item1 != Footing.In && Burst.Blows(At(2, Spear).Man, At(2, Spear).Him) <= 2, "who can only stab doesn't hammer a guard, whatever a blow of his would do to it");
        Facing cheap = master; cheap.GoodBlows = 9;
        Check(Burst.Blows(cheap, new Exposure { GuardHeld = 3, BlowWear = 0.21f }) == 2 && Burst.Blows(cheap, new Exposure { GuardHeld = 3, BlowWear = 0.26f }) == 4 && Burst.Blows(cheap, new Exposure { GuardHeld = 3, BlowWear = 0.34f }) == 3 && Burst.Blows(master, new Exposure { GuardHeld = 3, BlowWear = 1 }) == 1, "three blows with a sword, one with a great hammer, never five: a dagger only tries");
        Surroundings Beside(Surroundings s) { s = Open(s); s.OtherBursts = true; return s; }
        var beside = new Engagement(); beside.Next(At(2.1f, Beside), 0.25f); beside.Next(At(1.9f, s => { s = Beside(s); s.Him.Broken = true; return s; }), 0.25f); bool goes = beside.Bursting;
        beside.Next(At(1.4f, s => Struck(Beside(s))), 0.25f);
        Check(goes && beside.Finished == 1, "a guard that another man broke is worth one blow of the man who waits");

        Surroundings Far(Surroundings s) { s = Beside(s); s.Man.OwnStep = 1; s.Him.Broken = true; s.Him.OpenSeconds = 0.8f; return s; }
        var late = new Engagement(); late.Next(At(2.9f, s => { s = Beside(s); s.Man.OwnStep = 1; return s; }), 0.25f); bool stood = late.Why == Cause.Threatens; late.Next(At(2.9f, Far), 0.25f);
        Check(stood && !late.Bursting, "but not from so far that his blow would land when the guard is up again");
        Facing Step(float gap, float step) { Facing x = At(gap).Man; x.OwnStep = step; return x; }
        Check(Distance.Needs(Step(1.4f, 1)) == 0 && Distance.Needs(Step(2.4f, 1)) > 0.75f && Distance.Opening(Step(2.4f, 1), new Exposure { OpenSeconds = 0.7f }) < 0.9f && Distance.Opening(Step(1.4f, 1), new Exposure { OpenSeconds = 0.7f }) == 1, "a blow with a step comes late, so a short opening is worth less from afar");
        Check(Burst.Guards(Cause.SteppingIn, true) == Guarding.Attack && Burst.Guards(Cause.Threatens, false) == Guarding.DefendFirst && Burst.Guards(Cause.BlockMovesOn, false) == Guarding.Threaten && new[] { Cause.BackingOff, Cause.GettingOut, Cause.CatchingBreath, Cause.KeepsRing, Cause.GivingGround, Cause.Waiting, Cause.ComingUp }.All(w => Burst.Guards(w, false) == Guarding.DefendFirst)
            && new[] { Cause.NoEnemyNear, Cause.OrderToCharge }.All(w => Burst.Guards(w, false) == Guarding.None)
            && Enum.GetValues<Cause>().Where(w => w != Cause.NoEnemyNear && w != Cause.OrderToCharge).All(w => Burst.Guards(w, false) != Guarding.None && Burst.Guards(w, false) != Guarding.Attack), "guard hints: attack only in his turn, guard first beside a friend's, threaten while his block moves him; nobody near an enemy is left without");
        Check(Series(s => With(s, 1, 1), (s, i) => { s.Wasted = i == 1; return s; }).Blows == 2 && Series(s => With(s, 1, 1), (s, i) => { s.Wasted = true; return s; }).Blows == 2 && Series(s => With(s, 1, 1), (s, i) => { s.Wasted = true; s.Him.GuardWear = 0.75f; return s; }).Blows >= 3, "a miss or a block takes a blow off his turn, but not when the guard is nearly gone");
        foreach (float cost in new[] { 0.2f, 0.22f, 0.25f }) Check(Burst.Safe(1, cost, 0.08f) is >= 2 and <= 4 && 1 - Burst.Safe(1, cost, 0.08f) * cost - 0.08f >= 0.099f && Burst.Safe(0.3f, cost, 0.08f) == 0, $"a blow of {cost:0.00}: {Burst.Safe(1, cost, 0.08f)} are safe for a fresh man, with something left");
        var rest = new Engagement(); rest.Next(At(2, Open), 0.25f); int guards = 0; for (int i = 0; i < 20 && rest.Finished < 0; i++) rest.Next(At(1.4f, Struck), 0.25f); for (int i = 0; i < 12; i++) { rest.Next(At(2.2f, s => With(s, 0.4f, 0.9f)), 0.25f); if (rest.Guarding == Guarding.DefendFirst) guards++; }
        Check(guards >= 11, "after a burst he guards first, for a while");

        var turns = new Turns(); Surroundings seen = default; turns.Tell(1, 0, true, true); turns.Look(2, 0.2f, ref seen); bool during = seen.OtherBursts; turns.Tell(1, 0.4f, false); turns.Look(2, 0.5f, ref seen);
        bool later = !seen.OtherBursts && seen.HisBreak; turns.Look(2, 0.5f + Tuning.BurstsApart, ref seen);
        Check(during && later && !seen.HisBreak, "after a burst the enemy has a moment to himself");
        var second = new Engagement(); Footing f = second.Next(At(2.1f, s => { s = Open(s); s.OtherBursts = true; return s; }), 0.25f);
        bool waits = second.Why == Cause.Threatens && second.Going && !second.Bursting && (f == Footing.Stand || f == Footing.Back); second.Next(At(2.1f, Open), 0.25f);
        Check(waits && second.Bursting, "while one bursts the second only threatens, then takes over");
        bool onHisWay = second.Guarding == Guarding.DefendFirst; second.Next(At(1.6f, Open), 0.25f);
        Check(onHisWay && second.Guarding == Guarding.Attack && beside.Guarding == Guarding.DefendFirst, "the hint follows the man: attack when he takes over and is within reach, guard first when he gets out");
        Choices.OneBurstAtATime = false; Check(Once(At(2.1f, s => { s = Open(s); s.OtherBursts = true; return s; })).Item1 == Footing.In, "option: two at once"); Choices.OneBurstAtATime = true;

        foreach (bool passive in new[] { false, true }) foreach (int many in new[] { 1, 3, 6, 12 })
        {
            float near = 0, quiet = 0, blows = 0, third = 0, breaks = 0, breath = 0, broken = 0, used = 0, swings = 0, again = 0, manS = 0, open = 0, rested = 0; int rests1 = 0, fifth = 0, bursts = 0, struck = 0, most = 0, looks = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = true, Guards = true, Heeds = true }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = 0.4f; lone.Passive = passive;
                for (int i = 0; i < many; i++) sim.Add(1, (i % 6 - Math.Min(many, 6) / 2f + 0.5f) * 1.2f, -8 - 1.2f * (i / 6));
                sim.Run(60, true); float per = 60 / sim.Time / 8;
                near += sim.NearSum / sim.Time / 8; quiet = Math.Max(quiet, sim.LongestQuiet); blows += sim.BlowsAtLone * per; breaks += sim.Breaks * per; broken += sim.Broken * per; used += sim.Followed * per; swings += sim.Swings; again += sim.Again; manS += sim.ManSeconds; open += sim.Unguarded * per; rested += sim.RestSum; rests1 += sim.RestCount; fifth += sim.Fifths; third = Math.Max(third, sim.OverTwo / sim.Time);
                bursts += sim.Turns1; struck += sim.TurnBlows; most = Math.Max(most, sim.TurnMost); breath += sim.BreathSum; looks += sim.BreathLooks;
            }
            Console.WriteLine($"      {many} against one who {(passive ? "only holds his guard" : "fights back"),-22}: {struck / (float)Math.Max(1, bursts):0.0} blows a burst, {most} at most; {blows:0} blows a minute, {broken:0.0} guards broken, {used:0.0} blows into them, {open:0} past his guard; each man attacks {swings * 60 / manS:0.0} times a minute, {again / Math.Max(1, swings):P0} within 2 s; within reach {near:0.0}; {breaks:0} pauses of 2 s or more, longest {quiet:0.0} s; rests {rested / Math.Max(1, rests1):0.0} s, {fifth} fifths; breath {breath / Math.Max(1, looks):P0}");
            Check(struck >= bursts * 1.3f && most <= 5 && third < 0.02f && breaks >= (passive ? 4 : 10 - (many == 1 ? 4 : 0)) && quiet < 14, $"{many} against one, {(passive ? "guarding" : "fighting")}: bursts with pauses in between, and no crowd");
        }
        foreach (bool stopped in new[] { false, true })
        {
            float shield = 0, took = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = true, Guards = true, Heeds = true, BlowWear = stopped ? 0.1f : 0.26f }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = lone.Passive = true; lone.Skill = 0.4f; sim.Add(1, 0, -8);
                sim.Run(60, true); shield += sim.TurnBlows / (float)Math.Max(1, sim.Turns1) / 8; took += sim.BlowsAtLone * 60 / sim.Time / 8;
            }
            Console.WriteLine($"      one man at a held {(stopped ? "shield" : "sword"),-6}: {shield:0.0} blows a burst, {took:0} a minute");
            Check(shield <= 3, "one man alone never wears himself out on a guard that is only held up");
        }
        foreach ((string weapon, float cost, float wear) in new[] { ("dagger", 0.13f, 0.21f), ("sword", 0.20f, 0.34f), ("axe", 0.24f, 0.36f), ("axe against axe", 0.24f, 0.32f), ("hammer", 0.30f, 1f), ("sword on a shield", 0.20f, 0.13f) }) foreach (int many in new[] { 1, 2 }) foreach (bool tells in new[] { true, false })
        {
            float broke = 0, rested = 0; int empty = 0, swung = 0, fifth = 0, turns1 = 0, blows1 = 0, rests1 = 0, most1 = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = true, Guards = true, Heeds = true, BlowCost = cost, BlowWear = wear, Tells = tells }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = lone.Passive = true; lone.Skill = 0.4f; for (int i = 0; i < many; i++) sim.Add(1, i * 1.5f, -8);
                sim.Run(60, true); broke += sim.Broken * 60 / sim.Time / 8; empty += sim.Empty; swung += sim.Swings; fifth += sim.Fifths; turns1 += sim.Turns1; blows1 += sim.TurnBlows; rested += sim.RestSum; rests1 += sim.RestCount; most1 = Math.Max(most1, sim.TurnMost);
            }
            Console.WriteLine($"      {many} at a held guard, {weapon}{(tells ? "" : ", Combat doesn't tell")}: {broke:0.0} broken a minute, {swung / 8f / many:0} blows a man, {blows1 / (float)Math.Max(1, turns1):0.0} a burst ({most1} at most), rests {rested / Math.Max(1, rests1):0.0} s; at zero {empty} times, a fifth blow in a row {fifth} times");
            if (tells) Check(fifth == 0 && empty == 0 && most1 <= 4 && (weapon == "sword" || weapon == "axe" || weapon == "hammer" ? broke >= 1 : true), "one man alone breaks it with sword, axe or hammer; nobody strikes five in a row or comes to zero");
        }
        foreach (bool alone in new[] { false, true })
        {
            float att1 = 0, two = 0, sec1 = 0, near1 = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, Tires = true, Guards = true, Heeds = true, InLine = alone }; CrowdSim.Man lone = sim.Add(-1, 0, 0); lone.Lone = true; lone.Skill = 0.4f; sim.Add(1, 0, -4);
                sim.Run(60, true); att1 += sim.Swings; two += sim.Again; sec1 += sim.ManSeconds; near1 += sim.NearSum / sim.Time / 8;
            }
            Console.WriteLine($"      a duel, the soldier {(alone ? "as a line of one man" : "without a line")}: {att1 * 60 / sec1:0} attacks a minute, {two / Math.Max(1, att1):P0} within 2 s, within reach {near1:P0} of the time");
        }
        float lasts = 0, wind = 0, att = 0, sec = 0; int over = 0, all = 0, count = 0, saw = 0, ended = 0, parried = 0;
        for (int seed = 0; seed < 8; seed++)
        {
            var sim = new CrowdSim(seed) { Step = 1, SideMen = 5, Tires = true, Guards = true, Heeds = true };
            for (int i = 0; i < 10; i++) sim.Add(i < 5 ? 1 : -1, (i % 5 - 2.5f) * 1.5f, i < 5 ? -5 : 5);
            sim.Run(300, true); lasts += sim.Time / 8; att += sim.Swings; sec += sim.ManSeconds; if (sim.Time < 299) over++; all += sim.TurnBlows; count += sim.Turns1; wind += sim.BreathSum; saw += sim.BreathLooks; ended += sim.Broken; parried += sim.ParriedBlows;
        }
        Console.WriteLine($"      5 against 5 with guards that wear: {lasts:0} s, each man attacks {att * 60 / sec:0.0} times a minute, {all / (float)Math.Max(1, count):0.0} blows a burst, breath {wind / Math.Max(1, saw):P0}, {ended / 8f:0.0} guards broken and {parried / 8f:0.0} blows parried a fight");
        Check(over == 8, "five against five with bursts comes to an end");
        foreach (float cost in new[] { 0.2f, 0.25f }) foreach (bool tells in new[] { true, false })
        {
            float time = 0, swung = 0, secs = 0, cap = 0, rested = 0; int ends = 0, empty = 0, rests1 = 0, fifth = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var sim = new CrowdSim(seed) { Step = 1, SideMen = 5, Tires = true, Guards = true, Heeds = true, BlowCost = cost, Tells = tells };
                for (int i = 0; i < 10; i++) sim.Add(i < 5 ? 1 : -1, (i % 5 - 2.5f) * 1.5f, i < 5 ? -5 : 5);
                sim.Run(400, true); time += sim.Time / 8; swung += sim.Swings; secs += sim.ManSeconds; empty += sim.Empty; rested += sim.RestSum; rests1 += sim.RestCount; fifth += sim.Fifths; cap += sim.Men.Average(m => m.Cap) / 8; if (sim.Time < 399) ends++;
            }
            Console.WriteLine($"      5 against 5, a blow costs {cost:0.00}{(tells ? "" : ", Combat doesn't tell")}: {time:0} s, each man attacks {swung * 60 / secs:0.0} times a minute, comes to zero {empty / 80f:0.0} times, keeps {cap:P0} of his stamina, rests {rested / Math.Max(1, rests1):0.0} s, {fifth} fifths");
            Check(ends == 8 && empty / 80f < 1, "it ends, and careful men hardly ever come to zero");
        }
    }

    static void ChargeTests()
    {
        const float sword = 1.01f;
        Console.WriteLine("47. Ordered to charge");
        Surroundings Charge(Surroundings s) { s.Man.Charging = true; return s; }
        Surroundings Men(Surroundings s, int men) { s.SideMen = men; return s; }
        (Footing, Cause, Pace) Once(Surroundings s) { var e = new Engagement(); Footing f = e.Next(s, 0.25f); return (f, e.Why, e.Pace); }
        Check(Choices.CareInCharge == InCharge.Always, "decided: careful near the enemy in every charge");
        bool same = true;
        foreach (int men in new[] { 1, 39, 40, 400 }) for (int g = 11; g < 50; g++) same &= Once(Men(Charge(Near(sword, sword, g / 10f)), men)) == Once(Men(Near(sword, sword, g / 10f), men));
        Check(same, "near the enemy a charge changes nothing, however big the battle");
        // The way in: the game's run or sprint, and from 5 m on a walk, bit by bit.
        var one = new Engagement(); float gap = 9, haste = 1, last = 4, drop = 0, walksFrom = 0; bool stopped = false; int thought = 0;
        Footing now = Footing.Free;
        for (float t = 0; t < 8 && gap > 2.9f; t += 0.05f)
        {
            if (thought++ % 5 == 0) now = one.Next(Men(Charge(Near(sword, sword, gap, s => { s.ClosesOnHim = last; return s; })), 100), 0.25f);
            haste = Paces.Toward(haste, one.Pace, 0.05f); float x = 0, y = 1; Steering.Apply(now, ref x, ref y, 0, 1); Paces.Limit(haste, ref x, ref y);
            float v = 4 * y; if (one.Pace == Pace.CombatWalk && walksFrom == 0) walksFrom = gap;
            if (gap > 3.5f) { drop = Math.Max(drop, last - v); stopped |= v < 1; }
            last = v; gap -= v * 0.05f;
        }
        Console.WriteLine($"      he runs in, slows to a walk from {walksFrom:0.0} m on and comes to {gap:0.0} m; at most {drop:0.0} m/s slower from one moment to the next");
        Check(walksFrom is > 3.5f and <= 5 && !stopped && drop < 1.3f && gap < 3.2f, "he arrives at a walk: no dead stop, and he doesn't run on into the enemy");
        Check(Paces.Sprints(false, true, false, Footing.Free, Pace.AsTheGame, 8, 1) && !Paces.Sprints(true, true, false, Footing.Free, Pace.CombatWalk, 4.5f, 1), "a sprint ends when he starts to walk");
        Choices.CareInCharge = InCharge.SmallFights;
        Check(Once(Men(Charge(Near(sword, sword, 1.7f)), 39)) == Once(Men(Near(sword, sword, 1.7f), 39)) && Once(Men(Charge(Near(sword, sword, 1.7f)), 40)).Item2 == Cause.OrderToCharge, "option: only below 40 men on his own side");

        foreach ((int each, int side) in new[] { (5, 5), (12, 12), (20, 200) })
        {
            float Fight(string how, bool care, InCharge way)
            {
                Choices.CareInCharge = way; float time = 0, near = 0; int over = 0, turns = 0, blows = 0, ground = 0, most = 0; const int seeds = 4;
                for (int seed = 0; seed < seeds; seed++)
                {
                    var sim = new CrowdSim(seed) { Step = 1, SideMen = side, Tires = true, Guards = true, Heeds = true, Charge = true, Care = care };
                    for (int i = 0; i < 2 * each; i++) { bool a = i < each; int n = i % each; sim.Add(a ? 1 : -1, (n % 10 - Math.Min(each, 10) / 2f) * 1.5f, (a ? -1 : 1) * (5 + 1.5f * (n / 10))); }
                    sim.Run(400, true); time += sim.Time / seeds; if (sim.Time < 399) over++; turns += sim.Turns1; blows += sim.TurnBlows; ground += sim.GroundA + sim.GroundB;
                }
                Console.WriteLine($"      {each} against {each}{(side > 100 ? " in an army of 200" : ""),-20} both charging, {how,-22}: {time:0} s, {turns / seeds} bursts, gives ground {ground / seeds} times");
                if (care && way == InCharge.Always) Check(over == seeds && turns > 0, $"{each} against {each}, both charging and both careful: they fight, and it ends");
                return time;
            }
            float game = Fight("the game's own", false, InCharge.Never), old = Fight("reckless, spaced out", true, InCharge.Never), careful = Fight("careful", true, InCharge.Always);
            Check(careful > game, $"{each} against {each}: longer than the game's own charge");
        }
        Choices.CareInCharge = Choices.CareInChargeDecided;
    }
}
