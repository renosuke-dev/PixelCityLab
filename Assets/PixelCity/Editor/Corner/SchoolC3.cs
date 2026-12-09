using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊F：学校の作り込み。前回の校舎 School01_C3（9×1.5マスの薄い箱、窓は壁に貼った絵）は残し、別の名前で作る。
    /// - 校舎 School02_C3：モダンな家と同じ作り方（ModernHouseBuilder。箱の組み合わせ、窓のへこみ 8ドット・枠・窓台、階の間の帯、屋上の縁の立ち上がりと手すり、雨どい）。
    ///   教室の棟 9×2.25マス（奥行き 2.25）の2階建て（1階 0.875＝3.5m）。表（南）のまん中に、前へ張り出した昇降口（ひさし・2段の段）。
    ///   屋上：手すり、階段の小屋（1×1マス、高さ 0.75。人が出入りできる扉）、給水の設備（脚の上の水槽）。
    ///   裏（北、運動場の側）のまん中に、運動場へ出る扉。表の左の2つの窓は職員室（ブラインドの窓の絵を、窓のへこみの奥に重ねる）。
    ///   壁の小物（形と絵）：時計、校名の板、掲示板、換気口、消火栓の箱、外の水道（流しと蛇口）。昇降口の扉の絵の奥に、げた箱とすのこ。
    ///   夜：昇降口と職員室の窓だけが光る（子「夜の明かり」。PropGlows の nightOnly で、街灯と同じ時刻に点く）。
    /// - 体育館 Gym01_C3（★倉庫と部室の棟ではなく、体育館を選んだ）：4×3マス、低い壁の上に高い窓の帯、薄い屋根の板、両開きの鉄の扉。
    /// - 校門 SchoolGate02_C3、塀 SchoolWall02_C3（低いコンクリートの塀と、上の金属の柵。2マス）、自転車置き場 BikeShelter02_C3、旗の竿 FlagPole02_C3。
    /// - 運動場の設備：用具の小屋 ToolShed02_C3、水飲み場 Fountain02_C3、鉄棒 Bars02_C3、ゴール Goal02_C3（どれも縁の線を付ける）。
    /// 絵は Codex の原案から（school-wall・school-roof・school-openings・school-details。整形は色を減らさない fit 512色・部品は 256色）。
    /// </summary>
    public static class SchoolC3
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Folder = PixelAssetUtil.ModelFolder + "/School3";
        static string T(string f) => $"{CornerC3.TexSub}/{f}";
        static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");

        public sealed class Mats
        {
            public Material wall, roof, window, staff, entrance, backDoor, trim, concrete, metal, dark, green, white, corrugated, corrRoof, stone, wood, lit, litEntrance, lamp;
            public Material clock, plate, board, vent, faucet, shoes, flag, hydrant, strip, shutter;
            public static Mats Load()
            {
                var m = new Mats
                {
                    wall = CornerBuilder.Lit("M_C3_SchoolWall", T("school_wall_c3.png"), Color.white, 0.1f),
                    roof = CornerBuilder.Lit("M_C3_SchoolRoof", T("school_roof_c3.png"), Color.white, 0.15f),
                    window = CornerBuilder.Lit("M_C3_SchoolWindow2", T("window_school_c3.png"), Color.white, 0.5f),
                    staff = CornerBuilder.Lit("M_C3_SchoolStaffWindow", T("window_school_staff_c3.png"), Color.white, 0.5f),
                    entrance = CornerBuilder.Lit("M_C3_SchoolEntrance", T("door_school_entrance_c3.png"), Color.white, 0.45f),
                    backDoor = CornerBuilder.Lit("M_C3_SchoolBackDoor", T("door_school_back_c3.png"), Color.white, 0.3f),
                    trim = Mat("M_C3_Trim"), concrete = Mat("M_C3_Concrete"), metal = Mat("M_C3_Paint_Gutter"), stone = Mat("M_C3_Stone"), wood = Mat("M_C3_Wood"),
                    corrugated = Mat("M_C3_CorrugatedWall"), corrRoof = Mat("M_C3_CorrugatedRoofDark"),
                    strip = Mat("M_C3_WindowModernStrip"), shutter = Mat("M_C3_DoorShutter"), lamp = Mat("M_LampGlowD"),
                    dark = CornerBuilder.Lit("M_C3_Paint_3A3A3C", T("paint_metal_c3.png"), new Color32(0x3A, 0x3A, 0x3C, 0xFF), 0.25f),
                    green = CornerBuilder.Lit("M_C3_Paint_3E5A48", T("paint_metal_c3.png"), new Color32(0x3E, 0x5A, 0x48, 0xFF), 0.25f),
                    white = CornerBuilder.Lit("M_C3_Paint_E6E6E2", T("paint_metal_c3.png"), new Color32(0xE6, 0xE6, 0xE2, 0xFF), 0.25f),
                    clock = Cut("M_C3_School2Clock", "part_school2_clock_c3.png"), plate = Cut("M_C3_School2Plate", "part_school2_plate_c3.png"),
                    board = Cut("M_C3_School2Board", "part_school2_board_c3.png"), vent = Cut("M_C3_School2Vent", "part_school2_vent_c3.png"),
                    faucet = Cut("M_C3_School2Faucet", "part_school2_faucet_c3.png"), shoes = Cut("M_C3_School2Shoes", "part_school2_shoes_c3.png"),
                    flag = Cut("M_C3_School2Flag", "part_school2_flag_c3.png"), hydrant = Cut("M_C3_School2Hydrant", "part_school2_hydrant_c3.png"),
                };
                if (m.corrRoof == null) m.corrRoof = m.corrugated;
                // 夜の明かり（昇降口と職員室の窓）：同じ絵を、暖かい色で光らせる。点け消しは PropGlows（nightOnly）
                m.lit = Emissive("M_C3_SchoolLitStaff", T("window_school_staff_c3.png"));
                m.litEntrance = Emissive("M_C3_SchoolLitEntrance", T("door_school_entrance_c3.png"));
                return m;
            }
            static Material Cut(string n, string file) => PixelAssetUtil.EnsureCutoutMaterial(n, T(file), 0.25f);
            static Material Emissive(string n, string tex)
            {
                var m = CornerBuilder.Lit(n, tex, new Color(0.55f, 0.5f, 0.42f), 0.3f);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PixelAssetUtil.TextureFolder}/{tex}");
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", new Color(1.5f, 1.05f, 0.55f));
                EditorUtility.SetDirty(m); return m;
            }
        }

        /// <summary>小さな形の集まり（マテリアルごとの submesh）。</summary>
        public sealed class MB
        {
            public readonly PixelMeshBuilder b = new PixelMeshBuilder(24);
            readonly List<Material> mats = new List<Material>(); readonly Dictionary<Material, int> idx = new Dictionary<Material, int>();
            public int S(Material m, bool part = false) { if (idx.TryGetValue(m, out int i)) return i; i = mats.Count; mats.Add(m); idx[m] = i; b.SetUvScale(i, part ? Vector2.one : PixelAssetUtil.UvScaleFor(m)); return i; }
            public void Box(Material m, Vector3 c, Vector3 size) => PropMesh.Box(b, S(m), c, size);
            public void Decal(Material m, Vector3 c, Vector3 right, Vector3 up, Vector3 n) => PropMesh.Decal(b, S(m, true), c, right, up, n);
            public (Mesh mesh, Material[] mats) Save(string path) { var used = b.KeepUsed(mats.ToArray()); return (PixelAssetUtil.SaveMesh(b, path), used); }
        }

        static void EnsureFolder() { if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "School3"); }

        static ModernHouseSpec Spec(string name)
        {
            EnsureFolder();
            string path = $"{Folder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<ModernHouseSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<ModernHouseSpec>(); AssetDatabase.CreateAsset(s, path); }
            s.boxes = new List<ModernBox>(); s.canopies = new List<ModernCanopy>();
            return s;
        }

        static ModernOpening O(ModernOpeningKind k, WallSide w, float c) => new ModernOpening(k, w, c);

        // 校舎の寸法
        public const float W = 9.0f, D = 2.25f, FH = 0.875f, Recess = 8 * Dot;
        public const float EntW = 1.75f, EntD = 0.64f;
        static readonly float[] FrontWin = { 0.55f, 1.55f, 2.55f, 6.45f, 7.45f, 8.45f };
        static readonly float[] FrontWin2 = { 0.55f, 1.55f, 2.55f, 3.55f, 5.45f, 6.45f, 7.45f, 8.45f };

        /// <summary>校舎・体育館・校門ほかの Prefab を作る。</summary>
        public static string BuildPrefabs()
        {
            var log = new List<string>();
            var m = Mats.Load();
            log.Add(School(m));
            log.Add(Gym(m));
            log.Add(Small(m));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void Common(ModernHouseSpec s, Mats m)
        {
            s.renderMaterial = m.wall; s.woodMaterial = m.wall; s.trimMaterial = m.trim; s.roofMaterial = m.roof; s.concreteMaterial = m.concrete;
            s.largeWindowMaterial = m.window; s.stripWindowMaterial = m.strip; s.windowMaterial = m.window; s.doorMaterial = m.backDoor; s.canopyMaterial = m.dark;
            s.detail = true; s.detailMetalMaterial = m.metal; s.detailLightMaterial = m.trim; s.recessDepth = Recess;
        }

        static string School(Mats m)
        {
            var s = Spec("School02_C3");
            Common(s, m);
            var b0 = new ModernBox { bottomCenter = Vector3.zero, size = new Vector3(W, FH, D), band = true };
            foreach (var c in FrontWin) b0.openings.Add(O(ModernOpeningKind.Large, WallSide.Front, c));
            foreach (var c in FrontWin2) b0.openings.Add(O(ModernOpeningKind.Large, WallSide.Back, c));
            b0.openings.Add(O(ModernOpeningKind.Door, WallSide.Back, W * 0.5f)); // 運動場へ出る扉
            b0.openings.Add(O(ModernOpeningKind.Large, WallSide.Left, D * 0.5f)); b0.openings.Add(O(ModernOpeningKind.Large, WallSide.Right, D * 0.5f));
            var b1 = new ModernBox { bottomCenter = new Vector3(0f, FH, 0f), size = new Vector3(W, FH, D), railing = true };
            foreach (var c in FrontWin2) { b1.openings.Add(O(ModernOpeningKind.Large, WallSide.Front, c)); b1.openings.Add(O(ModernOpeningKind.Large, WallSide.Back, c)); }
            b1.openings.Add(O(ModernOpeningKind.Large, WallSide.Left, D * 0.5f)); b1.openings.Add(O(ModernOpeningKind.Large, WallSide.Right, D * 0.5f));
            // 階段の小屋（屋上。人が出入りできる扉）
            var b2 = new ModernBox { bottomCenter = new Vector3(2.9f, 2f * FH, 0.35f), size = new Vector3(1.0f, 0.75f, 1.0f) };
            b2.openings.Add(O(ModernOpeningKind.Door, WallSide.Front, 0.5f));
            // 昇降口（前へ張り出す。奥は教室の棟の中へ 4ドット入れる）
            var b3 = new ModernBox { bottomCenter = new Vector3(0f, 0f, -D * 0.5f - EntD * 0.5f + 4 * Dot), size = new Vector3(EntW, FH, EntD) };
            b3.openings.Add(O(ModernOpeningKind.Sliding, WallSide.Front, EntW * 0.5f));
            s.boxes.AddRange(new[] { b0, b1, b2, b3 });
            s.canopies.Add(new ModernCanopy { box = 3, wall = WallSide.Front, center = EntW * 0.5f, size = new Vector3(EntW + 0.3f, 0.45f, 4 * Dot), height = 0.62f });
            EditorUtility.SetDirty(s);
            ModernHouseBuilder.Build(s);
            // ---- 小物と、窓の絵の重ね（職員室・昇降口） ----
            var g = new MB(); var lit = new MB();
            float zF = -D * 0.5f, zB = D * 0.5f, entZ = -D * 0.5f - EntD + 4 * Dot; // 昇降口の表の面
            float Wx(float c) => -W * 0.5f + c;
            // 職員室（表の左の2つの窓）：へこみの奥の窓の面の、少し手前に重ねる
            foreach (var c in new[] { 0.55f, 1.55f })
            {
                var pc = new Vector3(Wx(c), 16 * Dot + 32 * Dot, zF + Recess - 0.25f * Dot);
                g.Decal(m.staff, pc, Vector3.right * (64 * Dot), Vector3.up * (64 * Dot), Vector3.back);
                lit.Decal(m.lit, pc + Vector3.back * (0.25f * Dot), Vector3.right * (64 * Dot), Vector3.up * (64 * Dot), Vector3.back);
            }
            // 昇降口の扉
            var ec = new Vector3(0f, 32 * Dot, entZ + Recess - 0.25f * Dot);
            g.Decal(m.entrance, ec, Vector3.right * (64 * Dot), Vector3.up * (64 * Dot), Vector3.back);
            lit.Decal(m.litEntrance, ec + Vector3.back * (0.25f * Dot), Vector3.right * (64 * Dot), Vector3.up * (64 * Dot), Vector3.back);
            // 昇降口の前の段（2段）
            g.Box(m.concrete, new Vector3(0f, 4 * Dot, entZ - 0.14f), new Vector3(1.0f, 8 * Dot, 0.28f));
            g.Box(m.concrete, new Vector3(0f, 2 * Dot, entZ - 0.34f), new Vector3(1.2f, 4 * Dot, 0.16f));
            // 時計（2階の表のまん中の上）、校名の板（昇降口のひさしの上）、掲示板、消火栓の箱、換気口
            g.Decal(m.clock, new Vector3(0f, 2f * FH - 0.3f, zF - 0.5f * Dot), Vector3.right * (36 * Dot), Vector3.up * (36 * Dot), Vector3.back);
            g.Decal(m.plate, new Vector3(0f, 0.75f, entZ - 0.5f * Dot), Vector3.right * (56 * Dot), Vector3.up * (16 * Dot), Vector3.back);
            g.Decal(m.board, new Vector3(Wx(3.5f), 0.42f, zF - 0.5f * Dot), Vector3.right * (52 * Dot), Vector3.up * (36 * Dot), Vector3.back);
            g.Decal(m.hydrant, new Vector3(Wx(5.6f), 0.28f, zF - 0.5f * Dot), Vector3.right * (28 * Dot), Vector3.up * (36 * Dot), Vector3.back);
            foreach (var c in new[] { 1.05f, 2.05f, 7.0f, 8.0f }) g.Decal(m.vent, new Vector3(Wx(c), 0.16f, zF - 0.5f * Dot), Vector3.right * (20 * Dot), Vector3.up * (20 * Dot), Vector3.back);
            foreach (var c in new[] { 1.0f, 3.0f, 6.0f, 8.0f }) g.Decal(m.vent, new Vector3(-Wx(c), 0.16f, zB + 0.5f * Dot), Vector3.left * (20 * Dot), Vector3.up * (20 * Dot), Vector3.forward);
            // 外の水道（裏、運動場の側）：流しと、壁の蛇口の絵
            foreach (float x in new[] { -2.6f, 2.6f })
            {
                g.Box(m.concrete, new Vector3(x, 0.13f, zB + 0.12f), new Vector3(0.7f, 0.26f, 0.22f));
                g.Box(m.metal, new Vector3(x, 0.265f, zB + 0.12f), new Vector3(0.66f, 2 * Dot, 0.18f));
                g.Decal(m.faucet, new Vector3(x, 0.36f, zB + 0.5f * Dot), Vector3.left * (52 * Dot), Vector3.up * (32 * Dot), Vector3.forward);
            }
            // 給水の設備（屋上。脚の上の水槽）
            float ty = 2f * FH + 0.07f; var tc = new Vector3(-2.6f, ty, 0.2f);
            foreach (var (dx, dz) in new[] { (-0.3f, -0.25f), (0.3f, -0.25f), (-0.3f, 0.25f), (0.3f, 0.25f) }) g.Box(m.metal, tc + new Vector3(dx, 0.2f, dz), new Vector3(3 * Dot, 0.4f, 3 * Dot));
            g.Box(m.metal, tc + new Vector3(0f, 0.4f, 0f), new Vector3(0.7f, 2 * Dot, 0.58f));
            g.Box(m.white, tc + new Vector3(0f, 0.62f, 0f), new Vector3(0.66f, 0.42f, 0.54f));
            g.Box(m.metal, tc + new Vector3(0f, 0.84f, 0f), new Vector3(0.7f, 2 * Dot, 0.58f));
            g.Box(m.metal, tc + new Vector3(0.36f, 0.3f, 0f), new Vector3(2 * Dot, 0.6f, 2 * Dot)); // 管
            var (mesh, mats) = g.Save($"{Folder}/School02_C3_Parts_Mesh.asset");
            var (lmesh, lmats) = lit.Save($"{Folder}/School02_C3_Lit_Mesh.asset");
            AddChildren("School02_C3", ("学校の小物", mesh, mats, true), ("夜の明かり", lmesh, lmats, false));
            string e = CornerC3.Edges("School02_C3");
            return $"校舎 School02_C3：{W}×{D}マス（昇降口 {EntW}×{EntD} 張り出し）、2階＋屋上の階段の小屋、{e}";
        }

        static string Gym(Mats m)
        {
            var s = Spec("Gym01_C3");
            Common(s, m);
            s.renderMaterial = m.concrete; s.woodMaterial = m.concrete; s.roofMaterial = m.corrRoof;
            var b0 = new ModernBox { bottomCenter = Vector3.zero, size = new Vector3(4.0f, 0.9f, 3.0f), band = true };
            b0.openings.Add(O(ModernOpeningKind.Door, WallSide.Front, 1.75f)); b0.openings.Add(O(ModernOpeningKind.Door, WallSide.Front, 2.25f));
            b0.openings.Add(O(ModernOpeningKind.Door, WallSide.Left, 1.5f)); // 渡り廊下の側
            var b1 = new ModernBox { bottomCenter = new Vector3(0f, 0.9f, 0f), size = new Vector3(4.0f, 0.62f, 3.0f), slabRoof = true };
            foreach (var c in new[] { 0.65f, 2.0f, 3.35f }) { b1.openings.Add(O(ModernOpeningKind.Strip, WallSide.Front, c)); b1.openings.Add(O(ModernOpeningKind.Strip, WallSide.Back, c)); }
            foreach (var c in new[] { 0.75f, 2.25f }) { b1.openings.Add(O(ModernOpeningKind.Strip, WallSide.Left, c)); b1.openings.Add(O(ModernOpeningKind.Strip, WallSide.Right, c)); }
            s.boxes.AddRange(new[] { b0, b1 });
            s.canopies.Add(new ModernCanopy { box = 0, wall = WallSide.Front, center = 2.0f, size = new Vector3(1.3f, 0.3f, 4 * Dot), height = 0.56f });
            EditorUtility.SetDirty(s);
            ModernHouseBuilder.Build(s);
            var g = new MB();
            foreach (var x in new[] { -1.2f, 1.2f }) g.Decal(m.vent, new Vector3(x, 0.16f, -1.5f - 0.5f * Dot), Vector3.right * (20 * Dot), Vector3.up * (20 * Dot), Vector3.back);
            g.Decal(m.board, new Vector3(-1.0f, 0.42f, -1.5f - 0.5f * Dot), Vector3.right * (52 * Dot), Vector3.up * (36 * Dot), Vector3.back);
            var (mesh, mats) = g.Save($"{Folder}/Gym01_C3_Parts_Mesh.asset");
            AddChildren("Gym01_C3", ("小物", mesh, mats, true));
            return "体育館 Gym01_C3：4×3マス、" + CornerC3.Edges("Gym01_C3");
        }

        /// <summary>Prefab の根の下に、メッシュの子を足す（同じ名前の子は置き換える）。</summary>
        static void AddChildren(string name, params (string child, Mesh mesh, Material[] mats, bool shadows)[] parts)
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var (child, mesh, mats, shadows) in parts)
                {
                    var t = root.transform.Find(child); GameObject go;
                    if (t != null) go = t.gameObject; else { go = new GameObject(child); go.transform.SetParent(root.transform, false); }
                    var mf = go.GetComponent<MeshFilter>(); if (mf == null) mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
                    var mr = go.GetComponent<MeshRenderer>(); if (mr == null) mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
                    mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string Save(string name, MB g)
        {
            var (mesh, mats) = g.Save($"{Folder}/{name}_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            return CornerC3.Edges(name);
        }

        /// <summary>校門・塀・自転車置き場・旗の竿と、運動場の設備（前＝−Z が表）。</summary>
        static string Small(Mats m)
        {
            var log = new List<string>();
            // 校門：コンクリートの門柱2本（笠石）、校名の板、引き戸の門扉（金属の縦の棒）とレール。門の幅 1.6
            {
                var g = new MB();
                foreach (float x in new[] { -0.92f, 0.92f })
                {
                    g.Box(m.concrete, new Vector3(x, 0.34f, 0f), new Vector3(0.22f, 0.68f, 0.22f));
                    g.Box(m.stone, new Vector3(x, 0.7f, 0f), new Vector3(0.26f, 0.05f, 0.26f));
                }
                g.Decal(m.plate, new Vector3(-0.92f, 0.46f, -0.11f - 0.5f * Dot), Vector3.right * (24 * Dot), Vector3.up * (56 * Dot), Vector3.back); // 縦に貼る（門柱の名前の板）
                g.Box(m.metal, new Vector3(1.4f, 0.2f, 0.1f), new Vector3(0.9f, 2 * Dot, 2 * Dot)); // 開けた門扉の上の棒
                g.Box(m.metal, new Vector3(1.4f, 0.02f, 0.1f), new Vector3(0.9f, 2 * Dot, 2 * Dot));
                for (float x = 1.0f; x <= 1.81f; x += 0.1f) g.Box(m.metal, new Vector3(x, 0.11f, 0.1f), new Vector3(Dot, 0.18f, Dot));
                g.Box(m.metal, new Vector3(0f, 0.004f, 0.1f), new Vector3(2.6f, Dot, 2 * Dot)); // レール
                log.Add("校門 " + Save("SchoolGate02_C3", g));
            }
            // 塀（2マス）：低いコンクリートの塀（高さ 0.22）と、上の金属の柵（0.25）
            {
                var g = new MB();
                g.Box(m.concrete, new Vector3(0f, 0.11f, 0f), new Vector3(2.0f, 0.22f, 0.1f));
                g.Box(m.stone, new Vector3(0f, 0.225f, 0f), new Vector3(2.02f, 2 * Dot, 0.12f));
                for (float x = -0.95f; x <= 0.96f; x += 0.125f) g.Box(m.green, new Vector3(x, 0.36f, 0f), new Vector3(2 * Dot, 0.26f, 2 * Dot));
                g.Box(m.green, new Vector3(0f, 0.48f, 0f), new Vector3(2.0f, 2 * Dot, 2 * Dot));
                log.Add("塀 " + Save("SchoolWall02_C3", g));
            }
            // 自転車置き場（2.4×0.8）：柱、波板の屋根、自転車の止め具、自転車（簡単な形）5台
            {
                var g = new MB();
                foreach (float x in new[] { -1.15f, 0f, 1.15f }) g.Box(m.metal, new Vector3(x, 0.3f, 0.32f), new Vector3(3 * Dot, 0.6f, 3 * Dot));
                g.Box(m.corrRoof, new Vector3(0f, 0.62f, 0.1f), new Vector3(2.5f, 3 * Dot, 0.9f));
                g.Box(m.metal, new Vector3(0f, 0.08f, 0.15f), new Vector3(2.3f, 2 * Dot, 2 * Dot));
                var cols = new[] { m.green, m.dark, m.white, m.metal, m.green };
                for (int i = 0; i < 5; i++)
                {
                    float x = -0.9f + i * 0.45f;
                    foreach (float z in new[] { -0.17f, 0.17f }) g.Box(m.dark, new Vector3(x, 0.09f, z), new Vector3(Dot * 2, 0.17f, 0.17f)); // 車輪
                    g.Box(cols[i], new Vector3(x, 0.17f, 0f), new Vector3(2 * Dot, 2 * Dot, 0.32f)); // 枠
                    g.Box(cols[i], new Vector3(x, 0.2f, 0.12f), new Vector3(2 * Dot, 0.1f, 2 * Dot));
                    g.Box(m.dark, new Vector3(x, 0.26f, 0.1f), new Vector3(4 * Dot, 2 * Dot, 0.06f)); // サドル
                    g.Box(m.metal, new Vector3(x, 0.27f, -0.14f), new Vector3(0.12f, 2 * Dot, 2 * Dot)); // ハンドル
                }
                log.Add("自転車置き場 " + Save("BikeShelter02_C3", g));
            }
            // 旗の竿（高さ 1.4）と校旗
            {
                var g = new MB();
                g.Box(m.concrete, new Vector3(0f, 0.03f, 0f), new Vector3(0.16f, 0.06f, 0.16f));
                g.Box(m.metal, new Vector3(0f, 0.7f, 0f), new Vector3(3 * Dot, 1.4f, 3 * Dot));
                g.Box(m.white, new Vector3(0f, 1.41f, 0f), new Vector3(5 * Dot, 5 * Dot, 5 * Dot));
                g.Decal(m.flag, new Vector3(0.18f, 1.24f, 0f), Vector3.right * (40 * Dot), Vector3.up * (28 * Dot), Vector3.back);
                g.Decal(m.flag, new Vector3(0.18f, 1.24f, 0f), Vector3.left * (40 * Dot), Vector3.up * (28 * Dot), Vector3.forward);
                log.Add("旗の竿 " + Save("FlagPole02_C3", g));
            }
            // 用具の小屋（1.3×0.9）：波板の壁、屋根、巻き上げシャッター、扉、換気口
            {
                var g = new MB();
                g.Box(m.concrete, new Vector3(0f, 0.02f, 0f), new Vector3(1.34f, 0.04f, 0.94f));
                g.Box(m.corrugated, new Vector3(0f, 0.34f, 0f), new Vector3(1.3f, 0.6f, 0.9f));
                g.Box(m.corrRoof, new Vector3(0f, 0.66f, 0.04f), new Vector3(1.42f, 3 * Dot, 1.06f));
                g.Decal(m.shutter, new Vector3(-0.2f, 0.3f, -0.45f - 0.5f * Dot), Vector3.right * 0.66f, Vector3.up * 0.5f, Vector3.back);
                g.Decal(m.backDoor, new Vector3(0.42f, 0.29f, -0.45f - 0.5f * Dot), Vector3.right * (32 * Dot), Vector3.up * (64 * Dot), Vector3.back);
                g.Decal(m.vent, new Vector3(0.65f + 0.5f * Dot, 0.5f, 0f), Vector3.forward * (20 * Dot), Vector3.up * (20 * Dot), Vector3.right);
                g.Box(m.metal, new Vector3(0.6f, 0.36f, 0.45f + 2 * Dot), new Vector3(2 * Dot, 0.6f, 2 * Dot)); // 雨どい
                log.Add("用具の小屋 " + Save("ToolShed02_C3", g));
            }
            // 水飲み場（0.9×0.3）：コンクリートの台、ステンレスの流し、蛇口4つ
            {
                var g = new MB();
                g.Box(m.concrete, new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.24f, 0.3f));
                g.Box(m.stone, new Vector3(0f, 0.245f, 0f), new Vector3(0.92f, 2 * Dot, 0.32f));
                g.Box(m.metal, new Vector3(0f, 0.25f, -0.02f), new Vector3(0.8f, Dot, 0.18f));
                g.Box(m.concrete, new Vector3(0f, 0.32f, 0.12f), new Vector3(0.9f, 0.16f, 0.06f));
                for (int i = 0; i < 4; i++) { float x = -0.3f + i * 0.2f; g.Box(m.metal, new Vector3(x, 0.33f, 0.07f), new Vector3(2 * Dot, 2 * Dot, 0.05f)); g.Box(m.metal, new Vector3(x, 0.31f, 0.045f), new Vector3(2 * Dot, 3 * Dot, 2 * Dot)); }
                log.Add("水飲み場 " + Save("Fountain02_C3", g));
            }
            // 鉄棒（高さの違う3つ。柱4本）
            {
                var g = new MB();
                for (int i = 0; i < 4; i++) { float x = -0.6f + i * 0.4f; float h = 0.42f + i * 0.04f; g.Box(m.green, new Vector3(x, h * 0.5f, 0f), new Vector3(3 * Dot, h, 3 * Dot)); g.Box(m.concrete, new Vector3(x, 0.01f, 0f), new Vector3(0.08f, 0.02f, 0.08f)); }
                for (int i = 0; i < 3; i++) g.Box(m.metal, new Vector3(-0.4f + i * 0.4f, 0.36f + i * 0.05f, 0f), new Vector3(0.4f, 2 * Dot, 2 * Dot));
                log.Add("鉄棒 " + Save("Bars02_C3", g));
            }
            // サッカーのゴール（幅 0.95、高さ 0.3、奥行き 0.3）：白い枠、斜めの支え、網（細い棒の格子）
            {
                var g = new MB();
                foreach (float x in new[] { -0.475f, 0.475f }) { g.Box(m.white, new Vector3(x, 0.15f, 0f), new Vector3(3 * Dot, 0.3f, 3 * Dot)); g.Box(m.white, new Vector3(x, 0.15f, 0.15f), new Vector3(2 * Dot, 2 * Dot, 0.3f)); g.Box(m.white, new Vector3(x, 0.01f, 0.15f), new Vector3(2 * Dot, 2 * Dot, 0.3f)); }
                g.Box(m.white, new Vector3(0f, 0.3f, 0f), new Vector3(0.95f, 3 * Dot, 3 * Dot));
                g.Box(m.white, new Vector3(0f, 0.01f, 0.3f), new Vector3(0.95f, 2 * Dot, 2 * Dot));
                for (float x = -0.45f; x <= 0.46f; x += 0.075f) g.Box(m.metal, new Vector3(x, 0.15f, 0.3f), new Vector3(Dot, 0.3f, Dot));
                for (float y = 0.05f; y < 0.3f; y += 0.075f) g.Box(m.metal, new Vector3(0f, y, 0.3f), new Vector3(0.95f, Dot, Dot));
                for (float z = 0.05f; z < 0.3f; z += 0.075f) foreach (float x in new[] { -0.475f, 0.475f }) g.Box(m.metal, new Vector3(x, 0.15f, z), new Vector3(Dot, 0.3f, Dot));
                log.Add("ゴール " + Save("Goal02_C3", g));
            }
            return string.Join("、", log);
        }
    }
}
