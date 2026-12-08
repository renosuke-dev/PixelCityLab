namespace PixelPipeline;

/// <summary>
/// 整形の処理。相談役の Python（Docs/参考_整形スクリプト_相談役/）と同じ手順を、同じ値で行う。
/// 違う所は、各関数の説明に書いた。
/// </summary>
public static class Ops
{
    // ------------------------------------------------------------------
    // 背景色（マゼンタ）の見分け方

    /// <summary>01_proc_fit_fixed.py の見分け方（R・B が明るく、G が暗い）。</summary>
    public static bool KeyNarrow(int r, int g, int b) => r > 150 && b > 150 && g < 110 && Math.Abs(r - b) < 70;

    /// <summary>03_sprites_cutout.py の見分け方（房・草の切り抜き）。</summary>
    public static bool KeyWide(int r, int g, int b) => b > 110 && g < 150 && r > 120;

    public static Func<int, int, int, bool> KeyRule(string name) => name switch
    {
        "narrow" => KeyNarrow,
        "wide" => KeyWide,
        _ => null,
    };

    // ------------------------------------------------------------------
    // 向きのない絵：決めたドット数に読み取り直す

    /// <summary>
    /// fit_fixed / fit_key：減色してから、ドットの格子（全体を dots 等分）のマスごとに、いちばん多い色を取る。
    /// マスの外周1画素は使わない（格子のずれでとなりの色が混ざるため）。背景色が半分を超えるマスは透明にする。
    /// </summary>
    public static Img Fit(Img src, int dotsX, int dotsY, int colors, Func<int, int, int, bool> key)
    {
        int W = src.W, H = src.H;
        bool[] mask = null;
        var work = src;
        if (key != null)
        {
            mask = new bool[W * H];
            double sr = 0, sg = 0, sb = 0;
            int n = 0;
            for (int p = 0; p < mask.Length; p++)
            {
                int o = p * 4;
                mask[p] = key(src.P[o], src.P[o + 1], src.P[o + 2]);
                if (!mask[p])
                {
                    sr += src.P[o];
                    sg += src.P[o + 1];
                    sb += src.P[o + 2];
                    n++;
                }
            }
            // 背景の画素は、減色の前に「背景以外の平均色」に置き換える（背景色がパレットを取らないように）
            work = src.Clone();
            for (int p = 0; p < mask.Length; p++)
                if (mask[p])
                {
                    work.P[p * 4] = (byte)(int)(sr / n);
                    work.P[p * 4 + 1] = (byte)(int)(sg / n);
                    work.P[p * 4 + 2] = (byte)(int)(sb / n);
                }
        }

        var q = Quantize.MedianCut(work, colors);
        var ex = Edges(W, dotsX);
        var ey = Edges(H, dotsY);
        var outImg = new Img(dotsX, dotsY);
        var counts = new int[q.Palette.Length];
        for (int i = 0; i < dotsY; i++)
        {
            int y0 = ey[i] + 1, y1 = Math.Max(ey[i + 1] - 1, ey[i] + 2);
            for (int j = 0; j < dotsX; j++)
            {
                int x0 = ex[j] + 1, x1 = Math.Max(ex[j + 1] - 1, ex[j] + 2);
                Array.Clear(counts);
                int total = 0, masked = 0;
                for (int y = y0; y < y1 && y < H; y++)
                    for (int x = x0; x < x1 && x < W; x++)
                    {
                        total++;
                        int p = y * W + x;
                        if (mask != null && mask[p])
                        {
                            masked++;
                            continue;
                        }
                        counts[q.Index[p]]++;
                    }
                if (mask != null && masked * 2 > total) continue; // 透明のまま
                int best = 0;
                for (int k = 1; k < counts.Length; k++)
                    if (counts[k] > counts[best]) best = k;
                var c = q.Palette[best];
                outImg.Set(j, i, c.r, c.g, c.b);
            }
        }
        return outImg;
    }

    /// <summary>np.round(arange(N+1)*W/N)（偶数への丸め）。</summary>
    static int[] Edges(int size, int n)
    {
        var e = new int[n + 1];
        for (int k = 0; k <= n; k++) e[k] = (int)Math.Round(k * (double)size / n, MidpointRounding.ToEven);
        return e;
    }

    // ------------------------------------------------------------------
    // 並びの決まった絵：1個ずつ読み取って、組み直す

    public sealed class ResynthParams
    {
        public int BrickW, BrickH, Columns;
        /// <summary>組み直したときの段の数（null なら、見つかった段の数を偶数にそろえたもの）。</summary>
        public int? Rows;
        public int RowGap, ColGap;
        public double RowDarkPercent = 15, ColDarkPercent = 12;
        public int Colors = 16;
        /// <summary>2026-12-08 塊B：目地が面より明るい絵（明るい目地のレンガ・石）。線を明るさの最大で探す。</summary>
        public bool LightMortar;
        /// <summary>1個を読み取るとき、線から内側へ除く画素（今までは 3）。目地の太い原案では大きくする。</summary>
        public int Margin = 3;
        /// <summary>段ごとのずれ（null＝1個の幅の半分。0＝格子）。</summary>
        public int? Shift;
    }

    public sealed class ResynthInfo
    {
        public int RowsFound;
        public List<int> CellsPerRow = new();
        public (int r, int g, int b) Mortar;
    }

    /// <summary>
    /// resynth：①目地の横線（明るさの行平均が低い所）を見つけて段に分け、②段ごとに縦の目地を見つけて1個ずつに分け、
    /// ③1個を（BrickW−1）×（BrickH−1）ドットに読み取り（小区画の中央値）、④目地の色の地に、半個ずつずらして並べ直し、⑤減色する。
    /// </summary>
    public static Img Resynth(Img src, ResynthParams p, out ResynthInfo info)
    {
        int W = src.W, H = src.H;
        info = new ResynthInfo();
        var lum = new double[W * H];
        for (int i = 0; i < lum.Length; i++) lum[i] = (src.P[i * 4] + src.P[i * 4 + 1] + src.P[i * 4 + 2]) / 3.0;
        if (p.LightMortar) for (int i = 0; i < lum.Length; i++) lum[i] = 255.0 - lum[i];
        int mg = p.Margin;

        var rp = new double[H];
        for (int y = 0; y < H; y++)
        {
            double s = 0;
            for (int x = 0; x < W; x++) s += lum[y * W + x];
            rp[y] = s / W;
        }
        var hm = Minima(rp, p.RowGap, Percentile(rp, p.RowDarkPercent));
        var rows = new List<(int y0, int y1)>();
        for (int k = 0; k + 1 < hm.Count; k++) rows.Add((hm[k], hm[k + 1]));
        if (hm[0] > p.RowGap) rows.Insert(0, (hm[^1] - H, hm[0]));

        var data = new List<List<double[,,]>>();
        foreach (var (y0, y1) in rows)
        {
            int h = y1 - y0;
            int ba = (int)(y0 + h * 0.3), bb = (int)(y0 + h * 0.75);
            var band = new double[W];
            for (int y = ba; y < bb; y++)
            {
                int yy = Mod(y, H);
                for (int x = 0; x < W; x++) band[x] += lum[yy * W + x];
            }
            for (int x = 0; x < W; x++) band[x] /= Math.Max(1, bb - ba);
            var vm = Minima(band, p.ColGap, Percentile(band, p.ColDarkPercent));
            var xs = new List<int>(vm) { vm[0] + W };
            // 2026-12-08 塊B：画像の端をまたぐ所で、同じ縦目地を2回拾った、幅の狭すぎる個を除く
            var widths = new List<int>(); for (int j = 0; j < vm.Count; j++) widths.Add(xs[j + 1] - xs[j]);
            var sortedW = widths.OrderBy(v => v).ToList(); int medW = sortedW[sortedW.Count / 2];
            var cells = new List<double[,,]>();
            for (int j = 0; j < vm.Count; j++)
            {
                int x0 = xs[j], w = xs[j + 1] - xs[j];
                if (w < medW * 0.6) continue;
                var cell = new double[p.BrickH - 1, p.BrickW - 1, 3];
                for (int sy = 0; sy < p.BrickH - 1; sy++)
                {
                    int ya = (int)(y0 + mg + (h - 2 * mg) * sy / (double)(p.BrickH - 1)) + 1;
                    int yb = (int)(y0 + mg + (h - 2 * mg) * (sy + 1) / (double)(p.BrickH - 1));
                    for (int sx = 0; sx < p.BrickW - 1; sx++)
                    {
                        int xa = (int)(x0 + mg + (w - 2 * mg) * sx / (double)(p.BrickW - 1)) + 1;
                        int xb = (int)(x0 + mg + (w - 2 * mg) * (sx + 1) / (double)(p.BrickW - 1));
                        var med = MedianRect(src, xa, Math.Max(xb, xa + 1), ya, Math.Max(yb, ya + 1));
                        for (int c = 0; c < 3; c++) cell[sy, sx, c] = med[c];
                    }
                }
                cells.Add(cell);
            }
            data.Add(cells);
            info.CellsPerRow.Add(cells.Count);
        }
        info.RowsFound = data.Count;

        // 目地の色：見つけた横線の上の画素の中央値
        var lineR = new List<int>();
        var lineG = new List<int>();
        var lineB = new List<int>();
        foreach (int y in hm)
            for (int x = 0; x < W; x++)
            {
                int o = (Mod(y, H) * W + x) * 4;
                lineR.Add(src.P[o]);
                lineG.Add(src.P[o + 1]);
                lineB.Add(src.P[o + 2]);
            }
        var mortar = (Median(lineR), Median(lineG), Median(lineB));
        info.Mortar = ((int)Math.Round(mortar.Item1), (int)Math.Round(mortar.Item2), (int)Math.Round(mortar.Item3));

        int nr = p.Rows ?? data.Count - data.Count % 2;
        int outW = p.Columns * p.BrickW, outH = nr * p.BrickH;
        var buf = new double[outH, outW, 3];
        for (int y = 0; y < outH; y++)
            for (int x = 0; x < outW; x++)
            {
                buf[y, x, 0] = mortar.Item1;
                buf[y, x, 1] = mortar.Item2;
                buf[y, x, 2] = mortar.Item3;
            }
        for (int k = 0; k < nr; k++)
        {
            var rowCells = data[k % data.Count];
            int shift = k % 2 == 0 ? 0 : (p.Shift ?? p.BrickW / 2);
            for (int j = 0; j < p.Columns; j++)
            {
                var cell = rowCells[j % rowCells.Count];
                for (int sy = 0; sy < p.BrickH - 1; sy++)
                    for (int sx = 0; sx < p.BrickW - 1; sx++)
                    {
                        int x = (j * p.BrickW + sx + shift) % outW;
                        for (int c = 0; c < 3; c++) buf[k * p.BrickH + sy, x, c] = cell[sy, sx, c];
                    }
            }
        }
        var img = new Img(outW, outH);
        for (int y = 0; y < outH; y++)
            for (int x = 0; x < outW; x++)
                img.Set(x, y, (int)buf[y, x, 0], (int)buf[y, x, 1], (int)buf[y, x, 2]); // astype(uint8) は切り捨て
        return Quantize.Apply(img, p.Colors);
    }

    /// <summary>3つの平均でならしてから（端は0で埋める np.convolve 'same' と同じ）、暗い順に、間隔 gap 以上離れた点を拾う。</summary>
    public static List<int> Minima(double[] profile, int gap, double threshold)
    {
        int n = profile.Length;
        var s = new double[n];
        for (int i = 0; i < n; i++)
            s[i] = ((i > 0 ? profile[i - 1] : 0) + profile[i] + (i < n - 1 ? profile[i + 1] : 0)) / 3.0;
        var order = Enumerable.Range(0, n).OrderBy(i => s[i]).ThenBy(i => i).ToList();
        var picked = new List<int>();
        foreach (int i in order)
        {
            if (s[i] > threshold) break;
            if (picked.All(j => Math.Abs(i - j) >= gap)) picked.Add(i);
        }
        picked.Sort();
        return picked;
    }

    /// <summary>numpy.percentile（線形補間）。</summary>
    public static double Percentile(double[] values, double percent)
    {
        var s = values.OrderBy(v => v).ToArray();
        double pos = (s.Length - 1) * percent / 100.0;
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        return s[lo] + (s[hi] - s[lo]) * (pos - lo);
    }

    static double[] MedianRect(Img src, int x0, int x1, int y0, int y1)
    {
        var res = new double[3];
        for (int c = 0; c < 3; c++)
        {
            var vals = new List<int>();
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    vals.Add(src.P[(Mod(y, src.H) * src.W + Mod(x, src.W)) * 4 + c]);
            res[c] = Median(vals);
        }
        return res;
    }

    static double Median(List<int> v)
    {
        v.Sort();
        int n = v.Count;
        return n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2.0;
    }

    static int Mod(int a, int m) => ((a % m) + m) % m;

    // ------------------------------------------------------------------
    // 切り抜きの部品（房、草）

    /// <summary>
    /// fit_key → 4つに分ける → 小さなかけら（4画素未満）を消して余白を詰める → 同じ大きさのマスに並べる。
    /// 相談役の split は、画像を縦横に2等分して4つにしていた（連結成分で分ける処理は書かれていたが使われていない）。同じにした。
    /// </summary>
    public static Img Cutout(Img src, int dots, int colors, Func<int, int, int, bool> key, int cell, string align, List<string> notes)
    {
        var fit = Fit(src, dots, dots, colors, key);
        int N = dots, half = N / 2;
        var parts = new List<Img>();
        for (int q = 0; q < 4; q++)
        {
            int y0 = (q / 2) * N / 2, x0 = (q % 2) * N / 2;
            int h = half + (q / 2 == 1 ? N % 2 : 0), w = half + (q % 2 == 1 ? N % 2 : 0);
            parts.Add(Tidy(fit.Crop(x0, y0, w, h)));
        }
        var sheet = new Img(cell * parts.Count, cell);
        for (int k = 0; k < parts.Count; k++)
        {
            var part = parts[k];
            if (part.W > cell || part.H > cell)
            {
                notes.Add($"部品{k + 1}が {part.W}×{part.H} でマス {cell} に入らないため、中央を切り取った");
                int cw = Math.Min(cell, part.W), ch = Math.Min(cell, part.H);
                part = part.Crop((part.W - cw) / 2, align == "bottom" ? part.H - ch : (part.H - ch) / 2, cw, ch);
            }
            int x = k * cell + (cell - part.W) / 2;
            int y = align == "bottom" ? cell - part.H : (cell - part.H) / 2;
            sheet.Paste(part, x, y);
        }
        return sheet;
    }

    /// <summary>8方向でつながった不透明の塊のうち、4画素未満のものを消し、不透明な範囲に切り詰める。</summary>
    static Img Tidy(Img sub)
    {
        var labels = Components(sub, out var sizes);
        if (sizes.Count > 1)
            for (int p = 0; p < labels.Length; p++)
                if (labels[p] > 0 && sizes[labels[p] - 1] < 4)
                    Array.Clear(sub.P, p * 4, 4);
        int minX = sub.W, minY = sub.H, maxX = -1, maxY = -1;
        for (int y = 0; y < sub.H; y++)
            for (int x = 0; x < sub.W; x++)
                if (sub.A(x, y) > 0)
                {
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
        if (maxX < 0) return new Img(1, 1);
        return sub.Crop(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    /// <summary>不透明な画素の、8方向の連結成分。戻り値は画素ごとの番号（0＝透明、1から）。</summary>
    public static int[] Components(Img img, out List<int> sizes)
    {
        var labels = new int[img.W * img.H];
        sizes = new List<int>();
        var stack = new Stack<int>();
        for (int start = 0; start < labels.Length; start++)
        {
            if (labels[start] != 0 || img.P[start * 4 + 3] == 0) continue;
            int id = sizes.Count + 1, size = 0;
            labels[start] = id;
            stack.Push(start);
            while (stack.Count > 0)
            {
                int p = stack.Pop();
                size++;
                int px = p % img.W, py = p / img.W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = px + dx, ny = py + dy;
                        if (nx < 0 || ny < 0 || nx >= img.W || ny >= img.H) continue;
                        int q = ny * img.W + nx;
                        if (labels[q] != 0 || img.P[q * 4 + 3] == 0) continue;
                        labels[q] = id;
                        stack.Push(q);
                    }
            }
            sizes.Add(size);
        }
        return labels;
    }

    // ------------------------------------------------------------------
    // 色の調整

    /// <summary>
    /// adjust：彩度（灰色との差を sat 倍）、明るさ（val 倍）、色寄せ（全体の平均色を hueTo の色相へ mix だけ寄せる）。
    /// 透明な画素は変えない。平均色は不透明な画素だけで取る。
    /// </summary>
    public static Img Adjust(Img src, double sat, double val, int[] hueTo, double mix)
    {
        var o = src.Clone();
        int n = 0;
        double mr = 0, mg = 0, mb = 0;
        var buf = new double[src.W * src.H, 3];
        for (int p = 0; p < src.W * src.H; p++)
        {
            if (src.P[p * 4 + 3] == 0) continue;
            double r = src.P[p * 4], g = src.P[p * 4 + 1], b = src.P[p * 4 + 2];
            double gray = (r + g + b) / 3.0;
            r = (gray + (r - gray) * sat) * val;
            g = (gray + (g - gray) * sat) * val;
            b = (gray + (b - gray) * sat) * val;
            buf[p, 0] = r;
            buf[p, 1] = g;
            buf[p, 2] = b;
            mr += r;
            mg += g;
            mb += b;
            n++;
        }
        double tr = 0, tg = 0, tb = 0;
        if (hueTo != null && n > 0)
        {
            mr /= n;
            mg /= n;
            mb /= n;
            double scale = ((mr + mg + mb) / 3.0) / ((hueTo[0] + hueTo[1] + hueTo[2]) / 3.0);
            tr = (hueTo[0] * scale - mr) * mix;
            tg = (hueTo[1] * scale - mg) * mix;
            tb = (hueTo[2] * scale - mb) * mix;
        }
        for (int p = 0; p < src.W * src.H; p++)
        {
            if (src.P[p * 4 + 3] == 0) continue;
            o.P[p * 4] = Img.Clamp(buf[p, 0] + tr);
            o.P[p * 4 + 1] = Img.Clamp(buf[p, 1] + tg);
            o.P[p * 4 + 2] = Img.Clamp(buf[p, 2] + tb);
        }
        return o;
    }

    /// <summary>
    /// 緑だけ（色相 0.12〜0.45、彩度 0.15 超）を、色相 +dh（0.40 まで）、彩度 ×sat、明るさ ×val にする。花の白や黄色は動かさない。
    /// </summary>
    public static Img AdjustGreens(Img src, double dh, double sat, double val)
    {
        var o = src.Clone();
        for (int p = 0; p < src.W * src.H; p++)
        {
            int i = p * 4;
            if (src.P[i + 3] == 0) continue;
            var (h, s, v) = Hsv.FromRgb(src.P[i] / 255.0, src.P[i + 1] / 255.0, src.P[i + 2] / 255.0);
            if (h > 0.12 && h < 0.45 && s > 0.15)
            {
                h = Math.Min(h + dh, 0.40);
                s = Math.Min(s * sat, 1);
                v = Math.Min(v * val, 1);
            }
            var (r, g, b) = Hsv.ToRgb(h, s, v);
            o.P[i] = Img.Clamp(r * 255);
            o.P[i + 1] = Img.Clamp(g * 255);
            o.P[i + 2] = Img.Clamp(b * 255);
        }
        return o;
    }

    /// <summary>暗い所（明るさ v が below 未満）だけ、v = a + b×v にする（暗い房の黒つぶれを持ち上げる）。</summary>
    public static Img LiftDarks(Img src, double below, double a, double b)
    {
        var o = src.Clone();
        for (int p = 0; p < src.W * src.H; p++)
        {
            int i = p * 4;
            if (src.P[i + 3] == 0) continue;
            var (h, s, v) = Hsv.FromRgb(src.P[i] / 255.0, src.P[i + 1] / 255.0, src.P[i + 2] / 255.0);
            if (v >= below) continue;
            var (r, g, bl) = Hsv.ToRgb(h, s, a + b * v);
            o.P[i] = Img.Clamp(r * 255);
            o.P[i + 1] = Img.Clamp(g * 255);
            o.P[i + 2] = Img.Clamp(bl * 255);
        }
        return o;
    }

    /// <summary>チャンネルごとに掛ける（石の明るさ (0.90, 0.885, 0.85) など）。</summary>
    public static Img Multiply(Img src, double r, double g, double b)
    {
        var o = src.Clone();
        for (int i = 0; i < o.P.Length; i += 4)
        {
            if (o.P[i + 3] == 0) continue;
            o.P[i] = Img.Clamp(src.P[i] * r);
            o.P[i + 1] = Img.Clamp(src.P[i + 1] * g);
            o.P[i + 2] = Img.Clamp(src.P[i + 2] * b);
        }
        return o;
    }

    /// <summary>瓦の左右の継ぎ目（各段の1個ごとの右端の列）を、左どなりの色に 7割寄せる。重なりの下端の行は残す。</summary>
    public static Img SoftenVerticalJoints(Img src, int tile)
    {
        var o = src.Clone();
        for (int y = 0; y < src.H; y++)
        {
            if (y % tile == tile - 1) continue;
            int sh = (y / tile) % 2 == 0 ? 0 : tile / 2;
            for (int x = 0; x < src.W; x++)
            {
                if (Mod(x - sh, tile) != tile - 1) continue;
                int l = Mod(x - 1, src.W);
                for (int c = 0; c < 3; c++)
                    o.P[o.Index(x, y) + c] = Img.Clamp(0.7 * src.P[src.Index(l, y) + c] + 0.3 * src.P[src.Index(x, y) + c]);
            }
        }
        return o;
    }
}
