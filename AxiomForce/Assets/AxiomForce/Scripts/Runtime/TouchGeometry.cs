using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Window, safe rectangle and DPI in physical pixels. The safe rectangle uses Unity's bottom-left origin.</summary>
    public readonly record struct TouchScreenMetrics(Vector2Int Pixels, Rect SafeArea, float Dpi, ScreenOrientation Orientation)
    {
        /// <summary>Samples the current window and device metrics.</summary>
        public static TouchScreenMetrics Current => new(new(Screen.width, Screen.height), Screen.safeArea, Screen.dpi, Screen.orientation);

        /// <summary>The original's expand scale retains a logical viewport at least 1920 by 1080.</summary>
        public float Scale => Mathf.Max(.001f, Mathf.Min(Pixels.x / 1920f, Pixels.y / 1080f));

        /// <summary>The visible logical viewport, measured in the original canvas pixels.</summary>
        public Vector2 View => (Vector2)Pixels / Scale;

        /// <summary>Maps a screen-space touch to the top-left origin used by the original layout.</summary>
        public Vector2 ToCanvas(Vector2 point) => new Vector2(point.x, Pixels.y - point.y) / Scale;
    }

    /// <summary>Touch-control geometry, independent of uGUI and tested at fixed viewport metrics.</summary>
    public sealed record TouchGeometry(Rect Safe, Rect Joystick, float Radius, IReadOnlyDictionary<string, Rect> Buttons)
    {
        /// <summary>Places the original touch controls inside the safe area using the authored arc, row and DPI caps.</summary>
        public static TouchGeometry Calculate(TouchLayout layout, TouchScreenMetrics metrics, IReadOnlyCollection<string> hidden)
        {
            var view = metrics.View;
            Rect safe = UsableArea(metrics);
            float unit = Mathf.Clamp(view.y * .105f, 64, 132);
            float small = unit * .72f;
            if (metrics.Dpi > 0 && metrics.Pixels.y > 0)
            {
                float perMm = metrics.Dpi / 25.4f / metrics.Scale;
                unit = Mathf.Min(Mathf.Max(unit, 10 * perMm), view.y * .17f);
                small = Mathf.Min(Mathf.Max(small, 8 * perMm), unit);
            }
            float gap = unit * .18f;
            float radius = unit * .95f;
            Vector2 zone = new(Mathf.Max(radius * 2.6f, view.x * .32f), Mathf.Max(radius * 2.6f, view.y * .45f));
            var joystick = new Rect(new Vector2(safe.xMin, safe.yMax - zone.y), zone);

            var visible = layout.Buttons.Where(button => !hidden.Contains(button.Action)).ToArray();
            var arc = visible.Where(button => button.Zone == TouchButtonZone.Arc).ToArray();
            var row = visible.Where(button => button.Zone == TouchButtonZone.TopRow).ToArray();
            var buttons = new Dictionary<string, Rect>();
            Vector2 corner = safe.max - Vector2.one * (unit * .5f + gap);
            int ringCount = Mathf.Clamp(arc.Length - 1, 1, 4);
            float step = Mathf.Deg2Rad * (ringCount <= 1 ? 90 : 90f / (ringCount - 1));
            float ring = Mathf.Max(unit + gap * 1.6f, (unit + gap) / (2 * Mathf.Sin(step * .5f)));
            for (int i = 0; i < arc.Length; i++)
            {
                Vector2 centre = corner;
                if (i > 0)
                {
                    int offset = (i - 1) % 4;
                    float distance = ring * (1 + (i - 1) / 4);
                    float angle = Mathf.Deg2Rad * (180 + (ringCount == 1 ? 45 : 90f * offset / (ringCount - 1)));
                    centre += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                }
                buttons.Add(arc[i].Action, Centered(centre, unit));
            }

            float top = corner.y - ring * (arc.Length > 5 ? 2 : 1) - unit * .5f - gap * 2 - small * .5f;
            for (int i = 0; i < row.Length; i++)
                buttons.Add(row[i].Action, Centered(new(safe.xMax - small * .5f - gap - i * (small + gap), top), small));
            return new(safe, joystick, radius, buttons);
        }

        /// <summary>Intersects the reported area with the viewport, falls back for invalid measurements, and insets 16 pixels.</summary>
        private static Rect UsableArea(TouchScreenMetrics metrics)
        {
            Vector2 view = metrics.View;
            Rect raw = metrics.SafeArea;
            Vector2 origin = metrics.ToCanvas(new Vector2(raw.xMin, raw.yMax));
            Vector2 end = metrics.ToCanvas(new Vector2(raw.xMax, raw.yMin));
            origin = Vector2.Max(origin, Vector2.zero);
            end = Vector2.Min(end, view);
            if (end.x - origin.x <= view.x * .5f || end.y - origin.y <= view.y * .5f)
            {
                origin = Vector2.zero;
                end = view;
            }
            return new Rect(origin + Vector2.one * 16, end - origin - Vector2.one * 32);
        }

        /// <summary>Builds a round button's square bounds around its centre.</summary>
        private static Rect Centered(Vector2 centre, float diameter) =>
            new(centre - Vector2.one * (diameter * .5f), Vector2.one * diameter);

        /// <summary>Applies top-left logical coordinates to a direct uGUI child.</summary>
        internal static void Place(RectTransform target, Rect rect)
        {
            target.anchorMin = target.anchorMax = target.pivot = new Vector2(0, 1);
            target.anchoredPosition = new Vector2(rect.x, -rect.y);
            target.sizeDelta = rect.size;
        }
    }
}
