using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AxiomForce
{
    /// <summary>Boots the game's persistent managers in the original autoload order.</summary>
    [DisallowMultipleComponent]
    public sealed class ManagerRoot : MonoBehaviour
    {
        private readonly List<string> _startupOrder = new();

        /// <summary>The manager root that survived the first Boot scene load.</summary>
        public static ManagerRoot Instance { get; private set; }
        /// <summary>The registrations completed by this root, in startup order.</summary>
        public IReadOnlyList<string> StartupOrder => _startupOrder.AsReadOnly();

        /// <summary>Registers every service, then connects observers before starting account restoration.</summary>
        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Register<GameManager>(manager => manager.Initialize());
            var locale = Register<LocaleService>(manager => manager.Initialize());
            var prompts = Register<InputPromptService>(manager => manager.Initialize());
            var global = Register<Global>(manager => manager.Initialize());
            var session = Register<SessionManager>(manager => manager.Initialize());
            Register<NarrativeManager>(manager => manager.Initialize());
            var auth = Register<AuthManager>(manager => manager.Initialize());
            Register<UISoundManager>(manager => manager.Initialize());
            var progression = Register<CharacterProgressionService>(manager => manager.Initialize(), "CharacterProgressionManager");
            // The Phase 5 viewport supplies the camera registry. The original's AI helper is editor tooling.
            _ = AxViewport.Main;
            _startupOrder.Add("PhantomCameraManager");

            gameObject.AddComponent<NeonPulseManager>().Initialize();
            gameObject.AddComponent<CombatSoundManager>().Initialize();

            prompts.Connect(global, session, locale);
            PromptBanner.Create(global, prompts, transform);
            global.Connect(session);
            progression.Connect(session);
            session.Connect(auth);
            auth.BeginRememberedSignIn();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>Routes normal Boot to the title once the persistent managers have started, and updates rich presence.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode _)
        {
            if (scene.name == "Boot")
            {
                FrontEndHost.Open("game_home");
                return;
            }
            if (scene.name.StartsWith("level", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(scene.name.Substring(5), out int levelNumber))
            {
                AuthManager.Instance?.SetPresence("campaign_mission",
                    new Dictionary<string, string> { ["mission"] = $"mission_{levelNumber}" });
            }
            else if (scene.name.StartsWith("world_", StringComparison.OrdinalIgnoreCase))
            {
                AuthManager.Instance?.SetPresence("open_world");
            }
        }

        /// <summary>Initializes one named autoload synchronously and records the order for parity tests.</summary>
        private T Register<T>(Action<T> initialize, string autoloadName = null) where T : MonoBehaviour
        {
            var manager = gameObject.AddComponent<T>();
            initialize(manager);
            _startupOrder.Add(autoloadName ?? typeof(T).Name);
            return manager;
        }

        /// <summary>Releases root ownership so a subsequent Play Mode session can register fresh services.</summary>
        private void OnDestroy()
        {
            if (!ReferenceEquals(Instance, this)) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }
}
