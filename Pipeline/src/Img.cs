namespace PixelPipeline;

/// <summary>RGBA 8ビットの画像。P は左上から1行ずつ、1画素4バイト。</summary>
public sealed class Img
{
    public readonly int W;
    public readonly int H;
    public readonly byte[] P;

    public Img(int w, int h)
    {
        W = w;
        H = h;
        P = new byte[w * h * 4];
    }

    public static Img Load(string path) => Png.Load(path);
    public void Save(string path) => Png.Save(this, path);

    public int Index(int x, int y) => (y * W + x) * 4;
    public byte A(int x, int y) => P[Index(x, y) + 3];

    public (int r, int g, int b, int a) Get(int x, int y)
    {
        int o = Index(x, y);
        return (P[o], P[o + 1], P[o + 2], P[o + 3]);
    }

    public void Set(int x, int y, int r, int g, int b, int a = 255)
    {
        int o = Index(x, y);
        P[o] = Clamp(r);
        P[o + 1] = Clamp(g);
        P[o + 2] = Clamp(b);
        P[o + 3] = Clamp(a);
    }

    public static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
    public static byte Clamp(double v) => Clamp((int)Math.Round(v, MidpointRounding.ToEven));

    public Img Clone()
    {
        var c = new Img(W, H);
        Buffer.BlockCopy(P, 0, c.P, 0, P.Length);
        return c;
    }

    public Img Crop(int x0, int y0, int w, int h)
    {
        var c = new Img(w, h);
        for (int y = 0; y < h; y++)
            Buffer.BlockCopy(P, Index(x0, y0 + y), c.P, y * w * 4, w * 4);
        return c;
    }

    /// <summary>最近傍で拡大（比較画像用）。</summary>
    public Img Scale(int s)
    {
        var c = new Img(W * s, H * s);
        for (int y = 0; y < c.H; y++)
            for (int x = 0; x < c.W; x++)
                Buffer.BlockCopy(P, Index(x / s, y / s), c.P, c.Index(x, y), 4);
        return c;
    }

    public void Paste(Img src, int dx, int dy)
    {
        for (int y = 0; y < src.H; y++)
        {
            int ty = dy + y;
            if (ty < 0 || ty >= H) continue;
            for (int x = 0; x < src.W; x++)
            {
                int tx = dx + x;
                if (tx < 0 || tx >= W) continue;
                Buffer.BlockCopy(src.P, src.Index(x, y), P, Index(tx, ty), 4);
            }
        }
    }

    public void Fill(int r, int g, int b, int a = 255)
    {
        for (int i = 0; i < P.Length; i += 4)
        {
            P[i] = (byte)r;
            P[i + 1] = (byte)g;
            P[i + 2] = (byte)b;
            P[i + 3] = (byte)a;
        }
    }

    /// <summary>不透明（α&gt;0）な画素の色の種類。</summary>
    public int CountColors()
    {
        var set = new HashSet<int>();
        for (int i = 0; i < P.Length; i += 4)
            if (P[i + 3] > 0) set.Add(P[i] << 16 | P[i + 1] << 8 | P[i + 2]);
        return set.Count;
    }

    public static double Luma(int r, int g, int b) => (r + g + b) / 3.0;
}

/// <summary>HSV（colorsys と同じ定義。h・s・v とも 0〜1）。</summary>
public static class Hsv
{
    public static (double h, double s, double v) FromRgb(double r, double g, double b)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double v = max;
        if (min == max) return (0, 0, v);
        double s = (max - min) / max;
        double rc = (max - r) / (max - min), gc = (max - g) / (max - min), bc = (max - b) / (max - min);
        double h = r == max ? bc - gc : g == max ? 2.0 + rc - bc : 4.0 + gc - rc;
        h = (h / 6.0) % 1.0;
        if (h < 0) h += 1.0;
        return (h, s, v);
    }

    public static (double r, double g, double b) ToRgb(double h, double s, double v)
    {
        if (s == 0) return (v, v, v);
        int i = (int)(h * 6.0);
        double f = h * 6.0 - i;
        double p = v * (1.0 - s), q = v * (1.0 - s * f), t = v * (1.0 - s * (1.0 - f));
        switch (((i % 6) + 6) % 6)
        {
            case 0: return (v, t, p);
            case 1: return (q, v, p);
            case 2: return (p, v, t);
            case 3: return (p, q, v);
            case 4: return (t, p, v);
            default: return (v, p, q);
        }
    }
}

/// <summary>乱数（PCG32）。計算で作る絵に使う。numpy とは列が違う（同じ種でも同じ絵にはならない）。</summary>
public sealed class Pcg
{
    ulong _s;
    double? _spare;

    public Pcg(ulong seed)
    {
        _s = 0;
        Next();
        _s += seed;
        Next();
    }

    public uint Next()
    {
        ulong old = _s;
        _s = unchecked(old * 6364136223846793005UL + 1442695040888963407UL);
        uint x = (uint)(((old >> 18) ^ old) >> 27);
        int rot = (int)(old >> 59);
        return (x >> rot) | (x << ((-rot) & 31));
    }

    public double Random() => Next() / 4294967296.0;
    public int Integers(int maxExclusive) => (int)(Next() % (uint)maxExclusive);
    public int Integers(int min, int maxExclusive) => min + Integers(maxExclusive - min);
    public double Uniform(double a, double b) => a + (b - a) * Random();

    public double Normal()
    {
        if (_spare.HasValue)
        {
            double s = _spare.Value;
            _spare = null;
            return s;
        }
        double u, v, q;
        do
        {
            u = Random() * 2 - 1;
            v = Random() * 2 - 1;
            q = u * u + v * v;
        } while (q >= 1 || q == 0);
        double m = Math.Sqrt(-2 * Math.Log(q) / q);
        _spare = v * m;
        return u * m;
    }

    public T Choice<T>(T[] items) => items[Integers(items.Length)];

    public T Choice<T>(T[] items, double[] p)
    {
        double r = Random(), acc = 0;
        for (int i = 0; i < items.Length; i++)
        {
            acc += p[i];
            if (r < acc) return items[i];
        }
        return items[^1];
    }
}
