using System.Text.Json;

namespace PixelPipeline;

/// <summary>
/// 素材ごとの手順書（レシピ）。Pipeline/recipes/*.json を1つ読む。書き方は Pipeline/README.md。
/// </summary>
public sealed class Recipe
{
    public string Path;
    public string Name;
    public string Description;
    /// <summary>原案（リポジトリの根からの相対パス）。計算で作る絵は null。</summary>
    public string Source;
    /// <summary>今の整形済みの画像（比べる相手）。</summary>
    public string Reference;
    /// <summary>tile（繰り返す絵）／sprite（切り抜きの部品を並べた絵）／single（繰り返さない絵）。</summary>
    public string Kind;
    public int ExpectWidth, ExpectHeight;
    /// <summary>4ドットの倍数でなくてよい理由（幹の絵など）。null なら4の倍数を求める。</summary>
    public string SizeException;
    /// <summary>並びの決まった絵の、1個の幅・段の高さ・段ごとのずれ（検査用）。</summary>
    public int? PatternW, PatternH, PatternShift;
    /// <summary>切り抜きの部品の個数とマスの大きさ（検査用）。</summary>
    public int? Parts, Cell;
    public List<JsonElement> Steps = new();

    public static Recipe Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var r = doc.RootElement;
        var recipe = new Recipe
        {
            Path = path,
            Name = r.GetProperty("name").GetString(),
            Description = Str(r, "description"),
            Source = Str(r, "source"),
            Reference = Str(r, "reference"),
            Kind = Str(r, "kind") ?? "tile",
        };
        var expect = r.GetProperty("expect");
        recipe.ExpectWidth = expect.GetProperty("width").GetInt32();
        recipe.ExpectHeight = expect.GetProperty("height").GetInt32();
        recipe.SizeException = Str(expect, "sizeException");
        if (r.TryGetProperty("pattern", out var pat))
        {
            recipe.PatternW = pat.GetProperty("brickW").GetInt32();
            recipe.PatternH = pat.GetProperty("brickH").GetInt32();
            recipe.PatternShift = pat.GetProperty("shift").GetInt32();
        }
        if (r.TryGetProperty("parts", out var parts)) recipe.Parts = parts.GetInt32();
        if (r.TryGetProperty("cell", out var cell)) recipe.Cell = cell.GetInt32();
        foreach (var s in r.GetProperty("steps").EnumerateArray()) recipe.Steps.Add(s.Clone());
        return recipe;
    }

    static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>手順を順に実行して、整形後の画像を返す。notes に途中の情報（見つけた段の数など）を足す。</summary>
    public Img Run(string root, List<string> notes)
    {
        Img img = Source != null ? Img.Load(System.IO.Path.Combine(root, Source)) : null;
        foreach (var step in Steps)
        {
            string op = step.GetProperty("op").GetString();
            switch (op)
            {
                case "fit":
                {
                    int dots = I(step, "dots");
                    img = Ops.Fit(img, dots, I(step, "dotsY", dots), I(step, "colors", 14), Ops.KeyRule(S(step, "key") ?? "none"));
                    break;
                }
                case "resynth":
                {
                    var p = new Ops.ResynthParams
                    {
                        BrickW = I(step, "brickW"),
                        BrickH = I(step, "brickH"),
                        Columns = I(step, "columns"),
                        Rows = step.TryGetProperty("rows", out var rows) ? rows.GetInt32() : null,
                        RowGap = I(step, "rowGap"),
                        ColGap = I(step, "colGap"),
                        RowDarkPercent = D(step, "rowDarkPercent", 15),
                        ColDarkPercent = D(step, "colDarkPercent", 12),
                        Colors = I(step, "colors", 16),
                        LightMortar = step.TryGetProperty("lightMortar", out var lm) && lm.GetBoolean(),
                        Margin = I(step, "margin", 3),
                        Shift = step.TryGetProperty("shift", out var sh) ? sh.GetInt32() : null,
                    };
                    img = Ops.Resynth(img, p, out var info);
                    notes.Add($"組み直し：見つけた段 {info.RowsFound}、段ごとの個数 {string.Join(",", info.CellsPerRow.Distinct())}、目地の色 ({info.Mortar.r},{info.Mortar.g},{info.Mortar.b})");
                    break;
                }
                case "regrid":
                {
                    // 2026-12-08 描き込みと車と街の直し 塊A（Regrid.cs）
                    var p = new Regrid.Params
                    {
                        BrickW = I(step, "brickW"),
                        BrickH = I(step, "brickH"),
                        Columns = I(step, "columns"),
                        Rows = step.TryGetProperty("rows", out var rows2) ? rows2.GetInt32() : null,
                        Mortar = I(step, "mortar", 1),
                        RowGap = I(step, "rowGap"),
                        ColGap = I(step, "colGap", 10),
                        RowDarkPercent = D(step, "rowDarkPercent", 15),
                        ColDarkPercent = D(step, "colDarkPercent", 12),
                        LightMortar = step.TryGetProperty("lightMortar", out var lm2) && lm2.GetBoolean(),
                        SrcMortarY = step.TryGetProperty("srcMortarY", out var smy) ? smy.GetDouble() : null,
                        SrcMortarX = step.TryGetProperty("srcMortarX", out var smx) ? smx.GetDouble() : null,
                        Shift = step.TryGetProperty("shift", out var sh2) ? sh2.GetInt32() : null,
                        Sample = S(step, "sample") ?? "medoid",
                        Colors = I(step, "colors", 0),
                        FindColumns = !step.TryGetProperty("findColumns", out var fc) || fc.GetBoolean(),
                    };
                    img = Regrid.Run(img, p, out var rinfo);
                    notes.Add($"組み直し（細部を残す）：見つけた段 {rinfo.RowsFound}、段ごとの個数 {string.Join(",", rinfo.CellsPerRow.Distinct())}");
                    break;
                }
                case "cutout":
                    img = Ops.Cutout(img, I(step, "dots"), I(step, "colors", 20), Ops.KeyRule(S(step, "key") ?? "wide"), I(step, "cell"), S(step, "align") ?? "center", notes);
                    break;
                case "adjust":
                    img = Ops.Adjust(img, D(step, "sat", 1), D(step, "val", 1), step.TryGetProperty("hueTo", out var h) ? h.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null, D(step, "mix", 0));
                    break;
                case "adjustGreens":
                    img = Ops.AdjustGreens(img, D(step, "dh", 0), D(step, "sat", 1), D(step, "val", 1));
                    break;
                case "liftDarks":
                    img = Ops.LiftDarks(img, D(step, "below", 0.35), D(step, "a", 0.10), D(step, "b", 0.92));
                    break;
                case "multiply":
                    img = Ops.Multiply(img, D(step, "r", 1), D(step, "g", 1), D(step, "b", 1));
                    break;
                case "softenJoints":
                    img = Ops.SoftenVerticalJoints(img, I(step, "tile"));
                    break;
                case "quantize":
                    img = Quantize.Apply(img, I(step, "colors"));
                    break;
                case "grass":
                    img = Procedural.Grass(I(step, "size", 512), (ulong)I(step, "seed"));
                    break;
                case "shopWindow":
                    img = Facade.ShopWindow(I(step, "width"), I(step, "height"), I(step, "panes", 3), I(step, "transom", 14));
                    break;
                case "awning":
                    img = Facade.Awning(I(step, "size", 128), I(step, "stripe", 8), (ulong)I(step, "seed", 1));
                    break;
                case "flatRoof":
                    img = Facade.FlatRoof(I(step, "size", 128), I(step, "sheet", 32), (ulong)I(step, "seed", 1));
                    break;
                case "signBoard":
                    img = Facade.SignBoard(I(step, "width"), I(step, "height"), I(step, "inset", 2), (ulong)I(step, "seed", 1));
                    break;
                case "road":
                    img = Procedural.Road(I(step, "size", 512), (ulong)I(step, "seed"));
                    break;
                // 2026-12-07 Phase 2 建物と設備（Facade2.cs）
                case "signText":
                    img = Facade2.SignText(I(step, "width"), I(step, "height"), S(step, "text"), I(step, "cell", 3), I(step, "inset", 2), S(step, "palette") ?? "green", (ulong)I(step, "seed", 1));
                    break;
                case "paving":
                    img = Facade2.Paving(I(step, "size", 128), (ulong)I(step, "seed", 1));
                    break;
                case "paintBase":
                    img = Facade2.PaintBase(I(step, "size", 64), (ulong)I(step, "seed", 1));
                    break;
                case "tintGreen":
                    img = Facade2.TintGreen(img, D(step, "hue", 0), D(step, "sat", 1), D(step, "val", 1));
                    break;
                case "recolor":
                    img = Facade2.Recolor(img, D(step, "hue", 0), D(step, "sat", 1), D(step, "val", 1));
                    break;
                case "render":
                    img = Facade2.Render(I(step, "size", 128), (ulong)I(step, "seed", 1));
                    break;
                case "woodSiding":
                    img = Facade2.WoodSiding(I(step, "size", 128), I(step, "board", 8), (ulong)I(step, "seed", 1));
                    break;
                case "concrete":
                    img = Facade2.Concrete(I(step, "size", 128), I(step, "panel", 0), (ulong)I(step, "seed", 1));
                    break;
                case "modernWindow":
                    img = Facade2.ModernWindow(I(step, "width"), I(step, "height"), I(step, "panesX", 1), I(step, "panesY", 1));
                    break;
                case "awningColored":
                    img = Facade2.AwningColored(I(step, "size", 128), I(step, "stripe", 8), S(step, "palette"), (ulong)I(step, "seed", 1));
                    break;
                case "roadPaint":
                    img = Facade2.RoadPaint(I(step, "size", 128), (ulong)I(step, "seed", 1));
                    break;
                case "corrugated":
                    img = Facade2.Corrugated(I(step, "size", 128), I(step, "period", 8), (ulong)I(step, "seed", 1));
                    break;
                case "corrugatedNormal":
                    img = Facade2.CorrugatedNormal(I(step, "size", 128), I(step, "period", 8), D(step, "strength", 1.2));
                    break;
                case "factoryWindow":
                    img = Facade2.FactoryWindow(I(step, "width"), I(step, "height"), I(step, "cols", 3), I(step, "rows", 2), step.TryGetProperty("tile", out var tl) && tl.GetBoolean());
                    break;
                case "shutter":
                    img = Facade2.Shutter(I(step, "width"), I(step, "height"), (ulong)I(step, "seed", 1));
                    break;
                case "slidingDoor":
                    img = Facade2.SlidingDoor(I(step, "width"), I(step, "height"), (ulong)I(step, "seed", 1));
                    break;
                case "vendingFront":
                    img = Facade2.VendingFront(I(step, "width"), I(step, "height"), (ulong)I(step, "seed", 1));
                    break;
                case "roadSignCircle":
                    img = Facade2.RoadSignCircle(I(step, "size", 32));
                    break;
                case "roadSignTriangle":
                    img = Facade2.RoadSignTriangle(I(step, "size", 32));
                    break;
                case "busStopSign":
                    img = Facade2.BusStopSign(I(step, "size", 32));
                    break;
                case "autoDoor":
                    img = Facade2.AutoDoor(I(step, "width"), I(step, "height"));
                    break;
                case "metalSlidingDoor":
                    img = Facade2.MetalSlidingDoor(I(step, "width"), I(step, "height"), I(step, "stiles", 2), (ulong)I(step, "seed", 1));
                    break;
                case "balconyDoor":
                    img = Facade2.BalconyDoor(I(step, "width"), I(step, "height"));
                    break;
                case "roadSignSpeed":
                    img = Facade2.RoadSignSpeed(I(step, "size", 40), S(step, "text") ?? "40", I(step, "ring", 4), I(step, "cell", 2));
                    break;
                case "modernDoor":
                    img = Facade2.ModernDoor(I(step, "width", 32), I(step, "height", 64), (ulong)I(step, "seed", 1));
                    break;
                // 2026-12-08 重さの対策と作り込みの見本 塊D（Detail.cs）
                case "crop":
                    img = Detail.Crop(img, D(step, "x", 0), D(step, "y", 0), D(step, "w", 1), D(step, "h", 1));
                    break;
                case "tile":
                {
                    int nx = I(step, "nx", 2), ny = I(step, "ny", 2);
                    var t = new Img(img.W * nx, img.H * ny);
                    for (int y = 0; y < t.H; y++) for (int x = 0; x < t.W; x++) { var (r, g, b, a) = img.Get(x % img.W, y % img.H); t.Set(x, y, r, g, b, a); }
                    img = t;
                    break;
                }
                case "bleed":
                    img = Detail.Bleed(img, I(step, "times", 8));
                    break;
                case "pickPart":
                    img = Detail.PickPart(img, I(step, "index"), out var pnote); notes.Add(pnote);
                    break;
                case "dropKey":
                {
                    // 2026-12-08 描き込みと車と街の直し 塊A：細い部品（鉄の格子・腕・管）の縁に残った、マゼンタの混ざった画素を透明にする（r−g と b−g が 60 より大きい画素と、検査で背景色とみなす色＝KeyNarrow か、色相がマゼンタの範囲）
                    var o2 = img.Clone(); int dropped = 0;
                    for (int y = 0; y < o2.H; y++) for (int x = 0; x < o2.W; x++) { var (r, g, b, a) = o2.Get(x, y); if (a == 0) continue; var (hh, ss, vv) = Hsv.FromRgb(r / 255.0, g / 255.0, b / 255.0); if ((r - g > 60 && b - g > 60) || Ops.KeyNarrow(r, g, b) || (hh > 0.78 && hh < 0.92 && ss > 0.35 && vv > 0.35)) { o2.Set(x, y, 0, 0, 0, 0); dropped++; } }
                    notes.Add($"マゼンタの混ざった画素を透明に：{dropped}");
                    img = o2;
                    break;
                }
                case "tintRange":
                {
                    // 2026-12-09 描き込みと車と街の直し 塊D：色相が h0〜h1（0〜1。h0>h1 なら 0 をまたぐ）で彩度 s0 以上の画素だけ、色相を hue にし、彩度と明るさを掛ける（日よけの赤い縞を緑や紺に）
                    double h0 = D(step, "h0", 0.95), h1 = D(step, "h1", 0.06), s0 = D(step, "s0", 0.25), nh = D(step, "hue", 0), sm = D(step, "sat", 1), vm = D(step, "val", 1);
                    var o3 = img.Clone(); int n3 = 0;
                    for (int y = 0; y < o3.H; y++) for (int x = 0; x < o3.W; x++)
                    {
                        var (r, g, b, a) = o3.Get(x, y); if (a == 0) continue;
                        var (hh, ss, vv) = Hsv.FromRgb(r / 255.0, g / 255.0, b / 255.0);
                        bool inRange = h0 <= h1 ? (hh >= h0 && hh <= h1) : (hh >= h0 || hh <= h1);
                        if (!inRange || ss < s0) continue;
                        var (nr, ng, nb) = Hsv.ToRgb(nh, Math.Min(1, ss * sm), Math.Min(1, vv * vm));
                        o3.Set(x, y, (int)Math.Round(nr * 255), (int)Math.Round(ng * 255), (int)Math.Round(nb * 255), a); n3++;
                    }
                    notes.Add($"色を変えた画素：{n3}");
                    img = o3;
                    break;
                }
                case "trimKey":
                    img = Detail.TrimKey(img, I(step, "inset", 2), step.TryGetProperty("loose", out var lo) && lo.GetBoolean());
                    break;
                case "verticalShade":
                    img = Detail.VerticalShade(img, step.GetProperty("stops").EnumerateArray()
                        .Select(a => a.EnumerateArray().Select(v => v.GetDouble()).ToArray()).Select(a => (a[0], a[1])).ToArray());
                    break;
                case "carGlass":
                    img = Detail.CarGlass(I(step, "size", 64), I(step, "glassLow", 27), I(step, "glassHigh", 44), (ulong)I(step, "seed", 1));
                    break;
                case "carHub":
                    img = Detail.CarHub(I(step, "size", 16));
                    break;
                case "tireTread":
                    img = Detail.TireTread(I(step, "width", 8), I(step, "height", 64), (ulong)I(step, "seed", 1));
                    break;
                case "carPart":
                    img = Detail.CarPart(S(step, "kind"), I(step, "width"), I(step, "height"));
                    break;
                case "lampGlass":
                    img = Detail.LampGlass(I(step, "width", 12), I(step, "height", 16));
                    break;
                default:
                    throw new InvalidDataException($"{Name}：知らない処理 \"{op}\"");
            }
        }
        return img;
    }

    static int I(JsonElement e, string n) => e.GetProperty(n).GetInt32();
    static int I(JsonElement e, string n, int def) => e.TryGetProperty(n, out var v) ? v.GetInt32() : def;
    static double D(JsonElement e, string n, double def) => e.TryGetProperty(n, out var v) ? v.GetDouble() : def;
    static string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) ? v.GetString() : null;
}
