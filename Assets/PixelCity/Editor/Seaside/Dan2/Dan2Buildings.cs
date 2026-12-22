using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段2）：新しい建物と設備のプレハブを作る（C# の生成。設定値＋コード）。
    /// - 住宅・森の小屋・農具小屋・料金所・トイレ・用具庫・灯台の付属の建物：今の住宅と同じ作り（HouseSpec → HouseBuilder → 雨どい・小物・縁の線。街角の C3 の水準）に、
    ///   ポーチ・下屋・縁側・薪置き場・ひさし などを、子の形（「付属（段2）」）として足す。
    /// - 商店・集会所：今の店と同じ作り（CafeSpec → CafeBuilder → 小物・縁の線）。
    /// - 灯台の塔・設備（遮断機・看板・時計・旗竿 など）：Dan2Kit で形を組む。
    /// 絵は Codex の原案から（Art/Textures/Seaside2/。SourceArt/テクスチャ原案/*-sea2-codex-20261211.png、レシピ Pipeline/recipes/sea2_*.json）。
    /// メニュー「PixelCity > 海辺の町（段2） > 建物と設備のプレハブを作る」。
    /// </summary>
    public static class Dan2Buildings
    {
        public const string TexSub = "Seaside2";
        public const string Folder = PixelAssetUtil.ModelFolder + "/Seaside2";
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        // ---- 材質 ----
        static string T(string f) => $"{TexSub}/{f}.png";
        public static Material L(string n, string tex, float sm = 0.08f, Color? c = null) => CornerBuilder.Lit("M_Sea2_" + n, T(tex), c ?? Color.white, sm);
        public static Material Cut(string n, string tex, float sm = 0.1f) => PixelAssetUtil.EnsureCutoutMaterial("M_Sea2_" + n, T(tex), sm);

        public sealed class M
        {
            public CornerC3.Mats c3;
            public Material sidingCream, sidingGreen, sidingWood, roofShingle, roofTile, stone, window, door, porch;
            public Material track, trackLine, turf, sand, concrete, seats, mat, shedWall, metal;
            public Material shopWindow, awning, produceVeg, produceFruit, produceBasket, hallWall, notice, shopSign, hallRoof;
            public Material lhWall, lhRed, lhGlass, lhRail, lhDome, lhWindow, lhDoor, lhStone, lhAnnexRoof;
            public Material log, oldBoard, booth, mapSign, firewood, barnDoor, tools, crops, tomato;
            public Material white, black, dark, red, yellow, wood, lampGlow, halo, glass;
        }

        public static M Mats()
        {
            var c3 = CornerC3.Materials();
            var m = new M { c3 = c3 };
            m.sidingCream = L("SidingCream", "sea2_siding_cream"); m.sidingGreen = L("SidingGreen", "sea2_siding_green"); m.sidingWood = L("SidingWood", "sea2_siding_wood");
            m.roofShingle = L("RoofShingle", "sea2_roof_shingle", 0.05f); m.roofTile = L("RoofTile", "sea2_roof_tile", 0.12f); m.stone = L("Stone", "sea2_stone");
            m.window = L("WindowWood", "sea2_window", 0.4f); m.door = L("DoorWood", "sea2_door", 0.12f); m.porch = L("Porch", "sea2_porch");
            m.track = L("Track", "sea2_track", 0.05f); m.trackLine = L("TrackLine", "sea2_trackline", 0.05f); m.turf = L("Turf", "sea2_turf", 0.04f); m.sand = L("Sand", "sea2_sand", 0.02f);
            m.concrete = L("Concrete", "sea2_concrete"); m.seats = L("Seats", "sea2_seats", 0.3f); m.mat = L("Mat", "sea2_mat", 0.25f); m.shedWall = L("StadiumWall", "sea2_stadium_wall"); m.metal = L("Metal", "sea2_metal", 0.3f);
            m.shopWindow = L("ShopWindow", "sea2_shopwindow", 0.45f); m.awning = L("Awning", "sea2_awning"); m.produceVeg = L("ProduceVeg", "sea2_produce_veg"); m.produceFruit = L("ProduceFruit", "sea2_produce_fruit");
            m.produceBasket = L("ProduceBasket", "sea2_produce_basket"); m.hallWall = L("HallWall", "sea2_hall_wall"); m.notice = Cut("Notice", "sea2_notice"); m.shopSign = L("ShopSign", "sea2_shopsign", 0.2f); m.hallRoof = L("HallRoof", "sea2_hall_roof", 0.3f);
            m.lhWall = L("LhWall", "sea2_lh_wall"); m.lhRed = L("LhRed", "sea2_lh_red"); m.lhGlass = L("LhGlass", "sea2_lh_glass", 0.6f); m.lhRail = Cut("LhRail", "sea2_lh_rail"); m.lhDome = L("LhDome", "sea2_lh_dome", 0.3f);
            m.lhWindow = Cut("LhWindow", "sea2_lh_window", 0.4f); m.lhDoor = Cut("LhDoor", "sea2_lh_door", 0.2f); m.lhStone = L("LhStone", "sea2_lh_stone"); m.lhAnnexRoof = L("LhAnnexRoof", "sea2_lh_annexroof", 0.12f);
            m.log = L("Log", "sea2_log"); m.oldBoard = L("OldBoard", "sea2_oldboard"); m.booth = L("Booth", "sea2_booth"); m.mapSign = Cut("MapSign", "sea2_mapsign", 0.15f); m.firewood = L("Firewood", "sea2_firewood");
            m.barnDoor = L("BarnDoor", "sea2_barndoor"); m.tools = Cut("Tools", "sea2_tools"); m.crops = Cut("Crops", "sea2_crops"); m.tomato = Cut("Tomato", "sea2_tomato");
            m.white = c3.Paint(new Color32(0xE6, 0xE4, 0xDC, 0xFF)); m.black = c3.Paint(new Color32(0x2A, 0x2C, 0x2E, 0xFF)); m.dark = c3.Paint(new Color32(0x3E, 0x5A, 0x48, 0xFF));
            m.red = c3.Paint(new Color32(0xB0, 0x3A, 0x32, 0xFF)); m.yellow = c3.Paint(new Color32(0xD8, 0xB0, 0x40, 0xFF)); m.wood = c3.wood;
            m.lampGlow = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat") ?? AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlow.mat");
            m.halo = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/LookTest/M_LampHalo_C3.mat");
            m.glass = c3.window;
            return m;
        }

        // ---- 住宅の作り（HouseSpec） ----
        static HouseSpec Spec(string name, string from = "House01_C3_RedBrown_Wood")
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Seaside2");
            var src = AssetDatabase.LoadAssetAtPath<HouseSpec>($"{DetailC3.Folder}/{from}_Spec.asset");
            string path = $"{Folder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<HouseSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<HouseSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec"; s.wing = false; s.wingOpenings = new List<OpeningSpec>();
            return s;
        }

        static OpeningSpec Op(OpeningKind k, WallSide w, int f, float c) => new OpeningSpec(k, w, f, c);
        static float Mx(bool mirror, float width, float c) => mirror ? width - c : c; // 外から見た左からの位置を、左右反転

        /// <summary>HouseSpec から作り、雨どい・小物・付属（extras）・縁の線を足す。</summary>
        static string BuildHouse(M m, HouseSpec s, string name, System.Action<Dan2Kit> extras = null, Material[] extraMats = null, int[] extraSprites = null, bool parts = true)
        {
            EditorUtility.SetDirty(s);
            HouseBuilder.Build(s, name, Folder);
            CornerC3.Gutters(s, name, m.c3);
            int n = parts ? CornerC3.HouseParts(s, name, m.c3) : 0;
            if (extras != null)
            {
                var k = new Dan2Kit(extraMats); if (extraSprites != null) k.Sprite(extraSprites);
                extras(k);
                var root = PrefabUtility.LoadPrefabContents($"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
                try { k.AddChildTo(root, "付属（段2）", $"{Folder}/{name}_Extras_Mesh.asset"); PrefabUtility.SaveAsPrefabAsset(root, $"{PixelAssetUtil.PrefabFolder}/{name}.prefab"); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            CornerC3.Edges(name);
            return $"{name}：小物 {n}";
        }

        // ================= C. 東岸の木造の住宅（2種類 × 色 × 左右の反転） =================
        public static readonly (string name, bool farm, string wall, string roof, bool mirror)[] WoodHouses =
        {
            ("Sea2_Cottage_Cream", false, "cream", "shingle", false), ("Sea2_Cottage_Green_M", false, "green", "tile", true),
            ("Sea2_Farmhouse_Wood", true, "wood", "tile", false), ("Sea2_Farmhouse_Cream_M", true, "cream", "shingle", true),
            ("Sea2_Cottage_Green", false, "green", "shingle", false), ("Sea2_Cottage_Cream_M", false, "cream", "tile", true),
            ("Sea2_Farmhouse_Cream", true, "cream", "tile", false), ("Sea2_Farmhouse_Wood_M", true, "wood", "shingle", true),
        };

        static string WoodHouse(M m, string name, bool farm, string wall, string roof, bool mirror)
        {
            var s = Spec(name);
            s.wallMaterial = wall == "cream" ? m.sidingCream : wall == "green" ? m.sidingGreen : m.sidingWood;
            s.roofMaterial = roof == "tile" ? m.roofTile : m.roofShingle; s.stoneMaterial = m.stone; s.windowMaterial = m.window; s.doorMaterial = m.door;
            s.trimMaterial = m.c3.trim; s.chimneyMaterial = m.stone; s.chimney = true;
            float W, D;
            if (!farm)
            {
                // コテージ：平屋に屋根裏（急な屋根）。前に屋根つきのポーチ
                W = s.width = 2.25f; D = s.depth = 1.75f; s.floors = 1; s.floorHeight = 0.75f; s.roofRise = 0.875f; s.foundationHeight = 0.125f;
                s.chimneyPosition = new Vector2(mirror ? -0.625f : 0.625f, 0.25f); s.chimneyAboveRidge = 0.1875f;
                s.openings = new List<OpeningSpec>
                {
                    Op(OpeningKind.Door, WallSide.Front, 0, Mx(mirror, W, 1.0f)), Op(OpeningKind.Window, WallSide.Front, 0, Mx(mirror, W, 0.375f)), Op(OpeningKind.Window, WallSide.Front, 0, Mx(mirror, W, 1.75f)),
                    Op(OpeningKind.Window, WallSide.Right, 0, 0.875f), Op(OpeningKind.Window, WallSide.Left, 0, 0.875f),
                    Op(OpeningKind.Window, WallSide.Back, 0, 0.625f), Op(OpeningKind.Window, WallSide.Back, 0, 1.625f), Op(OpeningKind.Door, WallSide.Back, 0, Mx(mirror, W, 1.25f)),
                };
                float px = (mirror ? -1 : 1) * (1.0f - W * 0.5f); // ポーチの中心（ドアの前）
                float pz0 = -D * 0.5f, pd = 0.5f, ph = s.foundationHeight, top = s.WallTop;
                return BuildHouse(m, s, name, k =>
                {
                    float x0 = px - 0.6875f, x1 = px + 0.6875f;
                    k.Box(0, new Vector3(x0, 0, pz0 - pd), new Vector3(x1, ph, pz0 - 0.01f));                                    // 床
                    k.Box(1, new Vector3(x0, 0, pz0 - pd), new Vector3(x1, ph - 0.03125f, pz0 - pd + 0.0625f), BoxFaces.Front);     // 床下の石の帯
                    foreach (float x in new[] { x0 + 0.03125f, px - 0.15625f, px + 0.15625f, x1 - 0.03125f })
                        k.Box(2, new Vector3(x - 0.03125f, ph, pz0 - pd + 0.0078f), new Vector3(x + 0.03125f, top - 0.125f, pz0 - pd + 0.0703f)); // 柱
                    // 手すり（段の所はあける）
                    foreach (var (a, c) in new[] { (x0 + 0.03125f, px - 0.15625f), (px + 0.15625f, x1 - 0.03125f) })
                    {
                        k.Box(2, new Vector3(a, ph + 0.23f, pz0 - pd + 0.02f), new Vector3(c, ph + 0.27f, pz0 - pd + 0.06f));
                        k.Box(2, new Vector3(a, ph + 0.06f, pz0 - pd + 0.025f), new Vector3(c, ph + 0.085f, pz0 - pd + 0.055f));
                        for (float x = a + 0.07f; x < c - 0.03f; x += 0.0625f) k.Box(2, new Vector3(x - 0.0098f, ph + 0.085f, pz0 - pd + 0.03f), new Vector3(x + 0.0098f, ph + 0.23f, pz0 - pd + 0.05f));
                    }
                    // 横の手すり
                    foreach (float x in new[] { x0 + 0.03125f, x1 - 0.03125f }) k.Box(2, new Vector3(x - 0.02f, ph + 0.23f, pz0 - pd + 0.06f), new Vector3(x + 0.02f, ph + 0.27f, pz0));
                    // 段（2段）
                    k.Box(1, new Vector3(px - 0.15625f, 0, pz0 - pd - 0.25f), new Vector3(px + 0.15625f, ph * 0.5f, pz0 - pd));
                    k.Box(1, new Vector3(px - 0.15625f, 0, pz0 - pd - 0.125f), new Vector3(px + 0.15625f, ph, pz0 - pd));
                    // ポーチの屋根（片流れ）
                    k.Shed(3, 4, x0 - 0.0625f, x1 + 0.0625f, pz0, pz0 - pd - 0.09375f, top - 0.03125f, top - 0.21875f);
                }, new[] { m.porch, m.stone, m.c3.trim, s.roofMaterial, m.c3.trim });
            }
            // 農家の家：2階建て、大きな屋根、横に下屋（物置）、前に縁側
            W = s.width = 2.25f; D = s.depth = 2.0f; s.floors = 2; // ★東岸の区画に合わせて 9m（10m だと下屋が道の帯にかかった） s.floorHeight = 0.75f; s.roofRise = 0.9375f; s.foundationHeight = 0.125f; s.eaveOverhang = 0.25f; s.vergeOverhang = 0.21875f;
            s.chimneyPosition = new Vector2(mirror ? 0.75f : -0.75f, 0.375f); s.chimneyAboveRidge = 0.1875f;
            s.openings = new List<OpeningSpec>
            {
                Op(OpeningKind.Door, WallSide.Front, 0, Mx(mirror, W, 1.5f)), Op(OpeningKind.Window, WallSide.Front, 0, Mx(mirror, W, 0.4375f)), Op(OpeningKind.Window, WallSide.Front, 0, Mx(mirror, W, 0.9375f)), Op(OpeningKind.Window, WallSide.Front, 0, Mx(mirror, W, 1.9375f)),
                Op(OpeningKind.Window, WallSide.Front, 1, Mx(mirror, W, 0.4375f)), Op(OpeningKind.Window, WallSide.Front, 1, Mx(mirror, W, 1.125f)), Op(OpeningKind.Window, WallSide.Front, 1, Mx(mirror, W, 1.8125f)),
                Op(OpeningKind.Window, mirror ? WallSide.Right : WallSide.Left, 0, 1.0f), Op(OpeningKind.Window, mirror ? WallSide.Right : WallSide.Left, 1, 1.0f), Op(OpeningKind.Window, mirror ? WallSide.Left : WallSide.Right, 1, 1.0f),
                Op(OpeningKind.Window, WallSide.Back, 0, 0.625f), Op(OpeningKind.Window, WallSide.Back, 1, 0.625f), Op(OpeningKind.Window, WallSide.Back, 1, 1.625f), Op(OpeningKind.Door, WallSide.Back, 0, Mx(mirror, W, 1.625f)),
            };
            float side = mirror ? -1f : 1f; float hw = W * 0.5f, hd = D * 0.5f;
            return BuildHouse(m, s, name, k =>
            {
                // 下屋（物置）：本体の横（下屋のほうの妻の外）。壁・片流れの屋根・板の扉
                float lx0 = hw + 0.005f, lx1 = hw + 0.625f, lz0 = -0.75f, lz1 = 0.75f, lh = 0.625f;
                k.b.SetTransform(side > 0 ? (Matrix4x4?)null : Matrix4x4.Scale(new Vector3(-1, 1, 1)));
                k.Box(5, new Vector3(lx0, 0, lz0 - 0.03f), new Vector3(lx1 + 0.03f, 0.0625f, lz1 + 0.03f), BoxFaces.Sides | BoxFaces.Top); // 基礎
                k.Box(0, new Vector3(lx0, 0.0625f, lz0), new Vector3(lx1, lh, lz1), BoxFaces.Front | BoxFaces.Back | BoxFaces.Right);
                // 下屋の前と後ろの、屋根の下の三角の壁（本体の壁の側が高い）
                float yRoofIn = s.WallTop - 0.5f + 0.03f, yRoofOut = lh - 0.06f, run = (lx1 - hw) + 0.125f + 0.01f;
                float RoofAt(float x) => Mathf.Lerp(yRoofIn, yRoofOut, (x - (hw - 0.01f)) / run);
                foreach (float z in new[] { lz0, lz1 })
                    k.b.AddTriangle(0, new Vector3(lx0, lh, z), new Vector3(lx0, RoofAt(lx0), z), new Vector3(lx1, Mathf.Max(lh, RoofAt(lx1)), z), new Vector2(lz0, lh), new Vector2(lz0, RoofAt(lx0)), new Vector2(lz0 + (lx1 - lx0), lh), z == lz0 ? Vector3.back : Vector3.forward);
                k.Panel(6, new Vector3((lx0 + lx1) * 0.5f, 0.0625f + 0.21875f, lz0 - 0.004f), new Vector3(0.21875f, 0, 0), new Vector3(0, 0.21875f, 0), Vector3.back);
                k.b.SetTransform((side > 0 ? Matrix4x4.identity : Matrix4x4.Scale(new Vector3(-1, 1, 1))) * Matrix4x4.TRS(new Vector3(hw, 0, 0), Quaternion.Euler(0, 90, 0), Vector3.one));
                // 片流れ：回した座標で、z＝本体の壁から外へ（0 → lx1−hw）、x＝奥行きの向き
                k.Shed(1, 2, -lz1 - 0.125f, -lz0 + 0.125f, -0.01f, (lx1 - hw) + 0.125f, s.WallTop - 0.5f + 0.03f, lh - 0.06f);
                k.b.SetTransform(side > 0 ? (Matrix4x4?)null : Matrix4x4.Scale(new Vector3(-1, 1, 1)));
                // 縁側（表の、ドアと反対の側）：板の床と、束
                float ex0 = -hw + 0.125f, ex1 = 0.1875f, ez0 = -hd - 0.3125f, ez1 = -hd - 0.01f;
                k.Box(3, new Vector3(ex0, 0.1875f, ez0), new Vector3(ex1, 0.21875f, ez1));
                for (float x = ex0 + 0.0625f; x < ex1; x += 0.5f) k.Box(4, new Vector3(x - 0.02f, 0, ez0 + 0.03f), new Vector3(x + 0.02f, 0.1875f, ez0 + 0.07f));
                k.Box(5, new Vector3((ex0 + ex1) * 0.5f - 0.125f, 0, ez0 - 0.125f), new Vector3((ex0 + ex1) * 0.5f + 0.125f, 0.09375f, ez0)); // 沓脱ぎ石
                k.b.SetTransform(null);
            }, new[] { s.wallMaterial, s.roofMaterial, m.c3.trim, m.porch, m.c3.trim, m.stone, m.barnDoor }, new[] { 6 });
        }

        // ================= E. 森の小屋・料金所・トイレ、F. 農具小屋、B. 用具庫、G. 灯台の付属 =================
        static string Cabin(M m)
        {
            string name = "Sea2_Cabin"; var s = Spec(name);
            s.wallMaterial = m.log; s.roofMaterial = m.roofShingle; s.stoneMaterial = m.stone; s.windowMaterial = m.window; s.doorMaterial = m.door; s.trimMaterial = m.c3.trim; s.chimneyMaterial = m.stone; s.chimney = true;
            float W = s.width = 1.75f, D = s.depth = 1.25f; s.floors = 1; s.floorHeight = 0.75f; s.roofRise = 0.6875f; s.foundationHeight = 0.125f; s.eaveOverhang = 0.3125f; s.vergeOverhang = 0.25f;
            s.chimneyPosition = new Vector2(-0.5f, 0.25f); s.chimneyAboveRidge = 0.1875f;
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Door, WallSide.Front, 0, 0.875f), Op(OpeningKind.Window, WallSide.Front, 0, 0.3125f), Op(OpeningKind.Window, WallSide.Front, 0, 1.4375f), Op(OpeningKind.Window, WallSide.Left, 0, 0.625f), Op(OpeningKind.Window, WallSide.Back, 0, 0.875f) };
            return BuildHouse(m, s, name, k =>
            {
                // 軒の下の薪置き場（右の妻の外）
                float x0 = W * 0.5f + 0.01f, x1 = W * 0.5f + 0.25f;
                k.Box(0, new Vector3(x0, 0.03f, -0.5f), new Vector3(x1, 0.5f, 0.5f), BoxFaces.Right | BoxFaces.Front | BoxFaces.Back | BoxFaces.Top);
                k.Box(1, new Vector3(x0, 0, -0.53f), new Vector3(x1 + 0.02f, 0.03f, 0.53f), BoxFaces.Sides | BoxFaces.Top);

            }, new[] { m.firewood, m.wood, m.roofShingle, m.c3.trim }, null);
        }

        static string FarmShed(M m)
        {
            string name = "Sea2_FarmShed"; var s = Spec(name);
            s.wallMaterial = m.oldBoard; s.roofMaterial = m.roofShingle; s.stoneMaterial = m.c3.stone; s.windowMaterial = m.window; s.doorMaterial = m.barnDoor; s.trimMaterial = m.c3.trim; s.chimney = false;
            s.width = 1.5f; s.depth = 1.0f; s.floors = 1; s.floorHeight = 0.6875f; s.roofRise = 0.4375f; s.foundationHeight = 0.0625f; s.doorStepCount = 1;
            s.doorSize = new Vector2(0.375f, 0.375f);
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Door, WallSide.Front, 0, 0.75f), Op(OpeningKind.Window, WallSide.Right, 0, 0.5f), Op(OpeningKind.Window, WallSide.Back, 0, 0.75f) };
            return BuildHouse(m, s, name, k =>
            {
                // 壁に掛けた農具（左の妻の外）
                k.Panel(0, new Vector3(-0.755f, 0.36f, 0f), new Vector3(0, 0, -0.28f), new Vector3(0, 0.1875f, 0), Vector3.left);
            }, new[] { m.tools }, new[] { 0 }, parts: false);
        }

        static string Toilet(M m)
        {
            string name = "Sea2_Toilet"; var s = Spec(name);
            s.wallMaterial = m.booth; s.roofMaterial = m.c3.slate; s.stoneMaterial = m.c3.stone; s.windowMaterial = m.window; s.doorMaterial = m.door; s.trimMaterial = m.c3.trim; s.chimney = false;
            s.width = 1.25f; s.depth = 0.75f; s.floors = 1; s.floorHeight = 0.6875f; s.roofRise = 0.3125f; s.foundationHeight = 0.0625f; s.doorStepCount = 1;
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Door, WallSide.Front, 0, 0.3125f), Op(OpeningKind.Door, WallSide.Front, 0, 0.9375f), Op(OpeningKind.Window, WallSide.Back, 0, 0.625f) };
            return BuildHouse(m, s, name, k =>
            {
                // 入口の間の、男女の印の板（色の板。文字なし）
                k.Panel(0, new Vector3(-0.0f, 0.5f, -0.38f), new Vector3(0.05f, 0, 0), new Vector3(0, 0.05f, 0), Vector3.back);
                k.Box(1, new Vector3(-0.6f, 0.6875f + 0.0625f - 0.02f, -0.62f), new Vector3(0.6f, 0.6875f + 0.0625f, -0.375f)); // ひさし
            }, new[] { m.dark, m.c3.trim }, null, parts: false);
        }

        /// <summary>料金所の小屋。2026-12-22（その2）：車に乗ったままお金を渡せるように、基礎を低く（25cm → 12.5cm）、窓と窓口の台を下げ（台の上は車道の面から約 1.2m）、窓口のひさしを車道にかからない長さに縮めた。</summary>
        public static string TollBooth(M m)
        {
            string name = "Sea2_TollBooth"; var s = Spec(name);
            s.wallMaterial = m.booth; s.roofMaterial = m.c3.slate; s.stoneMaterial = m.c3.stone; s.windowMaterial = m.window; s.doorMaterial = m.door; s.trimMaterial = m.c3.trim; s.chimney = false;
            s.width = 0.625f; s.depth = 0.5f; s.floors = 1; s.floorHeight = 0.625f; s.roofRise = 0.1875f; s.foundationHeight = 0.03125f; s.windowSillHeight = 0.19f; s.doorStepCount = 1; s.eaveOverhang = 0.125f; s.vergeOverhang = 0.125f;
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Window, WallSide.Front, 0, 0.3125f), Op(OpeningKind.Window, WallSide.Left, 0, 0.25f), Op(OpeningKind.Window, WallSide.Right, 0, 0.25f), Op(OpeningKind.Door, WallSide.Back, 0, 0.3125f) };
            return BuildHouse(m, s, name, k =>
            {
                k.Box(0, new Vector3(-0.375f, 0.60f, -0.38f), new Vector3(0.375f, 0.62f, -0.25f)); // 窓口のひさし
                k.Box(0, new Vector3(-0.2f, 0.196f, -Dan2Remains.TrayOut), new Vector3(0.2f, 0.224f, -0.25f));     // 窓口の台
            }, new[] { m.c3.trim }, null, parts: false);
        }

        static string StadiumHouse(M m)
        {
            string name = "Sea2_StadiumHouse"; var s = Spec(name);
            s.wallMaterial = m.shedWall; s.roofMaterial = m.c3.slate; s.stoneMaterial = m.c3.stone; s.windowMaterial = m.c3.window; s.doorMaterial = m.c3.door; s.trimMaterial = m.c3.trim; s.chimney = false;
            s.width = 2.5f; s.depth = 1.0f; s.floors = 1; s.floorHeight = 0.75f; s.roofRise = 0.375f; s.foundationHeight = 0.0625f; s.doorStepCount = 1;
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Door, WallSide.Front, 0, 0.5f), Op(OpeningKind.Door, WallSide.Front, 0, 1.875f), Op(OpeningKind.Window, WallSide.Front, 0, 1.0f), Op(OpeningKind.Window, WallSide.Front, 0, 1.375f),
                Op(OpeningKind.Window, WallSide.Back, 0, 0.625f), Op(OpeningKind.Window, WallSide.Back, 0, 1.875f), Op(OpeningKind.Window, WallSide.Left, 0, 0.5f) };
            return BuildHouse(m, s, name, k =>
            {
                k.Box(0, new Vector3(-1.2f, 0.66f, -0.78f), new Vector3(1.2f, 0.68f, -0.5f)); // ひさし
                foreach (float x in new[] { -1.15f, 1.15f }) k.Box(1, new Vector3(x - 0.015f, 0.56f, -0.6f), new Vector3(x + 0.015f, 0.66f, -0.5f)); // 持ち送り
                // 外の水道（右の妻）
                k.Box(2, new Vector3(1.255f, 0f, -0.1f), new Vector3(1.35f, 0.3f, 0.1f)); k.Box(1, new Vector3(1.29f, 0.28f, -0.01f), new Vector3(1.38f, 0.3f, 0.01f));
                k.Box(2, new Vector3(1.255f, 0f, -0.18f), new Vector3(1.43f, 0.05f, 0.18f));
            }, new[] { m.c3.trim, m.metal, m.concrete }, null);
        }

        static string LighthouseAnnex(M m)
        {
            string name = "Sea2_LighthouseAnnex"; var s = Spec(name);
            s.wallMaterial = m.lhWall; s.roofMaterial = m.lhAnnexRoof; s.stoneMaterial = m.lhStone; s.windowMaterial = m.window; s.doorMaterial = m.lhDoor; s.trimMaterial = m.c3.trim; s.chimney = true; s.chimneyMaterial = m.lhWall;
            s.width = 1.25f; s.depth = 0.875f; s.floors = 1; s.floorHeight = 0.6875f; s.roofRise = 0.375f; s.foundationHeight = 0.125f; s.chimneyPosition = new Vector2(0.4f, 0.15f); s.chimneyAboveRidge = 0.125f;
            s.openings = new List<OpeningSpec> { Op(OpeningKind.Door, WallSide.Front, 0, 0.375f), Op(OpeningKind.Window, WallSide.Front, 0, 0.9375f), Op(OpeningKind.Window, WallSide.Right, 0, 0.4375f) };
            return BuildHouse(m, s, name);
        }

        // ================= D. 商店と集会所（CafeSpec） =================
        static CafeSpec CafeCopy(string name, string from)
        {
            var src = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{DetailC3.Folder}/{from}_Spec.asset");
            string path = $"{Folder}/{name}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = name + "_Spec"; return s;
        }
        static CafeOpening Co(CafeOpeningKind k, WallSide w, int f, float c) => new CafeOpening { kind = k, wall = w, floor = f, center = c };

        static string Shop(M m)
        {
            string name = "Sea2_Shop"; var s = CafeCopy(name, "Shop02a_C3");
            s.width = 3.0f; s.depth = 2.0f; s.floors = 2;
            s.shopWindowMaterial = m.shopWindow; s.awningMaterial = m.awning; s.signMaterial = m.shopSign;
            s.openings = new List<CafeOpening>
            {
                Co(CafeOpeningKind.ShopWindow, WallSide.Front, 0, 0.625f), Co(CafeOpeningKind.Door, WallSide.Front, 0, 1.5f), Co(CafeOpeningKind.ShopWindow, WallSide.Front, 0, 2.375f),
                Co(CafeOpeningKind.Window, WallSide.Front, 1, 0.5f), Co(CafeOpeningKind.Window, WallSide.Front, 1, 1.125f), Co(CafeOpeningKind.Window, WallSide.Front, 1, 1.875f), Co(CafeOpeningKind.Window, WallSide.Front, 1, 2.5f),
                Co(CafeOpeningKind.Door, WallSide.Right, 0, 1.375f), Co(CafeOpeningKind.Window, WallSide.Right, 1, 0.625f), Co(CafeOpeningKind.Window, WallSide.Right, 1, 1.375f),
                Co(CafeOpeningKind.Window, WallSide.Left, 0, 1.0f), Co(CafeOpeningKind.Window, WallSide.Left, 1, 0.625f), Co(CafeOpeningKind.Window, WallSide.Left, 1, 1.375f),
                Co(CafeOpeningKind.Door, WallSide.Back, 0, 0.5f), Co(CafeOpeningKind.Window, WallSide.Back, 0, 1.5f), Co(CafeOpeningKind.Window, WallSide.Back, 1, 0.75f), Co(CafeOpeningKind.Window, WallSide.Back, 1, 2.25f),
            };
            s.awnings = new List<CafeAwning> { new CafeAwning { wall = WallSide.Front, start = 0.125f, end = 2.875f } };
            s.signs = new List<CafeSign> { new CafeSign { wall = WallSide.Front, center = 1.5f, size = new Vector2(1.0f, 0.25f), bottom = 0.875f } };
            s.forecourts = new List<CafeForecourt>(); s.balconies = new List<CafeBalcony>();
            s.attachments = new List<CafeAttachment>
            {
                new CafeAttachment { prefab = "Sea2_ProduceStand", position = new Vector3(-0.85f, 0, -1.3f), yaw = 0 },
                new CafeAttachment { prefab = "Sea2_ProduceStand", position = new Vector3(0.85f, 0, -1.3f), yaw = 0 },
                new CafeAttachment { prefab = "FlowerBuckets01_C3", position = new Vector3(1.6f, 0, -1.15f), yaw = 0 },
            };
            EditorUtility.SetDirty(s);
            CafeBuilder.Build(s);
            int n = CornerC3.CafeParts(s, name, m.c3, false);
            ShopLights(m, name);
            CornerC3.Edges(name);
            return $"{name}：小物 {n}";
        }

        /// <summary>ひさしの下の灯り（小さな発光の箱。夜は街灯と同じ材質で明るくなる）。</summary>
        static void ShopLights(M mm, string name)
        {

            var k = new Dan2Kit(mm.lampGlow, mm.black);
            foreach (float x in new[] { -0.9f, 0f, 0.9f }) { k.Box(0, new Vector3(x - 0.04f, 0.70f, -1.07f), new Vector3(x + 0.04f, 0.73f, -1.03f)); k.Box(1, new Vector3(x - 0.05f, 0.73f, -1.075f), new Vector3(x + 0.05f, 0.745f, -1.0f)); }
            var root = PrefabUtility.LoadPrefabContents($"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
            try { k.AddChildTo(root, "ひさしの下の灯り（段2）", $"{Folder}/{name}_Lights_Mesh.asset", false); PrefabUtility.SaveAsPrefabAsset(root, $"{PixelAssetUtil.PrefabFolder}/{name}.prefab"); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string Hall(M m)
        {
            string name = "Sea2_Hall"; var s = CafeCopy(name, "Shop02a_C3");
            s.width = 3.0f; s.depth = 1.75f; s.floors = 1; s.floorHeight = 0.875f;
            s.wallMaterial = m.hallWall; s.roofMaterial = m.hallRoof; s.awningMaterial = m.hallRoof; s.windowMaterial = m.c3.window; s.doorMaterial = m.c3.shopDoor != null ? m.c3.shopDoor : m.c3.door;
            s.openings = new List<CafeOpening>
            {
                Co(CafeOpeningKind.Door, WallSide.Front, 0, 1.375f), Co(CafeOpeningKind.Door, WallSide.Front, 0, 1.625f),
                Co(CafeOpeningKind.Window, WallSide.Front, 0, 0.375f), Co(CafeOpeningKind.Window, WallSide.Front, 0, 0.8125f), Co(CafeOpeningKind.Window, WallSide.Front, 0, 2.1875f), Co(CafeOpeningKind.Window, WallSide.Front, 0, 2.625f),
                Co(CafeOpeningKind.Window, WallSide.Right, 0, 0.5f), Co(CafeOpeningKind.Window, WallSide.Right, 0, 1.25f), Co(CafeOpeningKind.Window, WallSide.Left, 0, 0.5f), Co(CafeOpeningKind.Window, WallSide.Left, 0, 1.25f),
                Co(CafeOpeningKind.Door, WallSide.Back, 0, 2.5f), Co(CafeOpeningKind.Window, WallSide.Back, 0, 0.75f), Co(CafeOpeningKind.Window, WallSide.Back, 0, 1.5f),
            };
            s.awnings = new List<CafeAwning> { new CafeAwning { wall = WallSide.Front, start = 1.0f, end = 2.0f } }; // 入口の広いひさし
            s.signs = new List<CafeSign>(); s.forecourts = new List<CafeForecourt>(); s.balconies = new List<CafeBalcony>();
            s.attachments = new List<CafeAttachment>
            {
                new CafeAttachment { prefab = "Sea2_NoticeBoard", position = new Vector3(-0.55f, 0, -1.05f), yaw = 0 },
                new CafeAttachment { prefab = "Bench01_C3", position = new Vector3(0.75f, 0, -1.2f), yaw = 180 },
                new CafeAttachment { prefab = "Sea2_BikeRack", position = new Vector3(-1.75f, 0, -0.4f), yaw = 90 },
            };
            EditorUtility.SetDirty(s);
            CafeBuilder.Build(s);
            int n = CornerC3.CafeParts(s, name, m.c3, false);
            HallClock(m, name, s);
            CornerC3.Edges(name);
            return $"{name}：小物 {n}、時計";
        }

        /// <summary>集会所の時計（学校の時計と同じ SchoolClock。表の壁の上、入口の上）。</summary>
        static void HallClock(M m, string name, CafeSpec s)
        {
            var root = PrefabUtility.LoadPrefabContents($"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
            try
            {
                var old = root.transform.Find("時計（針が動く）"); if (old != null) Object.DestroyImmediate(old.gameObject);
                var go = new GameObject("時計（針が動く）"); go.transform.SetParent(root.transform, false);
                float top = s.foundationHeight + s.floorHeight; go.transform.localPosition = new Vector3(0, top + 0.02f, -s.depth * 0.5f - 0.02f);
                var face = new Dan2Kit(m.white, m.black); face.Frustum(1, Vector3.zero, 0.17f, 0.17f, 0, 0.02f, 24); face.Disc(0, Vector3.zero, 0.155f, 0.021f, 24);
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; face.BoxC(1, new Vector3(Mathf.Cos(a) * 0.13f, 0.022f, Mathf.Sin(a) * 0.13f), new Vector3(0.012f, 0.004f, 0.012f)); }
                var faceGo = new GameObject("文字盤"); faceGo.transform.SetParent(go.transform, false); faceGo.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                var used = face.b.KeepUsed(face.mats); faceGo.AddComponent<MeshFilter>().sharedMesh = face.Save($"{Folder}/{name}_ClockFace_Mesh.asset"); var fr = faceGo.AddComponent<MeshRenderer>(); fr.sharedMaterials = used;
                Transform Hand(string n, float len, float w)
                {
                    var hk = new Dan2Kit(m.black); hk.Box(0, new Vector3(-w * 0.5f, -0.015f, -0.03f), new Vector3(w * 0.5f, len, -0.022f));
                    var hg = new GameObject(n); hg.transform.SetParent(go.transform, false);
                    var u = hk.b.KeepUsed(hk.mats); hg.AddComponent<MeshFilter>().sharedMesh = hk.Save($"{Folder}/{name}_{(len > 0.1f ? "Min" : "Hour")}_Mesh.asset"); hg.AddComponent<MeshRenderer>().sharedMaterials = u;
                    return hg.transform;
                }
                var clock = go.AddComponent<SchoolClock>(); clock.hourHand = Hand("短い針", 0.085f, 0.022f); clock.minuteHand = Hand("長い針", 0.125f, 0.014f); clock.face = fr;
                PrefabUtility.SaveAsPrefabAsset(root, $"{PixelAssetUtil.PrefabFolder}/{name}.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ================= G. 灯台 =================
        static string Lighthouse(M m)
        {
            string name = "Sea2_Lighthouse";
            var k = new Dan2Kit(m.lhStone, m.lhWall, m.lhRed, m.lhGlass, m.lhRail, m.lhDome, m.lhWindow, m.lhDoor, m.black, m.lampGlow, m.c3.trim).Sprite(6, 7);
            var c = Vector3.zero; float baseH = 0.25f, r0 = 0.625f, r1 = 0.4375f, H = 3.5f;
            k.Frustum(0, c, 0.85f, 0.85f, 0, baseH, 28); k.Ring(0, c, r0, 0.85f, baseH, 28);                           // 石の土台
            float R(float y) => Mathf.Lerp(r0, r1, (y - baseH) / H);
            // 塔（白、赤い帯 2本）。UV は円周に沿って等間隔
            var bands = new[] { (baseH, 1.5f, 1), (1.5f, 1.875f, 2), (1.875f, 2.875f, 1), (2.875f, 3.25f, 2), (3.25f, baseH + H, 1) };
            foreach (var (y0, y1, mat) in bands) k.Frustum(mat, c, R(y0), R(y1), y0, y1, 28);
            float top = baseH + H, rt = R(top);
            // 入口の扉（へこみの前に貼る板）と、縦に並ぶ小さな窓
            k.Panel(7, new Vector3(0, baseH + 0.2f, -R(baseH + 0.2f) - 0.006f), new Vector3(0.09f, 0, 0), new Vector3(0, 0.19f, 0), Vector3.back);
            k.Box(10, new Vector3(-0.13f, baseH + 0.39f, -R(baseH + 0.39f) - 0.06f), new Vector3(0.13f, baseH + 0.42f, -R(baseH + 0.39f) + 0.02f)); // 扉の上のひさし
            foreach (float y in new[] { 1.1f, 2.2f, 2.6f }) k.Panel(6, new Vector3(0, y, -R(y) - 0.006f), new Vector3(0.045f, 0, 0), new Vector3(0, 0.09f, 0), Vector3.back);
            foreach (float y in new[] { 1.6f, 2.4f }) k.Panel(6, new Vector3(R(y) + 0.006f, y, 0), new Vector3(0, 0, 0.045f), new Vector3(0, 0.09f, 0), Vector3.right);
            // 回廊（床の張り出しと手すり）
            float gr = rt + 0.22f;
            k.Ring(10, c, 0, gr, top + 0.06f, 28); k.Ring(10, c, 0, gr, top, 28, true); k.Frustum(10, c, gr, gr, top, top + 0.06f, 28);
            k.Frustum(4, c, gr - 0.01f, gr - 0.01f, top + 0.06f, top + 0.26f, 28, true); k.Frustum(4, c, gr - 0.01f, gr - 0.01f, top + 0.06f, top + 0.26f, 28, false);
            k.Frustum(8, c, gr, gr, top + 0.26f, top + 0.285f, 28);
            // 灯室（ガラス）と、中の灯り、丸い屋根
            float lr = rt * 0.78f, ly0 = top + 0.06f, ly1 = top + 0.56f;
            k.Frustum(8, c, lr + 0.01f, lr + 0.01f, ly0, ly0 + 0.08f, 24); k.Frustum(9, c, lr, lr, ly0 + 0.08f, ly1, 24); // ★灯室のガラスは、街灯の灯具と同じ材質（夜に光る）
            k.BoxC(9, new Vector3(0, (ly0 + ly1) * 0.5f, 0), new Vector3(0.18f, 0.2f, 0.18f));
            k.Frustum(8, c, lr + 0.03f, lr + 0.03f, ly1, ly1 + 0.04f, 24);
            k.Frustum(5, c, lr + 0.05f, lr * 0.55f, ly1 + 0.04f, ly1 + 0.24f, 24); k.Frustum(5, c, lr * 0.55f, 0.05f, ly1 + 0.24f, ly1 + 0.36f, 24);
            k.BoxC(8, new Vector3(0, ly1 + 0.4f, 0), new Vector3(0.05f, 0.08f, 0.05f)); k.BoxC(8, new Vector3(0, ly1 + 0.47f, 0), new Vector3(0.09f, 0.04f, 0.09f));
            return k.SavePrefab(name, Folder, root =>
            {
                // 夜の光の輪（灯室のまわり。十字に交わる板 2枚）
                var old = root.transform.Find("光の輪（灯室）"); if (old != null) Object.DestroyImmediate(old.gameObject);
                if (m.halo != null)
                {
                    // 街灯の光（LampLights）が、光の輪をカメラの向きに回し、0.75倍にする。形の中心＝物の原点にして、灯室の中心に置く
                    var hk = new Dan2Kit(m.halo).Sprite(0); hk.Panel(0, Vector3.zero, Vector3.right * 1.2f, Vector3.up * 1.2f, Vector3.back);
                    hk.AddChildTo(root, "光の輪（灯室）", $"{Folder}/{name}_Halo_Mesh.asset", false); root.transform.Find("光の輪（灯室）").localPosition = new Vector3(0, (ly0 + ly1) * 0.5f, 0);
                }
            }) != null ? $"{name}：塔の高さ {H * 4f:F0}m、回廊・灯室・丸い屋根" : name;
        }

        // ================= 設備（小物） =================
        static GameObject Prop(string name, Dan2Kit k, System.Action<GameObject> cfg = null, bool shadows = true) { var go = k.SavePrefab(name, Folder, cfg, shadows); CornerC3.Edges(name); return go; }

        /// <summary>遮断機の棒（赤と白の縞 40cm ずつ）。2026-12-22：料金所を道の縁へ移し、車道の幅ぜんぶにかかる長さに伸ばした（縞の間隔は同じ。前は 8本＝3.2m）。</summary>
        public static string BarrierArm(M m)
        {
            var a = new Dan2Kit(m.white, m.red); for (int i = 0; i < Dan2Remains.BarStripes; i++) a.Box(i % 2, new Vector3(0.06f + i * 0.1f, 0.235f, -0.012f), new Vector3(0.06f + (i + 1) * 0.1f, 0.26f, 0.012f));
            Prop("Sea2_BarrierArm", a); return $"遮断機の棒：縞 {Dan2Remains.BarStripes}";
        }

        static string Props(M m)
        {
            var log = new List<string>();
            // 商店の前の品物の台（脚の台に、野菜・果物・かごの箱）
            { var k = new Dan2Kit(m.wood, m.produceVeg, m.produceFruit, m.produceBasket, m.c3.trim);
              k.Box(0, new Vector3(-0.3f, 0.16f, -0.12f), new Vector3(0.3f, 0.18f, 0.12f)); foreach (var x in new[] { -0.28f, 0.28f }) foreach (var z in new[] { -0.1f, 0.1f }) k.Box(0, new Vector3(x - 0.012f, 0, z - 0.012f), new Vector3(x + 0.012f, 0.16f, z + 0.012f));
              int i = 1; foreach (var x in new[] { -0.2f, 0f, 0.2f }) { k.Box(4, new Vector3(x - 0.095f, 0.18f, -0.11f), new Vector3(x + 0.095f, 0.235f, 0.11f), BoxFaces.Sides); k.Box(i++, new Vector3(x - 0.09f, 0.18f, -0.105f), new Vector3(x + 0.09f, 0.225f, 0.105f), BoxFaces.Top); }
              Prop("Sea2_ProduceStand", k); log.Add("品物の台"); }
            // 掲示板
            { var k = new Dan2Kit(m.wood, m.notice).Sprite(1);
              foreach (var x in new[] { -0.2f, 0.2f }) k.Box(0, new Vector3(x - 0.015f, 0, -0.015f), new Vector3(x + 0.015f, 0.42f, 0.015f));
              k.Box(0, new Vector3(-0.22f, 0.17f, -0.01f), new Vector3(0.22f, 0.43f, 0.01f)); k.Panel(1, new Vector3(0, 0.3f, -0.0115f), new Vector3(0.2f, 0, 0), new Vector3(0, 0.12f, 0), Vector3.back);
              k.Box(0, new Vector3(-0.25f, 0.43f, -0.05f), new Vector3(0.25f, 0.45f, 0.03f)); Prop("Sea2_NoticeBoard", k); log.Add("掲示板"); }
            // 旗竿（旗は赤い板。文字なし）
            { var k = new Dan2Kit(m.metal, m.red, m.c3.stone); k.Box(2, new Vector3(-0.06f, 0, -0.06f), new Vector3(0.06f, 0.05f, 0.06f)); k.Box(0, new Vector3(-0.01f, 0.05f, -0.01f), new Vector3(0.01f, 1.9f, 0.01f)); k.BoxC(0, new Vector3(0, 1.91f, 0), new Vector3(0.03f, 0.03f, 0.03f));
              k.Box(1, new Vector3(0.01f, 1.6f, -0.003f), new Vector3(0.31f, 1.82f, 0.003f)); Prop("Sea2_Flagpole", k); log.Add("旗竿"); }
            // 自転車置き場（ラック）
            { var k = new Dan2Kit(m.metal); for (int i = 0; i < 5; i++) { float x = -0.4f + i * 0.2f; k.Box(0, new Vector3(x - 0.008f, 0, -0.1f), new Vector3(x + 0.008f, 0.12f, -0.085f)); k.Box(0, new Vector3(x - 0.008f, 0, 0.085f), new Vector3(x + 0.008f, 0.12f, 0.1f)); k.Box(0, new Vector3(x - 0.008f, 0.11f, -0.1f), new Vector3(x + 0.008f, 0.125f, 0.1f)); }
              k.Box(0, new Vector3(-0.45f, 0, -0.01f), new Vector3(0.45f, 0.015f, 0.01f)); Prop("Sea2_BikeRack", k); log.Add("自転車置き場"); }
            // 遮断機（柱と、別の物の棒。棒は段4で動かす）
            { var k = new Dan2Kit(m.yellow, m.black, m.c3.stone); k.Box(2, new Vector3(-0.08f, 0, -0.08f), new Vector3(0.08f, 0.04f, 0.08f)); k.Box(0, new Vector3(-0.05f, 0.04f, -0.05f), new Vector3(0.05f, 0.27f, 0.05f)); k.Box(1, new Vector3(-0.055f, 0.2f, -0.055f), new Vector3(0.055f, 0.23f, 0.055f));
              Prop("Sea2_BarrierPost", k);
              BarrierArm(m); log.Add("遮断機（柱と棒）"); }
            // 料金の板（白い板に、色の帯と模様。文字なし）・案内の地図の看板
            { var k = new Dan2Kit(m.wood, m.white, m.dark); k.Box(0, new Vector3(-0.015f, 0, -0.015f), new Vector3(0.015f, 0.45f, 0.015f)); k.Box(1, new Vector3(-0.15f, 0.3f, -0.03f), new Vector3(0.15f, 0.5f, -0.015f));
              for (int i = 0; i < 4; i++) k.Box(2, new Vector3(-0.12f, 0.34f + i * 0.04f, -0.032f), new Vector3(-0.12f + 0.06f + (i % 2) * 0.12f, 0.355f + i * 0.04f, -0.03f)); Prop("Sea2_FeeBoard", k); }
            { var k = new Dan2Kit(m.mapSign).Sprite(0); k.Panel(0, new Vector3(0, 0.31f, 0), new Vector3(0.375f, 0, 0), new Vector3(0, 0.31f, 0), Vector3.back); // 柱と枠も絵のまま（切り抜き。両面）
              Prop("Sea2_MapSign", k); log.Add("料金の板・案内の地図"); }
            // 森の入口の木の門・道しるべ
            { var k = new Dan2Kit(m.log, m.wood); foreach (var x in new[] { -0.75f, 0.75f }) k.Box(0, new Vector3(x - 0.06f, 0, -0.06f), new Vector3(x + 0.06f, 0.85f, 0.06f));
              k.Box(0, new Vector3(-0.95f, 0.85f, -0.07f), new Vector3(0.95f, 0.95f, 0.07f)); k.Box(1, new Vector3(-0.8f, 0.72f, -0.04f), new Vector3(0.8f, 0.76f, 0.04f)); k.Box(1, new Vector3(-0.3f, 0.76f, -0.07f), new Vector3(0.3f, 0.85f, -0.05f));
              Prop("Sea2_ForestGate", k); }
            { var k = new Dan2Kit(m.wood, m.white); k.Box(0, new Vector3(-0.025f, 0, -0.025f), new Vector3(0.025f, 0.5f, 0.025f));
              foreach (var (y, yaw) in new[] { (0.42f, 20f), (0.34f, 150f), (0.26f, 260f) }) { k.b.SetTransform(Matrix4x4.TRS(new Vector3(0, y, 0), Quaternion.Euler(0, yaw, 0), Vector3.one)); k.Box(0, new Vector3(0.03f, -0.025f, -0.01f), new Vector3(0.24f, 0.025f, 0.01f)); k.Box(1, new Vector3(0.06f, -0.01f, -0.0115f), new Vector3(0.2f, 0.01f, -0.01f)); }
              k.b.SetTransform(null); Prop("Sea2_Signpost", k); log.Add("森の門・道しるべ"); }
            // 車止め
            { var k = new Dan2Kit(m.concrete); k.Box(0, new Vector3(-0.2f, 0, -0.03f), new Vector3(0.2f, 0.035f, 0.03f)); Prop("Sea2_WheelStop", k, null, false); }
            // 机とベンチ（森の小屋の前）・焚き火の石の輪（火は段3）
            { var k = new Dan2Kit(m.wood); k.Box(0, new Vector3(-0.3f, 0.18f, -0.13f), new Vector3(0.3f, 0.2f, 0.13f)); foreach (var x in new[] { -0.25f, 0.25f }) k.Box(0, new Vector3(x - 0.02f, 0, -0.1f), new Vector3(x + 0.02f, 0.18f, 0.1f));
              foreach (var z in new[] { -0.25f, 0.25f }) { k.Box(0, new Vector3(-0.3f, 0.1f, z - 0.05f), new Vector3(0.3f, 0.115f, z + 0.05f)); foreach (var x in new[] { -0.25f, 0.25f }) k.Box(0, new Vector3(x - 0.015f, 0, z - 0.03f), new Vector3(x + 0.015f, 0.1f, z + 0.03f)); }
              Prop("Sea2_PicnicTable", k); }
            { var k = new Dan2Kit(m.stone, m.black); var rng = new System.Random(7); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, r = 0.26f; var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); float s = 0.06f + (float)rng.NextDouble() * 0.025f; k.BoxC(0, p + Vector3.up * s * 0.4f, new Vector3(s, s * 0.8f, s)); }
              k.Disc(1, Vector3.zero, 0.2f, 0.004f, 16); Prop("Sea2_FireRing", k, null, false); log.Add("机とベンチ・焚き火の石の輪"); }
            // 手押し車・水のタンク・堆肥の囲い（農具小屋）
            { var k = new Dan2Kit(m.metal, m.black, m.wood); k.Box(0, new Vector3(-0.12f, 0.1f, -0.2f), new Vector3(0.12f, 0.2f, 0.12f), BoxFaces.Sides | BoxFaces.Bottom); k.Box(1, new Vector3(-0.11f, 0.105f, -0.19f), new Vector3(0.11f, 0.11f, 0.11f), BoxFaces.Top);
              k.Box(1, new Vector3(-0.015f, 0.0f, -0.33f), new Vector3(0.015f, 0.14f, -0.19f)); // 車輪（細い板）
              foreach (var x in new[] { -0.1f, 0.1f }) k.Beam(2, new Vector3(x, 0.15f, 0.05f), new Vector3(x * 1.2f, 0.2f, 0.4f), 0.02f, 0.02f); foreach (var x in new[] { -0.1f, 0.1f }) k.Box(2, new Vector3(x - 0.01f, 0, 0.05f), new Vector3(x + 0.01f, 0.1f, 0.07f));
              Prop("Sea2_Wheelbarrow", k); }
            { var k = new Dan2Kit(m.metal, m.c3.stone, m.black); k.Box(1, new Vector3(-0.2f, 0, -0.2f), new Vector3(0.2f, 0.08f, 0.2f)); k.Frustum(0, new Vector3(0, 0, 0), 0.17f, 0.17f, 0.08f, 0.5f, 16); k.Disc(0, Vector3.zero, 0.17f, 0.5f, 16); k.Box(2, new Vector3(0.16f, 0.12f, -0.015f), new Vector3(0.22f, 0.14f, 0.015f)); Prop("Sea2_WaterTank", k); }
            { var k = new Dan2Kit(m.oldBoard, m.sand); for (int i = 0; i < 3; i++) { float x0 = -0.45f + i * 0.31f; k.Box(0, new Vector3(x0, 0, -0.15f), new Vector3(x0 + 0.29f, 0.22f, 0.15f), BoxFaces.Sides); k.Box(1, new Vector3(x0 + 0.01f, 0, -0.14f), new Vector3(x0 + 0.28f, 0.14f + i * 0.02f, 0.14f), BoxFaces.Top); }
              Prop("Sea2_Compost", k); log.Add("手押し車・水のタンク・堆肥の囲い"); }
            // 郵便受け（柱の上の箱）・薪の山（木口の絵の箱と、小さな屋根）
            { var k = new Dan2Kit(m.wood, m.dark, m.black); k.Box(0, new Vector3(-0.015f, 0, -0.015f), new Vector3(0.015f, 0.3f, 0.015f)); k.Box(1, new Vector3(-0.05f, 0.3f, -0.07f), new Vector3(0.05f, 0.37f, 0.05f)); k.Box(2, new Vector3(-0.03f, 0.35f, -0.072f), new Vector3(0.03f, 0.356f, -0.07f), BoxFaces.Front); Prop("Sea2_Mailbox", k); }
            { var k = new Dan2Kit(m.firewood, m.wood, m.roofShingle, m.c3.trim); k.Box(0, new Vector3(-0.35f, 0.02f, -0.12f), new Vector3(0.35f, 0.32f, 0.12f), BoxFaces.Front | BoxFaces.Back | BoxFaces.Left | BoxFaces.Right); k.Box(1, new Vector3(-0.36f, 0.32f, -0.12f), new Vector3(0.36f, 0.33f, 0.12f), BoxFaces.Top);
              k.Box(1, new Vector3(-0.38f, 0, -0.14f), new Vector3(0.38f, 0.02f, 0.14f)); k.Shed(2, 3, -0.42f, 0.42f, 0.16f, -0.2f, 0.42f, 0.36f, 0.02f); foreach (var x in new[] { -0.37f, 0.37f }) k.Box(1, new Vector3(x - 0.015f, 0, 0.12f), new Vector3(x + 0.015f, 0.42f, 0.15f));
              Prop("Sea2_Woodpile", k); log.Add("郵便受け・薪の山"); }
            // 畑の水場（立ち水栓と、たらい）
            { var k = new Dan2Kit(m.concrete, m.metal); k.Box(0, new Vector3(-0.04f, 0, -0.04f), new Vector3(0.04f, 0.3f, 0.04f)); k.Box(1, new Vector3(-0.01f, 0.24f, -0.09f), new Vector3(0.01f, 0.26f, -0.03f)); k.Box(0, new Vector3(-0.18f, 0, -0.32f), new Vector3(0.18f, 0.08f, -0.1f), BoxFaces.Sides); Prop("Sea2_WaterTap", k); }
            // 支柱（畑）
            { var k = new Dan2Kit(m.wood); k.Box(0, new Vector3(-0.008f, 0, -0.008f), new Vector3(0.008f, 0.4f, 0.008f)); Prop("Sea2_Stake", k); log.Add("水場・支柱"); }
            return string.Join("、", log);
        }

        [MenuItem("PixelCity/海辺の町（段2）/建物と設備のプレハブを作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Seaside2");
            var m = Mats(); var log = new List<string>();
            log.Add(Props(m));
            foreach (var h in WoodHouses) log.Add(WoodHouse(m, h.name, h.farm, h.wall, h.roof, h.mirror));
            log.Add(Shop(m)); log.Add(Hall(m)); log.Add(Cabin(m)); log.Add(FarmShed(m)); log.Add(Toilet(m)); log.Add(TollBooth(m)); log.Add(StadiumHouse(m)); log.Add(LighthouseAnnex(m)); log.Add(Lighthouse(m));
            log.Add(Dan2Stadium.Props(m));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
    }
}
