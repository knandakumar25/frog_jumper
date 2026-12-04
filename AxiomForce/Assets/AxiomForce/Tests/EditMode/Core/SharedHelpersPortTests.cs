namespace AxiomForce.Tests;

using NUnit.Framework;

/// <summary>
/// Phase 5: the four shared helpers (<see cref="OptionalArt"/>, <see cref="StandInAssets"/>,
/// <see cref="CinematicOwnership"/>, <see cref="CampaignArtwork"/> with <see cref="CampaignArtworkRules"/>). The drawing
/// itself is gated by the p5_campaign_art parity job; these tests pin the rules the picture cannot show.
/// UNITY PORT TEST (Phase 5, new).
/// </summary>
[TestFixture]
public class SharedHelpersPortTests
{
    /// <summary>A recording stand-in for the engine side of <see cref="CinematicOwnership"/>.</summary>
    private sealed class FakeHost : ICinematicUiHost
    {
        public GodotMouseMode MouseMode { get; set; } = GodotMouseMode.Captured;
        public bool GlobalPresent { get; set; } = true;
        public bool? PromptVisibleInTree { get; set; } = true;
        public bool OwnerInTree { get; set; } = true;
        public System.Collections.Generic.List<bool> PromptCalls { get; } = new();
        public void SetControlPromptVisible(bool visible) => PromptCalls.Add(visible);
    }

    /// <summary>A cinematic shows the cursor and hides the prompt, then puts both back exactly once.</summary>
    [Test]
    public void CinematicCapturesAndRestoresOnce()
    {
        var host = new FakeHost();
        var owner = new CinematicOwnership(host);
        Assert.That(host.MouseMode, Is.EqualTo(GodotMouseMode.Visible));
        Assert.That(host.PromptCalls, Is.EqualTo(new[] { false }));
        owner.Restore();
        Assert.That(host.MouseMode, Is.EqualTo(GodotMouseMode.Captured));
        Assert.That(host.PromptCalls, Is.EqualTo(new[] { false, true }));
        host.MouseMode = GodotMouseMode.Hidden;   // a later owner
        owner.Restore();
        Assert.That(host.MouseMode, Is.EqualTo(GodotMouseMode.Hidden), "a second restore must not overwrite a later owner");
        Assert.That(host.PromptCalls, Has.Count.EqualTo(2));
    }

    /// <summary>A prompt hidden before the cinematic stays hidden; an owner gone from the tree leaves the prompt alone.</summary>
    [Test]
    public void CinematicRestoresTheCapturedPromptOnlyWhileTheOwnerIsInTheTree()
    {
        var hidden = new FakeHost { PromptVisibleInTree = false };
        new CinematicOwnership(hidden).Restore();
        Assert.That(hidden.PromptCalls, Is.EqualTo(new[] { false, false }));

        var gone = new FakeHost();
        var owner = new CinematicOwnership(gone);
        gone.OwnerInTree = false;
        owner.Restore();
        Assert.That(gone.PromptCalls, Is.EqualTo(new[] { false }));
        Assert.That(gone.MouseMode, Is.EqualTo(GodotMouseMode.Captured), "the cursor is restored regardless");
    }

    /// <summary>With no Global autoload the prompt is never touched (Godot's null-conditional calls).</summary>
    [Test]
    public void CinematicWithoutGlobalLeavesThePromptAlone()
    {
        var host = new FakeHost { GlobalPresent = false };
        new CinematicOwnership(host).Restore();
        Assert.That(host.PromptCalls, Is.Empty);
    }

    /// <summary>The subtitle font keeps 14 physical pixels, between 22 and 56.</summary>
    [Test]
    public void SubtitleFontScalesWithTheWindow()
    {
        Assert.That(CinematicOwnership.SubtitleFont(1920, 1920), Is.EqualTo(22));
        Assert.That(CinematicOwnership.SubtitleFont(1920, 960), Is.EqualTo(28));
        Assert.That(CinematicOwnership.SubtitleFont(1920, 640), Is.EqualTo(42));
        Assert.That(CinematicOwnership.SubtitleFont(1920, 300), Is.EqualTo(56), "capped");
        Assert.That(CinematicOwnership.SubtitleFont(1920, 0), Is.EqualTo(56), "a zero-width window counts as 1 px");
        Assert.That(CinematicOwnership.SubtitleAnchors, Is.EqualTo((.08f, .77f, .92f, .96f)));
    }

    /// <summary>Cues parse in order with upper-case speakers; the speaker and age follow the time; focus blends over 1.2 s.</summary>
    [Test]
    public void CuesDriveSpeakerAndFocus()
    {
        var cues = CampaignArtworkRules.ParseCues("[{\"start\":0,\"end\":2,\"speaker\":\"Axiom-7\"},{\"start\":2,\"end\":4,\"speaker\":\"Kaito\"}]");
        Assert.That(cues, Has.Count.EqualTo(2));
        Assert.That(CampaignArtworkRules.SpeakerAt(cues, 2.5f), Is.EqualTo(("KAITO", 0.5f)));
        Assert.That(CampaignArtworkRules.SpeakerAt(cues, 4f), Is.EqualTo(("", 0f)), "end is exclusive");
        Assert.That(CampaignArtworkRules.Focus(cues, 2f, 900, 500), Is.EqualTo((900f, 500f)), "no blend at the cue start");
        Assert.That(CampaignArtworkRules.Focus(cues, 3.5f, 900, 500), Is.EqualTo((860f, 575f)), "fully on the speaker after 1.2 s");
        Assert.That(CampaignArtworkRules.Focus(cues, 1.5f, 900, 500), Is.EqualTo((960f, 560f)), "AXIOM narration frames the squad");
        Assert.That(CampaignArtworkRules.Focus(cues, 9f, 900, 500), Is.EqualTo((900f, 500f)), "nobody speaking");
    }

    /// <summary>Civilian regions and plate fitting use the measured sheet bounds and keep the aspect ratio.</summary>
    [Test]
    public void CivilianRegionsAndBossFit()
    {
        var c = CampaignArtworkRules.Civilian(300, 1000, 394, 1);
        Assert.That((c.X, c.Y, c.W, c.H, c.SrcX, c.SrcW, c.SrcH), Is.EqualTo((215f, 557f, 170f, 443f, 171f, 170f, 443f)));
        Assert.That(CampaignArtworkRules.Civilian(0, 0, 394, 9).SrcX, Is.EqualTo(341f), "variants clamp to 0..2");
        Assert.That(CampaignArtworkRules.Fit(512, 256, 0, 0, 300, 300), Is.EqualTo((0f, 75f, 300f, 150f)));
    }

    /// <summary>Absent files give null or false, present ones load; the retired stand-in sounds add no player.</summary>
    [Test]
    public void MissingArtAndSoundsLeaveGaps()
    {
        Assert.That(OptionalArt.Texture("res://assets/characters/rendered/surya_prime_atlas.png"), Is.Not.Null);
        Assert.That(OptionalArt.Texture("res://assets/no/such.png"), Is.Null);
        Assert.That(OptionalArt.Path("res://assets/no/such.png"), Is.Null);
        Assert.That(StandInAssets.Texture(StandInAssets.BikeTexture), Is.Null, "the stand-in files were retired");
        var go = new UnityEngine.GameObject("Owner");
        try
        {
            Assert.That(StandInAssets.AddPlayer(go.transform, StandInAssets.BikeEngine, -6f, true), Is.Null);
            Assert.That(go.transform.childCount, Is.Zero);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        Assert.That(CampaignArtwork.Available("judgment_day", "res://assets/cutscenes/judgment_day_intro/"), Is.True);
        Assert.That(CampaignArtwork.Available("no_such_family", "res://assets/cutscenes/judgment_day_intro/"), Is.False);
    }
}
