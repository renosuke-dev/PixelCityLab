using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.Air;
using PixelCity.LookTest;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊D）：今ある建物と設備を、置き場に並べる（新しい建物は作らない）。
    /// - 建物：SeasidePlan の置き場（JSON の住宅の中心と、道に出る位置。店と工場と学校は ★設計の位置）に、水平の台の高さで。入口は道（または広場）の側。玄関の通路（敷石）で、歩道か人の道へつなぐ。
    /// - 敷地の印（段2〜3の物）：大きさのある敷地は砂利の地面と石の縁、位置だけの物は丸い砂利の印。競技場は、400m・4レーンの走路の線（下書き）と、敷地の縁。
    /// - 果樹園（今ある樹木を仮に並べる）、増設の候補 4区画（柵）、庭木、地図の端の木立（道の切り口を隠す）、草地の木。
    /// - 空気感：かすみ F1・色調整 T3 は写しのまま。★足元の小物 S2 は、この街の建物に合わせて置き直す（台の上だけ。入口・玄関の通路・道の帯を避ける）。
    /// - 車：今の標準の車を、駐車場と道ばたに止める。人物：噴水広場、人の橋、海岸通りの歩道。位置の切り替え（F1〜F9、N）。
    /// </summary>
    public static class SeasidePlace
    {
        static GameObject Pf(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
        static float YawFacing(Vector2 front) => Mathf.Atan2(-front.x, -front.y) * Mathf.Rad2Deg;
        static Transform RootOf(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == name).ToList()) Object.DestroyImmediate(old);
            var r = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(r, scene); return r.transform;
        }
        /// <summary>競技場のまわりで置かなかった木の数（Dan2Stadium.TreeBlocked。2026-12-19 その3b）。</summary>
        static int stadiumSkipped;
        static GameObject Put(Transform parent, GameObject pf, string label, Vector3 p, float yaw, float scale = 1f)
        {
            // ★2026-12-19（その3b）：幹が競技場の柵の中、または枝先が走路・延長・走幅跳の上に入る木は、置かない。
            // 乱数を引いたあと（呼ぶ側の引数を作ったあと）に判定するので、ほかの木の位置は変わらない
            if (SeasideCompact.On && pf != null && Dan2Stadium.TreePrefabs.Contains(pf.name) && Dan2Stadium.TreeBlocked(new Vector2(p.x, p.z), Dan2Stadium.TreeReach(pf, scale))) { stadiumSkipped++; return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); go.transform.localScale = Vector3.one * scale; go.name = label; return go;
        }
        static readonly List<Vector2> occupied = new List<Vector2>();
        static bool FreeSpot(Vector2 p, float r)
        {
            if (p.x < 0.6f || p.y < 0.6f || p.x > SeasideLayout.W - 0.6f || p.y > SeasideLayout.H - 0.6f) return false;
            if (SeasideGround.RF.At(p.x, p.y) < 0.6f + r || SeasideGround.RF.Paved(p.x, p.y)) return false;
            if (SeasidePlan.PathDist(p) < 0.4f + r) return false;
            var (s, d, _, _, _) = SeasidePlan.E.Nearest(p.x, p.y); if (Math.Abs(d) < SeasidePlan.E.RiverReach(s, p.y) + 0.3) return false;
            if (SeasidePlan.E.CoastDistance(p.x, p.y) < SeasideGround.BeachOut + 0.5) return false;
            foreach (var b in SeasidePlan.Buildings) if (b.box.Contains(p, 0.6f + r)) return false;
            foreach (var q in occupied) if (Vector2.Distance(p, q) < 1.2f + r) return false;
            return true;
        }

        static float YawAlong(Vector2 ax) => Mathf.Atan2(-ax.y, ax.x) * Mathf.Rad2Deg; // 部品のローカルの X を ax へ向ける

        /// <summary>
        /// ★2026-12-11 段1b 塊A-3：住宅のまわりを埋める。横の片方に車を止める所（車 1台）、もう片方に物置か花壇、裏に生け垣か柵（家の幅に沿って）。
        /// ほかの物・道・人の道・川・砂浜と重ならない所だけ（FreeSpot）。
        /// </summary>
        static string FillLots(UnityEngine.SceneManagement.Scene scene, System.Random rng)
        {
            var root = RootOf(scene, "住宅のまわり（段1b）"); int parked = 0, sheds = 0, beds = 0, hedges = 0, fences = 0;
            string[] cars = { "Car01_C3_Silver", "Car01_C3_White", "Car01_C3_Blue", "Car01_C3_Red", "Van01_C3" };
            foreach (var b in SeasidePlan.Buildings.Where(b => b.kind.Contains("住宅") || b.kind == "アパート"))
            {
                var ax = b.box.ax; var fr = b.front; float hx = b.box.hx, hz = b.box.hz; int side = rng.Next(2) == 0 ? 1 : -1;
                var drive = b.box.c + ax * side * (hx + 1.15f) + fr * (hz - 0.6f);
                if (FreeSpot(drive, 0.25f)) { Put(root, Pf(cars[rng.Next(cars.Length)]), $"車を止める所（{b.lot}）", new Vector3(drive.x, SeasidePlan.Hl(drive.x, drive.y), drive.y), Mathf.Atan2(fr.x, fr.y) * Mathf.Rad2Deg); occupied.Add(drive); parked++; }
                var other = b.box.c - ax * side * (hx + 0.9f) - fr * (hz * 0.25f);
                if (FreeSpot(other, 0.3f))
                {
                    bool shed = rng.NextDouble() < 0.5;
                    Put(root, Pf(shed ? "ToolShed02_C3" : "FlowerBed01_C3"), shed ? $"物置（{b.lot}）" : $"花壇（{b.lot}）", new Vector3(other.x, SeasidePlan.Hl(other.x, other.y), other.y), YawAlong(fr));
                    occupied.Add(other); if (shed) sheds++; else beds++;
                }
                bool hedge = rng.NextDouble() < 0.6; var back = b.box.c - fr * (hz + 1.4f);
                for (float u = -hx; u <= hx + 0.01f; u += hedge ? 2.0f : 1.0f)
                {
                    var q = back + ax * u; if (!FreeSpot(q, -0.45f)) continue;
                    if (hedge) { Put(root, Pf("Hedge01"), $"生け垣（{b.lot}）", new Vector3(q.x, SeasidePlan.Hl(q.x, q.y), q.y), YawAlong(ax)); hedges++; }
                    else { var q0 = q - ax * 0.5f; Put(root, Pf("Fence01_100_C3"), $"柵（{b.lot}）", new Vector3(q0.x, SeasidePlan.Hl(q0.x, q0.y), q0.y), YawAlong(ax)); fences++; }
                    occupied.Add(q);
                }
            }
            return $"住宅のまわり：車を止める所 {parked}、物置 {sheds}、花壇 {beds}、生け垣 {hedges}、柵 {fences}";
        }

        /// <summary>
        /// ★2026-12-11 段1b 塊A-3：何もない芝を減らす。道から 10m 以上、建物から 18m 以上離れた芝で、ゆっくり変わる模様が濃い所に、木立（今ある樹木）を。
        /// 残る広い芝は、草地（塊C の草）・畑・駐車場にする（草は塊C で生やす）。
        /// </summary>
        static string FillOpenLawn(Transform nRoot, System.Random rng)
        {
            int n = 0, pines = 0; string[] kinds = { "Tree01", "Conifer01", "Tree01", "BlossomTree01", "Conifer01" };
            // ★海岸通りと砂浜の間：遊歩道の内の縁から陸へ、松のような木立（針葉樹）の帯（2〜4列）
            var E = SeasidePlan.E;
            for (double u = 0; u < E.CoastLength; u += 2.1)
            {
                var (q, inl) = E.CoastAt(u);
                for (int k = 0; k < 4; k++)
                {
                    var pv = q + inl * (SeasideElevation.PromIn + 1.4 + k * 2.0 + (rng.NextDouble() - 0.5) * 0.8); var p = SeasidePlan.V(pv);
                    if (p.x < 1 || p.y < 1 || p.x > SeasideLayout.W - 1 || p.y > SeasideLayout.H - 1) continue;
                    if (SeasideGround.RF.At(p.x, p.y) < 1.4f || !FreeSpot(p, 0.2f)) continue;
                    Put(nRoot, Pf("Conifer01"), "松のような木立（海岸通りと砂浜の間）", new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y), rng.Next(360), 0.9f + (float)rng.NextDouble() * 0.35f); occupied.Add(p); pines++;
                }
            }
            for (float x = 1.5f; x < SeasideLayout.W - 1.5f; x += 1.7f)
                for (float z = 1.5f; z < SeasideLayout.H - 1.5f; z += 1.7f)
                {
                    var p = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 1.0f, z + (float)(rng.NextDouble() - 0.5) * 1.0f);
                    if (z > SeasideElevation.ForestEdge(p.x) - 2.0) continue; // 森は森の作りが植える
                    var w = SeasideGround.Weights(p.x, p.y); if (w[(int)Cls.Lawn] + w[(int)Cls.Meadow] < 0.7f) continue;
                    if (SeasideGround.RF.At(p.x, p.y) < 2.5f) continue;
                    if (SeasidePlan.Buildings.Any(b => b.box.Contains(p, 4.5f))) continue;
                    if (SeasidePlan.E.PadAt(p.x, p.y, 0.8) != null) continue;
                    if (SeasideLayout.Fields.Any(f => p.x * 4 > f.x0 - 6 && p.x * 4 < f.x1 + 6 && p.y * 4 > f.z0 - 6 && p.y * 4 < f.z1 + 6)) continue;
                    if (SeasideGround.Noise(p.x * 0.05f + 3.1f, p.y * 0.05f + 7.7f) < 0.6f) continue; // ★かたまり（木立）に見えるよう、模様の濃い所だけに、間を詰めて
                    if (!FreeSpot(p, 0.4f)) continue;
                    Put(nRoot, Pf(kinds[rng.Next(kinds.Length)]), "木立（段1b。空いた芝を埋める）", new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y), rng.Next(360), 0.85f + (float)rng.NextDouble() * 0.35f); occupied.Add(p); n++;
                }
            return $"海岸の松のような木立 {pines}、空いた芝の木立 {n}";
        }

        public static string Build(UnityEngine.SceneManagement.Scene scene, Transform worldRoot, string folder)
        {
            var log = new List<string>(); occupied.Clear(); stadiumSkipped = 0; var E = SeasidePlan.E; var rng = new System.Random(20261210);
            // ---- 建物 ----
            var bRoot = RootOf(scene, "建物"); var buildingGos = new List<GameObject>();
            foreach (var b in SeasidePlan.Buildings)
            {
                if (b.kind == "学校") continue;
                buildingGos.Add(Put(bRoot, Pf(b.prefab), b.label, b.origin, b.yaw));
            }
            var school = RootOf(scene, "学校（今の校舎と体育館）");
            foreach (var b in SeasidePlan.Buildings.Where(x => x.kind == "学校")) buildingGos.Add(Put(school, Pf(b.prefab), b.label, b.origin, b.yaw));
            // 校門（学校と競技場の共用入口。S05）。2026-12-20（その3c-2）：つめた地図では置かない（学校の門は、正門 G1 と通用門 G2）
            if (!SeasideCompact.On) { var g = SeasidePlan.V(SeasidePlan.L.SiteOf("S05").pos); Put(school, Pf("SchoolGate02_C3"), "校門（学校と競技場の共用入口）", new Vector3(g.x + 0.3f, SeasidePlan.Hl(g.x + 0.3f, g.y), g.y), 90f); }
            log.Add($"建物 {buildingGos.Count}");
            // ---- 玄関の通路 ----
            log.Add(EntryPaths(worldRoot, folder));
            log.Add(SiteMarks(worldRoot, folder));
            // ---- 自然物（果樹・庭木・木立・草地の木）と、増設の候補の柵 ----
            var nRoot = RootOf(scene, "自然物"); int fruit = 0, garden = 0, grove = 0, meadow = 0, fences = 0;
            string[] gardenTrees = { "Tree01", "Conifer01", "BlossomTree01", "Tree01", "Conifer01" };
            foreach (var f in SeasideLayout.Fields.Where(f => f.kind == "orchard"))
                for (float x = (float)f.x0 / 4 + 1.2f; x < f.x1 / 4 - 0.8f; x += 2.5f)
                    for (float z = (float)f.z0 / 4 + 1.2f; z < f.z1 / 4 - 0.8f; z += 2.5f)
                    {
                        var p = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 0.2f, z + (float)(rng.NextDouble() - 0.5) * 0.2f);
                        Put(nRoot, Pf(rng.NextDouble() < 0.3 ? "BlossomTree01" : "Tree01"), $"果樹（仮。{f.name}）", new Vector3(p.x, SeasidePlan.Hl(p.x, p.y), p.y), rng.Next(360), 0.7f); fruit++;
                    }
            foreach (var b in SeasidePlan.Buildings.Where(b => b.kind.Contains("住宅") || b.kind == "アパート"))
            {
                // 裏の角に 1本、横に 1本（芝の上、ほかの物から離して）
                foreach (var cand in new[] { b.box.c - b.front * (b.box.hz + 1.0f) + b.box.ax * (b.box.hx * 0.6f), b.box.c + b.box.ax * (b.box.hx + 1.0f) * (rng.Next(2) == 0 ? 1 : -1) })
                {
                    if (!FreeSpot(cand, 0.3f)) continue;
                    Put(nRoot, Pf(gardenTrees[rng.Next(gardenTrees.Length)]), $"庭木（{b.lot}）", new Vector3(cand.x, SeasidePlan.Hl(cand.x, cand.y), cand.y), rng.Next(360)); occupied.Add(cand); garden++;
                }
            }
            if (SeasideCompact.On) log.Add(FillLots(scene, rng) + "、" + FillOpenLawn(nRoot, rng));
            // 地図の端の木立：海岸通りの切り口のまわり（道の両側と、道の先の上に枝がかかる位置）
            foreach (float ex in new[] { 0f, (float)SeasideLayout.W })
            {
                float zr = (float)E.ZRoad(ex); float sg = ex < 1 ? 1 : -1;
                for (int i = 0; i < 26; i++)
                {
                    float x = ex + sg * (0.6f + (float)rng.NextDouble() * 9f), z = zr + (float)(rng.NextDouble() - 0.5) * 22f;
                    var p = new Vector2(x, z); if (SeasideGround.RF.At(x, z) < 0.3f || !FreeSpot(p, 0.0f) && SeasideGround.RF.At(x, z) < 1.2f) continue;
                    if (SeasidePlan.E.CoastDistance(x, z) < SeasideGround.BeachOut + 0.5) continue;
                    Put(nRoot, Pf(rng.NextDouble() < 0.5 ? "Tree01" : "Conifer01"), "地図の端の木立", new Vector3(x, SeasidePlan.Hg(x, z), z), rng.Next(360), 1.0f + (float)rng.NextDouble() * 0.3f); occupied.Add(p); grove++;
                }
            }
            // 草地の木（東岸と、海岸通りの南の草地。かたまりで）
            for (int tries = 0; tries < 2000 && meadow < 70; tries++)
            {
                var c = new Vector2((float)rng.NextDouble() * (float)SeasideLayout.W, (float)SeasideCompact.Zu(100) + (float)rng.NextDouble() * (float)(SeasideCompact.Zu(660) - SeasideCompact.Zu(100)));
                var w = SeasideGround.Weights(c.x, c.y); if (w[(int)Cls.Meadow] < 0.5f) continue;
                int k = 2 + rng.Next(4);
                for (int j = 0; j < k && meadow < 70; j++)
                {
                    var p = c + new Vector2((float)(rng.NextDouble() - 0.5) * 6f, (float)(rng.NextDouble() - 0.5) * 6f);
                    if (!FreeSpot(p, 0.3f) || SeasideLayout.Fields.Any(f => p.x * 4 > f.x0 - 4 && p.x * 4 < f.x1 + 4 && p.y * 4 > f.z0 - 4 && p.y * 4 < f.z1 + 4)) continue;
                    Put(nRoot, Pf(gardenTrees[rng.Next(gardenTrees.Length)]), "草地の木", new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y), rng.Next(360), 0.9f + (float)rng.NextDouble() * 0.3f); occupied.Add(p); meadow++;
                }
            }
            log.Add($"果樹（仮）{fruit}、庭木 {garden}、地図の端の木立 {grove}、草地の木 {meadow}（競技場のまわりで置かなかった木 {stadiumSkipped}。数は置かなかった木を含む）");
            // 増設の候補 4区画：柵（道の側は入口を空ける）
            var fence = Pf("Fence01_200_C3"); var eRoot = scene.GetRootGameObjects().First(g => g.name == SeasideProps.Root).transform;
            foreach (var lot in SeasidePlan.L.Lots)
            {
                float r = (float)lot.rotDeg * Mathf.Deg2Rad; var ax = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); var az = new Vector2(-ax.y, ax.x); var c = SeasidePlan.V(lot.center);
                float hx = (float)lot.sx / 2 - 0.3f, hz = (float)lot.sz / 2 - 0.3f; var acc = (SeasidePlan.V(lot.access) - c).normalized;
                var corners = new[] { c - ax * hx - az * hz, c + ax * hx - az * hz, c + ax * hx + az * hz, c - ax * hx + az * hz };
                for (int e = 0; e < 4; e++)
                {
                    var a = corners[e]; var bb = corners[(e + 1) % 4]; var mid = (a + bb) * 0.5f; bool front = Vector2.Dot((mid - c).normalized, acc) > 0.7f;
                    var d = (bb - a); float L = d.magnitude; d /= L; int n = Mathf.FloorToInt(L / 2.0f);
                    for (int i = 0; i < n; i++)
                    {
                        if (front && Mathf.Abs(i + 0.5f - n * 0.5f) < 1.0f) continue; // 入口
                        var p = a + d * (i * 2.0f + (L - n * 2.0f) * 0.5f);
                        Put(eRoot, fence, $"増設の候補 {lot.id} の柵", new Vector3(p.x, SeasidePlan.Hl(p.x, p.y), p.y), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg - 90f); fences++;
                    }
                }
            }
            log.Add($"増設の候補の柵 {fences}");
            log.Add(Props(scene, buildingGos));
            log.Add(CarsAndPeople(scene));
            log.Add(Views(scene));
            return string.Join("、", log);
        }

        // ================= 敷地の印（段2〜3の物）と、競技場の走路の線 =================
        /// <summary>2026-12-19（その3c-1）：敷地の印だけを作り直すため（北側のつなぎの穴の中の印を外した形に）。</summary>
        public static string SiteMarksPublic(Transform parent, string folder) => SiteMarks(parent, folder);
        /// <summary>玄関の通路（建物の入口から、道に出る位置へ。幅 1.3m の敷石）。2026-12-20（その3c-2）：これだけを作り直せるように分けた（形は前と同じ作り）。</summary>
        public static string EntryPaths(Transform parent, string folder)
        {
            var paving = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Paving.mat"); var pm = new SeasideGround.MB(); int paths = 0;
            foreach (var b in SeasidePlan.Buildings)
            {
                var fp = SeasidePlan.FrontPath(b); if (fp == null) continue; paths++;
                for (int i = 1; i < fp.Count; i++)
                {
                    var a = fp[i - 1]; var c = fp[i]; var d = (c - a); float L = d.magnitude; if (L < 0.05f) continue; d /= L; var n = new Vector2(-d.y, d.x); const float hw = 0.16f;
                    int segs = Mathf.CeilToInt(L / 0.5f);
                    for (int k = 0; k < segs; k++)
                    {
                        var p0 = a + d * (L * k / segs); var p1 = a + d * (L * (k + 1) / segs);
                        Vector3 Q(Vector2 q) => new Vector3(q.x, Mathf.Max(SeasideGround.TerrainY(q.x, q.y), SeasidePlan.Hl(q.x, q.y)) + 0.012f, q.y);
                        pm.Quad(paving, Q(p0 - n * hw), Q(p1 - n * hw), Q(p1 + n * hw), Q(p0 + n * hw));
                    }
                }
            }
            pm.Save(parent, "玄関の通路（敷石）", $"{folder}/EntryPaths_Mesh.asset", true);
            return $"玄関の通路 {paths}";
        }
        static string SiteMarks(Transform parent, string folder)
        {
            var gravel = SeaTownBuilder.Mat(Cls.Gravel); var curb = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Curb.mat");
            var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png"); var mb = new SeasideGround.MB(); int sized = 0, points = 0;
            Vector3 Q(Vector2 q, float lift) => new Vector3(q.x, SeasideGround.TerrainY(q.x, q.y) + lift, q.y);
            foreach (var id in SeasideLayout.MarkSites.Where(i => !(SeasideCompact.On && Dan2Place.Ready && Dan2Place.BuiltSites.Contains(i)))) // 2026-12-11 段2：建物を作った敷地の印は外す
            {
                var s = SeasidePlan.L.SiteOf(id); var c = SeasidePlan.V(s.pos);
                if (s.sized)
                {
                    float hx = (float)s.sx / 2, hz = (float)s.sz / 2;
                    for (float x = -hx; x < hx - 1e-3f; x += 0.5f) for (float z = -hz; z < hz - 1e-3f; z += 0.5f)
                        {
                            float x1 = Mathf.Min(hx, x + 0.5f), z1 = Mathf.Min(hz, z + 0.5f);
                            { var mc = c + new Vector2((x + x1) * 0.5f, (z + z1) * 0.5f); if (SeasideGround.InHole(mc.x, mc.y)) continue; } // 2026-12-19（その3c-1）：北側のつなぎの穴の中は作らない
                            mb.Quad(gravel, Q(c + new Vector2(x, z), 0.009f), Q(c + new Vector2(x, z1), 0.009f), Q(c + new Vector2(x1, z1), 0.009f), Q(c + new Vector2(x1, z), 0.009f));
                        }
                    var k = new[] { c + new Vector2(-hx, -hz), c + new Vector2(hx, -hz), c + new Vector2(hx, hz), c + new Vector2(-hx, hz) };
                    for (int e = 0; e < 4; e++) Strip(mb, curb, k[e], k[(e + 1) % 4], 0.06f, 0.014f, false);
                    sized++;
                }
                else
                {
                    const int N = 20; float R = 1.0f;
                    for (int i = 0; i < N; i++) { float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N; var p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * R; var p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * R; mb.Quad(gravel, Q(c, 0.009f), Q(p0, 0.009f), Q(p1, 0.009f), Q(c, 0.009f)); Strip(mb, curb, p0, p1, 0.06f, 0.014f, false); }
                    points++;
                }
            }
            // 競技場：400m・4レーンの走路の線（下書き。白線 10cm）と、学校・競技場の敷地の縁
            int lines = 0;
            if (!(SeasideCompact.On && Dan2Place.Ready)) foreach (var l in SeasidePlan.TrackLines()) { for (int i = 1; i < l.Count; i++) Strip(mb, paint, l[i - 1], l[i], 0.0125f, 0.008f, false); lines++; } // 段2：競技場を作ったので下書きは外す
            foreach (var id in new[] { "S01", "S03" }) { var s = SeasidePlan.L.SiteOf(id); var c = SeasidePlan.V(s.pos); float hx = (float)s.sx / 2, hz = (float)s.sz / 2; var k = new[] { c + new Vector2(-hx, -hz), c + new Vector2(hx, -hz), c + new Vector2(hx, hz), c + new Vector2(-hx, hz) }; for (int e = 0; e < 4; e++) Strip(mb, curb, k[e], k[(e + 1) % 4], 0.06f, 0.014f, false); }
            mb.Save(parent, "敷地の印（段2〜3）と、競技場の走路の線（下書き）", $"{folder}/SiteMarks_Mesh.asset", false);
            return $"敷地の印：大きさのある敷地 {sized}、位置の印 {points}、走路の線 {lines}（400m・4レーン）";
        }
        static void Strip(SeasideGround.MB mb, Material m, Vector2 a, Vector2 b, float hw, float lift, bool _)
        {
            var d = (b - a); float L = d.magnitude; if (L < 1e-4f) return; d /= L; var n = new Vector2(-d.y, d.x); int segs = Mathf.Max(1, Mathf.CeilToInt(L / 0.5f));
            // 2026-12-19（その3c-1）：北側のつなぎの穴（地形の格子の四角）にかかる線は、穴の縁で切り、穴の中は作らない（穴にかからない線は、前と同じ分け方）
            var ts = new List<float>(); for (int k = 0; k <= segs; k++) ts.Add(L * k / segs);
            // 2026-12-20（その3c-2）：穴は、北側のつなぎ・東側（正門の前と東口の前）の 3つ（SeasideGround.Holes）
            foreach (var hole in SeasideGround.Holes) { foreach (var (o, dd, v, xb) in new[] { (a.x, d.x, hole.xMin, true), (a.x, d.x, hole.xMax, true), (a.y, d.y, hole.yMin, false), (a.y, d.y, hole.yMax, false) }) if (Mathf.Abs(dd) > 1e-6f) { float t = (v - o) / dd; var q = a + d * t; bool onEdge = xb ? q.y >= hole.yMin - 1e-4f && q.y <= hole.yMax + 1e-4f : q.x >= hole.xMin - 1e-4f && q.x <= hole.xMax + 1e-4f; if (onEdge && t > 1e-4f && t < L - 1e-4f) ts.Add(t); } ts.Sort(); }
            for (int k = 0; k + 1 < ts.Count; k++)
            {
                var p0 = a + d * ts[k]; var p1 = a + d * ts[k + 1]; if (ts[k + 1] - ts[k] < 1e-5f) continue;
                { var pm = (p0 + p1) * 0.5f; if (SeasideGround.InHole(pm.x, pm.y)) continue; }
                Vector3 Q(Vector2 q) => new Vector3(q.x, SeasideGround.TerrainY(q.x, q.y) + lift, q.y);
                mb.Quad(m, Q(p0 - n * hw), Q(p1 - n * hw), Q(p1 + n * hw), Q(p0 + n * hw), Vector3.up);
            }
        }

        // ================= 足元の小物（S1・S2） =================
        static string Props(UnityEngine.SceneManagement.Scene scene, List<GameObject> buildings)
        {
            var air = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("空気感")); if (air == null) return "空気感がない";
            var sw = air.GetComponent<AirSwitcher>();
            var placed = new List<(Vector2 c, Vector2 ax, Vector2 half)>(); var list = new List<(string prefab, Vector3 pos, float yaw, int level)>(); var rng = new System.Random(20261211); int bcount = 0;
            (string[] front, string[] back) Set(string kind) => kind switch
            {
                "店" => (new[] { "Prop_Aboard_Air", "Prop_Planter_Air", "Prop_UmbrellaStand_Air", "Prop_Boxes_Air" }, new[] { "Prop_AirCon_Air", "Prop_Boxes_Air", "TrashBin01_C3" }),
                "工場・倉庫" => (new[] { "Prop_Cone_Air", "Prop_Pallet_Air", "Prop_Drum_Air" }, new[] { "Prop_Drum_Air", "Prop_Pallet_Air", "Prop_AirCon_Air", "Prop_Cone_Air" }),
                "アパート" => (new[] { "Prop_Mailboxes_Air", "Prop_Planter_Air", "Prop_Bicycle_Air", "Pot01_C3" }, new[] { "Prop_Bicycle_Air", "Prop_AirCon_Air", "Prop_GarbageStation_Air", "TrashBin01_C3" }),
                _ => (new[] { "Prop_Planter_Air", "Pot01_C3", "Prop_Bicycle_Air", "Prop_WateringCan_Air" }, new[] { "Prop_AirCon_Air", "Prop_Laundry_Air", "Prop_Bicycle_Air", "Prop_WateringCan_Air" }),
            };
            bool Overlap(Vector2 c, Vector2 ax, Vector2 h) => placed.Any(p => AirPropsPlace.ObbOverlap(p.c, p.ax, p.half, c, ax, h, 0.03f));
            foreach (var b in SeasidePlan.Buildings)
            {
                if (b.kind == "学校") continue; bcount++;
                var fp = SeasidePlan.FrontPath(b); var (fr, bk) = Set(b.kind); int here = 0;
                var walls = new List<(Vector2 a, Vector2 bb, Vector2 n, bool front)>();
                var k = b.box.Corners(); // c+ax*hx+az*hz, c-ax*hx+az*hz, c-ax*hx-az*hz, c+ax*hx-az*hz
                for (int i = 0; i < 4; i++) { var a = k[i]; var bb = k[(i + 1) % 4]; var mid = (a + bb) * 0.5f; var n = (mid - b.box.c).normalized; walls.Add((a, bb, n, Vector2.Dot(n, b.front) > 0.7f)); }
                for (int attempt = 0; attempt < 60 && here < 6; attempt++)
                {
                    var w = walls[rng.Next(walls.Count)]; var keys = w.front ? fr : bk; string pf = keys[rng.Next(keys.Length)];
                    var he = AirPropsPlace.HalfExtents(pf); var half = new Vector2(he.x, he.z); var dir = (w.bb - w.a).normalized; float len = (w.bb - w.a).magnitude;
                    float s = 0.3f + half.x + (float)rng.NextDouble() * Mathf.Max(0.01f, len - 0.6f - half.x * 2f); var c = w.a + dir * s + w.n * (0.04f + half.y);
                    if (Vector2.Distance(c, b.door) < 0.6f) continue;                                                     // 入口の前
                    if (fp != null && fp.Count > 1 && SegDist(c, fp) < 0.16f + half.magnitude) continue;                 // 玄関の通路
                    bool ok = true; foreach (var q in new[] { c + dir * half.x + w.n * half.y, c - dir * half.x + w.n * half.y, c + w.n * (half.y + 0.3f) }) { if (SeasideGround.RF.At(q.x, q.y) < 0.15f) ok = false; var pad = SeasidePlan.E.PadAt(q.x, q.y); if (pad == null) ok = false; }
                    if (!ok) continue;                                                                                    // 道の帯・台の外（浮く・埋まる）
                    if (Overlap(c, dir, half)) continue;
                    if (SeasidePlan.Buildings.Any(o => o != b && o.box.Contains(c, Mathf.Max(half.x, half.y) + 0.05f))) continue;
                    var pad0 = SeasidePlan.E.PadAt(c.x, c.y); float y = SeasidePlan.UY(pad0.level);
                    if (SeasideCompact.On) { bool flat = true; foreach (var q in new[] { c, c + dir * half.x + w.n * half.y, c - dir * half.x + w.n * half.y, c + dir * half.x - w.n * half.y, c - dir * half.x - w.n * half.y }) if (Mathf.Abs(SeasideGround.TerrainY(q.x, q.y) - y) > 0.01f) flat = false; if (!flat) continue; } // ★段1b：坂がきつくなった台の縁では、足元が平らな所だけ
                    placed.Add((c, dir, half)); list.Add((pf, new Vector3(c.x, y, c.y), Mathf.Atan2(-w.n.x, -w.n.y) * Mathf.Rad2Deg, here < 3 ? 1 : 2)); here++;
                }
            }
            foreach (Transform t in air.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("足元の小物")) Object.DestroyImmediate(t.gameObject);
            var levels = new GameObject[2];
            for (int lv = 1; lv <= 2; lv++)
            {
                var par = new GameObject($"足元の小物 S{lv}"); par.transform.SetParent(air.transform, false); levels[lv - 1] = par;
                foreach (var p in list.Where(x => x.level <= lv)) { var pf = Pf(p.prefab); if (pf == null) continue; var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, par.transform); go.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0, p.yaw, 0)); }
            }
            sw.props = levels; sw.propLevel = 0; var st = AirStandard.Start; sw.SetAll(st[0], st[1], st[2], st[3], st[4]); EditorUtility.SetDirty(sw);
            return $"足元の小物（★この街の建物に合わせて置き直した）：建物 {bcount}、S1 {list.Count(p => p.level == 1)}、S2 {list.Count}（台の上だけ。入口・玄関の通路・道の帯を避ける）";
        }
        static float SegDist(Vector2 q, List<Vector2> l) { float best = 99; for (int i = 1; i < l.Count; i++) { var a = l[i - 1]; var ab = l[i] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-6f) continue; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); best = Mathf.Min(best, (q - (a + ab * t)).magnitude); } return best; }

        // ================= 車と人物 =================
        static string CarsAndPeople(UnityEngine.SceneManagement.Scene scene)
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; var cars = RootOf(scene, "車"); int nc = 0;
            void ParkLot(Vector2 c0, float sx, float sz, bool entryNorth, int nStalls, string[] which, float padY)
            {
                float sw = 0.625f, dep = 1.25f; float zr = entryNorth ? c0.y - sz / 2 + 0.1f + dep * 0.5f : c0.y + sz / 2 - dep - 0.1f + dep * 0.5f;
                for (int i = 0; i < which.Length; i++)
                {
                    int stall = new[] { 1, 4, 7, 2, 8 }[i] % nStalls; float x = c0.x - nStalls * sw * 0.5f + (stall + 0.5f) * sw;
                    Put(cars, Pf(which[i]), $"車（駐車場）", new Vector3(x, padY, zr), entryNorth ? 180f : 0f); nc++;
                }
            }
            var park = SeasidePlan.L.SiteOf("S11"); ParkLot(SeasidePlan.V(park.pos), (float)park.sx, (float)park.sz, false, 10, new[] { "Car01_C3_Silver", "Car01_C3_Blue", "Van01_C3" }, SeasidePlan.UY(SeasidePlan.E.PadAt(park.pos.X, park.pos.Z).level));
            var sp = SeasideLayout.SeaParkingM; ParkLot(SeasidePlan.V(sp.c * 0.25), (float)sp.sx / 4, (float)sp.sz / 4, true, 8, new[] { "Car01_C3_Red", "Car01_C3_White" }, SeasidePlan.UY(SeasidePlan.E.PadAt(sp.c.X / 4, sp.c.Z / 4).level));
            // 道ばた（左側通行の車線の、縁石の側）：西岸の輪 2、東岸の輪 1、工場の前の海岸通りにトラック、バス停にバス
            void Curb(string srcId, float frac, string pf, string label, bool forward = true)
            {
                int k = Enumerable.Range(0, S.roads.Count).First(i => SeasidePlan.Shape.source[i] == srcId && (srcId != "R1" || S.roads[i].name.Contains("西の端〜J1")));
                var poly = B.polys[k]; var r = S.roads[k]; float s = Mathf.Lerp(B.cut0[k] + 2, B.cut1[k] - 2, frac);
                var dir = poly.Dir(s) * (forward ? 1 : -1); var c = poly.At(s) + ShapePoly.Left(dir) * (r.HalfLane - 0.3f);
                Put(cars, Pf(pf), label, new Vector3(c.x, SeasidePlan.Hr(c.x, c.y), c.y), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg); nc++;
            }
            Curb("R2", 0.35f, "Car01_C3_White", "車（道ばた。西岸の輪）"); Curb("R2", 0.72f, "Car01_C3_Red", "車（道ばた。西岸の輪）", false); Curb("R3", 0.4f, "Car01_C3_Silver", "車（道ばた。東岸の輪）");
            Curb("R1", 0.85f, "Truck01_C3", "車（道ばた。工場の前の海岸通り）");
            {
                var bs = SeasidePlan.V(SeasidePlan.L.SiteOf("S10").pos); int bk = Enumerable.Range(0, S.roads.Count).Where(i => SeasidePlan.Shape.source[i] == "R2").OrderBy(i => Vector2.Distance(B.polys[i].At(SeasidePlan.Project(B.polys[i], bs)), bs)).First();
                var poly = B.polys[bk]; var r = S.roads[bk]; float s = SeasidePlan.Project(poly, bs); var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)); var dir = poly.Dir(s); if (Vector2.Dot(n, bs - c) < 0) { n = -n; dir = -dir; } // バス停の側の車線（左側通行：進む向きの左が歩道）
                if (Vector2.Dot(ShapePoly.Left(dir), n) < 0) dir = -dir;
                var p = c + n * (r.HalfLane - 0.36f) - dir * 0.8f; Put(cars, Pf("Bus01_C3"), "バス（バス停）", new Vector3(p.x, SeasidePlan.Hr(p.x, p.y), p.y), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg); nc++;
            }
            // 人物
            var people = RootOf(scene, "人物"); int np = 0; string[] who = { "Person_Man_A", "Person_Woman_A", "Person_Child_A", "Person_Elder_A", "Person_Woman_B", "Person_Man_B", "Person_Worker_A" };
            var plaza = SeasidePlan.V(SeasidePlan.L.SiteOf("S07").pos); float plY = SeasidePlan.UY(SeasidePlan.E.PadAt(plaza.x, plaza.y).level) + 0.005f;
            foreach (var (o, yaw) in new[] { (new Vector2(-1.5f, 1.2f), 120f), (new Vector2(0.8f, -1.6f), 300f), (new Vector2(2.6f, 0.6f), 90f) }) { var p = plaza + o; Put(people, Pf(who[np % who.Length]), "人物（噴水広場）", new Vector3(p.x, plY, p.y), yaw); np++; }
            SeasideBridges.Prepare(); var (fc, fd, fl, _) = SeasideBridges.FootBridge;
            foreach (var (t, yaw) in new[] { (-0.2f, 90f), (0.35f, 270f) }) { var p = fc + fd * (fl * t) + new Vector2(-fd.y, fd.x) * 0.2f; Put(people, Pf(who[np % who.Length]), "人物（人の橋の上）", new Vector3(p.x, SeasideBridges.FootDeckY(fl * t) + 0.002f, p.y), yaw); np++; }
            {
                int k = Enumerable.Range(0, S.roads.Count).First(i => S.roads[i].name.Contains("J2〜J3")); var poly = B.polys[k]; var r = S.roads[k];
                foreach (var (frac, yaw) in new[] { (0.2f, 0f), (0.26f, 180f) }) { float s = Mathf.Lerp(B.cut0[k], SeasidePlan.BridgeS0, frac); var p = poly.At(s) + ShapePoly.Left(poly.Dir(s)) * (r.HalfLane + 0.33f); var d = poly.Dir(s); Put(people, Pf(who[np % who.Length]), "人物（海岸通りの歩道）", new Vector3(p.x, SeasidePlan.Hr(p.x, p.y) + 0.002f, p.y), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + yaw); np++; }
            }
            return $"車 {nc}（駐車場 5、道ばた 4、バス 1）、人物 {np}（噴水広場 3、人の橋 2、海岸通りの歩道 2）";
        }

        // ================= 位置の切り替え（F1〜F9、N） =================
        static string Views(UnityEngine.SceneManagement.Scene scene)
        {
            var v = Object.FindFirstObjectByType<NewTownViews>(); if (v == null) return "NewTownViews がない";
            SeasideBridges.Prepare(); var (fc, fd, fl, _) = SeasideBridges.FootBridge; var (rc, rd, rl, _) = SeasideBridges.RoadBridge;
            LookView L(string name, Vector2 f, float yaw, float pitch, float dist, float fov = 30, float lift = 0.5f) => new LookView { name = name, focus = new Vector3(f.x, SeasidePlan.Hl(f.x, f.y) + lift, f.y), yaw = yaw, pitch = pitch, distance = dist, fov = fov };
            var J2 = SeasidePlan.Shape.nodes[2].p;
            Vector2 MU(float x, float z) => SeasidePlan.V(SeasideCompact.Mu(new Vec2(x, z))); // 段1b：段1の位置（マス）を、つめた位置へ
            Vector2 Prom(float xNear) { var E = SeasidePlan.E; double best = 0, bd = 1e9; for (double u = 0; u < E.CoastLength; u += 0.5) { var (q, inl) = E.CoastAt(u); var p = q + inl * ((SeasideElevation.WallTop + SeasideElevation.PromIn) * 0.5); if (Math.Abs(p.X - xNear) < bd) { bd = Math.Abs(p.X - xNear); best = u; } } var (q2, inl2) = E.CoastAt(best); return SeasidePlan.V(q2 + inl2 * ((SeasideElevation.WallTop + SeasideElevation.PromIn) * 0.5)); }
            v.views = new[]
            {
                new LookView { name = "F1 俯瞰（地図の全体）", rigOverview = true },
                new LookView { name = "F2 街角（噴水広場から、人の橋と東岸）", rigStreet = true },
                L("F3 人の橋から、東岸を見る", fc + fd * (fl * 0.3f), Mathf.Atan2(fd.x, fd.y) * Mathf.Rad2Deg, 14, 12, 34, 0.6f),
                L("F4 海岸通りの車道の橋", rc + new Vector2(-rd.y, rd.x) * 3.0f, Mathf.Atan2(-rd.x, -rd.y) * Mathf.Rad2Deg + 40, 20, 20),
                L("F5 学校と競技場の前", MU(56f, 127.5f), 270, 24, 34, 34),
                L("F6 森の入口（登山口の駐車場）", MU(88f, 158f), 5, 14, 26, 34),
                L("F7 海辺（遊歩道に沿って、南東へ）", Prom(48), 125, 12, 14, 34, 0.4f),
                L("F8 東岸の輪と畑", MU(160f, 98f), 15, 28, 40, 30),
                L("F9 信号の十字路", J2, 30, 28, 14),
                L("（N）河口", SeasideCompact.On ? SeasidePlan.V(SeasideCompact.Mouth + new Vec2(3, 9)) : new Vector2(97f, 14f), 15, 40, 40),
            };
            if (SeasideCompact.On)
            {
                // ★段1b 塊B：川岸から、橋を横から見る位置（下流の岸から、橋の横の面を斜めに）
                float Side(Vector2 d) => Mathf.Atan2(d.y, -d.x) * Mathf.Rad2Deg; // 橋の向きに直角（下流の側から）
                var extra = new[]
                {
                    L("（N）車道の橋を、川岸から横に", rc, Side(rd) + 25, 6, 13, 34, 0.3f),
                    L("（N）人の橋を、川岸から横に", fc, Side(fd) + 25, 6, 11, 34, 0.3f),
                };
                v.views = v.views.Concat(extra).ToArray();
            }
            v.targets = new Transform[v.views.Length]; v.defaultDof = Enumerable.Repeat(PersonDof.なし, v.views.Length).ToArray(); v.dof = PersonDof.なし; v.view = -1; EditorUtility.SetDirty(v); NewTownC3.NoDofAtStart(); // 2026-12-11：ボケは、なしが標準（本人の決定。再生の始めも、なし）
            return $"位置の切り替え {v.views.Length}（F1〜F9、N）";
        }
    }
}
