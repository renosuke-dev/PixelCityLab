using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// TownLab の自然物を置く（2026-12-07 Phase 2 塊C）。配置は TownNatureSpec（Art/Models/TownNature_Spec.asset）。
    /// シーンの子「自然物」を作り直し、その下に Prefab（樹木・生け垣・岩・切り株・倒木・鉢・ツタ・花壇の枠）と、
    /// 草・花の板のまとまり（PixelBillboards。縦軸のまわりにカメラを向く板。風は草と同じシェーダーで揺れる）を置く。
    /// 住宅01のツタは、シーンの中の住宅01の壁に沿わせて置く別の物（住宅01の Prefab と見本は変えない）。
    /// 作り直し：メニュー「PixelCity > TownLab の自然物を置き直す」。
    /// </summary>
    public static class TownNatureBuilder
    {
        public const string SpecPath = PixelAssetUtil.ModelFolder + "/TownNature_Spec.asset";
        public const string RootName = "自然物";

        public static bool HasSpecs() => AssetDatabase.LoadAssetAtPath<TownNatureSpec>(SpecPath) != null;

        [MenuItem("PixelCity/TownLab の自然物を置き直す")]
        public static void Menu()
        {
            var scene = EditorSceneManager.OpenScene(TownLabBuilder.ScenePath, OpenSceneMode.Single);
            Debug.Log("[PixelCity] " + PlaceInOpenScene());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>自然物の形（樹木・生け垣・岩など）をすべて作り直す。</summary>
        public static string BuildAssets()
        {
            var log = new List<string> { NatureTreeSetup.EnsureAll() };
            foreach (var n in new[] { "StreetTree01_Spec", "Conifer01_Spec", "BlossomTree01_Spec" })
                log.Add(AssetDatabase.GetAssetPath(TreeBuilder.Build(AssetDatabase.LoadAssetAtPath<TreeSpec>($"{PixelAssetUtil.ModelFolder}/{n}.asset"))));
            log.Add(NatureTreeSetup.BuildHedge(AssetDatabase.LoadAssetAtPath<HedgeSpec>($"{PixelAssetUtil.ModelFolder}/Hedge01_Hedge.asset")));
            log.Add(NaturePropsBuilder.BuildAll());
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public static TownNatureSpec LoadOrCreate()
        {
            var spec = AssetDatabase.LoadAssetAtPath<TownNatureSpec>(SpecPath);
            if (spec != null) return spec;
            spec = ScriptableObject.CreateInstance<TownNatureSpec>();
            spec.placements = DefaultPlacements();
            spec.patches = DefaultPatches();
            AssetDatabase.CreateAsset(spec, SpecPath);
            return spec;
        }

        public static void EnsureMaterials(TownNatureSpec s)
        {
            bool c = false;
            if (s.flowerMaterial == null) { s.flowerMaterial = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_FlowerBed", "flower_bed_01.png", m => m.SetFloat("_WindAmplitudeDots", 1.5f)); c = true; }
            if (s.flowerLargeMaterial == null) { s.flowerLargeMaterial = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_FlowerBed02", "flower_bed_02.png", m => m.SetFloat("_WindAmplitudeDots", 1.5f)); c = true; }
            if (s.tallGrassMaterial == null) { s.tallGrassMaterial = NatureTreeSetup.CopyMaterial("M_GrassTuft", "M_GrassTall", "grass_tuft_tall_01.png", m => m.SetFloat("_WindAmplitudeDots", 4f)); c = true; }
            if (s.grassTuftMaterial == null) { s.grassTuftMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_GrassTuft.mat"); c = true; }
            if (c) EditorUtility.SetDirty(s);
        }

        /// <summary>開いているシーンの子「自然物」を作り直す。</summary>
        public static string PlaceInOpenScene()
        {
            var spec = LoadOrCreate();
            EnsureMaterials(spec);
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager_Move(root, scene);
            int prefabs = 0, cards = 0;
            foreach (var p in spec.placements) if (PlacePrefab(p, root.transform) != null) prefabs++;
            foreach (var patch in spec.patches) cards += PlacePatch(spec, patch, root.transform).cards.Count;
            return $"自然物：Prefab {prefabs}個、草・花の板のまとまり {spec.patches.Count}（板 {cards}枚）";
        }

        static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);

        public static GameObject PlacePrefab(NaturePlacement p, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab");
            if (prefab == null) { Debug.LogWarning("[PixelCity] Prefab がありません: " + p.prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = string.IsNullOrEmpty(p.label) ? p.prefab : p.label;
            go.transform.SetPositionAndRotation(p.position, Quaternion.Euler(0f, p.yaw, 0f));
            go.transform.localScale = Vector3.one * p.scale;
            return go;
        }

        /// <summary>草・花の板のまとまり。縦軸のまわりにカメラを向く板（根元が下端）。影を落とし、受ける。L1 では描かない。</summary>
        public static PixelBillboards PlacePatch(TownNatureSpec spec, PlantPatch patch, Transform parent)
        {
            Material mat; float size; int variants = 4;
            switch (patch.kind)
            {
                case PlantCardKind.Flower: mat = spec.flowerMaterial; size = 0.1875f; break;
                case PlantCardKind.FlowerLarge: mat = spec.flowerLargeMaterial; size = 0.21875f; break;
                case PlantCardKind.TallGrass: mat = spec.tallGrassMaterial; size = 0.5f; break;
                default: mat = spec.grassTuftMaterial; size = 0.4375f; break;
            }
            var go = new GameObject(string.IsNullOrEmpty(patch.label) ? patch.kind.ToString() : patch.label);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(patch.center.x, patch.baseHeight, patch.center.y);
            var rnd = new System.Random(patch.seed * 7919 + 3);
            var cards = new List<PixelBillboards.Card>();
            var rot = Quaternion.Euler(0f, patch.yaw, 0f);
            var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
            for (int i = 0; i < patch.count; i++)
            {
                Vector3 local;
                if (patch.even && patch.box.x > 0f && patch.box.y > 0f)
                {
                    // 長い向きにほぼ等間隔（花壇の株）。短い向きはばらばら
                    bool alongX = patch.box.x >= patch.box.y;
                    float along = ((i + 0.5f + ((float)rnd.NextDouble() - 0.5f) * 0.6f) / patch.count - 0.5f) * (alongX ? patch.box.x : patch.box.y);
                    float across = ((float)rnd.NextDouble() - 0.5f) * (alongX ? patch.box.y : patch.box.x);
                    local = rot * (alongX ? new Vector3(along, 0f, across) : new Vector3(across, 0f, along));
                }
                else if (patch.box.x > 0f && patch.box.y > 0f)
                    local = rot * new Vector3(((float)rnd.NextDouble() - 0.5f) * patch.box.x, 0f, ((float)rnd.NextDouble() - 0.5f) * patch.box.y);
                else
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = patch.radius * Mathf.Sqrt((float)rnd.NextDouble());
                    local = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                int variant = Pick(patch.variantWeights, variants, rnd);
                bool mirror = rnd.Next(2) == 1;
                float scale = Mathf.Lerp(patch.scaleRange.x, patch.scaleRange.y, (float)rnd.NextDouble());
                float u0 = (float)variant / variants, u1 = (float)(variant + 1) / variants;
                if (mirror) (u0, u1) = (u1, u0);
                float s = size * scale;
                cards.Add(new PixelBillboards.Card
                {
                    position = local, size = new Vector2(s, s), uvRect = new Vector4(u0, 0f, u1, 1f),
                    normal = Vector3.up, material = 0, phase = Mathf.Repeat(local.x * 0.37f + local.z * 0.61f, 1f),
                });
                min = Vector3.Min(min, local - new Vector3(s, 0f, s));
                max = Vector3.Max(max, local + new Vector3(s, s, s));
            }
            var bb = go.AddComponent<PixelBillboards>();
            bb.facing = PixelBillboards.FacingMode.VerticalAxis;
            bb.pivot = PixelBillboards.PivotMode.Bottom;
            bb.cards = cards;
            bb.materials = new[] { mat };
            bb.drawWithRenderer = false;
            bb.castShadows = ShadowCastingMode.On;
            bb.receiveShadows = true;
            bb.depthBulge = 0.6f;
            bb.grid = 4;
            bb.hideBelowPixelsPerUnit = spec.hideBelowPixelsPerUnit;
            bb.windSwayDots = 0f; bb.windGroupDots = 0f; bb.windAmplitudeDots = 0f; // 揺れはシェーダー（根元は止め、上ほど大きく）
            bb.localBounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one * 0.1f);
            return bb;
        }

        static int Pick(List<float> w, int n, System.Random rnd)
        {
            if (w == null || w.Count == 0) return rnd.Next(n);
            float total = 0f; foreach (var x in w) total += Mathf.Max(0f, x);
            float t = (float)rnd.NextDouble() * total;
            for (int i = 0; i < w.Count; i++) { t -= Mathf.Max(0f, w[i]); if (t < 0f) return Mathf.Min(i, n - 1); }
            return Mathf.Min(w.Count - 1, n - 1);
        }

        // ---- TownLab の配置（初期値） ----
        // カフェ：中心 (0.34375, 1.71875)（2026-12-07 建物と設備で、表を道路から0.5＝2m離した）、外壁 x −0.90625〜1.59375、z 0.59375〜2.84375。入口は表の x −0.656〜−0.406。
        // カフェの前のテラス（敷石、高さ4ドット）：x −0.9375〜2.0、z 0.0625〜0.59375。テラスの上の物は y＝Terrace に置く。
        // 住宅01：中心 (3.75, 1.5)、外壁 x 2.75〜4.75、z 0.5〜2.5。玄関は表の x 3.125〜3.375（前は空ける）。
        // 歩道の芝生の側の端：z＝0.0625（北）、x＝−0.9375（東）、x＝−4.0625（西）。

        /// <summary>カフェの前のテラスの上面の高さ（CafeSpec の前の床の高さ、4ドット）。</summary>
        public const float Terrace = 0.03125f;

        static NaturePlacement PT(string label, string prefab, float x, float z, float yaw = 0f, float scale = 1f) =>
            new NaturePlacement { label = label, prefab = prefab, position = new Vector3(x, Terrace, z), yaw = yaw, scale = scale };

        static NaturePlacement P(string label, string prefab, float x, float z, float yaw = 0f, float scale = 1f) =>
            new NaturePlacement { label = label, prefab = prefab, position = new Vector3(x, 0f, z), yaw = yaw, scale = scale };

        public static List<NaturePlacement> DefaultPlacements() => new List<NaturePlacement>
        {
            // 2 街路樹：歩道沿い。間隔はそろえない
            P("街路樹1（住宅01の前の歩道沿い）", "StreetTree01", 5.35f, 0.34f, 15f),
            P("街路樹2（同じ並び、間隔を変える）", "StreetTree01", 8.05f, 0.30f, 140f),
            P("街路樹3（横の道路沿い）", "StreetTree01", -0.70f, 3.45f, 75f),
            // 3 生け垣：カフェの区画と住宅01の敷地の境目（Z 方向に長さ2.25）
            P("生け垣（住宅01の敷地の境目）", "Hedge01", 2.17f, 1.48f, 90f),
            // 1 針葉樹、8 花の咲く木：空いた区画。L2 の画面に入る所（住宅01の右の奥、カフェの裏）と、交差点の北西の区画（L1 で見える）
            P("針葉樹1（住宅01の右の奥）", "Conifer01", 7.65f, 3.95f, 0f),
            P("針葉樹2（北西の区画）", "Conifer01", -6.05f, 3.35f, 50f),
            P("針葉樹3（北西の区画の奥）", "Conifer01", -7.4f, 5.6f, 20f, 0.85f),
            P("花の咲く木（カフェの裏）", "BlossomTree01", -0.35f, 4.65f, 30f),
            P("花の咲く木（北西の区画）", "BlossomTree01", -6.5f, 0.9f, 150f, 0.9f), // 2026-12-07 建物と設備：北西の角に S2 を置いたので、角から西へ移した（前は -5.05, 1.15）
            // 6 庭石・岩、9 切り株と倒木：住宅01の右の空いた区画（玄関の前と歩道沿いは空ける）
            P("庭石・岩（3個組）", "RockSet01", 6.95f, 1.05f, 20f),
            P("切り株", "Stump01", 7.9f, 1.4f, 0f),
            P("倒木", "Log01", 7.35f, 2.1f, 25f),
            // 10 鉢植え：カフェの入口の両わき（テラスの上）と、横の店の窓のあいだ（歩道）。4 花壇の枠：テラスの歩道側の端（表の2つ目の店の窓の前）と、横の店の窓の下（歩道）
            PT("鉢植え1（入口の左）", "Pot01", -0.79f, 0.49f, 0f, 1.0f),
            PT("鉢植え2（入口の右）", "Pot01", -0.27f, 0.50f, 30f, 0.85f),
            P("鉢植え3（横の店の窓のあいだ）", "Pot01", -1.04f, 1.625f, 10f, 1.2f),
            PT("花壇の枠（テラスの歩道側の端）", "FlowerBed01", 1.0f, 0.1875f, 0f),
            P("花壇の枠（横の店の窓の下）", "FlowerBed01", -1.03125f, 1.15625f, 90f),
            // 5 ツタ：シーンの中の住宅01の表の壁（z＝0.5、外が −Z）。玄関（s 0.5）と1階の窓（s 1.5）のあいだ、s＝0.70 から右へ約0.62
            P("ツタ（住宅01の表の壁）", "Ivy01", 3.45f, 0.5f, 0f),
        };

        static PlantPatch Patch(string label, PlantCardKind kind, float x, float z, float radius, int count, int seed, float baseHeight = 0f, params float[] weights) =>
            new PlantPatch { label = label, kind = kind, center = new Vector2(x, z), radius = radius, count = count, seed = seed, baseHeight = baseHeight, variantWeights = weights.ToList() };

        public static List<PlantPatch> DefaultPatches()
        {
            const float pot = 0.125f - 0.015625f; // 鉢の土の面の高さ（倍率1のとき）
            const float bed = 0.09375f - 1f / 128f; // 花壇の土の面（2026-12-07 建物と設備で花壇の高さを12ドットに）
            return new List<PlantPatch>
            {
                // 4 花壇の花（色3つ：赤・黄・白。横の花壇は白と薄紫）
                // 2026-12-07 建物と設備：花壇を約1.4倍にし、花は大きめの株（FlowerLarge）を2列に
                new PlantPatch { label = "花壇の花（テラスの端）", kind = PlantCardKind.FlowerLarge, center = new Vector2(1.0f, 0.1875f), box = new Vector2(0.76f, 0.09f), count = 13, seed = 21, even = true, baseHeight = Terrace + bed, variantWeights = new List<float> { 1f, 1f, 1f, 0f } },
                new PlantPatch { label = "花壇の花（横）", kind = PlantCardKind.FlowerLarge, center = new Vector2(-1.03125f, 1.15625f), box = new Vector2(0.09f, 0.76f), count = 12, seed = 22, even = true, baseHeight = bed, variantWeights = new List<float> { 0f, 0.5f, 1f, 1f } },
                // 10 鉢植えの植物（2つは花、1つは今の草の房）
                Patch("鉢植え1の花", PlantCardKind.Flower, -0.79f, 0.49f, 0.02f, 2, 31, Terrace + pot * 1.0f, 1f, 0f, 0f, 0f),
                Patch("鉢植え2の花", PlantCardKind.Flower, -0.27f, 0.50f, 0.015f, 2, 32, Terrace + pot * 0.85f, 0f, 1f, 0f, 0f),
                Patch("鉢植え3の草", PlantCardKind.GrassTuft, -1.04f, 1.625f, 0.01f, 1, 33, pot * 1.2f),
                // 7 背の高い草：まとめて置き、何もない区間を長く取る
                Patch("背の高い草（岩のまわり）", PlantCardKind.TallGrass, 6.65f, 1.45f, 0.28f, 7, 41, 0f, 1f, 0.6f, 0.8f, 1f),
                Patch("背の高い草（倒木のそば）", PlantCardKind.TallGrass, 8.2f, 2.05f, 0.22f, 4, 42, 0f, 1f, 0f, 1f, 1f),
                Patch("背の高い草（北西の区画）", PlantCardKind.TallGrass, -6.4f, 2.4f, 0.3f, 6, 43, 0f, 0.5f, 1f, 1f, 0.5f), // 2026-12-07 建物と設備：S2 を避けて移した（前は -5.7, 2.0）
            };
        }
    }
}
