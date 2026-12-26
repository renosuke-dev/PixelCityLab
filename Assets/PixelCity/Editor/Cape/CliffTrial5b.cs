using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using K = PixelCity.EditorTools.DensitySample.K;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し5b）：崖の割れ方の直し。試し5（CliffFracture）より細かく割り、出っぱりとすき間を小さくし、風・雨・波の侵食を、場所で強さを変えて入れる。
    /// 順は、大きく割る → 小さく割る → ずらす → 侵食（波のえぐれ、上の縁の傾き、雨の溝、角の丸み）。岩の立体と絵は RockFracture.cs。
    /// 局所の座標（ドット）：x＝縁に沿う、y＝高さ（海面 0）、z＝外。同じ種の数字なら、いつも同じ崖になる。
    /// </summary>
    public sealed class CliffErosion
    {
        /// <summary>波の帯の上の端（人の背丈の 0.8）、濡れた帯の上の端（約 0.2）、いちばん細かい破片の大きさ（0.15）。ドット。</summary>
        public const float WaveTop = 43f, WetTop = 11f, Sliver = 8.1f;
        /// <summary>風上の向き（PixelWind の標準の 20° は、風下の向き）。</summary>
        public static readonly Vector3 WindFrom = -new Vector3(Mathf.Cos(20f * Mathf.Deg2Rad), 0f, Mathf.Sin(20f * Mathf.Deg2Rad));

        readonly System.Random rng; readonly float top, bot; int group;
        public readonly List<RockSolid> rocks = new List<RockSolid>(); public readonly List<Vector2> pillars = new List<Vector2>(); public int thin, joined, lost; float gapL = -1f; /// <summary>試し5c：角ごとの丸みの記録（となりの岩と接するか、場所、半径）。</summary>
        public readonly List<(bool open, string zone, float r)> edges = new List<(bool, string, float)>();
        /// <summary>角の丸みの半径（ドット）の記録。所：波の帯、上と風の側、奥のへこみ、そのほか。</summary>
        public readonly List<(string zone, float r)> rounds = new List<(string, float)>();
        /// <summary>試し5c：岩どうしの付け方。null なら、試し5b と同じ崖。割り方（割れ目の場所・数・傾き）は、どの値でも、試し5b と同じ種のときと同じになる（試し5b の岩も、いっしょに計算して、くじを同じ順で引く）。</summary>
        public sealed class Fit
        {
            /// <summary>1個ずつのずれの上限（ドット）と、回す角度に掛ける値。measure：測るための版（Settle をしないで、試し5b の丸みのまま。round＝false なら、丸みも溝も付けない。どちらも、原因を測るため）。</summary>
            public float shift = 1.5f, turn = 0.5f; public bool measure, round = true; /// <summary>となりの岩と接する角の丸みの半径（ドット。波の帯では、これに wave を足す）、張り出しどうしの細いすき間（10ドットより狭い所）をふさぐか。</summary>
            public float seam = 1f, wave = 1f; public bool close = true;
            /// <summary>岩の面の、ゆるい凹凸：高さ（ドット）と、1つのふくらみの幅・縦の長さ（ドット）。岩ごとに、凹凸の傾きに沿って面を傾ける。となりと続いた形なので、継ぎ目に段ができず、岩ごとに向きだけが変わる。even・stem：段ごとの前後の違いと、前の面の形の違いを、へらす割合。notch：波のえぐれに掛ける値。sway：段ごとの横のずれに掛ける値（すき間をふさぐと、張り出しの間の溝がまっすぐになりやすいので、広げる）。</summary>
            public float bump = 8f, bumpW = 28f, bumpH = 90f, even = 0.8f, stem = 0.65f, notch = 1.3f, sway = 1.6f;
        }
        readonly Fit fit; readonly int seed; public CliffErosion(int seed, float top, float bot, Fit fit = null) { rng = new System.Random(seed); this.seed = seed; this.top = top; this.bot = bot; this.fit = fit; }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Rad(float d) => d * Mathf.Deg2Rad;
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        // ---- 侵食の強さ（0〜1） ----
        /// <summary>風をどれだけ正面から受けるか（0＝ななめうしろ、1＝正面）。</summary>
        public static float Windward(Vector3 n) => Mathf.InverseLerp(0.35f, 1f, Vector3.Dot(n.normalized, WindFrom));
        /// <summary>波：根元ほど強い。open：開けている度合い（奥のへこみ 0.2 〜 前へ出た所・出隅 1）。</summary>
        static float Wave(float y, float open) => (1f - Smooth(24f, WaveTop + 14f, y)) * open;
        /// <summary>風と雨：崖の上の 約1/4 と、風に面した側。</summary>
        float Wind(float y, Vector3 n, float open) { float w = Windward(n); return Mathf.Clamp01((0.45f + 0.55f * w) * Smooth(top - 110f, top - 40f, y) + 0.30f * w * Smooth(WaveTop, WaveTop + 60f, y)) * open; }
        /// <summary>波のえぐれの形（高さ → 0〜1）：高さ 12 でいちばん深く、WaveTop の少し上で 0。いちばん下は、少し残る。</summary>
        static float Notch(float y) { float[] h = { -8f, 3f, 12f, 21f, 47f }, v = { 0.55f, 0.85f, 1f, 0.9f, 0f }; if (y <= h[0]) return v[0]; for (int i = 1; i < h.Length; i++) if (y < h[i]) return Mathf.Lerp(v[i - 1], v[i], (y - h[i - 1]) / (h[i] - h[i - 1])); return 0f; }

        /// <summary>辺（a→c、外の向き o。ドット）に、奥の壁・張り出し・手前の低い張り出し・海に落ちた岩を並べる。corner0・corner1：その端が、出隅（別の1本が立つので、あける）。</summary>
        public void Edge(Vector3 a, Vector3 c, Vector3 o, bool corner0, bool corner1)
        {
            var t = (c - a).normalized; float len = (c - a).magnitude, s = 0f, wd = Windward(o);
            while (s < len) { float w = Mathf.Min(R(44f, 80f), len - s); if (len - s - w < 24f) w = len - s; Pillar(a + t * (s + w * 0.5f), t, o, w, R(2f, 8f), top, 0, 0.2f); s += w; }
            // 張り出し：幅は試し5 と同じ決め方。前への出方は、背丈の 0.26〜0.85。上の縁は、風に面した側ほど、低く削れる
            s = corner0 ? R(36f, 44f) : R(0f, 6f); float end = corner1 ? len - R(36f, 44f) : len - 2f, last = -99f;
            while (end - s > 30f)
            {
                float w = Mathf.Min(33f + 70f * Mathf.Pow(R(0, 1), 1.4f), end - s); if (end - s - w < 34f) w = end - s; if (w > 108f) w *= 0.5f; float p; do p = R(15f, 49f); while (Mathf.Abs(p - last) < 10f); p = Mathf.Min(p, 14f + 0.70f * w); last = p;
                float u = R(0, 1), drop = u < 0.50f - 0.28f * wd ? 0.25f : u < 0.80f ? R(8f, 13f) + 7f * wd : R(20f, 60f) + 14f * wd;
                Pillar(a + t * (s + w * 0.5f), t, o, w, p, top - drop, 1, Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(12f, 40f, p)) * Mathf.Lerp(0.85f, 1f, wd)); float gap = R(0, 1) < 0.34f ? R(13f, 21f) : R(4f, 9f); s += w + gap; gapL = gap < 10f ? gap : -1f;
            }
            gapL = -1f; s = corner0 ? 46f : 10f; while (s < end - 30f) { float w = R(46f, 80f); s += R(0f, 70f); if (s + w > end + 4f) break; Pillar(a + t * (s + w * 0.5f), t, o, w, R(46f, 62f), top * R(0.18f, 0.60f), 2, Mathf.Lerp(0.9f, 1f, wd)); s += w + R(20f, 60f); }
            for (int i = 0; i < 3; i++) { float r = R(11f, 19f), g = Rad(R(-60f, 240f)); var q = a + t * R(10f, len - 10f) + o * R(56f, 92f); Boulder(q, t, o, r); if (i < 2) { float r2 = Mathf.Max(7f, r * R(0.45f, 0.75f)); Boulder(q + (t * Mathf.Cos(g) + o * Mathf.Sin(g)) * (r + r2) * 0.95f, t, o, r2); } }
        }

        /// <summary>張り出し1本。layer：0 奥の壁、1 張り出し、2 手前の低い張り出し。open：開けている度合い（侵食の強さに掛ける）。</summary>
        public void Pillar(Vector3 at, Vector3 t, Vector3 o, float W, float P0, float y1, int layer, float open)
        {
            group++; if (layer > 0) pillars.Add(new Vector2(W, P0)); float lean = layer == 0 ? 0f : R(-0.05f, 0.05f), y = y1, prev = -99f, zc = -8f; Vector3 World(Vector3 h) => t * h.x + o * h.z; var upN = Vector3.up; float upD = y1; bool first = true; List<(Vector3 h, float la, float e)> stem = null; float bump = fit == null || fit.measure ? 0f : layer == 0 ? Mathf.Min(fit.bump * 0.6f, P0) : Mathf.Min(fit.bump, P0 * 0.4f), sx = group * 7.31f, sy = group * 3.17f; float Bump(float x, float h) => bump * 2f * (Mathf.PerlinNoise(x / fit.bumpW + sx, h / fit.bumpH + sy) - 0.5f) * Mathf.Lerp(0.2f, 1f, Smooth(40f, 95f, h)) * Mathf.Lerp(0.5f, 1f, Smooth(0f, 40f, y1 - h)); /* 波の帯と、上の縁では、小さく（高さで、なめらかに変える） */
            // 張り出しの間の溝は、雨水で、上ほど広い（両わきを、上ほど削る）。張り出しの中の大きい割れ目にも、上の方だけ、溝を入れる
            float cutL = layer == 1 ? R(2f, 8f) : 0f, cutR = layer == 1 ? R(2f, 8f) : 0f, gx = R(-0.25f, 0.25f) * W, gEnd = top * R(0.30f, 0.62f); int gs = rng.Next(2) * 2 - 1; bool gully = layer > 0 && W > 42f && R(0, 1) < 0.7f;
            float waveD = R(7f, 11f) * Mathf.Lerp(0.6f, 1f, open), windD = layer == 0 ? 0f : R(5f, 9f) * Mathf.Lerp(0.5f, 1f, Windward(o)) * open; if (layer == 0) waveD = Mathf.Max(0f, P0 - 0.5f); else waveD = Mathf.Min(waveD, P0 * 0.6f);
            float Eaten(float h) => waveD * Notch(h) + windD * Mathf.Pow(Smooth(y1 - 64f, y1, h), 1.5f) * (layer == 2 ? 0.4f : 1f);
            while (y > bot + 1f)
            {
                float h = R(44f, 100f); if (y - h < bot + 58f) h = y - bot; float yb = y - h, dep = top - (y + yb) * 0.5f, up01 = Mathf.InverseLerp(50f, top, (y + yb) * 0.5f); bool lastTier = yb <= bot + 1f;
                float half = W * 0.5f * (layer == 0 ? 1f : R(0.90f, 1.08f) * (1f + 0.0005f * dep)), xl = -half + cutL * up01, xr = half - cutR * up01, wide = (xr - xl) * 0.5f, x0 = (xl + xr) * 0.5f + (layer == 0 ? 0f : lean * (y1 - y) + R(-7f, 7f));
                float p = P0 + (layer == 0 ? R(-1f, 2f) : 0.018f * dep + R(-4f, 4f)); p = Mathf.Max(p, prev - 3f); prev = p;
                Vector3 dn = lastTier ? Vector3.up : new Vector3(R(-0.22f, 0.22f), 1f, R(-0.02f, 0.18f)).normalized; float dD = Vector3.Dot(dn, new Vector3(x0, yb, p));
                // 前の面：だ円に近い、角ばった形
                var fr = new List<(Vector3 h, float la, float d)>(); float[] ang = layer == 0 ? new[] { R(-9f, 9f) } : wide < 25f ? new[] { R(-82f, -70f), R(-40f, -14f), R(12f, 42f), R(68f, 82f) } : new[] { R(-80f, -66f), R(-54f, -34f), R(-20f, 2f), R(18f, 42f), R(60f, 80f) };
                foreach (float g in ang) { float sn = Mathf.Sin(Rad(g)), cs = Mathf.Cos(Rad(g)), q = p - zc, e = layer == 0 ? q : Mathf.Sqrt(wide * sn * wide * sn + q * cs * q * cs) * R(0.97f, 1.04f) * (1f + 0.09f * Mathf.Abs(Mathf.Sin(2f * Rad(g)))), la = R(0f, 0.05f); var n = new Vector3(sn, 0f, cs); fr.Add((n, la, e + Vector3.Dot(n, new Vector3(x0, 0f, zc)))); }
                // 試し5c：張り出しどうしの細いすき間は、左どなりまで横の面をのばして、付ける（段ごとの横のずれで、開いた分も）。上ほど広い溝は、半分だけ残す
                var fn = fr; if (fit != null && !fit.measure)
                {
                    float dz = layer == 0 ? 0f : -(p - P0 - 0.018f * dep) * fit.even; var own = fr.Select(q => (q.h, q.la, e: q.d - Vector3.Dot(q.h, new Vector3(x0, 0f, zc)) + q.h.z * (dz - 0.018f * dep))).ToList(); if (stem == null || stem.Count != own.Count) stem = own; /* 段と段の境に、大きい段差ができないように、前の面の形を、張り出し1本の形へ寄せる */ var st = stem; fn = own.Select((q, i) => { var h1 = Vector3.Slerp(q.h, st[i].h, fit.stem).normalized; return (h1, q.la, Mathf.Lerp(q.e, st[i].e, fit.stem) + h1.z * 0.018f * dep + Vector3.Dot(h1, new Vector3(layer == 0 ? x0 : x0 * fit.sway, 0f, zc))); }).ToList();
                    if (fit.close && layer == 1 && gapL > 0f) { float ext = gapL + 4f - cutL * up01 * 0.5f; fn = fn.Select(q => (q.h, q.la, q.d + Mathf.Max(0f, -q.h.x) * ext)).ToList(); }
                }
                // 前の面の、奥行き（x の所）と、その面の向き
                (float z, Vector3 h) Front(float x) { float z = 1e9f; var hn = Vector3.forward; foreach (var q in fr) if (q.h.z > 0.05f) { float v = (q.d - q.h.x * x) / q.h.z; if (v < z) { z = v; hn = q.h; } } return (z, hn); }
                // 縦の割れ目：段ごとに、数・場所・傾きを変える（だから、上から下まで通らない）。上の、風で砕ける所ほど、細かい
                float fine = Mathf.Lerp(1f, 0.80f, Wind((y + yb) * 0.5f, World(Vector3.forward), open)) * (layer == 0 ? 1.1f : 1f); int nc = Mathf.Clamp(Mathf.RoundToInt(2f * wide / (R(19f, 27f) * fine)), 1, 6); float cw = 2f * wide / nc;
                var side = new List<(Vector3 n, float d)>(); for (int i = 1; i < nc; i++) { float x = x0 - wide + cw * (i + R(-0.24f, 0.24f)); var n = new Vector3(1f, R(-0.17f, 0.17f), R(-0.2f, 0.2f)).normalized; side.Add((n, Vector3.Dot(n, new Vector3(x, (y + yb) * 0.5f, p)))); }
                int gi = -1; if (gully && nc > 1) { gi = Mathf.Clamp(Mathf.RoundToInt((gx - x0 + wide) / cw), 1, nc - 1) - 1; gx = Mathf.Clamp(gx + gs * R(8f, 15f), -W * 0.3f, W * 0.3f); if (R(0, 1) < 0.5f) gs = -gs; }
                for (int c = 0; c < nc; c++)
                {
                    float xc = x0 - wide + cw * (c + 0.5f), yy = y; Vector3 un = upN; float ud = upD; bool f1 = first; var hn = Front(xc).h; var wn = World(hn);
                    while (true)
                    {
                        // 横の割れ目：列ごとに、別の高さ・別の傾き。波の帯では、えぐれの形に合う高さで割る
                        float hh = Mathf.Clamp(cw * Mathf.Lerp(0.75f, 2.3f, Mathf.Pow(R(0, 1), 1.3f)), 14f, 46f) * fine; if (yy > 58f && yy - hh < 52f) { hh = yy - R(41f, 48f); if (hh > 40f) hh *= 0.5f; } else if (yy <= 58f && yy > 28f) hh = yy - R(14f, 20f);
                        bool end = yy - hh < yb + 13f; Vector3 ln = end ? dn : new Vector3(R(-0.27f, 0.27f), 1f, R(-0.02f, 0.18f)).normalized; float ld = end ? dD : Vector3.Dot(ln, new Vector3(xc, yy - hh, p)), yB = end ? yb : yy - hh, ym = (yy + yB) * 0.5f;
                        var cell = RockSolid.Box(new Vector3(-240f, bot - 4f, -34f), new Vector3(240f, top + 2f, 240f)); bool ok = cell.Clip(un, ud, f1 ? RockSolid.Kind.Top : RockSolid.Kind.Cut) && cell.Clip(-ln, -ld, RockSolid.Kind.Cut); if (ok && c > 0) ok = cell.Clip(-side[c - 1].n, -side[c - 1].d, RockSolid.Kind.Cut); if (ok && c < nc - 1) ok = cell.Clip(side[c].n, side[c].d, RockSolid.Kind.Cut);
                        if (ok && layer == 0) ok = cell.Clip(Vector3.right, W * 0.5f, RockSolid.Kind.Cut) && cell.Clip(Vector3.left, W * 0.5f, RockSolid.Kind.Cut);
                        if (ok)
                        {
                            float wave = Wave(ym, open), wind = layer == 0 ? 0f : Wind(ym, wn, open);
                            // 侵食で、前の面がどれだけ引っこむか：高さの一次式にして、面を傾ける
                            float eT = Eaten(yy), eB = Eaten(Mathf.Max(yB, bot)), sl = Mathf.Clamp((eT - eB) / Mathf.Max(6f, yy - yB), -0.62f, 0.62f), e0 = (eT + eB) * 0.5f - sl * ym, sl0 = sl, e00 = e0;
                            RockSolid Cutout(RockSolid r, float off, float yaw, float tip, bool tight = false)
                            {
                                float sl = sl0, e0 = e00, n0 = 0f, nx = 0f, ny = 0f; if (tight && !fit.measure) { float dT = waveD * (fit.notch - 1f) * Notch(yy), dB = waveD * (fit.notch - 1f) * Notch(Mathf.Max(yB, bot)); if (layer == 0) dT = dB = 0f; sl = Mathf.Clamp((eT + dT - eB - dB) / Mathf.Max(6f, yy - yB), -0.62f, 0.62f); e0 = (eT + dT + eB + dB) * 0.5f - sl * ym; } if (tight && bump > 0f) { /* 岩の、左右と上下の端の高さに合わせた平面：となりの岩と、端がそろう */ float X = Mathf.Max(6f, cw * 0.5f), Y = Mathf.Max(6f, (yy - yB) * 0.5f), l = Bump(xc - X, ym), rt = Bump(xc + X, ym), up = Bump(xc, ym + Y), dw = Bump(xc, ym - Y); n0 = (l + rt + up + dw) * 0.25f; nx = Mathf.Clamp((rt - l) / (2f * X), -0.7f, 0.7f); ny = Mathf.Clamp((up - dw) / (2f * Y), -0.3f, 0.3f); }
                                foreach (var (h0, la0, d0) in tight ? fn : fr) { var h1 = Quaternion.Euler(0f, yaw, 0f) * h0; float la = la0 + tip, d1 = d0 + h1.x * xc - h0.x * xc + off; /* 面：h1・x ＝ d1 − tan(la)(y − ym) − (e0 + sl y) */ float g = Mathf.Lerp(0.25f, 1f, h1.z), k = Mathf.Tan(la) + sl * g; var n = new Vector3(h1.x - g * nx, k - g * ny, h1.z); float m = n.magnitude; if (!r.Clip(n / m, (d1 + Mathf.Tan(la) * ym - e0 * g + g * (n0 - nx * xc - ny * ym)) / m, RockSolid.Kind.Front)) return null; }
                                return r.f.Any(q => q.kind == RockSolid.Kind.Front) ? r : null;
                            }
                            Vector2 Seen(RockSolid r) { var q = r.f.Where(z => z.kind == RockSolid.Kind.Front).SelectMany(z => z.p).ToList(); return new Vector2(q.Max(z => z.x) - q.Min(z => z.x), q.Max(z => z.y) - Mathf.Max(0f, q.Min(z => z.y))); }
                            bool Small(RockSolid r) { var v = Seen(r); return Mathf.Min(v.x, v.y) < 10f; }
                            float Shift(bool back) { float u = R(0, 1); float v = layer == 0 ? R(-2f, 2f) : back ? R(-3.5f, -0.5f) : u < 0.03f && !f1 && !end ? R(-6f, -4f) : u < 0.17f ? R(1.2f, 3f) : u < 0.32f ? R(-3f, -1.2f) : R(-1.2f, 1.2f); return f1 ? Mathf.Max(v, -1f) : v; }
                            float yaw0 = R(-4f, 4f), tip0 = R(-0.06f, 0.045f), off0 = Shift(false); var parts = new List<(RockSolid old, RockSolid now)>(); /* 今回の岩：同じ割れ目で、ずれと回す角度だけを小さくする */ RockSolid Now(RockSolid cut0, float off, float yaw, float tip) => fit == null ? null : Cutout(cut0, fit.measure ? off * fit.shift / 3f : Mathf.Clamp(off * fit.shift / 3f, -fit.shift, fit.shift), yaw * fit.turn, tip * fit.turn, true);
                            // もう1回割るのは、どちらも細い破片にならないときだけ（なるときは、割らずに、1つのまま残す）
                            bool Split(Vector3 n, float d, bool back) { RockSolid a = cell.Copy(), b = cell.Copy(); if (!a.Clip(n, d, RockSolid.Kind.Cut) || !b.Clip(-n, -d, RockSolid.Kind.Cut)) return false; float o2 = Shift(back), y2 = R(-4f, 4f), t2 = R(-0.06f, 0.045f); var na = fit == null ? null : Now(a.Copy(), back ? o2 : off0, back ? y2 : yaw0, back ? t2 : tip0); var nb = fit == null ? null : Now(b.Copy(), back ? off0 : o2, back ? yaw0 : y2, back ? tip0 : t2); a = Cutout(a, back ? o2 : off0, back ? y2 : yaw0, back ? t2 : tip0); b = Cutout(b, back ? off0 : o2, back ? yaw0 : y2, back ? tip0 : t2); if (a == null || b == null) return false; if (Small(a) || Small(b)) { joined++; return false; } parts.Add((a, na)); parts.Add((b, nb)); return true; }
                            bool cut = false; if (layer > 0 && p > 26f && (c == 0 || c == nc - 1) && wave < 0.5f) { float sg = nc == 1 ? 0f : c == 0 ? -1f : 1f; var n = new Vector3(sg * R(0.05f, 0.35f), R(-0.16f, 0.16f), -1f).normalized; cut = Split(n, Vector3.Dot(n, new Vector3(xc, ym, p * R(0.30f, 0.62f))), true); }
                            if (!cut && layer > 0 && cw > 20f && yy - yB > 23f && R(0, 1) < 0.16f) { float g = Rad(R(30f, 60f) * (rng.Next(2) * 2 - 1)); var n = new Vector3(Mathf.Cos(g), Mathf.Sin(g), R(-0.15f, 0.15f)).normalized; cut = Split(n, Vector3.Dot(n, new Vector3(xc + R(-3f, 3f), ym + R(-3f, 3f), p)), false); }
                            if (!cut) { var now = fit == null ? null : Now(cell.Copy(), off0, yaw0, tip0); var r = Cutout(cell, off0, yaw0, tip0); if (r != null) parts.Add((r, now)); }
                            foreach (var (r, now0) in parts)
                            {
                                var now = now0; if (fit != null && now == null) { now = r.Copy(); lost++; }
                                void Add(RockSolid r) { r.deep = layer == 0; r.front = layer == 0 ? 0f : Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(p * 0.12f, p * 0.92f, r.f.Max(q => q.kind == RockSolid.Kind.Front || q.kind == RockSolid.Kind.Chip ? q.Mid.z + e0 + sl * q.Mid.y : -99f))); r.group = group; r.Move(at, t, o); rocks.Add(r); }
                                var v = Seen(r); if (Mathf.Sqrt(v.x * v.y) < Sliver) { thin++; if (now != null) { now.join = true; now.wear = 1f; now.lim = 4f; Add(now); } /* 試し5c：細い破片は、はぶかずに、となりの岩の一部として残す（穴をあけない） */ continue; }
                                var (zf, _) = Front(xc); zf -= e0 + sl * ym;
                                var ops = new List<(Vector3 n, float d, RockSolid.Kind k)>(); void Shave(RockSolid q) { foreach (var (n, d, k) in ops) { var keep = q.Copy(); if (!q.Clip(n, d, k) || !q.f.Any(z => z.kind == RockSolid.Kind.Front)) q.f = keep.f; } }
                                // 上の縁：草の乗る面を、外へ向けて2回傾け、丸くする。風に面した側ほど、大きく
                                if (f1 && layer > 0) { var hr = Vector3.Slerp(Vector3.forward, hn, 0.45f); float rr = Mathf.Lerp(0.45f, 1f, hn.z) * Mathf.Min((yy - yB) * 0.62f, layer == 2 ? R(4f, 7f) : R(6f, 10f) + 11f * Windward(wn) * open), zt = Front(xc).z - Eaten(yy); foreach (float th in layer == 2 ? new[] { R(28f, 40f) } : new[] { R(18f, 26f), R(44f, 54f) }) { var m = hr * Mathf.Sin(Rad(th)) + Vector3.up * Mathf.Cos(Rad(th)); ops.Add((m, Vector3.Dot(m, new Vector3(xc, y1, zt) - (hr + Vector3.up) * rr) + rr, RockSolid.Kind.Top)); } }
                                // 雨の溝：大きい割れ目の両がわを、上ほど広く、深く、そぎ落とす
                                foreach (int s in new[] { c - 1, c }) if (s == gi && s >= 0 && s < side.Count && ym > gEnd && !f1) { float g = Mathf.InverseLerp(gEnd, top, ym), w = Mathf.Lerp(2f, 8f, g), dp = Mathf.Lerp(3f, 9f, g), sg = s == c ? 1f : -1f; var sn = side[s].n * sg; float xs = (side[s].d - side[s].n.y * ym - side[s].n.z * zf) / side[s].n.x; var m = (sn * dp + hn * w).normalized; ops.Add((m, Vector3.Dot(m, new Vector3(xs, ym, Front(xs).z - e0 - sl * ym) - sn * w), RockSolid.Kind.Chip)); }
                                Shave(r);
                                // 角の丸み：場所で変える
                                float rad = R(2f, 3.6f) + 9f * wave + 9.5f * wind; if (f1) rad = Mathf.Min(rad, 2.6f); /* 草の縁が、列ごとに切れて見えないように */ r.Round(rng, rad, 4.5f, layer == 0 ? 0.5f : 0f); r.soft = Mathf.Clamp01(0.25f + 0.6f * Mathf.Max(wave, wind)); rounds.Add((wave > 0.45f ? "波の帯" : wind > 0.45f ? "上と風の側" : open < 0.3f ? "奥のへこみ" : "そのほか", Mathf.Min(rad, Mathf.Min(v.x, v.y) * 0.42f)));
                                if (fit == null) { Add(r); continue; }
                                if (!fit.round) ops.RemoveAll(q => q.k == RockSolid.Kind.Chip); Shave(now); if (fit.measure && fit.round) now.Round(new System.Random(rocks.Count), rad, 4.5f, layer == 0 ? 0.5f : 0f); now.soft = fit.round ? r.soft : 0f; now.wear = rad; now.wave = wave; now.lim = Mathf.Min(v.x, v.y) * 0.42f; now.rim = f1; Add(now);
                            }
                        }
                        if (end) break; un = ln; ud = ld; yy -= hh; f1 = false;
                    }
                }
                upN = dn; upD = dD; y = yb; first = false;
            }
        }

        /// <summary>
        /// 試し5c：全部の岩を置いたあとで、角の丸みを付ける。角の外がわに、となりの岩の面がどれだけ下にあるか（段の深さ）を調べ、丸みを、それより深くしない。
        /// だから、ぴったり付いた角は小さい丸みのまま、外へ出ている角（張り出しの角、上の縁、波の帯）だけが、侵食の大きい丸みになる。
        /// </summary>
        public void Settle()
        {
            if (fit == null || fit.measure || !fit.round) return; var rg = new System.Random(seed * 13 + 5); var src = rocks.Select(r => r.Copy()).ToArray(); float[] deep = { 0.7f, 1.6f, 3f, 5f, 8f, 12f };
            for (int i = 0; i < rocks.Count; i++)
            {
                var r = rocks[i]; if (r.foot) continue; var near = src.Where((q, j) => j != i && q.box.Intersects(new Bounds(r.box.center, r.box.size + Vector3.one * 24f))).ToArray(); bool In(Vector3 q) => near.Any(n => n.Inside(q, 0f));
                float Step(Vector3 u, Vector3 v, Vector3 a, Vector3 b) { float s = 99f; foreach (float g in new[] { 0.2f, 0.5f, 0.8f }) { var p = Vector3.Lerp(u, v, g) + b * 1.2f; float d = 99f; foreach (float k in deep) if (In(p - a * k)) { d = k; break; } s = Mathf.Min(s, d); } return s; }
                string zone = r.wave > 0.45f ? "波の帯" : r.wear > 6f ? "上と風の側" : r.deep ? "奥のへこみ" : "そのほか"; float small = fit.seam + fit.wave * r.wave;
                r.Wear(rg, (u, v, a, b) => { float s = Step(u, v, a, b), q = s >= 12f ? r.wear : Mathf.Min(r.wear, small + Mathf.Max(0f, s - 1.6f) * 0.8f); if (r.rim) q = Mathf.Min(q, 2.6f); q = Mathf.Min(q, r.lim); edges.Add((s >= 5f, zone, q)); return q; });
            }
        }

        /// <summary>海に落ちた岩：波で丸くなった形（つぶれた玉に接する面を、まんべんなく並べる）。</summary>
        void Boulder(Vector3 at, Vector3 t, Vector3 o, float r)
        {
            group++; var ax = new Vector3(R(1f, 1.3f), R(0.80f, 1.05f), R(0.85f, 1.1f)); var turn = Quaternion.Euler(0, R(0, 360f), 0); var s = RockSolid.Box(Vector3.one * -r * 1.5f, Vector3.one * r * 1.5f); foreach (var a in s.f) a.kind = RockSolid.Kind.Front;
            const int N = 20; for (int i = 0; i < N; i++) { float y = 1f - (i + 0.5f) * 1.45f / N, q = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), g = i * 2.39996f; var n = (new Vector3(Mathf.Cos(g) * q, y, Mathf.Sin(g) * q) + new Vector3(R(-0.3f, 0.3f), R(-0.2f, 0.2f), R(-0.3f, 0.3f))).normalized; s.Clip(turn * n, Vector3.Scale(n, ax).magnitude * r * R(0.86f, 1.04f), RockSolid.Kind.Front); }
            s.group = group; s.foot = true; s.soft = 0.85f; s.Move(at + Vector3.up * R(-r * 0.3f, 0f), t, o); rocks.Add(s);
        }
    }

    /// <summary>試し5b のシーン：試し5 の崖（形・絵・材質は、試し5 のファイルのまま）と、直した崖。離れた所に、種を変えた例を3つ。</summary>
    public static class CliffTrial5b
    {
        const float D = P.D, Up = P.Up; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T5b_Cliff.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T5b"; const string Tex = "Cape_T5b/cape_t5b_rock";
        public const int Seed = 71; static readonly int[] Seeds = { Seed, 69, 77, 67 }; public static readonly string[] Names = { "試し5 の崖", "直した崖", "種を変えた例 1", "種を変えた例 2", "種を変えた例 3" };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し5b 直した崖の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build(int samples = 5) { string s; using (new CapeSaveGuard()) s = Scene(samples); return s + "\n" + CapeSaveGuard.Last; }

        /// <summary>直した崖1つ：形（材質 0 岩、1 草、2 垂れる草）と絵。</summary>
        public static (PixelMeshBuilder b, RockSkin skin, CliffErosion cut) Make(int seed, string png, Vector2 grassUv, CliffErosion.Fit fit = null, Action<RockSkin> tune = null)
        {
            var Foot = CliffTrial5.Foot; var c = new CliffErosion(seed, Up - 0.25f, -8f, fit); Vector3 W(int i) => P.W(Foot[i]) / D; Vector3 Out(int i) { var t = Foot[i + 1] - Foot[i]; return P.Dir(new Vector2(t.y, -t.x).normalized); }
            c.Edge(W(0), W(1), Out(0), false, true); c.Edge(W(1), W(2), Out(1), true, false); var on = (Out(0) + Out(1)).normalized; c.Pillar(W(1) - on * 14f, Vector3.Cross(Vector3.up, on) * (Vector3.Dot(Vector3.Cross(Vector3.up, on), W(2) - W(0)) > 0 ? 1f : -1f), on, 88f, 48f, Up - 0.25f, 1, 1f); c.Settle();
            bool Covered(Vector3 q) { if (q.y < -1.5f) return true; if (q.y > Up - 1f) return false; var v = new Vector2(Vector3.Dot(q, P.R), Vector3.Dot(q, P.F)) / P.Person; return P.Inside(Foot, v) && P.EdgeDist(Foot, v) > 2f / P.Person; }
            // 濡れた帯：海面から 約0.2。上の端は、ゆるく上下させる
            float Wet(Vector3 q) { float a = Vector3.Dot(q, P.R), l = CliffErosion.WetTop + 5f * (Mathf.PerlinNoise(a * 0.045f + 11.3f, q.z * 0.03f + 4.7f) - 0.5f) + 3f * (Mathf.PerlinNoise(a * 0.21f + 3.1f, 8.2f) - 0.5f); return q.y < l ? 1f : q.y < l + 2f ? 0.55f : 0f; }
            var b = new PixelMeshBuilder(3); b.SetUvScale(1, grassUv); var skin = new RockSkin(seed * 7 + 1, 0.40f) { wet = Wet, crack = 0.86f, side = 0.80f, sliver = CliffErosion.Sliver, underFrom = 215f }; tune?.Invoke(skin); skin.Build(c.rocks, b, Covered, png); for (int i = 0; i < 2; i++) skin.Backing(b, W(i), W(i + 1), -6f, Up - 0.6f, Out(i)); CliffTrial5.Fringe(b, skin, seed, 8f); return (b, skin, c);
        }

        static string Scene(int samples)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); string log = "", TexDir = PixelAssetUtil.TextureFolder + "/Cape_T5b", MatDir = PixelAssetUtil.MaterialFolder + "/Cape_T5b";
            foreach (var f in new[] { Folder, TexDir, MatDir }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(f).Replace('\\', '/'), System.IO.Path.GetFileName(f));
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n); Mesh Old(string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"{CliffTrial5.Folder}/{n}_Mesh.asset") ?? throw new InvalidOperationException("試し5 の形がない：" + n);
            Material rock = Load("Cape1/M_Cape_Rock"), grass = Load("M_Grass"), fringe = Load("Cape1/M_Cape_Fringe"), fence = Load("Cape1/M_Cape_Wood"), sea = Load("M_Sea_SeaWater"), stone = Load("Cape1/M_Cape_QuayWall"), pave = Load("Cape1/M_Cape_Paving"); var gs = PixelAssetUtil.UvScaleFor(grass); var st = DetailHouse.Open(ScenePath);
            void Put(Transform root, string name, Mesh m, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            Put(null, "海の面", Old("海の面"), new[] { sea }, false); var cards = new List<(Vector3 p, K k, int v, float s, bool m)>();
            for (int i = 0; i < samples; i++)
            {
                var root = new GameObject(Names[i]).transform; root.position = CliffTrial5.Off(i); double t0 = sw.Elapsed.TotalSeconds; RockSkin skin;
                if (i == 0)
                {
                    // 試し5 の崖：形・絵・材質は、試し5 のファイルをそのまま使う。棚の場所だけ、同じ種で計算し直す（絵は、一時の所に書いて、消す）
                    const string tmp = "Logs/t5_tmp.png"; skin = CliffTrial5.Make(CliffTrial5.Seed, tmp, gs).skin; log += $"試し5 の崖：計算し直した絵が、試し5 のファイルと同じか {System.IO.File.ReadAllBytes(tmp).SequenceEqual(System.IO.File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape_T5/cape_t5_rock.png"))}\n"; System.IO.File.Delete(tmp); Put(root, "崖", Old("計算の崖"), new[] { Load("Cape_T5/M_Cape_T5_Rock"), grass, fringe });
                }
                else
                {
                    string tx = i == 1 ? Tex : $"{Tex}_s{i - 1}"; var (b, sk, cut) = Make(Seeds[i - 1], $"{PixelAssetUtil.TextureFolder}/{tx}.png", gs); skin = sk; double t1 = sw.Elapsed.TotalSeconds; AssetDatabase.ImportAsset($"{PixelAssetUtil.TextureFolder}/{tx}.png"); var m = CornerBuilder.Lit("Cape_T5b/M_Cape_T5b_Rock" + (i == 1 ? "" : "_s" + (i - 1)), tx + ".png", Color.white, 0.1f); var used = b.KeepUsed(new[] { m, grass, fringe }); Put(root, "崖", PixelAssetUtil.SaveMesh(b, $"{Folder}/{Names[i]}_Mesh.asset"), used); log += $"{Names[i]}（種 {Seeds[i - 1]}）：{Tell(sk, cut)}、形と絵を作る {t1 - t0:F2}秒\n";
                }
                Put(root, "上の草地", Old("上の草地"), new[] { grass }); Put(root, "うしろの壁", Old("うしろの壁"), new[] { rock }); Put(root, "足もとの台", Old("足もとの台"), new[] { pave, stone }); Put(root, "木の柵", Old("木の柵"), new[] { fence }); CliffTrial5.People(root);
                log += CliffTrial5.Scatter(cards, i, skin.ledges.Where(l => l.depth >= 6f && l.area >= 50f).Select(l => (l.p * D, l.n, l.depth)).ToList(), skin.shelf);
            }
            DensitySample.Cards(new GameObject("草と花").transform, cards); DetailHouse.Lights(st, new GameObject[0], new Transform[0]); var vs = Views(); DetailHouse.Finish(st, vs); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, vs); return $"{log}{gpu}\n全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }

        /// <summary>1つの崖の数（大きさ、細い破片、角の丸み）。</summary>
        public static string Tell(RockSkin skin, CliffErosion cut)
        {
            var s = Sizes(skin); string Q(string z) { var l = cut.rounds.Where(q => q.zone == z).Select(q => q.r).OrderBy(q => q).ToList(); return l.Count == 0 ? $"{z} なし" : $"{z} {l[l.Count / 10]:F1}・{l[l.Count / 2]:F1}・{l[l.Count * 9 / 10]:F1}（{l.Count}個）"; }
            return $"かたまり {cut.rocks.Count}（見える {skin.size.Count}）、張り出し {cut.pillars.Count} 幅 {cut.pillars.Min(v => v.x) / P.Person:F2}〜{cut.pillars.Max(v => v.x) / P.Person:F2} 出方 {cut.pillars.Min(v => v.y) / P.Person:F2}〜{cut.pillars.Max(v => v.y) / P.Person:F2}、大きさ {s}、割らずに残した {cut.joined}・はぶいた {cut.thin + skin.merged}、絵 {skin.charts}枚 1024×{skin.height}、となりが同じ原案 {skin.samePic}（切り出す所も同じ {skin.sameNext}）、角の丸み（ドット。10%・真ん中・90%）{Q("波の帯")} {Q("上と風の側")} {Q("奥のへこみ")} {Q("そのほか")}\n{skin.Tally}\n";
        }
        public static string Sizes(RockSkin skin) { var l = skin.size.Select(v => Mathf.Sqrt(v.x * v.y) / P.Person).OrderBy(v => v).ToList(); return $"{l[0]:F2}／{l[l.Count / 2]:F2}／{l[l.Count - 1]:F2}（5% {l[l.Count / 20]:F2}、95% {l[l.Count * 19 / 20]:F2}）、0.3〜0.8 の割合 {100f * l.Count(x => x >= 0.3f && x <= 0.8f) / l.Count:F0}%、0.15 より小さい物 {l.Count(x => x < 0.15f)}"; }

        /// <summary>視点：0〜12 は試し5 と同じ（0 試し5・1 直した崖、2・3 近く、4〜6 種を変えた例、7〜12 まわり）。13・14 足もと、15・16 上の縁（試し5、直した崖）。</summary>
        public static LookView[] Views()
        {
            var v = CliffTrial5.Views(Names).ToList(); foreach (var (n, at, h, dist, pitch) in new[] { ("足もと", new Vector2(-0.9f, -0.6f), 26f, 3.0f, 16f), ("上の縁", new Vector2(-1.2f, -0.3f), Up - 34f, 3.4f, 30f) }) for (int i = 0; i < 2; i++) v.Add(new LookView { name = Names[i] + " " + n, focus = P.W(at, h) + CliffTrial5.Off(i), yaw = P.Yaw, pitch = pitch, distance = dist, fov = 30f }); return v.ToArray();
        }
    }
}
