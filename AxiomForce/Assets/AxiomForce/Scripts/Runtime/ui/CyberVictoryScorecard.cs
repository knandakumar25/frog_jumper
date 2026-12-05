using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Post-mission tactical evaluation terminal matching Godot's <c>CyberVictoryScorecard.cs</c>:
    /// computes S/A/B combat grade, displays score/combo/operative, and routes Continue/Replay/Menu actions.
    /// </summary>
    public sealed class CyberVictoryScorecard : MonoBehaviour
    {
        private GameObject? _rootPanel;
        private TMP_Text? _titleLabel;
        private TMP_Text? _rankLabel;
        private TMP_Text? _scoreLabel;
        private TMP_Text? _comboLabel;
        private TMP_Text? _operativeLabel;
        private Button? _replayBtn;
        private Button? _levelSelectBtn;
        private Button? _mainMenuBtn;
        private Button? _continueBtn;
        private Button? _previewBtn;
        private GodotAudioStreamPlayer? _jinglePlayer;

        private void Awake()
        {
            _rootPanel = transform.Find("RootPanel")?.gameObject;
            _titleLabel = transform.Find("RootPanel/MainVBox/TitleLabel")?.GetComponent<TMP_Text>();
            _rankLabel = transform.Find("RootPanel/MainVBox/RankPanel/RankLabel")?.GetComponent<TMP_Text>();
            _scoreLabel = transform.Find("RootPanel/MainVBox/StatsGrid/ScoreLabel")?.GetComponent<TMP_Text>();
            _comboLabel = transform.Find("RootPanel/MainVBox/StatsGrid/ComboLabel")?.GetComponent<TMP_Text>();
            _operativeLabel = transform.Find("RootPanel/MainVBox/StatsGrid/OperativeLabel")?.GetComponent<TMP_Text>();
            _replayBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/ReplayBtn")?.GetComponent<Button>();
            _levelSelectBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/LevelSelectBtn")?.GetComponent<Button>();
            _mainMenuBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/MainMenuBtn")?.GetComponent<Button>();
            _continueBtn = transform.Find("RootPanel/MainVBox/ContinueBtn")?.GetComponent<Button>();
            _previewBtn = transform.Find("RootPanel/MainVBox/PreviewBtn")?.GetComponent<Button>();
            _jinglePlayer = transform.Find("JinglePlayer")?.GetComponent<GodotAudioStreamPlayer>();

            if (_continueBtn != null) _continueBtn.onClick.AddListener(() => FrontEndHost.Open(WorldCatalog.Scene));
            if (_replayBtn != null) _replayBtn.onClick.AddListener(() => FrontEndHost.Open("level_selection"));
            if (_levelSelectBtn != null) _levelSelectBtn.onClick.AddListener(() => FrontEndHost.Open("level_selection"));
            if (_mainMenuBtn != null) _mainMenuBtn.onClick.AddListener(() => FrontEndHost.Open("main_menu"));

            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        private int _missionNumber = 1;
        private string _completionId = "";
        private int _sessionId = -1;
        private int _nextMission = -1;

        /// <summary>Records completion context for the scorecard's Continue action.</summary>
        public void ConfigureCompletion(int missionNumber, int score, string completionId, int sessionId)
        {
            _missionNumber = missionNumber;
            _completionId = completionId;
            _sessionId = sessionId;
        }

        /// <summary>Displays the victory scorecard with calculated S/A/B rank.</summary>
        public void ShowScorecard(int score, int maxCombo, string operative = "KAITO KUROGANE // CYBER SHOGUN") =>
            RenderScorecard(score, maxCombo, operative);

        /// <summary>Displays the mission scorecard and configures the next mission number for Continue.</summary>
        public void ShowMissionScorecard(int score, int maxCombo, string operative, int nextMission)
        {
            _nextMission = nextMission;
            RenderScorecard(score, maxCombo, operative);
            if (_titleLabel != null) _titleLabel.text = $"MISSION {_missionNumber} COMPLETE";
        }

        /// <summary>Shows Act I complete header.</summary>
        public void ShowActScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative);
            if (_titleLabel != null) _titleLabel.text = "ACT I COMPLETE";
        }

        /// <summary>Shows Act II complete header.</summary>
        public void ShowActIIScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative);
            if (_titleLabel != null) _titleLabel.text = "ACT II COMPLETE";
        }

        /// <summary>Shows campaign complete header.</summary>
        public void ShowCampaignCompleteScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative);
            if (_titleLabel != null) _titleLabel.text = "CAMPAIGN COMPLETE";
        }

        /// <summary>Computes the combat grade and label color matching Godot's grading thresholds.</summary>
        public static (string RankText, Color RankColor) ComputeRank(int score, int maxCombo)
        {
            if (score >= 120 && maxCombo >= 3)
                return ("S RANK // FLAWLESS", new Color(1.0f, 0.85f, 0.1f, 1f));
            if (score >= 50 || maxCombo >= 2)
                return ("A RANK // VANGUARD", new Color(0f, 0.94f, 1f, 1f));
            return ("B RANK // OPERATIVE", new Color(0.9f, 0.4f, 0.9f, 1f));
        }

        private void RenderScorecard(int score, int maxCombo, string operative)
        {
            if (_rootPanel == null) return;
            if (_titleLabel != null) _titleLabel.text = "MISSION COMPLETE";
            if (_previewBtn != null) _previewBtn.gameObject.SetActive(false);
            if (_continueBtn != null) _continueBtn.gameObject.SetActive(true);
            _rootPanel.SetActive(true);

            var (rankText, rankColor) = ComputeRank(score, maxCombo);
            if (_rankLabel != null)
            {
                _rankLabel.text = rankText;
                _rankLabel.color = rankColor;
            }
            if (_scoreLabel != null) _scoreLabel.text = $"FINAL SCORE: {score} PTS";
            if (_comboLabel != null) _comboLabel.text = $"PEAK COMBO: {maxCombo}x STRIKE";
            if (_operativeLabel != null) _operativeLabel.text = $"OPERATIVE: {operative.ToUpperInvariant()}";

            if (_jinglePlayer != null && gameObject.activeInHierarchy) _jinglePlayer.Play();
        }
    }
}
