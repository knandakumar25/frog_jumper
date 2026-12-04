using AxiomForce;
using AxiomForce.GodotCompat;
using AxiomForce.Parity;
using UnityEngine;

/// <summary>
/// Optional legacy sound and motorcycle lookups, which stay silent or empty when their files are absent. Character and
/// enemy bodies use SpriteCook resources, not this helper. Port of <c>frog_jumper/scripts/gameplay/StandInAssets.cs</c>
/// onto <see cref="GodotAudioStreamPlayer2D"/>. UNITY PORT (Phase 5).
/// </summary>
/// <remarks>
/// The stand-in files were retired from the Godot project, so today every lookup here returns null and every sound
/// stays silent, exactly as in Godot. See <c>docs/STAND_IN_ASSETS.md</c> in the Godot reference for the old sources.
/// </remarks>
public static class StandInAssets
{
    private const string Sounds = "res://assets/stand_in/kenney_scifi_sounds/";

    /// <summary>Top-down motorcycle facing up the image (Kenney Racing Pack).</summary>
    public const string BikeTexture = "res://assets/stand_in/kenney_racing/motorcycle_blue.png";
    /// <summary>Low engine hum, looped while the electric bike is ridden.</summary>
    public const string BikeEngine = Sounds + "spaceEngineLow_000.ogg";
    /// <summary>Heavy shot for the sentry's locked beam.</summary>
    public const string BeamShot = Sounds + "laserLarge_000.ogg";
    /// <summary>Short shot for each round of the gunner's burst.</summary>
    public const string RoundShot = Sounds + "laserRetro_000.ogg";
    /// <summary>Metal hit for an open-world drone's landed strike.</summary>
    public const string Strike = Sounds + "impactMetal_000.ogg";
    /// <summary>Explosion played when one of these enemies is destroyed.</summary>
    public const string Explosion = Sounds + "explosionCrunch_000.ogg";

    /// <summary>Returns the texture at <paramref name="path"/>, or null when it has been removed.</summary>
    public static Texture2D? Texture(string path) => OptionalArt.Texture(path);

    /// <summary>
    /// Adds a positional player on the SFX bus (max distance 1200 px) as a child of <paramref name="owner"/>, the
    /// equivalent of Godot's <c>AddChild</c> from <c>_Ready</c>. Returns null when the sound has been removed.
    /// </summary>
    /// <param name="owner">Object the sound follows.</param>
    /// <param name="path">Resource path of the stream.</param>
    /// <param name="volumeDb">Playback volume.</param>
    /// <param name="loop">True to loop an OGG. This sets the flag on the shared cached stream, as in Godot, so use one file per purpose.</param>
    public static GodotAudioStreamPlayer2D? AddPlayer(Transform owner, string path, float volumeDb, bool loop = false)
    {
        var stream = GodotRes.Exists(path) ? GodotAudioStream.Load(path) : null;
        if (stream == null) return null;
        if (loop && stream.Info.Kind == GodotAudioStreamKind.Ogg) stream.Loop = true;
        return NewPlayer(owner, stream, volumeDb);
    }

    /// <summary>Starts a player if it exists and is in the scene tree (active and enabled); standalone tests stay silent.</summary>
    public static void Play(GodotAudioStreamPlayer2D? player)
    {
        if (player != null && player.isActiveAndEnabled) player.Play();
    }

    /// <summary>
    /// Plays a one-shot sound at <paramref name="anchor"/>'s position so it survives the anchor being destroyed in the
    /// same frame. The player destroys itself when finished. Like Godot's version, which adds it to the tree root rather
    /// than the anchor's parent (encounter code treats every child there as an enemy), it lives outside the level and
    /// survives a scene change.
    /// </summary>
    public static void PlayDetached(Transform anchor, string path, float volumeDb)
    {
        if (anchor == null || !anchor.gameObject.activeInHierarchy) return;
        var stream = GodotRes.Exists(path) ? GodotAudioStream.Load(path) : null;
        if (stream == null) return;
        var player = NewPlayer(null, stream, volumeDb);
        Object.DontDestroyOnLoad(player.gameObject);
        player.transform.position = anchor.position;
        player.Finished += () => Object.Destroy(player.gameObject);
        player.Play();
    }

    /// <summary>Builds the player configured before it enters the tree (so autoplay and registration see its settings).</summary>
    private static GodotAudioStreamPlayer2D NewPlayer(Transform? parent, GodotAudioStream stream, float volumeDb)
    {
        var go = new GameObject("AudioStreamPlayer2D");
        go.SetActive(false);
        if (parent != null) go.transform.SetParent(parent, false);
        var player = go.AddComponent<GodotAudioStreamPlayer2D>();
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        player.MaxDistance = 1200f;
        player.Bus = "SFX";
        go.SetActive(true);
        return player;
    }
}
