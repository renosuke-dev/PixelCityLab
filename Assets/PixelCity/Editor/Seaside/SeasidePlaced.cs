using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-24（指示：作り直しても、今の町と同じになるようにする その2）：草・低木、木（3種類）、足元の小物（S1・S2）の、決まった位置。
    /// これらは、乱数で置いたあと、道・門・建物ができるたびに、かかる物だけを 1つずつ外したり動かしたりした結果で、同じ手順では、もう作れない。
    /// そこで、今の町の位置をファイル（Placed/）に書き出し、町を作り直すとき（SeasideBuilder）は、それを読んで置く。ファイルがなければ、前の置き方（乱数）で作る。
    /// 草・木・小物を、今の町で変えたときは、メニュー「草・木・小物の位置を書き出す」を、もう一度使う（使わないと、作り直したときに、前の位置へ戻る）。
    /// </summary>
    public static class SeasidePlaced
    {
        public const string Dir = "Assets/PixelCity/Editor/Seaside/Placed", GrassFile = Dir + "/Seaside_Grass.txt", TreeFile = Dir + "/Seaside_Trees.txt", PropFile = Dir + "/Seaside_Props.txt";
        const string Nature = "自然物";
        /// <summary>位置を読む木。ほかの木（果樹・庭木・地図の端の木立）は、同じ手順で、同じ位置に作れるので、書き出さない。</summary>
        public static readonly string[] TreeGroups = { "松のような木立（海岸通りと砂浜の間）", "木立（段1b。空いた芝を埋める）", "草地の木" };
        /// <summary>つめた形だけ。段1の形（SeasideTown_Dan1）は、前の置き方のまま。</summary>
        static bool Use(string file) => Behavior.SeasideCompact.On && File.Exists(file);
        public static bool HasGrass => Use(GrassFile);
        public static bool HasTrees => Use(TreeFile);
        public static bool HasProps => Use(PropFile);

        // ================= 文字との行き来（小数は、読み戻して同じ値になる書き方） =================
        static string S(float v) => v.ToString("R", CultureInfo.InvariantCulture);
        static string S(params float[] v) => string.Join(" ", v.Select(S));
        static float[] F(string s) => s.Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        static string Tr(Transform t) { Vector3 p = t.localPosition, s = t.localScale; var q = t.localRotation; return S(p.x, p.y, p.z, q.x, q.y, q.z, q.w, s.x, s.y, s.z); }
        static string Prefab(Transform t) { var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); return src != null ? src.name : throw new InvalidOperationException("プレハブの物ではない: " + t.name); }
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static Transform Put(Transform parent, string prefab, string name, string tr)
        {
            if (!prefabs.TryGetValue(prefab, out var pf) || pf == null) prefabs[prefab] = pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab") ?? throw new InvalidOperationException("プレハブがない: " + prefab);
            var f = F(tr); var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent); g.name = name; var t = g.transform;
            t.SetLocalPositionAndRotation(new Vector3(f[0], f[1], f[2]), new Quaternion(f[3], f[4], f[5], f[6])); t.localScale = new Vector3(f[7], f[8], f[9]); return t;
        }
        static IEnumerable<string[]> Lines(string file) => File.ReadLines(file).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t'));
        static Transform RootOf(Scene s, string n) => s.GetRootGameObjects().First(g => g.name == n).transform;
        static IEnumerable<Transform> PropRoots(Scene s) => s.GetRootGameObjects().First(g => g.name.StartsWith("空気感")).transform.Cast<Transform>().Where(t => t.name.StartsWith("足元の小物"));

        // ================= 書き出す =================
        [MenuItem("PixelCity/海辺の町（段2）/草・木・小物の位置を書き出す（作り直すときに読む。今の SeasideTown から）")] static void M() => Debug.Log("[PixelCity] " + Export());
        public static string Export()
        {
            var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            Directory.CreateDirectory(Dir); void Write(string file, StringBuilder sb) => File.WriteAllText(file, sb.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
            // ---- 木 ----
            var sb1 = new StringBuilder("# 名前\tプレハブ\t位置 3・向き 4・大きさ 3（SeasidePlaced が書き出した。手で直さない）\n"); int nt = 0;
            foreach (Transform t in RootOf(scene, Nature)) if (TreeGroups.Contains(t.name)) { sb1.Append(t.name).Append('\t').Append(Prefab(t)).Append('\t').Append(Tr(t)).Append('\n'); nt++; }
            Write(TreeFile, sb1);
            // ---- 小物（決まった作りの建物の版だけに出す、ずらした写しは、SeasideKitBlock が作るので、書き出さない） ----
            var sb2 = new StringBuilder("# 組\t名前\tプレハブ\t位置 3・向き 4・大きさ 3（SeasidePlaced が書き出した。手で直さない）\n"); int np = 0;
            foreach (var r in PropRoots(scene)) foreach (Transform t in r) if (!t.name.EndsWith(SeasideKitBlock.PropMark)) { sb2.Append(r.name).Append('\t').Append(t.name).Append('\t').Append(Prefab(t)).Append('\t').Append(Tr(t)).Append('\n'); np++; }
            Write(PropFile, sb2);
            // ---- 草と低木 ----
            var sb3 = new StringBuilder("# C：草の区画（名前・位置・材質・範囲）、つづく行が草 1枚ずつ（位置 3・大きさ・絵の左と右・材質の番号・揺れの位相）。S：低木（名前・プレハブ・位置 3・向き 4・大きさ 3・葉の板の位置〔プレハブと違う株だけ。1枚に 3つ〕）。SeasidePlaced が書き出した。手で直さない\n"); int ng = 0, nc = 0, ns = 0;
            foreach (Transform t in RootOf(scene, SeasideGrass.RootName))
            {
                var b = t.GetComponent<PixelBillboards>(); if (b == null || !t.name.StartsWith("草の区画")) { sb3.Append("S\t").Append(t.name).Append('\t').Append(Prefab(t)).Append('\t').Append(Tr(t)).Append(Leaves(t)).Append('\n'); ns++; continue; }
                var p = t.localPosition; Vector3 c = b.localBounds.center, e = b.localBounds.extents; sb3.Append("C\t").Append(t.name).Append('\t').Append(S(p.x, p.y, p.z)).Append('\t').Append(string.Join(" ", b.materials.Select(m => m.name))).Append('\t').Append(S(c.x, c.y, c.z, e.x, e.y, e.z)).Append('\n'); nc++;
                foreach (var k in b.cards)
                {
                    if (k.size.x != k.size.y || k.uvRect.y != 0f || k.uvRect.w != 1f || k.normal != Vector3.up || k.group != 0 || k.sway != 0f) throw new InvalidOperationException("書き出せない草がある: " + t.name);
                    sb3.Append(S(k.position.x, k.position.y, k.position.z, k.size.x, k.uvRect.x, k.uvRect.z, k.material, k.phase)).Append('\n'); ng++;
                }
            }
            Write(GrassFile, sb3); foreach (var f in new[] { TreeFile, PropFile, GrassFile }) AssetDatabase.ImportAsset(f);
            return $"書き出した：木 {nt}、小物 {np}、草 {ng}枚（区画 {nc}）、低木 {ns}";
        }

        /// <summary>葉の板の位置が、プレハブと違う低木（河口の浜を作ったときに、地面といっしょに下げた 1株）の、板の位置。違わなければ空。</summary>
        static string Leaves(Transform t)
        {
            var b = t.GetComponentInChildren<PixelBillboards>(true); var src = b != null ? PrefabUtility.GetCorrespondingObjectFromSource(b) : null; if (src == null) return "";
            if (b.cards.Count != src.cards.Count) throw new InvalidOperationException("葉の板の数が、プレハブと違う: " + t.name); if (b.cards.Select(c => c.position).SequenceEqual(src.cards.Select(c => c.position))) return "";
            return "\t" + string.Join(" ", b.cards.Select(c => S(c.position.x, c.position.y, c.position.z)));
        }
        static void Leaves(Transform t, float[] f)
        {
            var b = t.GetComponentInChildren<PixelBillboards>(true); var list = b.cards.ToList(); for (int i = 0; i < list.Count; i++) { var c = list[i]; c.position = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); list[i] = c; }
            b.cards = list; PrefabUtility.RecordPrefabInstancePropertyModifications(b);
        }

        // ================= 読んで置く =================
        /// <summary>木：手順が置いた 3種類を外して、ファイルの位置に置く（手順は、そのまま最後まで走らせる。同じ乱数を使う、地図の端の木立などの位置を変えないため）。</summary>
        public static string Trees(Transform nature)
        {
            if (!HasTrees) return "木：前の置き方（ファイルがない）"; int gone = 0, n = 0;
            foreach (var t in nature.Cast<Transform>().Where(t => TreeGroups.Contains(t.name)).ToList()) { UnityEngine.Object.DestroyImmediate(t.gameObject); gone++; }
            foreach (var l in Lines(TreeFile)) { Put(nature, l[1], l[0], l[2]); n++; } return $"決まった位置の木 {n}（手順が置いた {gone} と替えた）";
        }
        /// <summary>足元の小物：1つの組（S1・S2）を、ファイルの位置に置く。</summary>
        public static int Props(Transform group) { int n = 0; foreach (var l in Lines(PropFile).Where(l => l[0] == group.name)) { Put(group, l[2], l[1], l[3]); n++; } return n; }
        /// <summary>草と低木。chunk：草の区画を作る処理（SeasideGrass と同じ物）。</summary>
        public static (int cards, int chunks, int shrubs) Grass(Transform root, Func<string, Material> mat, Action<GameObject, List<PixelBillboards.Card>, Material[], Bounds> chunk)
        {
            int cards = 0, chunks = 0, shrubs = 0; string[] head = null; var list = new List<PixelBillboards.Card>();
            void Flush()
            {
                if (head == null) return; var p = F(head[2]); var b = F(head[4]); var go = new GameObject(head[1]); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(p[0], p[1], p[2]);
                chunk(go, list, head[3].Split(' ').Where(x => x.Length > 0).Select(mat).ToArray(), new Bounds { center = new Vector3(b[0], b[1], b[2]), extents = new Vector3(b[3], b[4], b[5]) }); chunks++; cards += list.Count; list = new List<PixelBillboards.Card>(); head = null;
            }
            foreach (var l in Lines(GrassFile))
            {
                if (l[0] == "C") { Flush(); head = l; }
                else if (l[0] == "S") { Flush(); var s = Put(root, l[2], l[1], l[3]); if (l.Length > 4) Leaves(s, F(l[4])); shrubs++; }
                else { var f = F(l[0]); list.Add(new PixelBillboards.Card { position = new Vector3(f[0], f[1], f[2]), size = new Vector2(f[3], f[3]), uvRect = new Vector4(f[4], 0f, f[5], 1f), normal = Vector3.up, material = (int)f[6], phase = f[7] }); }
            }
            Flush(); return (cards, chunks, shrubs);
        }
    }
}
