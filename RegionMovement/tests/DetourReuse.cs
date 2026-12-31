using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace RegionMovement
{
#if DETOUR_STANDALONE
    // The test constructs a graph directly; the JSON reader is not used.
    public sealed class Seat
    {
        public int Id;
        public char Kind;
        public double X, Y, PortX, PortY;
        public bool HasPort;
        public int LandFace = -1, WaterFace = -1;
    }

    public sealed class RegionFile
    {
        public int Faces;
        public int[] Region, Territory;
        public Seat[] Seats;
    }
#endif

    public static class DetourReuseCheck
    {
        sealed class Sense : IDangerSense
        {
            public readonly HashSet<int> Seen = new HashSet<int>();
            public void Collect(int block, ICollection<int> dangerous)
            {
                foreach (int id in Seen) dangerous.Add(id);
            }
        }

        static readonly MethodInfo NextHop = typeof(RegionMover).GetMethod("NextHop", BindingFlags.NonPublic | BindingFlags.Static);

        static int Next(RegionMap map, PartyMoveState state, int here, int goal, IDangerSense danger) =>
            (int)NextHop.Invoke(null, new object[] { map, state, here, goal, danger });

        static void Check(bool okay, string what)
        {
            if (!okay) throw new Exception(what);
        }

        static void Connect(RegionMap map, int a, int b)
        {
            map.Regions[a].Links.Add(new Link { To = b, Kind = LinkKind.Walk, CrossEdge = 1 });
            map.Regions[b].Links.Add(new Link { To = a, Kind = LinkKind.Walk, CrossEdge = 1 });
        }

        static RegionMap MakeMap()
        {
            var map = new RegionMap { Regions = new Region[7], RouteHoursPerUnit = 0 };
            for (int i = 1; i < map.Regions.Length; i++)
                map.Regions[i] = new Region { Id = i, Kind = RegionKind.Wilds, Hours = 2 };
            Connect(map, 1, 2); Connect(map, 1, 3);
            Connect(map, 2, 4); Connect(map, 3, 4);
            Connect(map, 4, 5); Connect(map, 4, 6);
            return map;
        }

        static double Cost(RegionMap map, List<int> route, ICollection<int> avoid, int goal)
        {
            double cost = 0;
            for (int i = 1; i < route.Count; i++)
            {
                cost += RegionRoute.StepHours(map.Regions[route[i - 1]], map.Regions[route[i]]);
                if (route[i] != goal && avoid.Contains(route[i])) cost += RegionMover.DangerHours;
            }
            return cost;
        }

        public static void Run()
        {
            var map = MakeMap();
            var state = new PartyMoveState();
            var sense = new Sense(); sense.Seen.Add(2);
            int first = Next(map, state, 1, 5, sense);
            Check(first == 3 && state.Detour, "initial route avoids seen danger");
            var route = state.Route;
            long version = state.DangerVersion;

            // A new sighting of the same block extends its memory but keeps the route valid.
            state.Clock = 2;
            Check(Next(map, state, 3, 5, sense) == 4, "next hop on detour");
            Check(ReferenceEquals(route, state.Route) && state.DangerVersion == version, "timestamp refresh reuses route");
            var fresh = RegionRoute.Find(map, 3, 5, state.Dangers.Keys, RegionMover.DangerHours);
            Check(Math.Abs(Cost(map, route.GetRange(1, route.Count - 1), state.Dangers.Keys, 5) -
                           Cost(map, fresh, state.Dangers.Keys, 5)) < 1e-9, "reused suffix keeps optimal cost");

            // Replan if the party is teleported off the cached path or receives a new goal.
            Next(map, state, 6, 5, sense);
            Check(!ReferenceEquals(route, state.Route) && state.Route[0] == 6, "leaving route replans");
            route = state.Route;
            Next(map, state, 3, 4, sense);
            Check(!ReferenceEquals(route, state.Route) && state.RouteGoal == 4, "goal change replans");

            route = state.Route;
            sense.Seen.Add(3);
            state.Clock = 3;
            Next(map, state, 1, 5, sense);
            Check(state.DangerVersion == version + 1 && !ReferenceEquals(route, state.Route), "new danger replans");
            route = state.Route;
            state.Clock = 4;
            Next(map, state, 1, 5, sense);
            Check(ReferenceEquals(route, state.Route), "unchanged danger set reuses route");

            sense.Seen.Clear(); state.Clock = 20;
            Next(map, state, 1, 5, sense);
            Check(!state.Detour && state.Dangers.Count == 0 && state.DangerVersion == version + 3, "expiry returns to plain route");

            sense.Seen.Add(2); state.Clock = 21;
            Next(map, state, 1, 5, sense);
            Check(state.Detour, "danger mode resumes");
            Next(map, state, 2, 5, sense); // only danger is the current block; no detour is needed
            Check(!state.Detour, "switch to plain route");
            Next(map, state, 1, 5, sense);
            Check(state.Detour, "switch back to detour with unchanged membership");

            // Both ways through 2 and 3 cost the same when only 6 is dangerous.
            var tied = new PartyMoveState();
            var tiedSense = new Sense(); tiedSense.Seen.Add(6);
            int tiedHop = Next(map, tied, 1, 5, tiedSense);
            var tiedRoute = tied.Route;
            tied.Clock = 2;
            Next(map, tied, tiedHop, 5, tiedSense);
            Check(ReferenceEquals(tiedRoute, tied.Route), "equal-cost detour remains reusable");
            var tiedTail = tiedRoute.GetRange(1, tiedRoute.Count - 1);
            var tiedFresh = RegionRoute.Find(map, tiedHop, 5, tied.Dangers.Keys, RegionMover.DangerHours);
            Check(Math.Abs(Cost(map, tiedTail, tied.Dangers.Keys, 5) - Cost(map, tiedFresh, tied.Dangers.Keys, 5)) < 1e-9,
                  "equal-cost cached tail is still optimal");
            Console.WriteLine("detour reuse checks passed");
        }

        sealed class OnceSense : IDangerSense
        {
            public int Danger;
            public bool Once;
            public void Collect(int block, ICollection<int> dangerous)
            {
                if (Danger == 0) return;
                dangerous.Add(Danger);
                if (Once) Danger = 0;
            }
        }

        static RegionMap Grid()
        {
            const int width = 79;
            var map = new RegionMap { Regions = new Region[width * width + 1], RouteHoursPerUnit = 0.8 };
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                int id = y * width + x + 1;
                map.Regions[id] = new Region { Id = id, Kind = RegionKind.Wilds, Hours = 1 + ((x * 17 + y * 31) % 7) * 0.1, Cx = x, Cy = y };
            }
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                int id = y * width + x + 1;
                if (x + 1 < width) Connect(map, id, id + 1);
                if (y + 1 < width) Connect(map, id, id + width);
            }
            return map;
        }

        static int Trip(RegionMap map, bool once, bool alwaysReplan)
        {
            const int width = 79;
            int here = 19 * width + 19 + 1, goal = 59 * width + 59 + 1;
            var state = new PartyMoveState();
            var sense = new OnceSense { Danger = here + 1, Once = once };
            int hops = 0;
            while (here != goal && hops < 200)
            {
                state.Clock += 0.2; // enough time for one sighting to expire partway through the trip
                if (alwaysReplan && state.Detour) state.Route = null; // previous behavior's detour search on every hop
                int next = Next(map, state, here, goal, sense);
                Check(next != 0 && next != here, "benchmark route progresses");
                here = next;
                hops++;
            }
            Check(here == goal, "benchmark route reaches destination");
            return hops;
        }

        static double MedianTrip(RegionMap map, bool once, bool alwaysReplan)
        {
            var samples = new double[5];
            for (int i = 0; i < samples.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                Trip(map, once, alwaysReplan);
                watch.Stop();
                samples[i] = watch.Elapsed.TotalMilliseconds;
            }
            Array.Sort(samples);
            return samples[2];
        }

        public static void Benchmark()
        {
            var map = Grid();
            int fixedHops = Trip(map, false, false), expiringHops = Trip(map, true, false); // JIT warmup
            double fixedOld = MedianTrip(map, false, true), fixedNew = MedianTrip(map, false, false);
            double expiringOld = MedianTrip(map, true, true), expiringNew = MedianTrip(map, true, false);
            Console.WriteLine("synthetic 6241 block grid, 5 run medians (ms)");
            Console.WriteLine("stable danger (" + fixedHops + " hops): always replan " + fixedOld.ToString("F2") + ", reuse " + fixedNew.ToString("F2"));
            Console.WriteLine("one sighting then expiry (" + expiringHops + " hops): always replan " + expiringOld.ToString("F2") + ", reuse " + expiringNew.ToString("F2"));
        }
    }
}
