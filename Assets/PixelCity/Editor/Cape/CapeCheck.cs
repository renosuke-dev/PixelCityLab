using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：土台の確かめ。開いている岬のシーンの形（MeshFilter）を、計算だけで調べる。シーンは変えない。
    /// - Holes：4つの向きから、画面の1画素ごとに、いちばん手前の面を求める。それが裏向き（描かれない面）なら、中が見えている＝穴。両面の材質（草・葉）は除く。
    /// - Keep・Flat・Overflow・Screen：空けておく所、歩ける平らな面、台からはみ出す岩、画面の中の大きさ（段1 その1c で足した）。
    /// - Stairs：階段の1段ごとに、上に人の背丈の高さまで物がないか、段の高さが決めた数字と同じかを調べる。
    /// - Carved：彫った崖の岩と、崖の草が、空けておく所に入りこんでいないか（段1 その2a で足した）。
    /// - Plants：組み合わせ A の草木が、空けておく所と、人の歩く所に入りこんでいないか（段1 その2b で足した）。
    /// - Untextured：絵のない材質の面。
    /// この中の「人の背丈」は、1P＝54ドットのこと（人が 0.7P になった 2026-12-28 のあとも、調べる高さは変えていない）。Screen の「人の背丈（画素）」だけは、今の人の大きさ（CapePlan.Human）。
    /// </summary>
    public static class CapeCheck
    {
        struct Tri { public Vector3 a, b, c; public int obj; }
        static List<Tri> Collect(out List<string> names, Func<Renderer, Material, bool> use)
        {
            names = new List<string>(); var o = new List<Tri>();
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var r = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh; if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy || m == null) continue; var v = m.vertices; var w = mf.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = w.MultiplyPoint3x4(v[i]); bool flip = w.determinant < 0; int id = -1;
                for (int s = 0; s < m.subMeshCount; s++) { var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (mat == null || !use(r, mat)) continue; if (id < 0) { id = names.Count; names.Add((mf.transform.parent ? mf.transform.parent.name + "/" : "") + mf.name); } var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) o.Add(new Tri { a = v[t[i]], b = v[t[flip ? i + 2 : i + 1]], c = v[t[flip ? i + 1 : i + 2]], obj = id }); }
            }
            return o;
        }
        static bool Solid(Renderer r, Material m) => !(Mix(m) && m.GetFloat("_Ground") == 0f) && (!m.HasProperty("_Cull") || m.GetFloat("_Cull") == 2f) && (!m.HasProperty("_AlphaClip") || m.GetFloat("_AlphaClip") == 0f) && m.renderQueue < 2500;

        static bool Mix(Material m) => m != null && m.shader.name == "PixelCity/PlantMix";
        /// <summary>組み合わせ A の草木の頂点（世界の座標）と、板を広げる量（横・縦。マス）、種類（PlantMix.shader の注）。</summary>
        static IEnumerable<(Vector3 p, Vector2 o, int kind)> Leaves(MeshFilter mf) { var m = mf.sharedMesh; var v = m.vertices; var uv = new List<Vector4>(); m.GetUVs(0, uv); var ax = new List<Vector4>(); m.GetUVs(3, ax); for (int i = 0; i < v.Length; i++) yield return (mf.transform.TransformPoint(v[i]), new Vector2(uv[i].z, uv[i].w), Mathf.RoundToInt(ax[i].w)); }
        static Vector2 At(Vector3 v) => new Vector2(Vector3.Dot(v, P.R), Vector3.Dot(v, P.F)) / P.S;

        /// <summary>組み合わせ A の草木（段1 その2b）：木・低木の根元、草花の株、草の株が、空けておく所（家・倉庫・滝の口など）と、人の歩く所（踏み分け道・道・広場・階段と、その前）に入った数。木と低木の枝葉が、空けておく所の上（人の背丈の 3倍まで）に、どれだけかかるか。木の、根元から葉の先までの高さ。</summary>
        public static string Plants()
        {
            var land = new CapePlants.Land(P.UpP, P.MidP); var sb = new StringBuilder(); var all = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f => f.GetComponent<MeshRenderer>() is MeshRenderer r && r.enabled && Mix(r.sharedMaterial)).OrderBy(f => f.name).ToArray(); int Level(float y) => Mathf.Abs(y - P.Up) < 4f ? 2 : Mathf.Abs(y - P.Mid) < 4f ? 1 : Mathf.Abs(y - P.Quay) < 4f ? 0 : -1; float[] ys = { P.Quay, P.Mid, P.Up };
            bool Kept(Vector2 q, int l) => l >= 0 && P.Keeps.Any(k => k.y == ys[l] && !CapePlants.Land.Walked(k) && k.In(q, 0f)); bool Way(Vector2 q, int l) => l > 0 ? land.OnWay(q, l == 2) : l == 0 && (P.Keeps.Any(k => k.y == P.Quay && CapePlants.Land.Walked(k) && k.In(q, 0f)) || CapeWalk.OnStair(q, out _));
            foreach (var (root, name) in new[] { ("木", "木"), ("低木", "低木") }) { var t = all.Where(f => f.transform.root.name == root).Select(f => (q: At(f.transform.position), l: Level(f.transform.position.y / P.D))).ToArray(); sb.AppendLine($"{name} {t.Length}（段の上 {t.Count(e => e.l >= 0)}）：根元が、空けておく所に入った数 {t.Count(e => Kept(e.q, e.l))}、歩く所に入った数 {t.Count(e => Way(e.q, e.l))}"); }
            foreach (var f in all.Where(f => f.name.StartsWith("草（") || f.name.StartsWith("草花の株（"))) { var t = Leaves(f).Where(e => e.kind == 6).Where((e, i) => i % 4 == 0).Select(e => (q: At(e.p), l: Level(e.p.y / P.D))).ToArray(); sb.AppendLine($"{f.name} {t.Length}株：空けておく所に入った数 {t.Count(e => Kept(e.q, e.l))}、歩く所に入った数 {t.Count(e => Way(e.q, e.l))}"); }
            foreach (var f in all.Where(f => f.transform.root.name == "木" || f.transform.root.name == "低木"))
            {
                var p = f.transform.position; float y0 = p.y, top = 0, wide = 0; var deep = new Dictionary<string, float>(); foreach (var e in Leaves(f))
                {
                    bool card = e.kind == 1 || e.kind == 2 || e.kind == 5; top = Mathf.Max(top, e.p.y - y0 + (card ? e.o.y : 0f)); var q = At(e.p); float w = card ? Mathf.Abs(e.o.x) / P.S : 0f; wide = Mathf.Max(wide, (q - At(p)).magnitude + w); if (e.p.y - y0 > 3f * P.S || Level(y0 / P.D) < 0) continue;
                    foreach (var k in P.Keeps) { if (k.y != ys[Level(y0 / P.D)] || !k.In(q, w)) continue; var d = k.Local(q); float into = w + Mathf.Min(k.size.x * 0.5f - Mathf.Abs(d.x), k.size.y * 0.5f - Mathf.Abs(d.y)); deep[k.name] = Mathf.Max(deep.TryGetValue(k.name, out float v) ? v : 0f, into); }
                }
                if (f.transform.root.name == "木" || deep.Count > 0) sb.AppendLine($"  {f.name}（{At(p).x:F2},{At(p).y:F2}）：葉の先までの高さ {top / P.S:F2}、横の広がり {wide:F2}{(deep.Count > 0 ? "　枝葉がかかる：" + string.Join("、", deep.Select(d => $"{d.Key} {d.Value:F2}")) : "")}");
            }
            return sb.ToString();
        }

        /// <summary>滝（段1 その3b で足した）：①落ちる水と、洞窟の口の間のすき間 ②人が、滝の口の水たまりに入れないか（歩ける所の表で、始まりの位置から塗り広げて、水たまりの中へ入れるますの数）③滝の岩が、海の滝つぼと、ほかの空けておく所に入りこんでいないか。</summary>
        public static string Fall()
        {
            var home = GameObject.Find(CapeFall.Group); if (home == null) return "滝：このシーンにない\n"; float cave = CapeFall.Local(P.CaveFace[0]).x, gap = (cave - CapeFall.RightEdge) / P.Person; var map = new PixelCity.Cape.CapeWalkMap(System.IO.File.ReadAllBytes(CapeWalk.MapPath)); float body = 0.2f * P.Human - 0.01f; int nx = map.nx, ny = map.ny; Vector2 At(int i) => new Vector2(map.x0 + (i % nx + 0.5f) * map.cell, map.y0 + (i / nx + 0.5f) * map.cell); var reach = new bool[nx * ny]; var go = new Queue<int>(); { int s0 = Mathf.FloorToInt((CapeWalk.Start.y - map.y0) / map.cell) * nx + Mathf.FloorToInt((CapeWalk.Start.x - map.x0) / map.cell); reach[s0] = true; go.Enqueue(s0); } while (go.Count > 0) { int i = go.Dequeue(); foreach (int j in new[] { i - 1, i + 1, i - nx, i + nx }) if (j >= 0 && j < nx * ny && !reach[j] && map.Dist(At(j)) >= body) { reach[j] = true; go.Enqueue(j); } } int all = 0, open = 0; float near = 9f; for (int i = 0; i < nx * ny; i++) { var q = At(i); if (CapeFall.InPool(q, 1f)) { all++; if (reach[i]) open++; } else if (reach[i]) near = Mathf.Min(near, (q - CapeFall.Q(0f, -33f)).magnitude); }
            int bad = 0, n = 0; foreach (var f in GameObject.Find("崖").GetComponentsInChildren<MeshFilter>().Where(f => f.name == CapeFall.RockName || f.name == CapeStream.RockName)) foreach (var v in f.sharedMesh.vertices) { var w = f.transform.TransformPoint(v); var q = CapeWalk.Q(w); float y = w.y / P.D; n++; if (y > P.Mid + 1f && P.Keeps.Any(k => k.y == P.Mid && !k.name.EndsWith("滝の口") && k.In(q, 0f)) || y < 10f && P.SeaKeeps.Any(k => k.In(q, 0f))) bad++; }
            return $"滝：落ちる水の右の端から、洞窟の口の左の端まで {gap:F2}P、水たまりの中のます {all} のうち、始まりの位置から歩いて入れるます {open}（人が近づける、いちばん近い所は、水たまりのまん中から {near:F2}P）、滝の岩の点 {n} のうち、ほかの空けておく所・海の滝つぼに入った点 {bad}\n" + Stream();
        }
        /// <summary>沢（段1 その3d で足した）：沢の水・底・岸の土・渡る石・岩・草木の、点と根元が、空けておく所（家の場所・道・階段の前。滝の口は、のぞく）に入った数。沢の水が、草地より上に出ていないか。</summary>
        public static string Stream()
        {
            var home = GameObject.Find(CapeStream.Group); if (home == null) return ""; var sb = new StringBuilder("沢："); int all = 0; bool Kept(Vector2 q) => P.Keeps.Any(k => k.y == P.Mid && !k.name.EndsWith("滝の口") && k.In(q, 0f)); foreach (var f in home.GetComponentsInChildren<MeshFilter>().Concat(GameObject.Find("崖").GetComponentsInChildren<MeshFilter>().Where(f => f.name == CapeStream.RockName))) { if (f.name == "泉の濡れた岩") continue; int c = f.sharedMesh.vertices.Count(v => v.y > (P.Mid - 20f) * P.D && Kept(CapeWalk.Q(v))); all += c; sb.Append($"{f.name} {c}・"); }
            var g = GameObject.Find("草と花/沢の草木"); int gn = 0, gb = 0; if (g != null) foreach (var e in Leaves(g.GetComponent<MeshFilter>()).Where(e => e.kind == 6).Where((e, i) => i % 4 == 0)) { gn++; if (Kept(At(e.p))) gb++; } all += gb; var w = home.transform.Find("沢の水").GetComponent<MeshFilter>().sharedMesh; float top = w.vertices.Where((v, i) => w.normals[i].y > 0.99f).Max(v => v.y) / P.D; return $"{sb}水辺の草木 {gb}（{gn}株）。空けておく所に入った点の合計 {all}。水の面のいちばん高い所 {top:F1}ドット（草地 {P.Mid:F0}）\n" + CapeStream.Stats() + "\n";
        }
        /// <summary>段1 その3a：海（CapeSea）。ます 0.05 ごとに、①水の所で、下に底も岩もない所、②底が、海の面より上に出ている所（岸から 0.1 より離れた水の所）、③水の面が2枚以上あるか（前の海が見えていないか）、④水の中の石が、空けておく所に入った数（作り直したあとだけ数えられる）、⑤いちばん下の形が、台の底より下へ出ていないか。</summary>
        public static string Sea()
        {
            var bed = Collect(out _, (r, m) => r.name == "海の底と水中の岩" || r.name == "岸壁の水中の壁"); if (bed.Count == 0) return "海の底は、ない（前の海）\n"; var land = Collect(out _, (r, m) => r.transform.root.name == "崖" || r.transform.root.name == "歩ける面" || r.name == CapeHarbor.Mole || r.name == CapeHarbor.Rubble); /* 段2 その3b：防波堤と、波を消す石も、陸（水の上へ張り出した石の下は、崖の岩と同じく、数えない） */ var (hb, ob) = Map(bed, 1e6f); var (hl, ol) = Map(land, 1e6f); var g = CapeSea.Measure(CapeSea.Slice(0f)); int water = 0, hole = 0, over = 0; string at = "";
            for (int i = 0; i < hb.Length; i++) { var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (!P.Inside(P.Base, q) || P.EdgeDist(P.Base, q) < 0.03f || g.Read(g.all, q) < 0.05f || ol[i] >= 0 && hl[i] > 0.5f) continue; water++; if (ob[i] < 0 && !(ol[i] >= 0)) { hole++; at = q.ToString("F2"); } if (ob[i] >= 0 && hb[i] > 0.2f && g.Read(g.all, q) > 0.1f) over++; }
            var face = Collect(out var fn, (r, m) => r.name == "海の水面" || r.name == "海の面" || r.name == "岸の近くの海"); float low = bed.Min(t => Mathf.Min(t.a.y, Mathf.Min(t.b.y, t.c.y))) / P.D; var st = CapeSea.StonesPut; int bad = st == null ? -1 : st.Count(e => CapeSea.QuayFront(e.p, 0f) || CapeSea.CaveFront(e.p, 0f) || P.SeaKeeps.Any(k => k.name.Contains("滝つぼ") && k.In(e.p, 0f)));
            return $"海：水のます {water}、下に底も岩もないます {hole}{(hole > 0 ? "（例 " + at + "）" : "")}、底が海の面より上に出たます {over}、見えている水の面 {fn.Distinct().Count()}つ（{string.Join("、", fn.Distinct())}）、水の中の石 {(st == null ? "（作り直したあとだけ数えられる）" : st.Count + "個のうち、空けておく所に入った物 " + bad)}、いちばん低い所 {low:F1}ドット（台の底 {P.Bottom:F0}）\n";
        }

        /// <summary>
        /// 段2 その2：家・倉庫・低い建物。
        /// ① 建物の形（足もとから 1〜50ドット＝人の背丈まで）が、空けておく所（自分の場所のほか）・土の道・階段・沢の水・滝の口・ほかの建物・割り付けの予約の箱に入った点の数。
        /// ② 草・花の株の根元が、建物の中に入った数。木と低木の幹が、建物から 0.1P 以内にある数。
        /// ③ 扉の前（扉から 0.42P）へ、始まりの位置から歩いて行けるか。④ せまい所（低い建物と倉庫の間）の、人の中心が通れる幅。
        /// </summary>
        public static string Houses()
        {
            if (!CapeHouses.Here) return "建物：このシーンにない\n"; var sb = new StringBuilder("建物：\n"); var land = new CapePlants.Land(P.UpP, P.MidP); var boxes = System.IO.File.ReadAllLines(CapeBuilder.Folder + "/Cape_Layout.txt").Where(l => (l.StartsWith("共\t") || l.StartsWith("イ\t")) && !l.StartsWith("共\t建物") && !l.StartsWith("共\t明かり")).Select(l => l.Split('\t')).Select(c => { float F(int i) => float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture); return (name: c[2], y: F(5), k: new CapePlan.Keep { c = new Vector2(F(3), F(4)), size = new Vector2(F(6), F(7)), ang = F(9) }); }).ToArray();
            foreach (var l in CapeHouses.Lots)
            {
                var hit = new Dictionary<string, HashSet<Vector2Int>>(); void Hit(string n, Vector2 q) { if (!hit.TryGetValue(n, out var s)) hit[n] = s = new HashSet<Vector2Int>(); s.Add(new Vector2Int(Mathf.FloorToInt(q.x / 0.02f), Mathf.FloorToInt(q.y / 0.02f))); } var mf = GameObject.Find("建物/" + CapeHouses.ObjectName(l)).GetComponent<MeshFilter>(); float low = 1e9f, top = -1e9f; string own = l.name.StartsWith("家") ? "家の場所 " + l.name.Substring(1) : "倉庫の場所";
                var cells = new HashSet<Vector2Int>(); foreach (var t in CapeWalk.Tris(mf)) CapeWalk.Points(t.a, t.b, t.c, 0.02f, p => { float y = p.y / P.D - l.y; low = Mathf.Min(low, y); top = Mathf.Max(top, y); if (y < 1f || y > 50f) return; var q = CapeWalk.Q(p); cells.Add(new Vector2Int(Mathf.FloorToInt(q.x / 0.02f), Mathf.FloorToInt(q.y / 0.02f))); }); foreach (var cell in cells) // 上から見て、同じ所は1回だけ
                {
                    var q = new Vector2(cell.x + 0.5f, cell.y + 0.5f) * 0.02f; foreach (var k in P.Keeps) if (k.y == l.y && !k.name.EndsWith(own) && k.In(q, 0f)) Hit(k.name, q); if (l.y == P.Mid && land.PathEdge(q, false) < 0f) Hit("土の道", q); if (CapeWalk.OnStair(q, out _)) Hit("階段", q); if (l.y == P.Mid && CapeStream.InWater(q)) Hit("沢の水", q); foreach (var o in CapeHouses.Lots) if (o != l && o.y == l.y && o.Out(q) < 0f) Hit(o.name, q); foreach (var b in boxes) if (Mathf.Abs(b.y - l.y) < 30f && b.k.In(q, 0f)) Hit("予約・" + b.name, q);
                }
                sb.AppendLine($"  {l.name}：高さ {low:F1}〜{top:F1}ドット、入った所 {(hit.Count == 0 ? "なし" : string.Join("、", hit.Select(h => $"{h.Key} {h.Value.Count * 0.0004f:F2}P²")))}");
            }
            int inside = 0, stocks = 0, near = 0; foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f => f.GetComponent<MeshRenderer>() is MeshRenderer r && r.enabled && Mix(r.sharedMaterial))) { string rn = f.transform.root.name; if (rn == "木" || rn == "低木") { var q = At(f.transform.position); if (CapeHouses.Lots.Any(l => Mathf.Abs(f.transform.position.y / P.D - l.y) < 6f && l.Out(q) < 0.1f)) near++; continue; } foreach (var e in Leaves(f).Where(e => e.kind == 6).Where((e, i) => i % 4 == 0)) { stocks++; var q = At(e.p); if (CapeHouses.Lots.Any(l => Mathf.Abs(e.p.y / P.D - l.y) < 6f && l.Out(q) < 0f)) inside++; } }
            sb.AppendLine($"  草・花の株 {stocks} のうち、根元が建物の中に入った数 {inside}。建物から 0.1P 以内の木と低木 {near}");
            var map = new PixelCity.Cape.CapeWalkMap(System.IO.File.ReadAllBytes(CapeWalk.MapPath)); float body = 0.2f * P.Human - 0.01f; int nx = map.nx, ny = map.ny; Vector2 C(int i) => new Vector2(map.x0 + (i % nx + 0.5f) * map.cell, map.y0 + (i / nx + 0.5f) * map.cell); int Ix(Vector2 q) => Mathf.FloorToInt((q.y - map.y0) / map.cell) * nx + Mathf.FloorToInt((q.x - map.x0) / map.cell); var reach = new bool[nx * ny]; var go = new Queue<int>(); reach[Ix(CapeWalk.Start)] = true; go.Enqueue(Ix(CapeWalk.Start)); while (go.Count > 0) { int i = go.Dequeue(); foreach (int j in new[] { i - 1, i + 1, i - nx, i + nx }) if (j >= 0 && j < nx * ny && !reach[j] && map.Dist(C(j)) >= body) { reach[j] = true; go.Enqueue(j); } }
            sb.AppendLine("  扉の前へ、始まりの位置から歩いて行けるか：" + string.Join("、", CapeHouses.Doors(0.42f).Select(d => { float best = 9f; for (int i = 0; i < reach.Length; i++) if (reach[i]) best = Mathf.Min(best, (C(i) - d.at).magnitude); return $"{d.name} {(reach[Ix(d.at)] ? "行ける" : $"★行けない（いちばん近い所まで {best:F2}P）")}"; })));
            var shed = CapeHouses.Lots.First(l => l.name == "低い建物"); float w0 = 9f; for (float z = -0.45f; z <= 0.45f; z += 0.05f) { int n = 0; for (float x = 0f; x < 0.75f; x += 0.01f) { var q = shed.At(shed.w * 0.5f / P.Person + x, z); if (reach[Ix(q)]) n++; } w0 = Mathf.Min(w0, n * 0.01f); } sb.AppendLine($"  低い建物と倉庫の間：人の中心が通れる幅の、いちばんせまい所 {w0:F2}P（人の半径 {0.2f * P.Human:F2}P は、引いたあと）"); return sb.ToString();
        }

        /// <summary>段2 その2：固定アングル（基準）で、建物が画面のどこに写り、うしろの何を、どれだけ隠すか。png に、建物ごとの色の絵（赤＝建物の番号×40）を書く。物の画素は、1画素ごとに、いちばん手前の面で数える（草と花は、のぞく）。</summary>
        public static string HouseView(string png)
        {
            const int W = 1280, H = 720; float px = H * 0.5f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad); var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0); var eye = CapeBuilder.Eye; var inv = Quaternion.Inverse(rot); Vector3 Pr(Vector3 p) { var a = inv * (p - eye); return new Vector3(W * 0.5f + a.x / a.z * px, H * 0.5f + a.y / a.z * px, 1f / a.z); }
            var tris = Collect(out var names, (r, m) => !Mix(m) && r.transform.root.name != "草と花" && (m.renderQueue < 2900 || r.name == "海の水面" || r.name.StartsWith("滝の水"))); var road = Collect(out _, (r, m) => m.name.StartsWith("M_sea_trail_dirt")); names.Add("土の道"); foreach (var t in road) { var q = t; q.obj = names.Count - 1; q.a.y += 0.0004f; q.b.y += 0.0004f; q.c.y += 0.0004f; tris.Add(q); } var lots = CapeHouses.Lots; var id = lots.Select(l => names.FindIndex(n => n.EndsWith(CapeHouses.ObjectName(l)))).ToArray();
            (float[] z, int[] o) Ras(Func<Tri, bool> use) { var z = new float[W * H]; var o = Enumerable.Repeat(-1, W * H).ToArray(); foreach (var t in tris) { if (!use(t)) continue; Vector3 a = Pr(t.a), b = Pr(t.b), c = Pr(t.c); float det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (det >= -1e-6f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / det, v = ((b.x - a.x) * (qy - a.y) - (qx - a.x) * (b.y - a.y)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float d = a.z + (b.z - a.z) * u + (c.z - a.z) * v; int i = y * W + x; if (d > z[i]) { z[i] = d; o[i] = t.obj; } } } return (z, o); }
            var all = Ras(t => true); var back = Ras(t => Array.IndexOf(id, t.obj) < 0); var sb = new StringBuilder(); var img = new Color32[W * H]; for (int k = 0; k < id.Length; k++)
            {
                var own = Ras(t => t.obj == id[k]).o; int x0 = W, x1 = -1, y0 = H, y1 = -1, sum = 0, seen = 0; for (int i = 0; i < own.Length; i++) { if (own[i] < 0) continue; sum++; int x = i % W, y = i / W; x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); if (all.o[i] == id[k]) { seen++; img[i] = new Color32((byte)(40 * (k + 1)), 0, 0, 255); } } sb.AppendLine($"{lots[k].name}：幅 {x1 - x0 + 1}・高さ {y1 - y0 + 1}画素（x {x0}〜{x1}、上から {H - 1 - y1}〜{H - 1 - y0}）、見えている {seen}画素（{100f * seen / Mathf.Max(1, sum):F0}%）");
                foreach (var o in lots[k].s.open) { Vector3 V(float s, float y) { var (q, _) = lots[k].Foot(o.side, s, 1f); return Pr(P.W(q, lots[k].y + y)); } Vector3 a = V(o.s - o.w * 0.5f, o.y), b = V(o.s + o.w * 0.5f, o.y), c = V(o.s - o.w * 0.5f, o.y + o.h); if ((b.x - a.x) > 0.5f) sb.AppendLine($"    {(o.kind == 'w' ? "窓" : o.kind == 'a' ? "上が丸い窓" : o.kind == 'v' ? "妻の小さい口" : "扉")}（{o.side}、{o.w / P.Person:F2}×{o.h / P.Person:F2}P）：{Mathf.Abs(b.x - a.x):F1}×{Mathf.Abs(c.y - a.y):F1}画素"); }
            }
            var was = back.o.Where(v => v >= 0).GroupBy(v => names[v]).ToDictionary(g => g.Key, g => g.Count()); var gone = new Dictionary<string, int[]>(); for (int i = 0; i < W * H; i++) { int k = Array.IndexOf(id, all.o[i]); if (k < 0 || back.o[i] < 0) continue; string n = names[back.o[i]]; if (!gone.TryGetValue(n, out var g)) gone[n] = g = new int[id.Length]; g[k]++; } sb.AppendLine("うしろの物を隠す割合（その物の、前に見えていた画素のうち）："); foreach (var g in gone.OrderByDescending(g => (float)g.Value.Sum() / was[g.Key])) sb.AppendLine($"  {g.Key}：{100f * g.Value.Sum() / was[g.Key]:F1}%（{g.Value.Sum()}／{was[g.Key]}画素。{string.Join("・", g.Value.Select((v, k) => (v, k)).Where(v => v.v > 0).Select(v => $"{lots[v.k].name} {v.v}"))}）");
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.SetPixels32(img); System.IO.File.WriteAllBytes(png, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); return sb.ToString();
        }

        public static string Holes(float dist)
        {
            const int W = 1280, H = 720; var tris = Collect(out var names, (r, m) => Solid(r, m) || r.name == "海の水面"); /* 段1 その3a：海の面は透明なので、名前で足す（崖の材質は、前から数えていない。その向こうに、海の面があるかを見ている） */ var sb = new StringBuilder($"面 {tris.Count}\n"); float px = H * 0.5f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad);
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(P.Pitch, P.Yaw + k * 90, 0); var eye = CapeBuilder.Focus - rot * Vector3.forward * (dist * P.Back(k)); var inv = Quaternion.Inverse(rot); var z = new float[W * H]; var hit = new int[W * H]; // z は 1/奥行き。hit は、表なら 物の番号+1、裏ならその負
                foreach (var t in tris)
                {
                    Vector3 a = inv * (t.a - eye), b = inv * (t.b - eye), c = inv * (t.c - eye); if (a.z < 0.1f || b.z < 0.1f || c.z < 0.1f) continue; float ax = W * 0.5f + a.x / a.z * px, ay = H * 0.5f + a.y / a.z * px, bx = W * 0.5f + b.x / b.z * px, by = H * 0.5f + b.y / b.z * px, cx = W * 0.5f + c.x / c.z * px, cy = H * 0.5f + c.y / c.z * px;
                    float det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay); if (Mathf.Abs(det) < 1e-5f) continue; bool front = det < 0; int x0 = Mathf.Max(0, (int)Mathf.Min(ax, Mathf.Min(bx, cx))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(ax, Mathf.Max(bx, cx)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(ay, Mathf.Min(by, cy))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(ay, Mathf.Max(by, cy)) + 1); float ia = 1f / a.z, ib = 1f / b.z, ic = 1f / c.z;
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - ax) * (cy - ay) - (cx - ax) * (qy - ay)) / det, v = ((bx - ax) * (qy - ay) - (qx - ax) * (by - ay)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float d = ia + (ib - ia) * u + (ic - ia) * v; int i = y * W + x; if (d > z[i] + (front ? -2e-6f : 2e-6f)) { z[i] = d; hit[i] = front ? t.obj + 1 : -(t.obj + 1); } /* 同じ奥行きなら、表の面を取る（水の断面と、その内がわの壁） */ }
                }
                var back = hit.Select((h, i) => (h, i)).Where(q => q.h < 0).ToList(); sb.AppendLine($"向き {P.Yaw + k * 90}°：物のある画素 {hit.Count(h => h != 0)}、裏の面が手前の画素 {back.Count}" + (back.Count > 0 ? "　" + string.Join("、", back.GroupBy(q => q.h).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{names[-g.Key - 1]} {g.Count()}（例 {g.First().i % W},{H - 1 - g.First().i / W}）")) : ""));
            }
            return sb.ToString();
        }

        /// <summary>真下へ下ろした線が、最初に当たる高さ（ドット）と物。from：始める高さ（ドット）。</summary>
        static (float y, int obj) Down(List<Tri> t, Vector3 p, float from)
        {
            float best = -1e9f; int o = -1; float top = from * P.D; foreach (var q in t) { float d = (q.b.x - q.a.x) * (q.c.z - q.a.z) - (q.c.x - q.a.x) * (q.b.z - q.a.z); if (Mathf.Abs(d) < 1e-9f) continue; float u = ((p.x - q.a.x) * (q.c.z - q.a.z) - (q.c.x - q.a.x) * (p.z - q.a.z)) / d, v = ((q.b.x - q.a.x) * (p.z - q.a.z) - (p.x - q.a.x) * (q.b.z - q.a.z)) / d; if (u < 0 || v < 0 || u + v > 1) continue; float y = q.a.y + (q.b.y - q.a.y) * u + (q.c.y - q.a.y) * v; if (y <= top && y > best) { best = y; o = q.obj; } } return (best / P.D, o);
        }
        /// <summary>階段と踊り場：段の高さ、つながり、ふさぐ物。幅の中の 7点 × 1段ごと。</summary>
        public static string Stairs()
        {
            var all = Collect(out var names, (r, m) => true); var sb = new StringBuilder(); int bad = 0, n = 0; var why = new List<string>(); float prev = P.Quay, maxRise = 0; var line = new List<(bool low, float x, float y, string s)>(); int nl = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), nh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser); float xe = (nl - 1) * P.Tread + 4f, xt = (nh - 1) * P.Tread + 4f;
            line.Add((true, -16f, P.Quay, "岸壁")); for (int i = 0; i < nl; i++) line.Add((true, i * P.Tread + (i == nl - 1 ? 2f : 5f), P.Quay + (i + 1) * P.Riser, $"下 {i + 1}段目")); foreach (float x in new[] { P.LandL * 0.2f, P.LandL * 0.5f, P.LandL * 0.8f }) line.Add((true, xe + x, P.Mid, "踊り場"));
            line.Add((false, -16f, P.Mid, "中の段")); for (int i = 0; i < nh; i++) line.Add((false, i * P.Tread + (i == nh - 1 ? 2f : 5f), P.Mid + (i + 1) * P.Riser, $"上 {i + 1}段目")); line.Add((false, xt + 8f, P.Up, "上の端")); line.Add((false, xt + 26f, P.Up, "上の段"));
            foreach (var (low, x, y, s) in line) { maxRise = Mathf.Max(maxRise, Mathf.Abs(y - prev)); prev = y; for (int k = 0; k < 7; k++) { n++; float z = 4f + k * (P.StairW - 8f) / 6f; var h = Down(all, P.W(low ? P.Low(x, z) : P.High(x, z)), y + P.Person); if (Mathf.Abs(h.y - y) > 1.2f) { bad++; if (why.Count < 12) why.Add($"{s} の {k + 1}点目：高さ {h.y:F1}（決めた高さ {y}）{(h.obj >= 0 ? names[h.obj] : "なし")}"); } } }
            prev = P.Quay; var bl = new List<(float z, float y, string s)> { (-16f, P.Quay, "岸壁") }; for (int i = 0; i + 1 < P.BeachStepN; i++) bl.Add((i * P.Tread + 5f, P.Quay - (i + 1) * P.Riser, $"砂浜へ {i + 1}段目")); foreach (float z in new[] { 3f, 14f, 27f }) bl.Add(((P.BeachStepN - 1) * P.Tread + z, P.BeachTop, "砂")); int nb = 0, bb = 0; float rb = 0;
            foreach (var (z, y, s) in bl) { rb = Mathf.Max(rb, Mathf.Abs(y - prev)); prev = y; for (int k = 0; k < 7; k++) { nb++; float x = (k / 6f - 0.5f) * (P.BeachStairW - 8f); var h = Down(all, P.W(P.BeachStep(x, z)), y + P.Person); if (Mathf.Abs(h.y - y) > 1.2f) { bb++; if (why.Count < 12) why.Add($"{s} の {k + 1}点目：高さ {h.y:F1}（決めた高さ {y}）{(h.obj >= 0 ? names[h.obj] : "なし")}"); } } }
            return $"砂浜への階段：段 {P.BeachStepN}、調べた点 {nb}、合わない点 {bb}、となりとの高さの差の最大 {rb}ドット。上の2本：調べた点 {n}、高さが合わない・上に物がある点 {bad}、となりとの高さの差の最大 {maxRise}ドット\n" + string.Join("\n", why);
        }

        // ---- 上から見た高さの表（ます 0.05）。1点ずつ線を下ろすより、ずっと速い ----
        const float Cell = 0.05f, X0 = -15f, Y0 = -11f; const int NX = 720, NY = 420; /* 段2 その1b：広げた台（右の縁 19.2）まで */
        /// <summary>それぞれのますで、from（ドット）より低い面のうち、いちばん高い面の高さ（ドット）と物。立った面（柵の横木の側面など）も、ますにかかれば数える。</summary>
        static (float[] y, int[] obj) Map(List<Tri> tris, float from)
        {
            var y = Enumerable.Repeat(-1e9f, NX * NY).ToArray(); var o = Enumerable.Repeat(-1, NX * NY).ToArray();
            Vector3 L(Vector3 p) => new Vector3((Vector3.Dot(p, P.R) / P.S - X0) / Cell, p.y / P.D, (Vector3.Dot(p, P.F) / P.S - Y0) / Cell);
            void Set(int x, int z, float h, int id) { if (x < 0 || z < 0 || x >= NX || z >= NY || h > from) return; int i = z * NX + x; if (h > y[i]) { y[i] = h; o[i] = id; } }
            foreach (var t in tris)
            {
                Vector3 a = L(t.a), b = L(t.b), c = L(t.c); if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > from) continue; float d = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                if (Mathf.Abs(d) > 1e-4f) { int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(NX - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), z0 = Mathf.Max(0, (int)Mathf.Min(a.z, Mathf.Min(b.z, c.z))), z1 = Mathf.Min(NY - 1, (int)Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + 1); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qz = z + 0.5f, u = ((qx - a.x) * (c.z - a.z) - (c.x - a.x) * (qz - a.z)) / d, v = ((b.x - a.x) * (qz - a.z) - (qx - a.x) * (b.z - a.z)) / d; if (u < 0 || v < 0 || u + v > 1) continue; Set(x, z, a.y + (b.y - a.y) * u + (c.y - a.y) * v, t.obj); } }
                // 細い物・立った面：辺の上の点も置く
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) { int n = Mathf.Min(400, (int)(new Vector2(q.x - p.x, q.z - p.z).magnitude * 1.5f) + 1); for (int k = 0; k <= n; k++) { var s = Vector3.Lerp(p, q, k / (float)n); Set((int)s.x, (int)s.z, s.y, t.obj); } }
            }
            return (y, o);
        }
        /// <summary>砂浜（海面から 0.5ドットより上で、上から見えている砂）の、横・奥行き・面積。その1d で足した。</summary>
        public static string Beach()
        {
            var all = Collect(out var names, (r, m) => r.transform.root.name != "草と花"); var (h, o) = Map(all, P.Quay + P.Person); var on = h.Select((v, i) => o[i] >= 0 && v > 0.5f && names[o[i]].EndsWith("砂浜")).ToArray(); var id = Enumerable.Range(0, on.Length).Where(i => on[i]).ToList(); if (id.Count == 0) return "砂浜がない\n"; int a = id.Min(i => i % NX), b = id.Max(i => i % NX), c = id.Min(i => i / NX), d = id.Max(i => i / NX); var col = id.GroupBy(i => i % NX).Select(g => g.Count() * Cell).OrderBy(v => v).ToList();
            return $"砂浜：横 {(b - a + 1) * Cell:F2}（{X0 + a * Cell:F1}〜{X0 + (b + 1) * Cell:F1}）、奥 {Y0 + c * Cell:F1}〜{Y0 + (d + 1) * Cell:F1}、奥行き 最大 {col.Last():F2}・真ん中の値 {col[col.Count / 2]:F2}、面積 {id.Count * Cell * Cell:F1}、いちばん高い所 {id.Max(i => h[i]):F1}ドット\n";
        }

        /// <summary>入り江（その1d で足した）：海に空けた所に物がないか。滝の崖が、固定アングルで手前の物に隠れない割合。洞窟の場所の、岩の出っぱり。</summary>
        public static string Inlet(float dist)
        {
            var sb = new StringBuilder(); var land = Collect(out var names, (r, m) => r.transform.root.name != "海と台"); var (h, o) = Map(land, 1e6f); foreach (var k in P.SeaKeeps) { int n = 0, bad = 0; var who = new Dictionary<string, int>(); for (int i = 0; i < h.Length; i++) { var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (!k.In(q, 0f)) continue; n++; if (o[i] < 0 || h[i] <= 0.5f) continue; bad++; string w = names[o[i]]; who[w] = (who.TryGetValue(w, out int v) ? v : 0) + 1; } sb.AppendLine($"{k.name}（{k.size.x}×{k.size.y}、中心 {k.c.x},{k.c.y}、向き {k.ang}°）：点 {n}、物がかかる点 {bad} {string.Join("、", who.Select(w => w.Key + " " + w.Value))}"); }
            // 滝の崖の前の、海の奥行き（崖の岩の先から、陸に当たるまで）
            var deep = new List<float>(); for (float r = P.FallFace[0].x + 0.1f; r < P.FallFace[1].x - 0.05f; r += Cell) { int x = (int)((r - X0) / Cell), z = (int)((P.FallFace[0].y - Y0) / Cell); while (z > 0 && o[z * NX + x] >= 0 && h[z * NX + x] > 0.5f) z--; int z0 = z; while (z > 0 && !(o[z * NX + x] >= 0 && h[z * NX + x] > 0.5f) && P.Inside(P.Base, new Vector2(r, Y0 + z * Cell))) z--; deep.Add((z0 - z) * Cell); } sb.AppendLine($"滝の崖の前の海の奥行き：いちばん狭い所 {deep.Min():F2}、真ん中の値 {deep.OrderBy(v => v).ElementAt(deep.Count / 2):F2}");
            // 固定アングルの奥行きの絵（中の段の崖と海は除く）と、崖の面の点を比べる
            const int W = 1280, H = 720; float px = H * 0.5f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad); var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0); var eye = CapeBuilder.Focus - rot * Vector3.forward * dist; var inv = Quaternion.Inverse(rot); var zb = new float[W * H]; var hit = new int[W * H]; int skip = names.FindIndex(n => n.EndsWith("中の段の崖")); Vector3 Pr(Vector3 p) { var a = inv * (p - eye); return new Vector3(W * 0.5f + a.x / a.z * px, H * 0.5f + a.y / a.z * px, 1f / a.z); }
            foreach (var t in land) { if (t.obj == skip) continue; Vector3 a = Pr(t.a), b = Pr(t.b), c = Pr(t.c); float det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(det) < 1e-5f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / det, v = ((b.x - a.x) * (qy - a.y) - (qx - a.x) * (b.y - a.y)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float d = a.z + (b.z - a.z) * u + (c.z - a.z) * v; int i = y * W + x; if (d > zb[i]) { zb[i] = d; hit[i] = t.obj; } } }
            var m = GameObject.Find("崖/中の段の崖").GetComponent<MeshFilter>(); var vs = m.sharedMesh.vertices.Select(q => m.transform.TransformPoint(q)).ToArray();
            foreach (var (name, f, top) in new[] { ("滝の崖", P.FallFace, P.Mid / P.Person), ("洞窟の場所", P.CaveFace, P.CaveH) })
            {
                Vector2 t = (f[1] - f[0]).normalized, n = new Vector2(t.y, -t.x); float len = (f[1] - f[0]).magnitude, most = 0; foreach (var q in vs) { var r = new Vector2(Vector3.Dot(q, P.R), Vector3.Dot(q, P.F)) / P.S - f[0]; float a = Vector2.Dot(r, t), e = Vector2.Dot(r, n); if (a > 0 && a < len && e > -0.5f && e < 1.2f && q.y / P.S < top && q.y >= 0) most = Mathf.Max(most, e * P.Person); }
                int all = 0, seen = 0; var who = new Dictionary<string, int>(); for (float a = 0.02f; a < len; a += 0.04f) for (float y = 0.02f; y < top; y += 0.04f) { all++; var s = Pr(P.W(f[0] + t * a + n * (most / P.Person), y * P.Person)); int i = (int)s.y * W + (int)s.x; if (s.x < 0 || s.x >= W || s.y < 0 || s.y >= H) continue; if (zb[i] <= s.z * 1.0005f) { seen++; continue; } string w = names[hit[i]]; who[w] = (who.TryGetValue(w, out int v) ? v : 0) + 1; }
                sb.AppendLine($"{name}：幅 {len:F2}、高さ {top:F2}、固定アングルで手前の物に隠れない割合 {100f * seen / all:F1}%（隠す物：{string.Join("、", who.OrderByDescending(w => w.Value).Take(5).Select(w => $"{w.Key} {100f * w.Value / all:F1}%"))}）、岩の出っぱり 最大 {most:F1}ドット");
            }
            return sb.ToString();
        }

        /// <summary>段1 その2a：彫った崖の岩と、崖の草・花・つる・低木が、空けておく所に入りこんでいないか。平らな所は、床から人の背丈の 1.5倍の高さまで。滝の崖と洞窟の口は、面の前 0.8 まで（草だけを数える。岩の出っぱりは Inlet で見る）。</summary>
        public static string Carved()
        {
            var rock = Collect(out _, (r, m) => r.transform.root.name == "崖"); var pts = new List<(Vector2 q, float y, string k)>(); Vector2 Q(Vector3 v) => new Vector2(Vector3.Dot(v, P.R), Vector3.Dot(v, P.F)) / P.S; var hang = GameObject.Find("草と花/崖の縁の草とつる"); if (hang != null) foreach (var v in hang.GetComponent<MeshFilter>().sharedMesh.vertices) { var w = hang.transform.TransformPoint(v); pts.Add((Q(w), w.y / P.D, "垂れる草・つる")); }
            foreach (var b in UnityEngine.Object.FindObjectsByType<PixelBillboards>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("崖の草の区画"))) foreach (var c in b.cards) { var w = b.transform.position + c.position; pts.Add((Q(w), w.y / P.D, "草・花の板")); } foreach (var s in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(s => s.name.StartsWith("崖の低木"))) pts.Add((Q(s.position), s.position.y / P.D, "低木")); foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(f => f.name.StartsWith("崖の縁と棚の草木"))) foreach (var e in Leaves(f)) pts.Add((Q(e.p), e.p.y / P.D, e.kind == 6 ? "草・花の株" : "垂れる草・つる")); // 組み合わせ A（段1 その2b）
            var sb = new StringBuilder(); int allRock = 0, allGreen = 0; void Row(string n, float y, Func<Vector2, bool> use, float up = 1.5f) { var (h, o) = Map(rock, y + P.Person * up); int bad = 0; float most = 0; for (int i = 0; i < h.Length; i++) { if (o[i] < 0 || h[i] <= y + 2f) continue; var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (use(q)) { bad++; most = Mathf.Max(most, h[i] - y); } } var g = pts.Where(p => p.y > y + 2f && p.y < y + P.Person * up && use(p.q) || Mathf.Abs(p.y - y) <= 2f && !p.k.StartsWith("垂れる") && use(p.q)).ToList(); allRock += bad; allGreen += g.Count; sb.AppendLine($"{n}：岩のかかる点 {bad}{(bad > 0 ? $"（高さ 最大 {most:F0}ドット）" : "")}、草のかかる点 {g.Count} {string.Join("、", g.GroupBy(p => p.k).Select(z => z.Key + " " + z.Count()))}"); }
            foreach (var k in P.Keeps) Row(k.name, k.y, q => k.In(q, 0f)); foreach (var k in P.SeaKeeps) if (k.name.EndsWith("滝つぼ") || !UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Any(f => CapeRocks.Mine(f.name))) Row(k.name, 0f, q => k.In(q, 0f)); /* アーチと岩場の場所は、岩を足したあとは、数えない（段1 その2c。CapeRocks の岩は Rocks で見る） */ int nl = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), nh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser); float xl = (nl - 1) * P.Tread + 4f, xh = (nh - 1) * P.Tread + 20f; bool Box(Vector2 q, Func<float, float, Vector2> f, float x0, float x1, float z0, float z1) { Vector2 o = f(0, 0), a = f(1, 0) - o, b = f(0, 1) - o; float x = Vector2.Dot(q - o, a) / a.sqrMagnitude, z = Vector2.Dot(q - o, b) / b.sqrMagnitude; return x > x0 && x < x1 && z > z0 && z < z1; }
            Row("踊り場", P.Mid, q => Box(q, P.Low, xl, xl + P.LandL, 1f, P.LandDepth)); Row("上の階段の下り口の前", P.Up, q => Box(q, P.High, xh - 10f, xh + 34f, 1f, P.StairW - 1f)); Row("上の階段の上り口の前", P.Mid, q => Box(q, P.High, -40f, -1f, 1f, P.StairW - 1f)); Row("下の階段の上り口の前", P.Quay, q => Box(q, P.Low, -40f, -1f, 1f, P.StairW - 1f));
            for (int i = 0; i < nl; i += 3) { int j = i; Row($"下の階段 {i + 1}段目", P.Quay + (i + 1) * P.Riser + 6f, q => Box(q, P.Low, j * P.Tread, (j + 1) * P.Tread, 1f, P.StairW - 1f)); } for (int i = 0; i < nh; i += 3) { int j = i; Row($"上の階段 {i + 1}段目", P.Mid + (i + 1) * P.Riser + 6f, q => Box(q, P.High, j * P.Tread, (j + 1) * P.Tread, 1f, P.StairW - 1f)); }
            foreach (var (name, f, top) in new[] { ("滝の崖の面の前", P.FallFace, P.Mid - 2f), ("洞窟の口の前", P.CaveFace, P.CaveH * P.Person) }) { Vector2 t = (f[1] - f[0]).normalized, n = new Vector2(t.y, -t.x); float len = (f[1] - f[0]).magnitude; int g = pts.Count(p => { float a = Vector2.Dot(p.q - f[0], t), e = Vector2.Dot(p.q - f[0], n); return a > 0f && a < len && e > -0.3f && e < 0.8f && p.y > 0f && p.y < top; }); allGreen += g; sb.AppendLine($"{name}：草のかかる点 {g}"); }
            return $"空けておく所に入りこんだ岩の点 {allRock}、草の点 {allGreen}\n" + sb;
        }

        /// <summary>段1 その2c：洞窟・アーチ・海の岩（CapeRocks）。①空けておく所・砂浜・岸壁の前の海・滝の崖の前・洞窟の口の正面に、岩と、その草木が入っていないか（ます 0.05）。②海の面に占める割合。③固定アングルで、アーチの穴の中に、海か空が見える割合と、洞窟の口の画素。mask に場所を渡すと、③の印の絵を書く（赤＝穴の中の海、緑＝穴の中の空、青＝穴の中のほかの物、黄＝洞窟の中の岩、水色＝洞窟の中の海）。</summary>
        public static string Rocks(float dist, string mask = null)
        {
            var sb = new StringBuilder(); var own = Collect(out var on, (r, m) => r.transform.root.name == "崖" && CapeRocks.Mine(r.name)); if (own.Count == 0) return "洞窟・アーチ・海の岩は、ない\n"; var (h, o) = Map(own, 1e6f); var g = GameObject.Find("草と花/アーチと岩の草木"); var leaf = g == null ? new List<(Vector2 q, float y)>() : Leaves(g.GetComponent<MeshFilter>()).Select(e => (q: At(e.p), y: e.p.y / P.D)).ToList(); int all = 0, allG = 0;
            void Row(string n, float y, Func<Vector2, bool> use, Func<int, bool> of = null) { int bad = 0, c = 0; float most = 0; for (int i = 0; i < h.Length; i++) { var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (!use(q)) continue; c++; if (o[i] < 0 || h[i] <= y + 0.5f || of != null && !of(o[i])) continue; bad++; most = Mathf.Max(most, h[i]); } int lf = leaf.Count(e => use(e.q) && e.y > y); all += bad; allG += lf; sb.AppendLine($"{n}：点 {c}、岩のかかる点 {bad}{(bad > 0 ? $"（高さ 最大 {most:F0}ドット）" : "")}、草木のかかる点 {lf}"); }
            foreach (var k in P.Keeps) Row(k.name, k.y, q => k.In(q, 0f)); foreach (var k in P.SeaKeeps.Where(k => k.name.EndsWith("滝つぼ"))) Row(k.name, 0f, q => k.In(q, 0f)); Row("砂浜", 0f, q => P.Inside(P.Beach, q)); bool New(int i) => !on[i].EndsWith("洞窟の岩"); /* 洞窟の口の縁は、もとの崖の面と置きかえた岩なので、崖ぎわの行では数えない */ Row("岸壁の上（アーチ・海の岩）", P.Quay, q => P.Inside(P.QuayP, q), New);
            { var qp = P.QuayP; Row("岸壁の前の海（縁から外へ 2.0）", 0f, q => { for (int i = P.QuayFront; i < P.QuayFront + 3; i++) { Vector2 a = qp[i], c = qp[i + 1], u = (c - a).normalized, n = new Vector2(u.y, -u.x); float x = Vector2.Dot(q - a, u), z = Vector2.Dot(q - a, n); if (x >= 0f && x <= (c - a).magnitude && z > 0f && z < 2f && P.Inside(P.Base, q)) return true; } return false; }); }
            bool Front(Vector2[] f, Vector2 q, float trim, float z0, float z1) { Vector2 u = (f[1] - f[0]).normalized, n = new Vector2(u.y, -u.x); float x = Vector2.Dot(q - f[0], u), z = Vector2.Dot(q - f[0], n); return x > trim && x < (f[1] - f[0]).magnitude - trim && z > z0 && z < z1; } Row("滝の崖の前（幅いっぱい、滝つぼの向こうの端まで。アーチ・海の岩）", 0f, q => Front(P.FallFace, q, 0f, 0.05f, 2.35f), New); float half = ((P.CaveFace[1] - P.CaveFace[0]).magnitude - CapeRocks.CaveW * 2f / P.Person) * 0.5f; Row("洞窟の口の正面（口の幅、外へ 2.0。口の縁の岩は除く）", 0f, q => Front(P.CaveFace, q, half, 0f, 2f), New);
            {
                var land = Collect(out var ln, (r, m) => r.transform.root.name != "海と台" && r.transform.root.name != "草と花"); var (h2, o2) = Map(land, 1e6f); int sea = 0, rock = 0, arch = 0; for (int i = 0; i < h2.Length; i++) { var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (!P.Inside(P.Base, q)) continue; bool dry = o2[i] >= 0 && h2[i] > 0.5f; string w = dry ? ln[o2[i]] : ""; if (!dry) sea++; else if (w.EndsWith("海の岩")) { sea++; rock++; } else if (w.EndsWith("アーチの岩")) { sea++; arch++; } } sb.AppendLine($"海の面（岩を足す前に海だった所。上から見て）：{sea * Cell * Cell:F1}（P×P）、海の岩の占める割合 {100f * rock / sea:F1}%、アーチを上から見た割合 {100f * arch / sea:F1}%");
            }
            // 固定アングルの画素ごとに、いちばん手前の物を調べる（水の面も入れる。草木の板は入れない）
            const int W = 1280, H = 720; float px = H * 0.5f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad); var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0); var eye = CapeBuilder.Focus - rot * Vector3.forward * dist; var inv = Quaternion.Inverse(rot); var tris = Collect(out var names, (r, m) => !Mix(m)); var zb = new float[W * H]; var hit = Enumerable.Repeat(-1, W * H).ToArray();
            Vector3 Pr(Vector3 p) { var a = inv * (p - eye); return new Vector3(W * 0.5f + a.x / a.z * px, H * 0.5f + a.y / a.z * px, 1f / a.z); }
            foreach (var t in tris) { Vector3 a = Pr(t.a), b = Pr(t.b), c = Pr(t.c); float det = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(det) < 1e-6f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 1); for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / det, v = ((b.x - a.x) * (qy - a.y) - (qx - a.x) * (b.y - a.y)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float d = a.z + (b.z - a.z) * u + (c.z - a.z) * v; int i = y * W + x; if (d > zb[i]) { zb[i] = d; hit[i] = t.obj; } } }
            var pic = mask != null ? new Color32[W * H] : null; if (pic != null) for (int i = 0; i < pic.Length; i++) pic[i] = new Color32(0, 0, 0, 255); int hs = 0, hk = 0, hr = 0, cr = 0, cs = 0, cx0 = W, cx1 = 0, cy0 = H, cy1 = 0; var who = new Dictionary<string, int>(); bool hasArch = on.Any(n => n.EndsWith("アーチの岩")), hasCave = on.Any(n => n.EndsWith("洞窟の岩")); Vector2 fa = P.CaveFace[0], ft = (P.CaveFace[1] - fa).normalized, fn = new Vector2(ft.y, -ft.x); float fl = (P.CaveFace[1] - fa).magnitude;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x; var dir = rot * new Vector3((x + 0.5f - W * 0.5f) / px, (y + 0.5f - H * 0.5f) / px, 1f); string n = hit[i] >= 0 ? names[hit[i]] : ""; bool water = n.EndsWith("海の面") || n.EndsWith("岸の近くの海") || n.EndsWith("台の断面") || n.EndsWith("海の水面") || n.EndsWith("海の底と水中の岩") || n.EndsWith("岸壁の水中の壁");
                if (hasArch)
                {
                    // 穴の手前の口（岩の前の面の位置の、穴の形）を通る画素
                    Vector3 l0 = Loc(eye), l1 = Loc(eye + dir), q0 = CapeRocks.ArchQ(l0), q1 = CapeRocks.ArchQ(l1) - q0; float t = 0f; Vector3 q = default; if (Mathf.Abs(q1.z) > 1e-5f) { t = (CapeRocks.ArchT + 3f - q0.z) / q1.z; q = q0 + q1 * t; }
                    if (t > 0f && q.y > 0f && CapeRocks.ArchHole(q) < 0f && (hit[i] < 0 || 1f / zb[i] > t * 0.999f)) { if (hit[i] < 0) hk++; else if (water) hs++; else { hr++; string w = n; who[w] = (who.TryGetValue(w, out int k) ? k : 0) + 1; } if (pic != null) pic[i] = hit[i] < 0 ? new Color32(0, 255, 0, 255) : water ? new Color32(255, 0, 0, 255) : new Color32(0, 0, 255, 255); }
                }
                if (hasCave && hit[i] >= 0 && (water || n.EndsWith("洞窟の岩"))) { var w = At(eye + dir / zb[i]) - fa; float a = Vector2.Dot(w, ft), e = Vector2.Dot(w, fn); if (a > 0f && a < fl && e < 0f && e > -3f) { if (water) cs++; else cr++; cx0 = Mathf.Min(cx0, x); cx1 = Mathf.Max(cx1, x); cy0 = Mathf.Min(cy0, y); cy1 = Mathf.Max(cy1, y); if (pic != null) pic[i] = water ? new Color32(0, 255, 255, 255) : new Color32(255, 255, 0, 255); } }
            }
            if (hasArch) sb.AppendLine($"固定アングルで、アーチの穴の中の画素 {hs + hk + hr}、そのうち海か空 {100f * (hs + hk) / Mathf.Max(1, hs + hk + hr):F1}%（海 {hs}・空 {hk}・ほか {hr}：{string.Join("、", who.OrderByDescending(w => w.Value).Select(w => $"{w.Key} {w.Value}"))}）"); if (hasCave) sb.AppendLine($"固定アングルで、洞窟の口の中の画素 {cr + cs}（岩 {cr}・海 {cs}）、画面で 幅 {cx1 - cx0 + 1}・高さ {cy1 - cy0 + 1}（x {cx0}〜{cx1}、y {H - 1 - cy1}〜{H - 1 - cy0}）");
            if (pic != null) { var tx = new Texture2D(W, H, TextureFormat.RGBA32, false); tx.SetPixels32(pic); System.IO.File.WriteAllBytes(mask, tx.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tx); }
            return $"空けておく所などに入りこんだ、足した岩の点 {all}、足した草木の点 {allG}\n" + sb;
        }
        /// <summary>世界の場所 → 崖の道具の座標（ドット。画面の右、高さ、手前）。</summary>
        static Vector3 Loc(Vector3 w) => new Vector3(Vector3.Dot(w, P.R), w.y, -Vector3.Dot(w, P.F)) / P.D;

        static readonly (string name, float y)[] Levels = { ("岸壁", P.Quay), ("中の段", P.Mid), ("上の段", P.Up) };

        /// <summary>空けておく所の長方形が、平らか（ます 0.05 ごと。高さの差 2ドットまで。人の背丈の 1.5倍の高さまでに、物がないか）。建物のまわりの歩く幅も。</summary>
        public static string Keep()
        {
            var all = Collect(out var names, (r, m) => true); var sb = new StringBuilder(); var map = Levels.ToDictionary(l => l.y, l => Map(all, l.y + P.Person * 1.5f));
            void Row(string n, float y, Func<Vector2, bool> use) { var (h, o) = map[y]; int c = 0, bad = 0; var who = new Dictionary<string, int>(); for (int i = 0; i < h.Length; i++) { var q = new Vector2(X0 + (i % NX + 0.5f) * Cell, Y0 + (i / NX + 0.5f) * Cell); if (!use(q)) continue; c++; if (Mathf.Abs(h[i] - y) <= 2f) continue; string k = o[i] >= 0 ? names[o[i]] : "なし"; if (k.Contains(CapeBuilder.AnnexName) || k.StartsWith("部品_")) continue; /* 付属の建物の軒と雨どい（頭の上）は、数えない */ bad++; who[k] = (who.TryGetValue(k, out int v) ? v : 0) + 1; } sb.AppendLine($"{n}：点 {c}、物がかかる・平らでない点 {bad} {string.Join("、", who.Select(w => w.Key + " " + w.Value))}"); }
            foreach (var k in P.Keeps) Row($"{k.name}（{k.size.x}×{k.size.y}、中心 {k.c.x},{k.c.y}、向き {k.ang}°）", k.y, q => k.In(q, 0f));
            var an = GameObject.Find("付属の建物 " + CapeBuilder.AnnexName); if (an == null) return sb.ToString(); var inv = Quaternion.Inverse(an.transform.rotation); float Box(Vector2 q) { var d = inv * (P.W(q) - P.W(P.Annex)) / P.S; return new Vector2(Mathf.Max(0, Mathf.Abs(d.x) - 56f / P.Person), Mathf.Max(0, Mathf.Abs(d.z) - 38f / P.Person)).magnitude; }
            Row($"灯台のまわり（台の外 {P.Ring}）", P.Up, q => { float d = (q - P.Lighthouse).magnitude - 41f / P.Person; return d > 0.03f && d < P.Ring && Box(q) > 0.15f; }); Row($"付属の建物のまわり（壁の外 {P.Ring}。壁ぎわ 0.15 と、自分の軒は除く）", P.Up, q => { float d = Box(q); return d > 0.15f && d < P.Ring && (q - P.Lighthouse).magnitude > 41f / P.Person + 0.03f; }); return sb.ToString();
        }

        /// <summary>段ごとの、歩ける平らな面：段の高さとの差が 2ドットまでで、人の背丈までに物がない所。つながっている、いちばん大きい所の、面積・横・奥行き。草と花の板は、物に数えない。</summary>
        public static string Flat()
        {
            var all = Collect(out var names, (r, m) => r.transform.parent == null || r.transform.root.name != "草と花"); var sb = new StringBuilder();
            foreach (var (name, y) in Levels)
            {
                var (h, _) = Map(all, y + P.Person); var ok = h.Select(v => Mathf.Abs(v - y) <= 2f).ToArray(); var seen = new bool[ok.Length]; List<int> best = new List<int>(); for (int s = 0; s < ok.Length; s++) { if (!ok[s] || seen[s]) continue; var part = new List<int> { s }; seen[s] = true; for (int k = 0; k < part.Count; k++) { int i = part[k], x = i % NX; foreach (int j in new[] { x > 0 ? i - 1 : -1, x < NX - 1 ? i + 1 : -1, i - NX, i + NX }) if (j >= 0 && j < ok.Length && ok[j] && !seen[j]) { seen[j] = true; part.Add(j); } } if (part.Count > best.Count) best = part; }
                var col = best.GroupBy(i => i % NX).ToDictionary(g => g.Key, g => g.Count() * Cell); float area = best.Count * Cell * Cell; int a = best.Min(i => i % NX), b = best.Max(i => i % NX), c = best.Min(i => i / NX), d = best.Max(i => i / NX); var sorted = col.Values.OrderBy(v => v).ToList();
                sb.AppendLine($"{name}：面積 {area:F1}、横 {(b - a + 1) * Cell:F1}（{X0 + a * Cell:F1}〜{X0 + (b + 1) * Cell:F1}）、奥行き 最大 {sorted.Last():F1}・真ん中の値 {sorted[sorted.Count / 2]:F1}・平均 {area / ((b - a + 1) * Cell):F1}、ほかの離れた平らな所 {ok.Count(v => v) * Cell * Cell - area:F1}");
            }
            return sb.ToString();
        }

        /// <summary>崖の岩のうち、台の外（横）か、海の面の断面より下へ出ている面と、いちばん大きいはみ出し（ドット）。岩のかたまりの数は、点を共有する面をまとめて数える。</summary>
        public static string Overflow()
        {
            var sb = new StringBuilder(); foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.transform.parent != null && m.transform.parent.name == "崖").OrderBy(m => m.name))
            {
                var m = mf.sharedMesh; var v = m.vertices.Select(q => mf.transform.TransformPoint(q)).ToArray(); float low = 0, side = 0; var far = v.Select(q => { var r = new Vector2(Vector3.Dot(q, P.R), Vector3.Dot(q, P.F)) / P.S; float o = P.Inside(P.Base, r) ? 0f : P.EdgeDist(P.Base, r) * P.Person, d = Mathf.Max(0f, -P.Cut - q.y / P.D); low = Mathf.Max(low, d); side = Mathf.Max(side, o); return o > 0.05f || d > 0.05f; }).ToArray(); int bad = 0; var spots = new HashSet<(int, int)>();
                for (int s = 0; s < m.subMeshCount; s++) { var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) if (far[t[i]] || far[t[i + 1]] || far[t[i + 2]]) { bad++; var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f / P.S; spots.Add((Mathf.RoundToInt(c.x / 0.7f), Mathf.RoundToInt(c.z / 0.7f))); } }
                sb.AppendLine($"{mf.name}：台からはみ出す面 {bad}（およそ {spots.Count} か所）、下へ最大 {low:F1}ドット、横へ最大 {side:F1}ドット");
            }
            return sb.ToString();
        }

        /// <summary>固定アングルの画面（1280×720）で、場面が占める範囲と、人の背丈（画素）。</summary>
        public static string Screen(Vector3 focus, float dist)
        {
            var inv = Quaternion.Inverse(Quaternion.Euler(P.Pitch, P.Yaw, 0)); float px = 360f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad); Vector2 S(Vector3 p) { var q = inv * (p - focus) + Vector3.forward * dist; return new Vector2(640 + q.x / q.z * px, 360 - q.y / q.z * px); } var all = Collect(out _, (r, m) => true); float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f; foreach (var t in all) foreach (var p in new[] { t.a, t.b, t.c }) { var s = S(p); x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y); }
            Vector3 cr = Quaternion.Euler(P.Pitch, P.Yaw, 0) * Vector3.right, cu = Quaternion.Euler(P.Pitch, P.Yaw, 0) * Vector3.up; var near = new List<(string n, float y)>(); foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)) { var r = f.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || !Mix(r.sharedMaterial) || r.sharedMaterial.GetFloat("_Ground") > 0f) continue; float t = 1e9f; foreach (var e in Leaves(f)) { var s = S(e.p + cr * e.o.x + (e.kind == 2 || e.kind == 6 ? Vector3.up : cu) * e.o.y); x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y); t = Mathf.Min(t, s.y); } near.Add((f.name, t)); } // 草木の板の広がりも入れる（段1 その2b）
            string Man(string n, Vector2 p, float y) { var a = P.W(p, y); return $"{n} {S(a).y - S(a + Vector3.up * (P.S * P.Human)).y:F1}"; } return $"画面 x {x0:F0}〜{x1:F0}（{(x1 - x0) / 12.8f:F1}%）、y {y0:F0}〜{y1:F0}（{(y1 - y0) / 7.2f:F1}%）。人の背丈（画素）：{Man("踊り場（合わせる所）", P.PersonRef, P.Mid)}、{Man("岸壁の人", P.PersonQuay, P.Quay)}、{Man("灯台のそばの人", P.PersonUp, P.Up)}" + (near.Count > 0 ? $"\n画面の上の端に近い草木（画素。板の広がりを入れる。0 より小さいと切れる）：{string.Join("、", near.OrderBy(e => e.y).Take(12).Select(e => $"{e.n} {e.y:F1}"))}" : "");
        }

        public static string Untextured()
        {
            int faces = 0, line = 0; var o = new List<string>(); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || !r.enabled) continue; for (int s = 0; s < m.subMeshCount; s++) { var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (mat != null && (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") != null)) continue; if (mat != null && mat.name.StartsWith("M_Line_")) { line += (int)m.GetIndexCount(s) / 3; continue; } faces += (int)m.GetIndexCount(s) / 3; o.Add($"{(r.transform.parent ? r.transform.parent.name + "/" : "")}{r.name}:{(mat ? mat.name : "材質なし")}"); } }
            return $"絵のない面 {faces}（{string.Join("、", o.Distinct().Take(12))}）。ほかに、今ある部品の縁の線（1色の材質。標準の作り）{line}";
        }
    }
}
