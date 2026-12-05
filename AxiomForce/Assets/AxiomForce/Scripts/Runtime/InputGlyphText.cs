using System.Collections.Generic;
using System.Text;

namespace AxiomForce
{
    /// <summary>
    /// Carries controller button images through ordinary prompt strings and draws them in
    /// rich prompt labelss.
    ///
    /// <para>Prompt text is built by joining translated words with bindings, so an image has to travel
    /// inside a plain string. <see cref="Mark"/> wraps an image path and its text label in three
    /// private-use characters. A marked string must only reach a label through <see cref="ToBbcode"/>, which
    /// turns each marker into an inline <c>[img]</c> and escapes everything else, or through
    /// <see cref="ToPlain"/>, which keeps the text label. Writing a marked string straight into a
    /// <see cref="Label"/> would show the marker characters, so callers ask for marked bindings only
    /// where the destination is a rich label set up here.</para>
    /// </summary>
    public static class InputGlyphText
    {
        /// <summary>Private-use characters that open, split and close one image marker.</summary>
        private const char Open = '', Split = '', Close = '';

        /// <summary>Meta key holding the plain (image-free) text of a rich prompt label, for tests and accessibility.</summary>
        public const string PlainMeta = "input_prompt_plain";

        /// <summary>Builds one image marker. <paramref name="label"/> is the text shown when images are not drawn.</summary>
        public static string Mark(string path, string label) => $"{Open}{path}{Split}{label}{Close}";

        /// <summary>True when the text holds at least one image marker.</summary>
        public static bool HasImage(string text) => text.IndexOf(Open) >= 0;

        /// <summary>Yields plain text runs and glyph runs for canvases that render inline image objects.</summary>
        public static IEnumerable<(string Text, string? Path)> Runs(string text)
        {
            int cursor = 0;
            while (cursor < text.Length)
            {
                int open = text.IndexOf(Open, cursor);
                int split = open < 0 ? -1 : text.IndexOf(Split, open + 1);
                int close = split < 0 ? -1 : text.IndexOf(Close, split + 1);
                if (close < 0) { yield return (ToPlain(text[cursor..]), null); yield break; }
                if (open > cursor) yield return (text.Substring(cursor, open - cursor), null);
                yield return (text.Substring(split + 1, close - split - 1), text.Substring(open + 1, split - open - 1));
                cursor = close + 1;
            }
        }

        /// <summary>Replaces every marker with its text label; text without markers is returned unchanged.</summary>
        public static string ToPlain(string text) => Convert(text, 0, rich: false);

        /// <summary>
        /// Converts marked text to BBCode: markers become <c>[img height=H]path[/img]</c> and every other
        /// character is escaped, so translated text containing brackets is never read as a tag.
        /// </summary>
        /// <param name="text">Marked or plain text.</param>
        /// <param name="height">Image height in pixels, usually a little above the font size.</param>
        public static string ToBbcode(string text, int height) => Convert(text, height, rich: true);

        /// <summary>Walks the string once, copying text and expanding markers either to images or to labels.</summary>
        private static string Convert(string text, int height, bool rich)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var output = new StringBuilder(text.Length + 32);
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                int split = c == Open ? text.IndexOf(Split, i + 1) : -1;
                int close = split > 0 ? text.IndexOf(Close, split + 1) : -1;
                if (close > 0)
                {
                    string path = text.Substring(i + 1, split - i - 1);
                    string label = text.Substring(split + 1, close - split - 1);
                    if (rich) output.Append("[img height=").Append(height).Append(']').Append(path).Append("[/img]");
                    else output.Append(label);
                    i = close + 1;
                    continue;
                }
                // A stray marker character (never produced by Mark) is dropped rather than shown.
                if (c is Open or Split or Close) { i++; continue; }
                if (rich && c == '[') output.Append("[lb]");
                else if (rich && c == ']') output.Append("[rb]");
                else output.Append(c);
                i++;
            }
            return output.ToString();
        }

    }
}
