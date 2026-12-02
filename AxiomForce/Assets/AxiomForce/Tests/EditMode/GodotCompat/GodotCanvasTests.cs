namespace AxiomForce.Tests;

using AxiomForce.GodotCompat;
using NUnit.Framework;

/// <summary>Phase 5b checks for the engine-free shape geometry in <see cref="GodotCanvas"/> (the pixel gate is the p5_draw_shapes parity job).</summary>
[TestFixture]
public class GodotCanvasTests
{
    private static readonly CanvasColor Red = new CanvasColor(255, 0, 0);

    /// <summary>A filled rectangle is two triangles over its four corners.</summary>
    [Test]
    public void RectIsTwoTriangles()
    {
        var c = new GodotCanvas();
        c.DrawRect(10, 20, 30, 40, Red);
        Assert.That(c.Mesh.Vertices.Count, Is.EqualTo(4));
        Assert.That(c.Mesh.Triangles.Count, Is.EqualTo(6));
        Assert.That(c.Mesh.Vertices[2].X, Is.EqualTo(40)); Assert.That(c.Mesh.Vertices[2].Y, Is.EqualTo(60));
    }

    /// <summary>A negative-size rectangle is normalised like Godot's <c>Rect2.abs()</c>.</summary>
    [Test]
    public void NegativeRectIsNormalised()
    {
        var c = new GodotCanvas();
        c.DrawRect(40, 60, -30, -40, Red);
        Assert.That(c.Mesh.Vertices[0].X, Is.EqualTo(10)); Assert.That(c.Mesh.Vertices[0].Y, Is.EqualTo(20));
    }

    /// <summary>A wide line is a quad of that width centred on the segment.</summary>
    [Test]
    public void WideLineIsACenteredQuad()
    {
        var c = new GodotCanvas();
        c.DrawLine(0, 0, 10, 0, Red, 4f);
        Assert.That(c.Mesh.Vertices.Count, Is.EqualTo(4));
        float minY = 1e9f, maxY = -1e9f;
        foreach (var v in c.Mesh.Vertices) { minY = System.Math.Min(minY, v.Y); maxY = System.Math.Max(maxY, v.Y); }
        Assert.That(minY, Is.EqualTo(-2f).Within(1e-5)); Assert.That(maxY, Is.EqualTo(2f).Within(1e-5));
    }

    /// <summary>A filled circle has 64 points and 62 triangles (a fan).</summary>
    [Test]
    public void CircleIsA64PointFan()
    {
        var c = new GodotCanvas();
        c.DrawCircle(0, 0, 10, Red);
        Assert.That(c.Mesh.Vertices.Count, Is.EqualTo(64));
        Assert.That(c.Mesh.Triangles.Count, Is.EqualTo(62 * 3));
        Assert.That(c.Mesh.Vertices[0].X, Is.EqualTo(10f).Within(1e-5));
    }

    /// <summary>The transform scales, rotates and then moves, as <c>draw_set_transform</c> does.</summary>
    [Test]
    public void TransformScalesThenRotatesThenMoves()
    {
        var c = new GodotCanvas();
        c.SetTransform(100, 50, (float)(System.Math.PI / 2), 2f, 1f);
        c.DrawRect(0, 0, 1, 1, Red);
        // Point (1, 0): scale -> (2, 0); rotate 90 deg clockwise on screen -> (0, 2); move -> (100, 52).
        Assert.That(c.Mesh.Vertices[1].X, Is.EqualTo(100f).Within(1e-4));
        Assert.That(c.Mesh.Vertices[1].Y, Is.EqualTo(52f).Within(1e-4));
    }

    /// <summary>A closed outline keeps its full width at the corners (square mitre).</summary>
    [Test]
    public void ClosedOutlineHasSquareCorners()
    {
        var c = new GodotCanvas();
        c.DrawRectOutline(0, 0, 100, 50, Red, 4f);
        float minX = 1e9f, minY = 1e9f;
        foreach (var v in c.Mesh.Vertices) { minX = System.Math.Min(minX, v.X); minY = System.Math.Min(minY, v.Y); }
        Assert.That(minX, Is.EqualTo(-2f).Within(1e-4)); Assert.That(minY, Is.EqualTo(-2f).Within(1e-4));
    }

    /// <summary>A whole-texture draw covers the rectangle with UV 0..1 and tags its run with the texture path.</summary>
    [Test]
    public void TextureRectMapsWholeTexture()
    {
        var c = new GodotCanvas();
        c.DrawTextureRect("res://a.png", 10, 20, 30, 40, Red);
        Assert.That(c.Mesh.Vertices.Count, Is.EqualTo(4));
        Assert.That(c.Mesh.Vertices[0].U, Is.EqualTo(0f)); Assert.That(c.Mesh.Vertices[0].Tv, Is.EqualTo(0f));
        Assert.That(c.Mesh.Vertices[2].U, Is.EqualTo(1f)); Assert.That(c.Mesh.Vertices[2].Tv, Is.EqualTo(1f));
        Assert.That(c.Mesh.Runs[0].Texture, Is.EqualTo("res://a.png"));
        Assert.That(c.Mesh.CurrentTexture, Is.Null);
    }

    /// <summary>Godot 4.7.2 keeps the rectangle's position for a negative size and only flips the image (measured by p5_draw_textures).</summary>
    [Test]
    public void NegativeTextureRectKeepsPositionAndFlipsUv()
    {
        var c = new GodotCanvas();
        c.DrawTextureRect("res://a.png", 100, 50, -30, -40, Red);
        Assert.That(c.Mesh.Vertices[0].X, Is.EqualTo(100)); Assert.That(c.Mesh.Vertices[0].Y, Is.EqualTo(50));
        Assert.That(c.Mesh.Vertices[2].X, Is.EqualTo(130)); Assert.That(c.Mesh.Vertices[2].Y, Is.EqualTo(90));
        Assert.That(c.Mesh.Vertices[0].U, Is.EqualTo(1f)); Assert.That(c.Mesh.Vertices[0].Tv, Is.EqualTo(1f));
        Assert.That(c.Mesh.Vertices[2].U, Is.EqualTo(0f)); Assert.That(c.Mesh.Vertices[2].Tv, Is.EqualTo(0f));
    }

    /// <summary>Different textures, or a texture and a flat shape, land in separate runs so each gets its own material.</summary>
    [Test]
    public void TextureChangeStartsANewRun()
    {
        var c = new GodotCanvas();
        c.DrawRect(0, 0, 5, 5, Red);
        c.DrawTextureRect("res://a.png", 0, 0, 5, 5, Red);
        c.DrawTextureRect("res://b.png", 0, 0, 5, 5, Red);
        c.DrawTextureRect("res://b.png", 9, 0, 5, 5, Red);
        Assert.That(c.Mesh.Runs.Count, Is.EqualTo(3));
        Assert.That(c.Mesh.Runs[0].Texture, Is.Null);
        Assert.That(c.Mesh.Runs[2].Texture, Is.EqualTo("res://b.png"));
        Assert.That(c.Mesh.Runs[2].Count, Is.EqualTo(12));
    }

    /// <summary>Concave polygons triangulate; a self-intersecting one returns null, so Godot-style, nothing is drawn.</summary>
    [Test]
    public void TriangulatorHandlesConcaveAndRejectsBowTies()
    {
        int[]? concave = GodotTriangulator.Triangulate(new float[] { 0, 0, 0, 80, 40, 40, 80, 80, 80, 0 });
        Assert.That(concave, Is.Not.Null); Assert.That(concave!.Length, Is.EqualTo(9));
        int[]? bowtie = GodotTriangulator.Triangulate(new float[] { 0, 0, 80, 80, 80, 0, 0, 80 });
        Assert.That(bowtie, Is.Null);
    }
}
