using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 32棟の標準の街（2026-12-08 まとめ作業 塊B。指示 Docs/指示_Phase2_まとめ作業_本人不在_20261207.md）の配置。
    /// 住宅20（H1 住宅01の色違い9通り、H2×3、H3×2、H4×2、S5 アパート×4）、商業8（S1 カフェ、S2 パン屋×2・花屋×2、S3×2、S4）、工場4（F1×2、F2×2）。
    /// マップ 29.875×29.625（約120m×119m）。区画は4列×4行。道路は南北3本（A・B・C）、東西3本（S・M・N）。
    /// 列 C1〜C4（西から）：C1 x 0〜3.5（住宅、1棟の幅）、C2 6.625〜12.875（中心：カフェの区画）、C3 16.0〜22.0（店の区画と住宅）、C4 25.125〜29.875（工場の列）。
    /// 行 R1〜R4（北から）：R1 z 26.125〜29.625（片側の住宅）、R2 17.0〜23.0（両側の住宅）、R3 6.625〜13.875（商業の中心）、R4 0〜3.5（片側の住宅、公園）。
    /// 区画の大きさは、建物の大きさから決めた（報告の「区画ごとの計算」）。
    /// 信号機：A×S（カフェの角）と B×S（店の区画の角）。ほかの7つの交差点は、東西の道路を優先にし、南北の道路の側に一時停止。左側通行。
    /// 住宅は、区画の辺ごとに建物の範囲（Prefab のメッシュ）から間を等しく分けて並べ、玄関から歩道への通路、表の柵か生け垣、家どうしの境、木を同じ規則で置く。
    /// </summary>
    public class StandardTownLayout : TownLayoutBase
    {
        public override string Prefix => "StandardTown";
        public override string ScenePath => "Assets/PixelCity/Scenes/StandardTown_20261208.unity"; // 2026-12-09 塊D：標準を入れ替えたので、前の標準の名前に移した
        public override string Title => "標準の街（32棟）";
        public override float Width => 29.875f;
        public override float Depth => 29.625f;
        public override Vector2 GroundMin => new Vector2(-55f, -55f);
        public override Vector2 GroundMax => new Vector2(85f, 85f);
        public override float[] RoadX => new[] { 5.0625f, 14.4375f, 23.5625f };
        public override float[] RoadZ => new[] { 5.0625f, 15.4375f, 24.5625f };
        public override Vector2[] Signals => new[] { new Vector2(5.0625f, 5.0625f), new Vector2(14.4375f, 5.0625f) };
        public override Vector3 CafePosition => new Vector3(7.90625f, 0f, 8.28125f);
        public override float OverviewDistance => 108f;
        public override bool HasEffects => true;
        public override bool UsesTownSun => true;
        /// <summary>L1 は街の中心（地面の高さ）を見る。</summary>
        public override Vector3 OverviewFocusOffset => new Vector3(Width * 0.5f, 0f, Depth * 0.5f) - HomeFocus;

        // ---- 区画 ----
        static readonly float[] X0 = { 0f, 6.625f, 16.0f, 25.125f }, X1 = { 3.5f, 12.875f, 22.0f, 29.875f };
        static readonly float[] Z0 = { 26.125f, 17.0f, 6.625f, 0f }, Z1 = { 29.625f, 23.0f, 13.875f, 3.5f };
        public static Rect Block(int c, int r) => Rect.MinMaxRect(X0[c], Z0[r], X1[c], Z1[r]);
        static string BlockName(int c, int r) => $"C{c + 1}R{r + 1}";

        public override (string name, float x, float z)[] BlockLabels
        {
            get
            {
                string[,] kind =
                {
                    { "住宅", "住宅", "住宅", "工場（倉庫）" },
                    { "住宅", "住宅", "住宅", "工場" },
                    { "住宅", "商業（中心）", "商業", "工場" },
                    { "住宅", "公園とアパート", "住宅", "工場（倉庫）" },
                };
                var list = new List<(string, float, float)>();
                for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) { var b = Block(c, r); list.Add(($"{BlockName(c, r)} {kind[r, c]}", b.center.x, b.yMax - 0.35f)); }
                return list.ToArray();
            }
        }

        // ---- 建物の並べ方 ----
        public class Lot
        {
            public string label, prefab; public float yaw; public Vector3 pos; public Rect fp; public Rect block; public char face;
            public bool house; public float door, pathWidth; public Rect path; public float lotStart, lotEnd; public int index;
            public NaturePlacement Placement => new NaturePlacement { label = label, prefab = prefab, position = pos, yaw = yaw, scale = 1f };
        }

        /// <summary>玄関の中心（建物の表の面に沿った、Prefab の原点からのずれ。表から見て右が +）と、通路の幅。前回の標準の街の通路の位置から求めた。</summary>
        static (float door, float width) Door(string prefab)
        {
            if (prefab.StartsWith("House01")) return (-0.5f, 0.25f);
            if (prefab.StartsWith("House02")) return (-0.25f, 0.25f);
            if (prefab.StartsWith("House03")) return (-0.375f, 0.25f);
            if (prefab.StartsWith("House04")) return (-0.875f, 0.25f);
            if (prefab.StartsWith("Apartment05")) return (0.09375f, 0.5f);
            return (0f, 0f);
        }

        static Rect LocalFp(string prefab, float yaw)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            if (go == null) throw new System.Exception("Prefab がありません: " + prefab);
            return StandardTownBuilder.LocalFootprint(go, yaw);
        }

        /// <summary>
        /// 区画 (c, r) の南の辺（face 'S'：表が南、yaw 0）か北の辺（'N'：表が北、yaw 180）に、建物を西から順に並べる。
        /// align：'s' 間を等しく分ける（住宅）、'p' 詰めて中央に（店。すき間0.06）、'w' 詰めて西に寄せる、'e' 東に寄せる。setback：区画の端（歩道の外の端）から建物の表まで。
        /// </summary>
        static void Row(List<Lot> lots, int c, int r, char face, char align, float setback, params (string label, string prefab)[] items)
        {
            var b = Block(c, r);
            float yaw = face == 'S' ? 0f : 180f;
            var fps = items.Select(i => LocalFp(i.prefab, yaw)).ToList();
            float total = fps.Sum(f => f.width), L = b.width, x;
            float gap = align == 's' ? (L - total) / (items.Length + 1) : align == 'p' ? 0.06f : 0.4f;
            if (align == 's') x = b.xMin + gap;
            else if (align == 'p') x = b.xMin + (L - total - gap * (items.Length - 1)) * 0.5f;
            else if (align == 'w') x = b.xMin + 0.25f;
            else x = b.xMax - 0.25f - total - gap * (items.Length - 1);
            var row = new List<Lot>();
            for (int i = 0; i < items.Length; i++)
            {
                var f = fps[i];
                float px = x - f.xMin, pz = face == 'S' ? b.yMin + setback - f.yMin : b.yMax - setback - f.yMax;
                var (d, pw) = Door(items[i].prefab);
                var lot = new Lot
                {
                    label = items[i].label, prefab = items[i].prefab, yaw = yaw, pos = new Vector3(px, 0f, pz), block = b, face = face,
                    fp = Rect.MinMaxRect(px + f.xMin, pz + f.yMin, px + f.xMax, pz + f.yMax), house = pw > 0f, pathWidth = pw, index = lots.Count,
                };
                lot.door = face == 'S' ? px + d : px - d;
                if (lot.house)
                    lot.path = face == 'S' ? Rect.MinMaxRect(lot.door - pw * 0.5f, b.yMin, lot.door + pw * 0.5f, lot.fp.yMin + 0.06f)
                                           : Rect.MinMaxRect(lot.door - pw * 0.5f, lot.fp.yMax - 0.06f, lot.door + pw * 0.5f, b.yMax);
                row.Add(lot); lots.Add(lot);
                x += f.width + gap;
            }
            // 敷地の左右の境：となりの建物とのあいだの中点。端の建物は、区画の端（寄せた並びでは、建物の外0.35）
            for (int i = 0; i < row.Count; i++)
            {
                row[i].lotStart = i > 0 ? (row[i - 1].fp.xMax + row[i].fp.xMin) * 0.5f : align == 'e' ? row[i].fp.xMin - 0.35f : b.xMin;
                row[i].lotEnd = i + 1 < row.Count ? (row[i].fp.xMax + row[i + 1].fp.xMin) * 0.5f : align == 'w' ? row[i].fp.xMax + 0.35f : b.xMax;
            }
        }

        /// <summary>1棟を、区画の中の指定の位置へ。fx・fz：区画の中で、建物の範囲をどこに置くか（0＝西・南の端、1＝東・北の端、0.5＝中央）。inset：端からの距離。</summary>
        static void Place(List<Lot> lots, int c, int r, string label, string prefab, float yaw, float fx, float fz, float inset)
        {
            var b = Block(c, r); var f = LocalFp(prefab, yaw);
            float x = Mathf.Lerp(b.xMin + inset, b.xMax - inset - f.width, fx) - f.xMin;
            float z = Mathf.Lerp(b.yMin + inset, b.yMax - inset - f.height, fz) - f.yMin;
            lots.Add(new Lot { label = label, prefab = prefab, yaw = yaw, pos = new Vector3(x, 0f, z), block = b, fp = Rect.MinMaxRect(x + f.xMin, z + f.yMin, x + f.xMax, z + f.yMax), index = lots.Count });
        }

        static void At(List<Lot> lots, int c, int r, string label, string prefab, float yaw, float x, float z)
        {
            var f = LocalFp(prefab, yaw);
            lots.Add(new Lot { label = label, prefab = prefab, yaw = yaw, pos = new Vector3(x, 0f, z), block = Block(c, r), fp = Rect.MinMaxRect(x + f.xMin, z + f.yMin, x + f.xMax, z + f.yMax), index = lots.Count });
        }

        /// <summary>建物32棟の置き方。住宅の色違いは、同じ形で同じ色の家が隣どうしにならないように選んだ。</summary>
        public List<Lot> Lots()
        {
            var lots = new List<Lot>();
            const float house = 0.3f, apt = 0.25f, shop = 0.1f;
            // R1（北の端。表は南の道路 N）
            Row(lots, 0, 0, 'S', 's', house, ("H3 L字の2階建て（灰青×板張り）", "House03"));
            Row(lots, 1, 0, 'S', 's', house, ("H1 住宅01（赤茶×白い塗り壁）", "House01_RedBrown_Render"), ("H1 住宅01（緑灰×板張り）", "House01_GreenGray_Wood"));
            Row(lots, 2, 0, 'S', 's', apt, ("S5 アパート", "Apartment05"), ("H1 住宅01（灰青×白い塗り壁）", "House01_BlueGray_Render"));
            Place(lots, 3, 0, "F2 倉庫（表は西の道路 C）", "Warehouse02", 90f, 0f, 0.5f, 0.12f);
            // R2（両側。南の列は道路 M へ、北の列は道路 N へ表を向ける）
            Row(lots, 0, 1, 'S', 's', house, ("H1 住宅01（赤茶×板張り）", "House01_RedBrown_Wood"));
            Row(lots, 0, 1, 'N', 's', house, ("H2 平屋（緑灰×板張り）", "House02_GreenGray_Wood"));
            Row(lots, 1, 1, 'S', 's', house, ("H1 住宅01（見本：灰青×レンガ）", "House01"), ("H4 モダンな家", "House04"));
            Row(lots, 1, 1, 'N', 's', house, ("H1 住宅01（緑灰×レンガ）", "House01_GreenGray_Brick"), ("S5 アパート", "Apartment05"));
            Row(lots, 2, 1, 'S', 's', house, ("H1 住宅01（緑灰×白い塗り壁）", "House01_GreenGray_Render"), ("H2 平屋（赤茶×白い塗り壁）", "House02"));
            Row(lots, 2, 1, 'N', 'e', apt, ("S5 アパート", "Apartment05"));
            Place(lots, 3, 1, "F1 煙突のあるレンガの工場（表は西の道路 C）", "Factory01", 90f, 0f, 0.5f, 0.06f);
            // R3（商業の中心。C1 は両側の住宅）
            Row(lots, 0, 2, 'S', 's', house, ("H1 住宅01（灰青×板張り）", "House01_BlueGray_Wood"));
            Row(lots, 0, 2, 'N', 's', house, ("H3 L字の色違い（赤茶×レンガ）", "House03_RedBrown_Brick"));
            At(lots, 1, 2, "S1 角のカフェ（信号機のある A×S の北東の角）", "Cafe01", 0f, CafePosition.x, CafePosition.z);
            At(lots, 1, 2, "S3 3階建ての店舗ビル（中心の区画の南東の角）", "Shop03", 0f, 11.40625f, 8.15625f);
            At(lots, 1, 2, "S4 平屋の大きな店（中心の区画の北。駐車場は西の道路 A の側）", "Shop04", 90f, 10.0f, 11.78125f);
            Row(lots, 2, 2, 'S', 'p', shop, ("S2 商店（パン屋）", "Shop02a"), ("S3 3階建ての店舗ビル", "Shop03"), ("S2 商店（花屋）", "Shop02b"));
            Row(lots, 2, 2, 'N', 'w', shop, ("S2 商店（花屋）", "Shop02b"), ("S2 商店（パン屋）", "Shop02a"));
            Place(lots, 3, 2, "F1 煙突のあるレンガの工場（表は西の道路 C。北が搬入の空き地）", "Factory01", 90f, 0f, 0f, 0.06f);
            // R4（南の端。表は北の道路 S）
            Row(lots, 0, 3, 'N', 's', house, ("H2 平屋（赤茶×白い塗り壁）", "House02"));
            Row(lots, 1, 3, 'N', 'e', apt, ("S5 アパート（西は公園）", "Apartment05"));
            Row(lots, 2, 3, 'N', 's', house, ("H4 モダンな家", "House04"), ("H1 住宅01（赤茶×レンガ）", "House01_RedBrown_Brick"));
            Place(lots, 3, 3, "F2 倉庫（表は西の道路 C）", "Warehouse02", 90f, 0f, 0.5f, 0.12f);
            return lots;
        }

        public override List<NaturePlacement> Buildings() => Lots().Select(l => l.Placement).ToList();

        /// <summary>配置の点検：建物どうしの重なり、区画からのはみ出し（4ドットまで許す）。空なら問題なし。</summary>
        public List<string> Check()
        {
            var lots = Lots(); var log = new List<string>();
            for (int i = 0; i < lots.Count; i++)
            {
                var a = lots[i];
                var b = a.block;
                if (a.fp.xMin < b.xMin - 0.04f || a.fp.xMax > b.xMax + 0.04f || a.fp.yMin < b.yMin - 0.04f || a.fp.yMax > b.yMax + 0.04f)
                    log.Add($"はみ出し：{a.label} 範囲 ({a.fp.xMin:F2},{a.fp.yMin:F2})-({a.fp.xMax:F2},{a.fp.yMax:F2}) 区画 ({b.xMin},{b.yMin})-({b.xMax},{b.yMax})");
                for (int j = i + 1; j < lots.Count; j++)
                    if (a.fp.Overlaps(lots[j].fp)) log.Add($"重なり：{a.label} と {lots[j].label}");
            }
            return log;
        }

        // ---- 車と人物（2026-12-08 まとめ作業 塊C。置くだけで、動かさない） ----
        /// <summary>
        /// 車10台。左側通行（東へ行く車は道路の北の車線、北へ行く車は西の車線）。信号機が赤の南北の道路では、停止線の手前で止まっている。
        /// 大きな店（S4）の駐車場に2台（白い線の枠の中、建物へ頭を向ける。床の上4ドット）、工場の空き地にトラック、パン屋の前にバン（車線の端に寄せて止める）、
        /// 東へ行くバス停にバス、住宅（C3R2 のアパート）の横の駐車場に1台。
        /// </summary>
        public override List<NaturePlacement> Vehicles()
        {
            float S = RoadZ[0], N = RoadZ[2], A = RoadX[0];
            return new List<NaturePlacement>
            {
                P("乗用車・白（道路 A を北へ。A×S の赤信号で、停止線の手前）", "Car01_White", A - 0.5f, 2.67f, 0f),
                P("乗用車・赤（道路 A を南へ。A×S の赤信号で、停止線の手前）", "Car01_Red", A + 0.5f, 7.5f, 180f),
                P("乗用車・青（道路 S を西へ。カフェと公園のあいだ）", "Car01_Blue", 11.2f, S - 0.5f, -90f),
                P("乗用車・銀（道路 N を東へ）", "Car01_Silver", 9.5f, N + 0.5f, 90f),
                P("乗用車・銀（S4 の駐車場・北の枠）", "Car01_Silver", 7.4f, 13.22f, 90f, 1f, Terrace),
                P("乗用車・赤（S4 の駐車場・南の枠）", "Car01_Red", 7.4f, 10.97f, 90f, 1f, Terrace),
                P("トラック（工場 C4R3 の搬入の空き地）", "Truck01", 27.5f, 12.85f, -90f),
                P("バン（パン屋の前。道路 S の北の車線の端に止める）", "Van01", 17.3f, S + 1f - 0.24f, 90f),
                P("バス（東へ行くバス停）", "Bus01", 27.3f, S + 1f - 0.33f, 90f),
                P("乗用車・白（C3R2 のアパートの横の駐車場）", "Car01_White", 17.1f, 21.9f, 0f),
            };
        }

        /// <summary>
        /// 人物10人（立った人8、座った人2）。向き（yaw）は体の向き：0＝北、90＝東、180＝南、−90＝西。
        /// 歩道、横断歩道の前、公園、バス停、店の入口の前。座った人は、カフェのテラスの椅子と、公園のベンチ。
        /// </summary>
        public override List<NaturePlacement> People()
        {
            var c = CafeShift; float t = Terrace;
            return new List<NaturePlacement>
            {
                P("年配の男性（西へ行くバス停で待つ）", "Person_Elder_A", 7.85f, 3.72f, 0f),
                P("男性（カフェの角で、道路 S の横断歩道を渡る前）", "Person_Man_A", 6.38f, 6.78f, 180f),
                P("女性（パン屋の入口の前）", "Person_Woman_A", 16.9f, 6.42f, 0f),
                P("子ども（道路 S の北の歩道を東へ）", "Person_Child_A", 11.0f, 6.33f, 90f),
                P("女性・色違い（公園の花壇のそば）", "Person_Woman_B", 8.95f, 2.45f, -90f),
                P("作業着の人（東へ行くバス停で待つ）", "Person_Worker_A", 26.85f, 6.4f, 180f),
                P("作業着の人・色違い（工場の空き地。トラックのそば）", "Person_Worker_B", 26.3f, 12.35f, 90f),
                P("男性・色違い（道路 A の西の歩道を北へ）", "Person_Man_B", 3.76f, 9.5f, 0f),
                P("座った女性（カフェのテラス、テーブル1の東の椅子。テーブルを向く）", "Person_SitWoman", 0.22f + 0.234f + c.x, 0.30f + c.z, -90f, 1f, t),
                P("座った男性（公園のベンチ。小道を向く）", "Person_SitMan", 7.4f, 2.6f, 90f),
            };
        }

        // ---- 舗装 ----
        public override List<Pave> Paves()
        {
            var list = new List<Pave>();
            foreach (var (c, r, label) in new[] { (1, 2, "中心の区画（カフェ・S3・S4）の敷石"), (2, 2, "店の区画の敷石") })
            { var b = Block(c, r); list.Add(new Pave(label, PaveKind.Paving, b.xMin, b.yMin, b.xMax, b.yMax)); }
            for (int r = 0; r < 4; r++) { var b = Block(3, r); list.Add(new Pave($"工場の列のコンクリート（{BlockName(3, r)}）", PaveKind.Concrete, b.xMin, b.yMin, b.xMax, b.yMax)); }
            foreach (var l in Lots().Where(l => l.house))
                list.Add(new Pave($"通路：{l.label}", PaveKind.Paving, l.path.xMin, l.path.yMin, l.path.xMax, l.path.yMax));
            // 公園の小道（道路 S の歩道から南へ、途中で東へ折れる）
            list.Add(new Pave("公園の小道（南北）", PaveKind.Paving, 7.625f, 1.25f, 8.0f, 3.5f));
            list.Add(new Pave("公園の小道（東西）", PaveKind.Paving, 7.625f, 1.25f, 9.0f, 1.625f));
            // 2026-12-08 塊C：C3R2 のアパートの横の駐車場（車1台。道路 N の歩道から）
            list.Add(new Pave("駐車場（C3R2 のアパートの横）", PaveKind.Concrete, 16.65f, 21.15f, 17.55f, 23.0f));
            return list;
        }

        // ---- 柵・生け垣（住宅の敷地） ----
        static void Hedge(List<NaturePlacement> list, string label, float x0, float z0, float x1, float z1)
        {
            bool alongX = Mathf.Abs(x1 - x0) >= Mathf.Abs(z1 - z0);
            float len = alongX ? x1 - x0 : z1 - z0;
            if (len < 0.3f) return;
            int n = Mathf.CeilToInt(len / 2.25f - 0.15f); n = Mathf.Max(1, n);
            float scale = len / (n * 2.25f);
            if (scale < 0.35f) { Fence(list, label, x0, z0, x1, z1); return; }
            scale = Mathf.Min(scale, 1f);
            for (int k = 0; k < n; k++)
            {
                float t = (k + 0.5f) * len / n;
                list.Add(alongX ? P($"{label}{k + 1}", "Hedge01", x0 + t, z0, 0f, scale) : P($"{label}{k + 1}", "Hedge01", x0, z0 + t, 90f, scale));
            }
        }

        /// <summary>住宅の表の柵か生け垣（玄関の通路はあける。敷地ごとに交互）、となりの家との境、両側の区画の背中合わせの境。</summary>
        public List<NaturePlacement> Boundaries()
        {
            var list = new List<NaturePlacement>();
            var lots = Lots();
            var houses = lots.Where(l => l.house).ToList();
            int k = 0;
            foreach (var l in houses)
            {
                bool hedge = (k++ % 2) == 1;
                float zf = l.face == 'S' ? l.block.yMin + 0.06f : l.block.yMax - 0.06f;
                float a0 = l.lotStart + 0.05f, a1 = l.path.xMin - 0.04f, b0 = l.path.xMax + 0.04f, b1 = l.lotEnd - 0.05f;
                string name = l.label.Split('（')[0];
                if (hedge) { float zh = zf + (l.face == 'S' ? 0.06f : -0.06f); Hedge(list, $"生け垣（{name} の表・左）", a0, zh, a1, zh); Hedge(list, $"生け垣（{name} の表・右）", b0, zh, b1, zh); }
                else { Fence(list, $"柵（{name} の表・左）", a0, zf, a1, zf); Fence(list, $"柵（{name} の表・右）", b0, zf, b1, zf); }
            }
            // となりの家との境（同じ辺のとなり。あいだが0.2以上のとき。表の線から、片側の区画は奥の端まで、両側の区画は中ほどまで）
            foreach (var g in houses.GroupBy(l => (l.block, l.face)))
            {
                var row = g.OrderBy(l => l.fp.xMin).ToList();
                bool both = lots.Any(o => o.block == row[0].block && o.face != row[0].face && o.face != '\0');
                for (int i = 0; i + 1 < row.Count; i++)
                {
                    if (row[i + 1].fp.xMin - row[i].fp.xMax < 0.2f) continue;
                    float x = row[i].lotEnd;
                    float zf = row[i].face == 'S' ? row[i].block.yMin + 0.1f : row[i].block.yMax - 0.1f;
                    float zb = both ? row[i].block.center.y : (row[i].face == 'S' ? row[i].block.yMax - 0.06f : row[i].block.yMin + 0.06f);
                    float z0 = Mathf.Min(zf, zb), z1 = Mathf.Max(zf, zb);
                    if ((i % 2) == 0) Hedge(list, $"生け垣（{row[i].label.Split('（')[0]} と となりの境）", x, z0, x, z1);
                    else Fence(list, $"柵（{row[i].label.Split('（')[0]} と となりの境）", x, z0, x, z1);
                }
            }
            // 両側に住宅の並ぶ区画の、背中合わせの境（区画の中ほど。生け垣）
            foreach (var g in houses.GroupBy(l => l.block))
            {
                if (!g.Any(l => l.face == 'S') || !g.Any(l => l.face == 'N')) continue;
                var b = g.Key; float zm = b.center.y;
                Hedge(list, $"生け垣（{BlockName(System.Array.IndexOf(X0, b.xMin), System.Array.IndexOf(Z0, b.yMin))} の背中合わせの境）", b.xMin + 0.1f, zm, b.xMax - 0.1f, zm);
            }
            return list;
        }

        // ---- 設備 ----
        const float SideOff = 1.12f; // 道路の中心から、歩道の縁石の側の設備の位置まで

        public override List<NaturePlacement> Props()
        {
            float t = Terrace; var c = CafeShift;
            var list = new List<NaturePlacement>
            {
                P("道路の線", "StandardTownRoadLines", 0f, 0f),
                // カフェのテラスの客席（TownLab と同じ並び）
                P("テーブルと椅子1（カフェの店の窓の前）", "CafeTableSet01", 0.22f + c.x, 0.30f + c.z, 0f, 1f, t),
                P("テーブルと椅子2（テラスの右の端）", "CafeTableSet01", 1.80f + c.x, 0.30f + c.z, 90f, 1f, t),
                P("パラソル（テーブル2）", "Parasol01", 1.80f + c.x, 0.30f + c.z, 15f, 1f, t),
            };
            // 信号機（交差点を渡った先の、来る車から見て左の角。東西を青、南北を赤）と、一時停止（優先でない南北の道路の側、停止線の手前、道路の左側）
            foreach (var cx in RoadX)
                foreach (var cz in RoadZ)
                {
                    string n = $"{RoadName(cx, true)}×{RoadName(cz, false)}";
                    if (IsSignal(cx, cz))
                    {
                        list.Add(P($"信号機（{n}、東へ行く車用。北東の角、青）", "TrafficSignal01_Green", cx + SideOff + 0.02f, cz + SideOff + 0.02f, 90f));
                        list.Add(P($"信号機（{n}、西へ行く車用。南西の角、青）", "TrafficSignal01_Green", cx - SideOff - 0.02f, cz - SideOff - 0.02f, -90f));
                        list.Add(P($"信号機（{n}、北へ行く車用。北西の角、赤）", "TrafficSignal01_Red", cx - SideOff - 0.02f, cz + SideOff + 0.02f, 0f));
                        list.Add(P($"信号機（{n}、南へ行く車用。南東の角、赤）", "TrafficSignal01_Red", cx + SideOff + 0.02f, cz - SideOff - 0.02f, 180f));
                    }
                    else
                    {
                        list.Add(P($"一時停止（{n}、北へ行く車用。西の歩道）", "RoadSignTriangle01", cx - 1.14f, cz - 1.85f, 0f));
                        list.Add(P($"一時停止（{n}、南へ行く車用。東の歩道）", "RoadSignTriangle01", cx + 1.14f, cz + 1.85f, 180f));
                    }
                }
            float S = RoadZ[0], Mz = RoadZ[1], N = RoadZ[2], A = RoadX[0], B = RoadX[1], C = RoadX[2];
            list.AddRange(new[]
            {
                // 最高速度40：街に入る道の左側。板は入ってくる車へ
                P("最高速度40（道路 S、西から入る車用。北の歩道）", "RoadSignCircle01", 0.6f, S + SideOff, 90f),
                P("最高速度40（道路 N、東から入る車用。南の歩道）", "RoadSignCircle01", Width - 0.6f, N - SideOff, -90f),
                P("最高速度40（道路 M、東から入る車用。南の歩道）", "RoadSignCircle01", Width - 0.6f, Mz - SideOff, -90f),
                P("最高速度40（道路 A、南から入る車用。西の歩道）", "RoadSignCircle01", A - SideOff, 0.6f, 0f),
                P("最高速度40（道路 B、北から入る車用。東の歩道）", "RoadSignCircle01", B + SideOff, Depth - 0.6f, 180f),
                P("最高速度40（道路 C、南から入る車用。西の歩道）", "RoadSignCircle01", C - SideOff, 0.6f, 0f),
                // バス停：東へ行くバス（道路 S の北の歩道、工場の前）と、西へ行くバス（道路 S の南の歩道、公園の前）。向かい合わせにせず、ずらす
                P("バス停（東へ行くバス。工場の前）", "BusStop01", 27.6f, S + 1.5625f - 0.21f, 0f),
                P("バス停（西へ行くバス。公園の前）", "BusStop01", 7.1f, S - 1.5625f + 0.21f, 180f),
                P("ゴミ箱（工場の前のバス停）", "TrashBin01", 28.2f, S + 1.5625f - 0.12f),
                // 自動販売機：カフェの横（TownLab と同じ）、店の区画の北の広場、公園の入口
                P("自動販売機（カフェの横）", "Vending01", -1.04f + c.x, 2.6f + c.z, 90f),
                P("ゴミ箱（カフェの自動販売機の横）", "TrashBin01", -1.04f + c.x, 2.95f + c.z),
                P("自動販売機（店の区画の北の広場）", "Vending01", 21.6f, 13.45f, -90f),
                P("ゴミ箱（店の区画の北の広場）", "TrashBin01", 21.6f, 13.05f),
                P("ベンチ（店の区画の北の広場）", "Bench01", 20.2f, 13.55f, 180f),
                // 郵便ポスト：カフェの角（TownLab と同じ）と、北の住宅の前
                P("郵便ポスト（カフェの角）", "PostBox01", -1.06f + c.x, -0.08f + c.z),
                P("郵便ポスト（R2 の住宅の前。道路 M の北）", "PostBox01", 9.6f, Mz + SideOff),
                // 公園：ベンチ（小道に向けて）とゴミ箱
                P("ベンチ（公園。小道の西）", "Bench01", 7.37f, 2.6f, -90f),
                P("ベンチ（公園。小道の南）", "Bench01", 8.45f, 1.12f, 180f),
                P("ゴミ箱（公園のベンチの横）", "TrashBin01", 7.37f, 3.0f),
                P("街灯（公園の小道のそば）", "StreetLamp01", 8.13f, 2.65f),
                // 消火栓：歩道の縁石の側
                P("消火栓（カフェと S3 のあいだ）", "Hydrant01", 10.2f, S + SideOff),
                P("消火栓（店の区画の前）", "Hydrant01", 19.0f, S + SideOff),
                P("消火栓（工場の搬入の空き地の前）", "Hydrant01", C + SideOff, 12.4f),
                P("消火栓（R2 の住宅の前。道路 N の南）", "Hydrant01", 9.4f, N - SideOff),
                P("消火栓（C1 の住宅の横。道路 A の西）", "Hydrant01", A - SideOff, 19.9f),
                P("消火栓（R4 の住宅の前。道路 S の南）", "Hydrant01", 20.0f, S - SideOff),
            });
            list.AddRange(Lamps(list));
            list.AddRange(Boundaries());
            return list;
        }

        string RoadName(float v, bool x)
        {
            var arr = x ? RoadX : RoadZ; int i = System.Array.IndexOf(arr, v);
            return x ? new[] { "A", "B", "C" }[i] : new[] { "S", "M", "N" }[i];
        }

        /// <summary>
        /// 街灯：道路ごとに、歩道の縁石の側へ、片側ずつ互い違いに、6マスおき（片側から見ると）。交差点（中心から2.0）、玄関の通路・バス停・ほかの設備（0.45）をよける
        /// （よけたら前後に0.4ずつずらして試す）。マップの中だけ。
        /// </summary>
        List<NaturePlacement> Lamps(List<NaturePlacement> others)
        {
            var list = new List<NaturePlacement>();
            var paths = Lots().Where(l => l.house).Select(l => l.path).ToList();
            var avoid = others.Where(o => o.prefab != "StandardTownRoadLines" && o.prefab != "CafeTableSet01" && o.prefab != "Parasol01").Select(o => new Vector2(o.position.x, o.position.z)).ToList();
            bool Free(float x, float z)
            {
                foreach (var cx in RoadX) foreach (var cz in RoadZ) if (Mathf.Abs(x - cx) < 2.0f && Mathf.Abs(z - cz) < 2.0f) return false;
                foreach (var p in paths) { var e = new Rect(p.x - 0.3f, p.y - 0.3f, p.width + 0.6f, p.height + 0.6f); if (e.Contains(new Vector2(x, z))) return false; }
                foreach (var o in avoid) if ((o - new Vector2(x, z)).sqrMagnitude < 0.45f * 0.45f) return false;
                return x > 0.2f && x < Width - 0.2f && z > 0.2f && z < Depth - 0.2f;
            }
            void Line(string road, bool alongX, float c, float from, float to)
            {
                int i = 0;
                for (float s = from; s <= to; s += 3.0f, i++)
                {
                    float side = (i % 2 == 0) ? 1f : -1f;
                    foreach (float d in new[] { 0f, 0.4f, -0.4f, 0.8f, -0.8f })
                    {
                        float x = alongX ? s + d : c + side * SideOff, z = alongX ? c + side * SideOff : s + d;
                        if (!Free(x, z)) continue;
                        string sideName = alongX ? (side > 0 ? "北" : "南") : (side > 0 ? "東" : "西");
                        list.Add(P($"街灯（道路 {road} の{sideName}）", "StreetLamp01", x, z));
                        avoid.Add(new Vector2(x, z));
                        break;
                    }
                }
            }
            foreach (var cz in RoadZ) Line(RoadName(cz, false), true, cz, 1.25f, Width - 0.5f);
            foreach (var cx in RoadX) Line(RoadName(cx, true), false, cx, 1.25f, Depth - 0.5f);
            return list;
        }

        // ---- 自然物 ----
        /// <summary>
        /// 木を置ける点を、区画の中から選ぶ：建物の範囲から0.4、区画の端から0.25、通路・舗装から0.25、柵の線から0.12 離れた点（0.25 おきの格子）のうち、
        /// 建物と、選んだ木から、いちばん遠い点を順に選ぶ（乱数は使わない）。
        /// </summary>
        List<Vector2> TreeSpots(Rect block, int count, List<Rect> buildings, List<Rect> paves, List<NaturePlacement> fences, List<Vector2> taken)
        {
            var cand = new List<Vector2>();
            for (float x = block.xMin + 0.25f; x <= block.xMax - 0.25f + 1e-4f; x += 0.25f)
                for (float z = block.yMin + 0.25f; z <= block.yMax - 0.25f + 1e-4f; z += 0.25f)
                {
                    var p = new Vector2(x, z);
                    if (buildings.Any(r => Dist(r, p) < 0.4f)) continue;
                    if (paves.Any(r => Dist(r, p) < 0.25f)) continue;
                    if (fences.Any(f => FenceDist(f, p) < 0.12f)) continue;
                    cand.Add(p);
                }
            var chosen = new List<Vector2>();
            for (int k = 0; k < count && cand.Count > 0; k++)
            {
                Vector2 best = cand[0]; float bestD = -1f;
                foreach (var p in cand)
                {
                    float d = buildings.Count > 0 ? buildings.Min(r => Dist(r, p)) : 99f;
                    foreach (var q in chosen.Concat(taken)) d = Mathf.Min(d, (q - p).magnitude * 0.6f);
                    d = Mathf.Min(d, 2.5f);
                    if (d > bestD + 1e-4f) { bestD = d; best = p; }
                }
                chosen.Add(best);
                cand.RemoveAll(p => (p - best).magnitude < 0.9f);
            }
            return chosen;
        }

        static float Dist(Rect r, Vector2 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>柵か生け垣の1つの部品からの距離（柵は原点から +X へ長さ分、生け垣は中心から ±2.25×倍率/2）。</summary>
        static float FenceDist(NaturePlacement f, Vector2 p)
        {
            float len = f.prefab == "Fence01_200" ? 2f : f.prefab == "Fence01_100" ? 1f : f.prefab == "Fence01_075" ? 0.75f : 2.25f * f.scale;
            var dir = Quaternion.Euler(0f, f.yaw, 0f) * Vector3.right;
            var a = new Vector2(f.position.x, f.position.z); var d = new Vector2(dir.x, dir.z);
            if (f.prefab == "Hedge01") a -= d * len * 0.5f;
            float t = Mathf.Clamp(Vector2.Dot(p - a, d), 0f, len);
            return (a + d * t - p).magnitude;
        }

        public override List<NaturePlacement> NaturePlacements()
        {
            var c = CafeShift; float t = Terrace;
            var lots = Lots();
            var s3 = lots.First(l => l.prefab == "Shop03").pos; var s4 = lots.First(l => l.prefab == "Shop04").pos;
            var list = new List<NaturePlacement>
            {
                // カフェのまわり（TownLab と同じ並び）
                P("鉢植え1（カフェの入口の左）", "Pot01", -0.79f + c.x, 0.49f + c.z, 0f, 1.0f, t),
                P("鉢植え2（カフェの入口の右）", "Pot01", -0.27f + c.x, 0.50f + c.z, 30f, 0.85f, t),
                P("鉢植え3（カフェの横の店の窓のあいだ）", "Pot01", -1.04f + c.x, 1.625f + c.z, 10f, 1.2f),
                P("花壇の枠（カフェのテラスの歩道側の端）", "FlowerBed01", 1.0f + c.x, 0.1875f + c.z, 0f, 1f, t),
                P("花壇の枠（カフェの横の店の窓の下）", "FlowerBed01", -1.03125f + c.x, 1.15625f + c.z, 90f),
                P("鉢植え4（カフェと S3 のあいだ）", "Pot01", 2.2075f + c.x, 0.3375f + c.z, 0f, 1.2f),
                P("鉢植え（S3 の入口の右）", "Pot01", s3.x - 0.406f, s3.z - 1.206f, 20f, 1.1f),
                P("鉢植え（S4 の入口のわき。駐車場の床の上）", "Pot01", s4.x - 1.605f, s4.z - 0.681f, 0f, 1.1f, Terrace),
                // 公園：岩、花壇、切り株、木
                P("庭石・岩（公園）", "RockSet01", 8.4f, 2.15f, 40f),
                P("花壇の枠（公園の小道のわき）", "FlowerBed01", 7.25f, 1.95f, 90f),
                P("花壇の枠（公園の入口）", "FlowerBed01", 8.5f, 3.35f, 0f, 0.8f),
                P("切り株（公園の南の端）", "Stump01", 8.2f, 0.8f, 0f),
                P("花の咲く木（公園・北西）", "BlossomTree01", 7.1f, 3.05f, 70f),
                P("花の咲く木（公園・南東）", "BlossomTree01", 8.75f, 2.8f, 160f, 0.9f),
                P("樹木（公園・南西）", "StreetTree01", 7.05f, 0.95f, 250f),
                P("樹木（公園・南）", "Tree01", 8.85f, 0.4f, 120f, 0.9f),
                // 商業の区画の裏、工場の空き地の端
                P("街路樹の木（S4 の裏・南）", "StreetTree01", 12.47f, 10.2f, 15f),
                P("街路樹の木（S4 の裏・北）", "StreetTree01", 12.47f, 13.3f, 200f),
                P("街路樹の木（店の区画の裏・西）", "StreetTree01", 16.45f, 10.35f, 60f),
                P("花の咲く木（店の区画の北の広場）", "BlossomTree01", 20.95f, 12.2f, 110f, 0.85f),
                P("街路樹の木（工場の空き地の北西の角）", "StreetTree01", 25.5f, 13.5f, 80f),
                P("街路樹の木（工場の空き地の北東の角）", "StreetTree01", 29.5f, 13.5f, 330f),
            };
            // 住宅の区画の木（区画ごとの本数。置ける点を選ぶ）
            var buildings = lots.Select(l => l.fp).ToList();
            var paves = Paves().Select(p => p.rect).ToList();
            var fences = Boundaries();
            var taken = list.Select(p => new Vector2(p.position.x, p.position.z)).ToList();
            string[] kinds = { "Tree01", "BlossomTree01", "StreetTree01", "Conifer01" };
            int n = 0;
            foreach (var (bc, br, count) in new[] { (0, 0, 2), (1, 0, 4), (2, 0, 4), (0, 1, 2), (1, 1, 4), (2, 1, 5), (0, 2, 3), (0, 3, 2), (2, 3, 4) })
                foreach (var p in TreeSpots(Block(bc, br), count, buildings, paves, fences, taken))
                {
                    string kind = kinds[n % kinds.Length];
                    list.Add(P($"庭の木（{BlockName(bc, br)}）", kind, p.x, p.y, (n * 67) % 360, kind == "BlossomTree01" ? 0.85f : 0.9f));
                    taken.Add(p); n++;
                }
            // 植え込み：住宅の表の角（玄関から遠い側）
            int h = 0;
            foreach (var l in lots.Where(l => l.house))
            {
                if ((h++ % 2) == 1) continue;
                bool left = l.door > l.fp.center.x;
                float x = left ? l.fp.xMin + 0.18f : l.fp.xMax - 0.18f;
                float z = l.face == 'S' ? l.fp.yMin - 0.14f : l.fp.yMax + 0.14f;
                list.Add(P($"植え込み（{l.label.Split('（')[0]} の表の角）", "Shrub01", x, z, 0f, 0.8f));
            }
            // 街の外の木（マップの外の芝生。道路の帯をよける。L1 の縁取り）
            int o = 0;
            void Outside(float x, float z)
            {
                foreach (var rx in RoadX) if (Mathf.Abs(x - rx) < 2.3f) return;
                foreach (var rz in RoadZ) if (Mathf.Abs(z - rz) < 2.3f) return;
                list.Add(P($"街の外の木（{++o}）", o % 2 == 0 ? "Conifer01" : "Tree01", x, z, (o * 53) % 360, o % 3 == 0 ? 0.9f : 1f));
            }
            for (float x = 1.5f; x < Width; x += 3.6f) { Outside(x, -1.3f); Outside(x + 1.2f, Depth + 1.3f); }
            for (float z = 1.8f; z < Depth; z += 3.6f) { Outside(-1.3f, z); Outside(Width + 1.3f, z + 1.2f); }
            return list;
        }

        public override List<PlantPatch> NaturePatches()
        {
            const float pot = 0.125f - 0.015625f, bed = 0.09375f - 1f / 128f;
            var c = CafeShift; float t = Terrace;
            var lots = Lots();
            var s3 = lots.First(l => l.prefab == "Shop03").pos; var s4 = lots.First(l => l.prefab == "Shop04").pos;
            var list = new List<PlantPatch>
            {
                // カフェのまわり（TownLab と同じ並び）
                Bed("花壇の花（カフェのテラスの端）", 1.0f + c.x, 0.1875f + c.z, 0f, new Vector2(0.76f, 0.09f), 13, 21, t + bed, 1f, 1f, 1f, 0f),
                Bed("花壇の花（カフェの横）", -1.03125f + c.x, 1.15625f + c.z, 0f, new Vector2(0.09f, 0.76f), 12, 22, bed, 0f, 0.5f, 1f, 1f),
                Pt("鉢植え1の花", PlantCardKind.Flower, -0.79f + c.x, 0.49f + c.z, 0.02f, 2, 31, t + pot * 1.0f, 1f, 0f, 0f, 0f),
                Pt("鉢植え2の花", PlantCardKind.Flower, -0.27f + c.x, 0.50f + c.z, 0.015f, 2, 32, t + pot * 0.85f, 0f, 1f, 0f, 0f),
                Pt("鉢植え3の草", PlantCardKind.GrassTuft, -1.04f + c.x, 1.625f + c.z, 0.01f, 1, 33, pot * 1.2f),
                Pt("鉢植え4の花", PlantCardKind.Flower, 2.2075f + c.x, 0.3375f + c.z, 0.02f, 2, 34, pot * 1.2f, 0f, 0f, 1f, 1f),
                Pt("鉢植え（S3）の花", PlantCardKind.Flower, s3.x - 0.406f, s3.z - 1.206f, 0.02f, 2, 35, pot * 1.1f, 1f, 1f, 0f, 0f),
                Pt("鉢植え（S4）の草", PlantCardKind.GrassTuft, s4.x - 1.605f, s4.z - 0.681f, 0.01f, 1, 36, Terrace + pot * 1.1f),
                // 公園の花壇の花と、背の高い草
                Bed("花壇の花（公園の小道のわき）", 7.25f, 1.95f, 0f, new Vector2(0.09f, 0.76f), 12, 51, bed, 1f, 1f, 0.5f, 0.5f),
                Bed("花壇の花（公園の入口）", 8.5f, 3.35f, 0f, new Vector2(0.6f, 0.07f), 9, 52, bed * 0.8f, 0.5f, 1f, 1f, 0f),
                Pt("背の高い草（公園の岩のまわり）", PlantCardKind.TallGrass, 8.55f, 2.25f, 0.25f, 6, 53, 0f, 1f, 0.6f, 0.8f, 1f),
                Pt("背の高い草（公園の南東の角）", PlantCardKind.TallGrass, 9.5f, 0.25f, 0.18f, 4, 54, 0f, 1f, 0f, 1f, 1f),
                // 背の高い草：まとめて置き、何もない区間を長く取る（街の外）
                Pt("背の高い草（街の外・南）", PlantCardKind.TallGrass, 12.6f, -0.9f, 0.3f, 7, 73, 0f, 1f, 0.6f, 0.8f, 1f),
                Pt("背の高い草（街の外・西）", PlantCardKind.TallGrass, -0.8f, 12.2f, 0.3f, 6, 74, 0f, 0.5f, 1f, 1f, 0.5f),
                Pt("背の高い草（工場の列の東の外）", PlantCardKind.TallGrass, Width + 0.8f, 15.4f, 0.3f, 6, 75, 0f, 1f, 1f, 0.5f, 0.5f),
            };
            // 住宅の前庭の花（玄関の通路と植え込みの反対の側。通路はふさがない）
            int k = 0;
            foreach (var l in lots.Where(l => l.house))
            {
                bool right = l.door > l.fp.center.x; // 玄関が右寄りなら、花は右（通路と表の角のあいだ）
                float x = right ? Mathf.Min(l.path.xMax + 0.25f, l.lotEnd - 0.2f) : Mathf.Max(l.path.xMin - 0.25f, l.lotStart + 0.2f);
                float z = l.face == 'S' ? l.block.yMin + 0.2f : l.block.yMax - 0.2f;
                var w = new[] { new[] { 1f, 1f, 1f, 0f }, new[] { 0f, 1f, 1f, 1f }, new[] { 1f, 0f, 1f, 1f }, new[] { 1f, 1f, 0f, 1f } }[k % 4];
                list.Add(Pt($"前庭の花（{l.label.Split('（')[0]}・{BlockName(System.Array.IndexOf(X0, l.block.xMin), System.Array.IndexOf(Z0, l.block.yMin))}）", PlantCardKind.Flower, x, z, 0.14f, 5, 61 + k, 0f, w));
                k++;
            }
            return list;
        }
    }
}
