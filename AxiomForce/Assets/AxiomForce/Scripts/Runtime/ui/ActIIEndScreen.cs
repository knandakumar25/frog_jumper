#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Tactical debrief bridging Act II into Act III.</summary>
    public sealed class ActIIEndScreen : MonoBehaviour
    {
        public event Action? ProceedToActIII;
        public event Action? LevelSelectRequested;
        public event Action? MainMenuRequested;

        public bool AutoNavigate = true;
        public string ActIIIStartScenePath = "res://scenes/ui/act_iii_start_screen.tscn";

        private Button? _proceedBtn;
        private Button? _levelSelectBtn;
        private Button? _mainMenuBtn;
        private bool _navigating;

        private void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            gameObject.AddComponent<GraphicRaycaster>();

            var bgGo = new GameObject("BackgroundDim");
            bgGo.transform.SetParent(transform, false);
            var bgRect = bgGo.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.01f, 0.02f, 0.05f, 0.96f);

            var titleGo = new GameObject("HeaderTitle");
            titleGo.transform.SetParent(transform, false);
            var titleRect = titleGo.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.1f, 0.8f);
            titleRect.anchorMax = new Vector2(0.9f, 0.92f);
            var title = titleGo.AddComponent<TextMeshProUGUI>();
            title.text = "ACT II CONCLUDED // THE INFRASTRUCTURE COLLAPSE";
            title.fontSize = 28f;
            title.alignment = TextAlignmentOptions.Center;
            title.color = new Color(0.467f, 0.937f, 1f);

            _proceedBtn = CreateButton("ProceedButton", "PROCEED TO ACT III", new Vector2(0.35f, 0.12f), new Vector2(0.65f, 0.20f), OnProceed);
            _levelSelectBtn = CreateButton("LevelSelectButton", "MISSION SELECT", new Vector2(0.10f, 0.12f), new Vector2(0.32f, 0.20f), OnLevelSelect);
            _mainMenuBtn = CreateButton("MainMenuButton", "MAIN MENU", new Vector2(0.68f, 0.12f), new Vector2(0.90f, 0.20f), OnMainMenu);
        }

        private Button CreateButton(string name, string text, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.08f, 0.16f, 0.26f, 0.95f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(go.transform, false);
            var lRect = lblGo.AddComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            var lbl = lblGo.AddComponent<TextMeshProUGUI>();
            lbl.text = text;
            lbl.fontSize = 18f;
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.color = Color.white;
            return btn;
        }

        public void OnProceed()
        {
            if (_navigating) return;
            _navigating = true;
            ProceedToActIII?.Invoke();
            if (AutoNavigate) FrontEndHost.Open(ActIIIStartScenePath);
        }

        public void OnLevelSelect()
        {
            if (_navigating) return;
            _navigating = true;
            LevelSelectRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("level_selection");
        }

        public void OnMainMenu()
        {
            if (_navigating) return;
            _navigating = true;
            MainMenuRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("main_menu");
        }
    }
}
