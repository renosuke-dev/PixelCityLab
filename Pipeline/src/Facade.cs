namespace PixelPipeline;

/// <summary>
/// 計算で描く建物の部品（2026-12-07 Phase 2 塊B、角のカフェ）。最終のドット数で描く（1マス128ドット）。
/// 光の明暗と落ち影は描かない。上下の明暗だけ描く。乱数は Pcg（種で決まる）。
/// </summary>
public static class Facade
{
    static (int r, int g, int b) Hex(string h) => (Convert.ToInt32(h.Substring(1, 2), 16), Convert.ToInt32(h.Substring(3, 2), 16), Convert.ToInt32(h.Substring(5, 2), 16));
    static void Put(Img img, int x, int y, string hex) { var (r, g, b) = Hex(hex); img.Set(x, y, r, g, b); }

    /// <summary>
    /// 店の窓（幅 w × 高さ h）。今の窓 window_02（32×48）の構成と色を受け継ぐ：
    /// 外枠2ドット（いちばん上の行は明るい #FAF6E8、ほかは #EEE8D4）、縦の桟2ドット（#EEE8D4 と陰の #DED8C4）、
    /// 横の桟2行（明るい #FAF6E8、陰の #C4BEA8）、ガラスの左の列と上の行は窓枠の陰（暗いガラス）、ガラスは上から下へ暗くなる。
    /// 下の端は窓台の2行（#D6D0BC、#C4BEA8）。上の欄間（高さ transomH）、下の大きなガラス、下の框（4ドット）。
    /// panes：横に並ぶガラスの数。
    /// </summary>
    public static Img ShopWindow(int w, int h, int panes, int transomH)
    {
        var img = new Img(w, h);
        img.Fill(0xEE, 0xE8, 0xD4);
        // 枠の上の行
        for (int x = 0; x < w; x++) Put(img, x, 0, "#FAF6E8");
        // 下の窓台の2行
        for (int x = 0; x < w; x++) { Put(img, x, h - 2, "#D6D0BC"); Put(img, x, h - 1, "#C4BEA8"); }
        int railBottom = h - 2 - 4;   // 下の框（4ドット）の上の端
        int transomBar = 2 + transomH; // 横の桟（2行）の上の行
        // ガラスの列：外枠2ドット、桟2ドット
        int inner = w - 4 - (panes - 1) * 2;
        var x0s = new List<int>(); var x1s = new List<int>();
        int cx = 2;
        for (int p = 0; p < panes; p++)
        {
            int pw = inner / panes + (p < inner % panes ? 1 : 0);
            x0s.Add(cx); x1s.Add(cx + pw); cx += pw + 2;
        }
        // 縦の桟の陰（右側の列）
        for (int p = 0; p < panes - 1; p++)
            for (int y = 1; y < h - 2; y++) Put(img, x1s[p] + 1, y, "#DED8C4");
        // 横の桟
        for (int x = 2; x < w - 2; x++) { Put(img, x, transomBar, "#FAF6E8"); Put(img, x, transomBar + 1, "#C4BEA8"); }
        // 下の框の上の行を明るく
        for (int x = 2; x < w - 2; x++) Put(img, x, railBottom, "#FAF6E8");

        // 欄間（上）：window_02 の上のガラス（#5D768F → #536A81）
        string[] upper = { "#5D768F", "#5C758E", "#5B748D", "#5A738B", "#5A728A", "#597189", "#587088", "#576F87", "#566E86", "#566D85", "#556C83", "#546B82", "#536A81" };
        // 下の大きなガラス：window_02 の中段と下段（#4C657E → #35485D）
        string[] lower = { "#4C657E", "#4B647D", "#4A637C", "#4A627B", "#49617A", "#486079", "#486077", "#475F76", "#465E75", "#465D74", "#455C73", "#445B72",
                           "#3B5067", "#3A4F66", "#3A4E65", "#394E64", "#394D63", "#384C62", "#374B61", "#374A60", "#364A5F", "#36495E", "#35485D" };
        for (int p = 0; p < panes; p++)
        {
            Glass(img, x0s[p], x1s[p], 2, transomBar, upper, "#4B6074", "#3F5061");
            Glass(img, x0s[p], x1s[p], transomBar + 2, railBottom, lower, "#3D5267", "#334556");
        }
        return img;
    }

    /// <summary>ガラス1枚（x0〜x1−1、y0〜y1−1）。上から下へ colors を引き伸ばして塗り、左の列と上の行を窓枠の陰の色にする。</summary>
    static void Glass(Img img, int x0, int x1, int y0, int y1, string[] colors, string leftShade, string topShade)
    {
        int hh = y1 - y0;
        for (int y = y0; y < y1; y++)
        {
            string c = colors[Math.Min(colors.Length - 1, (y - y0) * colors.Length / Math.Max(1, hh))];
            for (int x = x0; x < x1; x++) Put(img, x, y, c);
            Put(img, x0, y, leftShade);
        }
        for (int x = x0 + 1; x < x1; x++) Put(img, x, y0, topShade);
    }

    /// <summary>
    /// 日よけ（布）の縞。縦の縞（横に stripe ドットずつ、赤と生成りを交互）。size×size のタイル。
    /// 布の目：となりの画素とわずかに色を変える（1ドットのまだら）。縫い目：縞の境目の生成り側に、1列だけ少し暗い色。
    /// 上下の明暗は付けない（日よけの面は斜めなので、明暗は光に任せる）。
    /// </summary>
    public static Img Awning(int size, int stripe, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] red = { "#A64B3C", "#9E4638", "#AE5242", "#97423A" };
        string[] cream = { "#E3D8BE", "#DCD1B6", "#E8DEC6", "#D6CAAE" };
        var img = new Img(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int band = (x / stripe) % 2;
                var pal = band == 0 ? red : cream;
                double r = rng.Random();
                string c = r < 0.70 ? pal[0] : r < 0.85 ? pal[1] : r < 0.95 ? pal[2] : pal[3];
                if (band == 1 && x % stripe == 0) c = "#C9BDA2";            // 縫い目
                if (band == 0 && x % stripe == stripe - 1) c = "#93403A";   // 赤の縞の端
                Put(img, x, y, c);
            }
        return img;
    }

    /// <summary>
    /// 平らな屋根の面（防水シートを張った陸屋根）。size×size のタイル。
    /// シートの継ぎ目を sheet ドットごとの横の線にする（重なりの明るい行と、その下の暗い行）。シートは段ごとに半分ずらした縦の継ぎ目も持つ。
    /// 面は灰色の細かなまだら（砂粒）と、うすい色むら。
    /// </summary>
    public static Img FlatRoof(int size, int sheet, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] baseCols = { "#6E6A66", "#6A6662", "#73706B", "#66625E", "#77736E", "#5E5A56", "#7C7873" };
        double[] weight = { 0.36, 0.20, 0.16, 0.12, 0.08, 0.05, 0.03 };
        var img = new Img(size, size);
        // うすい色むら：シートごとに少しだけ明るさを変える
        int rows = size / sheet;
        var sheetShift = new int[rows * 2];
        for (int i = 0; i < sheetShift.Length; i++) sheetShift[i] = rng.Integers(3) - 1;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int row = y / sheet;
                int col = ((x + (row % 2) * sheet) / (sheet * 2)) % 2;
                int k = rng.Choice(Enumerable.Range(0, baseCols.Length).ToArray(), weight);
                k = Math.Clamp(k + (sheetShift[row * 2 + col] > 0 && k > 0 ? -1 : 0), 0, baseCols.Length - 1);
                Put(img, x, y, baseCols[k]);
            }
        for (int row = 0; row < rows; row++)
        {
            int y = row * sheet;
            for (int x = 0; x < size; x++) { Put(img, x, y, "#86817B"); Put(img, x, (y + 1) % size, "#57534F"); }
            // 縦の継ぎ目（段ごとに半分ずらす）
            int xs = ((row % 2) * sheet) % size;
            for (int k = 0; k < size; k += sheet * 2)
                for (int yy = y + 2; yy < y + sheet; yy++) Put(img, (xs + k) % size, yy % size, "#5E5A56");
        }
        return img;
    }

    /// <summary>
    /// 看板の板（w×h。文字なし）。塗装した木の板：深い緑の地に、生成りの細い縁取り（外から inset ドット内側、1ドット幅）。
    /// 外周1ドットは板の小口の暗い色。地は横の木目（ごく薄い横の線）。上の行は少し明るく、下の行は少し暗い（上下の明暗のみ）。
    /// </summary>
    public static Img SignBoard(int w, int h, int inset, ulong seed)
    {
        var rng = new Pcg(seed);
        string[] ground = { "#36523F", "#324D3B", "#3A5843", "#2F4A3A" };
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
        {
            int grain = rng.Integers(4);
            for (int x = 0; x < w; x++)
            {
                double r = rng.Random();
                string c = r < 0.6 ? ground[0] : r < 0.8 ? ground[grain % 2 == 0 ? 1 : 2] : ground[3];
                Put(img, x, y, c);
            }
        }
        for (int x = 0; x < w; x++) { Put(img, x, 0, "#2A4233"); Put(img, x, h - 1, "#22382B"); Put(img, x, 1, "#446650"); }
        for (int y = 0; y < h; y++) { Put(img, 0, y, "#2A4233"); Put(img, w - 1, y, "#22382B"); }
        for (int x = inset; x < w - inset; x++) { Put(img, x, inset, "#E3D8BE"); Put(img, x, h - 1 - inset, "#CFC3A6"); }
        for (int y = inset; y < h - inset; y++) { Put(img, inset, y, "#E3D8BE"); Put(img, w - 1 - inset, y, "#D6CAAE"); }
        return img;
    }
}
