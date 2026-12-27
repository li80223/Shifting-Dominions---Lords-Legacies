using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace OverhaulBattleAI
{
    /// <summary>
    /// Connects to the other modules when the contracts module is there. Everything that needs the contracts library sits in
    /// OverhaulBattleAI.Bridge.dll. The contracts are only ever loaded from their own module: two copies would not see each other.
    /// </summary>
    public static class ContractsLink
    {
        private const string Contracts = "Overhaul.Contracts", BinFolder = @"bin\Win64_Shipping_Client";

        /// <returns>Whether it connected.</returns>
        public static bool Connect(string modulesFolder, bool contractsActive)
        {
            Assembly contracts = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == Contracts);
            if (contracts == null)
            {
                string path = Path.Combine(modulesFolder, "OverhaulContracts", BinFolder, Contracts + ".dll");
                if (!contractsActive || !File.Exists(path)) return false;
                contracts = Assembly.LoadFrom(path);
            }
            string bridge = Path.Combine(modulesFolder, "OverhaulBattleAI", BinFolder, "OverhaulBattleAI.Bridge.dll");
            if (!File.Exists(bridge)) return false;

            Assembly own = typeof(ContractsLink).Assembly;
            // Stays: the bridge's references may only be looked up when it is first used.
            AppDomain.CurrentDomain.AssemblyResolve += (sender, wanted) =>
            {
                string name = new AssemblyName(wanted.Name).Name;
                return name == Contracts ? contracts : name == own.GetName().Name ? own : null;
            };
            Assembly.LoadFrom(bridge).GetType("OverhaulBattleAI.Bridge", true).GetMethod("Connect").Invoke(null, null);
            return true;
        }
    }
}
