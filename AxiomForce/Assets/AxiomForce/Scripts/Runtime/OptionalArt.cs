using AxiomForce;
using UnityEngine;

/// <summary>
/// Loads art that may be absent: callers get null and leave a gap instead of logging a load error, and an image
/// remade later at the same path is used with no code change. Port of <c>frog_jumper/scripts/gameplay/OptionalArt.cs</c>
/// (<c>ResourceLoader.Exists</c> and <c>GD.Load</c> become <see cref="AssetPaths.Exists"/> and <see cref="AssetPaths.Load{T}"/>).
/// UNITY PORT (Phase 5).
/// </summary>
/// <remarks>
/// Unity's canvas drawing takes texture paths, not texture objects, so <see cref="Path"/> is the form most draw calls
/// want; <see cref="Texture"/> gives the loaded image (for its size, or a Unity component).
/// </remarks>
public static class OptionalArt
{
    /// <summary>Returns the texture at <paramref name="path"/> (<c>app://</c>), or null when the file does not exist.</summary>
    public static Texture2D? Texture(string path) => AssetPaths.Exists(path) ? AssetPaths.Load<Texture2D>(path) : null;

    /// <summary>Returns <paramref name="path"/> when the texture exists, else null (for draw calls that take a path).</summary>
    public static string? Path(string path) => AssetPaths.Exists(path) ? path : null;
}
