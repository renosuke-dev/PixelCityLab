using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊A）：海辺の町の置き方（設計図の数字）。
    /// - 位置の正は、ChatGPT の座標のデータ（JSON）。★プロジェクトの中の写し：`Assets/PixelCity/Settings/SeasideTown_Layout_ChatGPT_20261210.json`（Docs の物は、そのまま残す）。
    /// - JSON は m（南西の角が原点、[東 x, 北 z]）。ここでは 1マス＝4m のマス（unit）に直して持つ（x 0〜200、z 0〜225）。
    /// - JSON にない物と、JSON から変えた物（★）は、この下の「設計で足す物」に数字で書く（海へ下りる道、建物の置き場、畑の区画、競技場の走路、敷地の印など）。
    /// 純粋な C#（Unity に依存しない）。テストとエディタの作り方が使う。
    /// </summary>
    public sealed class SeasideLayout
    {
        public const double MPU = 4.0;                 // 1マス＝4m
        public static double W => SeasideCompact.On ? SeasideCompact.Wm / MPU : 200;   // 地図（マス）＝800m×900m（段1b のつめた地図は 620m×510m）
        public static double H => SeasideCompact.On ? SeasideCompact.Hm / MPU : 225;
        public const string JsonPath = "Assets/PixelCity/Settings/SeasideTown_Layout_ChatGPT_20261210.json";

        public sealed class Line { public string id, name, type; public double width; public List<Vec2> pts = new List<Vec2>(); public double Length { get { double l = 0; for (int i = 1; i < pts.Count; i++) l += Vec2.Distance(pts[i - 1], pts[i]); return l; } } }
        public sealed class Bridge { public string id, name, parent; public Vec2 a, b; public double deckWidth; public string walkSide; public bool foot; }
        /// <summary>住宅（屋根の中心、長辺の向き（東から反時計回り。度）、屋根の大きさ（マス）、面する道、道に出る位置）。増設の候補も同じ形（size＝区画）。</summary>
        public sealed class House { public string id, bank, road; public Vec2 center, access; public double rotDeg, sx, sz; }
        public sealed class Site { public string id, name; public Vec2 pos; public double sx, sz; public bool sized; }

        public readonly List<Line> Roads = new List<Line>(), Paths = new List<Line>();
        public readonly List<Bridge> Bridges = new List<Bridge>();
        public readonly List<House> Houses = new List<House>(), Lots = new List<House>();
        public readonly List<Site> Sites = new List<Site>();
        public readonly List<Vec2> RiverAxis = new List<Vec2>(), WestBank = new List<Vec2>(), EastBank = new List<Vec2>(), Coast = new List<Vec2>();

        public Line Road(string id) => Roads.First(r => r.id == id);
        public Line Path(string id) => Paths.First(r => r.id == id);
        public Site SiteOf(string id) => Sites.First(s => s.id == id);

        static Vec2 U(List<object> p) => SeasideCompact.Mm(new Vec2(Convert.ToDouble(p[0], CultureInfo.InvariantCulture), Convert.ToDouble(p[1], CultureInfo.InvariantCulture))) * (1 / MPU); // 段1b：つめるときは、ここで位置を動かす
        static List<Vec2> Pts(object o) => ((List<object>)o).Select(p => U((List<object>)p)).ToList();
        static double D(object o) => Convert.ToDouble(o, CultureInfo.InvariantCulture);

        public static SeasideLayout Parse(string json)
        {
            var root = (Dictionary<string, object>)MiniJson.Parse(json);
            var L = new SeasideLayout();
            Line ReadLine(Dictionary<string, object> r) => new Line { id = (string)r["id"], name = (string)r["name"], type = (string)r["type"], width = D(r["width_m"]) / MPU, pts = Pts(r["points_m"]) };
            foreach (Dictionary<string, object> r in (List<object>)root["roads"]) L.Roads.Add(ReadLine(r));
            foreach (Dictionary<string, object> r in (List<object>)root["paths"]) L.Paths.Add(ReadLine(r));
            foreach (Dictionary<string, object> b in (List<object>)root["bridges"])
            {
                var acc = ((List<object>)b["access"]).Cast<string>().ToList();
                L.Bridges.Add(new Bridge { id = (string)b["id"], name = (string)b["name"], parent = (string)b["parent"], a = U((List<object>)b["start_m"]), b = U((List<object>)b["end_m"]), deckWidth = D(b["deck_width_m"]) / MPU, walkSide = b.TryGetValue("walk_side", out var ws) ? (string)ws : null, foot = !acc.Contains("car") });
            }
            foreach (Dictionary<string, object> h in (List<object>)root["houses"])
            {
                var roof = (List<object>)h["main_roof_m"];
                L.Houses.Add(new House { id = (string)h["id"], bank = (string)h["bank"], road = (string)h["road"], center = U((List<object>)h["center_m"]), access = U((List<object>)h["access_m"]), rotDeg = D(h["rotation_deg"]), sx = D(roof[0]) / MPU, sz = D(roof[1]) / MPU });
            }
            foreach (Dictionary<string, object> h in (List<object>)root["reserved_lots"])
            {
                var lot = (List<object>)h["lot_m"];
                L.Lots.Add(new House { id = (string)h["id"], bank = (string)h["bank"], road = (string)h["road"], center = U((List<object>)h["center_m"]), access = U((List<object>)h["access_m"]), rotDeg = D(h["rotation_deg"]), sx = D(lot[0]) / MPU, sz = D(lot[1]) / MPU });
            }
            foreach (Dictionary<string, object> s in (List<object>)root["sites"])
            {
                var site = new Site { id = (string)s["id"], name = (string)s["name"], pos = U((List<object>)s["position_m"]) };
                if (s.TryGetValue("size_m", out var sz)) { var l = (List<object>)sz; site.sx = D(l[0]) / MPU; site.sz = D(l[1]) / MPU; site.sized = true; }
                L.Sites.Add(site);
            }
            var w = (Dictionary<string, object>)root["water"];
            L.RiverAxis.AddRange(Pts(w["river_axis_m"])); L.WestBank.AddRange(Pts(w["west_bank_m"])); L.EastBank.AddRange(Pts(w["east_bank_m"])); L.Coast.AddRange(Pts(w["coast_m"]));
            SeasideCompact.Edit(L); // 段1b：川の南の部分・人の道・敷地を直す（つめないときは何もしない）
            return L;
        }

        // ================= 設計で足す物・変える物（★。数字はマス。m は ÷4） =================

        /// <summary>道の網の節（交差点・地図の端・行き止まり）。T字 4・十字（信号）1・地図の端 2・行き止まり 2（駐車場の入口）。</summary>
        public static (string name, Vec2 p, string kind)[] Nodes => !SeasideCompact.On ? NodesD1 : NodesD1.Select((n, i) => (n.name, i == 8 ? new Vec2(SeasideCompact.ParkC.X, SeasideCompact.ParkC.Z + SeaParkingD1.sz / 8) * 4 : SeasideCompact.Mm(n.p * 4), n.kind)).Select(n => (n.name, n.Item2 * 0.25, n.kind)).ToArray(); // 段1b：つめた位置（海辺の駐車場の入口は決め直した所）
        public static readonly (string name, Vec2 p, string kind)[] NodesD1 =
        {
            ("西の町外口（地図の西の端）", new Vec2(0, 385 / 4.0), "edge"),
            ("J1 海岸通りと西岸の輪（西）のT字路", new Vec2(114 / 4.0, 353 / 4.0), "T"),
            ("J2 海岸通りと西岸の輪（東）と海辺へ下りる道の十字路（信号）", new Vec2(366 / 4.0, 294 / 4.0), "signal"),
            ("J3 海岸通りと東岸の輪（西）のT字路", new Vec2(565 / 4.0, 260 / 4.0), "T"),
            ("J4 海岸通りと東岸の輪（東）のT字路", new Vec2(695 / 4.0, 266 / 4.0), "T"),
            ("東の町外口（地図の東の端）", new Vec2(800 / 4.0, 285 / 4.0), "edge"),
            ("J5 西岸の輪と登山口への道のT字路", new Vec2(340 / 4.0, 554 / 4.0), "T"),
            ("登山口の駐車場の入口（行き止まり）", new Vec2(340 / 4.0, 634.5 / 4.0), "end"),
            ("海辺の駐車場の入口（行き止まり）", new Vec2(343 / 4.0, 169 / 4.0), "end"),
        };

        /// <summary>★海辺へ下りる道（JSON にない。信号の十字路 J2 から南へ、海辺の小さな駐車場まで。m）。西岸の輪（東）の終わりの向きを、そのまま南へ延ばした形。</summary>
        public static Vec2[] SeaRoadM => !SeasideCompact.On ? SeaRoadMD1 : SeasideCompact.SeaRoadU.Select(q => q * 4).ToArray(); // 段1b：決め直した道（m）
        public static readonly Vec2[] SeaRoadMD1 = { new Vec2(366, 294), new Vec2(363.5, 275), new Vec2(360, 256), new Vec2(355.5, 236), new Vec2(350.5, 214), new Vec2(346.5, 193), new Vec2(343, 169) };
        /// <summary>★海辺の小さな駐車場（m。中心、東西・南北の大きさ）。8台。</summary>
        public static (Vec2 c, double sx, double sz) SeaParkingM => !SeasideCompact.On ? SeaParkingD1 : (SeasideCompact.ParkC * 4, SeaParkingD1.sx, SeaParkingD1.sz);
        public static readonly (Vec2 c, double sx, double sz) SeaParkingD1 = (new Vec2(343, 156), 36, 26);

        /// <summary>道の種類ごとの幅（★）：車道の半分（マス）と、歩道の有無（a→b へ向かって左・右）。</summary>
        public static (double halfLane, bool walkL, bool walkR) RoadSpec(string id) => id switch
        {
            "R1" => (0.875, true, true),   // 海岸通り：車道 7m（2車線）＋両側に歩道 2m と縁石（全体 11.5m。JSON の 10m より 1.5m 広い）
            "R2" => (0.625, true, true),   // 西岸の生活道路：車道 5m＋両側に歩道（バスが通る）
            "R3" => (0.625, true, false),  // 東岸の生活道路：車道 5m＋外の側（住宅の側）だけ歩道。内の側（共同畑）は 1m の縁
            "R4" => (0.625, false, false), // 登山口への道：車道 5m、両側 1m の縁（歩道なし）
            "R5" => (0.625, true, true),   // 海辺へ下りる道：車道 5m＋両側に歩道
            _ => (0.625, true, true),
        };

        /// <summary>★今ある建物の置き場（m。中心、表（入口）の向き＝道へ向かう向きの角度（東から反時計回り、度））。住宅の置き場は JSON の住宅の中心と、道に出る位置から決める（HousePlan）。</summary>
        public static (string label, string prefab, Vec2 cM, double frontDeg, string zone)[] Buildings => !SeasideCompact.On ? BuildingsD1 : BuildingsD1.Select(b => (b.label, b.prefab, SeasideCompact.Mm(b.cM), b.frontDeg, b.zone)).ToArray();
        public static readonly (string label, string prefab, Vec2 cM, double frontDeg, string zone)[] BuildingsD1 =
        {
            ("倉庫（海岸通りの西の端。搬入口を海岸通りへ）", "Warehouse02_C3", new Vec2(62, 344), 74.4, "Industrial"),
            ("工場（海岸通りの西の端。搬入口を海岸通りへ）", "Factory01_C3", new Vec2(104, 330), 73.0, "Industrial"),
            ("カフェ（噴水広場の西。広場を向く）", "Cafe01_C3", new Vec2(333, 490), 0, "Commercial"),
            ("花屋（噴水広場の西。広場を向く）", "Shop02b_C3", new Vec2(334, 458), 0, "Commercial"),
            ("店舗ビル（噴水広場の西。通学路を向く）", "Shop03_C3", new Vec2(303, 491), -90, "Commercial"),
            ("パン屋（噴水広場の西。通学路を向く）", "Shop02a_C3", new Vec2(304, 456), 90, "Commercial"),
            ("平屋の大きな店（信号の十字路の北東。海岸通りを向く）", "Shop04_C3", new Vec2(404, 322), -98, "Commercial"),
        };

        /// <summary>★西岸の住宅18区画のうち、アパートに入れ替える2区画（競技場の南の、生活道路沿い）。</summary>
        public static readonly string[] ApartmentLots = { "W02", "W03" };

        /// <summary>★学校の建物（m。中心、表の向き）。校舎は P16（校舎への道）の終わり（168,561）に入口。</summary>
        public static (string label, string prefab, Vec2 cM, double frontDeg)[] School => !SeasideCompact.On ? SchoolD1 : SchoolD1.Select(b => (b.label, b.prefab, SeasideCompact.Mm(b.cM), b.frontDeg)).ToArray();
        public static readonly (string label, string prefab, Vec2 cM, double frontDeg)[] SchoolD1 =
        {
            ("校舎（2階建て）", "School02_C3", new Vec2(118, 606), -90),
            ("校舎（平屋の棟）", "School01_C3", new Vec2(168, 572), -90),
            ("体育館", "Gym01_C3", new Vec2(200, 606), 180),
        };

        /// <summary>★畑の区画（m。左下と右上）。共同畑（S18）と、農地と果樹園（農道 P18〜P21 の間）。kind：soil＝畑の土、orchard＝果樹（今ある樹木を仮に並べる）。</summary>
        public static (string name, string kind, double x0, double z0, double x1, double z1)[] Fields => !SeasideCompact.On ? FieldsD1 : SeasideCompact.CompactFields();
        public static readonly (string name, string kind, double x0, double z0, double x1, double z1)[] FieldsD1 =
        {
            ("共同畑（S18）", "soil", 609, 342, 673, 402),
            ("果樹園（西）", "orchard", 515, 150, 554, 206),
            ("畑（中）", "soil", 564, 152, 644, 214),
            ("果樹園（東）", "orchard", 657, 156, 760, 222),
            ("畑（南西）", "soil", 516, 104, 556, 136),
            ("畑（南）", "soil", 565, 104, 645, 138),
            ("畑（南東）", "soil", 657, 100, 760, 142),
        };

        /// <summary>★実寸の 400m トラック・4レーン（内側の半径 36.5m、直線 84.39m、レーン 1.22m）。中心は S04、長い向きは東西。</summary>
        public const double TrackInnerR = 36.5, TrackStraight = 84.39, TrackLane = 1.22; public const int TrackLanes = 4;

        /// <summary>段1は位置の印だけの物（JSON の sites の id）。大きさのある物は敷地の形、ない物は ★8m の丸い印。</summary>
        public static readonly string[] MarkSites = { "S08", "S09", "S13", "S14", "S15", "S16", "S17", "S19", "S20" };

        /// <summary>海岸の曲線から内へ（m）：砂浜の終わりと堤防、遊歩道の内の縁（★遊歩道は、海岸の曲線を 22.5〜25.5m 内へずらした線。JSON の P06（海岸から約 26m）に近い）。</summary>
        public const double SandEndM = 22.0, WallTopM = 22.5, PromInM = 25.5;

        /// <summary>段1で作る人の道：森の小道・山道（type＝trail）は段3（設計図にだけ描く）。海辺の遊歩道（P06）は砂浜の帯の一部。</summary>
        public static bool Stage1Path(Line p) => p.type != "trail" && p.id != "P06"; // ★海辺の遊歩道（P06）は、海岸の曲線を内へずらした帯で作る（JSON の線は使わない）
    }

    /// <summary>小さな JSON の読み手（オブジェクト → Dictionary、配列 → List、数 → double、文字 → string、true/false、null）。</summary>
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; var v = Value(s, ref i); return v; }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Value(string s, ref int i)
        {
            Ws(s, ref i); char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true) { Ws(s, ref i); var k = Str(s, ref i); Ws(s, ref i); i++; /* : */ d[k] = Value(s, ref i); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return d; }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true) { l.Add(Value(s, ref i)); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return l; }
            }
            if (c == '"') return Str(s, ref i);
            if (c == 't') { i += 4; return true; }
            if (c == 'f') { i += 5; return false; }
            if (c == 'n') { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (s[i] != '"')
            {
                if (s[i] == '\\') { i++; char e = s[i]; if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; } else sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e); }
                else sb.Append(s[i]);
                i++;
            }
            i++; return sb.ToString();
        }
    }
}
