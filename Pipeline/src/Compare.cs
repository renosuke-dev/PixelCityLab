namespace PixelPipeline;

/// <summary>作り直した画像と、今の整形済みの画像を比べる。</summary>
public static class Compare
{
    public const int Tolerance = 8;

    public sealed class Result
    {
        public bool SameSize;
        /// <summary>各色 ±8 以内の画素の割合（透明どうしは一致とみなす）。大きさが違えば -1。</summary>
        public double Match = -1;
        /// <summary>どちらかが不透明な画素だけで数えた一致率（切り抜きの部品で、透明な余白が一致率を押し上げないように）。</summary>
        public double OpaqueMatch = -1;
        /// <summary>色の割合の違い（0＝同じ割合、1＝まったく違う）。パレットの決まった絵（計算で作る絵）に使う。</summary>
        public double PaletteDistance = -1;
        public string SideBySide;
    }

    public static Result Run(Img ours, Img reference, string sideBySidePath)
    {
        var res = new Result { SameSize = ours.W == reference.W && ours.H == reference.H };
        if (res.SameSize)
        {
            int match = 0, total = ours.W * ours.H, opaque = 0, opaqueMatch = 0;
            for (int i = 0; i < ours.P.Length; i += 4)
            {
                bool ta = ours.P[i + 3] == 0, tb = reference.P[i + 3] == 0;
                if (ta && tb) { match++; continue; }
                opaque++;
                if (ta != tb) continue;
                if (Math.Abs(ours.P[i] - reference.P[i]) <= Tolerance && Math.Abs(ours.P[i + 1] - reference.P[i + 1]) <= Tolerance &&
                    Math.Abs(ours.P[i + 2] - reference.P[i + 2]) <= Tolerance) { match++; opaqueMatch++; }
            }
            res.Match = match / (double)total;
            res.OpaqueMatch = opaque > 0 ? opaqueMatch / (double)opaque : 1;
        }
        res.PaletteDistance = HistogramDistance(ours, reference);
        res.SideBySide = sideBySidePath;
        SaveSideBySide(ours, reference, sideBySidePath);
        return res;
    }

    /// <summary>色ごとの画素の割合の差（全変動距離）。色は 16段階にまとめて数える。</summary>
    static double HistogramDistance(Img a, Img b)
    {
        Dictionary<int, double> H(Img img)
        {
            var d = new Dictionary<int, double>();
            int n = 0;
            for (int i = 0; i < img.P.Length; i += 4)
            {
                if (img.P[i + 3] == 0) continue;
                int k = (img.P[i] >> 4) << 8 | (img.P[i + 1] >> 4) << 4 | (img.P[i + 2] >> 4);
                d[k] = d.TryGetValue(k, out double c) ? c + 1 : 1;
                n++;
            }
            foreach (var key in d.Keys.ToList()) d[key] /= Math.Max(1, n);
            return d;
        }
        var ha = H(a);
        var hb = H(b);
        double sum = 0;
        foreach (var k in ha.Keys.Union(hb.Keys))
            sum += Math.Abs((ha.TryGetValue(k, out var x) ? x : 0) - (hb.TryGetValue(k, out var y) ? y : 0));
        return sum / 2;
    }

    /// <summary>左：今の整形済み、中：作り直し、右：差（±8 を超えた画素を赤）。小さい絵は拡大する。透明は市松模様。</summary>
    static void SaveSideBySide(Img ours, Img reference, string path)
    {
        int s = Math.Max(1, 384 / Math.Max(Math.Max(ours.W, reference.W), Math.Max(ours.H, reference.H)));
        var a = OnChecker(reference).Scale(s);
        var b = OnChecker(ours).Scale(s);
        Img diff = null;
        if (ours.W == reference.W && ours.H == reference.H)
        {
            diff = new Img(ours.W, ours.H);
            for (int y = 0; y < ours.H; y++)
                for (int x = 0; x < ours.W; x++)
                {
                    var p = ours.Get(x, y);
                    var q = reference.Get(x, y);
                    bool same = (p.a == 0 && q.a == 0) || ((p.a == 0) == (q.a == 0) &&
                        Math.Abs(p.r - q.r) <= Tolerance && Math.Abs(p.g - q.g) <= Tolerance && Math.Abs(p.b - q.b) <= Tolerance);
                    int l = (int)Img.Luma(q.r, q.g, q.b) / 3 + 40;
                    if (same) diff.Set(x, y, l, l, l);
                    else diff.Set(x, y, 230, 40, 40);
                }
            diff = diff.Scale(s);
        }
        int gap = 8;
        int w = a.W + b.W + (diff?.W ?? 0) + gap * 4, h = Math.Max(a.H, b.H) + gap * 2;
        var sheet = new Img(w, h);
        sheet.Fill(30, 30, 34);
        sheet.Paste(a, gap, gap);
        sheet.Paste(b, gap * 2 + a.W, gap);
        if (diff != null) sheet.Paste(diff, gap * 3 + a.W + b.W, gap);
        sheet.Save(path);
    }

    static Img OnChecker(Img img)
    {
        var o = new Img(img.W, img.H);
        for (int y = 0; y < img.H; y++)
            for (int x = 0; x < img.W; x++)
            {
                var (r, g, b, a) = img.Get(x, y);
                if (a == 0)
                {
                    int c = ((x / 4 + y / 4) % 2 == 0) ? 90 : 120;
                    o.Set(x, y, c, c, c);
                }
                else o.Set(x, y, r, g, b);
            }
        return o;
    }
}
