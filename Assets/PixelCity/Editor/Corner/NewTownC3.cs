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
    /// 塊E（2026-12-09 描き込みと車と街の直し）：新しい街の候補（静止の街）Scenes/Candidates/NewTown_C3.unity を作る。
    /// - 街の形：塊C の T2c（TownShape_T2c.unity の複製）。建物・設備・車を、塊A・B・D の _C3 に入れ替える（同じ位置と向き。名前の後ろに「（今回）」）。人物は今の物のまま。
    /// - 地面：車道・歩道・縁石・敷石・玄関の通路・畑の土を、今回の絵のマテリアルに（地面の形と UV は T2c のまま。絵の大きさが違う物は、繰り返しの倍率で同じ大きさに貼る）。
    /// - 夜の窓の明かり：今回の建物の窓で作り直す（名前の頭 NewTownC3）。
    /// - 街灯（指示の追加1）：今回の街灯の灯具ごとに、本物の光源（Point Light、範囲 2.2マス、強さ 0.55、暖かい色、影なし）と、灯具のまわりの光の輪（カメラを向く板）。
    ///   点け消しは灯具の発光の強さに合わせる（LampLights）。店の窓の前の歩道の明かり（候補）は、置くが、はじめは隠す。
    /// - カメラ：K1〜K6（新しい街で決め直した）と、人物を写す位置 C1〜C3（指示の追加2-1。人物は今の物と、2倍の細かさの物の2組。P で切り替え）。ボケは NewTownViews。
    /// 光は今の標準（太陽を時刻から計算。シーンに保存するのは夕方 16:30）。
    /// </summary>
    public static class NewTownC3
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/NewTown_C3.unity";
        const string TexDir = "Assets/PixelCity/Art/Textures/LookTest";

        [MenuItem("PixelCity/街角の作り込み3/新しい街の候補（静止の街）を作る（塊E）")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        static readonly Dictionary<string, string> Cars = new Dictionary<string, string>
        {
            { "Car01_Red", "Car01_C3_Red" }, { "Car01_Blue", "Car01_C3_Blue" }, { "Car01_White", "Car01_C3_White" }, { "Car01_Silver", "Car01_C3_Silver" },
            { "Van01", "Van01_C3" }, { "Truck01", "Truck01_C3" }, { "Bus01", "Bus01_C3" },
        };

        public static string Build() => Build(ScenePath, false);

        /// <summary>
        /// 2026-12-09 人物と車の直し 塊D：作る先のシーンを選べるようにした（標準の街 Scenes/StandardTown.unity も、この作り方で作る）。
        /// standard＝true：確かめ用の2倍の細かさの人物を置かない（標準には今の人物だけ）。
        /// </summary>
        public static string Build(string scenePath, bool standard)
        {
            var log = new List<string>();
            var L = new TownShapeT2c();
            var B = TownShapeBuilder.PrepareForLife(L);
            TownLabBuilder.CopySceneKeepGuid(L.ScenePath, scenePath);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var map = DetailC3.PrefabMap(); foreach (var kv in Cars) map[kv.Key] = kv.Value;
            // ---- 入れ替え ----
            int swapped = 0; var missing = new HashSet<string>();
            foreach (var rootName in new[] { "建物", "設備", "自然物", "車" })
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName); if (root == null) continue;
                foreach (Transform t in root.transform.Cast<Transform>().ToList())
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src == null) continue;
                    if (!map.TryGetValue(src.name, out var c3)) continue;
                    var p3 = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c3}.prefab");
                    if (p3 == null) { missing.Add(c3); continue; }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(p3, root.transform);
                    go.transform.SetPositionAndRotation(t.position, t.rotation); go.transform.localScale = t.localScale;
                    go.name = t.name + "（今回）"; go.transform.SetSiblingIndex(t.GetSiblingIndex());
                    Object.DestroyImmediate(t.gameObject); swapped++;
                }
            }
            log.Add($"入れ替えた物 {swapped}" + (missing.Count > 0 ? "（Prefab がない：" + string.Join("、", missing) + "）" : ""));
            // ---- 地面 ----
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var gmap = new Dictionary<string, Material> { { "M_Road", M("M_C3_Road") }, { "M_Sidewalk", M("M_C3_Sidewalk") }, { "M_StoneBlock", M("M_C3_Curb") }, { "M_Paving", M("M_C3_Paving") }, { "M_Soil", M("M_C3_Soil") } };
            int gsw = 0;
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!(r.gameObject.name.Contains("Ground") || r.gameObject.name == "玄関の通路")) continue;
                var mats = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !gmap.TryGetValue(mats[i].name, out var nm) || nm == null) continue;
                    mats[i] = Scaled(mats[i], nm); ch = true; gsw++;
                }
                if (ch) r.sharedMaterials = mats;
            }
            log.Add($"地面のマテリアル {gsw}");
            // ---- 夜の窓の明かり（今回の建物の窓で） ----
            log.Add(TownEffectsBuilder.BuildWindowLights(StandardTownBuilder.Town, "NewTownC3"));
            // ---- 街灯の光源と光の輪 ----
            log.Add(Lamps(scene, B));
            // ---- 設備の光の輪（2026-12-09 人物と車の直し 塊C） ----
            log.Add(PropGlowsC3.Build(scene, true));
            // ---- カメラの位置と、人物を写す位置 ----
            log.Add(Views(scene, L, B, standard));
            // ---- 人物の光の受け方（2026-12-09 人物と車の直し 塊A：★P3） ----
            PersonLightingSetup.BuildMaterials();
            log.Add(PersonLightingSetup.SetupScene(PersonLighting.P3_カメラ側と下限));
            LightPresets.SetupTownScene();
            if (standard) log.Add(AirStandard.Apply(scene)); // 2026-12-10 塊B：かすみ F1・足元の小物 S2・色調整 T3（街の暮らしは、この静止の街の複製から作るので、同じ物が入る）
            if (standard) log.Add(BlenderCarScene.StopNaN()); // 2026-12-11 軽くする 塊0：念のための守り（車の形の傷は、VehicleForm で直した）
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            log.Add("保存：" + scenePath);
            return string.Join("\n", log);
        }

        /// <summary>今回の地面のマテリアルの絵が、元の絵と大きさが違うとき、繰り返しの倍率を合わせた複製（M_C3_*_Town）を作る。</summary>
        static Material Scaled(Material orig, Material c3)
        {
            var to = orig.GetTexture("_BaseMap"); var tn = c3.GetTexture("_BaseMap");
            if (to == null || tn == null) return c3;
            var tiling = c3.GetTextureScale("_BaseMap");
            float want = (float)to.width / tn.width; // 元の UV のまま、同じドットの大きさで貼る倍率
            if (Mathf.Abs(want - tiling.x) < 1e-3f) return c3;
            string path = $"{PixelAssetUtil.MaterialFolder}/{c3.name}_Town.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(c3) { name = c3.name + "_Town" }; AssetDatabase.CreateAsset(m, path); } else m.CopyPropertiesFromMaterial(c3);
            m.SetTextureScale("_BaseMap", new Vector2(want, want)); EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 街灯 ----
        static Texture2D Pixel(string file, int n, System.Func<float, float, float> f, Color tint)
        {
            Directory.CreateDirectory(TexDir);
            string tp = $"{TexDir}/{file}";
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    // 8段に丸め、段の境は 2×2 の点のずらしで混ぜる（ドット絵の段の塗り）
                    float q = v * 8f; int lo = Mathf.FloorToInt(q); float frac = q - lo;
                    float bayer = ((x & 1) * 2 + (y & 1) * 3) % 4 / 4f + 0.125f;
                    float vv = Mathf.Clamp01((lo + (frac > bayer ? 1 : 0)) / 8f);
                    t.SetPixel(x, y, new Color(tint.r * vv, tint.g * vv, tint.b * vv, 1f));
                }
            t.Apply(); File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        }

        static Material Additive(string name, Texture2D tex)
        {
            string mp = $"Assets/PixelCity/Materials/LookTest/{name}.mat"; Directory.CreateDirectory(Path.GetDirectoryName(mp));
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(m);
            return m;
        }

        static string Lamps(UnityEngine.SceneManagement.Scene scene, TownShapeBuilder.Built B)
        {
            var lampMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/M_LampGlowD.mat");
            // 光の輪の絵：中心が明るく、外へなめらかに消える（32ドット。8段の塗り）
            var haloTex = Pixel("lamp_halo_c3.png", 32, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f); }, Color.white);
            var haloMat = Additive("M_LampHalo_C3", haloTex);
            // 店の窓の前の明かり（候補）：窓の側（板の上の端）が明るく、歩道の外へ消える
            var shopTex = Pixel("shop_floor_light_c3.png", 32, (x, y) => { float d = (1f - y) * 0.5f; float side = Mathf.Clamp01(1f - Mathf.Abs(x) * 1.1f); return Mathf.Pow(Mathf.Clamp01(1f - d), 2.0f) * Mathf.Pow(side, 0.6f) * 0.8f; }, Color.white);
            var shopMat = Additive("M_ShopFloorLight_C3", shopTex);
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "街灯の光").ToList()) Object.DestroyImmediate(old);
            var root = new GameObject("街灯の光"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var comp = root.AddComponent<LampLights>();
            comp.lampMaterial = lampMat;
            var e = lampMat.GetColor("_EmissionColor"); comp.refEmission = Mathf.Max(0.01f, Mathf.Max(e.r, Mathf.Max(e.g, e.b)));
            var lights = new List<Light>(); var halos = new List<Renderer>();
            var props = scene.GetRootGameObjects().First(g => g.name == "設備");
            foreach (Transform t in props.transform)
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src == null || src.name != "StreetLamp01_C3") continue;
                var head = t.GetComponentsInChildren<MeshRenderer>().Select(r => (r, i: System.Array.IndexOf(r.sharedMaterials, lampMat))).FirstOrDefault(x => x.i >= 0);
                Vector3 c;
                if (head.r != null) { var mf = head.r.GetComponent<MeshFilter>(); var sub = mf.sharedMesh.GetSubMesh(head.i).bounds; c = head.r.transform.TransformPoint(sub.center); }
                else c = t.position + Vector3.up * 0.95f;
                var lg = new GameObject($"光源（{t.name}）"); lg.transform.SetParent(root.transform, false); lg.transform.position = c - Vector3.up * 0.03f;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 2.2f; l.intensity = 0.55f; l.color = new Color(1f, 0.78f, 0.52f); l.shadows = LightShadows.None;
                lights.Add(l);
                var hg = new GameObject($"光の輪（{t.name}）"); hg.transform.SetParent(root.transform, false); hg.transform.position = c;
                hg.AddComponent<MeshFilter>().sharedMesh = quad;
                var hr = hg.AddComponent<MeshRenderer>(); hr.sharedMaterial = haloMat; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hr.receiveShadows = false;
                halos.Add(hr);
            }
            comp.lights = lights.ToArray(); comp.halos = halos.ToArray();
            // 店の窓の前（店・カフェの表。建物の外枠の前の歩道に、幅＝建物の幅×0.8、奥行き 0.6）
            var shop = new GameObject("店の窓の前の明かり（候補）"); shop.transform.SetParent(root.transform, false);
            int shops = 0;
            foreach (var b in B.buildings.Where(b => b.prefab.StartsWith("Cafe") || b.prefab.StartsWith("Shop")))
            {
                var box = b.box; var outward = -box.az; var front = box.c + outward * (box.hz + 0.32f);
                var g = new GameObject($"店の前（{b.label}）"); g.transform.SetParent(shop.transform, false);
                g.transform.position = new Vector3(front.x, 0.012f, front.y);
                g.transform.rotation = Quaternion.LookRotation(Vector3.down, new Vector3(-outward.x, 0f, -outward.y)) ; // 板の上（+Y）を建物の側へ
                g.transform.localScale = new Vector3(box.hx * 2f * 0.8f, 0.6f, 1f);
                g.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = shopMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                shops++;
            }
            shop.SetActive(false); comp.shopLight = shop;
            EditorUtility.SetDirty(comp);
            return $"街灯の光源と光の輪 {lights.Count}、店の窓の前の明かり（候補）{shops}";
        }

        // ---- カメラの位置と人物 ----
        static string Views(UnityEngine.SceneManagement.Scene scene, TownShapeLayout L, TownShapeBuilder.Built B, bool standard)
        {
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var cafe = B.buildings[0].box; var outward = -cafe.az;
            var corner = cafe.c + outward * cafe.hz + cafe.ax * cafe.hx;
            Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);
            float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            // 人物：C1（カフェの前の歩道）、C2（細い道1の西の歩道）、C3（広場に3人）
            var walkC1 = cafe.c + outward * (cafe.hz + 0.9f) + cafe.ax * (cafe.hx * 0.2f); // 歩道のまん中（カフェの前は 0.6 の前庭）
            int k1 = L.roads.FindIndex(r => r.name.StartsWith("細い道1（北へ、南の半分）")); var poly = B.polys[k1];
            float s1 = poly.Length * 0.55f; var dirRoad = poly.Dir(s1); var leftN = ShapePoly.Left(dirRoad);
            var walkC2 = poly.At(s1) + leftN * (L.roads[k1].HalfLane + TownLayoutBase.Curb + TownLayoutBase.Walk * 0.5f);
            var plaza = L.areas.First(a => a.kind == ShapeAreaKind.Plaza); var walkC3 = plaza.Center;
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name.StartsWith("人物を写す位置")).ToList()) Object.DestroyImmediate(old);
            var proot = new GameObject("人物を写す位置（C1〜C3）"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(proot, scene);
            var p1 = new List<GameObject>(); var p2 = new List<GameObject>(); var targets = new Transform[9];
            GameObject Person(string prefab, Vector2 p, float yaw, string label)
            {
                if (standard && prefab.EndsWith("_2x")) return null; // 標準には2倍の細かさの人物を置かない
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab"), proot.transform);
                go.transform.SetPositionAndRotation(V3(p, TownShapeBuilderY(p, L)), Quaternion.Euler(0f, yaw, 0f)); go.name = label; return go;
            }
            // C1：カフェの前の歩道。カメラは L2 と同じ向きから
            float yawL2 = rig.homeYaw;
            var c1a = Person("Person_Man_A", walkC1, yawL2 + 200f, "C1 の人物（今の人物）"); var c1b = Person("Person_Man_2x", walkC1, yawL2 + 200f, "C1 の人物（2倍の細かさ）");
            // C2：歩道を歩く向き（道の向き）、カメラは真横（車道の側から）
            float yawWalk = Yaw(dirRoad);
            var c2a = Person("Person_Man_A", walkC2, yawWalk, "C2 の人物（今の人物）"); var c2b = Person("Person_Man_2x", walkC2, yawWalk, "C2 の人物（2倍の細かさ）");
            // C3：広場に3人（並んで、カメラの側を向く）
            float yawC3 = yawL2 + 60f; // 広場の外の車道の車が手前に入らない向き
            var c3dir = new Vector2(Mathf.Sin(yawC3 * Mathf.Deg2Rad), Mathf.Cos(yawC3 * Mathf.Deg2Rad)); var c3side = new Vector2(c3dir.y, -c3dir.x);
            var c3 = new[] { ("Person_Man_A", "Person_Man_2x", -0.32f), ("Person_Woman_A", null, 0f), ("Person_Worker_A", null, 0.32f) };
            var c3a = new List<GameObject>(); GameObject c3main1 = null, c3main2 = null;
            foreach (var (pa, pb, off) in c3)
            {
                var p = walkC3 + c3side * off;
                var g1 = Person(pa, p, yawC3 + 180f + off * 40f, $"C3 の人物（{pa}）");
                if (pb != null) { c3main1 = g1; c3main2 = Person(pb, p, yawC3 + 180f + off * 40f, "C3 の人物（2倍の細かさ）"); }
            }
            p1.AddRange(new[] { c1a, c2a, c3main1 }); p2.AddRange(new[] { c1b, c2b, c3main2 }.Where(g => g != null));
            foreach (var g in p2) g.SetActive(false);
            // 位置
            var eyeDir = (Vector2)(Quaternion.Euler(0, 0, 0) * Vector2.zero);
            var front = cafe.c + outward * (cafe.hz + 1.6f);
            var views = new List<LookView>
            {
                new LookView { name = "K1 俯瞰（L1）", rigOverview = true },
                new LookView { name = "K2 街角（L2）", rigStreet = true },
                new LookView { name = "K3 建物1棟（カフェ）", focus = V3(corner, 0.9f), yaw = yawL2 + 10f, pitch = 16f, distance = 5.2f, fov = 30f },
                new LookView { name = "K4 歩道の目の高さ（カフェの前の歩道から、通りの先へ）", focus = V3(walkC1 + outward * 0.25f + cafe.ax * 4.5f, 0.26f), yaw = Yaw(cafe.ax), pitch = 2f, distance = 4.0f, fov = 50f },
                new LookView { name = "K5 近景（カフェの角、街灯、車、人物）", focus = V3(corner + outward * 0.8f, 0.3f), yaw = yawL2 - 15f, pitch = 14f, distance = 3.5f, fov = 30f },
                new LookView { name = "K6 低い斜め上（向きを変える）", focus = V3(new Vector2(L.W * 0.5f, L.H * 0.5f), 0.5f), yaw = yawL2 + 180f, pitch = 22f, distance = 26f, fov = 30f },
                new LookView { name = "C1 人物を動かす画面（斜め上、全身が画面の約4割）", focus = V3(walkC1, 0.22f), yaw = yawL2, pitch = 30f, distance = 1.6f, fov = 30f },
                new LookView { name = "C2 走る人を横から追う画面（真横、人物は画面の約3分の1）", focus = V3(walkC2, 0.2f), yaw = yawWalk - 90f, pitch = 4f, distance = 2.0f, fov = 30f },
                new LookView { name = "C3 2〜3人が並ぶ画面（やや寄る）", focus = V3(walkC3, 0.22f), yaw = yawC3, pitch = 18f, distance = 2.0f, fov = 30f },
            };
            targets[6] = c1a.transform; targets[7] = c2a.transform; targets[8] = c3main1.transform;
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "新しい街の候補の位置").ToList()) Object.DestroyImmediate(old);
            var vgo = new GameObject("新しい街の候補の位置"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(vgo, scene);
            var nv = vgo.AddComponent<NewTownViews>();
            nv.rig = rig; nv.volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            nv.views = views.ToArray(); nv.targets = targets;
            // 2026-12-09 人物と車の直し：人物を写す位置 C1〜C3 は「なし」（本人が決めた）。2026-12-11：ボケは、なしが標準（本人の決定）。どの位置も「なし」
            nv.defaultDof = System.Linq.Enumerable.Repeat(PersonDof.なし, 9).ToArray(); nv.dof = PersonDof.なし;
            NoDofAtStart(); // 2026-12-11：ボケは、なしが標準（再生の始めも、なし。V の切り替えは残す）
            nv.persons1x = p1.ToArray(); nv.persons2x = p2.ToArray();
            EditorUtility.SetDirty(nv);
            return $"位置 {views.Count}（K1〜K6、C1〜C3）。人物：C1 {walkC1}、C2 {walkC2}、C3 {walkC3}";
        }

        /// <summary>人物の足の高さ（広場の敷石の上は少し高い）。</summary>
        static float TownShapeBuilderY(Vector2 p, TownShapeLayout L) => L.areas.Any(a => a.kind == ShapeAreaKind.Plaza && a.Contains(p)) ? 0.005f : 0.002f;

        /// <summary>
        /// 2026-12-11 本人の決定「ボケは、なしが標準でよい」：開いているシーンの DepthOfFieldFocusFollow の「再生の始めにボケあり」を外す（V キーの切り替えは残る）。
        /// 標準の街・街の暮らし・海辺の町を作り直しても、始めがボケなしのままになるように、作る処理から呼ぶ。
        /// </summary>
        public static void NoDofAtStart()
        {
            foreach (var f in Object.FindObjectsByType<DepthOfFieldFocusFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(f); so.FindProperty("dofOnAtStart").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
