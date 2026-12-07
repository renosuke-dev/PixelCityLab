using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 自然物の一覧の撮影（2026-12-07 Phase 2 塊C）。撮影用のシーン TownLab_自然物一覧 を TownLab の複製から作り（建物と自然物は外す）、
    /// 10種を同じ場所 Spot に、番号ごとの子「一覧_番号」として置く。撮るときは1つだけを表示し、同じ光（夕方）・街角の距離（L2 と同じ画角・俯角・距離）で撮る。
    /// 風のコマ（Wind）は再生中に、PixelWind の時間を決めた値に進めて撮る（再生中だけ風が吹くため）。
    /// </summary>
    public static class NatureGallery
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/TownLab_自然物一覧.unity";
        public static readonly Vector3 Spot = new Vector3(6f, 0f, 8f);

        public class Item { public int no; public string name; public Vector3 focus; public bool sways; }

        public static readonly Item[] Items =
        {
            new Item { no = 1, name = "針葉樹", focus = new Vector3(0f, 1.1f, 0f), sways = true },
            new Item { no = 2, name = "小さい広葉樹（街路樹）", focus = new Vector3(0f, 0.55f, 0f), sways = true },
            new Item { no = 3, name = "生け垣", focus = new Vector3(0f, 0.15f, 0f), sways = true },
            new Item { no = 4, name = "花壇の花（赤・黄・白）", focus = new Vector3(0f, 0.08f, 0f), sways = true },
            new Item { no = 5, name = "ツタ（住宅01の壁）", focus = new Vector3(0.3f, 0.5f, 0f), sways = true },
            new Item { no = 6, name = "庭石・岩（3個組）", focus = new Vector3(0.05f, 0.07f, -0.05f), sways = false },
            new Item { no = 7, name = "背の高い草（ススキ・葦）", focus = new Vector3(0f, 0.22f, 0f), sways = true },
            new Item { no = 8, name = "花の咲く木", focus = new Vector3(0f, 0.7f, 0f), sways = true },
            new Item { no = 9, name = "切り株・倒木", focus = new Vector3(0.05f, 0.06f, 0.05f), sways = false },
            new Item { no = 10, name = "鉢植え", focus = new Vector3(0.02f, 0.1f, 0.02f), sways = false },
        };

        static NaturePlacement P(string prefab, float dx, float dz, float yaw = 0f, float scale = 1f) =>
            new NaturePlacement { label = prefab, prefab = prefab, position = Spot + new Vector3(dx, 0f, dz), yaw = yaw, scale = scale };

        static PlantPatch Patch(PlantCardKind kind, float dx, float dz, float radius, int count, int seed, float baseHeight, Vector2 box, params float[] w) =>
            new PlantPatch { label = kind.ToString(), kind = kind, center = new Vector2(Spot.x + dx, Spot.z + dz), radius = radius, box = box, count = count, seed = seed, baseHeight = baseHeight, variantWeights = w.ToList() };

        static (List<NaturePlacement>, List<PlantPatch>) Contents(int no)
        {
            const float pot = 0.125f - 0.015625f, bed = 0.09375f - 1f / 128f; // 花壇の高さは 2026-12-07 建物と設備で12ドットに
            var p = new List<NaturePlacement>(); var c = new List<PlantPatch>();
            switch (no)
            {
                case 1: p.Add(P("Conifer01", 0f, 0f)); break;
                case 2: p.Add(P("StreetTree01", 0f, 0f, 15f)); break;
                case 3: p.Add(P("Hedge01", 0f, 0f)); break;
                case 4: { p.Add(P("FlowerBed01", 0f, 0f)); var fp = Patch(PlantCardKind.FlowerLarge, 0f, 0f, 0f, 13, 21, bed, new Vector2(0.76f, 0.09f), 1f, 1f, 1f, 0f); fp.even = true; c.Add(fp); break; } // 2026-12-07 建物と設備：花壇を約1.4倍、花は大きめの株を2列
                case 5: p.Add(P("House01", 0.3f, 1.0f)); p.Add(P("Ivy01", 0f, 0f)); break; // 住宅01の表の壁（z＝Spot）に沿わせる。TownLab と同じ位置関係
                case 6: p.Add(P("RockSet01", 0f, 0f, 20f)); break;
                case 7: c.Add(Patch(PlantCardKind.TallGrass, 0f, 0f, 0.28f, 7, 41, 0f, Vector2.zero, 1f, 0.6f, 0.8f, 1f)); break;
                case 8: p.Add(P("BlossomTree01", 0f, 0f, 30f)); break;
                case 9: p.Add(P("Stump01", -0.25f, -0.05f)); p.Add(P("Log01", 0.25f, 0.2f, 25f)); break;
                case 10:
                    p.Add(P("Pot01", -0.2f, 0f, 0f, 1f)); p.Add(P("Pot01", 0.05f, 0.14f, 30f, 0.85f)); p.Add(P("Pot01", 0.26f, -0.06f, 10f, 1.2f));
                    c.Add(Patch(PlantCardKind.Flower, -0.2f, 0f, 0.02f, 2, 31, pot, Vector2.zero, 1f, 0f, 0f, 0f));
                    c.Add(Patch(PlantCardKind.Flower, 0.05f, 0.14f, 0.015f, 2, 32, pot * 0.85f, Vector2.zero, 0f, 1f, 0f, 0f));
                    c.Add(Patch(PlantCardKind.GrassTuft, 0.26f, -0.06f, 0.01f, 1, 33, pot * 1.2f, Vector2.zero));
                    break;
            }
            return (p, c);
        }

        static string Group(int no) => $"一覧_{no:00}";

        /// <summary>撮影用のシーンを作り直す（TownLab の複製。建物・自然物・TownLab の草花の一部は外す）。</summary>
        public static string BuildScene()
        {
            TownLabBuilder.CopySceneKeepGuid(TownLabBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Cafe01" || go.name == "House01" || go.name == TownNatureBuilder.RootName || go.name == "設備" || go.name == "建物") UnityEngine.Object.DestroyImmediate(go); // 設備・建物は 2026-12-07 建物と設備から
            var spec = TownNatureBuilder.LoadOrCreate();
            TownNatureBuilder.EnsureMaterials(spec);
            foreach (var item in Items)
            {
                var g = new GameObject(Group(item.no));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene);
                var (places, patches) = Contents(item.no);
                foreach (var pl in places) TownNatureBuilder.PlacePrefab(pl, g.transform);
                foreach (var pa in patches) TownNatureBuilder.PlacePatch(spec, pa, g.transform);
                g.SetActive(false);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "撮影用のシーン：" + ScenePath;
        }

        static void Show(int no)
        {
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
                if (go.name.StartsWith("一覧_")) go.SetActive(go.name == Group(no));
        }

        static void ShotItem(Item item, string path)
        {
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            var st = rig.street;
            SceneShot.ShotView(path, Spot + item.focus, TownLabBuilder.HomeYaw, st.pitch, st.distance, st.fieldOfView);
        }

        /// <summary>10種を1つずつ撮る（編集中。風は止まった状態）。光は夕方（シーンの値）。</summary>
        public static string ShootList(string outDir)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(outDir);
            var log = new List<string>();
            foreach (var item in Items)
            {
                Show(item.no);
                string path = Path.Combine(outDir, $"item_{item.no:00}.png");
                ShotItem(item, path);
                log.Add($"{item.no}\t{item.name}\t{path}");
            }
            Show(-1);
            return string.Join("\n", log);
        }

        /// <summary>
        /// 風のコマ（再生中に呼ぶ）。一時停止し、PixelWind の時間を t0 から step 秒ずつ進めて、揺れる物を1つずつ撮る。
        /// 風の時間（_time）は内部の値なので、リフレクションで書き、シェーダーへの受け渡し（Push）も呼ぶ。
        /// </summary>
        public static string ShootWind(string outDir, float t0 = 3f, float step = 0.25f, int frames = 8)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("再生中に呼んでください");
            EditorApplication.isPaused = true;
            Directory.CreateDirectory(outDir);
            var wind = UnityEngine.Object.FindFirstObjectByType<PixelWind>();
            var timeField = typeof(PixelWind).GetField("_time", BindingFlags.NonPublic | BindingFlags.Instance);
            var push = typeof(PixelWind).GetMethod("Push", BindingFlags.NonPublic | BindingFlags.Instance);
            var log = new List<string>();
            foreach (var item in Items.Where(i => i.sways))
            {
                Show(item.no);
                for (int f = 0; f < frames; f++)
                {
                    timeField.SetValue(wind, t0 + f * step);
                    push.Invoke(wind, null);
                    string path = Path.Combine(outDir, $"wind_{item.no:00}_{f}.png");
                    ShotItem(item, path);
                    log.Add(path);
                }
            }
            return $"風のコマ {log.Count}枚（強さ {wind.Strength}、時間 {t0}〜{t0 + (frames - 1) * step} 秒）";
        }
    }
}
