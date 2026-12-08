using System.Text;

namespace PixelPipeline;

/// <summary>
/// 使い方（Pipeline/README.md にも書いた）
///   pixelpipe run [レシピ名 ...]   … レシピを実行して Pipeline/runs/日時/ に出し、今の整形済みと比べ、検査し、結果.md を書く（省略で全部）
///   pixelpipe inspect 画像 レシピ名 … 1枚を検査する
///   pixelpipe estimate 画像 ...    … 原案の全体のドット数を推定する
///   pixelpipe order 注文 / view 注文 / promote 注文 候補 [--root フォルダ] … 注文書から候補を作る・見え方を台帳へ・本番へ反映（2026-12-07）
/// SourceArt/テクスチャ整形済み/ と Assets/ には書き込まない。
/// </summary>
public static class Program
{
    /// <summary>相談役が手で決めた全体のドット数（README の表と、整形済みの画像の大きさから）。ドット数の推定の答え合わせに使う。</summary>
    static readonly (string source, double dots, string basis)[] KnownDots =
    {
        ("SourceArt/テクスチャ原案/leafclump-bright-gen-20261206.png", 96, "README の表"),
        ("SourceArt/テクスチャ原案/leafclump-dark-gen-20261206.png", 98, "README の表"),
        ("SourceArt/テクスチャ原案/grass-tuft-gen-20261206.png", 122, "README の表"),
        ("SourceArt/テクスチャ原案/bark-gen-20261206.png", 93, "README の表"),
        ("SourceArt/テクスチャ原案/leaf-gen-20261206.png", 110, "整形済み tree_leaf_01.png が 110×110（推定の組）"),
        ("SourceArt/テクスチャ原案/grass-gen-20261206.png", 192, "相談役：202と推定したが約192が正しかった（ground_grass_01 が 192×192）"),
    };

    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string root = FindRoot();
        if (args.Length == 0) return Usage();
        try
        {
            switch (args[0])
            {
                case "run": return RunAll(root, args.Skip(1).ToArray());
                case "inspect":
                {
                    var r = Recipe.Load(Path.Combine(root, "Pipeline", "recipes", args[2] + ".json"));
                    foreach (var c in Inspect.Run(Img.Load(args[1]), r))
                        Console.WriteLine($"{(c.IsGate ? "合否" : "警告")} {(c.Ok ? "○" : "×")} {c.Name}: {c.Value}");
                    return 0;
                }
                case "order":
                    // order 注文の名前：候補を整形・検査し、Pipeline/candidates/注文/ に置く（Unity側の撮影の入力）
                    return Order.Run(root, args[1]);
                case "view":
                    // view 注文：Unity上の見え方（撮影の数値）を台帳に書く
                    return Order.RecordView(root, args[1]);
                case "promote":
                {
                    // promote 注文 候補 [--root フォルダ]：選んだ候補を本番の素材へ反映する。--root で別のフォルダを根として扱う（複製の上で試す）
                    string dataRoot = root;
                    int k = Array.IndexOf(args, "--root");
                    if (k >= 0 && k + 1 < args.Length) dataRoot = Path.GetFullPath(args[k + 1]);
                    return Order.Promote(root, args[1], args[2], dataRoot);
                }
                case "normal":
                {
                    // normal 色の絵 出力 幅 高さ：レンガの並びの絵からノーマルマップを作る
                    var color = Img.Load(args[1]);
                    Normal.FromBrick(color, new Normal.Params { BrickW = int.Parse(args[3]), BrickH = int.Parse(args[4]), LightMortar = args.Length > 5 && args[5] == "light" }).Save(args[2]);
                    return 0;
                }
                case "normal-fit":
                {
                    // normal-fit 色の絵 今のノーマルマップ 幅 高さ：明るさを足す割合と G の向きを変えて、今のノーマルマップとの差を出す
                    var color = Img.Load(args[1]); var reference = Img.Load(args[2]);
                    int bw = int.Parse(args[3]), bh = int.Parse(args[4]);
                    foreach (int gs in new[] { 1, -1 })
                        foreach (double slope in new[] { 1.0, 2.0, 3.0 })
                            foreach (double lw in new[] { 0.0, 0.1, 0.2, 0.3, 0.5, 0.75, 1.0, 1.5 })
                            {
                                var n = Normal.FromBrick(color, new Normal.Params { BrickW = bw, BrickH = bh, Slope = slope, LumWeight = lw, GreenSign = gs });
                                var (m, w8) = Normal.Diff(n, reference);
                                Console.WriteLine($"G {gs:+0;-0} 倍率 {slope} 明るさ {lw}: 平均の差 {m:0.00}、±8以内 {w8 * 100:0.0}%");
                            }
                    return 0;
                }
                case "set":
                {
                    // set 注文 候補 列=値 [列=値 ...]：台帳の手で書く欄を書く（2026-12-07 追加）。列がなければ右端に足す。行がなければ足す
                    var ledger = Ledger.Load(root);
                    var row = ledger.Find(args[1], args[2]) ?? ledger.Add(args[1], args[2]);
                    foreach (var kv in args.Skip(3))
                    {
                        int eq = kv.IndexOf('=');
                        if (eq <= 0) throw new ArgumentException("列=値 の形で書いてください：" + kv);
                        string col = kv.Substring(0, eq), val = kv.Substring(eq + 1);
                        ledger.EnsureColumn(col);
                        row[col] = val;
                        Console.WriteLine($"{args[1]} {args[2]}：{col} ＝ {val}");
                    }
                    ledger.Save(root);
                    return 0;
                }
                case "estimate":
                    foreach (var f in args.Skip(1))
                    {
                        var e = Estimate.Run(Img.Load(f));
                        Console.WriteLine($"{Path.GetFileName(f)}: 全体 {e.Dots:0.##} ドット（1ドット {e.PixelsPerDot:0.00} 画素）　山：{string.Join("、", e.Peaks.Select(p => $"{p.dots:0.##}({p.power:0.00})"))}");
                    }
                    return 0;
                default: return Usage();
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("エラー：" + ex.Message);
            return 1;
        }
    }

    static int Usage()
    {
        Console.WriteLine("pixelpipe run [レシピ名...] | inspect 画像 レシピ名 | estimate 画像... | order 注文 | promote 注文 候補 [--root フォルダ] | normal 色の絵 出力 幅 高さ | normal-fit 色の絵 今のノーマルマップ 幅 高さ");
        return 2;
    }

    static string FindRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !(Directory.Exists(Path.Combine(dir.FullName, "SourceArt")) && Directory.Exists(Path.Combine(dir.FullName, "Pipeline"))))
            dir = dir.Parent;
        if (dir == null) throw new DirectoryNotFoundException("PixelCityLab のフォルダの中で実行してください");
        return dir.FullName;
    }

    static int RunAll(string root, string[] names)
    {
        var recipeDir = Path.Combine(root, "Pipeline", "recipes");
        var files = Directory.GetFiles(recipeDir, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToList();
        if (names.Length > 0) files = files.Where(f => names.Contains(Path.GetFileNameWithoutExtension(f))).ToList();
        var outDir = Path.Combine(root, "Pipeline", "runs", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(Path.Combine(outDir, "比較"));

        var md = new StringBuilder();
        md.AppendLine("# 整形の道具：作り直しと検査の結果（" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "）");
        md.AppendLine();
        md.AppendLine("- 出力：このフォルダの `*.png`。比べた画像は `比較/`（左：今の整形済み、中：作り直し、右：±8を超えて違う画素を赤）。");
        md.AppendLine("- 一致率：各色 ±" + Compare.Tolerance + " 以内の画素の割合（透明どうしは一致）。色の割合の差：16段階にまとめた色ごとの画素の割合の差（0＝同じ、1＝まったく違う）。");
        md.AppendLine();

        var compareRows = new List<string>();
        var inspectRows = new List<string>();
        foreach (var file in files)
        {
            var recipe = Recipe.Load(file);
            var notes = new List<string>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Img ours;
            try
            {
                ours = recipe.Run(root, notes);
            }
            catch (Exception ex)
            {
                compareRows.Add($"| {recipe.Name} | 失敗：{ex.Message} | | | | | |");
                Console.WriteLine($"{recipe.Name}: 失敗 {ex.Message}");
                continue;
            }
            ours.Save(Path.Combine(outDir, recipe.Name + ".png"));
            string time = $"{sw.Elapsed.TotalSeconds:0.0}秒";

            Img reference = recipe.Reference != null && File.Exists(Path.Combine(root, recipe.Reference)) ? Img.Load(Path.Combine(root, recipe.Reference)) : null;
            if (reference != null)
            {
                var c = Compare.Run(ours, reference, Path.Combine(outDir, "比較", recipe.Name + "_比較.png"));
                string size = c.SameSize ? "同じ" : $"違う（今 {reference.W}×{reference.H}、作り直し {ours.W}×{ours.H}）";
                compareRows.Add($"| {recipe.Name} | {size} | {(c.Match >= 0 ? (c.Match * 100).ToString("0.0") + "%" : "—")} | {(c.OpaqueMatch >= 0 ? (c.OpaqueMatch * 100).ToString("0.0") + "%" : "—")} | {c.PaletteDistance:0.00} | {time} | {string.Join("。", notes)} |");
                Console.WriteLine($"{recipe.Name}: 大きさ {size}、一致 {(c.Match >= 0 ? (c.Match * 100).ToString("0.0") + "%" : "-")}、色の割合の差 {c.PaletteDistance:0.00}");
            }

            void AddInspect(string label, Img img)
            {
                var checks = Inspect.Run(img, recipe);
                var gates = checks.Where(x => x.IsGate).ToList();
                var warns = checks.Where(x => !x.IsGate).ToList();
                string verdict = gates.All(x => x.Ok) ? "合格" : "**不合格**";
                string gateText = string.Join("<br>", gates.Select(x => (x.Ok ? "○ " : "× ") + x.Name + "：" + x.Value));
                string warnText = string.Join("<br>", warns.Select(x => (x.Ok ? "― " : "**警告** ") + x.Name + "：" + x.Value));
                inspectRows.Add($"| {recipe.Name} | {label} | {verdict} | {gateText} | {warnText} |");
            }
            if (reference != null) AddInspect("今の整形済み", reference);
            AddInspect("作り直し", ours);
        }

        md.AppendLine("## 作り直しと、今の整形済みとの比較");
        md.AppendLine();
        md.AppendLine("| 素材 | 大きさ | 一致率 | 不透明な画素だけの一致率 | 色の割合の差 | 時間 | 途中の情報 |");
        md.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        compareRows.ForEach(r => md.AppendLine(r));
        md.AppendLine();
        md.AppendLine("## 検査（合否と警告）");
        md.AppendLine();
        md.AppendLine("| 素材 | 対象 | 判定 | 合否の項目 | 警告の項目 |");
        md.AppendLine("| --- | --- | --- | --- | --- |");
        inspectRows.ForEach(r => md.AppendLine(r));
        md.AppendLine();

        md.AppendLine("## ドット数の推定（原案から、全体が何ドットか）");
        md.AppendLine();
        md.AppendLine("| 原案 | 相談役の値 | 推定 | 差 | 当たり | 倍の関係 | 強い山（ドット数(強さ)） | 相談役の値の根拠 |");
        md.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (var (source, dots, basis) in KnownDots)
        {
            var path = Path.Combine(root, source);
            if (!File.Exists(path)) continue;
            var e = Estimate.Run(Img.Load(path));
            double diff = e.Dots - dots;
            string hit = Math.Abs(diff) <= dots * 0.02 ? "○" : Math.Abs(diff) <= dots * 0.05 ? "△" : "×";
            double ratio = e.Dots / dots;
            string rel = Math.Abs(ratio - 2) <= 0.06 ? $"推定は約2倍（{ratio:0.00}倍）" : Math.Abs(ratio - 0.5) <= 0.015 ? $"推定は約半分（{ratio:0.00}倍）" : "―";
            md.AppendLine($"| {Path.GetFileName(source)} | {dots} | {e.Dots:0.##} | {diff:+0.##;-0.##;0} | {hit} | {rel} | {string.Join("、", e.Peaks.Select(p => $"{p.dots:0.##}({p.power:0.00})"))} | {basis} |");
            Console.WriteLine($"推定 {Path.GetFileName(source)}: 相談役 {dots}、推定 {e.Dots:0.##}");
        }
        md.AppendLine();
        md.AppendLine("当たり：○＝差が2%以内、△＝5%以内、×＝それより大きい。");

        File.WriteAllText(Path.Combine(outDir, "結果.md"), md.ToString(), new UTF8Encoding(false));
        Console.WriteLine("出力：" + outDir);
        return 0;
    }
}
