# Phase 15: GdUnit4 port and parity report

Started 2026-12-06. Not committed. This is a working report: it records what has been verified and, just as
important, what has not.

## 1. Test port status

The Godot reference has 83 GdUnit4 files with 408 tests (`frog_jumper/tests/`).

**Ported so far (20 Unity PlayMode tests, 20/20 pass):**

| Godot file | Unity tests | Notes |
|---|---|---|
| `test_act_ii_end_screen.gd` (2) | `Phase15PortedUiTests` | Unity screen rebuilt to the Godot node tree on 2026-12-06 |
| `test_act_iii_start_screen.gd` (2) | `Phase15PortedUiTests` | same |
| `test_written_localization.gd` (8) | `Phase15LocalizationTests` (6, language service only) | Screen-level live-language checks not ported (see HANDOFF) |
| `test_input_prompts.gd` (25) | `Phase15InputPromptTests` (4) | 21 not yet ported; Godot InputMap scratch-action tests need translated fixtures |
| `test_level_selection_2d.gd` (5) | `Phase15LevelSelectionTests` (4) | Button wiring and unlock-based enable states not ported (Unity gates them on account readiness) |

**Triage of all 83 files by area.** The "Unity coverage" column names the existing Unity test files for that area.
This is a mapping by area, **not** a test-by-test comparison: it does not prove each Godot assertion has a Unity
equivalent. Each file still needs its Godot assertions checked against the Unity scene before it counts as ported.

| Area | Files | Tests | Unity coverage today |
|---|---|---|---|
| Missions and combat | 22 | 132 | `Phase9PlayerTests`, `Phase10BossTests`, `Phase11MissionTests`, `Phase12MissionTests`, Core progress tests |
| Cutscenes | 25 | 124 | `Phase13CutsceneTests`, `Phase13CutsceneMetadataTests`, parity job `p13_cutscenes` |
| Input | 3 | 41 | `Phase7InputTests` |
| Menus, HUD and accounts | 13 | 39 | `Phase8MenuTests`, `Phase8NavigationTests`, `AccountAuthenticationTests`, `FrontEndLeaderboardTests` |
| Assets, audio, localization, infrastructure | 11 | 40 | `GodotAudioVoiceTests`, `SoundManagerTests`, Phase 4 import checks |
| World and cities | 8 | 32 | `Phase14WorldTests`, `Phase14SceneTests`, `WorldExpansionPhase3Tests` |

Per-file list (area | file | tests):

```
Assets, audio, localization, infrastructure|cyber_frog_mechanics_gdunit4|5
Assets, audio, localization, infrastructure|game_manager_gdunit4|4
Assets, audio, localization, infrastructure|game_manager|0
Assets, audio, localization, infrastructure|infrastructure|0
Assets, audio, localization, infrastructure|rendered_character_assets|6
Assets, audio, localization, infrastructure|scene_cleanup|1
Assets, audio, localization, infrastructure|shogun_art_study|6
Assets, audio, localization, infrastructure|spritecook_enemy_visuals|2
Assets, audio, localization, infrastructure|stand_in_assets|5
Assets, audio, localization, infrastructure|voice_bus|3
Assets, audio, localization, infrastructure|written_localization|8
Cutscenes (Phase 13)|act_ii_opening|6
Cutscenes (Phase 13)|apex_bastion_aftermath|4
Cutscenes (Phase 13)|apex_bastion_intro|3
Cutscenes (Phase 13)|concrete_wildfire_intro|6
Cutscenes (Phase 13)|cyber_grave_aftermath|4
Cutscenes (Phase 13)|cyber_grave_intro|3
Cutscenes (Phase 13)|cyber_nexus_aftermath|4
Cutscenes (Phase 13)|cyber_nexus_intro|3
Cutscenes (Phase 13)|deployment_cutscene|8
Cutscenes (Phase 13)|foundry_forge_aftermath|4
Cutscenes (Phase 13)|foundry_forge_intro|4
Cutscenes (Phase 13)|judgment_day_aftermath|4
Cutscenes (Phase 13)|judgment_day_intro|3
Cutscenes (Phase 13)|later_cinematic_lifecycle|3
Cutscenes (Phase 13)|names_without_numbers_aftermath|4
Cutscenes (Phase 13)|names_without_numbers|7
Cutscenes (Phase 13)|neon_rust_aftermath|9
Cutscenes (Phase 13)|neon_rust_intro|9
Cutscenes (Phase 13)|shattered_aegis_intro|10
Cutscenes (Phase 13)|spire_outer_hull_aftermath|4
Cutscenes (Phase 13)|spire_outer_hull_intro|3
Cutscenes (Phase 13)|stratos_docks_aftermath|4
Cutscenes (Phase 13)|stratos_docks_intro|3
Cutscenes (Phase 13)|tokyo_remembers|5
Cutscenes (Phase 13)|wildfire_aftermath|7
Input (Phase 7)|combat_input_map|3
Input (Phase 7)|input_prompts|25
Input (Phase 7)|touch_controls|13
Menus, HUD and accounts (Phases 6-8)|account_deletion_link|2
Menus, HUD and accounts (Phases 6-8)|account_saves|3
Menus, HUD and accounts (Phases 6-8)|act_ii_end_screen|2
Menus, HUD and accounts (Phases 6-8)|act_iii_start_screen|2
Menus, HUD and accounts (Phases 6-8)|animated_menu_backdrops|2
Menus, HUD and accounts (Phases 6-8)|browser_signin|2
Menus, HUD and accounts (Phases 6-8)|character_selection_abilities|5
Menus, HUD and accounts (Phases 6-8)|character_upgrade_screen|4
Menus, HUD and accounts (Phases 6-8)|cyber_combat_hud_and_mechanics|5
Menus, HUD and accounts (Phases 6-8)|cyber_dialogue_bubble|2
Menus, HUD and accounts (Phases 6-8)|level_selection_2d|5
Menus, HUD and accounts (Phases 6-8)|menu_session_focus|3
Menus, HUD and accounts (Phases 6-8)|startup_2d|2
Missions and combat (Phases 9-12)|aegis_fortress|10
Missions and combat (Phases 9-12)|apex_bastion_mission|3
Missions and combat (Phases 9-12)|campaign_levels|10
Missions and combat (Phases 9-12)|campaign_results_save|2
Missions and combat (Phases 9-12)|campaign_unlock_high_water|1
Missions and combat (Phases 9-12)|cyber_grave_mission|3
Missions and combat (Phases 9-12)|cyber_nexus_mission|3
Missions and combat (Phases 9-12)|foundry_forge_mission|3
Missions and combat (Phases 9-12)|judgment_day_mission|3
Missions and combat (Phases 9-12)|later_combat_repair|8
Missions and combat (Phases 9-12)|level1_2d_cyber_shogun|9
Missions and combat (Phases 9-12)|mission_readability|7
Missions and combat (Phases 9-12)|mission_speech_queue|9
Missions and combat (Phases 9-12)|neon_rust_gameplay|10
Missions and combat (Phases 9-12)|operative_swap|4
Missions and combat (Phases 9-12)|phase4_hazards_and_audio|4
Missions and combat (Phases 9-12)|phase5_boss_and_victory|6
Missions and combat (Phases 9-12)|phase6_operative_synergy|6
Missions and combat (Phases 9-12)|signature_abilities|11
Missions and combat (Phases 9-12)|spire_outer_hull_mission|3
Missions and combat (Phases 9-12)|stratos_docks_mission|3
Missions and combat (Phases 9-12)|wildfire_gameplay|14
World and cities (Phase 14)|all_cities|4
World and cities (Phase 14)|kyoto_city|4
World and cities (Phase 14)|world_expansion_phase1|3
World and cities (Phase 14)|world_expansion_phase2|3
World and cities (Phase 14)|world_expansion_phase3|3
World and cities (Phase 14)|world_expansion_phase4|3
World and cities (Phase 14)|world_exploration|2
World and cities (Phase 14)|world_phase1_play|10
```

## 2. Recommended order for the remaining ports

1. Input and localization (`test_input_prompts` 25, `test_touch_controls` 13, `test_written_localization` 8): player-facing, easy to regress.
2. Missions and combat (132): gameplay rules and per-mission behaviour.
3. Account, saves and sign-in (`test_account_saves`, `test_browser_signin`, `test_account_deletion_link`, `test_campaign_results_save`): store-relevant.
4. World and cities (32).
5. Cutscenes last (124): most are "builds, seeks, finishes once" checks that `Phase13CutsceneTests` already exercises for all 15 scenes; port only assertions not already covered.

## 3. Differences found so far

| Area | Difference | Status |
|---|---|---|
| Act II end / Act III start screens | Unity had a simplified layout | Fixed 2026-12-06 (node tree matches Godot) |
| Act II / III screens | Escape and Enter shortcuts, button hover and focus styles not ported | Open |
| Act II / III screens | Layout uses uGUI layout groups; pixel positions not compared (no `p15` parity job yet) | Open |
| Level selection | Button wiring and unlock-based enable states untested in Unity (account gating) | Open |

## 4. Scene parity review (61 scenes)

**Not started.** Phases 11 to 14 each passed a parity job at three resolutions for their own scenes. A
side-by-side review of all 61 scenes is still to be run and recorded here.

## 5. Store items (not parity, but open for Phase 15)

- Android package name, iOS bundle identifier, team and signing IDs: deferred by the owner.
- App-store guard: BLOCKED (4 critical, 6 high). Reading the findings, most are false positives from Unity's `Library/` cache or a dev-only `#if` block; the missing `PrivacyInfo.xcprivacy` and privacy-policy link are real and open.

## 6. Scene parity runs

| Scene job | Size | Result | Notes |
|---|---|---|---|
| `act_ii_end_screen` | 1920x1080, 2400x1080, 1600x1200 | all ok: worst 4.81 / 4.15 / 4.30 percent at channel tolerance 32; trace ok, events ok | Limit 5 percent in `parity/jobs/act_ii_end_screen.json` |
| `act_iii_start_screen` | 1920x1080, 2400x1080, 1600x1200 | all ok: worst 3.94 / 3.44 / 3.48 percent; trace ok, events ok | Limit 4 percent |

- Recorded 2026-12-06 with `Phase15ActScreensParityTests` (Unity twin `Phase15ActScreensParityScene`), output `parity/runs/p15/unity`, compared with `Compare-ParityRuns.ps1` against copies of the Godot goldens in `parity/runs/p15/godot` (scratch, not committed).
- Godot was re-recorded on 2026-12-06 for these two jobs at all three sizes (`Invoke-GodotCapture.ps1`, 6 runs, 0 failed), promoted into `parity/goldens/godot/`, and `goldens/godot.sha256` was regenerated (3813 lines). The 1920x1080 result was identical to the older provisional golden. The first 1600x1200 run failed at 8.1 and 5.2 percent until the twin used Godot's stretch scale (logical view 1920x1440), as the Phase 8 twin does.
- Known remaining differences: the Godot recording includes the global AXIOM-OS control-prompt banner (a separate autoload, not part of the screen; the Unity twin does not mount it); TMP versus Godot glyph edges; card top border 3 px in Godot; button fills slightly lighter in Unity; Escape/Enter shortcuts and hover/focus styles not ported.
- 59 of 61 scenes have not been reviewed side by side beyond the Phase 8 to 14 jobs that already passed. Next: front-end screens that already have a Unity twin (`p8_screens`) can be re-recorded the same way; the rest need a twin first.

## 7. What the earlier parity jobs actually cover (read from `parity/godot/tests/*.gd`, 2026-12-06)

The plan's Phase 15 gate says "every scene has passed its parity gate". Reading the fixtures shows that the Phase 9 to 14 jobs are small component fixtures, not whole-scene recordings. Phase 8 is the only phase that recorded most of its screens.

| Phase job | What the Godot fixture exercises | Scenes (of the plan's 61) it really covers |
|---|---|---|
| `p8_menu`, `p8_screens`, `p8_selectors` | main_menu, game_home, level_selection, loading_screen, operative_upgrade_screen, story_intro, falling_character, character_selection, leaderboard | 9 of Phase 8's 11 (not deployment_cutscene by these three; `p8_transitions` covers navigation, pause_menu not confirmed) |
| `p9_player`, `p9_hud` | cyber_shogun, cyber_combat_hud, cyber_victory_scorecard | 3 of Phase 9's 8 (main_character, palace_operative, collectable, finish, CyberDialogueBubble not) |
| `p10_bosses` | cyber_boss_mech_2d, cyber_drone_2d, cyber_hazard_floor_2d, cyber_laser_grid_2d | 4 of 5 (cyber_boss_missile_2d not). The p10 comparison reports 93 to 98 trace tick differences (first: `CyberDrone2D` velocity) with frames passing; check that these are the accepted limits recorded in the job file |
| `p11_missions` | `PalacePlatform`, `PalaceMovingPlatform`, `PalaceObjective`, `AbilityGate` primitives | 0 whole level scenes (level1 to level4 never recorded as scenes) |
| `p12_later` | one `CoolantVent` and floor | 0 whole level scenes (level5 to level12, act screens before this work) |
| `p13_cutscenes` | `CyberGraveIntro` Seek/Finish and the cyber_grave stage art | 1 of 15 cutscenes |
| `p14_world` | `NeoKyotoWorld` weather schedule and `ExplorationPlayer` projection and grid | 0 whole scenes (neo_kyoto, isometric_operative and the six city missions never recorded) |
| `act_ii_end_screen`, `act_iii_start_screen` (Phase 15, this report section 6) | the two screens, at three sizes | 2 of 2 |

**Result:** about 18 of the 61 scenes have a real side-by-side recording. The other roughly 43 (all of level1 to level12, 14 of 15 cutscenes, neo_kyoto and the city missions, and several Phase 9 pieces) have only component-level evidence plus Unity tests. The gate as written is not met, and it cannot be met by re-recording the old goldens: each of those scenes needs a Godot job (the per-scene job files exist in `parity/jobs/` and goldens at 1920x1080 only) **and a Unity twin** to be recorded and compared.

**Options for the owner:**
1. Record whole-scene parity for all roughly 43 scenes (large: a twin per scene, plus Godot recordings; Godot takes about 4 minutes per full cutscene).
2. Narrow the gate to what the fixtures prove, and accept the component fixtures plus the Unity test suites as the parity evidence for the rest.
3. Pick the highest-risk scenes (for example level1, level4 boss, neo_kyoto, one cutscene per act) for whole-scene recordings, and accept option 2 for the others.

## 8. Level 1 whole-scene attempt (2026-12-06, option 3 start)

I took "yes" to the three options as the recommended one (option 3: whole-scene recordings for the riskiest scenes only) and started with `level1_arrival` (600 ticks, a frame every 60 ticks, "rest" timeline; Godot golden at 1920x1080 only).

**What was built:** `Phase15LevelCaptureTests` runs the production `PalaceMission` on a Unity camera linked to `GodotViewport`, lets it run 600 physics ticks, and saves 11 frames to `parity/runs/p15/level1/unity/frames` (scratch, not committed). It passes and writes the frames.

**What the first comparison shows (frame 300):**
- The ground, platforms, beacon and camera position line up with Godot at the same screen positions. That is real evidence the geometry and camera port are right.
- The Godot frame also has a pixel-art backdrop, the player (`CyberShogun`) and a sentry, the HUD (operative panel, points, objective, squad strip), a dialogue box and the control-hint line. The Unity frame has only a plain stand-in city silhouette and the world geometry.
- **Not yet known whether these are real gaps or capture limits.** The backdrop layer, HUD and dialogue are overlay canvases, which a render texture cannot draw; the actors may be drawn the same way or missing. A second-camera approach drew the HUD but a full-screen layer then covered the world and the squad strip laid out wrongly, so it is left off (`captureOverlays = false`).
- No numeric comparison was run: with the overlays missing, the percentage would only measure the capture limit, not the game.

**To finish level1:** make the capture render overlay canvases correctly (or run the real game view and capture the screen), check whether the player and sentry are visible in the Unity mission, then compare all 11 frames and the per-node trace (Godot's trace lists about 60 nodes per tick by exact path, such as `Actors/PurgeSentry01/SpriteCookBody`, which Unity would have to report the same way). This is a larger job than one session step and should be its own task.

## 9. Gameplay camera and glow (2026-12-06)

The real level scene had no Unity camera, so a loaded level drew nothing; every earlier test supplied its own camera. `GameplayCamera` now creates one (when none is linked), renders to a window-sized texture, applies the Godot glow port, and displays it under the HUD. Level 1 in the real scene now renders with Godot-like colours and a following camera. Open: HUD is not glowed; no numeric comparison with the Godot golden yet (needs the capture test to use this path); level 4 boss, open world and one cutscene per act still need whole-scene recordings.

### Level 1 measurement after the glow (2026-12-06, 1920x1080, 10 frames)

With the glow on the capture camera, frames differ from the Godot golden by more than 32 on any channel in **4.8 to 5.6 %** of the world rows (rows 130 to 960) and **10.0 to 10.6 %** of the whole frame; mean absolute difference 10.7 to 11.5 (was about 46 % of the world rows before the glow). The remaining gap is the HUD, dialogue and hint line (not captured by this harness) plus likely texture filtering (Godot draws the backdrop with nearest filtering; Unity here is bilinear). This is a picture-only measure of one scene at one size; there is no per-node trace comparison, and it is not a pass against a stated limit.

## 10. Mission suite, title card, arrival intros, level 4 and open world (2026-12-06)

**Fixed in code:**
- `CodeLevel.BuildTitleCard` now shows the Godot title card (act heading for missions 1 and 5, "MISSION n: TITLE", objective; held 3.2 s, faded over 1.2 s; city operations show one line). Before this the `TitleCardTitle` and `TitleCardObjective` hooks were never used.
- Missions 2, 3 and 4 never played their arrival intros (`BeginArrivalPresentation` was never called). They do now. The arrival freezes game time, hides the mission HUD and pauses the music until the intro finishes, as Godot does. In tests the intro finishes at once because its art is not loaded there.

**Mission suite (`Phase15MissionSuiteTests`, levels 6 to 12):** squad of six, three fragments, heading and blocked extraction pass for all seven. Twelve Godot actors have no Unity counterpart in missions 8 to 12 (flak/cryo/siphon vents, the throne-room, apex-ascent, airlock and VTOL triggers, and the three Cyber-Nexus nodes). The test pins that exact list, so it fails if a gap closes or a new one opens. These are **open gaps, not accepted differences.**

**Whole-scene captures (`Phase15LevelCaptureTests`, compare with `parity/tools/compare_frames.py`):**

| Job | Whole frame >32 | World rows >32 | Reading |
|---|---|---|---|
| `level1_arrival` | 10.1 to 10.6 % | 4.9 to 5.5 % | close; HUD and dialogue not captured |
| `level4_arrival` | about 61 % | about 62 % | **not comparable.** The Godot golden is the 120 s arrival cutscene covering the world; overlay canvases cannot be captured in this harness, so Unity shows the bare world |
| `neo_kyoto_arrival` | about 97 % | about 98 % | **real gap.** The Unity frame is a blank blue field with a crosshair and a box. The top-down tiles, buildings, markers and HUD text in the Godot frame do not appear; the open world has no working gameplay camera or tile rendering in this path |

So level 4 and the open world are **not** shown to match. The open world needs its own renderer and camera work before it can be compared.

**Test status after these edits:** PlayMode batch 102 of 102 passed on the final run. An earlier batch run had six input tests fail (`Phase7InputTests` x4, `Phase8InputParityTests`, `Phase15CombatInputTests`); each passes alone and the batch passed on rerun, so the cause was not found. Treat as flaky, not fixed. EditMode: the CLI showed passing lines but I did not capture a clean total.

### 10b. Open world fixed to render (2026-12-06, later the same day)

The "blank blue field" was real: `NeoKyotoWorld` created no Unity camera, drew the minimap unclipped in world space, and used the side-view operative animation instead of Godot's top-down sheet. The earlier Phase 14 "world parity" scene is a drawing fixture, not the real world, so it never showed this. Fixes:
- `NeoKyotoWorld` adds a `GameplayCamera` (no glow: Godot's world scene has no WorldEnvironment) and a `GodotCamera2D` on the player at (0, -40), zoom 0.8, no smoothing.
- The minimap sits on a screen-space `GodotCanvasLayer` at the top right (260 x 180, 24 px from the edges); `WorldMap` clips its drawing to its box, as Godot's `ClipContents` does.
- `ExplorationPlayer` uses `operative_N.png` (4 x 8 sheet, scale 0.65, offset -23) and the Godot frame rule `facing * 4 + stride frame`.

`neo_kyoto_arrival` now differs from the golden in about **57 % of the frame** (down from 97 %). It is **not matched**. Remaining visible differences: Godot spawns at Lantern Plaza on a wider road layout with fewer buildings, and its HUD text, location markers and heading are not captured here (screen-space overlays). The spawn position and prop layout need a separate comparison of `WorldSave.AfterMission`, the world's `Progress` and the chunk generator against Godot.

### 10c. Open world matches (2026-12-06)

`NeoKyotoWorld` never placed the player at the saved position inside its chunk (Godot's `Place`), so the player stood at the chunk corner and the view showed another part of the city. Fixed. `neo_kyoto_arrival` now differs from the golden by **0.7 % of the whole frame and 0.4 % of the world rows (threshold 32)** at ticks 60 to 540, which is the HUD text and markers that overlay canvases keep out of the capture. Tick 0 differs by 43 %: Godot has not finished streaming its chunks on its first frame. Supersedes the 57 % figure in 10b.

### 10d. Mission actor gaps reduced, and the app-store guard (2026-12-06)

**Mission actors.** Missions 8 to 12 now build their coolant vents at Godot's positions (`StandardLaterMission.AddCoolantVent`; `CryoVent1/2`, `FlakCoolantVent1/2`, `SiphonCoolantVent1/2`). Stratos Docks' exit is named `VtolBoardingRampTrigger` and Apex Bastion's `ThroneRoomAscentTrigger`, as in Godot, at the same positions. Five gaps remain and the test pins them: Spire `AirlockBreachTrigger` (Unity's exit is at x 27300, Godot's at 26800), Cyber-Nexus `ApexAscentTrigger` (same offset) and `NodeAlpha/Beta/Gamma` (Unity has one core terminal, Godot three quantum nodes). Those are layout and design differences, not names; closing them means porting the Godot mission layouts.

**App-store guard** (run on the Unity project root, 2026-12-06, after the icon and privacy edits): `BLOCKED`, 3 critical. All three reviewed and judged false positives:
- `APPLE-2.1-STAGING-BACKEND` at `ServiceEndpoints.cs:27`: the localhost URL is inside `#if UNITY_EDITOR || DEVELOPMENT_BUILD`; release builds get empty addresses unless `Resources/ServiceEndpoints.json` is filled in. The guard does not read preprocessor conditions.
- `APPLE-3.1.1-EXTERNAL-PAYMENT` and `GOOGLE-PLAY-BILLING` at `Library/PackageCache/.../xxHash3.AVX2.cs:21`: Unity package code (a hash function), no payments. The game has no purchases.
The guard also said: no Xcode or Gradle project exists before export, so `Info.plist` and Gradle settings were not read; scan the exported projects when the owner supplies the IDs. The human checks (privacy manifest, account deletion, privacy-policy link) are listed in section 5 and remain open.

## 10e. Closing the four open items (2026-12-06)

- **Level 4 intro:** captured from the real screen at 1920x1080 (`Level4IntroScreenCapture`, `GameViewSizer`) and compared with `goldens/godot/level4_arrival` (`compare_frames.py level4_screen 32 level4_arrival`). Whole-frame differences are 13.6% at tick 0 rising to 24% at tick 480 (mean absolute 14 to 19). The Aegis stage was ported earlier; the remaining gap is the stage art, which still differs from Godot's frame by frame. Not closed: the Concrete Wildfire and Neon Rust stages were not re-checked for the same port faults.
- **Level 1 HUD and dialogue:** captured with `Level1ScreenCapture`. Found and fixed: the combat HUD prefab had no Canvas (operative panel, Points and combo never drew); the combo banner stayed visible because `GetComponent ?? AddComponent` keeps a destroyed-object stand-in in the Editor (replaced with `TryGetComponent` in `CyberCombatHud`, `SquadStrip`, `FrontEndMenuSettings`); the squad strip had no anchor. Now 5.6% (tick 240) to 7.3% (tick 480) whole-frame differences. Still different: title-card brightness and font, the controls hint text and position, dialogue box border.
- **Mission layouts:** the five missing actors now exist at Godot's positions (Spire `AirlockBreachTrigger` and terminal; Cyber-Nexus `ApexAscentTrigger`, `NodeAlpha`, `NodeBeta`, `NodeGamma`, with all-three-overridden logic). The pinned gap list in `Phase15MissionSuiteTests` is now empty.
- **Unported GdUnit4 tests:** only `test_campaign_unlock_high_water.gd` was ported this session (`Phase15CampaignUnlockTests`). About 389 of the 408 Godot tests are still unported; this item is **not finished**.
- Skip button now matches Godot's size, position and "binding: Skip" label.
- Verification: full PlayMode run 105 of 105 expected (104 passed before the new unlock test, which passed on its own run). The app-store guard (run earlier) ended `BLOCKED.` on false positives in `Library/PackageCache` and `ServiceEndpoints.cs`; no native project exists to scan.

## 10f. Further test porting (2026-12-06)

Added to `Phase15CutsceneSuiteTests`: owned audio stops on finish, a removed overlay completes at most once, and missing art finishes once within a few frames (all 16 overlays). The missing-art test found a real fault: stages load in `Awake` with their own default art folder, so three overlays (Shattered Aegis intro, Neon Rust and Names Without Numbers aftermaths) ignored the overlay's art path. `CutsceneStageBase.Reload()` now applies it. Full PlayMode run: 108 of 108 passed. Still unported: most of the other Godot test files (menus and HUD, accounts, assets and audio, world and cities, combat, bespoke cutscene files); the Godot suite has 408 test functions and this port covers a fraction of them by table.

## 10g. More test porting and four Unity fixes (2026-12-06)

New PlayMode files: `Phase15SquadAndStateTests` (6), `Phase15ScorecardSaveTests` (2), `Phase15SignatureAbilityTests` (8), `Phase15Level1Tests` (8), `Phase15WildfireGameplayTests` (7), `Phase15LaterMissionGameplayTests` (7), `Phase15ReadabilityAndBossTests` (7), `Phase15WorldPlayerTests` (9). Real gaps found by the ports and fixed:
- Mission completion was never saved: the scorecard now settles the save (`CyberVictoryScorecard.PersistCompletion`) and holds Continue until it finishes.
- Ability gates never answered player abilities: `AbilityGate.All` registry, notified from `CyberShogun.TriggerSignatureAbility`.
- Cutscene stages ignored a changed art path: `CutsceneStageBase.Reload()`.
- `ExplorationPlayer` lacked Godot's bike/boat/attack/defend/dodge/vitals API and used a different damage model; it now matches (`ToggleBikeAt`, `ToggleBoatAt`, `ExecuteAttack`, `ExecuteDefend`, `ExecuteDodge`, `RestoreFullVitals`, `TickTimers`, profile armour, shield-first absorption).
Not ported: Godot's `InspectionState` dictionary has no Unity equivalent, so those assertions are checked on the objects behind them (weather, definition, catalog counts).
Verification: full PlayMode run 162 of 162 passed. Roughly 300 of the 408 Godot tests are still unported (touch controls, input prompts, localisation, account/sign-in, most intro/aftermath cutscene suites, world quests, menus); this item is **not** complete.

## 10h. Touch, input prompts, localisation, account, cutscenes, world quests and menus (2026-12-06)

New PlayMode files: `Phase15TouchRulesTests` (6), `Phase15InputPromptRulesTests` (13), `Phase15LocalizedResultsTests` (3), `Phase15CutsceneSkipTests` (4), `Phase15WorldPlayerTests` (9), `Phase15ReadabilityAndBossTests` (7), `Phase15WorldQuestTests` (14), `Phase15SpeechQueueTests` (7), `Phase15NamesMissionTests` (4), `Phase15DeploymentTests` (3), `Phase15ActIIOpeningTests` (1), `Phase15RosterTests` (1). `Phase8MenuTests` gained four account and sign-in tests (8 in all).

Unity fixes the ports found:
- The results card was not localised and did not re-translate on a language change; it now uses the `WildfireText` keys and `LocaleService.LanguageChanged`.
- Cutscene skip ignored the controller and Enter; it now follows the `cinematic_skip` action.
- `NeoKyotoWorld` had no input, movement, combat waves, quests, travel or preview hooks; it was ported (`Press`, `Interact`, `AdvanceObjective`, `CompleteQuest`, `EnterMission`, `EnterOperation`, `TravelTo` and the `Preview*` hooks).
- `ExplorationPlayer` movement speeds and damage model now match Godot.

Not ported (no Unity counterpart): Godot node-path and mouse-filter checks, the transit "Free transit" button, the map ItemList count, the Turkish synthetic translation, the loading-screen logo, `InspectionState` dictionary fields, the BrowserSignInUI node, and the upgrade-screen node hierarchy. Roughly 250 of the 408 Godot tests remain unported (the rest of the intro and aftermath suites, menu focus, character upgrade screen, HUD and mechanics, hazards, voice bus, SpriteCook visuals and animated backdrops).

## 10i. Blocking mission gaps found and fixed (2026-12-07)

Porting `test_campaign_levels.gd` showed that parts of the later missions had never been ported:
- Missions 7 to 12 had only a floor and two walls: 18 to 21 catwalks and 8 wall columns each were missing.
- Missions 7 to 12 spawned the wrong enemy groups (8 instead of 14, under other names) and never started the boss support waves, so none could be finished.
- Missions 9 and 10 had gates tied to wrong objective ids; gates, lasers, boundary walls and some terminals and exits in missions 8 to 12 differed from Godot.
- Nothing called the Mission 5 recovery consoles or the Mission 6 captive pods, so neither mission could be finished.
All are fixed to Godot's values. `Phase15LaterMissionCompletionTests` plays missions 6 to 12 to extraction through their spawned groups and bosses; `Phase15InteractionInputTests` presses the attack key at a console and a pod.

Test runner: `FocusIndependentInput` stops input tests failing when the Editor window is not in front (the previous settings are restored after each run).

Also added: `Phase15UpgradeScreenTests`, `Phase15HazardTests`, `Phase15CombatMechanicsTests`, `Phase15CampaignLevelsTests`, `Phase15FrogMechanicsTests` (EditMode) and two menu focus tests.

Verification after the mission fixes: full PlayMode 244/244 and full EditMode 824/824.

Open: godot's test only checked the first memory fragment per level; some second and third fragments (levels 4, 5, 6, 9 to 12) float above ground at Godot's own positions and are only checked for jump reach. None of the mission fixes has been played by hand.

## 10j. The game did not run in real play (found and fixed 2026-12-07)

Section 10i's "reaches extraction" results drove the missions from test code. Real play was broken further, because several things were only ever advanced by tests:
- The operative, bosses, drones, sentries, boss projectiles, boss missiles and interlocks had no physics update. Holding the move key did nothing.
- The physics world was never ticked, so no area trigger fired (hazards, lasers, pickups, water, finish line).
- Timed lasers and hazard floors never cycled.
- A trigger did not follow a parent moved after creation, and a laser length or floor width set after creation was ignored.
- Reading input after a keyboard or controller was removed threw an exception.

Fixes: `FixedUpdate`/`Update` on the objects above, a jump buffer, `GodotPhysicsDriver` and `GodotPhysicsTickEnd`, `GodotCollisionNode2D.SyncAll`, hazard resizing, and a removed-device guard in `GameActions`.

`Phase15LiveSimulationTests` calls no step methods: the move key moves the operative in Mission 1, a hazard floor hurts, a timed laser cycles, and an idle operative stands unhurt at the start of all 12 missions.

Verification: full PlayMode 248/248 and EditMode 824/824.

Open: no mission has been played by hand, and no player build has been made, so earlier phase sign-offs should not be read as "playable". The unused `isometric_operative` scene (Godot never opens it either) is only partly ported and its operative cannot move.

## 11. Removing the Godot dependency (2026-12-07, done)

- Owner request: record the reference screenshots, then delete Godot.
- The accounts server moved to `accounts/` (same Compose project `axiom-force`, same database volume). Database backed up first; server tests 182/182.
- Tests and import tools read `reference/godot/`, a local git-ignored copy of the Godot project. EditMode 824/824 against it.
- All parity jobs were recorded at three sizes into `parity/goldens/godot_final/` (1.7 GB, local only): 310 runs, 0 failed, none blank; hashes in `goldens/godot_final.sha256`.
- Proof: with `frog_jumper/`'s project file, assets, scripts, scenes, docs, tools, backend, `.env`, Compose file and cache temporarily renamed, EditMode passed 824/824 and PlayMode 249/249. (`tests/` was locked by another program and stayed; nothing in Unity reads it.)
- The Godot app and `frog_jumper/` can be deleted by the owner.
- Found while checking: `ProjectVersion.txt` says Unity 6000.6.12f1 (since 2026-12-04), but the docs and the export image tag in `compose.yaml` still say 6000.6.11f1.
- Recording makes reference pictures only. It does not compare them with Unity; that review is still open.
- Before committing: the repo uses a sparse checkout, so `accounts/` must be added to its patterns, and Git's old tracked `backend/` paths need an owner decision.
