namespace PixelPipeline;

/// <summary>
/// 整形後の画像の検査。仕様（Docs/絵柄仕様.md）に反するものは「不合格」、見た目の指標は「警告」に分ける。
/// 警告は、数値だけで良い絵を捨てないためのもので、見て判断する。しきい値の理由は Pipeline/README.md。
/// </summary>
public static class Inspect
{
    public const int DotsPerTile = 128;
    /// <summary>色数の上限（合否）。仕様は「12〜24色ほど。色数では縛らない」なので、減色されていない（ぼかしやグラデーションが残る）ことだけを落とす。</summary>
    /// 2026-12-08（光の反映と街角の作り込み）：絵柄仕様の第4版「色の数は絞らない」に合わせ、64 → 256 にした（減色の処理を通っていない絵を落とすことは変えない）。
    /// 2026-12-08（描き込みと車と街の直し 塊A）：256 で減色すると、レンガ7個×7段の範囲の「90%を覆う色」が 59→43（1倍）、126→67（2倍）に減った（塊A-1 で測った）。1024 にした（減色の処理を通っていない絵を落とすことは変えない）。
    public const int MaxColors = 1024;
    /// <summary>繰り返す絵：左半分と右半分の明るさの差（平均の明るさに対する割合）がこれを超えたら警告。</summary>
    public const double SideBiasWarn = 0.06;
    /// <summary>部品の絵：横方向の明るさの変化の偏り（−1〜1。0＝偏りなし）がこれを超えたら警告。</summary>
    public const double GradientBiasWarn = 0.10;
    /// <summary>継ぎ目の差が、内側の「同じ位置の」境目の差の最大を、この倍率より超えたら警告。</summary>
    public const double SeamWarnRatio = 1.15;
    /// <summary>並びの検査：レシピの周期の強さが、測った範囲で最も強い周期のこの割合以上なら「レシピどおり」とみなす。</summary>
    public const double PeriodStrengthMin = 0.8;

    public sealed class Check
    {
        public string Name;
        public bool IsGate;   // true：合否、false：警告
        public bool Ok;
        public string Value;
    }

    public static List<Check> Run(Img img, Recipe r)
    {
        var list = new List<Check>();

        // 大きさ（合否）
        bool sizeOk = img.W == r.ExpectWidth && img.H == r.ExpectHeight;
        bool mult4 = img.W % 4 == 0 && img.H % 4 == 0;
        string tiles = $"{img.W / (double)DotsPerTile:0.##}×{img.H / (double)DotsPerTile:0.##}マス";
        string sizeNote = !sizeOk ? $"（レシピは {r.ExpectWidth}×{r.ExpectHeight}）" : !mult4 && r.SizeException != null ? "（4の倍数でない：" + r.SizeException + "）" : !mult4 ? "（4ドットの倍数でない）" : "";
        list.Add(new Check { Name = "大きさ", IsGate = true, Ok = sizeOk && (mult4 || r.SizeException != null), Value = $"{img.W}×{img.H}（{tiles}）{sizeNote}" });

        // 色数（合否）
        int colors = img.CountColors();
        list.Add(new Check { Name = "色数", IsGate = true, Ok = colors <= MaxColors, Value = colors + "色" });

        // 半透明の画素（合否）
        int semi = 0;
        for (int i = 3; i < img.P.Length; i += 4)
            if (img.P[i] > 0 && img.P[i] < 255) semi++;
        list.Add(new Check { Name = "半透明の画素", IsGate = true, Ok = semi == 0, Value = semi + "画素" });

        // 左右の明るさの偏り（警告）
        if (r.Kind == "sprite" && r.Cell.HasValue)
        {
            // 部品は形が左右対称でないので、左右の半分の平均では形の偏りまで拾う。となり合う画素の明るさの変化が、右向きに暗く（明るく）なる方へ偏っているかで見る
            double g = SpriteGradientBias(img, r.Cell.Value);
            list.Add(new Check { Name = "左右の明るさの偏り", IsGate = false, Ok = Math.Abs(g) <= GradientBiasWarn, Value = $"{g:+0.00;-0.00}（部品ごとの最大。右へ行くほど暗いと＋）" });
        }
        else
        {
            double bias = SideBias(img, 0, 0, img.W, img.H);
            list.Add(new Check { Name = "左右の明るさの偏り", IsGate = false, Ok = Math.Abs(bias) <= SideBiasWarn, Value = $"{bias * 100:+0.0;-0.0}%（左が明るいと＋）" });
        }

        // 並びの決まった絵（合否）
        if (r.PatternW.HasValue)
        {
            var m = MeasurePattern(img, r.PatternW.Value, r.PatternH.Value);
            bool ok = m.RowStrength >= PeriodStrengthMin && m.ColStrength >= PeriodStrengthMin &&
                      Math.Abs(m.ShiftMod - r.PatternShift.Value) <= 1;
            list.Add(new Check
            {
                Name = "1個の幅・段の高さ・ずれ",
                IsGate = true,
                Ok = ok,
                Value = $"段の高さ{r.PatternH}の周期の強さ {m.RowStrength:0.00}、幅{r.PatternW}の強さ {m.ColStrength:0.00}、段ごとのずれ {m.ShiftMod}（レシピ {r.PatternShift}）。" +
                        $"参考：周期だけで測ると {m.BlindW}×{m.BlindH}",
            });
        }

        // 継ぎ目（警告）
        if (r.Kind == "tile")
        {
            var sx = Seam(img, true, r.PatternW);
            var sy = Seam(img, false, r.PatternH);
            list.Add(new Check
            {
                Name = "継ぎ目",
                IsGate = false,
                Ok = sx.ratio <= SeamWarnRatio && sy.ratio <= SeamWarnRatio,
                Value = $"左右 {sx.seam:0}（内側の同じ位置の最大 {sx.max:0}、{sx.ratio:0.00}倍）、上下 {sy.seam:0}（{sy.max:0}、{sy.ratio:0.00}倍）",
            });
        }

        // 切り抜きの部品（合否）
        if (r.Kind == "sprite")
        {
            int residue = KeyResidue(img);
            list.Add(new Check { Name = "輪郭に残った背景色", IsGate = true, Ok = residue == 0, Value = residue + "画素" });
            if (r.Parts.HasValue && r.Cell.HasValue)
            {
                int found = 0;
                for (int k = 0; k * r.Cell.Value < img.W; k++)
                {
                    bool any = false;
                    for (int y = 0; y < img.H && !any; y++)
                        for (int x = k * r.Cell.Value; x < Math.Min(img.W, (k + 1) * r.Cell.Value) && !any; x++)
                            any = img.A(x, y) > 0;
                    if (any) found++;
                }
                list.Add(new Check { Name = "切り出せた個数", IsGate = true, Ok = found == r.Parts, Value = $"{found}個（レシピ {r.Parts}個）" });
            }
        }
        return list;
    }

    static double SideBias(Img img, int x0, int y0, int w, int h)
    {
        double left = 0, right = 0;
        int nl = 0, nr = 0;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                var (r, g, b, a) = img.Get(x, y);
                if (a == 0) continue;
                double l = Img.Luma(r, g, b);
                if (x - x0 < w / 2) { left += l; nl++; }
                else if (x - x0 >= w - w / 2) { right += l; nr++; }
            }
        if (nl == 0 || nr == 0) return 0;
        left /= nl;
        right /= nr;
        return (left - right) / ((left + right) / 2);
    }

    /// <summary>
    /// 部品ごとに、横にとなり合う不透明な画素の明るさの差（左−右）の合計を、差の絶対値の合計で割る（−1〜1）。
    /// 左から光を当てた描き方なら、どの面でも右へ行くほど暗くなるので＋に偏る。形が左右対称でなくても影響を受けにくい。
    /// </summary>
    static double SpriteGradientBias(Img img, int cell)
    {
        double worst = 0;
        for (int x0 = 0; x0 < img.W; x0 += cell)
        {
            double sum = 0, abs = 0;
            for (int y = 0; y < img.H; y++)
                for (int x = x0; x < Math.Min(img.W, x0 + cell) - 1; x++)
                {
                    var p = img.Get(x, y);
                    var q = img.Get(x + 1, y);
                    if (p.a == 0 || q.a == 0) continue;
                    double d = Img.Luma(p.r, p.g, p.b) - Img.Luma(q.r, q.g, q.b);
                    sum += d;
                    abs += Math.Abs(d);
                }
            double b = abs > 0 ? sum / abs : 0;
            if (Math.Abs(b) > Math.Abs(worst)) worst = b;
        }
        return worst;
    }

    /// <summary>
    /// 繰り返したときの継ぎ目（右端と左端の列の色の差）を、絵の内側の「同じ位置の」境目（周期 period のとき、
    /// 周期の切れ目にあたる境目。周期がなければ全部）の差の最大と比べる。horizontal=false なら上下。
    /// </summary>
    public static (double seam, double max, double ratio) Seam(Img img, bool horizontal, int? period)
    {
        int n = horizontal ? img.W : img.H, m = horizontal ? img.H : img.W;
        double Diff(int a, int b)
        {
            double s = 0;
            for (int k = 0; k < m; k++)
            {
                int ia = horizontal ? img.Index(a, k) : img.Index(k, a);
                int ib = horizontal ? img.Index(b, k) : img.Index(k, b);
                s += Math.Abs(img.P[ia] - img.P[ib]) + Math.Abs(img.P[ia + 1] - img.P[ib + 1]) + Math.Abs(img.P[ia + 2] - img.P[ib + 2]);
            }
            return s / m;
        }
        double seam = Diff(n - 1, 0);
        double max = 0;
        for (int i = 0; i < n - 1; i++)
        {
            if (period.HasValue && period.Value > 1 && n % period.Value == 0 && (i + 1) % period.Value != 0) continue;
            max = Math.Max(max, Diff(i, i + 1));
        }
        return (seam, max, max > 0 ? seam / max : 0);
    }

    public sealed class PatternMeasure
    {
        /// <summary>レシピの段の高さ・幅の周期の強さ（範囲の中で最も強い周期に対する割合。1なら最強）。</summary>
        public double RowStrength, ColStrength;
        /// <summary>となりの段どうしの、横のずれ（レシピの幅で割った余り。最も多かった値）。</summary>
        public int ShiftMod;
        /// <summary>レシピを見ずに、最も強い周期のうち一番短いものを取った値（参考）。</summary>
        public int BlindW, BlindH;
    }

    /// <summary>
    /// 並びがレシピどおりかを測る。段の高さ：行ごとの明るさの平均の自己相関。幅：段ごとの列の明るさの自己相関の合計。
    /// ずれ：となりの段どうしの列の明るさを、ずらしながら比べて一番合う量。
    /// 幅とずれは、列の明るさそのものではなく、変わり目（となりの列との差）で測る。瓦のように継ぎ目を弱め、1枚ごとの明るさがばらばらな絵では、
    /// 明るさそのものの周期が出ず、幅を半分と読み違えた（2026-12-07 に確認）。
    /// 合否は「レシピの値の半分〜1.5倍の範囲で、レシピの周期が最も強い周期と同じくらい強いか」で見る（2倍の周期は、繰り返しの性質で必ず強く出るので範囲に入れない）。
    /// </summary>
    public static PatternMeasure MeasurePattern(Img img, int expectW, int expectH)
    {
        int W = img.W, H = img.H;
        var lum = new double[H, W];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                var (r, g, b, _) = img.Get(x, y);
                lum[y, x] = Img.Luma(r, g, b);
            }
        var rowMean = new double[H];
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++) rowMean[y] += lum[y, x];
            rowMean[y] /= W;
        }
        var res = new PatternMeasure();
        var rowScore = Autocorr(new[] { rowMean }, Math.Max(2, expectH / 2), Math.Min(H / 2, expectH * 3 / 2));
        res.RowStrength = Strength(rowScore, expectH);
        res.BlindH = Blind(rowScore);

        // 目地の行（レシピの段の高さの中で最も暗い位相）から、段を切り出す
        int phase = 0;
        double best = double.MaxValue;
        for (int ph = 0; ph < expectH; ph++)
        {
            double s = 0;
            int c = 0;
            for (int y = ph; y < H; y += expectH) { s += rowMean[y]; c++; }
            if (s / c < best) { best = s / c; phase = ph; }
        }
        // 段ごとの列の明るさの「変わり目」の信号（となりの列との差の絶対値）。1個ごとの明るさがばらばらでも、変わり目は1個の幅ごとに並ぶ
        var courses = new List<double[]>();
        for (int y0 = phase + 1; y0 + expectH - 1 <= H; y0 += expectH)
        {
            var prof = new double[W];
            for (int y = y0; y < y0 + expectH - 1; y++)
                for (int x = 0; x < W; x++) prof[x] += lum[y, x];
            var edge = new double[W];
            for (int x = 0; x < W; x++) edge[x] = Math.Abs(prof[(x + 1) % W] - prof[x]);
            courses.Add(edge);
        }
        if (courses.Count == 0) return res;
        var colScore = Autocorr(courses.ToArray(), Math.Max(2, expectW / 2), Math.Min(W / 2, expectW * 3 / 2));
        res.ColStrength = Strength(colScore, expectW);
        res.BlindW = Blind(colScore);

        var shifts = new Dictionary<int, int>();
        for (int k = 0; k + 1 < courses.Count; k++)
        {
            int s = BestShift(courses[k], courses[k + 1]) % expectW;
            shifts[s] = shifts.TryGetValue(s, out int c) ? c + 1 : 1;
        }
        res.ShiftMod = shifts.Count > 0 ? shifts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).First().Key : 0;
        return res;
    }

    static double[] Autocorr(double[][] profiles, int minLag, int maxLag)
    {
        var score = new double[maxLag + 1];
        for (int i = 0; i < score.Length; i++) score[i] = double.NaN;
        for (int lag = minLag; lag <= maxLag; lag++) score[lag] = 0;
        foreach (var p in profiles)
        {
            int n = p.Length;
            double mean = p.Average();
            double var0 = p.Sum(v => (v - mean) * (v - mean));
            if (var0 <= 0) continue;
            for (int lag = minLag; lag <= maxLag; lag++)
            {
                double s = 0;
                for (int i = 0; i < n; i++) s += (p[i] - mean) * (p[(i + lag) % n] - mean);
                score[lag] += s / var0;
            }
        }
        return score;
    }

    static double Strength(double[] score, int lag)
    {
        double max = score.Where(v => !double.IsNaN(v)).Max();
        if (lag >= score.Length || double.IsNaN(score[lag]) || max <= 0) return 0;
        return score[lag] / max;
    }

    static int Blind(double[] score)
    {
        double max = score.Where(v => !double.IsNaN(v)).Max();
        for (int lag = 0; lag < score.Length; lag++)
        {
            if (double.IsNaN(score[lag])) continue;
            bool peak = (lag + 1 >= score.Length || double.IsNaN(score[lag + 1]) || score[lag] >= score[lag + 1]) &&
                        (lag == 0 || double.IsNaN(score[lag - 1]) || score[lag] >= score[lag - 1]);
            if (peak && score[lag] >= 0.8 * max) return lag;
        }
        return Array.IndexOf(score, max);
    }

    static int BestShift(double[] a, double[] b)
    {
        int n = a.Length, best = 0;
        double bestS = double.MinValue, ma = a.Average(), mb = b.Average();
        for (int s = 0; s < n; s++)
        {
            double sum = 0;
            for (int i = 0; i < n; i++) sum += (a[i] - ma) * (b[(i + s) % n] - mb);
            if (sum > bestS) { bestS = sum; best = s; }
        }
        return best;
    }

    /// <summary>不透明で、透明な画素ととなり合う（輪郭の）画素のうち、背景色（マゼンタ）に見えるもの。</summary>
    public static int KeyResidue(Img img)
    {
        int count = 0;
        for (int y = 0; y < img.H; y++)
            for (int x = 0; x < img.W; x++)
            {
                var (r, g, b, a) = img.Get(x, y);
                if (a == 0) continue;
                bool edge = false;
                for (int dy = -1; dy <= 1 && !edge; dy++)
                    for (int dx = -1; dx <= 1 && !edge; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        edge = nx < 0 || ny < 0 || nx >= img.W || ny >= img.H || img.A(nx, ny) == 0;
                    }
                if (!edge) continue;
                // 切り抜きの見分け方（wide）は明るい灰色も拾うので使わない。狭い見分け方と、色相がマゼンタの範囲かで見る
                if (Ops.KeyNarrow(r, g, b) || IsMagentaHue(r, g, b)) count++;
            }
        return count;
    }

    static bool IsMagentaHue(int r, int g, int b)
    {
        var (h, s, v) = Hsv.FromRgb(r / 255.0, g / 255.0, b / 255.0);
        return h > 0.78 && h < 0.92 && s > 0.35 && v > 0.35;
    }
}
