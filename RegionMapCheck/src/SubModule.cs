using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RegionMapCheck
{
    /// <summary>
    /// Compares the campaign map's navmesh with navmesh.bin once per loaded campaign and writes a report.
    /// Read-only: it patches nothing and adds nothing to the campaign or its saves.
    /// </summary>
    public class SubModule : MBSubModuleBase
    {
        private static readonly string ModulesFolder = System.IO.Path.GetFullPath(System.IO.Path.Combine(BasePath.Name, "Modules"));
        private static readonly string ReportFolder = System.IO.Path.Combine(ModulesFolder, "RegionMapCheck", "Reports");

        private WeakReference _checkedCampaign;

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            Campaign campaign = Campaign.Current;
            if (campaign == null || campaign.MapSceneWrapper == null) return;
            if (_checkedCampaign != null && ReferenceEquals(_checkedCampaign.Target, campaign)) return;
            // Wait for the map screen, so the scene is ready and the message can be seen.
            if (!(GameStateManager.Current?.ActiveState is MapState)) return;

            _checkedCampaign = new WeakReference(campaign);
            try
            {
                RunCheck(campaign.MapSceneWrapper);
            }
            catch (Exception e)
            {
                Show("check failed: " + e.Message, Colors.Red);
                TryWrite("error.txt", e.ToString());
            }
        }

        private static void RunCheck(IMapScene scene)
        {
            Stopwatch watch = Stopwatch.StartNew();
            int gameFaces = scene.GetNumberOfNavigationMeshFaces();
            var notes = new StringBuilder();
            NavMeshFile mesh = FindMesh(gameFaces, notes);

            CheckResult result = mesh != null
                ? MapChecker.Run(new GameMap(scene), mesh)
                : new CheckResult
                {
                    Verdict = Verdict.Mismatch,
                    Summary = "MISMATCH: no navmesh.bin has the game's " + gameFaces + " faces",
                    Report = "RESULT: MISMATCH: no navmesh.bin has the game's " + gameFaces + " faces" + Environment.NewLine,
                    FacesCsv = ""
                };

            string header = "Region Map Check, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine
                + "Navmesh fingerprint: " + scene.GetSceneNavigationMeshCrc() + Environment.NewLine
                + "Time taken: " + watch.ElapsedMilliseconds + " ms" + Environment.NewLine
                + notes + Environment.NewLine;
            Directory.CreateDirectory(ReportFolder);
            File.WriteAllText(System.IO.Path.Combine(ReportFolder, "report.txt"), header + result.Report);
            if (result.FacesCsv.Length > 0)
                File.WriteAllText(System.IO.Path.Combine(ReportFolder, "faces.csv"), result.FacesCsv);

            Show(result.Summary, result.Verdict == Verdict.Match ? Colors.Green : Colors.Red);
        }

        /// <summary>Picks the campaign navmesh file whose face count equals the running game's.</summary>
        private static NavMeshFile FindMesh(int gameFaces, StringBuilder notes)
        {
            NavMeshFile match = null;
            foreach (string module in Directory.GetDirectories(ModulesFolder))
            {
                string path = System.IO.Path.Combine(module, "SceneObj", "Main_map", "navmesh.bin");
                if (!File.Exists(path)) continue;
                try
                {
                    NavMeshFile mesh = NavMeshFile.Load(path);
                    notes.AppendLine("Found " + path + " with " + mesh.Faces.Length + " faces");
                    if (match == null && mesh.Faces.Length == gameFaces) match = mesh;
                }
                catch (Exception e)
                {
                    notes.AppendLine("Could not read " + path + ": " + e.Message);
                }
            }
            return match;
        }

        private static void Show(string text, Color color)
        {
            InformationManager.DisplayMessage(new InformationMessage("Region Map Check: " + text, color));
        }

        private static void TryWrite(string name, string text)
        {
            try
            {
                Directory.CreateDirectory(ReportFolder);
                File.WriteAllText(System.IO.Path.Combine(ReportFolder, name), text);
            }
            catch (Exception)
            {
                // The on-screen message already reported the original problem.
            }
        }

        private sealed class GameMap : IEngineMap
        {
            private readonly IMapScene _scene;

            public GameMap(IMapScene scene)
            {
                _scene = scene;
                FaceCount = scene.GetNumberOfNavigationMeshFaces();
            }

            public int FaceCount { get; }

            public EngineFace GetFace(int index)
            {
                PathFaceRecord record = _scene.GetFaceAtIndex(index);
                Vec2 center = _scene.GetNavigationMeshCenterPosition(index);
                return new EngineFace { Terrain = record.FaceGroupIndex, Island = record.FaceIslandIndex, X = center.X, Y = center.Y };
            }

            public int FindFace(double x, double y, bool onLand)
            {
                var position = new CampaignVec2(new Vec2((float)x, (float)y), onLand);
                PathFaceRecord record = _scene.GetFaceIndex(in position);
                return record.IsValid() ? record.FaceIndex : -1;
            }
        }
    }
}
