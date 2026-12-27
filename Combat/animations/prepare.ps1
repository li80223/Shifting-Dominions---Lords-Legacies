# The animation module OverhaulAnimations, in two steps around the work that only the kit's editor can do (README.md). Starts no game and no editor.
#   prepare.ps1            fits the hold to the game's skeleton and puts the module together in Combat\build\animations, without the actions
#   prepare.ps1 -Finish <the module folder the editor published or worked in>   checks that the clips are in it, then adds the actions
param([string]$Finish)
$ErrorActionPreference = 'Stop'
$own = Join-Path $PSScriptRoot 'OverhaulAnimations'
if ($Finish) {
  $packs = @(Get-ChildItem (Join-Path $Finish 'AssetPackages') -Filter *.tpac -Recurse -ErrorAction SilentlyContinue)
  if (!$packs) { throw "No AssetPackages in $Finish. The module isn't published for the client yet." }
  $text = ($packs | ForEach-Object { [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($_.FullName)) }) -join ''
  foreach ($clip in 'ovh_hold_a', 'ovh_hold_b') { if (!$text.Contains($clip)) { throw "$clip isn't in the published files." } }
  New-Item -ItemType Directory -Force (Join-Path $Finish 'ModuleData') | Out-Null
  Copy-Item (Join-Path $own 'ModuleData\*') (Join-Path $Finish 'ModuleData') -Force
  "The clips are there and the actions are added: $Finish"
  exit 0
}
$root = Split-Path (Split-Path $PSScriptRoot)
if (!$env:GameFolder) { $env:GameFolder = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord' }
$skeleton = Join-Path $env:GameFolder 'modding_resources\skeletons\human_skeleton.fbx'
if (!(Test-Path $skeleton)) { throw "The Modding Kit's human_skeleton.fbx isn't in $env:GameFolder." }
$blender = if ($env:Blender) { $env:Blender } else { @(Get-ChildItem (Join-Path $root 'tools\animation\local') -Filter blender.exe -Recurse -ErrorAction SilentlyContinue)[0].FullName }
if (!$blender) { throw 'No Blender. Set $env:Blender to blender.exe, the 4.5.17 that ASSETS.md names.' }
$out = Join-Path (Split-Path $PSScriptRoot) 'build\animations'
& $blender -b --factory-startup --python-exit-code 1 --python (Join-Path $PSScriptRoot 'fit_hold.py') -- $skeleton (Join-Path $root 'Assets\A10-hold') (Join-Path $out 'fitted') | Select-String '^(FITTED|WRISTS|Traceback|\w*Error)'
if ($LASTEXITCODE -ne 0) { throw 'Blender failed.' }
$module = Join-Path $out 'OverhaulAnimations'
New-Item -ItemType Directory -Force (Join-Path $module 'AssetSources\hold'), (Join-Path $module 'Assets') | Out-Null
Copy-Item (Join-Path $own 'SubModule.xml') $module -Force
Copy-Item (Join-Path $out 'fitted\*.fbx') (Join-Path $module 'AssetSources\hold') -Force
Get-ChildItem $module -Recurse -File | ForEach-Object { $_.FullName.Substring($out.Length + 1) }
