// Checks of the planned rules that aren't all joined to the game yet. No game needed.
using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulUnits;

public static partial class LogicTests
{
    private static Action<string, bool, string> _check;
    private static void Check(string what, bool ok, object detail = null) => _check(what, ok, detail?.ToString() ?? "");

    public static void Run(Action<string, bool, string> check, ITroops troops)
    {
        _check = check;
        Depots(troops);
        Recovery();
        Regrouping(troops);
        LossShares(troops);
        SettingsFile();
        Recruits(troops);
        Follow();
        Advancing(troops);
        Moves(troops);
        ManyParties();
    }

    private static UnitStore Store(ITroops troops, string party, params (string, int, int)[] lines)
    {
        var s = new UnitStore();
        var r = new PartyRoster(party);
        foreach (var (t, m, w) in lines) r.Lines.Add(new RosterLine(t, m, w));
        s.Reconcile(new[] { r }, troops, 0);
        return s;
    }

    private static void Depots(ITroops troops)
    {
        var town = new Place { Id = "t", CultureId = "empire", Kind = PlaceKind.Town, Relation = Relation.Own, Wealth = 3000, DaysAway = 2 };
        var d = new DepotStore();
        DepotOffer Ask(Place p, int missing, int gold = 100000, int unit = 1, UnitStyle style = UnitStyle.Drilled, int tier = 1) =>
            d.Offer(unit, "empire", style, tier, missing, p, "me", 10, 40, gold);
        Place Like(Action<Place> change)
        {
            var p = new Place { Id = "x", CultureId = "empire", Kind = PlaceKind.Town, Relation = Relation.Friendly, Wealth = 3000 };
            change(p);
            return p;
        }

        Check("depot: a town offers what a unit lacks", Ask(town, 12).Men == 12 && Ask(town, 12).Price == 360, Ask(town, 12).Price);
        Check("depot: no more men than the town has", Ask(town, 70).Men == 30, Ask(town, 70).Men);
        Check("depot: no more than the purse pays for", Ask(town, 12, 100).Men == 3 && Ask(town, 12, 100).Price <= 100 && Ask(town, 12, 5).Men == 0);
        Check("depot: not from enemies, strangers, besieged places or foreign friends", new[] { Like(p => p.Relation = Relation.Hostile), Like(p => p.Relation = Relation.Neutral),
            Like(p => p.Closed = true), Like(p => p.CultureId = "vlandia") }.All(p => Ask(p, 5).Men == 0 && Ask(p, 5).Refused != ""));
        Check("depot: own land of another culture gives a third", Ask(Like(p => { p.CultureId = "vlandia"; p.Relation = Relation.Own; }), 40).Men == 10);
        Place village = Like(p => { p.Kind = PlaceKind.Village; p.Wealth = 400; });
        Check("depot: villages send levies but drill nobody", Ask(village, 10).Men == 0 && Ask(village, 10, style: UnitStyle.Levied).Men == 10);
        Check("depot: warbands and hired men don't queue", Ask(town, 5, style: UnitStyle.Warband).Men == 0 && Ask(town, 5, style: UnitStyle.Hired).Men == 0);
        Check("depot: levies come sooner and cheaper", Ask(town, 10, style: UnitStyle.Levied).LastDays < Ask(town, 10).LastDays && Ask(town, 10, style: UnitStyle.Levied).Price < Ask(town, 10).Price);
        Check("depot: supply from Technology counts, else prosperity", Ask(Like(p => p.TroopTier = 1), 5, tier: 4).LastDays > Ask(Like(p => p.TroopTier = 4), 5, tier: 4).LastDays
            && Like(p => { }).BestTier == 3 && Like(p => p.TroopTier = 0).BestTier == 0);
        Check("depot: a ruined town has nobody to send", Ask(Like(p => p.Devastation = 1), 5).Men == 0);
        Check("depot: the best offer is the one that fills up soonest", DepotStore.Best(new[] { Ask(Like(p => { p.Id = "far"; p.DaysAway = 30; }), 12), Ask(town, 12), Ask(village, 12) }).PlaceId == "t"
            && DepotStore.Best(new[] { Ask(village, 12) }) == null);

        // The whole way: losses, order, wait, collection.
        UnitStore s = Store(troops, "p", ("emp1", 18, 0));
        DepotOffer o = Ask(town, 12);
        Detachment order = d.Accept(o, 1, "emp1", "empire", UnitStyle.Drilled, 1, town, "me", 10);
        Check("depot: nothing is ordered twice", Ask(town, 12).Men == 0 && d.WaitingFor(1) == 12);
        Check("depot: the town's men are used up, and grow back", Math.Abs(d.Pool(town, 10) - 18) < 1e-6 && d.Pool(town, 20) > 25 && d.Pool(town, 500) == 30);
        Check("depot: ready one after the other", order.Ready(13.9) == 0 && order.Ready(15) == 3 && order.Ready(18) == 12 && order.Ready(90) == 12, order.Ready(15));
        Arrival first = d.Take(order.Number, 100, 15);
        s.Reinforce(first.Unit, "p", first.TroopId, first.Men, first.Training, troops, 15);
        Check("depot: men join the unit that asked", s.Find(1).Men == 21 && s.InParty("p").Length == 1 && first.Training > UnitRules.StartTraining(1));
        List<string> lines = d.Write();
        var loaded = new DepotStore();
        Check("depot: saved", loaded.Read(lines) == 0 && loaded.Write().SequenceEqual(lines) && loaded.WaitingFor(1) == 9);
        Check("depot: damaged lines are counted, not fatal", loaded.Read(lines.Concat(new[] { "D\tx", null, "?" }).ToList()) == 3 && loaded.WaitingFor(1) == 9);
        Arrival rest = d.Take(order.Number, 100, 60);
        s.Reinforce(rest.Unit, "p", rest.TroopId, rest.Men, rest.Training, troops, 60);
        Check("depot: collected once, then gone", s.Find(1).Men == 30 && d.Take(order.Number, 100, 60) == null && !d.All.Any());
        Check("depot: men who waited have drilled meanwhile", rest.Training > first.Training && rest.Training <= 0.6f);

        // Wounded and trainees.
        s = Store(troops, "p", ("emp1", 30, 10));
        Check("depot: only men the unit has can stay behind", !s.SendOff(1, 0, 11, 1) && !s.SendOff(1, 21, 0, 1) && s.SendOff(1, 0, 10, 1) && s.Find(1).Men == 20 && s.Find(1).Wounded == 0 && s.All.First().Away == 0);
        Detachment hurt = d.Leave(Waiting.Wounded, 1, "emp1", "empire", 10, 0.4f, town, "me", 1);
        Check("depot: the wounded heal by and by", hurt.Ready(1.5) == 0 && hurt.Ready(6) == 5 && hurt.Ready(11) == 10 && hurt.TrainingAt(11, 5) == 0.4f);
        d.Close("t", true, 6);
        Check("depot: a siege stops everything", hurt.Ready(30) == 0);
        d.Close("t", false, 30);
        Check("depot: and it goes on afterwards", hurt.Ready(30) == 5 && hurt.Ready(35) == 10);
        Detachment pupils = d.Leave(Waiting.Trainees, 1, "emp1", "empire", 10, 0.15f, town, "me", 30);
        Check("depot: trainees improve and can be fetched at any time", pupils.Ready(30) == 10 && pupils.TrainingAt(37, 10) > 0.25f);
        Check("depot: room is limited", d.Leave(Waiting.Trainees, 1, "emp1", "empire", 71, 0.15f, town, "me", 30) == null);
        Check("depot: upkeep is half a wage a day", d.Upkeep("me", 30, _ => 3) == 30, d.Upkeep("me", 30, _ => 3));
        int lost = d.Fell("t", "me", new Place { Id = "safe", DaysAway = 3 }, 37);
        Check("depot: when it falls half get away, not the wounded", lost == 15 && d.All.Single().PlaceId == "safe" && d.All.Single().Men == 5 && d.All.Single().TrainingAt(40, 5) > 0.25f, lost);
        Check("depot: uncollected men go home in the end", d.Forget(60) == 0 && d.Forget(99) == 5 && !d.All.Any());
        s = Store(troops, "p", ("emp1", 28, 0));
        s.Reinforce(1, "p", "emp1", 5, 0.5f, troops, 2);
        s.Reinforce(77, "p", "emp2", 5, 0.5f, troops, 2);
        Unit own = s.Form("p", "emp2", 40, 0.2f, troops, 2);
        Check("arrivals: what a unit can't take goes elsewhere, and new units stand alone", s.Find(1).Men == 30 && s.Find(2).Men == 3 && s.Find(3).Men == 5
            && own.Number == 4 && own.Men == 30 && s.Find(5).Men == 10);
    }

    private static void Recovery()
    {
        var place = new Place { Id = "t", Kind = PlaceKind.Town, Relation = Relation.Own };
        Detachment Hurt(DepotStore into, double days, bool serious = false) => into.Leave(Waiting.Wounded, 1, "emp1", "empire", 10, 0.4f, place, "me", 0, days, serious);
        double no = double.PositiveInfinity;

        Check("recovery: the default is an average of five days", Enumerable.Range(0, 14).All(t => Hurt(new DepotStore(), UnitRules.DepotRecovery).Ready(t) == Math.Min(10, t)));
        var d = new DepotStore();
        Detachment h = Hurt(d, no);
        Check("recovery: infinity means they wait, with no date and nobody lost", new[] { 0.0, 1, 50, 1e6, 1e300 }.All(t => h.Ready(t) == 0 && h.Present(t) == 10 && h.TrainingAt(t, 1) == 0.4f)
            && double.IsPositiveInfinity(h.LastDay) && d.Forget(1e6) == 0 && d.Take(h.Number, 10, 1e6) == null && d.WaitingFor(1) == 10);
        d.Care("t", _ => 5, 100);
        Check("recovery: starts once there is care", h.Ready(100) == 0 && h.Ready(104) == 4 && h.Ready(110) == 10 && h.LastDay == 110);

        d = new DepotStore();
        h = Hurt(d, 5);
        d.Care("t", _ => no, 3.5);
        Check("recovery: when it stops, the fit can still be fetched and the rest wait", h.Ready(3.5) == 3 && h.Ready(500) == 3 && d.Take(h.Number, 10, 60).Men == 3 && h.Ready(500) == 0 && h.Left == 7);
        List<string> lines = d.Write();
        var loaded = new DepotStore();
        Check("recovery: a standstill is saved", loaded.Read(lines) == 0 && loaded.Write().SequenceEqual(lines) && !lines.Any(l => l.Contains("Infinity") || l.Contains("\u221e"))
            && double.IsPositiveInfinity(loaded.All.Single().LastDay));
        for (int day = 60; day < 70; day++) loaded.Care("t", _ => no, day);
        loaded.Care("t", _ => 5, 70);
        for (int day = 70; day < 75; day++) loaded.Care("t", _ => 5, day);
        h = loaded.All.Single();
        Check("recovery: goes on where it stopped, half-healed men included", h.Ready(70.5) == 1 && h.Ready(72.5) == 3 && h.Ready(76.5) == 7 && h.LastDay == 76.5, h.LastDay);
        loaded.Care("t", _ => 10, 72.5);
        Check("recovery: worse care slows down only what is left", h.Ready(72.5) == 3 && h.Ready(74.5) == 4 && h.Ready(80.5) == 7);
        loaded.Close("t", true, 74.5);
        loaded.Care("t", _ => no, 76);
        loaded.Care("t", _ => 5, 80);
        loaded.Close("t", false, 90);
        Check("recovery: a siege and care that comes and goes don't upset each other", h.Ready(90) == 4 && h.Ready(93) == 7, h.Ready(90) + "," + h.Ready(93));

        d = new DepotStore();
        Detachment light = Hurt(d, 5), bad = Hurt(d, 5, true);
        d.Care("t", serious => serious ? no : 1, 0);
        Check("recovery: serious wounds are asked about on their own", light.Ready(2) == 10 && bad.Ready(2) == 0);
        Check("recovery: nonsense does no harm", new[] { double.NaN, 0, -3, double.NegativeInfinity, float.MaxValue }.All(v => { Detachment x = Hurt(new DepotStore(), v);
            return x.PerDay >= 0 && !double.IsNaN(x.LastDay) && x.Ready(1e6) >= 0 && x.Ready(1e6) <= 10; }) && Hurt(new DepotStore(), double.NaN).Ready(5) == 5);
    }

    private static void Regrouping(ITroops troops)
    {
        UnitStore s = Store(troops, "w", ("bat1", 20, 0), ("sword", 10, 0), ("emp1", 5, 0));
        var after = new PartyRoster("w") { AfterBattle = true };
        after.Lines.Add(new RosterLine("bat1", 4)); after.Lines.Add(new RosterLine("sword", 10)); after.Lines.Add(new RosterLine("emp1", 5));
        s.Reconcile(new[] { after }, troops, 10);
        var now = new PartyNow { ClanTier = 0, Room = 100, PaidDays = 0 };
        int came = 0, firstDay = 0;
        for (int day = 11; day < 60; day++)
            foreach (Arrival a in Regroup.Daily(s.All, troops, now, day))
            {
                if (firstDay == 0) firstDay = day;
                came += a.Men;
                s.Reinforce(a.Unit, "w", a.TroopId, a.Men, a.Training, troops, day);
            }
        Check("regroup: a broken warband recovers half its strength, not more", came == 6 && s.Find(1).Men == 10, came);
        Check("regroup: after some quiet days", firstDay == 15, firstDay);
        Check("regroup: faster at home and with a name", Enumerable.Range(1, 30).Sum(q => Regroup.Stragglers(1, 200, q, 4, true)) > 2 * Enumerable.Range(1, 30).Sum(q => Regroup.Stragglers(1, 200, q, 0, false)));
        Check("regroup: a small band was never big, and the dead don't return", Regroup.Stragglers(4, 4, 20, 6, true) == 0 && Regroup.Stragglers(0, 20, 20, 6, true) == 0);
        s = Store(troops, "w", ("bat1", 20, 0));
        s.Split(1, 10, 0);
        Check("regroup: splitting a band doesn't breed men", Enumerable.Range(1, 40).All(q => Regroup.Daily(s.All, troops, now, q).Count == 0));
        var loaded = new UnitStore();
        UnitSave.Read(loaded, UnitSave.Write(s));
        Check("regroup: the most it ever had is saved", loaded.All.First().Peak == s.All.First().Peak && loaded.All.First().Peak == 10);

        s = Store(troops, "w", ("bat1", 12, 0), ("sword", 10, 0), ("emp1", 5, 0));
        Check("victory: men drift to weak warbands only", Regroup.AfterVictory(s.All, troops, now, 100, 1).Single() is { Unit: 2 or 1 or 3, Men: 4, TroopId: "bat1" });
        Check("victory: an easy win draws few, and never beyond the party's limit", Regroup.AfterVictory(s.All, troops, now, 100, 0.1).Count == 0
            && Regroup.AfterVictory(s.All, troops, new PartyNow { Room = 2, ClanTier = 6 }, 500, 1).Sum(a => a.Men) == 2);
        Check("hired: a paid company finds a man every other day", Enumerable.Range(1, 20).Sum(Regroup.NewHands) == 10 && Regroup.NewHands(-3) == 0);
        Check("hired: unpaid, they grumble and then leave", Regroup.Mood(1) == HiredMood.Serving && Regroup.Mood(4) == HiredMood.Grumbling && Regroup.Mood(8) == HiredMood.Leaving);
    }

    private static void LossShares(ITroops troops)
    {
        UnitStore Lost(int left, bool battle, Dictionary<int, float> shares, int? dead = null)
        {
            UnitStore s = Store(troops, "p", ("emp1", 60, 0));
            var r = new PartyRoster("p") { AfterBattle = battle };
            r.Lines.Add(new RosterLine("emp1", left));
            if (dead != null) r.Dead = new Dictionary<string, int> { ["emp1"] = dead.Value };
            s.Reconcile(new[] { r }, troops, 2, null, shares);
            return s;
        }
        int[] Men(UnitStore s) => s.All.Select(u => u.Men).ToArray();
        Check("shares: a simulated battle's losses fall where Auto-resolve says", Men(Lost(40, true, new Dictionary<int, float> { [1] = 0.75f, [2] = 0.25f })).SequenceEqual(new[] { 15, 25 }));
        Check("shares: without them, by size", Men(Lost(40, true, null)).SequenceEqual(new[] { 20, 20 }) && Men(Lost(40, true, new Dictionary<int, float>())).SequenceEqual(new[] { 20, 20 }));
        Check("shares: nonsense can't lose a man too many or too few", new[] { new Dictionary<int, float> { [1] = 1, [2] = 1 }, new Dictionary<int, float> { [1] = 9 }, new Dictionary<int, float> { [1] = -1, [2] = float.NaN },
            new Dictionary<int, float> { [1] = 0.1f }, new Dictionary<int, float> { [88] = 1 } }.All(w => new[] { 0, 1, 7, 29, 31, 59 }.All(left => Men(Lost(left, true, w)).Sum() == left && Men(Lost(left, true, w)).All(m => m >= 0))));
        Dictionary<int, float> W(float a, float b) => new Dictionary<int, float> { [1] = a, [2] = b };
        Check("shares: no real losses, nothing happens, whatever was expected", new int?[] { null, 0, 5 }.All(d => Men(Lost(60, true, W(0.9f, 0.1f), d)).SequenceEqual(new[] { 30, 30 })));
        Check("shares: all zero is as good as none", Men(Lost(40, true, W(0, 0))).SequenceEqual(new[] { 20, 20 }));
        Check("shares: only their proportion counts, once every unit has one", new[] { W(0.75f, 0.25f), W(0.3f, 0.1f), W(0.003f, 0.001f) }.All(w => Men(Lost(40, true, w)).SequenceEqual(new[] { 15, 25 }))
            && Men(Lost(40, true, W(1, 1))).SequenceEqual(new[] { 20, 20 }));
        Check("shares: a unit without an answer still bears its part", Men(Lost(40, true, new Dictionary<int, float> { [1] = 0.1f }))[1] < 30);
        Check("shares: the dead by share, prisoners and runaways by size", Men(Lost(40, true, W(1, 0), 10)).SequenceEqual(new[] { 16, 24 }) && Men(Lost(40, true, W(1, 0), 0)).SequenceEqual(new[] { 20, 20 })
            && Men(Lost(40, true, W(1, 0), 999)).SequenceEqual(new[] { 10, 30 }), string.Join(",", Men(Lost(40, true, W(1, 0), 10))));
        Check("shares: only for battles", Men(Lost(40, false, new Dictionary<int, float> { [1] = 1 })).SequenceEqual(new[] { 20, 20 }));

        var two = new UnitStore();
        PartyRoster A(string id, string owner) { var r = new PartyRoster(id) { Owner = owner }; r.Lines.Add(new RosterLine("emp1", 60)); return r; }
        two.Reconcile(new[] { A("lord1", "lord1"), A("lord2", "lord2"), A("mine", "") }, troops, 1);
        Check("lords: the player's first unit is still the 1st Company", two.InParty("mine")[0].Name == "1st Company" && two.InParty("lord2")[1].Name == "2nd Company");
        var shared = new UnitStore();
        PartyRoster Group(string id, string owner, int first, int second)
        {
            var r = new PartyRoster(id) { Owner = owner };
            r.Lines.Add(new RosterLine("emp1", first));
            if (second > 0) r.Lines.Add(new RosterLine("emp2", second));
            return r;
        }
        shared.Reconcile(new[] { Group("one", "clan", 60, 60), Group("two", "clan", 30, 0), Group("other", "other", 30, 0) }, troops, 1);
        Check("names: several troop types and parties of one owner share the sequence",
            shared.Of("one").Select(u => u.Name).Concat(shared.Of("two").Select(u => u.Name))
                .OrderBy(n => n).SequenceEqual(new[] { "1st Company", "2nd Company", "3rd Company", "4th Company", "5th Company" }.OrderBy(n => n))
            && shared.Of("other")[0].Name == "1st Company");
        shared.Rename(shared.Of("one")[0].Number, "8th Company");
        shared.Reconcile(new[] { Group("two", "clan", 120, 30) }, troops, 2);
        Check("names: a later reconciliation sees renames in another party of the owner",
            shared.Of("two").Any(u => u.Name == "9th Company")
            && shared.Of("one").Concat(shared.Of("two")).Select(u => u.Name).Distinct().Count() == shared.Of("one").Count + shared.Of("two").Count);
        shared.Reconcile(new[] { Group("one", "clan", 30, 60), Group("two", "clan", 180, 30) }, troops, 3);
        Check("names: a transfer and new arrivals in one reconciliation keep their names distinct",
            shared.Of("one").Concat(shared.Of("two")).Select(u => u.Name).Distinct().Count() == shared.Of("one").Count + shared.Of("two").Count);
        UnitView[] seen = two.InParty("lord1");
        two.Fought("mine", troops, 1);
        Check("lords: a change in one party leaves the others' pictures as they are", ReferenceEquals(seen, two.InParty("lord1")));
        UnitView[] sketch = UnitSketch.Of(A("bandits", ""), troops), again = UnitSketch.Of(A("bandits", ""), troops);
        Check("sketch: units for a passing party, the same every time and never mistaken for lasting ones", sketch.Length == 2 && sketch.Sum(u => u.Men) == 60
            && sketch.Select(u => u.Id).SequenceEqual(again.Select(u => u.Id)) && sketch.All(u => u.Id.StartsWith("bandits/") && u.Number < 0));
    }

    private static void SettingsFile()
    {
        var off = Switches.Parse(null, out List<string> bad);
        Check("settings: everything new is off by default", !off.LordUnits && !off.Regroup && bad.Count == 0);
        var on = Switches.Parse(new[] { "# units", "", "lord_units = on", "REGROUP=On", "colour = red", "regroup" }, out bad);
        Check("settings: read, with mistakes reported", on.LordUnits && on.Regroup && bad.Count == 2, string.Join(",", bad));
    }

    /// <summary>About the size of the real world: 400 lords' parties and 120 garrisons, 14 troop types each.</summary>
    private static void ManyParties()
    {
        var troops = new ManyTroops();
        var rng = new Random(5);
        var rosters = new List<int[]>();
        for (int i = 0; i < 520; i++) rosters.Add(Enumerable.Range(0, 14).Select(_ => i < 400 ? rng.Next(2, 14) : rng.Next(5, 40)).ToArray());
        PartyRoster Now(int i)
        {
            string id = i < 400 ? "lord_party_" + i : "garrison_party_town_" + i;
            var r = new PartyRoster(id) { Owner = id };
            for (int t = 0; t < 14; t++) if (rosters[i][t] > 0) r.Lines.Add(new RosterLine(ManyTroops.Id(i % 6, t), rosters[i][t], rosters[i][t] / 10));
            return r;
        }
        var s = new UnitStore();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 520; i++) s.Reconcile(new[] { Now(i) }, troops, 0);
        double start = watch.Elapsed.TotalMilliseconds;
        const int days = 60;
        double worst = 0;
        watch.Restart();
        for (int day = 1; day <= days; day++)
            for (int i = 0; i < 520; i++)
            {
                double before = watch.Elapsed.TotalMilliseconds;
                int from = rng.Next(14);
                rosters[i][rng.Next(14)] += rng.Next(0, 3);
                rosters[i][from] = Math.Max(0, rosters[i][from] - rng.Next(0, 3));
                s.Reconcile(new[] { Now(i) }, troops, day);
                s.Day("lord_party_" + i, troops, false);
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds - before);
            }
        double perDay = watch.Elapsed.TotalMilliseconds / days;
        watch.Restart();
        List<string> lines = UnitSave.Write(s);
        double write = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        var loaded = new UnitStore();
        int bad = UnitSave.Read(loaded, lines);
        double read = watch.Elapsed.TotalMilliseconds;
        double kb = lines.Sum(l => System.Text.Encoding.UTF8.GetByteCount(l) + 4) / 1024.0;
        Console.WriteLine($"SCALE 520 parties, {s.Count} units: first look {start:0} ms, one day {perDay:0.0} ms in all (longest single party {worst:0.0} ms), save {kb:0} KB, written in {write:0} ms, read in {read:0} ms");
        Check("scale: every man is in a unit", Enumerable.Range(0, 520).All(i => s.InParty(Now(i).PartyId).Sum(u => u.Men) == rosters[i].Sum()));
        Check("scale: the save comes back whole", bad == 0 && UnitSave.Write(loaded).SequenceEqual(lines));
        Check("scale: a day costs little", perDay < 250, perDay);
    }

    private sealed class ManyTroops : ITroops
    {
        private static readonly string[] Cultures = { "empire", "vlandia", "battania", "sturgia", "khuzait", "aserai" };
        private readonly Dictionary<string, TroopInfo> _all = new Dictionary<string, TroopInfo>();
        public static string Id(int culture, int t) => Cultures[culture] + "_soldier_type_" + t;
        public ManyTroops() { for (int c = 0; c < 6; c++) for (int t = 0; t < 14; t++) _all[Id(c, t)] = new TroopInfo { CultureId = Cultures[c], Tier = 1 + t / 3 }; }
        public TroopInfo Find(string id) => _all.TryGetValue(id, out TroopInfo t) ? t : null;
        public bool Upgrades(string from, string to) => _all.TryGetValue(from, out var a) && _all.TryGetValue(to, out var b) && a.CultureId == b.CultureId && b.Tier == a.Tier + 1;
    }

    private static void Recruits(ITroops troops)
    {
        ClanNow Clan(string culture, int tier, bool mercenary = false, bool land = false) => new ClanNow { CultureId = culture, Tier = tier, Mercenary = mercenary, Land = land };
        var cultures = new[] { "empire", "vlandia", "sturgia", "aserai", "battania", "khuzait", "nord" };

        double[] luck = Enumerable.Range(0, 20000).Select(i => Luck.Of("c", i, "band")).ToArray();
        Check("luck: even, within bounds, and the same when asked again", Math.Abs(luck.Average() - 0.5) < 0.01 && luck.All(l => l >= 0 && l < 1) && Math.Abs(luck.Count(l => l < 0.1) / 20000.0 - 0.1) < 0.01
            && Luck.Of("c", 7, "band") == luck[7] && Luck.Of("d", 7, "band") != luck[7]);

        Check("ways: a newcomer has followers and volunteers only", cultures.All(c => Recruiting.Open(Clan(c, 0, true, true)) == (Ways.Followers | Ways.Volunteers)));
        Check("ways: a higher tier never closes one", cultures.All(c => new[] { true, false }.All(m => Enumerable.Range(0, 6).All(t =>
            (Recruiting.Open(Clan(c, t, m, true)) & ~Recruiting.Open(Clan(c, t + 1, m, true))) == 0))));
        Check("ways: each culture has its own", Recruiting.Open(Clan("empire", 2)).HasFlag(Ways.Drill) && Recruiting.Open(Clan("vlandia", 2, land: true)).HasFlag(Ways.Levy)
            && (Recruiting.Open(Clan("sturgia", 6, land: true)) & (Ways.Drill | Ways.Levy)) == 0);
        Check("ways: no land, no levy; a mercenary finds companies sooner", !Recruiting.Open(Clan("vlandia", 4)).HasFlag(Ways.Levy) && !Recruiting.Open(Clan("vlandia", 4, true, true)).HasFlag(Ways.Levy)
            && Recruiting.Open(Clan("vlandia", 1, true)).HasFlag(Ways.Companies) && !Recruiting.Open(Clan("vlandia", 1)).HasFlag(Ways.Companies));
        Check("companies: cheaper for a mercenary", Recruiting.CompanyPrice(Clan("vlandia", 2, true), 20, 5) == 1500 && Recruiting.CompanyPrice(Clan("vlandia", 2), 20, 5) == 2500);

        var town = new Place { Id = "t", CultureId = "empire", Kind = PlaceKind.Town, Relation = Relation.Own, Wealth = 6000 };
        RaiseTerms two = Recruiting.Raise(Clan("empire", 2), town, 0), five = Recruiting.Raise(Clan("empire", 5), town, 0);
        Check("raise: half a unit at first, whole ones later", two.Men == 15 && two.Tier == 1 && five.Men == 30 && five.Tier == 4);
        Check("raise: only so many at once, and refusals say why", Recruiting.Raise(Clan("empire", 2), town, 1).Refused != "" && Recruiting.Raise(Clan("empire", 5), town, 1).Refused == ""
            && new[] { Clan("empire", 1), Clan("sturgia", 5), Clan("vlandia", 5), Clan("vlandia", 5, true, true) }.All(c => Recruiting.Raise(c, town, 0) is { Men: 0 } t && t.Refused != ""));
        var depots = new DepotStore();
        DepotOffer o = depots.Offer(0, "empire", five.Style, five.Tier, five.Men, town, "me", 0, 100, 100000);
        Detachment order = depots.Accept(o, 0, "emp1", "empire", five.Style, five.Tier, town, "me", 0);
        UnitStore s = Store(troops, "p", ("emp1", 5, 0));
        Arrival a = depots.Take(order.Number, 100, 60);
        Unit raised = s.Form("p", a.TroopId, a.Men, a.Training, troops, 60);
        Check("raise: a new unit waits at the depot and joins as itself", raised.Number == 2 && raised.Men == 30 && s.Find(1).Men == 5);

        var book = new FameBook();
        Check("fame: a big, hard victory counts, a scuffle or a walkover doesn't", book.Battle(true, 10, 1, 0, 0) == 0 && book.Battle(true, 200, 0, 0, 0) == 0 && book.Battle(true, 100, 1, 0.3, 0) == 20
            && book.Battle(true, 5000, 1, 0.3, 0) == 40);
        Check("fame: fades by half", Math.Abs(book.Fame(20) - 30) < 1e-9);
        Check("fame: suffers in defeat, by the men lost", Math.Abs(book.Battle(false, 300, 1, 0.5, 0) + 18) < 1e-9);
        for (int i = 0; i < 50; i++) book.Battle(true, 1000, 1, 0, 0);
        Check("fame: has a ceiling", book.Fame(0) == 100);

        // How it feels over a long time: bands per 100 days for a clan that wins a fair battle every ten days.
        double Bands(string culture, int tier, bool fights)
        {
            var b = new FameBook();
            int came = 0;
            double last = -100, least = 100;
            for (int day = 0; day < 20000; day++)
            {
                double gained = fights && day % 10 == 0 ? b.Battle(true, 60, 0.8, 0.2, day) : 0;
                Band x = b.Look(Clan(culture, tier), culture, gained, day, Luck.Of("x", day, "comes"), Luck.Of("x", day, "size"), Luck.Of("x", day, "tier"));
                if (x == null) continue;
                came++;
                least = Math.Min(least, day - last);
                last = day;
                if (x.Men < 3 || x.Men > UnitRules.FullStrength(x.CultureId) || x.Tier < 1 || x.Tier > 4) return -1;
                b.Close(day);
            }
            return least < UnitRules.BandRest ? -2 : came / 200.0;
        }
        double fighter = Bands("sturgia", 3, true), idle = Bands("sturgia", 3, false), imperial = Bands("empire", 3, true), great = Bands("sturgia", 6, true);
        Console.WriteLine($"BANDS per 100 days: Sturgian tier 3 fighting {fighter:0.0}, at peace {idle:0.0}; tier 6 fighting {great:0.0}; imperial tier 3 fighting {imperial:0.0}");
        Check("bands: fighting clans of free peoples draw most, and never two close together", fighter > idle && idle > 0 && great > fighter && imperial > 0 && imperial < fighter / 2 && Bands("sturgia", 0, true) == 0);
        book = new FameBook();
        book.Battle(true, 200, 1, 0, 5);
        Band offer = book.Look(Clan("empire", 3), "empire", 40, 5, 0, 0.5, 0.99);
        Check("bands: among settled folk they are outlaws and want full pay", offer.CultureId == "looters" && offer.PriceShare == 1 && offer.Tier > 1);
        Check("bands: one offer at a time", book.Look(Clan("empire", 3), "sturgia", 40, 6, 0, 0.5, 0.5) == null && book.Offer != null);
        var loaded = new FameBook();
        Check("fame: saved, offer and all", loaded.Read(book.Write()) && loaded.Write() == book.Write() && loaded.Offer.Men == offer.Men && !loaded.Read("F\tx") && !loaded.Read(null) && loaded.Fame(5) == 0);
        book.Look(Clan("empire", 3), "sturgia", 0, 20, 1, 0, 0);
        Check("bands: an offer runs out", book.Offer == null);
    }

    private static void Follow()
    {
        Candidate C(string id, int price, double days, params (Role, int)[] skills)
        {
            var c = new Candidate { Id = id, Price = price, Days = days };
            foreach (var (r, v) in skills) c.Skills[r] = v;
            return c;
        }
        var all = new[] { C("near", 300, 0, (Role.Fighter, 90)), C("healer", 900, 2, (Role.Surgeon, 100), (Role.Fighter, 30)), C("master", 2000, 12, (Role.Surgeon, 180)), C("novice", 50, 1, (Role.Surgeon, 20)) };
        string Ids(Role r, int purse = -1) => string.Join(",", FollowerSearch.Find(all, r, purse).Select(c => c.Id));
        Check("search: nearest first, or by role with distance in mind", Ids(Role.None) == "near,novice,healer,master" && Ids(Role.Surgeon) == "healer,master" && Ids(Role.Trader) == "", Ids(Role.Surgeon));
        Check("search: within the purse", Ids(Role.None, 400) == "near,novice");
        Check("search: what someone is best at", FollowerSearch.BestAs(all[1].Skills) == Role.Surgeon && FollowerSearch.BestAs(all[3].Skills) == Role.None && FollowerSearch.BestAs(new Dictionary<Role, int>()) == Role.None
            && FollowerSearch.BestAs(new Dictionary<Role, int> { [Role.Fighter] = 80, [Role.Scout] = 80 }) == Role.Scout);
        Check("options: prices and places stay sensible", Enumerable.Range(0, 301).All(k => UnitRules.FollowerPriceBySkill(k) is >= 0.15f and <= 1f) && Enumerable.Range(0, 7).All(t => UnitRules.ExtraFollowersShrinking(t) >= 1) && UnitRules.ExtraFollowersShrinking(0) == UnitRules.ExtraFollowers);

        Check("events: each has its own id, a moment, a way in and a way out", FollowerEvents.All.Select(e => e.Id).Distinct().Count() == FollowerEvents.All.Length
            && FollowerEvents.All.All(e => e.When != Moment.None && e.Text != "" && e.Choices.Any(c => c.Joins != Role.None) && e.Choices.Any(c => c.Joins == Role.None && c.Gold == 0)));
        int Year(int tier, Moment now, int room, out bool spaced)
        {
            var b = new FollowerBook();
            var last = new Dictionary<string, int>();
            int n = 0, before = -100;
            spaced = true;
            for (int day = 0; day < 4000; day++)
            {
                FollowerEvent e = b.Today(now, tier, room, day, Luck.Of("y", day, "any"), Luck.Of("y", day, "which"));
                if (e == null) continue;
                n++;
                if (day - before < UnitRules.EventRest || (last.TryGetValue(e.Id, out int l) && day - l < UnitRules.SameEventRest) || (e.When & now) == 0) spaced = false;
                before = day; last[e.Id] = day;
            }
            return n;
        }
        int small = Year(0, Moment.Road | Moment.Town | Moment.Village, 3, out bool ok), big = Year(6, Moment.Road | Moment.Town | Moment.Village, 3, out bool ok2), wins = Year(0, Moment.Victory | Moment.Road, 3, out bool ok3);
        Console.WriteLine($"EVENTS per 100 days: tier 0 {small / 40.0:0.0}, tier 6 {big / 40.0:0.0}");
        Check("events: rarer for great houses, never crowded or out of place", small > 1.5 * big && big > 0 && wins > 0 && ok && ok2 && ok3);
        Check("events: nobody asks when there is no room", Year(0, Moment.Town, 0, out _) == 0);

        Favour F(string hero) => FollowerBook.Ask("c", hero, 1000, "looters", "wine", "town_1", 10);
        Check("favours: the same person always asks the same, and people differ", F("h1").Kind == F("h1").Kind && Enumerable.Range(0, 60).Select(i => F("h" + i).Kind).Distinct().Count() == 5
            && Enumerable.Range(0, 60).All(i => FollowerBook.Ask("c", "h" + i, 1000, null, null, "", 10).Kind is FavourKind.Prove or FavourKind.Debt));
        var book = new FollowerBook();
        var avenge = new Favour { Hero = "a", Kind = FavourKind.Avenge, Target = "looters", Needed = 20, Until = 40 };
        var prove = new Favour { Hero = "p", Kind = FavourKind.Prove, Needed = 2, Until = 40 };
        Check("favours: a few at a time", book.Take(avenge) && !book.Take(new Favour { Hero = "a" }) && book.Take(prove) && !book.Take(new Favour { Hero = "x" }));
        Check("favours: only what was asked counts", book.Count(FavourKind.Avenge, "sea_raiders", 50, 12).Count == 0 && book.Count(FavourKind.Avenge, "looters", 15, 12).Count == 0 && avenge.Got == 15);
        book.Today(Moment.Town, 0, 1, 11, 0, 0.5);
        var loaded = new FollowerBook();
        Check("favours: saved with the events", loaded.Read(book.Write()) == 0 && loaded.Write().SequenceEqual(book.Write()) && loaded.Favours.Count == 2 && loaded.Today(Moment.Town, 0, 1, 12, 0, 0.5) == null
            && loaded.Read(new[] { "Q\tx", null, "E\ta\tb" }) == 3);
        Check("favours: done, and closed", book.Count(FavourKind.Avenge, "looters", 5, 13).Single() == avenge && avenge.State == FavourState.Done && avenge.Loyalty == 25 && book.Favours.Count == 1);
        Check("favours: they run out, or the person finds another leader", book.Count(FavourKind.Prove, "", 2, 41).Count == 0 && book.Lapsed(39, _ => true).Count == 0 && book.Lapsed(39, _ => false).Single() == prove && book.Favours.Count == 0);
    }

    private sealed class Stock : IArms
    {
        public int Sets;
        public int CanEquip(string unitId, string troopId, int men) => Math.Min(men, Sets);
        public bool TryEquip(string unitId, string troopId, int men) { if (men > Sets) return false; Sets -= men; return true; }
    }

    private static void Advancing(ITroops troops)
    {
        foreach (UnitStyle style in Enum.GetValues(typeof(UnitStyle)))
            Check($"training places: {style} drill in the field and at a depot is as before", new[] { 0.15f, 0.4f, 0.7f }.All(t => new[] { 1.0, 9 }.All(d =>
                Math.Abs(UnitRules.DrillAt(style, t, d, 0) - UnitRules.Drill(style, t, d, false)) < 1e-6 && Math.Abs(UnitRules.DrillAt(style, t, d, 1) - UnitRules.Drill(style, t, d, true)) < 1e-6)));
        float At(double place, int captain = 0) => UnitRules.DrillAt(UnitStyle.Drilled, 0.15f, 10, place, captain);
        Check("training places: better ones and good captains teach faster", At(0) < At(0.5) && At(0.5) < At(1) && At(1) < At(1.5) && At(1.5) < At(2) && At(1, 200) > At(1) && At(9) == At(2));
        Check("training places: still short of the best without battle", UnitRules.DrillAt(UnitStyle.Drilled, 0, 10000, 2, 300) < UnitRules.TrainingFor(5, 6) + 0.001f && UnitRules.DrillAt(UnitStyle.Warband, 0.2f, 100, 2) == 0.2f);
        Check("training places: towns by what they can equip", UnitRules.TrainingPlace(PlaceKind.Village, 2, false) < UnitRules.TrainingPlace(PlaceKind.Castle, 2, false)
            && UnitRules.TrainingPlace(PlaceKind.Town, 3, false) == 1 && UnitRules.TrainingPlace(PlaceKind.Town, 6, true) == 2);
        Check("option: rust stops at what recruits know", UnitRules.Rust(0.5f, 1, 60) == 0.5f && UnitRules.Rust(0.5f, 1, 100) < 0.5f && UnitRules.Rust(0.5f, 1, 9999) == UnitRules.StartTraining(1) && UnitRules.Rust(0.1f, 3, 9999) == 0.1f);

        string[] ids = { "emp1", "emp2", "emp2b", "emp3", "bat1", "bat2", "vla1" };
        UnitTree tree = UnitTree.OfTroops(ids, troops, to => to == "emp3");
        Check("tree: the game's troops make a sound one", tree.Next("emp1").Count == 2 && tree.Next("emp3").Count == 0 && tree.Next("emp2").Single().Horses && tree.Next("bat1").Single().Battle && tree.Faults(troops).Count == 0);
        tree.Add(new TreeStep { From = "emp3", To = "emp1", Training = 2 });
        Check("tree: mistakes are found", tree.Faults(troops).Any(f => f.Contains("back to itself")) && tree.Faults(troops).Any(f => f.Contains("training")));
        tree = UnitTree.OfTroops(ids, troops);

        // Today's rule and this one must agree while nobody publishes arms or supply.
        var rng = new Random(3);
        bool same = true;
        int risen = 0;
        for (int i = 0; i < 3000; i++)
        {
            string from = rng.Next(2) == 0 ? "emp1" : "bat1", to = from == "emp1" ? "emp2" : "bat2";
            int men = rng.Next(1, 21);
            UnitStore t = Store(troops, "p", (from, men, rng.Next(0, men + 1)));
            if (rng.Next(3) > 0) t.Teach("p", (float)rng.NextDouble() * 0.3f);
            UnitView u = t.InParty("p")[0];
            Rise rise = t.RiseOf(1, to, troops);
            UnitStyle style = UnitRules.StyleOf(u.CultureId);
            Advance a = Advancement.Look(u, style, tree.Next(from).First(s => s.To == to), new Means(), Advancement.Habit(style));
            if ((rise?.Men ?? 0) != a.Men || (rise != null && rise.Whole != a.Whole) || (a.Men == 0) != (a.Missing.Count > 0)) same = false;
            if (rise != null) risen++;
        }
        Check("needs: with nothing published, the same men rise as today", same && risen > 300, risen);

        UnitStore s = Store(troops, "p", ("emp1", 30, 4));
        s.Teach("p", 0.3f);
        TreeStep step = tree.Next("emp1").First(x => x.To == "emp2");
        var stock = new Stock { Sets = 12 };
        UnitView unit = s.InParty("p")[0];
        Check("needs: a drilled unit short of arms waits, and says for what", Advancement.Look(unit, UnitStyle.Drilled, step, new Means { Arms = stock }, WhenShort.Wait) is { Men: 0 } w && w.Missing.Single() == "arms for 18 more");
        Advance some = Advancement.Look(unit, UnitStyle.Drilled, step, new Means { Arms = stock, Gold = 1000, PriceEach = 100 }, WhenShort.Some);
        Check("needs: or as many go ahead as can be fitted out", some.Men == 10 && !some.Whole && some.Gold == 1000 && some.Missing.Count == 2);
        Unit part = s.Split(1, some.Men, 5);
        Rise go = s.RiseOf(part.Number, "emp2", troops);
        Check("needs: they step out and rise, and nobody is lost", stock.TryEquip(part.Id, "emp2", go.Men) && stock.Sets == 2 && s.Promote(go, troops, 5) != null && s.All.Sum(u => u.Men) == 30
            && s.All.Sum(u => u.Wounded) == 4 && s.InParty("p").Single(u => u.TroopId == "emp2").Men == 10);
        var riders = new TreeStep { From = "emp1", To = "emp2", Training = 0.2f, Horses = true };
        unit = s.InParty("p").First(u => u.TroopId == "emp1");
        Check("needs: horses from the baggage or from the place", Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { Horses = 5 }, WhenShort.Wait).Men == 0
            && Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { HorsesHere = true }, WhenShort.Wait).Men == 20 && Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { Horses = 5 }, WhenShort.Some).Men == 5);
        Check("needs: a couple of men don't make a unit", Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { Horses = 2 }, WhenShort.Some).Men == 0);
        UnitStore hurt = Store(troops, "p", ("emp1", 30, 25));
        hurt.Teach("p", 0.3f);
        Check("needs: the wounded don't go ahead", Advancement.Look(hurt.InParty("p")[0], UnitStyle.Drilled, riders, new Means { Horses = 12 }, WhenShort.Some).Men == 5);
        var idle = new UnitStore();
        idle.Form("p", "bat1", 20, 0.9f, troops, 1);
        Check("needs: a trained warband that hasn't fought waits for a battle", Advancement.Look(idle.InParty("p")[0], UnitStyle.Warband, tree.Next("bat1").Single(), new Means(), WhenShort.Some) is { Men: 0 } f
            && f.Missing.Single() == "a battle" && idle.RiseOf(1, "bat2", troops) == null);
        riders.Noble = true;
        Check("needs: nobles only where they are raised", Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { Horses = 50 }, WhenShort.Wait).Men == 0
            && Advancement.Look(unit, UnitStyle.Drilled, riders, new Means { Horses = 50, NoblesHere = true }, WhenShort.Wait).Men == 20);
        Check("gear: the troop's tier until Gear answers", Advancement.GearTier(3, null, 0) == 3 && Advancement.GearTier(3, 5, 1) == 5 && Advancement.GearTier(3, 4, 0.5f) == 2);
    }

    private static void Moves(ITroops troops)
    {
        // What a listener finds when it is told: always the numbers after the change.
        var found = new List<string>();
        UnitStore c = Store(troops, "w", ("bat1", 20, 0));
        c.MenMoved += (a, b, n) => found.Add($"{n}: {c.Find(a)?.Men ?? 0}, {c.Find(b)?.Men ?? 0}, {(c.Find(a) == null || c.Find(a).TroopId == c.Find(b).TroopId ? "same" : "other")} troop");
        c.Split(1, 5, 1);
        c.Merge(1, 2);
        c.Teach("w", 0.3f);
        c.Promote(c.RiseOf(1, "bat2", troops), troops, 2);
        Check("moves: split, merge and promotion all show the numbers after, and only a promotion another troop",
            found.SequenceEqual(new[] { "5: 15, 5, same troop", "5: 0, 20, same troop", "4: 16, 4, other troop" }), string.Join("; ", found));

        UnitStore s = Store(troops, "p", ("emp1", 30, 6));
        var moves = new List<(int, int, int)>();
        bool seenDone = true;
        s.MenMoved += (a, b, n) => throw new InvalidOperationException("a listener that fails");
        s.MenMoved += (a, b, n) => { moves.Add((a, b, n)); if (s.Find(b) == null) seenDone = false; };
        bool Told(params (int, int, int)[] want) { bool ok = moves.SequenceEqual(want); moves.Clear(); return ok; }

        Unit part = s.Split(1, 12, 1);
        Check("moves: a split is told, past a listener that fails", part?.Number == 2 && s.Find(2).Men == 12 && Told((1, 2, 12)));
        Check("moves: a merge is told", s.Merge(1, 2) && Told((2, 1, 12)));
        s.Teach("p", 0.3f);
        s.Promote(s.RiseOf(1, "emp2", troops), troops, 2);
        Check("moves: a unit that rises whole moves nobody", Told());

        s = Store(troops, "w", ("bat1", 20, 0));
        s.MenMoved += (a, b, n) => moves.Add((a, b, n));
        s.Teach("w", 0.3f);
        s.Promote(s.RiseOf(1, "bat2", troops), troops, 2);
        Check("moves: proven men are told when they step out", Told((1, 2, 4)));
        s.Split(1, 4, 3);
        moves.Clear();
        s.Day("w", troops, false);
        Check("moves: weak warbands folding together are told", Told((3, 1, 4)));
        s.Reinforce(1, "w", "bat1", 2, 0.2f, troops, 4);
        s.SendOff(1, 1, 0, 4);
        Check("moves: newcomers and men sent off are not moves", Told());

        s = Store(troops, "p", ("emp1", 60, 0));
        s.MenMoved += (a, b, n) => moves.Add((a, b, n));
        PartyRoster Now(string id, int men) { var r = new PartyRoster(id); r.Lines.Add(new RosterLine("emp1", men)); return r; }
        s.Reconcile(new[] { Now("p", 20), Now("g", 40) }, troops, 2);
        Check("moves: of men left in a garrison only the detachment is told, not the whole unit", Told((2, 3, 10)) && s.Find(1).PartyId == "g");
        s.Reconcile(new[] { Now("p", 20), Now("g", 35) }, troops, 3);
        Check("moves: losses are not moves", Told());
        Check("moves: everyone told can be read", seenDone);
    }
}
