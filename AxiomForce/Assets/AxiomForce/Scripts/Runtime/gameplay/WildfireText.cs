#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace AxiomForce
{
    /// <summary>Gameplay localization keys with English fallback, plus prompts derived from InputPromptService.</summary>
    public static class WildfireText
    {
        public static string EnglishUppercase(string text)
        {
            var lang = LocaleService.Instance?.Language ?? LocaleCatalog.Resolve("en");
            return lang.Key == "english" ? text.ToUpperInvariant() : text;
        }

        public static string Translate(string key)
        {
            var svc = LocaleService.Instance;
            return svc != null ? svc.Translate(key) : key;
        }

        public static string Format(string key, string fallback, params (string Name, object Value)[] values)
        {
            var fields = new Dictionary<string, object>();
            foreach (var pair in values) fields[pair.Name] = pair.Value;
            return LocalizedTemplate.Fill(Get(key, fallback), fields);
        }

        public static string Get(string key, string fallback)
        {
            string translated = Translate(key);
            return translated == key || string.IsNullOrWhiteSpace(translated) ? Translate(fallback) : translated;
        }

        public static string Binding(string action, bool pad)
        {
            return InputPromptService.Instance?.Binding(action, pad) ?? Translate("Unbound");
        }
    }
}
