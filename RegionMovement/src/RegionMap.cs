using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RegionMovement
{
    public enum RegionKind { Water, Blocked, Town, Castle, Village, Held, Wilds }

    /// <summary>How two neighbouring regions connect. A pair of regions can connect in several ways.</summary>
    [Flags]
    public enum LinkKind
    {
        None = 0,
        Walk = 1,  // land to land; only a link with a CrossEdge can be walked across
        Sail = 2,  // navigable water to navigable water
        Shore = 4, // open land to navigable water: a fleet can land or embark here (War Sails: 2 hours to land)
        Port = 8   // a port settlement's block to the water block its fleet docks in
    }

    public sealed class Link
    {
        public int To;
        public LinkKind Kind;
        public double Border; // length of the shared border, map units (0 for a port link)
        public double CrossX, CrossY; // where parties cross on foot: middle of the longest walkable shared edge
        public double CrossEdge;      // length of that edge (0 = no walkable edge)
        /// <summary>Every walkable shared edge: its middle, length and half-edge vector; shared by both directions of the link.</summary>
        public List<(double X, double Y, double Length, double Hx, double Hy)> Crossings;
    }

    public sealed class Region
    {
        public int Id;
        public List<int> Faces = new List<int>();
        public double Area, OpenArea, CostArea, Cx, Cy;
        public RegionKind Kind;
        public int WaterType;       // main water terrain, for water regions
        public Seat Seat;           // the biggest settlement standing in it
        public int Territory;       // the territory holding most of its open land (0 = wilds)
        public List<Seat> Villages = new List<Seat>();
        public List<Seat> Ports = new List<Seat>(); // port settlements standing in it
        public List<Seat> Docks = new List<Seat>(); // port settlements whose fleets dock in it
        public List<Link> Links = new List<Link>();

        /// <summary>Hours to cross at the game's base party speed, terrain-weighted, as the painter shows it.</summary>
        public double Hours;

        /// <summary>Hours to cross at the base party speed from size alone. Terrain comes from the game's own speed model.</summary>
        public double BaseHours;

        /// <summary>The region's middle for a party on foot: the village, or else the walkable ground nearest the middle.</summary>
        public double AnchorX, AnchorY;

        /// <summary>Walkable faces a party can stop on; none in a town or castle footprint. Each party picks one, and a point inside it, so they don't stack.</summary>
        public int[] SpotFaces = new int[0];

        /// <summary>How much the ground hides a party: 0 = open, 1 = thick forest.</summary>
        public double Cover;

        /// <summary>Shares of the open land, 0 to 1. Plain includes farmland.</summary>
        public double ForestShare, DesertShare, SteppeShare, PlainShare;

        public bool IsLand => Kind != RegionKind.Water && Kind != RegionKind.Blocked;

        public Link LinkTo(int id)
        {
            foreach (Link l in Links) if (l.To == id) return l;
            return null;
        }
    }

    /// <summary>The painted regions turned into a graph. Built once; read-only afterwards, so it is safe on worker threads.</summary>
    public sealed class RegionMap
    {
        /// <summary>Map units per game hour at the base party speed: speed 4.6 per tick-second, one tick-second = 1.2 game hours.</summary>
        public const double UnitsPerHour = BaseSpeed / HoursPerTickUnit;
        public const double BaseSpeed = 4.6;
        /// <summary>Campaign.Tick advances the clock by 4320 game seconds per unit of dt.</summary>
        public const double HoursPerTickUnit = 1.2;

        // Terrain types (TaleWorlds.Core.TerrainType values as stored in navmesh.bin).
        /// <summary>Land as the painter counts it. Includes rural area (14), the ground under towns and castles, which no party can walk on.</summary>
        public static readonly HashSet<int> OpenLand = new HashSet<int> { 1, 2, 4, 5, 14 };     // plain, desert, forest, steppe, rural
        /// <summary>What the game lets land parties stand on (its navigation model rejects rural area; checked in game 2026-12-21).</summary>
        public static readonly HashSet<int> Walkable = new HashSet<int> { 1, 2, 4, 5 };
        public static readonly HashSet<int> Water = new HashSet<int> { 11, 18, 19, 22, 25 };    // river, coast, open sea, stream, under bridge
        public static readonly HashSet<int> Navigable = new HashSet<int> { 11, 18, 19, 25 };    // what War Sails ships can sail
        /// <summary>Crossing-cost multiplier per terrain, the painter's defaults.</summary>
        public static double TerrainCost(int t) => t == 4 ? 1.6 : t == 2 ? 1.5 : t == 5 ? 0.7 : 1.0;

        public int[] FaceRegion;
        public int[] FaceTerritory;
        public int[] FaceTerrain;
        public Region[] Regions; // indexed by region id; [0] is null
        public Seat[] Seats;     // indexed by seat id - 1

        /// <summary>Lower bound on route hours per map unit of straight distance, for the route search.</summary>
        public double RouteHoursPerUnit;

        private FaceGeometry _geo;

        public Region RegionOfFace(int face) =>
            face >= 0 && face < FaceRegion.Length ? Regions[FaceRegion[face]] : null;

        /// <summary>
        /// The navmesh face containing a point (or the nearest within 8 units), -1 if none. Where land and water overlap
        /// (bridges) it is the land face. Safe on worker threads.
        /// </summary>
        public int FaceAt(double x, double y)
        {
            int land = _geo.FaceContaining(x, y, Walkable, FaceTerrain);
            return land >= 0 ? land : _geo.FindFace(x, y, null, FaceTerrain);
        }

        /// <summary>The walkable face containing a point, or the nearest within 8 units; -1 if none.</summary>
        public int WalkableFaceNear(double x, double y) => _geo.FindFace(x, y, Walkable, FaceTerrain);

        public Region RegionAt(double x, double y) => RegionOfFace(FaceAt(x, y));

        /// <summary>
        /// A point inside a face picked by two numbers in [0, 1): spread over the face's area, kept off its edges
        /// (pulled 25% towards the middle) so a party standing there is clearly on that face.
        /// </summary>
        public void PointInFace(int face, double u, double v, out double x, out double y) => _geo.PointInFace(face, u, v, out x, out y);

        public Seat SeatById(int id) => id >= 1 && id <= Seats.Length ? Seats[id - 1] : null;

        public static RegionMap Build(NavMeshFile mesh, RegionFile data)
        {
            int n = mesh.Faces.Length;
            if (data.Faces != n)
                throw new InvalidDataException("regions.json is for " + data.Faces + " faces but navmesh.bin has " + n);

            var map = new RegionMap
            {
                FaceRegion = data.Region,
                FaceTerritory = data.Territory,
                FaceTerrain = mesh.Faces.Select(f => f.Terrain).ToArray(),
                Seats = data.Seats
            };
            int maxId = data.Region.Max();
            map.Regions = new Region[maxId + 1];
            var geo = new FaceGeometry(mesh);
            map._geo = geo;

            // Per-face sums.
            var terrArea = new Dictionary<int, double>[maxId + 1];
            var waterArea = new Dictionary<int, double>[maxId + 1];
            for (int f = 0; f < n; f++)
            {
                int id = data.Region[f];
                if (id <= 0) continue;
                Region r = map.Regions[id] ?? (map.Regions[id] = new Region { Id = id });
                double a = geo.Area[f];
                int t = map.FaceTerrain[f];
                r.Faces.Add(f);
                r.Area += a;
                r.Cx += geo.Cx[f] * a;
                r.Cy += geo.Cy[f] * a;
                if (OpenLand.Contains(t))
                {
                    r.OpenArea += a;
                    r.CostArea += a * TerrainCost(t);
                    if (t == 4) r.ForestShare += a;
                    else if (t == 2) r.DesertShare += a;
                    else if (t == 5) r.SteppeShare += a;
                    else r.PlainShare += a;
                    r.Cover += a * (t == 4 ? 0.9 : t == 14 ? 0.3 : 0.1);
                    int ter = data.Territory[f];
                    if (ter > 0) Add(ref terrArea[id], ter, a);
                }
                else if (Water.Contains(t)) Add(ref waterArea[id], t, a);
            }

            // Settlements: where they stand and where their fleets dock.
            foreach (Seat s in map.Seats)
            {
                s.LandFace = geo.FindFace(s.X, s.Y, OpenLand, map.FaceTerrain);
                if (s.HasPort) s.WaterFace = geo.FindFace(s.PortX, s.PortY, Navigable, map.FaceTerrain);
            }

            for (int id = 1; id <= maxId; id++)
            {
                Region r = map.Regions[id];
                if (r == null) continue;
                if (r.Area > 0) { r.Cx /= r.Area; r.Cy /= r.Area; }
                r.Territory = ArgMax(terrArea[id]);
                r.WaterType = ArgMax(waterArea[id]);
                r.Hours = r.OpenArea > 0 ? Math.Sqrt(r.Area) / UnitsPerHour * r.CostArea / r.OpenArea : 0;
                r.BaseHours = Math.Sqrt(r.Area) / UnitsPerHour;
                if (r.OpenArea > 0)
                {
                    r.Cover /= r.OpenArea;
                    r.ForestShare /= r.OpenArea; r.DesertShare /= r.OpenArea; r.SteppeShare /= r.OpenArea; r.PlainShare /= r.OpenArea;
                }

                // Anchor: the walkable face nearest the region's middle (village blocks use the village, below).
                double best = double.MaxValue;
                r.AnchorX = r.Cx; r.AnchorY = r.Cy;
                var spots = new List<int>();
                foreach (int f in r.Faces)
                {
                    if (!Walkable.Contains(map.FaceTerrain[f])) continue;
                    if (geo.Area[f] >= 0.05) spots.Add(f);
                    double d = (geo.Cx[f] - r.Cx) * (geo.Cx[f] - r.Cx) + (geo.Cy[f] - r.Cy) * (geo.Cy[f] - r.Cy);
                    if (d < best) { best = d; r.AnchorX = geo.Cx[f]; r.AnchorY = geo.Cy[f]; }
                }
                r.SpotFaces = spots.ToArray();
            }

            foreach (Seat s in map.Seats)
            {
                Region home = map.RegionOfFace(s.LandFace);
                if (home != null)
                {
                    if (s.Kind == 'v') home.Villages.Add(s);
                    if (home.Seat == null || Rank(s.Kind) > Rank(home.Seat.Kind)) home.Seat = s;
                    if (s.HasPort) home.Ports.Add(s);
                }
                Region dock = map.RegionOfFace(s.WaterFace);
                if (dock != null && home != null)
                {
                    dock.Docks.Add(s);
                    AddLink(home, dock.Id, LinkKind.Port, 0);
                    AddLink(dock, home.Id, LinkKind.Port, 0);
                }
            }

            for (int id = 1; id <= maxId; id++)
            {
                Region r = map.Regions[id];
                if (r == null) continue;
                if (r.Seat != null && geo.FaceContaining(r.Seat.X, r.Seat.Y, Walkable, map.FaceTerrain) >= 0) { r.AnchorX = r.Seat.X; r.AnchorY = r.Seat.Y; }
                double water = waterArea[id]?.Values.Sum() ?? 0;
                r.Kind = water > r.Area * .5 ? RegionKind.Water
                       : r.OpenArea < r.Area * .5 ? RegionKind.Blocked
                       : r.Seat != null ? (r.Seat.Kind == 't' ? RegionKind.Town : r.Seat.Kind == 'c' ? RegionKind.Castle : RegionKind.Village)
                       : r.Territory > 0 ? RegionKind.Held
                       : RegionKind.Wilds;
            }

            // Borders between regions, from faces that share an edge (both corner points).
            foreach (var (f, g, length, mx, my, hx, hy) in geo.SharedEdges())
            {
                int a = data.Region[f], b = data.Region[g];
                if (a == b || a <= 0 || b <= 0) continue;
                LinkKind kind = LinkBetween(map.FaceTerrain[f], map.FaceTerrain[g]);
                if (kind == LinkKind.None) continue;
                Link ab = AddLink(map.Regions[a], b, kind, length);
                Link ba = AddLink(map.Regions[b], a, kind, length);
                // Blocks can touch along ground nobody can walk on (town and castle footprints): neighbours, but no way across.
                bool canCross = Walkable.Contains(map.FaceTerrain[f]) && Walkable.Contains(map.FaceTerrain[g]);
                if (canCross)
                {
                    if (ab.Crossings == null) ab.Crossings = ba.Crossings = new List<(double, double, double, double, double)>();
                    ab.Crossings.Add((mx, my, length, hx, hy));
                }
                if (canCross && length > ab.CrossEdge)
                {
                    ab.CrossEdge = ba.CrossEdge = length;
                    ab.CrossX = ba.CrossX = mx;
                    ab.CrossY = ba.CrossY = my;
                }
            }

            // The route search's lower bound: the cheapest hours per unit of distance over any walkable step.
            double scale = double.MaxValue;
            for (int id = 1; id <= maxId; id++)
            {
                Region r = map.Regions[id];
                if (r == null) continue;
                foreach (Link l in r.Links)
                {
                    if (l.CrossEdge <= 0) continue;
                    Region o = map.Regions[l.To];
                    double d = Math.Sqrt((r.Cx - o.Cx) * (r.Cx - o.Cx) + (r.Cy - o.Cy) * (r.Cy - o.Cy));
                    if (d > 1e-6) scale = Math.Min(scale, RegionRoute.StepHours(r, o) / d);
                }
            }
            map.RouteHoursPerUnit = scale == double.MaxValue ? 0 : scale;
            return map;
        }

        private static LinkKind LinkBetween(int t1, int t2)
        {
            bool l1 = OpenLand.Contains(t1), l2 = OpenLand.Contains(t2), w1 = Navigable.Contains(t1), w2 = Navigable.Contains(t2);
            if (l1 && l2) return LinkKind.Walk;
            if (w1 && w2) return LinkKind.Sail;
            if ((l1 && w2) || (w1 && l2)) return LinkKind.Shore;
            return LinkKind.None;
        }

        private static Link AddLink(Region r, int to, LinkKind kind, double border)
        {
            foreach (Link l in r.Links)
                if (l.To == to) { l.Kind |= kind; l.Border += border; return l; }
            var link = new Link { To = to, Kind = kind, Border = border };
            r.Links.Add(link);
            return link;
        }

        private static int Rank(char k) => k == 't' ? 3 : k == 'c' ? 2 : 1;

        private static void Add(ref Dictionary<int, double> d, int key, double a)
        {
            if (d == null) d = new Dictionary<int, double>();
            d.TryGetValue(key, out double v);
            d[key] = v + a;
        }

        private static int ArgMax(Dictionary<int, double> d)
        {
            if (d == null) return 0;
            int best = 0;
            double bestArea = 0;
            foreach (var kv in d)
                if (kv.Value > bestArea) { bestArea = kv.Value; best = kv.Key; }
            return best;
        }

        /// <summary>Face areas, centroids, a lookup grid and shared edges, from the navmesh geometry.</summary>
        private sealed class FaceGeometry
        {
            private const double Cell = 8;
            private readonly NavMeshFile _mesh;
            public readonly double[] Area, Cx, Cy;
            private readonly double _minX, _minY;
            private readonly int _gw, _gh;
            private readonly List<int>[] _grid;

            public FaceGeometry(NavMeshFile mesh)
            {
                _mesh = mesh;
                int n = mesh.Faces.Length;
                Area = new double[n]; Cx = new double[n]; Cy = new double[n];
                _minX = mesh.X.Min(); _minY = mesh.Y.Min();
                _gw = (int)((mesh.X.Max() - _minX) / Cell) + 1;
                _gh = (int)((mesh.Y.Max() - _minY) / Cell) + 1;
                _grid = new List<int>[_gw * _gh];
                for (int f = 0; f < n; f++)
                {
                    mesh.GetCentroid(f, out Cx[f], out Cy[f]);
                    int[] v = mesh.Faces[f].Vertices;
                    double a2 = 0, x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                    for (int k = 0; k < v.Length; k++)
                    {
                        int i = v[k], j = v[(k + 1) % v.Length];
                        a2 += (double)mesh.X[i] * mesh.Y[j] - (double)mesh.X[j] * mesh.Y[i];
                        x0 = Math.Min(x0, mesh.X[i]); y0 = Math.Min(y0, mesh.Y[i]);
                        x1 = Math.Max(x1, mesh.X[i]); y1 = Math.Max(y1, mesh.Y[i]);
                    }
                    Area[f] = Math.Abs(a2) / 2;
                    for (int gy = CellY(y0); gy <= CellY(y1); gy++)
                        for (int gx = CellX(x0); gx <= CellX(x1); gx++)
                            (_grid[gy * _gw + gx] ?? (_grid[gy * _gw + gx] = new List<int>())).Add(f);
                }
            }

            private int CellX(double x) => Math.Max(0, Math.Min(_gw - 1, (int)((x - _minX) / Cell)));
            private int CellY(double y) => Math.Max(0, Math.Min(_gh - 1, (int)((y - _minY) / Cell)));

            /// <summary>The face of an allowed terrain (null = any) that contains the point; -1 if none.</summary>
            public int FaceContaining(double x, double y, HashSet<int> allowed, int[] terrain)
            {
                List<int> here = _grid[CellY(y) * _gw + CellX(x)];
                if (here != null)
                    foreach (int f in here)
                        if ((allowed == null || allowed.Contains(terrain[f])) && Contains(f, x, y)) return f;
                return -1;
            }

            /// <summary>The face of an allowed terrain that contains the point, or the nearest one within 8 units (by centroid); -1 if none.</summary>
            public int FindFace(double x, double y, HashSet<int> allowed, int[] terrain)
            {
                int containing = FaceContaining(x, y, allowed, terrain);
                if (containing >= 0) return containing;
                int best = -1;
                double bestD = double.MaxValue;
                for (int gy = CellY(y - Cell); gy <= CellY(y + Cell); gy++)
                    for (int gx = CellX(x - Cell); gx <= CellX(x + Cell); gx++)
                    {
                        List<int> cell = _grid[gy * _gw + gx];
                        if (cell == null) continue;
                        foreach (int f in cell)
                        {
                            if (allowed != null && !allowed.Contains(terrain[f])) continue;
                            double d = (Cx[f] - x) * (Cx[f] - x) + (Cy[f] - y) * (Cy[f] - y);
                            if (d < bestD && d <= Cell * Cell) { bestD = d; best = f; }
                        }
                    }
                return best;
            }

            public void PointInFace(int f, double u, double v, out double x, out double y)
            {
                int[] vs = _mesh.Faces[f].Vertices;
                double ox = _mesh.X[vs[0]], oy = _mesh.Y[vs[0]];
                // Pick a triangle of the fan from the first corner, weighted by area, then a point in it.
                double total = 0;
                for (int k = 1; k + 1 < vs.Length; k++) total += TriArea(ox, oy, vs[k], vs[k + 1]);
                double want = u * total;
                int tri = 1;
                for (int k = 1; k + 1 < vs.Length; k++)
                {
                    tri = k;
                    double a = TriArea(ox, oy, vs[k], vs[k + 1]);
                    if (want < a) { want /= Math.Max(a, 1e-12); break; }
                    want -= a;
                    if (k + 2 >= vs.Length) want = Math.Min(1, want / Math.Max(a, 1e-12));
                }
                double s = Math.Sqrt(Math.Max(0, Math.Min(1, want))), t = v;
                double bx = _mesh.X[vs[tri]], by = _mesh.Y[vs[tri]], cx = _mesh.X[vs[tri + 1]], cy = _mesh.Y[vs[tri + 1]];
                double px = ox * (1 - s) + s * ((1 - t) * bx + t * cx);
                double py = oy * (1 - s) + s * ((1 - t) * by + t * cy);
                x = px + (Cx[f] - px) * 0.25;
                y = py + (Cy[f] - py) * 0.25;
            }

            private double TriArea(double ox, double oy, int b, int c) =>
                Math.Abs((_mesh.X[b] - ox) * (_mesh.Y[c] - oy) - (_mesh.X[c] - ox) * (_mesh.Y[b] - oy)) / 2;

            private bool Contains(int f, double x, double y)
            {
                int[] v = _mesh.Faces[f].Vertices;
                int sign = 0;
                for (int k = 0; k < v.Length; k++)
                {
                    int i = v[k], j = v[(k + 1) % v.Length];
                    double c = (_mesh.X[j] - _mesh.X[i]) * (y - _mesh.Y[i]) - (_mesh.Y[j] - _mesh.Y[i]) * (x - _mesh.X[i]);
                    if (c == 0) continue;
                    int s = c > 0 ? 1 : -1;
                    if (sign == 0) sign = s; else if (s != sign) return false;
                }
                return true;
            }

            /// <summary>Pairs of faces sharing both corner points of an edge, with the edge's length and midpoint.</summary>
            public IEnumerable<(int, int, double, double, double, double, double)> SharedEdges()
            {
                int nv = _mesh.X.Length;
                var first = new Dictionary<long, int>();
                for (int f = 0; f < _mesh.Faces.Length; f++)
                {
                    int[] v = _mesh.Faces[f].Vertices;
                    for (int k = 0; k < v.Length; k++)
                    {
                        int i = v[k], j = v[(k + 1) % v.Length];
                        long key = (long)Math.Min(i, j) * nv + Math.Max(i, j);
                        if (first.TryGetValue(key, out int g))
                        {
                            if (g != f)
                            {
                                double dx = _mesh.X[i] - _mesh.X[j], dy = _mesh.Y[i] - _mesh.Y[j];
                                yield return (g, f, Math.Sqrt(dx * dx + dy * dy), (_mesh.X[i] + _mesh.X[j]) / 2.0, (_mesh.Y[i] + _mesh.Y[j]) / 2.0, dx / 2.0, dy / 2.0);
                            }
                        }
                        else first[key] = f;
                    }
                }
            }
        }
    }
}
