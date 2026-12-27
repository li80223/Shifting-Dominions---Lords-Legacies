using System;
using System.Linq;
using OverhaulGear.Rules;

static class RangedTests
{
    static RangedStats Bow(float damage, bool longbow = true) => RangedStats.From(new RangedFacts { Damage = damage, LongPull = longbow });
    static RangedStats Crossbow(float damage, bool light) => RangedStats.From(new RangedFacts { Crossbow = true, Damage = damage, LongPull = light, NoReloadMounted = !light });

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("9. Bows and crossbows");
        RangedStats hunting = Bow(40, false), war = Bow(64), best = Bow(95);
        check(hunting.DrawKg is > 24f and < 32f && best.DrawKg is > 65f and < 78f, $"a hunting bow draws {hunting.DrawKg:0} kg, the best war bow {best.DrawKg:0} kg, as real ones do");
        check(war.EnergyJ == 64 * 1.6f, "the power is what Damage makes of the item today");
        check(Bow(50, false).DrawKg < Bow(50).DrawKg, "a short recurved bow needs less force for the same power");
        check(Bow(0).DrawKg == 0f && Bow(-5).EnergyJ == 0f && Draw.Of(Bow(0), 100).Power == 1f, "a bow without power does no harm to the sums");

        Draw novice = Draw.Of(best, 30), fit = Draw.Of(best, 300);
        check(fit.Power == 1f && novice.Power < 0.4f, $"the best bow needs a master: at skill 30 it gives {novice.Power:P0} of its power");
        check(Draw.Of(hunting, 30).Power == 1f, "anybody can use a hunting bow fully");
        check(Enumerable.Range(0, 34).All(s =>
        {
            // Of all bows, the strongest a man can still draw fully gives him the most.
            float able = Draw.AbleKg(s * 10f), most = able * Tuning.LongbowJPerKg;
            return Enumerable.Range(10, 90).All(d => { RangedStats b = Bow(d); return b.EnergyJ * Draw.Of(b, s * 10f).Power <= most + 0.01f; });
        }), "at every skill, no bow beats the strongest one he can draw fully");
        check(Enumerable.Range(0, 330).All(s => Better(Draw.Of(war, s + 1), Draw.Of(war, s))), "more skill never makes anything worse");
        bool Better(Draw more, Draw less) => more.Power >= less.Power && more.ReadySeconds <= less.ReadySeconds && more.Shake <= less.Shake && more.SteadySeconds >= less.SteadySeconds && more.BreathHolding <= less.BreathHolding;
        check(Draw.Of(best, 200, 1f).Power > Draw.Of(best, 200).Power && Draw.AbleKg(200, 5f) == Draw.AbleKg(200, 1f), "strength helps with heavy bows, up to its limit");
        bool Sane(Draw d) => new[] { d.Effort, d.Power, d.ReadySeconds, d.BreathPerShot, d.BreathHolding, d.SteadySeconds, d.Shake, d.ShakeGrowth }.All(v => v >= 0f && v < 100f) && d.Power <= 1f;
        check(new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -50f, 1e9f, 0.5f }.All(s => new[] { float.NaN, -1f, 9f, float.PositiveInfinity }.All(g => Sane(Draw.Of(best, s, g)) && Sane(Draw.Of(Crossbow(100, false), s, g))))
            && Draw.Of(best, 5000).Power == Draw.Of(best, 330).Power && Draw.AbleKg(float.NaN) == Draw.AbleKg(0), "senseless skill or strength counts as the nearest that makes sense");
        Draw light = Draw.Of(hunting, 150), heavy = Draw.Of(war, 150);
        check(heavy.Shake > light.Shake && heavy.BreathHolding > light.BreathHolding && heavy.SteadySeconds < light.SteadySeconds && heavy.ReadySeconds > light.ReadySeconds, "a heavier bow shakes more, tires more, is steady for less time and shoots slower");

        float settled = Tuning.SettleSeconds + heavy.SteadySeconds;
        check(heavy.ShakeAfter(0) > heavy.Shake && heavy.ShakeAfter(settled * 0.9f) == heavy.Shake && heavy.ShakeAfter(settled + 2) > heavy.Shake, "the aim settles, is steady for a moment, then gets worse");
        check(Enumerable.Range(0, 200).All(i => heavy.ShakeAfter(settled + i * 0.1f) <= heavy.ShakeAfter(settled + i * 0.1f + 0.1f)) && heavy.ShakeAfter(1000) <= Tuning.MostShake, "holding on never helps again, and there is a limit");
        check(heavy.ShakeAfter(-3) == heavy.ShakeAfter(0) && Math.Abs(heavy.ShakeAfter(Tuning.SettleSeconds - 0.0001f) - heavy.Shake) < 0.01f, "there are no jumps in between");

        RangedStats hand = Crossbow(67, true), lever = Crossbow(70, false), windlass = Crossbow(100, false);
        check(hand.Spanning == Spanning.Hand && lever.Spanning == Spanning.Lever && windlass.Spanning == Spanning.Windlass, $"the crossbow's draw decides how it is spanned: {hand.DrawKg:0} kg by hand, {lever.DrawKg:0} kg with a lever, {windlass.DrawKg:0} kg with a windlass");
        check(hand.ReloadWalking && hand.ReloadMounted && !windlass.ReloadWalking && !windlass.ReloadMounted && !lever.ReloadWalking, "only the light ones are reloaded on the move");
        Draw slow = Draw.Of(windlass, 100), quick = Draw.Of(hand, 100);
        check(slow.ReadySeconds > 2f * quick.ReadySeconds && quick.ReadySeconds > Draw.Of(war, 100).ReadySeconds, $"at skill 100: bow {Draw.Of(war, 100).ReadySeconds:0.0} s, light crossbow {quick.ReadySeconds:0.0} s, heavy one {slow.ReadySeconds:0.0} s");
        check(Draw.Of(windlass, 0).Power == 1f && slow.BreathHolding == 0f && slow.ShakeAfter(1000) == slow.Shake && slow.Shake < light.Shake, "a crossbow asks no strength and never tires the aim");

        Console.WriteLine("10. Arrows");
        check(Enum.GetValues<ArrowKind>().Length == Tuning.ArrowSharpness.Length && Tuning.ArrowSharpness.Length == Tuning.ArrowWound.Length, "every kind has its numbers");
        check(ArrowHead.KindOf("bodkin_arrows_a", "Stacked Bodkin Arrows") == ArrowKind.Bodkin && ArrowHead.KindOf("barbed_arrows", "Barbed Arrows") == ArrowKind.Broadhead && ArrowHead.KindOf("burning_bolts", "Burning Bolts") == ArrowKind.Fire
            && ArrowHead.KindOf("x", "Arrows", true) == ArrowKind.Blunt && ArrowHead.KindOf(null, null) == ArrowKind.Plain, "the name says the kind; nothing said is plain");
        ArrowHead bodkin = ArrowHead.Of(ArrowKind.Bodkin), broad = ArrowHead.Of(ArrowKind.Broadhead);
        check(bodkin.Sharpness > 1f && bodkin.Wound < 1f && broad.Sharpness < 1f && broad.Wound > 1f, "points for armour, broad heads for flesh, neither for both");

        var stock = new ArrowStock();
        stock.Add(ArrowKind.Plain, 500); stock.Add(ArrowKind.Bodkin, 100); stock.Add(ArrowKind.Plain, -50);
        check(stock.Total == 600 && stock.PerMan(40, 30) == 15 && stock.PerMan(10, 30) == 30 && stock.PerMan(0, 30) == 0, "each man gets a full quiver or an even share");
        check(stock.Best(true) == ArrowKind.Bodkin && stock.Best(false) == ArrowKind.Plain && new ArrowStock().Best(true) == null, "the best arrow for the target, as long as there are any");
        check(stock.Take(ArrowKind.Bodkin, 150) == 100 && stock[ArrowKind.Bodkin] == 0 && stock.Take(ArrowKind.Plain, -3) == 0 && stock.Best(true) == ArrowKind.Plain, "nobody shoots what isn't there");
        int won = ArrowStock.Gathered(ArrowKind.Plain, 1000, 0.2f, true);
        check(won == 490 && ArrowStock.Gathered(ArrowKind.Plain, 1000, 0.2f, false) == 0 && ArrowStock.Gathered(ArrowKind.Fire, 1000, 0f, true) == 0, "the winner gathers about half, the loser nothing, and fire arrows burn");
        check(Enumerable.Range(0, 11).All(h => ArrowStock.Gathered(ArrowKind.Plain, 7, h / 10f, true) <= 7) && ArrowStock.Gathered(ArrowKind.Plain, 10, 9f, true) == 2, "never more than were shot");
        // Forty archers, a unit's reserve of three quivers, a battle in which each shoots his quiver empty.
        int battles = 0; var unit = new ArrowStock(); unit.Add(ArrowKind.Plain, 40 * 30 * 3);
        while (unit.PerMan(40, 30) >= 30 && battles < 100) { int shot = unit.Take(ArrowKind.Plain, 1200); unit.Add(ArrowKind.Plain, ArrowStock.Gathered(ArrowKind.Plain, shot, 0.2f, true)); battles++; }
        int lost = 0; unit = new ArrowStock(); unit.Add(ArrowKind.Plain, 40 * 30 * 3); while (unit.PerMan(40, 30) >= 30) { unit.Take(ArrowKind.Plain, 1200); lost++; }
        check(battles is > 3 and < 8 && lost == 3, $"three quivers a man last {battles} full battles when he wins, {lost} when he loses");

        Console.WriteLine("10b. What the game's own speeds become");
        ShotPace fits = ShotPace.Of(hunting, 150), strong = ShotPace.Of(best, 100), better = ShotPace.Of(best, 200);
        check(fits.ArrowSpeed == 1f && fits.DrawSpeed == 1f && fits.ReloadSpeed == 1f, "a bow that fits the man stays as the game has it, so nothing counts twice");
        check(Math.Abs(strong.ArrowSpeed * strong.ArrowSpeed - Draw.Of(best, 100).Power) < 1e-5f && strong.DrawSpeed < better.DrawSpeed && strong.ArrowSpeed < better.ArrowSpeed && strong.ReloadSpeed == 1f, $"one too strong: arrow x {strong.ArrowSpeed:0.00} in speed, which is x {Draw.Of(best, 100).Power:0.00} in energy, drawn x {strong.DrawSpeed:0.00} as fast");
        ShotPace byHand = ShotPace.Of(Crossbow(75, true), 100), cranked = ShotPace.Of(Crossbow(100, false), 300);
        check(byHand.ReloadSpeed == 1f && cranked.ReloadSpeed > 0.4f && cranked.ReloadSpeed < 0.42f && cranked.ArrowSpeed == 1f && cranked.ReloadSpeed == ShotPace.Of(Crossbow(100, false), 0).ReloadSpeed, "a windlass takes 2.4 times as long as spanning by hand, whatever the skill");
        check(new[] { float.NaN, -1f, 1e9f }.All(s => { ShotPace p = ShotPace.Of(best, s, s); return new[] { p.ArrowSpeed, p.DrawSpeed, p.ReloadSpeed }.All(v => v > 0.1f && v <= 1f); }), "the engine never gets a senseless speed");
        var times = new ShotTimes(); times.Shot(1, "bow", 1f); times.Shot(2, "bow", 1.5f); times.Shot(1, "bow", 5f); times.Shot(1, "bow", 8.5f); times.Shot(1, "crossbow", 9f); times.Forget(2); times.Shot(2, "bow", 2f);
        check(times.Lines().SequenceEqual(new[] { "bow: 5 shots, shortest time between two 3.5 s", "crossbow: 1 shots" }), "times are taken per man and weapon");
    }
}
