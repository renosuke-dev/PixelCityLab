using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 画面の陰影の効果（SSAO）の、強さと半径を変えた版 S0〜S5 を並べる。比べるためだけ。
    /// - 標準の設定（Assets/Settings/PC_RPAsset・Settings/PixelCity_Renderer）は読むだけで、書き換えない。複製を Settings/AoTest に作り、数字だけを変える。
    /// - 使うのは試験用のシーン（Sample4_Town）のカメラだけ（Sample4Ao が、再生中に F キーで切り替える）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 画面の陰影の効果の版 S0〜S5 を作る」。試験用のシーンを作り直したときは、Sample4Scene.Build が AddTo を呼ぶ。
    /// </summary>
    public static class Sample4AoTest
    {
        public const string Folder = "Assets/PixelCity/Settings/AoTest";
        public const string AssetPath = Folder + "/PC_RPAsset_AoTest.asset";
        const string StandardAsset = "Assets/Settings/PC_RPAsset.asset";
        const string StandardRenderer = "Assets/PixelCity/Settings/PixelCity_Renderer.asset";

        /// <summary>版の数字。intensity：強さ。radius：半径（マス。1マス＝4m＝128ドット）。direct：日の当たる所への効き（0〜1）。on：効果の入／切。ほかの設定は標準の複製のまま。</summary>
        public sealed class V { public string name, note; public float intensity = 2.4f, radius = 0.2f, direct = 1f; public bool on = true; }

        public static readonly V[] Versions =
        {
            new V { name = "S0", note = "今の標準" },
            new V { name = "S1", note = "強さを半分", intensity = 1.2f },
            new V { name = "S2", note = "半径を小さく", radius = 0.0625f },
            new V { name = "S3", note = "強さを半分・半径を小さく", intensity = 1.2f, radius = 0.0625f },
            new V { name = "S4", note = "切る", on = false },
            // S5★（21通りを測って選んだ）：半径 16ドットなら、自分の面を避ける余白（カメラからの距離の 0.4%。ふつうの距離で約5ドット）に消されず、足元の暗さが残る。8ドットではほぼ消えた。
            // 強さ 3.2 は、自動販売機と車の下の地面が S1 より暗くなる値。日なたへの効き 0.5 は、日の当たる壁と窓の暗さだけを減らす（日かげの足元は変わらない）。
            new V { name = "S5", note = "Claude Code の案", intensity = 3.2f, radius = 0.125f, direct = 0.5f },
        };

        public static string Label(V v) => v.on ? $"{v.name} {v.note}（強さ {v.intensity:0.##}・半径 {v.radius * 128f:0.#}ドット{(v.direct < 1f ? $"・日なたへの効き {v.direct:0.##}" : "")}）" : $"{v.name} {v.note}（効果なし）";

        static string RendererPath(V v) => $"{Folder}/PixelCity_Renderer_Ao{v.name}.asset";

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/画面の陰影の効果の版 S0〜S5 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        /// <summary>設定の複製を作り（あれば数字を入れ直し）、試験用のシーンに切り替えの部品を置いて保存する。</summary>
        public static string Build()
        {
            string log = BuildAssets();
            var scene = EditorSceneManager.OpenScene(Sample4Scene.ScenePath, OpenSceneMode.Single);
            log += "\n" + AddTo(Object.FindFirstObjectByType<Sample4Switcher>());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return log;
        }

        public static string BuildAssets()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/PixelCity/Settings", "AoTest");
            var list = new List<Object>();
            foreach (var v in Versions.Skip(1))
            {
                if (AssetDatabase.LoadAssetAtPath<Object>(RendererPath(v)) == null) AssetDatabase.CopyAsset(StandardRenderer, RendererPath(v));
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath(v));
                Set(data, v); list.Add(data);
            }
            if (AssetDatabase.LoadAssetAtPath<Object>(AssetPath) == null) AssetDatabase.CopyAsset(StandardAsset, AssetPath);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            var src = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(StandardAsset)).FindProperty("m_RendererDataList");
            list.Insert(0, src.GetArrayElementAtIndex(1).objectReferenceValue); list.Insert(0, src.GetArrayElementAtIndex(0).objectReferenceValue);
            var so = new SerializedObject(asset); var dst = so.FindProperty("m_RendererDataList"); dst.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) dst.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(asset);
            foreach (var o in list.Skip(2)) AssetDatabase.SaveAssetIfDirty(o);
            AssetDatabase.SaveAssetIfDirty(asset);
            return string.Join("\n", Versions.Select(Label));
        }

        /// <summary>複製のレンダラーに、版の数字を入れる（標準のファイルには使わない）。</summary>
        public static void Set(UniversalRendererData data, V v)
        {
            if (AssetDatabase.GetAssetPath(data) == StandardRenderer) throw new InvalidOperationException("標準のレンダラーは書き換えない");
            var f = data.rendererFeatures.First(x => x is ScreenSpaceAmbientOcclusion);
            f.SetActive(v.on);
            var so = new SerializedObject(f);
            so.FindProperty("m_Settings.Intensity").floatValue = v.intensity;
            so.FindProperty("m_Settings.Radius").floatValue = v.radius;
            so.FindProperty("m_Settings.DirectLightingStrength").floatValue = v.direct;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(f); EditorUtility.SetDirty(data);
        }

        public static UniversalRendererData RendererOf(int version) => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath(Versions[version]));

        /// <summary>試験用のシーンの根（見本（4枚比べ））に、切り替えの部品を付ける。</summary>
        public static string AddTo(Sample4Switcher sw)
        {
            var ao = sw.GetComponent<Sample4Ao>(); if (ao == null) ao = sw.gameObject.AddComponent<Sample4Ao>();
            ao.switcher = sw; ao.rig = sw.rig; ao.version = 0;
            ao.aoAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            ao.labels = Versions.Select(Label).ToArray();
            ao.renderers = Enumerable.Range(0, Versions.Length).Select(i => i == 0 ? 1 : i + 1).ToArray();
            EditorUtility.SetDirty(ao);
            return $"画面の陰影の効果の版（F）：{(ao.aoAsset != null ? string.Join("／", ao.labels) : "設定の複製がまだ無い")}";
        }

        /// <summary>編集中の撮影・測定のあいだだけ、版 v を当てる（終わると標準に戻る）。</summary>
        public static IDisposable Use(Sample4Switcher sw, int v)
        {
            var ao = sw.GetComponent<Sample4Ao>(); ao.Apply(v);
            return new Done(() => ao.Restore());
        }

        sealed class Done : IDisposable { readonly Action _a; public Done(Action a) => _a = a; public void Dispose() => _a(); }
    }
}
