param(
    [Parameter(Mandatory)] [string]$AssignList,   # db_list output of the painter's "assign" collection (one JSON object per line)
    [Parameter(Mandatory)] [string]$TerrList,     # db_list output of the painter's "terr" collection
    [Parameter(Mandatory)] [string]$MapJson,      # the painter's map.json (settlements and ports)
    [Parameter(Mandatory)] [string]$Out           # RegionMovement\ModuleData\regions.json
)
# Turns the region painter's saved data into the file the RegionMovement mod loads.
# Region and territory ids are stored per navmesh face; the faces are numbered as in navmesh.bin and in the game.
$ErrorActionPreference = 'Stop'
$Chunk = 1000

function Read-Chunks([string]$path, [int]$faces) {
    $a = New-Object int[] $faces
    $seen = 0
    foreach ($line in [System.IO.File]::ReadAllLines($path)) {
        $i = $line.IndexOf('{'); if ($i -lt 0) { continue }
        try { $o = $line.Substring($i) | ConvertFrom-Json } catch { continue }
        if (-not ($o.id -match '^c(\d+)$')) { continue }
        $c = [int]$Matches[1]; $f = @($o.data.f)
        for ($k = 0; $k -lt $f.Count -and $c * $Chunk + $k -lt $faces; $k++) { $a[$c * $Chunk + $k] = [int]$f[$k] }
        $seen++
    }
    if ($seen -ne [math]::Ceiling($faces / $Chunk)) { throw "Expected $([math]::Ceiling($faces / $Chunk)) chunks in $path, found $seen" }
    return ,$a
}

$map = Get-Content -Raw $MapJson | ConvertFrom-Json
$faces = @($map.ft).Count
$region = Read-Chunks $AssignList $faces
$territory = Read-Chunks $TerrList $faces

# Territory seats in id order: towns and castles first (file order), then villages (file order). Same rule as the painter.
$st = @($map.st)
$seats = @($st | Where-Object { $_[3] -ne 'v' }) + @($st | Where-Object { $_[3] -eq 'v' })
$q = { param($s) '"' + ($s -replace '\\', '' -replace '"', '') + '"' }
$inv = [Globalization.CultureInfo]::InvariantCulture
$seatJson = ($seats | ForEach-Object {
    $p = if ($_.Count -ge 6) { ',' + ([double]$_[4]).ToString($inv) + ',' + ([double]$_[5]).ToString($inv) } else { '' }
    '[' + (& $q $_[0]) + ',"' + $_[3] + '",' + ([double]$_[1]).ToString($inv) + ',' + ([double]$_[2]).ToString($inv) + $p + ']'
}) -join ','

$json = '{"version":1,"faces":' + $faces + ',"region":[' + ($region -join ',') + '],"territory":[' + ($territory -join ',') +
        '],"seats":[' + $seatJson + ']}'
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
[System.IO.File]::WriteAllText($Out, $json)
$regions = ($region | Where-Object { $_ -gt 0 } | Sort-Object -Unique).Count
"faces $faces, regions $regions, unassigned $(@($region | Where-Object { $_ -eq 0 }).Count), seats $($seats.Count), bytes $((Get-Item $Out).Length)"
