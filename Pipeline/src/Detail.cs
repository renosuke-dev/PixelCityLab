namespace PixelPipeline;

/// <summary>
/// 作り込みの見本の絵（2026-12-08 重さの対策と作り込みの見本 塊D）。
/// - crop：原案の一部（割合で指定）を切り出す（自動販売機の表など、余白のある原案）。
/// - verticalShade：行ごとに明るさを掛ける（下からの行と倍率の点を直線でつなぐ）。上下方向の明暗（下ほど暗い・汚れ）を、原案の絵に足す。
/// - 計算で描く小さな部品（規則的な線・格子・円）：車の窓ガラスの映り込み、ホイール、タイヤの溝、ライト・格子・ナンバー、街灯のガラス。
/// どれも昼の白い光の下の色。太陽による明暗と落ち影は描かない（窓の映り込みは、空と地面の色の上下の差だけ）。
/// </summary>
public static class Detail
{
    static (int r, int g, int b) Hex(string h) => (Convert.ToInt32(h.Substring(1, 2), 16), Convert.ToInt32(h.Substring(3, 2), 16), Convert.ToInt32(h.Substring(5, 2), 16));
    static void Put(Img img, int x, int y, string hex) { if (x < 0 || y < 0 || x >= img.W || y >= img.H) return; var (r, g, b) = Hex(hex); img.Set(x, y, r, g, b); }
    static void Fill(Img img, int x0, int y0, int x1, int y1, string hex) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Put(img, x, y, hex); }

    /// <summary>画像の一部を切り出す。x・y・w・h は画像の幅・高さに対する割合（0〜1。左上から）。</summary>
    /// <summary>
    /// 2026-12-08 塊C：透明な画素に、となりの不透明な画素の色を広げる（times 回。アルファは0のまま）。
    /// 車の殻の縁で、絵の外（透明＝黒）を拾って暗い線が出ないようにするため。
    /// </summary>
    public static Img Bleed(Img src, int times)
    {
        var o = src.Clone();
        var has = new bool[o.W * o.H];
        for (int p = 0; p < has.Length; p++) has[p] = o.P[p * 4 + 3] >= 128;
        for (int t = 0; t < times; t++)
        {
            var prev = (bool[])has.Clone();
            for (int y = 0; y < o.H; y++)
                for (int x = 0; x < o.W; x++)
                {
                    if (prev[y * o.W + x]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= o.W || yy >= o.H) continue;
                        if (!prev[yy * o.W + xx]) continue;
                        int k = (yy * o.W + xx) * 4; r += o.P[k]; g += o.P[k + 1]; b += o.P[k + 2]; n++;
                    }
                    if (n == 0) continue;
                    int i = (y * o.W + x) * 4; o.P[i] = (byte)(r / n); o.P[i + 1] = (byte)(g / n); o.P[i + 2] = (byte)(b / n); // アルファは0のまま
                    has[y * o.W + x] = true;
                }
        }
        return o;
    }

    /// <summary>2026-12-08 光の反映と街角の作り込み 塊B：マゼンタの余白を除いた、部品の外枠で切り出す（inset 画素だけ内へ）。</summary>
    /// <summary>
    /// 2026-12-08 塊C：マゼンタの上に並べた部品（車の横・上・前・後ろの図）のうち、index 番目を切り出す。
    /// 部品＝マゼンタでない画素のつながり（4画素ごとの升で調べる。面積が画像の0.5%より小さい物は除く）。並べる順：上の段から、同じ段（中心の高さの差が画像の高さの8%以内）は左から。
    /// </summary>
    public static Img PickPart(Img src, int index, out string note)
    {
        int bs = 4, gw = (src.W + bs - 1) / bs, gh = (src.H + bs - 1) / bs;
        var on = new bool[gw * gh];
        for (int gy = 0; gy < gh; gy++) for (int gx = 0; gx < gw; gx++)
        {
            int n = 0, k = 0;
            for (int y = gy * bs; y < Math.Min(src.H, gy * bs + bs); y++) for (int x = gx * bs; x < Math.Min(src.W, gx * bs + bs); x++) { var (r, g, b, a) = src.Get(x, y); n++; if (!(r > 180 && b > 180 && g < 100) && a >= 128) k++; }
            on[gy * gw + gx] = k * 2 > n;
        }
        var label = new int[gw * gh]; for (int i = 0; i < label.Length; i++) label[i] = -1;
        var parts = new List<(int x0, int y0, int x1, int y1, int area)>();
        for (int s = 0; s < on.Length; s++)
        {
            if (!on[s] || label[s] >= 0) continue;
            int id = parts.Count; var st = new Stack<int>(); st.Push(s); label[s] = id;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, area = 0;
            while (st.Count > 0)
            {
                int c = st.Pop(); int cx = c % gw, cy = c / gw; area++;
                x0 = Math.Min(x0, cx); y0 = Math.Min(y0, cy); x1 = Math.Max(x1, cx); y1 = Math.Max(y1, cy);
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = cx + dx, ny = cy + dy; if (nx < 0 || ny < 0 || nx >= gw || ny >= gh) continue;
                    int ni = ny * gw + nx; if (on[ni] && label[ni] < 0) { label[ni] = id; st.Push(ni); }
                }
            }
            parts.Add((x0, y0, x1, y1, area));
        }
        var big = parts.Where(p => p.area > gw * gh * 0.005).ToList();
        double rowTol = gh * 0.08;
        big.Sort((a, b) => { double ca = (a.y0 + a.y1) * 0.5, cb = (b.y0 + b.y1) * 0.5; if (Math.Abs(ca - cb) > rowTol) return ca.CompareTo(cb); return a.x0.CompareTo(b.x0); });
        note = $"部品 {big.Count}：" + string.Join("、", big.Select(p => $"({p.x0 * bs},{p.y0 * bs})-({p.x1 * bs + bs},{p.y1 * bs + bs})"));
        if (index >= big.Count) throw new InvalidDataException($"部品 {index} がありません（{big.Count}）");
        var q = big[index];
        int X0 = q.x0 * bs, Y0 = q.y0 * bs, X1 = Math.Min(src.W, q.x1 * bs + bs), Y1 = Math.Min(src.H, q.y1 * bs + bs);
        var o = new Img(X1 - X0, Y1 - Y0);
        for (int y = 0; y < o.H; y++) for (int x = 0; x < o.W; x++) { var (r, g, b, a) = src.Get(X0 + x, Y0 + y); o.Set(x, y, r, g, b, a); }
        return TrimKey(o, 0);
    }

    public static Img TrimKey(Img src, int inset)
    {
        int x0 = src.W, y0 = src.H, x1 = -1, y1 = -1;
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                var (r, g, b, a) = src.Get(x, y);
                bool key = r > 180 && b > 180 && g < 100;
                if (key || a < 128) continue;
                if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
            }
        if (x1 < 0) return src;
        x0 += inset; y0 += inset; x1 -= inset; y1 -= inset;
        var o = new Img(x1 - x0 + 1, y1 - y0 + 1);
        for (int y = 0; y < o.H; y++) for (int x = 0; x < o.W; x++) { var (r, g, b, a) = src.Get(x0 + x, y0 + y); o.Set(x, y, r, g, b, a); }
        return o;
    }

    /// <summary>
    /// 2026-12-08 描き込みと車と街の直し 塊A：loose＝背景のマゼンタに、少し暗いマゼンタの格子の線が描かれた原案（window-c3）のため。
    /// マゼンタの見分けを色の差（r−g と b−g が 70 より大きい）にし、外枠は「マゼンタでない画素が、その行・列の 5% 以上ある」行と列で決める。
    /// </summary>
    public static Img TrimKey(Img src, int inset, bool loose)
    {
        if (!loose) return TrimKey(src, inset);
        var rowN = new int[src.H]; var colN = new int[src.W];
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                var (r, g, b, a) = src.Get(x, y);
                bool key = r - g > 70 && b - g > 70;
                if (key || a < 128) continue;
                rowN[y]++; colN[x]++;
            }
        int y0 = Array.FindIndex(rowN, n => n >= src.W * 0.05), y1 = Array.FindLastIndex(rowN, n => n >= src.W * 0.05);
        int x0 = Array.FindIndex(colN, n => n >= src.H * 0.05), x1 = Array.FindLastIndex(colN, n => n >= src.H * 0.05);
        if (x1 < 0 || y1 < 0) return src;
        x0 += inset; y0 += inset; x1 -= inset; y1 -= inset;
        var o = new Img(x1 - x0 + 1, y1 - y0 + 1);
        for (int y = 0; y < o.H; y++) for (int x = 0; x < o.W; x++) { var (r, g, b, a) = src.Get(x0 + x, y0 + y); o.Set(x, y, r, g, b, a); }
        return o;
    }

    public static Img Crop(Img src, double fx, double fy, double fw, double fh)
    {
        int x0 = (int)Math.Round(src.W * fx), y0 = (int)Math.Round(src.H * fy), w = (int)Math.Round(src.W * fw), h = (int)Math.Round(src.H * fh);
        w = Math.Min(w, src.W - x0); h = Math.Min(h, src.H - y0);
        var o = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var (r, g, b, a) = src.Get(x0 + x, y0 + y); o.Set(x, y, r, g, b, a); }
        return o;
    }

    /// <summary>行ごとに明るさを掛ける。stops は（下から数えた行、倍率）の並び（行の小さい順）。その外は端の値。</summary>
    public static Img VerticalShade(Img src, (double row, double k)[] stops)
    {
        var o = src.Clone();
        for (int y = 0; y < src.H; y++)
        {
            double row = src.H - 1 - y, k = stops[0].k;
            if (row >= stops[^1].row) k = stops[^1].k;
            else
                for (int i = 0; i + 1 < stops.Length; i++)
                    if (row >= stops[i].row && row <= stops[i + 1].row)
                    {
                        double t = (row - stops[i].row) / Math.Max(1e-9, stops[i + 1].row - stops[i].row);
                        k = stops[i].k + (stops[i + 1].k - stops[i].k) * t;
                        break;
                    }
            for (int x = 0; x < src.W; x++)
            {
                var (r, g, b, a) = src.Get(x, y);
                o.Set(x, y, (int)Math.Round(r * k), (int)Math.Round(g * k), (int)Math.Round(b * k), a);
            }
        }
        return o;
    }

    /// <summary>
    /// 車の窓ガラス（size×size。1マス128ドットで貼る。行は下からの高さのドット）。
    /// 暗い青灰色の地に、上の側ほど空を映して明るく。斜めの映り込みの筋（3ドット、地より少し明るい）を1本。粒は少しだけ。
    /// glassLow・glassHigh は、窓のガラスの下端と上端の行（乗用車：下から 27〜44 ドット）。
    /// </summary>
    public static Img CarGlass(int size, int glassLow, int glassHigh, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(size, size);
        string[] ramp = { "#26303A", "#2C3742", "#323E4A", "#3A4754", "#43515F", "#4D5C6B", "#586878", "#627385" };
        for (int y = 0; y < size; y++)
        {
            int row = size - 1 - y;
            double t = Math.Clamp((row - glassLow) / (double)Math.Max(1, glassHigh - glassLow), 0, 1);
            int k = (int)Math.Round(t * (ramp.Length - 1));
            for (int x = 0; x < size; x++)
            {
                int kk = Math.Clamp(k + (rng.Random() < 0.12 ? (rng.Random() < 0.5 ? -1 : 1) : 0), 0, ramp.Length - 1);
                Put(img, x, y, ramp[kk]);
            }
        }
        // 斜めの筋（右上へ。横に1進むと上に1）：1枚に1本。地の色より少し明るいだけ（2026-12-08：地平線の線と明るい筋は「×」の形に見えたので、やめた）
        for (int i = 0; i < size; i++)
        {
            int x = i % size, y = size - 1 - i;
            Put(img, x, y, "#5C6E80"); Put(img, (x + 1) % size, y, "#5C6E80"); Put(img, (x + 2) % size, y, "#506274");
        }
        return img;
    }

    /// <summary>ホイール（size×size。円板に 0〜1 で貼る）：銀色の縁、5本の幅広の腕、腕のあいだの暗いすき間、真ん中の小さなふた。円の外はタイヤの色。</summary>
    public static Img CarHub(int size)
    {
        var img = new Img(size, size);
        double c = size / 2.0, R = size / 2.0;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double dx = x + 0.5 - c, dy = y + 0.5 - c, r = Math.Sqrt(dx * dx + dy * dy);
                double a = Math.Atan2(dy, dx);
                string col;
                if (r > R) col = "#2C2C2E";
                else if (r > R - 1.2) col = "#8A8C90";               // 外の縁（暗い線）
                else if (r > R - 2.4) col = "#C4C6CA";               // リム
                else if (r < R * 0.22) col = "#9A9CA0";              // 真ん中のふた
                else if (r < R * 0.32) col = "#B8BABE";
                else
                {
                    double sector = (a + Math.PI * 2) % (Math.PI * 2 / 5) / (Math.PI * 2 / 5); // 0〜1
                    bool spoke = sector < 0.42;
                    col = spoke ? (sector < 0.1 ? "#D0D2D6" : "#B4B6BA") : "#3A3C40";
                }
                Put(img, x, y, col);
            }
        return img;
    }

    /// <summary>タイヤの溝（w×h。1マス128ドットで、タイヤの周りに沿って貼る）：黒いゴムに、横の溝（1ドット）を4ドットおき、真ん中に縦の溝。</summary>
    public static Img TireTread(int w, int h, ulong seed)
    {
        var rng = new Pcg(seed);
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool groove = y % 4 == 0 && x > 0 && x < w - 1;
                bool center = x == w / 2 && y % 4 != 2;
                string col = groove || center ? "#1C1C1E" : (rng.Random() < 0.2 ? "#323234" : "#2C2C2E");
                if (x == 0 || x == w - 1) col = "#3A3A3C"; // 肩（少し明るい）
                Put(img, x, y, col);
            }
        return img;
    }

    /// <summary>
    /// 車のライトなどの小さな部品（w×h。面に 0〜1 で貼る）。kind：
    /// head＝前のライト（暗い縁、白っぽいレンズ、中の反射板の2つの丸）、tail＝後ろのライト（暗い縁、赤いレンズを3つに区切る、下に橙の帯）、
    /// grille＝格子（暗い枠に、横の桟を2ドットおき）、plate＝ナンバー（白っぽい板、緑の縁、暗い数字の代わりの4つの塊）。
    /// </summary>
    public static Img CarPart(string kind, int w, int h)
    {
        var img = new Img(w, h);
        switch (kind)
        {
            case "head":
                Fill(img, 0, 0, w, h, "#4A4C50");
                Fill(img, 1, 1, w - 1, h - 1, "#E8E4CE");
                for (int i = 0; i < 2; i++)
                {
                    int cx = 1 + (w - 2) * (2 * i + 1) / 4;
                    Put(img, cx, h / 2, "#C8C2A6"); Put(img, cx - 1, h / 2, "#D8D2B8"); Put(img, cx, h / 2 - 1, "#F6F4E6");
                }
                for (int x = 1; x < w - 1; x++) Put(img, x, 1, "#F4F2E4");
                break;
            case "tail":
                Fill(img, 0, 0, w, h, "#3E2E2E");
                Fill(img, 1, 1, w - 1, h - 1, "#B8302C");
                for (int x = 1; x < w - 1; x++) { Put(img, x, 1, "#D04A40"); Put(img, x, h - 2, "#D88A3A"); }
                for (int s = 1; s < 3; s++) { int x = s * w / 3; for (int y = 1; y < h - 2; y++) Put(img, x, y, "#8A2420"); }
                break;
            case "grille":
                Fill(img, 0, 0, w, h, "#3A3C40");
                for (int y = 1; y < h - 1; y += 2) for (int x = 1; x < w - 1; x++) Put(img, x, y, "#1E2024");
                for (int x = 1; x < w - 1; x += 6) for (int y = 1; y < h - 1; y++) Put(img, x, y, "#4A4C50");
                break;
            case "plate":
                Fill(img, 0, 0, w, h, "#4A7A5A");
                Fill(img, 1, 1, w - 1, h - 1, "#E6E6DE");
                for (int i = 0; i < 4; i++) { int x = 2 + i * (w - 4) / 4; Fill(img, x, 2, x + Math.Max(1, (w - 4) / 4 - 1), h - 1, "#3A4A40"); }
                break;
            default: throw new InvalidDataException("知らない部品: " + kind);
        }
        return img;
    }

    /// <summary>
    /// 街灯のガラス（w×h。ガラスの箱の4面に 0〜1 で貼る）：乳白色のガラスに、中の電球の形（少し明るい楕円）と、
    /// 上下の金具の影の帯（暗い1ドット）、角の細い枠は3Dの形で作るので描かない。
    /// </summary>
    public static Img LampGlass(int w, int h)
    {
        var img = new Img(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double dx = (x + 0.5 - w / 2.0) / (w * 0.22), dy = (y + 0.5 - h * 0.55) / (h * 0.28);
                bool bulb = dx * dx + dy * dy <= 1.0;
                string col = bulb ? "#F2EEDC" : ((x + y) % 7 == 0 ? "#DCD8CA" : "#E4E0D2");
                if (y == 0 || y == h - 1) col = "#9A968C";
                Put(img, x, y, col);
            }
        // 電球の口金
        for (int x = w / 2 - 1; x <= w / 2; x++) { Put(img, x, (int)(h * 0.55 - h * 0.28) - 1, "#A8A49A"); }
        return img;
    }
}
