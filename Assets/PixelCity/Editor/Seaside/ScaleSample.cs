using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Air;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-25（指示：Phase 4 試し2 縮尺の見本）：家1軒・街灯1本・広葉樹1本・人1人を、「今の縮尺」（左の組）と「デフォルメの縮尺」（右の組）で、平らな芝の上に置いた、試験用のシーン。標準ではない。
    /// - 見本の数字は、このファイルだけに書く（決まりの数字 BuildingRules・標準の建物・町のシーンは、変えない。家の作りは、BuildingRules の写し〔With〕で変える）。
    /// - シーンは、海辺の町（SeasideTown）の写しから、町の物を全部外して作る（太陽・環境光・画面効果・画面の陰影の効果 S1・カメラが、町と同じになる）。
    /// - 光は、再生中に、試し1 の版（Phase4Look.Apply）をそのまま当てる。右の組の街灯の光源と光の輪は、当てたあとに FitRight で、街灯と同じ比に縮める。
    /// メニュー「PixelCity > 海辺の町（Phase 4 試し2） > 縮尺の見本のシーンを作る」。
    /// </summary>
    public static class ScaleSample
    {
        const float D = BuildingRules.Dot;
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/ScaleSample_Phase4.unity", House = "ScaleSample_House", Folder = PixelAssetUtil.ModelFolder + "/ScaleSample";
        const string Town = "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity", Src = PixelAssetUtil.ModelFolder + "/Detail3/House01_C3_BlueGray_Wood_Spec.asset";

        // ================= 見本の数字（単位はドット。人の背丈の倍数は、指示の第3節の「見本で使う値」） =================
        /// <summary>人の背丈（Person_Man_A の絵の、足から頭まで）。</summary>
        public const float Person = 54f;
        public const float Eave = 1.0f * Person, Ridge = 1.6f * Person, DoorH = 0.7f * Person, WindowH = 0.4f * Person, LampH = 1.0f * Person, TreeH = 1.6f * Person;
        /// <summary>今の物の高さ：街灯（灯りの頭の上まで）、広葉樹（Tree01。真横から見たときの、葉の絵の不透明な所のいちばん上）、扉、窓。</summary>
        public const float LampNow = 133f, TreeNow = 229.4f, DoorNow = 64f, WindowNow = 48f;
        /// <summary>縮める比。Part：家の部品（雨水・灯り・室外機など）は、扉と同じ比。</summary>
        public const float KDoor = DoorH / DoorNow, KWindow = WindowH / WindowNow, KLamp = LampH / LampNow, KTree = TreeH / TreeNow, Part = KDoor;
        /// <summary>家の間口（軒の側）と奥行き（妻の側）：目標の絵（1280×720 に縮めた物）の小さい家3軒は、軒の側が横 51・58・69 画素、妻の側が 40・43・45 画素。人 46 画素・家の向き 45° と見て、斜めの分を直した値（画面では、軒の側 67、妻の側 48 画素になる）。</summary>
        public const float W = 100f, Dep = 72f, Slope = 0.7f;
        const float Foot = 8f;

        /// <summary>決まり 2-3 の数字の写しから、小さい家に入らない物だけを変えた組。角の板 6・2、腰の石の帯 12・4、妻の帯 6・4、扉の枠 2、窓の枠の前の面 1・厚み 3 は、決まりのまま。</summary>
        static BuildingRules Rules() => BuildingRules.WoodHouse.With(r =>
        {
            r.eaveOut = 6; r.vergeOut = 8; r.fasciaH = 6; r.fasciaT = 2; r.bargeW = 6; r.bargeT = 3; r.glassRecess = 3; r.doorRecess = 5; r.chimneyCapP = 3; r.chimneyCapH = 4; r.gutterBelowFascia = 10 * Part; r.rainBelowGutter = 8 * Part;
        });

        static void Size(HouseSpec s)
        {
            s.width = W * D; s.depth = Dep * D; s.floors = 1; s.foundationHeight = Foot * D; s.floorHeight = (Eave - Foot) * D;
            s.roofRise = Slope * Dep * 0.5f * D; // 勾配は、今の家の 0.75 を、屋根のいちばん上が 1.6倍に収まるように 0.7 に
            s.roofThickness = 3 * D; s.ridgeTileLift = 1 * D; s.ridgeTileWidth = 12 * D; s.ridgeTileHeight = (Ridge - Eave - Slope * Dep * 0.5f - 3 * Mathf.Sqrt(1f + Slope * Slope) - 1f) * D; // 屋根のいちばん上（棟瓦の上の端）を Ridge に合わせる
            s.chimneySize = 32 * Part * D; s.chimneyAboveRidge = 32 * Part * D; s.flueSize = 20 * Part * D; s.flueDepth = 32 * Part * D; s.chimneyPosition = new Vector2(64 * W / 256f, 48 * Dep / 256f) * D;
            s.doorSize = new Vector2(32 * KDoor, DoorH) * D; s.windowSize = new Vector2(32 * KWindow, WindowH) * D; s.windowSillHeight = (DoorH - WindowH) * D; // 窓の上の端は、扉の上の端にそろえる
            s.doorStepDepth = 16 * Part * D; s.sillProjection = 3 * D; s.sillThickness = 2 * D; s.sillExtension = 2 * D;
            s.openings = new List<OpeningSpec> { new OpeningSpec(OpeningKind.Door, WallSide.Front, 0, 29 * D), new OpeningSpec(OpeningKind.Window, WallSide.Front, 0, 67f * D), new OpeningSpec(OpeningKind.Window, WallSide.Left, 0, Dep * 0.5f * D), new OpeningSpec(OpeningKind.Window, WallSide.Right, 0, Dep * 0.5f * D), new OpeningSpec(OpeningKind.Window, WallSide.Back, 0, W * 0.5f * D) };
        }

        // ================= 右の組の家 =================
        public static string BuildHouse()
        {
            var r = Rules(); var d = DecidedBuildings.GableDef(House, "縮尺の見本の家", Src, r, out var s); Size(s); var b = BuildingShell.From(s, r);
            d.shell = b; d.roof = q => RoofKit.Gable(s, r, q); d.frames.Clear(); d.places = new List<BuildingParts.Place>(); d.small = () => Small(b);
            float gutter = b.gutterY, rain = b.eaveBottom; string log = BuildingKit.Build(d); Parts(b, gutter, rain); AssetDatabase.SaveAssets(); return log;
        }

        /// <summary>窓の枠（W4 の形）・窓の下の雨だれ・表の窓の花台：窓と同じ比で縮める。</summary>
        static void Small(BuildingShell b)
        {
            string pf = BuildingKit.PrefabPath(House); var c3 = CornerC3.Materials(); var fb = new PixelMeshBuilder(1); var sb = new PixelMeshBuilder(3); sb.SetUvScale(1, PixelAssetUtil.UvScaleFor(c3.wood));
            foreach (var o in b.openings.Where(o => !o.IsDoor))
            {
                var w = b.Wall(o.wall); fb.SetTransform(Matrix4x4.TRS(w.P(o.s0, o.y0), Quaternion.identity, Vector3.one * KWindow)); WindowKit.AddFrame(fb, 0, WindowKit.Small, Vector3.zero, w.right, w.normal, BuildingRules.WoodHouse);
                sb.SetTransform(Matrix4x4.TRS(w.P(o.Center, o.y0), Quaternion.identity, Vector3.one * KWindow)); Vector3 P(float x, float y, float off) => (w.right * x + Vector3.up * y + w.normal * off) * D;
                PropMesh.Decal(sb, 0, P(0, -4 - 11, 0.5f / KWindow), w.right * (16 * D), Vector3.up * (20 * D), w.normal);
                if (o.wall != WallSide.Front) continue; float sill = 6f;
                WallKit.Box(sb, 1, P(-15, 0, sill - 7), P(15, 8, sill - 1)); PropMesh.Decal(sb, 2, P(0, 7, sill - 0.5f), w.right * (32 * D), Vector3.up * (14 * D), w.normal);
            }
            WindowKit.SetChild(pf, WindowKit.FrameChild, PixelAssetUtil.SaveMesh(fb, BuildingKit.MeshPath(House, "_Frames")), new[] { WindowKit.SmallFrame });
            WindowKit.SetChild(pf, "小物", PixelAssetUtil.SaveMesh(sb, BuildingKit.MeshPath(House, "_Small")), new[] { c3.Part("streaks"), c3.wood, c3.Part("flowerbox") });
        }

        /// <summary>家の部品：左の組の家と同じ 13個（今ある部品の Prefab）を、扉と同じ比に縮めて付ける。軒どいの長さと、雨水の管の高さだけは、家に合わせて伸び縮みさせる。</summary>
        static void Parts(BuildingShell s, float gutter, float rain)
        {
            var root = PrefabUtility.LoadPrefabContents(BuildingKit.PrefabPath(House));
            try
            {
                int n = 0;
                void Put(string part, WallSide side, float at, float y, float off, Vector3 k)
                {
                    var w = s.Wall(side); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{BuildingParts.PrefabFolder}/Part_{part}.prefab"), root.transform);
                    g.name = $"部品_{n++:00}_{part}"; g.transform.localPosition = w.P(at * D, y * D, off * D); g.transform.localRotation = Quaternion.LookRotation(-w.normal, Vector3.up); g.transform.localScale = k;
                }
                var one = Vector3.one * Part; float gy = gutter / D, ry = rain / D, len = (W + 16f) / 192f, pipe = W * 0.5f + 55f * len, vent = Foot + 1 * Part, pl = 4f;
                foreach (var side in new[] { WallSide.Front, WallSide.Back }) { Put("EaveGutter_L192X55", side, W * 0.5f, gy, 6f, new Vector3(len, Part, Part)); Put("RainPipe_H75", side, pipe, 0f, 0f, new Vector3(Part, ry / 75f, Part)); }
                Put("Lamp", WallSide.Front, 11.7f, ry - 24.5f * Part, 0f, one); // 平屋なので、扉の横の、窓のない側（KitTownHouses と同じ決まり）
                Put("RoofUnit", WallSide.Left, 14f, 0f, pl + 33f * Part, one); Put("Vent", WallSide.Left, 14.4f, 36f, 0f, one); Put("Faucet", WallSide.Left, 58f, 0f, 0f, one); Put("Vent_Round", WallSide.Back, 20f, 36f, 0f, one);
                Put("FoundationVent", WallSide.Front, 67f, vent, pl, one); Put("FoundationVent", WallSide.Left, Dep * 0.5f, vent, pl, one); Put("FoundationVent", WallSide.Right, Dep * 0.5f, vent, pl, one); Put("FoundationVent", WallSide.Back, W * 0.5f, vent, pl, one);
                PrefabUtility.SaveAsPrefabAsset(root, BuildingKit.PrefabPath(House));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ================= シーン =================
        /// <summary>カメラ：N の 49 と同じ、向き 45°・俯角 30°・画角 30°。人の背丈が画面で PersonPx 画素になる距離に置く。</summary>
        public const float Yaw = 45f, Pitch = 30f, Fov = 30f, PersonPx = 46f;
        static readonly Vector3 R = new Vector3(Mathf.Sin((Yaw + 90f) * Mathf.Deg2Rad), 0, Mathf.Cos((Yaw + 90f) * Mathf.Deg2Rad)), F = new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad), 0, Mathf.Cos(Yaw * Mathf.Deg2Rad));
        /// <summary>組の中心（家の中心）。</summary>
        public static readonly Vector3 LeftAt = Vector3.zero, RightAt = R * 60f;
        /// <summary>置き場所（マス）：画面の右向き・奥向きの、家の中心からの距離。見る点は、組の真ん中。</summary>
        static readonly Vector2 LampL = new Vector2(-2.45f, -0.55f), TreeL = new Vector2(2.75f, 0.6f), PersonL = new Vector2(1.05f, -1.75f), FocusL = new Vector2(0.15f, 0.55f);
        static readonly Vector2 LampR = new Vector2(-1.03f, -0.2f), TreeR = new Vector2(1.15f, 0.25f), PersonR = new Vector2(0.52f, -0.8f), FocusR = new Vector2(0.05f, 0.2f);
        static Vector3 At(Vector3 c, Vector2 p) => c + R * p.x + F * p.y;

        [MenuItem("PixelCity/海辺の町（Phase 4 試し2）/縮尺の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "ScaleSample");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string log = BuildHouse();
            TownLabBuilder.CopySceneKeepGuid(Town, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform Root(string n) => scene.GetRootGameObjects().First(g => g.name.StartsWith(n)).transform; void Clear(Transform t) { foreach (Transform c in t.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject); }
            // 広葉樹は、町に立っている木（板の計算が GPU の物）を 1本使う
            var tree = Root("自然物").Cast<Transform>().First(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject).EndsWith("/Tree01.prefab")); tree.SetParent(null);
            var keep = new[] { "Directional Light", "CameraRig", "Volume", "PixelWind", "街灯の光", "新しい街の候補の位置", "人物の光の受け方", "空気感", "設備の光", "板の計算", "画面の陰影の効果" };
            foreach (var g in scene.GetRootGameObjects()) if (g != tree.gameObject && !keep.Any(k => g.name.StartsWith(k))) Object.DestroyImmediate(g);
            foreach (Transform c in Root("空気感").Cast<Transform>().ToList()) if (c.name.StartsWith("足元の小物")) Object.DestroyImmediate(c.gameObject);
            var lamps = Root("街灯の光").GetComponent<LampLights>(); Clear(lamps.transform); var glows = Root("設備の光").GetComponent<PropGlows>(); Clear(glows.transform); glows.items.Clear(); glows.lights = new Light[0]; glows.lightIntensity = new float[0]; glows.fixtures = new Renderer[0]; glows.nightOnly = new Renderer[0];

            var gb = new PixelMeshBuilder(1); var grass = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Grass.mat"); gb.SetUvScale(0, PixelAssetUtil.UvScaleFor(grass)); const float E = 160f; gb.AddRect(0, new Vector3(-E, 0, -E), Vector3.right * (2 * E), Vector3.forward * (2 * E), new Vector2(-E, -E), Vector3.up);
            var ground = new GameObject("平らな芝"); ground.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(gb, Folder + "/ScaleSample_Ground_Mesh.asset"); ground.AddComponent<MeshRenderer>().sharedMaterial = grass;

            GameObject Pf(string n, Transform p, Vector3 at, float yaw, float k) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab"), p); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); g.transform.localScale = Vector3.one * k; return g; }
            var L = new GameObject("左の組（今の縮尺）").transform; var Q = new GameObject("右の組（デフォルメの縮尺）").transform; tree.name = "広葉樹 Tree01"; var tree2 = Object.Instantiate(tree.gameObject).transform; tree2.name = tree.name;
            Pf("House01_Kit_Merged", L, LeftAt, 0, 1f); Pf(House, Q, RightAt, 0, 1f); var la = Pf("StreetLamp01_C3", L, At(LeftAt, LampL), 0, 1f); var lb = Pf("StreetLamp01_C3", Q, At(RightAt, LampR), 0, KLamp);
            Pf("Person_Man_A", L, At(LeftAt, PersonL), Yaw + 180f, 1f); Pf("Person_Man_A", Q, At(RightAt, PersonR), Yaw + 180f, 1f);
            foreach (var (t, p, at, k) in new[] { (tree, L, At(LeftAt, TreeL), 1f), (tree2, Q, At(RightAt, TreeR), KTree) }) { t.SetParent(p); t.SetPositionAndRotation(at, Quaternion.identity); t.localScale = Vector3.one * k; }

            // 光：街灯の光源と光の輪（SeasideProps と同じ作り）、玄関の灯りの板（PropGlowsC3 と同じ作り）。右の組の板は、縮めた親の下に置く
            Transform Holder(Transform p, string n, float k) { var t = new GameObject(n).transform; t.SetParent(p, false); t.localScale = Vector3.one * k; return t; }
            // 街灯の光は、組ごとに 1つ。右の組は、親を街灯と同じ比に縮める（Phase4Look は、親の比を見て、光の届く距離を比で、強さを比の 2乗で縮める。光の当たり方が、街灯と一緒に、同じ形のまま小さくなる）
            void Lamp(LampLights c, GameObject lamp, string name, float k)
            {
                c.name = "街灯の光"; c.transform.localScale = Vector3.one * k; SeasideProps.Lamps.Clear(); SeasideProps.Lamps.Add(lamp); SeasideProps.LampLightsFor(scene); SeasideProps.Lamps.Clear();
                c.name = name; c.lightIntensity *= k * k; foreach (var l in c.lights) l.range *= k;
            }
            var lampsR = Object.Instantiate(lamps.gameObject).GetComponent<LampLights>(); lampsR.name = "右"; Lamp(lamps, la, "街灯の光（左の組）", 1f); Lamp(lampsR, lb, "街灯の光（右の組。街灯と同じ比）", KLamp);
            var tmp = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(DecidedBuildings.House)), LeftAt, Quaternion.identity); try { PropGlowsC3.AddFor(glows, tmp.transform, Holder(glows.transform, "左の組", 1f), true); } finally { Object.DestroyImmediate(tmp); }
            PropGlowsC3.AddFor(glows, Q.GetComponentsInChildren<Transform>().First(t => t.name == House), Holder(glows.transform, "右の組（部品と同じ比）", Part), true);

            var v = Object.FindFirstObjectByType<NewTownViews>(); v.views = new[] { View("左の組（今の縮尺）", LeftAt, FocusL, PersonL), View("右の組（デフォルメの縮尺）", RightAt, FocusR, PersonR) }; v.targets = new Transform[2]; v.defaultDof = new[] { PersonDof.なし, PersonDof.なし }; v.persons1x = v.persons2x = new GameObject[0]; v.view = 0; v.showLabel = false; foreach (var a in Object.FindObjectsByType<AirSwitcher>(FindObjectsSortMode.None)) a.showLabel = false; foreach (var a in Object.FindObjectsByType<PixelCity.BoardGpu.BoardGpuSwitch>(FindObjectsSortMode.None)) a.showLabel = false;
            var eye = Object.FindFirstObjectByType<PersonEyeViews>(); if (eye != null) Object.DestroyImmediate(eye);
            v.ApplyView(); SeasideBuilder.DrawState(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"{log}\n縮める比：扉と部品 {KDoor:F3}、窓 {KWindow:F3}、街灯 {KLamp:F3}、木 {KTree:F3}\nカメラの距離：左 {v.views[0].distance:F3}、右 {v.views[1].distance:F3}";
        }

        /// <summary>人の足もとと頭の、画面での縦の差が PersonPx になる距離を求める（画面の高さ 720）。</summary>
        static LookView View(string name, Vector3 c, Vector2 focus, Vector2 person)
        {
            var f = At(c, focus) + Vector3.up * 0.3f; var rot = Quaternion.Euler(Pitch, Yaw, 0); var a = At(c, person); float px = 360f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), lo = 3f, hi = 60f;
            float H(float dist) { var cam = f - rot * Vector3.forward * dist; Vector2 S(Vector3 p) { var q = Quaternion.Inverse(rot) * (p - cam); return new Vector2(q.x, q.y) / q.z * px; } return S(a + Vector3.up * (Person * D)).y - S(a).y; }
            for (int i = 0; i < 40; i++) { float m = (lo + hi) * 0.5f; if (H(m) > PersonPx) lo = m; else hi = m; }
            return new LookView { name = name, focus = f, yaw = Yaw, pitch = Pitch, distance = lo, fov = Fov };
        }
    }
}
