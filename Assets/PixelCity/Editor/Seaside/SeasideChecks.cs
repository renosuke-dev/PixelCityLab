using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊C-8・塊E）：機械の点検（すべて 0 件が合格）。結果は `Settings/SeasideTown_Check.csv`（テスト SeasideTownTests が読む）。
    /// 道：歩道と車道の重なり、道の高さ（車道・歩道の面が、いちばん上に、決めた高さで写る＝芝に埋まらない、車道と歩道の差が一定）、橋のつなぎ目。
    /// 川：道と人の道が川を渡る所で、橋のない所。欄干の左右のずれ。
    /// 網：行き止まり（駐車場の入口だけ）、建物の入口から車道か人の道へ（玄関の通路）、地図の東の端から西の端まで車で抜けられる。地面の穴。木の根元（水・道・建物）。
    /// </summary>
    public static class SeasideChecks
    {
        public const string CsvPath = "Assets/PixelCity/Settings/SeasideTown_Check.csv";
        /// <summary>2026-12-19（その3c-1）：歩く面（地面と道の形）として高さを測る物の名前の始まり（柵・手すり・門・小物は除く）。</summary>
        static readonly string[] GroundNames = { "区画", "人の道", "地面・舗装", "校内の道", "玄関の通路", "車道", "芝の縁", "噴水広場", "駐車場", "走路", "前庭" };

        [MenuItem("PixelCity/海辺の町（段1b）/点検（SeasideTown。結果は Settings/SeasideTown_Check.csv）")]
        public static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Run()); }

        public static string Run()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single); }
            SeasidePlan.Prepare(); SeasideGround.BuildField(); SeasideBridges.Prepare();
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; var E = SeasidePlan.E;
            var rows = new List<(string name, int n, string note)>();
            var temp = new List<GameObject>(); var names = new Dictionary<Collider, string>();
            try
            {
                var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    if (r.sharedMaterials.Any(m => m != null && m.renderQueue >= 2500)) continue; // 水面（透明）は除く
                    var go = new GameObject("tmp_check") { hideFlags = HideFlags.HideAndDontSave }; go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(go); names[mc] = r.gameObject.name;
                }
                Physics.SyncTransforms();
                var hits = new RaycastHit[32];
                (string name, float y)? Top(float x, float z)
                {
                    int n = Physics.RaycastNonAlloc(new Vector3(x, 60f, z), Vector3.down, hits, 140f); if (n == 0) return null;
                    int bi = 0; for (int i = 1; i < n; i++) if (hits[i].distance < hits[bi].distance) bi = i;
                    return (names.TryGetValue(hits[bi].collider, out var nm) ? nm : hits[bi].collider.name, hits[bi].point.y);
                }
                // ---- 1. 歩道と車道の重なり（歩道の帯のまん中の点が、ほかの道の車道の帯の中。交差点の中は除く） ----
                int overlap = 0;
                bool InCarriage(int k, Vector2 q)
                {
                    var r = S.roads[k]; var poly = B.polys[k]; float s = SeasidePlan.Project(poly, q); if (s < B.cut0[k] || s > B.cut1[k]) return false;
                    return Vector2.Distance(poly.At(s), q) < r.HalfLane - 0.02f;
                }
                for (int k = 0; k < S.roads.Count; k++)
                {
                    var r = S.roads[k]; var poly = B.polys[k];
                    for (float s = B.cut0[k]; s <= B.cut1[k]; s += 0.5f)
                        foreach (bool left in new[] { true, false })
                        {
                            var q = poly.At(s) + ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1) * (r.HalfLane + r.Side(left) * 0.5f);
                            for (int k2 = 0; k2 < S.roads.Count; k2++) if (k2 != k && InCarriage(k2, q)) overlap++;
                        }
                }
                rows.Add(("歩道と車道の重なり", overlap, "歩道の帯のまん中の点が、ほかの道の車道の帯の中"));
                // ---- 2. 道の高さ・3. 橋のつなぎ目 ----
                var where = new List<string>(); int buried = 0, step = 0, pts = 0, seam = 0; const float RoadY = -0.03125f, WalkY = 0.002f;
                for (int k = 0; k < S.roads.Count; k++)
                {
                    var r = S.roads[k]; var poly = B.polys[k];
                    for (float s = B.cut0[k] + 0.25f; s <= B.cut1[k] - 0.25f; s += 1.0f)
                    {
                        bool onBridge = k == SeasidePlan.BridgeRoad && s > SeasidePlan.BridgeS0 && s < SeasidePlan.BridgeS1;
                        var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s));
                        foreach (var (off, isWalk) in new[] { (0f, false), (r.HalfLane * 0.6f, false), (-r.HalfLane * 0.6f, false), (r.walkL ? r.HalfLane + r.Side(true) * 0.6f : float.NaN, true), (r.walkR ? -(r.HalfLane + r.Side(false) * 0.6f) : float.NaN, true) })
                        {
                            if (float.IsNaN(off)) continue; var q = c + n * off; pts++;
                            if (q.x < 0.2f || q.x > SeasideLayout.W - 0.2f || q.y < 0.2f || q.y > SeasideLayout.H - 0.2f) continue;
                            var t = Top(q.x, q.y); if (t == null) { buried++; if (where.Count < 6) where.Add($"埋{q.x:F0},{q.y:F0}"); continue; }
                            bool roadObj = t.Value.name.StartsWith("車道・縁石・歩道") || t.Value.name.StartsWith("白線") || t.Value.name.StartsWith("車道の橋");
                            if (!roadObj) { buried++; if (where.Count < 6) where.Add($"埋{q.x:F0},{q.y:F0}={t.Value.name}"); continue; }
                            float want = SeasidePlan.Hr(q.x, q.y) + (onBridge ? (isWalk ? 0.004f : -0.029f) : (isWalk ? WalkY : RoadY));
                            if (t.Value.name.StartsWith("白線")) want += 0.004f;
                            if (Mathf.Abs(t.Value.y - want) > 0.006f) { step++; if (where.Count < 8) where.Add($"段{q.x:F0},{q.y:F0}({r.name}){t.Value.y - want:F3}"); }
                        }
                    }
                }
                foreach (float se in new[] { SeasidePlan.BridgeS0, SeasidePlan.BridgeS1 })
                {
                    var poly = B.polys[SeasidePlan.BridgeRoad]; var c0 = poly.At(se - 0.08f); var c1 = poly.At(se + 0.08f);
                    var a = Top(c0.x, c0.y); var b = Top(c1.x, c1.y); if (a == null || b == null || Mathf.Abs(a.Value.y - b.Value.y) > 0.01f) seam++;
                }
                rows.Add(("道が芝に埋まる（車道・歩道の面がいちばん上に写らない）", buried, $"{pts}点 " + string.Join(" ", where)));
                rows.Add(("車道と歩道の高さの差（決めた高さから 6mm 以上ずれる）", step, $"{pts}点 " + string.Join(" ", where.Where(w => w.StartsWith("段")))));
                rows.Add(("橋のつなぎ目（道と橋の床の高さの差 1cm 以上）", seam, "車道の橋の両端"));
                if (SeasideCompact.On)
                {
                    // ---- 3b.（段1b 塊B）橋の床の面が、海抜の関数の高さ（人物・車が通る高さ。反りを含む）に合う。床のすぐ上から下へ光線（アーチの横の梁を避ける） ----
                    SeasideBridges.Prepare(); int deckBad = 0, deckPts = 0; var dWhere = new List<string>();
                    float? Near(float x, float z, float yFrom)
                    {
                        int n = Physics.RaycastNonAlloc(new Vector3(x, yFrom, z), Vector3.down, hits, 0.6f); if (n == 0) return null;
                        int bi = 0; for (int i = 1; i < n; i++) if (hits[i].distance < hits[bi].distance) bi = i; return hits[bi].point.y;
                    }
                    void Probe(string nm, Vector2 q, float want)
                    {
                        deckPts++; var h = Near(q.x, q.y, want + 0.3f);
                        if (h == null || Mathf.Abs(h.Value - want) > 0.0025f) { deckBad++; if (dWhere.Count < 6) dWhere.Add($"{nm}{q.x:F1},{q.y:F1}({(h == null ? "なし" : (h.Value - want).ToString("F3"))})"); }
                    }
                    {
                        var (C, D, L, hw) = SeasideBridges.RoadBridge; var N = new Vector2(-D.y, D.x); float rh = S.roads[SeasidePlan.BridgeRoad].HalfLane;
                        for (float s = -L + 0.4f; s <= L - 0.4f; s += 0.25f)
                            foreach (var (off, dy) in new[] { (-rh * 0.5f, SeasideBridges.DeckRoadY), (rh * 0.5f, SeasideBridges.DeckRoadY), (-(rh + 0.17f), SeasideBridges.DeckWalkY), (rh + 0.17f, SeasideBridges.DeckWalkY) })
                            { var q = C + D * s + N * off; Probe("車道の橋", q, SeasidePlan.Hr(q.x, q.y) + dy); }
                    }
                    {
                        var (C, D, L, hw) = SeasideBridges.FootBridge; var N = new Vector2(-D.y, D.x);
                        for (float s = -L + 0.1f; s <= L - 0.1f; s += 0.25f) { var q = C + D * s - N * (hw * 0.5f); Probe("人の橋", q, SeasideBridges.FootDeckY(s)); }
                    }
                    rows.Add(("橋の床の面と、海抜の関数の高さの差（人物・車が通る高さ。反りを含む。1cm 以上）", deckBad, $"{deckPts}点（車道の橋の車道と歩道・人の橋。0.25マスおき）、反りの中央 +{SeasideElevation.RoadCamberM:F2}m・+{SeasideElevation.FootArchM:F1}m " + string.Join(" ", dWhere)));
                    // ---- 3c.（段1b 塊B）人の橋のたもとの段の高さ（1段 20cm まで） ----
                    int stepBad = 0; var sWhere = new List<string>();
                    {
                        var (C, D, L, hw) = SeasideBridges.FootBridge;
                        foreach (float se in new[] { -1f, 1f })
                        {
                            var g = C + D * (se * (L + 0.25f)); float rise = (SeasideBridges.FootDeckY(se * L) - SeasidePlan.Hl(g.x, g.y)) / 3f * (float)SeasideElevation.MPU;
                            sWhere.Add($"{(se < 0 ? "西" : "東")} 1段 {rise * 100:F0}cm"); if (rise > 0.20f || rise < 0.02f) stepBad++;
                        }
                    }
                    rows.Add(("人の橋のたもとの段（1段 2〜20cm でない）", stepBad, string.Join("、", sWhere)));
                }
                // ---- 4. 川を渡る所で、橋のない所 ----
                int noBridge = 0;
                for (int k = 0; k < S.roads.Count; k++)
                {
                    var poly = B.polys[k];
                    for (float s = 0; s <= poly.Length; s += 0.25f)
                    {
                        if (k == SeasidePlan.BridgeRoad && s >= SeasidePlan.BridgeS0 && s <= SeasidePlan.BridgeS1) continue;
                        var q = poly.At(s); if (!double.IsNaN(E.RiverWater(q.x, q.y))) noBridge++;
                    }
                }
                foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
                {
                    var poly = new ShapePoly(p.pts.Select(SeasidePlan.V).ToList());
                    for (float s = 0; s <= poly.Length; s += 0.25f) { var q = poly.At(s); if (!double.IsNaN(E.RiverWater(q.x, q.y)) && !SeasideRoads.OnBridgePublic(q)) noBridge++; }
                }
                rows.Add(("道と人の道が川を渡る所で、橋のない所", noBridge, "道の中心の線・人の道の線を 1m おき"));
                // ---- 5. 欄干の左右のずれ ----
                var rails = SeasideBridges.RailRanges(); int railBad = rails.Count(r => Mathf.Abs(r.leftA - r.rightA) > 0.05f || Mathf.Abs(r.leftB - r.rightB) > 0.05f);
                rows.Add(("欄干の左右のずれ（0.05 マスより大きい橋）", railBad, $"橋 {rails.Count}"));
                // ---- 6. 行き止まり ----
                int deadBad = 0, dead = 0; var park = SeasidePlan.L.SiteOf("S11"); var sp = SeasideLayout.SeaParkingM;
                var rects = new[] { Rect.MinMaxRect((float)(park.pos.X - park.sx / 2), (float)(park.pos.Z - park.sz / 2), (float)(park.pos.X + park.sx / 2), (float)(park.pos.Z + park.sz / 2)), Rect.MinMaxRect((float)(sp.c.X - sp.sx / 2) / 4, (float)(sp.c.Z - sp.sz / 2) / 4, (float)(sp.c.X + sp.sx / 2) / 4, (float)(sp.c.Z + sp.sz / 2) / 4) };
                for (int i = 0; i < S.nodes.Count; i++)
                {
                    if (S.nodes[i].edge || B.degree[i] != 1) continue; dead++; var p = S.nodes[i].p;
                    bool atParking = rects.Any(rc => { var cl = new Vector2(Mathf.Clamp(p.x, rc.xMin, rc.xMax), Mathf.Clamp(p.y, rc.yMin, rc.yMax)); return Vector2.Distance(cl, p) < 0.3f; });
                    if (!atParking) deadBad++;
                }
                rows.Add(("行き止まりの先が駐車場でない", deadBad, $"行き止まり {dead}（登山口の駐車場・海辺の駐車場）"));
                if (dead != 2) rows.Add(("行き止まりの数が 2 でない", 1, $"{dead}"));
                // ---- 7. 建物の入口から、車道か人の道へ ----
                int noAccess = 0; foreach (var b in SeasidePlan.Buildings) if (SeasidePlan.FrontPath(b) == null && !(SeasideCompact.On && b.kind == "学校" && Dan2NorthLink.SchoolPaths.Any(p => (p.pts[0] - Dan2NorthLinkChecks.Mx(b.door)).magnitude < 0.5f))) noAccess++; // 2026-12-20（その3c-2）：学校の棟は、玄関から始まる校内の道で
                rows.Add(("建物の入口から、車道・歩道・人の道・広場へつながらない", noAccess, $"建物 {SeasidePlan.Buildings.Count}（玄関の通路で）"));
                // ---- 8. 東の端から西の端まで、車で ----
                var adj = new Dictionary<int, List<int>>(); foreach (var r in S.roads) { if (!adj.ContainsKey(r.a)) adj[r.a] = new List<int>(); if (!adj.ContainsKey(r.b)) adj[r.b] = new List<int>(); adj[r.a].Add(r.b); adj[r.b].Add(r.a); }
                int west = S.nodes.FindIndex(n => n.edge && n.p.x < 1), east = S.nodes.FindIndex(n => n.edge && n.p.x > SeasideLayout.W - 1);
                var seen = new HashSet<int> { west }; var qq = new Queue<int>(); qq.Enqueue(west); while (qq.Count > 0) { int u = qq.Dequeue(); foreach (var v in adj[u]) if (seen.Add(v)) qq.Enqueue(v); }
                rows.Add(("地図の西の端から東の端まで、車で抜けられない", seen.Contains(east) ? 0 : 1, $"道の網の節 {seen.Count}/{S.nodes.Count} がつながる"));
                rows.Add(("道の網の、つながっていない節", S.nodes.Count - seen.Count, ""));
                // ---- 9. 地面の穴 ----
                int holes = 0, gp = 0;
                for (float x = 0.25f; x < SeasideLayout.W; x += 0.5f) for (float z = 0.25f; z < SeasideLayout.H; z += 0.5f) { gp++; if (Top(x, z) == null) holes++; }
                rows.Add(("地面の穴（真上から光線を当てて、何にも当たらない所）", holes, $"{gp}点（0.5マスおき）"));
                // ---- 10. 木の根元 ----
                int tw = 0, tr = 0;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue; var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src == null) continue;
                    if (!new[] { "Tree01", "Conifer01", "BlossomTree01", "Shrub01", "StreetTree01" }.Contains(src.name)) continue;
                    var p = t.position; if (!double.IsNaN(E.RiverWater(p.x, p.z)) || E.CoastDistance(p.x, p.z) < 0.5) tw++;
                    if (SeasideGround.RF.At(p.x, p.z) < 0.2f) tr++;
                }
                foreach (var line in File.Exists(SeasideNature.TreesCsv) ? File.ReadAllLines(SeasideNature.TreesCsv).Skip(1) : new string[0])
                {
                    var c = line.Split(','); float x = float.Parse(c[0]), z = float.Parse(c[2]); if (!c[3].StartsWith("遠く")) continue;
                    if (!double.IsNaN(E.RiverWater(x, z))) tw++; if (SeasideGround.RF.At(x, z) < 0.2f) tr++;
                }
                rows.Add(("木の根元が水の中", tw, "")); rows.Add(("木の根元が車道・歩道の上", tr, ""));
                if (SeasideCompact.On)
                {
                    // ---- 10b.（段1b 塊C）草の根元（板の下端の中央）。真上から光線を当てた、いちばん上の面の名前と、水・砂・建物・敷地の式 ----
                    var gRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SeasideGrass.RootName); int gn = 0, gPaved = 0, gWater = 0, gBuild = 0, gSite = 0; var gWhere = new List<string>();
                    var track = SeasidePlan.L.SiteOf("S03"); var tc = SeasidePlan.V(track.pos); var trackR = new Rect(tc.x - (float)track.sx / 2, tc.y - (float)track.sz / 2, (float)track.sx, (float)track.sz);
                    string[] paved = { "車道・縁石・歩道", "白線", "車道の橋", "人の道", "噴水広場", "駐車場" };
                    if (gRoot != null)
                        foreach (var gpb in gRoot.GetComponentsInChildren<PixelBillboards>())
                            foreach (var c in gpb.cards)
                            {
                                if (!gpb.name.StartsWith("草の区画")) continue; // 低木（Shrub01）の葉の房は除く
                                var w = gpb.transform.TransformPoint(c.position); var q = new Vector2(w.x, w.z); gn++;
                                var t = Top(w.x, w.z); if (t != null && paved.Any(pv => t.Value.name.StartsWith(pv))) { gPaved++; if (gWhere.Count < 6) gWhere.Add($"{t.Value.name.Split('（')[0]}{w.x:F1},{w.z:F1}"); }
                                if (!double.IsNaN(E.RiverWater(w.x, w.z)) || E.CoastDistance(w.x, w.z) < 1.2) gWater++;
                                if (SeasidePlan.Buildings.Any(b => b.box.Contains(q))) gBuild++;
                                if (trackR.Contains(q)) gSite++;
                            }
                    rows.Add(("草の根元が、車道・歩道・人の道・広場・駐車場・橋の上（いちばん上の面）", gPaved, $"草の板 {gn}枚 " + string.Join(" ", gWhere)));
                    rows.Add(("草の根元が、水面・濡れた砂・海", gWater, ""));
                    rows.Add(("草の根元が、建物の中", gBuild, $"建物 {SeasidePlan.Buildings.Count}"));
                    rows.Add(("草の根元が、競技場と走路の敷地の中", gSite, ""));
                    rows.Add(("草の板の総数が上限より多い（枚）", Math.Max(0, gn - SeasideGrass.Cap), $"{gn}枚、上限 {SeasideGrass.Cap}"));
                }
                // ---- 11. 足元の小物（S2）と建物：浮かない、埋まらない（足元の 5点の地面の高さと、置いた高さの差） ----
                int pf = 0, pb = 0, pn = 0;
                var air = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("空気感")); var s2 = air != null ? air.transform.Find("足元の小物 S2") : null;
                if (s2 != null)
                    foreach (Transform t in s2)
                    {
                        var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); var he = AirPropsPlace.HalfExtents(src != null ? src.name : t.name); pn++;
                        bool fl = false, bu = false;
                        foreach (var o in new[] { Vector3.zero, new Vector3(he.x, 0, he.z), new Vector3(-he.x, 0, he.z), new Vector3(he.x, 0, -he.z), new Vector3(-he.x, 0, -he.z) })
                        {
                            var w = t.TransformPoint(o * 0.9f); var h = Top(w.x, w.z); if (h == null) { fl = true; continue; }
                            if (h.Value.y < t.position.y - 0.012f) fl = true; if (h.Value.y > t.position.y + 0.012f) bu = true;
                        }
                        if (fl) { pf++; if (where.Count < 12) where.Add($"浮{t.position.x:F0},{t.position.z:F0}({t.name})"); } if (bu) pb++;
                    }
                rows.Add(("足元の小物が浮く（足元の地面が 1.2cm 以上低い）", pf, $"S2 の {pn} " + string.Join(" ", where.Where(w => w.StartsWith("浮"))))); rows.Add(("足元の小物が埋まる（足元の地面が 1.2cm 以上高い）", pb, $"S2 の {pn}"));
                int bf = 0, bb = 0;
                foreach (var b in SeasidePlan.Buildings)
                {
                    foreach (var q in b.box.Corners().Concat(new[] { b.box.c }))
                    {
                        var qi = b.box.c + (q - b.box.c) * 0.98f; float g = SeasideGround.TerrainY(qi.x, qi.y); if (b.kind == "料金所" && Dan2Remains.OnPlate(qi)) g = Mathf.Max(g, Dan2Remains.PlateY); // 2026-12-22：料金所は石の台の上
                        if (g > b.y + 0.012f) { bb++; break; }
                        if (g < b.y - 0.05f) { bf++; break; }
                    }
                }
                // ---- 2026-12-11 段1b 塊A-3：つめたあとの重なり（機械の点検） ----
                var bl = SeasidePlan.Buildings; int obb = 0, obr = 0, obf = 0, ofr = 0;
                for (int i = 0; i < bl.Count; i++) for (int j = i + 1; j < bl.Count; j++) if (bl[i].box.Overlaps(bl[j].box, 0.05f)) obb++;
                foreach (var b in bl) if (b.box.Corners().Concat(new[] { b.box.c }).Any(q => b.kind == "料金所" ? Dan2Remains.InCarriage(q) : SeasideGround.RF.At(q.x, q.y) < 0.02f)) obr++; // 2026-12-22（その2）：料金所は、道の縁の帯の上の石の島に建つ（本人の指示）。車道の面とだけ比べる
                foreach (var b in bl) if (SeasideLayout.Fields.Any(f => b.box.Corners().Any(q => q.x * 4 > f.x0 && q.x * 4 < f.x1 && q.y * 4 > f.z0 && q.y * 4 < f.z1))) obf++;
                var siteRects = new List<(string n, Rect r)>();
                foreach (var id in new[] { "S01", "S03", "S07", "S11", "S18" }) { var s = SeasidePlan.L.SiteOf(id); siteRects.Add((s.name, Rect.MinMaxRect((float)(s.pos.X - s.sx / 2), (float)(s.pos.Z - s.sz / 2), (float)(s.pos.X + s.sx / 2), (float)(s.pos.Z + s.sz / 2)))); }
                { var sp2 = SeasideLayout.SeaParkingM; siteRects.Add(("海辺の駐車場", Rect.MinMaxRect((float)(sp2.c.X - sp2.sx / 2) / 4, (float)(sp2.c.Z - sp2.sz / 2) / 4, (float)(sp2.c.X + sp2.sx / 2) / 4, (float)(sp2.c.Z + sp2.sz / 2) / 4))); }
                int oss = 0; for (int i = 0; i < siteRects.Count; i++) for (int j = i + 1; j < siteRects.Count; j++) if (siteRects[i].r.Overlaps(siteRects[j].r)) oss++;
                foreach (var b in bl) if (siteRects.Any(sr => sr.n != "噴水広場" && b.kind != "学校" && b.box.Corners().Any(q => sr.r.Contains(q)))) obf++;
                var lots = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("住宅のまわり"));
                if (lots != null) foreach (Transform t in lots.transform) if (SeasideGround.RF.At(t.position.x, t.position.z) < 0.05f) ofr++;
                rows.Add(("建物どうしの重なり", obb, $"建物 {bl.Count}")); rows.Add(("建物と道（車道・歩道の帯）の重なり", obr, "建物の角と中心"));
                rows.Add(("建物と、畑・敷地（学校・競技場・駐車場・共同畑）の重なり", obf, "")); rows.Add(("敷地どうしの重なり", oss, $"敷地 {siteRects.Count}"));
                rows.Add(("住宅のまわりの物（車・物置・花壇・生け垣・柵）が道の帯の上", ofr, ""));
                if (SeasideCompact.On) Dan2Remains.Rows(scene, rows, names.Where(k => k.Value.StartsWith("車道・縁石・歩道") || k.Value.StartsWith("車道の橋")).Select(k => k.Key).ToList()); // 2026-12-22：空き地の柵・板・郵便受けと道、灯台と人の道
                if (SeasideCompact.On) SeasideKitBlock.Rows(scene, rows); // 2026-12-23：街へ広げる その1（広場の区画）
                if (SeasideCompact.On) { DetailTrial.Rows(scene, rows); StadiumSet.Rows(scene, rows); } // 2026-12-23：描き込み その2（人の橋・東口の門の版）
                rows.Add(("建物の足元が埋まる（地面が 1.2cm 以上高い）", bb, $"建物 {SeasidePlan.Buildings.Count}")); rows.Add(("建物の足元が浮く（地面が 5cm 以上低い）", bf, $"建物 {SeasidePlan.Buildings.Count}"));
                // 2026-12-11 段2 塊B：競技場の走路（1レーンは、内側の線から 0.30m 外で 400m ±5cm。走路の舗装の面が水平）
                if (Dan2Place.Ready)
                {
                    float lm = Dan2Stadium.Lane1Meters; rows.Add(("競技場の1レーンの長さが 400m から 5cm より大きくずれる", Mathf.Abs(lm - 400f) > 0.05f ? 1 : 0, $"{lm:F3}m"));
                    // 2026-12-20（その5b）：前の走路の形は、シーンから外した。ないときは、その5 の走路の形（芝のシェーダーの物）で測る（半円の舗装は 0.1cm 低い面で、幅 0.8cm の中）
                    var trk = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(m => m.name == "走路・線・フィールド");
                    if (trk == null) trk = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(m => m.name == Dan2Ground5.TrackSG); int notFlat = 0; string fl = "走路の形がない";
                    if (trk != null) { var vs = trk.sharedMesh.vertices; var ix = trk.sharedMesh.GetTriangles(0); float lo = ix.Min(i => vs[i].y), hi = ix.Max(i => vs[i].y); notFlat = hi - lo > 0.002f ? 1 : 0; fl = $"舗装の面の高さの幅 {(hi - lo) * 400f:F1}cm"; }
                    rows.Add(("競技場の走路の面が水平でない（高さの幅 0.8cm より大きい）", notFlat, fl));
                    // 2026-12-20（その5）：その5 の走路のメッシュの面も水平か。内側の縁（縁石と排水のふた）のすき間・重なり・浮きと、内側の物との重なり
                    var trk5 = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(m => m.name == Dan2Ground5.TrackSG); int notFlat5 = 0; string fl5 = "その5 の走路の形がない";
                    if (trk5 != null) { var vs = trk5.sharedMesh.vertices; var ix = trk5.sharedMesh.GetTriangles(0); var hs = ix.Select(i => vs[i].y).Where(y => y > Dan2Stadium.Y0 + 0.0035f).ToList(); float lo = hs.Min(), hi = hs.Max(); notFlat5 = hi - lo > 0.002f ? 1 : 0; fl5 = $"走路の帯の高さの幅 {(hi - lo) * 400f:F1}cm（半円の舗装は 地面＋{Dan2Stadium.InfieldPaveY * 400f:F1}cm の面で、別）"; }
                    rows.Add(("その5：走路の面が水平でない（高さの幅 0.8cm より大きい）", notFlat5, fl5));
                    Dan2Ground5.Rows(scene, rows);
                    Dan2TurfBlades.Rows(scene, rows); // 2026-12-20（その5b）：芝の草の板（芝の長方形の外・物の足もと・根元と芝の面の差）
                    Dan2Practice.Rows(scene, rows); // 2026-12-20（その6）：放課後の練習の風景（走る道すじ・重なり・小物の置き場所・足もとの高さ）
                    FenceRows(scene, rows);
                    // 2026-12-19（その3c-1）：道の端のつながり・道の勾配・柵の埋まりと浮き・行けるか（海辺の町ぜんぶ。今回の所の数と、触らない所の一覧）
                    float? TopGround(float x, float z)
                    {
                        int n = Physics.RaycastNonAlloc(new Vector3(x, 60f, z), Vector3.down, hits, 140f); float? best = null;
                        for (int i = 0; i < n; i++) { var nm = names.TryGetValue(hits[i].collider, out var s) ? s : ""; if (!GroundNames.Any(g => nm.StartsWith(g))) continue; if (!best.HasValue || hits[i].point.y > best.Value) best = hits[i].point.y; }
                        return best;
                    }
                    Dan2NorthLinkChecks.Rows(scene, rows, TopGround);
                }
            }
            finally { foreach (var g in temp) Object.DestroyImmediate(g); }
            // 2026-12-22（その8）：シーンに保存されたフォグ（ファイルの m_Fog）。「なし」だと、ビルドで遠くのかすみが出ない。直す所は SeasideFogOnSave
            var fogLine = File.ReadLines(SeasideBuilder.ScenePath).FirstOrDefault(l => l.StartsWith("  m_Fog:")) ?? "m_Fog の行がない";
            rows.Add(("その8：シーンに保存されたフォグが、ありになっていない", fogLine.Trim() == "m_Fog: 1" ? 0 : 1, fogLine.Trim()));
            var sb = new StringBuilder(); sb.AppendLine("check,count,note"); foreach (var r in rows) sb.AppendLine($"{r.name},{r.n},{r.note.Replace(',', '、')}");
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CsvPath);
            return "点検：" + string.Join("、", rows.Select(r => $"{r.name} {r.n}"));
        }

        /// <summary>
        /// 2026-12-19（その3b）：競技場の柵と門と木。シーンの「競技場の柵」の部品を、ローカルの x に沿って 1/32マスおきに測る（柱の中心の線と、板の外の面）。
        /// ①道の帯（町の人の道・競技場の道・前庭）と重なる部品、②門の柱の内の間に入る部品、③柵の角と辺の途中の切れ目（門と、学校との共用の入口の北の切れ目を除く）、④柵の中の木の幹。
        /// </summary>
        static void FenceRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var pieces = all.Where(t => t.name == Dan2Stadium.FenceName).ToList();
            float Len(Transform t) { var s = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); string n = s != null ? s.name : ""; return n.StartsWith("Fence01_075") ? 0.75f : n.StartsWith("Fence01_100") ? 1f : 2f; }
            List<Vector3> Samples(Transform t) { var l = new List<Vector3>(); float L = Len(t); for (float x = 0; x <= L + 1e-4f; x += 1f / 32f) { l.Add(t.TransformPoint(new Vector3(x, 0, 0))); l.Add(t.TransformPoint(new Vector3(x, 0, -0.016f))); } return l; }
            var samples = pieces.ToDictionary(t => t, Samples);
            // ① 道の帯
            var bands = new List<(Vector2 a, Vector2 b, float hw)>();
            foreach (var p in SeasidePlan.L.Paths) for (int i = 1; i < p.pts.Count; i++) bands.Add((SeasidePlan.V(p.pts[i - 1]), SeasidePlan.V(p.pts[i]), (float)p.width * 0.5f));
            var ls = Dan2WaitArea.Lines; for (int li = 0; li < ls.Count; li++) for (int i = 1; i < ls[li].Count; i++) bands.Add((ls[li][i - 1], ls[li][i], Dan2WaitArea.LineHalf[li]));
            var fcs = Dan2EastSide.CheckForecourtsU; // 2026-12-20（その3c-2）：前庭は、正門と東口の外の 2つ（柵の線から 5cm 外から）
            bool OnPath(Vector3 w)
            {
                var q = new Vector2(w.x, w.z); if (fcs.Any(fc => fc.Contains(q))) return true;
                foreach (var (a, b, hw) in bands) { var ab = b - a; float l2 = ab.sqrMagnitude; float t = l2 < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); if ((a + ab * t - q).magnitude < hw) return true; }
                return false;
            }
            var onPath = pieces.Where(t => samples[t].Any(OnPath)).ToList();
            rows.Add(("競技場の柵の部品が、道の帯（人の道・競技場の道・東口の前庭）と重なる", onPath.Count, $"柵の部品 {pieces.Count} " + string.Join(" ", onPath.Take(4).Select(t => $"{t.position.x:F1},{t.position.z:F1}"))));
            // ② 門の柱の内の間
            // 2026-12-20（その4a）：丸太の門（Sea2_ForestGate）は、forest の門の名前で探す（東口の C2 の親の物を、丸太の門と取りちがえない）
            var fgs = SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03"));
            var gates = all.Where(t => fgs.Any(g => g.forest && t.name == "競技場の門（" + g.label + "）")).ToList(); int inGate = 0;
            foreach (var g in gates) foreach (var t in pieces) if (samples[t].Any(w => { var lp = g.InverseTransformPoint(w); return Mathf.Abs(lp.x) < (float)SeasideCompact.GateInnerHalf && Mathf.Abs(lp.z) < 0.1f; })) inGate++;
            // 2026-12-19（その3c-1）：北口（G3）の通れる幅（柱の内の間）にも。2026-12-20（その4a）：東口（G4。C2。柵は南北の向き）にも
            var others = fgs.Where(x => !x.forest).ToList();
            foreach (var g in others) foreach (var t in pieces) if (samples[t].Any(w => g.side % 2 == 0
                ? Mathf.Abs(w.x - (float)g.p.X) < (float)g.inner && Mathf.Abs(w.z - (float)g.p.Z) < 0.1f
                : Mathf.Abs(w.z - (float)g.p.Z) < (float)g.inner && Mathf.Abs(w.x - (float)g.p.X) < 0.1f)) inGate++;
            rows.Add(("競技場の門の柱の内の間に、柵の部品が入る", inGate, $"丸太の門 {gates.Count}＋{string.Join("・", others.Select(g => g.label))}"));
            // ③ 角と辺の途中の切れ目
            var s03 = SeasidePlan.L.SiteOf("S03"); var sides = SeasideCompact.FenceSides(s03); var gl = SeasideCompact.FenceGates(s03); int open = 0; var where = new List<string>();
            for (int k = 0; k < 4; k++)
            {
                var a = SeasidePlan.V(sides[k].a); var b = SeasidePlan.V(sides[k].b); float len = (b - a).magnitude; var dir = (b - a) / len; var nrm = new Vector2(-dir.y, dir.x);
                var cover = new List<(float s0, float s1)>();
                foreach (var t in pieces)
                {
                    var p0 = new Vector2(t.position.x, t.position.z) - a; var e = t.TransformPoint(new Vector3(Len(t), 0, 0)); var p1 = new Vector2(e.x, e.z) - a;
                    if (Mathf.Abs(Vector2.Dot(p0, nrm)) > 0.02f || Mathf.Abs(Vector2.Dot(p1, nrm)) > 0.02f) continue; // この辺の部品だけ
                    float u0 = Vector2.Dot(p0, dir), u1 = Vector2.Dot(p1, dir); cover.Add((Mathf.Min(u0, u1) - (float)SeasideCompact.PostHalf, Mathf.Max(u0, u1) + (float)SeasideCompact.PostHalf));
                }
                foreach (var g in gl.Where(g => g.side == k)) cover.Add(((float)(g.along - g.outer), (float)(g.along + g.outer))); // 2026-12-20（その3c-2）：学校との共用の入口の北の切れ目は、なくした
                cover.Sort((p, q) => p.s0.CompareTo(q.s0)); float cur = 0f;
                foreach (var (s0, s1) in cover) { if (s0 > cur + 0.02f) { open++; if (where.Count < 6) where.Add($"辺{k} {cur:F2}〜{s0:F2}"); } cur = Mathf.Max(cur, s1); }
                if (cur < len - 0.02f) { open++; if (where.Count < 6) where.Add($"辺{k} {cur:F2}〜{len:F2}"); }
            }
            rows.Add(("競技場の柵の切れ目（角と辺の途中。門を除く）", open, string.Join(" ", where)));
            // ④ 柵の中の木の幹
            int treesIn = 0;
            foreach (var t in all)
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue; var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src == null || !Dan2Stadium.TreePrefabs.Contains(src.name)) continue;
                if (Dan2Stadium.InsideFence(new Vector2(t.position.x, t.position.z))) treesIn++;
            }
            rows.Add(("競技場の柵の中に、木の幹がある", treesIn, ""));
        }
    }
}
