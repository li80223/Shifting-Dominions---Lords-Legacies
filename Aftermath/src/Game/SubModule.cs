using OverhaulAftermath.Rules;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulAftermath
{
    /// <summary>Says that it loaded and changes nothing. With Choices.LogHealing it also writes the healing log.</summary>
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Debug.Print("OverhaulAftermath 0.0.2 loaded (changes nothing; healing log " + (Choices.Now.LogHealing ? "on)" : "off)"));
        }

        protected override void OnGameStart(Game game, IGameStarter starter)
        {
            base.OnGameStart(game, starter);
            if (Choices.Now.LogHealing && game.GameType is Campaign && starter is CampaignGameStarter campaign) campaign.AddBehavior(new HealingLogBehavior());
        }
    }
}
