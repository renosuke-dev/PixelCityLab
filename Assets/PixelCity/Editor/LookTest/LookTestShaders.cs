using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B（自作シェーダーの候補。本人の1行「シェーダーの試しも可」による。試験用のシーンだけで使う）。
    /// - S1：光の明暗を段に丸める Shader Graph（SG_LookTest_StepLit）。標準の Lit のマテリアルを、絵・色・法線マップ・発光を写した複製に、その場で差し替える（LookTestSwitcher）。
    ///   段の数：S1_3＝3段（0・半分・全部）、S1_2＝2段（0・全部）。光の向き・影・光の色・環境光・SSAO はそのまま。
    /// - S2：画面全体の後処理（SG_LookTest_ScreenPost）。URP 標準の Full Screen Pass Renderer Feature で、画面効果のあと（After Rendering Post Processing）に掛ける。
    ///   レンダラーの複製 PixelCity_Renderer_Post（標準の PixelCity_Renderer の複製に、この処理を1つ足した物）を、URP の設定の複製の4番目（番号3）に入れる。
    /// メニュー「PixelCity > 見た目の上限テスト2 > 塊B のマテリアルとレンダラーを作る」。
    /// </summary>
    public static class LookTestShaders
    {
        public const string StepLitMat = LookTestP4Builder.MatFolder + "/M_LookTest_StepLit.mat";
        public const string PostMat = LookTestP4Builder.MatFolder + "/M_LookTest_ScreenPost.mat";

        [MenuItem("PixelCity/見た目の上限テスト2/塊B のマテリアルとレンダラーを作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>();
            var stepShader = AssetDatabase.LoadAssetAtPath<Shader>(LookTestShaderGraphs.StepLitPath);
            var postShader = AssetDatabase.LoadAssetAtPath<Shader>(LookTestShaderGraphs.ScreenPostPath);
            if (stepShader == null || postShader == null) log.Add(LookTestShaderGraphs.BuildAll());
            stepShader = AssetDatabase.LoadAssetAtPath<Shader>(LookTestShaderGraphs.StepLitPath);
            postShader = AssetDatabase.LoadAssetAtPath<Shader>(LookTestShaderGraphs.ScreenPostPath);
            var step = Ensure(StepLitMat, stepShader);
            var post = Ensure(PostMat, postShader);
            // 色の表：P4-A（48色）。1色1ドット、点で読む
            string palPath = LookTestP4Builder.PalettePath(0);
            var imp = (TextureImporter)AssetImporter.GetAtPath(palPath);
            if (imp != null && (imp.filterMode != FilterMode.Point || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed))
            {
                imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.wrapMode = TextureWrapMode.Clamp; imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }
            var pal = AssetDatabase.LoadAssetAtPath<Texture2D>(palPath);
            post.SetTexture("_PaletteTex", pal); post.SetFloat("_PaletteSize", pal != null ? pal.width : 48);
            post.SetFloat("_Palette", 0f); post.SetFloat("_Dither", 0f); post.SetFloat("_Outline", 0f); post.SetFloat("_OutlineDark", 0.35f);
            EditorUtility.SetDirty(post);
            log.Add($"マテリアル：{StepLitMat}、{PostMat}（色の表 {palPath}）");

            // 後処理を足したレンダラーの複製
            if (AssetDatabase.LoadAssetAtPath<Object>(LookTestSceneBuilder.PostRendererPath) == null)
                AssetDatabase.CopyAsset("Assets/PixelCity/Settings/PixelCity_Renderer.asset", LookTestSceneBuilder.PostRendererPath);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(LookTestSceneBuilder.PostRendererPath);
            var feature = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "LookTest_ScreenPost";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures"); list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                var map = so.FindProperty("m_RendererFeatureMap"); map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Add("Full Screen Pass を足した：" + LookTestSceneBuilder.PostRendererPath);
            }
            feature.passMaterial = post;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.fetchColorBuffer = true;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static Material Ensure(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        public static void Attach(LookTestSwitcher sw, List<string> log)
        {
            sw.toonTemplate = AssetDatabase.LoadAssetAtPath<Material>(StepLitMat);
            sw.postMaterial = AssetDatabase.LoadAssetAtPath<Material>(PostMat);
            sw.rendererPost = 3;
            log.Add(sw.toonTemplate != null ? "塊B：S1・S2 のマテリアルをつないだ" : "塊B のマテリアルがまだ無い（S1〜S3 は選べない）");
        }
    }
}
