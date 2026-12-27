# Loads the built library against the game's own ones, in this process only, and prepares every method, so that a missing
# or changed game member shows up. Starts nothing and writes nothing. Run in its own process: powershell -File ...
$game = if ($env:GameFolder) { $env:GameFolder } else { 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Reflection; using System.Runtime.CompilerServices;
public static class LoadCheck {
  public static int Run(string dll, string bin) {
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string p = Path.Combine(bin, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(p) ? Assembly.LoadFrom(p) : null; };
    int ok = 0, bad = 0;
    foreach (Type t in Assembly.LoadFrom(dll).GetTypes()) {
      const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
      foreach (MethodBase m in t.GetMembers(all).OfTypeMethod()) {
        if (m.IsAbstract || m.ContainsGenericParameters || t.ContainsGenericParameters) continue;
        try { RuntimeHelpers.PrepareMethod(m.MethodHandle); ok++; } catch (Exception x) { bad++; Console.WriteLine("FAIL  " + t.FullName + "." + m.Name + ": " + x.Message); }
      } }
    Console.WriteLine(ok + " methods prepared, " + bad + " failed");
    return bad;
  }
  static System.Collections.Generic.IEnumerable<MethodBase> OfTypeMethod(this MemberInfo[] members) { foreach (MemberInfo m in members) if (m is MethodBase) yield return (MethodBase)m; }
}
'@
exit [LoadCheck]::Run((Resolve-Path (Join-Path $PSScriptRoot 'build\OverhaulCampaignManager.dll')).Path, "$game\bin\Win64_Shipping_Client")
