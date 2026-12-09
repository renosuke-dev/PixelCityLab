using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊C）：川の水面（区間ごとの流れ、岸の近くのゆるい帯、段の下の白い水、橋脚の下流の泡、流れていく落ち葉）、
    /// 河口（川の色と海の色が、網点でゆるく混ざる）、橋（道の橋：橋げた・橋脚・欄干・親柱・両岸の橋台。人だけが渡る橋 1つ）、水辺へ下りる階段。
    /// 水面の絵は、RiverFlow（実行時）が下流へ送る。標準の素材（URP Lit。水面は透明）だけ。
    /// </summary>
    public static class SeaTownRiver
    {
        const float DeckRoad = -0.029f, DeckWalk = 0.004f, Dot = 1f / 128f;
        static SeaElevation E;
        public static List<(Vector2 c, Vector2 dir, float halfLen, float halfWidth, int road)> RoadBridges;
        public static (Vector2 c, Vector2 dir, float halfLen, float halfWidth) FootBridge;
        public static readonly List<(string name, float leftA, float leftB, float rightA, float rightB)> Rails = new List<(string, float, float, float, float)>();

        /// <summary>道の橋の床の範囲（道の線の向きに沿った距離 |t| < 半分の長さ、横 |lat| < 半幅）なら true。街の地面の道を、ここで捨てる。</summary>
        public static bool UnderDeck(float x, float z, float shrink)
        {
            if (RoadBridges == null) return false;
            foreach (var (c, d, L, hw, _) in RoadBridges)
            {
                var q = new Vector2(x, z) - c; float t = Vector2.Dot(q, d), lat = d.x * q.y - d.y * q.x;
                if (Mathf.Abs(t) < L - shrink && Mathf.Abs(lat) < hw + 0.05f) return true;
            }
            return false;
        }

        public static void Prepare(SeaElevation e, TownShapeBuilder.Built B)
        {
            E = e; RoadBridges = SeaTownDesign.Bridges(E, B);
            // ★人だけが渡る橋：街のそばの、北寄りの所（街の東の芝から、川の東の岸へ）
            double sp = E.SAtZ(30); var (px, pz) = E.PointAt(sp); var (dx, dz) = E.DirAt(sp); var (_, half) = E.At(sp);
            var across = new Vector2(-(float)dz, (float)dx);
            FootBridge = (new Vector2((float)px, (float)pz), across, (float)half + 0.12f + 0.9f, 0.32f);
        }

        // ================= 水面 =================
        static Material WaterMat(string name, string tex, float alpha, float smooth)
        {
            var m = CornerBuilder.Lit(name, $"SeaTown/{tex}.png", new Color(1f, 1f, 1f, alpha), smooth);
            // URP Lit を透明に（標準の素材の値だけ）
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m); return m;
        }

        sealed class Strip
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count; v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), Vector3.up) >= 0) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            public Renderer Save(Transform parent, string name, string asset, Material m)
            {
                var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(asset), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, asset);
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
                return r;
            }
        }

        /// <summary>川の水面を、区間・横の帯ごとに作る。RiverFlow に、区間ごとの速さを入れる。</summary>
        public static string BuildWater(Transform parent, string folder)
        {
            var go = new GameObject("川の水面（流れ）"); go.transform.SetParent(parent, false);
            var flow = go.AddComponent<RiverFlow>();
            double sR = E.Steps[0].s, sW = E.Steps[1].s, sExit = E.SAtZ(E.ForestStartZ + 4), sBr = RoadBridges.Count > 0 ? E.Nearest(RoadBridges[0].c.x, RoadBridges[0].c.y).s : E.MouthS - 30;
            // 区間（つなぎ目は、段と橋の下）：速さは、絵の繰り返し／秒（1繰り返し＝1マス）。細い所と段の前後は速く、広い所は遅く
            var secs = new List<(double a, double b, string tex, float speed, float alpha, string name)>
            {
                (0, sR, "sea_river_fast", 0.85f, 0.72f, "上流（森の谷）"),
                (sR, sExit, "sea_river_fast", 0.65f, 0.75f, "早瀬の下（森の中）"),
                (sExit, sW, "sea_river_slow", 0.45f, 0.8f, "森の出口から堰"),
                (sW, sBr, "sea_river_slow", 0.3f, 0.84f, "街のそば"),
                (sBr, E.MouthS, "sea_river_slow", 0.22f, 0.86f, "橋から河口"),
            };
            var parts = new List<RiverFlow.Part>(); int ns = 0;
            const double ds = 0.5;
            Vector3 Pt(double s, double off, double w) { var (cx, cz) = E.PointAt(s); var (dx, dz) = E.DirAt(s); return new Vector3((float)(cx - dz * off), (float)SeaElevation.UnityY(w), (float)(cz + dx * off)); }
            foreach (var (a, b, tex, speed, alpha, name) in secs)
            {
                if (b <= a) continue; ns++;
                var main = WaterMat($"M_Sea_River{ns}", tex, alpha, 0.7f);
                var edge = WaterMat($"M_Sea_River{ns}_Edge", "sea_river_slow", Mathf.Min(0.9f, alpha + 0.04f), 0.6f);
                var sm = new Strip(); var se = new Strip();
                for (double s = a; s < b - 1e-6; s += ds)
                {
                    double s1 = Math.Min(b, s + ds); var (w0, h0) = E.At(s + 1e-4); var (w1, h1) = E.At(s1 - 1e-4);
                    // 横の位置：中の速い所（±0.7 半幅）と、岸の近くのゆるい帯（0.7〜1.0 半幅＋0.15）
                    double[] o0 = { -h0 - 0.15, -0.7 * h0, 0.7 * h0, h0 + 0.15 }, o1 = { -h1 - 0.15, -0.7 * h1, 0.7 * h1, h1 + 0.15 };
                    for (int k = 0; k < 3; k++)
                    {
                        var p0 = Pt(s, o0[k], w0); var p1 = Pt(s1, o1[k], w1); var p2 = Pt(s1, o1[k + 1], w1); var p3 = Pt(s, o0[k + 1], w0);
                        var u0 = new Vector2((float)o0[k], (float)s); var u1 = new Vector2((float)o1[k], (float)s1); var u2 = new Vector2((float)o1[k + 1], (float)s1); var u3 = new Vector2((float)o0[k + 1], (float)s);
                        (k == 1 ? sm : se).Quad(p0, p1, p2, p3, u0, u1, u2, u3);
                    }
                }
                var rm = sm.Save(go.transform, $"水面 {ns}：{name}（速さ {speed}）", $"{folder}/RiverWater_{ns}_Mesh.asset", main);
                var re = se.Save(go.transform, $"水面 {ns}：{name}・岸の近くのゆるい帯", $"{folder}/RiverWater_{ns}_Edge_Mesh.asset", edge);
                parts.Add(new RiverFlow.Part { renderer = rm, speed = speed }); parts.Add(new RiverFlow.Part { renderer = re, speed = speed * 0.45f });
            }
            // 段の下の白い水（段の上 0.3 から、下へ 1.8）と、橋脚の下流の泡
            var foam = WaterMat("M_Sea_RiverFoam", "sea_foam", 0.9f, 0.4f);
            var sf = new Strip();
            foreach (var (s0, kind) in E.Steps)
            {
                for (double s = s0 - 0.3; s < s0 + 1.8; s += 0.3)
                {
                    double s1 = s + 0.3; var (w0, h0) = E.At(s); var (w1, h1) = E.At(s1);
                    float y0 = (float)SeaElevation.UnityY(w0) + 0.004f, y1 = (float)SeaElevation.UnityY(w1) + 0.004f;
                    var p0 = Pt(s, -h0, w0); var p1 = Pt(s1, -h1, w1); var p2 = Pt(s1, h1, w1); var p3 = Pt(s, h0, w0); p0.y = p3.y = y0; p1.y = p2.y = y1;
                    sf.Quad(p0, p1, p2, p3, new Vector2((float)-h0, (float)s), new Vector2((float)-h1, (float)s1), new Vector2((float)h1, (float)s1), new Vector2((float)h0, (float)s));
                }
            }
            foreach (var (c, d, L, hw, _) in RoadBridges)
            {
                var (s0, _, _, _, _) = E.Nearest(c.x, c.y);
                for (double s = s0 + 0.1; s < s0 + 2.6; s += 0.3)
                {
                    double s1 = s + 0.3, wdt = 0.28 * (1 - (s - s0) / 3.0); var (w0, _) = E.At(s); var (w1, _) = E.At(s1);
                    var p0 = Pt(s, -wdt, w0); var p1 = Pt(s1, -wdt * 0.9, w1); var p2 = Pt(s1, wdt * 0.9, w1); var p3 = Pt(s, wdt, w0);
                    foreach (var p in new[] { p0, p1, p2, p3 }) { }
                    p0.y += 0.004f; p1.y += 0.004f; p2.y += 0.004f; p3.y += 0.004f;
                    sf.Quad(p0, p1, p2, p3, new Vector2((float)-wdt, (float)s), new Vector2((float)-wdt, (float)s1), new Vector2((float)wdt, (float)s1), new Vector2((float)wdt, (float)s));
                }
            }
            var rf = sf.Save(go.transform, "白い水と泡（段の下・橋脚の下流）", $"{folder}/RiverFoam_Mesh.asset", foam);
            parts.Add(new RiverFlow.Part { renderer = rf, speed = 1.1f });
            // 河口：川の水の先を、海の上へ。網点の濃さを下げながら、海の色へ混ぜる（50 → 25 → 12%）
            var mouthSrc = $"{SeaTownBuilder.TexDir}/sea_mouth.png";
            int seg = 0;
            foreach (var (a, b, dens) in new[] { (E.MouthS - 3.0, E.MouthS + 1.5, 50), (E.MouthS + 1.5, E.MouthS + 4.0, 25), (E.MouthS + 4.0, E.MouthS + 6.5, 12) })
            {
                var mm = DitherMat($"sea_mouth_d{dens}", mouthSrc, dens); var st = new Strip(); seg++;
                for (double s = a; s < b; s += ds)
                {
                    double s1 = Math.Min(b, s + ds); var (_, h0) = E.At(s); var (_, h1) = E.At(s1); h0 += 0.6 * (s - a) / (b - a + 1e-6); h1 += 0.6 * (s1 - a) / (b - a + 1e-6);
                    var p0 = Pt(s, -h0, 0); var p1 = Pt(s1, -h1, 0); var p2 = Pt(s1, h1, 0); var p3 = Pt(s, h0, 0); foreach (var p in new[] { p0, p1, p2, p3 }) { }
                    p0.y += 0.006f; p1.y += 0.006f; p2.y += 0.006f; p3.y += 0.006f;
                    st.Quad(p0, p1, p2, p3, new Vector2((float)-h0, (float)s), new Vector2((float)-h1, (float)s1), new Vector2((float)h1, (float)s1), new Vector2((float)h0, (float)s));
                }
                var r = st.Save(go.transform, $"河口の混ざる水（網点 {dens}%）", $"{folder}/RiverMouth_{seg}_Mesh.asset", mm);
                parts.Add(new RiverFlow.Part { renderer = r, speed = 0.12f });
            }
            flow.parts = parts.ToArray();
            // 流れていく落ち葉（森の出口から河口まで、12枚）
            var leafMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Air_ground_leaves_air.mat");
            var path = new List<Vector3>(); var pathS = new List<float>();
            for (double s = sExit; s < E.MouthS; s += 1.0) { var (w, _) = E.At(s); var (cx, cz) = E.PointAt(s); path.Add(new Vector3((float)cx, (float)SeaElevation.UnityY(w) + 0.006f, (float)cz)); pathS.Add((float)(s - sExit)); }
            var leaves = new List<Transform>(); var side = new List<float>(); var start = new List<float>(); var rng = new System.Random(20261210);
            if (leafMat != null)
            {
                var quad = new Mesh { name = "RiverLeaf" }; float q = 10 * Dot;
                quad.vertices = new[] { new Vector3(-q, 0, -q), new Vector3(-q, 0, q), new Vector3(q, 0, q), new Vector3(q, 0, -q) }; quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 0.25f), new Vector2(0.25f, 0.25f), new Vector2(0.25f, 0) };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 }; quad.normals = Enumerable.Repeat(Vector3.up, 4).ToArray(); AssetDatabase.CreateAsset(quad, $"{folder}/RiverLeaf_Mesh.asset");
                for (int i = 0; i < 12; i++)
                {
                    var lg = new GameObject($"落ち葉 {i + 1}"); lg.transform.SetParent(go.transform, false);
                    lg.AddComponent<MeshFilter>().sharedMesh = quad; var lr = lg.AddComponent<MeshRenderer>(); lr.sharedMaterial = leafMat; lr.shadowCastingMode = ShadowCastingMode.Off;
                    leaves.Add(lg.transform); side.Add((float)(rng.NextDouble() - 0.5) * 1.2f); start.Add((float)rng.NextDouble() * pathS[pathS.Count - 1]);
                }
            }
            flow.leaves = leaves.ToArray(); flow.path = path.ToArray(); flow.pathS = pathS.ToArray(); flow.leafSide = side.ToArray(); flow.leafStart = start.ToArray(); flow.leafSpeed = 0.28f;
            flow.Apply(); EditorUtility.SetDirty(flow);
            return $"川の水面：区間 {ns}（中の帯と岸の近くのゆるい帯）、段の下の白い水 {E.Steps.Count}・橋脚の下流の泡 {RoadBridges.Count}、河口の混ざる水 3段、流れていく落ち葉 {leaves.Count}";
        }

        static Material DitherMat(string name, string src, int density)
        {
            string dst = $"{SeaTownBuilder.TexDir}/{name}.png";
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(System.IO.File.ReadAllBytes(src)); var px = t.GetPixels32(); int w = t.width, h = t.height; Object.DestroyImmediate(t);
            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; px[i].a = (byte)(bayer[(y % 4) * 4 + (x % 4)] < Mathf.RoundToInt(density * 16 / 100f) ? 255 : 0); }
            var o = new Texture2D(w, h, TextureFormat.RGBA32, false); o.SetPixels32(px); System.IO.File.WriteAllBytes(dst, o.EncodeToPNG()); Object.DestroyImmediate(o);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst); if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            return PixelAssetUtil.EnsureCutoutMaterial($"M_Sea_{name}", dst.Substring(PixelAssetUtil.TextureFolder.Length + 1), 0.6f, 0.5f);
        }

        // ================= 橋 =================
        public static string BuildBridges(Transform parent, string folder)
        {
            Rails.Clear();
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var stone = M("M_C3_Stone"); var conc = CornerBuilder.Lit("M_C3_BridgeConcrete", $"{CornerC3.TexSub}/bridge_concrete_c3.png", Color.white, 0.1f);
            var railing = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgeRailing", $"{CornerC3.TexSub}/part_bridge_railing_c3.png", 0.25f);
            var post = PixelAssetUtil.EnsureCutoutMaterial("M_C3_BridgePost", $"{CornerC3.TexSub}/part_bridge_post_c3.png", 0.25f);
            var road = M("M_C3_Road_Town"); if (road == null) road = M("M_C3_Road"); var sidewalk = M("M_C3_Sidewalk"); var curb = M("M_C3_Curb"); var paving = M("M_C3_Paving");
            var go = new GameObject("橋"); go.transform.SetParent(parent, false);
            var log = new List<string>(); int bi = 0;
            foreach (var (C, D, L, hw, k) in RoadBridges)
            {
                bi++; var g = new SchoolC3.MB(); var N = new Vector2(-D.y, D.x); float rh = hw - (TownLayoutBase.Curb + TownLayoutBase.Walk); rh = Mathf.Max(rh, hw * 0.6f);
                Vector3 P(float s, float off, float dy) { var q = C + D * s + N * off; return new Vector3(q.x, SeaTownBuilder.Hr(q.x, q.y) + dy, q.y); }
                int segs = Mathf.CeilToInt(2 * L / 0.25f);
                for (int i = 0; i < segs; i++)
                {
                    float s0 = -L + 2 * L * i / segs, s1 = -L + 2 * L * (i + 1) / segs;
                    void Q(Material m, float o0, float o1, float dy, Vector3 n) { int si = g.S(m); var a0 = P(s0, o0, dy); var a1 = P(s1, o0, dy); var a2 = P(s1, o1, dy); var a3 = P(s0, o1, dy); g.b.AddQuadFacing(si, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), n); }
                    Q(road, -rh, rh, DeckRoad, Vector3.up);
                    float cb = rh + TownLayoutBase.Curb;
                    Q(curb, rh, cb, DeckWalk, Vector3.up); Q(curb, -cb, -rh, DeckWalk, Vector3.up); Q(sidewalk, cb, hw, DeckWalk, Vector3.up); Q(sidewalk, -hw, -cb, DeckWalk, Vector3.up);
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        int sc = g.S(curb); var c0 = P(s0, sg * rh, DeckWalk); var c1 = P(s1, sg * rh, DeckWalk); var c2 = P(s1, sg * rh, DeckRoad); var c3 = P(s0, sg * rh, DeckRoad);
                        g.b.AddQuadFacing(sc, c0, c1, c2, c3, new Vector2(s0, DeckWalk), new Vector2(s1, DeckWalk), new Vector2(s1, DeckRoad), new Vector2(s0, DeckRoad), new Vector3(-sg * N.x, 0, -sg * N.y));
                        int sk = g.S(conc); var a0 = P(s0, sg * hw, DeckWalk); var a1 = P(s1, sg * hw, DeckWalk); var a2 = P(s1, sg * hw, -0.16f); var a3 = P(s0, sg * hw, -0.16f);
                        g.b.AddQuadFacing(sk, a0, a1, a2, a3, new Vector2(s0, a0.y), new Vector2(s1, a1.y), new Vector2(s1, a2.y), new Vector2(s0, a3.y), new Vector3(sg * N.x, 0, sg * N.y));
                    }
                    Q(conc, -hw, hw, -0.16f, Vector3.down);
                }
                // 欄干：左右で同じ範囲（道の向きに直角な線でそろう）。絵の板を、標準の密度に近い長さで並べる
                float rA = -L + 0.35f, rB = L - 0.35f; int tiles = Mathf.Max(1, Mathf.RoundToInt((rB - rA) / (88 * Dot)));
                foreach (float sg in new[] { -1f, 1f })
                    for (int i = 0; i < tiles; i++)
                    {
                        float ta = Mathf.Lerp(rA, rB, (float)i / tiles), tb = Mathf.Lerp(rA, rB, (i + 1f) / tiles);
                        var pa = P(ta, sg * (hw - 0.02f), DeckWalk); var pb = P(tb, sg * (hw - 0.02f), DeckWalk); var mid = (pa + pb) * 0.5f; var right = pb - pa; var nn = new Vector3(sg * N.x, 0, sg * N.y);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot), sg > 0 ? -right : right, Vector3.up * (36 * Dot), nn);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot) - nn * (2 * Dot), sg > 0 ? right : -right, Vector3.up * (36 * Dot), -nn);
                    }
                Rails.Add(($"道の橋{bi}", rA, rB, rA, rB));
                // 親柱（4本）
                foreach (float sg in new[] { -1f, 1f }) foreach (float se in new[] { rA - 0.12f, rB + 0.12f })
                    {
                        var p = P(se, sg * (hw + 0.06f), DeckWalk); var ax = new Vector3(D.x, 0, D.y); var ay = new Vector3(N.x, 0, N.y);
                        RotBox(g, stone, new Vector3(p.x, 0, p.z), ax * 0.11f, ay * 0.11f, p.y - 0.3f, p.y + 0.5f);
                        var nn = ax * Mathf.Sign(se); g.Decal(post, p + Vector3.up * 0.25f + nn * 0.115f, Vector3.Cross(Vector3.up, nn) * 0.22f, Vector3.up * 0.5f, nn);
                    }
                // 橋げた（2本）、橋脚（川の中に1本）、両岸の橋台（石の壁。橋の両端の下、川の側を向く）
                foreach (float og in new[] { -1f, 1f })
                {
                    var pa = P(-L, og * (hw - 0.35f), 0); var pb = P(L, og * (hw - 0.35f), 0); var cm = (pa + pb) * 0.5f; float yTop = Mathf.Min(pa.y, pb.y) - 0.16f;
                    RotBox(g, conc, new Vector3(cm.x, 0, cm.z), new Vector3(D.x, 0, D.y) * L, new Vector3(N.x, 0, N.y) * 0.1f, yTop - 0.12f, yTop);
                }
                {
                    var (sc, _, _, _, _) = E.Nearest(C.x, C.y); var (cx, cz) = E.PointAt(sc); float bed = SeaTownBuilder.Hg((float)cx, (float)cz) - 0.15f;
                    var (rdx, rdz) = E.DirAt(sc); var along = new Vector3((float)rdx, 0, (float)rdz); var acr = new Vector3(-(float)rdz, 0, (float)rdx);
                    float top = P(0, 0, 0).y - 0.16f - 0.12f;
                    RotBox(g, conc, new Vector3((float)cx, 0, (float)cz), along * 0.16f, acr * (hw * 0.9f / Mathf.Max(0.35f, Mathf.Abs(Vector2.Dot(new Vector2(acr.x, acr.z), N)))), bed, top);
                }
                foreach (float se in new[] { -1f, 1f })
                {
                    float s = se * (L - 0.15f); var pc = P(s, 0, 0);
                    float lo = float.MaxValue; for (float o = -hw - 0.2f; o <= hw + 0.2f; o += 0.1f) { var q = C + D * s + N * o; lo = Mathf.Min(lo, SeaTownBuilder.Hg(q.x, q.y)); }
                    RotBox(g, stone, new Vector3(pc.x, 0, pc.z), new Vector3(D.x, 0, D.y) * 0.18f, new Vector3(N.x, 0, N.y) * (hw + 0.2f), lo - 0.2f, pc.y - 0.16f);
                }
                var (mesh, mats) = g.Save($"{folder}/RoadBridge{bi}_Mesh.asset");
                var bgo = new GameObject($"道の橋{bi}（{k}）"); bgo.transform.SetParent(go.transform, false); bgo.AddComponent<MeshFilter>().sharedMesh = mesh; bgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
                var (wsc, _, _, _, _) = E.Nearest(C.x, C.y); var (wl, _) = E.At(wsc);
                log.Add($"道の橋{bi}：長さ {2 * L * 4:F0}m、幅 {2 * hw * 4:F1}m、床の下（橋げたの下）と水面の差 {(P(0, 0, -0.28f).y - SeaElevation.UnityY(wl)) * 4:F1}m、欄干の絵 {tiles}枚×2");
            }
            // 人だけが渡る橋
            {
                var (C, D, L, hw) = FootBridge; var N = new Vector2(-D.y, D.x); var g = new SchoolC3.MB();
                var ea = C - D * L; var eb = C + D * L; float y = Mathf.Max(SeaTownBuilder.Hl(ea.x, ea.y), SeaTownBuilder.Hg(eb.x, eb.y)) + 0.02f;
                Vector3 P(float s, float off, float dy) { var q = C + D * s + N * off; return new Vector3(q.x, y + dy, q.y); }
                int si = g.S(paving); var a0 = P(-L, -hw, 0); var a1 = P(L, -hw, 0); var a2 = P(L, hw, 0); var a3 = P(-L, hw, 0);
                g.b.AddQuadFacing(si, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), Vector3.up);
                RotBox(g, conc, new Vector3(C.x, 0, C.y), new Vector3(D.x, 0, D.y) * L, new Vector3(N.x, 0, N.y) * hw, y - 0.1f, y - 0.002f);
                float rA = -L + 0.2f, rB = L - 0.2f; int tiles = Mathf.Max(1, Mathf.RoundToInt((rB - rA) / (88 * Dot)));
                foreach (float sg in new[] { -1f, 1f })
                    for (int i = 0; i < tiles; i++)
                    {
                        float ta = Mathf.Lerp(rA, rB, (float)i / tiles), tb = Mathf.Lerp(rA, rB, (i + 1f) / tiles);
                        var pa = P(ta, sg * (hw - 0.02f), 0); var pb = P(tb, sg * (hw - 0.02f), 0); var mid = (pa + pb) * 0.5f; var right = pb - pa; var nn = new Vector3(sg * N.x, 0, sg * N.y);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot), sg > 0 ? -right : right, Vector3.up * (36 * Dot), nn);
                        g.Decal(railing, mid + Vector3.up * (18 * Dot) - nn * (2 * Dot), sg > 0 ? right : -right, Vector3.up * (36 * Dot), -nn);
                    }
                Rails.Add(("人の橋", rA, rB, rA, rB));
                foreach (float se in new[] { -1f, 1f }) { var pc = P(se * (L - 0.12f), 0, 0); float lo = Mathf.Min(SeaTownBuilder.Hg(pc.x, pc.z), y) - 0.3f; RotBox(g, stone, new Vector3(pc.x, 0, pc.z), new Vector3(D.x, 0, D.y) * 0.14f, new Vector3(N.x, 0, N.y) * (hw + 0.1f), lo, y - 0.1f); }
                var (mesh, mats) = g.Save($"{folder}/FootBridge_Mesh.asset");
                var fgo = new GameObject("人だけが渡る橋"); fgo.transform.SetParent(go.transform, false); fgo.AddComponent<MeshFilter>().sharedMesh = mesh; fgo.AddComponent<MeshRenderer>().sharedMaterials = mats;
                var (fs, _, _, _, _) = E.Nearest(C.x, C.y); var (fw, _) = E.At(fs);
                log.Add($"人だけが渡る橋：長さ {2 * L * 4:F0}m、幅 {2 * hw * 4:F1}m、床と水面の差 {(y - 0.1f - SeaElevation.UnityY(fw)) * 4:F1}m");
            }
            // 水辺へ下りる階段（街のそば、街の側の岸。2か所）
            int stairs = 0; var sg2 = new SchoolC3.MB();
            foreach (double z in new[] { 40.0, 4.0 })
            {
                double s0 = E.SAtZ(z); var (w, half) = E.At(s0); float top = (float)SeaElevation.UnityY(w + 1.6), low = (float)SeaElevation.UnityY(w + 0.25);
                int n = Mathf.Max(4, Mathf.RoundToInt((top - low) / 0.0625f)); float run = 0.14f;
                // 街の側：中心から西（右か左か、x の小さい側）
                var (cx, cz) = E.PointAt(s0); var (dx, dz) = E.DirAt(s0); float sideSign = (float)(-dz) < 0 ? 1f : -1f; // 左（−dz, dx）が東なら、右（西）
                for (int i = 0; i <= n; i++)
                {
                    double s = s0 + i * run; var (px, pz) = E.PointAt(s); var (ddx, ddz) = E.DirAt(s); var (_, hh) = E.At(s);
                    var acr = new Vector3(-(float)ddz, 0, (float)ddx) * sideSign; var along = new Vector3((float)ddx, 0, (float)ddz);
                    var c = new Vector3((float)px, 0, (float)pz) + acr * ((float)hh - 0.28f);
                    float yTop = i == n ? low : Mathf.Lerp(top, low, (float)i / n);
                    RotBox(sg2, AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat"), c, along * (run * 0.5f + 0.004f), acr * 0.28f, (float)SeaElevation.UnityY(w) - 0.3f, yTop);
                }
                stairs++;
            }
            var (sm, smats) = sg2.Save($"{folder}/RiverStairs_Mesh.asset");
            var sgo = new GameObject("水辺へ下りる階段"); sgo.transform.SetParent(go.transform, false); sgo.AddComponent<MeshFilter>().sharedMesh = sm; sgo.AddComponent<MeshRenderer>().sharedMaterials = smats;
            log.Add($"水辺へ下りる階段 {stairs}");
            return string.Join("、", log);
        }

        static void RotBox(SchoolC3.MB g, Material m, Vector3 c, Vector3 a, Vector3 b, float y0, float y1)
        {
            int s = g.S(m); var p = new[] { c - a - b, c + a - b, c + a + b, c - a + b };
            for (int i = 0; i < 4; i++)
            {
                var p0 = p[i]; var p1 = p[(i + 1) % 4]; var n = ((p0 + p1) * 0.5f - c); n.y = 0; n.Normalize();
                float u0 = Vector3.Dot(p0, new Vector3(-n.z, 0, n.x)), u1 = Vector3.Dot(p1, new Vector3(-n.z, 0, n.x));
                g.b.AddQuadFacing(s, new Vector3(p0.x, y0, p0.z), new Vector3(p1.x, y0, p1.z), new Vector3(p1.x, y1, p1.z), new Vector3(p0.x, y1, p0.z), new Vector2(u0, y0), new Vector2(u1, y0), new Vector2(u1, y1), new Vector2(u0, y1), n);
            }
            g.b.AddQuadFacing(s, new Vector3(p[0].x, y1, p[0].z), new Vector3(p[1].x, y1, p[1].z), new Vector3(p[2].x, y1, p[2].z), new Vector3(p[3].x, y1, p[3].z), new Vector2(p[0].x, p[0].z), new Vector2(p[1].x, p[1].z), new Vector2(p[2].x, p[2].z), new Vector2(p[3].x, p[3].z), Vector3.up);
        }
    }
}
