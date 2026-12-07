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
    /// 実験B Phase B-2 のシーン（Scenes/TownLife.unity）と、街の定義（Behavior/Town/TownSpec_StandardTown.txt）を作る（2026-12-08 まとめ作業 塊F）。
    /// - 街の定義：32棟の標準の街（StandardTownLayout）の建物から、住宅（定員：アパート3人、ほか1人）、職場（工場・倉庫・花屋・本屋・大きな店）、
    ///   外食の店（カフェ・パン屋）と、その入口・営業時間を書き出す。道路と信号機の位置も。
    /// - シーン：StandardTown（静止の街）の複製から、止まった車と人物を外し、「街の暮らし」（TownLifeDriver・TownLifeOverlay・TownTimeOfDay）を置く。
    ///   信号機には TownSignalHead を付ける。StandardTown は変えない。
    /// メニュー「PixelCity > 実験B > 街の暮らしのシーンを作り直す」。
    /// </summary>
    public static class TownLifeBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/TownLife.unity";
        public const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_StandardTown.txt";

        /// <summary>営業時間（2026-12-08 仮に決めた。E3：閉まっている時間がある店）。</summary>
        static string Hours(string prefab)
        {
            if (prefab == "Cafe01") return "7:00-10:30,11:30-14:30,17:00-21:30";
            if (prefab == "Shop02a") return "7:00-12:00,15:00-19:00";
            if (prefab == "Shop02b") return "9:00-19:00";
            if (prefab == "Shop03") return "10:00-20:00";
            if (prefab == "Shop04") return "9:00-21:00";
            if (prefab == "Factory01") return "7:30-18:30";
            if (prefab == "Warehouse02") return "8:00-17:30";
            return "";
        }

        public static TownSpec ExportSpec()
        {
            var L = StandardTownBuilder.Town;
            var spec = new TownSpec { Width = L.Width, Depth = L.Depth };
            foreach (var x in L.RoadX) spec.RoadX.Add(x);
            foreach (var z in L.RoadZ) spec.RoadZ.Add(z);
            foreach (var s in L.Signals) spec.Signals.Add(new Vec2(s.x, s.y));
            var counts = new Dictionary<string, int>();
            foreach (var l in L.Lots())
            {
                string code = l.label.Split(' ')[0];
                counts[code] = counts.TryGetValue(code, out int n) ? n + 1 : 1;
                string block = BlockName(l.block);
                var fp = l.fp;
                Vec2 door, outward; PlaceKind kind; int cap = 0;
                if (l.house)
                {
                    float zf = l.face == 'S' ? fp.yMin : fp.yMax;
                    outward = new Vec2(0, l.face == 'S' ? -1 : 1);
                    door = new Vec2(l.door, zf + (float)outward.Z * 0.05f);
                    kind = PlaceKind.Home; cap = l.prefab.StartsWith("Apartment") ? 3 : 1;
                }
                else
                {
                    // 店・工場：表の面の中央（工場と S4 は西、ほかは南か北）。カフェはテラスの上
                    if (Mathf.Abs(l.yaw - 90f) < 1f) { outward = new Vec2(-1, 0); door = new Vec2(fp.xMin + 0.05f, fp.center.y); }
                    else if (Mathf.Abs(l.yaw) < 1f) { outward = new Vec2(0, -1); door = new Vec2(l.prefab == "Cafe01" ? l.pos.x - 0.3f : fp.center.x, fp.yMin + (l.prefab == "Cafe01" ? 0.28f : 0.05f)); }
                    else { outward = new Vec2(0, 1); door = new Vec2(fp.center.x, fp.yMax - 0.05f); }
                    kind = l.prefab == "Cafe01" || l.prefab == "Shop02a" ? PlaceKind.Restaurant : PlaceKind.Work;
                }
                spec.Places.Add(new TownSpec.PlaceSpec
                {
                    Name = $"{code} {ShortName(l.prefab)}（{block}）", Kind = kind, Capacity = cap,
                    Center = new Vec2(fp.center.x, fp.center.y), Size = new Vec2(fp.width, fp.height), Height = 1.7,
                    Door = door, Outward = outward, Hours = Hours(l.prefab), Prefab = l.prefab,
                });
            }
            return spec;
        }

        static string ShortName(string prefab)
        {
            if (prefab.StartsWith("House")) return "住宅";
            if (prefab.StartsWith("Apartment")) return "アパート";
            if (prefab == "Cafe01") return "カフェ";
            if (prefab == "Shop02a") return "パン屋";
            if (prefab == "Shop02b") return "花屋";
            if (prefab == "Shop03") return "本屋";
            if (prefab == "Shop04") return "大きな店";
            if (prefab == "Factory01") return "工場";
            if (prefab == "Warehouse02") return "倉庫";
            return prefab;
        }

        static string BlockName(Rect b)
        {
            for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) if (StandardTownLayout.Block(c, r) == b) return $"C{c + 1}R{r + 1}";
            return "?";
        }

        [MenuItem("PixelCity/実験B/街の暮らしのシーンを作り直す")]
        public static void Menu() => Debug.Log("[PixelCity] " + Rebuild());

        public static string Rebuild()
        {
            var log = new List<string>();
            var spec = ExportSpec();
            System.IO.File.WriteAllText(SpecPath, spec.ToText(), new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(SpecPath);
            log.Add($"街の定義：建物 {spec.Places.Count}（住宅 {spec.Places.Count(p => p.Kind == PlaceKind.Home)}、職場 {spec.Places.Count(p => p.Kind == PlaceKind.Work)}、外食の店 {spec.Places.Count(p => p.Kind == PlaceKind.Restaurant)}）");
            var yellowOn = EnsureYellowOn();

            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects().Where(g => g.name == "人物" || g.name == "車" || g.name == "街の暮らし").ToList()) Object.DestroyImmediate(go);
            var root = new GameObject("街の暮らし");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var driver = root.AddComponent<TownLifeDriver>();
            driver.townSpec = AssetDatabase.LoadAssetAtPath<TextAsset>(SpecPath);
            foreach (var name in new[] { "Man", "Woman", "Elder", "Worker" })
                foreach (var v in new[] { "A", "B", "C" })
                    driver.personPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_{name}_{v}.prefab"));
            foreach (var c in VehicleBuilder.Catalog) driver.carPrefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c.name}.prefab"));
            var overlay = root.AddComponent<TownLifeOverlay>();
            overlay.targetCamera = SceneShot.MainCamera();
            var tod = root.AddComponent<TownTimeOfDay>();
            tod.driver = driver; tod.sun = LightPresets.FindSun();
            tod.lampMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{StreetPropsBuilder.LampGlowMaterial}.mat");
            tod.windowLights = LightPresets.WindowLights();
            // 信号機
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            var L = StandardTownBuilder.Town; int heads = 0;
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            foreach (Transform t in props.transform)
            {
                if (!t.name.StartsWith("信号機（")) continue;
                string cross = t.name.Substring(4, 3); // 例 A×S
                float cx = L.RoadX["ABC".IndexOf(cross[0])], cz = L.RoadZ["SMN".IndexOf(cross[2])];
                var h = t.gameObject.AddComponent<TownSignalHead>();
                h.driver = driver; h.crossing = new Vector2(cx, cz); h.eastWest = t.name.Contains("東へ") || t.name.Contains("西へ");
                var baseMats = t.GetComponentInChildren<MeshRenderer>().sharedMaterials;
                Material[] Set(string g, Material y, string r) { var a = (Material[])baseMats.Clone(); a[1] = M(g); a[2] = y; a[3] = M(r); return a; }
                h.green = Set("M_LampGreenOn", M("M_LampYellowOff"), "M_LampRedOff");
                h.yellow = Set("M_LampGreenOff", yellowOn, "M_LampRedOff");
                h.red = Set("M_LampGreenOff", M("M_LampYellowOff"), "M_LampRedOn");
                heads++;
            }
            log.Add($"信号機の灯り：{heads}基");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        /// <summary>信号の黄の点いた灯り（光って見える素材）。無ければ、青の点いた灯りを写して色を変える。</summary>
        static Material EnsureYellowOn()
        {
            string path = $"{PixelAssetUtil.MaterialFolder}/M_LampYellowOn.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var src = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGreenOn.mat");
            m = new Material(src) { name = "M_LampYellowOn" };
            m.SetColor("_BaseColor", new Color32(0xF0, 0xC4, 0x48, 0xFF));
            m.SetColor("_EmissionColor", new Color(1.3f, 0.95f, 0.2f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
