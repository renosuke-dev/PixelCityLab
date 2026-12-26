using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：崖。段の形（多角形）の辺に沿って、縦の岩の柱を並べる。柱は、高さ 40〜60ドットの岩のかたまりを積んだ物。
    /// - かたまり1つ＝正面と、左右の斜めの面。3つの面をひと続きに開いた幅が、絵（cape_rock）の1枚の幅と同じ。だから、絵の割れ目が、形の割れ目と重なる。
    /// - 出っぱり：柱ごと・かたまりごとに変える。下のかたまりは、上より引っこまない（かぶさる形は作らない）。6本に1本ほど、細い、引っこんだ柱（縦の割れ目）。
    /// - うしろに、段の形のままの、まっすぐな壁（暗い岩の絵）を必ず立てる。柱と柱の間から見えても、穴にならない。
    /// 材質の番号：0＝岩の絵、1＝芝（いちばん上のかたまりの上の面）、2＝垂れる草。
    /// </summary>
    public sealed class CapeCliff
    {
        const float D = CapePlan.D; static readonly int[] WS = { 24, 30, 36, 42, 48 }, HS = { 40, 50, 60 }; const float AW = 1024f, AH = 704f;
        public readonly PixelMeshBuilder b = new PixelMeshBuilder(3); readonly System.Random rng; public int columns, blocks; public readonly List<float> blockW = new List<float>(), blockH = new List<float>();
        /// <summary>草や花を置ける、岩の段（場所、外の向き、奥行き〔ドット〕）。</summary>
        public readonly List<(Vector3 p, Vector3 n, float depth)> ledges = new List<(Vector3, Vector3, float)>();
        public CapeCliff(int seed, Vector2 grassUv) { rng = new System.Random(seed); b.SetUvScale(1, grassUv); }
        float Rnd(float a, float c) => a + (float)rng.NextDouble() * (c - a);

        /// <summary>絵の中の場所（左上から px）→ UV。</summary>
        static Vector2 Uv(float x, float y) => new Vector2(x / AW, 1f - y / AH);
        static Vector2 Cell(int k) => new Vector2(k % 20 * 50 + 1, k / 20 * 66 + 1);

        /// <summary>多角形の辺に、岩の柱を並べる。bottom：柱の前の点から、下の端の高さ（ドット）。null なら、そこには置かない。</summary>
        public void Around(Vector2[] poly, float top, Func<Vector2, float?> bottom, HashSet<int> skip, float bigness, float batter, Dictionary<int, float> limit)
        {
            int n = poly.Length; float sign = CapePlan.Area(poly) > 0 ? 1f : -1f; const float Unit = CapePlan.Person; float seed = Rnd(0, 50), uGrass = 0f, run = 0f; int row = 0; float rowLeft = 0f;
            void Column(Vector2 at, Vector2 t, Vector2 outN, int wi, float extra, float max)
            {
                float? yb = bottom(at + outN * 0.2f); if (yb == null) return; columns++; float tilt = Rnd(-11f, 11f) * Mathf.Deg2Rad; (outN, t) = (outN * Mathf.Cos(tilt) + t * Mathf.Sin(tilt), t * Mathf.Cos(tilt) - outN * Mathf.Sin(tilt));
                float big = Mathf.PerlinNoise(run / 4.2f + seed, 3.3f) * bigness, own = Rnd(0f, 13f) + extra, y = top - 0.25f, last = -99f; bool first = true; int chunk = rng.Next(12);
                while (y > yb.Value)
                {
                    int hi = rng.Next(3); float h = Mathf.Min(HS[hi], y - yb.Value) /* 下の端で切る */, want = 6f + big + own + batter * (top - y) + Rnd(-3f, 3f) + (Rnd(0, 1) < 0.28f ? Rnd(4f, 9f) : 0f), d = Mathf.Max(want, last); if (first) d = 6f + big + own; d = Mathf.Min(d, max);
                    Block(CapePlan.W(at), CapePlan.Dir(t), CapePlan.Dir(outN), y, h, wi, hi, d, chunk, first, first ? row : -1, ref uGrass); if (!first && d - last > 6f) ledges.Add((CapePlan.W(at, y) + CapePlan.Dir(outN) * ((last + d) * 0.5f * D), CapePlan.Dir(outN), d - last));
                    last = d; y -= h; first = false; chunk = (chunk + 1 + rng.Next(11)) % 12; blocks++;
                }
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], c = poly[(i + 1) % n], t = (c - a).normalized, o = new Vector2(t.y, -t.x) * sign; float len = (c - a).magnitude * Unit; if (skip.Contains(i)) { run += len / Unit; continue; }
                Wall(a, c, top - 0.5f, -6f, o); float s = 0f; bool crack = false;
                while (s < len) { crack = !crack && Rnd(0, 1) < 0.17f; int wi = crack ? 0 : rng.Next(1, 5); float w = WS[wi] - 4f; if (rowLeft <= 0f) { row = new[] { 0, 2, 1, 0, 2, 3 }[rng.Next(6)]; rowLeft = Rnd(70f, 160f); } rowLeft -= w; float mid = Mathf.Min(s + w * 0.5f, skip.Contains((i + 1) % n) ? len - WS[wi] * 0.5f - 1f : len - 8f); /* 階段の上り口のとなりでは、辺の端から出さない */ run += w / Unit; Column(a + t * (mid / Unit), t, o, wi, crack ? -10f : 0f, limit.TryGetValue(i, out float mx) ? mx : 99f); s += w; }
                // 出っぱった角：2つの辺の間の向きに、もう1本
                int j = (i + 1) % n; if (skip.Contains(j)) continue; Vector2 t2 = (poly[(j + 1) % n] - c).normalized, o2 = new Vector2(t2.y, -t2.x) * sign; float turn = (t.x * t2.y - t.y * t2.x) * sign; if (turn > 0.25f) { var on = (o + o2).normalized; Column(c, new Vector2(-on.y, on.x) * sign, on, 3, 3f, Mathf.Min(limit.TryGetValue(i, out float ma) ? ma : 99f, limit.TryGetValue(j, out float mb) ? mb : 99f)); }
            }
        }

        /// <summary>階段と踊り場の下の、平らな石垣の前に並べる岩。at：線の上の点（ドット）→ 割り付けの場所、top：そこの上の端の高さ。上の端は、段の面より 3ドット低い。</summary>
        public void Under(Func<float, Vector2> at, float len, Vector2 t, Vector2 outN, Func<float, float> top, float bottom, float max)
        {
            float s = 0f, none = 0f; while (s < len - 6f)
            {
                int wi = rng.Next(5); float w = Mathf.Min(WS[wi] - 4f, len - s), y = Mathf.Min(top(s + 1f), top(s + w - 1f)) - 3f, last = -99f; int chunk = rng.Next(12); if (y - bottom >= 12f) { columns++; float own = Rnd(1f, 6f); while (y > bottom) { int hi = rng.Next(3); float d = Mathf.Min(max, Mathf.Max(last, own + 0.05f * (top(s + 1f) - y) + Rnd(0f, 4f))); Block(CapePlan.W(at(s + w * 0.5f)), CapePlan.Dir(t), CapePlan.Dir(outN), y, Mathf.Min(HS[hi], y - bottom), wi, hi, d, chunk, false, y - bottom < 45f ? -2 : -1, ref none); if (d - last > 5f && last > 0f) ledges.Add((CapePlan.W(at(s + w * 0.5f), y) + CapePlan.Dir(outN) * ((last + d) * 0.5f * D), CapePlan.Dir(outN), d - last)); last = d; y -= HS[hi]; chunk = (chunk + 1 + rng.Next(11)) % 12; blocks++; } }
                s += w;
            }
        }

        /// <summary>岩のかたまり1つ。p0：段の縁の点、t：縁に沿った向き、n：外の向き、yTop・h・d：上の端、高さ、出っぱり（ドット）。</summary>
        void Block(Vector3 p0, Vector3 t, Vector3 n, float yTop, float h, int wi, int hi, float d, int chunk, bool grass, int fringe, ref float ug)
        {
            float b1 = Rnd(3f, 9f), c1 = Rnd(3f, 8f), b2 = Rnd(3f, 9f), c2 = Rnd(3f, 8f), l1 = Mathf.Sqrt(b1 * b1 + c1 * c1), l2 = Mathf.Sqrt(b2 * b2 + c2 * c2), fr = WS[wi] - l1 - l2; if (fr < 6f) { float k = (WS[wi] - 6f) / (l1 + l2); b1 *= k; c1 *= k; b2 *= k; c2 *= k; l1 *= k; l2 *= k; fr = 6f; }
            float w = c1 + fr + c2, x0 = -w * 0.5f, x1 = w * 0.5f, back = -26f, slant = Rnd(-2.5f, 2.5f), taper = Rnd(1f, 3.5f); blockW.Add(w); blockH.Add(h);
            Vector3 P(float x, float o, float y) => new Vector3(p0.x, 0, p0.z) + t * (x * D) + n * (o * D) + Vector3.up * (y * D);
            // 下の輪郭と、上の輪郭（前へ taper だけ引っこむ）
            Vector2[] lo = { new Vector2(x0, back), new Vector2(x0, d - b1), new Vector2(x0 + c1, d + slant), new Vector2(x1 - c2, d - slant), new Vector2(x1, d - b2), new Vector2(x1, back) }; var up = lo.Select((q, i) => i == 0 || i == 5 ? q : new Vector2(q.x, q.y - taper)).ToArray(); float yBot = yTop - h;
            var cell = Cell(chunk * 15 + wi + 5 * hi); float[] u = { 0, l1, l1 + fr, WS[wi] };
            for (int i = 0; i < 3; i++) { Vector3 A = P(lo[i + 1].x, lo[i + 1].y, yBot), B = P(up[i + 1].x, up[i + 1].y, yTop), C = P(up[i + 2].x, up[i + 2].y, yTop), E = P(lo[i + 2].x, lo[i + 2].y, yBot); var hint = n + t * (i - 1); b.AddQuadFacing(0, A, B, C, E, Uv(cell.x + u[i], cell.y + h), Uv(cell.x + u[i], cell.y), Uv(cell.x + u[i + 1], cell.y), Uv(cell.x + u[i + 1], cell.y + h), hint); }
            // 横の面（となりの柱より出ている所だけ見える。暗い岩の絵）
            int sp = rng.Next(8); foreach (int k in new[] { 0, 4 }) { Vector2 a = lo[k == 0 ? 1 : 4], a2 = up[k == 0 ? 1 : 4]; float dep = Mathf.Min(47f, a.y - back); float ux = sp * 50 + 1; b.AddQuadFacing(0, P(a.x, back, yBot), P(a.x, back, yTop), P(a2.x, a2.y, yTop), P(a.x, a.y, yBot), Uv(ux + dep, 601 + h), Uv(ux + dep, 601), Uv(ux, 601), Uv(ux, 601 + h), k == 0 ? -t : t); }
            // 上の面
            var top = new List<Vector2> { up[1], up[2], up[3], up[4] }; float bo = Mathf.Max(back, d - 31f); top.Add(new Vector2(x1, bo)); top.Add(new Vector2(x0, bo)); int lp = rng.Next(16); float lx = lp * 50 + 1;
            for (int i = 1; i + 1 < top.Count; i++) { var q = new[] { top[0], top[i], top[i + 1] }; var w3 = q.Select(v => P(v.x, v.y, yTop)).ToArray(); if (grass) b.AddTriangle(1, w3[0], w3[1], w3[2], new Vector2(w3[0].x, w3[0].z), new Vector2(w3[1].x, w3[1].z), new Vector2(w3[2].x, w3[2].z), Vector3.up); else b.AddTriangle(0, w3[0], w3[1], w3[2], Uv(lx + q[0].x - x0, 665 + d + 3 - q[0].y), Uv(lx + q[1].x - x0, 665 + d + 3 - q[1].y), Uv(lx + q[2].x - x0, 665 + d + 3 - q[2].y), Vector3.up); }
            // 出っぱりが大きいとき、上の面のうしろから、段の縁のうしろの壁まで（すき間をふさぐ）
            if (bo > -2f) { float ux = lp % 8 * 50 + 1, dep = Mathf.Min(56f, bo + 4f); var q = new[] { P(x0, bo, yTop), P(x0, -4f, yTop), P(x1, -4f, yTop), P(x1, bo, yTop) }; if (grass) b.AddQuadFacing(1, q[0], q[1], q[2], q[3], new Vector2(q[0].x, q[0].z), new Vector2(q[1].x, q[1].z), new Vector2(q[2].x, q[2].z), new Vector2(q[3].x, q[3].z), Vector3.up); else b.AddQuadFacing(0, q[0], q[1], q[2], q[3], Uv(ux, 601 + dep), Uv(ux, 601), Uv(ux + Mathf.Min(47f, w), 601), Uv(ux + Mathf.Min(47f, w), 601 + dep), Vector3.up); }
            // 上の縁から垂れる草。岩の段にも、ときどき
            int fw = fringe >= 0 ? fringe : fringe == -1 && Rnd(0, 1) < 0.17f && h >= 30f ? rng.Next(4) : -1; /* −2＝垂らさない（床の近く） */ if (fw < 0) return; float drop = fringe >= 0 ? 32f : 26f, ft = drop / h;
            // 上の段の縁では、横の面（縦の割れ目の中）にも垂らす
            if (fringe >= 0) foreach (int k in new[] { 1, 4 }) { float ff = up[k].y, fb = Mathf.Max(-2f, ff - 30f), l = ff - fb, v0 = 1f - fw * 0.25f, v1 = v0 - drop / 128f, sx = up[k].x + (k == 1 ? -0.9f : 0.9f); if (l < 2f) continue; var sn = ((k == 1 ? -t : t) + Vector3.up).normalized; b.AddQuad(2, P(sx, fb, yTop + 0.4f - drop), P(sx, fb, yTop + 0.4f), P(sx, ff, yTop + 0.4f), P(sx, ff, yTop + 0.4f - drop), new Vector2(ug / 128f, v1), new Vector2(ug / 128f, v0), new Vector2((ug + l) / 128f, v0), new Vector2((ug + l) / 128f, v1), sn, sn, sn, sn, k == 1 ? -t : t); }
            for (int i = 1; i < 4; i++)
            {
                Vector3 T0 = P(up[i].x, up[i].y, yTop), T1 = P(up[i + 1].x, up[i + 1].y, yTop), B0 = Vector3.Lerp(T0, P(lo[i].x, lo[i].y, yBot), ft), B1 = Vector3.Lerp(T1, P(lo[i + 1].x, lo[i + 1].y, yBot), ft); var fn = Vector3.Cross(T1 - T0, B0 - T0).normalized; if (Vector3.Dot(fn, n) < 0) fn = -fn; var off = fn * (0.9f * D) + Vector3.up * (0.4f * D); float l = (T1 - T0).magnitude / D, v0 = 1f - fw * 0.25f, v1 = v0 - drop / 128f; var nn = (fn + Vector3.up).normalized;
                b.AddQuad(2, B0 + off, T0 + off, T1 + off, B1 + off, new Vector2(ug / 128f, v1), new Vector2(ug / 128f, v0), new Vector2((ug + l) / 128f, v0), new Vector2((ug + l) / 128f, v1), nn, nn, nn, nn, fn); ug += l;
            }
        }

        /// <summary>柱のうしろの、まっすぐな壁（暗い岩の絵を、46×58ドットごとに貼る）。</summary>
        public void Wall(Vector2 a, Vector2 c, float top, float bot, Vector2 o)
        {
            float len = (c - a).magnitude * CapePlan.Person; int nx = Mathf.Max(1, Mathf.CeilToInt(len / 46f)), ny = Mathf.Max(1, Mathf.CeilToInt((top - bot) / 58f)); var hint = CapePlan.Dir(o);
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { Vector2 p = Vector2.Lerp(a, c, i / (float)nx), q = Vector2.Lerp(a, c, (i + 1f) / nx); float y0 = Mathf.Lerp(bot, top, j / (float)ny), y1 = Mathf.Lerp(bot, top, (j + 1f) / ny), ux = rng.Next(8) * 50 + 1; b.AddQuadFacing(0, CapePlan.W(p, y0), CapePlan.W(p, y1), CapePlan.W(q, y1), CapePlan.W(q, y0), Uv(ux, 601 + y1 - y0), Uv(ux, 601), Uv(ux + len / nx, 601), Uv(ux + len / nx, 601 + y1 - y0), hint); }
        }
    }
}
