using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulAftermath.Rules;

/// <summary>Whole days and seasons, our rules against the game's own healing. The game heals the player's party every hour and saves up what is left of a man.</summary>
static partial class Program
{
    sealed class Outcome
    {
        /// <summary>Days until half, 90% and all of the wounded are off the list; infinite when it never happens.</summary>
        public float Half = float.PositiveInfinity, Most = float.PositiveInfinity, All = float.PositiveInfinity;
        /// <summary>Days lost by all the men together.</summary>
        public float ManDays;
        public int Died, Retired;
    }

    /// <summary>One batch of wounded, half of them badly, until the last is well.</summary>
    static Outcome Run(int wounded, Func<int, (float perDay, Place place)> where, bool ours, int healthy = 1000, float serious = 0.5f)
    {
        var party = new PartyAftermath(new WoundedMen(wounded, wounded * serious));
        var result = new Outcome();
        float saved = 0f;
        for (int hour = 1; hour <= 24 * 400 && party.Wounded.Total > 0; hour++)
        {
            (float perDay, Place place) = where((hour - 1) / 24);
            result.ManDays += party.Wounded.Total / 24f;
            saved += (ours ? party.MenPerDay(perDay, place) : perDay) / 24f;
            int up = Math.Min(party.Wounded.Total, (int)saved);
            saved -= (int)saved;
            party.Recovered(up);
            if (ours && hour % 24 == 0)
            {
                DayLosses day = party.Day(perDay, place, healthy);
                result.Died += day.Died; result.Retired += day.Retired;
            }
            float now = hour / 24f;
            if (party.Wounded.Total <= wounded * 0.5f) result.Half = Math.Min(result.Half, now);
            if (party.Wounded.Total <= wounded * 0.1f + 0.001f) result.Most = Math.Min(result.Most, now);
            if (party.Wounded.Total == 0) result.All = now;
        }
        return result;
    }
    static Outcome Run(int wounded, float perDay, Place place, bool ours) => Run(wounded, _ => (perDay, place), ours);

    /// <summary>
    /// A season of 84 days with a battle every few days that costs a share of the fit men, 70% of them wounded and 30% dead.
    /// No recruits. Returns the average number of men fit to fight, and how many are left.
    /// </summary>
    static (float fit, int left) Season(int men, int daysBetween, float losses, float perDay, bool ours)
    {
        var party = new PartyAftermath();
        int alive = men;
        float saved = 0f, fit = 0f;
        for (int hour = 0; hour < 24 * 84; hour++)
        {
            if (hour % (24 * daysBetween) == 0)
            {
                int felled = (int)Math.Round((alive - party.Wounded.Total) * losses), hurt = (int)Math.Round(felled * 0.7f);
                alive -= felled - hurt;
                party.Battle(hurt - hurt / 2, hurt / 2, alive - party.Wounded.Total - hurt, BattleEnd.Won);
            }
            saved += (ours ? party.MenPerDay(perDay, Place.March) : perDay) / 24f;
            int up = Math.Min(party.Wounded.Total, (int)saved);
            saved -= (int)saved;
            party.Recovered(up);
            fit += alive - party.Wounded.Total;
        }
        return (fit / (24 * 84), alive);
    }

    /// <summary>A hero who fights every few days for some years. Share of days with a healing injury, and old wounds at the end.</summary>
    static (float hurt, float old, float arms) Career(int daysBetween, float felledChance, float care, int years)
    {
        var random = new Random(11);
        Func<float> roll = () => (float)random.NextDouble();
        const int heroes = 1000;
        float hurt = 0f, old = 0f, arms = 0f;
        int days = 84 * years;
        for (int h = 0; h < heroes; h++)
        {
            var hero = new HeroInjuries();
            for (int day = 0; day < days; day++)
            {
                if (day % daysBetween == 0)
                {
                    InjuryKind? kind = BattleInjuries.Lasting(roll() < felledChance, null, true, true, roll);
                    if (kind != null) hero.Hurt(kind.Value);
                }
                hero.Pass(1, care, roll);
                if (hero.All.Any(i => i.Stage == InjuryStage.Healing)) hurt++;
                arms += hero.Arms;
            }
            old += hero.All.Count(i => i.Stage == InjuryStage.OldWound);
        }
        return (hurt / (heroes * days), old / heroes, arms / (heroes * days));
    }

    static readonly (string name, Func<int, (float, Place)> where)[] Places =
    {
        ("march", _ => (5f, Place.March)),
        ("march, surgeon 100", _ => (10f, Place.March)),
        ("camp", _ => (5f, Place.Camp)),
        ("village", _ => (5f, Place.Village)),
        ("3 days' march, then town", day => day < 3 ? (5f, Place.March) : (15f, Place.Town)),
        ("town", _ => (15f, Place.Town)),
        ("town, surgeon 100", _ => (30f, Place.Town)),
        ("town, surgeon 300", _ => (60f, Place.Town)),
    };

    static void SimulationTests()
    {
        Console.WriteLine("11. Whole days, against the game");
        Outcome Ours(int n, float perDay = 5, Place place = Place.March) => Run(n, perDay, place, true);
        Outcome Game(int n, float perDay = 5) => Run(n, perDay, Place.March, false);
        Check(Places.All(p => new[] { 5, 50, 300 }.All(n => !float.IsInfinity(Run(n, p.where, true).All))), "everybody recovers in the end, in every place and number");
        Check(Ours(300).Most < Game(300).Most / 2 && Ours(5).Most > Game(5).Most, "large numbers recover faster than in the game, small ones more slowly");
        Check(Ours(300).Most < 2 * Ours(50).Most, "six times as many wounded take less than twice as long");
        Check(new[] { 5, 50, 300 }.All(n => Ours(n, 5, Place.Camp).ManDays < Ours(n).ManDays && Ours(n, 15, Place.Town).ManDays < Ours(n, 5, Place.Village).ManDays), "rest pays for every party");
        Check(Near(DaysUntil(0.9f, 300, 150, 5, true), Ours(300).Most), "the chain agrees with the plain healing rule");
        var (fitOurs, _) = Season(300, 10, 0.2f, 5, true);
        var (fitGame, _) = Season(300, 10, 0.2f, 5, false);
        Check(fitOurs > 0 && fitGame > 0 && fitOurs <= 300, $"a season of fighting, 300 men: {fitOurs:0} fit on average, {fitGame:0} in the game");
        var hard = Career(10, 0.3f, 1, 3);
        Check(hard.old <= 2 && hard.arms > 0.85f, $"a hero felled in 3 battles of 10 keeps {hard.arms * 100:0}% of his strength on average");
    }

    static void Simulate()
    {
        string D(float days) => float.IsInfinity(days) ? "never" : days.ToString("0.0");
        Console.WriteLine("Days until half / 90% / all of the wounded are fit, half of them badly hurt: the game -> our rules");
        Console.WriteLine($"{"",-26}{"5 wounded",32}{"50 wounded",32}{"300 wounded",36}");
        foreach (var (name, where) in Places)
            Console.WriteLine($"{name,-26}" + string.Concat(new[] { 5, 50, 300 }.Select(n =>
            {
                Outcome g = Run(n, where, false), o = Run(n, where, true);
                return $"{D(g.Half)}/{D(g.Most)}/{D(g.All)} -> {D(o.Half)}/{D(o.Most)}/{D(o.All)}".PadLeft(n == 300 ? 36 : 32);
            })));

        Console.WriteLine("\nA season of 84 days without recruits, a battle every 10 days that fells 20% of the fit men: men fit on average, the game -> our rules");
        foreach (int men in new[] { 30, 100, 300, 1000 })
            Console.WriteLine($"{men,6} men   march {Season(men, 10, 0.2f, 5, false).fit:0} -> {Season(men, 10, 0.2f, 5, true).fit:0}   surgeon 100 {Season(men, 10, 0.2f, 10, false).fit:0} -> {Season(men, 10, 0.2f, 10, true).fit:0}");

        Console.WriteLine("\nDays until 90% are fit on the march, by the share who are badly hurt (game: 1 / 9 / 54)");
        foreach (float serious in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            Console.WriteLine($"{serious * 100,4:0}%  " + string.Concat(new[] { 5, 50, 300 }.Select(n => D(Run(n, _ => (5f, Place.March), true, 1000, serious).Most).PadLeft(8))));

        Console.WriteLine("\nWhere our rules overtake the game, half badly hurt: wounded men from whom 90% are fit sooner");
        foreach (var (name, where) in Places)
            Console.WriteLine($"{name,-26}{Enumerable.Range(1, 60).Select(i => i * 5).FirstOrDefault(n => Run(n, where, true).Most < Run(n, where, false).Most)}");

        Console.WriteLine("\nChoices, 300 wounded on the march: days until 90% are fit, died, went home");
        foreach (var (name, choices) in new (string, Choices)[]
        {
            ("suggested", new Choices()), ("HealByNumber off", new Choices { HealByNumber = false }), ("WoundedDieLater", new Choices { WoundedDieLater = true }),
            ("UnfitRetire", new Choices { UnfitRetire = true })
        })
        {
            Outcome o = With(choices, () => Run(300, 5, Place.March, true));
            Console.WriteLine($"{name,-20}{D(o.Most),8}{o.Died,6}{o.Retired,6}");
        }
        foreach (var (name, choices) in new (string, Choices)[] { ("suggested", new Choices()), ("SurgeonHasLimits", new Choices { SurgeonHasLimits = true }), ("CareHasLimit", new Choices { CareHasLimit = true }) })
            Console.WriteLine($"{name,-20}{D(With(choices, () => Run(300, 60, Place.Town, true)).Most),8}   (town, surgeon 300)");

        Console.WriteLine("\nA hero over 3 years, a battle every 10 days: days with a healing injury, old wounds, average strength of arms");
        foreach (var (felled, care) in new[] { (0.1f, 1f), (0.3f, 1f), (0.3f, 2f), (0.6f, 1f) })
        {
            var c = Career(10, felled, care, 3);
            Console.WriteLine($"felled in {felled * 100:0}% of battles, care {care:0}: {c.hurt * 100:0}%, {c.old:0.0}, {c.arms * 100:0}%");
        }
    }
}
