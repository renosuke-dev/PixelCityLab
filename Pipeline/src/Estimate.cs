namespace PixelPipeline;

/// <summary>
/// 原案の画像から、全体が何ドットか（1ドットが何画素か）を推定する。
/// 方法：明るさの横（縦）方向の差の絶対値を列（行）ごとに足した信号を作る。ドットの境目は等間隔に並ぶので、
/// この信号を「全体を N ドットとしたときの周波数」で調べ（N を 0.25 刻みで動かす離散フーリエ変換）、強さが最大の8割以上の山のうち、
/// N が最も小さいものを選ぶ（境目の列は N の倍数の周波数にも山を作るため、いちばん低い山が本当のドット数）。
/// 画像生成の絵は格子が不ぞろいなので、山が鈍る。当たるかどうかを確かめるための処理。
/// </summary>
public static class Estimate
{
    public sealed class Result
    {
        public double Dots;
        public double PixelsPerDot;
        public List<(double dots, double power)> Peaks = new();
    }

    public static Result Run(Img img, double minDots = 40, double maxDots = 320)
    {
        int W = img.W, H = img.H;
        var gx = new double[W];
        var gy = new double[H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var (r, g, b, _) = img.Get(x, y);
                // 背景色（マゼンタ）の画素は数えない（部品の輪郭は等間隔に並ばないため）
                if (Ops.KeyWide(r, g, b)) continue;
                double l = Img.Luma(r, g, b);
                if (x + 1 < W)
                {
                    var q = img.Get(x + 1, y);
                    if (!Ops.KeyWide(q.r, q.g, q.b)) gx[x] += Math.Abs(Img.Luma(q.r, q.g, q.b) - l);
                }
                if (y + 1 < H)
                {
                    var q = img.Get(x, y + 1);
                    if (!Ops.KeyWide(q.r, q.g, q.b)) gy[y] += Math.Abs(Img.Luma(q.r, q.g, q.b) - l);
                }
            }
        // 境目の信号は、列の境目（x と x+1 の間）にある
        var candidates = new List<(double dots, double power)>();
        for (double n = minDots; n <= maxDots; n += 0.25)
        {
            double p = Power(gx, n / W) + Power(gy, n / H);
            candidates.Add((n, p));
        }
        double max = candidates.Max(c => c.power);
        var peaks = new List<(double dots, double power)>();
        for (int i = 1; i + 1 < candidates.Count; i++)
            if (candidates[i].power >= candidates[i - 1].power && candidates[i].power >= candidates[i + 1].power)
                peaks.Add((candidates[i].dots, candidates[i].power / max));
        var strong = peaks.Where(p => p.power >= 0.9).OrderBy(p => p.dots).ToList();
        var pick = strong.Count > 0 ? strong[0] : peaks.OrderByDescending(p => p.power).First();
        return new Result
        {
            Dots = pick.dots,
            PixelsPerDot = W / pick.dots,
            Peaks = peaks.OrderByDescending(p => p.power).Take(4).ToList(),
        };
    }

    /// <summary>信号の、周波数 f（1画素あたりの周期の数）の強さ（平均を引いてから）。</summary>
    static double Power(double[] s, double f)
    {
        double mean = s.Average(), re = 0, im = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double a = 2 * Math.PI * f * (i + 0.5);
            re += (s[i] - mean) * Math.Cos(a);
            im += (s[i] - mean) * Math.Sin(a);
        }
        return (re * re + im * im) / s.Length;
    }
}
