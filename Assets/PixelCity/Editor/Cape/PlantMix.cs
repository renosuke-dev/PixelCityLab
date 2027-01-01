using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し6b 草木の組み合わせ）：組み合わせの草木の絵（Art/Textures/Cape_T6b）の、1つ1つの場所。表（sheet_a.txt・sheet_b.txt）は、Pipeline/phase4_t6b/make_textures.py が書く。
    /// A（細かいドット）と B（この縮尺のドット）で、同じ種類・同じ順番・ほぼ同じ大きさの絵が入っている。
    /// </summary>
    public sealed class MixSheet
    {
        /// <summary>絵1つ：絵の中の場所（0〜1。v0 が下）、この縮尺での大きさ（ドット）、付け根の場所（root 下の端の横、side 左の端の、上からの縦）。</summary>
        public struct Pic { public float u0, v0, u1, v1, w, h, root, side; }
        readonly Dictionary<string, List<Pic>> d = new Dictionary<string, List<Pic>>(); public Pic[] this[string k] => d[k].ToArray();
        public MixSheet(string path)
        {
            float W = 1, H = 1; foreach (var l in File.ReadAllLines(path).Where(l => l.Length > 0))
            {
                var c = l.Split('\t'); float F(int i) => float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture); if (c[0] == "size") { W = F(1); H = F(2); continue; }
                if (!d.TryGetValue(c[0], out var q)) d[c[0]] = q = new List<Pic>(); float s = F(5); q.Add(new Pic { u0 = F(1) / W, u1 = (F(1) + F(3)) / W, v0 = 1f - (F(2) + F(4)) / H, v1 = 1f - F(2) / H, w = F(3) * s, h = F(4) * s, root = F(6) * s, side = F(7) * s });
            }
        }
    }

    /// <summary>草木1つの形。場所は、根元から数えたドット。頂点の値は、シェーダー PlantGrow.shader・PlantMix.shader の注を見る（試し6 の PlantMesh と同じ並び。絵のドットの大きさだけを、自由にした）。</summary>
    public sealed class MixMesh
    {
        const float D = BuildingRules.Dot; public struct Wind { public float tree, limb, leaf, phase, delay; public Vector3 at; }
        readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<Vector4> uv = new List<Vector4>(), w = new List<Vector4>(), l = new List<Vector4>(), a = new List<Vector4>(); readonly List<int> t = new List<int>();
        public int Triangles => t.Count / 3; public int thick, thin, clumps;
        public int V(Vector3 pos, Vector3 nor, Color tint, float sky, float u, float v, float ox, float oy, Wind g, Vector3 ax, float kind)
        {
            byte B(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(x * 255f), 0, 255); p.Add(pos * D); n.Add(nor); c.Add(new Color32(B(tint.r * 0.5f), B(tint.g * 0.5f), B(tint.b * 0.5f), B(sky)));
            uv.Add(new Vector4(u, v, ox * D, oy * D)); w.Add(new Vector4(g.tree, g.limb, g.leaf, g.phase)); l.Add(new Vector4(g.at.x * D, g.at.y * D, g.at.z * D, g.delay)); a.Add(new Vector4(ax.x, ax.y, ax.z, kind)); return p.Count - 1;
        }
        public void T(int i, int j, int k) { t.Add(i); t.Add(j); t.Add(k); }
        /// <summary>カメラを向く板。kind 1（全方向。push ドットだけ、まん中を手前へふくらませる）、2（縦の軸だけ）、5（枝 dir が、こちらかむこうを向くときだけ）。</summary>
        public void Card(MixSheet.Pic s, Vector3 at, Vector3 nor, Color tint, float sky, Wind g, int kind, bool mirror, float push = 0f, bool bottom = false, Vector3 dir = default)
        {
            float x0 = bottom ? -s.root : -s.w * 0.5f, x1 = x0 + s.w, y0 = bottom ? 0f : -s.h * 0.5f, y1 = y0 + s.h, u0 = s.u0, u1 = s.u1; if (mirror) { (x0, x1) = (-x1, -x0); (u0, u1) = (u1, u0); }
            int i = V(at, nor, tint, sky, u0, s.v0, x0, y0, g, dir, kind); V(at, nor, tint, sky, u0, s.v1, x0, y1, g, dir, kind); V(at, nor, tint, sky, u1, s.v1, x1, y1, g, dir, kind); V(at, nor, tint, sky, u1, s.v0, x1, y0, g, dir, kind);
            if (push <= 0f) { T(i, i + 1, i + 2); T(i, i + 2, i + 3); return; } int m = V(at, nor, tint, sky, (u0 + u1) * 0.5f, (s.v0 + s.v1) * 0.5f, (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, g, new Vector3(push * D, 0, 0), kind); for (int k = 0; k < 4; k++) T(m, i + k, i + (k + 1) % 4);
        }
        /// <summary>草花の株1つ。bend：先の倒れる量（ドット）。group：群れのまん中までの距離（ドット。風は、群れのまん中の位置で読む）。</summary>
        public void Tuft(MixSheet.Pic s, Vector3 root, Color low, Color high, float sky, float bend, float phase, Vector3 group, bool mirror)
        {
            float x0 = -s.root, x1 = x0 + s.w, u0 = s.u0, u1 = s.u1; if (mirror) { (x0, x1) = (-x1, -x0); (u0, u1) = (u1, u0); } Wind g = new Wind { phase = phase, at = new Vector3(s.h, group.x, group.z) }, h = g; h.tree = bend;
            int i = V(root, Vector3.up, low, sky * 0.85f, u0, s.v0, x0, 0, g, default, 6); V(root, Vector3.up, high, sky, u0, s.v1, x0, s.h, h, default, 6); V(root, Vector3.up, high, sky, u1, s.v1, x1, s.h, h, default, 6); V(root, Vector3.up, low, sky * 0.85f, u1, s.v0, x1, 0, g, default, 6); T(i, i + 1, i + 2); T(i, i + 2, i + 3); clumps++;
        }
        /// <summary>軸に沿う板。how 0＝枝（絵の横が、軸。上下を保つ）、1＝つる（絵の縦が、軸。上から下へ）、2＝垂れる草（絵の下の端が、付け根）。from：絵の、軸に沿った始まり（ドット）。</summary>
        public void Strip(MixSheet.Pic s, IList<Vector3> q, float from, int how, Func<int, (Vector3 n, Color tint, float sky, Wind g)> at, bool mirror = false)
        {
            float run = from; int first = p.Count; for (int i = 0; i < q.Count; i++)
            {
                if (i > 0) run += (q[i] - q[i - 1]).magnitude; var ax = (q[Mathf.Min(i + 1, q.Count - 1)] - q[Mathf.Max(i - 1, 0)]).normalized; var (nn, col, sky, g) = at(i);
                if (how == 0) { float u = Mathf.Lerp(s.u0, s.u1, run / s.w); V(q[i], nn, col, sky, u, s.v1, s.side, 0, g, ax, 4); V(q[i], nn, col, sky, u, s.v0, s.side - s.h, 0, g, ax, 4); }
                else { float k = Mathf.Clamp01(run / s.h), v = how == 1 ? Mathf.Lerp(s.v1, s.v0, k) : Mathf.Lerp(s.v0, s.v1, k), o0 = how == 1 ? -s.w * 0.5f : -s.root, o1 = o0 + s.w, u0 = s.u0, u1 = s.u1; if (mirror) (u0, u1) = (u1, u0); V(q[i], nn, col, sky, u0, v, o0, 0, g, ax, 3); V(q[i], nn, col, sky, u1, v, o1, 0, g, ax, 3); }
                if (i > 0) { int k = first + i * 2; T(k - 2, k - 1, k + 1); T(k - 2, k + 1, k); }
            }
        }
        /// <summary>幹・枝：点をつないだ、細い柱。樹皮の絵を、ドットのまま巻く。</summary>
        public void Tube(MixSheet.Pic s, IList<Vector3> q, IList<float> r, int sides, Func<int, (float sky, Wind g)> at, Color tint, System.Random rng)
        {
            float round = Mathf.Min(120f, 2f * Mathf.PI * r.Max()), x0 = 1f + (float)rng.NextDouble() * (125f - round), run = (float)rng.NextDouble() * 60f; Vector3 side = Vector3.zero; int first = p.Count;
            for (int i = 0; i < q.Count; i++)
            {
                if (i > 0) run += (q[i] - q[i - 1]).magnitude; var ax = (q[Mathf.Min(i + 1, q.Count - 1)] - q[Mathf.Max(i - 1, 0)]).normalized; side = i == 0 ? Vector3.Cross(ax, Mathf.Abs(ax.x) < 0.8f ? Vector3.right : Vector3.forward).normalized : (side - ax * Vector3.Dot(side, ax)).normalized; var other = Vector3.Cross(ax, side); var (sky, g) = at(i);
                for (int k = 0; k <= sides; k++) { float an = 2f * Mathf.PI * k / sides; var o = side * Mathf.Cos(an) + other * Mathf.Sin(an); V(q[i] + o * r[i], o, tint, sky, Mathf.Lerp(s.u0, s.u1, (x0 + round * k / sides) / s.w), Mathf.Lerp(s.v1, s.v0, (Mathf.PingPong(run, 126f) + 1f) / s.h), 0, 0, g, default, 0); }
                if (i > 0) for (int k = 0; k < sides; k++) { int m = first + (i - 1) * (sides + 1) + k, u = m + sides + 1; T(m, u, m + 1); T(m + 1, u, u + 1); }
            }
        }
        public void WriteTo(Mesh m) { m.Clear(); m.indexFormat = p.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.SetVertices(p); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, w); m.SetUVs(2, l); m.SetUVs(3, a); m.SetTriangles(t, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(56f * D); m.bounds = b; }
        public Mesh Save(string path) { var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh(); m.name = Path.GetFileNameWithoutExtension(path); WriteTo(m); if (made) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m; }
    }

    /// <summary>
    /// 木：骨組み（幹と枝・太さ・風の値）は、試し6 の計算（PlantGrow.Skeleton。種も同じ）。その枝先に、今の草木の描き方の、大きめの房を、少なめに付ける。
    /// 針葉樹：段の作りは試し6 と同じ。いちばん下の段を上げ、下の段の、カメラを向く枝を短くして、根元の幹を見せる。
    /// </summary>
    public static class PlantMix
    {
        static readonly Vector3 Lee = new Vector3(Mathf.Cos(20f * Mathf.Deg2Rad), 0, Mathf.Sin(20f * Mathf.Deg2Rad));
        /// <summary>房の付け方。gap 房と房の間（ドット。試し6 は 広葉樹 10.6・花の咲く木 13.4・低木 7.5）、inner 枝のどこから先に付けるか（0〜1）、lift いちばん低い房を、どれだけ上げるか、open 冠の下のまん中を、どれだけあけるか（冠の幅の半分に対する割合。幹の分かれ目と枝が見える）、pick 房のくじの番号。</summary>
        public struct Tie { public float gap, inner, lift, open; public int pick; }
        public static Tie For(int k) => k == 1 ? new Tie { gap = 16.5f, inner = 0.50f, lift = 4f, open = 0.65f, pick = 2 } : k == 0 ? new Tie { gap = 14.0f, inner = 0.50f, lift = 4f, open = 0.65f, pick = 6 } : new Tie { gap = 10.8f, inner = 0.42f, lift = 0f, pick = 0 };

        public static MixMesh Tree(MixSheet s, TreeRule k, int seed, Tie tie)
        {
            var o = PlantGrow.Skeleton(k, new System.Random(seed), out var c); var g = new System.Random(seed * 131 + tie.pick); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var m = new MixMesh(); var far = new float[k.limbs]; var foot = new Vector3[k.limbs]; foreach (var q in o) if (q.limb >= 0) { if (far[q.limb] == 0) foot[q.limb] = o[q.up].p; far[q.limb] = Mathf.Max(far[q.limb], q.run); }
            var phase = o.Select(_ => R(0, 1)).ToArray(); MixMesh.Wind Wind(int i, float leaf) { var q = o[i]; float h = Mathf.Clamp01(q.p.y / k.height); return new MixMesh.Wind { tree = k.swayTree * Mathf.Pow(h, 1.7f), limb = q.limb < 0 ? 0f : k.swayLimb * Mathf.Pow(q.run / far[q.limb], 1.4f), leaf = leaf, phase = phase[i], at = q.limb < 0 ? Vector3.zero : foot[q.limb], delay = q.limb < 0 ? 0f : 0.10f + 0.13f * q.limb }; }
            // ---- 葉・花の房 ----
            var pics = s[k.shrub ? "shrub" : k.blossom ? "blossom" : "leaf"]; var under = s["leafLow"]; float half = pics.Average(e => e.h) * 0.5f; var spot = new List<(int i, Vector3 p)>();
            foreach (int i in Enumerable.Range(1, o.Count - 1).Where(i => o[i].limb >= 0 && (o[i].kids == 0 || o[i].run > tie.inner * far[o[i].limb])).OrderBy(i => o[i].kids).ThenByDescending(i => o[i].run / far[o[i].limb] + phase[i] * 0.3f)) { var v = o[i].p - c; v = new Vector3(v.x / k.wide, v.y / k.height, v.z / k.deep).normalized; var q = o[i].p + v * R(1f, 4f) + Vector3.up * R(0f, 3f); if (!k.shrub && q.y < k.low * 0.86f + tie.lift) continue; if (!k.shrub && tie.open > 0f && q.y - c.y < 0.06f * k.height && new Vector2((q.x - c.x) / k.wide, (q.z - c.z) / k.deep).magnitude < tie.open) continue; if (k.shrub) q.y = Mathf.Max(q.y, half * 0.85f); if (spot.All(e => (e.p - q).sqrMagnitude > tie.gap * tie.gap)) spot.Add((i, q)); }
            var sky = PlantGrow.Sky(spot.Select(e => e.p).ToList(), k.shrub ? 7f : 10.5f); float y0 = spot.Min(e => e.p.y), y1 = spot.Max(e => e.p.y); int last = -1; for (int j = 0; j < spot.Count; j++)
            {
                var (i, q) = spot[j]; float h = (q.y - y0) / Mathf.Max(1f, y1 - y0), b = Mathf.Clamp01(sky[j] * 0.80f + h * 0.40f - 0.12f + R(-0.08f, 0.08f)); var n = q - c; n = (new Vector3(n.x / k.wide, 0.8f * n.y / Mathf.Max(8f, k.height - k.low), n.z / k.deep) + Vector3.up * 0.35f).normalized; bool inside = !k.shrub && !k.blossom && b < 0.30f; var set = inside ? under : pics;
                int pic; do pic = g.Next(set.Length); while (pic == last); last = pic; m.Card(set[pic], q, n, Color.Lerp(k.dark, k.bright, b) * (inside ? 1.45f : 1f), Mathf.Lerp(0.50f, 1f, sky[j]), Wind(i, 0.4f), 1, g.Next(2) == 0, set[pic].w * 0.20f); m.clumps++;
            }
            // ---- 幹と枝の形 ----（試し6 と同じ作り・同じ太さ）
            var kids = o.Select(_ => new List<int>()).ToArray(); for (int i = 1; i < o.Count; i++) kids[o[i].up].Add(i); var dim = new float[o.Count]; for (int i = 0; i < o.Count; i++) { int cover = spot.Count(e => e.p.y > o[i].p.y - 2f && new Vector2(e.p.x - o[i].p.x, e.p.z - o[i].p.z).sqrMagnitude < 200f); dim[i] = Mathf.Clamp(1f - 0.13f * cover, 0.5f, 1f); }
            var bark = s["bark"][k.bark]; for (int i = 1; i < o.Count; i++)
            {
                if (o[i].up != 0 && kids[o[i].up].Count == 1) continue; var ids = new List<int> { o[i].up, i }; int e = i; while (kids[e].Count == 1) { e = kids[e][0]; ids.Add(e); } bool fat = o[i].r >= 1.25f; if (!fat && ids.Count < 3 && kids[e].Count == 0) continue;
                var use = ids.Where((_, j) => j == 0 || j == ids.Count - 1 || j % 2 == 1 && j != ids.Count - 2 || o[ids[j]].limb < 0).ToList(); var rad = use.Select((id, j) => { float r = Mathf.Min(o[id].r, j == 0 ? o[i].r * 1.12f : 99f); r = Mathf.Max(2.05f, r); if (kids[id].Count == 0) r *= 0.75f; if (o[id].limb < 0 && !k.shrub) r *= 1f + 0.75f * Mathf.Exp(-o[id].p.y / 4.5f); return r; }).ToList();
                var line = use.Select(id => o[id].p - (id == 0 ? Vector3.up * 2f : Vector3.zero)).ToList(); int end = use[use.Count - 1]; if (o[end].limb < 0 && kids[end].Count > 1) { float r1 = rad[rad.Count - 1]; var up = (line[line.Count - 1] - line[line.Count - 2]).normalized; line.Add(line[line.Count - 1] + up * (r1 * 0.55f)); rad.Add(r1 * 0.72f); line.Add(line[line.Count - 1] + up * (r1 * 0.35f)); rad.Add(0.3f); use.Add(end); use.Add(end); }
                m.Tube(bark, line, rad, rad.Max() > 4f ? 7 : fat ? 5 : 3, j => (dim[use[j]], Wind(use[j], 0f)), k.wood, g); if (fat) m.thick++; else m.thin++;
            }
            return m;
        }

        /// <summary>針葉樹。up いちばん下の段を上げる量（背丈の割合。試し6 は 0）、near 下の2段の、カメラを向く枝の長さ（倍）、apart 段の間（倍）。full：大きく育てた木（段2 その6）。段の間を、背丈に比べてではなく、ドットで決め（下 13.5・上 7.5）、枝を、まわりの長さに合わせて増やし、内側に短い枝を足す。幹とゆれも、背丈に合わせる。</summary>
        public static MixMesh Conifer(MixSheet s, float H, int seed, float up = 0.055f, float near = 0.50f, float apart = 1.16f, float cap = 25f, float taper = 0.90f, bool full = false)
        {
            var g = new System.Random(seed); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); var m = new MixMesh(); float bow = R(-2f, 2f), bowZ = R(-2f, 2f), y0 = H * (full ? R(0.235f, 0.28f) : R(0.265f, 0.295f) + up), sway = full ? 3.2f * H / 100f : 3.2f, thick = full ? H / 105f : 1f; Vector3 At(float y) { float h = y / H; return new Vector3(bow * Mathf.Sin(h * 3f), y, bowZ * Mathf.Sin(h * 3f)) + Lee * (0.035f * H * h * h); } float Lean(float y) => sway * Mathf.Pow(Mathf.Clamp01(y / H), 1.8f);
            MixSheet.Pic[] bough = s["bough"], twig = s["twig"], fan = s["fan"], spire = s["spire"]; var tip = new List<(Vector3 a, Vector3 b, Vector3 dir, float len, float t)>(); float y = y0, az = R(0, 360); int step = 0; while (y < H - cap)
            {
                float t = (y - y0) / (H - y0), L = 0.285f * H * Mathf.Pow(1f - t, taper) + 4.5f; int n = Mathf.RoundToInt(Mathf.Lerp(6.6f, 4.6f, t) * (full ? Mathf.Max(1f, L / 33f) : 1f)); az += 137.5f * R(0.8f, 1.2f);
                for (int i = 0; i < n; i++) { float a = az + 360f / n * i + R(-14, 14), len = L * R(0.84f, 1.10f), dip = Mathf.Lerp(-17f, 12f, Mathf.Pow(t, 0.8f)) + R(-5, 5); var d = Quaternion.AngleAxis(-a, Vector3.up) * Vector3.right; float face = Vector3.Dot(d, -P.F); if (step < (full ? 3 : 2)) len *= Mathf.Lerp(1f, step == 0 ? near : (1f + near) * 0.5f, Mathf.InverseLerp(0.25f, 0.75f, face)); d = (d * Mathf.Cos(dip * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(dip * Mathf.Deg2Rad)).normalized; var p = At(y + R(-2f, 2f)); tip.Add((p, p + d * len, d, len, t)); }
                if (full && L > 24f && step > 0) for (int i = 0, k = Mathf.RoundToInt(n * 0.6f); i < k; i++) { float a = az + 360f / k * (i + 0.5f) + R(-20, 20), len = L * R(0.46f, 0.64f), dip = Mathf.Lerp(-6f, 16f, t) + R(-6, 6); var d = Quaternion.AngleAxis(-a, Vector3.up) * Vector3.right; d = (d * Mathf.Cos(dip * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(dip * Mathf.Deg2Rad)).normalized; var p = At(y + R(3f, 7f)); tip.Add((p, p + d * len, d, len, t)); }
                y += (full ? Mathf.Lerp(13.5f, 7.5f, t) : Mathf.Lerp(0.108f, 0.064f, t) * apart * H) * R(0.92f, 1.08f); step++;
            }
            var sky = PlantGrow.Sky(tip.Select(e => Vector3.Lerp(e.a, e.b, 0.72f)).ToList(), 7f); for (int j = 0; j < tip.Count; j++)
            {
                var (a, b, d, len, t) = tip[j]; float v = Mathf.Clamp01((sky[j] * 1.0f + 0.22f * t - 0.06f - 0.5f) * 1.35f + 0.5f + R(-0.06f, 0.06f)); var col = Color.Lerp(new Color(0.56f, 0.68f, 0.76f), new Color(1.16f, 1.13f, 0.92f), v); var flat = new Vector3(d.x, 0, d.z).normalized; var n = (flat + Vector3.up * 0.55f).normalized; float ao = Mathf.Lerp(0.5f, 1f, sky[j]), ph = R(0, 1);
                MixMesh.Wind W(float at) => new MixMesh.Wind { tree = Lean(Mathf.Lerp(a.y, b.y, at)), limb = 2.8f * (0.35f + 0.65f * len / (0.3f * H)) * Mathf.Pow(at, 1.3f), leaf = 0.25f * at, phase = ph, at = a, delay = 0.1f + 0.35f * ph };
                var pic = len > 17f ? bough[g.Next(bough.Length)] : twig[g.Next(twig.Length)]; float use = Mathf.Min(len, pic.w), f0 = 1f - use / len; var q0 = Vector3.Lerp(a, b, f0); var q1 = Vector3.Lerp(q0, b, 0.55f) + Vector3.up * (len * 0.03f); m.Strip(pic, new[] { q0, q1, b }, pic.w - use, 0, i => (n, col, ao, W(i == 0 ? f0 : i == 1 ? Mathf.Lerp(f0, 1f, 0.55f) : 1f)));
                if (len > 13f) m.Card(fan[g.Next(fan.Length)], Vector3.Lerp(a, b, len > 19f ? 0.70f : 0.45f) - Vector3.up * 2f, n, col, ao, W(len > 19f ? 0.7f : 0.45f), 5, g.Next(2) == 0, 0f, false, d); m.thin++; m.clumps++;
            }
            { var sp = spire[g.Next(spire.Length)]; m.Card(sp, At(H - sp.h + 1f), Vector3.up, new Color(1.10f, 1.08f, 0.92f), 1f, new MixMesh.Wind { tree = Lean(H - 10f), phase = R(0, 1) }, 2, g.Next(2) == 0, 0f, true); m.clumps++; }
            var q = new List<Vector3>(); var r = new List<float>(); for (float h = 0; h < H - 16f; h += h < 1f ? 6f : 12f) { q.Add(At(h) - Vector3.up * (h < 1f ? 2f : 0f)); r.Add(Mathf.Max(2.05f, Mathf.Lerp(4.8f * thick, 1.7f, h / H)) * (1f + 0.7f * Mathf.Exp(-h / 5f))); } m.Tube(s["bark"][2], q, r, 7, i => (q[i].y < y0 ? 0.9f : 0.55f, new MixMesh.Wind { tree = Lean(q[i].y) }), Color.white, g); m.thick++; return m;
        }

        // ================= 草地・草花・縁 =================
        /// <summary>1つの見本の、草と花の形と、数えた物。</summary>
        public sealed class Lawn { public readonly MixMesh grass = new MixMesh(), bloom = new MixMesh(), rim = new MixMesh(); public int patches, tufts, groups, blooms, bunches, vines, hang, ledge; public float edge, covered; }
        /// <summary>土台の決まり：草地の角（Foot の辺 0〜2 が崖の縁）、棚、木と低木、人、柵、歩く所（道になりそうな線）。場所は、人の背丈＝1。</summary>
        public sealed class Site { public Vector2[] foot, shelf, trunks, shrubs, posts, path; public Vector2 man, fenceA, fenceB; public float top, low; }

        /// <summary>地面の色のむら（大きく、ゆるいまだら。しめった緑 → 乾いた黄緑）。</summary>
        public static Color Tone(Vector2 q) { float N(float k, float d) => Mathf.PerlinNoise(q.x * k + d, q.y * k + d * 1.7f); float t = Mathf.Clamp01((N(0.36f, 13f) * 0.75f + N(0.9f, 5f) * 0.25f - 0.5f) * 1.9f + 0.5f); Color wet = new Color(0.72f, 0.87f, 0.94f), dry = new Color(1.22f, 1.11f, 0.90f); return Color.Lerp(wet, dry, t); }
        /// <summary>草花の群れの置き方：0 群れと群れの間（人の背丈＝1。群れの半径の和に足す）、1 草の群れとの間（群れの半径の何倍）、2・3 むらの地図の、置く境（くじの下と上）、4 歩く所からの間。</summary>
        public static float[] Bed = { 0.02f, 0.45f, 0.22f, 0.52f, 0.42f };

        public static Lawn Grow(MixSheet s, MixSheet size, Mesh rock, Site e, List<(Vector3 p, Vector3 n, float depth)> ledges, int seed)
        {
            var o = new Lawn(); var g = new System.Random(seed); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); float N(Vector2 q, float k, float d) => Mathf.PerlinNoise(q.x * k + d, q.y * k + d * 1.7f); using var pr = new PlantTrial6.Probe(rock); const float Per = P.Person;
            float Way(Vector2 q) => Enumerable.Range(0, e.path.Length - 1).Min(i => P.SegDist(e.path[i], e.path[i + 1], q)); float Near(Vector2[] a, Vector2 q) => a.Min(u => (u - q).magnitude); bool Clear(Vector2 q, float way) => Way(q) > way && (q - e.man).magnitude > way + 0.06f; var used = new List<Vector2>(); var spots = new List<(Vector2 q, float r)>(); bool Free(Vector2 q, float r) => spots.All(e => (e.q - q).magnitude > e.r + r);
            // 1株。群れごとに 1色（tint）。group＝群れのまん中
            void Put(MixMesh m, string kind, int pic, Vector2 q, Vector2 mid, Color tint, float bend, float ph, bool mirror) { var at = P.W(q) / P.D; float y = pr.Y(at); if (y < e.low - 2f) return; at.y = y; float sky = y > e.top - 2f ? Mathf.Lerp(PlantTrial6.Under(e.trunks, q), 1f, 0.45f) : 1f; m.Tuft(s[kind][pic], at, tint * new Color(0.90f, 0.94f, 0.94f), tint * 1.04f, sky, bend, ph + R(-0.05f, 0.05f), (P.W(mid) - P.W(q)) / P.D, mirror); }
            // ---- 草の群れ ---- まん中が中くらいの草、まわりが短い草。丸い形に、間 cell ドットでまく
            void Patch(Vector2 mid, float rx, float ry, float turn, float tall, float way, Func<Vector2, bool> ok = null)
            {
                var tone = Tone(mid); var tint = Color.Lerp(tone, Color.white, 0.35f) * R(0.94f, 1.04f); float ph = R(0, 1), ca = Mathf.Cos(turn), sa = Mathf.Sin(turn); int before = o.tufts; const float cell = 8.6f; for (float y = -ry; y <= ry; y += cell * 0.78f) for (float x = -rx; x <= rx; x += cell)
                {
                    float jx = x + R(-2.6f, 2.6f), jy = y + R(-2.0f, 2.0f), k = Mathf.Sqrt(jx * jx / (rx * rx) + jy * jy / (ry * ry)) + R(-0.10f, 0.10f); int a = g.Next(4), b = g.Next(2); bool flip = g.Next(2) == 0; float u = R(0, 1); if (k > 1f) continue; var q = mid + new Vector2(jx * ca - jy * sa, jx * sa + jy * ca) / Per; if (!Clear(q, way) || ok != null && !ok(q)) continue; float yy = pr.Y(P.W(q) / P.D); if (yy < e.low - 1.5f || yy > e.low + 1.5f && yy < e.top - 1.5f) continue;
                    if (k < 0.62f && u < tall) Put(o.grass, "grassM", b, q, mid, tint, 4.4f, ph, flip); else Put(o.grass, "grassS", a, q, mid, tint, 2.2f, ph, flip); o.tufts++;
                }
                if (o.tufts > before) { o.patches++; spots.Add((mid, Mathf.Sqrt(rx * ry) / Per)); }
            }
            // ---- 縁の束 ---- 縁の長さの 3〜5割。束ごとに、垂れる草・つる・葉と花のかたまり。すぐ内側に、草の群れ
            var line = new List<(Vector2 a, Vector2 t, float len, float top)>(); void Edges(Vector2[] poly, int n, float top) { for (int i = 0; i < n; i++) { Vector2 a = poly[i], c = poly[(i + 1) % poly.Length]; line.Add((a, (c - a).normalized, (c - a).magnitude * Per, top)); } } Edges(e.foot, 3, e.top); Edges(e.shelf, 2, e.low);
            foreach (var (a, t, len, top) in line)
            {
                o.edge += len; Vector3 A = P.W(a) / P.D, T = P.Dir(t), Ou = P.Dir(new Vector2(t.y, -t.x)); float Lip(float x) { float z = -30f; var b = A + T * x; for (float d = -4f; d < 74f; d += 2f) if (pr.Y(b + Ou * d) > top - 1.5f) z = d; return z; }
                // 束の場所：岩の切れ目のある所から先に取り、足りなければ、くじで足す。縁の長さの 4割あまりまで
                var cut = new List<(float x, int d)>(); for (float x = 3f; x < len - 3f; x += 2f) { int d = 0; for (float q = -16f; q <= -2f; q += 2f) if (pr.Y(A + T * x + Ou * q) < top - 3f) d++; if (d > 1) cut.Add((x, d)); }
                var span = new List<(float a, float b)>(); void Take(float x, float w, float room) { float p0 = Mathf.Max(0f, x - w * 0.5f), p1 = Mathf.Min(len, x + w * 0.5f); if (p1 - p0 > 12f && span.Sum(e => e.b - e.a) < 0.42f * len && span.All(e => p0 > e.b + room || p1 < e.a - room)) span.Add((p0, p1)); } foreach (var n in cut.OrderByDescending(e => e.d).ToList()) Take(n.x + R(-3f, 3f), R(24f, 42f), 14f); for (int i = 0; i < 30; i++) Take(R(0f, len), R(26f, 50f), 34f);
                foreach (var (a0, a1) in span.OrderBy(e => e.a))
                {
                    o.bunches++; o.covered += a1 - a0; float mid = (a0 + a1) * 0.5f; var tint = Color.Lerp(Tone(a + t * mid / Per), Color.white, 0.35f) * R(0.96f, 1.03f); int col = g.Next(2) == 0 ? 0 : 1; float ph0 = R(0, 1);
                    for (float x = a0 + 2f; x < a1; x += R(7.5f, 11.5f)) { float z = Lip(x), q = Mathf.Abs(x - mid) / (a1 - a0) * 2f; bool big = R(0, 1) < 0.62f - 0.4f * q; int pic = g.Next(big ? 2 : 4); float s0 = R(-0.3f, 0.3f), s1 = R(0.05f, 0.18f), s2 = R(0.42f, 0.55f), s3 = R(0.34f, 0.62f); if (z < -20f) continue; var pc = s[big ? "grassM" : "grassS"][pic]; float l = size[big ? "grassM" : "grassS"][pic].h; var b = A + T * x + Vector3.up * top; var side = T * s0; var at = b; o.rim.Strip(pc, new[] { b + Ou * (z - 1.5f) + Vector3.up * 2f, b + Ou * (z + 2.2f + l * s1) + side * l * 0.3f + Vector3.down * (l * s3 * 0.45f), b + Ou * (z + 2.6f + l * s1) + side * l * 0.6f + Vector3.down * (l * (0.35f + s2)) }, 0f, 2, i => ((Ou * 0.7f + Vector3.up).normalized, tint * (i == 0 ? 0.92f : 1.04f), 1f, new MixMesh.Wind { limb = i == 0 ? 0f : i == 1 ? 1f : 2.6f, phase = ph0, at = A + T * mid + Vector3.up * top, delay = 0.1f })); o.hang++; }
                    int n = Mathf.Clamp(Mathf.RoundToInt((a1 - a0) / 17f), 1, 3), longest = g.Next(n); for (int i = 0; i < n; i++) { float x = Mathf.Lerp(a0, a1, (i + R(0.3f, 0.7f)) / n), z = Lip(x), L = i == longest ? R(46f, 128f) : R(16f, 40f); if (z > -20f) Vine(A, T, Ou, x, z, top, Mathf.Min(L, top - 12f), R(0, 1) < 0.6f ? 2 + col : g.Next(2), col, true, 0); }
                    if (top > e.low + 5f) { var m2 = a + t * (mid / Per) + new Vector2(-t.y, t.x) * (9f / Per); Patch(m2, (a1 - a0) * 0.5f + 3f, R(12f, 19f), Mathf.Atan2(t.y, t.x), 0.35f, 0.22f); }
                }
            }
            // つる（試し6 と同じ伸び方：1歩 6ドット。岩の面に沿って、横へゆっくり曲がりながら下りる）
            void Vine(Vector3 a, Vector3 t, Vector3 ou, float x, float z, float top, float L, int pic, int col, bool lip, int depth)
            {
                var q = new List<Vector3>(); float y = top + (lip ? 1f : 0f), turn = R(-0.25f, 0.25f), gone = 0f; if (lip) q.Add(a + t * x + ou * (z - 7f) + Vector3.up * (top + 2f)); q.Add(a + t * x + ou * (z + 1.5f) + Vector3.up * y); while (gone < L) { turn = Mathf.Clamp(turn + R(-0.22f, 0.22f) - turn * 0.12f, -0.6f, 0.6f); x += turn * 6f; y -= 6f * Mathf.Sqrt(1f - turn * turn * 0.6f); if (y < 7f) break; float f = pr.Out(a + t * x, ou, y) + 2.2f; z = Mathf.Max(f, z - 1.6f); if (z > f + 9f) z = Mathf.Lerp(z, f, 0.2f); q.Add(a + t * x + ou * z + Vector3.up * y); gone += 6f; if (depth < 1 && gone > 14f && L - gone > 22f && R(0, 1) < 0.08f) Vine(a, t, ou, x + R(-3, 3), z, y, (L - gone) * R(0.4f, 0.9f), g.Next(2), col, false, depth + 1); }
                if (q.Count < 3) return; o.vines++; var p = s["vine"][pic]; float all = 0; for (int i = 1; i < q.Count; i++) all += (q[i] - q[i - 1]).magnitude; var start = q[0]; float ph = R(0, 1), dl = R(0.05f, 0.35f); var hue = new Color(0.90f, 0.95f, 0.94f) * R(0.94f, 1.06f); int n = q.Count; var nn = (ou + Vector3.up * 0.55f).normalized;
                MixMesh.Wind W(float k) => new MixMesh.Wind { limb = Mathf.Min(3.2f, all * 0.034f) * Mathf.Pow(k, 1.4f), leaf = 0.3f * k, phase = ph, at = start, delay = dl }; (Vector3, Color, float, MixMesh.Wind) At(int i) { float k = i / (n - 1f); return (nn, hue * Mathf.Lerp(1.06f, 0.88f, k), Mathf.Lerp(1f, 0.85f, k), W(k)); }
                if (all <= p.h) o.rim.Strip(p, q, p.h - all, 1, At, g.Next(2) == 0); else { int cut = 0; float run = 0; while (run < all - p.h + 10f) { cut++; run += (q[cut] - q[cut - 1]).magnitude; } bool m = g.Next(2) == 0; o.rim.Strip(s["vine"][g.Next(2)], q.Take(cut + 2).ToList(), 0f, 1, At, !m); int c0 = cut; o.rim.Strip(p, q.Skip(c0).ToList(), Mathf.Max(0f, p.h - (all - run)), 1, i => At(i + c0), m); }
                var fl = s[col == 0 ? "vinePink" : "vineWhite"]; var lf = s["vineLeaf"]; if (lip) o.rim.Card(R(0, 1) < 0.5f ? fl[g.Next(3)] : lf[g.Next(2)], q[1] + ou * 1.5f + Vector3.up * R(-1f, 3f), (ou + Vector3.up).normalized, hue * 1.04f, 1f, W(0.05f), 1, g.Next(2) == 0, 2.5f); for (int i = 3; i < n; i++) if (R(0, 1) < 0.10f) o.rim.Card(fl[g.Next(3)], q[i] + ou * 2f + t * R(-4f, 4f), nn, hue, 0.95f, W(i / (n - 1f)), 1, g.Next(2) == 0, 2f);
            }
            // ---- 木・低木・柵の根元 ---- 木は、幹の手前をあけて、左右と奥に。柵は、柱 2本おきに
            foreach (var u in e.trunks) { bool shrub = e.shrubs.Contains(u); float a0 = R(-0.5f, 0.5f); int n = shrub ? 1 : 2; for (int i = 0; i < n; i++) { float an = (i == 0 ? 0.35f : 2.80f) + a0 * 0.5f; var m = u + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * (shrub ? 13f : R(15f, 19f)) / Per; Patch(m, R(13f, 19f), R(9f, 13f), 0f, 0.35f, 0.30f, q => (q - u).magnitude > 5f / Per && !(Mathf.Abs(q.x - u.x) < 7f / Per && q.y < u.y)); } }
            for (int i = 1; i < e.posts.Length; i += 2) { var m = e.posts[i] + new Vector2(R(-6f, 6f), R(0f, 5f)) / Per; Patch(m, R(12f, 18f), R(7f, 10f), Mathf.Atan2(e.fenceB.y - e.fenceA.y, e.fenceB.x - e.fenceA.x), 0.3f, 0.24f); }
            // ---- むらの濃い所 ---- 離して置く
            for (int i = 0, made = 0; i < 900 && made < 9; i++) { var q = new Vector2(R(-3.7f, 3.7f), R(0.3f, 4.8f)); float rx = R(20f, 40f), ry = R(12f, 21f), tn = R(-0.5f, 0.5f); if (!P.Inside(e.foot, q) || N(q, 0.55f, 57f) < 0.50f || !Clear(q, 0.42f) || Near(e.trunks, q) < 0.62f || P.SegDist(e.fenceA, e.fenceB, q) < 0.35f || used.Count > 0 && Near(used.ToArray(), q) < 1.15f) continue; used.Add(q); made++; Patch(q, rx, ry, tn, 0.55f, 0.28f); }
            // ---- 草花の株 ---- 3〜7株の群れ。群れの中は、同じ種類
            var at0 = new List<(Vector2 q, float r)>(); for (int i = 0; i < 9000 && o.groups < 27; i++)
            {
                var q = new Vector2(R(-3.85f, 3.85f), R(-0.1f, 4.85f)); float want = N(q, 0.9f, 41f), hue = N(q, 0.42f, 71f) + R(-0.13f, 0.13f); int n = 3 + Mathf.Max(g.Next(5), g.Next(5)); float gr = 12.5f * Mathf.Sqrt(n - 0.5f) / Per; if (!P.Inside(e.foot, q) || want < R(Bed[2], Bed[3]) || !Clear(q, Bed[4]) || !Free(q, gr * Bed[1]) || Near(e.shrubs, q) < 0.42f || Near(e.trunks, q) < 0.30f || at0.Any(u => (u.q - q).magnitude < u.r + gr + Bed[0]) || pr.Y(P.W(q) / P.D) < e.top - 1.5f) continue;
                string kind = R(0, 1) < 0.12f ? "fern" : hue < 0.36f ? "violet" : hue < 0.47f ? "cream" : hue < 0.58f ? "white" : hue < 0.68f ? "gold" : hue < 0.80f ? "yellow" : "red"; if (kind == "fern") n = 3; at0.Add((q, gr)); o.groups++; float ph = R(0, 1), turn = R(0, 6.28f); var tint = Color.Lerp(Tone(q), Color.white, 0.7f) * R(0.97f, 1.04f); bool bush = kind != "fern" && kind != "white" && kind != "yellow"; float gapd = bush ? 11.5f : 10f;
                for (int j = 0; j < n; j++) { float r = gapd * Mathf.Sqrt(j + 0.25f), an = turn + j * 2.39996f; var v = q + new Vector2(Mathf.Cos(an) * r * 1.15f, Mathf.Sin(an) * r * 1.05f) / Per + new Vector2(R(-1.5f, 1.5f), R(-1.5f, 1.5f)) / Per; int len = s[kind].Length, pic = bush ? (j < 2 ? 0 : g.Next(len)) : g.Next(len); bool flip = g.Next(2) == 0; if (!P.Inside(e.foot, v) || !Clear(v, 0.34f) || Near(e.trunks, v) < 0.17f) continue; Put(o.bloom, kind, pic, v, q, tint, bush ? 1.9f : 3.6f, ph, flip); o.blooms++; }
            }
            // ---- 崖の岩の段 ---- 3割に、草の小さい群れと、短いつる
            foreach (var l in ledges) { float u = R(0, 1), v = R(0, 1); if (u > 0.30f) continue; o.ledge++; var at = l.p / P.D; var tan = Vector3.Cross(Vector3.up, l.n); var tint = new Color(0.98f, 1f, 0.95f); float ph = R(0, 1); for (int i = 0; i < 3; i++) o.rim.Tuft(s["grassS"][g.Next(4)], at + tan * (R(-3f, 3f) + (i - 1) * 6f), tint * 0.92f, tint, 0.95f, 1.8f, ph, Vector3.zero, g.Next(2) == 0); if (v < 0.45f && at.y > 40f) Vine(new Vector3(at.x, 0, at.z), tan, l.n, 0f, l.depth * 0.5f, at.y, R(18f, 42f), g.Next(4), g.Next(2), false, 1); }
            return o;
        }

        /// <summary>草地の地面：地面の草の面を、升目（24ドット）で切り分けた、1枚の絵の面（地面の 0.5ドット上）。絵の縦を、画面の奥の向きにそろえる。頂点の色は、大きくゆるいむらと、木の根元のほの暗さ。</summary>
        public static Mesh Ground(Site e, Mesh rock, params (Mesh m, int sub)[] from)
        {
            const float C = 24f * P.D; var o = new MixMesh(); var trunks = e.trunks; int At(Vector3 q, float up) { float r = Vector3.Dot(q, P.R), f = Vector3.Dot(q, P.F); var at = new Vector2(r, f) / P.S; return o.V(q / P.D + Vector3.up * up, Vector3.up, Tone(at), PlantTrial6.Under(trunks, at), r * 0.5f, f * 0.5f, 0, 0, default, default, 7); } foreach (var (m, sub) in from)
            {
                var p = m.vertices; var t = m.GetTriangles(sub); for (int i = 0; i < t.Length; i += 3)
                {
                    var a = new List<Vector3> { p[t[i]], p[t[i + 1]], p[t[i + 2]] }; if (Vector3.Cross(a[1] - a[0], a[2] - a[0]).normalized.y < 0.9f) continue; List<Vector3> Cut(List<Vector3> s, Func<Vector3, float> f) { var r = new List<Vector3>(); for (int k = 0; k < s.Count; k++) { Vector3 b = s[k], c = s[(k + 1) % s.Count]; float fb = f(b), fc = f(c); if (fb >= 0) r.Add(b); if (fb >= 0 != fc >= 0) r.Add(Vector3.Lerp(b, c, fb / (fb - fc))); } return r; }
                    int x0 = Mathf.FloorToInt(a.Min(q => q.x) / C), x1 = Mathf.FloorToInt(a.Max(q => q.x) / C), z0 = Mathf.FloorToInt(a.Min(q => q.z) / C), z1 = Mathf.FloorToInt(a.Max(q => q.z) / C);
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { var s = Cut(Cut(Cut(Cut(a, q => q.x - x * C), q => (x + 1) * C - q.x), q => q.z - z * C), q => (z + 1) * C - q.z); if (s.Count < 3) continue; int f0 = -1; foreach (var q in s) { int id = At(q, 0.5f); if (f0 < 0) f0 = id; } for (int k = 1; k + 1 < s.Count; k++) o.T(f0, f0 + k, f0 + k + 1); }
                }
            }
            // 上の草地と、崖の縁の草の面の、つなぎ目：細い帯（幅 3ドット、地面の 0.35ドット上）を下に敷く（草がまばらになり、つなぎ目の細かいすき間から、下の岩の色が点々と見えたため）。岩の切れ目には敷かない
            using (var pr = new PlantTrial6.Probe(rock)) foreach (var (poly, n, top) in new[] { (e.foot, 3, e.top), (e.shelf, 2, e.low) }) for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], c = poly[(i + 1) % poly.Length], t = (c - a).normalized; Vector3 A = P.W(a) / P.D, T = P.Dir(t), Ou = P.Dir(new Vector2(t.y, -t.x)); float len = (c - a).magnitude * P.Person; bool Ok(float x) => pr.Y(A + T * x + Ou * 1.8f) > top - 1.5f && pr.Y(A + T * x - Ou * 1.8f) > top - 1.5f; float from0 = -1f;
                for (float x = 0f; x <= len + 2f; x += 2f) { float y = Mathf.Min(x, len); bool ok = x <= len && Ok(y); if (ok && from0 < 0f) from0 = y; if (from0 >= 0f && (!ok || y - from0 >= 24f || y >= len)) { float to = ok ? y : y - 2f; if (to > from0 + 1f) { Vector3 U(float g, float d) { var q = A + T * g + Ou * d; q.y = top; return q * P.D; } int k = At(U(from0, 1.5f), 0.35f); At(U(from0, -1.5f), 0.35f); At(U(to, -1.5f), 0.35f); At(U(to, 1.5f), 0.35f); o.T(k, k + 1, k + 2); o.T(k, k + 2, k + 3); } from0 = ok ? y : -1f; } }
            }
            var mesh = new Mesh(); o.WriteTo(mesh); return mesh;
        }
    }
}
