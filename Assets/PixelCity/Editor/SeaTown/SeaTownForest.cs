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
    /// 2026-12-10（指示：海抜から作る地形 塊E）：森の丘（前回の丸い山 5つは使わない）。
    /// - 木の形を、実際に並べる。★近い斜面（街から見て手前。街の真ん中から 75 マスまで、z 110 まで）は、今ある樹木の Prefab（広葉樹 Tree01・針葉樹 Conifer01・少しの BlossomTree01。風で揺れる）。
    /// - ★遠くは、揺らさない軽い形（木の頭のまとまりを、丸い塊（広葉樹）と、とがった円すい（針葉樹）のメッシュにし、60 マス四方の区画ごとに1つのメッシュにまとめる）。絵は Codex の森の頭の原案。
    ///   いちばん遠い尾根も同じ形で並べ、木の頭の輪郭が、空との境に出る（かすみ F1 で空の色に近づく）。
    /// - 森の縁は、木をまばらにし（丘の高さで、置く割合を下げる）、低い木（Shrub01）と草地へ移る。
    /// - 森の地面の小物：岩・倒れた木・切り株・シダ（Codex の原案。十字に組んだ2枚の板）。
    /// - 森の中へ入る小道：街の北から、丘の上の見晴らしの場所まで（砂利の道、急な所は石の段、見晴らしの場所に敷石・ベンチ・街灯）。
    /// - ★本数は 3段（少ない・中くらい・多い）。子の親を分けて置き、親のあり・なしで切り替える（重さを測るため）。
    /// </summary>
    public static class SeaTownForest
    {
        static SeaElevation E;
        public static readonly List<(Vector3 p, string kind)> Placed = new List<(Vector3, string)>();
        public static readonly List<Vector2> PathPts = new List<Vector2> { new Vector2(8, 57.5f), new Vector2(6.5f, 65), new Vector2(12, 72), new Vector2(6, 80), new Vector2(10, 88), new Vector2(3.5f, 96), new Vector2(0.5f, 104), new Vector2(-3, 111.5f) };
        const float Dot = 1f / 128f;

        public const string TreesCsv = "Assets/PixelCity/Settings/SeaTown_Trees.csv";
        /// <summary>点検用：作った時の木と小物の根元の位置（SeaTown_Trees.csv）。</summary>
        public static List<(Vector3 p, string kind)> RecomputePlacedForChecks(SeaElevation e) { var l = new List<(Vector3, string)>(); if (!System.IO.File.Exists(TreesCsv)) return l; foreach (var line in System.IO.File.ReadAllLines(TreesCsv).Skip(1)) { var c = line.Split(','); l.Add((new Vector3(float.Parse(c[0]), float.Parse(c[1]), float.Parse(c[2])), c[3])); } return l; }
        public static float PathDistPublic(float x, float z) => PathDist(new Vector2(x, z));
        static float PathDist(Vector2 q)
        {
            float best = 1e9f;
            for (int i = 1; i < PathPts.Count; i++) { var a = PathPts[i - 1]; var ab = PathPts[i] - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude); best = Mathf.Min(best, (q - (a + ab * t)).magnitude); }
            return Mathf.Min(best, (q - PathPts[PathPts.Count - 1]).magnitude - 1.6f);
        }

        public static string Build(Transform parent, string folder, UnityEngine.SceneManagement.Scene scene, SeaElevation e)
        {
            E = e; Placed.Clear(); var log = new List<string>();
            var root = new GameObject("森の丘（塊E）"); root.transform.SetParent(parent, false);
            var lv = new[] { "少ない", "中くらい", "多い" }.Select(n => { var g = new GameObject($"森の木（{n}）"); g.transform.SetParent(root.transform, false); return g.transform; }).ToArray();
            var rng = new System.Random(20261210);
            var prefabs = new[] { "Tree01", "Conifer01", "BlossomTree01", "Shrub01" }.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab")).ToArray();
            var canopy = new[] { "sea_canopy_broad", "sea_canopy_conifer", "sea_canopy_mixed" }.Select(t => CornerBuilder.Lit($"M_Sea_{t}", $"SeaTown/{t}.png", Color.white, 0.05f)).ToArray();
            // 遠くの木の形（区画・段ごとのメッシュ）
            var far = new Dictionary<(int cx, int cz, int lvl), (List<Vector3> v, List<Vector3> n, List<Vector2> uv, Dictionary<int, List<int>> t)>();
            int near = 0, farN = 0, shrubs = 0;
            float Slope(float x, float z) { float gx = SeaTownBuilder.Hg(x + 0.5f, z) - SeaTownBuilder.Hg(x - 0.5f, z), gz = SeaTownBuilder.Hg(x, z + 0.5f) - SeaTownBuilder.Hg(x, z - 0.5f); return Mathf.Sqrt(gx * gx + gz * gz); }
            bool Free(float x, float z, float r)
            {
                var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) < E.At(s).half + 1.1 + r) return false;   // 川と岸
                if (E.CoastDistance(x, z) < SeaTownCoast.BeachOut + 0.5) return false;                              // 海と砂浜
                if (PathDist(new Vector2(x, z)) < 0.9f + r) return false;                                           // 森の小道
                if (SeaTownBuilder.RoadDistPublic(x, z) < 0.5f + r) return false;                                   // 道
                if (x > -22 && x < 59 && z > -22 && z < 58) return false;                                           // 街（芝生の升）
                return true;
            }
            for (float x = SeaTownBuilder.GX0 + 2; x < SeaTownBuilder.GX1 - 2; x += 2.2f)
                for (float z = 52; z < SeaTownBuilder.GZ1 - 2; z += 2.2f)
                {
                    float px = x + (float)(rng.NextDouble() - 0.5) * 1.9f, pz = z + (float)(rng.NextDouble() - 0.5) * 1.9f;
                    double hills = E.Hills(px, pz); float w = (float)SeaElevation.Smooth(0.8, 6.0, hills);
                    double r0 = rng.NextDouble(), rk = rng.NextDouble(), rs = rng.NextDouble();
                    if (w <= 0.02f || r0 > w) { if (w > 0.03f && w < 0.4f && rs < 0.18 && Free(px, pz, 0.3f)) PutPrefab(prefabs[3], lv[0], px, pz, (float)rs * 360f, 0.9f + (float)rk * 0.4f, "森の縁の低い木", ref shrubs); continue; }
                    if (Slope(px, pz) > 1.1f || !Free(px, pz, 0.4f)) continue;
                    int level = rk < 0.5 ? 0 : rk < 0.75 ? 1 : 2;
                    bool conifer = rng.NextDouble() < 0.25 + 0.4 * SeaElevation.Smooth(15, 35, E.Ground(px, pz));
                    float dTown = new Vector2(px - 18.5f, pz - 18f).magnitude;
                    float scale = 0.85f + (float)rng.NextDouble() * 0.5f;
                    if ((dTown < 75 && pz < 110) || PathDist(new Vector2(px, pz)) < 14f) // 近い斜面と、森の小道のまわりは、今の樹木（近くで見ても形が分かる）
                    {
                        var pf = conifer ? prefabs[1] : (rng.NextDouble() < 0.08 ? prefabs[2] : prefabs[0]);
                        PutPrefab(pf, lv[level], px, pz, (float)rng.NextDouble() * 360f, scale, conifer ? "森の針葉樹" : "森の広葉樹", ref near);
                    }
                    else
                    {
                        var key = ((int)Mathf.Floor((px - SeaTownBuilder.GX0) / 60f), (int)Mathf.Floor(pz / 60f), level);
                        if (!far.TryGetValue(key, out var mb)) { mb = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new Dictionary<int, List<int>>()); far[key] = mb; }
                        int mi = conifer ? 1 : (rng.NextDouble() < 0.3 ? 2 : 0);
                        if (!mb.t.ContainsKey(mi)) mb.t[mi] = new List<int>();
                        float y = SeaTownBuilder.Hg(px, pz) - 0.05f;
                        if (conifer) Cone(mb.v, mb.n, mb.uv, mb.t[mi], new Vector3(px, y, pz), 0.55f * scale, 2.6f * scale, (float)rng.NextDouble() * 6f);
                        else Blob(mb.v, mb.n, mb.uv, mb.t[mi], new Vector3(px, y, pz), 0.85f * scale, 2.3f * scale, (float)rng.NextDouble() * 6f);
                        Placed.Add((new Vector3(px, y + 0.05f, pz), conifer ? "遠くの針葉樹" : "遠くの広葉樹")); farN++;
                    }
                }
            int meshes = 0, farTris = 0;
            foreach (var kv in far)
            {
                var (v, n, uv, t) = kv.Value; var mesh = new Mesh { name = $"FarForest_{kv.Key.cx}_{kv.Key.cz}_{kv.Key.lvl}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); var keys = t.Keys.OrderBy(k => k).ToArray(); mesh.subMeshCount = keys.Length;
                for (int i = 0; i < keys.Length; i++) { mesh.SetTriangles(t[keys[i]], i); farTris += t[keys[i]].Count / 3; }
                mesh.RecalculateBounds(); mesh.RecalculateTangents(); AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}_Mesh.asset");
                var go = new GameObject($"遠くの木の形 {kv.Key.cx},{kv.Key.cz}"); go.transform.SetParent(lv[kv.Key.lvl], false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = keys.Select(k => canopy[k]).ToArray(); meshes++;
            }
            log.Add($"近い斜面の木（Prefab。風で揺れる）{near}、遠くの木の形 {farN}（区画のメッシュ {meshes}、三角形 {farTris}）、森の縁の低い木 {shrubs}");
            log.Add(Props(root.transform, folder, rng));
            log.Add(PathAndLookout(root.transform, folder, scene));
            // 点検のため、木の根元の位置の一覧を書き出す（遠くの木の形はメッシュにまとめるため）
            System.IO.File.WriteAllLines(TreesCsv, new[] { "x,y,z,kind" }.Concat(Placed.Select(p => $"{p.p.x:F3},{p.p.y:F3},{p.p.z:F3},{p.kind}")), new System.Text.UTF8Encoding(false)); AssetDatabase.ImportAsset(TreesCsv);
            return string.Join("、", log);
        }

        static void PutPrefab(GameObject pf, Transform parent, float x, float z, float yaw, float scale, string label, ref int count)
        {
            if (pf == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            float y = SeaTownBuilder.Hg(x, z);
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, yaw, 0)); go.transform.localScale = Vector3.one * scale; go.name = label;
            Placed.Add((new Vector3(x, y, z), label)); count++;
        }

        /// <summary>広葉樹の頭のまとまり（丸い塊。8角、4段）。</summary>
        static void Blob(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 b, float r, float h, float rot)
        {
            const int S = 8; float[] hs = { 0.32f, 0.5f, 0.78f, 0.95f }; float[] rs = { 0.55f, 1f, 0.82f, 0.38f };
            int baseI = v.Count;
            for (int k = 0; k < hs.Length; k++)
                for (int i = 0; i <= S; i++)
                {
                    float a = rot + i * Mathf.PI * 2f / S, wob = 1f + 0.12f * Mathf.Sin(a * 3f + rot);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var p = b + dir * (r * rs[k] * wob) + Vector3.up * (h * hs[k]);
                    v.Add(p); n.Add((dir * 0.8f + Vector3.up * (k / 3f + 0.2f)).normalized); uv.Add(new Vector2(i * r * 2f * Mathf.PI / S, h * hs[k]));
                }
            for (int k = 0; k + 1 < hs.Length; k++)
                for (int i = 0; i < S; i++) { int a0 = baseI + k * (S + 1) + i, a1 = a0 + 1, b0 = a0 + S + 1, b1 = b0 + 1; t.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); }
            int top = v.Count; v.Add(b + Vector3.up * h); n.Add(Vector3.up); uv.Add(new Vector2(0, h));
            int last = baseI + (hs.Length - 1) * (S + 1); for (int i = 0; i < S; i++) t.AddRange(new[] { last + i, top, last + i + 1 });
        }

        /// <summary>針葉樹（とがった円すい。6角、2段）。</summary>
        static void Cone(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, Vector3 b, float r, float h, float rot)
        {
            const int S = 6; float[] hs = { 0.18f, 0.55f }; float[] rs = { 1f, 0.6f };
            int baseI = v.Count;
            for (int k = 0; k < hs.Length; k++)
                for (int i = 0; i <= S; i++)
                {
                    float a = rot + i * Mathf.PI * 2f / S; var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(b + dir * (r * rs[k]) + Vector3.up * (h * hs[k])); n.Add((dir + Vector3.up * 0.6f).normalized); uv.Add(new Vector2(i * r * 2f * Mathf.PI / S, h * hs[k]));
                }
            for (int i = 0; i < S; i++) { int a0 = baseI + i, a1 = a0 + 1, b0 = a0 + S + 1, b1 = b0 + 1; t.AddRange(new[] { a0, b0, a1, a1, b0, b1 }); }
            int top = v.Count; v.Add(b + Vector3.up * h); n.Add(Vector3.up); uv.Add(new Vector2(0, h));
            int last = baseI + (S + 1); for (int i = 0; i < S; i++) t.AddRange(new[] { last + i, top, last + i + 1 });
        }

        /// <summary>森の地面の小物：岩・倒れた木・切り株・シダ（十字に組んだ2枚の板）。近い斜面だけ。</summary>
        static string Props(Transform parent, string folder, System.Random rng)
        {
            var specs = new[] { ("sea_prop_rock", 80, 48, "岩"), ("sea_prop_log", 120, 28, "倒れた木"), ("sea_prop_stump", 56, 40, "切り株"), ("sea_prop_fern", 72, 52, "シダ") };
            var mats = specs.Select(s => PixelAssetUtil.EnsureCutoutMaterial($"M_Sea_{s.Item1}", $"SeaTown/{s.Item1}.png", 0.1f, 0.5f)).ToArray();
            var g = new SchoolC3.MB(); int n = 0;
            for (int i = 0; i < 400 && n < 90; i++)
            {
                float x = -40 + (float)rng.NextDouble() * 110, z = 60 + (float)rng.NextDouble() * 45;
                double hills = E.Hills(x, z); if (hills < 1.5) continue;
                var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) < E.At(s).half + 0.8) continue; if (PathDist(new Vector2(x, z)) < 0.7f) continue;
                int k = rng.Next(specs.Length); var (tex, w, h, label) = specs[k]; float ww = w * Dot, hh = h * Dot, y = SeaTownBuilder.Hg(x, z) - 0.02f, yaw = (float)rng.NextDouble() * Mathf.PI;
                foreach (float a in new[] { yaw, yaw + Mathf.PI * 0.5f })
                {
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var nrm = new Vector3(-dir.z, 0, dir.x); var c = new Vector3(x, y + hh * 0.5f, z);
                    g.Decal(mats[k], c, dir * ww, Vector3.up * hh, nrm); g.Decal(mats[k], c, -dir * ww, Vector3.up * hh, -nrm);
                }
                Placed.Add((new Vector3(x, y, z), label)); n++;
            }
            var (mesh, ms) = g.Save($"{folder}/ForestProps_Mesh.asset");
            var go = new GameObject("森の地面の小物（岩・倒れた木・切り株・シダ）"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = ms;
            return $"森の地面の小物 {n}";
        }

        /// <summary>森の中へ入る小道と、丘の上の見晴らしの場所。</summary>
        static string PathAndLookout(Transform parent, string folder, UnityEngine.SceneManagement.Scene scene)
        {
            var gravel = SeaTownBuilder.Mat(SeaTownBuilder.Cls.Gravel); var stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat"); var paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            var g = new SchoolC3.MB(); int steps = 0; float len = 0;
            const float hw = 0.32f;
            for (int i = 1; i < PathPts.Count; i++)
            {
                var a = PathPts[i - 1]; var b = PathPts[i]; float L = (b - a).magnitude; var d = (b - a) / L; var nn = new Vector2(-d.y, d.x); len += L;
                int seg = Mathf.CeilToInt(L / 0.25f);
                for (int k = 0; k < seg; k++)
                {
                    var p0 = a + d * (L * k / seg); var p1 = a + d * (L * (k + 1) / seg);
                    Vector3 P(Vector2 q) => new Vector3(q.x, SeaTownBuilder.Hg(q.x, q.y) + 0.012f, q.y);
                    var c0 = P(p0 - nn * hw); var c1 = P(p1 - nn * hw); var c2 = P(p1 + nn * hw); var c3 = P(p0 + nn * hw);
                    int s = g.S(gravel); g.b.AddQuadFacing(s, c0, c1, c2, c3, new Vector2(c0.x, c0.z), new Vector2(c1.x, c1.z), new Vector2(c2.x, c2.z), new Vector2(c3.x, c3.z), Vector3.up);
                    // 急な所（勾配 12% より急）は、石の段の縁（道を横切る細い石）
                    float rise = Mathf.Abs(SeaTownBuilder.Hg(p1.x, p1.y) - SeaTownBuilder.Hg(p0.x, p0.y)) / (L / seg);
                    if (rise > 0.12f && k % 2 == 0)
                    {
                        var q = P(p0); var right = new Vector3(nn.x, 0, nn.y) * (hw + 0.02f); var fwd = new Vector3(d.x, 0, d.y) * 0.035f; var c = new Vector3(q.x, 0, q.z);
                        int ss = g.S(stone); var pts = new[] { c - right - fwd, c + right - fwd, c + right + fwd, c - right + fwd };
                        for (int j = 0; j < 4; j++) { var e0 = pts[j]; var e1 = pts[(j + 1) % 4]; var en = ((e0 + e1) * 0.5f - c).normalized; g.b.AddQuadFacing(ss, new Vector3(e0.x, q.y - 0.03f, e0.z), new Vector3(e1.x, q.y - 0.03f, e1.z), new Vector3(e1.x, q.y + 0.03f, e1.z), new Vector3(e0.x, q.y + 0.03f, e0.z), new Vector2(0, 0), new Vector2(0.1f, 0), new Vector2(0.1f, 0.06f), new Vector2(0, 0.06f), en); }
                        g.b.AddQuadFacing(ss, new Vector3(pts[0].x, q.y + 0.03f, pts[0].z), new Vector3(pts[1].x, q.y + 0.03f, pts[1].z), new Vector3(pts[2].x, q.y + 0.03f, pts[2].z), new Vector3(pts[3].x, q.y + 0.03f, pts[3].z), new Vector2(pts[0].x, pts[0].z), new Vector2(pts[1].x, pts[1].z), new Vector2(pts[2].x, pts[2].z), new Vector2(pts[3].x, pts[3].z), Vector3.up);
                        steps++;
                    }
                }
            }
            // 見晴らしの場所：敷石の台（2×2 マス。いちばん高い所の高さ、低い側に石積み）、ベンチ、街灯
            var top = PathPts[PathPts.Count - 1]; float hmax = float.MinValue, hmin = float.MaxValue;
            for (float dx = -1; dx <= 1; dx += 0.25f) for (float dz = -1; dz <= 1; dz += 0.25f) { float h = SeaTownBuilder.Hg(top.x + dx, top.y + dz); hmax = Mathf.Max(hmax, h); hmin = Mathf.Min(hmin, h); }
            float py = hmax + 0.02f;
            {
                int s = g.S(paving); var a0 = new Vector3(top.x - 1, py, top.y - 1); var a1 = new Vector3(top.x - 1, py, top.y + 1); var a2 = new Vector3(top.x + 1, py, top.y + 1); var a3 = new Vector3(top.x + 1, py, top.y - 1);
                g.b.AddQuadFacing(s, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), Vector3.up);
                int ss = g.S(stone);
                foreach (var (p, q, nrm) in new[] { (a0, a1, Vector3.left), (a1, a2, Vector3.forward), (a2, a3, Vector3.right), (a3, a0, Vector3.back) })
                    g.b.AddQuadFacing(ss, new Vector3(p.x, hmin - 0.1f, p.z), new Vector3(q.x, hmin - 0.1f, q.z), new Vector3(q.x, py, q.z), new Vector3(p.x, py, p.z), new Vector2(0, hmin), new Vector2(2, hmin), new Vector2(2, py), new Vector2(0, py), nrm);
            }
            var (mesh, ms) = g.Save($"{folder}/ForestPath_Mesh.asset");
            var go = new GameObject("森の中へ入る小道と見晴らしの場所"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = ms;
            var lamps = new List<GameObject>();
            var toTown = (new Vector2(18.5f, 18f) - top).normalized; float yaw = Mathf.Atan2(toTown.x, toTown.y) * Mathf.Rad2Deg;
            foreach (var (pf, off, label) in new[] { ("Bench01_C3", new Vector2(0.3f, -0.5f), "見晴らしのベンチ"), ("StreetLamp01_C3", new Vector2(-0.7f, 0.6f), "見晴らしの街灯") })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.transform); inst.name = label;
                inst.transform.SetPositionAndRotation(new Vector3(top.x + off.x, py + 0.012f, top.y + off.y), Quaternion.Euler(0, yaw, 0)); if (pf.StartsWith("StreetLamp")) lamps.Add(inst);
            }
            SeaTownCoast.AddLampLightsPublic(scene, lamps);
            return $"森の小道 {len * 4:F0}m（石の段 {steps}）、見晴らしの場所（海抜 {(py * 4 + SeaElevation.RefMeters):F0}m。ベンチ・街灯）";
        }
    }
}
