using AxiomForce;
using NUnit.Framework;

/// <summary>
/// The build-time endpoints file that a release export fills in with the live service addresses
/// (see <see cref="ServiceEndpoints"/>). A missing, empty or broken file must mean "not configured".
/// </summary>
public class ServiceEndpointsTests
{
    /// <summary>Both addresses are read from the file's two fields.</summary>
    [Test]
    public void ReadsBothAddresses()
    {
        var endpoints = ServiceEndpoints.Parse("{\"api\":\"https://host.example/api\",\"website\":\"https://host.example\"}");
        Assert.That(endpoints.api, Is.EqualTo("https://host.example/api"));
        Assert.That(endpoints.website, Is.EqualTo("https://host.example"));
    }

    /// <summary>No file, an empty file or malformed JSON all leave both addresses empty.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    public void MissingOrBrokenFileIsEmpty(string json)
    {
        var endpoints = ServiceEndpoints.Parse(json);
        Assert.That(endpoints.api, Is.Empty);
        Assert.That(endpoints.website, Is.Empty);
    }

    /// <summary>The shipped endpoints file exists and parses, so a release export only needs its two values.</summary>
    [Test]
    public void ShippedFileParses()
    {
        var file = UnityEngine.Resources.Load<UnityEngine.TextAsset>("ServiceEndpoints");
        Assert.That(file, Is.Not.Null);
        Assert.That(ServiceEndpoints.Parse(file.text), Is.Not.Null);
    }
}
