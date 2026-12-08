using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>The persistent GoHUD prompt banner, with accessible text and mipmapped inline controller glyphs.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class PromptBanner : MonoBehaviour, UnityCinematicUiHost.IControlPrompt
    {
        [SerializeField] private RectTransform _panel = null!;
        [SerializeField] private TextMeshProUGUI _tag = null!;
        [SerializeField] private RectTransform _runs = null!;
        private readonly List<TextMeshProUGUI> _labels = new();
        private readonly List<RawImage> _glyphs = new();
        private InputPromptService? _prompts;
        private Global? _global;
        private TouchScreenMetrics? _forcedMetrics;
        private TouchScreenMetrics _metrics;

        /// <summary>The current image-free banner for accessibility and test comparisons.</summary>
        public string PlainText { get; private set; } = "";

        /// <summary>Whether the cinematic host can currently see this banner in the scene.</summary>
        public bool? LabelVisibleInTree => _panel != null && _panel.gameObject.activeInHierarchy;

        /// <summary>Instantiates the shipping prefab after Boot has registered the prompt and locale services.</summary>
        public static PromptBanner Create(Global global, InputPromptService prompts, Transform parent)
        {
            var banner = Instantiate(Resources.Load<PromptBanner>("Phase7/PromptBanner"), parent);
            banner.Bind(prompts, global);
            return banner;
        }

        /// <summary>Follows the shared prompt service plus Global's scene-controlled visibility flag.</summary>
        public void Bind(InputPromptService prompts, Global? global = null)
        {
            Disconnect();
            _global = global;
            _prompts = prompts;
            if (global != null)
            {
                global.PromptChanged += Refresh;
                UnityCinematicUiHost.ControlPrompt = this;
            }
            else prompts.PromptsChanged += Refresh;
            Refresh();
        }

        /// <summary>Uses exact metrics when rendering to an off-screen target in the parity harness.</summary>
        public void SetMetrics(TouchScreenMetrics metrics)
        {
            _forcedMetrics = metrics;
            Refresh();
        }

        /// <summary>Sets the shared visibility preference captured by CinematicOwnership.</summary>
        public void SetVisible(bool visible) => _global?.SetControlPromptVisible(visible);

        /// <summary>Updates only on a resize, while device, locale and binding changes arrive by event.</summary>
        private void Update()
        {
            if ((_forcedMetrics ?? TouchScreenMetrics.Current) != _metrics) Refresh();
        }

        /// <summary>Unwires the banner when its manager root is destroyed.</summary>
        private void OnDestroy() => Disconnect();

        /// <summary>Allows the view to be rebound without retaining a prior context owner.</summary>
        private void Disconnect()
        {
            if (!ReferenceEquals(_global, null)) _global.PromptChanged -= Refresh;
            else if (!ReferenceEquals(_prompts, null)) _prompts.PromptsChanged -= Refresh;
            if (ReferenceEquals(UnityCinematicUiHost.ControlPrompt, this)) UnityCinematicUiHost.ControlPrompt = null;
        }

        /// <summary>Updates the banner body, spacing and active glyphs without allocating new views for an unchanged run count.</summary>
        private void Refresh()
        {
            if (_prompts == null) return;
            _metrics = _forcedMetrics ?? TouchScreenMetrics.Current;
            GetComponent<Canvas>().scaleFactor = _metrics.Scale;
            _panel.gameObject.SetActive(_global?.ControlPromptVisible != false);
            string marked = _prompts.MarkedContextText();
            PlainText = InputGlyphText.ToPlain(marked);
            var font = AssetPaths.LoadTmpFont("app://assets/fonts/Orbitron-VariableFont.ttf");
            if (font != null) _tag.font = font;
            float tagWidth = Mathf.Ceil(_tag.GetPreferredValues(_tag.text).x);
            float panelWidth = Mathf.Max(1, _metrics.View.x - 56);
            float availableWidth = Mathf.Max(1, panelWidth - 36 - tagWidth - 14);

            var parts = new List<(RectTransform View, float Width)>();
            int labelCount = 0, glyphCount = 0;
            foreach (var run in InputGlyphText.Runs(marked))
            {
                if (run.Path != null && AssetPaths.Load<Texture2D>(run.Path) is { } texture)
                {
                    var glyph = Glyph(glyphCount++);
                    glyph.texture = texture;
                    parts.Add((glyph.rectTransform, 18f * texture.width / texture.height));
                    continue;
                }
                var label = Label(labelCount++);
                if (font != null) label.font = font;
                label.isRightToLeftText = LocaleService.Instance?.Language.Rtl == true;
                label.text = ArabicShaper.Shape(run.Text, reverseArabicRuns: !label.isRightToLeftText);
                parts.Add((label.rectTransform, Measure(label, label.text)));
            }
            if (parts.Sum(part => part.Width) > availableWidth)
                parts = SplitLongRuns(parts, availableWidth, ref labelCount);

            const float rowHeight = 18;
            var rows = Arrange(parts, availableWidth, rowHeight);
            float contentHeight = Mathf.Max(rowHeight, rows * rowHeight);
            TouchGeometry.Place(_panel, new Rect(28, 10, panelWidth, contentHeight + 14));
            TouchGeometry.Place(_tag.rectTransform, new Rect(18, 7, tagWidth, contentHeight));
            TouchGeometry.Place(_runs, new Rect(18 + tagWidth + 14, 7, availableWidth, contentHeight));
            for (int i = labelCount; i < _labels.Count; i++) _labels[i].gameObject.SetActive(false);
            for (int i = glyphCount; i < _glyphs.Count; i++) _glyphs[i].gameObject.SetActive(false);
        }

        /// <summary>Measures text including surrounding spaces by enclosing the run in two sentinels.</summary>
        private static float Measure(TextMeshProUGUI label, string text) =>
            Mathf.Max(0, label.GetPreferredValues("|" + text + "|").x - label.GetPreferredValues("||").x);

        /// <summary>Breaks an oversized rich row into words while retaining each glyph and its original run order.</summary>
        private List<(RectTransform View, float Width)> SplitLongRuns(List<(RectTransform View, float Width)> parts,
            float width, ref int labelCount)
        {
            var split = new List<(RectTransform, float)>();
            foreach (var part in parts)
            {
                if (!part.View.TryGetComponent<TextMeshProUGUI>(out var original))
                {
                    split.Add(part);
                    continue;
                }
                string text = original.text;
                var words = Regex.Matches(text, @"\S+\s*|\s+").Select(match => match.Value).ToArray();
                if (words.Length <= 1) { split.Add(part); continue; }
                original.text = words[0];
                split.Add((original.rectTransform, Measure(original, words[0])));
                foreach (string word in words.Skip(1))
                {
                    var label = Label(labelCount++);
                    label.font = original.font;
                    label.isRightToLeftText = original.isRightToLeftText;
                    label.text = word;
                    split.Add((label.rectTransform, Mathf.Min(width, Measure(label, word))));
                }
            }
            return split;
        }

        /// <summary>Wraps inline runs as needed and centres each row in the available prompt area.</summary>
        private static int Arrange(List<(RectTransform View, float Width)> parts, float width, float height)
        {
            int row = 0, start = 0;
            while (start < parts.Count)
            {
                int end = start;
                float used = 0;
                while (end < parts.Count && (used + parts[end].Width <= width || end == start))
                    used += parts[end++].Width;
                float x = (width - used) * .5f;
                for (int i = start; i < end; i++)
                {
                    var (view, size) = parts[i];
                    float itemHeight = view.GetComponent<RawImage>() != null ? 18 : height;
                    TouchGeometry.Place(view, new Rect(x, row * height + (height - itemHeight) * .5f, size, itemHeight));
                    x += size;
                }
                start = end;
                row++;
            }
            return row;
        }

        /// <summary>Creates or reuses a plain text segment with the authored prompt type size and color.</summary>
        private TextMeshProUGUI Label(int index)
        {
            if (index == _labels.Count)
            {
                var node = new GameObject("Prompt text", typeof(RectTransform), typeof(TextMeshProUGUI));
                node.transform.SetParent(_runs, false);
                var label = node.GetComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.fontSize = 13;
                label.color = new(0, .95f, 1, .95f);
                _labels.Add(label);
            }
            _labels[index].gameObject.SetActive(true);
            return _labels[index];
        }

        /// <summary>Creates or reuses an image that samples the glyph-only mipmapped texture.</summary>
        private RawImage Glyph(int index)
        {
            if (index == _glyphs.Count)
            {
                var node = new GameObject("Controller glyph", typeof(RectTransform), typeof(RawImage));
                node.transform.SetParent(_runs, false);
                var image = node.GetComponent<RawImage>();
                image.raycastTarget = false;
                _glyphs.Add(image);
            }
            _glyphs[index].gameObject.SetActive(true);
            return _glyphs[index];
        }
    }
}
