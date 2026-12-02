namespace AxiomForce.Tests;

using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Phase 5b slice 13 checks for <see cref="GodotCanvasLayer"/>: viewport sizing, sorting, screen placement and the
/// inheritance stop. The pixel gate is the p5_canvas_layer parity job.
/// </summary>
[TestFixture]
public class GodotCanvasLayerTests
{
    private GameObject? _root;
    private RenderTexture? _rt;

    [TearDown]
    public void TearDown()
    {
        if (_root != null) Object.DestroyImmediate(_root);
        if (_rt != null) Object.DestroyImmediate(_rt);
    }

    /// <summary><c>canvas_items</c> stretch with <c>expand</c>: wider windows add width, taller windows add height.</summary>
    [TestCase(1920, 1080, 1920f, 1080f)]
    [TestCase(2400, 1080, 2400f, 1080f)]
    [TestCase(1600, 1200, 1920f, 1440f)]
    [TestCase(3840, 2160, 1920f, 1080f)]
    public void ViewportSize(int w, int h, float vw, float vh)
    {
        Vector2 v = GodotCanvasLayer.ViewportSize(w, h);
        Assert.That(v.x, Is.EqualTo(vw).Within(1e-3f));
        Assert.That(v.y, Is.EqualTo(vh).Within(1e-3f));
    }

    /// <summary>Negative layers sort on Backdrop (before the world), the others on Screen (after it), each by its number, at the root.</summary>
    [Test]
    public void SortingFollowsTheLayerNumber()
    {
        _root = new GameObject("Root");
        var back = NewLayer(_root.transform, -10).GetComponent<SortingGroup>();
        var hud = NewLayer(_root.transform, 40).GetComponent<SortingGroup>();
        Assert.That(back.sortingLayerName, Is.EqualTo(GodotCanvasLayer.BackdropSortingLayer));
        Assert.That(back.sortingOrder, Is.EqualTo(-10));
        Assert.That(hud.sortingLayerName, Is.EqualTo(GodotCanvasLayer.ScreenSortingLayer));
        Assert.That(hud.sortingOrder, Is.EqualTo(40));
        Assert.That(hud.sortAtRoot, Is.True, "a layer inside another sorts on its own number");
        Assert.That(SortingLayer.GetLayerValueFromName(GodotCanvasLayer.ScreenSortingLayer),
            Is.GreaterThan(SortingLayer.GetLayerValueFromName("World")), "Screen draws after the world");
    }

    /// <summary>The layer sits on the camera's top-left corner; one layer pixel is one viewport pixel whatever the zoom.</summary>
    [TestCase(1f)]
    [TestCase(1.25f)]
    public void PlacedOnTheCameraTopLeft(float zoom)
    {
        _root = new GameObject("Root");
        _root.transform.position = new Vector3(4f, 7f, 0f);
        _root.transform.localScale = new Vector3(2f, 2f, 1f);   // parents' transforms must not reach the layer
        _rt = new RenderTexture(1920, 1080, 0);
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.transform.SetParent(_root.transform, true);
        cam.transform.position = new Vector3(3f, -1.2f, -10f);
        cam.orthographic = true;
        cam.targetTexture = _rt;
        cam.orthographicSize = 5.4f / zoom;   // Godot zoom z shows 1/z as much
        var layer = NewLayer(_root.transform, 5);
        layer.Place(cam);
        float halfH = 5.4f / zoom, halfW = halfH * 16f / 9f;
        Assert.That((Vector2)layer.transform.position, Is.EqualTo(new Vector2(3f - halfW, -1.2f + halfH)).Using(Vector2EqualityComparer(1e-4f)));
        Assert.That(layer.transform.lossyScale.x, Is.EqualTo(1f / zoom).Within(1e-5f));
        Assert.That(layer.transform.lossyScale.y, Is.EqualTo(1f / zoom).Within(1e-5f));
    }

    /// <summary>Modulate stops at a layer, and an item finds the layer it draws in (none for the world).</summary>
    [Test]
    public void ModulateStopsAtTheLayer()
    {
        _root = new GameObject("Root");
        var tint = _root.AddComponent<GodotCanvasItem>();
        tint.Modulate = new Color(1f, 0.5f, 0.5f);
        var layer = NewLayer(_root.transform, 6);
        var inLayer = new GameObject("Item").AddComponent<GodotCanvasItem>();
        inLayer.transform.SetParent(layer.transform, false);
        var inWorld = new GameObject("World").AddComponent<GodotCanvasItem>();
        inWorld.transform.SetParent(_root.transform, false);
        Assert.That(inLayer.EffectiveModulate, Is.EqualTo(Color.white));
        Assert.That(inWorld.EffectiveModulate, Is.EqualTo(new Color(1f, 0.5f, 0.5f)));
        Assert.That(inLayer.CanvasLayer, Is.SameAs(layer));
        Assert.That(inWorld.CanvasLayer, Is.Null);
        Assert.That(layer.Lit, Is.False, "Godot lights reach layer 0 only");
    }

    private static GodotCanvasLayer NewLayer(Transform parent, int number)
    {
        var go = new GameObject("Layer" + number);
        go.transform.SetParent(parent, false);
        var l = go.AddComponent<GodotCanvasLayer>();
        l.Layer = number;
        return l;
    }

    private static System.Collections.Generic.IEqualityComparer<Vector2> Vector2EqualityComparer(float eps) =>
        new Vector2Comparer(eps);

    /// <summary>Compares vectors component by component within a tolerance.</summary>
    private sealed class Vector2Comparer : System.Collections.Generic.IEqualityComparer<Vector2>
    {
        private readonly float _eps;
        public Vector2Comparer(float eps) => _eps = eps;
        public bool Equals(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) <= _eps && Mathf.Abs(a.y - b.y) <= _eps;
        public int GetHashCode(Vector2 v) => 0;
    }
}
