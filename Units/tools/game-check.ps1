# Loads the built module against the game's own libraries, in this process only. Nothing is written to the game, and it isn't started.
# Checks that everything the module uses exists, that its models wrap the game's, that its patches close the upgrade buttons, that its save data goes through the game's
# own store, and that IUnits is published with and without the contracts. Exit code: number of failures.
param([string]$Build = (Join-Path $PSScriptRoot '..\build'), [string]$Contracts = (Join-Path $PSScriptRoot '..\..\Contracts\build\Overhaul.Contracts.dll'))
$game = if ($env:GameFolder) { $env:GameFolder } else { 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
$Build = (Resolve-Path $Build).Path
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Reflection;
public static class UnitsResolver {
  public static string[] Dirs;
  public static void Install() { AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
    string n = new AssemblyName(e.Name).Name;
    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == n) return a;
    foreach (string d in Dirs) { string p = Path.Combine(d, n + ".dll"); if (File.Exists(p)) return Assembly.LoadFrom(p); }
    return null; }; }
}
'@
# The module's own folder is left out on purpose: the game wouldn't look there either.
$harmony = if ($env:HarmonyBin) { $env:HarmonyBin } else { Join-Path $game '..\..\workshop\content\261550\2859188632\bin\Win64_Shipping_Client' } # Bannerlord.Harmony
[UnitsResolver]::Dirs = @("$game\bin\Win64_Shipping_Client", (Resolve-Path $harmony).Path)
[UnitsResolver]::Install()
$script:failed = 0
function Check($what, [scriptblock]$test) {
  try { $r = & $test; if ($r -eq $true) { "PASS $what" } else { $script:failed++; "FAIL ${what}: $r" } }
  catch { $script:failed++; $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }; "FAIL ${what}: $e" }
}
$any = [Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'
$mod = [Reflection.Assembly]::LoadFrom("$Build\OverhaulUnits.dll")
$cs = [Reflection.Assembly]::LoadFrom("$game\bin\Win64_Shipping_Client\TaleWorlds.CampaignSystem.dll")

Check 'every type loads without the contracts' {
  $types = $mod.GetTypes()
  if ($mod.GetReferencedAssemblies().Name -contains 'Overhaul.Contracts') { 'the main library mentions the contracts' } else { $types.Count -gt 0 }
}
Check 'every method finds what it uses in the game' {
  $n = 0
  foreach ($t in $mod.GetTypes()) { if ($t.ContainsGenericParameters) { continue }
    foreach ($m in @($t.GetMethods($any)) + @($t.GetConstructors($any))) {
      if ($m.IsAbstract -or $m.ContainsGenericParameters) { continue }
      [Runtime.CompilerServices.RuntimeHelpers]::PrepareMethod($m.MethodHandle); $n++ } }
  Write-Host "     ($n methods)"; $n -gt 100
}
Check 'the models wrap the ones already there' {
  $starter = [Activator]::CreateInstance($cs.GetType('TaleWorlds.CampaignSystem.CampaignGameStarter'), @($null, $null))
  $add = $starter.GetType().GetMethods() | Where-Object { $_.Name -eq 'AddModel' -and $_.IsGenericMethod }
  foreach ($pair in @(@('CompanionHiringPriceCalculationModel', 'FollowerPriceModel'), @('PartyTroopUpgradeModel', 'UpgradeModel'), @('ClanTierModel', 'FollowerLimitModel'))) {
    $kind = $cs.GetType("TaleWorlds.CampaignSystem.ComponentInterfaces.$($pair[0])")
    # Without its constructor, which needs a running game.
    $base = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($cs.GetType("TaleWorlds.CampaignSystem.GameComponents.Default$($pair[0])"))
    [void]$add.MakeGenericMethod($kind).Invoke($starter, @($base))
    $ours = [Activator]::CreateInstance($mod.GetType("OverhaulUnits.$($pair[1])"))
    [void]$add.MakeGenericMethod($kind).Invoke($starter, @($ours))
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Instance'
    if (-not [object]::ReferenceEquals($ours.GetType().GetProperty('BaseModel', $flags).GetValue($ours), $base)) { return "$($pair[1]) has no base" }
  }
  if ($ours.MaxClanTier -ne $base.MaxClanTier) { return 'clan tiers are not passed on' }
  $true
}
# These objects are made without their constructors, which need a running game.
function Blank($type) { ,[Runtime.Serialization.FormatterServices]::GetUninitializedObject($cs.GetType($type)) }
$promoting = $mod.GetType('OverhaulUnits.UnitsNow').GetProperty('Promoting', $any)
Check 'the upgrade buttons are closed while units promote, and only then' {
  $h = [Activator]::CreateInstance([Reflection.Assembly]::LoadFrom((Join-Path (Resolve-Path $harmony).Path '0Harmony.dll')).GetType('HarmonyLib.Harmony'), @('OverhaulUnits.check'))
  [void]$mod.GetType('OverhaulUnits.UpgradeButtons').GetMethod('Apply').Invoke($null, @($h))
  $patched = @($h.GetPatchedMethods() | ForEach-Object { $_.Name } | Sort-Object)
  if (($patched -join ',') -ne 'Initialize,ValidateCommand') { return "patched: $patched" }
  $logic = Blank 'TaleWorlds.CampaignSystem.Party.PartyScreenLogic'
  $type = $cs.GetType('TaleWorlds.CampaignSystem.Party.PartyScreenLogic+PartyCommand')
  $command = [Activator]::CreateInstance($type)
  $type.GetProperty('Code').SetValue($command, [Enum]::Parse($cs.GetType('TaleWorlds.CampaignSystem.Party.PartyScreenLogic+PartyCommandCode'), 'UpgradeTroop'))
  $ask = { $logic.GetType().GetMethod('ValidateCommand').Invoke($logic, @($command)) }
  $promoting.SetValue($null, $true)
  try { if ((& $ask) -ne $false) { return 'an upgrade was allowed' } } finally { $promoting.SetValue($null, $false) }
  # Without us the game's own code runs, and stumbles over the empty screen.
  $own = $false; try { [void](& $ask) } catch { $own = $true }
  if (-not $own) { return "the game's own check didn't run" }
  $true
}
Check "a promotion in the game's own roster keeps every man and every wound" {
  $roster = $cs.GetType('TaleWorlds.CampaignSystem.Roster.TroopRoster').GetMethod('CreateDummyTroopRoster').Invoke($null, @())
  $a = Blank 'TaleWorlds.CampaignSystem.CharacterObject'; $b = Blank 'TaleWorlds.CampaignSystem.CharacterObject'
  [void]$roster.AddToCounts($a, 30, $false, 7); $roster.SetElementXp(0, 5000)
  $move = $mod.GetType('OverhaulUnits.Promotions').GetMethod('Move')
  [void]$move.Invoke($null, @($roster, $a, $b, 4, 0, 300))
  if ($roster.GetTroopCount($a) -ne 26 -or $roster.GetTroopCount($b) -ne 4 -or $roster.TotalWoundedRegulars -ne 7 -or $roster.GetElementXp(0) -ne 3800) { return 'some men: wrong counts' }
  [void]$move.Invoke($null, @($roster, $a, $b, 26, 7, 300))
  if ($roster.GetTroopCount($a) -ne 0 -or $roster.GetTroopCount($b) -ne 30 -or $roster.TotalRegulars -ne 30 -or $roster.TotalWoundedRegulars -ne 7 -or $roster.Count -ne 1) { return 'a whole unit: wrong counts' }
  $true
}
Check "units go through the game's own save records" {
  $behavior = [Activator]::CreateInstance($mod.GetType('OverhaulUnits.OverhaulUnitsBehavior'))
  $lines = New-Object 'System.Collections.Generic.List[string]'
  $lines.Add("OverhaulUnits`t1`t8"); $lines.Add("7`tplayer_party`tempire`timperial_recruit`t12`t3`t30`t0.25`t1`t2`t84.5`t1st Company`timperial_infantryman`t1")
  [void][OverhaulUnits.UnitSave]::Read($behavior.Tracker.Store, $lines)
  $type = $cs.GetType('TaleWorlds.CampaignSystem.CampaignBehaviorDataStore')
  $flags = [Reflection.BindingFlags]'Public,NonPublic,Instance'
  $store = [Activator]::CreateInstance($type, $true)
  [void]$type.GetMethod('SaveBehaviorData', $flags).Invoke($store, @($behavior))
  # A record that comes back from a file is in loading mode.
  foreach ($record in $type.GetField('_behaviorDict', $flags).GetValue($store).Values) { $record.GetType().GetField('_isSaving', $flags).SetValue($record, $false) }
  $fresh = [Activator]::CreateInstance($mod.GetType('OverhaulUnits.OverhaulUnitsBehavior'))
  [void]$type.GetMethod('LoadBehaviorData', $flags).Invoke($store, @($fresh))
  $u = $fresh.Tracker.Store.InParty('player_party')
  if ($u.Length -ne 1 -or $u[0].Men -ne 12 -or $u[0].Name -ne '1st Company' -or $u[0].Path -ne 'imperial_infantryman' -or -not $u[0].Blooded) { return 'the units did not come back' }
  $empty = [Activator]::CreateInstance($mod.GetType('OverhaulUnits.OverhaulUnitsBehavior'))
  [void]$type.GetMethod('LoadBehaviorData', $flags).Invoke([Activator]::CreateInstance($type, $true), @($empty))
  $empty.Tracker.Store.InParty('player_party').Length -eq 0
}
$publish = $mod.GetType('OverhaulUnits.SubModule').GetMethod('Publish')
Check 'without the contracts, nothing is published and nothing breaks' { $publish.Invoke($null, @("$Build\none.dll", "$Build\OverhaulUnits.Bridge.dll")) -eq $false }
Check 'with the contracts, IUnits is published' {
  if (-not $publish.Invoke($null, @((Resolve-Path $Contracts).Path, "$Build\OverhaulUnits.Bridge.dll"))) { return 'not published' }
  $c = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'Overhaul.Contracts' }
  if (@($c).Count -ne 1) { return 'the contracts are loaded more than once' }
  $args2 = @($null)
  $found = $c.GetType('Overhaul.Contracts.Services').GetMethod('TryGet').MakeGenericMethod($c.GetType('Overhaul.Contracts.IUnits')).Invoke($null, $args2)
  if (-not $found) { return 'not registered' }
  $behavior = [Activator]::CreateInstance($mod.GetType('OverhaulUnits.OverhaulUnitsBehavior'))
  $lines = New-Object 'System.Collections.Generic.List[string]'
  $lines.Add("7`tplayer_party`tempire`timperial_recruit`t12`t3`t30`t0.25`t1`t2`t84.5`t1st Company")
  [void][OverhaulUnits.UnitSave]::Read($behavior.Tracker.Store, $lines)
  $iunits = $c.GetType('Overhaul.Contracts.IUnits'); $info = $c.GetType('Overhaul.Contracts.IUnitInfo')
  $before = $iunits.GetMethod('InParty').Invoke($args2[0], @('player_party'))
  $mod.GetType('OverhaulUnits.UnitsNow').GetProperty('Tracker', $any).SetValue($null, $behavior.Tracker)
  $now = $iunits.GetMethod('InParty').Invoke($args2[0], @('player_party'))
  [void]$behavior.Tracker.Roll.Place(3, 'player_party', 'imperial_recruit')
  $soldier = $iunits.GetMethod('OfAgent').Invoke($args2[0], @(3))
  if (@($before).Count -ne 0) { return 'units without a campaign' }
  if (@($now).Count -ne 1 -or $info.GetProperty('Men').GetValue(@($now)[0]) -ne 12) { return 'wrong units' }
  $info.GetProperty('Id').GetValue($soldier) -eq 'u7'
}
Check 'with the contracts, IUnitChanges tells of splits, past a listener that fails' {
  $c = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'Overhaul.Contracts' }
  $type = $c.GetType('Overhaul.Contracts.IUnitChanges')
  $found = @($null)
  if (-not $c.GetType('Overhaul.Contracts.Services').GetMethod('TryGet').MakeGenericMethod($type).Invoke($null, $found)) { return 'not registered' }
  $script:told = @()
  $type.GetEvent('MenMoved').AddEventHandler($found[0], [Action[string,string,int]] { throw 'a listener that fails' })
  $type.GetEvent('MenMoved').AddEventHandler($found[0], [Action[string,string,int]] { param($from, $to, $men) $script:told += "$from $to $men" })
  $store = $mod.GetType('OverhaulUnits.UnitsNow').GetProperty('Tracker', $any).GetValue($null).Store
  [void]$store.Split(7, 10, 1)
  if (($script:told -join ';') -ne 'u7 u8 10') { return "told: $($script:told -join ';')" }
  $ask = $type.GetMethod('TryGetWounded')
  $old = @('u7', 0); $new = @('u8', 0); $none = @('u99', 0); $odd = @('7', 0)
  $known = $ask.Invoke($found[0], $old) -and $ask.Invoke($found[0], $new)
  if (-not $known -or $old[1] + $new[1] -ne 3) { return "wounded: $($old[1]) and $($new[1])" }
  -not $ask.Invoke($found[0], $none) -and -not $ask.Invoke($found[0], $odd)
}
"$script:failed failed"
exit $script:failed
