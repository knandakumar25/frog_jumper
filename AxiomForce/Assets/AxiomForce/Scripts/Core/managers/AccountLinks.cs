/// <summary>
/// Website addresses the game opens for account tasks it does not handle itself.
/// Engine-free (no original calls), so NUnit can test it.
///
/// Account deletion (2026-11-18): the game's "Delete account" button opens the website's
/// deletion page, which handles sign-in, the emailed code and the confirmation. Apple and Google
/// accept an in-app link that goes straight to the deletion page.
/// </summary>
public static class AccountLinks
{
    /// <summary>
    /// Picks a service base address: the first candidate that is not blank, trimmed and without a
    /// trailing slash, or an empty string when none is set. Callers list their sources in priority
    /// order (environment variable, build-time endpoints file, then a development-only default), so a
    /// release build with nothing configured gets an empty address, which the game reports as
    /// unavailable instead of silently calling a local development server.
    /// </summary>
    /// <param name="candidates">Possible addresses, highest priority first; null and blank entries are skipped.</param>
    public static string FirstConfigured(params string?[] candidates)
    {
        foreach (var candidate in candidates)
            if (!string.IsNullOrWhiteSpace(candidate)) return candidate!.Trim().TrimEnd('/');
        return "";
    }

    /// <summary>
    /// Converts a game locale ISO code (from <c>LocaleCatalog</c>, such as <c>pt_BR</c> or
    /// <c>zh_TW</c>) to the website's URL locale code (such as <c>pt</c> or <c>zh_tw</c>).
    /// Unknown or empty codes fall back to English.
    /// </summary>
    public static string WebsiteLocale(string? gameIso) => (gameIso ?? "").Trim() switch
    {
        "" => "en",
        "pt_BR" => "pt",
        "zh_CN" => "zh",
        "zh_TW" => "zh_tw",
        var other => other.ToLowerInvariant(),
    };

    /// <summary>The website's account-deletion page in the player's language.</summary>
    /// <param name="websiteBase">Website base address, for example <see cref="WebsiteBaseUrl"/>.</param>
    /// <param name="gameIso">The game's current locale ISO code.</param>
    public static string DeleteAccountUrl(string websiteBase, string? gameIso) =>
        $"{websiteBase.TrimEnd('/')}/{WebsiteLocale(gameIso)}/account/delete";
}
