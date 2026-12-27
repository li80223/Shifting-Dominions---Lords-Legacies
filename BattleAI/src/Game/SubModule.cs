using System;
using System.Linq;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulBattleAI
{
    /// <summary>Adds the careful soldiers to each battle. No patches; the other rules in <c>Rules/</c> aren't used by the game yet.</summary>
    public class SubModule : MBSubModuleBase
    {
        /// <summary>Also in SubModule.xml and the project file.</summary>
        public const string Version = "0.6.8";

        private bool _said;

        /// <summary>Runs each time the main menu opens, hence the guard.</summary>
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            if (_said) return;
            _said = true;
            bool combat = false;
            try { combat = ContractsLink.Connect(System.IO.Path.Combine(BasePath.Name, "Modules"), Utilities.GetModulesNames().Contains("OverhaulContracts")); }
            catch (Exception e) { TaleWorlds.Library.Debug.Print("OverhaulBattleAI: works without the contracts, " + e.Message); }
            TaleWorlds.Library.Debug.Print("OverhaulBattleAI " + Version + " loaded: careful soldiers in field battles" + (combat ? ", contracts connected." : "."));
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (!GameNetwork.IsSessionActive) mission.AddMissionBehavior(new CarefulSoldiers());
        }
    }
}
