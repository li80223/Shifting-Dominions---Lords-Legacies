using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace OverhaulTechnology
{
    /// <summary>Skeleton: says it is there and does nothing else. No models, patches, campaign behaviours, contracts or save data.</summary>
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Debug.Print("OverhaulTechnology v0.0.1 loaded (skeleton: it changes nothing in the game).");
        }
    }
}
