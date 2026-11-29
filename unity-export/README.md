# Unity exports

Exports run only after the owner names a target. They run through the local, opt-in Docker Compose `export` service, never through GitHub Actions, on start-up, or as part of testing.

```powershell
docker compose run --rm export            # prints usage and exits (inert)
docker compose run --rm export linux      # one target: linux, windows, web or android
```

| Target | Output |
|---|---|
| `linux` | `Builds/linux/AxiomForce.x86_64` |
| `windows` | `Builds/windows/AxiomForce.exe` |
| `web` | `Builds/web/site` |
| `android` | `Builds/android/AxiomForce.aab` |

**Requirements:**
- The Unity project is in `AxiomForce/`.
- A Unity license file is in `./unity-license/Unity_lic.ulf` (ignored by git).
- The `unityci/editor:ubuntu-6000.3.29f1-linux-il2cpp-4` image. It is several GB and is not pulled until the first real export.

**How a build runs:**
- `unity-export/export.sh` calls `AxiomForce.Editor.BuildScript.PerformBuild`, which builds every enabled Build Settings scene.
- iOS and macOS signing are done on a Mac, not in this container.
- The setup is adapted from Drift Circuit's (`../axiom_force_racing/export/`).

**Before any `android` export:**
- Run the app-store compliance check described in the workspace `AGENTS.md`.
- Android and iOS store settings, such as package name, signing and permissions, are set in Phase 15 of `docs/UNITY_CONVERSION_PLAN.md`.
