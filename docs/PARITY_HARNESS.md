# Parity harness: the fidelity contract

Phase 1 of the Unity conversion (`UNITY_CONVERSION_PLAN.md`). This document defines how "exact" is measured. Every later phase is accepted only when its recordings match the Godot goldens under these rules.

## Conventions every phase uses

| Topic | Rule |
|---|---|
| World units | 1 Unity unit = 100 Godot px. Y is flipped. Ported code keeps the Godot numbers and converts through `shared/GodotSpace/GodotSpace.cs` (`Point`, `Size`, `Rect`, `RectCenter`, `RotationDegrees`, `Control`) |
| Pixels | Sprites at 100 pixels per unit, bilinear filter (Godot's default), no compression. Nearest draw sites use a point-sampling material. Controller glyphs use mipmaps. |
| Time | 60 physics ticks per second (`Time.fixedDeltaTime = 1/60`), which is Godot's default. Gameplay code runs in `FixedUpdate`; `_Process` visuals run in `Update` |
| Gravity | 2500 px/s², which is 25 units/s² downward, applied by the ported mover (not Unity physics) |
| Screen | 1920×1080 base, `expand` stretch: height fixed at 1080 px, and wider or taller windows show more world |
| UI | uGUI with CanvasScaler at a 1920×1080 reference; RectTransforms come from `GodotSpace.Control` |
| Draw order | `docs/DRAW_ORDER.md` |
| Random numbers | The global RNG is seeded with **1157** before every recorded scene. Unity ports Godot's PCG32 generator and the same seeding |

## What a recording contains

Each job is recorded at **1920×1080**, **2400×1080** and **1600×1200**. Each recording folder holds:
- `trace.jsonl`: one line per physics tick. For every `CharacterBody2D`, `Area2D`, `Camera2D`, `AnimatedSprite2D` and `CanvasLayer` in the scene it records the node path, global position, velocity, rotation, scale, animation, frame, visibility, floor/wall contact, camera centre and zoom, and health where present.
- `events.jsonl`: sound starts and stops (clip, bus, volume dB, pitch), scene changes, pause changes, the input sent, log lines, and window resets.
- `frames/NNNNNN.png`: screenshots at the job's frames.
- `meta.json`: engine, seed, tick rate, window and viewport size, frames recorded, errors, and the result.

**What the jobs record:**

| Group | Jobs | Recorded |
|---|---|---|
| Menus (`scenes/main_menu/*`, `pause_menu`) | 11 | 240 frames: at rest, then `menu_navigate` (down, down, down, up), with screenshots at 0, 60, 120, 140, 160, 180, 200 and 239 |
| UI scenes (Act II end, Act III start) | 2 | 120 frames, screenshots at 0, 30, 60 and 119 |
| Components (actors, pickups, hazards, HUD, bubble, scorecard) | 14 | 120 frames inside `ParityStage` (camera at the origin), screenshots at 0, 30, 60 and 119 |
| Cutscenes | 15 | Up to 7,200 frames, stopping when the cutscene hands over to the next scene. Screenshots every 30 frames at 1920×1080 and every 120 at the other sizes |
| Missions 1–12, 6 city operations, `neo_kyoto` | 38 (2 per scene) | `<id>_arrival`: 600 frames idle, a screenshot every 60. `<id>_moves`: 480 frames of `basic_moves` (or `world_moves` for the open world), a screenshot every 60 |

**Not recorded in Phase 1:**
- Signed-in screens. Recordings use a separate, empty user folder, so they are always signed out; signed-in states come in Phases 6 and 8 with a test account.
- Full mission playthroughs (Phases 11–14).
- Touch-control layouts (Phase 7).

## Tolerances (Unity against Godot)

| Check | Pass rule |
|---|---|
| Trace positions, velocities, camera centre, scale | Within **0.5 Godot px** (0.005 units) on every tick |
| Rotation | Within 0.001 rad |
| Animation name, frame, visibility, floor/wall contact, health | Exactly equal on the same tick |
| Events (sound, scene, pause) | Same sequence. Same frame, unless a per-job tolerance is recorded with a reason |
| Screenshots | Same size. Changed pixels and the largest channel difference no more than the per-scene limits set when each phase first passes, kept in the job file with the reason. Starting limit: 0% (exact) outside masks |

Phase 7 compares the prompt text and image paths, placement and touch action events exactly. Its black-background UI fixture also checks visible foreground overlap and color changes to catch a missing widget that covers only a small part of a full frame. [Phase 7 capture commands](../parity/README.md#phase-7-input-and-ui)

Phase 8 front-end screens are mostly text, which TMP and Godot draw differently at every glyph edge. So the Phase 8 job files set `frame_limits.channel_tolerance` to 32: a pixel counts as changed only when a colour channel differs by more than 32. `max_changed_pct` is then the measured worst share, rounded up, and each job file records the measurement. Two further job options exist for differences in how the fixtures are driven, not in what they show. Each job file states its reason.
- `ignore_event_types` leaves an event kind out of a job. `p8_menu` leaves out audio events because its Godot script calls handlers directly; `p8_input` compares the real button sounds instead.
- `event_path_aliases` renames one Unity audio player path to the Godot one, and the rest of the event is still compared. `p8_screens` uses it for the briefing voice, whose Godot player has an engine-generated name.

Godot against Godot (the Phase 1 gate) must match exactly, apart from the known non-deterministic items below.

## How recordings are kept repeatable

- **Movie Maker mode** (`--write-movie`, 60 fps). Godot mixes audio frame by frame, so anything that waits for a voice line or sound to finish lands on the same frame in every run. With `--fixed-fps` alone, audio played at wall-clock speed and cutscene lengths changed from run to run. The movie file is a side effect and is deleted.
- **Particle seeds.** Each `CPUParticles2D`/`GPUParticles2D` gets `use_fixed_seed` with seed 1157 + its order of appearance, logged as a `particle_seed` event. Unity gives the same emitter the same seed.
- **Global RNG** seeded with 1157 before the scene loads.
- **Separate user folder** (`Axiom Force Parity`), so runs are signed out and never touch real settings or saves.
- **Window** forced to the requested size, borderless at (0, 0), because `global.gd` maximizes the window at start-up.

## Known non-deterministic items in the Godot reference

These come from the Godot game code reading the wall clock, so the same frame can look slightly different between two Godot runs. They are fixed in the Unity port, which drives them from tick-based time, so they become deterministic in Unity. When a phase compares one of them, it uses the limits measured for that job (stored in the job file as `frame_limits`, `ignore_paths`, `event_frame_tol` or `tick_count_tol`). Everything else must match exactly.

| Source | Effect |
|---|---|
| `CyberDrone2D.cs:59` (`Time.GetTicksMsec`) | Drone hover offset: positions, velocities and pixels |
| `CyberLaserGrid2D.cs:108`, `:116` (`Time.GetTicksMsec`) | Laser beam width pulse and glow light energy. The lasers appear in the city operations and mission hazards |
| `BaseCharacter.cs:87` (`Time.GetTicksMsec`) | Debug print every 2 s (log text only; masked by `compare_events.py`) |
| The cutscene clocks in 22 `*Intro`/`*Aftermath`/`ActIIOpening`/`TokyoRemembers` classes, plus `deployment_cutscene.gd:97` | `clock = max(elapsed, voice position + AudioServer.GetTimeSinceLastMix() - output latency)`. The middle term is wall-clock, giving under one frame of jitter in every cutscene drawing. Affects all cutscene jobs and any mission that opens with one, for example Mission 2 (Concrete Wildfire intro) |

## Phase 1 result (2026-11-29)

**Harness built and checked:**
- recorder;
- capture and comparison scripts;
- 80 jobs for all 61 scenes;
- `GodotSpace` (10 NUnit tests pass);
- `check_appendix.ps1` (passes: 252 scripts and 61 scenes listed once each);
- `DRAW_ORDER.md`.

`frog_jumper` was byte-identical before and after all recording (SHA-256 manifests in `parity/manifests/`, 20,895 files, 0 differences).

**Repeat test (Godot against Godot):**
1. **First try, 80 jobs at 1920×1080 with `--fixed-fps` only:** 60 of 80 differed. The causes were real-time audio, unseeded particles, log text with object ids and timestamps, and the wall-clock items above.
2. **After the fixes** (Movie Maker mode, particle seeds, log normalisation), 9 representative problem jobs were recorded twice: `story_intro`, `level1_moves`, `level2_arrival`, `leaderboard`, `deployment_cutscene`, `cyber_drone_2d`, `cyber_laser_grid_2d`, `isometric_operative` and `beirut_broadcast_tower_arrival`.
   - **4 matched exactly:** `story_intro`, `level1_moves`, `leaderboard`, `isometric_operative`.
   - **5 still differed, only through the known wall-clock items:** the drone, the laser grid (and the Beirut lasers), the deployment cutscene clock, and the Concrete Wildfire intro clock in `level2_arrival`.
3. The full two-pass repeat with the fixed recorder was not run. On 2026-11-29 the owner chose to save the time and fix any issue when it shows up.

**Goldens (provisional):**
- `parity/goldens/godot/` holds the first full pass: all 80 jobs at **1920×1080 only**, 3,225 files, 1,076 MB.
- It was recorded **before** the Movie Maker and particle-seed fixes, so its cutscene lengths, audio-timed events and particle pixels carry the run-to-run noise described above.
- The files stay local; git holds only `parity/goldens/godot.sha256`.
- **Rule for later phases:** before a phase compares Unity with Godot, it re-records that phase's jobs with the current recorder, at the sizes it needs (`Invoke-GodotCapture.ps1 -Jobs ... -OutRoot parity/goldens/godot`), and refreshes the hash list. The provisional files are for reference and early checks only.

**Not done in Phase 1:**
- 2400×1080 and 1600×1200 recordings. They are recorded per phase, with cutscenes limited to their first 20 s and moves jobs at 1920×1080 only.
- Signed-in screens (Phases 6 and 8).
- Full mission playthroughs (Phases 11–14).
- Touch layouts (Phase 7).

**Other findings:**
- The victory scorecard component records as a black screen with only the top banner. It shows nothing until a mission ends and fills it in, so Phase 9 records it from a finished mission instead.
- The stray tracked file ``scripts/main_menu/MenuInputManager.cs` `` (trailing backtick) is an older copy of `MenuInputManager` (8,303 bytes against 12,565). Godot never compiles it, because of its extension, so it is dead code and is not ported.
