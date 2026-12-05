#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Stylized cyberpunk title sequence ushering in Act III (Missions 8-12).</summary>
    public sealed class ActIIIStartScreen : MonoBehaviour
    {
        public event Action? OperationStarted;
        public event Action? MissionSelectRequested;

        public string StratosDocksIntroScenePath = "res://scenes/cutscenes/stratos_docks_intro.tscn";
        public bool AutoNavigate = true;

        private bool _navigating;

        private void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 36;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            gameObject.AddComponent<GraphicRaycaster>();

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(transform, false);
            var bgRect = bgGo.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.01f, 0.015f, 0.035f, 0.98f);

            var titleGo = new GameObject("ActTitle");
            titleGo.transform.SetParent(transform, false);
            var titleRect = titleGo.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.1f, 0.65f);
            titleRect.anchorMax = new Vector2(0.9f, 0.85f);
            var actTitle = titleGo.AddComponent<TextMeshProUGUI>();
            actTitle.text = "ACT III";
            actTitle.fontSize = 54f;
            actTitle.alignment = TextAlignmentOptions.Center;
            actTitle.color = new Color(0f, 0.94f, 1f);

            CreateButton("StartOperationButton", "LAUNCH STRATOS ASSAULT", new Vector2(0.32f, 0.14f), new Vector2(0.68f, 0.22f), OnStartOperation);
            CreateButton("SelectButton", "MISSION SELECT", new Vector2(0.35f, 0.05f), new Vector2(0.65f, 0.11f), OnSelectMission);
        }

        private void CreateButton(string name, string text, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction onClick)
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
        }

        public void OnStartOperation()
        {
            if (_navigating) return;
            _navigating = true;
            OperationStarted?.Invoke();
            if (AutoNavigate) FrontEndHost.Open(StratosDocksIntroScenePath);
        }

        public void OnSelectMission()
        {
            if (_navigating) return;
            _navigating = true;
            MissionSelectRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("level_selection");
        }
    }
}
