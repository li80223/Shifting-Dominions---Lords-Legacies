using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulCampaignManager.Rules;

static partial class Program
{
    /// <summary>
    /// One large realm (big), its conquest, a middling enemy, a dying realm, and a rebel town with a partner.
    /// </summary>
    static Snapshot Scene(float day = 400)
    {
        var s = new Snapshot { Day = day, MasterlessMen = 1000, MenLost = 8000 };
        Realm R(string id, float strength, bool rebel = false, params string[] enemies)
        {
            var r = new Realm { Id = id, Culture = id, Leader = "lord_" + id, Strength = strength, FromRebellion = rebel, Enemies = enemies.ToList() };
            s.Realms.Add(r);
            return r;
        }
        R("big", 6000, false, "mid", "small", "rebels");
        R("mid", 2000, false, "big");
        R("small", 300, false, "big", "mid2");
        R("mid2", 1500, false, "small");
        Realm rebels = R("rebels", 200, true, "big", "mid");
        rebels.Culture = "old"; rebels.DaysSinceRising = 40;
        void P(string id, string owner, string culture, Action<Place> with = null)
        {
            var p = new Place { Id = id, Owner = owner, Culture = culture, IsTown = true, Garrison = 200 };
            with?.Invoke(p);
            s.Places.Add(p);
        }
        for (int i = 0; i < 6; i++) P("big" + i, "big", "big");
        P("edge", "big", "big", p => { p.AtEdge = true; p.Garrison = 50; });
        P("taken", "big", "small", p => { p.HeldDays = 60; p.Loyalty = 40; });
        P("mid0", "mid", "mid"); P("mid1", "mid", "mid"); P("mid20", "mid2", "mid2");
        P("small0", "small", "small");
        P("risen", "rebels", "old"); P("ready", "big", "old", p => p.Loyalty = 30);
        s.Player = new PlayerView { Reading = new PlayerReading(day, 100, 100, 2, false, false), Near = "mid0" };
        return s;
    }

    static Diagnosis Trouble(Snapshot s) => new Diagnosis { State = WorldState.OneSided, Now = s.Read(), Fading = { "small" } };
    static List<Idea> Of(Tool tool, Snapshot s, Diagnosis d = null, int allowance = 2000) => Catalogue.Ideas(s, d ?? Trouble(s), allowance).Where(i => i.Tool == tool).ToList();
    static Idea Good(Tool tool, Snapshot s, Diagnosis d = null, int allowance = 2000) => Of(tool, s, d, allowance).FirstOrDefault(i => i.Refused == null);

    static void TheTools()
    {
        Snapshot s = Scene();
        Diagnosis calm = new Diagnosis { Now = s.Read() };
        List<Idea> all = Catalogue.Ideas(s, Trouble(s), 2000);
        Check(Enum.GetValues<Tool>().All(t => all.Any(i => i.Tool == t)), "every tool answers, with an idea or a refusal");
        Check(all.Where(i => i.Refused == null).All(i => i.Causes.Count > 0 && !string.IsNullOrEmpty(i.Sign) && i.Cost > 0), "every possible idea has a cause, a sign and a cost");

        Idea unrest = Good(Tool.Unrest, s);
        Check(unrest?.Place == "taken" && unrest.Against == "big", "unrest takes the freshly conquered foreign town of the largest realm");
        Check(Good(Tool.Unrest, s, calm) == null, "and none in an open world");

        Idea kingdom = Good(Tool.RebelKingdom, s);
        Check(kingdom?.Plan == Plan.FoundKingdom && kingdom.Place == "risen" && kingdom.Partner == "ready", "two towns of one people found a kingdom");
        Check(kingdom.PeaceWith == "mid" && 200 + kingdom.Men >= Tuning.NewKingdomLeast, "it loses its weakest enemy and is large enough to act");
        Check(Good(Tool.RebelKingdom, s, null, 100) == null, "but not when the world hasn't lost enough men to fill it");
        s.Realm("rebels").DaysSinceRising = 10;
        Check(Good(Tool.RebelKingdom, s) == null, "rebels must hold out first");
        s = Scene(); s.Place("ready").Loyalty = 80;
        Check(Good(Tool.RebelKingdom, s) == null, "one town alone founds nothing");
        s.Fallen.Add(new FallenRealm { Id = "oldrealm", Culture = "old", Heir = "heir" });
        Check(Good(Tool.RebelKingdom, s)?.Plan == Plan.RestoreKingdom && Good(Tool.RebelKingdom, s).Leader == "heir", "unless a fallen realm's heir lives");
        Check(Good(Tool.RebelKingdom, s, calm) == null, "in an open world rebels become an ordinary clan");
        s.Places.RemoveAll(p => p.Owner == "rebels");
        Check(Good(Tool.RebelKingdom, s) == null, "without land there is no kingdom");

        s = Scene();
        List<Idea> help = Of(Tool.RealmHelp, s);
        Check(help.All(i => i.For == "small") && help.Single(i => i.Plan == Plan.AllyAid).Leader == "mid", "a dying realm is helped by its enemy's enemy");
        Check(help.Single(i => i.Plan == Plan.Truce).PeaceWith == "mid2" && help.Single(i => i.Plan == Plan.OwnLevies).Men > 0, "by a truce with the weaker enemy, or by men without a lord");
        Check(help.All(i => i.NewMen == 0), "and none of that adds men");
        s.Story.ExpectedPowers = 1;
        Check(Good(Tool.RealmHelp, s) == null, "a story of unification lets it die");

        s = Scene();
        Diagnosis ruined = Trouble(s); ruined.PlayerRuined = true;
        s.Player.Reading = new PlayerReading(400, 5, 120, 0, false, false);
        Check(Good(Tool.SaviourArmy, s, ruined) == null, "nobody helps without a reason");
        s.Player.Friends.Add(new Friend { Kind = FriendKind.FreeCompany, Id = "company", Men = 60, Why = "they have no contract" });
        s.Player.Friends.Add(new Friend { Kind = FriendKind.GratefulLord, Id = "lord", Men = 50, Why = "you once freed him" });
        Idea saviour = Good(Tool.SaviourArmy, s, ruined);
        Check(saviour?.Leader == "lord" && saviour.Price != null && saviour.Men + 5 <= 120 * Tuning.SaviourUpTo + 1, "the best reason comes first, at a price, up to a third of the old strength");
        Check(Good(Tool.SaviourArmy, s) == null, "a player who can recover gets none");
        Check(Enum.GetValues<FriendKind>().All(k => Catalogue.PriceOf(k) != null), "every kind of help has a price");

        s = Scene();
        Check(Good(Tool.CampSickness, s) == null, "a healthy camp stays healthy");
        s.Player.CampedDays = 20;
        Check(Good(Tool.CampSickness, s)?.Severity < Good(Tool.CampSickness, Worse(s))?.Severity, "more causes make it worse");

        Check(Good(Tool.Epidemic, s) == null, "no epidemic without a long siege, hunger or a sack");
        s.Place("big1").BesiegedDays = 30; s.Place("mid0").BesiegedDays = 30;
        Check(Of(Tool.Epidemic, s).First(i => i.Place == "big1").Help > Of(Tool.Epidemic, s).First(i => i.Place == "mid0").Help, "it helps most where the largest realm is hit");

        List<Idea> raids = Of(Tool.Raiders, s);
        Check(raids.OrderByDescending(i => i.CauseWeight).First().Place == "edge" && raids.All(i => i.Against == "big" && i.Men <= 600), "raiders go for the badly guarded edge of the largest realm, and no more than there are");
        s.Place("edge").Wealth = 0.5f;
        Check(!Of(Tool.Raiders, s).Single(i => i.Place == "edge").Cause.Contains("rich") && raids.First().Cause.Contains("rich"), "a poor place is never called rich");
        s.Place("edge").NearPlayer = true;
        Check(Of(Tool.Raiders, s).All(i => i.Place != "edge"), "never within the player's sight");
        s.WorldWealth = 0.4f;
        Check(Good(Tool.Raiders, s) == null && Good(Tool.Epidemic, s) == null, "a poor world is spared raiders and epidemics");
        s = Scene(); s.Story.Protected.Add("big");
        Check(Catalogue.Ideas(s, Trouble(s), 2000).Where(i => i.Against == "big").All(i => i.Refused != null), "nothing is done to a realm the story needs");
        Check(Catalogue.Ideas(new Snapshot(), new Diagnosis(), 0).All(i => i.Refused != null), "an empty world is no error");
    }

    static Snapshot Worse(Snapshot s)
    {
        Snapshot w = Scene();
        w.Player.CampedDays = s.Player.CampedDays; w.Player.HungryDays = 5; w.Player.Untreated = 0.5f;
        return w;
    }

    static void ThePacing()
    {
        SteeringEvent Done(Tool tool, float sign, float end, float cost, string place = "x") =>
            new SteeringEvent(tool, "c", place, sign, sign + 5) { EndDay = end, Stage = Stage.Over, Cost = cost, NewMen = 100 };
        var none = new List<SteeringEvent>();
        Check(Near(Pacing.Budget(0, Setting.Gentle, none), 1) && Near(Pacing.Budget(42, Setting.Gentle, none), 2) && Near(Pacing.Budget(9999, Setting.Gentle, none), 4), "the budget grows with time, up to a limit");
        Check(Near(Pacing.Budget(168, Setting.Gentle, new[] { Done(Tool.Raiders, 168, 180, 2) }), 2), "and is spent");
        Check(Pacing.Budget(100, Setting.Harsh, none) > Pacing.Budget(100, Setting.Gentle, none), "Harsh has more of it");

        Snapshot s = Scene(300);
        Idea raid = Of(Tool.Raiders, s).First(), sick = new Idea { Tool = Tool.Epidemic, Causes = { "c" }, Place = "big0", Cost = 2 };
        Check(Pacing.WhyNot(raid, s, Setting.Gentle, none) == null, "a quiet past allows it");
        Check(Pacing.WhyNot(sick, s, Setting.Gentle, new[] { Done(Tool.Raiders, 240, 290, 0) }) != null, "after a large event there is a quiet time, counted from its end");
        Check(Pacing.WhyNot(raid, s, Setting.Gentle, new[] { Done(Tool.Unrest, 150, 170, 0, raid.Place) }) != null, "the same place isn't struck twice");
        s.Story.LastEvent = 290;
        Check(Pacing.WhyNot(raid, s, Setting.Gentle, none) != null, "the story's events count too");
        s.Story.LastEvent = null; raid.Cost = 9;
        Check(Pacing.WhyNot(raid, s, Setting.Gentle, none) != null, "what can't be paid for waits");
        var saviour = new Idea { Tool = Tool.SaviourArmy, Causes = { "c" }, Cost = 9 };
        Check(Pacing.WhyNot(saviour, s, Setting.Gentle, new[] { Done(Tool.Raiders, 240, 290, 4) }) == null, "help for a ruined player doesn't wait for that");
        Check(Pacing.MenAllowance(s, none) == 2000 && Pacing.MenAllowance(s, new[] { Done(Tool.RebelKingdom, 250, 260, 0) }) == 1900, "men added count against the season's limit");
        Check(Pacing.Freshness(Tool.Raiders, 300, none) == 1 && Pacing.Freshness(Tool.Raiders, 300, new[] { Done(Tool.Raiders, 290, 295, 0) }) == Tuning.StaleWeight, "a tool just used counts for less");

        Decision Pick(Choosing way, uint seed) => Chooser.Pick(Catalogue.Ideas(s, Trouble(s), 2000), s, Setting.Gentle, none, seed, way);
        Check(Pick(Choosing.Best, 1).Chosen == null || Pick(Choosing.Best, 1).Chosen.Weight == Pick(Choosing.Best, 2).Ideas.Max(i => i.Weight), "Best takes the best");
        Check(Pick(Choosing.Smallest, 1).Chosen.Tool == Tool.Unrest, "Smallest nudges first");
        Check(Enumerable.Range(0, 200).Select(i => Pick(Choosing.Weighted, (uint)i).Chosen?.What).Distinct().Count() >= 5, "Weighted varies, and sometimes does nothing");
        Check(Pick(Choosing.Weighted, 7).Chosen?.What == Pick(Choosing.Weighted, 7).Chosen?.What, "but not when the same save is loaded again");
        Check(Pick(Choosing.Weighted, 7).Ideas.All(i => !string.IsNullOrEmpty(i.Verdict)) && Pick(Choosing.Weighted, 7).Reason != null, "every idea gets a verdict in words");
    }

    static void TheDirector()
    {
        // The scene week after week, with nobody carrying out the orders.
        Director Run(Setting setting, int weeks, Action<Snapshot> change = null, uint seed = 3)
        {
            var d = new Director(seed, setting);
            for (int i = 0; i < weeks; i++) { Snapshot s = Scene(i * 7); change?.Invoke(s); d.Look(s); }
            return d;
        }
        Director gentle = Run(Setting.Gentle, 60), harsh = Run(Setting.Harsh, 60), watch = Run(Setting.Watch, 60), off = Run(Setting.Off, 60);
        Check(gentle.Events.Count > 0 && gentle.Events.All(e => !e.Imagined), "Gentle acts on a one-sided world");
        Check(harsh.Log.Count(l => l.Kind == "event.sign") > gentle.Log.Count(l => l.Kind == "event.sign"), "Harsh acts more often");
        Check(off.Events.Count == 0 && off.Log.Count == 0 && off.World.Count == 0, "Off does and records nothing");
        Check(watch.Log.Count > 0 && watch.Log.All(l => l.Kind.StartsWith("imagined.")), "Watch only writes down what it would have done");
        Check(watch.Log.Select(l => l.Day + l.Details).SequenceEqual(gentle.Log.Select(l => l.Day + l.Details)), "which is just what Gentle does here");
        Check(gentle.Events.Where(e => e.BeganDay != null).All(e => e.BeganDay - e.SignDay >= Tuning.Warning), "every event came after its sign");
        Check(gentle.Log.All(l => l.Details != null && !l.Details.Contains("because .")), "every line of the log says why");

        var d2 = new Director(3, Setting.Watch);
        int orders = 0;
        for (int i = 0; i < 60; i++) orders += d2.Look(Scene(i * 7)).Orders.Count;
        Check(orders == 0, "Watch gives no orders");

        // Flow of a single event.
        SteeringEvent New() => new SteeringEvent(Tool.Raiders, "c", "edge", 100, 105);
        SteeringEvent e1 = New();
        Check(Flow.Advance(e1, 104, null, false, false) == null && e1.Stage == Stage.Sign, "first only the sign");
        Check(Flow.Advance(e1, 107, null, false, false).Kind == OrderKind.Begin && e1.Stage == Stage.Event, "then the event");
        Check(Flow.Advance(e1, 114, null, false, true).Kind == OrderKind.End && e1.EndDay == 114, "it ends when the game says so");
        Flow.Advance(e1, 121, null, false, false); Stage during = e1.Stage; Flow.Advance(e1, 135, null, false, false);
        Check(during == Stage.Aftermath && e1.Stage == Stage.Over, "then the aftermath, then it is over");
        SteeringEvent e2 = New();
        Check(Flow.Advance(e2, 107, "the men went home", false, false).Kind == OrderKind.CallOff && e2.Stage == Stage.Averted, "a removed cause averts it");
        SteeringEvent e3 = New();
        Check(Flow.Advance(e3, 107, null, true, false) == null && Flow.Advance(e3, 121, null, true, false).Kind == OrderKind.CallOff, "it waits while the player could see it appear, but not forever");

        // Switching in the middle.
        var d3 = new Director(3, Setting.Gentle);
        int week = 0;
        while (d3.Events.All(e => e.Stage != Stage.Event)) d3.Look(Scene(7 * week++));
        SteeringEvent running = d3.Events.Last(e => e.Stage == Stage.Event);
        d3.Setting = Setting.Off;
        int count = d3.Events.Count;
        for (int i = 0; i < 10; i++) d3.Look(Scene(7 * week++));
        Check(d3.Events.Count == count && running.EndDay != null, "switched off, what is on the map runs its course and nothing new starts");

        // Saving.
        List<string> lines = DirectorText.Write(gentle);
        var back = new Director(3, Setting.Gentle);
        Check(DirectorText.Read(lines, back) == 0 && DirectorText.Write(back).SequenceEqual(lines), "the manager's memory survives saving");
        string A(Director d) { Week w = d.Look(Scene(60 * 7)); return w.Decision.Reason + string.Join("|", w.Orders.Select(o => o.Words)); }
        Check(A(back) == A(gentle), "and it decides the same after loading");
        lines.Insert(1, "event\tnonsense"); lines.Add(null); lines.Add("world\tx");
        Check(DirectorText.Read(lines, new Director(3, Setting.Gentle)) == 3 && DirectorText.Read(null, new Director(3, Setting.Gentle)) == 0, "damaged lines are skipped");
    }

    static void TheSickness()
    {
        Check(GrowingPains.Strain(0.2f, 5) == 0 && GrowingPains.Strain(0.6f, 5) > 0 && Near(GrowingPains.Strain(1, 5), 1) && GrowingPains.Strain(0.9f, 1) == 0, "growing pains spare fair shares and a story of unification");
        CampCourse Run(CampChoice choice, int men = 100)
        {
            var c = new CampCourse(men, 0.7f);
            while (!c.Over) c.Next(choice);
            return c;
        }
        CampCourse on = Run(CampChoice.GoOn), rest = Run(CampChoice.Rest), healer = Run(CampChoice.PayHealer), leave = Run(CampChoice.LeaveSickBehind);
        Check(new[] { on, rest, healer, leave }.All(c => c.Day <= Tuning.CampDays && Math.Abs(c.Well + c.Ill + c.Recovered + c.Dead + c.Left - 100) < 0.1f), "camp sickness always ends, and no man is counted twice");
        Check(on.Dead > rest.Dead && rest.Dead > healer.Dead, "going on costs the most lives, a healer saves the most");
        Check(leave.Dead < on.Dead && leave.Left > 0, "leaving the sick behind costs men, not lives");
        Console.WriteLine($"      of 100 men: go on {on.Dead:0.0} dead; rest {rest.Dead:0.0}; healer {healer.Dead:0.0}; leave behind {leave.Dead:0.0} dead and {leave.Left:0.0} left");

        List<Place> line = Enumerable.Range(0, 30).Select(i => new Place { Id = "p" + i, IsTown = i % 3 == 0, Links = new[] { i - 1, i + 1, i + 5, i - 5 }.Where(j => j >= 0 && j < 30).Select(j => "p" + j).ToList() }).ToList();
        float reach = 0, closed = 0; bool ends = true, limited = true;
        for (uint seed = 0; seed < 100; seed++)
            foreach (bool gates in new[] { false, true })
            {
                var c = new EpidemicCourse("p12", 0, 0.7f, seed);
                if (gates) foreach (Place p in line) c.ClosedGates.Add(p.Id);
                for (int day = 7; day <= 84; day += 7) c.Spread(day, line);
                ends &= c.Over(Tuning.EpidemicDays); limited &= c.FellIll.Count <= 30 * Tuning.MostPlaces + 1;
                if (gates) closed += c.FellIll.Count / 100f; else reach += c.FellIll.Count / 100f;
            }
        Check(ends && limited, "an epidemic always burns out within a season and never takes everything");
        Check(closed < reach * 0.7f, "closed gates hold it back");
        Console.WriteLine($"      places reached of 30: {reach:0.0}, with closed gates {closed:0.0}");
    }
}
