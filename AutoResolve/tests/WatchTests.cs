using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulAutoResolve.Rules;

partial class Program
{
    sealed class Counted : IBlows
    {
        public int Asked; public Func<Troop, bool> Knows = _ => true;
        public Blows Of(Troop a, Troop b, bool shot) { Asked++; return Knows(a) ? new Blows(5, 0.3f, 0.1f, 0) : default; }
    }

    /// <summary>Answers a pair only when it has been asked before, and only so many pairs.</summary>
    sealed class Later : IBlows
    {
        public int Ready; private readonly List<(Troop, Troop, bool)> _asked = new List<(Troop, Troop, bool)>();
        public Blows Of(Troop a, Troop b, bool shot) { int i = _asked.IndexOf((a, b, shot)); if (i < 0) { _asked.Add((a, b, shot)); return default; } return i < Ready ? new Blows(3, 0.3f, 0.1f, 0) : default; }
    }

    static void Watching()
    {
        Console.WriteLine("Watching only (off)");
        var log = new List<string>(); int read = 0; var damage = new Counted();
        WatchedBattle Battle(BattleType type = BattleType.Field) { read++; return new WatchedBattle { Id = "b" + read, Type = type, Defender = Defender(Unit(Levy, 40), Unit(Bow, 20)), Attacker = Attacker(Unit(Sword, 50)), GameWinner = Who.Attacker, DefenderDead = 20, DefenderWounded = 5, AttackerDead = 8, AttackerWounded = 3 }; }
        var watch = new Watch(log.Add);
        watch.NewTick(); watch.Ended(() => Battle(), damage);
        Check(!Tuning.WatchBattles && read == 0 && damage.Asked == 0 && log.Count == 0, "off by default: it reads nothing, asks nothing, logs nothing");
        Tuning.WatchBattles = true;
        int usual = Tuning.WatchPairsPerTick; Tuning.WatchPairsPerTick = 1;
        try
        {
            watch.NewTick(); watch.Ended(() => Battle(), null);
            Check(log.Count == 1 && log[0].Contains("60 against 50") && log[0].Contains("game: Attacker won, dead 20 and 8, wounded 5 and 3") && log[0].Contains("figures: fallback"), "one line: " + log[0]);
            // Levy, bow and bow's shots on the sword, and the sword on both: five pairs, one a tick.
            var asked = new List<int>(); log.Clear();
            for (int i = 0; i < 6; i++) { watch.NewTick(); int before = damage.Asked; watch.Ended(() => Battle(), damage); asked.Add(damage.Asked - before); }
            Check(asked.SequenceEqual(new[] { 1, 1, 1, 1, 1, 0 }) && log.Take(4).All(l => l.EndsWith("fallback")) && log.Skip(4).All(l => l.EndsWith("Damage")), "Damage is asked for one new pair a tick; a battle uses its figures only once all pairs are known");
            var figures = new BattleFigures(); Tuning.WatchPairsPerTick = 100; figures.NewTick(); var holes = new Counted { Knows = t => t != Bow };
            Check(figures.For(Battle().Defender, Battle().Attacker, holes) == null && figures.For(Battle().Defender, Battle().Attacker, null) == null, "one pair missing: the fallback for the whole battle");
            holes.Knows = _ => true; IBlows full = figures.For(Battle().Defender, Battle().Attacker, holes); holes.Knows = _ => false;
            Check(full != null && full.Of(Bow, Sword, true).ToFell == 5 && figures.For(Battle().Defender, Battle().Attacker, holes) != null, "known later: Damage's for all of it, and they stay");
            // Like Damage: no at first, worked out in the background, yes when asked again.
            var later = new Later(); var slow = new Watch(log.Add); log.Clear();
            for (int i = 0; i < 3; i++) { slow.NewTick(); slow.Ended(() => Battle(), later); if (i == 0) later.Ready = 3; if (i == 1) later.Ready = 99; }
            Check(log[0].EndsWith("fallback") && log[1].EndsWith("fallback") && log[2].EndsWith("Damage") && log[0].Split("ours:")[1].Split(';')[0] != log[2].Split("ours:")[1].Split(';')[0], "no answer at first, some later, all in the end: fallback, fallback, then Damage's, each for a whole battle");
            var help = new BattlePlan(); help.Arrivals.Add(new Arrival { Who = Who.Defender, Round = 4, Men = Defender(Unit(Elite, 30)) }); var noElite = new Counted { Knows = t => t != Elite }; var both = new BattleFigures(); both.NewTick();
            Check(both.For(Battle().Defender, Battle().Attacker, noElite) != null && both.For(Battle().Defender, Battle().Attacker, noElite, help) == null, "reinforcements that Damage can't answer for yet: the fallback from the start, not halfway");
            Tuning.WatchPairsPerTick = 1;
            log.Clear(); foreach (BattleType t in new[] { BattleType.Siege, BattleType.Raid, BattleType.Sea }) watch.Ended(() => Battle(t), damage);
            Check(log.Count == 3 && log.All(l => l.Contains("skipped, not a field battle")), "sieges, raids and sea battles are noted as skipped");
            log.Clear(); watch.NewTick(); watch.Ended(() => Battle(), null); watch.Ended(() => Battle(), null);
            int now = log.Count; watch.NewTick(); int then = log.Count; watch.NewTick();
            Check(now == 1 && then == 2 && log.Count == 2 && log.All(l => l.Contains("ours:")), "one battle is worked out in a tick; the next waits for the next tick");
            log.Clear(); for (int i = 0; i < Tuning.WatchMostWaiting + 3; i++) watch.Ended(() => Battle(), null); bool full2 = log.Count(l => l.Contains("too many battles at once")) == 2;
            for (int i = 0; i < Tuning.WatchMostWaiting + 3; i++) watch.NewTick();
            Check(full2 && log.Count == Tuning.WatchMostWaiting + 3, "no more than so many wait; the others are noted as skipped");
            var kept = Battle(); string was = string.Join(",", kept.Defender.Groups.Concat(kept.Attacker.Groups).Select(g => g.Men + ":" + (g.Wounds == null))); watch.NewTick(); watch.Ended(() => kept, null); string first = log.Last(); watch.NewTick(); watch.Ended(() => kept, null);
            Check(log.Last() == first && was == string.Join(",", kept.Defender.Groups.Concat(kept.Attacker.Groups).Select(g => g.Men + ":" + (g.Wounds == null))), "the same battle gives the same line, and what was read stays as it was");
            var broken = new Watch(log.Add); log.Clear(); int tries = 0;
            for (int i = 0; i < 5; i++) { broken.NewTick(); broken.Ended(() => { tries++; throw new InvalidOperationException("no"); }, damage); }
            bool logBreaks = true; try { var mute = new Watch(_ => throw new InvalidOperationException()); mute.NewTick(); mute.Ended(() => Battle(), null); } catch (Exception) { logBreaks = false; }
            Check(log.Count == 1 && tries == 1 && logBreaks, "an error is logged once, then it stays silent; a log that fails does no harm either");
            Tuning.WatchMostBattles = 3; var few = new Watch(log.Add); log.Clear(); read = 0; for (int i = 0; i < 9; i++) { few.NewTick(); few.Ended(() => Battle(), null); }
            Check(read == 3 && log.Count == 4 && log[3].Contains("limit reached"), "no more than the limit is read and logged");
        }
        finally { Tuning.WatchBattles = false; Tuning.WatchPairsPerTick = usual; Tuning.WatchMostBattles = 500; }
        Connected();
    }

    /// <summary>Battles from start to end, as Game/BattleWatch.cs hands them over.</summary>
    static void Connected()
    {
        var log = new List<string>(); int read = 0;
        WatchedBattle Begin() { read++; return new WatchedBattle { Type = BattleType.Field, Plan = new BattlePlan(), Defender = Defender(Unit(Levy, 40), Unit(Bow, 20)), Attacker = Attacker(Unit(Sword, 50)) }; }
        void Finish(WatchedBattle b) { read++; b.GameWinner = Who.Attacker; b.DefenderDead = 20; b.AttackerDead = 8; }
        Arrival Help() { read++; return new Arrival { Who = Who.Defender, Round = 4, Men = Defender(Unit(Elite, 30)) }; }
        Troop Any() { read++; return Levy; }
        var damage = new Counted(); var off = new Watch(log.Add, damage);
        off.FirstQuestion(Any); WatchedBattle none = off.Started(Begin); off.Joined(none, Help); off.Ended(none, Finish); off.NewTick(); off.Try(() => read++);
        Check(none == null && read == 0 && damage.Asked == 0 && log.Count == 0 && !off.Open, "off: no step reads, asks or logs anything");
        Tuning.WatchBattles = true; int usual = Tuning.WatchPairsPerTick, tries = Tuning.WatchMostTries;
        try
        {
            var watch = new Watch(log.Add, damage); watch.FirstQuestion(Any);
            Check(damage.Asked == 1, "on: one early question while the campaign loads");
            WatchedBattle b = watch.Started(Begin); watch.NewTick(); int early = damage.Asked; watch.Joined(b, Help); watch.NewTick(); int joined = damage.Asked; watch.Ended(b, Finish);
            Check(early == 6 && joined == 8 && damage.Asked == 8 && log.Count == 1 && log[0].Contains("Field #1, 90 against 50") && log[0].EndsWith("Damage"), "a battle's pairs are asked for while it goes on, those of a party that joins too: " + log[0]);
            var slow = new Later { Ready = 0 }; var patient = new Watch(log.Add, slow); log.Clear(); b = patient.Started(Begin); for (int i = 0; i < 5; i++) patient.NewTick(); slow.Ready = 99; patient.NewTick(); patient.Ended(b, Finish);
            Check(log[0].EndsWith("Damage"), "Damage says 'not yet' for some ticks: its figures are there when the battle ends");
            Tuning.WatchMostTries = 3; var never = new Counted { Knows = _ => false }; var gives = new Watch(log.Add, never); gives.Started(Begin); for (int i = 0; i < 9; i++) gives.NewTick();
            Check(never.Asked == 15, "a pair that never gets an answer isn't asked for ever"); Tuning.WatchMostTries = tries;
            var unarmed = new Troop { Id = "unarmed", Arm = Arm.Shooter, Armour = 5, ShotDamage = 30 }; var some = new Counted { Knows = _ => true }; var bare = new Watch(log.Add, some); log.Clear();
            b = bare.Started(() => new WatchedBattle { Defender = Defender(Unit(unarmed, 30)), Attacker = Attacker(Unit(Sword, 20)) }); bare.NewTick(); bare.Ended(b, Finish);
            Check(some.Asked == 2 && log[0].EndsWith("Damage"), "a troop without a hand weapon isn't asked about, and doesn't spoil the battle's figures");

            // Loaded or left in the middle of a battle: each campaign has its own watch.
            log.Clear(); var first = new Watch(log.Add, new Counted()); WatchedBattle left = first.Started(Begin); first.Ended(first.Started(Begin), Finish); first.Ended(first.Started(Begin), Finish); int before = log.Count;
            var fresh = new Counted(); var second = new Watch(log.Add, fresh); second.NewTick(); second.NewTick();
            bool clean = log.Count == before && fresh.Asked == 0; second.Ended(null, Finish); WatchedBattle again = second.Started(Begin);
            Check(clean && log.Count == before + 1 && log.Last().Contains("skipped, under way before the watch began") && again.Id == "#1" && left.Id == "#1", "another campaign: nothing waits or is asked for from the last one, and a battle already under way is noted as skipped");
            read = 0; b = second.Started(() => new WatchedBattle { Type = BattleType.Siege }); second.Joined(b, Help); second.Ended(b, Finish);
            Check(read == 1 && log.Last().Contains("Siege") && log.Last().Contains("not a field battle"), "a siege needs no sides and isn't followed");
            b = second.Started(Begin); second.NewTick(); second.Ended(b, x => x.Skip = "the player fought it or left it"); Check(log.Last().EndsWith("the player fought it or left it"), "the reader's reason to skip is logged");

            // Errors in any step: one line, then silence, and nothing reaches the caller.
            int Breaks(Action<Watch> step) { log.Clear(); read = 0; var w = new Watch(log.Add, new Counted()); step(w); int was = log.Count; WatchedBattle x = w.Started(Begin); w.NewTick(); w.Ended(x, Finish); w.Ended(null, Finish); return was == 1 && log.Count == 1 && read == 0 ? 1 : 0; }
            WatchedBattle ready = Begin();
            Check(Breaks(w => w.FirstQuestion(() => throw new InvalidOperationException())) + Breaks(w => w.Started(() => throw new InvalidOperationException())) + Breaks(w => w.Joined(ready, () => throw new InvalidOperationException()))
                + Breaks(w => w.Ended(ready, _ => throw new InvalidOperationException())) + Breaks(w => w.Try(() => throw new InvalidOperationException())) == 5, "an error in any step is logged once, ends the watching and doesn't reach the game");
            var loud = new Watch(log.Add, new Broken { Kind = 0 }); log.Clear(); loud.FirstQuestion(Any); b = loud.Started(Begin); loud.NewTick(); loud.Ended(b, Finish);
            Check(log.Count == 1 && log[0].EndsWith("fallback"), "Damage throws: the fallback, and the watch goes on");
        }
        finally { Tuning.WatchMostTries = tries; Tuning.WatchBattles = false; Tuning.WatchPairsPerTick = usual; Tuning.WatchMostBattles = 500; }
    }
}
