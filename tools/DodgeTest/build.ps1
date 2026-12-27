$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE\.nuget\packages" }
$game = if ($env:GameFolder) { $env:GameFolder } else { 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
$dest = "$PSScriptRoot\build\OverhaulDodgeTest"
$bin = "$dest\bin\Win64_Shipping_Client"
foreach ($project in 'tests','src') {
    dotnet restore "$PSScriptRoot\$project" --source $cache -p:NuGetAudit=false --verbosity quiet
    if ($LASTEXITCODE) { throw "Offline restore failed for $project" }
}
dotnet run --project "$PSScriptRoot\tests" -c Release --no-restore
if ($LASTEXITCODE) { throw 'Rules check failed' }
dotnet build "$PSScriptRoot\src" --no-restore -c Release -o $bin --nologo -v q
if ($LASTEXITCODE) { throw 'Build failed' }
Copy-Item -LiteralPath "$PSScriptRoot\SubModule.xml" -Destination $dest
[xml]$xml = Get-Content -Raw "$dest\SubModule.xml"
$entry = $xml.Module.SubModules.SubModule
$dll = Join-Path $bin $entry.DLLName.value
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($dll))
[void][Reflection.Assembly]::LoadFrom("$game\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.dll")
$type = $assembly.GetType($entry.SubModuleClassType.value, $true)
foreach ($dependency in 'System.Numerics.Vectors','TaleWorlds.Library','TaleWorlds.Core','TaleWorlds.DotNet','TaleWorlds.Engine') {
    [void][Reflection.Assembly]::LoadFrom("$game\bin\Win64_Shipping_Client\$dependency.dll")
}
[void][Reflection.Assembly]::LoadFrom("$game\bin\Win64_Shipping_Client\TaleWorlds.InputSystem.dll")
$filterType = $assembly.GetType('OverhaulDodgeTest.JumpFilter',$true)
# A null source makes any accidental read of the blocked input fail immediately.
$filter = $filterType.GetConstructors()[0].Invoke([object[]]::new(1))
$jump = [TaleWorlds.MountAndBlade.CombatHotKeyCategory]::Jump
$space = [TaleWorlds.InputSystem.InputKey]::Space
if ($filter.IsGameKeyPressed($jump) -or $filter.IsGameKeyDown($jump) -or
    $filter.IsGameKeyDownImmediate($jump) -or $filter.IsGameKeyReleased($jump) -or
    $filter.IsKeyPressed($space) -or $filter.IsKeyDown($space) -or $filter.IsKeyReleased($space) -or
    [TaleWorlds.Library.Vec2].GetProperty('LengthSquared').GetValue($filter.GetKeyState($space),$null) -ne 0) { throw 'Jump input leaked' }
Write-Output 'Verified Jump and Space suppression on the mission input interface.'
$view = [Reflection.Assembly]::LoadFrom("$game\Modules\Native\bin\Win64_Shipping_Client\TaleWorlds.MountAndBlade.View.dll")
$controller = $view.GetType('TaleWorlds.MountAndBlade.View.MissionViews.MissionMainAgentController',$true)
if (!$controller.GetProperty('IsDisabled').GetSetMethod() -or !$controller.GetProperty('Input').GetGetMethod()) {
    throw 'Missing controller guard API'
}
Write-Output 'Verified Native controller input and pause API.'
$trial = $assembly.GetType('OverhaulDodgeTest.Trial',$true)
$forced = $trial.GetMethod('ForcedAction',[Reflection.BindingFlags]'Static,NonPublic')
$busy = $trial.GetMethod('Committed',[Reflection.BindingFlags]'Static,NonPublic')
$code = $forced.GetParameters()[0].ParameterType
foreach ($name in 'Other','Idle','Guard','Dash','ReadyMelee','ReleaseMelee','Kick','WeaponBash','EquipUnequip','Fall','Jump','StrikeHeavy') {
    $argsForCheck = @([Enum]::Parse($code,$name))
    $interrupt = $forced.Invoke($null,$argsForCheck)
    $preventStart = $busy.Invoke($null,$argsForCheck) -or $interrupt
    if ($interrupt -ne ($name -in 'Fall','Jump','StrikeHeavy') -or
        $preventStart -ne ($name -notin 'Other','Idle','Guard','Dash')) {
        throw "Unexpected action policy for $name"
    }
}
Write-Output 'Verified action start and interruption rules against installed agent enums.'
if ($type.BaseType.Name -ne 'MBSubModuleBase') { throw 'Wrong entry class' }
if ($assembly.GetReferencedAssemblies().Name -match 'Overhaul|Harmony') { throw 'Unexpected dependency' }
if (!$assembly.GetType('OverhaulDodgeTest.PlayerPose',$true).GetMethod('CheckCoordinates').Invoke($null,@())) {
    throw 'Game matrix conversion or embedded pose check failed'
}
if (!$assembly.GetType('OverhaulDodgeTest.PlayerPose',$true).GetMethod('CheckLegMask').Invoke($null,@())) {
    throw 'Unexpected Blender overlay bones'
}
Write-Output 'Verified Blender writes target only thighs, calves and feet.'
Write-Output 'Verified embedded Blender clip and game matrix conversions.'
$version = 'v' + $assembly.GetName().Version.ToString(3)
if ($xml.Module.Version.value -ne $version) { throw 'Manifest version mismatch' }
foreach ($direction in 'Right','Left','Forward','Back') {
    $action = $assembly.GetType('OverhaulDodgeTest.Tuning').GetField($direction).GetRawConstantValue()
    if (!(Select-String -LiteralPath "$game\Modules\Native\ModuleData\action_sets.xml" -SimpleMatch ('type="' + $action + '"') -Quiet)) { throw "Missing action $action" }
}
Write-Output "Verified manifest, entry point, $version and four Native actions."
if (@(Get-ChildItem $dest -Recurse -File -Force).Count -ne 2) { throw 'Unexpected package contents' }
Compress-Archive -LiteralPath $dest -DestinationPath "$PSScriptRoot\build\OverhaulDodgeTest.zip" -Force
