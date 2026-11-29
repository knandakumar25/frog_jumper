<#
.SYNOPSIS
Checks that the conversion plan's appendix lists every Godot scene and script exactly once.

.DESCRIPTION
Reads the tracked file list of the game repo (git ls-files; this repo still tracks the Godot
files on main) and the "Appendix" section of docs/UNITY_CONVERSION_PLAN.md.
  * Scripts (scripts/**/*.cs, *.gd, *.gdshader): each must appear exactly once in the appendix's
    scripts table, by name without extension (or with extension when two scripts share a name,
    such as GameManager.cs and GameManager.gd).
  * Scenes (scenes/**/*.tscn): each must appear exactly once in the scenes table. Ranges written
    as "level1–level4" are expanded; "cutscenes/*" covers the cutscenes folder.
Files named with a stray trailing backtick are reported separately, not counted.
Exit status 1 if anything is missing or listed more than once.
#>
[CmdletBinding()]
param([string]$Repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent))

$ErrorActionPreference = 'Stop'
$doc = Get-Content (Join-Path $Repo 'docs\UNITY_CONVERSION_PLAN.md') -Raw
$app = $doc.Substring($doc.IndexOf('## Appendix'))
$sceneTable = $app.Substring(0, $app.IndexOf('Scripts ('))
$scriptTable = $app.Substring($app.IndexOf('Scripts ('))
# The note about the stray backtick file names MenuInputManager again; it is not a listing.
$scriptTable = [regex]::Replace($scriptTable, '\(A stray tracked file[^)]*\)', '')
$tracked = git -C $Repo ls-files 'scripts/*' 'scenes/*.tscn'
$problems = New-Object System.Collections.Generic.List[string]

# Counts whole-word occurrences of $word in $text.
function Count-Word([string]$text, [string]$word) {
    # Not preceded by a word char or '.', not followed by a word char or '/' (folder labels such
    # as "main_menu/*" are not scene names).
    ([regex]::Matches($text, "(?<![\w.])$([regex]::Escape($word))(?![\w/])")).Count
}

# Scripts.
$scripts = $tracked | Where-Object { $_ -match '\.(cs|gd|gdshader)$' }
$stray = $tracked | Where-Object { $_ -match '`' }
$bases = $scripts | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) }
$dupes = $bases | Group-Object | Where-Object Count -gt 1 | ForEach-Object Name
foreach ($s in $scripts) {
    $base = [IO.Path]::GetFileNameWithoutExtension($s)
    $key = if ($dupes -contains $base) { [IO.Path]::GetFileName($s) } else { $base }
    # Unique names are matched without extension; .gd/.gdshader files are written with extension.
    $n = if ($dupes -contains $base -or $s -notmatch '\.cs$') { Count-Word $scriptTable ([IO.Path]::GetFileName($s)) } else { Count-Word $scriptTable $base }
    if ($n -ne 1) { $problems.Add("script $s listed $n time(s) (looked for '$key')") }
}

# Scenes.
$expanded = [regex]::Replace($sceneTable, 'level(\d+)–level(\d+)', {
    param($m) ((([int]$m.Groups[1].Value)..([int]$m.Groups[2].Value)) | ForEach-Object { "level$_" }) -join ', ' })
$scenes = $tracked | Where-Object { $_ -match '\.tscn$' }
foreach ($s in $scenes) {
    if ($s -match '^scenes/cutscenes/') {
        if ($expanded -notmatch 'cutscenes/\*') { $problems.Add("scene ${s}: cutscenes/* not listed") }
        continue
    }
    $base = [IO.Path]::GetFileNameWithoutExtension($s)
    $n = Count-Word $expanded $base
    if ($n -ne 1) { $problems.Add("scene $s listed $n time(s)") }
}

Write-Host "Scripts checked: $($scripts.Count); scenes checked: $($scenes.Count); stray files: $($stray.Count) ($($stray -join ', '))"
if ($problems.Count) { $problems | ForEach-Object { Write-Host $_ }; Write-Host "$($problems.Count) problem(s)"; exit 1 }
Write-Host 'Appendix covers every scene and script exactly once.'
