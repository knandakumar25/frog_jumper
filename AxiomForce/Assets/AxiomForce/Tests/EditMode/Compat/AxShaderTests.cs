namespace AxiomForce.Tests;

using NUnit.Framework;
using UnityEngine;

/// <summary>Phase 5b slice 9 checks for the two ported canvas shaders and their parameter helpers (pixels are gated by p5_draw_shaders).</summary>
[TestFixture]
public class AxShaderTests
{
    /// <summary>Both shaders load from Resources and are supported on this machine.</summary>
    [TestCase("Shaders/CyberDialogueBubble")]
    [TestCase("Shaders/CyberScanlines")]
    public void ShaderLoadsAndIsSupported(string path)
    {
        var shader = Resources.Load<Shader>(path);
        Assert.That(shader, Is.Not.Null);
        Assert.That(shader!.isSupported, Is.True);
    }

    /// <summary>The original uniform names map to underscore-prefixed Unity properties, with the original defaults.</summary>
    [Test]
    public void ParametersUseReferenceNamesAndDefaults()
    {
        var m = new Material(Resources.Load<Shader>("Shaders/CyberDialogueBubble"));
        Assert.That(m.GetShaderParameterFloat("scanline_frequency"), Is.EqualTo(220f));
        Assert.That(m.GetShaderParameterFloat("aberration_amount"), Is.EqualTo(0.003f).Within(1e-6));
        m.SetShaderParameter("transmission_pulse", 0.9f);
        Assert.That(m.GetShaderParameterFloat("transmission_pulse"), Is.EqualTo(0.9f).Within(1e-6));
        Object.DestroyImmediate(m);
    }

    /// <summary>TIME follows the override and wraps at 3600 s as the original's does.</summary>
    [Test]
    public void TimeOverrideAndWrap()
    {
        AxShaderGlobals.Override = 3601.5;
        try
        {
            AxShaderGlobals.Upload(null);
            Assert.That(Shader.GetGlobalFloat("_AxTime"), Is.EqualTo(1.5f).Within(1e-4));
        }
        finally { AxShaderGlobals.Override = null; }
    }
}
