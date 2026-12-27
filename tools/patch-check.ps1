param([string]$ModDll, [string]$Steps, [string]$ExtraDirs = "")
# Applies a mod's Harmony patches to the game's own libraries in this process only. Nothing is written to the game.
# -Steps: comma-separated Type.Method, each a public static method taking a Harmony, e.g. "RegionMovement.MovementPatches.Apply,RegionMovement.AiAwareness.Apply"
# -ExtraDirs: semicolon-separated folders with other libraries the mod needs, e.g. the contracts build folder
# Paths may be relative to the folder you run this from.
$ModDll = (Resolve-Path -LiteralPath $ModDll -ErrorAction Stop).Path
$ExtraDirs = ($ExtraDirs -split ";" | Where-Object { $_ } | ForEach-Object { (Resolve-Path -LiteralPath $_ -ErrorAction Stop).Path }) -join ";"
# Game installed elsewhere: set $env:GameFolder first, and $env:HarmonyBin if Harmony isn't in the same Steam library.
$game = if ($env:GameFolder) { $env:GameFolder } else { 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
$steamApps = Split-Path (Split-Path $game)
$harmonyBin = if ($env:HarmonyBin) { $env:HarmonyBin } else { "$steamApps\workshop\content\261550\2859188632\bin\Win64_Shipping_Client" }
$dirs = @(
  "$game\bin\Win64_Shipping_Client",
  "$game\Modules\NavalDLC\bin\Win64_Shipping_Client",
  "$game\Modules\SandBox\bin\Win64_Shipping_Client",
  "$game\Modules\SandBoxCore\bin\Win64_Shipping_Client",
  $harmonyBin,
  "$game\Modules\Native\bin\Win64_Shipping_Client"
)
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Reflection;
public static class Resolver {
  public static string[] Dirs;
  public static void Install() { AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
    string n = new AssemblyName(e.Name).Name;
    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == n) return a;
    foreach (string d in Dirs) { string p = Path.Combine(d, n + ".dll"); if (File.Exists(p)) return Assembly.LoadFrom(p); }
    return null; }; }
}
'@
[Resolver]::Dirs = @($dirs) + @($ExtraDirs -split ";" | Where-Object { $_ })
[Resolver]::Install()
Set-Location "$game\bin\Win64_Shipping_Client"
$harmonyDll = [Reflection.Assembly]::LoadFrom("$($dirs[4])\0Harmony.dll")
[void][Reflection.Assembly]::LoadFrom("$($dirs[1])\NavalDLC.dll")
# Mods look up some campaign types by name, so this library must be loaded before they do.
[void][Reflection.Assembly]::LoadFrom("$($dirs[2])\SandBox.dll")
$mod = [Reflection.Assembly]::LoadFrom($ModDll)
$h = [Activator]::CreateInstance($harmonyDll.GetType('HarmonyLib.Harmony'), @('RegionMovement.check'))
$failed = 0
foreach ($s in ($Steps -split ",")) { $i = $s.Trim().LastIndexOf("."); $step = @($s.Trim().Substring(0, $i), $s.Trim().Substring($i + 1))
  try { [void]$mod.GetType($step[0]).GetMethod($step[1]).Invoke($null, @($h)); "OK   $($step[0]).$($step[1])" }
  catch { $failed++; "FAIL $($step[0]).$($step[1])"; $_.Exception.InnerException.ToString() }
}
"Patched methods:"
foreach ($m in $h.GetPatchedMethods()) { "  $($m.DeclaringType.Name).$($m.Name)($(($m.GetParameters() | ForEach-Object { $_.ParameterType.Name }) -join ', '))" }
exit $failed
