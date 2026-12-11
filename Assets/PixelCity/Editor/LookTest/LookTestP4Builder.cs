using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// P4：絵の側で、ドット絵らしくする候補（見た目の上限テスト2 塊A の A-3）。標準の絵・マテリアル・Prefab は変えず、別の名前で作る。
    /// 対象：作り込みの見本（乗用車 Car01_Detail、街灯 StreetLamp01_Detail、自動販売機 Vending01_Detail、モダンな家 House04_Detail）と、カフェ Cafe01。
    /// ① 色の数を絞る：街全体（StandardTown に置いた物の絵 × マテリアルの色）から、共通の色の表を作る（k平均、種は固定）。
    ///    色の数は2通り（A＝48色、B＝24色）。絵（絵 × マテリアルの色）の各ドットを、表のいちばん近い色に置き換える（点の並び＝ディザはしない）。
    ///    これで、絵の中の上下の明暗（車の塗装など）は、表の色の段になる（③ 明暗の変わり目を段にする）。
    /// ② 面の縁に1ドットの線：形の「折れた縁」（となりの面との角度が35°より大きい縁）と、形の端の縁に、面の上へ1ドット幅の板を足す。
    ///    上を向いた面（法線の上向きの成分が0.5より大きい）の、外へ折れた縁は明るい線、それ以外は暗い線。色は、その面の絵の平均の色から作り、表の色に寄せる。
    /// 結果：Prefabs/LookTest/（元の名前）_P4A・_P4B、絵は Art/Textures/LookTest/、マテリアルは Materials/LookTest/。
    /// 試験用のシーンでは、元の物（赤い乗用車、街灯、自動販売機、モダンな家、カフェ）と、同じ位置に置いた P4 の物の表示を入れ替える。
    /// </summary>
    public static partial class LookTestP4Builder
    {
        public const string TexFolder = PixelAssetUtil.TextureFolder + "/LookTest";
        public const string MatFolder = PixelAssetUtil.MaterialFolder + "/LookTest";
        public const string PrefabFolder = PixelAssetUtil.PrefabFolder + "/LookTest";
        public const string MeshFolder = PixelAssetUtil.ModelFolder + "/LookTest";
        public static readonly int[] PaletteSizes = { 48, 24 };
        public static readonly string[] Variants = { "P4A", "P4B" };
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        const float HardAngle = 35f;

        /// <summary>入れ替える物：シーンの元の Prefab → P4 の元にする Prefab。</summary>
        public static readonly (string scene, string source)[] Targets =
        {
            ("Car01_Red", "Car01_Detail"),
            ("StreetLamp01", "StreetLamp01_Detail"),
            ("Vending01", "Vending01_Detail"),
            ("House04", "House04_Detail"),
            ("Cafe01", "Cafe01"),
        };

        [MenuItem("PixelCity/見た目の上限テスト2/P4 の絵と Prefab を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>();
            foreach (var f in new[] { TexFolder, MatFolder, PrefabFolder, MeshFolder }) LookTestSceneBuilder.EnsureFolder(f);
            var palettes = BuildPalettes(log);
            for (int v = 0; v < Variants.Length; v++)
                foreach (var t in Targets.Select(x => x.source).Distinct())
                    log.Add(MakeVariant(t, Variants[v], palettes[v]));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ---- ① 色の表 ----
        public static string PalettePath(int v) => $"{TexFolder}/palette_{Variants[v]}_{PaletteSizes[v]}.png";

        /// <summary>StandardTown（試験用のシーンでもよい）に置いた物の、絵 × 色を集めて、色の表を2つ作る。表は PNG（1色1ドット、横に並べる）にも書く。</summary>
        static List<Color32[]> BuildPalettes(List<string> log)
        {
            var samples = new List<Vector3>();
            var rng = new System.Random(12345);
            var seen = new HashSet<(Texture, Color)>();
            int materials = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (r is ParticleSystemRenderer) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_BaseMap")) continue;
                    var tex = m.GetTexture("_BaseMap") as Texture2D;
                    var col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    if (!seen.Add((tex, col))) continue;
                    materials++;
                    var px = ReadPixels(tex);
                    // 絵ごとに同じ重み（最大 2,048 点）
                    int n = Mathf.Min(2048, px.Length);
                    for (int i = 0; i < n; i++)
                    {
                        var c = px.Length <= 2048 ? px[i] : px[rng.Next(px.Length)];
                        if (c.a < 128) continue;
                        samples.Add(Mul(c, col));
                    }
                }
            }
            log.Add($"色の表の材料：絵と色の組 {materials}、点 {samples.Count}");
            var list = new List<Color32[]>();
            for (int v = 0; v < PaletteSizes.Length; v++)
            {
                var pal = KMeans(samples, PaletteSizes[v], 7 + v);
                list.Add(pal);
                var tex = new Texture2D(pal.Length, 1, TextureFormat.RGBA32, false);
                tex.SetPixels32(pal); tex.Apply();
                File.WriteAllBytes(PalettePath(v), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(PalettePath(v));
                log.Add($"色の表 {Variants[v]}：{pal.Length}色 → {PalettePath(v)}");
            }
            return list;
        }

        static Vector3 Mul(Color32 c, Color col) => new Vector3(c.r * col.r, c.g * col.g, c.b * col.b);

        /// <summary>絵の画素（読み込みの設定に関係なく、元の PNG から読む）。絵が無ければ白1点。</summary>
        public static Color32[] ReadPixels(Texture2D tex)
        {
            if (tex == null) return new[] { new Color32(255, 255, 255, 255) };
            string path = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new[] { new Color32(255, 255, 255, 255) };
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            var px = t.GetPixels32();
            Object.DestroyImmediate(t);
            return px;
        }

        /// <summary>k平均（RGB、sRGB の値のまま。始めの点は k-means++、種は固定、20回）。</summary>
        static Color32[] KMeans(List<Vector3> s, int k, int seed)
        {
            var rng = new System.Random(seed);
            var centers = new List<Vector3> { s[rng.Next(s.Count)] };
            var d2 = new float[s.Count];
            while (centers.Count < k)
            {
                double total = 0;
                for (int i = 0; i < s.Count; i++) { float best = float.MaxValue; foreach (var c in centers) best = Mathf.Min(best, (s[i] - c).sqrMagnitude); d2[i] = best; total += best; }
                double pick = rng.NextDouble() * total, acc = 0; int idx = 0;
                for (; idx < s.Count - 1; idx++) { acc += d2[idx]; if (acc >= pick) break; }
                centers.Add(s[idx]);
            }
            var assign = new int[s.Count];
            for (int it = 0; it < 20; it++)
            {
                var sum = new Vector3[k]; var cnt = new int[k];
                for (int i = 0; i < s.Count; i++)
                {
                    int bi = 0; float bd = float.MaxValue;
                    for (int c = 0; c < k; c++) { float d = (s[i] - centers[c]).sqrMagnitude; if (d < bd) { bd = d; bi = c; } }
                    assign[i] = bi; sum[bi] += s[i]; cnt[bi]++;
                }
                for (int c = 0; c < k; c++) if (cnt[c] > 0) centers[c] = sum[c] / cnt[c];
            }
            return centers.OrderBy(c => 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z)
                .Select(c => new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(c.x), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(c.y), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(c.z), 0, 255), 255)).ToArray();
        }

        /// <summary>表のいちばん近い色（明るさの差を重く見る：明るさの段を保つため）。</summary>
        public static Color32 Nearest(Color32[] pal, Vector3 c)
        {
            float lc = 0.2126f * c.x + 0.7152f * c.y + 0.0722f * c.z;
            int bi = 0; float bd = float.MaxValue;
            for (int i = 0; i < pal.Length; i++)
            {
                var p = pal[i];
                float dr = p.r - c.x, dg = p.g - c.y, db = p.b - c.z;
                float dl = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b - lc;
                float d = dr * dr + dg * dg + db * db + 2f * dl * dl;
                if (d < bd) { bd = d; bi = i; }
            }
            return pal[bi];
        }

        // ---- P4 の Prefab ----
        static readonly Dictionary<(string, Texture, Color), (Texture2D tex, Vector3 avg)> _texCache = new Dictionary<(string, Texture, Color), (Texture2D, Vector3)>();

        static string MakeVariant(string sourceName, string variant, Color32[] pal)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{sourceName}.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = $"{sourceName}_{variant}";
            int mats = 0, lines = 0;
            try
            {
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.gameObject.name == "縁の線") continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    var srcMats = mr.sharedMaterials;
                    var avgs = new Vector3[srcMats.Length];
                    var next = new Material[srcMats.Length];
                    for (int i = 0; i < srcMats.Length; i++) { (next[i], avgs[i]) = Quantized(srcMats[i], variant, pal); mats++; }
                    mr.sharedMaterials = next;
                    if (mf == null || mf.sharedMesh == null) continue;
                    var edge = EdgeLines(mf.sharedMesh, avgs, pal, variant, out int count);
                    if (edge.mesh == null) continue;
                    lines += count;
                    string meshPath = $"{MeshFolder}/{sourceName}_{variant}_{Sanitize(mr.gameObject.name)}_{mf.sharedMesh.name}_Edges.asset";
                    var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (saved == null) { AssetDatabase.CreateAsset(edge.mesh, meshPath); saved = edge.mesh; }
                    else { saved.Clear(); EditorUtility.CopySerialized(edge.mesh, saved); Object.DestroyImmediate(edge.mesh); }
                    var child = new GameObject("縁の線");
                    child.transform.SetParent(mr.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = saved;
                    var cr = child.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = edge.materials;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                string path = $"{PrefabFolder}/{sourceName}_{variant}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                return $"{path}（マテリアル {mats}、縁の線 {lines}本）";
            }
            finally { Object.DestroyImmediate(go); }
        }

        static string Sanitize(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        /// <summary>マテリアルの複製：絵 × 色を、表の色に置き換えた絵にし、色は白にする。返り値の avg は、置き換えた絵の平均の色（0〜255）。</summary>
        static (Material, Vector3) Quantized(Material m, string variant, Color32[] pal)
        {
            if (m == null) return (null, Vector3.one * 128f);
            string path = $"{MatFolder}/{m.name}_{variant}.mat";
            var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (copy == null) { copy = new Material(m); AssetDatabase.CreateAsset(copy, path); }
            else { copy.shader = m.shader; copy.CopyPropertiesFromMaterial(m); }
            Vector3 avg;
            if (!m.HasProperty("_BaseMap")) return (copy, Vector3.one * 128f);
            var tex = m.GetTexture("_BaseMap") as Texture2D;
            var col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            if (tex == null)
            {
                var c = Nearest(pal, Mul(new Color32(255, 255, 255, 255), col));
                copy.SetColor("_BaseColor", new Color(c.r / 255f, c.g / 255f, c.b / 255f, col.a));
                avg = new Vector3(c.r, c.g, c.b);
            }
            else
            {
                var q = QuantizedTexture(tex, col, variant, pal);
                copy.SetTexture("_BaseMap", q.tex);
                if (copy.HasProperty("_MainTex")) copy.SetTexture("_MainTex", q.tex);
                copy.SetColor("_BaseColor", new Color(1f, 1f, 1f, col.a));
                avg = q.avg;
            }
            EditorUtility.SetDirty(copy);
            return (copy, avg);
        }

        static (Texture2D tex, Vector3 avg) QuantizedTexture(Texture2D tex, Color col, string variant, Color32[] pal)
        {
            if (_texCache.TryGetValue((variant, tex, col), out var hit) && hit.tex != null) return hit;
            var px = ReadPixels(tex);
            var srcPath = AssetDatabase.GetAssetPath(tex);
            var probe = new Texture2D(2, 2); probe.LoadImage(File.ReadAllBytes(srcPath)); int w = probe.width, h = probe.height; Object.DestroyImmediate(probe);
            var outPx = new Color32[px.Length];
            Vector3 sum = Vector3.zero; int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a < 8) { outPx[i] = c; continue; }
                var q = Nearest(pal, Mul(c, col));
                outPx[i] = new Color32(q.r, q.g, q.b, c.a);
                if (c.a >= 128) { sum += new Vector3(q.r, q.g, q.b); n++; }
            }
            string colorKey = ColorUtility.ToHtmlStringRGB(col);
            string outPath = $"{TexFolder}/{Path.GetFileNameWithoutExtension(srcPath)}_{colorKey}_{variant}.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(outPx); t.Apply();
            File.WriteAllBytes(outPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            // 読み込みの設定は、元の絵と同じにする（拡大のしかた、繰り返し、Mip、Mip Bias）
            var si = (TextureImporter)AssetImporter.GetAtPath(srcPath);
            var di = (TextureImporter)AssetImporter.GetAtPath(outPath);
            var settings = new TextureImporterSettings();
            si.ReadTextureSettings(settings);
            di.SetTextureSettings(settings);
            di.textureCompression = si.textureCompression;
            di.SaveAndReimport();
            var result = (AssetDatabase.LoadAssetAtPath<Texture2D>(outPath), n > 0 ? sum / n : Vector3.one * 128f);
            _texCache[(variant, tex, col)] = result;
            return result;
        }

        // ---- ② 面の縁の線 ----
        struct Tri { public int sub; public Vector3 a, b, c, n; }

        /// <summary>縁の線1本の情報（2026-12-11 作り込みの見本：線を部分的に入れるときの選び方に使う）。other は、となりの面の向き（境界の縁は zero）。</summary>
        public struct EdgeInfo { public Vector3 p0, p1, face, other; public bool boundary, convex, light; }

        public static (Mesh mesh, Material[] materials) EdgeLines(Mesh src, Vector3[] avgs, Color32[] pal, string variant, out int count, float width = Dot, System.Func<EdgeInfo, bool> keep = null)
        {
            count = 0;
            var v = src.vertices;
            var tris = new List<Tri>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    if (n.sqrMagnitude < 1e-14f) continue;
                    tris.Add(new Tri { sub = s, a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], n = n.normalized });
                }
            }
            // 縁ごとに、となりの三角形を集める（位置を 1/4096 に丸めて同じ点とみなす）
            var edges = new Dictionary<(Vector3Int, Vector3Int), List<int>>();
            Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 4096f), Mathf.RoundToInt(p.y * 4096f), Mathf.RoundToInt(p.z * 4096f));
            (Vector3Int, Vector3Int) EK(Vector3 p, Vector3 q) { var a = K(p); var b = K(q); return Less(a, b) ? (a, b) : (b, a); }
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i];
                foreach (var (p, q) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) })
                {
                    var key = EK(p, q);
                    if (!edges.TryGetValue(key, out var l)) edges[key] = l = new List<int>();
                    l.Add(i);
                }
            }
            // 材料ごとに、暗い線と明るい線のサブメッシュ
            int subs = src.subMeshCount;
            var verts = new List<Vector3>(); var norms = new List<Vector3>();
            var lineTris = new List<int>[subs * 2];
            for (int i = 0; i < lineTris.Length; i++) lineTris[i] = new List<int>();
            float cosHard = Mathf.Cos(HardAngle * Mathf.Deg2Rad);
            foreach (var kv in edges)
            {
                var list = kv.Value;
                var t0 = tris[list[0]];
                // 縁の両端（元の三角形の頂点の位置）
                Vector3 p0 = Vector3.zero, p1 = Vector3.zero; bool got = false;
                foreach (var (p, q) in new[] { (t0.a, t0.b), (t0.b, t0.c), (t0.c, t0.a) }) if (EK(p, q).Equals(kv.Key)) { p0 = p; p1 = q; got = true; break; }
                if (!got || (p1 - p0).sqrMagnitude < (Dot * 0.5f) * (Dot * 0.5f)) continue;
                if (list.Count == 1)
                {
                    if (keep != null && !keep(new EdgeInfo { p0 = p0, p1 = p1, face = t0.n, boundary = true })) continue;
                    AddLine(t0, p0, p1, false, verts, norms, lineTris, width); count++; continue;
                }
                // となりの三角形のうち、向きがいちばん違う物と比べる
                for (int a = 0; a < list.Count; a++)
                {
                    var ta = tris[list[a]];
                    int worst = -1; float worstDot = 2f;
                    for (int b = 0; b < list.Count; b++) { if (b == a) continue; float d = Vector3.Dot(ta.n, tris[list[b]].n); if (d < worstDot) { worstDot = d; worst = b; } }
                    if (worst < 0 || worstDot > cosHard) continue;
                    var tb = tris[list[worst]];
                    var cb = (tb.a + tb.b + tb.c) / 3f;
                    bool convex = Vector3.Dot(ta.n, cb - (p0 + p1) * 0.5f) < 0f;
                    bool light = convex && ta.n.y > 0.5f && tb.n.y < ta.n.y;
                    if (keep != null && !keep(new EdgeInfo { p0 = p0, p1 = p1, face = ta.n, other = tb.n, convex = convex, light = light })) continue;
                    AddLine(ta, p0, p1, light, verts, norms, lineTris, width);
                    count++;
                }
            }
            if (verts.Count == 0) return (null, null);
            var mesh = new Mesh { name = src.name + "_Edges" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(norms);
            var used = Enumerable.Range(0, lineTris.Length).Where(i => lineTris[i].Count > 0).ToList();
            mesh.subMeshCount = used.Count;
            var mats = new Material[used.Count];
            for (int k = 0; k < used.Count; k++)
            {
                int i = used[k];
                mesh.SetTriangles(lineTris[i], k);
                int sub = i / 2; bool light = i % 2 == 1;
                var avg = sub < avgs.Length ? avgs[sub] : Vector3.one * 128f;
                var target = light ? Vector3.Lerp(avg, new Vector3(255f, 248f, 235f), 0.4f) : avg * 0.4f;
                // 2026-12-08 光の反映と街角の作り込み 塊B：色の表なし（pal＝null）なら、求めた色のまま
                mats[k] = LineMaterial(pal != null ? Nearest(pal, target) : new Color32((byte)Mathf.Clamp(target.x, 0f, 255f), (byte)Mathf.Clamp(target.y, 0f, 255f), (byte)Mathf.Clamp(target.z, 0f, 255f), 255), variant);
            }
            mesh.RecalculateBounds();
            return (mesh, mats);
        }

        static bool Less(Vector3Int a, Vector3Int b) => a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;

        static void AddLine(Tri t, Vector3 p0, Vector3 p1, bool light, List<Vector3> verts, List<Vector3> norms, List<int>[] lineTris, float width = Dot)
        {
            var e = p1 - p0;
            var d = Vector3.Cross(t.n, e).normalized;
            var third = (t.a + t.b + t.c) - p0 - p1; // 縁に入っていない頂点
            if (Vector3.Dot(d, third - p0) < 0f) d = -d;
            var off = t.n * (Dot * 0.2f);
            int i0 = verts.Count;
            verts.Add(p0 + off); verts.Add(p1 + off); verts.Add(p1 + d * width + off); verts.Add(p0 + d * width + off);
            for (int k = 0; k < 4; k++) norms.Add(t.n);
            var list = lineTris[t.sub * 2 + (light ? 1 : 0)];
            // 面と同じ向きに巻く
            if (Vector3.Dot(Vector3.Cross(p1 - p0, d), t.n) > 0f) list.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
            else list.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
        }

        static readonly Dictionary<(Color32, string), Material> _lineMats = new Dictionary<(Color32, string), Material>();

        static Material LineMaterial(Color32 c, string variant)
        {
            if (_lineMats.TryGetValue((c, variant), out var hit) && hit != null) return hit;
            string path = $"{MatFolder}/M_Line_{ColorUtility.ToHtmlStringRGB(c)}_{variant}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f));
            m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            _lineMats[(c, variant)] = m;
            return m;
        }

        // ---- 試験用のシーンに置く ----
        public static void Attach(LookTestSwitcher sw, List<string> log)
        {
            var scene = sw.gameObject.scene;
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name.StartsWith("LookTest_P4")).ToList()) Object.DestroyImmediate(old);
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/Cafe01_{Variants[0]}.prefab") == null) { log.Add("P4 の Prefab がまだ無い（P4 は置かない）"); sw.p4Originals = new GameObject[0]; sw.p4Roots = new GameObject[0]; return; }
            var originals = new List<GameObject>();
            var roots = new List<GameObject>();
            foreach (var variant in Variants)
            {
                var root = new GameObject("LookTest_" + variant);
                SceneManagerMove(root, scene);
                roots.Add(root);
            }
            foreach (var parentName in new[] { "建物", "設備", "車" })
            {
                var parent = scene.GetRootGameObjects().FirstOrDefault(g => g.name == parentName);
                if (parent == null) continue;
                foreach (Transform t in parent.transform)
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    if (src == null) continue;
                    var target = Targets.FirstOrDefault(x => x.scene == src.name);
                    if (target.scene == null) continue;
                    originals.Add(t.gameObject);
                    for (int v = 0; v < Variants.Length; v++)
                    {
                        var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{target.source}_{Variants[v]}.prefab");
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(p, roots[v].transform);
                        inst.transform.SetPositionAndRotation(t.position, t.rotation);
                        inst.transform.localScale = t.lossyScale;
                        inst.name = t.name + "（" + Variants[v] + "）";
                    }
                }
            }
            foreach (var r in roots) r.SetActive(false);
            sw.p4Originals = originals.ToArray();
            sw.p4Roots = roots.ToArray();
            log.Add($"P4：入れ替える物 {originals.Count}（{string.Join("・", Targets.Select(x => x.scene))}）");
        }

        static void SceneManagerMove(GameObject go, UnityEngine.SceneManagement.Scene scene) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
    }
}
