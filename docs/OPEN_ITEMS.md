# Open items (2026-12-07)

- **Nobody has played the game by hand.** Open-world combat and quests are the least checked part.
- **Screens have not all been compared** with `reference/screenshots/`; the open world is known to look different.
  Use `tools/screenshots/compare_frames.py` or compare by eye.
- **No export has been run.** The export image tag in `compose.yaml` is for Editor 6000.6.11f1, while the project
  is on 6000.6.12f1.
- **Store readiness is blocked:** the iOS privacy manifest (`PrivacyInfo.xcprivacy`) and an in-game privacy-policy
  link are missing.
- **Android package name, iOS bundle identifier and signing** are not set (deferred by the owner).
- **macOS signing and notarization and the iOS archive** must be done on a Mac.
- Some older behaviour checks have not been rewritten as Unity tests.
- The scripts in `tools/cutscene/` and `tools/localization/` have not been run against this folder layout.
