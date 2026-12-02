namespace AxiomForce.Tests;

using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 7 checks for TextureRect's stretch-mode maths (the pixel gate is the p5_draw_texrect parity job).</summary>
[TestFixture]
public class GodotTextureRectTests
{
    private static GodotTextureRect.Quad One(Vector2 tex, Vector2 rect, GodotStretchMode m, bool fh = false, bool fv = false)
    {
        var q = GodotTextureRect.GetQuads(tex, rect, m, fh, fv);
        Assert.That(q.Count, Is.EqualTo(1));
        return q[0];
    }

    /// <summary>Scale fills the rectangle; Keep uses the texture size; KeepCentered centres it.</summary>
    [Test]
    public void ScaleKeepAndCentered()
    {
        Assert.That(One(new Vector2(64, 32), new Vector2(200, 100), GodotStretchMode.Scale).Dst, Is.EqualTo(new Rect(0, 0, 200, 100)));
        Assert.That(One(new Vector2(64, 32), new Vector2(200, 100), GodotStretchMode.Keep).Dst, Is.EqualTo(new Rect(0, 0, 64, 32)));
        Assert.That(One(new Vector2(64, 32), new Vector2(200, 100), GodotStretchMode.KeepCentered).Dst, Is.EqualTo(new Rect(68, 34, 64, 32)));
    }

    /// <summary>Keep aspect fits inside the rectangle (height first, then width) with integer truncation; the centred form offsets it.</summary>
    [Test]
    public void KeepAspectFitsAndTruncates()
    {
        var a = One(new Vector2(100, 50), new Vector2(200, 200), GodotStretchMode.KeepAspect);
        Assert.That(a.Dst, Is.EqualTo(new Rect(0, 0, 200, 100)));
        var c = One(new Vector2(100, 50), new Vector2(200, 200), GodotStretchMode.KeepAspectCentered);
        Assert.That(c.Dst, Is.EqualTo(new Rect(0, 50, 200, 100)));
        var t = One(new Vector2(3, 7), new Vector2(50, 50), GodotStretchMode.KeepAspect);   // 3*50/7 = 21.4 -> 21
        Assert.That(t.Dst.width, Is.EqualTo(21f));
    }

    /// <summary>Covered crops the texture to the rectangle's aspect, centred.</summary>
    [Test]
    public void KeepAspectCoveredCropsCentre()
    {
        var q = One(new Vector2(200, 100), new Vector2(100, 100), GodotStretchMode.KeepAspectCovered);
        Assert.That(q.Dst, Is.EqualTo(new Rect(0, 0, 100, 100)));
        Assert.That(q.Uv.x, Is.EqualTo(0.25f).Within(1e-6)); Assert.That(q.Uv.z, Is.EqualTo(0.75f).Within(1e-6));
        Assert.That(q.Uv.y, Is.EqualTo(0f).Within(1e-6)); Assert.That(q.Uv.w, Is.EqualTo(1f).Within(1e-6));
    }

    /// <summary>Tile repeats at the texture size and crops the edge tiles.</summary>
    [Test]
    public void TileCropsEdges()
    {
        var q = GodotTextureRect.GetQuads(new Vector2(32, 32), new Vector2(80, 40), GodotStretchMode.Tile, false, false);
        Assert.That(q.Count, Is.EqualTo(6));   // 3 columns x 2 rows
        Assert.That(q[2].Dst, Is.EqualTo(new Rect(64, 0, 16, 32)));
        Assert.That(q[2].Uv.z, Is.EqualTo(0.5f).Within(1e-6));
        Assert.That(q[3].Dst.height, Is.EqualTo(8f));
    }

    /// <summary>Minimum size per expand mode, with Godot's height-for-width quirk.</summary>
    [Test]
    public void MinimumSize()
    {
        var tex = new Vector2(64, 32);
        Assert.That(GodotTextureRect.GetMinimumSize(tex, GodotExpandMode.KeepSize, new Vector2(10, 20)), Is.EqualTo(tex));
        Assert.That(GodotTextureRect.GetMinimumSize(tex, GodotExpandMode.IgnoreSize, new Vector2(10, 20)), Is.EqualTo(Vector2.zero));
        Assert.That(GodotTextureRect.GetMinimumSize(tex, GodotExpandMode.FitWidth, new Vector2(10, 20)), Is.EqualTo(new Vector2(20, 0)));
        Assert.That(GodotTextureRect.GetMinimumSize(tex, GodotExpandMode.FitWidthProportional, new Vector2(10, 20)), Is.EqualTo(new Vector2(40, 0)));
    }
}
