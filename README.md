# Axiom Force (Unity)

This is the Unity rebuild of Axiom Force. It must match the Godot game in `../frog_jumper` exactly: every position, design, timing value and rule. Only the code may differ.

Phase 6 adds the persistent managers to `Boot`. The account service uses Clerk browser approval and the existing accounts API for campaign slots, progression, and settings. Set `AXIOM_API_BASE_URL` before starting the game to select a different API endpoint, including the `/api` suffix. On Windows the current user can resume a remembered sign-in under the server's seven-day refresh policy. Headless and Unity test runs skip automatic sign-in and credential storage.

Run `Boot` in the Windows Editor and use the title input to open the main menu. Use the profile panel to sign in, then start or continue a campaign. New Campaign opens deployment and the mission briefing. Mission and world paths that lack an enabled Unity scene lead to loading recovery with a Return to Main Menu button. Use the isolated Clerk development flow for live save checks. [Clerk development flow](../axiom_force_website/playwright/README.md)

Regenerate the Phase 8 screen prefabs with **Axiom Force > Phase 8 > Convert Godot menus**. Runtime routes use the generated prefabs under `Resources/FrontEnd`. The Editor converter reads the sibling Godot reference. The Windows parity gate passed on 2026-12-05: four fixture jobs match Godot at three sizes, with measured screenshot limits, and the input checkpoints match. [Phase 8 status](docs/UNITY_CONVERSION_PLAN.md#phase-8-menus-and-front-end-screens) · [Run the comparisons](parity/README.md#phase-8-front-end)

Phase 7 passed Windows Editor parity. Boot displays the GoHUD prompt banner while the shared action service supplies keyboard, mouse, controller, and touch input. Scene owners can instantiate the platformer, isometric, or world touch overlay and bind stable subtitle cues to the active locale. [Phase 7 verification](docs/UNITY_CONVERSION_PLAN.md#phase-7-input-localization-and-touch)

Status (2026-12-03): Phase 5 (Godot behaviour layer) is done (not committed). Later the same day, canvas colours were made to blend and filter as Godot's GPU does: 8-bit output conversion, straight-alpha blending, and bilinear filtering in Godot's row order, so drawn art now matches Godot within 0.1% of pixels (PHASE5_NOTES 5h to 5j). Audio stops and pauses fade as in Godot, loops are gapless, and *Axiom Force > Audio Listening Test* in the Unity menu opens a screen for listening checks (5k). The port covers: tweens, shape drawing, anti-aliasing, textured rectangles, Line2D/Polygon2D, Sprite2D, AnimatedSprite2D, TextureRect drawing, PointLight2D, the two game shaders, text drawing (all Latin-script game fonts) Label (layout, wrapping, ellipsis, shadow, outlines) , RichTextLabel (button images, colour, centre, typewriter), CanvasLayer sorting, Godot's 2D physics (CharacterBody2D motion, AnimatableBody2D platforms, Area2D signals, ray and shape queries; ported from Godot, not Unity Physics2D) , CPUParticles2D (Godot's random generator and emitter ported; every test frame identical to Godot) and the Camera2D rig (`GodotCamera2D` and `GodotViewport`: limits, smoothing, offset, zoom with different x and y, switching cameras; trace and frames identical to Godot) are ported and match Godot ([docs/PHASE5_NOTES.md](docs/PHASE5_NOTES.md)); the camera rig is pushed (`a625095`, `5473cce`). The MP3 trim table is built but not committed: `GodotMp3Gapless` reads each tagged MP3's LAME tag, the Editor writes `Resources/AudioTrimTable.txt` (66 entries, rebuilt after MP3 imports or from *Axiom Force > Rebuild Audio Trim Table*), and `GodotAudioTrim.TryGet` gives the audio player Godot's start sample and length. The audio players are built too (not committed): `GodotAudioStreamPlayer` and `GodotAudioStreamPlayer2D` follow a port of Godot's audio timing, so `playing`, the playback position and `finished` match Godot exactly (the `p5_audio` gate: 684 of 684 events at three sizes), and `GodotAudio` holds the buses (Master, SFX, Music, Voice with Godot's -1 dB limiter; `GodotAudio.SetBusVolumeDb` for the volume slider), applied in code instead of a Unity AudioMixer. The four shared helpers (`OptionalArt`, `StandInAssets`, `CinematicOwnership`, `CampaignArtwork`) are ported (2026-12-03) and gated by `p5_campaign_art`. Earlier status (2026-12-01): Phases 1 (parity harness), 2 (Unity project setup), 3 (engine-free core: 44 files in `AxiomForce.Core`, 402 ported tests; [docs/PHASE3_PORT_NOTES.md](docs/PHASE3_PORT_NOTES.md)) and 4 (asset import: 897 Godot assets in `Resources/assets`, `GodotRes` loader, 8 SpriteFrames, TMP fonts; [docs/PHASE4_IMPORT_NOTES.md](docs/PHASE4_IMPORT_NOTES.md)) are done. The owner decided that the 66 tagged MP3 clips (26 to 75 ms longer in Unity than in Godot) are trimmed in Phase 5's audio player, with the files left byte-identical. The Editor is 6000.6.11f1 (owner decision, 2026-12-01; Drift Circuit stays on 6000.3.29f1).

- **Unity project:** [AxiomForce/](AxiomForce/), Unity 6000.6.11f1 with URP 2D.
  - Open it with `unity open AxiomForce`, or from Unity Hub, where it is listed as "AxiomForce".
  - Settings come from `Assets/AxiomForce/Editor/ProjectSetup.cs`.
- **Tests:**
  - Unity: `unity command test run --mode all --async-tests true --project-path AxiomForce`, then `unity command test status --project-path AxiomForce`.
  - .NET: `dotnet test "shared/GodotSpace/Dotnet~/Tests/GodotSpace.Tests.csproj"`.
- **Exports:** [unity-export/README.md](unity-export/README.md), opt-in and owner-approved only.

- Parity harness: [parity/README.md](parity/README.md); rules and results: [docs/PARITY_HARNESS.md](docs/PARITY_HARNESS.md).
- Draw order and collision layers: [docs/DRAW_ORDER.md](docs/DRAW_ORDER.md).
- Coordinate converter: `shared/GodotSpace/`, a local Unity package also built by plain .NET from `Dotnet~/`.

- Plan: [docs/UNITY_CONVERSION_PLAN.md](docs/UNITY_CONVERSION_PLAN.md) (15 phases, parity rules, and a scene and script appendix).
- Repository:
  - This folder holds the game's git repo (`origin` is GitHub `knandakumar25/frog_jumper`, branch `main`). It moved here from `../frog_jumper` on 2026-11-29.
  - `../frog_jumper` is now a plain folder with no git, kept as the Godot reference.
  - **Sparse checkout:** `main` still tracks the Godot files, so this folder uses a non-cone sparse checkout that holds only the Unity rebuild's paths. Without it, `git status` lists about 8,500 Godot files as deleted. It is local configuration, not stored in the repo. In a new clone, run:
    `git sparse-checkout set --no-cone /README.md /.gitignore /.gitattributes /compose.yaml /AxiomForce/ /shared/ /parity/ /unity-export/ /docs/UNITY_CONVERSION_PLAN.md /docs/PARITY_HARNESS.md /docs/DRAW_ORDER.md`
  - When you add a new top-level path, add it to the sparse patterns first with `git sparse-checkout add <path>`, and check it doesn't clash with a Godot file (`git ls-tree -r --name-only HEAD`).
  - Until the first Unity commit, `git status` lists the Godot files as deleted. Commit nothing without the owner's permission.
- Engine: Unity 6000.6.11f1 (Drift Circuit uses 6000.3.29f1).

Phase 15 (started 2026-12-06): export image updated to Unity 6000.6.11f1, with `macos` and `ios` export targets added (see `unity-export/README.md`). The Android package name, iOS bundle identifier and signing IDs are not set yet; they are deferred until the owner has them.

## Accounts server and Godot reference (2026-12-07)

- `accounts/` is the Express accounts API and PostgreSQL stack (`docker compose up -d` there; `docker compose exec -T backend npm test`). Copy `.env.example` to `.env` first.
- `reference/godot/` (local, not in Git) is the copy of the Godot game that tests and import tools read.
- The sparse checkout also needs `/accounts/` and `/docs/PHASE15_PARITY_REPORT.md`.
