using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 標準の街（2026-12-07 Phase 2 街への配置。指示 Docs/指示_Phase2_街への配置_20261207.md）の配置の一覧。この街1つ分の値で、自動で街を作る仕組みではない。
    /// 座標：マップは x・z とも 0〜20（1マス＝1unit＝4m。南西の角が原点、北が +Z）。地面と道路は外側（−45〜65）まで続く。
    /// 道路：東西に2本（南 S：中心 z 4.5625、北 N：中心 z 14.9375）、南北に2本（西 A：中心 x 4.8125、東 B：中心 x 13.6875）。
    ///   車道2.0（8m）、縁石0.0625、歩道0.5（2m）。道路の帯（歩道の外の端から外の端まで）は3.125。
    /// 区画（歩道の外の端＝芝生の側の端）：列 C1 x 0〜3.25、C2 6.375〜12.125、C3 15.25〜20。行 R3（南）z 0〜3.0、R2 6.125〜13.375、R1（北）16.5〜20。
    ///   区画の大きさは、建物の大きさから決めた（報告の「区画ごとの計算」）：東の列は工場 F1（西向き、奥行き4.56）が入る幅、中央の列はカフェと店舗ビルが並ぶ幅、中央の行は大きな店 S4 が入る奥行き。
    /// 交差点：A×S（信号機あり。カフェの角）、A×N・B×S・B×N（信号機なし。東西の道路 S・N を優先にし、南北の道路 A・B の側に一時停止）。左側通行。
    /// 建物の向き（yaw）：0＝表が南（−Z）、180＝表が北、90＝表が西、−90＝表が東。
    /// </summary>
    public static class StandardTownLayout
    {
        public const float Curb = 0.0625f, Walk = 0.5f, Side = Curb + Walk, HalfLane = 1f, Dot = 1f / 128f;
        /// <summary>南北の道路の中心の x（A＝西、B＝東）。</summary>
        public static readonly float[] RoadX = { 4.8125f, 13.6875f };
        /// <summary>東西の道路の中心の z（S＝南、N＝北）。</summary>
        public static readonly float[] RoadZ = { 4.5625f, 14.9375f };
        /// <summary>信号機のある交差点（A×S）。カフェは、この交差点の北東の角。</summary>
        public static Vector2 SignalCrossing => new Vector2(RoadX[0], RoadZ[0]);
        /// <summary>カフェの前のテラスの上面（4ドット）。テラスの上の物の高さ。</summary>
        public const float Terrace = 0.03125f;

        public static readonly Vector3 CafePosition = new Vector3(7.65625f, 0f, 7.78125f);
        /// <summary>TownLab のカフェの位置から、この街のカフェの位置への移動（カフェのまわりの物を、TownLab と同じ並びで置くため）。</summary>
        static readonly Vector3 CafeShift = CafePosition - new Vector3(0.34375f, 0f, 1.71875f);

        /// <summary>L2 の基準：TownLab と同じく、交差点の南西の上から北東のカフェを見る（注視点はカフェの角の右、TownLab と同じ相対位置）。</summary>
        public static Vector3 HomeFocus => new Vector3(1.75f, 0.75f, 1.0f) + CafeShift;
        public const float HomeYaw = 30f;
        /// <summary>L1 の基準：マップの中心。</summary>
        public static readonly Vector3 OverviewFocus = new Vector3(10f, 0f, 10f);

        // ---- 舗装（地面の1ドット上に重ねる板） ----
        public enum PaveKind { Paving, Concrete }
        public struct Pave { public string label; public PaveKind kind; public Rect rect; public Pave(string l, PaveKind k, float x0, float z0, float x1, float z1) { label = l; kind = k; rect = Rect.MinMaxRect(x0, z0, x1, z1); } }

        public static List<Pave> Paves() => new List<Pave>
        {
            // 中心の区画（商業）は全面を敷石に（カフェのテラスと S4 の駐車場は、建物の側の床が4ドット上にのる）
            new Pave("中心の区画（商業）の敷石", PaveKind.Paving, 6.375f, 6.125f, 12.125f, 13.375f),
            // 東の列（工場と倉庫）は全面をコンクリートに（搬入の空き地）
            new Pave("倉庫の区画のコンクリート", PaveKind.Concrete, 15.25f, 16.5f, 20f, 20f),
            new Pave("工場の区画のコンクリート（北が搬入の空き地）", PaveKind.Concrete, 15.25f, 6.125f, 20f, 13.375f),
            // 花屋の前（店の表から歩道まで）
            new Pave("花屋の前の敷石", PaveKind.Paving, 1.5f, 6.125f, 3.25f, 6.55f),
            // 住宅の玄関から歩道までの通路（幅0.25＝1m）
            new Pave("通路：H3（北西）", PaveKind.Paving, 1.125f, 16.5f, 1.375f, 17.95f),
            new Pave("通路：H1 赤茶（北・西）", PaveKind.Paving, 7.03125f, 16.5f, 7.28125f, 17.28f),
            new Pave("通路：H1 緑灰（北・東）", PaveKind.Paving, 10.21875f, 16.5f, 10.46875f, 17.28f),
            new Pave("通路：H1 住宅01（西）", PaveKind.Paving, 2.72f, 10.375f, 3.25f, 10.625f),
            new Pave("通路：H2（南西）", PaveKind.Paving, 1.75f, 2.62f, 2.0f, 3.0f),
            new Pave("通路：S5 アパート", PaveKind.Paving, 10.0f, 2.52f, 10.5f, 3.0f),
            new Pave("通路：H4 モダンな家", PaveKind.Paving, 17.875f, 2.3f, 18.125f, 3.0f),
            // 公園の小道（道路 S の歩道から南へ、途中で東へ折れてアパートの前へ）
            new Pave("公園の小道（南北）", PaveKind.Paving, 7.375f, 0.75f, 7.75f, 3.0f),
            new Pave("公園の小道（東西）", PaveKind.Paving, 7.375f, 0.75f, 8.5f, 1.125f),
        };

        static NaturePlacement P(string label, string prefab, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) =>
            new NaturePlacement { label = label, prefab = prefab, position = new Vector3(x, y, z), yaw = yaw, scale = scale };

        // ---- 建物 ----
        /// <summary>
        /// 建物13棟（住宅7：H1×3、H2、H3、H4、S5／商業4：カフェ、S2、S3、S4／工場2：F1、F2）。区画ごとの計算は報告に書いた。
        /// 住宅の色違いは、同じ形で同じ色の家が隣どうしにならないように選んだ。
        /// </summary>
        public static List<NaturePlacement> Buildings() => new List<NaturePlacement>
        {
            // R1（北の行）
            P("H3 L字の2階建て（北西・灰青×板張り）", "House03", 1.625f, 18.828125f, 0f),
            P("H1 住宅01の色違い（北・西：赤茶×白い塗り壁）", "House01_RedBrown_Render", 7.65625f, 18.53125f, 0f),
            P("H1 住宅01の色違い（北・東：緑灰×板張り）", "House01_GreenGray_Wood", 10.84375f, 18.53125f, 0f),
            P("F2 倉庫（北東。表は西の道路 B）", "Warehouse02", 17.6875f, 18.25f, 90f),
            // R2（中央の行）
            P("S2 間口の狭い商店（花屋。西の区画の南東の角）", "Shop02b", 2.40625f, 7.53125f, 0f),
            P("H1 住宅01（西の区画。表は東の道路 A）", "House01", 1.46875f, 11.0f, -90f),
            P("S1 角のカフェ（中心の区画の南西の角）", "Cafe01", CafePosition.x, CafePosition.z, 0f),
            P("S3 3階建ての店舗ビル（中心の区画の南東の角）", "Shop03", 10.90625f, 7.65625f, 0f),
            P("S4 平屋の大きな店（中心の区画の北。駐車場は西の道路 A の側）", "Shop04", 9.625f, 11.28125f, 90f),
            P("F1 煙突のあるレンガの工場（東の区画。表は西の道路 B、北が搬入の空き地）", "Factory01", 17.4375f, 8.84375f, 90f),
            // R3（南の行）
            P("H2 平屋（南西：赤茶×白い塗り壁）", "House02", 1.625f, 1.5f, 180f),
            P("S5 アパート（南の区画の東。西は公園）", "Apartment05", 10.34375f, 1.4375f, 180f),
            P("H4 モダンな家（南東）", "House04", 17.125f, 1.4375f, 180f),
        };

        // ---- 設備 ----
        const float SN = 5.6825f, SS = 3.4425f, NN = 16.0575f, NS = 13.8175f;   // 歩道の、縁石から0.12の所（道路 S の北・南、道路 N の北・南）
        const float AE = 5.9325f, AW = 3.6925f, BE = 14.8075f, BW = 12.5675f;   // 同じく（道路 A の東・西、道路 B の東・西）

        static void Fence(List<NaturePlacement> list, string label, float x0, float z0, float x1, float z1)
        {
            // 柵（長さ2.0・1.0・0.75）を、端から順に並べる。余りが0.75より短いときは、最後の1枚を端に合わせて重ねる
            bool alongX = Mathf.Abs(x1 - x0) >= Mathf.Abs(z1 - z0);
            float len = alongX ? x1 - x0 : z1 - z0, t = 0f; int n = 0;
            while (len - t > 0.05f)
            {
                float rest = len - t, piece = rest >= 2f ? 2f : rest >= 1f ? 1f : 0.75f;
                if (rest < 0.75f) t = len - 0.75f;
                string prefab = piece == 2f ? "Fence01_200" : piece == 1f ? "Fence01_100" : "Fence01_075";
                list.Add(alongX ? P($"{label}{++n}", prefab, x0 + t, z0, 0f) : P($"{label}{++n}", prefab, x0, z0 + t, -90f));
                t += piece;
            }
        }

        public static List<NaturePlacement> Props()
        {
            float t = Terrace; var c = CafeShift;
            var list = new List<NaturePlacement>
            {
                P("道路の線", "StandardTownRoadLines", 0f, 0f),
                // カフェのテラスの客席（TownLab と同じ並び）
                P("テーブルと椅子1（カフェの店の窓の前）", "CafeTableSet01", 0.22f + c.x, 0.30f + c.z, 0f, 1f, t),
                P("テーブルと椅子2（テラスの右の端）", "CafeTableSet01", 1.80f + c.x, 0.30f + c.z, 90f, 1f, t),
                P("パラソル（テーブル2）", "Parasol01", 1.80f + c.x, 0.30f + c.z, 15f, 1f, t),
                // 信号機：カフェの角の交差点（A×S）だけ。TownLab と同じ置き方（交差点を渡った先の、来る車から見て左の角）。東西を青、南北を赤
                P("信号機（東へ行く車用。北東の角、青）", "TrafficSignal01_Green", AE + 0.02f, SN + 0.02f, 90f),
                P("信号機（西へ行く車用。南西の角、青）", "TrafficSignal01_Green", AW - 0.02f, SS - 0.02f, -90f),
                P("信号機（北へ行く車用。北西の角、赤）", "TrafficSignal01_Red", AW - 0.02f, SN + 0.02f, 0f),
                P("信号機（南へ行く車用。南東の角、赤）", "TrafficSignal01_Red", AE + 0.02f, SS - 0.02f, 180f),
            };
            // 一時停止（三角）：信号機のない3つの交差点。優先でない南北の道路 A・B の側に、停止線の手前、道路の左側。板は来る車へ
            foreach (var (name, cx, cz) in new[] { ("A×N", RoadX[0], RoadZ[1]), ("B×S", RoadX[1], RoadZ[0]), ("B×N", RoadX[1], RoadZ[1]) })
            {
                list.Add(P($"一時停止（{name}、北へ行く車用。西の歩道）", "RoadSignTriangle01", cx - 1.14f, cz - 1.85f, 0f));
                list.Add(P($"一時停止（{name}、南へ行く車用。東の歩道）", "RoadSignTriangle01", cx + 1.14f, cz + 1.85f, 180f));
            }
            list.AddRange(new[]
            {
                // 最高速度40：街に入る4本の道の左側。板は入ってくる車へ
                P("最高速度40（道路 S、西から入る車用。北の歩道）", "RoadSignCircle01", 0.6f, SN, 90f),
                P("最高速度40（道路 A、南から入る車用。西の歩道）", "RoadSignCircle01", AW, 0.6f, 0f),
                P("最高速度40（道路 N、東から入る車用。南の歩道）", "RoadSignCircle01", 19.4f, NS, -90f),
                P("最高速度40（道路 B、北から入る車用。東の歩道）", "RoadSignCircle01", BE, 19.4f, 180f),
                // 街灯：歩道の縁石の側。道路ごとに片側か両側へ、おおよそ4〜6マスおき。交差点・玄関の通路・バス停をよけて少しずらす
                P("街灯（カフェの横。道路 A の東）", "StreetLamp01", AE, 6.96f),
                P("街灯（カフェと S3 のあいだ。道路 S の北）", "StreetLamp01", 9.86f, SN),
                P("街灯（工場の前。道路 S の北）", "StreetLamp01", 16.6f, SN),
                P("街灯（H2 の前。道路 S の南）", "StreetLamp01", 1.2f, SS),
                P("街灯（公園の前。道路 S の南）", "StreetLamp01", 9.1f, SS),
                P("街灯（H4 の前。道路 S の南）", "StreetLamp01", 19.1f, SS),
                P("街灯（S4 の駐車場の前。道路 A の東）", "StreetLamp01", AE, 11.3f),
                P("街灯（H1 の前。道路 A の西）", "StreetLamp01", AW, 12.35f),
                P("街灯（H2 の横。道路 A の西）", "StreetLamp01", AW, 1.6f),
                P("街灯（H3 の横。道路 A の西）", "StreetLamp01", AW, 18.6f),
                P("街灯（S4 の裏。道路 B の西）", "StreetLamp01", BW, 10.5f),
                P("街灯（工場の前。道路 B の東）", "StreetLamp01", BE, 9.6f),
                P("街灯（H4 の横。道路 B の東）", "StreetLamp01", BE, 1.5f),
                P("街灯（倉庫の前。道路 B の東）", "StreetLamp01", BE, 17.6f),
                P("街灯（H1 赤茶の前。道路 N の北）", "StreetLamp01", 8.75f, NN),
                P("街灯（H3 の前。道路 N の北）", "StreetLamp01", 2.2f, NN),
                P("街灯（S4 の北。道路 N の南）", "StreetLamp01", 11.0f, NS),
                P("街灯（搬入の空き地の前。道路 N の南）", "StreetLamp01", 17.9f, NS),
                P("街灯（公園の小道のそば）", "StreetLamp01", 7.88f, 2.15f),
                // バス停：東へ行くバス（道路 S の北の歩道、工場の前）と、西へ行くバス（道路 S の南の歩道、公園の前）。向かい合わせにせず、ずらす
                P("バス停（東へ行くバス。工場の前）", "BusStop01", 18.3f, 6.125f - 0.21f, 0f),
                P("バス停（西へ行くバス。公園の前）", "BusStop01", 6.85f, 3.0f + 0.21f, 180f),
                // 自動販売機：店の横（カフェ、S3、花屋）。表は道路へ
                P("自動販売機（カフェの横）", "Vending01", -1.04f + c.x, 2.6f + c.z, 90f),
                P("自動販売機（S3 の横）", "Vending01", 12.235f, 7.35f, -90f),
                P("自動販売機（花屋の横）", "Vending01", 3.36f, 8.35f, -90f),
                // 郵便ポスト：カフェの角（TownLab と同じ）と、北の住宅の前
                P("郵便ポスト（カフェの角）", "PostBox01", -1.06f + c.x, -0.08f + c.z),
                P("郵便ポスト（北の住宅の前）", "PostBox01", 9.3f, 16.38f),
                // ベンチとゴミ箱：公園（小道に向けて）と、S3 の前
                P("ベンチ（公園。小道の西）", "Bench01", 7.12f, 2.1f, -90f),
                P("ベンチ（公園。小道の南）", "Bench01", 8.2f, 0.62f, 180f),
                P("ゴミ箱（公園のベンチの横）", "TrashBin01", 7.12f, 2.5f),
                P("ゴミ箱（S3 の自動販売機の横）", "TrashBin01", 12.235f, 7.7f),
                P("ゴミ箱（カフェの自動販売機の横）", "TrashBin01", -1.04f + c.x, 2.95f + c.z),
                P("ゴミ箱（工場の前のバス停）", "TrashBin01", 18.85f, 5.95f),
                // 消火栓：歩道の縁石の側
                P("消火栓（カフェと S3 のあいだ）", "Hydrant01", 9.26f, SN),
                P("消火栓（工場の搬入の空き地の前）", "Hydrant01", BE, 12.4f),
                P("消火栓（H3 の横）", "Hydrant01", AW, 17.4f),
            });
            // 住宅の敷地の柵（玄関から歩道への通路はあける）
            Fence(list, "柵（H3 の表・左）", 0.05f, 16.56f, 1.05f, 16.56f);
            Fence(list, "柵（H3 の表・右）", 1.45f, 16.56f, 3.2f, 16.56f);
            Fence(list, "柵（H1 赤茶の表・左）", 6.43f, 16.56f, 6.98f, 16.56f);
            Fence(list, "柵（H1 赤茶の表・右）", 7.33f, 16.56f, 9.2f, 16.56f);
            Fence(list, "柵（H1 住宅01の表・南）", 3.19f, 9.05f, 3.19f, 10.32f);
            Fence(list, "柵（H1 住宅01の表・北）", 3.19f, 10.68f, 3.19f, 13.32f);
            Fence(list, "柵（H1 住宅01の北の境）", 0.05f, 13.32f, 3.05f, 13.32f);
            Fence(list, "柵（H2 の表・左）", 0.05f, 2.94f, 1.7f, 2.94f);
            Fence(list, "柵（H2 の表・右）", 2.05f, 2.94f, 3.19f, 2.94f);
            Fence(list, "柵（H2 の東の境）", 3.19f, 0.05f, 3.19f, 2.85f);
            Fence(list, "柵（H4 の西の境）", 15.31f, 0.05f, 15.31f, 2.85f);
            return list;
        }

        // ---- 自然物（樹木・生け垣・植え込み・岩・鉢・花壇の枠。草と花の板のまとまり） ----
        public static List<NaturePlacement> NaturePlacements()
        {
            var c = CafeShift; float t = Terrace;
            return new List<NaturePlacement>
            {
                // カフェのまわり（TownLab と同じ並び）
                P("鉢植え1（カフェの入口の左）", "Pot01", -0.79f + c.x, 0.49f + c.z, 0f, 1.0f, t),
                P("鉢植え2（カフェの入口の右）", "Pot01", -0.27f + c.x, 0.50f + c.z, 30f, 0.85f, t),
                P("鉢植え3（カフェの横の店の窓のあいだ）", "Pot01", -1.04f + c.x, 1.625f + c.z, 10f, 1.2f),
                P("花壇の枠（カフェのテラスの歩道側の端）", "FlowerBed01", 1.0f + c.x, 0.1875f + c.z, 0f, 1f, t),
                P("花壇の枠（カフェの横の店の窓の下）", "FlowerBed01", -1.03125f + c.x, 1.15625f + c.z, 90f),
                P("鉢植え4（カフェと S3 のあいだ）", "Pot01", 9.52f, 6.4f, 0f, 1.2f),
                // ---- 樹木（街の中） ----
                // 庭の木
                P("街路樹の木（H3 の前庭）", "StreetTree01", 0.5f, 17.35f, 40f),
                P("街路樹の木（北の2軒のあいだの前）", "StreetTree01", 9.25f, 16.95f, 120f),
                P("花の咲く木（北・東の家の前の角）", "BlossomTree01", 12.0f, 16.92f, 200f, 0.85f),
                P("樹木（花屋の西の庭）", "Tree01", 0.72f, 7.45f, 60f, 0.9f),
                P("花の咲く木（花屋と H1 のあいだ）", "BlossomTree01", 1.0f, 9.3f, 10f),
                P("樹木（H1 住宅01の北の庭）", "Tree01", 0.85f, 12.75f, 150f, 0.9f),
                P("針葉樹（H1 住宅01の北の庭）", "Conifer01", 2.45f, 12.85f, 30f, 0.8f),
                P("樹木（H4 の東の庭）", "Tree01", 19.3f, 0.95f, 90f, 0.9f),
                P("花の咲く木（H4 の東の庭・前）", "BlossomTree01", 19.35f, 2.35f, 300f, 0.85f),
                // 公園の木
                P("花の咲く木（公園・北西）", "BlossomTree01", 6.85f, 2.55f, 70f),
                P("花の咲く木（公園・南東）", "BlossomTree01", 8.25f, 2.3f, 160f, 0.9f),
                P("樹木（公園・南西）", "StreetTree01", 6.8f, 0.45f, 250f),
                // 中心の区画（S4 の裏の通路）と、工場の空き地の端
                P("街路樹の木（S4 の裏・南）", "StreetTree01", 11.72f, 9.7f, 15f),
                P("街路樹の木（S4 の裏・北）", "StreetTree01", 11.72f, 12.8f, 200f),
                P("街路樹の木（工場の空き地の北西の角）", "StreetTree01", 15.6f, 13.05f, 80f),
                P("街路樹の木（工場の空き地の北東の角）", "StreetTree01", 19.6f, 13.05f, 330f),
                // ---- 樹木（街の外の芝生。マップの外、道路の帯をよける。L1 の縁取り） ----
                P("街の外の木（西1）", "Conifer01", -1.2f, 1.6f, 0f),
                P("街の外の木（西2）", "Tree01", -1.4f, 8.4f, 30f),
                P("街の外の木（西3）", "Conifer01", -0.9f, 11.2f, 60f, 0.9f),
                P("街の外の木（西4）", "Tree01", -1.3f, 18.6f, 120f),
                P("街の外の木（北1）", "Tree01", 1.6f, 21.3f, 200f),
                P("街の外の木（北2）", "Conifer01", 8.6f, 21.0f, 0f),
                P("街の外の木（北3）", "Tree01", 10.9f, 21.4f, 80f, 0.9f),
                P("街の外の木（北4）", "Conifer01", 18.4f, 21.1f, 40f),
                P("街の外の木（東1）", "Tree01", 21.3f, 1.9f, 10f),
                P("街の外の木（東2）", "Conifer01", 21.0f, 8.5f, 70f, 0.9f),
                P("街の外の木（東3）", "Tree01", 21.4f, 11.2f, 260f),
                P("街の外の木（東4）", "Conifer01", 21.1f, 18.7f, 20f),
                P("街の外の木（南1）", "Tree01", 9.6f, -1.4f, 160f),
                P("街の外の木（南2）", "Conifer01", 17.8f, -1.1f, 90f),
                // ---- 生け垣（敷地の境目） ----
                P("生け垣（北の2軒の境）", "Hedge01", 9.25f, 18.45f, 90f),
                P("生け垣（北・東の家の表）", "Hedge01", 11.3f, 16.6f, 0f, 0.75f),
                P("生け垣（北・東の家の表・左）", "Hedge01", 9.75f, 16.6f, 0f, 0.4f),
                P("生け垣（花屋と H1 の境）", "Hedge01", 1.15f, 9.0f, 0f),
                P("生け垣（H4 の表・左）", "Hedge01", 16.6f, 2.92f, 0f),
                P("生け垣（H4 の表・右）", "Hedge01", 19.08f, 2.92f, 0f, 0.8f),
                P("生け垣（アパートの表・左）", "Hedge01", 9.4f, 2.85f, 0f, 0.5f),
                P("生け垣（アパートの表・右）", "Hedge01", 11.3f, 2.85f, 0f, 0.65f),
                // ---- 植え込み（玄関のわき、家の角） ----
                P("植え込み（H3 の玄関の左）", "Shrub01", 0.85f, 17.78f, 0f),
                P("植え込み（H1 赤茶の玄関の左）", "Shrub01", 6.7f, 17.0f, 0f, 0.9f),
                P("植え込み（H1 住宅01の玄関の南）", "Shrub01", 2.95f, 9.95f, 90f, 0.9f),
                P("植え込み（H2 の家の角・右）", "Shrub01", 2.95f, 2.75f, 0f, 0.85f),
                P("植え込み（H4 の玄関の左）", "Shrub01", 17.55f, 2.6f, 0f, 0.8f),
                // ---- 公園：岩、花壇、切り株 ----
                P("庭石・岩（公園）", "RockSet01", 8.15f, 1.65f, 40f),
                P("花壇の枠（公園の小道のわき）", "FlowerBed01", 7.0f, 1.45f, 90f),
                P("花壇の枠（公園の入口）", "FlowerBed01", 8.25f, 2.85f, 0f, 0.8f),
                P("切り株（公園の南の端）", "Stump01", 7.95f, 0.3f, 0f),
                // ---- 店の前 ----
                P("鉢植え（S3 の入口の右）", "Pot01", 10.5f, 6.45f, 20f, 1.1f),
                P("鉢植え（S4 の入口のわき。駐車場の床の上）", "Pot01", 8.02f, 10.6f, 0f, 1.1f, Terrace),
                P("岩（倉庫の区画の端）", "RockSet01", 15.5f, 19.75f, 200f, 0.8f),
            };
        }

        static PlantPatch Pt(string label, PlantCardKind kind, float x, float z, float radius, int count, int seed, float baseHeight, params float[] weights) =>
            new PlantPatch { label = label, kind = kind, center = new Vector2(x, z), radius = radius, count = count, seed = seed, baseHeight = baseHeight, variantWeights = new List<float>(weights) };
        static PlantPatch Bed(string label, float x, float z, float yaw, Vector2 box, int count, int seed, float baseHeight, params float[] weights) =>
            new PlantPatch { label = label, kind = PlantCardKind.FlowerLarge, center = new Vector2(x, z), box = box, yaw = yaw, count = count, seed = seed, even = true, baseHeight = baseHeight, variantWeights = new List<float>(weights) };

        public static List<PlantPatch> NaturePatches()
        {
            const float pot = 0.125f - 0.015625f, bed = 0.09375f - 1f / 128f;
            var c = CafeShift; float t = Terrace;
            return new List<PlantPatch>
            {
                // カフェのまわり（TownLab と同じ並び）
                Bed("花壇の花（カフェのテラスの端）", 1.0f + c.x, 0.1875f + c.z, 0f, new Vector2(0.76f, 0.09f), 13, 21, t + bed, 1f, 1f, 1f, 0f),
                Bed("花壇の花（カフェの横）", -1.03125f + c.x, 1.15625f + c.z, 0f, new Vector2(0.09f, 0.76f), 12, 22, bed, 0f, 0.5f, 1f, 1f),
                Pt("鉢植え1の花", PlantCardKind.Flower, -0.79f + c.x, 0.49f + c.z, 0.02f, 2, 31, t + pot * 1.0f, 1f, 0f, 0f, 0f),
                Pt("鉢植え2の花", PlantCardKind.Flower, -0.27f + c.x, 0.50f + c.z, 0.015f, 2, 32, t + pot * 0.85f, 0f, 1f, 0f, 0f),
                Pt("鉢植え3の草", PlantCardKind.GrassTuft, -1.04f + c.x, 1.625f + c.z, 0.01f, 1, 33, pot * 1.2f),
                Pt("鉢植え4の花", PlantCardKind.Flower, 9.52f, 6.4f, 0.02f, 2, 34, pot * 1.2f, 0f, 0f, 1f, 1f),
                Pt("鉢植え（S3）の花", PlantCardKind.Flower, 10.5f, 6.45f, 0.02f, 2, 35, pot * 1.1f, 1f, 1f, 0f, 0f),
                Pt("鉢植え（S4）の草", PlantCardKind.GrassTuft, 8.02f, 10.6f, 0.01f, 1, 36, Terrace + pot * 1.1f),
                // 公園の花壇の花と、背の高い草
                Bed("花壇の花（公園の小道のわき）", 7.0f, 1.45f, 0f, new Vector2(0.09f, 0.76f), 12, 51, bed, 1f, 1f, 0.5f, 0.5f),
                Bed("花壇の花（公園の入口）", 8.25f, 2.85f, 0f, new Vector2(0.6f, 0.07f), 9, 52, bed * 0.8f, 0.5f, 1f, 1f, 0f),
                Pt("背の高い草（公園の岩のまわり）", PlantCardKind.TallGrass, 8.3f, 1.75f, 0.25f, 6, 53, 0f, 1f, 0.6f, 0.8f, 1f),
                Pt("背の高い草（公園の南東の角）", PlantCardKind.TallGrass, 8.45f, 0.2f, 0.18f, 4, 54, 0f, 1f, 0f, 1f, 1f),
                // 住宅の前庭の花（玄関の通路のわき。通路はふさがない）
                Pt("前庭の花（H3）", PlantCardKind.Flower, 0.85f, 16.85f, 0.18f, 7, 61, 0f, 1f, 1f, 1f, 0f),
                Pt("前庭の花（H1 赤茶）", PlantCardKind.Flower, 8.0f, 16.85f, 0.2f, 7, 62, 0f, 0f, 1f, 1f, 1f),
                Pt("前庭の花（H1 住宅01）", PlantCardKind.Flower, 2.98f, 11.4f, 0.16f, 6, 63, 0f, 1f, 0f, 1f, 1f),
                Pt("前庭の花（H2）", PlantCardKind.Flower, 0.6f, 2.8f, 0.14f, 5, 64, 0f, 1f, 1f, 0f, 1f),
                Pt("前庭の花（H4）", PlantCardKind.Flower, 18.7f, 2.65f, 0.16f, 5, 65, 0f, 0f, 1f, 1f, 0f),
                // 背の高い草：まとめて置き、何もない区間を長く取る（庭の隅、街の外）
                Pt("背の高い草（花屋の西の庭の隅）", PlantCardKind.TallGrass, 0.25f, 6.45f, 0.2f, 5, 71, 0f, 0.5f, 1f, 1f, 0.5f),
                Pt("背の高い草（H4 の東の庭の隅）", PlantCardKind.TallGrass, 19.75f, 0.3f, 0.2f, 5, 72, 0f, 1f, 0.5f, 1f, 1f),
                Pt("背の高い草（街の外・南）", PlantCardKind.TallGrass, 10.6f, -0.9f, 0.3f, 7, 73, 0f, 1f, 0.6f, 0.8f, 1f),
                Pt("背の高い草（街の外・西）", PlantCardKind.TallGrass, -0.8f, 9.7f, 0.3f, 6, 74, 0f, 0.5f, 1f, 1f, 0.5f),
            };
        }
    }
}
