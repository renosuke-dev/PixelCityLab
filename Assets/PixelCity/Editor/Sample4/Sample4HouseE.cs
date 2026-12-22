using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 商店の作り（E1）を、3棟目（住宅。切妻の屋根・板張り）に当てた版：House01_S4E。A は標準の街の住宅（灰青の屋根×板張り。変えない）。比べるためだけ。
    /// - 2026-12-18：壁・屋根まわり・小物・部品を作る処理は、建物の作りの仕組み（Editor/BuildingKit）へ移した。ここに残したのは、E と K1〜KG の版ごとに変える数字（V）と、住宅の絵（板張り・瓦・扉）。
    ///   決まりの数字は BuildingRules.WoodHouse（角の板は K1、玄関は G2 の数字）。V の既定の値は、決まる前の E の数字（角の板 12・出3、へこみ 24、枠なし）。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 住宅の E を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4HouseE
    {
        public const string NameA = "House01_C3_BlueGray_Wood", Name = "House01_S4E";
        const string SrcSpec = PixelAssetUtil.ModelFolder + "/Detail3/" + NameA + "_Spec.asset";

        /// <summary>版ごとに変える数字（2026-12-17。既定の値は E）。pilW・pilP：角の板の幅・出（幅 0 なら付けない）。corner・belt：角の板の色、帯（階の境・妻の三角の下）の色。doorRecess：入口のへこみ。doorFrame：扉の枠を形にして、壁の面の近くへ出す（窓 W4 と同じ、面から 1・厚み 3。幅 2）。</summary>
        public sealed class V
        {
            public string name, shortName, label; public float pilW = 12, pilP = 3, doorRecess = 24; public uint corner = BuildingRules.WoodHouse.trimRgb, belt = BuildingRules.WoodHouse.trimRgb; public bool doorFrame;
            /// <summary>2026-12-18：住宅の決まり（BuildingRules.WoodHouse）の写しに、この版の数字を入れる。</summary>
            public BuildingRules Rules => BuildingRules.WoodHouse.With(r => { r.cornerW = pilW; r.cornerP = pilP; r.doorRecess = doorRecess; if (!doorFrame) r.doorFrameW = 0f; });
        }

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/住宅の E を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>(); var src = AssetDatabase.LoadAssetAtPath<HouseSpec>(SrcSpec);
            Picture(src.wallMaterial, "HouseWall", "wall_wood_s4e", Planks, log); Picture(src.roofMaterial, "HouseRoof", "roof_slate_s4e", Slates, log); Picture(src.doorMaterial, "HouseDoor", "door_house_s4e", DoorPic, log);
            log.Add(BuildingKit.Count(NameA)); log.Add(Build(new V { name = Name }));
            return string.Join("\n", log);
        }

        /// <summary>1つの版の定義（2026-12-18：形・小物・部品は、建物の作りの仕組み〔DecidedBuildings.HouseDef〕で作る）。</summary>
        public static BuildingDef Def(V v) => DecidedBuildings.HouseDef(v.name, v.Rules, v.corner, v.belt);
        public static string Build(V v) => BuildingKit.Build(Def(v));

        // ---- 絵（1つの材料は、1個・1枚ごとに1色。継ぎ目の線は、いちばん暗い色×0.7） ----

        static Material Picture(Material src, string key, string file, Func<Color32[], int, int, Color32[]> paint, List<string> log)
        {
            var tex = src.GetTexture("_BaseMap") as Texture2D; var px = LookTestP4Builder.ReadPixels(tex);
            return Sample4ShopE.Save(key, file, src, paint(px, tex.width, tex.height), tex, log, $"元は {Sample4Shop.Colors(px)}色");
        }

        static readonly Color32 Joint = new Color32(255, 0, 255, 255);

        /// <summary>継ぎ目の列を印（Joint）で塗ってから、商店のレンガと同じ塗り分け（Sample4Shop.Blocks）に渡し、継ぎ目の縦の線も、横の線と同じ暗い色にする。</summary>
        static Color32[] Paint(Color32[] px, int w, int h, int course, Func<int, int[]> joints, int hiEvery, float hiMix)
        {
            var m = (Color32[])px.Clone(); var row = new bool[h]; for (int y = 0; y < h; y++) row[y] = y % course == 0;
            for (int c = 0; c < h / course; c++) foreach (int x in joints(c)) for (int y = 1; y < course; y++) m[(c * course + y) * w + x] = Joint;
            var o = Sample4Shop.Blocks(m, w, h, row, p => p.r == 255 && p.g == 0 && p.b == 255, BuildingRules.WoodHouse.tones, hiEvery, hiMix, 0f, true);
            var line = o[0]; // 横の継ぎ目の行の色（いちばん暗い色×0.7）
            for (int i = 0; i < o.Length; i++) if (o[i].r == 255 && o[i].g == 0 && o[i].b == 255) o[i] = line;
            return o;
        }

        /// <summary>板張り（128×128。板の幅 8、継ぎ目は各段の下の1列）：縦の継ぎ目の位置は元の絵から読む（明るい列のとなりの暗い列）。1段に1本しかないので、もう1本を足し、板1枚を 48〜80ドットにする。灰色の板がある段は、絵の端で色が変わるので、そこを2本目にする。上の明るい列は 3枚に1枚・半分（レンガと同じ）。</summary>
        static Color32[] Planks(Color32[] px, int w, int h) => Paint(px, w, h, 8, c =>
        {
            var m = new float[w]; var hue = new float[w];
            for (int x = 0; x < w; x++) for (int y = 1; y < 8; y++) { var p = px[(c * 8 + y) * w + x]; m[x] += Sample4Shop.Lum(p); hue[x] += p.r - p.b; }
            int j = Enumerable.Range(1, w - 1).OrderByDescending(x => m[x - 1] - m[x]).First();
            bool gray = Mathf.Abs(hue.Take(j).DefaultIfEmpty().Average() - hue.Skip(j + 1).DefaultIfEmpty().Average()) > 100f;
            return new[] { j, gray ? 0 : (j + 48 + 16 * (c * 5 % 3)) % w };
        }, BuildingRules.WoodHouse.hiEvery, BuildingRules.WoodHouse.hiMix);

        /// <summary>屋根の瓦（256×256。1段 16、1枚 32。半枚ずつずらす）：1枚1色 4段。明るい列は付けない（瓦の端は、形の段と縁の線で出るため）。</summary>
        internal static Color32[] Slates(Color32[] px, int w, int h) => Paint(px, w, h, 16, c =>
        {
            float D(int off) { float s = 0f; for (int x = off; x < w; x += 32) for (int y = 2; y < 14; y++) s += Sample4Shop.Lum(px[(c * 16 + y) * w + x]); return s; }
            int o = D(0) < D(16) ? 0 : 16; return Enumerable.Range(0, w / 32).Select(k => k * 32 + o).ToArray();
        }, int.MaxValue, 1f);

        /// <summary>玄関の扉（32×64）：枠・欄間のガラス・木の部分・金物を先に分け、それぞれを元の絵の位置に、元の絵の色で引き直す（カフェの扉と同じ考え方）。</summary>
        static Color32[] DoorPic(Color32[] src, int w, int h)
        {
            Color32 C(uint v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
            Color32 cream = C(0xF2DEB9), L = C(0xA6704E), M = C(0x714026), D = C(0x5E3723), K = C(0x342217), brass = C(0xA2752E), gold = C(0xD7A44D), iron = C(0x2B2826), gl = C(0x8BABBF), gd = C(0x5C7387);
            var px = new Color32[w * h]; void Rect(int x0, int y0, int x1, int y1, Color32 c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[(h - 1 - y) * w + x] = c; }
            Rect(0, 0, 31, 63, cream); Rect(1, 1, 30, 62, K); Rect(2, 2, 29, 7, gd);                                        // 枠、欄間のガラス
            for (int y = 2; y <= 7; y++) { Rect(2 + 0, y, 11 - y, y, gl); Rect(20 - y, y, 25 - y, y, gl); }                  // 空の映り込み（斜めの帯2本。元の絵と同じ向き）
            Rect(2, 9, 29, 58, M); Rect(2, 9, 29, 9, L);                                                                   // 扉の板（上の縁は明るい線）
            foreach (var (x0, y0, x1, y1) in new[] { (5, 11, 14, 30), (17, 11, 27, 30), (5, 38, 14, 56), (17, 38, 27, 56) }) // はめ板：上と左は暗い線、下と右は明るい線、中は1色
            { Rect(x0, y0, x1, y1, D); Rect(x0, y0, x1, y0, K); Rect(x0, y0, x0, y1, K); Rect(x0 + 1, y1, x1, y1, L); Rect(x1, y0 + 1, x1, y1, L); }
            Rect(10, 33, 21, 35, brass); Rect(10, 33, 21, 33, gold); Rect(28, 31, 29, 33, gold); Rect(28, 34, 29, 34, K);       // 郵便の口、取っ手
            Rect(1, 13, 3, 17, iron); Rect(1, 43, 3, 47, iron); Rect(2, 60, 29, 62, brass); Rect(2, 60, 29, 60, gold);          // 蝶番、足元の金の板
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float f = y >= h - 2 ? 0.72f : x == 0 || x == w - 1 ? 0.86f : 1f; if (f < 1f) px[y * w + x] = Sample4Shop.Mul(px[y * w + x], f); } // くぼみの暗さ（商店と同じ）
            return px;
        }
    }
}
