using System.Text;
using System.Text.Json;

namespace PixelPipeline;

/// <summary>
/// 注文書（Pipeline/orders/*.json）を読み、候補ごとに「整形 → 検査 → ノーマルマップ」を行って、
/// Pipeline/candidates/（注文の名前）/ に置く（2026-12-07 Phase 2 塊A）。
/// Unity側（PixelCity/Editor/AssetPipeline/CandidatePreview.cs）は、ここに書いた result.json を読んで、仮の取り込みと撮影をする。
/// 構想メモ 5-2 の ②注文書・④整形・⑤検査、と台帳。SourceArt/テクスチャ整形済み/ と Assets/ には書き込まない。
/// </summary>
public sealed class Order
{
    public string Id, Title, Date, Type, Target, Generator;
    public int DotsW, DotsH;
    public string NormalKind; public double NormalStrength; public int UnitW, UnitH;
    public string PreviewMaterial, PreviewScene, PreviewObject, PreviewRegion;
    public List<string> PreviewLights = new();
    public List<Candidate> Candidates = new();
    public JsonElement Raw;

    public sealed class Candidate
    {
        public string Id, Recipe, Source, Prompt, Tool, Note;
    }

    public static string OrdersDir(string root) => Path.Combine(root, "Pipeline", "orders");
    public static string CandidatesDir(string root, string id) => Path.Combine(root, "Pipeline", "candidates", id);

    public static Order Load(string root, string id)
    {
        string path = Path.Combine(OrdersDir(root), id + ".json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var r = doc.RootElement.Clone();
        var o = new Order
        {
            Raw = r,
            Id = r.GetProperty("id").GetString(),
            Title = Str(r, "title"),
            Date = Str(r, "date"),
            Type = Str(r, "type") ?? "tile",
            Target = Str(r, "target"),
            Generator = Str(r, "generator"),
        };
        if (r.TryGetProperty("dots", out var dots)) { o.DotsW = dots.GetProperty("width").GetInt32(); o.DotsH = dots.GetProperty("height").GetInt32(); }
        if (r.TryGetProperty("unit", out var unit)) { o.UnitW = unit.GetProperty("w").GetInt32(); o.UnitH = unit.GetProperty("h").GetInt32(); }
        if (r.TryGetProperty("normal", out var normal))
        {
            o.NormalKind = Str(normal, "kind");
            o.NormalStrength = normal.TryGetProperty("strength", out var st) ? st.GetDouble() : 1.0;
        }
        if (r.TryGetProperty("preview", out var pv))
        {
            o.PreviewMaterial = Str(pv, "material");
            o.PreviewScene = Str(pv, "scene");
            o.PreviewObject = Str(pv, "object");
            o.PreviewRegion = Str(pv, "region");
            if (pv.TryGetProperty("lights", out var lights)) foreach (var l in lights.EnumerateArray()) o.PreviewLights.Add(l.GetString());
        }
        foreach (var c in r.GetProperty("candidates").EnumerateArray())
            o.Candidates.Add(new Candidate
            {
                Id = c.GetProperty("id").GetString(),
                Recipe = Str(c, "recipe"),
                Source = Str(c, "source"),
                Prompt = Str(c, "prompt"),
                Tool = Str(c, "tool"),
                Note = Str(c, "note"),
            });
        return o;
    }

    static string Str(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>
    /// 候補を作る。出力（Pipeline/candidates/注文/）：
    /// current.png（今の採用品の写し）、current_n.png（今のノーマルマップの写し。あれば）、
    /// 候補.png、候補_n.png（ノーマルマップを作る注文だけ）、result.json（Unity側が読む）、検査.md。台帳（Pipeline/ledger.csv）の検査の欄を書き直す。
    /// </summary>
    public static int Run(string root, string id)
    {
        var order = Load(root, id);
        string outDir = CandidatesDir(root, order.Id);
        Directory.CreateDirectory(outDir);
        var md = new StringBuilder();
        md.AppendLine($"# 候補の検査：{order.Title}（注文 {order.Id}）");
        md.AppendLine();
        md.AppendLine($"- 実行：{DateTime.Now:yyyy-MM-dd HH:mm}（`pixelpipe order {order.Id}`）");
        md.AppendLine($"- 本番の素材：`{order.Target}`。生成の道具：{order.Generator}");
        md.AppendLine();
        md.AppendLine("| 候補 | 判定 | 合否の項目 | 警告の項目 |");
        md.AppendLine("| --- | --- | --- | --- |");

        var json = new List<Dictionary<string, object>>();
        var ledger = Ledger.Load(root);

        // 今の採用品（比べる相手）
        string targetSource = Path.Combine(root, "SourceArt", "テクスチャ整形済み", order.Target + ".png");
        string targetAsset = Path.Combine(root, "Assets", "PixelCity", "Art", "Textures", order.Target + ".png");
        string targetAssetN = Path.Combine(root, "Assets", "PixelCity", "Art", "Textures", order.Target + "_n.png");
        Recipe inspectRecipe = order.Candidates.Count > 0 && order.Candidates[0].Recipe != null
            ? Recipe.Load(Path.Combine(root, "Pipeline", "recipes", order.Candidates[0].Recipe + ".json")) : null;
        if (File.Exists(targetSource) || File.Exists(targetAsset))
        {
            var cur = Img.Load(File.Exists(targetSource) ? targetSource : targetAsset);
            cur.Save(Path.Combine(outDir, "current.png"));
            if (File.Exists(targetAssetN)) File.Copy(targetAssetN, Path.Combine(outDir, "current_n.png"), true);
            var checks = inspectRecipe != null ? Inspect.Run(cur, inspectRecipe) : new List<Inspect.Check>();
            md.AppendLine(Row("今の採用品", checks));
            json.Add(Entry("current", "今の採用品", cur, checks, File.Exists(targetAssetN) ? "current_n.png" : null, null));
        }

        foreach (var c in order.Candidates)
        {
            var recipe = Recipe.Load(Path.Combine(root, "Pipeline", "recipes", c.Recipe + ".json"));
            var notes = new List<string>();
            Img img;
            try { img = recipe.Run(root, notes); }
            catch (Exception ex)
            {
                md.AppendLine($"| {c.Id} | **失敗** | {ex.Message} | |");
                Console.WriteLine($"候補 {c.Id}: 失敗 {ex.Message}");
                continue;
            }
            img.Save(Path.Combine(outDir, c.Id + ".png"));
            string normalFile = null;
            if (order.NormalKind == "brick")
            {
                var n = Normal.FromBrick(img, new Normal.Params { BrickW = order.UnitW, BrickH = order.UnitH });
                normalFile = c.Id + "_n.png";
                n.Save(Path.Combine(outDir, normalFile));
            }
            var checks = Inspect.Run(img, recipe);
            md.AppendLine(Row(c.Id, checks));
            json.Add(Entry(c.Id, c.Note ?? c.Id, img, checks, normalFile, notes));
            bool pass = checks.Where(x => x.IsGate).All(x => x.Ok);
            var warnNames = checks.Where(x => !x.IsGate && !x.Ok).Select(x => "警告 " + x.Name).ToList();
            Console.WriteLine($"候補 {c.Id}: {(pass ? "合格" : "不合格")}" + (warnNames.Count > 0 ? "（" + string.Join("、", warnNames) + "）" : "（警告なし）"));

            // 台帳：検査の欄だけ書き直す（本人の分数などの手で書く欄は残す）
            var row = ledger.Find(order.Id, c.Id) ?? ledger.Add(order.Id, c.Id);
            row["日付"] = row.GetValueOrDefault("日付") is { Length: > 0 } d ? d : order.Date;
            row["依頼文の場所"] = c.Prompt ?? "";
            row["道具"] = c.Tool ?? order.Generator ?? "";
            row["原案"] = c.Source ?? "";
            row["整形後"] = $"Pipeline/candidates/{order.Id}/{c.Id}.png";
            row["検査の判定"] = pass ? "合格" : "不合格";
            row["検査の数値"] = string.Join(" / ", checks.Select(x => $"{x.Name} {x.Value}"));
            row["警告"] = string.Join(" / ", checks.Where(x => !x.IsGate && !x.Ok).Select(x => x.Name));
        }
        ledger.Save(root);

        var result = new Dictionary<string, object>
        {
            ["order"] = order.Id,
            ["title"] = order.Title,
            ["target"] = order.Target,
            ["type"] = order.Type,
            ["normalStrength"] = order.NormalStrength,
            ["previewMaterial"] = order.PreviewMaterial,
            ["previewScene"] = order.PreviewScene,
            ["previewObject"] = order.PreviewObject,
            ["previewRegion"] = order.PreviewRegion,
            ["lights"] = order.PreviewLights,
            ["entries"] = json,
        };
        File.WriteAllText(Path.Combine(outDir, "result.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "検査.md"), md.ToString(), new UTF8Encoding(false));
        Console.WriteLine("出力：" + outDir);
        return 0;
    }

    static string Row(string label, List<Inspect.Check> checks)
    {
        var gates = checks.Where(x => x.IsGate).ToList();
        var warns = checks.Where(x => !x.IsGate).ToList();
        string verdict = gates.All(x => x.Ok) ? "合格" : "**不合格**";
        return $"| {label} | {verdict} | {string.Join("<br>", gates.Select(x => (x.Ok ? "○ " : "× ") + x.Name + "：" + x.Value))} | {string.Join("<br>", warns.Select(x => (x.Ok ? "― " : "**警告** ") + x.Name + "：" + x.Value))} |";
    }

    static Dictionary<string, object> Entry(string id, string label, Img img, List<Inspect.Check> checks, string normalFile, List<string> notes) => new()
    {
        ["id"] = id,
        ["label"] = label,
        ["file"] = id + ".png",
        ["normal"] = normalFile,
        ["width"] = img.W,
        ["height"] = img.H,
        ["pass"] = checks.Where(x => x.IsGate).All(x => x.Ok),
        ["warnings"] = checks.Where(x => !x.IsGate && !x.Ok).Select(x => $"{x.Name}：{x.Value}").ToList(),
        ["failures"] = checks.Where(x => x.IsGate && !x.Ok).Select(x => $"{x.Name}：{x.Value}").ToList(),
        ["notes"] = notes ?? new List<string>(),
    };

    /// <summary>
    /// Unity上の見え方（CandidatePreview.Capture が書いた captures/metrics.json）を、台帳の「Unity上の見え方」の欄に書く。
    /// </summary>
    public static int RecordView(string root, string id)
    {
        string path = Path.Combine(CandidatesDir(root, id), "captures", "metrics.json");
        if (!File.Exists(path)) { Console.Error.WriteLine("撮影の結果がありません：" + path); return 2; }
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var texts = new Dictionary<string, List<string>>();
        foreach (var light in doc.RootElement.GetProperty("lights").EnumerateArray())
        {
            string lightName = light.GetProperty("light").GetString();
            JsonElement? baseStats = null;
            foreach (var shot in light.GetProperty("shots").EnumerateArray())
            {
                string cid = shot.GetProperty("id").GetString();
                var st = shot.GetProperty("stats");
                if (cid == "current") { baseStats = st; continue; }
                if (baseStats == null) continue;
                double R(string k) => st.GetProperty(k).GetDouble() / Math.Max(1e-6, baseStats.Value.GetProperty(k).GetDouble());
                var warns = shot.GetProperty("viewWarnings").EnumerateArray().Select(w => w.GetString()).ToList();
                string t = $"{lightName}：今の採用品に対して平均{R("mean"):0.00}倍・明暗の幅{R("range"):0.00}倍・細かな明暗{R("local"):0.00}倍、" + (warns.Count == 0 ? "警告なし" : "警告 " + string.Join("、", warns));
                if (!texts.TryGetValue(cid, out var list)) texts[cid] = list = new List<string>();
                list.Add(t);
            }
        }
        var ledger = Ledger.Load(root);
        foreach (var (cid, list) in texts)
        {
            var row = ledger.Find(id, cid) ?? ledger.Add(id, cid);
            row["Unity上の見え方"] = string.Join(" / ", list);
            Console.WriteLine($"候補 {cid}: {row["Unity上の見え方"]}");
        }
        ledger.Save(root);
        return 0;
    }

    /// <summary>
    /// ⑨本番へ反映：選んだ候補を、SourceArt/テクスチャ整形済み/（本番の名前）.png と Assets/PixelCity/Art/Textures/（本番の名前）.png
    /// （ノーマルマップがあれば _n.png も）に写す。写す前の素材は Pipeline/差し替え前/（日付）_（注文）/ に残す。
    /// root を変えると、そのフォルダを根として扱う（複製の上で試すため）。台帳の採否を書く。
    /// Assets の画像は .meta（GUID と読み込み設定）を残したまま中身だけ替わるので、マテリアルの参照はそのまま。Unityで読み込み直すと反映される。
    /// </summary>
    public static int Promote(string root, string id, string candidateId, string dataRoot)
    {
        var order = Load(root, id);
        if (!order.Candidates.Any(c => c.Id == candidateId)) { Console.Error.WriteLine($"候補 {candidateId} は注文 {id} にありません"); return 2; }
        string srcDir = CandidatesDir(dataRoot, order.Id);
        string src = Path.Combine(srcDir, candidateId + ".png");
        if (!File.Exists(src)) { Console.Error.WriteLine($"候補の画像がありません（先に pixelpipe order {id}）：{src}"); return 2; }
        string srcN = Path.Combine(srcDir, candidateId + "_n.png");
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backup = Path.Combine(dataRoot, "Pipeline", "差し替え前", $"{stamp}_{order.Id}");
        var targets = new List<(string from, string to, string backupName)>
        {
            (src, Path.Combine(dataRoot, "SourceArt", "テクスチャ整形済み", order.Target + ".png"), "SourceArt_" + order.Target + ".png"),
            (src, Path.Combine(dataRoot, "Assets", "PixelCity", "Art", "Textures", order.Target + ".png"), "Assets_" + order.Target + ".png"),
        };
        if (File.Exists(srcN))
            targets.Add((srcN, Path.Combine(dataRoot, "Assets", "PixelCity", "Art", "Textures", order.Target + "_n.png"), "Assets_" + order.Target + "_n.png"));

        var newImg = Img.Load(src);
        bool anyExisting = targets.Any(t => File.Exists(t.to));
        if (anyExisting) Directory.CreateDirectory(backup);
        foreach (var (from, to, backupName) in targets)
        {
            if (File.Exists(to))
            {
                File.Copy(to, Path.Combine(backup, backupName), false);
                var old = Img.Load(to);
                if (to.EndsWith(order.Target + ".png") && (old.W != newImg.W || old.H != newImg.H))
                    Console.WriteLine($"注意：大きさが変わります（{old.W}×{old.H} → {newImg.W}×{newImg.H}）。Unityで、この素材を使う物を作り直してください（メニュー PixelCity > 住宅を再生成 など）");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(from, to, true);
            Console.WriteLine($"反映：{Path.GetRelativePath(dataRoot, to)}");
        }
        if (anyExisting) File.WriteAllText(Path.Combine(backup, "メモ.txt"),
            $"注文 {order.Id} の候補 {candidateId} を本番へ反映する前の素材（{DateTime.Now:yyyy-MM-dd HH:mm}）。\n元に戻すときは、名前の前の SourceArt_ / Assets_ を外して、同じ名前の場所へ写す。\n",
            new UTF8Encoding(false));
        Console.WriteLine(anyExisting ? $"差し替え前の素材：{Path.GetRelativePath(dataRoot, backup)}" : "新しい素材（差し替える相手はない）");

        var ledger = Ledger.Load(dataRoot);
        foreach (var c in order.Candidates)
        {
            var row = ledger.Find(order.Id, c.Id) ?? ledger.Add(order.Id, c.Id);
            if (c.Id == candidateId) row["採否"] = $"採用（{DateTime.Now:yyyy-MM-dd} 反映）";
            else if (string.IsNullOrEmpty(row.GetValueOrDefault("採否")) || row["採否"] == "未定") row["採否"] = "不採用（ほかの候補を採用）";
        }
        ledger.Save(dataRoot);
        Console.WriteLine("Unityでは、読み込み直し（Assets > Refresh）のあと、見た目を確かめてください。");
        return 0;
    }
}
