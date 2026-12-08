using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊A-5（2026-12-08 Phase 2 光の反映）：街灯の下を照らす試し。StandardTown の複製 Scenes/Candidates/LampTest_Town.unity に、候補を作る（標準には入れない）。
    /// - 明るい絵：街灯の灯具の真下の地面に、丸い明るい絵（直径 PoolDiameter マス。4段の明るさの輪、輪の境は1ドットおきの市松。計算で作る試験用の絵）を、
    ///   光を足す半透明の板（URP 標準の Particles/Unlit、足し合わせ）で重ねる。光源は使わない。昼は見えないよう、夜の光のときだけ表示する前提（試験用）。
    /// - 本物の光源：灯具の位置に Point Light（範囲 LightRange マス、暖かい色、影なし）。L2 の注視点に近い8本と、残り。レンダラーは Forward+（1つの物に当たる光の数の上限なし）。
    /// メニュー「PixelCity > 見た目の上限テスト2 > 街灯の下を照らす試しのシーンを作る」。
    /// </summary>
    public static class LampLightTestBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/LampTest_Town.unity";
        public const string RootName = "街灯の下の試し";
        const float PoolDiameter = 2.5f, LightRange = 2.2f, LightIntensity = 0.55f;
        static readonly Color LightColor = new Color(1f, 0.82f, 0.58f);
        static readonly Color PoolColor = new Color(0.36f, 0.27f, 0.16f);

        [MenuItem("PixelCity/見た目の上限テスト2/街灯の下を照らす試しのシーンを作る")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var lampMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{StreetPropsBuilder.LampGlowMaterial}.mat");
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            var heads = new List<Vector3>();
            foreach (Transform t in props.transform)
            {
                if (!t.name.StartsWith("街灯")) continue;
                foreach (var mr in t.GetComponentsInChildren<MeshRenderer>())
                {
                    var mats = mr.sharedMaterials; var mesh = mr.GetComponent<MeshFilter>()?.sharedMesh; if (mesh == null) continue;
                    for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
                    {
                        if (mats[s] != lampMat) continue;
                        var v = mesh.vertices; var idx = mesh.GetIndices(s).Distinct().ToArray();
                        var c = Vector3.zero; foreach (int i in idx) c += mr.transform.TransformPoint(v[i]);
                        heads.Add(c / Mathf.Max(1, idx.Length));
                    }
                }
            }
            var root = new GameObject(RootName);
            var test = root.AddComponent<LampLightTest>();
            var decals = new GameObject("明るい絵"); decals.transform.SetParent(root.transform, false);
            var near = new GameObject("光源_近い8本"); near.transform.SetParent(root.transform, false);
            var far = new GameObject("光源_残り"); far.transform.SetParent(root.transform, false);
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var focus = rig != null ? rig.homeFocus : Vector3.zero;
            var order = heads.OrderBy(h => (new Vector2(h.x, h.z) - new Vector2(focus.x, focus.z)).sqrMagnitude).ToList();
            var poolMat = PoolMaterial();
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            for (int i = 0; i < order.Count; i++)
            {
                var h = order[i];
                // 明るい絵：灯具の真下の地面（歩道の上面 4ドットより少し上）に水平に置く
                var d = new GameObject($"明るい絵_{i:00}");
                d.transform.SetParent(decals.transform, false);
                d.transform.SetPositionAndRotation(new Vector3(h.x, 0.036f, h.z), Quaternion.Euler(90f, 0f, 0f));
                d.transform.localScale = Vector3.one * PoolDiameter;
                d.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = d.AddComponent<MeshRenderer>(); r.sharedMaterial = poolMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                // 本物の光源
                var l = new GameObject($"光源_{i:00}");
                l.transform.SetParent(i < 8 ? near.transform : far.transform, false);
                l.transform.position = h - Vector3.up * 0.06f;
                var light = l.AddComponent<Light>();
                light.type = LightType.Point; light.range = LightRange; light.intensity = LightIntensity; light.color = LightColor; light.shadows = LightShadows.None;
            }
            test.decals = decals; test.lightsNear = near; test.lightsFar = far; test.mode = LampLightTest.Mode.今のまま; test.Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"街灯の下の試し：街灯 {heads.Count}本（明るい絵 {heads.Count}枚、光源 {heads.Count}個。近い8本と残り {Mathf.Max(0, heads.Count - 8)}本）。保存：{ScenePath}";
        }

        /// <summary>丸い明るい絵（192×192 ドット＝直径2.5マス、1マス約77ドット）と、足し合わせのマテリアル。</summary>
        static Material PoolMaterial()
        {
            string dir = "Assets/PixelCity/Art/Textures/LookTest"; Directory.CreateDirectory(dir);
            string tp = $"{dir}/lamp_pool_test.png";
            const int N = 192;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            float[] radius = { 0.30f, 0.55f, 0.78f, 1.0f }; float[] level = { 1.0f, 0.68f, 0.40f, 0.17f };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, rr = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = 0f;
                    for (int k = radius.Length - 1; k >= 0; k--)
                    {
                        // 輪の境の外側 2ドットは、1ドットおきの市松で次の段と混ぜる
                        float edge = radius[k], w = 2f / N * 2f;
                        if (rr <= edge) v = level[k];
                        else if (rr <= edge + w && ((x + y) & 1) == 0) v = Mathf.Max(v, level[k]);
                    }
                    t.SetPixel(x, y, new Color(PoolColor.r * v, PoolColor.g * v, PoolColor.b * v, 1f));
                }
            t.Apply();
            File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            string mp = "Assets/PixelCity/Materials/LookTest/M_LampPool_Test.mat"; Directory.CreateDirectory(Path.GetDirectoryName(mp));
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); // 半透明・足し合わせ
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }
    }
}
