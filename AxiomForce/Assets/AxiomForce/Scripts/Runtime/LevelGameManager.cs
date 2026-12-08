using System;
using System.Collections;
using System.Globalization;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AxiomForce
{
    /// <summary>Scene-local score counter and water kill-plane handler from the original's gameplay GameManager.</summary>
    public sealed class LevelGameManager : MonoBehaviour
    {
        [SerializeField] private TMP_Text? pointsLabel;
        [SerializeField] private AxArea2D? water;
        [SerializeField] private int points;
        private LocaleService? _locale;
        private bool _isReloading;

        /// <summary>The mission's point total, also read directly by the combat HUD.</summary>
        public int Points { get => points; set { points = value; RefreshLabel(); } }

        /// <summary>Refreshes the optional legacy label when this scene becomes active.</summary>
        private void OnEnable()
        {
            _locale = LocaleService.Instance;
            if (_locale != null) _locale.LanguageChanged += OnLanguageChanged;
            if (water != null) water.BodyEntered += OnWaterBodyEntered;
            RefreshLabel();
        }

        /// <summary>Releases the persistent language subscription when the level unloads.</summary>
        private void OnDisable()
        {
            if (_locale != null) _locale.LanguageChanged -= OnLanguageChanged;
            if (water != null) water.BodyEntered -= OnWaterBodyEntered;
            _locale = null;
            _isReloading = false;
        }

        /// <summary>Increments the score and refreshes the optional label.</summary>
        public void AddPoint() => Points++;

        /// <summary>Adds points to the active slot and advances to the numeric level suffix, defaulting to Mission 1.</summary>
        public Task SaveScoreAsync(string levelName)
        {
            var sessions = SessionManager.Instance;
            int id = sessions != null ? sessions.CurrentSessionId : -1;
            if (sessions == null || id <= 0) return Task.CompletedTask;
            int level = levelName.StartsWith("level", StringComparison.Ordinal) &&
                int.TryParse(levelName.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed : 1;
            return sessions.UpdateSessionAsync(id, level, Points, 0);
        }

        /// <summary>Defers one reload of the owning scene when an original-compatible character enters water.</summary>
        public void OnWaterBodyEntered(AxCollisionNode2D? body)
        {
            if (!isActiveAndEnabled || _isReloading || body is not AxCharacterBody2D) return;
            _isReloading = true;
            StartCoroutine(ReloadScene());
        }

        /// <summary>Waits until the physics callback unwinds before asking Unity's scene loader to reload.</summary>
        private IEnumerator ReloadScene()
        {
            var scene = gameObject.scene;
            yield return null;
            if (scene.isLoaded)
                SceneManager.LoadSceneAsync(scene.path);
        }

        /// <summary>Updates text in place when the locale changes.</summary>
        private void OnLanguageChanged(string _) => RefreshLabel();

        /// <summary>Writes the legacy points label if the scene supplies one.</summary>
        private void RefreshLabel()
        {
            if (pointsLabel != null)
                pointsLabel.text = $"{_locale?.Translate("Points") ?? "Points"}: {Points}";
        }
    }
}
