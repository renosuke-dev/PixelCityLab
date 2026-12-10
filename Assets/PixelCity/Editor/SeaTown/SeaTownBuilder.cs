using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊B）：海抜から作る地形の候補のシーン（★`Scenes/Candidates/NewTown_Sea.unity`）を作る。
    /// 土台：前の指示が終わったあとの標準の静止の街（StandardTown）に、塊F の学校と運動場（NewTown_F2 と同じ作り）を置いた物（TerrainF.Build）。
    /// TerrainF の川・丘・海・山は外し、海抜の関数（SeaElevation）から、地面・川の溝・水面を作る。
    /// - 街の地面（T2c_Ground・道の線・玄関の通路・学校の地面）：街の土地の高さ（Land）へ上げる。川の谷と海岸にかかる所（道を除く）と、芝生の升の外は捨て、下の地形が見える。
    /// - 地形（★1マスの格子。60マス四方の区画ごとの物）：海抜の地面（Ground）。場所で絵を変える（芝・草地・森の地面・森の土・岩・乾いた砂・濡れた砂）。境目は、隣の種類の絵を、網点で抜いた板で重ねて混ぜる（★標準の素材の重ね方）。
    /// - 川の溝（★川の中心の線に沿った帯のメッシュ）：川底・濡れた岸・砂利・岩・護岸（石の壁）。格子より細かく、設計の横の断面どおり。
    /// - 水面（塊B では仮。塊C・D で作り込む）：川の水面（中心の線に沿った帯）、海（0m）。
    /// - 建物・設備・自然物・車・人物・視点：高さに合わせる（高低差の候補と同じ決まり。建物は傾けない、低い側に基礎の石積み）。
    /// Unity の高さ＝（海抜 − 4.5m）÷4（SeaElevation.UnityY）。
    /// </summary>
    public static class SeaTownBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/NewTown_Sea.unity";
        public const string Folder = PixelAssetUtil.ModelFolder + "/SeaTown";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/SeaTown";
        public const string Root = "海抜の地形（2026-12-10）";
        const float RoadY = -0.03125f;
        public const float GX0 = -110, GX1 = 170, GZ0 = -120, GZ1 = 220, Chunk = 60;
        static readonly Rect Field = Rect.MinMaxRect(-20f, -20f, 57f, 56f); // T2c の芝生の升（TownShapeBuilder と同じ）

        [MenuItem("PixelCity/海抜の地形（2026-12-10）/候補のシーンを作る（NewTown_Sea。学校・地面・川の溝・水面）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        static SeaElevation E;
        /// <summary>道（車道・縁石・歩道・道の線）と車の高さ（学校の台地を含まない）。</summary>
        public static float Hr(float x, float z) => (float)SeaElevation.UnityY(E.RoadLand(x, z));
        /// <summary>街の芝・建物・街の中の物の高さ（学校の台地を含む）。</summary>
        public static float Hl(float x, float z) => (float)SeaElevation.UnityY(E.Land(x, z));
        public static float Hg(float x, float z) => (float)SeaElevation.UnityY(E.Ground(x, z));

        // ================= 地面の種類 =================
        public enum Cls { Lawn, Meadow, ForestFloor, ForestSoil, Rock, Sand, WetSand, Gravel, WetBank, RiverBed, Wall, Paving }
        static readonly string[] TexName = { null, "sea_meadow", "sea_forest_floor", "sea_forest_soil", "sea_rock", "sea_sand", "sea_wetsand", "sea_gravel", "sea_wetbank", "sea_riverbed", null, null };
        /// <summary>仮の色（Codex の原案がないとき）。</summary>
        static readonly Color32[] Placeholder = { new Color32(96, 132, 64, 255), new Color32(104, 130, 62, 255), new Color32(110, 86, 54, 255), new Color32(90, 70, 50, 255), new Color32(124, 120, 114, 255), new Color32(214, 198, 158, 255), new Color32(166, 150, 120, 255), new Color32(140, 132, 120, 255), new Color32(94, 84, 68, 255), new Color32(100, 96, 80, 255), new Color32(130, 126, 118, 255), new Color32(180, 170, 150, 255) };
        public static readonly List<string> PlaceholderUsed = new List<string>();

        static Material grassMat, wallMat, pavingMat;
        static readonly Dictionary<(Cls, int), Material> matCache = new Dictionary<(Cls, int), Material>();
        /// <summary>2026-12-10 海辺の町：地面の種類の素材（Mat）を、この候補を作らずに使うための準備（Build の中と同じ3つ）。</summary>
        public static void InitMaterials()
        {
            matCache.Clear();
            grassMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Grass.mat");
            wallMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            pavingMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
        }
        public static Material WallMaterial => wallMat;

        static string TexPath(Cls c)
        {
            if (c == Cls.Lawn) { var t = grassMat.GetTexture("_BaseMap"); return t != null ? AssetDatabase.GetAssetPath(t) : null; }
            if (c == Cls.Wall) { var t = wallMat.GetTexture("_BaseMap"); return t != null ? AssetDatabase.GetAssetPath(t) : null; }
            if (c == Cls.Paving) { var t = pavingMat.GetTexture("_BaseMap"); return t != null ? AssetDatabase.GetAssetPath(t) : null; }
            string p = $"{TexDir}/{TexName[(int)c]}.png";
            if (!File.Exists(p))
            {
                // 仮の色の面（Codex の原案がないとき）：色むらを少し付けた 128×128
                Directory.CreateDirectory(TexDir);
                var px = new Color32[128 * 128]; var rng = new System.Random((int)c * 77 + 5); var b = Placeholder[(int)c];
                for (int i = 0; i < px.Length; i++) { int v = rng.Next(-10, 11); px[i] = new Color32((byte)Mathf.Clamp(b.r + v, 0, 255), (byte)Mathf.Clamp(b.g + v, 0, 255), (byte)Mathf.Clamp(b.b + v, 0, 255), 255); }
                var tx = new Texture2D(128, 128, TextureFormat.RGBA32, false); tx.SetPixels32(px); File.WriteAllBytes(p, tx.EncodeToPNG()); Object.DestroyImmediate(tx);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                if (!PlaceholderUsed.Contains(TexName[(int)c])) PlaceholderUsed.Add(TexName[(int)c]);
            }
            return p;
        }

        /// <summary>density 0：その種類の地面の素材。25・50：網点で抜いた重ねる板の素材（4×4 の網点。1ドット単位）。</summary>
        public static Material Mat(Cls c, int density = 0)
        {
            if (matCache.TryGetValue((c, density), out var m) && m != null) return m;
            if (density == 0)
            {
                if (c == Cls.Lawn) m = grassMat; else if (c == Cls.Wall) m = wallMat; else if (c == Cls.Paving) m = pavingMat;
                else { string p = TexPath(c); m = CornerBuilder.Lit($"M_Sea_{TexName[(int)c]}", p.Substring(PixelAssetUtil.TextureFolder.Length + 1), c == Cls.Meadow ? new Color(0.82f, 1.0f, 0.72f) : Color.white, 0.05f); } // 草地は、街の芝の色へ寄せる（★）
            }
            else
            {
                string src = TexPath(c); string name = $"{(c == Cls.Lawn ? "sea_lawn" : c == Cls.Wall ? "sea_wall" : c == Cls.Paving ? "sea_paving" : TexName[(int)c])}_d{density}";
                string dst = $"{TexDir}/{name}.png";
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(src)); var px = t.GetPixels32(); int w = t.width, h = t.height; Object.DestroyImmediate(t);
                int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; bool on = bayer[(y % 4) * 4 + (x % 4)] < Mathf.RoundToInt(density * 16 / 100f); px[i].a = (byte)(on ? 255 : 0); }
                var o = new Texture2D(w, h, TextureFormat.RGBA32, false); o.SetPixels32(px); Directory.CreateDirectory(TexDir); File.WriteAllBytes(dst, o.EncodeToPNG()); Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(dst); if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
                m = PixelAssetUtil.EnsureCutoutMaterial($"M_Sea_{name}", dst.Substring(PixelAssetUtil.TextureFolder.Length + 1), 0.05f, 0.5f); if (c == Cls.Meadow) { m.SetColor("_BaseColor", new Color(0.82f, 1.0f, 0.72f)); EditorUtility.SetDirty(m); }
            }
            matCache[(c, density)] = m; return m;
        }

        /// <summary>その所の地面の種類の重み（川の溝の帯の外。地形の格子が使う）。</summary>
        public static float[] Weights(float x, float z)
        {
            var w = new float[12];
            double dc = E.CoastDistance(x, z);
            // 2026-12-10 塊D：波打ち際の濡れた砂 → 乾いた砂 → 草の生えた砂（砂に草地を重ねる）→ 堤防 → 遊歩道（敷石）→ 陸
            float wet = 1f - (float)SeaElevation.Smooth(1.0, 2.6, dc);
            float sandAll = dc < SeaElevation.WallDc ? (float)SeaElevation.Smooth(1.0, 2.6, dc) : 0f;
            float grassOnSand = sandAll * 0.48f * (float)SeaElevation.Smooth(4.2, 6.6, dc + 0.8 * (Noise(x * 0.4f, z * 0.4f) - 0.5));
            float sand = sandAll - grassOnSand;
            float prom = dc >= SeaElevation.WallDc && dc < SeaElevation.PromDc - 0.15 ? 1f : 0f;
            float land = Mathf.Max(0f, 1f - wet - sandAll - prom);
            w[(int)Cls.Paving] = prom;
            float hills = (float)E.Hills(x, z);
            float forest = (float)SeaElevation.Smooth(2.2, 7.0, hills + 2.5 * (Noise(x * 0.09f, z * 0.09f) - 0.5)); // 森の縁は、木が先に生え、地面の絵はゆっくり森の地面へ（線で切らない）
            float gx = Hg(x + 0.5f, z) - Hg(x - 0.5f, z), gz = Hg(x, z + 0.5f) - Hg(x, z - 0.5f); float slope = Mathf.Sqrt(gx * gx + gz * gz);
            float rock = (float)SeaElevation.Smooth(0.55, 0.9, slope) * Mathf.Max(forest, 0.3f);
            float dtown = Mathf.Sqrt((x - 18.5f) * (x - 18.5f) + (z - 18f) * (z - 18f));
            float lawnW = 1f - (float)SeaElevation.Smooth(30, 95, dtown + 14f * (Noise(x * 0.05f, z * 0.05f) - 0.5f));
            float noise = 0.65f * Noise(x * 0.18f, z * 0.18f) + 0.35f * Noise(x * 0.5f + 13f, z * 0.5f - 7f);
            float soil = (float)SeaElevation.Smooth(0.62, 0.78, noise);
            w[(int)Cls.WetSand] = wet; w[(int)Cls.Sand] = sand;
            float rest = land * (1 - rock);
            w[(int)Cls.Rock] = land * rock;
            w[(int)Cls.ForestFloor] = rest * forest * (1 - soil); w[(int)Cls.ForestSoil] = rest * forest * soil;
            w[(int)Cls.Lawn] = rest * (1 - forest) * lawnW; w[(int)Cls.Meadow] = rest * (1 - forest) * (1 - lawnW) + grassOnSand;
            return w;
        }
        /// <summary>なめらかな乱数（格子の点の乱数を、なめらかにつなぐ。0〜1）。</summary>
        public static float Noise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z); float fx = x - xi, fz = z - zi;
            float H(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; }
            float sx = fx * fx * (3 - 2 * fx), sz = fz * fz * (3 - 2 * fz);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi), H(xi + 1, zi), sx), Mathf.Lerp(H(xi, zi + 1), H(xi + 1, zi + 1), sx), sz);
        }
        public static (Cls a, Cls b, float share) TopTwo(float[] w)
        {
            int a = 0; for (int i = 1; i < w.Length; i++) if (w[i] > w[a]) a = i;
            int b = a == 0 ? 1 : 0; for (int i = 0; i < w.Length; i++) if (i != a && w[i] > w[b]) b = i;
            float s = w[a] + w[b]; return ((Cls)a, (Cls)b, s > 0 ? w[b] / s : 0f);
        }

        // ================= メッシュを組む補助 =================
        static readonly Dictionary<Material, Vector2> uvScale = new Dictionary<Material, Vector2>();
        /// <summary>2026-12-10：UV の倍率（PixelAssetUtil.UvScaleFor。テクスチャの密度の決まり）。街の地面の芝と同じ倍率になる。</summary>
        static Vector2 Scale(Material m) { if (!uvScale.TryGetValue(m, out var s)) { s = PixelAssetUtil.UvScaleFor(m); uvScale[m] = s; } return s; }
        sealed class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> tri = new Dictionary<Material, List<int>>();
            public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3? normal = null, Vector2[] uvs = null)
            {
                if (!tri.TryGetValue(m, out var t)) { t = new List<int>(); tri[m] = t; }
                int i0 = v.Count; var nn = normal ?? Vector3.Cross(b - a, c - a).normalized; if (nn.y < 0 && normal == null) nn = -nn;
                foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(nn); }
                var sc = Scale(m); if (uvs != null) uv.AddRange(uvs.Select(q => Vector2.Scale(q, sc))); else { uv.Add(Vector2.Scale(new Vector2(a.x, a.z), sc)); uv.Add(Vector2.Scale(new Vector2(b.x, b.z), sc)); uv.Add(Vector2.Scale(new Vector2(c.x, c.z), sc)); uv.Add(Vector2.Scale(new Vector2(d.x, d.z), sc)); }
                // 表（Cross(p1−p0, p2−p0) の向き）を、法線の向きへ
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) >= 0) t.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                else t.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }
            public int Tris => tri.Values.Sum(l => l.Count) / 3;
            public GameObject Save(Transform parent, string name, string asset, bool shadows = true)
            {
                var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(asset), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var mats = tri.Keys.ToArray(); mesh.subMeshCount = mats.Length; for (int i = 0; i < mats.Length; i++) mesh.SetTriangles(tri[mats[i]], i);
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                var ex = AssetDatabase.LoadAssetAtPath<Mesh>(asset); if (ex != null) { EditorUtility.CopySerialized(mesh, ex); Object.DestroyImmediate(mesh); mesh = ex; } else AssetDatabase.CreateAsset(mesh, asset);
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
                if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
        }

        // ================= 道の帯（地形を下げる所） =================
        static List<(List<Vector2> p, float[] s, float c0, float c1, float wl, float wr, Rect box)> roads;
        static void PrepareRoads(TownShapeBuilder.Built B)
        {
            roads = new List<(List<Vector2>, float[], float, float, float, float, Rect)>();
            for (int k = 0; k < B.polys.Count; k++)
            {
                var r = B.L.roads[k]; var poly = B.polys[k];
                var box = Rect.MinMaxRect(poly.p.Min(q => q.x) - 3f, poly.p.Min(q => q.y) - 3f, poly.p.Max(q => q.x) + 3f, poly.p.Max(q => q.y) + 3f);
                roads.Add((poly.p, poly.s, B.cut0[k], B.cut1[k], r.HalfLane + r.Side(true), r.HalfLane + r.Side(false), box));
            }
        }
        /// <summary>点検のための準備（海抜の関数と道の帯）。</summary>
        public static void PrepareForChecks(SeaElevation e, TownShapeBuilder.Built B) { E = e; PrepareRoads(B); }
        public static float RoadDistPublic(float x, float z) => RoadDist(x, z);
        /// <summary>道の帯の外の端からの距離（帯の中は 0。近くに道がなければ 99）。</summary>
        static float RoadDist(float x, float z)
        {
            var q = new Vector2(x, z); float best = 99f;
            foreach (var rd in roads)
            {
                if (!rd.box.Contains(q)) continue;
                for (int j = 1; j < rd.p.Count; j++)
                {
                    var a = rd.p[j - 1]; var ab = rd.p[j] - a; float L = ab.magnitude; if (L < 1e-5f) continue; var d = ab / L;
                    float t = Vector2.Dot(q - a, d); if (t < -1f || t > L + 1f) continue;
                    float s = rd.s[j - 1] + Mathf.Clamp(t, 0, L); if (s < rd.c0 - 0.5f || s > rd.c1 + 0.5f) continue;
                    float lat = d.x * (q.y - a.y) - d.y * (q.x - a.x);
                    float out_ = lat >= 0 ? lat - rd.wl : -lat - rd.wr; best = Mathf.Min(best, Mathf.Max(0f, out_));
                }
            }
            return best;
        }
        /// <summary>街の芝の高さ：道の帯の外の端から 0.1〜0.9 で、道の高さから街の土地（学校の台地を含む）の高さへ（芝が歩道の上に出ない）。</summary>
        public static float Hgrass(float x, float z) { float hr = Hr(x, z), hl = Hl(x, z); if (hl - hr < 0.001f) return hl; return hr + (hl - hr) * (float)SeaElevation.Smooth(0.1, 0.9, RoadDist(x, z)); }
        /// <summary>道の帯の中（横の端から margin まで）なら true。</summary>
        static bool OnRoad(float x, float z, float margin)
        {
            var q = new Vector2(x, z);
            foreach (var rd in roads)
            {
                if (!rd.box.Contains(q)) continue;
                for (int j = 1; j < rd.p.Count; j++)
                {
                    var a = rd.p[j - 1]; var ab = rd.p[j] - a; float L = ab.magnitude; if (L < 1e-5f) continue; var d = ab / L;
                    float t = Vector2.Dot(q - a, d); if (t < -margin || t > L + margin) continue;
                    float s = rd.s[j - 1] + t; if (s < rd.c0 - margin || s > rd.c1 + margin) continue;
                    float lat = d.x * (q.y - a.y) - d.y * (q.x - a.x);
                    if (lat < rd.wl + margin && lat > -(rd.wr + margin)) return true;
                }
            }
            return false;
        }

        // ================= 作る =================
        public static string Build()
        {
            var log = new List<string>(); PlaceholderUsed.Clear(); matCache.Clear();
            E = new SeaElevation();
            foreach (var f in new[] { Folder, TexDir }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f));
            // 前に作ったメッシュは消してから作る（読み込み済みのメッシュへ CopySerialized で上書きすると、画面に出すデータが前のまま残り、小メッシュとマテリアルの組がずれて写った）
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Folder })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            grassMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Grass.mat");
            wallMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            pavingMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            // ---- 土台：標準の静止の街に、塊F の学校（NewTown_F2 と同じ）。TerrainF の川・丘・海・山は外す ----
            TerrainF.ReusePrefabs = true;
            try { log.Add(TerrainF.Build(StandardTownC3.ScenePath, ScenePath, true).Split('\n').Last()); } finally { TerrainF.ReusePrefabs = false; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var top = scene.GetRootGameObjects().First(g => g.name == "学校・川・丘・海・山");
            foreach (var n in new[] { "川", "丘", "海", "山" }) { var t = top.transform.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
            foreach (var ws in top.GetComponents<PixelCity.LookTest.WaterScroll>()) Object.DestroyImmediate(ws);
            top.name = "学校と運動場（塊F）";
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c()); PrepareRoads(B); SeaTownRiver.Prepare(E, B);
            bool InCorridor(float x, float z, float extra) { var (s, d, _, _, _) = E.Nearest(x, z); return Math.Abs(d) < E.RiverReach(s, z) + extra; }
            // 川の谷・海岸にかかる、外周の物を外す
            int removed = 0;
            foreach (var rn in new[] { "自然物", "設備", "T2cDecor" })
            {
                var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rn); if (r == null) continue;
                foreach (Transform t in r.transform.Cast<Transform>().ToList())
                {
                    if (t.name.StartsWith("Chunk")) continue;
                    var p = t.position; if (InCorridor(p.x, p.z, 0.3f) || E.CoastDistance(p.x, p.z) < 8.8) { Object.DestroyImmediate(t.gameObject); removed++; }
                }
            }
            log.Add($"川の谷と海岸にかかる外周の物を外した：{removed}");

            // ---- 街の地面：街の土地の高さへ。川の谷・海岸・芝生の升の外（道を除く）は捨てる ----
            var cutX = new List<float>(); var cutZ = new List<float>();
            for (float x = Field.xMin + 0.5f; x <= Field.xMax; x += 1f) if (x > 34f || x < 2f) cutX.Add(x); // 川の谷（東）と海岸（南西）のそばだけ、0.5 おき
            for (float z = Field.yMin + 0.5f; z <= Field.yMax; z += 1f) if (z < 2f) cutZ.Add(z);
            int meshes = 0, tIn = 0, tOut = 0;
            var groundRoots = new[] { "T2c_Ground", "T2c_RoadLines", "玄関の通路" };
            var groundRenderers = new List<MeshRenderer>();
            foreach (var g in scene.GetRootGameObjects().Where(g => groundRoots.Contains(g.name))) groundRenderers.AddRange(g.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>(true)) if (PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject) == null && r.GetComponent<MeshFilter>() != null) groundRenderers.Add(r);
            foreach (var r in groundRenderers.Distinct())
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                bool RoadLike(int s) => s < mats.Length && mats[s] != null && RoadLikeName(mats[s].name);
                var m = HeightMesh.Displace(mf.sharedMesh, r.transform.localToWorldMatrix, s => RoadLike(s) ? (Func<float, float, float>)Hr : Hgrass, 1f, cutX,
                    (s, c) => RoadLike(s) ? SeaTownRiver.UnderDeck(c.x, c.z, 0.3f) : (!Field.Contains(new Vector2(c.x, c.z)) || InCorridor(c.x, c.z, -0.3f) || E.CoastDistance(c.x, c.z) < 8.2),
                    out int a, out int b, null, cutZ, null);
                tIn += a; tOut += b;
                string path = $"{Folder}/{SafeName(r.transform)}_{meshes}_Mesh.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; } else AssetDatabase.CreateAsset(m, path);
                mf.sharedMesh = m; meshes++;
            }
            log.Add($"街の地面のメッシュ {meshes}（三角形 {tIn} → {tOut}）");

            // ---- 地形・川の溝・水面 ----
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            log.Add(BuildTerrain(root.transform));
            log.Add(BuildRiverBed(root.transform));
            log.Add(BuildWater(root.transform));
            log.Add(SeaTownRiver.BuildWater(root.transform, Folder));
            log.Add(SeaTownRiver.BuildBridges(root.transform, Folder));
            log.Add(SeaTownCoast.Build(root.transform, Folder, scene, E));
            log.Add(SeaTownForest.Build(root.transform, Folder, scene, E));

            // ---- 建物・物・視点を、高さに合わせる ----
            log.Add(LiftObjects(scene, top.transform));
            log.Add(TownEffectsBuilder.BuildWindowLights(StandardTownBuilder.Town, "NewTownSea"));
            log.Add(PropGlowsC3.Build(scene, true));
            int nv = 0;
            foreach (var views in Object.FindObjectsByType<PixelCity.LookTest.NewTownViews>(FindObjectsSortMode.None))
            {
                foreach (var lv in views.views) if (!lv.rigOverview && !lv.rigStreet) { lv.focus.y += Hr(lv.focus.x, lv.focus.z); nv++; }
                EditorUtility.SetDirty(views);
            }
            foreach (var rig in Object.FindObjectsByType<CameraRig>(FindObjectsSortMode.None)) { var hp = rig.homeFocus; rig.homeFocus = new Vector3(hp.x, hp.y + Hr(hp.x, hp.z), hp.z); var rp = rig.transform.position; rig.transform.position = new Vector3(rp.x, rp.y + Hr(rp.x, rp.z), rp.z); EditorUtility.SetDirty(rig); }
            log.Add($"視点の注視点を道の高さへ：{nv}");
            if (PlaceholderUsed.Count > 0) log.Add("仮の色の絵：" + string.Join("、", PlaceholderUsed));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        static bool RoadLikeName(string n) => new[] { "Road", "Sidewalk", "Curb", "Paving", "RoadPaint", "Crossing", "Line", "StoneBlock" }.Any(k => n.Contains(k)) && !n.Contains("Grass");
        static string SafeName(Transform t) => new string(t.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        // ================= 地形の格子 =================
        static string BuildTerrain(Transform parent)
        {
            var go = new GameObject("地形（海抜の地面）"); go.transform.SetParent(parent, false);
            int nx = (int)(GX1 - GX0), nz = (int)(GZ1 - GZ0);
            var hy = new float[(nx + 1) * (nz + 1)];
            int cells = 0, overlays = 0, tris = 0, chunks = 0, under = 0;
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
                {
                    float x = GX0 + i, z = GZ0 + j; float y = Hg(x, z);
                    var (s, d, _, _, _) = E.Nearest(x, z); float ad = (float)Math.Abs(d); var (_, half) = E.At(s);
                    float strip = StripReach(s);
                    if (ad < strip && s > 0.3 && s < E.MouthS + 7.7) y -= 0.04f; // 川の溝の帯の下（帯が覆う）
                    else { double dcv = E.CoastDistance(x, z); if (dcv < SeaTownCoast.BeachOut && dcv > SeaTownCoast.BeachIn) y -= 0.03f; } // 砂浜の帯の下
                    if (Field.Contains(new Vector2(x, z)))
                    {
                        float reach = (float)E.RiverReach(s, z); double dc = E.CoastDistance(x, z);
                        float low = Mathf.Max((float)SeaElevation.Smooth(reach - 0.6, reach - 0.2, ad), (float)SeaElevation.Smooth(7.9, 8.25, dc));
                        y -= 0.02f * low; // 街の芝と重なる所は、少し下（街の芝が上）
                    }
                    float rdist = RoadDist(x, z); if (rdist < 1.2f) y = Mathf.Min(y, Hr(x, z) + RoadY - 0.012f + Mathf.Max(0f, rdist - 0.2f) * 0.05f); // 道の帯の下と、そのまわり 1.2（格子の線が道の端の上に出ないように）
                    if (SeaTownForest.PathDistPublic(x, z) < 1.0f) y = Mathf.Min(y, Hg(x, z) - 0.04f); // 森の小道の下
                    hy[j * (nx + 1) + i] = y;
                }
            for (float cx = GX0; cx < GX1; cx += Chunk) for (float cz = GZ0; cz < GZ1; cz += Chunk)
                {
                    var mb = new MB();
                    for (float x = cx; x < Mathf.Min(GX1, cx + Chunk); x += 1f) for (float z = cz; z < Mathf.Min(GZ1, cz + Chunk); z += 1f)
                        {
                            float mx = x + 0.5f, mz = z + 0.5f; var cen = new Vector2(mx, mz);
                            double dc = E.CoastDistance(mx, mz); if (dc < -10) continue; // 深い海の底（水面が覆う）
                            if (dc < SeaTownCoast.BeachOut - 0.4 && dc > SeaTownCoast.BeachIn + 0.4 && !SeaTownCoast.RiverStripAt(E, mx, mz, 1.2f)) continue; // 砂浜の帯が覆う（川の溝の帯のそばは、格子も残す（すき間をふさぐ））
                            var (s, d, _, _, _) = E.Nearest(mx, mz); float ad = (float)Math.Abs(d);
                            if (ad < StripReach(s) - 0.7f && s > 0.3 && s < E.MouthS + 7.7) continue; // 川の溝の帯が覆う（線の両端の先は、帯がない）
                            if (Field.Contains(cen) && !(ad < E.RiverReach(s, mz) + 0.3 || dc < 8.8))
                            {
                                // 街の芝が覆う所：5cm 下に、下敷きの芝（街の地面の細いすき間をふさぐ。標準の街の地面にも、道の曲がった縁と芝の升の間に、細いすき間がある）
                                int ii = (int)(x - GX0), jj = (int)(z - GZ0); var dn = Vector3.down * 0.05f;
                                Vector3 Q(int i2, int j2) => new Vector3(GX0 + i2, hy[j2 * (nx + 1) + i2], GZ0 + j2) + dn;
                                mb.Quad(Mat(Cls.Lawn), Q(ii, jj), Q(ii, jj + 1), Q(ii + 1, jj + 1), Q(ii + 1, jj)); under++;
                                continue;
                            }
                            int i = (int)(x - GX0), j = (int)(z - GZ0);
                            Vector3 P(int ii, int jj) => new Vector3(GX0 + ii, hy[jj * (nx + 1) + ii], GZ0 + jj);
                            var a = P(i, j); var b = P(i, j + 1); var c = P(i + 1, j + 1); var e = P(i + 1, j);
                            var (ca, cb, share) = TopTwo(Weights(mx, mz));
                            mb.Quad(Mat(ca), a, b, c, e); cells++;
                            share = Mathf.Clamp01(share + 0.16f * (Noise(mx * 0.7f, mz * 0.7f) - 0.5f)); // 網点の濃さに、少しむらを（帯の境が線に見えないように）
                            if (share >= 0.1f) { var up = Vector3.up * 0.004f; int dens = share < 0.2f ? 12 : share < 0.29f ? 25 : share < 0.39f ? 37 : 50; mb.Quad(Mat(cb, dens), a + up, b + up, c + up, e + up); overlays++; }
                        }
                    if (mb.v.Count == 0) continue;
                    tris += mb.Tris; chunks++;
                    mb.Save(go.transform, $"区画 {cx:F0},{cz:F0}", $"{Folder}/Terrain_{cx:F0}_{cz:F0}_Mesh.asset");
                }
            return $"地形：1マスの格子 {cells}（重ねる網点の板 {overlays}、街の芝の下敷き {under}）、区画 {chunks}、三角形 {tris}";
        }

        /// <summary>川の溝の帯の半幅（中心の線から。マス）。</summary>
        public static float StripReach(double s) { var (_, half) = E.At(s); return (float)half + 3.5f; } // どこでも同じ幅（街のそばと自然の岸の境で、帯の縁がずれない）

        // ================= 川の溝（中心の線に沿った帯） =================
        static string BuildRiverBed(Transform parent)
        {
            var go = new GameObject("川の溝（川底・岸・護岸）"); go.transform.SetParent(parent, false);
            double L = E.MouthS + 8; int segs = 0, tris = 0;
            const double ds = 0.5, segLen = 40;
            for (double s0 = 0; s0 < L; s0 += segLen)
            {
                var mb = new MB();
                for (double s = s0; s < Math.Min(L, s0 + segLen); s += ds)
                {
                    double sA = s, sB = Math.Min(L, s + ds);
                    var offA = Offsets(sA); var offB = Offsets(sB);
                    var (ax, az) = E.PointAt(sA); var (bx, bz) = E.PointAt(sB); var (dax, daz) = E.DirAt(sA); var (dbx, dbz) = E.DirAt(sB);
                    for (int k = 0; k + 1 < offA.Length; k++)
                    {
                        Vector3 Pt(double cx, double cz, double dx, double dz, double off) { double x = cx - dz * off, z = cz + dx * off; float y = Hg((float)x, (float)z); float rd = RoadDist((float)x, (float)z); if (rd < 1.2f) y = Mathf.Min(y, Hr((float)x, (float)z) + RoadY - 0.012f + Mathf.Max(0f, rd - 0.2f) * 0.05f); return new Vector3((float)x, y, (float)z); } // 道の帯の下は下げる
                        var p0 = Pt(ax, az, dax, daz, offA[k]); var p1 = Pt(bx, bz, dbx, dbz, offB[k]); var p2 = Pt(bx, bz, dbx, dbz, offB[k + 1]); var p3 = Pt(ax, az, dax, daz, offA[k + 1]);
                        double mid = (offA[k] + offA[k + 1]) * 0.5; var mat = BandMat(sA, mid, (p0 + p2) * 0.5f);
                        bool wall = mat == wallMat;
                        mb.Quad(mat, p0, p1, p2, p3, null, wall ? new[] { new Vector2((float)sA, p0.y), new Vector2((float)sB, p1.y), new Vector2((float)sB, p2.y), new Vector2((float)sA, p3.y) } : null);
                    }
                }
                if (mb.v.Count == 0) continue;
                tris += mb.Tris; segs++;
                mb.Save(go.transform, $"区間 {s0 * 4:F0}m〜", $"{Folder}/RiverBed_{segs}_Mesh.asset");
            }
            return $"川の溝：区間 {segs}、三角形 {tris}";
        }

        /// <summary>帯の横の位置（左が正）。川底は細かく、岸と護岸の所に線を入れる。</summary>
        static double[] Offsets(double s)
        {
            var (_, half) = E.At(s); double tw = E.TownWeight(s);
            var l = new List<double>();
            foreach (double f in new[] { 0.0, 0.25, 0.5, 0.75, 0.92 }) { l.Add(f * half); }
            l.Add(half - 0.02); l.Add(half + 0.02);
            // 点の数と外の縁（半幅＋3.5）は、どの所でも同じ。街のそば（護岸の壁）と自然の岸の間は、なめらかに移る
            foreach (var (nat, town) in new[] { (0.35, 0.10), (1.0, 0.14), (2.0, 0.6), (2.75, 1.5) }) l.Add(half + nat + (town - nat) * tw);
            l.Add(half + 3.5);
            var all = l.Where(v => v > 0).Select(v => -v).Concat(l).OrderBy(v => v).ToArray();
            return all;
        }

        static Material BandMat(double s, double off, Vector3 p)
        {
            var (_, half) = E.At(s); double ad = Math.Abs(off); bool town = E.TownReach(s);
            if (ad < half - 0.01) return p.y > SeaElevation.UnityY(E.At(s).water) + 0.004f ? Mat(Cls.Sand) : Mat(Cls.RiverBed); // 河口の砂の州は砂
            if (town && ad < half + 0.16) return wallMat;
            if (ad < half + 0.3) return Mat(Cls.WetBank);
            if (!town)
            {
                var (_, d, curve, _, _) = E.Nearest(p.x, p.z); double bend = SeaElevation.Smooth(0.1, 0.5, Math.Abs(curve));
                bool outer = Math.Sign(d) == -Math.Sign(curve);
                double bar = 0.3 + 1.9 * bend + 0.4 * Noise(p.x * 0.3f, p.z * 0.3f); // 内側の砂利の州の幅
                if (!outer && ad < half + bar) return Mat(Cls.Gravel);
                if (outer && bend > 0.4 && ad < half + 0.5 + 0.4 * Noise(p.x * 0.4f, p.z * 0.4f) && E.Hills(p.x, p.z) > 1.0) return Mat(Cls.Rock);
                if (ad < half + 0.5 + 0.5 * Noise(p.x * 0.35f + 5f, p.z * 0.35f)) return Mat(Cls.WetBank);
            }
            return Mat(TopTwo(Weights(p.x, p.z)).a);
        }

        // ================= 水面（塊B では仮。塊C・D で作り込む） =================
        public static Material riverMat, seaMat;
        static string BuildWater(Transform parent)
        {
            var go = new GameObject("水面"); go.transform.SetParent(parent, false);
            riverMat = MakeWaterMat("M_Sea_RiverWater", "sea_river_slow", new Color32(62, 110, 120, 255));
            seaMat = MakeWaterMat("M_Sea_SeaWater", "sea_sea_deep", new Color32(42, 78, 120, 255));
            // 川：中心の線に沿った帯（河口まで）。段の所は、上と下の水面を縦の面でつなぐ
            var mb = new MB(); const double ds = 0.5;
            for (double s = 0; s < E.MouthS; s += ds)
            {
                double sB = Math.Min(E.MouthS, s + ds);
                var (wa, ha) = E.At(s); var (wb, hb) = E.At(sB);
                var (ax, az) = E.PointAt(s); var (bx, bz) = E.PointAt(sB); var (dax, daz) = E.DirAt(s); var (dbx, dbz) = E.DirAt(sB);
                Vector3 Pt(double cx, double cz, double dx, double dz, double off, double w) => new Vector3((float)(cx - dz * off), (float)SeaElevation.UnityY(w), (float)(cz + dx * off));
                double ea = ha + 0.15, eb = hb + 0.15;
                var p0 = Pt(ax, az, dax, daz, -ea, wa); var p1 = Pt(bx, bz, dbx, dbz, -eb, wb); var p2 = Pt(bx, bz, dbx, dbz, eb, wb); var p3 = Pt(ax, az, dax, daz, ea, wa);
                // UV：u＝横（マス）、v＝川に沿った距離（マス）
                mb.Quad(riverMat, p0, p1, p2, p3, Vector3.up, new[] { new Vector2((float)-ea, (float)s), new Vector2((float)-eb, (float)sB), new Vector2((float)eb, (float)sB), new Vector2((float)ea, (float)s) });
            }
            // 2026-12-10 塊C：川の水面は SeaTownRiver.BuildWater（区間ごとの流れ）で作る
            // 海：海岸線の向きにそろえた、大きな板（海面 0m）。岸の側は、陸の地面の下に入る
            var sb2 = new MB(); var dir = new Vector2(1, -1).normalized; var nrm = new Vector2(-1, -1).normalized; // nrm は沖の向き
            var c0 = new Vector2(-15, -15) + new Vector2(1, 1).normalized * (float)(E.CoastLine / Math.Sqrt(2) + 15 * Math.Sqrt(2)) * 0f;
            float y0 = (float)SeaElevation.UnityY(0);
            for (float u = -200; u < 200; u += 20) for (float w = -2.5f; w < 160; w += 20)
                {
                    // 海岸線 x＋z＝CoastLine の上の点 (CoastLine/2, CoastLine/2) から、沿う向き u、沖の向き w
                    Vector2 O = new Vector2((float)E.CoastLine / 2, (float)E.CoastLine / 2);
                    Vector3 Q(float uu, float ww) { var q = O + dir * uu + nrm * ww; return new Vector3(q.x, y0, q.y); }
                    float w1 = Mathf.Min(160, w + 20);
                    sb2.Quad(seaMat, Q(u, w), Q(u + 20, w), Q(u + 20, w1), Q(u, w1), Vector3.up);
                }
            sb2.Save(go.transform, "海の水面", $"{Folder}/SeaWater_Mesh.asset", false);
            return "水面：海（0m）";
        }

        static Material MakeWaterMat(string name, string tex, Color32 fallback)
        {
            string p = $"{TexDir}/{tex}.png";
            if (!File.Exists(p))
            {
                var px = new Color32[128 * 128]; var rng = new System.Random(name.Length * 31);
                for (int i = 0; i < px.Length; i++) { int v = rng.Next(-6, 7); px[i] = new Color32((byte)Mathf.Clamp(fallback.r + v, 0, 255), (byte)Mathf.Clamp(fallback.g + v, 0, 255), (byte)Mathf.Clamp(fallback.b + v, 0, 255), 255); }
                var tx = new Texture2D(128, 128, TextureFormat.RGBA32, false); tx.SetPixels32(px); File.WriteAllBytes(p, tx.EncodeToPNG()); Object.DestroyImmediate(tx);
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                if (!PlaceholderUsed.Contains(tex)) PlaceholderUsed.Add(tex);
            }
            return CornerBuilder.Lit(name, p.Substring(PixelAssetUtil.TextureFolder.Length + 1), Color.white, 0.6f);
        }

        // ================= 建物・物を、高さに合わせる（高低差の候補 HeightsG と同じ決まり） =================
        static string LiftObjects(UnityEngine.SceneManagement.Scene scene, Transform top)
        {
            var log = new List<string>();
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            var plinth = new SchoolC3.MB(); int nb = 0, plinths = 0;
            var buildingRoots = scene.GetRootGameObjects().Where(g => g.name == "建物").SelectMany(g => g.transform.Cast<Transform>()).ToList();
            foreach (Transform t in top.GetComponentsInChildren<Transform>(true))
                if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) == t.gameObject && (t.name.Contains("School") || t.name.Contains("校舎") || t.name.Contains("体育館"))) buildingRoots.Add(t);
            var moved = new HashSet<Transform>(buildingRoots);
            foreach (var t in buildingRoots)
            {
                var rs = t.GetComponentsInChildren<MeshRenderer>(); if (rs.Length == 0) continue;
                float y0 = t.position.y; var lo = new Vector2(float.MaxValue, float.MaxValue); var hi = new Vector2(float.MinValue, float.MinValue);
                var body = rs.OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).First();
                var mf = body.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var m2w = body.transform.localToWorldMatrix; var nrm = mf.sharedMesh.normals; var verts = mf.sharedMesh.vertices;
                    for (int vi = 0; vi < verts.Length; vi++)
                    {
                        if (nrm.Length == verts.Length && Mathf.Abs(m2w.MultiplyVector(nrm[vi]).normalized.y) > 0.3f) continue;
                        var w = m2w.MultiplyPoint3x4(verts[vi]); if (w.y > y0 + 0.03f) continue;
                        var l = t.InverseTransformPoint(w); lo = Vector2.Min(lo, new Vector2(l.x, l.z)); hi = Vector2.Max(hi, new Vector2(l.x, l.z));
                    }
                }
                if (lo.x > hi.x) { var p = t.position; t.position = new Vector3(p.x, p.y + Hl(p.x, p.z), p.z); nb++; continue; }
                float hmax = float.MinValue, hmin = float.MaxValue;
                for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++) { var w = t.TransformPoint(new Vector3(Mathf.Lerp(lo.x, hi.x, i * 0.25f), 0f, Mathf.Lerp(lo.y, hi.y, j * 0.25f))); float h = Hl(w.x, w.z); hmax = Mathf.Max(hmax, h); hmin = Mathf.Min(hmin, h); }
                t.position = new Vector3(t.position.x, y0 + hmax, t.position.z); nb++;
                if (hmax - hmin > 0.01f)
                {
                    var rt = t.right; rt.y = 0; rt.Normalize(); var fw = t.forward; fw.y = 0; fw.Normalize();
                    var c = t.TransformPoint(new Vector3((lo.x + hi.x) * 0.5f, 0f, (lo.y + hi.y) * 0.5f));
                    RotBox(plinth, stone, new Vector3(c.x, 0f, c.z), rt * ((hi.x - lo.x) * 0.5f - 1f / 128f), fw * ((hi.y - lo.y) * 0.5f - 1f / 128f), y0 + hmin - 0.06f, y0 + hmax - 0.004f);
                    plinths++;
                }
            }
            if (plinths > 0)
            {
                var (pm, pmats) = plinth.Save($"{Folder}/Plinths_Mesh.asset");
                var pg = new GameObject("高さの基礎"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pg, scene);
                pg.AddComponent<MeshFilter>().sharedMesh = pm; pg.AddComponent<MeshRenderer>().sharedMaterials = pmats;
            }
            log.Add($"建物 {nb}（基礎の石積み {plinths}）");
            int np = 0;
            void Lift(Transform t, bool car)
            {
                var p = t.position; float h = car ? Hr(p.x, p.z) : Hg(p.x, p.z);
                if (!car && Field.Contains(new Vector2(p.x, p.z)) && !(Mathf.Abs((float)E.Nearest(p.x, p.z).d) < E.RiverReach(E.Nearest(p.x, p.z).s, p.z)) && E.CoastDistance(p.x, p.z) > 8.5) h = OnRoad(p.x, p.z, 0.05f) ? Hr(p.x, p.z) : Hl(p.x, p.z); // 街の芝の上は街の土地の高さ、道の上は道の高さ
                t.position = new Vector3(p.x, p.y + h, p.z); np++;
            }
            foreach (var rn in new[] { "設備", "自然物", "車", "人物", "人物を写す位置（C1〜C3）", "煙突の煙", "街灯の光" })
            {
                var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rn); if (r == null) continue;
                foreach (Transform t in r.transform.Cast<Transform>().ToList()) Lift(t, rn == "車");
            }
            // 学校の Prefab の物、空気感の足元の小物（Prefab の物）
            var air = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("空気感"));
            foreach (var parent in new[] { top, air != null ? air.transform : null })
            {
                if (parent == null) continue;
                foreach (Transform t in parent.GetComponentsInChildren<Transform>(true).ToList())
                {
                    if (moved.Contains(t)) continue;
                    if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) != t.gameObject) continue;
                    if (moved.Any(m => t.IsChildOf(m))) continue;
                    Lift(t, false);
                }
            }
            // 空気感の、Prefab でない小物のメッシュ（まとめたメッシュ）は、子ごとに、その所の高さへ
            if (air != null)
                foreach (var mr in air.GetComponentsInChildren<MeshRenderer>(true))
                    if (PrefabUtility.GetNearestPrefabInstanceRoot(mr.gameObject) == null) { var p = mr.transform.position; var c = mr.bounds.center; mr.transform.position = new Vector3(p.x, p.y + Hl(c.x, c.z), p.z); np++; }
            // 短い草の区画と草の房の板
            int cards = 0;
            var decor = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "T2cDecor");
            if (decor != null)
            {
                foreach (var mf in decor.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh; if (src == null || src.vertexCount == 0) continue;
                    var m = Object.Instantiate(src); m.name = src.name + "_Sea";
                    var l2w = mf.transform.localToWorldMatrix; var w2l = mf.transform.worldToLocalMatrix; var v = m.vertices;
                    for (int i = 0; i < v.Length; i++) { var wp = l2w.MultiplyPoint3x4(v[i]); v[i] = w2l.MultiplyPoint3x4(wp + Vector3.up * Hl(wp.x, wp.z)); }
                    m.vertices = v;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        var tri = m.GetTriangles(s); var keep = new List<int>();
                        for (int i = 0; i + 2 < tri.Length; i += 3) { var c = l2w.MultiplyPoint3x4((v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f); var (rs, rd, _, _, _) = E.Nearest(c.x, c.z); if (Math.Abs(rd) < E.RiverReach(rs, c.z) || E.CoastDistance(c.x, c.z) < 8.5) continue; keep.Add(tri[i]); keep.Add(tri[i + 1]); keep.Add(tri[i + 2]); }
                        m.SetTriangles(keep, s);
                    }
                    m.RecalculateBounds(); cards++;
                    string path = $"{Folder}/Decor_{src.name}.asset";
                    var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (existing != null) { EditorUtility.CopySerialized(m, existing); Object.DestroyImmediate(m); m = existing; } else AssetDatabase.CreateAsset(m, path);
                    mf.sharedMesh = m;
                }
                foreach (var bb in decor.GetComponentsInChildren<PixelBillboards>(true))
                {
                    var l2w = bb.transform.localToWorldMatrix; var w2l = bb.transform.worldToLocalMatrix; float lo = float.MaxValue, hi = float.MinValue;
                    var keep = new List<PixelBillboards.Card>();
                    for (int i = 0; i < bb.cards.Count; i++)
                    {
                        var c = bb.cards[i]; var wp = l2w.MultiplyPoint3x4(c.position); var (rs, rd, _, _, _) = E.Nearest(wp.x, wp.z);
                        if (Math.Abs(rd) < E.RiverReach(rs, wp.z) || E.CoastDistance(wp.x, wp.z) < 8.5) continue;
                        float h = Hl(wp.x, wp.z); c.position = w2l.MultiplyPoint3x4(wp + Vector3.up * h); keep.Add(c); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); cards++;
                    }
                    bb.cards = keep;
                    if (keep.Count > 0) { var lb = bb.localBounds; lb.Encapsulate(lb.min + Vector3.up * lo); lb.Encapsulate(lb.max + Vector3.up * hi); bb.localBounds = lb; }
                    EditorUtility.SetDirty(bb);
                }
            }
            log.Add($"物を高さへ：{np}、短い草の区画と草の房の板 {cards}");
            return string.Join("、", log);
        }

        static void RotBox(SchoolC3.MB g, Material m, Vector3 c, Vector3 a, Vector3 b, float y0, float y1)
        {
            int s = g.S(m);
            var p = new[] { c - a - b, c + a - b, c + a + b, c - a + b };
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
