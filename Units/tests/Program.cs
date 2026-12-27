// Offline checks of the unit store. No game needed.
// Usage: OverhaulUnits.Tests [random steps, default 20000] [seed, default 1]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OverhaulUnits;

int failures = 0, passes = 0;
var troops = new TestTroops();

void Check(string what, bool ok, string detail = "")
{
    if (ok) { passes++; Console.WriteLine("PASS " + what); }
    else { failures++; Console.WriteLine("FAIL " + what + (detail.Length > 0 ? ": " + detail : "")); }
}

PartyRoster Roster(string party, params (string Troop, int Men, int Wounded)[] lines)
{
    var r = new PartyRoster(party);
    foreach (var l in lines) r.Lines.Add(new RosterLine(l.Troop, l.Men, l.Wounded));
    return r;
}
PartyRoster Battle(PartyRoster r) { r.AfterBattle = true; return r; }
void Sync(UnitStore s, double day, params PartyRoster[] r) => s.Reconcile(r, troops, day);
string Show(UnitStore s) => string.Join("; ", s.All.Select(u => $"{u.Id} {u.PartyId}/{u.TroopId} {u.Men}/{u.FullStrength} w{u.Wounded} a{u.Away} t{u.Training:0.000}"));

// What must always hold after a reconcile: units add up to the roster, and every unit makes sense.
string Broken(UnitStore s, params PartyRoster[] rosters)
{
    foreach (PartyRoster r in rosters)
    {
        var men = r.Lines.Where(l => l.Men > 0).GroupBy(l => l.TroopId).ToDictionary(g => g.Key, g => (g.Sum(l => l.Men), g.Sum(l => l.Wounded)));
        foreach (string troop in men.Keys.Union(s.All.Where(u => u.PartyId == r.PartyId).Select(u => u.TroopId)))
        {
            (int, int) want = men.TryGetValue(troop, out var m) ? m : (0, 0);
            var units = s.All.Where(u => u.PartyId == r.PartyId && u.TroopId == troop).ToList();
            if ((units.Sum(u => u.Men), units.Sum(u => u.Wounded)) != want) return $"{r.PartyId}/{troop} should be {want}: {Show(s)}";
        }
        if (s.InParty(r.PartyId).Sum(u => u.Men) != men.Values.Sum(m => m.Item1)) return $"{r.PartyId}: the published units don't add up";
    }
    foreach (Unit u in s.All)
        if (u.Men < 0 || u.Men > u.FullStrength || u.Wounded < 0 || u.Wounded > u.Men || u.Away < 0 || u.Away > u.Missing
            || !(u.Training >= 0 && u.Training <= 1) || string.IsNullOrEmpty(u.Name)) return "nonsense in " + u.Id + ": " + Show(s);
    foreach (Unit u in s.All)
        if (u.Path.Length > 0 && !troops.Upgrades(u.TroopId, u.Path)) return u.Id + " remembers a way it can't go: " + Show(s);
    if (s.All.Select(u => u.Name).Distinct().Count() != s.All.Count()) return "two units share a name: " + Show(s);
    return "";
}
void Holds(string what, UnitStore s, params PartyRoster[] r) { string b = Broken(s, r); Check(what, b == "", b); }

// ---- Forming units ----
{
    var s = new UnitStore();
    PartyRoster r = Roster("p", ("emp1", 70, 5), ("bat1", 8, 0));
    Sync(s, 1, r);
    Holds("forming: totals match", s, r);
    Check("forming: split into full units and a rest", string.Join(",", s.InParty("p").Where(u => u.TroopId == "emp1").Select(u => u.Men)) == "30,30,10", Show(s));
    Check("forming: imperial units are numbered, warbands have bynames",
        s.All.First(u => u.TroopId == "emp1").Name == "1st Company" && !s.All.First(u => u.TroopId == "bat1").Name.Contains("Company"));
    string before = Show(s);
    Sync(s, 2, r);
    Check("forming: a second look changes nothing", Show(s) == before);
}

// ---- Casualties ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 60, 0)));
    PartyRoster after = Battle(Roster("p", ("emp1", 50, 7)));
    s.Reconcile(new[] { after }, troops, 2, new Dictionary<int, UnitLosses> { [2] = new UnitLosses { Killed = 10, Wounded = 7 } });
    Holds("known casualties: totals match", s, after);
    Check("known casualties: land on the unit that took them", s.Find(1).Men == 30 && s.Find(1).Wounded == 0 && s.Find(2).Men == 20 && s.Find(2).Wounded == 7, Show(s));
    Check("known casualties: the dead are not awaited", s.All.All(u => u.Away == 0));

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 45, 0)));
    after = Battle(Roster("p", ("emp1", 36, 3)));
    Sync(s, 2, after);
    Holds("unknown casualties: totals match", s, after);
    Check("unknown casualties: shared by size", s.Find(1).Men == 24 && s.Find(2).Men == 12, Show(s));

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    PartyRoster same = Roster("p", ("emp1", 30, 0));
    s.Reconcile(new[] { same }, troops, 2, new Dictionary<int, UnitLosses> { [1] = new UnitLosses { Killed = 9, Routed = 4, Wounded = 9 }, [99] = new UnitLosses { Killed = 5 } });
    Holds("wrong hints: the roster wins", s, same);

    Sync(s, 3, Roster("p", ("emp1", 30, 12)));
    Sync(s, 4, Roster("p", ("emp1", 30, 2)));
    Holds("healing: totals match", s, Roster("p", ("emp1", 30, 2)));
}

// ---- Wiped out, refilled, forgotten ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    Sync(s, 2, Battle(Roster("p")));
    Check("wiped out: kept but not shown", s.All.Count() == 1 && s.InParty("p").Length == 0 && s.Find(1) == null);
    Sync(s, 10, Roster("p", ("emp1", 5, 0)));
    Check("wiped out: refilled under its name", s.Find(1)?.Men == 5 && s.All.Count() == 1, Show(s));
    Sync(s, 11, Battle(Roster("p")));
    Sync(s, 40, Roster("p"));
    Check("wiped out: forgotten in time", !s.All.Any());
    Sync(s, 41, Roster("p", ("emp1", 5, 0)));
    Check("ids are never reused", s.All.Single().Number == 2, Show(s));
}

// ---- Men who leave and come back ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 60, 0)));
    for (int i = 0; i < 10; i++) s.Day("p", troops, true);
    float trained = s.Find(1).Training;
    Sync(s, 2, Roster("p", ("emp1", 0, 0)));
    PartyRoster back = Roster("p", ("emp1", 60, 4));
    Sync(s, 9, back);
    Holds("away and back: totals match", s, back);
    Check("away and back: same units, same training", s.InParty("p").Length == 2 && s.InParty("p").All(u => u.Training == trained && u.Number <= 2), Show(s));
    Sync(s, 10, Roster("p", ("emp1", 30, 0)));
    Sync(s, 40, Roster("p", ("emp1", 30, 0)));
    Check("away too long: no longer awaited", s.All.All(u => u.Away == 0), Show(s));
}

// ---- Newcomers and training ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 20, 0)));
    for (int i = 0; i < 100; i++) s.Day("p", troops, true);
    float drilled = s.Find(1).Training;
    Check("drill stops short of the best", drilled > 0.59f && drilled <= 0.6f, drilled.ToString());
    s.Fought("p", troops, 1);
    Check("battle teaches beyond drill", s.Find(1).Training > drilled);
    float veteran = s.Find(1).Training;
    PartyRoster r = Roster("p", ("emp1", 30, 0));
    Sync(s, 2, r);
    Check("newcomers dilute training", Math.Abs(s.Find(1).Training - (veteran * 20 + UnitRules.StartTraining(1) * 10) / 30) < 1e-5);
    Sync(s, 3, Roster("w", ("bat1", 20, 0)));
    float raw = s.InParty("w")[0].Training;
    for (int i = 0; i < 30; i++) s.Day("w", troops, true);
    Check("warbands don't drill", s.InParty("w")[0].Training == raw);
}

// ---- Upgrades ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    s.Fought("p", troops, 1);
    float training = s.Find(1).Training;
    string name = s.Find(1).Name;
    PartyRoster r = Roster("p", ("emp2", 30, 0));
    Sync(s, 2, r);
    Holds("whole upgrade: totals match", s, r);
    Check("whole upgrade: the unit keeps itself", s.InParty("p").Length == 1 && s.Find(1).TroopId == "emp2" && s.Find(1).Name == name
        && s.Find(1).Training == training && s.Find(1).GearTier == 2, Show(s));

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    Sync(s, 2, Roster("p", ("emp1", 20, 0)));
    Sync(s, 3, Roster("p", ("emp2", 20, 0)));
    Check("whole upgrade: men away in the old troop are no longer awaited", s.All.Single().Away == 0, Show(s));

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("bat1", 20, 6)));
    s.Fought("p", troops, 1);
    training = s.Find(1).Training;
    r = Roster("p", ("bat1", 16, 6), ("bat2", 4, 0));
    Sync(s, 2, r);
    Holds("men rising: totals match", s, r);
    Check("men rising: a small new unit with their experience", s.InParty("p").Length == 2 && s.Find(2).Men == 4 && s.Find(2).TroopId == "bat2" && s.Find(2).Training == training, Show(s));
    r = Roster("p", ("bat1", 19, 0), ("bat2", 1, 0));
    Sync(s, 3, r);
    Holds("demotion: totals match", s, r);

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    r = Battle(Roster("p", ("emp1", 10, 0), ("emp2", 8, 0)));
    s.Reconcile(new[] { r }, troops, 2, new Dictionary<int, UnitLosses> { [1] = new UnitLosses { Killed = 12 } });
    Holds("losses and upgrades together: totals match", s, r);
}

// ---- Promotion ----
{
    // What the game side does to the roster, so the store can be checked against it.
    PartyRoster Raised(PartyRoster r, Rise rise)
    {
        var next = new PartyRoster(r.PartyId);
        foreach (string t in r.Lines.Select(l => l.TroopId).Append(rise.To).Distinct())
        {
            int sign = t == rise.From ? -1 : t == rise.To ? 1 : 0;
            next.Lines.Add(new RosterLine(t, r.Lines.Where(l => l.TroopId == t).Sum(l => l.Men) + sign * rise.Men, r.Lines.Where(l => l.TroopId == t).Sum(l => l.Wounded) + sign * rise.Wounded));
        }
        return next;
    }
    double Skill(UnitStore s) => s.All.Sum(u => (double)u.Men * u.Training);

    // Drilled: as a whole, by training alone.
    var s = new UnitStore();
    PartyRoster r = Roster("p", ("emp1", 60, 7), ("bat1", 4, 0));
    Sync(s, 1, r);
    int second = s.InParty("p").Where(u => u.TroopId == "emp1").Last().Number;
    Check("promotion: fresh men are not ready", s.RiseOf(second, "emp2", troops) == null);
    int days = 0;
    for (; days < 200 && s.RiseOf(second, "emp2", troops) == null; days++) s.Day("p", troops, false);
    Check("promotion: drill gets there, in days not months", days >= 8 && days <= 16, days + " days");
    Check("promotion: only along the troop tree", s.RiseOf(second, "emp3", troops) == null && s.RiseOf(second, "bat2", troops) == null && s.RiseOf(77, "emp2", troops) == null);
    Rise rise = s.RiseOf(second, "emp2", troops);
    string name = s.Find(second).Name;
    float training = s.Find(second).Training;
    Check("promotion: a drilled unit rises whole, wounded too", rise.Whole && rise.Men == 30 && rise.Wounded == s.Find(second).Wounded);
    s.SetPath(second, "emp2", troops);
    Unit now = s.Promote(rise, troops, 20);
    PartyRoster after = Raised(r, rise);
    Holds("promotion: totals match without another look", s, after);
    string settled = Show(s);
    Sync(s, 20, after);
    Check("promotion: the next look changes nothing", Show(s) == settled, settled + " => " + Show(s));
    Check("promotion: this very unit, with its name and training", now.Number == second && s.Find(second).TroopId == "emp2" && s.Find(second).Name == name
        && s.Find(second).Training == training && s.Find(second).GearTier == 2 && s.All.Count(u => u.TroopId == "emp1") == 1, Show(s));
    Check("promotion: the choice was for the old troop", s.Find(second).Path == "");
    Check("promotion: an outdated order is refused", s.Promote(rise, troops, 20) == null && Show(s) == settled);
    Check("promotion: not ready again at once", s.RiseOf(second, "emp3", troops) == null);
    for (int i = 0; i < 2000; i++) s.Day("p", troops, true);
    Check("promotion: drill alone doesn't make the best", s.Find(second).Training < UnitRules.TrainingFor(5, 6) && s.Find(second).Training >= UnitRules.TrainingFor(3, 4));

    // Warbands: proven men step out, after a fight.
    s = new UnitStore();
    r = Roster("w", ("bat1", 20, 3));
    Sync(s, 1, r);
    for (int i = 0; i < 100; i++) s.Day("w", troops, true);
    Check("warband: never rises without a fight", s.RiseOf(1, "bat2", troops) == null);
    int fights = 0;
    for (; fights < 50 && s.RiseOf(1, "bat2", troops) == null; fights++) s.Fought("w", troops, 1);
    Check("warband: rises after a few hard fights", fights >= 2 && fights <= 4, fights + " fights");
    rise = s.RiseOf(1, "bat2", troops);
    double skill = Skill(s);
    training = s.Find(1).Training;
    now = s.Promote(rise, troops, 5);
    after = Raised(r, rise);
    Holds("warband: totals match without another look", s, after);
    Check("warband: a few healthy men make a new small unit", !rise.Whole && rise.Men == 4 && rise.Wounded == 0 && now.Number == 2 && now.Men == 4 && now.TroopId == "bat2"
        && s.Find(1).Men == 16 && s.Find(1).Wounded == 3 && s.Find(1).TroopId == "bat1", Show(s));
    Check("warband: they are the better ones, and take their experience along", now.Training > training && s.Find(1).Training < training && Math.Abs(Skill(s) - skill) < 1e-3, Show(s));
    settled = Show(s);
    Sync(s, 5, after);
    Check("warband: the next look changes nothing", Show(s) == settled);
    Check("warband: the rest must fight again first", s.RiseOf(1, "bat2", troops) == null);
    s.Teach("w", 0.1f);
    rise = s.RiseOf(1, "bat2", troops);
    now = s.Promote(rise, troops, 6);
    after = Raised(after, rise);
    Holds("warband: later men, totals match", s, after);
    Check("warband: later men join those who rose before", now.Number == 2 && now.Men == 7 && s.All.Count() == 2, Show(s));

    s = new UnitStore();
    Sync(s, 1, Roster("w", ("bat1", 5, 1)));
    s.Teach("w", 0.1f);
    rise = s.RiseOf(1, "bat2", troops);
    Check("warband: a handful rises as one", rise != null && rise.Whole && rise.Men == 5 && rise.Wounded == 1);
    s = new UnitStore();
    Sync(s, 1, Roster("w", ("bat1", 20, 18)));
    s.Teach("w", 0.1f);
    Check("warband: the wounded don't step out", s.RiseOf(1, "bat2", troops) == null);

    // Where there are two ways.
    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 0)));
    Check("choice: only real ways are remembered", !s.SetPath(1, "emp3", troops) && s.Find(1).Path == "" && s.SetPath(1, "emp2b", troops) && s.Find(1).Path == "emp2b");
    Unit part = s.Split(1, 10, 2);
    Check("choice: a part goes the same way", part.Path == "emp2b");
    var loaded = new UnitStore();
    Check("choice: saved", UnitSave.Read(loaded, UnitSave.Write(s)) == 0 && loaded.Find(1).Path == "emp2b");
    s.Teach("p", 0.2f);
    loaded = new UnitStore();
    UnitSave.Read(loaded, UnitSave.Write(s));
    Check("blooded: saved", loaded.Find(1).Blooded);
    loaded = new UnitStore();
    Check("save: units from before promotion still load", UnitSave.Read(loaded, new[] { "OverhaulUnits\t1\t8", "7\tp\tempire\temp1\t12\t3\t30\t0.25\t1\t2\t84.5\t1st Company" }) == 0
        && loaded.Find(7).Path == "" && !loaded.Find(7).Blooded && loaded.Find(7).Name == "1st Company");
    rise = s.RiseOf(1, "emp2b", troops);
    s.Promote(rise, troops, 3);
    Holds("choice: totals match", s, Roster("p", ("emp1", 10, 0), ("emp2b", 20, 0)));
}

// ---- Transfers between parties ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 70, 0)), Roster("g"));
    PartyRoster p = Roster("p", ("emp1", 30, 0)), g = Roster("g", ("emp1", 40, 0));
    Sync(s, 2, p, g);
    Holds("garrison: totals match", s, p, g);
    Check("garrison: whole units move", s.All.Count() == 3 && s.InParty("g").Select(u => u.Men).OrderBy(m => m).SequenceEqual(new[] { 10, 30 }), Show(s));
    p = Roster("p", ("emp1", 35, 0)); g = Roster("g", ("emp1", 35, 0));
    Sync(s, 3, p, g);
    Holds("part of a unit: totals match", s, p, g);

    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 30, 10)));
    p = Roster("p", ("emp1", 20, 0)); g = Roster("new", ("emp1", 10, 10));
    Sync(s, 2, p, g);
    Holds("wounded left behind: totals match", s, p, g);
    s.RemoveParty("new");
    Check("party gone: its units go", s.InParty("new").Length == 0 && s.All.All(u => u.PartyId != "new"));
}

// ---- Split, merge, rename, fold ----
{
    var s = new UnitStore();
    PartyRoster r = Roster("p", ("emp1", 30, 6));
    Sync(s, 1, r);
    Unit part = s.Split(1, 26, 2);
    Holds("split: totals match", s, r);
    Check("split: sizes, and healthy men go first", part != null && part.Men == 26 && part.Wounded == 2 && s.Find(1).Wounded == 4, Show(s));
    Check("split: refuses nonsense", s.Split(1, 0, 2) == null && s.Split(1, 4, 2) == null && s.Split(77, 1, 2) == null);
    Check("merge: works when there is room", s.Merge(part.Number, 1));
    Holds("merge: totals match", s, r);
    Sync(s, 3, Roster("p", ("emp1", 60, 0), ("bat1", 5, 0)));
    Check("merge: refuses when full, mixed or itself", !s.Merge(part.Number, 3) && !s.Merge(3, 4) && !s.Merge(3, 3), Show(s));
    s.Rename(3, "The\tOld\nGuard");
    Check("rename: cleaned of separators", s.Find(3).Name == "The Old Guard");

    s = new UnitStore();
    r = Roster("w", ("bat1", 20, 0));
    Sync(s, 1, r);
    s.Split(1, 5, 1);
    s.Day("w", troops, false);
    Holds("fold: totals match", s, r);
    Check("fold: weak warbands regroup", s.InParty("w").Length == 1, Show(s));
    s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 20, 0)));
    s.Split(1, 5, 1);
    s.Day("p", troops, false);
    Check("fold: drilled units hold their places", s.InParty("p").Length == 2);
}

// ---- Saving ----
{
    CultureInfo old = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // decimal commas must not matter
    var s = new UnitStore();
    Sync(s, 1.25, Roster("p", ("emp1", 47, 3), ("bat2", 6, 1)), Roster("g", ("emp1", 12, 0)));
    s.Fought("p", troops, 0.37);
    Sync(s, 2.5, Roster("p", ("emp1", 40, 3)));
    List<string> lines = UnitSave.Write(s);
    var t = new UnitStore();
    int bad = UnitSave.Read(t, lines);
    Check("save: round trip", bad == 0 && UnitSave.Write(t).SequenceEqual(lines) && Show(t) == Show(s));
    Check("save: published after loading", t.InParty("p").Length == s.InParty("p").Length);
    int next = s.All.Max(u => u.Number) + 1;
    Sync(t, 3, Roster("p", ("emp1", 40, 3), ("vla1", 1, 0)));
    Check("save: numbering goes on", t.All.Max(u => u.Number) == next, Show(t));

    var damaged = new List<string>(lines) { "rubbish", null, lines[1], "9\tp\tempire\temp1\t99\t0\t30\t0\t1\t0\t1\tToo many" };
    damaged[2] = damaged[2].Replace("\t", ";");
    t = new UnitStore();
    bad = UnitSave.Read(t, damaged);
    PartyRoster now = Roster("p", ("emp1", 40, 3)), garrison = Roster("g", ("emp1", 12, 0));
    Sync(t, 3, now, garrison);
    Check("damaged save: bad lines counted", bad == 5, bad.ToString());
    Holds("damaged save: healed by the next look", t, now, garrison);
    Check("empty save", UnitSave.Read(new UnitStore(), null) == 0 && UnitSave.Read(new UnitStore(), new List<string>()) == 0);
    CultureInfo.CurrentCulture = old;
}

// ---- Soldiers in a battle ----
{
    var s = new UnitStore();
    Sync(s, 1, Roster("p", ("emp1", 40, 5), ("bat1", 3, 0)));
    int one = s.InParty("p").First(u => u.TroopId == "emp1").Number, two = one + 1;
    var roll = new BattleRoll(s);
    roll.StartField();
    for (int a = 0; a < 35; a++) roll.Place(a, "p", "emp1");
    int healthyFirst = s.Find(one).Men - s.Find(one).Wounded;
    Check("roll: units fill one after the other", Enumerable.Range(0, 35).Count(a => roll.UnitOf(a) == one) == healthyFirst && Enumerable.Range(0, healthyFirst).All(a => roll.UnitOf(a) == one));
    Check("roll: strangers have no unit", roll.Place(90, "p", "vla1") == 0 && roll.Place(91, "x", "emp1") == 0 && roll.UnitOf(500) == 0);
    for (int a = 0; a < 6; a++) roll.Killed(a);
    roll.Wounded(34);
    roll.Killed(500);
    roll.StartField();
    for (int a = 0; a < 28; a++) roll.Place(a, "p", "emp1");
    Check("roll: a second stage counts the fallen", Enumerable.Range(0, 28).Count(a => roll.UnitOf(a) == one) == healthyFirst - 6);
    PartyRoster after = Battle(Roster("p", ("emp1", 34, 6), ("bat1", 3, 0)));
    s.Reconcile(new[] { after }, troops, 2, roll.Losses);
    Holds("roll: totals match after the battle", s, after);
    Check("roll: the first unit took the deaths", s.Find(one).Men == 24 && s.Find(two).Men == 10, Show(s));
    roll.StartField();
    roll.Place(1, "p", "emp1");
    roll.Killed(1);
    roll.Settle(new[] { "p" });
    Check("roll: losses are kept while the party still fights", roll.Losses.Count > 0 && roll.UnitOf(1) == 0);
    roll.Settle(new string[0]);
    Check("roll: cleared", roll.Losses.Count == 0);
}

LogicTests.Run(Check, troops);

// ---- A long random campaign ----
{
    int steps = args.Length > 0 ? int.Parse(args[0]) : 20000, seed = args.Length > 1 ? int.Parse(args[1]) : 1;
    var rng = new Random(seed);
    string[] parties = { "main", "clan", "garrison" };
    string[] types = { "emp1", "emp2", "emp2b", "emp3", "bat1", "bat2", "vla1", "looter", "merc" };
    var truth = parties.ToDictionary(p => p, p => types.ToDictionary(t => t, t => new[] { 0, 0 }));
    var fought = new HashSet<string>();
    var s = new UnitStore();
    var roll = new BattleRoll(s);
    string broken = "";
    int most = 0, risen = 0, told = 0;
    var watch = System.Diagnostics.Stopwatch.StartNew();

    int[] Line(string p, string t) => truth[p][t];
    void Take(int[] line, int men) { line[0] -= men; line[1] = Math.Min(line[1], line[0]); }
    PartyRoster Now(string p)
    {
        var r = new PartyRoster(p) { AfterBattle = fought.Contains(p) };
        foreach (string t in types.OrderBy(_ => rng.Next())) if (truth[p][t][0] > 0) r.Lines.Add(new RosterLine(t, truth[p][t][0], truth[p][t][1]));
        return r;
    }

    for (int step = 0; step < steps && broken == ""; step++)
    {
        for (int moves = rng.Next(1, 4); moves > 0; moves--)
        {
            string p = parties[rng.Next(parties.Length)], t = types[rng.Next(types.Length)];
            int[] line = Line(p, t);
            switch (rng.Next(10))
            {
                case 0: case 1: if (truth[p].Values.Sum(l => l[0]) < 250) line[0] += rng.Next(1, 25); break; // recruits
                case 2: Take(line, rng.Next(0, line[0] + 1)); break; // desertion, dismissal
                case 3: line[1] = rng.Next(0, line[0] + 1); break; // wounds or healing
                case 4: // promotion
                    string up = types.FirstOrDefault(x => troops.Upgrades(t, x));
                    if (up == null) break;
                    int n = rng.Next(0, line[0] - line[1] + 1);
                    line[0] -= n; Line(p, up)[0] += n;
                    break;
                case 5: case 6: // men move to another party
                    int[] other = Line(parties[rng.Next(parties.Length)], t);
                    int go = rng.Next(0, line[0] + 1), hurt = Math.Min(go, rng.Next(0, line[1] + 1));
                    hurt = Math.Max(hurt, go - (line[0] - line[1]));
                    line[0] -= go; line[1] -= hurt; other[0] += go; other[1] += hurt;
                    break;
                case 7: foreach (int[] l in truth[p].Values) { l[0] = 0; l[1] = 0; } fought.Add(p); break; // destroyed
                default: // a battle, played or not
                    fought.Add(p);
                    bool played = rng.Next(2) == 0;
                    if (played) roll.StartField();
                    int agent = 0;
                    foreach (string type in types)
                    {
                        int[] l = Line(p, type);
                        for (int man = l[0] - l[1]; man > 0; man--, agent++)
                        {
                            if (played) roll.Place(agent, p, type);
                            int fate = rng.Next(10);
                            if (fate == 0) { l[0]--; if (played) roll.Killed(agent); }
                            else if (fate == 1) { l[0]--; if (played) roll.Routed(agent); }
                            else if (fate <= 3) { l[1]++; if (played) roll.Wounded(agent); }
                        }
                    }
                    break;
            }
        }
        double day = step * 0.3;
        if (rng.Next(4) == 0) continue; // several changes pile up unseen
        PartyRoster[] now = parties.Select(Now).ToArray();
        s.Reconcile(now, troops, day, roll.Losses);
        roll.Settle(new string[0]);
        foreach (string p in fought) s.Fought(p, troops, rng.NextDouble());
        fought.Clear();

        // From here to the promotions men only change units, so what is told must explain every unit's numbers.
        Dictionary<int, int> count = s.All.ToDictionary(u => u.Number, u => u.Men);
        Action<int, int, int> tell = (a, b, n) => { count[a] = count.GetValueOrDefault(a) - n; count[b] = count.GetValueOrDefault(b) + n; told += n; };
        s.MenMoved += tell;
        var all = s.All.ToList();
        most = Math.Max(most, all.Count);
        if (all.Count > 1 && rng.Next(3) == 0) s.Merge(all[rng.Next(all.Count)].Number, all[rng.Next(all.Count)].Number);
        if (all.Count > 0 && rng.Next(3) == 0) s.Split(all[rng.Next(all.Count)].Number, rng.Next(1, 20), day);
        if (rng.Next(3) == 0) foreach (string p in parties) s.Day(p, troops, rng.Next(2) == 0);
        // Units rise: the roster and the store change side by side, and must agree without another look.
        foreach (Unit u in all.Where(_ => rng.Next(2) == 0))
        {
            foreach (string up in types)
            {
                if (rng.Next(3) == 0) s.SetPath(u.Number, up, troops);
                Rise rise = s.RiseOf(u.Number, up, troops);
                if (rise == null) continue;
                Unit unit = s.All.First(x => x.Number == rise.Number);
                int before = s.All.Sum(x => x.Men);
                int[] from = Line(unit.PartyId, rise.From), to = Line(unit.PartyId, up);
                from[0] -= rise.Men; from[1] -= rise.Wounded; to[0] += rise.Men; to[1] += rise.Wounded;
                if (s.Promote(rise, troops, day) == null) broken = "a rise was refused";
                if (s.All.Sum(x => x.Men) != before) broken = "a promotion made or lost men";
                risen += rise.Men;
                break;
            }
        }
        s.MenMoved -= tell;
        foreach (Unit u in s.All) if (broken == "" && count.GetValueOrDefault(u.Number) != u.Men) broken = $"{u.Id} has {u.Men} men, but was told of {count.GetValueOrDefault(u.Number)}";
        if (broken == "" && count.Any(c => c.Value != 0 && s.All.All(u => u.Number != c.Key))) broken = "men were told to be in a unit that is gone";
        now = parties.Select(Now).ToArray();
        if (broken == "") broken = Broken(s, now);
        if (rng.Next(20) == 0)
        {
            List<string> lines = UnitSave.Write(s);
            var loaded = new UnitStore();
            if (UnitSave.Read(loaded, lines) != 0 || !UnitSave.Write(loaded).SequenceEqual(lines)) broken = "save round trip differs at step " + step;
            s = loaded;
            roll = new BattleRoll(s);
        }
        if (broken == "") broken = Broken(s, now);
        string quiet = Show(s);
        s.Reconcile(now.Select(r => { r.AfterBattle = false; return r; }).ToArray(), troops, day);
        if (broken == "" && Show(s) != quiet) broken = "a second look changed something at step " + step + ": " + quiet + " => " + Show(s);
        if (broken != "") broken = "step " + step + ", seed " + seed + ": " + broken;
    }
    Check($"random campaign of {steps} steps (up to {most} units, {risen} men promoted, {told} told to have changed units, {watch.ElapsedMilliseconds} ms)", broken == "" && (risen > 0 || steps < 1000), broken);
}

Console.WriteLine($"{passes} passed, {failures} failed");
return failures == 0 ? 0 : 1;

public sealed class TestTroops : ITroops
{
    private readonly Dictionary<string, TroopInfo> _all = new Dictionary<string, TroopInfo>
    {
        ["emp1"] = new TroopInfo { CultureId = "empire", Tier = 1 }, ["emp2"] = new TroopInfo { CultureId = "empire", Tier = 2 },
        ["emp2b"] = new TroopInfo { CultureId = "empire", Tier = 2 }, ["emp3"] = new TroopInfo { CultureId = "empire", Tier = 3 }, ["bat1"] = new TroopInfo { CultureId = "battania", Tier = 1 },
        ["bat2"] = new TroopInfo { CultureId = "battania", Tier = 2 }, ["vla1"] = new TroopInfo { CultureId = "vlandia", Tier = 1 },
        ["looter"] = new TroopInfo { CultureId = "looters", Tier = 1 }, ["sword"] = new TroopInfo { CultureId = "vlandia", Tier = 3, Hired = true }, // "merc" stays unknown on purpose
    };

    public TroopInfo Find(string troopId) => _all.TryGetValue(troopId, out TroopInfo t) ? t : null;
    public bool Upgrades(string from, string to) => (from, to) is ("emp1", "emp2") or ("emp1", "emp2b") or ("emp2", "emp3") or ("bat1", "bat2") or ("looter", "vla1");
}
