using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>
    /// One tracked node's state for one tick, in Godot's units, in the shape of the Godot recorder's
    /// <c>trace.jsonl</c> entries (<c>ParityRecorder.gd</c>, <c>_collect</c> and <c>_node2d</c>).
    /// </summary>
    public sealed class ParityTraceNode
    {
        /// <summary>Godot class name: <c>Area2D</c>, <c>Camera2D</c>, <c>CharacterBody2D</c>, <c>AnimatedSprite2D</c> or <c>CanvasLayer</c>.</summary>
        public string Type = "Node2D";

        /// <summary>Path from the scene root, the same string Godot's <c>get_path_to</c> gives (no leading slash).</summary>
        public string Path = "";

        /// <summary>Global position in Godot pixels (origin top left, Y down).</summary>
        public Vector2 Pos;

        /// <summary>Global rotation in radians, clockwise positive as in Godot.</summary>
        public float Rot;

        /// <summary>Global scale.</summary>
        public Vector2 Scale = Vector2.one;

        /// <summary>Godot's <c>is_visible_in_tree</c>.</summary>
        public bool Visible = true;

        /// <summary>Extra fields by key (<c>vel</c>, <c>floor</c>, <c>cam</c>, <c>anim</c>, ...); values are bool, int, float, string or Vector2.</summary>
        public readonly SortedDictionary<string, object> Extra = new(StringComparer.Ordinal);
    }

    /// <summary>Anything that appears in the trace. The smoke twin uses <see cref="ParityNode2D"/>; later phases implement it on the Godot node wrappers.</summary>
    public interface IParityTrackable
    {
        /// <summary>Fills <paramref name="node"/> with this object's current state.</summary>
        void Describe(ParityTraceNode node);
    }

    /// <summary>
    /// A stand-in tracked node for harness test scenes: reports its Transform in Godot pixels plus a visibility flag.
    /// </summary>
    public sealed class ParityNode2D : MonoBehaviour, IParityTrackable
    {
        /// <summary>Godot class name to report.</summary>
        public string TypeName = "Area2D";

        /// <summary>Path from the scene root to report.</summary>
        public string ParityPath = "";

        /// <summary>This node's own <c>visible</c> flag; the reported value also needs every parent visible.</summary>
        public bool Visible = true;

        /// <summary>Optional callback that adds extra fields (for example the camera's zoom).</summary>
        public Action<ParityTraceNode>? Extra;

        /// <inheritdoc />
        public void Describe(ParityTraceNode node)
        {
            node.Type = TypeName;
            node.Path = ParityPath;
            var p = GodotSpace.PointToGodot(transform.position.x, transform.position.y);
            node.Pos = new Vector2(p.X, p.Y);
            // Unity's Z rotation is counter-clockwise in a Y-up world; Godot's is clockwise in a Y-down world: same visual angle, opposite sign.
            node.Rot = -Mathf.DeltaAngle(0f, transform.eulerAngles.z) * Mathf.Deg2Rad;
            node.Scale = new Vector2(transform.lossyScale.x, transform.lossyScale.y);
            bool visible = Visible;
            for (var t = transform.parent; visible && t != null; t = t.parent)
                if (t.TryGetComponent<ParityNode2D>(out var parent) && !parent.Visible) visible = false;
            node.Visible = visible;
            Extra?.Invoke(node);
        }
    }

    /// <summary>Writes trace lines in the exact shape and rounding of the Godot recorder (positions to 0.001, rotation to 0.0001).</summary>
    public static class ParityTraceWriter
    {
        /// <summary>One <c>trace.jsonl</c> line: <c>{"f":tick,"n":[node,...]}</c>.</summary>
        public static string Line(int tick, IReadOnlyList<ParityTraceNode> nodes)
        {
            var sb = new StringBuilder(256);
            sb.Append("{\"f\":").Append(tick).Append(",\"n\":[");
            for (int i = 0; i < nodes.Count; i++)
            {
                if (i > 0) sb.Append(',');
                Node(sb, nodes[i]);
            }
            return sb.Append("]}").ToString();
        }

        /// <summary>Appends one node object. CanvasLayer nodes carry only layer and visibility, like Godot's.</summary>
        private static void Node(StringBuilder sb, ParityTraceNode n)
        {
            sb.Append("{\"t\":\"").Append(n.Type).Append("\",\"p\":\"").Append(Escape(n.Path)).Append('"');
            if (n.Type != "CanvasLayer")
            {
                sb.Append(",\"pos\":").Append(Vec(n.Pos, 0.001));
                sb.Append(",\"rot\":").Append(Num(n.Rot, 0.0001));
                sb.Append(",\"scl\":").Append(Vec(n.Scale, 0.001));
            }
            sb.Append(",\"vis\":").Append(n.Visible ? "true" : "false");
            foreach (var kv in n.Extra)
            {
                sb.Append(",\"").Append(kv.Key).Append("\":");
                switch (kv.Value)
                {
                    case bool b: sb.Append(b ? "true" : "false"); break;
                    case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                    case float f: sb.Append(Num(f, 0.001)); break;
                    case Vector2 v: sb.Append(Vec(v, 0.001)); break;
                    default: sb.Append('"').Append(Escape(Convert.ToString(kv.Value, CultureInfo.InvariantCulture) ?? "")).Append('"'); break;
                }
            }
            sb.Append('}');
        }

        /// <summary>A number rounded to a multiple of <paramref name="step"/> (Godot's <c>snappedf</c>), in invariant culture, shortest form.</summary>
        public static string Num(float value, double step)
        {
            // Godot snappedf: floor(value / step + 0.5) * step, in double with the GDScript literal step.
            double snapped = Math.Floor(value / step + 0.5) * step;
            return Math.Round(snapped, 6).ToString("R", CultureInfo.InvariantCulture);
        }

        /// <summary>A two-number JSON array.</summary>
        public static string Vec(Vector2 v, double step) => "[" + Num(v.x, step) + "," + Num(v.y, step) + "]";

        /// <summary>Escapes a string for JSON (paths and names only: quote and backslash).</summary>
        public static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
