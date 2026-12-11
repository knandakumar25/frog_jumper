#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        // Epic sign-in. When a platform exists it replaces the accounts API sign-in above.
        private IPlatformServices? _platform;
        private UserProfile? _player;
        private SyncedSaveStore? _saves;
        private long _playerGeneration;
        private int _attempt;
        private bool _signingIn;
        private bool _resuming;
        private string? _presenceTemplate;
        private IReadOnlyDictionary<string, string>? _presenceParameters;

        /// <summary>Manager installed by the current Boot root.</summary>
        public static AuthManager? Instance { get; private set; }
        /// <summary>The installed accounts API base address, including its /api suffix.</summary>
        public string ApiBaseUrl => _account?.ApiBaseUrl ?? ConfiguredApi();
        /// <summary>The verified user, or null before sign-in and after logout.</summary>
        public UserProfile? CurrentUser => _platform != null ? _player : _account?.CurrentUser;
        /// <summary>True when sign-in, saves and the leaderboard go through Epic.</summary>
        public bool UsesPlatform => _platform != null;
        /// <summary>True when the player is playing from this computer's saves because Epic did not answer.</summary>
        public bool IsOffline => _player != null && _platform?.Player == null;
        /// <summary>True while the earlier Epic player is being signed back in, which cannot be cancelled.</summary>
        public bool IsResuming => _signingIn && _resuming;
        /// <summary>The folder under which each Epic player's saves are kept.</summary>
        internal string SavesRoot { get; set; } = "";
        /// <summary>Account identity stamp used to discard requests and results from a previous sign-in.</summary>
        public long AccountGeneration => _platform != null ? _playerGeneration : _account?.AccountGeneration ?? -1;
        /// <summary>Whether the active browser request is still awaiting approval.</summary>
        public bool IsWaiting => _platform != null ? _signingIn : _account?.IsWaiting ?? false;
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
            // Tests and headless runs must never reach Epic.
            var platform = CanUseRememberedSignIn() ? PlatformServices.Factory?.Invoke() : null;
            IRememberedSignIn? remembered = null;
            if (platform == null && CanUseRememberedSignIn() &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer)
                remembered = new WindowsRememberedSignIn(Application.persistentDataPath, api);

            // Redirects can also replay the refresh token or private browser proof held in a POST body.
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                Timeout = TimeSpan.FromSeconds(10)
            };
            Initialize(new AccountAuthentication(api, client, remembered, OpenBrowser), platform);
        }

        /// <summary>Registers an isolated transport when a fixture supplies the HTTP and storage dependencies.</summary>
        internal void Initialize(AccountAuthentication account, IPlatformServices? platform = null)
        {
            if (_account != null || (Instance != null && Instance != this))
                throw new InvalidOperationException("An authentication manager is already registered.");
            _mainContext = SynchronizationContext.Current;
            _account = account;
            _platform = platform;
            SavesRoot = Path.Combine(Application.persistentDataPath, "saves");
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

        /// <summary>Signs the earlier player back in, from Epic or from the protected refresh token.</summary>
        public Task<bool> TryResumeAsync() => _platform != null
            ? SignInAsync(PlatformSignIn.Remembered)
            : _account?.TryResumeAsync() ?? Task.FromResult(false);

        /// <summary>
        /// Signs in through Epic. A remembered player whom Epic does not answer is let in offline, with
        /// the saves on this computer; nobody gets in who has never signed in here.
        /// </summary>
        internal async Task<bool> SignInAsync(PlatformSignIn how)
        {
            if (_platform == null || _signingIn || _player != null) return false;
            int attempt = ++_attempt;
            _signingIn = true;
            _resuming = how == PlatformSignIn.Remembered;
            NotifyBrowserStatus("");
            bool signedIn = await _platform.SignInAsync(how);
            if (this == null) return false;
            if (attempt != _attempt)
            {
                // Cancelled while Epic was still working: do not stay signed in behind the player's back.
                if (signedIn && !_signingIn && _player == null) await _platform.SignOutAsync();
                return false;
            }
            _signingIn = false;
            var player = signedIn ? _platform.Player : how == PlatformSignIn.Remembered ? _platform.Remembered : null;
            if (player == null)
            {
                NotifyBrowserStatus(how == PlatformSignIn.Remembered ? "" : "AUTH_ERROR");
                return false;
            }
            _player = new UserProfile { PlatformId = player.Id, Username = player.Name };
            _playerGeneration++;
            if (_presenceTemplate != null && _platform.Player != null)
                _platform.SetPresence(_presenceTemplate, _presenceParameters);
            NotifyBrowserStatus("");
            OnProfileUpdated?.Invoke();
            return true;
        }

        /// <summary>Updates the player's localized rich presence template on the active platform.</summary>
        internal void SetPresence(string templateId, IReadOnlyDictionary<string, string>? parameters = null)
        {
            if (string.IsNullOrWhiteSpace(templateId)) return;
            _presenceTemplate = templateId;
            _presenceParameters = parameters != null ? new Dictionary<string, string>(parameters) : null;
            if (_platform?.Player != null)
                _platform.SetPresence(_presenceTemplate, _presenceParameters);
        }

        /// <summary>The signed-in Epic player's saves, with the cloud when Epic answered the sign-in.</summary>
        internal ISaveStore CreatePlatformStore()
        {
            if (_platform == null || _player?.PlatformId == null)
                throw new InvalidOperationException("No Epic player is signed in.");
            var platform = _platform;
            bool online = platform.Player != null;
            return _saves = new SyncedSaveStore(SaveFolder(_player.PlatformId), online ? platform : null,
                online ? platform.SubmitScoreAsync : (Func<long, Task<bool>>?)null);
        }

        /// <summary>Deletes the player's saves here and in the cloud, then signs out. Needs a connection.</summary>
        internal async Task<bool> DeleteDataAsync()
        {
            if (_platform?.Player == null || _player?.PlatformId == null) return false;
            string folder = SaveFolder(_player.PlatformId);
            if (_saves != null) await _saves.Settled;
            if (!await _platform.DeleteDataAsync()) return false;
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("Saves on this computer could not be removed: " + error.Message);
            }
            Logout();
            return true;
        }

        /// <summary>The campaign score leaderboard, or null when it cannot be read.</summary>
        internal Task<IReadOnlyList<FrontEndLeaderboard.Entry>?> QueryBoardAsync() => _platform?.Player != null
            ? _platform.QueryBoardAsync()
            : Task.FromResult<IReadOnlyList<FrontEndLeaderboard.Entry>?>(null);

        /// <summary>One folder per player. The id comes from Epic; only letters and digits are used.</summary>
        private string SaveFolder(string id) => Path.Combine(SavesRoot, new string(id.Where(char.IsLetterOrDigit).ToArray()));

        /// <summary>Starts cancellable Clerk browser sign-in or sign-up through the existing accounts API.</summary>
        public Task<bool> StartBrowserLoginAsync(string intent = "login", string locale = "en-US") =>
            _account?.StartBrowserLoginAsync(intent, locale) ?? Task.FromResult(false);

        /// <summary>Reopens the active browser approval URL.</summary>
        public void OpenBrowserAgain() => _account?.OpenBrowserAgain();

        /// <summary>Abandons the active browser request so late approval cannot sign the game in.</summary>
        public void CancelBrowserLogin()
        {
            if (_platform == null) _account?.CancelBrowserLogin();
            // A resume at start-up is not the player's to cancel.
            else if (_signingIn && !_resuming)
            {
                _attempt++;
                _signingIn = false;
                NotifyBrowserStatus("");
            }
        }

        /// <summary>Forgets the game session and its protected refresh token.</summary>
        public void Logout()
        {
            if (_platform == null)
            {
                _account?.Logout();
                return;
            }
            _attempt++;
            _signingIn = false;
            _player = null;
            _saves = null;
            _playerGeneration++;
            OnProfileUpdated?.Invoke();
            _ = _platform.SignOutAsync();
        }

        /// <summary>Fetches the account profile with the current access credential.</summary>
        public Task<UserProfile?> GetProfileAsync() => _platform != null
            ? Task.FromResult(_player)
            : _account?.GetProfileAsync() ?? Task.FromResult<UserProfile?>(null);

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
        /// file, or the local API in Editor and development builds only. Empty when a release build has none.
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
