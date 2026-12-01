<#
.SYNOPSIS
  Phase 4: copies the shipped Godot assets into the Unity project's Resources folder, at the same
  relative path, so that `res://assets/<path>` maps to `Resources/assets/<path>`.

.DESCRIPTION
  Source: <GodotRoot>/assets (read only; nothing in frog_jumper is written).
  Destination: <repo>/AxiomForce/Assets/AxiomForce/Resources/assets.

  Copied: png, mp3, ogg, wav, ttf, otf, json, csv, and the licence/readme txt and md files that
  ship beside them (the Kenney input-prompt LICENSE and README must stay with the images).

  Not copied, and why:
    *.import, *.uid        Godot editor sidecars; Unity writes its own .meta files.
    *.tmp, *.TMP           editor temp files left next to some images.
    *.translation          Godot's compiled form of the CSV; Unity reads the CSV itself.
    *.tres                 Godot resources: the 8 SpriteFrames files are converted by an Editor
                           tool; theme .tres files belong to Phases 7 and 8.
    *.gdshader             Phase 5 ports the shaders.
    *.ico                  application icon, Phase 15.
    *.js, *.log, .gitkeep  tooling output and placeholders.

  The script is idempotent: a file whose SHA-256 already matches is left alone, so Unity does not
  re-import it. It stops before copying anything if two files in one folder share a base name
  (Resources.Load cannot tell `a.mp3` from `a.ogg` of the same type) or differ only by letter case.

.PARAMETER GodotRoot
  The Godot reference checkout. Defaults to the sibling frog_jumper folder.

.PARAMETER ReportOnly
  Print the plan (counts, exclusions, collisions) and copy nothing.

.PARAMETER Prune
  Also delete files under the destination that no longer exist in the source (never touches .meta
  files of files that are kept). Off by default.

.EXAMPLE
  pwsh parity/tools/Copy-GodotAssets.ps1 -ReportOnly
  pwsh parity/tools/Copy-GodotAssets.ps1

.OUTPUTS
  A summary line per step. Exit code 0 on success, 1 when a collision or error stops the copy.
#>
[CmdletBinding()]
param(
    [string]$GodotRoot = (Join-Path $PSScriptRoot '..\..\..\frog_jumper'),
    [switch]$ReportOnly,
    [switch]$Prune
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$srcRoot = Join-Path (Resolve-Path $GodotRoot).Path 'assets'
$dstRoot = Join-Path $repo 'AxiomForce\Assets\AxiomForce\Resources\assets'

# Extensions that are copied (lower case, with the dot).
$include = '.png', '.mp3', '.ogg', '.wav', '.ttf', '.otf', '.json', '.csv', '.txt', '.md'
# Files with an included extension that are still tooling output, not game assets.
$skipNames = 'translate_progress.log', 'translate_all.js'

if (-not (Test-Path $srcRoot)) { Write-Error "Godot assets folder not found: $srcRoot" }

# 1. Decide what to copy and count what is left out.
$all = Get-ChildItem $srcRoot -Recurse -File
$files = @($all | Where-Object { $include -contains $_.Extension.ToLowerInvariant() -and $skipNames -notcontains $_.Name })
$left = $all | Where-Object { $files.FullName -notcontains $_.FullName }
Write-Host ("source files: {0}; to copy: {1}; left out: {2}" -f $all.Count, $files.Count, @($left).Count)
$left | Group-Object { if ($_.Name -match '\.import\d+\.tmp$|\.TMP$|\.tmp$') { '.tmp/.TMP' } else { $_.Extension.ToLowerInvariant() } } |
    Sort-Object Count -Descending | ForEach-Object { Write-Host ("  left out {0,-10} {1}" -f $_.Name, $_.Count) }

# 2. Refuse to copy when Resources.Load could not tell two files apart.
$bad = 0
$files | Group-Object { Join-Path $_.DirectoryName ([IO.Path]::GetFileNameWithoutExtension($_.Name)) } |
    Where-Object { $_.Count -gt 1 } | ForEach-Object { Write-Host "COLLISION (same base name): $(($_.Group | ForEach-Object Name) -join ', ')"; $bad++ }
$files | Group-Object { $_.FullName.ToLowerInvariant() } |
    Where-Object { $_.Count -gt 1 } | ForEach-Object { Write-Host "COLLISION (letter case): $($_.Name)"; $bad++ }
if ($bad -gt 0) { Write-Host "stopped: $bad collision(s)"; exit 1 }
Write-Host 'collision check: none'

if ($ReportOnly) {
    $files | Group-Object { $_.Extension.ToLowerInvariant() } | Sort-Object Count -Descending |
        ForEach-Object { Write-Host ("  copy {0,-6} {1}" -f $_.Name, $_.Count) }
    Write-Host "report only: nothing copied (destination: $dstRoot)"
    exit 0
}

# 3. Copy, skipping files that are already identical.
$copied = 0; $same = 0
foreach ($f in $files) {
    $rel = $f.FullName.Substring($srcRoot.Length).TrimStart('\', '/')
    $dst = Join-Path $dstRoot $rel
    if ((Test-Path $dst) -and (Get-FileHash $dst -Algorithm SHA256).Hash -eq (Get-FileHash $f.FullName -Algorithm SHA256).Hash) { $same++; continue }
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    Copy-Item $f.FullName $dst -Force
    $copied++
}
Write-Host ("copied: {0}; already identical: {1}" -f $copied, $same)

# 4. Optional prune of files that vanished from the source.
if ($Prune -and (Test-Path $dstRoot)) {
    $keep = @{}; foreach ($f in $files) { $keep[(Join-Path $dstRoot $f.FullName.Substring($srcRoot.Length).TrimStart('\', '/')).ToLowerInvariant()] = $true }
    $gone = Get-ChildItem $dstRoot -Recurse -File | Where-Object { $_.Extension -ne '.meta' -and -not $keep.ContainsKey($_.FullName.ToLowerInvariant()) }
    foreach ($g in $gone) { Remove-Item $g.FullName -Force; Remove-Item "$($g.FullName).meta" -Force -ErrorAction SilentlyContinue }
    Write-Host "pruned: $(@($gone).Count)"
}
exit 0
