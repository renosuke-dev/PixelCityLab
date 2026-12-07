using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// TownLab の設備と新しい建物を置く（2026-12-07 建物と設備）。配置は TownPlacementSpec の2つのアセット：
    /// Art/Models/TownProps_Spec.asset（子「設備」）、Art/Models/TownBuildings_Spec.asset（子「建物」）。
    /// アセットが無ければ、このファイルの初期値（DefaultProps・DefaultBuildings）から作る。初期値を変えたら ResetToDefaults で入れ直す。
    /// 作り直し：メニュー「PixelCity > TownLab の設備と建物を置き直す」（TownLab の作り直しからも呼ぶ）。
    /// </summary>
    public static partial class TownPlacementBuilder
    {
        public const string PropsSpecPath = PixelAssetUtil.ModelFolder + "/TownProps_Spec.asset";
        public const string BuildingsSpecPath = PixelAssetUtil.ModelFolder + "/TownBuildings_Spec.asset";

        [MenuItem("PixelCity/TownLab の設備と建物を置き直す")]
        public static void Menu()
        {
            var scene = EditorSceneManager.OpenScene(TownLabBuilder.ScenePath, OpenSceneMode.Single);
            Debug.Log("[PixelCity] " + PlaceInOpenScene());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static TownPlacementSpec Load(string path, string root, System.Func<List<NaturePlacement>> defaults)
        {
            var spec = AssetDatabase.LoadAssetAtPath<TownPlacementSpec>(path);
            if (spec != null) return spec;
            spec = ScriptableObject.CreateInstance<TownPlacementSpec>();
            spec.rootName = root;
            spec.placements = defaults();
            AssetDatabase.CreateAsset(spec, path);
            return spec;
        }

        public static TownPlacementSpec Props() => Load(PropsSpecPath, "設備", DefaultProps);
        public static TownPlacementSpec Buildings() => Load(BuildingsSpecPath, "建物", DefaultBuildings);

        /// <summary>2つのアセットの中身を、このファイルの初期値で入れ直す。</summary>
        public static void ResetToDefaults()
        {
            var p = Props(); p.placements = DefaultProps(); EditorUtility.SetDirty(p);
            var b = Buildings(); b.placements = DefaultBuildings(); EditorUtility.SetDirty(b);
            AssetDatabase.SaveAssets();
        }

        /// <summary>開いているシーンの子「設備」「建物」を作り直す。</summary>
        public static string PlaceInOpenScene()
        {
            var log = new List<string>();
            foreach (var spec in new[] { Props(), Buildings() })
            {
                var scene = EditorSceneManager.GetActiveScene();
                foreach (var old in scene.GetRootGameObjects().Where(g => g.name == spec.rootName).ToList()) Object.DestroyImmediate(old);
                var root = new GameObject(spec.rootName);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                int n = spec.placements.Count(p => TownNatureBuilder.PlacePrefab(p, root.transform) != null);
                log.Add($"{spec.rootName}：Prefab {n}個");
            }
            return string.Join("、", log);
        }

        static NaturePlacement P(string label, string prefab, float x, float y, float z, float yaw = 0f, float scale = 1f) =>
            new NaturePlacement { label = label, prefab = prefab, position = new Vector3(x, y, z), yaw = yaw, scale = scale };

        // ---- 初期値 ----
        // カフェの前のテラス：x −0.9375〜2.0、z 0.0625〜0.59375、上面 y＝TownNatureBuilder.Terrace（4ドット）。
        // 表の店の窓（中心 x 0.21875 と 1.09375）、入口（x −0.53）。日よけは x −0.78〜1.53、壁から z 0.34375 まで、下端の高さ約0.58。

        public static List<NaturePlacement> DefaultProps()
        {
            float t = TownNatureBuilder.Terrace;
            var list = new List<NaturePlacement>
            {
                // 塊A：テーブルと椅子2組。1組目は表の1つ目の店の窓の前（日よけの下）。2組目はカフェの右の端の外（日よけのない所）で、パラソルを立てる
                P("テーブルと椅子1（店の窓の前）", "CafeTableSet01", 0.22f, t, 0.30f, 0f),
                P("テーブルと椅子2（テラスの右の端）", "CafeTableSet01", 1.80f, t, 0.30f, 90f),
                P("パラソル（テーブル2）", "Parasol01", 1.80f, t, 0.30f, 15f),
            };
            list.AddRange(DefaultStreetProps());
            return list;
        }
    }
}
