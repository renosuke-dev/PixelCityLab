using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 環境の動き（2026-12-08 まとめ作業 塊D。提案書の手順6）。開いている街のシーンに、夜の窓の明かりと、工場の煙突の煙を作る。
    /// 窓の明かり：
    /// - 建物（シーンの子「建物」）のメッシュから、窓とガラスの戸のマテリアルの面（4点の面）を拾い、決まった一部（乱数の種を固定）に、光って見える板を重ねる。
    ///   光る割合：店（カフェ・S2〜S4）0.85、アパート 0.45、住宅 0.35、工場・倉庫 0.25。
    /// - 光る板は、元の窓と同じ絵（UV）を貼り、発光の絵（窓の絵のガラスの暗い画素だけを暖かい色にした絵。計算で作る：Art/Textures/（窓の絵）_glow.png）で光らせる。
    ///   本物の光源は置かない。光のにじみ（Bloom）は今の設定のまま。
    /// - 板はまとめて1つのメッシュ（Art/Models/（街）WindowLights_Mesh.asset）にし、シーンの子「窓の明かり」に置く。保存するときは表示しない（昼と夕方は変えない）。
    ///   夜の撮影の光（LightPresets の夜）で表示する。塊F の時間の変化では、時刻で表示を切り替える。
    /// 煙：
    /// - 工場 F1 の煙突の口（設定値 Factory01_Spec の煙突）から、Unity 標準の Particle System で煙を出す。シーンの子「煙突の煙」。
    /// - 粒の絵はドット絵の煙のかたまり4つ（16ドット角、計算で描く：Art/Textures/smoke_puff_01.png。Point、ぼかしなし）。透明は切り抜き（半透明にしない）。
    /// - 風（PixelWind の向き）に流す。量は控えめ（1秒に2.5粒、6秒で消える）。乱数の種は固定。
    /// </summary>
    public static class TownEffectsBuilder
    {
        public const string WindowRoot = "窓の明かり", SmokeRoot = "煙突の煙";
        const int Seed = 20261208;
        static readonly string[] WindowMaterials = { "M_Window", "M_WindowModern", "M_WindowModernLarge", "M_WindowModernStrip", "M_WindowFactory", "M_ShopWindow", "M_ShopWindow02", "M_DoorBalcony", "M_DoorGlass", "M_DoorAuto",
            "M_C2_Window", "M_C2_ShopWindow", "M_C2_ShopDoor", // 2026-12-08 街角の作り込み（試験用）の窓
            "M_C3_Window", "M_C3_ShopWindow", "M_C3_ShopDoor", "M_C3_WindowModernLarge", "M_C3_WindowModernStrip", "M_C3_WindowModern", "M_C3_WindowFactory", // 2026-12-09 描き込みと車と街の直し（試験用。_C3）の窓
            "M_C3_ShopWindowBakery", "M_C3_ShopWindowFlower", "M_C3_ShopWindowBooks", "M_C3_ShopWindowMarket", "M_C3_DoorBalcony", "M_C3_DoorGlass", "M_C3_DoorAuto", "M_C3_DoorShop2" };
        /// <summary>発光の色（窓の発光の絵の色に掛ける。HDR）。強すぎると色調整のあとで白くなる（記録あり）。</summary>
        public static readonly Color GlowIntensity = new Color(1.5f, 1.5f, 1.5f);
        public static readonly Color32 GlowColor = new Color32(255, 186, 104, 255);

        static float Rate(string prefab)
        {
            if (prefab.StartsWith("Cafe") || prefab.StartsWith("Shop")) return 0.85f;
            if (prefab.StartsWith("Apartment")) return 0.45f;
            if (prefab.StartsWith("Factory") || prefab.StartsWith("Warehouse")) return 0.25f;
            return 0.35f;
        }

        /// <summary>決まった一部を選ぶための、種つきの値（0〜1）。</summary>
        static float Hash(string a, int b)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)Seed;
                foreach (char ch in a) { h ^= ch; h *= 16777619u; }
                h ^= (uint)b; h *= 16777619u; h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        public static string BuildAll(TownLayoutBase L)
        {
            var log = new List<string> { BuildWindowLights(L), BuildSmoke() };
            return string.Join("\n", log);
        }

        // ---- 窓の明かり ----
        /// <summary>窓の明かりの、点く順の組の数（2026-12-08 光の反映 塊A-3。夕方から夜にかけて、組の番号の順に点く。朝は逆の順に消える）。</summary>
        public const int WindowGroups = 8;

        public static string BuildWindowLights(TownLayoutBase L) => BuildWindowLights(L, null);

        /// <summary>prefix：メッシュのアセットの名前の頭（null なら街の Prefix）。試験用のシーンで、標準の街のアセットを上書きしないため（2026-12-08 塊B）。</summary>
        public static string BuildWindowLights(TownLayoutBase L, string prefix)
        {
            prefix ??= L.Prefix;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            var buildings = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "建物");
            if (buildings == null) return "建物がありません";
            // 組ごとの頂点と、マテリアルごとの面
            var verts = new List<Vector3>[WindowGroups]; var norms = new List<Vector3>[WindowGroups]; var uvs = new List<Vector2>[WindowGroups];
            var subs = new Dictionary<Material, List<int>>[WindowGroups];
            for (int g = 0; g < WindowGroups; g++) { verts[g] = new List<Vector3>(); norms[g] = new List<Vector3>(); uvs[g] = new List<Vector2>(); subs[g] = new Dictionary<Material, List<int>>(); }
            int total = 0, lit = 0; var perGroup = new int[WindowGroups];
            foreach (Transform b in buildings.transform)
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(b.gameObject);
                string prefab = src != null ? src.name : b.name;
                float rate = Rate(prefab);
                bool shop = prefab.StartsWith("Cafe") || prefab.StartsWith("Shop");
                foreach (var mr in b.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var mesh = mf.sharedMesh; var mv = mesh.vertices; var mn = mesh.normals; var mu = mesh.uv; var m2w = mr.transform.localToWorldMatrix;
                    var mats = mr.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                    {
                        if (mats[s] == null || !WindowMaterials.Contains(mats[s].name)) continue;
                        var tris = mesh.GetTriangles(s);
                        var litMat = LitMaterial(mats[s]);
                        for (int t = 0; t + 5 < tris.Length; t += 6)
                        {
                            total++;
                            var idx = tris.Skip(t).Take(6).Distinct().ToArray();
                            if (idx.Length != 4) continue;
                            if (Hash(b.name + "/" + mr.name + "/" + s, t) >= rate) continue;
                            lit++;
                            // 点く順の組：店は早い半分の組（夕方に先に点く）、ほかは全部の組から
                            float hg = Hash(b.name + "/" + mr.name + "/" + s + "/順", t);
                            int g = Mathf.Min(WindowGroups - 1, (int)(hg * WindowGroups * (shop ? 0.5f : 1f)));
                            perGroup[g]++;
                            if (!subs[g].TryGetValue(litMat, out var list)) subs[g][litMat] = list = new List<int>();
                            var n = m2w.MultiplyVector(mn[idx[0]]).normalized;
                            var map = new Dictionary<int, int>();
                            foreach (int k in idx)
                            {
                                map[k] = verts[g].Count;
                                verts[g].Add(m2w.MultiplyPoint3x4(mv[k]) + n * (0.5f / PixelAssetUtil.DotsPerUnit));
                                norms[g].Add(n); uvs[g].Add(mu[k]);
                            }
                            for (int q = 0; q < 6; q++) list.Add(map[tris[t + q]]);
                        }
                    }
                }
            }
            // 組ごとのメッシュは、1つのアセット（WindowLights_Mesh.asset）の中に入れる（組 0 が本体、ほかは中の物）
            string path = $"{PixelAssetUtil.ModelFolder}/{prefix}WindowLights_Mesh.asset";
            var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            var meshes = new Mesh[WindowGroups]; var mats0 = new Material[WindowGroups][];
            for (int g = 0; g < WindowGroups; g++)
            {
                var keys = subs[g].Keys.Where(k => subs[g][k].Count > 0).OrderBy(k => k.name).ToList();
                string mname = g == 0 ? prefix + "WindowLights_Mesh" : $"{prefix}WindowLights_{g:00}";
                var outMesh = new Mesh { name = mname, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                outMesh.SetVertices(verts[g]); outMesh.SetNormals(norms[g]); outMesh.SetUVs(0, uvs[g]);
                outMesh.subMeshCount = keys.Count;
                for (int i = 0; i < keys.Count; i++) outMesh.SetTriangles(subs[g][keys[i]], i);
                outMesh.RecalculateBounds();
                var old = existing.FirstOrDefault(m => m.name == mname);
                if (old != null) { EditorUtility.CopySerialized(outMesh, old); old.name = mname; Object.DestroyImmediate(outMesh); outMesh = old; }
                else if (g == 0 && existing.Count == 0) AssetDatabase.CreateAsset(outMesh, path);
                else if (g == 0) { AssetDatabase.CreateAsset(outMesh, path); existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList(); }
                else AssetDatabase.AddObjectToAsset(outMesh, path);
                meshes[g] = outMesh; mats0[g] = keys.ToArray();
            }
            AssetDatabase.SaveAssets();

            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == WindowRoot).ToList()) Object.DestroyImmediate(old);
            var go = new GameObject(WindowRoot);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            for (int g = 0; g < WindowGroups; g++)
            {
                var child = new GameObject($"{WindowRoot}_{g:00}");
                child.transform.SetParent(go.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = meshes[g];
                var r = child.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats0[g];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            go.SetActive(false); // 保存するときは表示しない（夜だけ表示。組の子は表示のまま保存し、根の表示で切り替える）
            return $"窓の明かり：窓・ガラスの戸の面 {total}、光らせた面 {lit}（{(total > 0 ? lit * 100 / total : 0)}%）、点く順の組 {WindowGroups}（面の数 {string.Join("・", perGroup)}）";
        }

        /// <summary>窓のマテリアルの、夜に光る版（同じ絵、発光の絵つき）。無ければ作る。</summary>
        static Material LitMaterial(Material src)
        {
            string name = "M_Lit_" + src.name.Substring(2);
            string path = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var tex = src.GetTexture("_BaseMap") as Texture2D;
            var glow = GlowTexture(tex);
            if (m == null) { m = new Material(src) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);
            m.SetTexture("_EmissionMap", glow);
            m.SetColor("_EmissionColor", GlowIntensity);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // URP（この版）は AnyEmissive が無いと _EMISSION を外す（記録あり）
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>窓の絵から、発光の絵を計算で作る：ガラス（暗い画素。明るさ0.45未満）を暖かい色、ほか（枠・桟）を黒。上の方を少し暗く（カーテンの陰）。</summary>
        static Texture2D GlowTexture(Texture2D tex)
        {
            string srcPath = AssetDatabase.GetAssetPath(tex);
            string dst = Path.ChangeExtension(srcPath, null) + "_glow.png";
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(srcPath));
            var px = t.GetPixels32();
            int w = t.width, h = t.height;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; float l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                int y = i / w; float k = y > h * 0.8f ? 0.75f : 1f;
                px[i] = l < 0.45f && c.a > 128 ? new Color32((byte)(GlowColor.r * k), (byte)(GlowColor.g * k), (byte)(GlowColor.b * k), 255) : new Color32(0, 0, 0, 255);
            }
            t.SetPixels32(px); t.Apply();
            bool isNew = !File.Exists(dst);
            File.WriteAllBytes(dst, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(dst);
            if (isNew)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        // ---- 煙 ----
        public static string BuildSmoke()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            var buildings = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "建物");
            if (buildings == null) return "建物がありません";
            var spec = AssetDatabase.LoadAssetAtPath<FactorySpec>($"{PixelAssetUtil.ModelFolder}/Factory01_Spec.asset");
            var mat = SmokeMaterial();
            var wind = Object.FindFirstObjectByType<PixelCity.PixelWind>();
            float a = (wind != null ? wind.directionDegrees : 20f) * Mathf.Deg2Rad;
            var windDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == SmokeRoot).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(SmokeRoot);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            int n = 0;
            foreach (Transform b in buildings.transform)
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(b.gameObject);
                if (src == null || src.name != "Factory01") continue;
                foreach (var c in spec.chimneys)
                {
                    var top = b.TransformPoint(new Vector3(c.position.x, c.height, c.position.y));
                    var go = new GameObject($"煙（{b.name.Split('（')[0]}・{++n}）");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = top + Vector3.up * 0.02f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // 粒は上へ出る
                    Setup(go.AddComponent<ParticleSystem>(), mat, windDir, 7 + n);
                }
            }
            return $"煙：煙突 {n} 本（風の向き {(wind != null ? wind.directionDegrees : 20f)}°）";
        }

        internal static void Setup(ParticleSystem ps, Material mat, Vector3 windDir, int seed) // 2026-12-25 試し3（DensitySample）からも呼ぶ
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false; ps.randomSeed = (uint)seed;
            var main = ps.main;
            main.duration = 10f; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.32f);
            main.startRotation = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.85f, 0.83f), new Color(0.74f, 0.73f, 0.72f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.rateOverTime = 2.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.06f;
            // 風に流す：上に出たあと、風の向きへ（ゆっくり速くなる）
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            var ramp = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.4f, 0.8f), new Keyframe(1f, 1f));
            vel.x = new ParticleSystem.MinMaxCurve(0.35f * windDir.x, ramp); vel.z = new ParticleSystem.MinMaxCurve(0.35f * windDir.z, ramp); vel.y = new ParticleSystem.MinMaxCurve(0f, ramp); // 3つの向きを同じ形（曲線）にそろえる（そろえないと「Particle Velocity curves must all be in the same mode」）
            // 大きくなってから、最後に小さくなって消える（半透明にしないため）
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1.6f), new Keyframe(0.85f, 1.9f), new Keyframe(1f, 0f)));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            col.color = g;
            var tsa = ps.textureSheetAnimation; tsa.enabled = true; tsa.numTilesX = 4; tsa.numTilesY = 1;
            tsa.animation = ParticleSystemAnimationType.WholeSheet; tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f); tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f); tsa.cycleCount = 1;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.View;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            ps.Play();
        }

        static Material SmokeMaterial()
        {
            var tex = SmokeTexture();
            string path = $"{PixelAssetUtil.MaterialFolder}/M_SmokePuff.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 0f); m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Smoothness", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>煙のかたまり4つ（16ドット角、横に並べた64×16）。丸の重なりで縁をでこぼこにし、上を明るく、下を少し暗く（上下の明暗だけ）。乱数の種は固定。</summary>
        static Texture2D SmokeTexture()
        {
            string path = $"{PixelAssetUtil.TextureFolder}/smoke_puff_01.png";
            var t = new Texture2D(64, 16, TextureFormat.RGBA32, false);
            var px = new Color32[64 * 16];
            var rng = new System.Random(Seed);
            for (int f = 0; f < 4; f++)
            {
                var blobs = new List<(float x, float y, float r)>();
                int count = 3 + f % 2;
                for (int k = 0; k < count; k++) blobs.Add((5f + (float)rng.NextDouble() * 6f, 5f + (float)rng.NextDouble() * 5f, 3.2f + (float)rng.NextDouble() * 1.6f));
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        bool inside = blobs.Any(b => (x + 0.5f - b.x) * (x + 0.5f - b.x) + (y + 0.5f - b.y) * (y + 0.5f - b.y) <= b.r * b.r);
                        byte v = (byte)(y >= 10 ? 232 : y >= 6 ? 216 : 198);
                        bool edge = inside && blobs.All(b => (x + 0.5f - b.x) * (x + 0.5f - b.x) + (y + 0.5f - b.y) * (y + 0.5f - b.y) > (b.r - 1.2f) * (b.r - 1.2f));
                        if (edge) v = (byte)(v - 18);
                        px[y * 64 + f * 16 + x] = inside ? new Color32(v, v, (byte)(v - 4), 255) : new Color32(0, 0, 0, 0);
                    }
            }
            t.SetPixels32(px); t.Apply();
            bool isNew = !File.Exists(path);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            if (isNew)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
