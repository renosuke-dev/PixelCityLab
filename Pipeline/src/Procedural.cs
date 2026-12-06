namespace PixelPipeline;

/// <summary>
/// 計算で作る絵（芝生、車道）。04_snippets.py の make_grass / make_road と同じ手順と値。
/// 乱数の実装が numpy と違うので、同じ種でも同じ絵にはならない（色の割合と見た目の性質が同じになる）。
/// 「周期境界のなめらかなノイズ」は、numpy では FFT でぼかしていた。ここでは同じ幅のガウスぼかしを、端をつないで（周期的に）かける。
/// FFT の exp(−2π²σ²f²) は、空間ではσ のガウスぼかしと同じ。
/// </summary>
public static class Procedural
{
    public static readonly int[][] GrassPalette =
    {
        new[] { 44, 88, 34 }, new[] { 54, 102, 36 }, new[] { 63, 114, 38 }, new[] { 72, 126, 40 },
        new[] { 82, 137, 43 }, new[] { 93, 147, 47 }, new[] { 106, 157, 52 }, new[] { 122, 168, 58 },
    };

    public static readonly int[][] RoadPalette =
    {
        new[] { 38, 33, 33 }, new[] { 52, 46, 45 }, new[] { 62, 55, 53 }, new[] { 70, 63, 60 },
        new[] { 78, 70, 67 }, new[] { 87, 79, 75 }, new[] { 98, 90, 85 }, new[] { 116, 108, 101 },
    };

    public static Img Grass(int n, ulong seed)
    {
        var rng = new Pcg(seed);
        var v = Combine(n, (0.30, Smooth(n, 40, rng)), (0.45, Smooth(n, 9, rng)), (0.35, Smooth(n, 1.6, rng)));
        var bl = new double[n * n];
        for (int i = 0; i < 26000; i++)
        {
            // 葉：縦に2〜4ドットの線。明るいものと暗いもの
            int x = rng.Integers(n), y = rng.Integers(n), L = rng.Integers(2, 5);
            double s = rng.Choice(new[] { -1.0, 1.0 }, new[] { 0.45, 0.55 }) * rng.Uniform(0.8, 1.6);
            for (int k = 0; k < L; k++) bl[Mod(y - k, n) * n + x] = s * (0.6 + 0.4 * k / L);
            if (rng.Random() < 0.35) bl[Mod(y - L, n) * n + Mod(x + rng.Choice(new[] { -1, 1 }), n)] = s;
        }
        for (int i = 0; i < v.Length; i++) v[i] += bl[i];
        Normalize(v);
        return ToPalette(n, v, GrassPalette, 2.2);
    }

    public static Img Road(int n, ulong seed)
    {
        var rng = new Pcg(seed);
        var v = Combine(n, (0.45, Smooth(n, 45, rng)), (0.35, Smooth(n, 10, rng)), (0.55, Smooth(n, 1.2, rng)));
        var ag = new double[n * n];
        for (int i = 0; i < 5200; i++)
        {
            // 小石の粒：1〜3ドット角
            int x = rng.Integers(n), y = rng.Integers(n);
            int k = rng.Choice(new[] { 1, 2, 2, 3 });
            double val = rng.Choice(new[] { 1.6, 2.2, -1.4 }, new[] { 0.5, 0.25, 0.25 });
            for (int dy = 0; dy < k; dy++)
            {
                int w = rng.Random() < 0.7 ? k : Math.Max(1, k - 1);
                for (int dx = 0; dx < w; dx++) ag[Mod(y + dy, n) * n + Mod(x + dx, n)] = val;
            }
        }
        for (int i = 0; i < v.Length; i++) v[i] += ag[i];
        for (int c = 0; c < 7; c++)
        {
            // 細いひび
            int x = rng.Integers(n), y = rng.Integers(n), L = rng.Integers(18, 50);
            int dx = rng.Choice(new[] { -1, 1 }), dy = rng.Choice(new[] { -1, 0, 1 });
            for (int k = 0; k < L; k++)
            {
                v[Mod(y, n) * n + Mod(x, n)] = -3.2;
                if (rng.Random() < 0.6) x += dx;
                if (rng.Random() < 0.5) y += dy == 0 ? rng.Choice(new[] { -1, 1 }) : dy;
            }
        }
        Normalize(v);
        return ToPalette(n, v, RoadPalette, 2.4);
    }

    static double[] Combine(int n, params (double w, double[] f)[] parts)
    {
        var v = new double[n * n];
        foreach (var (w, f) in parts)
            for (int i = 0; i < v.Length; i++) v[i] += w * f[i];
        return v;
    }

    /// <summary>白色雑音を、端をつないだガウスぼかし（σ＝scale）でならし、平均0・標準偏差1にする。</summary>
    static double[] Smooth(int n, double sigma, Pcg rng)
    {
        var a = new double[n * n];
        for (int i = 0; i < a.Length; i++) a[i] = rng.Normal();
        int radius = Math.Min(n / 2, (int)Math.Ceiling(sigma * 4));
        var kernel = new double[2 * radius + 1];
        double sum = 0;
        for (int k = -radius; k <= radius; k++)
        {
            kernel[k + radius] = Math.Exp(-k * k / (2 * sigma * sigma));
            sum += kernel[k + radius];
        }
        for (int k = 0; k < kernel.Length; k++) kernel[k] /= sum;

        var tmp = new double[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double s = 0;
                for (int k = -radius; k <= radius; k++) s += kernel[k + radius] * a[y * n + Mod(x + k, n)];
                tmp[y * n + x] = s;
            }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double s = 0;
                for (int k = -radius; k <= radius; k++) s += kernel[k + radius] * tmp[Mod(y + k, n) * n + x];
                a[y * n + x] = s;
            }
        Normalize(a);
        return a;
    }

    static void Normalize(double[] v)
    {
        double mean = v.Average();
        double sd = Math.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / v.Length);
        for (int i = 0; i < v.Length; i++) v[i] = (v[i] - mean) / sd;
    }

    /// <summary>((v + range) / (2×range) × 色数) の整数部（0へ切り捨て）を、0〜色数−1 に収めて色にする。</summary>
    static Img ToPalette(int n, double[] v, int[][] pal, double range)
    {
        var img = new Img(n, n);
        for (int i = 0; i < v.Length; i++)
        {
            int q = (int)((v[i] + range) / (2 * range) * pal.Length);
            q = Math.Clamp(q, 0, pal.Length - 1);
            img.Set(i % n, i / n, pal[q][0], pal[q][1], pal[q][2]);
        }
        return img;
    }

    static int Mod(int a, int m) => ((a % m) + m) % m;
}
