// Offline check of the region loader: builds the region map from navmesh.bin and regions.json, prints the summary,
// and compares it with the numbers the region painter showed for the same data (2026-12-21).
// Usage: RegionMovement.Tests <navmesh.bin> <regions.json>
using System;
using System.Diagnostics;
using System.Linq;
using RegionMovement;

var watch = Stopwatch.StartNew();
NavMeshFile mesh = NavMeshFile.Load(args[0]);
RegionFile data = RegionFile.Load(args[1]);
long loadMs = watch.ElapsedMilliseconds;
RegionMap map = RegionMap.Build(mesh, data);
Console.WriteLine($"Loaded in {loadMs} ms, built in {watch.ElapsedMilliseconds - loadMs} ms");
Console.WriteLine(RegionReport.Summary(map));

int failures = 0;
void Expect(string what, double actual, double expected, double tolerance = 0)
{
    bool ok = Math.Abs(actual - expected) <= tolerance;
    if (!ok) failures++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}: {actual} (painter: {expected})");
}

var regions = map.Regions.Where(r => r != null).ToList();
Expect("regions", regions.Count, 6235);
Expect("town blocks", regions.Count(r => r.Kind == RegionKind.Town), 57);
Expect("castle blocks", regions.Count(r => r.Kind == RegionKind.Castle), 76);
Expect("village blocks", regions.Count(r => r.Kind == RegionKind.Village), 307);
Expect("held blocks", regions.Count(r => r.Kind == RegionKind.Held), 1008);
Expect("wilds blocks", regions.Count(r => r.Kind == RegionKind.Wilds), 3262);
Expect("impassable blocks", regions.Count(r => r.Kind == RegionKind.Blocked), 709);
Expect("water blocks", regions.Count(r => r.Kind == RegionKind.Water), 816);
double[] hours = regions.Where(r => r.IsLand).Select(r => r.Hours).OrderBy(h => h).ToArray();
Expect("median crossing hours", Math.Round(hours[(hours.Length - 1) / 2], 2), 2.19, 0.01);
Expect("ports with a dock block", map.Seats.Count(s => s.HasPort && map.RegionOfFace(s.WaterFace) != null), 117);
Expect("settlements on open land", map.Seats.Count(s => s.LandFace >= 0), 440);

Region pendraic = regions.FirstOrDefault(r => r.Seat?.Name == "Pendraic Castle");
Console.WriteLine("Example: " + RegionReport.Describe(map, pendraic));
Region rhotae = regions.FirstOrDefault(r => r.Seat?.Name == "Rhotae");
Console.WriteLine("Example: " + RegionReport.Describe(map, rhotae));

// ---- Movement: routes and committed crossings ----
Console.WriteLine();
int linksWithCrossing = regions.Sum(r => r.Links.Count(l => l.CrossEdge > 0));
// Nearly every town and castle block is the settlement's footprint: rural area, which the game lets no land party walk on.
// The gates stand in a neighbouring block, so nothing may cross into a footprint, stop in it or route through it.
var walkable = regions.Where(r => r.IsLand && r.SpotFaces.Length > 0).ToList();
Expect("land blocks nobody can walk on", regions.Count(r => r.IsLand && r.SpotFaces.Length == 0), 133);
Expect("of those, town and castle blocks", regions.Count(r => r.SpotFaces.Length == 0 && (r.Kind == RegionKind.Town || r.Kind == RegionKind.Castle)), 125);
Expect("of those, blocks with anything but rural area", regions.Count(r => r.IsLand && r.SpotFaces.Length == 0 && r.Faces.Any(f => map.FaceTerrain[f] != 14)), 0);
Expect("crossings into or out of them", regions.Where(r => r.SpotFaces.Length == 0).Sum(r => r.Links.Count(l => l.CrossEdge > 0)), 0);
Expect("stopping faces the game won't let parties stand on", regions.Sum(r => r.SpotFaces.Count(f => !RegionMap.Walkable.Contains(map.FaceTerrain[f]))), 0);
Expect("directed crossings", linksWithCrossing, 16068 - 584);
Expect("anchors inside their own region", walkable.Count(r => map.RegionAt(r.AnchorX, r.AnchorY)?.Id == r.Id), walkable.Count, walkable.Count * 0.02);
Region startR = map.RegionOfFace(map.WalkableFaceNear(pendraic.Seat.X, pendraic.Seat.Y)), endR = map.RegionOfFace(map.WalkableFaceNear(rhotae.Seat.X, rhotae.Seat.Y));
double endX = endR.AnchorX, endY = endR.AnchorY;

var rnd = new Random(7);
var land = walkable;
int routed = 0, tried = 0, badSteps = 0;
var routeWatch = Stopwatch.StartNew();
for (int i = 0; i < 300; i++)
{
    Region a = land[rnd.Next(land.Count)], b = land[rnd.Next(land.Count)];
    tried++;
    var route = RegionRoute.Find(map, a.Id, b.Id);
    if (route == null) continue;
    routed++;
    for (int k = 0; k + 1 < route.Count; k++)
        if ((map.Regions[route[k]].LinkTo(route[k + 1])?.CrossEdge ?? 0) <= 0 || (k > 0 && !map.Regions[route[k]].IsLand)) badSteps++;
}
Console.WriteLine($"Routes: {routed} of {tried} random land pairs reachable on foot, {routeWatch.Elapsed.TotalMilliseconds / tried:0.00} ms each");
Expect("routes with a bad step", badSteps, 0);
Expect("share of random pairs reachable", Math.Round((double)routed / tried, 2), 0.95, 0.06);

// Walk a party from Pendraic Castle to Rhotae, moving it straight at whatever distance the mover asks for.
double px = startR.AnchorX, py = startR.AnchorY;
var state = new PartyMoveState();
var straight = new StraightPath();
double speed = RegionMap.BaseSpeed, dt = 0.005, walkHours = 0, committedHours = 0;
int changes = 0, wrongTurns = 0;
Transit last = null;
var visited = new System.Collections.Generic.List<int> { startR.Id };
while (walkHours < 400)
{
    straight.X = px; straight.Y = py;
    double vanilla = speed * dt;
    // Halfway, the party is told to go back home: the crossing under way must carry on regardless.
    bool turnBack = changes == 0 && state.Hops == 5 && state.Transit != null;
    double tx = turnBack ? startR.AnchorX : endX, ty = turnBack ? startR.AnchorY : endY;
    int toBefore = state.Transit?.To ?? 0;
    bool controlled = RegionMover.Step(map, state, 1, px, py, map.FaceAt(px, py), true, tx, ty, true, vanilla, straight, out double move);
    if (turnBack) { changes++; if (state.Transit == null || state.Transit.To != toBefore) wrongTurns++; }
    if (state.Transit != null && state.Transit != last) { committedHours += state.Transit.TotalHours; visited.Add(state.Transit.To); }
    last = state.Transit;
    double wx = controlled ? state.Transit.WX : endX, wy = controlled ? state.Transit.WY : endY;
    double d = Math.Sqrt((wx - px) * (wx - px) + (wy - py) * (wy - py));
    double step = Math.Min(move, d);
    if (d > 1e-9) { px += (wx - px) / d * step; py += (wy - py) / d * step; }
    walkHours += dt * RegionMap.HoursPerTickUnit;
    if (!controlled && Math.Abs(px - endX) < 0.01 && Math.Abs(py - endY) < 0.01) break;
}
double straightHours = Math.Sqrt((startR.AnchorX - endX) * (startR.AnchorX - endX) + (startR.AnchorY - endY) * (startR.AnchorY - endY)) / RegionMap.UnitsPerHour;
Console.WriteLine($"Walk Pendraic Castle -> Rhotae: {state.Hops} crossings, {walkHours:0.0} h (crossings committed {committedHours:0.0} h; a straight line at the same speed would take {straightHours:0.0} h)");
Expect("arrived", map.RegionAt(px, py)?.Id ?? 0, endR.Id);
Expect("walk time matches the committed crossings (h)", Math.Round(walkHours, 1), Math.Round(committedHours, 1), Math.Max(0.5, committedHours * 0.03));
Expect("crossings that turned back when ordered home", wrongTurns, 0);

// The last step of a leg must not freeze a party. The game takes path points off the move while they are nearer than the
// move reaches, in single precision; a move of exactly the distance left can then come to nothing (v0.4.1: up to 3 h lost).
foreach (float tick in new[] { 1f / 60, 1f / 30, 0.1f, 0.2f })
{
    int legs = 0, late = 0;
    const float partySpeed = 7f;
    foreach (Region r in walkable)
    {
        Link link = r.Links.FirstOrDefault(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand);
        if (link == null) continue;
        Region to = map.Regions[link.To];
        var s = new PartyMoveState();
        RegionMover.SpotFor(map, r, r.Id, out double sx, out double sy);
        float x = (float)sx, y = (float)sy;
        var p = new SinglePath();
        double h = 0, planned = 0;
        while (s.Hops == 0 && h < 60)
        {
            p.X = x; p.Y = y;
            if (!RegionMover.Step(map, s, r.Id, x, y, r.Faces[0], true, to.AnchorX, to.AnchorY, false, partySpeed * tick, p, out double want)) break;
            if (planned == 0) planned = s.Transit.TotalHours;
            float move = (float)want, dx = (float)s.Transit.WX - x, dy = (float)s.Transit.WY - y, left2 = dx * dx + dy * dy, left = (float)Math.Sqrt(left2);
            if (left2 < move * move) move -= left;
            move = Math.Min(move, left);
            if (move > 0) { x += dx / left * move; y += dy / left * move; }
            h += tick * RegionMap.HoursPerTickUnit * partySpeed / RegionMap.BaseSpeed;
        }
        if (planned == 0) continue;
        legs++;
        if (h > planned + 1.5) late++;
    }
    Expect($"crossings that freeze at {tick:0.000} s of map time a frame (of {legs})", late, 0);
}

// Speed scales time: the same walk at double speed takes half as long.
double Walk(double partySpeed)
{
    var s = new PartyMoveState();
    double x = startR.AnchorX, y = startR.AnchorY, h = 0;
    var p = new StraightPath();
    while (h < 400)
    {
        p.X = x; p.Y = y;
        bool c = RegionMover.Step(map, s, 2, x, y, map.FaceAt(x, y), true, endX, endY, true, partySpeed * dt, p, out double m);
        double wx2 = c ? s.Transit.WX : endX, wy2 = c ? s.Transit.WY : endY;
        double d2 = Math.Sqrt((wx2 - x) * (wx2 - x) + (wy2 - y) * (wy2 - y));
        if (d2 > 1e-9) { double st = Math.Min(m, d2); x += (wx2 - x) / d2 * st; y += (wy2 - y) / d2 * st; }
        h += dt * RegionMap.HoursPerTickUnit;
        if (!c && Math.Abs(x - endX) < 0.01 && Math.Abs(y - endY) < 0.01) break;
    }
    return h;
}
double slow = Walk(RegionMap.BaseSpeed), fast = Walk(RegionMap.BaseSpeed * 2);
Expect("double speed halves the time (ratio)", Math.Round(slow / fast, 2), 2, 0.08);

// Spreading: 40 parties walking into the same block should stop at different places, and cross at different points.
{
    Region from = startR, into = map.Regions[startR.Links.First(l => l.CrossEdge > 0 && map.Regions[l.To].IsLand).To];
    var stops = new System.Collections.Generic.HashSet<(double, double)>();
    var crossings = new System.Collections.Generic.HashSet<(double, double)>();
    int inside = 0;
    for (int seed = 0; seed < 40; seed++)
    {
        var s = new PartyMoveState();
        var p = new StraightPath { X = from.AnchorX, Y = from.AnchorY };
        RegionMover.Step(map, s, seed * 7919 + 13, from.AnchorX, from.AnchorY, map.FaceAt(from.AnchorX, from.AnchorY), true, into.AnchorX, into.AnchorY, false, 0.01, p, out _);
        stops.Add((Math.Round(s.Transit.EndX, 2), Math.Round(s.Transit.EndY, 2)));
        if (map.RegionAt(s.Transit.EndX, s.Transit.EndY)?.Id == into.Id) inside++;
        crossings.Add((Math.Round(s.Transit.WX, 2), Math.Round(s.Transit.WY, 2)));
    }
    int usable = from.LinkTo(into.Id).Crossings.Count(c => c.Length >= from.LinkTo(into.Id).CrossEdge * 0.25);
    Console.WriteLine($"Spreading into region {into.Id} ({into.SpotFaces.Length} spot faces, {usable} usable border edges): 40 parties stop at {stops.Count} places, cross at {crossings.Count}");
    Expect("40 parties stop at many different places", stops.Count >= Math.Min(20, 40 * 0.9) ? 1 : 0, 1);
    Expect("40 parties cross at 30+ different points", crossings.Count >= 30 ? 1 : 0, 1);
    Expect("stopping places inside the block", inside, 40);
    }

failures += AwarenessChecks.Run(map, startR, endR);
failures += Plan.Run(map, startR, endR);

Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
return failures == 0 ? 0 : 1;

sealed class SinglePath : IPathLength
{
    public float X, Y;
    public double RemainingTo(double x, double y) { float dx = (float)x - X, dy = (float)y - Y; return (float)Math.Sqrt(dx * dx + dy * dy); }
}

sealed class StraightPath : IPathLength
{
    public double X, Y;
    public double RemainingTo(double x, double y) => Math.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y));
}
