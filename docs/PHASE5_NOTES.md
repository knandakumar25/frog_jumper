# Phase 5 notes (in progress)

## 5.0: test harness (done 2026-12-01)

- Test scenes live in Godot at `res://tools/parity/tests/` (copied in only while recording by `Invoke-GodotCapture.ps1`). Unity twins and the runner are in `AxiomForce/Assets/AxiomForce/Tests/PlayMode/Parity/` (job parser, trace writer, scene contract and registry, `ParityRunner`, `ParityRunTests`).
- Smoke job `parity/jobs/p5_smoke.json` is written by `parity/tools/Write-Phase5Jobs.ps1`.
- Result: two Godot recordings are identical (0% changed pixels). Unity vs Godot at 1920x1080: trace ok, events ok, frames 4/4 identical once the top banner strip (y 0-50) is masked. The banner is a Godot autoload key-hint bar ("AXIOM-OS v4.7"), not part of the smoke scene; its Unity twin belongs to a later phase.
- Pitfalls found: a relative output path made Godot write into `frog_jumper/parity/` (script now forces absolute paths); the test assembly has no `IsExternalInit` shim, so use readonly structs, not records; run the Unity test with `unity command test run --mode playmode --async-tests true` (the Editor is open, so `unity test` refuses).
- Godot's C# assembly and import cache were rebuilt (generated files only; 21 `.translation` files differ from the Phase 1 manifest).

## Left

- Run the full suites, then sub-phase 5a (approved). 5b to 5d need the owner's go-ahead. Nothing is committed.

## 5a: tweens and deferred calls (done 2026-12-01, not committed)

- **Code:** `Scripts/Core/godot/GodotEasing.cs` (all 12 transitions x 4 eases), `GodotTween.cs` (steps, chain/parallel, delay, loops, callbacks, leftover-delta hand-off, kill/pause), `GodotDeferredQueue.cs` (`call_deferred`); `Scripts/Runtime/GodotTweenRunner.cs` (steps tweens each frame in creation order, flushes the queue in `LateUpdate`).
- **Gate:** `parity/reference/tween_golden.json` was made in Godot with `Tween.interpolate_value` (48 curves x 41 samples). `GodotTweenTests` matches it within 2e-5 relative (float precision) and 7 more tests pin the step logic.
- **Facts found:** Godot's enum order is Linear, Sine, Quint, Quart, Quad, Expo, Elastic, **Cubic**, **Circ**, Bounce, Back, Spring. Expo carries 0.001 / 1.001 correction terms. Godot evaluates the curves in 32-bit float, so the port rounds inputs and result to float.
- **Not compared against a live Godot tween yet:** the step logic (chain, parallel, loops) follows `tween.cpp` and is unit-tested, but no Godot-recorded multi-step tween trace exists. Add one in 5b when a drawn test scene can carry it.
- **Left in 5a's plan, handled by mapping rather than code:** `AddChild`/`QueueFree` are Unity's hierarchy and `Destroy`; signals are C# events. Tween property paths (`modulate:a`, `scale`) become getter/setter lambdas at the call site.

## 5b slice 1: shape drawing (done 2026-12-01, not committed)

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
