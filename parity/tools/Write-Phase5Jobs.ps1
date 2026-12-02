<#
.SYNOPSIS
  Phase 5: writes the parity job files for the behaviour-layer test scenes (parity/jobs/p5_*.json).

.DESCRIPTION
  The 80 jobs written by Write-ParityJobs.ps1 record whole game scenes (Phases 8 to 14). Phase 5
  proves small pieces (tweens, drawing, physics, ...) with purpose-built scenes that live in
  parity/godot/tests/ (Godot) and Tests/PlayMode/Parity (Unity twins). This script writes one job
  per test scene. It only creates or overwrites p5_*.json files; it never touches other jobs.

  Each job names a Godot scene under res://tools/parity/tests/, which Invoke-GodotCapture.ps1 copies
  into the Godot project while it records. Add a row to $tests when a sub-phase adds a scene.

.EXAMPLE
  pwsh parity/tools/Write-Phase5Jobs.ps1
#>
$ErrorActionPreference = 'Stop'
$jobDir = Join-Path (Split-Path $PSScriptRoot -Parent) 'jobs'

# One row per test scene: id (also the scene file name), frames to record, screenshot frames.
$tests = @(
    @{ id = 'p5_smoke'; frames = 120; screenshots = @(0, 30, 60, 119); note = 'Phase 5.0: proves the harness (moving, rotating, hiding nodes; filled rectangles).' }
    @{ id = 'p5_draw_shaders'; frames = 6; screenshots = @(3, 5); frame_limits = @{ max_changed_pct = 52; max_delta = 80 }; note = 'Phase 5b slice 9: the two game canvas shaders (dialogue bubble idle and transmitting, scanline vignette overlay) with TIME driven at tick over 60. Scanline and vignette pixels match within 1 level, but 1 level of float rounding is spread across the whole overlay, hence about half the pixels count as changed; the largest differences (delta up to 80) are on sharp sprite edges where the red and blue aberration samples are shifted about 10 px, the known bilinear gap. Measured worst 49.58 percent at 1920x1080, 38.99 at 2400x1080, 34.54 at 1600x1200.' }
    @{ id = 'p5_draw_text'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 3.4; max_delta = 240 }; note = 'Phase 5b slice 10: draw_string with the fallback font (Noto Sans) at 11, 15 and 24 px, plus Orbitron, Rajdhani (3 weights) and Comic Neue (2) at 18 and 28 px, left, center and right alignment in a width, clipping to a width, translucent colour, and a rotated and scaled line. Line positions, glyph positions, clipping and alignment match. Known gap: glyph edge pixels (Godot uses FreeType light hinting that snaps horizontal edges, this port draws unhinted exact-area coverage), and a few glyphs one pixel off horizontally where the widths differ (EXTRACTION at 24 px); those fonts use full hinting (hinting 3) in Godot so their edges differ more; measured worst 3.211 percent of pixels at 1600x1200, 2.512 at 1920x1080, 2.0096 at 2400x1080, delta 235.' }
    @{ id = 'p5_draw_shapes'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 0.02; max_delta = 255 }; note = 'Phase 5b: static shape primitives (rect, line, circle, arc, polyline, polygon, transform). Known gap: thin (width -1) diagonal lines and the 8-point width -1 arc differ by single pixels (Godot draws GPU lines with the diamond-exit rule, D3D11 draws 1 px quads); measured worst 0.0141 percent at 1600x1200.' }
    @{ id = 'p5_draw_aa'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 0.4; max_delta = 1 }; note = 'Phase 5b slice 2: anti-aliased lines, arcs and polylines. Known gap: colour rounding of 1 level in feathered pixels (blend rounding between the engines); measured worst 0.2982 percent of pixels at 1920x1080, delta 1.' }
    @{ id = 'p5_draw_textures'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 2.6; max_delta = 48 }; note = 'Phase 5b slice 3: draw_texture_rect and draw_texture_rect_region with modulate, a scale transform and mirrored rectangles. Known gap: bilinear sampling of scaled and downscaled pixel art differs on sharp edges (no sub-pixel shift: best fit is exactly 0, mean difference 0.0135); measured worst 2.4171 percent of pixels at 1920x1080, 1.979 percent and delta 44 at 1600x1200. 1:1 draws are identical.' }
    @{ id = 'p5_draw_sprites'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 2.0; max_delta = 235 }; note = 'Phase 5b slice 5: Sprite2D (frame grid, region, centered/offset, flips, modulate, self_modulate, inherited modulate and texture_filter, Nearest point sampling). Layout, frames, flips, region, modulate and filter inheritance match. Nearest stretches match an exact nearest-neighbour reference (198 of 200 rows; the rest are tie pixels, hence delta 235). Known gap: bilinear (Linear) sampling of downscaled pixel art deviates from Godot by a small systematic vertical offset (about 0.06 px, cause not found), flagged on sharp edges; measured worst 1.6886 percent of pixels at 1920x1080, 1.2914 percent at 1600x1200, 1.3508 percent at 2400x1080.' }
    @{ id = 'p5_draw_animated'; frames = 120; screenshots = @(0, 7, 40, 119); frame_limits = @{ max_changed_pct = 0.3; max_delta = 60 }; note = 'Phase 5b slice 6: AnimatedSprite2D (play, loop, one-shot finish, speed_scale, play_backwards, paused frame, centered/offset, flip, modulate); the trace compares anim, frame and playing every frame. Trace is exact on all 120 frames (the twin reports the state from before each frame step, as the Godot recorder does). Known gap: bilinear sampling of downscaled sprite edges (same cause as p5_draw_sprites); measured worst 0.2351 percent of pixels at 1920x1080, delta 50.' }
    @{ id = 'p5_draw_texrect'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 2.0; max_delta = 90 }; note = 'Phase 5b slice 7: TextureRect drawing (scale, keep, keep centered, keep aspect, keep aspect centered, keep aspect covered, tile, flips, modulate, Nearest) inside rectangles of a given size. Layout, stretch modes, tiling, flips, modulate and Nearest match (tiled, Nearest and modulated rectangles have mean difference 0 to 0.2 levels). Known gap: linear sampling of strongly downscaled pixel art (512 px prop into 240 x 150) deviates from Godot; Unity is within 0.3 levels of an ideal bilinear reference and Godot is 1.7 away with a best-fit shift of exactly 0, cause not found; measured worst 1.6093 percent of pixels at 1920x1080, 1.3884 percent at 1600x1200, 1.2875 percent at 2400x1080, delta 80.' }
    @{ id = 'p5_draw_lights'; frames = 6; screenshots = @(3, 5); frame_limits = @{ max_changed_pct = 0.05; max_delta = 40 }; note = 'Phase 5b slice 8: PointLight2D with the game radial GradientTexture2D (add, sub and mix blend, energy above 1, overlap, rotation and non-uniform scale, offset, hidden light) over opaque, translucent and textured items. Light maths, gradient texture, blend modes, overlap, transform and offset match; the few differing pixels (delta up to 32) are sprite-edge sampling, the known bilinear gap. Measured worst 0.0111 percent of pixels at 1600x1200, 0.0087 percent at 1920x1080.' }
    @{ id = 'p5_draw_nodes'; frames = 4; screenshots = @(0, 3); frame_limits = @{ max_changed_pct = 0.5; max_delta = 1 }; note = 'Phase 5b slice 4: Line2D (caps, joints, closed, sharp-limit fallback, round precision) and Polygon2D (convex, concave, offset, rotated, scaled, translucent) nodes. Known gap: colour rounding of 1 level where translucent shapes overlap (blend rounding between the engines); geometry is identical; measured worst 0.3747 percent of pixels at 1920x1080, delta 1.' }
)

foreach ($t in $tests) {
    $job = [ordered]@{
        id             = $t.id
        scene          = "res://tools/parity/tests/$($t.id).tscn"
        group          = 'phase5'
        mode           = 'scene'
        frames         = $t.frames
        screenshots    = $t.screenshots
        seed           = 1157
        timeline       = 'rest'
        timeline_steps = @()
        masks          = @(@{ x = 0; y = 0; w = 2400; h = 50; note = 'Godot autoload key-hint banner (AXIOM-OS); its Unity twin belongs to Phase 6/7' })
        ignore_paths   = @()
        note           = $t.note
    }
    # Optional measured limit for a known gap (see docs/PHASE5_NOTES.md); everything else must match exactly.
    if ($t.frame_limits) { $job['frame_limits'] = $t.frame_limits }
    $path = Join-Path $jobDir "$($t.id).json"
    $job | ConvertTo-Json -Depth 5 | Set-Content $path -Encoding utf8
    Write-Host "wrote $path"
}
