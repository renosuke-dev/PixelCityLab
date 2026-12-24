using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using PixelCity.Behavior;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-24（指示：作り直しても、今の町と同じになるようにする その2）：手で動かす点検。「作り直した町と、今の町で、物の数と位置が、種類ごとに同じ」。
    /// 今の SeasideTown を調べ、確かめ用のシーンとフォルダ（SeasideBuilder.Checking）に、町を始めから作り、物を 1つずつ比べて、確かめ用の物を消し、今の町を開き直す。今の町のシーンと形のファイルは、書き換えない。
    /// 比べる物：道筋（親の名前）・出る／出ない・層・タグ・固定の印・位置・向き・大きさ・プレハブ・形の中身（頂点・三角形・絵の座標）・部品の値（材質・影・板の草 1枚ずつ・光・見る位置など）と、シーンのフォグ・まわりの光の値。
    /// 比べない物：並び順、シーンの中の番号、作った時刻、画面に描くためにその場で作る物（シーンに入らない）。結果は Settings/SeasideTown_RebuildCheck.csv（合格は、違いが 0）。
    /// </summary>
    public static class SeasideRebuildCheck
    {
        public const string CsvPath = "Assets/PixelCity/Settings/SeasideTown_RebuildCheck.csv";
        [MenuItem("PixelCity/海辺の町（段1b）/作り直しの確かめ（作り直した町と、今の町で、物の数と位置が、種類ごとに同じか。約2〜3分）")] static void M() => Debug.Log("[PixelCity] " + Run());

        /// <summary>シーンの物 1つ。</summary>
        public sealed class Item
        {
            public string path, kind, look; public Vector3 pos; public string[] comps;
            public string Key => path + "\t" + look + "\t" + string.Join(";", comps);
        }
        public sealed class Result { public List<(string kind, int now, int rebuilt, int gone, int added, int changed, float move, string note)> rows = new List<(string, int, int, int, int, int, float, string)>(); public int now, rebuilt, diff; public string settings; }

        // ================= 調べる =================
        static string Hash(MD5 md5, byte[] b) => BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "").Substring(0, 16);
        /// <summary>シーンの物を、すべて調べる（位置・向き・大きさは 0.0001 マス〔0.4mm〕まで）。</summary>
        public static List<Item> Dump(Scene scene)
        {
            using var md5 = MD5.Create(); var paths = new Dictionary<Transform, string>(); var refs = new Dictionary<int, string>(); var meshes = new Dictionary<Mesh, string>(); var rx = new Regex("\\{\"instanceID\":(-?\\d+)\\}"); var res = new List<Item>();
            string PathOf(Transform t) { if (paths.TryGetValue(t, out var p)) return p; p = t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name; paths[t] = p; return p; }
            string Ref(int id)
            {
                if (id == 0) return "null"; if (refs.TryGetValue(id, out var r)) return r;
#pragma warning disable 0618
                var o = EditorUtility.InstanceIDToObject(id);
#pragma warning restore 0618
                if (o == null) r = "missing"; else { var ap = AssetDatabase.GetAssetPath(o); if (!string.IsNullOrEmpty(ap)) r = "A:" + ap.Replace(SeasideBuilder.CheckFolder + "/", "/Seaside/") + ":" + o.name; else { var tr = o is GameObject g ? g.transform : o is Component c ? c.transform : null; r = "S:" + (tr != null ? PathOf(tr) : o.name) + ":" + o.GetType().Name; } }
                refs[id] = r; return r;
            }
            string MeshOf(Mesh m)
            {
                if (m == null) return "なし"; if (meshes.TryGetValue(m, out var h)) return h; if (!m.isReadable) return meshes[m] = m.name + ":" + m.vertexCount;
                var ms = new MemoryStream(); var w = new BinaryWriter(ms); void F(float v, double k) => w.Write((int)Math.Round(v * k));
                foreach (var v in m.vertices) { F(v.x, 1e4); F(v.y, 1e4); F(v.z, 1e4); } foreach (var v in m.normals) { F(v.x, 1e3); F(v.y, 1e3); F(v.z, 1e3); } foreach (var u in new[] { m.uv, m.uv2 }) { w.Write(u.Length); foreach (var v in u) { F(v.x, 1e4); F(v.y, 1e4); } } foreach (var c in m.colors32) { w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(c.a); }
                for (int i = 0; i < m.subMeshCount; i++) { w.Write(-1 - i); foreach (var t in m.GetIndices(i)) w.Write(t); } w.Flush(); return meshes[m] = m.name + ":" + m.vertexCount + ":" + Hash(md5, ms.ToArray());
            }
            string V(params float[] a) => string.Join(",", a.Select(x => (Mathf.Round(x * 1e4f) / 1e4f + 0f).ToString("F4")));
            foreach (var root in scene.GetRootGameObjects()) foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if ((t.gameObject.hideFlags & HideFlags.DontSave) != 0) continue; // 画面に描くために、その場で作る物（シーンに入らない）
                    Vector3 p = t.position, s = t.lossyScale; var q = t.rotation; var cs = new List<string>();
                    string pf = PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) : "";
                    foreach (var c in t.GetComponents<Component>()) { if (c is Transform) continue; if (c == null) cs.Add("壊れた部品="); else if (c is MeshFilter mf) cs.Add("形=" + MeshOf(mf.sharedMesh)); else cs.Add(c.GetType().Name + "=" + Hash(md5, Encoding.UTF8.GetBytes(rx.Replace(EditorJsonUtility.ToJson(c), m => "\"" + Ref(int.Parse(m.Groups[1].Value)) + "\"")))); }
                    res.Add(new Item { path = PathOf(t), kind = Kind(t), pos = p, comps = cs.ToArray(), look = string.Join("|", t.gameObject.activeSelf ? "出る" : "出ない", t.gameObject.layer, t.gameObject.tag, (int)GameObjectUtility.GetStaticEditorFlags(t.gameObject), V(p.x, p.y, p.z), V(q.x, q.y, q.z, q.w), V(s.x, s.y, s.z), pf) });
                }
            return res;
        }
        /// <summary>種類：親の、上から 2つ（海辺の町の下は 3つ）。草・木・小物は、名前（草の区画の番号は除く）まで。</summary>
        static string Kind(Transform t)
        {
            var l = new List<string>(); for (var x = t; x != null; x = x.parent) l.Insert(0, x.name); bool town = l[0].StartsWith("海辺の町"); int n = town && l.Count > 1 && l[1].StartsWith("段2") ? 3 : 2;
            var k = l.Take(n).Select(x => Regex.Replace(x, @"^(草の区画|作物の区画).*$", "$1")).ToList(); return string.Join("／", k);
        }
        /// <summary>シーンのファイルに書かれた、フォグ・まわりの光などの値（中の番号の行は除く）。</summary>
        static string Settings(string path)
        {
            var sb = new StringBuilder(); bool on = false; foreach (var raw in File.ReadLines(path)) { var l = raw.TrimEnd('\r'); if (l.StartsWith("--- ")) on = false; if (l == "RenderSettings:" || l == "LightmapSettings:") on = true; if (l == "GameObject:") break; if (on && !l.Contains("m_Sun:") && !l.Contains("m_LightingSettings:") && !l.Contains("m_LightingDataAsset:")) sb.Append(l).Append('\n'); }
            return sb.ToString();
        }

        // ================= 比べる =================
        public static Result Compare(List<Item> now, List<Item> reb)
        {
            var r = new Result { now = now.Count, rebuilt = reb.Count }; var gone = new List<Item>(); var added = new List<Item>(); var changed = new List<(Item a, Item b, float d)>(); var gb = reb.GroupBy(x => x.path).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var g in now.GroupBy(x => x.path))
            {
                gb.TryGetValue(g.Key, out var bs); gb.Remove(g.Key); bs ??= new List<Item>(); var left = new List<Item>(); var pool = bs.GroupBy(x => x.Key).ToDictionary(x => x.Key, x => new Stack<Item>(x));
                foreach (var a in g) if (pool.TryGetValue(a.Key, out var st) && st.Count > 0) st.Pop(); else left.Add(a);
                var rest = pool.Values.SelectMany(x => x).ToList();
                foreach (var a in left) { if (rest.Count == 0) { gone.Add(a); continue; } int bi = 0; for (int i = 1; i < rest.Count; i++) if ((rest[i].pos - a.pos).sqrMagnitude < (rest[bi].pos - a.pos).sqrMagnitude) bi = i; changed.Add((a, rest[bi], (rest[bi].pos - a.pos).magnitude)); rest.RemoveAt(bi); } // 同じ名前の物どうしで、いちばん近い物と組にする
                added.AddRange(rest);
            }
            foreach (var l in gb.Values) added.AddRange(l);
            string What((Item a, Item b, float d) c) { var w = new List<string>(); if (c.a.look != c.b.look) w.Add(c.d > 5e-5f ? "位置" : "出方・向き・大きさ"); if (c.a.comps.Length != c.b.comps.Length) w.Add("部品の数"); else for (int i = 0; i < c.a.comps.Length; i++) if (c.a.comps[i] != c.b.comps[i]) w.Add(c.a.comps[i].Split('=')[0]); return string.Join("+", w); }
            foreach (var k in now.Concat(reb).Select(x => x.kind).Distinct())
            {
                var go = gone.Where(x => x.kind == k).ToList(); var ad = added.Where(x => x.kind == k).ToList(); var ch = changed.Where(x => x.a.kind == k).ToList(); var ex = go.Take(2).Select(x => "消えた：" + Last(x)).Concat(ad.Take(2).Select(x => "増えた：" + Last(x))).Concat(ch.GroupBy(What).Take(4).Select(x => $"{x.Key} {x.Count()}（例 {Last(x.First().a)}）"));
                r.rows.Add((k, now.Count(x => x.kind == k), reb.Count(x => x.kind == k), go.Count, ad.Count, ch.Count, ch.Count > 0 ? ch.Max(x => x.d) : 0f, string.Join("、", ex)));
            }
            r.diff = gone.Count + added.Count + changed.Count; return r;
        }
        static string Last(Item x) => x.path.Substring(x.path.LastIndexOf('/') + 1) + $"({x.pos.x:F1} {x.pos.z:F1})";

        /// <summary>作り直しが書き直す、町のほかのファイル（材質・プレハブ・形）の中身（改行の違いは除く）。</summary>
        static Dictionary<string, string> Files()
        {
            var d = new Dictionary<string, string>(); using var md5 = MD5.Create();
            foreach (var f in Directory.EnumerateFiles("Assets/PixelCity", "*.*", SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')))
            { if (f.Contains(SeasideBuilder.CheckFolder + "/") || f.Contains("RebuildCheck")) continue; var e = Path.GetExtension(f); if (e == ".mat" || e == ".prefab") d[f] = Hash(md5, Encoding.UTF8.GetBytes(File.ReadAllText(f).Replace("\r\n", "\n"))); else if (e == ".asset" || e == ".meta" || e == ".unity" || e == ".png") d[f] = new FileInfo(f).Length.ToString(); }
            return d;
        }

        public static string Run()
        {
            SeasideCompact.On = true; if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("再生を止めてから"); string town = SeasideBuilder.ScenePath; var scene = EditorSceneManager.GetActiveScene();
            if (scene.isDirty) throw new InvalidOperationException("開いているシーンに、保存していない変更がある。保存するか、捨ててから"); if (scene.path != town) scene = EditorSceneManager.OpenScene(town, OpenSceneMode.Single);
            var sw = Stopwatch.StartNew(); var files = Files(); SeasideBuilder.DrawState(); var now = Dump(scene); string set = Settings(town); string build; double tb; Result r; string dir = PixelAssetUtil.ModelFolder + SeasideBuilder.CheckFolder;
            try
            {
                SeasideBuilder.Checking = true; double t0 = sw.Elapsed.TotalSeconds; build = SeasideBuilder.Build(); tb = sw.Elapsed.TotalSeconds - t0;
                SeasideBuilder.DrawState(); r = Compare(now, Dump(EditorSceneManager.GetActiveScene())); r.settings = Settings(SeasideBuilder.CheckScene) == set ? "同じ" : "違う";
            }
            finally
            {
                SeasideBuilder.Checking = false; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); AssetDatabase.DeleteAsset(SeasideBuilder.CheckScene); AssetDatabase.DeleteAsset(dir); SeasidePlan.Prepare(); EditorSceneManager.OpenScene(town, OpenSceneMode.Single);
            }
            var after = Files(); var touched = files.Keys.Union(after.Keys).Where(k => !files.TryGetValue(k, out var a) || !after.TryGetValue(k, out var b) || a != b).OrderBy(x => x).ToList();
            var csv = new StringBuilder("種類,今の町の数,作り直した町の数,消えた,増えた,変わった,動いた距離の最大(m),中身\n"); foreach (var x in r.rows) csv.Append(string.Join(",", x.kind, x.now, x.rebuilt, x.gone, x.added, x.changed, (x.move * 4).ToString("F3"), x.note.Replace(',', '、'))).Append('\n');
            csv.Append($"合計,{r.now},{r.rebuilt},{r.rows.Sum(x => x.gone)},{r.rows.Sum(x => x.added)},{r.rows.Sum(x => x.changed)},{r.rows.Max(x => x.move) * 4:F3},\nシーンの値（フォグ・まわりの光）,,,,,{(r.settings == "同じ" ? 0 : 1)},,{r.settings}\n作り直しで中身が変わった、ほかのファイル,,,,,{touched.Count},,{string.Join("、", touched.Take(8))}\n"); File.WriteAllText(CsvPath, csv.ToString(), new UTF8Encoding(true)); AssetDatabase.ImportAsset(CsvPath);
            bool ok = r.diff == 0 && r.settings == "同じ" && touched.Count == 0;
            return $"作り直しの確かめ：{(ok ? "同じ（違い 0）" : $"違い {r.diff}")}。物 {r.now} と {r.rebuilt}、種類 {r.rows.Count}、シーンの値 {r.settings}、中身が変わったほかのファイル {touched.Count}。時間 {sw.Elapsed.TotalSeconds:F0}秒（うち作り直し {tb:F0}秒）。{CsvPath}\n" + string.Join("\n", r.rows.Where(x => x.gone + x.added + x.changed > 0).Select(x => $"{x.kind}：今 {x.now}・作り直し {x.rebuilt}、消えた {x.gone}・増えた {x.added}・変わった {x.changed}（最大 {x.move * 4:F3}m）{x.note}")) + (touched.Count > 0 ? "\n変わったファイル：" + string.Join("、", touched.Take(20)) : "");
        }
    }
}
