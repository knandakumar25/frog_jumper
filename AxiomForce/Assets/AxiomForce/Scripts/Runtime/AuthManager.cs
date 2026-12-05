#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace AxiomForce
{
    /// <summary>The Unity authentication manager and authorized HTTP entry point used by campaign saves.</summary>
    [DisallowMultipleComponent]
    public sealed class AuthManager : MonoBehaviour, IAuthorizedSender
    {
        private AccountAuthentication? _account;
        private SynchronizationContext? _mainContext;
        private bool _rememberedSignInStarted;

        /// <summary>Manager installed by the current Boot root.</summary>
        public static AuthManager? Instance { get; private set; }
        /// <summary>The installed accounts API base address, including its /api suffix.</summary>
        public string ApiBaseUrl => _account?.ApiBaseUrl ?? ConfiguredApi();
        /// <summary>The verified user, or null before sign-in and after logout.</summary>
        public UserProfile? CurrentUser => _account?.CurrentUser;
        /// <summary>Account identity stamp used to discard requests and results from a previous sign-in.</summary>
        public long AccountGeneration => _account?.AccountGeneration ?? -1;
        /// <summary>Whether the active browser request is still awaiting approval.</summary>
        public bool IsWaiting => _account?.IsWaiting ?? false;
        /// <summary>Raised on Unity's thread when the visible account changes.</summary>
        public event Action? OnProfileUpdated;
        /// <summary>Raised with a localized key when the browser sign-in state changes.</summary>
        public event Action<string>? OnBrowserStatus;

        /// <summary>Registers the HTTP gateway without starting I/O, so Boot can finish wiring subscriptions.</summary>
        public void Initialize()
        {
            if (_account != null) return;
            if (Instance != null && Instance != this) return;

            var api = ConfiguredApi();
            IRememberedSignIn? remembered = null;
            if (CanUseRememberedSignIn() &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer)
                remembered = new WindowsRememberedSignIn(Application.persistentDataPath, api);

            // Redirects can also replay the refresh token or private browser proof held in a POST body.
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = TimeSpan.FromSeconds(10)
            };
            Initialize(new AccountAuthentication(api, client, remembered, OpenBrowser));
        }

        /// <summary>Registers an isolated transport when a fixture supplies the HTTP and storage dependencies.</summary>
        internal void Initialize(AccountAuthentication account)
        {
            if (_account != null || (Instance != null && Instance != this))
                throw new InvalidOperationException("An authentication manager is already registered.");
            _mainContext = SynchronizationContext.Current;
            _account = account;
            _account.ProfileUpdated += NotifyProfileUpdated;
            _account.BrowserStatus += NotifyBrowserStatus;
            Instance = this;
            AuthGateway.Sender = this;
        }

        /// <summary>Attempts remembered sign-in once, after the full manager root has subscribed.</summary>
        public void BeginRememberedSignIn()
        {
            if (_account == null || _rememberedSignInStarted) return;
            _rememberedSignInStarted = true;
            _ = TryResumeAsync();
        }

        /// <summary>Exchanges the current Windows user's protected refresh token for a verified profile.</summary>
        public Task<bool> TryResumeAsync() => _account?.TryResumeAsync() ?? Task.FromResult(false);

        /// <summary>Starts cancellable Clerk browser sign-in or sign-up through the existing accounts API.</summary>
        public Task<bool> StartBrowserLoginAsync(string intent = "login", string locale = "en-US") =>
            _account?.StartBrowserLoginAsync(intent, locale) ?? Task.FromResult(false);

        /// <summary>Reopens the active browser approval URL.</summary>
        public void OpenBrowserAgain() => _account?.OpenBrowserAgain();

        /// <summary>Abandons the active browser request so late approval cannot sign the game in.</summary>
        public void CancelBrowserLogin() => _account?.CancelBrowserLogin();

        /// <summary>Forgets the game session and its protected refresh token.</summary>
        public void Logout() => _account?.Logout();

        /// <summary>Fetches the account profile with the current access credential.</summary>
        public Task<UserProfile?> GetProfileAsync() => _account?.GetProfileAsync() ?? Task.FromResult<UserProfile?>(null);

        /// <summary>Refreshes the session without changing the profile identity.</summary>
        public Task<bool> RefreshAsync() => _account?.RefreshAsync() ?? Task.FromResult(false);

        /// <summary>Creates a sender bound to the account generation of a multi-request save operation.</summary>
        public IAuthorizedSender ForAccount(long generation)
        {
            if (_account == null) throw new InvalidOperationException("AuthManager has not been initialized.");
            return _account.ForAccount(generation);
        }

        /// <inheritdoc />
        public Task<HttpResponseMessage?> SendAuthorizedAsync(Func<HttpRequestMessage> makeRequest) =>
            _account?.SendAuthorizedAsync(makeRequest) ?? Task.FromResult<HttpResponseMessage?>(null);

        /// <summary>True when the API says the account or its session has gone away.</summary>
        public static bool SessionEnded(int statusCode) => AccountAuthentication.SessionEnded(statusCode);

        /// <summary>Validates that queued notifications still describe the current profile when delivered.</summary>
        private void NotifyProfileUpdated(long generation)
        {
            RunOnMain(() =>
            {
                if (_account?.AccountGeneration == generation) OnProfileUpdated?.Invoke();
            });
        }

        /// <summary>Delivers browser status keys through Unity's thread.</summary>
        private void NotifyBrowserStatus(string key) => RunOnMain(() => OnBrowserStatus?.Invoke(key));

        /// <summary>Uses the context captured by Boot to deliver callbacks from HTTP continuations.</summary>
        private void RunOnMain(Action action)
        {
            if (_mainContext == null || SynchronizationContext.Current == _mainContext) action();
            else _mainContext.Post(_ => { if (_account != null) action(); }, null);
        }

        /// <summary>
        /// The configured accounts API (see <see cref="ServiceEndpoints"/>): environment variable, release endpoints
        /// file, or the local Docker API in Editor and development builds only. Empty when a release build has none.
        /// </summary>
        private static string ConfiguredApi() => ServiceEndpoints.Api;

        /// <summary>Disables credential storage and automatic resume in headless launches and Unity tests.</summary>
        internal static bool CanUseRememberedSignIn()
        {
            if (!Application.isPlaying || Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return false;
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (arg.Equals("-runTests", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-testPlatform", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // The Test Framework creates this object in its bootstrap scene before any Play Mode tests run.
            var runner = Type.GetType("UnityEngine.TestTools.TestRunner.PlaymodeTestsController, UnityEngine.TestRunner");
            if (runner == null) return true;
            // Once the runner sets HideFlags.DontSave, Unity's scene search can no longer see it.
            var active = runner.GetProperty("ActiveController", BindingFlags.Public | BindingFlags.Static)?
                .GetValue(null) as UnityEngine.Object;
            return active == null && FindAnyObjectByType(runner, FindObjectsInactive.Include) == null;
        }

        /// <summary>Delegates the verified URL to the Windows shell or the platform's Unity URL handler.</summary>
        private static bool OpenBrowser(string url)
        {
            try
            {
                if (Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer)
                {
                    using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                else Application.OpenURL(url);
                return true;
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException) { return false; }
        }

        /// <summary>Stops pending authentication and releases only this manager's singleton registration.</summary>
        private void OnDestroy()
        {
            if (_account == null) return;
            _account.ProfileUpdated -= NotifyProfileUpdated;
            _account.BrowserStatus -= NotifyBrowserStatus;
            _account.Dispose();
            _account = null;
            if (ReferenceEquals(AuthGateway.Sender, this)) AuthGateway.Sender = null;
            if (Instance == this) Instance = null;
        }
    }
}
