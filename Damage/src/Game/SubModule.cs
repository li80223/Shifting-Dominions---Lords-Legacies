using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace OverhaulDamage
{
    /// <summary>Puts our models on top of whatever is active. Nothing is patched and nothing is written into saves.</summary>
    public class SubModule : MBSubModuleBase
    {
        private static bool _active;

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            try { ConnectContracts(); }
            catch (Exception e) { HitLog.Error(e); }
        }

        /// <summary>Runs after every module has added its own models, so ours end up outermost whatever the load order.</summary>
        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            TroopBook.Clear();
            _active = Install(gameStarterObject);
        }

        /// <summary>All four or none: they only make sense together.</summary>
        public static bool Install(IGameStarter starter)
        {
            if (starter == null || !starter.Models.OfType<AgentApplyDamageModel>().Any() || !starter.Models.OfType<StrikeMagnitudeCalculationModel>().Any()
                || !starter.Models.OfType<AgentDecideKilledOrUnconsciousModel>().Any() || !starter.Models.OfType<AgentStatCalculateModel>().Any()) return false;
            starter.AddModel(new StrikeModel());
            starter.AddModel(new DamageModel());
            starter.AddModel(new KnockOutModel());
            starter.AddModel(new StatModel());
            return true;
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (_active) mission.AddMissionBehavior(new InjuryLogic());
        }

        /// <summary>
        /// Everything that needs the contracts library sits in its own library, loaded only when the contracts module is active.
        /// How the game loads the contracts library has not been tested in the game yet.
        /// </summary>
        private static void ConnectContracts()
        {
            string modules = System.IO.Path.Combine(BasePath.Name, "Modules");
            bool loaded = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Overhaul.Contracts");
            if (!loaded)
            {
                string contracts = System.IO.Path.Combine(modules, "OverhaulContracts", "bin", "Win64_Shipping_Client", "Overhaul.Contracts.dll");
                if (!Utilities.GetModulesNames().Contains("OverhaulContracts") || !File.Exists(contracts)) return;
                Assembly.LoadFrom(contracts);
            }
            string bridge = System.IO.Path.Combine(modules, "OverhaulDamage", "bin", "Win64_Shipping_Client", "OverhaulDamage.Contracts.dll");
            if (!File.Exists(bridge)) return;
            Assembly.LoadFrom(bridge).GetType("OverhaulDamage.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
        }
    }
}
