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
    /// 塊B（2026-12-08 Phase 2 光の反映と街角の作り込み）：街角1つ分の作り込み。今ある物は残し、別の名前（_C2）で作る。標準の街には置かない。
    /// - 絵：Codex の原案（SourceArt/テクスチャ原案/*-c2-codex-20261208.png）を Pipeline のレシピ（*_c2）で整形し、Art/Textures/Corner/ に置いた物。
    ///   法線マップ（_n）は、住宅01と同じ作り方（Pipeline の normal：目地0・面1の高さ＋明るさの偏り）。
    /// - 住宅 House01_C2（住宅01の形。外壁のレンガ、スレート瓦、クリーム色の縁取り、窓、ドア、基礎）。窓とドアのへこみ 12→4ドット、窓台の厚み 8→4ドット、瓦の段の持ち上がり 3→1ドット。
    ///   雨どい（軒の下の横どいと、角の縦どい）を足した。House01_C2x2 は外壁と屋根だけ細かさ2倍（1マス256ドット）。
    /// - カフェ Cafe01_C2（外壁、店の窓、ガラスの入ったドア、日よけ、屋上の床、手すり、階段の小屋、テラスの敷石）。Cafe01_C2x2 は外壁だけ細かさ2倍。
    /// - 設備：街灯（作り込みの見本の形）、自動販売機（見本の形）、角形の郵便ポスト（新しい形）、信号機、テーブルと椅子、パラソル、ゴミ箱、消火栓、花壇。
    ///   塗装の金属・木・布・石の絵を、新しい絵（同じ大きさ）に替える。光る物（灯具、信号の灯）は替えない。
    /// - 縁の線：見た目の上限テスト2の P4 の作り方（となりの面との角度が35°より大きい縁と、形の端に1ドット。上を向いた出っ張りの縁は明るい線、ほかは暗い線）。
    ///   色の表へ寄せる処理は使わない（線の色は、その面の絵の平均の色から：暗い線＝×0.4、明るい線＝暖かい白へ40%）。
    /// - 地面：試験用のシーンで、車道・歩道・縁石・敷石のマテリアルを差し替える（地面の形とUVは同じ。絵の大きさを今の絵と同じにした）。
    /// メニュー「PixelCity > 街角の作り込み > 作る」「… > 試験用のシーンを作る」。
    /// </summary>
    public static class CornerBuilder
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string TexSub = "Corner";
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/Corner";
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/CornerDetail_Town.unity";
        public const string ScenePath2x = "Assets/PixelCity/Scenes/Candidates/CornerDetail2x_Town.unity";
        public const string Variant = "C2";

        static string T(string file) => $"{TexSub}/{file}";

        [MenuItem("PixelCity/街角の作り込み/作る（絵・建物・設備）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        [MenuItem("PixelCity/街角の作り込み/試験用のシーンを作る")]
        static void SceneMenu() => Debug.Log("[PixelCity] " + BuildScene());

        // ---- マテリアル ----
        public static Material Lit(string name, string tex, Color color, float smooth = 0.1f, string normal = null, float bump = 0.8f)
        {
            var m = PixelAssetUtil.EnsureLitMaterial(name, tex, color);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{tex}");
            m.SetTexture("_BaseMap", t); m.SetTexture("_MainTex", t); m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (normal != null)
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{normal}");
                if (n == null) throw new System.Exception("法線マップがありません: " + normal);
                m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        public sealed class Mats
        {
            public Material brick, brick2x, slate, slate2x, trim, window, door, stone, shopWindow, shopDoor, awning, roofFloor, paving, road, sidewalk, curb, wood, postFront, metalGray;
            public readonly Dictionary<string, Material> paint = new Dictionary<string, Material>();
            public Material Paint(Color c)
            {
                string key = ColorUtility.ToHtmlStringRGB(c);
                if (!paint.TryGetValue(key, out var m)) paint[key] = m = Lit("M_C2_Paint_" + key, T("paint_metal_c2.png"), c, 0.25f);
                return m;
            }
        }

        public static Mats Materials()
        {
            // 細かさ2倍の絵（1マス256ドット）を、密度の一覧に書く
            foreach (var f in new[] { "wall_brick_c2_2x", "roof_slate_c2_2x" })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{TexSub}/{f}.png");
                if (tex != null) PixelDensitySettings.Set(tex, 256);
            }
            return new Mats
            {
                brick = Lit("M_C2_Brick", T("wall_brick_c2.png"), Color.white, 0.05f, T("wall_brick_c2_n.png")),
                brick2x = Lit("M_C2_Brick2x", T("wall_brick_c2_2x.png"), Color.white, 0.05f, T("wall_brick_c2_2x_n.png")),
                slate = Lit("M_C2_Slate", T("roof_slate_c2.png"), Color.white, 0.15f, T("roof_slate_c2_n.png"), 0.6f),
                slate2x = Lit("M_C2_Slate2x", T("roof_slate_c2_2x.png"), Color.white, 0.15f, T("roof_slate_c2_2x_n.png"), 0.6f),
                trim = Lit("M_C2_Trim", T("trim_c2.png"), Color.white, 0.05f),
                window = Lit("M_C2_Window", T("window_c2.png"), Color.white, 0.5f),
                door = Lit("M_C2_Door", T("door_c2.png"), Color.white, 0.2f),
                stone = Lit("M_C2_Stone", T("stone_c2.png"), Color.white, 0.05f, T("stone_c2_n.png")),
                shopWindow = Lit("M_C2_ShopWindow", T("window_shop_c2.png"), Color.white, 0.5f),
                shopDoor = Lit("M_C2_ShopDoor", T("door_shop_c2.png"), Color.white, 0.4f),
                awning = Lit("M_C2_Awning", T("awning_c2.png"), Color.white, 0.05f),
                roofFloor = Lit("M_C2_RoofFloor", T("roof_floor_c2.png"), Color.white, 0.05f, T("roof_floor_c2_n.png"), 0.6f),
                paving = Lit("M_C2_Paving", T("paving_c2.png"), Color.white, 0.05f, T("paving_c2_n.png"), 0.6f),
                road = Lit("M_C2_Road", T("road_c2.png"), Color.white, 0.05f),
                sidewalk = Lit("M_C2_Sidewalk", T("sidewalk_c2.png"), Color.white, 0.05f, T("sidewalk_c2_n.png"), 0.6f),
                curb = Lit("M_C2_Curb", T("curb_c2.png"), Color.white, 0.05f, T("curb_c2_n.png"), 0.6f),
                wood = Lit("M_C2_Wood", T("wood_plank_c2.png"), Color.white, 0.1f),
                postFront = Lit("M_C2_PostFront", T("postbox_front_c2.png"), Color.white, 0.25f),
                metalGray = Lit("M_C2_Paint_Gutter", T("paint_metal_c2.png"), new Color32(0x6A, 0x6C, 0x70, 0xFF), 0.3f),
            };
        }

        // ---- 全部 ----
        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Corner");
            var m = Materials();
            var log = new List<string>
            {
                House(m, "House01_C2", false), House(m, "House01_C2x2", true),
                Cafe(m, "Cafe01_C2", false), Cafe(m, "Cafe01_C2x2", true),
                PostBox(m),
            };
            foreach (var (src, dst) in PropSources) log.Add(Prop(m, src, dst));
            AssetDatabase.SaveAssets();
            foreach (var n in AllPrefabs) log.Add(Edges(n));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>設備：元の Prefab と、作る Prefab。街灯と自動販売機は、作り込みの見本の形から。</summary>
        public static readonly (string src, string dst)[] PropSources =
        {
            ("StreetLamp01_Detail", "StreetLamp01_C2"), ("Vending01_Detail", "Vending01_C2"),
            ("TrafficSignal01_Green", "TrafficSignal01_Green_C2"), ("TrafficSignal01_Red", "TrafficSignal01_Red_C2"),
            ("CafeTableSet01", "CafeTableSet01_C2"), ("Parasol01", "Parasol01_C2"), ("TrashBin01", "TrashBin01_C2"),
            ("Hydrant01", "Hydrant01_C2"), ("FlowerBed01", "FlowerBed01_C2"), ("Bench01", "Bench01_C2"),
        };

        /// <summary>試験用のシーンで、元の Prefab → 作り込んだ Prefab。</summary>
        public static readonly (string orig, string c2)[] SceneSwaps =
        {
            ("Cafe01", "Cafe01_C2"), ("StreetLamp01", "StreetLamp01_C2"), ("Vending01", "Vending01_C2"), ("PostBox01", "PostBox01_C2"),
            ("TrafficSignal01_Green", "TrafficSignal01_Green_C2"), ("TrafficSignal01_Red", "TrafficSignal01_Red_C2"),
            ("CafeTableSet01", "CafeTableSet01_C2"), ("Parasol01", "Parasol01_C2"), ("TrashBin01", "TrashBin01_C2"),
            ("Hydrant01", "Hydrant01_C2"), ("FlowerBed01", "FlowerBed01_C2"), ("Bench01", "Bench01_C2"),
        };

        static IEnumerable<string> AllPrefabs => new[] { "House01_C2", "House01_C2x2", "Cafe01_C2", "Cafe01_C2x2", "PostBox01_C2" }.Concat(PropSources.Select(p => p.dst));

        // ---- 住宅 ----
        public static string House(Mats m, string name, bool twoX)
        {
            var src = AssetDatabase.LoadAssetAtPath<HouseSpec>($"{PixelAssetUtil.ModelFolder}/House01_Spec.asset");
            string path = $"{MeshFolder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<HouseSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<HouseSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            s.wallMaterial = twoX ? m.brick2x : m.brick; s.roofMaterial = twoX ? m.slate2x : m.slate;
            s.trimMaterial = m.trim; s.windowMaterial = m.window; s.doorMaterial = m.door; s.stoneMaterial = m.stone;
            s.chimneyMaterial = null;
            s.recessDepth = 4 * Dot;      // 12 → 4ドット（浅く）
            s.sillThickness = 4 * Dot;    // 8 → 4ドット（薄く）
            s.sillProjection = 6 * Dot;   // 8 → 6ドット
            s.tileLift = 1 * Dot;         // 3 → 1ドット（段の線を細く）
            EditorUtility.SetDirty(s);
            var go = HouseBuilder.Build(s, name, MeshFolder);
            Gutters(s, name, m);
            return $"{name}：{AssetDatabase.GetAssetPath(go)}";
        }

        /// <summary>雨どい：表と裏の軒の下に横どい（4×4ドット）、表の左と裏の右の角に縦どい（3×3ドット）と、軒から壁へのつなぎ。子「雨どい」として Prefab に入れる。</summary>
        static void Gutters(HouseSpec s, string name, Mats m)
        {
            var b = new PixelMeshBuilder(1);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(m.metalGray));
            float hw = s.width * 0.5f, hd = s.depth * 0.5f, slope = s.roofRise / hd;
            float eaveZ = hd + s.eaveOverhang, yEave = s.WallTop - s.eaveOverhang * slope - s.roofThickness - 1 * Dot;
            float len = hw + s.vergeOverhang;
            foreach (float sz in new[] { -1f, 1f })
            {
                var c = new Vector3(0f, yEave - 2 * Dot, sz * (eaveZ - 2 * Dot));
                PropMesh.Box(b, 0, c, new Vector3(len * 2f, 4 * Dot, 4 * Dot));
                float px = sz < 0 ? -hw + 2 * Dot : hw - 2 * Dot;          // 縦どい：表は左、裏は右の角
                float pz = sz * (hd + 2 * Dot);
                PropMesh.Box(b, 0, new Vector3(px, (s.foundationHeight + yEave - 4 * Dot) * 0.5f, pz), new Vector3(3 * Dot, yEave - 4 * Dot - s.foundationHeight, 3 * Dot));
                // 軒の横どいから縦どいへのつなぎ（水平）
                PropMesh.Box(b, 0, new Vector3(px, yEave - 5 * Dot, sz * (hd + (s.eaveOverhang) * 0.5f)), new Vector3(3 * Dot, 3 * Dot, s.eaveOverhang - 2 * Dot));
            }
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Gutter_Mesh.asset");
            AddChild(name, "雨どい", mesh, new[] { m.metalGray });
        }

        // ---- カフェ ----
        public static string Cafe(Mats m, string name, bool twoX)
        {
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{PixelAssetUtil.ModelFolder}/Cafe01_Spec.asset");
            string path = $"{MeshFolder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            s.wallMaterial = twoX ? m.brick2x : m.brick; s.trimMaterial = m.trim; s.windowMaterial = m.window; s.doorMaterial = m.shopDoor;
            s.stoneMaterial = m.stone; s.roofMaterial = m.roofFloor; s.shopWindowMaterial = m.shopWindow; s.awningMaterial = m.awning;
            s.forecourtMaterial = m.paving; s.railMaterial = m.Paint(new Color32(0x3A, 0x3A, 0x3C, 0xFF));
            if (s.balconyMaterial != null) s.balconyMaterial = s.wallMaterial;
            s.recessDepth = 4 * Dot; s.sillThickness = 4 * Dot; s.sillProjection = 6 * Dot;
            EditorUtility.SetDirty(s);
            var go = CafeBuilder.Build(s);
            // 付属の物（テラスの席など）は、作り込んだ物に差し替える
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(go));
            try
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform).ToList())
                {
                    var r = t.GetComponent<MeshRenderer>(); if (r == null) continue;
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++) { var nm = Remap(m, mats[i]); if (nm != mats[i]) { mats[i] = nm; changed = true; } }
                    if (changed) r.sharedMaterials = mats;
                }
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(go));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return $"{name}：{AssetDatabase.GetAssetPath(go)}";
        }

        // ---- 設備 ----
        /// <summary>今の絵のマテリアルを、新しい絵のマテリアルに（光る物と、そのままでよい物は替えない）。</summary>
        static Material Remap(Mats m, Material src)
        {
            if (src == null) return null;
            if (src.IsKeywordEnabled("_EMISSION") || src.name.StartsWith("M_Lamp") || src.name.StartsWith("M_C2_")) return src;
            var tex = src.GetTexture("_BaseMap"); string tn = tex != null ? tex.name : "";
            var col = src.GetColor("_BaseColor");
            if (src.name == "M_PaintWoodLight" || tn.StartsWith("wall_wood")) return m.wood;
            if (tn == "paint_base_01" || tn == "paint_metal_02") return m.Paint(col);
            if (tn == "awning_stripe_01") return m.awning;
            if (tn == "stone_block_02_hi") return m.stone;
            return src;
        }

        static string Prop(Mats m, string src, string dst)
        {
            string sp = $"{PixelAssetUtil.PrefabFolder}/{src}.prefab", dp = $"{PixelAssetUtil.PrefabFolder}/{dst}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(sp) == null) return $"{dst}：元の {src} がない";
            var root = PrefabUtility.LoadPrefabContents(sp);
            try
            {
                int n = 0;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) { var nm = Remap(m, mats[i]); if (nm != mats[i]) { mats[i] = nm; n++; } }
                    r.sharedMaterials = mats;
                }
                var old = root.transform.Find("縁の線"); if (old != null) Object.DestroyImmediate(old.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, dp);
                return $"{dst}：マテリアル {n}か所を差し替え";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>角形の郵便ポスト（新しい形）：台（4ドット）、胴（24×18×40ドット。表の面は絵）、上の笠（2ドット、少し出す）、投入口のひさし。</summary>
        static string PostBox(Mats m)
        {
            var red = m.Paint(new Color32(0xD8, 0x44, 0x36, 0xFF)); var dark = m.Paint(new Color32(0x44, 0x44, 0x47, 0xFF));
            var mats = new[] { red, m.postFront, dark };
            var b = new PixelMeshBuilder(3);
            b.SetUvScale(0, PixelAssetUtil.UvScaleFor(red)); b.SetUvScale(2, PixelAssetUtil.UvScaleFor(dark));
            float w = 24 * Dot, d = 18 * Dot, h = 40 * Dot, baseH = 6 * Dot;
            PropMesh.BoxOnGround(b, 2, Vector3.zero, new Vector3(w - 6 * Dot, baseH, d - 6 * Dot));
            PropMesh.BoxOnGround(b, 0, Vector3.up * baseH, new Vector3(w, h, d), BoxFaces.All & ~BoxFaces.Bottom & ~BoxFaces.Front);
            PropMesh.Decal(b, 1, new Vector3(0f, baseH + h * 0.5f, -d * 0.5f), Vector3.right * w, Vector3.up * h, Vector3.back);
            PropMesh.BoxOnGround(b, 0, Vector3.up * (baseH + h), new Vector3(w + 2 * Dot, 2 * Dot, d + 2 * Dot));
            PropMesh.BoxOnGround(b, 0, Vector3.up * (baseH + h + 2 * Dot), new Vector3(w - 2 * Dot, 2 * Dot, d - 2 * Dot));
            PropMesh.Box(b, 0, new Vector3(0f, baseH + h - 9 * Dot, -d * 0.5f - 1 * Dot), new Vector3(20 * Dot, 1 * Dot, 2 * Dot));
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/PostBox01_C2_Mesh.asset");
            var go = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/PostBox01_C2.prefab", mesh, b.KeepUsed(mats));
            return $"PostBox01_C2：角形（三角形 {mesh.triangles.Length / 3}）";
        }

        // ---- 縁の線 ----
        /// <summary>Prefab の根のメッシュの縁に、1ドットの線を足す（子「縁の線」）。</summary>
        public static string Edges(string name)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("縁の線"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var mf = root.GetComponent<MeshFilter>(); var mr = root.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null) return $"{name}：縁の線なし（根にメッシュがない）";
                var avgs = mr.sharedMaterials.Select(Avg).ToArray();
                var (mesh, mats) = LookTestP4Builder.EdgeLines(mf.sharedMesh, avgs, null, Variant, out int count);
                if (mesh == null) return $"{name}：縁の線 0";
                string mp = $"{MeshFolder}/{name}_Edges.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
                else AssetDatabase.CreateAsset(mesh, mp);
                var child = new GameObject("縁の線");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = child.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return $"{name}：縁の線 {count}本";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static readonly Dictionary<Material, Vector3> _avg = new Dictionary<Material, Vector3>();
        /// <summary>マテリアルの、絵の平均の色 × 色（0〜255）。</summary>
        static Vector3 Avg(Material m)
        {
            if (m == null) return Vector3.one * 128f;
            if (_avg.TryGetValue(m, out var v)) return v;
            var c = m.GetColor("_BaseColor"); var tex = m.GetTexture("_BaseMap") as Texture2D;
            Vector3 a = new Vector3(255f, 255f, 255f);
            if (tex != null)
            {
                var px = LookTestP4Builder.ReadPixels(tex); double r = 0, g = 0, bb = 0;
                foreach (var p in px) { r += p.r; g += p.g; bb += p.b; }
                a = new Vector3((float)(r / px.Length), (float)(g / px.Length), (float)(bb / px.Length));
            }
            v = new Vector3(a.x * c.r, a.y * c.g, a.z * c.b);
            _avg[m] = v; return v;
        }

        static void AddChild(string prefabName, string childName, Mesh mesh, Material[] mats)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{prefabName}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var t = root.transform.Find(childName);
                var go = t != null ? t.gameObject : new GameObject(childName);
                go.transform.SetParent(root.transform, false);
                var f = go.GetComponent<MeshFilter>(); if (f == null) f = go.AddComponent<MeshFilter>(); f.sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>(); if (r == null) r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---- 試験用のシーン ----
        /// <summary>
        /// StandardTown の複製に、作り込んだ物を足す。元の物（カフェ、街灯・設備など、カフェから半径 Radius 以内）は残して隠し、同じ位置に作り込んだ物を置く。
        /// 住宅 H1（カフェの西の区画の住宅01の形）を House01_C2 に。地面の車道・歩道・縁石・敷石は、切り替えでマテリアルを差し替える。
        /// 窓の明かりは、作り込んだ物で作り直す（名前の頭 CornerDetail。標準の街のアセットは変えない）。
        /// </summary>
        public const float Radius = 9f;
        public static readonly Vector3 CafePos = new Vector3(7.9f, 0f, 8.28f);

        public static string BuildScene(bool twoX = false)
        {
            var m = Materials();
            string scenePath = twoX ? ScenePath2x : ScenePath;
            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, scenePath);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var originals = new List<GameObject>(); var details = new List<GameObject>();
            string Suffix(string n) => twoX && (n == "Cafe01_C2") ? "Cafe01_C2x2" : n;
            foreach (var rootName in new[] { "建物", "設備" })
            {
                var root = scene.GetRootGameObjects().First(g => g.name == rootName);
                foreach (Transform t in root.transform.Cast<Transform>().ToList())
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    if (src == null) continue;
                    float dist = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(CafePos.x, CafePos.z));
                    string c2 = null;
                    if (t.name.StartsWith("H1 住宅01")) { if (dist < 7f) c2 = twoX ? "House01_C2x2" : "House01_C2"; }
                    else if (dist <= Radius) c2 = SceneSwaps.Where(s => s.orig == src.name).Select(s => Suffix(s.c2)).FirstOrDefault();
                    if (c2 == null) continue;
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c2}.prefab");
                    if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    go.transform.SetPositionAndRotation(t.position, t.rotation); go.transform.localScale = t.localScale;
                    go.name = t.name + "（作り込み）";
                    originals.Add(t.gameObject); details.Add(go);
                }
            }
            foreach (var o in originals) o.SetActive(false);
            // 窓の明かり（作り込んだ物で作り直す）
            var wl = TownEffectsBuilder.BuildWindowLights(StandardTownBuilder.Town, twoX ? "CornerDetail2x" : "CornerDetail");
            // 地面
            var ground = scene.GetRootGameObjects().First(g => g.name.Contains("Ground"));
            var grs = ground.GetComponentsInChildren<MeshRenderer>(true);
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var gOrig = new[] { Load("M_Road"), Load("M_Sidewalk"), Load("M_StoneBlock"), Load("M_Paving") };
            var gDet = new[] { m.road, m.sidewalk, m.curb, m.paving };
            // 切り替え
            var sw = new GameObject("街角の作り込み").AddComponent<CornerDetailSwitcher>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sw.gameObject, scene);
            sw.rig = Object.FindFirstObjectByType<CameraRig>();
            sw.volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            sw.originals = originals.ToArray(); sw.details = details.ToArray();
            sw.groundRenderers = grs; sw.groundOriginal = gOrig; sw.groundDetail = gDet;
            sw.views = LookTestSceneBuilder.Views();
            sw.showDetail = false; sw.Apply();   // 保存するのは「今の街」の状態（地面のマテリアルも元のまま）
            sw.showDetail = true;                 // 再生を始めたときは「今回の街角」
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"試験用のシーン：作り込んだ物 {details.Count}（{string.Join("、", details.Select(d => d.name).Take(40))}）\n{wl}\n保存：{scenePath}";
        }
    }
}
