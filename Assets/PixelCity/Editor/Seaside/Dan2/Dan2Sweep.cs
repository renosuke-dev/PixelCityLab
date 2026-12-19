using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3c-1。`Docs/決まり_物の作り方.md` の3「C# に、①距離から絵の座標（UV）を返す関数、②断面を線に沿って押し出す関数、を持つ」）。
    /// ① UvAlong：面の上の実際の長さ（m）× 細かさ（ドット/m）から、絵の座標を返す。区画（アトラスの中の四角。画素）を渡すと、その区画の中の座標。区画なしなら、くり返す絵（Repeat）の座標。
    /// ② Sweep：断面（左右・上下の 2次元の点の並び。m）を、3次元の線（m）に沿って押し出す。折れ点は、2つの向きのまん中の面で切る（留め）。
    ///    区画の長さを超える所では、面を分けて、絵の座標を区画の始めに戻す（決まりの6「区画の継ぎ目で、面を分ける」）。
    /// どちらも、長さは m。Unity の座標（マス）へは、呼ぶ側で 1回だけ直す（toWorld）。
    /// </summary>
    public static class Dan2Sweep
    {
        /// <summary>アトラスの区画（左下の画素 x, y、幅 w、高さ h）と、絵の大きさ（画素）。</summary>
        public struct Chart { public float x, y, w, h, texW, texH; public Chart(float x, float y, float w, float h, float texW, float texH) { this.x = x; this.y = y; this.w = w; this.h = h; this.texW = texW; this.texH = texH; } }

        /// <summary>① 面の上の距離 u・v（m）と細かさ d（ドット/m）から、区画の中の絵の座標：((X + u·d)/W, (Y + v·d)/H)。</summary>
        public static Vector2 UvAlong(double u, double v, double dotsPerM, Chart c) => new Vector2((float)((c.x + u * dotsPerM) / c.texW), (float)((c.y + v * dotsPerM) / c.texH));
        /// <summary>① くり返す絵（区画なし）の座標：(u·d/W, v·d/H)。</summary>
        public static Vector2 UvRepeat(double u, double v, double dotsPerM, double texW, double texH) => new Vector2((float)(u * dotsPerM / texW), (float)(v * dotsPerM / texH));

        /// <summary>押し出した形を受け取る物（頂点・法線・絵の座標・三角形。材質ごとの三角形の番号は、呼ぶ側の key で分ける）。</summary>
        public interface ISink { void Tri(int key, Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc); }

        /// <summary>断面の 1辺の絵の決め方：辺ごとに、区画（なしなら null）と、どの key（材質）に入れるか。</summary>
        public sealed class EdgeStyle { public int key; public Chart? chart; public double dotsPerM = 32; public double repeatW = 128, repeatH = 128; }

        /// <summary>
        /// ② 断面 profile（m。x＝線の進む向きの右、y＝上）を、線 path（m。世界の座標）に沿って押し出す。closed：断面が閉じた輪か。capStart・capEnd：端をふたで閉じる（断面が凸のときだけ）。
        /// 断面の向き：線の向き t と、上の向き（世界の上）から、右 r＝normalize(t × 上) の逆…（右手の系で、進む向きの右）。上 u＝r × t。
        /// 辺の絵：style(辺の番号, 面の法線) が、区画と key を返す。u＝線に沿った長さ、v＝断面の辺に沿った長さ（辺の始まりから）。
        /// 区画の長さ（w/細かさ）を超える所では、線を分ける（輪を足す）。
        /// toWorld：m の点を、Unity の座標へ（1回だけ）。返り値：三角形の数。
        /// </summary>
        public static int Sweep(ISink sink, IList<Vector2> profile, bool closed, IList<Vector3> path, Func<int, Vector3, EdgeStyle> style, Func<Vector3, Vector3> toWorld, bool capStart = false, bool capEnd = false, EdgeStyle capStyle = null)
        {
            if (path.Count < 2 || profile.Count < 2) return 0;
            int tris = 0;
            // 区画の長さで、線を分ける（いちばん短い区画の長さ。区画なしの辺だけなら、分けない）
            double seg = double.MaxValue;
            for (int e = 0; e < (closed ? profile.Count : profile.Count - 1); e++) { var st = style(e, Vector3.up); if (st.chart.HasValue) seg = Math.Min(seg, st.chart.Value.w / st.dotsPerM); }
            var pts = new List<Vector3> { path[0] }; var su = new List<double> { 0 };
            double acc = 0;
            for (int i = 1; i < path.Count; i++)
            {
                double L = Vector3.Distance(path[i - 1], path[i]); if (L < 1e-9) continue;
                if (seg < double.MaxValue)
                {
                    // 区画の継ぎ目（acc が seg の倍数を越える所）で、点を足す
                    double next = Math.Floor(acc / seg + 1e-9) * seg + seg;
                    while (next < acc + L - 1e-6) { double t = (next - acc) / L; pts.Add(Vector3.Lerp(path[i - 1], path[i], (float)t)); su.Add(next); next += seg; }
                }
                acc += L; pts.Add(path[i]); su.Add(acc);
            }
            int n = pts.Count; var dirs = new Vector3[n - 1]; for (int i = 0; i < n - 1; i++) dirs[i] = (pts[i + 1] - pts[i]).normalized;
            Vector3 Right(Vector3 t) { var r = Vector3.Cross(Vector3.up, t); if (r.sqrMagnitude < 1e-10f) r = Vector3.right; return r.normalized; } // 進む向きの右（Unity の左手の系：北へ進むと東）
            // 断面の向き（面積の符号）：辺の外向き＝（辺の向きを、右回りの断面なら左へ、左回りなら右へ 90°）
            double area2 = 0; for (int k = 0; k < profile.Count; k++) { var p = profile[k]; var q = profile[(k + 1) % profile.Count]; area2 += p.x * q.y - q.x * p.y; }
            float orient = area2 >= 0 ? 1f : -1f; // 左回り（右・上の面で）なら 1
            // 輪：断面の点を、留めの面へ。輪 i の点 = 前の区間の断面（輪の位置で）を、前の区間の向きに沿って、まん中の面まで動かす
            var rings = new List<Vector3[]>(); var frames = new List<(Vector3 r, Vector3 u)>();
            for (int i = 0; i < n; i++)
            {
                var tIn = i == 0 ? dirs[0] : dirs[i - 1]; var tOut = i == n - 1 ? dirs[n - 2] : dirs[i];
                var r = Right(tIn); var u = Vector3.Cross(tIn, r).normalized; // 上（進む向き × 右）
                frames.Add((r, u));
                var mid = (tIn + tOut).normalized; if (mid.sqrMagnitude < 1e-8f) mid = tIn;
                var ring = new Vector3[profile.Count];
                for (int k = 0; k < profile.Count; k++)
                {
                    var off = r * profile[k].x + u * profile[k].y;
                    float lam = -Vector3.Dot(off, mid) / Vector3.Dot(tIn, mid);
                    ring[k] = pts[i] + off + tIn * lam;
                }
                rings.Add(ring);
            }
            int ne = closed ? profile.Count : profile.Count - 1;
            for (int i = 0; i < n - 1; i++)
            {
                var a = rings[i]; var b = rings[i + 1];
                double u0 = su[i], u1 = su[i + 1];
                double baseU = seg < double.MaxValue ? Math.Floor((u0 + 1e-7) / seg) * seg : 0; // 区画の始めに戻す
                double vAcc = 0;
                for (int e = 0; e < ne; e++)
                {
                    int k0 = e, k1 = (e + 1) % profile.Count;
                    var p00 = a[k0]; var p01 = a[k1]; var p10 = b[k0]; var p11 = b[k1];
                    // 外向き：断面の辺の 2次元の外向き（左回りの断面なら、辺の向きの右）を、区間の向きの右・上で 3次元へ
                    var ed = profile[k1] - profile[k0]; var n2 = new Vector2(ed.y, -ed.x) * orient; var fr = frames[i + 1];
                    var nrm = (fr.r * n2.x + fr.u * n2.y).normalized;
                    double ev = ed.magnitude;
                    var st = style(e, nrm);
                    Vector2 UV(double uu, double vv) => st.chart.HasValue ? UvAlong(uu, vv, st.dotsPerM, st.chart.Value) : UvRepeat(uu, vv + vAcc, st.dotsPerM, st.repeatW, st.repeatH);
                    double ua = st.chart.HasValue ? u0 - baseU : u0, ub = st.chart.HasValue ? u1 - baseU : u1;
                    double va = st.chart.HasValue ? 0 : 0, vb = st.chart.HasValue ? Math.Min(ev, st.chart.Value.h / st.dotsPerM) : ev;
                    var w00 = toWorld(p00); var w01 = toWorld(p01); var w10 = toWorld(p10); var w11 = toWorld(p11);
                    var wn = (toWorld(p00 + nrm) - w00).normalized; // 法線（受け取る側が、この向きに表を合わせる）
                    sink.Tri(st.key, w00, w10, w11, wn, UV(ua, va), UV(ub, va), UV(ub, vb)); tris++;
                    sink.Tri(st.key, w00, w11, w01, wn, UV(ua, va), UV(ub, vb), UV(ua, vb)); tris++;
                    if (!st.chart.HasValue) vAcc += ev;
                }
            }
            // ふた（凸な断面を、1点からの扇で）
            void Cap(Vector3[] ring, bool start)
            {
                if (capStyle == null) return;
                var c = Vector3.zero; foreach (var q in ring) c += q; c /= ring.Length;
                var t = start ? -dirs[0] : dirs[n - 2];
                for (int k = 0; k < ring.Length - (closed ? 0 : 1); k++)
                {
                    var p0 = ring[k]; var p1 = ring[(k + 1) % ring.Length];
                    var A = toWorld(c); var B = toWorld(start ? p1 : p0); var Cc = toWorld(start ? p0 : p1);
                    var nn = toWorld(c + t) - toWorld(c); nn = nn.normalized;
                    Vector2 UVc(Vector3 q) { var d = q - c; return capStyle.chart.HasValue ? UvAlong(Mathf.Abs(Vector3.Dot(d, Right(t))) + 0.01, Mathf.Abs(d.y) + 0.01, capStyle.dotsPerM, capStyle.chart.Value) : UvRepeat(Vector3.Dot(d, Right(t)), d.y, capStyle.dotsPerM, capStyle.repeatW, capStyle.repeatH); }
                    if (Vector3.Dot(Vector3.Cross(B - A, Cc - A), nn) < 0) { var tmp = B; B = Cc; Cc = tmp; }
                    sink.Tri(capStyle.key, A, B, Cc, nn, UVc(c), UVc(start ? p1 : p0), UVc(start ? p0 : p1)); tris++;
                }
            }
            if (capStart) Cap(rings[0], true);
            if (capEnd) Cap(rings[n - 1], false);
            return tris;
        }

        /// <summary>円の断面（半径 r、角の数 sides）。右回り（進む向きから見て）で、外向きの面になる並び。</summary>
        public static List<Vector2> Circle(float r, int sides)
        {
            var l = new List<Vector2>(); for (int k = 0; k < sides; k++) { float a = -2f * Mathf.PI * k / sides; l.Add(new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a))); }
            return l;
        }

        /// <summary>折れ線の角を、半径 rad の円弧で丸める（水平の面の中で。高さは、元の線の高さを、長さの比で）。</summary>
        public static List<Vector3> RoundCorners(IList<Vector3> pts, float rad, int stepsPer90 = 4)
        {
            var o = new List<Vector3> { pts[0] };
            for (int i = 1; i < pts.Count - 1; i++)
            {
                var p = pts[i]; var a = pts[i - 1] - p; var b = pts[i + 1] - p; var ah = new Vector3(a.x, 0, a.z); var bh = new Vector3(b.x, 0, b.z);
                float ang = Vector3.Angle(ah, bh); if (ang > 179f || ah.magnitude < rad * 2 || bh.magnitude < rad * 2) { o.Add(p); continue; }
                float d = rad / Mathf.Tan(ang * 0.5f * Mathf.Deg2Rad);
                var s = p + a.normalized * d; var e = p + b.normalized * d; int steps = Mathf.Max(2, Mathf.CeilToInt((180f - ang) / 90f * stepsPer90));
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps; var q = (1 - t) * (1 - t) * s + 2 * (1 - t) * t * p + t * t * e; // 2次の曲線（円弧に近い）
                    o.Add(q);
                }
            }
            o.Add(pts[pts.Count - 1]); return o;
        }
    }
}
