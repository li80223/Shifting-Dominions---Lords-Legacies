using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace RegionMovement
{
    /// <summary>
    /// Loads the painted regions, checks them against the running map, applies the patches and runs the
    /// main-thread updates. Nothing is written into saves.
    /// </summary>
    public class SubModule : MBSubModuleBase
    {
        private const string ModuleId = "RegionMovement";
        private static readonly string ModulesFolder = System.IO.Path.GetFullPath(System.IO.Path.Combine(BasePath.Name, "Modules"));
        private static readonly string ModuleFolder = System.IO.Path.Combine(ModulesFolder, ModuleId);
        private static readonly string ReportFolder = System.IO.Path.Combine(ModuleFolder, "Reports");

        /// <summary>The loaded region map, or null when it couldn't be loaded for the running map.</summary>
        public static RegionMap Map { get; private set; }

        private WeakReference _campaign;
        private bool _failed;
        private int _lastRegion = -1;
        private float _sinceCheck;
        private float _sinceBlocks;
        private BlockPrompt _prompt;
        private Transit _lastTransit;
        private string _patchError;
        private bool _errorShown;
        private bool _distancesPatched;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                var harmony = new HarmonyLib.Harmony("RegionMovement");
                MovementPatches.Apply(harmony);
                AiAwareness.Apply(harmony);
                ScoutGuard.Apply(harmony);
            }
            catch (Exception e)
            {
                _patchError = e.ToString();
                TryWrite("patch-error.txt", _patchError);
            }
            // Planned, off by default: see PlanSettings.PublishBattles.
            if (!PlanSettings.Current.PublishBattles) return;
            try
            {
                BattlePublisher.Connect(System.IO.Path.Combine(ModulesFolder, "OverhaulContracts", "bin", "Win64_Shipping_Client", "Overhaul.Contracts.dll"),
                                        System.IO.Path.Combine(ModuleFolder, "bin", "Win64_Shipping_Client", "RegionMovement.Bridge.dll"));
            }
            catch (Exception e) { TryWrite("publish-error.txt", e.ToString()); }
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            if (_distancesPatched) return;
            _distancesPatched = true;
            try
            {
                AiAwareness.ApplyDistances(new HarmonyLib.Harmony("RegionMovement"));
            }
            catch (Exception e)
            {
                _patchError = (_patchError == null ? "" : _patchError + Environment.NewLine) + e;
                TryWrite("patch-error.txt", _patchError);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            Campaign campaign = Campaign.Current;
            if (campaign == null || campaign.MapSceneWrapper == null || !(GameStateManager.Current?.ActiveState is MapState)) return;

            if (_campaign == null || !ReferenceEquals(_campaign.Target, campaign))
            {
                _campaign = new WeakReference(campaign);
                _lastRegion = -1;
                _lastTransit = null;
                _failed = false;
                MovementPatches.Reset();
                BlockEncounters.Reset();
                PartyStates.Reset();
                AiAwareness.Reset();
                _prompt = new BlockPrompt();
                if (_patchError != null) Show("some patches failed, so parts of the game run as normal (see Reports\\patch-error.txt)", Colors.Red);
                try { LoadFor(campaign.MapSceneWrapper); }
                catch (Exception e)
                {
                    _failed = true;
                    Map = null;
                    Show("couldn't load the regions: " + e.Message, Colors.Red);
                    TryWrite("error.txt", e.ToString());
                }
            }
            if (_failed || Map == null) return;

            // An error here would close the game, so report it and leave this part off until the next load.
            try { Update(dt); }
            catch (Exception e)
            {
                _failed = true;
                // With nothing counted, the AI and the map go back to the game's own rules instead of using old data.
                BlockEncounters.Reset();
                PartyStates.Reset();
                Show("block lists and scouting stopped after an error; movement goes on (see Reports\\update-error.txt)", Colors.Red);
                TryWrite("update-error.txt", e.ToString());
            }
        }

        private void Update(float dt)
        {
            _sinceBlocks += dt;
            if (_sinceBlocks >= 0.1f)
            {
                _sinceBlocks = 0;
                BlockEncounters.Update();
                PartyStates.Update();
            }
            _prompt?.Tick();

            _sinceCheck += dt;
            if (_sinceCheck < 0.25f) return;
            _sinceCheck = 0;
            TrackMainParty();
        }

        private void TrackMainParty()
        {
            string error = MovementPatches.LastError;
            if (error != null && !_errorShown)
            {
                _errorShown = true;
                Show("a movement error happened; that party moved normally (see Reports\\movement-error.txt)", Colors.Red);
                TryWrite("movement-error.txt", error);
            }

            MobileParty party = MobileParty.MainParty;
            if (party == null || !party.Position.IsValid()) return;

            if (MovementPatches.TryGetState(party, out PartyMoveState state) && state.Transit != _lastTransit)
            {
                _lastTransit = state.Transit;
                Transit t = _lastTransit;
                if (t != null)
                {
                    double hours = t.TotalHours * RegionMap.BaseSpeed / Math.Max(party.Speed, 0.5f);
                    Show("crossing into " + RegionReport.KindText(Map, Map.Regions[t.To]) + ", about "
                         + hours.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " h", Color.FromUint(0xFFF0E0A0));
                }
            }

            PathFaceRecord face = party.CurrentNavigationFace;
            if (!face.IsValid()) return;
            int id = face.FaceIndex >= 0 && face.FaceIndex < Map.FaceRegion.Length ? Map.FaceRegion[face.FaceIndex] : 0;
            if (id == _lastRegion) return;
            _lastRegion = id;
            Show(RegionReport.Describe(Map, Map.Regions[id]), Color.FromUint(0xFFB8E0F0));
        }

        private static void LoadFor(IMapScene scene)
        {
            Stopwatch watch = Stopwatch.StartNew();
            int faces = scene.GetNumberOfNavigationMeshFaces();
            var notes = new StringBuilder();

            // Region data is made for one navmesh: use the module's navmesh.bin whose face count matches the running game.
            NavMeshFile mesh = null;
            foreach (string module in Directory.GetDirectories(ModulesFolder))
            {
                string path = System.IO.Path.Combine(module, "SceneObj", "Main_map", "navmesh.bin");
                if (!File.Exists(path)) continue;
                NavMeshFile candidate = NavMeshFile.Load(path);
                notes.AppendLine("Found " + path + " with " + candidate.Faces.Length + " faces");
                if (mesh == null && candidate.Faces.Length == faces) mesh = candidate;
            }
            if (mesh == null) throw new InvalidDataException("no navmesh.bin has the game's " + faces + " faces");

            RegionFile data = RegionFile.Load(System.IO.Path.Combine(ModuleFolder, "ModuleData", "regions.json"));
            RegionMap map = RegionMap.Build(mesh, data);

            // Spot check: the terrain of every 7th face must agree with the running map.
            int checkedFaces = 0, wrong = 0;
            for (int f = 0; f < faces; f += 7, checkedFaces++)
                if (scene.GetFaceAtIndex(f).FaceGroupIndex != map.FaceTerrain[f]) wrong++;
            if (wrong > 0) throw new InvalidDataException(wrong + " of " + checkedFaces + " checked faces have different terrain in the running map");

            Map = map;
            string distances;
            try { distances = AiAwareness.SetUpDistances(map); }
            catch (Exception e)
            {
                AiAwareness.Reset();
                distances = "AI distances: left as the game has them. " + e;
                Show("the AI is using the game's own distances: " + e.Message, Colors.Red);
            }
            string summary = RegionReport.Summary(map);
            TryWrite("report.txt", "Region Movement, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine
                + "Navmesh fingerprint: " + scene.GetSceneNavigationMeshCrc() + Environment.NewLine
                + "Loaded in " + watch.ElapsedMilliseconds + " ms; terrain matched on " + checkedFaces + " faces" + Environment.NewLine
                + distances + Environment.NewLine
                + notes + Environment.NewLine + summary);
            int count = 0;
            foreach (Region r in map.Regions) if (r != null) count++;
            Show("loaded " + count + " regions in " + watch.ElapsedMilliseconds + " ms", Colors.Green);
        }

        private static void Show(string text, Color color) =>
            InformationManager.DisplayMessage(new InformationMessage("Regions: " + text, color));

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
    }
}
