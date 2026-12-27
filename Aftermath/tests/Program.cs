using System;
using System.Linq;
using OverhaulAftermath.Rules;

static partial class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }
    static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;

    /// <summary>
    /// Days until the given share of the wounded fights again, hour by hour and with left-overs saved up, as the game does it.
    /// </summary>
    static float DaysUntil(float share, int wounded, float serious, float gamePerDay, bool ours, bool prisoners = false)
    {
        var men = new WoundedMen(wounded, serious);
        float saved = 0f;
        for (int hour = 1; hour < 24 * 1000; hour++)
        {
            saved += (ours ? Healing.MenPerDay(men, gamePerDay, prisoners) : gamePerDay) / 24f;
            int up = Math.Min(men.Total, (int)saved);
            saved -= up;
            men.Match(men.Total - up);
            if (men.Total <= wounded * (1f - share) + 0.001f) return hour / 24f;
        }
        return float.PositiveInfinity;
    }

    static void Main(string[] args)
    {
        if (args.Contains("--table")) { Table(); return; }
        if (args.Contains("--simulate")) { Simulate(); return; }

        Console.WriteLine("1. Who is badly hurt");
        Check(!WoundedMen.IsSerious(false, false, false), "a man who was only knocked out is lightly wounded");
        Check(WoundedMen.IsSerious(true, false, false) && WoundedMen.IsSerious(false, true, false) && WoundedMen.IsSerious(false, false, true),
            "bleeding, a weak limb or an internal injury is serious");
        var men = new WoundedMen();
        men.Add(10, 5);
        Check(men.Total == 15 && men.Serious == 5 && men.Light == 10, "known wounds are counted as they are");
        men.Match(25);
        Check(men.Total == 25 && Near(men.Serious, 10), "unknown wounds are split by the fixed share");
        men.Match(20);
        Check(men.Total == 20 && men.Serious > 9 && men.Serious < 10, "the lightly wounded recover first");

        Console.WriteLine("2. The roster is always right");
        men.Match(3);
        Check(men.Total == 3 && men.Serious <= 3, "there are never more badly hurt men than wounded men");
        men.Match(0);
        Check(men.Total == 0 && men.Serious == 0, "nobody wounded, nobody badly hurt");
        men.Match(-4);
        Check(men.Total == 0, "a nonsensical count does no harm");
        var random = new Random(3);
        var any = new WoundedMen();
        bool sound = true;
        for (int i = 0; i < 100000; i++)
        {
            if (random.Next(5) == 0) any.Add(random.Next(20), random.Next(20)); else any.Match(random.Next(300));
            sound &= any.Serious >= 0 && any.Serious <= any.Total && any.Light >= 0 && !float.IsNaN(any.Serious);
        }
        Check(sound, "100,000 random changes never break the count");

        Console.WriteLine("3. Healing soldiers");
        Check(Near(Healing.Care(5, false), 1) && Near(Healing.Care(30, false), 6), "the game's number is read as care: 1 on the march, 6 in a town with a good surgeon");
        float small = DaysUntil(0.9f, 100, 50, 5, true), big = DaysUntil(0.9f, 1000, 500, 5, true);
        Check(big < 1.3f * small, $"1,000 wounded take little longer than 100 ({big:0} and {small:0} days)");
        Check(DaysUntil(0.9f, 1000, 500, 5, false) > 9 * DaysUntil(0.9f, 100, 50, 5, false), "in the game itself they take ten times as long");
        Check(DaysUntil(0.9f, 40, 0, 5, true) < DaysUntil(0.9f, 40, 40, 5, true) / 2, "knocked-out men are back far sooner than badly hurt ones");
        Check(DaysUntil(0.9f, 100, 50, 15, true) < DaysUntil(0.9f, 100, 50, 5, true) / 2, "resting in a town more than halves the time");
        Check(DaysUntil(0.9f, 100, 50, 10, true) < 0.6f * DaysUntil(0.9f, 100, 50, 5, true), "so does a good surgeon, nearly");
        Check(DaysUntil(1f, 3, 3, 5, true) <= 2f, "the last few don't take forever");
        Check(DaysUntil(0.9f, 5, 2.5f, 15, true) < DaysUntil(0.9f, 5, 2.5f, 5, true) / 2, "a town helps a small band too");
        Check(Healing.MenPerDay(new WoundedMen(10, 5), -25) == -25, "a starving party loses men as in the game");
        Check(Healing.MenPerDay(new WoundedMen(), 5) == 5, "with nobody wounded, the game's own number is shown");
        Check(DaysUntil(0.9f, 40, 20, 1, true, true) > DaysUntil(0.9f, 40, 20, 5, true), "prisoners recover more slowly than our own men");
        Check(DaysUntil(0.9f, 40, 20, 1, true, true) < DaysUntil(0.9f, 40, 20, 1, false), "but faster than in the game when there are many");
        var asked = new WoundedMen(10, 5);
        Healing.MenPerDay(asked, 5); Healing.MenPerDay(asked, 5);
        Check(asked.Total == 10 && asked.Serious == 5, "asking changes nothing");

        Console.WriteLine("4. Heroes");
        var hero = new HeroInjuries();
        Check(hero.Arms == 1 && hero.Legs == 1, "an unhurt hero is at full strength");
        hero.Hurt(InjuryKind.Arm);
        Check(Near(hero.Arms, 0.85f) && hero.Legs == 1, "an injured arm weakens his fighting, not his legs");
        hero.Pass(13, 1, () => 1f);
        Check(hero.All.Count == 1, "it still hurts after 13 days on the march");
        hero.Pass(2, 1, () => 1f);
        Check(hero.All.Count == 0 && hero.Arms == 1, "after 15 days it is gone");
        hero.Hurt(InjuryKind.Internal);
        Check(hero.Arms < 1 && hero.Legs < 1, "an internal injury weakens both");
        float care = Healing.HeroCare(19);
        hero.Pass(21 / care + 0.1f, care, () => 1f);
        Check(hero.All.Count == 0 && 21 / care < 13, $"resting in a town heals it in {21 / care:0} days instead of 21");
        hero.Hurt(InjuryKind.Leg);
        hero.Pass(30, Healing.HeroCare(-19), () => 1f);
        Check(hero.All.Count == 1 && Near(hero.All[0].DaysLeft, 14), "nothing heals while starving");

        Console.WriteLine("5. Old wounds");
        var quick = new HeroInjuries(); quick.Hurt(InjuryKind.Leg); quick.Pass(3, 4, () => 1f);
        var slow = new HeroInjuries(); slow.Hurt(InjuryKind.Leg); slow.Pass(20, 0.5f, () => 1f);
        Check(quick.All[0].ChanceOfOldWound < slow.All[0].ChanceOfOldWound && slow.All[0].ChanceOfOldWound <= 0.5f, "the slower it heals, the likelier an old wound");
        hero = new HeroInjuries();
        hero.Hurt(InjuryKind.Leg); hero.Pass(15, 1, () => 0f);
        Check(hero.All.Single().Stage == InjuryStage.OldWound && Near(hero.Legs, 0.95f), "an old wound costs a little speed");
        hero.Pass(1000, 1, () => 1f);
        Check(hero.All.Count == 1, "it stays for life");
        hero.Hurt(InjuryKind.Leg);
        Check(hero.All.Count == 1 && Near(hero.Legs, 0.85f), "hurt in the same place, it is one injury again");
        hero.Pass(15, 1, () => 1f);
        Check(hero.All.Single().Stage == InjuryStage.OldWound, "and heals back into the old wound, never better");
        hero.Hurt(InjuryKind.Arm); hero.Pass(15, 1, () => 0f);
        hero.Hurt(InjuryKind.Internal); hero.Pass(22, 1, () => 0f);
        Check(hero.All.Count(i => i.Stage == InjuryStage.OldWound) == 2 && hero.All.Count == 2, "nobody has more than two");
        hero.Hurt(InjuryKind.Internal); hero.Hurt(InjuryKind.Arm); hero.Hurt(InjuryKind.Leg);
        Check(hero.Arms >= 0.7f && hero.Legs >= 0.7f && hero.Arms < 0.85f, "however badly hurt, he can still fight");

        HealingTests(); FateTests(); SimulationTests(); SaveTests(); WatchTests();

        Console.WriteLine($"{_passed} passed, {_failed} failed");
        Environment.Exit(_failed == 0 ? 0 : 1);
    }

    /// <summary>Half of the wounded badly hurt. The game's own number a day: 5 on the march, 15 in a town, twice that with a surgeon of skill 100.</summary>
    static void Table()
    {
        Console.WriteLine("Days until 90% of the wounded fight again: the game -> these rules, half of them badly hurt");
        Console.WriteLine($"{"wounded",-10}{"march",16}{"march+surgeon",16}{"town",16}{"town+surgeon",16}{"prisoners",16}");
        foreach (int n in new[] { 5, 20, 40, 100, 300 })
            Console.WriteLine($"{n,-10}" + string.Concat(new[] { (5f, false), (10f, false), (15f, false), (30f, false), (1f, true) }
                .Select(c => $"{DaysUntil(0.9f, n, n / 2f, c.Item1, false, c.Item2):0.0} -> {DaysUntil(0.9f, n, n / 2f, c.Item1, true, c.Item2):0.0}".PadLeft(16))));
    }
}
