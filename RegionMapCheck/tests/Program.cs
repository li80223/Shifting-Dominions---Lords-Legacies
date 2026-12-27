using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RegionMapCheck;

// Runs the checker against a stand-in for the game built from the real navmesh files,
// first unchanged and then with deliberate differences it must catch.
string game = args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("GameFolder") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord";
int failures = 0;

void Check(string name, bool ok, string detail = "")
{
    if (!ok) failures++;
    Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (detail == "" ? "" : "  [" + detail + "]"));
}

NavMeshFile Load(string module) => NavMeshFile.Load(Path.Combine(game, "Modules", module, "SceneObj", "Main_map", "navmesh.bin"));

var baseMap = Load("SandBox");
var navalMap = Load("NavalDLC");
Check("base map face count", baseMap.Faces.Length == 17181, baseMap.Faces.Length.ToString());
Check("War Sails face count", navalMap.Faces.Length == 20848, navalMap.Faces.Length.ToString());

foreach (var (name, mesh) in new[] { ("base map", baseMap), ("War Sails", navalMap) })
{
    int badEdges = 0, concave = 0;
    for (int f = 0; f < mesh.Faces.Length; f++)
    {
        var face = mesh.Faces[f];
        var corners = new HashSet<int>(face.Vertices);
        if (face.Edges.Any(e => !corners.Contains(mesh.EdgeV0[e]) || !corners.Contains(mesh.EdgeV1[e]))) badEdges++;
        if (!FakeGame.IsConvex(mesh, f)) concave++;
    }
    mesh.BuildEdgeFaces(out int overused);
    Check(name + ": every face's edges join its own corners", badEdges == 0, badEdges + " bad");
    Check(name + ": no edge is shared by 3 or more faces", overused == 0, overused + " overused");
    Console.WriteLine("info  " + name + ": " + concave + " faces are not convex");
}

var result = MapChecker.Run(new FakeGame(navalMap), navalMap);
Console.WriteLine();
Console.WriteLine(result.Report);
Check("identical map gives Match", result.Verdict == Verdict.Match, result.Summary);
Check("CSV has one row per face", result.FacesCsv.Count(c => c == '\n') == navalMap.Faces.Length + 1);

result = MapChecker.Run(new FakeGame(baseMap), navalMap);
Check("other map's face count gives Mismatch", result.Verdict == Verdict.Mismatch, result.Summary);

var order = Enumerable.Range(0, navalMap.Faces.Length).ToArray();
var random = new Random(1);
for (int i = order.Length - 1; i > 0; i--)
{
    int j = random.Next(i + 1);
    (order[i], order[j]) = (order[j], order[i]);
}
result = MapChecker.Run(new FakeGame(navalMap, order), navalMap);
Check("renumbered faces give OrderDiffers", result.Verdict == Verdict.OrderDiffers, result.Summary);

result = MapChecker.Run(new FakeGame(navalMap) { TerrainOffset = 1 }, navalMap);
Check("wrong terrain gives Mismatch", result.Verdict == Verdict.Mismatch, result.Summary);

result = MapChecker.Run(new FakeGame(navalMap) { Shift = 1.0 }, navalMap);
Check("moved map gives Mismatch", result.Verdict == Verdict.Mismatch, result.Summary);

result = MapChecker.Run(new FakeGame(navalMap) { NoLookups = true }, navalMap);
Check("a game that finds no faces gives Mismatch", result.Verdict == Verdict.Mismatch, result.Summary);

string damaged = Path.Combine(Path.GetTempPath(), "regionmapcheck-" + Guid.NewGuid().ToString("N") + ".bin");
try
{
    byte[] bytes = File.ReadAllBytes(navalMap.Path);
    File.WriteAllBytes(damaged, bytes.Take(bytes.Length / 2).ToArray());
    bool threw = false;
    try { NavMeshFile.Load(damaged); } catch (Exception) { threw = true; }
    Check("truncated file is rejected", threw);
}
finally
{
    File.Delete(damaged);
}

Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
return failures == 0 ? 0 : 1;

/// <summary>Answers like the game would, using real point-in-polygon tests on the file's own faces.</summary>
sealed class FakeGame : IEngineMap
{
    private static readonly HashSet<int> SeaTerrain = new() { 8, 10, 11, 18, 19, 25 };
    private readonly NavMeshFile _mesh;
    private readonly int[] _toFile;   // game index -> file index
    private readonly int[] _toGame;   // file index -> game index
    private readonly Dictionary<(int, int), List<int>> _cells = new();
    private const double CellSize = 8;

    public int TerrainOffset;
    public double Shift;
    public bool NoLookups;

    public FakeGame(NavMeshFile mesh, int[] order = null)
    {
        _mesh = mesh;
        _toFile = order ?? Enumerable.Range(0, mesh.Faces.Length).ToArray();
        _toGame = new int[_toFile.Length];
        for (int i = 0; i < _toFile.Length; i++) _toGame[_toFile[i]] = i;
        for (int f = 0; f < mesh.Faces.Length; f++)
        {
            var v = mesh.Faces[f].Vertices;
            for (int cx = Cell(v.Min(i => mesh.X[i])); cx <= Cell(v.Max(i => mesh.X[i])); cx++)
                for (int cy = Cell(v.Min(i => mesh.Y[i])); cy <= Cell(v.Max(i => mesh.Y[i])); cy++)
                {
                    if (!_cells.TryGetValue((cx, cy), out var list)) _cells[(cx, cy)] = list = new List<int>();
                    list.Add(f);
                }
        }
    }

    public int FaceCount => _toFile.Length;

    public EngineFace GetFace(int index)
    {
        int f = _toFile[index];
        _mesh.GetVertexAverage(f, out double x, out double y);
        return new EngineFace { Terrain = _mesh.Faces[f].Terrain + TerrainOffset, Island = 0, X = (float)(x + Shift), Y = (float)y };
    }

    public int FindFace(double x, double y, bool onLand)
    {
        if (NoLookups) return -1;
        x = (float)(x - Shift);
        y = (float)y;
        if (!_cells.TryGetValue((Cell(x), Cell(y)), out var list)) return -1;
        foreach (int f in list)
            if (SeaTerrain.Contains(_mesh.Faces[f].Terrain) != onLand && Contains(_mesh, f, x, y)) return _toGame[f];
        return -1;
    }

    private static int Cell(double v) => (int)Math.Floor(v / CellSize);

    private static bool Contains(NavMeshFile m, int f, double x, double y)
    {
        bool inside = false;
        var v = m.Faces[f].Vertices;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            double xi = m.X[v[i]], yi = m.Y[v[i]], xj = m.X[v[j]], yj = m.Y[v[j]];
            if (yi > y != yj > y && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }

    public static bool IsConvex(NavMeshFile m, int f)
    {
        var v = m.Faces[f].Vertices;
        int sign = 0;
        for (int k = 0; k < v.Length; k++)
        {
            int a = v[k], b = v[(k + 1) % v.Length], c = v[(k + 2) % v.Length];
            double cross = ((double)m.X[b] - m.X[a]) * ((double)m.Y[c] - m.Y[b]) - ((double)m.Y[b] - m.Y[a]) * ((double)m.X[c] - m.X[b]);
            if (Math.Abs(cross) < 1e-6) continue;
            if (sign != 0 && Math.Sign(cross) != sign) return false;
            sign = Math.Sign(cross);
        }
        return true;
    }
}
