using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Simple post-level report displaying score and fragments collected.</summary>
    public sealed class MissionSummaryUI : MonoBehaviour
    {
        private TMP_Text? _scoreLabel;
        private TMP_Text? _cherriesLabel;
        private Button? _continueBtn;

        private void Awake()
        {
            gameObject.SetActive(false);
            _scoreLabel = transform.Find("Panel/VBox/ScoreLabel")?.GetComponent<TMP_Text>();
            _cherriesLabel = transform.Find("Panel/VBox/CherriesLabel")?.GetComponent<TMP_Text>();
            _continueBtn = transform.Find("Panel/VBox/ContinueBtn")?.GetComponent<Button>();
            if (_continueBtn != null) _continueBtn.onClick.AddListener(OnContinuePressed);
        }

        /// <summary>Shows the summary overlay with final score and fragment counts.</summary>
        public void ShowSummary(int score, int cherries)
        {
            gameObject.SetActive(true);
            if (_scoreLabel != null) _scoreLabel.text = $"FINAL SCORE: {score}";
            if (_cherriesLabel != null) _cherriesLabel.text = $"FRAGMENTS SECURED: {cherries}";
        }

        private void OnContinuePressed() => FrontEndHost.Open("main_menu");
    }
}
