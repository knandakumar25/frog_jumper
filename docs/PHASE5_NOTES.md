# Phase 5 notes (in progress)

## 5.0: test harness (done 2026-12-01)

- Test scenes live in Godot at `res://tools/parity/tests/` (copied in only while recording by `Invoke-GodotCapture.ps1`). Unity twins and the runner are in `AxiomForce/Assets/AxiomForce/Tests/PlayMode/Parity/` (job parser, trace writer, scene contract and registry, `ParityRunner`, `ParityRunTests`).
- Smoke job `parity/jobs/p5_smoke.json` is written by `parity/tools/Write-Phase5Jobs.ps1`.
- Result: two Godot recordings are identical (0% changed pixels). Unity vs Godot at 1920x1080: trace ok, events ok, frames 4/4 identical once the top banner strip (y 0-50) is masked. The banner is a Godot autoload key-hint bar ("AXIOM-OS v4.7"), not part of the smoke scene; its Unity twin belongs to a later phase.
- Pitfalls found: a relative output path made Godot write into `frog_jumper/parity/` (script now forces absolute paths); the test assembly has no `IsExternalInit` shim, so use readonly structs, not records; run the Unity test with `unity command test run --mode playmode --async-tests true` (the Editor is open, so `unity test` refuses).
- Godot's C# assembly and import cache were rebuilt (generated files only; 21 `.translation` files differ from the Phase 1 manifest).

## Left

- Nothing in the work list is left; see "Phase 5 closed" at the end for the known gaps that remain. Nothing is committed.

## 5a: tweens and deferred calls (done 2026-12-01, committed)

- **Code:** `Scripts/Core/godot/GodotEasing.cs` (all 12 transitions x 4 eases), `GodotTween.cs` (steps, chain/parallel, delay, loops, callbacks, leftover-delta hand-off, kill/pause), `GodotDeferredQueue.cs` (`call_deferred`); `Scripts/Runtime/GodotTweenRunner.cs` (steps tweens each frame in creation order, flushes the queue in `LateUpdate`).
- **Gate:** `parity/reference/tween_golden.json` was made in Godot with `Tween.interpolate_value` (48 curves x 41 samples). `GodotTweenTests` matches it within 2e-5 relative (float precision) and 7 more tests pin the step logic.
- **Facts found:** Godot's enum order is Linear, Sine, Quint, Quart, Quad, Expo, Elastic, **Cubic**, **Circ**, Bounce, Back, Spring. Expo carries 0.001 / 1.001 correction terms. Godot evaluates the curves in 32-bit float, so the port rounds inputs and result to float.
- **Not compared against a live Godot tween yet:** the step logic (chain, parallel, loops) follows `tween.cpp` and is unit-tested, but no Godot-recorded multi-step tween trace exists. Add one in 5b when a drawn test scene can carry it.
- **Left in 5a's plan, handled by mapping rather than code:** `AddChild`/`QueueFree` are Unity's hierarchy and `Destroy`; signals are C# events. Tween property paths (`modulate:a`, `scale`) become getter/setter lambdas at the call site.

## 5b slice 1: shape drawing (done 2026-12-01, committed)

- **Code:** `Scripts/Core/godot/GodotCanvasMesh.cs` and `GodotCanvas.cs` (rect, outline, line, circle, arc, polyline, colored polygon, per-vertex polygon, `draw_set_transform`, ear-clipping triangulator); `Scripts/Runtime/GodotCanvasItem.cs` (records through a `GodotCanvas`, shows one mesh, rebuilds before any camera renders in either render pipeline). Tests: `GodotCanvasTests` (7).
- **Gate:** Godot scene `parity/godot/tests/p5_draw_shapes.tscn`, Unity twin `ShapesParityScene`, job `p5_draw_shapes`. Result: 1920x1080 worst 0.0024% of pixels, 2400x1080 0.0019%, 1600x1200 0.0141%; trace and events equal. The job carries a measured limit (`max_changed_pct` 0.02) for the one known gap below.
- **Facts found about Godot 4.7:**
  - Circles are 64-point fans; arcs are polylines with `i / (count - 1)` spacing; `draw_set_transform` scales, then rotates, then moves.
  - Wide lines are quads centred on the segment. Polylines use a true mitre (full width kept at corners) and a polyline whose last point equals its first is joined at the seam, which is how an unfilled `draw_rect` gets square corners.
  - Width -1 lines are one pixel wide.
  - A polygon Godot cannot triangulate (self-intersecting) draws nothing; the port does the same.
- **Harness fix (important for every later screenshot):** Unity renders into a texture upside down relative to the screen, which flips which pixel wins when an edge passes exactly through a pixel centre. `ParityRunner.SaveFrame` now renders with a mirrored projection and flips the saved image back. That removed every tie mismatch (45-degree edges, half-pixel rectangles, odd-width lines) with no change to game code. A vertex nudge was tried first and rejected.
- **Known gap:** thin (width -1) diagonal lines. Godot draws them as GPU lines (one pixel per step, diamond-exit rule); D3D11 draws a 1 px wide quad, so a few pixels per diagonal differ (and the 8-point width -1 arc). The port draws them as 1 px quads; horizontal and vertical ones match exactly. A software line rasterizer is not possible in screen space at 1600x1200 (Godot rasterizes in screen pixels), so this stays a documented limit unless a later scene shows it matters.
- **Correction to an earlier claim:** the game does pass `antialiased = true` in about 42 draw calls, so anti-aliasing must be ported (next slice).
- **Left in 5b:** anti-aliased lines, circles and arcs; `draw_string` (fonts); `draw_texture_rect` and `draw_texture_rect_region` (and the point-sampling material for Nearest sites); `Line2D` and `Polygon2D` nodes; lights and the two shaders. Each needs a Godot scene and a twin, like this slice.

## 5b slice 2: anti-aliasing and an exact line/polyline port (done 2026-12-01, committed)

- **Source used:** Godot 4.7.2 `servers/rendering/renderer_canvas_cull.cpp` (`canvas_item_add_line`, `canvas_item_add_polyline`, `canvas_item_get_compensated_antialiasing_width`, `FEATHER_SIZE` = 1.25) and `scene/main/canvas_item.cpp` (`draw_rect`, `draw_ellipse_arc`), fetched from the public `godotengine/godot` tag. `GodotCanvas` is now a line-for-line port of those functions, replacing the guessed mitre.
- **What the source showed:**
  - An anti-aliased line is the quad (width compensated: x0.5 up to 2.5 px, blended to width - 0.625 up to 5 px, then width - 0.625) plus eight feather pieces that fade to transparent over 1.25 px. Width below 1 scales the feather.
  - A polyline is a triangle strip with a bisector offset (stretched by 1 / sin, clamped to 3x), a closed loop when the first and last points are equal, and for anti-aliased lines two feather strips and end borders. Unfilled `draw_rect` is a closed 5-point polyline, or a grown filled rect when the width covers the rect.
  - `draw_arc` clamps the angle span to one turn.
  - A negative width polyline is a GPU line strip, and Godot warns that it cannot be anti-aliased.
- **Gate:** scene `p5_draw_aa.tscn`, twin `AaParityScene`, job `p5_draw_aa`. Result: geometry matches; the only difference is a colour rounding of 1 level (of 255) in feathered pixels, 0.2982% of pixels at 1920x1080, 0.2377% at 2400x1080, 0.174% at 1600x1200. The job carries that measured limit (`max_delta` 1). `p5_draw_shapes` still passes unchanged (0.0024%).
- **Left in 5b:** `draw_string` (text), `draw_texture_rect` and `draw_texture_rect_region` (with the point-sampling choice for Nearest sites), `Line2D` and `Polygon2D` nodes, lights, the two shaders, and anti-aliased filled rects and ellipses if any scene needs them (none of the game's 42 anti-aliased calls does). Text is the risky one: Godot rasterizes glyphs with its own font renderer, so exact pixels may not be reachable with TextMeshPro; see the open question in HANDOFF.md.

## 5b slice 3: textured rectangles (done 2026-12-02, committed)

- **Code:** `GodotCanvas.DrawTextureRect` and `DrawTextureRectRegion` (whole texture or a UV region, modulate colour, `draw_set_transform` applies); `CanvasVertex` now carries U/V and each `IndexRun` the `res://` path of its texture, so a texture change starts a new run. `GodotCanvasItem` gives each texture run a shared `Sprites/Default` material with the texture from `GodotRes` and flips V (Godot V runs down, Unity V up). Tests: three new `GodotCanvasTests` (EditMode now 461/461).
- **Gate:** scene `p5_draw_textures.tscn` (the three menu-backdrop layers drawn like `animated_menu_backdrop.gd`, then a speech frame whole, tinted, in a region and mirrored), twin `TexturesParityScene`, job `p5_draw_textures`. Trace and events equal; 1:1 draws are identical. The job carries a measured limit (`max_changed_pct` 2.6, `max_delta` 48): worst 2.4171% of pixels at 1920x1080, 1.979% and delta 44 at 1600x1200, 1.9564% at 2400x1080. The difference is bilinear sampling of scaled and downscaled pixel art on sharp edges; a sub-pixel shift search put the best fit at exactly 0 (mean difference 0.0135), so placement is right. Slices 5.0 to 2 still pass unchanged (10 of 10 folders).
- **Fact found about Godot 4.7.2:** a negative width or height in `draw_texture_rect` flips the image but keeps the rectangle's position (it covers `[x, x + |w|]`). A first port shifted the rectangle; the Godot recording showed the difference.
- **Pitfalls:** (1) running `Invoke-GodotCapture.ps1` through `pwsh -c` from Git Bash with a bash-style `$PWD` wrote to a stray `C:\c\Users\...` folder (still there, empty of anything needed; delete by hand) and made a stale log look current. Call the script from PowerShell with a Windows path. (2) A new `.cs` file is not imported while the Editor is unfocused: run `unity command editor invoke_menu --path "Assets/Refresh"` and wait for `compiling:false`, or the new twin is silently missing from the registry. (3) A "Packages with Errors" dialog blocks every Unity command until closed in the Editor.
- **Nearest sites:** the game's five `draw_texture*` calls and the drawn textures use the default (linear) filter; no `texture_filter` override exists in the scripts, so the point-sampling material is still needed only where a Sprite/TextureRect sets Nearest (to be found with the node slice).
- **Left in 5b:** `draw_string` (text; open question about glyph rasterization), `Line2D` and `Polygon2D` nodes, Sprite2D/AnimatedSprite2D/TextureRect-style nodes, lights, the two shaders.

## 5b slice 4: Line2D and Polygon2D nodes (done 2026-12-02, committed)

- **Scope came from the game:** its `Line2D` use is points, width, `default_color`, round caps on the laser beam (`cyber_laser_grid_2d.tscn`) and default joints; its `Polygon2D` use is a colour plus a polygon. The port covers those and the other joint, cap, closed, `round_precision` and `sharp_limit` options. **Not ported:** gradient, width curve, texture modes, anti-aliasing (off by default, never enabled by the game), and `Polygon2D` textures, UVs, vertex colours and skeletons.
- **Code:** `Scripts/Core/godot/GodotLine2DBuilder.cs` is a line-for-line port of Godot 4.7.2 `scene/2d/line_builder.cpp` (`build`, `strip_*`, `new_arc`, plus `Geometry2D::segment_intersects_segment`), fetched from the public `4.7.2-stable` tag. `GodotCanvas.DrawLine2D` feeds its triangles through the current transform. `Scripts/Runtime/GodotLine2D.cs` and `GodotPolygon2D.cs` are the node twins (properties queue one redraw each). `Polygon2D` with a flat colour draws through `DrawColoredPolygon`, because Godot triangulates both with the same routine; a polygon it cannot triangulate draws nothing.
- **Gate:** scene `p5_draw_nodes.tscn` (real `Line2D` and `Polygon2D` nodes: trails, beam with round caps, box caps, sharp/bevel/round joints, round precision 3, the sharp-limit fallback, a line that doubles back, closed lines, overlapping translucent lines, rotated and scaled nodes, convex, concave, offset, translucent and bow-tie polygons), twin `NodesParityScene`, job `p5_draw_nodes`. Trace and events equal; the geometry is identical. The only difference is colour rounding of 1 level where translucent shapes overlap: worst 0.3747% of pixels at 1920x1080, 0.2998% at 2400x1080, 0.2794% at 1600x1200, delta 1 (same as slice 2). The job carries that limit (`max_changed_pct` 0.5, `max_delta` 1). All 13 folders of slices 5.0 to 4 pass.
- **Tests:** six `GodotLine2DBuilderTests` (empty line, centred quad, box caps, round-cap fan, sharp-limit fallback, closed line). EditMode is 467/467, console clean.
- **Fact found in the source:** a closed line runs five quad steps for four points; the first starts from an unset strip, so it adds only degenerate triangles (no pixels). The port keeps that, and the test says why.
- **Left in 5b:** `draw_string` (text; owner decision made on 2026-12-02 was "whatever you think is best": it goes last, after the node slice), sprite-style nodes (`Sprite2D`, `AnimatedSprite2D`, `TextureRect`) with the point-sampling material for Nearest sites, lights, the two shaders.

## 5b slice 5: Sprite2D, modulate, texture filter and the Nearest material (done 2026-12-02, committed)

- **Scope came from the game:** `Sprite2D` is used in 15 files, mostly with `modulate`, `flip_h`, `offset`, a few `hframes`/`vframes`/`frame` sheets (the 4 x 8 operative sheet) and 13 explicit `texture_filter` settings (Nearest on the stretched pixel-art props). `AnimatedSprite2D` (6 files) is the next slice; `TextureRect` (2 files) comes after it. **Not supported yet:** `region_filter_clip_enabled`, custom materials and shaders, `z_index`/`show_behind_parent` mapping (a scene-level concern).
- **Code:** `Scripts/Runtime/GodotSprite2D.cs` follows Godot 4.7.2 `Sprite2D::_get_rects` (frame grid, region, centred offset; a flip is a negative destination size). `GodotCanvasItem` now carries `Modulate`, `SelfModulate` and `TextureFilter` (`Inherit`, `Nearest`, `Linear`) with Godot's rules: modulate multiplies down the parent chain, self-modulate stays on its own item, a filter is inherited until overridden. Modulate is applied through the renderer's `_RendererColor` property block before each render, so a tween never rebuilds the mesh. A plain Godot `Node2D` that only carries modulate or a filter is a `GodotCanvasItem` with no drawing.
- **Point-sampling material (the Phase 4 follow-up):** `Resources/Shaders/GodotCanvasNearest.shader` (loaded with `Resources.Load`, so builds include it). Textures stay imported bilinear; Nearest sites use this shader instead. It fetches the texel with `Texture2D.Load` (shader target 4.5).
- **Finding about Unity sampling:** the first version snapped the UV to the texel centre and called `tex2D`. Against an exact nearest-neighbour reference computed from the PNG (Godot matches that reference in 200 of 200 rows), it still blended rows vertically and matched only 76 of 200. Switching to `Load` gave 198 of 200 (the other two are tie pixels). So Unity's sampler is not trustworthy for point sampling even at texel centres.
- **Gate:** scene `p5_draw_sprites.tscn`, twin `SpritesParityScene`, job `p5_draw_sprites`: a 512 px prop stretched to 400 x 200 with Nearest and with Linear, a half-size sprite, a region, six frames of the 4 x 8 operative sheet, flip h/v/both, `centered` off with an offset, Nearest at 1.5x, modulate, self-modulate, a parent's modulate with a child's self-modulate, an inherited Nearest with a Linear override, and a rotated, squashed Nearest sprite. Trace and events equal. Layout, frames, flips, region, modulate and filter inheritance match; region means of modulated sprites agree to 0.1 to 0.2 levels. Worst difference 1.6886% of pixels at 1920x1080, 1.2914% at 1600x1200, 1.3508% at 2400x1080, delta 231. The job carries that limit (`max_changed_pct` 2.0, `max_delta` 235). All 16 folders of slices 5.0 to 5 pass.
- **Known gap and open question:** bilinear (Linear) sampling of downscaled pixel art deviates from Godot. Godot is within 0.145 levels of an ideal bilinear reference; Unity is 0.52 to 0.56 away and fits best with about a 0.06 px vertical offset. The cause was not found (no mipmaps, anisotropy off, 1:1 draws exact). Worth revisiting if animated sprites or later scenes look vertically soft. The texture slice's 2.4% is probably the same effect.
- **Tests:** six `GodotSprite2DTests` (centred plain sprite, grid cell, region, flips, modulate/filter inheritance, and that the Nearest shader loads and compiles, so Nearest never silently falls back to linear). EditMode is 473/473, console clean.
- **Left in 5b:** `AnimatedSprite2D` (SpriteFrames from Phase 4, animation, frame, speed, playing: these are traced fields), `TextureRect`, lights, the two shaders, then `draw_string`.

## 5b slice 6: AnimatedSprite2D (done 2026-12-02, committed)

- **Scope came from the game:** `AnimatedSprite2D` is used in 6 actor files (the operatives, drone, boss). Scripts set `animation`, call `play`/`play_backwards`, read `is_playing`, and load `SpriteFrames` from the 8 converted `.tres` assets. Not supported yet: `autoplay` after the node is in the tree, ping-pong loops (the converted data only records loop on or off), and snapping to pixels (off in this project).
- **Code:** `Scripts/Core/godot/GodotAnimationPlayer.cs` is an engine-free, statement-by-statement port of Godot 4.7.2 `animated_sprite_2d.cpp` (set_animation, set_frame_and_progress, play, play_backwards, pause, stop, the internal process loop with frame durations, backwards play, looping, and the signals `frame_changed`, `animation_changed`, `animation_finished`, `animation_looped`, `sprite_frames_changed` as C# events). `Scripts/Runtime/GodotAnimatedSprite2D.cs` adds the drawing (the frame's atlas slice, `centered`, `offset`, flips) through the node's `GodotCanvasItem`, and steps the player in `Update`. `GodotCanvasItem.RegisterTexture` lets a node draw from an already-loaded atlas texture.
- **Finding 1, float precision:** Godot stores `frame_progress` as a 32-bit `real_t`. With 10 steps of 0.1 (a 12 fps animation at `speed_scale` 0.5), the float rounding leaves a sliver of time over, so the frame advances in the same step; a 64-bit value hits exactly 1.0 and waits one more step. The first Unity version changed frame one tick late. `_frameProgress` is now a float, and every frame change in 120 frames matches.
- **Finding 2, recorder order:** Godot's recorder samples the trace before the scene's nodes process in the same frame, while the screenshot is taken at the end of it. So the trace shows the state before that frame's animation step and the picture shows the state after it, and one step has already run when the recorder first looks. The Unity twin (`AnimatedParityScene`) reports a snapshot taken before each tick's step and takes one extra step at construction. Any later scene with traced animation must follow the same rule.
- **Gate:** scene `p5_draw_animated.tscn`, twin `AnimatedParityScene`, job `p5_draw_animated` (120 frames, screenshots at 0, 7, 40, 119): looping idle and run, one-shot blade dash (56 fps) and sword attack, a run at `speed_scale` 0.5, a backwards run, a paused flipped and modulated frame, and a one-shot with `centered` off and an offset. The trace (anim, frame, playing for all eight sprites) is exact on every frame. Pixels differ only on downscaled sprite edges (the known bilinear gap from slice 5): worst 0.2351% of pixels at 1920x1080, delta 50-59; the job carries `max_changed_pct` 0.3, `max_delta` 60. All 19 gate folders pass.
- **Tests:** seven `GodotAnimationPlayerTests` (speed and looping, one-shot finish, frame duration, backwards start, set animation and stop, replay rules, frame_changed). EditMode is 480/480, console clean.
- **Pitfall:** a PlayMode twin that does not implement every `IParityScene` member breaks the compile, and the test run then sits at "running" forever with nothing written. Check `unity command console status` for `compilationFailed` first.
- **Left in 5b:** `TextureRect`, lights, the two shaders, then `draw_string`.

## 5b slice 7: TextureRect drawing (done 2026-12-02, committed)

- **Scope came from the game:** `TextureRect` is used in 4 files: `MenuAuthUI` (an avatar with `IgnoreSize` and `KeepAspectCovered`), `GameHome` (the title logo), `CharacterSelection` (the card image) and `CyberDialogueBubble` (avatar and pointer). It is a `Control`, so its position and size come from anchors and containers, which belong to the UI layout phase. This slice ports only the drawing inside a rectangle of a given size.
- **Code:** `Scripts/Runtime/GodotTextureRect.cs` follows Godot 4.7.2 `TextureRect::_notification(NOTIFICATION_DRAW)`: stretch modes Scale, Tile, Keep, KeepCentered, KeepAspect, KeepAspectCentered, KeepAspectCovered, flips as a negative size, and the integer truncation in the keep-aspect modes (3 x 50 / 7 is 21, not 21.4). Tiling emits cropped quads. `GetMinimumSize` ports the expand modes, including Godot's quirk that the fit-width modes read the height. Node origin is the rectangle's top-left corner.
- **Not supported:** tiling an atlas texture (the game tiles none), flips combined with Tile, and the layout engine itself (anchors, containers, `expand_mode` feeding a container's size).
- **Gate:** scene `p5_draw_texrect.tscn`, twin `TexRectParityScene`, job `p5_draw_texrect`: the six rectangle-filling modes with a square prop, a tall sheet in keep-aspect, covered, flip_h and flip_v rectangles, a tiled rectangle with cropped edge tiles, a modulated rectangle and a Nearest covered rectangle. The tiled and Nearest rectangles have mean difference 0.000 against Godot and the modulated one 0.2 levels, so layout, UV crops and tiling are exact. All 22 gate folders pass.
- **Known gap and new evidence:** the strongly downscaled linear rectangle (512 px prop into 240 x 150) differs: worst 1.6093% of pixels at 1920x1080, delta 80 (limit 2.0% / 90). Against an ideal bilinear reference computed from the PNG, Unity is 0.3 levels away and Godot 1.7 (best-fit shift exactly 0; raw, black-border and dilated-border variants of the transparent texels all give the same 1.7). So at this scale it is Godot that departs from plain bilinear, the reverse of slice 5's mild downscale where Unity was the one off. Godot has no mipmaps for this image (`mipmaps/generate=false`) and no filter setting in `project.godot`; the cause is not found. This probably explains the textures slice's gap as well. It matters only for strongly shrunk pixel art drawn with Linear; the game's pixel-art sites use Nearest, which matches exactly.
- **Tests:** five `GodotTextureRectTests` (modes, truncation, covered crop, tile crop, minimum size). EditMode is 485/485, console clean.
- **Left in 5b:** lights, the two shaders, then `draw_string`.

## 5b slice 8: PointLight2D (done 2026-12-02, committed in d5e32e7)

- **Scope came from the game:** six files use `PointLight2D` (the operative aura built in code, the drone and boss eye lights, the Ignis core, the laser-grid glow), all with a 64 x 64 radial `GradientTexture2D` (white to transparent), a colour, an energy, a `texture_scale` and sometimes a hide or an energy animation. No shadows, occluders, `CanvasModulate`, directional lights or normal maps are used.
- **Godot's rule (canvas.glsl, 4.7.2):** lighting is applied per pixel of each lit canvas item, before blending: `colour += baseRgb x lightTexture.rgb x lightColor.rgb x (lightColor.a x energy) x lightTexture.a` for Add (Sub subtracts, Mix lerps), with the light texture sampled across `texture size x texture_scale` Godot pixels centred on the node plus `offset`, and nothing outside it. Because it multiplies the item's own colour, a framebuffer-wide pass cannot reproduce it (energy above 1 does not fit an 8-bit blend source, and translucent items blend differently), so the port is per item in the shader.
- **Code:** `Resources/Shaders/GodotCanvasLit.shader` is now the single shader behind every `GodotCanvasItem`. It replaces both `Sprites/Default` and the Nearest shader (a `_NEAREST` keyword selects point sampling, still through `Texture2D.Load`) and loops over a global light list. `Scripts/Runtime/GodotLight2D.cs` is the node: colour, energy, texture scale, offset, blend mode, enabled, and a `GodotLightTexture`. Before each render it writes the live lights (up to 16) to shader globals and keeps one `Texture2DArray` of their textures. `Scripts/Core/godot/GodotGradient2D.cs` is an engine-free port of Godot's `GradientTexture2D` pixel generation (no half-pixel offset, offset clamped, each channel rounded to 8 bits; Linear, Radial and Square fills). The fragment output is clamped to 0..1 before the alpha multiply, as a fixed-point render target does.
- **Behaviour to know:** every light lights every canvas item (Godot's light masks and z ranges are not modelled), including the clear-colour-free background polygons. A light is live while its GameObject is active (Godot `visible` in tree) and `Enabled`. A scene's light textures must share one size (the game's all are 64 x 64); others are skipped with a warning. Items later drawn by Unity UI are not lit because they do not use this shader. Not supported: shadows, occluders, `height`, normal maps, directional lights.
- **Gate:** scene `p5_draw_lights.tscn`, twin `LightsParityScene`, job `p5_draw_lights`: opaque and translucent rectangles and a textured sprite under a plain white light, a strong red light (energy 3.5), an overlapping cyan and amber pair, a Sub light, a Mix light, a rotated and non-uniformly scaled light, a hidden light and a light with a texture offset. Worst difference 0.0111% of pixels at 1600x1200 (0.0087% at 1920x1080), the few pixels at delta up to 32 being sprite-edge sampling (the known bilinear gap). The job carries `max_changed_pct` 0.05, `max_delta` 40. Replacing the shaders left every earlier slice's numbers unchanged. All 25 gate folders pass.
- **Tests:** three `GodotGradient2DTests` (radial falloff, exact ends, clamping) and two `GodotLight2DTests` (texture centre and edges, position and offset); the shader-support test now checks the lit shader. EditMode is 490/490, console clean.
- **Left in 5b:** the two game shaders, then `draw_string` text. An energy animation (the laser glow) is just setting `Energy` each frame; no extra support is needed.

## 5b slice 9: the two game shaders (done 2026-12-02, committed in d5e32e7)

- **Scope:** `cyber_dialogue_bubble.gdshader` (used by the `FrameBackground` nine-patch of `CyberDialogueBubble`; the game sets `transmission_pulse` and `glitch_intensity` at run time) and `cyber_scanlines.gdshader` (a full-view overlay). The two other `.gdshader` files in the game (`pause_menu`, `deployment_scan`) are not part of this phase's list and are not ported.
- **Code:** `Resources/Shaders/CyberDialogueBubble.shader` and `CyberScanlines.shader`, line-by-line HLSL ports. Uniforms keep Godot's names with a leading underscore; `GodotShaderGlobals` adds `SetShaderParameter` / `GetShaderParameterFloat` on `Material` and publishes `_GodotTime` (Godot `TIME`, wrapped at 3600 s) and `_GodotScreenRect` (the camera view, for `SCREEN_UV`) before each camera renders (hooked in `GodotCanvasItem`'s pre-render callbacks). `GodotCanvasItem.CustomShader` gives an item a per-item material from a shader (Godot `ShaderMaterial`; `ShaderMaterial` returns it for parameter calls). The texture comes in as `_MainTex` through a property block.
- **Details that matter:** Godot multiplies the texture into `COLOR` before `fragment()` and the bubble shader multiplies by `COLOR` again, so the panel texture is squared; the port does the same. Godot UV has v down, Unity mesh UV v up, so the bubble shader flips v. Shader output is clamped then premultiplied by alpha. Custom-shader items are not lit by `GodotLight2D`. A custom-shader item is single-texture. The nine-patch node itself (`NinePatchRect`) is not built yet; it comes with the UI layer in a later phase, and the shader works on any item.
- **TIME in tests:** `GodotShaderGlobals.Override` is set per tick by the twin (`tick / 60`); the Movie Maker clock matched that at frames 3 and 5. Glitch (hash of TIME and a sin, float-precision sensitive) is not in the pixel gate.
- **Gate:** scene `p5_draw_shaders.tscn`, twin `ShadersParityScene`, job `p5_draw_shaders`. Scanline and vignette pixels agree within 1 level but that 1 level is spread over the whole overlay, so up to 49.58% of pixels count as changed (1920x1080; 38.99% at 2400x1080, 34.54% at 1600x1200). The largest differences (delta 75 to 80) are on sharp sprite edges where the red and blue aberration samples are shifted about 10 px, same family as the known bilinear gap. Limits: 52% changed, delta 80. All 28 gate folders pass; earlier numbers unchanged.
- **Tests:** three `GodotShaderTests` (both shaders load and are supported, Godot-named parameters with defaults, TIME override and wrap). EditMode is 494/494, console clean.
- **Left in 5b:** `draw_string` text (Label, RichTextLabel with the BBCode converter).

## 5b slice 10: text, part 1 - font metrics and layout (2026-12-02, committed in da1c7c7)

Text is the largest piece left in 5b (the game has 75 `DrawString` calls in 20 files, 96 `new Label`, 31 `RichTextLabel`, 128 font-size overrides), so it is split. Part 1 is the measuring and placing core; the glyph pictures, `draw_string` on `GodotCanvas`, Label wrapping and RichTextLabel/BBCode are the parts after it.

- **What Godot does here (measured, `p5_draw_text` golden):** `ThemeDB.fallback_font` is **Noto Sans Regular** (the project's `gui/theme/custom_font`), not Godot's built-in font. String widths and heights are whole numbers. Line height at 11, 15, 16 and 24 px is 16, 22, 23 and 34, and ascent at 16 px is 18, which is `ceil(ascent) + ceil(descent)` from the hhea metrics.
- **Code:** `Scripts/Core/godot/GodotTrueType.cs` (engine-free reader: `head`, `hhea`, `hmtx`, `maxp`, `cmap` formats 4 and 12, `GPOS` pair kerning formats 1 and 2 through extension lookups) and `GodotFont.cs` (`Ascent`, `Descent`, `Height`, `PenOffsets`, `StringSize`).
- **Width rule found by fitting 21 Godot measurements (7 strings x 3 sizes):** each advance and each kerning value is rounded to 1/64 px, they are summed, the width is the ceiling of the sum. Plain rounding to whole pixels fails (4 of 21), exact values without 1/64 rounding give 11 of 21, the rule above gives 20 of 21. The one miss is `EXTRACTION` at 24 px (1 px wider here); the cause is not found, probably a hinted advance. Ligatures (`fi`, `ffi`) are not applied and the strings that contain them match anyway.
- **Not covered yet:** glyph rasterisation and drawing (the plan allows edge pixels to differ but glyph positions and sizes must match), width-limited and aligned drawing, outlines, Label autowrap and ellipsis, other fonts (Orbitron, Rajdhani, the CJK and Arabic fallbacks need shaping), RichTextLabel.
- **Gate so far:** the Godot scene and golden `p5_draw_text` are recorded (strings at three sizes, alignment inside a width, clipping, translucent colour, outline, rotated and scaled); the job has no Unity twin yet, so the PlayMode run skips it. Three `GodotTrueTypeTests` check widths (within 1 px, at least 20 exact), heights and kerning. EditMode is 497/497. The 2 console warnings are an unused-field warning in `GodotTween.cs` (CS0414) that was there before.
- **Next (part 2):** draw glyphs from the same TTF in Unity at the computed pen positions (`GodotCanvas.DrawString`, then the twin and the pixel gate with a measured limit).

## 5b slice 10, part 2: drawing strings (2026-12-02, committed in da1c7c7)

- **Code:** `GodotTrueType.GlyphOutline` (simple and composite `glyf` outlines), `GodotGlyphRasterizer` (engine-free: flattens the quadratic outline and computes exact-area coverage with the signed-area accumulation scheme; pen origin at an integer pixel), and `Scripts/Runtime/GodotText.cs`: `GodotText.Fallback` (Noto Sans) and `canvas.DrawString(font, x, y, text, GodotHAlign, width, size, colour)`. Each glyph becomes a small white-with-alpha texture (cached per font, size and glyph) drawn as a normal tinted quad, so text takes part in modulate, lights, rotation and scale like any other drawing. Fonts load from `Resources/FontData/<name>.bytes`, a byte-identical copy of the TTF (Unity's Font asset cannot return its bytes); only `NotoSans-Regular` so far.
- **Placement rules (match the golden):** `x, y` is the left end of the baseline; glyph x is `floor(origin + pen + 0.5) + bearing`; Center aligns at `floor((width - textWidth) / 2)`, Right at `width - textWidth`; with a positive width a glyph is dropped when its pen end passes the width (this reproduced Godot's `CLIPPED t` exactly).
- **Gate:** scene `p5_draw_text.tscn`, twin `TextParityScene`, job `p5_draw_text`: seven strings at 11, 15 and 24 px, left, center and right inside a width, clipping, translucent colour, a rotated and scaled line. Layout, alignment, clipping and the rotated line match by eye; measured worst 1.4565% of pixels at 1600x1200 (1.2039% at 1920x1080, 0.9631% at 2400x1080), delta 217. The differences are glyph edge pixels (Godot's FreeType light hinting snaps horizontal edges; this rasteriser is unhinted) and the 1 px width miss on `EXTRACTION` at 24 px. Limit 1.6% and delta 230.
- **Tests:** four `GodotGlyphRasterizerTests` (space is empty, the serifed capital I has a stem on the baseline, composite accent glyphs, the O counter is clear). EditMode is 501/501; all 31 gate folders pass.
- **Not done yet:** `draw_string_outline` (the game uses outlines on some labels; cut from the scene for now), the other fonts (Orbitron, Rajdhani and so on need their `.bytes` copies, the CJK and Arabic fallbacks need shaping), Label (autowrap, ellipsis, alignment, theme font size and colour), RichTextLabel and BBCode.

## 5b slice 10, part 3: the other game fonts (2026-12-02, committed in da1c7c7)

- **Fonts the game loads (counted in the source):** Noto Sans (default and fallback), Orbitron (a variable font, drawn at its default instance, 24 uses), Rajdhani Bold, Medium and Regular (11, 3, 1), Comic Neue Regular and Bold. Their byte-identical `.bytes` copies are now in `Resources/FontData/`. `DrawStringOutline` is not used anywhere in the game, so it is not ported; the only outline use is the Label theme `outline_size` (7 places), which belongs with Label. The CJK, Arabic, Hebrew and Thai fonts are left for the locale work (they need shaping).
- **Metrics gate (Godot `get_string_size`, `get_height`, `get_ascent` for 18 font/size cases):** heights and ascents are exact for all 18; widths are exact for 14 and 1 px off for 4 (Rajdhani Medium and Regular, Comic Neue Regular and Bold, all at 28 px). Same cause as the Noto miss, probably hinted advances. `GodotFontFamilyTests` locks that in.
- **Pixel gate:** the same `p5_draw_text` scene now also draws each font at 18 and 28 px. Positions match; worst 3.211% of pixels at 1600x1200 (2.512% at 1920x1080, 2.0096% at 2400x1080), delta 235. These fonts are imported with full hinting (`hinting=3`), so Godot's edges deviate from the unhinted render more than Noto's (light hinting). Limit 3.4% and delta 240. All 31 gate folders pass; EditMode 502/502.
- **Lesson (Godot test scenes):** loading a font with `load()` inside `_draw` every frame made Godot draw solid block glyphs for fonts it had not cached yet (Rajdhani, Comic Neue); loading once and reusing the resource fixes it. Do not call `load()` per frame in test scenes.
- **Left in 5b:** Label and RichTextLabel (autowrap, ellipsis, theme size, colour and outline, BBCode), then the rest of Phase 5 (`CanvasLayer` sorting, 5c physics, 5d particles, camera, audio and the MP3 trim table).

## 5b slice 11: Label, part 1 - layout, wrapping, ellipsis and shadow (2026-12-02, committed in 3e140cb)

- **Scope came from the game:** 258 `Label` nodes in scenes plus the ones built in code. Used: font, font size and font colour overrides; horizontal Left, Center (most) and Right; vertical Top and Center; autowrap Word (2) and WordSmart (3); one TrimEllipsis; `uppercase`; a drop shadow with offset (1, 2); outlines of 3 to 10 px (11 scene and 7 code sites). Not used by the game (only by editor addons): Fill alignment, justification flags, `max_lines_visible`, `label_settings`, tab stops.
- **Rules measured (`p5_draw_label` log and frames):** each line is the font height (`ceil(ascent) + ceil(descent)`); lines are 3 px apart (default theme `line_spacing`), so 3 lines of Noto Sans 16 are 75 px; a label that wraps or trims reports a minimum width of 1; a set size smaller than the minimum is grown to it. Center uses integer halves of the slack (horizontal and vertical); the baseline is the line top plus the ascent. Wrapping is greedy at spaces and hyphens and **counts the spaces after the last word** while deciding whether a line fits, then trims them: Comic Neue Bold 18 in 330 px moves "grid" down because "...before the grid " is 333 px, though "...before the grid" is 328.8. WordSmart splits a word that does not fit on its own line at the last fitting character ("Unbreakablesu / perlongword"); Word lets it overflow. TrimEllipsis keeps the longest prefix that leaves room for U+2026 ("THIS TEXT IS TOO LO…" in 170 px).
- **Also measured (rejected):** rounding advances to whole pixels for the fonts imported with `hinting=3` (Rajdhani, Comic Neue, Orbitron) does not explain their 1 px width misses: 3 of 18 widths exact against 14 of 18 with the 1/64 rule.
- **Code:** `Scripts/Core/godot/GodotLabelLayout.cs` (engine-free: `GodotLabelLayout.Layout`, `Wrap`, `Trim`; `GodotLabelSettings`, `GodotLabelLine`, `GodotLabelLayoutResult`; enums `GodotVAlign`, `GodotAutowrap`, `GodotOverrun`, and `GodotHAlign` moved here from `GodotText.cs`, same namespace) and `Scripts/Runtime/GodotLabel.cs` (the node: `Text`, `Font`, `FontSize`, `FontColor`, `ShadowColor`, `ShadowOffset`, `LineSpacing`, alignments, `AutowrapMode`, `TextOverrunBehavior`, `Uppercase`, `Size`; `MinimumSize`, `LaidOutSize`, `LineCount`). Each line is drawn with `GodotText.DrawString`, shadow first. The top-left corner is the transform's position, as for `GodotTextureRect`; container and anchor sizing is the UI layout phase's job.
- **Godot test-scene lessons:** set a Label's `size` only after `add_child`, and set it again one frame later: the first layout runs at width 0 (one glyph per line) and grows wrapping labels to that height (up to 2025 px) on the deferred minimum-size update, and Godot never shrinks them back.
- **Gate:** scene `p5_draw_label.tscn`, twin `LabelParityScene`, job `p5_draw_label`: 22 labels (default theme, boxes with each alignment, hard line breaks, word, word-smart and centred wrapping, a long word, ellipsis, uppercase, size 28 colour, shadow, modulate 0.5, Rajdhani, Orbitron, Comic Neue wrapped and centred, Rajdhani Medium right-aligned, 11 and 12 px). Line breaks, line positions and alignment match; worst 2.1808% of pixels at 1600x1200 (1.7837% at 1920x1080, 1.4269% at 2400x1080), delta 245: glyph edge pixels (hinting, as in `p5_draw_text`) and Godot's 1 px shadow outline. Limit 2.3% and delta 250. All 34 gate folders pass; earlier numbers unchanged. The goldens for `p5_smoke`, `p5_draw_shapes` and `p5_draw_aa` are not in `goldens/godot`; the full gate set was assembled from `goldens/godot` plus those three from `runs/p5/g29`.
- **Tests:** 16 `GodotLabelLayoutTests` (12 minimum sizes, line breaks and uppercase, wrapped lines, ellipsis, alignment), all against Godot's numbers. Unity EditMode and PlayMode 520/520, console 0 errors; GodotSpace 10/10 (the host now has only the .NET 11 runtime, so the net10.0 test host was run with `DOTNET_ROLL_FORWARD=Major`).
- **Left for Label (part 2):** text outlines (`outline_size` with `font_outline_color`) and the shadow outline (`shadow_outline_size`, default 1), which need a glyph stroker. Then RichTextLabel with the BBCode converter.

## 5b slice 11, part 2: Label outlines and shadow outlines (2026-12-02, committed in 3e140cb)

- **Rule measured (`p5_draw_outline` golden):** Godot strokes each glyph with FreeType (`FT_Glyph_Stroke`, round joins) at radius **`outline_size / 4`** px: across the 96 px "1" stem with `outline_size` 10, the orange band runs from x 1255.33 to the white at 1257.83, 2.5 px on each side. The stroke covers both sides of every contour; the text drawn over it hides the inner half. Default `font_outline_color` is black and default `shadow_outline_size` is 1.
- **Order per line (Godot's four draw steps):** shadow outline and shadow (only when the shadow colour is visible), the outline (only with `outline_size` above 0 and a visible colour), then the text.
- **Code:** `GodotGlyphRasterizer.RenderStroke(font, glyph, size, radius)` (coverage of the band within the radius of the flattened contours: decided from the centre distance, supersampled 8 x 8 on the band edges; the old `Render` now shares the contour flattening); `GodotText.DrawStringOutline` (same pen placement as `DrawString`, glyph cache keyed by outline size too); `GodotLabel.OutlineSize`, `OutlineColor`, `ShadowOutlineSize`.
- **Gate:** scene `p5_draw_outline.tscn`, twin `OutlineParityScene`, job `p5_draw_outline`: 17 labels (outline 1, 3, 4, 6, 8 and 10 at 16 to 48 px, red, translucent, dark text with a light outline, shadows with outline 1 (default), 0 and 4, outline with shadow, Rajdhani Bold 36 outline 8, Orbitron 28 outline 4, Comic Neue Bold 30 outline 6, Noto Sans 96 outline 10). On the 96 px stem Unity matches Godot within 8 levels. Worst 2.6973% of pixels at 1600x1200 (2.2413% at 1920x1080, 1.793% at 2400x1080), delta 255: glyph edges (hinting, as in `p5_draw_text`); thin features can flip a whole pixel. Limit 2.9% and delta 255. `p5_draw_label` now draws its default 1 px shadow outline: worst 2.1832% (was 2.1808%), within its limit. All 37 gate folders pass.
- **Tests:** three new `GodotGlyphRasterizerTests` (empty stroke for a space and for radius 0, the stroke extends by the radius, a row across a straight stem holds 4 x radius of coverage). Unity 523/523, console 0 errors and 0 warnings; GodotSpace 10/10 (with `DOTNET_ROLL_FORWARD=Major`).
- **Left in 5b:** RichTextLabel with the BBCode converter, then `CanvasLayer` sorting. Translucent text over its own outline shows the outline's inner half in Godot as here (both draw it), so no special case is needed.

## 5b slice 12: RichTextLabel and the BBCode converter (2026-12-02, committed in 3e140cb)

- **Scope came from the game:** 28 code sites and one scene node. Most are built by `InputGlyphText.CreateLabel` (BBCode on, `fit_content`, no scrolling, WordSmart, `normal_font_size`, `default_color`, optional `normal_font`, `LinearWithMipmaps`) and filled by `InputGlyphText.Set` with `[img height=H]path[/img]` button images and `[lb]`/`[rb]` escapes; `SetButton` adds a fixed-size overlay centred both ways; `Upgrade` copies outline and shadow; the story intro uses `[center][color=#00FF00]`; the dialogue bubble and the story intro type with `visible_characters` and read `get_total_character_count`. The translation files carry no BBCode. So the plan's "BBCode-to-TMP converter" became a parser for this subset feeding the same glyph renderer as Label, not TextMeshPro: TMP lays out and rasterises text differently from Godot.
- **Rules measured (`p5_draw_rich` log and frames):** no space between lines (`line_separation` 0, unlike Label's 3); an image is centred on the text's middle, `(descent - ascent) / 2` below the baseline, so a line is as tall as the font or its tallest image (Orbitron 20 with a 27 px image: 27; Noto 28 with 38: 39); an image given only a height keeps its aspect; images, characters and line breaks each count one character, and `get_parsed_text` shows an image as a space; `visible_characters` hides characters but keeps the full layout ("extrac" typed at 53 characters sits on line 2, where "extraction" wraps); a fixed-size label centres its content vertically; `get_minimum_size` is (1, content height) with `fit_content` and (1, 0) without.
- **Code:** `Scripts/Core/godot/GodotRichText.cs` (engine-free: `GodotBbcode.Parse` / `ParsedText` / `CharacterCount` / `TryHex`, `GodotRichTextLayout.Layout` with runs, images and Godot's reported numbers) and `Scripts/Runtime/GodotRichTextLabel.cs` (the node: `Text`, `BbcodeEnabled`, `Font`, `FontSize`, `DefaultColor`, outline and shadow properties as on `GodotLabel`, alignments, `AutowrapMode`, `FitContent`, `Size`, `VisibleCharacters`, `GetTotalCharacterCount`, `GetParsedText`, `ContentSize`). `GodotLabelLayout.Wrap` now runs on `WrapRanges`, which takes any pen positions, so an image wraps as an unbreakable item of its width. Unknown tags stay as literal text, as in Godot.
- **Gate:** scene `p5_draw_rich.tscn`, twin `RichParityScene`, job `p5_draw_rich`: 13 labels (plain, inline image, wrapping with images, centred Orbitron prompt, the story intro paragraph, escapes, a typewriter stopped mid-word, the button overlay, outline, shadow, a 38 px image, two paragraphs, a four-image help line). Line breaks, line heights, image places and sizes, alignment and the typewriter match; worst 1.6061% of pixels at 1600x1200 (1.3211% at 1920x1080, 1.0569% at 2400x1080), delta 246: glyph edges (hinting) and the button image pixels, which Godot samples with mipmaps and Unity draws without (Phase 4 left mipmaps for these 128 px images to Phase 7; they look jagged until then). Limit 1.8% and delta 250. All 40 gate folders pass.
- **Tests:** 13 `GodotRichTextTests` (10 Godot measurements of lines, characters and content size, parsed text, colour and centre tags, image placement and the typewriter layout). Unity 536/536, console 0 errors and 0 warnings; GodotSpace 10/10.
- **Not done:** mipmapped image sampling (Phase 7), scrolling, selection, meta links, effects, tables, `visible_ratio`, and the CJK, Arabic, Hebrew and Thai fallback fonts (locale work).
- **Left in 5b:** `CanvasLayer` sorting. Then 5c physics, 5d particles, the camera rig, audio and the MP3 trim table.

## 5b slice 13: CanvasLayer sorting (2026-12-02, committed in 3e140cb)

- **What the game uses:** 78 code references and 19 scene nodes, all with only `layer` and `visible` (no `offset`, `rotation`, `scale` or `follow_viewport`). Layers in use: -10 (backdrop skyline), 1 (combat HUD), 5 (mission HUD), 20 (touch controls), 30 to 50 (world HUD, intros, end screens, scorecard), 90 and 100 (autoload banner and toast), 150 (dropdown popup). `BeginArrivalPresentation` and the control-scheme prompt hide and restore layers with `Visible`.
- **Code:** `Scripts/Runtime/GodotCanvasLayer.cs`. A `SortingGroup` (`sortAtRoot`) ordered by the layer number, on a new `Screen` sorting layer for 0 and above and on `Backdrop` for negative layers (`ProjectSetup.SortingLayers` is now Backdrop, Default, World, Screen; applied to `TagManager.asset`). The layer is placed in screen space before each camera renders. `GodotCanvasItem` finds its layer (cached, refreshed on any layer change or reparenting), stops modulate and filter inheritance at it, turns rendering off when the layer is hidden, and sends `_GodotLit` = 0 to `GodotCanvasLit.shader` outside layer 0 (Godot `Light2D` lights only layer 0 by default, and the game never changes the range).
- **Found while gating:** Unity works out sorting-group membership once per frame, in its player loop, so a parity scene (built and rendered in one frame) drew every layer item by its own sorting order, under the backdrop. In the game, a HUD shown on a scene change would have done the same for one frame. The layer now calls `SortingGroup.UpdateAllSortingGroups()` before each render.
- **Gate:** scene `p5_canvas_layer.tscn`, twin `CanvasLayerParityScene`, job `p5_canvas_layer`. Layers are added out of order (40, 5, a 6 under a tinted and moved Node2D, the default 1 with a 150 inside it, a hidden 30, a corner 20, then -10), the world after them, a PointLight2D under a half-transparent HUD panel, and the camera at (300, 120). Order, placement, visibility, the trace (layer numbers and visibility), unlit layers and modulate match exactly; the only differences are 1-level blend rounding inside the half-transparent panel (worst 1.2607% of pixels, delta 1). Limit 1.5% and delta 1. All 43 gate folders pass.
- **Tests:** 8 `GodotCanvasLayerTests` (viewport sizes, sorting layers and orders, placement at zoom 1 and 1.25 under a moved and scaled parent, modulate stop and layer lookup); `ProjectSettingsTests` expects the Screen sorting layer. Unity 544/544, console 0 errors and 0 warnings; GodotSpace 10/10.
- **Not done:** two layers with the same number keep Unity's group order, not necessarily Godot's tree order (the game never overlaps content on two layers with one number); `offset`, `rotation`, `scale`, `follow_viewport`; `z_index` and Y-sort inside a layer (DRAW_ORDER.md's ×64 scheme) come with the first scene that needs them.
- **Phase 5b (drawing) is complete.** Next: 5c physics, then 5d particles, the camera rig, audio and the MP3 trim table.

## 5c slice 1: CharacterBody2D motion, Godot's physics ported (2026-12-02, committed in 3e140cb)

- **Decision: port Godot's physics instead of using Unity Physics2D.** The game's movement feel depends on Godot details that Physics2D casts cannot reproduce: the 0.08 px safe margin and the recovery step that lifts a resting body out of it, the 8-step bisection, floor snapping, `floor_stop_on_slope`, `floor_block_on_wall`, one-way platforms with a margin, and the order of slides. A cast-based imitation would drift by fractions of a pixel per tick and the drift compounds. So the Godot 4.7.2 code is ported line by line, in single precision, into engine-free Core (`Scripts/Core/godot/physics/`). Godot's double constants (`CMP_EPSILON`, `FLOOR_ANGLE_THRESHOLD`, the support thresholds) are compared in double, as the C++ promotes them.
- **Code:**
  - `GodotPhysicsMath.cs`: `GVector2`, `GTransform2D` and `GRect2` with Godot's operation order.
  - `GodotShapes2D.cs`: segment, circle and rectangle shapes (projection, supports, cast supports).
  - `GodotCollisionSolver2D.cs`: the SAT solver (`godot_collision_solver_2d_sat.cpp`) for every pair of those shapes, with motion and margin, and Godot's contact generation.
  - `GodotPhysicsSpace2D.cs`: collision objects (layer, mask, exceptions, one-way shapes, platform velocity) and `test_body_motion` (recovery, cast with bisection, rest contact). Godot's BVH broadphase is a linear scan with the same box test.
  - `GodotCharacterBody2D.cs` (Core): `move_and_slide` (grounded and floating), `move_and_collide` with `cancel_sliding`, `test_move`, `apply_floor_snap`, floor, wall and ceiling state, platform velocity and `platform_on_leave`.
  - `Scripts/Runtime/GodotPhysicsBodies2D.cs`: `GodotPhysicsWorld` (the one space), `GodotCollisionShape2D`, `GodotStaticBody2D` and `GodotCharacterBody2D` components. The exact Godot pixel position is kept on the component; the Unity transform only shows it, because a round trip through Unity units would round the position every tick.
- **Gate:** scene `p5_physics_bodies.tscn`, twin `PhysicsBodiesParityScene`, job `p5_physics_bodies` (300 ticks). Five bodies: a runner (box, `floor_block_on_wall` off as in CyberShogun) that hits a low ceiling, jumps up through a one-way platform with a 10 px margin and lands on it, walks off, wall-slides on a pillar and wall-jumps; a circle that lands on a 20 degree slope, stops, walks up and down it; a floating box (as ExplorationPlayer) sliding along a box and the top wall; and a circle that lands on another character body and walks off into the pillar. **The trace (position, velocity, floor and wall state) is exact on all 300 ticks for all five bodies at the trace's 0.001 px.** Frames differ only in one or two polygon edge pixels (worst 0.0001%). Limit 0.005% and delta 255. All 46 gate folders pass.
- **Harness fix:** the trace writer rounded with a float step (`0.001f` as a double is 0.0010000000475), so values that are not whole pixels printed as 250.000012. It now rounds as Godot's `snappedf` does: `floor(v / step + 0.5) * step`, with a double step. Earlier jobs did not show it because their traced values were whole numbers.
- **Tests:** 9 `GodotPhysicsTests` (solver overlap, margin and cast; `test_body_motion` floor stop and mask; `move_and_slide` resting height against Godot's 339.925, one-way platform from below and above, floating mode walls, wall slide). Unity EditMode 551/551, PlayMode 2/2, console 0 errors; GodotSpace 10/10.
- **Not done in 5c yet:** Area2D monitoring and `body_entered`, `intersect_ray` and `intersect_shape` queries, AnimatableBody2D with `sync_to_physics` (the palace moving platform), concave and capsule shapes (the game uses none), rotated shapes inside a body (only the shape's position is read), and angular velocity of platforms.

## 5c slice 2: Area2D, ray and shape queries, moving platforms (2026-12-02, committed in 3e140cb)

- **Godot's tick order, which the port now follows.** Each physics tick runs in this order:
  1. Flush queries: AnimatableBody2D sync callbacks first, then the area signals found by the last step.
  2. All `_physics_process` calls, with node transform changes reaching the server only when transform notifications are flushed, before and after them.
  3. The step: kinematic velocities from the motion, area pairs tested at the old transforms, then the new kinematic transforms applied.

  Consequences: a signal from tick t's step is emitted, and logged, on tick t+1; others see a character body's or a platform's move only after the step. Runtime: `GodotPhysicsWorld.BeginTick()` (flush queries and transforms) and `EndTick()` (flush transforms and step) bracket a tick.
- **Code:**
  - `GodotPhysicsStep2D.cs` (Core, new):
    - `GodotAreaObject2D`: monitoring and monitorable, body and area enter/exit events counted per shape as `area_2d.cpp` does; turning monitoring off emits every exit at once.
    - The space's `Step`, `FlushQueries` and `FlushTransforms`, and the area pair update.
    - `IntersectRay`: nearest hit, `hit_from_inside`, exclude list.
    - `IntersectShape`: motion, margin, max results, areas.
  - Core `GodotCollisionObject2D`: kinematic `SetTransform` waits for the step, except the first time; `QueueTransform` waits for the transform flush.
  - Core `GodotCharacterBody2D` keeps its node transform apart from the server one.
  - Runtime: the component base is renamed `GodotCollisionNode2D`. New components:
    - `GodotAnimatableBody2D` with `sync_to_physics`: the node goes back to its last valid place until the sync callback moves it.
    - `GodotArea2D`.
- **Rule for scenes:** build each physics object inactive, configure it, then activate it. `OnEnable` registers the object with the space, and the pose must be known by then.
- **Float rounding rule.** Unity's Mono JIT may keep a float expression in double precision until it is stored (ECMA allows it). Godot rounds every operation to float, and so do IL2CPP players. This showed as a ray hit 0.0003 px off. So every expression in the physics port with more than one operation casts each intermediate with `(float)`. A single operation stored to a local, field or argument is already rounded by the store. Godot's double `CMP_EPSILON` comparisons stay in double. `GodotPhysicsMath.cs` explains the rule at the top.
- **Broadphase boxes are loose.** Godot pairs shapes whose boxes, grown by 5% of the mean side plus the BVH margin, overlap. The SAT `solve`, which counts touching as overlapping, then decides. The port used a tight, strict box test, which missed a circle touching a rectangle exactly (an `area_entered` one tick late). Area pairs and `IntersectShape` now use the grown box, so `solve` decides, as in Godot.
- **Harness:**
  - The Godot recorder gained `scene_event(data)` and joins the group `parity_recorder`, so a test scene can log signals and query results as events (types `signal` and `query`, added to both comparers).
  - The Unity runner now writes events in Godot's order within a tick: the scene's own events, then input, then the `scene` event on tick 0. The recorder runs last in Godot's tick.
- **Gate:** scene `p5_physics_areas.tscn`, twin `PhysicsAreasParityScene`, job `p5_physics_areas` (300 ticks). Contents:
  - two AnimatableBody2D platforms (sideways and up/down), each carrying a character body;
  - a Zone area with body and area signals, its monitoring switched off on tick 265 and on again on tick 272;
  - a moving Probe area;
  - a ray every 5 ticks (nearest hit and `hit_from_inside`);
  - a shape query with areas every 10 ticks.

  Query positions and normals are printed to 6 decimals, so float rounding shows. **Trace, all 164 events (153 queries, 10 signals, the scene) and every frame (0 changed pixels) match Godot exactly at all three sizes.** Limit 0.005% / 255. `p5_physics_bodies` is still exact (frames now 0 changed pixels). All 49 gate folders pass.
- **Tests:** 8 `GodotPhysicsStepTests`:
  - a kinematic move waits for the step;
  - signal timing (found at the step, emitted at the next flush);
  - monitoring off and on;
  - touching areas overlap;
  - nearest ray hit and exclude;
  - `hit_from_inside`;
  - shape query with areas and max results;
  - float rounding of `Dot`.

  Unity EditMode 559/559, PlayMode 2/2, Editor console 0 errors; GodotSpace 10/10.
- **Not done in 5c:**
  - rotated shapes inside a body (only the shape's position is read);
  - angular velocity of platforms;
  - capsule and concave shapes (the game uses none);
  - area gravity and damping overrides (the game uses none).

  Next: 5d particles, the camera rig, audio and the MP3 trim table.

## 5d: CPUParticles2D (2026-12-02, committed in 3e140cb)

- **Scope came from the game:** 14 `CPUParticles2D` emitters, no GPU particles and no textures (each particle is Godot's 1 x 1 quad). The game uses:
  - amount, lifetime, one-shot, explosiveness and pre-process;
  - direction, spread, gravity and initial velocity;
  - colour, scale min/max and one scale curve (the hazard floor);
  - point, sphere and rectangle emission;
  - `emitting` switched on and off.
- **Code** (`Scripts/Core/godot/particles/`, engine-free):
  - `GodotRandom.cs`: Godot's PCG32 `RandomPCG` with its `randf` (CLZ build) and the global `Math::rand`. It matches a Godot `RandomNumberGenerator` bit for bit.
  - `GodotCurve.cs`: `Curve::sample` (Bézier segments with tangents).
  - `GodotCpuParticleEmitter.cs`: `cpu_particles_2d.cpp` ported line by line. It covers:
    - emission phases, randomness and explosiveness, one-shot cycles and `finished`;
    - pre-processing in 1/30 s float steps;
    - per-particle seeds (`seed + 2i + cycle`);
    - every per-step force in Godot's draw order, and the damping block (it always runs and renormalises the velocity);
    - the hue matrix, which Godot applies even at zero hue (red and green lose 0.001 of blue);
    - the draw transform.

    It follows Godot's types (double times, float vectors) and the Phase 5c float rounding rule.
  - `GodotCanvas.DrawQuad`: draws one particle quad.
  - `Scripts/Runtime/GodotCpuParticles2D.cs`: the node. It keeps the exact Godot pose and draws through a child canvas item. In global mode that child is kept at the world origin, because Godot draws global particles with an identity item transform. The node steps in `Update`, or through `Process` and `PrepareDraw` in parity scenes.
- **Findings, measured with a probe scene** (since removed). The probe used 20 px particles, so each value could be read from a screenshot:
  - **An extra step on entering the tree.** A canvas item queues a redraw when it enters the tree. Godot flushes it as a deferred call before the next idle step, and its draw handler steps an emitter whose time is still zero. So a new emitter gets two steps in its first frame. A probe particle at 60 px/s had moved 3 px on recorded frame 0, not 2. Ported as `EnterTree` plus `FlushQueuedRedraw`.
  - **Rectangle emission draws y before x.** Godot writes both draws as arguments of one `Vector2` constructor, and the compiled build evaluates the second one first. With seed 1158 the particle landed at (−268.9, 41.6) in 400 x 200 extents, which only the y-first order gives.
  - **Colours are half precision.** Godot passes particle colours at half precision, then to 8 bits with round-to-nearest: colour 0.1 draws as 25 and alpha 0.9 as 229. Plain float would give 26 and 230. The node rounds each channel with `HalfPrecision` before the 8-bit vertex colour.
  - **Node scale does not change particle size** (global mode). Godot rewrites each particle's basis every step from `scale_amount`, so the game's bursts with `Scale = 2.5` still draw 1 px squares. The scale only widens the spawn offset and speeds up the initial velocity.
- **Harness:**
  - The Godot recorder seeds every emitter as it enters the tree (1157 + order) and logs `particle_seed` events, as it has since Phase 1. The twin copies this.
  - `ParityEvent.Frame` writes the recorder's frame −1 for emitters made while the scene is built.
  - The runner counts `particle_seed` as a scene-time event (before input).
- **Gate:** scene `p5_particles.tscn`, twin `ParticlesParityScene`, job `p5_particles` (240 ticks, 8 screenshots). It contains:
  - one-shot bursts created on ticks 40, 90, 150 and 200 (drone sparks and explosion, shogun slash, boss explosion with default gravity);
  - the boss thruster and the sphere-emission missile trail on moving nodes;
  - the hazard sparks (rectangle, scale curve, off on tick 120 and on on tick 160);
  - the pre-processed petals under a moving parent.

  **All 8 frames have 0 changed pixels at all three sizes, and the seed events match.** Limit 0.005% / 255. All 52 gate folders pass.
- **Tests:** 9 `GodotParticlesTests`:
  - the PCG matches Godot's printed values;
  - curve sampling;
  - half-precision colours;
  - y-first rectangle draws;
  - births spread by explosiveness;
  - one-shot `finished`;
  - pre-process;
  - the enter-tree step;
  - node scale against particle size.

  Unity EditMode 568/568, PlayMode 2/2, Editor console 0 errors; GodotSpace 10/10.
- **Not ported (unused by the game):** textures, colour ramps, emission point lists, split scale, align-to-velocity, lifetime draw orders, `request_particles_process`, physics-interpolated follow and GPU particles. Without a fixed seed, emitters draw seeds from the ported global generator; the game's seeds therefore differ from a Godot run, as they do between two Godot runs.
- **Next:** the camera rig, then audio (buses and the MP3 trim table).

## 5e: the camera rig, Camera2D (2026-12-02, not committed)

- **What the game uses** (surveyed in the Godot reference): `CodeLevel.BuildPlayer` (limits from the level bounds, position smoothing at speed 7, offset (0, -80), zoom 0.95, scale 1 / 1.35 under the 1.35 player, properties set before `add_child`, then `make_current`), `IsometricMission` (zoom 0.88, limits, smoothing 6), `ExplorationPlayer` (zoom 0.8, no smoothing), the cutscene rigs (`deployment_stage.gd` and the `*Stage.cs` cutscenes: position, zoom and offset set by script each frame, zoom multiplied by viewport size / (1920, 1080), so x and y zoom differ on non-16:9 windows), `get_screen_center_position` for the backdrops, and particles parented to the camera. PhantomCamera is registered as an autoload but never used; nothing of it is ported.
- **Code:**
  - `Scripts/Core/godot/GodotCamera2DState.cs` (engine-free): Godot 4.7.2 `scene/2d/camera_2d.cpp` ported statement by statement. It covers `get_camera_transform` (drag margins and drag offsets, smoothed limits, position smoothing, hard limits with the split rule, offset after the limits, zoom), `_update_scroll`, the setters that update at once and restore the smoothed position (offset, zoom, limits, drag offsets), enter and exit tree, `make_current`, `clear_current`, `reset_smoothing`, and the transform-changed rule (update at once only without smoothing). `GodotCameraViewport2D` is the viewport's camera slot, its camera group (`assign_next_enabled_camera_2d`), the visible size, the step deltas and the canvas transform. Godot's types: float positions, the smoothing delta narrowed to float before use, the drag terms in double (Godot writes them with a double literal); multi-operation float expressions are rounded step by step (the 5c rule).
  - `Scripts/Runtime/GodotCamera2D.cs`: `GodotViewport` (static) holds the one viewport and the Unity camera. Each time the current camera sets the canvas transform, the Unity camera moves to the view centre, its orthographic size becomes half the view height, and its aspect becomes the view's width over its height (reset to the window's own aspect when x and y zoom are equal). `GodotCamera2D` is the node: configure it while inactive, then activate it (enter tree). It reads its global position from `GlobalPositionSource`, else from the exact pose of a `GodotCollisionNode2D` parent (new `GodotGlobalTransform`), else from the Unity transform. It updates in `LateUpdate` (Godot's idle step), or through `Process` in parity scenes.
  - `GodotCanvasLayer.Place` gets its own x scale when the camera's aspect is not the window's (non-uniform zoom); with the window's aspect it computes exactly what it did before.
- **Findings** (from the Godot recording and the source):
  - Godot's own FIXME is real and matters: smoothing runs inside `get_camera_transform`, so every immediate update (setting the offset, zoom or a limit, `make_current`) takes one more smoothing step. The setters put the smoothed position back, but the screen centre they computed stays until the next update. On tick 60 of the gate the offset change moves the traced centre from x 1010.526 to 1034.062 at once.
  - The camera updates in the idle step, after the recorder writes the tick's trace and before the frame is drawn, so the traced centre is one idle step behind the node, except where a setter updated it during the tick.
  - A camera that is not current does not update at all. When it is made current again, smoothing resumes from where it stopped.
  - Camera scale has no effect on the view (Godot reads only the global position).
- **Harness:** the runner resets `GodotViewport` and gives it the render size before building each scene. A twin may implement the new `IParityPostTrace.AfterTrace(tick)`, called after the tick's trace line and before the screenshot; that is where Godot's idle step runs. `ParityRunTests` now has a 20-minute timeout, because recording every twin at three sizes can take longer than NUnit's 180 s default.
- **Gate:** scene `p5_camera.tscn`, twin `CameraParityScene`, job `p5_camera` (300 ticks, 11 screenshots). A 200 px checker, a CanvasLayer panel, a CodeLevel-style follow camera on a moving player, with offset (tick 60), zoom (90), limit (120) and smoothing-speed (150) changes, then a cutscene rig made current on tick 180 and driven like `deployment_stage.gd` (including the viewport-scaled, non-uniform zoom), and the follow camera current again on tick 260. **The trace (both cameras' current flag, zoom and screen centre every tick), the events and all 11 frames match exactly at all three sizes (0 changed pixels).** Limit 0.005% / 255. All 55 gate folders pass, and every earlier worst-case number is unchanged.
- **Tests:** 6 `GodotCameraTests`: the first tick of the gate's follow camera against the Godot golden, hard limits (one side and the split), smoothing per step, the immediate setter's extra step, non-uniform zoom in the canvas transform, and handing the viewport between cameras. Unity EditMode 574/574, PlayMode 2/2, Editor console 0 errors; GodotSpace 10/10.
- **Not ported (unused by the game):** rotation and rotation smoothing (`ignore_rotation` stays true), physics interpolation, custom viewports, editor drawing, negative zoom. The camera group keeps the order in which cameras entered, not Godot's tree order; that only matters when the current camera leaves and Godot picks the next enabled one.
- **Next:** audio (buses and the MP3 trim table). Optional: rotated shapes inside a physics body.

## 5f: audio, step 1: where Godot trims a tagged MP3 (2026-12-03, measured; nothing built yet)

The plan asked first for how Godot's trim splits between the start and the end, because Phase 4 measured only the total. Measured with throw-away probes (not in the repo):

- **Tag fields.** All 66 tagged MP3 files (60 `audio/english`, 4 `speech/AXIOM-7`, 2 `music`) are 44.1 kHz MPEG-1 with a LAME-format tag (64 written by Lavf, 1 Lavc, 1 LAME). Encoder delay is 576 in every file; padding is 576 to 1,600.
- **Length rule, exact for all 66:** Godot's sample count = (frames - 1) x 1152 - delay - padding, where "frames" counts the tag frame. This is Godot's measured length in `parity/reference/audio_lengths_godot.json`, to the sample.
- **Start, from the waveforms.** Godot 4.7.2 decoded clips through `AudioStreamPlayback.mix_audio` in a temp project (frog_jumper untouched). Unity decoded temporary Decompress On Load copies (`AudioClip.GetData` fails on Compressed In Memory clips; the temp folder was deleted). The best-matching offset of Unity's samples against Godot's:
  - untagged, 2 clips: -2 samples (RMS 0.004 to 0.011): the two decoders agree, apart from a 2-sample lag from Godot's resampler, which real Godot playback has too (0.05 ms; ignored);
  - tagged, 2 clips (`audio/english/m03.fragment3.mp3`, `music/arcade-game-jump-epic-stock-media-1-00-00.mp3`): +2,255 samples (RMS 0.004 to 0.009).
  - Against the untagged baseline, the tagged shift is 2,257 = 1,152 (tag frame) + 576 (delay) + 529 (the standard MP3 decoder delay). Unity's decoder does none of this trimming.
- **Rule for the trim table.** For a tagged file: start at sample `spf + delay + 529` of Unity's clip (spf = 1152) and play exactly Godot's sample count, so the end cut is `padding - 529`. Untagged MP3, OGG and WAV clips need no entry. Every value comes from the file's own tag, so the table can be generated from the MP3 headers and checked against `audio_lengths_godot.json`.
- **Unity facts for the player:** `AudioSource.timeSamples` sets the start sample; the stop needs a sample-accurate end (for example `SetScheduledEndTime` or a stop at the sample count), because the clip itself is longer.

### 5f step 2: the trim table (2026-12-03, not committed)

- **Code:**
  - `Scripts/Core/godot/GodotMp3Gapless.cs` (engine-free): reads the first Layer III frame and its Xing/Info + LAME tag and returns the window: start `samplesPerFrame + delay + 529`, count `xingFrames x samplesPerFrame - delay - padding` (minimp3's rule), plus the rate and the total frame count. Untagged files return false (play whole).
  - `Editor/AudioTrimTableBuilder.cs`: writes `Resources/AudioTrimTable.txt` (`res://path TAB start TAB count`, tagged files only, sorted, LF), rebuilt after any MP3 import in the Godot mirror and from the menu item *Axiom Force > Rebuild Audio Trim Table*. Rewritten only when its text changes, like `AssetIndex.txt`. A table is needed because a built player has the decoded clip, not the MP3 bytes.
  - `Scripts/Runtime/GodotAudioTrim.cs`: `TryGet(resPath, out start, out count)` for the audio player; missing entries play whole.
- **Table:** 66 entries, every start 2,257 (all files have delay 576); counts are Godot's lengths.
- **Tests:** `AudioLengthTests.TaggedMp3ClipsAreLongerByTheTagFramePlusPadding` (the Phase 4 pin) is replaced by `TaggedMp3TrimTablePlaysExactlyGodotsLength`. For each of the 66 tagged files it checks that the table equals the parser, the count is within half a sample of Godot's reference length, the clip has every frame (tag frame included), and the window ends inside the clip. The table has no other entries. Two more tests cover the measured start of `m03.fragment3` (1152 + 576 + 529) and the table format. The untagged-MP3 test now identifies tags with the same parser. Unity 578/578 (EditMode 576, PlayMode 2), console 0 errors (2 old compiler warnings); GodotSpace 10/10.
- **Next:** the audio player (start at the table's sample, stop after its count) and the buses from `default_bus_layout.tres`.

### 5f step 3: the audio players and buses (2026-12-03, not committed)

- **Godot test scene and recording.** `parity/godot/tests/p5_audio.gd`/`.tscn` plays 14 players on a fixed schedule: untagged, tagged and 24 kHz MP3, OGG and WAV; pitch 1.5; `play(0.1)`; a restart while playing; `stop()`; `stream_paused`; a looping OGG; a player that replays itself from `finished`; a code-built 16-bit tone; an `AudioStreamPlayer2D`; autoplay. Each tick it logs `audio_tick` (playing and the position in whole microseconds), and `finished` logs `audio_finished`. The golden is `parity/goldens/godot/p5_audio/` (684 events, the same at all three sizes; job `parity/jobs/p5_audio.json`, 300 frames). `compare_runs.py` and `compare_events.py` now compare the two new event types.
- **How Godot times audio here (read from the 4.7.2 source).** Movie Maker mixes 48 kHz audio, 800 frames after each drawn frame, in 512-frame steps with a carry-over (`to_mix`). Each step reads every playback through the 16.16 fixed-point resampler in 128-frame chunks. A playback that returns fewer than 512 frames is deleted in that step. The position Godot reports is the number of frames read so far, so it runs up to 128 frames ahead of what is heard. `AudioStreamPlayer` checks for the end in its idle process, so `finished` comes one frame after the mix that ended the sound. `AudioStreamPlayer2D` starts its sound and checks for the end in its next physics process; until then `playing` is already true.
- **Code (engine-free, `Scripts/Core/godot/`):**
  - `GodotAudioServer.cs`: `GodotAudioServer` (the playback list, its states, and the mix step) and `GodotAudioPlayback` (the resampler and the MP3, WAV and OGG end and loop rules). It only counts frames; there is no sample data.
  - `GodotAudioPlayerState.cs`: the shared logic of both player types (play, stop, seek, pause, polyphony, autoplay, `finished`, and the 2D player's deferred start).
  - `GodotAudioMix.cs`: `GodotDb`, `GodotAudioBuses` (Master; SFX and Music send to Master; Voice sends to SFX, with a -1 dB limiter), `GodotHardLimiter` (a statement-by-statement port) and `GodotAudioPanning2D` (`_update_panning` with no listener).
- **Code (Runtime):**
  - `GodotAudioStream.cs`: the Godot stream resource. It holds the clip, the trim start and length, and loop settings shared per path as Godot's `load()` does. It also has `Duplicate()` and `FromPcm16`, which builds tones in code.
  - `GodotAudio.cs`:
    - The `GodotAudio` hub holds the server, the buses and the players, and runs the physics step, the idle step and the mix. It also exposes `SetBusVolumeDb` and the other bus calls.
    - The hidden `GodotAudioDriver` runs these steps from `FixedUpdate`/`LateUpdate`, mixing by unscaled real time.
    - `GodotAudioVoiceFilter` applies the player gain and pan, then the limiter, then the bus gain, in `OnAudioFilterRead`.
  - `GodotAudioStreamPlayer.cs`: `GodotAudioStreamPlayerBase`, `GodotAudioStreamPlayer` and `GodotAudioStreamPlayer2D`. Each playback gets an `AudioSource` started at the trim start plus the seek position with `PlayScheduled`. `SetScheduledEndTime` stops it at Godot's length, and the model pauses, re-seeks on loop and stops it.
- **Decision: buses in code, not a Unity AudioMixer.** Unity cannot build a mixer asset from code, and it has no hard-limiter effect. The layout has only four buses, and the game changes only Master's volume. Gains and the limiter run in a per-source filter. A consequence is that the limiter runs per voice instead of on the summed Voice bus. That is the same while one voice line plays at a time.
- **Parity:** `AudioParityScene` (the twin) and the runner's `RecordAudio` (a copy of the recorder's `_record_audio`) produce **684 of 684 events equal at 1920x1080, 2400x1080 and 1600x1200**. Frames match at 0%. The trace is empty, as in Godot. Only the starting carry-over had to be fitted: every value from 224 to 255 reproduces the recording exactly, and the twin uses 240. It depends on how many frames Godot had drawn before the scene, not on the scene. All other Phase 5 twins still compare ok.
- **Known differences (not covered by parity):**
  - A looping stream jumps back at the next mix after Godot does, so up to one frame of the clip's tail plays first.
  - Godot fades a stopped sound out over one 512-frame step; Unity cuts it at the next mix.
  - With mono or surround output, pan is averaged and the limiter is skipped.
  - WAV loop modes, IMA-ADPCM/QOA seeking, beat-based looping and `AudioListener2D` are not ported; the game uses none of them.
- **Tests:**
  - `GodotAudioModelTests` (10, EditMode) covers end and `finished` timing, stop, pause, looping, pitch, the 2D deferred start, polyphony, bus chains, the limiter ceiling and 2D panning.
  - `GodotAudioVoiceTests` (PlayMode) checks that a voice starts on the clip and stops after `stop()`.
  - The suite passes: Unity 589/589 (console 0 errors) and GodotSpace 10/10.
- **Next:** move the game's audio managers (`UISoundManager`, `CombatSoundManager`, music and voice lines) onto these players, and connect the settings slider to `GodotAudio.SetBusVolumeDb(0, ...)`. Listening checks by ear have not been done.

## 5g: the four shared helpers (2026-12-03, not committed)

- **Ported.**
  - `Scripts/Runtime/OptionalArt.cs`: `Texture` and `Path` give null for a file that is not there (`GodotRes.Exists`).
  - `Scripts/Runtime/StandInAssets.cs`: the same path constants. `AddPlayer` adds a `GodotAudioStreamPlayer2D` child on the SFX bus (max distance 1200) or returns null. `Play` plays only an active player. `PlayDetached` plays a one-shot that outlives its owner. The stand-in files are still retired, so every call gives null and the game stays silent there, as in Godot.
  - `Scripts/Core/gameplay/CinematicOwnership.cs`: the capture and restore rules, and the subtitle anchors and font size. They talk to the engine through `ICinematicUiHost`. `Scripts/Runtime/UnityCinematicUiHost.cs` is the Unity side. Its control prompt stays null until Global is ported, which counts as Global absent.
  - `Scripts/Core/gameplay/CampaignArtworkRules.cs` holds the tables, cue parsing, `Focus`, the civilian regions and plate fitting. `Scripts/Runtime/CampaignArtwork.cs` draws through `GodotCanvas`, and `AttachBoss` adds two `GodotSprite2D` children (Nearest, scale 0.45, sorting order + 2).
  - `GodotCanvasItem.Unshaded` is new: Godot's `LIGHT_MODE_UNSHADED`, which the boss armour uses.
- **Fixed in the text port.** `GodotText` now floors the baseline's y to a whole pixel, as Godot's `_font_draw_glyph` does. Before this, a label at a fractional y (the squad name at y 484.91) was sampled between rows. All text jobs still compare ok.
- **Gate `p5_campaign_art`.** The Godot scene restates `CampaignArtwork` in GDScript, because the capture builds no C#. It draws:
  - the judgment_day stage, with lights at 1 s;
  - the squad at 15 s of judgment_day_intro (SURYA speaking);
  - the three civilians, the drone, a boss plate with the aftermath tint (0.55, 0.55, 0.6) and the commander;
  - the armour on a "Boss" node.

  It also logs `Focus` for 10 cue times. Results: events are exact; frames differ in at most 0.7503 percent of pixels at 1920x1080, 0.6003 percent at 2400x1080 and 1.507 percent at 1600x1200. The differences come from sprite-edge bilinear sampling and the scaled label's bottom row at 1600x1200, both known gaps. The limits are 1.8 percent and delta 220.
- **Two traps found while recording.**
  - A texture loaded inside `_draw` and not kept is freed when `_draw` returns, and Godot then draws it as solid white. The GDScript keeps a cache, as `CampaignArtwork` does.
  - A translucent tint differs by one level, because Unity modulate colours are 8-bit and Godot's are float (alpha 0.9 is 229.5). The game's tints are opaque, so the gate uses the game's tint.
  - Separately, the focus time 10.3 was changed to 10.35: at 10.3, float32 and Godot's float64 round the third decimal differently (832.812 against 832.813).
- **Tests.** `SharedHelpersPortTests` (7, EditMode) covers capture and restore, the subtitle font, cues and focus, civilian regions and fitting, and missing art and sounds. Unity passes 596/596 (console 0 errors), GodotSpace passes 10/10, and all 54 p5 parity runs compare ok.
- **Next.** The callers (the cutscene stages and mission scripts) arrive with their own phases; the helpers are ready for them.

## Phase 5 closed (2026-12-03, not committed)

- Every piece in the plan's Phase 5 work list is built and gated against Godot. All 18 p5 jobs compare ok at all three sizes (54 runs).
- Rotated shapes inside a body (left as optional in 5c) are not needed. No script builds a physics body or collision shape and then rotates it, and no scene rotates a `CollisionShape2D`. This was checked by searching `frog_jumper/scripts` and `scenes` on 2026-12-03. If a later phase finds one, `GodotBody2D` needs rotated-shape casts then.
- The "next" items in 5f step 3 and 5g move to Phase 6. That phase ports `UISoundManager`, `CombatSoundManager`, `MusicGain` and `VoiceGain` onto the audio players, and connects the volume slider to `GodotAudio.SetBusVolumeDb(0, ...)`.
- Still open for the owner: confirm the buses in code instead of a Unity AudioMixer (see 5f step 3).
- **Known gaps at close.** "Done" means every gate passes. Several gates pass within a tolerance set from the measured difference, not exactly.
  - ~~Bilinear sampling of scaled pixel art~~: fixed in 5h and 5i (blend rounding, and filtering in Godot's row order). sprites 0.04%, texrect 0.03%, textures 0.08%.
  - Text glyph edges. Glyph positions and sizes match, but edge pixels differ (text jobs: worst 2 to 3.2 percent of pixels, deltas up to 255). The plan allows edge differences. A scaled label's bottom row also differs at 1600x1200.
  - Thin (width -1) lines: Godot uses GPU lines and Unity 1 px quads. A few pixels differ per diagonal, and on windows smaller than 1920x1080 a thin line on a pixel boundary can vanish. GPU lines were tried and are 2 px wide on D3D11 (5j).
  - ~~Translucent modulate colours are 8-bit in Unity~~: fixed in 5h (float colours and Godot's 8-bit conversion; both probes exact).
  - ~~Audio: late loop, cut on stop, no limiter on mono or surround~~: fixed in 5k. The Voice limiter stays per voice; it is the same output because voice lines never overlap (5k).
  - Nobody has listened to the audio yet. The listening screen (5k) is ready for the owner.
  - Pieces of Godot not ported because the game does not use them: particle textures and colour ramps, camera rotation, WAV loop modes, `AudioListener2D` and rotated physics shapes.

## 5h: blend rounding, the cause behind most pixel gaps (2026-12-03, not committed)

- **Finding.** Godot records on Vulkan. On this GPU the colour and alpha a fragment writes are converted to 8 bits before the fixed-function blend: each channel is truncated to 16 fraction bits, then rounded half up to a 1/255 step. The blend (`SRC_ALPHA, ONE_MINUS_SRC_ALPHA`, Godot's `BLEND_MODE_MIX`, read in `material_storage.cpp`) then runs exactly on those 8-bit values. Unity on D3D11 converts differently (0.9 becomes 230, not 229), and the old premultiplied output (`Blend One OneMinusSrcAlpha`) gave it values between steps to round.
- **How it was measured.**
  - `parity/godot/tests/p5_color_probe` covers float greys and white at float alphas through `draw_rect`, `draw_colored_polygon` and a texture modulate, plus translucent colours over a float blue.
  - `parity/godot/tests/p5_alpha_probe` draws white over black at every half-way alpha (k + 0.5) / 255, nudged by ±1e-7 to ±1e-4 (2,295 cells), and a blend row.
  - The 16-bit-truncate-then-round rule matches all 2,295 cells. Plain float rounding misses 1,077 and round-half-even misses 1,153.
  - Blending the 8-bit values matches all 315 blend cells; blending 16-bit values misses 51.
- **Fix.**
  - `Resources/Shaders/GodotBlend.cginc` (`GodotTo8Bit`, `GodotFixedPointOutput`) converts the output in the shader. Every step is exact in float32.
  - `GodotCanvasLit`, `CyberDialogueBubble` and `CyberScanlines` blend straight alpha with Godot's factors (`Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha`).
  - `CanvasColor` and `CanvasVertex` now hold 0..1 floats. The byte constructor divides by 255, and `CanvasColor.FromFloat` keeps Godot float colours. The mesh uploads float32 vertex colours. Godot sends rect modulation as `float[4]` and polygon colours as `R32G32B32A32_SFLOAT`, so rounding them early was wrong; it only looked better because it partly offset the blend difference.
  - Line2D, Polygon2D, CampaignArtwork and the particle colours (half precision, as Godot's instance buffer) use `FromFloat`.
- **Result** (worst share of pixels at 1920x1080, before → after):

  | Job | Before | After |
  |---|---|---|
  | campaign_art | 0.75% | 0.09% |
  | draw_textures | 2.42% | 0.15% |
  | draw_texrect | 1.61% | 0.85% |
  | draw_sprites | 1.69% | 0.68% |
  | draw_aa | 0.30% | 0.0035% |
  | canvas_layer | 0.97% | 0.008% |
  | draw_shaders | 49.6% | 13.0% |
  | draw_animated | 0.24% | 0.03% |

  Both probes match exactly. Text jobs are unchanged (glyph edges, a separate gap). Much of what slices 5 and 7 called a bilinear-sampling gap was this rounding.
- **Gates tightened.** Each job's limit is now its worst measured value plus 15 percent, or 0 where it is exact. The four text jobs keep their old limits, which are already tighter than that rule would give. `p5_color_probe` and `p5_alpha_probe` must match exactly.
- **Harness fixes found on the way.**
  - `p5_smoke`, `p5_draw_shapes` and `p5_draw_aa` had no folder in `parity/goldens/godot` (their Godot runs were only under `parity/runs/p5/g_all*`), so every comparison since 5b skipped them silently. They are now recorded there and pass.
  - The Phase 5 goldens are not in `parity/goldens/godot.sha256`. They can be re-recorded from `parity/godot/tests`.
  - After `Write-Phase5Jobs.ps1`, do not restore every tracked job file with `git checkout`: that also reverts real limit changes. Restore only files whose content is unchanged after sorting keys.
- **Caveat.** The conversion rule was measured on this machine's GPU and driver. A different GPU running Godot could round differently; the probes would show it.

## 5i: texture filtering in Godot's row order (2026-12-03, not committed)

- **Finding.** Unity's V runs up from the bottom and Godot's runs down from the top. The two GPU samplers agree only away from texel boundaries:
  - **Nearest.** On an exact boundary, Godot takes the texel below it in its own top-down rows, while `floor` on Unity's flipped V took the one above. The 1.5x Nearest sprite in `p5_draw_sprites` lost 565 pixels to this, all on y boundaries. Godot's x ties are float32 UV rounding and already matched.
  - **Linear.** The hardware quantises each filter weight, and on the flipped V a row's quantised weight is not the mirror of Godot's. Scaled Linear art shifted by a fraction of a texel.
- **Fix** (`GodotCanvasLit.shader`, `GodotCanvasItem.cs`):
  - The mesh carries Godot's own `(u, v)` as `uv2`, and the shader filters in Godot's row order.
  - Nearest uses `ceil(st.y) - 1` on the flipped V, which is the same texel as Godot's `floor`.
  - Linear (`GodotBilinear`) reads the four texels with `Load`, flips rows itself, clamps at the edges, and rounds each weight to 1/256.
  - Three weight rules were measured at 1920x1080 (worst share of differing pixels):

    | Weight rule | sprites | texrect | textures |
    |---|---|---|---|
    | rounded to 1/256 (used) | 0.038% | 0.030% | 0.077% |
    | truncated to 1/256 | 0.17% | 0.48% | 1.45% |
    | not quantised | 0.11% | 0.30% | 0.61% |
    | hardware `Sample` (before) | 0.63% | 0.85% | 0.15% |

- **Result.** sprites 0.68% → 0.04%, texrect 0.85% → 0.03%, textures 0.15% → 0.08%, animated 0.027% → 0.016%. The limits for these jobs, and for campaign_art, were tightened. A limit is never loosened.
- **Not changed.** `CyberDialogueBubble.shader` still samples with the hardware sampler. It is only used by the shaders job, whose gap (about 13%) is a separate matter.

## 5j: thin lines, tried and kept as quads (2026-12-03, not committed)

- **What the remaining gap is.** At 1600x1200 the scene is drawn at scale 5/6. A width -1 line is a quad 1 Godot pixel wide, which is 0.83 screen pixels there. A line exactly on a pixel boundary (y -300 lands on screen row boundary 350) then covers no pixel centre and disappears. Godot's GPU line always lights one pixel per step, so it shows the row above. The same happens to the top edge of the thin outline rect. At 1920x1080 and 2400x1080 the quads match apart from a few diagonal pixels (`p5_draw_shapes` 0.003%).
- **Tried: real GPU lines** (`MeshTopology.Lines` through `GodotCanvasMesh.AddLine`). Unity's D3D11 lines came out 2 pixels wide, with doubled corners: with multisampling on, D3D11 rasterises lines as rectangles, not with the diamond-exit rule. Nudging the line points by 1/256 px did not change that. Shapes got worse (0.003% → 0.032%), so the change was reverted.
- **Possible fix, not built:** make the thin quad 1 *screen* pixel wide (1 / screen scale in Godot pixels). `GodotCanvasItem` would need the camera's screen scale and would have to redraw when the window size changes. In the game, this matters only for width -1 lines on windows smaller than 1920x1080, where such a line can vanish. Worth doing if a scene shows it.

## 5k: audio gaps, the bus decision and the listening screen (2026-12-03, not committed)

- **Owner decision (2026-12-03, "it is up to you"): the buses stay in code**, not in a Unity AudioMixer.
  - Unity's mixer has no hard limiter, so the Voice bus's -1 dB limiter would need a native plugin, plus a second volume path for the settings slider.
  - The one thing a summed bus would change is the limiter, and it cannot be heard in this game. Only the Voice bus has a limiter, and voice lines never overlap: mission lines go one by one through `MissionSpeechQueue`'s single player, and the `StoryIntro` and `deployment_cutscene` narrators never play during a mission. So the per-voice limiter (player gain, then limiter, then bus gain) gives the same output.
- **Stop and pause fade.** `GodotAudioVoiceFilter.FadeOut` ramps linearly to silence over 512 output frames, Godot's fade-out mix step. The voice is not reused until the ramp is done (0.1 s real-time fallback, for when no audio device runs). A pause fades first, then pauses the source.
- **Gapless loops.** Each voice has two lanes (AudioSource plus filter).
  - For a looping stream, lane A is scheduled to end at Godot's loop end with `SetScheduledEndTime`. Lane B starts the next pass from the loop point at that same DSP time (`PlayScheduled`), and the lanes swap each pass.
  - Before, the source played past the loop end into the MP3 padding, then silence, and jumped back at the next sync. That was up to one frame late on every music loop.
  - The model's loop count is no longer used to seek.
- **Mono and surround output.** The limiter now runs on every output layout, using a stereo scratch buffer:
  - surround takes the front left and right channels and scales the rest by the average gain;
  - mono is limited as a centred pair and written back as its average.
  - Pan on mono output stays averaged: Unity has already folded the clip to one channel.
- **Listening screen for the owner.** Menu *Axiom Force > Audio Listening Test* (`Editor/AudioListeningTestMenu.cs`, `Scripts/Runtime/AudioListeningTest.cs`) opens an unsaved scene and enters Play Mode. It has buttons for: the music loop (with a jump to 4 s before the seam), stop and pause fade on a voice line, the voice line at +12 dB through the limiter, a left-to-right 2D panning sweep, and the master volume. Each test says what to listen for. Nobody has listened yet.
- **Tests:** `GodotAudioVoiceTests` covers stop fading then stopping, loop scheduling (lane B at the loop point), the fade ramp (half volume at 256 frames, silence after 512, reset), the limiter on mono and 5.1, and the listening screen's players. p5_audio is still exact.
- **Text glyph edges: left as they are** (decision under "it is up to you"). Matching them needs a port of FreeType's hinting rasteriser. The plan allows edge differences, and glyph positions and sizes already match.

