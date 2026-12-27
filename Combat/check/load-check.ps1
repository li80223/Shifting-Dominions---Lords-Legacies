# Connects the module to the contracts the way the game would: from a Modules folder, on .NET Framework (Windows PowerShell 5.1),
# which the game runs on too. Works on copies in a temporary folder; nothing touches the game. Run build.ps1 first.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$game = if ($env:GameFolder) { $env:GameFolder } else { 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
# The libraries stay locked until this process ends, so each run removes the copies of earlier runs.
Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'combat-load-check-*' | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
[string]$modules = [IO.Path]::Combine([IO.Path]::GetTempPath(), "combat-load-check-$PID")
$bin = 'bin\Win64_Shipping_Client'
function Copy-Module($id, $files) {
  $folder = New-Item -ItemType Directory -Force (Join-Path $modules "$id\$bin")
  foreach ($file in $files) { Copy-Item (Join-Path $root $file) $folder.FullName }
}
Copy-Module 'OverhaulContracts' @('Contracts\build\Overhaul.Contracts.dll')
Copy-Module 'OverhaulCombat' @('Combat\build\OverhaulCombat.dll', 'Combat\build\OverhaulCombat.Bridge.dll')
$failed = 0
function Test-That($what, $ok) { if ($ok) { "PASS $what" } else { $script:failed++; "FAIL $what" } }

Test-That 'runs on .NET Framework' ($PSVersionTable.PSEdition -eq 'Desktop')
[void][Reflection.Assembly]::LoadFrom("$game\bin\Win64_Shipping_Client\TaleWorlds.Library.dll")
$combat = [Reflection.Assembly]::LoadFrom("$modules\OverhaulCombat\$bin\OverhaulCombat.dll")
$link = $combat.GetType('OverhaulCombat.ContractsLink').GetMethod('Connect')
# Only Harmony and Combat are installed: our folder holds the bridge, but there are no contracts anywhere.
[string]$alone = [IO.Path]::Combine($modules, 'alone')
$folder = New-Item -ItemType Directory -Force (Join-Path $alone "OverhaulCombat\$bin")
Copy-Item "$modules\OverhaulCombat\$bin\*.dll" $folder.FullName
Test-That 'only Combat installed: starts without a connection and without an error' ((-not $link.Invoke($null, [object[]]@($alone, $false))) -and (-not $link.Invoke($null, [object[]]@($alone, $true))))
Test-That 'only Combat installed: the bridge is never loaded' (@([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -like '*Bridge*' -or $_.GetName().Name -eq 'Overhaul.Contracts' }).Count -eq 0)
Test-That 'contracts module switched off: not connected' (-not $link.Invoke($null, [object[]]@($modules, $false)))
Test-That 'contracts module on: connected' ($link.Invoke($null, [object[]]@($modules, $true)))
$contracts = @([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'Overhaul.Contracts' })
Test-That 'one copy of the contracts, from their own module' ($contracts.Count -eq 1 -and $contracts[0].Location -like '*\OverhaulContracts\*')
Test-That 'one copy of the combat library' (@([AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'OverhaulCombat' }).Count -eq 1)
foreach ($name in 'IHitDefence', 'ICombatPace') {
  $service = @($null)
  $get = $contracts[0].GetType('Overhaul.Contracts.Services').GetMethod('TryGet').MakeGenericMethod($contracts[0].GetType("Overhaul.Contracts.$name"))
  Test-That "$name is offered" ($get.Invoke($null, $service) -and $service[0].GetType().Assembly.GetName().Name -eq 'OverhaulCombat.Bridge')
}
"Copies left in $modules"
exit $failed
