using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static PixelCity.EditorTools.VehicleForm;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊A2（車の描き込み）：形（断面の数字、窓の四隅、面の役割）は変えずに、面の役割ごとの絵を描き込む。
    /// - 塗装：上下の明暗（下ほど暗い）、肩の明るい線、プレスの線、車体の下の黒い帯、車輪のまわりの影、うすい色むら。
    /// - ガラス：ガラスの画素ごとに、形の上の位置から、決めた見る向きで車内へ光線を当て、座席・ハンドル・ダッシュボードなど
    ///   （Codex の原案の絵を、車内の決めた位置に立てた板）に当たればその色、当たらなければ、向こうの窓（明るい）・天井・内張り（暗い）。
    ///   その上にガラスの色と映り込み（ガラスの質感の絵）を重ね、縁の黒い帯（前後の窓は2〜3ドット）を付ける。
    /// - 部品の絵（給油口・フォグランプ・バンパー・ワイパー・カウル・車輪など）は、Codex の原案から作った絵（Parts）を、決めた位置に置く。
    /// </summary>
    public static class VehicleFormDetail
    {
        /// <summary>車内の板。view：SIDE＝横の窓から（x が一定の板。絵の左が車の前）、FRONT＝前の窓から（s が一定。絵の左が車の右）、BACK＝後ろの窓から（s が一定。絵の左が車の左）。</summary>
        public sealed class InItem
        {
            public string view, sprite; public float x, y, s, w, h; public int sw, sh; public float dark = 1f; public Color32? solid;
            public InItem(string view, string sprite, int sw, int sh, float x, float y, float s, float w, float h, float dark = 1f) { this.view = view; this.sprite = sprite; this.sw = sw; this.sh = sh; this.x = x; this.y = y; this.s = s; this.w = w; this.h = h; this.dark = dark; }
        }

        static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        static Color32 Mul(Color32 c, float k) => Composer.Mul(c, k);
        static float Luma(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // ================= 色むら（ゆっくり変わる値の雑音） =================
        static float Hash(int x, int y, int seed) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }
        public static float Noise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix, iy, seed), b = Hash(ix + 1, iy, seed), c = Hash(ix, iy + 1, seed), d = Hash(ix + 1, iy + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // ================= 塗装の明暗 =================
        /// <summary>区画を塗装で敷いたあと（汚れの前）に呼ぶ。上下の明暗・線・黒い帯・車輪のまわりの影・色むら。</summary>
        public static void Shade(Composer c, Body b, string pj)
        {
            var v = c.def; var r = c.R(b.region + pj); var rocker = Part("dt_rocker", 48, 8, C(0x24, 0x26, 0x2A));
            int seed = r.x * 7 + r.y * 13;
            float Var(float x, float y) => 1f + (Noise(x / 23f, y / 19f, seed) - 0.5f) * 0.10f + (Noise(x / 7f, y / 6f, seed + 5) - 0.5f) * 0.045f;
            if (pj == "SIDE_L" || pj == "SIDE_R")
            {
                var Sc = pj == "SIDE_L" ? (b.SL ?? b.S) : (b.SR ?? b.S);
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    float s = b.s0 + x + 0.5f;
                    float yb = ArchY(v, s, b.yb.At(s)), S = Mathf.Max(Sc.At(s), yb), rk = b.rocker.At(s), bt = b.bumperTop.At(s);
                    int yShoulder = Mathf.FloorToInt(S - b.shoulderDrop), yPress = Mathf.FloorToInt(bt + (S - b.shoulderDrop - bt) * 0.45f);
                    bool inArchZone = v.axles.Any(a => a.arch && Mathf.Abs(s - a.s) < (a.archR > 0 ? a.archR : a.r + 3f) + 3f);
                    for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                    {
                        var col = c.Get(r, x, y);
                        // 上下の明暗（ドット絵の車の塗り分け）：肩の下の明るい帯（3ドット）→ 上の面 → プレスの線（明暗の組）→ 下の面（下ほど暗い）
                        float k;
                        if (y > S + 1) k = 1f;
                        else if (y > yShoulder) k = 1.04f;
                        else if (y >= yShoulder - 2) k = y == yShoulder ? 1.32f : (y == yShoulder - 1 ? 1.18f : 1.07f);
                        else if (y >= yPress + 1) k = 0.98f - 0.04f * Mathf.Clamp01((yShoulder - 3 - y) / Mathf.Max(1f, yShoulder - 3 - yPress));
                        else if (inArchZone) k = 0.9f - 0.1f * Mathf.Clamp01((yPress - y) / Mathf.Max(1f, yPress - yb));
                        else if (y == yPress) k = 1.22f;
                        else if (y == yPress - 1) k = 0.62f;
                        else k = 0.84f - 0.14f * Mathf.Clamp01((yPress - 1 - y) / Mathf.Max(1f, yPress - 1 - yb));
                        k *= Var(x, y);
                        // 車輪のまわり：縁の暗い線と、張り出しの明るい線
                        foreach (var a in v.axles)
                        {
                            if (!a.arch) continue; float R = a.archR > 0 ? a.archR : a.r + 3f;
                            float d = Mathf.Sqrt((s - a.s) * (s - a.s) + (y + 0.5f - a.r) * (y + 0.5f - a.r));
                            if (d >= R - 0.5f && d < R + 1.2f) k *= 0.55f; else if (d >= R + 1.2f && d < R + 2.6f) k *= 1.08f;
                        }
                        col = Mul(col, k);
                        // 車体の下の黒い帯（ロッカーの保護材）
                        if (y >= yb - 1 && y < rk - 0.5f && y < S - 4) col = rocker.Wrap(x + r.x * 3, y - Mathf.FloorToInt(yb));
                        c.Set(r, x, y, col);
                    }
                }
            }
            else if (pj == "TOP")
            {
                float hwMax = v.W * 0.5f;
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    float s = b.s0 + x + 0.5f, hw = Mathf.Max(1f, b.hw.At(s) - b.shoulderIn);
                    for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                    {
                        float xc = y + 0.5f - hwMax, q = Mathf.Clamp01(Mathf.Abs(xc) / hw);
                        float k = (1.06f - 0.14f * q * q) * Var(x, y);
                        int edge = Mathf.FloorToInt(hw - Mathf.Abs(xc));
                        if (edge == 1) k *= 1.28f; else if (edge == 2) k *= 1.1f; else if (edge == 4) k *= 0.88f; // 肩の角の明るい線
                        c.Set(r, x, y, Mul(c.Get(r, x, y), k));
                    }
                }
            }
            else // FRONT・BACK
            {
                float sEnd = pj == "FRONT" ? b.s0 + 3f : b.s1 - 3f;
                float yb = b.yb.At(sEnd), S = b.S.At(sEnd), bt = b.bumperTop.At(pj == "FRONT" ? b.s0 : b.s1);
                int yTop = Mathf.FloorToInt(S) - 1, yBt = Mathf.RoundToInt(bt);
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                    for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                    {
                        float t = Mathf.Clamp01((y - yb) / Mathf.Max(1f, S - yb));
                        float k = (0.9f + 0.1f * t) * Var(x, y);
                        if (y == yTop) k *= 1.14f;
                        if (y == yBt) k *= 1.14f; else if (y == yBt - 1) k *= 0.78f; // バンパーの段
                        c.Set(r, x, y, Mul(c.Get(r, x, y), k));
                    }
            }
        }

        // ================= ガラスと、ガラスの奥の車内 =================
        /// <summary>見る向き（区画の名前から）。(x, y, s) の向き。</summary>
        static bool ViewOf(string region, float pitch, out Vector3 d, out string group)
        {
            float cp = Mathf.Cos(pitch * Mathf.Deg2Rad), sp = Mathf.Sin(pitch * Mathf.Deg2Rad);
            group = null; d = default;
            if (region == "WS") { d = new Vector3(0, -sp, cp); group = "FRONT"; }
            else if (region == "RW") { d = new Vector3(0, -sp, -cp); group = "BACK"; }
            else if (region.EndsWith("SIDE_L")) { d = new Vector3(cp, -sp, 0); group = "SIDE"; }
            else if (region.EndsWith("SIDE_R")) { d = new Vector3(-cp, -sp, 0); group = "SIDE"; }
            else return false;
            d.Normalize(); return true;
        }

        public static float SidePitch(Def v) => v.kind == "car_bus" ? 5f : 10f;

        /// <summary>車内の色（光線の先）。</summary>
        static Color32 Cast(Composer c, string group, Vector3 P, Vector3 d)
        {
            var v = c.def; float bestT = float.MaxValue; Color32 best = default; bool hit = false;
            foreach (var it in v.interior)
            {
                if (it.view != group) continue;
                float t; Vector3 H; float u, w;
                if (group == "SIDE") { if (Mathf.Abs(d.x) < 1e-4f) continue; t = (it.x - P.x) / d.x; if (t <= 0.5f || t >= bestT) continue; H = P + d * t; u = H.z - (it.s - it.w * 0.5f); }
                else { if (Mathf.Abs(d.z) < 1e-4f) continue; t = (it.s - P.z) / d.z; if (t <= 0.5f || t >= bestT) continue; H = P + d * t; u = group == "FRONT" ? (it.x + it.w * 0.5f) - H.x : H.x - (it.x - it.w * 0.5f); }
                w = H.y - (it.y - it.h * 0.5f);
                if (u < 0 || u >= it.w || w < 0 || w >= it.h) continue;
                Color32 col;
                if (it.solid.HasValue) col = it.solid.Value;
                else
                {
                    var img = Part(it.sprite, it.sw, it.sh, C(0x40, 0x42, 0x46));
                    col = img.At(Mathf.FloorToInt(u / it.w * img.w), Mathf.FloorToInt((it.h - w) / it.h * img.h));
                    if (col.a < 128) continue;
                }
                bestT = t; best = Mul(col, 0.72f * it.dark); hit = true;
            }
            if (hit) return best;
            return Background(c, group, P, d);
        }

        static Body BodyAt(Def v, float s) { foreach (var b in v.bodies) if (b.region != "BOX_" && s >= b.s0 && s <= b.s1) return b; return null; }

        /// <summary>何にも当たらないとき：向こうの窓（明るい）・天井（中くらい）・内張りや床（暗い）。</summary>
        static Color32 Background(Composer c, string group, Vector3 P, Vector3 d)
        {
            var v = c.def; var sky = C(168, 180, 192); var liner = C(96, 96, 94); var dark = C(30, 31, 34);
            if (group == "SIDE")
            {
                float t = -2f * P.x / d.x; if (t <= 0) return dark;
                var H = P + d * t; var b = BodyAt(v, H.z); if (b == null) return dark;
                bool farRight = H.x > 0; var gl = farRight ? b.glassR : b.glassL; var Sc = farRight ? (b.SR ?? b.S) : (b.SL ?? b.S);
                float S = Sc.At(H.z), G = b.G.At(H.z);
                bool inGlass = gl.Any(g => H.z > g.a + 1.5f && H.z < g.b - 1.5f);
                if (H.y > G - 0.5f) return liner;
                if (H.y > S + 1f && inGlass) return Mul(sky, 0.9f + 0.1f * Mathf.Clamp01((H.y - S) / Mathf.Max(1f, G - S)));
                return dark;
            }
            // 前の窓から：後ろの窓（または運転台の後ろの壁）へ。後ろの窓から：前の窓へ。
            var b0 = v.bodies[0];
            (float a, float b)? win = group == "FRONT" ? b0.rwin : b0.wshield;
            if (win.HasValue)
            {
                // 窓の面を、(s, y) の線分（下の端の点 → 上の端の点）で表し、光線と交わるか
                float sLo = group == "FRONT" ? win.Value.b : win.Value.a, sHi = group == "FRONT" ? win.Value.a : win.Value.b;
                var A = new Vector2(sLo, b0.S.At(sLo)); var B = new Vector2(sHi, b0.G.At(sHi));
                var o = new Vector2(P.z, P.y); var dir = new Vector2(d.z, d.y); var e = B - A;
                float den = dir.x * e.y - dir.y * e.x;
                if (Mathf.Abs(den) > 1e-5f)
                {
                    var ao = A - o; float tt = (ao.x * e.y - ao.y * e.x) / den, uu = (ao.x * dir.y - ao.y * dir.x) / den;
                    if (tt > 0 && uu > 0.06f && uu < 0.94f) return Mul(sky, 0.85f);
                    var H2 = o + dir * tt; if (tt > 0 && H2.y > B.y) return liner;
                }
            }
            // 運転台の後ろの小窓（トラック）：後ろの壁の高い所
            if (v.kind == "car_truck" && group == "FRONT")
            {
                float t = (b0.s1 - 2f - P.z) / d.z; var H = P + d * t;
                if (Mathf.Abs(H.x) < 30f && H.y > 108f && H.y < 126f) return Mul(sky, 0.8f);
                if (H.y > b0.G.At(b0.s1) - 1f) return liner;
                return C(44, 46, 50);
            }
            if (v.kind == "car_bus") return P.y + d.y * 60f > 150f ? Mul(liner, 1.1f) : C(58, 60, 64);
            return dark;
        }

        /// <summary>柱（黒い樹脂）と、ガラス（車内＋ガラスの色＋映り込み＋縁の黒い帯）。</summary>
        public static void GlassAndTrim(Composer c, Region r)
        {
            var v = c.def; int W = r.w + 2 * Region.Pad, H = r.h + 2 * Region.Pad;
            bool isWin = r.name == "WS" || r.name == "RW";
            bool hasView = ViewOf(r.name, isWin ? 12f : SidePitch(v), out var d, out var group);
            var tile = c.glassTile; var tm = tile.Mean(); float tml = Luma(tm);
            // 縁からの距離（ガラスでない画素から、1・2・3）
            var dist = new int[W * H];
            for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    if (!c.IsGlass(r, x, y) || c.IsTrim(r, x, y)) continue;
                    int dd = 4;
                    for (int k = 1; k <= 3 && dd == 4; k++)
                        for (int dy = -k; dy <= k && dd == 4; dy++) for (int dx = -k; dx <= k; dx++)
                                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) == k && !c.IsGlass(r, x + dx, y + dy) && !c.IsTrim(r, x + dx, y + dy)) { dd = k; break; }
                    dist[(y + Region.Pad) * W + x + Region.Pad] = dd;
                }
            // 前の窓の上の帯（日よけの色の帯）：列ごとのガラスのいちばん上
            var topY = new int[W]; for (int i = 0; i < W; i++) topY[i] = int.MinValue;
            for (int x = -Region.Pad; x < r.w + Region.Pad; x++) for (int y = -Region.Pad; y < r.h + Region.Pad; y++) if (c.IsGlass(r, x, y)) topY[x + Region.Pad] = y;
            for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    if (c.IsTrim(r, x, y)) { c.Set(r, x, y, c.resin.Mirror(x, y)); continue; }
                    if (!c.IsGlass(r, x, y)) continue;
                    int dd = dist[(y + Region.Pad) * W + x + Region.Pad];
                    var g = tile.Wrap(x, y); float gl = Luma(g);
                    Color32 inside = C(34, 35, 38);
                    if (hasView && c.GlassPos(r, x, y, out var P)) inside = Cast(c, group, P, d);
                    // 車内を、ガラスで暗くして、ガラスの色を重ねる
                    float rr = inside.r * 0.74f + g.r * 0.3f + 2f, gg = inside.g * 0.74f + g.g * 0.3f + 3f, bb = inside.b * 0.74f + g.b * 0.3f + 6f;
                    var col = new Color32((byte)Mathf.Clamp(rr, 0, 255), (byte)Mathf.Clamp(gg, 0, 255), (byte)Mathf.Clamp(bb, 0, 255), 255);
                    if (gl > tml + 16f) col = Composer.Lerp(col, Mul(g, 1.15f), 0.85f); // 映り込みの斜めの線（ガラスの質感の絵の明るい線）
                    else if (r.name != "WS" && topY[x + Region.Pad] != int.MinValue && y >= topY[x + Region.Pad] - 4 && y <= topY[x + Region.Pad] - 2) col = Composer.Lerp(col, C(0x8A, 0x9C, 0xB0), 0.35f); // 窓の上の端の、空の映り込みの帯（2〜3ドット）
                    if (r.name == "WS"&& topY[x + Region.Pad] != int.MinValue && y > topY[x + Region.Pad] - 6) col = Composer.Lerp(Mul(col, 0.72f), C(0x30, 0x44, 0x5A), 0.25f); // 上の帯
                    // 縁の黒い帯
                    var black = C(0x1A, 0x1C, 0x21);
                    if (dd == 1) col = black;
                    else if (isWin && dd == 2) col = Composer.Lerp(black, col, 0.15f);
                    else if (isWin && dd == 3 && ((x + y) & 1) == 0) col = Composer.Lerp(black, col, 0.35f); // 網点で消える
                    else if (!isWin && dd == 2) col = Mul(col, 0.8f);
                    c.Set(r, x, y, col);
                }
        }

        // ================= 部品の絵を置く道具 =================
        /// <summary>部品の絵を、区画の (x, y)（左下）から、w×h に合わせて置く（最も近い画素）。透明な所は描かない。</summary>
        public static void BlitScaled(Composer c, Region r, Img img, float x, float y, float w, float h, bool flipX = false, Func<Color32, Color32, Color32> blend = null)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), x1 = Mathf.CeilToInt(x + w), y1 = Mathf.CeilToInt(y + h);
            for (int py = y0; py < y1; py++) for (int px = x0; px < x1; px++)
                {
                    float u = (px + 0.5f - x) / w, vv = (py + 0.5f - y) / h; if (u < 0 || u >= 1 || vv < 0 || vv >= 1) continue;
                    int sx = Mathf.FloorToInt(u * img.w); if (flipX) sx = img.w - 1 - sx;
                    var col = img.At(sx, img.h - 1 - Mathf.FloorToInt(vv * img.h)); if (col.a < 128) continue;
                    c.Set(r, px, py, blend != null ? blend(c.Get(r, px, py), col) : col);
                }
        }

        /// <summary>上の区画（x＝長さ、y＝幅）へ、横長の絵を、絵の横＝車の幅の向きにして置く。絵の上が車の前。</summary>
        public static void BlitAcross(Composer c, Region r, Img img, float s0, float y0, float len, float wid, Func<Color32, Color32, Color32> blend = null)
        {
            for (int py = Mathf.FloorToInt(y0); py < Mathf.CeilToInt(y0 + wid); py++) for (int px = Mathf.FloorToInt(s0); px < Mathf.CeilToInt(s0 + len); px++)
                {
                    float u = (py + 0.5f - y0) / wid, vv = (px + 0.5f - s0) / len; if (u < 0 || u >= 1 || vv < 0 || vv >= 1) continue;
                    var col = img.At(Mathf.FloorToInt(u * img.w), Mathf.FloorToInt(vv * img.h)); if (col.a < 128) continue;
                    c.Set(r, px, py, blend != null ? blend(c.Get(r, px, py), col) : col);
                }
        }

        /// <summary>白に近い灰色で描いた部品（車体の色の板）を、車体の色に塗り替える。暗い所（継ぎ目、穴）はそのまま。</summary>
        public static Func<Color32, Color32, Color32> PaintTint(Color32 paint, Img img)
        {
            var mean = img.Mean(); float lm = Luma(mean);
            return (under, p) =>
            {
                float lp = Luma(p); int mx = Mathf.Max(p.r, Mathf.Max(p.g, p.b)), mn = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                if (lp < 150f || mx - mn > 28) return p;
                float k = lp / 226f; return Mul(Composer.Lerp(under, paint, 0.5f), k);
            };
        }

        /// <summary>扉や小窓の絵：ガラスの色の所は、下のガラス（車内の見える絵）を残し、枠だけを描く。</summary>
        public static Color32 KeepGlass(Color32 under, Color32 p) => (p.b > p.r + 10 && Luma(p) < 120f) ? under : p;

        /// <summary>車輪：絵の円を、区画の円に合わせて置く（外は暗い色のまま）。</summary>
        public static void Wheel(Composer c, Region r, Img img, float scale)
        {
            float R = r.w * 0.5f - 1f, cx = img.w * 0.5f, cy = img.h * 0.5f, ir = Mathf.Min(img.w, img.h) * 0.5f * scale;
            for (int y = -Region.Pad; y < r.h + Region.Pad; y++)
                for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                {
                    float dx = x + 0.5f - r.w * 0.5f, dy = y + 0.5f - r.h * 0.5f; if (Mathf.Sqrt(dx * dx + dy * dy) > R + 1f) continue;
                    var col = img.At(Mathf.FloorToInt(cx + dx / R * ir), Mathf.FloorToInt(cy - dy / R * ir));
                    if (col.a < 128) col = C(0x22, 0x23, 0x26);
                    c.Set(r, x, y, col);
                }
        }

        /// <summary>暗い枠（1ドット）で囲む。</summary>
        public static void Frame(Composer c, Region r, int x0, int y0, int x1, int y1, float k = 0.5f)
        {
            for (int x = x0; x <= x1; x++) { c.Set(r, x, y0, Mul(c.Get(r, x, y0), k)); c.Set(r, x, y1, Mul(c.Get(r, x, y1), k)); }
            for (int y = y0 + 1; y < y1; y++) { c.Set(r, x0, y, Mul(c.Get(r, x0, y), k)); c.Set(r, x1, y, Mul(c.Get(r, x1, y), k)); }
        }

        /// <summary>横の線（明るさを掛ける）。</summary>
        public static void HLine(Composer c, Region r, int x0, int x1, int y, float k) { for (int x = x0; x < x1; x++) if (!c.IsGlass(r, x, y)) c.Set(r, x, y, Mul(c.Get(r, x, y), k)); }
        public static void HLineColor(Composer c, Region r, int x0, int x1, int y, Color32 col) { for (int x = x0; x < x1; x++) if (!c.IsGlass(r, x, y)) c.Set(r, x, y, col); }

        /// <summary>窓の下のモール：横の窓のガラスの下の端に沿って、黒い樹脂（上）とめっき（下）の 2ドット。</summary>
        public static void BeltMolding(Composer c, Region r, bool chrome)
        {
            for (int x = -Region.Pad; x < r.w + Region.Pad; x++)
                for (int y = -Region.Pad + 1; y < r.h + Region.Pad; y++)
                {
                    if (!c.IsGlass(r, x, y) || c.IsGlass(r, x, y - 1) || c.IsTrim(r, x, y - 1)) continue;
                    c.Set(r, x, y - 1, C(0x22, 0x24, 0x28));
                    c.Set(r, x, y - 2, chrome ? C(0xB4, 0xBA, 0xC0) : C(0x2E, 0x30, 0x34));
                    c.Set(r, x, y - 3, Mul(c.Get(r, x, y - 3), 0.8f));
                }
        }
    }
}
