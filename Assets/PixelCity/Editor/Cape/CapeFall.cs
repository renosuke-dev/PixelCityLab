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
    /// 2026-12-30（指示：Phase 4 段1 その3b 滝と滝つぼ）：中の段の縁の水たまりから、海へ落ちる滝。形だけを作る（絵と動きは、海のシェーダー CapeSea の使い方の1つ〔_FALL〕。新しいシェーダーは足していない）。
    /// - 場所の座標（ドット）：x＝滝の崖の面に沿って右へ（0＝滝のまん中）、z＝崖の面の線から外（海）へ、y＝海の面からの高さ。数字は、このファイルの1か所。
    /// - 作る物：①滝の口の水たまり（底、水の面、まわりの岩）②落ちる水（うしろの面と、手前の面の2枚）③水が当たる、崖の出っぱり 2つと、落ち口の両わきの岩 ④濡れた岩（崖の面の写しに、暗い色を重ねる）⑤しぶき ⑥水けむり ⑦草・しだ・花（草木の表の「滝・」の行）。
    /// - 滝つぼ：底を、滝の落ちる所だけ深くする（Basin。海の底の計算の中で使う）。動く水では、落ちる所を「水が注ぐ所」にする（Pour）。海 A・海 B では、式で波紋と泡を描く。
    /// - 崖の形は、変えない。滝を足す前の岬は、メニュー 2g。
    /// - 2026-12-30（その3d 滝の直し）：このファイルの水たまり・2枚の面・板の水けむりは、「形 1」（メニュー 2h で戻せる）。今の「形 2」は、CapeFallBundle.cs（水の束、水けむり）と CapeStream.cs（泉と沢）。濡れた岩、出っぱり、しぶき、滝つぼの底、崖の面の草は、両方で使う。
    /// </summary>
    public static partial class CapeFall
    {
        const float D = P.D, Per = P.Person; public const string Group = "滝", RockName = "滝の岩";
        /// <summary>滝を作るか（メニュー 2g で作るときだけ、切る）。</summary>
        public static bool On = true;
        static readonly Vector2 A = P.FallFace[0], T2 = (P.FallFace[1] - P.FallFace[0]).normalized, N2 = new Vector2(T2.y, -T2.x), C2 = A + T2 * ((-5.80f - A.x) / T2.x);
        /// <summary>滝の座標（ドット）→ 割り付けの場所・世界の場所。</summary>
        public static Vector2 Q(float x, float z) => C2 + (T2 * x + N2 * z) / Per; public static Vector3 W(float x, float z, float y) => P.W(Q(x, z), y);
        /// <summary>割り付けの場所 → 滝の座標の x・z。</summary>
        public static Vector2 Local(Vector2 q) { var d = (q - C2) * Per; return new Vector2(Vector2.Dot(d, T2), Vector2.Dot(d, N2)); }

        // ================= 数字 =================
        /// <summary>水たまり：まん中の z、左右と奥行きの半分、水の面の高さ、落ち口の幅の半分。</summary>
        const float Foot = 21.5f, PoolZ = -33f, PoolX = 23f, PoolR = 28f, PoolY = P.Mid + 6f; public const float LipHalf = 12.5f;
        /// <summary>落ちる水の、横から見た線（z、y）。</summary>
        static readonly Vector2[] Path = { new Vector2(-7f, PoolY), new Vector2(2f, PoolY - 0.4f), new Vector2(7f, PoolY - 2.4f), new Vector2(10.5f, PoolY - 7f), new Vector2(12.5f, PoolY - 15f), new Vector2(14f, PoolY - 32f), new Vector2(15f, 135f), new Vector2(16f, 100f), new Vector2(17f, 60f), new Vector2(18f, 25f), new Vector2(18.5f, -4f) };
        /// <summary>落ちる水の幅の半分（高さごと）。上 0.5P → 下 0.8P。</summary>
        public static float Half(float y) => Mathf.Lerp(Foot, LipHalf, Mathf.Pow(Mathf.Clamp01(y / PoolY), 1.25f));
        /// <summary>水が当たる、崖の出っぱり：x、上の面の高さ、左右の半分の幅。シェーダーの _FallRock と同じ。</summary>
        public static readonly Vector3[] Ledges = { new Vector3(-9f, 132f, 11f), new Vector3(10f, 70f, 13f) };
        /// <summary>落ちる所（海の面）の z。</summary>
        public const float LandZ = 19f;
        public static Vector2 Land => Q(0f, Ver == 2 ? LandZ2 : LandZ);

        /// <summary>水たまりの中か（k＝大きさの割合）。</summary>
        public static bool InPool(Vector2 q, float k) { if (CapeStream.Here) return CapeStream.InWater(q); var l = Local(q); var e = l - new Vector2(0f, PoolZ); float a = Mathf.Atan2(e.y / PoolR, e.x / PoolX); return e.magnitude < (Ring(a, k) - new Vector2(0f, PoolZ)).magnitude; }
        /// <summary>落ちる水の、右の端（滝の座標の x。いちばん広い所）。</summary>
        public static float RightEdge => Half(0f) * 1.12f;

        // ================= 滝つぼの底 =================
        /// <summary>滝の落ちる所だけ、底を深くする。まわりは、そのまま。</summary>
        public static void Basin(CapeSea.Field g)
        {
            var c = Q(0f, LandZ + 14f); for (int i = 0; i < g.deep.Length; i++) { var d = Local(g.At(i)) - Local(c); float r = new Vector2(d.x / 1.15f, d.y).magnitude / Per; if (r > 0.95f || g.all[i] < -0.02f) continue; float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.95f, r)); g.deep[i] = Mathf.Max(g.deep[i], Mathf.Lerp(g.deep[i], 1.30f, w)); }
        }
        /// <summary>動く水の、水が注ぐ所。</summary>
        public static CapeWater.Pour Pour() => new CapeWater.Pour { at = Land, radius = 0.22f, rate = 30f, period = 1.7f, swing = 1f, foamRadius = 0.42f, foam = 3f };

        // ================= 形 =================
        internal sealed class Sh
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector4> uv = new List<Vector4>(); public readonly List<int> t = new List<int>();
            public int Add(Vector3 p, Vector3 q, Vector4 u) { v.Add(p); n.Add(q); uv.Add(u); return v.Count - 1; }
            public void Tri(int a, int b, int c, Vector3 face) { if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), face) >= 0f) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); } }
            public Mesh Save(string name) { string path = $"{CapeBuilder.Folder}/{name}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = name + "_Mesh"; m.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m; }
        }
        internal static readonly Vector3 T3 = P.Dir(T2), N3 = P.Dir(N2);
        /// <summary>水たまりの輪郭（まるに近い、少しゆがんだ形）。</summary>
        static Vector2 Ring(float a, float k) { float w = 1f + 0.07f * Mathf.Sin(a * 3f + 0.8f) + 0.04f * Mathf.Sin(a * 5f + 2.1f); return new Vector2(Mathf.Cos(a) * PoolX * w * k, PoolZ + Mathf.Sin(a) * PoolR * w * k); }

        /// <summary>水の中の物（海のシェーダーの、不透明の使い方。w＝−10−厚み：海の面とは別の高さの、水の中）：水たまりの底と、落ち口までの溝の底。</summary>
        static Sh Floor()
        {
            var s = new Sh(); int V(float x, float z, float y, float deep) { var p = W(x, z, y); return s.Add(p, Vector3.up, new Vector4(p.x, p.z, 1f, -10f - Mathf.Max(0f, deep) * 1.7f / Per)); } const int N = 28; int c = V(0f, PoolZ, PoolY - 5.6f, 5.6f); int[] a = new int[N], b = new int[N]; for (int i = 0; i < N; i++) { float t = i * 6.28319f / N; var q = Ring(t, 0.6f); a[i] = V(q.x, q.y, PoolY - 4.6f, 4.6f); q = Ring(t, 1.12f); b[i] = V(q.x, q.y, PoolY - 0.8f, 0.8f); }
            for (int i = 0; i < N; i++) { int j = (i + 1) % N; s.Tri(c, a[i], a[j], Vector3.up); s.Tri(a[i], b[i], b[j], Vector3.up); s.Tri(a[i], b[j], a[j], Vector3.up); }
            float[] zs = { PoolZ + PoolR * 0.72f, -4f, 3f, 6.5f }, ys = { PoolY - 3f, PoolY - 2.4f, PoolY - 2.6f, PoolY - 6f }; for (int k = 0; k + 1 < zs.Length; k++) { float h = LipHalf - 0.5f; int p = V(-h, zs[k], ys[k], 2.4f), q = V(h, zs[k], ys[k], 2.4f), r = V(h, zs[k + 1], ys[k + 1], 2.4f), u = V(-h, zs[k + 1], ys[k + 1], 2.4f); var f = Vector3.up + N3 * 0.5f; s.Tri(p, q, r, f); s.Tri(p, r, u, f); } return s;
        }
        /// <summary>透明の面（海のシェーダーの _FALL の使い方。uv の x が種類：3 水たまりの面、4 落ちる水〔うしろ〕、4.25 落ちる水〔手前〕、5 濡れた岩、6 しぶき、7 水けむり）。</summary>
        static Sh Water(out float length)
        {
            var s = new Sh(); // 水たまりの面と、落ち口までの面：y＝落ち口の縁までの距離（ドット）
            int V(float x, float z, float y) => s.Add(W(x, z, y), Vector3.up, new Vector4(3f, x, z, 0f)); const int N = 28; int c = V(0f, PoolZ, PoolY); var b = new int[N]; for (int i = 0; i < N; i++) { var q = Ring(i * 6.28319f / N, 1.04f); b[i] = V(q.x, Mathf.Min(q.y, -5f), PoolY); } for (int i = 0; i < N; i++) s.Tri(c, b[i], b[(i + 1) % N], Vector3.up);
            length = 0f; var len = new float[Path.Length]; for (int i = 1; i < Path.Length; i++) len[i] = len[i - 1] + (Path[i] - Path[i - 1]).magnitude; length = len[len.Length - 1];
            foreach (int layer in new[] { 0, 1 })
            {
                const int M = 10; int rows = 0; var id = new List<int[]>(); for (int i = 0; i + 1 < Path.Length; i++) { int n = Mathf.Max(1, Mathf.CeilToInt((len[i + 1] - len[i]) / 14f)); for (int k = 0; k < n + (i + 2 == Path.Length ? 1 : 0); k++) { float t = k / (float)n, at = Mathf.Lerp(len[i], len[i + 1], t); var q = Vector2.Lerp(Path[i], Path[i + 1], t); if (layer == 1) q += new Vector2(Mathf.Min(4.5f, at * 0.12f), at < 20f ? 0.4f : 0f); float h = Half(q.y) * (layer == 0 ? 1.12f : 0.86f); var tan = (Path[i + 1] - Path[i]).normalized; var nn = (N3 * -tan.y + Vector3.up * tan.x).normalized; if (nn.y < 0f && at < 10f) nn = -nn; var r = new int[M + 1]; for (int j = 0; j <= M; j++) { float x = Mathf.Lerp(-h, h, j / (float)M), round = 1f - Mathf.Pow(2f * j / M - 1f, 2f); r[j] = s.Add(W(x, q.x + round * (at > 12f ? 2.2f : 0f), q.y), nn, new Vector4(4f + layer * 0.25f, x, at, h)); } id.Add(r); rows++; } }
                for (int k = 0; k + 1 < rows; k++) for (int j = 0; j < M; j++) { var f = N3 + Vector3.up * 0.4f; s.Tri(id[k][j], id[k][j + 1], id[k + 1][j + 1], f); s.Tri(id[k][j], id[k + 1][j + 1], id[k + 1][j], f); }
            }
            return s;
        }
        /// <summary>濡れた岩：滝の崖の面（中の段の崖の形）の写しを、0.25ドット外に。暗い色を重ねる。</summary>
        static void Wet(Sh s, IEnumerable<MeshFilter> cliff)
        {
            foreach (var f in cliff) { var m = f.sharedMesh; var v = m.vertices; var t = m.triangles; var mx = f.transform.localToWorldMatrix; for (int i = 0; i < t.Length; i += 3) { Vector3 a = mx.MultiplyPoint3x4(v[t[i]]), b = mx.MultiplyPoint3x4(v[t[i + 1]]), c = mx.MultiplyPoint3x4(v[t[i + 2]]), mid = (a + b + c) / 3f; var q = Local(CapeSea.Plan(mid)); if (Mathf.Abs(q.x) > 78f || q.y < -14f || q.y > 34f || mid.y > (P.Mid + 9f) * D || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < 0f) continue; var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-14f) continue; n = n.normalized; if (n.y > 0.8f && mid.y > (P.Mid - 6f) * D) continue; int V(Vector3 p) { var l = Local(CapeSea.Plan(p)); return s.Add(p + n * (0.25f * D), n, new Vector4(5f, l.x, p.y / D, 0f)); } int x = V(a), y = V(b), z = V(c); s.t.Add(x); s.t.Add(y); s.t.Add(z); } }
        }
        /// <summary>しぶきの粒（1粒＝四角1枚。場所と動きは、シェーダーが時刻から計算する）。y＝番号、zw＝四角の角。水けむり：滝つぼの上の、立てた板 1枚。</summary>
        public const int Drops = 36, LedgeDrops = 9;
        static void Spray(Sh s, bool board = true)
        {
            void Drop(int no, Vector3 at, float power) { int a = s.Add(at, N3, new Vector4(6f + power * 0.5f, no, -0.5f, -0.5f)), b = s.Add(at, N3, new Vector4(6f + power * 0.5f, no, 0.5f, -0.5f)), c = s.Add(at, N3, new Vector4(6f + power * 0.5f, no, 0.5f, 0.5f)), d = s.Add(at, N3, new Vector4(6f + power * 0.5f, no, -0.5f, 0.5f)); s.t.AddRange(new[] { a, c, b, a, d, c }); }
            float land = Ver == 2 ? LandZ2 : LandZ; var g = new System.Random(30); for (int i = 0; i < Drops; i++) Drop(i, W(((float)g.NextDouble() * 2f - 1f) * 23f, land + ((float)g.NextDouble() - 0.35f) * 12f, 1f), 1f); for (int i = 0; i < LedgeDrops; i++) { var l = Ledges[i % 2]; Drop(100 + i, W(l.x + ((float)g.NextDouble() * 2f - 1f) * l.z * 0.8f, Ver == 2 ? 26f : 23f, l.y + 1f), 0.45f); } if (!board) return;
            const float w = 38f, h = 44f; int p = s.Add(W(-w, LandZ + 15f, -1f), N3, new Vector4(7f, -w, 0f, 0f)), q = s.Add(W(w, LandZ + 15f, -1f), N3, new Vector4(7f, w, 0f, 0f)), r = s.Add(W(w, LandZ + 15f, h), N3, new Vector4(7f, w, h, 0f)), u = s.Add(W(-w, LandZ + 15f, h), N3, new Vector4(7f, -w, h, 0f)); s.Tri(p, q, r, N3); s.Tri(p, r, u, N3);
        }

        // ================= 岩 =================
        /// <summary>岩1つ：滝の座標の場所（x、z）、足もとの高さ、左右・奥行きの半分の幅と高さ（ドット）、向き、かたまりの数、下も閉じるか（崖の出っぱり）。</summary>
        struct R { public float x, z, y, w, d, h, turn; public int n; public bool hang; }
        static IEnumerable<R> Rocks()
        {
            // 落ち口の両わき、水たまりのまわり（落ち口は、あける）
            yield return new R { x = -21f, z = -1f, y = P.Mid - 5f, w = 9.5f, d = 11f, h = 19f, turn = 8f, n = 3 }; yield return new R { x = 21.5f, z = -2f, y = P.Mid - 5f, w = 10.5f, d = 11.5f, h = 16f, turn = -14f, n = 3 };
            float[] a = { -8f, 22f, 47f, 73f, 98f, 124f, 151f, 180f, 207f }, w = { 9f, 11.5f, 8.5f, 11f, 8f, 12f, 9f, 10.5f, 8.5f }, h = { 12f, 16f, 11f, 15f, 11f, 18f, 12f, 15f, 11f }; for (int i = 0; i < a.Length; i++) { float t = -a[i] * Mathf.Deg2Rad; var q = Ring(t, 1.20f); yield return new R { x = q.x, z = q.y, y = P.Mid - 1f, w = w[i], d = w[i] * 0.82f, h = h[i], turn = a[i] * 2.3f, n = w[i] > 10f ? 3 : 2 }; }
            foreach (var l in Ledges) yield return new R { x = l.x, z = 6f, y = l.y - 11f, w = l.z, d = 16.5f, h = 11f, turn = l.x * 0.8f, n = 3, hang = true };
        }
        static string BuildRocks(Func<string, Transform> root)
        {
            var list = Rocks().ToArray(); var parts = new List<CapeSheet>(); for (int i = 0; i < list.Length; i++) { var r = list[i]; var q = Q(r.x, r.z); parts.Add(CapeRocks.Stone(new CapeRocks.Rock { r = q.x, f = q.y, w = r.w / Per, d = r.d / Per, h = r.h / Per, turn = r.turn, n = r.n }, 300 + i, $"{RockName} {i + 1:00}")); }
            var ink = new CapeInk(CapeRelief.Seed + 30, new CapeCarveRule()); ink.Bake(parts); var mat = CapeRocks.Paint(ink, "Cape1/cape_relief_fall.png", "Cape1/M_Cape_ReliefFall"); var b = new PixelMeshBuilder(1); int tri = 0; for (int i = 0; i < parts.Count; i++) foreach (var t in parts[i].tris)
            {
                float up = list[i].y; Vector3 Up(Vector3 p) => CapeLine.World(p + Vector3.up * up); Vector3 Dn(Vector3 p) => CapeLine.World(new Vector3(p.x, CapeRocks.Low - (p.y - CapeRocks.Low) * 0.9f + up, p.z)); Vector3 M(Vector3 n) { var q = CapeLine.WorldDir(n); return new Vector3(q.x, -q.y, q.z); } b.AddTriangle(0, Up(t.a), Up(t.b), Up(t.c), ink.Uv(t.chart, t.ua), ink.Uv(t.chart, t.ub), ink.Uv(t.chart, t.uc), CapeLine.WorldDir(t.na), CapeLine.WorldDir(t.nb), CapeLine.WorldDir(t.nc), CapeLine.WorldDir(t.n)); tri++;
                if (list[i].hang) { b.AddTriangle(0, Dn(t.a), Dn(t.c), Dn(t.b), ink.Uv(t.chart, t.ua), ink.Uv(t.chart, t.uc), ink.Uv(t.chart, t.ub), M(t.na), M(t.nc), M(t.nb), M(t.n)); tri++; }
            }
            // 「崖」の中に置く：歩ける所の表は、「崖」の岩から計算するので、人は水たまりに入れなくなる
            var g = new GameObject(RockName); g.transform.SetParent(root("崖"), false); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/{RockName}_Mesh.asset"); var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On; return $"滝の岩 {parts.Count}個、三角形 {tri}、絵 2048×{ink.height}";
        }

        // ================= 草木（表の「滝・」の行） =================
        public static bool Own(string row) => row.StartsWith("滝・");
        internal static List<CapePlants.Row> Plan()
        {
            var g = new System.Random(2026); float R(float x, float y) => x + (float)g.NextDouble() * (y - x); var o = new List<CapePlants.Row>(); int seed = 96000; float Deg(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; void Add(string kind, string name, float x, float z, float y, Vector2 dir, float b, float c, float d) { var q = Q(x, z); o.Add(new CapePlants.Row { kind = kind, name = "滝・" + name, r = q.x, f = q.y, y = y, a = Deg(T2 * dir.x + N2 * dir.y), b = b, c = c, d = d, seed = ++seed }); }
            // 水たまりのまわり：岩の外に、草・しだ・花。手前（海の側）は、落ち口の両わきだけ
            string[] ring = { "しだ", "花2", "草", "白い花", "草", "花", "しだ", "草", "花2", "草", "しだ", "白い花", "花" }; for (int i = 0; i < ring.Length; i++) { float a = Mathf.Lerp(-22f, 202f, i / (ring.Length - 1f)) * -Mathf.Deg2Rad; var q = Ring(a, R(1.46f, 1.62f)); Add("棚の株", ring[i], q.x, Mathf.Min(q.y, -8f), P.Mid, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), R(0.35f, 0.95f), g.Next(4), g.Next(2)); }
            // 落ち口の両わきから、崖へ垂れる草
            foreach (float x in new[] { -36f, -29f, 30f, 37f }) Add("棚の垂れる草", "縁", x, 5.5f, P.Mid - 1f, new Vector2(0f, 1f), R(8f, 12f), 0f, 0f);
            // 崖の面、濡れた帯の外がわ：岩の段に、しだと草
            foreach (var (x, y, k) in new[] { (-33f, 158f, "しだ"), (-37f, 118f, "草ひと株"), (-34f, 74f, "しだ"), (-40f, 38f, "草ひと株"), (33f, 146f, "草ひと株"), (36f, 104f, "しだ"), (40f, 62f, "草ひと株"), (38f, 30f, "しだ") }) Add("棚の株", k, x, 6f, y, new Vector2(Mathf.Sign(x) * 0.25f, 1f), R(0.3f, 0.9f), g.Next(4), g.Next(2)); return o;
        }

        // ================= 組み立て =================
        internal static Material Mat(string name, Material from, bool top)
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/Cape1/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, p); } m.shader = from.shader; CapeSea.Defaults(m); m.CopyPropertiesFromMaterial(from); if (top) { m.EnableKeyword("_FALL"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = from.renderQueue + 2; m.SetFloat("_Off", 0f); m.SetVector("_FallT", new Vector4(T3.x, T3.z, N3.x, N3.z)); m.SetVector("_FallO", new Vector4(W(0, 0, 0).x, W(0, 0, 0).z, LipHalf, PoolY)); m.SetVector("_FallR0", new Vector4(Ledges[0].x, PoolY - Ledges[0].y, Ledges[0].z, 0)); m.SetVector("_FallR1", new Vector4(Ledges[1].x, PoolY - Ledges[1].y, Ledges[1].z, 0)); } EditorUtility.SetDirty(m); return m;
        }
        /// <summary>試し用：開いているシーン（再生中でもよい）の滝を、作り直す（海も作り直す）。</summary>
        public static string Try() { Transform Root(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } void Kill(Transform t) { if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject); } Kill(Root(Group)); Kill(Root(CapeStream.Group)); foreach (var n in new[] { RockName, CapeStream.RockName }) Kill(Root("崖").Find(n)); foreach (var n in new[] { "滝の草木", "沢の草木", "沢の岩の苔" + CapePlants.GroundName }) Kill(Root("草と花").Find(n)); string log = CapeSea.Try(); return log + "\n" + Put(Root, (_, __) => { }); }
        /// <summary>滝を、開いているシーンに置く。崖・岩・草木を置いたあと、海を作ったあとに呼ぶ。</summary>
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            if (Ver == 2) return CapeStream.Put(root, count); string log = BuildRocks(root); var home = root(Group); GameObject Add(string name, Mesh m, Material mat, bool shadow) { var g = new GameObject(name); g.transform.SetParent(home, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            var floor = Floor(); Add("滝の口の水たまりの底", floor.Save("滝の口の水たまりの底"), CapeSea.Mat("M_Cape_SeaBed"), false); var mat = Mat("M_Cape_SeaFall", CapeSea.Mat("M_Cape_SeaTop"), true);
            var wet = new Sh(); Wet(wet, root("崖").GetComponentsInChildren<MeshFilter>().Where(f => f.name == "中の段の崖")); var w = Add("滝の濡れた岩", wet.Save("滝の濡れた岩"), mat, false); w.GetComponent<MeshRenderer>().sortingOrder = -1; var water = Water(out float len); Add("滝の水", water.Save("滝の水"), mat, false); var sp = new Sh(); Spray(sp); var spray = Add("滝のしぶきと水けむり", sp.Save("滝のしぶきと水けむり"), mat, false); spray.GetComponent<MeshRenderer>().sortingOrder = 1; { var m = spray.GetComponent<MeshFilter>().sharedMesh; var b = m.bounds; b.Expand(new Vector3(0.6f, 0.8f, 0.6f)); m.bounds = b; }
            log += CapePlants.PutExtra(root, "滝の草木", Own, Plan, root("崖").GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh), count); var fall = home.gameObject.AddComponent<CapeFallSwitch>(); fall.land = new Vector2(P.W(Land).x, P.W(Land).z); fall.along = new Vector2(T3.x, T3.z); count("滝の岩", Rocks().Count());
            return log + $"\n滝：落ちる水の線の長さ {len:F0}ドット（高さ {PoolY / Per:F2}P）、幅 上 {Half(PoolY) * 2f / Per:F2}・中 {Half(PoolY * 0.5f) * 2f / Per:F2}・下 {Half(0f) * 2f / Per:F2}P、三角形 水 {water.t.Count / 3}・底 {floor.t.Count / 3}・濡れた岩 {wet.t.Count / 3}・しぶきと水けむり {sp.t.Count / 3}";
        }
    }
}
