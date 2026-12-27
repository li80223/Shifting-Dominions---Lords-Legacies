using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RegionMovement
{
    /// <summary>Plain-text summary of a region map, for the Reports folder and the offline test.</summary>
    public static class RegionReport
    {
        public static string Describe(RegionMap map, Region r)
        {
            if (r == null) return "outside any region";
            var sb = new StringBuilder();
            sb.Append("Region ").Append(r.Id).Append(": ").Append(KindText(map, r));
            if (r.IsLand) sb.Append(", about ").Append(r.BaseHours.ToString("0.0", CultureInfo.InvariantCulture)).Append(" h to cross at base speed");
            int walk = r.Links.Count(l => l.CrossEdge > 0);
            if (r.IsLand) sb.Append(", ").Append(walk).Append(walk == 1 ? " way on by land" : " ways on by land");
            if (r.Ports.Count > 0) sb.Append(", port of ").Append(string.Join(", ", r.Ports.Select(p => p.Name)));
            else if (r.IsLand && r.Links.Any(l => (l.Kind & LinkKind.Shore) != 0)) sb.Append(", landing shore");
            return sb.ToString();
        }

        public static string KindText(RegionMap map, Region r)
        {
            switch (r.Kind)
            {
                case RegionKind.Water:
                    return r.WaterType == 18 ? "coastal sea" : r.WaterType == 19 ? "open sea" : r.WaterType == 11 ? "river"
                         : r.WaterType == 22 ? "stream" : r.WaterType == 25 ? "under a bridge" : "water";
                case RegionKind.Blocked: return "impassable on foot";
                case RegionKind.Town: return "town block, " + r.Seat.Name;
                case RegionKind.Castle: return "castle block, " + r.Seat.Name;
                case RegionKind.Village: return "village block, " + r.Seat.Name;
                case RegionKind.Held: return "held by " + (map.SeatById(r.Territory)?.Name ?? "?");
                default: return "wilds";
            }
        }

        public static string Summary(RegionMap map)
        {
            var inv = CultureInfo.InvariantCulture;
            List<Region> all = map.Regions.Where(r => r != null).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("Regions: " + all.Count);
            foreach (RegionKind k in Enum.GetValues(typeof(RegionKind)))
                sb.AppendLine("  " + k + ": " + all.Count(r => r.Kind == k));

            double[] hours = all.Where(r => r.IsLand).Select(r => r.Hours).OrderBy(h => h).ToArray();
            if (hours.Length > 0)
                sb.AppendLine("Land crossing hours: 10% " + Q(hours, .1).ToString("0.00", inv) + ", median " + Q(hours, .5).ToString("0.00", inv)
                              + ", 90% " + Q(hours, .9).ToString("0.00", inv) + ", max " + hours[hours.Length - 1].ToString("0.00", inv));

            foreach (LinkKind k in new[] { LinkKind.Walk, LinkKind.Sail, LinkKind.Shore, LinkKind.Port })
                sb.AppendLine("Region pairs linked by " + k + ": " + all.Sum(r => r.Links.Count(l => (l.Kind & k) != 0 && l.To > r.Id)));

            var ports = map.Seats.Where(s => s.HasPort).ToList();
            sb.AppendLine("Ports: " + ports.Count + " (" + ports.Count(s => s.Kind == 't') + " towns, " + ports.Count(s => s.Kind == 'c') + " castles, "
                          + ports.Count(s => s.Kind == 'v') + " villages); without a dock block: " + ports.Count(s => map.RegionOfFace(s.WaterFace) == null)
                          + "; port blocks not on the shore: " + all.Count(r => r.Ports.Count > 0 && !r.Links.Any(l => (l.Kind & LinkKind.Shore) != 0)));
            sb.AppendLine("Land blocks nobody can walk on (rural area, nearly all under towns and castles): " + all.Count(r => r.IsLand && r.SpotFaces.Length == 0));
            sb.AppendLine("Settlements not on open land: " + map.Seats.Count(s => s.LandFace < 0));
            sb.AppendLine("Land blocks on a shore: " + all.Count(r => r.IsLand && r.Links.Any(l => (l.Kind & LinkKind.Shore) != 0)));

            // Pieces of land you can walk between without a boat.
            var seen = new HashSet<int>();
            var sizes = new List<int>();
            foreach (Region start in all.Where(r => r.IsLand && r.SpotFaces.Length > 0))
            {
                if (!seen.Add(start.Id)) continue;
                int size = 0;
                var stack = new Stack<Region>();
                stack.Push(start);
                while (stack.Count > 0)
                {
                    Region r = stack.Pop();
                    size++;
                    foreach (Link l in r.Links)
                        if (l.CrossEdge > 0 && map.Regions[l.To].IsLand && seen.Add(l.To)) stack.Push(map.Regions[l.To]);
                }
                sizes.Add(size);
            }
            sizes.Sort((a, b) => b.CompareTo(a));
            sb.AppendLine("Walkable land pieces: " + sizes.Count + "; largest " + string.Join(", ", sizes.Take(6)) + " regions");
            return sb.ToString();
        }

        private static double Q(double[] sorted, double p) => sorted[(int)Math.Floor(p * (sorted.Length - 1))];
    }
}
