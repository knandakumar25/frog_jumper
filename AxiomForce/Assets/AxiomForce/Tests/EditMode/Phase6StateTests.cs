using System.Collections.Generic;
using System.Linq;
using AxiomForce;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Exercises the ported the original manager contracts against the imported Unity resources.</summary>
public sealed class Phase6StateTests
{
    private GameObject _root;

    /// <summary>Creates an isolated manager root without Boot, sign-in, or scene transitions.</summary>
    [SetUp]
    public void SetUp() => _root = new GameObject("Phase 6 state test");

    /// <summary>Releases managed subscriptions and restores any patched font assets.</summary>
    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(_root);
        OperativeRoster.BeginLevel(1);
    }

    /// <summary>Ports the application manager's default, transition, and invalid-state contracts.</summary>
    [Test]
    public void GameManagerNotifiesOnceForValidChangesAndKeepsPlayerData()
    {
        var game = _root.AddComponent<GameManager>();
        game.Initialize();
        Assert.That(game.CurrentState, Is.EqualTo(GameManager.State.MainMenu));
        Assert.That(game.PlayerUsername, Is.Empty);
        Assert.That(game.PlayerLevel, Is.EqualTo(1));

        var transitions = new List<GameManager.State>();
        game.StateChanged += transitions.Add;
        game.PlayerUsername = "CyberShogun";
        game.PlayerLevel = 9;
        game.SetGameState(GameManager.State.StoryIntro);
        game.SetGameState(GameManager.State.Gameplay);
        game.SetGameState(GameManager.State.Gameplay);
        LogAssert.Expect(LogType.Warning, "GameManager ignored unknown game state: -1");
        game.SetGameState((GameManager.State)(-1));
        game.SetGameState(GameManager.State.Paused);
        game.SetGameState(GameManager.State.GameOver);

        Assert.That(transitions, Is.EqualTo(new[]
        {
            GameManager.State.StoryIntro, GameManager.State.Gameplay, GameManager.State.Paused, GameManager.State.GameOver
        }));
        Assert.That(game.PlayerUsername, Is.EqualTo("CyberShogun"));
        Assert.That(game.PlayerLevel, Is.EqualTo(9));
    }

    /// <summary>Ports the runtime replay and final-mission boundary checks from the original.</summary>
    [Test]
    public void CampaignReplayKeepsHighWaterAndFinalMissionStaysTwelve()
    {
        var global = _root.AddComponent<Global>();
        global.Initialize();
        global.UnlockedLevels = 9;
        for (int mission = 9; mission <= 11; mission++)
        {
            global.UnlockNextLevel(mission);
            Assert.That(global.UnlockedLevels, Is.EqualTo(mission + 1));
        }
        global.UnlockNextLevel(12);
        global.UnlockNextLevel(5);
        var replayRoster = CampaignProgress.PrepareMission(1, "Surya Prime");

        Assert.That(global.UnlockedLevels, Is.EqualTo(12));
        Assert.That(global.SelectedCharacter, Is.EqualTo(OperativeRoster.Starter));
        Assert.That(replayRoster.IsUnlocked("Surya Prime"), Is.False);
    }

    /// <summary>Checks narrative aliases, current card translations, and missing archival entries.</summary>
    [Test]
    public void LanguageChangeRefreshesNarrativeBeforeNotifying()
    {
        var locale = _root.AddComponent<LocaleService>();
        locale.Initialize();
        var narrative = _root.AddComponent<NarrativeManager>();
        narrative.Initialize();
        Assert.That(narrative.LoadedLocale, Is.EqualTo("english"));
        Assert.That(narrative.GetLevelTitle(12), Is.EqualTo("Judgment Day"));

        string titleAtChange = "";
        locale.LanguageChanged += _ => titleAtChange = narrative.GetLevelTitle("12");
        locale.ApplyLocale("es-MX");

        Assert.That(locale.Language.Iso, Is.EqualTo("es"));
        Assert.That(narrative.LoadedLocale, Is.EqualTo("spanish"));
        Assert.That(titleAtChange, Is.EqualTo("Día del juicio"));
        Assert.That(locale.Translate("Judgment Day"), Is.EqualTo("Día del juicio"));
        Assert.That(narrative.GetDialogue(12, -1), Is.Empty);
        Assert.That(narrative.GetLevel(999), Is.Empty);
    }

    /// <summary>Checks the English fallback when a recognized language has no narrative file.</summary>
    [Test]
    public void MissingNarrativeUsesEnglishFile()
    {
        var narrative = _root.AddComponent<NarrativeManager>();
        LogAssert.Expect(LogType.Warning, "NarrativeManager: No narrative file for locale 'eurofrench', falling back to 'english'.");
        narrative.LoadForLocale("fr-CA", path => path.EndsWith("english.json", System.StringComparison.Ordinal)
            ? AssetPaths.LoadText(path) : null);
        Assert.That(narrative.LoadedLocale, Is.EqualTo("english"));
        Assert.That(narrative.GetLevel(1), Is.Not.Empty);
    }

    /// <summary>Compares actual TMP asset references in each fallback chain with the planned the original order.</summary>
    [Test]
    public void LanguageUpdatesStyledFontsInOrderAndUsesCairoForArabic()
    {
        var locale = _root.AddComponent<LocaleService>();
        locale.Initialize();
        string folder = "app://assets/fonts/";
        TMP_FontAsset orbitron = AssetPaths.LoadTmpFont(folder + "Orbitron-VariableFont.ttf");
        TMP_FontAsset cairo = AssetPaths.LoadTmpFont(folder + "Cairo.ttf");
        TMP_FontAsset notoArabic = AssetPaths.LoadTmpFont(folder + "NotoSansArabic.ttf");

        locale.ApplyLocale("zh-Hant-HK");
        var cjk = AssetPaths.LoadTmpFont(folder + "NotoSansCJKtc-Regular.otf");
        Assert.That(new[] { orbitron, cairo, notoArabic, cjk }.All(font => font != null), Is.True);
        Assert.That(orbitron.fallbackFontAssetTable, Is.EqualTo(new[] { cjk, notoArabic, cairo }));
        Assert.That(locale.ThemeFallback, Is.SameAs(cjk));

        locale.ApplyLocale("ar");
        Assert.That(locale.ThemeFallback, Is.SameAs(cairo));
        Assert.That(locale.ThemeDefaultFont, Is.SameAs(cairo));
        Assert.That(locale.ThemeButtonFont, Is.SameAs(cairo));
        Assert.That(orbitron.fallbackFontAssetTable, Is.EqualTo(new[] { cairo, notoArabic }));
    }

    /// <summary>Continue initializes a legacy world once and a selected entrance preserves recorded exploration.</summary>
    [Test]
    public async Task ContinueDoesNotRewriteExistingWorldAndWaypointKeepsExploration()
    {
        var store = new InMemorySaveStore();
        var slot = await store.CreateSlotAsync("Oceanus");
        await store.CommitAsync(slot.Id, new SlotCommit(slot.Revision, LevelAtLeast: 4));

        var migrated = await WorldStorage.ResolveCampaignContinueAsync(slot.Id, store);
        var original = WorldStorage.Read(migrated);
        Assert.That(original, Is.Not.Null);
        Assert.That(original.Mission, Is.EqualTo(3));
        Assert.That(original.Operative, Is.EqualTo("Oceanus"));
        var progressed = original with { WorldTimeMinutes = 450 };
        await WorldStorage.SaveAsync(slot.Id, progressed, store);
        var saved = await store.GetSlotAsync(slot.Id);

        var continued = await WorldStorage.ResolveCampaignContinueAsync(slot.Id, store);
        Assert.That(continued.Slot.Revision, Is.EqualTo(saved.Slot.Revision));
        Assert.That(WorldStorage.Read(continued), Is.EqualTo(progressed));

        await WorldStorage.SaveMissionEntranceAsync(slot.Id, 2, 4, store);
        var selected = await store.GetSlotAsync(slot.Id);
        Assert.That(WorldStorage.Read(selected), Is.EqualTo(progressed with { Waypoint = WorldCatalog.Entrances[1].Position }));
    }

    /// <summary>Preserves the original sparks curve, alias, upgrade purchase, and respec behavior.</summary>
    [Test]
    public void ProgressionSpendsTheSameSparksAndRefundsTheSameRanks()
    {
        var progression = _root.AddComponent<CharacterProgressionService>();
        progression.Initialize();
        Assert.That(progression.GlobalSparksBank, Is.EqualTo(250));
        progression.AddSparks("Phoenicia", 100);
        Assert.That(progression.GlobalSparksBank, Is.EqualTo(350));
        Assert.That(progression.LevelUp("Aura Phoenicia"), Is.True);

        var hero = progression.GetOperativeData("Phoenicia");
        Assert.That(hero.Level, Is.EqualTo(2));
        Assert.That(hero.CurrentSparks, Is.Zero);
        Assert.That(progression.PurchaseUpgrade("Aura Phoenicia", 0), Is.True);
        Assert.That(progression.PurchaseUpgrade("Aura Phoenicia", 0), Is.False);
        Assert.That(hero.UpgradeRanks[0], Is.EqualTo(1));

        progression.RespecUpgrades("Aura Phoenicia");
        Assert.That(hero.UpgradeRanks, Is.EqualTo(new[] { 0, 0, 0 }));
        Assert.That(hero.SkillPoints, Is.EqualTo(1));
    }

    /// <summary>Checks that a pulse speed change retains the shared phase and that local offsets apply in radians.</summary>
    [Test]
    public void NeonPulseKeepsPhaseAcrossASpeedChange()
    {
        var neon = _root.AddComponent<NeonPulseManager>();
        neon.Initialize();
        Assert.That(neon.GetPulseValue(), Is.EqualTo(0.5f));
        neon.Advance(Mathf.PI / 4f);
        Assert.That(neon.GetPulseValue(), Is.EqualTo(1f).Within(0.0001f));
        neon.SetPulseSpeed(1f);
        Assert.That(neon.GetPulseValueWithOffset(Mathf.PI), Is.EqualTo(0f).Within(0.0001f));
        neon.Advance(Mathf.PI / 2f);
        Assert.That(neon.GetPulseValue(), Is.EqualTo(0.5f).Within(0.0001f));
    }
}
