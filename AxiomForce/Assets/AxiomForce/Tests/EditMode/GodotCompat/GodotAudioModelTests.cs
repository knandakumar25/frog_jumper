using System;
using AxiomForce.GodotCompat;

/// <summary>
/// Phase 5f: the engine-free Godot audio model (<see cref="GodotAudioServer"/>, <see cref="GodotAudioPlayback"/>,
/// <see cref="GodotAudioPlayerState"/>) and the loudness helpers (<see cref="GodotAudioBuses"/>,
/// <see cref="GodotHardLimiter"/>, <see cref="GodotAudioPanning2D"/>). UNITY PORT TEST (Phase 5f, new).
/// </summary>
/// <remarks>
/// Exact timing against Godot is checked by the p5_audio parity run (684 of 684 events equal at three sizes); these
/// tests pin the rules that run relies on, plus the parts it cannot see (looping counts, buses, limiter, panning).
/// </remarks>
[TestFixture]
public class GodotAudioModelTests
{
    private static GodotAudioStreamInfo Wav(long frames, int rate = 48000) =>
        new() { Kind = GodotAudioStreamKind.Wav, SampleRate = rate, LengthFrames = frames };

    private static (GodotAudioServer server, GodotAudioPlayerState player) Player(GodotAudioStreamInfo stream, bool physical = false)
    {
        var server = new GodotAudioServer();
        var player = new GodotAudioPlayerState(server, physical) { Stream = stream };
        return (server, player);
    }

    /// <summary>A short sound ends in the mix, but finished waits for the player's own process (Godot's idle step).</summary>
    [Test]
    public void ShortSoundStopsInTheMixAndFinishesInTheNextProcess()
    {
        var (server, player) = Player(Wav(1000));
        int finished = 0;
        player.Finished += () => finished++;
        player.Play();
        Assert.That(player.IsPlaying, Is.True);
        server.MixFrame();   // 800 frames: two 512-frame steps, the second runs out of data
        Assert.That(player.IsPlaying, Is.False, "the server dropped the playback");
        Assert.That(finished, Is.Zero, "finished comes from the player's process, not the mix");
        player.Process();
        Assert.That(finished, Is.EqualTo(1));
        Assert.That(player.ProcessEnabled, Is.False);
    }

    /// <summary>stop() emits no finished signal.</summary>
    [Test]
    public void StopDoesNotEmitFinished()
    {
        var (server, player) = Player(Wav(48000));
        int finished = 0;
        player.Finished += () => finished++;
        player.Play();
        server.MixFrame();
        player.Stop();
        server.MixFrame();
        player.Process();
        Assert.That(finished, Is.Zero);
        Assert.That(server.PlaybackCount, Is.Zero, "a stopped playback is mixed once more, then removed");
    }

    /// <summary>A paused player reports not playing and its position holds; unpausing continues from there.</summary>
    [Test]
    public void PauseHoldsThePosition()
    {
        var (server, player) = Player(Wav(48000 * 10));
        player.Play();
        server.MixFrame();
        player.StreamPaused = true;
        Assert.That(player.IsPlaying, Is.False);
        server.MixFrame();   // fade out to pause: one more step mixed
        float held = player.GetPlaybackPosition();
        server.MixFrame();
        server.MixFrame();
        Assert.That(player.GetPlaybackPosition(), Is.EqualTo(held));
        player.StreamPaused = false;
        Assert.That(player.IsPlaying, Is.True);
        server.MixFrame();
        Assert.That(player.GetPlaybackPosition(), Is.GreaterThan(held));
    }

    /// <summary>A looping MP3 never ends, counts its loops and stays inside the stream.</summary>
    [Test]
    public void LoopingStreamWrapsAndKeepsPlaying()
    {
        var stream = new GodotAudioStreamInfo { Kind = GodotAudioStreamKind.Mp3, SampleRate = 44100, LengthFrames = 3000, Loop = true };
        var (server, player) = Player(stream);
        player.Play();
        for (int i = 0; i < 20; i++) server.MixFrame();
        player.Process();
        Assert.That(player.IsPlaying, Is.True);
        Assert.That(player.Playbacks[0].Loops, Is.GreaterThan(3));
        Assert.That(player.GetPlaybackPosition(), Is.LessThanOrEqualTo(stream.LengthSeconds));
    }

    /// <summary>pitch_scale 2 reads the source twice as fast.</summary>
    [Test]
    public void PitchScaleSpeedsUpTheRead()
    {
        var (s1, normal) = Player(Wav(48000 * 10));
        var (s2, fast) = Player(Wav(48000 * 10));
        fast.PitchScale = 2f;
        normal.Play();
        fast.Play();
        for (int i = 0; i < 30; i++) { s1.MixFrame(); s2.MixFrame(); }
        double a = normal.GetPlaybackPosition() - 128.0 / 48000, b = fast.GetPlaybackPosition() - 128.0 / 48000;
        Assert.That(b / a, Is.EqualTo(2.0).Within(0.02));
    }

    /// <summary>AudioStreamPlayer2D: play() is only a request until the next physics process, yet reports playing at once.</summary>
    [Test]
    public void Player2DStartsInItsNextPhysicsProcess()
    {
        var (server, player) = Player(Wav(48000), physical: true);
        player.Play(0.25f);
        Assert.That(player.IsPlaying, Is.True);
        Assert.That(player.GetPlaybackPosition(), Is.EqualTo(0.25f), "the requested start until the sound begins");
        Assert.That(server.GetState(player.Playbacks[0]), Is.Null, "no server playback yet");
        player.InternalPhysicsProcess2D();
        Assert.That(server.GetState(player.Playbacks[0]), Is.EqualTo(GodotAudioServer.PlaybackState.Playing));
    }

    /// <summary>With the default polyphony of 1, a second play() stops the first sound.</summary>
    [Test]
    public void SecondPlayReplacesTheFirstAtPolyphonyOne()
    {
        var (server, player) = Player(Wav(48000));
        var first = player.Play()!;
        var second = player.Play()!;
        Assert.That(player.Playbacks, Has.Count.EqualTo(1));
        Assert.That(player.Playbacks[0], Is.SameAs(second));
        Assert.That(server.GetState(first), Is.EqualTo(GodotAudioServer.PlaybackState.FadeOutToDeletion));
    }

    /// <summary>The game's bus layout: Voice sends through SFX to Master and carries the -1 dB limiter.</summary>
    [Test]
    public void BusChainFollowsTheLayout()
    {
        var buses = GodotAudioBuses.CreateDefault();
        Assert.That(buses.ChainGain("Voice"), Is.EqualTo(1f));
        buses.SetBusVolumeDb(0, -6f);
        Assert.That(buses.ChainGain("Music"), Is.EqualTo(0.5012f).Within(0.0005f));
        Assert.That(buses.ChainGain("NoSuchBus"), Is.EqualTo(buses.ChainGain("Master")), "unknown buses play on Master");
        buses.SetBusMute(buses.GetBusIndex("SFX"), true);
        Assert.That(buses.ChainGain("Voice"), Is.Zero, "Voice goes through SFX");
        Assert.That(buses.ChainGain("Music"), Is.GreaterThan(0f));
        Assert.That(buses.LimiterOnChain("Voice"), Is.EqualTo(-1f));
        Assert.That(buses.LimiterOnChain("Music"), Is.Null);
    }

    /// <summary>The hard limiter keeps a full-scale signal under its ceiling once its 2 ms look-ahead has passed.</summary>
    [Test]
    public void HardLimiterHoldsTheCeiling()
    {
        const int rate = 48000, frames = rate / 4;
        var limiter = new GodotHardLimiter(rate, -1f);
        var data = new float[frames * 2];
        for (int i = 0; i < data.Length; i++) data[i] = 1f;
        limiter.Process(data, frames);
        float ceiling = GodotDb.ToLinear(-1f);
        for (int i = 200 * 2; i < data.Length; i++) Assert.That(data[i], Is.LessThanOrEqualTo(ceiling + 1e-4f), $"sample {i}");
        Assert.That(data[data.Length - 1], Is.EqualTo(ceiling).Within(1e-3f), "steady signal sits at the ceiling");
    }

    /// <summary>2D panning: centred sounds are even, right-hand sounds lean right, distant ones are silent.</summary>
    [Test]
    public void Panning2DFollowsTheScreen()
    {
        var c = GodotAudioPanning2D.Gains(960, 540, 960, 540, 0, 1920, 2000, 1, 0);
        Assert.That(c.left, Is.EqualTo(0.5f).Within(1e-6f));
        Assert.That(c.right, Is.EqualTo(0.5f).Within(1e-6f));
        var r = GodotAudioPanning2D.Gains(1760, 540, 960, 540, 800, 1920, 2000, 1, 0);
        Assert.That(r.right, Is.GreaterThan(r.left));
        Assert.That(r.left + r.right, Is.EqualTo(1f - 800f / 2000f).Within(1e-5f), "linear distance falloff");
        var far = GodotAudioPanning2D.Gains(5000, 540, 960, 540, 4040, 1920, 2000, 1, 0);
        Assert.That(far.left + far.right, Is.Zero);
    }
}
