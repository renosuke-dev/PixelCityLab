using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-08 描き込みと車と街の直し 塊A：街角の描き込みを、もう一段増やした版（名前の後ろに _C3）。前回の _C2 と、標準の物は変えない。
    /// - 絵（Art/Textures/Corner3/）：
    ///   ・レンガ・瓦・窓・ドアは、作り直した Codex の原案（*-c3-codex-*.png）から。壁の小物9つは、部品の表の原案（wall-parts-c3）から。
    ///   ・ほかは前回の原案（*-c2-codex-*.png）を、整形し直した物。並びの決まった絵（レンガ・瓦・石・敷石・歩道・縁石・屋上の床）は、
    ///     細部を残す組み直し（Pipeline の regrid：縁の線を切り落とさない、1個の中を中央値でならさない、目地も原案から読む）。
    ///     ほかは、色の数を減らさずに読み取る（fit の色数 64 → 256〜512）。減色は 1024 色（塊A-1 で、256 色では色が減ると測った）。
    ///   ・レンガは、1個16×8ドット（1マス128ドット）と、1個32×16ドット（2倍、1マス256ドット。原案の描いたドットのまま）の2つ。
    /// - 形：前回の _C2 と同じ（窓台 4ドット・へこみ 4ドット・瓦の段 1ドット、雨どい、縁の線）。
    /// - 面の上の小さな部品（子「小物」）：雨だれの跡（窓台の下）、窓の花台（表の1階の窓、左の妻側の2階の窓）、壁の換気口（妻側の低い所）、表札と郵便受け（玄関の横）、
    ///   窓の飾り格子（左の1階の窓）、軒下の持ち送り（表と裏の軒）、ガスの管とメーター（右の壁）。カフェは、花台・雨だれ・換気口・看板を吊る腕と吊り看板。
    /// メニュー「PixelCity > 街角の作り込み3 > 作る」「… > 試験用のシーンを作る」。
    /// </summary>
    public static class CornerC3
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string TexSub = "Corner3";
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/Corner3";
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/CornerC3_Town.unity";
        public const string Variant = "C3";
        static string T(string file) => $"{TexSub}/{file}";

        [MenuItem("PixelCity/街角の作り込み3/作る（絵・建物・設備）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        [MenuItem("PixelCity/街角の作り込み3/試験用のシーンを作る")]
        static void SceneMenu() => Debug.Log("[PixelCity] " + BuildScene());

        public sealed class Mats
        {
            public Material brick, brick2x, slate, trim, window, door, stone, shopWindow, shopDoor, awning, roofFloor, paving, road, sidewalk, curb, wood, postFront, metalGray;
            public readonly Dictionary<string, Material> paint = new Dictionary<string, Material>();
            public readonly Dictionary<string, Material> parts = new Dictionary<string, Material>();
            public Material Paint(Color c)
            {
                string key = ColorUtility.ToHtmlStringRGB(c);
                if (!paint.TryGetValue(key, out var m)) paint[key] = m = CornerBuilder.Lit("M_C3_Paint_" + key, T("paint_metal_c3.png"), c, 0.25f);
                return m;
            }
            /// <summary>壁の小物の絵（切り抜き、両面）。</summary>
            public Material Part(string n)
            {
                if (!parts.TryGetValue(n, out var m))
                {
                    m = PixelAssetUtil.EnsureCutoutMaterial("M_C3_Part_" + n, T($"part_{n}_c3.png"), 0.15f);
                    parts[n] = m;
                }
                return m;
            }
        }

        public static Mats Materials()
        {
            var t2 = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{TexSub}/wall_brick_c3_2x.png");
            if (t2 != null) PixelDensitySettings.Set(t2, 256);
            var m = new Mats
            {
                brick = CornerBuilder.Lit("M_C3_Brick", T("wall_brick_c3.png"), Color.white, 0.05f, T("wall_brick_c3_n.png")),
                brick2x = CornerBuilder.Lit("M_C3_Brick2x", T("wall_brick_c3_2x.png"), Color.white, 0.05f, T("wall_brick_c3_2x_n.png")),
                slate = CornerBuilder.Lit("M_C3_Slate", T("roof_slate_c3.png"), Color.white, 0.15f, T("roof_slate_c3_n.png"), 0.6f),
                trim = CornerBuilder.Lit("M_C3_Trim", T("trim_c3.png"), Color.white, 0.05f),
                window = CornerBuilder.Lit("M_C3_Window", T("window_c3.png"), Color.white, 0.5f),
                door = CornerBuilder.Lit("M_C3_Door", T("door_c3.png"), Color.white, 0.2f),
                stone = CornerBuilder.Lit("M_C3_Stone", T("stone_c3.png"), Color.white, 0.05f, T("stone_c3_n.png")),
                shopWindow = CornerBuilder.Lit("M_C3_ShopWindow", T("window_shop_c3.png"), Color.white, 0.5f),
                shopDoor = CornerBuilder.Lit("M_C3_ShopDoor", T("door_shop_c3.png"), Color.white, 0.4f),
                awning = CornerBuilder.Lit("M_C3_Awning", T("awning_c3.png"), Color.white, 0.05f),
                roofFloor = CornerBuilder.Lit("M_C3_RoofFloor", T("roof_floor_c3.png"), Color.white, 0.05f, T("roof_floor_c3_n.png"), 0.6f),
                paving = CornerBuilder.Lit("M_C3_Paving", T("paving_c3.png"), Color.white, 0.05f, T("paving_c3_n.png"), 0.6f),
                road = CornerBuilder.Lit("M_C3_Road", T("road_c3.png"), Color.white, 0.05f),
                sidewalk = CornerBuilder.Lit("M_C3_Sidewalk", T("sidewalk_c3.png"), Color.white, 0.05f, T("sidewalk_c3_n.png"), 0.6f),
                curb = CornerBuilder.Lit("M_C3_Curb", T("curb_c3.png"), Color.white, 0.05f, T("curb_c3_n.png"), 0.6f),
                wood = CornerBuilder.Lit("M_C3_Wood", T("wood_plank_c3.png"), Color.white, 0.1f),
                postFront = CornerBuilder.Lit("M_C3_PostFront", T("postbox_front_c3.png"), Color.white, 0.25f),
                metalGray = CornerBuilder.Lit("M_C3_Paint_Gutter", T("paint_metal_c3.png"), new Color32(0x6A, 0x6C, 0x70, 0xFF), 0.3f),
            };
            // 歩道の絵は 128×128（前回は同じ16段を2回並べた 256×256）。地面の形と UV は標準の物なので、繰り返しを2倍にして同じ大きさで貼る
            m.sidewalk.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); EditorUtility.SetDirty(m.sidewalk);
            return m;
        }

        // ---- 全部 ----
        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Corner3");
            var m = Materials();
            var log = new List<string>
            {
                House(m, "House01_C3", false), House(m, "House01_C3x2", true),
                Cafe(m, "Cafe01_C3", false), Cafe(m, "Cafe01_C3x2", true),
            };
            foreach (var (src, dst) in PropSources) log.Add(Prop(m, src, dst));
            AssetDatabase.SaveAssets();
            foreach (var n in AllPrefabs) log.Add(Edges(n));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>設備：前回の _C2 の Prefab から作る（形は同じ。絵だけ _C3 に）。</summary>
        public static readonly (string src, string dst)[] PropSources =
        {
            ("StreetLamp01_C2", "StreetLamp01_C3"), ("Vending01_C2", "Vending01_C3"), ("PostBox01_C2", "PostBox01_C3"),
            ("TrafficSignal01_Green_C2", "TrafficSignal01_Green_C3"), ("TrafficSignal01_Red_C2", "TrafficSignal01_Red_C3"),
            ("CafeTableSet01_C2", "CafeTableSet01_C3"), ("Parasol01_C2", "Parasol01_C3"), ("TrashBin01_C2", "TrashBin01_C3"),
            ("Hydrant01_C2", "Hydrant01_C3"), ("FlowerBed01_C2", "FlowerBed01_C3"), ("Bench01_C2", "Bench01_C3"),
        };

        static IEnumerable<string> AllPrefabs => new[] { "House01_C3", "House01_C3x2", "Cafe01_C3", "Cafe01_C3x2" }.Concat(PropSources.Select(p => p.dst));

        // ---- 住宅 ----
        public static string House(Mats m, string name, bool twoX)
        {
            var src = AssetDatabase.LoadAssetAtPath<HouseSpec>($"{CornerBuilder.MeshFolder}/House01_C2_Spec.asset");
            string path = $"{MeshFolder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<HouseSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<HouseSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            s.wallMaterial = twoX ? m.brick2x : m.brick; s.roofMaterial = m.slate;
            s.trimMaterial = m.trim; s.windowMaterial = m.window; s.doorMaterial = m.door; s.stoneMaterial = m.stone;
            s.chimneyMaterial = null;
            EditorUtility.SetDirty(s);
            var go = HouseBuilder.Build(s, name, MeshFolder);
            Gutters(s, name, m);
            int n = HouseParts(s, name, m);
            return $"{name}：{AssetDatabase.GetAssetPath(go)}（小物 {n}）";
        }

        /// <summary>雨どい（前回の _C2 と同じ形。絵だけ _C3）。</summary>
        public static void Gutters(HouseSpec s, string name, Mats m)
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
                float px = sz < 0 ? -hw + 2 * Dot : hw - 2 * Dot;
                float pz = sz * (hd + 2 * Dot);
                PropMesh.Box(b, 0, new Vector3(px, (s.foundationHeight + yEave - 4 * Dot) * 0.5f, pz), new Vector3(3 * Dot, yEave - 4 * Dot - s.foundationHeight, 3 * Dot));
                PropMesh.Box(b, 0, new Vector3(px, yEave - 5 * Dot, sz * (hd + (s.eaveOverhang) * 0.5f)), new Vector3(3 * Dot, 3 * Dot, s.eaveOverhang - 2 * Dot));
            }
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Gutter_Mesh.asset");
            AddChild(name, "雨どい", mesh, new[] { m.metalGray });
        }

        // ---- 面の上の小さな部品 ----
        struct WallF
        {
            public Vector3 origin, right, normal;
            public Vector3 P(float u, float y, float off = 0f) => origin + right * u + Vector3.up * y + normal * off;
        }

        static WallF Frame(WallSide side, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            switch (side)
            {
                case WallSide.Front: return new WallF { origin = new Vector3(-hw, 0f, -hd), right = Vector3.right, normal = Vector3.back };
                case WallSide.Right: return new WallF { origin = new Vector3(hw, 0f, -hd), right = Vector3.forward, normal = Vector3.right };
                case WallSide.Back: return new WallF { origin = new Vector3(hw, 0f, hd), right = Vector3.left, normal = Vector3.forward };
                default: return new WallF { origin = new Vector3(-hw, 0f, hd), right = Vector3.back, normal = Vector3.left };
            }
        }

        /// <summary>小物を作る道具：部品の絵（切り抜き）ごとに1つの面のまとまり、ほかに木・塗装の箱。</summary>
        sealed class Parts
        {
            public readonly PixelMeshBuilder b;
            readonly List<Material> mats;
            readonly Dictionary<Material, int> index = new Dictionary<Material, int>();
            public int count;
            public Parts(int max) { b = new PixelMeshBuilder(max); mats = new List<Material>(); }
            public int Sub(Material mat)
            {
                if (index.TryGetValue(mat, out int i)) return i;
                i = mats.Count; mats.Add(mat); index[mat] = i;
                var tex = mat.GetTexture("_BaseMap");
                if (mat.name.StartsWith("M_C3_Part_")) b.SetUvScale(i, Vector2.one); else b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mat));
                return i;
            }
            /// <summary>壁に貼る絵（壁から off だけ浮かせる）。u・y は中心、w・h はドット数。</summary>
            public void Decal(Material mat, WallF f, float u, float y, int w, int h, float off = 0.5f * Dot)
            {
                PropMesh.Decal(b, Sub(mat), f.P(u, y, off), f.right * (w * Dot), Vector3.up * (h * Dot), f.normal); count++;
            }
            /// <summary>壁から直角に出る板（持ち送り、看板の腕）。絵の左の端が壁に付く。u は壁に沿った位置、yTop は上の端。</summary>
            public void Fin(Material mat, WallF f, float u, float yTop, int w, int h)
            {
                var c = f.P(u, yTop - h * Dot * 0.5f, w * Dot * 0.5f);
                PropMesh.Decal(b, Sub(mat), c, f.normal * (w * Dot), Vector3.up * (h * Dot), Vector3.Cross(f.normal, Vector3.up)); count++;
            }
            public void Box(Material mat, Vector3 c, Vector3 size) { PropMesh.Box(b, Sub(mat), c, size); count++; }
            public Material[] Materials => mats.ToArray();
            public Mesh Save(string path)
            {
                var used = b.KeepUsed(Materials);
                var mesh = PixelAssetUtil.SaveMesh(b, path);
                _used = used; return mesh;
            }
            public Material[] _used;
        }

        public static int HouseParts(HouseSpec s, string name, Mats m)
        {
            var p = new Parts(16);
            var wood = m.wood; var dark = m.Paint(new Color32(0x3E, 0x5A, 0x48, 0xFF));
            foreach (var o in s.openings)
            {
                var f = Frame(o.wall, s.width, s.depth);
                float floorY = s.foundationHeight + o.floor * s.floorHeight;
                if (o.kind == OpeningKind.Window)
                {
                    float y0 = floorY + s.windowSillHeight;
                    // 雨だれの跡（窓台の下）。1階の窓は基礎の上まで
                    int h = o.floor == 0 ? 20 : 32;
                    p.Decal(m.Part("streaks"), f, o.center, y0 - s.sillThickness - h * Dot * 0.5f - 1 * Dot, 16, h);
                    // 窓の花台（表の1階の窓と、左の妻側の2階の窓。表の2階の窓は、街角の角度では軒と雨どいでほとんど隠れるため）：箱の形と、花の絵（窓台の上、窓台の前の縁）
                    if ((o.wall == WallSide.Front && o.floor == 0) || (o.wall == WallSide.Left && o.floor == 1))
                    {
                        p.Box(wood, f.P(o.center, y0 + 4 * Dot, s.sillProjection - 4 * Dot), Abs(f.right * (30 * Dot) + Vector3.up * (8 * Dot) + f.normal * (6 * Dot)));
                        p.Decal(m.Part("flowerbox"), f, o.center, y0 + 7 * Dot, 32, 14, s.sillProjection - 0.5f * Dot);
                    }
                    // 窓の飾り格子（左の1階の窓。窓の下の部分）
                    if (o.wall == WallSide.Left && o.floor == 0)
                        p.Decal(m.Part("grille"), f, o.center, y0 + 10 * Dot, 32, 20, 1f * Dot);
                }
                else if (o.kind == OpeningKind.Door)
                {
                    // 表札（ドアの右）、郵便受け（ドアの左。箱の形＋表の絵）
                    float yb = s.foundationHeight;
                    p.Decal(m.Part("nameplate"), f, o.center + s.doorSize.x * 0.5f + 14 * Dot, yb + 0.40f, 20, 10);
                    float mu = o.center - s.doorSize.x * 0.5f - 14 * Dot;
                    p.Box(dark, f.P(mu, yb + 0.30f, 2.5f * Dot), Abs(f.right * (16 * Dot) + Vector3.up * (20 * Dot) + f.normal * (5 * Dot)));
                    p.Decal(m.Part("mailbox"), f, mu, yb + 0.30f, 16, 20, 5.5f * Dot);
                }
            }
            // 壁の換気口（妻側の低い所）
            foreach (var side in new[] { WallSide.Left, WallSide.Right })
            {
                var f = Frame(side, s.width, s.depth);
                p.Decal(m.Part("vent"), f, s.depth * 0.25f, s.foundationHeight + 10 * Dot, 16, 16);
            }
            // 軒下の持ち送り（表と裏の軒。0.5マスおき）
            foreach (var side in new[] { WallSide.Front, WallSide.Back })
            {
                var f = Frame(side, s.width, s.depth);
                for (float u = 0.25f; u < s.width; u += 0.5f) p.Fin(m.Part("bracket"), f, u, s.WallTop - 1 * Dot, 10, 20);
            }
            // ガスの管とメーター（右の壁の前寄り）
            {
                var f = Frame(WallSide.Right, s.width, s.depth);
                float u = 0.28f;
                p.Box(m.metalGray, f.P(u, (s.foundationHeight + 0.62f) * 0.5f + 0.02f, 2 * Dot), Abs(f.right * (3 * Dot) + Vector3.up * (0.62f - s.foundationHeight) + f.normal * (3 * Dot)));
                p.Box(m.Paint(new Color32(0x9A, 0x9C, 0x96, 0xFF)), f.P(u + 12 * Dot, s.foundationHeight + 0.30f, 3 * Dot), Abs(f.right * (14 * Dot) + Vector3.up * (18 * Dot) + f.normal * (6 * Dot)));
                for (int k = 0; k < 3; k++) p.Box(m.metalGray, f.P(u, s.foundationHeight + 0.12f + k * 0.16f, 1.5f * Dot), Abs(f.right * (6 * Dot) + Vector3.up * (2 * Dot) + f.normal * (3 * Dot)));
            }
            var mesh = p.Save($"{MeshFolder}/{name}_Parts_Mesh.asset");
            AddChild(name, "小物", mesh, p._used);
            return p.count;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ---- カフェ ----
        public static string Cafe(Mats m, string name, bool twoX)
        {
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{CornerBuilder.MeshFolder}/Cafe01_C2_Spec.asset");
            string path = $"{MeshFolder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec";
            s.wallMaterial = twoX ? m.brick2x : m.brick; s.trimMaterial = m.trim; s.windowMaterial = m.window; s.doorMaterial = m.shopDoor;
            s.stoneMaterial = m.stone; s.roofMaterial = m.roofFloor; s.shopWindowMaterial = m.shopWindow; s.awningMaterial = m.awning;
            s.forecourtMaterial = m.paving; s.railMaterial = m.Paint(new Color32(0x3A, 0x3A, 0x3C, 0xFF));
            if (s.balconyMaterial != null) s.balconyMaterial = s.wallMaterial;
            EditorUtility.SetDirty(s);
            var go = CafeBuilder.Build(s);
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(go));
            try
            {
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.transform == root.transform) continue;
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++) { var nm = Remap(m, mats[i]); if (nm != mats[i]) { mats[i] = nm; changed = true; } }
                    if (changed) r.sharedMaterials = mats;
                }
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(go));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            int n = CafeParts(s, name, m);
            return $"{name}：{AssetDatabase.GetAssetPath(go)}（小物 {n}）";
        }

        /// <summary>signArmU・signArmTop（2026-12-17）：吊り看板の腕の、壁に沿った位置と上の端の高さ。負なら今まで通り（右の端から 0.12、日よけの上）。</summary>
        public static int CafeParts(CafeSpec s, string name, Mats m, bool signArm = true, bool vents = true, float signArmU = -1f, float signArmTop = -1f)
        {
            var p = new Parts(16);
            foreach (var o in s.openings)
            {
                if (o.kind != CafeOpeningKind.Window) continue;
                var f = Frame(o.wall, s.width, s.depth);
                float y0 = s.foundationHeight + o.floor * s.floorHeight + s.windowSillHeight;
                p.Decal(m.Part("streaks"), f, o.center, y0 - s.sillThickness - 16 * Dot - 1 * Dot, 16, 32);
                if (o.wall == WallSide.Front && o.floor >= 1)
                {
                    p.Box(m.wood, f.P(o.center, y0 + 4 * Dot, s.sillProjection - 4 * Dot), Abs(f.right * (30 * Dot) + Vector3.up * (8 * Dot) + f.normal * (6 * Dot)));
                    p.Decal(m.Part("flowerbox"), f, o.center, y0 + 7 * Dot, 32, 14, s.sillProjection - 0.5f * Dot);
                }
            }
            foreach (var side in vents ? new[] { WallSide.Left, WallSide.Right } : new WallSide[0]) // 2026-12-12：部品の辞書の換気口を使う建物は vents=false
            {
                var f = Frame(side, s.width, s.depth);
                p.Decal(m.Part("vent"), f, s.depth * 0.75f, s.foundationHeight + 10 * Dot, 16, 16);
            }
            // 看板を吊る腕と、吊り看板（表の右の端、日よけの上）
            if (signArm)
            {
                var f = Frame(WallSide.Front, s.width, s.depth);
                float u = signArmU >= 0f ? signArmU : s.width - 0.12f, yTop = signArmTop >= 0f ? signArmTop : s.awningTop + 0.25f;
                p.Fin(m.Part("signarm"), f, u, yTop, 28, 20);
                var board = m.Paint(new Color32(0x2F, 0x4A, 0x3A, 0xFF));
                var c = f.P(u, yTop - 20 * Dot - 8 * Dot, 18 * Dot);
                p.Box(board, c, Abs(f.normal * (20 * Dot) + Vector3.up * (14 * Dot) + f.right * (2 * Dot)));
                p.Box(m.trim, c, Abs(f.normal * (22 * Dot) + Vector3.up * (16 * Dot) + f.right * (1 * Dot)));
            }
            var mesh = p.Save($"{MeshFolder}/{name}_Parts_Mesh.asset");
            AddChild(name, "小物", mesh, p._used);
            return p.count;
        }

        // ---- 設備 ----
        /// <summary>_C2 のマテリアル（または今の街のマテリアル）を、_C3 のマテリアルに。光る物は替えない。</summary>
        public static Material Remap(Mats m, Material src)
        {
            if (src == null) return null;
            if (src.IsKeywordEnabled("_EMISSION") || src.name.StartsWith("M_Lamp") || src.name.StartsWith("M_C3_")) return src;
            var col = src.GetColor("_BaseColor");
            switch (src.name)
            {
                case "M_C2_Paint_Gutter": return m.metalGray;
                case "M_C2_Wood": return m.wood;
                case "M_C2_Awning": return m.awning;
                case "M_C2_Stone": return m.stone;
                case "M_C2_PostFront": return m.postFront;
                case "M_C2_Trim": return m.trim;
                case "M_C2_Brick": return m.brick;
                case "M_C2_Paving": return m.paving;
                case "M_C2_RoofFloor": return m.roofFloor;
                case "M_C2_Window": return m.window;
                case "M_C2_ShopWindow": return m.shopWindow;
                case "M_C2_ShopDoor": return m.shopDoor;
            }
            if (src.name.StartsWith("M_C2_Paint_")) return m.Paint(col);
            var tex = src.GetTexture("_BaseMap"); string tn = tex != null ? tex.name : "";
            if (src.name == "M_PaintWoodLight" || tn.StartsWith("wall_wood")) return m.wood;
            if (tn == "paint_base_01" || tn == "paint_metal_02") return m.Paint(col);
            if (tn == "awning_stripe_01") return m.awning;
            if (tn == "stone_block_02_hi") return m.stone;
            return src;
        }

        public static string Prop(Mats m, string src, string dst)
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

        // ---- 縁の線 ----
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
        /// StandardTown の複製に、前回の街角（_C2）と今回の街角（_C3）を同じ位置に置く（元の物は隠す）。X キーで前回 ↔ 今回。
        /// 地面（車道・歩道・縁石・敷石）は、前回の絵のマテリアルにしてから、切り替えで今回の絵へ差し替える。
        /// twoX：外壁のレンガを2倍（1個32×16ドット）にした住宅とカフェ。
        /// </summary>
        public static string BuildScene(bool twoX = false)
        {
            var m = Materials(); var m2 = CornerBuilder.Materials();
            string scenePath = twoX ? ScenePath.Replace("CornerC3_", "CornerC3x2_") : ScenePath;
            TownLabBuilder.CopySceneKeepGuid(StandardTownBuilder.ScenePath, scenePath);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var prev = new List<GameObject>(); var now = new List<GameObject>(); var hidden = new List<GameObject>();
            foreach (var rootName in new[] { "建物", "設備" })
            {
                var root = scene.GetRootGameObjects().First(g => g.name == rootName);
                foreach (Transform t in root.transform.Cast<Transform>().ToList())
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    if (src == null) continue;
                    float dist = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(CornerBuilder.CafePos.x, CornerBuilder.CafePos.z));
                    string c2 = null;
                    if (t.name.StartsWith("H1 住宅01")) { if (dist < 7f) c2 = "House01_C2"; }
                    else if (dist <= CornerBuilder.Radius) c2 = CornerBuilder.SceneSwaps.Where(s => s.orig == src.name).Select(s => s.c2).FirstOrDefault();
                    if (c2 == null) continue;
                    string c3 = c2.Replace("_C2", "_C3");
                    if (twoX && (c3 == "House01_C3" || c3 == "Cafe01_C3")) c3 = c3.Replace("_C3", "_C3x2");
                    var p2 = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c2}.prefab");
                    var p3 = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c3}.prefab");
                    if (p2 == null || p3 == null) continue;
                    foreach (var (pf, list, tag) in new[] { (p2, prev, "（前回）"), (p3, now, "（今回）") })
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, root.transform);
                        go.transform.SetPositionAndRotation(t.position, t.rotation); go.transform.localScale = t.localScale;
                        go.name = t.name + tag; list.Add(go);
                    }
                    hidden.Add(t.gameObject);
                }
            }
            foreach (var o in hidden) o.SetActive(false);
            // 地面：標準 → 前回の絵
            var ground = scene.GetRootGameObjects().First(g => g.name.Contains("Ground"));
            var grs = ground.GetComponentsInChildren<MeshRenderer>(true);
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var gStd = new[] { Load("M_Road"), Load("M_Sidewalk"), Load("M_StoneBlock"), Load("M_Paving") };
            var gPrev = new[] { m2.road, m2.sidewalk, m2.curb, m2.paving };
            var gNow = new[] { m.road, m.sidewalk, m.curb, m.paving };
            foreach (var r in grs)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) { int k = System.Array.IndexOf(gStd, mats[i]); if (k >= 0) mats[i] = gPrev[k]; }
                r.sharedMaterials = mats;
            }
            var sw = new GameObject("街角の作り込み（前回と今回）").AddComponent<CornerDetailSwitcher>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sw.gameObject, scene);
            sw.rig = Object.FindFirstObjectByType<CameraRig>();
            sw.volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
            sw.originals = prev.ToArray(); sw.details = now.ToArray();
            sw.groundRenderers = grs; sw.groundOriginal = gPrev; sw.groundDetail = gNow;
            sw.views = LookTestSceneBuilder.Views();
            sw.showDetail = false; sw.Apply();   // 保存するのは「前回」の状態
            sw.showDetail = true;                 // 再生を始めたときは「今回」
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"試験用のシーン：前回 {prev.Count}・今回 {now.Count}（{string.Join("、", now.Select(d => d.name).Take(40))}）\n保存：{scenePath}";
        }
    }
}
