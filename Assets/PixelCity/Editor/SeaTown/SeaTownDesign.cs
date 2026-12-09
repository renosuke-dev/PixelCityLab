using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊A-2）：設計図。組む前に、海抜の関数（SeaElevation）から描く。
    /// 1. 標高の図（真上）：海面 0m を基準に高さを色で塗り、等高線（1m おき、5m ごとに濃く、0m は太く）。川の水面、道（灰色）、橋（赤）、街と学校の範囲（白い枠）、段（だいだい）。
    /// 2. 川の縦の断面：源から河口まで。横＝川に沿った距離、縦＝海抜。川底（茶）、水面（青）、左右の岸の地面（緑の線）、橋（赤）、段（だいだいの点線）。
    /// 3. 横の断面：川を横切る3か所（上流・街のそば・河口）、海岸を横切る1か所、森の丘から街を通って海までの1本。
    /// 字（説明）は、あとで PowerShell で書き込む（Unity に字体を足さない）。説明の位置は design_labels.txt に書く。
    /// </summary>
    public static class SeaTownDesign
    {
        public const float X0 = -100, X1 = 140, Z0 = -110, Z1 = 200; // 図の範囲（マス）
        public const int Px = 4;                                     // 1マスの画素

        public static Rect TownRect => Rect.MinMaxRect(0f, 0f, 37f, 36f);

        /// <summary>道（T2c の道の線。延ばした先も含む）が、川の中心の線を横切る所。中心、道の向き、橋の半分の長さ（川の幅＋岸の分を、斜めの分だけ延ばす）、橋の半幅。</summary>
        public static List<(Vector2 c, Vector2 dir, float halfLen, float halfWidth, int road)> Bridges(SeaElevation E, TownShapeBuilder.Built B)
        {
            var res = new List<(Vector2, Vector2, float, float, int)>();
            for (int k = 0; k < B.polys.Count; k++)
            {
                var poly = B.polys[k]; var r = B.L.roads[k];
                double prev = double.NaN; float sPrev = 0;
                for (float s = 0; s <= poly.Length; s += 0.1f)
                {
                    var p = poly.At(s); var (rs, d, _, _, _) = E.Nearest(p.x, p.y);
                    if (!double.IsNaN(prev) && Math.Sign(d) != Math.Sign(prev) && Math.Abs(d) < 5 && Math.Abs(prev) < 5)
                    {
                        float sc = sPrev + (s - sPrev) * (float)(Math.Abs(prev) / (Math.Abs(prev) + Math.Abs(d)));
                        var c = poly.At(sc); var dir = poly.Dir(sc); var (wd, half) = E.At(rs);
                        var (rx, rz) = E.DirAt(rs); float sin = Mathf.Abs(dir.x * (float)rz - dir.y * (float)rx); sin = Mathf.Max(0.35f, sin);
                        float width = r.HalfLane + Mathf.Max(r.Side(true), r.Side(false));
                        float cos = Mathf.Sqrt(Mathf.Max(0f, 1f - sin * sin));
                        float halfLen = ((float)half + (E.TownReach(rs) ? 0.12f : 2.0f) + 0.6f) / sin + width * cos / sin;
                        res.Add((c, dir, halfLen, width, k));
                    }
                    prev = d; sPrev = s;
                }
            }
            return res;
        }

        static Color32 HeightColor(double m)
        {
            if (m < 0) { float t = Mathf.Clamp01((float)(-m / 6.0)); return Color32.Lerp(new Color32(130, 180, 210, 255), new Color32(40, 80, 140, 255), t); }
            (double h, Color32 c)[] k = { (0, new Color32(232, 220, 170, 255)), (2, new Color32(205, 215, 150, 255)), (5, new Color32(165, 200, 120, 255)), (10, new Color32(125, 172, 92, 255)), (20, new Color32(96, 142, 74, 255)), (35, new Color32(128, 124, 86, 255)), (60, new Color32(160, 150, 130, 255)) };
            for (int i = 0; i + 1 < k.Length; i++) if (m <= k[i + 1].h) return Color32.Lerp(k[i].c, k[i + 1].c, (float)((m - k[i].h) / (k[i + 1].h - k[i].h)));
            return k[k.Length - 1].c;
        }
        static Color32[] Fill(int w, int h, Color32 c) { var p = new Color32[w * h]; for (int i = 0; i < p.Length; i++) p[i] = c; return p; }
        static void Put(Color32[] p, int w, int h, int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = c; }
        static void Save(string path, Color32[] px, int w, int h) { var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(px); File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); }

        public static string Draw(string dir)
        {
            Directory.CreateDirectory(dir);
            var E = new SeaElevation(); var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c()); var bridges = Bridges(E, B);
            var labels = new StringBuilder();
            int W = (int)((X1 - X0) * Px), H = (int)((Z1 - Z0) * Px);
            var hm = new double[W * H]; var px = new Color32[W * H];
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) hm[j * W + i] = E.Ground(X0 + (i + 0.5) / Px, Z0 + (j + 0.5) / Px);
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
                {
                    double x = X0 + (i + 0.5) / Px, z = Z0 + (j + 0.5) / Px, h = hm[j * W + i]; var c = HeightColor(h);
                    double w = E.RiverWater(x, z); if (!double.IsNaN(w) && h < w) c = new Color32(60, 120, 200, 255);
                    if (i > 0 && j > 0)
                    {
                        double a = h, b = hm[j * W + i - 1], d = hm[(j - 1) * W + i];
                        for (int lv = -6; lv <= 80; lv++) if ((a - lv) * (b - lv) < 0 || (a - lv) * (d - lv) < 0) { c = Color32.Lerp(c, new Color32(30, 30, 30, 255), lv == 0 ? 1f : lv % 5 == 0 ? 0.7f : 0.3f); break; }
                    }
                    px[j * W + i] = c;
                }
            void Dot(float x, float z, Color32 c, int r = 1) { int i = (int)((x - X0) * Px), j = (int)((z - Z0) * Px); for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) Put(px, W, H, i + dx, j + dy, c); }
            void LineW(Vector2 a, Vector2 b, Color32 c, int r = 0) { int n = Mathf.CeilToInt((b - a).magnitude * Px * 2); for (int k = 0; k <= n; k++) { var p = Vector2.Lerp(a, b, (float)k / Mathf.Max(1, n)); Dot(p.x, p.y, c, r); } }
            for (int k = 0; k < B.polys.Count; k++) { var poly = B.polys[k]; for (float s = 0; s + 0.25f <= poly.Length; s += 0.25f) LineW(poly.At(s), poly.At(s + 0.25f), new Color32(80, 80, 88, 255), 1); }
            foreach (var (c, d, half, width, _) in bridges) LineW(c - d * half, c + d * half, new Color32(220, 30, 30, 255), 2);
            var white = new Color32(255, 255, 255, 255);
            foreach (var rc in new[] { TownRect, Rect.MinMaxRect((float)E.SchoolX0, (float)E.SchoolZ0, (float)E.SchoolX1, (float)E.SchoolZ1) })
            { LineW(new Vector2(rc.xMin, rc.yMin), new Vector2(rc.xMax, rc.yMin), white); LineW(new Vector2(rc.xMax, rc.yMin), new Vector2(rc.xMax, rc.yMax), white); LineW(new Vector2(rc.xMax, rc.yMax), new Vector2(rc.xMin, rc.yMax), white); LineW(new Vector2(rc.xMin, rc.yMax), new Vector2(rc.xMin, rc.yMin), white); }
            foreach (var (s, kind) in E.Steps) { var p = E.PointAt(s); Dot((float)p.x, (float)p.z, new Color32(255, 140, 0, 255), 4); }
            int PX(double x) => (int)((x - X0) * Px); int PY(double z) => H - 1 - (int)((z - Z0) * Px); // 画像は上が北（Texture は下から）
            void Lab(string t, double x, double z) => labels.AppendLine($"elevation\t{PX(x)}\t{PY(z)}\t{t}");
            Lab("海（0m）", -60, -60); Lab("砂浜・堤防", -25, -12); Lab("街（3.5〜6m）", 8, 18); Lab("学校と運動場（+1m）", -24, 44);
            var mouth = E.PointAt(E.MouthS); Lab("河口", mouth.x - 18, mouth.z - 4);
            foreach (var (s, kind) in E.Steps) { var p = E.PointAt(s); Lab(kind.Split('（')[0], p.x + 4, p.z); }
            Lab("森の丘", 40, 120); Lab("いちばん遠い尾根", -40, 178); Lab("川（北東の谷から）", 98, 124);
            for (int i = 0; i < bridges.Count; i++) Lab($"橋{i + 1}", bridges[i].c.x + 3, bridges[i].c.y + 2);
            Save($"{dir}/elevation.png", px, W, H);

            // ---- 川の縦の断面 ----
            {
                int w = 1400, h = 520; var p = Fill(w, h, new Color32(250, 250, 250, 255)); double L = E.MouthS + 8;
                double yMin = -3, yMax = 26; int X(double s) => (int)(70 + s / L * (w - 100)); int Y(double m) => (int)(40 + (m - yMin) / (yMax - yMin) * (h - 80));
                for (double m = Math.Ceiling(yMin); m <= yMax; m += 1) for (int i = 70; i < w - 30; i++) Put(p, w, h, i, Y(m), (int)m % 5 == 0 ? new Color32(195, 195, 195, 255) : new Color32(232, 232, 232, 255));
                for (int i = 70; i < w - 30; i++) Put(p, w, h, i, Y(0), new Color32(40, 80, 160, 255));
                for (int col = 70; col < w - 30; col++)
                {
                    double s = (col - 70) * L / (w - 100); var (wl, half) = E.At(s); var q = E.PointAt(s); var (dx, dz) = E.DirAt(s);
                    double bed = E.Ground(q.x, q.z);
                    double bl = E.Ground(q.x - dz * (half + 3), q.z + dx * (half + 3)), br = E.Ground(q.x + dz * (half + 3), q.z - dx * (half + 3));
                    for (int y = Y(yMin); y <= Y(bed); y++) Put(p, w, h, col, y, new Color32(150, 120, 90, 255));
                    for (int y = Y(bed); y <= Y(wl); y++) Put(p, w, h, col, y, new Color32(80, 145, 215, 255));
                    for (int t = -1; t <= 1; t++) { Put(p, w, h, col, Y(bl) + t, new Color32(30, 120, 30, 255)); Put(p, w, h, col, Y(br) + t, new Color32(140, 170, 40, 255)); }
                }
                foreach (var (c, d, half, width, _) in bridges) { var (s, _, _, _, _) = E.Nearest(c.x, c.y); var (wl, _) = E.At(s); for (int y = Y(wl + 2.0); y <= Y(wl + 3.0); y++) for (int t = -3; t <= 3; t++) Put(p, w, h, X(s) + t, y, new Color32(220, 30, 30, 255)); labels.AppendLine($"profile\t{X(s) - 10}\t{h - 1 - Y(wl + 3.6)}\t橋"); }
                foreach (var (s, kind) in E.Steps) { for (int y = Y(yMin); y < h - 20; y += 4) Put(p, w, h, X(s), y, new Color32(255, 140, 0, 255)); labels.AppendLine($"profile\t{X(s) + 4}\t{h - 1 - Y(E.At(s).water + 4)}\t{kind}"); }
                labels.AppendLine($"profile\t{X(E.MouthS) - 30}\t{h - 1 - Y(3)}\t河口（0m）");
                labels.AppendLine($"profile\t{X(E.TownReachS0)}\t{h - 1 - Y(9)}\t← 街のそば（護岸）→");
                for (int m = 0; m <= 25; m += 5) labels.AppendLine($"profile\t20\t{h - 1 - Y(m) - 8}\t{m}m");
                for (int k = 0; k <= 6; k++) { double s = L * k / 6; labels.AppendLine($"profile\t{X(s) - 12}\t{h - 22}\t{s * 4:F0}m"); }
                Save($"{dir}/river_profile.png", p, w, h);
            }
            // ---- 横の断面 ----
            {
                var cuts = new List<(string name, Vector2 a, Vector2 b)>();
                foreach (var (name, s) in new[] { ("川を横切る：上流（森の中）", E.SAtZ(100)), ("川を横切る：街のそば", E.SAtZ(26)), ("川を横切る：河口の近く", E.MouthS - 8) })
                {
                    var q = E.PointAt(s); var (dx, dz) = E.DirAt(s); var n = new Vector2(-(float)dz, (float)dx);
                    cuts.Add((name, new Vector2((float)q.x, (float)q.z) - n * 18, new Vector2((float)q.x, (float)q.z) + n * 18));
                }
                cuts.Add(("海岸を横切る（海 → 砂浜 → 堤防 → 街）", new Vector2(-38, -32), new Vector2(-6, 0)));
                cuts.Add(("森の丘 → 街 → 海", new Vector2(40, 175), new Vector2(-45, -45)));
                int w = 1400, hh = 230; var all = new List<Color32[]>();
                for (int ci = 0; ci < cuts.Count; ci++)
                {
                    var (name, a, b) = cuts[ci]; var p = Fill(w, hh, new Color32(250, 250, 250, 255)); int N = w - 100;
                    var hs = new double[N]; var ws = new double[N];
                    for (int i = 0; i < N; i++) { var q = Vector2.Lerp(a, b, (float)i / (N - 1)); hs[i] = E.Ground(q.x, q.y); ws[i] = E.RiverWater(q.x, q.y); if (E.CoastDistance(q.x, q.y) < 0) ws[i] = Math.Max(double.IsNaN(ws[i]) ? 0 : ws[i], 0); }
                    double lo = Math.Floor(Math.Min(-3, hs.Min() - 1)), hi = Math.Ceiling(Math.Max(8, hs.Max() + 1)); int Y(double m) => (int)(24 + (m - lo) / (hi - lo) * (hh - 48));
                    double step = hi - lo > 30 ? 5 : 1;
                    for (double m = lo; m <= hi; m += step) for (int i = 70; i < w - 30; i++) Put(p, w, hh, i, Y(m), (int)m % 5 == 0 ? new Color32(200, 200, 200, 255) : new Color32(234, 234, 234, 255));
                    for (int i = 0; i < N; i++) { for (int y = Y(lo); y <= Y(hs[i]); y++) Put(p, w, hh, 70 + i, y, new Color32(150, 130, 100, 255)); if (!double.IsNaN(ws[i]) && ws[i] > hs[i]) for (int y = Y(hs[i]); y <= Y(ws[i]); y++) Put(p, w, hh, 70 + i, y, new Color32(80, 145, 215, 255)); }
                    for (int i = 70; i < w - 30; i++) Put(p, w, hh, i, Y(0), new Color32(40, 80, 160, 255));
                    int top = ci * hh; // 画像は上から順に並べる（1つめがいちばん上）
                    labels.AppendLine($"sections\t76\t{top + 4}\t{name}（{(b - a).magnitude * 4:F0}m、縦は {lo:F0}〜{hi:F0}m、線は {step:F0}m おき）");
                    all.Add(p);
                }
                var outp = new Color32[w * hh * all.Count]; for (int k = 0; k < all.Count; k++) Array.Copy(all[k], 0, outp, (all.Count - 1 - k) * w * hh, w * hh);
                Save($"{dir}/sections.png", outp, w, hh * all.Count);
            }
            File.WriteAllText($"{dir}/design_labels.txt", labels.ToString(), new UTF8Encoding(true));
            var sb = new StringBuilder();
            sb.AppendLine($"川：中心の線 {E.Length * 4:F0}m、河口まで {E.MouthS * 4:F0}m。段：{string.Join("、", E.Steps.Select(st => $"{st.kind} s {st.s * 4:F0}m"))}");
            foreach (var pr in E.Profile) sb.AppendLine($"  s {pr.s * 4,6:F0}m：水面 {pr.water:F1}m、幅 {pr.half * 8:F1}m");
            for (int i = 0; i < bridges.Count; i++) sb.AppendLine($"橋{i + 1}：{B.L.roads[bridges[i].road].name}、中心 ({bridges[i].c.x:F1}, {bridges[i].c.y:F1})、長さ {bridges[i].halfLen * 2 * 4:F0}m、幅 {bridges[i].halfWidth * 2 * 4:F1}m");
            sb.AppendLine($"街の範囲の地面：{E.Land(0, 0):F2}〜{E.Land(37, 36):F2}m（道の坂は最大 {MaxSlope(E):F2}%）");
            return sb.ToString();
        }

        /// <summary>街の範囲（道のある範囲の外へ 2 マス）の、土地の傾きのいちばん大きい値（%）。</summary>
        public static double MaxSlope(SeaElevation E)
        {
            double mx = 0;
            for (float x = -2; x <= 39; x += 0.5f) for (float z = -2; z <= 38; z += 0.5f)
                {
                    if (E.SchoolWeight(x, z) > 0.001) continue;
                    double gx = (E.Land(x + 0.25, z) - E.Land(x - 0.25, z)) / (0.5 * 4), gz = (E.Land(x, z + 0.25) - E.Land(x, z - 0.25)) / (0.5 * 4);
                    mx = Math.Max(mx, Math.Sqrt(gx * gx + gz * gz) * 100);
                }
            return mx;
        }
    }
}
