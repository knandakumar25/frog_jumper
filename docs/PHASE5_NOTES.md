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
