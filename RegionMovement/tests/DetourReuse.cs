using System;
using System.Collections.Generic;
using System.Reflection;

namespace RegionMovement
{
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
    }
}
