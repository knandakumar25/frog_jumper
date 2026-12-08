using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>
    /// One canvas vertex: a position in game pixels (origin top left, Y down) and an RGBA colour in 0..1 floats.
    /// The original sends canvas colours to the GPU as 32-bit floats, so the colour is not rounded to 8 bits here; a
    /// translucent tint such as alpha 0.9 would otherwise blend one level off.
    /// </summary>
    public readonly struct CanvasVertex
    {
        /// <summary>X in game pixels.</summary>
        public readonly float X;
        /// <summary>Y in game pixels (down is positive).</summary>
        public readonly float Y;
        /// <summary>Red, 0 to 1.</summary>
        public readonly float R;
        /// <summary>Green, 0 to 1.</summary>
        public readonly float G;
        /// <summary>Blue, 0 to 1.</summary>
        public readonly float B;
        /// <summary>Alpha, 0 to 1.</summary>
        public readonly float A;

        /// <summary>Texture U, 0 to 1 across the texture (unused for untextured shapes).</summary>
        public readonly float U;
        /// <summary>Texture V, 0 at the top of the image (the original convention).</summary>
        public readonly float Tv;

        /// <summary>Creates a vertex.</summary>
        public CanvasVertex(float x, float y, float r, float g, float b, float a, float u = 0f, float v = 0f) { X = x; Y = y; R = r; G = g; B = b; A = a; U = u; Tv = v; }
    }

    /// <summary>
    /// An RGBA colour in the original's non-linear (sRGB) space, held as 0..1 floats like the original's <c>Color</c>. Make one from
    /// 8-bit channels (<c>Color8</c>, hex colours) with the constructor, or from the original float channels with
    /// <see cref="FromFloat"/>, which keeps values such as 0.55 or alpha 0.9 unrounded.
    /// </summary>
    public readonly struct CanvasColor
    {
        /// <summary>Red, 0 to 1.</summary>
        public readonly float R;
        /// <summary>Green, 0 to 1.</summary>
        public readonly float G;
        /// <summary>Blue, 0 to 1.</summary>
        public readonly float B;
        /// <summary>Alpha, 0 to 1.</summary>
        public readonly float A;

        /// <summary>Creates a colour from 8-bit channels (each divided by 255, as the original's <c>Color8</c> does).</summary>
        public CanvasColor(byte r, byte g, byte b, byte a = 255) { R = r / 255f; G = g / 255f; B = b / 255f; A = a / 255f; }

        private CanvasColor(float r, float g, float b, float a, bool _) { R = r; G = g; B = b; A = a; }

        /// <summary>Creates a colour from the original float channels (<c>new Color(r, g, b, a)</c>), without rounding.</summary>
        public static CanvasColor FromFloat(float r, float g, float b, float a = 1f) => new CanvasColor(r, g, b, a, true);

        /// <summary>The same colour with alpha <paramref name="a"/> (0 to 1).</summary>
        public CanvasColor WithAlpha(float a) => new CanvasColor(R, G, B, a, true);
    }

    /// <summary>
    /// Triangles and lines produced by the canvas drawing functions, ready for a renderer. Engine-free:
    /// the Unity side only copies these vertices and indices into a <c>Mesh</c>.
    /// </summary>
    /// <remarks>Phase 5b. <see cref="Triangles"/> and <see cref="Lines"/> index into <see cref="Vertices"/>.</remarks>
    public sealed class AxCanvasMesh
    {
        /// <summary>All vertices, already transformed by the transform that was current when they were added.</summary>
        public readonly List<CanvasVertex> Vertices = new List<CanvasVertex>();

        /// <summary>Triangle list indices, three per triangle.</summary>
        public readonly List<int> Triangles = new List<int>();

        /// <summary>Line list indices, two per 1 px line.</summary>
        public readonly List<int> Lines = new List<int>();

        /// <summary>
        /// Draw order: consecutive index ranges, each all triangles or all lines. A renderer draws the runs in this
        /// order so overlapping shapes blend as they do in the original (command order).
        /// </summary>
        public readonly List<IndexRun> Runs = new List<IndexRun>();

        /// <summary>A range of <see cref="Triangles"/> or <see cref="Lines"/> that is drawn as one unit.</summary>
        public struct IndexRun
        {
            /// <summary>True for a line run (indexes <see cref="Lines"/>), false for a triangle run.</summary>
            public bool IsLines;
            /// <summary>First index in the matching list.</summary>
            public int Start;
            /// <summary>Number of indices.</summary>
            public int Count;
            /// <summary>The <c>app://</c> path of the texture this run samples, or null for flat colour.</summary>
            public string? Texture;
        }

        /// <summary>The texture new triangles are drawn with (null = none). Set by the canvas around textured draws.</summary>
        public string? CurrentTexture;

        /// <summary>Adds a vertex and returns its index.</summary>
        public int AddVertex(CanvasVertex v) { Vertices.Add(v); return Vertices.Count - 1; }

        /// <summary>Appends one triangle to the current triangle run (or starts one).</summary>
        public void AddTriangle(int a, int b, int c)
        {
            Extend(false);
            Triangles.Add(a); Triangles.Add(b); Triangles.Add(c);
            IndexRun r = Runs[Runs.Count - 1]; r.Count += 3; Runs[Runs.Count - 1] = r;
        }

        /// <summary>Appends one 1 px line to the current line run (or starts one).</summary>
        public void AddLine(int a, int b)
        {
            Extend(true);
            Lines.Add(a); Lines.Add(b);
            IndexRun r = Runs[Runs.Count - 1]; r.Count += 2; Runs[Runs.Count - 1] = r;
        }

        private void Extend(bool lines)
        {
            if (Runs.Count > 0 && Runs[Runs.Count - 1].IsLines == lines && Runs[Runs.Count - 1].Texture == CurrentTexture) return;
            Runs.Add(new IndexRun { IsLines = lines, Start = lines ? Lines.Count : Triangles.Count, Count = 0, Texture = CurrentTexture });
        }

        /// <summary>Clears everything for a redraw.</summary>
        public void Clear() { CurrentTexture = null; Vertices.Clear(); Triangles.Clear(); Lines.Clear(); Runs.Clear(); }
    }
}
