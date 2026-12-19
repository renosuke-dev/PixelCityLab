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
        /// <summary>正門の外の前庭（8×8、平ら。学校の台の高さ）と、歩道への道（幅 3.0。前庭の南の 3m から、東へ、西岸の生活道路の内の歩道の外の縁まで）。</summary>
        public const double FMx0 = 91.0, FMx1 = 99.0, FMz0 = 62.0, FMz1 = 70.0, PMz0 = 62.0, PMz1 = 65.0;
        /// <summary>東口（G4）：東の柵の線 x 91.8、z 0（SeasideCompact.EastGateZM）。前庭 8×8（平ら。競技場の地面の高さ）、歩道への道（幅 3.0）は x 105.15（歩道の外の縁）まで。</summary>
        public const double G4X = 91.8, FEx0 = 91.8, FEx1 = 99.8, FEz0 = -4.0, FEz1 = 4.0;
        /// <summary>東口から入る道の半分の幅（3.0）、東の選手の道と待機所への枝の半分の幅（2.0）、東の選手の道が北へ曲がる x、待機所への枝の z と終わりの x（テントの西の開いた側）。</summary>
        public const double StemHalfM = 1.5, EastPathHalfM = 1.0, EastPathXM = 63.05, WaitBranchZM = 29.9, WaitBranchEndXM = 81.2;
        /// <summary>地形の穴（m。地形の格子 2m の線にそろえた四角）：東口の前（E）と、正門の前（M）。</summary>
        public const double HoleEx0 = 90.05, HoleEz0 = -8.125, HoleEx1 = 106.05, HoleEz1 = 7.875;
        public const double HoleMx0 = 90.05, HoleMz0 = 57.875, HoleMx1 = 118.05, HoleMz1 = 75.875;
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
        sealed class Region { public string name; public double x0, z0, x1, z1; public Func<double, double, double> h; public bool Contains(double x, double z) => x >= x0 && x < x1 && z >= z0 && z < z1; public double Dist(double x, double z) { double dx = Math.Max(Math.Max(x0 - x, 0), x - x1), dz = Math.Max(Math.Max(z0 - z, 0), z - z1); return Math.Sqrt(dx * dx + dz * dz); } public (double, double) Clamp(double x, double z) => (Math.Min(Math.Max(x, x0), x1), Math.Min(Math.Max(z, z0), z1)); }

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
        /// <summary>穴 E（東口の前）の舗装の面。</summary>
        static List<Region> RegionsE()
        {
            var ep = EastPathPlane; double xe = SeasideCompact.P01WestEndM;
            return new List<Region>
            {
                new Region { name = "東口の内（門の下）", x0 = HoleEx0, z0 = -StemHalfM, x1 = FEx0, z1 = StemHalfM, h = Dan2NorthLink.Nat },
                new Region { name = "東口の前庭", x0 = FEx0, z0 = FEz0, x1 = FEx1, z1 = FEz1, h = (x, z) => 0.0 },
                new Region { name = "東口への道", x0 = FEx1, z0 = -StemHalfM, x1 = HoleEx1, z1 = StemHalfM, h = (x, z) => (Math.Min(x, xe) - FEx1) * (ep.g + ep.c * z) },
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
        static List<Region> RegionsM()
        {
            var pl = MainPathPlane; double hp = Dan2NorthLink.HU, zc = (PMz0 + PMz1) / 2;
            return new List<Region>
            {
                new Region { name = "正門の内（門の下）", x0 = HoleMx0, z0 = G1Z - StemHalfM, x1 = FMx0, z1 = G1Z + StemHalfM, h = Dan2NorthLink.Nat },
                new Region { name = "正門の前庭", x0 = FMx0, z0 = FMz0, x1 = FMx1, z1 = FMz1, h = (x, z) => hp },
                new Region { name = "正門への道", x0 = FMx1, z0 = PMz0, x1 = HoleMx1, z1 = PMz1, h = (x, z) => hp + (x - FMx1) * (pl.g + pl.c * (z - zc)) },
            };
        }

        public sealed class HoleInfo { public string name; public int cells, hidden, tris, boundaryVerts; public double maxBoundaryDiff, maxAboveWalk; public List<string> notes = new List<string>(); }

        /// <summary>
        /// 穴の地面の高さ（m）。道路の帯の中：歩道の外の縁から 1.6m までは歩道の面の 2.5cm 下、その先は 17cm 下（見えない）。舗装：設計の高さ。芝：今の地形の高さに、舗装と歩道の縁の高さを、近いほど強く混ぜる（2.5m で 0）。
        /// </summary>
        static double Height(double x, double z, List<Region> regs, bool insideFenceWest, (double x0, double z0, double x1, double z1) hole)
        {
            var (inBand, depth) = Band(x, z);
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
            var xs = Brk(hx0, hx1, regs.SelectMany(r => new[] { r.x0, r.x1 })); var zs = Brk(hz0, hz1, regs.SelectMany(r => new[] { r.z0, r.z1 }));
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
            Vector3 V(int i, int j) => Dan2NorthLink.W(xs[i], hv[i, j], zs[j]);
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    if (band[i, j] && band[i + 1, j] && band[i + 1, j + 1] && band[i, j + 1]) { info.hidden++; continue; } // 道路の帯の下（見えない）は作らない
                    double cx = (xs[i] + xs[i + 1]) * 0.5, cz = (zs[j] + zs[j + 1]) * 0.5; bool pav = !Band(cx, cz).inBand && regs.Any(r => r.Contains(cx, cz));
                    var pc = Dan2NorthLink.P2(cx, cz); Material m; Vector2 sc;
                    if (pav) { m = paving; sc = scPaving; } else { var (ca, _, _) = SeaTownBuilder.TopTwo(SeasideGround.Weights(pc.x, pc.y)); m = SeaTownBuilder.Mat(ca); sc = PixelAssetUtil.UvScaleFor(m); }
                    int key = mb.Key(m); var a = V(i, j); var b = V(i + 1, j); var c = V(i + 1, j + 1); var d = V(i, j + 1);
                    Vector2 UvW(Vector3 w) => new Vector2(w.x * sc.x, w.z * sc.y);
                    mb.Tri(key, a, c, b, UvW(a), UvW(c), UvW(b)); mb.Tri(key, a, d, c, UvW(a), UvW(d), UvW(c)); info.cells++;
                }
            info.tris = mb.Tris; return (mb, info);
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
                var (mb, hi) = BuildHole(nm, x0, z0, x1, z1, regs); HoleInfos.Add(hi);
                var r = Save(root, nm, mb, file);
                log.Add($"{nm}：升 {hi.cells}（道路の帯の下で作らない升 {hi.hidden}）、三角形 {hi.tris}、縁の点 {hi.boundaryVerts}（道路の帯の外で、縁の点と 1つ内の点の高さの差 いちばん {hi.maxBoundaryDiff * 100:F1}cm）、帯の下の点が歩道の面より上 {hi.maxAboveWalk * 1000:F1}mm");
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
                ("正門への道と前庭（歩道 → 正門 G1 → 門の内）", new List<Vector2> { new Vector2((float)xe, zc), new Vector2((float)FMx1, zc), new Vector2(94.0f, (float)G1Z), new Vector2((float)HoleMx0, (float)G1Z) }, 3.0),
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
