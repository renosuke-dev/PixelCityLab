using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊D（2026-12-08 Phase 2 光の反映と街角の作り込み）：交差点を、円で作るのをやめ、交わる道の車道の縁どうしを、そのままつなぐ形にする。
    /// - 入ってくる道（腕）を角度の順に並べ、となりの腕どうしで、左の腕の「左の縁」と右の腕の「右の縁」の交わる所を角にする。
    ///   角は、小さな丸み（半径 FilletR＝0.375マス＝1.5m）の円弧でつなぐ。2本の縁がほぼまっすぐ（165°以上）なら、丸みを付けずに直線でつなぐ（T字路の突き当たりの側など）。
    /// - 腕の帯（車道・縁石・歩道）は、角の丸みが終わる所から始める（cut）。交差点の中の車道は、縁の線（腕の切り口と角）で囲んだ形を、中心から扇に分けて埋める。
    /// - 角の縁石（側面と上面）と歩道は、角の線に沿って作る。歩道の外の端は、2本の歩道の外の線の交わる所（角）までの扇。直線の側は、同じ幅の帯。
    /// - 行き止まり（腕が1本）は、今までどおり、車が回れる円（円の歩道の輪）にする（道の途中に円は残らない）。
    /// </summary>
    public class ShapeJunction
    {
        public const float FilletR = 0.375f;
        public int node; public Vector2 c;
        public class Arm { public int k; public bool atA; public Vector2 d, n; public float h, sideL, sideR, cut; public bool walkL, walkR; public float ang; }
        public readonly List<Arm> arms = new List<Arm>();
        /// <summary>となりの腕（i → i+1）のあいだの角の線（車道の縁の点、外向き＝歩道の側の向き、腕に沿った長さ）と、歩道の外の角。</summary>
        public class Corner { public List<Vector2> pts = new List<Vector2>(); public List<Vector2> outN = new List<Vector2>(); public bool fillet; public Vector2 outer; public bool walk; public float wI, wJ; public int i, j; }
        public readonly List<Corner> corners = new List<Corner>();

        static Vector2 Left(Vector2 d) => new Vector2(-d.y, d.x);
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        /// <summary>直線 p + t·d と q + u·e の交わる t（平行なら NaN）。</summary>
        static float Meet(Vector2 p, Vector2 d, Vector2 q, Vector2 e) { float den = Cross(d, e); return Mathf.Abs(den) < 1e-6f ? float.NaN : Cross(q - p, e) / den; }

        public static ShapeJunction Make(TownShapeBuilder.Built B, int node)
        {
            var L = B.L; var J = new ShapeJunction { node = node, c = L.nodes[node].p };
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k];
                foreach (bool atA in new[] { true, false })
                {
                    if ((atA ? r.a : r.b) != node) continue;
                    var poly = B.polys[k];
                    var d = atA ? (poly.At(Mathf.Min(1.0f, poly.Length)) - J.c).normalized : (poly.At(Mathf.Max(0f, poly.Length - 1.0f)) - J.c).normalized;
                    // 腕の左右（交差点から外へ向かって）。a から出る腕は道の左右のまま、b から出る腕は逆
                    var arm = new Arm { k = k, atA = atA, d = d, n = Left(d), h = r.HalfLane, sideL = r.Side(atA), sideR = r.Side(!atA), walkL = atA ? r.walkL : r.walkR, walkR = atA ? r.walkR : r.walkL };
                    arm.ang = Mathf.Atan2(d.y, d.x); arm.cut = arm.h + 0.05f;
                    J.arms.Add(arm);
                }
            }
            J.arms.Sort((a, b) => a.ang.CompareTo(b.ang));
            int n = J.arms.Count;
            // 角ごとに、丸みの接する所を求め、腕の切り口（cut）を決める
            var tI = new float[n]; var tJ = new float[n];
            for (int i = 0; i < n; i++)
            {
                var A = J.arms[i]; var Bm = J.arms[(i + 1) % n];
                float phi = Mathf.Repeat((Bm.ang - A.ang) * Mathf.Rad2Deg, 360f);
                var corner = new Corner { i = i, j = (i + 1) % n, walk = A.walkL && Bm.walkR, wI = A.sideL - T.Curb, wJ = Bm.sideR - T.Curb };
                var pA = J.c + A.n * A.h; var pB = J.c - Bm.n * Bm.h;
                if (phi < 165f && phi > 1f)
                {
                    float ta = Meet(pA, A.d, pB, Bm.d), tb = Meet(pB, Bm.d, pA, A.d);
                    float half = phi * 0.5f * Mathf.Deg2Rad, td = FilletR / Mathf.Tan(half);
                    tI[i] = ta + td; tJ[i] = tb + td;
                    A.cut = Mathf.Max(A.cut, tI[i] + 0.02f); Bm.cut = Mathf.Max(Bm.cut, tJ[i] + 0.02f);
                    corner.fillet = true;
                }
                else { tI[i] = A.h; tJ[i] = Bm.h; corner.fillet = false; }
                J.corners.Add(corner);
            }
            // 角の線の点（腕 i の切り口 → 丸み → 腕 j の切り口）
            for (int i = 0; i < n; i++)
            {
                var A = J.arms[i]; var Bm = J.arms[(i + 1) % n]; var cr = J.corners[i];
                var pA = J.c + A.n * A.h; var pB = J.c - Bm.n * Bm.h;
                void Add(Vector2 p, Vector2 o) { if (cr.pts.Count > 0 && Vector2.Distance(cr.pts[cr.pts.Count - 1], p) < 1e-4f) return; cr.pts.Add(p); cr.outN.Add(o.normalized); }
                Add(pA + A.d * A.cut, A.n);
                if (cr.fillet)
                {
                    var Ti = pA + A.d * tI[i]; var Tj = pB + Bm.d * tJ[i];
                    Add(Ti, A.n);
                    var bis = (A.d + Bm.d).normalized; float half = Mathf.Repeat((Bm.ang - A.ang) * Mathf.Rad2Deg, 360f) * 0.5f * Mathf.Deg2Rad;
                    var corner = pA + A.d * (tI[i] - FilletR / Mathf.Tan(half));
                    var O = corner + bis * (FilletR / Mathf.Sin(half));
                    float a0 = Mathf.Atan2(Ti.y - O.y, Ti.x - O.x), a1 = Mathf.Atan2(Tj.y - O.y, Tj.x - O.x);
                    float da = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    const int seg = 6;
                    for (int q = 1; q < seg; q++) { float a = a0 + da * q / seg; var p = O + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * FilletR; Add(p, O - p); }
                    Add(Tj, -Bm.n);
                    // 歩道の外の角：2本の外の線の交わる所
                    var oA = J.c + A.n * (A.h + A.sideL); var oB = J.c - Bm.n * (Bm.h + Bm.sideR);
                    float to = Meet(oA, A.d, oB, Bm.d);
                    cr.outer = float.IsNaN(to) ? (oA + oB) * 0.5f : oA + A.d * to;
                }
                Add(pB + Bm.d * Bm.cut, -Bm.n);
            }
            return J;
        }

        /// <summary>交差点の中の車道の縁の点（中心のまわりの順）。</summary>
        public List<Vector2> Boundary()
        {
            var l = new List<Vector2>();
            for (int i = 0; i < arms.Count; i++)
            {
                var A = arms[i];
                l.Add(c - A.n * A.h + A.d * A.cut);
                l.AddRange(corners[i].pts);
            }
            return l;
        }

        /// <summary>腕 i の切り口の、道の長さの位置（道の a からの長さ）。</summary>
        public float CutS(TownShapeBuilder.Built B, Arm a) => a.atA ? a.cut : B.polys[a.k].Length - a.cut;

        /// <summary>地面のメッシュに、交差点の車道・縁石・歩道を足す。</summary>
        public void Draw(PixelMeshBuilder b, int road, int walk, int curb, float roadY, float walkY)
        {
            Vector3 P3(Vector2 p, float y) => new Vector3(p.x, y, p.y);
            // 車道：中心からの扇
            var bd = Boundary();
            for (int q = 0; q < bd.Count; q++)
            {
                var p0 = bd[q]; var p1 = bd[(q + 1) % bd.Count];
                if (Vector2.Distance(p0, p1) < 1e-4f) continue;
                b.AddTriangle(road, P3(c, roadY), P3(p0, roadY), P3(p1, roadY), c, p0, p1, Vector3.up);
            }
            foreach (var cr in corners)
            {
                float u = 0f;
                for (int q = 0; q + 1 < cr.pts.Count; q++)
                {
                    Vector2 a = cr.pts[q], bb = cr.pts[q + 1], na = cr.outN[q], nb = cr.outN[q + 1];
                    float len = Vector2.Distance(a, bb); if (len < 1e-4f) continue;
                    var fn = -P3((na + nb).normalized, 0f);
                    // 縁石の側面（車道を向く）と上面
                    b.AddQuad(curb, P3(a, roadY), P3(bb, roadY), P3(bb, walkY), P3(a, walkY), new Vector2(u, 0f), new Vector2(u + len, 0f), new Vector2(u + len, walkY - roadY), new Vector2(u, walkY - roadY), fn);
                    var ai = a + na * T.Curb; var bi = bb + nb * T.Curb;
                    b.AddQuad(curb, P3(a, walkY), P3(bb, walkY), P3(bi, walkY), P3(ai, walkY), new Vector2(u, 0f), new Vector2(u + len, 0f), new Vector2(u + len, T.Curb), new Vector2(u, T.Curb), Vector3.up);
                    // 歩道：丸みのある角は、外の角からの扇。直線の側は、帯
                    int mat = cr.walk ? walk : curb;
                    if (cr.fillet)
                        b.AddTriangle(mat, P3(cr.outer, walkY), P3(ai, walkY), P3(bi, walkY), cr.outer, ai, bi, Vector3.up);
                    else
                    {
                        float w0 = Mathf.Lerp(cr.wI, cr.wJ, q / (float)(cr.pts.Count - 1)), w1 = Mathf.Lerp(cr.wI, cr.wJ, (q + 1) / (float)(cr.pts.Count - 1));
                        var ao = ai + na * w0; var bo = bi + nb * w1;
                        b.AddQuad(mat, P3(ai, walkY), P3(bi, walkY), P3(bo, walkY), P3(ao, walkY), ai, bi, bo, ao, Vector3.up);
                    }
                    u += len;
                }
                if (cr.fillet)
                {
                    // 腕の歩道の帯の端と、扇のあいだのすき間（腕の切り口の外の三角形）
                    var A = arms[cr.i]; var Bm = arms[cr.j];
                    var aIn = cr.pts[0] + cr.outN[0] * T.Curb; var aOut = c + A.n * (A.h + A.sideL) + A.d * A.cut;
                    var bIn = cr.pts[cr.pts.Count - 1] + cr.outN[cr.outN.Count - 1] * T.Curb; var bOut = c - Bm.n * (Bm.h + Bm.sideR) + Bm.d * Bm.cut;
                    int mat = cr.walk ? walk : curb;
                    b.AddTriangle(mat, P3(cr.outer, walkY), P3(aOut, walkY), P3(aIn, walkY), cr.outer, aOut, aIn, Vector3.up);
                    b.AddTriangle(mat, P3(cr.outer, walkY), P3(bIn, walkY), P3(bOut, walkY), cr.outer, bIn, bOut, Vector3.up);
                }
            }
        }

        /// <summary>升目に、交差点の範囲（車道と角の歩道）を押す（芝生を切る所と、建物を置かない所）。</summary>
        public void Stamp(ShapeField f)
        {
            var poly = new List<Vector2>();
            for (int i = 0; i < arms.Count; i++)
            {
                var A = arms[i]; var cr = corners[i];
                poly.Add(c - A.n * (A.h + A.sideR) + A.d * A.cut);
                poly.Add(c + A.n * (A.h + A.sideL) + A.d * A.cut);
                if (cr.fillet) poly.Add(cr.outer);
            }
            float minx = poly.Min(p => p.x), maxx = poly.Max(p => p.x), minz = poly.Min(p => p.y), maxz = poly.Max(p => p.y);
            int i0 = Mathf.Max(0, Mathf.FloorToInt((minx - f.x0) / f.cell)), i1 = Mathf.Min(f.nx - 1, Mathf.CeilToInt((maxx - f.x0) / f.cell));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((minz - f.z0) / f.cell)), j1 = Mathf.Min(f.nz - 1, Mathf.CeilToInt((maxz - f.z0) / f.cell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var q = f.Center(i, j);
                    // 中心からの扇（多角形の中か）
                    bool inside = false;
                    for (int a = 0, b2 = poly.Count - 1; a < poly.Count; b2 = a++)
                        if ((poly[a].y > q.y) != (poly[b2].y > q.y) && q.x < (poly[b2].x - poly[a].x) * (q.y - poly[a].y) / (poly[b2].y - poly[a].y) + poly[a].x) inside = !inside;
                    if (!inside) continue;
                    int idx = j * f.nx + i; f.F[idx] = Mathf.Min(f.F[idx], -0.01f); f.G[idx] = Mathf.Min(f.G[idx], -0.01f);
                }
        }
    }
}
