using System;
using System.Collections.Generic;
using System.Text;

namespace AxiomForce
{
    /// <summary>
    /// Converts logical Unicode Arabic letters into contextual Arabic Presentation Forms-B
    /// glyphs so TextMeshPro (which lacks HarfBuzz shaping) renders joined Arabic text.
    /// </summary>
    public static class ArabicShaper
    {
        // Each entry maps a base Arabic code point to (Isolated, Final, Initial, Medial).
        // Zero means that contextual form does not exist (non-left-joining letters).
        private static readonly Dictionary<char, (char Isolated, char Final, char Initial, char Medial)> Forms = new()
        {
            ['\u0621'] = ('\uFE80', '\0', '\0', '\0'),         // Hamza
            ['\u0622'] = ('\uFE81', '\uFE82', '\0', '\0'),     // Alef Madda
            ['\u0623'] = ('\uFE83', '\uFE84', '\0', '\0'),     // Alef Hamza Above
            ['\u0624'] = ('\uFE85', '\uFE86', '\0', '\0'),     // Waw Hamza
            ['\u0625'] = ('\uFE87', '\uFE88', '\0', '\0'),     // Alef Hamza Below
            ['\u0626'] = ('\uFE89', '\uFE8A', '\uFE8B', '\uFE8C'), // Yeh Hamza
            ['\u0627'] = ('\uFE8D', '\uFE8E', '\0', '\0'),     // Alef
            ['\u0628'] = ('\uFE8F', '\uFE90', '\uFE91', '\uFE92'), // Beh
            ['\u0629'] = ('\uFE93', '\uFE94', '\0', '\0'),     // Teh Marbuta
            ['\u062A'] = ('\uFE95', '\uFE96', '\uFE97', '\uFE98'), // Teh
            ['\u062B'] = ('\uFE99', '\uFE9A', '\uFE9B', '\uFE9C'), // Theh
            ['\u062C'] = ('\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0'), // Jeem
            ['\u062D'] = ('\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4'), // Hah
            ['\u062E'] = ('\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8'), // Khah
            ['\u062F'] = ('\uFEA9', '\uFEAA', '\0', '\0'),     // Dal
            ['\u0630'] = ('\uFEAB', '\uFEAC', '\0', '\0'),     // Thal
            ['\u0631'] = ('\uFEAD', '\uFEAE', '\0', '\0'),     // Reh
            ['\u0632'] = ('\uFEAF', '\uFEB0', '\0', '\0'),     // Zain
            ['\u0633'] = ('\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4'), // Seen
            ['\u0634'] = ('\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8'), // Sheen
            ['\u0635'] = ('\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC'), // Sad
            ['\u0636'] = ('\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0'), // Dad
            ['\u0637'] = ('\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4'), // Tah
            ['\u0638'] = ('\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8'), // Zah
            ['\u0639'] = ('\uFEC9', '\uFECA', '\uFECB', '\uFECC'), // Ain
            ['\u063A'] = ('\uFECD', '\uFECE', '\uFECF', '\uFED0'), // Ghain
            ['\u0640'] = ('\u0640', '\u0640', '\u0640', '\u0640'), // Tatweel
            ['\u0641'] = ('\uFED1', '\uFED2', '\uFED3', '\uFED4'), // Feh
            ['\u0642'] = ('\uFED5', '\uFED6', '\uFED7', '\uFED8'), // Qaf
            ['\u0643'] = ('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC'), // Kaf
            ['\u0644'] = ('\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0'), // Lam
            ['\u0645'] = ('\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4'), // Meem
            ['\u0646'] = ('\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8'), // Noon
            ['\u0647'] = ('\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC'), // Heh
            ['\u0648'] = ('\uFEED', '\uFEEE', '\0', '\0'),     // Waw
            ['\u0649'] = ('\uFEEF', '\uFEF0', '\0', '\0'),     // Alef Maksura
            ['\u064A'] = ('\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4'), // Yeh
        };

        private static readonly Dictionary<char, (char Isolated, char Final)> LamAlef = new()
        {
            ['\u0622'] = ('\uFEF5', '\uFEF6'), // Lam + Alef Madda
            ['\u0623'] = ('\uFEF7', '\uFEF8'), // Lam + Alef Hamza Above
            ['\u0625'] = ('\uFEF9', '\uFEFA'), // Lam + Alef Hamza Below
            ['\u0627'] = ('\uFEFB', '\uFEFC'), // Lam + Alef
        };

        /// <summary>
        /// Shapes Arabic letters in <paramref name="text"/> into contextual Presentation Forms-B.
        /// Set <paramref name="reverseArabicRuns"/> to <c>true</c> when displaying inside an LTR
        /// <c>TMP_Text</c> (<c>isRightToLeftText == false</c>), and <c>false</c> when TMP itself
        /// reverses the string (<c>isRightToLeftText == true</c>).
        /// </summary>
        public static string Shape(string? text, bool reverseArabicRuns = false)
        {
            if (string.IsNullOrEmpty(text) || !ContainsArabic(text))
                return text ?? string.Empty;

            var output = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char current = text[i];
                if (IsTransparent(current) || !Forms.TryGetValue(current, out var form))
                {
                    output.Append(current);
                    continue;
                }

                // Combine Lam + optional tashkeel + Alef into a single Lam-Alef ligature.
                if (current == '\u0644')
                {
                    int alefIndex = NextNonTransparentIndex(text, i + 1);
                    if (alefIndex >= 0 && LamAlef.TryGetValue(text[alefIndex], out var ligature))
                    {
                        bool prevConnects = ConnectsLeft(PreviousNonTransparent(text, i - 1));
                        output.Append(prevConnects ? ligature.Final : ligature.Isolated);
                        for (int t = i + 1; t < alefIndex; t++) output.Append(text[t]);
                        i = alefIndex;
                        continue;
                    }
                }

                bool joinPrev = ConnectsLeft(PreviousNonTransparent(text, i - 1)) && form.Final != '\0';
                bool joinNext = ConnectsRight(NextNonTransparent(text, i + 1)) && form.Initial != '\0';

                char shaped = (joinPrev, joinNext) switch
                {
                    (true, true) => form.Medial != '\0' ? form.Medial : form.Final,
                    (true, false) => form.Final,
                    (false, true) => form.Initial,
                    (false, false) => form.Isolated
                };
                output.Append(shaped);
            }

            string result = output.ToString();
            return reverseArabicRuns ? ReverseArabicRuns(result) : result;
        }

        private static bool ContainsArabic(string text)
        {
            foreach (char c in text)
                if (c >= '\u0600' && c <= '\u06FF')
                    return true;
            return false;
        }

        private static bool IsTransparent(char c) =>
            (c >= '\u064B' && c <= '\u065F') || c == '\u0670';

        private static int NextNonTransparentIndex(string text, int start)
        {
            for (int i = start; i < text.Length; i++)
                if (!IsTransparent(text[i]))
                    return i;
            return -1;
        }

        private static char PreviousNonTransparent(string text, int start)
        {
            for (int i = start; i >= 0; i--)
                if (!IsTransparent(text[i]))
                    return text[i];
            return '\0';
        }

        private static char NextNonTransparent(string text, int start)
        {
            int idx = NextNonTransparentIndex(text, start);
            return idx >= 0 ? text[idx] : '\0';
        }

        private static bool ConnectsLeft(char c) =>
            Forms.TryGetValue(c, out var form) && form.Initial != '\0';

        private static bool ConnectsRight(char c) =>
            Forms.TryGetValue(c, out var form) && form.Final != '\0';

        private static bool IsArabicGlyph(char c) =>
            (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFE70' && c <= '\uFEFF');

        private static string ReverseArabicRuns(string text)
        {
            char[] chars = text.ToCharArray();
            int i = 0;
            while (i < chars.Length)
            {
                if (!IsArabicGlyph(chars[i]))
                {
                    i++;
                    continue;
                }

                int start = i;
                int end = i;
                while (i < chars.Length)
                {
                    if (IsArabicGlyph(chars[i]))
                    {
                        end = i;
                        i++;
                    }
                    else if (chars[i] == ' ' && i + 1 < chars.Length && IsArabicGlyph(chars[i + 1]))
                    {
                        i++;
                    }
                    else
                    {
                        break;
                    }
                }

                Array.Reverse(chars, start, end - start + 1);
            }
            return new string(chars);
        }
    }
}
