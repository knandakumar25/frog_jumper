# Unity exports

Exports run only after the owner names a target. They run through the local, opt-in Docker Compose `export` service, never through GitHub Actions, on start-up, or as part of testing.

```powershell
docker compose run --rm export            # prints usage and exits (inert)
docker compose run --rm export linux      # one target: linux, windows, web, android, macos or ios
```

| Target | Output |
|---|---|
| `linux` | `Builds/linux/AxiomForce.x86_64` |
| `windows` | `Builds/windows/AxiomForce.exe` |
| `web` | `Builds/web/site` |
| `android` | `Builds/android/AxiomForce.aab` |
| `macos` | `Builds/macos/AxiomForce.app` (unsigned; sign and notarize on a Mac) |
| `ios` | `Builds/ios/xcode-project` (Xcode project handoff, not an IPA) |

**Requirements:**
- The Unity project is in `AxiomForce/`.
- A Unity license file is in `./unity-license/Unity_lic.ulf` (ignored by git).
- A GameCI `unityci/editor` image for Unity 6000.6.11f1. Each target needs its own module image (verified on Docker Hub, 2026-12-06). The compose default is the Linux one; for the others set `GAMECI_IMAGE_TAG` for that one run, for example `$env:GAMECI_IMAGE_TAG='ubuntu-6000.6.11f1-webgl-4'`. Images are several GB each and are not pulled until the first real export of that target.

  | Target | `GAMECI_IMAGE_TAG` |
  |---|---|
  | `linux` (default) | `ubuntu-6000.6.11f1-linux-il2cpp-4` |
  | `windows` | `ubuntu-6000.6.11f1-windows-mono-4` |
  | `web` | `ubuntu-6000.6.11f1-webgl-4` |
  | `android` | `ubuntu-6000.6.11f1-android-4` |
  | `macos` | `ubuntu-6000.6.11f1-mac-mono-4` |
  | `ios` | `ubuntu-6000.6.11f1-ios-4` |

**How a build runs:**
- `unity-export/export.sh` calls `AxiomForce.Editor.BuildScript.PerformBuild`, which builds every enabled Build Settings scene.
- iOS and macOS signing, notarization and archiving are done on a Mac, not in this container.
- The setup is adapted from Drift Circuit's (`../axiom_force_racing/export/`).

**Before any `android` export:**
- Run the app-store compliance check described in the workspace `AGENTS.md`.
- Android and iOS store settings, such as package name, signing and permissions, are set in Phase 15 of `docs/UNITY_CONVERSION_PLAN.md`.
