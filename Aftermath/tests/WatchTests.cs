using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulAftermath.Rules;

static partial class Program
{
    static void WatchTests()
    {
        Console.WriteLine("13. The healing log");
        Check(!new Choices().LogHealing, "it is off until someone turns it on");
        // The game heals 5 a day by itself; we only look.
        (int game, int ours) After(int wounded, int days)
        {
            var watch = new HealingWatch("x", false);
            for (int day = 0; day <= days; day++) watch.Look(Math.Max(0, wounded - 5 * day), 5, Place.March);
            return (watch.Game, watch.Ours);
        }
        var (game, ours) = After(300, 19);
        Check(game == 205 && ours >= 28 && ours <= 33, $"300 wounded after 19 days on the march: {game} left in the game, {ours} by our rule, as in the simulation");
        (game, ours) = After(5, 1);
        Check(game == 0 && ours > 0, "a small band is still followed when the game has healed it");
        Check(After(5, 4) == (0, 0), "until our rule has too");

        var party = new HealingWatch("Lord's party", false);
        party.Look(20, 5, Place.March);
        party.Look(45, 5, Place.March);
        Check(party.Ours > 40 && party.Ours <= 50, "newly wounded men are added to our count");
        party.Look(0, 5, Place.March);
        Check(party.Ours == 0, "men who left the party or were captured leave ours too");
        party.Look(10, -25, Place.Town);
        Check(party.OursPerDay == -25 && party.Line(3).Contains("starving"), "a starving party is passed on unchanged, and says so");
        party.Look(35, -25, Place.Town);
        Check(party.Ours == 35, "and those who fall ill count in both");

        var hero = new HealingWatch("My | party\n", true);
        hero.Look(31, 5, Place.Camp);
        System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        string line = hero.Line(12);
        System.Globalization.CultureInfo.CurrentCulture = before;
        Check(line == "day 12 | PLAYER My / party  | camp | wounded: game 31, ours 31 | heals a day: game 5.0, ours 7.8 | assumed 50% of new wounded badly hurt", "one line says it all: " + line);

        var many = Enumerable.Range(1, 30).Select(i => { var w = new HealingWatch("lord " + i, false); w.Look(i, 5, Place.March); return w; }).ToList();
        many.Add(hero); many.Add(new HealingWatch("healthy", false));
        List<string> lines = HealingWatch.Lines(many, 1);
        Check(lines.Count == Tuning.LogParties + 1 && lines[0].Contains("PLAYER") && lines[1].Contains("lord 30 "), "the player comes first, then those with the most wounded, and the rest are left out");

        var random = new Random(9);
        var any = new HealingWatch("any", false);
        bool sound = true;
        for (int i = 0; i < 50000; i++)
        {
            any.Look(random.Next(4) == 0 ? 0 : random.Next(400), random.Next(-30, 60), (Place)random.Next(4));
            sound &= any.Ours >= 0 && !float.IsNaN(any.OursPerDay) && !float.IsInfinity(any.OursPerDay);
        }
        Check(sound, "50,000 random days never break it");
    }
}
