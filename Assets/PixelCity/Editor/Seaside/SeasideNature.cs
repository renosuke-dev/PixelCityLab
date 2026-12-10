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
    /// 2026-12-10（指示：海辺の町 段1 塊B-5・B-6）：森の丘の木と、遠くの山並み。前回（NewTown_Sea の SeaTownForest）の作りを、海辺の町の森の縁に合わせた物。
    /// - 木の点は 2.2 マスおきの点を、ゆらして置く。森の縁からの距離（なめらかな乱数で ±3.5 マスむらを付ける）で置く割合を上げる（縁が線や格子の形で切れない）。縁の少し外に、まばらな木と低い木。
    /// - ★近く（登山口の駐車場のまわりと、森の縁から 10 マス以内の、街から見える所）：今ある樹木の Prefab（広葉樹・針葉樹・少しの桜。風で揺れる）。
    ///   ★遠く：揺らさない軽い形（丸い塊・とがった円すい）を、25 マス四方の区画ごとに1つのメッシュにまとめる。絵は前回の Codex の森の頭の原案。
    /// - 段3の山道（JSON の P08〜P13）の上と、川・道・駐車場・段2の敷地の上には置かない（★山道の分を空けておく）。
    /// - 遠くの山並み（地図の北の端の外）：尾根の帯 2枚（木の頭の輪郭つき。手前の尾根の上に、奥の尾根）。かすみ F1 で空の色へ寄る。
    /// </summary>
    public static class SeasideNature
    {
        static SeasideElevation E => SeasidePlan.E;
        public static readonly List<(Vector3 p, string kind)> Placed = new List<(Vector3, string)>();
        public const string TreesCsv = "Assets/PixelCity/Settings/SeasideTown_Trees.csv";

        static float TrailDist(Vector2 q)
        {
            float best = 99f;
            foreach (var p in SeasidePlan.L.Paths.Where(p => !SeasideLayout.Stage1Path(p)))
                for (int i = 1; i < p.pts.Count; i++)
                {
                    var a = SeasidePlan.V(p.pts[i - 1]); var ab = SeasidePlan.V(p.pts[i]) - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-6f) continue;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); best = Mathf.Min(best, (q - (a + ab * t)).magnitude);
                }
            return best;
        }
        static bool NearSite(Vector2 q, float margin)
        {
            foreach (var id in SeasideLayout.MarkSites) { var s = SeasidePlan.L.SiteOf(id); var c = SeasidePlan.V(s.pos); float hx = s.sized ? (float)s.sx / 2 : 1.2f, hz = s.sized ? (float)s.sz / 2 : 1.2f; if (Mathf.Abs(q.x - c.x) < hx + margin && Mathf.Abs(q.y - c.y) < hz + margin) return true; }
            return false;
        }

        public static string BuildForest(Transform parent, string folder)
        {
            Placed.Clear(); var log = new List<string>();
            var root = new GameObject("森の丘の木"); root.transform.SetParent(parent, false);
            var nearRoot = new GameObject("近くの木（今ある樹木。風で揺れる）"); nearRoot.transform.SetParent(root.transform, false);
            var farRoot = new GameObject("遠くの木の形（揺らさない軽い形）"); farRoot.transform.SetParent(root.transform, false);
            var rng = new System.Random(20261210);
            var prefabs = new[] { "Tree01", "Conifer01", "BlossomTree01", "Shrub01" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab")).ToArray();
            var canopy = new[] { "sea_canopy_broad", "sea_canopy_conifer", "sea_canopy_mixed" }.Select(t => CornerBuilder.Lit($"M_Sea_{t}", $"SeaTown/{t}.png", Color.white, 0.05f)).ToArray();
            var far = new Dictionary<(int cx, int cz), (List<Vector3> v, List<Vector3> n, List<Vector2> uv, Dictionary<int, List<int>> t)>();
            int near = 0, farN = 0, shrubs = 0;
            var park = SeasidePlan.L.SiteOf("S11"); var parkC = SeasidePlan.V(park.pos);
            float Slope(float x, float z) { float gx = SeasidePlan.Hg(x + 0.5f, z) - SeasidePlan.Hg(x - 0.5f, z), gz = SeasidePlan.Hg(x, z + 0.5f) - SeasidePlan.Hg(x, z - 0.5f); return Mathf.Sqrt(gx * gx + gz * gz); }
            bool Free(float x, float z, float r)
            {
                if (x < 0.6f || z < 0.6f || x > SeasideLayout.W - 0.6f || z > SeasideLayout.H - 0.6f) return false;
                var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) < E.HalfAt(s) + 1.1 + r) return false;
                if (SeasideGround.RF.At(x, z) < 0.6f + r) return false;
                if (TrailDist(new Vector2(x, z)) < 0.9f + r) return false;
                if (NearSite(new Vector2(x, z), 0.8f + r)) return false;
                var pad = E.PadAt(x, z, 0.6f + r); if (pad != null) return false;
                return true;
            }
            for (float x = 1.2f; x < SeasideLayout.W - 0.6f; x += 2.2f)
                for (float z = (float)SeasideCompact.Zu(600); z < SeasideLayout.H - 0.6f; z += 2.2f) // 段1b：森の始まりの目安（もとの 600m）
                {
                    float px = x + (float)(rng.NextDouble() - 0.5) * 1.9f, pz = z + (float)(rng.NextDouble() - 0.5) * 1.9f;
                    float v = pz - (float)SeasideElevation.ForestEdge(px) + 7f * (SeasideGround.Noise(px * 0.09f, pz * 0.09f) - 0.5f);
                    float w = (float)SeasideElevation.Smooth(-3, 5, v);
                    double r0 = rng.NextDouble(), rk = rng.NextDouble(), rs = rng.NextDouble();
                    if (w <= 0.02f || r0 > w)
                    {
                        // 森の縁の外：まばらな木と低い木（縁の線を、ぼかす）
                        if (v > -9 && v < 0 && rs < 0.16 && Free(px, pz, 0.4f)) { bool sh = rk < 0.5; PutPrefab(sh ? prefabs[3] : (rk < 0.8 ? prefabs[0] : prefabs[1]), nearRoot.transform, px, pz, (float)rs * 2000f, 0.85f + (float)rk * 0.4f, sh ? "森の縁の低い木" : "森の縁のまばらな木", ref shrubs); }
                        continue;
                    }
                    if (Slope(px, pz) > 1.1f || !Free(px, pz, 0.4f)) continue;
                    bool conifer = rng.NextDouble() < 0.25 + 0.4 * SeasideElevation.Smooth(15, 35, E.Ground(px, pz));
                    float scale = 0.85f + (float)rng.NextDouble() * 0.5f;
                    bool isNear = (v < 10 && Mathf.Abs(px - 100f) < 55f) || Vector2.Distance(new Vector2(px, pz), parkC) < 22f;
                    if (isNear)
                    {
                        var pf = conifer ? prefabs[1] : (rng.NextDouble() < 0.08 ? prefabs[2] : prefabs[0]);
                        PutPrefab(pf, nearRoot.transform, px, pz, (float)rng.NextDouble() * 360f, scale, conifer ? "森の針葉樹" : "森の広葉樹", ref near);
                    }
                    else
                    {
                        var key = ((int)Mathf.Floor(px / 25f), (int)Mathf.Floor(pz / 25f));
                        if (!far.TryGetValue(key, out var mb)) { mb = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new Dictionary<int, List<int>>()); far[key] = mb; }
                        int mi = conifer ? 1 : (rng.NextDouble() < 0.3 ? 2 : 0); if (!mb.t.ContainsKey(mi)) mb.t[mi] = new List<int>();
                        float y = SeasidePlan.Hg(px, pz) - 0.05f;
                        if (conifer) Cone(mb.v, mb.n, mb.uv, mb.t[mi], new Vector3(px, y, pz), 0.55f * scale, 2.6f * scale, (float)rng.NextDouble() * 6f);
                        else Blob(mb.v, mb.n, mb.uv, mb.t[mi], new Vector3(px, y, pz), 0.85f * scale, 2.3f * scale, (float)rng.NextDouble() * 6f);
                        Placed.Add((new Vector3(px, y + 0.05f, pz), conifer ? "遠くの針葉樹" : "遠くの広葉樹")); farN++;
                    }
                }
            int meshes = 0, farTris = 0;
            foreach (var kv in far)
            {
                var (v, n, uv, t) = kv.Value; var mesh = new Mesh { name = $"SeasideFarForest_{kv.Key.cx}_{kv.Key.cz}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); var keys = t.Keys.OrderBy(k => k).ToArray(); mesh.subMeshCount = keys.Length;
                for (int i = 0; i < keys.Length; i++) { mesh.SetTriangles(t[keys[i]], i); farTris += t[keys[i]].Count / 3; }
                mesh.RecalculateBounds(); mesh.RecalculateTangents(); AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}_Mesh.asset");
                var go = new GameObject($"遠くの木の形 {kv.Key.cx},{kv.Key.cz}"); go.transform.SetParent(farRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = keys.Select(k => canopy[k]).ToArray(); meshes++;
            }
            log.Add($"森の丘：近くの木（今ある樹木。風で揺れる）{near}、遠くの木の形 {farN}（区画のメッシュ {meshes}、三角形 {farTris}）、森の縁のまばらな木と低い木 {shrubs}");
            System.IO.File.WriteAllLines(TreesCsv, new[] { "x,y,z,kind" }.Concat(Placed.Select(p => $"{p.p.x:F3},{p.p.y:F3},{p.p.z:F3},{p.kind}")), new System.Text.UTF8Encoding(false)); AssetDatabase.ImportAsset(TreesCsv);
            return string.Join("、", log);
        }

        public static void PutPrefab(GameObject pf, Transform parent, float x, float z, float yaw, float scale, string label, ref int count)
        {
            if (pf == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            float y = SeasidePlan.Hg(x, z);
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0)); go.transform.localScale = Vector3.one * scale; go.name = label;
            Placed.Add((new Vector3(x, y, z), label)); count++;
        }

        static void Blob(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 b, float r, float h, float rot)
        {
            const int S = 8; float[] hs = { 0.32f, 0.5f, 0.78f, 0.95f }; float[] rs = { 0.55f, 1f, 0.82f, 0.38f }; int baseI = v.Count;
            for (int k = 0; k < hs.Length; k++)
                for (int i = 0; i <= S; i++)
                {
                    float a = rot + i * Mathf.PI * 2f / S, wob = 1f + 0.12f * Mathf.Sin(a * 3f + rot);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(b + dir * (r * rs[k] * wob) + Vector3.up * (h * hs[k]));
                    n.Add((dir * 0.8f + Vector3.up * (k / 3f + 0.2f)).normalized); uv.Add(new Vector2(i * r * 2f * Mathf.PI / S, h * hs[k]));
                }
            for (int k = 0; k + 1 < hs.Length; k++) for (int i = 0; i < S; i++) { int a0 = baseI + k * (S + 1) + i, a1 = a0 + 1, b0 = a0 + S + 1, b1 = b0 + 1; t.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); }
            int top = v.Count; v.Add(b + Vector3.up * h); n.Add(Vector3.up); uv.Add(new Vector2(0, h));
            int last = baseI + (hs.Length - 1) * (S + 1); for (int i = 0; i < S; i++) t.AddRange(new[] { last + i, top, last + i + 1 });
        }
        static void Cone(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 b, float r, float h, float rot)
        {
            const int S = 6; float[] hs = { 0.18f, 0.55f }; float[] rs = { 1f, 0.6f }; int baseI = v.Count;
            for (int k = 0; k < hs.Length; k++)
                for (int i = 0; i <= S; i++) { float a = rot + i * Mathf.PI * 2f / S; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(b + dir * (r * rs[k]) + Vector3.up * (h * hs[k])); n.Add((dir + Vector3.up * 0.6f).normalized); uv.Add(new Vector2(i * r * 2f * Mathf.PI / S, h * hs[k])); }
            for (int i = 0; i < S; i++) { int a0 = baseI + i, a1 = a0 + 1, b0 = a0 + S + 1, b1 = b0 + 1; t.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); }
            int top = v.Count; v.Add(b + Vector3.up * h); n.Add(Vector3.up); uv.Add(new Vector2(0, h));
            int last = baseI + (S + 1); for (int i = 0; i < S; i++) t.AddRange(new[] { last + i, top, last + i + 1 });
        }

        // ================= 遠くの山並み =================
        /// <summary>地図の北の端の外に、尾根の帯 2枚（手前・奥）。断面は、手前の裾 → 尾根 → 奥の裾。尾根の線に、木の頭の小さな丸い出っ張り（輪郭）。</summary>
        public static string BuildRidges(Transform parent, string folder)
        {
            var go = new GameObject("遠くの山並み（地図の北の端の外。尾根の輪郭の形 2枚）"); go.transform.SetParent(parent, false);
            var mats = new[] { CornerBuilder.Lit("M_Seaside_Ridge1", "SeaTown/sea_canopy_mixed.png", new Color(0.86f, 0.92f, 0.86f), 0.02f), CornerBuilder.Lit("M_Seaside_Ridge2", "SeaTown/sea_canopy_conifer.png", new Color(0.72f, 0.8f, 0.82f), 0.02f) };
            int tris = 0;
            for (int layer = 0; layer < 2; layer++)
            {
                float zf = layer == 0 ? 227f : 258f, zc = layer == 0 ? 244f : 286f, zb = layer == 0 ? 262f : 318f;
                double footM = layer == 0 ? 22 : 40, crestM = layer == 0 ? 60 : 84, ampM = layer == 0 ? 10 : 14;
                var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                float step = 0.5f; int cols = 0;
                for (float x = -120f; x <= 320f + 0.01f; x += step, cols++)
                {
                    double crest = crestM + ampM * Math.Sin(x * 0.021 + layer * 1.7) + ampM * 0.5 * Math.Sin(x * 0.055 + 0.4 + layer) + ampM * 0.25 * Math.Sin(x * 0.13 + layer * 2.3);
                    float bump = 0.45f * Mathf.Abs(Mathf.Sin(x * Mathf.PI / (layer == 0 ? 1.4f : 1.9f) + 0.6f * Mathf.Sin(x * 0.37f))); // 木の頭の輪郭
                    float yc = SeasidePlan.UY(crest) + bump * (layer == 0 ? 1f : 1.4f);
                    float yf = SeasidePlan.UY(footM), yb = SeasidePlan.UY(footM + 4);
                    var pf = new Vector3(x, yf, zf); var pc = new Vector3(x, yc, zc + (float)Math.Sin(x * 0.04) * 3f); var pb = new Vector3(x, yb, zb);
                    v.Add(pf); v.Add(pc); v.Add(pb);
                    var nf = Vector3.Cross(Vector3.right, pc - pf).normalized; if (nf.z > 0) nf = -nf; var nb = Vector3.Cross(Vector3.right, pb - pc).normalized; if (nb.y < 0) nb = -nb;
                    nr.Add(nf); nr.Add((nf + Vector3.up).normalized); nr.Add(nb);
                    uv.Add(new Vector2(x * 0.5f, 0)); uv.Add(new Vector2(x * 0.5f, (pc - pf).magnitude * 0.5f)); uv.Add(new Vector2(x * 0.5f, ((pc - pf).magnitude + (pb - pc).magnitude) * 0.5f));
                }
                for (int i = 0; i + 1 < cols; i++)
                {
                    int a = i * 3, b = (i + 1) * 3;
                    t.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b }); t.AddRange(new[] { a + 1, a + 2, b + 2, a + 1, b + 2, b + 1 });
                }
                // 表（南・上）を向くように並びをそろえる
                for (int i = 0; i < t.Count; i += 3) { var p0 = v[t[i]]; var p1 = v[t[i + 1]]; var p2 = v[t[i + 2]]; var fn = Vector3.Cross(p1 - p0, p2 - p0); var want = nr[t[i]]; if (Vector3.Dot(fn, want) < 0) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; } }
                var mesh = new Mesh { name = $"SeasideRidge_{layer + 1}", indexFormat = IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetNormals(nr); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}_Mesh.asset");
                var lg = new GameObject(layer == 0 ? "手前の尾根" : "奥の尾根"); lg.transform.SetParent(go.transform, false); lg.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = lg.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[layer]; r.shadowCastingMode = ShadowCastingMode.Off; tris += t.Count / 3;
            }
            return $"遠くの山並み：尾根の帯 2枚（三角形 {tris}）";
        }
    }
}
