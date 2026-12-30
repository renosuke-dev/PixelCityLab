using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3d 滝の直し）：滝の形 2。落ちる水を、奥行きのある「水の束」にする。前の形（その3b の、2枚の面）は、メニュー 2h。
    /// - 束：上から見た切り口がつぶれた円の中に、細長い水の筋を、前後左右にずらして並べる。1本ずつが、落ち口から弧を描いて前へ飛び出す。筋は、自分の線を軸にして、いつもカメラの方を向く（シェーダーの uv.x＝8）。どの向きから見ても、筋の重なりが、束の厚みに見える。
    /// - 束の外に、ちぎれた細い筋と、離れて落ちる粒（uv.x＝9）。崖の出っぱりに当たる筋は、そこで白くなり、前と横へふくらむ。
    /// - 影：束の太さの筒を、影だけ落とす物として置く（水の面は透明なので、影を落とさない）。崖との間のすき間が、暗く見える。
    /// - 水けむり：Shaders/CapeMist と Scripts/Cape/CapeMist（板ではなく、立体のもやのかたまりの集まり）。
    /// </summary>
    public static partial class CapeFall
    {
        /// <summary>滝の形：1＝その3b（2枚の面、岩で囲んだ水たまり）、2＝その3d（束、沢）。</summary>
        public static int Ver = 2;
        /// <summary>束の横の半分（高さごと）は、前の形と同じ（上 0.46P → 下 0.80P）。奥行きの半分（落ち口からの下がりごと）。</summary>
        public static float HalfZ(float d) => d < 12f ? Mathf.Lerp(1.0f, 5.2f, d / 12f) : Mathf.Lerp(5.2f, 11.2f, (d - 12f) / 180f);
        /// <summary>束のまん中の線：落ち口からの下がり d → 崖の線から外への z。落ちる物の弧（横へは同じ速さ、下へは速くなる）。</summary>
        public static float Arc(float d) => 4f + 2.62f * Mathf.Sqrt(Mathf.Max(0f, d));
        /// <summary>落ちる所（海の面）の z。</summary>
        public static float LandZ2 => Arc(CapeStream.LipY);
        static readonly float[] Drop = { 0f, 0.15f, 0.7f, 1.6f, 3.4f, 7f, 13f, 21f, 31f, 42f, 54f, 66f, 78f, 90f, 102f, 114f, 126f, 138f, 150f, 162f, 174f, 186f };

        /// <summary>筋1本：切り口の中の場所（a＝左右、b＝前後。−1〜1）、幅の半分（上・下。ドット）、うしろほど大きい暗さ、始まる下がり。</summary>
        struct Strand { public float a, b, w0, w1, shade, from; public int seed; public bool loose; }
        static List<Strand> Strands()
        {
            var g = new System.Random(812); float R(float x, float y) => x + (float)g.NextDouble() * (y - x); var o = new List<Strand>(); int no = 0; void Add(float a, float b, float w0, float w1, float from = 0f, bool loose = false) => o.Add(new Strand { a = a, b = b, w0 = w0, w1 = w1, shade = Mathf.Clamp01(0.42f - 0.46f * b + R(-0.08f, 0.08f)), from = from, seed = ++no, loose = loose });
            // 芯：太い筋 6本。外：細い筋 9本。その外：ちぎれた筋 7本（途中から離れる）
            Add(-0.42f, -0.55f, 5.2f, 8.5f); Add(0.40f, -0.60f, 5.2f, 8.0f); Add(0.02f, -0.10f, 5.8f, 9.2f); Add(-0.62f, 0.12f, 4.4f, 7.0f); Add(0.62f, 0.05f, 4.6f, 7.4f); Add(-0.10f, 0.55f, 5.0f, 7.6f);
            for (int i = 0; i < 9; i++) { float t = (i + R(-0.2f, 0.2f)) * 6.2832f / 9f; Add(Mathf.Cos(t) * R(0.80f, 0.98f), Mathf.Sin(t) * R(0.80f, 0.98f), R(2.6f, 3.8f), R(3.8f, 6.0f)); }
            for (int i = 0; i < 7; i++) { float t = (i + 0.4f + R(-0.25f, 0.25f)) * 6.2832f / 7f; Add(Mathf.Cos(t) * R(1.12f, 1.38f), Mathf.Sin(t) * R(1.12f, 1.42f), R(1.0f, 1.4f), R(1.5f, 2.6f), R(22f, 90f), true); } return o.OrderBy(q => q.loose ? 1 : 0).ThenBy(q => q.b).ToList();
        }
        /// <summary>筋の上の点（滝の座標）。hit＝出っぱりに当たる強さ。</summary>
        static Vector3 At(Strand k, float d, out float hit)
        {
            float y = CapeStream.LipY - d, w = Mathf.Lerp(k.w0, k.w1, d / 190f), hx = Half(y), hz = HalfZ(d), join = k.loose ? Mathf.SmoothStep(0f, 1f, (d - k.from) / 30f) : 1f, a = k.loose ? Mathf.Lerp(k.a * 0.7f, k.a, join) : k.a, b = k.loose ? Mathf.Lerp(k.b * 0.7f, k.b, join) : k.b, x = a * (k.loose ? hx : Mathf.Max(0f, hx - w * 0.75f)) + Mathf.Sin(d * 0.045f + k.seed * 2.1f) * 1.5f * Mathf.Clamp01(d / 60f), z = (d < 0.8f ? Mathf.Lerp(-6f, 5f, d / 0.8f) : Arc(d)) + b * hz * Mathf.Clamp01(d / 3f); hit = 0f;
            foreach (var l in Ledges) { float past = l.y + 3f - y, side = x - l.x, near = Mathf.Clamp01(1.5f - Mathf.Abs(side) / l.z) * Mathf.Clamp01((26f + 9f - (z - hz * 0.2f)) / 14f); if (near <= 0f) continue; float push = Mathf.SmoothStep(0f, 1f, past / 7f) * (1f - Mathf.SmoothStep(0f, 1f, (past - 12f) / 70f)) * near; z += push * (6.5f - 2f * b); x += Mathf.Sign(side) * push * Mathf.Min(4f, Mathf.Abs(side) * 0.4f); hit = Mathf.Max(hit, near * Mathf.Clamp01(1f - Mathf.Abs(past - 2f) / 8f)); } return new Vector3(x, y, z);
        }
        /// <summary>筋を、面にする：uv＝(8＋0.9×暗さ、横〔ドット。シェーダーがカメラの方へ向けて広げる〕、道のり、番号＋幅の半分÷100)、法線＝筋の向き×（1＋当たる強さ）。</summary>
        static void Ribbon(Sh s, IList<Vector3> p, IList<float> w, IList<float> hit, float shade, int seed, Func<Vector3, Vector3> world)
        {
            float run = 0f; int[] was = null; for (int i = 0; i < p.Count; i++) { if (i > 0) run += (p[i] - p[i - 1]).magnitude; var t = (world(p[Mathf.Min(i + 1, p.Count - 1)]) - world(p[Mathf.Max(i - 1, 0)])).normalized * (1f + hit[i]); var u = new Vector4(8f + 0.9f * shade, 0f, run, seed + w[i] * 0.01f); int a = s.Add(world(p[i]), t, new Vector4(u.x, -w[i], u.z, u.w)), b = s.Add(world(p[i]), t, new Vector4(u.x, w[i], u.z, u.w)); if (was != null) s.t.AddRange(new[] { was[0], was[1], b, was[0], b, a }); was = new[] { a, b }; }
        }
        static float _length;
        static void Bundle(Sh s) { foreach (var k in Strands()) { var p = new List<Vector3>(); var w = new List<float>(); var h = new List<float>(); foreach (float d in Drop.Append(CapeStream.LipY + 3f)) { if (d < k.from) continue; p.Add(At(k, d, out float hit)); w.Add(Mathf.Lerp(k.w0, k.w1, d / 190f)); h.Add(hit); } Ribbon(s, p, w, h, k.shade, k.seed, q => W(q.x, q.z, q.y)); if (!k.loose) { float l = 0f; for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).magnitude; _length = l; } } }
        /// <summary>泉：崖の割れ目からしみ出す、細い水 3本（草地から 15ドット上 → 泉の面）。</summary>
        internal static void Trickle(Sh s, CapeStream.Line l)
        {
            Vector2 f = l.face, a = new Vector2(f.y, -f.x); float y0 = l.Surf(0f); using var pr = new CapePlants.Probe(GameObject.Find("崖").GetComponentsInChildren<MeshFilter>().Where(q => q.name == "上の段の崖").Select(q => q.sharedMesh)); int no = 60; foreach (var (x, top, w) in new[] { (-2.6f, 13f, 1.7f), (0.6f, 17f, 2.3f), (3.4f, 11f, 1.6f) })
            {
                var p = new List<Vector3>(); for (float y = top; y > -1f; y -= 3f) { var q = P.W(l.spring + a * (x / Per), P.Mid + y) / D; float z = pr.Out(q, P.Dir(f)); if (z < -60f) z = 0f; p.Add(new Vector3(x + Mathf.Sin(y * 0.4f + x) * 0.8f, P.Mid + y, Mathf.Max(z + 0.9f, p.Count > 0 ? p[p.Count - 1].z - 1f : -99f))); } var e = p[p.Count - 1]; p.Add(new Vector3(e.x, y0 + 0.2f, e.z + 1.5f)); Ribbon(s, p, p.Select((_, i) => w * (0.7f + 0.3f * i / p.Count)).ToList(), p.Select(_ => 0f).ToList(), 0.25f, ++no, v => P.W(l.spring + (a * v.x + f * v.z) / Per, v.y));
            }
        }
        /// <summary>束から離れて落ちる粒：uv＝(9、番号、四角の角)、法線＝横へ動く速さ（ドット/秒）。</summary>
        public const int FreeDrops = 26;
        static void Free(Sh s) { var g = new System.Random(55); float R(float x, float y) => x + (float)g.NextDouble() * (y - x); for (int i = 0; i < FreeDrops; i++) { float t = i * 2.39996f, a = Mathf.Cos(t), b = Mathf.Sin(t), d = R(8f, 130f), y = CapeStream.LipY - d; var at = W(a * Half(y) * 1.05f, Arc(d) + b * HalfZ(d) * 1.1f, y); var go = (T3 * (a * R(6f, 16f)) + N3 * (1.31f / Mathf.Sqrt(d) * 150f * 0.8f + b * R(4f, 12f))); int k = s.v.Count; foreach (var (x, z) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) }) s.Add(at, go, new Vector4(9f, i, x, z)); s.t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); } }
        /// <summary>影だけを落とす、束の筒。</summary>
        static void Shade(Sh s) { const int N = 10; var rows = new List<int[]>(); for (float d = 4f; d < CapeStream.LipY; d += 14f) { float y = CapeStream.LipY - d; rows.Add(Enumerable.Range(0, N).Select(i => { float t = i * 6.2832f / N; return s.Add(W(Mathf.Cos(t) * Half(y) * 0.62f, Arc(d) + Mathf.Sin(t) * HalfZ(d) * 0.6f, y), Vector3.up, default); }).ToArray()); } for (int i = 0; i + 1 < rows.Count; i++) for (int j = 0; j < N; j++) { int k = (j + 1) % N; float t = (j + 0.5f) * 6.2832f / N; var f = T3 * Mathf.Cos(t) + N3 * Mathf.Sin(t); s.Tri(rows[i][j], rows[i][k], rows[i + 1][k], f); s.Tri(rows[i][j], rows[i + 1][k], rows[i + 1][j], f); } }

        /// <summary>水けむりの材質と、面（カメラの方を向く、同じ大きさの面 3枚。奥・中・手前。もやの濃さは、シェーダーが、立体のかたまりから計算する）。</summary>
        static void Mist(Transform home, Func<Transform, string, Mesh, Material, int, bool, GameObject> add)
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/Cape1/M_Cape_FallMist.mat"; var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PixelCity/Shaders/CapeMist.shader") ?? throw new InvalidOperationException("シェーダーがない：CapeMist"); var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; CapeSea.Defaults(m); m.SetTexture("_Noise", CapeSea.Mat("M_Cape_SeaTop").GetTexture("_Noise")); m.renderQueue = 2966; EditorUtility.SetDirty(m);
            var s = new Sh(); var c = W(0f, LandZ2 + 4f, 0f); for (int k = 0; k < 3; k++) { int i = s.v.Count; foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) s.Add(c, Vector3.up, new Vector4(x, y, 1 - k, 0f)); s.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); } var mesh = s.Save("滝の水けむり"); mesh.bounds = new Bounds(c + Vector3.up * (0.7f * P.S), Vector3.one * (4.2f * P.S)); var g = add(home, "滝の水けむり", mesh, m, 1, false); var o = g.AddComponent<CapeMist>(); o.land = c; o.along = T3; o.outward = N3; o.unit = P.S;
        }
        internal static string PutBundle(Func<string, Transform> root, Material mat, Func<Transform, string, Mesh, Material, int, bool, GameObject> add)
        {
            var home = root(Group); string log = CapeStream.Notch(root("崖").Find("中の段の崖").GetComponent<MeshFilter>()); var wet = new Sh(); Wet(wet, root("崖").GetComponentsInChildren<MeshFilter>().Where(f => f.name == "中の段の崖")); add(home, "滝の濡れた岩", wet.Save("滝の濡れた岩"), mat, -1, false); var water = new Sh(); Bundle(water); mat.SetVector("_FallL", new Vector4(_length, CapeStream.LipY, 0, 0)); EditorUtility.SetDirty(mat); add(home, "滝の水", water.Save("滝の水（束）"), mat, 0, false); var shade = new Sh(); Shade(shade); var sg = add(home, "滝の影", shade.Save("滝の影"), CapeSea.Mat("M_Cape_QuayWall"), 0, false); sg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Mist(home, add); var sp = new Sh(); Free(sp); Spray(sp, false); var spray = add(home, "滝のしぶき", sp.Save("滝のしぶき"), mat, 2, false); { var m = spray.GetComponent<MeshFilter>().sharedMesh; var b = m.bounds; b.min = new Vector3(b.min.x, 0f, b.min.z); b.Expand(new Vector3(0.7f, 0.8f, 0.7f)); m.bounds = b; }
            var sw = home.gameObject.AddComponent<CapeFallSwitch>(); sw.land = new Vector2(P.W(Land).x, P.W(Land).z); sw.along = new Vector2(T3.x, T3.z); float L = CapeStream.LipY; string W2(float d) => $"{Half(L - d) * 2f / Per:F2}／{HalfZ(d) * 2f / Per:F2}／{(Arc(d) - HalfZ(d) - 4f) / Per:F2}"; return $"\n{log}\n滝の束：筋 {Strands().Count}本、線の長さ {_length:F0}ドット、正面の幅／横から見た幅／崖からの離れ（P。形の数字） 上 {W2(12f)}・中 {W2(L * 0.5f)}・下 {W2(L)}、三角形 水 {water.t.Count / 3}・粒としぶき {sp.t.Count / 3}";
        }
    }
}
