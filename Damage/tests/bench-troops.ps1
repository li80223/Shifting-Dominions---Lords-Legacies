$ErrorActionPreference = 'Stop'
$rules = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src\Rules') -Filter '*.cs' | ForEach-Object FullName
Add-Type -Path ($rules + (Join-Path $PSScriptRoot 'TroopBenchmark.cs')) -ErrorAction Stop
[TroopBenchmark]::Run()
