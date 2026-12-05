using System.Collections;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Narrative dialogue presentation overlay supporting <c>title_card</c>, <c>internal</c>, and <c>vo</c> styles
    /// with a fixed-rate typewriter reveal.
    /// </summary>
    public sealed class DialogueUI : MonoBehaviour
    {
        public float TypewriterSpeed = 0.03f;
        public float LineDelay = 1.0f;

        private TMP_Text? _textLabel;
        private TMP_Text? _speakerLabel;
        private Coroutine? _typingRoutine;
        private bool _isTyping;
        private string _fullText = "";

        private void Awake()
        {
            _textLabel = transform.Find("Panel/VBox/TextLabel")?.GetComponent<TMP_Text>();
            _speakerLabel = transform.Find("Panel/VBox/SpeakerLabel")?.GetComponent<TMP_Text>();
            gameObject.SetActive(false);
        }

        /// <summary>Displays a dialogue line with styling and starts the typewriter reveal.</summary>
        public void DisplayLine(string speaker, string text, string type = "vo")
        {
            _fullText = text;
            if (_textLabel != null) _textLabel.text = "";
            if (_speakerLabel != null) _speakerLabel.text = speaker;
            ApplyStyle(type);
            gameObject.SetActive(true);
            if (_typingRoutine != null) StopCoroutine(_typingRoutine);
            _typingRoutine = StartCoroutine(RunTypewriter());
        }

        private void ApplyStyle(string type)
        {
            switch (type)
            {
                case "title_card":
                    if (_speakerLabel != null) _speakerLabel.gameObject.SetActive(false);
                    if (_textLabel != null) _textLabel.alignment = TextAlignmentOptions.Center;
                    break;
                case "internal":
                    if (_speakerLabel != null) _speakerLabel.gameObject.SetActive(true);
                    if (_textLabel != null) _textLabel.alignment = TextAlignmentOptions.Center;
                    break;
                default:
                    if (_speakerLabel != null) _speakerLabel.gameObject.SetActive(true);
                    if (_textLabel != null) _textLabel.alignment = TextAlignmentOptions.Left;
                    break;
            }
        }

        private IEnumerator RunTypewriter()
        {
            _isTyping = true;
            for (int i = 0; i < _fullText.Length; i++)
            {
                if (_textLabel != null) _textLabel.text += _fullText[i];
                yield return new WaitForSeconds(TypewriterSpeed);
            }
            _isTyping = false;
        }

        /// <summary>Completes the typewriter reveal immediately.</summary>
        public void SkipTypewriter()
        {
            if (!_isTyping) return;
            if (_typingRoutine != null) StopCoroutine(_typingRoutine);
            if (_textLabel != null) _textLabel.text = _fullText;
            _isTyping = false;
        }

        /// <summary>Hides the dialogue panel.</summary>
        public void HideUI() => gameObject.SetActive(false);
    }
}
