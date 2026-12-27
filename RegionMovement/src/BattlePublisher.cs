using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace RegionMovement
{
    /// <summary>
    /// Offers <see cref="BattleBook"/> to other modules through the contracts library, which only the bridge touches.
    /// Runs only with <see cref="PlanSettings.PublishBattles"/> on.
    /// </summary>
    public static class BattlePublisher
    {
        /// <returns>False when switched off, or when the contracts or the bridge aren't there.</returns>
        public static bool Connect(string contractsPath, string bridgePath)
        {
            if (!PlanSettings.Current.PublishBattles || !File.Exists(bridgePath)) return false;
            // Never a copy of our own: two copies of the contracts would not see each other.
            Assembly contracts = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Overhaul.Contracts")
                                 ?? (File.Exists(contractsPath) ? Assembly.LoadFrom(contractsPath) : null);
            if (contracts == null) return false;
            Assembly own = typeof(BattlePublisher).Assembly;
            // Stays on: the bridge's references may only be looked up when it is first used.
            AppDomain.CurrentDomain.AssemblyResolve += (sender, wanted) =>
            {
                string name = new AssemblyName(wanted.Name).Name;
                return name == contracts.GetName().Name ? contracts : name == own.GetName().Name ? own : null;
            };
            Assembly.LoadFrom(bridgePath).GetType("RegionMovement.Bridge.Publisher", true).GetMethod("Start").Invoke(null, null);
            return true;
        }
    }
}
