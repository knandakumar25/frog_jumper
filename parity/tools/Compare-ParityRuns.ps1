<#
.SYNOPSIS
Compares two parity recording runs (Axiom Force Unity conversion, Phase 1).

.DESCRIPTION
Runs compare_runs.py once over both run folders: screenshots, per-tick traces and event logs for
every <job>/<size> folder, with the per-job masks and measured limits from parity/jobs/*.json.
Python is not on PATH on this machine, so it runs through
`uv run --system-certs --with pillow --with numpy python`.
Use -IncludeLogs for Godot-vs-Godot repeat runs (log text differs between engines).
-Measure writes the largest differences seen per folder to a JSON file.
Exit status 1 if any folder is outside its limits.

.EXAMPLE
./Compare-ParityRuns.ps1 -Expected ../runs/m1 -Actual ../runs/m2 -IncludeLogs -Measure ../runs/m12.json
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Expected,
    [Parameter(Mandatory)] [string]$Actual,
    [switch]$IncludeLogs,
    [string]$Heatmaps = '',
    [string]$Measure = '',
    [string[]]$RequireJobs = @(),
    [string[]]$RequireSizes = @()
)

$py = @('run', '--quiet', '--system-certs', '--with', 'pillow', '--with', 'numpy', 'python', (Join-Path $PSScriptRoot 'compare_runs.py'),
    '--expected', $Expected, '--actual', $Actual)
if ($IncludeLogs) { $py += '--include-logs' }
if ($Heatmaps) { $py += @('--heatmaps', $Heatmaps) }
if ($Measure) { $py += @('--measure', $Measure) }
foreach ($job in $RequireJobs) { $py += @('--require-job', $job) }
foreach ($size in $RequireSizes) { $py += @('--require-size', $size) }
& uv @py
exit $LASTEXITCODE
