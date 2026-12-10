using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊A-4）：設計図。組む物と同じ数字（SeasideLayout・SeasideElevation・SeasidePlan）から描く。
    /// 1. 真上の図（1px＝1m）：海抜の色と等高線（1m おき、5m ごとに濃く、0m は太く）、川の水面、道（車道・歩道）、人の道（西岸の敷石・東岸の砂利・あぜ道）、
    ///    段3の山道（点線）、橋（赤）、交差点の種類（T字＝青、十字と信号＝赤）、建物の置き場（種類ごとの色）、段2〜3の敷地の印（白い点線）、畑、競技場の走路の下書き、増設の候補（黄の点線）。
    /// 2. 川の縦の断面（源 → 河口）。3. 森の丘 → 山の手の住宅 → 噴水広場 → 海岸通り → 砂浜 → 海の断面。
    /// 字は、あとで PowerShell で書き込む（Unity に字体を足さない）。字の位置は design_labels.txt。
    /// </summary>
    public static class SeasideDesign
    {
        public const int Px = 4; // 1マスの画素（1px＝1m）
        static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        static Color32 HeightColor(double m)
        {
            if (m < 0) { float t = Mathf.Clamp01((float)(-m / 6.0)); return Color32.Lerp(C(120, 175, 205), C(40, 80, 140), t); }
            (double h, Color32 c)[] k = { (0, C(236, 224, 176)), (2.5, C(214, 222, 160)), (5, C(176, 206, 128)), (8, C(150, 192, 110)), (12, C(120, 170, 92)), (20, C(96, 142, 74)), (30, C(120, 126, 86)), (45, C(150, 140, 120)) };
            for (int i = 0; i + 1 < k.Length; i++) if (m <= k[i + 1].h) return Color32.Lerp(k[i].c, k[i + 1].c, (float)((m - k[i].h) / (k[i + 1].h - k[i].h)));
            return k[k.Length - 1].c;
        }
        static void Save(string path, Color32[] px, int w, int h) { var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(px); File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); }
        static Color32[] Fill(int w, int h, Color32 c) { var p = new Color32[w * h]; for (int i = 0; i < p.Length; i++) p[i] = c; return p; }

        public static string Draw(string dir)
        {
            Directory.CreateDirectory(dir);
            SeasidePlan.Prepare(); var L = SeasidePlan.L; var E = SeasidePlan.E; var S = SeasidePlan.Shape; var B = SeasidePlan.B;
            var labels = new StringBuilder();
            int W = (int)(SeasideLayout.W * Px), H = (int)(SeasideLayout.H * Px);
            var hm = new double[W * H]; var px = new Color32[W * H];
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) hm[j * W + i] = E.Ground((i + 0.5) / Px, (j + 0.5) / Px);
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
                {
                    double x = (i + 0.5) / Px, z = (j + 0.5) / Px, h = hm[j * W + i]; var c = HeightColor(h);
                    double w = E.RiverWater(x, z); if (!double.IsNaN(w) && h < w) c = C(70, 130, 205);
                    if (i > 0 && j > 0)
                    {
                        double a = h, b = hm[j * W + i - 1], d = hm[(j - 1) * W + i];
                        for (int lv = -6; lv <= 60; lv++) if ((a - lv) * (b - lv) < 0 || (a - lv) * (d - lv) < 0) { c = Color32.Lerp(c, C(30, 30, 30), lv == 0 ? 0.9f : lv % 5 == 0 ? 0.55f : 0.22f); break; }
                    }
                    px[j * W + i] = c;
                }
            void Put(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }
            void Dot(Vector2 p, Color32 c, float r) { int ci = (int)(p.x * Px), cj = (int)(p.y * Px); int R = Mathf.CeilToInt(r); for (int dy = -R; dy <= R; dy++) for (int dx = -R; dx <= R; dx++) if (dx * dx + dy * dy <= r * r + 0.3f) Put(ci + dx, cj + dy, c); }
            void Seg(Vector2 a, Vector2 b, Color32 c, float r, float dash = 0)
            {
                float len = (b - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len * Px * 1.5f));
                for (int k = 0; k <= n; k++) { float t = (float)k / n; if (dash > 0 && ((int)(t * len / dash)) % 2 == 1) continue; Dot(Vector2.Lerp(a, b, t), c, r); }
            }
            void Poly(IList<Vector2> p, Color32 c, float r, float dash = 0, bool closed = false) { for (int i = 1; i < p.Count; i++) Seg(p[i - 1], p[i], c, r, dash); if (closed) Seg(p[p.Count - 1], p[0], c, r, dash); }
            void FillObb(ShapeOBB o, Color32 c)
            {
                var k = o.Corners(); float minx = k.Min(q => q.x), maxx = k.Max(q => q.x), minz = k.Min(q => q.y), maxz = k.Max(q => q.y);
                for (int j = (int)(minz * Px); j <= (int)(maxz * Px); j++) for (int i = (int)(minx * Px); i <= (int)(maxx * Px); i++) if (o.Contains(new Vector2((i + 0.5f) / Px, (j + 0.5f) / Px))) Put(i, j, c);
                Poly(k, C(30, 30, 30), 0.6f, 0, true);
            }
            void FillRect(float x0, float z0, float x1, float z1, Color32 c, Color32? edge = null, float dash = 0)
            {
                for (int j = (int)(z0 * Px); j < (int)(z1 * Px); j++) for (int i = (int)(x0 * Px); i < (int)(x1 * Px); i++) Put(i, j, c);
                if (edge.HasValue) Poly(new[] { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) }, edge.Value, 0.8f, dash, true);
            }
            int PX(double x) => (int)(x * Px); int PY(double z) => H - 1 - (int)(z * Px);
            void Lab(string t, double x, double z, string style = "n") => labels.AppendLine($"plan\t{PX(x)}\t{PY(z)}\t{style}\t{t}");

            // ---- 畑・敷地・駐車場 ----
            foreach (var f in SeasideLayout.Fields) { var c = f.kind == "soil" ? C(166, 128, 88) : C(150, 178, 98); FillRect((float)f.x0 / 4, (float)f.z0 / 4, (float)f.x1 / 4, (float)f.z1 / 4, c, C(90, 70, 40)); if (f.kind == "orchard") for (float x = (float)f.x0 / 4 + 1.5f; x < f.x1 / 4; x += 2.5f) for (float z = (float)f.z0 / 4 + 1.5f; z < f.z1 / 4; z += 2.5f) Dot(new Vector2(x, z), C(70, 120, 50), 2f); Lab(f.name, (f.x0 + f.x1) / 8 - 6, (f.z0 + f.z1) / 8, "s"); }
            foreach (var s in new[] { L.SiteOf("S11") }) FillRect((float)(s.pos.X - s.sx / 2), (float)(s.pos.Z - s.sz / 2), (float)(s.pos.X + s.sx / 2), (float)(s.pos.Z + s.sz / 2), C(96, 96, 100), C(240, 240, 240));
            { var sp = SeasideLayout.SeaParkingM; FillRect((float)(sp.c.X - sp.sx / 2) / 4, (float)(sp.c.Z - sp.sz / 2) / 4, (float)(sp.c.X + sp.sx / 2) / 4, (float)(sp.c.Z + sp.sz / 2) / 4, C(96, 96, 100), C(240, 240, 240)); Lab("海辺の駐車場★", sp.c.X / 4 + 5, sp.c.Z / 4, "s"); }
            { var pl = L.SiteOf("S07"); FillRect((float)(pl.pos.X - pl.sx / 2), (float)(pl.pos.Z - pl.sz / 2), (float)(pl.pos.X + pl.sx / 2), (float)(pl.pos.Z + pl.sz / 2), C(206, 190, 160), C(120, 100, 80)); }
            // 敷地の外形（学校・競技場）と、競技場の走路の下書き
            foreach (var id in new[] { "S01", "S03" }) { var s = L.SiteOf(id); Poly(new[] { new Vector2((float)(s.pos.X - s.sx / 2), (float)(s.pos.Z - s.sz / 2)), new Vector2((float)(s.pos.X + s.sx / 2), (float)(s.pos.Z - s.sz / 2)), new Vector2((float)(s.pos.X + s.sx / 2), (float)(s.pos.Z + s.sz / 2)), new Vector2((float)(s.pos.X - s.sx / 2), (float)(s.pos.Z + s.sz / 2)) }, C(250, 250, 250), 0.9f, 0, true); }
            foreach (var l in SeasidePlan.TrackLines()) Poly(l, C(250, 250, 250), 0.5f);
            // 段2〜3の敷地の印（白い点線）と、増設の候補（黄の点線）
            foreach (var id in SeasideLayout.MarkSites)
            {
                var s = L.SiteOf(id); var c = SeasidePlan.V(s.pos);
                if (s.sized) Poly(new[] { c + new Vector2((float)-s.sx / 2, (float)-s.sz / 2), c + new Vector2((float)s.sx / 2, (float)-s.sz / 2), c + new Vector2((float)s.sx / 2, (float)s.sz / 2), c + new Vector2((float)-s.sx / 2, (float)s.sz / 2) }, C(255, 255, 255), 0.8f, 1.0f, true);
                else { var ring = new List<Vector2>(); for (int i = 0; i <= 24; i++) { float t = i * Mathf.PI * 2 / 24; ring.Add(c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 1.0f); } Poly(ring, C(255, 255, 255), 0.8f); }
                Lab(s.name + "（段2〜3）", c.x + 2, c.y + 2, "s");
            }
            foreach (var lot in L.Lots)
            {
                float r = (float)lot.rotDeg * Mathf.Deg2Rad; var ax = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); var az = new Vector2(-ax.y, ax.x); var c = SeasidePlan.V(lot.center);
                var k = new[] { c + ax * (float)(lot.sx / 2) + az * (float)(lot.sz / 2), c - ax * (float)(lot.sx / 2) + az * (float)(lot.sz / 2), c - ax * (float)(lot.sx / 2) - az * (float)(lot.sz / 2), c + ax * (float)(lot.sx / 2) - az * (float)(lot.sz / 2) };
                Poly(k, C(240, 220, 60), 0.8f, 1.0f, true); Lab("増設の候補 " + lot.id, c.x - 4, c.y, "s");
            }
            // ---- 人の道（段1）と山道（段3。点線） ----
            foreach (var p in L.Paths)
            {
                var pts = p.pts.Select(SeasidePlan.V).ToList();
                if (!SeasideLayout.Stage1Path(p)) { Poly(pts, C(140, 70, 40), 0.7f, 1.2f); continue; }
                bool east = pts.Average(q => q.x) > 128 && p.id != "P07";
                var col = p.type == "farm_path" ? C(214, 196, 150) : east ? C(196, 180, 150) : C(186, 108, 78);
                Poly(pts, col, (float)p.width * Px * 0.5f);
            }
            // 海辺の遊歩道（★海岸の曲線を内へずらした線）
            {
                var prom = new List<Vector2>(); double total = E.CoastLength;
                for (double u = 0; u < total; u += 0.5) { var (q, inl) = E.CoastAt(u); var p = SeasidePlan.V(q + inl * ((SeasideElevation.WallTop + SeasideElevation.PromIn) * 0.5)); if (p.x > -2 && p.x < SeasideLayout.W + 2 && p.y > -2 && p.y < SeasideLayout.H + 2) prom.Add(p); }
                Poly(prom, C(222, 196, 140), 1.5f);
            }
            // ---- 道（歩道 → 車道） ----
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k];
                float band = r.HalfLane + Mathf.Max(r.Side(true), r.Side(false));
                for (float s = 0; s <= poly.Length; s += 0.12f) Dot(poly.At(s), C(196, 196, 192), band * Px);
            }
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k]; var col = r.kind == ShapeRoadKind.Main ? C(82, 82, 88) : C(112, 112, 118);
                for (float s = 0; s <= poly.Length; s += 0.12f) Dot(poly.At(s), col, r.HalfLane * Px);
            }
            // 橋（赤）
            foreach (var br in L.Bridges) Seg(SeasidePlan.V(br.a), SeasidePlan.V(br.b), C(215, 40, 40), (float)br.deckWidth * Px * 0.5f);
            // ---- 建物の置き場 ----
            foreach (var b in SeasidePlan.Buildings)
            {
                var col = b.kind == "西岸の住宅" ? C(196, 84, 66) : b.kind.StartsWith("東岸") ? C(46, 128, 122) : b.kind == "アパート" ? C(160, 70, 140) : b.kind == "店" ? C(214, 140, 40) : b.kind == "学校" ? C(74, 110, 160) : C(110, 110, 110);
                FillObb(b.box, col); Seg(b.door, b.door + b.front * 0.6f, C(255, 255, 255), 0.8f);
                if (b.lot == null) Lab(b.label.Split('（')[0], b.c.x + b.box.hx + 0.5, b.c.y, "s");
                else Lab(b.lot, b.c.x - 2, b.c.y - 3.2, "t");
            }
            // ---- 交差点の種類 ----
            for (int i = 0; i < S.nodes.Count; i++)
            {
                var nd = S.nodes[i]; if (nd.edge) continue;
                var ring = new List<Vector2>(); for (int q = 0; q <= 32; q++) { float t = q * Mathf.PI * 2 / 32; ring.Add(nd.p + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 3.2f); }
                var col = nd.signal ? C(225, 30, 30) : B.degree[i] == 1 ? C(250, 250, 250) : C(40, 90, 220);
                Poly(ring, col, 1.3f);
                Lab(nd.signal ? "十字路（信号）" : B.degree[i] == 1 ? "行き止まり" : "T字路", nd.p.x + 3.6, nd.p.y + (B.degree[i] == 1 ? -5.5 : 3.6), "b");
            }
            // バス停（★S10。噴水広場の東の生活道路）
            { var bs = SeasidePlan.V(L.SiteOf("S10").pos); FillRect(bs.x - 0.6f, bs.y - 0.6f, bs.x + 0.6f, bs.y + 0.6f, C(40, 90, 220), C(255, 255, 255)); Lab("バス停", bs.x + 1.5, bs.y - 1.5, "s"); }
            // 森の縁（緑の点線）
            { var fe = new List<Vector2>(); for (float x = 0; x <= SeasideLayout.W; x += 1f) fe.Add(new Vector2(x, (float)SeasideElevation.ForestEdge(x))); Poly(fe, C(30, 110, 40), 0.9f, 2.0f); }
            // ---- 字 ----
            Lab("海（0m）", 30, 30, "b"); Lab("砂浜・堤防・遊歩道（2.5m）", 8, 64, "b"); Lab("海岸通り（3.5〜3.8m）", 6, 98, "b");
            Lab("森の丘（森の縁 約 12m → 北の端 約 40m）", 60, 205, "b"); Lab("森の縁", 4, (float)SeasideElevation.ForestEdge(4) + 2, "s");
            Lab("学校（6.0m）", 6, 152, "b"); Lab("陸上競技場（4.6m。400m・4レーンの下書き）", 6, 132, "b");
            Lab("噴水広場（5.0m）", 87, 126, "b"); Lab("山の手（6.9〜7.3m）", 70, 150, "b"); Lab("登山口の駐車場（10m）", 92, 165, "b");
            Lab("東岸（4.2〜5.9m）", 150, 128, "b"); Lab("川（水面 27m → 0m）", 145, 175, "b"); Lab("河口", 100, 8, "b");
            Lab("車道の橋（海岸通り）", 104, 64, "b"); Lab("人だけが渡る橋", 120, 122, "b");
            for (int i = 0; i < E.Steps.Count; i++) { var p = E.PointAt(E.Steps[i].s); Lab("滝の位置（段3。落差 4m）", p.x + 3, p.z, "s"); }
            Save($"{dir}/plan.png", px, W, H);

            // ---- 川の縦の断面 ----
            {
                int w = 1600, h = 520; var p = Fill(w, h, C(250, 250, 250)); double Ls = E.MouthS + 10;
                double yMin = -3, yMax = 46; int X(double s) => (int)(80 + s / Ls * (w - 120)); int Y(double m) => (int)(40 + (m - yMin) / (yMax - yMin) * (h - 80));
                void P(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = c; }
                for (double m = Math.Ceiling(yMin); m <= yMax; m += 1) for (int i = 80; i < w - 40; i++) P(i, Y(m), (int)m % 5 == 0 ? C(195, 195, 195) : C(234, 234, 234));
                for (int i = 80; i < w - 40; i++) P(i, Y(0), C(40, 80, 160));
                for (int col = 80; col < w - 40; col++)
                {
                    double s = (col - 80) * Ls / (w - 120); var (wl, half) = E.At(s); var q = E.PointAt(s); var (dx, dz) = E.DirAt(s);
                    double bed = E.Ground(q.x, q.z);
                    double bl = E.Ground(q.x - dz * (half + 1), q.z + dx * (half + 1)), br = E.Ground(q.x + dz * (half + 1), q.z - dx * (half + 1));
                    double ll = E.Land(q.x - dz * 9, q.z + dx * 9), lr = E.Land(q.x + dz * 9, q.z - dx * 9);
                    for (int y = Y(yMin); y <= Y(bed); y++) P(col, y, C(150, 120, 90));
                    if (wl > bed) for (int y = Y(bed); y <= Y(wl); y++) P(col, y, C(80, 145, 215));
                    for (int t = -1; t <= 1; t++) { P(col, Y(bl) + t, C(30, 120, 30)); P(col, Y(br) + t, C(140, 170, 40)); P(col, Y(ll) + t, C(160, 160, 160)); P(col, Y(lr) + t, C(200, 200, 140)); }
                }
                foreach (var br in L.Bridges) { var (s, _, _, _, _) = E.Nearest((br.a.X + br.b.X) / 2, (br.a.Z + br.b.Z) / 2); double y0 = E.RoadLand((br.a.X + br.b.X) / 2, (br.a.Z + br.b.Z) / 2); for (int y = Y(y0 - 0.6); y <= Y(y0); y++) for (int t = -4; t <= 4; t++) P(X(s) + t, y, C(220, 30, 30)); labels.AppendLine($"profile\t{X(s) - 30}\t{h - 1 - Y(y0 + 2.5)}\tb\t{(br.foot ? "人の橋" : "車道の橋")}"); }
                foreach (var (s, kind) in E.Steps) { for (int y = Y(yMin); y < h - 20; y += 4) P(X(s), y, C(255, 140, 0)); labels.AppendLine($"profile\t{X(s) + 6}\t{h - 1 - Y(E.At(s).water + 9)}\tb\t{kind}"); }
                labels.AppendLine($"profile\t{X(E.TownReachS0)}\t{h - 1 - Y(14)}\tb\t← 街のそば（護岸と河川敷）→");
                labels.AppendLine($"profile\t{X(E.MouthS) - 60}\t{h - 1 - Y(5)}\tb\t河口（0m）");
                for (int m = 0; m <= 45; m += 5) labels.AppendLine($"profile\t20\t{h - 1 - Y(m) - 8}\ts\t{m}m");
                for (int k = 0; k <= 8; k++) { double s = Ls * k / 8; labels.AppendLine($"profile\t{X(s) - 14}\t{h - 24}\ts\t{s * 4:F0}m"); }
                labels.AppendLine($"profile\t90\t6\tb\t川の縦の断面（源 → 河口。横＝川に沿った距離、縦＝海抜。茶＝川底、青＝水面、緑＝岸、灰・黄＝左右 36m の土地）");
                Save($"{dir}/river_profile.png", p, w, h);
            }
            // ---- 森の丘 → 山の手 → 噴水広場 → 海岸通り → 砂浜 → 海 の断面 ----
            {
                var pts = new[] { new Vector2(330 / 4f, 900 / 4f), new Vector2(330 / 4f, 650 / 4f), new Vector2(304 / 4f, 580 / 4f), new Vector2(376 / 4f, 474 / 4f), new Vector2(366 / 4f, 294 / 4f), new Vector2(300 / 4f, 140 / 4f), new Vector2(270 / 4f, 60 / 4f) };
                var cum = new List<float> { 0 }; for (int i = 1; i < pts.Length; i++) cum.Add(cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]));
                Vector2 At(float d) { for (int i = 1; i < pts.Length; i++) if (cum[i] >= d) return Vector2.Lerp(pts[i - 1], pts[i], (d - cum[i - 1]) / (cum[i] - cum[i - 1])); return pts[pts.Length - 1]; }
                int w = 1600, h = 420; var p = Fill(w, h, C(250, 250, 250)); float Ltot = cum[cum.Count - 1];
                double lo = -4, hi = 44; int Y(double m) => (int)(30 + (m - lo) / (hi - lo) * (h - 60));
                void P(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = c; }
                for (double m = lo; m <= hi; m += 1) for (int i = 80; i < w - 40; i++) P(i, Y(m), (int)m % 5 == 0 ? C(200, 200, 200) : C(236, 236, 236));
                for (int col = 80; col < w - 40; col++)
                {
                    var q = At((col - 80) * Ltot / (w - 120)); double g = E.Ground(q.x, q.y); double ww = E.RiverWater(q.x, q.y);
                    for (int y = Y(lo); y <= Y(g); y++) P(col, y, C(150, 130, 100));
                    if (g < 0) for (int y = Y(g); y <= Y(0); y++) P(col, y, C(80, 145, 215));
                    if (!double.IsNaN(ww) && ww > g) for (int y = Y(g); y <= Y(ww); y++) P(col, y, C(80, 145, 215));
                    double road = SeasidePlan.RoadDist(q.x, q.y) <= 0 ? E.RoadLand(q.x, q.y) : double.NaN; if (!double.IsNaN(road)) for (int t = 0; t <= 2; t++) P(col, Y(road) + t, C(70, 70, 70));
                }
                string[] names = { "北の端（森の丘）", "森の縁・登山口", "山の手の住宅", "噴水広場", "信号の十字路（海岸通り）", "海辺の駐車場の南", "砂浜・海" };
                for (int i = 0; i < pts.Length; i++) { int x = 80 + (int)(cum[i] / Ltot * (w - 120)); for (int y = 30; y < h - 30; y += 3) P(x, y, C(255, 140, 0)); labels.AppendLine($"section\t{x + 4 - (i == pts.Length - 1 ? 150 : 0)}\t{h - 1 - Y(E.Ground(pts[i].x, pts[i].y) + 4)}\tb\t{names[i]}（{E.Ground(pts[i].x, pts[i].y):F1}m）"); }
                for (int m = 0; m <= 40; m += 5) labels.AppendLine($"section\t20\t{h - 1 - Y(m) - 8}\ts\t{m}m");
                labels.AppendLine($"section\t90\t6\tb\t森の丘 → 山の手 → 噴水広場 → 海岸通り → 砂浜 → 海 の断面（{Ltot * 4:F0}m。縦は −4〜44m、線は 1m おき。黒い線＝道の面）");
                Save($"{dir}/section.png", p, w, h);
            }
            File.WriteAllText($"{dir}/design_labels.txt", labels.ToString(), new UTF8Encoding(true));
            return Summary();
        }

        /// <summary>設計の数字のまとめ（報告に書く）。</summary>
        public static string Summary()
        {
            var L = SeasidePlan.L; var E = SeasidePlan.E; var S = SeasidePlan.Shape; var B = SeasidePlan.B; var sb = new StringBuilder();
            sb.AppendLine($"川：中心の線 {E.Length * 4:F0}m（河口まで {E.MouthS * 4:F0}m）。街のそば（護岸と河川敷） s {E.TownReachS0 * 4:F0}〜{E.TownReachS1 * 4:F0}m");
            foreach (var p in E.Profile) sb.AppendLine($"  s {p.s * 4,5:F0}m（z {E.PointAt(p.s).z * 4:F0}m）：水面 {p.water:F1}m、幅 {E.HalfAt(p.s) * 8:F1}m");
            foreach (var r in L.Roads.Concat(new[] { new SeasideLayout.Line { id = "R5", pts = SeasideLayout.SeaRoadM.Select(q => q * 0.25).ToList() } }))
            {
                double mx = 0; for (int i = 1; i < r.pts.Count; i++) { var a = r.pts[i - 1]; var b = r.pts[i]; double d = Vec2.Distance(a, b) * 4; if (d < 0.5) continue; mx = Math.Max(mx, Math.Abs(E.RoadLand(b.X, b.Z) - E.RoadLand(a.X, a.Z)) / d * 100); }
                double h0 = r.pts.Min(q => E.RoadLand(q.X, q.Z)), h1 = r.pts.Max(q => E.RoadLand(q.X, q.Z));
                sb.AppendLine($"道 {r.id}：長さ {r.Length * 4:F0}m、高さ {h0:F1}〜{h1:F1}m、坂の最大 {mx:F2}%");
            }
            int t3 = 0, x4 = 0, dead = 0; for (int i = 0; i < S.nodes.Count; i++) { if (S.nodes[i].edge) continue; if (B.degree[i] == 1) dead++; else if (B.degree[i] == 3) t3++; else if (B.degree[i] >= 4) x4++; }
            sb.AppendLine($"交差点：T字 {t3}、十字（信号）{x4}、行き止まり {dead}（駐車場の入口）、地図の端 {S.nodes.Count(n => n.edge)}");
            foreach (var g in SeasidePlan.Buildings.GroupBy(b => b.kind)) sb.AppendLine($"建物の置き場：{g.Key} {g.Count()}（{string.Join("・", g.GroupBy(b => b.prefab).Select(x => $"{x.Key}×{x.Count()}"))}）");
            foreach (var p in E.Pads.Take(5)) sb.AppendLine($"水平の台：{p.name} {p.level:F2}m");
            return sb.ToString();
        }
    }
}
