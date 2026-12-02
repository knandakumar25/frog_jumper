namespace AxiomForce.Tests;

using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 8 checks for where a light's texture lands in the world (the pixel gate is the p5_draw_lights parity job).</summary>
[TestFixture]
public class GodotLight2DTests
{
    /// <summary>Applies the two matrix rows to a world position (Unity units).</summary>
    private static Vector2 Uv(Vector3 ru, Vector3 rv, float wx, float wy) => new Vector2(ru.x * wx + ru.y * wy + ru.z, rv.x * wx + rv.y * wy + rv.z);

    /// <summary>The light's origin maps to the middle of its texture, and the edges sit half the scaled texture size away.</summary>
    [Test]
    public void OriginIsTextureCentre()
    {
        // 64 px texture at scale 2 is 128 Godot pixels across; with 100 pixels per unit that is 1.28 units.
        GodotLight2D.TextureMatrix(Matrix4x4.identity, Vector2.zero, new Vector2(64, 64), 2f, out Vector3 ru, out Vector3 rv);
        Vector2 c = Uv(ru, rv, 0f, 0f);
        Assert.That(c.x, Is.EqualTo(0.5f).Within(1e-5)); Assert.That(c.y, Is.EqualTo(0.5f).Within(1e-5));
        Vector2 right = Uv(ru, rv, 0.64f, 0f);
        Assert.That(right.x, Is.EqualTo(1f).Within(1e-5));
        // Godot's y is down, Unity's is up: moving up in the world moves toward the top of the texture (v = 0).
        Vector2 up = Uv(ru, rv, 0f, 0.64f);
        Assert.That(up.y, Is.EqualTo(0f).Within(1e-5));
    }

    /// <summary>A node's position moves the texture with it, and the texture offset (Godot pixels) shifts it the other way.</summary>
    [Test]
    public void PositionAndOffset()
    {
        var node = Matrix4x4.Translate(new Vector3(1f, 2f, 0f));
        GodotLight2D.TextureMatrix(node.inverse, new Vector2(64, 0), new Vector2(64, 64), 1f, out Vector3 ru, out Vector3 rv);
        // Offset 64 px right puts the texture centre 64 px (0.64 units) to the right of the node.
        Vector2 c = Uv(ru, rv, 1.64f, 2f);
        Assert.That(c.x, Is.EqualTo(0.5f).Within(1e-5)); Assert.That(c.y, Is.EqualTo(0.5f).Within(1e-5));
    }
}
