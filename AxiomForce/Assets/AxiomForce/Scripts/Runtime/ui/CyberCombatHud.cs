using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// 2D cybernetic combat HUD matching the original's <c>CyberCombatHud.cs</c>: health/shield sliders,
    /// operative status, dash/primary badges, combo streak notifications, and boss telemetry.
    /// </summary>
    public sealed class CyberCombatHud : MonoBehaviour
    {
        private Slider? _healthBar;
        private Slider? _shieldBar;
        private TMP_Text? _statusLabel;
        private TMP_Text? _pointsLabel;
        private TMP_Text? _dashBadge;
        private TMP_Text? _katanaBadge;
        private CanvasGroup? _comboContainer;
        private TMP_Text? _comboLabel;
        private GameObject? _bossStatusContainer;
        private Slider? _bossHealthBar;
        private TMP_Text? _bossPhaseBadge;

        private CyberShogun? _player;

        /// <summary>Most recent combo count displayed on the HUD.</summary>
        public int ComboCount { get; private set; }

        private void Awake()
        {
            _healthBar = transform.Find("RootControl/PlayerStatusContainer/VBox/HealthBar")?.GetComponent<Slider>();
            _shieldBar = transform.Find("RootControl/PlayerStatusContainer/VBox/ShieldBar")?.GetComponent<Slider>();
            _statusLabel = transform.Find("RootControl/PlayerStatusContainer/VBox/StatusLabel")?.GetComponent<TMP_Text>();
            _pointsLabel = transform.Find("RootControl/ScorePanel/PointsLabel")?.GetComponent<TMP_Text>();
            _dashBadge = transform.Find("RootControl/PlayerStatusContainer/VBox/AbilitiesHBox/DashBadge")?.GetComponent<TMP_Text>();
            _katanaBadge = transform.Find("RootControl/PlayerStatusContainer/VBox/AbilitiesHBox/KatanaBadge")?.GetComponent<TMP_Text>();
            var comboTransform = transform.Find("RootControl/ComboContainer");
            // TryGetComponent, not "GetComponent ?? AddComponent": in the Editor a missing component comes back as a fake-null
            // object that "??" treats as present, so the group was never added and the banner stayed visible.
            if (comboTransform != null)
                _comboContainer = comboTransform.TryGetComponent<CanvasGroup>(out var existing) ? existing : comboTransform.gameObject.AddComponent<CanvasGroup>();
            _comboLabel = transform.Find("RootControl/ComboContainer/ComboLabel")?.GetComponent<TMP_Text>();
            _bossStatusContainer = transform.Find("RootControl/BossStatusContainer")?.gameObject;
            _bossHealthBar = transform.Find("RootControl/BossStatusContainer/VBox/BossHealthBar")?.GetComponent<Slider>();
            _bossPhaseBadge = transform.Find("RootControl/BossStatusContainer/VBox/PhaseBadge")?.GetComponent<TMP_Text>();

            if (_comboContainer != null) _comboContainer.alpha = 0f;
            if (_bossStatusContainer != null) _bossStatusContainer.SetActive(false);

            var player = FindAnyObjectByType<CyberShogun>();
            if (player != null) BindPlayer(player);
            var boss = FindAnyObjectByType<CyberBossMech2D>();
            if (boss != null) BindBoss(boss);
        }

        /// <summary>
        /// Hides the combo banner until a streak starts. The container may not exist yet when <c>Awake</c> runs (the HUD can be
        /// built under a mission before the prefab's children are active), so the banner is looked up again here.
        /// </summary>
        private void Start()
        {
            if (_comboContainer == null)
            {
                var comboTransform = transform.Find("RootControl/ComboContainer");
                if (comboTransform != null)
                {
                    _comboContainer = comboTransform.TryGetComponent<CanvasGroup>(out var existing) ? existing : comboTransform.gameObject.AddComponent<CanvasGroup>();
                    _comboLabel ??= comboTransform.Find("ComboLabel")?.GetComponent<TMP_Text>();
                }
            }
            if (_comboContainer != null && ComboCount <= 1) _comboContainer.alpha = 0f;
        }

        /// <summary>Locates or binds to a <see cref="CyberBossMech2D"/> encounter.</summary>
        public void BindBoss(CyberBossMech2D boss)
        {
            boss.BossHealthChanged += OnBossHealthChanged;
            boss.BossDefeated += HideCampaignBoss;
            OnBossHealthChanged(boss.CurrentHealth, boss.MaxHealth, boss.CurrentPhase);
        }

        /// <summary>Binds a later-campaign boss to the HUD's boss bar.</summary>
        public void BindCampaignBoss(CampaignBossBase boss)
        {
            boss.BossHealthChanged += OnBossHealthChanged;
            boss.BossDefeated += HideCampaignBoss;
            OnBossHealthChanged(boss.CurrentHealth, boss.MaxHealth, boss.CurrentPhase);
        }

        /// <summary>Locates or binds to the active player's combat events.</summary>
        public void BindPlayer(CyberShogun player)
        {
            if (_player != null)
            {
                _player.HealthChanged -= OnHealthChanged;
                _player.DashCooldownUpdated -= OnDashCooldownUpdated;
                _player.ComboChanged -= OnComboChanged;
                _player.PlayerDefeated -= OnPlayerDefeated;
                _player.OperativeProfileChanged -= OnOperativeProfileChanged;
            }

            _player = player;
            _player.HealthChanged += OnHealthChanged;
            _player.DashCooldownUpdated += OnDashCooldownUpdated;
            _player.ComboChanged += OnComboChanged;
            _player.PlayerDefeated += OnPlayerDefeated;
            _player.OperativeProfileChanged += OnOperativeProfileChanged;

            OnOperativeProfileChanged(_player.ActiveProfile);
            OnHealthChanged(_player.CurrentHealth, _player.MaxHealth, _player.CurrentShield, _player.MaxShield);
            OnDashCooldownUpdated(_player.DashCooldownTimer, _player.DashCooldown);
        }

        private void OnOperativeProfileChanged(OperativeProfile profile)
        {
            Color theme = profile.ThemeColor.ToUnityColor();
            if (_katanaBadge != null)
            {
                _katanaBadge.text = $"[F] {profile.PrimaryAbilityName.ToUpperInvariant()}";
                _katanaBadge.color = theme;
            }
            if (_dashBadge != null)
            {
                _dashBadge.text = $"[SHIFT] {profile.DashAbilityName.ToUpperInvariant()} // READY";
                _dashBadge.color = theme;
            }
        }

        private void OnHealthChanged(float currentHealth, float maxHealth, float currentShield, float maxShield)
        {
            if (_healthBar != null)
            {
                _healthBar.maxValue = maxHealth;
                _healthBar.value = currentHealth;
            }
            if (_shieldBar != null)
            {
                _shieldBar.maxValue = maxShield;
                _shieldBar.value = currentShield;
            }
            if (_statusLabel != null)
            {
                string opTag = _player != null ? $"{_player.ActiveProfile.DisplayName.ToUpperInvariant()} // " : "";
                _statusLabel.text = $"{opTag}SHIELD: {(int)currentShield}/{(int)maxShield} | HP: {(int)currentHealth}/{(int)maxHealth}";
            }
        }

        private void OnDashCooldownUpdated(float remaining, float maxDuration)
        {
            if (_dashBadge == null) return;
            string dashName = _player?.ActiveProfile.DashAbilityName ?? "BLADE DASH";
            Color theme = _player?.ActiveProfile.ThemeColor.ToUnityColor() ?? new Color(0f, 0.94f, 1f, 1f);
            if (remaining > 0.05f)
            {
                _dashBadge.text = $"[SHIFT] {dashName.ToUpperInvariant()} ({remaining:0.0}s)";
                _dashBadge.color = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            }
            else
            {
                _dashBadge.text = $"[SHIFT] {dashName.ToUpperInvariant()} // READY";
                _dashBadge.color = theme;
            }
        }

        private void OnComboChanged(int comboCount)
        {
            ComboCount = comboCount;
            if (_comboContainer == null || _comboLabel == null) return;

            if (comboCount > 1)
            {
                string title = comboCount switch
                {
                    2 => "DOUBLE STRIKE!",
                    3 => "TRIPLE COMBO!",
                    4 => "QUAD BLADE!",
                    5 => "TACTICAL OVERDRIVE!",
                    _ => "HYPER OVERDRIVE!"
                };
                _comboLabel.text = $"{comboCount}x COMBO // {title}";
                _comboContainer.alpha = 1f;
            }
            else
            {
                _comboContainer.alpha = 0f;
            }
        }

        private void OnPlayerDefeated()
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = "OPERATIVE CRITICAL // SYSTEM REBOOTING...";
                _statusLabel.color = new Color(1f, 0.2f, 0.2f, 1f);
            }
        }

        /// <summary>Updates boss health telemetry and phase badge.</summary>
        public void OnBossHealthChanged(float current, float max, int phase)
        {
            if (_bossStatusContainer != null) _bossStatusContainer.SetActive(true);
            if (_bossHealthBar != null)
            {
                _bossHealthBar.maxValue = max;
                _bossHealthBar.value = current;
            }
            if (_bossPhaseBadge != null)
                _bossPhaseBadge.text = $"PHASE {phase}";
        }

        /// <summary>Hides abandoned boss telemetry.</summary>
        public void HideCampaignBoss()
        {
            if (_bossStatusContainer != null) _bossStatusContainer.SetActive(false);
        }

        /// <summary>Updates the score label when points change.</summary>
        public void SetPoints(int points)
        {
            if (_pointsLabel != null) _pointsLabel.text = $"SCORE: {points}";
        }
    }
}
