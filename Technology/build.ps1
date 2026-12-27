# Builds the module into Technology\build. Installs nothing.
$out = Join-Path $PSScriptRoot 'build'
$log = dotnet build (Join-Path $PSScriptRoot 'src\OverhaulTechnology.csproj') -c Release -o $out --nologo -v q
if ($LASTEXITCODE -ne 0) { $log; exit 1 }
Get-ChildItem $out -Filter *.dll | Select-Object Name, Length
