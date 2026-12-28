using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-27（指示：Phase 4 段1 その2a）：岬の崖の、彫り方の数字（ここの1か所）。長さはドット。割れ目・面の作りは、試し7（CliffRelief）と同じ考え方で、入隅・辺ごとの上限・上の縁の削れ・大きい丸みを足した。
    /// </summary>
    public sealed class CapeCarveRule
    {
        /// <summary>割れ目で囲まれた区画の大きさ（ねらい）と、いちばん大きい幅・高さ。割れ目：溝の幅の半分、深さ。区画の前後のずれ、傾き、角の点のずれ。2つの面に折る角度と割合。</summary>
        public float small = 25f, large = 46f, maxW = 40f, maxH = 54f, half = 0.55f, deep0 = 0.25f, deep1 = 0.6f, shift = 0.7f, tilt = 0.07f, bend = 2.2f, fold0 = 5f, fold1 = 15f, fold = 0.6f;
        /// <summary>波のえぐれ、上の縁を奥へ下げる量、張り出しの間の谷の深さ（となりの前の面から。小さい方〜大きい方）、谷の左右のゆれ。</summary>
        public float notch = 19f, rim = 3f, hollow0 = 33f, hollow1 = 46f, sway = 13f;
        /// <summary>外へ出ている角の丸み：波の帯、上と風の側、そのほか。</summary>
        public float wave = 11f, high = 7f, other = 4f;
        /// <summary>陰影の向きを、となりの区画と、どれだけならすか（0＝平らな板、1＝全部ならす）。</summary>
        public float round = 0.7f;
        /// <summary>張り出しの頭を、低く削る割合（風の面、そのほか）。</summary>
        public float lowWind = 0.54f, lowCalm = 0.36f;
        /// <summary>絵：割れ目の線の色（暗い順の割合）、区画ごとの明るさの差。</summary>
        public float line = 0.28f, vary = 0.11f;
        /// <summary>裏の辺（固定アングルから見えない所）の、軽い作り。</summary>
        public static CapeCarveRule Light() => new CapeCarveRule { small = 46f, large = 80f, maxW = 80f, maxH = 104f, fold = 0.35f, bend = 4f, wave = 5f, high = 4f, other = 3f };
    }

    /// <summary>段の縁の線：多角形の辺をつなぎ、出隅も入隅も、弧で丸めた道のり s（ドット）。z は、線から外へ。局所の座標 L＝（画面の右、高さ、手前）。</summary>
    public sealed class CapeLine
    {
        public struct Corner { public float s, turn, arc; }
        struct Seg { public float s0, len, r, sg; public Vector2 a, o; public int e; }
        readonly List<Seg> seg = new List<Seg>(); public readonly List<Corner> corners = new List<Corner>(); public readonly float Length;
        static Vector2 Rot(Vector2 v, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }
        /// <summary>p：点（人の背丈＝1）。edge：それぞれの辺の、段の多角形での番号（段の中に隠れる辺は 99）。</summary>
        public CapeLine(IList<Vector2> p, int[] edge, float convex, float concave)
        {
            int n = p.Count; var q = p.Select(v => v * P.Person).ToArray(); var t = new Vector2[n - 1]; var l = new float[n - 1]; for (int i = 0; i < n - 1; i++) { var d = q[i + 1] - q[i]; l[i] = d.magnitude; t[i] = d / l[i]; }
            var cut = new float[n]; var rad = new float[n]; var turn = new float[n]; for (int j = 1; j < n - 1; j++) { turn[j] = Mathf.Atan2(t[j - 1].x * t[j].y - t[j - 1].y * t[j].x, Vector2.Dot(t[j - 1], t[j])); float a = Mathf.Abs(turn[j]); if (a < 0.035f) continue; float k = Mathf.Tan(a * 0.5f); rad[j] = Mathf.Min(turn[j] > 0 ? convex : concave, 0.46f * Mathf.Min(l[j - 1], l[j]) / k); cut[j] = rad[j] * k; }
            float s = 0; for (int i = 0; i < n - 1; i++)
            {
                var o = new Vector2(t[i].y, -t[i].x); float len = l[i] - cut[i] - cut[i + 1]; seg.Add(new Seg { s0 = s, len = len, a = q[i] + t[i] * cut[i], o = o, e = edge[i] }); s += len; int j = i + 1;
                if (j < n - 1 && rad[j] > 0) { float arc = rad[j] * Mathf.Abs(turn[j]); corners.Add(new Corner { s = s + arc * 0.5f, turn = turn[j] * Mathf.Rad2Deg, arc = arc }); seg.Add(new Seg { s0 = s, len = arc, a = q[j] - t[i] * cut[j], o = o, r = rad[j], sg = Mathf.Sign(turn[j]), e = edge[i] | edge[i + 1] << 8 }); s += arc; }
            }
            Length = s;
        }
        Seg Find(float s) { for (int i = seg.Count - 1; i > 0; i--) if (s >= seg[i].s0) return seg[i]; return seg[0]; }
        /// <summary>道のり s の所の、線の上の点（ドット）、外の向き、辺の番号。</summary>
        public void Read(float s, out Vector2 p, out Vector2 o, out int e) { var k = Find(s); float d = s - k.s0; if (k.r <= 0f) { o = k.o; p = k.a + new Vector2(-o.y, o.x) * d; e = k.e; } else { o = Rot(k.o, k.sg * d / k.r); p = k.a - k.o * (k.sg * k.r) + o * (k.sg * k.r); e = d < k.len * 0.5f ? k.e & 255 : k.e >> 8; } }
        public Vector3 Map(float s, float y, float z) { Read(s, out var p, out var o, out _); p += o * z; return new Vector3(p.x, y, -p.y); }
        public Vector3 Out(float s) { Read(s, out _, out var o, out _); return new Vector3(o.x, 0f, -o.y); }
        /// <summary>割り付けの点（ドット）→ 道のり s と、線から外への距離 z。</summary>
        public Vector2 Unmap(Vector2 p)
        {
            float bs = 0, bz = 1e9f; for (int i = 0; i < seg.Count; i++)
            {
                var k = seg[i]; float s, z; if (k.r <= 0f) { var t = new Vector2(-k.o.y, k.o.x); float d = Vector2.Dot(p - k.a, t); if (d < 0f && i > 0 || d > k.len && i < seg.Count - 1) { d = Mathf.Clamp(d, 0f, k.len); float far = (p - k.a - t * d).magnitude + 0.5f; if (far < Mathf.Abs(bz)) { bz = Vector2.Dot(p - k.a, k.o) < 0f ? -far : far; bs = k.s0 + d; } continue; } s = k.s0 + d; z = Vector2.Dot(p - k.a, k.o); }
                else { var c = k.a - k.o * (k.sg * k.r); var v = p - c; float g = Mathf.Atan2(k.o.x * v.y * k.sg - k.o.y * v.x * k.sg, Vector2.Dot(k.o, v) * k.sg) * k.sg; if (g < 0f || g * k.r > k.len) continue; s = k.s0 + g * k.r; z = k.sg > 0f ? v.magnitude - k.r : k.r - v.magnitude; }
                if (Mathf.Abs(z) < Mathf.Abs(bz)) { bz = z; bs = s; }
            }
            return new Vector2(bs, bz);
        }
        public static Vector3 World(Vector3 l) => (P.R * l.x - P.F * l.z + Vector3.up * l.y) * P.D;
        public static Vector3 WorldDir(Vector3 n) => P.R * n.x - P.F * n.z + Vector3.up * n.y;
    }

    /// <summary>張り出しと張り出しの間の谷：高さごとの、横のゆれと、面の深さ。部品の端も谷で、となりの部品と、同じ1本を使う（だから、つなぎ目の点は、同じ所に来る）。</summary>
    public sealed class CapeValley { public float X0; public float[] y, x, z; float V(float[] v, float h) { for (int i = 1; i < y.Length; i++) if (h >= y[i]) return Mathf.Lerp(v[i], v[i - 1], Mathf.InverseLerp(y[i], y[i - 1], h)); return v[v.Length - 1]; } public float X(float h) => X0 + V(x, h); public float Z(float h) => V(z, h); }

    /// <summary>ひと続きの崖（上の段、中の段、階段の下）：線、上の高さ、足もとの高さ、出っぱりの上限、内へ入ってよい量、平らに彫る所。</summary>
    public sealed class CapeChain
    {
        public string name; public CapeInk ink; public CapeLine line; public float top, tall = -5f, brief; public Func<float, float> slope; public float floor = -34f; public Vector2[] poly;
        public float[] lim, inn, wind, room; public bool[] full, light, sea; public readonly List<(string n, float s0, float s1, float y0, float y1, float z)> flats = new List<(string, float, float, float, float, float)>(); /// <summary>足もとが変わる所（道のり）と、そこから先の足もとの高さ。</summary>
        public readonly List<(float s, float bot)> foot = new List<(float, float)>();
        public readonly List<CapeSheet> parts = new List<CapeSheet>(); public readonly List<CapeValley> valleys = new List<CapeValley>();
        int I(float s) => Mathf.Clamp(Mathf.RoundToInt(s), 0, lim.Length - 1); static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        public float TopAt(float s) => slope == null ? top : slope(s); public float Lim(float s) => lim[I(s)]; public float Inn(float s) => inn[I(s)]; public float Wind(float s) => wind[I(s)]; public bool Any(bool[] v, float s0, float s1) { for (int i = I(s0); i <= I(s1); i++) if (v[i]) return true; return false; }
        public float Flat(float s, float y) { float m = 0; foreach (var f in flats) m = Mathf.Max(m, W(f, s, y)); return m; }
        static float W((string n, float s0, float s1, float y0, float y1, float z) f, float s, float y) => Sm(f.s0 - 16f, f.s0, s) * (1f - Sm(f.s1, f.s1 + 16f, s)) * (1f - Sm(f.y1, f.y1 + 20f, y)) * Sm(f.y0 - 20f, f.y0, y);
        /// <summary>面の深さ z を、決まりの中におさめる：平らに彫る所、段の縁より内へ入ってよい量（上の縁の近くだけ）、いちばん深い所、出っぱりの上限。</summary>
        public float Fit(float s, float y, float z) { foreach (var f in flats) z = Mathf.Lerp(z, f.z, W(f, s, y)); float d = Mathf.Max(0f, TopAt(s) - y); z = Mathf.Max(z, -Inn(s) - Mathf.Max(0f, d - 4f) * 0.7f); return Mathf.Min(Mathf.Max(z, floor), Lim(s)); }
        /// <summary>部品の端の線の上の、点の高さ（上から）。</summary>
        public float[] At(float s, float bot) { float t = TopAt(s), step = (top - brief) / 8f; var o = new List<float> { t }; for (float y = t - step; y > bot + 9f; y -= step) o.Add(y); o.Add(bot); return o.ToArray(); }
    }

    /// <summary>崖の部品1つ。つながった1枚の面を、彫って作る（作りの順は、試し7 の CliffSheet と同じ）。座標は L（世界と同じ向きの、ドット）。</summary>
    public sealed class CapeSheet
    {
        public sealed class Tier { public float yl, yr, p; public bool open; }
        public sealed class Col { public float w, A, wave, rim, wind, mid, drop; public bool sea; public float[] fx, fz, cum; public readonly List<Tier> t = new List<Tier>(); }
        public sealed class Chart { public readonly List<(Vector2[] p, int kind, Vector2 e, float len)> face = new List<(Vector2[], int, Vector2, float)>(); public int x, y, w, h; public float u0, v1, phase; public bool far, unused; public Vector2 from, dir; }
        public sealed class Cell
        {
            public int i; public Tier t; public List<Vector2> poly; public readonly List<(Vector2 q, bool real, int id)> ring = new List<(Vector2, bool, int)>(); public Vector3[] Q; public Vector3 c, n, U, V, o; public float front, tone, wave, wind, s, flat; public int pic = -1, ox, oy, flip = 1; public readonly Chart main = new Chart(); public readonly List<Chart> far = new List<Chart>();
            public List<(Vector2[] p, int kind, Vector2 e, float len)> face => main.face; public readonly List<(Vector2 a, Vector2 b, Vector2 e)> edge = new List<(Vector2, Vector2, Vector2)>();
        }
        public struct Tri { public int sub; public Vector3 a, b, c, n, na, nb, nc; public Vector2 ua, ub, uc; public Cell cell; public Chart chart; }

        readonly System.Random rng; readonly CapeCarveRule k; readonly CapeChain ch; readonly CapeValley[] val; public readonly float bot; public readonly bool light, sea; public readonly string name; public Col[] col; readonly float[] atL, atR;
        public readonly List<Cell> cells = new List<Cell>(); public List<Tri> tris = new List<Tri>();
        /// <summary>草の縁（垂れる草を付ける辺。外の向き、上の縁か）、棚、上の縁の点、両端の点、角の丸み（大きさ、場所 0 波・1 上と風・2 そのほか）。</summary>
        public readonly List<(Vector3 a, Vector3 c, Vector3 e, bool rim, int id)> green = new List<(Vector3, Vector3, Vector3, bool, int)>(); public readonly List<(Vector3 p, Vector3 n, float depth, float area, bool grass, float wide, List<Tri> t)> ledges = new List<(Vector3, Vector3, float, float, bool, float, List<Tri>)>(); public readonly List<Vector3> top = new List<Vector3>(), endL = new List<Vector3>(), endR = new List<Vector3>(); public readonly List<(float size, int zone)> bevel = new List<(float, int)>();
        public int steps;

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float Snap64(float v) => Mathf.Round(v * 64f) / 64f;
        static float Notch(float y) { float[] h = { -8f, 3f, 12f, 21f, 47f }, v = { 0.35f, 0.75f, 1f, 0.9f, 0f }; if (y <= h[0]) return v[0]; for (int i = 1; i < h.Length; i++) if (y < h[i]) return Mathf.Lerp(v[i - 1], v[i], (y - h[i - 1]) / (h[i] - h[i - 1])); return 0f; }
        static float Area(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
        float TopY(int i, float a) => Mathf.Lerp(col[i].t[0].yl, col[i].t[0].yr, a / col[i].A); bool IsTop(int i, Vector2 g) => g.y > TopY(i, g.x) - 0.02f; bool IsBot(Vector2 g) => g.y < bot + 0.02f;

        public CapeSheet(string name, int seed, CapeChain ch, CapeValley[] val, float bot, bool light, bool sea, CapeCarveRule k)
        {
            this.name = name; this.ch = ch; this.val = val; this.bot = bot; this.light = light; this.sea = sea; this.k = k; rng = new System.Random(seed); atL = ch.At(val[0].X0, bot); atR = ch.At(val[val.Length - 1].X0, bot); Columns(); for (int i = 0; i < col.Length; i++) for (int s = 0; s < col[i].t.Count; s++) { var t = col[i].t[s]; float bl = s + 1 < col[i].t.Count ? col[i].t[s + 1].yl : bot, br = s + 1 < col[i].t.Count ? col[i].t[s + 1].yr : bot; Cut(i, t, new List<Vector2> { new Vector2(0, bl), new Vector2(col[i].A, br), new Vector2(col[i].A, t.yr), new Vector2(0, t.yl) }, 0); } Rings(); Carve();
        }

        /// <summary>空の部品（段1 その2c：洞窟・アーチ・海の岩。区画と面は、CapeRocks が入れる）。</summary>
        public CapeSheet(string name, float bot) { this.name = name; this.bot = bot; sea = true; }

        // ---- 1・2 大きな形：横の断面と、地層の段 ----
        void Columns()
        {
            int n = val.Length - 1; col = new Col[n]; for (int i = 0; i < n; i++)
            {
                float a1 = R(0.08f, 0.14f), a2 = R(0.20f, 0.31f), m = R(0.42f, 0.58f), b1 = R(0.08f, 0.14f), b2 = R(0.20f, 0.31f), s0 = val[i].X0, s1 = val[i + 1].X0; var c = col[i] = new Col { w = s1 - s0, mid = (s0 + s1) * 0.5f, fx = new[] { 0f, a1, a2, m, 1f - b2, 1f - b1, 1f }, fz = new[] { 0f, R(0.44f, 0.62f), R(0.80f, 0.93f), 1f, R(0.80f, 0.93f), R(0.44f, 0.62f), 0f }, sea = sea }; c.wind = ch.Wind(c.mid); c.wave = sea ? k.notch * R(0.8f, 1.2f) : 0f; c.rim = (k.rim * R(0.6f, 1f) + 2f * c.wind) * Mathf.Min(1f, ch.Lim(c.mid) / 20f);
                float L = ch.Lim(c.mid), ym = (ch.TopAt(c.mid) + bot) * 0.5f, v0 = ch.Fit(s0, ym, val[i].Z(ym)), v1 = ch.Fit(s1, ym, val[i + 1].Z(ym)); c.cum = new float[7]; for (int j = 1; j < 7; j++) { float len = 0; Vector3 was = default; for (int q = 0; q <= 4; q++) { float fx = Mathf.Lerp(c.fx[j - 1], c.fx[j], q / 4f), fz = Mathf.Lerp(c.fz[j - 1], c.fz[j], q / 4f); var p = ch.line.Map(Mathf.Lerp(s0, s1, fx), 0f, Mathf.Lerp(Mathf.Lerp(v0, v1, fx), L * 0.85f, fz)); if (q > 0) len += (p - was).magnitude; was = p; } c.cum[j] = c.cum[j - 1] + len; } c.A = Snap64(c.cum[6]); for (int j = 1; j < 7; j++) c.cum[j] *= c.A / c.cum[6];
                Tiers(i, L);
            }
        }
        void Tiers(int i, float L)
        {
            var c = col[i]; bool j0 = i == 0, j1 = i == col.Length - 1; float tl = ch.TopAt(val[i].X0), tr = ch.TopAt(val[i + 1].X0), top = (tl + tr) * 0.5f, H = Mathf.Min(tl, tr) - bot, off = R(-13f, 13f), g = Mathf.Min(1f, L / 28f); float F(float y) => L * Mathf.Lerp(0.58f, 1f, Mathf.Clamp01((top - y) / Mathf.Max(90f, H * 0.9f)));
            bool can = H > 90f && ch.slope == null && !light && !ch.Any(ch.full, val[i].X0 + 6f, val[i + 1].X0 - 6f), low = can && R(0, 1) < (c.wind > 0.5f ? k.lowWind : k.lowCalm); float y0 = top, p = F(top) * R(0.9f, 1.1f); void Add(float y, float q, bool open)
            {
                float sl = R(-5f, 5f), yl = y + sl, yr = y - sl; var last = c.t[c.t.Count - 1]; if (j0) yl = Edge(atL, yl, last.yl); if (j1) yr = Edge(atR, yr, last.yr); if (yl < 0f && bot >= 0f || yl > last.yl - 9f || yr > last.yr - 9f || yl < bot + 22f || yr < bot + 22f) return; c.t.Add(new Tier { yl = j0 ? yl : Snap64(yl), yr = j1 ? yr : Snap64(yr), p = q, open = open }); if (q - last.p > 3f) steps++; y0 = y;
            }
            if (low)
            {
                float r = R(0, 1), drop = c.wind > 0.5f ? r < 0.40f ? R(14f, 26f) : r < 0.80f ? R(26f, 46f) : R(46f, 76f) : r < 0.50f ? R(12f, 20f) : r < 0.86f ? R(20f, 36f) : R(36f, 56f); drop = Mathf.Min(drop, H * 0.42f); c.t.Add(new Tier { yl = tl, yr = tr, p = L >= 18f ? R(-10f, 0f) : R(-10f, -3f), open = true }); p = F(top - drop) * R(0.92f, 1.06f); Add(top - drop, p, false); c.drop = drop; if (c.t.Count == 1) { c.drop = 0f; c.t[0].open = false; c.t[0].p = p; low = false; }
            }
            else if (light) c.t.Add(new Tier { yl = tl, yr = tr, p = L * R(0.72f, 0.98f) }); else { bool set = can && H > 220f && L >= 18f && R(0, 1) < 0.5f; c.t.Add(new Tier { yl = tl, yr = tr, p = set ? L * R(0.3f, 0.42f) : L * R(0.5f, 0.85f) }); p = c.t[0].p; }
            bool half = !light && H > 220f && L >= 18f && R(0, 1) < 0.72f; int js = rng.Next(1, 4), nth = 0; if (half && low) { p = L * R(0.42f, 0.55f); if (c.t.Count > 1) c.t[1].p = p; }
            for (float Y = ch.top - 62f; Y > bot + 34f; Y -= 66f)
            {
                float y = Y + off + R(-4f, 4f); if (y > y0 - 24f || y < bot + 32f || ch.slope != null && y > Mathf.Min(tl, tr) - 26f) continue; bool big = half && ++nth == js; if (!big && R(0, 1) < 0.14f) continue; float was = p; if (big || c.t.Count > 0 && p < F(y) * 0.8f) p = F(y) * R(0.92f, 1.04f); else p = R(0, 1) < 0.62f ? was + R(4f, 11f) * g : was + R(-2f, 2f) * g; p = Mathf.Min(p, L); Add(y, p, false);
            }
        }
        /// <summary>部品の端では、割れ目の高さを、決まった点のどれかに合わせる（いちばん上と下は除く）。</summary>
        static float Edge(float[] at, float y, float under) { float b = -99f, d = 1e9f; for (int i = 1; i + 1 < at.Length; i++) if (at[i] < under - 9f && Mathf.Abs(at[i] - y) < d) { d = Mathf.Abs(at[i] - y); b = at[i]; } return b; }

        // ---- 3 くり返し細かく割る ----
        void Cut(int i, Tier t, List<Vector2> p, int depth)
        {
            float x0 = p.Min(q => q.x), x1 = p.Max(q => q.x), y0 = p.Min(q => q.y), y1 = p.Max(q => q.y), cw = x1 - x0, ch2 = y1 - y0, top = TopY(i, (x0 + x1) * 0.5f), big = 1f + 0.35f * ch.Flat(col[i].mid, (y0 + y1) * 0.5f), want = R(k.small, k.large) * big * Mathf.Lerp(1f, 0.86f, Smooth(top - 110f, top - 40f, (y0 + y1) * 0.5f)); bool foot = sea && y0 < 4f && y1 > 38f; bool jl = i == 0 && x0 < 0.01f, jr = i == col.Length - 1 && x1 > col[i].A - 0.01f;
            float cl = col[i].cum[2], cr = col[i].cum[4]; bool wrap = x0 < cl - 3f && x1 > cr + 3f; if (wrap || foot || cw > k.maxW * big || ch2 > k.maxH * big || Area(p) > want * want) for (int n = 0; n < 24; n++)
            {
                bool flat = ch2 > cw * R(1.15f, 2.2f); if (n < 9 && cw > k.maxW && ch2 <= k.maxH) flat = false; if (n < 9 && ch2 > k.maxH && cw <= k.maxW) flat = true; if (foot) flat = true; if (wrap) flat = false; float f = foot && !wrap ? (R(13f, 24f) - y0) / ch2 : R(0.34f, 0.66f); Vector2 a, d;
                if (flat)
                {
                    float m = R(-0.34f, 0.34f), y = y0 + ch2 * f; a = new Vector2((x0 + x1) * 0.5f, y); float sl = 0, sr = 0; if (jl && !Snap(atL, p, x0, y + (x0 - a.x) * m, out sl)) continue; if (jr && !Snap(atR, p, x1, y + (x1 - a.x) * m, out sr)) continue;
                    if (jl && jr) { a = new Vector2(x0, sl); m = (sr - sl) / cw; if (Mathf.Abs(m) > 0.4f) continue; } else if (jl) a = new Vector2(x0, sl); else if (jr) a = new Vector2(x1, sr); d = new Vector2(1f, m);
                }
                else { float m = Mathf.Clamp(R(-0.24f, 0.24f), -0.35f * cw / ch2, 0.35f * cw / ch2); a = new Vector2(wrap ? R(cl, cr) : x0 + cw * f, (y0 + y1) * 0.5f); if (wrap) m = Mathf.Clamp(m, -(cr - cl) * 0.5f / ch2, (cr - cl) * 0.5f / ch2); d = new Vector2(m, 1f); }
                d.Normalize(); float S(Vector2 q) => d.x * (q.y - a.y) - d.y * (q.x - a.x); if (p.Any(q => Mathf.Abs(S(q)) < (n < 16 ? 4f : 2.5f))) continue; List<Vector2> l = new List<Vector2>(), r = new List<Vector2>();
                for (int e = 0; e < p.Count; e++) { Vector2 u = p[e], v = p[(e + 1) % p.Count]; float su = S(u), sv = S(v); (su > 0 ? l : r).Add(u); if (su > 0 != sv > 0) { var x = Vector2.Lerp(u, v, su / (su - sv)); if (u.x < 0.01f && v.x < 0.01f) x = new Vector2(0f, jl && flat ? atL.OrderBy(q => Mathf.Abs(q - x.y)).First() : Snap64(x.y)); else if (u.x > col[i].A - 0.01f && v.x > col[i].A - 0.01f) x = new Vector2(col[i].A, jr && flat ? atR.OrderBy(q => Mathf.Abs(q - x.y)).First() : Snap64(x.y)); l.Add(x); r.Add(x); } }
                bool Bad(List<Vector2> q) => q.Count < 3 || q.Max(z => z.x) - q.Min(z => z.x) < 10f || q.Max(z => z.y) - q.Min(z => z.y) < 10f || Area(q) < 140f; if (Bad(l) || Bad(r)) continue; Cut(i, t, l, depth + 1); Cut(i, t, r, depth + 1); return;
            }
            cells.Add(new Cell { i = i, t = t, poly = p });
        }
        static bool Snap(float[] at, List<Vector2> p, float side, float y, out float s) { var on = p.Where(q => Mathf.Abs(q.x - side) < 0.01f).ToList(); float lo = on.Count > 1 ? on.Min(q => q.y) : 0, hi = on.Count > 1 ? on.Max(q => q.y) : -1; var c = at.Where(q => q > lo + 8f && q < hi - 8f).OrderBy(q => Mathf.Abs(q - y)).ToList(); s = c.Count > 0 ? c[0] : 0f; return c.Count > 0; }

        void Rings()
        {
            int n = col.Length; var line = Enumerable.Range(0, n + 1).Select(_ => new SortedSet<float>()).ToArray(); var pts = Enumerable.Range(0, n).Select(_ => new HashSet<Vector2>()).ToArray(); var ids = new Dictionary<int, List<(Vector2 q, int id)>>(); int next = 0;
            foreach (var c in cells) foreach (var q in c.poly) { if (q.x < 0.01f) line[c.i].Add(c.i == 0 ? q.y : Snap64(q.y)); else if (q.x > col[c.i].A - 0.01f) line[c.i + 1].Add(c.i == n - 1 ? q.y : Snap64(q.y)); pts[c.i].Add(q); }
            foreach (var (j, at) in new[] { (0, atL), (n, atR) }) { foreach (float y in line[j]) if (!at.Any(q => Mathf.Abs(q - y) < 0.02f)) throw new InvalidOperationException($"{name}：端の点が、表にない {y}"); line[j] = new SortedSet<float>(at); }
            int Id(int i, Vector2 q) { int key = i * 2; if (q.x < 0.01f) { key = i * 2 - 1; q.x = 0f; } else if (q.x > col[i].A - 0.01f) { key = i * 2 + 1; q.x = 0f; } if (!ids.TryGetValue(key, out var l)) ids[key] = l = new List<(Vector2, int)>(); foreach (var z in l) if ((z.q - q).sqrMagnitude < 0.01f) return z.id; l.Add((q, next)); return next++; }
            foreach (var c in cells)
            {
                float A = col[c.i].A; int m = c.poly.Count; for (int e = 0; e < m; e++)
                {
                    Vector2 z = c.poly[(e + m - 1) % m], u = c.poly[e], v = c.poly[(e + 1) % m], d1 = (u - z).normalized, d2 = (v - u).normalized; c.ring.Add((u, Mathf.Abs(d1.x * d2.y - d1.y * d2.x) > 0.1f, Id(c.i, u))); float len = (v - u).magnitude; IEnumerable<Vector2> mid = u.x < 0.01f && v.x < 0.01f ? line[c.i].Select(y => new Vector2(0f, y)) : u.x > A - 0.01f && v.x > A - 0.01f ? line[c.i + 1].Select(y => new Vector2(A, y)) : pts[c.i];
                    foreach (var q in mid.Select(q => (q, s: Vector2.Dot(q - u, d2))).Where(q => q.s > 0.1f && q.s < len - 0.1f && (q.q - u - d2 * q.s).sqrMagnitude < 0.0025f).OrderBy(q => q.s)) c.ring.Add((q.q, false, Id(c.i, q.q)));
                }
            }
            count = next; var jig = new Vector2[count]; for (int q = 0; q < count; q++) jig[q] = new Vector2(R(-k.bend, k.bend), R(-k.bend, k.bend));
            foreach (var c in cells)
            {
                float A = col[c.i].A; int m = c.ring.Count; for (int q = 0; q < m; q++) { var (g, _, id) = c.ring[q]; bool l = g.x < 0.01f, r = g.x > A - 0.01f, up = IsTop(c.i, g); if (up || IsBot(g)) { if (!l && !r) { g.x += jig[id].x; if (up) g.y = TopY(c.i, g.x); } } else if (l || r) { if (!(l && c.i == 0) && !(r && c.i == n - 1)) g.y += jig[id].y; } else g += jig[id]; c.ring[q] = (g, false, id); }
                for (int q = 0; q < m; q++) { Vector2 z = c.ring[(q + m - 1) % m].q, u = c.ring[q].q, v = c.ring[(q + 1) % m].q, d1 = (u - z).normalized, d2 = (v - u).normalized; c.ring[q] = (u, Mathf.Abs(d1.x * d2.y - d1.y * d2.x) > 0.13f || Vector2.Dot(d1, d2) < 0f, c.ring[q].id); }
            }
        }
        int count;

        /// <summary>大きな形の面の上の点：a＝面に沿った横の長さ → 道のりと、外への出、断面の中での前への出方（0 谷〜1 前）。</summary>
        (float x, float z, float f) Sheet(int i, Tier t, float a, float y)
        {
            var c = col[i]; int m = 1; while (m < 6 && a > c.cum[m]) m++; float u = Mathf.InverseLerp(c.cum[m - 1], c.cum[m], a), fx = Mathf.Lerp(c.fx[m - 1], c.fx[m], u), fz = Mathf.Lerp(c.fz[m - 1], c.fz[m], u), v = Mathf.Lerp(val[i].Z(y), val[i + 1].Z(y), fx), top = ch.TopAt(c.mid), s = Mathf.Lerp(val[i].X(y), val[i + 1].X(y), fx), p = t.p - c.wave * Notch(y) * Mathf.Clamp01((ch.Lim(s) + 12f) / 34f) - (t.open ? 0.4f : 1f) * c.rim * Mathf.Pow(Smooth(top - 62f, top, y), 1.5f); return (s, ch.Fit(s, y, Mathf.Lerp(v, p, fz)), fz);
        }
        Vector3 Joint(CapeValley v, float y) { float s = v.X(y); return ch.line.Map(s, y, ch.Fit(s, y, v.Z(y))); }

        // ---- 4・5・6 区画ごとの面、溝、角 ----
        void Carve()
        {
            var at = new Vector3[count]; var bas = new Vector3[count]; var front = new Vector3[count]; var basF = new Vector3[count]; var step = new bool[count]; var hi = new int[count]; var use = new List<(Cell c, int q)>[count]; var nrm = new Vector3[count]; var nrmF = new Vector3[count]; var joint = new bool[count]; for (int q = 0; q < count; q++) { hi[q] = 99; use[q] = new List<(Cell, int)>(); }
            int Ti(Cell c) => col[c.i].t.IndexOf(c.t); foreach (var c in cells) for (int q = 0; q < c.ring.Count; q++) { var r = c.ring[q]; use[r.id].Add((c, q)); hi[r.id] = r.q.x < 0.01f || r.q.x > col[c.i].A - 0.01f ? -1 : Mathf.Min(hi[r.id], Ti(c)); }
            bool Low(Cell c, int id) => hi[id] >= 0 && Ti(c) > hi[id]; Vector3 Pt(Cell c, int id) => step[id] && Low(c, id) ? front[id] : at[id]; Vector3 Bs(Cell c, int id) => step[id] && Low(c, id) ? basF[id] : bas[id]; Vector3 Nm(Cell c, int id) => step[id] && Low(c, id) ? nrmF[id] : nrm[id];
            foreach (var c in cells)
            {
                int n = c.ring.Count; c.Q = new Vector3[n]; float f = 0, mx = 0, my = 0; for (int q = 0; q < n; q++) { var g = c.ring[q].q; var s = Sheet(c.i, c.t, g.x, g.y); c.Q[q] = ch.line.Map(s.x, g.y, s.z); f += s.f / n; mx += s.x / n; my += g.y / n; }
                c.s = mx; c.flat = ch.Flat(mx, my); c.o = ch.line.Out(mx); var mid = c.Q.Aggregate(Vector3.zero, (s, q) => s + q) / n; var nn = Vector3.zero; for (int q = 0; q < n; q++) nn += Vector3.Cross(c.Q[q] - mid, c.Q[(q + 1) % n] - mid); nn = nn.normalized; var U = Vector3.Cross(Vector3.up, nn).normalized; var V = Vector3.Cross(nn, U); nn = (nn + U * R(-k.tilt, k.tilt) + V * R(-k.tilt, k.tilt)).normalized; c.n = nn; c.U = Vector3.Cross(Vector3.up, nn).normalized; c.V = Vector3.Cross(nn, c.U); c.c = mid + nn * (R(-k.shift, k.shift) * (1f - 0.6f * c.flat));
                float top = ch.TopAt(mx); c.front = c.t.open ? 0.62f + 0.24f * f : Mathf.Lerp(Mathf.Lerp(0.16f, 1f, Mathf.InverseLerp(0.10f, 0.90f, f)), 0.8f, c.flat); c.wave = sea ? 1f - Smooth(24f, 57f, my) : 0f; c.wind = Mathf.Max(Smooth(top - 110f, top - 40f, my), Smooth(0.4f, 0.7f, col[c.i].wind) * 0.8f); c.tone = R(1f - k.vary, 1f + k.vary);
            }
            Vector3 Meet(List<(Cell c, int q)> l) { var N = l.Aggregate(Vector3.zero, (s, z) => s + z.c.n); N.y = 0f; N = N.normalized; var b = l.Aggregate(Vector3.zero, (s, z) => s + z.c.Q[z.q]) / l.Count; return b + N * l.Average(z => Mathf.Clamp(Vector3.Dot(z.c.n, z.c.c - b) / Mathf.Max(0.4f, Vector3.Dot(z.c.n, N)), -8f, 8f)); }
            Vector3 Sink(List<(Cell c, int q)> l, Vector3 p0, float deep, ref Vector3 N) { N = l.Aggregate(Vector3.zero, (s, z) => s + z.c.n).normalized; float low = 0f; foreach (var z in l) low = Mathf.Min(low, Vector3.Dot(z.c.n, z.c.c - p0) / Mathf.Max(0.35f, Vector3.Dot(z.c.n, N))); return p0 + N * (Mathf.Clamp(low, -6f, 0f) - deep); }
            for (int id = 0; id < count; id++)
            {
                var l = use[id]; if (l.Count == 0) continue; float deep = R(k.deep0, k.deep1); var lo = l.Where(z => Low(z.c, id)).ToList(); var up = l.Where(z => !Low(z.c, id)).ToList(); if (lo.Count > 0 && up.Count > 0) { Vector3 a = Meet(up), b = Meet(lo); if (Vector3.Dot(b - a, lo[0].c.o) > 3f) { step[id] = true; bas[id] = a; basF[id] = b; at[id] = Sink(up, a, deep, ref nrm[id]); front[id] = Sink(lo, b, deep, ref nrmF[id]); } }
                if (!step[id]) { bas[id] = Meet(l); at[id] = Sink(l, bas[id], deep, ref nrm[id]); } var (c0, q0) = l[0]; var g = c0.ring[q0].q; bool jl = c0.i == 0 && g.x < 0.01f, jr = c0.i == col.Length - 1 && g.x > col[c0.i].A - 0.01f;
                joint[id] = jl || jr; if (jl || jr) { at[id] = bas[id] = Joint(jl ? val[0] : val[val.Length - 1], g.y); (jl ? endL : endR).Add(at[id]); } else { if (IsTop(c0.i, g)) at[id].y = g.y; if (IsBot(g)) at[id].y = bot; }
            }
            foreach (var g in cells.SelectMany(c => c.ring.Select(q => (c.i, q.q, q.id))).Where(g => IsTop(g.i, g.q)).GroupBy(g => g.id).Select(g => g.OrderByDescending(z => z.i).First()).OrderBy(g => g.i).ThenBy(g => g.q.x)) top.Add(at[g.id]);
            endL.Sort((a, b) => b.y.CompareTo(a.y)); endR.Sort((a, b) => b.y.CompareTo(a.y));

            var shape = new Dictionary<Cell, (int[] ci, Vector2[] dir, Vector2[] outw, float[] bev, List<int>[] outer, Vector2[] in2, Vector3[] in3, Vector2[] ha2, Vector3[] ha3, Vector3[] mid3, Vector2[] mc, int fa, int fb, float fs)>(); var need = new float[count]; var needF = new float[count];
            var side = new List<(Cell c, Vector3 a, Vector3 b, Vector3 e, float depth, float area, List<Tri> t, Chart ch)>();
            foreach (var c in cells)
            {
                int n = c.ring.Count; var ci = Enumerable.Range(0, n).Where(q => c.ring[q].real).ToArray(); int m = ci.Length; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V)); Vector3 Up3(Vector2 q, float low) => c.c + c.U * q.x + c.V * q.y - c.n * low; var c2 = ci.Select(q => To(Bs(c, c.ring[q].id))).ToArray(); float ext = Mathf.Min(c2.Max(q => q.x) - c2.Min(q => q.x), c2.Max(q => q.y) - c2.Min(q => q.y));
                var dir = new Vector2[m]; var outw = new Vector2[m]; var back = new float[m]; var bev = new float[m]; var outer = new List<int>[m]; for (int j = 0; j < m; j++)
                {
                    var d = (c2[(j + 1) % m] - c2[j]).normalized; dir[j] = d; outw[j] = new Vector2(d.y, -d.x); outer[j] = new List<int>(); for (int q = ci[j]; ; q = (q + 1) % n) { outer[j].Add(q); if (q == ci[(j + 1) % m]) break; } back[j] = outer[j].Average(q => -Vector3.Dot(Pt(c, c.ring[q].id) - c.c, c.n)); bool tread = outer[j].Any(q => step[c.ring[q].id] && Low(c, c.ring[q].id)) && outer[j].All(q => Low(c, c.ring[q].id) || c.ring[q].q.x < 0.01f || c.ring[q].q.x > col[c.i].A - 0.01f); if (tread) back[j] = Mathf.Max(back[j], 11f); bool rimSide = IsTop(c.i, c.ring[ci[j]].q) && IsTop(c.i, c.ring[ci[(j + 1) % m]].q);
                    int zone = c.wave > 0.5f ? 0 : c.wind > 0.5f ? 1 : 2; float wear = Mathf.Lerp(Mathf.Lerp(k.other, k.high, c.wind), k.wave, c.wave) * R(0.85f, 1.25f); if (rimSide) wear = Mathf.Min(wear, 3.2f); bool worn = c.wave > 0.5f && !light && c.flat < 0.3f && back[j] > 0.6f; bev[j] = back[j] > 2.4f || rimSide || worn ? Mathf.Min(Mathf.Min(wear, back[j] * 0.8f + (rimSide ? 1.8f : worn ? 8f * c.wave : 0f)), ext * Mathf.Lerp(0.27f, 0.42f, c.wave)) : 0f; if (back[j] > (zone == 0 ? 2.4f : 5f) && !rimSide && !light) bevel.Add((bev[j], zone));
                }
                Vector2[] Inset(Func<int, float> by) { for (float s = 1f; s > 0.2f; s -= 0.25f) { var o = new Vector2[m]; for (int j = 0; j < m; j++) { int h = (j + m - 1) % m; Vector2 p0 = c2[j] - outw[h] * by(h) * s, p1 = c2[j] - outw[j] * by(j) * s; float cr = dir[h].x * dir[j].y - dir[h].y * dir[j].x; o[j] = Mathf.Abs(cr) < 0.12f ? (p0 + p1) * 0.5f : p0 + dir[h] * (((p1 - p0).x * dir[j].y - (p1 - p0).y * dir[j].x) / cr); } bool ok = true; for (int j = 0; j < m && ok; j++) ok = Vector2.Dot(o[(j + 1) % m] - o[j], dir[j]) > 0.4f; if (ok) return o; } var g = c2.Aggregate(Vector2.zero, (a, q) => a + q) / m; return c2.Select(q => Vector2.Lerp(q, g, 0.12f)).ToArray(); }
                // 角の丸み：前の面の縁（in）→ 丸みの途中（ha）→ 溝の上の縁（mid）。4分の1の丸の、上に点を置く
                var mid2 = Inset(j => k.half); var in2 = bev.Any(q => q > 0f) ? Inset(j => k.half + bev[j] * 0.9f) : mid2; var low = Enumerable.Range(0, m).Select(j => Mathf.Max(bev[j], bev[(j + m - 1) % m]) * 0.75f).ToArray(); var ha2 = in2.Select((q, j) => Vector2.Lerp(q, mid2[j], 0.707f)).ToArray();
                int fa = -1, fb = -1; float fs = 0f, tan = 0f; if (m >= 4 && ext > 13f && R(0, 1) < k.fold * (1f - 0.5f * c.flat)) { float bestD = 9f; for (int a = 0; a < m; a++) for (int b = a + 2; b < m; b++) { if (a == 0 && b == m - 1) continue; bool split = true; for (int q = 0; q < m && split; q++) if (q != a && q != b) { float z = Turn(in2[a], in2[b], in2[q]); split = q > a && q < b ? z < 0f : z > 0f; } if (!split) continue; float L = Mathf.Abs(PolyArea(in2.Skip(a).Take(b - a + 1).ToArray())), all = Mathf.Abs(PolyArea(in2)), d = Mathf.Abs(L / all - 0.5f) + R(0f, 0.22f); if (d < bestD) { bestD = d; fa = a; fb = b; } } if (fa >= 0) { fs = R(0, 1) < 0.5f ? 1f : -1f; tan = Mathf.Tan(R(k.fold0, k.fold1) * Mathf.Deg2Rad); } }
                float Fold(Vector2 q) { if (fa < 0) return 0f; var d = (in2[fb] - in2[fa]).normalized; float s = (d.x * (q.y - in2[fa].y) - d.y * (q.x - in2[fa].x)) * fs; return s > 0f ? Mathf.Min(s * tan, 5f) : 0f; }
                bool Sharp(int j) => bev[j] <= 0f && bev[(j + m - 1) % m] <= 0f; var in3 = in2.Select(q => Up3(q, Fold(q))).ToArray(); var ha3 = ha2.Select((q, j) => Sharp(j) ? in3[j] : Up3(q, Fold(q) + low[j] * 0.293f)).ToArray(); var mid3 = mid2.Select((q, j) => Sharp(j) ? in3[j] : Up3(q, Fold(q) + low[j])).ToArray(); var mc = mid2.Select((q, j) => Sharp(j) ? in2[j] : q).ToArray(); for (int j = 0; j < m; j++) if (Sharp(j)) ha2[j] = in2[j];
                shape[c] = (ci, dir, outw, bev, outer, in2, in3, ha2, ha3, mid3, mc, fa, fb, fs);
                for (int j = 0; j < m; j++) { int j2 = (j + 1) % m; float l0 = -Vector3.Dot(mid3[j] - c.c, c.n), l1 = -Vector3.Dot(mid3[j2] - c.c, c.n); for (int q = 0; q < outer[j].Count; q++) { int id = c.ring[outer[j][q]].id; bool f = step[id] && Low(c, id); var N = f ? nrmF[id] : nrm[id]; float want = Mathf.Lerp(l0, l1, q / (outer[j].Count - 1f)) + 0.3f, depth = -Vector3.Dot(Pt(c, id) - c.c, c.n), add = (want - depth) / Mathf.Max(0.35f, Vector3.Dot(c.n, N)); if (f) needF[id] = Mathf.Max(needF[id], add); else need[id] = Mathf.Max(need[id], add); } }
            }
            for (int id = 0; id < count; id++) { if (use[id].Count == 0 || joint[id]) continue; float y = at[id].y; var (c0, q0) = use[id][0]; var g = c0.ring[q0].q; at[id] -= nrm[id] * Mathf.Min(need[id], 8f); if (IsTop(c0.i, g) || IsBot(g)) at[id].y = y; if (step[id]) front[id] -= nrmF[id] * Mathf.Min(needF[id], 8f); }
            top.Clear(); foreach (var g in cells.SelectMany(c => c.ring.Select(q => (c.i, q.q, q.id))).Where(g => IsTop(g.i, g.q)).GroupBy(g => g.id).Select(g => g.OrderByDescending(z => z.i).First()).OrderBy(g => g.i).ThenBy(g => g.q.x)) top.Add(at[g.id]);
            foreach (var c in cells)
            {
                var (ci, dir, outw, bev, outer, in2, in3, ha2, ha3, mid3, mc, fa, fb, fs) = shape[c]; int m = ci.Length; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V));
                // 陰影の向き：前の面の角は、となりの区画と少しならす。丸みは、前の面の向きから、横の向きへ、なめらかに変える
                var av = ci.Select(q => Nm(c, c.ring[q].id)).ToArray(); var ed = Enumerable.Range(0, m).Select(j => { int h = (j + m - 1) % m; var v = outw[j] * bev[j] + outw[h] * bev[h]; return v.sqrMagnitude < 1e-6f ? Vector3.zero : (c.U * v.x + c.V * v.y).normalized; }).ToArray();
                bool two = !light && bev.Max() > 3f; var now = c.main; Vector3 NI(int j, Vector3 f) => Vector3.Lerp(f, av[j], k.round).normalized; Vector3 NH(int j) => (c.n * 0.8f + ed[j] * 0.6f).normalized; Vector3 NM(int j) => (c.n * 0.5f + ed[j] * 0.87f).normalized;
                void Add3(List<Tri> to, int sub, Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud, Vector3 na, Vector3 nb, Vector3 nd) { if (a == b || b == d || d == a) return; var x = Vector3.Cross(b - a, d - a); var f = x.magnitude < 0.12f ? c.n : x.normalized; to.Add(new Tri { sub = sub, a = a, b = b, c = d, n = f, na = na == default ? f : na, nb = nb == default ? f : nb, nc = nd == default ? f : nd, ua = ua, ub = ub, uc = ud, cell = c, chart = now }); }
                void Add(List<Tri> to, int sub, Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud) => Add3(to, sub, a, b, d, ua, ub, ud, default, default, default);
                void Face(int a, int b, int d) { var x = Vector3.Cross(in3[b] - in3[a], in3[d] - in3[a]); var f = x.magnitude < 0.12f ? c.n : x.normalized; Add3(tris, 0, in3[a], in3[b], in3[d], in2[a], in2[b], in2[d], NI(a, f), NI(b, f), NI(d, f)); }
                void Poly(int[] v, int kind)
                {
                    var l = v.ToList(); while (l.Count > 3) { int best = -1; float bw = -1e9f; for (int q = 0; q < l.Count; q++) { Vector2 a = in2[l[(q + l.Count - 1) % l.Count]], b = in2[l[q]], d = in2[l[(q + 1) % l.Count]]; float ar = Turn(a, b, d); if (ar <= 0f || l.Any(z => { var w2 = in2[z]; return w2 != a && w2 != b && w2 != d && Turn(a, b, w2) >= 0f && Turn(b, d, w2) >= 0f && Turn(d, a, w2) >= 0f; })) continue; float fat = ar / Mathf.Max(1e-3f, Mathf.Max((b - a).sqrMagnitude, Mathf.Max((d - b).sqrMagnitude, (a - d).sqrMagnitude))); if (fat > bw) { bw = fat; best = q; } } if (best < 0) best = 0; Face(l[(best + l.Count - 1) % l.Count], l[best], l[(best + 1) % l.Count]); l.RemoveAt(best); }
                    Face(l[0], l[1], l[2]); c.face.Add((v.Select(q => in2[q]).ToArray(), kind, Vector2.zero, 0f));
                }
                if (fa < 0) Poly(Enumerable.Range(0, m).ToArray(), 0); else { Poly(Enumerable.Range(fa, fb - fa + 1).ToArray(), fs < 0f ? 1 : 0); Poly(Enumerable.Range(fb, m - fb + fa + 1).Select(q => q % m).ToArray(), fs < 0f ? 0 : 1); }
                for (int j = 0; j < m; j++)
                {
                    int j2 = (j + 1) % m; c.edge.Add((in2[j], in2[j2], outw[j])); if (mid3[j] != in3[j] || mid3[j2] != in3[j2])
                    {
                        Vector3 f0 = NI(j, c.n), f1 = NI(j2, c.n), m0 = mid3[j] == in3[j] ? f0 : NM(j), m1 = mid3[j2] == in3[j2] ? f1 : NM(j2); if (two) { Vector3 h0 = mid3[j] == in3[j] ? f0 : NH(j), h1 = mid3[j2] == in3[j2] ? f1 : NH(j2); Add3(tris, 0, in3[j], ha3[j], ha3[j2], in2[j], ha2[j], ha2[j2], f0, h0, h1); Add3(tris, 0, in3[j], ha3[j2], in3[j2], in2[j], ha2[j2], in2[j2], f0, h1, f1); Add3(tris, 0, ha3[j], mid3[j], mid3[j2], ha2[j], mc[j], mc[j2], h0, m0, m1); Add3(tris, 0, ha3[j], mid3[j2], ha3[j2], ha2[j], mc[j2], ha2[j2], h0, m1, h1); }
                        else { Add3(tris, 0, in3[j], mid3[j], mid3[j2], in2[j], mc[j], mc[j2], f0, m0, m1); Add3(tris, 0, in3[j], mid3[j2], in3[j2], in2[j], mc[j2], in2[j2], f0, m1, f1); }
                        c.face.Add((new[] { in2[j], mc[j], mc[j2], in2[j2] }, 2, outw[j], bev[j]));
                    }
                    var a = mc[j]; var dv = mc[j2] - mc[j]; float len = dv.magnitude; dv /= Mathf.Max(1e-4f, len); var ev = new Vector2(dv.y, -dv.x); var os = outer[j]; var pos = new List<(Vector3 p, Vector2 u)>(); float far = 0f; foreach (int q in os) { var g = Pt(c, c.ring[q].id); float s = Vector2.Dot(To(g) - a, dv), sc = Mathf.Clamp(s, 0f, len), dist = (g - Vector3.Lerp(mid3[j], mid3[j2], len < 1e-3f ? 0f : sc / len)).magnitude; far = Mathf.Max(far, dist); pos.Add((g, new Vector2(Mathf.Clamp(s, -4f, len + 4f), -dist))); } Vector2 oa = a, ob = mc[j2]; if (far < 5f) { for (int q = 0; q < pos.Count; q++) pos[q] = (pos[q].p, a + dv * pos[q].u.x - ev * pos[q].u.y); } else { now = new Chart { far = true, from = a, dir = dv }; c.far.Add(now); oa = Vector2.zero; ob = new Vector2(len, 0f); }
                    var list = new List<Tri>(); int half = os.Count / 2; for (int q = 0; q + 1 < os.Count; q++) { bool left = q < half; Add(list, 0, left ? mid3[j] : mid3[j2], pos[q].p, pos[q + 1].p, left ? oa : ob, pos[q].u, pos[q + 1].u); } { var h = pos[Mathf.Min(half, os.Count - 1)]; Add(list, 0, mid3[j], h.p, mid3[j2], oa, h.u, ob); }
                    now.face.Add((new[] { oa }.Concat(pos.Select(q => q.u)).Append(ob).ToArray(), 3, outw[j], far)); now = c.main; tris.AddRange(list);
                    bool On(int id) => use[id].Any(z => z.c.i == c.i && Ti(z.c) < Ti(c)); var segs = Enumerable.Range(0, os.Count - 1).Where(q => { int i0 = c.ring[os[q]].id, i1 = c.ring[os[q + 1]].id; return On(i0) && On(i1) && (step[i0] || step[i1]); }).ToList(); if (segs.Count == 0) continue; os = os.GetRange(segs[0], segs[segs.Count - 1] - segs[0] + 2);
                    var up = new List<Tri>(); now = new Chart { far = true, from = mc[j], dir = dv }; float wide = 0f, sum = 0f; var near = new List<Vector2>(); var deepPts = new List<Vector2>(); foreach (int q in os) { int id = c.ring[q].id; Vector3 g = Pt(c, id), h = at[id]; float s = Mathf.Clamp(Vector2.Dot(To(g) - mc[j], dv), -4f, len + 4f), s2 = Mathf.Clamp(Vector2.Dot(To(h) - mc[j], dv), -4f, len + 4f), dd = (h - g).magnitude; near.Add(new Vector2(s, 0f)); deepPts.Add(new Vector2(s2, -dd)); wide = Mathf.Max(wide, dd); }
                    for (int q = 0; q + 1 < os.Count; q++) { if (!segs.Contains(q + segs[0])) continue; int i0 = c.ring[os[q]].id, i1 = c.ring[os[q + 1]].id; Vector3 g0 = Pt(c, i0), g1 = Pt(c, i1), h0 = at[i0], h1 = at[i1]; Add(up, 0, g0, h0, h1, near[q], deepPts[q], deepPts[q + 1]); Add(up, 0, g0, h1, g1, near[q], deepPts[q + 1], near[q + 1]); }
                    foreach (var t in up) sum += Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f; now.face.Add((near.Concat(Enumerable.Reverse(deepPts)).ToArray(), 3, new Vector2(0f, 1f), Mathf.Max(5f, wide))); c.far.Add(now); side.Add((c, Pt(c, c.ring[os[0]].id), Pt(c, c.ring[os[os.Count - 1]].id), c.o, wide, sum, up, now)); now = c.main;
                }
            }
            // 棚：同じ張り出しの、同じ段の上の面を、1つにまとめる。広い棚は、草の絵にする
            int gid = 0; foreach (var g in side.GroupBy(s => (s.c.i, s.c.t, line: Mathf.RoundToInt(((s.c.t.yl + s.c.t.yr) * 0.5f - s.a.y) / 9f))))
            {
                float area = g.Sum(s => s.area), depth = g.Max(s => s.depth); if (area <= 0f) continue; int ti = col[g.Key.i].t.IndexOf(g.Key.t); bool head = g.Key.line == 0 && ti > 0 && col[g.Key.i].t[ti - 1].open && !g.Key.t.open, grass = !light && (head || area > 120f && depth > 6.5f); gid++;
                var m = g.Aggregate(Vector3.zero, (s, q) => s + ((q.a + q.b) * 0.5f - q.e * q.depth * 0.45f) * q.area) / area; var l = new List<Tri>(); foreach (var s in g) { if (grass) s.ch.unused = true; foreach (var t in s.t) { var u = t; u.sub = grass ? 1 : 0; tris.Add(u); l.Add(u); } if (grass) green.Add((s.a, s.b, s.e, false, gid)); }
                var al = Vector3.Cross(Vector3.up, g.First().e); ledges.Add((m, g.First().e, depth, area, grass, g.Max(s => Mathf.Max(Vector3.Dot(s.a, al), Vector3.Dot(s.b, al))) - g.Min(s => Mathf.Min(Vector3.Dot(s.a, al), Vector3.Dot(s.b, al))), l));
            }
            for (int q = 0; q + 1 < top.Count; q++) { Vector3 a = top[q], b = top[q + 1], e = Vector3.Cross(b - a, Vector3.up); e.y = 0; e = e.normalized; if ((b - a).magnitude > 1.5f) green.Add((a, b, e, true, 1000)); }
        }

        /// <summary>つながった1枚の面かの検査：となりの三角形と共有していない辺の数（上の縁・下の縁・部品の両はしの線は、数えない）。</summary>
        public int OpenEdges()
        {
            var n = new Dictionary<(Vector3Int, Vector3Int), int>(); Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 64f); void E(Vector3 a, Vector3 b) { var x = Key(a); var y = Key(b); if (x == y) return; n.TryGetValue((x, y), out int c); n[(x, y)] = c + 1; }
            foreach (var t in tris) { E(t.a, t.b); E(t.b, t.c); E(t.c, t.a); } var ends = new HashSet<Vector3Int>(endL.Concat(endR).Select(Key)); var rim = new HashSet<Vector3Int>(top.Select(Key)); bool Low(Vector3Int q) => Mathf.Abs(q.y / 64f - bot) < 0.1f;
            return n.Count(e => { n.TryGetValue((e.Key.Item2, e.Key.Item1), out int r); return r != e.Value && !(ends.Contains(e.Key.Item1) && ends.Contains(e.Key.Item2)) && !(rim.Contains(e.Key.Item1) && rim.Contains(e.Key.Item2)) && !(Low(e.Key.Item1) && Low(e.Key.Item2)); });
        }
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        static float PolyArea(Vector2[] p) { float a = 0; for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
    }

    /// <summary>崖の絵：区画1つずつを、その面の大きさのドット数で塗り、1枚に焼く（試し7 の CliffInk と同じ塗り方。幅は 2048、階段の下まで、全部を1枚に入れる）。</summary>
    public sealed class CapeInk
    {
        const int PW = 42, PH = 54, Pad = 2; public const int AW = 2048; static readonly int[] Family = { 0, 1, 2, 3, 3, 2, 0, 1, 2, 1, 3, 0 };
        readonly Color32[][] pic = new Color32[12][], pal = new Color32[12][]; readonly int[][] order = new int[12][]; readonly System.Random rng; readonly CapeCarveRule k; readonly float[] ph = new float[6]; public int height, same, used; Color32[] img;
        public static readonly RectInt Dark = new RectInt(Pad, Pad, 60, 40);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); static float Lum(Color32 c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f; static Color32 Mul(Color32 c, float m) => new Color32((byte)Mathf.Min(255, c.r * m), (byte)Mathf.Min(255, c.g * m), (byte)Mathf.Min(255, c.b * m), 255); static int Fold(int i, int n) { i = ((i % (2 * n)) + 2 * n) % (2 * n); return i < n ? i : 2 * n - 1 - i; }
        public CapeInk(int seed, CapeCarveRule k)
        {
            this.k = k; rng = new System.Random(seed); for (int i = 0; i < 6; i++) ph[i] = R(0f, 90f); var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape1/cape_rock.png")); var px = t.GetPixels32(); int w = t.width, h = t.height; UnityEngine.Object.DestroyImmediate(t);
            for (int q = 0; q < 12; q++) { int s = q * 15 + 14, x0 = s % 20 * 50 + 4, y0 = s / 20 * 66 + 4; pic[q] = new Color32[PW * PH]; for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++) pic[q][y * PW + x] = px[(h - 1 - (y0 + y)) * w + x0 + x]; }
            Vector3 V(Color32 c) => new Vector3(c.r, c.g, c.b); Color32 C(Vector3 v) => new Color32((byte)Mathf.Clamp(Mathf.Round(v.x), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.y), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.z), 0, 255), 255); var mean = pic.Select(p => p.Aggregate(Vector3.zero, (a, c) => a + V(c)) / p.Length).ToArray(); var all = mean.Aggregate(Vector3.zero, (a, c) => a + c) / 12f;
            for (int q = 0; q < 12; q++) { var add = (all - mean[q]) * 0.40f; for (int i = 0; i < pic[q].Length; i++) pic[q][i] = C(V(pic[q][i]) + add); pal[q] = pic[q].Distinct().OrderBy(c => Lum(c)).ToArray(); order[q] = pic[q].Select(c => Array.IndexOf(pal[q], c)).ToArray(); }
        }
        Color32 Read(int q, int x, int y, int step, float wet) { int i = order[q][Fold(y, PH) * PW + Fold(x, PW)] + step; if (wet > 0f) { i = Mathf.RoundToInt(Mathf.Clamp(i, 0, pal[q].Length - 1) * Mathf.Lerp(1f, 0.27f, wet)); if (wet > 0.9f) q = 7; } return pal[q][Mathf.Clamp(i, 0, pal[q].Length - 1)]; }

        public void Bake(IList<CapeSheet> parts)
        {
            var all = new List<(CapeSheet.Cell c, CapeSheet.Chart m)>(); foreach (var p in parts)
            {
                var alive = new HashSet<CapeSheet.Chart>(p.tris.Where(t => t.sub == 0).Select(t => t.chart)); var by = new Dictionary<int, List<CapeSheet.Cell>>(); foreach (var c in p.cells) foreach (var r in c.ring) { if (!by.TryGetValue(r.id, out var l)) by[r.id] = l = new List<CapeSheet.Cell>(); l.Add(c); } float o = R(0f, 50f);
                foreach (var c in p.cells) { float n = Mathf.PerlinNoise(c.s / 95f + 7.3f + c.i * 0.37f + o, c.c.y / 120f + 3.1f) + R(-0.16f, 0.16f) + (c.front - 0.62f) * 0.42f; int fam = n < 0.31f ? 1 : n < 0.47f ? 0 : n < 0.64f ? 3 : 2; var near = c.ring.SelectMany(r => by[r.id]).Where(q => q != c && q.pic >= 0).Distinct().ToList(); c.pic = Enumerable.Range(0, 12).OrderBy(q => near.Count(z => z.pic == q) * 10f + (Family[q] == fam ? 0f : 1f) + R(0, 0.5f)).First(); if (near.Any(z => z.pic == c.pic)) same++; c.ox = rng.Next(PW); c.oy = rng.Next(PH); c.flip = rng.Next(2) * 2 - 1; if (alive.Contains(c.main)) all.Add((c, c.main)); foreach (var f in c.far) if (!f.unused && alive.Contains(f)) all.Add((c, f)); }
            }
            foreach (var (_, c) in all) { var q = c.face.SelectMany(f => f.p).ToList(); c.u0 = Mathf.Floor(q.Min(z => z.x)); c.v1 = Mathf.Ceil(q.Max(z => z.y)); c.w = Mathf.CeilToInt(q.Max(z => z.x) - c.u0) + 1; c.h = Mathf.CeilToInt(c.v1 - q.Min(z => z.y)) + 1; c.phase = R(0, 100); }
            var sky = new List<(int x, int y, int w)> { (0, 0, AW) }; int most = 0; (int x, int y) Place(int w, int h)
            {
                int bx = -1, by = int.MaxValue, bi = 0; for (int i = 0; i < sky.Count; i++) { int x = sky[i].x; if (x + w > AW) break; int y = 0, rest = w; for (int j = i; rest > 0; j++) { y = Mathf.Max(y, sky[j].y); rest -= sky[j].w; } if (y < by) { by = y; bx = x; bi = i; } }
                int left = w, k2 = bi; while (left > 0) { if (sky[k2].w <= left) { left -= sky[k2].w; sky.RemoveAt(k2); } else { sky[k2] = (sky[k2].x + left, sky[k2].y, sky[k2].w - left); left = 0; } } sky.Insert(bi, (bx, by + h, w)); if (bi + 1 < sky.Count && sky[bi + 1].y == by + h) { sky[bi] = (bx, by + h, w + sky[bi + 1].w); sky.RemoveAt(bi + 1); } if (bi > 0 && sky[bi - 1].y == by + h) { sky[bi - 1] = (sky[bi - 1].x, by + h, sky[bi - 1].w + sky[bi].w); sky.RemoveAt(bi); } most = Mathf.Max(most, by + h); return (bx, by);
            }
            Place(Dark.xMax + Pad, Dark.yMax + Pad); foreach (var (_, c) in all.OrderByDescending(q => q.m.h).ThenByDescending(q => q.m.w)) { int pd = c.far ? 1 : Pad, w = c.w + 2 * pd, h = c.h + 2 * pd; var (x, y) = Place(w, h); c.x = x + pd; c.y = y + pd; used += c.w * c.h; } height = (most + 3) / 4 * 4; img = new Color32[AW * height];
            for (int y = -Pad; y < Dark.height + Pad; y++) for (int x = -Pad; x < Dark.width + Pad; x++) img[(Dark.y + y) * AW + Dark.x + x] = Mul(Read(1, x + 4, y + 6, -1, 0f), 0.62f); Parallel.ForEach(all, q => Paint(q.c, q.m));
        }
        float Wet(Vector3 q) { float l = 11f + 5f * (Mathf.PerlinNoise(q.x * 0.045f + 11.3f, q.z * 0.045f + 4.7f) - 0.5f) + 3f * (Mathf.PerlinNoise((q.x + q.z) * 0.21f + 3.1f, 8.2f) - 0.5f); return q.y < l ? 1f : q.y < l + 2f ? 0.55f : 0f; }
        float Streak(float s, float y, float front) { float a = Mathf.PerlinNoise(s * 0.33f + ph[0], y * 0.011f + ph[1]), b = Mathf.PerlinNoise(s * 0.045f + ph[2], y * 0.016f + ph[3]), t = Mathf.Lerp(0.60f, 0.70f, front); return a > t && b > 0.42f ? a > t + 0.09f ? 1f : 0.5f : 0f; }

        void Paint(CapeSheet.Cell c, CapeSheet.Chart m)
        {
            int w = m.w, h = m.h, q = c.pic, ox = c.ox % Mathf.Max(1, PW - w + 1), oy = c.oy % Mathf.Max(1, PH - h + 1); var o = new Color32[w * h]; var has = new bool[w * h]; float phase = m.phase; float Worn(int x, int y) => Mathf.PerlinNoise(x * 0.07f + phase, y * 0.07f + phase * 1.7f); float vlo = 1e9f, vhi = -1e9f; foreach (var f in c.face) if (f.kind < 2) foreach (var z in f.p) { vlo = Mathf.Min(vlo, z.y); vhi = Mathf.Max(vhi, z.y); }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                var p = new Vector2(m.u0 + x + 0.5f, m.v1 - y - 0.5f); int at = -1; for (int f = 0; f < m.face.Count && at < 0; f++) if (P.Inside(m.face[f].p, p)) at = f; if (at < 0) continue; var (_, kind, e, len) = m.face[at]; if (m.far) p = m.from + m.dir * p.x; int step = 0; bool line = false; float dim = 1f, wn = Worn(x, y); var w3 = c.c + c.U * p.x + c.V * p.y;
                if (kind < 2) { if ((p.y - vlo) / Mathf.Max(1f, vhi - vlo) < 0.28f && Worn(x + 40, y) > 0.45f) step--; foreach (var (a, b, eo) in c.edge) { var ab = b - a; float dd = (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude))).magnitude; if (dd > 1f) continue; if (eo.y > 0.5f && wn > 0.27f) step = Mathf.Max(step, 4); else if (eo.x < -0.5f && wn > 0.36f) step = Mathf.Max(step, 3); } }
                else if (kind == 2) step = e.y > 0.5f ? 3 : e.y < -0.5f ? -2 : e.x < 0f ? 2 : -2;
                else if (len < 5f) { if (e.y < -0.5f || e.x > 0.5f) line = wn > 0.2f; else step = -1; }
                else { step = e.y > 0.5f ? 1 : -2; if (e.y <= 0.5f) dim = 0.82f; }
                float wet = Wet(w3), st = Streak(c.s + p.x, w3.y, c.front); if (st > 0f) step -= st > 0.9f ? 3 : 2; Color32 col = line ? pal[q][Mathf.RoundToInt((pal[q].Length - 1) * k.line * (1f - 0.6f * wet))] : Read(q, c.flip > 0 ? ox + x : PW - 1 - ox - x, oy + y, step, wet); o[y * w + x] = Mul(col, Mathf.Lerp(0.55f, 1.10f, c.front) * c.tone * dim); has[y * w + x] = true;
            }
            for (int pass = 0; pass < 7; pass++) { bool more = false; var h2 = (bool[])has.Clone(); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (has[y * w + x]) continue; for (int d = 0; d < 4; d++) { int X = x + (d == 1 ? -1 : d == 2 ? 1 : 0), Y = y + (d == 0 ? -1 : d == 3 ? 1 : 0); if (X >= 0 && Y >= 0 && X < w && Y < h && has[Y * w + X]) { o[y * w + x] = o[Y * w + X]; h2[y * w + x] = true; more = true; break; } } } has = h2; if (!more) break; }
            int pd = m.far ? 1 : Pad; for (int y = -pd; y < h + pd; y++) for (int x = -pd; x < w + pd; x++) { int i = Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1); img[(m.y + y) * AW + m.x + x] = has[i] ? o[i] : pal[q][0]; }
        }
        public Vector2 Uv(CapeSheet.Chart c, Vector2 u) => new Vector2((c.x + u.x - c.u0) / AW, 1f - (c.y + c.v1 - u.y) / height);
        public Vector2 DarkUv(float x, float y) => new Vector2((Dark.x + Mathf.PingPong(x, Dark.width)) / AW, 1f - (Dark.y + Mathf.PingPong(y, Dark.height)) / height);
        public Texture2D Texture() { var t = new Texture2D(AW, height, TextureFormat.RGBA32, true); var fl = new Color32[img.Length]; for (int y = 0; y < height; y++) Array.Copy(img, y * AW, fl, (height - 1 - y) * AW, AW); t.SetPixels32(fl); t.Apply(true); return t; }
    }

    /// <summary>岬の崖の全部：線を引く → 張り出しを割り付ける → 部品を彫る → 絵を焼く → 形にまとめる。段の草地の縁（Lawn）も、削れた縁に合わせて返す。</summary>
    public static class CapeRelief
    {
        public const int Seed = 109; const float D = P.D;
        /// <summary>風の来る向き（割り付けの向きでなく、世界の向き。試し5b と同じ）。</summary>
        static float Windward(Vector2 o) => Mathf.Max(0f, Vector3.Dot(P.Dir(o), CliffErosion.WindFrom));

        public sealed class Set { public CapeChain up, mid, low, high; public Vector2[] upLawn, midLawn; public CapeChain[] All => new[] { up, mid, low, high }; public string log = ""; public int open; }

        static CapeChain Chain(string name, IList<Vector2> pts, int[] edge, Vector2[] poly, Dictionary<int, float> limit, float top, float brief, float free, float convex, float concave)
        {
            var c = new CapeChain { name = name, line = new CapeLine(pts, edge, convex, concave), top = top, brief = brief, poly = poly }; int n = Mathf.CeilToInt(c.line.Length) + 1; var raw = new float[n]; c.wind = new float[n]; c.lim = new float[n]; c.inn = new float[n]; c.full = new bool[n]; c.light = new bool[n]; for (int s = 0; s < n; s++) { c.line.Read(s, out var p, out var o, out int e); c.wind[s] = Windward(o); float L = e == 99 ? 3f : limit != null && limit.TryGetValue(e, out float v) ? v : free; float d = 0f; if (poly != null && e != 99) { d = P.EdgeDist(poly, p / P.Person) * P.Person; if (!P.Inside(poly, p / P.Person)) d = -d; } raw[s] = Mathf.Max(2f, L + d); }
            c.lim = Ease(raw, 9, 6); return c;
        }
        /// <summary>まわり w の中のいちばん小さい値にしてから、まわり a の平均でなめらかにする。</summary>
        static float[] Ease(float[] v, int w, int a) { int n = v.Length; var m = new float[n]; for (int i = 0; i < n; i++) { float b = 1e9f; for (int j = Mathf.Max(0, i - w - a); j <= Mathf.Min(n - 1, i + w + a); j++) b = Mathf.Min(b, v[j]); m[i] = b; } var o = new float[n]; for (int i = 0; i < n; i++) { float s = 0; int c = 0; for (int j = Mathf.Max(0, i - a); j <= Mathf.Min(n - 1, i + a); j++) { s += m[j]; c++; } o[i] = s / c; } return o; }
        static void Mark(bool[] v, float a, float b) { for (int i = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a, b))); i <= Mathf.Min(v.Length - 1, Mathf.CeilToInt(Mathf.Max(a, b))); i++) v[i] = true; }
        static float S(CapeChain c, float r, float f) => c.line.Unmap(new Vector2(r, f) * P.Person).x;

        /// <summary>段の縁が、内へ入ってよい量（ドット）：空けておく所と、灯台・付属の建物のまわりの歩ける幅まで、柵（縁から 8、太さの半分 3）を残す。</summary>
        static void Inner(CapeChain c, float y, bool ring)
        {
            int n = c.inn.Length; var raw = new float[n]; c.room = new float[n]; float q = Mathf.Sqrt(0.5f); for (int s = 0; s < n; s++) { c.line.Read(s, out var pd, out _, out int e); var p = pd / P.Person; float b = 1.2f; foreach (var k in P.Keeps) if (k.y == y) { var l = k.Local(p); b = Mathf.Min(b, new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - k.size.x * 0.5f), Mathf.Max(0, Mathf.Abs(l.y) - k.size.y * 0.5f)).magnitude); } if (ring) { b = Mathf.Min(b, (p - P.Lighthouse).magnitude - 41f / P.Person - P.Ring); var a = p - P.Annex; var l = new Vector2((a.x + a.y) * q, (a.y - a.x) * q); b = Mathf.Min(b, new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - 56f / P.Person), Mathf.Max(0, Mathf.Abs(l.y) - 38f / P.Person)).magnitude - P.Ring); } c.room[s] = b * P.Person; foreach (var (r, f) in (y == P.Up ? P.UpTrees : P.MidTrees).Select(z => (z.r, z.f)).Concat((y == P.Up ? P.UpShrubs : P.MidShrubs).Select(z => (z.x, z.y)))) b = Mathf.Min(b, (p - new Vector2(r, f)).magnitude + 0.09f); raw[s] = e == 99 ? 0f : c.light[s] ? -22f : Mathf.Clamp(b * P.Person - 11f, 0f, 10f); }
            c.inn = Ease(raw, 6, 8);
        }

        public static Set Make(int seed, bool ink = true)
        {
            var set = new Set(); Vector2 U(int i) => P.UpP[(i + 18) % 18]; float T = P.Up, Tm = P.Mid; int nl = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), nh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser); float xl = (nl - 1) * P.Tread + 4f + P.LandL + 7f;
            // ---- 上の段：階段の上り口のうしろ（隠れる）→ 辺 9〜17 → 辺 0〜7 → 階段のわき（隠れる） ----
            {
                var pts = new List<Vector2> { new Vector2(-2.70f, 5.2f) }; var ed = new List<int> { 99 }; for (int i = 9; i < 26; i++) { pts.Add(U(i)); ed.Add(i % 18); } pts.Add(U(26)); ed.Add(99); pts.Add(new Vector2(-2.71f, 4.75f)); var c = set.up = Chain("上の段", pts, ed.ToArray(), P.UpP, P.UpLimit, T, 190f, 26f, 40f, 26f);
                float a = S(c, 5.1f, 5.02f), b = S(c, -6.78f, -0.62f); c.foot.Add((0f, c.brief)); c.foot.Add((a, c.tall)); c.foot.Add((b, c.brief)); Mark(c.light, S(c, 6.42f, 6.5f), S(c, -13.02f, -1.4f)); Mark(c.full, 0f, S(c, -2.35f, 5.75f)); Mark(c.full, S(c, -2.95f, 3.95f), c.line.Length);
                // アーチの付け根：岩場へ向かう面を、平らめに彫る
                Inner(c, P.Up, true); c.flats.Add(("アーチの付け根", S(c, -11.15f, -4.39f), S(c, -9.75f, -4.42f), -5f, 118f, 9f));
            }
            // ---- 中の段：上の段の中 → 辺 0〜8 → 上の段の中 ----
            {
                var pts = new List<Vector2> { new Vector2(-7.95f, -1.451f) }; var ed = new List<int>(); for (int i = 1; i <= 9; i++) { ed.Add(i - 1); pts.Add(P.MidP[i]); } ed.Add(8); pts.Add(new Vector2(5.55f, 5.91f)); var c = set.mid = Chain("中の段", pts, ed.ToArray(), P.MidP, P.MidLimit, Tm, 26f, 22f, 40f, 24f);
                float a = S(c, -2.62f, -1.36f), b = S(c, 6.95f, 0.35f); c.foot.Add((0f, c.tall)); c.foot.Add((a, c.brief)); c.foot.Add((b, c.tall)); Mark(c.light, S(c, 7.25f, 4.3f), c.line.Length); Inner(c, P.Mid, false);
                var lip = P.Keeps.First(k => k.name.EndsWith("滝の口")); float lr = P.Low((nl - 1) * P.Tread + 4f, P.LandDepth).x, rr = P.Low(xl, P.LandDepth).x; Mark(c.full, 0f, S(c, lip.c.x + 0.66f, -1.36f)); float l0 = S(c, lr - 0.12f, -0.52f), l1 = S(c, rr + 0.12f, -0.36f); Mark(c.full, l0, l1); Mark(c.full, S(c, 6.4f, 5.13f), c.line.Length);
                c.flats.Add(("滝の崖", S(c, P.FallFace[0].x, -1.407f), S(c, P.FallFace[1].x, -1.321f), -5f, P.Mid + 40f, 4f)); c.flats.Add(("洞窟の口", S(c, P.CaveFace[0].x, P.CaveFace[0].y), S(c, P.CaveFace[1].x, P.CaveFace[1].y), -5f, P.CaveH * P.Person + 4f, 3f)); c.flats.Add(("踊り場のうしろ", l0, l1, P.Mid - 24f, P.Mid + 40f, 2f)); for (int i = 0; i < c.inn.Length; i++) { c.line.Read(i, out var p, out _, out int e); if (e == 3 && p.x > 0.3f * 54f || e == 4 && p.x < 5.3f * 54f) c.inn[i] = Mathf.Min(c.inn[i], 4f); }
            }
            // ---- 階段と踊り場の下（うしろは、階段の石の壁。谷も、壁より前） ----
            {
                var c = set.low = Chain("下の階段の下", new[] { P.Low(28f, -7f), P.Low(xl, -7f), P.Low(xl, 66f) }, new[] { 0, 1 }, null, new Dictionary<int, float> { { 0, 10f }, { 1, 9f } }, P.Mid - 3f, 32f, 9f, 14f, 14f); c.tall = 32f; c.floor = 1f; float x1 = (nl - 1) * P.Tread + 4f; c.slope = s => Mathf.Min(P.Mid - 3f, P.Quay + (28f + s) / P.Tread * P.Riser - 3f); c.foot.Add((0f, 32f)); for (int i = 0; i < c.inn.Length; i++) c.inn[i] = -1f;
                c = set.high = Chain("上の階段の下", new[] { P.High((nh - 1) * P.Tread, -7f), P.High(30f, -7f) }, new[] { 0 }, null, new Dictionary<int, float> { { 0, 5f } }, P.Up - 3f, 192f, 5f, 14f, 14f); c.tall = 192f; c.floor = 1f; c.slope = s => P.Mid + ((nh - 1) * P.Tread - s) / P.Tread * P.Riser - 3f; c.foot.Add((0f, 192f)); for (int i = 0; i < c.inn.Length; i++) c.inn[i] = -1f;
            }
            var full = new CapeCarveRule(); var lite = CapeCarveRule.Light(); var wide = new CapeCarveRule { small = 34f, large = 62f, maxW = 58f, maxH = 66f, fold = 0.8f, bend = 3f, tilt = 0.10f }; int nth = 0; foreach (var c in set.All) Lay(c, seed + 1000 * nth++, c.poly == null ? wide : full, lite);
            set.open = set.All.Sum(c => c.parts.Sum(s => s.OpenEdges())); foreach (var c in set.All) { foreach (var s in c.parts) for (int i = 0; i < s.tris.Count; i++) { var t = s.tris[i]; t.a = Hold(c, t.a); t.b = Hold(c, t.b); t.c = Hold(c, t.c); s.tris[i] = t; } foreach (var s in c.parts) { for (int i = 0; i < s.top.Count; i++) s.top[i] = Hold(c, s.top[i]); s.tris.RemoveAll(t => Hidden(c, t)); } }
            if (ink) { set.up.ink = new CapeInk(seed + 7, full); set.up.ink.Bake(set.up.parts); set.mid.ink = set.low.ink = set.high.ink = new CapeInk(seed + 8, full); set.mid.ink.Bake(set.mid.parts.Concat(set.low.parts).Concat(set.high.parts).ToList()); } set.upLawn = Lawn(set.up, null); set.midLawn = Lawn(set.mid, new[] { P.MidP[9], P.MidP[10], P.MidP[11], P.MidP[12], P.MidP[13], P.MidP[14], new Vector2(-7.95f, 0.1f) }); return set;
        }

        /// <summary>出っぱりの上限を、ここで必ず守る：段の多角形から、上限より外へ出た点を、上限まで戻す（場所だけで決まるので、つながった面は、つながったまま）。</summary>
        static Vector3 Hold(CapeChain c, Vector3 l)
        {
            if (l.y < -5.5f) l.y = -5.5f; if (c.poly == null) return l; var q = new Vector2(l.x, -l.z) / P.Person; if (P.Inside(c.poly, q)) return l; float bd = 1e9f, lim = 0; Vector2 at = default; var L = c.poly == P.UpP ? P.UpLimit : P.MidLimit; for (int i = 0; i < c.poly.Length; i++) { Vector2 a = c.poly[i], b = c.poly[(i + 1) % c.poly.Length], ab = b - a, n = a + ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude); float d = (q - n).magnitude * P.Person, m = L.TryGetValue(i, out float v) ? v : 30f; if (d < bd - 0.01f) { bd = d; at = n; lim = m; } else if (d < bd + 0.01f) lim = Mathf.Min(lim, m); }
            if (bd <= lim) return l; q = at + (q - at) * (lim / bd); return new Vector3(q.x * P.Person, l.y, -q.y * P.Person);
        }
        /// <summary>ほかの段・岸壁の中に、すっかり隠れる面か。</summary>
        static bool Hidden(CapeChain c, CapeSheet.Tri t) { bool In(Vector2[] p, Vector3 v, float m) { var q = new Vector2(v.x, -v.z) / P.Person; return P.Inside(p, q) && P.EdgeDist(p, q) > m; } bool All(Func<Vector3, bool> f) => f(t.a) && f(t.b) && f(t.c); if (All(v => v.y < P.Quay - 3f && In(P.QuayP, v, 0.12f))) return true; if (c.poly != P.MidP && All(v => v.y < P.Mid - 5f && In(P.MidP, v, 0.5f))) return true; return c.poly != P.UpP && All(v => In(P.UpP, v, 0.55f) && v.y < P.Up - 5f); }

        // ---- 張り出しの割り付け ----
        static void Lay(CapeChain c, int seed, CapeCarveRule full, CapeCarveRule lite)
        {
            var rng = new System.Random(seed); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); float len = c.line.Length; var cut = new List<(float s, int kind)> { (0f, 2), (len, 2) }; foreach (var f in c.foot.Skip(1)) cut.Add((f.s, 2)); bool Free(float s, float room) => cut.All(q => Mathf.Abs(q.s - s) >= room);
            // 入隅は谷、出隅は張り出しにする（kind 2＝足もとの変わる所と両はし、1＝入隅の谷、0＝ふつうの谷、−1＝出隅の張り出しの左の谷）
            foreach (var q in c.line.corners.Where(q => q.turn < -24f)) if (Free(q.s, 20f)) cut.Add((q.s, 1)); var solid = new List<float>(); foreach (var q in c.line.corners.Where(q => q.turn > 27f)) { float w = Mathf.Clamp(q.arc + R(26f, 40f), 44f, 92f); float a = q.s - w * 0.5f, b = q.s + w * 0.5f; if (Free(a, 24f) && a > 0f) cut.Add((a, 0)); if (Free(b, 24f) && b < len) cut.Add((b, 0)); solid.Add(q.s); }
            cut.Sort((a, b) => a.s.CompareTo(b.s)); var all = new List<(float s, int kind)>(); for (int i = 0; i + 1 < cut.Count; i++)
            {
                all.Add(cut[i]); float a = cut[i].s, b = cut[i + 1].s, rest = b - a; if (solid.Any(q => q > a + 8f && q < b - 8f) && rest < 104f) continue; bool l = c.light[Mathf.Clamp((int)((a + b) * 0.5f), 0, c.light.Length - 1)]; float at = a; while (rest > 0f) { float w = l ? R(78f, 126f) : R(0, 1) < 0.35f ? R(36f, 48f) : R(56f, 98f); if (rest - w < 36f) w = rest; if (w > (l ? 134f : 102f)) w = rest * R(0.36f, 0.64f); rest -= w; at += w; if (rest < 1f) break; all.Add((at, 0)); }
            }
            all.Add(cut[cut.Count - 1]);
            foreach (var (s, kind) in all)
            {
                float t = Mathf.Max(c.TopAt(s), c.TopAt(Mathf.Clamp(s, 0, len))), H = t - c.tall, h = t; int i = all.FindIndex(q => q.s == s); float room = s <= 0f || s >= len ? 0f : Mathf.Min(full.sway, Mathf.Min(i > 0 ? s - all[i - 1].s : 99f, i + 1 < all.Count ? all[i + 1].s - s : 99f) * 0.27f); List<float> y = new List<float>(), x = new List<float>(), z = new List<float>(); float sg = rng.Next(2) * 2 - 1, L = c.Lim(s); while (true) { float f = L * Mathf.Lerp(0.58f, 1f, Mathf.Clamp01((t - h) / Mathf.Max(90f, H * 0.9f))), deep = kind == 1 ? R(12f, 22f) : c.poly == null ? R(4f, 9f) : R(0, 1) < 0.72f ? R(full.hollow0, full.hollow1) : R(17f, 26f); y.Add(h); x.Add(sg * R(0.5f, 1f) * room); z.Add(f - deep); if (R(0, 1) < 0.86f) sg = -sg; if (h <= c.tall) break; h = Mathf.Max(c.tall, h - R(36f, 78f)); if (h - c.tall < 20f) h = c.tall; } c.valleys.Add(new CapeValley { X0 = s, y = y.ToArray(), x = x.ToArray(), z = z.ToArray() });
            }
            // 部品に分ける：張り出し 2〜4つで1つ。足もとの変わる所と、軽い作りの境では、必ず分ける
            int from = 0; for (int i = 1; i < all.Count; i++)
            {
                bool L(int j) => c.light[Mathf.Clamp((int)((all[j].s + all[j - 1].s) * 0.5f), 0, c.light.Length - 1)]; bool stop = i == all.Count - 1 || all[i].kind == 2 || L(i) != L(i + 1) || i - from >= 4 || all[i].s - all[from].s > 250f; if (!stop) continue; float bot = c.foot.Last(f => f.s <= all[from].s + 0.5f).bot; bool lt = L(from + 1), sea = bot < 0f; c.parts.Add(new CapeSheet($"{c.name} {c.parts.Count + 1}", seed * 7 + from * 13 + 5, c, c.valleys.GetRange(from, i - from + 1).ToArray(), bot, lt, sea, lt ? lite : full)); from = i;
            }
        }

        // ---- 草地の縁 ----
        /// <summary>段の草地の多角形（人の背丈＝1）：崖の上の縁の点をつなぎ、段の中に隠れる側（back）を足す。</summary>
        static Vector2[] Lawn(CapeChain c, Vector2[] back) { var o = new List<Vector2>(); foreach (var s in c.parts) foreach (var v in s.top) { var q = new Vector2(v.x, -v.z) / P.Person; if (o.Count == 0 || (o[o.Count - 1] - q).magnitude > 0.004f) o.Add(q); } if (back != null) o.AddRange(back); return o.ToArray(); }

        // ---- 形にまとめる（材質の番号：0＝岩、1＝芝、2＝垂れる草、3＝つる）。turf を渡すと、芝の面は、形に入れず、turf に入れて返す（段1 その2b の草木は、同じ所を、草地の地面の絵で張る） ----
        public static PixelMeshBuilder Mesh(Set set, CapeChain[] cs, Vector2 grassUv, List<(Vector3 a, Vector3 b, Vector3 c)> turf = null)
        {
            var b = new PixelMeshBuilder(4); b.SetUvScale(1, grassUv); Vector2 G(Vector3 p) => new Vector2(p.x, p.z); foreach (var c in cs)
            {
                foreach (var s in c.parts) foreach (var t in s.tris) { Vector3 A = CapeLine.World(t.a), B = CapeLine.World(t.b), C = CapeLine.World(t.c), n = CapeLine.WorldDir(t.n); if (t.sub == 1 && turf != null) turf.Add(Vector3.Cross(B - A, C - A).y >= 0 ? (A, B, C) : (A, C, B)); else if (t.sub == 1) b.AddTriangle(1, A, B, C, G(A), G(B), G(C), n); else b.AddTriangle(0, A, B, C, c.ink.Uv(t.chart, t.ua), c.ink.Uv(t.chart, t.ub), c.ink.Uv(t.chart, t.uc), CapeLine.WorldDir(t.na), CapeLine.WorldDir(t.nb), CapeLine.WorldDir(t.nc), n); }
                if (c.poly != null) continue;
                // 階段の下：岩の上の面と、左右のはしのふた（うしろの石の壁まで）
                foreach (var s in c.parts) for (int i = 0; i + 1 < s.top.Count; i++) { Vector3 a = s.top[i], d = s.top[i + 1]; Vector3 K(Vector3 v) { var q = c.line.Unmap(new Vector2(v.x, -v.z)); return c.line.Map(q.x, v.y, -0.5f); } Vector3 A = CapeLine.World(a), B = CapeLine.World(d), E = CapeLine.World(K(d)), H = CapeLine.World(K(a)); if (turf != null) { bool ok = Vector3.Cross(B - A, E - A).y + Vector3.Cross(E - A, H - A).y >= 0; turf.Add(ok ? (A, B, E) : (A, E, B)); turf.Add(ok ? (A, E, H) : (A, H, E)); } else b.AddQuadFacing(1, A, B, E, H, G(A), G(B), G(E), G(H), Vector3.up); }
                foreach (var (l, sg) in new[] { (c.parts[0].endL, -1f), (c.parts[c.parts.Count - 1].endR, 1f) }) for (int i = 0; i + 1 < l.Count; i++) { Vector3 K(Vector3 v) { var q = c.line.Unmap(new Vector2(v.x, -v.z)); return c.line.Map(q.x, v.y, -0.5f); } var o = c.line.Out(sg < 0 ? 0f : c.line.Length); b.AddQuadFacing(0, CapeLine.World(l[i]), CapeLine.World(K(l[i])), CapeLine.World(K(l[i + 1])), CapeLine.World(l[i + 1]), c.ink.DarkUv(0, 0), c.ink.DarkUv(9, 0), c.ink.DarkUv(9, l[i].y - l[i + 1].y), c.ink.DarkUv(0, l[i].y - l[i + 1].y), CapeLine.WorldDir(new Vector3(o.z, 0, -o.x) * sg)); }
            }
            return b;
        }

        /// <summary>焼いた絵を保存して、材質を作る（中身が同じなら、書かない）。</summary>
        public static (Material up, Material mid) Save(Set set)
        {
            Material One(CapeInk k, string n) { string rel = "Cape1/cape_relief_" + n.ToLowerInvariant() + ".png", p = PixelAssetUtil.TextureFolder + "/" + rel; if (k.height > 2048) throw new InvalidOperationException($"崖の絵が高すぎる：{n} {k.height}"); var t = k.Texture(); var png = t.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(t); if (!File.Exists(p) || !File.ReadAllBytes(p).SequenceEqual(png)) { File.WriteAllBytes(p, png); AssetDatabase.ImportAsset(p); } var m = CornerBuilder.Lit("Cape1/M_Cape_Relief" + n, rel, Color.white, 0.1f); if (m.GetFloat("_Cull") != 0f) { m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); } return m; /* 両面：重なった面の、細い裏側が、穴に見えないように */ } return (One(set.up.ink, "Up"), One(set.mid.ink, "Mid"));
        }

        // ================= 草・花・つる（置く場所の表） =================
        /// <summary>置く物1つ。a〜b＝縁の線の両はし（L）、o＝外の向き、len＝下へ垂れる長さ（ドット）、size＝大きさ（絵の倍率。低木は、人の背丈の何倍か）。</summary>
        public sealed class Plant { public string place, kind; public Vector3 a, b, o; public float size, len; public int v; public bool mirror; public Vector3 Mid => (a + b) * 0.5f; }

        /// <summary>段の上の縁を、道のりの順の点の列にする（隠れる所は除く）。</summary>
        internal static List<(Vector3 p, float s)> Rim(CapeChain c) { var l = new List<(Vector3, float)>(); foreach (var t in c.parts) foreach (var v in t.top) { var q = c.line.Unmap(new Vector2(v.x, -v.z)); if (l.Count == 0 || (l[l.Count - 1].Item1 - v).magnitude > 0.3f) l.Add((v, q.x)); } return l; }
        /// <summary>縁に、物を置かない所か（滝の口、踊り場、階段の上り口、段の中）。</summary>
        internal static bool Bare(CapeChain c, float s) => c.Any(c.full, s, s);
        internal static bool Fall(CapeChain c, float s, float half) { foreach (var f in c.flats) if (f.n == "滝の崖" && s + half > f.s0 && s - half < f.s1) return true; return false; }
        static bool Kept(Vector3 v) { var q = new Vector2(v.x, -v.z) / P.Person; return P.Keeps.Any(k => v.y > k.y - 4f && v.y < k.y + 81f && k.In(q, 0.06f)); }

        static bool Over(Plant p) { var d = p.o * (p.kind == "つる" ? 6.1f + p.len * 0.16f : 5f + p.len * 0.2f); return new[] { p.a, p.b, p.a + d, p.b + d }.Any(v => P.SeaKeeps.Any(k => k.In(new Vector2(v.x, -v.z) / P.Person, 0.04f))); }
        public static List<Plant> Dress(Set set, int seed)
        {
            var rng = new System.Random(seed + 77); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); var o = new List<Plant>(); string Pick(params (string k, float w)[] l) { float r = R(0f, l.Sum(q => q.w)); foreach (var (k, w) in l) { r -= w; if (r <= 0f) return k; } return l[0].k; } Vector3 Outward(Vector3 a, Vector3 b) { var e = Vector3.Cross(b - a, Vector3.up); e.y = 0; return e.normalized; }
            foreach (var c in new[] { set.up, set.mid })
            {
                string at = c.name + "の上の縁"; var rim = Rim(c); var len = new float[rim.Count]; for (int i = 1; i < rim.Count; i++) len[i] = len[i - 1] + (rim[i].p - rim[i - 1].p).magnitude; bool Ok(int i) => !Bare(c, rim[i].s) && !Bare(c, rim[i + 1].s) && !Fall(c, (rim[i].s + rim[i + 1].s) * 0.5f, Mathf.Abs(rim[i + 1].s - rim[i].s) * 0.5f + 1f) && (rim[i + 1].p - rim[i].p).magnitude < 60f; bool Back(int i) => c.Any(c.light, rim[i].s, rim[i].s);
                Vector3 At(float d, out int k) { k = Mathf.Clamp(Array.FindIndex(len, v => v > d) - 1, 0, rim.Count - 2); return Vector3.Lerp(rim[k].p, rim[k + 1].p, Mathf.InverseLerp(len[k], len[k + 1], d)); }
                // 縁からかぶさる草：40〜150 ドットずつ、間をあけて。長さは、ひと続きごとに変える
                float pos = R(0f, 20f); while (pos < len[rim.Count - 1]) { At(pos, out int k0); bool bk = Back(k0); float run = bk ? R(40f, 110f) : R(48f, 150f), drop = R(0, 1) < 0.45f ? R(28f, 32f) : R(21f, 28f); int row = rng.Next(4); for (int i = k0; i + 1 < rim.Count && len[i] < pos + run; i++) { if (!Ok(i)) continue; float d0 = Mathf.Max(pos, len[i]), d1 = Mathf.Min(pos + run, len[i + 1]); if (d1 - d0 < 2f) continue; Vector3 a = At(d0 + 0.01f, out _), b = At(d1 - 0.01f, out _); o.Add(new Plant { place = at, kind = "草の縁", a = a, b = b, o = Outward(a, b), len = drop, v = row }); } pos += run + (bk ? R(60f, 160f) : R(10f, 44f)); }
                // つる
                pos = R(20f, 60f); while (pos < len[rim.Count - 1] - 30f) { var m = At(pos, out int k); bool bk = Back(k); if (Ok(k)) { Vector3 a = At(pos - 22f, out _), b = At(pos + 22f, out _), e = Outward(a, b), al = Vector3.Cross(Vector3.up, e); if (Vector3.Dot(b - a, al) < 0f) al = -al; float far = Enumerable.Range(-5, 11).Max(q => Vector3.Dot(At(pos + q * 5f, out _) - m, e)); m += e * Mathf.Clamp(far, 0f, 6f); bool air = (m - al * 28f - At(Mathf.Max(0f, pos - 28f), out _)).magnitude > 9f || (m + al * 28f - At(pos + 28f, out _)).magnitude > 9f; if (!Bare(c, rim[k].s) && !Fall(c, rim[k].s, 32f) && !air) o.Add(new Plant { place = at, kind = "つる", a = m - al * 28f, b = m + al * 28f, o = e, len = R(0, 1) < 0.3f ? R(42f, 54f) : R(18f, 42f), v = R(0, 1) < 0.5f ? 1 : R(0, 1) < 0.6f ? 3 : 2, mirror = rng.Next(2) == 0 }); } pos += bk ? R(170f, 330f) : R(40f, 95f); }
                // 縁の内側の草と花（根もとは、縁から 3〜9 内）
                pos = R(5f, 25f); while (pos < len[rim.Count - 1] - 10f) { var m = At(pos, out int k); bool bk = Back(k); if (Ok(k)) { var e = Outward(rim[k].p, rim[k + 1].p); m -= e * R(2f, 6f); string kd = Pick(("草", 0.42f), ("花", 0.24f), ("花2", 0.20f), ("白い花", 0.09f), ("しだ", 0.05f)); o.Add(new Plant { place = at, kind = kd, a = m, b = m, o = e, size = Size(kd, R(0f, 1f)), v = rng.Next(4), mirror = rng.Next(2) == 0 }); } pos += bk ? R(60f, 130f) : R(22f, 52f); }
                // 棚
                foreach (var p in c.parts)
                {
                    foreach (var (a, b, e, rimSide, id) in p.green) if (!rimSide && !Fall(c, c.line.Unmap(new Vector2((a.x + b.x) * 0.5f, -(a.z + b.z) * 0.5f)).x, (a - b).magnitude * 0.5f + 9f)) o.Add(new Plant { place = c.name + "の棚", kind = "草の縁", a = a, b = b, o = e, len = 23f + (id * 37 % 10), v = id * 7 % 4 });
                    foreach (var l in p.ledges)
                    {
                        if (l.area < 50f || l.depth < 6f)
                        {
                            // 細い段（棚に数えない所）：小さい草・花・短いつるを、半分ほどに
                            if (l.area < 16f || l.depth < 1.8f || R(0, 1) > 0.85f || c.Any(c.light, c.line.Unmap(new Vector2(l.p.x, -l.p.z)).x, c.line.Unmap(new Vector2(l.p.x, -l.p.z)).x) || c.Flat(c.line.Unmap(new Vector2(l.p.x, -l.p.z)).x, l.p.y) > 0.2f) continue; string ks = Pick(("草", 0.40f), ("花", 0.20f), ("花2", 0.18f), ("つる", 0.22f)); var al2 = Vector3.Cross(Vector3.up, l.n); var m2 = l.p + al2 * (R(-0.3f, 0.3f) * l.wide) + l.n * (l.depth * 0.3f); if (ks == "つる" && Fall(c, c.line.Unmap(new Vector2(l.p.x, -l.p.z)).x, 34f)) ks = "草"; if (ks == "つる") { m2 += l.n * 1.5f; o.Add(new Plant { place = c.name + "の細い段", kind = ks, a = m2 - al2 * 28f, b = m2 + al2 * 28f, o = l.n, len = R(14f, 32f), v = R(0, 1) < 0.5f ? 1 : 3, mirror = rng.Next(2) == 0 }); } else o.Add(new Plant { place = c.name + "の細い段", kind = ks, a = m2, b = m2, o = l.n, size = ks == "草" ? R(0.42f, 0.60f) : R(0.8f, 1.1f), v = rng.Next(4), mirror = rng.Next(2) == 0 }); continue;
                        }
                        var q = c.line.Unmap(new Vector2(l.p.x, -l.p.z)); if (c.Flat(q.x, l.p.y) > 0.4f || !l.grass && R(0, 1) < 0.10f) continue; var al = Vector3.Cross(Vector3.up, l.n); int n = l.grass ? Mathf.Clamp(Mathf.RoundToInt(l.wide / 15f), 2, 7) : l.wide > 24f ? 2 : 1; float room = Mathf.Clamp((l.depth + 18f) / 32f, 0.75f, 1.2f);
                        for (int i = 0; i < n; i++) { float x = n == 1 ? 0f : Mathf.Lerp(-0.36f, 0.36f, i / (n - 1f)) * l.wide; string kd = Pick(("草", 0.34f), ("花", 0.26f), ("花2", 0.24f), ("白い花", 0.10f), ("しだ", 0.06f)); var m = l.p + al * (x + R(-3f, 3f)) + l.n * R(-1f, Mathf.Min(4f, l.depth * 0.2f)); o.Add(new Plant { place = c.name + "の棚", kind = kd, a = m, b = m, o = l.n, size = Size(kd, R(0f, 1f)) * room * (l.grass && Mathf.Abs(x) < l.wide * 0.2f ? 1.25f : 1f), v = rng.Next(4), mirror = rng.Next(2) == 0 }); }
                        if (l.wide > 26f && R(0, 1) < 0.7f && !Fall(c, q.x, 34f)) { var m = l.p + al * R(-0.25f, 0.25f) * l.wide + l.n * (l.depth * 0.5f + 1f); o.Add(new Plant { place = c.name + "の棚", kind = "つる", a = m - al * 28f, b = m + al * 28f, o = l.n, len = R(16f, 40f), v = R(0, 1) < 0.5f ? 1 : 3, mirror = rng.Next(2) == 0 }); }
                    }
                }
            }
            o.RemoveAll(p => p.size > 0f && Kept(p.a) || p.size <= 0f && Over(p)); return o;
        }
        static float Size(string k, float r) => k == "草" ? Mathf.Lerp(0.40f, 0.62f, r) : k == "白い花" ? Mathf.Lerp(0.42f, 0.56f, r) : k == "しだ" ? Mathf.Lerp(0.40f, 0.50f, r) : Mathf.Lerp(0.8f, 1.05f, r);

        /// <summary>垂れる草とつるの形（材質の番号：0＝草の縁、1＝つる）。絵の上の方は、段の上に寝かせ、縁で折って、下へ垂らす。</summary>
        public static PixelMeshBuilder Hang(List<Plant> l)
        {
            var b = new PixelMeshBuilder(2); float u = 0f; foreach (var p in l)
            {
                bool ivy = p.kind == "つる"; if (!ivy && p.kind != "草の縁") continue; float tall = ivy ? 56f : 32f, q0 = tall - p.len, wide = (p.b - p.a).magnitude; Vector3 lift = Vector3.up * (ivy ? 1.3f : 0.9f) + p.o * (ivy ? 2.6f : 2.0f), dn = Vector3.down * p.len + p.o * (ivy ? 3.5f + p.len * 0.16f : 3f + p.len * 0.20f); float V(float q) => ivy ? 1f - q / 56f : 1f - (p.v * 32f + q) / 128f; float u0 = ivy ? p.v * 0.25f : u / 128f, u1 = ivy ? u0 + 0.25f : (u + wide) / 128f; if (ivy && p.mirror) (u0, u1) = (u1, u0); if (!ivy) u += wide; int s = ivy ? 1 : 0; Vector3 W(Vector3 v) => CapeLine.World(v); var up = Vector3.up; var o = CapeLine.WorldDir(p.o); var n = (o + up).normalized;
                Vector3 A = W(p.a + lift), B = W(p.b + lift), C = W(p.b + lift + dn), E = W(p.a + lift + dn); b.AddQuad(s, E, A, B, C, new Vector2(u0, V(tall - 0.05f)), new Vector2(u0, V(q0)), new Vector2(u1, V(q0)), new Vector2(u1, V(tall - 0.05f)), n, n, n, n, o);
                bool mir = q0 < 5f; float inn = mir ? 7f : Mathf.Min(q0, ivy ? 26f : 16f); var bk = -p.o * inn + Vector3.up * 0.25f; b.AddQuad(s, A, W(p.a + lift + bk), W(p.b + lift + bk), B, new Vector2(u0, V(mir ? 0.05f : q0)), new Vector2(u0, V(mir ? inn : q0 - inn + 0.05f)), new Vector2(u1, V(mir ? inn : q0 - inn + 0.05f)), new Vector2(u1, V(mir ? 0.05f : q0)), n, n, n, n, up);
            }
            return b;
        }
        /// <summary>草・花の板（今ある草木の絵）。面の向きは、上でなく、外と上の間にする（日かげの縁で、黒くつぶれないように）。</summary>
        public static void Cards(Transform root, List<Plant> all, float hide)
        {
            string[] nm = { "草", "高い草", "白い花", "花", "しだ", "花2" }, mt = { "M_GrassTuft", "M_GrassTall", "M_Seaside1b_GrassTallWhite", "M_FlowerBed", "M_Seaside1b_Fern", "M_FlowerBed02" }; float[] sz = { 56, 64, 64, 24, 64, 28 }; foreach (var g in all.Where(p => Array.IndexOf(nm, p.kind) >= 0).GroupBy(c => { var w = CapeLine.World(c.a); return (Mathf.FloorToInt(w.x / 4f), Mathf.FloorToInt(w.z / 4f)); }).OrderBy(g => g.Key))
            {
                var o = new Vector3((g.Key.Item1 + 0.5f) * 4f, 0, (g.Key.Item2 + 0.5f) * 4f); var kinds = g.Select(c => Array.IndexOf(nm, c.kind)).Distinct().OrderBy(k => k).ToList(); var go = new GameObject($"崖の草の区画 {g.Key.Item1},{g.Key.Item2}"); go.SetActive(false); go.transform.SetParent(root, false); go.transform.position = o; var list = new List<PixelBillboards.Card>(); Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (var c in g) { int k = Array.IndexOf(nm, c.kind); float z = sz[k] * D * c.size, u0 = c.v / 4f, u1 = (c.v + 1) / 4f; if (c.mirror) (u0, u1) = (u1, u0); var w = CapeLine.World(c.a); var l = w - o; list.Add(new PixelBillboards.Card { position = l, size = new Vector2(z, z), uvRect = new Vector4(u0, 0f, u1, 1f), normal = (CapeLine.WorldDir(c.o) * 0.9f + Vector3.up).normalized, material = kinds.IndexOf(k), phase = Mathf.Repeat(w.x * 0.37f + w.z * 0.61f, 1f) }); lo = Vector3.Min(lo, l - new Vector3(z, 0, z)); hi = Vector3.Max(hi, l + Vector3.one * z); }
                var bb = go.AddComponent<PixelBillboards>(); bb.facing = PixelBillboards.FacingMode.VerticalAxis; bb.pivot = PixelBillboards.PivotMode.Bottom; bb.cards = list; bb.materials = kinds.Select(k => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{mt[k]}.mat")).ToArray(); bb.drawWithRenderer = false; bb.castShadows = UnityEngine.Rendering.ShadowCastingMode.On; bb.receiveShadows = true; bb.depthBulge = 0.6f; bb.grid = 4; bb.hideBelowPixelsPerUnit = hide; bb.windSwayDots = 0f; bb.windGroupDots = 0f; bb.windAmplitudeDots = 0f; bb.localBounds = new Bounds((lo + hi) * 0.5f, hi - lo + Vector3.one * 0.1f); go.SetActive(true);
            }
        }
        /// <summary>置く場所の表（文字）。1行に1つ。r・f・幅・長さは、人の背丈＝1。高さはドット。</summary>
        public static string Table(List<Plant> l)
        {
            var s = new System.Text.StringBuilder("# 岬の崖の、草・花・つるの場所の表（2026-12-27。Phase 4 段1 その2a）\n# r・f＝割り付けの右と奥（人の背丈＝1）、高さ＝海の面からのドット、向き＝外の向き（度。右が 0、奥が 90）、幅・垂れる長さ＝人の背丈＝1、大きさ＝絵の倍率（低木は、高さ÷人の背丈）\n場所\t種類\tr\tf\t高さ\t向き\t幅\t垂れる長さ\t大きさ\t絵の番号\t裏返し\n"); foreach (var p in l) { var m = p.Mid; s.Append($"{p.place}\t{p.kind}\t{m.x / P.Person:F3}\t{-m.z / P.Person:F3}\t{m.y:F1}\t{Mathf.Atan2(-p.o.z, p.o.x) * Mathf.Rad2Deg:F0}\t{(p.b - p.a).magnitude / P.Person:F2}\t{p.len / P.Person:F2}\t{p.size:F2}\t{p.v}\t{(p.mirror ? 1 : 0)}\n"); } return s.ToString();
        }

        // ================= 上から見た図 =================
        /// <summary>上から見た図の線を、文字で書き出す（`Pipeline/phase4_s1/plan_map.py relief` が読む）。1行に1本：名前、タブ、r,f の並び（人の背丈＝1）。</summary>
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/4 上から見た図の線を書き出す（彫った崖）")]
        static void LinesMenu() { File.WriteAllText("Logs/cape_relief_lines.txt", Lines()); Debug.Log("[PixelCity] Logs/cape_relief_lines.txt に書いた。"); }
        public static string Lines()
        {
            var set = Make(Seed, false); var pl = Dress(set, Seed); var sb = new System.Text.StringBuilder(); void Row(string n, IEnumerable<Vector2> q) => sb.Append(n + "\t" + string.Join(" ", q.Select(v => $"{v.x:F3},{v.y:F3}")) + "\n"); Vector2 Pl(CapeChain c, float s, float z) { var m = c.line.Map(s, 0f, z); return new Vector2(m.x, -m.z) / P.Person; }
            Row("lawn_up", set.upLawn); Row("lawn_mid", set.midLawn);
            foreach (var (c, id) in new[] { (set.up, "up"), (set.mid, "mid"), (set.low, "low"), (set.high, "high") })
            {
                int n = c.lim.Length; var far = Enumerable.Repeat(-99f, n).ToArray(); foreach (var t in c.parts.SelectMany(s => s.tris)) foreach (var v in new[] { t.a, t.b, t.c }) { var q = c.line.Unmap(new Vector2(v.x, -v.z)); int i = Mathf.Clamp(Mathf.RoundToInt(q.x), 0, n - 1); far[i] = Mathf.Max(far[i], q.y); }
                var o = new List<Vector2>(); for (int i = 0; i < n; i += 3) { float z = Enumerable.Range(-5, 11).Where(k => i + k >= 0 && i + k < n).Max(k => far[i + k]); if (z > -50f) o.Add(Pl(c, i, z)); } Row("rock_" + id, o); foreach (var f in c.flats) Row("flat_" + f.n, Enumerable.Range(0, 9).Select(i => Pl(c, Mathf.Lerp(f.s0, f.s1, i / 8f), f.z)));
            }
            Row("green", pl.Where(p => p.size > 0f).Select(p => new Vector2(p.Mid.x, -p.Mid.z) / P.Person)); Row("vine", pl.Where(p => p.kind == "つる").Select(p => new Vector2(p.Mid.x, -p.Mid.z) / P.Person)); return sb.ToString();
        }

        // ================= 柵 =================
        /// <summary>削れた縁の内側に沿う、柵の線（割り付けの r・f と、高さ）。道のり s0〜s1。杭の間は 27 ドット。縁から 7 ドットより内側、元の線から 9 ドットより内側。</summary>
        public static Vector3[] Rail(CapeChain c, float r0, float f0, float r1, float f1, float y)
        {
            float s0 = S(c, r0, f0), s1 = S(c, r1, f1); var rim = Rim(c); int n = c.lim.Length; var back = new float[n]; for (int i = 0; i + 1 < rim.Count; i++) { Vector2 A = c.line.Unmap(new Vector2(rim[i].p.x, -rim[i].p.z)), B = c.line.Unmap(new Vector2(rim[i + 1].p.x, -rim[i + 1].p.z)); if (Mathf.Abs(B.x - A.x) > 90f) continue; int k0 = Mathf.RoundToInt(Mathf.Min(A.x, B.x)), k1 = Mathf.RoundToInt(Mathf.Max(A.x, B.x)); for (int k = Mathf.Max(0, k0); k <= Mathf.Min(n - 1, k1); k++) back[k] = Mathf.Max(back[k], -Mathf.Lerp(A.y, B.y, k1 == k0 ? 0f : A.x < B.x ? (k - k0) / (float)(k1 - k0) : (k1 - k) / (float)(k1 - k0))); }
            var w = new float[n]; for (int i = 0; i < n; i++) { float m = 0; for (int q = -15; q <= 15; q++) if (i + q >= 0 && i + q < n) m = Mathf.Max(m, back[i + q]); w[i] = Mathf.Max(9f, m + 7f); } var o = new List<Vector3>(); int N = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / 27f)); for (int i = 0; i <= N; i++) { float s = Mathf.Lerp(s0, s1, i / (float)N), a = 0; int k = 0; for (int q = -12; q <= 12; q++) { a += w[Mathf.Clamp(Mathf.RoundToInt(s) + q, 0, n - 1)]; k++; } a /= k; for (int q = -8; q <= 8; q++) a = Mathf.Min(a, Mathf.Max(7f, c.room[Mathf.Clamp(Mathf.RoundToInt(s) + q, 0, n - 1)] - 5.5f)); var v = c.line.Map(s, 0f, -a); o.Add(new Vector3(v.x / P.Person, -v.z / P.Person, y)); } return o.ToArray();
        }

        // ================= 数える（第5節） =================
        public static string Stats(Set set, List<Plant> plants)
        {
            string log = ""; float M(List<float> l, float q) { if (l.Count == 0) return 0f; l.Sort(); return l[(int)((l.Count - 1) * q)]; } var hollow = new List<float>(); var notch = new List<float>(); float[] low = new float[2], cnt = new float[2], lowAll = new float[2], cntAll = new float[2], rimZ = new float[2]; int traces = 0, over = 0; float most = 0; var fwd = new List<float>[] { new List<float>(), new List<float>(), new List<float>() };
            foreach (var c in new[] { set.up, set.mid })
            {
                int L = c.lim.Length, H = Mathf.RoundToInt(c.top); var z = new float[L * H]; for (int i = 0; i < z.Length; i++) z[i] = -60f; foreach (var s in c.parts) foreach (var t in s.tris)
                {
                    Vector3 Q(Vector3 v) { var q = c.line.Unmap(new Vector2(v.x, -v.z)); return new Vector3(q.x, v.y, q.y); } Vector3 p0 = Q(t.a), p1 = Q(t.b), p2 = Q(t.c); if (Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) - Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) > 90f) continue; float ar = (p1.x - p0.x) * (p2.y - p0.y) - (p1.y - p0.y) * (p2.x - p0.x); if (Mathf.Abs(ar) < 1e-3f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))), x1 = Mathf.Min(L - 1, (int)Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))), y0 = Mathf.Max(0, (int)Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float X = x + 0.5f, Y = y + 0.5f, u = ((p1.x - X) * (p2.y - Y) - (p1.y - Y) * (p2.x - X)) / ar, v = ((p2.x - X) * (p0.y - Y) - (p2.y - Y) * (p0.x - X)) / ar, w = 1 - u - v; if (u < -1e-4f || v < -1e-4f || w < -1e-4f) continue; float d = u * p0.z + v * p1.z + w * p2.z; if (d > z[y * L + x]) z[y * L + x] = d; }
                }
                var use = new bool[L]; for (int x = 0; x < L; x++) { c.line.Read(x, out _, out _, out int e); use[x] = e != 99 && !c.light[x]; } int Bot(int x) => Mathf.RoundToInt(Mathf.Max(0f, c.foot.Last(f => f.s <= x + 0.5f).bot));
                for (int x = 0; x < L; x++) { if (!use[x]) continue; int w = c.wind[x] > 0.5f ? 0 : 1, y = H - 1; float thr = c.lim[x] < 12f ? 0f : c.lim[x] * 0.2f; while (y > Bot(x) && z[y * L + x] < thr) y--; if (H - 1 - y > 110) continue; float d = (H - 1 - y) / P.Person; if (z[(H - 1) * L + x] > -50f) { lowAll[w] += d; cntAll[w]++; rimZ[w] += z[(H - 1) * L + x]; if (!c.full[x]) { low[w] += d; cnt[w]++; } } }
                var hit = new bool[L * H]; for (int y = 0; y < H; y++) { int from = -1; for (int x = 0; x <= L; x++) { bool gr = false; if (x < L && use[x] && z[y * L + x] > -50f) { float me = z[y * L + x], l = 0, r = 0; for (int q = 1; q <= 14; q++) { if (x - q >= 0) l = Mathf.Max(l, z[y * L + x - q] - me); if (x + q < L) r = Mathf.Max(r, z[y * L + x + q] - me); } gr = l >= 5f && r >= 5f; } if (gr && from < 0) from = x; if (!gr && from >= 0) { hit[y * L + (from + x - 1) / 2] = true; from = -1; } } }
                for (int x = 0; x < L; x++) { if (!use[x]) continue; int n = 0, b = Bot(x) + 4; for (int y = b; y < H; y++) { bool h = false; for (int q = -4; q <= 4 && !h; q++) if (x + q >= 0 && x + q < L) h = hit[y * L + x + q]; if (h) n++; } if (n >= 0.9f * (H - b)) { traces++; x += 8; } }
                for (int y = 20; y < H; y += 10) for (int x = 0; x < L; x++) if (hit[y * L + x] && y > Bot(x) + 10 && c.Flat(x, y) < 0.3f) { float l = 0, r = 0, me = z[y * L + x]; for (int q = 1; q <= 40; q++) { if (x - q >= 0) l = Mathf.Max(l, z[y * L + x - q]); if (x + q < L) r = Mathf.Max(r, z[y * L + x + q]); } hollow.Add((Mathf.Min(l, r) - me) / P.Person); }
                for (int x = 4; x < L - 4; x++) if (use[x] && Bot(x) == 0 && c.Flat(x, 20f) < 0.3f) { float up = Enumerable.Range(46, 14).Select(y => z[y * L + x]).OrderBy(v => v).ElementAt(7), lo = Enumerable.Range(5, 17).Select(y => z[y * L + x]).OrderBy(v => v).ElementAt(8); if (up > 4f && lo > -50f) notch.Add((up - lo) / P.Person); }
                for (int x = 0; x < L; x++) if (use[x] && !c.full[x]) { int b = Bot(x); for (int k = 0; k < 3; k++) { int y = k == 0 ? H - 70 : k == 1 ? (H + b) / 2 : Mathf.Max(b + 14, b == 0 ? 60 : 0); float v = -99f; for (int q = -20; q <= 20; q++) if (x + q >= 0 && x + q < L) v = Mathf.Max(v, z[y * L + x + q]); if (v > -50f) fwd[k].Add(v); } }
                var lim = c.poly == P.UpP ? P.UpLimit : P.MidLimit; foreach (var s in c.parts) foreach (var t in s.tris) foreach (var v in new[] { t.a, t.b, t.c }) { var q = new Vector2(v.x, -v.z) / P.Person; if (P.Inside(c.poly, q)) continue; float bd = 1e9f; for (int i = 0; i < c.poly.Length; i++) if (lim.TryGetValue(i, out float m)) bd = Mathf.Min(bd, P.SegDist(c.poly[i], c.poly[(i + 1) % c.poly.Length], q) * P.Person - m); else bd = Mathf.Min(bd, P.SegDist(c.poly[i], c.poly[(i + 1) % c.poly.Length], q) * P.Person - 30f); if (bd > 0.1f) { over++; most = Mathf.Max(most, bd); } }
            }
            log += $"上の縁の低さ：風の面 {low[0] / cnt[0]:F2}（滝の口・踊り場・階段のわきも入れて {lowAll[0] / cntAll[0]:F2}）、そのほか {low[1] / cnt[1]:F2}（同 {lowAll[1] / cntAll[1]:F2}）、縁の前後（ドット） 風 {rimZ[0] / cntAll[0]:F1}・ほか {rimZ[1] / cntAll[1]:F1}\nへこみの深さ 10%・真ん中・90%：{M(hollow, .1f):F2}・{M(hollow, .5f):F2}・{M(hollow, .9f):F2}（{hollow.Count}）、波の帯のえぐれ：{M(notch, .1f):F2}・{M(notch, .5f):F2}・{M(notch, .9f):F2}、まっすぐ通る溝 {traces}、前への出方（上・中・下、ドット） {fwd[0].Average():F1}・{fwd[1].Average():F1}・{fwd[2].Average():F1}、上限を超える点 {over}（最大 {most:F1}）\n";
            string Md(int zone) { var l = set.All.SelectMany(c => c.parts).SelectMany(s => s.bevel).Where(b => b.zone == zone).Select(b => b.size).ToList(); int n = l.Count; return $"{M(l, .1f):F1}・{M(l, .5f):F1}・{M(l, .9f):F1}（{n}）"; } log += $"角の丸み（ドット。10%・真ん中・90%）：波の帯 {Md(0)}、上と風の側 {Md(1)}、そのほか {Md(2)}\n";
            // 部品のつなぎ目
            int bad = 0, joints = 0; foreach (var c in set.All) for (int i = 0; i + 1 < c.parts.Count; i++) { var A = c.parts[i].endR; var B = c.parts[i + 1].endL; joints++; foreach (var v in A) if (v.y >= Mathf.Max(c.parts[i].bot, c.parts[i + 1].bot) + 1f && !B.Any(q => (q - v).magnitude < 0.05f)) bad++; } log += $"部品 {set.All.Sum(c => c.parts.Count)}、つなぎ目 {joints}、つなぎ目で合わない点 {bad}、つながっていない縁 {set.open}\n";
            if (plants != null)
            {
                int all = 0, green = 0, backs = 0, backGreen = 0; foreach (var c in new[] { set.up, set.mid }) foreach (var p in c.parts) foreach (var l in p.ledges) { if (l.area < 50f || l.depth < 6f) continue; float sx = c.line.Unmap(new Vector2(l.p.x, -l.p.z)).x; bool bk = c.Any(c.light, sx, sx); if (bk) backs++; else all++; if (plants.Any(q => q.place.EndsWith("棚") && q.kind != "草の縁" && (q.Mid - l.p).magnitude < l.wide * 0.5f + 14f && Mathf.Abs(q.Mid.y - l.p.y) < 14f)) { if (bk) backGreen++; else green++; } }
                float len = 0, cov = 0, light = 0; foreach (var c in new[] { set.up, set.mid }) { var rim = Rim(c); var ed = plants.Where(p => p.place == c.name + "の上の縁" && (p.kind == "草の縁" || p.kind == "つる")).ToList(); for (int i = 0; i + 1 < rim.Count; i++) { c.line.Read(Mathf.Clamp(rim[i].s, 0, c.line.Length), out _, out _, out int e); if (e == 99) continue; float l = (rim[i + 1].p - rim[i].p).magnitude; if (l > 60f) continue; int n = Mathf.Max(1, Mathf.RoundToInt(l / 4f)); for (int k = 0; k < n; k++) { var q = Vector3.Lerp(rim[i].p, rim[i + 1].p, (k + 0.5f) / n); bool on = ed.Any(p => P.SegDist(new Vector2(p.a.x, p.a.z), new Vector2(p.b.x, p.b.z), new Vector2(q.x, q.z)) < (p.kind == "つる" ? 9f : 1.5f)); if (c.Any(c.light, rim[i].s, rim[i].s)) { light += on ? l / n : 0; continue; } len += l / n; if (on) cov += l / n; } } }
                log += $"見える面の棚 {all}、草花の乗っている棚 {green}（{100f * green / Mathf.Max(1, all):F0}%）、裏の面の棚 {backs}（草花 {backGreen}）、見える上の縁 {len / P.Person:F1} のうち、草かつるのある長さ {100f * cov / len:F0}%、置いた物：{string.Join("、", plants.GroupBy(p => p.kind).Select(g => $"{g.Key} {g.Count()}"))}\n";
            }
            return log;
        }
    }
}
