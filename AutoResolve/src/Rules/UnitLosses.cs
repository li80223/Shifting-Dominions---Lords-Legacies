using System;
using System.Collections.Generic;

namespace OverhaulAutoResolve.Rules
{
    /// <summary>One unit's part of what its party lost of its troop type in a simulated battle.</summary>
    public struct UnitLoss { public string UnitId; public int Killed, Wounded; }

    /// <summary>
    /// Shares the game's real losses, whole men, between the units of one line, for Units. The game says how many fell; we only say who.
    /// </summary>
    public static class UnitLosses
    {
        /// <param name="units">The units as they were before the battle.</param>
        /// <param name="weights">Each unit's part by our rules (<see cref="LossShares.OfFallen"/>). Null, or nothing usable in it: by size, as Units does alone.</param>
        /// <returns>The same units in the same order. Never more than a unit had. The sums are the game's numbers, as far as there were men.</returns>
        public static List<UnitLoss> Share(IReadOnlyList<UnitRecord> units, int killed, int wounded, IReadOnlyList<double> weights)
        {
            var result = new List<UnitLoss>(); var men = new int[units?.Count ?? 0]; var weight = new double[men.Length];
            double sum = 0; bool good = weights != null && weights.Count == men.Length;
            for (int i = 0; i < men.Length; i++)
            {
                men[i] = Math.Max(0, units[i].Men);
                double w = good ? weights[i] : 0;
                if (double.IsNaN(w) || double.IsInfinity(w) || w < 0) good = false; else if (men[i] > 0) sum += w;
            }
            for (int i = 0; i < men.Length; i++) weight[i] = good && sum > 0 ? weights[i] : men[i];
            int[] fell = Deal(Math.Max(0, killed) + Math.Max(0, wounded), men, weight);
            // Who of the fallen died: alike for all units, since they are the same troops under the same surgeon.
            var asWeight = new double[men.Length]; for (int i = 0; i < men.Length; i++) asWeight[i] = fell[i];
            int[] died = Deal(Math.Max(0, killed), fell, asWeight);
            for (int i = 0; i < men.Length; i++) result.Add(new UnitLoss { UnitId = units[i].Id, Killed = died[i], Wounded = fell[i] - died[i] });
            return result;
        }

        /// <summary>Deals out whole numbers by weight, none above its limit; what is left over goes to the largest remainders, then to whoever has room.</summary>
        private static int[] Deal(int total, int[] most, double[] weight)
        {
            var dealt = new int[most.Length]; int left = total;
            while (left > 0)
            {
                double sum = 0; int room = 0;
                for (int i = 0; i < most.Length; i++) if (dealt[i] < most[i]) { sum += weight[i]; room += most[i] - dealt[i]; }
                if (room == 0) break;
                if (room <= left) { for (int i = 0; i < most.Length; i++) dealt[i] = most[i]; break; }
                int before = left; var rest = new List<(double part, int i)>();
                for (int i = 0; i < most.Length; i++)
                {
                    if (dealt[i] >= most[i]) continue;
                    double part = sum > 0 ? before * weight[i] / sum : before * (double)(most[i] - dealt[i]) / room;
                    int whole = (int)Math.Min(most[i] - dealt[i], Math.Floor(part + 1e-9));
                    dealt[i] += whole; left -= whole;
                    if (dealt[i] < most[i]) rest.Add((part - whole, i));
                }
                if (left >= before || left <= rest.Count)
                {
                    rest.Sort((x, y) => x.part != y.part ? y.part.CompareTo(x.part) : x.i.CompareTo(y.i));
                    foreach (var r in rest) { if (left == 0) break; dealt[r.i]++; left--; }
                }
            }
            return dealt;
        }
    }
}
