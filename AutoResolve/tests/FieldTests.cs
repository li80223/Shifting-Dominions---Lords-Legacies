using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Overhaul.Contracts;
using OverhaulAutoResolve.Bridge;
using OverhaulAutoResolve.Rules;

/// <summary>Whole battles, fallbacks, shares for Units, strength, and what must hold for any battle.</summary>
partial class Program
{
    static readonly Troop Pike = new Troop { Id = "pike", Arm = Arm.Foot, Spear = true, Armour = 15, HandDamage = 40, Pierce = 1, Tier = 2 };
    static readonly Troop Elite = new Troop { Id = "elite", Arm = Arm.Foot, Shield = true, Armour = 45, HandDamage = 50, Tier = 5 };
    static readonly Troop RideBow = new Troop { Id = "ridebow", Arm = Arm.HorseShooter, Armour = 20, HandDamage = 30, ShotDamage = 45, Tier = 3 };
    static Troop[] Kinds => new[] { Levy, Sword, Mace, Bow, Lancer, Pike, Elite, RideBow };

    static string Print(BattleResult r) => $"{r.Winner} {r.Ending} {r.Rounds} " + string.Join(";", r.Groups.Select(g => $"{g.Id}:{g.Killed:R},{g.KnockedOut:R},{g.Wounded:R},{g.Standing:R},{g.Ran:R}"));
    static bool AddsUp(BattleResult r) => r.Groups.All(g => g.Killed >= 0 && g.KnockedOut >= 0 && g.Wounded >= 0 && g.Standing >= 0 && g.Ran >= 0 && g.Ran <= g.Standing + 1e-6 && Math.Abs(g.Before - g.Lost - g.Standing) < 1e-6 * Math.Max(1, g.Before));

    static Side Random(Random r, Who who, int most = 200)
    {
        var side = new Side { Who = who, Morale = r.Next(30, 90) };
        for (int i = r.Next(1, 5); i > 0; i--) side.Groups.Add(Unit(Kinds[r.Next(Kinds.Length)], r.Next(1, most), (float)r.NextDouble(), who + "" + i, "p" + r.Next(2)));
        return side;
    }
    static Side Copy(Side s, Who who, Func<Group, Group> change = null)
    {
        var c = new Side { Who = who, Morale = s.Morale, Advantage = s.Advantage, Surgeon = s.Surgeon };
        foreach (Group g in s.Groups) { var n = new Group { Id = g.Id, PartyId = g.PartyId, Troop = g.Troop, Men = g.Men, Training = g.Training }; c.Groups.Add(change == null ? n : change(n)); }
        return c;
    }
    /// <summary>1 = the defender lost nobody and the attacker everyone; -1 the other way round.</summary>
    static double Margin(BattleResult r) => r.LostShare(Who.Attacker) - r.LostShare(Who.Defender);

    static void WholeBattles()
    {
        Console.WriteLine("Whole battles");
        BattleResult even = FieldBattle.Fight(Defender(Unit(Levy, 100)), Attacker(Unit(Levy, 100)));
        Check(even.Winner == Who.Nobody || Math.Abs(Margin(even)) < 0.02 || even.Ending == Ending.GaveUp, $"100 levies a side: {even.Ending}, {even.Hours:0.0} hours, both lost {even.LostShare(Who.Defender):P0} and {even.LostShare(Who.Attacker):P0}");
        BattleResult rout = FieldBattle.Fight(Defender(Unit(Sword, 100, 0.6f)), Attacker(Unit(Levy, 100, 0.15f)));
        Check(rout.Winner == Who.Defender && rout.Ending == Ending.GaveUp && rout.Pursuit > 0 && rout.LostShare(Who.Attacker) < 1, $"levies break before good men: they lost {rout.LostShare(Who.Attacker):P0}, the others {rout.LostShare(Who.Defender):P0}, {rout.Hours:0.0} hours, {rout.Pursuit} rounds of pursuit");
        double chasedByHorse = FieldBattle.Fight(Defender(Unit(Lancer, 100, 0.6f)), Attacker(Unit(Levy, 100, 0.15f))).LostShare(Who.Attacker);
        Check(FieldBattle.Fight(Defender(Unit(Sword, 100)), Attacker(Unit(Sword, 100))).Rounds > even.Rounds, "armoured armies fight longer");
        BattleResult maces = FieldBattle.Fight(Defender(Unit(Mace, 100, 0.6f)), Attacker(Unit(Levy, 100, 0.2f)));
        Check(maces.Killed(Who.Attacker) == 0 && maces.KnockedOut(Who.Attacker) > 20, "maces knock out and kill nobody");
        Check(rout.Killed(Who.Attacker) > rout.Groups.Where(g => g.Who == Who.Attacker).Sum(g => g.Wounded), "swords kill more than they wound, as in the game");
        var ambush = new BattlePlan { Surprised = Who.Attacker, SurpriseRounds = 3, AttackerReady = 0.3f, MoraleLoss = 15 };
        Check(Margin(FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, 100)), null, ambush)) > 0.15, "an ambush decides an even fight");
        foreach (var (what, plan) in new[] { ("rounds of surprise", new BattlePlan { Surprised = Who.Attacker, SurpriseRounds = 3 }), ("men not ready, without surprise", new BattlePlan { AttackerReady = 0.3f, AttackerAllReady = 6, SkirmishRounds = 0 }), ("morale alone", new BattlePlan { Surprised = Who.Attacker, MoraleLoss = 15 }) })
            Check(Margin(FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, 100)), null, plan)) > 0.02, "so does each part of it: " + what);
        Check(Print(FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, 100)), null, new BattlePlan { Surprised = Who.Attacker })) == Print(FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, 100)))), "naming who was surprised does nothing without those numbers");
        BattleResult leaves = FieldBattle.Fight(Defender(Unit(Levy, 40)), Attacker(Unit(Sword, 200)), null, new BattlePlan { DefenderMayLeave = true });
        BattleResult stays = FieldBattle.Fight(Defender(Unit(Levy, 40)), Attacker(Unit(Sword, 200)));
        Check(leaves.Ending == Ending.LeftAfterSkirmish && leaves.LostShare(Who.Defender) < 0.6 * stays.LostShare(Who.Defender), $"a weak side that may leave after the skirmish does, and loses {leaves.LostShare(Who.Defender):P0} rather than {stays.LostShare(Who.Defender):P0}");
        var help = new BattlePlan(); help.Arrivals.Add(new Arrival { Who = Who.Defender, Round = 6, Men = Defender(Unit(Sword, 100, 0.5f, "late", "q")) });
        Check(FieldBattle.Fight(Defender(Unit(Sword, 60)), Attacker(Unit(Sword, 100))).Winner == Who.Attacker && FieldBattle.Fight(Defender(Unit(Sword, 60)), Attacker(Unit(Sword, 100)), null, help).Winner == Who.Defender, "help that arrives in time turns a battle");
        Check(FieldBattle.Fight(Defender(Unit(Bow, 100)), Attacker(Unit(Levy, 100)), null, new BattlePlan { SkirmishRounds = 6 }).LostShare(Who.Attacker) > 0 && Margin(FieldBattle.Fight(Defender(Unit(Bow, 100)), Attacker(Unit(Levy, 100)), null, new BattlePlan { Shooting = 0.3f })) < Margin(FieldBattle.Fight(Defender(Unit(Bow, 100)), Attacker(Unit(Levy, 100)))), "archers do worse in rain");
        Check(chasedByHorse > 0.3, $"levies chased by horse lose {chasedByHorse:P0}");
    }

    sealed class Broken : IBlows { public int Kind; public Blows Of(Troop a, Troop b, bool shot) => Kind == 0 ? throw new InvalidOperationException() : Kind == 1 ? default : Kind == 2 ? new Blows(float.NaN, 0.3f, 0, 0) : Kind == 3 ? new Blows(4, -1, 0, 0) : new Blows(4, 0.3f, 2, 0); }
    sealed class FakeBlows : ITroopBlows { public bool TryGet(string a, string b, bool shot, out TroopBlows x) { x = new TroopBlows(a == "levy" ? 2 : 0, 0.3f, 0, 0); return a != "bow"; } }
    sealed class FakeMap : IBattleSettings { public BattleSetting Says; public bool TryGet(string p, out BattleSetting s) { if (p == "bad") throw new InvalidOperationException(); s = p == "p" ? Says : default; return p == "p"; } }
    static BattlePlan Told(string party, BattleMemory memory = null, int before = 0, Who fleeing = Who.Nobody) => MapSettings.Plan(party, memory, out _, before, fleeing);

    class Same : IBlows { public Blows B; public Blows Of(Troop striker, Troop struck, bool shot) => B; }

    /// <summary>Damage counts every way of going down in one number since 0.20.1: no knock-out chance, and the share of all who fall that lives.</summary>
    static void OneFigure()
    {
        Console.WriteLine("Damage's figures since 0.20.1: hits until a man is out for any reason, and the share of them who live");
        const float lives = 0.57f; var now = new Same { B = new Blows(8.4f, 0.45f, 0f, lives) };
        Side D() => Defender(Unit(Sword, 60, 0.5f, "a"), Unit(Sword, 40, 0.2f, "b"), Unit(Bow, 20)); Side A() => Attacker(Unit(Mace, 80), Unit(Bow, 30));
        Side worn = D(); foreach (Group g in worn.Groups) g.Wounds = Enumerable.Repeat(1.0 / Tuning.WoundLevels, Tuning.WoundLevels).ToArray();
        Exchange e = BattleRules.Strike(A(), worn, new Situation(), now);
        Check(Enumerable.Range(0, 3).All(g => e.LossesOf(g) > 0 && Math.Abs(e.SparedOf(g) / e.LossesOf(g) - lives) < 1e-6), "a round: with no knock-out chance the same share of every unit's fallen lives, counted once");
        var plan = new HitPlan(A(), worn, e); bool told = plan.TryGet("p", "mace", "p", "sword", out float falls, out float spared);
        Check(told && falls > 0 && Math.Abs(spared - lives) < 1e-5, "the answer to the game's question whether he lives is that share");
        BattleResult r = FieldBattle.Fight(D(), A(), now); double lost = r.Lost(Who.Defender) + r.Lost(Who.Attacker), out_ = r.KnockedOut(Who.Defender) + r.KnockedOut(Who.Attacker);
        double dies = r.Groups.Sum(g => (g.Lost - g.KnockedOut) * (1 - FieldBattle.Survives(new[] { Sword, Mace, Bow }.First(t => t.Id == g.TroopId), 0)));
        Check(lost > 20 && Math.Abs(out_ / lost - lives) < 1e-6 && Math.Abs(r.Killed(Who.Defender) + r.Killed(Who.Attacker) - dies) < 1e-6, $"a whole battle: {out_ / lost:P0} of the fallen live for certain, and only the others meet the game's chance to die");
        string line = Watch.Line(new WatchedBattle(), 120, 110, r, true);
        Check(line.Contains(FormattableString.Invariant($"ours: {r.Winner} won, dead {r.Killed(Who.Defender):0} and {r.Killed(Who.Attacker):0}, wounded {r.Lost(Who.Defender) - r.Killed(Who.Defender):0} and {r.Lost(Who.Attacker) - r.Killed(Who.Attacker):0}")), "the log puts them with the wounded, not the dead");
        var some = new LossShares(); some.Add(worn, e); var none = new LossShares(); none.Add(worn, BattleRules.Strike(A(), worn, new Situation(), new Same { B = new Blows(8.4f, 0.45f, 0f, 1f) }));
        Check(some.LineLost("a") && Math.Abs(some.Of("a") + some.Of("b") - 1) < 1e-5 && !none.LineLost("a") && none.OfFallen("a") > 0, "loss shares count those who may die; where everyone lives nobody is lost, though men fell");
        double Win(float hits, float live) => Strength.Chance(Defender(Unit(Sword, 100)), Attacker(Unit(Mace, 100)), new ByStriker { Defenders = new Blows(hits, 0.45f, 0f, live), Others = new Blows(8.4f, 0.45f, 0f, 0f) });
        Check(Math.Abs(Win(8.4f, 0f) - 0.5) < 1e-6 && Win(8.4f, lives) == Win(8.4f, 0f) && Win(7f, 0f) > 0.5, "strength: a man knocked out is out of the battle like any other, so only the hits count");
        Check(Kinds.All(s => Kinds.All(v => new[] { false, true }.All(shot => { Blows b = Blows.Of(s, v, shot); return b.KnockOut == 0 && b.Spared == (shot ? 0 : s.Blunt); }))), "our fallback means the same: no knock-out chance, and the blunt share of all who fall lives");
        // Damage 0.20.0 and older: the men knocked out come on top of those ToFell counts, and Spared is only about the latter.
        Same Old(float spares) => new Same { B = new Blows(9.4f, 0.45f, 0.04f, spares) };
        Exchange old = BattleRules.Strike(A(), worn, new Situation(), Old(0.3f)), knocks = BattleRules.Strike(A(), worn, new Situation(), Old(0f));
        Check(Enumerable.Range(0, 3).All(g => { double all = old.LossesOf(g), k = knocks.SparedOf(g); return k > 0 && Math.Abs(all - knocks.LossesOf(g)) < 1e-9 && Math.Abs(old.SparedOf(g) - (k + 0.3f * (all - k))) < 1e-6; }), "an older Damage with a knock-out chance: those men live, and of the others the spared share, each counted once");
        BattleResult before = FieldBattle.Fight(D(), A(), Old(0.3f)), only = FieldBattle.Fight(D(), A(), Old(0f)); double fell = before.Lost(Who.Defender) + before.Lost(Who.Attacker), ko = only.KnockedOut(Who.Defender) + only.KnockedOut(Who.Attacker), lived = before.KnockedOut(Who.Defender) + before.KnockedOut(Who.Attacker);
        Check(ko > 0 && Math.Abs(lived - (ko + 0.3f * (fell - ko))) < 1e-5 && AddsUp(before), $"the same over a whole battle: {ko / fell:P0} knocked out, {lived / fell:P0} live for certain");
        Services.Register<ITroopBlows>(new OldAndNew());
        Blows was = DamageBlows.Find().Of(Mace, Sword, false), isNow = DamageBlows.Find().Of(Sword, Mace, false); Services.Unregister<ITroopBlows>();
        Check(was.KnockOut == 0.04f && was.Spared == 0.3f && isNow.KnockOut == 0 && isNow.Spared == lives && isNow.ToFell == 8.4f, "both kinds of figures pass through the contract unchanged");
        double Shot(float accuracy) { float was = Tuning.ShotAccuracy; Tuning.ShotAccuracy = accuracy; try { return BattleRules.Strike(Defender(Unit(Bow, 50)), worn, new Situation { Stage = Stage.Skirmish }, new Same { B = new Blows(1000f, 0f, 0f, 0f) }).Felled.Cast<double>().Sum(); } finally { Tuning.ShotAccuracy = was; } }
        Check(Tuning.ShotAccuracy == 1f && Shot(0) == 0 && Shot(1.5f) > 1.3 * Shot(1) && Shot(100) == Shot(1000), "one number changes how often shots hit; more than every shot can't");
    }
    class OldAndNew : ITroopBlows { public bool TryGet(string striker, string struck, bool shot, out TroopBlows b) { b = striker == "mace" ? new TroopBlows(9.4f, 0.45f, 0.04f, 0.3f) : new TroopBlows(8.4f, 0.45f, 0f, 0.57f); return true; } }
    class ByStriker : IBlows { public Blows Defenders, Others; public Blows Of(Troop striker, Troop struck, bool shot) => striker.Id == Sword.Id ? Defenders : Others; }

    static void Fallbacks()
    {
        Tuning.LongestHours = 24f; BattleResult parted = FieldBattle.Fight(Defender(Unit(Sword, 100)), Attacker(Unit(Sword, 100))), quick = FieldBattle.Fight(Defender(Unit(Sword, 100, 0.6f)), Attacker(Unit(Levy, 100, 0.15f))); Tuning.LongestHours = 0f;
        Check(parted.Winner == Who.Nobody && parted.Ending == Ending.TimeRanOut && parted.Hours == 24 && AddsUp(parted) && Print(quick) == Print(FieldBattle.Fight(Defender(Unit(Sword, 100, 0.6f)), Attacker(Unit(Levy, 100, 0.15f)))), $"the option of a limit: after a day two armoured armies part, {parted.LostShare(Who.Defender):P0} lost; shorter battles stay the same");
        Console.WriteLine("Fallbacks: a missing module, or nonsense from it");
        Side D() => Defender(Unit(Levy, 60), Unit(Bow, 30)); Side A() => Attacker(Unit(Sword, 50), Unit(Lancer, 20));
        string plain = Print(FieldBattle.Fight(D(), A()));
        for (int k = 0; k < 5; k++) Check(Print(FieldBattle.Fight(D(), A(), new Broken { Kind = k })) == plain, "Damage " + new[] { "throws", "answers nothing", "answers NaN", "answers a negative spread", "answers an impossible chance" }[k] + ": the game's armour rule");
        Check(Print(FieldBattle.Fight(D(), A(), DamageBlows.Find())) == plain && Print(FieldBattle.Fight(D(), A(), null, Told("p"))) == plain && !new PublishedShares().TryGet("u1", out _), "no contracts published: the same battle, and no shares");
        Services.Register<ITroopBlows>(new FakeBlows()); var map = new FakeMap { Says = new BattleSetting("b1", BattleGround.Forest, BattleStage.Main, Overhaul.Contracts.BattleSide.Attacker, 1f, 2, 12f, 0.9f, 0.4f, Overhaul.Contracts.BattleSide.None) }; Services.Register<IBattleSettings>(map);
        var mixed = new SafeBlows(DamageBlows.Find());
        Check(mixed.Of(Levy, Sword, false).ToFell == 2 && mixed.FellBack == 0 && mixed.Of(Bow, Sword, false).ToFell == Blows.Of(Bow, Sword, false).ToFell && mixed.Of(Sword, Levy, false).ToFell == Blows.Of(Sword, Levy, false).ToFell && mixed.FellBack == 2, "Damage answers for one pair only: the others fall back one by one");
        BattlePlan told = Told("p");
        Check(told.Ground == Ground.Forest && told.Surprised == Who.Attacker && told.SurpriseRounds == 2 && told.MoraleLoss == 12 && told.DefenderReady == 0.9f && told.AttackerReady == 0.4f && told.SkirmishRounds == 0, "Map's setting is read field by field");
        Check(new[] { "q", "bad", null }.All(p => { BattlePlan x = Told(p); return x.Ground == Ground.Open && x.DefenderReady == 1 && x.AttackerReady == 1 && x.Surprised == Who.Nobody && x.MoraleLoss == 0; }), "Map says nothing or throws: an ordinary battle, both sides fully ready");
        var memory = new BattleMemory(); MapSettings.Plan("p", memory, out string id); bool asked = Told("p", memory).MoraleLoss == 12; memory.Take(id);
        Check(asked && Told("p", memory, 5).MoraleLoss == 0 && Told("p", memory, 5).SurpriseRounds == 2, "morale is lost once per battle: not again at a later stage with the same id, and asking alone doesn't count");
        // Footmen don't fight in a skirmish, so a surprise that ran during one would change nothing.
        BattleResult Pikes(BattlePlan x) => FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, 100)), null, x);
        BattleSetting Ambush(BattleStage stage, bool works) => new BattleSetting("b5", BattleGround.Open, stage, works ? Overhaul.Contracts.BattleSide.Attacker : Overhaul.Contracts.BattleSide.None, works ? 1f : 0f, works ? 2 : 0, 0f, 1f, 1f, Overhaul.Contracts.BattleSide.None);
        map.Says = Ambush(BattleStage.Main, true); BattleResult works = Pikes(Told("p"));
        Check(works.Skirmish == 0 && works.LostShare(Who.Attacker) > works.LostShare(Who.Defender) + 0.02 && Print(Pikes(new BattlePlan { Surprised = Who.Attacker, SurpriseRounds = 2 })) == Print(Pikes(new BattlePlan())), "a surprise by Map starts in the main fight, without our skirmish, and its rounds count from there; behind a skirmish they would be lost");
        map.Says = Ambush(BattleStage.Skirmish, false); BattleResult fails = Pikes(Told("p"));
        Check(fails.Skirmish == Tuning.SkirmishRounds && Print(fails) == Print(Pikes(new BattlePlan())), "a failed ambush by Map opens with a skirmish and surprises nobody");
        // What the surprised attackers do in the first round, against the same without any surprise: men who aren't ready count once.
        double Struck(BattlePlan x)
        {
            Side at = Attacker(Unit(Pike, 100)), on = Defender(Unit(Pike, 100)); on.Groups[0].Wounds = Enumerable.Repeat(1.0 / Tuning.WoundLevels, Tuning.WoundLevels).ToArray();
            double Do(BattlePlan y) => BattleRules.Strike(at, on, new Situation { Ground = y.Ground, Surprised = y.Surprised, SurpriseRounds = y.SurpriseRounds, AttackerReady = BattleRules.ReadyIn(0, y.AttackerReady, y.Surprised == Who.Attacker, y.SurpriseRounds) }, new SafeBlows(null)).LossesOf(0);
            return Do(x) / Do(new BattlePlan { Ground = x.Ground });
        }
        BattleSetting Caught(float ready) => new BattleSetting("b4", BattleGround.Open, BattleStage.Main, Overhaul.Contracts.BattleSide.Attacker, 1f, 3, 0f, 1f, ready, Overhaul.Contracts.BattleSide.None);
        map.Says = Caught(0.5f); double half = Struck(Told("p")); map.Says = Caught(1f); double fully = Struck(Told("p")), other = Struck(new BattlePlan().Caught(Who.Attacker)), silent = Struck(Told("q"));
        Check(Math.Abs(half - 0.5) < 0.05 && Math.Abs(fully - 1) < 1e-9 && Math.Abs(other - Tuning.PlainSurpriseReady) < 0.05 && silent == 1, $"surprise weakens blows once: {half:0.00} with half ready by Map, {fully:0.00} with all ready, {other:0.00} by our own figure without Map's, {silent:0.00} when Map says nothing");
        // When all are ready, by Map's rule: with its round, without it (0), and with a side that is ready from the start (also 0).
        string Timed(int rounds, float ready, float all) { map.Says = new BattleSetting("b6", BattleGround.Open, BattleStage.Main, rounds > 0 ? Overhaul.Contracts.BattleSide.Attacker : Overhaul.Contracts.BattleSide.None, 1f, rounds, 0f, ready, ready, Overhaul.Contracts.BattleSide.None, all, all);
            BattlePlan x = Inputs.Clean(Told("p")); string Of(bool s, float share, float? until) => string.Join(" ", Enumerable.Range(0, 6).Select(r => BattleRules.ReadyIn(r, share, s, x.SurpriseRounds, until).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
            return Of(x.Surprised == Who.Attacker, x.AttackerReady, x.AttackerAllReady) + " | " + Of(false, x.DefenderReady, x.DefenderAllReady); }
        Check(Timed(3, 0.4f, 4.5f) == "0.40 0.40 0.40 0.64 0.88 1.00 | 0.40 0.53 0.67 0.80 0.93 1.00", "Map says when all are ready, in fractions of rounds: both sides follow its rule");
        Check(Timed(3, 0.4f, 0f) == "0.40 0.40 0.40 1.00 1.00 1.00 | 0.40 1.00 1.00 1.00 1.00 1.00", "Map doesn't know when (0): our own timing, not all ready at once");
        Check(Timed(3, 1f, 0f).Replace("1.00", "").Trim(' ', '|') == "" && Timed(0, 1f, 0f) == Timed(3, 1f, 0f), "all ready from the start (1 and 0): all ready in every round");
        map.Says = new BattleSetting("b2", (BattleGround)8, BattleStage.Main, (Overhaul.Contracts.BattleSide)5, 1f, -4, float.NaN, 0f, 7f, Overhaul.Contracts.BattleSide.None); told = Told("p");
        Check(told.Ground == Ground.Open && told.Surprised == Who.Nobody && told.SurpriseRounds == 0 && told.MoraleLoss == 0 && told.DefenderReady == 1 && told.AttackerReady == 1, "values out of range become ordinary ones");
        map.Says = new BattleSetting("b3", BattleGround.Open, BattleStage.Pursuit, Overhaul.Contracts.BattleSide.None, 0f, 0, 0f, 1f, 1f, Overhaul.Contracts.BattleSide.Defender); BattleResult chase = FieldBattle.Fight(D(), A(), null, Told("p"));
        Check(chase.Rounds == Tuning.PursuitRounds && chase.Lost(Who.Attacker) == 0 && chase.Lost(Who.Defender) > 0 && chase.Winner == Who.Attacker, "a pursuit stage: only the side that flees loses men");
        map.Says = new BattleSetting("b3", BattleGround.Open, BattleStage.Pursuit, Overhaul.Contracts.BattleSide.None, 0f, 0, 0f, 1f, 1f, Overhaul.Contracts.BattleSide.None);
        Check(Told("p", null, 0, Who.Attacker).Fleeing == Who.Attacker, "a pursuit where Map doesn't say who flees: the game says");
        string Ready(bool surprised, int rounds, float share, int? all) => string.Join(" ", Enumerable.Range(0, 7).Select(r => BattleRules.ReadyIn(r, share, surprised, rounds, all).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
        Check(Ready(true, 3, 0.4f, 6) == "0.40 0.40 0.40 0.55 0.70 0.85 1.00" && Ready(false, 3, 0.5f, 5) == "0.50 0.60 0.70 0.80 0.90 1.00 1.00", "unready men join evenly: a surprised side from the surprise's last round on, others from the start");
        Check(Ready(true, 3, 0.4f, null) == "0.40 0.40 0.40 1.00 1.00 1.00 1.00" && Ready(false, 0, 0.4f, null) == "0.40 1.00 1.00 1.00 1.00 1.00 1.00" && Ready(true, 3, 0.4f, -2) == Ready(true, 3, 0.4f, null), "nobody says when all are ready: when the surprise ends, or after one round without one");
        Check(Ready(true, 4, 0.4f, 2) == "0.40 0.40 1.00 1.00 1.00 1.00 1.00" && Ready(true, 4, 0.4f, 0).StartsWith("1.00 1.00") && Ready(true, 3, 0.4f, 2) == "0.40 0.40 1.00 1.00 1.00 1.00 1.00" && new[] { 0f, -1f, float.NaN, 1f, 7f, float.PositiveInfinity }.All(x => Ready(true, 3, x, 6).Replace("1.00", "").Trim() == "") && Ready(true, -5, 0.4f, 3) == "0.40 0.60 0.80 1.00 1.00 1.00 1.00" && BattleRules.ReadyIn(int.MaxValue, 0.4f, true, int.MaxValue, int.MaxValue) == 1, "ready before the surprise ends, and impossible shares and rounds, give sensible answers");
        Services.Unregister<ITroopBlows>(); Services.Unregister<IBattleSettings>();
        Check(Print(FieldBattle.Fight(D(), A(), null, new BattlePlan { Ground = (Ground)9, Surprised = (Who)7, SkirmishRounds = Tuning.SkirmishRounds, Shooting = float.NaN, DefenderReady = float.NaN, AttackerReady = 0f, MoraleLoss = float.NaN, SurpriseRounds = -3 })) == plain, "Map gives unknown values: an ordinary battle");
        var odd = D(); odd.Morale = float.NaN; odd.Advantage = -1; odd.Groups.Add(null); odd.Groups.Add(new Group()); odd.Groups.Add(Unit(Levy, double.NaN)); odd.Groups.Add(Unit(Levy, -5)); odd.Groups.Add(Unit(Levy, double.PositiveInfinity));
        Check(Print(FieldBattle.Fight(odd, A())) == plain, "impossible men, morale and advantage are left out");
        Check(AddsUp(FieldBattle.Fight(Defender(Unit(new Troop { Id = "x", Arm = (Arm)8, Armour = float.NaN, HandDamage = -4 }, 20, float.NaN)), A())), "a troop with impossible numbers still fights to an end");
        Check(FieldBattle.Fight(null, A()).Winner == Who.Attacker && FieldBattle.Fight(null, null).Winner == Who.Nobody, "an empty side loses, two empty sides draw");

        List<Group> none = Inputs.Groups("p", Sword, 40, null), part = Inputs.Groups("p", Sword, 40, new[] { new UnitRecord { Id = "u1", Men = 25, Training = 0.7f } });
        Check(none.Count == 1 && none[0].Men == 40 && none[0].Training == Inputs.UsualTraining(Sword), "no units, as for AI lords today: one group with the usual training for its tier");
        Check(part.Count == 2 && part.Sum(g => g.Men) == 40, "units that cover only some of the men: the rest are a group of their own");
        var over = Inputs.Groups("p", Sword, 40, new[] { new UnitRecord { Id = "u1", Men = 60 }, new UnitRecord { Id = "u2", Men = 20, Training = float.NaN }, new UnitRecord { Id = "u2", Men = 9 }, new UnitRecord { Men = -2 } });
        Check(over.Count == 2 && Math.Abs(over.Sum(g => g.Men) - 40) < 1e-9, "more men in units than on the roster: the roster is right");
        Check(Inputs.Groups("p", Sword, -1, null).Count == 0 && Inputs.Groups("p", null, 5, null).Count == 0, "nobody there: no groups");
    }

    static void UnitShares()
    {
        Tuning.LuckyHit = 0.02f; double costs = FieldBattle.Fight(Defender(Unit(Elite, 100, 0.6f)), Attacker(Unit(Levy, 300, 0.15f))).LostShare(Who.Defender); Tuning.LuckyHit = 0f;
        Check(costs > 0.02 && FieldBattle.Fight(Defender(Unit(Elite, 100, 0.6f)), Attacker(Unit(Levy, 300, 0.15f))).LostShare(Who.Defender) < 0.01, $"the option of lucky hits makes 100 of the best pay for a victory over 300 levies: {costs:P0} instead of next to nobody");
        Console.WriteLine("Losses for Units, in whole men");
        var units = new[] { new UnitRecord { Id = "a", Men = 30 }, new UnitRecord { Id = "b", Men = 30 }, new UnitRecord { Id = "c", Men = 5 } };
        var s = UnitLosses.Share(units, 12, 8, new[] { 0.7, 0.2, 0.1 });
        Check(s.Sum(x => x.Killed) == 12 && s.Sum(x => x.Wounded) == 8 && s[0].Killed + s[0].Wounded == 14, "20 lost, 70% of them by one unit: 14 are its own");
        var random = new Random(4); bool ok = true;
        for (int i = 0; i < 5000; i++)
        {
            var u = Enumerable.Range(0, random.Next(0, 7)).Select(k => new UnitRecord { Id = "u" + k, Men = random.Next(-1, 40) }).ToArray(); int men = u.Sum(x => Math.Max(0, x.Men)), k1 = random.Next(0, 60), w1 = random.Next(0, 60);
            double[] w = random.Next(4) == 0 ? null : u.Select(_ => random.Next(6) == 0 ? double.NaN : random.Next(3) == 0 ? 0 : random.NextDouble()).ToArray();
            var x = UnitLosses.Share(u, k1, w1, w);
            ok &= x.Sum(y => y.Killed + y.Wounded) == Math.Min(men, k1 + w1) && x.Sum(y => y.Killed) == Math.Min(men, k1) && x.Select((y, j) => y.Killed >= 0 && y.Wounded >= 0 && y.Killed + y.Wounded <= Math.Max(0, u[j].Men)).All(y => y);
        }
        Check(ok, "5000 random cases: the sums are the game's, no unit loses more than it had, nonsense weights included");
        var shares = new LossShares(); var side = Attacker(Unit(Levy, 30, 0.1f, "raw"), Unit(Levy, 30, 0.9f, "drilled"), Unit(Bow, 10, 0.3f, "bows")); shares.Add(side, BattleRules.Strike(Defender(Unit(Sword, 200)), side, new Situation(), Blows));
        // Two units of one troop: one is hit with maces only, who kill nobody, the other with blades.
        var gone = new LossShares(); Side Line() => Attacker(Unit(Levy, 30, 0.3f, "clubbed"), Unit(Levy, 30, 0.3f, "cut"));
        Exchange Hit(double a, double aSpared, double b, double bSpared) { var e = new Exchange(1, 2); e.Felled[0, 0] = a; e.Felled[0, 1] = b; e.Spared[0, 0] = aSpared; e.Spared[0, 1] = bSpared; return e; }
        gone.Add(Line(), Hit(10, 10, 5, 1)); var onlyHurt = new PublishedShares { Last = gone };
        Check(onlyHurt.TryGet("clubbed", out float clubbed) && clubbed == 0 && onlyHurt.TryGet("cut", out float cut) && cut == 1 && Math.Abs(gone.OfFallen("clubbed") - 10 / 15f) < 1e-5, "ILossShares counts men lost for good, not those who were only knocked out");
        gone = new LossShares(); gone.Add(Line(), Hit(10, 10, 5, 5));
        Check(!new PublishedShares { Last = gone }.TryGet("cut", out _) && gone.OfFallen("cut") > 0, "a line that only had wounded: ILossShares has no answer");
        var published = new PublishedShares { Last = shares };
        Check(published.TryGet("raw", out float raw) && published.TryGet("drilled", out float drilled) && raw > drilled && Math.Abs(raw + drilled - 1) < 1e-5 && !published.TryGet("other", out _) && !published.TryGet(null, out _), "ILossShares gives them, and nothing for units that weren't there");
    }

    static void Strengths()
    {
        Console.WriteLine("Strength for AI lords");
        var reference = new[] { Levy, Sword, Bow };
        double S(Troop t, float training = 0.3f) => Strength.PerMan(t, training, reference, null);
        Check(S(Sword) > S(Levy) && S(Levy, 0.8f) > S(Levy, 0.1f), $"armour and training count: levy {S(Levy):0.00}, trained levy {S(Levy, 0.8f):0.00}, swordsman {S(Sword):0.00}, lancer {S(Lancer):0.00}, bowman {S(Bow):0.00}");
        Check(Strength.PerMan(null, 0, reference, null) == 1 && Strength.PerMan(Levy, 0, null, null) == 1 && Strength.OfParty(null, (t, x) => 1) == 0, "nothing to go by: 1 for a man, 0 for no party");
        var random = new Random(8); int right = 0, clear = 0, clearRight = 0, n = 600, byNumber = 0, byMen = 0;
        double brier = 0;
        for (int i = 0; i < n; i++)
        {
            Side d = Random(random, Who.Defender), a = Random(random, Who.Attacker); double chance = Strength.Chance(d, a);
            bool won = Margin(FieldBattle.Fight(d, a)) > 0; Who w = FieldBattle.Fight(d, a).Winner; if (w != Who.Nobody) won = w == Who.Defender;
            if (chance > 0.5 == won) right++; brier += (chance - (won ? 1 : 0)) * (chance - (won ? 1 : 0)) / n;
            if (chance > 0.9 || chance < 0.1) { clear++; if (chance > 0.5 == won) clearRight++; }
            if (Strength.OfParty(d, (t, x) => Strength.PerMan(t, x, reference, null)) > Strength.OfParty(a, (t, x) => Strength.PerMan(t, x, reference, null)) == won) byNumber++;
            if (d.Men > a.Men == won) byMen++;
        }
        Check(right > 0.85 * n && clearRight > 0.95 * clear, $"the quick odds name the winner of {(double)right / n:P0} of {n} random battles, {(double)clearRight / clear:P0} of the {clear} it calls clear (error {brier:0.000}); the number per party {(double)byNumber / n:P0}, counting heads {(double)byMen / n:P0}");
        Side p = Random(random, Who.Defender), q = Random(random, Who.Attacker);
        Check(Math.Abs(Strength.Chance(p, q) + Strength.Chance(Copy(q, Who.Defender), Copy(p, Who.Attacker)) - 1) < 1e-6, "the odds are the same from either side");
    }

    static void Invariants()
    {
        Console.WriteLine("What must hold for any battle");
        var random = new Random(11); bool adds = true, whole = true, same = true, mirror = true; int seedsDiffer = 0, real = 0, timeouts = 0;
        for (int i = 0; i < 400; i++)
        {
            Side d = Random(random, Who.Defender), a = Random(random, Who.Attacker);
            var plan = new BattlePlan { Ground = (Ground)random.Next(4), Surprised = (Who)random.Next(3), SurpriseRounds = random.Next(5), DefenderReady = (float)random.NextDouble(), AttackerReady = (float)random.NextDouble(), MoraleLoss = random.Next(30), DefenderMayLeave = random.Next(2) == 0 };
            string before = string.Join(",", d.Groups.Concat(a.Groups).Select(g => g.Men + ":" + g.Wounds));
            BattleResult average = FieldBattle.Fight(d, a, null, plan), one = FieldBattle.Fight(d, a, null, plan, i), again = FieldBattle.Fight(d, a, null, plan, i), other = FieldBattle.Fight(d, a, null, plan, i + 1000);
            adds &= AddsUp(average) && AddsUp(one); whole &= one.Groups.All(g => g.Killed % 1 == 0 && g.KnockedOut % 1 == 0 && g.Wounded % 1 == 0);
            same &= Print(one) == Print(again) && before == string.Join(",", d.Groups.Concat(a.Groups).Select(g => g.Men + ":" + g.Wounds)); if (average.Lost(Who.Defender) + average.Lost(Who.Attacker) > 20) { real++; if (Print(one) != Print(other)) seedsDiffer++; }
            if (average.Ending == Ending.TimeRanOut) timeouts++;
            var turned = new BattlePlan { Ground = plan.Ground, Surprised = plan.Surprised == Who.Nobody ? Who.Nobody : plan.Surprised == Who.Attacker ? Who.Defender : Who.Attacker, SurpriseRounds = plan.SurpriseRounds, DefenderReady = plan.AttackerReady, AttackerReady = plan.DefenderReady, MoraleLoss = plan.MoraleLoss, AttackerMayLeave = plan.DefenderMayLeave };
            BattleResult back = FieldBattle.Fight(Copy(a, Who.Defender), Copy(d, Who.Attacker), null, turned);
            bool tie = average.Winner == Who.Nobody;
            if (!tie && (Math.Abs(Margin(average) + Margin(back)) > 1e-6 || average.Winner == back.Winner)) mirror = false;
        }
        Check(adds, "400 random battles, averages and dice: no negative losses, never more than were there, everything adds up");
        Check(whole && same, "with a seed: whole men, the same battle for the same seed; the caller's armies are untouched");
        Check(seedsDiffer == real, $"another seed, another battle: {seedsDiffer} of the {real} in which over 20 men fall");
        Check(mirror, "changing places changes nothing");
        Check(timeouts == 0, $"battles end: {timeouts} of 400 ran out of time");
        int defenderWon = 0, decided = 0; for (int i = 0; i < 20000; i++) { Who w = FieldBattle.Fight(Defender(Unit(Pike, 50)), Attacker(Unit(Pike, 50)), null, null, i).Winner; if (w != Who.Nobody) decided++; if (w == Who.Defender) defenderWon++; }
        Check(Math.Abs((double)defenderWon / decided - 0.5) < 0.04, $"with dice, equal sides win equally often: the defender {(double)defenderWon / decided:P1} of {decided}");

        var better = new (string what, Func<Side, Side> change)[]
        {
            ("more men", s => Copy(s, s.Who, g => { g.Men *= 1.25; return g; })),
            ("more training", s => Copy(s, s.Who, g => { g.Training = Math.Min(1, g.Training + 0.2f); return g; })),
            ("more armour", s => Copy(s, s.Who, g => { g.Troop = With(g.Troop, 10, 0); return g; })),
            ("better weapons", s => Copy(s, s.Who, g => { g.Troop = With(g.Troop, 0, 10); return g; })),
            ("higher morale", s => { Side c = Copy(s, s.Who); c.Morale += 10; return c; }),
            ("a better leader", s => { Side c = Copy(s, s.Who); c.Advantage = 1.15f; return c; })
        };
        foreach (var (what, change) in better)
        {
            var r = new Random(21); double gain = 0, worst = 0; int worse = 0, winsLost = 0, winsWon = 0; const int n = 300;
            for (int i = 0; i < n; i++)
            {
                Side d = Random(r, Who.Defender), a = Random(r, Who.Attacker);
                BattleResult was = FieldBattle.Fight(d, a), now = FieldBattle.Fight(change(d), a); double m = Margin(now) - Margin(was);
                gain += m / n; if (m < -0.02) { worse++; worst = Math.Min(worst, m); }
                if (was.Winner == Who.Defender && now.Winner == Who.Attacker) winsLost++;
                if (was.Winner == Who.Attacker && now.Winner == Who.Defender) winsWon++;
            }
            // Higher morale isn't asked to save men: a side that holds out longer loses more of them when it is beaten all the same.
            bool heart = what == "higher morale";
            Check((heart || gain > 0) && winsLost == 0 && winsWon > 0, $"{what}: turns {winsWon} defeats into wins and {winsLost} wins into defeats; losses better by {gain:0.000} on average; worse by more than 0.02 in {worse} of {n} (at most {-worst:0.00})");
        }

        Console.WriteLine("Hours on the map, even sides (game: about the time to the same losses by its own rule)");
        foreach (Troop t in new[] { Levy, Pike, Mace, Sword, Elite, Lancer }) foreach (int men in new[] { 50, 100, 500 })
        {
            BattleResult b = FieldBattle.Fight(Defender(Unit(t, men, 0.3f)), Attacker(Unit(t, men, 0.3f))); int game = 0; for (double m = men; m > men * (1 - b.LostShare(Who.Defender)); m -= 0.3 * Math.Pow(m, 0.6)) game++;
            Console.WriteLine($"      {men,4} {t.Id,-7} {b.Hours,6:0.0} h, game {game * 0.5,5:0.0} h, lost {b.LostShare(Who.Defender),4:P0}");
        }
        Console.WriteLine("Speed of whole battles");
        Side Big(Who who, int men) => Of(who, Enumerable.Range(0, 60).Select(i => Unit(new Troop { Id = "t" + i, Arm = (Arm)(i % 4), Armour = i, HandDamage = 40, ShotDamage = 30, Tier = i / 10 }, men / 60.0, 0.3f, who + "" + i, "p" + i / 10)).ToArray());
        foreach (int men in new[] { 900, 3000 })
        {
            Side x = Big(Who.Defender, men), y = Big(Who.Attacker, men); for (int i = 0; i < 5; i++) FieldBattle.Fight(x, y);
            var clock = Stopwatch.StartNew(); BattleResult b = null; for (int i = 0; i < 10; i++) b = FieldBattle.Fight(x, y); double full = clock.Elapsed.TotalMilliseconds / 10;
            clock.Restart(); for (int i = 0; i < 10; i++) FieldBattle.Fight(x, y, null, null, i); double rolled = clock.Elapsed.TotalMilliseconds / 10;
            clock.Restart(); for (int i = 0; i < 50; i++) Strength.Chance(x, y); double quick = clock.Elapsed.TotalMilliseconds / 50;
            Check(full < 1000, $"{men} men in 60 groups a side: {full:0.0} ms for the whole average battle ({b.Rounds} rounds), {rolled:0.0} with dice, {quick:0.00} for the quick odds");
        }
    }

    static Troop With(Troop t, float armour, float damage) => new Troop { Id = t.Id + "+", Arm = t.Arm, Shield = t.Shield, Spear = t.Spear, Tier = t.Tier, Armour = t.Armour + armour, HandDamage = t.HandDamage + damage, ShotDamage = t.ShotDamage > 0 ? t.ShotDamage + damage : 0, Blunt = t.Blunt, Pierce = t.Pierce };

    /// <summary>Figures for the options in DESIGN.md. No checks.</summary>
    static void Tables()
    {
        Console.WriteLine("The price of a victory: what the winners lose, by LuckyHit");
        var fights = new (string, Troop, int, float, Troop, int, float)[] { ("100 elite, 100 levies", Elite, 100, 0.6f, Levy, 100, 0.15f), ("100 elite, 300 levies", Elite, 100, 0.6f, Levy, 300, 0.15f), ("100 swords, 100 pikes", Sword, 100, 0.4f, Pike, 100, 0.25f), ("150 pikes, 100 pikes", Pike, 150, 0.25f, Pike, 100, 0.25f) };
        foreach (float lucky in new[] { 0f, 0.01f, 0.02f, 0.05f })
        {
            Tuning.LuckyHit = lucky;
            Console.WriteLine($"  {lucky:0.00}: " + string.Join("; ", fights.Select(f => { BattleResult b = FieldBattle.Fight(Defender(Unit(f.Item2, f.Item3, f.Item4)), Attacker(Unit(f.Item5, f.Item6, f.Item7))); return $"{f.Item1}: {b.Winner}, {b.LostShare(Who.Defender):P1} and {b.LostShare(Who.Attacker):P0}, {b.Hours:0} h"; })));
        }
        Tuning.LuckyHit = 0f;
        Console.WriteLine("60 pikes (training 0.3, morale 50) surprise 100 of the same as attackers; 3000 seeds; share of battles won by the 60");
        double Wins(BattlePlan plan) { int won = 0; for (int i = 0; i < 3000; i++) if (FieldBattle.Fight(Defender(Unit(Pike, 60)), Attacker(Unit(Pike, 100)), null, plan, i).Winner == Who.Defender) won++; return won / 3000.0; }
        BattlePlan Full(float morale = 20, int skirmish = 0) => new BattlePlan { Surprised = Who.Attacker, SurpriseRounds = 3, AttackerReady = 0.4f, MoraleLoss = morale, SkirmishRounds = skirmish };
        Console.WriteLine($"  no surprise: {Wins(new BattlePlan { SkirmishRounds = 0 }):P1}, with our two rounds of skirmish {Wins(new BattlePlan()):P1}");
        float usual = Tuning.SurprisedPast;
        foreach (float past in new[] { 0f, 0.25f, 0.35f, 1f }) { Tuning.SurprisedPast = past; Console.WriteLine($"  Map's full surprise (3 rounds, morale -20, 40% ready), easier to hit {past:0.00}: {Wins(Full()):P1}, after a skirmish {Wins(Full(20, 2)):P1}"); }
        Tuning.SurprisedPast = usual;
        Console.WriteLine($"  the same at {usual:0.00}, by morale lost: " + string.Join(", ", new[] { 20, 22, 24, 26, 28, 30 }.Select(m => $"-{m} {Wins(Full(m)):P0}")));
        Tuning.SurprisedPast = usual;
        double By(int men, BattlePlan plan) { int won = 0; for (int i = 0; i < 3000; i++) if (FieldBattle.Fight(Defender(Unit(Pike, men)), Attacker(Unit(Pike, 100)), null, plan, i).Winner == Who.Defender) won++; return won / 3000.0; }
        foreach (int men in new[] { 40, 60, 80 }) Console.WriteLine($"  {men} against 100: no surprise {By(men, new BattlePlan { SkirmishRounds = 0 }):P1}, full surprise with morale -23 {By(men, Full(23)):P1}");
        Console.WriteLine("How many more men an ambush beats: 100 pikes ambush this many");
        foreach (var (rounds, morale, ready) in new[] { (0, 0, 1f), (3, 0, 1f), (3, 15, 1f), (3, 15, 0.5f), (5, 25, 0.3f) })
        {
            int men = 60; while (men < 400 && FieldBattle.Fight(Defender(Unit(Pike, 100)), Attacker(Unit(Pike, men)), null, new BattlePlan { Surprised = Who.Attacker, SurpriseRounds = rounds, MoraleLoss = morale, AttackerReady = ready, SkirmishRounds = 0 }).Winner != Who.Attacker) men += 5;
            Console.WriteLine($"  {rounds} rounds, morale -{morale}, {ready:P0} ready: loses first against {men}");
        }
    }
}
