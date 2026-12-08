using System.Collections.Generic;
using System.Linq;
using PixelCity.Behavior;
using UnityEditor;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊E（2026-12-08 Phase 2 光の反映と街角の作り込み）：格子でない街（T2 を直した物）の道路の形から、街の暮らしの定義（TownSpec）を自動で作る。
    /// - 歩く網：道ごとに、歩道のまん中の線（歩道のない路地は、石の縁の上）を、道の帯の切り口から切り口まで（マップの中だけ）。
    ///   交差点では、となりの腕の歩道の端どうしを角でつなぎ、腕ごとに左右の歩道の端を横断歩道でつなぐ。行き止まりは、左右の端をつなぐ（円の歩道を回る）。
    ///   建物の入口（表のまん中から外へ0.22）・ベンチ・公園の小道・バス停は、いちばん近い歩道の線に点を足してつなぐ（公園と広場の中は、まっすぐ歩く）。
    /// - 車の経路（左側通行）：道を進む向きの左の車線（大通りは中心から0.5、細い道は0.3）。交差点では、入る車線の端と出る車線の端を、2次ベジエ（両方の車線の線の交わる所を制御点）でつなぐ。
    ///   経路は、通る節（交差点）の並びで決め、となりでない節のあいだは、道の長さのいちばん短い道順でつなぐ。
    /// - 停止線：経路が交差点の腕の切り口に着く所の 0.15 手前。信号機の交差点は、向かい合う腕を同じ組にし（組 0・1）、組ごとに灯りを切り替える。
    ///   信号機のない交差点では、細い道から大通りへ入るときだけ一時停止。
    /// - バス：中心をまわる周回。バス停は周回の左の歩道に4つ（交差点から1.6マス以上離す）。
    /// </summary>
    public static class TownShapeLifeExport
    {
        public const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_T2b.txt";

        static Vec2 V(Vector2 p) => new Vec2(p.x, p.y);
        static Vector2 U(Vec2 p) => new Vector2((float)p.X, (float)p.Z);

        sealed class Walk { public List<Vector2> pts = new List<Vector2>(); public List<(int seg, float t, Vector2 p, int id)> att = new List<(int, float, Vector2, int)>(); public int startNode = -1, endNode = -1; public List<int> nodes = new List<int>(); }

        public static TownSpec Export(TownShapeLayout L, out TownShapeBuilder.Built Bout, List<string> log)
        {
            var B = TownShapeBuilder.PrepareForLife(L); Bout = B;
            var spec = new TownSpec { Width = L.W, Depth = L.H };
            var Bb = B;
            // ---- 信号機 ----
            var signalNodes = new List<int>();
            for (int i = 0; i < L.nodes.Count; i++) if (L.nodes[i].signal) { signalNodes.Add(i); spec.Signals.Add(V(L.nodes[i].p)); }
            // ---- 建物 ----
            var counts = new Dictionary<string, int>();
            foreach (var b in B.buildings)
            {
                string code = b.label.Split(' ')[0];
                var box = b.box; var outward = -box.az; var front = box.c - box.az * box.hz;
                bool house = b.prefab.StartsWith("House") || b.prefab.StartsWith("Apartment");
                var kind = house ? PlaceKind.Home : (b.prefab == "Cafe01" || b.prefab == "Shop02a" ? PlaceKind.Restaurant : PlaceKind.Work);
                spec.Places.Add(new TownSpec.PlaceSpec
                {
                    Name = $"{code} {PixelCity.BehaviorEditor.TownLifeBuilder.ShortName(b.prefab)}（{(counts[code] = counts.TryGetValue(code, out int n) ? n + 1 : 1)}）",
                    Kind = kind, Capacity = house ? (b.prefab.StartsWith("Apartment") ? 3 : 1) : 0,
                    Center = V(box.c), Size = new Vec2(box.hx * 2, box.hz * 2), Height = 1.7,
                    Door = V(front + outward * 0.05f), Outward = V(outward), Hours = PixelCity.BehaviorEditor.TownLifeBuilder.Hours(b.prefab), Prefab = b.prefab,
                });
            }
            // ---- 席：ベンチ、カフェの屋上の席、公園の小道 ----
            Vec2 Dir(float yaw, Vector3 local) { var d = Quaternion.Euler(0f, yaw, 0f) * local; return new Vec2(d.x, d.z); }
            foreach (var p in B.props.Where(p => p.prefab == "Bench01"))
                spec.Spots.Add(new TownSpec.SpotSpec { Name = p.label, Kind = "bench", Position = new Vec2(p.position.x, p.position.z), Facing = Dir(p.yaw, Vector3.back), Seats = 2, Spacing = 0.09, HoursOf = "" });
            var cafeB = B.buildings.FirstOrDefault(b => b.prefab == "Cafe01");
            if (cafeB.prefab != null)
            {
                var cp = TownShapeBuilder.BuildingsPlacementsPublic.First(q => q.prefab == "Cafe01");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Cafe01.prefab");
                var rot = Quaternion.Euler(0f, cp.yaw, 0f); int n = 0;
                foreach (Transform t in prefab.transform)
                {
                    if (!t.name.Contains("CafeTableSet01")) continue;
                    var w = cp.position + rot * t.localPosition;
                    spec.Spots.Add(new TownSpec.SpotSpec { Name = $"カフェの屋上の席{++n}", Kind = "cafe", Position = new Vec2(w.x, w.z), Elevation = w.y, Facing = Dir(cp.yaw + t.localEulerAngles.y, Vector3.right), Seats = 2, Spacing = 0.234, HoursOf = "S1" });
                }
            }
            foreach (var a in L.areas.Where(a => a.kind == ShapeAreaKind.Park))
                spec.Spots.Add(new TownSpec.SpotSpec { Name = "公園の小道", Kind = "park", Position = V(a.Center), Facing = new Vec2(0, -1), Seats = 3, Spacing = 0.3, HoursOf = "" });

            // ---- 歩く網：歩道の線 ----
            var walks = new List<Walk>(); var sideOf = new Dictionary<(int k, bool left), int>();
            bool Inside(Vector2 p) => p.x >= 0f && p.y >= 0f && p.x <= L.W && p.y <= L.H;
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k]; var poly = B.polys[k];
                foreach (bool left in new[] { true, false })
                {
                    bool walk = left ? r.walkL : r.walkR;
                    float off = r.HalfLane + T.Curb + (walk ? T.Walk * 0.5f : 0.125f);
                    var w = new Walk();
                    var st = poly.Stations(B.cut0[k], B.cut1[k]);
                    var ss = new List<float>();
                    for (int q = 0; q + 1 < st.Count; q++) { int m = Mathf.Max(1, Mathf.CeilToInt((st[q + 1] - st[q]) / 1.0f)); for (int u = 0; u < m; u++) ss.Add(Mathf.Lerp(st[q], st[q + 1], u / (float)m)); }
                    ss.Add(st[st.Count - 1]);
                    foreach (var s in ss) { var p = poly.At(s) + ShapePoly.Left(poly.Dir(s)) * (left ? off : -off); if (Inside(p)) w.pts.Add(p); }
                    if (w.pts.Count < 2) continue;
                    sideOf[(k, left)] = walks.Count; walks.Add(w);
                }
            }
            // ---- 歩く網：入口・席・バス停を、いちばん近い歩道の線へ ----
            int nextId = 0; var attachPos = new List<Vector2>();
            int Attach(Vector2 p)
            {
                float best = float.MaxValue; int bw = -1, bs = -1; float bt = 0f; Vector2 bp = p;
                for (int i = 0; i < walks.Count; i++)
                    for (int s = 0; s + 1 < walks[i].pts.Count; s++)
                    {
                        var a = walks[i].pts[s]; var b = walks[i].pts[s + 1]; var ab = b - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-8f) continue;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2); var q = a + ab * t; float d = Vector2.Distance(p, q);
                        if (d < best) { best = d; bw = i; bs = s; bt = t; bp = q; }
                    }
                int id = nextId++; attachPos.Add(bp);
                walks[bw].att.Add((bs, bt, bp, id));
                return id;
            }
            var doorPts = new List<Vector2>(); var doorAtt = new List<int>();
            for (int i = 0; i < spec.Places.Count; i++) { var ps = spec.Places[i]; var dp = U(ps.Door) + U(ps.Outward) * 0.17f; doorPts.Add(dp); doorAtt.Add(Attach(dp)); }
            var spotAtt = new Dictionary<int, int>(); var spotPts = new Dictionary<int, Vector2>();
            for (int i = 0; i < spec.Spots.Count; i++) { var s = spec.Spots[i]; if (s.Elevation > 0) continue; var p = U(s.Position) + U(s.Facing) * (s.Kind == "cafe" ? 0f : 0.25f); spotPts[i] = p; spotAtt[i] = Attach(p); }

            // ---- 車の経路（先に作り、バス停の位置を決める） ----
            var nodeAdj = new Dictionary<int, List<(int to, int k, float len)>>();
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k]; float len = B.polys[k].Length;
                if (!nodeAdj.ContainsKey(r.a)) nodeAdj[r.a] = new List<(int, int, float)>(); if (!nodeAdj.ContainsKey(r.b)) nodeAdj[r.b] = new List<(int, int, float)>();
                nodeAdj[r.a].Add((r.b, k, len)); nodeAdj[r.b].Add((r.a, k, len));
            }
            int Node(string key) => L.nodes.FindIndex(n => n.name == key || n.name.StartsWith(key + " "));
            List<(int from, int to, int k)> Path(int from, int to)
            {
                var dist = new Dictionary<int, float> { [from] = 0f }; var prev = new Dictionary<int, (int, int)>(); var open = new List<int> { from }; var done = new HashSet<int>();
                while (open.Count > 0)
                {
                    int u = open.OrderBy(x => dist[x]).First(); open.Remove(u); if (u == to) break; done.Add(u);
                    foreach (var (v, k, len) in nodeAdj[u])
                    {
                        if (done.Contains(v) || L.nodes[v].edge && v != to) continue;
                        float nd = dist[u] + len; if (!dist.TryGetValue(v, out float old) || nd < old) { dist[v] = nd; prev[v] = (u, k); if (!open.Contains(v)) open.Add(v); }
                    }
                }
                var path = new List<(int, int, int)>(); int c = to;
                while (c != from) { var (p, k) = prev[c]; path.Insert(0, (p, c, k)); c = p; }
                return path;
            }
            (List<Vector2> pts, List<(int idx, int node, int k, bool atA)> arrivals) Lane(int k, int from, int to)
            {
                var r = L.roads[k]; var poly = B.polys[k]; bool fwd = r.a == from;
                float lane = r.kind == ShapeRoadKind.Main ? 0.5f : 0.3f;
                float s0 = fwd ? B.cut0[k] : B.cut1[k], s1 = fwd ? B.cut1[k] : B.cut0[k];
                if (L.nodes[from].edge) s0 = fwd ? 0f : poly.Length; if (L.nodes[to].edge) s1 = fwd ? poly.Length : 0f;
                var list = new List<Vector2>(); int m = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / 0.5f));
                for (int i = 0; i <= m; i++) { float s = Mathf.Lerp(s0, s1, i / (float)m); var d = poly.Dir(s) * (fwd ? 1f : -1f); list.Add(poly.At(s) + ShapePoly.Left(d) * lane); }
                return (list, new List<(int, int, int, bool)>());
            }
            int RouteOf(string name, bool loop, string[] way, List<string> rlog)
            {
                var ids = way.Select(Node).ToArray();
                var steps = new List<(int from, int to, int k)>();
                for (int i = 0; i + 1 < ids.Length; i++) steps.AddRange(Path(ids[i], ids[i + 1]));
                if (loop) steps.AddRange(Path(ids[ids.Length - 1], ids[0]));
                var pts = new List<Vector2>(); var arrive = new List<(int ptIndex, int node, int k)>();
                for (int i = 0; i < steps.Count; i++)
                {
                    var (from, to, k) = steps[i];
                    var (lp, _) = Lane(k, from, to);
                    if (pts.Count > 0)
                    {
                        // 交差点：前の車線の端から、この車線の始めへ（2次ベジエ）
                        var e = pts[pts.Count - 1]; var de = (e - pts[pts.Count - 2]).normalized; var s = lp[0]; var ds = (lp[1] - lp[0]).normalized;
                        float den = de.x * ds.y - de.y * ds.x; Vector2 ctrl = (e + s) * 0.5f;
                        if (Mathf.Abs(den) > 0.05f) { float t = ((s.x - e.x) * ds.y - (s.y - e.y) * ds.x) / den; if (t > 0f && t < 6f) ctrl = e + de * t; }
                        for (int q = 1; q < 6; q++) { float t = q / 6f; pts.Add((1 - t) * (1 - t) * e + 2 * (1 - t) * t * ctrl + t * t * s); }
                    }
                    pts.AddRange(lp);
                    if (!L.nodes[to].edge) arrive.Add((pts.Count - 1, to, k));
                }
                if (loop)
                {
                    var e = pts[pts.Count - 1]; var de = (e - pts[pts.Count - 2]).normalized; var s = pts[0]; var ds = (pts[1] - pts[0]).normalized;
                    float den = de.x * ds.y - de.y * ds.x; Vector2 ctrl = (e + s) * 0.5f;
                    if (Mathf.Abs(den) > 0.05f) { float t = ((s.x - e.x) * ds.y - (s.y - e.y) * ds.x) / den; if (t > 0f && t < 6f) ctrl = e + de * t; }
                    for (int q = 1; q < 6; q++) { float t = q / 6f; pts.Add((1 - t) * (1 - t) * e + 2 * (1 - t) * t * ctrl + t * t * s); }
                }
                // 重なった点を除く
                var clean = new List<Vector2>(); var map = new int[pts.Count];
                for (int i = 0; i < pts.Count; i++) { if (clean.Count == 0 || Vector2.Distance(clean[clean.Count - 1], pts[i]) > 1e-3f) clean.Add(pts[i]); map[i] = clean.Count - 1; }
                int ri = spec.Routes.Count;
                spec.Routes.Add((name, loop, clean.Select(V).ToList()));
                // 停止線
                var acc = new float[clean.Count]; for (int i = 1; i < clean.Count; i++) acc[i] = acc[i - 1] + Vector2.Distance(clean[i - 1], clean[i]);
                int stops = 0;
                foreach (var (pi, node, k) in arrive)
                {
                    float s = acc[map[pi]] - 0.15f; if (s < 0.05f) continue;
                    bool sig = L.nodes[node].signal; int sIdx = sig ? signalNodes.IndexOf(node) : -1, group = 0;
                    if (sig)
                    {
                        // 腕の組：入る腕の向きと、交差点のいちばん初めの腕の向きの、なす角が 45° より小さいか 135° より大きければ組 0
                        var J = Bb.junctions[node]; var arm = J.arms.First(a => a.k == k && (L.roads[k].a == node) == a.atA); var a0 = J.arms[0];
                        float dot = Mathf.Abs(Vector2.Dot(arm.d, a0.d)); group = dot > 0.7f ? 0 : 1;
                    }
                    else
                    {
                        bool narrow = L.roads[k].kind == ShapeRoadKind.Narrow;
                        bool hasMain = nodeAdj[node].Any(x => L.roads[x.k].kind == ShapeRoadKind.Main);
                        if (!(narrow && hasMain)) continue;
                    }
                    spec.RouteStops.Add((ri, s, sIdx, group, V(L.nodes[node].p))); stops++;
                }
                rlog.Add($"{name}：長さ {acc[acc.Length - 1]:F1}マス、停止線 {stops}");
                return ri;
            }
            var rl = new List<string>();
            int loop1 = RouteOf("公園のまわり（C1→X→D1）", true, new[] { "C1", "X", "D1" }, rl);
            int loop2 = RouteOf("広場の北のまわり（X→C2→D2）", true, new[] { "X", "C2", "D2" }, rl);
            int busLoop = RouteOf("バスの周回（C1→X→C2→D2→D1）", true, new[] { "C1", "X", "C2", "M2", "D2", "D1" }, rl);
            int curveE = RouteOf("曲がった大通りを北東へ", false, new[] { "A", "B" }, rl);
            int curveW = RouteOf("曲がった大通りを南西へ", false, new[] { "B", "A" }, rl);
            int diagSE = RouteOf("斜めの大通りを南東へ", false, new[] { "D0", "E" }, rl);
            int diagNW = RouteOf("斜めの大通りを北西へ", false, new[] { "E", "D0" }, rl);
            string n4 = L.nodes.Any(nd => nd.name.StartsWith("N4 ")) ? "N4" : "D4"; // 2026-12-09 塊E：T2c は細い道4が細い道1の途中（N4）から出る
            int west = RouteOf("細い道4から斜めの大通りを南東へ", false, new[] { "W", n4, "X", "E" }, rl);
            int south = RouteOf("細い道5から曲がった大通りを北東へ", false, new[] { "S5", "C5", "X", "C2", "B" }, rl);
            log.Add("車の経路：" + string.Join("、", rl));
            double Len(int ri) { var p = spec.Routes[ri].pts; double s = 0; for (int i = 1; i < p.Count; i++) s += Vec2.Distance(p[i - 1], p[i]); return s; }
            string Car(string n) => L.Id != "T2c" ? n : n.StartsWith("Car01_") ? n.Replace("Car01_", "Car01_C3_") : n + "_C3"; // 2026-12-09 塊E：新しい街の候補は、今回の車（_C3）
            spec.Cars.Add((Car("Car01_Red"), loop1, 0.5, 1.125, false));
            spec.Cars.Add((Car("Car01_White"), loop1, Len(loop1) * 0.5, 1.125, false));
            spec.Cars.Add((Car("Van01"), loop2, 2.0, 1.1875, false));
            spec.Cars.Add((Car("Bus01"), busLoop, Len(busLoop) * 0.25, 2.75, true));
            spec.Cars.Add((Car("Car01_Blue"), curveE, 14.0, 1.125, false));
            spec.Cars.Add((Car("Car01_Silver"), curveW, 22.0, 1.125, false));
            spec.Cars.Add((Car("Truck01"), diagSE, 18.0, 1.5, false));
            spec.Cars.Add((Car("Car01_White"), diagNW, 26.0, 1.125, false));
            spec.Cars.Add((Car("Car01_Red"), west, 16.0, 1.125, false));
            spec.Cars.Add((Car("Car01_Silver"), south, 15.0, 1.125, false));

            // ---- バス停：バスの周回の左の歩道に4つ ----
            {
                var bp = spec.Routes[busLoop].pts.Select(U).ToList(); var acc = new float[bp.Count]; for (int i = 1; i < bp.Count; i++) acc[i] = acc[i - 1] + Vector2.Distance(bp[i - 1], bp[i]);
                int made = 0;
                foreach (float f in new[] { 0.08f, 0.33f, 0.58f, 0.83f })
                {
                    for (float df = 0f; df < 0.2f; df += 0.01f)
                    {
                        float target = acc[acc.Length - 1] * (f + df); int i = 1; while (i < acc.Length - 1 && acc[i] < target) i++;
                        var p = bp[i]; var d = (bp[i] - bp[i - 1]).normalized; var left = ShapePoly.Left(d);
                        if (L.nodes.Any(n => !n.edge && Vector2.Distance(n.p, p) < 2.6f)) continue;
                        // 道の帯の端（左の歩道のまん中）：車線から左へ、G が 0 を越える所 ＋ 0.25
                        var q = p; for (float t = 0f; t < 3f; t += 0.05f) { q = p + left * t; if (B.field.GAt(q) > -0.25f) break; }
                        var pos = q - left * 0.25f; var outward = -left;
                        int att = Attach(pos);
                        spec.BusStops.Add(($"バス停{++made}", V(pos), V(outward), -1 - att)); // 点の番号は、あとで入れる（仮に −1−付け先）
                        break;
                    }
                }
                log.Add($"バス停 {made}");
            }

            // ---- 歩く網の点と線を作る ----
            var nodes = new List<Vector2>(); var edges = new List<(int a, int b, bool cross)>(); var attNode = new Dictionary<int, int>();
            int AddN(Vector2 p) { nodes.Add(p); return nodes.Count - 1; }
            foreach (var w in walks)
            {
                var seq = new List<(int seg, float t, Vector2 p, int att)>();
                for (int s = 0; s < w.pts.Count; s++) seq.Add((s, 0f, w.pts[s], -1));
                foreach (var a in w.att) seq.Add((a.seg, a.t + 1e-4f, a.p, a.id));
                seq = seq.OrderBy(x => x.seg).ThenBy(x => x.t).ToList();
                int prev = -1;
                foreach (var x in seq)
                {
                    int id = AddN(x.p); if (x.att >= 0) attNode[x.att] = id;
                    if (prev >= 0 && Vector2.Distance(nodes[prev], x.p) > 1e-4f) edges.Add((prev, id, false)); else if (prev >= 0) edges.Add((prev, id, false));
                    w.nodes.Add(id); prev = id;
                }
                w.startNode = w.nodes[0]; w.endNode = w.nodes[w.nodes.Count - 1];
            }
            // 交差点：角と横断歩道
            int crossings = 0;
            int End(int k, bool roadLeft, bool atA) { if (!sideOf.TryGetValue((k, roadLeft), out int wi)) return -1; return atA ? walks[wi].startNode : walks[wi].endNode; }
            foreach (var kv in B.junctions)
            {
                var J = kv.Value; int n = J.arms.Count;
                int LeftEnd(ShapeJunction.Arm a) => End(a.k, a.atA, a.atA);   // 腕の左＝a から出る腕は道の左
                int RightEnd(ShapeJunction.Arm a) => End(a.k, !a.atA, a.atA);
                for (int i = 0; i < n; i++)
                {
                    var A = J.arms[i]; var Bm = J.arms[(i + 1) % n];
                    int a1 = LeftEnd(A), b1 = RightEnd(Bm);
                    if (a1 >= 0 && b1 >= 0 && a1 != b1) edges.Add((a1, b1, false));
                    int l = LeftEnd(A), r = RightEnd(A);
                    if (l >= 0 && r >= 0) { edges.Add((l, r, true)); crossings++; }
                }
            }
            // 行き止まり：左右の端をつなぐ
            for (int i = 0; i < L.nodes.Count; i++)
            {
                if (L.nodes[i].edge || B.degree[i] != 1) continue;
                int k = L.roads.FindIndex(r => r.a == i || r.b == i); bool atA = L.roads[k].a == i;
                int l = End(k, true, atA), r2 = End(k, false, atA);
                if (l >= 0 && r2 >= 0) edges.Add((l, r2, false));
            }
            // 入口・席・バス停の点
            for (int i = 0; i < spec.Places.Count; i++) { int d = AddN(doorPts[i]); edges.Add((d, attNode[doorAtt[i]], false)); spec.PlaceNodes[i] = d; }
            foreach (var kv in spotAtt) { int d = AddN(spotPts[kv.Key]); edges.Add((d, attNode[kv.Value], false)); spec.SpotNodes[kv.Key] = d; }
            for (int i = 0; i < spec.BusStops.Count; i++)
            {
                var b = spec.BusStops[i]; int att = -1 - b.node; int d = AddN(U(b.pos)); edges.Add((d, attNode[att], false));
                spec.BusStops[i] = (b.name, b.pos, b.outward, d);
            }
            foreach (var p in nodes) spec.WalkNodes.Add(V(p));
            foreach (var e in edges) if (e.a != e.b) spec.WalkEdges.Add(e);
            // 車道（人が道路の上にいるかの判定）
            for (int k = 0; k < L.roads.Count; k++)
            {
                var poly = B.polys[k]; float h = L.roads[k].HalfLane;
                for (int i = 1; i < poly.p.Count; i++) spec.RoadSegs.Add((V(poly.p[i - 1]), V(poly.p[i]), h));
            }
            foreach (var kv in B.junctions) spec.Junctions.Add((V(kv.Value.c), kv.Value.arms.Max(a => a.cut) * 0.9));
            log.Add($"歩く網：点 {spec.WalkNodes.Count}、線 {spec.WalkEdges.Count}（横断歩道 {crossings}）、建物 {spec.Places.Count}、席 {spec.Spots.Count}");
            return spec;
        }

        [MenuItem("PixelCity/実験B/T2 を直した街の、街の暮らしの定義を書き出す")]
        static void Menu() => Debug.Log("[PixelCity] " + Write());

        public static string Write()
        {
            var log = new List<string>();
            var spec = Export(new TownShapeT2Fix(), out _, log);
            System.IO.File.WriteAllText(SpecPath, spec.ToText().Replace("# B-2 の街の定義（StandardTownLayout から書き出した。手で直さない）", "# T2 を直した街（T2b）の、街の暮らしの定義（TownShapeLifeExport が道路の形から書き出した。手で直さない）"), new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(SpecPath);
            return string.Join("\n", log) + "\n保存：" + SpecPath;
        }

        /// <summary>2026-12-09 塊E：新しい街の候補（T2c の形、今回の建物と車）の、街の暮らしの定義。</summary>
        public const string SpecPathT2c = "Assets/PixelCity/Behavior/Town/TownSpec_T2c.txt";
        public static string WriteT2c()
        {
            var log = new List<string>();
            var spec = Export(new TownShapeT2c(), out _, log);
            System.IO.File.WriteAllText(SpecPathT2c, spec.ToText().Replace("# B-2 の街の定義（StandardTownLayout から書き出した。手で直さない）", "# 新しい街の候補（T2c の形）の、街の暮らしの定義（TownShapeLifeExport が道路の形から書き出した。手で直さない）"), new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(SpecPathT2c);
            return string.Join("\n", log) + "\n保存：" + SpecPathT2c;
        }
    }
}
