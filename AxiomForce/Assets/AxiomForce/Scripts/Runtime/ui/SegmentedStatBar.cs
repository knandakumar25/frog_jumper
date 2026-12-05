using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Custom LED-segment stat meter matching Godot's <c>SegmentedStatBar.cs</c> via <see cref="GodotCanvas"/>
    /// and <see cref="GodotText"/>.
    /// </summary>
    [RequireComponent(typeof(GodotCanvasItem))]
    public sealed class SegmentedStatBar : MonoBehaviour
    {
        public string StatName = "SPEED";
        public float Value = 85.0f;
        public int SegmentCount = 10;
        public Vector2 Size = new(240f, 42f);

        private GodotCanvasItem? _item;
        private GodotFont? _rajdhani;

        private void Awake()
        {
            _item = GetComponent<GodotCanvasItem>();
            _item.Draw = DrawBar;
            _item.QueueRedraw();
        }

        /// <summary>Updates the stat label and value and triggers a redraw.</summary>
        public void SetStat(string statName, float val)
        {
            StatName = statName;
            Value = val;
            _item?.QueueRedraw();
        }

        private void DrawBar(GodotCanvas canvas)
        {
            if (Size.x <= 0f || Size.y <= 0f) return;

            _rajdhani ??= GodotText.Load("Rajdhani-Bold");

            var textColor = CanvasColor.FromFloat(0.85f, 0.92f, 1f, 0.95f);
            var cyanColor = CanvasColor.FromFloat(0f, 0.94f, 1f, 1f);

            string translated = LocaleService.Instance?.Translate(StatName) ?? StatName;
            canvas.DrawString(_rajdhani, 0f, 16f, translated, GodotHAlign.Left, Size.x, 16, textColor);
            canvas.DrawString(_rajdhani, 0f, 16f, $"{(int)Value} / 100", GodotHAlign.Right, Size.x, 16, cyanColor);

            const float startY = 22f;
            const float barHeight = 14f;
            const float segmentSpacing = 4f;
            float segmentWidth = (Size.x - segmentSpacing * (SegmentCount - 1)) / SegmentCount;
            int filledSegments = Mathf.Clamp(Mathf.RoundToInt(Value / 100f * SegmentCount), 0, SegmentCount);

            var filledColor = CanvasColor.FromFloat(0f, 0.94f, 1f, 0.9f);
            var unfilledColor = CanvasColor.FromFloat(0.06f, 0.09f, 0.2f, 0.8f);
            var borderColor = CanvasColor.FromFloat(0.12f, 0.2f, 0.4f, 0.6f);
            var glowColor = CanvasColor.FromFloat(1f, 1f, 1f, 0.8f);

            for (int i = 0; i < SegmentCount; i++)
            {
                float segX = i * (segmentWidth + segmentSpacing);
                canvas.DrawRect(segX, startY, segmentWidth, barHeight, i < filledSegments ? filledColor : unfilledColor);
                canvas.DrawRectOutline(segX, startY, segmentWidth, barHeight, borderColor, 1.0f);
                if (i < filledSegments)
                    canvas.DrawLine(segX, startY, segX + segmentWidth, startY, glowColor, 1.5f);
            }
        }
    }
}
