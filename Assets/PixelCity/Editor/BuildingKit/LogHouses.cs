using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 ログハウス（建物の作りの仕組みで作る。比べるためだけ。標準の街・街の暮らし・海辺の町・ビルドには入れない）。
    /// - 見本（LogHouse_Sample）：Meshy の形（SourceArt/3D原案/建物_ログハウス の GLB）を、扉の高さを住宅の決定版の扉（64ドット）にそろえる倍率 4.8 で、
    ///   Pipeline/blender/log_house_sample.py が FBX にした物。色は Meshy の絵のまま。ゲームに入れる物としては扱わない。
    /// - L1（LogHouse_L1）：壁の丸太を1本ずつ形にする（段の断面は4つの面、谷は山から 2 奥）。L2（LogHouse_L2）：壁は平らな面に丸太の絵。
    ///   どちらも、角の突き出し（8角の筒と端の丸い面）・窓・扉・屋根・ポーチ・煙突・基礎・色は同じ。
    /// - 向き：屋根は切妻（RoofKit。棟は x の向き）なので、妻の壁（BuildingShell の Left）を正面にした。置くときは y に −90° 回す（試験用のシーンでは回してある）。
    /// - 数字は BuildingRules.LogHouse と、ここの定数（ドット）。見本を測った値は、報告の表。
    /// - 2026-12-18（2回目）：本人が L1 を選んだ。L1 は決定版（DecidedBuildings.Log）にもなった。屋根の色を見本に近づける版 R1（見本の色）・R2（中ほど）は、L1 の屋根の板の色だけを変えた物（ポーチの屋根も同じ材質）。
    /// メニュー「PixelCity > 建物の仕組み > ログハウス（見本・L1・L2）を作る」。そのあと「作り込みの見本（4枚比べ） > 試験用のシーンを作る」。
    /// </summary>
    public static class LogHouses
    {
        const float Dot = BuildingRules.Dot;
        public const string Sample = "LogHouse_Sample", L1 = "LogHouse_L1", L2 = "LogHouse_L2", R1 = "LogHouse_R1", R2 = "LogHouse_R2";
        public static readonly string[] Names = { Sample, L1, L2 };
        /// <summary>試験用のシーンで、L1・L2 を正面（−Z）へ向ける回転。</summary>
        public const float Yaw = -90f;
        const string ModelDir = PixelAssetUtil.ModelFolder + "/Buildings/LogHouse", SampleTexRel = "Buildings/LogHouse/loghouse_sample.png";

        // ---- 大きさ（ドット。★見本を測った値に寄せた） ----
        /// <summary>丸太の壁の、山の面どうしの距離：正面と後ろの間（棟の向き）192、左右の側面の間 184。基礎 10、側面の壁の上の端 110、棟まで 68（勾配 0.74）。</summary>
        const float Len = 192, Wid = 184, Found = 10, WallTop = 110, Rise = 68, RoofT = 6;
        /// <summary>窓 32×40（床から 34）、妻の窓 24×24（床から 119）、扉 32×64（床から 4＝ポーチの床の高さ）。</summary>
        static readonly Vector2 Win = new Vector2(32, 40), GWin = new Vector2(24, 24), DoorSize = new Vector2(32, 64);

        /// <summary>色（★）。丸太は、見本の色（#94643A 前後）を、夕方の光で橙に強く出ないよう、彩度を下げた物。端の丸い面は明るく、屋根の板は濃い茶、窓の枠は濃い茶。</summary>
        public static uint[] LogColors = { 0x9C7C5A, 0xA2825F, 0x977755, 0xA6876A };
        public static uint EndColor = 0xB59472, ShingleBase = 0x5A4A3E, DoorWood = 0x8E6C4C;
        public static uint[] Shingles = { 0x5A4A3E, 0x524438, 0x615142, 0x4E4136 };
        /// <summary>2026-12-18 屋根の色の版（★）。4色の比は L1 と同じ（×1・×0.91・×1.08・×0.87）。R1：見本の屋根の色 #2E241E（46,36,30）を中心に。R2：L1 の #5A4A3E と見本の、各色の中ほど #44372E。</summary>
        public static uint[] ShinglesR1 = { 0x2E241E, 0x2A211B, 0x322720, 0x281F1A };
        /// <summary>2026-12-18（陸上競技場その1 の小さい作業）：本人が R2 を選んだ。R2 の4色は、決まりの数字（BuildingRules.LogHouse.roofRgb〜roofRgb4、文書 2-5「屋根の上」）から読む。決定版（LogHouse_Kit）も、この色の材質（M_LH_ShinglesR2）を使う。</summary>
        public static uint[] ShinglesR2 => new[] { BuildingRules.LogHouse.roofRgb, BuildingRules.LogHouse.roofRgb2, BuildingRules.LogHouse.roofRgb3, BuildingRules.LogHouse.roofRgb4 };

        /// <summary>窓の枠（W4）：32×40 は外の枠 4・十字の桟 2（4枚のガラス）、妻の窓 24×24 は外の枠 3・十字の桟 2。</summary>
        public static readonly WindowKit.Pattern WinP = new WindowKit.Pattern { w = 32, h = 40, left = 4, top = 4, right = 28, bottom = 36, mullions = new[] { (15, 17) }, transoms = new[] { (19, 21) } };
        public static readonly WindowKit.Pattern GWinP = new WindowKit.Pattern { w = 24, h = 24, left = 3, top = 3, right = 21, bottom = 21, mullions = new[] { (11, 13) }, transoms = new[] { (11, 13) } };

        [MenuItem("PixelCity/建物の仕組み/ログハウス（見本・L1・L2）を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>(); Pictures(log); log.Add(BuildSample());
            log.Add(BuildingKit.Build(Def(L1))); log.Add(BuildingKit.Build(Def(L2)));
            return string.Join("\n", log);
        }

        static string MatPath(string key) => $"{Sample4Scene.MatFolder}/M_LH_{key}.mat";
        static Material Mat(string key) { var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) throw new InvalidOperationException("材質がない（LogHouses.Pictures を先に）: " + key); return m; }

        // ---- 形 ----

        /// <summary>切妻の屋根と煙突の数字（住宅の設定値の写し。アセットにしない）。</summary>
        static HouseSpec Spec(string name, BuildingRules r)
        {
            var s = RoofKit.GableSpec(AssetDatabase.LoadAssetAtPath<HouseSpec>(PixelAssetUtil.ModelFolder + "/Detail3/House01_C3_BlueGray_Wood_Spec.asset"), name, r);
            s.width = Len * Dot; s.depth = Wid * Dot; s.floors = 1; s.floorHeight = (WallTop - Found) * Dot; s.foundationHeight = Found * Dot; s.roofRise = Rise * Dot; s.roofThickness = RoofT * Dot;
            s.wing = false; s.chimney = true; s.chimneyPosition = new Vector2(9 * Dot, 0f); s.chimneySize = 24 * Dot; s.chimneyAboveRidge = 0.1f; s.flueSize = 12 * Dot; s.flueDepth = 16 * Dot; s.flueRimDepth = 4 * Dot;
            return s;
        }

        /// <summary>壁の寸法と穴。正面＝Left（妻の壁。ポーチと扉）、右の側面＝Front、左の側面＝Back、後ろ＝Right（窓なし）。窓の位置は見本と同じ（側面は、壁の中心から 前へ 48・後ろへ 40）。</summary>
        static BuildingShell Shell(BuildingRules r, float relief)
        {
            var s = new BuildingShell
            {
                rules = r, width = Len * Dot, depth = Wid * Dot, floors = 1, floorHeight = (WallTop - Found) * Dot, foundationHeight = Found * Dot, wallTop = WallTop * Dot, wallHigh = WallTop * Dot, roofRise = Rise * Dot,
                foundationP = r.foundationP * Dot, recess = r.glassRecess * Dot, doorRecess = r.doorRecess * Dot, steps = 0,
                eaveBottom = (WallTop - r.eaveOut * Rise / (Wid * 0.5f)) * Dot, roofY = WallTop * Dot, wallFace = LogKit.Face(relief),
            };
            void W(WallSide side, float center, Vector2 size, float sill, int style) => s.Add(CafeOpeningKind.BalconyDoor, side, 0, center * Dot, size * Dot, sill * Dot, style);
            s.Add(CafeOpeningKind.Door, WallSide.Left, 0, Wid * 0.5f * Dot, DoorSize * Dot, r.porchFloorH * Dot - s.foundationHeight);
            W(WallSide.Left, Wid * 0.5f - 49.5f, Win, 34, 0); W(WallSide.Left, Wid * 0.5f + 49.5f, Win, 34, 0); W(WallSide.Left, Wid * 0.5f, GWin, 119, 1);
            W(WallSide.Front, Len * 0.5f - 48, Win, 34, 0); W(WallSide.Front, Len * 0.5f + 40, Win, 34, 0);
            W(WallSide.Back, Len * 0.5f + 48, Win, 34, 0); W(WallSide.Back, Len * 0.5f - 40, Win, 34, 0);
            return s;
        }

        public static BuildingDef Def(string name)
        {
            if (name != L1 && name != L2 && name != R1 && name != R2 && name != DecidedBuildings.Log) throw new ArgumentException("ログハウスにない名前: " + name);
            var r = BuildingRules.LogHouse; var c3 = CornerC3.Materials(); var pm = new BuildingParts.PMats { c3 = c3 };
            bool logs = name != L2; var spec = Spec(name, r); var s = Shell(r, logs ? r.logRelief : 0f);
            var d = new BuildingDef { name = name, label = "ログハウス", rules = r, shell = s, streets = new[] { WallSide.Left }, service = WallSide.Right }; d.temp.Add(spec);
            d.roof = b => { RoofKit.Gable(spec, r, b); LogKit.Corners(s, b, logs ? r.logCourse * Dot : 0f); LogKit.Porch(s, WallSide.Left, b); };
            var m = d.mats;
            m[WallKit.Wall] = Mat("Logs"); m[WallKit.Corner] = Mat("LogEnd"); m[WallKit.Roof] = Mat(name == R1 ? "ShinglesR1" : name == R2 || name == DecidedBuildings.Log ? "ShinglesR2" : "Shingles"); /* 2026-12-18：決定版は R2（本人の選択） */ m[WallKit.Door] = Mat("Door");
            m[WallKit.Trim] = pm.Flat(r.trimRgb); m[WallKit.Belt] = Mat("Logs"); m[WallKit.Stone] = spec.stoneMaterial; // ポーチの板：丸太の絵（8ドットの段が、床の板に見える。街の木の絵 M_C3_Wood は赤く写ったため）
            m[WallKit.Chimney] = spec.stoneMaterial; m[WallKit.ChimneyCap] = pm.Flat(0x8C8984); m[WallKit.Flue] = spec.flueMaterial; m[WallKit.FlueDeep] = spec.flueDeepMaterial;
            d.styles.Add(new WindowKit.Style { name = "Win", pattern = WinP, glass = Mat("GlassWin"), frame = Mat("FrameWin") });
            d.styles.Add(new WindowKit.Style { name = "Gable", pattern = GWinP, glass = Mat("GlassGable"), frame = Mat("FrameGable") });
            d.doorFrame = pm.Flat(r.frameRgb);
            d.places = Places(s);
            foreach (var k in new[] { "RainPipe", "Lamp", "RoofUnit", "FoundationVent" }) d.skip.Add(k); // 2026-12-18 決定版の点検（自動の置き場所）でも、使わない部品
            return d;
        }

        /// <summary>2026-12-18 屋根の色の版 R1・R2 を作る（絵と材質 → 形）。L1 と違うのは、屋根の板の材質だけ。</summary>
        public static string BuildRoofVersions()
        {
            Material roof = AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/M_S4E_HouseRoof.mat");
            SavePicture("ShinglesR1", "loghouse_shingles_r1", roof, ShinglePic(ShinglesR1), 256, 256); SavePicture("ShinglesR2", "loghouse_shingles_r2", roof, ShinglePic(ShinglesR2), 256, 256);
            AssetDatabase.SaveAssets();
            return BuildingKit.Build(Def(R1)) + "\n" + BuildingKit.Build(Def(R2));
        }

        /// <summary>部品（★人が決めた物）：外の水道と換気口だけ。雨水の管と軒どいは付けない（理由は報告。見本にない、角の突き出しと谷の段で管の金具が浮く）。玄関の灯りも付けない（ポーチの屋根の下）。</summary>
        public static List<BuildingParts.Place> Places(BuildingShell s)
        {
            return new List<BuildingParts.Place>
            {
                new BuildingParts.Place { key = "Faucet", variant = "", wall = WallSide.Front, s = 170 * Dot, y = 0f, why = "右の側面の裏寄り（庭の水まき）" },
                new BuildingParts.Place { key = "Vent", variant = "", wall = WallSide.Right, s = 60 * Dot, y = 60 * Dot, why = "後ろの壁の、台所の上のほう（軒の下に 2 以上あける）" },
            };
        }

        // ---- 見本（Meshy の形） ----

        /// <summary>見本の Prefab：FBX の形と、Meshy の色の絵（そのまま）。</summary>
        public static string BuildSample()
        {
            string fbx = ModelDir + "/" + Sample + ".fbx", tp = PixelAssetUtil.TextureFolder + "/" + SampleTexRel;
            AssetDatabase.Refresh(); AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var mat = CornerBuilder.Lit("M_" + Sample, SampleTexRel, Color.white, 0.1f);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentInChildren<MeshFilter>(); var mesh = src.sharedMesh;
            string path = BuildingKit.PrefabPath(Sample); bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Sample);
            try
            {
                var mf = root.GetComponent<MeshFilter>(); if (mf == null) mf = root.AddComponent<MeshFilter>();
                var mr = root.GetComponent<MeshRenderer>(); if (mr == null) mr = root.AddComponent<MeshRenderer>();
                mf.sharedMesh = mesh; mr.sharedMaterials = Enumerable.Repeat(mat, mesh.subMeshCount).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            var b = mesh.bounds; var t = src.transform; var tex = mat.GetTexture("_BaseMap") as Texture2D;
            return $"{Sample}：三角形 {mesh.triangles.Length / 3}、頂点 {mesh.vertexCount}、絵 {(tex != null ? tex.width + "×" + tex.height : "なし")}、変換 位置 {t.localPosition} 回転 {t.localRotation.eulerAngles} 大きさ {t.localScale}、" +
                   $"外枠（ドット）x {b.min.x * 128:F1}〜{b.max.x * 128:F1}、y {b.min.y * 128:F1}〜{b.max.y * 128:F1}、z {b.min.z * 128:F1}〜{b.max.z * 128:F1}";
        }

        // ---- 絵（全部コードで描く。1本・1枚・1個は1色・4段。継ぎ目の線は、いちばん暗い色×0.7） ----

        static Color32 C(uint v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        static Color32 Mul(Color32 c, float f) => new Color32((byte)Mathf.Min(255, c.r * f), (byte)Mathf.Min(255, c.g * f), (byte)Mathf.Min(255, c.b * f), 255);

        /// <summary>丸太（128×128。1段 8、16段）：1段に1本、1本1色。段の中は4段の明るさ（下から ×0.84・×0.92・×1.0・×1.05。丸太の下側は暗く、上側は明るい）。段の境の1列は谷の暗い線（×0.84×0.7）。</summary>
        static Color32[] Logs()
        {
            var px = new Color32[128 * 128]; float[] tone = { 0.84f, 0.92f, 1f, 1f, 1f, 1.05f, 1.05f }; int[] pick = { 0, 2, 1, 3, 2, 0, 3, 1, 0, 3, 2, 1, 3, 0, 1, 2 };
            for (int y = 0; y < 128; y++)
            {
                var c = C(LogColors[pick[y / 8]]); int t = y % 8; var k = t == 0 ? Mul(c, 0.84f * BuildingRules.LogHouse.jointDark) : Mul(c, tone[t - 1]);
                for (int x = 0; x < 128; x++) px[y * 128 + x] = k;
            }
            return px;
        }

        /// <summary>端の丸い面（8×8。丸1つ）：外の輪（樹皮）は丸太の色×0.75、その内 ×0.92、×1.0、中心 ×1.06（4段）。</summary>
        static Color32[] LogEnd()
        {
            var px = new Color32[64]; var c = C(EndColor); var bark = Mul(C(LogColors[0]), 0.75f);
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                {
                    float r = new Vector2(x + 0.5f - 4f, y + 0.5f - 4f).magnitude;
                    px[y * 8 + x] = r > 3.3f ? bark : r > 2.3f ? Mul(c, 0.92f) : r > 1.2f ? c : Mul(c, 1.06f);
                }
            return px;
        }

        /// <summary>屋根の板（256×256。1段 16）：板の幅 9〜15（絵の端でつなぐ板は 8〜22）、段ごとにずらす。1枚1色・4段（下から ×0.88・×0.95・×1.0・×1.05）。段の下の端の1列と、板の境の1列は、継ぎ目の暗い線。明るい列は付けない（住宅の瓦と同じ）。</summary>
        static Color32[] ShinglePic() => ShinglePic(Shingles);
        static Color32[] ShinglePic(uint[] shingles)
        {
            var px = new Color32[256 * 256]; int[] widths = { 12, 10, 14, 11, 13, 9, 15, 12, 10, 13, 11, 14 };
            for (int course = 0; course < 16; course++)
            {
                int x0 = (course * 7) % 13, x = x0, i = course * 5; var starts = new List<(int x, int col)>();
                while (x < x0 + 256) { starts.Add((x, (i * 7 + course) % 4)); x += widths[i % widths.Length]; i++; }
                // 絵の端でつなぐ：最後の板は、次の周の最初の板の始まり（x0＋256）で終える。細すぎる（8 未満）なら、1つ前の板にまとめる
                if (x0 + 256 - starts[starts.Count - 1].x < 8) starts.RemoveAt(starts.Count - 1);
                starts.Add((x0 + 256, 0));
                for (int k = 0; k + 1 < starts.Count; k++)
                {
                    var c = C(shingles[starts[k].col]); var dark = Mul(c, 0.88f * BuildingRules.LogHouse.jointDark);
                    for (int xx = starts[k].x; xx < starts[k + 1].x; xx++)
                        for (int t = 0; t < 16; t++)
                        {
                            float f = t < 4 ? 0.88f : t < 8 ? 0.95f : t < 13 ? 1f : 1.05f;
                            px[(course * 16 + t) * 256 + (xx % 256)] = t == 0 || xx == starts[k].x ? dark : Mul(c, f);
                        }
                }
            }
            return px;
        }

        /// <summary>扉（32×64）：縦の板4枚（1枚1色・4段）、板の継ぎ目の線、横の桟2本（少し明るい）、鉄の取っ手。足元の2列は、くぼみの暗さ（住宅の扉と同じ ×0.72）。</summary>
        static Color32[] DoorPic()
        {
            var px = new Color32[32 * 64]; float[] plank = { 0.96f, 1.02f, 0.93f, 1.0f };
            for (int y = 0; y < 64; y++) // y：下から
                for (int x = 0; x < 32; x++)
                {
                    var c = Mul(C(DoorWood), plank[x / 8]); float f = y < 12 ? 0.9f : y < 32 ? 1f : y < 52 ? 1.04f : 0.96f;
                    var k = Mul(c, f); if (x % 8 == 0) k = Mul(C(DoorWood), 0.9f * 0.7f);
                    if ((y >= 12 && y < 16) || (y >= 46 && y < 50)) k = x % 8 == 0 ? Mul(C(DoorWood), 0.85f) : Mul(C(DoorWood), y == 12 || y == 46 ? 0.78f : 1.1f);
                    if (x >= 25 && x <= 26 && y >= 28 && y <= 34) k = C(x == 25 ? 0x3A3633u : 0x26221Fu);
                    if (y < 2) k = Mul(k, 0.72f);
                    px[y * 32 + x] = k;
                }
            return px;
        }

        /// <summary>ガラス（窓の絵）：部屋の中（暖かい暗い色、片側にカーテン）に、空の映り込み（上ほど強い4段）と、斜めの明るい帯。最後に WindowKit.Glass で、決まりの明るさ（147）に合わせる。</summary>
        static Color32[] GlassPic(WindowKit.Pattern p, List<string> log, string label)
        {
            int w = p.w, h = p.h; var px = new Color32[w * h]; uint[] sky = { 0x8FC6F0, 0x4A90C8, 0x2A659C, 0x1B4570 }; float[] mix = { 0.70f, 0.50f, 0.32f, 0.16f };
            for (int y = 0; y < h; y++) // y：上から
                for (int x = 0; x < w; x++)
                {
                    var room = y > h * 0.75f ? C(0x5E4B3B) : C(0x6A5A4C);
                    if (x < w / 4) room = C((x % 4) == 3 ? 0xAFAA9Cu : (x % 4) == 1 ? 0xE6E1D4u : 0xCFCABCu); // カーテン
                    int band = Mathf.Min(3, y * 4 / h); var c = Color32.Lerp(room, C(sky[band]), mix[band]);
                    if ((x + y / 2) % 23 < 3) c = Color32.Lerp(c, C(0xEAF2F5), 0.35f);
                    px[(h - 1 - y) * w + x] = c;
                }
            var g = WindowKit.Glass(px, p, BuildingRules.LogHouse.glassLum, out float before, out float after, out float gamma);
            log.Add($"窓の絵 {label}：{w}×{h}、平均の明るさ {before:F0} → {after:F0}（γ{gamma:F2}）");
            return g;
        }

        /// <summary>絵を1枚書き、その絵の材質（src の写し）を作る・入れ直す。</summary>
        static void SavePicture(string key, string file, Material src, Color32[] px, int w, int h)
        {
            string tp = $"{Sample4Scene.TexFolder}/{file}.png"; Sample4Scene.WritePng(px, w, h, tp, src.GetTexture("_BaseMap") as Texture2D);
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, MatPath(key)); } else m.CopyPropertiesFromMaterial(src);
            m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m);
        }

        public static void Pictures(List<string> log)
        {
            Material Src(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{n}.mat");
            Material wall = Src("M_S4E_HouseWall"), roof = Src("M_S4E_HouseRoof"), door = Src("M_S4E_HouseDoor"), glass = WindowKit.SmallGlass, frame = WindowKit.SmallFrame;
            void Save(string key, string file, Material src, Color32[] px, int w, int h) => SavePicture(key, file, src, px, w, h);
            Save("Logs", "loghouse_logs", wall, Logs(), 128, 128); Save("LogEnd", "loghouse_logend", wall, LogEnd(), 8, 8); Save("Shingles", "loghouse_shingles", roof, ShinglePic(), 256, 256);
            Save("Door", "loghouse_door", door, DoorPic(), 32, 64);
            Save("GlassWin", "loghouse_window", glass, GlassPic(WinP, log, "窓 32×40"), WinP.w, WinP.h); Save("GlassGable", "loghouse_window_gable", glass, GlassPic(GWinP, log, "妻の窓 24×24"), GWinP.w, GWinP.h);
            Color32 L = C(0x5C4430), M = C(0x453221), D = C(0x33251A), K = C(0x22180F);
            Save("FrameWin", "loghouse_windowframe", frame, WindowKit.Frame(WinP, L, M, D, K), WinP.w, WinP.h); Save("FrameGable", "loghouse_windowframe_gable", frame, WindowKit.Frame(GWinP, L, M, D, K), GWinP.w, GWinP.h);
            AssetDatabase.SaveAssets();
        }
    }
}
