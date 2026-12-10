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
    /// 2026-12-10 塊C：地面の足し物の候補を、分かる見え方に作り直す（試験用のシーン AirGround_Town だけ。標準には入れない）。
    /// - H1「足し物を、見える物にする」：前回の足し物（G2 と同じ物）の明るさの差を広げた絵（金属のふたは明るく、補修・ひび・しみは暗く、葉と花は鮮やかに。原案の絵の色を計算で調整）。
    ///   街角の距離で分かる物を足す：道路の標示（止まれ・矢印・速度の数字・自転車の印。文字と線は計算で描き、かすれを付ける）、白線のかすれ、色の違う舗装の帯（バス停の赤、交差点の手前の緑。車道の絵の色を変えた物）、
    ///   歩道の点字の敷石（黄色。格子は計算）、水たまりの跡（しみの絵を暗く青く）、落ち葉の吹きだまり（縁石沿い）。
    /// - H2「地面の絵そのものに、変化を持たせる」：数マスの区画に、種類違いの地面の絵（古いアスファルト・新しいアスファルト・伸びた芝・刈った芝。Codex の原案）を重ねる。
    ///   区画の縁は、ゆっくり変わるまだらの模様を、ドット絵の網点（4×4 の点の並び）で抜いて、境目を線にしない。標準の地面の絵は変えない。
    /// - H3：H1 と H2 の両方。
    /// 切り替え：5 キー（今 → G1 → G2 → G3 → H1 → H2 → H3）。
    /// </summary>
    public static class AirGroundH
    {
        const float Dot = 1f / 128f;
        const string TexDir = PixelAssetUtil.TextureFolder + "/Air";
        const string ModelDir = PixelAssetUtil.ModelFolder + "/AirGround";
        const int Seed = 20261211;

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/地面の足し物の候補 H1・H2・H3 を作る（2026-12-10 塊C）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        // ================= 絵 =================
        static Color32[] Load(string path, out int w, out int h)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(path)); w = t.width; h = t.height; var p = t.GetPixels32(); Object.DestroyImmediate(t); return p; // 左下から
        }
        internal static void Save(string name, Color32[] px, int w, int h, bool repeat = false)
        {
            string path = $"{TexDir}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(px); File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); var want = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (ti.wrapMode != want || !ti.alphaIsTransparency) { ti.wrapMode = want; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        }
        static float L(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        static Color32 C(float r, float g, float b, byte a = 255) => new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(g, 0, 255), (byte)Mathf.Clamp(b, 0, 255), a);

        /// <summary>前回の足し物の絵の、明るさの差を広げる（mul：全体の明るさ、contrast：絵の中の明暗の差、sat：鮮やかさ）。</summary>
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
            Save(tex + "_h", p, w, h);
        }

        /// <summary>白い道路の標示（形の印 mask）に、塗料の色むらと、かすれ（剥げた所）を付ける。</summary>
        internal static Color32[] Paint(bool[] mask, int w, int h, int seed, float wear)
        {
            var rng = new System.Random(seed); var o = new Color32[w * h];
            for (int i = 0; i < o.Length; i++)
            {
                if (!mask[i]) continue;
                // かすれ：まとまった剥げ（2×2 の塊）と、ばらの剥げ
                int x = i % w, y = i / w; float cell = Hash(x / 3, y / 3, seed);
                if (cell < wear * 0.6f || rng.NextDouble() < wear * 0.35f) continue;
                float v = 222f + (float)rng.NextDouble() * 22f; float edge = (x == 0 || y == 0 || x == w - 1 || y == h - 1 || !mask[i - 1 < 0 ? i : i - 1] || !mask[Mathf.Min(o.Length - 1, i + 1)]) ? 0.9f : 1f;
                o[i] = C(v * edge, v * edge * 0.99f, v * edge * 0.95f);
            }
            return o;
        }
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; return (h ^ (h >> 16)) / (float)uint.MaxValue; } }

        internal static bool[] MaskFromPng(string path, out int w, out int h) { var p = Load(path, out w, out h); return p.Select(c => c.a > 128 && c.r > 128).ToArray(); }

        /// <summary>まっすぐの矢印（幅 w、長さ h。上が進む向き）。</summary>
        static bool[] Arrow(int w, int h)
        {
            var m = new bool[w * h]; int head = h * 3 / 10, shaft = Mathf.Max(4, w / 4);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float cx = x + 0.5f - w * 0.5f;
                    bool on = y < h - head ? Mathf.Abs(cx) < shaft * 0.5f : Mathf.Abs(cx) < (w * 0.5f) * (h - y - 0.5f) / head;
                    m[y * w + x] = on;
                }
            return m;
        }

        /// <summary>自転車の印（自転車の形と、上に矢印）。</summary>
        static bool[] Bike(int w, int h)
        {
            var m = new bool[w * h];
            void Px(int x, int y) { if (x >= 0 && y >= 0 && x < w && y < h) m[y * w + x] = true; }
            void Ring(float cx, float cy, float r) { for (int a = 0; a < 64; a++) { float t = a * Mathf.PI * 2f / 64f; Px(Mathf.RoundToInt(cx + Mathf.Cos(t) * r), Mathf.RoundToInt(cy + Mathf.Sin(t) * r)); Px(Mathf.RoundToInt(cx + Mathf.Cos(t) * (r - 1)), Mathf.RoundToInt(cy + Mathf.Sin(t) * (r - 1))); } }
            void Line(float x0, float y0, float x1, float y1) { int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) * 2; for (int i = 0; i <= n; i++) { float t = i / (float)n; Px(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t))); Px(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)) + 1, Mathf.RoundToInt(Mathf.Lerp(y0, y1, t))); } }
            // 自転車を真上から見た「印」ではなく、横から見た形を、進む向きを上にして描く（前輪が上）
            float r = w * 0.22f; Ring(w * 0.5f, r + 1, r); Ring(w * 0.5f, r * 3.2f + 1, r);
            Line(w * 0.5f, r + 1, w * 0.5f, r * 3.2f + 1); Line(w * 0.5f - 4, r * 2.2f, w * 0.5f + 4, r * 2.2f); Line(w * 0.5f - 5, r * 3.2f + 1, w * 0.5f + 5, r * 3.2f + 1);
            // 矢印（上）
            int ay = Mathf.RoundToInt(r * 4.4f + 3); var arr = Arrow(w / 2, h - ay);
            for (int y = 0; y < h - ay; y++) for (int x = 0; x < w / 2; x++) if (arr[y * (w / 2) + x]) Px(x + w / 4, y + ay);
            return m;
        }

        /// <summary>歩道の点字の敷石（黄色。1枚 10ドット＝約30cm、中に 3×3 の点の突起）。cols×rows 枚。</summary>
        static Color32[] Tactile(int cols, int rows, out int w, out int h)
        {
            w = cols * 10; h = rows * 10; var o = new Color32[w * h]; var rng = new System.Random(Seed);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int lx = x % 10, ly = y % 10; bool joint = lx == 0 || ly == 0; bool bump = !joint && (lx % 3 == 2) && (ly % 3 == 2);
                    float j = (float)rng.NextDouble() * 10f - 5f;
                    o[y * w + x] = joint ? C(150 + j, 128 + j, 60 + j) : bump ? C(244 + j, 214 + j, 92 + j) : C(214 + j, 178 + j, 62 + j);
                }
            return o;
        }

        /// <summary>車道の絵（今の標準の絵）の色を変えた、繰り返す絵（色の違う舗装の帯）。</summary>
        static void Band(string name, Color tint, float mix)
        {
            var road = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Road.mat");
            string src = AssetDatabase.GetAssetPath(road.GetTexture("_BaseMap"));
            var p = Load(src, out int w, out int h); float mean = 0; foreach (var c in p) mean += L(c); mean /= p.Length;
            for (int i = 0; i < p.Length; i++)
            {
                float k = L(p[i]) / Mathf.Max(1f, mean);
                var t = new Color(tint.r * 255f * k, tint.g * 255f * k, tint.b * 255f * k);
                p[i] = C(Mathf.Lerp(p[i].r, t.r, mix), Mathf.Lerp(p[i].g, t.g, mix), Mathf.Lerp(p[i].b, t.b, mix));
            }
            Save(name, p, w, h, true);
        }

        /// <summary>H2 の区画の絵：種類違いの絵（128×128）を 4×4 に並べた 512×512 に、ゆっくり変わるまだら（区画の縁へ消える）を、4×4 の網点で抜く。</summary>
        internal static void PatchTex(string variant, int k)
        {
            var tile = Load($"{TexDir}/{variant}.png", out int tw, out int th);
            const int N = 512; var o = new Color32[N * N]; int s = Seed + k * 7919 + variant.Length * 31;
            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Noise(float x, float y) { int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx), Mathf.Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx), fy); }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float n = Noise(x / 150f, y / 150f) * 0.65f + Noise(x / 60f + 9f, y / 60f + 3f) * 0.35f;
                    float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, N - 1 - x), Mathf.Min(y, N - 1 - y)) / 110f);
                    float cov = Mathf.Clamp01((n - 0.3f) / 0.3f) * edge;
                    float thr = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                    o[y * N + x] = cov > thr ? tile[(y % th) * tw + (x % tw)] : new Color32(0, 0, 0, 0);
                }
            Save($"{variant}_patch{k}", o, N, N);
        }

        public static string MakeTextures()
        {
            var log = new List<string>();
            foreach (var t in new[] { "ground_manhole_air", "ground_grate_air" }) Boost(t, 1.35f, 1.5f, 1f);           // 明るい金属のふた
            foreach (var t in new[] { "ground_patch_air", "ground_crack_air", "ground_stain_air", "ground_chip_air", "ground_dirt_air" }) Boost(t, 0.72f, 1.6f, 1f); // 暗い補修・ひび・しみ
            foreach (var t in new[] { "ground_leaves_air", "ground_leafpile_air", "ground_flowers_air" }) Boost(t, 1.05f, 1.35f, 1.35f); // 鮮やかな葉と花
            log.Add("前回の足し物の絵 10枚の明るさの差を広げた（*_h）");
            // 道路の標示（文字と線は計算。かすれを付ける）
            var stop = MaskFromPng($"{TexDir}/mark_stop_glyph.png", out int sw, out int sh); Save("mark_stop_h", Paint(stop, sw, sh, 1, 0.18f), sw, sh);
            var s30 = MaskFromPng($"{TexDir}/mark_30_glyph.png", out int w30, out int h30); Save("mark_30_h", Paint(s30, w30, h30, 2, 0.15f), w30, h30);
            Save("mark_arrow_h", Paint(Arrow(24, 80), 24, 80, 3, 0.15f), 24, 80);
            Save("mark_bike_h", Paint(Bike(28, 64), 28, 64, 4, 0.12f), 28, 64);
            // 白線のかすれ：車道の色の点の集まり（車道の絵から色を取る）
            {
                var road = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Road.mat"); var rp = Load(AssetDatabase.GetAssetPath(road.GetTexture("_BaseMap")), out int rw, out int rh);
                const int W = 24; var o = new Color32[W * W]; var rng = new System.Random(5);
                for (int y = 0; y < W; y++) for (int x = 0; x < W; x++) { float d = new Vector2(x + 0.5f - W * 0.5f, (y + 0.5f - W * 0.5f) * 1.6f).magnitude / (W * 0.5f); if (Hash(x / 2, y / 2, 6) * 0.8f + (float)rng.NextDouble() * 0.4f > d + 0.35f) o[y * W + x] = rp[(y % rh) * rw + (x % rw)]; }
                Save("mark_wear_h", o, W, W);
            }
            // 点字の敷石・水たまりの跡・色の違う舗装の帯
            var ta = Tactile(3, 2, out int tw, out int th); Save("ground_tactile_h", ta, tw, th);
            {
                var p = Load($"{TexDir}/ground_stain_air.png", out int w, out int h);
                for (int i = 0; i < p.Length; i++) { var c = p[i]; if (c.a < 128) { p[i] = new Color32(0, 0, 0, 0); continue; } float l = L(c) * 0.55f; p[i] = C(l * 0.85f, l * 0.95f, l * 1.15f); }
                Save("ground_puddle_h", p, w, h);
            }
            Band("ground_band_red_h", new Color(0.62f, 0.32f, 0.27f), 0.7f); Band("ground_band_green_h", new Color(0.36f, 0.55f, 0.36f), 0.7f);
            log.Add("道路の標示 4種（止まれ・30・矢印・自転車）、白線のかすれ、点字の敷石、水たまりの跡、色の違う舗装の帯 2色");
            foreach (var v in new[] { "gv_road_old", "gv_road_new", "gv_grass_long", "gv_grass_mown" }) for (int k = 0; k < 2; k++) PatchTex(v, k);
            log.Add("H2 の区画の絵 8枚（4種×まだらの形 2）");
            AssetDatabase.SaveAssets();
            return string.Join("、", log);
        }

        // ================= 置く =================
        internal sealed class K { public string tex; public int w, h; public float lift; public bool band; public Vector2 size; }
        internal struct It { public K k; public Vector2 p; public float ang; public float y; public Vector2 size; public string label; }

        internal static K Kd(string tex, int w, int h, float lift) => new K { tex = tex, w = w, h = h, lift = lift };

        public static string Build()
        {
            var log = new List<string> { MakeTextures() };
            var scene = EditorSceneManager.OpenScene(AirGroundBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == AirGroundBuilder.Root); var sw = root.GetComponent<AirSwitcher>();
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("地面の足し物 H")) Object.DestroyImmediate(t.gameObject);
            // 地面の種類（足し物の親を一時的に隠して調べる）
            var hide = root.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.gameObject).ToList(); foreach (var g in hide) g.SetActive(false);
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var roads = new List<(Vector2[] pts, float halfLane, bool main)>();
            for (int k = 0; k < B2.L.roads.Count; k++) roads.Add((B2.polys[k].p.ToArray(), B2.L.roads[k].HalfLane, B2.L.roads[k].kind == ShapeRoadKind.Main));
            var allPts = roads.SelectMany(r => r.pts).ToList();
            var area = Rect.MinMaxRect(allPts.Min(p => p.x) - 8f, allPts.Min(p => p.y) - 8f, allPts.Max(p => p.x) + 8f, allPts.Max(p => p.y) + 8f);
            var map = AirGroundDecor.Classify(area, out _);
            var poles = AirGroundBuilder.PlacedPositions("Lamp", "Sign", "Signal", "Fence", "Hydrant", "Post", "Bollard");
            var trees = AirGroundBuilder.PlacedPositions("Tree", "Conifer", "Blossom", "Maple", "Oak");
            var g2 = AirGroundDecor.Place(map, AirGroundBuilder.GroundSeed, roads, poles, trees, out _).Where(i => i.rank < 0.6f).ToList();
            foreach (var g in hide) g.SetActive(true);
            // ---- H1 ----
            var items = new List<It>(); var occ = new List<(Vector2 p, float r)>(); var cnt = new Dictionary<string, int>(); var rng = new System.Random(Seed);
            void Count(string n) { cnt.TryGetValue(n, out int c); cnt[n] = c + 1; }
            // 前回の足し物（G2）を、差を広げた絵で
            foreach (var it in g2)
            {
                var k0 = AirGroundDecor.Kinds[it.kind]; if (k0.upright) continue; // すき間の草は前回のまま（H1 には入れない）
                var k = Kd(k0.tex + "_h", k0.w, k0.h, k0.lift); items.Add(new It { k = k, p = it.p, ang = it.angle, y = it.y, label = k0.name }); occ.Add((it.p, Mathf.Max(k.w, k.h) * Dot * 0.5f)); Count(k0.name);
            }
            bool Free(Vector2 p, float r) { foreach (var o in occ) if ((o.p - p).sqrMagnitude < (o.r + r) * (o.r + r)) return false; return true; }
            bool On(Vector2 p, Vector2 ax, Vector2 az, float hw, float hh, AirGroundDecor.Cls[] ok, out float y, float paintGap = 0.3f)
            {
                y = float.MinValue;
                foreach (var q in new[] { p, p + ax * hw + az * hh, p - ax * hw + az * hh, p + ax * hw - az * hh, p - ax * hw - az * hh })
                { var c = map.At(q.x, q.y); if (Array.IndexOf(ok, c) < 0) return false; y = Mathf.Max(y, map.Y(q.x, q.y)); }
                return paintGap <= 0f || !map.Near(p.x, p.y, Mathf.Max(hw, hh) + paintGap, AirGroundDecor.Cls.Paint);
            }
            void Put(K k, Vector2 p, Vector2 dir, string label, AirGroundDecor.Cls[] ok, float paintGap = 0.3f, Vector2? size = null)
            {
                // dir＝絵の上の向き（道路の標示は進む向き）
                var az = dir.normalized; var ax = new Vector2(az.y, -az.x);
                var sz = size ?? new Vector2(k.w * Dot, k.h * Dot);
                if (!Free(p, Mathf.Max(sz.x, sz.y) * 0.5f)) return;
                if (!On(p, ax, az, sz.x * 0.5f, sz.y * 0.5f, ok, out float y, paintGap)) return;
                items.Add(new It { k = k, p = p, ang = Mathf.Atan2(ax.y, ax.x), y = y, size = sz, label = label }); occ.Add((p, Mathf.Max(sz.x, sz.y) * 0.5f)); Count(label);
            }
            var road = new[] { AirGroundDecor.Cls.Road }; var walk = new[] { AirGroundDecor.Cls.Sidewalk, AirGroundDecor.Cls.Paving };
            K stop = Kd("mark_stop_h", 34, 126, 0.0045f), k30 = Kd("mark_30_h", 34, 46, 0.0045f), arrow = Kd("mark_arrow_h", 24, 80, 0.0045f), bike = Kd("mark_bike_h", 28, 64, 0.0045f);
            K red = new K { tex = "ground_band_red_h", band = true, lift = 0.0032f }, green = new K { tex = "ground_band_green_h", band = true, lift = 0.0032f };
            K puddle = Kd("ground_puddle_h", 56, 40, 0.0036f), tactile = Kd("ground_tactile_h", 30, 20, 0.004f), wear = Kd("mark_wear_h", 24, 24, 0.006f), leafpile = Kd("ground_leafpile_air_h", 48, 36, 0.006f);
            foreach (var (pts, half, main) in roads)
            {
                var poly = new ShapePoly(pts.ToList()); if (poly.Length < 6f) continue;
                foreach (bool atEnd in new[] { false, true })
                {
                    // 交差点へ向かう車線（左側通行）：進む向き d、車線の中央
                    float sEnd = atEnd ? poly.Length : 0f; var d = atEnd ? poly.Dir(poly.Length) : -poly.Dir(0f);
                    Vector2 Lane(float back, float off) { float s = atEnd ? poly.Length - back : back; var dd = atEnd ? poly.Dir(s) : -poly.Dir(s); return poly.At(s) + ShapePoly.Left(dd) * off; }
                    float lane = half * 0.5f;
                    if (main)
                    {
                        foreach (float back in new[] { 3.0f, 3.5f, 4.0f }) { int c0 = items.Count; Put(arrow, Lane(back, lane), d, "矢印", road); if (items.Count > c0) break; }
                        foreach (float back in new[] { 1.8f, 2.2f }) { int c0 = items.Count; Put(green, Lane(back, lane), d, "緑の帯（交差点の手前）", road, 0.25f, new Vector2(half * 0.9f, 0.5f)); if (items.Count > c0) break; }
                    }
                    else foreach (float back in new[] { 2.4f, 2.8f, 3.2f }) { int c0 = items.Count; Put(stop, Lane(back, lane), d, "止まれ", road); if (items.Count > c0) break; }
                }
                if (main)
                {
                    // 速度の数字（道の半ば、両向き）、自転車の印（12マスおき、左の端）、水たまりの跡（縁石の近く）
                    foreach (float sg in new[] { 1f, -1f }) { float s = poly.Length * (sg > 0 ? 0.45f : 0.55f); var dd = poly.Dir(s) * sg; Put(k30, poly.At(s) + ShapePoly.Left(dd) * half * 0.5f, dd, "速度の数字", road); }
                    for (float s = 5f; s < poly.Length - 5f; s += 12f) foreach (float sg in new[] { 1f, -1f }) { var dd = poly.Dir(s) * sg; Put(bike, poly.At(s) + ShapePoly.Left(dd) * (half - 0.16f), dd, "自転車の印", road, 0.2f); }
                }
                for (float s = 3f; s < poly.Length - 3f; s += 6f) if (rng.NextDouble() < 0.35) { float sg = rng.NextDouble() < 0.5 ? 1f : -1f; var dd = poly.Dir(s) * sg; Put(puddle, poly.At(s) + ShapePoly.Left(dd) * (half - 0.22f), new Vector2(dd.y, -dd.x), "水たまりの跡", road, 0.2f); }
            }
            // バス停の赤い帯（街の定義のバス停の位置から、いちばん近い車道の、縁石の側の車線）
            var spec = TownSpec.Parse(File.ReadAllText(TownShapeLifeExport.SpecPathT2c));
            foreach (var (name, pos, outward, _) in spec.BusStops)
            {
                var bp = new Vector2((float)pos.X, (float)pos.Z); int bk = -1; float bs = 0, bd = 1e9f;
                for (int k = 0; k < roads.Count; k++) { var poly = new ShapePoly(roads[k].pts.ToList()); for (float s = 0; s <= poly.Length; s += 0.25f) { float dd = (poly.At(s) - bp).magnitude; if (dd < bd) { bd = dd; bk = k; bs = s; } } }
                if (bk < 0) continue; var pl = new ShapePoly(roads[bk].pts.ToList()); var dir = pl.Dir(bs); var left = ShapePoly.Left(dir); float sideSign = Vector2.Dot(bp - pl.At(bs), left) > 0 ? 1f : -1f;
                Put(red, pl.At(bs) + left * sideSign * roads[bk].halfLane * 0.5f, dir, "赤い帯（バス停）", road, 0.15f, new Vector2(roads[bk].halfLane * 0.85f, 1.6f));
            }
            // 点字の敷石：横断歩道の端（塗装のマスから、縁石をはさんだ歩道）。白線のかすれ：塗装のマスの一部
            var tact = new List<Vector2>();
            for (int j = 2; j + 2 < map.nz; j++)
                for (int i = 2; i + 2 < map.nx; i++)
                {
                    int idx = j * map.nx + i; if (map.blocked[idx] || map.c[idx] != AirGroundDecor.Cls.Paint) continue;
                    var p = new Vector2(map.x0 + (i + 0.5f) * AirGroundDecor.Step, map.z0 + (j + 0.5f) * AirGroundDecor.Step);
                    if (rng.NextDouble() < 0.22) Put(wear, p + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.1f, new Vector2(1, 0), "白線のかすれ", new[] { AirGroundDecor.Cls.Paint, AirGroundDecor.Cls.Road }, 0f);
                    foreach (var dv in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
                    {
                        var c1 = map.At(p.x + dv.x * 0.25f, p.y + dv.y * 0.25f); var c2 = map.At(p.x + dv.x * 0.5f, p.y + dv.y * 0.5f); var c3 = map.At(p.x + dv.x * 0.75f, p.y + dv.y * 0.75f);
                        if ((c1 == AirGroundDecor.Cls.Curb || c2 == AirGroundDecor.Cls.Curb) && (c3 == AirGroundDecor.Cls.Sidewalk || c3 == AirGroundDecor.Cls.Paving))
                        {
                            var q = p + dv * 0.82f; if (tact.Any(t => (t - q).sqrMagnitude < 1.0f)) continue;
                            int c0 = items.Count; Put(tactile, q, dv, "点字の敷石", walk, 0f); if (items.Count > c0) tact.Add(q);
                        }
                    }
                }
            // 落ち葉の吹きだまり（縁石沿い、樹木から 2.5マス以内）
            foreach (var t in trees) for (int n = 0; n < 2; n++) { var q = t + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 3f; if (map.Near(q.x, q.y, 0.3f, AirGroundDecor.Cls.Curb)) Put(leafpile, q, new Vector2(1, 0), "落ち葉の吹きだまり", new[] { AirGroundDecor.Cls.Sidewalk, AirGroundDecor.Cls.Paving, AirGroundDecor.Cls.Road }); }
            log.Add(WriteCheckH(map, items));
            // ---- H2 ----
            var patches = new List<(string tex, Vector2 c0, int cls)>(); var prng = new System.Random(Seed + 1);
            for (float x = area.xMin; x < area.xMax; x += 4f)
                for (float z = area.yMin; z < area.yMax; z += 4f)
                {
                    int nr = 0, nl = 0, nt = 0;
                    for (float a = 0.125f; a < 4f; a += 0.25f) for (float b = 0.125f; b < 4f; b += 0.25f) { var c = map.At(x + a, z + b); nt++; if (c == AirGroundDecor.Cls.Road) nr++; else if (c == AirGroundDecor.Cls.Lawn) nl++; }
                    double r = prng.NextDouble(); int kk = prng.Next(2);
                    if (nr > nt * 0.25f && r < 0.5) patches.Add((prng.NextDouble() < 0.7 ? $"gv_road_old_patch{kk}" : $"gv_road_new_patch{kk}", new Vector2(x, z), (int)AirGroundDecor.Cls.Road));
                    else if (nl > nt * 0.5f && r < 0.45) patches.Add((prng.NextDouble() < 0.5 ? $"gv_grass_long_patch{kk}" : $"gv_grass_mown_patch{kk}", new Vector2(x, z), (int)AirGroundDecor.Cls.Lawn));
                }
            // ---- メッシュ ----
            if (!AssetDatabase.IsValidFolder(ModelDir)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "AirGround");
            foreach (var g in AssetDatabase.FindAssets("AirGround_H t:Mesh", new[] { ModelDir })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            var h1 = new GameObject("地面の足し物 H1"); h1.transform.SetParent(root.transform, false);
            var h2 = new GameObject("地面の足し物 H2"); h2.transform.SetParent(root.transform, false);
            var h3 = new GameObject("地面の足し物 H3"); h3.transform.SetParent(root.transform, false);
            var h1Meshes = BuildDecals(items, "H1"); var h2Meshes = BuildPatches(patches, map, "H2");
            foreach (var (mesh, mats, name) in h1Meshes) { Attach(h1, mesh, mats, name); Attach(h3, mesh, mats, name); }
            foreach (var (mesh, mats, name) in h2Meshes) { Attach(h2, mesh, mats, name); Attach(h3, mesh, mats, name); }
            foreach (var g in new[] { h1, h2, h3 }) g.SetActive(false);
            var levels = sw.ground.Where(g => g != null && !g.name.StartsWith("地面の足し物 H")).ToList(); levels.AddRange(new[] { h1, h2, h3 }); sw.ground = levels.ToArray(); sw.SetGround(sw.groundLevel);
            EditorUtility.SetDirty(sw); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.Add($"H1：{items.Count}（{string.Join("、", cnt.Select(kv => $"{kv.Key} {kv.Value}"))}）、メッシュ {h1Meshes.Count}");
            log.Add($"H2：区画 {patches.Count}（車道 {patches.Count(p => p.cls == (int)AirGroundDecor.Cls.Road)}・芝 {patches.Count(p => p.cls == (int)AirGroundDecor.Cls.Lawn)}）、メッシュ {h2Meshes.Count}");
            log.Add("5 キー：今 → G1 → G2 → G3 → H1 → H2 → H3");
            return "地面の足し物の候補：" + string.Join("／", log);
        }

        public const string CheckPathH = "Assets/PixelCity/Settings/AirGround_GroundCheckH.csv";
        /// <summary>車道の上だけに置く物（前回の足し物の車道の物と、H1 で足した道路の標示・帯・水たまりの跡）。</summary>
        public static readonly string[] RoadLabels = { "manhole", "grate", "patch", "crack", "矢印", "止まれ", "速度の数字", "自転車の印", "水たまりの跡", "緑の帯（交差点の手前）", "赤い帯（バス停）" };
        public const string WearLabel = "白線のかすれ";

        /// <summary>
        /// 2026-12-10 塊C：H1 の物ごとの点検の書き出し（前回の AirGroundDecor.WriteCheck と同じ列。テスト AirGroundHTests が読む）。
        /// 種類・位置・板の高さ・中心と4隅の地面のいちばん高い所と低い所・中心と4隅の地面の種類・塗装（横断歩道と停止線と白線）の近く。
        /// </summary>
        static string WriteCheckH(AirGroundDecor.ClassMap map, List<It> items)
        {
            var sb = new System.Text.StringBuilder(); sb.AppendLine("kind,x,z,y,groundMax,groundMin,classes,paintNear");
            int near = 0;
            foreach (var it in items)
            {
                float w = it.size.x > 0 ? it.size.x : it.k.w * Dot, h = it.size.y > 0 ? it.size.y : it.k.h * Dot, hw = w * 0.5f, hh = h * 0.5f;
                var ax = new Vector2(Mathf.Cos(it.ang), Mathf.Sin(it.ang)); var az = new Vector2(-ax.y, ax.x);
                var pts = new[] { it.p, it.p + ax * hw + az * hh, it.p - ax * hw + az * hh, it.p + ax * hw - az * hh, it.p - ax * hw - az * hh };
                var cls = pts.Select(q => (int)map.At(q.x, q.y)); float gMax = pts.Max(q => map.Y(q.x, q.y)), gMin = pts.Min(q => map.Y(q.x, q.y));
                bool paint = map.Near(it.p.x, it.p.y, Mathf.Max(hw, hh), AirGroundDecor.Cls.Paint); if (paint && it.label != WearLabel) near++;
                sb.AppendLine($"{it.label},{it.p.x:F3},{it.p.y:F3},{it.y + it.k.lift:F4},{gMax:F4},{gMin:F4},{string.Join("|", cls)},{(paint ? 1 : 0)}");
            }
            System.IO.File.WriteAllText(CheckPathH, sb.ToString(), new System.Text.UTF8Encoding(false)); AssetDatabase.ImportAsset(CheckPathH);
            return $"H1 の点検の書き出し {items.Count}（白線のかすれを除き、塗装の近く {near}）";
        }

        internal static void Attach(GameObject par, Mesh mesh, Material[] mats, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(par.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        internal static Material Mat(string tex) => PixelAssetUtil.EnsureCutoutMaterial($"M_Air_{tex}", $"Air/{tex}.png", 0.1f);

        /// <summary>寝かせた板（16マス四方ごとに1つのメッシュ）。帯は、世界の位置で絵を繰り返す。</summary>
        internal static List<(Mesh, Material[], string)> BuildDecals(List<It> items, string tag)
        {
            var res = new List<(Mesh, Material[], string)>();
            var texs = items.Select(i => i.k.tex).Distinct().ToList(); var mats = texs.Select(Mat).ToArray();
            foreach (var g in items.GroupBy(i => (Mathf.FloorToInt(i.p.x / 16f), Mathf.FloorToInt(i.p.y / 16f))))
            {
                var b = new PixelMeshBuilder(texs.Count);
                foreach (var it in g)
                {
                    int sub = texs.IndexOf(it.k.tex); var ax = new Vector3(Mathf.Cos(it.ang), 0f, Mathf.Sin(it.ang)); var az = new Vector3(-ax.z, 0f, ax.x);
                    var sz = it.size != Vector2.zero ? it.size : new Vector2(it.k.w * Dot, it.k.h * Dot); float hw = sz.x * 0.5f, hh = sz.y * 0.5f; var c = new Vector3(it.p.x, it.y + it.k.lift, it.p.y);
                    Vector3 p0 = c - ax * hw - az * hh, p1 = c - ax * hw + az * hh, p2 = c + ax * hw + az * hh, p3 = c + ax * hw - az * hh;
                    if (it.k.band) b.AddQuad(sub, p0, p1, p2, p3, new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z), new Vector2(p3.x, p3.z), Vector3.up); // 世界の位置（1マス＝128ドットの絵）
                    else b.AddQuad(sub, p0, p1, p2, p3, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Vector3.up);
                }
                var used = b.KeepUsed(mats);
                var mesh = PixelAssetUtil.SaveMesh(b, $"{ModelDir}/AirGround_{tag}_{g.Key.Item1}_{g.Key.Item2}_Mesh.asset");
                res.Add((mesh, used, $"まとまり {g.Key.Item1},{g.Key.Item2}"));
            }
            return res;
        }

        /// <summary>H2 の区画：区画（4マス）の中の、その地面の種類の 0.25 のマスだけに板を置く（車道は、塗装のまわり 1マスを除く）。絵は区画の 4マスで 512ドット（1マス 128ドット）。</summary>
        internal static List<(Mesh, Material[], string)> BuildPatches(List<(string tex, Vector2 c0, int cls)> patches, AirGroundDecor.ClassMap m, string tag)
        {
            var res = new List<(Mesh, Material[], string)>();
            var texs = patches.Select(p => p.tex).Distinct().ToList(); var mats = texs.Select(Mat).ToArray(); const float S = AirGroundDecor.Step;
            foreach (var g in patches.GroupBy(p => (Mathf.FloorToInt(p.c0.x / 16f), Mathf.FloorToInt(p.c0.y / 16f))))
            {
                var b = new PixelMeshBuilder(texs.Count); int quads = 0;
                foreach (var (tex, c0, cls) in g)
                {
                    int sub = texs.IndexOf(tex);
                    for (float a = 0; a < 4f - 1e-3f; a += S) for (float bb = 0; bb < 4f - 1e-3f; bb += S)
                        {
                            float x = c0.x + a, z = c0.y + bb; var c = m.At(x + S * 0.5f, z + S * 0.5f);
                            if ((int)c != cls) continue;
                            if (cls == (int)AirGroundDecor.Cls.Road && m.Near(x + S * 0.5f, z + S * 0.5f, 0.3f, AirGroundDecor.Cls.Paint)) continue;
                            float y = m.Y(x + S * 0.5f, z + S * 0.5f) + 0.0025f;
                            Vector2 U(float px, float pz) => new Vector2((px - c0.x) / 4f, (pz - c0.y) / 4f);
                            b.AddQuad(sub, new Vector3(x, y, z), new Vector3(x, y, z + S), new Vector3(x + S, y, z + S), new Vector3(x + S, y, z), U(x, z), U(x, z + S), U(x + S, z + S), U(x + S, z), Vector3.up);
                            quads++;
                        }
                }
                if (quads == 0) continue;
                var used = b.KeepUsed(mats);
                var mesh = PixelAssetUtil.SaveMesh(b, $"{ModelDir}/AirGround_{tag}_{g.Key.Item1}_{g.Key.Item2}_Mesh.asset");
                res.Add((mesh, used, $"区画のまとまり {g.Key.Item1},{g.Key.Item2}"));
            }
            return res;
        }
    }
}
