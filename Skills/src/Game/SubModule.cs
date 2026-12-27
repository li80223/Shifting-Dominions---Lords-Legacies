using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulSkills
{
    /// <summary>
    /// Blades, Blunt and Spears in custom battles. In a campaign, in multiplayer and in the editor nothing of it is switched on.
    /// No models, campaign behaviours or save data.
    /// </summary>
    public class SubModule : MBSubModuleBase
    {
        internal const string Version = "0.3.1";

        private static bool _patched;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                var harmony = new Harmony("overhaul.skills");
                WeaponList.Apply(harmony);
                GuardSkill.Apply(harmony);
                _patched = true;
            }
            catch (Exception e) { Report.Error(e); }
            TaleWorlds.Library.Debug.Print($"OverhaulSkills v{Version} loaded, {(_patched ? "for custom battles only" : "switched off: a patch didn't fit")}.");
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            if (!_patched) return;
            try { ConnectContracts(); }
            catch (Exception e) { Report.Error(e, "other modules don't get a man's skill and strength"); }
        }

        /// <summary>What needs the contracts library sits in its own library, loaded only when the contracts module is on. As Gear and Damage do.</summary>
        private static void ConnectContracts()
        {
            string modules = System.IO.Path.Combine(BasePath.Name, "Modules");
            if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Overhaul.Contracts"))
            {
                string contracts = System.IO.Path.Combine(modules, "OverhaulContracts", "bin", "Win64_Shipping_Client", "Overhaul.Contracts.dll");
                if (!Utilities.GetModulesNames().Contains("OverhaulContracts") || !File.Exists(contracts)) return;
                Assembly.LoadFrom(contracts);
            }
            string bridge = System.IO.Path.Combine(modules, "OverhaulSkills", "bin", "Win64_Shipping_Client", "OverhaulSkills.Contracts.dll");
            if (!File.Exists(bridge)) return;
            Assembly.LoadFrom(bridge).GetType("OverhaulSkills.Contracts.Bridge", true).GetMethod("Connect").Invoke(null, null);
            TaleWorlds.Library.Debug.Print("[OverhaulSkills] connected: offers a man's skill and strength in custom battles.");
        }

        /// <summary>By now every character and item is loaded, and no battle has started.</summary>
        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            Begin(game);
        }

        public override void OnGameEnd(Game game)
        {
            base.OnGameEnd(game);
            NewSkills.End();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            // Does nothing when the game told us in time. It is here in case a custom battle skips the call above.
            Begin(Game.Current);
            if (!NewSkills.On) return;
            mission.AddMissionBehavior(new BattleReport());
            mission.AddMissionBehavior(new Fighters.Logic());
        }

        private static void Begin(Game game)
        {
            if (!_patched || NewSkills.On || !IsCustomBattle(game)) return;
            try { NewSkills.Begin(game); }
            catch (Exception e) { NewSkills.End(); Report.Error(e); }
        }

        /// <summary>By name, because that library is only there when the Custom Battle module is.</summary>
        internal static bool IsCustomBattle(Game game)
        {
            for (Type type = game?.GameType?.GetType(); type != null; type = type.BaseType)
                if (type.FullName == "TaleWorlds.MountAndBlade.CustomBattle.CustomGame") return true;
            return false;
        }
    }
}
