# Builds the module and its contracts library into BattleAI\build. Build Contracts first. Installs nothing. Needs the game's own libraries.
$out = Join-Path $PSScriptRoot 'build'
foreach ($project in 'src\OverhaulBattleAI.csproj', 'bridge\OverhaulBattleAI.Bridge.csproj') {
  $log = dotnet build (Join-Path $PSScriptRoot $project) -c Release -o $out --nologo -v q
  if ($LASTEXITCODE -ne 0) { $log; exit 1 }
}
Get-ChildItem $out -Filter *.dll | Select-Object Name, Length
