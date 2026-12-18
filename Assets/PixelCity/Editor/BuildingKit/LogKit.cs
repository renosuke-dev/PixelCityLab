using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 ログハウスの壁と外の形（建物の作りの仕組みに足した物）。数字は BuildingRules.LogHouse（見本〔Meshy〕を測った数字）。
    /// - Face：壁の面を作る処理（BuildingShell.wallFace に入れる）。relief が 0 なら平らな面（L2：丸太は絵）、0 より大きければ丸太の段を形にする（L1）。
    ///   妻の壁は、三角の中も同じ処理で作る（妻の窓の穴をあける）。丸太の段は、側面は基礎の上から、妻の壁は半段ずらす（logPhase）。
    /// - Corners：角で交わる丸太の突き出し（8角の筒と、端の丸い面）。どの版も形にする。
    /// - Porch：ポーチ（床・段・柱・梁・片流れの屋根）。形の一部として作る（部品の辞書には足さない）。
    /// 「壁の面」は、丸太の山の面（いちばん外）。谷は、そこから logRelief だけ奥。
    /// 材質の番号：丸太＝Wall、端の丸い面＝Corner、ポーチの板＝Belt、屋根の板＝Roof、軒の裏・鼻隠し＝Trim。
    /// </summary>
    public static class LogKit
    {
        const float Dot = BuildingRules.Dot;
        /// <summary>丸太1段の断面の点（段の下の端から、ドット）。L1 の段は、この点で4つの面に分ける（★断面の角の数）。</summary>
        static readonly float[] Ts = { 0f, 2f, 4f, 6f, 8f };

        /// <summary>この壁の段の始まり（地面から）。側面（軒のある壁）は基礎の上、妻の壁は半段ずらす。</summary>
        public static float Base(BuildingShell x, WallSide side) => x.foundationHeight + (x.IsGableWall(side) ? (x.rules.logPhase - x.rules.logCourse) * Dot : 0f);

        /// <summary>高さ y での、山の面から奥への深さ（放物線。段の中ほど 0、段の境 relief）と、その傾き。段の境（谷）では、帯の上の端なら下の段の値（上向き）、下の端なら上の段の値（下向き）。</summary>
        static (float d, float slope) Depth(BuildingRules r, float relief, float y, float b, bool upperEdge)
        {
            if (relief <= 0f) return (0f, 0f);
            float c = r.logCourse * Dot, t = Mathf.Repeat(y - b, c) / c * 8f; // 0〜8
            if (Mathf.Abs(y - b - Mathf.Round((y - b) / c) * c) < 1e-5f) t = upperEdge ? 8f : 0f;
            float u = (t - 4f) / 4f; return (relief * Dot * u * u, relief * u * 0.5f);
        }

        public static System.Action<BuildingShell, WallSide, List<BuildingShell.Opening>, PixelMeshBuilder> Face(float relief) => (x, side, ops, b) => Face(x, side, ops, b, relief);

        /// <summary>壁1面の面（穴をあけた、平らな面か、丸太の段）。</summary>
        public static void Face(BuildingShell x, WallSide side, List<BuildingShell.Opening> ops, PixelMeshBuilder b, float relief)
        {
            var r = x.rules; var w = x.Wall(side); float L = w.length, fy = x.foundationHeight, top = x.wallTop; bool gable = x.IsGableWall(side);
            float ridge = gable ? top + x.roofRise : top, bs = Base(x, side), c = r.logCourse * Dot;
            float Half(float y) => y <= top + 1e-6f ? L * 0.5f : L * 0.5f * Mathf.Max(0f, 1f - (y - top) / x.roofRise);
            var ys = new List<float> { fy, top, ridge };
            foreach (var o in ops) { ys.Add(o.y0); ys.Add(o.y1); }
            if (relief > 0f) for (int k = 0; bs + k * c < ridge; k++) foreach (var t in Ts) ys.Add(bs + k * c + t * Dot);
            ys = ys.Where(y => y >= fy - 1e-6f && y <= ridge + 1e-6f).Select(y => Mathf.Round(y * 4096f) / 4096f).Distinct().OrderBy(y => y).ToList();
            for (int j = 0; j + 1 < ys.Count; j++)
            {
                float ya = ys[j], yb = ys[j + 1]; if (yb - ya < 1e-6f) continue;
                float ha = Half(ya), hb = Half(yb); if (ha < 1e-6f && hb < 1e-6f) continue;
                // 帯の中で、穴でない区間（穴の上下の辺は、帯の境にある）
                var cuts = ops.Where(o => o.y0 <= ya + 1e-6f && o.y1 >= yb - 1e-6f).OrderBy(o => o.s0).ToList();
                var segs = new List<(float a, float c, bool ea, bool ec)>(); float cur = float.NegativeInfinity; bool curEdge = true;
                foreach (var o in cuts) { segs.Add((cur, o.s0, curEdge, false)); cur = o.s1; curEdge = false; }
                segs.Add((cur, float.PositiveInfinity, curEdge, true));
                var (da, sa) = Depth(r, relief, ya, bs, false); var (db, sb) = Depth(r, relief, yb, bs, true);
                Vector3 N(float slope) => relief > 0f ? (w.normal + Vector3.up * slope).normalized : w.normal;
                foreach (var (a, e, ea, ec) in segs)
                {
                    // 区間の左右の端：壁の端（妻の三角の斜めの辺）か、穴の辺
                    float a0 = ea ? L * 0.5f - ha : a, a1 = ea ? L * 0.5f - hb : a, c0 = ec ? L * 0.5f + ha : e, c1 = ec ? L * 0.5f + hb : e;
                    a0 = Mathf.Max(a0, L * 0.5f - ha); a1 = Mathf.Max(a1, L * 0.5f - hb); c0 = Mathf.Min(c0, L * 0.5f + ha); c1 = Mathf.Min(c1, L * 0.5f + hb);
                    if (c0 - a0 < 1e-6f && c1 - a1 < 1e-6f) continue;
                    Vector3 p0 = w.P(a0, ya, -da), p1 = w.P(a1, yb, -db), p2 = w.P(c1, yb, -db), p3 = w.P(c0, ya, -da);
                    Vector2 U(float s, float y) => new Vector2(w.u + s, y - bs);
                    if (c1 - a1 < 1e-6f) b.AddTriangle(x.wallSub, p0, p1, p3, U(a0, ya), U(a1, yb), U(c0, ya), N(sa), N(sb), N(sa), w.normal);
                    else if (c0 - a0 < 1e-6f) b.AddTriangle(x.wallSub, p0, p1, p2, U(a0, ya), U(a1, yb), U(c1, yb), N(sa), N(sb), N(sb), w.normal);
                    else b.AddQuad(x.wallSub, p0, p1, p2, p3, U(a0, ya), U(a1, yb), U(c1, yb), U(c0, ya), N(sa), N(sb), N(sb), N(sa), w.normal);
                }
            }
        }

        /// <summary>
        /// 角で交わる丸太の突き出し：壁ごと・段ごとに、両端へ 8角の筒（山の面から奥へ太さ分。上下の面は、積んだ段に隠れるので作らない）と、端の丸い面（Corner の材質。絵は 1本に1つの丸）。
        /// 筒は、となりの壁の面から logEnd 外へ出る。inside：となりの壁の厚みの中へ入る長さ（L1 は太さ分。L2 は 0：平らな壁の面と重ならないように）。
        /// 段の中心が基礎より下、または段の下の端が壁の上の端より上の段は、作らない。返り値：筒の数。
        /// </summary>
        public static int Corners(BuildingShell x, PixelMeshBuilder b, float inside)
        {
            var r = x.rules; float c = r.logCourse * Dot, R = c * 0.5f, end = r.logEnd * Dot; int n = 0;
            foreach (WallSide side in new[] { WallSide.Front, WallSide.Right, WallSide.Back, WallSide.Left })
            {
                var w = x.Wall(side); float bs = Base(x, side);
                for (int k = 0; bs + k * c < x.wallTop - 1e-6f; k++)
                {
                    float cy = bs + k * c + R; if (cy < x.foundationHeight + 1e-6f) continue;
                    Log(b, w, -end, inside, cy, R, true, bs); Log(b, w, w.length - inside, w.length + end, cy, R, false, bs); n += 2;
                }
            }
            return n;
        }

        /// <summary>8角の筒1本（壁に沿って s0〜s1。中心は山の面から R 奥、高さ cy）。capAtStart：s0 の側に端の丸い面（false なら s1 の側）。</summary>
        static void Log(PixelMeshBuilder b, BuildingShell.Face w, float s0, float s1, float cy, float R, bool capAtStart, float bs)
        {
            // 8角：平らな面が、外・上・奥・下を向く（apothem R）。頂点は 22.5°＋45°k
            float rv = R / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            Vector3 Dir(float deg) => w.normal * Mathf.Cos(deg * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(deg * Mathf.Deg2Rad);
            Vector3 center(float s) => w.P(s, cy, -R);
            for (int k = 0; k < 8; k++)
            {
                float a0 = 22.5f + 45f * (k - 1), a1 = a0 + 45f, mid = a0 + 22.5f; // mid：面の向き（0＝外）
                if (Mathf.Abs(Mathf.DeltaAngle(mid, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(mid, 270f)) < 1f) continue; // 上と下の面は作らない
                Vector3 d0 = Dir(a0), d1 = Dir(a1);
                Vector3 q0 = center(s0) + d0 * rv, q1 = center(s0) + d1 * rv, q2 = center(s1) + d1 * rv, q3 = center(s1) + d0 * rv;
                Vector2 U(Vector3 p, float s) => new Vector2(w.u + s, p.y - bs);
                b.AddQuad(WallKit.Wall, q0, q1, q2, q3, U(q0, s0), U(q1, s0), U(q2, s1), U(q3, s1), d0, d1, d1, d0, Dir(mid));
            }
            // 端の丸い面（8角。絵は 8×8 の丸を1つ：中心が絵の中心）
            float sc = capAtStart ? s0 : s1; Vector3 cn = capAtStart ? -w.right : w.right, cc = center(sc);
            var pts = Enumerable.Range(0, 8).Select(k => cc + Dir(22.5f + 45f * k) * rv).ToArray();
            Vector2 UV(Vector3 p) { var d = p - cc; return new Vector2(Vector3.Dot(d, w.normal) + R, d.y + R); }
            for (int k = 1; k < 7; k++) b.AddTriangle(WallKit.Corner, pts[0], pts[k], pts[k + 1], UV(pts[0]), UV(pts[k]), UV(pts[k + 1]), cn);
        }

        /// <summary>
        /// ポーチ（side の壁の前。壁に沿って中央）：床（板の箱）と下の囲い、段2つ、丸太の柱2本（8角）、梁、片流れの屋根（上の面は屋根の板、裏と前の端と横の端は Trim）。
        /// 数字（ドット）：床 奥行き porchDepth・幅 142・高さ porchFloorH（板の厚み 3）。段 幅 76、上の段 奥行き 8・高さ 10、下の段 奥行き 7・高さ 5。柱 太さ 8、壁から 51・中心から ±64.5、梁 8×8。
        /// 屋根：壁の面での上の面の高さ 118、出 porchRoofOut、勾配 0.29（16°）、厚み 5、幅 156。返り値：屋根の前の端の、上の面の高さ。
        /// </summary>
        public static float Porch(BuildingShell x, WallSide side, PixelMeshBuilder b)
        {
            var r = x.rules; var w = x.Wall(side); float L = w.length, m = L * 0.5f, D = r.porchDepth * Dot, fh = r.porchFloorH * Dot;
            float V(float d) => d * Dot;
            var front = PixelMeshBuilder.FaceFor(w.normal); var sides = PixelMeshBuilder.FaceFor(w.right) | PixelMeshBuilder.FaceFor(-w.right);
            WallKit.Box(b, WallKit.Belt, w.P(m - V(71), fh - V(3), 0f), w.P(m + V(71), fh, D), BoxFaces.Top | front | sides | BoxFaces.Bottom);   // 床（板）
            WallKit.Box(b, WallKit.Belt, w.P(m - V(69), 0f, 0f), w.P(m + V(69), fh - V(3), D - V(2)), front | sides);                           // 床の下の囲い
            WallKit.Box(b, WallKit.Belt, w.P(m - V(38), 0f, D), w.P(m + V(38), V(10), D + V(8)), BoxFaces.Top | front | sides);                 // 上の段
            WallKit.Box(b, WallKit.Belt, w.P(m - V(38), 0f, D + V(8)), w.P(m + V(38), V(5), D + V(15)), BoxFaces.Top | front | sides);          // 下の段
            float roofOut = r.porchRoofOut * Dot, y0 = V(118), pitch = 0.29f, t = V(5), half = V(78), yf = y0 - pitch * roofOut;
            float Top(float d) => y0 - pitch * d;
            float postOff = V(51), beamTop = Top(postOff + V(4)) - t;
            foreach (float sgn in new[] { -1f, 1f }) Post(b, w.P(m + sgn * V(64.5f), fh, postOff), V(4), beamTop - V(8) - fh, w);  // 柱
            WallKit.Box(b, WallKit.Wall, w.P(m - V(72), beamTop - V(8), postOff - V(4)), w.P(m + V(72), beamTop, postOff + V(4)), BoxFaces.All & ~BoxFaces.Top); // 梁
            // 片流れの屋根
            Vector3 P(float s, float d, float y) => w.P(s, y, d);
            Vector3 up = (Vector3.up + w.normal * pitch).normalized, down = -up;
            float slope = Mathf.Sqrt(1f + pitch * pitch);
            Vector2 RU(float s, float d) => new Vector2(s, (roofOut - d) * slope); // 屋根の板の絵：u は壁に沿って、v は前の端から上へ
            b.AddQuad(WallKit.Roof, P(m - half, roofOut, yf), P(m - half, 0f, y0), P(m + half, 0f, y0), P(m + half, roofOut, yf), RU(m - half, roofOut), RU(m - half, 0f), RU(m + half, 0f), RU(m + half, roofOut), up);
            b.AddQuad(WallKit.Trim, P(m - half, roofOut, yf - t), P(m - half, 0f, y0 - t), P(m + half, 0f, y0 - t), P(m + half, roofOut, yf - t), new Vector2(m - half, 0f), new Vector2(m - half, roofOut), new Vector2(m + half, roofOut), new Vector2(m + half, 0f), down);
            b.AddRect(WallKit.Trim, P(m - half, roofOut, yf - t), w.right * (2f * half), Vector3.up * t, new Vector2(m - half, yf - t), w.normal);   // 前の端
            foreach (float sgn in new[] { -1f, 1f })
            {
                float s = m + sgn * half; var n = w.right * sgn;
                b.AddQuad(WallKit.Trim, P(s, 0f, y0 - t), P(s, 0f, y0), P(s, roofOut, yf), P(s, roofOut, yf - t), new Vector2(0f, y0 - t), new Vector2(0f, y0), new Vector2(roofOut, yf), new Vector2(roofOut, yf - t), n);
            }
            return yf;
        }

        /// <summary>丸太の柱（8角。下の端 p、高さ h、apothem R）。上下の面は作らない（床と梁に付く）。</summary>
        static void Post(PixelMeshBuilder b, Vector3 p, float R, float h, BuildingShell.Face w)
        {
            float rv = R / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            Vector3 Dir(float deg) => w.normal * Mathf.Cos(deg * Mathf.Deg2Rad) + w.right * Mathf.Sin(deg * Mathf.Deg2Rad);
            for (int k = 0; k < 8; k++)
            {
                float a0 = 22.5f + 45f * k, a1 = a0 + 45f; Vector3 d0 = Dir(a0), d1 = Dir(a1), q0 = p + d0 * rv, q1 = p + d1 * rv;
                // 絵：丸太の絵を縦に（u＝高さ、v＝まわり）。1本1色に見えるよう、まわりは 8ドットの中
                Vector2 U(Vector3 q, float yy, float around) => new Vector2(yy, around);
                b.AddQuad(WallKit.Wall, q0, q0 + Vector3.up * h, q1 + Vector3.up * h, q1, U(q0, 0f, k * 1f * Dot), U(q0, h, k * 1f * Dot), U(q1, h, (k + 1) * 1f * Dot), U(q1, 0f, (k + 1) * 1f * Dot), d0, d0, d1, d1, Dir(a0 + 22.5f));
            }
        }
    }
}
