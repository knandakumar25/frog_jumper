<#
.SYNOPSIS
  Phase 4: asks Godot itself how long every shipped audio file is, and writes the answers to
  parity/reference/audio_lengths_godot.json for the Unity audio-length test.

.DESCRIPTION
  Copies the probe project (parity/tools/godot_audio_length) to a temporary folder, runs Godot 4.7.2
  headless with measure.gd on every mp3, ogg and wav under <GodotRoot>/assets, and writes
  { "assets/<path>": <seconds> } with 9 decimals, sorted by path. Godot is the reference, so these
  numbers are what "the same length" means for Unity.

  Nothing in frog_jumper is written: the files are read from their own folders (load_from_file) and the
  project that runs the script lives in a temp folder, so Godot's .godot cache never lands in the repo.

.PARAMETER GodotRoot
  The Godot reference checkout. Defaults to the sibling frog_jumper folder.

.PARAMETER GodotExe
  The Godot console binary (the _console.exe avoids stdout deadlocks on Windows).

.EXAMPLE
  pwsh parity/tools/Measure-GodotAudioLengths.ps1

.OUTPUTS
  parity/reference/audio_lengths_godot.json. Exit code 0 on success, 1 when Godot fails or a file cannot be loaded.
#>
[CmdletBinding()]
param(
    [string]$GodotRoot = (Join-Path $PSScriptRoot '..\..\..\frog_jumper'),
    [string]$GodotExe = 'C:\Users\karthiknk21\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$assets = Join-Path (Resolve-Path $GodotRoot).Path 'assets'
$outFile = Join-Path $repo 'parity\reference\audio_lengths_godot.json'
if (-not (Test-Path $GodotExe)) { Write-Error "Godot not found: $GodotExe" }

# A throw-away project folder and file lists, outside the repo and outside frog_jumper.
$work = Join-Path ([IO.Path]::GetTempPath()) ('godot-audio-length-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    Copy-Item (Join-Path $PSScriptRoot 'godot_audio_length\*') $work
    $files = Get-ChildItem $assets -Recurse -File | Where-Object { $_.Extension.ToLowerInvariant() -in '.mp3', '.ogg', '.wav' } | Sort-Object FullName
    $list = Join-Path $work 'list.txt'
    $raw = Join-Path $work 'out.json'
    # Godot wants forward slashes in paths.
    ($files | ForEach-Object { $_.FullName -replace '\\', '/' }) | Set-Content $list -Encoding utf8

    & $GodotExe --headless --path $work --script res://measure.gd -- ($list -replace '\\', '/') ($raw -replace '\\', '/') 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $raw)) { Write-Host "Godot failed (exit $LASTEXITCODE)"; exit 1 }

    $lengths = Get-Content $raw -Raw | ConvertFrom-Json
    $result = [ordered]@{}
    $failed = 0
    foreach ($f in $files) {
        $key = $f.FullName -replace '\\', '/'
        $seconds = [double]$lengths.$key
        if ($seconds -lt 0) { Write-Host "Godot could not load: $($f.FullName)"; $failed++; continue }
        $rel = 'assets/' + ($f.FullName.Substring($assets.Length + 1) -replace '\\', '/')
        $result[$rel] = [math]::Round($seconds, 9)
    }
    New-Item -ItemType Directory -Force (Split-Path $outFile) | Out-Null
    $result | ConvertTo-Json | Set-Content $outFile -Encoding utf8
    Write-Host ("measured {0} files with Godot {1}; failed: {2}; wrote {3}" -f $result.Count, (& $GodotExe --version), $failed, $outFile)
    exit ([int]($failed -gt 0))
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
