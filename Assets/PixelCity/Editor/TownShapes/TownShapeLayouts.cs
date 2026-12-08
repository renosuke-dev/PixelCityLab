using System.Collections.Generic;
using UnityEngine;
using K = PixelCity.EditorTools.ShapeRoadKind;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// T1 格子を崩す：道はまっすぐ。区画の大きさをばらばらにし、T字路・行き止まり・広場を入れる。大通り（車道8m、両側に歩道）と細い道（車道5m、歩道は片側か、なし）。
    /// マップ 40×36。大通りは東西（z 12）と南北（x 13、南の端から z 23 まで）。信号機は大通りどうしの十字路 B。
    /// 中心の区画（大通りの北東の角）に広場、南西に公園。工場は東の端、商業は広場のまわり。
    /// </summary>
    public class TownShapeT1 : TownShapeLayout
    {
        public override string Id => "T1";
        public override string Title => "T1 格子を崩す";
        public override float W => 40f;
        public override float H => 36f;
        public override ShapeZone ZoneAt(Vector2 p)
        {
            if (p.x > 29f && p.y < 23f) return ShapeZone.Industrial;
            if (p.x > 13f && p.x < 29f && p.y > 7f && p.y < 23f) return ShapeZone.Commercial;
            return ShapeZone.Residential;
        }
        public override void Define()
        {
            int A = N("A 西の端", 0, 12, edge: true), B = N("B 大通りの十字路", 13, 12, signal: true), C = N("C", 27, 12), D = N("D 東の端", 40, 12, edge: true);
            int E = N("E 南の端", 13, 0, edge: true), G = N("G", 13, 23), F = N("F 北の端", 13, 36, edge: true);
            int J = N("J 西の端", 0, 23, edge: true), L = N("L", 6, 23), Kn = N("K 行き止まり", 6, 31.5f), Hn = N("H", 27, 23), M = N("M 東の端", 40, 23, edge: true), I = N("I 北の端", 27, 36, edge: true);
            int Nn = N("N 行き止まり", 27, 3.5f), P = N("P", 34, 12), Q = N("Q 行き止まり", 34, 3.0f), R = N("R", 20, 23), S = N("S 行き止まり", 20, 30.5f);
            Road("大通り 東西（西）", K.Main, A, B); int bc = Road("大通り 東西（中）", K.Main, B, C); Road("大通り 東西（東1）", K.Main, C, P); Road("大通り 東西（東2）", K.Main, P, D);
            Road("大通り 南北（南）", K.Main, E, B); Road("大通り 南北（北）", K.Main, B, G);
            Road("細い道 北へ", K.Narrow, G, F, walkL: true, walkR: false);
            Road("細い道 東西（西）", K.Narrow, J, L, walkL: true, walkR: false); Road("細い道 東西（西2）", K.Narrow, L, G, walkL: true, walkR: false);
            Road("細い道 東西（中）", K.Narrow, G, R, walkL: true, walkR: false); Road("細い道 東西（中2）", K.Narrow, R, Hn, walkL: true, walkR: false); Road("細い道 東西（東）", K.Narrow, Hn, M, walkL: true, walkR: false);
            Road("路地 L（行き止まり）", K.Narrow, L, Kn, walkL: false, walkR: false);
            Road("路地 R（行き止まり）", K.Narrow, R, S, walkL: false, walkR: false);
            Road("細い道 南北（C〜H）", K.Narrow, C, Hn, walkL: false, walkR: true); Road("細い道 北へ（H〜I）", K.Narrow, Hn, I, walkL: false, walkR: true);
            Road("路地 N（行き止まり）", K.Narrow, C, Nn, walkL: true, walkR: false);
            Road("工場の道（行き止まり）", K.Narrow, P, Q, walkL: false, walkR: false);
            areas.Add(new ShapeArea("広場", ShapeAreaKind.Plaza, Rect(15.2f, 14.4f, 21.2f, 20.6f)));
            areas.Add(new ShapeArea("公園", ShapeAreaKind.Park, Rect(2.0f, 2.0f, 9.5f, 9.4f)));
            cafe = (bc, 9.2f, true); // 大通り 東西（中）の北側、広場の東の角
            busStops.Add((0, 6f, true)); busStops.Add((bc, 4f, false));
            eyeViews.Add(new ShapeEyeView("路地 L の行き止まりへ（細い道で建物が近い。路地の端に立つ）", 5.7f, 24.6f, 0f));
            eyeViews.Add(new ShapeEyeView("広場の角から（視界が開ける）", 14.9f, 13.6f, 45f));
            eyeViews.Add(new ShapeEyeView("大通りを東へ（道の先に工場）", 15.5f, 10.9f, 90f));
        }
    }

    /// <summary>
    /// T2 斜めの道と曲がった道：大通りを1本ゆるく曲げ（南西から北東へ。2次ベジェ）、斜めに横切る大通りを1本（北西から南東へ）。
    /// 細い道は、斜めの道と曲がった道をつなぐ。建物は面している道に沿って向きを変える。三角形・台形の残りの所は、広場と公園。マップ 40×38。
    /// </summary>
    public class TownShapeT2 : TownShapeLayout
    {
        public override string Id => "T2";
        public override string Title => "T2 斜めの道と曲がった道";
        public override float W => 40f;
        public override float H => 38f;
        static readonly Vector2 P0 = new Vector2(0f, 8f), P1 = new Vector2(24f, 2f), P2 = new Vector2(40f, 33f); // 曲がった大通り
        static readonly Vector2 D0 = new Vector2(3f, 38f), D1 = new Vector2(38f, 0f);                          // 斜めの大通り
        static Vector2 Bez(float t) => (1 - t) * (1 - t) * P0 + 2 * (1 - t) * t * P1 + t * t * P2;
        static Vector2 SubCtrl(float t0, float t1) => (1 - t0) * (1 - t1) * P0 + ((1 - t0) * t1 + t0 * (1 - t1)) * P1 + t0 * t1 * P2;
        /// <summary>曲がった道と、点 a から b への直線の交わる t（なければ −1）。</summary>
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
        public override ShapeZone ZoneAt(Vector2 p)
        {
            var x = Bez(Cross(D0, D1));
            if (Vector2.Distance(p, x) < 9.5f) return ShapeZone.Commercial;
            if (p.x > 22f && p.y < 14f) return ShapeZone.Industrial;
            return ShapeZone.Residential;
        }
        public override void Define()
        {
            float tx = Cross(D0, D1); var X = Bez(tx);
            float uX = Vector2.Dot(X - D0, D1 - D0) / (D1 - D0).sqrMagnitude;
            // 細い道1：曲がった道の t=0.22 から、まっすぐ北へ、斜めの道まで
            float t1 = 0.22f; var c1 = Bez(t1);
            float u1 = (c1.x - D0.x) / (D1.x - D0.x); var d1 = DiagAt(u1);
            // 細い道2：斜めの道の u=0.42（交差点 X の北西）から、まっすぐ東へ、曲がった道まで（広場の北を通る）
            float u2 = 0.42f; var d2 = DiagAt(u2);
            float t2 = Cross(d2, d2 + new Vector2(60f, 0f)); var c2 = Bez(t2);
            // 細い道3：曲がった道の t=0.80 から北西へ（行き止まり）
            float t3 = 0.80f; var c3 = Bez(t3);
            // 細い道4：斜めの道の u=0.22 から西へ、マップの端まで
            float u4 = 0.20f; var d4 = DiagAt(u4);
            int nA = N("A 南西の端", P0.x, P0.y, edge: true), nC1 = N("C1", c1.x, c1.y), nX = N("X 斜めの道と曲がった道の交差点", X.x, X.y, signal: true), nC2 = N("C2", c2.x, c2.y), nC3 = N("C3", c3.x, c3.y), nB = N("B 北東の端", P2.x, P2.y, edge: true);
            int nD0 = N("D0 北西の端", D0.x, D0.y, edge: true), nD4 = N("D4", d4.x, d4.y), nD1 = N("D1", d1.x, d1.y), nD2 = N("D2", d2.x, d2.y), nE = N("E 南東の端", D1.x, D1.y, edge: true);
            int nW = N("W 西の端", 0f, d4.y, edge: true), nK = N("K 行き止まり", c3.x - 6.5f, c3.y + 6.5f);
            // 曲がった大通り（交差点で分け、それぞれ同じ曲線の一部）
            var ts = new List<(float t, int node)> { (0f, nA), (t1, nC1), (tx, nX), (t2, nC2), (t3, nC3), (1f, nB) };
            ts.Sort((a, b) => a.t.CompareTo(b.t));
            int cafeRoad = -1;
            for (int i = 0; i + 1 < ts.Count; i++)
            {
                int r = Curve($"曲がった大通り {i + 1}", K.Main, ts[i].node, ts[i + 1].node, SubCtrl(ts[i].t, ts[i + 1].t));
                if (ts[i].node == nX) cafeRoad = r;
            }
            // 斜めの大通り（北西→南東）
            var us = new List<(float u, int node)> { (0f, nD0), (u4, nD4), (u1, nD1), (uX, nX), (u2, nD2), (1f, nE) };
            us.Sort((a, b) => a.u.CompareTo(b.u));
            int diagAfterX = -1;
            for (int i = 0; i + 1 < us.Count; i++)
            {
                int r = Road($"斜めの大通り {i + 1}", K.Main, us[i].node, us[i + 1].node);
                if (us[i].node == nX) diagAfterX = r;
            }
            Road("細い道1（北へ）", K.Narrow, nC1, nD1, walkL: true, walkR: false);
            Road("細い道2（東へ）", K.Narrow, nD2, nC2, walkL: true, walkR: false);
            Road("路地3（行き止まり）", K.Narrow, nC3, nK, walkL: false, walkR: false);
            Road("細い道4（西へ）", K.Narrow, nD4, nW, walkL: true, walkR: false);
            // 三角形の残り：交差点 X の北（斜めの道と曲がった道のあいだ）を広場、細い道1と2の三角形を公園
            var dirC = (Bez(tx + 0.08f) - X).normalized; var dirD = (D0 - X).normalized;
            areas.Add(new ShapeArea("広場", ShapeAreaKind.Plaza, new List<Vector2> { X + (dirC + dirD).normalized * 3.6f, X + dirC * 9.0f + (dirC + dirD).normalized * 1.0f, X + dirD * 8.5f + (dirC + dirD).normalized * 1.0f }));
            var pc = (c1 + d1 + X) / 3f;
            areas.Add(new ShapeArea("公園", ShapeAreaKind.Park, new List<Vector2> { Vector2.Lerp(pc, c1, 0.45f), Vector2.Lerp(pc, d1, 0.45f), Vector2.Lerp(pc, X, 0.45f) }));
            cafe = (cafeRoad, 8.5f, true); // 交差点 X から北東へ曲がる大通りの、広場の側（広場の東の角に面する）
            busStops.Add((0, 6f, true)); busStops.Add((diagAfterX - 2, 4f, true));
            var e1 = Bez(0.62f); var dir1 = (Bez(0.66f) - e1).normalized; var l1 = ShapePoly.Left(dir1);
            eyeViews.Add(new ShapeEyeView("曲がった大通りの歩道から、カーブの先へ", e1.x + l1.x * 1.35f, e1.y + l1.y * 1.35f, Mathf.Atan2(dir1.x, dir1.y) * Mathf.Rad2Deg));
            var pv = X + (dirC + dirD).normalized * 2.4f;
            eyeViews.Add(new ShapeEyeView("広場の先端から（三角形の広場）", pv.x, pv.y, Mathf.Atan2(-(dirC + dirD).x, -(dirC + dirD).y) * Mathf.Rad2Deg + 180f));
            var dd = (D1 - D0).normalized; var ld = ShapePoly.Left(dd); var e3 = DiagAt(0.30f) + ld * 1.15f;
            eyeViews.Add(new ShapeEyeView("斜めの大通りを南東へ（斜めに向いた家並み）", e3.x, e3.y, Mathf.Atan2(dd.x, dd.y) * Mathf.Rad2Deg));
        }
    }

    /// <summary>
    /// T3 中心から広がる街：中心に広場（敷石と木とベンチ。噴水はなし）、そのまわりを内の輪の道（半径5.5）。そこから道が5本、放射状に出る（北と南西は大通り、ほかは細い道）。
    /// 外側を外の輪の道（半径16）がつなぐ。北と東の道は、マップの端まで延びる。中心に商業、外側に住宅、東に工場。南に公園。マップ 42×42。
    /// </summary>
    public class TownShapeT3 : TownShapeLayout
    {
        public override string Id => "T3";
        public override string Title => "T3 中心から広がる街";
        public override float W => 42f;
        public override float H => 42f;
        static readonly Vector2 C = new Vector2(21f, 21f);
        const float Rin = 5.5f, Rout = 16f;
        static readonly float[] Ang = { 90f, 162f, 234f, 306f, 18f };
        static Vector2 Pol(float r, float deg) => C + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
        public override ShapeZone ZoneAt(Vector2 p)
        {
            float r = Vector2.Distance(p, C); float a = Mathf.Repeat(Mathf.Atan2(p.y - C.y, p.x - C.x) * Mathf.Rad2Deg, 360f);
            if (r < 11.5f) return ShapeZone.Commercial;
            if ((a > 320f || a < 70f) && r > 11.5f) return ShapeZone.Industrial;
            return ShapeZone.Residential;
        }
        public override void Define()
        {
            var inner = new int[5]; var outer = new int[5];
            for (int i = 0; i < 5; i++)
            {
                var pi = Pol(Rin, Ang[i]); var po = Pol(Rout, Ang[i]);
                inner[i] = N($"内の輪 {Ang[i]}°", pi.x, pi.y, signal: i == 0 || i == 2);
                outer[i] = N($"外の輪 {Ang[i]}°", po.x, po.y);
            }
            // 内の輪（反時計回り。左が内側＝広場の側）。角度の順に並べ直す
            var order = new[] { 4, 0, 1, 2, 3 }; // 18° → 90° → 162° → 234° → 306° → 18°
            int cafeArc = -1;
            for (int q = 0; q < 5; q++)
            {
                int i = order[q], j = order[(q + 1) % 5];
                float a0 = Ang[i], a1 = Ang[j]; if (a1 < a0) a1 += 360f;
                int r = Arc($"内の輪の道 {a0}°〜{Mathf.Repeat(a1, 360f)}°", K.Narrow, inner[i], inner[j], C, Rin, a0, a1, walkL: true, walkR: true);
                if (i == 0) cafeArc = r; // 90°〜162°（北西）
            }
            for (int q = 0; q < 5; q++)
            {
                int i = order[q], j = order[(q + 1) % 5];
                float a0 = Ang[i], a1 = Ang[j]; if (a1 < a0) a1 += 360f;
                Arc($"外の輪の道 {a0}°〜{Mathf.Repeat(a1, 360f)}°", K.Narrow, outer[i], outer[j], C, Rout, a0, a1, walkL: true, walkR: true);
            }
            for (int i = 0; i < 5; i++)
                Road($"放射の道 {Ang[i]}°", i == 0 || i == 2 ? K.Main : K.Narrow, inner[i], outer[i], walkL: true, walkR: i == 0 || i == 2);
            // 北と東の道は、マップの端まで
            int nEdgeN = N("北の端", C.x, 42f, edge: true); Road("北の道（外へ）", K.Main, outer[0], nEdgeN);
            var pe = Pol(Rout, 18f); var edgeE = new Vector2(42f, pe.y + (42f - pe.x) * Mathf.Tan(18f * Mathf.Deg2Rad));
            int nEdgeE = N("東の端", edgeE.x, edgeE.y, edge: true); Road("東の道（外へ・工場）", K.Narrow, outer[4], nEdgeE, walkL: true, walkR: false);
            var sw = Pol(Rout, 234f); var edgeSW = C + (sw - C).normalized * 29.7f;
            int nEdgeSW = N("南西の端", Mathf.Max(0f, edgeSW.x), Mathf.Max(0f, edgeSW.y), edge: true); Road("南西の道（外へ）", K.Main, outer[2], nEdgeSW);
            areas.Add(new ShapeArea("中心の広場", ShapeAreaKind.Plaza, Circle(C, 4.2f, 24)));
            // 公園：南（270°）の、外の輪の内側の扇形
            var park = new List<Vector2>();
            for (int i = 0; i <= 8; i++) park.Add(Pol(9.6f, 250f + i * 5f));
            for (int i = 8; i >= 0; i--) park.Add(Pol(14.2f, 250f + i * 5f));
            areas.Add(new ShapeArea("公園", ShapeAreaKind.Park, park));
            cafe = (cafeArc, 3.0f, false); // 内の輪の外側（広場に面する）
            busStops.Add((15, 3f, true)); busStops.Add((15, 7f, false));
            var e1 = Pol(Rin + 6.2f, 234f) + new Vector2(Mathf.Cos(144f * Mathf.Deg2Rad), Mathf.Sin(144f * Mathf.Deg2Rad)) * 1.15f;
            eyeViews.Add(new ShapeEyeView("放射の道から広場へ（道の先に広場）", e1.x, e1.y, Mathf.Atan2(C.x - e1.x, C.y - e1.y) * Mathf.Rad2Deg));
            var e2 = Pol(Rout + 0.95f, 135f); var tdir = new Vector2(-Mathf.Sin(135f * Mathf.Deg2Rad), Mathf.Cos(135f * Mathf.Deg2Rad));
            eyeViews.Add(new ShapeEyeView("外の輪の道を左へ回る（曲がった家並み）", e2.x, e2.y, Mathf.Atan2(tdir.x, tdir.y) * Mathf.Rad2Deg));
            var e3 = Pol(2.5f, 300f);
            eyeViews.Add(new ShapeEyeView("中心の広場から北西の店を見る", e3.x, e3.y, 315f));
        }
    }
}
