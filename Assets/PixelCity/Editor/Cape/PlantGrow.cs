using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し6 草木を、育つ過程の計算で作る）：草木の絵（Art/Textures/Cape_T6/tree_clump_cape_t6.png。512×256ドット）の、1つ1つの場所。
    /// 絵は、Codex の原案から（Pipeline/phase4_t6/make_textures.py）。どれも、この縮尺のドット数で描いてある（縮めない・伸ばさない）。
    /// </summary>
    public sealed class PlantSheet
    {
        public const int W = 512, H = 256; readonly Color32[] px;
        /// <summary>絵1つ：中身を囲む四角（左上から、ドット）と、付け根の場所（草は、左の端からの横。針葉樹の枝は、上の端からの縦）。</summary>
        public struct Pic { public float x, y, w, h, root; }
        public readonly Pic[] leaf, blossom, bough, fan, spire, twig, grassS, grassM, grassL, flower, vine, vineLeaf, vinePink, vineWhite;
        public PlantSheet(string png)
        {
            var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(png)); px = t.GetPixels32(); UnityEngine.Object.DestroyImmediate(t);
            Pic[] Row(int n, int from, int y, int w, bool side = false) => Enumerable.Range(from, n).Select(i => Cell(i * w, y, w, 32, side)).ToArray();
            leaf = Row(16, 0, 0, 32); blossom = Row(16, 0, 32, 32); bough = Row(8, 0, 64, 32, true); fan = Row(4, 8, 64, 32); spire = Row(2, 12, 64, 32); twig = Row(2, 14, 64, 32, true);
            grassS = Row(8, 0, 96, 16); grassM = Row(8, 8, 96, 16); grassL = Row(8, 16, 96, 16); flower = Row(8, 24, 96, 16); vine = Enumerable.Range(0, 4).Select(i => Cell(i * 32, 128, 32, 96, false)).ToArray(); vineLeaf = Row(2, 0, 224, 16); vinePink = Row(3, 2, 224, 16); vineWhite = Row(3, 5, 224, 16);
        }
        bool On(int x, int y) => px[(H - 1 - y) * W + x].a > 127;
        Pic Cell(int X, int Y, int w, int h, bool side)
        {
            int x0 = w, x1 = -1, y0 = h, y1 = -1; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (On(X + x, Y + y)) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            float s = 0, n = 0; if (side) { for (int y = y0; y <= y1; y++) for (int x = x0; x < x0 + 2; x++) if (On(X + x, Y + y)) { s += y - y0 + 0.5f; n++; } } else for (int x = x0; x <= x1; x++) if (On(X + x, Y + y1)) { s += x - x0 + 0.5f; n++; }
            return new Pic { x = X + x0, y = Y + y0, w = x1 - x0 + 1, h = y1 - y0 + 1, root = s / n };
        }
    }

    /// <summary>草木1つの形。場所は、根元から数えたドット。頂点の値は、シェーダー PlantGrow.shader の注を見る。</summary>
    public sealed class PlantMesh
    {
        const float D = BuildingRules.Dot;
        /// <summary>風：木全体のしなり・枝の揺れ・葉の揺れ（ドット）、位相、枝の付け根、遅れ（秒）。</summary>
        public struct Wind { public float tree, limb, leaf, phase, delay; public Vector3 at; }
        readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<Vector4> uv = new List<Vector4>(), w = new List<Vector4>(), l = new List<Vector4>(), a = new List<Vector4>(); readonly List<int> t = new List<int>();
        public int Triangles => t.Count / 3; public int Vertices => p.Count;
        // 数えた物
        public int thick, thin, clumps; public float height; public string name;

        int V(Vector3 pos, Vector3 nor, Color tint, float sky, float px, float py, float ox, float oy, Wind g, Vector3 ax, float kind)
        {
            byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); p.Add(pos * D); n.Add(nor); c.Add(new Color32(B(tint.r * 0.5f), B(tint.g * 0.5f), B(tint.b * 0.5f), B(sky)));
            uv.Add(new Vector4(px / PlantSheet.W, 1f - py / PlantSheet.H, ox * D, oy * D)); w.Add(new Vector4(g.tree, g.limb, g.leaf, g.phase)); l.Add(new Vector4(g.at.x * D, g.at.y * D, g.at.z * D, g.delay)); a.Add(new Vector4(ax.x, ax.y, ax.z, kind)); return p.Count - 1;
        }
        void T(int i, int j, int k) { t.Add(i); t.Add(j); t.Add(k); }

        /// <summary>カメラを向く板。kind 1（全方向。push ドットだけ、まん中を手前へふくらませる）、2（縦の軸だけ）、5（枝 dir が、こちらかむこうを向くときだけ）。</summary>
        public void Card(PlantSheet.Pic s, Vector3 at, Vector3 nor, Color tint, float sky, Wind g, int kind, bool mirror, float push = 0f, bool bottom = false, Vector3 dir = default)
        {
            float x0 = bottom ? -s.root : -s.w * 0.5f, x1 = x0 + s.w, y0 = bottom ? 0f : -s.h * 0.5f, y1 = y0 + s.h, u0 = s.x, u1 = s.x + s.w; if (mirror) { (x0, x1) = (-x1, -x0); (u0, u1) = (u1, u0); }
            int i = V(at, nor, tint, sky, u0, s.y + s.h, x0, y0, g, dir, kind); V(at, nor, tint, sky, u0, s.y, x0, y1, g, dir, kind); V(at, nor, tint, sky, u1, s.y, x1, y1, g, dir, kind); V(at, nor, tint, sky, u1, s.y + s.h, x1, y0, g, dir, kind);
            if (push <= 0f) { T(i, i + 1, i + 2); T(i, i + 2, i + 3); return; } int m = V(at, nor, tint, sky, s.x + s.w * 0.5f, s.y + s.h * 0.5f, (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, g, new Vector3(push * D, 0, 0), kind); for (int k = 0; k < 4; k++) T(m, i + k, i + (k + 1) % 4);
        }
        /// <summary>草1株。bend：先の倒れる量（ドット。風が 1 のとき）。</summary>
        public void Tuft(PlantSheet.Pic s, Vector3 root, Color low, Color high, float sky, float bend, float phase, bool mirror)
        {
            float x0 = -s.root, x1 = x0 + s.w, u0 = s.x, u1 = s.x + s.w; if (mirror) { (x0, x1) = (-x1, -x0); (u0, u1) = (u1, u0); } Wind g = new Wind { phase = phase, at = new Vector3(s.h, 0, 0) }, h = g; h.tree = bend;
            int i = V(root, Vector3.up, low, sky * 0.72f, u0, s.y + s.h, x0, 0, g, default, 6); V(root, Vector3.up, high, sky, u0, s.y, x0, s.h, h, default, 6); V(root, Vector3.up, high, sky, u1, s.y, x1, s.h, h, default, 6); V(root, Vector3.up, low, sky * 0.72f, u1, s.y + s.h, x1, 0, g, default, 6); T(i, i + 1, i + 2); T(i, i + 2, i + 3);
        }
        /// <summary>軸に沿う板。how 0＝枝（絵の横が、軸。上下を保つ）、1＝つる（絵の縦が、軸。上から下へ）、2＝垂れる草（絵の下の端が、付け根）。from：絵の、軸に沿った始まり（ドット）。</summary>
        public void Strip(PlantSheet.Pic s, IList<Vector3> q, float from, int how, Func<int, (Vector3 n, Color tint, float sky, Wind g)> at, bool mirror = false)
        {
            float run = from; int first = p.Count; for (int i = 0; i < q.Count; i++)
            {
                if (i > 0) run += (q[i] - q[i - 1]).magnitude; var ax = (q[Mathf.Min(i + 1, q.Count - 1)] - q[Mathf.Max(i - 1, 0)]).normalized; var (nn, col, sky, g) = at(i);
                if (how == 0) { float x = s.x + Mathf.Min(run, s.w); V(q[i], nn, col, sky, x, s.y, s.root, 0, g, ax, 4); V(q[i], nn, col, sky, x, s.y + s.h, s.root - s.h, 0, g, ax, 4); }
                else { float y = how == 1 ? s.y + Mathf.Min(run, s.h) : s.y + s.h - Mathf.Min(run, s.h), o0 = how == 1 ? -s.w * 0.5f : -s.root, o1 = o0 + s.w, u0 = s.x, u1 = s.x + s.w; if (mirror) (u0, u1) = (u1, u0); V(q[i], nn, col, sky, u0, y, o0, 0, g, ax, 3); V(q[i], nn, col, sky, u1, y, o1, 0, g, ax, 3); }
                if (i > 0) { int k = first + i * 2; T(k - 2, k - 1, k + 1); T(k - 2, k + 1, k); }
            }
        }
        /// <summary>幹・枝：点をつないだ、細い柱。樹皮の絵を、ドットのまま巻く（bark：0 広葉樹、1 花の咲く木、2 針葉樹）。</summary>
        public void Tube(IList<Vector3> q, IList<float> r, int sides, int bark, Func<int, (float sky, Wind g)> at, Color tint, System.Random rng)
        {
            float round = Mathf.Min(120f, 2f * Mathf.PI * r.Max()), u0 = 128 + bark * 128 + 1 + (float)rng.NextDouble() * (125f - round), run = (float)rng.NextDouble() * 60f; Vector3 side = Vector3.zero; int first = p.Count;
            for (int i = 0; i < q.Count; i++)
            {
                if (i > 0) run += (q[i] - q[i - 1]).magnitude; var ax = (q[Mathf.Min(i + 1, q.Count - 1)] - q[Mathf.Max(i - 1, 0)]).normalized; side = i == 0 ? Vector3.Cross(ax, Mathf.Abs(ax.x) < 0.8f ? Vector3.right : Vector3.forward).normalized : (side - ax * Vector3.Dot(side, ax)).normalized; var other = Vector3.Cross(ax, side); var (sky, g) = at(i);
                for (int k = 0; k <= sides; k++) { float an = 2f * Mathf.PI * k / sides; var o = side * Mathf.Cos(an) + other * Mathf.Sin(an); V(q[i] + o * r[i], o, tint, sky, u0 + round * k / sides, 128f + Mathf.PingPong(run, 126f) + 1f, 0, 0, g, default, 0); }
                if (i > 0) for (int k = 0; k < sides; k++) { int m = first + (i - 1) * (sides + 1) + k, u = m + sides + 1; T(m, u, m + 1); T(m + 1, u, u + 1); }
            }
        }
        public void WriteTo(Mesh m)
        {
            m.Clear(); m.indexFormat = p.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.SetVertices(p); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, w); m.SetUVs(2, l); m.SetUVs(3, a); m.SetTriangles(t, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(48f * D); m.bounds = b;
        }
        public Mesh Save(string path) { var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh(); m.name = Path.GetFileNameWithoutExtension(path); WriteTo(m); if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m; }
    }

    /// <summary>木の種類ごとの、育ち方の数字（ドット、度）。</summary>
    public sealed class TreeRule
    {
        public string name; public int bark; public float height = 100, wide = 50, deep = 44, low = 30; /* 葉の広がり：横・奥の半径、下の端 */ public float fork = 28; /* 幹が分かれる高さ */ public int limbs = 3; public float spread = 42; /* 主な枝の開き */
        public int lobes = 6, crown = 3; public float lobe = 20; public int light = 260; public float reach = 36, take = 9, up = 0.22f, sag = 0f, trunk = 5.5f, gap = 11f; public bool blossom, shrub; public float swayTree = 3.4f, swayLimb = 3.2f;
        public Color dark = new Color(0.56f, 0.70f, 0.72f), bright = new Color(1.02f, 1.04f, 0.84f), wood = Color.white;
        public static TreeRule Broad(float h = 100) => new TreeRule { name = "広葉樹", height = h, wide = 0.47f * h, deep = 0.43f * h, low = 0.39f * h, fork = 0.28f * h, limbs = 3, spread = 40, lobes = 9, lobe = 0.185f * h, light = 380, trunk = 6.0f, gap = 10.6f, swayTree = 3.4f, swayLimb = 3.2f };
        public static TreeRule Blossom(float h = 88) => new TreeRule { name = "花の咲く木", bark = 1, height = h, wide = 0.60f * h, deep = 0.54f * h, low = 0.40f * h, fork = 0.14f * h, limbs = 4, spread = 48, lobes = 9, lobe = 0.18f * h, light = 340, up = 0.14f, sag = 3.5f, trunk = 5.4f, gap = 13.4f, blossom = true, swayTree = 2.6f, swayLimb = 3.6f, dark = new Color(0.82f, 0.76f, 0.84f), bright = new Color(1.08f, 1.06f, 1.02f) };
        public static TreeRule Shrub(float h = 25) => new TreeRule { name = "低木", height = h, wide = 0.68f * h, deep = 0.62f * h, low = 0.12f * h, fork = 0f, limbs = 6, spread = 46, lobes = 5, lobe = 0.32f * h, light = 90, reach = 26, take = 6, trunk = 1.6f, gap = 7.5f, shrub = true, swayTree = 1.0f, swayLimb = 1.6f };
    }

    /// <summary>木を育てる計算。同じ種なら、同じ木。</summary>
    public static class PlantGrow
    {
        /// <summary>風下の向き（PixelWind の 20°）。木は、風下へ、わずかに傾く。</summary>
        static readonly Vector3 Lee = new Vector3(Mathf.Cos(20f * Mathf.Deg2Rad), 0, Mathf.Sin(20f * Mathf.Deg2Rad)); const float Step = 4f;
        public sealed class Node { public Vector3 p; public int up, limb; public float run, r; public int kids; }
        static Vector3 Aim(float az, float tilt) { float a = az * Mathf.Deg2Rad, b = tilt * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)); }

        /// <summary>① 骨組み：幹と主な枝を立て、葉が広がる所に「光の点」をまき、枝先が、いちばん近い光へ、少しずつ伸びる。着いた光は消える（先に着いた枝が、その場所を取る）。</summary>
        public static List<Node> Skeleton(TreeRule k, System.Random g, out Vector3 centre, List<Vector3> lights = null /* 作り方の図のために、光の点を受け取るとき */)
        {
            float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var o = new List<Node> { new Node { up = -1, limb = -1 } }; var d = Vector3.up; float a0 = R(0, 360);
            int Add(Vector3 p, int up, int limb) { o.Add(new Node { p = p, up = up, limb = limb, run = limb < 0 ? 0f : (o[up].limb < 0 ? 0f : o[up].run) + (p - o[up].p).magnitude }); o[up].kids++; return o.Count - 1; }
            int n = Mathf.RoundToInt(k.fork / Step), at = 0; for (int i = 0; i < n; i++) { d = (d + new Vector3(R(-0.16f, 0.16f), 0.12f, R(-0.16f, 0.16f))).normalized; at = Add(o[at].p + d * Step, at, -1); }
            for (int l = 0; l < k.limbs; l++) { var v = Aim(a0 + 360f / k.limbs * l + R(-24, 24), k.spread * R(0.72f, 1.18f)); int q = Mathf.Max(0, at - (k.shrub ? 0 : l % 3)); var s = k.shrub ? new Vector3(v.x, 0, v.z) * 2.5f : Vector3.zero; for (int i = 0; i < (k.shrub ? 2 : 4); i++) { v = (v + Vector3.up * k.up * 0.5f + new Vector3(R(-0.14f, 0.14f), 0, R(-0.14f, 0.14f))).normalized; q = Add(o[q].p + s + v * Step, q, l); s = Vector3.zero; } }
            // 光の点：葉が広がる所（丸いかたまりを、いくつか重ねた形）の中
            float mid = (k.low + k.height) * 0.5f, half = (k.height - k.low) * 0.5f; var c = centre = new Vector3(o[at].p.x * 0.6f, mid, o[at].p.z * 0.6f); var balls = new List<Vector3> { c + Vector3.up * (half - k.lobe) }; { int hi = k.shrub ? 1 : k.crown, lo = k.lobes - 1 - hi; for (int i = 0; i < hi + lo; i++) { bool u = i < hi; float an = (a0 + (u ? 360f / hi * i : 40f + 360f / lo * (i - hi)) + R(-16, 16)) * Mathf.Deg2Rad, y = u ? R(0.28f, 0.52f) : R(-0.75f, -0.05f), w = u ? 0.58f : 1f; balls.Add(c + new Vector3(Mathf.Cos(an) * (k.wide - k.lobe) * w, y * (half - k.lobe * 0.6f), Mathf.Sin(an) * (k.deep - k.lobe) * w)); } }
            var light = new List<Vector3>(); while (light.Count < k.light) { var b = balls[g.Next(balls.Count)]; Vector3 v; do v = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); while (v.sqrMagnitude > 1f || v.sqrMagnitude < 0.12f); light.Add(b + v * k.lobe); } lights?.AddRange(light);
            for (int it = 0; it < 70 && light.Count > 0; it++)
            {
                var pull = new SortedDictionary<int, Vector3>(); foreach (var q in light) { int best = -1; float bd = k.reach * k.reach; for (int i = 1; i < o.Count; i++) { if (o[i].limb < 0) continue; float e = (o[i].p - q).sqrMagnitude; if (e < bd) { bd = e; best = i; } } if (best >= 0) pull[best] = (pull.TryGetValue(best, out var v) ? v : Vector3.zero) + (q - o[best].p).normalized; }
                int before = o.Count; foreach (var kv in pull) { var v = (kv.Value.normalized + Vector3.up * k.up + Lee * 0.05f + new Vector3(R(-0.12f, 0.12f), 0, R(-0.12f, 0.12f))).normalized; var q = o[kv.Key].p + v * Step; if (o.Any(e => (e.p - q).sqrMagnitude < 5f)) continue; Add(q, kv.Key, o[kv.Key].limb); } if (o.Count == before) break;
                light.RemoveAll(q => { for (int i = before; i < o.Count; i++) if ((o[i].p - q).sqrMagnitude < k.take * k.take) return true; return false; });
            }
            // 重さで先が下がり、風下へわずかに傾く
            var far = new float[k.limbs]; foreach (var q in o) if (q.limb >= 0) far[q.limb] = Mathf.Max(far[q.limb], q.run); foreach (var q in o) { float h = Mathf.Clamp01(q.p.y / k.height); if (q.limb >= 0) { float s = q.run / far[q.limb]; q.p.y -= k.sag * s * s; } q.p += Lee * (0.055f * k.height * h * h); }
            // ② 太さ：先の枝の太さを集めた分だけ、元が太い
            const float E = 2.3f; var sum = new float[o.Count]; for (int i = o.Count - 1; i > 0; i--) { o[i].r = o[i].kids == 0 ? 1f : Mathf.Pow(sum[i], 1f / E); sum[o[i].up] += Mathf.Pow(o[i].r, E); } o[0].r = Mathf.Pow(sum[0], 1f / E); float z = k.trunk / o[0].r; foreach (var q in o) q.r *= z; return o;
        }

        /// <summary>空の見える割合：かたまりごとに、上と横へ 40本の線を出し、ほかのかたまり（玉）に当たらずに抜ける割合。</summary>
        public static float[] Sky(IList<Vector3> c, float r)
        {
            var dir = Enumerable.Range(0, 40).Select(i => { float y = 1f - 1.25f * (i + 0.5f) / 40f, a = i * 2.39996f, s = Mathf.Sqrt(1 - y * y); return new Vector3(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s); }).ToArray(); var o = new float[c.Count];
            for (int i = 0; i < c.Count; i++) { int open = 0; foreach (var d in dir) { bool hit = false; for (int j = 0; j < c.Count && !hit; j++) { if (j == i) continue; var v = c[j] - c[i]; float s = Vector3.Dot(v, d); if (s > 3f && (v - d * s).sqrMagnitude < r * r) hit = true; } if (!hit) open++; } o[i] = open / (float)dir.Length; } return o;
        }

        public static PlantMesh Tree(PlantSheet s, TreeRule k, int seed)
        {
            var g = new System.Random(seed); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var o = Skeleton(k, g, out var c); var m = new PlantMesh { name = k.name, height = k.height }; var far = new float[k.limbs]; var foot = new Vector3[k.limbs]; foreach (var q in o) if (q.limb >= 0) { if (far[q.limb] == 0) foot[q.limb] = o[q.up].p; far[q.limb] = Mathf.Max(far[q.limb], q.run); }
            var phase = o.Select(_ => R(0, 1)).ToArray(); PlantMesh.Wind Wind(int i, float leaf) { var q = o[i]; float h = Mathf.Clamp01(q.p.y / k.height); return new PlantMesh.Wind { tree = k.swayTree * Mathf.Pow(h, 1.7f), limb = q.limb < 0 ? 0f : k.swayLimb * Mathf.Pow(q.run / far[q.limb], 1.4f), leaf = leaf, phase = phase[i], at = q.limb < 0 ? Vector3.zero : foot[q.limb], delay = q.limb < 0 ? 0f : 0.10f + 0.13f * q.limb }; }
            // ③ 葉・花のかたまり：枝先から順に、間を gap あけて付ける
            var spot = new List<(int i, Vector3 p)>(); foreach (int i in Enumerable.Range(1, o.Count - 1).Where(i => o[i].limb >= 0 && (o[i].kids == 0 || o[i].run > 0.42f * far[o[i].limb])).OrderBy(i => o[i].kids).ThenByDescending(i => o[i].run / far[o[i].limb] + phase[i] * 0.3f)) { var v = o[i].p - c; v = new Vector3(v.x / k.wide, v.y / k.height, v.z / k.deep).normalized; var q = o[i].p + v * R(1f, 4f) + Vector3.up * R(0f, 3f); if (!k.shrub && q.y < k.low * 0.86f) continue; if (spot.All(e => (e.p - q).sqrMagnitude > k.gap * k.gap)) spot.Add((i, q)); }
            var sky = Sky(spot.Select(e => e.p).ToList(), k.shrub ? 5.5f : 8f); float y0 = spot.Min(e => e.p.y), y1 = spot.Max(e => e.p.y); var set = k.blossom ? s.blossom : s.leaf; int last = -1; for (int j = 0; j < spot.Count; j++)
            {
                var (i, q) = spot[j]; float h = (q.y - y0) / Mathf.Max(1f, y1 - y0), b = Mathf.Clamp01(sky[j] * 0.85f + h * 0.35f - 0.18f + R(-0.1f, 0.1f)); var n = q - c; n = (new Vector3(n.x / k.wide, 0.8f * n.y / Mathf.Max(8f, k.height - k.low), n.z / k.deep) + Vector3.up * 0.35f).normalized;
                int pic; do pic = k.shrub ? new[] { 8, 14, 11, 13, 0, 3 }[g.Next(6)] : k.blossom ? (o[i].kids == 0 && R(0, 1) < 0.24f ? 12 + g.Next(4) : g.Next(12)) : g.Next(16); while (pic == last); last = pic; var hue = new Color(R(0.95f, 1.05f), R(0.97f, 1.03f), R(0.93f, 1.05f)); m.Card(set[pic], q, n, Color.Lerp(k.dark, k.bright, b) * hue, Mathf.Lerp(0.42f, 1f, sky[j]), Wind(i, 0.5f), 1, g.Next(2) == 0, 4.5f); m.clumps++;
            }
            // ④ 幹と枝の形
            var kids = o.Select(_ => new List<int>()).ToArray(); for (int i = 1; i < o.Count; i++) kids[o[i].up].Add(i); var dim = new float[o.Count]; for (int i = 0; i < o.Count; i++) dim[i] = 0.5f; { var near = spot.Select(e => e.p).ToList(); for (int i = 0; i < o.Count; i++) { int cover = near.Count(e => e.y > o[i].p.y - 2f && (new Vector2(e.x - o[i].p.x, e.z - o[i].p.z)).sqrMagnitude < 144f); dim[i] = Mathf.Clamp(1f - 0.12f * cover, 0.45f, 1f); } }
            for (int i = 1; i < o.Count; i++)
            {
                if (o[i].up != 0 && kids[o[i].up].Count == 1) continue; var ids = new List<int> { o[i].up, i }; int e = i; while (kids[e].Count == 1) { e = kids[e][0]; ids.Add(e); } bool fat = o[i].r >= 1.25f; if (!fat && ids.Count < 3 && kids[e].Count == 0) continue;
                var use = ids.Where((_, j) => j == 0 || j == ids.Count - 1 || j % 2 == 1 && j != ids.Count - 2 || o[ids[j]].limb < 0).ToList(); var rad = use.Select((id, j) => { float r = Mathf.Min(o[id].r, j == 0 ? o[i].r * 1.12f : 99f); r = Mathf.Max(2.05f, r); /* 固定アングルの画面で 3画素より細くしない */ if (kids[id].Count == 0) r *= 0.75f; if (o[id].limb < 0 && !k.shrub) { float y = o[id].p.y; r *= 1f + 0.75f * Mathf.Exp(-y / 4.5f); } return r; }).ToList();
                m.Tube(use.Select(id => o[id].p - (id == 0 ? Vector3.up * 2f : Vector3.zero)).ToList(), rad, rad.Max() > 4f ? 7 : fat ? 5 : 3, k.bark, j => (dim[use[j]], Wind(use[j], 0f)), k.wood, g); if (fat) m.thick++; else m.thin++;
            }
            return m;
        }

        /// <summary>針葉樹：まっすぐな幹に、枝を段にして付ける。下の段ほど長く、先が下がる。枝1本は、横から見た絵（横を向く枝）と、正面から見た絵（こちらを向く枝）。</summary>
        public static PlantMesh Conifer(PlantSheet s, float H, int seed)
        {
            var g = new System.Random(seed); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var m = new PlantMesh { name = "針葉樹", height = H }; float bow = R(-2f, 2f), bowZ = R(-2f, 2f), y0 = H * R(0.265f, 0.295f), sway = 3.2f; Vector3 At(float y) { float h = y / H; return new Vector3(bow * Mathf.Sin(h * 3f), y, bowZ * Mathf.Sin(h * 3f)) + Lee * (0.035f * H * h * h); } float Tree(float y) => sway * Mathf.Pow(Mathf.Clamp01(y / H), 1.8f);
            var tip = new List<(Vector3 a, Vector3 b, Vector3 dir, float len, float t)>(); float y = y0, az = R(0, 360); while (y < H - 19f)
            {
                float t = (y - y0) / (H - y0), L = 0.285f * H * Mathf.Pow(1f - t, 0.82f) + 5f; int n = Mathf.RoundToInt(Mathf.Lerp(7.4f, 5f, t)); az += 137.5f * R(0.8f, 1.2f);
                for (int i = 0; i < n; i++) { float a = az + 360f / n * i + R(-14, 14), len = L * R(0.80f, 1.12f), dip = Mathf.Lerp(-19f, 12f, Mathf.Pow(t, 0.8f)) + R(-6, 6); var d = Aim(a, 90f - dip); var p = At(y + R(-2.5f, 2.5f)); tip.Add((p, p + d * len, d, len, t)); }
                y += Mathf.Lerp(0.108f, 0.064f, t) * H * R(0.88f, 1.12f);
            }
            var sky = Sky(tip.Select(e => Vector3.Lerp(e.a, e.b, 0.72f)).ToList(), 7f); for (int j = 0; j < tip.Count; j++)
            {
                var (a, b, d, len, t) = tip[j]; float v = Mathf.Clamp01(sky[j] * 1.05f + 0.22f * t - 0.12f + R(-0.1f, 0.1f)); var col = Color.Lerp(new Color(0.54f, 0.69f, 0.78f), new Color(0.99f, 1.04f, 0.88f), v) * new Color(R(0.95f, 1.05f), 1f, R(0.94f, 1.05f)); var flat = new Vector3(d.x, 0, d.z).normalized; var n = (flat + Vector3.up * 0.55f).normalized; float ao = Mathf.Lerp(0.45f, 1f, sky[j]), ph = R(0, 1);
                PlantMesh.Wind W(float at) => new PlantMesh.Wind { tree = Tree(Mathf.Lerp(a.y, b.y, at)), limb = 2.8f * (0.35f + 0.65f * len / (0.3f * H)) * Mathf.Pow(at, 1.3f), leaf = 0.25f * at, phase = ph, at = a, delay = 0.1f + 0.35f * ph };
                var pic = len > 17f ? s.bough[g.Next(8)] : s.twig[g.Next(2)]; float use = Mathf.Min(len, pic.w), f0 = 1f - use / len; var q0 = Vector3.Lerp(a, b, f0); var q1 = Vector3.Lerp(q0, b, 0.55f) + Vector3.up * (len * 0.03f); m.Strip(pic, new[] { q0, q1, b }, pic.w - use, 0, i => (n, col, ao, W(i == 0 ? f0 : i == 1 ? Mathf.Lerp(f0, 1f, 0.55f) : 1f)));
                if (len > 13f) { var fp = len > 19f ? s.fan[g.Next(4)] : default; if (len > 19f) m.Card(fp, Vector3.Lerp(a, b, 0.70f) - Vector3.up * 2f, n, col, ao, W(0.7f), 5, g.Next(2) == 0, 0f, false, d); else m.Card(s.leaf.Length > 0 ? s.fan[g.Next(4)] : default, Vector3.Lerp(a, b, 0.45f) - Vector3.up * 1f, n, col, ao, W(0.45f), 5, g.Next(2) == 0, 0f, false, d); }
                m.thin++; m.clumps++;
            }
            { var top = At(H - s.spire[0].h + 1f); m.Card(s.spire[g.Next(2)], top, (Vector3.up + Vector3.zero).normalized, new Color(1.15f, 1.1f, 0.92f), 1f, new PlantMesh.Wind { tree = Tree(H - 10f), phase = R(0, 1) }, 2, g.Next(2) == 0, 0f, true); m.clumps++; }
            var q = new List<Vector3>(); var r = new List<float>(); for (float h = 0; h < H - 16f; h += h < 1f ? 6f : 12f) { q.Add(At(h) - Vector3.up * (h < 1f ? 2f : 0f)); r.Add(Mathf.Max(2.05f, Mathf.Lerp(4.6f, 1.7f, h / H)) * (1f + 0.7f * Mathf.Exp(-h / 5f))); } m.Tube(q, r, 7, 2, i => (q[i].y < y0 ? 0.8f : 0.5f, new PlantMesh.Wind { tree = Tree(q[i].y) }), Color.white, g); m.thick++; return m;
        }
    }
}
