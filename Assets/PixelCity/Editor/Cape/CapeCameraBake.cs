using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PixelCity.Cape;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-27（指示：Phase 4 段1 その1e 3人称視点のカメラの直し）：岬の、カメラの表（CapeCameraMap）を、開いているシーンの形から計算する。メニュー3（歩く仕組みを足す）から呼ぶ。形・絵は、何も変えない。
    /// 1. 上から見た高さの地図（ます 0.05）：崖・歩ける面・建物・柵・木の幹と枝・立っている人。階段は、段ではなく、人が歩く坂の高さにする。木の葉は、下をくぐれるので、上と下の高さを、別に持つ。
    /// 2. 場所 × 向き × 人物の大きさ × 見下ろし（5°ごと）で、カメラから人物の 8点への線が、物に当たらないかを調べる。どの点にも当たらない（それより上の角度も、全部当たらない）、いちばん低い角度を書く。
    /// 3. カメラの真下（0.4 まで）に、人物の地面より Higher 以上高い物があって、そこから Clear 上までに、カメラが入るときも、見えない向きと同じに扱う（縁の柵や草花が、画面の手前をふさぐため）。
    /// 長さは、どれも、人の背丈＝1。
    /// </summary>
    public static class CapeCameraBake
    {
        public const string MapPath = CapeBuilder.Folder + "/Cape_CameraMap.bytes";
        const float Cell = 0.05f, X0 = -14f, Y0 = -9.6f, Place = 0.25f, PitchStep = 5f, Higher = 0.5f, Clear = 1.4f; const int NX = 546, NY = 352, MX = 110, MY = 71, Yaws = 36; const byte None = 255;
        /// <summary>人物の 8点（横、高さ）：頭の上・肩・腰・足。走るコマの、手足の広がりまで入れる（立ち姿の幅にすると、階段の柵や縁に、足の先が隠れるコマが残った）。</summary>
        static readonly Vector2[] Body = { new Vector2(0, 1f), new Vector2(-0.18f, 0.74f), new Vector2(0.18f, 0.74f), new Vector2(-0.3f, 0.42f), new Vector2(0.3f, 0.42f), new Vector2(-0.34f, 0.1f), new Vector2(0.34f, 0.1f), new Vector2(0, 0.05f) };

        static int Index(float x, float y) { int ix = Mathf.FloorToInt((x - X0) / Cell), iy = Mathf.FloorToInt((y - Y0) / Cell); return ix < 0 || iy < 0 || ix >= NX || iy >= NY ? -1 : iy * NX + ix; }
        static Vector2 At(int i) => new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell);

        /// <summary>w の数字（見下ろしの下と上、画角、大きさの下・始まり・上）で、表を作る。</summary>
        public static byte[] Bake(CapeWalkMap walk, CapeWalker w, out string log)
        {
            var sw = Stopwatch.StartNew(); var solid = Heights(walk, out var leafTop, out var leafLow); var near = Spread(solid, null, 2); var under = Spread(solid, leafTop, 8);
            var sizes = new[] { w.farPx, w.startPx, w.nearPx }; int pitches = Mathf.RoundToInt((w.liftPitch - w.pitch) / PitchStep) + 1; var need = new byte[sizes.Length][]; var hidden = new byte[sizes.Length][]; float Pitch(int i) => w.pitch + i * PitchStep;
            var places = Enumerable.Range(0, MX * MY).Where(i => walk.Dist(Spot(i)) >= 0.12f).ToArray();
            for (int s = 0; s < sizes.Length; s++)
            {
                var n = need[s] = Enumerable.Repeat(None, MX * MY * Yaws).ToArray(); var h = hidden[s] = new byte[n.Length]; var dist = Enumerable.Range(0, pitches).Select(i => Distance(sizes[s], Pitch(i), w.fieldOfView)).ToArray();
                Parallel.ForEach(places, i =>
                {
                    var q = Spot(i); float ground = walk.Height(q) / P.Person; var count = new int[pitches];
                    for (int k = 0; k < Yaws; k++)
                    {
                        float a = k * 360f / Yaws * Mathf.Deg2Rad; var back = new Vector2(-Mathf.Sin(a), -Mathf.Cos(a)); int free = pitches, least = 0;
                        for (int p = pitches - 1; p >= 0; p--)
                        {
                            float t = Pitch(p) * Mathf.Deg2Rad, y = ground + 0.6f + dist[p] * Mathf.Sin(t); var c = q + back * (dist[p] * Mathf.Cos(t)); int bad = 0; foreach (var b in Body) if (Hit(q + new Vector2(-back.y, back.x) * b.x, ground + b.y, c, y)) bad++;
                            int at = Index(c.x, c.y); if (at >= 0 && under[at] > ground + Higher && y < under[at] + Clear) bad = Mathf.Max(bad, Body.Length / 2);
                            count[p] = bad; if (bad == 0 && free == p + 1) free = p;
                        }
                        for (int p = 1; p < pitches; p++) if (count[p] < count[least]) least = p;
                        int o = i * Yaws + k; bool seen = free < pitches; n[o] = (byte)Mathf.RoundToInt(Pitch(seen ? free : least)); h[o] = (byte)(seen ? 0 : count[least]);
                    }
                });
                for (int pass = 0; pass < 2; pass++) Fill(n, h);
                for (int i = 0; i < n.Length; i++) if (n[i] == None) n[i] = (byte)Mathf.RoundToInt(w.pitch);
            }
            // 人物の点（x0, y0 の高さ）から、カメラ c（高さ y1）までの線が、物に当たるか
            bool Hit(Vector2 p, float y0, Vector2 c, float y1)
            {
                var d = c - p; float len = d.magnitude, up = (y1 - y0) / len; d /= len;
                for (float t = 0.12f; t < len; t += t < 1f ? 0.05f : t < 2.5f ? 0.1f : 0.2f) { int i = Index(p.x + d.x * t, p.y + d.y * t); if (i < 0) continue; float y = y0 + up * t; if ((t < 1f ? solid[i] : near[i]) > y + 0.02f || leafTop[i] > y && leafLow[i] < y) return true; }
                return false;
            }
            var all = places.SelectMany(i => Enumerable.Range(0, Yaws).Select(k => hidden[1][i * Yaws + k] > 0 ? 99 : (int)need[1][i * Yaws + k])).ToArray(); int never = places.Count(i => Enumerable.Range(0, Yaws).All(k => hidden[1][i * Yaws + k] > 0)); float Rate(Func<int, bool> f) => 100f * all.Count(f) / all.Length;
            log = $"カメラの表：場所 {places.Length} × 向き {Yaws}。{w.startPx:F0}画素のとき、全身が見える角度は、{w.pitch:F0}° {Rate(v => v <= w.pitch):F0}%、45° まで {Rate(v => v > w.pitch && v <= 45):F0}%、{w.liftPitch:F0}° まで {Rate(v => v > 45 && v < 99):F0}%、見えない向き {Rate(v => v == 99):F0}%。どの向きでも見えない場所 {never}（木の真下など）。{sw.Elapsed.TotalSeconds:F1}秒";
            return CapeCameraMap.Write(X0, Y0, Place, MX, MY, Yaws, sizes, need, hidden);
        }

        static Vector2 Spot(int i) => new Vector2(X0 + (i % MX + 0.5f) * Place, Y0 + (i / MX + 0.5f) * Place);

        /// <summary>人物の背丈が px 画素に写る距離（人の背丈＝1）。CapeWalker.DistanceFor と同じ式。</summary>
        static float Distance(float px, float pitch, float fov)
        {
            float f = 360f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), s = Mathf.Sin(pitch * Mathf.Deg2Rad), c = Mathf.Cos(pitch * Mathf.Deg2Rad), lo = 0.7f, hi = 90f;
            for (int i = 0; i < 40; i++) { float d = (lo + hi) * 0.5f; if ((0.4f * c / (d - 0.4f * s) + 0.6f * c / (d + 0.6f * s)) * f > px) lo = d; else hi = d; }
            return lo;
        }

        /// <summary>高さの地図。leafTop・leafLow は、木の葉のかたまりの、上と下（葉がない所は、0 と 99）。</summary>
        static float[] Heights(CapeWalkMap walk, out float[] leafTop, out float[] leafLow)
        {
            var h = new float[NX * NY]; float[] top = leafTop = new float[NX * NY], low = leafLow = Enumerable.Repeat(99f, NX * NY).ToArray();
            void Put(Vector3 w) { var q = CapeWalk.Q(w); int i = Index(q.x, q.y); if (i >= 0) h[i] = Mathf.Max(h[i], w.y / P.S); }
            void Disc(Vector2 c, float r, Action<int> put) { int n = Mathf.CeilToInt(r / Cell); for (int y = -n; y <= n; y++) for (int x = -n; x <= n; x++) { var d = new Vector2(x, y) * Cell; int i = d.magnitude > r ? -1 : Index(c.x + d.x, c.y + d.y); if (i >= 0) put(i); } }
            foreach (var mf in new[] { "崖", CapeBuilder.WalkRoot, "建物", "柵" }.SelectMany(CapeWalk.Under)) { var r = mf.GetComponent<MeshRenderer>(); if (r != null && r.enabled) foreach (var t in CapeWalk.Tris(mf)) CapeWalk.Points(t.a, t.b, t.c, 0.04f, Put); }
            for (int i = 0; i < h.Length; i++) { var q = At(i); if (walk.Dist(q) > 0.02f) { float y = walk.Height(q) / P.Person; if (Mathf.Abs(h[i] - y) < 0.2f) h[i] = y; } } // 階段の段 → 坂
            foreach (Transform t in GameObject.Find("木").transform)
            {
                // 草木の形（PlantMix）：種類 0（uv3.w）は幹と枝。ほかは、点に、広げる量（uv0 の zw）を足して、板になる。板の絵のふちは透けるので、横は 0.75倍、縦は 0.8倍に見積もる
                var m = t.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices.Select(t.TransformPoint).ToArray(); var uv = new List<Vector4>(); var kind = new List<Vector4>(); m.GetUVs(0, uv); m.GetUVs(3, kind); var tr = m.triangles;
                for (int i = 0; i < tr.Length; i += 3)
                {
                    int a = tr[i], b = tr[i + 1], c = tr[i + 2]; if (kind[a].w < 0.5f) { Put(v[a]); Put(v[b]); Put(v[c]); continue; }
                    float ya = v[a].y + uv[a].w, yb = v[b].y + uv[b].w, yc = v[c].y + uv[c].w, y0 = Mathf.Min(ya, Mathf.Min(yb, yc)), y1 = Mathf.Max(ya, Mathf.Max(yb, yc)), mid = (y0 + y1) * 0.5f, half = (y1 - y0) * 0.4f, wide = Mathf.Max(Mathf.Abs(uv[a].z), Mathf.Max(Mathf.Abs(uv[b].z), Mathf.Abs(uv[c].z))) * 0.75f;
                    Disc(CapeWalk.Q((v[a] + v[b] + v[c]) / 3f), wide / P.S, j => { top[j] = Mathf.Max(top[j], (mid + half) / P.S); low[j] = Mathf.Min(low[j], (mid - half) / P.S); });
                }
            }
            foreach (Transform t in GameObject.Find("人物").transform) { float y = t.position.y / P.S + 1f; Disc(CapeWalk.Q(t.position), 0.2f, j => h[j] = Mathf.Max(h[j], y)); }
            return h;
        }

        /// <summary>まわり n ますの中の、いちばん高い所。</summary>
        static float[] Spread(float[] h, float[] also, int n)
        {
            var o = new float[NX * NY]; Parallel.For(0, NY, y => { for (int x = 0; x < NX; x++) { float m = 0; for (int dy = -n; dy <= n; dy++) for (int dx = -n; dx <= n; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= NX || Y >= NY || dx * dx + dy * dy > n * n) continue; m = Mathf.Max(m, h[Y * NX + X]); if (also != null) m = Mathf.Max(m, also[Y * NX + X]); } o[y * NX + x] = m; } }); return o;
        }

        /// <summary>歩けないますを、となりの、いちばん見えやすい値で埋める（ふちで、間をつなぐときのため）。</summary>
        static void Fill(byte[] need, byte[] hidden)
        {
            byte[] n0 = (byte[])need.Clone(), h0 = (byte[])hidden.Clone();
            for (int y = 0; y < MY; y++) for (int x = 0; x < MX; x++) for (int k = 0; k < Yaws; k++)
            {
                int o = (y * MX + x) * Yaws + k; if (n0[o] != None) continue; int n = None, h = 99;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= MX || Y >= MY) continue; int j = (Y * MX + X) * Yaws + k; if (n0[j] != None && (h0[j] < h || h0[j] == h && n0[j] < n)) { n = n0[j]; h = h0[j]; } }
                if (n != None) { need[o] = (byte)n; hidden[o] = (byte)h; }
            }
        }
    }
}
