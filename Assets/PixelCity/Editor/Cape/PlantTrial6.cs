using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using K = PixelCity.EditorTools.DensitySample.K;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し6 草木を、育つ過程の計算で作る）：見本のシーン。同じ崖の土台 2つに、同じ場所・同じ種類の草木を置く。左＝今の草木（岬と同じ物・同じ縮尺・同じ決まり）、右＝計算の草木（PlantGrow.cs）。
    /// 離れた所に、種の数字を変えた木（種類ごとに 3本）。岬のシーンと、今の草木（Prefab・材質・風の値）は、変えない。
    /// 割り付けは、人の背丈（54ドット）＝1。r＝画面の右、f＝奥。
    /// </summary>
    public static class PlantTrial6
    {
        const float D = P.D, Top = P.Mid, Low = 106f; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T6_Plants.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T6", Sheet = PixelAssetUtil.TextureFolder + "/Cape_T6/tree_clump_cape_t6.png"; public const int Seed = 6; public static readonly string[] Names = { "今の草木", "計算の草木", "種を変えた例" };
        /// <summary>上の草地（辺 0〜2 が、手前の崖）と、縁の少し下の棚（上の面の高さ Low）。</summary>
        static readonly Vector2[] Foot = { new Vector2(-4.0f, 0.55f), new Vector2(-1.3f, -0.25f), new Vector2(1.9f, 0.0f), new Vector2(4.0f, 0.95f), new Vector2(4.0f, 5.0f), new Vector2(-4.0f, 5.0f) }, Shelf = { new Vector2(-0.35f, -0.75f), new Vector2(1.75f, -0.62f), new Vector2(2.25f, 0.35f), new Vector2(-0.6f, 0.15f) };
        /// <summary>木（種類 0 広葉樹・1 花の咲く木・2 針葉樹、場所、背丈〔人の何倍〕）と、低木。左右で同じ。</summary>
        static readonly (int k, float r, float f, float h)[] Trees = { (2, -2.75f, 3.95f, 2.5f), (0, -0.95f, 3.05f, 1.9f), (1, 1.35f, 2.75f, 1.65f), (2, 3.05f, 3.95f, 2.1f) }; static readonly Vector3[] Shrubs = { new Vector3(-3.25f, 2.15f, .48f), new Vector3(2.75f, 1.75f, .45f), new Vector3(0.35f, 3.75f, .5f) };
        static readonly Vector2 Man = new Vector2(0.2f, 1.35f); public static Vector3 Off(int i) => P.R * (i * 40f);

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し6 計算の草木の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }

        // ---- 計算の草木 ----
        /// <summary>木の背丈と種類から、形を作る。</summary>
        public static PlantMesh Tree(PlantSheet s, int k, float h, int seed) { float H = h * P.Person; return k == 2 ? PlantGrow.Conifer(s, H, seed) : k == 1 ? PlantGrow.Tree(s, TreeRule.Blossom(H), seed) : k == 0 ? PlantGrow.Tree(s, TreeRule.Broad(H), seed) : PlantGrow.Tree(s, TreeRule.Shrub(H), seed); }
        public static readonly string[] Kind = { "広葉樹", "花の咲く木", "針葉樹", "低木" };

        /// <summary>土台の形を、線で調べる（一時の当たり判定。シーンには残さない）。場所は、ドット。</summary>
        sealed class Probe : IDisposable
        {
            readonly GameObject g; readonly MeshCollider c; public Probe(Mesh m) { g = new GameObject("一時") { hideFlags = HideFlags.HideAndDontSave }; c = g.AddComponent<MeshCollider>(); c.sharedMesh = m; }
            public float Y(Vector3 q) => c.Raycast(new Ray(new Vector3(q.x * D, 6f, q.z * D), Vector3.down), out var h, 12f) ? h.point.y / D : -99f;
            /// <summary>崖の面の、いちばん手前（a から外の向き o への、ドット）。</summary>
            public float Out(Vector3 a, Vector3 o, float y) { var q = new Vector3(a.x, y, a.z); return c.Raycast(new Ray((q + o * 260f) * D, -o), out var h, 400f * D) ? 260f - h.distance / D : 0f; }
            public void Dispose() => UnityEngine.Object.DestroyImmediate(g);
        }
        public sealed class Ground { public PlantMesh grass = new PlantMesh(), vine = new PlantMesh(); public int tufts, flowers, vines, ledge, hang; public readonly List<float> tall = new List<float>(); }

        /// <summary>草とつる。草は1株ずつ、場所と背丈を決める。つるは、縁から、岩の面に沿って下へ伸びる。</summary>
        static Ground Grow(PlantSheet s, Mesh rock, List<(Vector3 p, Vector3 n, float depth)> ledges, List<Vector2> feet, int seed)
        {
            var o = new Ground(); var g = new System.Random(seed); float R(float a, float b) => a + (float)g.NextDouble() * (b - a); float N(Vector2 q, float k, float d) => Mathf.PerlinNoise(q.x * k + d, q.y * k + d * 1.7f); using var pr = new Probe(rock);
            Color dry = new Color(1.22f, 1.14f, 0.86f), wet = new Color(0.80f, 0.98f, 0.86f), mid = new Color(1.02f, 1.06f, 0.92f); Color Tone(Vector2 q) { float t = N(q, 0.55f, 13f) * 0.7f + N(q, 1.9f, 5f) * 0.3f; return t < 0.5f ? Color.Lerp(wet, mid, t * 2f) : Color.Lerp(mid, dry, t * 2f - 1f); }
            void Tuft(PlantSheet.Pic pic, Vector3 at, Vector2 q, float bend, float light = 1f) { var c = Tone(q) * R(0.92f, 1.08f) * light; o.grass.Tuft(pic, at, c * new Color(0.62f, 0.70f, 0.66f), c, 1f, bend, R(0, 1), g.Next(2) == 0); o.tall.Add(pic.h); }
            // ---- 草 ----（まき方：5ドットほどの升目に、ずらして1株ずつ。背丈は、ゆるやかなむら＋縁と物の足もと）
            const float Cell = 5.0f; for (float x = -4.9f * P.Person; x < 4.9f * P.Person; x += Cell) for (float z = -1.9f * P.Person; z < 5.0f * P.Person; z += Cell)
            {
                var q = new Vector2(x + R(0, Cell), z + R(0, Cell)) / P.Person; var at = P.W(q) / D; float y = pr.Y(at); bool up = y > Top - 1.5f, low = !up && y > Low - 1.5f && y < Low + 1.5f; if (!up && !low) continue; at.y = y; if (!P.Inside(Foot, q) && q.y > 1.2f) continue;
                float edge = 99f; for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; foreach (float d in new[] { 5f, 10f }) if (pr.Y(at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d) < y - 6f) edge = Mathf.Min(edge, d); }
                float foot = feet.Count == 0 || low ? 9f : feet.Min(e => (e - q).magnitude), man = (q - Man).magnitude, tall = 0.55f * N(q, 0.8f, 21f) + 0.45f * N(q, 2.6f, 9f) + R(-0.16f, 0.16f); tall += edge < 6f ? 0.30f : edge < 11f ? 0.16f : 0f; tall += 0.32f * Mathf.Clamp01(1f - (foot - 0.10f) / 0.28f); tall -= 0.35f * Mathf.Clamp01(1f - (man - 0.15f) / 0.6f); if (low) tall += 0.08f;
                if (foot < 0.05f) continue; float fl = N(q, 1.15f, 41f); bool flower = fl > 0.56f && R(0, 1) < 0.34f || R(0, 1) < 0.022f; if (flower && man > 0.3f) { float hue = N(q, 0.6f, 71f); int v = R(0, 1) < 0.82f ? (hue < 0.46f ? g.Next(3) : hue < 0.60f ? 3 + g.Next(2) : 5 + g.Next(2)) : g.Next(8); var c = Color.Lerp(Color.white, Tone(q), 0.3f); o.grass.Tuft(s.flower[v], at, c * new Color(0.66f, 0.72f, 0.68f), c * 1.08f, 1f, 1.9f, R(0, 1), g.Next(2) == 0); o.flowers++; o.tall.Add(s.flower[v].h); continue; }
                if (tall < 0.52f) Tuft(s.grassS[g.Next(8)], at, q, 1.2f); else if (tall < 0.80f) Tuft(s.grassM[g.Next(8)], at, q, 2.3f); else Tuft(s.grassL[g.Next(8)], at, q, 3.8f, 0.96f); o.tufts++;
            }
            // ---- 縁から垂れる草と、つる ----
            var line = new List<(Vector3 a, Vector3 t, Vector3 o, float len, float top)>(); void Edges(Vector2[] poly, int from, int n, float top) { for (int i = from; i < from + n; i++) { Vector2 a = poly[i], c = poly[(i + 1) % poly.Length], t = (c - a).normalized; line.Add((P.W(a) / D, P.Dir(t), P.Dir(new Vector2(t.y, -t.x)), (c - a).magnitude * P.Person, top)); } } Edges(Foot, 0, 3, Top); Edges(Shelf, 0, 2, Low);
            int ei = 0; foreach (var (a, t, ou, len, top) in line)
            {
                float zone = R(0, 50); ei++; float Lip(float e) { float z = -30f; var b = a + t * e; for (float d = -4f; d < 74f; d += 2f) if (pr.Y(b + ou * d) > top - 1.5f) z = d; return z; }
                for (float e = R(1, 4); e < len; e += R(3.0f, 5.5f)) { float z = Lip(e); if (z < -20f) continue; var pic = R(0, 1) < 0.45f ? s.grassL[g.Next(8)] : s.grassM[g.Next(8)]; var b = a + t * e + Vector3.up * top; float l = pic.h; var side = t * R(-0.35f, 0.35f); var q3 = new[] { b + ou * (z - 2f), b + ou * (z + l * 0.24f) + side * l * 0.3f + Vector3.up * (l * R(0.02f, 0.16f)), b + ou * (z + l * R(0.42f, 0.55f)) + side * l * 0.7f + Vector3.down * (l * R(0.30f, 0.62f)) }; var c = Tone(new Vector2(Vector3.Dot(b, P.R), Vector3.Dot(b, P.F)) / P.Person) * R(0.86f, 1.02f); float ph = R(0, 1); o.vine.Strip(pic, q3, 0f, 2, i => ((ou * 0.7f + Vector3.up).normalized, c * (i == 0 ? 0.7f : 1f), 1f, new PlantMesh.Wind { limb = i == 0 ? 0f : i == 1 ? 0.8f : 2.2f, phase = ph, at = b, delay = 0.1f })); o.hang++; }
                for (float e = R(2, 9); e < len - 2f; e += R(7f, 15f))
                {
                    float w = Mathf.PerlinNoise(e * 0.016f + zone, ei * 3.7f); if (w < 0.36f) { e += 6f; continue; } float z = Lip(e); if (z < -20f) continue; int col = Mathf.PerlinNoise(e * 0.012f + zone + 9f, 2.2f) < 0.5f ? 2 : 3; float most = top - 12f, L = Mathf.Min(most, 24f + 150f * Mathf.Pow(R(0, 1), 1.7f) * Mathf.InverseLerp(0.30f, 0.62f, w)); Vine(a, t, ou, e, z, top, L, R(0, 1) < 0.55f ? col : g.Next(2), col, true, 0);
                }
            }
            void Vine(Vector3 a, Vector3 t, Vector3 ou, float e, float z, float top, float L, int pic, int col, bool lip, int depth)
            {
                // 1歩 6ドット。横へ、ゆっくり曲がりながら下りる。岩が出ていれば沿い、引っこんでいれば、そのまま下がる
                var q = new List<Vector3>(); float y = top + (lip ? 1f : 0f), turn = R(-0.25f, 0.25f), gone = 0f; if (lip) q.Add(a + t * e + ou * (z - 7f) + Vector3.up * (top + 2f)); q.Add(a + t * e + ou * (z + 1.5f) + Vector3.up * y); while (gone < L) { turn = Mathf.Clamp(turn + R(-0.22f, 0.22f) - turn * 0.12f, -0.6f, 0.6f); e += turn * 6f; y -= 6f * Mathf.Sqrt(1f - turn * turn * 0.6f); if (y < 7f) break; float f = pr.Out(a + t * e, ou, y) + 2.2f; z = Mathf.Max(f, z - 1.6f); if (z > f + 9f) z = Mathf.Lerp(z, f, 0.2f); q.Add(a + t * e + ou * z + Vector3.up * y); gone += 6f; if (depth < 2 && gone > 14f && L - gone > 16f && R(0, 1) < 0.11f) Vine(a, t, ou, e + R(-3, 3), z, y, (L - gone) * R(0.4f, 0.95f), R(0, 1) < 0.5f ? col : g.Next(2), col, false, depth + 1); }
                if (q.Count < 3) return; o.vines++; var p = s.vine[pic]; float all = 0; for (int i = 1; i < q.Count; i++) all += (q[i] - q[i - 1]).magnitude; var start = q[0]; float ph = R(0, 1), dl = R(0.05f, 0.35f), b0 = R(0.86f, 1.08f); var hue = new Color(R(0.94f, 1.06f), 1f, R(0.92f, 1.04f)); int n = q.Count; var nn = (ou + Vector3.up * 0.55f).normalized;
                PlantMesh.Wind W(float k) => new PlantMesh.Wind { limb = Mathf.Min(3.2f, all * 0.034f) * Mathf.Pow(k, 1.4f), leaf = 0.3f * k, phase = ph, at = start, delay = dl }; (Vector3, Color, float, PlantMesh.Wind) At(int i) { float k = i / (n - 1f); return (nn, hue * (b0 * Mathf.Lerp(1.06f, 0.84f, k)), Mathf.Lerp(1f, 0.8f, k), W(k)); }
                // 絵は、先の側を合わせる（つるの先は、いつも細い）。1枚より長いときは、もう1枚を上に継ぐ
                if (all <= p.h) o.vine.Strip(p, q, p.h - all, 1, At, g.Next(2) == 0); else { int cut = 0; float run = 0; while (run < all - p.h + 10f) { cut++; run += (q[cut] - q[cut - 1]).magnitude; } bool m = g.Next(2) == 0; o.vine.Strip(s.vine[g.Next(2)], q.Take(cut + 2).ToList(), 0f, 1, At, !m); int c0 = cut; o.vine.Strip(p, q.Skip(c0).ToList(), Mathf.Max(0f, p.h - (all - run)), 1, i => At(i + c0), m); }
                // 縁の葉のかたまりと、途中の花
                var fl = col == 2 ? s.vinePink : s.vineWhite; if (lip) o.vine.Card(R(0, 1) < 0.45f ? fl[g.Next(3)] : s.vineLeaf[g.Next(2)], q[1] + ou * 1.5f + Vector3.up * R(-1f, 3f), (ou + Vector3.up).normalized, hue * b0 * 1.05f, 1f, W(0.05f), 1, g.Next(2) == 0, 2.5f); for (int i = 2; i < n; i++) if (R(0, 1) < (i > n - 3 ? 0.10f : 0.17f)) o.vine.Card(R(0, 1) < 0.6f ? fl[g.Next(3)] : s.vineLeaf[g.Next(2)], q[i] + ou * 2f + t * R(-4f, 4f), nn, hue * b0, 0.95f, W(i / (n - 1f)), 1, g.Next(2) == 0, 2f);
            }
            // ---- 崖の岩の段 ----（今の草木と同じ割合 42%。草、葉のかたまり、短いつる）
            foreach (var l in ledges) { if (R(0, 1) > 0.42f) continue; o.ledge++; var at = l.p / D; var tan = Vector3.Cross(Vector3.up, l.n); var q = new Vector2(Vector3.Dot(at, P.R), Vector3.Dot(at, P.F)) / P.Person; int n = 2 + g.Next(3); for (int i = 0; i < n; i++) { var b = at + tan * R(-9f, 9f); Tuft(R(0, 1) < 0.5f ? s.grassM[g.Next(8)] : s.grassS[g.Next(8)], b, q, 1.8f, 0.92f); o.tufts++; } if (R(0, 1) < 0.5f) o.vine.Card(R(0, 1) < 0.5f ? s.vinePink[g.Next(3)] : s.vineLeaf[g.Next(2)], at + tan * R(-5f, 5f) + l.n * 2f + Vector3.up * 3f, (l.n + Vector3.up).normalized, Color.white, 0.95f, new PlantMesh.Wind { limb = 0.5f, phase = R(0, 1), at = at }, 1, g.Next(2) == 0, 2.5f); if (R(0, 1) < 0.35f && at.y > 40f) Vine(at - l.n * 0f, tan, l.n, 0f, l.depth * 0.5f, at.y, R(18f, 46f), g.Next(4), g.Next(2) + 2, false, 1); }
            return o;
        }

        // ---- シーン ----
        public static Material Mat()
        {
            string p = PixelAssetUtil.MaterialFolder + "/Cape_T6/M_Cape_T6_Plant.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var sh = Shader.Find("PixelCity/PlantGrow") ?? throw new InvalidOperationException("シェーダーがない"); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet) ?? throw new InvalidOperationException("絵がない")); EditorUtility.SetDirty(m); return m;
        }
        static string Scene()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); DetailHouse.Folders(); string log = ""; foreach (var f in new[] { Folder, PixelAssetUtil.MaterialFolder + "/Cape_T6" }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path.GetDirectoryName(f).Replace('\\', '/'), Path.GetFileName(f)); AssetDatabase.ImportAsset(Sheet);
            Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat") ?? throw new InvalidOperationException("材質がない：" + n); Material rock = Load("Cape1/M_Cape_Rock"), grass = Load("M_Grass"), fringe = Load("Cape1/M_Cape_Fringe"), wood = Load("Cape1/M_Cape_Wood"), sea = Load("M_Sea_SeaWater"), plant = Mat(); var gs = PixelAssetUtil.UvScaleFor(grass); var st = DetailHouse.Open(ScenePath);
            GameObject Put(Transform root, string name, Mesh m, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; } Mesh Keep(PixelMeshBuilder b, string n) => PixelAssetUtil.SaveMesh(b, $"{Folder}/{n}_Mesh.asset");
            { var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(sea)); const float E = 220f; b.AddRect(0, new Vector3(-E, 0, -E), Vector3.right * 2 * E, Vector3.forward * 2 * E, new Vector2(-E, -E), Vector3.up); Put(null, "海の面", Keep(b, "海の面"), new[] { sea }, false); }
            // ---- 土台（左右で同じ形）----
            var c = new CapeCliff(20261226, gs); c.Around(Foot, Top, _ => P.RockFoot, new HashSet<int> { 3, 4, 5 }, 20f, 0.05f, new Dictionary<int, float>()); int own = c.ledges.Count; c.Around(Shelf, Low, _ => P.RockFoot, new HashSet<int> { 2, 3 }, 8f, 0.05f, new Dictionary<int, float>()); var cliff = Keep(c.b, "崖"); Mesh land, back, fence;
            { var b = new PixelMeshBuilder(1); b.SetUvScale(0, gs); foreach (var (poly, y) in new[] { (Foot, Top), (Shelf, Low) }) foreach (var (p, q, r) in P.Tris(poly)) { Vector3 A = P.W(poly[p], y), B = P.W(poly[q], y), C = P.W(poly[r], y); b.AddTriangle(0, A, B, C, new Vector2(A.x, A.z), new Vector2(B.x, B.z), new Vector2(C.x, C.z), Vector3.up); } land = Keep(b, "上の草地"); }
            { var w = new CapeCliff(3, gs); for (int e = 3; e < 6; e++) { Vector2 a = Foot[e], d = Foot[(e + 1) % 6], t = (d - a).normalized; w.Wall(a, d, Top, -6f, new Vector2(t.y, -t.x)); } w.b.KeepUsed(new[] { rock, grass, fringe }); back = Keep(w.b, "うしろの壁"); }
            var posts = new List<Vector2>(); { var k = new Dan2Kit(wood); var rng = new System.Random(3); float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector2 f0 = new Vector2(-3.75f, 0.82f), f1 = P.Inset(Foot, 1, 0.22f); Vector3 A = P.W(f0, Top), C = P.W(f1, Top); int n = Mathf.RoundToInt((C - A).magnitude / D / 27f); var yaw = Quaternion.LookRotation((C - A).normalized); for (int j = 0; j <= n; j++) { posts.Add(Vector2.Lerp(f0, f1, j / (float)n)); k.b.SetTransform(Matrix4x4.TRS(Vector3.Lerp(A, C, j / (float)n), yaw * Quaternion.Euler(0, Rn(-6, 6), 0), Vector3.one)); k.Box(0, new Vector3(-2.7f, -3f, -2.7f) * D, new Vector3(2.7f, 17f + Rn(-1f, 1.5f), 2.7f) * D); } k.b.SetTransform(null); foreach (float h in new[] { 7f, 13f }) for (int j = 0; j < n; j++) k.Beam(0, Vector3.Lerp(A, C, j / (float)n) + Vector3.up * ((h + Rn(-0.7f, 0.7f)) * D), Vector3.Lerp(A, C, (j + 1f) / n) + Vector3.up * ((h + Rn(-0.7f, 0.7f)) * D), 3f * D, 3.8f * D); fence = Keep(k.b, "木の柵"); }
            Transform Base(int i) { var root = new GameObject(Names[i]).transform; root.position = Off(i); Put(root, "上の草地", land, new[] { grass }); Put(root, "うしろの壁", back, new[] { rock }); Put(root, "木の柵", fence, new[] { wood }); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_Woman_A.prefab")); g.transform.SetParent(root, false); g.transform.localPosition = P.W(Man, Top); g.transform.rotation = Quaternion.Euler(0, P.Yaw + 180f, 0); return root; }
            // ---- 左：今の草木（岬と同じ Prefab・縮尺・まき方。CapeBuilder の「草木」と同じ数字）----
            var t0 = sw.Elapsed.TotalSeconds;
            {
                var root = Base(0); Put(root, "崖", cliff, new[] { rock, grass, fringe }); var rng = new System.Random(20261226); float Rn(float a, float b) => a + (float)rng.NextDouble() * (b - a); var pf = new[] { ("Tree01", 229.4f), ("BlossomTree01", 165.9f), ("Conifer01", 274.9f), ("Shrub01", 43f) }; var plants = new GameObject("草木").transform; plants.SetParent(root, false);
                void Pf(int k, float r, float f, float h) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf[k].Item1}.prefab")); g.name = Kind[k]; g.transform.SetParent(plants, false); g.transform.localPosition = P.W(r, f, Top); g.transform.rotation = Quaternion.Euler(0, Rn(0, 360), 0); g.transform.localScale = Vector3.one * (h * P.Person / pf[k].Item2); } foreach (var (k, r, f, h) in Trees) Pf(k, r, f, h); foreach (var q in Shrubs) Pf(3, q.x, q.y, q.z);
                var cards = new List<(Vector3 p, K k, int v, float s, bool m)>(); void Card(Vector3 p, K k, float s) => cards.Add((p + Off(0), k, rng.Next(4), s, rng.Next(2) == 0)); float Noise(Vector2 p, float s, float d) => Mathf.PerlinNoise(p.x * s + d, p.y * s + d * 1.7f); bool Hit(Vector2 q) => Trees.Any(u => (new Vector2(u.r, u.f) - q).magnitude < 0.42f * 0.6f) || Shrubs.Any(u => (new Vector2(u.x, u.y) - q).magnitude < 0.3f * 0.6f) || (Man - q).magnitude < 0.3f * 0.6f;
                int tries = Mathf.RoundToInt(8f * 5.25f * 40f); for (int i = 0; i < tries; i++) { var q = new Vector2(Rn(-4f, 4f), Rn(-0.25f, 5f)); if (!P.Inside(Foot, q) || Rn(0, 1) > 0.30f || Hit(q)) continue; float n = Noise(q, 0.7f, 31f), m1 = Noise(q, 0.9f, 77f); double e = rng.NextDouble(); var fl = m1 > 0.5f ? K.Flower2 : K.Flower; var at = P.W(q, Top); if (n > 0.52f && e < 0.7) Card(at, fl, Rn(0.8f, 1f)); else if (e < 0.04) Card(at, K.White, 0.5f); else if (e < 0.13) Card(at, K.Fern, 0.45f); else if (e < 0.5) Card(at, fl, Rn(0.75f, 0.95f)); else Card(at, K.Tuft, Rn(0.4f, 0.52f)); }
                foreach (var l in c.ledges) { if (Rn(0, 1) > 0.42f) continue; Card(l.p, rng.NextDouble() < 0.35 ? K.Fern : K.Tuft, Rn(0.38f, 0.55f)); if (rng.Next(3) == 0) Card(l.p + Vector3.up * D, K.Flower2, Rn(0.7f, 0.9f)); } var hold = new GameObject("草と花").transform; hold.SetParent(root, true); DensitySample.Cards(hold, cards); log += $"今の草木：草と花の板 {cards.Count}\n";
            }
            // ---- 右：計算の草木 ----
            {
                var root = Base(1); Mesh bare = AssetDatabase.LoadAssetAtPath<Mesh>($"{Folder}/崖_草なし_Mesh.asset"); { var m = UnityEngine.Object.Instantiate(cliff); m.name = "崖_草なし_Mesh"; m.subMeshCount = 2; if (bare == null) { AssetDatabase.CreateAsset(m, $"{Folder}/崖_草なし_Mesh.asset"); bare = m; } else { EditorUtility.CopySerialized(m, bare); UnityEngine.Object.DestroyImmediate(m); } } Put(root, "崖", bare, new[] { rock, grass });
                double t1 = sw.Elapsed.TotalSeconds; var sheet = new PlantSheet(Sheet); var plants = new GameObject("草木").transform; plants.SetParent(root, false); var feet = posts.ToList(); var made = new List<string>(); int seed = Seed; void Plant(int k, float r, float f, float h) { var m = Tree(sheet, k, h, seed * 101 + made.Count * 7 + k); string n = $"{Kind[k]}_{made.Count + 1}"; var g = Put(plants, Kind[k], m.Save($"{Folder}/{n}_Mesh.asset"), new[] { plant }); g.transform.localPosition = P.W(r, f, Top); feet.Add(new Vector2(r, f)); made.Add($"　{Kind[k]}（背丈 {h}）：太い枝 {m.thick}・細い枝 {m.thin}・葉のかたまり {m.clumps}・三角形 {m.Triangles}"); }
                foreach (var (k, r, f, h) in Trees) Plant(k, r, f, h); foreach (var q in Shrubs) Plant(3, q.x, q.y, q.z); double t2 = sw.Elapsed.TotalSeconds; Mesh all; { var ci = new[] { bare, land }.Select(m => new CombineInstance { mesh = Flat(m), transform = Matrix4x4.identity }).ToArray(); all = new Mesh { indexFormat = IndexFormat.UInt32 }; all.CombineMeshes(ci, true); foreach (var x in ci) UnityEngine.Object.DestroyImmediate(x.mesh); }
                var gr = Grow(sheet, all, c.ledges, feet, seed * 31 + 7); UnityEngine.Object.DestroyImmediate(all); Put(plants, "草", gr.grass.Save($"{Folder}/草_Mesh.asset"), new[] { plant }); Put(plants, "つる", gr.vine.Save($"{Folder}/つる_Mesh.asset"), new[] { plant }); double t3 = sw.Elapsed.TotalSeconds; gr.tall.Sort(); float Q(float q) => gr.tall[(int)((gr.tall.Count - 1) * q)];
                log += $"計算の草木：木と低木 {t2 - t1:F2}秒、草とつる {t3 - t2:F2}秒\n{string.Join("\n", made)}\n　草 {gr.tufts}株・花 {gr.flowers}株（背丈 {Q(0):F0}／{Q(.5f):F0}／{Q(1):F0}ドット）、三角形 {gr.grass.Triangles}、縁から垂れる草 {gr.hang}、つる {gr.vines}本、棚の上 {gr.ledge}か所、つるの三角形 {gr.vine.Triangles}\n";
                // ---- 種を変えた例（種類ごとに 3本）----
                var ex = new GameObject(Names[2]).transform; ex.position = Off(2); { var b = new PixelMeshBuilder(1); b.SetUvScale(0, gs); var A = P.W(-15.5f, -2.2f, Top); b.AddRect(0, A, P.R * (31f * P.S), P.F * (6.4f * P.S), new Vector2(0, 0), Vector3.up); Put(ex, "地面", Keep(b, "種の地面"), new[] { grass }); } int j = 0; foreach (var (k, h) in new[] { (2, 2.3f), (1, 1.6f), (0, 1.8f), (3, 0.5f) }) for (int i = 0; i < 3; i++, j++) { var m = Tree(sheet, k, h, 900 + i * 17 + k); var g = Put(ex, Kind[k] + " " + (i + 1), m.Save($"{Folder}/例_{Kind[k]}_{i + 1}_Mesh.asset"), new[] { plant }); g.transform.localPosition = P.W(k == 3 ? 12.2f + i * 1.15f : -12.8f + j * 2.75f, 0f, Top); }
            }
            DetailHouse.Lights(st, new GameObject[0], new Transform[0]); var vs = Views(); DetailHouse.Finish(st, vs); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, vs); return $"{log}{gpu}\n全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }
        static Mesh Flat(Mesh m) { var o = new Mesh { indexFormat = IndexFormat.UInt32 }; o.vertices = m.vertices; o.triangles = m.triangles; return o; }

        /// <summary>視点：0 今・1 計算（固定アングル。人 40画素）、2 今・3 計算（3人称視点の近さ。人 105画素）、4 種を変えた例、5〜7 計算の草木を 90°ずつ回した所、8 つるのある縁（計算、近く）、9 同じ所（今）。</summary>
        public static LookView[] Views()
        {
            float Dist(Vector3 a, Vector3 focus, float pitch, float fov, float want) { var rot = Quaternion.Euler(pitch, P.Yaw, 0); float px = 360f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), lo = 0.5f, hi = 60f; float Y(Vector3 p, float d) { var q = Quaternion.Inverse(rot) * (p - (focus - rot * Vector3.forward * d)); return q.y / q.z * px; } for (int i = 0; i < 40; i++) { float d = (lo + hi) * 0.5f; if (Y(a + Vector3.up * (P.Person * D), d) - Y(a, d) > want) lo = d; else hi = d; } return lo; }
            var man = P.W(Man, Top); Vector3 f0 = P.W(new Vector2(0f, 1.6f), Top + 10f), f1 = man + Vector3.up * (1.05f * P.S) + P.F * (0.8f * P.S), f2 = P.W(new Vector2(0.6f, -0.4f), Top * 0.72f); float d0 = Dist(man, f0, P.Pitch, P.Fov, 40f), d1 = Dist(man, f1, 25f, 50f, 105f); var v = new List<LookView>();
            for (int i = 0; i < 2; i++) v.Add(new LookView { name = Names[i], focus = f0 + Off(i), yaw = P.Yaw, pitch = P.Pitch, distance = d0, fov = P.Fov }); for (int i = 0; i < 2; i++) v.Add(new LookView { name = Names[i] + " 近く", focus = f1 + Off(i), yaw = P.Yaw, pitch = 25f, distance = d1, fov = 50f }); v.Add(new LookView { name = Names[2], focus = P.W(new Vector2(0, 0.4f), Top + 40f) + Off(2), yaw = P.Yaw, pitch = P.Pitch, distance = d0, fov = P.Fov }); for (int i = 1; i < 4; i++) v.Add(new LookView { name = $"{Names[1]} {i * 90}°", focus = P.W(new Vector2(0, 2.4f), Top + 10f) + Off(1), yaw = P.Yaw + i * 90, pitch = P.Pitch, distance = d0, fov = P.Fov }); for (int i = 1; i >= 0; i--) v.Add(new LookView { name = Names[i] + " 縁", focus = f2 + Off(i), yaw = P.Yaw, pitch = 25f, distance = d1, fov = 50f }); return v.ToArray();
        }
    }
}
