# Axiom Force: Godot to Unity conversion plan

Status: written 2026-11-29. Phases 1 to 3 are done; each phase below carries its own status.
Source of truth: the Godot project in `../frog_jumper`. It stays untouched as the reference until the parity sign-off in Phase 15.
Target: Unity **6000.6.11f1**. The plan was written for 6000.3.29f1 (the Editor Drift Circuit uses, and still uses). On 2026-12-01 the project moved to 6000.6.11f1, the only Editor installed, and the owner chose to keep it.
Repository: on 2026-11-29, at the owner's request, the git repo (GitHub `knandakumar25/frog_jumper`, remote `origin`, branch `main`) moved from `frog_jumper/` to `axiom_force_unity/`.
- `frog_jumper/` is now a plain folder with no git. It is the Godot reference copy.
- Until the first Unity commit, `git status` here lists every Godot file as deleted, and `README.md` as modified because the Unity README replaced the Godot one. Nothing is staged or committed. All Godot history stays in the repo, last at `98648bf`.
- Three edits made in `frog_jumper` on 2026-11-29 were never committed. They exist only on disk there: the README start-up note, `project.godot` (bus layout path and Blender import flag), and the `AuthManager.cs` lambda fix.
- Committing the Godot deletions or pushing `main` needs the owner's explicit permission.

## 1. What "exact" means

The Unity build must match the Godot build in everything a player can see, hear or do. Only the code may differ.

| Must match exactly | How it is checked |
|---|---|
| World positions, sizes and collision shapes of every platform, actor, pickup, hazard and trigger | Coordinate traces from scripted runs, within 0.5 Godot px |
| UI layout: every rect, anchor, margin, font, font size, colour and outline | Screenshot comparison at 1920×1080, 2400×1080 and 1600×1200 (4:3) |
| Art: every sprite at its exact pixel size, pivot, frame layout, frame rate and filtering | Import audit script, and screenshots |
| Motion: movement speeds, gravity, jump arcs, dash, knockback, tween curves and durations | Per-frame position traces against Godot for the same input timeline |
| Audio: the same clip, start time, volume (dB), bus and ducking | Event log comparison (clip name and frame number) |
| Rules: stats, damage, unlocks, scoring, quest logic, save fields, API calls | The 526 existing NUnit tests, the ported GdUnit4 tests, and the unchanged backend tests |
| Text: every string, translation, subtitle and its timing | Localization key diff and subtitle timing log |

**Allowed differences**, each recorded with its measured size:
- code structure, class names and Unity API use;
- renderer details that cannot be matched bit for bit: sub-pixel font rasterisation, antialiasing of generated meshes, and mp3 decoder sample alignment (under 1 frame);
- editor-only tooling: GdUnit4, godot-ai, csg_blockout, proton_scatter, asset_placer, animation_combiner, mesh_material_copy_move_repair and ragdoll_generator. None of these ship in the game.

## 2. What is being converted

| Area | Count | Notes |
|---|---|---|
| Scenes | 61 `.tscn` | 15 cutscenes, 31 gameplay, 10 menu, 4 UI, 1 open world |
| Project scripts | 252 files | About 47,000 lines of C# and 1,641 lines of GDScript, plus 2 shaders under `scripts/` |
| Engine-free C# | 44 files | No `using Godot`; these can be copied almost unchanged |
| Game shaders | 4 | `cyber_dialogue_bubble`, `cyber_scanlines`, `pause_menu`, `deployment_scan` |
| Images | 484 PNG, 9 WebP, about 1,700 SVG | SVGs are mostly gohud widgets and Kenney controller prompts |
| Audio | 220 mp3, 82 ogg, 9 wav | Includes 309 speech-related files under `assets/speech` |
| Fonts | 21 TTF | Includes CJK fallbacks |
| Localization | `Translations - Sheet1.csv`, `InputPrompts.csv`, `subtitle_bindings.json`, `source_aliases.json` | |
| Autoloads | 11 | Start order must be kept; see Phase 6 |
| Tests | 526 NUnit, 408 GdUnit4, 182 backend | Backend tests do not change |

Not converted: the Express accounts API (`frog_jumper/backend`), the shared website, and PostgreSQL. Unity talks to the same API with the same JSON.

**How the game is built in Godot**, which decides the conversion method:
- **Levels are built in code.** Each `levelN.tscn` is a bare `Node2D` with a `CodeLevel` subclass attached, such as `PalaceMission.cs`. Every platform comes from calls like `AddPlatform(-100, 600, 1200, 700)`. Porting those calls with the same numbers through one coordinate converter gives exact positions without placing anything by hand.
- **Menus mix `.tscn` layouts and code.** `.tscn` Control nodes store anchors and offsets, for example `main_menu.tscn` at 693 lines. A converter script reads these and writes the matching RectTransforms, so values are copied, never re-measured.
- **Display:** 1920×1080 base viewport, stretch mode `canvas_items` with aspect `expand`, mobile renderer, black clear colour.
- **Physics:** 2D gravity 2500 px/s². Godot's physics tick defaults to 60 Hz.

## 3. Shared conventions (fixed in Phase 1, used by every later phase)

- **Coordinates.** 1 Unity unit = 100 Godot px. Godot's Y axis points down and Unity's points up. Every ported coordinate keeps its original Godot numbers in the source and goes through one helper:
  ```csharp
  GodotSpace.ToUnity(new Vector2(x, y)) // => new Vector3(x / 100f, -y / 100f, 0f)
  ```
  Rotations change sign. Sizes divide by 100 and do not flip.
- **Pixels.** Sprites import at 100 pixels per unit with **bilinear** filtering (Godot's default: `project.godot` sets none), no mipmaps and no compression, so 1 texture pixel = 1 Godot px. Godot's filter belongs to the drawing node, so the sites that set Nearest get a point-sampling material in Phase 5 (corrected 2026-12-01; see `docs/PHASE4_IMPORT_NOTES.md`).
- **Time.** `Time.fixedDeltaTime = 1/60`. All movement and gameplay timers run in `FixedUpdate`, as Godot's `_PhysicsProcess` does. Visual-only `_Process` code moves to `Update`.
- **Physics.** Unity's physics never moves the player or enemies. A ported `GodotBody2D` mover reproduces `move_and_slide` (floor snap, floor angle, wall and ceiling contacts, slide order) using `Physics2D` casts. Colliders are used only for detection.
- **Camera and stretch.** An orthographic camera with size 5.4 shows 1080 px of height. A stretch controller copies the `expand` rule: the height stays at 1080 px and wider screens show more width. UI uses CanvasScaler with a 1920×1080 reference and the same expand behaviour.
- **UI.** uGUI with TextMeshPro, because Godot anchors and offsets map one-to-one onto RectTransform anchors and offsets (with the Y flip).
- **Colour.** The project is in gamma colour space to match Godot's mobile renderer. Colours are copied as the same 0–1 floats.
- **Draw order.** Godot CanvasLayer `layer` numbers and node order become Canvas sort orders and sorting layers, using one table kept in `docs/DRAW_ORDER.md`.
- **Names.** Each Unity script keeps the Godot class name where possible, for example `CyberShogun.cs`, so the appendix mapping stays one-to-one.

## 4. Godot to Unity mapping

| Godot | Unity replacement | Where it is built |
|---|---|---|
| Node2D tree, `AddChild`, `QueueFree` | GameObject hierarchy, `Destroy` at end of frame | Phase 5 |
| Autoloads | Bootstrap scene that creates singletons in the same order before the first scene | Phase 6 |
| Signals | C# events and delegates | Phase 5 |
| `CallDeferred` | End-of-frame queue with the same ordering | Phase 5 |
| Tween (88 uses) | `GodotTween` runner with Godot's exact transition and ease formulas, parallel/chain and callbacks | Phase 5 |
| CharacterBody2D (19) | `GodotBody2D` cast-based mover | Phase 5 |
| Area2D (29) | Trigger collider and body-entered/exited events | Phase 5 |
| CanvasLayer (79) | Sorted Canvas or sorting layer | Phase 5 |
| Line2D (20), Polygon2D (13) | Generated meshes with the same width, joints and colours | Phase 5 |
| CpuParticles2D (14) | Ported emitter that copies Godot's parameters and random sequence | Phase 5 |
| RichTextLabel (30) | TMP text and a BBCode-to-TMP converter | Phase 5 |
| AudioStreamPlayer2D (28), bus layout | AudioSource and an AudioMixer with the buses and dB from `default_bus_layout.tres` | Phase 5 |
| Camera2D (7), phantom_camera | Camera rig with the same limits, smoothing speed and offsets | Phase 5 |
| `.gdshader` (4) | URP 2D shaders (HLSL) with the same uniforms | Phase 5 |
| gohud widgets | uGUI prefabs rebuilt from gohud's SVG skins, with matching states | Phase 7 |
| `HttpRequest` / `System.Net.Http` | `HttpClient` (same code) or `UnityWebRequest` on WebGL | Phase 6 |
| `TranslationServer`, CSV | CSV loader with the same keys and fallback rules (no Unity Localization tables) | Phase 7 |
| Input map (`ui_accept`, `attack`, `left`, `right`, `jump`, `escape` and the rest) | Input System actions with the same bindings and deadzone 0.5 | Phase 7 |
| GdUnit4 | Unity Test Framework PlayMode tests | Phases 3 to 15 |

## 5. Parity harness (gate for every phase)

1. **Golden captures from Godot.** The godot-ai tools (`project_run`, `game_manage input_sequence`, `editor_screenshot source=game`, `logs_read`) record:
   - screenshots at fixed frame numbers for every scene and screen state;
   - per-frame traces (position, velocity, animation and frame, HP) for scripted input timelines;
   - audio and event logs.

   They are stored under `axiom_force_unity/parity/godot/`.
2. **The same captures from Unity** through the Unity CLI pipeline (`command editor.playmode start`, `script eval`, screenshot), stored under `parity/unity/`.
3. **Comparison:**
   - images with `frog_jumper/tools/assets/compare_images.py`;
   - traces with a diff script (0.5 px position tolerance, same animation frame on the same tick);
   - audio and event logs line by line.
4. A phase is done only when all its scenes pass, or each failure is listed under "Allowed differences" with its measured size and the owner agrees.

## 6. Phases

Each phase lists its sources, its method, what it delivers and its gate. The appendix maps every scene and script to exactly one phase.

### Phase 1: Fidelity contract and parity harness

**Status: done 2026-11-29, with reduced scope chosen by the owner.**
- The harness, the 80 jobs, `GodotSpace`, `DRAW_ORDER.md` and the appendix check are built.
- The goldens are provisional: 1920×1080 only, recorded before the Movie Maker fix. Each later phase re-records its own jobs first.
- Results are in `docs/PARITY_HARNESS.md`, "Phase 1 result".
- **Sources:** `project.godot` (display, physics, input, autoload order), `default_bus_layout.tres`, and `scripts/testing/ArrivalSnapshotProbe.cs` and `AegisArrivalSnapshotProbe.cs` (existing snapshot probes to reuse).
- **Work:**
  - Write `GodotSpace` and the stretch rules.
  - Build the Godot capture scripts (input timelines, trace logger, screenshot list).
  - Capture golden data for all 61 scenes.
  - Write the comparison scripts and `docs/DRAW_ORDER.md`.
- **Delivers:** `parity/godot/` golden set, comparison tools, conventions doc.
- **Gate:** Capturing the same Godot scene twice gives identical results. Otherwise the harness cannot judge Unity.

### Phase 2: Unity project setup

**Status: done 2026-11-29.**
- **Editor move (2026-12-01):** opening the project in 6000.6.11f1 upgraded its packages (URP 17.3 to 17.6, Test Framework 1.6 to 1.8 and others). The owner kept 6000.6.11f1. Drift Circuit stays on 6000.3.29f1.
- **Project:** `axiom_force_unity/AxiomForce/`. It was renamed from `Game/` so Unity Hub can tell it apart from Drift Circuit, whose folder became `axiom_force_racing/DriftCircuit/`. Built from the `com.unity.template.universal-2d` template.
- **Settings:** written by `Assets/AxiomForce/Editor/ProjectSetup.cs` (`ProjectSetup.Apply()`): Gamma colour space, a fixed step of exactly 1/60 s (RationalTime 2,352,000 at 141,120,000 per second), 1920×1080, the Godot physics layers and the Backdrop/Default/World sorting layers. `Boot.unity` is the only build scene.
- **SVG:** Unity 6000.3 and 6000.6's built-in VectorGraphics module includes `SVGImporter`, so no package is added.
- **`GodotSpace`:** a local package (`shared/GodotSpace`, marked testable). The same test file runs in Unity and under `dotnet test` (`Dotnet~/`).
- **Tests:** 18/18 in Unity (7 settings checks, the Boot camera Play Mode test, 10 GodotSpace tests); `dotnet test` 10/10; console 0 errors, 0 warnings.
- **Export:** `compose.yaml` holds the opt-in `export` and `tools` services. `unity-export/export.sh` is checked to be inert without exactly one target. The export image is not pulled.
- **Left as is:** the template's `Assets/Settings` (URP assets, `InputSystem_Actions.inputactions` and the 2D scene templates) stay until Phases 5 and 7 replace them.

- **Work:**
  - Create the project (made on 6000.3.29f1, moved to 6000.6.11f1 on 2026-12-01) in `axiom_force_unity/AxiomForce` (repo branch `main`) with URP 2D, Input System, TextMeshPro, Vector Graphics, Unity Test Framework and the Pipeline package (as Drift Circuit uses).
  - Set gamma colour space, fixed step 1/60, black clear colour, and 1920×1080 default resolution.
  - Folder layout mirrors `frog_jumper` (`Scripts/actors`, `Scripts/gameplay` and so on), with asmdefs `AxiomForce.Core` (no Unity), `AxiomForce.Runtime`, `AxiomForce.Editor` and the test assemblies.
  - Add AGENTS/CLAUDE rules for the new project, using the existing workspace rules (no commits without permission, docs updates, tests after edits).
  - Add a Docker Compose `export` service, opt-in and inert without a target, matching the existing export rules.
  - Add Graphify settings.
- **Gate:** The project opens and compiles with no errors, `unity command test run` runs an empty suite, and the export service prints usage with no target.

### Phase 3: Engine-free core

**Status: done 2026-12-01, with the test gate narrowed (see below).**
- All 44 files are in `AxiomForce.Core`: 41 identical to Godot, 3 changed by 1 to 3 lines. `parity/tools/Test-CoreSourceDiff.ps1` checks this. Every change, new file and deferral is in `docs/PHASE3_PORT_NOTES.md`.
- **Gate result:** 402 of the 526 NUnit tests pass as Unity EditMode tests (419/419 in the whole Unity run, console clean). The other 124 need code from Phases 6, 7, 13 and 14, so they move there; the notes list each one.
- **The 44-file list was incomplete:** `CampaignProgressionState` and the tests also need the engine-free half of `CharacterProgressionManager` (now a static class in Core; Phase 6 keeps it) and `HttpSaveStore` needs a seam for `AuthManager` (`AuthGateway`; Phase 6 registers into it).
- Built on Unity 6000.6.11f1, the only installed Editor. See "Open decision" in the notes.
- **Sources:** the 44 files with no Godot dependency, including:
  - `OperativeRoster`, `LevelCatalog`, `SaveStore`, `CampaignSettlement`, `LocaleCatalog`, `LocalizedTemplate`, `AccountLinks`, `BrowserAuthPolicy`;
  - the mission `*Progress` classes;
  - the `world/` rules and catalogs;
  - the `world/cities` builders.
- **Work:** Copy them into `AxiomForce.Core`. Change only what Unity cannot compile, and record each change. Point `tests/AxiomForce.Tests` at the copy and run all 526 NUnit tests as Unity EditMode tests.
- **Delivers:** a shared rule layer whose behaviour already matches.
- **Gate (narrowed 2026-12-01):** every NUnit test whose code exists in Core passes (402 of 526). The other 124 are listed in the gates of Phases 6, 7, 13 and 14, and the overall target stays 526 until Phase 14. A source diff against Godot shows only recorded changes (`parity/tools/Test-CoreSourceDiff.ps1`).

### Phase 4: Asset import

**Status: done 2026-12-01. Audio decision made by the owner (2026-12-01): trim in Phase 5.**
- 897 files copied byte-identical to `AxiomForce/Assets/AxiomForce/Resources/assets/` (the same relative path; `res://assets/x` is `Resources/assets/x`); 8 SpriteFrames converted; 22 TMP font assets; `GodotRes.Exists/Load` with a generated index. Details, rules and corrections: `docs/PHASE4_IMPORT_NOTES.md`.
- **Gate:** 0 image or integrity mismatches (`parity/tools/Test-AssetImport.ps1`, `Tests/EditMode/Assets`; Unity 440/440). Audio: identical for all OGG and WAV and for 154 MP3; **66 MP3 clips with an Xing/Info tag are 26 to 75 ms longer in Unity**. The gate was not widened; a test pins the size. Decision and options in the notes ("Audio").
- **Corrections to this phase's text:** the filter is bilinear, not point; mipmaps stay off; no SVG exists under `assets/` (gohud skins are Phase 7); `art_regeneration.json` covers 323 PNGs on disk (213 entries are `skip`, about 130 are website paths); frame layouts come from the SpriteFrames `.tres` files (the JSON has no pivots); the loader (`GodotRes`) was added here, not in Phase 5; the per-language font fallback chains are built at run time by `global.gd` and move to Phase 6/7.

- **Sources:** `assets/` (characters, environments, environment, world, ui, images, cutscenes, speech, audio, music, fonts, icons, narrative, translations, shaders), `docs/ART_REGENERATION.md`, `docs/art_regeneration.json`, `spritecook-assets.json`, and every `.import` file.
- **Work:**
  - Copy assets to the same relative paths under `Assets/AxiomForce/`.
  - An import script reads each Godot `.import` file and applies the matching Unity settings:
    - filter stays bilinear, Godot's default (corrected; see Status);
    - mipmaps off;
    - compression becomes none;
    - loop flags carry over;
    - frame size and pivot come from `ART_REGENERATION.md`.
  - Slice sprite sheets into the same frames with the same frame rates.
  - SVGs: none under `assets/`; the gohud skins are imported in Phase 7.
  - Create dynamic TMP font assets from the same TTFs. The fixed `LocaleSelectorFont` fallback chain is reproduced here; the per-language chains that `global.gd` builds at run time are ported with it (Phase 6/7).
  - Carry `spritecook-assets.json` over unchanged.
  - Keep `assets/ui/input_prompts/` (Kenney, CC0) with its licence README.
  - No new art and no SpriteCook generation: this is a copy, so it needs no credits.
- **Delivers:** every asset in Unity at the exact size.
- **Gate:**
  - An audit script compares every image's size, frame count and pivot with `docs/art_regeneration.json` and finds 0 mismatches.
  - The `ArtRegenerationSpecTests` port passes.
  - Each audio clip's length matches within 1 ms (met for 245 of 311; the 66 tagged MP3 clips are handled in Phase 5).

### Phase 5: Godot behaviour layer
**Status: done 2026-12-03 (not committed).** Done and gated against Godot: tweens, shape drawing and anti-aliasing, textured rectangles, Line2D and Polygon2D, Sprite2D, AnimatedSprite2D, TextureRect drawing, PointLight2D, the two game shaders, text drawing with every Latin-script game font, Label (layout, wrapping, ellipsis, shadow, outlines) and RichTextLabel with the game's BBCode (images, colour, centre, typewriter) and CanvasLayer sorting (screen space, unlit, hidden layers). Phase 5b drawing is complete. Phase 5c physics is done for what the game uses: Godot's own CharacterBody2D motion (`move_and_slide` in both modes, floor snap, one-way platforms, walls and ceilings), AnimatableBody2D moving platforms, Area2D signals and ray and shape queries are ported into Core and match Godot exactly, tick by tick. Rotated shapes inside a body were left out: the game rotates no physics body or collision shape (checked 2026-12-03). Phase 5d particles is done: Godot's CPUParticles2D is ported into Core and every test frame matches Godot pixel for pixel. The camera rig is done: Godot's Camera2D (limits, smoothing, offset, zoom including different x and y, switching cameras) is ported into Core and drives the Unity camera; the gate matches Godot exactly, tick by tick and pixel for pixel. The MP3 trim table is done (2026-12-03): Godot's start and end inside each of the 66 tagged MP3 clips were measured (tag frame + encoder delay + 529 decoder samples at the start; exactly Godot's length), and a generated table (`Resources/AudioTrimTable.txt`) holds them; a test checks every entry against Godot. The audio players and buses are done (2026-12-03, not committed): Godot's AudioServer timing (48 kHz Movie Maker mix, 512-frame steps, resampler, MP3/WAV/OGG end and loop rules) and AudioStreamPlayer/AudioStreamPlayer2D are ported into Core, the Unity players drive AudioSources from that model, and the buses (with Godot's hard limiter on Voice) are applied in code rather than an AudioMixer; the p5_audio gate matches Godot exactly (684 of 684 events at three sizes). The four shared helpers are done (2026-12-03, not committed): `OptionalArt`, `StandInAssets`, `CinematicOwnership` (its rules in Core, the engine side behind `ICinematicUiHost`) and `CampaignArtwork` (its rules in Core as `CampaignArtworkRules`, drawing through `GodotCanvas`); the p5_campaign_art gate draws every helper call and matches Godot within 0.75 percent of pixels at 1920x1080, with the focus numbers exact. Moving the game's sound managers (`UISoundManager`, `CombatSoundManager`, music and voice gain) onto the players is Phase 6 work, where `managers/` is listed. Gap fixes (2026-12-03, not committed): canvas output is converted to 8 bits as Godot's GPU does and blended with straight alpha, and textures are filtered in Godot's row order, so p5_campaign_art is now within 0.09 percent and the texture jobs within 0.1 percent. Audio was fixed the same day: stop and pause fades, gapless loops, and the limiter on every output layout. The buses stay in code (owner left it to Claude). Text glyph edges are left as the plan allows. Thin lines on windows smaller than 1920x1080 are a documented limit. An audio listening screen (Unity menu Axiom Force > Audio Listening Test) is ready for the owner. Details: `docs/PHASE5_NOTES.md`.

- **Sources:**
  - every Godot API use the game code relies on (section 4);
  - shared helpers `OptionalArt.cs`, `StandInAssets.cs`, `CampaignArtwork.cs`, `CinematicOwnership.cs`;
  - shaders `assets/shaders/cyber_dialogue_bubble.gdshader` and `cyber_scanlines.gdshader`.
- **Work:**
  - Build these pieces: `GodotTween`, `GodotBody2D`, `GodotArea2D`, `CanvasLayer` sorting, `Line2DMesh`, `Polygon2DMesh`, `CpuParticles2DPort`, `BbcodeToTmp`, audio buses, camera rig, deferred-call queue and signal helpers.
  - Port the two asset shaders.
  - A sprite material that samples with a point sampler, for the draw sites that set `TextureFilterEnum.Nearest` in Godot (`CodeLevel`, the `*Visual` classes, `WorldHostile`, `PalaceSentry`, `GenePod`, `IsometricMission`, `CampaignArtwork` and others). Textures import bilinear, so the choice is per draw, as in Godot.
  - Make audio playback start and end where Godot's does for MP3 files with an Xing/Info tag (66 clips; Unity keeps 26 to 75 ms of silence that Godot trims). Owner decision (2026-12-01): skip the leading samples using a per-file table (the MP3 files stay byte-identical) and stop at Godot's length. First work out, from the MP3 headers and `parity/reference/audio_lengths_godot.json`, how much Godot drops at the start (tag frame plus encoder delay) and at the end, since Phase 4 only measured the total.
  - `OptionalArt` becomes `GodotRes.Exists` and `GodotRes.Load` (`ResourceLoader.Exists` and `GD.Load` on `res://assets` paths).
  - Test each piece against Godot with small test scenes. Examples:
    - a body jumping and sliding along a wall;
    - each tween transition curve sampled every frame;
    - one Line2D with each joint mode;
    - one particle burst with a fixed seed.
- **Delivers:** a tested layer that lets later phases port game code almost line by line.
- **Gate:** Every test scene's trace and screenshot matches its Godot golden.

### Phase 6: Managers, accounts and saves

**Implementation and Windows parity (2026-12-04).** Boot starts the runtime autoloads in Godot order and starts remembered sign-in after account subscribers are wired. The Phase 5 viewport provides the camera registry. The Godot AI helper belongs to the reference editor tooling. Input prompt bindings and the player-facing sign-in menu belong to their own phases.

The Windows Editor and a Windows Godot 4.7.2 fixture using the original manager and save code shared one disposable Clerk development account. Unity created and advanced the campaign to mission 2 at revision 2. Godot loaded the same campaign and account documents, advanced it to mission 3, and changed its progression. Unity restored the account automatically after restarting Play Mode and read revision 3 with Godot's slot and account documents intact. No backend or schema change was needed.

Windows checks passed with 637 Unity tests, 408 Godot GdUnit4 tests, 55 focused Godot NUnit tests, 10 GodotSpace tests, and 182 backend tests. The re-recorded audio job matched 684 events at each resolution. The app-store guard reported a localhost URL in the source-only scan. Production endpoint setup, native privacy checks and store account-deletion validation remain platform work.

- **Sources:**
  - `managers/`: AuthManager, SessionManager, CharacterProgressionManager, UISoundManager, CombatSoundManager, GainTable, MusicGain, VoiceGain, NeonPulseManager, CampaignProgress, LevelCatalogBridge, LocaleService, `GameManager.gd`, `global.gd`, `NarrativeManager.gd`;
  - `gameplay/GameManager.cs`.
- **Work:**
  - Rewrite the three GDScript autoloads in C#, keeping every function and field.
  - Create singletons in the order from `project.godot`: GameManager, LocaleService, InputPromptService, Global, SessionManager, NarrativeManager, AuthManager, UISoundManager, CharacterProgressionManager, then the camera manager.
  - Keep the same HTTP calls, JSON shapes, Clerk browser sign-in and 7-day remembered sign-in. Store the refresh token with the same storage rules.
  - Keep the rule that headless or test runs never resume the developer's account.
  - Avoid the expression-lambda `Task` error fixed in Godot on 2026-11-29.
  - Run the app-store compliance skill, because this phase touches sign-in and saves.
- **Delivers:** a game that signs in, loads and saves against the same backend.
- **Gate:**
  - A Unity save loads in Godot and a Godot save loads in Unity, on the same account.
  - The backend's 182 tests still pass.
  - The ported manager GdUnit4 tests pass.
  - The per-language font fallback chains match Godot's (`global.gd` `update_font_for_locale`: the locale's Noto font, NotoSansArabic, Cairo; Arabic uses Cairo as the fallback font), built on the TMP font assets from Phase 4.
  - `AuthManager` implements `IAuthorizedSender` and sets `AuthGateway.Sender` at start-up (the Phase 3 seam `HttpSaveStore` uses), and the progression node has a name other than `CharacterProgressionManager`, which stays the static class in Core.
  - Deferred Phase 3 tests pass: `MusicGainTests`, `VoiceGainTests` and the `AuthManager.SessionEnded` test (5 cases, restored into `AccountLinksTests`). Copy them from Godot with the two recorded edits (`GodotReference.Root`, `TestCompat`); `Tests/EditMode/GodotReference.cs`, `GlobalUsings.cs` and `TestCompat.cs` already exist.

### Phase 7: Input, localization and touch
- **Status (2026-12-05): Windows Editor gate passed.** Unity passed 737 tests with zero current console errors. All 39 UI screenshots passed, and 207 prompt, placement and hold events matched across the three viewport sizes. The exhaustive fixtures compare 141 actions and all 17 locales. Physical controller and mobile-device acceptance remain separate. [Verification and release notes](../../HANDOFF.md#unity-phase-7-windows-editor-verification-2026-12-05)
- **Sources:** `input/` (ControllerGlyphCatalog, InputActionDefaults, InputGlyphText, InputPromptBinding, InputPromptService), `ui/InputBootstrap.cs`, `ui/touch/` (TouchActionButton, TouchControls, TouchLayout), the gohud add-on parts those use, the translation CSVs and JSON, and `docs/localization/`.
- **Work:**
  - Use the existing Input System asset with every effective action and binding, including the 0.5 default deadzone and the applied 0.25 isometric and 0.20 world overrides.
  - Keep glyph selection for Xbox 360, Xbox One, Series X|S, PS5 and Switch 2, with text for keyboard and generic controllers.
  - Port the CSV loader with the same key lookup, fallback language and subtitle bindings.
  - Rebuild the gohud widgets the game uses as uGUI prefabs from the same SVG skins.
  - Rebuild the touch layout with the same positions and safe-area handling.
- **Gate:**
  - Every localization key resolves to the same text in every language.
  - Glyph screenshots match for each controller family.
  - The touch layout matches on phone and tablet aspect ratios.
  - Deferred Phase 3 tests pass: `ControllerGlyphCatalogTests`, `InputPromptFamilyTests` and `TouchLayoutTests` (70 tests; two of the files use `Godot` types and need Unity equivalents).

### Phase 8: Menus and front-end screens

- **Status (2026-12-05, committed):** Passed on Windows. Four fixture jobs (`p8_menu`, `p8_selectors`, `p8_transitions`, `p8_screens`) match Godot at 1920x1080, 2400x1080 and 1600x1200: traces and events exactly, screenshots within measured limits (at most 3.2%, 5.0%, 1.3% and 8.3% of pixels differ by more than 32 in a channel, mostly from text rendering). The eight guest input checkpoints match at all three sizes. Follow-up fixes added `ArabicShaper` for TMP, `CyberDropdownItem` 4 px hover shift, `CyberDropdownBody.PlaceList()`, `FrontEndScreen.AllowDisabledFocus` / `UIButtonSoundBinding` disabled-focus hover sound, `ServiceEndpoints.json` (clearing the `AccountLinks.cs:14` localhost release fallback), and `<RollForward>Major</RollForward>` on `GodotSpace.Tests.csproj`.
  [Verification](../../HANDOFF.md#unity-phase-8-front-end-2026-12-05)

- **Scenes:** `scenes/main_menu/`: game_home, main_menu, story_intro, level_selection, character_selection, operative_upgrade_screen, leaderboard, loading_screen, deployment_cutscene, falling_character. Also `scenes/gameplay/pause_menu.tscn`.
- **Scripts:**
  - `main_menu/`: all 16 files, including `deployment_cutscene.gd`, `deployment_stage.gd`, `leaderboard.gd`, `level_selection.gd` and `deployment_scan.gdshader`;
  - `ui/`: LoadingScreen, `loading_screen.gd`, `animated_menu_backdrop.gd`, `audio_options.gd`, TitleLogo, CyberButton, CyberDropdown, CyberCircularSpinner, ShogunArtPreview and GameOverUI;
  - `gameplay/`: `pause_menu.gd` and `pause_menu.gdshader`;
  - `actors/`: FallingCharacter and FallingTurtle.
- **Work:**
  - A `.tscn`-to-prefab converter reads Control nodes (type, anchors, offsets, size flags, theme overrides, fonts, colours, textures) and writes uGUI prefabs. Containers (VBox, HBox, Margin, Grid) become our own layout components that reproduce Godot's container maths, not Unity's LayoutGroups, whose rounding differs.
  - Screens built in code are ported line by line through the behaviour layer.
  - Keep menu navigation order, focus, sounds and transitions.
- **Gate:** Every screen and state (focused button, open dropdown, signed in or out, each operative selected) matches its golden at all three test resolutions. The keyboard, gamepad and touch navigation paths give the same focus order.

### Phase 9: Player, operatives and HUD
- **Status (2026-12-05, not committed):** Passed on Windows. Implemented `OperativeProfile` / `OperativeRegistry` (`Core/actors/`), `OperativeVisuals`, `BaseCharacter`, `CyberShogun`, `MainCharacter`, `PalaceOperative`, `CharacterSpawner`, `Collectable`, `FinishLine`, `SegmentedStatBar`, `SquadStrip`, `CyberCombatHud`, `CyberVictoryScorecard`, `MissionSummaryUI`, `DialogueUI`, `CyberDialogueBubble`, and `Phase9Prefabs` (all 8 actor/trigger/UI prefabs under `Resources/Phase9/`). Parity jobs `p9_player` and `p9_hud` match Godot at `1920x1080`, `2400x1080`, and `1600x1200`: `p9_hud` passes `frames 3/3` (worst `2.63%`), `trace ok`, `events ok`; `p9_player` passes `frames 3/3` (worst `0.22%`), `events ok`, and exact `pos`/`vel`/`floor`/`wall`/`hp` traces (1 animation-name diff on tick 20 `default` vs `idle`).
- **Scenes:** cyber_shogun, main_character, palace_operative, cyber_combat_hud, collectable, finish, `scenes/ui/CyberDialogueBubble`, cyber_victory_scorecard.
- **Scripts:**
  - `actors/`: BaseCharacter, CyberShogun, MainCharacter, OperativeProfile, OperativeVisuals, PalaceOperative, `character_spawner.gd`;
  - `ui/`: CyberCombatHud, SquadStrip, SegmentedStatBar, CyberVictoryScorecard, MissionSummaryUI, DialogueUI, CyberDialogueBubble;
  - `gameplay/`: `collectable.gd`, `finish.gd`.
- **Work:**
  - Port the controller on top of `GodotBody2D`: katana combo, blade dash, parry, wall slide, wall jump and shield regen.
  - Port all six operatives' stats and abilities from `OperativeProfile`, and animation states and frame timing from `OperativeVisuals`.
  - Port the HUD, combo text, squad strip and S/A/B scorecard.
- **Gate:** For a set of input timelines (run, jump, double jump, wall jump, dash, each attack, each ability, each operative), traces match Godot every tick within 0.5 px, and HUD screenshots match.

### Phase 10: Enemies, hazards and bosses
- **Status (2026-12-05, not committed):** Passed on Windows. Implemented `CyberDrone2D`, `PalaceSentry`, `CyberBossMech2D`, `CyberBossMissile2D`, `CyberHazardFloor2D`, `CyberLaserGrid2D`, `MissionInterlock2D`, `IFortressBossController`, `CampaignBossBase`, `SweptCampaignProjectile`, all 6 later campaign bosses (`AeroCenturionBoss2D`, `BastionPraetorBoss2D`, `IgnisColossusBoss2D`, `NexusOverseerBoss2D`, `SpireSentinelBoss2D`, `VoidCommanderBoss2D`) and their 6 swept projectiles, `CyberCombatHud.BindBoss`, and `Phase10Prefabs` (all 5 prefabs under `Resources/Phase10/`). Parity job `p10_bosses` passes `frames 3/3` (worst `0.2525%` at `1920x1080`, `0.2021%` at `2400x1080`, `0.1709%` at `1600x1200`), `events ok` (4 events), and `0` trace diffs on `Camera`, `CyberBossMech2D`, `CyberBossMech2D/Sprite2D`, `CyberHazardFloor2D/HazardArea`, and `CyberLaserGrid2D/HazardArea`; `CyberDrone2D` uses deterministic `_elapsed * 4.0f` hover bobbing in Unity whereas Godot's `CyberDrone2D` uses wall-clock `Time.GetTicksMsec()`.
- **Scenes:** cyber_drone_2d, cyber_boss_mech_2d, cyber_boss_missile_2d, cyber_hazard_floor_2d, cyber_laser_grid_2d.
- **Scripts:**
  - `actors/`: CyberDrone2D, CyberBossMech2D, PalaceSentry, the six later bosses (AeroCenturion, BastionPraetor, IgnisColossus, NexusOverseer, SpireSentinel, VoidCommander) and their projectiles (AeroMissile2D, PraetorPlasmaBolt2D, FoundrySlagBall2D, NexusPulseBolt2D, SpirePlasmaBolt2D, VoidPlasmaSlash2D), and ICampaignProjectile;
  - `gameplay/`: CyberBossMissile2D, CyberHazardFloor2D, CyberLaserGrid2D, MissionInterlock2D.
- **Work:** Port AI, attack patterns, phase changes (including Vanguard-X Overdrive Rage), hitboxes and cycle timings. Any randomness uses the same seeds and the same random-number algorithm as Godot, so patterns match.
- **Gate:** Each enemy and boss, run against a fixed input timeline, gives matching traces, projectile spawns and phase-change ticks.

### Phase 11: Act I, missions 1 to 4
- **Status (2026-12-05, not committed):** Passed on Windows. Ported `CodeLevel`, `PalacePlatform`, `PalaceMovingPlatform`, `PalaceObjective`, `AbilityGate`, `RecruitBeat`, `SkylineBackdrop`, `MissionSpeechQueue`, `WildfireText`, `IFiniteCombatHost`, `PalaceMission` (`level1`), `ConcreteWildfireMission` + Wildfire helpers (`level2`), `NeonRustMission` + `NeonRustVisual` (`level3`), and `ShatteredAegisMission` + Aegis helpers (`level4`). Generated `Assets/AxiomForce/Scenes/Gameplay/level1.unity`–`level4.unity` via `Phase11Scenes` and registered them in `EditorBuildSettings`. Parity job `p11_missions` passes `0 with differences` across `1920x1080` (`0.0708%`), `2400x1080` (`0.5456%`), and `1600x1200` (`0.5081%`), with `trace ok` and `events ok`.
- **Missions:** 1 Ghost in the Gridlock, 2 The Concrete Wildfire, 3 Neon Rust and Data Dust, 4 Shattered Aegis (`level1` to `level4`).
- **Scripts:**
  - `gameplay/`: CodeLevel, PalaceMission, PalacePlatform, PalaceMovingPlatform, PalaceObjective, AbilityGate, RecruitBeat, SkylineBackdrop, MissionSpeechQueue, EnglishSpeechCatalog;
  - ConcreteWildfireMission and the Wildfire pieces (Artillery, Battery, Encounter, Gunner, RescueGroup, Round, Text, Visual);
  - NeonRustMission and NeonRustVisual;
  - ShatteredAegisMission and the Aegis pieces (BossController, Civilian, Device, Dialogue, Vent, Visual).
- **Work:** Port `CodeLevel` first. Then each mission with its `AddPlatform` and placement numbers unchanged, passed through `GodotSpace`. Keep checkpoints, objectives, memory fragments, recruit beats, speech queue timing and world bounds.
- **Gate:**
  - A full recorded playthrough of each mission matches Godot's trace.
  - Screenshots at each checkpoint match.
  - The mission's GdUnit4 tests, ported, pass.

### Phase 12: Missions 5 to 12 and Act screens
- **Status (2026-12-05, not committed):** Passed on Windows. Ported `LaterCodeLevel`, `LaterEnvironmentView`, `CoolantVent`, `NamesDialogue`, `RecoveryTerminal`, `RegistryScanner`, `NamesWithoutNumbersMission` (`level5`), `GenePod`, `CyberGraveMission` (`level6`), `StandardLaterMission<TProgress, TBoss>`, `FoundryForgeMission` (`level7`), `StratosDocksMission` (`level8`), `SpireOuterHullMission` (`level9`), `CyberNexusMission` (`level10`), `ApexBastionMission` (`level11`), `JudgmentDayMission` (`level12`), `ActIIEndScreen` (`act_ii_end_screen`), and `ActIIIStartScreen` (`act_iii_start_screen`), plus `ILaterMissionProgress`, `MissionInterlock2D.SetSpawnPosition`, `CyberCombatHud.BindCampaignBoss`, `CampaignBossBase.SetSpawnPosition`, and `CodeLevel.CompleteMission` Act II/Campaign scorecard routing. Generated `Assets/AxiomForce/Scenes/Gameplay/level5.unity`–`level12.unity` and `Assets/AxiomForce/Scenes/UI/act_ii_end_screen.unity` / `act_iii_start_screen.unity` via `Phase12Scenes` and registered them in `EditorBuildSettings`. Parity job `p12_later` passes `0 with differences` across `1600x1200` (`0.0%`), `1920x1080` (`0.0%`), and `2400x1080` (`0.0019%`), with `trace ok` and `events ok`, and Unity EditMode + PlayMode passed `836/836` (`consoleErrors: 0`).
- **Missions:** 5 Names Without Numbers, 6 Cyber-Grave Labs, 7 The Foundry Forge, 8 Stratos Docks, 9 Spire Outer Hull, 10 The Cyber-Nexus, 11 The Apex Bastion, 12 Judgment Day (`level5` to `level12`). Also `scenes/ui/act_ii_end_screen` and `act_iii_start_screen`.
- **Scripts:**
  - `gameplay/`: LaterCodeLevel, LaterEnvironmentView, ProtectedCrossing, CoolantVent;
  - Mission 5: NamesWithoutNumbersMission, NamesDialogue, RecoveryTerminal, RegistryScanner;
  - Mission 6: CyberGraveMission, GenePod;
  - Missions 7 to 12: FoundryForgeMission, StratosDocksMission, SpireOuterHullMission, CyberNexusMission, ApexBastionMission, JudgmentDayMission;
  - `ui/`: ActIIEndScreen, ActIIIStartScreen.
- **Work:** Same method as Phase 11.
- **Gate:** Same as Phase 11, for each mission.

### Phase 13: Cutscenes
- **Status (2026-12-05, not committed):** Passed on Windows. Ported `CutsceneStageBase`, `CutsceneOverlayBase`, `CampaignCutsceneStageBase`, `CueDrivenCutsceneOverlayBase`, `ActIIOpening` + `ActIIStage`, all 7 mission-embedded intro/aftermath pairs (`ConcreteWildfireIntro`/`WildfireStage`, `WildfireAftermath`/`WildfireAftermathStage`, `NeonRustIntro`/`NeonRustStage`, `NeonRustAftermath`/`NeonRustAftermathStage`, `ShatteredAegisIntro`/`ShatteredAegisStage`, `TokyoRemembers`/`TokyoStage`, `NamesWithoutNumbersAftermath`/`NamesWithoutNumbersAftermathStage`), and all 14 standalone cutscene pairs (`CyberGrave`, `FoundryForge`, `StratosDocks`, `SpireOuterHull`, `CyberNexus`, `ApexBastion`, `JudgmentDay`). Generated all 15 `.unity` scenes under `Assets/AxiomForce/Scenes/Cutscenes/` via `Phase13Scenes` and registered them in `EditorBuildSettings`. Ported deferred Phase 3 metadata/transition checks into `Phase13CutsceneMetadataTests`. Parity job `p13_cutscenes` passes `0 with differences` across `1600x1200` (`0.0147%`), `1920x1080` (`0.009%`), and `2400x1080` (`0.0072%`), with `trace ok` and `events ok`, and Unity EditMode + PlayMode passed `870/870` (`182.04s`, `consoleErrors: 0`).
- **Scenes:** all 15 in `scenes/cutscenes/`: act_ii_opening, and the intro and aftermath for cyber_grave, foundry_forge, stratos_docks, spire_outer_hull, cyber_nexus, apex_bastion and judgment_day.
- **Scripts:**
  - every `*Intro`, `*Aftermath`, `*Stage` and `*AftermathStage` in `ui/`;
  - ActIIOpening, ActIIStage, ConcreteWildfireIntro, NeonRustIntro, ShatteredAegisIntro, WildfireAftermath, NeonRustAftermath, NamesWithoutNumbersAftermath, TokyoRemembers, TokyoStage, WildfireStage;
  - `gameplay/SpeechPaths.cs`;
  - the speech and subtitle data.
- **Work:** Port each stage's layer positions, parallax, camera moves, tweens, speech clip order and subtitle timings. Keep skip and the hand-back to gameplay.
- **Gate:**
  - Screenshots every 0.5 s match the goldens, and the speech and subtitle event logs match frame by frame.
  - Deferred Phase 3 tests pass: `ActTransitionTests` and the 13 intro and aftermath fixtures (42 tests).

### Phase 14: Open world and city operations
- **Status (2026-12-06, not committed):** Passed on Windows. Ported `WorldText`, `WorldNavigation`, `WorldChunkView`, `WorldConversationPanel`, `WorldMap`, `ExplorationPlayer`, `WorldHostile`, `WorldEncounterController`, `NeoKyotoWorld` (`Assets/AxiomForce/Scenes/World/neo_kyoto.unity`), `IsometricOperative`, `IsometricPurgeDrone`, `IsometricLevelObjective`, `IsometricSweepBeam`, `IsometricMission` (`isometric_operative.unity` + `Resources/Phase14/isometric_operative.prefab`), `CityOperationMission`, `BeaconOperationMission`, and all 6 city operation missions (`BeirutBroadcastTowerMission`, `DubaiSaltPlantMission`, `HonoluluPumpingStationMission`, `KyotoKamoLocksMission`, `LuandaPowerStationMission`, `MumbaiViaductGridMission`) via `Phase14Scenes`, registered in `EditorBuildSettings`. Restored the deferred Phase 3 test `WeatherState_CyclesPredictablyAcrossFortyEightMinutePeriod` in `Phase14SceneTests`. Parity job `p14_world` passes `0 with differences` across `1600x1200` (`0.0%`), `1920x1080` (`0.0%`), and `2400x1080` (`0.0%`), with `trace ok` and `events ok`, and Unity EditMode + PlayMode passed `884/884` (`184.91s`, `consoleErrors: 0`).
- **Scenes:** `scenes/world/neo_kyoto.tscn`. Also isometric_operative and the six city operation scenes: beirut_broadcast_tower, dubai_salt_plant, honolulu_pumping_station, kyoto_kamo_locks, luanda_power_station, mumbai_viaduct_grid.
- **Scripts:**
  - `world/`: ExplorationPlayer, NeoKyotoWorld, WorldChunkView, WorldConversationPanel, WorldEncounterController, WorldHostile, WorldMap, WorldNavigation, WorldText (the engine-free world files were ported in Phase 3);
  - `actors/`: IsometricOperative, IsometricPurgeDrone;
  - `gameplay/`: IsometricMission, IsometricLevelObjective, IsometricSweepBeam, BeaconOperationMission, CityOperationMission, and each city mission (Beirut, Dubai, Honolulu, Kyoto Kamo Locks, Luanda, Mumbai).
- **Work:**
  - Port chunk streaming, the top-down player, navigation, the 16 regions, encounter waves, and the eight playable quests in Little Tokyo and Concrete Wards.
  - Keep the class name `NeoKyotoWorld` for save compatibility.
  - The 14 data-only regions stay data-only, as they are in Godot.
- **Gate:**
  - A world save made in Godot loads in Unity at the same position and quest state.
  - Each quest's recorded run matches.
  - Each city operation matches like a mission.
  - Deferred Phase 3 test passes: the `NeoKyotoWorld` weather-cycle test (1 test), restored into `WorldExpansionPhase3Tests`. With it, all 526 NUnit tests run in Unity.

### Phase 15: Platforms, exports and sign-off
- **Work:**
  - Set up Docker export targets for Windows, Linux, web, Android and macOS, plus the iOS handoff, following the same rules as the Godot exporter (explicit target, exclusive, no GitHub Actions exports).
  - Run the app-store compliance skill and guard.
  - Finish porting the 408 GdUnit4 tests to PlayMode tests.
  - Run a full side-by-side parity review of all 61 scenes and record every remaining difference.
  - The owner then decides whether to retire the Godot project.
  - Update the export image: `compose.yaml` and `unity-export/README.md` still pin `unityci/editor:ubuntu-6000.3.29f1-linux-il2cpp-4`, which no longer matches the project (6000.6.11f1). First check that a GameCI `6000.6.11f1` tag exists, then change both. Not done before this phase, so no multi-GB image is pulled early.
- **Gate:** All tests pass (526 core, 408 ported, 182 backend), every scene has passed its parity gate, and the owner approves.

## 7. Order and dependencies

```
1 ─ 2 ─ 3 ─ 4 ─ 5 ─┬─ 6 ─ 7 ─ 8
                   └─ 9 ─ 10 ─ 11 ─ 12 ─ 13 ─ 14 ─ 15
```

Phases 6–8 (front end) and 9–10 (actors) can run in parallel once Phase 5 is done. Missions need both branches.

## 8. Risks and open questions

- **`move_and_slide` behaviour.** Godot's slide algorithm has many edge cases (floor snap on slopes, max slides, safe margin). If traces drift, the fix is to port the algorithm from Godot's MIT-licensed source rather than tune by eye.
- **Tween and easing.** Godot's transition formulas must be copied exactly. Unity easing libraries use different curves.
- **Random numbers.** Godot's `RandomNumberGenerator` (PCG32) must be ported so seeded patterns match. `UnityEngine.Random` cannot be used for gameplay.
- **Text rendering.** TMP SDF text will not match Godot's font rasteriser pixel for pixel. Glyph positions and sizes must match; edge pixels are an allowed difference.
- **SVG.** Vector Graphics may tessellate differently. If differences show, pre-rasterise each SVG at the size Godot imported it.
- **gohud.** It is a Godot-only add-on. Only the widgets the game uses are rebuilt.
- **mp3 timing.** Decoder start delay can differ by a few milliseconds. Speech is checked by event timing, not by waveform.
- **Clerk on mobile.** The browser callback must be rechecked on Android and iOS under Unity.
- **Size.** About 47,000 lines and 61 scenes. Each phase is a separate task with its own approval. Phases 11 to 14 are the largest.

## Appendix: every scene and script, by phase

Scenes (61):

| Phase | Scenes |
|---|---|
| 8 | main_menu/*: game_home, main_menu, story_intro, level_selection, character_selection, operative_upgrade_screen, leaderboard, loading_screen, deployment_cutscene, falling_character; gameplay/pause_menu |
| 9 | gameplay/cyber_shogun, main_character, palace_operative, cyber_combat_hud, collectable, finish; ui/CyberDialogueBubble, cyber_victory_scorecard |
| 10 | gameplay/cyber_drone_2d, cyber_boss_mech_2d, cyber_boss_missile_2d, cyber_hazard_floor_2d, cyber_laser_grid_2d |
| 11 | gameplay/level1–level4 |
| 12 | gameplay/level5–level12; ui/act_ii_end_screen, act_iii_start_screen |
| 13 | cutscenes/* (15) |
| 14 | world/neo_kyoto; gameplay/isometric_operative, beirut_broadcast_tower, dubai_salt_plant, honolulu_pumping_station, kyoto_kamo_locks, luanda_power_station, mumbai_viaduct_grid |

Scripts (252), by folder:

| Folder | Phase: files |
|---|---|
| actors (27) | 3: ICampaignProjectile. 8: FallingCharacter, FallingTurtle. 9: BaseCharacter, CyberShogun, MainCharacter, OperativeProfile, OperativeVisuals, PalaceOperative, character_spawner.gd. 10: CyberDrone2D, CyberBossMech2D, PalaceSentry, AeroCenturionBoss2D, AeroMissile2D, BastionPraetorBoss2D, PraetorPlasmaBolt2D, IgnisColossusBoss2D, FoundrySlagBall2D, NexusOverseerBoss2D, NexusPulseBolt2D, SpireSentinelBoss2D, SpirePlasmaBolt2D, VoidCommanderBoss2D, VoidPlasmaSlash2D. 14: IsometricOperative, IsometricPurgeDrone |
| gameplay (80) | 3: AegisProgress, ApexBastionProgress, CyberGraveProgress, FoundryProgress, ILaterMissionProgress, JudgmentDayProgress, NamesProgress, NeonRustProgress, NexusProgress, ProtectedCrossing, SpeechPaths, SpireProgress, StratosProgress, WildfireProgress. 5: OptionalArt, StandInAssets. 6: GameManager.cs. 8: pause_menu.gd, pause_menu.gdshader. 9: collectable.gd, finish.gd. 10: CyberBossMissile2D, CyberHazardFloor2D, CyberLaserGrid2D, MissionInterlock2D. 11: CodeLevel, PalaceMission, PalacePlatform, PalaceMovingPlatform, PalaceObjective, AbilityGate, RecruitBeat, SkylineBackdrop, MissionSpeechQueue, EnglishSpeechCatalog, ConcreteWildfireMission, WildfireArtillery, WildfireBattery, WildfireEncounter, WildfireGunner, WildfireRescueGroup, WildfireRound, WildfireText, WildfireVisual, NeonRustMission, NeonRustVisual, ShatteredAegisMission, AegisBossController, AegisCivilian, AegisDevice, AegisDialogue, AegisVent, AegisVisual, IFiniteCombatHost. 12: LaterCodeLevel, LaterEnvironmentView, CoolantVent, NamesWithoutNumbersMission, NamesDialogue, RecoveryTerminal, RegistryScanner, CyberGraveMission, GenePod, FoundryForgeMission, StratosDocksMission, SpireOuterHullMission, CyberNexusMission, ApexBastionMission, JudgmentDayMission. 14: IsometricMission, IsometricLevelObjective, IsometricSweepBeam, BeaconOperationMission, CityOperationMission, BeirutBroadcastTowerMission, DubaiSaltPlantMission, HonoluluPumpingStationMission, KyotoKamoLocksMission, LuandaPowerStationMission, MumbaiViaductGridMission |
| input (5) | 7: ControllerGlyphCatalog, InputActionDefaults, InputGlyphText, InputPromptBinding, InputPromptService |
| main_menu (16) | 8: BrowserSignInUI, CharacterSelection, GameHome, MainMenu, MenuAuthUI, MenuBackgroundManager, MenuInputManager, MenuSessionUI, MenuSettingsManager, OperativeUpgradeScreen, StoryIntro, deployment_cutscene.gd, deployment_scan.gdshader, deployment_stage.gd, leaderboard.gd, level_selection.gd. (A stray tracked file named ``MenuInputManager.cs` `` with a trailing backtick is not ported; Phase 1 checks what it is.) |
| managers (23) | 3: AccountLinks, BrowserAuthPolicy, CampaignSettlement, LevelCatalog, LocaleCatalog, LocalizedTemplate, OperativeRoster, SaveStore. 6: AuthManager, SessionManager, CharacterProgressionManager, UISoundManager, CombatSoundManager, GainTable, MusicGain, VoiceGain, NeonPulseManager, CampaignProgress, LevelCatalogBridge, LocaleService, GameManager.gd, NarrativeManager.gd, global.gd |
| testing (2) | 1: ArrivalSnapshotProbe, AegisArrivalSnapshotProbe |
| ui (66) | 5: CampaignArtwork, CinematicOwnership. 7: InputBootstrap. 8: LoadingScreen, loading_screen.gd, animated_menu_backdrop.gd, audio_options.gd, TitleLogo, CyberButton, CyberDropdown, CyberCircularSpinner, ShogunArtPreview, GameOverUI. 9: CyberCombatHud, SquadStrip, SegmentedStatBar, CyberVictoryScorecard, MissionSummaryUI, DialogueUI, CyberDialogueBubble. 12: ActIIEndScreen, ActIIIStartScreen. 13 (44): ActIIOpening, ActIIStage, ApexBastionAftermath, ApexBastionAftermathStage, ApexBastionIntro, ApexBastionStage, ConcreteWildfireIntro, CyberGraveAftermath, CyberGraveAftermathStage, CyberGraveIntro, CyberGraveStage, CyberNexusAftermath, CyberNexusAftermathStage, CyberNexusIntro, CyberNexusStage, FoundryForgeAftermath, FoundryForgeAftermathStage, FoundryForgeIntro, FoundryForgeStage, JudgmentDayAftermath, JudgmentDayAftermathStage, JudgmentDayIntro, JudgmentDayStage, NamesWithoutNumbersAftermath, NamesWithoutNumbersAftermathStage, NeonRustAftermath, NeonRustAftermathStage, NeonRustIntro, NeonRustStage, ShatteredAegisIntro, ShatteredAegisStage, SpireOuterHullAftermath, SpireOuterHullAftermathStage, SpireOuterHullIntro, SpireOuterHullStage, StratosDocksAftermath, StratosDocksAftermathStage, StratosDocksIntro, StratosDocksStage, TokyoRemembers, TokyoStage, WildfireAftermath, WildfireAftermathStage, WildfireStage |
| ui/touch (3) | 7: TouchActionButton, TouchControls, TouchLayout |
| world (23) | 3: AccessibilityProfile, CampaignProgressionState, DistrictState, EndgameContentCatalog, QuestModels, WorldCatalog, WorldContentCatalog, WorldDefinition, WorldDialogueCatalog, WorldGeneration, WorldPerformanceBudget, WorldQuestRules, WorldSave, WorldTransactionService. 14: ExplorationPlayer, NeoKyotoWorld, WorldChunkView, WorldConversationPanel, WorldEncounterController, WorldHostile, WorldMap, WorldNavigation, WorldText |
| world/cities (7) | 3: BeirutCity, CityBuilder, DubaiCity, HonoluluCity, KyotoCity, LuandaCity, MumbaiCity (data); rendered in 14 |

Before Phase 1 starts, a script regenerates this appendix from `git ls-files` and fails if any scene or script is missing or listed twice.
