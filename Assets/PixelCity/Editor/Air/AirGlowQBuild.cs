using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Air;

namespace PixelCity.EditorTools
{
    /// <summary>2026-12-10 塊D：空中の粒の候補 Q1・Q2・Q3 を、試験用のシーン AirGround_Town に足す（AirGlowQ）。4 キー：P0 → P1 → P2 → Q1 → Q2 → Q3。</summary>
    public static class AirGlowQBuild
    {
        const string TexDir = PixelAssetUtil.TextureFolder + "/Air";
        public const string Child = "空中の粒の候補 Q（2026-12-10 塊D）";

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/空中の粒の候補 Q1・Q2・Q3 を足す（2026-12-10 塊D）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        static Texture2D Tex(string name, int w, int h, System.Func<int, int, float> alpha)
        {
            string path = $"{TexDir}/{name}.png"; int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    // 明るさを 4段に丸め、段の間は 4×4 の網点でつなぐ（ドット絵の塗り）
                    float a = Mathf.Clamp01(alpha(x, y)) * 4f; int lo = Mathf.FloorToInt(a); float fr = a - lo; float th = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                    float q = Mathf.Clamp01((lo + (fr > th ? 1 : 0)) / 4f); byte v = (byte)(q * 255f);
                    px[y * w + x] = new Color32(v, v, v, 255);
                }
            t.SetPixels32(px); File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); if (ti.wrapMode != TextureWrapMode.Clamp || ti.mipmapEnabled) { ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Additive(string name, Texture2D tex)
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name }; AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m); return m;
        }

        public static string Build()
        {
            var scene = EditorSceneManager.OpenScene(AirGroundBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == AirGroundBuilder.Root); var sw = root.GetComponent<AirSwitcher>();
            var old = root.transform.Find(Child); if (old != null) Object.DestroyImmediate(old.gameObject);
            var dustTex = Tex("air_dust_1x1", 1, 1, (x, y) => 1f);
            var shaftTex = Tex("air_shaft_h", 16, 64, (x, y) => { float u = (x + 0.5f) / 16f, v = (y + 0.5f) / 64f; return Mathf.Pow(1f - Mathf.Abs(u * 2f - 1f), 1.2f) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 1.1f)), 0.8f); });
            var coneTex = Tex("air_cone_h", 32, 64, (x, y) => { float v = (y + 0.5f) / 64f; return Mathf.Pow(v, 1.6f) * (0.55f + 0.45f * Mathf.Sin(Mathf.PI * (x + 0.5f) / 32f)); });
            var go = new GameObject(Child); go.transform.SetParent(root.transform, false);
            var pgo = new GameObject("細かいちり（Q1）"); pgo.transform.SetParent(go.transform, false);
            var ps = pgo.AddComponent<ParticleSystem>();
            var main = ps.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 20000; main.startLifetime = 12f; main.startSpeed = 0f; main.startSize = 0.01f;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.03f; noise.frequency = 0.25f; noise.scrollSpeed = 0.05f;
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) }); col.color = gr;
            var pr = pgo.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = Additive("M_Air_Dust", dustTex); pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.minParticleSize = 1f / 720f; pr.maxParticleSize = 1f / 720f; // ★画面の 1画素（Game ビュー 1280×720。大きさは画面の高さに対する割合）
            pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            var q = go.AddComponent<AirGlowQ>(); q.dust = ps; q.shaftMaterial = Additive("M_Air_Shaft", shaftTex); q.coneMaterial = Additive("M_Air_Cone", coneTex);
            q.sun = LightPresets.FindSun();
            q.lampAnchors = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).Where(l => l.type != LightType.Directional && l.transform.position.y > 0.4f).Select(l => l.transform).ToArray();
            var bRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "建物");
            q.blockers = bRoot == null ? new Bounds[0] : bRoot.transform.Cast<Transform>().Select(t => { var rs = t.GetComponentsInChildren<MeshRenderer>(); if (rs.Length == 0) return new Bounds(t.position, Vector3.zero); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }).Where(b => b.size.y > 0.3f).ToArray();
            q.level = AirGlowQ.Level.Q0;
            sw.glowQ = q; EditorUtility.SetDirty(sw); EditorUtility.SetDirty(q);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"空中の粒の候補 Q：光源 {q.lampAnchors.Length}、影を作る建物 {q.blockers.Length}。4 キー：P0 → P1 → P2 → Q1 → Q2 → Q3";
        }
    }
}
