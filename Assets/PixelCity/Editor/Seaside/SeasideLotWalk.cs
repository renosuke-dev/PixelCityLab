using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-24（指示：Phase 2 森の入口 その2）：登山口の駐車場（S11）の、北の縁に沿う歩道。並びは、北から：斜面 → 歩道 → 車止め → 駐車の区画 → 車が通る所。
    /// - 歩道：敷石 2.0m と、南の縁石 0.15m。舗装より 0.15m 高い。奥（北の縁から、斜面が同じ高さになる所まで）は、まわりと同じ地面の材質で埋める。
    /// - 西の端：森の入口の階段の前の踊り場。段鼻の丸太 1本目の上の面まで、2.6cm だけ上がる（段なし）。親柱・袖の壁の前の面で止める。
    /// - すりつけ（縁石を下げた所）：西は、階段の正面（歩道の中に切り込む。案内の看板が西のわきにあるため）、東は、歩道の端。
    /// - 区画・車・車止め・街灯・自動販売機・ごみ箱の位置も、ここの数字から決める（SeasideRoads・SeasidePlace・Dan2Remains・Dan2Place が使う）。
    /// </summary>
    public static class SeasideLotWalk
    {
        const float U = SeasideTrail.U, Sx = SeasideTrail.StairX, EdgeZ = SeasideTrail.EdgeZ;
        public const string Name = "駐車場の歩道（登山口。縁石・踊り場・すりつけ）";
        public const float PavedM = 2.0f, KerbM = 0.15f, HighM = 0.15f, GapM = 0.2f; // 敷石の幅・縁石の幅・高さ・縁石から区画の白線の頭まで（m）
        public const float KerbZ = EdgeZ - (PavedM + KerbM) * U;                     // 縁石の南の面
        public const float StallDep = 1.25f, StallW = 0.625f; public const int Stalls = 10;
        public const float StallHead = KerbZ - GapM * U, StallFoot = StallHead - StallDep, StallC = StallHead - StallDep / 2;
        const float XW = Sx - 1.6f * U, WallE = Sx + 4.40f * U, XE = 78.66f, XR = XE + 1.8f * U; // 西の端・袖の壁の東の端・平らな所の東の端・東のすりつけの終わり（1/12）
        const float RampHalf = 0.75f * U, Flare = 0.3f * U, RampLen = 1.25f * U;     // 西のすりつけ：幅 1.5m（わきのすりつけ 0.3m）、長さ 1.25m（12%）
        const float LandHalf = 1.45f * U, WallS = 0.20f, LogS = 0.78f, LogM = 0.176f; // 踊り場の半分の幅（親柱の中まで）・壁の中まで・1本目の丸太の上の面の所と高さ（m）
        const float SoilN = 0.115f, Lip = 0.001f;

        /// <summary>歩道の面の高さ（舗装の面から m）。</summary>
        static float High(float x, float z)
        {
            float h = HighM; if (x > XE) h = HighM * Mathf.Clamp01((XR - x) / (XR - XE));
            float ax = Mathf.Abs(x - Sx), r = HighM * Mathf.Clamp01((z - KerbZ) / RampLen); if (ax <= RampHalf + 1e-5f) h = r; else if (ax < RampHalf + Flare) h = Mathf.Lerp(r, HighM, (ax - RampHalf) / Flare);
            float s = (z - EdgeZ) / U; if (s > WallS && ax <= LandHalf + 1e-4f) h = Mathf.Lerp(HighM, LogM, (s - WallS) / (LogS - WallS)); return h;
        }
        public static float Y(float x, float z) => SeasideTrail.LotY + Mathf.Max(Lip, High(x, z) * U);
        static bool In(float x, float z) => x > XW && x < XR && z > KerbZ && (z < EdgeZ || z < EdgeZ + WallS * U && x < WallE || z < EdgeZ + LogS * U && Mathf.Abs(x - Sx) < LandHalf);

        // ---- 物の位置（中心。マス）。奥の面を、敷石の奥の縁の 4cm 北にそろえる ----
        const float BackZ = EdgeZ + 0.01f;
        public static Vector3 Vending => On(78.4427f, BackZ - 0.1015f);
        /// <summary>自動販売機の向き：表（-Z の面）を、歩道の側（南）へ。前は 180°で、表が斜面を向いていた。</summary>
        public const float VendingYaw = 0f;
        public static Vector3 Bin(int i) => On(77.9427f + 0.3f * i, BackZ - 0.078f);
        public static Vector3 Lamp => On(74.7177f, BackZ - 0.078f);
        static Vector3 On(float x, float z) => new Vector3(x, Y(x, z), z);
        static float StallX(int i) => SeasidePlan.V(SeasidePlan.L.SiteOf("S11").pos).x + (i + 0.5f - Stalls * 0.5f) * StallW;
        /// <summary>車止め：車の前の車輪のすぐ前（区画の中心から北へ 0.46。前の車輪の前の端は +0.425）。</summary>
        public static Vector2 Stop(int i) => new Vector2(StallX(i), StallC + 0.46f);

        public static string Build(Transform parent, string folder)
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat"); var pav = M("M_C3_Paving"); var kerb = M("M_C3_Curb"); const float k = KerbM * U; float y0 = SeasideTrail.LotY;
            var mb = new SeasideGround.MB(); var xs = new List<float> { XW, XW + k, Sx - RampHalf - Flare, Sx - RampHalf, Sx, Sx + RampHalf, Sx + RampHalf + Flare, Sx + LandHalf, WallE, XE, XE + (XR - XE) / 3, XE + (XR - XE) * 2 / 3, XR, Sx - LandHalf }; for (float x = 72.5f; x < XE - 0.1f; x += 0.5f) xs.Add(x); xs.Sort();
            var zs = new[] { KerbZ, KerbZ + k, KerbZ + RampLen * 0.4f, KerbZ + RampLen * 0.7f, KerbZ + RampLen, EdgeZ, EdgeZ + WallS * U, EdgeZ + LogS * U }; Vector3 P(float x, float z) => new Vector3(x, Y(x, z), z);
            for (int i = 0; i + 1 < xs.Count; i++) for (int j = 0; j + 1 < zs.Length; j++)
                {
                    float a = xs[i], b = xs[i + 1], c = zs[j], d = zs[j + 1], mx = (a + b) / 2, mz = (c + d) / 2; if (b - a < 1e-4f || !In(mx, mz)) continue; bool south = j == 0, west = !south && b <= XW + k + 1e-4f; Vector2[] uv = null;
                    if (south) uv = new[] { new Vector2(a, 0), new Vector2(a, k), new Vector2(b, k), new Vector2(b, 0) }; else if (west) uv = new[] { new Vector2(c, a - XW), new Vector2(d, a - XW), new Vector2(d, b - XW), new Vector2(c, b - XW) };
                    // 高さは x・z の式なので、踊り場の上り始め（s＝0.2m）の両わきの点は、升の中の側の式で決める
                    Vector3 Q(float x, float z) => new Vector3(x, P(Mathf.Lerp(x, mx, 1e-4f), Mathf.Lerp(z, mz, 1e-4f)).y, z); mb.Quad(south || west ? kerb : pav, Q(a, c), Q(a, d), Q(b, d), Q(b, c), null, uv);
                    if (south) { float ha = Q(a, c).y, hb = Q(b, c).y; if (ha - y0 > 0.0015f || hb - y0 > 0.0015f) mb.Quad(kerb, new Vector3(a, y0 - 0.002f, c), new Vector3(a, ha, c), new Vector3(b, hb, c), new Vector3(b, y0 - 0.002f, c), Vector3.back, new[] { new Vector2(a, 0), new Vector2(a, ha - y0), new Vector2(b, hb - y0), new Vector2(b, 0) }); }
                    if (i == 0) mb.Quad(kerb, new Vector3(a, y0 - 0.002f, d), new Vector3(a, Q(a, d).y, d), new Vector3(a, Q(a, c).y, c), new Vector3(a, y0 - 0.002f, c), Vector3.left, new[] { new Vector2(d, 0), new Vector2(d, HighM * U), new Vector2(c, HighM * U), new Vector2(c, 0) });
                }
            // 奥の土：敷石と同じ高さで、斜面に当たる所まで（当たった先は、地形の下に隠れる）
            var ex = xs.Where(x => x >= WallE - 1e-4f).ToList(); int soil = 0; for (int i = 0; i + 1 < ex.Count; i++)
            {
                float a = ex[i], b = ex[i + 1]; if (b - a < 1e-4f) continue; float mx = Mathf.Floor((a + b) / 2 / SeasideTrail.Cell) * SeasideTrail.Cell + SeasideTrail.Cell / 2, mz = Mathf.Floor(EdgeZ / SeasideTrail.Cell) * SeasideTrail.Cell + SeasideTrail.Cell / 2; var (ca, cb, share) = SeaTownBuilder.TopTwo(SeasideGround.Weights(mx, mz)); int dens = SeasideTrail.Dens(share, mx, mz);
                for (int q = 0; q < (dens > 0 ? 2 : 1); q++) { float up = q * SeasideTrail.LiftDots, ya = Y(a, EdgeZ - 1e-4f) + up, yb = Y(b, EdgeZ - 1e-4f) + up; mb.Quad(q == 0 ? SeaTownBuilder.Mat(ca) : SeaTownBuilder.Mat(cb, dens), new Vector3(a, ya, EdgeZ), new Vector3(a, ya, EdgeZ + SoilN), new Vector3(b, yb, EdgeZ + SoilN), new Vector3(b, yb, EdgeZ)); } soil++;
            }
            mb.Save(parent, Name, $"{folder}/LotWalk_Mesh.asset"); return $"駐車場の歩道：敷石 {PavedM:F1}m＋縁石 {KerbM:F2}m、高さ {HighM:F2}m、長さ {(XE - XW) / U:F1}m（ほかに東のすりつけ {(XR - XE) / U:F1}m）、三角形 {mb.Tris}";
        }

        // ================= 今のシーンに当てる =================
        const string LotMesh = "駐車場（舗装と白線）", Car = "車（駐車場）", LampN = "街灯（駐車場）", VendN = "自動販売機（駐車場）", BinN = "ごみ箱（駐車場）", StopN = "車止め";
        static readonly string[] Names = { Car, SeasideTrail.MapSignName, LampN, VendN, BinN, StopN };
        static Rect Lot { get { var s = SeasidePlan.L.SiteOf("S11"); var c = SeasidePlan.V(s.pos); return new Rect(c.x - (float)s.sx / 2, c.y - (float)s.sz / 2, (float)s.sx, (float)s.sz); } }
        static Transform Town(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root).transform;
        static List<Transform> Things(UnityEngine.SceneManagement.Scene scene) { var r = Lot; return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => Names.Contains(t.name) && r.Contains(new Vector2(t.position.x, t.position.z))).ToList(); }
        [MenuItem("PixelCity/海辺の町（段2）/森の入口：駐車場の歩道と区画（12-24。今の SeasideTown に）")] static void Menu() => Debug.Log("[PixelCity] " + Apply());
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField(); SeasideTrail.Reset(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            var town = Town(scene); var th = Things(scene); foreach (var (n, want) in new[] { (Car, 3), (LampN, 1), (VendN, 1), (BinN, 2), (StopN, Stalls) }) if (th.Count(t => t.name == n) != want) throw new InvalidOperationException($"{n} が {want} でない: {th.Count(t => t.name == n)}");
            var log = new List<string> { Dan2NorthLink.Swap(town, LotMesh, t => SeasideRoads.BuildParking(t, SeasideBuilder.Folder)) }; foreach (var o in town.GetComponentsInChildren<Transform>(true).Where(t => t.name == Name).ToList()) Object.DestroyImmediate(o.gameObject);
            log.Add(Build(town.GetComponentsInChildren<Transform>(true).First(t => t.name == LotMesh).parent, SeasideBuilder.Folder)); float y = SeasideTrail.LotY; int bi = 0, si = 0;
            foreach (var t in th.OrderBy(t => t.position.x))
            {
                var p = t.position; var q = t.name == Car ? new Vector3(p.x, y, StallC) : t.name == LampN ? Lamp : t.name == VendN ? Vending : t.name == BinN ? Bin(bi++) : p; if (t.name == StopN) { var s = Stop(si++); q = new Vector3(s.x, y, s.y); }
                if (t.name == VendN) t.rotation = Quaternion.Euler(0, VendingYaw, 0); if ((q - p).sqrMagnitude < 1e-10f) continue; t.position = q; if (t.name != StopN || si == 1) log.Add($"{t.name} を南へ {(p.z - q.z) / U:F2}m・上へ {(q.y - p.y) / U:F2}m");
            }
            log.Add($"歩道の上の草 {Dan2Remains.CutGrass(scene, q => In(q.x, q.y) || q.x > WallE && q.x < XR && q.y >= EdgeZ && q.y < EdgeZ + 0.1f)}"); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return string.Join("、", log);
        }

        // ================= 点検 =================
        /// <summary>点検（実物の形を、上からの光線と頂点で測る）：物の浮き、歩道の上の車、並びの寸法、つなぎ目の段。</summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var town = Town(scene); var all = town.GetComponentsInChildren<Transform>(true); var tmp = new List<GameObject>(); var th = Things(scene); float y0 = SeasideTrail.LotY; var miss = new[] { LotMesh, Name, SeasideTrail.StairName, SeasideTrail.KitName }.Where(n => all.All(t => t.name != n)).ToList(); rows.Add(("駐車場：舗装・歩道・階段の形がない", miss.Count, string.Join("・", miss))); if (miss.Count > 0) return;
            List<Vector3> Verts(Transform t) => t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.name != "縁の線" && !f.name.Contains("光")).SelectMany(f => { var m = f.transform.localToWorldMatrix; return f.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)); }).ToList();
            try
            {
                MeshCollider Col(string n) { var o = all.First(t => t.name == n); var g = new GameObject("tmp 駐車場の点検") { hideFlags = HideFlags.HideAndDontSave }; g.transform.SetPositionAndRotation(o.position, o.rotation); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = o.GetComponent<MeshFilter>().sharedMesh; tmp.Add(g); return c; }
                var lot = Col(LotMesh); var walk = Col(Name); var stair = Col(SeasideTrail.StairName); var kit = Col(SeasideTrail.KitName); Physics.SyncTransforms();
                float Top(float x, float z, params MeshCollider[] cs) { float b = -9; foreach (var c in cs) if (c.Raycast(new Ray(new Vector3(x, 20f, z), Vector3.down), out var h, 40f)) b = Mathf.Max(b, h.point.y); return b; }
                // 1. 物の足
                int bad = 0; float mx = 0; var bl = new List<string>(); var vs = th.ToDictionary(t => t, Verts); foreach (var t in th) { float d = (vs[t].Min(v => v.y) - Top(t.position.x, t.position.z, lot, walk)) / U; mx = Mathf.Max(mx, Mathf.Abs(d)); if (Mathf.Abs(d) > 0.005f) { bad++; bl.Add($"{t.name} {d * 100:F1}cm"); } }
                var cars = th.Where(t => t.name == Car).ToList(); var stops = th.Where(t => t.name == StopN).OrderBy(t => t.position.x).ToList(); var gear = th.Where(t => t.name == LampN || t.name == VendN || t.name == BinN).ToList();
                rows.Add(("駐車場の物が、舗装・歩道の面から浮いている・埋まっている", bad, $"{th.Count}（車 {cars.Count}・車止め {stops.Count}・看板・街灯・自販機・ごみ箱）、差は {mx * 100:F1}cm まで" + string.Concat(bl.Select(q => "、" + q))));
                // 2. 車と区画
                int on = cars.Count == 3 && stops.Count == Stalls ? 0 : 1; float side = 9, nose = 9; foreach (var t in cars) { float x0 = vs[t].Min(v => v.x), x1 = vs[t].Max(v => v.x), z0 = vs[t].Min(v => v.z), z1 = vs[t].Max(v => v.z); int i = Enumerable.Range(0, Stalls).OrderBy(k => Mathf.Abs(StallX(k) - t.position.x)).First(); float e = Mathf.Min(x0 - (StallX(i) - StallW / 2), StallX(i) + StallW / 2 - x1); side = Mathf.Min(side, e / U); nose = Mathf.Min(nose, (KerbZ - z1) / U); if (e < 0 || z0 < StallFoot || z1 > StallHead) on++; }
                foreach (var t in stops) if (vs[t].Max(v => v.z) > KerbZ) on++; rows.Add(("駐車場の歩道の上に車・車止めがある、車が区画の線から出ている", on, $"車の横と区画の線 {side:F2}m から、車の前と縁石 {nose:F2}m から"));
                // 3. 並びの寸法
                int no = 0; var wd = new List<float>(); var hi = new List<float>(); foreach (float x in new[] { 72.4f, 73.3f, 75.1f, 76.9f, 78.1f }) { float z = KerbZ - 0.2f; int g = 0; while (Top(x, z, lot, walk) < y0 + 0.02f && g++ < 400) z += 0.00125f; float z1 = EdgeZ - 0.002f; wd.Add((EdgeZ - z) / U - KerbM); hi.Add((Top(x, (z + z1) / 2, walk) - y0) / U); }
                float free = gear.Min(t => vs[t].Min(v => v.z) - KerbZ - KerbM * U) / U, st0 = stops.Min(t => KerbZ - vs[t].Max(v => v.z)) / U, st1 = stops.Max(t => KerbZ - vs[t].Max(v => v.z)) / U; var pm = all.First(t => t.name == LotMesh).GetComponent<MeshFilter>(); var lotR = Lot; float south = pm.sharedMesh.vertices.Where(v => v.x > lotR.xMin - 0.1f && v.x < lotR.xMax + 0.1f && v.z > lotR.yMin - 0.1f && v.z < lotR.yMax + 0.1f).Min(v => v.z), lane = (StallFoot - 0.03f - south) / U;
                if (wd.Any(v => v < 1.5f || v > 2.006f)) no++; if (hi.Any(v => v < 0.12f || v > 0.1505f)) no++; if (free < 1.2f) no++; bool face = gear.Where(t => t.name == VendN).All(t => (t.rotation * Vector3.back).z < -0.9f); if (!face) no++; if (st0 < 0.6f || st1 > 0.9f) no++; if (lane < 6f) no++;
                rows.Add(("駐車場の歩道：敷石の幅 1.5〜2.0m・高さ 0.12〜0.15m・物のわきの歩く幅 1.2m・自販機の向き・縁石と車止め 0.6〜0.9m・車が通る幅 6m と合わない所", no, $"敷石の幅 {wd.Min():F2}〜{wd.Max():F2}m・高さ {hi.Min():F3}〜{hi.Max():F3}m・歩く幅 {free:F2}m から・自販機の表は{(face ? "歩道の側" : "歩道の側でない")}・縁石と車止め {st0:F2}〜{st1:F2}m・車が通る幅 {lane:F2}m"));
                // 4. つなぎ目：広場 → すりつけ → 踊り場 → 1本目の丸太の上の面、東のすりつけ → 歩道 → 踊り場（1cm おき）
                int step = 0; float big = 0; var sl = new List<string>(); void Run(string n, IEnumerable<Vector2> pts, params MeshCollider[] cs) { float last = -9, m = 0; foreach (var p in pts) { float h = Top(p.x, p.y, cs); if (last > -8) m = Mathf.Max(m, Mathf.Abs(h - last) / U); last = h; } big = Mathf.Max(big, m); if (m > 0.01f) { step++; sl.Add($"{n} {m * 100:F1}cm"); } }
                foreach (float d in new[] { -0.6f, 0f, 0.6f }) Run($"階段の正面 {d:F1}m", Enumerable.Range(0, 330).Select(i => new Vector2(Sx + d * U, KerbZ - 0.05f + i * 0.0025f)).Where(p => p.y < EdgeZ + 0.95f * U), lot, walk, stair, kit);
                foreach (float z in new[] { EdgeZ - 0.15f, EdgeZ - 0.3f, EdgeZ - 0.45f }) Run($"歩道に沿って（奥から {(EdgeZ - z) / U:F1}m）", Enumerable.Range(0, 3400).Select(i => new Vector2(XR + 0.1f - i * 0.0025f, z)).Where(p => p.x > Sx + 0.02f), lot, walk);
                rows.Add(("駐車場の歩道：すりつけ・踊り場・階段の 1段目のつなぎ目に、1cm より大きい段がある", step, $"いちばん大きい差 {big * 100:F1}cm（1cm おき）" + string.Concat(sl.Select(q => "、" + q))));
            }
            finally { foreach (var g in tmp) Object.DestroyImmediate(g); }
        }
    }
}
