using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PixelCity.Air;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 空気感と地面（指示：空気感と地面と足元の小物と色調整）：試験用のシーン AirGround_Town を作る。
    /// 標準の静止の街（StandardTown）の複製に、塊A（かすみ・空中の粒）、塊B（地面の足し物）、塊C（足元の小物）、塊D（色調整）の候補を足す。
    /// 候補は、再生中にキー 3〜7 で切り替える（AirSwitcher）。標準・前の標準・GraphicsLab・標準の Prefab と絵・レンダラー・Volume は変えない。
    /// </summary>
    public static class AirGroundBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/AirGround_Town.unity";
        public const string Root = "空気感と地面の候補（2026-12-09）";
        public const string TexFolder = PixelAssetUtil.TextureFolder + "/Air";

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/試験用のシーンを作る（標準の静止の街の複製＋候補）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>();
            TownLabBuilder.CopySceneKeepGuid(StandardTownC3.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var sw = root.AddComponent<AirSwitcher>();
            log.Add(BuildAir(root.transform, sw));
            log.Add(BuildGround(root.transform, sw));
            log.Add(AirPropsBuild.BuildProps(root.transform, sw));
            log.Add(BuildTone(root.transform, sw));
            log.Add(ApplyAllIn(sw));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.Add("保存：" + ScenePath);
            return string.Join("\n", log);
        }

        /// <summary>塊E：再生を始めたときの状態を、全部入りの仮の組み合わせ（F1・P1・G2・S1・T2）にする。8キーで新しい標準（全部を切る）と切り替える。</summary>
        public static string ApplyAllIn(AirSwitcher sw)
        {
            var l = AirSwitcher.AllIn; sw.SetAll(l[0], l[1], l[2], l[3], l[4]);
            var cull = sw.GetComponent<AirPropsOverviewCull>(); if (cull == null) cull = sw.gameObject.AddComponent<AirPropsOverviewCull>(); cull.switcher = sw; cull.enabled = true; EditorUtility.SetDirty(cull); // ★減らした版：俯瞰では足元の小物を描かない
            EditorUtility.SetDirty(sw); if (sw.fog != null) EditorUtility.SetDirty(sw.fog); if (sw.motes != null) EditorUtility.SetDirty(sw.motes); if (sw.tone != null) EditorUtility.SetDirty(sw.tone);
            return $"再生を始めたときの状態：全部入り（かすみ F{l[0]}・粒 P{l[1]}・地面 G{l[2]}・足元の小物 S{l[3]}・色調整 T{l[4]}。俯瞰では足元の小物を描かない）";
        }

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/再生を始めたときの状態を全部入りにする（塊E）")]
        public static void MenuAllIn()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sw = Object.FindFirstObjectByType<AirSwitcher>(); Debug.Log("[PixelCity] " + ApplyAllIn(sw));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        // ---------------- 塊B：地面の足し物 ----------------
        public const int GroundSeed = 20261209;
        public const string ModelFolder = PixelAssetUtil.ModelFolder + "/AirGround";
        public const string CheckPath = "Assets/PixelCity/Settings/AirGround_GroundCheck.csv";

        /// <summary>置いた物の名前（Prefab の元の名前）に、どれかの語を含む物の位置。</summary>
        public static List<Vector2> PlacedPositions(params string[] keys)
        {
            var res = new List<Vector2>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.InstanceID))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); string n = src != null ? src.name : t.name;
                if (keys.Any(k => n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0)) res.Add(new Vector2(t.position.x, t.position.z));
            }
            return res;
        }

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/地面の足し物だけを作り直す（塊B）")]
        public static void MenuGround() => Debug.Log("[PixelCity] " + RebuildGroundOnly());

        public static string RebuildGroundOnly()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == Root);
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("地面の足し物")) Object.DestroyImmediate(t.gameObject);
            var r = BuildGround(root.transform, root.GetComponent<AirSwitcher>());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return r;
        }

        public static string BuildGround(Transform root, AirSwitcher sw)
        {
            var log = new List<string>();
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var roads = new List<(Vector2[] pts, float halfLane, bool main)>();
            for (int k = 0; k < B2.L.roads.Count; k++) roads.Add((B2.polys[k].p.ToArray(), B2.L.roads[k].HalfLane, B2.L.roads[k].kind == ShapeRoadKind.Main));
            var poles = PlacedPositions("Lamp", "Sign", "Signal", "Fence", "Hydrant", "Post", "Bollard");
            var trees = PlacedPositions("Tree", "Conifer", "Blossom", "Maple", "Oak");
            // 街の範囲（道の線の外枠＋8マス）
            var all = roads.SelectMany(r => r.pts).ToList();
            var area = Rect.MinMaxRect(all.Min(p => p.x) - 8f, all.Min(p => p.y) - 8f, all.Max(p => p.x) + 8f, all.Max(p => p.y) + 8f);
            var map = AirGroundDecor.Classify(area, out string cn); log.Add("地面の種類：" + cn);
            var items = AirGroundDecor.Place(map, GroundSeed, roads, poles, trees, out string pn); log.Add($"置いた物（柱 {poles.Count}・樹木 {trees.Count}）：" + pn);
            var (levels, mn) = AirGroundDecor.BuildMeshes(root, items, ModelFolder); log.Add(mn);
            foreach (var l in levels) l.SetActive(false);
            sw.ground = levels; sw.groundLevel = 0;
            log.Add(AirGroundDecor.WriteCheck(map, items, CheckPath));
            AirGroundDecor.MapImage(map, items, "Captures/20261209_空気感_B_地面の足し物_配置の図_真上から.png");
            return "地面の足し物：" + string.Join("／", log);
        }

        // ---------------- 塊D：色調整の候補 ----------------
        [MenuItem("PixelCity/空気感と地面（2026-12-09）/色調整の候補だけを作り直す（塊D）")]
        public static void MenuTone() => Debug.Log("[PixelCity] " + RebuildToneOnly());

        public static string RebuildToneOnly()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == Root);
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("色調整")) Object.DestroyImmediate(t.gameObject);
            var r = BuildTone(root.transform, root.GetComponent<AirSwitcher>());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return r;
        }

        public static string BuildTone(Transform root, AirSwitcher sw)
        {
            var go = new GameObject("色調整（塊D）"); go.transform.SetParent(root, false);
            var t = go.AddComponent<AirTone>(); t.level = AirTone.Level.T0; sw.tone = t;
            return $"色調整：T1 中間の明るさ +{t.midLift}、T2 ＋彩度 +{t.saturation}、T3 ＋影の側 {ColorUtility.ToHtmlStringRGB(t.splitShadows)}・光の側 {ColorUtility.ToHtmlStringRGB(t.splitHighlights)}（昼と夕方。夜は 0）";
        }

        // ---------------- 塊A：かすみと空中の粒 ----------------

        /// <summary>空だけを、画面効果なしで、地平の少し上（高さ 1〜3°）を見て描き、色（画面効果の前の色、sRGB）を測る。朝・昼・夕方・夜。</summary>
        public static Color[] MeasureHorizon(out string note)
        {
            var saved = LightPresets.Save();
            string[] presets = { LightPresets.Morning, LightPresets.Day, LightPresets.Evening, LightPresets.Night };
            var res = new Color[4]; note = "";
            var main = SceneShot.MainCamera();
            var go = Object.Instantiate(main.gameObject); go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            var cam = go.GetComponent<Camera>(); var ad = go.GetComponent<UniversalAdditionalCameraData>();
            if (ad != null) ad.renderPostProcessing = false;
            cam.fieldOfView = 30f; cam.orthographic = false;
            // 街の上 60マスから、水平に（街と森の上の空）
            var rig = Object.FindFirstObjectByType<CameraRig>(); var c = rig != null ? rig.homeFocus : Vector3.zero;
            go.transform.SetPositionAndRotation(new Vector3(c.x, 60f, c.z), Quaternion.Euler(0f, rig != null ? rig.homeYaw : 0f, 0f));
            var rt = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var tex = new Texture2D(320, 180, TextureFormat.RGBAHalf, false, true);
            try
            {
                for (int i = 0; i < 4; i++)
                {
                    LightPresets.Apply(presets[i], saved);
                    cam.targetTexture = rt; cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tex.Apply(); RenderTexture.active = prev;
                    // 高さ 1〜3°：画面の中央の行（90）から上へ 6〜18 行（画角 30°、180行 → 1° 6行）
                    var acc = new Color(0, 0, 0, 0); int n = 0;
                    for (int y = 96; y <= 108; y++) for (int x = 20; x < 300; x++) { acc += tex.GetPixel(x, y); n++; }
                    var lin = acc / n; lin.a = 1f;
                    res[i] = lin.gamma;
                    note += $"{presets[i]} ({res[i].r:F3},{res[i].g:F3},{res[i].b:F3}) ";
                }
            }
            finally
            {
                LightPresets.Restore(saved); cam.targetTexture = null; Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            return res;
        }

        static Texture2D MoteTexture()
        {
            if (!AssetDatabase.IsValidFolder(TexFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.TextureFolder, "Air");
            string p = $"{TexFolder}/air_mote_2x2.png";
            if (!File.Exists(p))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.SetPixels32(Enumerable.Repeat(new Color32(255, 255, 255, 255), 4).ToArray()); t.Apply();
                File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static Material MoteMaterial()
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/M_Air_Mote.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_Air_Mote" }; AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", MoteTexture()); m.SetColor("_BaseColor", Color.white);
            // 透明・足し合わせ（Additive）
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        static string BuildAir(Transform root, AirSwitcher sw)
        {
            var cols = MeasureHorizon(out string note);
            var fgo = new GameObject("かすみ（塊A-1）"); fgo.transform.SetParent(root, false);
            var fog = fgo.AddComponent<AirFog>(); fog.f1 = new Vector2(10f, 160f); fog.f2 = new Vector2(4f, 80f); fog.morning = cols[0]; fog.day = cols[1]; fog.evening = cols[2]; fog.night = cols[3]; fog.level = AirFog.Level.F1;
            var mgo = new GameObject("空中の粒（塊A-2）"); mgo.transform.SetParent(root, false);
            var ps = mgo.AddComponent<ParticleSystem>();
            var main = ps.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 4000; main.startLifetime = 9f; main.startSpeed = 0f; main.startSize = 1f / 128f;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.05f; noise.frequency = 0.3f; noise.scrollSpeed = 0.1f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var pr = mgo.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = MoteMaterial(); pr.renderMode = ParticleSystemRenderMode.Billboard; pr.minParticleSize = 0f; pr.maxParticleSize = 0.5f;
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            var motes = mgo.AddComponent<AirMotes>(); motes.level = AirMotes.Level.P1;
            motes.sun = LightPresets.FindSun();
            // 夜の粒の出る所：街灯・設備の光源（Point と Spot）
            motes.nightAnchors = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).Where(l => l.type != LightType.Directional).Select(l => l.transform).ToArray();
            sw.fog = fog; sw.motes = motes;
            return $"かすみ：地平の空の色 {note}／粒：夜の出る所（光源）{motes.nightAnchors.Length}";
        }
    }
}
