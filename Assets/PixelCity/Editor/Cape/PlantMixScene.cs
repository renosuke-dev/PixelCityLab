using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;
using T6 = PixelCity.EditorTools.PlantTrial6;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し6b 草木の組み合わせ）：見本のシーン。試し6 のシーンの写し（今の草木・計算の草木は、そのまま）に、同じ崖の土台を 2つ足し、組み合わせ A（細かいドット）と B（この縮尺のドット）を置く。
    /// A と B は、骨組み・場所・数・明るさ・風が同じで、違うのは、絵のドットの大きさだけ。木と低木の場所・種類・背丈・種は、試し6 と同じ。
    /// </summary>
    public static class PlantMixScene
    {
        const float Top = P.Mid, Low = 106f; public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T6b_Plants.unity", Folder = PixelAssetUtil.ModelFolder + "/Cape_T6b", MatFolder = PixelAssetUtil.MaterialFolder + "/Cape_T6b", Tex = PixelAssetUtil.TextureFolder + "/Cape_T6b";
        public static readonly string[] Names = { "組み合わせ A", "組み合わせ B" }; public static Vector3 Off(int i) => T6.Off(3 + i); public const int Seed = 11;
        /// <summary>人が歩きそうな線（左の奥から、人の前を通り、花の木と右の針葉樹の間を抜けて奥へ）。草と花を置かない。</summary>
        public static readonly Vector2[] Path = { new Vector2(-4f, 1.9f), new Vector2(-1.6f, 1.25f), T6.Man, new Vector2(1.9f, 1.7f), new Vector2(2.2f, 3.2f), new Vector2(1.9f, 5f) };

        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/試し6b 組み合わせの草木の見本のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }

        /// <summary>材質：0 A の草木、1 B の草木、2 草地の地面（A と B で同じ）。</summary>
        public static Material Mat(int v)
        {
            string p = $"{MatFolder}/M_Cape_T6b_{(v == 0 ? "Plant_A" : v == 1 ? "Plant_B" : "Ground")}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var sh = Shader.Find("PixelCity/PlantMix") ?? throw new InvalidOperationException("シェーダーがない"); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(v == 2 ? Tex + "/ground_grass_cape_t6b.png" : $"{Tex}/tree_clump_cape_t6b_{(v == 0 ? "a" : "b")}.png") ?? throw new InvalidOperationException("絵がない"));
            m.SetFloat("_AoKeep", AoKeep); m.SetFloat("_Ground", v == 2 ? 1f : 0f); if (v == 2) { m.EnableKeyword("_GROUND"); m.SetFloat("_WaveLight", GroundWave); m.SetColor("_BaseColor", GroundTint); } else m.DisableKeyword("_GROUND"); EditorUtility.SetDirty(m); return m;
        }
        /// <summary>画面の陰影の効果（SSAO）を受ける割合、風の波が通る地面の明るさ（倍 − 1）、地面の色の倍率。</summary>
        public const float AoKeep = 0.30f, GroundWave = 0.26f; public static readonly Color GroundTint = new Color(1.07f, 1.03f, 1f, 1f);

        static MixMesh Plant(MixSheet s, MixSheet size, int k, float h, int seed) { float H = h * P.Person; return k == 2 ? PlantMix.Conifer(s, H, seed) : PlantMix.Tree(s, k == 1 ? TreeRule.Blossom(H) : k == 0 ? TreeRule.Broad(H) : TreeRule.Shrub(H), seed, PlantMix.For(k)); }

        static string Scene()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); foreach (var f in new[] { Folder, MatFolder }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(Path_(f), System.IO.Path.GetFileName(f)); foreach (var n in new[] { "tree_clump_cape_t6b_a", "tree_clump_cape_t6b_b", "ground_grass_cape_t6b" }) AssetDatabase.ImportAsset($"{Tex}/{n}.png");
            TownLabBuilder.CopySceneKeepGuid(T6.ScenePath, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); var src = scene.GetRootGameObjects().First(g => g.name == T6.Names[1]).transform; Mesh Of(string n) => src.Find(n).GetComponent<MeshFilter>().sharedMesh; Material[] Mats(string n) => src.Find(n).GetComponent<MeshRenderer>().sharedMaterials;
            GameObject Put(Transform root, string name, Mesh m, Material[] mats, bool shadow = true) { var g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            // 崖の岩の段の場所（試し6 と同じ計算を、もう1度。形は保存しない）
            var gs = PixelAssetUtil.UvScaleFor(AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Grass.mat")); var c = new CapeCliff(20261226, gs); c.Around(T6.Foot, Top, _ => P.RockFoot, new HashSet<int> { 3, 4, 5 }, 20f, 0.05f, new Dictionary<int, float>()); c.Around(T6.Shelf, Low, _ => P.RockFoot, new HashSet<int> { 2, 3 }, 8f, 0.05f, new Dictionary<int, float>());
            Mesh bare = Of("崖"), land = Of("上の草地"), all; { var ci = new[] { bare, land }.Select(m => { var o = new Mesh { indexFormat = IndexFormat.UInt32 }; o.vertices = m.vertices; o.triangles = m.triangles; return new CombineInstance { mesh = o, transform = Matrix4x4.identity }; }).ToArray(); all = new Mesh { indexFormat = IndexFormat.UInt32 }; all.CombineMeshes(ci, true); foreach (var x in ci) UnityEngine.Object.DestroyImmediate(x.mesh); }
            var trunks = T6.Trees.Select(e => new Vector2(e.r, e.f)).ToArray(); var shrubs = T6.Shrubs.Select(e => new Vector2(e.x, e.y)).ToArray(); int np = Mathf.RoundToInt((T6.FenceB - T6.FenceA).magnitude * P.Person / 27f);
            var site = new PlantMix.Site { foot = T6.Foot, shelf = T6.Shelf, trunks = trunks.Concat(shrubs).ToArray(), shrubs = shrubs, posts = Enumerable.Range(0, np + 1).Select(j => Vector2.Lerp(T6.FenceA, T6.FenceB, j / (float)np)).ToArray(), path = Path, man = T6.Man, fenceA = T6.FenceA, fenceB = T6.FenceB, top = Top, low = Low };
            var size = new MixSheet(Tex + "/sheet_b.txt"); var ground = Keep(PlantMix.Ground(site.trunks, (land, 0), (bare, 1)), "草地の地面"); var gm = Mat(2); string log = $"草地の地面：三角形 {ground.triangles.Length / 3}\n";
            for (int v = 0; v < 2; v++)
            {
                double t0 = sw.Elapsed.TotalSeconds; string L = v == 0 ? "A" : "B"; var s = new MixSheet($"{Tex}/sheet_{(v == 0 ? "a" : "b")}.txt"); var mat = new[] { Mat(v) }; var root = new GameObject(Names[v]).transform; root.position = Off(v); foreach (var n in new[] { "上の草地", "うしろの壁", "木の柵", "崖" }) Put(root, n, Of(n), Mats(n));
                var man = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Person_Woman_A.prefab")); man.transform.SetParent(root, false); man.transform.localPosition = P.W(T6.Man, Top); man.transform.rotation = Quaternion.Euler(0, P.Yaw + 180f, 0);
                var plants = new GameObject("草木").transform; plants.SetParent(root, false); int made = 0; void One(int k, float r, float f, float h) { var m = Plant(s, size, k, h, 900 + T6.Pick[made] * 17 + k); string n = $"{L}_{T6.Kind[k]}_{++made}"; Put(plants, T6.Kind[k], m.Save($"{Folder}/{n}_Mesh.asset"), mat).transform.localPosition = P.W(r, f, Top); log += $"　{L} {T6.Kind[k]}（背丈 {h}）：太い枝 {m.thick}・細い枝 {m.thin}・房 {m.clumps}・三角形 {m.Triangles}\n"; }
                foreach (var (k, r, f, h) in T6.Trees) One(k, r, f, h); foreach (var q in T6.Shrubs) One(3, q.x, q.y, q.z);
                var gr = PlantMix.Grow(s, size, all, site, c.ledges, Seed); Put(plants, "草", gr.grass.Save($"{Folder}/{L}_草_Mesh.asset"), mat, false); Put(plants, "草花", gr.bloom.Save($"{Folder}/{L}_草花_Mesh.asset"), mat, false); Put(plants, "縁の草とつる", gr.rim.Save($"{Folder}/{L}_縁_Mesh.asset"), mat); Put(plants, "草地の地面", ground, new[] { gm }, false);
                log += $"{L} 草の群れ {gr.patches}（{gr.tufts}株）・草花の群れ {gr.groups}（{gr.blooms}株）・縁の束 {gr.bunches}（縁の長さ {gr.edge:F0}ドットのうち {gr.covered:F0}＝{100f * gr.covered / gr.edge:F0}%）・垂れる草 {gr.hang}・つる {gr.vines}本・棚の上 {gr.ledge}か所。三角形 草 {gr.grass.Triangles}・草花 {gr.bloom.Triangles}・縁 {gr.rim.Triangles}（{sw.Elapsed.TotalSeconds - t0:F1}秒）\n";
            }
            UnityEngine.Object.DestroyImmediate(all);
            // 視点：0〜9 は試し6 のまま。10 A・11 B（固定アングル）、12 A・13 B（近く）、14 A・15 B（つるのある縁）
            var nv = UnityEngine.Object.FindFirstObjectByType<NewTownViews>(); var old = T6.Views(); var vs = old.ToList(); foreach (var (from, tail) in new[] { (1, ""), (3, " 近く"), (8, " 縁") }) for (int v = 0; v < 2; v++) { var e = old[from]; vs.Add(new LookView { name = Names[v] + tail, focus = e.focus - T6.Off(1) + Off(v), yaw = e.yaw, pitch = e.pitch, distance = e.distance, fov = e.fov }); }
            var keys = nv.GetComponent<PlantMixKeys>(); if (keys == null) keys = nv.gameObject.AddComponent<PlantMixKeys>(); keys.views = nv; DetailHouse.Finish(new DetailHouse.Stage { scene = scene }, vs.ToArray()); return $"{log}全部で {sw.Elapsed.TotalSeconds:F1}秒";
        }
        static string Path_(string f) => System.IO.Path.GetDirectoryName(f).Replace('\\', '/');
        static Mesh Keep(Mesh m, string n) { string p = $"{Folder}/{n}_Mesh.asset"; var o = AssetDatabase.LoadAssetAtPath<Mesh>(p); m.name = n + "_Mesh"; if (o == null) { AssetDatabase.CreateAsset(m, p); return m; } o.Clear(); EditorUtility.CopySerialized(m, o); UnityEngine.Object.DestroyImmediate(m); return o; }
    }
}
