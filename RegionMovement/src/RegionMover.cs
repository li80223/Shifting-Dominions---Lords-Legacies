using System;
using System.Collections.Generic;

namespace RegionMovement
{
    /// <summary>Length of the way still to walk to a point, as the game's own path finder will walk it.</summary>
    public interface IPathLength
    {
        double RemainingTo(double x, double y);
    }

    /// <summary>Tells the route planner which nearby blocks the party has seen a danger in.</summary>
    public interface IDangerSense
    {
        void Collect(int block, ICollection<int> dangerous);
    }

    /// <summary>
    /// One committed crossing from a region into a neighbour, in two legs: to the shared border, then to the neighbour's anchor
    /// (or straight to the destination when it lies in that neighbour). Once started it can't be stopped or turned back.
    /// </summary>
    public sealed class Transit
    {
        public int From, To;
        public bool OnSecondLeg;
        public double WX, WY;             // the point being walked to now
        public double EndX, EndY;         // where the second leg ends
        public double LegHours;           // base-speed hours left on this leg
        public double SecondLegHours;
        public double TotalHours;         // base-speed hours for the whole crossing, as committed
        public bool EndsAtTarget;
    }

    /// <summary>A party's movement state. Kept in memory only; nothing goes into saves.</summary>
    public sealed class PartyMoveState
    {
        public Transit Transit;
        public int Hops;                  // crossings completed
        public int Seed;                  // fixed per party: picks its own border crossings and stopping spots
        public bool HasSeed;
        internal List<int> Route;
        internal int RouteGoal;
        internal int FailedGoal;
        internal double RetryHours;
        internal double CooldownHours;
        internal double Clock;                    // base-speed hours this party has moved
        internal Dictionary<int, double> Dangers; // block -> when to forget the danger seen there
        internal bool Detour;                     // the current route was planned around dangers
        internal long DangerVersion;              // changes only when a remembered block is added or forgotten
        internal long RouteDangerVersion;         // danger set used when the current detour was planned
    }

    /// <summary>
    /// Turns free movement into region-to-region crossings. Each crossing takes the regions' base hours,
    /// scaled by the party's own speed (which already includes terrain, perks, cargo and so on).
    /// Game-independent so it can be tested offline; one party's state is only touched by one thread at a time.
    /// </summary>
    public static class RegionMover
    {
        public const double ArriveDistance = 0.2;
        /// <summary>
        /// Stop this far short of a leg's end. A move of exactly the distance left can round up; the game then takes the
        /// whole path off the move, has nothing left, and the party stands still until the leg is given up.
        /// </summary>
        public const double StopShort = 0.01;
        /// <summary>Never move more than this many times the party's normal distance in a tick.</summary>
        public const double MaxSpeedUp = 3;
        /// <summary>A leg this many base hours overdue is abandoned and the party moves normally for a while.</summary>
        public const double GiveUpHours = 3;
        public const double CooldownAfterGiveUp = 4;
        public const double RetryAfterNoRoute = 2;
        /// <summary>A party this far from its crossing, and in neither region, was moved by something else (prison, teleport).</summary>
        public const double LostDistance = 40;
        /// <summary>A party takes a detour of up to this many hours to avoid a block with a danger it has seen.</summary>
        public const double DangerHours = 6;
        /// <summary>It remembers the danger this long, so it does not turn back as soon as the danger is out of sight.</summary>
        public const double DangerMemory = 8;

        /// <param name="face">The navmesh face the party stands on.</param>
        /// <param name="vanillaDistance">How far the game would move the party this tick (speed times dt).</param>
        /// <param name="moveDistance">How far to move instead, towards the transit's current point.</param>
        /// <returns>True when a crossing controls the party this tick; false leaves the game's movement alone.</returns>
        /// <param name="seed">A number fixed per party, so each party crosses borders and stops at its own places.</param>
        public static bool Step(RegionMap map, PartyMoveState s, int seed, double px, double py, int face,
                                bool hasTarget, double tx, double ty, bool targetIsPoint,
                                double vanillaDistance, IPathLength path, out double moveDistance, IDangerSense danger = null)
        {
            moveDistance = vanillaDistance;
            double progress = vanillaDistance / RegionMap.UnitsPerHour; // base-speed hours this tick
            s.Clock += progress;
            if (s.CooldownHours > 0)
            {
                s.CooldownHours -= progress;
                s.Transit = null;
                return false;
            }

            Region here = map.RegionOfFace(face);
            Transit t = s.Transit;
            if (t != null)
            {
                double d = Dist(px, py, t.WX, t.WY);
                if (here != null && here.Id != t.From && here.Id != t.To && d > LostDistance) t = s.Transit = null;
                // A leg ends when the party is on the point, or close to it once the leg's time is used up.
                else if (d <= 0.01 || (d <= ArriveDistance && t.LegHours <= 0))
                {
                    if (!t.OnSecondLeg)
                    {
                        t.OnSecondLeg = true;
                        t.WX = t.EndX; t.WY = t.EndY;
                        t.LegHours = t.SecondLegHours;
                    }
                    else
                    {
                        s.Transit = t = null;
                        s.Hops++;
                    }
                }
            }

            if (t == null)
            {
                if (!hasTarget || here == null) return false;
                Region goal = map.RegionAt(tx, ty);
                if (goal == null || goal.Id == here.Id) return false;
                if (s.FailedGoal == goal.Id && s.RetryHours > 0) { s.RetryHours -= progress; return false; }
                int next = NextHop(map, s, here.Id, goal.Id, danger);
                if (next == 0)
                {
                    s.FailedGoal = goal.Id;
                    s.RetryHours = RetryAfterNoRoute;
                    return false;
                }
                t = s.Transit = Commit(map, here, map.Regions[next], seed, px, py, next == goal.Id && targetIsPoint, tx, ty);
                if (t == null) { s.Route = null; return false; }
            }

            double remaining = path.RemainingTo(t.WX, t.WY);
            double move = t.LegHours > progress ? remaining * progress / t.LegHours : remaining;
            move = Math.Min(move, remaining - Math.Min(StopShort, remaining * 0.1));
            t.LegHours -= progress;
            moveDistance = Math.Min(move, vanillaDistance * MaxSpeedUp);
            if (t.LegHours < -GiveUpHours)
            {
                s.Transit = null;
                s.CooldownHours = CooldownAfterGiveUp;
                moveDistance = vanillaDistance;
                return false;
            }
            return true;
        }

        private static int NextHop(RegionMap map, PartyMoveState s, int here, int goal, IDangerSense danger)
        {
            if (LookForDanger(s, here, goal, danger))
            {
                if (s.Detour && s.Route != null && s.RouteGoal == goal && s.RouteDangerVersion == s.DangerVersion)
                {
                    int i = s.Route.IndexOf(here);
                    if (i >= 0 && i + 1 < s.Route.Count) return s.Route[i + 1];
                }
                s.Route = RegionRoute.Find(map, here, goal, s.Dangers.Keys, DangerHours);
                s.RouteGoal = goal;
                s.Detour = true;
                s.RouteDangerVersion = s.DangerVersion;
                return s.Route != null && s.Route.Count > 1 ? s.Route[1] : 0;
            }
            if (s.Detour) { s.Route = null; s.Detour = false; }
            if (s.Route != null && s.RouteGoal == goal)
            {
                int i = s.Route.IndexOf(here);
                if (i >= 0 && i + 1 < s.Route.Count) return s.Route[i + 1];
            }
            s.Route = RegionRoute.Find(map, here, goal);
            s.RouteGoal = goal;
            return s.Route != null && s.Route.Count > 1 ? s.Route[1] : 0;
        }

        /// <summary>Updates what the party remembers; true when there is a danger to steer around.</summary>
        private static bool LookForDanger(PartyMoveState s, int here, int goal, IDangerSense danger)
        {
            if (danger == null) return false;
            var seen = new HashSet<int>();
            danger.Collect(here, seen);
            if (seen.Count == 0 && (s.Dangers == null || s.Dangers.Count == 0)) return false;
            if (s.Dangers == null) s.Dangers = new Dictionary<int, double>();
            foreach (int block in seen)
            {
                if (!s.Dangers.ContainsKey(block)) s.DangerVersion++;
                s.Dangers[block] = s.Clock + DangerMemory;
            }
            foreach (int old in new List<int>(s.Dangers.Keys))
                if (s.Dangers[old] <= s.Clock) { s.Dangers.Remove(old); s.DangerVersion++; }
            foreach (int block in s.Dangers.Keys)
                if (block != goal && block != here) return true;
            return false;
        }

        private static Transit Commit(RegionMap map, Region from, Region to, int seed, double px, double py, bool endAtTarget, double tx, double ty)
        {
            Link link = from.LinkTo(to.Id);
            if (link == null || link.CrossEdge <= 0) return null;
            PickCrossing(link, Mix(seed, from.Id, to.Id), out double cx, out double cy);
            var t = new Transit { From = from.Id, To = to.Id, WX = cx, WY = cy };
            // First leg: half of this region, scaled by how far the party actually is from the border.
            double full = Math.Max(Dist(from.AnchorX, from.AnchorY, cx, cy), 0.5);
            t.LegHours = Half(from) * Clamp(Dist(px, py, cx, cy) / full);
            if (endAtTarget)
            {
                t.EndX = tx; t.EndY = ty; t.EndsAtTarget = true;
                double toAnchor = Math.Max(Dist(cx, cy, to.AnchorX, to.AnchorY), 0.5);
                t.SecondLegHours = Half(to) * Clamp(Dist(cx, cy, tx, ty) / toAnchor);
            }
            else
            {
                SpotFor(map, to, seed, out t.EndX, out t.EndY);
                t.SecondLegHours = Half(to);
            }
            t.TotalHours = t.LegHours + t.SecondLegHours;
            return t;
        }

        /// <summary>The party's own stopping place in a region: one of the region's open faces, the same one every visit.</summary>
        public static void SpotFor(RegionMap map, Region r, int seed, out double x, out double y)
        {
            if (r.SpotFaces.Length == 0) { x = r.AnchorX; y = r.AnchorY; return; }
            uint h = (uint)Mix(seed, r.Id, 0x5f3759df);
            int face = r.SpotFaces[(int)(h % (uint)r.SpotFaces.Length)];
            double u = ((uint)Mix(seed, r.Id, 1) >> 8) / 16777216.0, v = ((uint)Mix(seed, r.Id, 2) >> 8) / 16777216.0;
            map.PointInFace(face, u, v, out x, out y);
        }

        /// <summary>The party's own place on a border: one of the walkable shared edges, skipping slivers when there are proper edges.</summary>
        private static void PickCrossing(Link link, int hash, out double x, out double y)
        {
            var all = link.Crossings;
            x = link.CrossX; y = link.CrossY;
            if (all == null || all.Count == 0) return;
            double minLength = link.CrossEdge * 0.25;
            int usable = 0;
            foreach (var c in all) if (c.Length >= minLength) usable++;
            int pick = (int)((uint)hash % (uint)usable);
            // Somewhere along the edge, not at its ends: up to 60% of the way from the middle either side.
            double along = (((uint)hash >> 8) / 16777216.0 * 2 - 1) * 0.6;
            foreach (var c in all)
            {
                if (c.Length < minLength) continue;
                if (pick-- == 0) { x = c.X + c.Hx * along; y = c.Y + c.Hy * along; return; }
            }
        }

        private static int Mix(int a, int b, int c)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)a) * 16777619;
                h = (h ^ (uint)b) * 16777619;
                h = (h ^ (uint)c) * 16777619;
                h ^= h >> 15; h *= 0x2c1b3c6d; h ^= h >> 12;
                return (int)h;
            }
        }

        private static double Half(Region r) => Math.Max(r.BaseHours, 0.2) / 2;
        private static double Clamp(double f) => Math.Max(0.05, Math.Min(2, f));
        private static double Dist(double x1, double y1, double x2, double y2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
    }
}
