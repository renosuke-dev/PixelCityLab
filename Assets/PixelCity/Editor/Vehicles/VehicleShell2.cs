using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B（2026-12-08 描き込みと車と街の直し）：車の輪郭のギザギザを直す。前回の VehicleShell（_C2）は残し、別の名前（_C3…）で作る。
    /// 前回の原因（調べた結果。報告 塊B）：
    ///  ①輪郭（屋根の高さ・幅）を、絵の画素の列から1ドット単位で拾っていた（前後2列の平均だけ）→ 輪郭が階段状。
    ///  ②面の向きが四角形ごとに平ら（断面 3ドットおき）→ 帯ごとに明るさが変わり、横の縞に見える。
    ///  ③絵を、面の向きで選んでいた（横・上・前・後ろ）→ 肩やボンネットの縁で、図が帯ごとに入れ替わり、図に描かれた縁の線が帯になる。
    ///  ④横の図の貼り方が、形の高さと関係なく「高さ÷車の高さ」→ 形の屋根の高さと、絵の輪郭（縁の線）の高さが1〜2ドットずれ、縁の線が屋根の上や側面に出る。
    /// 直し方（3つの候補に共通）：
    ///  ・車体の範囲を、横の図で縦の幅が最大の35%以上ある列に限る（ドアミラーの腕などの細い出っ張りを除く。バン・トラック・バスの前の端が崩れた原因）。
    ///  ・横の図の貼り方を列ごとに合わせる（屋根の縁の10ドットだけ、形の高さ→絵の輪郭の高さへ写し直す）。
    ///  ・絵は面の場所で選ぶ（断面の横の段＝横の図、上の段＝上の図。前・後ろを強く向いた面だけ前・後ろの図）。
    ///  ・断面は2ドットおき、横6段・上6段。
    /// 候補：
    ///  A「曲線で決め直す」：輪郭を、12ドットおきの少ない点を通るなめらかな曲線（Catmull-Rom）で決める。面の向きはなめらか（折れ目 40°より大きい所だけ角）。
    ///  B「輪郭をならす」：絵から拾った輪郭の点を減らし（Douglas–Peucker、許す差1ドット）、角を2回切ってなめらかにする（Chaikin）。面の向きは四角形ごとに平ら。
    ///  C「面の向きを分ける」：B の形に、なめらかな面の向き。折れ目（となりの面との角度が 28°より大きい所：ボンネットの縁、窓の下の線、屋根の縁）だけ角にする。
    /// 絵の中は、前回と同じドット絵のまま（Point、1マス256ドット）。
    /// </summary>
    public static class VehicleShell2
    {
        public enum Outline { Spline, Simplify }
        public sealed class Opt
        {
            public Outline outline = Outline.Simplify;
            public bool smoothNormals;
            public float crease = 28f;
            public int step = 2, levels = 6, topSeg = 6;
            public string label = "";
        }
        public static Opt A => new Opt { outline = Outline.Spline, smoothNormals = true, crease = 40f, label = "A 曲線で決め直す" };
        public static Opt B => new Opt { outline = Outline.Simplify, smoothNormals = false, label = "B 輪郭をならす" };
        public static Opt C => new Opt { outline = Outline.Simplify, smoothNormals = true, crease = 28f, label = "C 面の向きを分ける" };

        const int Dpu = VehicleShell.Dpu;
        sealed class View { public int w, h; public bool[] on; public bool On(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && on[y * w + x]; }

        static View Load(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(file));
            var px = t.GetPixels32(); int w = t.width, h = t.height; UnityEngine.Object.DestroyImmediate(t);
            var on = new bool[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) on[y * w + x] = px[(h - 1 - y) * w + x].a > 128;
            return new View { w = w, h = h, on = on };
        }

        // ---- なめらかにする道具 ----
        static float[] MedianFilter(float[] a, int r)
        {
            var o = new float[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                if (float.IsNaN(a[i])) { o[i] = float.NaN; continue; }
                var win = new List<float>();
                for (int k = -r; k <= r; k++) { int j = i + k; if (j >= 0 && j < a.Length && !float.IsNaN(a[j])) win.Add(a[j]); }
                win.Sort(); o[i] = win[win.Count / 2];
            }
            return o;
        }

        /// <summary>vals[x0..x1] を、every おきの点を通る Catmull-Rom の曲線にする（両端の点は必ず通る）。</summary>
        static Func<float, float> Spline(float[] vals, int x0, int x1, int every)
        {
            var xs = new List<float>(); var ys = new List<float>();
            for (int x = x0; x < x1; x += every) { xs.Add(x); ys.Add(vals[x]); }
            xs.Add(x1); ys.Add(vals[x1]);
            return x =>
            {
                if (x <= xs[0]) return ys[0];
                if (x >= xs[^1]) return ys[^1];
                int i = 0; while (i + 1 < xs.Count && xs[i + 1] < x) i++;
                float t = (x - xs[i]) / (xs[i + 1] - xs[i]);
                float p0 = ys[Math.Max(0, i - 1)], p1 = ys[i], p2 = ys[i + 1], p3 = ys[Math.Min(ys.Count - 1, i + 2)];
                float t2 = t * t, t3 = t2 * t;
                return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
            };
        }

        /// <summary>vals[x0..x1] の点を Douglas–Peucker で減らし、Chaikin で角を切った折れ線にする。</summary>
        static Func<float, float> Simplify(float[] vals, int x0, int x1, float eps, int chaikin)
        {
            var pts = new List<Vector2>(); for (int x = x0; x <= x1; x++) pts.Add(new Vector2(x, vals[x]));
            var keep = new bool[pts.Count]; keep[0] = keep[^1] = true;
            void DP(int a, int b)
            {
                if (b <= a + 1) return;
                float best = -1f; int bi = -1; var pa = pts[a]; var pb = pts[b];
                for (int i = a + 1; i < b; i++)
                {
                    float d = Mathf.Abs(pts[i].y - Mathf.Lerp(pa.y, pb.y, (pts[i].x - pa.x) / (pb.x - pa.x)));
                    if (d > best) { best = d; bi = i; }
                }
                if (best > eps) { keep[bi] = true; DP(a, bi); DP(bi, b); }
            }
            DP(0, pts.Count - 1);
            var poly = pts.Where((p, i) => keep[i]).ToList();
            for (int it = 0; it < chaikin; it++)
            {
                var np = new List<Vector2> { poly[0] };
                for (int i = 0; i + 1 < poly.Count; i++)
                {
                    np.Add(Vector2.Lerp(poly[i], poly[i + 1], 0.25f));
                    np.Add(Vector2.Lerp(poly[i], poly[i + 1], 0.75f));
                }
                np.Add(poly[^1]); poly = np;
            }
            return x =>
            {
                if (x <= poly[0].x) return poly[0].y;
                if (x >= poly[^1].x) return poly[^1].y;
                int i = 0; while (i + 1 < poly.Count && poly[i + 1].x < x) i++;
                float t = (x - poly[i].x) / Mathf.Max(1e-4f, poly[i + 1].x - poly[i].x);
                return Mathf.Lerp(poly[i].y, poly[i + 1].y, t);
            };
        }

        static Func<float, float> Smooth(Opt o, float[] vals, int x0, int x1) =>
            o.outline == Outline.Spline ? Spline(MedianFilter(vals, 3), x0, x1, 12) : Simplify(MedianFilter(vals, 1), x0, x1, 1.0f, 2);

        /// <summary>車を作る。kind：絵の名前（car_sedan など。{kind}_c2_side.png ほか4枚）。tint：車体の色を変えた絵の頭（null なら元の絵）。</summary>
        public static string Build(string kind, string name, string tint, int tireRadiusDots, Opt o)
        {
            string pre = $"{VehicleShell.TexFolder}/{kind}_c2" + (tint != null ? "_" + tint : "");
            var side = Load(pre + "_side.png"); var top = Load(pre + "_top.png"); var front = Load(pre + "_front.png"); var back = Load(pre + "_back.png");
            float D = 1f / Dpu;
            float L = side.w * D, H = side.h * D;
            // ---- 横の図：列ごとの上の端・下の端 ----
            int[] topRow = new int[side.w], botRow = new int[side.w], runLen = new int[side.w];
            for (int x = 0; x < side.w; x++)
            {
                topRow[x] = -1; botRow[x] = -1;
                for (int y = 0; y < side.h; y++) if (side.On(x, y)) { if (topRow[x] < 0) topRow[x] = y; botRow[x] = y; }
            }
            // 2026-12-09 塊B：屋根の高さは、列の中の「車体の中ほどの行を含む、ひと続きの画素」の上の端から拾う
            // （トラックの前の端では、運転席の前に描かれたドアミラーが、バンパーと同じ列にあり、ミラーの上の端を屋根として拾っていた）
            var lowRun = new bool[side.w];
            {
                var tops = topRow.Where(t => t >= 0).OrderBy(t => t).ToList(); var bots = botRow.Where(t => t >= 0).OrderBy(t => t).ToList();
                int roofRow = tops[tops.Count / 4], sillRow0 = bots[bots.Count / 2];
                int refRow = sillRow0 - (sillRow0 - roofRow) / 4; // 車体の下の4分の1（バンパーの高さ）
                for (int x = 0; x < side.w; x++)
                {
                    if (topRow[x] < 0) continue;
                    int best = -1, bestTop = -1, bestLen = 0, bestBot = -1;
                    for (int y = 0; y < side.h;)
                    {
                        if (!side.On(x, y)) { y++; continue; }
                        int y0 = y; while (y < side.h && (side.On(x, y) || side.On(x, y + 1) || side.On(x, y + 2))) y++; // 2ドットまでのすき間はつなぐ
                        int d = refRow < y0 ? y0 - refRow : refRow >= y ? refRow - (y - 1) : 0;
                        if (best < 0 || d < best) { best = d; bestTop = y0; bestLen = y - y0; bestBot = y - 1; }
                    }
                    topRow[x] = bestTop; runLen[x] = bestLen; lowRun[x] = bestBot >= refRow; // 車体の下の部分まで届くひと続き
                }
            }
            // 車体の範囲：車体の下の部分まで届く列（バンパーを含む）か、ひと続きの縦の幅が最大の35%以上ある列。届かない細い物（ドアミラーとその腕）は除く
            int maxExt = 0; for (int x = 0; x < side.w; x++) if (topRow[x] >= 0) maxExt = Mathf.Max(maxExt, runLen[x]);
            int bx0 = -1, bx1 = -1;
            for (int x = 0; x < side.w; x++) if (topRow[x] >= 0 && (lowRun[x] || runLen[x] >= maxExt * 0.35f)) { if (bx0 < 0) bx0 = x; bx1 = x; }
            // タイヤ
            var wheels = new List<(float cx, float r)>();
            for (int x = bx0; x <= bx1;)
            {
                if (botRow[x] >= side.h - 2) { int xa = x; while (x <= bx1 && botRow[x] >= side.h - 2) x++; int xb = x - 1; if (xb - xa >= 4) wheels.Add(((xa + xb) * 0.5f, tireRadiusDots)); }
                else x++;
            }
            var mid = new List<int>();
            for (int x = bx0; x <= bx1; x++) if (wheels.All(wh => Mathf.Abs(x - wh.cx) > wh.r + 6)) mid.Add(botRow[x]);
            mid.Sort(); int sillRow = mid.Count > 0 ? mid[mid.Count / 2] : side.h - 10;
            float sillDots = side.h - 1 - sillRow;
            // 屋根の高さ（ドット、下から）：絵の輪郭（imgTop）と、なめらかにした形（geomTop）
            var imgTop = new float[side.w]; for (int x = 0; x < side.w; x++) imgTop[x] = topRow[x] >= 0 ? side.h - topRow[x] : float.NaN;
            var geomTop = Smooth(o, imgTop, bx0, bx1);
            // 下の端：敷居の高さとタイヤの切り欠き（計算）、前後の端はバンパーの下（なめらかに）
            var imgBot = new float[side.w]; for (int x = 0; x < side.w; x++) imgBot[x] = botRow[x] >= 0 && botRow[x] < side.h - 2 ? side.h - 1 - botRow[x] : sillDots;
            var botS = Smooth(o, imgBot, bx0, bx1);
            float Bottom(float xImg)
            {
                float b = Mathf.Max(sillDots, botS(xImg));
                foreach (var wh in wheels) { float rr = wh.r + 3f, dx = xImg - wh.cx; if (Mathf.Abs(dx) < rr) b = Mathf.Max(b, wh.r + Mathf.Sqrt(rr * rr - dx * dx)); }
                return b;
            }
            // ---- 上の図：列ごとの幅（ドアミラーを除く中央値）→ なめらかに ----
            var tc = new float[top.w]; var th = new float[top.w];
            {
                var y0s = new float[top.w]; var y1s = new float[top.w];
                for (int x = 0; x < top.w; x++) { int a = -1, c = -1; for (int y = 0; y < top.h; y++) if (top.On(x, y)) { if (a < 0) a = y; c = y; } y0s[x] = a; y1s[x] = c; }
                for (int x = 0; x < top.w; x++)
                {
                    var wa = new List<float>(); var wb = new List<float>();
                    for (int k = -7; k <= 7; k++) { int xx = x + k; if (xx < 0 || xx >= top.w || y0s[xx] < 0) continue; wa.Add(y0s[xx]); wb.Add(y1s[xx]); }
                    if (wa.Count == 0) { tc[x] = top.h * 0.5f; th[x] = 0f; continue; }
                    wa.Sort(); wb.Sort(); float a0 = Mathf.Max(wa[wa.Count / 2], y0s[x] < 0 ? wa[wa.Count / 2] : y0s[x]), a1 = Mathf.Min(wb[wb.Count / 2], y1s[x] < 0 ? wb[wb.Count / 2] : y1s[x]);
                    tc[x] = (a0 + a1 + 1f) * 0.5f; th[x] = Mathf.Max(0f, (a1 - a0 + 1f) * 0.5f);
                }
            }
            int TopCol(float xImg) => Mathf.Clamp(Mathf.RoundToInt(xImg * top.w / (float)side.w), 0, top.w - 1);
            var thSide = new float[side.w]; for (int x = 0; x < side.w; x++) thSide[x] = th[TopCol(x)];
            // ドアミラー：まわり（前後20列）の中央値より 6% 以上広い列は、中央値にする（トラックとバスのミラーが、横へ出ていた）
            {
                var wide = MedianFilter(thSide, 20);
                for (int x = 0; x < side.w; x++) if (!float.IsNaN(wide[x]) && thSide[x] > wide[x] * 1.06f) thSide[x] = wide[x];
            }
            var hwS = Smooth(o, thSide, bx0, bx1);
            // ---- 前の図：高さごとの幅の絞り → なめらかに ----
            (float[] fwm, float fmax, float fcen, float fhalf) Rows(View v)
            {
                var fw = new float[v.h]; var fcs = new float[v.h];
                for (int y = 0; y < v.h; y++) { int xa = -1, xb = -1; for (int x = 0; x < v.w; x++) if (v.On(x, y)) { if (xa < 0) xa = x; xb = x; } fw[y] = xa < 0 ? 0 : xb - xa + 1; fcs[y] = xa < 0 ? v.w * 0.5f : (xa + xb + 1) * 0.5f; }
                // 2026-12-09 塊B：ドアミラーの行を除く。車体の下の半分（下から55%）の幅の中央値を車体の幅とし、それより2%以上広い行は車体の幅にそろえる
                // （前回は、ミラーの行がいちばん広く、そこに合わせて絞りを決めたので、ミラーの高さだけ車体が外へ出っ張っていた）
                var lower = new List<float>(); for (int y = Mathf.RoundToInt(v.h * 0.45f); y < v.h; y++) if (fw[y] > 0) lower.Add(fw[y]);
                lower.Sort(); float body = lower.Count > 0 ? lower[lower.Count / 2] : 1f;
                for (int y = 0; y < v.h; y++) if (fw[y] > body * 1.02f) fw[y] = body * 1.02f;
                var m = new float[v.h];
                for (int y = 0; y < v.h; y++) { var win = new List<float>(); for (int k = -2; k <= 2; k++) if (y + k >= 0 && y + k < v.h) win.Add(fw[y + k]); win.Sort(); m[y] = win[win.Count / 2]; }
                int best = 0; for (int y = 1; y < v.h; y++) if (m[y] > m[best]) best = y;
                return (m, Mathf.Max(1f, m[best]), fcs[best], m[best] * 0.5f);
            }
            var fr = Rows(front); var bk = Rows(back);
            Func<float, float> Prof((float[] fwm, float fmax, float fcen, float fhalf) p, int h)
            {
                var raw = new float[h]; for (int r = 0; r < h; r++) raw[r] = Mathf.Clamp(p.fwm[r] / p.fmax, 0.3f, 1f);
                var s = Spline(raw, 0, h - 1, 6);
                return yDots => Mathf.Clamp(s(h - 1 - yDots / side.h * h), 0.3f, 1f);
            }
            var taperF = Prof(fr, front.h); var taperB = Prof(bk, back.h);
            float maxHw = 0f; for (int x = bx0; x <= bx1; x++) maxHw = Mathf.Max(maxHw, hwS(x));
            // 断面の幅：上の図の幅、前の図の幅、後ろの図の幅の、いちばん狭いもの（3つの輪郭の重なり。前の図と後ろの図は、車体の幅を上の図のいちばん広い所に合わせる）
            // 前回は「上の図の幅×前の図の絞り」で、トラックの荷台に運転席の絞りが掛かり、荷台の側面が波打っていた
            float HalfW(float xImg, float yDots) => Mathf.Min(Mathf.Max(1f, hwS(xImg)), maxHw * Mathf.Min(taperF(yDots), taperB(yDots)));

            // ---- 断面 ----
            int R = 2 * (o.levels + 1) + (o.topSeg - 1);
            var secs = new List<Vector3[]>(); var secX = new List<float>();
            for (float xImg = bx0 + 0.5f; ; xImg += o.step)
            {
                if (xImg > bx1 + 0.5f) xImg = bx1 + 0.5f;
                float z = L * 0.5f - xImg * D;
                float y0 = Bottom(xImg), y1 = Mathf.Max(y0 + 1f, geomTop(xImg));
                var pts = new Vector3[R]; int k = 0;
                for (int j = 0; j <= o.levels; j++) { float y = Mathf.Lerp(y0, y1, j / (float)o.levels); pts[k++] = new Vector3(-HalfW(xImg, y) * D, y * D, z); }
                float topHw = HalfW(xImg, y1);
                for (int j = 1; j < o.topSeg; j++) { float t = j / (float)o.topSeg; pts[k++] = new Vector3(Mathf.Lerp(-topHw, topHw, t) * 0.92f * D, y1 * D, z); }
                for (int j = o.levels; j >= 0; j--) { var p = pts[j]; pts[k++] = new Vector3(-p.x, p.y, z); }
                secs.Add(pts); secX.Add(xImg);
                if (xImg >= bx1 + 0.5f) break;
            }
            int S = secs.Count;
            // 面の向き（外向き）。2026-12-09 塊B：断面の点は、どの断面も同じ順（左の下 → 上 → 右の下）に並ぶので、四角形の点の順の外積で向きが決まる。
            // 前回は「車の中ほどの点から面の中心への向き」で表裏を決めていて、ボンネットの前の端などで、となりの面と表裏が食い違っていた（裏返った面）。
            // 全体の向きは、まん中の断面の屋根のまん中の面が上を向くように、1回だけ決める。
            var F = new Vector3[S - 1, R - 1]; float refSign = 1f;
            for (int s = 0; s + 1 < S; s++)
                for (int k = 0; k + 1 < R; k++)
                {
                    Vector3 a = secs[s + 1][k], bb = secs[s + 1][k + 1], c = secs[s][k + 1], d = secs[s][k];
                    var n = Vector3.Cross(bb - a, d - a); if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(c - bb, a - bb);
                    F[s, k] = n;
                }
            {
                var refN = F[(S - 1) / 2, o.levels + o.topSeg / 2];
                float sign = refN.y >= 0f ? 1f : -1f; refSign = sign;
                for (int s = 0; s + 1 < S; s++)
                    for (int k = 0; k + 1 < R; k++) { var n = F[s, k] * sign; F[s, k] = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up; }
            }
            float cosC = Mathf.Cos(o.crease * Mathf.Deg2Rad);
            Vector3 VN(int s, int k, Vector3 self)
            {
                var acc = Vector3.zero;
                for (int ds = -1; ds <= 0; ds++) for (int dk = -1; dk <= 0; dk++)
                {
                    int fs = s + ds, fk = k + dk; if (fs < 0 || fk < 0 || fs >= S - 1 || fk >= R - 1) continue;
                    var f = F[fs, fk]; if (Vector3.Dot(f, self) >= cosC) acc += f;
                }
                return acc.sqrMagnitude > 1e-12f ? acc.normalized : self;
            }
            // 絵の貼り方
            int sideA = o.levels, topA = o.levels + o.topSeg; // 段の番号 k：k < sideA は左の横、k < topA は上、ほかは右の横
            Vector2 UV(int sub, Vector3 p)
            {
                float xImg = (L * 0.5f - p.z) / D, yD = p.y / D;
                switch (sub)
                {
                    case 0:
                    {
                        int xi = Mathf.Clamp(Mathf.FloorToInt(xImg), 0, side.w - 1);
                        float gT = geomTop(xImg), iT = float.IsNaN(imgTop[xi]) ? gT : imgTop[xi], a = gT - 10f;
                        float yt = yD <= a ? yD : a + (yD - a) * (iT - a) / Mathf.Max(0.5f, gT - a);
                        return new Vector2(xImg / side.w, yt / side.h);
                    }
                    case 1: { int c = TopCol(xImg); float hw = Mathf.Max(0.5f, hwS(xImg)); return new Vector2(xImg / side.w, 1f - (tc[c] + (p.x / D) / hw * th[c]) / top.h); }
                    case 2: return new Vector2((fr.fcen - p.x / (maxHw * D) * fr.fhalf) / front.w, p.y / H);
                    default: return new Vector2((bk.fcen + p.x / (maxHw * D) * bk.fhalf) / back.w, p.y / H);
                }
            }
            int Pick(int k, Vector3 n)
            {
                if (Mathf.Abs(n.z) > 0.8f) return n.z > 0 ? 2 : 3;
                return k < sideA || k >= topA ? 0 : 1;
            }
            var b = new PixelMeshBuilder(5);
            // 表裏：点の並び（断面の輪の順）で一律に決める（rev＝並びを逆にする）。面ごとの判定はしない
            bool rev = refSign < 0f;
            void Q(int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3, Func<Vector3, Vector2> uv)
            {
                if (!rev) b.AddQuadOrdered(sub, p0, p1, p2, p3, uv(p0), uv(p1), uv(p2), uv(p3), n0, n1, n2, n3);
                else b.AddQuadOrdered(sub, p3, p2, p1, p0, uv(p3), uv(p2), uv(p1), uv(p0), n3, n2, n1, n0);
            }
            void T(int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n, Func<Vector3, Vector2> uv)
            {
                if (!rev) b.AddTriangleOrdered(sub, p0, p1, p2, uv(p0), uv(p1), uv(p2), n, n, n);
                else b.AddTriangleOrdered(sub, p2, p1, p0, uv(p2), uv(p1), uv(p0), n, n, n);
            }
            for (int s = 0; s + 1 < S; s++)
                for (int k = 0; k + 1 < R; k++)
                {
                    Vector3 a = secs[s + 1][k], bb = secs[s + 1][k + 1], c = secs[s][k + 1], d = secs[s][k];
                    var f = F[s, k]; int sub = Pick(k, f);
                    if (o.smoothNormals) Q(sub, a, bb, c, d, VN(s + 1, k, f), VN(s + 1, k + 1, f), VN(s, k + 1, f), VN(s, k, f), p => UV(sub, p));
                    else Q(sub, a, bb, c, d, f, f, f, f, p => UV(sub, p));
                }
            // 前と後ろのふた：断面の点を、中心からの扇でふさぐ。2026-12-09 塊B：最後の点から最初の点へ戻る三角形（下の辺）が抜けていて、
            // ふたの下の半分が三角形に切り抜かれていた。輪を閉じる（k の次は (k+1) % 点の数）。並びは、となりの側面と辺を逆にたどる向き
            void Cap(Vector3[] sec, bool isFront)
            {
                var c = sec.Aggregate(Vector3.zero, (acc, v) => acc + v) / sec.Length;
                int sub = isFront ? 2 : 3;
                for (int k = 0; k < sec.Length; k++)
                {
                    var p0 = sec[k]; var p1 = sec[(k + 1) % sec.Length];
                    if (isFront) T(sub, c, p0, p1, Vector3.forward, p => UV(sub, p)); else T(sub, c, p1, p0, Vector3.back, p => UV(sub, p));
                }
            }
            Cap(secs[0], true); Cap(secs[S - 1], false);
            // 底（2026-12-09 塊B）：断面の右下と左下を、となりの断面とつなぐ（前回は底が開いていた）。色はタイヤと同じ暗い色
            for (int s = 0; s + 1 < S; s++)
                Q(4, secs[s + 1][0], secs[s][0], secs[s][R - 1], secs[s + 1][R - 1], Vector3.down, Vector3.down, Vector3.down, Vector3.down, p => new Vector2(p.x, p.z));
            // タイヤ（前回と同じ）
            float tireW = 26 * D;
            foreach (var wh in wheels)
            {
                float z = L * 0.5f - wh.cx * D, r = wh.r * D, hwAt = hwS(wh.cx) * D;
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xo = sx * (hwAt - 2 * D), xi = xo - sx * tireW;
                    const int N = 16;
                    for (int i = 0; i < N; i++)
                    {
                        float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                        Vector3 P(float x, float ang) => new Vector3(x, r + Mathf.Sin(ang) * r, z + Mathf.Cos(ang) * r);
                        var c0 = new Vector3(xo, r, z); var e0 = P(xo, a0); var e1 = P(xo, a1);
                        b.AddTriangle(0, c0, e0, e1, UVSide(c0), UVSide(e0), UVSide(e1), new Vector3(sx, 0f, 0f));
                        var i0 = P(xi, a0); var i1 = P(xi, a1);
                        float am = (a0 + a1) * 0.5f; b.AddQuad(4, e0, e1, i1, i0, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector3(0f, Mathf.Sin(am), Mathf.Cos(am)));
                        // 内側の面（2026-12-09 塊B：タイヤも閉じた形にする）
                        var ci = new Vector3(xi, r, z); b.AddTriangle(4, ci, i0, i1, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.right, new Vector3(-sx, 0f, 0f));
                    }
                }
            }
            Vector2 UVSide(Vector3 p) => new Vector2((L * 0.5f - p.z) / D / side.w, p.y / D / side.h);
            if (!AssetDatabase.IsValidFolder(VehicleShell.MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Vehicles");
            var mats = new[]
            {
                Mat($"M_{name}_Side", pre + "_side.png"), Mat($"M_{name}_Top", pre + "_top.png"), Mat($"M_{name}_Front", pre + "_front.png"), Mat($"M_{name}_Back", pre + "_back.png"),
                CornerBuilder.Lit("M_C2_Tire", "Corner/paint_metal_c2.png", new Color32(0x26, 0x27, 0x2A, 0xFF), 0.1f),
            };
            var mesh = PixelAssetUtil.SaveMesh(b, $"{VehicleShell.MeshFolder}/{name}_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats);
            return $"{name}（{o.label}）：長さ {(bx1 - bx0 + 1) * D * 4f:F2}m（絵 {side.w}ドットのうち車体 {bx0}〜{bx1}）、断面 {S}、タイヤ {wheels.Count}、三角形 {mesh.triangles.Length / 3}";
        }

        /// <summary>2026-12-09 塊B：今の _C3 の車（候補A で広げた7つ）。絵の名前、Prefab の名前、色、タイヤの半径（ドット）。</summary>
        public static readonly (string kind, string name, string tint, int tire)[] C3Cars =
        {
            ("car_sedan", "Car01_C3_Red", "red", 19), ("car_sedan", "Car01_C3_Blue", "blue", 19), ("car_sedan", "Car01_C3_White", "white", 19), ("car_sedan", "Car01_C3_Silver", "silver", 19),
            ("car_van", "Van01_C3", null, 19), ("car_truck", "Truck01_C3", null, 22), ("car_bus", "Bus01_C3", null, 24),
        };

        [MenuItem("PixelCity/車/_C3 の車を作り直す（候補A。2026-12-09 形の直し）")]
        public static void MenuBuildC3() => Debug.Log("[PixelCity] " + BuildC3());

        public static string BuildC3()
        {
            var log = new List<string>();
            foreach (var c in C3Cars)
            {
                log.Add(Build(c.kind, c.name, c.tint, c.tire, A));
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{VehicleShell.MeshFolder}/{c.name}_Mesh.asset");
                log.Add("  点検：" + CheckMesh(mesh).Text);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public struct MeshCheck
        {
            public int triangles, shells, openEdges, nonManifoldEdges, flippedEdges, windingVsNormal, inwardShells;
            public string Text => $"三角形 {triangles}、閉じた形 {shells}、穴（開いた辺）{openEdges}、3枚以上の面が付く辺 {nonManifoldEdges}、向きが食い違う辺（裏返った面）{flippedEdges}、法線と表裏が逆の面 {windingVsNormal}、内向きの形 {inwardShells}";
        }

        /// <summary>
        /// メッシュの点検（2026-12-09 塊B）：同じ位置の頂点をつなぎ、辺ごとに付く面を数える。
        /// 穴＝面が1枚しか付かない辺、裏返った面＝となりの面と同じ向きに辺をたどる辺（表裏が食い違う）。
        /// あわせて、面の表裏（頂点の並び）と陰影の法線が逆の面、体積が負になる（内向きの）ひと続きの形を数える。
        /// </summary>
        public static MeshCheck CheckMesh(Mesh mesh)
        {
            var v = mesh.vertices; var nrm = mesh.normals;
            var id = new int[v.Length]; var map = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 100000f), Mathf.RoundToInt(v[i].y * 100000f), Mathf.RoundToInt(v[i].z * 100000f));
                if (!map.TryGetValue(key, out int w)) { w = map.Count; map[key] = w; }
                id[i] = w;
            }
            var tris = new List<int>(); for (int s = 0; s < mesh.subMeshCount; s++) tris.AddRange(mesh.GetTriangles(s));
            var edges = new Dictionary<(int, int), (int fwd, int back)>();
            var r = new MeshCheck { triangles = tris.Count / 3 };
            var parent = Enumerable.Range(0, map.Count).ToArray();
            int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
            for (int t = 0; t < tris.Count; t += 3)
            {
                int[] q = { id[tris[t]], id[tris[t + 1]], id[tris[t + 2]] };
                if (q[0] == q[1] || q[1] == q[2] || q[0] == q[2]) continue; // 潰れた面は数えない
                for (int e = 0; e < 3; e++)
                {
                    int a = q[e], b = q[(e + 1) % 3];
                    var k = a < b ? (a, b) : (b, a);
                    edges.TryGetValue(k, out var c);
                    if (a < b) c.fwd++; else c.back++;
                    edges[k] = c;
                    parent[Find(a)] = Find(b);
                }
                Vector3 p0 = v[tris[t]], p1 = v[tris[t + 1]], p2 = v[tris[t + 2]];
                var fn = Vector3.Cross(p1 - p0, p2 - p0);
                var vn = nrm[tris[t]] + nrm[tris[t + 1]] + nrm[tris[t + 2]];
                if (fn.sqrMagnitude > 1e-16f && Vector3.Dot(fn, vn) < 0f) r.windingVsNormal++;
            }
            foreach (var c in edges.Values)
            {
                int n = c.fwd + c.back;
                if (n == 1) r.openEdges++;
                else if (n > 2) r.nonManifoldEdges++;
                else if (c.fwd != 1) r.flippedEdges++;
            }
            var vol = new Dictionary<int, double>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 p0 = v[tris[t]], p1 = v[tris[t + 1]], p2 = v[tris[t + 2]];
                int root = Find(id[tris[t]]);
                vol.TryGetValue(root, out double acc);
                vol[root] = acc + Vector3.Dot(p0, Vector3.Cross(p1, p2)) / 6.0;
            }
            r.shells = vol.Count;
            // 表＝外積の向き（PixelMeshBuilder と同じ）。表が外を向いた閉じた形は、この和が正になる（Unity の立方体で確かめた）。負の形を内向きと数える
            r.inwardShells = vol.Values.Count(x => x < 0);
            return r;
        }

        static Material Mat(string name, string texPath)
        {
            string rel = texPath.Substring(PixelAssetUtil.TextureFolder.Length + 1);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null) PixelDensitySettings.Set(tex, Dpu);
            var m = CornerBuilder.Lit(name, rel, Color.white, 0.35f);
            m.SetFloat("_AlphaClip", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
