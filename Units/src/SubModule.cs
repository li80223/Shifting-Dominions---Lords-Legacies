using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulUnits
{
    /// <summary>Starts the module: publishes the units if the contracts are there, and joins each campaign.</summary>
    public class SubModule : MBSubModuleBase
    {
        private const string ModuleId = "OverhaulUnits";
        private const float LookEvery = 0.25f;

        private static string ModulesFolder => System.IO.Path.GetFullPath(System.IO.Path.Combine(BasePath.Name, "Modules"));

        private OverhaulUnitsBehavior _behavior;
        private float _sinceLook;

        /// <summary>Whether the game's own upgrade buttons could be closed. If not, we leave promotion to the game altogether.</summary>
        internal static bool ButtonsClosed { get; private set; }

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try { Publish(System.IO.Path.Combine(ModulesFolder, "OverhaulContracts", "bin", "Win64_Shipping_Client", "Overhaul.Contracts.dll"),
                System.IO.Path.Combine(ModulesFolder, ModuleId, "bin", "Win64_Shipping_Client", "OverhaulUnits.Bridge.dll")); }
            catch (Exception e) { Write("publish-error.txt", e.ToString()); }
            try { CloseButtons(); ButtonsClosed = true; }
            catch (Exception e) { Write("promotion-error.txt", e.ToString()); }
        }

        // On its own, so that a missing Harmony fails here and not above.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CloseButtons() => UpgradeButtons.Apply(new Harmony(ModuleId));

        /// <summary>Offers the units to other modules, if the contracts library is there. Returns whether it was.</summary>
        public static bool Publish(string contractsPath, string bridgePath)
        {
            Assembly Loaded(string name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
            Assembly contracts = Loaded("Overhaul.Contracts") ?? (File.Exists(contractsPath) ? Assembly.LoadFrom(contractsPath) : null);
            if (contracts == null) return false; // nobody to tell
            Assembly own = typeof(SubModule).Assembly;
            ResolveEventHandler find = (sender, wanted) =>
            {
                string name = new AssemblyName(wanted.Name).Name;
                return name == contracts.GetName().Name ? contracts : name == own.GetName().Name ? own : null;
            };
            AppDomain.CurrentDomain.AssemblyResolve += find;
            // The handler stays: the bridge's references may only be looked up when it is first used.
            Type bridge = Assembly.LoadFrom(bridgePath).GetType("OverhaulUnits.Bridge", true);
            bridge.GetMethod("Start").Invoke(null, null);
            try { bridge.GetMethod("StartChanges").Invoke(null, null); }
            catch (Exception e) { Write("publish-error.txt", "The installed contracts have no IUnitChanges; the rest works." + Environment.NewLine + e); }
            return true;
        }

        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter);
            if (!(game.GameType is Campaign) || !(starter is CampaignGameStarter campaign)) return;
            ReadSettings();
            _behavior = new OverhaulUnitsBehavior();
            UnitsNow.Tracker = _behavior.Tracker;
            Followers.Forget();
            UnitsNow.Promoting = false; // until the campaign is up
            Followers.Promotions = _behavior.Promotions;
            campaign.AddBehavior(_behavior);
            // Every module has set its own models by now, so these wrap the final ones.
            campaign.AddModel<CompanionHiringPriceCalculationModel>(new FollowerPriceModel());
            campaign.AddModel<ClanTierModel>(new FollowerLimitModel());
            campaign.AddModel<PartyTroopUpgradeModel>(new UpgradeModel());
        }

        /// <summary>Read afresh for every campaign. Without the file everything new stays off.</summary>
        private static void ReadSettings()
        {
            Switches.Now = new Switches();
            try
            {
                string file = System.IO.Path.Combine(ModulesFolder, ModuleId, "settings.txt");
                if (!File.Exists(file)) return;
                Switches.Now = Switches.Parse(File.ReadAllLines(file), out System.Collections.Generic.List<string> bad);
                if (bad.Count > 0) Show("settings.txt: not understood, and off: " + string.Join("; ", bad), true);
            }
            catch (IOException) { Show("settings.txt could not be read, so everything in it is off", true); }
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            _behavior = null;
            UnitsNow.Tracker = null;
            UnitsNow.Promoting = false;
            Followers.Promotions = null;
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            _sinceLook += dt;
            if (_behavior == null || _sinceLook < LookEvery) return;
            _sinceLook = 0;
            if (Campaign.Current != null && GameStateManager.Current?.ActiveState is MapState)
            {
                _behavior.Update();
                Followers.AfterList();
            }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (_behavior != null && Campaign.Current?.MainParty?.MapEvent != null) mission.AddMissionBehavior(new UnitsMission(_behavior.Tracker.Roll));
        }

        internal static void Show(string text, bool warning) =>
            InformationManager.DisplayMessage(new InformationMessage("Units: " + text, warning ? Colors.Red : Color.FromUint(0xFFF0E0A0)));

        internal static void Fail(string text, Exception e)
        {
            Show(text + " (see Reports\\error.txt)", true);
            Write("error.txt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + e);
        }

        private static void Write(string name, string text)
        {
            try
            {
                string folder = System.IO.Path.Combine(ModulesFolder, ModuleId, "Reports");
                Directory.CreateDirectory(folder);
                File.WriteAllText(System.IO.Path.Combine(folder, name), text);
            }
            catch (Exception)
            {
                // The on-screen message already reported the original problem.
            }
        }
    }
}
