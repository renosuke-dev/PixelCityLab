using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 建物と設備の一覧の撮影（2026-12-07 建物と設備 塊F）。自然物の一覧の撮影用のシーン（TownLab_自然物一覧：建物・自然物・設備のない芝生）を開き、
    /// 撮影の場所 NatureGallery.Spot に Prefab を1つずつ一時的に置いて撮り、消す（シーンは保存しない）。
    /// - 建物：同じ光（夕方）、同じ向き（カメラの向き30°・俯角25°）、同じ距離（16）。いちばん大きい工場（煙突を含む）が入る距離
    /// - 住宅の色違い：住宅01の形の9通り、昼の光、距離9
    /// - 設備：街角の距離（L2 と同じ：距離10・俯角25°・画角30°）、夕方。大きさの目安に、高さ1.7m（54ドット）の棒を右に立てる
    /// </summary>
    public static class BuildingGallery
    {
        public class Item { public string no, name, prefab; public float focusY = 0.8f, poleX = 0.35f, yaw; }

        public static readonly Item[] Buildings =
        {
            new Item { no = "H1", name = "住宅01（見本）", prefab = "House01" },
            new Item { no = "H2", name = "平屋（赤茶×白い塗り壁）", prefab = "House02" },
            new Item { no = "H2", name = "平屋の色違い（緑灰×板張り）", prefab = "House02_GreenGray_Wood" },
            new Item { no = "H3", name = "L字の2階建て（灰青×板張り）", prefab = "House03" },
            new Item { no = "H3", name = "L字の色違い（赤茶×レンガ）", prefab = "House03_RedBrown_Brick" },
            new Item { no = "H4", name = "モダンな家", prefab = "House04" },
            new Item { no = "S1", name = "角のカフェ", prefab = "Cafe01" },
            new Item { no = "S2", name = "間口の狭い商店（緑・BAKERY）", prefab = "Shop02a" },
            new Item { no = "S2", name = "間口の狭い商店（紺・FLOWERS）", prefab = "Shop02b" },
            new Item { no = "S3", name = "3階建ての店舗ビル", prefab = "Shop03" },
            new Item { no = "S4", name = "平屋の大きな店と駐車場", prefab = "Shop04" },
            new Item { no = "S5", name = "アパート", prefab = "Apartment05" },
            new Item { no = "F1", name = "煙突のあるレンガの工場", prefab = "Factory01" },
            new Item { no = "F2", name = "倉庫", prefab = "Warehouse02" },
        };

        public static readonly Item[] Props =
        {
            new Item { no = "E1", name = "街灯", prefab = "StreetLamp01", focusY = 0.45f },
            new Item { no = "E2", name = "ベンチ", prefab = "Bench01", focusY = 0.2f },
            new Item { no = "E3", name = "木の柵（長さ1.0）", prefab = "Fence01_100", focusY = 0.2f, poleX = 1.25f },
            new Item { no = "E4", name = "郵便ポスト", prefab = "PostBox01", focusY = 0.2f },
            new Item { no = "E5", name = "自動販売機", prefab = "Vending01", focusY = 0.25f },
            new Item { no = "E6", name = "バス停", prefab = "BusStop01", focusY = 0.35f, poleX = 0.45f },
            new Item { no = "E7", name = "信号機（青）", prefab = "TrafficSignal01_Green", focusY = 0.6f, poleX = -0.3f },
            new Item { no = "E7", name = "信号機（赤）", prefab = "TrafficSignal01_Red", focusY = 0.6f, poleX = -0.3f },
            new Item { no = "E8", name = "道路標識（丸：最高速度）", prefab = "RoadSignCircle01", focusY = 0.4f },
            new Item { no = "E8", name = "道路標識（三角）", prefab = "RoadSignTriangle01", focusY = 0.4f },
            new Item { no = "E9", name = "消火栓", prefab = "Hydrant01", focusY = 0.2f },
            new Item { no = "E10", name = "ゴミ箱", prefab = "TrashBin01", focusY = 0.2f },
            new Item { no = "A", name = "テーブルと椅子（テラスと屋上）", prefab = "CafeTableSet01", focusY = 0.15f, poleX = 0.45f },
            new Item { no = "A", name = "パラソル", prefab = "Parasol01", focusY = 0.35f, poleX = 0.45f },
            new Item { no = "S2", name = "花の台（花屋の店先）", prefab = "FlowerStand01", focusY = 0.15f },
            new Item { no = "S2", name = "花の入ったバケツ（花屋の店先）", prefab = "FlowerBuckets01", focusY = 0.15f },
        };

        static void OpenStudio()
        {
            EditorSceneManager.OpenScene(NatureGallery.ScenePath, OpenSceneMode.Single);
            foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if (g.name.StartsWith("一覧_")) g.SetActive(false);
        }

        static GameObject Put(string prefab, Vector3 offset, float yaw = 0f)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            if (p == null) throw new System.Exception("Prefab がありません: " + prefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
            go.transform.SetPositionAndRotation(NatureGallery.Spot + offset, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        /// <summary>高さ1.7m（54ドット）、太さ2ドットの棒（大きさの目安）。</summary>
        static GameObject Pole(Vector3 offset)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_PaintWhite.mat");
            float h = 54f / 128f, w = 2f / 128f;
            go.transform.position = NatureGallery.Spot + offset + Vector3.up * h * 0.5f;
            go.transform.localScale = new Vector3(w, h, w);
            return go;
        }

        public static string ShootBuildings(string outDir, float distance = 16f, float focusY = 1.5f)
        {
            OpenStudio(); Directory.CreateDirectory(outDir);
            var log = new List<string>();
            for (int i = 0; i < Buildings.Length; i++)
            {
                var it = Buildings[i];
                var go = Put(it.prefab, Vector3.zero);
                string path = Path.Combine(outDir, $"b_{i:00}.png");
                SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * focusY, TownLabBuilder.HomeYaw, 25f, distance, 30f);
                Object.DestroyImmediate(go);
                log.Add($"{it.no}\t{it.name}\t{path}");
            }
            EditorSceneManager.OpenScene(TownLabBuilder.ScenePath, OpenSceneMode.Single);
            return string.Join("\n", log);
        }

        /// <summary>住宅01の形の9通り（行：屋根の色、列：外壁）。昼の光。</summary>
        public static string ShootHouseVariants(string outDir)
        {
            OpenStudio(); Directory.CreateDirectory(outDir);
            var log = new List<string>();
            var saved = LightPresets.Save();
            try
            {
                LightPresets.Apply(LightPresets.Day, saved);
                foreach (RoofColor r in System.Enum.GetValues(typeof(RoofColor)))
                    foreach (WallFinish w in System.Enum.GetValues(typeof(WallFinish)))
                    {
                        string prefab = r == RoofColor.BlueGray && w == WallFinish.Brick ? "House01" : $"House01_{r}_{w}";
                        var go = Put(prefab, Vector3.zero);
                        string path = Path.Combine(outDir, $"v_{(int)r}{(int)w}.png");
                        SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * 0.8f, TownLabBuilder.HomeYaw, 25f, 9f, 30f);
                        Object.DestroyImmediate(go);
                        log.Add($"{HouseVariantBuilder.Name(r)}×{HouseVariantBuilder.Name(w)}\t{path}");
                    }
            }
            finally { LightPresets.Restore(saved); }
            EditorSceneManager.OpenScene(TownLabBuilder.ScenePath, OpenSceneMode.Single);
            return string.Join("\n", log);
        }

        /// <summary>設備を1つずつ、街角の距離（L2 と同じ距離・俯角・画角）で。夕方。右に高さ1.7mの棒。</summary>
        public static string ShootProps(string outDir)
        {
            OpenStudio(); Directory.CreateDirectory(outDir);
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var st = rig.street;
            var log = new List<string>();
            for (int i = 0; i < Props.Length; i++)
            {
                var it = Props[i];
                var go = Put(it.prefab, Vector3.zero, it.yaw);
                var pole = Pole(new Vector3(it.poleX, 0f, 0f));
                string path = Path.Combine(outDir, $"p_{i:00}.png");
                SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * it.focusY, TownLabBuilder.HomeYaw, st.pitch, st.distance, st.fieldOfView);
                Object.DestroyImmediate(go); Object.DestroyImmediate(pole);
                log.Add($"{it.no}\t{it.name}\t{path}");
            }
            EditorSceneManager.OpenScene(TownLabBuilder.ScenePath, OpenSceneMode.Single);
            return string.Join("\n", log);
        }
    }
}
