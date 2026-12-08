namespace PixelPipeline;

/// <summary>
/// 2026-12-08 描き込みと車と街の直し 塊A：並びの決まった絵（レンガ・瓦・石・敷石）を、描き込みを残したまま組み直す。
/// resynth（1個の内側を、縁から margin 画素を除いて小区画の中央値で読む・目地は1色・最後に減色）では、
/// 1個ずつの縁の明るい線と暗い線が切り落とされ、1ドットの色むらがならされ、目地の明暗が消えた（塊A-1 で測った）。
/// regrid は：
///  ①目地の線を resynth と同じ方法で見つけ、②1個を「目地の中心から次の目地の中心まで」で切り出し、
///  ③出力の1個（brickW×brickH。上と左の mortar ドットが目地、残りが本体）の各ドットを、原案の対応する小区画から読む
///   （sample＝"medoid"：小区画の画素のうち、中央値にいちばん近い実際の色。新しい色を作らない。"mean"：平均）、
///  ④目地も原案の画素から読む（1色にしない）、⑤段ごとに半個ずらして並べ、⑥colors が 0 より大きいときだけ減色する。
/// 縁の線は切り落とさない（margin なし）。出力の段の数は、見つけた段の数（rows で指定もできる）。
/// </summary>
public static class Regrid
{
    public sealed class Params
    {
        public int BrickW, BrickH, Columns;
        public int? Rows;
        public int Mortar = 1;
        public int RowGap, ColGap;
        public double RowDarkPercent = 15, ColDarkPercent = 12;
        public bool LightMortar;
        /// <summary>原案の目地の太さ（1個の周期に対する割合）。null なら Mortar/BrickH（横の目地）と Mortar/BrickW（縦の目地）。</summary>
        public double? SrcMortarY, SrcMortarX;
        public int? Shift;
        public string Sample = "medoid";
        public int Colors = 0;
        /// <summary>縦の目地がない絵（瓦の段だけ、敷石の格子でない物）は false にすると、段を横に等分する。</summary>
        public bool FindColumns = true;
    }

    public sealed class Info { public int RowsFound; public List<int> CellsPerRow = new(); }

    public static Img Run(Img src, Params p, out Info info)
    {
        int W = src.W, H = src.H;
        info = new Info();
        var lum = new double[W * H];
        for (int i = 0; i < lum.Length; i++) lum[i] = (src.P[i * 4] + src.P[i * 4 + 1] + src.P[i * 4 + 2]) / 3.0;
        if (p.LightMortar) for (int i = 0; i < lum.Length; i++) lum[i] = 255.0 - lum[i];

        var rp = new double[H];
        for (int y = 0; y < H; y++) { double s = 0; for (int x = 0; x < W; x++) s += lum[y * W + x]; rp[y] = s / W; }
        var hm = Ops.Minima(rp, p.RowGap, Ops.Percentile(rp, p.RowDarkPercent));
        var rows = new List<(int y0, int y1)>();
        for (int k = 0; k + 1 < hm.Count; k++) rows.Add((hm[k], hm[k + 1]));
        rows.Add((hm[^1], hm[0] + H));   // 画像の端をまたぐ段（繰り返しの絵なので、下の端と上の端はつながる）
        double fy = p.SrcMortarY ?? p.Mortar / (double)p.BrickH, fx = p.SrcMortarX ?? p.Mortar / (double)p.BrickW;
        int bodyH = p.BrickH - p.Mortar, bodyW = p.BrickW - p.Mortar;

        var data = new List<List<int[,,]>>();
        foreach (var (y0, y1) in rows)
        {
            int h = y1 - y0;
            var xs = new List<int>();
            if (p.FindColumns)
            {
                int ba = (int)(y0 + h * 0.3), bb = (int)(y0 + h * 0.75);
                var band = new double[W];
                for (int y = ba; y < bb; y++) { int yy = Mod(y, H); for (int x = 0; x < W; x++) band[x] += lum[yy * W + x]; }
                for (int x = 0; x < W; x++) band[x] /= Math.Max(1, bb - ba);
                var vm = Ops.Minima(band, p.ColGap, Ops.Percentile(band, p.ColDarkPercent));
                xs.AddRange(vm); xs.Add(vm[0] + W);
            }
            else
            {
                int n = p.Columns; double step = W / (double)n;
                for (int j = 0; j <= n; j++) xs.Add((int)Math.Round(j * step));
            }
            var widths = new List<int>(); for (int j = 0; j + 1 < xs.Count; j++) widths.Add(xs[j + 1] - xs[j]);
            int medW = widths.OrderBy(v => v).ElementAt(widths.Count / 2);
            var cells = new List<int[,,]>();
            double hmY = h * fy / 2.0;                          // 横の目地の半分の太さ（画素）
            for (int j = 0; j + 1 < xs.Count; j++)
            {
                int x0 = xs[j], w = xs[j + 1] - xs[j];
                if (w < medW * 0.6) continue;
                double hmX = w * fx / 2.0;
                var cell = new int[p.BrickH, p.BrickW, 3];
                for (int oy = 0; oy < p.BrickH; oy++)
                {
                    // 出力の上 Mortar 行は、目地の線（y0 のまわり）。残りは本体（y0+hmY 〜 y1−hmY）
                    double ya, yb;
                    if (oy < p.Mortar) { ya = y0 - hmY + 2 * hmY * oy / p.Mortar; yb = y0 - hmY + 2 * hmY * (oy + 1) / p.Mortar; }
                    else { int k = oy - p.Mortar; double b0 = y0 + hmY, b1 = y1 - hmY; ya = b0 + (b1 - b0) * k / bodyH; yb = b0 + (b1 - b0) * (k + 1) / bodyH; }
                    for (int ox = 0; ox < p.BrickW; ox++)
                    {
                        double xa, xb;
                        if (ox < p.Mortar) { xa = x0 - hmX + 2 * hmX * ox / p.Mortar; xb = x0 - hmX + 2 * hmX * (ox + 1) / p.Mortar; }
                        else { int k = ox - p.Mortar; double b0 = x0 + hmX, b1 = x0 + w - hmX; xa = b0 + (b1 - b0) * k / bodyW; xb = b0 + (b1 - b0) * (k + 1) / bodyW; }
                        var c = Pick(src, xa, xb, ya, yb, p.Sample);
                        cell[oy, ox, 0] = c.r; cell[oy, ox, 1] = c.g; cell[oy, ox, 2] = c.b;
                    }
                }
                cells.Add(cell);
            }
            data.Add(cells);
            info.CellsPerRow.Add(cells.Count);
        }
        info.RowsFound = data.Count;

        int nr = p.Rows ?? data.Count - data.Count % 2;
        int outW = p.Columns * p.BrickW, outH = nr * p.BrickH;
        var img = new Img(outW, outH);
        for (int k = 0; k < nr; k++)
        {
            var rowCells = data[k % data.Count];
            int shift = k % 2 == 0 ? 0 : (p.Shift ?? p.BrickW / 2);
            for (int j = 0; j < p.Columns; j++)
            {
                var cell = rowCells[j % rowCells.Count];
                for (int sy = 0; sy < p.BrickH; sy++)
                    for (int sx = 0; sx < p.BrickW; sx++)
                    {
                        int x = (j * p.BrickW + sx + shift) % outW;
                        img.Set(x, k * p.BrickH + sy, cell[sy, sx, 0], cell[sy, sx, 1], cell[sy, sx, 2]);
                    }
            }
        }
        return p.Colors > 0 ? Quantize.Apply(img, p.Colors) : img;
    }

    /// <summary>小区画 [xa,xb)×[ya,yb)（画素。端はつなげる）から1色を選ぶ。小区画の中心の 70% だけを見る（ドットの境目のにじみを避ける）。</summary>
    static (int r, int g, int b) Pick(Img src, double xa, double xb, double ya, double yb, string mode)
    {
        double cx = (xa + xb) / 2, cy = (ya + yb) / 2, hw = Math.Max(0.5, (xb - xa) * 0.35), hh = Math.Max(0.5, (yb - ya) * 0.35);
        int x0 = (int)Math.Floor(cx - hw), x1 = Math.Max(x0 + 1, (int)Math.Ceiling(cx + hw));
        int y0 = (int)Math.Floor(cy - hh), y1 = Math.Max(y0 + 1, (int)Math.Ceiling(cy + hh));
        var px = new List<(int r, int g, int b)>();
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int o = (Mod(y, src.H) * src.W + Mod(x, src.W)) * 4;
                px.Add((src.P[o], src.P[o + 1], src.P[o + 2]));
            }
        if (mode == "mean")
            return ((int)Math.Round(px.Average(c => c.r)), (int)Math.Round(px.Average(c => c.g)), (int)Math.Round(px.Average(c => c.b)));
        int mr = Med(px.Select(c => c.r)), mg = Med(px.Select(c => c.g)), mb = Med(px.Select(c => c.b));
        var best = px[0]; int bd = int.MaxValue;
        foreach (var c in px)
        {
            int d = (c.r - mr) * (c.r - mr) + (c.g - mg) * (c.g - mg) + (c.b - mb) * (c.b - mb);
            if (d < bd) { bd = d; best = c; }
        }
        return best;
    }

    static int Med(IEnumerable<int> v) { var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
    static int Mod(int a, int m) => ((a % m) + m) % m;
}
