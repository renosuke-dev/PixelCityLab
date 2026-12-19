using System;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（本人の決定「画面の陰影の効果を、海辺の町でも S1 にする」）：海辺の町だけの、URP の設定の写しを作り、シーンに SeasideAo を置く。
    /// - 標準の設定（Assets/Settings/PC_RPAsset・Settings/PixelCity_Renderer）は読むだけで、書き換えない。
    /// - 写し：Settings/Seaside/PixelCity_Renderer_SeasideS1（PixelCity_Renderer の写し。画面の陰影の効果の強さだけ 1.2。半径 0.2・日なたへの効き 1.0 などは写したまま）、
    ///   Settings/Seaside/PC_RPAsset_Seaside（PC_RPAsset の写し。レンダラーの一覧を 0＝PC_Renderer、1＝SeasideS1 に）。写しは、なければ作る（あれば、強さと一覧だけを入れ直す）。
    ///   ★標準の設定をあとで変えたときは、写しのファイルを消してから、もう一度作る（写しは 2026-12-19 の標準の写し）。
    /// </summary>
    public static class SeasideAoSetup
    {
        public const string Folder = "Assets/PixelCity/Settings/Seaside";
        public const string AssetPath = Folder + "/PC_RPAsset_Seaside.asset";
        public const string RendererPath = Folder + "/PixelCity_Renderer_SeasideS1.asset";
        const string StandardAsset = "Assets/Settings/PC_RPAsset.asset";
        const string StandardRenderer = "Assets/PixelCity/Settings/PixelCity_Renderer.asset";
        /// <summary>S1：強さ 1.2（標準 2.4 の半分）。2026-12-17 の試し（Sample4AoTest の S1）と同じ。</summary>
        public const float Intensity = 1.2f;
        public const string HolderName = "画面の陰影の効果 S1（海辺の町だけ。2026-12-19）";

        public static string BuildAssets()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PixelCity/Settings", "Seaside");
            if (AssetDatabase.LoadAssetAtPath<Object>(RendererPath) == null) AssetDatabase.CopyAsset(StandardRenderer, RendererPath);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (AssetDatabase.GetAssetPath(data) == StandardRenderer) throw new InvalidOperationException("標準のレンダラーは書き換えない");
            var f = data.rendererFeatures.First(x => x is ScreenSpaceAmbientOcclusion);
            var so = new SerializedObject(f);
            so.FindProperty("m_Settings.Intensity").floatValue = Intensity;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(f); EditorUtility.SetDirty(data);
            float radius = so.FindProperty("m_Settings.Radius").floatValue, direct = so.FindProperty("m_Settings.DirectLightingStrength").floatValue;
            if (AssetDatabase.LoadAssetAtPath<Object>(AssetPath) == null) AssetDatabase.CopyAsset(StandardAsset, AssetPath);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            var src = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(StandardAsset)).FindProperty("m_RendererDataList");
            var aso = new SerializedObject(asset); var dst = aso.FindProperty("m_RendererDataList"); dst.arraySize = 2;
            dst.GetArrayElementAtIndex(0).objectReferenceValue = src.GetArrayElementAtIndex(0).objectReferenceValue;
            dst.GetArrayElementAtIndex(1).objectReferenceValue = data;
            aso.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(data); AssetDatabase.SaveAssetIfDirty(asset);
            var std = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(StandardRenderer).rendererFeatures.First(x => x is ScreenSpaceAmbientOcclusion));
            return $"画面の陰影の効果（海辺の町だけ）：写し {AssetPath}・{RendererPath}。強さ {std.FindProperty("m_Settings.Intensity").floatValue:0.##} → {Intensity:0.##}、半径 {radius:0.###}・日なたへの効き {direct:0.##}（標準のまま）";
        }

        /// <summary>シーンの根に SeasideAo を置く（あれば設定を入れ直す）。</summary>
        public static string Attach(UnityEngine.SceneManagement.Scene scene)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            if (asset == null) { BuildAssets(); asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath); }
            var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == HolderName);
            if (go == null) { go = new GameObject(HolderName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene); }
            var ao = go.GetComponent<SeasideAo>(); if (ao == null) ao = go.AddComponent<SeasideAo>();
            ao.seasideAsset = asset; EditorUtility.SetDirty(ao);
            return $"画面の陰影の効果 S1：シーンの根「{HolderName}」の SeasideAo（再生の始めに当て、止めると戻す）";
        }
    }
}
