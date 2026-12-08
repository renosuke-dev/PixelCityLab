using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>街の形の候補の、形の計算（折れ線、向きのある長方形、距離の升目）。</summary>
    public class ShapePoly
    {
        public readonly List<Vector2> p; public readonly float[] s;
        public ShapePoly(List<Vector2> pts)
        {
            p = pts; s = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) s[i] = s[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
        }
        public float Length => s[s.Length - 1];
        int Seg(float d) { int i = 1; while (i < s.Length - 1 && s[i] < d) i++; return i; }
        public Vector2 At(float d) { d = Mathf.Clamp(d, 0f, Length); int i = Seg(d); float t = Mathf.InverseLerp(s[i - 1], s[i], d); return Vector2.Lerp(p[i - 1], p[i], t); }
        public Vector2 Dir(float d)
        {
            d = Mathf.Clamp(d, 0f, Length); int i = Seg(d);
            var a = (p[i] - p[i - 1]).normalized;
            // 頂点の近くでは、となりの線と平均して、帯の継ぎ目を合わせる
            if (Mathf.Abs(d - s[i]) < 1e-3f && i + 1 < p.Count) a = (a + (p[i + 1] - p[i]).normalized).normalized;
            else if (Mathf.Abs(d - s[i - 1]) < 1e-3f && i - 1 > 0) a = (a + (p[i - 1] - p[i - 2]).normalized).normalized;
            return a;
        }
        public static Vector2 Left(Vector2 dir) => new Vector2(-dir.y, dir.x);
        /// <summary>帯を作るときに区切る位置（from〜to の中の頂点と、両端）。</summary>
        public List<float> Stations(float from, float to)
        {
            var l = new List<float> { from };
            for (int i = 1; i < s.Length - 1; i++) if (s[i] > from + 0.02f && s[i] < to - 0.02f) l.Add(s[i]);
            l.Add(to);
            return l;
        }
    }

    /// <summary>向きのある長方形（上から見た建物の範囲）。</summary>
    public struct ShapeOBB
    {
        public Vector2 c, ax, az; public float hx, hz;
        public Vector2[] Corners() => new[] { c + ax * hx + az * hz, c - ax * hx + az * hz, c - ax * hx - az * hz, c + ax * hx - az * hz };
        public bool Contains(Vector2 q, float margin = 0f) { var d = q - c; return Mathf.Abs(Vector2.Dot(d, ax)) <= hx + margin && Mathf.Abs(Vector2.Dot(d, az)) <= hz + margin; }
        public bool Overlaps(ShapeOBB o, float margin)
        {
            foreach (var axis in new[] { ax, az, o.ax, o.az })
            {
                float r1 = hx * Mathf.Abs(Vector2.Dot(ax, axis)) + hz * Mathf.Abs(Vector2.Dot(az, axis));
                float r2 = o.hx * Mathf.Abs(Vector2.Dot(o.ax, axis)) + o.hz * Mathf.Abs(Vector2.Dot(o.az, axis));
                if (Mathf.Abs(Vector2.Dot(o.c - c, axis)) > r1 + r2 + margin) return false;
            }
            return true;
        }
        /// <summary>縁の上の点（間隔 step）と中心。</summary>
        public IEnumerable<Vector2> Samples(float step = 0.25f)
        {
            yield return c;
            var k = Corners();
            for (int e = 0; e < 4; e++)
            {
                var a = k[e]; var b = k[(e + 1) % 4]; int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / step));
                for (int i = 0; i < n; i++) yield return Vector2.Lerp(a, b, i / (float)n);
            }
        }
    }

    /// <summary>
    /// 道路からの余白の升目。F：歩道のまん中より外か（芝生を残すか）、G：道路の帯（車道＋歩道）と交差点の輪の外の距離（建物を置けるか）。
    /// </summary>
    public class ShapeField
    {
        public readonly float x0, z0, cell; public readonly int nx, nz; public readonly float[] F, G;
        public ShapeField(float x0, float z0, float x1, float z1, float cell)
        {
            this.x0 = x0; this.z0 = z0; this.cell = cell; nx = Mathf.CeilToInt((x1 - x0) / cell); nz = Mathf.CeilToInt((z1 - z0) / cell);
            F = new float[nx * nz]; G = new float[nx * nz];
            for (int i = 0; i < F.Length; i++) { F[i] = 999f; G[i] = 999f; }
        }
        public Vector2 Center(int i, int j) => new Vector2(x0 + (i + 0.5f) * cell, z0 + (j + 0.5f) * cell);
        public float GAt(Vector2 q) { int i = Mathf.FloorToInt((q.x - x0) / cell), j = Mathf.FloorToInt((q.y - z0) / cell); return i < 0 || j < 0 || i >= nx || j >= nz ? 999f : G[j * nx + i]; }

        public void StampRoad(ShapePoly poly, float halfLane, float sideL, float sideR)
        {
            float reach = halfLane + Mathf.Max(sideL, sideR) + 1f;
            for (int k = 1; k < poly.p.Count; k++)
            {
                Vector2 a = poly.p[k - 1], b = poly.p[k];
                int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach - x0) / cell)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach - x0) / cell));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach - z0) / cell)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach - z0) / cell));
                var ab = b - a; float len2 = Mathf.Max(ab.sqrMagnitude, 1e-8f);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        var q = Center(i, j);
                        float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / len2);
                        var d = q - (a + ab * t); float dist = d.magnitude;
                        bool left = ab.x * (q.y - a.y) - ab.y * (q.x - a.x) > 0f;
                        float side = left ? sideL : sideR;
                        float f = dist - (halfLane + TownLayoutBase.Curb + 0.5f * (side - TownLayoutBase.Curb));
                        float g = dist - (halfLane + side);
                        int idx = j * nx + i;
                        if (f < F[idx]) F[idx] = f;
                        if (g < G[idx]) G[idx] = g;
                    }
            }
        }

        public void StampDisc(Vector2 c, float rGrass, float rBuild)
        {
            float reach = Mathf.Max(rGrass, rBuild) + 1f;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((c.x - reach - x0) / cell)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((c.x + reach - x0) / cell));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((c.y - reach - z0) / cell)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((c.y + reach - z0) / cell));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float dist = Vector2.Distance(Center(i, j), c); int idx = j * nx + i;
                    F[idx] = Mathf.Min(F[idx], dist - rGrass); G[idx] = Mathf.Min(G[idx], dist - rBuild);
                }
        }
    }
}
