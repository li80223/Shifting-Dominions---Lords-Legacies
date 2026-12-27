# Builds the module and its bridge to the contracts into Combat\build. Installs nothing. Needs Contracts\build\Overhaul.Contracts.dll.
$out = Join-Path $PSScriptRoot 'build'
foreach ($project in 'src\OverhaulCombat.csproj', 'bridge\OverhaulCombat.Bridge.csproj') {
  $log = dotnet build (Join-Path $PSScriptRoot $project) -c Release -o $out --nologo -v q
  if ($LASTEXITCODE -ne 0) { $log; exit 1 }
}
Get-ChildItem $out -Filter *.dll | Select-Object Name, Length
