using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Compact HUD row showing the six operatives in roster order, rebuilding on operative swap,
    /// squad unlock, or input-prompt family changes.
    /// </summary>
    public sealed class SquadStrip : MonoBehaviour
    {
        private CyberShogun? _player;
        private InputPromptService? _prompts;
        private OperativeRoster _roster = OperativeRoster.Current;

        private static string ShortName(string operative) => operative switch
        {
            "Cyber Shogun" => "SHOGUN",
            "Apex Titan" => "TITAN",
            "Aura Phoenicia" => "AURA",
            "Mirage Blade" => "MIRAGE",
            "Surya Prime" => "SURYA",
            _ => operative.ToUpperInvariant()
        };

        /// <summary>Binds to the player, roster, and prompt service and builds the six slot panels.</summary>
        public void Bind(CyberShogun player)
        {
            _player = player;
            _roster = OperativeRoster.Current;
            player.OperativeProfileChanged += OnProfileChanged;
            _roster.OperativeUnlocked += OnUnlocked;
            _prompts = InputPromptService.Instance;
            if (_prompts != null) _prompts.PromptsChanged += Rebuild;
            Rebuild();
        }

        private void OnProfileChanged(OperativeProfile _) => Rebuild();
        private void OnUnlocked(string _) => Rebuild();

        private void OnDestroy()
        {
            if (_prompts != null) _prompts.PromptsChanged -= Rebuild;
            _roster.OperativeUnlocked -= OnUnlocked;
            if (_player != null) _player.OperativeProfileChanged -= OnProfileChanged;
        }

        /// <summary>Rebuilds the six roster slots from current availability and active state.</summary>
        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyImmediate(transform.GetChild(i).gameObject);

            // TryGetComponent: in the Editor "GetComponent ?? AddComponent" keeps a fake-null object and never adds the layout.
            var layout = TryGetComponent<HorizontalLayoutGroup>(out var existingLayout) ? existingLayout : gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            string active = _player?.ActiveProfile.DisplayName ?? _roster.Active;
            var font = AssetPaths.LoadTmpFont("app://assets/fonts/Orbitron-VariableFont.ttf");

            for (int i = 0; i < OperativeRoster.RosterOrder.Count; i++)
            {
                string name = OperativeRoster.RosterOrder[i];
                bool unlocked = _roster.IsUnlocked(name);
                bool isActive = name == active;

                var slot = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
                slot.transform.SetParent(transform, false);
                var bg = slot.GetComponent<Image>();
                bg.color = isActive ? new Color(0.02f, 0.12f, 0.2f, 0.94f) : new Color(0.015f, 0.025f, 0.06f, 0.78f);
                bg.raycastTarget = false;

                var pad = slot.GetComponent<HorizontalLayoutGroup>();
                pad.padding = new RectOffset(8, 8, 4, 4);

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelGo.transform.SetParent(slot.transform, false);
                var label = labelGo.GetComponent<TextMeshProUGUI>();
                if (font != null) label.font = font;
                label.fontSize = 12f;
                label.color = isActive ? Color.white : unlocked ? new Color(0.6f, 0.85f, 0.95f) : new Color(0.45f, 0.48f, 0.55f);
                label.raycastTarget = false;

                string prefix = SlotBinding(i);
                string text = unlocked
                    ? (_roster.IsAvailable(name) ? $"{prefix}{ShortName(name)}" : "SURYA / Protecting the queue")
                    : $"{prefix}???";
                label.text = ArabicShaper.Shape(text, reverseArabicRuns: !label.isRightToLeftText);
            }
        }

        private static string SlotBinding(int index)
        {
            var prompts = InputPromptService.Instance;
            if (prompts == null || prompts.IsGamepad) return "";
            return prompts.MarkedBinding("squad_slot_" + (index + 1)) + " ";
        }
    }
}
