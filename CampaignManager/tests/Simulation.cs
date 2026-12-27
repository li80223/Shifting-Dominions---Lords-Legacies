using System;
using System.Collections.Generic;
using System.Linq;
using OverhaulCampaignManager.Rules;

/// <summary>What the toy world assumes. Invented, not measured in the game.</summary>
sealed class ToyRules
{
    public string Name;
    /// <summary>How far strength decides a battle: 0 = a coin, 1 = odds as the strengths, 2 = as their squares.</summary>
    public double Odds;
    public double WinnerLoses, LoserLoses;
    /// <summary>Share of the gap to full strength made up in a week.</summary>
    public double Regrow = 0.06;
}

/// <summary>
/// A crude campaign: 48 places on a grid, six realms, wars with their neighbours, week by week. It checks that the
/// manager's rules hang together and shows which way they push. It says nothing certain about the real game.
/// </summary>
sealed class ToyWorld
{
    const int Width = 8, Height = 6;
    readonly ToyRules _rules;
    readonly Random _random;
    readonly List<(float day, int men)> _losses = new();
    readonly Dictionary<SteeringEvent, EpidemicCourse> _epidemics = new();
    readonly Dictionary<SteeringEvent, int> _warbands = new();
    readonly uint _seed;
    int _named;
    double _men = 60, _bestMen = 60, _purse = 1;
    public readonly Snapshot Now = new();
    public int StrandedWeeks, Taken, Died, Founded;

    readonly bool _pains;
    readonly Dictionary<string, float> _strain = new();

    public ToyWorld(ToyRules rules, int seed, bool pains = false)
    {
        _pains = pains;
        _rules = rules; _random = new Random(seed); _seed = (uint)seed;
        (int x, int y)[] seats = { (1, 1), (4, 1), (6, 1), (1, 4), (3, 4), (6, 4) };
        for (int i = 0; i < 6; i++) Now.Realms.Add(new Realm { Id = "k" + i, Culture = "k" + i, Leader = "king" + i });
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int owner = Enumerable.Range(0, 6).OrderBy(i => Math.Abs(seats[i].x - x) + Math.Abs(seats[i].y - y)).First();
                var links = new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }.Where(p => p.Item1 >= 0 && p.Item1 < Width && p.Item2 >= 0 && p.Item2 < Height);
                Now.Places.Add(new Place
                {
                    Id = "p" + (y * Width + x), Owner = "k" + owner, Culture = "k" + owner, IsTown = (x + y) % 3 == 0, Garrison = 150, Loyalty = 70,
                    AtEdge = x == 0 || y == 0 || x == Width - 1 || y == Height - 1, Links = links.Select(p => "p" + (p.Item2 * Width + p.Item1)).ToList()
                });
            }
        foreach (Realm r in Now.Realms) r.Strength = (float)(Full(r) * (0.8 + 0.4 * _random.NextDouble()));
    }

    bool Chance(double p) => _random.NextDouble() < p;
    T Any<T>(IReadOnlyList<T> list) => list[_random.Next(list.Count)];
    double Full(Realm r) => Now.Of(r.Id).Sum(p => p.Land * 200 * p.Wealth * (p.Loyalty < 40 ? 0.6 : 1)) * GrowingPains.Upkeep(StrainOf(r));
    float StrainOf(Realm r) => _strain.TryGetValue(r.Id, out float s) ? s : 0;
    List<Place> Border(Realm a, Realm b) => Now.Of(b.Id).Where(p => p.Links.Any(l => Now.Place(l).Owner == a.Id)).ToList();
    static void War(Realm a, Realm b) { if (!a.Enemies.Contains(b.Id)) a.Enemies.Add(b.Id); if (!b.Enemies.Contains(a.Id)) b.Enemies.Add(a.Id); }
    static void Peace(Realm a, Realm b) { if (a == null || b == null) return; a.Enemies.Remove(b.Id); b.Enemies.Remove(a.Id); }

    void Lose(Realm r, double men)
    {
        men = Math.Min(men, r.Strength);
        r.Strength -= (float)men;
        _losses.Add((Now.Day, (int)men));
        Now.MasterlessMen += (int)(men * 0.15);
    }

    void Take(Place p, Realm by, bool sacked)
    {
        p.Owner = by.Id; p.HeldDays = 0; p.BesiegedDays = 0; Taken++;
        if (sacked) { p.DaysSinceSack = 0; p.Wealth *= 0.8f; }
        p.Loyalty = p.Culture == by.Culture ? 65 : 40;
    }

    public void Step()
    {
        Now.Day += 7;
        if (_pains)
        {
            float land = Now.Places.Sum(p => p.Land), men = Now.Realms.Sum(r => r.Strength);
            foreach (Realm r in Now.Realms) _strain[r.Id] = GrowingPains.Strain((Now.LandOf(r.Id) / land + r.Strength / men) / 2, Tuning.ExpectedPowers);
        }
        foreach (Place p in Now.Places)
        {
            p.HeldDays += 7; p.DaysSinceSack += 7;
            p.Wealth += (1 - p.Wealth) * 0.03f;
            Realm owner = Now.Realm(p.Owner);
            float aim = owner.Culture == p.Culture ? 75 : 45 - GrowingPains.Loyalty(StrainOf(owner));
            p.Loyalty += (aim - p.Loyalty) * 0.05f + (float)(_random.NextDouble() - 0.5) * 8;
            p.Loyalty = Math.Clamp(p.Loyalty, 0, 100);
            p.FoodDays = p.BesiegedDays > 28 ? 0 : 30;
        }
        foreach (Realm r in Now.Realms.ToList())
        {
            r.Strength += (float)Math.Max(-r.Strength * 0.05, (Full(r) - r.Strength) * _rules.Regrow);
            if (r.FromRebellion) r.DaysSinceRising += 7;
        }
        Now.MasterlessMen = (int)(Now.MasterlessMen * 0.96);
        Wars();
        Rebellions();
        Deaths();
        LeadPlayer();
        _losses.RemoveAll(l => Now.Day - l.day > 84);
        Now.MenLost = _losses.Sum(l => l.men);
        Now.WorldWealth = Now.Places.Average(p => p.Wealth);
    }

    void Wars()
    {
        foreach (Realm a in Now.Realms.ToList())
        {
            List<Realm> neighbours = Now.Realms.Where(b => b != a && Border(a, b).Count > 0).ToList();
            if (a.Enemies.Count == 0 && neighbours.Count > 0 && Chance(0.08)) War(a, neighbours.OrderBy(b => b.Strength * (0.5 + _random.NextDouble())).First());
            foreach (string id in a.Enemies.ToList())
            {
                Realm b = Now.Realm(id);
                if (b == null) { a.Enemies.Remove(id); continue; }
                if (string.CompareOrdinal(a.Id, b.Id) > 0) continue; // each war once
                if (Chance(0.05)) { Peace(a, b); continue; }
                if (!Chance(0.4) || a.Strength < 1 || b.Strength < 1) continue;
                double x = Math.Pow(a.Strength, _rules.Odds), y = Math.Pow(b.Strength, _rules.Odds);
                (Realm winner, Realm loser) = Chance(x / (x + y)) ? (a, b) : (b, a);
                double fought = Math.Min(winner.Strength, loser.Strength) * 0.6;
                Lose(winner, fought * _rules.WinnerLoses); Lose(loser, fought * _rules.LoserLoses);
                List<Place> border = Border(winner, loser);
                if (border.Count == 0) continue;
                Place target = border.OrderByDescending(p => p.BesiegedDays).ThenBy(p => p.Loyalty).First();
                target.BesiegedDays += 14;
                if (Chance(0.5)) Take(target, winner, Chance(0.3));
            }
        }
        foreach (Place p in Now.Places.Where(p => p.BesiegedDays > 0 && Chance(0.2))) p.BesiegedDays = 0;
    }

    /// <summary>As in the game: a disloyal town may rise, and its clan usually ends up in some kingdom.</summary>
    void Rebellions()
    {
        foreach (Place p in Now.Places.Where(p => p.IsTown && p.Loyalty <= 25 && !Now.Realm(p.Owner).FromRebellion && Chance(0.25)).ToList())
        {
            Realm lord = Now.Realm(p.Owner);
            var clan = new Realm { Id = "r" + _named++, Culture = p.Culture, Strength = 300, FromRebellion = true };
            clan.Leader = "leader_" + clan.Id;
            Now.Realms.Add(clan);
            War(clan, lord);
            Take(p, clan, false); Taken--;
        }
        foreach (Realm clan in Now.Realms.Where(r => r.FromRebellion && r.DaysSinceRising > 35 && Chance(0.1)).ToList())
        {
            List<Realm> hosts = Now.Realms.Where(r => !r.FromRebellion && !clan.Enemies.Contains(r.Id)).ToList();
            if (hosts.Count == 0) continue;
            Realm host = hosts.FirstOrDefault(r => r.Culture == clan.Culture) ?? Any(hosts);
            Join(clan, host);
        }
    }

    void Join(Realm clan, Realm host)
    {
        foreach (Place p in Now.Of(clan.Id).ToList()) { p.Owner = host.Id; p.HeldDays = 0; }
        host.Strength += clan.Strength;
        Remove(clan);
    }

    void Remove(Realm r)
    {
        Now.Realms.Remove(r);
        foreach (Realm other in Now.Realms) other.Enemies.Remove(r.Id);
    }

    void Deaths()
    {
        foreach (Realm r in Now.Realms.Where(r => !Now.Of(r.Id).Any()).ToList())
        {
            Remove(r);
            if (r.FromRebellion) continue;
            Died++;
            Now.Fallen.Add(new FallenRealm { Id = r.Id, Culture = r.Culture, Heir = Chance(0.7) ? "heir_" + r.Id : null });
        }
    }

    /// <summary>The player: grows with money, now and then loses everything.</summary>
    void LeadPlayer()
    {
        _purse = Math.Min(3, _purse + 0.02 + _men / 2000);
        if (_men < 120) _men += Math.Min(6, _purse * 5);
        if (Chance(0.02)) { _men = 4; _purse *= _random.NextDouble() * 0.2; }
        _bestMen = Math.Max(_bestMen * 0.995, _men);
        var player = new PlayerView { Reading = new PlayerReading(Now.Day, (int)_men, (int)_bestMen, (float)_purse, false, false), Near = Any(Now.Places).Id };
        if (player.Reading.IsStranded) StrandedWeeks++;
        player.CampedDays = Chance(0.1) ? 20 : 0;
        if (Chance(0.5)) player.Friends.Add(new Friend { Kind = (FriendKind)_random.Next(4), Id = "friend", Men = 20 + _random.Next(40), Why = "they have reason to" });
        Now.Player = player;
        foreach (Place p in Now.Places) p.NearPlayer = p.Id == player.Near;
    }

    // ---- Carrying out the manager's orders ----

    public bool Finished(SteeringEvent e) =>
        e.Tool == Tool.Raiders ? _warbands.TryGetValue(e, out int men) && men < 40
        : e.Tool == Tool.Epidemic ? _epidemics.TryGetValue(e, out EpidemicCourse c) && c.Over(Now.Day) : false;

    public void Obey(IEnumerable<Order> orders, IEnumerable<SteeringEvent> events)
    {
        foreach (Order order in orders.Where(o => o.Kind == OrderKind.Begin)) Begin(order.Event);
        foreach (SteeringEvent e in events.Where(e => !e.Imagined && e.Stage == Stage.Event)) Continue(e);
    }

    void Begin(SteeringEvent e)
    {
        Realm helped = Now.Realm(e.For);
        switch (e.Tool)
        {
            case Tool.RebelKingdom:
                Founded++;
                helped.FromRebellion = false; helped.Strength += e.Men;
                Peace(helped, Now.Realm(e.PeaceWith));
                Place partner = Now.Place(e.Partner);
                Realm lord = partner == null ? null : Now.Realm(partner.Owner);
                if (lord?.FromRebellion == true) Join(lord, helped);
                else if (lord != null) { War(helped, lord); Take(partner, helped, false); Taken--; }
                break;
            case Tool.RealmHelp:
                helped.Strength += e.Men;
                if (e.Plan == Plan.AllyAid) Now.Realm(e.Leader).Strength -= e.Men;
                if (e.Plan == Plan.OwnLevies) Now.MasterlessMen -= e.Men;
                Peace(helped, Now.Realm(e.PeaceWith));
                break;
            case Tool.SaviourArmy: _men += e.Men; _purse -= 0.1; break;
            case Tool.CampSickness: _men *= 0.92; break;
            case Tool.Raiders: _warbands[e] = e.Men; Now.MasterlessMen -= e.Men; break;
            case Tool.Epidemic: _epidemics[e] = new EpidemicCourse(e.Place, Now.Day, e.Severity, _seed); break;
        }
    }

    void Continue(SteeringEvent e)
    {
        Place place = Now.Place(e.Place);
        switch (e.Tool)
        {
            case Tool.Unrest: place.Loyalty = Math.Max(0, place.Loyalty - 7 * Tuning.UnrestPerDay * e.Severity); break;
            case Tool.Raiders:
                int men = _warbands[e];
                Lose(Now.Realm(place.Owner), men * 0.3);
                foreach (Place p in Now.Places.Where(p => p == place || p.Links.Contains(place.Id) && p.Owner == place.Owner)) p.Wealth *= 0.92f;
                _warbands[e] = (int)(men * 0.7);
                break;
            case Tool.Epidemic:
                EpidemicCourse course = _epidemics[e];
                course.Spread(Now.Day, Now.Places);
                foreach (Place p in Now.Places.Where(p => course.IsIll(p.Id, Now.Day)))
                {
                    p.Wealth *= 1 - course.WeeklyLoss;
                    Realm owner = Now.Realm(p.Owner);
                    float land = Now.LandOf(owner.Id);
                    Lose(owner, owner.Strength * p.Land / land * course.WeeklyLoss);
                }
                break;
        }
    }
}

static class Simulation
{
    public static readonly ToyRules[] Worlds =
    {
        new() { Name = "even (strength hardly decides)", Odds = 0.5, WinnerLoses = 0.2, LoserLoses = 0.3 },
        new() { Name = "middling", Odds = 1.2, WinnerLoses = 0.15, LoserLoses = 0.4 },
        new() { Name = "snowball (winners lose hardly a man)", Odds = 2, WinnerLoses = 0.05, LoserLoses = 0.5 },
    };

    public sealed class Result
    {
        public List<float> Powers = new();
        public float LargestAtEnd;
        public int OneSidedWeeks, Stranded, Taken, Died, Founded;
        public Director Director;
        public Dictionary<string, int> Verdicts = new();
        public float Wealth;
    }

    public static Result Run(ToyRules rules, int seed, Setting setting, int weeks = 240, Choosing way = Choosing.Weighted, Tool[] allowed = null, bool pains = false)
    {
        var world = new ToyWorld(rules, seed, pains);
        var r = new Result { Director = new Director((uint)seed, setting) { Way = way, Allowed = allowed?.ToHashSet() } };
        for (int i = 0; i < weeks; i++)
        {
            world.Step();
            Week week = r.Director.Look(world.Now, world.Finished);
            // Without the names and numbers in it, so that equal reasons count together.
            foreach (string v in (week.Decision?.Ideas ?? new List<Idea>()).Select(d => d.Tool + ": " + System.Text.RegularExpressions.Regex.Replace(d.Verdict, @"\b[kr]\d+\b|\d+(\.\d+)?", "*")).Distinct())
                r.Verdicts[v] = r.Verdicts.GetValueOrDefault(v) + 1;
            world.Obey(week.Orders, r.Director.Events);
            WorldReading now = world.Now.Read();
            r.Powers.Add(now.EffectivePowers);
            if (now.Judge() == WorldState.OneSided) r.OneSidedWeeks++;
            r.LargestAtEnd = now.LargestShare;
        }
        r.Stranded = world.StrandedWeeks; r.Taken = world.Taken; r.Died = world.Died; r.Founded = world.Founded; r.Wealth = world.Now.WorldWealth;
        return r;
    }

    const int Seeds = 60;
    /// <summary>Campaigns side by side; each has its own world and chance, so the results don't depend on it. Few, to leave the computer usable.</summary>
    static List<Result> Each(Func<int, Result> run) => Enumerable.Range(1, Seeds).AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Clamp(Environment.ProcessorCount / 3, 1, 6)).Select(run).ToList();

    static void Line(string name, ToyRules rules, Setting setting, Choosing way = Choosing.Weighted, params Tool[] allowed) => Line(name, rules, setting, way, false, allowed);
    static void Line(string name, ToyRules rules, Setting setting, Choosing way, bool pains, Tool[] allowed)
    {
        List<Result> all = Each(s => Run(rules, s, setting, 240, way, allowed.Length == 0 ? null : allowed, pains));
        double Avg(Func<Result, double> f) => all.Average(f);
        double Error(Func<Result, double> f) { double m = Avg(f); return Math.Sqrt(all.Sum(r => (f(r) - m) * (f(r) - m)) / (Seeds - 1) / Seeds); }
        double Events(string kind) => Avg(r => r.Director.Log.Count(l => l.Kind == kind));
        FormattableString text = $"{name,-26} {Avg(r => r.Powers[59]),5:0.0} {Avg(r => r.Powers[119]),5:0.0} {Avg(r => r.Powers[239]),5:0.0} ±{Error(r => r.Powers[239]),3:0.0} {Avg(r => r.LargestAtEnd) * 100,6:0}% {Avg(r => r.OneSidedWeeks) / 2.4,7:0}% {Avg(r => r.Died),5:0.0} {Avg(r => r.Founded),5:0.0} {Avg(r => r.Taken),6:0} {Avg(r => r.Stranded),6:0.0} {Avg(r => r.Wealth),5:0.00} {Events("event.begun"),6:0.0} {Events("event.averted"),6:0.0}";
        Console.WriteLine(FormattableString.Invariant(text));
    }

    public static void PrintAll()
    {
        foreach (ToyRules rules in Worlds)
        {
            Console.WriteLine($"\nWorld: {rules.Name}. {Seeds} campaigns of 20 years.");
            Console.WriteLine("                           powers after        ± at largest one-sided realms new   places weeks  wealth events  averted");
            Console.WriteLine("                            5 y  10 y  20 y   20 y  share   of time  died       taken  ruined");
            foreach (Setting s in new[] { Setting.Off, Setting.Watch, Setting.Gentle, Setting.Harsh }) Line(s.ToString(), rules, s);
            Line("Off + growing pains", rules, Setting.Off, Choosing.Weighted, true, new Tool[0]);
            Line("Gentle + growing pains", rules, Setting.Gentle, Choosing.Weighted, true, new Tool[0]);
        }
        Console.WriteLine($"\nHarsh, one tool at a time, world: {Worlds[2].Name}");
        foreach (Tool t in Enum.GetValues<Tool>()) Line("only " + t, Worlds[2], Setting.Harsh, Choosing.Weighted, t);
        Line("Unrest + RebelKingdom", Worlds[2], Setting.Harsh, Choosing.Weighted, Tool.Unrest, Tool.RebelKingdom);
        Console.WriteLine("\nHow it chooses, Harsh, same world");
        foreach (Choosing way in Enum.GetValues<Choosing>()) Line(way.ToString(), Worlds[2], Setting.Harsh, way);

        Console.WriteLine("\nWhat ran, Gentle, middling world, per campaign; and why ideas were turned down");
        List<Result> gentle = Each(s => Run(Worlds[1], s, Setting.Gentle));
        var kinds = gentle.SelectMany(r => r.Director.Log.Where(l => l.Kind == "event.sign")).GroupBy(l => l.Details.Split(',')[0]);
        foreach (var k in kinds.OrderByDescending(k => k.Count())) Console.WriteLine(FormattableString.Invariant($"  {k.Count() / (double)Seeds,5:0.0}  {k.Key}"));
        Console.WriteLine("\n  weeks of 240 in which a tool was given each answer (at least 5)");
        foreach (var v in gentle.SelectMany(r => r.Verdicts).GroupBy(v => v.Key)
            .Select(g => (text: g.Key, weeks: g.Sum(v => v.Value) / (double)Seeds)).Where(v => v.weeks >= 5).OrderBy(v => v.text.Split(':')[0]).ThenByDescending(v => v.weeks))
            Console.WriteLine(FormattableString.Invariant($"  {v.weeks,5:0}  {v.text}"));
        Console.WriteLine("\nOne campaign in words (seed 1):");
        foreach (LoggedEvent l in Run(Worlds[2], 1, Setting.Harsh).Director.Log.Take(14)) Console.WriteLine(FormattableString.Invariant($"  day {l.Day,4:0}  {l.Kind,-14} {l.Details}"));
    }
}

static partial class Program
{
    /// <summary>Only what must hold whatever the numbers are. Whether the manager helps is reported by "sim", not asserted.</summary>
    static void TheSimulation()
    {
        bool same = true, again = true, warned = true, one = true, spaced = true, caused = true, men = true;
        foreach (ToyRules rules in Simulation.Worlds)
            for (int seed = 1; seed <= 6; seed++)
            {
                same &= Simulation.Run(rules, seed, Setting.Off).Powers.SequenceEqual(Simulation.Run(rules, seed, Setting.Watch).Powers);
                foreach (Setting setting in new[] { Setting.Gentle, Setting.Harsh })
                {
                    Simulation.Result r = Simulation.Run(rules, seed, setting);
                    again &= r.Powers.SequenceEqual(Simulation.Run(rules, seed, setting).Powers);
                    float pause = setting == Setting.Harsh ? Tuning.HarshPauses : 1;
                    List<SteeringEvent> large = r.Director.Events.Where(e => Limits.IsLarge(e.Tool)).OrderBy(e => e.SignDay).ToList();
                    warned &= r.Director.Events.All(e => e.BeganDay == null || e.BeganDay - e.SignDay >= Tuning.Warning);
                    spaced &= large.Zip(large.Skip(1), (a, b) => b.SignDay - a.SignDay >= Tuning.BetweenLarge * pause).All(x => x);
                    one &= large.Zip(large.Skip(1), (a, b) => a.EndDay != null && b.SignDay >= a.EndDay).All(x => x);
                    caused &= r.Director.Events.All(e => !string.IsNullOrWhiteSpace(e.Cause)) && r.Director.Events.All(e => e.Men >= 0 && e.NewMen <= e.Men);
                    men &= r.Director.Events.All(e => e.Tool == Tool.SaviourArmy || e.SignDay >= Tuning.QuietStart);
                }
            }
        Check(same, "toy campaigns: Watch leaves the world exactly as Off does");
        Check(again, "the same campaign runs the same way twice");
        Check(warned && caused, "every event had a cause and a warning");
        Check(one && spaced, "large events never overlap and keep their distance");
        Check(men, "the first year is quiet, except for help");
    }
}
