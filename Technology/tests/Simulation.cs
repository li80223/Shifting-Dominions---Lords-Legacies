using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OverhaulTechnology.Rules;

/// <summary>
/// Fifty towns with four villages each over ten years. Where it stands in for the game (prosperity, sieges, raids), its rules are ours
/// and simpler than the game's: it shows whether our numbers hold together, not what the game will do.
/// </summary>
sealed class ToyWorld
{
    public const int Towns = 50, PerTown = 4, Year = 84;
    sealed class Village { public SettlementState State; public Good Makes; public float Hearths, Start, PerHearth; public int LootedDays; }
    sealed class Place
    {
        public StoryPlace Story; public Market Market = new Market(); public List<Village> Villages = new List<Village>(); public List<Workshop> Shops = new List<Workshop>();
        public Workshop Craftsmen; public int Danger; public float X, Y, Trade, UsualTrade, Fed = 1f, LowestCraft = 9f; public int[] Known;
    }
    public sealed class Row
    {
        public int Year, Trips, Robbed, Starving, Closed, Closures, Changes, Events, Requests, Sieges, Taken; public Branch Branch; public int[] Tiers = new int[7];
        public float Wealth, Craft, Ruins, GearPrice, FinePrice, FoodPrice, RawPrice, Shop, Moved; public int Recovering;
    }

    readonly Random _random;
    readonly List<Place> _places = new List<Place>();
    readonly List<Caravan> _caravans = new List<Caravan>();
    readonly List<Market> _markets;
    readonly float _sieges, _raids, _war, _roads;
    readonly WorldStory _story = new WorldStory();
    readonly StoryTeller _teller = new StoryTeller();
    readonly Pressures _pressures = new Pressures();
    public readonly List<Row> Rows = new List<Row>();
    public bool Broken;
    public float Dearest;

    /// <summary>Sieges and raided villages per town and year; war from 0 to 1; how much longer than straight the roads are.</summary>
    public ToyWorld(int seed, float sieges, float raids, float war, float roads = 1.27f)
    {
        _random = new Random(seed); _sieges = sieges; _raids = raids; _war = war; _roads = roads;
        var raws = new[] { Good.Ore, Good.Wood, Good.Fibre, Good.Hides, Good.Horses };
        int raw = 0;
        var order = Enumerable.Range(0, Towns).OrderBy(_ => _random.Next()).ToArray();
        for (int i = 0; i < Towns; i++)
        {
            float wealth = 1700f + 3900f * order[i] / (Towns - 1);
            var p = new Place { X = i % 10 + (float)_random.NextDouble() * 0.5f, Y = i / 10 + (float)_random.NextDouble() * 0.5f };
            p.Story = new StoryPlace { State = SettlementState.AtStart("town_" + i.ToString("00"), SettlementKind.Town, wealth, (CraftField)_random.Next(5)), Realm = "realm_" + (i % 10 / 4 + i / 25 * 3), Prosperity = wealth };
            for (int v = 0; v < PerTown; v++)
            {
                float hearths = 150f + _random.Next(450);
                p.Villages.Add(new Village { State = SettlementState.AtStart("v", SettlementKind.Village, hearths), Makes = v < 2 ? Good.Food : raws[raw++ % 5], Hearths = hearths, Start = hearths });
            }
            for (int s = 0; s < 4; s++) p.Shops.Add(new Workshop("w" + i + s, (ShopKind)((i * 4 + s) % 8), "ai", false, Tuning.ShopCapital));
            p.Craftsmen = new Workshop("c" + i, ShopKind.Craftsmen, null, false, 0f);
            _places.Add(p);
        }
        for (int i = 0; i < Towns; i++) _places[i].Known = Enumerable.Range(0, Towns).Where(j => j != i).OrderBy(j => Days(i, j)).Take(10).ToArray();
        _markets = _places.Select(p => p.Market).ToList();

        // Not the game's figures: villages are set to produce a little more than a world at peace would use.
        var need = new float[Market.Goods];
        float all = _places.Sum(p => p.Story.Prosperity) / 1000f;
        void Want(Good g, float amount)
        {
            need[(int)g] += amount;
            Recipe r = Tuning.Recipes.FirstOrDefault(x => x.Makes == g);
            if (r != null) foreach (Amount u in r.Uses) Want(u.Good, u.Count * amount);
        }
        foreach (Good g in Enum.GetValues(typeof(Good))) Want(g, Tuning.Info(g).Need * all);
        foreach (IGrouping<Good, Village> kind in _places.SelectMany(p => p.Villages).GroupBy(v => v.Makes))
        {
            float hearths = kind.Sum(v => v.Hearths);
            foreach (Village v in kind) v.PerHearth = need[(int)kind.Key] * 1.15f / hearths;
        }
        foreach (Place p in _places)
        {
            p.Market.Consume(p.Story.Prosperity, 0f);
            Needs(p);
            foreach (Good g in Enum.GetValues(typeof(Good))) p.Market.Add(g, p.Market.Enough(g) * (Tuning.Info(g).IsGear ? 2f : 1f));
        }
        for (int i = 0; i < Caravans.Count(60); i++) _caravans.Add(new Caravan(i % Towns));
    }

    float Days(int a, int b)
    {
        float x = _places[a].X - _places[b].X, y = _places[a].Y - _places[b].Y;
        return (0.3f + (float)Math.Sqrt(x * x + y * y)) * 1.2f * _roads;
    }

    void Needs(Place p)
    {
        var need = new float[Market.Goods];
        foreach (Workshop w in p.Shops) w.AddNeed(p.Story.State, p.Market, need);
        p.Craftsmen.AddNeed(p.Story.State, p.Market, need, Tuning.CraftsmenPer1000 * p.Story.Prosperity / 1000f);
        for (int g = 0; g < need.Length; g++) p.Market.SetWorkNeed((Good)g, need[g]);
    }

    bool Chance(double perYear) => _random.NextDouble() < perYear / Year;

    public ToyWorld Run(int years = 10)
    {
        for (int year = 0; year < years; year++)
        {
            var row = new Row { Year = year + 1 };
            for (int day = year * Year; day < (year + 1) * Year; day++) Day(day, row);
            End(row);
            Rows.Add(row);
        }
        return this;
    }

    void Day(int day, Row row)
    {
        // Poor realms raise smaller armies: war shrinks with the wealth that pays for it.
        float means = Math.Min(1f, Math.Max(0.25f, _places.Average(p => p.Story.Prosperity) / 3650f));
        foreach (Place p in _places)
        {
            SettlementState s = p.Story.State;
            if (Chance(_sieges * means))
            {
                row.Sieges++; p.Danger = 25;
                foreach (Village v in p.Villages) v.LootedDays = Math.Max(v.LootedDays, 5);
                int dice = _random.Next(10); // four in ten hold; of the rest a third each way
                if (dice < 4) s.Suffer(Blow.Besieged);
                else
                {
                    row.Taken++;
                    Blow blow = dice < 6 ? Blow.TakenMercy : dice < 9 ? Blow.TakenPillaged : Blow.TakenDevastated;
                    s.Suffer(blow);
                    p.Story.Prosperity *= blow == Blow.TakenMercy ? 0.93f : blow == Blow.TakenPillaged ? 0.86f : 0.79f;
                    int from = p.Known.FirstOrDefault(k => _places[k].Story.Realm != p.Story.Realm);
                    p.Story.Realm = _places[from].Story.Realm;
                }
            }
            if (Chance(_raids * means))
            {
                Village v = p.Villages[_random.Next(PerTown)];
                v.State.Suffer(Blow.Raided); v.Hearths *= 0.6f; v.LootedDays = 20; s.Suffer(Blow.VillageRaided); p.Danger = Math.Max(p.Danger, 15);
            }
            bool safe = p.Danger-- <= 0;
            float output = 1f + _pressures.Of(s.Id, Pressures.Output);
            foreach (Village v in p.Villages)
            {
                v.State.Recover(safe && v.LootedDays <= 0, _story.Branch);
                if (v.LootedDays-- > 0) continue;
                v.Hearths += 0.8f * (1f - v.State.Devastation) * (1f - v.Hearths / 900f);
                if (p.Market.Stock(v.Makes) < p.Market.Enough(v.Makes) * 6f + 200f) p.Market.Add(v.Makes, v.Hearths * v.PerHearth * (1f - 0.5f * v.State.Devastation) * output);
            }
            foreach (Workshop w in p.Shops) { w.Work(s, p.Market); string did = w.OwnerDecides(s, p.Market); if (did == "closed") row.Closures++; else if (did == "changed") row.Changes++; }
            p.Craftsmen.Work(s, p.Market, Tuning.CraftsmenPer1000 * p.Story.Prosperity / 1000f);
            if (Tuning.Choice.FreeArtisans)
                foreach (Good g in Enum.GetValues(typeof(Good)))
                    if (Tuning.Info(g).IsGear && p.Market.Stock(g) < p.Market.Enough(g)) p.Market.Add(g, Tuning.Info(g).Need * p.Story.Prosperity / 1000f);
            p.Fed = p.Market.Consume(p.Story.Prosperity, _war);
            bool hungry = p.Fed < 0.5f;
            if (hungry) row.Starving++;
            Needs(p);
            p.Market.Reprice();
            p.Trade *= 1f - 1f / 30f;
            if (day == 90) p.UsualTrade = Math.Max(0.05f, _places.Average(x => x.Trade));
            s.Live(new DayOfLife(safe, hungry, p.UsualTrade > 0f ? p.Trade / p.UsualTrade : 1f), _story.Branch);
            float wealth = p.Story.Prosperity;
            p.Story.Prosperity = Math.Max(300f, wealth + 1.5f * (1f - wealth / 6000f) + (wealth < 1500f ? 2f : 0f) - 4f * s.Devastation - 12f * (1f - p.Fed) + _pressures.Of(s.Id, Pressures.Prosperity));
            p.LowestCraft = Math.Min(p.LowestCraft, s.Craft);
        }

        foreach (Caravan c in _caravans)
        {
            if (c.DaysLeft > 0f)
            {
                c.DaysLeft -= 1f;
                if (_random.NextDouble() < 0.004 * _war) { Caravans.Rob(c, _markets[c.To]); row.Robbed++; c.From = c.To; c.DaysLeft = 5f; }
                if (c.DaysLeft > 0f) continue;
                if (c.Cargo.Any(x => x > 0f))
                {
                    row.Trips++; row.Moved += c.Paid;
                    _places[c.To].Trade += 1f; _places[c.From].Trade += 0.5f;
                    Knowledge.Trade(_places[c.From].Story.State, _places[c.To].Story.State, 1f);
                    Caravans.Sell(c, _markets[c.To]);
                }
            }
            if (!Caravans.SetOut(c, _markets, _places[c.To].Known, Days))
            {   // Nothing pays here: go and look next door, empty.
                int next = _places[c.To].Known[_random.Next(4)];
                c.DaysLeft = Days(c.To, next); c.From = c.To; c.To = next;
            }
        }

        _pressures.Day();
        List<StoryPlace> places = _places.Select(p => p.Story).ToList();
        WorldMeasure world = StoryTeller.Measure(places);
        if (_story.Review(day / (float)Year, world)) _teller.BranchChosen(day);
        Told told = _teller.Day(day, _story.Branch, world, places);
        if (told != null)
        {
            row.Events++; if (told.Request.HasValue) row.Requests++;
            StoryTeller.Apply(told, 0, places.First(p => p.State.Id == told.Place).State, _pressures);
        }
        foreach (Market m in _markets)
            foreach (Good g in Enum.GetValues(typeof(Good)))
            {
                float stock = m.Stock(g), dear = m.Dearness(g);
                if (!(stock >= 0f) || float.IsInfinity(stock) || !(dear >= Tuning.Info(g).Low - 0.01f) || !(dear <= Tuning.Info(g).High + 0.01f)) Broken = true;
                Dearest = Math.Max(Dearest, dear);
            }
    }

    float Price(params Good[] goods) => _markets.Average(m => goods.Average(m.Dearness));

    void End(Row row)
    {
        row.Branch = _story.Branch;
        row.Wealth = _places.Average(p => p.Story.Prosperity);
        row.Craft = _places.Average(p => p.Story.State.Craft);
        row.Ruins = _places.Average(p => p.Story.State.Devastation);
        foreach (Place p in _places) row.Tiers[p.Story.State.GearTier]++;
        row.GearPrice = Price(Good.PlainWeapons, Good.GoodWeapons, Good.PlainArmour, Good.GoodArmour, Good.PlainBows, Good.GoodBows);
        row.FinePrice = Price(Good.FineWeapons, Good.FineArmour, Good.FineBows);
        row.FoodPrice = Price(Good.Food);
        row.RawPrice = Price(Good.Ore, Good.Wood, Good.Fibre, Good.Hides);
        row.Closed = _places.Sum(p => p.Shops.Count(w => w.State == ShopState.Closed));
        row.Shop = _places.Average(p => p.Shops.Average(w => w.Profit));
        row.Recovering = _places.Count(p => p.Story.State.Craft > p.LowestCraft + 0.3f);
    }
}

static partial class Program
{
    static void Table(string title, ToyWorld w)
    {
        Console.WriteLine("  " + title);
        Console.WriteLine("  year  wealth craft ruins | towns at gear tier 0-6     | gear  fine  food  raw | trips moved/1000 robbed | hungry closed changed shut profit | taken  back  road");
        foreach (ToyWorld.Row r in w.Rows)
            Console.WriteLine($"  {r.Year,4}  {r.Wealth,6:0} {r.Craft,5:0.00} {r.Ruins,5:0.00} | {string.Join(" ", r.Tiers.Select(t => t.ToString().PadLeft(3)))} | {r.GearPrice,4:0.00}  {r.FinePrice,4:0.00}  {r.FoodPrice,4:0.00} {r.RawPrice,4:0.00} | {r.Trips,5} {r.Moved / 1000f,7:0} {r.Robbed,8} | {r.Starving,6} {r.Closures,6} {r.Changes,7} {r.Closed,4} {r.Shop,6:0} | {r.Taken,5} {r.Recovering,5}  {r.Branch}");
    }

    /// <summary>Up to four at a time, so that the PC stays usable.</summary>
    static ToyWorld[] InParallel(Func<ToyWorld>[] makers)
    {
        var made = new ToyWorld[makers.Length];
        Parallel.For(0, makers.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => made[i] = makers[i]());
        return made;
    }

    static void TenYears()
    {
        Console.WriteLine("27. Ten years in fifty towns");
        ToyWorld Peaceful(int seed) => new ToyWorld(seed, 0.1f, 0.3f, 0.1f).Run();
        ToyWorld Normal(int seed) => new ToyWorld(seed, 0.6f, 1.5f, 0.5f).Run();
        ToyWorld Bloody(int seed) => new ToyWorld(seed, 1.2f, 3f, 1f).Run();
        // The worlds share nothing but the settings, which stay the same while a batch runs.
        var makers = new Func<ToyWorld>[] { () => Peaceful(1), () => Peaceful(2), () => Peaceful(3), () => Normal(1), () => Normal(2), () => Normal(3), () => Bloody(1), () => Bloody(2), () => Bloody(3), () => Normal(1) };
        ToyWorld[] made = InParallel(makers), peace = made[0..3], normal = made[3..6], blood = made[6..9];
        Table("Peaceful", peace[0]); Table("Normal", normal[0]); Table("Very bloody", blood[0]);
        ToyWorld.Row Last(ToyWorld w) => w.Rows[9];
        var all = peace.Concat(normal).Concat(blood).ToList();
        float Start = 3650f;
        int Middle(ToyWorld.Row r) { int n = 0; for (int t = 0; t < 7; t++) { n += r.Tiers[t]; if (n >= 25) return t; } return 6; }

        Check(all.All(w => !w.Broken), "no stock below zero and no price outside its range, on any day");
        Check(string.Join(",", made[9].Rows.Select(r => r.Wealth)) == string.Join(",", normal[0].Rows.Select(r => r.Wealth)), "the same seed gives the same world");
        Check(normal.All(w => Last(w).Wealth < Start * 0.95f), "in a normal world wealth falls");
        Check(blood.Zip(normal).All(x => Last(x.First).Wealth < Last(x.Second).Wealth) && normal.Zip(peace).All(x => Last(x.First).Wealth < Last(x.Second).Wealth), "and the more war, the poorer");
        Check(normal.All(w => Middle(Last(w)) is 3 or 4), "middle towns end at gear tier 3 or 4");
        Check(peace.All(w => Middle(Last(w)) >= 4), "in peace most know-how survives");
        Check(blood.All(w => Last(w).Craft > 0.8f && Last(w).Wealth > 700f), "even the bloodiest world isn't empty");
        Check(normal.All(w => Last(w).Tiers.Count(t => t > 0) >= 3), "towns differ: at least three tiers side by side");
        Check(normal.All(w => Last(w).Recovering >= 5), "some places recover");
        Check(peace.Concat(normal).All(w => w.Rows.All(r => r.FoodPrice < 2.5f && r.RawPrice < 2.5f && r.GearPrice < 2.5f)), "in peace and in a normal world no average price reaches 2.5 times the usual");
        Check(blood.All(w => Last(w).FoodPrice < w.Rows.Max(r => r.FoodPrice) * 0.9f && Last(w).RawPrice < w.Rows.Max(r => r.RawPrice)), "in the bloodiest, food and materials get very dear, and come down again");
        Check(normal.All(w => Last(w).FinePrice > Last(w).GearPrice), "fine gear grows dearer than common gear");
        Check(normal.All(w => w.Rows.All(r => r.Closed < 100)), "at least half the workshops stay open");

        Check(peace.All(w => w.Rows.Average(r => r.Shop) is > 50f and < 200f), "in peace an average workshop earns 50 to 200 gold a day over the ten years");
        Console.WriteLine("      profit a day, and closures in ten years: " + string.Join(", ", new[] { ("peaceful", peace), ("normal", normal), ("very bloody", blood) }.Select(x => $"{x.Item1} {x.Item2.Average(w => w.Rows.Average(r => r.Shop)):0} and {x.Item2.Average(w => w.Rows.Sum(r => r.Closures)):0}")));
        Check(normal.Concat(blood).All(w => w.Rows.Sum(r => r.Closures) > 0) && blood.Sum(w => w.Rows.Sum(r => r.Closures)) > peace.Sum(w => w.Rows.Sum(r => r.Closures)), "some close in war, and more in the bloodiest world than in peace");

        Console.WriteLine("28. The options, in the normal world after ten years (three worlds each)");
        Console.WriteLine("  option                          wealth craft tier  gear  fine | trips moved/1000 hungry shut profit");
        var results = new Dictionary<string, ToyWorld.Row[]>();
        void Try(string name, Action<Options> set, float roads = 1.27f)
        {
            Tuning.Choice = new Options(); set(Tuning.Choice);
            ToyWorld.Row[] r = InParallel(Enumerable.Range(1, 3).Select(s => (Func<ToyWorld>)(() => new ToyWorld(s, 0.6f, 1.5f, 0.5f, roads).Run())).ToArray()).Select(Last).ToArray();
            Tuning.Choice = new Options();
            results[name] = r;
            Console.WriteLine($"  {name,-30} {r.Average(x => x.Wealth),7:0} {r.Average(x => x.Craft),5:0.00} {r.Average(Middle),4:0.0}  {r.Average(x => x.GearPrice),4:0.00}  {r.Average(x => x.FinePrice),4:0.00} | {r.Average(x => x.Trips),5:0} {r.Average(x => x.Moved) / 1000f,7:0} {r.Average(x => x.Starving),8:0} {r.Average(x => x.Closed),4:0} {r.Average(x => x.Shop),6:0}");
        }
        Try("suggested", o => { });
        Try("one craft", o => o.SplitCrafts = false);
        Try("all craft comes back", o => o.LostForGood = 0f);
        Try("no craft comes back", o => o.LostForGood = 1f);
        Try("trade doesn't teach", o => o.TradeTeaches = false);
        Try("game's gear prices", o => o.NarrowGearPrices = true);
        Try("game's free artisans", o => o.FreeArtisans = true);
        Try("long roads, no answer", o => o.LongRoads = LongRoadAnswer.None);
        Try("long roads, more caravans", o => o.LongRoads = LongRoadAnswer.MoreCaravans);
        Try("straight roads, no answer", o => o.LongRoads = LongRoadAnswer.None, 1f);
        float Of(string name, Func<ToyWorld.Row, float> what) => results[name].Average(what);
        Check(Of("all craft comes back", r => r.Craft) > Of("suggested", r => r.Craft) && Of("suggested", r => r.Craft) > Of("no craft comes back", r => r.Craft), "the more is lost for good, the less is left");
        Check(Of("game's free artisans", r => r.FinePrice) < Of("suggested", r => r.FinePrice), "with the game's artisans fine gear stays cheap, whatever was lost");
        Check(Of("long roads, no answer", r => r.Trips) < Of("straight roads, no answer", r => r.Trips), "longer roads mean fewer trips");
    }
}
