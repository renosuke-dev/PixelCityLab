using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 見た目の上限テスト2（2026-12-08。指示 Docs/指示_Phase2_見た目の上限テスト2と街の形の候補_20261208.md の塊A・塊B）の試験用のシーンを作る。
    /// - シーン：StandardTown の複製 Scenes/Candidates/LookTest2_Town.unity。StandardTown は変えない。
    /// - URP の設定：PC_RPAsset の複製 Settings/LookTest/PC_RPAsset_LookTest（拡大のしかたは点）。レンダラーの一覧は
    ///   0＝PC_Renderer、1＝PixelCity_Renderer（標準の物をそのまま参照。中身は変えない）、2＝その複製で SSAO なし、3＝塊B の後処理あり。
    /// - 「見た目の上限テスト2」の物に LookTestSwitcher を付け、カメラの位置 K1〜K6 を登録する。
    /// メニュー「PixelCity > 見た目の上限テスト2 > 試験用のシーンを作り直す」。
    /// </summary>
    public static class LookTestSceneBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/LookTest2_Town.unity";
        public const string SettingsFolder = "Assets/PixelCity/Settings/LookTest";
        public const string AssetPath = SettingsFolder + "/PC_RPAsset_LookTest.asset";
        public const string NoSsaoRendererPath = SettingsFolder + "/PixelCity_Renderer_NoSSAO.asset";
        public const string PostRendererPath = SettingsFolder + "/PixelCity_Renderer_Post.asset";
        public const string RootName = "見た目の上限テスト2";
        const string StandardRenderer = "Assets/PixelCity/Settings/PixelCity_Renderer.asset";
        const string StandardAsset = "Assets/Settings/PC_RPAsset.asset";

        /// <summary>
        /// カメラの位置 K1〜K6（注視点・向き・俯角・距離・画角）。向きは CameraRig と同じ（0＝北を見る、90＝東を見る）。
        /// K1・K2 は CameraRig の L1・L2 をそのまま使う。
        /// </summary>
        public static LookView[] Views() => new[]
        {
            new LookView { name = "K1 俯瞰（L1）", rigOverview = true },
            new LookView { name = "K2 街角（L2）", rigStreet = true },
            // K3：カフェ1棟が画面いっぱい（南西の交差点の上から、カフェの角を見る）
            new LookView { name = "K3 建物1棟（カフェ）", focus = new Vector3(8.0f, 0.9f, 8.6f), yaw = 35f, pitch = 16f, distance = 5.2f, fov = 30f },
            // K4：道路 S の北の歩道（街灯 (7.25, 6.18) のすぐ東、x 7.6・z 6.4）に立つ人の目の高さ（1.6m＝0.4）から、東へ通りを見る
            new LookView { name = "K4 歩道の目の高さ", focus = new Vector3(11.6f, 0.26f, 6.54f), yaw = 88f, pitch = 2f, distance = 4.0f, fov = 50f },
            // K5：車1台と街灯と人物（道路 A を南へ行く赤い車 (5.56, 7.50)、街灯 (6.18, 7.25)、カフェの角の男性 (6.38, 6.78)。A×S の交差点の上から）
            new LookView { name = "K5 近景（車・街灯・人物）", focus = new Vector3(5.9f, 0.3f, 7.1f), yaw = 20f, pitch = 14f, distance = 3.5f, fov = 30f },
            // K6：低い角度の斜め上（L1 と L2 の中間の距離。向きを変え、南東から北西を見る）
            new LookView { name = "K6 低い斜め上（向きを変える）", focus = new Vector3(12.0f, 0.5f, 11.0f), yaw = 315f, pitch = 22f, distance = 26f, fov = 30f },
        };

        [MenuItem("PixelCity/見た目の上限テスト2/試験用のシーンを作り直す")]
        static void Menu()
        {
            if (!EditorUtility.DisplayDialog("試験用のシーンを作り直す", ScenePath + " を、StandardTown の複製から作り直します。", "作り直す", "やめる")) return;
            Debug.Log("[PixelCity] " + Build());
        }

        public static string Build()
        {
            var log = new List<string>();
            EnsureFolder(SettingsFolder);
            var asset = EnsureAsset(log);
            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName).ToList()) Object.DestroyImmediate(old);
            var go = new GameObject(RootName);
            var sw = go.AddComponent<LookTestSwitcher>();
            sw.rig = Object.FindFirstObjectByType<CameraRig>();
            sw.sun = LightPresets.FindSun();
            sw.volume = Object.FindFirstObjectByType<Volume>();
            sw.lookAsset = asset;
            sw.views = Views();
            // P4 と塊B の物は、それぞれの処理が足す（あれば付け直す）
            LookTestP4Builder.Attach(sw, log);
            LookTestShaders.Attach(sw, log);
            EditorUtility.SetDirty(sw);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        /// <summary>開いている試験用のシーンの、カメラの位置と P4・塊B の物だけを入れ直して保存する（シーンを作り直さない）。</summary>
        public static string Refresh()
        {
            var log = new List<string>();
            var sw = Object.FindFirstObjectByType<LookTestSwitcher>();
            if (sw == null) return "試験用のシーンを開いてください";
            sw.ResetAll();
            sw.views = Views();
            sw.lookAsset = EnsureAsset(log);
            LookTestP4Builder.Attach(sw, log);
            LookTestShaders.Attach(sw, log);
            EditorUtility.SetDirty(sw);
            var scene = sw.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("入れ直した：" + scene.path);
            return string.Join("\n", log);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>URP の設定の複製と、SSAO なしのレンダラーを用意する（あれば中身を合わせ直す）。</summary>
        static UniversalRenderPipelineAsset EnsureAsset(List<string> log)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(NoSsaoRendererPath) == null)
            {
                AssetDatabase.CopyAsset(StandardRenderer, NoSsaoRendererPath);
                log.Add("作った：" + NoSsaoRendererPath);
            }
            var noSsao = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(NoSsaoRendererPath);
            foreach (var f in noSsao.rendererFeatures) if (f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")) f.SetActive(false);
            EditorUtility.SetDirty(noSsao);

            if (AssetDatabase.LoadAssetAtPath<Object>(AssetPath) == null)
            {
                AssetDatabase.CopyAsset(StandardAsset, AssetPath);
                log.Add("作った：" + AssetPath);
            }
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            var std = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(StandardRenderer);
            var post = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PostRendererPath);
            var src = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(StandardAsset);
            var srcList = new SerializedObject(src).FindProperty("m_RendererDataList");
            var items = new List<Object> { srcList.GetArrayElementAtIndex(0).objectReferenceValue, std, noSsao, post != null ? post : (Object)noSsao };
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.FindProperty("m_UpscalingFilter").enumValueIndex = (int)UpscalingFilterSelection.Point;
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
