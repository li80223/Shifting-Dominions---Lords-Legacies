param([string]$Game, [string]$Harmony, [switch]$Save)
# Finds this PC's Bannerlord and Harmony folders and checks them. Nothing is installed, downloaded or written to the game.
#   . .\tools\setup.ps1            finds the folders and sets GameFolder and HarmonyBin for this shell only (note the leading dot)
#   .\tools\setup.ps1 -Save        also stores them for your Windows user, so that new shells and agents have them; restart open apps
#   -Game '<path>' -Harmony '<path>'   when they can't be found, or to choose others. Harmony is the folder that holds 0Harmony.dll
$bin = 'bin\Win64_Shipping_Client'
$found = $null; $foundHarmony = $null
$libraries = @()
foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam') {
  $entry = Get-ItemProperty $key -ErrorAction SilentlyContinue
  foreach ($steam in $entry.SteamPath, $entry.InstallPath) {
    if (-not $steam) { continue }
    $libraries += $steam
    $list = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $list) {
      $libraries += [regex]::Matches((Get-Content -Raw -LiteralPath $list), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value -replace '\\\\', '\' }
    }
  }
}
$libraries = @($libraries | ForEach-Object { $_ -replace '/', '\' } | Select-Object -Unique)
$isGame = { param($p) $p -and (Test-Path -LiteralPath (Join-Path $p "$bin\TaleWorlds.Library.dll")) }
$isHarmony = { param($p) $p -and (Test-Path -LiteralPath (Join-Path $p '0Harmony.dll')) }
if ($Game) { $games = @($Game) } else { $games = @($env:GameFolder) + @($libraries | ForEach-Object { Join-Path $_ 'steamapps\common\Mount & Blade II Bannerlord' }) }
foreach ($p in $games) { if (& $isGame $p) { $found = $p.TrimEnd('\'); break } }
if ($Harmony) { $harmonies = @($Harmony) } else {
  $harmonies = @($env:HarmonyBin) + @($libraries | ForEach-Object { Join-Path $_ "steamapps\workshop\content\261550\2859188632\$bin" })
  if ($found) { $harmonies += Join-Path $found "Modules\Bannerlord.Harmony\$bin" }
}
foreach ($p in $harmonies) { if (& $isHarmony $p) { $foundHarmony = $p.TrimEnd('\'); break } }

if ($found) {
  $env:GameFolder = $found
  "OK    game       $found"
  $version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $found 'Modules\Native\SubModule.xml'))).Module.Version.value
  if ($version -like 'v1.5.7*') { "OK    version    $version" } else { "WARN  version    $version; the project is made for v1.5.7" }
  if (Test-Path -LiteralPath (Join-Path $found 'Modules\NavalDLC')) { 'OK    War Sails  installed' } else { 'WARN  War Sails  missing (Modules\NavalDLC): the map and several checks need it' }
} else { "MISS  game       not found. Ask the person where it is, then use -Game '<path>'" }
if ($foundHarmony) { $env:HarmonyBin = $foundHarmony; "OK    Harmony    $foundHarmony" }
else { "MISS  Harmony    not found. Subscribe to Bannerlord.Harmony in the Steam Workshop (item 2859188632), or use -Harmony '<path>'" }
$sdk = @(); if (Get-Command dotnet -ErrorAction SilentlyContinue) { $sdk = @(dotnet --list-sdks | Where-Object { $_ -like "10.*" }) }
if ($sdk.Count) { "OK    .NET SDK   $($sdk[-1].Split(' ')[0])" } else { 'MISS  .NET SDK   version 10 not found' }
if ($Save) {
  if ($found) { [Environment]::SetEnvironmentVariable('GameFolder', $found, 'User') }
  if ($foundHarmony) { [Environment]::SetEnvironmentVariable('HarmonyBin', $foundHarmony, 'User') }
  'Saved for your Windows user. Restart open shells and agent apps.'
}
