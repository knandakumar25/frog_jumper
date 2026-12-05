using AxiomForce;

/// <summary>
/// Account deletion links and session handling (2026-11-18): the game's "Delete account" button
/// opens the website's deletion page in the player's language, and a 401 or 404 profile answer
/// ends the game session. Engine-free.
/// </summary>
public class AccountLinksTests
{
    private const string Website = "https://axiom.example";

    [TestCase("en", "https://axiom.example/en/account/delete")]
    [TestCase("pt_BR", "https://axiom.example/pt/account/delete")]
    [TestCase("zh_CN", "https://axiom.example/zh/account/delete")]
    [TestCase("zh_TW", "https://axiom.example/zh_tw/account/delete")]
    [TestCase("ar", "https://axiom.example/ar/account/delete")]
    [TestCase("", "https://axiom.example/en/account/delete")]
    [TestCase(null, "https://axiom.example/en/account/delete")]
    /// <summary>Every game locale maps to the website's URL locale; unknown or empty falls back to English.</summary>
    public void DeletePageUsesTheWebsiteLocale(string? iso, string expected) =>
        Assert.That(AccountLinks.DeleteAccountUrl(Website, iso), Is.EqualTo(expected));

    /// <summary>A trailing slash on a configured website address is not doubled.</summary>
    [Test]
    public void ConfiguredBaseWithTrailingSlash() =>
        Assert.That(AccountLinks.DeleteAccountUrl("https://axiom.example/", "de"), Is.EqualTo("https://axiom.example/de/account/delete"));

    /// <summary>The first non-blank source wins, trimmed and without a trailing slash.</summary>
    [TestCase(" https://env.example/ ", "https://file.example", "https://dev.example", "https://env.example")]
    [TestCase(null, "https://file.example/", "https://dev.example", "https://file.example")]
    [TestCase("", "  ", "https://dev.example", "https://dev.example")]
    public void FirstConfiguredSourceWins(string? environment, string? file, string? development, string expected) =>
        Assert.That(AccountLinks.FirstConfigured(environment, file, development), Is.EqualTo(expected));

    /// <summary>A release build with no configured address gets an empty one, never a development server.</summary>
    [Test]
    public void NothingConfiguredGivesNoAddress() =>
        Assert.That(AccountLinks.FirstConfigured(null, "", null), Is.Empty);

    [TestCase(401, true)]
    [TestCase(404, true)]
    [TestCase(403, false)]
    [TestCase(500, false)]
    [TestCase(200, false)]
    /// <summary>Only a missing session or missing account invalidates the game's credentials.</summary>
    public void OnlyMissingAccountOrSessionSignsOut(int status, bool ends) =>
        Assert.That(AuthManager.SessionEnded(status), Is.EqualTo(ends));
}
