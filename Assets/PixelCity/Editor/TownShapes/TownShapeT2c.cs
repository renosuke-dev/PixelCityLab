using System.Collections.Generic;
using UnityEngine;
using K = PixelCity.EditorTools.ShapeRoadKind;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊D（2026-12-08 Phase 2 光の反映と街角の作り込み）：T2（斜めの道と曲がった道）を直した物。前回の T2 は残す（比べるため）。
    /// - 交差点は円にせず、車道の縁どうしをつなぐ形（ShapeJunction、Junctions＝true）。行き止まりだけ回れる円。
    /// - 道の引き方は T2 と同じ形を 0.8倍に縮めた（マップ 40×38 → 32×30。今の街 約30×30 の 1.07倍）。32棟で、道に面した所が埋まるように。
    /// - 建物は、道に面して続けて並べる（TownShapeBuilder.PlaceBuildingsPacked）。並べる順：交差点 X のまわりの大通り（商業）→ 工場の区域の大通り → 住宅の細い道 → 残りの大通り。
    /// - 空く所は、何の場所か分かる物にする：広場（X の北の三角形）、公園（細い道1の三角形）、駐車場（大きな店の横）、畑（西の端）。
    /// </summary>
    public class TownShapeT2c : TownShapeLayout
    {
        public const float S = 0.9f;
        public override string Id => "T2c";
        public override string Title => "T2b をさらに直した物（歩道の重なり、行き止まり、32棟目、外周）";
        public override float W => 37f;
        public override float H => 36f;
        public override bool Junctions => true;
        public override bool StraightDeadEnds => true;
        public override bool Outskirts => true;
        static readonly Vector2 O = new Vector2(1f, 3f); // 全体を北東へずらす（南と西の端に、工場と家の奥行きを残す）
        static readonly Vector2 P0 = new Vector2(0f, 8f) * S + new Vector2(0f, 3f), P1 = new Vector2(24f, 2f) * S + O, P2 = new Vector2(40f, 33f) * S + O; // 曲がった大通り（西の端は x 0 のまま）
        static readonly Vector2 D0 = new Vector2(3f, 38f) * S + O, D1 = new Vector2(38f, 0f) * S + O;                               // 斜めの大通り
        static Vector2 Bez(float t) => (1 - t) * (1 - t) * P0 + 2 * (1 - t) * t * P1 + t * t * P2;
        static Vector2 SubCtrl(float t0, float t1) => (1 - t0) * (1 - t1) * P0 + ((1 - t0) * t1 + t0 * (1 - t1)) * P1 + t0 * t1 * P2;
        static float Cross(Vector2 a, Vector2 b)
        {
            for (int i = 0; i < 2000; i++)
            {
                float t0 = i / 2000f, t1 = (i + 1) / 2000f; var p = Bez(t0); var q = Bez(t1);
                float d1 = Side(a, b, p), d2 = Side(a, b, q);
                if (d1 * d2 <= 0f) return Mathf.Lerp(t0, t1, d1 / (d1 - d2));
            }
            return -1f;
        }
        static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        public static Vector2 DiagAt(float u) => Vector2.Lerp(D0, D1, u);
        static Vector2 XPoint => Bez(Cross(D0, D1));

        public override ShapeZone ZoneAt(Vector2 p)
        {
            if (Vector2.Distance(p, XPoint) < 8.8f) return ShapeZone.Commercial;
            if ((p.y < 11.5f && p.x > 9f) || (p.x > 25f && p.y < 18f)) return ShapeZone.Industrial; // 曲がった大通りの南（東の側）と、南東の三角形
            return ShapeZone.Residential;
        }

        public override void Define()
        {
            float tx = Cross(D0, D1); var X = Bez(tx);
            float uX = Vector2.Dot(X - D0, D1 - D0) / (D1 - D0).sqrMagnitude;
            float t1 = 0.22f; var c1 = Bez(t1);
            float u1 = (c1.x - D0.x) / (D1.x - D0.x); var d1 = DiagAt(u1);
            float u2 = 0.42f; var d2 = DiagAt(u2);
            float t2 = Cross(d2, d2 + new Vector2(60f, 0f)); var c2 = Bez(t2);
            // 2026-12-09 塊C：T2b では C3 三叉路（t 0.80）と C2 T字路（t 約0.80）が同じ所にあり、交差点の形が重なった。C2 から 5.5マス以上離す
            float t3 = 0.80f; while (Vector2.Distance(Bez(t3), c2) < 5.5f && t3 < 0.97f) t3 += 0.005f; var c3 = Bez(t3);
            // 2026-12-09 塊C：T2b では細い道4が斜めの大通りの D4（D1 から 0.65マス）から西へ出て、細い道1の端と重なった。細い道4は、細い道1の途中（D1 の 5マス南）から西へ出す
            var d4 = new Vector2(c1.x, d1.y - 5.0f);
            int nA = N("A 南西の端", P0.x, P0.y, edge: true), nC1 = N("C1 T字路", c1.x, c1.y), nX = N("X 斜めの十字路（信号機）", X.x, X.y, signal: true), nC2 = N("C2 曲がった道とのT字路", c2.x, c2.y), nC3 = N("C3 三叉路", c3.x, c3.y), nB = N("B 北東の端", P2.x, P2.y, edge: true);
            int nD0 = N("D0 北西の端", D0.x, D0.y, edge: true), nD4 = N("N4 細い道1と細い道4のT字路", d4.x, d4.y), nD1 = N("D1 T字路", d1.x, d1.y), nD2 = N("D2 T字路", d2.x, d2.y), nE = N("E 南東の端", D1.x, D1.y, edge: true);
            int nW = N("W 西の端", 0f, d4.y, edge: true), nK = N("K 行き止まり", c3.x - 5.2f, c3.y + 5.2f);
            // 2026-12-08：建物を32棟置ける道の長さを作るため、細い道5（曲がった大通りから南の端へ）と、路地6（細い道2から北へ。行き止まり）を足した
            float t5 = 0.40f; var c5 = Bez(t5); int nC5 = N("C5 曲がった大通りとのT字路", c5.x, c5.y), nS5 = N("S5 南の端", c5.x, 0f, edge: true);
            var m2 = Vector2.Lerp(d2, c2, 0.5f); int nM2 = N("M2 細い道2の途中のT字路", m2.x, m2.y);
            var ts = new List<(float t, int node)> { (0f, nA), (t1, nC1), (t5, nC5), (tx, nX), (t2, nC2), (t3, nC3), (1f, nB) };
            ts.Sort((a, b) => a.t.CompareTo(b.t));
            int cafeRoad = -1; var curve = new List<int>();
            for (int i = 0; i + 1 < ts.Count; i++)
            {
                int r = Curve($"曲がった大通り {i + 1}", K.Main, ts[i].node, ts[i + 1].node, SubCtrl(ts[i].t, ts[i + 1].t));
                curve.Add(r);
                if (ts[i].node == nX) cafeRoad = r;
            }
            var us = new List<(float u, int node)> { (0f, nD0), (u1, nD1), (uX, nX), (u2, nD2), (1f, nE) };
            us.Sort((a, b) => a.u.CompareTo(b.u));
            var diag = new List<int>(); int diagAfterX = -1;
            for (int i = 0; i + 1 < us.Count; i++)
            {
                int r = Road($"斜めの大通り {i + 1}", K.Main, us[i].node, us[i + 1].node);
                diag.Add(r);
                if (us[i].node == nX) diagAfterX = r;
            }
            int n1 = Road("細い道1（北へ、南の半分）", K.Narrow, nC1, nD4, walkL: true, walkR: true);
            int n1b = Road("細い道1（北へ、北の半分）", K.Narrow, nD4, nD1, walkL: true, walkR: true);
            int n2 = Road("細い道2（東へ、西の半分）", K.Narrow, nD2, nM2, walkL: true, walkR: true);
            int n2b = Road("細い道2（東へ、東の半分）", K.Narrow, nM2, nC2, walkL: true, walkR: true);
            int n5 = Road("細い道5（南へ）", K.Narrow, nC5, nS5, walkL: true, walkR: true);
            int n3 = Road("路地3（行き止まり）", K.Narrow, nC3, nK, walkL: false, walkR: false);
            int n4 = Road("細い道4（西へ）", K.Narrow, nD4, nW, walkL: true, walkR: true);
            // 空く所
            var dirC = (Bez(tx + 0.08f) - X).normalized; var dirD = (D0 - X).normalized;
            var bis = (dirC + dirD).normalized;
            // 2026-12-09 塊C：広場の三角形を、2本の大通りの歩道の外の線に合わせる（T2b では、三角形が車道と歩道の上にかかっていた）。
            // 角＝2本の外の線の交わる所。そこから、それぞれの外の線に沿って 4.6マス。曲がった大通りの外の線は、道の曲がりに合わせて点を取る
            {
                float o = 1.0f + TownLayoutBase.Curb + TownLayoutBase.Walk + 0.02f; // 大通りの半分の幅＋縁石＋歩道
                float half = Vector2.Angle(dirC, dirD) * 0.5f * Mathf.Deg2Rad;
                var corner = X + bis * (o / Mathf.Sin(half));
                var lineD = new List<Vector2>(); for (float s = 0f; s <= 4.6f; s += 0.5f) lineD.Add(corner + dirD * s);
                // 曲がった大通り：X から先の点ごとに、左（広場の側）へ o だけ出す。角から 4.6マスまで
                var lineC = new List<Vector2>();
                for (float t = tx; t < tx + 0.2f; t += 0.002f)
                {
                    var p = Bez(t); var dt = (Bez(t + 0.002f) - p).normalized; var nl = ShapePoly.Left(dt);
                    if (Vector2.Dot(nl, bis) < 0f) nl = -nl;
                    var q = p + nl * o;
                    if (Vector2.Dot(q - corner, dirC) < 0.05f) continue;
                    if (Vector2.Distance(q, corner) > 4.6f) break;
                    lineC.Add(q);
                }
                var poly = new List<Vector2> { corner }; poly.AddRange(lineC); poly.Add(lineD[lineD.Count - 1]);
                areas.Add(new ShapeArea("広場", ShapeAreaKind.Plaza, poly));
            }
            var pc = (c1 + d1 + X) / 3f;
            areas.Add(new ShapeArea("公園", ShapeAreaKind.Park, new List<Vector2> { Vector2.Lerp(pc, c1, 0.42f), Vector2.Lerp(pc, d1, 0.42f), Vector2.Lerp(pc, X, 0.42f) }));
            // 駐車場：斜めの大通りの X より南東、北東の側（商業）。道に沿った長方形
            {
                // 2026-12-09 塊C：歩道の外の縁（中心から 1.0＋縁石＋歩道）に接するように寄せた（T2b は 2.1 で、歩道とのあいだに芝生があり、入口がなかった）
                var dd = (D1 - D0).normalized; var ln = ShapePoly.Left(dd); var p = DiagAt(uX + 0.17f) + ln * (1.0f + TownLayoutBase.Curb + TownLayoutBase.Walk + 0.01f);
                areas.Add(new ShapeArea("駐車場", ShapeAreaKind.Parking, new List<Vector2> { p - dd * 1.6f, p + dd * 1.6f, p + dd * 1.6f + ln * 2.2f, p - dd * 1.6f + ln * 2.2f }));
            }
            // 畑：細い道4の南、西の端（住宅のはずれ）
            {
                var p = new Vector2(0.6f, d4.y - 1.9f);
                areas.Add(new ShapeArea("畑", ShapeAreaKind.Field, new List<Vector2> { p, p + new Vector2(4.6f, 0f), p + new Vector2(4.6f, -3.2f), p + new Vector2(0f, -3.2f) }));
            }
            // 畑2：細い道2の北、斜めの大通りと曲がった大通りのあいだの区画の奥（家並みの裏）
            areas.Add(new ShapeArea("畑（北の区画の奥）", ShapeAreaKind.Field, new List<Vector2> { new Vector2(19.2f, 30.0f), new Vector2(26.6f, 30.0f), new Vector2(26.6f, 34.8f), new Vector2(19.2f, 34.8f) }));
            cafe = (diagAfterX, 2.4f, true); // 斜めの大通りの X の南東、北東の側（信号機のある X の角）
            busStops.Add((curve[0], 4.8f, true)); busStops.Add((diagAfterX, 3.6f, true));
            // 建物を並べる道の順：X のまわりの大通り（両側）→ 工場の区域の大通り → 住宅の細い道 → 残りの大通り
            foreach (var r in new[] { cafeRoad, diagAfterX, cafeRoad - 1, diagAfterX - 1 }) { frontage.Add((r, true)); frontage.Add((r, false)); }
            foreach (var r in curve) if (r != cafeRoad && r != cafeRoad - 1) { frontage.Add((r, true)); frontage.Add((r, false)); }
            foreach (var r in new[] { n1, n1b, n2, n2b, n4, n5, n3 }) { frontage.Add((r, true)); frontage.Add((r, false)); } // 2026-12-09 塊C：路地3（まっすぐ終える）にも家を並べる
            foreach (var r in diag) if (r != diagAfterX && r != diagAfterX - 1) { frontage.Add((r, true)); frontage.Add((r, false)); }
            // 通りの目線（5か所）
            var e1 = Bez(0.62f); var dir1 = (Bez(0.66f) - e1).normalized; var l1 = ShapePoly.Left(dir1);
            eyeViews.Add(new ShapeEyeView("曲がった大通りの歩道から、カーブの先へ（道の先に建物）", e1.x + l1.x * 1.35f, e1.y + l1.y * 1.35f, Mathf.Atan2(dir1.x, dir1.y) * Mathf.Rad2Deg));
            var pv = X + bis * 2.2f;
            eyeViews.Add(new ShapeEyeView("広場の先端から（視界が開ける）", pv.x, pv.y, Mathf.Atan2(-bis.x, -bis.y) * Mathf.Rad2Deg + 180f));
            var dd2 = (D1 - D0).normalized; var ld = ShapePoly.Left(dd2); var e3 = DiagAt(0.30f) + ld * 1.15f;
            eyeViews.Add(new ShapeEyeView("斜めの大通りを南東へ（斜めに向いた家並み）", e3.x, e3.y, Mathf.Atan2(dd2.x, dd2.y) * Mathf.Rad2Deg));
            var k0 = Vector2.Lerp(c3, new Vector2(c3.x - 5.2f, c3.y + 5.2f), 0.15f); var kd = new Vector2(-1f, 1f).normalized;
            eyeViews.Add(new ShapeEyeView("路地3の入口から行き止まりへ（細い道で建物が近い）", k0.x, k0.y, Mathf.Atan2(kd.x, kd.y) * Mathf.Rad2Deg));
            var w0 = Vector2.Lerp(d1, c1, 0.15f); var wd = (c1 - d1).normalized; var wl = ShapePoly.Left(wd); w0 += wl * 0.7f;
            eyeViews.Add(new ShapeEyeView("細い道1を南へ（住宅の並び、道の先に曲がった大通り）", w0.x, w0.y, Mathf.Atan2(wd.x, wd.y) * Mathf.Rad2Deg));
        }
    }
}

namespace PixelCity.EditorTools
{
    public static class TownShapeT2cMenu
    {
        [UnityEditor.MenuItem("PixelCity/街の形の候補/T2b をさらに直した物（T2c）を作り直す")]
        static void Menu() => Debug.Log("[PixelCity] " + TownShapeBuilder.Build(new TownShapeT2c()));
    }
}
