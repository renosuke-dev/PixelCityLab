using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊F（2026-12-09 描き込みと車と街の直し。余裕があれば）：新しい街の候補に、学校と運動場（陸上の練習場にもなる走路）、川、丘、海、山を足した試験用のシーン
    /// Scenes/Candidates/NewTown_F.unity を作る（NewTown_C3 の複製。新しい街の候補そのものは変えない）。
    /// - 置き場所：学校と運動場＝西の外周（細い道4の西の延長の北の縁に校舎、その北に運動場。曲がった大通り1と細い道4の間は、大通りの歩道と重なるため使わない）、川＝東の外周（南北に流れる。曲がった大通りと斜めの大通りの延長に橋）、
    ///   丘＝北の外周（階段と見晴らしのベンチ）、海＝南西の隅（x＋z が −23 より小さい所。砂浜、堤防、海沿いの遊歩道）、山＝北の遠く（森の斜面）。
    /// - 高低差は街（道と建物）の中に入れない。丘と山は街の外。川と海の水面は、地面より少し上に置く（地面の形は作り直さない）。川は両側に堤防のある川にした。
    /// - 水面は標準の素材だけ（URP Lit。Codex の原案の水の絵、つや、岸の近くの色を少し変えた帯、絵をゆっくりずらす WaterScroll）。映り込みと透ける表現は作らない。
    /// - 置き場所と重なる外周の物（畑・空き地・木立・生け垣）は、このシーンだけ外す。
    /// </summary>
    public static class TerrainF
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/NewTown_F.unity";
        /// <summary>2026-12-09 人物と車の直し 塊F：新しい標準の街に、作り込んだ学校（SchoolC3）と、学校・川・丘・海・山を足した試験用のシーン。</summary>
        public const string ScenePathF2 = "Assets/PixelCity/Scenes/Candidates/NewTown_F2.unity";
        /// <summary>作り込んだ学校（校舎 School02_C3・体育館・校門・塀・自転車置き場・運動場の設備の Prefab）を置くか。</summary>
        public static bool School2;
        const string Folder = PixelAssetUtil.ModelFolder + "/Terrain";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        [MenuItem("PixelCity/街角の作り込み3/学校・川・丘・海・山のシーンを作る（塊F）")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        [MenuItem("PixelCity/街角の作り込み3/学校を作り込んだ、学校・川・丘・海・山のシーンを作る（2026-12-09 塊F）")]
        static void MenuF2() => Debug.Log("[PixelCity] " + BuildF2());

        public static string BuildF2() => Build(StandardTownC3.ScenePath, ScenePathF2, true);

        // 置き場所
        public static Rect SchoolGround = new Rect(-18f, 29.6f, 15.5f, 10.8f);      // 運動場（x −18〜−2.5、z 29.6〜40.4。校舎の北。斜めの大通り1の手前まで）
        public static Vector2 TrackCenter = new Vector2(-10.25f, 35.0f);
        public const float TrackStraightHalf = 3.5f, TrackR0 = 2.6f, LaneW = 0.25f; public const int Lanes = 4;
        public static Rect SchoolBuilding = new Rect(-14.75f, 27.55f, 9f, 1.5f);   // 校舎（細い道4の延長の北の縁。表は南の道を向く）
        public const float RiverX = 44.6f, RiverHalf = 1.6f, LeveeTop = 0.8f, LeveeH = 0.2f, WaterY = 0.03f;
        public static readonly Vector2 HillCenter = new Vector2(24f, 47.5f); public const float HillR = 7.0f, HillH = 2.0f;
        public const float SeaLine = -23f, WallLine = -20f, PromLine = -18.5f; // x＋z の値

        static readonly List<(Vector2 p, Vector2 dir)> Crossings = new List<(Vector2, Vector2)>(); // 橋の位置（川の中心と道の交わる点）と道の向き
        static string T(string f) => $"{CornerC3.TexSub}/{f}";
        static Material L(string n, string tex, Color c, float sm = 0.05f) => CornerBuilder.Lit(n, T(tex), c, sm);

        public static string Build() => Build(NewTownC3.ScenePath, ScenePath, false);

        /// <summary>source の静止の街を target に複製して足す。school2：作り込んだ学校（運動場を北へ 1.4、校舎の奥行き 2.25、表に前庭）。</summary>
        public static string Build(string source, string target, bool school2)
        {
            School2 = school2;
            if (school2) { SchoolGround = new Rect(-18f, 31.0f, 15.5f, 10.0f); TrackCenter = new Vector2(-10.25f, 36.0f); SchoolBuilding = new Rect(-15.6f, 27.15f, 14.4f, 3.75f); }
            else { SchoolGround = new Rect(-18f, 29.6f, 15.5f, 10.8f); TrackCenter = new Vector2(-10.25f, 35.0f); SchoolBuilding = new Rect(-14.75f, 27.55f, 9f, 1.5f); }
            var log = new List<string>();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Terrain");
            TownLabBuilder.CopySceneKeepGuid(source, target);
            var scene = EditorSceneManager.OpenScene(target, OpenSceneMode.Single);
            // 置き場所と重なる外周の物を外す
            bool Reserved(Vector3 p)
            {
                var q = new Vector2(p.x, p.z);
                if (q.x > SchoolGround.xMin - 1f && q.x < SchoolGround.xMax + 0.6f && q.y > SchoolBuilding.yMin - 0.3f && q.y < SchoolGround.yMax + 1f) return true;
                if (Mathf.Abs(q.x - RiverX) < RiverHalf + LeveeTop + 0.9f) return true;
                if (Vector2.Distance(q, HillCenter) < HillR + 1.2f || (Mathf.Abs(q.x - HillCenter.x) < 0.8f && q.y > 35f && q.y < HillCenter.y)) return true;
                if (q.x + q.y < PromLine + 0.8f) return true;
                return false;
            }
            int removed = 0;
            foreach (var rootName in new[] { "自然物", "設備" })
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName); if (root == null) continue;
                foreach (Transform t in root.transform.Cast<Transform>().ToList())
                    if ((t.name.StartsWith("外周の") || t.name.StartsWith("作物（外周")) && Reserved(t.position)) { Object.DestroyImmediate(t.gameObject); removed++; }
            }
            log.Add($"外周の物を外した：{removed}");
            var top = new GameObject("学校・川・丘・海・山"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(top, scene);
            var m = new Mats();
            log.Add(School(top.transform, m));
            log.Add(River(top.transform, m));
            log.Add(Hill(top.transform, m));
            log.Add(Sea(top.transform, m));
            log.Add(Mountains(top.transform, m));
            // 水面をゆっくりずらす
            var ws = top.AddComponent<WaterScroll>(); ws.materials = new[] { m.water, m.waterShore };
            log.Add(Views(scene));
            if (school2) log.Add(PropGlowsC3.Build(scene, true)); // 学校の夜の明かりを足したので、設備の光を作り直す
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            log.Add("保存：" + target);
            return string.Join("\n", log);
        }

        sealed class Mats
        {
            public Material dirt = L("M_C3_Schoolyard", "schoolyard_c3.png", Color.white);
            public Material track = L("M_C3_Track", "track_c3.png", Color.white);
            public Material paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            public Material grass = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Grass.mat");
            public Material curb = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Curb.mat"); // 2026-12-10 塊E：橋の縁石
            public Material render = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_WallRender.mat");
            public Material trim = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Trim.mat");
            public Material roof = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_RoofFlat.mat");
            public Material stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            public Material concrete = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Concrete.mat");
            public Material corrugated = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_CorrugatedWall.mat");
            public Material doorGlass = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_DoorGlass.mat");
            public Material shutter = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_DoorShutter.mat");
            public Material paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat");
            public Material road = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Road_Town.mat") ?? AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Road.mat");
            public Material sidewalk = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Sidewalk.mat");
            public Material window = PixelAssetUtil.EnsureCutoutMaterial("M_C3_SchoolWindow", T("part_school_window_c3.png"), 0.5f);
            public Material clock = PixelAssetUtil.EnsureCutoutMaterial("M_C3_SchoolClock", T("part_school_clock_c3.png"), 0.3f);
            public Material plate = PixelAssetUtil.EnsureCutoutMaterial("M_C3_SchoolPlate", T("part_school_plate_c3.png"), 0.2f);
            public Material water = L("M_C3_Water", "water_c3.png", Color.white, 0.82f);
            public Material waterShore = L("M_C3_WaterShore", "water_c3.png", new Color(1.12f, 1.1f, 0.95f), 0.78f);
            public Material sand = L("M_C3_Sand", "sand_c3.png", Color.white);
            public Material revet = L("M_C3_Revetment", "revetment_c3.png", Color.white);
            public Material forest = L("M_C3_ForestFar", "forest_far_c3.png", Color.white);
            public Material metalGray = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paint_Gutter.mat");
            public Material white = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_PaintWhite.mat");
            public Material green = CornerBuilder.Lit("M_C3_Paint_3E5A48", T("paint_metal_c3.png"), new Color32(0x3E, 0x5A, 0x48, 0xFF), 0.25f);
        }

        // ---- 道具 ----
        sealed class MB
        {
            public readonly PixelMeshBuilder b; readonly List<Material> mats = new List<Material>(); readonly Dictionary<Material, int> idx = new Dictionary<Material, int>();
            public MB(int n = 16) { b = new PixelMeshBuilder(n); }
            public int S(Material m, bool part = false) { if (idx.TryGetValue(m, out int i)) return i; i = mats.Count; mats.Add(m); idx[m] = i; b.SetUvScale(i, part ? Vector2.one : PixelAssetUtil.UvScaleFor(m)); return i; }
            /// <summary>水平の面（UV は世界の x・z）。点は上から見て反時計回り。</summary>
            public void Flat(Material m, Vector2 a, Vector2 bb, Vector2 c, Vector2 d, float y) { int s = S(m); b.AddQuadFacing(s, V(a, y), V(bb, y), V(c, y), V(d, y), a, bb, c, d, Vector3.up); }
            public void FlatTri(Material m, Vector2 a, Vector2 bb, Vector2 c, float y) { int s = S(m); var n = Vector3.Cross(V(bb, y) - V(a, y), V(c, y) - V(a, y)).y >= 0 ? Vector3.up : Vector3.up; b.AddTriangle(s, V(a, y), V(c, y), V(bb, y), a, c, bb, n); }
            /// <summary>縦の壁（a→b の線の、y0〜y1。表は normal の側。UV は線に沿った長さと高さ）。</summary>
            public void Wall(Material m, Vector2 a, Vector2 bb, float y0, float y1, Vector3 normal, float u0 = 0f)
            {
                int s = S(m); float len = Vector2.Distance(a, bb);
                b.AddQuadFacing(s, V(a, y0), V(bb, y0), V(bb, y1), V(a, y1), new Vector2(u0, y0), new Vector2(u0 + len, y0), new Vector2(u0 + len, y1), new Vector2(u0, y1), normal);
            }
            public void Box(Material m, Vector3 c, Vector3 size) { PropMesh.Box(b, S(m), c, size); }
            public void Decal(Material m, Vector3 c, Vector3 right, Vector3 up, Vector3 n) { PropMesh.Decal(b, S(m, true), c, right, up, n); }
            public GameObject Save(Transform parent, string name, bool shadows = true)
            {
                var used = b.KeepUsed(mats.ToArray());
                var mesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{name}{(School2 ? "_F2" : "")}_Mesh.asset"); // 2026-12-09 塊F：F2 は別の名前（前回の NewTown_F のメッシュを上書きしない）
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used;
                if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }
            static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        }

        static GameObject Put(Transform parent, string prefab, Vector2 p, float yaw, string label, float y = 0f)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            if (pf == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, yaw, 0f)); go.name = label; return go;
        }

        // ---- 学校と運動場 ----
        static Vector2 Oval(float t, float r)
        {
            // t：0〜1 で1周（下の直線を左から右 → 右の半円 → 上の直線を右から左 → 左の半円）
            float L = 2f * TrackStraightHalf, C = Mathf.PI * r, P = 2f * L + 2f * C, s = Mathf.Repeat(t, 1f) * P;
            var c = TrackCenter;
            if (s < L) return new Vector2(c.x - TrackStraightHalf + s, c.y - r);
            s -= L; if (s < C) { float a = -Mathf.PI / 2f + s / r; return new Vector2(c.x + TrackStraightHalf + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r); }
            s -= C; if (s < L) return new Vector2(c.x + TrackStraightHalf - s, c.y + r);
            s -= L; { float a = Mathf.PI / 2f + s / r; return new Vector2(c.x - TrackStraightHalf + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r); }
        }

        static string School(Transform top, Mats m)
        {
            var root = new GameObject("学校と運動場"); root.transform.SetParent(top, false);
            var g = new MB();
            float r1 = TrackR0 + LaneW * Lanes;
            // 運動場の土（走路の外）：四角を、走路の外の輪郭で切らずに、土を下に、走路と芝を少し上に重ねる
            var R = SchoolGround;
            g.Flat(m.dirt, new Vector2(R.xMin, R.yMin), new Vector2(R.xMax, R.yMin), new Vector2(R.xMax, R.yMax), new Vector2(R.xMin, R.yMax), 0.006f);
            // 走路（4レーン）と内側の芝
            const int N = 96;
            for (int i = 0; i < N; i++)
            {
                float t0 = i / (float)N, t1 = (i + 1) / (float)N;
                g.Flat(m.track, Oval(t0, TrackR0), Oval(t1, TrackR0), Oval(t1, r1), Oval(t0, r1), 0.009f);
                g.FlatTri(m.grass, TrackCenter, Oval(t0, TrackR0), Oval(t1, TrackR0), 0.008f);
            }
            // 白い線（レーンの境 5本、幅 2ドット）
            float lw = 2f * Dot;
            for (int k = 0; k <= Lanes; k++)
            {
                float r = TrackR0 + k * LaneW;
                for (int i = 0; i < N; i++) { float t0 = i / (float)N, t1 = (i + 1) / (float)N; g.Flat(m.paint, Oval(t0, r - lw * 0.5f), Oval(t1, r - lw * 0.5f), Oval(t1, r + lw * 0.5f), Oval(t0, r + lw * 0.5f), 0.0105f); }
            }
            // スタートとゴールの線（下の直線の左と右、幅 4ドット）
            foreach (float x in new[] { TrackCenter.x - TrackStraightHalf + 0.6f, TrackCenter.x + TrackStraightHalf - 0.6f })
                g.Flat(m.paint, new Vector2(x - 2 * Dot, TrackCenter.y - r1), new Vector2(x + 2 * Dot, TrackCenter.y - r1), new Vector2(x + 2 * Dot, TrackCenter.y - TrackR0), new Vector2(x - 2 * Dot, TrackCenter.y - TrackR0), 0.0106f);
            g.Save(root.transform, "運動場の地面", false);
            // フェンス（金属の網の柵。柱と横の棒。南の真ん中、校舎の側に門）
            var f = new MB();
            float fh = 0.45f;
            void FenceLine(Vector2 a, Vector2 b2, float gapCenter = float.NaN)
            {
                float len = Vector2.Distance(a, b2); var d = (b2 - a).normalized;
                for (float s = 0f; s <= len + 0.01f; s += 0.75f)
                {
                    var p = a + d * Mathf.Min(s, len);
                    if (!float.IsNaN(gapCenter) && Mathf.Abs(p.x - gapCenter) < 0.8f) continue;
                    f.Box(m.green, new Vector3(p.x, fh * 0.5f, p.y), new Vector3(2 * Dot, fh, 2 * Dot));
                }
                foreach (float y in new[] { 0.06f, fh - 0.02f })
                {
                    if (float.IsNaN(gapCenter)) { var c = (a + b2) * 0.5f; f.Box(m.green, new Vector3(c.x, y, c.y), Abs3(new Vector3(d.x * len, 0f, d.y * len)) + new Vector3(Dot, 2 * Dot, Dot)); }
                    else
                    {
                        float gx0 = gapCenter - 0.8f, gx1 = gapCenter + 0.8f;
                        foreach (var (x0, x1) in new[] { (Mathf.Min(a.x, b2.x), gx0), (gx1, Mathf.Max(a.x, b2.x)) })
                        { var c = new Vector3((x0 + x1) * 0.5f, y, a.y); f.Box(m.green, c, new Vector3(x1 - x0, 2 * Dot, Dot)); }
                    }
                }
                // 網（細い縦の線を 4ドットおきに描く代わりに、細い棒を 0.25 おき）
                for (float s = 0.125f; s < len; s += 0.25f)
                {
                    var p = a + d * s; if (!float.IsNaN(gapCenter) && Mathf.Abs(p.x - gapCenter) < 0.8f) continue;
                    f.Box(m.metalGray, new Vector3(p.x, fh * 0.5f, p.y), new Vector3(Dot, fh - 0.04f, Dot));
                }
            }
            FenceLine(new Vector2(R.xMin, R.yMin), new Vector2(R.xMax, R.yMin), TrackCenter.x);
            FenceLine(new Vector2(R.xMin, R.yMax), new Vector2(R.xMax, R.yMax));
            FenceLine(new Vector2(R.xMin, R.yMin), new Vector2(R.xMin, R.yMax));
            FenceLine(new Vector2(R.xMax, R.yMin), new Vector2(R.xMax, R.yMax));
            // 門柱
            foreach (float x in new[] { TrackCenter.x - 0.85f, TrackCenter.x + 0.85f }) f.Box(m.concrete, new Vector3(x, 0.3f, R.yMin), new Vector3(0.14f, 0.6f, 0.14f));
            // 用具の小屋（波板の壁、シャッター）、水飲み場、鉄棒、サッカーのゴール
            if (!School2)
            {
            var shedC = new Vector2(R.xMax - 1.2f, R.yMax - 1.0f);
            f.Box(m.corrugated, new Vector3(shedC.x, 0.32f, shedC.y), new Vector3(1.2f, 0.64f, 0.8f));
            f.Box(m.roof, new Vector3(shedC.x, 0.66f, shedC.y), new Vector3(1.3f, 0.04f, 0.9f));
            f.Decal(m.shutter, new Vector3(shedC.x, 0.28f, shedC.y - 0.401f), Vector3.right * 0.7f, Vector3.up * 0.5f, Vector3.back);
            var fount = new Vector2(R.xMin + 1.2f, R.yMax - 0.8f);
            f.Box(m.concrete, new Vector3(fount.x, 0.13f, fount.y), new Vector3(0.5f, 0.26f, 0.18f));
            f.Box(m.metalGray, new Vector3(fount.x, 0.27f, fount.y), new Vector3(0.46f, 0.02f, 0.14f));
            var bar = new Vector2(R.xMax - 1.0f, R.yMin + 1.2f);
            for (int i = 0; i < 4; i++) f.Box(m.green, new Vector3(bar.x - 0.6f + i * 0.4f, 0.22f + i * 0.02f, bar.y), new Vector3(3 * Dot, 0.44f + i * 0.04f, 3 * Dot));
            for (int i = 0; i < 3; i++) f.Box(m.metalGray, new Vector3(bar.x - 0.4f + i * 0.4f, 0.32f + i * 0.06f, bar.y), new Vector3(0.4f, 2 * Dot, 2 * Dot));
            foreach (float sx in new[] { -1f, 1f })
            {
                float gx = TrackCenter.x + sx * (TrackStraightHalf + TrackR0 - 0.45f);
                foreach (float gz in new[] { -0.45f, 0.45f }) f.Box(m.white, new Vector3(gx, 0.15f, TrackCenter.y + gz), new Vector3(2 * Dot, 0.3f, 2 * Dot));
                f.Box(m.white, new Vector3(gx, 0.3f, TrackCenter.y), new Vector3(2 * Dot, 2 * Dot, 0.92f));
            }
            }
            f.Save(root.transform, "運動場の柵と用具");
            if (School2) PlaceEquipment2(root.transform);
            // ベンチと人物
            float[] bx = { -3.2f, 1.8f, 3.6f }; for (int i = 0; i < 3; i++) Put(root.transform, "Bench01_C3", new Vector2(TrackCenter.x + bx[i], R.yMin + 0.45f), 0f, $"運動場のベンチ{i + 1}（走路を向く）");
            string[] runners = { "Person_Man_A", "Person_Woman_A", "Person_Child_A", "Person_Worker_A" };
            float startX = TrackCenter.x - TrackStraightHalf + 0.6f - 0.15f;
            for (int k = 0; k < 3; k++) Put(root.transform, runners[k], new Vector2(startX, TrackCenter.y - TrackR0 - LaneW * (k + 0.5f)), 90f, $"走路の人物（スタートの線の前、{k + 1}レーン）", 0.01f);
            Put(root.transform, "Person_Child_B", new Vector2(TrackCenter.x + 1.0f, TrackCenter.y - TrackR0 - LaneW * 2.5f), 90f, "走路の人物（直線）", 0.01f);
            Put(root.transform, "Person_Woman_B", new Vector2(TrackCenter.x - 2.6f, R.yMin + 0.95f), 0f, "ベンチの前の人物", 0.006f);
            Put(root.transform, "Person_Elder_A", new Vector2(TrackCenter.x + 2.4f, R.yMin + 0.95f), 340f, "ベンチの前の人物", 0.006f);
            // 校舎（Prefab School01_C3：2階建て、同じ窓の並び、玄関、時計、名前の板。平らな屋根と縁）
            string sp;
            if (School2) sp = PlaceSchool2(root.transform);
            else { sp = SchoolPrefab(m); var sb = SchoolBuilding; Put(root.transform, "School01_C3", new Vector2(sb.center.x, sb.center.y), 0f, "校舎"); }
            return $"学校と運動場：走路 4レーン（内側の半径 {TrackR0}、直線 {TrackStraightHalf * 2f}）、柵・門・小屋・水飲み場・鉄棒・ゴール、ベンチ3、人物6、{sp}";
        }

        /// <summary>2026-12-09 塊F：作り込んだ学校を置く（表は南。校舎の中心 (−10.5, 29.5)、体育館 (−3.4, 29.0)、前庭の塀は z 27.25、校門は x −10.5）。</summary>
        /// <summary>true のとき、学校の Prefab を作り直さない（HeightsG が使う）。</summary>
        public static bool ReusePrefabs;

        static string PlaceSchool2(Transform root)
        {
            // 2026-12-09 塊G：高低差の候補から作るときは、今の Prefab を使う（作り直すと Prefab の中の番号が変わり、NewTown_F2 の置いた物のつながりが切れるため）
            string log = ReusePrefabs && AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/School02_C3.prefab") != null ? "学校の Prefab は今のものを使う" : SchoolC3.BuildPrefabs();
            Put(root, "School02_C3", new Vector2(-10.5f, 29.5f), 0f, "校舎（今回）");
            Put(root, "Gym01_C3", new Vector2(-3.4f, 29.0f), 0f, "体育館");
            Put(root, "SchoolGate02_C3", new Vector2(-10.5f, 27.25f), 0f, "校門");
            foreach (float cx in new[] { -14.6f, -12.6f, -8.4f, -6.4f, -4.4f, -2.4f }) Put(root, "SchoolWall02_C3", new Vector2(cx, 27.25f), 0f, "塀（表）");
            foreach (float cz in new[] { 28.25f, 30.0f }) { Put(root, "SchoolWall02_C3", new Vector2(-15.6f, cz), 90f, "塀（西）"); Put(root, "SchoolWall02_C3", new Vector2(-1.2f, cz), 90f, "塀（東）"); }
            Put(root, "BikeShelter02_C3", new Vector2(-13.3f, 27.92f), 0f, "自転車置き場");
            Put(root, "FlagPole02_C3", new Vector2(-8.3f, 27.75f), 0f, "旗の竿");
            for (float x = -7.8f; x <= -6.0f; x += 0.45f) Put(root, "Hedge01", new Vector2(x, 27.55f), 0f, "植え込み（前庭）");
            foreach (var p in new[] { new Vector2(-11.9f, 27.75f), new Vector2(-9.1f, 27.75f), new Vector2(-15.1f, 28.9f) }) Put(root, "Shrub01", p, 0f, "植え込み（低木）");
            foreach (var p in new[] { new Vector2(-1.7f, 27.8f), new Vector2(-15.2f, 27.7f) }) Put(root, "StreetTree01", p, 0f, "前庭の木");
            Put(root, "Person_Child_C", new Vector2(-10.2f, 27.0f), 180f, "校門の前の人物", 0.002f);
            return log;
        }

        /// <summary>2026-12-09 塊F：運動場の設備（Prefab。縁の線つき）。</summary>
        static void PlaceEquipment2(Transform root)
        {
            var R = SchoolGround;
            Put(root, "ToolShed02_C3", new Vector2(R.xMax - 1.2f, R.yMax - 1.0f), 180f, "用具の小屋");
            Put(root, "Fountain02_C3", new Vector2(R.xMin + 1.2f, R.yMax - 0.7f), 180f, "水飲み場");
            Put(root, "Bars02_C3", new Vector2(R.xMax - 1.0f, R.yMin + 1.0f), 0f, "鉄棒");
            foreach (float sx in new[] { -1f, 1f }) Put(root, "Goal02_C3", new Vector2(TrackCenter.x + sx * (TrackStraightHalf + TrackR0 - 0.45f), TrackCenter.y), sx < 0 ? -90f : 90f, "ゴール");
        }

        static Vector3 Abs3(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static string SchoolPrefab(Mats m)
        {
            var g = new MB();
            float w = SchoolBuilding.width, d = SchoolBuilding.height, fh = 0.75f, found = 0.0625f, H = found + 2 * fh;
            float hw = w * 0.5f, hd = d * 0.5f;
            g.Box(m.stone, new Vector3(0f, found * 0.5f, 0f), new Vector3(w + 0.06f, found, d + 0.06f));
            // 壁（窓は壁の面に貼る絵）
            int sw = 0; foreach (var (a, b2, n) in new[] { (new Vector2(-hw, -hd), new Vector2(hw, -hd), Vector3.back), (new Vector2(hw, hd), new Vector2(-hw, hd), Vector3.forward), (new Vector2(-hw, hd), new Vector2(-hw, -hd), Vector3.left), (new Vector2(hw, -hd), new Vector2(hw, hd), Vector3.right) })
            { g.Wall(m.render, a, b2, found, H, n); sw++; }
            g.Flat(m.roof, new Vector2(-hw, -hd), new Vector2(hw, -hd), new Vector2(hw, hd), new Vector2(-hw, hd), H);
            // 屋上の縁と、階の間の帯
            g.Box(m.trim, new Vector3(0f, H + 0.06f, -hd), new Vector3(w + 0.06f, 0.12f, 0.06f)); g.Box(m.trim, new Vector3(0f, H + 0.06f, hd), new Vector3(w + 0.06f, 0.12f, 0.06f));
            g.Box(m.trim, new Vector3(-hw, H + 0.06f, 0f), new Vector3(0.06f, 0.12f, d)); g.Box(m.trim, new Vector3(hw, H + 0.06f, 0f), new Vector3(0.06f, 0.12f, d));
            g.Box(m.trim, new Vector3(0f, found + fh, -hd - 0.01f), new Vector3(w + 0.02f, 0.05f, 0.03f));
            g.Box(m.trim, new Vector3(0f, found + fh, hd + 0.01f), new Vector3(w + 0.02f, 0.05f, 0.03f));
            // 窓：表と裏、1階と2階、1マスおき（玄関の所はあける）
            int wn = 0;
            for (int fl = 0; fl < 2; fl++)
                for (int k = -4; k <= 4; k++)
                {
                    // 1マスおき、左右対称。表の真ん中（1階は玄関、2階は時計の下）はあける
                    float x = k * 1.0f, y = found + fl * fh + 0.38f;
                    if (k != 0) { g.Decal(m.window, new Vector3(x, y, -hd - 0.5f * Dot), Vector3.right * 0.5f, Vector3.up * 0.3125f, Vector3.back); wn++; }
                    g.Decal(m.window, new Vector3(-x, y, hd + 0.5f * Dot), Vector3.left * 0.5f, Vector3.up * 0.3125f, Vector3.forward); wn++;
                }
            // 玄関（ガラスのドア）、ひさし、名前の板、時計
            g.Decal(m.doorGlass, new Vector3(0f, found + 0.3125f, -hd - 0.5f * Dot), Vector3.right * 0.5f, Vector3.up * 0.625f, Vector3.back);
            g.Box(m.concrete, new Vector3(0f, found + 0.66f, -hd - 0.2f), new Vector3(1.0f, 0.04f, 0.4f));
            g.Decal(m.plate, new Vector3(0f, found + fh + 0.12f, -hd - 1.0f * Dot), Vector3.right * 0.5f, Vector3.up * 0.125f, Vector3.back);
            g.Decal(m.clock, new Vector3(0f, H - 0.2f, -hd - 1.0f * Dot), Vector3.right * 0.25f, Vector3.up * 0.25f, Vector3.back);
            var tmp = g.Save(null, "School01_C3_Build");
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh; var mats = tmp.GetComponent<MeshRenderer>().sharedMaterials; Object.DestroyImmediate(tmp);
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/School01_C3.prefab", mesh, mats);
            AssetDatabase.SaveAssets();
            string e = CornerC3.Edges("School01_C3");
            return $"校舎 School01_C3（{w}×{d}、2階、窓 {wn}、{e}）";
        }

        // ---- 川 ----
        static string River(Transform top, Mats m)
        {
            var root = new GameObject("川"); root.transform.SetParent(top, false);
            var g = new MB();
            float z0 = -60f, z1 = 100f, xw0 = RiverX - RiverHalf, xw1 = RiverX + RiverHalf;
            const float shore = 0.35f;
            // 水面（まん中）と、岸の近くの帯（色を少し変えた水）
            g.Flat(m.water, new Vector2(xw0 + shore, z0), new Vector2(xw1 - shore, z0), new Vector2(xw1 - shore, z1), new Vector2(xw0 + shore, z1), WaterY);
            g.Flat(m.waterShore, new Vector2(xw0, z0), new Vector2(xw0 + shore, z0), new Vector2(xw0 + shore, z1), new Vector2(xw0, z1), WaterY);
            g.Flat(m.waterShore, new Vector2(xw1 - shore, z0), new Vector2(xw1, z0), new Vector2(xw1, z1), new Vector2(xw1 - shore, z1), WaterY);
            // 堤防：内側の石積みの壁、上の道（西は遊歩道の敷石、東は草）、外側の草の斜面
            foreach (float side in new[] { -1f, 1f })
            {
                float xi = side < 0 ? xw0 : xw1, xt = xi + side * LeveeTop, xo = xt + side * 0.6f;
                g.Wall(m.revet, new Vector2(xi, z0), new Vector2(xi, z1), WaterY - 0.02f, LeveeH, side < 0 ? Vector3.right : Vector3.left);
                g.Flat(side < 0 ? m.paving : m.grass, new Vector2(Mathf.Min(xi, xt), z0), new Vector2(Mathf.Max(xi, xt), z0), new Vector2(Mathf.Max(xi, xt), z1), new Vector2(Mathf.Min(xi, xt), z1), LeveeH);
                // 外側の斜面
                int s = g.S(m.grass);
                Vector3 A = new Vector3(xt, LeveeH, z0), B = new Vector3(xt, LeveeH, z1), C = new Vector3(xo, 0.005f, z1), D = new Vector3(xo, 0.005f, z0);
                var nrm = new Vector3(side * LeveeH, 0.6f, 0f).normalized;
                g.b.AddQuadFacing(s, A, B, C, D, new Vector2(xt, z0), new Vector2(xt, z1), new Vector2(xo, z1), new Vector2(xo, z0), nrm);
            }
            g.Save(root.transform, "川と堤防");
            // 橋：マップの外へ延ばした道が、川を渡る所
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            int bridges = 0; Crossings.Clear();
            for (int k = 0; k < B2.L.roads.Count; k++)
            {
                var r = B2.L.roads[k]; var poly = B2.polys[k];
                // 道の折れ線が、川の中心の x を横切る所
                for (int i = 1; i < poly.p.Count; i++)
                {
                    var a = poly.p[i - 1]; var bpt = poly.p[i];
                    if ((a.x - RiverX) * (bpt.x - RiverX) > 0f) continue;
                    float t = (RiverX - a.x) / (bpt.x - a.x); float sc = poly.s[i - 1] + (poly.s[i] - poly.s[i - 1]) * t;
                    bridges++; Crossings.Add((Vector2.Lerp(a, bpt, t), (bpt - a).normalized));
                    Bridge(root.transform, m, r, poly, sc, bridges);
                }
            }
            return $"川：幅 {RiverHalf * 2f}マス（水面 y {WaterY}）、堤防の高さ {LeveeH}、西の堤防の上に遊歩道、橋 {bridges}";
        }

        /// <summary>2026-12-10 塊E：坂の端の車道の高さ（街の車道 −0.0313 の 0.0023 上。前は −0.02 で、0.011 の段）と、縁石の高さ（街と同じ 0.0333）。</summary>
        public const float RampEndY = -0.029f, CurbH = 0.0333f;
        static void Bridge(Transform parent, Mats m, ShapeRoad r, ShapePoly poly, float sc, int no)
        {
            var g = new MB();
            float h = r.HalfLane, side = Mathf.Max(r.Side(true), r.Side(false)), W = h + side;
            // 橋の長さ：川の中心から、両側へ（堤防の外の斜面の端まで）＋取りつけの坂 1.4
            var dir = poly.Dir(sc); float dx = Mathf.Abs(dir.x) < 0.05f ? 0.05f : Mathf.Abs(dir.x);
            // 2026-12-10 塊E：平らな所は、堤防の外の斜面の足もと（＋0.05）まで。斜めに渡る道は、道の端（W）の分も足す（前は道の中心で決めていて、斜めの橋の片側で、堤防の斜面の芝が坂の床の上に出た）
            float half = (RiverHalf + LeveeTop + 0.6f + 0.05f) / dx + W * Mathf.Abs(dir.y) / dx, ramp = 1.4f, deckY = LeveeH + 0.04f;
            float sA = sc - half - ramp, sB = sc + half + ramp;
            float Y(float s) { float d = Mathf.Abs(s - sc); return d <= half ? deckY : Mathf.Lerp(deckY, RampEndY, (d - half) / ramp); }
            var st = new List<float>(); for (float s = sA; s < sB; s += 0.25f) st.Add(s); st.Add(sB);
            for (int i = 0; i + 1 < st.Count; i++)
            {
                float s0 = st[i], s1 = st[i + 1];
                Vector2 c0 = poly.At(s0), c1 = poly.At(s1), n0 = ShapePoly.Left(poly.Dir(s0)), n1 = ShapePoly.Left(poly.Dir(s1));
                float y0 = Y(s0), y1 = Y(s1);
                Vector3 P(Vector2 c, Vector2 n, float off, float y) => new Vector3(c.x + n.x * off, y, c.y + n.y * off);
                void Q(Material mat, float o0, float o1, float dy)
                {
                    int s = g.S(mat);
                    var a0 = P(c0, n0, o0, y0 + dy); var a1 = P(c1, n1, o0, y1 + dy); var a2 = P(c1, n1, o1, y1 + dy); var a3 = P(c0, n0, o1, y0 + dy);
                    g.b.AddQuadFacing(s, a0, a1, a2, a3, new Vector2(a0.x, a0.z), new Vector2(a1.x, a1.z), new Vector2(a2.x, a2.z), new Vector2(a3.x, a3.z), Vector3.up);
                }
                Q(m.road, -h, h, 0f);
                // 2026-12-10 塊E：縁石（上の面と、車道の側の立ち上がりの面）。歩道は車道の 0.0333 上（街と同じ縁石の高さ）。前は 0.03 で、車道と歩道の段の面がなく、すき間から下の川が見えた
                float cb = h + TownLayoutBase.Curb;
                Q(m.curb, h, cb, CurbH); Q(m.curb, -cb, -h, CurbH);
                Q(m.sidewalk, cb, W, CurbH); Q(m.sidewalk, -W, -cb, CurbH);
                foreach (float sg in new[] { -1f, 1f }) { int sq = g.S(m.curb); var k0 = P(c0, n0, sg * h, y0 + CurbH); var k1 = P(c1, n1, sg * h, y1 + CurbH); var k2 = P(c1, n1, sg * h, y1); var k3 = P(c0, n0, sg * h, y0); g.b.AddQuadFacing(sq, k0, k1, k2, k3, new Vector2(s0, CurbH), new Vector2(s1, CurbH), new Vector2(s1, 0f), new Vector2(s0, 0f), new Vector3(-sg * n0.x, 0f, -sg * n0.y)); }
                // 側面（コンクリート）
                foreach (float sg in new[] { -1f, 1f })
                {
                    int s = g.S(m.concrete);
                    var a0 = P(c0, n0, sg * W, y0 + CurbH); var a1 = P(c1, n1, sg * W, y1 + CurbH); var a2 = P(c1, n1, sg * W, Mathf.Min(y1, 0f) - 0.04f); var a3 = P(c0, n0, sg * W, Mathf.Min(y0, 0f) - 0.04f);
                    g.b.AddQuadFacing(s, a0, a1, a2, a3, new Vector2(s0, y0), new Vector2(s1, y1), new Vector2(s1, -0.04f), new Vector2(s0, -0.04f), new Vector3(sg * n0.x, 0f, sg * n0.y));
                }
                // 欄干（橋の平らな所と坂の上の半分）
                if (Mathf.Abs((s0 + s1) * 0.5f - sc) < half + ramp * 0.5f)
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        // 2026-12-09 車の窓とミラー 塊B：上の横棒は、道の向きに沿った細い棒（前回は線分の外枠の大きさの箱で、斜めの道では太い板になり、真上からギザギザに見えた）
                        Bar(g, m.metalGray, P(c0, n0, sg * (W - 0.02f), y0) + Vector3.up * 0.2f, P(c1, n1, sg * (W - 0.02f), y1) + Vector3.up * 0.2f, 2 * Dot, 2 * Dot);
                        if (i % 2 == 0) g.Box(m.metalGray, P(c0, n0, sg * (W - 0.02f), y0) + Vector3.up * 0.13f, new Vector3(2 * Dot, 0.18f, 2 * Dot));
                    }
            }
            g.Save(parent, $"橋{no}（{r.name}）");
        }

        /// <summary>向きのある細い棒（a→b の線の上。幅 w・高さ h。両端を 0.005 伸ばす）。</summary>
        static void Bar(MB g, Material m, Vector3 a, Vector3 b, float w, float h)
        {
            int s = g.S(m); var d = b - a; var dir = new Vector3(d.x, 0f, d.z).normalized;
            a -= d.normalized * 0.005f; b += d.normalized * 0.005f;
            var n = new Vector3(-dir.z, 0f, dir.x) * (w * 0.5f); var up = Vector3.up * (h * 0.5f);
            Vector3[] P = { a - n - up, a + n - up, a + n + up, a - n + up, b - n - up, b + n - up, b + n + up, b - n + up };
            float L = d.magnitude;
            void F(int i0, int i1, int i2, int i3, Vector3 hint) => g.b.AddQuadFacing(s, P[i0], P[i1], P[i2], P[i3], new Vector2(0, 0), new Vector2(L, 0), new Vector2(L, h), new Vector2(0, h), hint);
            F(0, 4, 7, 3, -n); F(1, 2, 6, 5, n); F(3, 7, 6, 2, Vector3.up); F(0, 1, 5, 4, Vector3.down); F(0, 3, 2, 1, -d); F(4, 5, 6, 7, d);
        }

        /// <summary>2026-12-09 車の窓とミラー 塊B：NewTown_F2（平ら）の道の橋だけを作り直す（欄干の横棒を細い棒に）。ほかは変えない。前回の NewTown_F は作り直さない。</summary>
        [MenuItem("PixelCity/街角の作り込み3/NewTown_F2 の道の橋だけを作り直す（2026-12-09 欄干の横棒）")]
        public static void MenuRebuildBridgesF2() => Debug.Log("[PixelCity] " + RebuildBridgesF2());

        public static string RebuildBridgesF2()
        {
            School2 = true;
            var scene = EditorSceneManager.OpenScene(ScenePathF2, OpenSceneMode.Single);
            var top = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "学校・川・丘・海・山");
            var river = top == null ? null : top.transform.Find("川");
            if (river == null) return "川が見つからない";
            int removed = 0;
            foreach (Transform t in river.Cast<Transform>().ToList()) if (t.name.StartsWith("橋")) { Object.DestroyImmediate(t.gameObject); removed++; }
            var m = new Mats();
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            int bridges = 0;
            for (int k = 0; k < B2.L.roads.Count; k++)
            {
                var r = B2.L.roads[k]; var poly = B2.polys[k];
                for (int i = 1; i < poly.p.Count; i++)
                {
                    var a = poly.p[i - 1]; var bpt = poly.p[i];
                    if ((a.x - RiverX) * (bpt.x - RiverX) > 0f) continue;
                    float t = (RiverX - a.x) / (bpt.x - a.x); float sc = poly.s[i - 1] + (poly.s[i] - poly.s[i - 1]) * t;
                    bridges++; Bridge(river, m, r, poly, sc, bridges);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"NewTown_F2：道の橋 {removed} を外して {bridges} を作り直した";
        }

        // ---- 丘 ----
        static string Hill(Transform top, Mats m)
        {
            var root = new GameObject("丘"); root.transform.SetParent(top, false);
            var g = new MB();
            const int RING = 10, SEG = 40;
            float Hh(float r) => HillH * (Mathf.Cos(Mathf.PI * Mathf.Clamp01(r / HillR)) + 1f) * 0.5f;
            Vector3 P(int ri, int si) { float r = HillR * ri / RING, a = 2f * Mathf.PI * si / SEG; var q = HillCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; return new Vector3(q.x, Hh(r) + 0.003f, q.y); }
            int s = g.S(m.grass);
            Vector3 N(int ri, int si)
            {
                float r = Mathf.Max(0.01f, HillR * ri / RING), a = 2f * Mathf.PI * si / SEG;
                float dh = -HillH * 0.5f * Mathf.PI / HillR * Mathf.Sin(Mathf.PI * Mathf.Clamp01(r / HillR));
                return new Vector3(-dh * Mathf.Cos(a), 1f, -dh * Mathf.Sin(a)).normalized;
            }
            for (int ri = 0; ri < RING; ri++)
                for (int si = 0; si < SEG; si++)
                {
                    Vector3 a = P(ri, si), b = P(ri + 1, si), c = P(ri + 1, si + 1), d = P(ri, si + 1);
                    g.b.AddQuad(s, a, d, c, b, new Vector2(a.x, a.z), new Vector2(d.x, d.z), new Vector2(c.x, c.z), new Vector2(b.x, b.z), N(ri, si), N(ri, si + 1), N(ri + 1, si + 1), N(ri + 1, si), Vector3.up);
                }
            // 階段（南から頂上へ。石の段、0.25おき）と、ふもとまでの小道（敷石）
            int steps = 0;
            for (float z = HillCenter.y - HillR; z < HillCenter.y - 0.6f; z += 0.25f)
            {
                float r = HillCenter.y - z, y = Hh(r);
                g.Box(m.stone, new Vector3(HillCenter.x, y * 0.5f + 0.01f, z + 0.125f), new Vector3(0.7f, y + 0.02f, 0.25f)); steps++;
            }
            g.Flat(m.paving, new Vector2(HillCenter.x - 0.35f, 35.6f), new Vector2(HillCenter.x + 0.35f, 35.6f), new Vector2(HillCenter.x + 0.35f, HillCenter.y - HillR), new Vector2(HillCenter.x - 0.35f, HillCenter.y - HillR), 0.012f);
            g.Flat(m.paving, HillCenter + new Vector2(-1f, -1f), HillCenter + new Vector2(1f, -1f), HillCenter + new Vector2(1f, 1f), HillCenter + new Vector2(-1f, 1f), HillH + 0.012f);
            g.Save(root.transform, "丘の斜面と階段");
            Put(root.transform, "Bench01_C3", HillCenter + new Vector2(0f, -0.6f), 180f, "丘の上のベンチ（南の見晴らし）", HillH + 0.012f);
            Put(root.transform, "Bench01_C3", HillCenter + new Vector2(0.9f, 0f), 270f, "丘の上のベンチ（東）", HillH + 0.012f);
            Put(root.transform, "Tree01", HillCenter + new Vector2(-1.6f, 1.2f), 30f, "丘の上の木", Hh(2f));
            Put(root.transform, "Tree01", HillCenter + new Vector2(2.2f, 1.8f), 120f, "丘の上の木", Hh(2.85f));
            Put(root.transform, "Conifer01", HillCenter + new Vector2(-3.5f, -2.0f), 200f, "丘の斜面の木", Hh(4.0f));
            Put(root.transform, "StreetLamp01_C3", HillCenter + new Vector2(-0.6f, -1.0f), 0f, "丘の上の街灯", HillH + 0.012f);
            return $"丘：半径 {HillR}、高さ {HillH}（{HillH * 4f}m）、階段 {steps}段、頂上にベンチ2・木3・街灯1";
        }

        // ---- 海 ----
        static string Sea(Transform top, Mats m)
        {
            var root = new GameObject("海"); root.transform.SetParent(top, false);
            var g = new MB();
            var a = new Vector2(1f, -1f).normalized; var nL = new Vector2(1f, 1f).normalized; // 海岸に沿った向き、陸の向き
            Vector2 At(float sum, float along) => nL * (sum / Mathf.Sqrt(2f)) + a * along;
            float A0 = -320f, A1 = 320f;
            void Band(Material mat, float s0, float s1, float y) => g.Flat(mat, At(s0, A0), At(s0, A1), At(s1, A1), At(s1, A0), y);
            Band(m.water, -500f, SeaLine - 1.2f, 0.004f);
            Band(m.waterShore, SeaLine - 1.2f, SeaLine, 0.004f);
            Band(m.sand, SeaLine, WallLine, 0.007f);
            Band(m.paving, WallLine + 0.2f, PromLine, 0.012f);
            // 堤防（砂浜の側に石積みの壁、上は縁石）
            g.Wall(m.revet, At(WallLine, A1), At(WallLine, A0), 0.007f, 0.16f, new Vector3(-nL.x, 0f, -nL.y));
            Band(m.stone, WallLine, WallLine + 0.2f, 0.16f);
            g.Save(root.transform, "海と砂浜と堤防");
            // 遊歩道の街灯とベンチ（海を向く）
            int n = 0;
            for (float al = -14f; al <= 14f; al += 4f)
            {
                var p = At(PromLine - 0.25f, al);
                if (p.x + p.y > PromLine) continue;
                Put(root.transform, n % 2 == 0 ? "StreetLamp01_C3" : "Bench01_C3", p, Mathf.Atan2(-nL.x, -nL.y) * Mathf.Rad2Deg, n % 2 == 0 ? "海沿いの街灯" : "海沿いのベンチ", 0.012f); n++;
            }
            Put(root.transform, "Person_Woman_A", At(SeaLine + 1.2f, 2f), 225f, "砂浜の人物", 0.007f);
            Put(root.transform, "Person_Child_A", At(SeaLine + 0.8f, 3f), 200f, "砂浜の人物", 0.007f);
            return $"海：南西の隅（x＋z が {SeaLine} より小さい所が水面）、砂浜 {WallLine - SeaLine}、堤防、遊歩道、街灯とベンチ {n}";
        }

        // ---- 山 ----
        static string Mountains(Transform top, Mats m)
        {
            var root = new GameObject("山"); root.transform.SetParent(top, false);
            var g = new MB();
            // 遠くの野原（今の地面の外。山のふもとと、地面の端の切れ目を埋める。今の地面より 0.06 下）
            g.Flat(m.grass, new Vector2(-260f, -260f), new Vector2(300f, -260f), new Vector2(300f, 300f), new Vector2(-260f, 300f), -0.06f);
            // 街の北、100〜140 マス先（400〜560m）。中心、半径、高さ
            var peaks = new[] { (new Vector2(-40f, 125f), 30f, 14f), (new Vector2(5f, 140f), 38f, 22f), (new Vector2(50f, 130f), 34f, 18f), (new Vector2(92f, 115f), 28f, 13f), (new Vector2(-82f, 110f), 26f, 11f) };
            int s = g.S(m.forest);
            foreach (var (c, R, H) in peaks)
            {
                const int RING = 14, SEG = 48;
                float K(float ang) => 1f + 0.14f * Mathf.Sin(ang * 3f + c.x) + 0.07f * Mathf.Sin(ang * 7f + 1f);
                // 丸みのある頂上と、すそ野の広がり（尾根の出入りは向きごとの半径の違い）
                float Hq(Vector2 q) { var d = q - c; float r = d.magnitude, a = Mathf.Atan2(d.y, d.x); float t = Mathf.Clamp01(r / (R * K(a))); return H * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(Mathf.PI * t), 1.25f); }
                Vector3 Nq(Vector2 q) { const float e = 0.3f; float hx = Hq(q + new Vector2(e, 0f)) - Hq(q - new Vector2(e, 0f)), hz = Hq(q + new Vector2(0f, e)) - Hq(q - new Vector2(0f, e)); return new Vector3(-hx / (2f * e), 1f, -hz / (2f * e)).normalized; }
                Vector2 Q(int ri, int si) { float a = 2f * Mathf.PI * si / SEG, r = R * K(a) * ri / RING; return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
                Vector3 P(Vector2 q) => new Vector3(q.x, Hq(q) - 0.08f, q.y);
                Vector2 U(Vector3 p) => new Vector2(p.x, p.z + p.y);
                for (int ri = 0; ri < RING; ri++)
                    for (int si = 0; si < SEG; si++)
                    {
                        Vector2 qa = Q(ri, si), qb = Q(ri + 1, si), qc = Q(ri + 1, si + 1), qd = Q(ri, si + 1);
                        Vector3 a = P(qa), b = P(qb), cc = P(qc), d = P(qd);
                        if (ri == 0) { g.b.AddTriangle(s, a, cc, b, U(a), U(cc), U(b), Nq(qa), Nq(qc), Nq(qb), Vector3.up); continue; }
                        g.b.AddQuad(s, a, d, cc, b, U(a), U(d), U(cc), U(b), Nq(qa), Nq(qd), Nq(qc), Nq(qb), Vector3.up);
                    }
            }
            g.Save(root.transform, "遠くの山", false);
            return $"山：{peaks.Length}つ（街の北 100〜140マス先。高さ {string.Join("・", peaks.Select(p => (p.Item3 * 4f).ToString("F0") + "m"))}。森の斜面の絵を 1マス32ドットで）、遠くの野原";
        }

        // ---- 位置 ----
        static string Views(UnityEngine.SceneManagement.Scene scene)
        {
            var nv = Object.FindFirstObjectByType<NewTownViews>();
            float r1 = TrackR0 + LaneW * Lanes;
            var runner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).First(t => t.name.StartsWith("走路の人物（直線）"));
            var startRunner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).First(t => t.name.StartsWith("走路の人物（スタートの線の前、2レーン"));
            var list = nv.views.ToList(); var tg = nv.targets.ToList(); var dd = nv.defaultDof.ToList();
            void Add(LookView v, Transform t, PersonDof d) { list.Add(v); tg.Add(t); dd.Add(d); }
            var rp = runner.position; var sp = startRunner.position;
            // 橋の上：南の橋（斜めの大通りの延長）の北の歩道から、欄干ごしに川の上流（北）へ
            var crx = Crossings.OrderBy(c => c.p.y).First(); var crN = ShapePoly.Left(crx.dir); if (crN.y < 0f) crN = -crN; var cr = crx.p + crN * 1.45f; // 北の歩道の上
            // 海沿い：遊歩道（x＋z＝−19.2）の上から、海岸に沿って南東へ（右が海）
            var seaCam = new Vector2(-13.84f, -5.36f); var seaFwd = new Vector2(Mathf.Sin(160f * Mathf.Deg2Rad), Mathf.Cos(160f * Mathf.Deg2Rad));
            Add(new LookView { name = "C1T 運動場：人物を動かす画面（斜め上）", focus = rp + Vector3.up * 0.22f, yaw = 20f, pitch = 30f, distance = 1.6f, fov = 30f }, runner, PersonDof.なし);
            Add(new LookView { name = "C2T 運動場：走路の直線を真横から（内側の芝から、後ろに柵と校舎）", focus = rp + Vector3.up * 0.2f, yaw = 180f, pitch = 4f, distance = 2.2f, fov = 30f }, runner, PersonDof.なし);
            Add(new LookView { name = "C3T 運動場：スタートの線の前の3人", focus = sp + Vector3.up * 0.22f, yaw = 300f, pitch = 16f, distance = 2.0f, fov = 30f }, startRunner, PersonDof.なし);
            Add(new LookView { name = "F 学校の前（目の高さ）", focus = School2 ? new Vector3(-10.5f, 0.3f, 27.6f) : new Vector3(SchoolBuilding.center.x, 0.2f, SchoolBuilding.yMin), yaw = 0f, pitch = 4f, distance = 4.5f, fov = 50f }, null, PersonDof.弱い);
            Add(new LookView { name = "F 橋の上（目の高さ、川の上流へ）", focus = new Vector3(cr.x, LeveeH + 0.47f - 0.279f, cr.y + 3.99f), yaw = 0f, pitch = 4f, distance = 4.0f, fov = 50f }, null, PersonDof.弱い);
            Add(new LookView { name = "F 丘の上（目の高さ、街を見下ろす）", focus = new Vector3(HillCenter.x, HillH + 0.4f - 1.113f, HillCenter.y - 0.6f - 7.922f), yaw = 180f, pitch = 8f, distance = 8f, fov = 50f }, null, PersonDof.今の標準);
            Add(new LookView { name = "F 海沿い（遊歩道の目の高さ、右が海）", focus = new Vector3(seaCam.x + seaFwd.x * 4f, 0.2f, seaCam.y + seaFwd.y * 4f), yaw = 160f, pitch = 3f, distance = 4.0f, fov = 50f }, null, PersonDof.弱い);
            Add(new LookView { name = "F 俯瞰（学校・川・丘・海・山）", focus = new Vector3(16f, 0f, 30f), yaw = 15f, pitch = 34f, distance = 135f, fov = 30f }, null, PersonDof.今の標準);
            nv.views = list.ToArray(); nv.targets = tg.ToArray(); nv.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(nv);
            return $"位置 {nv.views.Length}（K1〜K6、C1〜C3、運動場の C1T〜C3T、学校の前・橋の上・丘の上・海沿い・俯瞰）";
        }
    }
}
