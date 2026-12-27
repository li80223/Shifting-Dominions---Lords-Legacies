using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Outfit = System.Collections.Generic.Dictionary<string, string>;

/// <summary>plan.json, and what it makes of a troop's outfits.</summary>
sealed class Plan
{
    public double HeaviestShare { get; set; }
    public string Cataphract { get; set; }
    public Dictionary<string, bool> Groups { get; set; }
    public Guess Assumptions { get; set; }
    public int HeaviestBody { get; set; }
    public List<Keeper> Heaviest { get; set; }
    public List<Change> Changes { get; set; }

    public sealed class Guess
    {
        public double MenPerLord { get; set; }
        public double LordOutfitsHeaviest { get; set; }
        public double NobleRecruits { get; set; }
        public double SeasonedDays { get; set; }
        public double[] RangeDays { get; set; }
        public double[] UpgradesWhenHired { get; set; }
        public string BasicTroop { get; set; }
        public string NobleTroop { get; set; }
    }
    public sealed class Keeper { public string Troop { get; set; } public string Variant { get; set; } public double Part { get; set; } }
    public sealed class Change
    {
        public string Troop { get; set; } public string Group { get; set; } public string Variant { get; set; } public string Why { get; set; }
        public Outfit Set { get; set; } = new(); public Outfit Swap { get; set; } = new(); public int? Outfits { get; set; }
    }

    public static Plan Load(string path)
    {
        var plan = JsonSerializer.Deserialize<Plan>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true, UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow });
        if (plan.Cataphract is not ("A" or "B")) throw new Exception("cataphract must be A or B");
        if (plan.HeaviestShare is < 0 or > 1) throw new Exception("heaviestShare must be between 0 and 1");
        return plan;
    }

    bool On(string variant) => variant == null || variant == Cataphract;
    public List<Change> Active() => Changes.Where(c => On(c.Variant) && Groups[c.Group]).ToList();
    public List<Keeper> Keepers() => Heaviest.Where(k => On(k.Variant)).ToList();

    /// <summary>Part of the army each troop makes up, for a mean stay of so many days. Follows recruits up their upgrades.</summary>
    public Dictionary<string, double> Army(Func<string, Troop> troop, double days)
    {
        int[] need = { 0, 100, 300, 550, 900, 1300, 1700, 2100 };
        var army = new Dictionary<string, double>();
        void Live(Troop t, double part, bool leader)
        {
            var next = t.Upgrades;
            double stays = part;
            foreach (string id in next)
            {
                Troop up = troop(id);
                double wait = need[Math.Max(1, up.Tier)] / (leader ? 15.0 + 3 * t.Tier : 10.0 + 2 * t.Tier);
                double goes = part / next.Count * Math.Exp(-wait / days);
                stays -= goes;
                Live(up, goes, leader);
            }
            army[t.Id] = army.GetValueOrDefault(t.Id) + stays;
        }
        void Hire(Troop t, double part, int upgrades)
        {
            var next = t.Upgrades;
            if (upgrades == 0 || next.Count == 0 || t.Tier >= 4) { Live(t, part / 3, true); Live(t, part * 2 / 3, false); return; }
            foreach (string id in next) Hire(troop(id), part / next.Count, upgrades - 1);
        }
        for (int k = 0; k < Assumptions.UpgradesWhenHired.Length; k++)
        {
            Hire(troop(Assumptions.BasicTroop), (1 - Assumptions.NobleRecruits) * Assumptions.UpgradesWhenHired[k], k);
            Hire(troop(Assumptions.NobleTroop), Assumptions.NobleRecruits * Assumptions.UpgradesWhenHired[k], k);
        }
        return army;
    }

    public double Lords => Assumptions.LordOutfitsHeaviest / Assumptions.MenPerLord;

    /// <summary>Outfits in ten that stay the heaviest, per troop: the first step that comes within a tenth of a percent of the target.</summary>
    public Dictionary<string, int> InTen(Dictionary<string, double> army)
    {
        for (int step = 0; ; step++)
        {
            var ten = Keepers().ToDictionary(k => k.Troop, k => Math.Min(10, (int)Math.Round(step * k.Part, MidpointRounding.AwayFromZero)));
            if (step == 10 || Lords + ten.Sum(k => army.GetValueOrDefault(k.Key) * k.Value / 10) >= HeaviestShare - 0.001) return ten;
        }
    }

    public List<Outfit> Apply(Troop t, Dictionary<string, int> inTen)
    {
        List<Outfit> before = t.Own(), after = before.Select(o => new Outfit(o)).ToList();
        Outfit shared = t.Shared();
        if (t.UsesBattleSets) throw new Exception(t.Id + " takes battle outfits from a shared list; not supported");
        foreach (Change c in Active().Where(c => c.Troop == t.Id))
        {
            if (c.Set.Keys.Any(shared.ContainsKey)) throw new Exception(t.Id + ": that slot is the same in every outfit; not supported");
            int hits = 0;
            for (int i = 0; i < Math.Min(after.Count, c.Outfits ?? after.Count); i++)
            {
                foreach (var (slot, item) in c.Set) after[i][slot] = item;
                foreach (string slot in after[i].Keys.ToList()) if (c.Swap.TryGetValue(after[i][slot], out string item)) { after[i][slot] = item; hits++; }
            }
            if (c.Swap.Count > 0 && hits == 0) throw new Exception(t.Id + ": nothing to swap; the game's outfit has changed");
        }
        if (!Groups["armour"] || !Keepers().Any(k => k.Troop == t.Id)) return after;
        int heavy = inTen[t.Id];
        return Enumerable.Range(0, heavy).Select(i => before[i % before.Count]).Concat(Enumerable.Range(0, 10 - heavy).Select(i => after[i % after.Count])).ToList();
    }
}
