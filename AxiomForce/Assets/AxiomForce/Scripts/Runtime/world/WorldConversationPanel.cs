#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Bottom-of-screen conversation panel for the open world. Shows lines sequentially and
    /// optional consequence choices; canceling changes nothing.
    /// </summary>
    public sealed class WorldConversationPanel : MonoBehaviour
    {
        private TMP_Text _speaker = null!;
        private TMP_Text _text = null!;
        private Transform _actions = null!;
        private IReadOnlyList<string> _lines = Array.Empty<string>();
        private IReadOnlyList<QuestBranchChoice>? _choices;
        private Action<string?>? _finished;
        private Action? _cancelled;
        private string? _extraLabel;
        private Action? _extraAction;
        private int _line;
        private bool _built;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            EnsureBuilt();
            gameObject.SetActive(false);
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var rect = GetComponent<RectTransform>();
            if (rect == null) rect = gameObject.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = new Vector2(120f, 24f);
            rect.offsetMax = new Vector2(-120f, 250f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.09f, 0.15f, 0.95f);

            var layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 16, 16);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = false;

            var speakerGo = new GameObject("Speaker");
            speakerGo.transform.SetParent(transform, false);
            _speaker = speakerGo.AddComponent<TextMeshProUGUI>();
            _speaker.fontSize = 20f;
            _speaker.color = new Color(1f, 0.918f, 0.459f, 1f);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(transform, false);
            _text = textGo.AddComponent<TextMeshProUGUI>();
            _text.fontSize = 18f;
            _text.color = Color.white;
            _text.textWrappingMode = TextWrappingModes.Normal;

            var actionsGo = new GameObject("Actions");
            actionsGo.transform.SetParent(transform, false);
            var hbox = actionsGo.AddComponent<HorizontalLayoutGroup>();
            hbox.spacing = 12f;
            hbox.childControlWidth = false;
            hbox.childControlHeight = true;
            _actions = actionsGo.transform;
        }

        public void Open(string speaker, IReadOnlyList<string> lines, IReadOnlyList<QuestBranchChoice>? choices, Action<string?> finished, Action? cancelled = null, string? extraLabel = null, Action? extraAction = null)
        {
            EnsureBuilt();
            _lines = lines;
            _choices = choices;
            _finished = finished;
            _cancelled = cancelled;
            _extraLabel = extraLabel;
            _extraAction = extraAction;
            _line = 0;
            _speaker.text = WorldText.Get(speaker);
            gameObject.SetActive(true);
            ShowLine();
        }

        public void Cancel()
        {
            if (!IsOpen) return;
            var cancelled = _cancelled;
            Close();
            cancelled?.Invoke();
        }

        private void ShowLine()
        {
            ClearActions();
            _text.text = _lines.Count > 0 ? WorldText.Get(_lines[Math.Min(_line, _lines.Count - 1)]) : "";
            bool last = _line >= _lines.Count - 1;
            if (!last) AddAction("ConversationContinue", "Continue", () => { _line++; ShowLine(); });
            else if (_choices is { Count: > 0 }) AddAction("ConversationContinue", "Decide", ShowChoices);
            else AddAction("ConversationContinue", "Continue", () => Finish(null));

            if (last && _extraLabel != null && _extraAction != null)
            {
                var extra = _extraAction;
                AddAction("ConversationExtra", _extraLabel, () => { Close(); extra(); });
            }
            AddAction("ConversationCancel", "Leave", Cancel);
        }

        private void ShowChoices()
        {
            ClearActions();
            if (_choices != null)
            {
                foreach (var choice in _choices)
                {
                    var captured = choice;
                    AddAction($"Choice_{captured.ChoiceId}", captured.Title, () => Finish(captured.ChoiceId));
                }
            }
            AddAction("ConversationCancel", "Leave", Cancel);
        }

        private void Finish(string? branchId)
        {
            var cb = _finished;
            Close();
            cb?.Invoke(branchId);
        }

        private void Close()
        {
            ClearActions();
            _lines = Array.Empty<string>();
            _choices = null;
            _finished = null;
            _cancelled = null;
            _extraLabel = null;
            _extraAction = null;
            gameObject.SetActive(false);
        }

        private void ClearActions()
        {
            for (int i = _actions.childCount - 1; i >= 0; i--)
                Destroy(_actions.GetChild(i).gameObject);
        }

        private void AddAction(string name, string label, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_actions, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(180f, 38f);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.11f, 0.22f, 0.34f, 1f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick());

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(go.transform, false);
            var lblRect = lblGo.AddComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;
            var txt = lblGo.AddComponent<TextMeshProUGUI>();
            txt.text = WorldText.Get(label);
            txt.fontSize = 16f;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;
        }
    }
}
