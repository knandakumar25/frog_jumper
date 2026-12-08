using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AxiomForce
{
    /// <summary>Reads the original original translation sheets and resolves reviewed source aliases.</summary>
    public sealed class TranslationTable
    {
        private readonly Dictionary<string, Dictionary<string, string>> _direct = new(StringComparer.Ordinal);
        private readonly IReadOnlyDictionary<string, string> _aliases;

        /// <summary>Loads the main sheet followed by the prompt sheet, which wins the single overlapping key.</summary>
        public TranslationTable(string main, string prompts, IReadOnlyDictionary<string, string> aliases)
        {
            _aliases = aliases;
            Load(main);
            Load(prompts);
        }

        /// <summary>Looks up each authored locale, then the English fallback used by TranslationServer.</summary>
        public string Translate(string language, string source) =>
            InLanguage(language, source) ?? InLanguage("english", source) ?? source;

        /// <summary>Returns the union of direct keys and reviewed aliases for parity checks.</summary>
        public IEnumerable<string> Keys => _direct.Values.SelectMany(sheet => sheet.Keys)
            .Concat(_aliases.Keys).Distinct(StringComparer.Ordinal);

        /// <summary>Direct entries win. Alias targets must be real, nonblank translations.</summary>
        private string? InLanguage(string language, string source)
        {
            if (!_direct.TryGetValue(language, out var entries)) return null;
            if (entries.TryGetValue(source, out string direct)) return direct;
            return _aliases.TryGetValue(source, out string key) && entries.TryGetValue(key, out var alias) &&
                   !string.IsNullOrWhiteSpace(alias) ? alias : null;
        }

        /// <summary>Reads complete CSV records, keeping whitespace and decoding the original CSV translation escapes.</summary>
        private void Load(string csv)
        {
            using var rows = ReadRows(csv.TrimStart('\uFEFF').Replace("\r\n", "\n")).GetEnumerator();
            if (!rows.MoveNext()) return;
            string[] headers = rows.Current;
            var columns = new Dictionary<string, string>[headers.Length];
            for (int i = 1; i < headers.Length; i++)
            {
                if (!_direct.TryGetValue(headers[i], out var values))
                    _direct.Add(headers[i], values = new(StringComparer.Ordinal));
                columns[i] = values;
            }
            while (rows.MoveNext())
            {
                string[] row = rows.Current;
                if (row[0].Length == 0) continue;
                for (int i = 1; i < Math.Min(row.Length, columns.Length); i++)
                    if (row[i].Length != 0) columns[i][row[0]] = Unescape(row[i]);
            }
        }

        /// <summary>Implements the C-style escapes enabled for translated cells by the original's CSV import settings.</summary>
        private static string Unescape(string text)
        {
            if (!text.Contains('\\')) return text;
            var value = new StringBuilder(text.Length);
            using var reader = new StringReader(text);
            while (reader.Read() is int code && code >= 0)
            {
                if (code != '\\') { value.Append((char)code); continue; }
                char next = (char)reader.Peek();
                char decoded = next switch
                {
                    'n' => '\n', 'r' => '\r', 't' => '\t', 'a' => '\a', 'b' => '\b',
                    'f' => '\f', 'v' => '\v', '\\' => '\\', '"' => '"', '\'' => '\'', _ => '\0'
                };
                if (decoded == '\0') { value.Append('\\'); continue; }
                reader.Read();
                value.Append(decoded);
            }
            return value.ToString();
        }

        /// <summary>Splits on commas and line feeds outside quotes and preserves embedded newlines and doubled quotes.</summary>
        private static IEnumerable<string[]> ReadRows(string csv)
        {
            var fields = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (c == '"' && (quoted || field.Length == 0))
                {
                    if (quoted && i + 1 < csv.Length && csv[i + 1] == '"') { field.Append(c); i++; }
                    else quoted = !quoted;
                    continue;
                }
                if (quoted || c != ',' && c != '\n') { field.Append(c); continue; }
                fields.Add(field.ToString());
                field.Clear();
                if (c != '\n') continue;
                yield return fields.ToArray();
                fields.Clear();
            }
            if (fields.Count == 0 && field.Length == 0) yield break;
            fields.Add(field.ToString());
            yield return fields.ToArray();
        }
    }
}
