#nullable enable
using AxiomForce.GodotCompat;
using TMPro;
using UnityEngine;
using UnityGodotSpace = AxiomForce.Parity.GodotSpace;

namespace AxiomForce
{
    internal static class Phase11Helper
    {
        public static CanvasColor ToCanvasColor(Color c) => new CanvasColor(
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * 255f), 0, 255));

        public static CanvasColor ToCanvasColor(float r, float g, float b, float a = 1f) =>
            ToCanvasColor(new Color(r, g, b, a));

        public static CanvasColor Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a *= a;
            return ToCanvasColor(c);
        }

        public static Vector3 ToUnity(float x, float y) => UnityGodotSpace.ToUnity(new Vector2(x, y));

        public static void SetText(TMP_Text label, string markedText)
        {
            label.text = InputGlyphText.ToPlain(markedText);
        }
    }
}
