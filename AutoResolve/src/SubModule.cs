using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulAutoResolve
{
    /// <summary>Says it is there, and starts the watch if it is switched on. It changes nothing: DESIGN.md §12 has the steps.</summary>
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Debug.Print("OverhaulAutoResolve 0.1.0 loaded: simulated battles are unchanged");
        }

        /// <summary>For new and for loaded campaigns. The watch is off by default, and only reads.</summary>
        public override void OnGameInitializationFinished(TaleWorlds.Core.Game game)
        {
            base.OnGameInitializationFinished(game);
            if (game.GameType is TaleWorlds.CampaignSystem.Campaign) Game.BattleWatch.Attach();
        }
    }
}
