using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 塊A：人物の光の受け方 P3 の素材（M_Person_*_P3：元の素材の複製に、発光＝同じ絵・色は黒を足した物。下限の明るさは PersonBillboard が描くたびに入れる）を作り、
    /// 開いているシーンに PersonLightingMode を置く。元の M_Person_* は変えない。
    /// </summary>
    public static class PersonLightingSetup
    {
        public const string Suffix = "_P3";

        [MenuItem("PixelCity/人物の光の受け方/P3 の素材を作る")]
        public static void MenuMaterials() => Debug.Log("[PixelCity] " + BuildMaterials());

        [MenuItem("PixelCity/人物の光の受け方/開いているシーンを P3 にする")]
        public static void MenuScene() => Debug.Log("[PixelCity] " + SetupScene(PersonLighting.P3_カメラ側と下限));

        public static List<Material> Sources() => AssetDatabase.FindAssets("t:Material M_Person_", new[] { PixelAssetUtil.MaterialFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null && m.name.StartsWith("M_Person_") && !m.name.EndsWith(Suffix))
            .OrderBy(m => m.name).ToList();

        public static string BuildMaterials()
        {
            var log = new List<string>();
            foreach (var src in Sources())
            {
                string path = $"{PixelAssetUtil.MaterialFolder}/{src.name}{Suffix}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool created = m == null;
                if (created) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
                else m.CopyPropertiesFromMaterial(src);
                m.name = src.name + Suffix;
                m.shaderKeywords = src.shaderKeywords;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetTexture("_EmissionMap", src.GetTexture("_BaseMap"));
                m.SetColor("_EmissionColor", Color.black);
                EditorUtility.SetDirty(m);
                log.Add((created ? "作った：" : "更新：") + path);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>開いているシーンに PersonLightingMode を置き（あれば直し）、P3 の素材の対応を入れる。保存は呼ぶ側。</summary>
        public static string SetupScene(PersonLighting mode, float floor = 0.6f)
        {
            var scene = EditorSceneManager.GetActiveScene();
            var plm = Object.FindFirstObjectByType<PersonLightingMode>();
            if (plm == null)
            {
                var go = new GameObject("人物の光の受け方");
                EditorSceneManager.MoveGameObjectToScene(go, scene);
                plm = go.AddComponent<PersonLightingMode>();
            }
            var from = new List<Material>(); var to = new List<Material>();
            foreach (var src in Sources())
            {
                var v = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{src.name}{Suffix}.mat");
                if (v != null) { from.Add(src); to.Add(v); }
            }
            plm.mode = mode; plm.floor = floor; plm.p3From = from.ToArray(); plm.p3To = to.ToArray();
            EditorUtility.SetDirty(plm); EditorSceneManager.MarkSceneDirty(scene);
            plm.Apply();
            return $"{scene.name}：人物の光 {mode}（下限 {floor}）、P3 の素材 {to.Count}";
        }
    }
}
