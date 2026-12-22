using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-23（指示：街へ広げる その1）：海辺の町の、広場の西の区画の建物を、決まった作り（BuildingRules・部品の辞書）で作る。
    /// - カフェ＝決定版のカフェ、住宅 W06＝決定版のモダンな家（どちらも今ある Prefab をそのまま使う）。ここで作るのは、パン屋・花屋・店舗ビル（レンガの店 2-2 の数字）と、住宅 W05（今の見た目の家 2-3 の数字。塗り壁・赤茶の屋根）。
    /// - 大きさ・窓と入口の位置は、今の建物の設定値から読む。作りの数字は BuildingRules から読む（足した数字はない）。色は、今の建物の絵の色。
    /// - 絵：店の窓 3枚と枠 3枚、店舗ビルの自動ドア・コンクリートの壁、日よけ 2枚、塗り壁、赤茶の瓦。どれも今の絵を読んで、決まり（1つの材料は1個ごとに1色、枠とガラスを分ける、ガラスの明るさ）で直す。元の絵は変えない。
    /// メニュー「PixelCity > 建物の仕組み > 広場の区画の建物を作る（12-23）」。
    /// </summary>
    public static class KitTownBuildings
    {
        const float Dot = BuildingRules.Dot;
        public const string Bakery = "Shop02a_Kit", Flower = "Shop02b_Kit", Books = "Shop03_Kit", HouseRender = "House01_RedBrown_Render_Kit";
        public static readonly string[] Names = { Bakery, Flower, Books, HouseRender };
        /// <summary>2026-12-23（その3）：広場の区画の分と、残りの23棟の分（KitTownHouses）。</summary>
        public static IEnumerable<string> All => Names.Concat(KitTownHouses.Names);

        [MenuItem("PixelCity/建物の仕組み/広場の区画の建物を作る（12-23）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() { var log = new List<string>(); Pictures(log); foreach (var n in Names) log.Add(BuildingKit.Build(Def(n))); log.Add(KitTownHouses.BuildAll()); return string.Join("\n", log); }

        public static BuildingDef Def(string name) => name switch
        {
            Bakery => ShopDef(name, "パン屋", "Shop02a_C3", "Bakery", "AwningGreen"),
            Flower => ShopDef(name, "花屋", "Shop02b_C3", "Flower", "AwningNavy"),
            Books => ShopDef(name, "店舗ビル", "Shop03_C3", "Books", null),
            HouseRender => HouseDef(name),
            _ => KitTownHouses.Def(name),
        };

        internal static string MatPath(string key) => $"{Sample4Scene.MatFolder}/M_Kit_{key}.mat";
        internal static Material Mat(string key) { var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) throw new InvalidOperationException("材質がない（KitTownBuildings.Pictures を先に）: " + key); return m; }
        internal static Material S4(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Sample4Scene.MatFolder}/{name}.mat");
        internal static string SpecPath(string prefab) => $"{PixelAssetUtil.ModelFolder}/Detail3/{prefab}_Spec.asset";

        // ---- 定義 ----

        /// <summary>陸屋根の店：レンガの店（2-2）の数字。店舗ビルは、同じ数字で、壁だけコンクリート・3階・日よけなし。屋上の低い箱は、点検の口にする（商店と同じ）。</summary>
        static BuildingDef ShopDef(string name, string label, string src, string win, string awning)
        {
            var c3 = CornerC3.Materials(); var r = BuildingRules.BrickShop;
            var d = DecidedBuildings.Flat(name, label, SpecPath(src), r, c3, out var s, x => { foreach (var b in x.roofBoxes) if (!b.brick) b.hatch = true; });
            bool books = win == "Books";
            if (books) d.mats[WallKit.Wall] = Mat("ConcreteWall");
            d.mats[WallKit.Door] = books ? Mat("DoorAuto") : S4("M_S4B_Door"); // パン屋・花屋の扉は、商店と元の絵が同じ
            d.mats[WallKit.ShopWindow] = Mat(win + "_ShopWindow"); if (awning != null) d.mats[WallKit.Awning] = Mat(awning);
            d.frames.Add((CafeOpeningKind.ShopWindow, ShopWin(win), Mat(win + "_Frame")));
            d.small = () => CornerC3.CafeParts(s, name, c3, false, false); // 雨だれと花台（今の建物にある物）。換気口は部品の辞書
            d.service = WallSide.Back;
            return d;
        }

        /// <summary>住宅：今の見た目の家（2-3）の数字。壁は塗り壁、屋根は赤茶の瓦（今の W05 の色）。</summary>
        static BuildingDef HouseDef(string name)
        {
            var d = DecidedBuildings.HouseDef(name, BuildingRules.WoodHouse); d.label = "住宅（塗り壁・赤茶の屋根）";
            d.mats[WallKit.Wall] = Mat("RenderWall"); d.mats[WallKit.Roof] = Mat("RoofRedBrown"); return d;
        }

        /// <summary>店の窓（96×64）の枠の位置：外の枠 6、縦の桟 3 が2本、下の枠と腰。3枚とも同じ割り付けの絵（パン屋だけ、下の枠が1列上）。</summary>
        static WindowKit.Pattern ShopWin(string key) => new WindowKit.Pattern { w = 96, h = 64, left = 6, top = 6, right = 90, bottom = key == "Bakery" ? 47 : 48, mullions = new[] { (32, 35), (61, 64) }, solidBottom = true };

        // ---- 絵 ----

        internal static Color32 C(uint v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        internal static Color32[] Read(Material m, out Texture2D tex) { tex = m.GetTexture("_BaseMap") as Texture2D; return LookTestP4Builder.ReadPixels(tex); }

        internal static void Save(string key, Material src, Color32[] px, int w, int h, List<string> log, string note = "", bool white = false)
        {
            var like = src.GetTexture("_BaseMap") as Texture2D; string tp = $"{Sample4Scene.TexFolder}/kit_{key.ToLower()}.png";
            Sample4Scene.WritePng(px, w, h, tp, like);
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath(key)); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, MatPath(key)); } else m.CopyPropertiesFromMaterial(src);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp)); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); /* 写し元の絵が残ると、Unity が保存のたびに直しにくる */ if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); if (white) m.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(m);
            log.Add($"絵 kit_{key.ToLower()}.png（{w}×{h}）：色 {Sample4Shop.Colors(px)}{(note == "" ? "" : "、" + note)}");
        }

        public static void Pictures(List<string> log)
        {
            CafeSpec Shop(string n) => AssetDatabase.LoadAssetAtPath<CafeSpec>(SpecPath(n)); var a = Shop("Shop02a_C3"); var b = Shop("Shop02b_C3"); var o = Shop("Shop03_C3");
            Window("Bakery", a.shopWindowMaterial, C(0xFDF5DB), C(0xE9D7B1), C(0xC1AE8B), C(0x7D6B51), log);
            Window("Flower", b.shopWindowMaterial, C(0x6F926F), C(0x3A5A40), C(0x28412E), C(0x162119), log);
            Window("Books", o.shopWindowMaterial, C(0x7483AA), C(0x394566), C(0x29334E), C(0x14192A), log);
            Awning("AwningGreen", a.awningMaterial, log); Awning("AwningNavy", b.awningMaterial, log);
            { var px = Read(o.doorMaterial, out var t); Save("DoorAuto", o.doorMaterial, AutoDoor(px, t.width, t.height), t.width, t.height, log); }
            { var px = Read(o.wallMaterial, out var t); Save("ConcreteWall", o.wallMaterial, Panels(px, t.width, t.height), t.width, t.height, log, "型枠の板 64×32 ごとに1色"); }
            var h = AssetDatabase.LoadAssetAtPath<HouseSpec>(SpecPath("House01_C3_RedBrown_Render"));
            { var px = Read(h.wallMaterial, out _); Save("RenderWall", h.wallMaterial, Plaster(px), 64, 96, log, "塗り壁（継ぎ目のない1色、上下に弱い4段）"); }
            { var px = Read(h.roofMaterial, out var t); Save("RoofRedBrown", h.roofMaterial, Sample4HouseE.Slates(px, t.width, t.height), t.width, t.height, log); }
        }

        /// <summary>店の窓：ガラスの絵（枠を外して、決まりの明るさ 147 に。色を 22 にまとめる）と、枠の絵（今の枠の4色で引き直す。腰に、はめ板 2枚）。</summary>
        static void Window(string key, Material src, Color32 L, Color32 M, Color32 D, Color32 K, List<string> log)
        {
            var px = Read(src, out var t); var p = ShopWin(key);
            var g = WindowKit.Glass(px, p, BuildingRules.BrickShop.glassLum, out float before, out float after, out float gamma);
            g = Sample4Shop.Generic(g, p.w, p.h, 22, false, 3, false);
            Save(key + "_ShopWindow", src, g, p.w, p.h, log, $"ガラスの明るさ {before:F0} → {after:F0}（γ{gamma:F2}）");
            var f = WindowKit.Frame(p, L, M, D, K); int y0 = p.bottom + 4;
            foreach (var (x0, x1) in new[] { (5, 45), (50, 90) }) { Rect(f, p.w, p.h, x0, y0, x1, y0, K); Rect(f, p.w, p.h, x0, y0, x0, 59, K); Rect(f, p.w, p.h, x0 + 1, 59, x1, 59, L); Rect(f, p.w, p.h, x1, y0 + 1, x1, 59, L); }
            Save(key + "_Frame", S4("M_S4E_ShopFrame_ShopWindow"), f, p.w, p.h, log);
        }

        /// <summary>左上から数えた画素（両端を含む）。</summary>
        internal static void Rect(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[(h - 1 - y) * w + x] = c; }

        /// <summary>日よけ：縦の列ごとに1色（布の色かクリーム。カフェの日よけと同じ考え方）。</summary>
        static void Awning(string key, Material src, List<string> log)
        {
            var px = Read(src, out var t); int w = t.width, h = t.height; bool Cream(Color32 c) => c.r > c.b + 20 && Sample4Shop.Lum(c) > 150f;
            Color32 Mid(bool cream) { var l = px.Where(c => Cream(c) == cream).OrderBy(Sample4Shop.Lum).ToList(); return l[l.Count / 2]; }
            Color32 a = Mid(true), b = Mid(false); var o = new Color32[px.Length];
            for (int x = 0; x < w; x++) { int n = 0; for (int y = 0; y < h; y++) if (Cream(px[y * w + x])) n++; for (int y = 0; y < h; y++) o[y * w + x] = n * 2 > h ? a : b; }
            Save(key, src, o, w, h, log);
        }

        /// <summary>自動ドア（48×64）：欄間・左右のガラスの中だけで色をまとめ、金属の枠は4色で引き直す。</summary>
        static Color32[] AutoDoor(Color32[] src, int w, int h)
        {
            var px = (Color32[])src.Clone(); Color32 L = C(0xC1CAC8), M = C(0xA5A7A7), D = C(0x828882), K = C(0x2E3134); void R(int x0, int y0, int x1, int y1, Color32 c) => Rect(px, w, h, x0, y0, x1, y1, c);
            void Glass(int x0, int y0, int x1, int y1, int k)
            {
                int gw = x1 - x0 + 1, gh = y1 - y0 + 1; var g = new Color32[gw * gh];
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) g[(gh - 1 - y) * gw + x] = src[(h - 1 - (y0 + y)) * w + x0 + x];
                g = Sample4Shop.Generic(g, gw, gh, k, false, 4, false);
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) px[(h - 1 - (y0 + y)) * w + x0 + x] = g[(gh - 1 - y) * gw + x];
            }
            Glass(3, 3, 44, 9, 4); Glass(3, 13, 22, 60, 9); Glass(26, 13, 44, 60, 9);
            R(0, 0, 47, 0, L); R(0, 1, 47, 1, M); R(0, 2, 47, 2, K); R(0, 1, 0, 63, L); R(1, 1, 1, 63, M); R(2, 2, 2, 60, K); R(45, 2, 45, 60, L); R(46, 1, 46, 63, M); R(47, 1, 47, 63, D);
            R(3, 10, 44, 10, L); R(3, 11, 44, 11, M); R(3, 12, 44, 12, K); R(23, 13, 23, 60, L); R(24, 13, 24, 60, M); R(25, 13, 25, 60, K);
            R(2, 61, 45, 61, L); R(1, 62, 46, 62, M); R(0, 63, 47, 63, D);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float f = y >= h - 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f; if (f < 1f) px[y * w + x] = Sample4Shop.Mul(px[y * w + x], f); } // くぼみの暗さ（商店と同じ）
            return px;
        }

        /// <summary>コンクリートの壁（128×128）：型枠の板（64×32。今の絵と同じ割り付け）1枚を1色・4段、目地は1列（いちばん暗い色×0.7）。穴・しみ・点は描かない。板ごとの明るさの順は、今の絵から。</summary>
        static Color32[] Panels(Color32[] px, int w, int h)
        {
            const int pw = 64, ph = 32; int nx = w / pw, ny = h / ph; var mean = new Vector3[nx * ny]; float[] tone = { 0.93f, 0.975f, 1.01f, 1.05f };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = px[y * w + x]; mean[y / ph * nx + x / pw] += new Vector3(c.r, c.g, c.b) / (pw * ph); }
            var all = Vector3.zero; foreach (var m in mean) all += m / mean.Length;
            var order = Enumerable.Range(0, mean.Length).OrderBy(i => mean[i].sqrMagnitude).ToList(); Color32 Col(float f) => new Color32((byte)Mathf.Min(255, all.x * f), (byte)Mathf.Min(255, all.y * f), (byte)Mathf.Min(255, all.z * f), 255);
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y * w + x] = x % pw == 0 || y % ph == 0 ? Col(tone[0] * BuildingRules.BrickShop.jointDark) : Col(tone[order.IndexOf(y / ph * nx + x / pw) * 4 / mean.Length]);
            return o;
        }

        /// <summary>塗り壁（64×96。1階分）：モダンな家と同じ描き方（1色と、下ほど暗い弱い4段）。目地はなし。基礎の高さ 16 に合わせて、段の始まりをずらす。</summary>
        static Color32[] Plaster(Color32[] src)
        {
            var l = src.OrderBy(Sample4Shop.Lum).ToList(); var c = l[l.Count / 2]; var px = new Color32[64 * 96];
            for (int y = 0; y < 96; y++) { int t = (y - 16 + 96) % 96; float f = t < 6 ? 0.88f : t < 18 ? 0.94f : t < 48 ? 0.975f : 1f; for (int x = 0; x < 64; x++) px[y * 64 + x] = Sample4Shop.Mul(c, f); }
            return px;
        }
    }
}
