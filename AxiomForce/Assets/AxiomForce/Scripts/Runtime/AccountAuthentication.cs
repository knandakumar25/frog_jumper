#nullable enable
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace AxiomForce
{
    /// <summary>The verified account profile returned by the existing accounts API.</summary>
    public sealed class UserProfile
    {
        /// <summary>Stable accounts API identifier.</summary>
        public int Id { get; set; }
        /// <summary>Epic's player id; null for an accounts API profile.</summary>
        [JsonIgnore] public string? PlatformId { get; set; }
        /// <summary>Public account handle displayed in game.</summary>
        public string? Username { get; set; }
        /// <summary>Verified email returned by the account service.</summary>
        public string? Email { get; set; }
        /// <summary>Optional given name.</summary>
        [JsonPropertyName("first_name")] public string? FirstName { get; set; }
        /// <summary>Optional family name.</summary>
        [JsonPropertyName("last_name")] public string? LastName { get; set; }
        /// <summary>Optional profile avatar in the existing base64 format.</summary>
        [JsonPropertyName("profile_picture")] public string? ProfilePicture { get; set; }
    }

    /// <summary>Owns the desktop account transport, credential lifetime, and browser approval attempts.</summary>
    internal sealed class AccountAuthentication : IAuthorizedSender, IDisposable
    {
        /// <summary>A sender stamped with the account active when a multi-request operation began.</summary>
        private sealed class AccountSender : IAuthorizedSender
        {
            private readonly AccountAuthentication _owner;
            private readonly long _generation;

            /// <summary>Captures the authentication owner and account identity for all requests.</summary>
            public AccountSender(AccountAuthentication owner, long generation) => (_owner, _generation) = (owner, generation);

            /// <inheritdoc />
            public string ApiBaseUrl => _owner.ApiBaseUrl;

            /// <inheritdoc />
            public Task<HttpResponseMessage?> SendAuthorizedAsync(Func<HttpRequestMessage> makeRequest) =>
                _owner.SendScopedAsync(_generation, makeRequest);
        }

        /// <summary>Holds only the cancellation and browser URL for the active attempt.</summary>
        private sealed class BrowserAttempt
        {
            public readonly CancellationTokenSource Cancellation = new(TimeSpan.FromMinutes(15));
            public string? Url;
        }

        private static readonly JsonSerializerOptions ProfileJson = new() { PropertyNameCaseInsensitive = true };
        private readonly HttpClient _http;
        private readonly Uri? _apiUri;
        private readonly IRememberedSignIn? _remembered;
        private readonly Func<string, bool> _openBrowser;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly object _gate = new();
        private UserProfile? _currentUser;
        private string? _access;
        private string? _refresh;
        private Task<bool>? _refreshing;
        private BrowserAttempt? _attempt;
        private long _generation;
        private bool _resuming;
        private bool _disposed;

        /// <summary>Creates an isolated transport and takes ownership of its HTTP client.</summary>
        internal AccountAuthentication(string apiBaseUrl, HttpClient http, IRememberedSignIn? remembered,
            Func<string, bool> openBrowser, Func<TimeSpan, CancellationToken, Task>? delay = null)
        {
            ApiBaseUrl = apiBaseUrl.TrimEnd('/');
            if (BrowserAuthPolicy.IsSafeUrl(ApiBaseUrl) && Uri.TryCreate(ApiBaseUrl, UriKind.Absolute, out var api) &&
                api.Query.Length == 0 && api.Fragment.Length == 0 && api.UserInfo.Length == 0)
                _apiUri = api;
            _http = http;
            _remembered = remembered;
            _openBrowser = openBrowser;
            _delay = delay ?? Task.Delay;
        }

        /// <inheritdoc />
        public string ApiBaseUrl { get; }
        /// <summary>The installed profile, or null while signed out or restoring it.</summary>
        internal UserProfile? CurrentUser { get { lock (_gate) return _currentUser; } }
        /// <summary>Changes on logout, teardown, and successful browser sign-in.</summary>
        internal long AccountGeneration { get { lock (_gate) return _generation; } }
        /// <summary>Whether the active browser request is still awaiting approval.</summary>
        internal bool IsWaiting { get { lock (_gate) return _attempt != null; } }
        /// <summary>Reports a profile change together with the generation that installed it.</summary>
        internal event Action<long>? ProfileUpdated;
        /// <summary>Reports localized browser status keys without payloads or credentials.</summary>
        internal event Action<string>? BrowserStatus;

        /// <summary>Creates a sender that cannot dispatch with credentials from a later account.</summary>
        internal IAuthorizedSender ForAccount(long generation) => new AccountSender(this, generation);

        /// <inheritdoc />
        public Task<HttpResponseMessage?> SendAuthorizedAsync(Func<HttpRequestMessage> makeRequest) =>
            SendScopedAsync(AccountGeneration, makeRequest);

        /// <summary>Sends with the account captured by the caller.</summary>
        private async Task<HttpResponseMessage?> SendScopedAsync(long generation, Func<HttpRequestMessage> makeRequest) =>
            (await SendWithRefreshAsync(generation, makeRequest).ConfigureAwait(false)).Response;

        /// <summary>Retries a 401 once and returns the credential used for the final response.</summary>
        private async Task<(HttpResponseMessage? Response, string? Access)> SendWithRefreshAsync(long generation,
            Func<HttpRequestMessage> makeRequest)
        {
            string? access;
            lock (_gate)
            {
                if (generation != _generation || _currentUser == null) return default;
                access = _access;
            }

            if (access == null && !await GetRefreshAsync(generation, access).ConfigureAwait(false)) return default;
            if (access == null) access = ReadAccess(generation);
            var response = await SendWithTokenAsync(generation, access, makeRequest).ConfigureAwait(false);
            if (response?.StatusCode != HttpStatusCode.Unauthorized) return (response, access);
            response.Dispose();
            if (!await GetRefreshAsync(generation, access).ConfigureAwait(false)) return default;
            access = ReadAccess(generation);
            response = await SendWithTokenAsync(generation, access, makeRequest).ConfigureAwait(false);
            return (response, access);
        }

        /// <summary>Reads the access token only if it still belongs to the requested generation.</summary>
        private string? ReadAccess(long generation)
        {
            lock (_gate) return generation == _generation ? _access : null;
        }

        /// <summary>Dispatches an API request with a fixed credential and discards a stale response.</summary>
        private async Task<HttpResponseMessage?> SendWithTokenAsync(long generation, string? access,
            Func<HttpRequestMessage> makeRequest)
        {
            if (access == null) return null;
            using var request = makeRequest();
            var uri = request.RequestUri;
            if (uri == null || !uri.IsAbsoluteUri || _apiUri == null || uri.UserInfo.Length != 0 ||
                uri.Scheme != _apiUri.Scheme || uri.Host != _apiUri.Host || uri.Port != _apiUri.Port ||
                !uri.AbsolutePath.StartsWith(_apiUri.AbsolutePath.TrimEnd('/') + "/", StringComparison.Ordinal))
                throw new HttpRequestException("Invalid authorized API address.");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            Task<HttpResponseMessage> inFlight;
            lock (_gate)
            {
                if (generation != _generation) return null;
                inFlight = _http.SendAsync(request);
            }
            HttpResponseMessage response;
            try { response = await inFlight.ConfigureAwait(false); }
            catch (Exception error) when (IsTransportFailure(error) && AccountGeneration != generation) { return null; }
            lock (_gate)
            {
                if (generation == _generation) return response;
            }
            response.Dispose();
            return null;
        }

        /// <summary>
        /// Coalesces simultaneous 401s. A delayed 401 from a superseded token uses the
        /// already-installed replacement, even when the refresh task has finished.
        /// </summary>
        private Task<bool> GetRefreshAsync(long generation, string? observedAccess)
        {
            lock (_gate)
            {
                if (generation != _generation || _refresh == null) return Task.FromResult(false);
                if (_access != null && _access != observedAccess) return Task.FromResult(true);
                if (_refreshing != null && !_refreshing.IsCompleted) return _refreshing;
                var refresh = RefreshOnceAsync(generation, _refresh);
                if (generation == _generation) _refreshing = refresh;
                return refresh;
            }
        }

        /// <summary>Explicit refresh for interactive callers, retaining the session on temporary transport failures.</summary>
        internal async Task<bool> RefreshAsync()
        {
            long generation = AccountGeneration;
            try { return await GetRefreshAsync(generation, ReadAccess(generation)).ConfigureAwait(false); }
            catch (Exception error) when (IsTransportFailure(error)) { return false; }
        }

        /// <summary>Trades in one refresh token and atomically installs its replacement for the same account.</summary>
        private async Task<bool> RefreshOnceAsync(long generation, string refresh)
        {
            try
            {
                using var response = await PostAsync("/auth/token/refresh/", new { refresh }).ConfigureAwait(false);
                if (AccountGeneration != generation) return false;
                if (!response.IsSuccessStatusCode)
                {
                    if (SessionEnded((int)response.StatusCode))
                    {
                        EndSession(generation);
                        return false;
                    }
                    // SaveStore maps transport failures to its retryable player-facing message.
                    throw new HttpRequestException("The refresh service could not complete the request.");
                }
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                var tokens = TokensFrom(json.RootElement);
                lock (_gate)
                {
                    if (generation != _generation) return false;
                    InstallTokens(tokens.Access, tokens.Refresh);
                    return true;
                }
            }
            catch (Exception error) when (IsTransportFailure(error) && AccountGeneration != generation) { return false; }
            catch (Exception error) when (IsInvalidPayload(error))
            {
                throw new HttpRequestException("The refresh service returned an incomplete response.");
            }
        }

        /// <summary>Restores a remembered refresh credential and verifies its account before publishing it.</summary>
        internal async Task<bool> TryResumeAsync()
        {
            long generation;
            lock (_gate)
            {
                if (_disposed || _currentUser != null || _resuming || _attempt != null || _remembered == null)
                    return false;
                _refresh ??= _remembered.Read();
                if (string.IsNullOrEmpty(_refresh)) return false;
                generation = _generation;
                _resuming = true;
            }

            try
            {
                if (ReadAccess(generation) == null &&
                    !await GetRefreshAsync(generation, null).ConfigureAwait(false)) return false;
                var profile = await GetProfileAsync(generation, resuming: true).ConfigureAwait(false);
                if (profile == null) return false;
                lock (_gate)
                {
                    if (generation != _generation) return false;
                    generation = ++_generation;
                    _resuming = false;
                    _refreshing = null;
                    _currentUser = profile;
                }
                ProfileUpdated?.Invoke(generation);
                return true;
            }
            catch (Exception error) when (IsTransportFailure(error)) { return false; }
            finally
            {
                lock (_gate)
                {
                    if (generation == _generation) _resuming = false;
                }
            }
        }

        /// <summary>Fetches a fresh copy of the active account profile.</summary>
        internal Task<UserProfile?> GetProfileAsync() => GetProfileAsync(AccountGeneration, resuming: false);

        /// <summary>Examines the current profile and ends its session only if the rejected credential is still current.</summary>
        private async Task<UserProfile?> GetProfileAsync(long generation, bool resuming)
        {
            try
            {
                var access = resuming ? ReadAccess(generation) : null;
                var result = resuming
                    ? (Response: await SendWithTokenAsync(generation, access, MakeRequest).ConfigureAwait(false), Access: access)
                    : await SendWithRefreshAsync(generation, MakeRequest).ConfigureAwait(false);
                using var response = result.Response;
                if (response == null) return null;
                if (response.IsSuccessStatusCode)
                {
                    var profile = ProfileFrom(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    return AccountGeneration == generation ? profile : null;
                }
                if (SessionEnded((int)response.StatusCode)) EndSession(generation, result.Access);
            }
            catch (Exception error) when (IsTransportFailure(error) || IsInvalidPayload(error)) { }
            return null;

            /// <summary>Builds a fresh profile request for each authorized attempt.</summary>
            HttpRequestMessage MakeRequest() => new(HttpMethod.Get, ApiBaseUrl + "/auth/profile/");
        }

        /// <summary>Starts one approval request and opens the public URL returned by the accounts service.</summary>
        internal async Task<bool> StartBrowserLoginAsync(string intent, string locale)
        {
            BrowserAttempt attempt;
            lock (_gate)
            {
                if (_disposed || _attempt != null) return false;
                // Choosing a browser account takes priority over an unfinished remembered profile load.
                if (_resuming) AdvanceGeneration();
                _attempt = attempt = new BrowserAttempt();
            }

            string? sessionId = null;
            string? secret = null;
            bool accepted = false;
            var ct = attempt.Cancellation.Token;
            try
            {
                ReportStatus(attempt, "AUTH_WAITING");
                using var start = await PostAsync("/auth/browser-start/", new { intent, locale }, ct);
                start.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
                sessionId = json.RootElement.GetProperty("session_id").GetString();
                secret = json.RootElement.GetProperty("secret").GetString();
                var url = json.RootElement.GetProperty("auth_url").GetString();
                var expiry = json.RootElement.GetProperty("expires_at").GetDateTimeOffset();
                if (string.IsNullOrEmpty(url) || !BrowserAuthPolicy.IsSafeUrl(url) ||
                    string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(secret))
                    throw new JsonException("Incomplete browser approval response.");

                lock (_gate)
                {
                    if (_attempt != attempt) return false;
                    attempt.Url = url;
                }
                OpenBrowserAgain();
                accepted = await PollBrowserAsync(attempt, sessionId, secret, expiry, ct);
                return accepted;
            }
            catch (OperationCanceledException)
            {
                ReportStatus(attempt, "AUTH_EXPIRED");
                return false;
            }
            catch (Exception error) when (IsTransportFailure(error) || IsInvalidPayload(error))
            {
                ReportStatus(attempt, "AUTH_ERROR");
                return false;
            }
            finally
            {
                lock (_gate)
                {
                    if (_attempt == attempt) _attempt = null;
                    attempt.Cancellation.Dispose();
                }
                if (!accepted && sessionId != null && secret != null)
                    await CancelServerAttemptAsync(sessionId, secret).ConfigureAwait(false);
            }
        }

        /// <summary>Polls at the original's normal cadence with bounded backoff on temporary network errors.</summary>
        private async Task<bool> PollBrowserAsync(BrowserAttempt attempt, string sessionId, string secret,
            DateTimeOffset expiry, CancellationToken ct)
        {
            int failures = 0;
            while (DateTimeOffset.UtcNow < expiry)
            {
                await _delay(TimeSpan.FromSeconds(BrowserAuthPolicy.PollDelaySeconds(failures)), ct);
                ct.ThrowIfCancellationRequested();
                try
                {
                    using var poll = await PostAsync("/auth/browser-poll/", new { session_id = sessionId, secret }, ct);
                    if ((int)poll.StatusCode >= 500 || (int)poll.StatusCode == 429) throw new HttpRequestException();
                    if (!poll.IsSuccessStatusCode) break;
                    using var result = JsonDocument.Parse(await poll.Content.ReadAsStringAsync());
                    ct.ThrowIfCancellationRequested();
                    failures = 0;
                    ReportStatus(attempt, "AUTH_WAITING");
                    if (!result.RootElement.TryGetProperty("access", out _)) continue;
                    var tokens = TokensFrom(result.RootElement);
                    var profile = ProfileFrom(result.RootElement.GetProperty("user").GetRawText());
                    long generation;
                    lock (_gate)
                    {
                        if (_attempt != attempt || ct.IsCancellationRequested) return false;
                        AdvanceGeneration();
                        generation = _generation;
                        InstallTokens(tokens.Access, tokens.Refresh);
                        _currentUser = profile;
                    }
                    ProfileUpdated?.Invoke(generation);
                    return true;
                }
                catch (Exception error) when (IsTransportFailure(error) && !ct.IsCancellationRequested)
                {
                    failures++;
                    ReportStatus(attempt, "AUTH_NETWORK");
                }
            }
            ReportStatus(attempt, "AUTH_EXPIRED");
            return false;
        }

        /// <summary>Opens the current public approval URL without revealing the private device proof.</summary>
        internal void OpenBrowserAgain()
        {
            BrowserAttempt? attempt;
            string? url;
            lock (_gate)
            {
                attempt = _attempt;
                url = attempt?.Url;
            }
            if (attempt != null && url != null && !_openBrowser(url)) ReportStatus(attempt, "AUTH_BROWSER_ERROR");
        }

        /// <summary>Stops the current request. Its cleanup cannot cancel a replacement attempt.</summary>
        internal void CancelBrowserLogin()
        {
            lock (_gate) CancelAttempt();
        }

        /// <summary>Forgets the game credentials without changing the independent browser Clerk session.</summary>
        internal void Logout()
        {
            long generation;
            lock (_gate)
            {
                if (_disposed) return;
                CancelAttempt();
                AdvanceGeneration();
                _remembered?.Forget();
                generation = _generation;
            }
            ProfileUpdated?.Invoke(generation);
        }

        /// <summary>Signs out a rejected account only if it still owns the current generation.</summary>
        private void EndSession(long generation, string? access = null)
        {
            lock (_gate)
            {
                if (generation != _generation || (access != null && access != _access)) return;
                AdvanceGeneration();
                _remembered?.Forget();
                generation = _generation;
            }
            ProfileUpdated?.Invoke(generation);
        }

        /// <summary>True when the API says an account or its session has gone away.</summary>
        internal static bool SessionEnded(int statusCode) => statusCode is 401 or 404;

        /// <summary>Detaches the browser owner before cancellation so old completions cannot publish status.</summary>
        private void CancelAttempt()
        {
            var attempt = _attempt;
            _attempt = null;
            attempt?.Cancellation.Cancel();
        }

        /// <summary>Clears old account state while holding the gate so stale requests stop matching it.</summary>
        private void AdvanceGeneration()
        {
            _generation++;
            _currentUser = null;
            _access = _refresh = null;
            _refreshing = null;
            _resuming = false;
        }

        /// <summary>Updates the pair under the gate and only persists the replaceable refresh credential.</summary>
        private void InstallTokens(string access, string refresh)
        {
            _access = access;
            _refresh = refresh;
            _remembered?.Write(refresh);
        }

        /// <summary>Reports a browser status while its originating attempt still owns the wait.</summary>
        private void ReportStatus(BrowserAttempt attempt, string key)
        {
            lock (_gate)
            {
                if (_attempt != attempt) return;
            }
            BrowserStatus?.Invoke(key);
        }

        /// <summary>Best-effort invalidation for the specific proof issued to an abandoned attempt.</summary>
        private async Task CancelServerAttemptAsync(string sessionId, string secret)
        {
            try
            {
                using var response = await PostAsync("/auth/browser-cancel/", new { session_id = sessionId, secret })
                    .ConfigureAwait(false);
            }
            catch (Exception error) when (IsTransportFailure(error)) { }
        }

        /// <summary>Posts length-delimited JSON only over HTTPS or loopback HTTP.</summary>
        private async Task<HttpResponseMessage> PostAsync(string path, object payload, CancellationToken ct = default)
        {
            if (_apiUri == null) throw new HttpRequestException("Invalid API address.");
            using var content = BrowserAuthPolicy.CreateJsonContent(payload);
            return await _http.PostAsync(ApiBaseUrl + path, content, ct).ConfigureAwait(false);
        }

        /// <summary>Validates an API token pair before replacing the current credentials.</summary>
        private static (string Access, string Refresh) TokensFrom(JsonElement data)
        {
            var access = data.GetProperty("access").GetString();
            var refresh = data.GetProperty("refresh").GetString();
            if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh))
                throw new JsonException("Incomplete authentication response.");
            return (access, refresh);
        }

        /// <summary>Reads a verified profile from the backend's case-insensitive JSON shape.</summary>
        private static UserProfile ProfileFrom(string json)
        {
            var profile = JsonSerializer.Deserialize<UserProfile>(json, ProfileJson);
            if (profile == null || profile.Id <= 0 || string.IsNullOrWhiteSpace(profile.Username))
                throw new JsonException("Incomplete account profile.");
            return profile;
        }

        /// <summary>Recognizes transport failures callers can handle without inspecting exception details.</summary>
        private static bool IsTransportFailure(Exception error) =>
            error is HttpRequestException or OperationCanceledException or ObjectDisposedException;

        /// <summary>Recognizes incomplete or malformed responses without logging their contents.</summary>
        private static bool IsInvalidPayload(Exception error) =>
            error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException;

        /// <summary>Stops pending work at teardown while keeping the protected credential for next launch.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                CancelAttempt();
                AdvanceGeneration();
            }
            _http.Dispose();
        }
    }
}
