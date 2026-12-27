using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RegionMapCheck
{
    public struct EngineFace
    {
        public int Terrain;
        public int Island;
        public double X;
        public double Y;
    }

    /// <summary>The few read-only questions we ask the running game. Faked in the tests.</summary>
    public interface IEngineMap
    {
        int FaceCount { get; }
        EngineFace GetFace(int index);

        /// <summary>Face index at a point on the land or sea layer, or -1 when there is none.</summary>
        int FindFace(double x, double y, bool onLand);
    }

    public enum Verdict
    {
        /// <summary>Same faces, same numbering.</summary>
        Match,
        /// <summary>Same faces, but numbered differently: a remap table is needed.</summary>
        OrderDiffers,
        Mismatch
    }

    public sealed class CheckResult
    {
        public Verdict Verdict;
        public string Summary;
        public string Report;
        public string FacesCsv;
    }

    public static class MapChecker
    {
        private const double CenterTolerance = 0.05;
        private const double RequiredShare = 0.999;
        private const int MaxListed = 25;

        private sealed class TerrainRow
        {
            public int Faces, Land, Sea, Wrong, None;
        }

        public static CheckResult Run(IEngineMap engine, NavMeshFile mesh)
        {
            var report = new StringBuilder();
            int count = mesh.Faces.Length;
            report.AppendLine("File:         " + mesh.Path);
            report.AppendLine("Faces:        file " + count + ", game " + engine.FaceCount);
            if (engine.FaceCount != count)
                return Finish(Verdict.Mismatch, "face counts differ (file " + count + ", game " + engine.FaceCount + ")", report, "");

            var faces = new EngineFace[count];
            for (int i = 0; i < count; i++) faces[i] = engine.GetFace(i);

            int centerOk = 0, terrainOk = 0, answered = 0, lookupOk = 0, resolvedOnRetry = 0, remapOk = 0;
            double worstCenter = 0;
            var problems = new List<string>();
            var rows = new SortedDictionary<int, TerrainRow>();
            var layer = new char[count]; // L = land, S = sea, B = both, - = the game finds no face there
            var csv = new StringBuilder("index,x,y,terrain_file,terrain_game,island,layer,face_at_center\n");

            for (int i = 0; i < count; i++)
            {
                int terrain = mesh.Faces[i].Terrain;
                mesh.GetVertexAverage(i, out double ax, out double ay);
                mesh.GetCentroid(i, out double cx, out double cy);

                // The game does not say how it defines "center", so accept either definition.
                double distance = Math.Min(Distance(ax, ay, faces[i].X, faces[i].Y), Distance(cx, cy, faces[i].X, faces[i].Y));
                worstCenter = Math.Max(worstCenter, distance);
                bool centerMatches = distance <= CenterTolerance;
                bool terrainMatches = faces[i].Terrain == terrain;
                if (centerMatches) centerOk++;
                if (terrainMatches) terrainOk++;

                int land = engine.FindFace(cx, cy, true);
                int sea = engine.FindFace(cx, cy, false);
                int found = land == i || sea == i ? i : land >= 0 ? land : sea;
                bool retried = false;
                if (found >= 0 && found != i && TryOtherPoints(engine, mesh, i, cx, cy, out bool retryLand, out bool retrySea))
                {
                    retried = true;
                    land = retryLand ? i : land;
                    sea = retrySea ? i : sea;
                }

                if (!rows.TryGetValue(terrain, out TerrainRow row)) rows[terrain] = row = new TerrainRow();
                row.Faces++;
                if (land == i) row.Land++;
                if (sea == i) row.Sea++;
                layer[i] = land == i ? (sea == i ? 'B' : 'L') : sea == i ? 'S' : '-';

                if (found < 0)
                {
                    row.None++;
                }
                else
                {
                    answered++;
                    if (layer[i] != '-')
                    {
                        lookupOk++;
                        if (retried) resolvedOnRetry++;
                    }
                    else
                    {
                        row.Wrong++;
                    }
                    // Land and sea faces can overlap (under bridges), so either answer may be this face.
                    bool IsSameFace(int candidate) => candidate >= 0 && faces[candidate].Terrain == terrain
                        && Math.Min(Distance(ax, ay, faces[candidate].X, faces[candidate].Y),
                                    Distance(cx, cy, faces[candidate].X, faces[candidate].Y)) <= CenterTolerance;
                    if (IsSameFace(land) || IsSameFace(sea)) remapOk++;
                }

                bool lookupWrong = found >= 0 && layer[i] == '-';
                if ((!centerMatches || !terrainMatches || lookupWrong) && problems.Count < MaxListed)
                    problems.Add(string.Format(CultureInfo.InvariantCulture,
                        "  face {0}: center off by {1:F3}, terrain file {2} / game {3}, game finds face {4} at its center",
                        i, distance, terrain, faces[i].Terrain, found));

                csv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1:R},{2:R},{3},{4},{5},{6},{7}\n",
                    i, (float)faces[i].X, (float)faces[i].Y, terrain, faces[i].Terrain, faces[i].Island, layer[i], found);
            }

            report.AppendLine("Centers:      " + Share(centerOk, count) + " within " + CenterTolerance.ToString(CultureInfo.InvariantCulture)
                + " units (worst " + worstCenter.ToString("F4", CultureInfo.InvariantCulture) + ")");
            report.AppendLine("Terrain:      " + Share(terrainOk, count));
            report.AppendLine("Point lookup: " + Share(lookupOk, answered) + " of the faces the game can find a point on ("
                + resolvedOnRetry + " needed a second point)");
            report.AppendLine("No answer:    " + (count - answered) + " faces, normally terrain the game has switched off");
            report.AppendLine();
            report.AppendLine("By terrain (numbers are TaleWorlds.Core.TerrainType)");
            report.AppendLine("  terrain   faces    land     sea   wrong  no answer");
            foreach (KeyValuePair<int, TerrainRow> r in rows)
                report.AppendLine(string.Format("  {0,7} {1,7} {2,7} {3,7} {4,7} {5,10}",
                    r.Key, r.Value.Faces, r.Value.Land, r.Value.Sea, r.Value.Wrong, r.Value.None));
            report.AppendLine();
            AppendConnectivity(report, mesh, faces, layer);

            if (problems.Count > 0)
            {
                report.AppendLine();
                report.AppendLine("Faces that disagree (first " + MaxListed + "):");
                foreach (string line in problems) report.AppendLine(line);
            }

            bool sameOrder = centerOk >= count * RequiredShare && terrainOk >= count * RequiredShare
                && answered > 0 && lookupOk >= answered * RequiredShare;
            if (sameOrder)
                return Finish(Verdict.Match, "all checks passed, " + count + " faces, same numbering as the file", report, csv.ToString());
            if (answered > 0 && remapOk >= answered * RequiredShare)
                return Finish(Verdict.OrderDiffers, "same faces, but the game numbers them differently", report, csv.ToString());
            return Finish(Verdict.Mismatch, "centers " + Share(centerOk, count) + ", terrain " + Share(terrainOk, count)
                + ", lookup " + Share(lookupOk, answered), report, csv.ToString());
        }

        /// <summary>A thin face can lose its center point to a neighbour, so also try points halfway to each corner.</summary>
        private static bool TryOtherPoints(IEngineMap engine, NavMeshFile mesh, int face, double cx, double cy, out bool land, out bool sea)
        {
            land = sea = false;
            foreach (int v in mesh.Faces[face].Vertices)
            {
                double x = (cx + mesh.X[v]) / 2, y = (cy + mesh.Y[v]) / 2;
                land |= engine.FindFace(x, y, true) == face;
                sea |= engine.FindFace(x, y, false) == face;
            }
            return land || sea;
        }

        /// <summary>Compares neighbours in the file (shared edges) with the game's connected "islands".</summary>
        private static void AppendConnectivity(StringBuilder report, NavMeshFile mesh, EngineFace[] faces, char[] layer)
        {
            int[][] edgeFaces = mesh.BuildEdgeFaces(out int overused);
            int same = 0, different = 0, crossLayer = 0;
            foreach (int[] pair in edgeFaces)
            {
                if (pair == null || pair[1] < 0) continue;
                char a = layer[pair[0]], b = layer[pair[1]];
                if (a == '-' || b == '-') continue;
                if (a != b) crossLayer++;
                else if (faces[pair[0]].Island == faces[pair[1]].Island) same++;
                else different++;
            }
            report.AppendLine("Connectivity (faces sharing an edge, both usable)");
            report.AppendLine("  same layer, same island:       " + same);
            report.AppendLine("  same layer, different islands: " + different);
            report.AppendLine("  between land and sea:          " + crossLayer);
            report.AppendLine("  edges used by 3 or more faces: " + overused);
            report.AppendLine("  islands in the game:           " + faces.Select(f => f.Island).Distinct().Count());
        }

        private static CheckResult Finish(Verdict verdict, string summary, StringBuilder report, string csv)
        {
            string title = verdict == Verdict.Match ? "MATCH" : verdict == Verdict.OrderDiffers ? "ORDER DIFFERS" : "MISMATCH";
            return new CheckResult
            {
                Verdict = verdict,
                Summary = title + ": " + summary,
                Report = "RESULT: " + title + ": " + summary + Environment.NewLine + Environment.NewLine + report,
                FacesCsv = csv
            };
        }

        private static double Distance(double x1, double y1, double x2, double y2)
        {
            double dx = x1 - x2, dy = y1 - y2;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private static string Share(int part, int whole)
        {
            return part + "/" + whole + (whole == 0 ? "" : " (" + (100.0 * part / whole).ToString("F2", CultureInfo.InvariantCulture) + "%)");
        }
    }
}
