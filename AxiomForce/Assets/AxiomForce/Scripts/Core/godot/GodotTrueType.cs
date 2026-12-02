using System;
using System.Collections.Generic;

namespace AxiomForce.GodotCompat
{
    /// <summary>
    /// A small engine-free TrueType/OpenType reader that gives the numbers Godot's text layout needs for a font:
    /// units per em, vertical metrics, the glyph for a code point, horizontal advances, and pair kerning from the
    /// <c>GPOS</c> table (lookup type 2 pair adjustment, formats 1 and 2, also reached through extension lookups) or the
    /// old <c>kern</c> table. Outlines are not read: glyph pictures come from the platform's rasteriser.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 10. It reads <c>head</c>, <c>hhea</c>, <c>hmtx</c>, <c>maxp</c>, <c>cmap</c> (formats 4 and 12) and the
    /// pair-kerning parts of <c>GPOS</c>. Every kerning pair is looked up in all of the font's pair lookups in order and the
    /// first hit wins, which is what HarfBuzz does for a font with one <c>kern</c> feature. Script and language selection
    /// are not modelled (Noto Sans has one kerning set for Latin). Ligature substitution (<c>GSUB</c>) is not read.
    /// </remarks>
    public sealed class GodotTrueType
    {
        private readonly byte[] _d;
        private readonly Dictionary<string, (int off, int len)> _tables = new Dictionary<string, (int, int)>();
        private readonly int _numHMetrics;
        private readonly int _hmtx;
        private readonly List<int> _pairLookups = new List<int>();   // absolute offsets of PairPos subtables
        private readonly Dictionary<int, int> _cmap = new Dictionary<int, int>();
        private readonly Dictionary<(int, int), int> _kernCache = new Dictionary<(int, int), int>();

        /// <summary>Font units per em (<c>head.unitsPerEm</c>).</summary>
        public int UnitsPerEm { get; }

        /// <summary>Typographic ascent in font units (<c>hhea.ascender</c>).</summary>
        public int Ascender { get; }

        /// <summary>Typographic descent in font units, negative (<c>hhea.descender</c>).</summary>
        public int Descender { get; }

        /// <summary>Extra line gap in font units (<c>hhea.lineGap</c>).</summary>
        public int LineGap { get; }

        /// <summary>Number of glyphs (<c>maxp.numGlyphs</c>).</summary>
        public int GlyphCount { get; }

        /// <summary>Parses the font from its bytes; throws <see cref="FormatException"/> for data that is not a TrueType font.</summary>
        public GodotTrueType(byte[] data)
        {
            _d = data;
            int numTables = U16(4);
            for (int i = 0; i < numTables; i++)
            {
                int rec = 12 + i * 16;
                string tag = System.Text.Encoding.ASCII.GetString(_d, rec, 4);
                _tables[tag] = ((int)U32(rec + 8), (int)U32(rec + 12));
            }
            foreach (string need in new[] { "head", "hhea", "hmtx", "maxp", "cmap" })
                if (!_tables.ContainsKey(need)) throw new FormatException("TrueType table missing: " + need);
            UnitsPerEm = U16(_tables["head"].off + 18);
            Ascender = S16(_tables["hhea"].off + 4);
            Descender = S16(_tables["hhea"].off + 6);
            LineGap = S16(_tables["hhea"].off + 8);
            _numHMetrics = U16(_tables["hhea"].off + 34);
            _hmtx = _tables["hmtx"].off;
            GlyphCount = U16(_tables["maxp"].off + 4);
            ReadCmap();
            if (_tables.ContainsKey("GPOS")) ReadGposPairs();
        }

        /// <summary>The glyph index for a code point, 0 (the missing glyph) when the font has none.</summary>
        public int GlyphIndex(int codePoint) => _cmap.TryGetValue(codePoint, out int g) ? g : 0;

        /// <summary>True when the font has a glyph for the code point.</summary>
        public bool Has(int codePoint) => _cmap.ContainsKey(codePoint);

        /// <summary>The horizontal advance of a glyph in font units.</summary>
        public int AdvanceUnits(int glyph)
        {
            int i = glyph < _numHMetrics ? glyph : _numHMetrics - 1;
            return U16(_hmtx + i * 4);
        }

        /// <summary>The pair kerning between two glyphs in font units (negative pulls them together), 0 if none.</summary>
        public int KerningUnits(int left, int right)
        {
            if (_kernCache.TryGetValue((left, right), out int cached)) return cached;
            int v = 0;
            foreach (int sub in _pairLookups)
            {
                if (TryPair(sub, left, right, out int adj)) { v = adj; break; }
            }
            _kernCache[(left, right)] = v;
            return v;
        }

        // ---- outlines ----

        /// <summary>One outline point in font units; <see cref="On"/> is false for a quadratic control point.</summary>
        public readonly struct OutlinePoint
        {
            /// <summary>X in font units.</summary>
            public readonly float X;
            /// <summary>Y in font units (up is positive).</summary>
            public readonly float Y;
            /// <summary>True for an on-curve point.</summary>
            public readonly bool On;
            /// <summary>Creates a point.</summary>
            public OutlinePoint(float x, float y, bool on) { X = x; Y = y; On = on; }
        }

        /// <summary>
        /// The contours of a glyph (TrueType <c>glyf</c>), simple or composite (offset and scale components), in font units.
        /// An empty list means the glyph has no outline (space) or the font has no <c>glyf</c> table (CFF fonts are not read).
        /// </summary>
        public List<OutlinePoint[]> GlyphOutline(int glyph)
        {
            var result = new List<OutlinePoint[]>();
            if (_tables.ContainsKey("glyf") && _tables.ContainsKey("loca")) AppendGlyph(glyph, 1f, 0f, 0f, 1f, 0f, 0f, result, 0);
            return result;
        }

        private void AppendGlyph(int glyph, float a, float b, float c, float d, float dx, float dy, List<OutlinePoint[]> outList, int depth)
        {
            if (glyph < 0 || glyph >= GlyphCount || depth > 6) return;
            bool longLoca = S16(_tables["head"].off + 50) != 0;
            int loca = _tables["loca"].off;
            int start = longLoca ? (int)U32(loca + glyph * 4) : U16(loca + glyph * 2) * 2;
            int endO = longLoca ? (int)U32(loca + glyph * 4 + 4) : U16(loca + glyph * 2 + 2) * 2;
            if (endO <= start) return;
            int p = _tables["glyf"].off + start;
            int contours = S16(p);
            p += 10;
            if (contours >= 0)
            {
                var ends = new int[contours];
                for (int i = 0; i < contours; i++) { ends[i] = U16(p); p += 2; }
                int points = contours == 0 ? 0 : ends[contours - 1] + 1;
                p += 2 + U16(p);   // instructions
                var flags = new byte[points];
                for (int i = 0; i < points;)
                {
                    byte f = _d[p++]; flags[i++] = f;
                    if ((f & 8) != 0) { int rep = _d[p++]; while (rep-- > 0 && i < points) flags[i++] = f; }
                }
                var xs = new int[points]; var ys = new int[points];
                int v = 0;
                for (int i = 0; i < points; i++)
                {
                    byte f = flags[i];
                    if ((f & 2) != 0) { int dv = _d[p++]; v += (f & 16) != 0 ? dv : -dv; }
                    else if ((f & 16) == 0) { v += S16(p); p += 2; }
                    xs[i] = v;
                }
                v = 0;
                for (int i = 0; i < points; i++)
                {
                    byte f = flags[i];
                    if ((f & 4) != 0) { int dv = _d[p++]; v += (f & 32) != 0 ? dv : -dv; }
                    else if ((f & 32) == 0) { v += S16(p); p += 2; }
                    ys[i] = v;
                }
                int s0 = 0;
                for (int ci = 0; ci < contours; ci++)
                {
                    var pts = new OutlinePoint[ends[ci] - s0 + 1];
                    for (int i = s0; i <= ends[ci]; i++)
                        pts[i - s0] = new OutlinePoint(a * xs[i] + c * ys[i] + dx, b * xs[i] + d * ys[i] + dy, (flags[i] & 1) != 0);
                    outList.Add(pts);
                    s0 = ends[ci] + 1;
                }
                return;
            }
            // Composite: components with an offset and an optional scale or 2 x 2 matrix.
            int more;
            do
            {
                int fl = U16(p), gi = U16(p + 2); p += 4;
                float ox, oy;
                if ((fl & 1) != 0) { ox = S16(p); oy = S16(p + 2); p += 4; } else { ox = (sbyte)_d[p]; oy = (sbyte)_d[p + 1]; p += 2; }
                if ((fl & 2) == 0) { ox = 0; oy = 0; }   // point-matching components are not supported
                float ma = 1, mb = 0, mc = 0, md = 1;
                if ((fl & 8) != 0) { ma = md = S16(p) / 16384f; p += 2; }
                else if ((fl & 0x40) != 0) { ma = S16(p) / 16384f; md = S16(p + 2) / 16384f; p += 4; }
                else if ((fl & 0x80) != 0) { ma = S16(p) / 16384f; mb = S16(p + 2) / 16384f; mc = S16(p + 4) / 16384f; md = S16(p + 6) / 16384f; p += 8; }
                AppendGlyph(gi, a * ma + c * mb, b * ma + d * mb, a * mc + c * md, b * mc + d * md, a * ox + c * oy + dx, b * ox + d * oy + dy, outList, depth + 1);
                more = fl & 0x20;
            } while (more != 0);
        }

        // ---- cmap ------------------------------------------------------------------------------------------------

        private void ReadCmap()
        {
            int c = _tables["cmap"].off;
            int n = U16(c + 2);
            int best = -1, bestScore = -1;
            for (int i = 0; i < n; i++)
            {
                int plat = U16(c + 4 + i * 8), enc = U16(c + 6 + i * 8);
                int off = c + (int)U32(c + 8 + i * 8);
                int fmt = U16(off);
                int score = (plat == 3 && enc == 10 && fmt == 12) ? 4 : (plat == 0 && fmt == 12) ? 3 : (plat == 3 && enc == 1 && fmt == 4) ? 2 : (plat == 0 && fmt == 4) ? 1 : -1;
                if (score > bestScore) { bestScore = score; best = off; }
            }
            if (best < 0) throw new FormatException("TrueType font has no usable cmap");
            if (U16(best) == 12)
            {
                uint groups = U32(best + 12);
                for (uint g = 0; g < groups; g++)
                {
                    int p = best + 16 + (int)g * 12;
                    uint start = U32(p), end = U32(p + 4), gid = U32(p + 8);
                    for (uint ch = start; ch <= end && ch - start < 0x20000; ch++) _cmap[(int)ch] = (int)(gid + (ch - start));
                }
            }
            else
            {
                int segX2 = U16(best + 6);
                int endP = best + 14, startP = endP + segX2 + 2, deltaP = startP + segX2, rangeP = deltaP + segX2;
                for (int s = 0; s < segX2 / 2; s++)
                {
                    int end = U16(endP + s * 2), start = U16(startP + s * 2), delta = S16(deltaP + s * 2), range = U16(rangeP + s * 2);
                    for (int ch = start; ch <= end && ch != 0xFFFF; ch++)
                    {
                        int gid;
                        if (range == 0) gid = (ch + delta) & 0xFFFF;
                        else
                        {
                            int gp = rangeP + s * 2 + range + (ch - start) * 2;
                            int raw = U16(gp);
                            gid = raw == 0 ? 0 : (raw + delta) & 0xFFFF;
                        }
                        if (gid != 0) _cmap[ch] = gid;
                    }
                }
            }
        }

        // ---- GPOS pair adjustment --------------------------------------------------------------------------------

        private void ReadGposPairs()
        {
            int g = _tables["GPOS"].off;
            int lookupList = g + U16(g + 8);
            int n = U16(lookupList);
            for (int i = 0; i < n; i++)
            {
                int lookup = lookupList + U16(lookupList + 2 + i * 2);
                int type = U16(lookup);
                int subCount = U16(lookup + 4);
                for (int s = 0; s < subCount; s++)
                {
                    int sub = lookup + U16(lookup + 6 + s * 2);
                    int t = type;
                    if (t == 9) { t = U16(sub + 2); sub += (int)U32(sub + 4); }   // extension lookup
                    if (t == 2) _pairLookups.Add(sub);
                }
            }
        }

        /// <summary>Reads the first value record's x advance for a glyph pair from one PairPos subtable.</summary>
        private bool TryPair(int sub, int left, int right, out int adj)
        {
            adj = 0;
            int format = U16(sub);
            int cov = sub + U16(sub + 2);
            int vf1 = U16(sub + 4), vf2 = U16(sub + 6);
            int ci = CoverageIndex(cov, left);
            if (ci < 0) return false;
            int size1 = ValueSize(vf1), size2 = ValueSize(vf2);
            if (format == 1)
            {
                int pairSetCount = U16(sub + 8);
                if (ci >= pairSetCount) return false;
                int ps = sub + U16(sub + 10 + ci * 2);
                int count = U16(ps);
                int rec = 2 + size1 + size2;   // second glyph id plus both value records
                for (int i = 0; i < count; i++)
                {
                    int p = ps + 2 + i * (rec == 0 ? 2 : rec);
                    if (U16(p) == right) { adj = XAdvance(p + 2, vf1); return true; }
                }
                return false;
            }
            if (format == 2)
            {
                int cd1 = sub + U16(sub + 8), cd2 = sub + U16(sub + 10);
                int c1Count = U16(sub + 12), c2Count = U16(sub + 14);
                int c1 = ClassOf(cd1, left), c2 = ClassOf(cd2, right);
                if (c1 >= c1Count || c2 >= c2Count) return false;
                int recSize = size1 + size2;
                int p = sub + 16 + (c1 * c2Count + c2) * recSize;
                adj = XAdvance(p, vf1);
                return adj != 0 || (vf1 & 4) != 0 ? adj != 0 : false;   // a zero class pair means "no kerning here", keep looking
            }
            return false;
        }

        private static int ValueSize(int format) { int n = 0; for (int b = 0; b < 8; b++) if ((format & (1 << b)) != 0) n++; return n * 2; }

        /// <summary>The XAdvance (bit 2) value of a value record, 0 when the record does not have one.</summary>
        private int XAdvance(int p, int format)
        {
            if ((format & 4) == 0) return 0;
            int skip = 0;
            if ((format & 1) != 0) skip += 2;
            if ((format & 2) != 0) skip += 2;
            return S16(p + skip);
        }

        private int CoverageIndex(int cov, int glyph)
        {
            int fmt = U16(cov);
            if (fmt == 1)
            {
                int n = U16(cov + 2);
                int lo = 0, hi = n - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2, v = U16(cov + 4 + mid * 2);
                    if (v == glyph) return mid;
                    if (v < glyph) lo = mid + 1; else hi = mid - 1;
                }
                return -1;
            }
            int rc = U16(cov + 2);
            for (int i = 0; i < rc; i++)
            {
                int p = cov + 4 + i * 6;
                int s = U16(p), e = U16(p + 2), si = U16(p + 4);
                if (glyph >= s && glyph <= e) return si + (glyph - s);
            }
            return -1;
        }

        private int ClassOf(int cd, int glyph)
        {
            int fmt = U16(cd);
            if (fmt == 1)
            {
                int start = U16(cd + 2), n = U16(cd + 4);
                int i = glyph - start;
                return i >= 0 && i < n ? U16(cd + 6 + i * 2) : 0;
            }
            int rc = U16(cd + 2);
            for (int i = 0; i < rc; i++)
            {
                int p = cd + 4 + i * 6;
                if (glyph >= U16(p) && glyph <= U16(p + 2)) return U16(p + 4);
            }
            return 0;
        }

        // ---- big-endian readers ----------------------------------------------------------------------------------

        private int U16(int o) => (_d[o] << 8) | _d[o + 1];
        private int S16(int o) => (short)((_d[o] << 8) | _d[o + 1]);
        private uint U32(int o) => ((uint)_d[o] << 24) | ((uint)_d[o + 1] << 16) | ((uint)_d[o + 2] << 8) | _d[o + 3];
    }
}
