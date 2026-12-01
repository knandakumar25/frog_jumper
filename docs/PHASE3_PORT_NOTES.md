# Phase 3 port notes: engine-free core (2026-12-01)

Phase 3 copies the 44 engine-free Godot sources into `AxiomForce.Core` and runs the engine-free NUnit tests as Unity EditMode tests. This file records every difference from Godot, as the plan's gate requires. Re-check the source diff with `pwsh parity/tools/Test-CoreSourceDiff.ps1`.

## Result

- **Sources:** 44 of 44 copied to `AxiomForce/Assets/AxiomForce/Scripts/Core/`, keeping Godot's folder names (`actors`, `gameplay`, `managers`, `world`, `world/cities`). 41 are byte-identical to Godot. 3 differ by 1 to 3 lines each (below).
- **Tests:** 402 ported Godot tests pass in Unity EditMode. With the 7 Phase 2 settings tests and the 10 GodotSpace tests, the Unity run is **419/419**, and the console shows 0 errors and 0 warnings.
- **The plan's "526/526" gate is not met in Phase 3, on purpose.** 124 of the 526 tests need code that later phases port. They were not copied, and each is listed below with its phase. 402 + 124 = 526.
- **Editor used:** Unity 6000.6.11f1 (the planned 6000.3.29f1 is not installed). The owner kept it; see "Decisions".

## Why the compile needed help

Unity compiles C# 9 with .NET Standard 2.1. The Godot code is C# 14 on .NET 10. These additions let the same source compile unchanged:

| File | Purpose |
|---|---|
| `Assets/csc.rsp` | `-langversion:latest` (records, `required`, record structs) and `-nullable:annotations` (so `string?` compiles without nullable warnings). |
| `Core/Compat/CompilerShims.cs` | Internal `IsExternalInit`, `RequiredMemberAttribute`, `CompilerFeatureRequiredAttribute`, `SetsRequiredMembersAttribute`. The compiler only needs them to exist. |
| `Core/Compat/LinqPolyfills.cs` | `MinBy` and `MaxBy` (.NET 6) with .NET's tie and empty-sequence behaviour. |

`System.Text.Json`, `HttpClient` and `Task` already compile in this Editor, so no package or DLL was added.

## Source changes (the three non-identical files)

| ID | File | Change | Reason |
|---|---|---|---|
| S1 | `managers/SaveStore.cs` | `AuthManager.Instance` becomes `AuthGateway.Sender`; `AuthManager.ApiBaseUrl` becomes `AuthGateway.ApiBaseUrl`; one doc `cref` follows. | `AuthManager` is a Godot node ported in Phase 6. Core cannot name it. |
| S2 | `world/WorldDefinition.cs` | Two `IReadOnlySet<T>` declarations become `HashSet<T>`. | Unity's runtime has no public `IReadOnlySet<T>`. |
| S3 | `world/WorldQuestRules.cs` | `PlayableQuestIds` becomes `HashSet<string>`. | Same. |

## New files (not in Godot)

| File | Purpose |
|---|---|
| `Core/managers/AuthGateway.cs` | `IAuthorizedSender` plus a static holder. **Phase 6's `AuthManager` must implement the interface and set `AuthGateway.Sender` at start-up**, which restores Godot's call path. Until then the save store behaves as signed out. |
| `Core/managers/CharacterProgressionManager.cs` | The engine-free half of Godot's `CharacterProgressionManager`, copied verbatim by line range: `MaxLevel`, `MaxUpgradeRank`, `StorageKey`, the three model classes, the augmentation table, `GetRequiredSparksForLevel`, `GetUpgradeDefs`. It is a static class. `CampaignProgressionState` and the tests need it, but the plan listed the whole manager under Phase 6. **Phase 6 must keep this static class and give the node a different name.** |
| `Tests/EditMode/GodotReference.cs` | Finds `frog_jumper/` (env `AXIOM_GODOT_ROOT`, else a sibling folder) for tests that read shipped files. |
| `Tests/EditMode/GlobalUsings.cs` | Stands in for .NET's implicit usings. |
| `Tests/EditMode/TestCompat.cs` | Test-only `ToHexString`, `ToHexStringLower`, `Sha256`, `ReadExactly`. |
| `parity/tools/Test-CoreSourceDiff.ps1` | The source-diff gate. |

## Test changes (7 of 33 files differ from Godot)

- 18 Godot test files walk up to `project.godot`; the copies start at `GodotReference.Root` instead. (Only 2 of those remain after deferrals: `ArtRegenerationSpecTests`, `LaterCampaignMediaTests`.)
- `WorldFingerprintTests`, `LaterCampaignMediaTests`, `ArtRegenerationSpecTests`: hash and stream calls go through `TestCompat`.
- `KyotoCityTests` (2 assertions) and `LocaleCatalogTests` (1): `Has.Count.EqualTo(n)` became `.Count()` with `Is.EqualTo(n)`. Unity's bundled NUnit cannot read `Count` on arrays.
- `AccountLinksTests`: the 5-case `AuthManager.SessionEnded` test is removed.
- `WorldExpansionPhase3Tests`: the weather-cycle test is removed.

## Tests deferred to the phase that owns their code (124)

| Phase | Tests | Count | Needs |
|---|---|---|---|
| 6 | `MusicGainTests`, `VoiceGainTests` | 6 | `MusicGain`, `VoiceGain` |
| 6 | `AccountLinksTests.OnlyMissingAccountOrSessionSignsOut` | 5 | `AuthManager.SessionEnded` |
| 7 | `ControllerGlyphCatalogTests`, `InputPromptFamilyTests`, `TouchLayoutTests` | 70 | input and touch classes (two use `Godot`) |
| 13 | `ActTransitionTests` and the 13 cutscene `*IntroTests`/`*AftermathTests` | 42 | the cutscene classes |
| 14 | `WorldExpansionPhase3Tests.WeatherState_CyclesPredictablyAcrossFortyEightMinutePeriod` | 1 | `NeoKyotoWorld` |

Counts come from `[Test]` and `[TestCase]` attributes in the Godot files and add up exactly (402 + 124 = 526).

## Phase 2 fix found on the way

`AxiomForce.Tests.EditMode.asmdef` had `"includePlatforms": "Editor"` (a string). The Unity 6000.6 test runner then listed no tests from that assembly. It is now `[ "Editor" ]`.

## Decisions (owner, 2026-12-01)

The owner reviewed the judgment calls made while building Phase 3 and kept all of them:

1. **Editor:** keep Unity 6000.6.11f1, the only installed Editor. Unity upgraded the packages when it first opened the project (URP 17.3 to 17.6, Test Framework 1.6 to 1.8 and others). Drift Circuit stays on 6000.3.29f1. The Docker export image in `compose.yaml` and `unity-export/README.md` still names 6000.3.29f1; it is a Phase 15 item (check that a GameCI 6000.6.11f1 tag exists first).
2. **Compile route:** keep `Assets/csc.rsp` with `-langversion:latest` and the `Core/Compat` shims, so the Godot sources stay byte-identical. The risk is that the language override is unofficial; re-check it when the Editor version changes.
3. **`CharacterProgressionManager`:** keep the static class of the same name in Core. Phase 6 names the node differently.
4. **`HttpSaveStore`:** keep it in Core behind `AuthGateway`. Phase 6's `AuthManager` implements `IAuthorizedSender` and sets `AuthGateway.Sender`.
5. **Test gate:** narrowed to 402 now. The 124 deferred tests are written into the gates of Phases 6, 7, 13 and 14 in the plan.
6. **Commits (when asked):** three. First the Editor and package move; then the Phase 3 code, tests, `csc.rsp` and the gate script; then the documents.