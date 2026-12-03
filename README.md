# Axiom Force (Unity)

This is the Unity rebuild of Axiom Force. It must match the Godot game in `../frog_jumper` exactly: every position, design, timing value and rule. Only the code may differ.

Status (2026-12-02): Phase 5 (Godot behaviour layer) is in progress: tweens, shape drawing, anti-aliasing, textured rectangles, Line2D/Polygon2D, Sprite2D, AnimatedSprite2D, TextureRect drawing, PointLight2D, the two game shaders, text drawing (all Latin-script game fonts) Label (layout, wrapping, ellipsis, shadow, outlines) , RichTextLabel (button images, colour, centre, typewriter), CanvasLayer sorting, Godot's 2D physics (CharacterBody2D motion, AnimatableBody2D platforms, Area2D signals, ray and shape queries; ported from Godot, not Unity Physics2D) , CPUParticles2D (Godot's random generator and emitter ported; every test frame identical to Godot) and the Camera2D rig (`GodotCamera2D` and `GodotViewport`: limits, smoothing, offset, zoom with different x and y, switching cameras; trace and frames identical to Godot) are ported and match Godot ([docs/PHASE5_NOTES.md](docs/PHASE5_NOTES.md)); everything up to particles is pushed (`3e140cb`); the camera rig and the Phase 5 notes are not committed. Next: audio buses and the MP3 trim table. Earlier status (2026-12-01): Phases 1 (parity harness), 2 (Unity project setup), 3 (engine-free core: 44 files in `AxiomForce.Core`, 402 ported tests; [docs/PHASE3_PORT_NOTES.md](docs/PHASE3_PORT_NOTES.md)) and 4 (asset import: 897 Godot assets in `Resources/assets`, `GodotRes` loader, 8 SpriteFrames, TMP fonts; [docs/PHASE4_IMPORT_NOTES.md](docs/PHASE4_IMPORT_NOTES.md)) are done. The owner decided that the 66 tagged MP3 clips (26 to 75 ms longer in Unity than in Godot) are trimmed in Phase 5's audio player, with the files left byte-identical. Phase 5 (Godot behaviour layer) is next. The Editor is 6000.6.11f1 (owner decision, 2026-12-01; Drift Circuit stays on 6000.3.29f1).

- **Unity project:** [AxiomForce/](AxiomForce/), Unity 6000.6.11f1 with URP 2D.
  - Open it with `unity open AxiomForce`, or from Unity Hub, where it is listed as "AxiomForce".
  - Settings come from `Assets/AxiomForce/Editor/ProjectSetup.cs`.
- **Tests:**
  - Unity: `unity command test run --mode all --async-tests true --project-path AxiomForce`, then `unity command test status --project-path AxiomForce`. 18 tests.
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
