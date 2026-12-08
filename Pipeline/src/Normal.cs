namespace PixelPipeline;

/// <summary>
/// 並びの決まった絵（レンガ・石積み・歩道）から、ノーマルマップを作る（2026-12-07 Phase 2 塊A で道具にした）。
/// Phase 1（2026-12-06 見た目の上限テストの段階4）の作り方：高さ＝目地0・面1、面の中に画像の明るさの偏りを弱く足す。
/// 法線は高さの差（中央差分、端はつなげる）に倍率 slope を掛けて作る。
/// 当時のスクリプトは残っていなかったので、今の wall_brick_02_hi_n.png と比べて値を合わせた（README「ノーマルマップ」）。
/// 色の並び：R＝右（画像の +x）、G＝上（画像の −y。Unity の UV の v と同じ向き）、B＝外向き。0〜255 に (n+1)/2 で入れる。
/// </summary>
public static class Normal
{
    public sealed class Params
    {
        public int BrickW = 16, BrickH = 8;
        /// <summary>傾きの倍率（Phase 1 は 2.0）。</summary>
        public double Slope = 2.0;
        /// <summary>面の中の明るさの偏りを、高さに足す割合（明るさ 0〜1 の、1個の平均との差に掛ける）。</summary>
        public double LumWeight = 0.5;
        /// <summary>G の向き。+1＝画像の上が +G（Unity の既定）。</summary>
        public int GreenSign = 1;
        /// <summary>2026-12-08 塊B：目地が面より明るい絵（明るい目地）。目地を明るさの最大で探す。</summary>
        public bool LightMortar;
    }

    /// <summary>目地の位置。横目地は全段で同じ行、縦目地は段ごとに探す（画像の明るさがいちばん暗い列）。</summary>
    public static bool[] BrickMortar(Img img, int bw, int bh, out int rowOffset, out int[] colOffsets, bool lightMortar = false)
    {
        int w = img.W, h = img.H;
        double[] luma = new double[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b, _) = img.Get(x, y);
                luma[y * w + x] = Img.Luma(r, g, b);
                if (lightMortar) luma[y * w + x] = 255.0 - luma[y * w + x];
            }
        // 横目地：y % bh がいちばん暗い行
        rowOffset = 0;
        double best = double.MaxValue;
        for (int o = 0; o < bh; o++)
        {
            double s = 0; int n = 0;
            for (int y = o; y < h; y += bh) for (int x = 0; x < w; x++) { s += luma[y * w + x]; n++; }
            if (n > 0 && s / n < best) { best = s / n; rowOffset = o; }
        }
        // 段の区切り：横目地の次の行から次の横目地まで
        int courses = (h + bh - 1) / bh;
        colOffsets = new int[courses];
        var mask = new bool[w * h];
        for (int c = 0; c < courses; c++)
        {
            int y0 = c * bh + rowOffset + 1 - bh; // この段の最初の行（目地の次）
            double bestC = double.MaxValue; int bestO = 0;
            for (int o = 0; o < bw; o++)
            {
                double s = 0; int n = 0;
                for (int k = 0; k < bh - 1; k++)
                {
                    int y = Mod(y0 + k, h);
                    for (int x = o; x < w; x += bw) { s += luma[y * w + x]; n++; }
                }
                if (n > 0 && s / n < bestC) { bestC = s / n; bestO = o; }
            }
            colOffsets[c] = bestO;
            for (int k = 0; k < bh - 1; k++)
            {
                int y = Mod(y0 + k, h);
                for (int x = bestO; x < w; x += bw) mask[y * w + x] = true;
            }
        }
        for (int y = rowOffset; y < h; y += bh) for (int x = 0; x < w; x++) mask[y * w + x] = true;
        return mask;
    }

    /// <summary>レンガの並びの絵からノーマルマップを作る。</summary>
    public static Img FromBrick(Img img, Params p)
    {
        int w = img.W, h = img.H;
        // 2026-12-08 重さの対策と作り込みの見本 塊D：幅0なら目地なし（塗り壁など、並びのない絵。明るさの偏りだけを高さにする）
        var mortar = p.BrickW > 0 ? BrickMortar(img, p.BrickW, p.BrickH, out _, out _, p.LightMortar) : new bool[w * h];
        // 1個ごと（目地で区切られた連結した面）の平均の明るさ
        var label = new int[w * h];
        var sums = new List<double> { 0 };
        var counts = new List<int> { 0 };
        int next = 1;
        var stack = new Stack<int>();
        for (int i = 0; i < w * h; i++)
        {
            if (mortar[i] || label[i] != 0) continue;
            label[i] = next; stack.Push(i);
            double s = 0; int n = 0;
            while (stack.Count > 0)
            {
                int j = stack.Pop();
                int x = j % w, y = j / w;
                var (r, g, b, _) = img.Get(x, y);
                s += Img.Luma(r, g, b) / 255.0; n++;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int k = Mod(y + dy, h) * w + Mod(x + dx, w);
                    if (!mortar[k] && label[k] == 0) { label[k] = next; stack.Push(k); }
                }
            }
            sums.Add(s); counts.Add(n); next++;
        }
        var height = new double[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (mortar[i]) { height[i] = 0; continue; }
                var (r, g, b, _) = img.Get(x, y);
                double mean = sums[label[i]] / Math.Max(1, counts[label[i]]);
                height[i] = 1.0 + p.LumWeight * (Img.Luma(r, g, b) / 255.0 - mean);
            }
        return FromHeight(height, w, h, p.Slope, p.GreenSign);
    }

    public static Img FromHeight(double[] height, int w, int h, double slope, int greenSign)
    {
        var o = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double dx = (height[y * w + Mod(x + 1, w)] - height[y * w + Mod(x - 1, w)]) * 0.5 * slope;
                double dyImg = (height[Mod(y + 1, h) * w + x] - height[Mod(y - 1, h) * w + x]) * 0.5 * slope;
                // 画像の上（−y）を +G にする：高さの上向きの傾き = −dyImg
                double nx = -dx, ny = greenSign * dyImg, nz = 1.0;
                double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                o.Set(x, y, Img.Clamp((nx / len + 1) * 127.5), Img.Clamp((ny / len + 1) * 127.5), Img.Clamp((nz / len + 1) * 127.5));
            }
        return o;
    }

    /// <summary>2枚のノーマルマップの差（R・G の平均の絶対差、0〜255）と、±8 以内の画素の割合。</summary>
    public static (double meanAbs, double within8) Diff(Img a, Img b)
    {
        if (a.W != b.W || a.H != b.H) return (double.NaN, 0);
        double s = 0; int within = 0, n = a.W * a.H;
        for (int y = 0; y < a.H; y++)
            for (int x = 0; x < a.W; x++)
            {
                var p = a.Get(x, y); var q = b.Get(x, y);
                int dr = Math.Abs(p.r - q.r), dg = Math.Abs(p.g - q.g), db = Math.Abs(p.b - q.b);
                s += (dr + dg) / 2.0;
                if (dr <= 8 && dg <= 8 && db <= 8) within++;
            }
        return (s / n, (double)within / n);
    }

    static int Mod(int a, int m) => ((a % m) + m) % m;
}
