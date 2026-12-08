---
inclusion: fileMatch
fileMatchPattern: ["AxiomForce/**/*.cs", "AxiomForce/**/*.shader", "shared/**/*.cs"]
---

# Unity code

- 1 Unity unit = 100 pixels; pixel Y points down (`PixelSpace`). Physics steps at 1/60 s. Gamma colour space.
- Movement, collision and triggers use the `Ax...2D` classes stepped by `AxPhysicsDriver`, **not** Unity Physics2D.
- A test that calls a step method by hand does not prove the behaviour happens in real play. Test through real input and frames.
- Load assets with `AssetPaths.Load<T>("app://assets/...")`, never a hard-coded Unity path.
- Project settings come from `AxiomForce.Editor.ProjectSetup.Apply()`. Change them there, not by hand.
- Keep each `.meta` file with its asset when moving or renaming.
- Draw order and collision layers: `docs/DRAW_ORDER.md`.
