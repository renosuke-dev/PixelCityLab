using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Air;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊D（指示「車の描き込みと板の計算の標準入れと地面」）：地面 H3b を、標準へ入れる候補に仕上げる（試験用のシーン AirGround_Town だけ。標準には入れない）。
    /// 前回の H3（H1＋H2）から、足す物を見直した。種類ごとの子（10）に分け、子の表示を切り替えれば、種類ごとに入り・切りできる（ヒエラルキーで子を消す）。
    /// 5 キー：今 → G1 → G2 → G3 → H1 → H2 → H3 → H3b。
    /// - 道路の標示：止まれ・矢印・速度の数字・自転車の印（前回の絵）に、横断歩道の手前のひし形と、バス停の「バス」の文字を足した。
    /// - 点字の敷石：横断歩道の手前（前回）に、バス停の歩道と、歩道の曲がり角を足した。
    /// - 色の違う舗装の帯：バス停の赤、交差点の手前の緑（前回のまま）。
    /// - 白線のかすれ：前回の 22% → 12%（控えめ）。
    /// - マンホール・排水のふた：前回の差を広げた絵。排水の溝（縁石ぎわの、格子のふたの帯。Codex の原案）を足した。
    /// - 補修の跡・ひび・しみ・欠け・土：数を半分ほどに減らし（G1 の数）、ひびと土は、明るさの差をさらに広げた。
    /// - 落ち葉の吹きだまり・すき間の草：木の下と、縁石ぎわ・塀ぎわ（樹木から 3マス以内）に寄せる。すき間の草（立てた板。前回の G2 の物）を戻した。
    /// - 車道の絵の変化：前回の H2（古い・新しいアスファルトの区画）。
    /// - 歩道の絵の変化（新しく作った）：歩道の帯に沿って、地面と同じ貼り方（道に沿った長さと、縁石からの距離）の板を重ねる。
    ///   レンガの色むらの強い区画・欠けと差し替えのある区画（今の歩道の絵から計算で作った。目地の位置は今の絵とそろう。区画の端はレンガの目地で終わる）、
    ///   平板の区画・杉綾に敷いた区画（Codex の原案。端はまっすぐ）。
    /// - 芝の絵の変化：前回の H2（伸びた芝・刈った芝）に、土の出た芝（Codex の原案）を足した。立っている草は、まだ生やさない（次の指示）。
    /// </summary>
    public static class AirGroundH3b
    {
        const float Dot = 1f / 128f;
        const string TexDir = PixelAssetUtil.TextureFolder + "/Air";
        const string ModelDir = PixelAssetUtil.ModelFolder + "/AirGround";
        const int Seed = 20261212;
        public const string RootName = "地面の足し物 H3b";
        public const string CheckPath = "Assets/PixelCity/Settings/AirGround_GroundCheckH3b.csv";
        public static readonly string[] Types = { "道路の標示", "点字の敷石", "色の違う舗装の帯", "白線のかすれ", "マンホール・排水のふた・排水の溝", "補修の跡・ひび", "落ち葉の吹きだまり・すき間の草", "車道の絵の変化", "歩道の絵の変化", "芝の絵の変化" };
        const float WalkY = 0.002f, RoadY = -0.03125f;

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/地面の足し物の候補 H3b を作る（2026-12-10 塊D。種類ごとの子）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        // ================= 絵 =================
        static Color32[] Load(string path, out int w, out int h) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(path)); w = t.width; h = t.height; var p = t.GetPixels32(); Object.DestroyImmediate(t); return p; } // 左下から
        static float L(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        static Color32 C(float r, float g, float b, byte a = 255) => new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(g, 0, 255), (byte)Mathf.Clamp(b, 0, 255), a);
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) / (float)uint.MaxValue; } }

        /// <summary>絵の明るさの差を広げる（AirGroundH.Boost と同じ式。名前の後ろは _h3b）。</summary>
        static void Boost(string tex, float mul, float contrast, float sat)
        {
            var p = Load($"{TexDir}/{tex}.png", out int w, out int h);
            float mean = 0; int n = 0; foreach (var c in p) if (c.a > 128) { mean += L(c); n++; } mean /= Mathf.Max(1, n);
            for (int i = 0; i < p.Length; i++)
            {
                var c = p[i]; if (c.a < 128) { p[i] = new Color32(0, 0, 0, 0); continue; }
                float l = L(c), nl = (mean + (l - mean) * contrast) * mul, k = nl / Mathf.Max(1f, l);
                float r = c.r * k, g = c.g * k, b = c.b * k, gray = (r + g + b) / 3f;
                p[i] = C(gray + (r - gray) * sat, gray + (g - gray) * sat, gray + (b - gray) * sat);
            }
            AirGroundH.Save(tex + "_h3b", p, w, h);
        }

        /// <summary>横断歩道の手前のひし形（白い線の輪郭。幅 w、長さ h、線の太さ t）。</summary>
        static bool[] Diamond(int w, int h, int t)
        {
            var m = new bool[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs(x + 0.5f - w * 0.5f) / (w * 0.5f), v = Mathf.Abs(y + 0.5f - h * 0.5f) / (h * 0.5f);
                    float d = u + v; // 1 で輪郭
                    float tn = t / (w * 0.5f); // 横の太さ（正規化）
                    m[y * w + x] = d <= 1f && d >= 1f - tn * 1.4f;
                }
            return m;
        }

        /// <summary>目地らしさ（赤みの少なさ。レンガは赤く、目地は明るい灰色）。</summary>
        static float Warm(Color32 c) => c.r - (c.g + c.b) * 0.5f;

        /// <summary>
        /// 今の歩道の絵（標準の街の地面が使う M_C3_Sidewalk の sidewalk_c3。2026-12-10：地面のメッシュの元の M_Sidewalk ではない）の、
        /// 目地の行のずれ（rowPhase）と、段ごとの縦の目地の位置（ドット）。目地は、赤みがいちばん少ない行と列。
        /// </summary>
        static int[] RowOffsets(Color32[] p, int w, int h, int rowH, int brickW, out int rowPhase)
        {
            rowPhase = 0; float bw = float.MaxValue;
            for (int ph = 0; ph < rowH; ph++) { float sum = 0; int n = 0; for (int y = ph; y < h; y += rowH) for (int x = 0; x < w; x++) { sum += Warm(p[y * w + x]); n++; } if (sum / n < bw) { bw = sum / n; rowPhase = ph; } }
            int rows = h / rowH; var offs = new int[rows];
            for (int r = 0; r < rows; r++)
            {
                int best = 0; float bl = float.MaxValue;
                for (int x = 0; x < brickW; x++)
                {
                    float sum = 0; int n = 0;
                    for (int k = 0; k < w / brickW; k++) for (int yy = 2; yy < rowH - 1; yy++) { int y = (rowPhase + r * rowH + yy) % h; sum += Warm(p[y * w + x + k * brickW]); n++; }
                    if (sum / n < bl) { bl = sum / n; best = x; }
                }
                offs[r] = best;
            }
            return offs;
        }

        /// <summary>歩道の種類違い（今の絵から計算）：old＝レンガごとの色むらを強く、chip＝欠け・差し替え・ひび。目地の位置は今の絵と同じ。</summary>
        static void SidewalkVariants(out int[] offs, out int rowH, out int brickW, out int texW, out int rowPhase)
        {
            var p = Load($"{PixelAssetUtil.TextureFolder}/Corner3/sidewalk_c3.png", out int w, out int h); texW = w;
            rowH = 8; brickW = 16; offs = RowOffsets(p, w, h, rowH, brickW, out rowPhase); var of = offs; int ph = rowPhase, RH = rowH, BW = brickW;
            int Row(int y) => ((y - ph) % h + h) % h / RH;
            int BrickId(int x, int y, out int bx0) { int r = Row(y); int o = of[r]; int xx = ((x - o) % BW + BW) % BW; bx0 = x - xx; return r * 1000 + ((x - o + 4 * BW) / BW); }
            bool Joint(int x, int y) { int yy = ((y - ph) % h + h) % h; return yy % RH == 0 || ((x - of[yy / RH]) % BW + BW) % BW == 0; }
            var old = new Color32[p.Length]; var chip = new Color32[p.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; var c = p[i]; int id = BrickId(x, y, out int bx0); float hsh = Hash(id, 7, Seed), hs2 = Hash(id, 11, Seed);
                    if (Joint(x, y)) { old[i] = C(c.r * 0.8f, c.g * 0.78f, c.b * 0.74f); chip[i] = c; continue; } // 目地に土
                    // old：明るさ 0.80〜1.06、黄みか灰みに寄せる
                    float k = 0.80f + hsh * 0.26f; float yel = hs2 < 0.3f ? 1.06f : 1f, gray = hs2 > 0.8f ? 0.35f : 0f;
                    float r = c.r * k * yel, g = c.g * k * (yel > 1f ? 1.08f : 1f), b = c.b * k; float l = (r + g + b) / 3f;
                    old[i] = C(Mathf.Lerp(r, l, gray), Mathf.Lerp(g, l, gray), Mathf.Lerp(b, l, gray));
                    // chip：14% のレンガの角が欠ける（灰茶色）、8% が新しいレンガ（明るく鮮やか）、6% にひび
                    var o2 = c; int lx = x - bx0, ly = ((y - ph) % h + h) % h % RH;
                    if (hsh < 0.14f) { int cx = hs2 < 0.5f ? 1 : BW - 2, cy = hs2 < 0.25f || hs2 > 0.75f ? 1 : RH - 2; float d = Mathf.Abs(lx - cx) + Mathf.Abs(ly - cy); if (d < 2.5f + Hash(x, y, 3) * 1.5f) o2 = C(122 + hs2 * 20, 104 + hs2 * 16, 90 + hs2 * 12); }
                    else if (hsh < 0.22f) o2 = C(c.r * 1.12f + 6, c.g * 1.02f, c.b * 0.95f);
                    else if (hsh < 0.28f && Mathf.Abs(lx - (3 + ly * 1.2f + hs2 * 4f)) < 0.6f) o2 = C(c.r * 0.55f, c.g * 0.55f, c.b * 0.6f);
                    chip[i] = o2;
                }
            AirGroundH.Save("sw_old_h3b", old, w, h, true); AirGroundH.Save("sw_chip_h3b", chip, w, h, true);
        }

        public static string MakeTextures(out int[] offs, out int rowH, out int brickW, out int texW, out int rowPhase)
        {
            var log = new List<string>();
            foreach (var t in new[] { "ground_manhole_air", "ground_grate_air" }) Boost(t, 1.5f, 1.6f, 1f);
            foreach (var t in new[] { "ground_patch_air", "ground_stain_air", "ground_chip_air" }) Boost(t, 0.72f, 1.6f, 1f);
            foreach (var t in new[] { "ground_crack_air", "ground_dirt_air" }) Boost(t, 0.55f, 2.2f, 1.1f); // ★前回 L2 に写らなかった 2種は、差をさらに広げる
            foreach (var t in new[] { "ground_leaves_air", "ground_leafpile_air", "ground_weed_air", "ground_weed2_air" }) Boost(t, 1.05f, 1.35f, 1.35f);
            var bus = AirGroundH.MaskFromPng($"{TexDir}/mark_bus_glyph.png", out int bw, out int bh); AirGroundH.Save("mark_bus_h3b", AirGroundH.Paint(bus, bw, bh, 7, 0.15f), bw, bh);
            AirGroundH.Save("mark_diamond_h3b", AirGroundH.Paint(Diamond(40, 120, 4), 40, 120, 8, 0.15f), 40, 120);
            SidewalkVariants(out offs, out rowH, out brickW, out texW, out rowPhase);
            foreach (var t in new[] { "gv_walk_slab", "gv_walk_herring", "gd_gutter" }) { string path = $"{TexDir}/{t}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(path); if (ti != null && ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); } }
            for (int k = 0; k < 2; k++) AirGroundH.PatchTex("gv_grass_bare", k);
            AssetDatabase.SaveAssets();
            log.Add("絵：差を広げた足し物 13、バスの文字、ひし形、歩道の種類違い 2（計算）、土の出た芝の区画 2");
            return string.Join("、", log);
        }

        // ================= 置く =================
        sealed class Strip { public string tex; public Vector3[] q; public Vector2[] uv; }

        public static string Build()
        {
            var log = new List<string> { MakeTextures(out var offs, out int rowH, out int brickW, out int texW, out int rowPhase) };
            var active = EditorSceneManager.GetActiveScene(); if (active.isDirty) EditorSceneManager.SaveScene(active);
            var scene = EditorSceneManager.OpenScene(AirGroundBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == AirGroundBuilder.Root); var sw = root.GetComponent<AirSwitcher>();
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) if (t.name == RootName) Object.DestroyImmediate(t.gameObject);
            var hide = root.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.gameObject).ToList(); foreach (var g in hide) g.SetActive(false);
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var roads = new List<(Vector2[] pts, float halfLane, bool main)>();
            for (int k = 0; k < B2.L.roads.Count; k++) roads.Add((B2.polys[k].p.ToArray(), B2.L.roads[k].HalfLane, B2.L.roads[k].kind == ShapeRoadKind.Main));
            var allPts = roads.SelectMany(r => r.pts).ToList();
            var area = Rect.MinMaxRect(allPts.Min(p => p.x) - 8f, allPts.Min(p => p.y) - 8f, allPts.Max(p => p.x) + 8f, allPts.Max(p => p.y) + 8f);
            var map = AirGroundDecor.Classify(area, out _);
            var poles = AirGroundBuilder.PlacedPositions("Lamp", "Sign", "Signal", "Fence", "Hydrant", "Post", "Bollard");
            var fences = AirGroundBuilder.PlacedPositions("Fence");
            var trees = AirGroundBuilder.PlacedPositions("Tree", "Conifer", "Blossom", "Maple", "Oak");
            var g3 = AirGroundDecor.Place(map, AirGroundBuilder.GroundSeed, roads, poles, trees, out _);
            foreach (var g in hide) g.SetActive(true);

            var items = Types.ToDictionary(t => t, t => new List<AirGroundH.It>());
            var upright = new List<(AirGroundDecor.Item it, string tex)>();
            var strips = Types.ToDictionary(t => t, t => new List<Strip>());
            var occ = new List<(Vector2 p, float r)>(); var cnt = new Dictionary<string, int>(); var rng = new System.Random(Seed);
            void Count(string n) { cnt.TryGetValue(n, out int c); cnt[n] = c + 1; }
            bool Free(Vector2 p, float r) { foreach (var o in occ) if ((o.p - p).sqrMagnitude < (o.r + r) * (o.r + r)) return false; return true; }
            bool On(Vector2 p, Vector2 ax, Vector2 az, float hw, float hh, AirGroundDecor.Cls[] ok, out float y, float paintGap = 0.3f)
            {
                y = float.MinValue; float yMin = float.MaxValue;
                foreach (var q in new[] { p, p + ax * hw + az * hh, p - ax * hw + az * hh, p + ax * hw - az * hh, p - ax * hw - az * hh })
                { var c = map.At(q.x, q.y); if (Array.IndexOf(ok, c) < 0) return false; y = Mathf.Max(y, map.Y(q.x, q.y)); yMin = Mathf.Min(yMin, map.Y(q.x, q.y)); }
                if (y - yMin > 0.006f) return false; // ★縁石の段をまたがない（寝かせた板が、低い側で浮く）
                return paintGap <= 0f || !map.Near(p.x, p.y, Mathf.Max(hw, hh) + paintGap, AirGroundDecor.Cls.Paint);
            }
            bool Put(string type, AirGroundH.K k, Vector2 p, Vector2 dir, string label, AirGroundDecor.Cls[] ok, float paintGap = 0.3f, Vector2? size = null, bool force = false)
            {
                var az = dir.normalized; var ax = new Vector2(az.y, -az.x);
                var sz = size ?? new Vector2(k.w * Dot, k.h * Dot);
                if (!force && !Free(p, Mathf.Max(sz.x, sz.y) * 0.5f)) return false;
                if (!On(p, ax, az, sz.x * 0.5f, sz.y * 0.5f, ok, out float y, paintGap)) return false;
                items[type].Add(new AirGroundH.It { k = k, p = p, ang = Mathf.Atan2(ax.y, ax.x), y = y, size = sz, label = label }); if (!force) occ.Add((p, Mathf.Max(sz.x, sz.y) * 0.5f)); Count(label);
                return true;
            }
            var road = new[] { AirGroundDecor.Cls.Road }; var walk = new[] { AirGroundDecor.Cls.Sidewalk, AirGroundDecor.Cls.Paving };
            AirGroundH.K Kd(string tex, int w, int h, float lift) => AirGroundH.Kd(tex, w, h, lift);
            // ---- 前回の足し物（G の置き方）：補修の跡など（数を減らす：G1 の数）、マンホール・排水のふた（G2 の数）、落ち葉、すき間の草 ----
            foreach (var it in g3)
            {
                var k0 = AirGroundDecor.Kinds[it.kind];
                if (k0.upright) { if (it.rank < 0.6f) { upright.Add((it, k0.tex + "_h3b")); Count("すき間の草"); } continue; }
                string type; float cut;
                switch (k0.name)
                {
                    case "manhole": case "grate": type = Types[4]; cut = 0.6f; break;
                    case "patch": case "crack": case "stain": case "chip": case "dirt": type = Types[5]; cut = 0.33f; break;
                    case "leaves": case "leafpile": type = Types[6]; cut = 0.6f; break;
                    default: continue; // 花は入れない
                }
                if (it.rank >= cut) continue;
                var k = Kd(k0.tex + "_h3b", k0.w, k0.h, k0.lift); items[type].Add(new AirGroundH.It { k = k, p = it.p, ang = it.angle, y = it.y, label = k0.name }); occ.Add((it.p, Mathf.Max(k.w, k.h) * Dot * 0.5f)); Count(k0.name);
            }
            var stop = Kd("mark_stop_h", 34, 126, 0.0045f); var k30 = Kd("mark_30_h", 34, 46, 0.0045f); var arrow = Kd("mark_arrow_h", 24, 80, 0.0045f); var bike = Kd("mark_bike_h", 28, 64, 0.0045f);
            var busK = Kd("mark_bus_h3b", 34, 84, 0.0046f); var dia = Kd("mark_diamond_h3b", 40, 120, 0.0045f);
            var red = new AirGroundH.K { tex = "ground_band_red_h", band = true, lift = 0.0032f }; var green = new AirGroundH.K { tex = "ground_band_green_h", band = true, lift = 0.0032f };
            var tactile = Kd("ground_tactile_h", 30, 20, 0.004f); var wear = Kd("mark_wear_h", 24, 24, 0.006f); var leafpile = Kd("ground_leafpile_air_h3b", 48, 36, 0.006f);
            // ---- 道路の標示・帯 ----
            for (int rk = 0; rk < roads.Count; rk++)
            {
                var (pts, half, main) = roads[rk]; var poly = new ShapePoly(pts.ToList()); if (poly.Length < 6f) continue;
                foreach (bool atEnd in new[] { false, true })
                {
                    var d = atEnd ? poly.Dir(poly.Length) : -poly.Dir(0f);
                    Vector2 Lane(float back, float off) { float s = atEnd ? poly.Length - back : back; var dd = atEnd ? poly.Dir(s) : -poly.Dir(s); return poly.At(s) + ShapePoly.Left(dd) * off; }
                    float lane = half * 0.5f;
                    var endP = atEnd ? poly.At(poly.Length) : poly.At(0f);
                    bool crossing = map.Near(Lane(1.6f, lane).x, Lane(1.6f, lane).y, 1.2f, AirGroundDecor.Cls.Paint);
                    if (main)
                    {
                        foreach (float back in new[] { 3.0f, 3.5f, 4.0f }) if (Put(Types[0], arrow, Lane(back, lane), d, "矢印", road)) break;
                        foreach (float back in new[] { 1.8f, 2.2f }) if (Put(Types[2], green, Lane(back, lane), d, "緑の帯（交差点の手前）", road, 0.25f, new Vector2(half * 0.9f, 0.5f))) break;
                        if (crossing) foreach (float back in new[] { 6.0f, 6.6f, 7.2f }) if (Put(Types[0], dia, Lane(back, lane), d, "ひし形（横断歩道の手前）", road)) break;
                    }
                    else foreach (float back in new[] { 2.4f, 2.8f, 3.2f }) if (Put(Types[0], stop, Lane(back, lane), d, "止まれ", road)) break;
                }
                if (main)
                {
                    foreach (float sg in new[] { 1f, -1f }) { float s = poly.Length * (sg > 0 ? 0.45f : 0.55f); var dd = poly.Dir(s) * sg; Put(Types[0], k30, poly.At(s) + ShapePoly.Left(dd) * half * 0.5f, dd, "速度の数字", road); }
                    for (float s = 5f; s < poly.Length - 5f; s += 12f) foreach (float sg in new[] { 1f, -1f }) { var dd = poly.Dir(s) * sg; Put(Types[0], bike, poly.At(s) + ShapePoly.Left(dd) * (half - 0.16f), dd, "自転車の印", road, 0.2f); }
                }
            }
            // バス停：赤い帯と「バス」の文字（帯の上）、歩道の点字の敷石
            var spec = TownSpec.Parse(File.ReadAllText(TownShapeLifeExport.SpecPathT2c));
            var tact = new List<Vector2>();
            foreach (var (name, pos, outward, _) in spec.BusStops)
            {
                var bp = new Vector2((float)pos.X, (float)pos.Z); int bk = -1; float bs = 0, bd = 1e9f;
                for (int k = 0; k < roads.Count; k++) { var poly = new ShapePoly(roads[k].pts.ToList()); for (float s = 0; s <= poly.Length; s += 0.25f) { float dd = (poly.At(s) - bp).magnitude; if (dd < bd) { bd = dd; bk = k; bs = s; } } }
                if (bk < 0) continue; var pl = new ShapePoly(roads[bk].pts.ToList()); var dir = pl.Dir(bs); var left = ShapePoly.Left(dir); float sideSign = Vector2.Dot(bp - pl.At(bs), left) > 0 ? 1f : -1f;
                var travel = sideSign > 0 ? dir : -dir; // 左側通行：縁石の側の車線の進む向き
                var lanePt = pl.At(bs) + left * sideSign * roads[bk].halfLane * 0.5f;
                // ★前回の H1 では、帯の範囲に排水のふたなどがあり、重なりの確かめで 4か所とも外れていた（0）。帯は塗装なので、重なりを確かめずに置く（ふたは帯より上に描く）
                if (!Put(Types[2], red, lanePt, dir, "赤い帯（バス停）", road, 0.15f, new Vector2(roads[bk].halfLane * 0.85f, 1.6f), true)) Count("赤い帯（バス停）：置けない");
                Put(Types[0], busK, lanePt, travel, "バスの文字", road, 0.15f, null, true);
                // 歩道：バス停の位置（縁石から 0.2 マス）
                var q = pl.At(bs) + left * sideSign * (roads[bk].halfLane + TownLayoutBase.Curb + 0.2f);
                if (Put(Types[1], tactile, q, dir, "点字の敷石（バス停）", walk, 0f)) tact.Add(q);
            }
            // 点字の敷石：横断歩道の端（前回と同じ）、白線のかすれ（12%）
            for (int j = 2; j + 2 < map.nz; j++)
                for (int i = 2; i + 2 < map.nx; i++)
                {
                    int idx = j * map.nx + i; if (map.blocked[idx] || map.c[idx] != AirGroundDecor.Cls.Paint) continue;
                    var p = new Vector2(map.x0 + (i + 0.5f) * AirGroundDecor.Step, map.z0 + (j + 0.5f) * AirGroundDecor.Step);
                    if (rng.NextDouble() < 0.12) Put(Types[3], wear, p + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.1f, new Vector2(1, 0), "白線のかすれ", new[] { AirGroundDecor.Cls.Paint, AirGroundDecor.Cls.Road }, 0f, null, true);
                    foreach (var dv in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
                    {
                        var c1 = map.At(p.x + dv.x * 0.25f, p.y + dv.y * 0.25f); var c2 = map.At(p.x + dv.x * 0.5f, p.y + dv.y * 0.5f); var c3 = map.At(p.x + dv.x * 0.75f, p.y + dv.y * 0.75f);
                        if ((c1 == AirGroundDecor.Cls.Curb || c2 == AirGroundDecor.Cls.Curb) && (c3 == AirGroundDecor.Cls.Sidewalk || c3 == AirGroundDecor.Cls.Paving))
                        {
                            var q = p + dv * 0.82f; if (tact.Any(t => (t - q).sqrMagnitude < 1.0f)) continue;
                            if (Put(Types[1], tactile, q, dv, "点字の敷石（横断歩道の手前）", walk, 0f)) tact.Add(q);
                        }
                    }
                }
            // 点字の敷石：歩道の曲がり角（交差点の輪の手前の、まっすぐな歩道の端）
            for (int k = 0; k < B2.L.roads.Count; k++)
            {
                var r = B2.L.roads[k]; var poly = B2.polys[k];
                foreach (bool atA in new[] { true, false })
                    foreach (bool left in new[] { true, false })
                    {
                        if (!(left ? r.walkL : r.walkR)) continue;
                        float s = atA ? B2.cut0[k] + 0.2f : B2.cut1[k] - 0.2f; if (s <= 0.1f || s >= poly.Length - 0.1f) continue;
                        float off = (left ? 1f : -1f) * (r.HalfLane + TownLayoutBase.Curb + (r.Side(left) - TownLayoutBase.Curb) * 0.5f);
                        var q = poly.At(s) + ShapePoly.Left(poly.Dir(s)) * off; if (tact.Any(t => (t - q).sqrMagnitude < 1.0f)) continue;
                        if (Put(Types[1], tactile, q, poly.Dir(s), "点字の敷石（歩道の曲がり角）", walk, 0f)) tact.Add(q);
                    }
            }
            // 落ち葉の吹きだまり：木の下（樹木から 1.5マス以内）、縁石ぎわ・塀ぎわ（樹木から 3マス以内）
            foreach (var t in trees)
                for (int n = 0; n < 3; n++)
                {
                    var q = t + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * (n == 0 ? 2f : 5f);
                    bool edge = map.Near(q.x, q.y, 0.3f, AirGroundDecor.Cls.Curb) || fences.Any(f => (f - q).sqrMagnitude < 0.6f * 0.6f) || map.Near(q.x, q.y, 0.3f, AirGroundDecor.Cls.Other);
                    if (n > 0 && !edge) continue;
                    Put(Types[6], leafpile, q, new Vector2(1, 0), "落ち葉の吹きだまり", new[] { AirGroundDecor.Cls.Sidewalk, AirGroundDecor.Cls.Paving, AirGroundDecor.Cls.Road, AirGroundDecor.Cls.Lawn });
                }
            // ---- 帯（道に沿って貼る板）：排水の溝、歩道の種類違い ----
            for (int k = 0; k < B2.L.roads.Count; k++)
            {
                var r = B2.L.roads[k]; var poly = B2.polys[k]; float h = r.HalfLane; float s0 = B2.cut0[k] + 0.4f, s1 = B2.cut1[k] - 0.4f; if (s1 - s0 < 1.5f) continue;
                foreach (bool left in new[] { true, false })
                {
                    float sg = left ? 1f : -1f;
                    Vector3 P(float s, float off, float y) { var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)); return new Vector3(c.x + n.x * off, y, c.y + n.y * off); }
                    // 排水の溝：縁石ぎわの車道（幅 16 ドット）。長さ 1〜2 マス、5〜8 マスおき。塗装の近くは除く
                    for (float s = s0 + (float)rng.NextDouble() * 3f; s < s1 - 1f; s += 5f + (float)rng.NextDouble() * 3f)
                    {
                        float len = 1f + (float)rng.Next(2) * 0.5f + (float)rng.NextDouble() * 0.5f; float e = Mathf.Min(s1, s + len);
                        var mid = poly.At((s + e) * 0.5f) + ShapePoly.Left(poly.Dir((s + e) * 0.5f)) * sg * (h - 0.06f);
                        if (map.Near(mid.x, mid.y, 0.5f, AirGroundDecor.Cls.Paint)) continue;
                        AddStrip(strips[Types[4]], "gd_gutter", poly, s, e, sg * (h - 0.125f), sg * h, RoadY + 0.0028f, 0.125f, 1f, 1f);
                        Count("排水の溝");
                    }
                    // 歩道の種類違い
                    if (!(left ? r.walkL : r.walkR)) continue;
                    float wv = r.Side(left) - TownLayoutBase.Curb, o1 = h + TownLayoutBase.Curb;
                    float walkDpu = texW * PixelAssetUtil.UvScaleFor(AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Sidewalk.mat")).x;
                    for (float s = s0 + (float)rng.NextDouble() * 2f; s < s1 - 1f;)
                    {
                        double kind = rng.NextDouble(); float len = 1.5f + (float)rng.NextDouble() * 2.5f; float e = Mathf.Min(s1, s + len);
                        if (kind < 0.40) AddBrickPatch(strips[Types[8]], "sw_old_h3b", poly, s, e, sg, o1, wv, offs, rowH, brickW, texW, rowPhase, rng);
                        else if (kind < 0.65) AddBrickPatch(strips[Types[8]], "sw_chip_h3b", poly, s, e, sg, o1, wv, offs, rowH, brickW, texW, rowPhase, rng);
                        else if (kind < 0.75) AddStrip(strips[Types[8]], "gv_walk_slab", poly, s, Mathf.Min(s1, s + 1.5f), sg * o1, sg * (o1 + wv), WalkY + 0.0022f, 1f, 2f * walkDpu / 128f, 2f * walkDpu / 128f); // ★レンガ1個（32 ドット）が、今の歩道のレンガ1個と同じ長さになる倍率
                        else if (kind < 0.83) AddStrip(strips[Types[8]], "gv_walk_herring", poly, s, Mathf.Min(s1, s + 1.5f), sg * o1, sg * (o1 + wv), WalkY + 0.0022f, 1f, 2f * walkDpu / 128f, 2f * walkDpu / 128f);
                        else { s += 2f; continue; }
                        Count(kind < 0.40 ? "歩道：色むらの区画" : kind < 0.65 ? "歩道：欠けと差し替えの区画" : kind < 0.75 ? "歩道：平板の区画" : "歩道：杉綾の区画");
                        s = e + 2f + (float)rng.NextDouble() * 4f;
                    }
                }
            }
            log.Add(WriteCheck(map, items));
            // ---- 車道・芝の区画（前回の H2 と同じ置き方。芝に土の出た芝を足す）----
            var roadPatches = new List<(string tex, Vector2 c0, int cls)>(); var lawnPatches = new List<(string tex, Vector2 c0, int cls)>(); var prng = new System.Random(Seed + 1);
            for (float x = area.xMin; x < area.xMax; x += 4f)
                for (float z = area.yMin; z < area.yMax; z += 4f)
                {
                    int nr = 0, nl = 0, nt = 0;
                    for (float a = 0.125f; a < 4f; a += 0.25f) for (float b = 0.125f; b < 4f; b += 0.25f) { var c = map.At(x + a, z + b); nt++; if (c == AirGroundDecor.Cls.Road) nr++; else if (c == AirGroundDecor.Cls.Lawn) nl++; }
                    double rr = prng.NextDouble(); int kk = prng.Next(2); double v = prng.NextDouble();
                    if (nr > nt * 0.25f && rr < 0.5) roadPatches.Add((v < 0.7 ? $"gv_road_old_patch{kk}" : $"gv_road_new_patch{kk}", new Vector2(x, z), (int)AirGroundDecor.Cls.Road));
                    else if (nl > nt * 0.5f && rr < 0.5) lawnPatches.Add((v < 0.36 ? $"gv_grass_long_patch{kk}" : v < 0.72 ? $"gv_grass_mown_patch{kk}" : $"gv_grass_bare_patch{kk}", new Vector2(x, z), (int)AirGroundDecor.Cls.Lawn));
                }
            // ---- メッシュ ----
            if (!AssetDatabase.IsValidFolder(ModelDir)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "AirGround");
            foreach (var g in AssetDatabase.FindAssets("AirGround_H3b t:Mesh", new[] { ModelDir })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            var top = new GameObject(RootName); top.transform.SetParent(root.transform, false);
            int meshes = 0;
            for (int ti = 0; ti < Types.Length; ti++)
            {
                var t = Types[ti]; var par = new GameObject(t); par.transform.SetParent(top.transform, false);
                if (items[t].Count > 0) foreach (var (mesh, mats, name) in AirGroundH.BuildDecals(items[t], $"H3b_{ti}")) { AirGroundH.Attach(par, mesh, mats, name); meshes++; }
                if (strips[t].Count > 0) foreach (var (mesh, mats, name) in BuildStrips(strips[t], $"H3b_{ti}s")) { AirGroundH.Attach(par, mesh, mats, name); meshes++; }
                if (ti == 6 && upright.Count > 0) foreach (var (mesh, mats, name) in BuildUpright(upright, $"H3b_{ti}u")) { AirGroundH.Attach(par, mesh, mats, name); meshes++; }
                if (ti == 7) foreach (var (mesh, mats, name) in AirGroundH.BuildPatches(roadPatches, map, $"H3b_{ti}p")) { AirGroundH.Attach(par, mesh, mats, name); meshes++; }
                if (ti == 9) foreach (var (mesh, mats, name) in AirGroundH.BuildPatches(lawnPatches, map, $"H3b_{ti}p")) { AirGroundH.Attach(par, mesh, mats, name); meshes++; }
            }
            top.SetActive(false);
            var levels = sw.ground.Where(g => g != null && g.name != RootName).ToList(); levels.Add(top); sw.ground = levels.ToArray(); sw.SetGround(sw.groundLevel);
            EditorUtility.SetDirty(sw); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.Add($"H3b：{string.Join("、", cnt.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value}"))}、車道の区画 {roadPatches.Count}、芝の区画 {lawnPatches.Count}（土の出た芝 {lawnPatches.Count(p => p.tex.Contains("bare"))}）、メッシュ {meshes}");
            log.Add($"5 キー：今 → G1 → G2 → G3 → H1 → H2 → H3 → H3b（地面の段 {sw.ground.Length}）");
            return "地面 H3b：" + string.Join("／", log);
        }

        /// <summary>道に沿った帯の板（u＝道に沿った長さ×uScale、v＝横の距離の割合×vScale）。s0〜s1 を 0.25 マスごとに分ける。</summary>
        static void AddStrip(List<Strip> list, string tex, ShapePoly poly, float s0, float s1, float offA, float offB, float y, float width, float uScale, float vScale)
        {
            for (float s = s0; s < s1 - 1e-3f; s += 0.25f)
            {
                float e = Mathf.Min(s1, s + 0.25f);
                Vector3 P(float ss, float off) { var c = poly.At(ss); var n = ShapePoly.Left(poly.Dir(ss)); return new Vector3(c.x + n.x * off, y, c.y + n.y * off); }
                list.Add(new Strip { tex = tex, q = new[] { P(s, offA), P(e, offA), P(e, offB), P(s, offB) }, uv = new[] { new Vector2(s * uScale, 0f), new Vector2(e * uScale, 0f), new Vector2(e * uScale, vScale * (Mathf.Abs(offB - offA) / Mathf.Max(1e-4f, width))), new Vector2(s * uScale, vScale * (Mathf.Abs(offB - offA) / Mathf.Max(1e-4f, width))) } });
            }
        }

        /// <summary>
        /// 歩道のレンガの区画：今の歩道と同じ貼り方（u・v＝道に沿った長さ・縁石からの距離に、今の歩道の絵の倍率（PixelDensity の設定）を掛ける）。
        /// 段（8 ドット）ごとに、始めと終わりを、その段のレンガの目地にそろえ、1〜2 個ずつずらす（端がレンガの形でぎざぎざになる）。
        /// 段の境目は、縁石の側の端（v＝0）から、目地の行のずれ（rowPhase）だけずれている。
        /// </summary>
        static void AddBrickPatch(List<Strip> list, string tex, ShapePoly poly, float s0, float s1, float sg, float o1, float wv, int[] offs, int rowH, int brickW, int texW, int rowPhase, System.Random rng)
        {
            // 地面のメッシュは、作ったときの M_Sidewalk の倍率で UV を持つ（今は M_C3_Sidewalk の絵で描く）。同じ倍率を使う
            var sc = PixelAssetUtil.UvScaleFor(AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Sidewalk.mat")); float dpu = texW * sc.x;
            float rowW = rowH / dpu, brickL = brickW / dpu;
            for (int r = -1; (rowPhase + r * rowH) / dpu < wv; r++)
            {
                float vb0 = (rowPhase + r * rowH) / dpu; if (vb0 + rowW <= 0f) continue;
                float v0 = Mathf.Max(0f, vb0), v1 = Mathf.Min(wv, vb0 + rowW);
                int tr = ((r % offs.Length) + offs.Length) % offs.Length; float o = offs[tr] / dpu;
                float Snap(float s) => o + Mathf.Round((s - o) / brickL) * brickL;
                float a = Snap(s0) + brickL * rng.Next(-1, 2), b = Snap(s1) + brickL * rng.Next(-1, 2);
                if (b - a < brickL) continue;
                Vector3 P(float ss, float vv) { var c = poly.At(ss); var n = ShapePoly.Left(poly.Dir(ss)); float off = sg * (o1 + vv); return new Vector3(c.x + n.x * off, WalkY + 0.0022f, c.y + n.y * off); }
                for (float s = a; s < b - 1e-3f; s += brickL)
                {
                    float e = Mathf.Min(b, s + brickL);
                    list.Add(new Strip { tex = tex, q = new[] { P(s, v0), P(e, v0), P(e, v1), P(s, v1) }, uv = new[] { new Vector2(s * sc.x, v0 * sc.y), new Vector2(e * sc.x, v0 * sc.y), new Vector2(e * sc.x, v1 * sc.y), new Vector2(s * sc.x, v1 * sc.y) } });
                }
            }
        }

        static List<(Mesh, Material[], string)> BuildStrips(List<Strip> strips, string tag)
        {
            var res = new List<(Mesh, Material[], string)>();
            var texs = strips.Select(s => s.tex).Distinct().ToList(); var mats = texs.Select(AirGroundH.Mat).ToArray();
            foreach (var g in strips.GroupBy(s => (Mathf.FloorToInt(s.q[0].x / 16f), Mathf.FloorToInt(s.q[0].z / 16f))))
            {
                var b = new PixelMeshBuilder(texs.Count);
                foreach (var s in g) b.AddQuadFacing(texs.IndexOf(s.tex), s.q[0], s.q[1], s.q[2], s.q[3], s.uv[0], s.uv[1], s.uv[2], s.uv[3], Vector3.up);
                var used = b.KeepUsed(mats);
                var mesh = PixelAssetUtil.SaveMesh(b, $"{ModelDir}/AirGround_{tag}_{g.Key.Item1}_{g.Key.Item2}_Mesh.asset");
                res.Add((mesh, used, $"帯のまとまり {g.Key.Item1},{g.Key.Item2}"));
            }
            return res;
        }

        /// <summary>すき間の草（立てた十字の板。前回の G の作り方と同じ）。</summary>
        static List<(Mesh, Material[], string)> BuildUpright(List<(AirGroundDecor.Item it, string tex)> list, string tag)
        {
            var res = new List<(Mesh, Material[], string)>();
            var texs = list.Select(x => x.tex).Distinct().ToList(); var mats = texs.Select(AirGroundH.Mat).ToArray();
            foreach (var g in list.GroupBy(x => (Mathf.FloorToInt(x.it.p.x / 16f), Mathf.FloorToInt(x.it.p.y / 16f))))
            {
                var b = new PixelMeshBuilder(texs.Count);
                foreach (var (it, tex) in g)
                {
                    var k = AirGroundDecor.Kinds[it.kind]; float hw = k.w * Dot * 0.5f, h = k.h * Dot; var ax = new Vector3(Mathf.Cos(it.angle), 0f, Mathf.Sin(it.angle)); var c = new Vector3(it.p.x, it.y - Dot, it.p.y);
                    foreach (var dir in new[] { ax, new Vector3(-ax.z, 0f, ax.x) })
                        foreach (float side in new[] { 1f, -1f })
                        {
                            var n = Vector3.Cross(dir, Vector3.up) * side;
                            b.AddQuad(texs.IndexOf(tex), c - dir * hw, c - dir * hw + Vector3.up * h, c + dir * hw + Vector3.up * h, c + dir * hw, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), n);
                        }
                }
                var used = b.KeepUsed(mats);
                var mesh = PixelAssetUtil.SaveMesh(b, $"{ModelDir}/AirGround_{tag}_{g.Key.Item1}_{g.Key.Item2}_Mesh.asset");
                res.Add((mesh, used, $"すき間の草 {g.Key.Item1},{g.Key.Item2}"));
            }
            return res;
        }

        /// <summary>H3b の寝かせた物ごとの点検（H1 と同じ列。テスト AirGroundH3bTests が読む）。</summary>
        static string WriteCheck(AirGroundDecor.ClassMap map, Dictionary<string, List<AirGroundH.It>> items)
        {
            var sb = new System.Text.StringBuilder(); sb.AppendLine("kind,x,z,y,groundMax,groundMin,classes,paintNear");
            int near = 0, n = 0;
            foreach (var it in items.Values.SelectMany(x => x))
            {
                float w = it.size.x > 0 ? it.size.x : it.k.w * Dot, h = it.size.y > 0 ? it.size.y : it.k.h * Dot, hw = w * 0.5f, hh = h * 0.5f;
                var ax = new Vector2(Mathf.Cos(it.ang), Mathf.Sin(it.ang)); var az = new Vector2(-ax.y, ax.x);
                var pts = new[] { it.p, it.p + ax * hw + az * hh, it.p - ax * hw + az * hh, it.p + ax * hw - az * hh, it.p - ax * hw - az * hh };
                var cls = pts.Select(q => (int)map.At(q.x, q.y)); float gMax = pts.Max(q => map.Y(q.x, q.y)), gMin = pts.Min(q => map.Y(q.x, q.y));
                bool paint = map.Near(it.p.x, it.p.y, Mathf.Max(hw, hh), AirGroundDecor.Cls.Paint); if (paint && it.label != AirGroundH.WearLabel) near++;
                sb.AppendLine($"{it.label},{it.p.x:F3},{it.p.y:F3},{it.y + it.k.lift:F4},{gMax:F4},{gMin:F4},{string.Join("|", cls)},{(paint ? 1 : 0)}"); n++;
            }
            File.WriteAllText(CheckPath, sb.ToString(), new System.Text.UTF8Encoding(false)); AssetDatabase.ImportAsset(CheckPath);
            return $"H3b の点検の書き出し {n}（白線のかすれを除き、塗装の近く {near}）";
        }
    }
}
