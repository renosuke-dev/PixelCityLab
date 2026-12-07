namespace PixelPipeline;

/// <summary>
/// 計算で描く建物と設備の絵（2026-12-07 Phase 2 建物と設備）。最終のドット数で描く（1マス128ドット）。
/// 光の明暗と落ち影は描かない（上下の明暗だけ）。乱数は Pcg（種で決まる）。
/// 看板の文字は、5×7 のドットの文字を cell 倍にして描く（英字の大文字と空白だけ）。
/// </summary>
public static class Facade2
{
    static (int r, int g, int b) Hex(string h) => (Convert.ToInt32(h.Substring(1, 2), 16), Convert.ToInt32(h.Substring(3, 2), 16), Convert.ToInt32(h.Substring(5, 2), 16));
    static void Put(Img img, int x, int y, string hex) { var (r, g, b) = Hex(hex); img.Set(x, y, r, g, b); }
    static void PutWrap(Img img, int x, int y, string hex) => Put(img, ((x % img.W) + img.W) % img.W, ((y % img.H) + img.H) % img.H, hex);

    /// <summary>重み付きで色を1つ選ぶ（weights の合計は1でなくてよい）。</summary>
    static string Pick(Pcg rng, string[] cols, double[] weights)
    {
        double t = rng.Random() * weights.Sum();
        for (int i = 0; i < cols.Length; i++) { t -= weights[i]; if (t < 0) return cols[i]; }
        return cols[^1];
    }

    // ---- ドットの文字（5×7） ----

    static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
        ['C'] = new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." },
        ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
        ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
        ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
        ['G'] = new[] { ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####" },
        ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
        ['I'] = new[] { "###", ".#.", ".#.", ".#.", ".#.", ".#.", "###" },
        ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." },
        ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
        ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
        ['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" },
        ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
        ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
        ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
        ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
        ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
        ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
        ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." },
        ['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "#.#.#", ".#.#." },
        ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
        ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
        ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
        [' '] = new[] { "...", "...", "...", "...", "...", "...", "..." },
    };

    /// <summary>文字列の幅（ドット）。文字の間は cell（1マス分）。</summary>
    public static int TextWidth(string text, int cell) =>
        text.Sum(ch => Glyphs[ch][0].Length * cell) + Math.Max(0, text.Length - 1) * cell;

    /// <summary>文字を描く。左上 (x, y)。文字の色は、いちばん下の1マス分だけ lower（上下の明暗）。</summary>
    public static void DrawText(Img img, string text, int x, int y, int cell, string fill, string lower)
    {
        foreach (char ch in text.ToUpperInvariant())
        {
            if (!Glyphs.TryGetValue(ch, out var g)) throw new ArgumentException($"文字 '{ch}' はドットの文字にありません（英字の大文字と空白だけ）");
            for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < g[gy].Length; gx++)
                {
                    if (g[gy][gx] != '#') continue;
                    for (int dy = 0; dy < cell; dy++)
                        for (int dx = 0; dx < cell; dx++)
                        {
                            int px = x + gx * cell + dx, py = y + gy * cell + dy;
                            if (px < 0 || py < 0 || px >= img.W || py >= img.H) continue;
                            Put(img, px, py, gy == 6 && dy >= cell / 2 ? lower : fill);
                        }
                }
            x += g[0].Length * cell + cell;
        }
    }

    /// <summary>看板の色の組（板の地4色、小口の暗い色、上の明るい行、縁取り、文字、文字の下）。</summary>
    public sealed record SignPalette(string[] Ground, string Edge, string TopRow, string Border, string BorderLow, string Letter, string LetterLow);

    public static SignPalette Palette(string name) => name switch
    {
        // 深い緑の地に生成り（角のカフェ。前の看板の板と同じ色）
        "green" => new(new[] { "#36523F", "#324D3B", "#3A5843", "#2F4A3A" }, "#22382B", "#446650", "#E3D8BE", "#CFC3A6", "#ECE2CA", "#D6CAAE"),
        // 紺の地に生成り
        "navy" => new(new[] { "#2F3D57", "#2B3851", "#34435E", "#28344B" }, "#1C2638", "#3E4E6B", "#E3D8BE", "#CFC3A6", "#ECE2CA", "#D6CAAE"),
        // 赤茶の地に生成り
        "red" => new(new[] { "#8A3A2E", "#82362B", "#924033", "#7A3229" }, "#5A241D", "#9E4B3C", "#E8DCC0", "#D3C6A6", "#F0E6CE", "#DCCFB2"),
        // 生成りの地に焦げ茶の文字
        "cream" => new(new[] { "#E3D8BE", "#DCD1B6", "#E8DEC6", "#D6CAAE" }, "#A89C80", "#EFE7D2", "#5A3B2A", "#4A3022", "#4E3426", "#3E281C"),
        // 白の地に赤の文字（大きな店）
        "white" => new(new[] { "#E9E6DE", "#E2DFD6", "#EEEBE4", "#DCD8CF" }, "#A9A59C", "#F4F2EC", "#B4483A", "#9A3D31", "#B4483A", "#983A2E"),
        _ => throw new ArgumentException("知らない看板の色：" + name),
    };

    /// <summary>
    /// 文字の入った看板（w×h）。塗装した板：地は横の木目（ごく薄い横の線）、外周1ドットは小口の暗い色、上の行は少し明るい。
    /// 縁取りは外から inset ドット内側に1ドット幅。文字は cell 倍の 5×7 の文字で、板の中央に置く。
    /// </summary>
    public static Img SignText(int w, int h, string text, int cell, int inset, string palette, ulong seed)
    {
        var pal = Palette(palette);
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
        {
            int grain = rng.Integers(4);
            for (int x = 0; x < w; x++)
            {
                double r = rng.Random();
                Put(img, x, y, r < 0.6 ? pal.Ground[0] : r < 0.8 ? pal.Ground[grain % 2 == 0 ? 1 : 2] : pal.Ground[3]);
            }
        }
        for (int x = 0; x < w; x++) { Put(img, x, 0, pal.Edge); Put(img, x, h - 1, pal.Edge); Put(img, x, 1, pal.TopRow); }
        for (int y = 0; y < h; y++) { Put(img, 0, y, pal.Edge); Put(img, w - 1, y, pal.Edge); }
        if (inset > 0)
        {
            for (int x = inset; x < w - inset; x++) { Put(img, x, inset, pal.Border); Put(img, x, h - 1 - inset, pal.BorderLow); }
            for (int y = inset; y < h - inset; y++) { Put(img, inset, y, pal.Border); Put(img, w - 1 - inset, y, pal.Border); }
        }
        text = text.ToUpperInvariant();
        int tw = TextWidth(text, cell), th = 7 * cell;
        if (tw > w - 2 * (inset + 2) || th > h - 2 * (inset + 2))
            throw new ArgumentException($"文字が看板に入りません（文字 {tw}×{th}、看板 {w}×{h}）");
        DrawText(img, text, (w - tw) / 2, (h - th) / 2, cell, pal.Letter, pal.LetterLow);
        return img;
    }

    // ---- テラスの敷石 ----

    /// <summary>
    /// 敷石（テラスの床）。size×size のタイル。高さ16ドットの段に、幅16・24・32ドットの石を並べ、段ごとに8ドット単位でずらす。
    /// 目地は石の下の行と右の列の1ドット（#8C877C）。石ごとに地の色を変え、1ドットのまだらを付ける。
    /// 歩道（赤いレンガ）と基礎の石積みより、少し灰色寄りの色。
    /// </summary>
    public static Img Paving(int size, ulong seed)
    {
        var rng = new Pcg(seed);
        string[][] stones =
        {
            new[] { "#C3BBAB", "#BBB3A3", "#CAC2B2", "#B2AA9A" },
            new[] { "#BDB5A4", "#B5AD9C", "#C4BCAB", "#ACA493" },
            new[] { "#C8C0AF", "#C0B8A7", "#CFC7B6", "#B7AF9E" },
            new[] { "#B8B1A2", "#B0A99A", "#BFB8A9", "#A8A192" },
            new[] { "#C6BFB2", "#BEB7AA", "#CDC6B9", "#B5AEA1" },
        };
        double[] w = { 0.62, 0.18, 0.13, 0.07 };
        const string joint = "#8C877C";
        var img = new Img(size, size);
        int rowH = 16;
        for (int row = 0; row < size / rowH; row++)
        {
            // 段の中の石の幅（合計 size）
            var widths = new List<int>();
            int left = size;
            while (left > 0)
            {
                int[] choices = left switch { 16 => new[] { 16 }, 24 => new[] { 24 }, 32 => new[] { 16, 32 }, 40 => new[] { 16, 24 }, _ => new[] { 16, 24, 32 } };
                int c = choices[rng.Integers(choices.Length)];
                widths.Add(c); left -= c;
            }
            int shift = 8 * rng.Integers(size / 8);
            int x0 = shift;
            foreach (int sw in widths)
            {
                var pal = stones[rng.Integers(stones.Length)];
                for (int yy = 0; yy < rowH; yy++)
                    for (int xx = 0; xx < sw; xx++)
                    {
                        bool isJoint = yy == rowH - 1 || xx == sw - 1;
                        PutWrap(img, x0 + xx, row * rowH + yy, isJoint ? joint : Pick(rng, pal, w));
                    }
                x0 += sw;
            }
        }
        return img;
    }

    // ---- 塗装・金属の下地（色はマテリアルの Base Color で付ける） ----

    /// <summary>
    /// 塗装や金属の下地。明るい灰色（平均 #D8D8D8 付近）に1ドットのまだら。マテリアルの Base Color（色÷0.85）を掛けて色を付ける。
    /// 小さな設備（街灯、ベンチの脚、ポストなど）の色の面に使い、無地の面にしないため。
    /// </summary>
    public static Img PaintBase(int size, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] cols = { "#D8D8D8", "#D2D2D2", "#DEDEDE", "#CCCCCC", "#E3E3E3" };
        double[] w = { 0.55, 0.18, 0.15, 0.07, 0.05 };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) Put(img, x, y, Pick(rng, cols, w));
        return img;
    }
}
