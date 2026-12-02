namespace AxiomForce.Tests;

using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 5 checks for the sprite rectangle maths and the modulate and filter inheritance (the pixel gate is the p5_draw_sprites parity job).</summary>
[TestFixture]
public class GodotSprite2DTests
{
    private static void Rects(Vector2 tex, bool region, Rect r, int h, int v, int frame, bool centered, Vector2 offset, bool fh, bool fv, out Rect dst, out Rect src)
        => GodotSprite2D.GetRects(tex, region, r, h, v, frame, centered, offset, fh, fv, out dst, out src);

    /// <summary>A plain centred sprite covers the whole texture, half a texture up and to the left of its origin.</summary>
    [Test]
    public void PlainSpriteIsCentred()
    {
        Rects(new Vector2(64, 32), false, default, 1, 1, 0, true, Vector2.zero, false, false, out Rect dst, out Rect src);
        Assert.That(dst, Is.EqualTo(new Rect(-32, -16, 64, 32)));
        Assert.That(src, Is.EqualTo(new Rect(0, 0, 64, 32)));
    }

    /// <summary>A frame is picked row by row from the grid, and the cell is the frame size.</summary>
    [Test]
    public void FrameSelectsGridCell()
    {
        Rects(new Vector2(384, 1024), false, default, 4, 8, 13, true, new Vector2(0, -23), false, false, out Rect dst, out Rect src);
        Assert.That(src, Is.EqualTo(new Rect(96, 384, 96, 128)));   // column 1, row 3
        Assert.That(dst, Is.EqualTo(new Rect(-48, -87, 96, 128)));
    }

    /// <summary>A region replaces the texture as the base rectangle for the grid.</summary>
    [Test]
    public void RegionIsTheBaseRectangle()
    {
        Rects(new Vector2(512, 512), true, new Rect(100, 100, 200, 150), 1, 1, 0, false, new Vector2(3, 4), false, false, out Rect dst, out Rect src);
        Assert.That(src, Is.EqualTo(new Rect(100, 100, 200, 150)));
        Assert.That(dst, Is.EqualTo(new Rect(3, 4, 200, 150)));
    }

    /// <summary>Flips make the destination size negative and leave its position alone.</summary>
    [Test]
    public void FlipsNegateTheDestinationSize()
    {
        Rects(new Vector2(64, 32), false, default, 1, 1, 0, true, Vector2.zero, true, true, out Rect dst, out _);
        Assert.That(dst.x, Is.EqualTo(-32f)); Assert.That(dst.y, Is.EqualTo(-16f));
        Assert.That(dst.width, Is.EqualTo(-64f)); Assert.That(dst.height, Is.EqualTo(-32f));
    }

    /// <summary>The lit canvas shader (point-sampling variant included) must load from Resources and compile, or Nearest sites would silently fall back to linear.</summary>
    [Test]
    public void LitShaderLoadsAndIsSupported()
    {
        var shader = Resources.Load<Shader>("Shaders/GodotCanvasLit");
        Assert.That(shader, Is.Not.Null, "Resources/Shaders/GodotCanvasLit.shader is missing");
        Assert.That(shader!.isSupported, Is.True, "the shader does not compile for this platform");
    }

    /// <summary>Modulate multiplies down the parent chain, self-modulate stays on its own item, and a filter is inherited until overridden.</summary>
    [Test]
    public void ModulateAndFilterInherit()
    {
        var parent = new GameObject("p").AddComponent<GodotCanvasItem>();
        var child = new GameObject("c").AddComponent<GodotCanvasItem>();
        child.transform.SetParent(parent.transform, false);
        try
        {
            parent.Modulate = new Color(0.5f, 1f, 1f, 0.5f);
            parent.SelfModulate = new Color(0f, 0f, 0f, 0f);
            child.Modulate = new Color(1f, 0.5f, 1f, 1f);
            child.SelfModulate = new Color(1f, 1f, 0.5f, 0.5f);
            Color e = child.EffectiveModulate;
            Assert.That(e.r, Is.EqualTo(0.5f).Within(1e-6)); Assert.That(e.g, Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(e.b, Is.EqualTo(0.5f).Within(1e-6)); Assert.That(e.a, Is.EqualTo(0.25f).Within(1e-6));

            Assert.That(child.EffectiveNearest, Is.False);
            parent.TextureFilter = GodotTextureFilter.Nearest;
            Assert.That(child.EffectiveNearest, Is.True);
            child.TextureFilter = GodotTextureFilter.Linear;
            Assert.That(child.EffectiveNearest, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(parent.gameObject);
        }
    }
}
