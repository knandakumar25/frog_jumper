#nullable enable
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace AxiomForce.Tests
{
    /// <summary>Exercises desktop sign-in and account isolation with controlled HTTP responses.</summary>
    public sealed class AccountAuthenticationTests
    {
        private const string Api = "http://localhost:8000/api";
        private const string StartJson = "{\"session_id\":\"sid\",\"secret\":\"private-proof\",\"auth_url\":\"http://localhost:5173/auth/browser-confirm?session_id=sid\",\"expires_at\":\"2099-01-01T00:00:00Z\"}";

        /// <summary>Routes HTTP messages to the test-controlled backend without opening a socket.</summary>
        private sealed class FakeBackend : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _respond;
            /// <summary>Installs the response script for this transport.</summary>
            internal FakeBackend(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) => _respond = respond;
            /// <inheritdoc />
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                _respond(request);
        }

        /// <summary>Represents the latest protected refresh credential without touching the player's files.</summary>
        private sealed class MemorySignIn : IRememberedSignIn
        {
            internal string? RefreshToken;
            /// <inheritdoc />
            public string? Read() => RefreshToken;
            /// <inheritdoc />
            public void Write(string refreshToken) => RefreshToken = refreshToken;
            /// <inheritdoc />
            public void Forget() => RefreshToken = null;
        }

        /// <summary>Builds a completed response with a fixed UTF-8 JSON body.</summary>
        private static Task<HttpResponseMessage> Response(string json = "{}", HttpStatusCode status = HttpStatusCode.OK) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });

        /// <summary>Returns the API's profile and credential payload for a fixture account.</summary>
        private static string Approval(int id, string access, string refresh) =>
            $"{{\"access\":\"{access}\",\"refresh\":\"{refresh}\",\"user\":{{\"id\":{id},\"username\":\"operative{id}\"}}}}";

        /// <summary>Builds a save request on the same API address.</summary>
        private static HttpRequestMessage ListSlots() => new(HttpMethod.Get, Api + "/game/slots/");

        /// <summary>Creates a test account client with an immediate poll clock by default.</summary>
        private static AccountAuthentication Client(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
            IRememberedSignIn? remembered = null, Func<string, bool>? browser = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null) =>
            new(Api, new HttpClient(new FakeBackend(respond)), remembered, browser ?? (_ => true),
                delay ?? ((_, _) => Task.CompletedTask));

        /// <summary>Cancels an in-flight poll, invalidates its proof, and rejects approval delivered afterward.</summary>
        [Test]
        public async Task BrowserCancellationRejectsLateApproval()
        {
            var poll = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            int cancelled = 0;
            string? opened = null;
            var remembered = new MemorySignIn();
            using var auth = Client(async request =>
            {
                Assert.That(request.Headers.Authorization, Is.Null);
                var body = await request.Content!.ReadAsStringAsync();
                switch (request.RequestUri!.AbsolutePath)
                {
                    case "/api/auth/browser-start/":
                        Assert.That(body, Is.EqualTo("{\"intent\":\"signup\",\"locale\":\"fr-FR\"}"));
                        return await Response(StartJson);
                    case "/api/auth/browser-poll/":
                        Assert.That(body, Is.EqualTo("{\"session_id\":\"sid\",\"secret\":\"private-proof\"}"));
                        return await poll.Task;
                    case "/api/auth/browser-cancel/":
                        Assert.That(body, Is.EqualTo("{\"session_id\":\"sid\",\"secret\":\"private-proof\"}"));
                        Interlocked.Increment(ref cancelled);
                        return await Response();
                    default: throw new AssertionException("Unexpected backend call.");
                }
            }, remembered, url => { opened = url; return true; });

            var signIn = auth.StartBrowserLoginAsync("signup", "fr-FR");
            Assert.That(opened, Is.EqualTo("http://localhost:5173/auth/browser-confirm?session_id=sid"));
            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.False);
            auth.CancelBrowserLogin();
            Assert.That(auth.IsWaiting, Is.False);
            poll.SetResult(await Response(Approval(1, "access-1", "refresh-1")));
            Assert.That(await signIn, Is.False);
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(auth.CurrentUser, Is.Null);
            Assert.That(remembered.RefreshToken, Is.Null);
        }

        /// <summary>A concurrent pair and a delayed 401 reuse a single rotation and retry once each.</summary>
        [Test]
        public async Task ConcurrentAndDelayedUnauthorizedResponsesShareOneRefresh()
        {
            int oldRequests = 0, refreshes = 0, retries = 0;
            var delayed = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            var rotation = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            var remembered = new MemorySignIn();
            using var auth = Client(request =>
            {
                switch (request.RequestUri!.AbsolutePath)
                {
                    case "/api/auth/browser-start/": return Response(StartJson);
                    case "/api/auth/browser-poll/": return Response(Approval(1, "access-1", "refresh-1"));
                    case "/api/auth/token/refresh/":
                        Interlocked.Increment(ref refreshes);
                        return rotation.Task;
                    case "/api/game/slots/":
                        if (request.Headers.Authorization?.Parameter == "access-1")
                            return Interlocked.Increment(ref oldRequests) == 3
                                ? delayed.Task : Response(status: HttpStatusCode.Unauthorized);
                        Assert.That(request.Headers.Authorization?.Parameter, Is.EqualTo("access-2"));
                        Interlocked.Increment(ref retries);
                        return Response();
                    default: throw new AssertionException("Unexpected backend call.");
                }
            }, remembered);

            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var first = auth.SendAuthorizedAsync(ListSlots);
            var second = auth.SendAuthorizedAsync(ListSlots);
            var late = auth.SendAuthorizedAsync(ListSlots);
            Assert.That(refreshes, Is.EqualTo(1));
            rotation.SetResult(await Response("{\"access\":\"access-2\",\"refresh\":\"refresh-2\"}"));
            using var result1 = await first;
            using var result2 = await second;
            delayed.SetResult(await Response(status: HttpStatusCode.Unauthorized));
            using var result3 = await late;
            Assert.That(result1!.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(result2!.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(result3!.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(refreshes, Is.EqualTo(1));
            Assert.That(retries, Is.EqualTo(3));
            Assert.That(remembered.RefreshToken, Is.EqualTo("refresh-2"));
        }

        /// <summary>Uses the remembered refresh shape and publishes the profile only after fetching it.</summary>
        [Test]
        public async Task RememberedSignInRotatesAndVerifiesProfile()
        {
            var remembered = new MemorySignIn { RefreshToken = "remembered" };
            using var auth = Client(async request =>
            {
                if (request.RequestUri!.AbsolutePath == "/api/auth/token/refresh/")
                {
                    Assert.That(request.Headers.Authorization, Is.Null);
                    Assert.That(await request.Content!.ReadAsStringAsync(), Is.EqualTo("{\"refresh\":\"remembered\"}"));
                    return await Response("{\"access\":\"access-1\",\"refresh\":\"rotation-1\"}");
                }
                Assert.That(request.RequestUri!.AbsolutePath, Is.EqualTo("/api/auth/profile/"));
                Assert.That(request.Headers.Authorization?.Parameter, Is.EqualTo("access-1"));
                return await Response("{\"id\":17,\"username\":\"operative\",\"first_name\":\"Kaito\"}");
            }, remembered);
            int notifications = 0;
            auth.ProfileUpdated += generation =>
            {
                Assert.That(generation, Is.EqualTo(auth.AccountGeneration));
                notifications++;
            };

            Assert.That(await auth.TryResumeAsync(), Is.True);
            Assert.That(auth.CurrentUser?.Id, Is.EqualTo(17));
            Assert.That(auth.CurrentUser?.FirstName, Is.EqualTo("Kaito"));
            Assert.That(remembered.RefreshToken, Is.EqualTo("rotation-1"));
            Assert.That(notifications, Is.EqualTo(1));
        }

        /// <summary>Maps a failed refresh connection to a retryable save error and keeps the current account.</summary>
        [Test]
        public async Task OfflineRefreshDoesNotTurnIntoSignedOutSaveError()
        {
            using var auth = Client(request => request.RequestUri!.AbsolutePath switch
            {
                "/api/auth/browser-start/" => Response(StartJson),
                "/api/auth/browser-poll/" => Response(Approval(1, "access-1", "refresh-1")),
                "/api/auth/token/refresh/" => Task.FromException<HttpResponseMessage>(new HttpRequestException()),
                _ => Response(status: HttpStatusCode.Unauthorized)
            });
            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var previous = AuthGateway.Sender;
            AuthGateway.Sender = auth;
            try
            {
                var error = Assert.ThrowsAsync<SaveStoreException>(() => new HttpSaveStore().ListSlotsAsync());
                Assert.That(error!.NotSignedIn, Is.False);
                Assert.That(error.Message, Does.Contain("connection"));
                Assert.That(auth.CurrentUser?.Id, Is.EqualTo(1));
            }
            finally { AuthGateway.Sender = previous; }
        }

        /// <summary>Discards previous-account responses and refuses further requests stamped with its identity.</summary>
        [Test]
        public async Task NewAccountDiscardsOldRequests()
        {
            int approvals = 0, saveCalls = 0;
            var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var auth = Client(request =>
            {
                switch (request.RequestUri!.AbsolutePath)
                {
                    case "/api/auth/browser-start/": return Response(StartJson);
                    case "/api/auth/browser-poll/":
                        int id = Interlocked.Increment(ref approvals);
                        return Response(Approval(id, "access-" + id, "refresh-" + id));
                    case "/api/game/slots/":
                        Interlocked.Increment(ref saveCalls);
                        return request.Headers.Authorization?.Parameter == "access-1" ? pending.Task : Response();
                    default: throw new AssertionException("Unexpected backend call.");
                }
            });

            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var old = auth.ForAccount(auth.AccountGeneration);
            var inFlight = old.SendAuthorizedAsync(ListSlots);
            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            pending.SetResult(await Response());
            Assert.That(await inFlight, Is.Null);
            Assert.That(await old.SendAuthorizedAsync(ListSlots), Is.Null);
            using var next = await auth.SendAuthorizedAsync(ListSlots);
            Assert.That(next!.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(auth.CurrentUser?.Id, Is.EqualTo(2));
            Assert.That(saveCalls, Is.EqualTo(2));
        }

        /// <summary>Prevents a previous session's rejected refresh from clearing the new account and token.</summary>
        [Test]
        public async Task PreviousRefreshCannotSignOutReplacement()
        {
            int approvals = 0;
            var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            var remembered = new MemorySignIn();
            using var auth = Client(request => request.RequestUri!.AbsolutePath switch
            {
                "/api/auth/browser-start/" => Response(StartJson),
                "/api/auth/browser-poll/" => Interlocked.Increment(ref approvals) == 1
                    ? Response(Approval(1, "access-1", "refresh-1")) : Response(Approval(2, "access-2", "refresh-2")),
                "/api/auth/token/refresh/" => pending.Task,
                _ => Response(status: HttpStatusCode.Unauthorized)
            }, remembered);

            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var oldRequest = auth.SendAuthorizedAsync(ListSlots);
            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            pending.SetResult(await Response(status: HttpStatusCode.Unauthorized));
            Assert.That(await oldRequest, Is.Null);
            Assert.That(auth.CurrentUser?.Id, Is.EqualTo(2));
            Assert.That(remembered.RefreshToken, Is.EqualTo("refresh-2"));
        }

        /// <summary>A stale profile 401 uses the replacement access token instead of clearing it.</summary>
        [Test]
        public async Task DelayedProfileUnauthorizedUsesAlreadyRefreshedSession()
        {
            var pending = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            int refreshes = 0;
            using var auth = Client(request =>
            {
                var oldCredential = request.Headers.Authorization?.Parameter == "access-1";
                switch (request.RequestUri!.AbsolutePath)
                {
                    case "/api/auth/browser-start/": return Response(StartJson);
                    case "/api/auth/browser-poll/": return Response(Approval(1, "access-1", "refresh-1"));
                    case "/api/auth/token/refresh/":
                        Interlocked.Increment(ref refreshes);
                        return Response("{\"access\":\"access-2\",\"refresh\":\"refresh-2\"}");
                    case "/api/auth/profile/":
                        return oldCredential ? pending.Task : Response("{\"id\":1,\"username\":\"operative1\"}");
                    default: return Response(status: oldCredential ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
                }
            });

            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var profile = auth.GetProfileAsync();
            using var save = await auth.SendAuthorizedAsync(ListSlots);
            Assert.That(save!.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            pending.SetResult(await Response(status: HttpStatusCode.Unauthorized));
            Assert.That((await profile)?.Id, Is.EqualTo(1));
            Assert.That(auth.CurrentUser?.Id, Is.EqualTo(1));
            Assert.That(refreshes, Is.EqualTo(1));
        }

        /// <summary>Simulates a missing refresh session and ensures the current account and remembered token clear.</summary>
        [Test]
        public async Task RefusedRefreshEndsCurrentSession()
        {
            var remembered = new MemorySignIn();
            using var auth = Client(request => request.RequestUri!.AbsolutePath switch
            {
                "/api/auth/browser-start/" => Response(StartJson),
                "/api/auth/browser-poll/" => Response(Approval(1, "access-1", "refresh-1")),
                _ => Response(status: HttpStatusCode.Unauthorized)
            }, remembered);
            Assert.That(await auth.StartBrowserLoginAsync("login", "en-US"), Is.True);
            var generation = auth.AccountGeneration;
            Assert.That(await auth.SendAuthorizedAsync(ListSlots), Is.Null);
            Assert.That(auth.CurrentUser, Is.Null);
            Assert.That(auth.AccountGeneration, Is.GreaterThan(generation));
            Assert.That(remembered.RefreshToken, Is.Null);
        }

        /// <summary>Checks actual DPAPI round-trip, rotation, endpoint separation and logout under a temporary path.</summary>
        [Test]
        public void WindowsCredentialIsEncryptedAndScopedToApi()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Assert.Ignore("Windows DPAPI test.");
            var directory = Path.Combine(Path.GetTempPath(), "AxiomForceAuthTest-" + Guid.NewGuid().ToString("N"));
            var account = new WindowsRememberedSignIn(directory, Api);
            var other = new WindowsRememberedSignIn(directory, "http://localhost:18002/api");
            try
            {
                account.Write("fake-refresh-one");
                var path = Directory.GetFiles(Path.Combine(directory, "auth"), "*.dat")[0];
                Assert.That(Encoding.UTF8.GetString(File.ReadAllBytes(path)), Does.Not.Contain("fake-refresh-one"));
                Assert.That(new WindowsRememberedSignIn(directory, Api).Read(), Is.EqualTo("fake-refresh-one"));
                Assert.That(other.Read(), Is.Null);
                account.Write("fake-refresh-two");
                Assert.That(account.Read(), Is.EqualTo("fake-refresh-two"));
                account.Forget();
                Assert.That(File.Exists(path), Is.False);
            }
            finally
            {
                account.Forget();
                var authDirectory = Path.Combine(directory, "auth");
                if (Directory.Exists(authDirectory)) Directory.Delete(authDirectory);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }
    }
}
