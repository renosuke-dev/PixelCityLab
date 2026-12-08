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
        // 2026-12-07 建物と設備の直し：数字（最高速度の標識）
        ['0'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
        ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
        ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
        ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
        ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
        ['6'] = new[] { "..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###." },
        ['7'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." },
        ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
        ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." },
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

    // ---- 塊B：住宅の色違いと、モダンな家 ----

    /// <summary>
    /// 色違い（今の絵から計算で作る）：画素ごとに色相を hue（0〜1）にそろえ、彩度を sat 倍、明るさを val 倍にする。
    /// 明暗の並び（瓦の段、すき間、色むら）は元の絵のまま残る。屋根の瓦の赤茶・緑がかった灰色に使う。
    /// </summary>
    /// <summary>2026-12-08 塊C：車体の緑（色相 90〜180°、彩度 0.15 以上）の画素だけ、色相を hue に、彩度と明るさに倍率を掛ける（色違い）。</summary>
    public static Img TintGreen(Img src, double hue, double sat, double val)
    {
        var o = src.Clone();
        for (int p = 0; p < src.W * src.H; p++)
        {
            int i = p * 4;
            // 透明な画素も変える（車の殻の縁で拾う、広げた色のため）
            var (h, s, v) = Hsv.FromRgb(src.P[i] / 255.0, src.P[i + 1] / 255.0, src.P[i + 2] / 255.0);
            if (h * 360 < 90 || h * 360 > 180 || s < 0.15) continue; // h は 0〜1、hue は度
            var (r, g, b) = Hsv.ToRgb(hue / 360.0, Math.Min(1, s * sat), Math.Min(1, v * val));
            o.P[i] = Img.Clamp(r * 255); o.P[i + 1] = Img.Clamp(g * 255); o.P[i + 2] = Img.Clamp(b * 255);
        }
        return o;
    }

    public static Img Recolor(Img src, double hue, double sat, double val)
    {
        var o = src.Clone();
        for (int p = 0; p < src.W * src.H; p++)
        {
            int i = p * 4;
            if (src.P[i + 3] == 0) continue;
            var (_, s, v) = Hsv.FromRgb(src.P[i] / 255.0, src.P[i + 1] / 255.0, src.P[i + 2] / 255.0);
            var (r, g, b) = Hsv.ToRgb(hue, Math.Min(1, s * sat), Math.Min(1, v * val));
            o.P[i] = Img.Clamp(r * 255); o.P[i + 1] = Img.Clamp(g * 255); o.P[i + 2] = Img.Clamp(b * 255);
        }
        return o;
    }

    /// <summary>
    /// 白い塗り壁（size×size のタイル）。わずかに黄みのある白に、1ドットのまだらと、2〜4ドットの小さな色むら（こて跡）。
    /// 真っ白にしない（光のにじみで白く飛ばないように、明るさは約0.88まで）。上下・左右の明暗は描かない。
    /// </summary>
    public static Img Render(int size, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] cols = { "#E2DDD1", "#DCD7CA", "#E7E2D7", "#D5CFC1", "#EBE7DD" };
        double[] w = { 0.55, 0.18, 0.15, 0.07, 0.05 };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) Put(img, x, y, Pick(rng, cols, w));
        // こて跡：少し暗い・明るい小さな斑（2〜4ドット）
        for (int k = 0; k < size * size / 90; k++)
        {
            int cx = rng.Integers(size), cy = rng.Integers(size), bw = 2 + rng.Integers(3), bh = 1 + rng.Integers(2);
            string c = rng.Random() < 0.6 ? "#D8D2C5" : "#E9E5DB";
            for (int yy = 0; yy < bh; yy++) for (int xx = 0; xx < bw; xx++) PutWrap(img, cx + xx, cy + yy, c);
        }
        return img;
    }

    /// <summary>
    /// 板張り（横の板。size×size のタイル）。板の高さ board ドット（8＝25cm）。板の下の行は重なりの暗い線、上の行は少し明るい（上下の明暗）。
    /// 板ごとに地の色を変え、横の木目（細い線）と、ところどころの継ぎ目（縦の1ドット）を描く。木の色は茶色（自然な木の色を少し落ち着かせた色）。
    /// </summary>
    public static Img WoodSiding(int size, int board, ulong seed)
    {
        var rng = new Pcg(seed);
        string[][] tones =
        {
            new[] { "#93694A", "#8A6144", "#9C7152", "#7F583D" },
            new[] { "#8C6346", "#835B40", "#956B4D", "#795339" },
            new[] { "#9A7050", "#90674A", "#A3795A", "#865E42" },
            new[] { "#875F43", "#7E583E", "#906849", "#744F37" },
        };
        double[] w = { 0.55, 0.2, 0.15, 0.1 };
        var img = new Img(size, size);
        for (int row = 0; row < size / board; row++)
        {
            var pal = tones[rng.Integers(tones.Length)];
            int joint = rng.Integers(size); // この板の継ぎ目の位置
            int grainY = 1 + rng.Integers(board - 3);
            for (int yy = 0; yy < board; yy++)
                for (int x = 0; x < size; x++)
                {
                    int y = row * board + yy;
                    string c = Pick(rng, pal, w);
                    if (yy == grainY && rng.Random() < 0.7) c = pal[3];
                    if (yy == 0) c = pal[2];                 // 上の行：少し明るい
                    if (yy == board - 1) c = "#4E3627";       // 下の行：重なりの暗い線
                    if (x == joint && yy < board - 1) c = "#5E4230"; // 継ぎ目
                    Put(img, x, y, c);
                }
        }
        return img;
    }

    /// <summary>
    /// コンクリート（size×size のタイル）。灰色の細かなまだらと、うすい色むら。panel＞0 なら、その間隔で型枠の目地（1ドットの線）と、
    /// 目地で区切った板ごとの小さな丸い穴（セパ穴、2ドット）を入れる。
    /// </summary>
    public static Img Concrete(int size, int panel, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] cols = { "#A9A59D", "#A3A097", "#AFABA3", "#9D998F", "#B5B1A9", "#97938A" };
        double[] w = { 0.42, 0.2, 0.16, 0.1, 0.07, 0.05 };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) Put(img, x, y, Pick(rng, cols, w));
        for (int k = 0; k < size * size / 70; k++)
        {
            int cx = rng.Integers(size), cy = rng.Integers(size), bw = 2 + rng.Integers(4), bh = 1 + rng.Integers(3);
            string c = rng.Random() < 0.5 ? "#9F9B92" : "#B0ACA4";
            for (int yy = 0; yy < bh; yy++) for (int xx = 0; xx < bw; xx++) PutWrap(img, cx + xx, cy + yy, c);
        }
        if (panel > 0)
        {
            for (int y = 0; y < size; y += panel) for (int x = 0; x < size; x++) Put(img, x, y, "#8E8A82");
            for (int x = 0; x < size; x += panel * 2) for (int y = 0; y < size; y++) Put(img, x, y, "#8E8A82");
            for (int py = 0; py < size; py += panel)
                for (int px = 0; px < size; px += panel / 2)
                {
                    int hx = px + panel / 4, hy = py + panel / 2;
                    PutWrap(img, hx, hy, "#7E7A72"); PutWrap(img, hx + 1, hy, "#7E7A72");
                }
        }
        return img;
    }

    /// <summary>
    /// モダンな窓（w×h）。細い濃い灰色の枠（外枠2ドット、上の行は少し明るい）と、panesX×panesY 枚のガラス。
    /// ガラスの色は今の窓 window_02 と同じ並び（上から下へ暗くなる。左の列と上の行は枠の陰）。下の端は2行の水切り（明るい灰色）。
    /// </summary>
    public static Img ModernWindow(int w, int h, int panesX, int panesY)
    {
        const string frame = "#4A4A4D", frameTop = "#5E5E62", frameShade = "#3C3C3F", sill1 = "#B9B6AE", sill2 = "#9E9B94";
        var img = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Put(img, x, y, frame);
        for (int x = 0; x < w; x++) { Put(img, x, 0, frameTop); Put(img, x, h - 2, sill1); Put(img, x, h - 1, sill2); }
        string[] glass = { "#5D768F", "#5A738B", "#576F87", "#546B82", "#4C657E", "#4A627B", "#486079", "#465E75", "#445B72",
                           "#3B5067", "#3A4E65", "#394D63", "#374B61", "#364A5F", "#35485D" };
        int innerW = w - 4 - (panesX - 1) * 2, innerH = h - 2 - 2 - (panesY - 1) * 2; // 外枠2、下の水切り2（その上の枠は外枠と兼ねる）
        int gy = 2;
        for (int py = 0; py < panesY; py++)
        {
            int ph = innerH / panesY + (py < innerH % panesY ? 1 : 0);
            int gx = 2;
            for (int px = 0; px < panesX; px++)
            {
                int pw = innerW / panesX + (px < innerW % panesX ? 1 : 0);
                for (int y = gy; y < gy + ph; y++)
                {
                    string c = glass[Math.Min(glass.Length - 1, (y - 2) * glass.Length / Math.Max(1, h - 4))];
                    for (int x = gx; x < gx + pw; x++) Put(img, x, y, c);
                    Put(img, gx, y, "#3F5061");
                }
                for (int x = gx + 1; x < gx + pw; x++) Put(img, x, gy, "#4B6074");
                if (px < panesX - 1) for (int y = gy; y < gy + ph; y++) Put(img, gx + pw + 1, y, frameShade);
                gx += pw + 2;
            }
            gy += ph + 2;
        }
        return img;
    }

    /// <summary>
    /// モダンなドア（w×h）。濃い茶色の縦の板張りの1枚戸（板4ドットごとの細い線）、細い濃い灰色の枠（2ドット）、縦長の取っ手（金属色、2×12ドット）、
    /// 取っ手の側に細いガラスのすき間（2ドット幅）。
    /// </summary>
    public static Img ModernDoor(int w, int h, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        string[] wood = { "#5E3E2A", "#583A27", "#64432E", "#523524" };
        double[] ww = { 0.6, 0.2, 0.12, 0.08 };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) Put(img, x, y, Pick(rng, wood, ww));
        for (int x = 4; x < w - 2; x += 4) for (int y = 2; y < h; y++) Put(img, x, y, "#47301F");
        for (int y = 0; y < h; y++) { Put(img, 0, y, "#4A4A4D"); Put(img, 1, y, "#4A4A4D"); Put(img, w - 1, y, "#3C3C3F"); Put(img, w - 2, y, "#4A4A4D"); }
        for (int x = 0; x < w; x++) { Put(img, x, 0, "#5E5E62"); Put(img, x, 1, "#4A4A4D"); }
        // ガラスのすき間（右寄り）と取っ手
        int gx = w - 7;
        for (int y = 6; y < h - 6; y++) { Put(img, gx, y, "#4C657E"); Put(img, gx + 1, y, "#3B5067"); }
        for (int y = h / 2 - 6; y < h / 2 + 6; y++) { Put(img, gx - 3, y, "#C9C6BE"); Put(img, gx - 2, y, "#9E9B94"); }
        return img;
    }

    // ---- 塊C：商業 ----

    /// <summary>
    /// 日よけの縞の色違い（Facade.Awning と同じ作り：縦の縞、布の目のまだら、縫い目）。palette：green（深い緑と生成り）、navy（紺と生成り）。
    /// </summary>
    public static Img AwningColored(int size, int stripe, string palette, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] dark = palette switch
        {
            "green" => new[] { "#3E6B4A", "#396445", "#447352", "#345E40" },
            "navy" => new[] { "#34466A", "#304164", "#394C72", "#2C3C5D" },
            _ => throw new ArgumentException("知らない日よけの色：" + palette),
        };
        string darkEdge = palette == "green" ? "#335A3D" : "#2B3A58";
        string[] cream = { "#E3D8BE", "#DCD1B6", "#E8DEC6", "#D6CAAE" };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int band = (x / stripe) % 2;
                var pal = band == 0 ? dark : cream;
                double r = rng.Random();
                string c = r < 0.70 ? pal[0] : r < 0.85 ? pal[1] : r < 0.95 ? pal[2] : pal[3];
                if (band == 1 && x % stripe == 0) c = "#C9BDA2";
                if (band == 0 && x % stripe == stripe - 1) c = darkEdge;
                Put(img, x, y, c);
            }
        return img;
    }

    /// <summary>
    /// 道路の白い塗料（size×size のタイル）。わずかに灰色がかった白に、1ドットのまだらと、すり減って下の路面が見える小さな点（約6%）。
    /// 道路の線（中央の線、停止線、横断歩道）と、駐車場の線に使う。
    /// </summary>
    public static Img RoadPaint(int size, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] cols = { "#DEDCD4", "#D7D5CD", "#E4E2DB", "#CFCDC5", "#8E8A84", "#77736E" };
        double[] w = { 0.55, 0.18, 0.13, 0.08, 0.04, 0.02 };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) Put(img, x, y, Pick(rng, cols, w));
        return img;
    }

    // ---- 塊D：工場 ----

    /// <summary>
    /// 波板（size×size のタイル）。縦の波（周期 period ドット）。色は明るい灰色（マテリアルの色を掛けて、壁と屋根で変える）。
    /// 波の山と谷は左右対称の明暗（山の中央が少し明るく、谷の中央が少し暗い）にとどめ、向きのある明暗はノーマルマップ（CorrugatedNormal）と光に任せる。
    /// ところどころに、板の継ぎ目（横の1ドットの線、64ドットごと）と、さびの点。
    /// </summary>
    public static Img Corrugated(int size, int period, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int ph = x % period;
                double crest = Math.Cos(2 * Math.PI * (ph + 0.5) / period); // 1＝山、−1＝谷
                int v = 0xC4 + (int)Math.Round(crest * 6) + rng.Integers(-4, 5);
                if (y % 64 == 63) v -= 22; // 板の継ぎ目
                img.Set(x, y, v, v + 2, v + 3);
                if (rng.Random() < 0.004) img.Set(x, y, 0x9A, 0x86, 0x74); // さびの点
            }
        return img;
    }

    /// <summary>波板のノーマルマップ（縦の波、周期 period）。高さ＝cos の波。G は上が＋（Unity の既定）。列ごとに1色（色数は周期の数）。</summary>
    public static Img CorrugatedNormal(int size, int period, double strength)
    {
        var img = new Img(size, size);
        for (int x = 0; x < size; x++)
        {
            double ph = (x % period + 0.5) / period;
            double dhdx = -Math.Sin(2 * Math.PI * ph) * strength; // 高さ cos の傾き
            double nx = -dhdx, nz = 1.0, len = Math.Sqrt(nx * nx + nz * nz);
            int r = (int)Math.Round((nx / len * 0.5 + 0.5) * 255), b = (int)Math.Round((nz / len * 0.5 + 0.5) * 255);
            for (int y = 0; y < size; y++) img.Set(x, y, r, 128, b);
        }
        return img;
    }

    static readonly string[] FactoryGlass = { "#5D768F", "#576F87", "#4C657E", "#486079", "#445B72", "#3B5067", "#394D63", "#364A5F" };

    /// <summary>
    /// 工場の格子窓（w×h）。濃い鋼の枠（外枠2ドット、桟1ドット）で cols×rows 枚の小さなガラスに分ける。ガラスは上から下へ暗くなる。下の2行は水切り。
    /// tile＝true なら、左の列と上の行だけに枠を描く（横に並べてつなげる帯の窓。のこぎり屋根の明かり取り）。
    /// </summary>
    public static Img FactoryWindow(int w, int h, int cols, int rows, bool tile)
    {
        const string frame = "#3E4448", frameTop = "#4E555A";
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                string c = FactoryGlass[Math.Min(FactoryGlass.Length - 1, y * FactoryGlass.Length / h)];
                Put(img, x, y, c);
            }
        int b = tile ? 1 : 2, bottom = tile ? 0 : 2;
        int innerW = w - (tile ? b : 2 * b), innerH = h - b - bottom - (tile ? 0 : 0);
        for (int i = 0; i <= cols; i++)
        {
            int x = (tile ? b : b) + i * innerW / cols - 1;
            for (int y = 0; y < h; y++) { if (x >= 0 && x < w) Put(img, x, y, frame); }
        }
        for (int j = 0; j <= rows; j++)
        {
            int y = b + j * innerH / rows - 1;
            for (int x = 0; x < w; x++) { if (y >= 0 && y < h) Put(img, x, y, frame); }
        }
        for (int x = 0; x < w; x++) { Put(img, x, 0, frameTop); if (!tile) { Put(img, x, 1, frame); Put(img, x, h - 2, "#9E9B94"); Put(img, x, h - 1, "#86837C"); } }
        for (int y = 0; y < h; y++) { Put(img, 0, y, frame); if (!tile) { Put(img, 1, y, frame); Put(img, w - 1, y, frame); Put(img, w - 2, y, frame); } }
        return img;
    }

    /// <summary>
    /// 巻き上げのシャッター（w×h）。横の板（4ドットごとに暗い線）、両わきの溝（4ドット）、下の端の座板（6ドット）。明るい灰色の金属。
    /// </summary>
    public static Img Shutter(int w, int h, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int v = 0xA8 + rng.Integers(-5, 6);
                if (y % 4 == 3) v = 0x80;
                else if (y % 4 == 0) v += 8;
                if (x < 4 || x >= w - 4) v = 0x76 + rng.Integers(-3, 4);
                if (y >= h - 6) v = 0x70 + rng.Integers(-3, 4);
                img.Set(x, y, v, v + 3, v + 5);
            }
        return img;
    }

    /// <summary>
    /// 倉庫の引き戸（w×h）。縁の枠（4ドット）、縦の波の板、真ん中の横の桟（4ドット）、斜めの筋かい（2本）、取っ手。色は少し緑がかった灰色。
    /// </summary>
    public static Img SlidingDoor(int w, int h, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double crest = Math.Cos(2 * Math.PI * ((x % 8) + 0.5) / 8);
                int v = 0x84 + (int)Math.Round(crest * 5) + rng.Integers(-3, 4);
                img.Set(x, y, v - 6, v + 4, v - 2);
            }
        void Bar(int x0, int y0, int x1, int y1) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Put(img, x, y, "#5C6A62"); }
        Bar(0, 0, w, 4); Bar(0, h - 4, w, h); Bar(0, 0, 4, h); Bar(w - 4, 0, w, h); Bar(0, h / 2 - 2, w, h / 2 + 2);
        // 筋かい（上の半分と下の半分に1本ずつ）
        for (int half = 0; half < 2; half++)
        {
            int y0 = half == 0 ? 4 : h / 2 + 2, y1 = half == 0 ? h / 2 - 2 : h - 4;
            for (int x = 4; x < w - 4; x++)
            {
                int y = y0 + (x - 4) * (y1 - y0) / (w - 8);
                for (int k = 0; k < 3; k++) if (y + k < y1) Put(img, x, y + k, "#56635B");
            }
        }
        for (int y = h / 2 - 10; y < h / 2 + 10; y++) { Put(img, w - 12, y, "#C2C0B8"); Put(img, w - 11, y, "#9C9A93"); }
        return img;
    }

    // ---- 塊E：街の設備 ----

    /// <summary>
    /// 自動販売機の表の面（w×h）。上の約6割は商品の見本の棚（色の面だけ。3段×5列の小さな色の四角と、段ごとの値札の白い線）、
    /// その下に、ボタンの列と、お金の入れ口の灰色の板、いちばん下に取り出し口（暗い横長の四角）。外周2ドットは本体の色（白）。
    /// </summary>
    public static Img VendingFront(int w, int h, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Put(img, x, y, rng.Random() < 0.8 ? "#E6E6E2" : "#DCDCD8");
        int shelfTop = 3, shelfBottom = (int)(h * 0.58);
        for (int y = shelfTop; y < shelfBottom; y++) for (int x = 2; x < w - 2; x++) Put(img, x, y, "#2E3A48"); // 棚の奥（暗いガラス）
        string[] goods = { "#C8443A", "#3C78B4", "#E0A93A", "#4E9A5C", "#E6E2D6", "#8A5A3A", "#D87A3A", "#6A4E9A" };
        int rows = 3, cols = 5, rowH = (shelfBottom - shelfTop) / rows, colW = (w - 6) / cols;
        for (int r = 0; r < rows; r++)
        {
            int y0 = shelfTop + r * rowH;
            for (int c = 0; c < cols; c++)
            {
                string g = goods[rng.Integers(goods.Length)];
                int x0 = 3 + c * colW + 1;
                for (int y = y0 + 2; y < y0 + rowH - 3; y++) for (int x = x0; x < x0 + colW - 2; x++) Put(img, x, y, g);
                for (int x = x0; x < x0 + colW - 2; x++) Put(img, x, y0 + 2, "#F2F2EE"); // ふた（上の行を明るく）
            }
            for (int x = 2; x < w - 2; x++) Put(img, x, y0 + rowH - 2, "#F2F2EE"); // 値札の白い線
        }
        // ボタンの列
        int by = shelfBottom + 2;
        for (int c = 0; c < cols; c++) { int x0 = 3 + c * colW + 2; for (int x = x0; x < x0 + 2; x++) { Put(img, x, by, "#5A5A5E"); Put(img, x, by + 1, "#5A5A5E"); } }
        // お金の入れ口の板（右寄り）
        for (int y = by + 4; y < by + 14 && y < h; y++) for (int x = w - 10; x < w - 3; x++) Put(img, x, y, "#9A9A9E");
        for (int y = by + 6; y < by + 8 && y < h; y++) Put(img, w - 7, y, "#3A3A3E");
        // 取り出し口
        for (int y = h - 9; y < h - 3; y++) for (int x = 4; x < w - 4; x++) Put(img, x, y, y == h - 9 ? "#5A5A5E" : "#262628");
        return img;
    }

    /// <summary>円の中かどうか（中心 c、半径 r。画素の中心で判定）。</summary>
    static bool InCircle(int x, int y, double cx, double cy, double r) => (x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy) <= r * r;

    /// <summary>
    /// 丸い道路標識（size×size）：進入禁止（赤い円に、白い横の帯）。円の外は灰色（板の形に合わせて、円の外は使わない）。
    /// 縁は細い白（1ドット）。上下の明暗は付けない（標識は平らな板）。
    /// </summary>
    public static Img RoadSignCircle(int size)
    {
        var img = new Img(size, size);
        double c = size / 2.0, r = size / 2.0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                string col = "#8A8A88";
                if (InCircle(x, y, c, c, r)) col = "#E8E6E0";
                if (InCircle(x, y, c, c, r - 1.5)) col = "#C23A30";
                if (Math.Abs(y + 0.5 - c) <= size * 0.11 && Math.Abs(x + 0.5 - c) <= size * 0.34) col = "#F0EEE8";
                Put(img, x, y, col);
            }
        return img;
    }

    /// <summary>
    /// 三角の道路標識（size×size）：一時停止（下向きの赤い三角に、白い縁。文字は入れない）。三角の板の形に UV を合わせて使う
    /// （上の辺が画像の上の端、下の頂点が下の端の中央）。三角の外は灰色。
    /// </summary>
    public static Img RoadSignTriangle(int size)
    {
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double fy = (y + 0.5) / size, fx = (x + 0.5) / size;
                double half = 0.5 * (1 - fy); // 下へ行くほど幅が狭い
                double d = half - Math.Abs(fx - 0.5); // 斜めの辺までの距離（横）
                string col = "#8A8A88";
                if (d >= 0) col = "#E8E6E0";
                if (d >= 2.5 / size && fy >= 2.0 / size && fy <= 1 - 3.0 / size) col = "#C23A30";
                Put(img, x, y, col);
            }
        return img;
    }

    /// <summary>
    /// バス停の標識（size×size）：紺の円に白い縁、中に白いバスの形（角の丸い四角に、窓の列と車輪）。円の外は灰色。
    /// </summary>
    public static Img BusStopSign(int size)
    {
        var img = new Img(size, size);
        double c = size / 2.0, r = size / 2.0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                string col = "#8A8A88";
                if (InCircle(x, y, c, c, r)) col = "#E8E6E0";
                if (InCircle(x, y, c, c, r - 1.5)) col = "#2F5590";
                Put(img, x, y, col);
            }
        int bx0 = size * 5 / 20, bx1 = size * 15 / 20, by0 = size * 7 / 20, by1 = size * 13 / 20;
        for (int y = by0; y < by1; y++) for (int x = bx0; x < bx1; x++)
            if (!((y == by0 || y == by1 - 1) && (x == bx0 || x == bx1 - 1))) Put(img, x, y, "#F0EEE8");
        for (int x = bx0 + 2; x < bx1 - 2; x += 3) for (int y = by0 + 2; y < by0 + 4; y++) { Put(img, x, y, "#2F5590"); Put(img, x + 1, y, "#2F5590"); }
        foreach (int wx in new[] { bx0 + 2, bx1 - 4 }) for (int y = by1 - 1; y < by1 + 1 && y < size; y++) { Put(img, wx, y, "#2A2A2C"); Put(img, wx + 1, y, "#2A2A2C"); }
        return img;
    }

    // ---- 2026-12-07 建物と設備の直し ----

    /// <summary>
    /// 自動ドア（ガラスの両引き戸。w×h）。上に4ドットの無目（戸袋の箱、銀色）、銀色の細い枠（2ドット）で左右2枚の戸、
    /// 戸の合わせ目は2ドットの縦の桟。ガラスは window_02 と同じ色の並び（上から下へ暗くなる）。下の端は2行の敷居（灰色）。
    /// </summary>
    public static Img AutoDoor(int w, int h)
    {
        const string silver = "#B4B6B8", silverDark = "#8E9092", silverTop = "#CDCFD1";
        var img = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Put(img, x, y, silver);
        for (int y = 0; y < 4; y++) for (int x = 0; x < w; x++) Put(img, x, y, y == 0 ? silverTop : y == 3 ? silverDark : silver);
        string[] glass = { "#5D768F", "#5A738B", "#576F87", "#546B82", "#4C657E", "#4A627B", "#486079", "#465E75", "#445B72", "#3B5067", "#3A4E65", "#394D63", "#374B61", "#364A5F", "#35485D" };
        int mid = w / 2;
        foreach (var (x0, x1) in new[] { (2, mid - 1), (mid + 1, w - 2) })
            for (int y = 6; y < h - 4; y++)
            {
                string c = glass[Math.Min(glass.Length - 1, (y - 6) * glass.Length / Math.Max(1, h - 10))];
                for (int x = x0; x < x1; x++) Put(img, x, y, c);
                Put(img, x0, y, "#3F5061");
            }
        for (int y = 4; y < h - 2; y++) { Put(img, mid - 1, y, silverDark); Put(img, mid, y, silver); }
        for (int x = 0; x < w; x++) { Put(img, x, h - 2, "#9E9B94"); Put(img, x, h - 1, "#86837C"); }
        return img;
    }

    /// <summary>
    /// 倉庫の金属の引き戸（w×h）。波板の壁に合う縦の波（周期8ドット）、縁の枠（4ドット）、縦の桟（stiles 本、4ドット）、取っ手。
    /// 斜めの補強（筋かい）は描かない。色は壁より少し濃い、青みのある灰色。
    /// </summary>
    public static Img MetalSlidingDoor(int w, int h, int stiles, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double crest = Math.Cos(2 * Math.PI * ((x % 8) + 0.5) / 8);
                int v = 0x8C + (int)Math.Round(crest * 5) + rng.Integers(-3, 4);
                img.Set(x, y, v - 4, v + 1, v + 6);
            }
        void Bar(int x0, int y0, int x1, int y1, string c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Put(img, x, y, c); }
        Bar(0, 0, w, 4, "#5E666E"); Bar(0, h - 4, w, h, "#545B62"); Bar(0, 0, 4, h, "#5E666E"); Bar(w - 4, 0, w, h, "#5E666E");
        for (int k = 1; k <= stiles; k++) { int x = k * w / (stiles + 1) - 2; Bar(x, 4, x + 4, h - 4, "#646C74"); }
        for (int y = h / 2 - 10; y < h / 2 + 10; y++) { Put(img, w - 12, y, "#C2C0B8"); Put(img, w - 11, y, "#9C9A93"); }
        return img;
    }

    /// <summary>
    /// ベランダへ出る掃き出し窓（w×h、住宅の窓 window_02 の構成と色）。生成りの枠（2ドット）、縦の桟で2枚、横の桟1本（下から1/3）。
    /// ガラスは上から下へ暗くなる。下の2行は敷居。
    /// </summary>
    public static Img BalconyDoor(int w, int h)
    {
        var img = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Put(img, x, y, "#EEE8D4");
        for (int x = 0; x < w; x++) { Put(img, x, 0, "#FAF6E8"); Put(img, x, h - 2, "#D6D0BC"); Put(img, x, h - 1, "#C4BEA8"); }
        string[] glass = { "#5D768F", "#5A738B", "#576F87", "#546B82", "#4C657E", "#4A627B", "#486079", "#465E75", "#445B72", "#3B5067", "#3A4E65", "#394D63", "#374B61", "#364A5F", "#35485D" };
        int mid = w / 2, rail = h - 2 - (h - 4) / 3;
        foreach (var (x0, x1) in new[] { (2, mid - 1), (mid + 1, w - 2) })
            for (int y = 2; y < h - 2; y++)
            {
                if (y == rail || y == rail + 1) continue;
                string c = glass[Math.Min(glass.Length - 1, (y - 2) * glass.Length / Math.Max(1, h - 4))];
                for (int x = x0; x < x1; x++) Put(img, x, y, c);
                Put(img, x0, y, "#3F5061");
            }
        for (int x = 2; x < w - 2; x++) { Put(img, x, rail, "#FAF6E8"); Put(img, x, rail + 1, "#C4BEA8"); }
        for (int y = 1; y < h - 2; y++) Put(img, mid, y, "#DED8C4");
        return img;
    }

    /// <summary>
    /// 最高速度の標識（size×size）：白い円に赤い輪（太さ ring）、中に紺の数字（5×7の文字を cell 倍）。円の外は灰色。
    /// </summary>
    public static Img RoadSignSpeed(int size, string digits, int ring, int cell)
    {
        var img = new Img(size, size);
        double c = size / 2.0, r = size / 2.0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                string col = "#8A8A88";
                if (InCircle(x, y, c, c, r)) col = "#E8E6E0";
                if (InCircle(x, y, c, c, r - 1)) col = "#C23A30";
                if (InCircle(x, y, c, c, r - 1 - ring)) col = "#F0EEE8";
                Put(img, x, y, col);
            }
        int tw = TextWidth(digits, cell), th = 7 * cell;
        DrawText(img, digits, (size - tw) / 2, (size - th) / 2, cell, "#2F4C86", "#2A4478");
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
