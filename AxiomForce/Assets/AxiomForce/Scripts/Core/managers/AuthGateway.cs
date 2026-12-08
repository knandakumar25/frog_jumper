#nullable enable
using System;
using System.Net.Http;
using System.Threading.Tasks;

/// <summary>
/// The part of the sign-in manager that the engine-free save code needs: send one request with the
/// player's bearer token (refreshing an expired token once) and say where the accounts API lives.
/// </summary>
/// <remarks>
/// UNITY PORT SEAM (Phase 3, new file; not in the original). In the original, <c>HttpSaveStore</c> calls the
/// <c>AuthManager</c> singleton directly, but <c>AuthManager</c> is a scene-tree node ported in
/// Phase 6, so Core cannot name it. Phase 6's <c>AuthManager</c> implements this interface and sets
/// <see cref="AuthGateway.Sender"/> when it starts, which restores the original call path unchanged.
/// </remarks>
public interface IAuthorizedSender
{
    /// <summary>Base URL of the accounts API, for example <c>https://host/api</c> (no trailing slash).</summary>
    string ApiBaseUrl { get; }

    /// <summary>Builds and sends one authorized request; retries once after a token refresh. Null when signed out.</summary>
    Task<HttpResponseMessage?> SendAuthorizedAsync(Func<HttpRequestMessage> makeRequest);
}

/// <summary>Holds the registered <see cref="IAuthorizedSender"/> (the Unity stand-in for <c>AuthManager.Instance</c>).</summary>
public static class AuthGateway
{
    /// <summary>The active sender, or null while the sign-in manager has not started (treated as signed out).</summary>
    public static IAuthorizedSender? Sender { get; set; }

    /// <summary>The accounts API base URL of the active sender, or an empty string when there is none.</summary>
    public static string ApiBaseUrl => Sender?.ApiBaseUrl ?? "";
}
