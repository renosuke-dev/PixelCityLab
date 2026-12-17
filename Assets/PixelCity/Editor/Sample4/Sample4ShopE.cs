using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-12 商店を仕上げる：商店の E（D を土台にした仕上げの版）。A〜D は比べるために残す（変えない）。
    /// - 塊A（D で残っていた所）：①屋根の立ち上がり 20ドット・厚み 12ドット、屋上の床を 8ドット下げる、点検の口（低い縁材と金属のふた）。
    ///   ②側面：窓のへこみ（C と同じ 12ドット）と、基礎の出（基礎 6ドット出る＋腰の石の帯 高さ 12ドット・出 4ドット）。裏は搬入口（今の裏の入口）にメーターと灯りを置くだけ。
    ///   ③日よけの腕をやめ、壁の金具と前のふちの棒にする。④店の窓の絵の縁のマゼンタを、上下左右とも消す。⑤レンガの上の明るい列を、3個に1個・半分の強さに。
    ///   ⑥E1＝今の D の色、E2＝元の絵（A）の暗いレンガを 12% 混ぜる。
    /// - 塊C：部品の辞書（BuildingParts）の部品を、実際の建物で理由のある所に取り付ける（Places）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 商店の E と部品を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4ShopE
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const string SrcSpec = PixelAssetUtil.ModelFolder + "/Seaside2/Sea2_Shop_Spec.asset";
        /// <summary>2026-12-12 部品を直す：レンガの色は E1（D の色）に決まったので、E1 だけを作る（E2 のファイルは残す。作り直さない）。</summary>
        public static readonly string[] Names = { "Sea2_Shop_S4E1" };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/商店の E と部品を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>();
            var c3 = CornerC3.Materials();
            var pm = BuildingParts.Materials(c3, log);
            var A = AssetDatabase.LoadAssetAtPath<CafeSpec>(SrcSpec);
            var shopWin = ShopWindow(A, log);
            var bricks = new[] { Brick(A, "E1", 0f, log) };
            for (int i = 0; i < Names.Length; i++) log.Add(Build(Names[i], bricks[i], shopWin, c3, pm));
            AssetDatabase.SaveAssets();
            // 部品の表（三角形）
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { BuildingParts.PrefabFolder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(g); var (body, edges) = BuildingParts.Triangles(go);
                log.Add($"部品 {go.name}：三角形 {body}（縁の線 {edges}）、材質 {string.Join("・", go.GetComponent<MeshRenderer>().sharedMaterials.Select(x => x != null ? x.name : "なし"))}");
            }
            return string.Join("\n", log);
        }

        static Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{name}.mat");

        /// <summary>店の窓（E）：D の絵（window_shop_s4b）のまま、上下左右の縁に残ったマゼンタだけを内側の色にする（A の絵から色を分け直すと、品物の色の選ばれ方が変わり、なすの紫が消えたため）。</summary>
        static Material ShopWindow(CafeSpec A, List<string> log)
        {
            var src = M("M_S4B_ShopWindow"); var tex = src.GetTexture("_BaseMap") as Texture2D;
            var outPx = BuildingParts.FixKeyEdges(LookTestP4Builder.ReadPixels(tex), tex.width, tex.height, out int n);
            return Save("ShopWindow", "window_shop_s4e", src, outPx, tex, log, $"D の絵の縁のマゼンタ {n}画素を内側の色に");
        }

        /// <summary>レンガ（E1・E2）：D と同じ4段の色。上の明るい列は 3個に1個・半分の強さ。E2 は元の絵の暗いレンガを darkFrac 混ぜる。</summary>
        static Material Brick(CafeSpec A, string tag, float darkFrac, List<string> log)
        {
            var src = A.wallMaterial; var tex = src.GetTexture("_BaseMap") as Texture2D;
            var outPx = Sample4Shop.BrickE(LookTestP4Builder.ReadPixels(tex), tex.width, tex.height, BuildingRules.BrickShop.hiEvery, BuildingRules.BrickShop.hiMix, darkFrac);
            return Save(tag + "_Brick", "wall_brick_s4" + tag.ToLower(), src, outPx, tex, log, darkFrac > 0f ? $"暗いレンガ {darkFrac * 100f:F0}%" : "D の色");
        }

        internal static Material Save(string key, string file, Material src, Color32[] px, Texture2D like, List<string> log, string note)
        {
            string tp = $"{Sample4Scene.TexFolder}/{file}.png";
            Sample4Scene.WritePng(px, like.width, like.height, tp, like);
            string mp = $"{Sample4Scene.MatFolder}/M_S4{(key.StartsWith("E") ? "" : "E_")}{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, mp); } else m.CopyPropertiesFromMaterial(src);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            log.Add($"E の絵 {file}.png（{like.width}×{like.height}）：色 {Sample4Shop.Colors(px)}、{note}");
            return m;
        }

        static string Build(string name, Material brick, Material shopWin, CornerC3.Mats c3, BuildingParts.PMats pm)
        {
            string F = Sample4Shop.Folder;
            foreach (var p in new[] { $"{F}/{name}_Mesh.asset", $"{F}/{name}_Lights_Mesh.asset", $"{F}/{name}_Edges.asset", $"{CornerC3.MeshFolder}/{name}_Parts_Mesh.asset", $"{CornerC3.MeshFolder}/{name}_Edges.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(p) != null) AssetDatabase.DeleteAsset(p);
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>(SrcSpec);
            string path = $"{F}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            Sample4Shop.Shape(s, c3); // C の形
            Shape(s);                  // E で足した形
            s.wallMaterial = brick; s.trimMaterial = M("M_S4B_Trim"); s.windowMaterial = M("M_S4B_Window"); s.doorMaterial = M("M_S4B_Door");
            s.shopWindowMaterial = shopWin; s.awningMaterial = M("M_S4B_Awning");
            EditorUtility.SetDirty(s);
            CafeBuilder.Build(s);
            int small = CornerC3.CafeParts(s, name, c3, false, false);
            Sample4Shop.ShopLights(name, -0.03f, c3);
            string edges = Sample4Shop.PartialEdges(name);
            string prefabPath = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            string attach = BuildingParts.Attach(pm, s, prefabPath, Places(s), out _);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            int partsTris = prefab.GetComponentsInChildren<MeshFilter>(true).Where(f => InParts(f.transform)).Sum(f => f.sharedMesh != null ? f.sharedMesh.triangles.Length / 3 : 0);
            return $"{name}：今の小物 {small}、{edges}、{attach}、三角形 {Sample4Shop.Triangles(prefab)}（うち部品 {partsTris}）";
        }

        static bool InParts(Transform t) { for (; t != null; t = t.parent) if (t.name.StartsWith("部品_")) return true; return false; }

        /// <summary>E で足した形のうち、ほかの建物にも当てる決まり（★数字。1ドット＝3.125cm。2026-12-17：カフェの E からも使うため、商店だけの点検の口と分けた。数字は同じ）。</summary>
        internal static void ShapeRules(CafeSpec s)
        {
            var r = BuildingRules.BrickShop; // 2026-12-18：数字は BuildingRules から
            s.parapetHeight = r.parapetH * Dot; s.parapetThickness = r.parapetT * Dot; s.roofDrop = r.roofDrop * Dot; // ① 立ち上がり（屋根の面から 28ドット）
            s.foundationOutset = r.foundationP * Dot; s.plinthHeight = r.plinthH * Dot; s.plinthProjection = r.plinthP * Dot; // ② 基礎の出
            s.awningArms = 0; s.awningFrame = true; // ③
        }

        /// <summary>商店 E の形：決まり＋点検の口。</summary>
        static void Shape(CafeSpec s)
        {
            ShapeRules(s);
            s.roofBoxes = new List<CafeRoofBox> { new CafeRoofBox { center = new Vector2(0.25f, 0.5f), size = new Vector3(0.25f, 8 * Dot, 0.25f), brick = false, hatch = true } }; // ① 点検の口
        }

        /// <summary>
        /// 部品を付ける所（★。理由は why）。壁の s は、外から見た左の端から（表：左の角、右の側面：表の角、裏：右の裏の角、左の側面：裏の角から）。
        /// 間口 3・奥行き 2。表：入口（中央）と店の窓2つ。右の側面：入口。裏：搬入口（裏の入口）。左の側面：窓だけ（2階は台所）。
        /// </summary>
        public static List<BuildingParts.Place> Places(CafeSpec s)
        {
            var L = new List<BuildingParts.Place>();
            void W(string key, WallSide wall, float sAlong, float y, string why, string variant = "") => L.Add(new BuildingParts.Place { key = key, wall = wall, s = sAlong, y = y, why = why, variant = variant });
            // 2026-12-12 部品を直す：③メーター・⑥郵便受けを外し、基礎の通気口を 6→4（1面に 1つ）にした。12個
            float vy = s.foundationHeight + 1 * Dot;            // 基礎の通気口（高さ 10）：腰の帯（12）の中
            float doorTop = s.foundationHeight + s.doorSize.y;   // 入口の上の端
            float lampY = doorTop + BuildingRules.BrickShop.lampAboveDoor * Dot; // 壁の台の下の端が扉の上の端より 2.25ドット上（灯具の下の台は さらに 6 上。上の端は 階の境の帯から 2ドット下）
            float upper = s.foundationHeight + s.floorHeight;   // 2階の床
            // 表：基礎の通気口（右の店の窓の下。左の店の窓の前は店先の台）
            W("FoundationVent", WallSide.Front, 2.375f, vy, "右の店の窓の下");
            // 左の側面（道から見える）：雨水（裏の角）、基礎の通気口、台所の換気口（2階の窓の間、天井の近く）
            W("RainPipe", WallSide.Left, 0.20f, 0f, "屋上の水を、裏の角で下ろす");
            W("FoundationVent", WallSide.Left, 1.25f, vy, "床下の通気");
            W("Vent", WallSide.Left, 1.0f, upper + 0.46f, "2階の台所（窓の間）");
            // 右の側面：入口の上の灯り、雨水（裏の角）、基礎の通気口
            W("Lamp", WallSide.Right, 1.375f, lampY, "横の入口の上");
            W("RainPipe", WallSide.Right, 1.80f, 0f, "屋上の水を、裏の角で下ろす");
            W("FoundationVent", WallSide.Right, 0.60f, vy, "床下の通気");
            // 裏：搬入口の上の灯り、外の水道（搬入口の横）、便所の丸い換気口、基礎の通気口
            W("Lamp", WallSide.Back, 0.5f, lampY, "搬入口（裏の入口）の上");
            W("Faucet", WallSide.Back, 1.0f, 0f, "搬入口の横（品物を洗う）");
            W("Vent", WallSide.Back, 1.5f, upper + 0.47f, "2階の便所（窓の間）", "Round");
            W("FoundationVent", WallSide.Back, 2.2f, vy, "床下の通気");
            // 屋上：室外機（点検の口と反対の側。ファンの口を表へ。裏の面を、裏の立ち上がりの内側から配管の長さ 24ドットの所に）
            float unitZ = s.depth * 0.5f - s.parapetThickness - (BuildingParts.RoofUnitPipeRun + BuildingParts.RoofUnitHalfDepth) * Dot;
            L.Add(new BuildingParts.Place { key = "RoofUnit", roof = true, x = -0.75f, z = unitZ, yaw = 0f, why = "屋上の、点検の口と反対の側。配管は裏の立ち上がりへ" });
            return L;
        }

        // ---- 部品の見本帳（試験用のシーンに置く） ----

        public static readonly Vector3 SheetOrigin = new Vector3(60f, 30f, 40f);
        /// <summary>2026-12-12 部品を直す：6種だけ（直す前の写真も、同じ並びで撮った）。</summary>
        public static readonly (string key, string variant, float x, float y)[] SheetItems =
        {
            ("RainPipe", "", -1.45f, 0f), ("Vent", "", -1.0f, 0.40f), ("Vent", "Round", -0.70f, 0.40f), ("Faucet", "", -0.30f, 0f),
            ("Lamp", "", 0.10f, 0.40f), ("FoundationVent", "", 0.45f, 0.06f), ("RoofUnit", "", 1.10f, 0f),
        };

        /// <summary>
        /// 灰色の壁と床（空の上、街の物が影を落とさない所）に、部品を1つずつ並べる。雨水の高さは、商店 E と同じ。
        /// 向きは商店と同じ（yaw）にして、夕方の日が、商店の表と同じように壁に当たるようにする（日陰の壁では、画面の陰影の効果で部品のまわりが黒くにじんだ）。
        /// </summary>
        public static GameObject AddSheet(Transform parent, float yaw)
        {
            var root = new GameObject("部品の見本帳"); root.transform.SetParent(parent, false); root.transform.SetPositionAndRotation(SheetOrigin, Quaternion.Euler(0f, yaw, 0f));

            var gray = AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/M_S4_SheetGray.mat");
            if (gray == null)
            {
                gray = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_S4_SheetGray" };
                gray.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.55f)); gray.SetFloat("_Smoothness", 0.1f);
                AssetDatabase.CreateAsset(gray, $"{Sample4Scene.MatFolder}/M_S4_SheetGray.mat");
            }
            GameObject Slab(string n, Vector3 c, Vector3 size)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false); g.transform.localPosition = c; g.transform.localScale = size;
                g.GetComponent<MeshRenderer>().sharedMaterial = gray; return g;
            }
            Slab("灰色の壁", new Vector3(0f, 0.85f, 0.05f), new Vector3(5f, 1.7f, 0.1f));
            Slab("灰色の床", new Vector3(0f, -0.025f, -0.75f), new Vector3(5f, 0.05f, 1.6f));
            var e = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{Sample4Shop.Folder}/{Names[0]}_Spec.asset");
            string rain = e != null ? "H" + BuildingParts.RainTop(e) : "H188";
            foreach (var (key, variant, x, y) in SheetItems)
            {
                string pn = "Part_" + key + (key == "RainPipe" ? "_" + rain : string.IsNullOrEmpty(variant) ? "" : "_" + variant);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BuildingParts.PrefabFolder}/{pn}.prefab"); if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                // 屋上の箱は床の上、正面を手前へ、配管が壁に届く位置（裏の面から壁まで 24ドット）。ほかは壁の面（z＝0）
                go.transform.localPosition = new Vector3(x, y, key == "RoofUnit" ? -(BuildingParts.RoofUnitPipeRun + BuildingParts.RoofUnitHalfDepth) * Dot : 0f);
                go.transform.localRotation = Quaternion.identity;
            }
            return root;
        }

        /// <summary>
        /// 見本帳のカメラ：見本帳の正面から左へ 12°、上へ 10°、距離 3.6、画角 30°。ボケなし、昼の光。
        /// この1枚だけ、画面の陰影の効果（SSAO）を切る（灰色の平らな壁では、部品のまわりが半径 約25ドットの黒いにじみになり、部品の形が読めなかったため）。撮ったあと元に戻す。
        /// </summary>
        public static Color32[] SheetShot(string path)
        {
            var t = GameObject.Find("部品の見本帳").transform;
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/PixelCity/Settings/PixelCity_Renderer.asset");
            var ssao = data.rendererFeatures.Where(f => f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion")).ToList();
            var was = ssao.Select(f => f.isActive).ToArray();
            var saved = LightPresets.Save();
            var main = SceneShot.MainCamera();
            var go = Object.Instantiate(main.gameObject); go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            try
            {
                LightPresets.Apply(LightPresets.Day, saved);
                foreach (var f in ssao) f.SetActive(false);
                var cam = go.GetComponent<Camera>();
                var rot = Quaternion.Euler(10f, t.eulerAngles.y + 12f, 0f);
                var focus = t.TransformPoint(new Vector3(-0.2f, 0.72f, 0f));
                go.transform.SetPositionAndRotation(focus - rot * Vector3.forward * 3.6f, rot);
                cam.fieldOfView = 30f; cam.orthographic = false;
                using (SceneShot.OverrideProfile(p => { if (p.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var d)) d.active = false; }))
                    return SceneShot.Shot(path, cam);
            }
            finally
            {
                for (int i = 0; i < ssao.Count; i++) ssao[i].SetActive(was[i]);
                LightPresets.Restore(saved);
                Object.DestroyImmediate(go);
            }
        }
    }
}
