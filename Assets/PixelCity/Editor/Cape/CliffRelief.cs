using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し7。案58）：崖の部品の、端の形。端は、張り出しと張り出しの間の、へこみの底の線。高さごとに、横のずれ（Side）と、面の高さ（Level）の表を1つだけ持ち、どの部品も、両端をこの表に合わせる。
    /// だから、どの部品をとなりに置いても、つなぎ目の点は、同じ場所に来る。線は、左右にゆれているので、つなぎ目が、まっすぐな溝にならない。単位はドット。
    /// </summary>
    public static class CliffJoint
    {
        static readonly float[] Y = { 374f, 331f, 287f, 243f, 196f, 148f, 99f, 52f, 14f, -8f }, X = { 1f, -4f, 3f, 6f, 0f, -6f, -2f, 5f, 2f, 0f }, Z = { 15f, 10f, 17f, 9f, 14f, 20f, 11f, 16f, 9f, 10f };
        static float Read(float[] v, float y) { for (int i = 1; i < Y.Length; i++) if (y >= Y[i]) return Mathf.Lerp(v[i], v[i - 1], Mathf.InverseLerp(Y[i], Y[i - 1], y)); return v[v.Length - 1]; }
        public static float Side(float y) => Read(X, y);
        public static float Level(float y) => Read(Z, y);
        /// <summary>端の線の上の、点の高さ。割れ目は、端では、このどれかの点に集める。</summary>
        public static readonly float[] At = { CliffSheet.Top, 352f, 331f, 309f, 287f, 265f, 243f, 220f, 196f, 172f, 148f, 124f, 99f, 76f, 52f, 33f, 14f, CliffSheet.Bot };
    }

    /// <summary>彫り方の数字（ここの1か所）。</summary>
    public sealed class CarveRule
    {
        /// <summary>割れ目で囲まれた区画の、ねらいの大きさ（ドット。小さい方〜大きい方）、いちばん大きい幅・高さ。</summary>
        public float small = 25f, large = 47f, maxW = 40f, maxH = 54f;
        /// <summary>割れ目：溝の幅の半分、深さ（ドット。小さい方〜大きい方）。区画の前後のずれ（ドット）、傾き（1ドット進むと何ドット下がるか）。</summary>
        public float half = 0.55f, deep0 = 0.25f, deep1 = 0.6f, shift = 0.7f, tilt = 0.07f; /// <summary>割れ目の角の点を、ずらす量（ドット。割れ目の線が、まっすぐ通らないように）。</summary>
        public float bend = 2.2f;
        /// <summary>1つの区画を、2つの面に折る角度（度。小さい方〜大きい方）と、折る割合。</summary>
        public float fold0 = 5f, fold1 = 15f, fold = 0.7f;
        /// <summary>波のえぐれの深さ、上の縁を奥へ下げる量（ドット）、外へ出ている角を落とす大きさの倍率。</summary>
        public float notch = 21f, rim = 9f, wear = 1.45f;
        /// <summary>張り出しと張り出しの間の線の、左右のゆれ（ドット）。</summary>
        public float sway = 7.5f;
        /// <summary>絵：割れ目の線の色（原案の色を暗い順に並べた、下からの割合）、区画ごとの明るさの差。</summary>
        public float line = 0.28f, vary = 0.11f;
    }

    /// <summary>
    /// 崖の部品1つ。つながった1枚の面を、彫って作る。
    /// 1 張り出しの柱を並べる（柱と柱の間は、ゆれる、へこみの線）　2 地層の横の段で、下ほど前へ出す　3 面を広げた座標（a＝面に沿った横の長さ、y＝高さ）で、くり返し細かく割る　4 区画ごとに、1つか2つの平らな面にして、少し前後させ、傾ける　5 区画の境の点は、となりと共有したまま、少し奥へ下げて、溝にする（だから、すき間は、作りの上で、できない）　6 外へ出ている角を落とす。
    /// 局所の座標（ドット）：x＝縁に沿う、y＝高さ（海面 0）、z＝外。出隅の部品は、x を、角の丸みに沿って曲げる。
    /// </summary>
    public sealed class CliffSheet
    {
        public const float Top = P.Up - 0.25f, Bot = -8f;
        /// <summary>出隅の部品：角の丸みの半径、1つの辺で使う長さ、まっすぐな足の長さ、丸みの弧の長さ、全体の幅。</summary>
        public const float Bend = 40f, Span = 62f, Leg = Span - Bend * 0.57735027f, Arc = Bend * Mathf.PI / 3f, CornerW = 2f * Leg + Arc;
        /// <summary>地層の横の段の高さ（どの部品も、同じ高さから始めて、張り出しごとに、上下にずらす）。</summary>
        public static readonly float[] Strata = { 312f, 246f, 178f, 108f };

        public sealed class Tier { public float yl, yr, p; public bool open; }
        sealed class Valley { public float[] y, x, z; public bool joint; float V(float[] v, float h) { for (int i = 1; i < y.Length; i++) if (h >= y[i]) return Mathf.Lerp(v[i], v[i - 1], Mathf.InverseLerp(y[i], y[i - 1], h)); return v[v.Length - 1]; } public float X0; public float X(float h) => X0 + (joint ? CliffJoint.Side(h) : V(x, h)); public float Z(float h) => joint ? CliffJoint.Level(h) : V(z, h); }
        sealed class Col { public float w, A, wave, rim; public float[] fx, fz, cum; public readonly List<Tier> t = new List<Tier>(); }
        /// <summary>絵1枚：区画の前の面（まわりの溝も）か、長い面（段の上、横の面）1つ。far のときの座標は、x＝辺に沿う、y＝−奥行き。</summary>
        public sealed class Chart { public readonly List<(Vector2[] p, int kind, Vector2 e, float len)> face = new List<(Vector2[], int, Vector2, float)>(); public int x, y, w, h; public float u0, v1; public bool far, unused; public Vector2 from, dir; }
        /// <summary>割れ目で囲まれた区画1つ。</summary>
        public sealed class Cell
        {
            public int i; public Tier t; public List<Vector2> poly; public readonly List<(Vector2 q, bool real, int id)> ring = new List<(Vector2, bool, int)>(); public Vector3[] Q; public Vector3 c, n, U, V, o; public float front, tone, wave, wind; public int pic = -1, ox, oy, flip = 1; public Vector2 size; public readonly Chart main = new Chart(); public readonly List<Chart> far = new List<Chart>();
            /// <summary>絵の中の、面の形：0・1 前の面、2 落とした角、3 溝・段の上・横の面。side：外の向き。len：面の長さ。</summary>
            public List<(Vector2[] p, int kind, Vector2 e, float len)> face => main.face; public readonly List<(Vector2 a, Vector2 b, Vector2 e)> edge = new List<(Vector2, Vector2, Vector2)>();
        }
        public struct Tri { public int sub; public Vector3 a, b, c, n; public Vector2 ua, ub, uc; public Cell cell; public Chart chart; }

        readonly System.Random rng; readonly CarveRule k; public readonly float w; public readonly bool corner; public readonly string name; Col[] col; Valley[] val;
        public readonly List<Cell> cells = new List<Cell>(); public readonly List<Tri> tris = new List<Tri>();
        /// <summary>草の縁（垂れる草を付ける辺）、棚（場所、外の向き、奥行き、広さ、草か）、棚の上の草を置ける点、上の縁の点、両端の点。どれも局所の座標。</summary>
        public readonly List<(Vector3 a, Vector3 c, Vector3 e, bool rim, int id)> green = new List<(Vector3, Vector3, Vector3, bool, int)>(); public readonly List<(Vector3 p, Vector3 n, float depth, float area, bool grass)> ledges = new List<(Vector3, Vector3, float, float, bool)>(); public readonly List<Vector3> shelf = new List<Vector3>(); public readonly List<(Vector3 g, Vector3 back)> top = new List<(Vector3, Vector3)>(); public readonly List<Vector3> endL = new List<Vector3>(), endR = new List<Vector3>();
        public readonly List<float> stepDepth = new List<float>(), groove = new List<float>(), bevel = new List<float>(); public int steps, columns;

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float Snap64(float v) => Mathf.Round(v * 64f) / 64f;
        static float Notch(float y) { float[] h = { -8f, 3f, 12f, 21f, 47f }, v = { 0.55f, 0.85f, 1f, 0.9f, 0f }; if (y <= h[0]) return v[0]; for (int i = 1; i < h.Length; i++) if (y < h[i]) return Mathf.Lerp(v[i - 1], v[i], (y - h[i - 1]) / (h[i] - h[i - 1])); return 0f; }
        static float Area(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }

        /// <summary>局所の座標を、角の丸みに沿って曲げる（出隅の部品だけ）。</summary>
        public Vector3 Curve(float x, float y, float z) { if (!corner || x <= Leg) return new Vector3(x, y, z); if (x < Leg + Arc) { float g = (x - Leg) / Bend; return new Vector3(Leg + Mathf.Sin(g) * (Bend + z), y, -Bend + Mathf.Cos(g) * (Bend + z)); } float r = x - Leg - Arc; return new Vector3(Leg + Mathf.Sin(Mathf.PI / 3f) * (Bend + z) + 0.5f * r, y, -Bend + 0.5f * (Bend + z) - Mathf.Sin(Mathf.PI / 3f) * r); }
        public Vector3 Out(float x) { if (!corner || x <= Leg) return Vector3.forward; float g = Mathf.Min(x - Leg, Arc) / Bend; return new Vector3(Mathf.Sin(g), 0f, Mathf.Cos(g)); }

        public CliffSheet(string name, int seed, float w, bool corner, CarveRule k, float wind)
        {
            this.name = name; this.w = w; this.corner = corner; this.k = k; rng = new System.Random(seed); Columns(wind); for (int i = 0; i < col.Length; i++) Tiers(i, wind); Rings(); Carve(wind);
        }

        // ---- 1・2 大きな形 ----
        void Columns(float wind)
        {
            var ws = new List<float>(); if (corner) ws.AddRange(new[] { Leg - 6f, Arc + 12f, Leg - 6f }); else { float rest = w; while (rest > 0f) { float c = R(0, 1) < 0.35f ? R(28f, 42f) : R(56f, 106f); if (rest - c < 28f) c = rest; if (c > 108f) c = rest * R(0.3f, 0.7f); ws.Add(c); rest -= c; if (rest < 1f) break; } }
            columns = ws.Count; val = new Valley[ws.Count + 1]; float at = 0f; for (int i = 0; i <= ws.Count; i++)
            {
                var v = new Valley { X0 = at }; if (i == 0 || i == ws.Count) v.joint = true; else { float room = Mathf.Min(k.sway, Mathf.Min(ws[i - 1], ws[i]) * 0.2f); var y = new List<float>(); var x = new List<float>(); var z = new List<float>(); float h = Top, sg = rng.Next(2) * 2 - 1; while (true) { y.Add(h); x.Add(sg * R(0.35f, 1f) * room); z.Add(R(0, 1) < 0.4f ? R(17f, 26f) : R(6f, 16f)); if (R(0, 1) < 0.72f) sg = -sg; if (h <= Bot) break; h = Mathf.Max(Bot, h - R(36f, 78f)); if (h - Bot < 20f) h = Bot; } v.y = y.ToArray(); v.x = x.ToArray(); v.z = z.ToArray(); }
                val[i] = v; if (i < ws.Count) at += ws[i];
            }
            // 横の断面：谷 → 横腹 → 前 → 横腹 → 谷。左右で違う形にする
            col = ws.Select(c => { float a1 = R(0.07f, 0.13f), a2 = R(0.21f, 0.32f), m = R(0.42f, 0.58f), b1 = R(0.07f, 0.13f), b2 = R(0.21f, 0.32f); var q = new Col { w = c, fx = new[] { 0f, a1, a2, m, 1f - b2, 1f - b1, 1f }, fz = new[] { 0f, R(0.42f, 0.62f), R(0.82f, 0.95f), 1f, R(0.82f, 0.95f), R(0.42f, 0.62f), 0f }, wave = k.notch * R(0.8f, 1.2f), rim = k.rim * R(0.6f, 1f) + 4f * wind }; float cw = corner && c > Leg ? c * 1.7f : c; q.cum = new float[7]; for (int i = 1; i < 7; i++) q.cum[i] = q.cum[i - 1] + new Vector2((q.fx[i] - q.fx[i - 1]) * cw, (q.fz[i] - q.fz[i - 1]) * 30f).magnitude; q.A = Snap64(q.cum[6]); for (int i = 1; i < 7; i++) q.cum[i] *= q.A / q.cum[6]; return q; }).ToArray();
            // 地層の段：張り出しごとに、上下へずらす。3本に1本ほどは、途中の段から始まる、低い張り出し
            int lowLeft = Mathf.Max(corner ? 0 : 1, Mathf.RoundToInt(ws.Count * 0.5f)); var order = Enumerable.Range(0, ws.Count).OrderBy(_ => rng.Next()).ToList(); var low = new HashSet<int>(order.Where(i => !(corner && i == 1)).Take(lowLeft));
            int nth = rng.Next(2); for (int i = 0; i < col.Length; i++)
            {
                var c = col[i]; float off = R(-13f, 13f), p = low.Contains(i) ? R(7f, 13f) : R(27f, 39f), was0; int start = low.Contains(i) ? nth++ % 2 == 0 ? 3 + rng.Next(2) : rng.Next(0, 3) : -1; float nearTop = 0f; c.t.Add(new Tier { yl = Top, yr = Top, p = p, open = low.Contains(i) });
                if (start > 2) { nearTop = Top - R(15f, 40f); was0 = p; p = R(34f, 46f); steps++; stepDepth.Add(p - was0); c.t.Add(new Tier { yl = Edge(i == 0, nearTop + R(-4f, 4f)), yr = Edge(i == col.Length - 1, nearTop + R(-4f, 4f)), p = p }); start = -1; }
                for (int s = 0; s < Strata.Length; s++)
                {
                    bool big = s == start; if (!big && R(0, 1) < (s < start ? 0.6f : 0.16f)) continue; float y = Strata[s] + off + R(-4f, 4f), sl = R(-6f, 6f), was = p; if (big) p = R(41f, 50f); else if (s < start) p += R(-2f, 3f); else p += R(0, 1) < 0.62f ? R(5f, 13f) : R(-2.5f, 2.5f); p = Mathf.Min(p, 57f); if (p - was >= 5f) { steps++; stepDepth.Add(p - was); }
                    c.t.Add(new Tier { yl = Edge(i == 0, y + sl), yr = Edge(i == col.Length - 1, y - sl), p = p, open = s < start });
                }
            }
        }
        /// <summary>部品の端では、割れ目の高さを、決まった点のどれかに合わせる。</summary>
        static float Edge(bool joint, float y) => joint ? CliffJoint.At.OrderBy(q => Mathf.Abs(q - y)).First() : Snap64(y);

        // ---- 3 くり返し細かく割る ----
        void Tiers(int i, float wind) { var c = col[i]; for (int s = 0; s < c.t.Count; s++) { var t = c.t[s]; float bl = s + 1 < c.t.Count ? c.t[s + 1].yl : Bot, br = s + 1 < c.t.Count ? c.t[s + 1].yr : Bot; Cut(i, t, new List<Vector2> { new Vector2(0, bl), new Vector2(c.A, br), new Vector2(c.A, t.yr), new Vector2(0, t.yl) }, 0); } }
        void Cut(int i, Tier t, List<Vector2> p, int depth)
        {
            float x0 = p.Min(q => q.x), x1 = p.Max(q => q.x), y0 = p.Min(q => q.y), y1 = p.Max(q => q.y), cw = x1 - x0, ch = y1 - y0, want = R(k.small, k.large) * Mathf.Lerp(1f, 0.86f, Smooth(Top - 110f, Top - 40f, (y0 + y1) * 0.5f)); bool jl = i == 0 && x0 < 0.01f, jr = i == col.Length - 1 && x1 > col[i].A - 0.01f;
            // 左の横腹から、前を回って、右の横腹までを、1つの区画にしない（1枚の面にすると、片側が裏返る）。そういう区画は、前の所で、縦に割る
            float cl = col[i].cum[2], cr = col[i].cum[4]; bool wrap = x0 < cl - 3f && x1 > cr + 3f; if (wrap || cw > k.maxW || ch > k.maxH || Area(p) > want * want) for (int n = 0; n < 24; n++)
            {
                bool flat = ch > cw * R(1.15f, 2.2f); if (n < 9 && cw > k.maxW && ch <= k.maxH) flat = false; if (n < 9 && ch > k.maxH && cw <= k.maxW) flat = true; if (wrap) flat = false; float f = R(0.34f, 0.66f); Vector2 a, d;
                if (flat)
                {
                    float m = R(-0.34f, 0.34f), y = y0 + ch * f; a = new Vector2((x0 + x1) * 0.5f, y); float sl = 0, sr = 0; if (jl && !Snap(p, x0, y + (x0 - a.x) * m, out sl)) continue; if (jr && !Snap(p, x1, y + (x1 - a.x) * m, out sr)) continue;
                    if (jl && jr) { a = new Vector2(x0, sl); m = (sr - sl) / cw; if (Mathf.Abs(m) > 0.4f) continue; } else if (jl) a = new Vector2(x0, sl); else if (jr) a = new Vector2(x1, sr); d = new Vector2(1f, m);
                }
                else { float m = Mathf.Clamp(R(-0.24f, 0.24f), -0.35f * cw / ch, 0.35f * cw / ch); a = new Vector2(wrap ? R(cl, cr) : x0 + cw * f, (y0 + y1) * 0.5f); if (wrap) m = Mathf.Clamp(m, -(cr - cl) * 0.5f / ch, (cr - cl) * 0.5f / ch); d = new Vector2(m, 1f); }
                d.Normalize(); float S(Vector2 q) => d.x * (q.y - a.y) - d.y * (q.x - a.x); if (p.Any(q => Mathf.Abs(S(q)) < (n < 16 ? 4f : 2.5f))) continue; List<Vector2> l = new List<Vector2>(), r = new List<Vector2>();
                for (int e = 0; e < p.Count; e++) { Vector2 u = p[e], v = p[(e + 1) % p.Count]; float su = S(u), sv = S(v); (su > 0 ? l : r).Add(u); if (su > 0 != sv > 0) { var x = Vector2.Lerp(u, v, su / (su - sv)); if (u.x < 0.01f && v.x < 0.01f) x = new Vector2(0f, jl && flat ? CliffJoint.At.OrderBy(q => Mathf.Abs(q - x.y)).First() : Snap64(x.y)); else if (u.x > col[i].A - 0.01f && v.x > col[i].A - 0.01f) x = new Vector2(col[i].A, jr && flat ? CliffJoint.At.OrderBy(q => Mathf.Abs(q - x.y)).First() : Snap64(x.y)); l.Add(x); r.Add(x); } }
                bool Bad(List<Vector2> q) => q.Count < 3 || q.Max(z => z.x) - q.Min(z => z.x) < 10f || q.Max(z => z.y) - q.Min(z => z.y) < 10f || Area(q) < 140f; if (Bad(l) || Bad(r)) continue; Cut(i, t, l, depth + 1); Cut(i, t, r, depth + 1); return;
            }
            cells.Add(new Cell { i = i, t = t, poly = p });
        }
        static bool Snap(List<Vector2> p, float side, float y, out float s) { var on = p.Where(q => Mathf.Abs(q.x - side) < 0.01f).ToList(); float lo = on.Count > 1 ? on.Min(q => q.y) : 0, hi = on.Count > 1 ? on.Max(q => q.y) : -1; var c = CliffJoint.At.Where(q => q > lo + 8f && q < hi - 8f).OrderBy(q => Mathf.Abs(q - y)).ToList(); s = c.Count > 0 ? c[0] : 0f; return c.Count > 0; }

        /// <summary>となりの区画の角が、自分の辺の途中に来る所にも、点を入れる（面が、つながったままになる）。</summary>
        void Rings()
        {
            int n = col.Length; var line = Enumerable.Range(0, n + 1).Select(_ => new SortedSet<float>()).ToArray(); var pts = Enumerable.Range(0, n).Select(_ => new HashSet<Vector2>()).ToArray(); var ids = new Dictionary<int, List<(Vector2 q, int id)>>(); int next = 0;
            foreach (var c in cells) foreach (var q in c.poly) { if (q.x < 0.01f) line[c.i].Add(Snap64(q.y)); else if (q.x > col[c.i].A - 0.01f) line[c.i + 1].Add(Snap64(q.y)); pts[c.i].Add(q); }
            foreach (int j in new[] { 0, n }) { foreach (float y in line[j]) if (!CliffJoint.At.Any(q => Mathf.Abs(q - y) < 0.02f)) throw new InvalidOperationException($"{name}：端の点が、表にない {y}"); line[j] = new SortedSet<float>(CliffJoint.At); }
            // 同じ点かどうか：0.1ドットより近い点は、同じ点にまとめる（別々に割った線が、たまたま同じ所を通ると、2つの点に分かれて、あとで穴になるため）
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
                float A = col[c.i].A; int m = c.ring.Count; for (int q = 0; q < m; q++) { var (g, _, id) = c.ring[q]; bool l = g.x < 0.01f, r = g.x > A - 0.01f; if (g.y > Top - 0.02f || g.y < Bot + 0.02f) { if (!l && !r) g.x += jig[id].x; } else if (l || r) { if (!(l && c.i == 0) && !(r && c.i == n - 1)) g.y += jig[id].y; } else g += jig[id]; c.ring[q] = (g, false, id); }
                for (int q = 0; q < m; q++) { Vector2 z = c.ring[(q + m - 1) % m].q, u = c.ring[q].q, v = c.ring[(q + 1) % m].q, d1 = (u - z).normalized, d2 = (v - u).normalized; c.ring[q] = (u, Mathf.Abs(d1.x * d2.y - d1.y * d2.x) > 0.13f || Vector2.Dot(d1, d2) < 0f, c.ring[q].id); }
            }
        }
        int count;

        /// <summary>大きな形の、面の上の点：a＝面に沿った横の長さ → 局所の x と z、断面の中での前への出方（0 谷〜1 前）。</summary>
        (float x, float z, float f) Sheet(int i, Tier t, float a, float y)
        {
            var c = col[i]; int m = 1; while (m < 6 && a > c.cum[m]) m++; float u = Mathf.InverseLerp(c.cum[m - 1], c.cum[m], a), fx = Mathf.Lerp(c.fx[m - 1], c.fx[m], u), fz = Mathf.Lerp(c.fz[m - 1], c.fz[m], u), v = Mathf.Lerp(val[i].Z(y), val[i + 1].Z(y), fx), p = t.p - c.wave * Notch(y) * Mathf.Min(1f, t.p / 32f) - (t.open ? 0.4f : 1f) * c.rim * Mathf.Pow(Smooth(Top - 62f, Top, y), 1.5f); return (Mathf.Lerp(val[i].X(y), val[i + 1].X(y), fx), Mathf.Lerp(v, p, fz), fz);
        }

        // ---- 4・5・6 区画ごとの面、溝、角 ----
        void Carve(float wind)
        {
            // 角の点：その点を使う区画の面、すべての、真ん中の深さ（面の向きの平均に沿ってだけ動かす。横へは動かさない）。そこから、少し奥へ下げた所を、溝の底として、となりと共有する
            var at = new Vector3[count]; var bas = new Vector3[count]; var front = new Vector3[count]; var basF = new Vector3[count]; var step = new bool[count]; var hi = new int[count]; var use = new List<(Cell c, int q)>[count]; var nrm = new Vector3[count]; var nrmF = new Vector3[count]; var joint = new bool[count]; for (int q = 0; q < count; q++) { hi[q] = 99; use[q] = new List<(Cell, int)>(); }
            int Ti(Cell c) => col[c.i].t.IndexOf(c.t); foreach (var c in cells) for (int q = 0; q < c.ring.Count; q++) { var r = c.ring[q]; use[r.id].Add((c, q)); hi[r.id] = r.q.x < 0.01f || r.q.x > col[c.i].A - 0.01f ? -1 : Mathf.Min(hi[r.id], Ti(c)); }
            // 段の上の線にある点は、手前（下の段の岩の縁）と、奥（上の段の岩の足もと）の、2つに分ける。間は、平らな段の面でつなぐ（割れ目が、段の奥まで切れ込まないように）
            bool Low(Cell c, int id) => hi[id] >= 0 && Ti(c) > hi[id]; Vector3 Pt(Cell c, int id) => step[id] && Low(c, id) ? front[id] : at[id]; Vector3 Bs(Cell c, int id) => step[id] && Low(c, id) ? basF[id] : bas[id];
            foreach (var c in cells)
            {
                int n = c.ring.Count; c.Q = new Vector3[n]; float f = 0, mx = 0, my = 0; for (int q = 0; q < n; q++) { var g = c.ring[q].q; var s = Sheet(c.i, c.t, g.x, g.y); c.Q[q] = Curve(s.x, g.y, s.z); f += s.f / n; mx += s.x / n; my += g.y / n; }
                c.o = Out(mx); var mid = c.Q.Aggregate(Vector3.zero, (s, q) => s + q) / n; var nn = Vector3.zero; for (int q = 0; q < n; q++) nn += Vector3.Cross(c.Q[q] - mid, c.Q[(q + 1) % n] - mid); nn = nn.normalized; var U = Vector3.Cross(Vector3.up, nn).normalized; var V = Vector3.Cross(nn, U); nn = (nn + U * R(-k.tilt, k.tilt) + V * R(-k.tilt, k.tilt)).normalized; c.n = nn; c.U = Vector3.Cross(Vector3.up, nn).normalized; c.V = Vector3.Cross(nn, c.U); c.c = mid + nn * R(-k.shift, k.shift);
                c.front = c.t.open ? 0.56f + 0.24f * f : Mathf.Lerp(0.16f, 1f, Mathf.InverseLerp(0.10f, 0.90f, f)); c.wave = 1f - Smooth(24f, 57f, my); c.wind = (0.45f + 0.55f * wind) * Smooth(Top - 110f, Top - 40f, my); c.tone = R(1f - k.vary, 1f + k.vary);
            }
            Vector3 Meet(List<(Cell c, int q)> l) { var N = l.Aggregate(Vector3.zero, (s, z) => s + z.c.n); N.y = 0f; N = N.normalized; var b = l.Aggregate(Vector3.zero, (s, z) => s + z.c.Q[z.q]) / l.Count; return b + N * l.Average(z => Mathf.Clamp(Vector3.Dot(z.c.n, z.c.c - b) / Mathf.Max(0.4f, Vector3.Dot(z.c.n, N)), -8f, 8f)); }
            Vector3 Sink(List<(Cell c, int q)> l, Vector3 p0, float deep, ref Vector3 N) { N = l.Aggregate(Vector3.zero, (s, z) => s + z.c.n).normalized; float low = 0f; foreach (var z in l) low = Mathf.Min(low, Vector3.Dot(z.c.n, z.c.c - p0) / Mathf.Max(0.35f, Vector3.Dot(z.c.n, N))); return p0 + N * (Mathf.Clamp(low, -6f, 0f) - deep); }
            for (int id = 0; id < count; id++)
            {
                var l = use[id]; if (l.Count == 0) continue; float deep = R(k.deep0, k.deep1); var lo = l.Where(z => Low(z.c, id)).ToList(); var up = l.Where(z => !Low(z.c, id)).ToList(); if (lo.Count > 0 && up.Count > 0) { Vector3 a = Meet(up), b = Meet(lo); if (Vector3.Dot(b - a, lo[0].c.o) > 3f) { step[id] = true; bas[id] = a; basF[id] = b; at[id] = Sink(up, a, deep, ref nrm[id]); front[id] = Sink(lo, b, deep, ref nrmF[id]); } }
                if (!step[id]) { bas[id] = Meet(l); at[id] = Sink(l, bas[id], deep, ref nrm[id]); } var (c0, q0) = l[0]; var g = c0.ring[q0].q; bool jl = c0.i == 0 && g.x < 0.01f, jr = c0.i == col.Length - 1 && g.x > col[c0.i].A - 0.01f;
                joint[id] = jl || jr; if (jl || jr) { at[id] = bas[id] = Curve((jl ? 0f : w) + CliffJoint.Side(g.y), g.y, CliffJoint.Level(g.y)); (jl ? endL : endR).Add(at[id]); } else { if (g.y > Top - 0.02f) at[id].y = Top; if (g.y < Bot + 0.02f) at[id].y = Bot; }
            }
            // 上の縁の点（左から右へ）
            foreach (var g in cells.SelectMany(c => c.ring.Select(q => (c.i, q.q, q.id))).Where(g => g.q.y > Top - 0.02f).GroupBy(g => g.id).Select(g => g.First()).OrderBy(g => g.i).ThenBy(g => g.q.x)) { var s = Sheet(g.i, col[g.i].t[0], g.q.x, Top); top.Add((at[g.id], Curve(s.x, Top, -2f))); }
            endL.Sort((a, b) => b.y.CompareTo(a.y)); endR.Sort((a, b) => b.y.CompareTo(a.y));

            var shape = new Dictionary<Cell, (int[] ci, Vector2[] dir, Vector2[] outw, float[] bev, bool[] tread, List<int>[] outer, Vector2[] in2, Vector3[] in3, Vector3[] mid3, Vector2[] mc, int fa, int fb, float fs)>(); var need = new float[count]; var needF = new float[count];
            var side = new List<(Cell c, Vector3 a, Vector3 b, Vector3 e, float depth, float area, List<Tri> t, Chart ch)>();
            foreach (var c in cells)
            {
                int n = c.ring.Count; var ci = Enumerable.Range(0, n).Where(q => c.ring[q].real).ToArray(); int m = ci.Length; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V)); Vector3 Up3(Vector2 q, float low) => c.c + c.U * q.x + c.V * q.y - c.n * low; var c2 = ci.Select(q => To(Bs(c, c.ring[q].id))).ToArray(); float ext = Mathf.Min(c2.Max(q => q.x) - c2.Min(q => q.x), c2.Max(q => q.y) - c2.Min(q => q.y));
                // 辺ごと：外の向き、となりが、どれだけ奥にあるか
                var dir = new Vector2[m]; var outw = new Vector2[m]; var back = new float[m]; var bev = new float[m]; var tread = new bool[m]; var outer = new List<int>[m]; for (int j = 0; j < m; j++)
                {
                    var d = (c2[(j + 1) % m] - c2[j]).normalized; dir[j] = d; outw[j] = new Vector2(d.y, -d.x); outer[j] = new List<int>(); for (int q = ci[j]; ; q = (q + 1) % n) { outer[j].Add(q); if (q == ci[(j + 1) % m]) break; } back[j] = outer[j].Average(q => -Vector3.Dot(Pt(c, c.ring[q].id) - c.c, c.n)); tread[j] = outer[j].Any(q => step[c.ring[q].id] && Low(c, c.ring[q].id)) && outer[j].All(q => Low(c, c.ring[q].id) || c.ring[q].q.x < 0.01f || c.ring[q].q.x > col[c.i].A - 0.01f); if (tread[j]) back[j] = Mathf.Max(back[j], 9f); bool rimSide = c.ring[ci[j]].q.y > Top - 0.02f && c.ring[ci[(j + 1) % m]].q.y > Top - 0.02f;
                    float wear = k.wear * (R(1.6f, 3.2f) + 4f * c.wave + 4f * c.wind); if (rimSide) wear = Mathf.Min(wear, 2.4f); bev[j] = back[j] > 3.4f || rimSide ? Mathf.Min(Mathf.Min(wear, back[j] * 0.5f + (rimSide ? 1.5f : 0f)), ext * 0.2f) : 0f; if (bev[j] > 0f) bevel.Add(bev[j]); if (!tread[j]) groove.Add(back[j]);
                }
                Vector2[] Inset(Func<int, float> by) { for (float s = 1f; s > 0.2f; s -= 0.25f) { var o = new Vector2[m]; for (int j = 0; j < m; j++) { int h = (j + m - 1) % m; Vector2 p0 = c2[j] - outw[h] * by(h) * s, p1 = c2[j] - outw[j] * by(j) * s; float cr = dir[h].x * dir[j].y - dir[h].y * dir[j].x; o[j] = Mathf.Abs(cr) < 0.12f ? (p0 + p1) * 0.5f : p0 + dir[h] * (((p1 - p0).x * dir[j].y - (p1 - p0).y * dir[j].x) / cr); } bool ok = true; for (int j = 0; j < m && ok; j++) ok = Vector2.Dot(o[(j + 1) % m] - o[j], dir[j]) > 0.4f; if (ok) return o; } var g = c2.Aggregate(Vector2.zero, (a, q) => a + q) / m; return c2.Select(q => Vector2.Lerp(q, g, 0.12f)).ToArray(); }
                var mid2 = Inset(j => k.half); var in2 = bev.Any(q => q > 0f) ? Inset(j => k.half + bev[j] * 0.9f) : mid2; var low = Enumerable.Range(0, m).Select(j => Mathf.Max(bev[j], bev[(j + m - 1) % m]) * 0.75f).ToArray();
                // 2つの面に折る：角から角への線の、片側を、奥へ傾ける
                int fa = -1, fb = -1; float fs = 0f, tan = 0f; if (m >= 4 && ext > 13f && R(0, 1) < k.fold) { float bestD = 9f; for (int a = 0; a < m; a++) for (int b = a + 2; b < m; b++) { if (a == 0 && b == m - 1) continue; bool split = true; for (int q = 0; q < m && split; q++) if (q != a && q != b) { float z = Turn(in2[a], in2[b], in2[q]); split = q > a && q < b ? z < 0f : z > 0f; } if (!split) continue; float L = Mathf.Abs(PolyArea(in2.Skip(a).Take(b - a + 1).ToArray())), all = Mathf.Abs(PolyArea(in2)), d = Mathf.Abs(L / all - 0.5f) + R(0f, 0.22f); if (d < bestD) { bestD = d; fa = a; fb = b; } } if (fa >= 0) { fs = R(0, 1) < 0.5f ? 1f : -1f; tan = Mathf.Tan(R(k.fold0, k.fold1) * Mathf.Deg2Rad); } }
                float Fold(Vector2 q) { if (fa < 0) return 0f; var d = (in2[fb] - in2[fa]).normalized; float s = (d.x * (q.y - in2[fa].y) - d.y * (q.x - in2[fa].x)) * fs; return s > 0f ? Mathf.Min(s * tan, 5f) : 0f; }
                var in3 = in2.Select(q => Up3(q, Fold(q))).ToArray(); var mid3 = mid2.Select((q, j) => bev[j] <= 0f && bev[(j + m - 1) % m] <= 0f ? in3[j] : Up3(q, Fold(q) + low[j])).ToArray(); var mc = mid2.Select((q, j) => bev[j] <= 0f && bev[(j + m - 1) % m] <= 0f ? in2[j] : q).ToArray();
                shape[c] = (ci, dir, outw, bev, tread, outer, in2, in3, mid3, mc, fa, fb, fs);
                // 共有する点を、この岩の縁（折った分・落とした分だけ下がっている）よりも奥へ下げる量を、たくわえる
                for (int j = 0; j < m; j++) { int j2 = (j + 1) % m; float l0 = -Vector3.Dot(mid3[j] - c.c, c.n), l1 = -Vector3.Dot(mid3[j2] - c.c, c.n); for (int q = 0; q < outer[j].Count; q++) { int id = c.ring[outer[j][q]].id; bool f = step[id] && Low(c, id); var N = f ? nrmF[id] : nrm[id]; float want = Mathf.Lerp(l0, l1, q / (outer[j].Count - 1f)) + 0.3f, depth = -Vector3.Dot(Pt(c, id) - c.c, c.n), add = (want - depth) / Mathf.Max(0.35f, Vector3.Dot(c.n, N)); if (f) needF[id] = Mathf.Max(needF[id], add); else need[id] = Mathf.Max(need[id], add); } }
            }
            for (int id = 0; id < count; id++) { if (use[id].Count == 0 || joint[id]) continue; float y = at[id].y; at[id] -= nrm[id] * Mathf.Min(need[id], 8f); if (y > Top - 0.02f || y < Bot + 0.02f) at[id].y = y; if (step[id]) front[id] -= nrmF[id] * Mathf.Min(needF[id], 8f); }
            foreach (var c in cells)
            {
                var (ci, dir, outw, bev, tread, outer, in2, in3, mid3, mc, fa, fb, fs) = shape[c]; int m = ci.Length; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V));
                var now = c.main; void Add(List<Tri> to, int sub, Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud) { if (a == b || b == d || d == a) return; var x = Vector3.Cross(b - a, d - a); to.Add(new Tri { sub = sub, a = a, b = b, c = d, n = x.magnitude < 0.12f ? c.n : x.normalized, ua = ua, ub = ub, uc = ud, cell = c, chart = now }); }
                // 平らな面を、三角形に分ける：へこんだ形の区画もあるので、ほかの角を含まない角（耳）を、1つずつ切り取る。細くならない耳から取る
                void Poly(int[] v, int kind)
                {
                    var l = v.ToList(); while (l.Count > 3) { int best = -1; float bw = -1e9f; for (int q = 0; q < l.Count; q++) { Vector2 a = in2[l[(q + l.Count - 1) % l.Count]], b = in2[l[q]], d = in2[l[(q + 1) % l.Count]]; float ar = Turn(a, b, d); if (ar <= 0f || l.Any(z => { var w2 = in2[z]; return w2 != a && w2 != b && w2 != d && Turn(a, b, w2) >= 0f && Turn(b, d, w2) >= 0f && Turn(d, a, w2) >= 0f; })) continue; float fat = ar / Mathf.Max(1e-3f, Mathf.Max((b - a).sqrMagnitude, Mathf.Max((d - b).sqrMagnitude, (a - d).sqrMagnitude))); if (fat > bw) { bw = fat; best = q; } } if (best < 0) best = 0; { int a = l[(best + l.Count - 1) % l.Count], b = l[best], d = l[(best + 1) % l.Count]; Add(tris, 0, in3[a], in3[b], in3[d], in2[a], in2[b], in2[d]); l.RemoveAt(best); } }
                    Add(tris, 0, in3[l[0]], in3[l[1]], in3[l[2]], in2[l[0]], in2[l[1]], in2[l[2]]); c.face.Add((v.Select(q => in2[q]).ToArray(), kind, Vector2.zero, 0f));
                }
                if (fa < 0) Poly(Enumerable.Range(0, m).ToArray(), 0); else { Poly(Enumerable.Range(fa, fb - fa + 1).ToArray(), fs < 0f ? 1 : 0); Poly(Enumerable.Range(fb, m - fb + fa + 1).Select(q => q % m).ToArray(), fs < 0f ? 0 : 1); }
                for (int j = 0; j < m; j++)
                {
                    int j2 = (j + 1) % m; c.edge.Add((in2[j], in2[j2], outw[j])); if (mid3[j] != in3[j] || mid3[j2] != in3[j2]) { Add(tris, 0, in3[j], mid3[j], mid3[j2], in2[j], mc[j], mc[j2]); Add(tris, 0, in3[j], mid3[j2], in3[j2], in2[j], mc[j2], in2[j2]); c.face.Add((new[] { in2[j], mc[j], mc[j2], in2[j2] }, 2, outw[j], bev[j])); }
                    // 溝・段の上・横の面：となりと共有する点まで。絵の中では、本当の長さに開く
                    var a = mc[j]; var dv = mc[j2] - mc[j]; float len = dv.magnitude; dv /= Mathf.Max(1e-4f, len); var ev = new Vector2(dv.y, -dv.x); var os = outer[j]; var pos = new List<(Vector3 p, Vector2 u)>(); float far = 0f; foreach (int q in os) { var g = Pt(c, c.ring[q].id); float s = Vector2.Dot(To(g) - a, dv), sc = Mathf.Clamp(s, 0f, len), dist = (g - Vector3.Lerp(mid3[j], mid3[j2], len < 1e-3f ? 0f : sc / len)).magnitude; far = Mathf.Max(far, dist); pos.Add((g, new Vector2(Mathf.Clamp(s, -4f, len + 4f), -dist))); } Vector2 oa = a, ob = mc[j2]; if (far < 5f) { for (int q = 0; q < pos.Count; q++) pos[q] = (pos[q].p, a + dv * pos[q].u.x - ev * pos[q].u.y); } else { now = new Chart { far = true, from = a, dir = dv }; c.far.Add(now); oa = Vector2.zero; ob = new Vector2(len, 0f); }
                    var list = new List<Tri>(); int half = os.Count / 2; for (int q = 0; q + 1 < os.Count; q++) { bool left = q < half; Add(list, 0, left ? mid3[j] : mid3[j2], pos[q].p, pos[q + 1].p, left ? oa : ob, pos[q].u, pos[q + 1].u); } { var h = pos[Mathf.Min(half, os.Count - 1)]; Add(list, 0, mid3[j], h.p, mid3[j2], oa, h.u, ob); }
                    now.face.Add((new[] { oa }.Concat(pos.Select(q => q.u)).Append(ob).ToArray(), 3, outw[j], far)); now = c.main; tris.AddRange(list);
                    bool On(int id) => use[id].Any(z => z.c.i == c.i && Ti(z.c) < Ti(c)); var segs = Enumerable.Range(0, os.Count - 1).Where(q => { int i0 = c.ring[os[q]].id, i1 = c.ring[os[q + 1]].id; return On(i0) && On(i1) && (step[i0] || step[i1]); }).ToList(); if (segs.Count == 0) continue; os = os.GetRange(segs[0], segs[segs.Count - 1] - segs[0] + 2);
                    // 段の上の面：手前の点の列 → 奥の点の列
                    var up = new List<Tri>(); now = new Chart { far = true, from = mc[j], dir = dv }; float wide = 0f, sum = 0f; var near = new List<Vector2>(); var deepPts = new List<Vector2>(); foreach (int q in os) { int id = c.ring[q].id; Vector3 g = Pt(c, id), h = at[id]; float s = Mathf.Clamp(Vector2.Dot(To(g) - mc[j], dv), -4f, len + 4f), s2 = Mathf.Clamp(Vector2.Dot(To(h) - mc[j], dv), -4f, len + 4f), dd = (h - g).magnitude; near.Add(new Vector2(s, 0f)); deepPts.Add(new Vector2(s2, -dd)); wide = Mathf.Max(wide, dd); }
                    for (int q = 0; q + 1 < os.Count; q++) { if (!segs.Contains(q + segs[0])) continue; int i0 = c.ring[os[q]].id, i1 = c.ring[os[q + 1]].id; Vector3 g0 = Pt(c, i0), g1 = Pt(c, i1), h0 = at[i0], h1 = at[i1]; Add(up, 0, g0, h0, h1, near[q], deepPts[q], deepPts[q + 1]); Add(up, 0, g0, h1, g1, near[q], deepPts[q + 1], near[q + 1]); }
                    foreach (var t in up) sum += Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f; now.face.Add((near.Concat(Enumerable.Reverse(deepPts)).ToArray(), 3, new Vector2(0f, 1f), Mathf.Max(5f, wide))); c.far.Add(now); side.Add((c, Pt(c, c.ring[os[0]].id), Pt(c, c.ring[os[os.Count - 1]].id), c.o, wide, sum, up, now)); now = c.main;
                }
                var sw = ci.Select(q => c.Q[q]).ToArray(); var al = Vector3.Cross(Vector3.up, c.o); c.size = new Vector2(sw.Max(q => Vector3.Dot(q, al)) - sw.Min(q => Vector3.Dot(q, al)), sw.Max(q => q.y) - Mathf.Max(0f, sw.Min(q => q.y)));
            }
            // 棚：同じ張り出しの、同じ段の上の面を、1つにまとめて決める。広い棚は、草の絵にする
            int gid = 0; foreach (var g in side.GroupBy(s => (s.c.i, s.c.t, line: Mathf.RoundToInt(LineGap(s.c, s.a) / 9f))))
            {
                float area = g.Sum(s => s.area), depth = g.Max(s => s.depth); bool lineTop = g.Key.line == 0, belowOpen = lineTop && col[g.Key.i].t.IndexOf(g.Key.t) > 0 && col[g.Key.i].t[col[g.Key.i].t.IndexOf(g.Key.t) - 1].open && !g.Key.t.open, grass = belowOpen || area > 300f && depth > 11f && R(0, 1) < 0.6f; gid++;
                var m = g.Aggregate(Vector3.zero, (s, q) => s + ((q.a + q.b) * 0.5f - q.e * q.depth * 0.45f) * q.area) / area; ledges.Add((m, g.First().e, depth, area, grass)); foreach (var s in g) { if (grass) s.ch.unused = true; foreach (var t in s.t) { var u = t; u.sub = grass ? 1 : 0; tris.Add(u); } if (grass) { green.Add((s.a, s.b, s.e, false, gid)); } }
                // 草や花を置く点：試し5c と同じ決まり（低い張り出しの上だけ。11ドットの格子に、4ドットまでのずれ）
                if (!belowOpen) continue; var ts = g.SelectMany(q => q.t).ToList(); var vs = ts.SelectMany(t => new[] { t.a, t.b, t.c }).ToList(); for (float x = vs.Min(q => q.x) + 5f; x < vs.Max(q => q.x); x += 11f) for (float z = vs.Min(q => q.z) + 5f; z < vs.Max(q => q.z); z += 11f)
                {
                    float px = x + R(-4f, 4f), pz = z + R(-4f, 4f); foreach (var t in ts) { float det = (t.b.x - t.a.x) * (t.c.z - t.a.z) - (t.c.x - t.a.x) * (t.b.z - t.a.z); if (Mathf.Abs(det) < 1e-3f) continue; float u = ((px - t.a.x) * (t.c.z - t.a.z) - (t.c.x - t.a.x) * (pz - t.a.z)) / det, v = ((t.b.x - t.a.x) * (pz - t.a.z) - (px - t.a.x) * (t.b.z - t.a.z)) / det; if (u < 0f || v < 0f || u + v > 1f) continue; shelf.Add(new Vector3(px, t.a.y + (t.b.y - t.a.y) * u + (t.c.y - t.a.y) * v, pz)); break; }
                }
            }
            for (int q = 0; q + 1 < top.Count; q++) { Vector3 a = top[q].g, b = top[q + 1].g, e = Vector3.Cross(b - a, Vector3.up); e.y = 0; e = -e.normalized; if (Vector3.Dot(e, a - top[q].back) < 0f) e = -e; if ((b - a).magnitude > 2.5f) green.Add((a, b, e, true, 1000)); }
        }
        float LineGap(Cell c, Vector3 p) => (c.t.yl + c.t.yr) * 0.5f - p.y;
        /// <summary>つながった1枚の面かの検査：となりの三角形と共有していない辺の数。上の縁・下の縁・部品の両はしの線は、数えない（0 なら、すき間も穴もない）。</summary>
        public int OpenEdges()
        {
            var n = new Dictionary<(Vector3Int, Vector3Int), int>(); Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 64f); void E(Vector3 a, Vector3 b) { var x = Key(a); var y = Key(b); if (x == y) return; n.TryGetValue((x, y), out int c); n[(x, y)] = c + 1; }
            foreach (var t in tris) { E(t.a, t.b); E(t.b, t.c); E(t.c, t.a); } var ends = new HashSet<Vector3Int>(endL.Concat(endR).Select(Key)); bool Rim(Vector3Int q, float y) => Mathf.Abs(q.y / 64f - y) < 0.1f;
            return n.Count(e => { n.TryGetValue((e.Key.Item2, e.Key.Item1), out int r); return r != e.Value && !(ends.Contains(e.Key.Item1) && ends.Contains(e.Key.Item2)) && !(Rim(e.Key.Item1, Top) && Rim(e.Key.Item2, Top)) && !(Rim(e.Key.Item1, Bot) && Rim(e.Key.Item2, Bot)); });
        }
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        static float PolyArea(Vector2[] p) { float a = 0; for (int i = 0; i < p.Length; i++) { var q = p[(i + 1) % p.Length]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
    }

    /// <summary>
    /// 部品の絵（持ち方 ア）：区画1つずつを、その面の大きさのドット数で塗り、1枚に焼く。模様と色は、Codex の原案（今の崖の絵の、いちばん大きい12個）から読む。形から決めるのは、溝・段・落とした角に置く色だけ。
    /// </summary>
    public sealed class CliffInk
    {
        const int PW = 42, PH = 54, Pad = 2; public const int AW = 1024; static readonly int[] Family = { 0, 1, 2, 3, 3, 2, 0, 1, 2, 1, 3, 0 };
        readonly Color32[][] pic = new Color32[12][], pal = new Color32[12][]; readonly int[][] order = new int[12][]; readonly System.Random rng; readonly CarveRule k; readonly float[] ph = new float[6]; public int height, same; Color32[] img, flat; public Color32[] Pixels => img;
        /// <summary>絵のいちばん上に置く、暗い岩の絵（部品の並びの、両はしのふたに使う）。</summary>
        public static readonly RectInt Dark = new RectInt(Pad, Pad, 60, 40);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); static float Lum(Color32 c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f; static Color32 Mul(Color32 c, float m) => new Color32((byte)Mathf.Min(255, c.r * m), (byte)Mathf.Min(255, c.g * m), (byte)Mathf.Min(255, c.b * m), 255); static int Fold(int i, int n) { i = ((i % (2 * n)) + 2 * n) % (2 * n); return i < n ? i : 2 * n - 1 - i; }
        public CliffInk(int seed, CarveRule k)
        {
            this.k = k; rng = new System.Random(seed); for (int i = 0; i < 6; i++) ph[i] = R(0f, 90f); var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape1/cape_rock.png")); var px = t.GetPixels32(); int w = t.width, h = t.height; UnityEngine.Object.DestroyImmediate(t);
            for (int q = 0; q < 12; q++) { int s = q * 15 + 14, x0 = s % 20 * 50 + 4, y0 = s / 20 * 66 + 4; pic[q] = new Color32[PW * PH]; for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++) pic[q][y * PW + x] = px[(h - 1 - (y0 + y)) * w + x0 + x]; }
            Vector3 V(Color32 c) => new Vector3(c.r, c.g, c.b); Color32 C(Vector3 v) => new Color32((byte)Mathf.Clamp(Mathf.Round(v.x), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.y), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.z), 0, 255), 255); var mean = pic.Select(p => p.Aggregate(Vector3.zero, (a, c) => a + V(c)) / p.Length).ToArray(); var all = mean.Aggregate(Vector3.zero, (a, c) => a + c) / 12f;
            for (int q = 0; q < 12; q++) { var add = (all - mean[q]) * 0.40f; for (int i = 0; i < pic[q].Length; i++) pic[q][i] = C(V(pic[q][i]) + add); pal[q] = pic[q].Distinct().OrderBy(c => Lum(c)).ToArray(); order[q] = pic[q].Select(c => Array.IndexOf(pal[q], c)).ToArray(); }
        }
        Color32 Read(int q, int x, int y, int step, float wet) { int i = order[q][Fold(y, PH) * PW + Fold(x, PW)] + step; if (wet > 0f) { i = Mathf.RoundToInt(Mathf.Clamp(i, 0, pal[q].Length - 1) * Mathf.Lerp(1f, 0.27f, wet)); if (wet > 0.9f) q = 7; } return pal[q][Mathf.Clamp(i, 0, pal[q].Length - 1)]; }

        /// <summary>部品の集まりに、絵を1枚作る。</summary>
        public void Bake(IList<CliffSheet> parts)
        {
            var all = new List<(CliffSheet.Cell c, CliffSheet.Chart m)>(); foreach (var p in parts)
            {
                // 原案の割り当て：となりの区画と、同じ原案にしない。奥は紫、前は黄土（場所で、ゆるく変える）
                var by = new Dictionary<int, List<CliffSheet.Cell>>(); foreach (var c in p.cells) foreach (var r in c.ring) { if (!by.TryGetValue(r.id, out var l)) by[r.id] = l = new List<CliffSheet.Cell>(); l.Add(c); } float o = R(0f, 50f);
                foreach (var c in p.cells) { float n = Mathf.PerlinNoise(c.c.x / 95f + 7.3f + c.i * 0.37f + o, c.c.y / 120f + 3.1f) + R(-0.16f, 0.16f) + (c.front - 0.62f) * 0.42f; int fam = n < 0.31f ? 1 : n < 0.47f ? 0 : n < 0.64f ? 3 : 2; var near = c.ring.SelectMany(r => by[r.id]).Where(q => q != c && q.pic >= 0).Distinct().ToList(); c.pic = Enumerable.Range(0, 12).OrderBy(q => near.Count(z => z.pic == q) * 10f + (Family[q] == fam ? 0f : 1f) + R(0, 0.5f)).First(); if (near.Any(z => z.pic == c.pic)) same++; c.ox = rng.Next(PW); c.oy = rng.Next(PH); c.flip = rng.Next(2) * 2 - 1; all.Add((c, c.main)); foreach (var f in c.far) if (!f.unused) all.Add((c, f)); }
            }
            foreach (var (_, c) in all) { var q = c.face.SelectMany(f => f.p).ToList(); c.u0 = Mathf.Floor(q.Min(z => z.x)); c.v1 = Mathf.Ceil(q.Max(z => z.y)); c.w = Mathf.CeilToInt(q.Max(z => z.x) - c.u0) + 1; c.h = Mathf.CeilToInt(c.v1 - q.Min(z => z.y)) + 1; }
            int X = Dark.xMax + Pad, Y = 0, row = Dark.height + 2 * Pad; foreach (var (_, c) in all.OrderByDescending(q => q.m.h).ThenByDescending(q => q.m.w)) { int w = (c.w + 2 * Pad + 1) / 2 * 2, h = (c.h + 2 * Pad + 1) / 2 * 2; if (X + w > AW) { X = 0; Y += row; row = 0; } c.x = X + Pad; c.y = Y + Pad; X += w; row = Mathf.Max(row, h); } height = (Y + row + 3) / 4 * 4; img = new Color32[AW * height]; flat = new Color32[AW * height];
            for (int y = -Pad; y < Dark.height + Pad; y++) for (int x = -Pad; x < Dark.width + Pad; x++) img[(Dark.y + y) * AW + Dark.x + x] = flat[(Dark.y + y) * AW + Dark.x + x] = Mul(Read(1, x + 4, y + 6, -1, 0f), 0.62f); foreach (var (c, m) in all) Paint(c, m);
        }
        /// <summary>濡れた所（0〜1）と、水の流れた跡（0〜1）：場所（部品の座標。ドット）で決める。</summary>
        float Wet(Vector3 q) { float l = 11f + 5f * (Mathf.PerlinNoise(q.x * 0.045f + 11.3f, q.z * 0.03f + 4.7f) - 0.5f) + 3f * (Mathf.PerlinNoise(q.x * 0.21f + 3.1f, 8.2f) - 0.5f); return q.y < l ? 1f : q.y < l + 2f ? 0.55f : 0f; }
        float Streak(Vector3 q, float front) { float a = Mathf.PerlinNoise(q.x * 0.33f + ph[0], q.y * 0.011f + ph[1]), b = Mathf.PerlinNoise(q.x * 0.045f + ph[2], q.y * 0.016f + ph[3]), s = Mathf.Lerp(0.60f, 0.70f, front); return a > s && b > 0.42f ? a > s + 0.09f ? 1f : 0.5f : 0f; }

        void Paint(CliffSheet.Cell c, CliffSheet.Chart m)
        {
            int w = m.w, h = m.h, q = c.pic, ox = c.ox % Mathf.Max(1, PW - w + 1), oy = c.oy % Mathf.Max(1, PH - h + 1); var o = new Color32[w * h]; var f1 = new Color32[w * h]; int mid = pal[q].Length * 11 / 20; var has = new bool[w * h]; float phase = R(0, 100); float Worn(int x, int y) => Mathf.PerlinNoise(x * 0.07f + phase, y * 0.07f + phase * 1.7f); float vlo = c.face.Where(f => f.kind < 2).SelectMany(f => f.p).Min(z => z.y), vhi = c.face.Where(f => f.kind < 2).SelectMany(f => f.p).Max(z => z.y);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                var p = new Vector2(m.u0 + x + 0.5f, m.v1 - y - 0.5f); int at = -1; for (int f = 0; f < m.face.Count && at < 0; f++) if (P.Inside(m.face[f].p, p)) at = f; if (at < 0) continue; var (_, kind, e, len) = m.face[at]; if (m.far) p = m.from + m.dir * p.x; int step = 0; bool line = false; float dim = 1f, wn = Worn(x, y); var w3 = c.c + c.U * p.x + c.V * p.y;
                if (kind < 2) { if ((p.y - vlo) / Mathf.Max(1f, vhi - vlo) < 0.28f && Worn(x + 40, y) > 0.45f) step--; foreach (var (a, b, eo) in c.edge) { var ab = b - a; float dd = (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude))).magnitude; if (dd > 1f) continue; if (eo.y > 0.5f && wn > 0.27f) step = Mathf.Max(step, 4); else if (eo.x < -0.5f && wn > 0.36f) step = Mathf.Max(step, 3); } }
                else if (kind == 2) step = e.y > 0.5f ? 3 : e.y < -0.5f ? -2 : e.x < 0f ? 2 : -2;
                else if (len < 5f) { if (e.y < -0.5f || e.x > 0.5f) line = wn > 0.2f; else step = -1; }
                else { step = e.y > 0.5f ? 1 : -2; if (e.y <= 0.5f) dim = 0.82f; }
                float wet = Wet(w3), st = Streak(w3, c.front); if (st > 0f) step -= st > 0.9f ? 3 : 2; Color32 col = line ? pal[q][Mathf.RoundToInt((pal[q].Length - 1) * k.line * (1f - 0.6f * wet))] : Read(q, c.flip > 0 ? ox + x : PW - 1 - ox - x, oy + y, step, wet); float mul = Mathf.Lerp(0.52f, 1.10f, c.front) * c.tone * dim; o[y * w + x] = Mul(col, mul); int fi = mid + step; int fq = wet > 0.9f ? 7 : q; if (wet > 0f) fi = Mathf.RoundToInt(fi * Mathf.Lerp(1f, 0.27f, wet)); var fc = Mul(line ? col : pal[fq][Mathf.Clamp(fi, 0, pal[fq].Length - 1)], mul); if (line) fc.a = 254; f1[y * w + x] = fc; has[y * w + x] = true;
            }
            for (int pass = 0; pass < 7; pass++) { bool more = false; var h2 = (bool[])has.Clone(); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (has[y * w + x]) continue; foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1) }) { int X = x + dx, Y = y + dy; if (X >= 0 && Y >= 0 && X < w && Y < h && has[Y * w + X]) { o[y * w + x] = o[Y * w + X]; f1[y * w + x] = f1[Y * w + X]; h2[y * w + x] = true; more = true; break; } } } has = h2; if (!more) break; }
            for (int y = -Pad; y < h + Pad; y++) for (int x = -Pad; x < w + Pad; x++) { int i = Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1); img[(m.y + y) * AW + m.x + x] = has[i] ? o[i] : pal[q][0]; flat[(m.y + y) * AW + m.x + x] = has[i] ? f1[i] : pal[q][0]; }
        }
        /// <summary>足もとの石の絵（別に塗った物）を、下につなぐ。つなぐ前の高さを返す。</summary>
        public int Append(string png) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(png)); var px = t.GetPixels32(); int h = t.height, was = height; if (t.width != AW) throw new InvalidOperationException("幅が違う"); UnityEngine.Object.DestroyImmediate(t); Array.Resize(ref img, AW * (was + h)); Array.Resize(ref flat, AW * (was + h)); for (int y = 0; y < h; y++) { Array.Copy(px, (h - 1 - y) * AW, img, (was + y) * AW, AW); Array.Copy(px, (h - 1 - y) * AW, flat, (was + y) * AW, AW); } height = was + h; return was; }
        /// <summary>イの小さい絵：縦横とも半分。割れ目の線は、2×2ドットのどこかにあれば残す（色は混ぜない）。</summary>
        public Texture2D Small() { int W = AW / 2, H = height / 2; var o = new Color32[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { var c = flat[y * 2 * AW + x * 2]; for (int q = 1; q < 4; q++) { var d = flat[(y * 2 + q / 2) * AW + x * 2 + q % 2]; if (d.a == 254 && c.a != 254) c = d; } c.a = 255; o[(H - 1 - y) * W + x] = c; } var t = new Texture2D(W, H, TextureFormat.RGBA32, true); t.SetPixels32(o); t.Apply(true); return t; }
        /// <summary>イのくり返しの絵：原案の岩1枚を、上下左右に折り返して、つなぎ目なしにした物。真ん中の色との比（2倍で掛ける決まりなので、半分の値）。</summary>
        public Texture2D Pattern(int q = 3) { var o = new Color32[PW * 2 * PH * 2]; Color md = ((Color)pal[q][pal[q].Length * 11 / 20]).linear; for (int y = 0; y < PH * 2; y++) for (int x = 0; x < PW * 2; x++) { Color c = ((Color)pic[q][Fold(y, PH) * PW + Fold(x, PW)]).linear; o[(PH * 2 - 1 - y) * PW * 2 + x] = (Color32)new Color(Mathf.Clamp01(c.r / md.r * 0.5f), Mathf.Clamp01(c.g / md.g * 0.5f), Mathf.Clamp01(c.b / md.b * 0.5f), 1f).gamma; } var t = new Texture2D(PW * 2, PH * 2, TextureFormat.RGBA32, true); t.SetPixels32(o); t.Apply(true); return t; }
        public Vector2 PatternTiles => new Vector2(AW / (PW * 2f), height / (PH * 2f));
        public Vector2 Uv(CliffSheet.Chart c, Vector2 u) => new Vector2((c.x + u.x - c.u0) / AW, 1f - (c.y + c.v1 - u.y) / height);
        public Texture2D Texture() { var t = new Texture2D(AW, height, TextureFormat.RGBA32, true); var fl = new Color32[img.Length]; for (int y = 0; y < height; y++) Array.Copy(img, y * AW, fl, (height - 1 - y) * AW, AW); t.SetPixels32(fl); t.Apply(true); return t; }
    }

    /// <summary>部品を並べて、崖1つにする。</summary>
    public sealed class CliffRow
    {
        const float D = P.D; public readonly PixelMeshBuilder b = new PixelMeshBuilder(3); public readonly RockSkin edge = new RockSkin(1, 0.4f); public readonly List<(Vector3 p, Vector3 n, float depth)> ledges = new List<(Vector3, Vector3, float)>(); public readonly List<Vector3> shelf = new List<Vector3>(); public readonly List<Vector3[]> ends = new List<Vector3[]>(); public int seams, off; public float gap; readonly CliffInk ink; int gid;
        public CliffRow(CliffInk ink, Vector2 grassUv) { this.ink = ink; b.SetUvScale(1, grassUv); }
        const float Ease = 45f;
        /// <summary>部品を置く。at：始まりの点、t：縁に沿った向き、o：外の向き（世界の座標、ドット）。mirror：裏返し。</summary>
        public void Place(CliffSheet s, Vector3 at, Vector3 t, Vector3 o, bool mirror = false, Vector3 endT = default, Vector3 endO = default)
        {
            Vector3 V(Vector3 v) => t * (mirror ? -v.x : v.x) + Vector3.up * v.y + o * v.z; // 裏返すと、端の線の左右のゆれも逆になる。端から Ease ドットの中だけ、横へ寄せて、同じ線に戻す（端で全部、離れるほど少なく）
            Vector3 Fit(Vector3 p) { if (!mirror) return p; float j = CliffJoint.Side(p.y), d = Mathf.Min(Mathf.Abs(p.x - j), Mathf.Abs(s.w + j - p.x)); p.x -= 2f * j * Mathf.Clamp01(1f - d / Ease); return p; }
            Vector3 W(Vector3 p) => at + t * (mirror ? s.w : 0f) + V(Fit(p)); Vector2 G(Vector3 p) => new Vector2(p.x, p.z) * D;
            foreach (var q in s.tris) { Vector3 A = W(q.a), B = W(q.b), C = W(q.c); if (q.sub == 1) b.AddTriangle(1, A * D, B * D, C * D, G(A), G(B), G(C), V(q.n).normalized); else b.AddTriangle(0, A * D, B * D, C * D, ink.Uv(q.chart, q.ua), ink.Uv(q.chart, q.ub), ink.Uv(q.chart, q.uc), V(q.n).normalized); }
            for (int i = 0; i + 1 < s.top.Count; i++) { Vector3 A = W(s.top[i].g), B = W(s.top[i + 1].g), C = W(s.top[i + 1].back), E = W(s.top[i].back); b.AddQuad(1, A * D, B * D, C * D, E * D, G(A), G(B), G(C), G(E), Vector3.up); }
            gid += 5000; foreach (var (a, c, e, rim, id) in s.green) edge.green.Add((W(a), W(c), V(e).normalized, rim, gid + id)); foreach (var l in s.ledges) if (l.depth >= 6f && l.area >= 50f) ledges.Add((W(l.p) * D, V(l.n).normalized, l.depth)); foreach (var q in s.shelf) shelf.Add(W(q));
            var a0 = (mirror ? s.endR : s.endL).Select(W).ToArray(); var a1 = (mirror ? s.endL : s.endR).Select(W).ToArray(); if (ends.Count > 0) { var was = ends[ends.Count - 1]; seams++; for (int i = 0; i < a0.Length; i++) { float d = (was[i] - a0[i]).magnitude; if (d > 0.01f) off++; gap = Mathf.Max(gap, d); } } if (ends.Count == 0) Cap(a0, o, -t); ends.Add(a1); lastO = endO == default ? o : endO; lastT = endT == default ? t : endT;
        }
        /// <summary>足もとの石：形と絵は、試し5c の作り方のまま。絵だけ、同じ1枚の下の方へ移してある（from＝移した先の、上からの行）。</summary>
        public void Stones(Mesh m, int from) { var v = m.vertices; var uv = m.uv; var n = m.normals; int h2 = ink.height - from; Vector2 U(int i) => new Vector2(uv[i].x, 1f - (from + (1f - uv[i].y) * h2) / ink.height); var t = m.GetTriangles(0); for (int i = 0; i < t.Length; i += 3) b.AddTriangleOrdered(0, v[t[i]], v[t[i + 1]], v[t[i + 2]], U(t[i]), U(t[i + 1]), U(t[i + 2]), n[t[i]], n[t[i + 1]], n[t[i + 2]]); stones = t.Length / 3; }
        public int stones;
        Vector3 lastO, lastT; public void Finish(int seed) { Cap(ends[ends.Count - 1], lastO, lastT); CliffTrial5.Fringe(b, edge, seed, 8f); }
        /// <summary>並びの、両はしのふた：端の線から、土台の縁まで。</summary>
        void Cap(Vector3[] line, Vector3 o, Vector3 face) { Vector2 U(float x, float y) => new Vector2((CliffInk.Dark.x + x) / CliffInk.AW, 1f - (CliffInk.Dark.y + y) / ink.height); var zero = P.W(CliffTrial5.Foot[0]) / D; for (int i = 0; i + 1 < line.Length; i++) { Vector3 A = line[i], B = line[i + 1]; float za = Vector3.Dot(A - zero, o), zb = Vector3.Dot(B - zero, o); if (ends.Count > 0) { var e = P.W(CliffTrial5.Foot[2]) / D; za = Vector3.Dot(A - e, o); zb = Vector3.Dot(B - e, o); } Vector3 A2 = A - o * (za + 4f), B2 = B - o * (zb + 4f); float h = Mathf.Min(38f, A.y - B.y), x0 = i % 3 * 12f; b.AddQuadFacing(0, A * D, A2 * D, B2 * D, B * D, U(x0, 0), U(x0 + Mathf.Min(34f, za + 4f), 0), U(x0 + Mathf.Min(34f, zb + 4f), h), U(x0, h), face); } }
    }
}
