// Compiled twice from this one file: by Unity (AxiomForce.PixelSpace.Tests.asmdef, Unity's NUnit 3)
// and by plain .NET (Dotnet~/PixelSpace.Tests.csproj, NUnit 4). Usings are explicit because Unity
// has no implicit global usings, and only API common to NUnit 3 and 4 is used.
using System;
using AxiomForce.Parity;
using NUnit.Framework;

/// <summary>
/// Checks the original-to-Unity conversion rules that every ported coordinate depends on.
/// Values come from real game code (PalaceMission platforms, main_menu.scene offsets).
/// </summary>
[TestFixture]
public class PixelSpaceTests
{
    private const float Eps = 1e-5f;

    /// <summary>Points divide by 100 and flip Y; the origin stays put.</summary>
    [TestCase(0f, 0f, 0f, 0f)]
    [TestCase(200f, 554f, 2f, -5.54f)]      // Cyber Shogun's spawn in level 1
    [TestCase(-160f, -640f, -1.6f, 6.4f)]
    public void PointDividesBy100AndFlipsY(float gx, float gy, float ux, float uy)
    {
        var p = PixelSpace.Point(gx, gy);
        Assert.That(p.X, Is.EqualTo(ux).Within(Eps));
        Assert.That(p.Y, Is.EqualTo(uy).Within(Eps));
    }

    /// <summary>Converting to Unity and back returns the original game pixels.</summary>
    [Test]
    public void PointRoundTrips()
    {
        var u = PixelSpace.Point(7630f, -150f);
        var g = PixelSpace.PointToPixels(u.X, u.Y);
        Assert.That(g.X, Is.EqualTo(7630f).Within(1e-3f));
        Assert.That(g.Y, Is.EqualTo(-150f).Within(1e-3f));
    }

    /// <summary>Sizes are never flipped.</summary>
    [Test]
    public void SizeIsNotFlipped()
    {
        var s = PixelSpace.Size(1200f, 700f);
        Assert.That(s.X, Is.EqualTo(12f).Within(Eps));
        Assert.That(s.Y, Is.EqualTo(7f).Within(Eps));
    }

    /// <summary>A falling velocity (+Y in the original) points down (-Y) in Unity.</summary>
    [Test]
    public void VelocityDownStaysDown()
    {
        var v = PixelSpace.Vector(0f, 2500f);   // project gravity, px/s^2
        Assert.That(v.Y, Is.EqualTo(-25f).Within(Eps));
    }

    /// <summary>AddPlatform(-100, 600, 1200, 700): top-left/size in the original becomes bottom-left/size in Unity.</summary>
    [Test]
    public void RectMovesOriginToBottomLeft()
    {
        var r = PixelSpace.Rect(-100f, 600f, 1200f, 700f);
        Assert.That(r.xMin, Is.EqualTo(-1f).Within(Eps));
        Assert.That(r.yMin, Is.EqualTo(-13f).Within(Eps));   // bottom edge at the original y = 1300
        Assert.That(r.width, Is.EqualTo(12f).Within(Eps));
        Assert.That(r.height, Is.EqualTo(7f).Within(Eps));
        var c = PixelSpace.RectCenter(-100f, 600f, 1200f, 700f);
        Assert.That(c.X, Is.EqualTo(5f).Within(Eps));
        Assert.That(c.Y, Is.EqualTo(-9.5f).Within(Eps));
    }

    /// <summary>A clockwise the original rotation becomes a negative (clockwise) Unity Z angle.</summary>
    [Test]
    public void RotationNegatesAndUsesDegrees()
    {
        Assert.That(PixelSpace.RotationDegrees((float)Math.PI / 2f), Is.EqualTo(-90f).Within(1e-3f));
        Assert.That(PixelSpace.RotationDegrees(0f), Is.EqualTo(0f));
    }

    /// <summary>
    /// A centred 600x240 panel (anchors 0.5, offsets -300/-120/300/120) keeps its centre and size,
    /// and a full-rect top bar (anchors 0,0,1,0; offsets 0,0,0,40) stays at the top.
    /// </summary>
    [Test]
    public void ControlAnchorsAndOffsetsMirrorVertically()
    {
        var centred = PixelSpace.Control(0.5f, 0.5f, 0.5f, 0.5f, -300f, -120f, 300f, 120f);
        Assert.That(centred.AnchorMin.Y, Is.EqualTo(0.5f).Within(Eps));
        Assert.That(centred.OffsetMin.Y, Is.EqualTo(-120f).Within(Eps));
        Assert.That(centred.OffsetMax.Y, Is.EqualTo(120f).Within(Eps));

        var topBar = PixelSpace.Control(0f, 0f, 1f, 0f, 0f, 0f, 0f, 40f);
        Assert.That(topBar.AnchorMin.Y, Is.EqualTo(1f).Within(Eps));   // both anchors at the top in Unity
        Assert.That(topBar.AnchorMax.Y, Is.EqualTo(1f).Within(Eps));
        Assert.That(topBar.OffsetMin.Y, Is.EqualTo(-40f).Within(Eps));  // 40 px tall, hanging down
        Assert.That(topBar.OffsetMax.Y, Is.EqualTo(0f).Within(Eps));
    }

    /// <summary>Frame counts convert at 60 per second.</summary>
    [Test]
    public void FramesUse60PerSecond() => Assert.That(PixelSpace.FramesToSeconds(90), Is.EqualTo(1.5f).Within(Eps));
}
