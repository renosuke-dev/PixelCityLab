using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 モダンな家の、屋根まわりと外の形（建物の作りの仕組みに足した物。箱を重ねた形〔BuildingShell.Stack〕に対応）。
    /// - Roofs：箱ごとに、薄い縁（板）と屋上の床。上の箱の壁と面がそろう所には、縁を作らない（壁が下から上まで続く）。
    /// - Railing：人が出る屋上の、金属の手すり。Canopy：玄関の上へ、縁をそのまま前へ延ばした庇。Porch：玄関の前の段。WallLight：玄関の横の細い灯り。
    /// 数字は BuildingRules.ModernHouse。材質の番号は WallKit（縁・庇・手すり・灯りの箱＝Trim、床と段＝Roof、灯り＝Glow）。
    /// </summary>
    public static class ModernKit
    {
        const float Dot = BuildingRules.Dot, Eps = 1e-4f;
        static readonly WallSide[] Sides = { WallSide.Front, WallSide.Right, WallSide.Back, WallSide.Left };

        static bool IsTop(BuildingShell x) => !x.Boxes.Any(o => Stands(x, o));
        /// <summary>箱 o が、箱 x の上に立っているか。</summary>
        static bool Stands(BuildingShell x, BuildingShell o) => o != x && Mathf.Abs(o.foundationHeight - x.wallTop) < Eps;
        static float Out(BuildingShell x) => (IsTop(x) ? x.rules.topOut : x.rules.edgeOut) * Dot;

        /// <summary>この箱の壁の上の端のうち、上の箱の壁が続いていない区間（壁の左の端から）。</summary>
        static List<(float a, float c)> Free(BuildingShell x, WallSide side)
        {
            float L = x.Wall(side).length, cur = 0f; var free = new List<(float, float)>();
            foreach (var (a, c) in x.Boxes.Where(o => Stands(x, o) && x.SamePlane(o, side)).Select(o => (a: x.Shift(o, side), c: x.Shift(o, side) + o.Wall(side).length)).OrderBy(v => v.a))
            { if (a - cur > Eps) free.Add((cur, a)); cur = Mathf.Max(cur, c); }
            if (L - cur > Eps) free.Add((cur, L));
            return free;
        }

        /// <summary>縁の板の、下と上の高さ。</summary>
        public static (float y0, float y1) EdgeY(BuildingShell x) => (x.wallTop - (x.rules.edgeH - x.rules.edgeAbove) * Dot, x.wallTop + x.rules.edgeAbove * Dot);

        public static void Roofs(BuildingShell g, PixelMeshBuilder b)
        {
            foreach (var x in g.Boxes)
            {
                float o = Out(x), n = x.rules.edgeW * Dot - o; var (y0, y1) = EdgeY(x); // n：縁の内側の端（壁の面から内へ。出が幅より大きい屋根では、壁の外になり、マイナス）
                // 縁：表と裏が角を受け持ち、左右はその間（重ならない）
                foreach (var side in Sides)
                {
                    var w = x.Wall(side); bool fb = side == WallSide.Front || side == WallSide.Back;
                    foreach (var (a, c) in Free(x, side))
                        WallKit.Box(b, WallKit.Trim, w.P(a < Eps ? (fb ? -o : n) : a, y0, o), w.P(c > w.length - Eps ? w.length + (fb ? o : -n) : c, y1, -n));
                }
                // 縁の幅より外へ出す屋根（いちばん上）：縁と壁の間の、軒の裏
                if (n < 0f) b.AddBox(WallKit.Trim, new Vector3(x.at.x - x.width * 0.5f + n, y0, x.at.y - x.depth * 0.5f + n), new Vector3(x.at.x + x.width * 0.5f - n, x.wallTop, x.at.y + x.depth * 0.5f - n), BoxFaces.Bottom);
                // 屋上の床：縁の内側。上の箱が立っている所は作らない
                float x0 = x.at.x - x.width * 0.5f + n, x1 = x.at.x + x.width * 0.5f - n, z0 = x.at.y - x.depth * 0.5f + n, z1 = x.at.y + x.depth * 0.5f - n;
                var feet = x.Boxes.Where(u => Stands(x, u)).Select(u => (a: u.at.x - u.width * 0.5f, c: u.at.x + u.width * 0.5f, d: u.at.y - u.depth * 0.5f, e: u.at.y + u.depth * 0.5f)).ToList();
                var xs = new[] { x0, x1 }.Concat(feet.SelectMany(f => new[] { f.a, f.c })).Select(v => Mathf.Clamp(v, x0, x1)).Distinct().OrderBy(v => v).ToList();
                var zs = new[] { z0, z1 }.Concat(feet.SelectMany(f => new[] { f.d, f.e })).Select(v => Mathf.Clamp(v, z0, z1)).Distinct().OrderBy(v => v).ToList();
                for (int i = 0; i + 1 < xs.Count; i++)
                    for (int j = 0; j + 1 < zs.Count; j++)
                    {
                        float cx = (xs[i] + xs[i + 1]) * 0.5f, cz = (zs[j] + zs[j + 1]) * 0.5f;
                        if (xs[i + 1] - xs[i] < Eps || zs[j + 1] - zs[j] < Eps || feet.Any(f => cx > f.a && cx < f.c && cz > f.d && cz < f.e)) continue;
                        b.AddRect(WallKit.Roof, new Vector3(xs[i], x.wallTop, zs[j]), Vector3.right * (xs[i + 1] - xs[i]), Vector3.forward * (zs[j + 1] - zs[j]), new Vector2(xs[i], zs[j]), Vector3.up);
                    }
            }
        }

        /// <summary>人が出る屋上の手すり：縁の板の上に、柱（2角。約 32 おき）、上の横木（幅 3・高さ 3）、中の横木 2本（2角）。</summary>
        public static void Railing(BuildingShell x, PixelMeshBuilder b)
        {
            float o = Out(x), c = o - x.rules.edgeW * 0.5f * Dot, y0 = EdgeY(x).y1, top = x.wallTop + x.rules.railH * Dot;
            foreach (var side in Sides)
            {
                var w = x.Wall(side); bool fb = side == WallSide.Front || side == WallSide.Back;
                foreach (var (a, e) in Free(x, side))
                {
                    bool ca = a < Eps, ce = e > w.length - Eps;
                    void Bar(float ya, float yb, float half)
                    {
                        float s0 = ca ? (fb ? -c - half : -c + half) : a, s1 = ce ? w.length + (fb ? c + half : c - half) : e;
                        WallKit.Box(b, WallKit.Trim, w.P(s0, ya, c - half), w.P(s1, yb, c + half));
                    }
                    Bar(top - 3 * Dot, top, 1.5f * Dot);
                    float gap = (top - 3 * Dot - y0) / 3f; for (int k = 1; k <= 2; k++) Bar(y0 + gap * k - Dot, y0 + gap * k + Dot, Dot);
                    // 柱：角の柱は、表と裏が立てる
                    float p0 = ca ? -c : a + 2 * Dot, p1 = ce ? w.length + c : e - 2 * Dot; int m = Mathf.Max(1, Mathf.RoundToInt((p1 - p0) / (32 * Dot)));
                    for (int i = 0; i <= m; i++)
                    {
                        if (!fb && ((i == 0 && ca) || (i == m && ce))) continue;
                        float s = Mathf.Lerp(p0, p1, (float)i / m);
                        WallKit.Box(b, WallKit.Trim, w.P(s - Dot, y0, c - Dot), w.P(s + Dot, top - 3 * Dot, c + Dot), BoxFaces.Sides);
                    }
                }
            }
        }

        /// <summary>玄関の上：縁の板を、同じ厚みのまま、canopyOut まで前へ延ばす（s0〜s1）。</summary>
        public static void Canopy(BuildingShell x, WallSide side, float s0, float s1, PixelMeshBuilder b)
        {
            var w = x.Wall(side); var (y0, y1) = EdgeY(x);
            WallKit.Box(b, WallKit.Trim, w.P(s0, y0, Out(x)), w.P(s1, y1, x.rules.canopyOut * Dot), BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal));
        }

        /// <summary>玄関の前の段：1段目（高さは基礎と同じ。depth まで）と、その前の低い段（半分の高さ）。</summary>
        public static void Porch(BuildingShell x, WallSide side, float s0, float s1, float depth, float step, PixelMeshBuilder b)
        {
            var w = x.Wall(side); var f = BoxFaces.All & ~BoxFaces.Bottom & ~PixelMeshBuilder.FaceFor(-w.normal); float h = x.foundationHeight;
            WallKit.Box(b, WallKit.Roof, w.P(s0, 0f, x.foundationP), w.P(s1, h, depth), f);
            WallKit.Box(b, WallKit.Roof, w.P(s0, 0f, depth), w.P(s1, h * 0.5f, depth + step), f);
        }

        /// <summary>玄関の横の細い灯り（辞書の灯りは、笠のあるランタンの形なので使わない）：黒い板（5×20、出 2）、上下のふた（出 5）、その間の光る箱（3×14、出 4）。光る材質は街灯と同じ。</summary>
        public static void WallLight(BuildingShell x, WallSide side, float s, float y, PixelMeshBuilder b)
        {
            var w = x.Wall(side); var f = BoxFaces.All & ~PixelMeshBuilder.FaceFor(-w.normal);
            void Part(int sub, float half, float ya, float yb, float na, float nb, BoxFaces faces) => WallKit.Box(b, sub, w.P(s - half * Dot, y + ya * Dot, na * Dot), w.P(s + half * Dot, y + yb * Dot, nb * Dot), faces);
            Part(WallKit.Trim, 2.5f, 0, 20, 0, 2, f); Part(WallKit.Trim, 2.5f, 0, 3, 2, 5, f); Part(WallKit.Trim, 2.5f, 17, 20, 2, 5, f);
            Part(WallKit.Glow, 1.5f, 3, 17, 2, 4, f & ~BoxFaces.Top & ~BoxFaces.Bottom);
        }
    }
}
