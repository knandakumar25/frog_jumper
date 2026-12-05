#nullable enable
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Formats cinematic shortcuts for the same controller glyph renderer used by the menus.</summary>
    internal static class FrontEndCinematicPrompt
    {
        /// <summary>Refreshes a button caption for the active language and input device.</summary>
        internal static void Set(TMP_Text? caption, string labelKey, string action, string suffix = "")
        {
            if (caption == null) return;
            string label = FrontEndMenuWidgets.Translate(labelKey);
            string binding = InputPromptService.Instance?.MarkedBinding(action) ?? "";
            string marked = binding.Length == 0 ? label + suffix :
                action == "deployment_skip" ? $"{label}: [ {binding} ]" : $"{binding}: {label}{suffix}";
            var tint = caption.color;
            tint.a = 1;
            FrontEndMenuWidgets.SetPrompt(caption, marked, tint, Mathf.CeilToInt(caption.fontSize * 1.15f));
        }
    }
}
