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
    /// 塊E（2026-12-08 Phase 2 光の反映と街角の作り込み）：T2 を直した街（T2b）で、街の暮らしを動かす試験用のシーン Scenes/Candidates/TownLife_T2b.unity を作る。
    /// 中身は TownLife と同じ（住民30人、車10台、時間の変化、曜日、行動、バス、雨）。今の TownLife は変えない。
    /// - 街の暮らしの定義：TownShapeLifeExport が、T2b の道路の形から自動で作る（歩く網、車の経路、信号機の組、一時停止、バスの経路とバス停）。
    /// - シーン：TownShape_T2b の複製から、止まった車と人物を外し、バス停を定義の位置に置き直し、「街の暮らし」を置く。信号機は、立っている腕の組の灯りを出す。
    /// メニュー「PixelCity > 実験B > T2 を直した街の、街の暮らしのシーンを作り直す」。
    /// </summary>
    public static class TownLifeT2bBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/TownLife_T2b.unity";

        [MenuItem("PixelCity/実験B/T2 を直した街の、街の暮らしのシーンを作り直す")]
        static void Menu() => Debug.Log("[PixelCity] " + Rebuild());

        public static string Rebuild()
        {
            var log = new List<string> { TownShapeLifeExport.Write() };
            var spec = TownSpec.Parse(System.IO.File.ReadAllText(TownShapeLifeExport.SpecPath));
            var L = new TownShapeT2Fix(); L.Define();
            var yellowOn = TownLifeBuilder.EnsureYellowOn();
            TownLabBuilder.CopySceneKeepGuid(L.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects().Where(g => g.name == "人物" || g.name == "車" || g.name == "街の暮らし").ToList()) Object.DestroyImmediate(go);
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            foreach (var t in props.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith("バス停")).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(t);
            var busStopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/BusStop01.prefab");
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
            driver.townSpec = AssetDatabase.LoadAssetAtPath<TextAsset>(TownShapeLifeExport.SpecPath);
            foreach (var n in new[] { "Man", "Woman", "Elder", "Worker", "Child" })
                foreach (var v in new[] { "A", "B", "C" })
                    driver.personPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_{n}_{v}.prefab"));
            foreach (var c in VehicleBuilder.Catalog) driver.carPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c.name}.prefab"));
            driver.sitWoman = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitWoman.prefab");
            driver.sitMan = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_SitMan.prefab");
            root.AddComponent<TownRain>().driver = driver;
            var overlay = root.AddComponent<TownLifeOverlay>();
            overlay.targetCamera = SceneShot.MainCamera();
            var tod = root.AddComponent<TownTimeOfDay>();
            tod.driver = driver; tod.sun = LightPresets.FindSun();
            tod.lampMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{StreetPropsBuilder.LampGlowMaterial}.mat");
            tod.windowLights = LightPresets.WindowLights();
            // 信号機：名前の「・道の名前」から、立っている腕を探し、その腕の組の灯り（組 0＝東西の時間）を出す
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2Fix());
            int heads = 0;
            foreach (Transform t in props.transform)
            {
                if (!t.name.StartsWith("信号機（")) continue;
                string inner = t.name.Substring(4, t.name.Length - 5); var parts = inner.Split('・');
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
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }
    }
}
