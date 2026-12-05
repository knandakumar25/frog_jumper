using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>Reads the Godot scene text sections used by Phase 8 without requiring a running Godot Editor.</summary>
    internal sealed class GodotControlDocument
    {
        /// <summary>A single scene node or resource declaration, in its authored file order.</summary>
        internal sealed class Section
        {
            internal readonly string Kind;
            internal readonly Dictionary<string, string> Header = new(StringComparer.Ordinal);
            internal readonly Dictionary<string, string> Values = new(StringComparer.Ordinal);

            /// <summary>Decodes a header while keeping property values local to the declaration.</summary>
            internal Section(string kind, string header)
            {
                Kind = kind;
                foreach (Match part in Attributes.Matches(header))
                    Header[part.Groups[1].Value] = part.Groups[2].Success ? part.Groups[2].Value : part.Groups[3].Value;
            }

            /// <summary>Returns a header value with surrounding quotes removed.</summary>
            internal string Attribute(string name) => Decode(Header.GetValueOrDefault(name, ""));
        }

        private static readonly Regex SectionLine = new(@"^\[(gd_scene|gd_resource|ext_resource|sub_resource|resource|node|connection|editable)\b(.*)\]$");
        private static readonly Regex Attributes = new(@"(\w+)=(?:""((?:[^""\\]|\\.)*)""|((?:ExtResource\(""[^""]+""\)|[^\s]+)))");
        private static readonly Regex ReferenceCall = new(@"^(?:ExtResource|SubResource)\(""([^""]+)""\)$");
        private static readonly Regex Escapes = new(@"\\([""\\nrt])");
        internal readonly List<Section> Nodes = new();
        internal readonly Dictionary<string, string> External = new(StringComparer.Ordinal);
        internal readonly Dictionary<string, Section> SubResources = new(StringComparer.Ordinal);
        internal Dictionary<string, string> Properties { get; private set; } = new(StringComparer.Ordinal);

        /// <summary>Reads a scene or theme file, retaining property assignments and encoded resource references.</summary>
        internal static GodotControlDocument Read(string path)
        {
            var document = new GodotControlDocument();
            Section current = null;
            string multilineKey = null;
            string multilineValue = "";
            foreach (string line in File.ReadLines(path))
            {
                if (multilineKey != null)
                {
                    multilineValue += "\n" + line;
                    if (HasClosingQuote(line, 0))
                    {
                        current.Values[multilineKey] = multilineValue;
                        multilineKey = null;
                    }
                    continue;
                }
                Match header = SectionLine.Match(line);
                if (header.Success)
                {
                    current = new Section(header.Groups[1].Value, header.Groups[2].Value);
                    switch (current.Kind)
                    {
                        case "ext_resource": document.External.Add(current.Attribute("id"), current.Attribute("path")); break;
                        case "sub_resource": document.SubResources.Add(current.Attribute("id"), current); break;
                        case "resource": document.Properties = current.Values; break;
                        case "node": document.Nodes.Add(current); break;
                    }
                    continue;
                }
                int equals = line.IndexOf(" = ", StringComparison.Ordinal);
                if (current == null || equals <= 0) continue;
                string key = line.Substring(0, equals);
                string property = line.Substring(equals + 3);
                if (property.StartsWith("\"") && !HasClosingQuote(property, 1))
                {
                    multilineKey = key;
                    multilineValue = property;
                }
                else current.Values[key] = property;
            }
            if (multilineKey != null) throw new InvalidDataException($"{path}: unterminated value for {multilineKey}.");
            return document;
        }

        /// <summary>True if a string ends on this line without its last quote being escaped.</summary>
        private static bool HasClosingQuote(string value, int first)
        {
            for (int i = first; i < value.Length; i++)
            {
                if (value[i] == '\\') i++;
                else if (value[i] == '"') return true;
            }
            return false;
        }

        /// <summary>Returns the external resource path named by an ExtResource reference.</summary>
        internal string PathOf(string expression) => External.GetValueOrDefault(ReferenceId(expression), "");

        /// <summary>Returns the local resource named by a SubResource reference, or null when absent.</summary>
        internal Section Local(string expression) => SubResources.GetValueOrDefault(ReferenceId(expression));

        /// <summary>Extracts the declared identifier from a Godot resource reference.</summary>
        private static string ReferenceId(string expression) => ReferenceCall.Match(expression).Groups[1].Value;

        /// <summary>Decodes the string escapes used by the reference text properties.</summary>
        internal static string Decode(string value) => Escapes.Replace(
            value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"' ? value.Substring(1, value.Length - 2) : value, match =>
            match.Groups[1].Value switch { "n" => "\n", "r" => "\r", "t" => "\t", _ => match.Groups[1].Value });

        /// <summary>Reads a named scalar using the locale-independent Godot file format.</summary>
        internal static float Number(Dictionary<string, string> values, string name, float fallback = 0) =>
            float.TryParse(values.GetValueOrDefault(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float result)
                ? result : fallback;

        /// <summary>Reads a Vector2 or Vector2i expression, falling back when the property is absent.</summary>
        internal static Vector2 Vector(Dictionary<string, string> values, string name, Vector2 fallback = default)
        {
            float[] parts = Tuple(values.GetValueOrDefault(name, ""));
            return parts.Length == 2 ? new Vector2(parts[0], parts[1]) : fallback;
        }

        /// <summary>Reads a Godot Color expression in the project's gamma color space.</summary>
        internal static Color Tint(Dictionary<string, string> values, string name, Color fallback)
        {
            float[] parts = Tuple(values.GetValueOrDefault(name, ""));
            return parts.Length == 4 ? new Color(parts[0], parts[1], parts[2], parts[3]) : fallback;
        }

        /// <summary>Reads the comma-separated numbers between the constructor's parentheses.</summary>
        private static float[] Tuple(string value)
        {
            int open = value.IndexOf('(');
            int close = value.LastIndexOf(')');
            if (open < 0 || close <= open) return Array.Empty<float>();
            string[] parts = value.Substring(open + 1, close - open - 1).Split(',');
            var numbers = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]))
                    return Array.Empty<float>();
            return numbers;
        }
    }
}
