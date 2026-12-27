using System;
using System.IO;
using System.Linq;
using System.Reflection;
using OverhaulGear.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulGear
{
    /// <summary>Changes nothing by itself: it offers its stats to other modules, and follows what men carry only when it could.</summary>
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Debug.Print("[OverhaulGear] v0.4.1 loaded. On its own it changes nothing; Damage uses its stats when Contracts is there.");
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            try { ConnectContracts(); }
            catch (Exception e) { Debug.Print("[OverhaulGear] " + e); }
        }

        /// <summary>
        /// Everything that needs the contracts library sits in its own library, loaded only when the contracts module is active.
        /// Checked outside the game with the same calls: all modules see the same copy of the contracts, whichever loads it first.
        /// </summary>
        private static void ConnectContracts()
        {
            string modules = System.IO.Path.Combine(BasePath.Name, "Modules");
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Overhaul.Contracts"))
            {
                string contracts = System.IO.Path.Combine(modules, "OverhaulContracts", "bin", "Win64_Shipping_Client", "Overhaul.Contracts.dll");
                if (!Utilities.GetModulesNames().Contains("OverhaulContracts") || !File.Exists(contracts)) return;
                Assembly.LoadFrom(contracts);
            }
            string bridge = System.IO.Path.Combine(modules, "OverhaulGear", "bin", "Win64_Shipping_Client", "OverhaulGear.Contracts.dll");
            if (!File.Exists(bridge)) return;
            var missing = Assembly.LoadFrom(bridge).GetType("OverhaulGear.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null) as string;
            Debug.Print("[OverhaulGear] connected: " + (missing == null ? "offers weapon stats, corrected armour materials, armour toughness and ranged weapons."
                : "the contracts module is too old for " + missing + ", so that is left out. The rest is offered."));
        }

        /// <summary>Only in a campaign, and only when switched on: custom battles never get here with one.</summary>
        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter);
            LetGo();
            if (!(game.GameType is Campaign) || !(starter is CampaignGameStarter campaign) || !Settings().LastingArmour) return;
            var lasting = _lasting = new LastingArmour();
            GearLogic.Begin = lasting.Begin; GearLogic.Meet = lasting.Meet; GearLogic.Keep = lasting.Keep;
            campaign.AddBehavior(lasting);
            Debug.Print("[OverhaulGear] heroes keep damaged armour in this campaign (lasting_armour = on).");
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            LetGo();
        }

        private static LastingArmour _lasting;

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (_lasting != null && Mission.Current == null && GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState) _lasting.AfterBattle();
        }

        private static void LetGo() { _lasting = null; GearLogic.Begin = null; GearLogic.Meet = null; GearLogic.Keep = null; }

        /// <summary>Read afresh for every campaign. Without the file everything in it stays off.</summary>
        private static Switches Settings()
        {
            try
            {
                string file = System.IO.Path.Combine(BasePath.Name, "Modules", "OverhaulGear", "settings.txt");
                if (!File.Exists(file)) return new Switches();
                Switches read = Switches.Parse(File.ReadAllLines(file), out var bad);
                if (bad.Count > 0) Debug.Print("[OverhaulGear] settings.txt: not understood, and off: " + string.Join("; ", bad));
                return read;
            }
            catch (Exception e) { Debug.Print("[OverhaulGear] settings.txt could not be read, so everything in it is off: " + e.Message); return new Switches(); }
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (GearLogic.Wanted) mission.AddMissionBehavior(new GearLogic());
        }
    }
}
