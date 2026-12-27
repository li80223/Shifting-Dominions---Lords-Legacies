# Builds the module and its contracts library into Skills\build. Build Contracts first. Installs nothing.
$out = Join-Path $PSScriptRoot 'build'
foreach ($project in 'src\OverhaulSkills.csproj', 'bridge\OverhaulSkills.Contracts.csproj') {
  $log = dotnet build (Join-Path $PSScriptRoot $project) -c Release -o $out --nologo -v q
  if ($LASTEXITCODE -ne 0) { $log; exit 1 }
}
Get-ChildItem $out -Filter *.dll | Select-Object Name, Length
