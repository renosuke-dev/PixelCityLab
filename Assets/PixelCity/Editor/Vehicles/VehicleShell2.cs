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
        /// <summary>2026-12-09 車の窓とミラー 塊A：前後の窓に貼る図（Auto＝窓の傾きが 45°以上なら前・後ろの図、それより寝ていれば上の図）。</summary>
        public enum WindowImage { Auto, FrontBack, Top }
        public sealed class Opt
        {
            public Outline outline = Outline.Simplify;
            public bool smoothNormals;
            public float crease = 28f;
            public int step = 2, levels = 6, topSeg = 6;
            public string label = "";
            // ---- 2026-12-09 車の窓とミラー 塊A ----
            /// <summary>窓の直し：横の面の傾きを maxIncline 度までにし（屋根の縁で横の図が引き伸ばされない）、屋根の帯（前の窓・屋根・後ろの窓）に貼る図を、面の向きではなく場所で決める。</summary>
            public bool cabin;
            public float maxIncline = 22f;
            public WindowImage window = WindowImage.Auto;
            /// <summary>屋根の上の設備（バスの冷房の箱）を、屋根の高さから外し、別の箱として置く。</summary>
            public bool roofBox;
            /// <summary>ドアミラー（別の部品。子 "ドアミラー"）。null なら付けない（子があれば消す）。</summary>
            public MirrorSpec mirror;
        }

        /// <summary>
        /// ドアミラーの形（ドット。1マス256ドット）。位置は絵から求める（前後：上の図でミラーが車体の外へ出ている列、高さ：前の図でミラーが車体の外へ出ている行の中ほど）。
        /// h・w・d：鏡の箱の高さ・外への幅・前後の奥行き、arm：車体から箱までの腕の長さ、armH：腕の太さ、hang：腕を箱の上から出す（バス）。
        /// </summary>
        public sealed class MirrorSpec
        {
            public float h = 9f, w = 12f, d = 6f, arm = 3f, armH = 3f;
            public bool hang;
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
            // 2026-12-09 車の窓とミラー 塊A：屋根の上の設備（バスの冷房の箱）。屋根の高さ（車体の列の高さの中央値）より 3ドット以上高い、ひと続きの列を設備とし、
            // 車体の屋根の高さからは外す（前回は、設備の高さを屋根として拾い、屋根のまん中が大きく盛り上がっていた）。設備は別の箱として置く
            var equip = new List<(int a, int b)>(); float plateau = float.NaN;
            var imgTopEq = imgTop;
            if (o.roofBox)
            {
                var hs = new List<float>(); for (int x = bx0; x <= bx1; x++) if (!float.IsNaN(imgTop[x])) hs.Add(imgTop[x]);
                hs.Sort(); plateau = hs[hs.Count / 2];
                imgTop = (float[])imgTop.Clone();
                for (int x = bx0; x <= bx1;)
                {
                    if (!float.IsNaN(imgTop[x]) && imgTop[x] > plateau + 3f)
                    {
                        int a = x; while (a - 1 >= bx0 && !float.IsNaN(imgTop[a - 1]) && imgTop[a - 1] > plateau + 1f) a--;
                        while (x <= bx1 && !float.IsNaN(imgTop[x]) && imgTop[x] > plateau + 1f) x++;
                        if (x - a >= 8) { equip.Add((a, x - 1)); for (int k = a; k < x; k++) imgTop[k] = plateau; }
                    }
                    else x++;
                }
                // 6列までのすき間（設備の輪郭のくぼみ）でつながる物は、1つの設備にまとめる
                for (int i = equip.Count - 1; i > 0; i--)
                    if (equip[i].a - equip[i - 1].b <= 7) { equip[i - 1] = (equip[i - 1].a, equip[i].b); equip.RemoveAt(i); }
            }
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

            // ---- 2026-12-09 車の窓とミラー 塊A：前の窓と後ろの窓の範囲（横の図の、なめらかにした屋根の線から） ----
            // 前の窓：前から見て、屋根の線が「いちばん高い所の 75%」に届き、傾きがゆるくなる所（屋根の始まり xWt）と、そこから前へ、傾きが 0.25 より急な間（xWb まで）。
            // 後ろの窓：後ろから同じように（xRt・xRb）。傾き（水平からの角度）が 45°以上なら前・後ろの図、寝ていれば上の図を貼る（Auto）。
            float xWb = bx0, xWt = bx0, xRt = bx1, xRb = bx1, angF = 90f, angB = 90f; bool frontWin = true, backWin = true;
            if (o.cabin)
            {
                float maxTop = 0f; for (int x = bx0; x <= bx1; x++) maxTop = Mathf.Max(maxTop, geomTop(x));
                float Slope(float x) => (geomTop(Mathf.Min(bx1, x + 2f)) - geomTop(Mathf.Max(bx0, x - 2f))) / Mathf.Max(1f, Mathf.Min(bx1, x + 2f) - Mathf.Max(bx0, x - 2f));
                int xt = bx0; while (xt < bx1 && !(geomTop(xt) >= 0.75f * maxTop && Slope(xt) < 0.25f)) xt++;
                int xb = xt; while (xb > bx0 && Slope(xb - 1) >= 0.25f) xb--;
                int rt = bx1; while (rt > bx0 && !(geomTop(rt) >= 0.75f * maxTop && Slope(rt) > -0.25f)) rt--;
                int rb = rt; while (rb < bx1 && Slope(rb + 1) <= -0.25f) rb++;
                xWb = xb; xWt = xt; xRt = rt; xRb = rb;
                angF = Mathf.Atan2(geomTop(xWt) - geomTop(xWb), Mathf.Max(0.5f, xWt - xWb)) * Mathf.Rad2Deg;
                angB = Mathf.Atan2(geomTop(xRt) - geomTop(xRb), Mathf.Max(0.5f, xRb - xRt)) * Mathf.Rad2Deg;
                frontWin = o.window == WindowImage.FrontBack || (o.window == WindowImage.Auto && angF >= 45f);
                backWin = o.window == WindowImage.FrontBack || (o.window == WindowImage.Auto && angB >= 45f);
            }
            // 前の図・後ろの図の行ごとの車体の幅の半分（ミラーの行は車体の幅にそろえる）。前の窓・後ろの窓を前・後ろの図で貼るとき、帯の端を絵の輪郭に合わせるため
            float[] RowHalf(View v, float body)
            {
                var hh = new float[v.h];
                for (int y = 0; y < v.h; y++) { int xa = -1, xb2 = -1; for (int x = 0; x < v.w; x++) if (v.On(x, y)) { if (xa < 0) xa = x; xb2 = x; } hh[y] = xa < 0 ? 0f : Mathf.Min(xb2 - xa + 1, body) * 0.5f; }
                // 行ごとの幅は、絵の輪郭の階段そのもの。前後 4行の平均にして、柱の線をなめらかにする（そのままでは、柱がジグザグに写った）
                var sm = new float[v.h];
                for (int y = 0; y < v.h; y++) { if (hh[y] <= 0f) continue; float s = 0f; int n = 0; for (int k = -4; k <= 4; k++) { int yy = y + k; if (yy >= 0 && yy < v.h && hh[yy] > 0f) { s += hh[yy]; n++; } } sm[y] = s / n; }
                return sm;
            }
            var frRowHalf = RowHalf(front, fr.fhalf * 2f); var bkRowHalf = RowHalf(back, bk.fhalf * 2f);
            float tanI = Mathf.Tan(o.maxIncline * Mathf.Deg2Rad);
            // ガラスの画素（色の付いていない元の絵で調べる。色違いの乗用車も同じ形）：青みがあり（青 > 赤＋10、青 ≥ 緑−6）、暗い縁の線ではない
            string basePre = $"{VehicleShell.TexFolder}/{kind}_c2";
            var topCol = LoadColors(basePre + "_top.png", out int tcw, out int tch);
            bool Glass(Color32 c) => c.a > 128 && c.b > c.r + 10 && c.b >= c.g - 6 && 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > 45f;
            // （試して取りやめた案：横の図の、前の窓・後ろの窓の範囲で、角から柱の色の行までを柱の色で埋める。列ごとに柱の色が違い、縦の筋になった）
            // 前の図・後ろの図のガラスの上の端の高さ（ドット、下から）：前の窓を前の図で貼るのは、帯の高さがここまでの所だけ（屋根の縁の暗い線を、屋根の帯に引き伸ばさない）
            float GlassTop(string file)
            {
                var col = LoadColors(file, out int w, out int h);
                for (int y = 0; y < h; y++) { int n = 0, m = 0; for (int x = Mathf.RoundToInt(w * 0.2f); x < Mathf.RoundToInt(w * 0.8f); x++) { m++; if (Glass(col[y * w + x])) n++; } if (n >= m * 0.3f) return h - y; }
                return h;
            }
            float glassTopF = o.cabin ? GlassTop(basePre + "_front.png") : 0f, glassTopB = o.cabin ? GlassTop(basePre + "_back.png") : 0f;
            // 上の図：屋根の列で、横の窓のガラスの帯の内側の端（屋根の縁の絵）の、中心からの距離（上の図の画素）
            float roofDrawnHalf = float.NaN;
            if (o.cabin && tcw == top.w)
            {
                var halves = new List<float>();
                for (float xs = xWt + 4; xs <= xRt - 4; xs += 1f)
                {
                    int c = TopCol(xs); float cen = tc[c] - 0.5f;
                    foreach (int dir in new[] { 1, -1 })
                    {
                        int y = dir > 0 ? 0 : tch - 1; while (y >= 0 && y < tch && topCol[y * tcw + c].a < 128) y += dir;
                        int steps = 0; while (y >= 0 && y < tch && !Glass(topCol[y * tcw + c]) && steps < 6) { y += dir; steps++; }
                        if (steps >= 6) continue;
                        int gl = 0; while (y >= 0 && y < tch && Glass(topCol[y * tcw + c])) { y += dir; gl++; }
                        if (gl < 2) continue;
                        halves.Add(Mathf.Abs(y - cen));
                    }
                }
                halves.Sort(); if (halves.Count > 4) roofDrawnHalf = halves[halves.Count / 2];
            }
            // 上の図を屋根の帯に貼る倍率：屋根の帯の端が、上の図の屋根の縁の絵に来るようにする（前の窓・後ろの窓の範囲で 1 からなめらかに変える。ボンネットとトランクは 1）
            float sRoof = 1f;
            float TopScale(float x)
            {
                if (!o.cabin || sRoof == 1f) return 1f;
                if (x <= xWb || x >= xRb) return 1f;
                if (x < xWt) return Mathf.Lerp(1f, sRoof, (x - xWb) / Mathf.Max(1f, xWt - xWb));
                if (x > xRt) return Mathf.Lerp(sRoof, 1f, (x - xRt) / Mathf.Max(1f, xRb - xRt));
                return sRoof;
            }

            // ---- 断面 ----
            int R = 2 * (o.levels + 1) + (o.topSeg - 1);
            var secs = new List<Vector3[]>(); var secX = new List<float>();
            for (float xImg = bx0 + 0.5f; ; xImg += o.step)
            {
                if (xImg > bx1 + 0.5f) xImg = bx1 + 0.5f;
                float z = L * 0.5f - xImg * D;
                float y0 = Bottom(xImg), y1 = Mathf.Max(y0 + 1f, geomTop(xImg));
                var pts = new Vector3[R]; int k = 0;
                var lw = new float[o.levels + 1];
                for (int j = 0; j <= o.levels; j++)
                {
                    float y = Mathf.Lerp(y0, y1, j / (float)o.levels); lw[j] = HalfW(xImg, y);
                    // 2026-12-09 塊A：横の面の傾きを maxIncline 度までにする（前回は、前の図の屋根の角の丸みに合わせて、いちばん上の段が寝た面になり、横の図が引き伸ばされていた）
                    if (o.cabin && j > 0) lw[j] = Mathf.Max(lw[j], lw[j - 1] - tanI * (y - Mathf.Lerp(y0, y1, (j - 1) / (float)o.levels)));
                    pts[k++] = new Vector3(-lw[j] * D, y * D, z);
                }
                float topHw = lw[o.levels];
                for (int j = 1; j < o.topSeg; j++) { float t = j / (float)o.topSeg; pts[k++] = new Vector3(Mathf.Lerp(-topHw, topHw, t) * 0.92f * D, y1 * D, z); }
                for (int j = o.levels; j >= 0; j--) { var p = pts[j]; pts[k++] = new Vector3(-p.x, p.y, z); }
                secs.Add(pts); secX.Add(xImg);
                if (xImg >= bx1 + 0.5f) break;
            }
            int S = secs.Count;
            if (o.cabin && !float.IsNaN(roofDrawnHalf))
            {
                var rs = new List<float>();
                for (int s = 0; s < S; s++) { float x = secX[s]; if (x < xWt + 4 || x > xRt - 4) continue; float hw = Mathf.Max(0.5f, hwS(x)); rs.Add(roofDrawnHalf / (Mathf.Abs(secs[s][o.levels].x) / D / hw * th[TopCol(x)])); }
                rs.Sort(); if (rs.Count > 0) sRoof = Mathf.Clamp(rs[rs.Count / 2], 0.6f, 1.2f);
            }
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
                    case 1: { int c = TopCol(xImg); float hw = Mathf.Max(0.5f, hwS(xImg)); return new Vector2(xImg / side.w, 1f - (tc[c] + (p.x / D) / hw * th[c] * TopScale(xImg)) / top.h); }
                    case 2: return new Vector2((fr.fcen - p.x / (maxHw * D) * fr.fhalf) / front.w, p.y / H);
                    default: return new Vector2((bk.fcen + p.x / (maxHw * D) * bk.fhalf) / back.w, p.y / H);
                }
            }
            int Pick(int k, Vector3 n)
            {
                if (Mathf.Abs(n.z) > 0.8f) return n.z > 0 ? 2 : 3;
                return k < sideA || k >= topA ? 0 : 1;
            }
            // 2026-12-09 車の窓とミラー 塊A：屋根の帯は、面の向きではなく場所で図を決める（前回は面ごとに「前を強く向くか」で決め、前の窓の中で上の図と前の図が入れ替わって、縁が段になっていた）。
            // 横の面と、前の窓より前・後ろの窓より後ろ（鼻先と尻）は、前回のまま面の向きで決める
            int PickCabin(int k, Vector3 n, float xc)
            {
                bool band = k >= sideA && k < topA;
                // 寝た窓（45°より寝ている）を前・後ろの図で貼るのは、帯の高さが絵のガラスの上の端までの所だけ（その先の屋根の始まりは上の図）
                if (band && xc >= xWb && xc <= xWt) return frontWin && (angF >= 45f || geomTop(xc) <= glassTopF + 0.5f) ? 2 : 1;
                if (band && xc >= xRt && xc <= xRb) return backWin && (angB >= 45f || geomTop(xc) <= glassTopB + 0.5f) ? 3 : 1;
                if (band && xc > xWt && xc < xRt) return 1;
                return Pick(k, n);
            }
            // 前の窓・後ろの窓を前・後ろの図で貼るとき：帯の端（±bandHw）を、その高さの絵の輪郭（行ごとの幅）に合わせる（帯が絵の輪郭より広くても、絵の外の透明な所を貼らない）
            int TopRow(View v) { for (int y = 0; y < v.h; y++) for (int x = 0; x < v.w; x++) if (v.On(x, y)) return y; return 0; }
            int frTop = TopRow(front), bkTop = TopRow(back);
            Vector2 UVBand(int sub, Vector3 p, float bandHw)
            {
                bool f = sub == 2; var v = f ? front : back; var rh = f ? frRowHalf : bkRowHalf; float cen = f ? fr.fcen : bk.fcen;
                float yD = Mathf.Min(p.y / D, v.h - (f ? frTop : bkTop) - 0.5f);
                // 行と行の間は、幅を直線でつなぐ（行ごとに幅が跳ばないように）
                float fr0 = Mathf.Clamp(v.h - yD - 0.5f, 0f, v.h - 1f); int row = Mathf.FloorToInt(fr0), row1 = Mathf.Min(v.h - 1, row + 1);
                while (row < v.h - 1 && rh[row] <= 0f) { row++; row1 = Mathf.Min(v.h - 1, row + 1); }
                float half = rh[row1] > 0f ? Mathf.Lerp(rh[row], rh[row1], fr0 - Mathf.Floor(fr0)) : rh[row];
                float t = p.x / Mathf.Max(1e-5f, bandHw);
                return new Vector2((f ? cen - t * half : cen + t * half) / v.w, yD / v.h);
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
                    var f = F[s, k]; int sub = o.cabin ? PickCabin(k, f, (secX[s] + secX[s + 1]) * 0.5f) : Pick(k, f);
                    Func<Vector3, Vector2> uvf = p => UV(sub, p);
                    if (o.cabin && k >= sideA && k < topA && sub >= 2)
                    {
                        float h0 = Mathf.Abs(secs[s][o.levels].x), h1 = Mathf.Abs(secs[s + 1][o.levels].x), z0 = secs[s][0].z;
                        uvf = p => UVBand(sub, p, Mathf.Abs(p.z - z0) < 1e-6f ? h0 : h1);
                    }
                    if (o.smoothNormals) Q(sub, a, bb, c, d, VN(s + 1, k, f), VN(s + 1, k + 1, f), VN(s, k + 1, f), VN(s, k, f), uvf);
                    else Q(sub, a, bb, c, d, f, f, f, f, uvf);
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
            // ---- 2026-12-09 車の窓とミラー 塊A：屋根の上の設備（別の箱。横の図の設備の輪郭に沿う。幅は前の図の、屋根より上の行の幅） ----
            string equipLog = "";
            if (o.roofBox && equip.Count > 0)
            {
                var ws2 = new List<float>();
                for (int y = 0; y < front.h; y++)
                {
                    if (front.h - y < plateau + 3f) continue;
                    int xa = -1, xb2 = -1; for (int x = 0; x < front.w; x++) if (front.On(x, y)) { if (xa < 0) xa = x; xb2 = x; }
                    if (xa >= 0) ws2.Add((xb2 - xa + 1) * 0.5f);
                }
                ws2.Sort(); float eHw = (ws2.Count > 0 ? ws2[ws2.Count / 2] : fr.fhalf * 0.6f) / fr.fhalf * maxHw;
                foreach (var (ea, eb) in equip)
                {
                    var topE = Smooth(o, imgTopEq, ea, eb);
                    Vector2 UVE(Vector3 p)
                    {
                        float xImg = (L * 0.5f - p.z) / D, yD = p.y / D; int xi = Mathf.Clamp(Mathf.FloorToInt(xImg), ea, eb);
                        float gT = topE(xImg), iT = float.IsNaN(imgTopEq[xi]) ? gT : imgTopEq[xi], a = gT - 4f;
                        float yt = yD <= a ? yD : a + (yD - a) * (iT - a) / Mathf.Max(0.5f, gT - a);
                        return new Vector2(xImg / side.w, yt / side.h);
                    }
                    var es = new List<Vector3[]>();
                    for (float xImg = ea + 0.5f; ; xImg += o.step)
                    {
                        if (xImg > eb + 0.5f) xImg = eb + 0.5f;
                        float z = L * 0.5f - xImg * D, yb = plateau - 1.5f, yt = Mathf.Max(yb + 1f, topE(xImg));
                        es.Add(new[] { new Vector3(-eHw * D, yb * D, z), new Vector3(-eHw * D, yt * D, z), new Vector3(eHw * D, yt * D, z), new Vector3(eHw * D, yb * D, z) });
                        if (xImg >= eb + 0.5f) break;
                    }
                    for (int s = 0; s + 1 < es.Count; s++)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 a = es[s + 1][k], bb = es[s + 1][k + 1], c = es[s][k + 1], d = es[s][k];
                            var n = Vector3.Cross(bb - a, d - a) * refSign; n = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;
                            int sub = k == 1 ? 1 : 0;
                            Q(sub, a, bb, c, d, n, n, n, n, p => sub == 1 ? UV(1, p) : UVE(p));
                        }
                        Q(4, es[s + 1][0], es[s][0], es[s][3], es[s + 1][3], Vector3.down, Vector3.down, Vector3.down, Vector3.down, p => new Vector2(p.x, p.z));
                    }
                    Cap(es[0], true); Cap(es[^1], false);
                    equipLog += $"、屋根の設備 {ea}〜{eb}（{(eb - ea + 1) * D * 4f:F2}m、屋根から {(Enumerable.Range(ea, eb - ea + 1).Max(x => imgTopEq[x]) - plateau) * D * 4f:F2}m、幅 {eHw * 2f * D * 4f:F2}m）";
                }
            }
            if (!AssetDatabase.IsValidFolder(VehicleShell.MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Vehicles");
            var mats = new[]
            {
                Mat($"M_{name}_Side", pre + "_side.png"), Mat($"M_{name}_Top", pre + "_top.png"), Mat($"M_{name}_Front", pre + "_front.png"), Mat($"M_{name}_Back", pre + "_back.png"),
                CornerBuilder.Lit("M_C2_Tire", "Corner/paint_metal_c2.png", new Color32(0x26, 0x27, 0x2A, 0xFF), 0.1f),
            };
            var mesh = PixelAssetUtil.SaveMesh(b, $"{VehicleShell.MeshFolder}/{name}_Mesh.asset");

            // ---- 2026-12-09 車の窓とミラー 塊A：ドアミラー（車体とは別の部品。子 "ドアミラー"） ----
            Mesh mirrorMesh = null; Material[] mirrorMats = null; string mirrorLog = "";
            if (o.mirror != null)
            {
                var ms = o.mirror;
                // 前後の位置：上の図で、車体の外へ出ている列（まわりの中央値より 2.5ドット以上外、または車体の範囲の外）。前半分だけを見る
                var tops0 = new int[top.w]; var tops1 = new int[top.w];
                for (int x = 0; x < top.w; x++) { tops0[x] = -1; tops1[x] = -1; for (int y = 0; y < top.h; y++) if (top.On(x, y)) { if (tops0[x] < 0) tops0[x] = y; tops1[x] = y; } }
                var mcols = new List<float>();
                for (int x = 0; x < top.w / 2; x++)
                {
                    if (tops0[x] < 0) continue;
                    float xs = x * side.w / (float)top.w;
                    bool outside = xs < bx0 - 1 || xs > bx1 + 1;
                    if (outside || (tops1[x] - tops0[x] + 1) * 0.5f > th[x] + 2.5f) mcols.Add(xs);
                }
                mcols.Sort();
                float xm = mcols.Count > 0 ? mcols[mcols.Count / 2] : xWb + (xWt - xWb) * 0.3f;
                // 高さ：前の図で、車体の幅より 3% 以上広い行のいちばん大きなまとまり（2行までのすき間はつなぐ）の中ほど。外への届き：その行の幅
                int bestA = -1, bestB = -1; float rawMax = 0f;
                {
                    float body = fr.fhalf * 2f;
                    var wide = new bool[front.h]; var rawHalf = new float[front.h];
                    for (int y = 0; y < front.h; y++)
                    {
                        int xa = -1, xb2 = -1; for (int x = 0; x < front.w; x++) if (front.On(x, y)) { if (xa < 0) xa = x; xb2 = x; }
                        rawHalf[y] = xa < 0 ? 0f : (xb2 - xa + 1) * 0.5f; wide[y] = xa >= 0 && xb2 - xa + 1 > body * 1.03f;
                    }
                    for (int y = 0; y < front.h;)
                    {
                        if (!wide[y]) { y++; continue; }
                        int a = y, last = y; while (y < front.h && (wide[y] || (y + 1 < front.h && wide[y + 1]) || (y + 2 < front.h && wide[y + 2]))) { if (wide[y]) last = y; y++; }
                        if (bestA < 0 || last - a > bestB - bestA) { bestA = a; bestB = last; rawMax = 0f; for (int yy = a; yy <= last; yy++) rawMax = Mathf.Max(rawMax, rawHalf[yy]); }
                    }
                }
                float yc = bestA >= 0 ? front.h - (bestA + bestB + 1) * 0.5f : geomTop(xWb) - ms.h * 0.5f;
                if (ms.hang && bestA >= 0) yc = front.h - bestA - ms.h * 0.5f; // バス：腕の高さ（まとまりの上の端）から下げる
                float zc = L * 0.5f - xm * D;
                float wBody = HalfW(Mathf.Clamp(xm, bx0, bx1), yc);
                // 車体の色：横の図の、ミラーの前後 60ドットの、窓の下（高さの 45〜72%）で、色の変化が少ない 4×4 ドットの所のうち、
                // その範囲の画素の中央の色（車体のいちばん多い色）にいちばん近い所（バスの帯の色や、トラックの荷台の色を拾わない）
                var col = LoadColors(pre + "_side.png", out int cw, out int chh);
                int r0 = Mathf.RoundToInt(chh * 0.45f), r1 = Mathf.RoundToInt(chh * 0.72f), c0 = Mathf.Clamp(Mathf.RoundToInt(xm) - 60, bx0, bx1), c1 = Mathf.Clamp(Mathf.RoundToInt(xm) + 60, bx0, bx1);
                var rs0 = new List<int>(); var gs0 = new List<int>(); var bs0 = new List<int>();
                for (int r = r0; r < r1; r++) for (int c = c0; c < c1; c++) { var p = col[r * cw + c]; if (p.a < 128) continue; rs0.Add(p.r); gs0.Add(p.g); bs0.Add(p.b); }
                rs0.Sort(); gs0.Sort(); bs0.Sort(); var med = new Vector3(rs0[rs0.Count / 2], gs0[gs0.Count / 2], bs0[bs0.Count / 2]);
                var cands = new List<(float vr, float dist, int r, int c)>();
                for (int r = r0; r + 4 <= r1; r++)
                    for (int c = c0; c + 4 <= c1; c++)
                    {
                        float sum = 0f, sum2 = 0f; var mc = Vector3.zero; bool ok = true;
                        for (int dy = 0; dy < 4 && ok; dy++) for (int dx = 0; dx < 4; dx++) { var p = col[(r + dy) * cw + c + dx]; if (p.a < 128) { ok = false; break; } float l = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b; sum += l; sum2 += l * l; mc += new Vector3(p.r, p.g, p.b); }
                        if (!ok) continue; float mean = sum / 16f, vr = sum2 / 16f - mean * mean;
                        if (mean > 40f) cands.Add((vr, Vector3.Distance(mc / 16f, med), r, c));
                    }
                var calm = cands.OrderBy(t => t.vr).Take(Mathf.Max(1, cands.Count / 3)).OrderBy(t => t.dist).First();
                int bestR = calm.r, bestC = calm.c;
                var uv0 = new Vector2((bestC + 0.5f) / cw, (chh - bestR - 3.5f) / chh); var uv1 = new Vector2((bestC + 3.5f) / cw, (chh - bestR - 0.5f) / chh);
                var mb = new PixelMeshBuilder(3);
                void Box(int sub, Vector3 mn, Vector3 mx)
                {
                    Vector2 a0 = sub == 0 ? uv0 : new Vector2(0.45f, 0.45f), a1 = sub == 0 ? uv1 : new Vector2(0.55f, 0.55f); // 鏡と腕は、色の板（絵の小さな範囲）
                    Vector2 q0 = a0, q1 = new Vector2(a1.x, a0.y), q2 = a1, q3 = new Vector2(a0.x, a1.y);
                    mb.AddQuad(sub, new Vector3(mn.x, mn.y, mn.z), new Vector3(mn.x, mn.y, mx.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mn.z), q0, q1, q2, q3, Vector3.left);
                    mb.AddQuad(sub, new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mn.y, mx.z), q0, q1, q2, q3, Vector3.right);
                    mb.AddQuad(sub, new Vector3(mn.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mn.z), new Vector3(mx.x, mn.y, mx.z), new Vector3(mn.x, mn.y, mx.z), q0, q1, q2, q3, Vector3.down);
                    mb.AddQuad(sub, new Vector3(mn.x, mx.y, mn.z), new Vector3(mn.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mx.x, mx.y, mn.z), q0, q1, q2, q3, Vector3.up);
                    mb.AddQuad(sub, new Vector3(mn.x, mn.y, mn.z), new Vector3(mn.x, mx.y, mn.z), new Vector3(mx.x, mx.y, mn.z), new Vector3(mx.x, mn.y, mn.z), q0, q1, q2, q3, Vector3.back);
                    mb.AddQuad(sub, new Vector3(mn.x, mn.y, mx.z), new Vector3(mx.x, mn.y, mx.z), new Vector3(mx.x, mx.y, mx.z), new Vector3(mn.x, mx.y, mx.z), q0, q1, q2, q3, Vector3.forward);
                }
                Vector3 V(float x, float y, float z) => new Vector3(x * D, y * D, z);
                float zFront = L * 0.5f - bx0 * D;
                float reach = 0f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    float xin, xout, y0m = yc - ms.h * 0.5f, y1m = yc + ms.h * 0.5f;
                    if (!ms.hang)
                    {
                        xin = wBody + ms.arm; xout = xin + ms.w;
                        // 腕：車体の中から箱まで（箱の下寄り）
                        float ax0 = wBody - 2f, ay0 = y0m + 1f;
                        Box(2, Lo(V(sx * ax0, ay0, zc - (ms.d * 0.5f - 1.5f) * D), V(sx * (xin + 0.5f), ay0 + ms.armH, zc + (ms.d * 0.5f - 1.5f) * D)), Hi(V(sx * ax0, ay0, zc - (ms.d * 0.5f - 1.5f) * D), V(sx * (xin + 0.5f), ay0 + ms.armH, zc + (ms.d * 0.5f - 1.5f) * D)));
                    }
                    else
                    {
                        // バス：前の窓の上の角から、前へ出した腕の先に、縦に長い箱を下げる
                        xout = Mathf.Max(rawMax / Mathf.Max(1f, fr.fhalf) * maxHw, wBody + ms.w * 0.5f); xin = xout - ms.w; // 前の図に描かれたミラーの張り出しまで
                        float xcen = (xin + xout) * 0.5f, ay = y1m, zArm = Mathf.Max(zc, zFront + (ms.d * 0.5f + 2f) * D);
                        zc = zArm;
                        Box(2, Lo(V(sx * (wBody - 8f), ay, zFront - 3f * D), V(sx * xcen, ay + ms.armH, zFront - 3f * D + ms.armH * D)), Hi(V(sx * (wBody - 8f), ay, zFront - 3f * D), V(sx * xcen, ay + ms.armH, zFront - 3f * D + ms.armH * D)));
                        Box(2, Lo(V(sx * (xcen - ms.armH * 0.5f), ay, zFront - 3f * D), V(sx * (xcen + ms.armH * 0.5f), ay + ms.armH, zc)), Hi(V(sx * (xcen - ms.armH * 0.5f), ay, zFront - 3f * D), V(sx * (xcen + ms.armH * 0.5f), ay + ms.armH, zc)));
                        Box(2, Lo(V(sx * (xcen - ms.armH * 0.5f), y1m - 1f, zc - ms.armH * 0.5f * D), V(sx * (xcen + ms.armH * 0.5f), ay + 0.5f, zc + ms.armH * 0.5f * D)), Hi(V(sx * (xcen - ms.armH * 0.5f), y1m - 1f, zc - ms.armH * 0.5f * D), V(sx * (xcen + ms.armH * 0.5f), ay + 0.5f, zc + ms.armH * 0.5f * D)));
                        y1m -= 1f; y0m -= 1f;
                    }
                    reach = xout;
                    // 箱（車体の色）と、後ろ向きの鏡（暗い空の色。箱の後ろの面から 0.5ドット出した薄い板。縁を 1ドット残す）
                    var bmn = Lo(V(sx * xin, y0m, zc - ms.d * 0.5f * D), V(sx * xout, y1m, zc + ms.d * 0.5f * D)); var bmx = Hi(V(sx * xin, y0m, zc - ms.d * 0.5f * D), V(sx * xout, y1m, zc + ms.d * 0.5f * D));
                    Box(0, bmn, bmx);
                    Box(1, new Vector3(bmn.x + D, bmn.y + D, bmn.z - 0.5f * D), new Vector3(bmx.x - D, bmx.y - D, bmn.z + 0.5f * D));
                }
                mirrorMesh = PixelAssetUtil.SaveMesh(mb, $"{VehicleShell.MeshFolder}/{name}_Mirror_Mesh.asset");
                mirrorMats = new[] { mats[0], MirrorGlass(), mats[4] };
                mirrorLog = $"、ミラー（{ms.label}）：前から {xm:F0}ドット、高さ {yc * D * 4f:F2}m、車体の外へ {(reach - wBody) * D * 4f * 100f:F0}cm、箱 {ms.h * D * 400f:F0}×{ms.w * D * 400f:F0}×{ms.d * D * 400f:F0}cm、三角形 {mirrorMesh.triangles.Length / 3}";
            }
            var mm = mirrorMesh; var mmats = mirrorMats;
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, mats, root =>
            {
                var child = root.transform.Find(MirrorChild);
                if (mm == null) { if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject); return; }
                if (child == null) { child = new GameObject(MirrorChild).transform; child.SetParent(root.transform, false); }
                child.localPosition = Vector3.zero; child.localRotation = Quaternion.identity; child.localScale = Vector3.one;
                var mf = child.GetComponent<MeshFilter>(); if (mf == null) mf = child.gameObject.AddComponent<MeshFilter>();
                var mr = child.GetComponent<MeshRenderer>(); if (mr == null) mr = child.gameObject.AddComponent<MeshRenderer>();
                mf.sharedMesh = mm; mr.sharedMaterials = mmats;
                if (child.GetComponent<PixelCity.VehicleMirror>() == null) child.gameObject.AddComponent<PixelCity.VehicleMirror>();
            });
            string winLog = o.cabin ? $"、前の窓 {xWb:F0}〜{xWt:F0}（{angF:F0}°、{(frontWin ? "前の図" : "上の図")}）、後ろの窓 {xRt:F0}〜{xRb:F0}（{angB:F0}°、{(backWin ? "後ろの図" : "上の図")}）、屋根の帯に貼る上の図の倍率 {sRoof:F2}" : "";
            return $"{name}（{o.label}）：長さ {(bx1 - bx0 + 1) * D * 4f:F2}m（絵 {side.w}ドットのうち車体 {bx0}〜{bx1}）、断面 {S}、タイヤ {wheels.Count}、三角形 {mesh.triangles.Length / 3}{winLog}{equipLog}{mirrorLog}";
        }

        public const string MirrorChild = "ドアミラー";
        static Vector3 Lo(Vector3 a, Vector3 b) => Vector3.Min(a, b);
        static Vector3 Hi(Vector3 a, Vector3 b) => Vector3.Max(a, b);

        static Color32[] LoadColors(string file, out int w, out int h)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(file));
            var px = t.GetPixels32(); w = t.width; h = t.height; UnityEngine.Object.DestroyImmediate(t);
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y * w + x] = px[(h - 1 - y) * w + x]; // 上の行から
            return o;
        }

        /// <summary>ドアミラーの鏡の面（暗い空の色。少しつやを持たせる）。</summary>
        static Material MirrorGlass() => CornerBuilder.Lit("M_C3_MirrorGlass", "Corner/paint_metal_c2.png", new Color32(0x3A, 0x4C, 0x64, 0xFF), 0.7f);

        /// <summary>2026-12-09 塊B：今の _C3 の車（候補A で広げた7つ）。絵の名前、Prefab の名前、色、タイヤの半径（ドット）。</summary>
        public static readonly (string kind, string name, string tint, int tire)[] C3Cars =
        {
            ("car_sedan", "Car01_C3_Red", "red", 19), ("car_sedan", "Car01_C3_Blue", "blue", 19), ("car_sedan", "Car01_C3_White", "white", 19), ("car_sedan", "Car01_C3_Silver", "silver", 19),
            ("car_van", "Van01_C3", null, 19), ("car_truck", "Truck01_C3", null, 22), ("car_bus", "Bus01_C3", null, 24),
        };

        /// <summary>
        /// 2026-12-09 車の窓とミラー 塊A：ドアミラーの形（★車種ごと。乗用車は小さく、バンは少し大きく、トラックとバスは縦に長い）。
        /// 大きさ（ドット、1マス256ドット＝1ドット約1.6cm）：乗用車 高さ9・外へ12・奥行き6（約14×19×10cm）、バン 11・13・7、トラック 22・9・7、バス 26・9・8（腕の先に下げる）。
        /// </summary>
        public static MirrorSpec MirrorFor(string kind) => kind switch
        {
            "car_van" => new MirrorSpec { h = 11f, w = 13f, d = 7f, arm = 4f, armH = 3f, label = "バン" },
            "car_truck" => new MirrorSpec { h = 22f, w = 9f, d = 7f, arm = 9f, armH = 3f, label = "トラック（縦に長い）" },
            "car_bus" => new MirrorSpec { h = 26f, w = 9f, d = 8f, arm = 0f, armH = 3f, hang = true, label = "バス（腕の先に下げる、縦に長い）" },
            _ => new MirrorSpec { h = 9f, w = 12f, d = 6f, arm = 3f, armH = 3f, label = "乗用車（小さい）" },
        };

        /// <summary>2026-12-09 車の窓とミラー 塊A：今の _C3 の作り方（候補A ＋ 窓の直し ＋ バスの屋根の設備を別の箱 ＋ ドアミラー）。</summary>
        public static Opt A2(string kind, bool mirror = true)
        {
            var o = A; o.cabin = true; o.roofBox = kind == "car_bus"; o.mirror = mirror ? MirrorFor(kind) : null;
            o.window = WindowImage.FrontBack; // ★前の窓・後ろの窓は、傾きによらず前・後ろの図（W1。窓の縁が、絵の横と縦の線のまま、まっすぐに写る）
            o.label = "A 曲線で決め直す＋窓の直し" + (mirror ? "＋ミラー" : "");
            return o;
        }

        [MenuItem("PixelCity/車/_C3 の車を作り直す（候補A。2026-12-09 形の直し、窓の直しとドアミラー）")]
        public static void MenuBuildC3() => Debug.Log("[PixelCity] " + BuildC3());

        public static string BuildC3()
        {
            var log = new List<string>();
            foreach (var c in C3Cars)
            {
                log.Add(Build(c.kind, c.name, c.tint, c.tire, A2(c.kind)));
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{VehicleShell.MeshFolder}/{c.name}_Mesh.asset");
                log.Add("  点検（車体）：" + CheckMesh(mesh).Text);
                var mm = AssetDatabase.LoadAssetAtPath<Mesh>($"{VehicleShell.MeshFolder}/{c.name}_Mirror_Mesh.asset");
                if (mm != null) log.Add("  点検（ドアミラー）：" + CheckMesh(mm).Text);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        public struct MeshCheck
        {
            public int triangles, shells, openEdges, nonManifoldEdges, flippedEdges, windingVsNormal, inwardShells, zeroNormals;
            public string Text => $"三角形 {triangles}、閉じた形 {shells}、穴（開いた辺）{openEdges}、3枚以上の面が付く辺 {nonManifoldEdges}、向きが食い違う辺（裏返った面）{flippedEdges}、法線と表裏が逆の面 {windingVsNormal}、内向きの形 {inwardShells}、向きの長さが 0 の頂点 {zeroNormals}";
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
            var r = new MeshCheck { triangles = tris.Count / 3, zeroNormals = nrm.Count(q => float.IsNaN(q.x) || q.sqrMagnitude < 1e-6f) }; // 2026-12-11 軽くする 塊0：光の計算が NaN になる頂点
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
