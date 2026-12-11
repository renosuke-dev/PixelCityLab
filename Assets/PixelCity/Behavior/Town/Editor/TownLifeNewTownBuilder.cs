using System.Collections.Generic;
using System.Linq;
using PixelCity.Behavior;
using PixelCity.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.BehaviorEditor
{
    /// <summary>
    /// 2026-12-09 描き込みと車と街の直し 塊E：新しい街の候補（NewTown_C3：T2c の形、今回の建物・設備・車、街灯の光源と光の輪）で、街の暮らしを動かす試験用のシーン Scenes/Candidates/NewTownLife_C3.unity を作る（TownLifeT2bBuilder の複製を直した物）。
    /// 中身は TownLife と同じ（住民30人、車10台、時間の変化、曜日、行動、バス、雨）。今の TownLife は変えない。
    /// - 街の暮らしの定義：TownShapeLifeExport が、T2b の道路の形から自動で作る（歩く網、車の経路、信号機の組、一時停止、バスの経路とバス停）。
    /// - シーン：TownShape_T2b の複製から、止まった車と人物を外し、バス停を定義の位置に置き直し、「街の暮らし」を置く。信号機は、立っている腕の組の灯りを出す。
    /// メニュー「PixelCity > 実験B > T2 を直した街の、街の暮らしのシーンを作り直す」。
    /// </summary>
    public static class TownLifeNewTownBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/NewTownLife_C3.unity";

        [MenuItem("PixelCity/実験B/新しい街の候補の、街の暮らしのシーンを作り直す（塊E）")]
        static void Menu() => Debug.Log("[PixelCity] " + Rebuild());

        public static string Rebuild() => Rebuild(NewTownC3.ScenePath, ScenePath, TownShapeLifeExport.SpecPathT2c);

        /// <summary>
        /// 2026-12-09 人物と車の直し 塊D：元の静止の街・作る先・街の定義の置き場所を選べるようにした（標準の街の暮らし Scenes/TownLife.unity も、この作り方で作る）。
        /// 街の定義は T2c の道路の形から書き出し、specPath が TownSpec_T2c.txt でなければ、同じ中身を specPath にも書く。設備の光（塊C）は、バス停を置き直したあとで作り直す。
        /// </summary>
        public static string Rebuild(string sourceScene, string targetScene, string specPath)
        {
            var log = new List<string> { TownShapeLifeExport.WriteT2c() };
            if (specPath != TownShapeLifeExport.SpecPathT2c)
            {
                System.IO.File.WriteAllText(specPath, System.IO.File.ReadAllText(TownShapeLifeExport.SpecPathT2c).Replace("# 新しい街の候補（T2c の形）の、街の暮らしの定義", "# 標準の街（2026-12-09 から。T2c の形）の、街の暮らしの定義"), new System.Text.UTF8Encoding(false));
                AssetDatabase.ImportAsset(specPath); log.Add("保存：" + specPath);
            }
            var spec = TownSpec.Parse(System.IO.File.ReadAllText(specPath));
            var L = new TownShapeT2c(); L.Define();
            var yellowOn = TownLifeBuilder.EnsureYellowOn();
            TownLabBuilder.CopySceneKeepGuid(sourceScene, targetScene); // 静止の街から
            var scene = EditorSceneManager.OpenScene(targetScene, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects().Where(g => g.name == "人物" || g.name == "車" || g.name == "街の暮らし" || g.name.StartsWith("人物を写す位置") || g.name == "新しい街の候補の位置").ToList()) Object.DestroyImmediate(go);
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("バス停")).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(t);
            var busStopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/BusStop01_C3.prefab");
            foreach (var (name, pos, outward, _) in spec.BusStops)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(busStopPrefab, props.transform);
                // バス停の Prefab の表（ローカル −Z）を道路の側（outward）へ
                float yaw = Mathf.Atan2(-(float)outward.X, -(float)outward.Z) * Mathf.Rad2Deg;
                go.transform.SetPositionAndRotation(new Vector3((float)pos.X, 0f, (float)pos.Z), Quaternion.Euler(0f, yaw, 0f));
                go.name = name;
            }
            var root = new GameObject("街の暮らし");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var driver = root.AddComponent<TownLifeDriver>();
            driver.townSpec = AssetDatabase.LoadAssetAtPath<TextAsset>(specPath);
            foreach (var n in new[] { "Man", "Woman", "Elder", "Worker", "Child" })
                foreach (var v in new[] { "A", "B", "C" })
                    driver.personPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_{n}_{v}.prefab"));
            foreach (var c in new[] { "Car01_C3_Red", "Car01_C3_Blue", "Car01_C3_White", "Car01_C3_Silver", "Van01_C3", "Truck01_C3", "Bus01_C3" }) driver.carPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c}.prefab"));
            driver.sitWoman = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitWoman.prefab");
            driver.sitMan = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitMan.prefab");
            root.AddComponent<TownRain>().driver = driver;
            var overlay = root.AddComponent<TownLifeOverlay>();
            overlay.targetCamera = SceneShot.MainCamera();
            var tod = root.AddComponent<TownTimeOfDay>();
            tod.driver = driver; tod.sun = LightPresets.FindSun();
            tod.lampMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat"); // 今回の街灯の灯具
            tod.windowLights = LightPresets.WindowLights();
            // 信号機：名前の「・道の名前」から、立っている腕を探し、その腕の組の灯り（組 0＝東西の時間）を出す
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            int heads = 0;
            foreach (Transform t in props.transform)
            {
                if (!t.name.StartsWith("信号機（")) continue;
                string tname = t.name.Replace("（今回）", ""); // 新しい街の候補では、名前の後ろに「（今回）」が付いている
                string inner = tname.Substring(4, tname.Length - 5); var parts = inner.Split('・');
                int node = B.L.nodes.FindIndex(n => n.name == parts[0]);
                int k = B.L.roads.FindIndex(r => r.name == parts[parts.Length - 1]);
                if (node < 0 || k < 0 || !B.junctions.TryGetValue(node, out var J)) continue;
                var arm = J.arms.First(a => a.k == k && (B.L.roads[k].a == node) == a.atA);
                int group = Mathf.Abs(Vector2.Dot(arm.d, J.arms[0].d)) > 0.7f ? 0 : 1;
                var h = t.gameObject.AddComponent<TownSignalHead>();
                h.driver = driver; h.crossing = J.c; h.eastWest = group == 0;
                var baseMats = t.GetComponentInChildren<MeshRenderer>().sharedMaterials;
                Material[] Set(string g, Material y, string r) { var a = (Material[])baseMats.Clone(); a[1] = M(g); a[2] = y; a[3] = M(r); return a; }
                h.green = Set("M_LampGreenOn", M("M_LampYellowOff"), "M_LampRedOff");
                h.yellow = Set("M_LampGreenOff", yellowOn, "M_LampRedOff");
                h.red = Set("M_LampGreenOff", M("M_LampYellowOff"), "M_LampRedOn");
                heads++;
            }
            log.Add($"信号機の灯り：{heads}基、バス停 {spec.BusStops.Count}");
            log.Add(PropGlowsC3.Build(scene, true)); // 2026-12-09 塊C：バス停を置き直したので、設備の光を作り直す
            log.Add(BlenderCarScene.StopNaN()); // 2026-12-11 軽くする 塊0：念のための守り（車の形の傷は、VehicleForm で直した）
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + targetScene);
            return string.Join("\n", log);
        }
    }
}
