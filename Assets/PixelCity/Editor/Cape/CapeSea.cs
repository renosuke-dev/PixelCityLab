using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-29（指示：Phase 4 段1 その3a 海の見せ方）：岬の海を作る。今ある形（崖・洞窟・アーチ・海の岩・岸壁・砂浜）は変えず、海の面の高さで切った線から、全部を計算する。
    /// 作る順：①海の面（高さ 0）で、今ある形を切り、岸の線を取り出す。②岸からの距離と、水の厚み（見せる深さ）を計算し、絵（cape_sea_map）に焼く。③海の底、④岩・崖・岸壁の、海の面から下（すそ）、⑤水の中の石、⑥海の面、⑦台の縁の断面。
    /// 見せる深さと、形の深さは、違う：台の底が −40ドット（人の背丈の 0.74）で、画面にも、下へのばす余地がない。0.3 まではそのまま、その先は縮めて、いちばん深い所の形を −28ドットにする（Down）。色は、見せる深さで決める。
    /// 単位は、人の背丈＝1（54ドット）。場所は、割り付けの r（画面の右）・f（奥）。
    /// </summary>
    public static partial class CapeSea
    {
        public const string Group = "海と台", OldGroup = "前の海", Models = "Assets/PixelCity/Art/Models/Cape1", Tex = "Cape1/"; const float D = P.D, Per = P.Person, S = P.S;

        // ================= 深さの決まり =================
        /// <summary>見せる深さ v → 形の深さ。Same まで同じ。その先は、なめらかに縮め、いちばん深くても Same＋Squeeze。シェーダーの _Fold と同じ数字。</summary>
        public const float Same = 0.30f, Squeeze = 0.2185f, Deepest = 2.4f;
        public static float Down(float v) => v <= Same ? v : Same + Squeeze * (1f - Mathf.Exp(-(v - Same) / Squeeze));
        /// <summary>岸の種類ごとの、岸からの距離 d → 見せる深さ。砂浜：砂の傾き（1進むと 0.174 下がる）を、そのまま 2.3 まで続け、その先で深くなる。</summary>
        public static float BeachDeep(float d) => 0.1742f * Mathf.Min(d, 2.3f) + 0.62f * Mathf.Max(0f, d - 2.3f);
        /// <summary>崖・アーチ・洞窟：足もとは岩の棚（深さ 0.18〜0.42、幅 0.75）、その先で深くなる。</summary>
        public static float RockDeep(float d) => 0.18f + 0.24f * Sm(0f, 0.7f, d) + 0.85f * Mathf.Max(0f, d - 0.75f);
        /// <summary>海の岩：まわりが浅い。</summary>
        public static float StoneDeep(float d) => 0.30f + 1.0f * Mathf.Max(0f, d - 0.15f);
        /// <summary>岸壁：すぐ深い。</summary>
        public static float QuayDeep(float d) => 0.85f + 1.1f * d;
        static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float SMin(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k; return Mathf.Min(a, b) - h * h * k * 0.25f; }
        static float Mura(float r, float f, float s, float o) => Mathf.PerlinNoise(r / s + o + 40f, f / s + o * 1.7f + 40f);

        // ================= 岸の線 =================
        public enum Kind { Beach, Quay, Rock, Stone }
        /// <summary>岸の線の1切れ。n＝水の側。na・nb＝端の点での、水の側（となりの切れとの平均）。u＝絵の場所（岸壁の、すその絵をつなげるため）。</summary>
        public sealed class Seg { public Vector2 a, b, n, na, nb, ua, ub; public Kind kind; public bool port; /* 港の物（段2 その3）の線か */ public float Len => (b - a).magnitude; }
        static Kind? KindOf(string name) => name == "砂浜" ? Kind.Beach : name == CapeHarbor.Mole ? Kind.Quay : name == CapeHarbor.Rubble ? Kind.Stone : name.StartsWith("岸壁") ? Kind.Quay : name == "海の岩" ? Kind.Stone : name.Contains("崖") || name.Contains("洞窟") || name.Contains("アーチの岩") ? Kind.Rock : (Kind?)null;
        static IEnumerable<MeshFilter> Land() => new[] { "崖", "歩ける面", CapeHarbor.Root }.Select(GameObject.Find).Where(g => g != null).SelectMany(g => g.GetComponentsInChildren<MeshFilter>()).Where(f => KindOf(f.name) != null && f.sharedMesh != null);
        public static Vector2 Plan(Vector3 v) => new Vector2(Vector3.Dot(v, P.R), Vector3.Dot(v, P.F)) / S;

        /// <summary>今ある形を、高さ y（ドット）で切る。</summary>
        public static List<Seg> Slice(float y)
        {
            var o = new List<Seg>(); foreach (var f in Land())
            {
                var k = KindOf(f.name).Value; bool port = f.transform.root.name == CapeHarbor.Root; var m = f.sharedMesh; var mx = f.transform.localToWorldMatrix; var v = m.vertices.Select(p => mx.MultiplyPoint3x4(p)).ToArray(); var uv = m.uv; var h = v.Select(p => { float d = p.y / D - y; return Mathf.Abs(d) < 1e-3f ? 1e-3f : d; }).ToArray(); var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; bool A = h[a] > 0, B = h[b] > 0, C = h[c] > 0; if (A == B && B == C) continue; var n3 = Vector3.Cross(v[b] - v[a], v[c] - v[a]); var n = new Vector2(Vector3.Dot(n3, P.R), Vector3.Dot(n3, P.F)); if (n.sqrMagnitude < 1e-16f) continue;
                    var q = new List<(Vector2 p, Vector2 u)>(2); foreach (var (x, z) in new[] { (a, b), (b, c), (c, a) }) if (h[x] > 0 != h[z] > 0) { float w = h[x] / (h[x] - h[z]); q.Add((Plan(Vector3.Lerp(v[x], v[z], w)), uv.Length > 0 ? Vector2.Lerp(uv[x], uv[z], w) : Vector2.zero)); }
                    if (q.Count == 2 && (q[0].p - q[1].p).sqrMagnitude > 1e-10f) o.Add(new Seg { a = q[0].p, b = q[1].p, ua = q[0].u, ub = q[1].u, n = n.normalized, kind = k, port = port });
                }
            }
            // 端の点で、となりの切れの向きを足し合わせる（角の外・内で、どちらが水かを決めるため）
            (int, int) K(Vector2 p) => (Mathf.RoundToInt(p.x * 2048f), Mathf.RoundToInt(p.y * 2048f)); var sum = new Dictionary<(int, int), Vector2>(); foreach (var s in o) foreach (var p in new[] { s.a, s.b }) sum[K(p)] = (sum.TryGetValue(K(p), out var q) ? q : Vector2.zero) + s.n; foreach (var s in o) { var na = sum[K(s.a)]; var nb = sum[K(s.b)]; s.na = na.sqrMagnitude > 1e-3f ? na.normalized : s.n; s.nb = nb.sqrMagnitude > 1e-3f ? nb.normalized : s.n; } return o;
        }

        // ================= 距離と厚み =================
        public sealed class Field
        {
            public float cell, r0, f0; public int w, h; public float[] all, main, deep, kind, beach, quay, rock, stone, dark, rocky;
            public Vector2 At(int i) => new Vector2(r0 + (i % w + 0.5f) * cell, f0 + (i / w + 0.5f) * cell);
            public float Read(float[] a, Vector2 q) { float x = Mathf.Clamp((q.x - r0) / cell - 0.5f, 0, w - 1.001f), y = Mathf.Clamp((q.y - f0) / cell - 0.5f, 0, h - 1.001f); int i = (int)x, j = (int)y; x -= i; y -= j; int k = j * w + i; return Mathf.Lerp(Mathf.Lerp(a[k], a[k + 1], x), Mathf.Lerp(a[k + w], a[k + w + 1], x), y); }
        }
        /// <summary>1点から線の切れまでの距離の2乗。</summary>
        static float Sq(Seg s, float x, float y) { float ex = s.b.x - s.a.x, ey = s.b.y - s.a.y, px = x - s.a.x, py = y - s.a.y, t = (px * ex + py * ey) / (ex * ex + ey * ey); t = t < 0 ? 0 : t > 1 ? 1 : t; px -= ex * t; py -= ey * t; return px * px + py * py; }
        /// <summary>全部のます目から、いちばん近い切れまでの距離（水の側が正）。となりのますの答えを、行き帰り2回ずつ伝える。</summary>
        static float[] Distance(Field g, List<Seg> l)
        {
            int n = g.w * g.h; var id = Enumerable.Repeat(-1, n).ToArray(); var ds = Enumerable.Repeat(1e9f, n).ToArray(); if (l.Count == 0) return ds;
            void Try(int i, int k) { if (k < 0) return; float d = Sq(l[k], g.r0 + (i % g.w + 0.5f) * g.cell, g.f0 + (i / g.w + 0.5f) * g.cell); if (d < ds[i]) { ds[i] = d; id[i] = k; } }
            for (int k = 0; k < l.Count; k++) { int m = Mathf.CeilToInt(l[k].Len / g.cell * 1.5f) + 1; for (int j = 0; j <= m; j++) { var p = Vector2.Lerp(l[k].a, l[k].b, j / (float)m); int x = (int)((p.x - g.r0) / g.cell), y = (int)((p.y - g.f0) / g.cell); for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (x + dx >= 0 && x + dx < g.w && y + dy >= 0 && y + dy < g.h) Try((y + dy) * g.w + x + dx, k); } }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < g.h; y++) { for (int x = 0; x < g.w; x++) { int i = y * g.w + x; if (x > 0) Try(i, id[i - 1]); if (y > 0) { Try(i, id[i - g.w]); if (x > 0) Try(i, id[i - g.w - 1]); if (x < g.w - 1) Try(i, id[i - g.w + 1]); } } for (int x = g.w - 2; x >= 0; x--) Try(y * g.w + x, id[y * g.w + x + 1]); }
                for (int y = g.h - 1; y >= 0; y--) { for (int x = g.w - 1; x >= 0; x--) { int i = y * g.w + x; if (x < g.w - 1) Try(i, id[i + 1]); if (y < g.h - 1) { Try(i, id[i + g.w]); if (x > 0) Try(i, id[i + g.w - 1]); if (x < g.w - 1) Try(i, id[i + g.w + 1]); } } for (int x = 1; x < g.w; x++) Try(y * g.w + x, id[y * g.w + x - 1]); }
            }
            for (int i = 0; i < n; i++) { var s = l[id[i]]; var q = g.At(i); var e = s.b - s.a; float t = Vector2.Dot(q - s.a, e) / e.sqrMagnitude; var c = s.a + e * Mathf.Clamp01(t); ds[i] = Mathf.Sqrt(ds[i]) * (Vector2.Dot(q - c, t <= 0f ? s.na : t >= 1f ? s.nb : s.n) >= 0f ? 1f : -1f); } return ds;
        }
        public static Field Measure(List<Seg> line)
        {
            float x0 = P.Base.Min(q => q.x), x1 = P.Base.Max(q => q.x), y0 = P.Base.Min(q => q.y), y1 = P.Base.Max(q => q.y); const int Pad = 8; var g = new Field { cell = 2f / Per }; g.r0 = x0 - Pad * g.cell; g.f0 = y0 - Pad * g.cell; g.w = Mathf.CeilToInt((x1 - x0) / g.cell) + Pad * 2; g.h = Mathf.CeilToInt((y1 - y0) / g.cell) + Pad * 2; int n = g.w * g.h;
            List<Seg> Of(Kind k) => line.Where(s => s.kind == k).ToList(); g.beach = Distance(g, Of(Kind.Beach)); g.quay = Distance(g, Of(Kind.Quay)); g.rock = Distance(g, Of(Kind.Rock)); g.stone = Distance(g, Of(Kind.Stone)); g.all = new float[n]; g.main = new float[n]; g.deep = new float[n]; g.kind = new float[n]; g.dark = new float[n]; g.rocky = new float[n];
            for (int i = 0; i < n; i++)
            {
                float b = g.beach[i], q = g.quay[i], r = g.rock[i], s = g.stone[i]; float m = b, kd = 1f; if (Mathf.Abs(q) < Mathf.Abs(m)) { m = q; kd = 0f; } if (Mathf.Abs(r) < Mathf.Abs(m)) { m = r; kd = 0.5f; } g.main[i] = m; g.all[i] = Mathf.Abs(s) < Mathf.Abs(m) ? s : m; g.kind[i] = Mathf.Abs(s) < Mathf.Abs(m) ? 0.5f : kd;
                var p = g.At(i); float ab = Mathf.Abs(b), aq = Mathf.Abs(q), ar = Mathf.Abs(r), av = Mathf.Abs(s); if (g.all[i] < 0f) { ab = Mathf.Max(b, 0f); aq = Mathf.Max(q, 0f); ar = Mathf.Max(r, 0f); av = Mathf.Max(s, 0f); }
                float big = Mura(p.x, p.y, 1.7f, 3.1f) - 0.5f; float wr = Mathf.Exp(-Mathf.Min(ar, av + 0.15f) / 0.55f), wb = Mathf.Exp(-ab / 0.8f) + 0.16f; g.rocky[i] = Sm(0.30f, 0.62f, wr / (wr + wb) + 0.16f * big);
                float v = SMin(SMin(BeachDeep(ab), RockDeep(ar), 0.12f), SMin(StoneDeep(av), QuayDeep(aq), 0.12f), 0.12f); v *= 1f + 0.30f * big * Sm(0.25f, 0.9f, v); g.deep[i] = Mathf.Clamp(v, 0f, Deepest); float ext = P.Beyond(p); if (ext > 0f) (g.deep[i], g.rocky[i]) = Off(p, ext, g.deep[i], g.rocky[i], big);
            }
            Roof(g); return g;
        }
        /// <summary>広げた海（段2 その1b。前の台の右の縁より外）の底：岸壁から離れるほど深く（1P 進むと 0.34P。見せる深さ）。ところどころに、浅い所（場所、広さの半分、いちばん浅い所の見せる深さ、岩の割合）。前の台の中は、変えない。</summary>
        static readonly (Vector2 c, float r, float top, float rock)[] Shoals = { (new Vector2(12.6f, -7.6f), 1.0f, 0.50f, 0.95f), (new Vector2(16.9f, -5.0f), 1.5f, 0.42f, 0.95f), (new Vector2(17.6f, -1.6f), 1.3f, 0.80f, 0.10f), (new Vector2(14.6f, 1.4f), 1.5f, 0.70f, 0.10f), (new Vector2(17.3f, 5.6f), 1.3f, 0.55f, 0.90f) };
        static (float deep, float rocky) Off(Vector2 q, float ext, float deep, float rocky, float big)
        {
            float w = Sm(0f, 1.3f, ext), v = Mathf.Min(deep, Deepest) + 0.34f * ext * (1f + 0.6f * big), rk = rocky; foreach (var s in Shoals) { float d = (q - s.c).magnitude / s.r + (Mura(q.x, q.y, 0.75f, 7.7f) - 0.5f) * 0.9f + (Mura(q.x, q.y, 0.28f, 2.3f) - 0.5f) * 0.35f; v = SMin(v, s.top + 1.3f * s.r * Mathf.Max(0f, d - 0.35f), 0.35f); rk = Mathf.Max(rk, s.rock * (1f - Sm(0.55f, 1.25f, d))); }
            return (Mathf.Lerp(deep, Mathf.Max(v, 0.2f), w), Mathf.Lerp(rocky, rk, w));
        }
        /// <summary>屋根の下（洞窟の中、アーチの下）の暗さ：上に岩がある水のますで、屋根のない水までの距離。口のすぐ内がわから暗くなり、0.75 でいちばん暗い。</summary>
        static void Roof(Field g)
        {
            int n = g.w * g.h; var cover = new bool[n]; foreach (var f in Land().Where(f => KindOf(f.name) == Kind.Rock))
            {
                var m = f.sharedMesh; var mx = f.transform.localToWorldMatrix; var v = m.vertices.Select(p => mx.MultiplyPoint3x4(p)).ToArray(); var q = v.Select(p => { var u = Plan(p); return new Vector2((u.x - g.r0) / g.cell - 0.5f, (u.y - g.f0) / g.cell - 0.5f); }).ToArray(); var t = m.triangles; for (int i = 0; i < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; if (Mathf.Min(v[a].y, Mathf.Min(v[b].y, v[c].y)) < 4f * D) continue; Vector2 A = q[a], B = q[b], C = q[c]; float ar = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x); if (Mathf.Abs(ar) < 1e-6f) continue; int xa = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), xb = Mathf.Min(g.w - 1, Mathf.FloorToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x)))), ya = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), yb = Mathf.Min(g.h - 1, Mathf.FloorToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
                    for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++) { float w0 = ((B.x - x) * (C.y - y) - (B.y - y) * (C.x - x)) / ar, w1 = ((C.x - x) * (A.y - y) - (C.y - y) * (A.x - x)) / ar; if (w0 >= 0 && w1 >= 0 && w0 + w1 <= 1) cover[y * g.w + x] = true; }
                }
            }
            var d = new float[n]; for (int i = 0; i < n; i++) d[i] = g.main[i] < 0f ? 99f : cover[i] ? 98f : 0f; float e = g.cell, z = e * 1.414f; void T(int i, int j, float c) { /* 岸の内がわ（砂浜の上など）は、すぐ外の水の値を引きつぐ */ if (d[i] > 0f && (g.main[j] >= 0f || g.main[i] < 0f && d[j] < 90f) && d[j] + c < d[i]) d[i] = d[j] + c; }
            for (int pass = 0; pass < 3; pass++) { for (int y = 1; y < g.h; y++) for (int x = 1; x < g.w - 1; x++) { int i = y * g.w + x; T(i, i - 1, e); T(i, i - g.w, e); T(i, i - g.w - 1, z); T(i, i - g.w + 1, z); } for (int y = g.h - 2; y >= 0; y--) for (int x = g.w - 2; x > 0; x--) { int i = y * g.w + x; T(i, i + 1, e); T(i, i + g.w, e); T(i, i + g.w + 1, z); T(i, i + g.w - 1, z); } }
            for (int i = 0; i < n; i++) g.dark[i] = g.main[i] < -0.12f ? 0f : d[i] > 90f ? (g.main[i] < 0f ? 0f : 1f) : Sm(0.02f, 0.75f, d[i]);
        }

        // ================= 形 =================
        sealed class Shape
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector4> uv = new List<Vector4>(); public readonly List<int> t = new List<int>();
            public int Add(Vector3 p, Vector3 q, Vector4 u) { v.Add(p); n.Add(q); uv.Add(u); return v.Count - 1; }
            /// <summary>3点の面。face の側を表にする。</summary>
            public void Tri(int a, int b, int c, Vector3 face) { if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), face) >= 0f) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); } }
            public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector4 ua, Vector4 ub, Vector4 uc, Vector3 face) { var m = Vector3.Cross(b - a, c - a); if (m.sqrMagnitude < 1e-16f) return; m = m.normalized; if (Vector3.Dot(m, face) < 0f) m = -m; int i = Add(a, m, ua); Add(b, m, ub); Add(c, m, uc); Tri(i, i + 1, i + 2, m); }
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 ua, Vector4 ub, Vector4 uc, Vector4 ud, Vector3 face) { Flat(a, b, c, ua, ub, uc, face); Flat(a, c, d, ua, uc, ud, face); }
            public Mesh Save(string name)
            {
                string path = $"{Models}/{name}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = name + "_Mesh"; m.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m;
            }
        }
        static Vector2 Xz(Vector3 p) => new Vector2(p.x, p.z);
        /// <summary>岩（崖・洞窟・アーチ・海の岩）の、前からある形のうち、海の面より下の所：形を写し、0.15ドット外にかぶせる。前からある材質には、水の色が付かないため。その下は、すそ（Skirt）が続く。海の面より上は、シェーダーが切る。</summary>
        static void Cover(Shape bed)
        {
            foreach (var f in Land())
            {
                var k = KindOf(f.name); if (k != Kind.Rock && k != Kind.Stone) continue; var m = f.sharedMesh; var mx = f.transform.localToWorldMatrix; var v = m.vertices.Select(p => mx.MultiplyPoint3x4(p)).ToArray(); var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= 0f) continue; var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-14f) continue; n = n.normalized; var o = n * (0.15f * D); bool flat = Mathf.Abs(n.y) > 0.75f, x = Mathf.Abs(n.x) > Mathf.Abs(n.z);
                    Vector4 U(Vector3 p) => flat ? new Vector4(p.x, p.z, 1f, -1f) : new Vector4(x ? p.z : p.x, p.y * 1.15f, 1f, -1f); bed.Flat(a + o, b + o, c + o, U(a), U(b), U(c), n);
                }
            }
        }
        /// <summary>底の高さ（ドット）。岩の棚には、でこぼこを付ける。</summary>
        static float BedY(Field g, Vector2 q) { float v = g.Read(g.deep, q), r = g.Read(g.rocky, q), y = -Down(v) * Per - 0.5f; float bump = (Mura(q.x, q.y, 0.30f, 9.3f) - 0.5f) * 7f + (Mura(q.x, q.y, 0.85f, 1.9f) - 0.5f) * 6f; bump *= r * Sm(0.10f, 0.24f, v) * (1f - Sm(0.7f, 1.3f, v)); return y < -1f ? Mathf.Min(y + bump, y * 0.4f) : y; }
        static List<Vector2> Clip(List<Vector2> p, Vector2[] by)
        {
            for (int i = 0; i < by.Length && p.Count > 0; i++) { Vector2 a = by[i], e = by[(i + 1) % by.Length] - a; float Side(Vector2 q) => e.x * (q.y - a.y) - e.y * (q.x - a.x); var o = new List<Vector2>(); for (int j = 0; j < p.Count; j++) { Vector2 c = p[j], d = p[(j + 1) % p.Count]; float x = Side(c), y = Side(d); if (x >= 0f) o.Add(c); if (x >= 0f != y >= 0f) o.Add(Vector2.Lerp(c, d, x / (x - y))); } p = o; } return p;
        }
        /// <summary>海の底。12ドットのます目を、台の外形で切る。rim：台の縁の点（断面の形を、底の縁とぴったり合わせるため）。</summary>
        static Shape Bed(Field g, List<Vector2>[] rim)
        {
            var s = new Shape(); const float C = 12f / Per; /* ます目の線が、台の外形と重ならないように、少しずらす */ float x0 = P.Base.Min(q => q.x) - 0.37f * C, y0 = P.Base.Min(q => q.y) - 0.43f * C; int nx = Mathf.CeilToInt((P.Base.Max(q => q.x) - x0) / C), ny = Mathf.CeilToInt((P.Base.Max(q => q.y) - y0) / C); var at = new Dictionary<(int, int), int>();
            Vector3 N(Vector2 q) { const float e = 0.05f; float dx = (BedY(g, q + new Vector2(e, 0)) - BedY(g, q - new Vector2(e, 0))) / (2f * e * Per), dy = (BedY(g, q + new Vector2(0, e)) - BedY(g, q - new Vector2(0, e))) / (2f * e * Per); return (Vector3.up - P.R * dx - P.F * dy).normalized; }
            int V(Vector2 q) { var p = P.W(q, BedY(g, q)); return s.Add(p, N(q), new Vector4(p.x, p.z, -1f, -2f)); } int G(int i, int j) { if (!at.TryGetValue((i, j), out int k)) at[(i, j)] = k = V(new Vector2(x0 + i * C, y0 + j * C)); return k; }
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                Vector2 a = new Vector2(x0 + i * C, y0 + j * C), b = a + new Vector2(C, 0), c = a + new Vector2(C, C), d = a + new Vector2(0, C); var l = new List<Vector2> { a, b, c, d }; if (l.All(q => g.Read(g.main, q) < -0.45f)) { bool edge = l.Any(q => !P.Inside(P.Base, q)); if (!edge) continue; }
                if (l.All(q => P.Inside(P.Base, q) && P.EdgeDist(P.Base, q) > 1e-3f)) { int A = G(i, j), B = G(i + 1, j), E = G(i + 1, j + 1), F = G(i, j + 1); if (((i + j) & 1) == 0) { s.Tri(A, B, E, Vector3.up); s.Tri(A, E, F, Vector3.up); } else { s.Tri(A, B, F, Vector3.up); s.Tri(B, E, F, Vector3.up); } continue; }
                var p = Clip(l, P.Base); if (p.Count < 3) continue; var id = p.Select(V).ToArray(); for (int k = 1; k + 1 < id.Length; k++) s.Tri(id[0], id[k], id[k + 1], Vector3.up); foreach (var q in p) for (int e = 0; e < P.Base.Length; e++) if (P.SegDist(P.Base[e], P.Base[(e + 1) % P.Base.Length], q) < 1e-4f) rim[e].Add(q);
            }
            for (int e = 0; e < rim.Length; e++) { Vector2 a = P.Base[e], c = P.Base[(e + 1) % P.Base.Length]; float T(Vector2 q) => Vector2.Dot(q - a, c - a) / (c - a).sqrMagnitude; rim[e].Add(a); rim[e].Add(c); var l = rim[e].OrderBy(T).ToList(); rim[e] = l.Where((q, i) => i == 0 || (q - l[i - 1]).magnitude > 1e-3f).ToList(); } return s;
        }
        /// <summary>台の縁：内がわの壁（水ごしに、台のむこうが見えないように）、底の縁の、砂と岩の層（3.5ドット）。底と同じ材質。</summary>
        const float Layer = 3.5f;
        static void Sides(Field g, List<Vector2>[] rim, Shape bed)
        {
            float u = 0f; for (int e = 0; e < rim.Length; e++) { var l = rim[e]; Vector2 a0 = P.Base[e], c0 = P.Base[(e + 1) % P.Base.Length], d = (c0 - a0).normalized; var o = P.Dir(new Vector2(d.y, -d.x)); for (int i = 0; i + 1 < l.Count; i++) { Vector2 a = l[i], c = l[i + 1]; float w = (c - a).magnitude * S, ya = BedY(g, a), yc = BedY(g, c), va = g.Read(g.deep, a), vc = g.Read(g.deep, c), ra = g.Read(g.rocky, a), rc = g.Read(g.rocky, c); Vector4 U(float x, float y, float r, float v) => new Vector4(x, y * D, r, v);
                bed.Quad(P.W(a, ya), P.W(a, 0f), P.W(c, 0f), P.W(c, yc), U(u, ya, ra, va), U(u, 0, ra, va), U(u + w, 0, rc, vc), U(u + w, yc, rc, vc), -o); bed.Quad(P.W(a, ya - Layer), P.W(a, ya), P.W(c, yc), P.W(c, yc - Layer), U(u, ya - Layer, ra, -3f), U(u, ya, ra, -3f), U(u + w, yc, rc, -3f), U(u + w, yc - Layer, rc, -3f), o); u += w; } }
        }
        /// <summary>すそ：海の面の少し下（y ドット）で切った線から、底まで。out＝外へ広がる量（ドット）。</summary>
        static void Skirt(Field g, List<Seg> l, float y, float spread, float wob, Shape s, bool keepUv, float uvK)
        {
            float[] T = l.Count > 0 && l[0].kind == Kind.Stone ? new[] { 0f, 0.4f, 1f } : new[] { 0f, 0.25f, 0.6f, 1f }; foreach (var e in l)
            {
                if (g.Read(g.all, (e.a + e.b) * 0.5f + e.n * 0.07f) < 0f) continue; /* ほかの岩の中にかくれる所は、作らない */ Vector3 P3(Vector2 p, Vector2 n, int k)
                {
                    float t = T[k]; var o = p + n * (spread * Mathf.Pow(t, 0.8f) / Per); if (wob > 0f && k > 0) o += n * ((Mura(p.x + t, p.y - t, 0.16f, 5f + k) - 0.42f) * wob * 2f * Mathf.Min(1f, t * 2f) / Per); float b = keepUv ? -32f : BedY(g, o) - 4f; /* 底へ差し込む。岸壁は1切れが長く、間の底が低い所ですき間が出るので、いちばん深い底より下まで */ return P.W(o, Mathf.Lerp(y, Mathf.Min(b, y - 1f), t));
                }
                var face = P.Dir(e.n) + Vector3.up * 0.2f; bool x = Mathf.Abs(P.Dir(e.n).x) > Mathf.Abs(P.Dir(e.n).z); Vector4 U(Vector3 p, Vector2 uv) => keepUv ? new Vector4(uv.x * uvK, uv.y * uvK + (p.y - y * D), 1f, -1f) : new Vector4(x ? p.z : p.x, p.y * 1.15f, 1f, -1f);
                for (int k = 0; k + 1 < T.Length; k++) { Vector3 a = P3(e.a, e.na, k), b = P3(e.a, e.na, k + 1), c = P3(e.b, e.nb, k + 1), d = P3(e.b, e.nb, k); s.Quad(a, b, c, d, U(a, e.ua), U(b, e.ua), U(c, e.ub), U(d, e.ub), face); }
            }
        }
        /// <summary>空けておく所：岸壁の前の海（縁から外へ 2.0。桟橋と船）と、洞窟の口の正面（外へ 1.6 まで）。more＝広げる量。</summary>
        public static bool QuayFront(Vector2 q, float more) { var qp = P.QuayP; for (int i = P.QuayFront; i < P.QuayFront + 3; i++) { Vector2 a = qp[i], u = (qp[i + 1] - a).normalized, n = new Vector2(u.y, -u.x); float x = Vector2.Dot(q - a, u), z = Vector2.Dot(q - a, n); if (x >= -more && x <= (qp[i + 1] - a).magnitude + more && z > -more && z < 2f + more) return true; } return false; }
        public static bool CaveFront(Vector2 q, float more) => q.x > -4.7f - more && q.x < -2.9f + more && q.y > -3.2f - more && q.y < -1f + more;
        /// <summary>置いた、水の中の石（場所と半径）。作り直したときだけ入る（点検用）。</summary>
        public static List<(Vector2 p, float r)> StonesPut;
        /// <summary>水の中の石：岩の多い所の底に、半分うまった石を散らす。空けておく所（桟橋と船の海、滝つぼ、洞窟の口の前）には置かない。いちばん上は、海の面から 4ドットより下。</summary>
        static int Stones(Field g, Field real, Shape shape, int seed = 20261229) // g：港の物を入れる前の海（場所と乱数を、前と同じにするため）、real：今の海の底
        {
            var rnd = new System.Random(seed); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a); var put = new List<(Vector2 p, float r)>(); var trash = new Shape(); int gone = 0;
            foreach (bool off in P.WideSea ? new[] { false, true } : new[] { false }) /* 前の台の中の石は、前と同じ場所（乱数も、台の形も、前のまま）。off：そのあと、広げた海（段2 その1b）の浅い所にも、散らす */
            {
            var rimP = off ? P.Base : P.BaseA; int first = put.Count, most = off ? 34 : 95; float x0 = off ? 8f : rimP.Min(q => q.x), x1 = rimP.Max(q => q.x), y0 = rimP.Min(q => q.y), y1 = off ? rimP.Max(q => q.y) : 1.5f;
            for (int i = 0; i < 5200 && put.Count - first < most; i++)
            {
                var q = new Vector2(R(x0, x1), R(y0, y1)); if (off && P.Beyond(q) < 0.5f) continue; float size = R(0f, 1f), rad = Mathf.Lerp(4.5f, 17f, size * size) / Per; if (!P.Inside(rimP, q) || P.EdgeDist(rimP, q) < rad + 0.06f) continue; float all = g.Read(g.all, q), v = g.Read(g.deep, q), rk = g.Read(g.rocky, q); if (all < rad * 0.8f + 0.04f || v < 0.16f || v > (off ? 1.0f : 0.72f) || R(0f, 1f) > (rk > 0.5f ? 1f : 0.30f)) continue; if (P.SeaKeeps.Any(k => k.name.Contains("滝つぼ") && k.In(q, rad)) || Mathf.Abs(g.Read(g.quay, q)) < 1.2f || QuayFront(q, rad) || CaveFront(q, rad) || put.Any(o => (o.p - q).magnitude < (o.r + rad) * 1.05f)) continue;
                float by = BedY(g, q), top = Mathf.Min(rad * Per * R(0.55f, 0.85f), -by - 4f); if (top < 2.5f) continue; put.Add((q, rad)); bool hit = real != g && CapeHarbor.Near(q, rad); var s = hit ? trash : shape; if (hit) gone++; /* 杭・防波堤に当たる石は、乱数だけ進めて、置かない */ int n = rad * Per > 9f ? 8 : 6; float a0 = R(0f, 6.28f), asp = R(0.72f, 1f), turn = R(0f, 6.28f); var ring = new Vector3[3, 9]; float[] rr = { 1.08f, 0.80f, 0.34f }, hh = { -3f, 0.62f, 1f };
                for (int k = 0; k < 3; k++) for (int j = 0; j < n; j++) { float a = a0 + (j + R(-0.22f, 0.22f)) * 6.2832f / n, m = rad * rr[k] * R(0.86f, 1.12f), cx = Mathf.Cos(a) * m, cy = Mathf.Sin(a) * m * asp; var o = q + new Vector2(cx * Mathf.Cos(turn) - cy * Mathf.Sin(turn), cx * Mathf.Sin(turn) + cy * Mathf.Cos(turn)); ring[k, j] = P.W(o, k == 0 ? BedY(real, o) - 3f : by + top * hh[k] * R(0.88f, 1.05f)); }
                var mid = P.W(q, by); Vector4 U(Vector3 p) => new Vector4(p.x + p.y * 0.5f, p.z + p.y * 0.8f, 1f, -1f); for (int k = 0; k < 2; k++) for (int j = 0; j < n; j++) { Vector3 a = ring[k, j], b = ring[k + 1, j], c = ring[k + 1, (j + 1) % n], d = ring[k, (j + 1) % n]; s.Quad(a, b, c, d, U(a), U(b), U(c), U(d), (a + c) * 0.5f - mid + Vector3.up * 0.02f); }
                var peak = P.W(q, by + top * 1.04f); for (int j = 0; j < n; j++) s.Flat(ring[2, j], ring[2, (j + 1) % n], peak, U(ring[2, j]), U(ring[2, (j + 1) % n]), U(peak), Vector3.up);
            }
            }
            StonesPut = put; return put.Count - gone;
        }

        // ================= 絵と材質 =================
        static Texture2D Pic(string file, bool color, FilterMode filter, bool mip, TextureWrapMode wrap)
        {
            string p = PixelAssetUtil.TextureFolder + "/" + Tex + file; AssetDatabase.ImportAsset(p); var t = (TextureImporter)AssetImporter.GetAtPath(p); if (t == null) throw new InvalidOperationException("絵がない：" + p);
            if (t.sRGBTexture != color || t.filterMode != filter || t.mipmapEnabled != mip || t.wrapMode != wrap || t.textureCompression != TextureImporterCompression.Uncompressed || t.npotScale != TextureImporterNPOTScale.None || t.maxTextureSize < 2048 || !color && t.mipMapBias != 0f) { t.sRGBTexture = color; t.filterMode = filter; t.mipmapEnabled = mip; t.wrapMode = wrap; t.textureCompression = TextureImporterCompression.Uncompressed; t.npotScale = TextureImporterNPOTScale.None; t.maxTextureSize = 2048; if (!color) t.mipMapBias = 0f; t.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static void Write(string file, Texture2D t, bool exr) { string p = PixelAssetUtil.TextureFolder + "/" + Tex + file; var b = exr ? t.EncodeToEXR(Texture2D.EXRFlags.CompressZIP) : t.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(t); if (!File.Exists(p) || !File.ReadAllBytes(p).SequenceEqual(b)) File.WriteAllBytes(p, b); }
        static void Bake(Field g)
        {
            int n = g.w * g.h; var a = new Color[n]; for (int i = 0; i < n; i++) a[i] = new Color(Mathf.Clamp(g.all[i], -4f, 8f), Mathf.Clamp(g.main[i], -4f, 8f), g.deep[i], g.kind[i]); var t = new Texture2D(g.w, g.h, TextureFormat.RGBAHalf, false, true); t.SetPixels(a); t.Apply(); Write("cape_sea_map.exr", t, true);
            int w = g.w / 2, h = g.h / 2; var c = new Color32[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float r = 0, k = 0; for (int j = 0; j < 4; j++) { int i = (y * 2 + j / 2) * g.w + x * 2 + j % 2; r += g.dark[i]; k += g.rocky[i]; } c[y * w + x] = new Color32((byte)(r * 63.75f), (byte)(k * 63.75f), 0, 255); } t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.SetPixels32(c); t.Apply(); Write("cape_sea_map2.png", t, false);
        }
        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/Cape1/{name}.mat");
        /// <summary>色と数字を、シェーダーに書いた初めの値へもどす（値を決める所を、シェーダーの1か所にするため。材質のファイルを手で直しても、作り直すと、もどる）。</summary>
        public static void Defaults(Material m)
        {
            var s = m.shader; for (int i = 0; i < s.GetPropertyCount(); i++) { string n = s.GetPropertyName(i); if (n == "_Size" || n == "_MapU" || n == "_MapV" || n == "_Fold" || (s.GetPropertyFlags(i) & ShaderPropertyFlags.HideInInspector) != 0 || n == "_Surface") continue; switch (s.GetPropertyType(i)) { case ShaderPropertyType.Color: m.SetColor(n, s.GetPropertyDefaultVectorValue(i)); break; case ShaderPropertyType.Vector: m.SetVector(n, s.GetPropertyDefaultVectorValue(i)); break; case ShaderPropertyType.Float: case ShaderPropertyType.Range: m.SetFloat(n, s.GetPropertyDefaultFloatValue(i)); break; } }
        }
        static Material[] Materials(Field g)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PixelCity/Shaders/CapeSea.shader"); Texture2D sand = Pic("cape_seabed.png", true, FilterMode.Point, true, TextureWrapMode.Repeat), rock = Pic("cape_shelf.png", true, FilterMode.Point, true, TextureWrapMode.Repeat), quay = AssetDatabase.LoadAssetAtPath<Texture2D>(PixelAssetUtil.TextureFolder + "/Cape1/cape_quaywall.png"), net = Pic("cape_sea_net.png", false, FilterMode.Point, false, TextureWrapMode.Repeat), foam = Pic("cape_sea_foam.png", false, FilterMode.Point, false, TextureWrapMode.Repeat), mura = Pic("cape_sea_noise.png", false, FilterMode.Bilinear, false, TextureWrapMode.Repeat), map = Pic("cape_sea_map.exr", false, FilterMode.Bilinear, false, TextureWrapMode.Clamp), map2 = Pic("cape_sea_map2.png", false, FilterMode.Bilinear, false, TextureWrapMode.Clamp);
            Vector4 Row(Vector3 axis, float o, int n) => new Vector4(axis.x / S / (g.cell * n), axis.z / S / (g.cell * n), -o / (g.cell * n), 0);
            Material M(string name, Texture2D rk, bool top)
            {
                string p = $"{PixelAssetUtil.MaterialFolder}/Cape1/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; Defaults(m); m.SetTexture("_Sand", sand); m.SetTexture("_Rock", rk); m.SetTexture("_Net", net); m.SetTexture("_Foam", foam); m.SetTexture("_Noise", mura); m.SetTexture("_Map", map); m.SetTexture("_Map2", map2);
                m.SetVector("_Size", new Vector4(sand.width, rk.width, net.width, foam.width)); m.SetVector("_MapU", Row(P.R, g.r0, g.w)); m.SetVector("_MapV", Row(P.F, g.f0, g.h)); m.SetVector("_Fold", new Vector4(Same, Squeeze, 0, 0)); m.SetFloat("_Surface", top ? 1 : 0); if (top) m.EnableKeyword("_SURFACE"); else m.DisableKeyword("_SURFACE"); m.SetFloat("_Src", 1); m.SetFloat("_Dst", top ? 10 : 0); m.SetFloat("_ZW", top ? 0 : 1); m.SetFloat("_Off", top ? -1 : 0); m.SetOverrideTag("RenderType", top ? "Transparent" : "Opaque"); m.renderQueue = top ? 2960 : 2010; EditorUtility.SetDirty(m); return m;
            }
            return new[] { M("M_Cape_SeaBed", rock, false), M("M_Cape_SeaQuay", quay, false), M("M_Cape_SeaTop", rock, true) }.Concat(CapeHarbor.Here ? new[] { M("M_Cape_SeaPile", Pic(Path.GetFileName(CapeHarbor.PierTex), true, FilterMode.Point, true, TextureWrapMode.Repeat), false) } : new Material[0]).ToArray(); /* 4つ目：桟橋の杭の、水の中の所（段2 その3） */
        }

        /// <summary>段2 その3：桟橋の杭（岸からの距離に入れる。水ぎわの泡のため。水の深さは、変えない）と、桟橋の下の暗さ。</summary>
        static void Harbor(Field g)
        {
            foreach (var p in CapeHarbor.Piles) { int c = Mathf.CeilToInt(1.6f / g.cell), x0 = (int)((p.q.x - g.r0) / g.cell), y0 = (int)((p.q.y - g.f0) / g.cell); for (int y = Mathf.Max(0, y0 - c); y <= Mathf.Min(g.h - 1, y0 + c); y++) for (int x = Mathf.Max(0, x0 - c); x <= Mathf.Min(g.w - 1, x0 + c); x++) { int i = y * g.w + x; float d = (g.At(i) - p.q).magnitude - p.r / Per; if (d < g.all[i] && g.all[i] > 0f) { g.all[i] = d; g.kind[i] = 0.5f; } } }
            for (int i = 0; i < g.dark.Length; i++) g.dark[i] = Mathf.Max(g.dark[i], CapeHarbor.Shade(g.At(i)));
        }
        // ================= 組み立て =================
        /// <summary>今のシーンの海を作る。前の海（2枚の板）は、「前の海」の下に、しまっておく（置いてあるが、描かない）。</summary>
        public static string Put(Func<string, Transform> root)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); string log = ""; var line = Slice(0f); bool port = line.Any(s => s.port); var g0 = Measure(port ? line.Where(s => !s.port).ToList() : line); var g = g0; if (port) { g = Measure(line); Harbor(g); } /* 段2 その3：g0＝港の物を入れる前の海 */ var shallow = (float[])g0.deep.Clone(); if (CapeFall.On) CapeFall.Basin(g); log += $"岸の線：砂浜 {Sum(Kind.Beach):F1}、岸壁 {Sum(Kind.Quay):F1}、崖・アーチ・洞窟 {Sum(Kind.Rock):F1}、海の岩 {Sum(Kind.Stone):F1}（重なってかくれる所も数える）、切れ {line.Count}、絵 {g.w}×{g.h}、{clock.ElapsedMilliseconds}ミリ秒"; float Sum(Kind k) => line.Where(s => s.kind == k).Sum(s => s.Len);
            Bake(g); var mats = Materials(g); if (port) GameObject.Find(CapeHarbor.Root).transform.Find(CapeHarbor.PilesWet).GetComponent<MeshRenderer>().sharedMaterial = mats[3]; if (SystemInfo.supportsComputeShaders) BakeWater(g); log += $"／絵と材質 {clock.ElapsedMilliseconds}"; var rim = P.Base.Select(_ => new List<Vector2>()).ToArray(); var bed = Bed(g, rim); Sides(g, rim, bed); /* 砂浜の、海の面より下の所：砂浜の形を写し、0.1ドット上にかぶせる（底の絵と水の色が、波打ちぎわまで続く） */ var sandF = Land().First(f => f.name == "砂浜"); { var m = sandF.sharedMesh; var v = m.vertices; var nn = m.normals; var t = m.triangles; for (int i = 0; i < t.Length; i += 3) if (Mathf.Min(v[t[i]].y, Mathf.Min(v[t[i + 1]].y, v[t[i + 2]].y)) < 0f) { int[] id = new int[3]; for (int k = 0; k < 3; k++) { var p = v[t[i + k]]; id[k] = bed.Add(p + Vector3.up * (0.1f * D), nn[t[i + k]], new Vector4(p.x, p.z, 0f, -2f)); } bed.Tri(id[0], id[1], id[2], Vector3.up); } } int nb = bed.t.Count / 3; Cover(bed); int nc = bed.t.Count / 3 - nb; var cut = Slice(-3.5f).Where(s => s.kind == Kind.Rock || s.kind == Kind.Stone).ToList(); Skirt(g, cut.Where(s => s.kind == Kind.Rock).ToList(), -3.5f, 10f, 3.5f, bed, false, 1f); Skirt(g, cut.Where(s => s.kind == Kind.Stone).ToList(), -3.5f, 6f, 2f, bed, false, 1f); int ns = bed.t.Count / 3 - nb - nc; var full = g0.deep; g0.deep = shallow; int stones = Stones(g0, port ? g : g0, bed); g0.deep = full; /* 水の中の石は、滝つぼを深くする前の底で置く（場所が変わらないように。滝つぼには、石はない） */ var quay = new Shape(); Skirt(g, Slice(-5f).Where(s => s.kind == Kind.Quay).ToList(), -5f, 1.5f, 0f, quay, true, 96f * D);
            // 海の面：平らな面と、砂浜の上（砂の形の写し。濡れた砂と、上がる水）、台の縁の断面
            var top = new Shape(); { float u = 0f; for (int e = 0; e < rim.Length; e++) { var l = rim[e]; Vector2 d = (P.Base[(e + 1) % P.Base.Length] - P.Base[e]).normalized; var o = P.Dir(new Vector2(d.y, -d.x)); for (int i = 0; i + 1 < l.Count; i++) { Vector2 a = l[i], c = l[i + 1]; float w = (c - a).magnitude * S; top.Quad(P.W(a, BedY(g, a)), P.W(a, 0f), P.W(c, 0f), P.W(c, BedY(g, c)), new Vector4(2, u, 0, 0), new Vector4(2, u, 0, 0), new Vector4(2, u + w, 0, 0), new Vector4(2, u + w, 0, 0), o); u += w; } } }
            foreach (var (i, j, k) in P.Tris(P.Base)) top.Flat(P.W(P.Base[i]), P.W(P.Base[j]), P.W(P.Base[k]), Vector4.zero, Vector4.zero, Vector4.zero, Vector3.up); { var m = sandF.sharedMesh; var v = m.vertices; var t = m.triangles; var one = new Vector4(1, 0, 0, 0); for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float lo = Mathf.Min(a.y, Mathf.Min(b.y, c.y)) / D, hi = Mathf.Max(a.y, Mathf.Max(b.y, c.y)) / D; if (hi > 0f && lo < 8.5f) top.Flat(a, b, c, one, one, one, Vector3.up); } }
            // 台の断面：底の層の下から、台の底まで。絵と材質は、前と同じ
            Material sec = Mat("M_Cape_Section"), foot = Mat("M_Cape_QuayWall"); var sb = new PixelMeshBuilder(2); sb.SetUvScale(0, PixelAssetUtil.UvScaleFor(sec)); sb.SetUvScale(1, PixelAssetUtil.UvScaleFor(foot)); { float u = 0f; for (int e = 0; e < rim.Length; e++) { var l = rim[e]; Vector2 d = (P.Base[(e + 1) % P.Base.Length] - P.Base[e]).normalized; var o = P.Dir(new Vector2(d.y, -d.x)); for (int i = 0; i + 1 < l.Count; i++) { Vector2 a = l[i], c = l[i + 1]; float w = (c - a).magnitude * S, ya = BedY(g, a) - Layer, yc = BedY(g, c) - Layer; sb.AddQuadFacing(0, P.W(a, P.Bottom), P.W(a, ya), P.W(c, yc), P.W(c, P.Bottom), new Vector2(u, 0), new Vector2(u, (ya - P.Bottom) * D), new Vector2(u + w, (yc - P.Bottom) * D), new Vector2(u + w, 0), o); u += w; } } foreach (var (i, j, k) in P.Tris(P.Base)) { Vector3 p = P.W(P.Base[i], P.Bottom), q = P.W(P.Base[j], P.Bottom), r = P.W(P.Base[k], P.Bottom); sb.AddTriangle(1, p, q, r, Xz(p), Xz(q), Xz(r), Vector3.down); } }
            var home = root(Group); GameObject Add(string name, Mesh m, params Material[] ms) { var old = home.Find(name); var go = old != null ? old.gameObject : new GameObject(name); go.transform.SetParent(home, false); if (!go.TryGetComponent<MeshFilter>(out var f)) f = go.AddComponent<MeshFilter>(); f.sharedMesh = m; if (!go.TryGetComponent<MeshRenderer>(out var r)) r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off; return go; }
            Add("海の底と水中の岩", bed.Save("海の底と水中の岩"), mats[0]); Add("岸壁の水中の壁", quay.Save("岸壁の水中の壁"), mats[1]); Add("台の土の断面", PixelAssetUtil.SaveMesh(sb, $"{Models}/台の土の断面_Mesh.asset"), sec, foot); var face = Add("海の水面", top.Save("海の水面"), mats[2]); if (!face.TryGetComponent<CapeSeaClock>(out _)) face.AddComponent<CapeSeaClock>(); log += "\n" + PutWater(g, face, Add, mats); if (port) log += CapeHarbor.PutSpray(home);
            log += $"\n三角形：底と縁 {nb}、岩の水中の所 {nc}、すそ {ns}、水の中の石 {stones}個 {bed.t.Count / 3 - nb - nc - ns}、岸壁の下 {quay.t.Count / 3}、海の面 {top.t.Count / 3}、{clock.ElapsedMilliseconds}ミリ秒"; Last = g; LastLine = line; return log;
        }
        public static Field Last; public static List<Seg> LastLine;

        /// <summary>見せる海を選ぶ：0＝前の海（2枚の板）、1＝海 A、2＝海 B、3＝海 B＋動く水（再生中だけ動く。止まっているときは、海 B の絵）。砂浜の材質も合わせる（前の海だけ、手前の決まった幅が濡れた砂の絵）。</summary>
        public static string Use(int k)
        {
            GameObject Root(string n) => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o => o.name == n); GameObject now = Root(Group), old = Root(OldGroup); if (now == null || old == null) return "新しい海が、このシーンにない（メニュー 2 で作る）"; now.SetActive(k != 0); old.SetActive(k == 0); var fall = Root(CapeFall.Group); if (fall != null) fall.SetActive(k != 0); /* 前の海では、滝を隠す */
            var beach = Land().First(f => f.name == "砂浜").GetComponent<MeshRenderer>(); Material sand = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Sea_sea_sand.mat"), wet = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Sea_sea_wetsand.mat"); beach.sharedMaterials = new[] { k == 0 ? wet : sand, sand };
            var c = now.GetComponentInChildren<CapeSeaClock>(true); if (c != null) { c.seaB = k >= 2; if (k != 0) c.Push(); } var water = now.GetComponentInChildren<CapeWater>(true); if (water != null) water.Set(k == 3);  else if (k == 3) return "動く水が、このシーンにない（メニュー 2 で作る）"; return new[] { "前の海（2枚の板）", "海 A（段がはっきり分かれる）", "海 B（段の境を網点でつなぐ）", "海 B＋動く水" }[k];
        }
        /// <summary>岬のシーンに保存する海（Use の番号）。</summary>
        public const int Saved = 3;
        const string Menu = "PixelCity/灯台の岬（Phase 4 段1）/";
        [MenuItem(Menu + "海を見比べる/海 A（段がはっきり分かれる）")] static void MA() => Debug.Log("[PixelCity] " + Use(1));
        [MenuItem(Menu + "海を見比べる/海 B（段の境を網点でつなぐ）")] static void MB() => Debug.Log("[PixelCity] " + Use(2));
        [MenuItem(Menu + "海を見比べる/海 B＋動く水")] static void MW() => Debug.Log("[PixelCity] " + Use(3));
        [MenuItem(Menu + "海を見比べる/前の海（2枚の板）")] static void M0() => Debug.Log("[PixelCity] " + Use(0));

        /// <summary>試し用：開いているシーン（再生中でもよい）の海を、作り直す。前の海が「海と台」にあれば、「前の海」へ移す。</summary>
        public static string Try()
        {
            Transform Root(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } var now = Root(Group); if (now.Find("海の面") != null) { var old = Root(OldGroup); foreach (var n in new[] { "海の面", "台の断面", "岸の近くの海" }) { var t = now.Find(n); if (t != null) t.SetParent(old, false); } } string log = Put(Root); return log + "\n" + Use(Saved);
        }
    }
}
