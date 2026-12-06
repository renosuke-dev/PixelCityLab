namespace PixelPipeline;

/// <summary>
/// 減色（メディアンカット）。相談役は Pillow の MEDIANCUT を使っていた。箱の選び方と色の当て方が Pillow と同じとは限らない
/// （ここでは「画素の多い箱から、色の幅がいちばん広い向きに、画素数の中央で切る」「各画素はいちばん近い色に当てる」）。
/// </summary>
public static class Quantize
{
    public sealed class Result
    {
        public int[] Index;          // 画素ごとのパレットの番号（使わない画素は -1）
        public (int r, int g, int b)[] Palette;
    }

    /// <summary>mask が true の画素は数えない（-1 になる）。</summary>
    public static Result MedianCut(Img img, int colors, bool[] mask = null)
    {
        var hist = new Dictionary<int, int>();
        for (int i = 0, p = 0; i < img.P.Length; i += 4, p++)
        {
            if (mask != null && mask[p]) continue;
            int key = img.P[i] << 16 | img.P[i + 1] << 8 | img.P[i + 2];
            hist[key] = hist.TryGetValue(key, out int c) ? c + 1 : 1;
        }
        var entries = hist.Select(kv => (rgb: kv.Key, count: kv.Value)).OrderBy(e => e.rgb).ToList();

        var boxes = new List<List<(int rgb, int count)>> { entries };
        while (boxes.Count < colors)
        {
            // 分けられる箱のうち、画素の多いもの
            int pick = -1;
            long bestCount = -1;
            for (int b = 0; b < boxes.Count; b++)
            {
                if (boxes[b].Count < 2) continue;
                long n = boxes[b].Sum(e => (long)e.count);
                if (n > bestCount)
                {
                    bestCount = n;
                    pick = b;
                }
            }
            if (pick < 0) break;

            var box = boxes[pick];
            int axis = WidestAxis(box);
            box.Sort((a, c) =>
            {
                int va = Channel(a.rgb, axis), vc = Channel(c.rgb, axis);
                return va != vc ? va.CompareTo(vc) : a.rgb.CompareTo(c.rgb);
            });
            long half = bestCount / 2, acc = 0;
            int cut = 1;
            for (int i = 0; i < box.Count - 1; i++)
            {
                acc += box[i].count;
                cut = i + 1;
                if (acc >= half) break;
            }
            boxes[pick] = box.GetRange(0, cut);
            boxes.Add(box.GetRange(cut, box.Count - cut));
        }

        var palette = boxes.Select(b =>
        {
            double n = b.Sum(e => (double)e.count);
            double r = b.Sum(e => (double)Channel(e.rgb, 0) * e.count) / n;
            double g = b.Sum(e => (double)Channel(e.rgb, 1) * e.count) / n;
            double bl = b.Sum(e => (double)Channel(e.rgb, 2) * e.count) / n;
            return ((int)Math.Round(r), (int)Math.Round(g), (int)Math.Round(bl));
        }).ToArray();

        var index = new int[img.W * img.H];
        var cache = new Dictionary<int, int>();
        for (int i = 0, p = 0; i < img.P.Length; i += 4, p++)
        {
            if (mask != null && mask[p])
            {
                index[p] = -1;
                continue;
            }
            int key = img.P[i] << 16 | img.P[i + 1] << 8 | img.P[i + 2];
            if (!cache.TryGetValue(key, out int best))
            {
                best = Nearest(palette, img.P[i], img.P[i + 1], img.P[i + 2]);
                cache[key] = best;
            }
            index[p] = best;
        }
        return new Result { Index = index, Palette = palette };
    }

    /// <summary>画像そのものを減色する（α は保つ）。</summary>
    public static Img Apply(Img img, int colors)
    {
        var mask = new bool[img.W * img.H];
        for (int p = 0; p < mask.Length; p++) mask[p] = img.P[p * 4 + 3] == 0;
        var q = MedianCut(img, colors, mask);
        var o = img.Clone();
        for (int p = 0; p < mask.Length; p++)
        {
            if (q.Index[p] < 0) continue;
            var c = q.Palette[q.Index[p]];
            o.P[p * 4] = (byte)c.r;
            o.P[p * 4 + 1] = (byte)c.g;
            o.P[p * 4 + 2] = (byte)c.b;
        }
        return o;
    }

    public static int Nearest((int r, int g, int b)[] palette, int r, int g, int b)
    {
        int best = 0, bestD = int.MaxValue;
        for (int k = 0; k < palette.Length; k++)
        {
            int dr = palette[k].r - r, dg = palette[k].g - g, db = palette[k].b - b;
            int d = dr * dr + dg * dg + db * db;
            if (d < bestD)
            {
                bestD = d;
                best = k;
            }
        }
        return best;
    }

    static int Channel(int rgb, int axis) => (rgb >> (16 - 8 * axis)) & 0xFF;

    static int WidestAxis(List<(int rgb, int count)> box)
    {
        int best = 0, bestRange = -1;
        for (int a = 0; a < 3; a++)
        {
            int min = 255, max = 0;
            foreach (var e in box)
            {
                int v = Channel(e.rgb, a);
                if (v < min) min = v;
                if (v > max) max = v;
            }
            if (max - min > bestRange)
            {
                bestRange = max - min;
                best = a;
            }
        }
        return best;
    }
}
