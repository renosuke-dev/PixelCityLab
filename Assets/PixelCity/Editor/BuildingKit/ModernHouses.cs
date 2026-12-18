using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 モダンな家の案 M1・M2（建物の作りの仕組みで作る。比べるためだけ）。本人の注文「窓を大きく、屋根を平らに、色は白と黒」。
    /// - 形は、標準の街の今のモダンな家（A＝House04_C3。変えない）の2つの箱と同じ大きさ・同じ置き方：1階 352×224、2階 192×160 を、右と裏の壁の面をそろえて重ねる。階の高さも同じ。
    /// - M1：白が主。M2：M1 と同じ形で、2階の箱の壁を黒に。
    /// - 数字は BuildingRules.ModernHouse。絵は全部コードで描く（白い壁・黒い壁・床のタイル・窓 4枚・窓の枠・扉）。
    /// メニュー「PixelCity > 建物の仕組み > モダンな家 M1・M2 を作る」。そのあと「作り込みの見本（4枚比べ） > 試験用のシーンを作る」。
    /// </summary>
    public static class ModernHouses
    {
        const float Dot = BuildingRules.Dot;
        public const string NameA = "House04_C3", M1 = "House04_M1", M2 = "House04_M2";

        /// <summary>色（★）。白い壁・黒い壁は、4段のうちの、いちばん広い段の色。</summary>
        public static uint White = 0xDFE1E4, Black = 0x484B50, Foot = 0x3C3F43, Tile = 0x8C8F93;

        /// <summary>窓の種類（枠は黒で細く：外の枠 3、桟 2）。①広い窓 96×80（床から天井の近くまで。3枚）②横長の窓 96×28（3枚）③細い窓 24×80。上の端は、どれも床から 80。</summary>
        public static readonly WindowKit.Pattern Wide = new WindowKit.Pattern { w = 96, h = 80, left = 3, top = 3, right = 93, bottom = 77, mullions = new[] { (32, 34), (62, 64) } };
        public static readonly WindowKit.Pattern Strip = new WindowKit.Pattern { w = 96, h = 28, left = 3, top = 3, right = 93, bottom = 25, mullions = new[] { (32, 34), (62, 64) } };
        public static readonly WindowKit.Pattern Slit = new WindowKit.Pattern { w = 24, h = 80, left = 3, top = 3, right = 21, bottom = 77 };
        const int W1 = 0, W2 = 1, St = 2, Sl = 3; // styles の番号（広い窓は、絵が2枚：居間・食堂）

        [MenuItem("PixelCity/建物の仕組み/モダンな家 M1・M2 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() { var log = new List<string>(); Pictures(log); return string.Join("\n", log) + "\n" + BuildingKit.Build(Def(M1)) + "\n" + BuildingKit.Build(Def(M2)); }

        static string MatPath(string key) => $"{Sample4Scene.MatFolder}/M_MH_{key}.mat";
        static Material Mat(string key) { var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) throw new InvalidOperationException("材質がない（ModernHouses.Pictures を先に）: " + key); return m; }

        // ---- 形 ----

        static BuildingShell Shell(BuildingRules r, bool blackUpper)
        {
            const float ground = 104 * Dot, upper = 200 * Dot; float lip = (r.edgeH - r.edgeAbove) * Dot;
            BuildingShell Box(float w, float d, float y0, float y1, Vector2 at) => new BuildingShell
            {
                rules = r, width = w, depth = d, at = at, floors = 1, floorHeight = y1 - y0, foundationHeight = y0, wallTop = y1, wallHigh = y1, foundationP = r.foundationP * Dot,
                recess = r.glassRecess * Dot, doorRecess = r.doorRecess * Dot, sillP = 2 * Dot, sillT = 2 * Dot, sillE = 0f, steps = 0, eaveBottom = y1 - lip, roofY = y1, parapetT = Mathf.Max(0f, r.edgeW - r.edgeOut) * Dot,
            };
            var g = Box(2.75f, 1.75f, r.footH * Dot, ground, Vector2.zero); var u = g.Stack(Box(1.5f, 1.25f, ground, upper, new Vector2(0.625f, 0.25f)));
            if (blackUpper) u.wallSub = WallKit.Wall2;
            g.roofBoxes.Add(new BuildingShell.RoofBox { x = u.at.x, z = u.at.y, w = u.width, d = u.depth });
            // 窓：床からの窓は窓台なし（BalconyDoor）、横長の窓は細い窓台つき（Window）。center はドット（外から見て左の端から）
            void Wd(BuildingShell x, WallSide side, float center, int style)
            {
                var p = style == St ? Strip : style == Sl ? Slit : Wide;
                x.Add(style == St ? CafeOpeningKind.Window : CafeOpeningKind.BalconyDoor, side, 0, center * Dot, new Vector2(p.w, p.h) * Dot, style == St ? (80 - p.h) * Dot : 0f, style);
            }
            g.Add(CafeOpeningKind.Door, WallSide.Front, 0, DoorS * Dot, new Vector2(36, 80) * Dot, 0f);
            Wd(g, WallSide.Front, 154, W1); Wd(g, WallSide.Front, 276, W2); Wd(g, WallSide.Left, 160, W2);
            Wd(g, WallSide.Right, 84, St); Wd(g, WallSide.Right, 164, Sl);
            Wd(g, WallSide.Back, 96, St); Wd(g, WallSide.Back, 184, Sl); Wd(g, WallSide.Back, 264, St);
            Wd(u, WallSide.Front, 70, W1); Wd(u, WallSide.Front, 156, Sl); Wd(u, WallSide.Left, 80, St); Wd(u, WallSide.Right, 72, St); Wd(u, WallSide.Back, 118, St);
            return g;
        }
        const float DoorS = 52;

        public static BuildingDef Def(string name)
        {
            if (name != M1 && name != M2 && name != DecidedBuildings.Modern) throw new ArgumentException("モダンな家にない名前: " + name);
            var r = BuildingRules.ModernHouse; var c3 = CornerC3.Materials(); var pm = new BuildingParts.PMats { c3 = c3 };
            var s = Shell(r, name != M1); /* 2026-12-18：決定版（House04_Kit）は M2 と同じ */ var d = new BuildingDef { name = name, label = "モダンな家", rules = r, shell = s, service = WallSide.Left };
            var m = d.mats; m[WallKit.Wall] = Mat("WallWhite"); m[WallKit.Wall2] = Mat("WallBlack"); m[WallKit.Trim] = pm.Flat(r.frameRgb); m[WallKit.Stone] = pm.Flat(Foot); m[WallKit.Roof] = Mat("Tile"); m[WallKit.Door] = Mat("Door");
            m[WallKit.Glow] = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
            foreach (var (key, p, f) in new[] { ("Wide1", Wide, "FrameWide"), ("Wide2", Wide, "FrameWide"), ("Strip", Strip, "FrameStrip"), ("Slit", Slit, "FrameSlit") })
                d.styles.Add(new WindowKit.Style { name = key, pattern = p, glass = Mat(key), frame = Mat(f) });
            d.doorFrame = pm.Flat(r.frameRgb);
            d.roof = b =>
            {
                ModernKit.Roofs(s, b); ModernKit.Railing(s, b);
                ModernKit.Canopy(s, WallSide.Front, 14 * Dot, 94 * Dot, b); ModernKit.Porch(s, WallSide.Front, 14 * Dot, 94 * Dot, 24 * Dot, 10 * Dot, b);
                ModernKit.WallLight(s, WallSide.Front, 83 * Dot, s.foundationHeight + 46 * Dot, b);
            };
            // 部品：基礎の通気口（明るい石色。基礎の高さ 8 に入らない）、外の水道（石色の受け）、玄関の灯り（ランタンの形。縁の庇の下になる）は使わない
            foreach (var k in new[] { "FoundationVent", "Faucet", "Lamp" }) d.skip.Add(k);
            return d;
        }

        // ---- 絵（全部コードで描く） ----

        sealed class Pic
        {
            public readonly int w, h; public readonly Color32[] px;
            public Pic(int w, int h, uint c) { this.w = w; this.h = h; px = new Color32[w * h]; Rect(0, 0, w - 1, h - 1, c); }
            public static Color32 C(uint v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
            /// <summary>左上から数えた画素（両端を含む）。</summary>
            public void Rect(int x0, int y0, int x1, int y1, uint c) { var k = C(c); for (int y = Mathf.Max(0, y0); y <= Mathf.Min(h - 1, y1); y++) for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++) px[(h - 1 - y) * w + x] = k; }
            public void Map(Func<int, int, Color32, Color32> f) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (h - 1 - y) * w + x; px[i] = f(x, y, px[i]); } }
            /// <summary>カーテン：縦のひだ（4列で1つ。明・中・暗）。</summary>
            public void Curtain(int x0, int x1, int y0, int y1) { for (int x = x0; x <= x1; x++) Rect(x, y0, x, y1, (x - x0) % 4 == 3 ? 0xAFAA9Cu : (x - x0) % 4 == 1 ? 0xE6E1D4u : 0xCFCABCu); }
        }

        static Color32 Mul(Color32 c, float f) => new Color32((byte)Mathf.Min(255, c.r * f), (byte)Mathf.Min(255, c.g * f), (byte)Mathf.Min(255, c.b * f), 255);

        /// <summary>
        /// 塗り壁（64×96。1階分の高さ）：継ぎ目のない1色。上下の、ごく弱い4段だけ（床から 6 まで ×0.88、18 まで ×0.94、48 まで ×0.975、その上 ×1）。むら・点なし。
        /// いちばん上の1列は、階の境の細い目地（×0.7）。上の箱と面がそろう壁だけで見える（ほかは屋根の縁に隠れる）。
        /// </summary>
        static Color32[] Plaster(uint rgb)
        {
            var c = Pic.C(rgb); var px = new Color32[64 * 96];
            for (int y = 0; y < 96; y++) { int t = (y - 8 + 96) % 96; float f = t == 95 ? BuildingRules.ModernHouse.jointDark * 0.88f : t < 6 ? 0.88f : t < 18 ? 0.94f : t < 48 ? 0.975f : 1f; for (int x = 0; x < 64; x++) px[y * 64 + x] = Mul(c, f); }
            return px;
        }

        /// <summary>屋上の床・玄関の段のタイル（128×128。1枚 32角）：1枚1色・4段、継ぎ目 1列（いちばん暗い色×0.7）。</summary>
        static Color32[] Tiles(uint rgb)
        {
            var c = Pic.C(rgb); float[] tone = { 0.90f, 0.96f, 1f, 1.05f }; int[] pick = { 1, 2, 0, 2, 3, 1, 2, 1, 2, 0, 3, 2, 1, 2, 2, 3 }; var px = new Color32[128 * 128];
            for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) px[y * 128 + x] = x % 32 == 0 || y % 32 == 0 ? Mul(c, tone[0] * BuildingRules.ModernHouse.jointDark) : Mul(c, tone[pick[y / 32 * 4 + x / 32]]);
            return px;
        }

        /// <summary>
        /// 広いガラス：部屋の中の絵に、空の映り込みを重ねる。映り込みは、上ほど強い4段（横の帯）と、ガラス1枚ごとに少しずれた斜めの明るい帯。灯り（暖かい色）は、映り込みの上から描く。
        /// 最後に色を数えて k 色にまとめ（3画素未満の点は吸収）、平均の明るさを、決まり（147）に合わせる（WindowKit.Glass）。
        /// </summary>
        static Color32[] Reflect(Pic p, WindowKit.Pattern pat, float[] mix, (int a, int b, float f)[] streaks, Action<Pic> lights, int k, string name, List<string> log)
        {
            p.Map((x, y, c) =>
            {
                int b = Mathf.Min(3, y * 4 / p.h); c = Color32.Lerp(Mul(c, Room),
                    Pic.C(Sky[b]), mix[b]);
                int t = x + y / 2 + 6 * pat.mullions.Count(m => x >= m.b); foreach (var (a, e, f) in streaks) if (t >= a && t < e) c = Color32.Lerp(c, Pic.C(0xEAF2F5), f);
                return c;
            });
            lights(p);
            var q = Sample4Shop.Generic(p.px, p.w, p.h, k, false, 3, false);
            var g = WindowKit.Glass(q, pat, BuildingRules.ModernHouse.glassLum, out float before, out float after, out float gamma);
            log.Add($"窓の絵 {name}：{p.w}×{p.h}、色 {Sample4Shop.Colors(g)}、平均の明るさ {before:F0} → {after:F0}（γ{gamma:F2}）");
            return g;
        }

        /// <summary>映り込む空の色（上から4段）と、部屋の中の明るさ（1 で、絵の色のまま）。夕方の橙の光で青が弱まるので、昼の空より青くしてある★（3通りを並べて選んだ。淡い空 #B9DFF7〜と、部屋 0.66 では、ガラスが灰色に写り、家具が読めなかった）。</summary>
        public static uint[] Sky = { 0x8FC6F0, 0x4A90C8, 0x2A659C, 0x1B4570 };
        public static float Room = 1f;

        static Color32[] Living(List<string> log)
        {
            var p = new Pic(96, 80, 0x8A8478); p.Rect(0, 0, 95, 9, 0xA8A294); p.Rect(0, 58, 95, 79, 0x5E4B3B); p.Rect(0, 70, 95, 79, 0x735C48);               // 壁、天井、床
            p.Rect(45, 19, 61, 34, 0x35383B); p.Rect(47, 21, 59, 32, 0xC9B78E); p.Rect(47, 27, 59, 32, 0x6F8B74);                                          // 壁の絵
            p.Rect(38, 43, 80, 61, 0x44555F); p.Rect(41, 45, 77, 53, 0x5D7380); p.Rect(41, 54, 77, 60, 0x718996); p.Rect(59, 45, 59, 60, 0x44555F);          // 長いす
            p.Rect(44, 46, 51, 53, 0xD9D2BF); p.Rect(68, 46, 75, 53, 0xB9604A);                                                                            // クッション
            p.Rect(46, 65, 72, 67, 0x3A2E25); p.Rect(48, 68, 49, 73, 0x3A2E25); p.Rect(69, 68, 70, 73, 0x3A2E25);                                            // 低い机
            p.Rect(23, 32, 24, 63, 0x2B2D30); p.Rect(20, 64, 27, 65, 0x2B2D30);                                                                            // 床の灯りの柱
            p.Curtain(3, 13, 3, 76); p.Curtain(85, 92, 3, 76);
            return Reflect(p, Wide, new[] { 0.78f, 0.58f, 0.36f, 0.16f }, new[] { (26, 38, 0.42f), (42, 46, 0.30f), (84, 100, 0.34f) },
                q => { q.Rect(18, 23, 29, 31, 0xF0D4A0); q.Rect(19, 22, 28, 22, 0xFBE9C8); q.Rect(17, 32, 30, 33, 0xC99E62); }, 20, "居間（広い窓1）", log);
        }

        static Color32[] Dining(List<string> log)
        {
            var p = new Pic(96, 80, 0x8F897C); p.Rect(0, 0, 95, 9, 0xA8A294); p.Rect(0, 58, 95, 79, 0x5E4B3B); p.Rect(0, 70, 95, 79, 0x735C48);
            p.Rect(66, 24, 90, 25, 0x5A4636); for (int i = 0; i < 6; i++) p.Rect(68 + i * 4, 17 + i % 3, 70 + i * 4, 23, i % 2 == 0 ? 0x9B5A48u : 0x4E6A78u);    // 棚と本
            p.Rect(13, 58, 21, 68, 0xCFCABC); p.Rect(16, 36, 17, 57, 0x4B5E42); foreach (var (x, y, w) in new[] { (8, 40, 9), (17, 34, 9), (11, 28, 8), (18, 45, 8), (7, 50, 8), (14, 22, 7) }) { p.Rect(x, y, x + w, y + 5, 0x58734F); p.Rect(x + 1, y, x + w - 2, y + 1, 0x7F9C6C); } // 鉢植え
            p.Rect(46, 41, 52, 63, 0x3A3D40); p.Rect(68, 41, 74, 63, 0x3A3D40); p.Rect(40, 48, 80, 50, 0x8A6748); p.Rect(43, 51, 44, 67, 0x6B4F38); p.Rect(76, 51, 77, 67, 0x6B4F38); // いすと食卓
            p.Rect(57, 43, 62, 47, 0xE6E1D4);                                                                                                             // 鉢
            p.Curtain(84, 92, 28, 76); p.Curtain(3, 6, 3, 76);
            p.Rect(50, 3, 50, 16, 0x2B2D30); p.Rect(70, 3, 70, 12, 0x2B2D30);
            return Reflect(p, Wide, new[] { 0.74f, 0.54f, 0.34f, 0.16f }, new[] { (14, 20, 0.30f), (50, 64, 0.40f), (68, 71, 0.28f), (104, 116, 0.32f) },
                q => { foreach (var (x, y) in new[] { (50, 17), (70, 13) }) { q.Rect(x - 4, y, x + 4, y + 2, 0xC99E62); q.Rect(x - 5, y + 3, x + 5, y + 6, 0xF0D4A0); q.Rect(x - 3, y + 7, x + 3, y + 7, 0xFBE9C8); } }, 20, "食堂（広い窓2）", log);
        }

        static Color32[] Kitchen(List<string> log)
        {
            var p = new Pic(96, 28, 0x9A9488); p.Rect(0, 21, 95, 27, 0x5A4A3C);
            for (int i = 0; i < 6; i++) { int x = 7 + i * 4; p.Rect(x, 15 - i % 3 * 2, x + 2, 20, i % 3 == 0 ? 0x7C5A46u : i % 3 == 1 ? 0xC7BFA8u : 0x55707Cu); }       // 瓶
            p.Rect(40, 12, 55, 20, 0x3F4347); p.Rect(42, 8, 43, 11, 0x3F4347); p.Rect(42, 8, 50, 9, 0x3F4347);                                             // 水栓と流し
            for (int y = 3; y < 25; y += 4) { p.Rect(64, y, 92, y + 1, 0xDAD5C8); p.Rect(64, y + 2, 92, y + 2, 0x9E988A); }                                  // 日よけ（羽）
            return Reflect(p, Strip, new[] { 0.62f, 0.48f, 0.34f, 0.18f }, new[] { (12, 20, 0.38f), (54, 64, 0.38f), (67, 70, 0.28f), (96, 104, 0.30f) }, q => { }, 14, "台所（横長の窓）", log);
        }

        static Color32[] Stairs(List<string> log)
        {
            var p = new Pic(24, 80, 0x8A8478); for (int i = 0; i < 6; i++) { p.Rect(3 + i * 3, 66 - i * 8, 23, 68 - i * 8, 0xD2CCBC); p.Rect(3 + i * 3, 69 - i * 8, 23, 73 - i * 8, 0x5F5A51); } // 階段の裏
            p.Rect(0, 74, 23, 79, 0x5E4B3B); p.Rect(11, 0, 11, 9, 0x2B2D30);
            return Reflect(p, Slit, new[] { 0.74f, 0.54f, 0.34f, 0.18f }, new[] { (14, 22, 0.40f), (40, 46, 0.34f) }, q => { q.Rect(8, 10, 14, 15, 0xF0D4A0); q.Rect(9, 16, 13, 16, 0xFBE9C8); }, 14, "階段（細い窓）", log);
        }

        /// <summary>玄関の扉（36×80）：黒。縦の板 1枚1色・4段、板の継ぎ目の線（×0.7）、細いガラス（空の映り込み）、縦の長い取っ手。</summary>
        static Color32[] DoorPic()
        {
            var p = new Pic(36, 80, 0x34373B); uint[] tone = { 0x303337, 0x3A3D42, 0x34373B, 0x3F4248, 0x34373B, 0x3A3D42 };
            for (int i = 0; i < 6; i++) { p.Rect(i * 6, 0, i * 6 + 5, 79, tone[i]); p.Rect(i * 6, 0, i * 6, 79, 0x202326); }
            p.Rect(7, 7, 13, 72, 0x1B1D20); for (int k = 0; k < 4; k++) p.Rect(8, 8 + k * 16, 12, 8 + k * 16 + 15, new uint[] { 0xC4D7E0, 0xA6C0CD, 0x89A7B9, 0x6F8C9F }[k]);
            for (int y = 8; y < 72; y++) for (int x = 8; x < 13; x++) if ((x + y / 2) % 22 < 4) p.Rect(x, y, x, y, 0xE4EEF2);
            p.Rect(29, 28, 30, 57, 0xC6CACD); p.Rect(31, 28, 31, 57, 0x17191B); p.Rect(29, 27, 30, 27, 0xE8EBED);
            p.Map((x, y, c) => y < 2 ? Mul(c, 0.72f) : c);
            return p.px;
        }

        public static void Pictures(List<string> log)
        {
            Material Src(string path) => AssetDatabase.LoadAssetAtPath<Material>(path); Texture2D Tex(Material m) => m.GetTexture("_BaseMap") as Texture2D;
            var spec = AssetDatabase.LoadAssetAtPath<ModernHouseSpec>(PixelAssetUtil.ModelFolder + "/Detail3/House04_C3_Spec.asset");
            Material plaster = spec.renderMaterial, glass = WindowKit.SmallGlass, frame = WindowKit.SmallFrame, door = Src($"{Sample4Scene.MatFolder}/M_S4E_HouseDoor.mat");
            void Save(string key, string file, Material src, Color32[] px, int w, int h)
            {
                string tp = $"{Sample4Scene.TexFolder}/{file}.png"; Sample4Scene.WritePng(px, w, h, tp, Tex(src));
                var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, MatPath(key)); } else m.CopyPropertiesFromMaterial(src);
                m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m);
            }
            Save("WallWhite", "wall_modern_white", plaster, Plaster(White), 64, 96); Save("WallBlack", "wall_modern_black", plaster, Plaster(Black), 64, 96); Save("Tile", "tile_modern", plaster, Tiles(Tile), 128, 128);
            Save("Wide1", "window_modern_wide1", glass, Living(log), 96, 80); Save("Wide2", "window_modern_wide2", glass, Dining(log), 96, 80); Save("Strip", "window_modern_strip", glass, Kitchen(log), 96, 28); Save("Slit", "window_modern_slit", glass, Stairs(log), 24, 80);
            foreach (var (key, p) in new[] { ("Wide", Wide), ("Strip", Strip), ("Slit", Slit) })
                Save("Frame" + key, "windowframe_modern_" + key.ToLower(), frame, WindowKit.Frame(p, Pic.C(0x4C5056), Pic.C(0x34373B), Pic.C(0x232528), Pic.C(0x17191B)), p.w, p.h);
            Save("Door", "door_modern_black", door, DoorPic(), 36, 80);
        }
    }
}
