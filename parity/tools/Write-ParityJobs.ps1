<#
.SYNOPSIS
Generates the parity job files for all 61 Godot scenes (Axiom Force Unity conversion, Phase 1).

.DESCRIPTION
Reads the scene list from the Godot reference project and writes one or more job JSON files per
scene into parity/jobs/, using the shared timelines in parity/timelines/. Re-running it rebuilds
every job except hand-kept fields: "masks" and "ignore_paths" already present in an existing
job file are carried over, because they record investigated wall-clock differences.

Scene groups and what is recorded (see docs/PARITY_HARNESS.md):
  menu       scenes/main_menu/*, gameplay/pause_menu      240 frames, rest + menu_navigate
  ui-scene   ui/act_ii_end_screen, ui/act_iii_start_screen 120 frames, run as their own scene
  component  actors, pickups, hazards, HUD, bubble, scorecard 120 frames inside ParityStage
  cutscene   scenes/cutscenes/*                            up to 7200 frames, stops on hand-over
  mission    levels, city operations, neo_kyoto            <id>_arrival (600 idle frames) and
                                                           <id>_moves (480 frames, basic moves)
#>
[CmdletBinding()]
param([string]$Reference = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\reference\godot')))

$ErrorActionPreference = 'Stop'
$parity = Split-Path $PSScriptRoot -Parent
$jobDir = Join-Path $parity 'jobs'
$tlDir = Join-Path $parity 'timelines'
New-Item -ItemType Directory $jobDir, $tlDir -Force | Out-Null

# Returns press/release steps for an action held from $from to $to (exclusive).
function Hold($action, $from, $to) { @(@{ frame = $from; action = $action; pressed = $true }, @{ frame = $to; action = $action; pressed = $false }) }
# A 2-frame tap.
function Tap($action, $at) { Hold $action $at ($at + 2) }

$timelines = [ordered]@{
    rest          = @()
    menu_navigate = @((Tap 'ui_down' 130) + (Tap 'ui_down' 150) + (Tap 'ui_down' 170) + (Tap 'ui_up' 190))
    basic_moves   = @((Hold 'right' 120 240) + (Hold 'jump' 150 162) + (Tap 'attack' 260) + (Tap 'dash' 300) + (Hold 'left' 320 380) + (Hold 'jump' 400 412))
    world_moves   = @((Hold 'world_right' 120 240) + (Hold 'world_down' 240 300) + (Hold 'world_left' 300 360) + (Hold 'world_up' 360 420))
}
foreach ($k in $timelines.Keys) {
    @{ id = $k; steps = $timelines[$k] } | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $tlDir "$k.json")
}

$scenes = Get-ChildItem (Join-Path $Reference 'scenes') -Recurse -Filter *.tscn | Sort-Object FullName
$components = 'collectable','cyber_boss_mech_2d','cyber_boss_missile_2d','cyber_combat_hud','cyber_drone_2d','cyber_hazard_floor_2d','cyber_laser_grid_2d','cyber_shogun','finish','isometric_operative','main_character','palace_operative','CyberDialogueBubble','cyber_victory_scorecard'
$uiScenes = 'act_ii_end_screen','act_iii_start_screen'

# Writes one job, keeping masks/ignore_paths from an existing file of the same id.
function Save-Job([hashtable]$job) {
    $path = Join-Path $jobDir "$($job.id).json"
    if (Test-Path $path) {
        $old = Get-Content $path -Raw | ConvertFrom-Json
        if ($old.masks) { $job.masks = @($old.masks) }
        if ($old.ignore_paths) { $job.ignore_paths = @($old.ignore_paths) }
    }
    if (-not $job.ContainsKey('masks')) { $job.masks = @() }
    if (-not $job.ContainsKey('ignore_paths')) { $job.ignore_paths = @() }
    $job.seed = 1157
    $job | ConvertTo-Json -Depth 6 | Set-Content $path
}

$count = 0
foreach ($s in $scenes) {
    $rel = $s.FullName.Substring($Reference.Length + 1).Replace('\', '/')
    $res = "res://$rel"
    $name = $s.BaseName
    $folder = Split-Path (Split-Path $rel -Parent) -Leaf
    if ($folder -eq 'main_menu' -or $name -eq 'pause_menu') {
        Save-Job @{ id = $name; group = 'menu'; scene = $res; mode = 'scene'; frames = 240
            screenshots = @(0, 60, 120, 140, 160, 180, 200, 239); timeline = 'menu_navigate'; timeline_steps = $timelines.menu_navigate }
    } elseif ($uiScenes -contains $name) {
        Save-Job @{ id = $name; group = 'ui-scene'; scene = $res; mode = 'scene'; frames = 120
            screenshots = @(0, 30, 60, 119); timeline = 'rest'; timeline_steps = @() }
    } elseif ($components -contains $name) {
        Save-Job @{ id = $name; group = 'component'; scene = $res; mode = 'stage'; frames = 120
            screenshots = @(0, 30, 60, 119); timeline = 'rest'; timeline_steps = @() }
    } elseif ($folder -eq 'cutscenes') {
        # Full length at 1920x1080; the first 20 s (1200 frames) at the extra sizes, which only
        # check how the layout adapts to wider and taller screens (owner decision, 2026-11-29).
        Save-Job @{ id = $name; group = 'cutscene'; scene = $res; mode = 'scene'; frames = 7200; stop_on_scene_change = $true
            frames_by_size = @{ '2400x1080' = 1200; '1600x1200' = 1200 }
            screenshot_every = 30; screenshot_every_by_size = @{ '2400x1080' = 120; '1600x1200' = 120 }; timeline = 'rest'; timeline_steps = @() }
    } else {
        $moves = if ($name -eq 'neo_kyoto') { 'world_moves' } else { 'basic_moves' }
        Save-Job @{ id = "${name}_arrival"; group = 'mission'; scene = $res; mode = 'scene'; frames = 600
            screenshot_every = 60; timeline = 'rest'; timeline_steps = @() }
        # Movement does not depend on window size, so moves are recorded at 1920x1080 only;
        # the arrival job covers layout at all three sizes (owner decision, 2026-11-29).
        Save-Job @{ id = "${name}_moves"; group = 'mission'; scene = $res; mode = 'scene'; frames = 480
            resolutions = @('1920x1080'); screenshot_every = 60; timeline = $moves; timeline_steps = $timelines[$moves] }
        $count++
    }
    $count++
}
Write-Host "Scenes: $($scenes.Count); job files: $((Get-ChildItem $jobDir -Filter *.json).Count)"
