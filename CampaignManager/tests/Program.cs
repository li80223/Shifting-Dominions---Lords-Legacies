using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OverhaulCampaignManager.Rules;

static partial class Program
{
    static int _failed, _passed;
    static void Check(bool ok, string what)
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
    }

    static bool Near(float a, float b) => Math.Abs(a - b) < 0.02f;
    static WorldReading World(params float[] sizes) =>
        new WorldReading(0, sizes.Select((s, i) => new Power("k" + i, 0, (int)s, s * 100)));

    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "sim") { Simulation.PrintAll(); return 0; }
        TheWorld();
        ThePlayer();
        TheLimits();
        TheHistory();
        TheReadings();
        TheTools();
        ThePacing();
        TheDirector();
        TheSickness();
        TheRecorder();
        TheSimulation();
        Console.WriteLine($"{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    static void TheWorld()
    {
        Check(Near(World(10, 10, 10, 10, 10, 10).EffectivePowers, 6), "six equal kingdoms count as six powers");
        WorldReading half = World(50, 10, 10, 10, 10, 10);
        Check(Near(half.EffectivePowers, 3.33f) && half.Largest == "k0" && Near(half.LargestShare, 0.5f), "one with half and five small ones count as 3.3");
        Check(World(10, 10, 10, 10, 10, 1, 1).EffectivePowers < 5.5f, "tiny remnants hardly count");
        Check(Near(World(10).EffectivePowers, 1), "a united world is one power");
        Check(World().EffectivePowers == 0 && World().Largest == null, "no powers at all is no error");
        Check(Near(new WorldReading(0, new[] { new Power("a", 1, 0, 0), new Power("b", 0, 2, 0) }).EffectivePowers, 2), "a town counts as two castles, and no soldiers anywhere is no error");
        var unlike = new WorldReading(0, new[] { new Power("landed", 5, 0, 0), new Power("armed", 0, 0, 1000) });
        Check(Near(unlike.LargestShare, 0.5f), "land and soldiers weigh the same");

        Check(World(10, 10, 10, 10, 10, 10).Judge() == WorldState.Open, "six equal kingdoms are an open world");
        Check(World(10, 10, 10, 10).Judge() == WorldState.Narrowing, "four are narrowing");
        Check(World(10, 10).Judge() == WorldState.OneSided, "two are one-sided");
        Check(World(60, 8, 8, 8, 8, 8).Judge() == WorldState.OneSided, "more than half in one hand is one-sided");
        Check(World(10, 10, 10, 10).Judge(3) == WorldState.Open, "a story that calls for fewer powers is not resisted");
        Check(World(90, 5, 5).Judge(1) == WorldState.Open, "nor is a story of unification");
    }

    static void ThePlayer()
    {
        PlayerReading Day(float day, int men = 5, int best = 100, float purse = 0.1f, bool land = false, bool captive = false) =>
            new PlayerReading(day, men, best, purse, land, captive);

        Check(!Day(0, men: 3, best: 10).IsStranded, "a new campaign is never ruined");
        Check(!Day(0, purse: 1).IsStranded, "someone with gold can recover");
        Check(!Day(0, land: true).IsStranded, "someone with land can recover");
        Check(!Day(0, men: 40).IsStranded, "a lost battle is not ruin");
        Check(Day(0).IsStranded, "no men, no gold and no land is");

        Check(!Player.CannotRecover(new[] { Day(0), Day(7) }), "a week of it is not enough");
        Check(Player.CannotRecover(new[] { Day(0), Day(7), Day(14) }), "two weeks are");
        Check(!Player.CannotRecover(new[] { Day(0), Day(7), Day(14, men: 40), Day(21) }), "recovering starts the count again");
        Check(!Player.CannotRecover(new[] { Day(0), Day(7), Day(14, captive: true), Day(21, captive: true) }), "a captive is left to the game");
        Check(Player.CannotRecover(new[] { Day(0), Day(7), Day(14, captive: true), Day(21), Day(28) }), "captivity pauses the count and doesn't reset it");
        Check(!Player.CannotRecover(new PlayerReading[0]), "no readings, no verdict");
    }

    static void TheLimits()
    {
        var none = new List<SteeringEvent>();
        string Why(Tool tool, float day, IReadOnlyCollection<SteeringEvent> past, Setting setting = Setting.Gentle, string cause = "hunger") =>
            Limits.WhyNot(tool, cause, day, setting, past);
        SteeringEvent Past(Tool tool, float day, float? end) => new SteeringEvent(tool, "hunger", "town_ES1", day, Limits.EarliestStart(day)) { EndDay = end };

        Check(Why(Tool.Raiders, 200, none) == null, "with a cause and a quiet past, it may begin");
        Check(Why(Tool.Raiders, 200, none, Setting.Off) != null && Why(Tool.SaviourArmy, 200, none, Setting.Watch) != null, "Off and Watch never act");
        Check(Why(Tool.Raiders, 200, none, cause: " ") != null, "nothing happens without a cause");
        Check(Why(Tool.Epidemic, 50, none) != null && Why(Tool.SaviourArmy, 50, none) == null, "the first year is quiet, except for help");

        var raid = new[] { Past(Tool.Raiders, 200, 220) };
        Check(Why(Tool.Epidemic, 230, raid) != null && Why(Tool.Epidemic, 243, raid) == null, "large events keep their distance");
        Check(Why(Tool.CampSickness, 230, raid) == null, "a small one may come between");
        Check(Why(Tool.Raiders, 270, raid) != null && Why(Tool.Raiders, 285, raid) == null, "the same tool waits longer");
        Check(Why(Tool.Epidemic, 222, raid, Setting.Harsh) == null, "Harsh halves the pauses");
        Check(Why(Tool.RebelKingdom, 400, new[] { Past(Tool.Epidemic, 200, null) }) != null, "one large event at a time");
        Check(Limits.EarliestStart(100) >= 105, "a sign comes days before the event");
    }

    static void TheHistory()
    {
        var events = new List<LoggedEvent>
        {
            new LoggedEvent { Day = 12.5f, Module = "OverhaulUnits", Kind = "unit.wiped_out", Place = "town_ES1", Actor = "lord_1_1", Target = "u12", Amount = 30, Details = "First\tCohort\\n \n lost" },
            new LoggedEvent { Day = 90, Module = "Game", Kind = "kingdom.destroyed", Target = "sturgia", Landmark = true },
        };
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // decimal comma
        List<string> lines = HistoryText.Write(events);
        List<LoggedEvent> back = HistoryText.Read(lines, out int bad);
        CultureInfo.CurrentCulture = before;

        Check(bad == 0 && back.Count == 2, "every event comes back");
        Check(back[0].Details == events[0].Details && back[0].Day == 12.5f && back[0].Amount == 30 && back[0].Target == "u12", "unchanged, with odd characters and on any computer's language");
        Check(back[1].Landmark && back[1].Place == null && back[1].Details == null, "landmarks stay landmarks, and what was empty stays empty");
        Check(lines.All(l => !l.Contains('\n')), "one line each");

        lines.Insert(1, "rubbish"); lines.Add(null); lines[2] += "\ta later version's field";
        back = HistoryText.Read(lines, out bad);
        Check(bad == 2 && back.Count == 2, "damaged lines are skipped, extra fields ignored");
        Check(HistoryText.Read(null, out bad).Count == 0 && bad == 0, "a save from before the module is no error");

        LoggedEvent E(float day, string kind, float amount, bool landmark = false, string place = "a") => new LoggedEvent { Day = day, Module = "M", Kind = kind, Amount = amount, Landmark = landmark, Place = place };
        var store = new HistoryStore();
        foreach (LoggedEvent e in new[] { E(10, "men", 3), E(300, "men", 1), E(20, "men", 4), E(20, "men", 5, place: "b"), E(100, "men", 6), E(15, "king", 1, true) }) store.Add(e);
        Check(store.All.Select(e => e.Day).SequenceEqual(new float[] { 10, 15, 20, 20, 100, 300 }) && store.Since(20, "men").Count == 4, "the history is in order and can be asked by day and kind");
        Check(!store.Add(new LoggedEvent { Module = "M" }) && !store.Add(E(1, "men", float.NaN)), "what says too little isn't kept");
        store.Trim(301);
        float first = store.Since(0, "men.sum").Where(e => e.Place == "a" && e.Day < 84).Sum(e => e.Amount);
        Check(first == 7 && store.Since(0, "men").Count == 1 && store.Since(0, "king").Count == 1, "old events become sums per season and place, landmarks stay");
        int count = store.All.Count; float sum = store.All.Sum(e => e.Amount);
        store.Trim(302);
        Check(store.All.Count == count && store.All.Sum(e => e.Amount) == sum && sum == 20, "trimming again changes nothing, and nothing is lost from the sums");
        for (int i = 0; i < Tuning.MostEvents + 50; i++) store.Add(E(400, "men", 1));
        store.Trim(401);
        Check(store.All.Count == Tuning.MostEvents && store.Since(0, "king").Count == 1, "it never grows past its limit");
    }
}
