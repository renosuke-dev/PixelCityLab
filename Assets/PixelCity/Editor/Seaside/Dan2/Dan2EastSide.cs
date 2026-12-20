using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その3c-2 B。A案寄り）：東側の作り直し。学校の柵を 1周閉じる、学校の正門（G1）、競技場の東口（G4）、それぞれの前庭と歩道への道。
    /// 決まり：`Docs/決まり_敷地と道の作り.md`（作る順・数字・点検）、`Docs/決まり_物の作り方.md`（位置と地面は C#、原型は Blender。並べるのは C#）。
    /// 位置は m（走路の中心から。x 東・z 北）。高さは競技場の地面から（学校の台は +1.40）。
    /// - 地面：前庭と歩道への道は、地形の穴（地形の格子 2m にそろえた四角。SeasideGround.Holes）の中を、この C# が 1つの格子で作る（北側のつなぎと同じ「同じ点」の作り）。
    ///   穴の縁の点は、地形の格子の点と同じ位置・同じ高さ（格子の点の間は、地形の辺の上の直線の高さ）。舗装の面は設計の高さ、芝は、舗装と歩道の縁の高さから、今の地形の高さへ 2.5m でなじませる。
    ///   道路の帯（車道・歩道）の下は、歩道の面より下に置いて隠す。歩道の外の縁で、道の面と歩道の面の高さがそろう。
    /// - 柵・門：北側のつなぎの原型（透ける柵 1.8m・門の柱・引き戸。Pipeline/blender/north_link/north_link_parts.py）を、C# で並べる。遠くの形は作らない。
    /// - 競技場の中の道（東の選手の道・待機所への枝）は、Dan2WaitArea の帯。校内の主な道は、Dan2NorthLink.SchoolPaths の帯。
    /// メニュー「PixelCity > 海辺の町（段2） > 東側を作り直す（その3c-2。今の SeasideTown に）」。シーンを保存する。
    /// </summary>
    public static class Dan2EastSide
    {
        const float U = 0.25f;
        public const string RootName = "東側（競技場その3c-2。学校の柵1周・正門・東口の前。2026-12-20）";

        // ================= 設計の数字（m） =================
        /// <summary>学校の柵（管理の範囲）：x −33.6〜91.0、z 61.0〜122.5。東の辺は、学校の敷地の東の端（94.3）から 3.3 下げる（実装メモの案のまま）。</summary>
        public const double SX0 = -33.6, SX1 = 91.0, SZ0 = 61.0, SZ1 = 122.5;
        /// <summary>
        /// ★学校の正門（G1）：東の辺の z 66.0（実装メモの案は z 86。Unity の地形で測ると、案の所は門の外が学校の台より 0.5〜0.75m 高く、いちばん近い歩道まで約 28m。
        /// z 66 なら、門の外の地面と学校の台の差は 0.15m 以内、歩道の外の縁まで約 15m）。通れる幅 6.0（決まりの早見表）。東を向く。
        /// </summary>
        public const double G1X = 91.0, G1Z = 66.0, G1Clear = 6.0;
        public const double PillarHalf = 0.175;
        public static double G1PillarC => G1Clear / 2 + 0.22; // 柱の笠（0.44 角）が、通れる幅に張り出さない位置（北側のつなぎと同じ）
        /// <summary>
        /// 正門の外の前庭（8×8、平ら。学校の台の高さ）と、歩道への道（幅 3.0）。
        /// 2026-12-20（その3c-3 B）：道は、前庭の東の辺のまん中（門の軸 z 66）から東へ出て、★x 101.5 で 45° に南へ折れ、x 104 で東へ戻り、前と同じ z 62〜65（PMz0〜PMz1）を、
        /// 内の歩道の外の縁まで。門の軸のまま東へ行くと、歩道の外の縁が z 66 で x 119.3・z 67.5 で x 122.4 と斜めに遠ざかり（道の両端が歩道に 5.5m ずれて着く）、
        /// 途中に、地面が前庭より 0.5m 高い所（x 109〜113、z 66〜67.5 で +1.92〜1.98）がある（Unity で測った値）。
        /// </summary>
        public const double FMx0 = 91.0, FMx1 = 99.0, FMz0 = 62.0, FMz1 = 70.0, PMz0 = 62.0, PMz1 = 65.0;
        /// <summary>正門への道の折れ（中心の線の x。m）と、隅切り（道が前庭へ広がる所の、45° に角を落とした大きさ。m）。</summary>
        public const double PJx0 = 101.5, PJx1 = 104.0, Cham = 1.0;
        /// <summary>校内の主な道の、正門の内の始まり（前の穴の西の縁。点検の線と、校内の道の帯の始まりに使う）。</summary>
        public const double MainInnerX = 90.05;
        /// <summary>
        /// ★校内の主な道の、門の内の 45° の折れ（中心の線の x。m）：前は (88, 66) → (85.4, 68.6)。正門の下を柱の間まで広げ、45° の隅切りで 3.0m へ細めた所（x 89.06）と、
        /// 折れの内の角の間に、道の幅と同じ 3.0m のまっすぐな所を取るため、2.6m 西へ（前の位置のままだと、北の縁に V字のくびれができた）。
        /// </summary>
        public const double IBx0 = 85.4, IBx1 = 82.8, IBz1 = 68.6;
        /// <summary>東口（G4）：東の柵の線 x 91.8、z 0（SeasideCompact.EastGateZM）。前庭 8×8（平ら。競技場の地面の高さ）、歩道への道（幅 3.0）は x 105.15（歩道の外の縁）まで。</summary>
        public const double G4X = 91.8, FEx0 = 91.8, FEx1 = 99.8, FEz0 = -4.0, FEz1 = 4.0;
        /// <summary>東口から入る道の半分の幅（3.0）、東の選手の道と待機所への枝の半分の幅（2.0）、東の選手の道が北へ曲がる x、待機所への枝の z と終わりの x（テントの西の開いた側）。</summary>
        public const double StemHalfM = 1.5, EastPathHalfM = 1.0, EastPathXM = 63.05, WaitBranchZM = 29.9, WaitBranchEndXM = 81.2;
        /// <summary>地形の穴（m。地形の格子 2m の線にそろえた四角）：東口の前（E）と、正門の前（M）。
        /// 2026-12-20（その3c-3 B）：M の西の縁を 90.05 → 80.05 へ（校内の主な道の、門の内の 2つの折れ〔★(85.4, 66)・(82.8, 68.6)〕を、穴の中の「同じ点」の地面で作るため）。</summary>
        public const double HoleEx0 = 90.05, HoleEz0 = -8.125, HoleEx1 = 106.05, HoleEz1 = 7.875;
        public const double HoleMx0 = 80.05, HoleMz0 = 57.875, HoleMx1 = 118.05, HoleMz1 = 75.875;
        /// <summary>芝を、舗装の高さから今の地形の高さへなじませる幅（m）。</summary>
        public const double Blend = 2.5;

        static float Snap(float v) => Mathf.Round(v * 2f) / 2f;
        static Rect HoleRect(double x0, double z0, double x1, double z1) { var a = Dan2NorthLink.P2(x0, z0); var b = Dan2NorthLink.P2(x1, z1); return Rect.MinMaxRect(Snap(a.x), Snap(a.y), Snap(b.x), Snap(b.y)); }
        public static Rect HoleEU => HoleRect(HoleEx0, HoleEz0, HoleEx1, HoleEz1);
        public static Rect HoleMU => HoleRect(HoleMx0, HoleMz0, HoleMx1, HoleMz1);
        public static Rect[] HolesU => new[] { HoleEU, HoleMU };

        /// <summary>
        /// 予備の場所（作らない。m）：道・門・木・物を置かない。車の門は、柵のまま閉じる。
        /// ★G7 は、正門を z 66 に置いたので、案の z 72 から z 80 へ（門の外の 8×8）。学校の受付は、正門の内の北（正門を見渡せる所）。
        /// </summary>
        public static readonly (string name, double x0, double z0, double x1, double z1)[] Reserves =
        {
            ("車の門 G5（競技場の管理・救急。実装メモの (91.8, −39)。門の外の 8×8）", 91.85, -43.0, 99.85, -35.0),
            ("車の門 G7（学校の管理・救急。★(91, 80)。門の外の 8×8）", 91.05, 76.0, 99.05, 84.0),
            ("学校の受付（★正門の内の北）", 83.0, 71.5, 89.5, 77.0),
            ("選手のトイレ（実装メモの候補）", 69.0, -51.0, 73.0, -46.0),
        };
        /// <summary>予備の場所のうち、四角で持たない物（座標だけ）：南口から観客がスタンドへ行く道（南口 (16, −55.8) → スタンドの下の通路の口 (2, −49.2)・(22, −49.2)。今の競技場の道・南と、スタンドの裏で重なる）。</summary>
        public const string ReserveNote = "南口から観客がスタンドへ行く道：南口 (16, −55.8) → スタンドの下の通路の口 (2, −49.2)・(22, −49.2)（今の競技場の道・南とスタンドの裏で重なるので、四角の予備にはしていない）";

        /// <summary>横断歩道（この一角では、道と車道が交わったら自動で白線、をやめて、1つずつ指定する）：残す＝東口の正面（P01 の西）。正門への道は、車道を渡らない。旧 P15 の白線はなくした。</summary>
        public static readonly (string name, Vector2 p)[] Crosswalks = { ("P01 の西（東口の正面。西岸の生活道路）", new Vector2(109.9f, 0f)) };
        public static bool InCrosswalkArea(Vector2 u) { var (x, z) = Dan2NorthLink.Mm(u); return x > 95 && x < 140 && z > -25 && z < 80; }

        /// <summary>
        /// 道ごとの表（決まりの 2：名前／使う人／時間帯／始まり／終わり／目的／幅／高さの並び／通れる条件）。
        /// </summary>
        public static readonly string[] PathTable =
        {
            "正門への道｜学校へ来る人（登校・来客）｜朝・昼（正門が開いている時）｜西岸の生活道路の内の歩道の外の縁 (≈115, 63.5)｜正門の前庭｜学校へ入る｜3.0｜歩道の高さ → +1.40（前庭）。縦 0.5% 以下・横 0%｜だれでも（門の外）",
            "正門の前庭｜学校へ来る人・待つ人｜朝・昼｜正門への道｜正門 G1｜門の前で待つ・集まる｜8×8｜+1.40 平ら｜だれでも（門の外）",
            "校内の主な道｜学校へ来る人・体育館と平屋の生徒｜朝・昼・放課後｜正門 G1｜平屋の道（→ 平屋の玄関・G2・2階建ての道）。体育館の道は途中で合う｜各棟へ行く｜3.0｜+1.40（帯）｜学校の人・来客（正門の内）",
            "東口への道｜町の人（練習）・記録会の選手｜大会・練習の日｜西岸の生活道路の西の歩道の外の縁 (105.15, 0)（P01 の横断歩道の正面）｜東口の前庭｜競技場へ入る｜3.0｜歩道の高さ（+0.22）→ ±0（前庭）。縦 4.1%・横 0%｜だれでも（門の外）",
            "東口の前庭｜町の人・選手｜大会・練習の日｜東口への道｜東口 G4｜門の前で待つ・集まる｜8×8｜±0 平ら｜だれでも（門の外）",
            "東口から入る道（T字まで）｜町の人・選手｜大会・練習の日｜東口 G4｜東の選手の道（T字）｜走路へまっすぐ出ない｜3.0｜±0（帯）｜競技場の利用者",
            "東の選手の道｜選手｜大会・練習の日・放課後｜東口からの T字（南の端は T字の南の縁でそろえて終える。あとで南へ延ばす：更衣室・本部へ）｜集合の場所（北側のつなぎの敷石へ入る）｜待機所・集合の場所へ｜2.0｜±0（帯）｜競技場の利用者",
            "待機所への枝｜選手｜大会・練習の日｜東の選手の道｜待機のテントの西の開いた側 (81.2, 29.9)｜待つ・荷物を置く｜2.0｜±0（帯）｜競技場の利用者",
        };

        // ================= 地面（穴の中） =================
        /// <summary>
        /// 舗装の区画（m）。2026-12-20（その3c-3 B）：四角から、多角形（反時計回り）に。斜めの縁（隅切り・45° の折れ・歩道の外の縁）は、穴の地面の升を、その線で切る（BuildHole）。
        /// 縁の上の点は、区画の中に数える（同じ点が 2つの区画の縁にあるときは、並びの先の区画）。
        /// </summary>
        sealed class Region
        {
            public string name; public (double x, double z)[] p; public Func<double, double, double> h;
            public bool Contains(double x, double z)
            {
                bool inside = false;
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                {
                    if (SegD(x, z, p[j], p[i]) < 1e-7) return true;
                    if ((p[i].z > z) != (p[j].z > z) && x < (p[j].x - p[i].x) * (z - p[i].z) / (p[j].z - p[i].z) + p[i].x) inside = !inside;
                }
                return inside;
            }
            public double Dist(double x, double z) { if (Contains(x, z)) return 0; double d = double.MaxValue; for (int i = 0; i < p.Length; i++) d = Math.Min(d, SegD(x, z, p[i], p[(i + 1) % p.Length])); return d; }
            public (double, double) Clamp(double x, double z)
            {
                if (Contains(x, z)) return (x, z); double best = double.MaxValue; (double, double) at = (x, z);
                for (int i = 0; i < p.Length; i++) { var q = SegP(x, z, p[i], p[(i + 1) % p.Length]); double d = Math.Sqrt((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)); if (d < best) { best = d; at = q; } }
                return at;
            }
        }
        static (double x, double z) SegP(double x, double z, (double x, double z) a, (double x, double z) b)
        { double dx = b.x - a.x, dz = b.z - a.z, l2 = dx * dx + dz * dz; double t = l2 < 1e-18 ? 0 : Math.Max(0, Math.Min(1, ((x - a.x) * dx + (z - a.z) * dz) / l2)); return (a.x + dx * t, a.z + dz * t); }
        static double SegD(double x, double z, (double x, double z) a, (double x, double z) b) { var q = SegP(x, z, a, b); return Math.Sqrt((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)); }
        static Region Poly(string name, Func<double, double, double> h, params (double x, double z)[] p) => new Region { name = name, h = h, p = p };
        static Region Box(string name, Func<double, double, double> h, double x0, double z0, double x1, double z1) => Poly(name, h, (x0, z0), (x1, z0), (x1, z1), (x0, z1));
        /// <summary>中心の線（m）を、半分の幅 half で、折れの所を斜めに合わせた（角を落とさない）四角の並びにする。始まりと終わりは、線に直角。</summary>
        static List<(double x, double z)[]> MitreBand(IList<(double x, double z)> c, double half)
        {
            int n = c.Count; var L = new (double x, double z)[n]; var R = new (double x, double z)[n];
            (double x, double z) Dir(int i) { double dx = c[i + 1].x - c[i].x, dz = c[i + 1].z - c[i].z, l = Math.Sqrt(dx * dx + dz * dz); return (dx / l, dz / l); }
            for (int i = 0; i < n; i++)
            {
                (double x, double z) nl;
                if (i == 0 || i == n - 1) { var d = Dir(i == 0 ? 0 : n - 2); nl = (-d.z, d.x); }
                else { var d0 = Dir(i - 1); var d1 = Dir(i); var n0 = (x: -d0.z, z: d0.x); var n1 = (x: -d1.z, z: d1.x); double bx = n0.x + n1.x, bz = n0.z + n1.z, bl = Math.Sqrt(bx * bx + bz * bz); bx /= bl; bz /= bl; double k = 1.0 / (bx * n0.x + bz * n0.z); nl = (bx * k, bz * k); }
                L[i] = (c[i].x + nl.x * half, c[i].z + nl.z * half); R[i] = (c[i].x - nl.x * half, c[i].z - nl.z * half);
            }
            var o = new List<(double x, double z)[]>(); for (int i = 0; i + 1 < n; i++) o.Add(new[] { R[i], R[i + 1], L[i + 1], L[i] }); return o; // 進む向きの右 → 左（反時計回り）
        }
        /// <summary>道路の帯（歩道）の外の縁の点（m）：z0 から z1 まで、0.5m ごとに、x を東へ進んで帯に入る所。</summary>
        static List<(double x, double z)> WalkEdge(double z0, double z1, double from)
        {
            var o = new List<(double x, double z)>(); int k = Math.Max(1, (int)Math.Ceiling((z1 - z0) / 0.5 - 1e-9));
            for (int i = 0; i <= k; i++) { double z = z0 + (z1 - z0) * i / k; o.Add((Math.Round(BandEdgeX(z, from), 4), z)); }
            return o;
        }

        /// <summary>歩道の面の高さ（m）：道の高さ（RoadLand）＋歩道の 0.8cm（SeasideRoads.WalkY）。</summary>
        public static double SidewalkTop(double x, double z) { var u = Dan2NorthLink.P2(x, z); return (SeasidePlan.Hr(u.x, u.y) - Dan2NorthLink.Y0) / U + 0.008; }
        /// <summary>
        /// 道路の帯（車道と歩道）の中か、と、帯の外の縁からの深さ（m。外は負）。2026-12-20：道路の中心の線（区間の折れ線）までの距離で決める
        /// （SeasidePlan.RoadDist は、カーブの区間の継ぎ目の外の側に細いすき間があり、帯の中でも「外」になる所があった）。交差点の中は RoadDist も見る。
        /// </summary>
        static (bool inBand, double depth) Band(double x, double z)
        {
            var u = Dan2NorthLink.P2(x, z); var S = SeasidePlan.Shape; var B = SeasidePlan.B; double best = double.MinValue;
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k]; float half = r.HalfLane + Mathf.Max(r.Side(true), r.Side(false));
                for (int j = 1; j < poly.p.Count; j++) { var a = poly.p[j - 1]; var ab = poly.p[j] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-8f) continue; if (Mathf.Abs(u.x - a.x) > 8f && Mathf.Abs(u.x - poly.p[j].x) > 8f) continue; float t = Mathf.Clamp01(Vector2.Dot(u - a, ab) / l2); float d = (a + ab * t - u).magnitude; best = Math.Max(best, (half - d) / U); }
            }
            if (best > 0) return (true, best);
            float rd = SeasidePlan.RoadDist(u.x, u.y); if (rd <= 1e-4f) return (true, 0);
            return (false, best == double.MinValue ? -rd / U : best);
        }
        /// <summary>東口への道の面（m）：前庭の東の縁（x 99.8）で ±0、歩道の外の縁（x 105.15。道路に直角）で歩道の面に合う、ねじれた面 h = (x − 99.8)·(g + c·z)。横の勾配は 0.9% まで（歩道が道路に沿って傾いている分）。</summary>
        public static (double g, double c, double s1, double s2, double cross) EastPathPlane
        {
            get
            {
                double xe = SeasideCompact.P01WestEndM, L = xe - FEx1; double s1 = SidewalkTop(xe, -StemHalfM), s2 = SidewalkTop(xe, StemHalfM);
                double A = s1 / L, B = s2 / L; double g = (A + B) / 2, c = (B - A) / (2 * StemHalfM); double cross = Math.Abs(c) * L; if (cross > 0.009) { c = Math.Sign(c) * 0.009 / L; cross = 0.009; }
                return (g, c, s1, s2, cross);
            }
        }
        /// <summary>
        /// 穴 E（東口の前）の舗装の面。2026-12-20（その3c-3 B）：①東口への道の東の端を、歩道の外の縁（測った線）で終える、②道が前庭へ広がる所に、左右同じ隅切り（1.0m・45°）、
        /// ③門の下を、門 C の柱の内の面の間（5.5m）まで広げ、門の内で 45° に、東口から入る道（3.0）へ細める（穴の西の縁 x 90.05 で 3.0 になる）。前庭は変えない。
        /// </summary>
        static List<Region> RegionsE()
        {
            var ep = EastPathPlane; double xe = SeasideCompact.P01WestEndM, hs = StemHalfM, hc = GateCClear / 2;
            Func<double, double, double> ph = (x, z) => (Math.Min(x, xe) - FEx1) * (ep.g + ep.c * z), flat = (x, z) => 0.0;
            var edge = WalkEdge(-hs, hs, FEx1); var path = new List<(double x, double z)> { (FEx1, -hs) }; path.AddRange(edge); path.Add((FEx1, hs));
            double xs = HoleEx0 + (hc - hs); // 45° に細める所：x 91.3 → 90.05
            return new List<Region>
            {
                Box("東口の前庭", flat, FEx0, FEz0, FEx1, FEz1),
                Poly("東口への道", ph, path.ToArray()),
                Poly("東口への道の隅切り（北）", ph, (FEx1, hs), (FEx1 + Cham, hs), (FEx1, hs + Cham)),
                Poly("東口への道の隅切り（南）", ph, (FEx1, -hs - Cham), (FEx1 + Cham, -hs), (FEx1, -hs)),
                Poly("東口の門の下と内（門 C の柱の間 5.5m → 45° → 3.0m）", flat, (xs, -hc), (FEx0, -hc), (FEx0, hc), (xs, hc), (HoleEx0, hs), (HoleEx0, -hs)),
            };
        }
        /// <summary>z の線の上で、x を東へ進んで、道路の帯に入る所（m）。</summary>
        static double BandEdgeX(double z, double from) { double x = from; while (x < HoleMx1 && !Band(x, z).inBand) x += 0.25; double lo = x - 0.25, hi = x; for (int i = 0; i < 12; i++) { double m = (lo + hi) * 0.5; if (Band(m, z).inBand) hi = m; else lo = m; } return hi; }
        public static (double x, double h) MainPathEnd { get { double zc = (PMz0 + PMz1) / 2; double x = BandEdgeX(zc, FMx1); return (x, SidewalkTop(x, zc)); } }
        /// <summary>
        /// 正門への道の面（m）：前庭の東の縁（x 99）で前庭と同じ高さ（+1.40、平ら）、歩道の外の縁（斜めの縁）で歩道の面に合う、ねじれた面 h = 1.40 + (x − 99)·(g + c·(z − zc))。
        /// 縦の勾配 g、横の勾配は c·(x − 99)（前庭の縁で 0、歩道の縁でいちばん大きい。0.9% まで）。報告に、縁の高さの差を書く。
        /// </summary>
        public static (double g, double c, double x1, double x2, double s1, double s2, double cross) MainPathPlane
        {
            get
            {
                double hp = Dan2NorthLink.HU; double x1 = BandEdgeX(PMz0, FMx1), x2 = BandEdgeX(PMz1, FMx1); double s1 = SidewalkTop(x1, PMz0), s2 = SidewalkTop(x2, PMz1);
                double A = (s1 - hp) / (x1 - FMx1), B = (s2 - hp) / (x2 - FMx1); double g = (A + B) / 2, c = (B - A) / (PMz1 - PMz0);
                double xmax = Math.Max(x1, x2) - FMx1; double cross = Math.Abs(c) * xmax; if (cross > 0.009) { c = Math.Sign(c) * 0.009 / xmax; cross = 0.009; }
                return (g, c, x1, x2, s1, s2, cross);
            }
        }
        /// <summary>正門への道の中心の線（m）：前庭の東の辺のまん中 → 東へ → 45° の折れ → 東へ（z 63.5。歩道の外の縁の先まで）。</summary>
        public static List<(double x, double z)> MainPathCenter => new List<(double x, double z)> { (FMx1, G1Z), (PJx0, G1Z), (PJx1, (PMz0 + PMz1) / 2), (HoleMx1 + 4, (PMz0 + PMz1) / 2) };
        /// <summary>校内の主な道の、門の内の中心の線（m）：広げた所の西の端 → (85.4, 66) → (82.8, 68.6) → 穴の西の縁（Dan2NorthLink.SchoolPaths と同じ点）。</summary>
        public static List<(double x, double z)> InnerPathCenter => new List<(double x, double z)> { (G1X - G1Widen, G1Z), (IBx0, G1Z), (IBx1, IBz1), (HoleMx0, IBz1) };
        /// <summary>正門の下の舗装を、柱の内の面の間（6.09m）まで広げる所：x 91.0 → 90.6（柱の西の面 90.825 の先まで）、そこから 45° で 3.0m へ（x 89.055）。</summary>
        public static double G1PassHalf => G1PillarC - PillarHalf;
        public static double G1Widen => 0.4 + (G1PassHalf - StemHalfM);
        /// <summary>
        /// 穴 M（正門の前）の舗装の面。2026-12-20（その3c-3 B）：前庭は変えない（8×8、+1.40）。道は、前庭の東の辺のまん中から出て 45° に折れ、前と同じ所（z 62〜65）で、歩道の外の縁（測った線）で終える。
        /// 道が前庭へ広がる所は、左右同じ隅切り（1.0m・45°）。正門の下は、柱の内の面の間まで広げ、門の内で 45° に 3.0m へ細めて、校内の主な道（2つの折れは、どちらも斜めに合わせた角）へ。
        /// </summary>
        static List<Region> RegionsM()
        {
            var pl = MainPathPlane; double hp = Dan2NorthLink.HU, zc = (PMz0 + PMz1) / 2, hs = StemHalfM;
            Func<double, double, double> ph = (x, z) => hp + (x - FMx1) * (pl.g + pl.c * (z - zc)), flat = (x, z) => hp;
            var outer = MitreBand(MainPathCenter, hs); var inner = MitreBand(InnerPathCenter, hs);
            // 歩道へ着く区間：西の 2点（折れの斜めの角）と、歩道の外の縁の線
            var last = outer[2]; var end = new List<(double x, double z)> { last[0] }; end.AddRange(WalkEdge(PMz0, PMz1, FMx1)); end.Add(last[3]);
            double ph1 = G1PassHalf, xw = G1X - 0.4, xn = G1X - G1Widen;
            return new List<Region>
            {
                Box("正門の前庭", flat, FMx0, FMz0, FMx1, FMz1),
                Poly("正門への道（前庭から東へ）", ph, outer[0]),
                Poly("正門への道（45° の折れ）", ph, outer[1]),
                Poly("正門への道（歩道へ）", ph, end.ToArray()),
                Poly("正門への道の隅切り（北）", ph, (FMx1, G1Z + hs), (FMx1 + Cham, G1Z + hs), (FMx1, G1Z + hs + Cham)),
                Poly("正門への道の隅切り（南）", ph, (FMx1, G1Z - hs - Cham), (FMx1 + Cham, G1Z - hs), (FMx1, G1Z - hs)),
                Poly("正門の下と内（柱の間 6.09m → 45° → 3.0m）", flat, (xw, G1Z - ph1), (FMx0, G1Z - ph1), (FMx0, G1Z + ph1), (xw, G1Z + ph1), (xn, G1Z + hs), (xn, G1Z - hs)),
                Poly("校内の主な道（門の内。東へ）", flat, inner[0]),
                Poly("校内の主な道（門の内。45° の折れ）", flat, inner[1]),
                Poly("校内の主な道（門の内。西へ、穴の西の縁まで）", flat, inner[2]),
            };
        }

        public sealed class HoleInfo { public string name; public int cells, hidden, tris, boundaryVerts, diagEdges, cutVerts, splitCells, paved, openEdges; public double maxBoundaryDiff, maxAboveWalk; public List<string> notes = new List<string>(); }
        /// <summary>穴の地面の、開いた辺（1つの三角形にしか使われない辺）のうち、穴の縁と、道路の帯の下（作らない升のまわり）を除いた数。位置は 0.01mm で丸めて比べる。</summary>
        static int OpenEdges(MeshB mb, double hx0, double hz0, double hx1, double hz1, List<string> notes) => OpenEdges(mb.AllTris(), hx0, hz0, hx1, hz1, notes);
        static int OpenEdges(List<(Vector3 a, Vector3 b, Vector3 c)> tris, double hx0, double hz0, double hx1, double hz1, List<string> notes)
        {
            var cnt = new Dictionary<((long, long, long), (long, long, long)), int>();
            (long, long, long) K(Vector3 v) => ((long)Math.Round(v.x * 1e5), (long)Math.Round(v.y * 1e5), (long)Math.Round(v.z * 1e5));
            foreach (var (a, b, c) in tris) foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) { var kp = K(p); var kq = K(q); var e = kp.CompareTo(kq) < 0 ? (kp, kq) : (kq, kp); cnt[e] = cnt.TryGetValue(e, out var n) ? n + 1 : 1; }
            int open = 0;
            foreach (var kv in cnt.Where(kv => kv.Value == 1))
            {
                var (p, q) = kv.Key; var mid = new Vector2((p.Item1 + q.Item1) * 0.5e-5f, (p.Item3 + q.Item3) * 0.5e-5f); var (mx, mz) = Dan2NorthLink.Mm(mid);
                bool onEdge = Math.Abs(mx - hx0) < 1e-3 || Math.Abs(mx - hx1) < 1e-3 || Math.Abs(mz - hz0) < 1e-3 || Math.Abs(mz - hz1) < 1e-3; if (onEdge) continue;
                if (Band(mx, mz).inBand || Band(mx, mz).depth > -0.6) continue; // 帯の下で作らない升のまわり（歩道の外の縁から 0.6m の中。升 0.5m）
                open++; if (notes.Count < 4) notes.Add($"開いた辺 ({mx:F2},{mz:F2})");
            }
            return open;
        }

        /// <summary>
        /// 穴の地面の高さ（m）。道路の帯の中：歩道の外の縁から 1.6m までは歩道の面の 2.5cm 下、その先は 17cm 下（見えない）。舗装：設計の高さ。芝：今の地形の高さに、舗装と歩道の縁の高さを、近いほど強く混ぜる（2.5m で 0）。
        /// </summary>
        static double Height(double x, double z, List<Region> regs, bool insideFenceWest, (double x0, double z0, double x1, double z1) hole)
        {
            var (inBand, depth) = Band(x, z);
            if (inBand && depth < 0.03) foreach (var r in regs) if (r.Contains(x, z)) return r.h(x, z); // 2026-12-20（その3c-3）：道の端（歩道の外の縁の線の上の点）は、道の面の高さ
            if (inBand) { double top = SidewalkTop(x, z); return depth < 1.6 ? top - 0.025 : top - 0.008 - 0.16; } // 歩道の外の縁から 1.6m までは歩道の面の 2.5cm 下、その先（歩道の内の 0.4m・縁石・車道）は 17cm 下（格子 0.5m の面が、縁石の先の車道より上に出ない）
            foreach (var r in regs) if (r.Contains(x, z)) return r.h(x, z);
            double nat = Dan2NorthLink.Nat(x, z); double ws = 1, hsum = nat;
            double fade = Math.Min(1, Math.Max(0, Math.Min(Math.Min(x - hole.x0, hole.x1 - x), Math.Min(z - hole.z0, hole.z1 - z)) / 1.0)); // 穴の縁から 1m で、なじませを 0 に（縁の点は地形の高さ）
            foreach (var r in regs) { double d = r.Dist(x, z); if (d >= Blend) continue; double w = 1 / Math.Max(d, 1e-3) - 1 / Blend; w *= w * fade; var (cx, cz) = r.Clamp(x, z); hsum += w * r.h(cx, cz); ws += w; }
            if (-depth < Blend) { double d = -depth; double w = 1 / Math.Max(d, 1e-3) - 1 / Blend; w *= w * fade; hsum += w * SidewalkTop(x, z); ws += w; }
            return hsum / ws;
        }

        sealed class MeshB
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Material> mats = new List<Material>(); readonly List<List<int>> tris = new List<List<int>>();
            public int Key(Material m) { int i = mats.IndexOf(m); if (i < 0) { mats.Add(m); tris.Add(new List<int>()); i = mats.Count - 1; } return i; }
            public void Tri(int key, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-14f) return; var nn = cr.normalized; if (nn.y < 0) { nn = -nn; var t = b; b = c; c = t; var tu = ub; ub = uc; uc = tu; }
                int i0 = v.Count; v.Add(a); v.Add(b); v.Add(c); n.Add(nn); n.Add(nn); n.Add(nn); uv.Add(ua); uv.Add(ub); uv.Add(uc); tris[key].AddRange(new[] { i0, i0 + 1, i0 + 2 });
            }
            public void AddIdx(int key, int i0) => tris[key].AddRange(new[] { i0, i0 + 1, i0 + 2 });
            public int Tris => tris.Sum(t => t.Count) / 3;
            public List<(Vector3 a, Vector3 b, Vector3 c)> AllTris() { var o = new List<(Vector3, Vector3, Vector3)>(); foreach (var t in tris) for (int i = 0; i < t.Count; i += 3) o.Add((v[t[i]], v[t[i + 1]], v[t[i + 2]])); return o; }
            public Material[] UsedMats => Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).Select(i => mats[i]).ToArray();
            public Mesh Save(string path)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = mesh == null; if (isNew) mesh = new Mesh(); else mesh.Clear();
                mesh.name = Path.GetFileNameWithoutExtension(path); mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var used = Enumerable.Range(0, mats.Count).Where(i => tris[i].Count > 0).ToList(); mesh.subMeshCount = used.Count;
                for (int k = 0; k < used.Count; k++) mesh.SetTriangles(tris[used[k]], k);
                mesh.RecalculateBounds(); if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh); return mesh;
            }
        }

        static Material paving; static Vector2 scPaving;
        /// <summary>穴 1つの地面（区切りの格子）。格子の線：地形の格子の線（2m）・舗装の縁・0.5m まで。穴の縁の点は、地形の格子の点の高さ（点の間は直線）。</summary>
        static (MeshB mb, HoleInfo info) BuildHole(string name, double hx0, double hz0, double hx1, double hz1, List<Region> regs)
        {
            var info = new HoleInfo { name = name }; var mb = new MeshB(); int kP = mb.Key(paving);
            List<double> Brk(double lo, double hi, IEnumerable<double> fixedB)
            {
                var b = new List<double>(); for (double g = lo; g <= hi + 1e-6; g += 2.0) b.Add(g); b.AddRange(fixedB.Where(v => v > lo + 1e-6 && v < hi - 1e-6)); b.Sort();
                var d = new List<double>(); foreach (var v in b) if (d.Count == 0 || v - d[d.Count - 1] > 1e-4) d.Add(v);
                var o = new List<double>(); for (int i = 0; i + 1 < d.Count; i++) { int k = Math.Max(1, (int)Math.Ceiling((d[i + 1] - d[i]) / 0.5 - 1e-9)); for (int q = 0; q < k; q++) o.Add(d[i] + (d[i + 1] - d[i]) * q / k); }
                o.Add(d[d.Count - 1]); return o;
            }
            var xs = Brk(hx0, hx1, regs.SelectMany(r => r.p.Select(q => q.x))); var zs = Brk(hz0, hz1, regs.SelectMany(r => r.p.Select(q => q.z))); // 区画の角は、格子の点になる
            int nx = xs.Count - 1, nz = zs.Count - 1; var hv = new double[nx + 1, nz + 1]; var band = new bool[nx + 1, nz + 1];
            // 穴の縁の点：地形の格子の点（2m ごと）の高さ。間の点は、両どなりの格子の点の高さの直線（地形の辺の上）
            double TerrM(double x, double z) { var u = Dan2NorthLink.P2(x, z); return (SeasideGround.TerrainY(u.x, u.y) - Dan2NorthLink.Y0) / U; }
            double EdgeH(double x, double z, bool alongX)
            {
                double s = alongX ? x : z, lo = alongX ? hx0 : hz0; double k = Math.Floor((s - lo) / 2.0 + 1e-9); double g0 = lo + k * 2.0, g1 = Math.Min(g0 + 2.0, alongX ? hx1 : hz1); double t = g1 - g0 < 1e-9 ? 0 : (s - g0) / (g1 - g0);
                double h0 = alongX ? TerrM(g0, z) : TerrM(x, g0), h1 = alongX ? TerrM(g1, z) : TerrM(x, g1); return h0 + (h1 - h0) * t;
            }
            // 2026-12-20：縁の点のうち、道路の帯の中は、中の点と同じ（歩道・車道の下に隠す）。帯の外は、地形の格子の点の高さ（すき間を作らない）
            double BoundaryH(double x, double z, bool alongX)
            {
                var bi = Band(x, z); if (bi.inBand) return Height(x, z, regs, false, (hx0, hz0, hx1, hz1));
                return EdgeH(x, z, alongX);
            }
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
                {
                    double x = xs[i], z = zs[j]; band[i, j] = Band(x, z).inBand;
                    if (j == 0 || j == nz || i == 0 || i == nx) { hv[i, j] = BoundaryH(x, z, j == 0 || j == nz); info.boundaryVerts++; }
                    else hv[i, j] = Height(x, z, regs, false, (hx0, hz0, hx1, hz1));
                    if (band[i, j] && hv[i, j] > SidewalkTop(x, z) - 0.005) info.maxAboveWalk = Math.Max(info.maxAboveWalk, hv[i, j] - SidewalkTop(x, z) + 0.005);
                }
            // 縁の点と、設計の高さ（内の 1つ内側）の差（地形の格子の粗さ。報告に書く）
            for (int i = 1; i < nx; i++) foreach (int j in new[] { 1, nz - 1 }) { int jb = j == 1 ? 0 : nz; if (!band[i, j] && !band[i, jb]) info.maxBoundaryDiff = Math.Max(info.maxBoundaryDiff, Math.Abs(hv[i, j] - hv[i, jb])); }
            for (int j = 1; j < nz; j++) foreach (int i in new[] { 1, nx - 1 }) { int ib = i == 1 ? 0 : nx; if (!band[i, j] && !band[ib, j]) info.maxBoundaryDiff = Math.Max(info.maxBoundaryDiff, Math.Abs(hv[i, j] - hv[ib, j])); }
            // 2026-12-20（その3c-3 B）：区画の斜めの縁（隅切り・45° の折れ・歩道の外の縁）で、升を切る。縁の両端は格子の点（区画の角の x・z を、格子の線に入れた）なので、
            // 縁は、通る升を端から端まで横切る。切った所の点は、同じ所なら同じ点（1µm で丸めた位置で、1つの高さ）を使う → となりの升と、すき間・重なりがない。
            var diag = new List<((double x, double z) a, (double x, double z) b)>();
            foreach (var r in regs) for (int k = 0; k < r.p.Length; k++) { var a = r.p[k]; var b = r.p[(k + 1) % r.p.Length]; if (Math.Abs(a.x - b.x) > 1e-6 && Math.Abs(a.z - b.z) > 1e-6 && !diag.Any(d => (Same(d.a, a) && Same(d.b, b)) || (Same(d.a, b) && Same(d.b, a)))) diag.Add((a, b)); }
            info.diagEdges = diag.Count;
            var cache = new Dictionary<(long, long), (double x, double z, double h, bool band)>();
            (long, long) Key(double x, double z) => ((long)Math.Round(x * 1e6), (long)Math.Round(z * 1e6));
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++) cache[Key(xs[i], zs[j])] = (xs[i], zs[j], hv[i, j], band[i, j]);
            (double x, double z, double h, bool band) Vtx((double x, double z) q)
            {
                var k = Key(q.x, q.z); if (cache.TryGetValue(k, out var v)) return v;
                var nv = (q.x, q.z, Height(q.x, q.z, regs, false, (hx0, hz0, hx1, hz1)), Band(q.x, q.z).inBand); cache[k] = nv; info.cutVerts++; return nv;
            }
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    double x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    var pieces = new List<List<(double x, double z)>> { new List<(double x, double z)> { (x0, z0), (x1, z0), (x1, z1), (x0, z1) } };
                    foreach (var (a, b) in diag)
                    {
                        if (Math.Max(a.x, b.x) <= x0 + 1e-9 || Math.Min(a.x, b.x) >= x1 - 1e-9 || Math.Max(a.z, b.z) <= z0 + 1e-9 || Math.Min(a.z, b.z) >= z1 - 1e-9) continue;
                        if (!SegInBox(a, b, x0, z0, x1, z1)) continue;
                        var np = new List<List<(double x, double z)>>(); foreach (var pc0 in pieces) np.AddRange(SplitByLine(pc0, a, b, x0, z0, x1, z1)); pieces = np;
                        if (pieces.Count > 32) throw new Exception($"{name}：升 ({x0:F2},{z0:F2}) が分かれすぎ（{pieces.Count}）");
                    }
                    if (pieces.Count > 1) info.splitCells++;
                    foreach (var pc0 in pieces)
                    {
                        var vs = pc0.Select(Vtx).ToList(); if (vs.All(v => v.band)) { info.hidden++; continue; } // 道路の帯の下（見えない）は作らない
                        double cx = vs.Average(v => v.x), cz = vs.Average(v => v.z); bool pav = !Band(cx, cz).inBand && regs.Any(r => r.Contains(cx, cz));
                        var pcu = Dan2NorthLink.P2(cx, cz); Material m; Vector2 sc;
                        if (pav) { m = paving; sc = scPaving; } else { var (ca, _, _) = SeaTownBuilder.TopTwo(SeasideGround.Weights(pcu.x, pcu.y)); m = SeaTownBuilder.Mat(ca); sc = PixelAssetUtil.UvScaleFor(m); }
                        int key = mb.Key(m); var ws = vs.Select(v => Dan2NorthLink.W(v.x, v.h, v.z)).ToList();
                        Vector2 UvW(Vector3 w) => new Vector2(w.x * sc.x, w.z * sc.y);
                        for (int t = 1; t + 1 < ws.Count; t++) mb.Tri(key, ws[0], ws[t + 1], ws[t], UvW(ws[0]), UvW(ws[t + 1]), UvW(ws[t]));
                        info.cells++; if (pav) info.paved++;
                    }
                }
            info.tris = mb.Tris; return (mb, info);
        }
        static bool Same((double x, double z) a, (double x, double z) b) => Math.Abs(a.x - b.x) < 1e-6 && Math.Abs(a.z - b.z) < 1e-6;
        /// <summary>線分 a–b が、升（x0..x1, z0..z1）の中を、長さを持って通るか。</summary>
        static bool SegInBox((double x, double z) a, (double x, double z) b, double x0, double z0, double x1, double z1)
        {
            double t0 = 0, t1 = 1, dx = b.x - a.x, dz = b.z - a.z;
            bool Clip(double p, double q) { if (Math.Abs(p) < 1e-15) return q >= 0; double r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } return true; }
            if (!Clip(-dx, a.x - x0) || !Clip(dx, x1 - a.x) || !Clip(-dz, a.z - z0) || !Clip(dz, z1 - a.z)) return false;
            return (t1 - t0) * Math.Sqrt(dx * dx + dz * dz) > 1e-7;
        }
        /// <summary>凸な升の片を、線 a–b で 2つに切る（切らないときは、そのまま）。升の辺の上の切り口は、線の式から直に求める（となりの升と同じ値になる）。</summary>
        static List<List<(double x, double z)>> SplitByLine(List<(double x, double z)> poly, (double x, double z) a, (double x, double z) b, double x0, double z0, double x1, double z1)
        {
            double dx = b.x - a.x, dz = b.z - a.z, len = Math.Sqrt(dx * dx + dz * dz);
            double S((double x, double z) p) { double c = (dx * (p.z - a.z) - dz * (p.x - a.x)) / len; return Math.Abs(c) < 1e-9 ? 0 : c; }
            var s = poly.Select(S).ToList(); if (s.All(v => v >= 0) || s.All(v => v <= 0)) return new List<List<(double x, double z)>> { poly };
            (double x, double z) Cut((double x, double z) p, (double x, double z) q)
            {
                if (Math.Abs(p.x - q.x) < 1e-12 && (Math.Abs(p.x - x0) < 1e-12 || Math.Abs(p.x - x1) < 1e-12)) return (p.x, a.z + (p.x - a.x) * dz / dx);      // 升の縦の辺
                if (Math.Abs(p.z - q.z) < 1e-12 && (Math.Abs(p.z - z0) < 1e-12 || Math.Abs(p.z - z1) < 1e-12)) return (a.x + (p.z - a.z) * dx / dz, p.z);      // 升の横の辺
                double sp = S(p), sq = S(q), t = sp / (sp - sq); return (p.x + (q.x - p.x) * t, p.z + (q.z - p.z) * t);
            }
            var L = new List<(double x, double z)>(); var R = new List<(double x, double z)>();
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count]; double sp = s[i], sq = s[(i + 1) % poly.Count];
                if (sp >= 0) L.Add(p); if (sp <= 0) R.Add(p);
                if ((sp > 0 && sq < 0) || (sp < 0 && sq > 0)) { var c = Cut(p, q); L.Add(c); R.Add(c); }
            }
            double Area(List<(double x, double z)> pg) { double ar = 0; for (int i = 0; i < pg.Count; i++) { var p = pg[i]; var q = pg[(i + 1) % pg.Count]; ar += p.x * q.z - q.x * p.z; } return Math.Abs(ar) * 0.5; }
            return new[] { L, R }.Where(pg => pg.Count >= 3 && Area(pg) > 1e-10).ToList();
        }

        // ================= 柵・門 =================
        static Matrix4x4 At(double x, double h, double z, float yaw = 0f) => Matrix4x4.TRS(Dan2NorthLink.W(x, h, z), Quaternion.Euler(0, yaw, 0), Vector3.one);
        static float YawX(Vector2 d) => Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
        /// <summary>学校の柵の線（m）：東の辺（正門の南・北）、北の辺、西の辺。skipFirst/skipLast：角の柱を、となりの線（北側のつなぎの南の辺の柵を含む）と共有する。</summary>
        public static List<(string name, Vector2 a, Vector2 b, bool skipFirst, bool skipLast)> FenceLines()
        {
            float gS = (float)(G1Z - G1PillarC - PillarHalf - 0.016), gN = (float)(G1Z + G1PillarC + PillarHalf + 0.016);
            return new List<(string, Vector2, Vector2, bool, bool)>
            {
                ("学校の柵（東の辺。正門の南）", new Vector2((float)SX1, (float)SZ0), new Vector2((float)SX1, gS), true, false),
                ("学校の柵（東の辺。正門の北）", new Vector2((float)SX1, gN), new Vector2((float)SX1, (float)SZ1), false, false),
                ("学校の柵（北の辺）", new Vector2((float)SX1, (float)SZ1), new Vector2((float)SX0, (float)SZ1), true, false),
                ("学校の柵（西の辺）", new Vector2((float)SX0, (float)SZ1), new Vector2((float)SX0, (float)SZ0), true, true),
            };
        }
        /// <summary>柵の線の柱の位置（線の始まりからの長さ m）：両端と、地面の折れ目（0.1m ごとに測った勾配が 3% 以上変わる所。0.5m より近い物はまとめる）で区切り、間を 2.0 まで等しく。</summary>
        public static List<double> Stops(Vector2 a, Vector2 b, Func<double, double, double> ground, out int kinks)
        {
            double L = (b - a).magnitude; var dir = (b - a) / (float)L; int n = Math.Max(2, (int)Math.Ceiling(L / 0.1)); var g = new double[n + 1];
            for (int i = 0; i <= n; i++) { var p = a + dir * (float)(L * i / n); g[i] = ground(p.x, p.y); }
            var cand = new List<(double s, double k)>(); double ds = L / n;
            for (int i = 1; i < n; i++) { double k = Math.Abs((g[i + 1] - g[i]) - (g[i] - g[i - 1])) / ds; if (k > 0.03) cand.Add((ds * i, k)); }
            var forced = new List<double>(); foreach (var c in cand.OrderByDescending(c => c.k)) if (forced.All(f => Math.Abs(f - c.s) > 0.5) && c.s > 0.3 && c.s < L - 0.3) forced.Add(c.s);
            kinks = forced.Count; var stops = new List<double> { 0, L }; stops.AddRange(forced); stops.Sort();
            var ss = new List<double>();
            for (int i = 0; i + 1 < stops.Count; i++) { double s0 = stops[i], s1 = stops[i + 1]; int k = Math.Max(1, (int)Math.Ceiling((s1 - s0) / Dan2NorthLink.SchoolPanel - 1e-9)); for (int q = 0; q < k; q++) ss.Add(s0 + (s1 - s0) * q / k); }
            ss.Add(L); return ss;
        }
        public sealed class FenceInfo { public string name; public int posts, panels, kinks; public double length, minClear = double.MaxValue, maxClear; public List<Vector2> postPts = new List<Vector2>(); }
        static FenceInfo SchoolFence(MeshB gb, string name, Vector2 a, Vector2 b, List<double> ss, bool skipFirst, bool skipLast, Func<double, double, double> ground)
        {
            var info = new FenceInfo { name = name }; var kit = Dan2NorthLink.KitMaterial; int key = gb.Key(kit); var post = Dan2NorthLink.Proto("SchoolPost"); var panel = Dan2NorthLink.Proto("SchoolPanel");
            double L = (b - a).magnitude; var dir = (b - a) / (float)L; float yaw = YawX(dir); info.length = L;
            var feet = ss.Select(s => { var p = a + dir * (float)s; return (p, g: ground(p.x, p.y)); }).ToList();
            for (int i = 0; i < feet.Count; i++) { if ((i == 0 && skipFirst) || (i == feet.Count - 1 && skipLast)) continue; var (p, g) = feet[i]; if (post != null) AddProto(gb, key, post, At(p.x, g, p.y, yaw)); info.posts++; info.postPts.Add(p); }
            for (int i = 0; i + 1 < feet.Count; i++)
            {
                var (p0, g0) = feet[i]; var (p1, g1) = feet[i + 1]; double span = (p1 - p0).magnitude; float sx = (float)(span / Dan2NorthLink.SchoolPanel); float k = (float)((g1 - g0) / span);
                var shear = Matrix4x4.identity; shear.m10 = k; var mx = At(p0.x, g0, p0.y, yaw) * shear * Matrix4x4.Scale(new Vector3(sx, 1, 1));
                if (panel != null) AddProto(gb, key, panel, mx); info.panels++;
                for (double s = 0; s <= span + 1e-9; s += Math.Max(0.05, span / Math.Ceiling(span / 0.25))) { var p = Vector2.Lerp(p0, p1, (float)(s / span)); double cl = g0 + (g1 - g0) * s / span + 0.08 - ground(p.x, p.y); info.minClear = Math.Min(info.minClear, cl); info.maxClear = Math.Max(info.maxClear, cl); }
            }
            return info;
        }
        static void AddProto(MeshB gb, int key, Mesh m, Matrix4x4 mx)
        {
            var vs = m.vertices; var ns = m.normals; var us = m.uv;
            for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { var a = mx.MultiplyPoint3x4(vs[t[i]]); var b = mx.MultiplyPoint3x4(vs[t[i + 1]]); var c = mx.MultiplyPoint3x4(vs[t[i + 2]]); AddTriKeep(gb, key, a, b, c, us[t[i]], us[t[i + 1]], us[t[i + 2]], mx.inverse.transpose.MultiplyVector(ns[t[i]]).normalized); } }
        }
        /// <summary>原型の三角形は、向きをそのまま（上を向けない）。</summary>
        static void AddTriKeep(MeshB gb, int key, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 nn)
        {
            var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(cr, nn) < 0) { var t = b; b = c; c = t; var tu = ub; ub = uc; uc = tu; }
            int i0 = gb.v.Count; gb.v.Add(a); gb.v.Add(b); gb.v.Add(c); gb.n.Add(nn); gb.n.Add(nn); gb.n.Add(nn); gb.uv.Add(ua); gb.uv.Add(ub); gb.uv.Add(uc); gb.AddIdx(key, i0);
        }

        public sealed class GateInfo { public string name; public double clear, doorFrom, doorTo, doorX0, doorX1; }
        public static GateInfo G1Gate => new GateInfo { name = "学校の正門（G1）", clear = (G1PillarC - PillarHalf) * 2, doorFrom = G1Z - G1Clear / 2 - 0.05, doorTo = G1Z + G1PillarC + PillarHalf + 0.10 + 2.10, doorX0 = G1X - 0.25 - 0.02, doorX1 = G1X - 0.13 + 0.02 };

        // ================= 2026-12-20（その3c-3 A）：東口の門 C（鉄のフレーム） =================
        // 原型：Pipeline/blender/east_gate/east_gate.py（Claude Code が書いた。Blender 5.2.5 を画面なしで。柱・梁・帯・袖の柵・旗のポール・旗 2色・車止め。1m＝64ドット、絵 1枚・材質 1つ）。
        // 扉は、北側のつなぎの競技場の門の引き戸（GateDoorStadium）を 3枚。位置と、門の中心・幅・扉の止める位置は、ここ（C#）が持つ。
        /// <summary>門 C の数字（m）：通れる幅（柱の内の面の間）、柱の太さ、足の板の張り出し、門の外の端（柵の線の上。前の門と同じ 3.80。柵の端の柱の面まで 1.6cm）、柱の高さ。原型の counts.json と同じ値。</summary>
        public const double GateCClear = 5.5, GateCPillar = 0.25, GateCPlateLip = 0.06, GateCOuter = 3.80, GateCH = 4.2, GateCBandBottom = 3.56;
        /// <summary>★車止め：前庭の上、門の線から 2.2m 外（x 94.0）に 4本（z ±0.75・±2.25。柱の芯の間 1.5m、柱の間 1.39m）。前後 1.5m は、前庭の平らな所。</summary>
        public const double BollardX = 94.0, BollardApothem = 0.06 * 0.92388; public static readonly double[] BollardZ = { -2.25, -0.75, 0.75, 2.25 };
        /// <summary>★旗のポール：前庭の上、門の線から 0.6m 外、門の柱の外（z ±3.4）。旗は、門から外へ（北のポールは北へ、南のポールは南へ）。北＝旗 A（青緑）、南＝旗 B（青）。</summary>
        public const double FlagPoleX = 92.4, FlagPoleZ = 3.4;
        /// <summary>★扉 3枚（引き戸。競技場の側〔西〕で北へ寄せて止める）：柵の線から西へ 0.24・0.30・0.36（足の板の西の端 91.615 より 3.5cm 西）、柱の北の面の 0.10 北（z 3.10）から北へ 2.10。閉めると z −2.80〜2.80（両端は柱の裏）。</summary>
        public static readonly double[] GateCDoorDx = { 0.24, 0.30, 0.36 };
        public static double GateCDoorZ0 => GateCClear / 2 + GateCPillar + 0.10;
        public const string EGModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/EastGate", EGTexDir = PixelAssetUtil.TextureFolder + "/Seaside2/EastGate";
        public const string EGAtlas = "EastGateAtlas.png", EGMat = "M_Sea2_EastGateKit", EGFlagMat = "M_Sea2_EastGateFlagWind";
        public static readonly string[] EGParts = { "EastGateFrame", "EastGatePole", "EastGateFlagA", "EastGateFlagB", "EastGateBollard" };
        public const string GateOldName = "競技場の門（東口（G4））", BoardG4Name = "案内の板（東口（G4））";
        public const string GateCName = "競技場の門（東口（G4）。C 鉄のフレーム。その3c-3）", SwitchName = "東口の門の切り替え（^ 今の門と C・F 旗の揺れ。その3c-3）";
        public const string GateCMeshName = "門 C（柱・梁・帯・袖の柵・旗のポール 2・車止め 4）", GateCDoorName = "門 C の扉（引き戸 3枚・開けた所）", FlagWindName = "旗（揺れる。SG_PixelWindLit）", FlagStaticName = "旗（止まる）";
        static readonly Dictionary<string, Mesh> egProtos = new Dictionary<string, Mesh>();
        static Material egMat, egFlagMat;
        /// <summary>旗の揺れ（SG_PixelWindLit の値）：先の端で 16ドット（1マス 256ドット＝1m 64ドット → 0.25m）、細かい揺れの速さ 1.2。</summary>
        public const float FlagAmpDots = 16f, FlagDotsPerUnit = 256f, FlagFreq = 1.2f;

        static Texture2D ImportTexEG(string p)
        {
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        /// <summary>原型（OBJ）と絵を取り込み、材質 2つ（標準の Lit・旗の揺れる SG_PixelWindLit。絵は同じ）を作る。</summary>
        public static string ImportEastGateKit()
        {
            var log = ImportGateKit(EGTexDir, EGAtlas, EGMat, EGFlagMat, EGModelDir, EGParts, egProtos, out egMat, out egFlagMat);
            return "東口の門 C の原型：" + log;
        }
        /// <summary>門の原型（OBJ）と絵を取り込み、材質 2つ（標準の Lit・旗の揺れる SG_PixelWindLit。絵は同じ）を作る（C と、その3c-4 の C2・C3 で共有）。</summary>
        static string ImportGateKit(string texDir, string atlas, string matName, string flagMatName, string modelDir, string[] parts, Dictionary<string, Mesh> protos, out Material mat, out Material flagMat)
        {
            var log = new List<string>(); protos.Clear(); mat = flagMat = null;
            string tp = $"{texDir}/{atlas}"; if (!File.Exists(tp)) return "絵がない " + tp;
            var tex = ImportTexEG(tp); PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); // 1m＝64ドット＝256ドット/マス（形の UV は OBJ の物。記録のため）
            string mp = $"{PixelAssetUtil.MaterialFolder}/{matName}.mat"; mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = matName }; AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.2f); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            UnityEditor.BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(mat);
            var sg = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PixelCity/Shaders/SG_PixelWindLit.shadergraph"); if (sg == null) return "SG_PixelWindLit がない";
            string fp = $"{PixelAssetUtil.MaterialFolder}/{flagMatName}.mat"; var fm = AssetDatabase.LoadAssetAtPath<Material>(fp);
            if (fm == null) { fm = new Material(sg) { name = flagMatName }; AssetDatabase.CreateAsset(fm, fp); }
            fm.shader = sg; fm.SetTexture("_BaseMap", tex); fm.SetColor("_BaseColor", Color.white); fm.SetFloat("_Smoothness", 0.1f); fm.SetFloat("_Metallic", 0f); fm.SetFloat("_Cutoff", 0.5f);
            fm.SetFloat("_WindAmplitudeDots", FlagAmpDots); fm.SetFloat("_WindDotsPerUnit", FlagDotsPerUnit); fm.SetFloat("_WindFrequency", FlagFreq); EditorUtility.SetDirty(fm); flagMat = fm;
            AssetDatabase.SaveAssets();
            foreach (var stem in parts)
            {
                string op = $"{modelDir}/{stem}.obj"; if (!File.Exists(op)) { log.Add($"{stem}：なし"); continue; }
                AssetDatabase.ImportAsset(op, ImportAssetOptions.ForceUpdate);
                var mi = (ModelImporter)AssetImporter.GetAtPath(op);
                mi.globalScale = U; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
                mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
                mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                var mesh = AssetDatabase.LoadAllAssetsAtPath(op).OfType<Mesh>().FirstOrDefault(); if (mesh == null) { log.Add($"{stem}：形が読めない"); continue; }
                protos[stem] = mesh; log.Add($"{stem} {mesh.triangles.Length / 3}");
            }
            return string.Join("・", log);
        }
        public static Mesh EGProto(string stem) => egProtos.TryGetValue(stem, out var m) ? m : null;

        /// <summary>原型の、左右の印（帯の芯が、門の外〔東〕に 3cm）：帯の高さ（3.60〜4.12m）で、門の軸から 1.9m 以内の頂点の、東西の平均（m。正なら東）。</summary>
        public static double FrameMarkEast()
        {
            var m = EGProto("EastGateFrame"); if (m == null) return double.NaN;
            var vs = m.vertices.Where(v => v.y / U > 3.60 && v.y / U < 4.12 && Math.Abs(v.z / U) < 1.9).ToList(); return vs.Count == 0 ? double.NaN : vs.Average(v => v.x) / U;
        }

        public sealed class GateCInfo { public double baseH; public List<(string what, double x, double z, double foot, double ground)> feet = new List<(string, double, double, double, double)>(); public int tris, doorTris, flagTris; }
        public static GateCInfo GateC = new GateCInfo();
        /// <summary>門 C を置く（前の門〔丸太〕と同じ親の下。前の門は残して、キー ^ で切り替える）。ground は歩く面の高さ（m）。</summary>
        static string PlaceGateC(Func<double, double, double> ground)
        {
            var log = new List<string>(); log.Add(ImportEastGateKit());
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var oldGate = all.FirstOrDefault(t => t.name == GateOldName); if (oldGate == null) return "東口の門 C：前の門がない";
            var parent = oldGate.parent;
            foreach (var t in all.Where(t => t != null && (t.name == GateCName || t.name == SwitchName)).ToList()) Object.DestroyImmediate(t.gameObject);
            var root = new GameObject(GateCName).transform; root.SetParent(parent, false); root.SetSiblingIndex(oldGate.GetSiblingIndex() + 1);
            var info = new GateCInfo(); GateC = info;
            double gx = G4X, gz = SeasideCompact.EastGateZM; info.baseH = ground(gx, gz);
            // 形（柱・梁・帯・袖の柵・旗のポール・車止め）：1つの材質
            if (EGParts.Any(p => EGProto(p) == null) || Dan2NorthLink.Proto("GateDoorStadium") == null) return string.Join("\n", log) + "\n東口の門 C：原型が足りない";
            var gb = new MeshB(); int gk = gb.Key(egMat);
            AddProto(gb, gk, EGProto("EastGateFrame"), At(gx, info.baseH, gz));
            foreach (var sz in new[] { -1.0, 1.0 })
            {
                foreach (var dx in new[] { -(GateCPillar / 2 + GateCPlateLip), GateCPillar / 2 + GateCPlateLip }) foreach (var dz in new[] { GateCClear / 2, GateCClear / 2 + GateCPillar + GateCPlateLip })
                    { double x = gx + dx, z = gz + sz * dz; info.feet.Add(($"柱の足の板の角（{(sz > 0 ? "北" : "南")}）", x, z, info.baseH, ground(x, z))); }
                { double z = gz + sz * (GateCOuter - 0.02); info.feet.Add(($"袖の柵の端の柱（{(sz > 0 ? "北" : "南")}）", gx, z, info.baseH, ground(gx, z))); }
            }
            foreach (var sz in new[] { -1.0, 1.0 })
            {
                double z = gz + sz * FlagPoleZ, h = ground(FlagPoleX, z); AddProto(gb, gk, EGProto("EastGatePole"), At(FlagPoleX, h, z, sz > 0 ? 0f : 180f));
                foreach (var (dx, dz) in new[] { (-0.1, -0.1), (0.1, -0.1), (0.1, 0.1), (-0.1, 0.1) }) info.feet.Add(($"旗のポールの足の板（{(sz > 0 ? "北" : "南")}）", FlagPoleX + dx, z + dz, h, ground(FlagPoleX + dx, z + dz)));
            }
            foreach (var bz in BollardZ)
            {
                double z = gz + bz, h = ground(BollardX, z); AddProto(gb, gk, EGProto("EastGateBollard"), At(BollardX, h, z));
                foreach (var (dx, dz) in new[] { (-0.075, 0.0), (0.075, 0.0), (0.0, -0.075), (0.0, 0.075) }) info.feet.Add(("車止めの足", BollardX + dx, z + dz, h, ground(BollardX + dx, z + dz)));
            }
            var r = Save(root, GateCMeshName, gb, "EastSide_GateC_Mesh.asset"); info.tris = gb.Tris;
            // 扉 3枚（開けた所）：北側のつなぎの材質
            var db = new MeshB(); int dk = db.Key(Dan2NorthLink.KitMaterial); var dr = Dan2NorthLink.Proto("GateDoorStadium");
            foreach (var dx in GateCDoorDx) if (dr != null) AddProto(db, dk, dr, At(gx - dx, ground(gx - dx, gz + GateCDoorZ0 + 1.05), gz + GateCDoorZ0, -90f));
            Save(root, GateCDoorName, db, "EastSide_GateCDoors_Mesh.asset"); info.doorTris = db.Tris;
            // 旗 2枚：同じ形を、揺れる版（SG_PixelWindLit）と止まる版（標準の材質）の 2つの物に
            var fb = new MeshB(); int fk = fb.Key(egMat);
            AddProto(fb, fk, EGProto("EastGateFlagA"), At(FlagPoleX, ground(FlagPoleX, gz + FlagPoleZ), gz + FlagPoleZ, 0f));
            AddProto(fb, fk, EGProto("EastGateFlagB"), At(FlagPoleX, ground(FlagPoleX, gz - FlagPoleZ), gz - FlagPoleZ, 180f));
            var flagMesh = fb.Save($"{SeasideBuilder.Folder}/EastSide_GateCFlags_Mesh.asset"); info.flagTris = fb.Tris;
            Obj(root, FlagWindName, flagMesh, new[] { egFlagMat }); Obj(root, FlagStaticName, flagMesh, new[] { egMat });
            // 切り替え（^・F）は、その3c-4 から PlaceEastGates が作る（C2・C・今の門。C3 は本人の決定で外した）
            double worstFoot = info.feet.Max(f => Math.Abs(f.foot - f.ground));
            log.Add($"東口の門 C：({gx},{gz})、地面 {info.baseH:F3}m、三角形 {info.tris}（扉 {info.doorTris}・旗 {info.flagTris}）、足 {info.feet.Count} か所で地面との差 いちばん {worstFoot * 1000:F2}mm、左右の印（帯の芯）東 {FrameMarkEast() * 100:F1}cm");
            return string.Join("\n", log);
        }

        /// <summary>
        /// 2026-12-20（その3c-3）：東口の門 C と、東側の穴の地面の点検（海辺の町の点検の表に足す。合格は 0）。G は歩く面の高さ（m。最後の面に上から光線）。
        /// ①通れる幅に物が入る ②閉めたときのすき間 ③扉の動く範囲と、柵・道・車止め・旗のポール・案内の板 ④車止めの間と前後の平ら ⑤足と地面の差 ⑥左右の鏡写し ⑦穴の地面の開いた辺。
        /// </summary>
        public static void GateCRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, Func<double, double, double?> G)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.FirstOrDefault(t => t.name == GateCName); var mf = root != null ? root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == GateCMeshName) : null;
            if (mf == null || mf.sharedMesh == null) { rows.Add(("東口の門 C：門がない", 1, "")); return; }
            double gx = G4X, gz = SeasideCompact.EastGateZM; var ws = mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)).Select(w => { var (x, z) = Dan2NorthLink.Mm(new Vector2(w.x, w.z)); return (x, h: (w.y - Dan2NorthLink.Y0) / U, z); }).ToList();
            // ① 通れる幅（柱の内の面の間 5.5m）に、帯より下で入る形の頂点（柵の線から ±0.5m）と、開けた扉
            var frame = ws.Where(w => Math.Abs(w.x - gx) < 0.5).ToList(); double hb = frame.Min(w => w.h);
            int inClear = frame.Count(w => w.h - hb < GateCBandBottom - 0.001 && Math.Abs(w.z - gz) < GateCClear / 2 - 1e-4);
            double pIn = frame.Where(w => w.h - hb < GateCBandBottom - 0.01 && Math.Abs(w.z - gz) > 1.0).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(9).Min(); // 帯より下の、いちばん内の頂点（柱・足の板・ボルト・袖の柵）
            double bandLow = frame.Where(w => Math.Abs(w.z - gz) < 1.9 && w.h - hb > 3.0).Select(w => w.h - hb).DefaultIfEmpty(9).Min();
            if (GateCDoorZ0 < GateCClear / 2) inClear++;
            rows.Add(("東口の門 C：通れる幅 5.5m（柱の内の面の間）に、柱・足の板・ボルト・袖の柵・開けた扉が入る", inClear, $"柱・足の板の内の面 ±{pIn:F4}m、帯の下の端の高さ {bandLow:F3}m、開けた扉の南の端 z {gz + GateCDoorZ0:F2}"));
            // ② 閉めたときのすき間：柱の外の面と袖の柵、袖の柵の端と競技場の柵の端の柱の面、閉めた扉の両端と柱
            double postFace = (SeasideCompact.GateOuterHalf + SeasideCompact.GateGap) * 4; // 競技場の柵の端の柱の、門の側の面（m）
            // 袖の柵は柵の線の ±2cm（x）、柱の面は ±12.5cm、足の板は ±18.5cm、ボルトは 14.2〜16.8cm（形の頂点の東西の位置で分ける）
            double sideEnd = frame.Where(w => w.h - hb < 1.05 && Math.Abs(w.x - gx) < 0.05).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(0).Max();
            double sideIn = frame.Where(w => w.h - hb < 1.05 && Math.Abs(w.x - gx) < 0.05 && Math.Abs(w.z - gz) > 2.0).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(9).Min();
            double pillarOut = frame.Where(w => w.h - hb < 4.19 && Math.Abs(Math.Abs(w.x - gx) - GateCPillar / 2) < 0.005).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(0).Max();
            double closedHalf = (GateCDoorDx.Length * 2.10 - 0.35 * (GateCDoorDx.Length - 1)) / 2; // 閉めた 3枚（重なり 0.35 ずつ）の半分の長さ
            var gaps = new List<(string, double)> { ("袖の柵の端と競技場の柵の端の柱", postFace - sideEnd), ("柱の外の面と袖の柵", sideIn - pillarOut), ("閉めた扉の端と柱の裏（足りない長さ）", GateCClear / 2 - closedHalf) };
            rows.Add(("東口の門 C：閉めたとき、柱と袖の柵・袖の柵と柵・扉と柱の間に 2cm を超えるすき間", gaps.Count(g => g.Item2 > 0.02), string.Join("／", gaps.Select(g => $"{g.Item1} {g.Item2 * 100:F1}cm")) + $"（柱の外の面 {pillarOut:F3}・袖の柵の端 {sideEnd:F3}・柵の端の柱の面 {postFace:F3}、閉めた扉 z ±{closedHalf:F2}）"));
            // ③ 扉の動く範囲（開けた所、と閉める途中）：柵・道・車止め・旗のポール・案内の板
            double dx0 = gx - GateCDoorDx.Max() - 0.02, dx1 = gx - GateCDoorDx.Min() + 0.02, dz0 = gz + GateCDoorZ0, dz1 = dz0 + 2.10;
            var obst = new List<(string n, double x0, double z0, double x1, double z1)>
            {
                ("競技場の柵（東の辺。内の横の棒まで 12.4cm）", gx - 0.124, gz + postFace, gx + 0.07, gz + 60), ("足の板（北の柱）", gx - GateCPillar / 2 - GateCPlateLip, gz + GateCClear / 2, gx + GateCPillar / 2 + GateCPlateLip, gz + GateCClear / 2 + GateCPillar + GateCPlateLip),
                ("東口から入る道（3.0）と門の下の舗装", HoleEx0, gz - StemHalfM, gx, gz + GateCClear / 2), ("旗のポールの足の板（北）", FlagPoleX - 0.1, gz + FlagPoleZ - 0.1, FlagPoleX + 0.1, gz + FlagPoleZ + 0.1),
                ("車止め（北の端）", BollardX - 0.075, gz + BollardZ.Max() - 0.075, BollardX + 0.075, gz + BollardZ.Max() + 0.075),
            };
            var board = all.FirstOrDefault(t => t.name == BoardG4Name); if (board != null) { var rs = board.GetComponentsInChildren<Renderer>(true); if (rs.Length > 0) { var b = rs.Select(x => x.bounds).Aggregate((p, q) => { p.Encapsulate(q); return p; }); var (bx0, bz0) = Dan2NorthLink.Mm(new Vector2(b.min.x, b.min.z)); var (bx1, bz1) = Dan2NorthLink.Mm(new Vector2(b.max.x, b.max.z)); obst.Add(("案内の板", bx0, bz0, bx1, bz1)); } }
            int hitsOpen = obst.Count(o => !(o.x1 <= dx0 || o.x0 >= dx1 || o.z1 <= dz0 || o.z0 >= dz1));
            int hitsMove = obst.Where(o => !o.n.StartsWith("東口から入る道") && !o.n.StartsWith("足の板")).Count(o => !(o.x1 <= dx0 || o.x0 >= dx1 || o.z1 <= gz - closedHalf || o.z0 >= dz1));
            rows.Add(("東口の門 C：扉の動く範囲が、柵・道・車止め・旗のポール・案内の板・足の板と重なる", hitsOpen + hitsMove, $"開けた所 x {dx0:F2}〜{dx1:F2}・z {dz0:F2}〜{dz1:F2}（重なり {hitsOpen}）、閉める途中 z {gz - closedHalf:F2}〜{dz1:F2}（道と足の板の上を除いて重なり {hitsMove}）。足の板の西の端まで {(gx - GateCPillar / 2 - GateCPlateLip - dx1) * 100:F1}cm"));
            // ④ 車止め：柱の間（0.9m 以上）と、前後 1.5m の平ら（地面の高さの差 1cm まで）
            var bz = BollardZ.OrderBy(z => z).ToList(); double minGap = Enumerable.Range(1, bz.Count - 1).Min(i => bz[i] - bz[i - 1] - 2 * BollardApothem);
            double lo = double.MaxValue, hi = double.MinValue; for (double x = BollardX - 1.5; x <= BollardX + 1.5 + 1e-9; x += 0.25) for (double z = bz[0]; z <= bz[bz.Count - 1] + 1e-9; z += 0.25) { var g = G(x, gz + z); if (!g.HasValue) continue; lo = Math.Min(lo, g.Value); hi = Math.Max(hi, g.Value); }
            rows.Add(("東口の門 C：車止めの間が 0.9m より狭い・前後 1.5m が平らでない（差 1cm 超）", (minGap < 0.9 ? 1 : 0) + (hi - lo > 0.01 ? 1 : 0), $"柱の間 {minGap:F3}m（{bz.Count}本、芯の間 {bz[1] - bz[0]:F2}m）、前後 1.5m の高さの差 {(hi - lo) * 100:F2}cm"));
            // ⑤ 足と地面（最後の面）の差
            var spots = new List<(string what, double x, double z, double r)>();
            foreach (var sz in new[] { -1.0, 1.0 })
            {
                foreach (var dx in new[] { -(GateCPillar / 2 + GateCPlateLip), GateCPillar / 2 + GateCPlateLip }) foreach (var dz in new[] { GateCClear / 2, GateCClear / 2 + GateCPillar + GateCPlateLip }) spots.Add(("柱の足の板の角", gx + dx, gz + sz * dz, 0.005));
                spots.Add(("袖の柵の端の柱", gx, gz + sz * (GateCOuter - 0.02), 0.03));
                foreach (var dx in new[] { -0.1, 0.1 }) foreach (var dz in new[] { -0.1, 0.1 }) spots.Add(("旗のポールの足の板の角", FlagPoleX + dx, gz + sz * FlagPoleZ + dz, 0.005));
            }
            foreach (var z in BollardZ) spots.Add(("車止めの足", BollardX, gz + z, 0.08));
            var feet = new List<(string what, double d)>();
            foreach (var sp in spots) { var near = ws.Where(w => Math.Sqrt((w.x - sp.x) * (w.x - sp.x) + (w.z - sp.z) * (w.z - sp.z)) < sp.r).ToList(); var g = G(sp.x, sp.z); if (near.Count == 0 || !g.HasValue) { feet.Add((sp.what + "（測れない）", 1)); continue; } feet.Add((sp.what, Math.Abs(near.Min(w => w.h) - g.Value))); }
            rows.Add(("東口の門 C：柱・袖の柵・旗のポール・車止めの足と、地面の差が 1mm を超える", feet.Count(f => f.d > 0.001), $"足 {feet.Count} か所、いちばん大きい差 {feet.Select(f => f.d).DefaultIfEmpty(0).Max() * 1000:F2}mm"));
            // ⑥ 左右の鏡写し（原型の帯の芯が、門の外〔東〕に 3cm あるはず）
            double mark = ws.Where(w => Math.Abs(w.x - gx) < 0.5 && w.h - hb > 3.60 && w.h - hb < 4.12 && Math.Abs(w.z - gz) < 1.9).Select(w => w.x - gx).DefaultIfEmpty(double.NaN).Average();
            rows.Add(("東口の門 C：左右が鏡写し（帯の芯が門の外〔東〕に寄っていない）", mark > 0.02 && mark < 0.04 ? 0 : 1, $"帯の芯 東 {mark * 100:F2}cm（原型 +3.00cm）"));
            // ⑦ 東側の穴の地面の、開いた辺（穴の縁・道路の帯の下を除く）
            int openAll = 0; var openNote = new List<string>();
            foreach (var (hn, x0, z0, x1, z1) in new[] { (HoleEName, HoleEx0, HoleEz0, HoleEx1, HoleEz1), (HoleMName, HoleMx0, HoleMz0, HoleMx1, HoleMz1) })
            {
                var hm = all.Select(t => t.GetComponent<MeshFilter>()).FirstOrDefault(m => m != null && m.name == hn && m.sharedMesh != null); if (hm == null) { openAll++; openNote.Add(hn + "：ない"); continue; }
                var vs = hm.sharedMesh.vertices.Select(v => hm.transform.TransformPoint(v)).ToArray(); var tl = new List<(Vector3, Vector3, Vector3)>();
                for (int s = 0; s < hm.sharedMesh.subMeshCount; s++) { var t = hm.sharedMesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) tl.Add((vs[t[i]], vs[t[i + 1]], vs[t[i + 2]])); }
                var notes = new List<string>(); int o = OpenEdges(tl, x0, z0, x1, z1, notes); openAll += o; openNote.Add($"{hn} {o}（三角形 {tl.Count}）{string.Join("・", notes)}");
            }
            rows.Add(("東側の穴の地面：開いた辺（すき間。穴の縁・道路の帯の下を除く）", openAll, string.Join("／", openNote)));
        }

        // ================= 2026-12-20（その3c-4）：東口の門 C2・C3（太い柱・デザインを変える・旗は 1つ） =================
        // 原型：Pipeline/blender/east_gate/east_gate_c2.py・east_gate_c3.py（共有の部品は east_gate_kit2.py。Claude Code が書いた。Blender 5.2.5 を画面なしで）。
        // 石（C2 の台座・C3 の門柱）は、北の門の柱と同じ絵（Steps.png）と材質（M_Sea2_NorthLinkKit）。ほかは EastGate2Atlas（1m＝64ドット）。
        // 位置・門の中心・旗のポールと車止めの位置・扉の止める位置は、ここ（C#）が持つ。C（その3c-3）は残し、キー ^ で C2 → C → 今の門（丸太）。
        // 2026-12-20：本人の決定で、東口の門は C2。C3 はシーン・切り替え・点検から外した（原型のスクリプト east_gate_c3.py と counts_c3.json は Pipeline に残す。Unity の形のファイルは消した）。
        public sealed class Gate2Ver
        {
            public string key, label, rootName, meshName, doorName, frame, stone;
            /// <summary>通れる幅の上の、いちばん低い所（m。C2 骨組みの下の横の材、C3 箱の梁の下の縁）、袖の柵の高さ、左右の印（原型の counts の値）と、測る高さ。</summary>
            public double passageH, sideH, markEast, markLo, markHi;
            /// <summary>無地の帯の正面（帯のばらつきを測る所。原型の座標：東の面 x、南北の半分の幅、下と上の高さ。m）。</summary>
            public double bandX, bandHalf, bandZ0, bandZ1;
        }
        /// <summary>★C2・C3 の共通の数字（m）：台座・門柱の内の面 2.79（笠の内の面 2.75 で、通れる幅 5.50）、外の面 3.49（笠 3.53）、東西の半分 0.35（笠 0.39）。</summary>
        public const double Gate2BodyIn = 2.79, Gate2BodyOut = 3.49, Gate2CapIn = 2.75, Gate2CapOut = 3.53, Gate2BodyHalfX = 0.35, Gate2CapHalfX = 0.39;
        /// <summary>★旗のポール 1本：門の北の脇（前庭の上、門の線から 0.8m 外、z 3.7。足の板 0.22 角は前庭の中）。旗は北へ。</summary>
        public const double Gate2PoleX = 92.6, Gate2PoleZ = 3.7, Gate2PolePlate = 0.22;
        /// <summary>車止め 4本（位置は C と同じ。太さ 0.16＝8角の角の間。平らな面の間の半分 0.0739）。</summary>
        public const double Gate2BollardX = 94.0, Gate2BollardApothem = 0.08 * 0.92388;
        /// <summary>★扉 3枚（引き戸）：台座・門柱の裏（西の面 x 91.45、笠 91.41）の、さらに西（柵の線から 0.45・0.51・0.57）。開けた所は、笠の内の面の 0.10 北（z 2.85）から北へ 2.10（台座・門柱の裏に、一部が隠れる）。</summary>
        public static readonly double[] Gate2DoorDx = { 0.45, 0.51, 0.57 };
        public const double Gate2DoorZ0 = Gate2CapIn + 0.10;
        public const string EG2ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/EastGate2", EG2TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/EastGate2";
        public const string EG2Atlas = "EastGate2Atlas.png", EG2Mat = "M_Sea2_EastGate2Kit", EG2FlagMat = "M_Sea2_EastGate2FlagWind";
        public static readonly string[] EG2Parts = { "EastGateC2Frame", "EastGateC2Stone", "EastGate2Pole", "EastGate2Flag", "EastGate2Bollard" };
        public static readonly Gate2Ver GateC2 = new Gate2Ver
        {
            key = "C2", label = "C2（石の台座と、鉄の骨組みの梁。その3c-4）", rootName = "競技場の門（東口（G4）。C2 石の台座と鉄の骨組みの梁。その3c-4）",
            meshName = "門 C2（石の台座・鉄の柱・骨組みの梁・帯・袖の柵・旗のポール 1・車止め 4）", doorName = "門 C2 の扉（引き戸 3枚・開けた所）", frame = "EastGateC2Frame", stone = "EastGateC2Stone",
            passageH = 4.10, sideH = 0.90, markEast = 0.02, markLo = 4.19, markHi = 4.71, bandX = 0.195, bandHalf = 2.16, bandZ0 = 4.20, bandZ1 = 4.70,
        };
        /// <summary>シーンに置く C2 系の版（本人の決定で C2 だけ）。外した版の、シーンの物の名前（あれば消す）。</summary>
        public static readonly Gate2Ver[] Gate2Vers = { GateC2 };
        public static readonly string[] Gate2RetiredRoots = { "競技場の門（東口（G4）。C3 太い門柱と箱の梁。その3c-4）" };
        public const string Switch4Name = "東口の門の切り替え（^ C2・C・今の門、F 旗の揺れ。C2 に決定）";
        static readonly string[] OldSwitchNames = { "東口の門の切り替え（^ C2・C3・C・今の門、F 旗の揺れ。その3c-4）" };
        static readonly Dictionary<string, Mesh> eg2Protos = new Dictionary<string, Mesh>();
        static Material eg2Mat, eg2FlagMat;
        public static Mesh EG2Proto(string stem) => eg2Protos.TryGetValue(stem, out var m) ? m : null;
        public static string ImportEastGateKit2() => "東口の門 C2 の原型：" + ImportGateKit(EG2TexDir, EG2Atlas, EG2Mat, EG2FlagMat, EG2ModelDir, EG2Parts, eg2Protos, out eg2Mat, out eg2FlagMat);

        public sealed class Gate2Info { public double baseH; public int tris, stoneTris, doorTris, flagTris; }
        public static readonly Dictionary<string, Gate2Info> Gate2Infos = new Dictionary<string, Gate2Info>();
        /// <summary>C2 系の版を 1つ置く（C の門の次に）。ground は歩く面の高さ（m）。</summary>
        static string PlaceGate2(Func<double, double, double> ground, Gate2Ver ver, Transform parent, int sibling)
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all.Where(t => t != null && t.name == ver.rootName).ToList()) Object.DestroyImmediate(t.gameObject);
            var dr = Dan2NorthLink.Proto("GateDoorStadium");
            if (new[] { ver.frame, ver.stone, "EastGate2Pole", "EastGate2Flag", "EastGate2Bollard" }.Any(p => EG2Proto(p) == null) || dr == null || Dan2NorthLink.KitMaterial == null) return $"東口の門 {ver.key}：原型が足りない";
            var root = new GameObject(ver.rootName).transform; root.SetParent(parent, false); root.SetSiblingIndex(Mathf.Min(sibling, parent.childCount - 1));
            var info = new Gate2Info(); Gate2Infos[ver.key] = info;
            double gx = G4X, gz = SeasideCompact.EastGateZM; info.baseH = ground(gx, gz);
            // 形：自分の絵（鉄・帯・旗のポール・車止め）と、石（北の門の柱と同じ材質）の 2つ
            var gb = new MeshB(); int gk = gb.Key(eg2Mat), sk = gb.Key(Dan2NorthLink.KitMaterial);
            AddProto(gb, gk, EG2Proto(ver.frame), At(gx, info.baseH, gz));
            int t0 = gb.Tris; AddProto(gb, sk, EG2Proto(ver.stone), At(gx, info.baseH, gz)); info.stoneTris = gb.Tris - t0;
            double pz = gz + Gate2PoleZ, ph = ground(Gate2PoleX, pz); AddProto(gb, gk, EG2Proto("EastGate2Pole"), At(Gate2PoleX, ph, pz));
            foreach (var bz in BollardZ) { double z = gz + bz; AddProto(gb, gk, EG2Proto("EastGate2Bollard"), At(Gate2BollardX, ground(Gate2BollardX, z), z)); }
            Save(root, ver.meshName, gb, $"EastSide_Gate{ver.key}_Mesh.asset"); info.tris = gb.Tris;
            // 扉 3枚（開けた所）
            var db = new MeshB(); int dk = db.Key(Dan2NorthLink.KitMaterial);
            foreach (var dx in Gate2DoorDx) AddProto(db, dk, dr, At(gx - dx, ground(gx - dx, gz + Gate2DoorZ0 + 1.05), gz + Gate2DoorZ0, -90f));
            Save(root, ver.doorName, db, $"EastSide_Gate{ver.key}Doors_Mesh.asset"); info.doorTris = db.Tris;
            // 旗 1枚：揺れる版（SG_PixelWindLit）と止まる版（標準の材質）
            var fb = new MeshB(); int fk = fb.Key(eg2Mat); AddProto(fb, fk, EG2Proto("EastGate2Flag"), At(Gate2PoleX, ph, pz));
            var flagMesh = fb.Save($"{SeasideBuilder.Folder}/EastSide_Gate{ver.key}Flag_Mesh.asset"); info.flagTris = fb.Tris;
            Obj(root, FlagWindName, flagMesh, new[] { eg2FlagMat }); Obj(root, FlagStaticName, flagMesh, new[] { eg2Mat });
            return $"東口の門 {ver.key}：({gx},{gz})、地面 {info.baseH:F3}m、三角形 {info.tris}（うち石 {info.stoneTris}）・扉 {info.doorTris}・旗 {info.flagTris}";
        }

        /// <summary>東口の門を、C（その3c-3）・C2 の順に置き（外した C3 は消す）、切り替え（^：C2 → C → 今の門〔丸太〕。始めは C2。F：旗の揺れる／止まる）を作る。rebuildC が false なら、今ある C は作り直さない（シーンの差を小さくする）。</summary>
        static string PlaceEastGates(Func<double, double, double> ground, bool rebuildC = true)
        {
            var log = new List<string> { rebuildC ? PlaceGateC(ground) : "東口の門 C：作り直さない（今ある物）", ImportEastGateKit2() };
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var oldGate = all.FirstOrDefault(t => t.name == GateOldName); var c = all.FirstOrDefault(t => t.name == GateCName);
            if (oldGate == null || c == null) { log.Add("東口の門：今の門か C がない"); return string.Join("\n", log); }
            var parent = c.parent;
            foreach (var t in all.Where(t => t != null && Gate2RetiredRoots.Contains(t.name)).ToList()) { log.Add($"外した版を消した：{t.name}"); Object.DestroyImmediate(t.gameObject); }
            foreach (var v in Gate2Vers) log.Add(PlaceGate2(ground, v, parent, c.GetSiblingIndex() + 1 + Array.IndexOf(Gate2Vers, v)));
            all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all.Where(t => t != null && (t.name == SwitchName || t.name == Switch4Name || OldSwitchNames.Contains(t.name))).ToList()) Object.DestroyImmediate(t.gameObject);
            var roots = Gate2Vers.Select(v => all.FirstOrDefault(t => t != null && t.name == v.rootName)).ToList();
            if (roots.Any(r => r == null)) { log.Add("東口の門：C2 がない"); return string.Join("\n", log); }
            GameObject Child(Transform r, string n) { var t = r.Find(n); return t != null ? t.gameObject : null; }
            var sw = new GameObject(Switch4Name); sw.transform.SetParent(parent, false); sw.transform.SetSiblingIndex(roots[roots.Count - 1].GetSiblingIndex() + 1);
            var kv = sw.AddComponent<KeyVersions>(); kv.title = "競技場の東口の門"; kv.key = UnityEngine.InputSystem.Key.Equals; kv.keyLabel = "^"; kv.labelRow = 102;
            kv.versions = Gate2Vers.Select((v, i) => new KeyVersions.Version { label = v.label, show = new[] { roots[i].gameObject } })
                .Concat(new[] { new KeyVersions.Version { label = "C（鉄のフレーム。その3c-3。旗 2）", show = new[] { c.gameObject } }, new KeyVersions.Version { label = "今の門（丸太。Sea2_ForestGate）", show = new[] { oldGate.gameObject } } }).ToArray();
            kv.index = 0; kv.Apply();
            var kf = sw.AddComponent<KeyVersions>(); kf.title = "東口の門の旗"; kf.key = UnityEngine.InputSystem.Key.F; kf.keyLabel = "F"; kf.labelRow = 126;
            var gates = roots.Concat(new[] { c }).ToArray();
            kf.versions = new[]
            {
                new KeyVersions.Version { label = "揺れる（SG_PixelWindLit）", show = gates.Select(g => Child(g, FlagWindName)).Where(g => g != null).ToArray() },
                new KeyVersions.Version { label = "止まる", show = gates.Select(g => Child(g, FlagStaticName)).Where(g => g != null).ToArray() },
            };
            kf.index = 0; kf.Apply();
            EditorUtility.SetDirty(kv); EditorUtility.SetDirty(kf);
            log.Add($"切り替え：^ {string.Join(" → ", kv.versions.Select(v => v.label))}（始めは {kv.Label}）、F 旗 {kf.versions[0].show.Length}・{kf.versions[1].show.Length} 枚の組");
            return string.Join("\n", log);
        }

        /// <summary>
        /// 2026-12-20（その3c-4）：東口の門 C2 の点検（海辺の町の点検の表に足す。合格は 0。版ごとに 6行。C3 は外した）。G は歩く面の高さ（m）。
        /// ①通れる幅に物が入る ②閉めたときのすき間 ③扉の動く範囲 ④車止めの間と前後の平ら ⑤足と地面の差 ⑥左右の鏡写し。
        /// </summary>
        public static void Gate2Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, Func<double, double, double?> G, Gate2Ver ver)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var root = all.FirstOrDefault(t => t.name == ver.rootName); var mf = root != null ? root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == ver.meshName) : null;
            string P = $"東口の門 {ver.key}：";
            if (mf == null || mf.sharedMesh == null) { rows.Add((P + "門がない", 1, "")); return; }
            double gx = G4X, gz = SeasideCompact.EastGateZM; var mesh = mf.sharedMesh;
            List<(double x, double h, double z)> World(IEnumerable<int> idx) { var vs = mesh.vertices; return idx.Select(i => mf.transform.TransformPoint(vs[i])).Select(w => { var (x, z) = Dan2NorthLink.Mm(new Vector2(w.x, w.z)); return (x, h: (double)((w.y - Dan2NorthLink.Y0) / U), z); }).ToList(); }
            var ws = World(Enumerable.Range(0, mesh.vertexCount));
            var stoneIdx = mesh.subMeshCount > 1 ? new HashSet<int>(mesh.GetTriangles(1)) : new HashSet<int>(); // 2つ目の区画は石（MeshB の Key の順）
            var frame = ws.Where(w => Math.Abs(w.x - gx) < 0.5).ToList(); double hb = frame.Min(w => w.h);
            // ① 通れる幅（笠の内の面の間 5.5m）に、梁の下で入る形の頂点（柵の線から ±0.5m。旗のポール・車止めは外）と、開けた扉
            int inClear = frame.Count(w => w.h - hb < ver.passageH - 0.001 && Math.Abs(w.z - gz) < GateCClear / 2 - 1e-4);
            double pIn = frame.Where(w => w.h - hb < ver.passageH - 0.01 && Math.Abs(w.z - gz) > 1.0).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(9).Min();
            // 通れる幅の上のいちばん低い所：三角形ごとに（横の材のように、頂点が通れる幅の外にあって、上を渡る面も数える）。柵の線から ±0.5m、高さ 2m より上
            double low = 9; var tri = mesh.triangles;
            for (int i = 0; i < tri.Length; i += 3)
            {
                var a = ws[tri[i]]; var b = ws[tri[i + 1]]; var c = ws[tri[i + 2]];
                if (Math.Max(a.x, Math.Max(b.x, c.x)) < gx - 0.5 || Math.Min(a.x, Math.Min(b.x, c.x)) > gx + 0.5) continue;
                double z0 = Math.Min(a.z, Math.Min(b.z, c.z)) - gz, z1 = Math.Max(a.z, Math.Max(b.z, c.z)) - gz, h0 = Math.Min(a.h, Math.Min(b.h, c.h)) - hb;
                if (h0 > 2.0 && z1 > -(GateCClear / 2 - 0.01) && z0 < GateCClear / 2 - 0.01) low = Math.Min(low, h0);
            }
            if (Gate2DoorZ0 < GateCClear / 2) inClear++;
            if (low < ver.passageH - 0.001) inClear++;
            rows.Add((P + "通れる幅 5.5m（台座・門柱の笠の内の面の間）に、物が入る・開けた扉が入る・梁の下が低い", inClear, $"いちばん内の面 ±{pIn:F4}m、通れる幅の上のいちばん低い所 {low:F3}m（設計 {ver.passageH:F2}）、開けた扉の南の端 z {gz + Gate2DoorZ0:F2}"));
            // ② 閉めたときのすき間：台座・門柱の外の面と袖の柵、袖の柵の端と競技場の柵の端の柱の面、閉めた扉の両端と笠の内の面
            double postFace = (SeasideCompact.GateOuterHalf + SeasideCompact.GateGap) * 4;
            var low1 = frame.Where(w => w.h - hb < ver.sideH + 0.005).ToList();
            double sideEnd = low1.Where(w => Math.Abs(w.x - gx) < 0.03).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(0).Max();
            double sideIn = low1.Where(w => Math.Abs(w.x - gx) < 0.03 && Math.Abs(w.z - gz) > 3.0).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(9).Min();
            var stoneW = World(stoneIdx);
            double bodyOut = stoneW.Where(w => w.h - hb < ver.sideH - 0.01 && Math.Abs(Math.Abs(w.x - gx) - Gate2BodyHalfX) < 0.005).Select(w => Math.Abs(w.z - gz)).DefaultIfEmpty(0).Max();
            double closedHalf = (Gate2DoorDx.Length * 2.10 - 0.35 * (Gate2DoorDx.Length - 1)) / 2;
            var gaps = new List<(string, double)> { ("袖の柵の端と競技場の柵の端の柱", postFace - sideEnd), ("台座・門柱の外の面と袖の柵", sideIn - bodyOut), ("閉めた扉の端と笠の内の面（足りない長さ）", Gate2CapIn - closedHalf) };
            rows.Add((P + "閉めたとき、台座・門柱と袖の柵・袖の柵と柵・扉と台座の間に 2cm を超えるすき間", gaps.Count(g => g.Item2 > 0.02), string.Join("／", gaps.Select(g => $"{g.Item1} {g.Item2 * 100:F1}cm")) + $"（台座・門柱の外の面 {bodyOut:F3}・袖の柵 {sideIn:F3}〜{sideEnd:F3}・柵の端の柱の面 {postFace:F3}、閉めた扉 z ±{closedHalf:F2}）"));
            // ③ 扉の動く範囲（開けた所と、閉める途中）：柵・台座と門柱・道・車止め・旗のポール・案内の板
            double dx0 = gx - Gate2DoorDx.Max() - 0.0201, dx1 = gx - Gate2DoorDx.Min() + 0.0201, dz0 = gz + Gate2DoorZ0, dz1 = dz0 + 2.10;
            double capW = stoneW.Where(w => Math.Abs(w.z - gz) < 4).Select(w => w.x).DefaultIfEmpty(gx).Min(); // 台座・門柱の笠の西の面
            var obst = new List<(string n, double x0, double z0, double x1, double z1)>
            {
                ("競技場の柵（東の辺。内の横の棒まで 12.4cm）", gx - 0.124, gz + postFace, gx + 0.07, gz + 60),
                ("台座・門柱（北。笠まで）", capW, gz + Gate2CapIn, gx + Gate2CapHalfX, gz + Gate2CapOut), ("台座・門柱（南。笠まで）", capW, gz - Gate2CapOut, gx + Gate2CapHalfX, gz - Gate2CapIn),
                ("東口から入る道（3.0）と門の下の舗装", HoleEx0, gz - StemHalfM, gx, gz + GateCClear / 2), ("旗のポールの足の板", Gate2PoleX - Gate2PolePlate / 2, gz + Gate2PoleZ - Gate2PolePlate / 2, Gate2PoleX + Gate2PolePlate / 2, gz + Gate2PoleZ + Gate2PolePlate / 2),
                ("車止め（北の端）", Gate2BollardX - 0.095, gz + BollardZ.Max() - 0.095, Gate2BollardX + 0.095, gz + BollardZ.Max() + 0.095),
            };
            var board = all.FirstOrDefault(t => t.name == BoardG4Name); if (board != null) { var rs = board.GetComponentsInChildren<Renderer>(true); if (rs.Length > 0) { var b = rs.Select(x => x.bounds).Aggregate((p, q) => { p.Encapsulate(q); return p; }); var (bx0, bz0) = Dan2NorthLink.Mm(new Vector2(b.min.x, b.min.z)); var (bx1, bz1) = Dan2NorthLink.Mm(new Vector2(b.max.x, b.max.z)); obst.Add(("案内の板", bx0, bz0, bx1, bz1)); } }
            int hitsOpen = obst.Count(o => !(o.x1 <= dx0 || o.x0 >= dx1 || o.z1 <= dz0 || o.z0 >= dz1));
            int hitsMove = obst.Where(o => !o.n.StartsWith("東口から入る道")).Count(o => !(o.x1 <= dx0 || o.x0 >= dx1 || o.z1 <= gz - closedHalf || o.z0 >= dz1));
            rows.Add((P + "扉の動く範囲が、柵・台座と門柱・車止め・旗のポール・案内の板と重なる", hitsOpen + hitsMove, $"開けた所 x {dx0:F3}〜{dx1:F3}・z {dz0:F2}〜{dz1:F2}（重なり {hitsOpen}）、閉める途中 z {gz - closedHalf:F2}〜{dz1:F2}（道の上を除いて重なり {hitsMove}）。台座・門柱の笠の西の面 x {capW:F3}（扉まで {(capW - dx1) * 100:F1}cm）"));
            // ④ 車止め：柱の間（0.9m 以上）と、前後 1.5m の平ら
            var bz = BollardZ.OrderBy(z => z).ToList(); double minGap = Enumerable.Range(1, bz.Count - 1).Min(i => bz[i] - bz[i - 1] - 2 * Gate2BollardApothem);
            double lo = double.MaxValue, hi = double.MinValue; for (double x = Gate2BollardX - 1.5; x <= Gate2BollardX + 1.5 + 1e-9; x += 0.25) for (double z = bz[0]; z <= bz[bz.Count - 1] + 1e-9; z += 0.25) { var g = G(x, gz + z); if (!g.HasValue) continue; lo = Math.Min(lo, g.Value); hi = Math.Max(hi, g.Value); }
            rows.Add((P + "車止めの間が 0.9m より狭い・前後 1.5m が平らでない（差 1cm 超）", (minGap < 0.9 ? 1 : 0) + (hi - lo > 0.01 ? 1 : 0), $"柱の間 {minGap:F3}m（{bz.Count}本・太さ 0.16、芯の間 {bz[1] - bz[0]:F2}m）、前後 1.5m の高さの差 {(hi - lo) * 100:F2}cm"));
            // ⑤ 足と地面の差：台座・門柱の 4つの角（南北）、袖の柵の端の柱、旗のポールの足の板の角、車止めの足
            var spots = new List<(string what, double x, double z, double r)>();
            foreach (var sz in new[] { -1.0, 1.0 })
            {
                foreach (var dx in new[] { -Gate2BodyHalfX, Gate2BodyHalfX }) foreach (var dz in new[] { Gate2BodyIn, Gate2BodyOut }) spots.Add(("台座・門柱の角", gx + dx, gz + sz * dz, 0.005));
                spots.Add(("袖の柵の端の柱", gx, gz + sz * (SeasideCompact.GateOuterHalf * 4 - 0.025), 0.04));
            }
            foreach (var dx in new[] { -1.0, 1.0 }) foreach (var dz in new[] { -1.0, 1.0 }) spots.Add(("旗のポールの足の板の角", Gate2PoleX + dx * Gate2PolePlate / 2, gz + Gate2PoleZ + dz * Gate2PolePlate / 2, 0.005));
            foreach (var z in BollardZ) spots.Add(("車止めの足", Gate2BollardX, gz + z, 0.10));
            var feet = new List<(string what, double d)>();
            foreach (var sp in spots) { var near = ws.Where(w => Math.Sqrt((w.x - sp.x) * (w.x - sp.x) + (w.z - sp.z) * (w.z - sp.z)) < sp.r).ToList(); var g = G(sp.x, sp.z); if (near.Count == 0 || !g.HasValue) { feet.Add((sp.what + "（測れない）", 1)); continue; } feet.Add((sp.what, Math.Abs(near.Min(w => w.h) - g.Value))); }
            var worst = feet.OrderByDescending(f => f.d).First();
            rows.Add((P + "台座・門柱・袖の柵・旗のポール・車止めの足と、地面の差が 1mm を超える", feet.Count(f => f.d > 0.001), $"足 {feet.Count} か所、いちばん大きい差 {worst.d * 1000:F2}mm（{worst.what}）"));
            // ⑥ 左右の鏡写し（原型の左右の印：帯の高さの頂点の、東西の範囲のまん中。C2 は +2.0cm、C3 は +30.25cm）
            var mk = frame.Where(w => w.h - hb > ver.markLo && w.h - hb < ver.markHi && Math.Abs(w.z - gz) < 2.3).Select(w => w.x - gx).ToList();
            double mark = mk.Count == 0 ? double.NaN : (mk.Min() + mk.Max()) / 2;
            rows.Add((P + "左右が鏡写し（左右の印が原型とちがう）", Math.Abs(mark - ver.markEast) < 0.002 ? 0 : 1, $"左右の印 東 {mark * 100:F2}cm（原型 +{ver.markEast * 100:F2}cm。帯の高さの頂点 {mk.Count}）"));
        }

        // ================= 置く =================
        public static (double g1s, double g1n, double g4s, double g4n) EdgeSteps;
        public static readonly List<FenceInfo> Fences = new List<FenceInfo>(); public static readonly List<HoleInfo> HoleInfos = new List<HoleInfo>();
        static MeshRenderer Obj(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; return r;
        }
        static MeshRenderer Save(Transform parent, string name, MeshB gb, string file, bool shadows = true) => Obj(parent, name, gb.Save($"{SeasideBuilder.Folder}/{file}"), gb.UsedMats, shadows);
        public const string HoleEName = "地面・舗装（東側の穴。東口の前庭と歩道への道）", HoleMName = "地面・舗装（東側の穴。正門の前庭と歩道への道）";

        /// <summary>東側の物（穴の地面・学校の柵の東・北・西の辺・正門）を、top の下に作る（同じ名前の物は作り直す）。北側のつなぎ（Dan2NorthLink.Place）のあとに呼ぶ（原型と、南の辺の柵の角を共有する）。</summary>
        public static string Place(Transform top)
        {
            var log = new List<string>(); Fences.Clear(); HoleInfos.Clear();
            paving = Dan2NorthLink.PavingMat; scPaving = PixelAssetUtil.UvScaleFor(paving);
            if (Dan2NorthLink.Proto("SchoolPost") == null) log.Add(Dan2NorthLink.ImportKit());
            var old = top.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform; root.SetParent(top, false);
            // ---- 地面（穴 E・M） ----
            var tmpC = new List<GameObject>();
            foreach (var (nm, file, x0, z0, x1, z1, regs) in new[] { (HoleEName, "EastSide_HoleE_Mesh.asset", HoleEx0, HoleEz0, HoleEx1, HoleEz1, RegionsE()), (HoleMName, "EastSide_HoleM_Mesh.asset", HoleMx0, HoleMz0, HoleMx1, HoleMz1, RegionsM()) })
            {
                var (mb, hi) = BuildHole(nm, x0, z0, x1, z1, regs); HoleInfos.Add(hi); hi.openEdges = OpenEdges(mb, x0, z0, x1, z1, hi.notes);
                var r = Save(root, nm, mb, file);
                log.Add($"{nm}：升の片 {hi.cells}（舗装 {hi.paved}。斜めの縁 {hi.diagEdges} 本で切った升 {hi.splitCells}・切り口の点 {hi.cutVerts}。道路の帯の下で作らない片 {hi.hidden}）、三角形 {hi.tris}、縁の点 {hi.boundaryVerts}（道路の帯の外で、縁の点と 1つ内の点の高さの差 いちばん {hi.maxBoundaryDiff * 100:F1}cm）、帯の下の点が歩道の面より上 {hi.maxAboveWalk * 1000:F1}mm、開いた辺（穴の縁・帯の下を除く）{hi.openEdges}{(hi.notes.Count > 0 ? " " + string.Join("・", hi.notes) : "")}");
                log.Add($"  区画：{string.Join("／", regs.Select(rg => rg.name + " " + string.Join(" ", rg.p.Select(q => $"({q.x:F2},{q.z:F2})"))))}");
                var go = new GameObject("tmp_es") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; tmpC.Add(go);
            }
            { var mp = MainPathPlane; log.Add($"正門への道の面：縦 {mp.g * 100:F2}%、横（歩道の縁で）{mp.cross * 100:F2}%、歩道の外の縁 x {mp.x1:F2}（z {PMz0}）・{mp.x2:F2}（z {PMz1}）、そこの歩道の面 {mp.s1:F3}・{mp.s2:F3}m"); }
            { var mp = MainPathPlane; double zc = (PMz0 + PMz1) / 2, hp = Dan2NorthLink.HU; double h1 = hp + (mp.x1 - FMx1) * (mp.g + mp.c * (PMz0 - zc)), h2 = hp + (mp.x2 - FMx1) * (mp.g + mp.c * (PMz1 - zc)); var ep = EastPathPlane; double L = SeasideCompact.P01WestEndM - FEx1; double e1 = L * (ep.g - ep.c * StemHalfM), e2 = L * (ep.g + ep.c * StemHalfM); EdgeSteps = (h1 - mp.s1, h2 - mp.s2, e1 - ep.s1, e2 - ep.s2); log.Add($"歩道の外の縁で、道の面 − 歩道の面：正門への道 南の端 {(h1 - mp.s1) * 100:F1}cm・北の端 {(h2 - mp.s2) * 100:F1}cm、東口への道 南の端 {(e1 - ep.s1) * 100:F1}cm・北の端 {(e2 - ep.s2) * 100:F1}cm（東口への道の面：縦 {ep.g * 100:F2}%、横 {ep.cross * 100:F2}%）"); }
            // 歩く面の高さ（m）：最後の面に上から光線を当てて測る（地形の区画・北側のつなぎの地面・穴の地面）
            var area = Rect.MinMaxRect(Dan2NorthLink.P2(-40, 50).x, Dan2NorthLink.P2(-40, 50).y, Dan2NorthLink.P2(125, 130).x, Dan2NorthLink.P2(125, 130).y);
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.sharedMesh != null && (m.name.StartsWith("区画 ") || m.name.StartsWith("地面・舗装・階段"))))
            { var b = mf.GetComponent<MeshRenderer>().bounds; if (!Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z).Overlaps(area)) continue; var go = new GameObject("tmp_es") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale; go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; tmpC.Add(go); }
            Physics.SyncTransforms(); var hits = new RaycastHit[16];
            double Ground(double x, double z)
            {
                var p = Dan2NorthLink.P2(x, z); int n = Physics.RaycastNonAlloc(new Vector3(p.x, 60f, p.y), Vector3.down, hits, 140f); float y = float.NaN;
                for (int i = 0; i < n; i++) if (tmpC.Contains(hits[i].collider.gameObject)) y = float.IsNaN(y) ? hits[i].point.y : Mathf.Max(y, hits[i].point.y);
                return float.IsNaN(y) ? Dan2NorthLink.Nat(x, z) : (y - Dan2NorthLink.Y0) / U;
            }
            try
            {
                // ---- 学校の柵（東・北・西の辺。区間 16m まで） ----
                int sec = 0;
                foreach (var (name, a, b, skipFirst, skipLast) in FenceLines())
                {
                    var ss = Stops(a, b, Ground, out int kinks); double L = (b - a).magnitude; var dir = (b - a) / (float)L;
                    var cuts = new List<int> { 0 }; int last = 0; for (int i = 1; i < ss.Count; i++) if (ss[i] - ss[last] > 16.0 + 1e-6) { cuts.Add(i - 1); last = i - 1; }
                    cuts.Add(ss.Count - 1); int parts = cuts.Count - 1; var fs = new List<FenceInfo>();
                    for (int k = 0; k < parts; k++)
                    {
                        var sub = ss.Skip(cuts[k]).Take(cuts[k + 1] - cuts[k] + 1).Select(s => s - ss[cuts[k]]).ToList(); var pa = a + dir * (float)ss[cuts[k]]; var pb = a + dir * (float)ss[cuts[k + 1]];
                        var fb = new MeshB(); var fi = SchoolFence(fb, $"{name} {k + 1}/{parts}", pa, pb, sub, skipFirst && k == 0, skipLast && k == parts - 1, Ground); fi.kinks = k == 0 ? kinks : 0; fs.Add(fi); Fences.Add(fi);
                        Save(root, fi.name, fb, $"EastSide_Fence{sec++}_Mesh.asset");
                    }
                    log.Add($"{name}：{L:F1}m（{a.x:F1},{a.y:F1}）〜（{b.x:F1},{b.y:F1}）、柱 {fs.Sum(x => x.posts)}・パネル {fs.Sum(x => x.panels)}・地面の折れ目の柱 {kinks}、パネルの下の横の棒と地面の間 {fs.Min(x => x.minClear) * 100:F1}〜{fs.Max(x => x.maxClear) * 100:F1}cm");
                }
                // ---- 正門（G1）：柱 2（北側のつなぎの門の柱）、扉 3枚（★学校の側〔西〕、北へ寄せて止める。2.10m×3＝6.3m で通れる幅 6.0 を閉じる） ----
                var gg = new MeshB(); int gk = gg.Key(Dan2NorthLink.KitMaterial); var pil = Dan2NorthLink.Proto("GatePillar"); var dr = Dan2NorthLink.Proto("GateDoorSchool");
                foreach (var sz in new[] { -1, 1 }) { double z = G1Z + sz * G1PillarC; if (pil != null) AddProto(gg, gk, pil, At(G1X, Ground(G1X, z), z)); }
                double zd = G1Z + G1PillarC + PillarHalf + 0.10;
                foreach (var dx in new[] { 0.13, 0.19, 0.25 }) if (dr != null) AddProto(gg, gk, dr, At(G1X - dx, Ground(G1X - dx, zd + 1.05), zd, -90f));
                Save(root, "学校の正門（G1。柱は石、扉は引き戸 3枚・開けた所）", gg, "EastSide_GateG1_Mesh.asset");
                var g1 = G1Gate; log.Add($"正門（G1）：({G1X},{G1Z})、通れる幅 {g1.clear:F2}m（柱の笠まで）、扉の動く範囲 z {g1.doorFrom:F2}〜{g1.doorTo:F2}・x {g1.doorX0:F2}〜{g1.doorX1:F2}（学校の側）");
                // ---- 2026-12-20（その3c-3 A）：東口の門 C。（その3c-4）C2 と、切り替え ----
                log.Add(PlaceEastGates(Ground));
            }
            finally { foreach (var go in tmpC) Object.DestroyImmediate(go); }
            return string.Join("\n", log);
        }

        /// <summary>柵の形（物の名前）の柱の位置（m。点検で、柱の足と歩く面の差を測る）。</summary>
        public static List<Vector2> PostPlanFor(string name) { var f = Fences.FirstOrDefault(x => x.name == name); return f != null ? f.postPts : new List<Vector2>(); }

        /// <summary>前庭（点検の道の帯。マス。柵の線から 10cm 外から：柵の板の外の面は、柵の線から 6.4cm 外。前庭 8m は門の外の幅 7.76m より広く、門の両脇の柵の足もとの 12cm が前庭の縁にかかる）。</summary>
        public static List<Rect> CheckForecourtsU => new List<Rect> { Rect.MinMaxRect(Dan2NorthLink.P2(FEx0 + 0.10, FEz0).x, Dan2NorthLink.P2(FEx0 + 0.10, FEz0).y, Dan2NorthLink.P2(FEx1, FEz1).x, Dan2NorthLink.P2(FEx1, FEz1).y) };

        /// <summary>点検の道の線（m）：正門の外、東口の外。</summary>
        public static List<(string name, List<Vector2> pts, double width)> CheckLines()
        {
            var (xe, _) = MainPathEnd; float zc = (float)((PMz0 + PMz1) / 2);
            return new List<(string, List<Vector2>, double)>
            {
                ("正門への道と前庭（歩道 → 正門 G1 → 門の内）", new List<Vector2> { new Vector2((float)xe, zc), new Vector2((float)PJx1, zc), new Vector2((float)PJx0, (float)G1Z), new Vector2((float)MainInnerX, (float)G1Z) }, 3.0), // 2026-12-20（その3c-3）：前庭の東の辺のまん中から、45° の折れ
                ("東口への道と前庭（歩道 → 東口 G4 → 門の内）", new List<Vector2> { new Vector2((float)SeasideCompact.P01WestEndM, 0f), new Vector2((float)HoleEx0, 0f) }, 3.0),
                ("北側のつなぎの敷石（東の選手の道 → 集合の場所）", new List<Vector2> { new Vector2((float)EastPathXM, (float)Dan2NorthLink.HZ0), new Vector2((float)EastPathXM, (float)((Dan2NorthLink.EastZ0 + Dan2NorthLink.EastZ1) / 2)), new Vector2(48.0f, (float)((Dan2NorthLink.EastZ0 + Dan2NorthLink.EastZ1) / 2)) }, 2.0),
            };
        }

        /// <summary>★木を置かない所（その3c-2）：東側の穴、学校の柵の線から 1m 以内、門の前（前庭）、予備の場所。幹の位置 u（マス）、枝先の半径 reach（マス）。</summary>
        public static bool TreeBlocked(Vector2 u, float reach)
        {
            if (!SeasideCompact.On) return false;
            foreach (var h in HolesU) if (h.Contains(u)) return true;
            var (x, z) = Dan2NorthLink.Mm(u); double r = reach / U;
            if (x > SX0 - 1 && x < SX1 + 1 && z > SZ0 - 1 && z < SZ1 + 1 && (Math.Abs(x - SX0) < 1 || Math.Abs(x - SX1) < 1 || Math.Abs(z - SZ0) < 1 || Math.Abs(z - SZ1) < 1)) return true;
            foreach (var rv in Reserves) { double dx = Math.Max(Math.Max(rv.x0 - x, 0), x - rv.x1), dz = Math.Max(Math.Max(rv.z0 - z, 0), z - rv.z1); if (Math.Sqrt(dx * dx + dz * dz) < r) return true; }
            foreach (var (x0, z0, x1, z1) in new[] { (FMx0, FMz0, FMx1, FMz1), (FEx0, FEz0, FEx1, FEz1) }) { double dx = Math.Max(Math.Max(x0 - x, 0), x - x1), dz = Math.Max(Math.Max(z0 - z, 0), z - z1); if (Math.Sqrt(dx * dx + dz * dz) < r + 1.0) return true; }
            return false;
        }
        /// <summary>草を抜く所：競技場の中の新しい道（帯）の上。</summary>
        public static bool OnNewPath(Vector2 u, List<Dan2WaitArea.PathLine> pls)
        {
            foreach (var pl in pls) for (int i = 1; i < pl.pts.Count; i++) { var a = pl.pts[i - 1]; var ab = pl.pts[i] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-8f) continue; float t = Mathf.Clamp01(Vector2.Dot(u - a, ab) / l2); if ((a + ab * t - u).magnitude < pl.half + 0.05f) return true; }
            return false;
        }

        // ================= 今の SeasideTown に =================
        [MenuItem("PixelCity/海辺の町（段2）/東側を作り直す（その3c-2。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>
        /// ①競技場の柵（東口 G4 へ。前の門・切れ目をなくす）と門・案内の板、②校門（S05）をなくす、③地形の区画（穴）・敷地の印・人の道・白線・芝の縁・玄関の通路を作り直す、
        /// ④北側のつなぎ（敷石・南の辺の柵・校内の道）、⑤東側（穴の地面・学校の柵・正門）、⑥競技場の中の道と待機所、⑦草・木、⑧位置の切り替え N。シーンを保存する。
        /// </summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField();
            var log = new List<string>();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(go => go.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない";
            var all = root.GetComponentsInChildren<Transform>(true).ToList();
            // ---- ① 競技場の柵と門 ----
            var olds = all.Where(t => t != null && t.name == Dan2Stadium.FenceName).ToList(); var parent = olds[0].parent; int idx = olds.Min(t => t.GetSiblingIndex()); int oldN = olds.Count;
            foreach (var t in olds) Object.DestroyImmediate(t.gameObject);
            var before = new HashSet<Transform>(parent.Cast<Transform>());
            log.Add($"競技場の柵：前 {oldN} → 後 " + Dan2Stadium.PlaceFence(parent));
            int k = 0; foreach (var t in parent.Cast<Transform>().Where(t => !before.Contains(t)).ToList()) t.SetSiblingIndex(idx + k++);
            var oldGate = parent.Cast<Transform>().FirstOrDefault(t => t.name == "競技場の門（学校との共用の入口）"); var oldBoard = parent.Cast<Transform>().FirstOrDefault(t => t.name == "案内の板（学校との共用の入口）");
            int gi = oldGate != null ? oldGate.GetSiblingIndex() : parent.childCount;
            if (oldGate != null) Object.DestroyImmediate(oldGate.gameObject); if (oldBoard != null) Object.DestroyImmediate(oldBoard.gameObject);
            var g4 = SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03")).First(g => g.label == "東口（G4）"); var gp = SeasidePlan.V(g4.p); float gy = (float)g4.yaw;
            Transform PutP(string pf, string label, Vector2 p, float yaw)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent); go.name = label;
                go.transform.SetPositionAndRotation(new Vector3(p.x, Dan2Stadium.Y0, p.y), Quaternion.Euler(0, yaw, 0)); return go.transform;
            }
            var tg = PutP("Sea2_ForestGate", "競技場の門（" + g4.label + "）", gp, gy); tg.SetSiblingIndex(Mathf.Min(gi, parent.childCount - 1));
            var off = Quaternion.Euler(0, gy, 0) * new Vector3(1.25f, 0, -0.3f); var tb = PutP("Sea2_FeeBoard", "案内の板（" + g4.label + "）", gp + new Vector2(off.x, off.z), gy + 180f); tb.SetSiblingIndex(Mathf.Min(gi + 1, parent.childCount - 1));
            log.Add($"競技場の門：学校との共用の入口（z 24）をなくし、東口（G4）を ({Dan2NorthLink.Mm(gp).x:F1},{Dan2NorthLink.Mm(gp).z:F1}) に");
            // ---- ② 校門（S05） ----
            var s05 = all.FirstOrDefault(t => t != null && t.name == "校門（学校と競技場の共用入口）"); if (s05 != null) { Object.DestroyImmediate(s05.gameObject); log.Add("校門（S05）：なくした"); }
            // ---- ③ 地形の区画・敷地の印・人の道・白線・芝の縁・玄関の通路 ----
            var terr = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "地形（海抜の地面）");
            var chunks = new HashSet<(int, int)>(); foreach (var h in HolesU) for (float x = h.xMin + 0.25f; x < h.xMax; x += 0.5f) for (float z = h.yMin + 0.25f; z < h.yMax; z += 0.5f) chunks.Add((Mathf.FloorToInt(x / SeasideGround.Chunk), Mathf.FloorToInt(z / SeasideGround.Chunk)));
            foreach (var (ci, cj) in chunks)
            {
                var nm = terr.Cast<Transform>().Select(t => t.name).FirstOrDefault(n => n.StartsWith($"区画 {ci * SeasideGround.Chunk:F0},{cj * SeasideGround.Chunk:F0}（"));
                if (nm == null) { log.Add($"地形：区画 {ci},{cj} がない"); continue; }
                log.Add("地形：" + Dan2NorthLink.Swap(terr, nm, t => SeasideGround.BuildOneChunk(t, SeasideBuilder.Folder, ci, cj)));
            }
            var marks = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "敷地の印（段2〜3）と、競技場の走路の線（下書き）");
            if (marks != null) log.Add("敷地の印：" + Dan2NorthLink.Swap(marks.parent, marks.name, t => SeasidePlace.SiteMarksPublic(t, SeasideBuilder.Folder)));
            var net = root.transform.Find("道と橋");
            log.Add("人の道：" + Dan2NorthLink.Swap(net, "人の道（西岸の敷石・東岸の砂利・あぜ道の土）", t => SeasideRoads.BuildPaths(t, SeasideBuilder.Folder)));
            var lines = typeof(SeasideRoads).GetMethod("Lines", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            log.Add("白線：" + Dan2NorthLink.Swap(net, "白線（中央線・横断歩道・停止線）", t => (string)lines.Invoke(null, new object[] { t, SeasideBuilder.Folder })));
            var verges = typeof(SeasideRoads).GetMethod("Verges", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            log.Add("芝の縁：" + Dan2NorthLink.Swap(net, "芝の縁（歩道の外の縁）", t => (string)verges.Invoke(null, new object[] { t, SeasideBuilder.Folder })));
            var entry = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "玄関の通路（敷石）");
            if (entry != null) log.Add("玄関の通路：" + Dan2NorthLink.Swap(entry.parent, entry.name, t => SeasidePlace.EntryPaths(t, SeasideBuilder.Folder)));
            // ---- ④ 北側のつなぎ ⑤ 東側 ⑥ 競技場の中の道と待機所 ----
            log.Add(Place(top));                 // 先に東側（穴の地面）。北側のつなぎの南の辺の柵の東の端（穴 M の中）が、穴の地面に立つため
            log.Add(Dan2NorthLink.Place(top));
            log.Add(Dan2WaitArea.Place(top));
            // ---- ⑦ 草・木 ----
            var pls = Dan2WaitArea.PathLines; log.Add(Dan2NorthLink.Grass(scene, u => OnNewPath(u, pls)));
            log.Add(Dan2Stadium3b.RemoveTrees(scene));
            // ---- ⑧ 位置の切り替え ----
            log.Add(AddViews());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public const string ViewG1 = "（N）東側：正門の斜め上（その3c-2）", ViewG1Eye = "（N）東側：歩道から正門を見る（目線。その3c-2）", ViewG4 = "（N）東側：東口の斜め上（その3c-2）", ViewG4Eye = "（N）東側：広場の側から東口を見る（目線。その3c-2）";
        public static LookView G1View => new LookView { name = ViewG1, focus = Dan2NorthLink.W(97, 1.5, 66), yaw = -55f, pitch = 30f, distance = 5.5f, fov = 30f };
        public static LookView G4View => new LookView { name = ViewG4, focus = Dan2NorthLink.W(97, 0.2, 0), yaw = -55f, pitch = 30f, distance = 5.5f, fov = 30f };
        static LookView Eye(string name, double ex, double eh, double ez, float yaw, float pitch)
        {   // 目の位置 (ex, eh, ez)（m）から yaw の向きへ。focus は目の 4m 先（ShotView と同じ置き方）
            var rot = Quaternion.Euler(pitch, yaw, 0); var eye = Dan2NorthLink.W(ex, eh, ez); return new LookView { name = name, focus = eye + rot * Vector3.forward * 1.0f, yaw = yaw, pitch = pitch, distance = 1.0f, fov = 40f };
        }
        public static LookView G1EyeView { get { var (xe, hs) = MainPathEnd; return Eye(ViewG1Eye, xe + 1.0, hs + 1.5, (PMz0 + PMz1) / 2, 278f, 3f); } }
        public static LookView G4EyeView => Eye(ViewG4Eye, 113.6, SidewalkTop(113.6, 0.5) + 1.5, 0.5, 270f, 2f); // 東の歩道の上
        // ---- 2026-12-20（その3c-3）：門 C の目線 2つ（N の 29・30番目）と、作り直しのメニュー ----
        public const string ViewG4Up = "（N）東側：前庭から東口の門 C を見上げる（目線。その3c-3）", ViewG4In = "（N）東側：東口の門の内から外を見る（目線。その3c-3）";
        public static LookView G4UpView => Eye(ViewG4Up, 98.8, 1.5, 0.9, 270f, -14f);
        public static LookView G4InView => Eye(ViewG4In, 85.0, 1.5, -0.7, 90f, -5f); // 走路の外の縁から 1m 東（物を置かない帯の上）
        public static string AddViews3c3()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var names = new[] { ViewG4Up, ViewG4In };
            var list = views.views.ToList(); foreach (var (n, v) in new[] { (ViewG4Up, G4UpView), (ViewG4In, G4InView) }) { int i = list.FindIndex(x => x.name == n); if (i >= 0) list[i] = v; else list.Add(v); }
            views.views = list.ToArray(); Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return "位置の切り替え：" + string.Join("・", names.Select(n => $"{n}（{Array.FindIndex(views.views, v => v.name == n)}番目）"));
        }
        [MenuItem("PixelCity/海辺の町（段2）/東口の門 C と正門の道の形（その3c-3。今の SeasideTown に）")]
        static void Menu3c3() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply3c3()); }
        /// <summary>
        /// その3c-2 のあとの SeasideTown に：①地形の区画（穴 M を西へ広げた所を含む）と敷地の印、②東側（穴の地面・学校の柵・正門・門 C）、③北側のつなぎ（校内の主な道の帯は、穴の西の縁から）、
        /// ④草（穴の中）・木、⑤位置の切り替え N。競技場の柵・前の門（丸太）・案内の板・競技場の中の道は、変えない。シーンを保存する。
        /// </summary>
        public static string Apply3c3()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField();
            var log = new List<string>();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(go => go.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない";
            var terr = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "地形（海抜の地面）");
            var chunks = new HashSet<(int, int)>(); foreach (var h in HolesU) for (float x = h.xMin + 0.25f; x < h.xMax; x += 0.5f) for (float z = h.yMin + 0.25f; z < h.yMax; z += 0.5f) chunks.Add((Mathf.FloorToInt(x / SeasideGround.Chunk), Mathf.FloorToInt(z / SeasideGround.Chunk)));
            foreach (var (ci, cj) in chunks)
            {
                var nm = terr.Cast<Transform>().Select(t => t.name).FirstOrDefault(n => n.StartsWith($"区画 {ci * SeasideGround.Chunk:F0},{cj * SeasideGround.Chunk:F0}（"));
                if (nm == null) { log.Add($"地形：区画 {ci},{cj} がない"); continue; }
                log.Add("地形：" + Dan2NorthLink.Swap(terr, nm, t => SeasideGround.BuildOneChunk(t, SeasideBuilder.Folder, ci, cj)));
            }
            var marks = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "敷地の印（段2〜3）と、競技場の走路の線（下書き）");
            if (marks != null) log.Add("敷地の印：" + Dan2NorthLink.Swap(marks.parent, marks.name, t => SeasidePlace.SiteMarksPublic(t, SeasideBuilder.Folder)));
            log.Add(Place(top));
            log.Add(Dan2NorthLink.Place(top));
            log.Add(Dan2NorthLink.Grass(scene, u => OnNewPath(u, Dan2WaitArea.PathLines)));
            log.Add(Dan2Stadium3b.RemoveTrees(scene));
            log.Add(AddViews()); log.Add(AddViews3c3());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- 2026-12-20（その3c-4）：東口の門 C2 だけを作り直すメニュー（地面・柵・道・正門は変えない。外した C3 は消す） ----
        [MenuItem("PixelCity/海辺の町（段2）/東口の門 C2（その3c-4。C2 に決定。今の SeasideTown に）")]
        static void Menu3c4() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply3c4()); }
        /// <summary>今の SeasideTown の東口に、C2 を置き（外した C3 は消す。C と今の門は残す）、切り替え（^・F）を作り直す。歩く面の高さは、今の穴の地面と地形の区画に、上から光線を当てて測る。シーンを保存する。</summary>
        public static string Apply3c4()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string>();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            if (Dan2NorthLink.Proto("GateDoorStadium") == null || Dan2NorthLink.KitMaterial == null) log.Add(Dan2NorthLink.ImportKit());
            var tmpC = new List<GameObject>();
            var area = Rect.MinMaxRect(Dan2NorthLink.P2(80, -12).x, Dan2NorthLink.P2(80, -12).y, Dan2NorthLink.P2(110, 12).x, Dan2NorthLink.P2(110, 12).y);
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.sharedMesh != null && (m.name == HoleEName || m.name == HoleMName || m.name.StartsWith("区画 ") || m.name.StartsWith("地面・舗装・階段"))))
            { var b = mf.GetComponent<MeshRenderer>().bounds; if (!Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z).Overlaps(area)) continue; var go = new GameObject("tmp_es") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale; go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; tmpC.Add(go); }
            Physics.SyncTransforms(); var hits = new RaycastHit[16];
            double Ground(double x, double z)
            {
                var p = Dan2NorthLink.P2(x, z); int n = Physics.RaycastNonAlloc(new Vector3(p.x, 60f, p.y), Vector3.down, hits, 140f); float y = float.NaN;
                for (int i = 0; i < n; i++) if (tmpC.Contains(hits[i].collider.gameObject)) y = float.IsNaN(y) ? hits[i].point.y : Mathf.Max(y, hits[i].point.y);
                return float.IsNaN(y) ? Dan2NorthLink.Nat(x, z) : (y - Dan2NorthLink.Y0) / U;
            }
            try { log.Add($"歩く面の高さ：光線を当てる形 {tmpC.Count}"); log.Add(PlaceEastGates(Ground, rebuildC: false)); }
            finally { foreach (var go in tmpC) Object.DestroyImmediate(go); }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public static string AddViews()
        {
            var views = Object.FindFirstObjectByType<NewTownViews>(); if (views == null) return "位置の切り替え：なし";
            var names = new[] { ViewG1, ViewG1Eye, ViewG4, ViewG4Eye };
            var list = views.views.Where(x => !names.Contains(x.name)).ToList(); list.Add(G1View); list.Add(G1EyeView); list.Add(G4View); list.Add(G4EyeView);
            views.views = list.ToArray(); Array.Resize(ref views.targets, views.views.Length);
            var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
            EditorUtility.SetDirty(views);
            return "位置の切り替え：" + string.Join("・", names.Select(n => $"{n}（{Array.FindIndex(views.views, v => v.name == n)}番目）"));
        }
    }
}
