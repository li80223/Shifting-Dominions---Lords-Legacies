using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulCampaignManager
{
    /// <summary>Loads, says so in the game's log, and starts the recorder if it is switched on. It changes nothing. The plan is in DESIGN.md.</summary>
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Debug.Print("OverhaulCampaignManager 0.0.1 loaded. It changes nothing in the game.");
        }

        /// <summary>For new and for loaded campaigns. The recorder is off by default, and only watches.</summary>
        public override void OnGameInitializationFinished(TaleWorlds.Core.Game game)
        {
            base.OnGameInitializationFinished(game);
            if (game.GameType is TaleWorlds.CampaignSystem.Campaign) Game.Recorder.Attach();
        }
    }
}
