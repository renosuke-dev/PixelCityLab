using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-24（指示：Phase 2 森の入口を作り直す。1 山道の形）：登山口の駐車場から森へ入る山道。町の計画の線 P10（駐車場→分かれ道）・P11（分かれ道→森の小屋）・P13（見晴らし台へ。始めの 10m だけ）の形。
    /// - 線：計画の点（SeasidePlan の Paths）を元にする。★寄せた所：始めの 6.8m は、縁に直角のまっすぐな階段（x＝70.85）。小屋の手前は、玄関の前の平らな所へ回す。
    /// - 地面：山道にかかる 0.5マスの升を、地形（SeasideGround.TerrainChunk）から抜き、0.0625マス（25cm）の細かい格子で、切り込んだ形に作り直す（変えない点は、元の三角形の上の高さ＝縁に段なし）。
    ///   道の面は、横に平ら。山側は 42°の土の法面（0.9）、谷側は 31°（0.6）の盛り。
    /// - 土の絵：同じ細かい格子の点のまま、少し上に重ねる（地面との間に、形のすき間・埋まりが出ない）。
    /// - 階段：丸太の段鼻と、土の踏み面。片側に丸太の手すり。形は Blender（Pipeline/blender/forest_entry）。
    /// </summary>
    public static class SeasideTrail
    {
        public const float U = 0.25f;                                          // 1m
        public const float StairX = 70.85f, EdgeZ = 103.045f;                  // 階段の中心の線・舗装の北の縁
        public const float S0 = 0.70f, Rise = 0.178f, Tread = 0.36f; public const int Steps = 17; public const float Half = 1.15f; // m。forest_entry.py と同じ
        public static float StairTop => S0 + (Steps - 1) * Tread;              // 最後の段鼻まで（m）
        public const float FadeLen = 10f, PlatR = 1.75f, Grid = 0.0625f, Cell = 0.5f;
        public const string GroundName = "山道の地面（切り込み）", DirtName = "山道の土（重ねた絵）", StairName = "山道の階段（土の踏み面）", KitName = "山道の丸太・手すり・石・根", FernName = "山道の縁のシダと草", RootName = "山道（森の入口。2026-12-24）", SignName = "道しるべ（森の入口）";
        const float LiftDots = 0.0015f; static readonly float[] Lift = { 0.0025f, 0.003f, 0.0035f }; const float LiftPatch = 0.004f;
        public static readonly Vector2 Door = new Vector2(80.563f, 112.749f);  // 森の小屋の玄関のデッキの前の縁（決まった作りの扉の中心の x）
        public static readonly Vector2 YardC = new Vector2(80.56f, 112.32f);   // 小屋の前の平らな所の中心

        /// <summary>1本の道：点（マス。10cm おき）、始めからの長さ（m）、道の面の高さ（マス）、絵の始まり。</summary>
        public sealed class Route { public string id; public List<Vector2> p = new List<Vector2>(); public float[] s, h; public float off; public float Len => s[s.Length - 1]; public int kind; }
        static List<Route> routes; static float platY; static HashSet<(int, int)> cells; static readonly Dictionary<(int, int), float> tv = new Dictionary<(int, int), float>();
        public static List<Route> Routes { get { Prepare(); return routes; } }
        public static Vector2 Fork { get { Prepare(); return routes[0].p[routes[0].p.Count - 1]; } }
        public static float PlatY { get { Prepare(); return platY; } }
        /// <summary>駐車場の舗装の面（マス）。</summary>
        public static float LotY { get { var s = SeasidePlan.L.SiteOf("S11"); return SeasidePlan.UY(SeasidePlan.E.PadAt(s.pos.X, s.pos.Z).level) + SeasideRoads.RoadY; } }
        public static void Reset() { routes = null; cells = null; tv.Clear(); }

        /// <summary>道の半分の幅（m）。絵（make_trail_textures.py の half）と同じ式。</summary>
        public static float HalfW(float m) => 0.93f + 0.10f * Mathf.Sin(2 * Mathf.PI * m / 16f + 0.6f) + 0.06f * Mathf.Sin(2 * Mathf.PI * 3 * m / 16f + 2.0f);
        static float HalfAt(Route r, float s) { float h = HalfW(s + r.off); if (r.kind == 2) h *= 1f - Mathf.Pow(Mathf.Clamp01((s * 32f - 90f) / 225f), 1.3f) * 1.25f; return Mathf.Max(0f, h); }

        // ---- 元の地形（0.5マスの格子の三角形の上の高さ）----
        static float TV(int i, int j) { if (!tv.TryGetValue((i, j), out var y)) tv[(i, j)] = y = SeasideGround.TerrainY(i * Cell, j * Cell); return y; }
        /// <summary>元の地形の面の高さ（区画の形と同じ三角形の上）。</summary>
        public static float T(float x, float z)
        {
            float gx = x / Cell, gz = z / Cell; int i = Mathf.FloorToInt(gx + 1e-5f), j = Mathf.FloorToInt(gz + 1e-5f); float fx = Mathf.Clamp01(gx - i), fz = Mathf.Clamp01(gz - j); float a = TV(i, j), c = TV(i + 1, j + 1);
            if (fz >= fx) { float b = TV(i, j + 1); return a + fz * (b - a) + fx * (c - b); } else { float e = TV(i + 1, j); return a + fx * (e - a) + fz * (c - e); }
        }

        static List<Vector2> Plan(string id) => SeasidePlan.L.Paths.First(p => p.id == id).pts.Select(SeasidePlan.V).ToList();
        static List<Vector2> Smooth(List<Vector2> k)
        {
            var fine = new List<Vector2>(); for (int i = 0; i + 1 < k.Count; i++) { Vector2 p0 = i > 0 ? k[i - 1] : 2 * k[0] - k[1], p1 = k[i], p2 = k[i + 1], p3 = i + 2 < k.Count ? k[i + 2] : 2 * k[i + 1] - k[i]; for (int q = 0; q < 24; q++) { float t = q / 24f; fine.Add(0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t)); } }
            fine.Add(k[k.Count - 1]); var res = new List<Vector2> { fine[0] }; float left = 0.1f * U; for (int i = 1; i < fine.Count; i++) { var a = fine[i - 1]; var b = fine[i]; float L = (b - a).magnitude, at = 0; int guard = 0; while (L - at >= left && guard++ < 1000) { at += left; res.Add(Vector2.Lerp(a, b, at / L)); left = 0.1f * U; } left -= L - at; }
            return res; // 終わりの点は、いちばん近い 10cm に
        }
        static Route Make(string id, int kind, List<Vector2> knots, float off) { var r = new Route { id = id, kind = kind, p = Smooth(knots), off = off }; r.s = new float[r.p.Count]; for (int i = 1; i < r.p.Count; i++) r.s[i] = r.s[i - 1] + (r.p[i] - r.p[i - 1]).magnitude / U; r.h = new float[r.p.Count]; return r; }

        public static void Prepare()
        {
            if (routes != null) return; if (SeasideGround.RF == null) SeasideGround.BuildField(); tv.Clear();
            var p10 = Plan("P10"); var p11 = Plan("P11"); var p13 = Plan("P13"); var J = p10[p10.Count - 1];
            float zt = EdgeZ + StairTop * U; // 階段の上
            var k10 = new List<Vector2> { new Vector2(StairX, EdgeZ), new Vector2(StairX, EdgeZ + 0.55f), new Vector2(StairX, EdgeZ + 1.10f), new Vector2(StairX, zt + 0.03f), new Vector2(70.80f, 104.88f), new Vector2(70.66f, 105.05f), new Vector2(70.42f, 105.21f) }; k10.AddRange(p10.Where(q => q.y > 105.3f));
            var k11 = new List<Vector2> { J }; k11.AddRange(p11.Where(q => (q - J).magnitude > 0.3f && q.x < 77.0f)); k11.AddRange(new[] { new Vector2(77.45f, 111.93f), new Vector2(78.20f, 112.13f), new Vector2(79.00f, 112.25f), new Vector2(79.80f, 112.31f), YardC });
            var k13 = new List<Vector2> { J }; k13.AddRange(p13.Where(q => (q - J).magnitude > 0.3f).Take(5));
            var r10 = Make("P10", 0, k10, 0f); var r11 = Make("P11", 1, k11, 5.3f); var r13 = Make("P13", 2, k13, 0f); int cut = Array.FindIndex(r13.s, s => s > FadeLen); if (cut > 0) { r13.p = r13.p.Take(cut).ToList(); r13.s = r13.s.Take(cut).ToArray(); r13.h = new float[cut]; }
            // 縦断：線の下の地面を 2m のならしでなめらかに（−5cm）。踊り場・小屋の台・階段の上で、決めた高さに合わせる
            float[] Raw(Route r) { int n = r.p.Count; var t = r.p.Select(q => T(q.x, q.y) - 0.05f * U).ToArray(); var o = new float[n]; for (int i = 0; i < n; i++) { float w = 0, a = 0; for (int k = Mathf.Max(0, i - 60); k <= Mathf.Min(n - 1, i + 60); k++) { float g = Mathf.Exp(-0.5f * Mathf.Pow((k - i) / 20f, 2)); w += g; a += g * t[k]; } o[i] = a / w; } return o; }
            platY = T(J.x, J.y) - 0.15f * U; /* ★坂の終わりの傾きを 25% より小さくするため、踊り場は地面を 15cm 切り込む */ float y0 = LotY, topY = y0 + (Steps * Rise) * U - Lift[0], yard = T(YardC.x, YardC.y);
            void Anchor(Route r, float[] raw, float s, float y, float flat, float ramp) { int at = Array.FindIndex(r.s, q => q >= s - 1e-3f); if (at < 0) at = r.s.Length - 1; float d0 = y - raw[at]; var src = (float[])raw.Clone(); for (int i = 0; i < raw.Length; i++) { float e = Mathf.Abs(r.s[i] - s); if (e <= flat) { raw[i] = y; continue; } float w = 1f - Mathf.SmoothStep(0f, 1f, (e - flat) / ramp); int k = Mathf.Clamp(at + (r.s[i] > s ? 1 : -1) * Mathf.RoundToInt(flat * 10f), 0, raw.Length - 1); raw[i] = src[i] + (y - src[k]) * w; } _ = d0; }
            { var a = Raw(r10); Anchor(r10, a, r10.Len, platY, PlatR, 8f); int k0 = Array.FindIndex(r10.s, s => s >= StairTop); float dd = topY - a[Mathf.Min(k0 + 4, a.Length - 1)]; for (int i = k0; i < a.Length; i++) { float w = 1f - Mathf.SmoothStep(0f, 1f, (r10.s[i] - StairTop - 0.4f) / 4f); a[i] = r10.s[i] < StairTop + 0.4f ? topY : a[i] + dd * w; } for (int i = 0; i < k0; i++) a[i] = StairLine(r10.s[i], y0) - 0.06f * U; r10.h = a; }
            { var a = Raw(r11); Anchor(r11, a, 0f, platY, PlatR, 4f); Anchor(r11, a, r11.Len, yard, 2.4f, 5f); r11.h = a; }
            { var a = Raw(r13); Anchor(r13, a, 0f, platY, PlatR, 4f); for (int i = 0; i < a.Length; i++) { float w = Mathf.SmoothStep(0f, 1f, (r13.s[i] - 7f) / 3f); a[i] = Mathf.Lerp(a[i], T(r13.p[i].x, r13.p[i].y), w); } r13.h = a; }
            routes = new List<Route> { r10, r11, r13 };
        }
        /// <summary>段の内の角をつないだ線の高さ（マス）。</summary>
        static float StairLine(float s, float y0) => y0 + Mathf.Max(0f, (s - S0) / Tread * Rise) * U;

        /// <summary>道に沿う長さ s（m。始まりの前・終わりの後ろへも伸びる）と、横の離れ d（m。右が正）。</summary>
        public static (float s, float d) Project(Route r, Vector2 q)
        {
            int bi = 0; float bd = 1e9f; for (int i = 0; i < r.p.Count; i++) { float d2 = (r.p[i] - q).sqrMagnitude; if (d2 < bd) { bd = d2; bi = i; } }
            float bs = 0, bo = 0, best = 1e9f; for (int i = Mathf.Max(0, bi - 1); i <= Mathf.Min(r.p.Count - 2, bi); i++)
            {
                var a = r.p[i]; var ab = r.p[i + 1] - a; float L = ab.magnitude; ab /= L; float t = Vector2.Dot(q - a, ab); if (i > 0) t = Mathf.Max(0, t); if (i < r.p.Count - 2) t = Mathf.Min(L, t);
                float dist = (q - (a + ab * t)).magnitude; if (dist < best) { best = dist; bs = r.s[i] + t / U; bo = (Vector2.Dot(q - a, new Vector2(ab.y, -ab.x)) >= 0 ? 1 : -1) * dist / U; }
            }
            return (bs, bo);
        }
        static float Along(Route r, float s) { s = Mathf.Clamp(s, 0, r.Len); int i = Mathf.Clamp(Mathf.FloorToInt(s * 10f), 0, r.s.Length - 2); while (i > 0 && r.s[i] > s) i--; while (i < r.s.Length - 2 && r.s[i + 1] < s) i++; return Mathf.Lerp(r.h[i], r.h[i + 1], (s - r.s[i]) / Mathf.Max(1e-5f, r.s[i + 1] - r.s[i])); }
        public static Vector2 At(Route r, float s, float d, out Vector2 dir) { int i = Mathf.Clamp(Mathf.RoundToInt(s * 10f), 0, r.p.Count - 1); var a = r.p[Mathf.Max(0, i - 3)]; var b = r.p[Mathf.Min(r.p.Count - 1, i + 3)]; dir = (b - a).normalized; return r.p[i] + new Vector2(dir.y, -dir.x) * d * U; }

        /// <summary>切り込んだ地面の高さ（マス）。</summary>
        public static float H(float x, float z)
        {
            Prepare(); float t = T(x, z); var q = new Vector2(x, z); if (z < EdgeZ - 0.3f) return t; float hi = 1e9f, lo = -1e9f; float y0 = LotY;
            foreach (var r in routes)
            {
                if (z < EdgeZ + 0.02f && r.kind != 0) continue; var (s, d) = Project(r, q); if (Mathf.Abs(d) > 4f || s < -0.3f || s > r.Len + 2.5f) continue; if (r.kind != 0 && s < 0 || r.kind == 0 && s > r.Len) continue; if (r.kind == 2 && s > r.Len) continue;
                float ad = Mathf.Abs(d), b = Along(r, s);
                if (r.kind == 0 && s < StairTop + 0.25f)
                {
                    float line = StairLine(s, y0); if (s < S0) { float e0 = Mathf.Max(0, ad - Half); hi = Mathf.Min(hi, y0 - 0.06f * U + 0.9f * e0 * U); if (e0 <= 0 && z >= EdgeZ) lo = Mathf.Max(lo, y0 - 0.08f * U); continue; }
                    b = s <= StairTop ? line - 0.06f * U : Mathf.Lerp(StairLine(StairTop, y0) - 0.06f * U, r.h[Array.FindIndex(r.s, v => v >= StairTop + 0.25f)], (s - StairTop) / 0.25f); float e = Mathf.Max(0, ad - Half), sh = line + (Rise + 0.02f) * U; if (s > StairTop) sh = Mathf.Min(sh, y0 + (Steps * Rise + 0.02f) * U);
                    lo = Mathf.Max(lo, e < 0.2f ? Mathf.Lerp(b, sh, e / 0.2f) : e < 0.45f ? sh : sh - 0.6f * (e - 0.45f) * U); hi = Mathf.Min(hi, b + 0.9f * e * U); continue;
                }
                float hw = HalfAt(r, s) + 0.20f; if (r.kind == 0) hw = Mathf.Lerp(Half, hw, (s - StairTop - 0.25f) / 0.6f); if (r.kind == 2) hw *= Mathf.Clamp01((FadeLen - s) / 1.5f); float ee = Mathf.Max(0, ad - hw); if (s > r.Len) ee = Mathf.Max(ee, (s - r.Len) - 1.6f);
                hi = Mathf.Min(hi, b + 0.9f * ee * U); lo = Mathf.Max(lo, b - 0.6f * ee * U);
            }
            { float e = Mathf.Max(0, (q - routes[0].p[routes[0].p.Count - 1]).magnitude / U - PlatR); if (e < 6f) { hi = Mathf.Min(hi, platY + 0.9f * e * U); lo = Mathf.Max(lo, platY - 0.6f * e * U); } }
            float h = Mathf.Max(lo, Mathf.Min(hi, t)); return Mathf.Abs(h - t) < 2e-4f ? t : h;
        }
        /// <summary>道の面の高さ（道の上なら土の絵の面・階段の踏み面、道の外なら地面）。人物の目線・道しるべを置くため。</summary>
        public static float Y(float x, float z)
        {
            Prepare(); var (s, d) = Project(routes[0], new Vector2(x, z)); if (s >= -0.05f && s < StairTop + 0.36f && Mathf.Abs(d) <= Half + 0.1f) return LotY + (s < S0 ? 0 : Mathf.Min(Steps, Mathf.FloorToInt((s - S0) / Tread + 1e-3f) + 1)) * Rise * U;
            var q = new Vector2(x, z); foreach (var r in routes) { var (a, b) = Project(r, q); if (a >= -0.1f && a <= r.Len + 0.1f && Mathf.Abs(b) < HalfAt(r, a)) return H(x, z) + Lift[r.kind]; } return InCell(x, z) ? H(x, z) : T(x, z);
        }
        /// <summary>いちばん近い道の、縁からの離れ（m。負＝道の中）。</summary>
        public static float EdgeDist(Vector2 q) { Prepare(); float b = 99; foreach (var r in routes) { var (s, d) = Project(r, q); float o = s < 0 ? -s : s > r.Len ? s - r.Len : 0; s = Mathf.Clamp(s, 0, r.Len); b = Mathf.Min(b, Mathf.Sqrt(d * d + o * o) - (r.kind == 0 && s < StairTop ? Half : HalfAt(r, s))); } return Mathf.Min(b, (q - Fork).magnitude / U - PlatR + 0.15f); }

        // ---- 地形から抜く升 ----
        static void EnsureCells()
        {
            Prepare(); if (cells != null) return; cells = new HashSet<(int, int)>(); var seen = new HashSet<(int, int)>(); const int n = 8;
            foreach (var r in routes) for (int k = 0; k < r.p.Count; k += 4) { int ci = Mathf.FloorToInt(r.p[k].x / Cell), cj = Mathf.FloorToInt(r.p[k].y / Cell); for (int i = ci - 2; i <= ci + 2; i++) for (int j = cj - 2; j <= cj + 2; j++) seen.Add((i, j)); }
            foreach (var (i, j) in seen) { bool on = false; for (int a = 0; a <= n && !on; a++) for (int b = 0; b <= n && !on; b++) { float x = i * Cell + a * Grid, z = j * Cell + b * Grid; if (Mathf.Abs(H(x, z) - T(x, z)) > 1e-4f) on = true; else if (a > 0 && b > 0 && a < n && b < n && z > EdgeZ + 0.03f && Opaque(new Vector2(x, z))) on = true; } if (on) cells.Add((i, j)); }
        }
        static bool Opaque(Vector2 q) { foreach (var r in routes) { var (s, d) = Project(r, q); if (s >= 0 && s <= r.Len && Mathf.Abs(d) < 1.45f && !(r.kind == 0 && s < StairTop)) return true; } return (q - Fork).magnitude < 1.8f * U || (q - YardC).magnitude < 1.8f * U; }
        /// <summary>地形の升（中心）を、山道の地面が受け持つか。</summary>
        public static bool InCell(float mx, float mz) { if (!SeasideCompact.On || mx < 60 || mx > 84 || mz < 102 || mz > 116) return false; EnsureCells(); return cells.Contains((Mathf.FloorToInt(mx / Cell), Mathf.FloorToInt(mz / Cell))); }

        // ================= 作る =================
        static Material Cut(string tex, bool repeat)
        {
            string p = $"{PixelAssetUtil.TextureFolder}/SeaTown/{tex}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p); var wu = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; if (ti.wrapModeU != wu || ti.wrapModeV != TextureWrapMode.Clamp) { ti.wrapModeU = wu; ti.wrapModeV = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            return PixelAssetUtil.EnsureCutoutMaterial("M_" + tex, $"SeaTown/{tex}.png", 0.05f);
        }
        static Material Dirt => PixelAssetUtil.EnsureLitMaterial("M_sea_trail_dirt", "SeaTown/sea_trail_dirt.png");
        static Vector3 Nrm(float x, float z) { const float e = 0.03f; return new Vector3(H(x - e, z) - H(x + e, z), 2 * e, H(x, z - e) - H(x, z + e)).normalized; }

        /// <summary>混ぜる網点の濃さ（SeasideGround.TerrainChunk と同じ決まり）。</summary>
        static int Dens(float share, float mx, float mz) { share = Mathf.Clamp01(share + 0.16f * (SeasideGround.Noise(mx * 0.7f, mz * 0.7f) - 0.5f)); return share < 0.1f ? 0 : share < 0.2f ? 12 : share < 0.29f ? 25 : share < 0.39f ? 37 : 50; }
        /// <summary>切り込んだ地面と、土の絵。</summary>
        public static string BuildGround(Transform parent, string folder)
        {
            Reset(); EnsureCells(); var mb = new SeasideGround.MB(); var ov = new SeasideGround.MB(); int n = 0, cutCells = 0; var soil = SeaTownBuilder.Mat(Cls.ForestSoil); var strip = Cut("sea_trail_strip", true); var fade = Cut("sea_trail_fade", false); var patch = Cut("sea_trail_patch", false);
            float[] y = new float[81]; Vector3[] nv = new Vector3[81]; bool[] ch = new bool[81]; const int G = 8;
            void Normals(SeasideGround.MB m, params Vector3[] q) { int c = m.n.Count; for (int k = 0; k < 4; k++) m.n[c - 4 + k] = q[k]; }
            foreach (var (ci, cj) in cells.OrderBy(c => c.Item2).ThenBy(c => c.Item1))
            {
                float x0 = ci * Cell, z0 = cj * Cell, mx = x0 + Cell / 2, mz = z0 + Cell / 2; var a0 = new Vector3(x0, TV(ci, cj), z0); var b0 = new Vector3(x0, TV(ci, cj + 1), z0 + Cell); var c0 = new Vector3(x0 + Cell, TV(ci + 1, cj + 1), z0 + Cell); var flat = Vector3.Cross(b0 - a0, c0 - a0).normalized; if (flat.y < 0) flat = -flat;
                for (int i = 0; i <= G; i++) for (int j = 0; j <= G; j++) { float x = x0 + i * Grid, z = z0 + j * Grid; int k = i * 9 + j; y[k] = H(x, z); ch[k] = Mathf.Abs(y[k] - T(x, z)) > 1e-4f; nv[k] = ch[k] ? Nrm(x, z) : flat; }
                var (ca, cb, share) = SeaTownBuilder.TopTwo(SeasideGround.Weights(mx, mz)); int dens = Dens(share, mx, mz); var ma = SeaTownBuilder.Mat(ca);
                for (int i = 0; i < G; i++) for (int j = 0; j < G; j++)
                    {
                        Vector3 P(int a, int b, float up) => new Vector3(x0 + a * Grid, y[a * 9 + b] + up, z0 + b * Grid); int k0 = i * 9 + j, k1 = k0 + 1, k2 = k0 + 10, k3 = k0 + 9; var up4 = new[] { nv[k0], nv[k1], nv[k2], nv[k3] };
                        float cx = x0 + (i + 0.5f) * Grid, cz = z0 + (j + 0.5f) * Grid; float t4 = Mathf.Max(Mathf.Abs(y[k0] - T(x0 + i * Grid, z0 + j * Grid)), Mathf.Abs(y[k2] - T(x0 + (i + 1) * Grid, z0 + (j + 1) * Grid))); bool cut = t4 > 0.10f * U; if (cut) cutCells++;
                        mb.Quad(cut ? soil : ma, P(i, j, 0), P(i, j + 1, 0), P(i + 1, j + 1, 0), P(i + 1, j, 0), Vector3.up); Normals(mb, up4); n++;
                        if (dens > 0 && !cut) { mb.Quad(SeaTownBuilder.Mat(cb, dens), P(i, j, LiftDots), P(i, j + 1, LiftDots), P(i + 1, j + 1, LiftDots), P(i + 1, j, LiftDots), Vector3.up); Normals(mb, up4); }
                        var cq = new Vector2(cx, cz);
                        foreach (var r in routes)
                        {
                            var (s, d) = Project(r, cq); if (s < (r.kind == 0 ? StairTop + 0.12f : 0f) || s > r.Len || Mathf.Abs(d) > 1.55f) continue; var uv = new Vector2[4]; int w = 0; bool bad = false;
                            foreach (var (a, b) in new[] { (i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j) }) { var (ss, dd) = Project(r, new Vector2(x0 + a * Grid, z0 + b * Grid)); if (Mathf.Abs(ss - s) > 0.6f) bad = true; uv[w++] = new Vector2((ss + (r.kind == 2 ? 0 : r.off)) * U, dd * U + 0.5f); }
                            if (bad) continue; float l = Lift[r.kind]; ov.Quad(r.kind == 2 ? fade : strip, P(i, j, l), P(i, j + 1, l), P(i + 1, j + 1, l), P(i + 1, j, l), Vector3.up, uv); Normals(ov, up4);
                        }
                        foreach (var c in new[] { Fork, YardC }) if (Mathf.Abs(cx - c.x) < 0.47f && Mathf.Abs(cz - c.y) < 0.47f) { Vector2 V(int a, int b) => new Vector2(x0 + a * Grid - c.x + 0.5f, z0 + b * Grid - c.y + 0.5f); ov.Quad(patch, P(i, j, LiftPatch), P(i, j + 1, LiftPatch), P(i + 1, j + 1, LiftPatch), P(i + 1, j, LiftPatch), Vector3.up, new[] { V(i, j), V(i, j + 1), V(i + 1, j + 1), V(i + 1, j) }); Normals(ov, up4); }
                    }
            }
            mb.Save(parent, GroundName, $"{folder}/TrailGround_Mesh.asset"); ov.Save(parent, DirtName, $"{folder}/TrailDirt_Mesh.asset", false); string st = BuildStair(parent, folder);
            return $"山道の地面：抜いた升 {cells.Count}（0.5マス）、細かい格子 {n}（土の法面 {cutCells}）、三角形 {mb.Tris}＋土の絵 {ov.Tris}、{st}";
        }
        /// <summary>土の踏み面と、丸太の外の土の蹴込み。</summary>
        static string BuildStair(Transform parent, string folder)
        {
            var mb = new SeasideGround.MB(); var m = Dirt; float y0 = LotY; const float w = 1.36f; float X(float d) => StairX + d * U; float Z(float s) => EdgeZ + s * U;
            void Tr(float s0, float s1, float y, float hw) { for (int k = 0; k < 2; k++) { float a = k == 0 ? -hw : 0, b = k == 0 ? 0 : hw; mb.Quad(m, new Vector3(X(a), y, Z(s0)), new Vector3(X(a), y, Z(s1)), new Vector3(X(b), y, Z(s1)), new Vector3(X(b), y, Z(s0)), Vector3.up); } }
            Tr(0f, S0 + 0.02f, y0, Half + 0.02f);
            for (int i = 0; i < Steps; i++) { float s = S0 + i * Tread, y = y0 + (i + 1) * Rise * U; Tr(s + 0.004f, i == Steps - 1 ? StairTop + 0.36f : s + Tread + 0.02f, y - 0.0004f, w); float zf = Z(s + 0.012f); mb.Quad(m, new Vector3(X(-w), y - Rise * U - 0.004f, zf), new Vector3(X(-w), y - 0.0004f, zf), new Vector3(X(w), y - 0.0004f, zf), new Vector3(X(w), y - Rise * U - 0.004f, zf), Vector3.back, new[] { new Vector2(-w * U, 0), new Vector2(-w * U, Rise * U), new Vector2(w * U, Rise * U), new Vector2(w * U, 0) }); }
            mb.Save(parent, StairName, $"{folder}/TrailStair_Mesh.asset"); return $"階段 {Steps}段（蹴上げ {Rise:F3}m・踏み面 {Tread:F2}m・上まで {Steps * Rise:F2}m）、三角形 {mb.Tris}";
        }

        // ================= 丸太・手すり・石・根・シダ =================
        const string Dir = DetailTrial.ModelDir + "/ForestEntry"; public static Mesh P(string n) => DetailTrial.ProtoAt($"{Dir}/{n}.obj");
        public static Material Kit => DetailTrial.Mat("M_PBT_ForestEntry", DetailTrial.Load("M_Sea2_EastGate2Kit"), DetailTrial.AtlasTex("ForestEntry_Atlas"));
        static Quaternion Face(Vector2 dir) => Quaternion.LookRotation(new Vector3(dir.y, 0, -dir.x)); // 原型の +x（手前・下る側）を道の後ろへ、+z を道の右へ
        /// <summary>水切りの丸太を置く所（道の番号・始めからの m）：階段でない所の、傾き 10% 以上の坂に、5m より離して。</summary>
        public static List<(int r, float s)> Bars()
        {
            Prepare(); var l = new List<(int, float)>(); foreach (var r in routes) { float last = -99; for (int i = 10; i < r.s.Length - 25; i++) { if (r.kind == 0 && r.s[i] < StairTop + 1.5f || r.kind == 0 && r.s[i] > r.Len - 2.2f || r.kind == 1 && (r.s[i] < 2.2f || r.s[i] > r.Len - 3f)) continue; float g = (r.h[Mathf.Min(r.h.Length - 1, i + 5)] - r.h[i - 5]) / U / (r.s[Mathf.Min(r.s.Length - 1, i + 5)] - r.s[i - 5]); if (g > 0.10f && r.s[i] - last > 5f) { l.Add((r.kind, r.s[i])); last = r.s[i]; } } } return l;
        }
        static Transform Root(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root).transform;
        public static string PlaceProps(UnityEngine.SceneManagement.Scene scene)
        {
            Prepare(); var town = Root(scene); var old = town.Find(RootName); if (old != null) Object.DestroyImmediate(old.gameObject); var root = DetailTrial.Child(town, RootName).transform; var ci = new List<CombineInstance>(); var rng = new System.Random(20261224); float R() => (float)rng.NextDouble(); int stones = 0, roots = 0;
            void Add(string n, Vector3 p, Quaternion q, float sc = 1f) => ci.Add(new CombineInstance { mesh = P(n), transform = Matrix4x4.TRS(p, q, Vector3.one * sc) });
            float y0 = LotY; var up = Face(Vector2.up); for (int i = 0; i < Steps; i++) Add("TrailStep" + "ABCACB"[i % 6], new Vector3(StairX, y0 + (i + 1) * Rise * U, EdgeZ + (S0 + i * Tread) * U), up); Add("TrailRail", new Vector3(StairX, y0, EdgeZ), up);
            var bars = Bars(); foreach (var (ri, s) in bars) { var q = At(routes[ri], s, 0, out var d); d = (Vector2)(Quaternion.Euler(0, 0, 25f) * d); Add("TrailBar", new Vector3(q.x, H(q.x, q.y) + Lift[ri], q.y), Face(d)); }
            var trees = Trunks(scene);
            foreach (var r in routes)
            {
                float end = r.kind == 1 ? r.Len - 1.6f : r.kind == 2 ? 6.5f : r.Len - 2f; for (int side = -1; side <= 1; side += 2)
                    for (float s = r.kind == 0 ? StairTop + 0.8f + R() : 2.2f + R(); s < end; s += 1.6f + 2.6f * R())
                    {
                        int k = rng.Next(10); float hw = HalfAt(r, s); int count = k < 4 ? 2 : 1; if (k >= 8) // 根
                        { var q = At(r, s, side * (hw + 0.62f), out var d); if (bars.Any(b => b.r == r.kind && Mathf.Abs(b.s - s) < 1.2f) || (q - Fork).magnitude < 0.6f) continue; var dir = d * side; float yy = H(q.x, q.y); if (yy > Along(r, s) + 0.40f * U) continue; Add("TrailRoot" + (1 + rng.Next(3)), new Vector3(q.x, Along(r, s) + 0.004f, q.y), Quaternion.LookRotation(new Vector3(-d.y * side, 0, d.x * side))); roots++; _ = dir; continue; }
                        for (int c = 0; c < count; c++) { float o = hw + 0.10f + 0.22f * R() + c * 0.24f, ss = s + c * 0.30f; var q = At(r, ss, side * o, out _); if (trees.Any(t => (t - q).magnitude < 0.12f) || q.y < EdgeZ + 0.1f) continue; int size = c > 0 ? 1 : 1 + rng.Next(4); Add("TrailStone" + size, new Vector3(q.x, H(q.x, q.y) - 0.004f, q.y), Quaternion.Euler(0, 360f * R(), 0), 0.85f + 0.3f * R()); stones++; }
                    }
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(ci.ToArray(), true, true); int tris = m.triangles.Length / 3; Put(root, KitName, DetailTrial.Save(m, "TrailKit_Mesh"), Kit); string fern = Ferns(root, trees, rng);
            fern += "、" + MapSign(scene); // 道しるべ：分かれ道の踊り場の、北の縁へ
            var sign = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == SignName); if (sign != null) { var sp = SignPos; sign.SetPositionAndRotation(sp, Quaternion.identity); }
            return $"山道の部品：段の丸太 {Steps}・手すり 1・水切りの丸太 {bars.Count}・縁の石 {stones}・木の根 {roots}、三角形 {tris}、{fern}、道しるべ {(sign == null ? "なし" : "分かれ道へ")}";
        }
        public static Vector3 SignPos { get { Prepare(); var q = Fork + new Vector2(0.03f, 0.37f); return new Vector3(q.x, H(q.x, q.y), q.y); } }
        static MeshRenderer Put(Transform parent, string name, Mesh mesh, params Material[] mats) { var g = DetailTrial.Child(parent, name); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; return r; }
        // ---- 森の門・案内の地図の看板 ----
        /// <summary>門（N1〜N3）の原点：階段の中心の線が、舗装を出る所。</summary>
        public static Vector3 GatePos => new Vector3(StairX, LotY, EdgeZ);
        public const string MapSignName = "案内の地図の看板（森の入口）", MapBackName = "看板の裏の板"; public const float MapSignYaw = -45f; // 表（-Z の面）が、南東（区画の側から歩いて来る人）を向く
        /// <summary>案内の地図の看板：山道を南へのばした線の、西のわき（道の縁から看板の端まで 1〜2m）。</summary>
        public static Vector3 MapSignPos => new Vector3(StairX - 3.5f * U, LotY, EdgeZ - 1.6f * U);
        /// <summary>看板の端（左右）から、道（門の手前へのばした線）の縁までの、近いほうの離れ（m）。</summary>
        static float SignGap(Transform t) { float g = 99; foreach (float x in new[] { -0.375f, 0.375f }) g = Mathf.Min(g, Mathf.Abs(t.TransformPoint(new Vector3(x, 0, 0)).x - StairX) / U - Half); return g; }
        static string MapSign(UnityEngine.SceneManagement.Scene scene)
        {
            var t = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == MapSignName); if (t == null) return "案内の地図の看板がない"; t.SetPositionAndRotation(MapSignPos, Quaternion.Euler(0, MapSignYaw, 0));
            var old = t.Find(MapBackName); if (old != null) Object.DestroyImmediate(old.gameObject); var line = t.Find("縁の線"); if (line != null) line.gameObject.SetActive(false); /* ★切り抜きの絵のまわりに出る、四角い線を消す */ var back = PixelAssetUtil.EnsureCutoutMaterial("M_Sea2_MapSignBack", "Seaside2/sea2_mapsign_back.png", 0.1f); const float z = 0.0125f;
            // 裏の板：表の絵から 5cm 後ろ。裏から見て、木の板の絵が左右正しく写る向き。左右の柱の間は、丸太の絵の側面でふさぐ（厚み）
            var m = new Mesh(); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>(); void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, float u0, float u1) { int i = v.Count; v.AddRange(new[] { a, b, c, d }); for (int k = 0; k < 4; k++) n.Add(nn); uv.AddRange(new[] { new Vector2(u0, 0), new Vector2(u0, 1), new Vector2(u1, 1), new Vector2(u1, 0) }); tr.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            Q(new Vector3(0.375f, 0, z), new Vector3(0.375f, 0.62f, z), new Vector3(-0.375f, 0.62f, z), new Vector3(-0.375f, 0, z), Vector3.forward, 0, 1); // 裏から見て左が +x
            foreach (float sg in new[] { -1f, 1f }) { float x = sg * 0.345f; Q(new Vector3(x, 0, 0), new Vector3(x, 0.62f, 0), new Vector3(x, 0.62f, z), new Vector3(x, 0, z), Vector3.right * sg, 5f / 96f, 12f / 96f); }
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tr, 0); Put(t, MapBackName, DetailTrial.Save(m, "MapSignBack_Mesh"), back); return $"案内の地図の看板：道の縁から {SignGap(t):F2}m、裏の板";
        }
        /// <summary>袖の壁の裏の土（斜面の土留め）：壁の裏から、斜面に当たる所まで、ほぼ平らに埋める。まわりと同じ地面の材質。</summary>
        public static string BuildFill(Transform parent, string folder, string asset, (float a, float b, float s0, float y0, float y1, float split) f)
        {
            Prepare(); var mb = new SeasideGround.MB(); const float st = 0.2f; float g0 = LotY; int n = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                float F(float s, float y) { float top = y < f.split - 0.1f ? f.a : y > f.split + 0.1f ? f.b : Mathf.Lerp(f.a, f.b, (y - f.split + 0.1f) / 0.2f); return g0 + (Mathf.Min(top, Mathf.Min(top - (f.y0 - y) * 1.1f, top - (y - f.y1) * 0.9f)) + 0.04f * (s - f.s0)) * U; }
                Vector3 P(float s, float y) => new Vector3(StairX + side * y * U, F(s, y), EdgeZ + s * U); Vector3 Nm(float s, float y) { var a = P(s, y - 0.05f); var b = P(s, y + 0.05f); var c = P(s - 0.05f, y); var d = P(s + 0.05f, y); var k = Vector3.Cross(d - c, b - a).normalized; return k.y < 0 ? -k : k; }
                bool Up(float s, float y) { var p = P(s, y); return p.y > H(p.x, p.z) + 0.001f; }
                for (float y = Half + 0.05f; y < f.y1 + 0.8f; y += st) for (float s = f.s0; s < 3f; s += st)
                    {
                        if (!Up(s, y) && !Up(s + st, y) && !Up(s, y + st) && !Up(s + st, y + st)) continue; var c = P(s + st / 2, y + st / 2); float mx = Mathf.Floor(c.x / Cell) * Cell + Cell / 2, mz = Mathf.Floor(c.z / Cell) * Cell + Cell / 2; var (ca, cb, share) = SeaTownBuilder.TopTwo(SeasideGround.Weights(mx, mz)); int dens = Dens(share, mx, mz);
                        for (int q = 0; q < (dens > 0 ? 2 : 1); q++) { var up = Vector3.up * (q * LiftDots); mb.Quad(q == 0 ? SeaTownBuilder.Mat(ca) : SeaTownBuilder.Mat(cb, dens), P(s, y) + up, P(s + st, y) + up, P(s + st, y + st) + up, P(s, y + st) + up, Vector3.up); int k = mb.n.Count - 4; mb.n[k] = Nm(s, y); mb.n[k + 1] = Nm(s + st, y); mb.n[k + 2] = Nm(s + st, y + st); mb.n[k + 3] = Nm(s, y + st); } n++;
                    }
            }
            var go = mb.Save(parent, "袖の壁の裏の土", $"{folder}/{asset}_Mesh.asset"); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); return $"三角形 {mb.Tris}";
        }
        /// <summary>点検：門・看板・道しるべが、道の線から決めた距離にあるか。</summary>
        public static void PlaceRows(Transform gate, List<(string name, int n, string note)> rows)
        {
            Prepare(); var scene = gate.gameObject.scene; Transform Find(string n) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == n); var ms = Find(MapSignName); var sp = Find(SignName); int bad = 0;
            var (gs, gd) = Project(routes[0], new Vector2(gate.position.x, gate.position.z)); if (Mathf.Abs(gd) > 0.02f || Mathf.Abs(gs) > 0.02f || Mathf.Abs(gate.position.y - LotY) > 1e-3f) bad++; float sg = ms == null ? 99 : SignGap(ms), front = ms == null ? 0 : (EdgeZ - ms.position.z) / U; if (sg < 1f || sg > 2f || front < 0.5f || front > 4f || ms.Find(MapBackName) == null) bad++;
            float sd = sp == null ? 99 : (new Vector2(sp.position.x, sp.position.z) - Fork).magnitude / U; if (sd > PlatR || sd < 1f || Mathf.Abs(sp.position.y - H(sp.position.x, sp.position.z)) > 0.003f) bad++; rows.Add(("森の門・看板・道しるべが、道の線から決めた距離にない", bad, $"門の中心は道の線から {Mathf.Abs(gd) * 100:F1}cm、看板の端は道の縁から {sg:F2}m（決め 1〜2m）・門の線の {front:F1}m 手前、道しるべは分かれ道の中心から {sd:F2}m（決め 1〜1.75m）"));
        }
        /// <summary>木の幹の位置（近くの森の木・街の木・低木）。</summary>
        public static List<Vector2> Trunks(UnityEngine.SceneManagement.Scene scene)
        {
            var l = new List<Vector2>(); foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))) { var p = t.position; if (p.x < 60 || p.x > 84 || p.z < 102 || p.z > 116 || !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue; var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src == null || !(src.name.Contains("Tree") || src.name.Contains("Conifer") || src.name.Contains("Shrub"))) continue; l.Add(new Vector2(p.x, p.z)); }
            return l;
        }
        /// <summary>縁に寄せる低いシダと草（十字に組んだ板。海辺の町の草と同じ材質）。道の両わき 1m には、低い物（高さ 0.7m まで）だけ。</summary>
        static string Ferns(Transform root, List<Vector2> trees, System.Random rng)
        {
            float R() => (float)rng.NextDouble(); var names = new[] { "M_Seaside1b_Fern", "M_GrassTuft" }; var ms = new List<Mesh>(); int n = 0;
            for (int k = 0; k < 2; k++)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var tx = DetailTrial.Load(names[k]).GetTexture("_BaseMap"); var size = new Vector2(tx.width / 4, tx.height) / PixelAssetUtil.DotsPerUnit;
                foreach (var r in routes) for (int side = -1; side <= 1; side += 2) for (float s = r.kind == 0 ? StairTop + 0.5f : 1.9f; s < (r.kind == 1 ? r.Len - 4f : r.kind == 2 ? 11f : r.Len - 1.9f); s += (k == 0 ? 1.1f : 1.5f) + 1.6f * R())
                        {
                            bool far = R() < 0.55f; float o = HalfAt(r, Mathf.Min(s, r.Len)) + (far ? 1.05f + 0.9f * R() : 0.38f + 0.45f * R()); if (r.kind == 2 && s > 7f) o = 0.4f + 1.4f * R(); var q = At(r, s, side * o, out _); if (EdgeDist(q) < 0.32f || q.y < EdgeZ + 0.4f || trees.Any(a => (a - q).magnitude < 0.1f)) continue;
                            float sc = (far ? 0.42f + 0.12f * R() : 0.24f + 0.09f * R()); if (k == 1 && far) sc *= 1.05f; var c = new Vector3(q.x, Mathf.Min(H(q.x, q.y), Mathf.Min(H(q.x + 0.04f, q.y), H(q.x - 0.04f, q.y))) - 0.004f, q.y); float yaw = 180f * R(); n++;
                            for (int w = 0; w < 2; w++) { var d = Quaternion.Euler(0, yaw + w * 90f, 0) * Vector3.right * size.x * sc * 0.5f; int b = v.Count; v.AddRange(new[] { c - d, c + d, c + d + Vector3.up * size.y * sc, c - d + Vector3.up * size.y * sc }); float u = rng.Next(4) * 0.25f; uv.AddRange(new[] { new Vector2(u, 0), new Vector2(u + 0.25f, 0), new Vector2(u + 0.25f, 1), new Vector2(u, 1) }); t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 }); }
                        }
                var m = new Mesh(); m.SetVertices(v); m.SetNormals(v.Select(_ => Vector3.up).ToList()); m.SetUVs(0, uv); m.SetTriangles(t, 0); ms.Add(m);
            }
            var all = new Mesh(); all.CombineMeshes(ms.Select(x => new CombineInstance { mesh = x }).ToArray(), false, false); Put(root, FernName, DetailTrial.Save(all, "TrailFern_Mesh"), names.Select(q => DetailTrial.Load(q)).ToArray()); return $"縁のシダと草 {n}株";
        }

        /// <summary>山道の上と、その両わき 1m の、草の板を抜く。前の敷石の道（駐車場→小屋）の跡に、まわりと同じ密度で草を足す。</summary>
        static string Grass(UnityEngine.SceneManagement.Scene scene)
        {
            int cut = Dan2Remains.CutGrass(scene, q => q.x > 60 && q.x < 84 && q.y > 102 && q.y < 116 && EdgeDist(q) < 1.0f); return $"山道の上と両わき 1m の草 {cut} を抜いた、{Regrow(scene)}";
        }
        static readonly Vector2 OldA = new Vector2(80.565f, 112.674f), OldB = new Vector2(76.260f, 103.097f);
        static float OldDist(Vector2 q) { var ab = OldB - OldA; float t = Mathf.Clamp01(Vector2.Dot(q - OldA, ab) / ab.sqrMagnitude); return (q - OldA - ab * t).magnitude; }
        static string Regrow(UnityEngine.SceneManagement.Scene scene)
        {
            var g = scene.GetRootGameObjects().FirstOrDefault(x => x.name == SeasideGrass.RootName); if (g == null) return "草がない"; const float hw = 0.24f; var pbs = g.GetComponentsInChildren<PixelBillboards>(true); var rng = new System.Random(1224); float R() => (float)rng.NextDouble();
            var near = new List<(PixelBillboards b, PixelBillboards.Card c, Vector2 q)>(); int have = 0; foreach (var b in pbs) foreach (var c in b.cards) { var w = b.transform.TransformPoint(c.position); var q = new Vector2(w.x, w.z); float d = OldDist(q); if (q.y < 103.3f || q.y > 111.8f || EdgeDist(q) < 1f) continue; if (d < hw) have++; else if (d < hw + 1.2f) near.Add((b, c, q)); }
            float L = (111.8f - 103.3f) / ((OldA.y - OldB.y) / (OldA - OldB).magnitude); int want = Mathf.RoundToInt(near.Count / (2 * 1.2f * L) * (2 * hw * L)) - have, add = 0; for (int tries = 0; add < want && tries < 4000 && near.Count > 0; tries++)
            {
                float z = Mathf.Lerp(103.4f, 111.7f, R()); var ab = OldB - OldA; float t = (z - OldA.y) / ab.y; var q = OldA + ab * t + new Vector2(ab.y, -ab.x).normalized * (hw * (2 * R() - 1)); var src = near[rng.Next(near.Count)]; if (EdgeDist(q) < 1.05f || Mathf.Abs(src.q.y - q.y) > 1.6f) continue; var b = pbs.FirstOrDefault(x => Mathf.Abs(x.transform.position.x - q.x) <= 2f && Mathf.Abs(x.transform.position.z - q.y) <= 2f); if (b == null) continue; int mi = Array.IndexOf(b.materials, src.b.materials[src.c.material]); if (mi < 0) continue;
                var card = src.c; card.material = mi; card.position = b.transform.InverseTransformPoint(new Vector3(q.x, SeasidePlan.Hg(q.x, q.y) - 0.008f, q.y)); card.phase = Mathf.Repeat(q.x * 0.37f + q.y * 0.61f, 1f); b.cards.Add(card); var bd = b.localBounds; bd.Encapsulate(new Bounds(card.position + Vector3.up * card.size.y / 2, new Vector3(card.size.x * 2, card.size.y, card.size.x * 2))); b.localBounds = bd; EditorUtility.SetDirty(b); add++;
            }
            return $"前の敷石の道の跡：草 {have}→{have + add}（まわりの密度なら {have + Mathf.Max(0, want)}）";
        }

        /// <summary>町を作る流れの中（建物を置いた後で）：部品と草。地面は、地形のあとに BuildGround が作る。</summary>
        public static string InChain(UnityEngine.SceneManagement.Scene scene) => PlaceProps(scene) + "、" + Grass(scene);

        [MenuItem("PixelCity/海辺の町（段2）/森の入口：山道を作る（12-24。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());
        /// <summary>今の SeasideTown に：地形の区画 2つを作り直し、山道の地面・部品・草・玄関の通路を入れ替える。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField(); SeasideBridges.Prepare(); Reset(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            var log = new List<string>(); var town = Root(scene); var ground = town.Find("地面"); string f = SeasideBuilder.Folder;
            foreach (var (i, j) in new[] { (2, 4), (3, 4) }) log.Add(Dan2NorthLink.Swap(ground, SeasideGround.ChunkName(i, j, 0.5f), t => SeasideGround.BuildOneChunk(t, f, i, j)));
            foreach (var n in new[] { GroundName, DirtName, StairName }) { var o = ground.Find(n); if (o != null) Object.DestroyImmediate(o.gameObject); } log.Add(BuildGround(ground, f)); log.Add(SeasideKitBlock.RebuildPaths(scene)); log.Add(InChain(scene));
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return string.Join("\n", log);
        }

        // ================= 駐車場の物（浮きを直す） =================
        static Rect LotRect { get { var s = SeasidePlan.L.SiteOf("S11"); var c = SeasidePlan.V(s.pos); return new Rect(c.x - (float)s.sx / 2, c.y - (float)s.sz / 2, (float)s.sx, (float)s.sz); } }
        static readonly string[] LotNames = { "車（駐車場）", MapSignName, "街灯（駐車場）", "自動販売機（駐車場）", "ごみ箱（駐車場）", "車止め" };
        static List<Transform> LotThings(UnityEngine.SceneManagement.Scene scene) { var r = LotRect; return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => LotNames.Contains(t.name) && r.Contains(new Vector2(t.position.x, t.position.z))).ToList(); }
        [MenuItem("PixelCity/海辺の町（段2）/森の入口：駐車場を直す（12-24。今の SeasideTown に）")] static void ML() => Debug.Log("[PixelCity] " + ApplyLot());
        /// <summary>今の SeasideTown に：駐車場の物を舗装の面へ下ろし、車止めを区画の頭へ 10、歩く人の帯を足す（置く処理は Dan2Place・SeasidePlace・SeasideRoads。ここは同じ数字を使う）。</summary>
        public static string ApplyLot()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeasideGround.BuildField(); Reset(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            var log = new List<string> { Dan2NorthLink.Swap(Root(scene), "駐車場（舗装と白線）", t => SeasideRoads.BuildParking(t, SeasideBuilder.Folder)) }; float y = LotY; var things = LotThings(scene); var stops = things.Where(t => t.name == "車止め").OrderBy(t => t.position.x).ToList(); var top = stops.Count > 0 ? stops[0].parent : things.First(t => t.name == MapSignName).parent;
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Sea2_WheelStop.prefab"); int n0 = stops.Count; for (int i = n0; i < Dan2Remains.WheelStops; i++) { var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, top); g.name = "車止め"; stops.Add(g.transform); things.Add(g.transform); }
            for (int i = 0; i < stops.Count; i++) { var q = Dan2Remains.WheelStop(i); stops[i].SetPositionAndRotation(new Vector3(q.x, y, q.y), Quaternion.identity); }
            int down = 0; float mx = 0; foreach (var t in things) { float d = t.position.y - y; if (Mathf.Abs(d) < 1e-5f) continue; mx = Mathf.Max(mx, Mathf.Abs(d)); t.position = new Vector3(t.position.x, y, t.position.z); down++; } log.Add($"舗装の面へ下ろした物 {down}（{mx * 400:F1}cm）、車止め {n0}→{stops.Count}（区画の頭へ）");
            // 夜の光の板で、下ろした物の子でない物（同じ所にある物）も、同じだけ下ろす
            var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include); int gl = 0; if (glows != null && mx > 0) foreach (var it in glows.items) { if (it.halo == null) continue; var h = it.halo.transform; if (!LotRect.Contains(new Vector2(h.position.x, h.position.z)) || h.IsChildOf(gateRoot(scene)) || things.Any(t => h.IsChildOf(t))) continue; if (!things.Any(t => (new Vector2(t.position.x, t.position.z) - new Vector2(h.position.x, h.position.z)).magnitude < 0.6f)) continue; h.position += Vector3.down * mx; gl++; } log.Add($"夜の光の板 {gl}");
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return string.Join("、", log);
        }
        static Transform gateRoot(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects().First(g => g.name == StadiumSet.ForestRoot).transform;
        /// <summary>点検：駐車場の物の、いちばん低い点と舗装の面の差。車止めの数と位置。</summary>
        static void LotRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var th = LotThings(scene); int bad = 0; float mx = 0; var bl = new List<string>(); var lotMesh = Root(scene).GetComponentsInChildren<Transform>(true).First(t => t.name == "駐車場（舗装と白線）").GetComponent<MeshFilter>(); float face = lotMesh.sharedMesh.vertices.Where(v => LotRect.Contains(new Vector2(v.x, v.z))).Select(v => v.y).DefaultIfEmpty(-9).Min(); if (Mathf.Abs(face - LotY) > 1e-4f) { bad++; bl.Add("舗装の面の高さが違う"); }
            foreach (var t in th) { float lo = t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.name != "縁の線" && !f.name.Contains("光")).Min(f => { var m = f.transform.localToWorldMatrix; return f.sharedMesh.vertices.Min(v => m.MultiplyPoint3x4(v).y); }); float d = (lo - face) / U; mx = Mathf.Max(mx, Mathf.Abs(d)); if (Mathf.Abs(d) > 0.005f) { bad++; bl.Add($"{t.name} {d * 100:F1}cm"); } }
            var st = th.Where(t => t.name == "車止め").OrderBy(t => t.position.x).ToList(); if (st.Count != Dan2Remains.WheelStops) { bad++; bl.Add($"車止め {st.Count}"); } else for (int i = 0; i < st.Count; i++) if ((new Vector2(st[i].position.x, st[i].position.z) - Dan2Remains.WheelStop(i)).magnitude > 1e-3f) { bad++; bl.Add("車止めの位置"); }
            rows.Add(("駐車場の物が、舗装の面から浮いている・埋まっている", bad, $"{th.Count}（車 {th.Count(t => t.name.StartsWith("車（"))}・車止め {st.Count}・看板・街灯・自販機・ごみ箱）、差は {mx * 100:F1}cm まで" + string.Concat(bl.Select(q => "、" + q))));
        }

        // ================= 点検 =================
        /// <summary>道の区間の表（報告にも使う）：道・始め・終わり（m）・平均と最大の傾き（%）・作り。</summary>
        public static List<(string id, float a, float b, float mean, float max, string kind)> Slopes()
        {
            Prepare(); var l = new List<(string, float, float, float, float, string)>(); foreach (var r in routes)
            {
                float a = 0; if (r.kind == 0) { l.Add(("P10", 0, StairTop, Steps * Rise / StairTop * 100, Rise / Tread * 100, "丸太の階段")); a = StairTop + 0.4f; } while (a < r.Len - 0.5f) { float b = Mathf.Min(r.Len, a + 5f); if (r.Len - b < 2f) b = r.Len; float mx = 0; for (float s = a; s + 1f <= b + 1e-3f; s += 0.1f) mx = Mathf.Max(mx, Mathf.Abs(Along(r, s + 1f) - Along(r, s)) / U * 100); float mean = (Along(r, b) - Along(r, a)) / U / (b - a) * 100; l.Add((r.id, a, b, mean, mx, mx > 10 ? "坂（水切りの丸太）" : "坂")); a = b; }
            }
            return l;
        }
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            EnsureCells(); var town = Root(scene); var ground = town.Find("地面"); var names = new[] { GroundName, DirtName, StairName, SeasideGround.ChunkName(2, 4, 0.5f), SeasideGround.ChunkName(3, 4, 0.5f) }; var tmp = new List<GameObject>(); Transform G(string n) => ground.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n); int miss = names.Count(n => G(n) == null) + (town.Find(RootName) == null ? 1 : 0); rows.Add(("山道：地面・土・階段・部品がない", miss, "")); if (miss > 0) return;
            try
            {
                var cs = names.Select(n => { var o = G(n); var g = new GameObject("tmp 山道の点検") { hideFlags = HideFlags.HideAndDontSave }; g.transform.SetPositionAndRotation(o.position, o.rotation); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = o.GetComponent<MeshFilter>().sharedMesh; tmp.Add(g); return c; }).ToArray(); Physics.SyncTransforms();
                float? Top(int k, Vector2 q) => cs[k].Raycast(new Ray(new Vector3(q.x, 20f, q.y), Vector3.down), out var h, 40f) ? h.point.y : (float?)null;
                // 1. 道の面：土の絵が、地面のすぐ上（0〜2.5cm）にあり、地形が上に出ていない。横の傾き 5% まで
                int bad = 0, n1 = 0, tilt = 0; var bl = new List<string>(); float gap = 0, tmax = 0; foreach (var r in routes) for (float s = r.kind == 0 ? StairTop + 0.6f : 0.2f; s < (r.kind == 2 ? 7f : r.Len); s += 0.4f)
                    {
                        float hw = HalfAt(r, s) - 0.1f; var ys = new List<float>(); foreach (float d in new[] { -hw, -hw / 2, 0, hw / 2, hw }) { var q = At(r, s, d, out _); n1++; var a = Top(0, q); var b = Top(1, q); var t = Top(3, q) ?? Top(4, q); if (a == null || b == null || b.Value - a.Value < 0.0005f || b.Value - a.Value > 0.00625f || t != null && t > a + 1e-4f) { bad++; bl.Add($"{r.id} {s:F1}m・{d:F1}m 地面 {a:F4}・土 {b:F4}・地形 {t:F4}"); } else { gap = Mathf.Max(gap, b.Value - a.Value); ys.Add(a.Value); } }
                        if (ys.Count == 5 && (q0(r, s) > 0.45f)) { float k = Mathf.Abs(ys[4] - ys[0]) / U / (2 * hw); tmax = Mathf.Max(tmax, k); if (k > 0.05f) tilt++; }
                    }
                float q0(Route r, float s) { var q = At(r, s, 0, out _); return r.kind == 0 ? 1f : (q - Fork).magnitude; } // 踊り場の中は、3つの道が重なるので、横の傾きは見ない
                rows.Add(("山道：道の面の土が、地面から浮く（2.5cm より）・埋まる・地形が上に出る", bad, $"{n1}点。土と地面の間 {gap * 400:F1}cm まで" + string.Concat(bl.Take(5).Select(q => "、" + q)))); rows.Add(("山道：道の面の横の傾きが 5% より大きい", tilt, $"最大 {tmax * 100:F1}%"));
                // 2. 切り込みの縁：抜いた升のまわりで、地形と細かい地面の高さが違う
                int seam = 0, sn = 0; float sm = 0; foreach (var (i, j) in cells) foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { if (cells.Contains((i + di, j + dj))) continue; for (int k = 1; k < 8; k++) { float x = (i + 0.5f + di * 0.5f) * Cell + (di == 0 ? (k - 4) * Grid : 0), z = (j + 0.5f + dj * 0.5f) * Cell + (dj == 0 ? (k - 4) * Grid : 0); var a = Top(0, new Vector2(x - di * 0.004f, z - dj * 0.004f)); var o = new Vector2(x + di * 0.004f, z + dj * 0.004f); var b = Top(3, o) ?? Top(4, o); sn++; float e = a == null || b == null ? 9 : Mathf.Abs(a.Value - b.Value); sm = Mathf.Max(sm, e); if (e > 0.012f) seam++; } }
                rows.Add(("山道：切り込みの縁と、まわりの地形の間に、すき間か段がある", seam, $"{sn}点。差は {sm * 400:F1}cm まで（網点の板の厚み 1.6cm を含む）"));
                // 3. 階段：実物の踏み面の高さ・奥行き
                var hs = new List<float>(); var zs = new List<float>(); float last = LotY; int sb = 0; var ol = new List<string>(); for (float s = 0.05f; s < StairTop + 0.3f; s += 0.005f) { var a = Top(2, new Vector2(StairX + 0.05f, EdgeZ + s * U)); if (a == null) { sb++; continue; } if (a.Value - last > 0.02f) { hs.Add((a.Value - last) / U); zs.Add(s); last = a.Value; } } var tr = zs.Skip(1).Zip(zs, (b, a) => b - a).ToList(); if (hs.Count != Steps) sb++; sb += hs.Count(h => h < 0.15f || h > 0.20f) + tr.Count(t => t < 0.345f); int over = 0; for (float s = 0.1f; s < StairTop + 0.3f; s += 0.09f) foreach (float d in new[] { -1.05f, -0.5f, 0f, 0.5f, 1.05f }) { var q = new Vector2(StairX + d * U, EdgeZ + s * U); var a = Top(2, q); var b = Top(0, q) ?? -9f; var c = Top(3, q) ?? -9f; if (a == null || b > a || c > a) { over++; ol.Add($"{s:F2}m・{d:F2}m 踏み面 {a:F4}・地面 {b:F4}・地形 {c:F4}"); } }
                rows.Add(("山道：階段の蹴上げ 0.15〜0.20m・踏み面 0.35m と合わない段、踏み面の上に出た地面", sb + over, $"{hs.Count}段、蹴上げ {hs.DefaultIfEmpty(0).Min():F3}〜{hs.DefaultIfEmpty(0).Max():F3}m、踏み面 {tr.DefaultIfEmpty(0).Min():F2}〜{tr.DefaultIfEmpty(0).Max():F2}m" + string.Concat(ol.Take(6).Select(q => "、" + q)) + (sb > 0 ? $"、段の数字と合わない {sb}" : "")));
                var sl = Slopes(); rows.Add(("山道：階段でない所の傾きが 25% より大きい区間", sl.Count(x => x.kind != "丸太の階段" && x.max > 25f), string.Join("、", sl.Select(x => $"{x.id} {x.a:F0}〜{x.b:F0}m {x.mean:F0}%（最大 {x.max:F0}%）"))));
                // 4. 小屋の前：道の終わりの面と、小屋の台の面・舗装の縁と階段の始まりの段
                var ye = Top(1, YardC); float cab = SeasidePlan.Buildings.First(b => b.label == "森の小屋").y; float e1 = ye == null ? 9 : Mathf.Abs(ye.Value - cab) / U, e2 = Mathf.Abs((Top(2, new Vector2(StairX, EdgeZ + 0.02f)) ?? 9) - LotY) / U; rows.Add(("山道：小屋の前・駐車場の縁とのつなぎ目に、2.5cm より大きい段がある", (e1 > 0.025f ? 1 : 0) + (e2 > 0.025f ? 1 : 0) + (Mathf.Abs(YardC.x - Door.x) > 0.02f ? 1 : 0), $"小屋の台と道の面 {e1 * 100:F1}cm・舗装と階段の始まり {e2 * 100:F1}cm"));
            }
            finally { foreach (var g in tmp) Object.DestroyImmediate(g); }
            LotRows(scene, rows); var tk = Trunks(scene); var on = tk.Where(q => EdgeDist(q) < 0.15f).ToList(); rows.Add(("山道の上に、木の幹がある", on.Count, $"近くの幹 {tk.Count}本、いちばん近い幹は縁から {tk.Select(EdgeDist).DefaultIfEmpty(99).Min():F2}m" + string.Concat(on.Select(q => $"、({q.x:F1}, {q.y:F1})"))));
        }
    }
}
