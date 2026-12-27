using System;
using System.Linq;
using OverhaulBattleAI.Rules;

static partial class Program
{
    /// <summary>A fight with timed blocks and lethal blows. <paramref name="a"/> men of one kind against <paramref name="b"/> of another.</summary>
    static (float Wins, float Lasts, int Ends, float PerMan, float ToKill) TimedFight(string name, int a, int b, float skillA, float skillB, float lengthA = 1.01f, float lengthB = 1.01f, int seeds = 100, bool tell = true, bool same = true, Action<CrowdSim> set = null, bool around = false)
    {
        int wins = 0, ends = 0, blows = 0, kills = 0, clean = 0, blocked = 0, failed = 0, near = 0, whiffs = 0, soon = 0; float lasts = 0, man = 0, front = 0, beside = 0, behind = 0; var times = new System.Collections.Generic.List<float>();
        for (int seed = 0; seed < seeds; seed++)
        {
            var sim = new CrowdSim(seed) { Step = 1, SideMen = Math.Max(a, b), Tires = true, Guards = true, Heeds = true, Pairs = true, Timed = true, SamePatience = same, Backwards = seed % 2 == 1 };
            set?.Invoke(sim); bool swap = seed / 2 % 2 == 1;
            for (int k = 0; k < a + b; k++) { int i = swap ? (k + a) % (a + b) : k; bool first = i < a; int n = first ? i : i - a, all = first ? a : b; CrowdSim.Man m = sim.Add(first ? -1 : 1, (n % 10 - (Math.Min(all, 10) - 1) / 2f) * 1.5f, (first ? 1 : -1) * (4 + 1.5f * (n / 10))); m.Skill = first ? skillA : skillB; m.Length = first ? lengthA : lengthB; if (around) { m.X = first ? 0 : 4 * MathF.Sin(6.2832f * n / b); m.Y = first ? 0 : 4 * MathF.Cos(6.2832f * n / b); } }
            sim.Run(300, true); if (sim.Time < 299) { ends++; if (sim.Men.Any(m => m.Side < 0 && m.Health > 0)) wins++; }
            lasts += sim.Time / seeds; times.Add(sim.Time); blows += sim.Swings; kills += sim.Kills; man += sim.ManSeconds; clean += sim.CleanHits; blocked += sim.TimedBlocks; failed += sim.FailedBlocks; near += sim.CloseFails; whiffs += sim.Whiffs; soon += sim.Again; front += sim.InFront; beside += sim.Beside; behind += sim.Behind;
        }
        times.Sort();
        if (tell) Console.WriteLine($"      {name,-46}: first side wins {wins / (float)seeds,4:P0}; {lasts:0} s (half within {times[seeds / 2]:0}, longest {times[^1]:0}); {blows * 60 / man:0.0} attacks a man and minute, {soon / (float)Math.Max(1, blows):P0} within 2 s; {blows / (float)Math.Max(1, kills):0.0} blows a kill, {clean / (float)Math.Max(1, kills):0.0} clean; blocked {blocked / (float)Math.Max(1, blows):P0}, block failed {failed / (float)Math.Max(1, blows):P0} ({near / (float)Math.Max(1, failed):P0} of them close in), missed {whiffs / (float)Math.Max(1, blows):P0}{(a == 1 && b > 1 ? $"; waiting in front {front / Math.Max(1, front + beside + behind):P0}, beside {beside / Math.Max(1, front + beside + behind):P0}, behind {behind / Math.Max(1, front + beside + behind):P0}" : "")}");
        return (wins / (float)seeds, lasts, ends, blows * 60 / man, blows / (float)Math.Max(1, kills));
    }

    /// <summary>All fights we tell about. Only with "-- table", it checks nothing.</summary>
    static void TimedTable()
    {
        foreach (float skill in new[] { 0, 1 / 3f, 2 / 3f, 1 }) TimedFight($"duel, skill {skill * 300:0} each", 1, 1, skill, skill, seeds: 400);
        foreach (float skill in new[] { 1 / 3f, 2 / 3f, 1 }) foreach (int many in new[] { 1, 2, 3 }) TimedFight($"skill {skill * 300:0} against {many} of 80", 1, many, skill, 0.27f, seeds: 400);
        foreach (float skill in new[] { 0, 1 / 3f, 2 / 3f, 1 }) TimedFight($"5 against 5, skill {skill * 300:0}", 5, 5, skill, skill, seeds: 40);
        TimedFight("5 of 200 against 5 of 80", 5, 5, 2 / 3f, 0.27f, seeds: 40);
        if (Environment.GetEnvironmentVariable("SHORT") != null) return;
        TimedFight("duel, skill 120 each", 1, 1, 0.4f, 0.4f, seeds: 400);
        TimedFight("duel, skill 300 each", 1, 1, 1, 1, seeds: 400);
        TimedFight("duel, skill 300 against 80", 1, 1, 1, 0.27f, seeds: 400);
        TimedFight("duel, dagger against sword", 1, 1, 0.4f, 0.4f, 0.45f, seeds: 400);
        TimedFight("duel, sword against spear", 1, 1, 0.4f, 0.4f, 1.01f, 1.9f, seeds: 400);
        foreach (float skill in new[] { 1f, 0.4f }) foreach (int many in new[] { 2, 3, 6 }) TimedFight($"skill {skill * 300:0} against {many} of skill 80", 1, many, skill, 0.27f, seeds: 400);
        Choices.OneBurstAtATime = Choices.OneStriker = false;
        foreach (int many in new[] { 2, 3, 6 }) TimedFight($"the same, 300 against {many}, two may strike", 1, many, 1, 0.27f, seeds: 400);
        Choices.OneBurstAtATime = Choices.OneStriker = true;
        TimedFight("skill 300 against 3, four hits to a kill", 1, 3, 1, 0.27f, seeds: 400, set: x => { x.HarmLeast = 0.2f; x.HarmMost = 0.4f; });
        TimedFight("skill 300 in good armour against 3", 1, 3, 1, 0.27f, seeds: 400, set: x => x.Armoured = 0.5f);
        TimedFight("skill 300 in good armour against 6", 1, 6, 1, 0.27f, seeds: 400, set: x => x.Armoured = 0.5f);
        foreach (bool front in new[] { true, false })
        {
            Choices.KeepsInFront = front;
            foreach (int many in new[] { 2, 3, 6 }) TimedFight($"300, {many} all round him{(front ? "" : ", not kept in front")}", 1, many, 1, 0.27f, seeds: 800, around: true);
            if (!front) foreach (int many in new[] { 2, 3, 6 }) TimedFight($"300, {many} from in front, not kept there", 1, many, 1, 0.27f, seeds: 800);
        }
        Choices.KeepsInFront = true;
        TimedFight("5 against 5", 5, 5, 0.4f, 0.4f, seeds: 100);
        TimedFight("20 against 20", 20, 20, 0.4f, 0.4f, seeds: 100);
    }

    static void TimedWhy()
    {
        void Line(string how, Action<CrowdSim> set)
        {
            float W(int a, int b, float x, float y, float l = 1.01f, float m = 1.01f) => TimedFight("", a, b, x, y, l, m, 300, false, true, set).Wins;
            var e = TimedFight("", 1, 1, .4f, .4f, 1.01f, 1.01f, 300, false, true, set);
            Console.WriteLine($"-- {how,-26}: even {e.Wins:P0} {e.Lasts:0}s {e.PerMan:0.0}/min kill {e.ToKill:0.0}; dagger v sword {W(1, 1, .5f, .5f, .45f):P0}; sword v spear {W(1, 1, .5f, .5f, 1.01f, 1.9f):P0}; 300 v2 {W(1, 2, 1, .27f):P0} v3 {W(1, 3, 1, .27f):P0} v6 {W(1, 6, 1, .27f):P0}; 120 v2 {W(1, 2, .4f, .27f):P0}");
        }
        Line("now, back at 1.0 m/s", x => { }); Line("back at 1.4 m/s", x => x.Backs = 1.4f); Line("back at 1.8 m/s", x => x.Backs = 1.8f); Line("back at 2.4 m/s", x => x.Backs = 9);
        Line("not told of the shaken part", x => x.Told = false); Line("shaken taken as open", x => x.TakenAsOpen = true);
        Line("stays when a blow comes", x => x.Stays = true);
        Choices.KeepsInFront = false; Line("not kept in front", x => { }); Choices.KeepsInFront = true;
        Line("feet stop in a blow", x => x.Follows = 0); Line("feet at 2.4 m/s", x => x.Follows = 2.4f);
        Line("no close quarters", x => x.CloseRules = false); Line("full force up close", x => x.BitesLess = false); Line("none of the two", x => x.BitesLess = x.CloseRules = false); Line("blocks behind his back", x => x.NeedsEyes = false);
    }

    /// <summary>What makes skill count. Only with "-- skill", it checks nothing.</summary>
    static void SkillWhy()
    {
        void Line(string how, Action<CrowdSim> set)
        {
            string W(float x, int many) { var f = TimedFight("", 1, many, x, 0.27f, seeds: 300, tell: false, set: set); return $"{f.Wins:P0} {f.Lasts:0}s {f.PerMan:0.0}/min"; }
            Console.WriteLine($"-- {how,-34}: 100 v 80 {W(1 / 3f, 1)}; 200 v 80 {W(2 / 3f, 1)}; 300 v 80 {W(1, 1)}; 300 v 2 {W(1, 2)}; 300 v 3 {W(1, 3)}");
        }
        Line("as it is", x => { }); Line("nobody steps out of a blow", x => x.Stays = true); Line("no initiative", x => x.BlockStops = 0); Line("not used", x => x.KnowsLead = false);
    }

    static readonly System.Collections.Generic.List<CrowdSim> Sims = new System.Collections.Generic.List<CrowdSim>();

    static void TimedTests()
    {
        Console.WriteLine("49. Timed blocks and lethal blows");
        Facing Sword(float gap, float his = 1.01f, float own = 1.01f) => new Facing { Gap = gap, OwnLength = own, HisLength = his, Skill = 0.4f, HisSkill = 0.4f, Fitness = 1, Timed = true };
        Surroundings At(float gap, Func<Surroundings, Surroundings> with = null) { var s = new Surroundings { HeFights = true, FriendAheadM = 99, FriendBehindM = 99, SideMen = 5, Foe = 7, Role = OpponentRole.Main, Man = Sword(gap) }; return with == null ? s : with(s); }

        Facing old = Sword(1.5f, 1.9f), timed = old; old.Timed = false;
        Check(Distance.Caution(timed) < Distance.Caution(old), "timed: against a longer weapon he goes in sooner, for blocks fail up close for both");
        Check(Distance.IsInside(Sword(1.35f, 1.9f)) && !Distance.IsInside(Sword(1.35f)) && !Distance.IsInside(Sword(1.5f, 1.9f)) && Distance.Goal(Sword(2, 1.01f, 0.45f)) <= Tuning.CloseFull, "timed: only the shorter weapon stays close in, and a dagger goes where blocks fail");
        Check(Distance.Choose(Sword(1.35f, 0.45f), 0) == Step.MakeRoom, "timed: the longer weapon makes room again before blocks fail");

        Surroundings Held(Surroundings s) { s.Him.GuardHeld = 5; s.Him.GuardWear = 0.9f; s.Him.BlowWear = 0.3f; return s; }
        Footing Meets(Func<Surroundings, Surroundings> with, out Engagement e) { e = new Engagement(); return e.Next(At(1.9f, with), 0.25f); }
        Meets(Held, out Engagement bare); Meets(s => { s = Held(s); s.Him.Shield = true; return s; }, out Engagement shield);
        Meets(s => { s = Held(s); s.Man.Timed = false; return s; }, out Engagement before);
        Check(!bare.Bursting && shield.Bursting && before.Bursting, "timed: a guard is worth hammering only behind a shield; with an older Combat every guard is");

        Surroundings Strikes(Surroundings s) { s.Him.Strikes = true; return s; }
        Check(Meets(Strikes, out Engagement away) == Footing.Back && away.Why == Cause.Evades && away.Guarding == Guarding.DefendFirst, "timed: a blow that is coming he steps out of");
        Check(Meets(s => { s = Strikes(s); s.FriendBehindM = 0.3f; return s; }, out Engagement stuck) != Footing.Back && stuck.Why != Cause.Evades, "but not into a friend behind him");
        Check(Meets(s => { s = Strikes(s); s.Man.Timed = false; return s; }, out Engagement older) != Footing.Back || older.Why != Cause.Evades, "and not with an older Combat");

        Surroundings Second(Surroundings s) { s.OtherBursts = true; s.OthersGoing = 1; s.Others = 1; s.Him.OpenSeconds = 0.9f; return s; }
        var second = new Engagement(); second.Next(At(2.1f, s => { s = Second(s); s.Him.OpenSeconds = 0; return s; }), 0.25f);
        bool waits = !second.Bursting && second.Guarding == Guarding.DefendFirst; second.Next(At(1.7f, Second), 0.25f); bool goes = second.Bursting;
        second.Next(At(1.5f, s => { s = Second(s); s.Struck = true; return s; }), 0.25f);
        Check(waits && goes && second.Finished == 1, "timed: the second man keeps off, takes a clear opening, and only with one blow");
        var third = new Engagement(); third.Next(At(2.1f, s => { s = Second(s); s.OthersGoing = 2; s.Him.OpenSeconds = 0; return s; }), 0.25f); third.Next(At(1.7f, s => { s = Second(s); s.OthersGoing = 2; return s; }), 0.25f);
        Check(!third.Bursting, "and not when two are at him already");

        Steering.Aside(0, 1, 0, -1, out float faces, out _); Steering.Aside(0, 1, 0, 1, out float back, out _); Steering.Aside(0, 1, 1, 0, out float right, out int way); Steering.Aside(0, 1, -1, 0, out _, out int other);
        Check(faces < 1 && back > 179 && Math.Abs(right - 90) < 1 && way == 1 && other == -1, "where a man is, seen by his enemy, and which way round leads to his front");
        float x = 0, y = 1; Steering.Apply(Footing.AroundRight, ref x, ref y, 0, 1); float x2 = 0, y2 = 1; Steering.Apply(Footing.AroundLeft, ref x2, ref y2, 0, 1);
        Check(x > 0.8f && x2 < -0.8f && Math.Abs(y) < 0.01f && Math.Abs(y2) < 0.01f, "round him goes sideways and no nearer");
        Surroundings Behind(Surroundings s) { s.Man.Gap = 2.4f; s.Others = 1; s.Him.TurnedAway = true; s.Him.Aside = 150; s.Him.FrontIs = -1; return s; }
        Check(Meets(Behind, out Engagement round) == Footing.AroundLeft && !round.Bursting && round.Why == Cause.GoesRound && round.Guarding == Guarding.DefendFirst, "timed: several on one: nobody sets off from behind him, he goes round to his front");
        Check(new Func<Surroundings, Surroundings>[] { s => { s.Others = 0; return s; }, s => { s.HisHelpers = 1; return s; }, s => { s.SideMen = 200; return s; }, s => { s.HasPlace = s.Tight = true; s.Man.Friends = 1; return s; }, s => { s.Man.Timed = false; return s; } }
            .All(but => { Meets(s => but(Behind(s)), out Engagement e); return e.Why != Cause.GoesRound; }), "but not alone, when that man has friends, on big sides, in close order, or with an older Combat");
        Check(Meets(s => { s.Man.Gap = 1.5f; s.Him.OpenSeconds = 1; return s; }, out _) == Footing.Stand, "timed: at striking distance he doesn't walk on into close quarters");

        Surroundings Goes(Surroundings s) { s.Man.Gap = 2.4f; s.Man.OwnStep = 1; s.Him.OpenSeconds = 2; return s; }
        Meets(Goes, out Engagement equal); Meets(s => { s = Goes(s); s.Man.HisLength = 1.9f; return s; }, out Engagement shorter);
        Check(equal.Why == Cause.SetToStrike && shorter.Why == Cause.SteppingIn, "timed: with the shorter weapon he walks in and doesn't linger in the longer one's reach");

        var failed = new FailedBlock(); var first = failed.Read(1.7f, 0.05f, 10); var later = failed.Read(1.2f, 0.55f, 10.5f); var last = failed.Read(0.5f, 1.25f, 11.2f); var over = failed.Read(0, 1.8f, 11.75f); var swings = failed.Read(0.6f, 2, 12);
        bool Is((float, float) got, float open, float shaken) => Math.Abs(got.Item1 - open) < 0.01f && Math.Abs(got.Item2 - shaken) < 0.01f;
        Check(Is(first, 0.95f, 0.75f) && Is(later, 0.45f, 0.75f) && Is(last, 0, 0.5f) && Is(over, 0, 0) && Is(swings, 0.6f, 0), "a failed block: open first, then only shaken, and the next opening counts in full again");
        Check(Is(new FailedBlock().Read(1.1f, 0.05f, 10), 1.1f, 0) && Is(new FailedBlock().Read(1.7f, 5, 10), 1.7f, 0), "a broken guard and a long miss of his own are open to the end");
        Check(Distance.Opening(Sword(1.5f), new Exposure { OpenSeconds = 0.3f, ShakenSeconds = 0.75f }) == 1 && Distance.Opening(Sword(1.5f), new Exposure { ShakenSeconds = 0.5f }) == Tuning.OpenShaken && Distance.Opening(Sword(4.5f), new Exposure { ShakenSeconds = 0.5f }) < Tuning.OpenShaken, "the shaken part is a weaker opening, and none from far out");
        var late = new Engagement(); late.Next(At(2.1f, s => { s = Second(s); s.Him.OpenSeconds = 0; return s; }), 0.25f); late.Next(At(1.7f, s => { s = Second(s); s.Him.OpenSeconds = 0; s.Him.ShakenSeconds = 0.7f; return s; }), 0.25f);
        Check(!late.Bursting, "the second man's one blow is for the open part only");

        Surroundings Lies(Surroundings s) { s.Him.Down = true; s.Man.OwnStep = 0.8f; return s; }
        Footing to = Meets(Lies, out Engagement main);
        Check(to == Footing.In && main.Bursting && main.Guarding == Guarding.DefendFirst, "a man on the ground: his opponent walks in at once, and doesn't swing from where only a standing man is in reach");
        bool strikes = main.Next(At(1.3f, Lies), 0.25f) == Footing.Stand && main.Guarding == Guarding.Attack; main.Next(At(1.3f, s => { s = Lies(s); s.Struck = true; return s; }), 0.25f); main.Next(At(1.3f, s => { s = Lies(s); s.Struck = true; return s; }), 0.25f); main.Next(At(1.3f, s => { s = Lies(s); s.Struck = true; return s; }), 0.25f); main.Next(At(1.3f, s => { s = Lies(s); s.Struck = true; return s; }), 0.25f);
        Check(strikes && main.Bursting && main.Guarding == Guarding.Attack, "and strikes from near, for as long as he lies there and has the breath");
        Meets(s => { s = Lies(s); s.SideBlow = true; return s; }, out Engagement sideways); Meets(s => { s = Lies(s); s.Man.Winded = 1; s.Man.GoodBlows = 0; return s; }, out Engagement spent); Meets(s => { s = Lies(s); s.Others = 2; s.OthersGoing = 2; return s; }, out Engagement full);
        Check(!sideways.Bursting && !spent.Bursting && !full.Bursting, "but not while someone else strikes at him, without breath, or as a third");
        Surroundings Joins(Surroundings s) { s = Lies(s); s.Role = OpponentRole.Helper; s.Others = 3; s.OthersGoing = 1; s.OtherBursts = s.MainReady = true; return s; }
        Meets(Joins, out Engagement helper); bool joined = helper.Bursting; helper.Next(At(1.3f, s => { s = Joins(s); s.Struck = true; return s; }), 0.25f); helper.Next(At(1.9f, Joins), 2f); bool again = helper.Bursting; helper.Next(At(2.6f, s => { s = Joins(s); s.Him.Down = false; return s; }), 2f); helper.Next(At(1.9f, Joins), 0.25f);
        Meets(s => { s = Joins(s); s.OthersGoing = 2; return s; }, out Engagement third2); Meets(s => { s = Joins(s); s.OthersGoing = 0; return s; }, out Engagement early); Meets(s => { s = Joins(s); s.Threatened = true; return s; }, out Engagement minds);
        Check(joined && !again && helper.Bursting, "a helper joins with one blow, and once more when that man falls again");
        Check(!third2.Bursting && !early.Bursting && !minds.Bursting, "but never as a third, not before the man's own opponent, and not with another enemy after him");
        Meets(s => { s = Joins(s); s.OthersGoing = 0; s.MainGap = 3; return s; }, out Engagement nearer); Meets(s => { s = Joins(s); s.Him.DownLeft = 0.1f; s.Man.Gap = 3.2f; return s; }, out Engagement late2);
        Check(nearer.Bursting && !late2.Bursting, "whoever is clearly nearer goes first, and nobody comes too late");
        Meets(s => { s = Lies(s); s.Man.Winded = 0.63f; return s; }, out Engagement tired); Meets(s => { s.Man.Winded = 0.63f; s.Him.OpenSeconds = 0; return s; }, out Engagement calm);
        Check(tired.Bursting && !calm.Bursting, "with 37% of his breath he goes at a man on the ground, though he would save it otherwise");
        Lying soon = Lying.Told(true, 0.5f, false, false), rises = Lying.Told(true, 0.5f, true, false), helpless = Lying.Told(true, 9, false, true);
        Check(Math.Abs(soon.Left.Value - 0.5f - Tuning.RisesSeconds) < 0.01f && rises.Down && rises.Left == 0.5f && helpless.Down && helpless.Helpless && helpless.Left == null && !Lying.Told(false, 3, false, false).Down && Lying.Only(true).Left == null, "seconds on the ground: getting up comes on top, a man who rises has only what is left, a helpless one has no end");
        Footing Lain(float gap, float? left, bool no, out Engagement e) { Footing f = Meets(s => { s = Lies(s); s.Man.Gap = gap; s.Him.DownLeft = left; s.Him.Helpless = no; return s; }, out e); return f; }
        Lain(3.2f, 0.7f, false, out Engagement tooLate); Lain(3.2f, 2, false, out Engagement hurries); Lain(3.2f, null, true, out Engagement noHurry); Lain(1.3f, 0.6f, false, out Engagement rising); Lain(1.3f, 0.3f, false, out Engagement nearlyUp);
        Check(!tooLate.Bursting && hurries.Bursting && rising.Bursting && !nearlyUp.Bursting, "his opponent goes only when the blow comes down before that man can answer, also while he gets up");
        Check(hurries.Pace == Pace.Run && noHurry.Bursting && noHurry.Pace == Pace.CombatWalk, "he runs to a man who will be up again, and walks to a helpless one");
        hurries.Next(At(3f, s => { s = Lies(s); s.Him.DownLeft = 0.4f; return s; }), 0.25f);
        Check(!hurries.Bursting, "on the way he gives it up when that man will be up first");
        var blow = new DownBlow(); blow.LetsGo(7); bool passes = blow.GotThrough(3, true), kills = blow.GotThrough(7, true), twice = blow.GotThrough(7, true); blow.LetsGo(7); bool blocked = blow.GotThrough(7, false); blow.LetsGo(7); blow.LetsGo(-1); bool upright = blow.GotThrough(7, true);
        Check(!passes && kills && !twice && !blocked && !upright, "a blow at a man on the ground counts once, whether or not he is still there when we hear of it");
        Facing Swings(float skill, float length = 1, float heavy = 0, float winded = 0) => new Facing { Timed = true, Skill = skill, OwnLength = length, Heavy = heavy, Winded = winded };
        bool Near(float is1, float wants) => Math.Abs(is1 - wants) < 0.02f;
        Check(Near(SwingTimes.Draws(Swings(0)), 0.41f) && Near(SwingTimes.Draws(Swings(1 / 3f)), 0.34f) && Near(SwingTimes.Draws(Swings(1)), 0.24f) && Near(SwingTimes.Lands(Swings(0)), 0.69f) && Near(SwingTimes.Lands(Swings(2 / 3f)), 0.53f) && Near(SwingTimes.Lands(Swings(1)), 0.5f) && Near(SwingTimes.Lands(Swings(0, 1, 0, 1)), 0.87f), "the times of a sword are Combat's, by skill and breath");
        Check(Near(SwingTimes.Draws(Swings(0, 1.2f, 1)), 0.54f) && Near(SwingTimes.Lands(Swings(1, 1.2f, 1)), 0.53f) && Near(SwingTimes.Recovers(Swings(0, 1.2f, 1), true), 0.92f) && Near(SwingTimes.Recovers(Swings(1), true), 0.41f) && Near(SwingTimes.Recovers(Swings(0)), 0.25f) && Near(SwingTimes.Lands(Swings(0, 0.45f)), 0.52f), "and those of a great axe and a dagger");
        int Row(float skill, float spent = 0, float breath = 1) { var f = Swings(skill, 1, 0, 1 - breath); f.Exhaustion = spent; f.GoodBlows = Burst.Safe(breath, 0.17f, 0.085f); return Burst.Blows(f, default); }
        Check(Row(0) == 2 && Row(1 / 3f) == 3 && Row(2 / 3f) == 4 && Row(1) == 4 && Row(1, 0, 0.7f) == 3 && Row(1, 1) == 2 && Row(0, 0, 0.3f) == 1, "blows in a turn: 2 without skill, one more for each hundred, as far as breath and stamina go");
        int Lands3(int wastedAt) { var e = new Engagement(); Surroundings Master(Surroundings s) { s.Man.Skill = 1; s.Him.OpenSeconds = 1; return s; } for (int i = 0; i < 40 && !e.Bursting; i++) e.Next(At(1.6f, Master), 0.25f); int n = 0; while (e.Bursting && n < 9) { n++; e.Next(At(1.6f, s => { s = Master(s); s.Him.OpenSeconds = 0; s.Struck = true; s.Wasted = n == wastedAt; return s; }), 0.25f); } return n; }
        Check(Lands3(0) > 3 && Lands3(1) == 2 && Lands3(2) == 2 && Lands3(3) == 3, "a master goes on while his blows get through, and a miss or a block ends it after two");
        var raw1 = Swings(0); raw1.GoodBlows = 5; Check(Burst.Blows(raw1, new Exposure { GuardHeld = 3, GuardWear = 0.1f, BlowWear = 0.3f }) == 3 && Burst.Blows(raw1, new Exposure { GuardHeld = 3, GuardWear = 0.1f, BlowWear = 0.2f }) == 2, "one more than he links only when that is sure to break the guard");
        Facing Race(float gap, float his) { var f = Swings(0.3f); f.Gap = gap; f.HisLength = 1; f.HisSkill = his; return f; }
        Check(Distance.ComesFirst(Race(1.5f, 0.3f), 0.1f) && !Distance.ComesFirst(Race(3.2f, 0.3f), 0.5f) && !Distance.ComesFirst(Race(1.5f, 1), 0.05f), "with the initiative he strikes when his blow lands before the other's can, and a slower man needs more of it");
        Facing Axe(float gap) { var f = Sword(gap, 1.01f, 0.81f); f.Headed = true; return f; }
        var lying = Axe(2); lying.HeLies = true; var inside = Axe(2); inside.HisLength = 1.9f; var stepped = Sword(2); stepped.StepEndsM = 1.6f;
        var leaps = lying; leaps.StepM = 0.8f; var spear = Sword(2, 1.01f, 1.9f); spear.HeLies = true;
        Check(Math.Abs(Distance.Goal(lying) - 1.11f) < 0.01f && Math.Abs(Distance.Goal(spear) - 2.12f) < 0.02f, "at a man on the ground an axe goes as near as bodies allow, a spear stays out, both where Combat's step to him ends");
        Check(Math.Abs(Distance.Reach(lying) - 1.31f) < 0.01f && Math.Abs(Distance.Reach(leaps) - 1.91f) < 0.01f, "and he may begin his blow a step farther out");
        Check(Distance.Goal(Axe(2)) >= 1.4f && Distance.Goal(inside) >= 1.4f && Distance.Goal(Sword(2, 1.01f, 0.45f)) <= 1.2f && Distance.Goal(stepped) == 1.6f, "an axe strikes from where its head bites, also inside a spear; a dagger goes closer; nobody walks on after Combat's step");
        main.Fell(); Check(!main.Bursting && !main.Going, "whoever falls himself has lost his turn");
        Check(Distance.OnGround(0.81f) < Distance.Reach(0.81f) && Distance.OnGround(1.9f) > 2, "lying down costs reach, a spear less of it");

        Guarding Keep(Guarding next, Guarding last, bool draws, bool same = true, bool fresh = false, bool comes = false) => Burst.Keeps(next, last, draws, same, fresh, comes);
        Check(Keep(Guarding.DefendFirst, Guarding.Attack, true) == Guarding.Attack && Keep(Guarding.None, Guarding.Attack, true) == Guarding.Attack && Keep(Guarding.DefendFirst, Guarding.Threaten, true) == Guarding.Threaten && Keep(Guarding.DefendFirst, Guarding.Attack, true, comes: true) == Guarding.Attack, "a swing that has begun goes on when his turn ends, also when a blow comes at him");
        Check(Keep(Guarding.DefendFirst, Guarding.Attack, false, fresh: true) == Guarding.Attack && Keep(Guarding.DefendFirst, Guarding.Attack, false) == Guarding.DefendFirst && Keep(Guarding.DefendFirst, Guarding.Attack, false, fresh: true, comes: true) == Guarding.DefendFirst, "an order to attack stays for half a second, unless a blow comes before he has begun his own");
        Check(Keep(Guarding.DefendFirst, Guarding.Attack, true, false, true) == Guarding.DefendFirst && Keep(Guarding.Attack, Guarding.DefendFirst, true) == Guarding.Attack && Keep(Guarding.Attack, Guarding.DefendFirst, false, fresh: true) == Guarding.Attack, "but not against the wrong man, and the order to attack comes at once");

        Engagement Tired() { var e = new Engagement(); for (int i = 0; i < 30; i++) e.Next(At(2.1f, s => { s.Man.Winded = 0.75f; s.Man.GoodBlows = 0; return s; }), 0.25f); return e; }
        Surroundings Blocked(Surroundings s, float lead, float winded = 0.75f) { s.Lead = lead; s.Man.Winded = winded; if (winded > 0.5f) s.Man.GoodBlows = 0; return s; }
        Engagement answers = Tired(), empty = Tired(), nobody = Tired(), side = Tired(), late3 = Tired(), third3 = Tired(); bool rested = answers.Bursting;
        answers.Next(At(1.5f, s => Blocked(s, 0.6f)), 0.25f); empty.Next(At(1.5f, s => Blocked(s, 0.6f, 0.9f)), 0.25f); nobody.Next(At(1.5f, s => Blocked(s, 0)), 0.25f); side.Next(At(1.5f, s => { s = Blocked(s, 0.6f); s.SideBlow = true; return s; }), 0.25f); late3.Next(At(4, s => Blocked(s, 0.3f)), 0.25f); third3.Next(At(1.5f, s => { s = Blocked(s, 0.6f); s.Others = s.OthersGoing = 2; return s; }), 0.25f);
        Check(!rested && answers.Bursting && answers.Guarding == Guarding.Attack && !nobody.Bursting, "after his block in good time he strikes at once, though he was resting; without word of it nothing changes");
        Check(!empty.Bursting && !side.Bursting && !late3.Bursting && !third3.Bursting, "but not without the breath for one blow, while someone else strikes at him, when he can't be there in time, or as a third");
        answers.Next(At(1.5f, s => { s = Blocked(s, 0.1f); s.Struck = true; return s; }), 0.25f); bool one = !answers.Bursting; answers.Next(At(1.5f, s => Blocked(s, 0.1f)), 0.25f);
        Check(one && !answers.Bursting, "with little breath it is one blow, and one answer for each block");
        Meets(s => { s = Second(s); s.Lead = 0.6f; return s; }, out Engagement turnless); Check(turnless.Bursting, "also when it was a friend's turn");
        var stopped = new Engagement(); for (int i = 0; i < 40 && !stopped.Bursting; i++) stopped.Next(At(1.6f, s => { s.Him.OpenSeconds = 1; return s; }), 0.25f); bool was = stopped.Bursting;
        Footing gives = stopped.Next(At(1.6f, s => { s.Lead = -0.6f; return s; }), 0.25f); bool guards = stopped.Guarding == Guarding.DefendFirst; stopped.Next(At(1.6f, s => { s.Lead = -0.35f; s.Him.OpenSeconds = 1; s.FriendBehindM = 0.5f; return s; }), 0.25f);
        Check(was && gives == Footing.Back && guards && !stopped.Bursting && stopped.Guarding == Guarding.DefendFirst, "whose blow was stopped in good time ends his turn, guards and gives ground, and doesn't start again while he can't strike");

        (int Fell, int Hit, int Most, float Over, float Lasts) Down(int a, int b, bool knows) { int fell = 0, hit = 0, most = 0; float over = 0, lasts = 0; TimedFight("", a, b, 0.4f, 0.4f, seeds: 40, tell: false, set: x => { x.Falls = 0.5f; x.KnowsDown = knows; x.HarmLeast = 0.1f; x.HarmMost = 0.3f; Sims.Add(x); }); foreach (var x in Sims) { fell += x.Fallen; hit += x.HitDown; most = Math.Max(most, x.AtDownMost); over += x.OverTwoAtDown; lasts += x.Time / 40; } Sims.Clear(); return (fell, hit, most, over, lasts); }
        foreach (var (a, b) in new[] { (1, 1), (5, 5), (1, 5) })
        {
            var knows = Down(a, b, true); var blind = Down(a, b, false);
            Console.WriteLine($"      {a} against {b}, men thrown down: {knows.Hit / (float)knows.Fell:0.00} blows get through to each on the ground, {blind.Hit / (float)blind.Fell:0.00} when nobody knows he is down; most at one {knows.Most}, more than two for {knows.Over:0.0} s");
            Check(knows.Hit / (float)knows.Fell > 1.3f * blind.Hit / blind.Fell && knows.Most <= 2, $"{a} against {b}: a man on the ground is in more danger, and never more than two are at him");
        }

        (int Chain, int Chains, float Lasts, int Ends, float PerMan) Lead(int a, int b, float skill, Action<CrowdSim> set) { int most = 0, many = 0; var f = TimedFight("", a, b, skill, skill, seeds: a > 1 ? 20 : 100, tell: false, set: x => { set(x); Sims.Add(x); }); foreach (var x in Sims) { most = Math.Max(most, x.ChainMost); many += x.Chains; } Sims.Clear(); return (most, many, f.Lasts, f.Ends, f.PerMan); }
        foreach (var (a, skill) in new[] { (1, 0.4f), (1, 1f), (5, 0.4f) })
            foreach (var (how, set) in new (string, Action<CrowdSim>)[] { ("nobody uses it", x => { x.BlockStops = 0; x.KnowsLead = false; }), ("after a parry", x => x.BlockStops = 0), ("after every block, not used", x => { x.KnowsLead = false; }), ("after every block", x => { }) })
            {
                var r = Lead(a, a, skill, set);
                Console.WriteLine($"      {a} against {a}, skill {skill * 300:0}, initiative {how,-27}: {r.Lasts:0} s, {r.PerMan:0.0} attacks a man and minute; blocks in a row at most {r.Chain}, three or more {r.Chains} times");
                Check(r.Ends == (a > 1 ? 20 : 100) && r.Lasts < 120 && r.PerMan > 3 && r.PerMan < 20 && r.Chain <= 8, $"{a} against {a}, skill {skill * 300:0}, initiative {how}: the fight ends, without a stand-off or an endless exchange");
            }

        var duel = TimedFight("duel, skill 120 each", 1, 1, 0.4f, 0.4f, tell: false);
        Check(duel.Ends == 100 && duel.Lasts > 10 && duel.Lasts < 60 && duel.PerMan < 15 && duel.Wins > 0.3f && duel.Wins < 0.7f, $"timed: an even duel ends, without a stare or a spam fest ({duel.Lasts:0} s, {duel.PerMan:0.0} attacks a man and minute)");
        float two = TimedFight("", 1, 2, 1, 0.27f, tell: false).Wins, six = TimedFight("", 1, 6, 1, 0.27f, tell: false).Wins, raw = TimedFight("", 1, 2, 0.4f, 0.27f, tell: false).Wins;
        Check(two > 0.2f && two < 0.7f && raw < two && six < 0.1f, $"timed: a master beats two raw men now and then ({two:P0}), an average man seldom ({raw:P0}), nobody six ({six:P0})");
        var group = TimedFight("", 5, 5, 0.4f, 0.4f, seeds: 20, tell: false);
        Check(group.Ends == 20 && group.Lasts > 15, $"timed: five against five end ({group.Lasts:0} s)");
    }
}
