param([switch]$Benchmark)
$ErrorActionPreference = 'Stop'
$src = Join-Path (Split-Path $PSScriptRoot) 'src'
$files = @('NavMeshFile.cs', 'RegionMap.cs', 'RegionRoute.cs', 'RegionMover.cs') | ForEach-Object { Join-Path $src $_ }
$sources = @($files | ForEach-Object { Get-Content -LiteralPath $_ -Raw }) + @(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'DetourReuse.cs') -Raw)
$usings = @($sources | ForEach-Object { [regex]::Matches($_, '(?m)^using [^;]+;') | ForEach-Object Value } | Sort-Object -Unique)
$code = "#define DETOUR_STANDALONE`n" + ($usings -join "`n") + "`n" + (($sources | ForEach-Object { [regex]::Replace($_, '(?m)^using [^;]+;\r?\n', '') }) -join "`n")
Add-Type -TypeDefinition $code -Language CSharp
if ($Benchmark) { [RegionMovement.DetourReuseCheck]::Benchmark() }
else { [RegionMovement.DetourReuseCheck]::Run() }
