using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-23（指示：街へ広げる その2）：できあがった建物（BuildingKit が作った Prefab）を読んで、描く回数の少ない「まとめた版」を書き出す。
    /// 元の Prefab・決まりの数字・部品の辞書は変えない。元を作り直すと（BuildingKit.Build）、まとめた版も同じ手順で作り直す。
    /// - 形：動かない部品（本体・窓の枠・小物・付属・部品・縁の線）を、1つのメッシュにする。花の板（PixelBillboards）などの部品が付いた物は、そのまま残す。
    /// - 絵（Atlas）：無地の色は、色1つを 4×4画素に。絵のある材質は、使っている枚数だけ並べて、1枚の絵に入れる（くり返しの絵も、三角形がまたぐ枚数だけ並べるので、切れ目が出ない）。
    ///   つや（Smoothness）は、絵の透明度に入れる（URP Lit の標準の機能）。
    ///   入れない物：ノーマルマップのある材質（石・屋上の床・敷石）、光る材質（M_LampGlowD。夜に明るさを変える）、切り抜きの絵（雨だれ・花台・看板の腕）、
    ///   大きさが 8 で割り切れない絵（看板の 28、室外機の 44×30 など。縮小した絵の画素の組が元と変わり、遠くや斜めの面で見た目が変わるため）。
    ///   帯の絵（名前が pbt_strip_。2026-12-23 描き込み その2）は、使っている行の組（16行ずつ）と長さだけを切り出して入れる（128行ぜんぶを入れると、色の数だけ大きくなるため）。
    /// - 影（shadow）：影だけを描く形を1つ持ち、見える形は影を描かない。縁の線は、もとから影を描かないので、影の形に入れない。
    /// メニュー「PixelCity > 建物の仕組み > まとめた版を作る（広場の6棟。12-23）」。
    /// </summary>
    public static class BuildingMerge
    {
        public const string Suffix = "_Merged", ShadowName = "影の形", LineName = "縁の線";
        const string MeshFolder = PixelAssetUtil.ModelFolder + "/KitMerged", TexFolder = "Assets/PixelCity/Art/Textures/KitMerged", MatFolder = "Assets/PixelCity/Materials/KitMerged";
        /// <summary>絵の置き場所のそろえ（画素）。縮小した絵（ミップ）5段まで、元の絵と同じ画素の組で縮む。</summary>
        const int Align = 32, Pad = 16;
        /// <summary>1つの材質が、1枚の絵の中で使ってよい画素の数の上限（512×512）。</summary>
        const int MaxCell = 512 * 512;

        public static string PrefabPath(string kit) => BuildingKit.PrefabPath(kit + Suffix);
        public static bool Exists(string kit) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kit)) != null;

        [MenuItem("PixelCity/建物の仕組み/まとめた版を作る（海辺の町に置いた建物。12-23）")]
        static void Menu() => Debug.Log("[PixelCity] " + string.Join("\n", SeasideKitBlock.Block.Select(b => b.kit).Distinct().Select(Build)));

        /// <summary>まとめた版の Prefab を書き出す（同じ名前があれば、中身を入れ替える）。</summary>
        public static string Build(string kit)
        {
            var go = Make(kit, true, true, true, out var log);
            try { PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(kit)); } finally { Object.DestroyImmediate(go); }
            AssetDatabase.SaveAssets(); return log;
        }

        sealed class Src { public Mesh mesh; public int sub; public Matrix4x4 m; public Material mat; public bool cast; }
        sealed class Cell { public Color32[] px; public int w, h, tw, th, x, y; public bool clamp; /* 帯の絵：切り出した行の組（row：元の絵の、はじめの行） */ public List<Cell> subs; public int row; public bool strip; public IEnumerable<Cell> Each => subs ?? (IEnumerable<Cell>)new[] { this }; }

        /// <summary>まとめた形を作って返す（save：アセットに保存する。しないときは、試し用に、その場だけの物）。atlas：絵も1枚にまとめる。shadow：影の形を1つにする。</summary>
        public static GameObject Make(string kit, bool atlas, bool shadow, bool save, out string log)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(kit)); if (pf == null) throw new InvalidOperationException("Prefab がない: " + kit);
            string name = kit + Suffix; var root = Object.Instantiate(pf); root.name = name; root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var src = new List<Src>(); var used = new List<MeshRenderer>(); int parts = 0, draws = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh; if (!r.enabled || !r.gameObject.activeSelf || mesh == null) continue;
                if (r.GetComponents<Component>().Any(c => !(c is Transform || c is MeshFilter || c is MeshRenderer))) continue;
                if (r.GetComponentInParent<PixelCity.SchoolClock>(true) != null) continue; // 2026-12-23 その3：針が動く時計（集会所）は、そのまま残す
                var mats = r.sharedMaterials; if (mats.Length != mesh.subMeshCount || !r.receiveShadows || r.gameObject.layer != root.layer) throw new InvalidOperationException($"{kit}：まとめられない部品 {r.name}");
                parts++; draws += mats.Length; used.Add(r);
                for (int s = 0; s < mats.Length; s++) src.Add(new Src { mesh = mesh, sub = s, m = r.transform.localToWorldMatrix, mat = mats[s], cast = r.shadowCastingMode != ShadowCastingMode.Off });
            }
            // 絵をまとめる
            var cells = new Dictionary<Material, Cell>(); var colors = new Dictionary<Material, Color32>(); var slot = new Dictionary<Color32, (int x, int y)>(); int W = 0, H = 0; Texture2D tex = null; Material opaque = null;
            if (atlas)
            {
                foreach (var g in src.GroupBy(s => s.mat).OrderBy(g => g.Key.name, StringComparer.Ordinal))
                {
                    var m = g.Key; if (!Fits(m)) continue; var c = Cells(m, g); if (c != null) cells[m] = c;
                }
                float smax = Scale(cells.Keys.Select(m => m.GetFloat("_Smoothness")).Distinct().ToArray());
                foreach (var (m, c) in cells) { byte a = (byte)Mathf.RoundToInt(m.GetFloat("_Smoothness") / smax * 255f); foreach (var e in c.Each) for (int i = 0; i < e.px.Length; i++) e.px[i].a = a; }
                foreach (var (m, c) in cells.ToList()) if (c.subs == null && c.px.All(p => p.Equals(c.px[0]))) { colors[m] = c.px[0]; cells.Remove(m); }
                var px = Pack(cells.SelectMany(c => c.Value.Each.Select(e => (name: c.Key.name, e))).OrderBy(c => c.e.strip ? 1 : 0).ThenByDescending(c => c.e.h).ThenBy(c => c.name, StringComparer.Ordinal).Select(c => c.e).ToList(), colors.OrderBy(c => c.Key.name, StringComparer.Ordinal).Select(c => c.Value).Distinct().ToList(), slot, out W, out H);
                tex = Texture(name, px, W, H, save);
                opaque = Mat("M_" + name, colors.Keys.Concat(cells.Keys).First(), tex, smax, save);
            }
            // 形をまとめる。見える形（影の形があるときは、縁の線も一緒に）と、影の形
            Material Out(Material m) => colors.ContainsKey(m) || cells.ContainsKey(m) ? opaque : m;
            Vector2 Uv(Material m, Vector2 uv, Vector2 baseTile)
            {
                if (colors.TryGetValue(m, out var col)) { var p = slot[col]; return new Vector2((p.x + 1.5f) / W, (p.y + 1.5f) / H); }
                if (cells.TryGetValue(m, out var c)) { uv -= baseTile; if (c.subs != null) { int y = Mathf.FloorToInt(uv.y * c.th); var e = c.subs.First(q => y >= q.row && y < q.row + q.h); return new Vector2((e.x + uv.x * c.tw) / W, (e.y + uv.y * c.th - e.row) / H); } return new Vector2((c.x + uv.x * c.tw) / W, (c.y + uv.y * c.th) / H); }
                return uv;
            }
            foreach (var r in used)
            {
                var t = r.gameObject; Object.DestroyImmediate(r); Object.DestroyImmediate(t.GetComponent<MeshFilter>());
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Reverse().ToList()) if (t != root.transform && t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
            void Put(GameObject g, string meshName, List<Src> list, Func<Material, Material> to, bool uv, ShadowCastingMode sh)
            {
                var (mesh, mats) = Join(list, to, uv ? Uv : null); mesh.name = meshName; if (save) mesh = SaveMesh(mesh, $"{MeshFolder}/{meshName}.asset");
                g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = sh; draws2 += mats.Length;
            }
            GameObject Child(string n) { var g = new GameObject(n) { layer = root.layer }; g.transform.SetParent(root.transform, false); return g; }
            draws2 = 0; int visible;
            if (shadow)
            {
                Put(root, name + "_Mesh", src, Out, true, ShadowCastingMode.Off); visible = draws2;
                var plain = opaque != null ? opaque : src.First(s => s.cast && s.mat.GetFloat("_AlphaClip") < 0.5f).mat;
                Put(Child(ShadowName), name + "_Shadow", src.Where(s => s.cast).ToList(), m => m.GetFloat("_AlphaClip") > 0.5f || m.GetFloat("_Cull") != 2f ? Out(m) : plain, true, ShadowCastingMode.ShadowsOnly);
            }
            else
            {
                Put(root, name + "_Mesh", src.Where(s => s.cast).ToList(), Out, true, ShadowCastingMode.On);
                Put(Child(LineName), name + "_Edges", src.Where(s => !s.cast).ToList(), Out, true, ShadowCastingMode.Off); visible = draws2;
            }
            log = $"{kit}：部品 {parts} → {(shadow ? "1＋影 1" : "2")}、材質ごとの描く物 {draws} → 見える形 {visible}{(shadow ? $"・影 {draws2 - visible}" : "")}" + (atlas ? $"、絵 {W}×{H}（無地の色 {slot.Count}、絵 {cells.Count}）、そのままの材質 {string.Join("・", src.Select(s => s.mat).Distinct().Where(m => !colors.ContainsKey(m) && !cells.ContainsKey(m)).Select(m => m.name))}" : "");
            return root;
        }
        static int draws2;

        /// <summary>つやを透明度（0〜255）に入れるときの、掛け戻す値。どのつやも、丸めの差がいちばん小さくなる物を選ぶ。</summary>
        static float Scale(float[] s) { float max = s.Max(); return Enumerable.Range(128, 128).Select(k => max * 255f / k).Where(v => v <= 1f).DefaultIfEmpty(max).OrderBy(v => Mathf.Round(s.Max(q => Mathf.Abs(Mathf.Round(q / v * 255f) / 255f * v - q)) * 1e6f)).ThenBy(v => v).First(); }

        /// <summary>1枚の絵に入れてよい材質か（URP Lit で、色と絵とつやのほかに、何も使っていない）。</summary>
        static bool Fits(Material m)
        {
            bool No(string p) => !m.HasProperty(p) || m.GetTexture(p) == null; float F(string p) => m.GetFloat(p);
            return m.shader.name == "Universal Render Pipeline/Lit" && No("_BumpMap") && No("_EmissionMap") && No("_MetallicGlossMap") && No("_SpecGlossMap") && No("_OcclusionMap") && No("_DetailAlbedoMap") && No("_DetailNormalMap") && No("_ParallaxMap")
                && !m.IsKeywordEnabled("_EMISSION") && !m.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") && F("_Surface") == 0f && F("_Metallic") == 0f && F("_SpecularHighlights") == 1f && F("_EnvironmentReflections") == 1f
                && m.mainTextureScale == Vector2.one && m.mainTextureOffset == Vector2.zero && F("_AlphaClip") < 0.5f && F("_Cull") == 2f;
        }

        const float Eps = 0.002f;
        static Vector2 BaseTile(Vector2 a, Vector2 b, Vector2 c) => new Vector2(Mathf.Floor(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) + Eps), Mathf.Floor(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) + Eps));

        /// <summary>材質の絵に、材質の色を掛けて、三角形がまたぐ枚数だけ並べた物。上限より大きいときは null（元の材質のまま）。</summary>
        static Cell Cells(Material m, IEnumerable<Src> use)
        {
            var bc = m.GetColor("_BaseColor"); var t = m.GetTexture("_BaseMap") as Texture2D; if (t == null) return new Cell { px = new[] { (Color32)new Color(bc.r, bc.g, bc.b, 1f) }, w = 1, h = 1, tw = 1, th = 1 };
            if (t.filterMode != FilterMode.Point || Mathf.Abs(t.mipMapBias - PixelTextureImporter.MipBias) > 1e-3f) return null;
            var f = new Texture2D(2, 2, TextureFormat.RGBA32, false); Color32[] p; try { f.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(t))); if (f.width != t.width || f.height != t.height) return null; p = f.GetPixels32(); } finally { Object.DestroyImmediate(f); }
            if (bc != Color.white) { var lin = bc.linear; for (int i = 0; i < p.Length; i++) { byte a = p[i].a; Color q = ((Color)p[i]).linear; p[i] = new Color(q.r * lin.r, q.g * lin.g, q.b * lin.b, 1f).gamma; p[i].a = a; } }
            int w = t.width, h = t.height; if (p.All(q => q.r == p[0].r && q.g == p[0].g && q.b == p[0].b)) return new Cell { px = new[] { p[0] }, w = 1, h = 1, tw = 1, th = 1 };
            if (w % 8 != 0 || h % 8 != 0) return null;
            if (t.name.StartsWith("pbt_strip_")) return Strips(p, w, h, use);
            int nx = 1, ny = 1;
            foreach (var s in use)
            {
                var uv = s.mesh.uv; var tri = s.mesh.GetTriangles(s.sub);
                for (int i = 0; i < tri.Length; i += 3) { Vector2 a = uv[tri[i]], b = uv[tri[i + 1]], c = uv[tri[i + 2]], o = BaseTile(a, b, c); nx = Mathf.Max(nx, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - Eps - o.x)); ny = Mathf.Max(ny, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - Eps - o.y)); }
            }
            bool clamp = t.wrapMode == TextureWrapMode.Clamp; if (clamp && nx * ny > 1 || w * nx * h * ny > MaxCell) return null;
            var o2 = new Color32[w * nx * h * ny]; for (int y = 0; y < h * ny; y++) for (int x = 0; x < w * nx; x++) o2[y * w * nx + x] = p[(y % h) * w + x % w];
            return new Cell { px = o2, w = w * nx, h = h * ny, tw = w, th = h, clamp = clamp };
        }

        /// <summary>帯の絵：三角形が使う行を 16行ずつの組にし、続いた組ごとに、使う長さだけ切り出す（組の中は元の絵のままなので、縮小した絵も 4段まで同じ）。</summary>
        static Cell Strips(Color32[] p, int w, int h, IEnumerable<Src> use)
        {
            var len = new int[h / StripRows]; // 組ごとの、使う長さ（0 は使わない）
            foreach (var s in use)
            {
                var uv = s.mesh.uv; var tri = s.mesh.GetTriangles(s.sub);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector2 a = uv[tri[i]], b = uv[tri[i + 1]], c = uv[tri[i + 2]], o = BaseTile(a, b, c); if (o.y != 0f) throw new InvalidOperationException("帯の絵の、行の外を使っている: " + s.mesh.name); int L = Mathf.CeilToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - o.x) * w) + 1;
                    int k0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * h) / StripRows, k1 = Mathf.Min(h - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * h)) / StripRows; for (int k = k0; k <= k1; k++) len[k] = Mathf.Max(len[k], L);
                }
            }
            var r = new Cell { tw = w, th = h, subs = new List<Cell>() };
            for (int k = 0; k < len.Length; k++)
            {
                if (len[k] == 0) continue; int e = k; while (e + 1 < len.Length && len[e + 1] > 0) e++; int cw = (Enumerable.Range(k, e - k + 1).Max(i => len[i]) + StripRows - 1) / StripRows * StripRows, ch = (e - k + 1) * StripRows, y0 = k * StripRows; var o = new Color32[cw * ch];
                for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) o[y * cw + x] = p[(y0 + y) * w + x % w]; r.subs.Add(new Cell { px = o, w = cw, h = ch, row = y0, strip = true }); k = e;
            }
            return r;
        }
        const int StripRows = 16;

        static int Up(int v) => (v + Align - 1) / Align * Align;

        /// <summary>棚に並べる。まわりの余白は、くり返しの絵なら続きの画素、そうでない絵なら縁の画素。無地の色は、最後の棚に 4×4 で。</summary>
        static Color32[] Pack(List<Cell> cells, List<Color32> cols, Dictionary<Color32, (int x, int y)> slot, out int W, out int H)
        {
            int colW = Up(Mathf.CeilToInt(Mathf.Sqrt(cols.Count)) * 4), colH = Up(Mathf.CeilToInt(cols.Count / (colW / 4f)) * 4); W = 0; H = int.MaxValue;
            var boxes = cells.Select(c => c.strip ? (w: c.w, h: c.h) : (w: Up(Align + c.w + Pad), h: Up(Align + c.h + Pad))).Append((w: colW, h: colH)).ToList(); (int x, int y)[] best = null;
            foreach (int tw in new[] { 256, 512, 1024, 2048 })
            {
                if (boxes.Max(b => b.w) > tw) continue; var at = new (int x, int y)[boxes.Count]; var shelves = new List<(int y, int h, int x)>(); int top = 0;
                for (int i = 0; i < boxes.Count; i++)
                {
                    int k = shelves.FindIndex(s => s.h >= boxes[i].h && s.x + boxes[i].w <= tw); if (k < 0) { shelves.Add((top, boxes[i].h, 0)); top += boxes[i].h; k = shelves.Count - 1; }
                    at[i] = (shelves[k].x, shelves[k].y); shelves[k] = (shelves[k].y, shelves[k].h, shelves[k].x + boxes[i].w);
                }
                if (top <= 2048 && (best == null || (long)tw * top < (long)W * H)) { best = at; W = tw; H = top; }
            }
            if (best == null) throw new InvalidOperationException("1枚の絵に入らない");
            var px = new Color32[W * H];
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i]; var (bx, by) = best[i]; int off = c.strip ? 0 : Align; c.x = bx + off; c.y = by + off;
                int M(int v, int n, bool cl) => cl ? Mathf.Clamp(v, 0, n - 1) : ((v % n) + n) % n;
                for (int y = 0; y < boxes[i].h; y++) for (int x = 0; x < boxes[i].w; x++) px[(by + y) * W + bx + x] = c.px[M(y - off, c.h, c.clamp) * c.w + M(x - off, c.w, c.clamp)];
            }
            var (cx, cy) = best[cells.Count];
            for (int i = 0; i < cols.Count; i++) { int x0 = cx + i % (colW / 4) * 4, y0 = cy + i / (colW / 4) * 4; slot[cols[i]] = (x0, y0); for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) px[(y0 + y) * W + x0 + x] = cols[i]; }
            return px;
        }

        // ---- 点検 ----

        /// <summary>まとめた版と、まとめる前の Prefab を比べる：三角形ごとの、位置（1/10000）・法線・材質（絵に入れた物は、三角形の中の 3点の色とつや。色の差 2/255、つやの差 0.002 まで）と、影を描く三角形。返す値は、合わない三角形の数。</summary>
        public static int Diff(string kit, out string note)
        {
            var a = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(kit)); var b = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kit)); if (b == null) { note = kit + " まとめた版がない"; return 1; }
            var pics = new Dictionary<Texture, (Color32[] p, int w, int h)>();
            (Color32[] p, int w, int h) Pic(Texture t) { if (pics.TryGetValue(t, out var v)) return v; var f = new Texture2D(2, 2, TextureFormat.RGBA32, false); f.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(t))); v = (f.GetPixels32(), f.width, f.height); Object.DestroyImmediate(f); return pics[t] = v; }
            (Vector3 c, float s) At(Material m, Vector2 uv)
            {
                var bc = m.GetColor("_BaseColor").linear; float sm = m.GetFloat("_Smoothness"); var t = m.GetTexture("_BaseMap"); if (t == null) { var g0 = bc.gamma; return (new Vector3(g0.r, g0.g, g0.b) * 255f, sm); }
                var (p, w, h) = Pic(t); int I(float v, int n) => ((Mathf.FloorToInt(v * n) % n) + n) % n; var q = p[I(uv.y, h) * w + I(uv.x, w)]; var l = ((Color)q).linear; var g = new Color(l.r * bc.r, l.g * bc.g, l.b * bc.b).gamma;
                return (new Vector3(g.r, g.g, g.b) * 255f, m.IsKeywordEnabled("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A") ? sm * q.a / 255f : sm);
            }
            // 三角形を、位置と法線の鍵ごとに、色（3点）と材質の名前で持つ。見える物と、影を描く物を分ける
            (Dictionary<string, List<(Material m, Vector2[] uv)>> see, Dictionary<string, int> cast) Read(GameObject go)
            {
                var see = new Dictionary<string, List<(Material, Vector2[])>>(); var cast = new Dictionary<string, int>(); var inv = go.transform.worldToLocalMatrix;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh; var mx = inv * r.transform.localToWorldMatrix; var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var nm = mx.inverse.transpose;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3)
                        {
                            string K(int j) { var p = mx.MultiplyPoint3x4(v[t[i + j]]); var q = nm.MultiplyVector(n[t[i + j]]).normalized; return $"{Mathf.RoundToInt(p.x * 1e4f)},{Mathf.RoundToInt(p.y * 1e4f)},{Mathf.RoundToInt(p.z * 1e4f)},{Mathf.RoundToInt(q.x * 50f)},{Mathf.RoundToInt(q.y * 50f)},{Mathf.RoundToInt(q.z * 50f)}"; }
                            string k = K(0) + "/" + K(1) + "/" + K(2);
                            if (r.shadowCastingMode != ShadowCastingMode.Off) { cast.TryGetValue(k, out int c); cast[k] = c + 1; }
                            if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                            if (!see.TryGetValue(k, out var l)) see[k] = l = new List<(Material, Vector2[])>(); l.Add((r.sharedMaterials[s], uv.Length == 0 ? new Vector2[3] : new[] { uv[t[i]], uv[t[i + 1]], uv[t[i + 2]] }));
                        }
                    }
                }
                return (see, cast);
            }
            bool Same((Material m, Vector2[] uv) x, (Material m, Vector2[] uv) y)
            {
                if (x.m == y.m) return Enumerable.Range(0, 3).All(i => (x.uv[i] - y.uv[i]).sqrMagnitude < 1e-8f);
                if (!Fits(x.m) || y.m.name != "M_" + kit + Suffix) return false;
                foreach (var w in new[] { new Vector3(0.34f, 0.33f, 0.33f), new Vector3(0.61f, 0.21f, 0.18f), new Vector3(0.17f, 0.22f, 0.61f) })
                {
                    Vector2 U(Vector2[] u) => u[0] * w.x + u[1] * w.y + u[2] * w.z; var t = x.m.GetTexture("_BaseMap");
                    // 画素の境目に近い点は、丸めで隣の画素になるので、比べない
                    if (t != null) { var q = Vector2.Scale(U(x.uv), new Vector2(t.width, t.height)); if (Mathf.Abs(q.x - Mathf.Round(q.x)) < 0.02f || Mathf.Abs(q.y - Mathf.Round(q.y)) < 0.02f) continue; }
                    var a1 = At(x.m, U(x.uv)); var b1 = At(y.m, U(y.uv)); var d = a1.c - b1.c; if (Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z))) > 2f || Mathf.Abs(a1.s - b1.s) > 0.002f) return false;
                }
                return true;
            }
            var A = Read(a); var B = Read(b); int bad = 0, total = 0;
            foreach (var (k, l) in A.see) { total += l.Count; var o = B.see.TryGetValue(k, out var bl) ? bl.ToList() : new List<(Material, Vector2[])>(); foreach (var x in l) { int i = o.FindIndex(y => Same(x, y)); if (i < 0) bad++; else o.RemoveAt(i); } bad += o.Count; }
            bad += B.see.Where(k => !A.see.ContainsKey(k.Key)).Sum(k => k.Value.Count);
            int sh = A.cast.Keys.Union(B.cast.Keys).Sum(k => Mathf.Abs((A.cast.TryGetValue(k, out int p) ? p : 0) - (B.cast.TryGetValue(k, out int q) ? q : 0)));
            note = $"{kit} 三角形 {total}・違い {bad}・影の違い {sh}"; return bad + sh;
        }

        static void Folder(string f) { if (AssetDatabase.IsValidFolder(f)) return; Folder(Path.GetDirectoryName(f).Replace('\\', '/')); AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f)); }

        static Texture2D Texture(string name, Color32[] px, int w, int h, bool save)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, mipMapBias = PixelTextureImporter.MipBias }; t.SetPixels32(px); t.Apply(true); if (!save) return t;
            Folder(TexFolder); string path = $"{TexFolder}/{name}.png"; var png = t.EncodeToPNG(); Object.DestroyImmediate(t);
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png)) { File.WriteAllBytes(path, png); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Mat(string name, Material like, Texture2D tex, float smooth, bool save)
        {
            Material m = null; string path = $"{MatFolder}/{name}.mat"; if (save) { Folder(MatFolder); m = AssetDatabase.LoadAssetAtPath<Material>(path); }
            bool isNew = m == null; if (isNew) m = new Material(like); else m.CopyPropertiesFromMaterial(like); m.name = name;
            m.SetTexture("_BaseMap", tex); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex); m.SetColor("_BaseColor", Color.white); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_SmoothnessTextureChannel", 1f); CoreUtils.SetKeyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", true); UnityEditor.BaseShaderGUI.SetupMaterialBlendMode(m);
            if (save) { if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); } return m;
        }

        static Mesh SaveMesh(Mesh made, string path)
        {
            Folder(MeshFolder); var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old == null) { AssetDatabase.CreateAsset(made, path); return made; }
            // 読み込み済みのメッシュは、中身を入れ直す（丸ごと写すと、描画に古い形が残ることがある）
            old.Clear(); old.indexFormat = made.indexFormat; old.SetVertices(made.vertices); old.SetNormals(made.normals); if (made.HasVertexAttribute(VertexAttribute.Tangent)) old.SetTangents(made.tangents); old.SetUVs(0, made.uv);
            old.subMeshCount = made.subMeshCount; for (int s = 0; s < made.subMeshCount; s++) old.SetTriangles(made.GetTriangles(s), s, false); old.RecalculateBounds(); old.UploadMeshData(false); EditorUtility.SetDirty(old); Object.DestroyImmediate(made); return old;
        }

        static (Mesh mesh, Material[] mats) Join(List<Src> list, Func<Material, Material> to, Func<Material, Vector2, Vector2, Vector2> uvTo)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tg = new List<Vector4>(); var uv = new List<Vector2>(); var mats = new List<Material>(); var tris = new List<List<int>>(); bool anyTan = false;
            foreach (var s in list)
            {
                var om = to(s.mat); int k = mats.IndexOf(om); if (k < 0) { k = mats.Count; mats.Add(om); tris.Add(new List<int>()); }
                var mv = s.mesh.vertices; var mn = s.mesh.normals; var mu = s.mesh.uv; var mt = s.mesh.tangents; bool bump = om.IsKeywordEnabled("_NORMALMAP"); if (bump && mt.Length == 0) throw new InvalidOperationException("接線がない: " + s.mesh.name); anyTan |= bump;
                if (s.m.determinant <= 0f) throw new InvalidOperationException("裏返しの部品: " + s.mesh.name); var nm = s.m.inverse.transpose; var map = new Dictionary<(int, Vector2), int>(); var t = s.mesh.GetTriangles(s.sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var o = mu.Length == 0 ? Vector2.zero : BaseTile(mu[t[i]], mu[t[i + 1]], mu[t[i + 2]]);
                    for (int j = 0; j < 3; j++)
                    {
                        int q = t[i + j]; var u = uvTo(s.mat, mu.Length == 0 ? Vector2.zero : mu[q], o);
                        if (!map.TryGetValue((q, u), out int d))
                        {
                            map[(q, u)] = d = v.Count; v.Add(s.m.MultiplyPoint3x4(mv[q])); n.Add(nm.MultiplyVector(mn[q]).normalized); uv.Add(u);
                            if (mt.Length > 0) { var a = s.m.MultiplyVector(mt[q]).normalized; tg.Add(new Vector4(a.x, a.y, a.z, mt[q].w)); } else tg.Add(new Vector4(1, 0, 0, 1));
                        }
                        tris[k].Add(d);
                    }
                }
            }
            var m = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); if (anyTan) m.SetTangents(tg); m.SetUVs(0, uv); m.subMeshCount = mats.Count; for (int s = 0; s < mats.Count; s++) m.SetTriangles(tris[s], s, false); m.RecalculateBounds();
            return (m, mats.ToArray());
        }
    }
}
