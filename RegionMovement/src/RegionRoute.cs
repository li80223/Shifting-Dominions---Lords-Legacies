using System;
using System.Collections.Generic;

namespace RegionMovement
{
    /// <summary>Route search over the region graph on foot (A*). Safe to call from several threads at once.</summary>
    public static class RegionRoute
    {
        /// <summary>Route cost of stepping between neighbouring regions: half of each one's terrain-weighted crossing.</summary>
        public static double StepHours(Region a, Region b) => (Math.Max(a.Hours, 0.25) + Math.Max(b.Hours, 0.25)) / 2;

        [ThreadStatic] private static double[] _cost;
        [ThreadStatic] private static int[] _prev, _seen;
        [ThreadStatic] private static int _stamp;
        [ThreadStatic] private static List<(double f, int id)> _heap;

        /// <summary>
        /// Regions to walk through from start to goal, both included, or null if there is no way on foot.
        /// Water and impassable blocks are never walked through, only started from or ended in.
        /// </summary>
        /// <param name="avoid">Blocks to steer around when a detour costs less than <paramref name="avoidHours"/> each; the goal is never avoided.</param>
        public static List<int> Find(RegionMap map, int start, int goal, ICollection<int> avoid = null, double avoidHours = 0)
        {
            Begin(map, start);
            Region goalRegion = map.Regions[goal];
            while (_heap.Count > 0)
            {
                (double f, int id) = Pop();
                Region r = map.Regions[id];
                if (f - Heuristic(map, r, goalRegion) > _cost[id] + 1e-9) continue; // stale entry
                if (id == goal) break;
                foreach (Link l in r.Links)
                {
                    if (l.CrossEdge <= 0) continue;
                    Region o = map.Regions[l.To];
                    if (l.To != goal && !o.IsLand) continue;
                    double c = _cost[id] + StepHours(r, o);
                    if (avoid != null && l.To != goal && avoid.Contains(l.To)) c += avoidHours;
                    if (_seen[l.To] == _stamp && c >= _cost[l.To]) continue;
                    _seen[l.To] = _stamp; _cost[l.To] = c; _prev[l.To] = id;
                    Push(c + Heuristic(map, o, goalRegion), l.To);
                }
            }
            if (_seen[goal] != _stamp) return null;
            var route = new List<int>();
            for (int id = goal; id != 0; id = _prev[id]) { route.Add(id); if (id == start) break; }
            route.Reverse();
            return route;
        }

        /// <summary>
        /// Route hours from one block to every block, by the same rules and costs as <see cref="Find"/>;
        /// infinity where there is no way on foot. The costs are the same in both directions.
        /// </summary>
        public static float[] HoursFrom(RegionMap map, int start)
        {
            Begin(map, start);
            while (_heap.Count > 0)
            {
                (double f, int id) = Pop();
                if (f > _cost[id] + 1e-9) continue;
                if (id != start && !map.Regions[id].IsLand) continue; // may end here, not pass through
                Region r = map.Regions[id];
                foreach (Link l in r.Links)
                {
                    if (l.CrossEdge <= 0) continue;
                    double c = _cost[id] + StepHours(r, map.Regions[l.To]);
                    if (_seen[l.To] == _stamp && c >= _cost[l.To]) continue;
                    _seen[l.To] = _stamp; _cost[l.To] = c;
                    Push(c, l.To);
                }
            }
            var hours = new float[map.Regions.Length];
            for (int i = 0; i < hours.Length; i++) hours[i] = _seen[i] == _stamp ? (float)_cost[i] : float.PositiveInfinity;
            return hours;
        }

        private static void Begin(RegionMap map, int start)
        {
            int n = map.Regions.Length;
            if (_cost == null || _cost.Length < n)
            {
                _cost = new double[n]; _prev = new int[n]; _seen = new int[n];
                _heap = new List<(double, int)>();
                _stamp = 0;
            }
            if (++_stamp == int.MaxValue) { Array.Clear(_seen, 0, _seen.Length); _stamp = 1; }
            _heap.Clear();
            _seen[start] = _stamp; _cost[start] = 0; _prev[start] = 0;
            Push(0, start);
        }

        private static double Heuristic(RegionMap map, Region a, Region b) =>
            Math.Sqrt((a.Cx - b.Cx) * (a.Cx - b.Cx) + (a.Cy - b.Cy) * (a.Cy - b.Cy)) * map.RouteHoursPerUnit;

        private static void Push(double f, int id)
        {
            _heap.Add((f, id));
            int i = _heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (_heap[p].f <= _heap[i].f) break;
                (_heap[p], _heap[i]) = (_heap[i], _heap[p]);
                i = p;
            }
        }

        private static (double, int) Pop()
        {
            var top = _heap[0];
            int last = _heap.Count - 1;
            _heap[0] = _heap[last];
            _heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < _heap.Count && _heap[l].f < _heap[m].f) m = l;
                if (r < _heap.Count && _heap[r].f < _heap[m].f) m = r;
                if (m == i) break;
                (_heap[m], _heap[i]) = (_heap[i], _heap[m]);
                i = m;
            }
            return top;
        }
    }
}
