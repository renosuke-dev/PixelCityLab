using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 車の丸めた形の部品（2026-12-08 重さの対策と作り込みの見本 塊C）。
    /// 「輪切り」（高さごとの、角を丸めた長方形）を下から順に重ね、となりの輪切りどうしを面でつなぐ（ロフト）。
    /// - 輪切りの角の丸み（上から見た四隅）は、corner 個に分けた円弧。輪切りを内側へ寄せると、上の縁が丸くなる。
    /// - 法線は頂点ごと（丸めた面が、なめらかな陰影になる）。
    /// - UV は面に沿った長さ（横は輪切りの周りに沿った長さ、縦は輪切りどうしの距離）。丸めた面でも、ドットが引き伸ばされない。
    /// </summary>
    public static class VehicleShapes
    {
        /// <summary>輪切り1枚。x は ±halfWidth、z は z0〜z1、上から見た四隅の丸みの半径 r。up は法線の上向きの成分（0＝真横、1＝真上）。</summary>
        public struct Slice
        {
            public float y, halfWidth, z0, z1, r, up;
            public Slice(float y, float halfWidth, float z0, float z1, float r, float up = 0f)
            { this.y = y; this.halfWidth = halfWidth; this.z0 = z0; this.z1 = z1; this.r = r; this.up = up; }

            /// <summary>まわりを d だけ内側へ寄せた輪切り（丸みの半径も d だけ小さくする）。</summary>
            public Slice Inset(float d, float y, float up) => new Slice(y, halfWidth - d, z0 + d, z1 - d, Mathf.Max(0f, r - d), up);
        }

        /// <summary>輪切りのまわりの点（上から見て左回り。前右の角から）と、外向きの水平の向き。</summary>
        public static void Outline(Slice s, int corner, List<Vector3> pts, List<Vector3> dirs)
        {
            pts.Clear(); dirs.Clear();
            float r = Mathf.Min(s.r, s.halfWidth, (s.z1 - s.z0) * 0.5f);
            var centers = new[]
            {
                new Vector2(s.halfWidth - r, s.z1 - r), new Vector2(-s.halfWidth + r, s.z1 - r),
                new Vector2(-s.halfWidth + r, s.z0 + r), new Vector2(s.halfWidth - r, s.z0 + r),
            };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= corner; i++)
                {
                    float a = (c + (float)i / corner) * Mathf.PI * 0.5f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var p = centers[c] + d * r;
                    pts.Add(new Vector3(p.x, s.y, p.y));
                    dirs.Add(new Vector3(d.x, 0f, d.y));
                }
        }

        /// <summary>
        /// 輪切りを重ねた殻。band(i) は、輪切り i と i＋1 のあいだの面のサブメッシュ（−1 なら作らない）。
        /// topSub・bottomSub が 0 以上なら、いちばん上・下を閉じる。crown は、いちばん上の真ん中を持ち上げる量（屋根のわずかな丸み）。
        /// </summary>
        public static void Loft(PixelMeshBuilder b, IList<Slice> slices, Func<int, int> band, int corner, int topSub = -1, int bottomSub = -1, float crown = 0f)
        {
            // 輪切りごとの点と、頂点の法線（となりの点と、上下の輪切りの点から求める。斜めの面・丸めた面でも形に合う）
            int ns = slices.Count;
            var P = new List<Vector3>[ns]; var D = new List<Vector3>[ns];
            for (int i = 0; i < ns; i++) { P[i] = new List<Vector3>(); D[i] = new List<Vector3>(); Outline(slices[i], corner, P[i], D[i]); }
            int np = P[0].Count;
            var N = new Vector3[ns, np];
            for (int i = 0; i < ns; i++)
                for (int j = 0; j < np; j++)
                {
                    var tangent = P[i][(j + 1) % np] - P[i][(j + np - 1) % np];
                    var profile = P[Mathf.Min(i + 1, ns - 1)][j] - P[Mathf.Max(i - 1, 0)][j];
                    var n = Vector3.Cross(profile, tangent);
                    N[i, j] = n.sqrMagnitude > 1e-14f && Vector3.Dot(n, D[i][j]) > -0.5f ? n.normalized : Normal(D[i][j], slices[i].up);
                }
            float v = slices[0].y;
            for (int i = 0; i + 1 < ns; i++)
            {
                Slice s0 = slices[i], s1 = slices[i + 1];
                var pa = P[i]; var pb = P[i + 1];
                float dv = Mathf.Sqrt((s1.y - s0.y) * (s1.y - s0.y) + (s0.halfWidth - s1.halfWidth) * (s0.halfWidth - s1.halfWidth));
                int sub = band(i);
                if (sub >= 0)
                {
                    float ua = 0f, ub = 0f;
                    for (int j = 0; j < np; j++)
                    {
                        int k = (j + 1) % np;
                        float la = Vector3.Distance(pa[j], pa[k]), lb = Vector3.Distance(pb[j], pb[k]);
                        Quad(b, sub, pa[j], pa[k], pb[k], pb[j],
                            new Vector2(ua, v), new Vector2(ua + la, v), new Vector2(ub + lb, v + dv), new Vector2(ub, v + dv), N[i, j], N[i, k], N[i + 1, k], N[i + 1, j]);
                        ua += la; ub += lb;
                    }
                }
                v += dv;
            }
            if (topSub >= 0) Cap(b, topSub, slices[slices.Count - 1], corner, true, crown);
            if (bottomSub >= 0) Cap(b, bottomSub, slices[0], corner, false, 0f);
        }

        static Vector3 Normal(Vector3 horizontal, float up) => (horizontal * Mathf.Sqrt(Mathf.Max(0f, 1f - up * up)) + Vector3.up * up).normalized;

        /// <summary>四角を2つの三角形で（頂点ごとの法線。小さすぎる三角形は作らない）。UV は面に沿った長さ（unit）。</summary>
        public static void Quad(PixelMeshBuilder b, int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3)
        {
            Tri(b, sub, p0, p1, p2, u0, u1, u2, n0, n1, n2);
            Tri(b, sub, p0, p2, p3, u0, u2, u3, n0, n2, n3);
        }

        static void Tri(PixelMeshBuilder b, int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector2 u0, Vector2 u1, Vector2 u2, Vector3 n0, Vector3 n1, Vector3 n2)
        {
            var face = Vector3.Cross(p1 - p0, p2 - p0);
            if (face.sqrMagnitude < 1e-14f) return;
            var avg = n0 + n1 + n2;
            if (Vector3.Dot(face, avg) < 0f) face = -face;
            b.AddTriangle(sub, p0, p1, p2, u0, u1, u2, n0, n1, n2, face.normalized);
        }

        /// <summary>上（または下）のふた。上は、真ん中を crown だけ持ち上げ、まわりから真ん中へ2段でつなぐ。UV は上から見た位置。</summary>
        static void Cap(PixelMeshBuilder b, int sub, Slice s, int corner, bool top, float crown)
        {
            var pts = new List<Vector3>(); var dirs = new List<Vector3>();
            Outline(s, corner, pts, dirs);
            var center = new Vector3(0f, s.y + crown, (s.z0 + s.z1) * 0.5f);
            Vector3 up = top ? Vector3.up : Vector3.down;
            Vector2 Uv(Vector3 p) => new Vector2(p.x, p.z);
            if (top && crown > 0f)
            {
                // かまぼこ形（横の向きにだけ丸い）：高さ y＋crown×(1−(x/半幅)²)。法線もこの式から（斜めの稜線が見えないように）
                float hx = Mathf.Max(1e-4f, s.halfWidth);
                Vector3 Lift(Vector3 p) { float u = p.x / hx; p.y = s.y + crown * (1f - u * u); return p; }
                Vector3 N(Vector3 p) => new Vector3(2f * crown * p.x / (hx * hx), 1f, 0f).normalized;
                var mid = new List<Vector3>(); var edge = new List<Vector3>();
                foreach (var p in pts) { edge.Add(Lift(p)); mid.Add(Lift(Vector3.Lerp(p, center, 0.5f))); }
                var c0 = Lift(center);
                for (int j = 0; j < pts.Count; j++)
                {
                    int k = (j + 1) % pts.Count;
                    Quad(b, sub, edge[j], edge[k], mid[k], mid[j], Uv(edge[j]), Uv(edge[k]), Uv(mid[k]), Uv(mid[j]), N(edge[j]), N(edge[k]), N(mid[k]), N(mid[j]));
                    Tri(b, sub, mid[j], mid[k], c0, Uv(mid[j]), Uv(mid[k]), Uv(c0), N(mid[j]), N(mid[k]), Vector3.up);
                }
                return;
            }
            for (int j = 0; j < pts.Count; j++)
            {
                int k = (j + 1) % pts.Count;
                Tri(b, sub, pts[j], pts[k], center, Uv(pts[j]), Uv(pts[k]), Uv(center), up, up, up);
            }
        }

        /// <summary>
        /// 上の縁を丸めた箱の輪切り：下の縁の面取り（bottomBevel）、まっすぐな壁、上の縁の丸み（半径 topRadius を steps 段）。
        /// 輪切り0（いちばん下）から上へ。ySplit を渡すと、その高さにも輪切りを入れる（そこで色を分ける）。
        /// </summary>
        public static List<Slice> RoundedBox(float y0, float y1, float halfWidth, float z0, float z1, float cornerRadius,
            float topRadius, int steps, float bottomBevel, float ySplit = float.NaN)
        {
            var list = new List<Slice>();
            var full = new Slice(y0, halfWidth, z0, z1, cornerRadius);
            if (bottomBevel > 0f) list.Add(full.Inset(bottomBevel, y0, -0.7f));
            list.Add(new Slice(y0 + bottomBevel, halfWidth, z0, z1, cornerRadius));
            if (!float.IsNaN(ySplit) && ySplit > y0 + bottomBevel && ySplit < y1 - topRadius) list.Add(new Slice(ySplit, halfWidth, z0, z1, cornerRadius));
            AddTopRounding(list, full, y1, topRadius, steps);
            return list;
        }

        /// <summary>
        /// 斜めの面（客室の前後や横が、高さで変わる形）の上の縁の丸み：高さ yStart から yStart＋radius まで、at(高さ) の形を四分円で内側へ寄せた輪切りを足す。
        /// 1枚目（寄せる量0）は at(yStart) そのもの。
        /// </summary>
        public static void AddTopRoundingSlanted(List<Slice> list, Func<float, Slice> at, float yStart, float radius, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                float a = (float)i / steps * Mathf.PI * 0.5f;
                float y = yStart + radius * Mathf.Sin(a);
                list.Add(at(y).Inset(radius * (1f - Mathf.Cos(a)), y, Mathf.Sin(a)));
            }
        }

        /// <summary>輪切り base の形のまま、高さ y1 − radius から y1 まで、四分円で内側へ寄せていく輪切りを足す。</summary>
        public static void AddTopRounding(List<Slice> list, Slice baseSlice, float y1, float radius, int steps)
        {
            if (radius <= 0f || steps <= 0) { list.Add(new Slice(y1, baseSlice.halfWidth, baseSlice.z0, baseSlice.z1, baseSlice.r)); return; }
            for (int i = 0; i <= steps; i++)
            {
                float a = (float)i / steps * Mathf.PI * 0.5f;
                float inset = radius * (1f - Mathf.Cos(a));
                float y = y1 - radius + radius * Mathf.Sin(a);
                list.Add(baseSlice.Inset(inset, y, Mathf.Sin(a)));
            }
        }
    }
}
