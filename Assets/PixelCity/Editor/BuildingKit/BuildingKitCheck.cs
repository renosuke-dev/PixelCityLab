using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 建物の作りの仕組みの点検。
    /// - Compare：2つの建物の Prefab の、面（位置・向き・絵の位置・材質）と、部品の位置を比べる（面の並びの順は見ない）。
    /// - Shapes・Parts・Rows：Edit Mode のテスト（Behavior/Tests/BuildingKitTests）が名前で呼ぶ。問題の一覧を返す（空なら合格）。何も保存しない。
    /// </summary>
    public static class BuildingKitCheck
    {
        /// <summary>まとめた版（BuildingMerge）が、まとめる前の建物と違う所の一覧。</summary>
        public static string[] Merged() => SeasideKitBlock.Block.Select(b => b.kit).Distinct().Select(k => BuildingMerge.Diff(k, out var n) == 0 ? null : n).Where(n => n != null).ToArray();

        // ---- 面の比べ ----

        static (int, int, int, int, int, int, int, int) Key(Vector3 p, Vector3 n, Vector2 uv)
        {
            int R(float v, float k) => Mathf.RoundToInt(v * k);
            return (R(p.x, 8192f), R(p.y, 8192f), R(p.z, 8192f), R(n.x, 100f), R(n.y, 100f), R(n.z, 100f), R(uv.x, 2048f), R(uv.y, 2048f));
        }

        /// <summary>三角形ごとの印（頂点の始まりの違いは、そろえる）と、その数。</summary>
        static void Add(Dictionary<string, int> set, Mesh mesh, Material[] mats, Matrix4x4 m)
        {
            var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; bool hasUv = uv != null && uv.Length == v.Length;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                string mat = s < mats.Length && mats[s] != null ? mats[s].name : "なし"; var t = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var k = Enumerable.Range(0, 3).Select(j => Key(m.MultiplyPoint3x4(v[t[i + j]]), m.MultiplyVector(n[t[i + j]]), hasUv ? uv[t[i + j]] : Vector2.zero)).ToArray();
                    int a = 0; for (int j = 1; j < 3; j++) if (k[j].CompareTo(k[a]) < 0) a = j;
                    string key = $"{mat}|{k[a]}|{k[(a + 1) % 3]}|{k[(a + 2) % 3]}"; set.TryGetValue(key, out int c); set[key] = c + 1;
                }
            }
        }

        static (int onlyA, int onlyB) Diff(Dictionary<string, int> a, Dictionary<string, int> b) =>
            (a.Sum(kv => Mathf.Max(0, kv.Value - (b.TryGetValue(kv.Key, out int c) ? c : 0))), b.Sum(kv => Mathf.Max(0, kv.Value - (a.TryGetValue(kv.Key, out int c) ? c : 0))));

        /// <summary>2つの形の、違う三角形の数（片方だけにある数の合計）。</summary>
        public static int DiffMesh(Mesh a, Material[] ma, Mesh b, Material[] mb)
        {
            var x = new Dictionary<string, int>(); var y = new Dictionary<string, int>(); Add(x, a, ma, Matrix4x4.identity); Add(y, b, mb, Matrix4x4.identity);
            var (p, q) = Diff(x, y); return p + q;
        }

        /// <summary>本体・窓の枠・小物・縁の線・付ける物・部品ごとに、三角形と頂点の数、片方だけにある三角形の数。部品は、数と、位置がずれた物。</summary>
        public static string Compare(string nameA, string nameB)
        {
            GameObject G(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(n)); var a = G(nameA); var b = G(nameB);
            string Group(Transform t, Transform root) { if (t == root) return "本体"; while (t.parent != root) t = t.parent; int i = t.name.IndexOf('_'); return i > 0 ? t.name.Substring(0, i) : t.name; }
            Dictionary<string, (Dictionary<string, int> set, int tris, int verts)> Sets(GameObject g)
            {
                var d = new Dictionary<string, (Dictionary<string, int>, int, int)>();
                foreach (var f in g.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null))
                {
                    string k = Group(f.transform, g.transform); if (!d.TryGetValue(k, out var e)) e = (new Dictionary<string, int>(), 0, 0);
                    Add(e.Item1, f.sharedMesh, f.GetComponent<MeshRenderer>().sharedMaterials, g.transform.worldToLocalMatrix * f.transform.localToWorldMatrix);
                    d[k] = (e.Item1, e.Item2 + f.sharedMesh.triangles.Length / 3, e.Item3 + f.sharedMesh.vertexCount);
                }
                return d;
            }
            var sa = Sets(a); var sb = Sets(b); var empty = (new Dictionary<string, int>(), 0, 0); var rows = new List<string> { $"{nameA} ⇔ {nameB}" };
            foreach (var k in sa.Keys.Union(sb.Keys))
            {
                var x = sa.TryGetValue(k, out var ex) ? ex : empty; var y = sb.TryGetValue(k, out var ey) ? ey : empty; var (p, q) = Diff(x.Item1, y.Item1);
                rows.Add($"  {k}：三角形 {x.Item2} / {y.Item2}、頂点 {x.Item3} / {y.Item3}、片方だけの三角形 {p} / {q}");
            }
            rows.Add($"  合計：三角形 {sa.Values.Sum(v => v.tris)} / {sb.Values.Sum(v => v.tris)}、頂点 {sa.Values.Sum(v => v.verts)} / {sb.Values.Sum(v => v.verts)}");
            List<(string n, Vector3 p, Quaternion r)> Ps(GameObject g) => g.transform.Cast<Transform>().Where(t => t.name.StartsWith("部品_")).Select(t => (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)?.name ?? t.name, t.localPosition, t.localRotation)).ToList();
            var pa = Ps(a); var pb = Ps(b); var moved = pa.Zip(pb, (x, y) => (x, y)).Where(z => z.x.n != z.y.n || (z.x.p - z.y.p).magnitude > 1e-4f || Quaternion.Angle(z.x.r, z.y.r) > 0.01f).ToList();
            rows.Add($"  部品：{pa.Count} / {pb.Count}個、違う所 {moved.Count}" + string.Concat(moved.Select(z => $"\n    {z.x.n}→{z.y.n} ずれ {(z.y.p - z.x.p) / BuildingRules.Dot:F2}（ドット）")));
            return string.Join("\n", rows);
        }

        // ---- テスト ----

        /// <summary>決定版（商店・カフェ・住宅・モダンな家）：今の仕組みと決まりの数字で作り直した形（本体・窓の枠・扉の枠）が、保存してある Prefab と同じか。数字や処理を変えて、作り直していないときに、ここで分かる。</summary>
        public static string[] Shapes()
        {
            var bad = new List<string>();
            foreach (var name in DecidedBuildings.Names)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(name)); if (go == null) { bad.Add(name + "：Prefab がない（メニュー「建物の仕組み > 決定版を作る」）"); continue; }
                var d = DecidedBuildings.Def(name);
                try
                {
                    var (mesh, mats) = BuildingKit.BodyOnly(d); Against(name, "本体", mesh, mats, go.transform, bad);
                    // 2026-12-18：種類ごとの窓（モダンな家）の枠も、BuildingKit.Build と同じ順で
                    var fb = new PixelMeshBuilder(d.frames.Count + d.styles.Count); WallKit.WindowFrames(d.shell, d.frames.Select(f => (f.kind, f.pattern)).ToList(), fb); WallKit.StyleFrames(d.shell, d.styles, d.frames.Count, fb);
                    Against(name, "窓の枠", fb, d.frames.Select(f => f.mat).Concat(d.styles.Select(f => f.frame)).ToArray(), go.transform.Find(WindowKit.FrameChild), bad);
                    if (d.rules.doorFrameW > 0f) { var db = new PixelMeshBuilder(1); WallKit.DoorFrames(d.shell, db); Against(name, "扉の枠", db, new[] { d.doorFrame }, go.transform.Find("扉の枠"), bad); }
                }
                finally { d.Dispose(); }
            }
            return bad.ToArray();
        }

        static void Against(string name, string what, PixelMeshBuilder b, Material[] mats, Transform saved, List<string> bad) { var m = new Mesh(); mats = b.KeepUsed(mats); b.WriteTo(m); Against(name, what, m, mats, saved, bad); }
        static void Against(string name, string what, Mesh m, Material[] mats, Transform saved, List<string> bad)
        {
            try
            {
                var f = saved != null ? saved.GetComponent<MeshFilter>() : null; if (f == null || f.sharedMesh == null) { bad.Add($"{name}：{what}が Prefab にない"); return; }
                int n = DiffMesh(m, mats, f.sharedMesh, f.GetComponent<MeshRenderer>().sharedMaterials); if (n > 0) bad.Add($"{name}：{what}の三角形が {n}枚違う（決定版を作り直していない？）");
            }
            finally { Object.DestroyImmediate(m); }
        }

        /// <summary>決定版：部品の置き場所を、人が決めた物でも（ある建物だけ）、自動で選んだ物でも、取り付けの点検が 0件か。自動が、全部の部品を置けたか（使わない部品〔skip〕は除く）。</summary>
        public static string[] Parts()
        {
            var bad = new List<string>();
            foreach (var name in DecidedBuildings.Names)
            {
                var d = DecidedBuildings.Def(name);
                try
                {
                    var log = new List<string>(); var auto = PartsAuto.Places(d.shell, d.streets, d.service, log, d.skip); bad.AddRange(log.Select(l => $"{name}：{l}"));
                    foreach (var (kind, list) in new[] { ("人", d.places), ("自動", auto) })
                        if (list != null) foreach (var p in list) bad.AddRange(BuildingParts.Check(d.shell, p).Select(i => $"{name}（{kind}）：{p.key} {p.wall}：{i}"));
                }
                finally { d.Dispose(); }
            }
            return bad.ToArray();
        }

        /// <summary>決まりの数字の全部に、文書（Docs/決まり_建物の作り.md）の行が書いてあり、その行が文書の表にあるか（文書の行の名前が変わったら、RuleRow を直す）。</summary>
        public static string[] Rows()
        {
            var bad = new List<string>(); var doc = new HashSet<string>(); string section = "";
            foreach (var line in File.ReadAllLines("Docs/決まり_建物の作り.md"))
            {
                if (line.StartsWith("### ")) section = line.Substring(4).Split(' ', '.')[0];
                else if (line.StartsWith("## ")) section = "";
                else if (line.StartsWith("| ") && section != "") doc.Add(section + " " + line.Split('|')[1].Trim());
            }
            foreach (var f in typeof(BuildingRules).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType != typeof(string)))
            {
                var rows = f.GetCustomAttributes<RuleRowAttribute>().ToArray(); if (rows.Length == 0) bad.Add($"{f.Name}：文書の行が書いていない（RuleRow）");
                foreach (var r in rows.Where(r => r.section != "なし" && !doc.Contains(r.section + " " + r.row))) bad.Add($"{f.Name}：文書に「{r.section} {r.row}」の行がない");
            }
            return bad.ToArray();
        }
    }
}
