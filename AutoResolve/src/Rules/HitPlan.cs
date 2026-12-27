using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>
    /// Turns the losses of a round into answers to the game's questions. The game fights a round as a number of hits: each time it
    /// picks a random man on either side and asks whether he falls. We choose the number of hits and the chance for each
    /// pair, so that the losses we worked out are what happens on average. No patch is needed for that.
    /// The game knows a man by party and troop type only, so units of one type in one party are planned together; see <see cref="LossShares"/>.
    /// </summary>
    public sealed class HitPlan
    {
        private readonly Dictionary<(string party, string troop), int> _strikers = new Dictionary<(string, string), int>(), _struck = new Dictionary<(string, string), int>();
        private double[,] _chance, _spared;

        /// <summary>How many hits the game should simulate for the striking side.</summary>
        public int Hits { get; private set; }

        public HitPlan(Side strikers, Side struck, Exchange e)
        {
            int[] row = Lines(strikers, _strikers), column = Lines(struck, _struck);
            int rows = _strikers.Count, columns = _struck.Count;
            var from = new double[rows]; var of = new double[columns];
            for (int s = 0; s < row.Length; s++) from[row[s]] += strikers.Groups[s].Men;
            for (int g = 0; g < column.Length; g++) of[column[g]] += struck.Groups[g].Men;
            _chance = new double[rows, columns]; _spared = new double[rows, columns];
            double total = 0;
            for (int s = 0; s < row.Length; s++)
                for (int g = 0; g < column.Length; g++)
                {
                    _chance[row[s], column[g]] += e.Felled[s, g];
                    _spared[row[s], column[g]] += e.Spared[s, g];
                    total += e.Felled[s, g];
                }
            double all = strikers.Men, enemies = struck.Men;
            if (total <= 0 || all <= 0 || enemies <= 0) { _chance = new double[rows, columns]; return; }

            // Enough hits for the usual chance on average, and for the hardest hit line to be possible at all.
            double needed = total / Tuning.UsualChance;
            for (int g = 0; g < columns; g++)
            {
                double lost = 0;
                for (int s = 0; s < rows; s++) lost += _chance[s, g];
                if (of[g] > 0) needed = Math.Max(needed, lost * enemies / of[g]);
            }
            Hits = Math.Max(1, Math.Min(Tuning.MostHits, (int)Math.Ceiling(needed)));

            for (int g = 0; g < columns; g++)
            {
                double wanted = 0;
                for (int s = 0; s < rows; s++)
                {
                    double felled = _chance[s, g];
                    _spared[s, g] = felled > 0 ? _spared[s, g] / felled : 0;
                    if (from[s] <= 0 || of[g] <= 0) { _chance[s, g] = 0; continue; }
                    _chance[s, g] = felled * all * enemies / (Hits * from[s] * of[g]);
                    wanted += _chance[s, g] * from[s];
                }
                // Where a few men do more than their hits allow, others of their side get the credit: who falls matters more than by whom.
                for (int pass = 0; pass < rows; pass++)
                {
                    double got = 0, free = 0;
                    for (int s = 0; s < rows; s++)
                    {
                        if (_chance[s, g] >= 1) { _chance[s, g] = 1; got += from[s]; }
                        else { got += _chance[s, g] * from[s]; free += from[s]; }
                    }
                    if (free <= 0 || wanted - got < 1e-9) break;
                    for (int s = 0; s < rows; s++) if (_chance[s, g] < 1) _chance[s, g] += (wanted - got) / free;
                }
            }
        }

        /// <summary>The chance that this hit fells the man, and, if it does, that he survives for certain. False for men who weren't planned for.</summary>
        public bool TryGet(string strikerParty, string strikerTroop, string struckParty, string struckTroop, out float chance, out float spared)
        {
            chance = spared = 0f;
            if (!_strikers.TryGetValue((strikerParty, strikerTroop), out int s) || !_struck.TryGetValue((struckParty, struckTroop), out int g)) return false;
            chance = (float)_chance[s, g]; spared = (float)_spared[s, g];
            return true;
        }

        private static int[] Lines(Side side, Dictionary<(string, string), int> lines)
        {
            var of = new int[side.Groups.Count];
            for (int i = 0; i < of.Length; i++)
            {
                var key = (side.Groups[i].PartyId, side.Groups[i].Troop.Id);
                if (!lines.TryGetValue(key, out of[i])) lines[key] = of[i] = lines.Count;
            }
            return of;
        }
    }

    /// <summary>
    /// How hard each unit was hit over a whole battle, for Units: the game only reports losses per party and troop type.
    /// </summary>
    public sealed class LossShares
    {
        /// <summary>All who fell, and those of them who may die: neither knocked out nor felled by a blunt blow.</summary>
        private readonly Dictionary<string, double> _fell = new Dictionary<string, double>(), _lost = new Dictionary<string, double>();
        private readonly Dictionary<string, (string, string)> _line = new Dictionary<string, (string, string)>();

        public void Add(Side struck, Exchange e)
        {
            for (int g = 0; g < struck.Groups.Count; g++)
            {
                Group unit = struck.Groups[g];
                _fell.TryGetValue(unit.Id, out double fell); _lost.TryGetValue(unit.Id, out double lost);
                _fell[unit.Id] = fell + e.LossesOf(g);
                // How many of these the surgeon saves is alike for one troop type in one party, so it drops out of the shares.
                _lost[unit.Id] = lost + Math.Max(0, e.LossesOf(g) - e.SparedOf(g));
                _line[unit.Id] = (unit.PartyId, unit.Troop.Id);
            }
        }

        /// <summary>Whether this unit was there and anyone of its party and troop type was lost for good.</summary>
        public bool LineLost(string unitId)
        {
            if (!_line.TryGetValue(unitId, out var line)) return false;
            foreach (var other in _line) if (other.Value == line && _lost[other.Key] > 1e-9) return true;
            return false;
        }

        /// <summary>This unit's share of the men its party lost for good of its troop type, the wounded not counted. 0 when none were or the unit wasn't there.</summary>
        public float Of(string unitId) => Part(_lost, unitId);

        /// <summary>The same for all who fell, the wounded too.</summary>
        public float OfFallen(string unitId) => Part(_fell, unitId);

        private float Part(Dictionary<string, double> of, string unitId)
        {
            if (!_line.TryGetValue(unitId, out var line)) return 0f;
            double all = 0;
            foreach (var other in _line) if (other.Value == line) all += of[other.Key];
            return all > 0 ? (float)(of[unitId] / all) : 0f;
        }
    }
}
