using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>The built Battle AI beside us: it connects, and sees a man who lies on the ground through our contract.</summary>
static class RealBattleAI
{
    static Delegate _down;

    public static void Run(string folder)
    {
        if (folder == null) return;
        Assembly module = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulBattleAI.dll")); string wrong = "";
        try { AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "OverhaulBattleAI.Bridge.dll")).GetType("OverhaulBattleAI.Bridge", true).GetMethod("Connect").Invoke(null, null); }
        catch (Exception e) { wrong = ": " + (e.InnerException ?? e).Message; }
        _down = module.GetType("OverhaulBattleAI.Combat", true).GetField("Down", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as Delegate;
        Checks.Check(wrong == "" && _down != null, $"Battle AI {module.GetName().Version} connects beside us" + wrong);
    }

    /// <summary>True without it, too.</summary>
    public static bool Sees(int agent) => _down == null || _down.DynamicInvoke(agent) != null;
}
