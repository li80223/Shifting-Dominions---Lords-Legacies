# Makes the module in TroopArmour\build\OverhaulTroopArmour from plan.json and this PC's game files, and checks it. Installs nothing.
# -All also tries both Cataphract variants and each part alone.
param([switch]$All)
$extra = @(); if ($All) { $extra += '--check-all' }
dotnet run --project (Join-Path $PSScriptRoot 'make') -c Release -- $PSScriptRoot @extra
exit $LASTEXITCODE
