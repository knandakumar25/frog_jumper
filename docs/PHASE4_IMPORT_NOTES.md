# Phase 4 port notes: asset import (2026-12-01)

Phase 4 puts every shipped Godot asset into the Unity project at the same relative path, imports it with the rules Godot actually applies, and lets Unity code find it by its `res://assets/...` path. It is a copy and an import: no art was generated, edited or polished, and no credits were spent.

## Result

- **897 files copied** from `frog_jumper/assets` to `AxiomForce/Assets/AxiomForce/Resources/assets/`, byte-identical: 449 PNG, 220 MP3, 82 OGG, 9 WAV, 21 fonts (17 TTF, 4 OTF), 107 JSON, 2 CSV, and 7 licence or readme files. 853 files were left out on purpose (below).
- **8 SpriteFrames converted** (6 operatives with 48 slices, `heavy` and `vanguard` with 8): atlases sliced into the same rectangles, animations with the same names, speeds, loop flags and frame order.
- **22 TMP font assets:** one dynamic SDF asset per font, plus `LocaleSelectorFont SDF` with Godot's fixed fallback chain.
- **`GodotRes`:** `Exists`, `Load<T>` and `LoadText` by `res://` path, backed by `Resources/AssetIndex.txt` (905 paths).
- **Tests:** 20 new EditMode tests. The Unity run is **440/440** (439 EditMode + 1 PlayMode), console 0 errors and 0 warnings. `dotnet test` GodotSpace 10/10 (needs `DOTNET_ROLL_FORWARD=Major`: the test project targets `net10.0` and only the .NET 11 runtime is installed). `parity/tools/Test-AssetImport.ps1` passes 7 of 7 checks; `Test-CoreSourceDiff.ps1` still 44 files, 41 identical, 3 recorded.
- **Gate status:** images and file integrity: 0 mismatches. Audio: **met for 245 of 311 clips; 66 MP3 clips are 26 to 75 ms longer in Unity** (see "Audio"). That is reported and pinned by a test; the gate was not widened. **Owner decision (2026-12-01): trim in Phase 5's audio player**, leaving the files byte-identical.

## Layout and how to rerun

| Godot | Unity |
|---|---|
| `res://assets/x/y.png` | `Assets/AxiomForce/Resources/assets/x/y.png`, loaded as `Resources.Load("assets/x/y")` |
| `res://assets/characters/rendered/z.tres` (SpriteFrames) | `.../z.asset`, a `SpriteFramesData` |
| (none) | `Resources/AssetIndex.txt`, the generated list `GodotRes.Exists` reads |

Rerun, all safe to repeat:

1. `pwsh parity/tools/Copy-GodotAssets.ps1` (add `-ReportOnly` to preview; it refuses to copy if two files share a base name in one folder, since `Resources.Load` could not tell them apart; none do).
2. `unity command script eval 'AxiomForce.Editor.GodotAssetImport.ApplyAll();'` re-imports with the rules below, converts the SpriteFrames, creates the font assets and rebuilds the index. The importer also runs on every normal import, so settings cannot drift.
3. `pwsh parity/tools/Test-AssetImport.ps1` for the file-level audit; the EditMode tests in `Tests/EditMode/Assets` for the Unity-level one.

## Import rules and why

**Textures** (449): Sprite, 100 pixels per unit, centre pivot, Full Rect, Clamp, **Bilinear**, **no mipmaps**, uncompressed, Alpha Is Transparency (Godot's `fix_alpha_border`), max size 8192, no power-of-two scaling. Five images exceed 2048 px and one is 4608 px wide; a test loads them and checks they keep their full size.

- **Filter is Bilinear, not Point.** This corrects plan section 3 and `PARITY_HARNESS.md`. `project.godot` sets no default texture filter, so Godot draws Linear. Godot's filter is a property of the drawing node, not of the file: in one level-1 golden frame the backdrop (`CodeLevel.cs` sets Nearest) is blocky while the player and HUD are smooth, and a texture can be drawn both ways. Unity's import filter is per texture, so it cannot express that. **Phase 5's sprite layer must give the Nearest draw sites a point-sampling material** (11 code sites and 4 scene nodes set Nearest: `CodeLevel`, the `*Visual` classes, `WorldHostile`, `PalaceSentry`, `GenePod`, `IsometricMission`, `CampaignArtwork` and others). `GodotAssetImport.PointFilteredPaths` stays empty unless a texture is proven Nearest everywhere.
- **Mipmaps are off** even for the 124 files whose Godot `.import` says `mipmaps/generate=true`: Godot's Linear filter never samples them. Only `InputGlyphText` uses a mipmapped filter (Phase 7).
- All 449 Godot `.import` files carry the same other settings (lossless, `fix_alpha_border`, no size limit), so no per-file table is needed.

**Audio** (311): sample count preserved, original rate, no forced mono. Files over 1 MB stream; the rest stay compressed in memory; WAV stays PCM. No `.import` file sets a loop (all `loop=false`), so loops come from code in Phase 5 and later.

**Fonts** (21): dynamic SDF TMP assets (sampling 90, padding 9, 1024 px atlas pages, multi-atlas). Static atlases for the four 16 MB CJK fonts would be enormous. `LocaleSelectorFont SDF` reproduces the one fallback chain Godot stores in a file (`LocaleSelectorFont.tres`: Rajdhani-Bold with NotoSans, Cairo, Hebrew, Thai, CJK jp, kr, sc, tc); a test compares it with the Godot file. **The other chains are built at run time by `global.gd` (`update_font_for_locale`, per language, adding NotoSansArabic and Cairo), so they are ported with that script in Phase 6/7**, not here. TMP's Essential Resources (`Assets/TextMesh Pro`, 2 MB: settings, shaders, a default font) were imported because TMP cannot create fonts without them. The import also brought a demo "Examples & Extras" folder (136 files); it was deleted, since the game does not use it and its scripts would compile into the project.

**SpriteFrames:** parsed by `GodotSpriteFramesParser` (engine-free, `Core/import`, new, not from Godot), converted by `SpriteFramesConverter`. Godot rectangles start top-left; Unity's start bottom-left, so `y_unity = textureHeight - y - height`. Slice ids are hashes of atlas path and slice name, so reruns change nothing. Every sprite has a centre pivot; Phase 5's sprite wrapper handles `Centered = false` and offsets.

## Left out of the copy

| Files | Why |
|---|---|
| 783 `.import`, 2 `.uid` | Godot editor sidecars; Unity writes its own `.meta`. |
| 34 `.translation` | Godot's compiled form of the CSV; Unity reads the CSV (Phase 7). |
| 13 `.tres` | The 8 SpriteFrames are converted. The other 5 are themes (`fonts/default_theme`, `fonts/multilingual_theme`, `themes/cyber_glow`, `themes/cyber_shogun`), which belong to Phases 7 and 8, and `fonts/LocaleSelectorFont`, which is reproduced as a TMP font asset. |
| 12 `.tmp`/`.TMP`, 4 `.gitkeep`, 1 `.js`, 1 `.log` | Editor leftovers and tooling output. |
| 2 `.gdshader` | Phase 5 ports shaders. |
| 1 `.ico` | Application icon, Phase 15. |

There is no SVG under `assets/` (the plan's SVG step belongs to Phase 7: the gohud skins live in `addons/`). `docs/art_regeneration.json` lists 537 images, but 213 are marked `skip` (not on disk) and about 130 are website paths, so its gate covers the 323 PNGs that exist (plus the `.ico`, 324 files in all, which equals the count in `spritecook-assets.json`).

## Carried over unchanged

`spritecook-assets.json`, `docs/ART_REGENERATION.md` and `docs/art_regeneration.json` were already tracked on `main` at these paths; they were only added to the sparse checkout (content identical to `frog_jumper`; the first differs in line endings only, from git's autocrlf). Every one of the 324 files in the SpriteCook manifest has its recorded `sha12`, in Godot and in the Unity copy (the `.ico` aside). `assets/ui/input_prompts/` (Kenney, CC0) keeps its `LICENSE.txt` and `README.md`.

**SpriteCook skills:** the plugin was reinstalled for Claude Code (`spritecook@spritecook` 0.1.16) and `spritecook-workflow-essentials` and `spritecook-use-assets-in-godot` were read before the work, as the project rules require. Nothing was generated, so no sign-in and no credits.

## Audio: a timing finding for the owner

Godot's own length for each clip (`parity/tools/Measure-GodotAudioLengths.ps1` runs Godot 4.7.2 headless and writes `parity/reference/audio_lengths_godot.json`; the result is deterministic) was compared with the Unity clip (`samples / frequency`):

| Type | Clips | Result |
|---|---|---|
| OGG, WAV | 91 | identical, 0.000 ms |
| MP3 without an Xing/Info tag | 154 | within 0.001 ms |
| MP3 **with** an Xing/Info tag | 66 | Unity is **26 to 75 ms longer** |

Cause: a tagged MP3 starts with a tag frame that carries no audio. Godot's decoder drops it and trims the encoder delay and padding (gapless); Unity decodes the tag frame as 1152 samples (576 for MPEG-2) of silence and keeps the delay and padding. Example: `audio/english/m03.fragment3.mp3` is 202 frames x 1152 / 44100 = 5.2767 s in Unity and 5.2013 s in Godot. The extra silence comes mostly before the speech, so tagged clips would start late by about that much. The plan's gate was "within 1 ms", and I did not widen it. `AudioLengthTests.TaggedMp3ClipsAreLongerByTheTagFramePlusPadding` pins the current size (at least the tag frame, unde**Decision (owner, 2026-12-01):** option (a). Phase 5's audio player skips the leading samples and stops at Godot's length, using a per-file table, so the MP3 files stay byte-identical (re-encoding and accepting the offset were rejected). Phase 5 first has to work out how Godot's trim splits between the start (tag frame plus encoder delay) and the end (padding), because Phase 4 measured only the total; the MP3 headers and `parity/reference/audio_lengths_godot.json` give the data. When the trim exists, `AudioLengthTests.TaggedMp3ClipsAreLongerByTheTagFramePlusPadding` is replaced by an exact check.

## For later phases

- **Phase 5:** point-sampling material for Nearest draw sites; the MP3 trim in the audio player; `OptionalArt` becomes `GodotRes.Exists/Load`; the sprite wrapper for centre pivot and offsets.
- **Phase 6/7:** the per-language font fallback chains from `global.gd`; the glyph textures that need mipmaps (Phase 7).
- **Phase 15:** the `.ico`, texture compression for shipping, and the Docker export image. Uncompressed textures total 1.2 GB if all were loaded at once (cutscenes 496 MB, environments 336 MB), the same as Godot, which also loads lossless on demand; watch WebGL and mobile memory.

## Local git setup

The sparse checkout needed `/spritecook-assets.json`, `/docs/ART_REGENERATION.md`, `/docs/art_regeneration.json` and `/docs/PHASE3_PORT_NOTES.md` (and now this file). In Git Bash, MSYS rewrites a leading `/` in arguments, which silently adds a wrong pattern such as `C:/Program Files/Git/docs/...`; run `MSYS_NO_PATHCONV=1 git sparse-checkout add /docs/<file>` and check with `git sparse-checkout list`. `parity/manifests/` is gitignored on purpose (local hash lists), so the reference audio lengths live in `parity/reference/`.
