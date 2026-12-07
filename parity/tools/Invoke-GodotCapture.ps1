<#
.SYNOPSIS
Records parity goldens from the Godot reference game (Axiom Force Unity conversion, Phase 1).

.DESCRIPTION
For each job file and resolution, runs the Godot game once with the parity recorder and stores
trace.jsonl, events.jsonl, frames/*.png and meta.json under
<OutRoot>/<job id>/<width>x<height>/.

The recorder is copied into the reference project only for the duration of the run:
  frog_jumper/tools/parity/   ParityRecorder.gd, ParityStage.gd, ParityBlank.tscn
  frog_jumper/tools/parity/tests/   the Phase 5 test scenes from parity/godot/tests (when that folder exists)
  frog_jumper/override.cfg    adds the autoload and a separate user data folder
Both are removed in a finally block, even when a run fails or is interrupted with Ctrl+C.
The script refuses to start if either path already exists and was not left by this script
(marker file tools/parity/.parity-owned), so it never overwrites the owner's files.

Godot runs in Movie Maker mode (--write-movie, 60 fps) so every frame advances exactly 1/60 s
and audio is mixed in step with the frames; the movie file is written to %TEMP% and deleted.

.PARAMETER Jobs
Job ids (file names in parity/jobs without .json) or "all".

.PARAMETER Resolutions
Window sizes to record, as WxH. Defaults to the three sizes in docs/PARITY_HARNESS.md.

.PARAMETER OutRoot
Output folder. Defaults to parity/goldens/godot.

.PARAMETER TimeoutSeconds
Per-run limit; a run that does not quit in time is killed and reported as failed.

.EXAMPLE
./Invoke-GodotCapture.ps1 -Jobs main_menu -Resolutions 1920x1080
#>
[CmdletBinding()]
param(
    [string[]]$Jobs = @('all'),
    [string[]]$Resolutions = @('1920x1080', '2400x1080', '1600x1200'),
    [string]$OutRoot = '',
    [int]$TimeoutSeconds = 0,
    # Keep folders that already hold a successful recording (resume an interrupted pass).
    [switch]$SkipExisting,
    [string]$GodotExe = 'C:\Users\karthiknk21\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe',
    # The Godot reference copy inside axiom_force_unity (recording also needs the Godot app and a built, imported project).
    [string]$Reference = (Join-Path $PSScriptRoot '..\..\reference\godot')
)

$ErrorActionPreference = 'Stop'
$parity = Split-Path $PSScriptRoot -Parent
if (-not $OutRoot) { $OutRoot = Join-Path $parity 'goldens\godot' }
# Godot changes into the project folder when it starts, so a relative output path would be
# resolved there and the recording would be written inside the reference project. Make every
# path absolute, relative to the caller's current folder, before Godot sees it.
if (-not [IO.Path]::IsPathRooted($OutRoot)) { $OutRoot = Join-Path (Get-Location).Path $OutRoot }
$OutRoot = [IO.Path]::GetFullPath($OutRoot)
$Reference = [IO.Path]::GetFullPath($Reference)
$recorderSrc = Join-Path $parity 'godot\recorder'
$jobDir = Join-Path $parity 'jobs'
$installDir = Join-Path $Reference 'tools\parity'
$overrideCfg = Join-Path $Reference 'override.cfg'
$marker = Join-Path $installDir '.parity-owned'

if (-not (Test-Path $GodotExe)) { throw "Godot not found: $GodotExe" }
if (-not (Test-Path (Join-Path $Reference 'project.godot'))) { throw "Not a Godot project: $Reference" }

# Resolve the job list.
if ($Jobs.Count -eq 1 -and $Jobs[0] -eq 'all') {
    $jobFiles = Get-ChildItem $jobDir -Filter *.json | Sort-Object Name
} else {
    $jobFiles = foreach ($j in $Jobs) {
        $p = Join-Path $jobDir "$j.json"
        if (-not (Test-Path $p)) { throw "No job file: $p" }
        Get-Item $p
    }
}

# Refuse to touch files the script does not own.
if ((Test-Path $installDir) -and -not (Test-Path $marker)) { throw "$installDir exists and is not owned by the parity recorder; refusing to overwrite." }
if ((Test-Path $overrideCfg) -and -not (Test-Path $marker)) { throw "$overrideCfg exists and is not owned by the parity recorder; refusing to overwrite." }

# Deletes a Movie Maker side-effect file. Godot can hold it open for a moment after exiting, so
# this retries for up to 10 s and never fails the recording; leftovers are swept at the end.
function Remove-Movie([string]$path) {
    for ($i = 0; $i -lt 20 -and (Test-Path $path); $i++) {
        try { Remove-Item $path -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 500 }
    }
}

$results = New-Object System.Collections.Generic.List[object]
try {
    # Install the recorder.
    New-Item -ItemType Directory $installDir -Force | Out-Null
    Set-Content $marker 'Temporary parity recorder files; removed by Invoke-GodotCapture.ps1.'
    Copy-Item (Join-Path $recorderSrc 'ParityRecorder.gd'), (Join-Path $recorderSrc 'ParityStage.gd'), (Join-Path $recorderSrc 'ParityBlank.tscn') $installDir -Force
    Copy-Item (Join-Path $recorderSrc 'override.cfg.template') $overrideCfg -Force
    # Phase 5 test scenes (res://tools/parity/tests/...). They sit inside $installDir, so the
    # finally block below removes them with the recorder.
    $testsSrc = Join-Path $parity 'godot\tests'
    if (Test-Path $testsSrc) {
        $testsDst = Join-Path $installDir 'tests'
        New-Item -ItemType Directory $testsDst -Force | Out-Null
        Copy-Item (Join-Path $testsSrc '*') $testsDst -Recurse -Force
    }

    foreach ($jf in $jobFiles) {
        $job = Get-Content $jf.FullName -Raw | ConvertFrom-Json
        $sizes = if ($job.resolutions) { @($job.resolutions) } else { $Resolutions }
        foreach ($res in $sizes) {
            if ($Resolutions -notcontains $res) { continue }
            $out = Join-Path $OutRoot "$($job.id)\$res"
            if ($SkipExisting -and (Test-Path "$out\meta.json") -and ((Get-Content "$out\meta.json" -Raw | ConvertFrom-Json).result -eq 'ok')) {
                Write-Host ("{0,-34} {1,-10} skipped (already recorded)" -f $job.id, $res)
                continue
            }
            if (Test-Path $out) { Remove-Item $out -Recurse -Force }
            New-Item -ItemType Directory $out -Force | Out-Null
            $frames = if ($job.frames_by_size -and $job.frames_by_size.$res) { [int]$job.frames_by_size.$res } else { [int]$job.frames }
            $limit = if ($TimeoutSeconds -gt 0) { $TimeoutSeconds } else { [int]([math]::Ceiling($frames / 60.0)) + 90 }
            # Movie Maker mode makes Godot mix audio frame by frame instead of in real time, so
            # anything that waits for a sound or voice line to finish lands on the same frame in
            # every run (with --fixed-fps alone, audio still played at wall-clock speed). The movie
            # file itself is not needed and is deleted after the run.
            $movie = Join-Path $env:TEMP "axiom_parity_movie_${PID}_$($job.id)_$res.avi"
            $argList = @(
                '--path', "`"$Reference`"",
                '--write-movie', "`"$movie`"",
                '--fixed-fps', '60',
                '--resolution', $res,
                '--position', '0,0',
                'res://tools/parity/ParityBlank.tscn',
                '--',
                "`"--parity-job=$($jf.FullName)`"",
                "`"--parity-out=$out`"",
                "--parity-size=$res"
            )
            $log = Join-Path $out 'godot.log'
            $sw = [Diagnostics.Stopwatch]::StartNew()
            $proc = Start-Process -FilePath $GodotExe -ArgumentList $argList -PassThru -NoNewWindow `
                -RedirectStandardOutput $log -RedirectStandardError "$log.err"
            if (-not $proc.WaitForExit($limit * 1000)) {
                $proc.Kill($true)
                $status = "timeout after ${limit}s"
            } else {
                $meta = Join-Path $out 'meta.json'
                $status = if (Test-Path $meta) { (Get-Content $meta -Raw | ConvertFrom-Json).result } else { "no meta (exit $($proc.ExitCode))" }
            }
            Remove-Movie $movie
            $results.Add([pscustomobject]@{ Job = $job.id; Size = $res; Result = $status; Seconds = [int]$sw.Elapsed.TotalSeconds })
            Write-Host ("{0,-34} {1,-10} {2} ({3}s)" -f $job.id, $res, $status, [int]$sw.Elapsed.TotalSeconds)
        }
    }
}
finally {
    # Always restore the reference project.
    if (Test-Path $overrideCfg) { Remove-Item $overrideCfg -Force }
    if (Test-Path $installDir) { Remove-Item $installDir -Recurse -Force }
    # Sweep any movie files that were still locked when their run ended.
    Get-ChildItem $env:TEMP -Filter "axiom_parity_movie_${PID}_*.avi" -ErrorAction SilentlyContinue |
        ForEach-Object { Remove-Movie $_.FullName }
}

$failed = @($results | Where-Object { $_.Result -ne 'ok' })
Write-Host "Recorded $($results.Count) run(s), $($failed.Count) failed."
if ($failed.Count -gt 0) { exit 1 }
