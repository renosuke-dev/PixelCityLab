using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊C-7）：設備（街灯と光源・光の輪、信号機、標識、バス停、カーブミラー）。これまでの決まり（TownShapeBuilder.PlaceProps）に合わせる。
    /// - 街灯：歩道のある道に、6 マス（24m）おきに左右交互（歩道の縁石の側）。交差点と橋の上は置かない。海辺の遊歩道に 8 マスおき（堤防の側）。光源と光の輪（街灯の光 LampLights）。
    /// - 信号機：信号の十字路（J2）に、入ってくる道ごとに 1基（左側通行の手前の左）。
    /// - 標識：T字路で、突き当たる側の道（海岸通りへ出る道、輪の道へ出る登山口への道）に「止まれ」（手前の左）。
    /// - バス停：噴水広場の東の生活道路（JSON の S10）の、広場の側の歩道。
    /// - ★カーブミラー：T字路の、突き当たる道の向かいの歩道に 1基（突き当たる道を向く）。今ある Prefab がないので、柱と丸い鏡の簡単な形を作った（`Prefabs/CurveMirror01_Seaside.prefab`）。
    /// </summary>
    public static class SeasideProps
    {
        public const string Root = "設備";
        public static readonly List<GameObject> Lamps = new List<GameObject>();
        static GameObject Pf(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
        static float YawFacing(Vector2 front) => Mathf.Atan2(-front.x, -front.y) * Mathf.Rad2Deg;

        static GameObject Put(Transform parent, GameObject pf, string label, Vector2 p, float yaw, float y)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0, yaw, 0)); go.name = label; return go;
        }

        // 2026-12-24（作り直しの直し）：今の町に合わせる物。
        /// <summary>街灯を立てない所（マス）。前は人の道が車道を渡る所だったので、置かれなかった。道を動かして（P17。12-19）、なくして（P15。12-20）、渡る所ではなくなったが、街灯は足していない。</summary>
        static readonly Vector2[] NoLamp = { new Vector2(32.2845f, 52.0664f), new Vector2(54.6966f, 73.8994f) };
        /// <summary>河口の浜を作ったとき（12-22。SeasideMouth.Apply）に、地面といっしょに 3.7mm 下げた、遊歩道の街灯 1本の位置と高さ（マス）。</summary>
        static readonly Vector2 MouthLamp = new Vector2(66.3181f, 4.5765f); const float MouthLampY = -0.4969297f;

        public static string Build(UnityEngine.SceneManagement.Scene scene, string folder)
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; var log = new List<string>(); Lamps.Clear();
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var lamp = Pf("StreetLamp01_C3"); float walkY = 0.002f;
            // ---- 街灯（道） ----
            int nl = 0;
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k]; int i = 0;
                if (!r.walkL && !r.walkR) continue;
                for (float s = B.cut0[k] + 1.0f; s < B.cut1[k] - 0.8f; s += 6f, i++)
                {
                    if (k == SeasidePlan.BridgeRoad && s > SeasidePlan.BridgeS0 - 0.5f && s < SeasidePlan.BridgeS1 + 0.5f) continue;
                    bool left = i % 2 == 0; if (!(left ? r.walkL : r.walkR)) left = !left;
                    var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1); var p = c + n * (r.HalfLane + 0.12f);
                    if (p.x < 0.3f || p.y < 0.3f || p.x > SeasideLayout.W - 0.3f || p.y > SeasideLayout.H - 0.3f) continue;
                    if (SeasideRoads.PathCrossings().Any(x => x.k == k && Mathf.Abs(x.s - s) < 1.0f)) continue;
                    if (SeasideCompact.On && NoLamp.Any(q => Vector2.Distance(q, p) < 0.1f)) continue;
                    Lamps.Add(Put(root.transform, lamp, $"街灯（{r.name}）", p, 0f, SeasidePlan.Hr(p.x, p.y) + walkY)); nl++;
                }
            }
            int nbl = 0;
            if (SeasideCompact.On)
            {
                // ★段1b 塊B：橋の上の街灯（車道の橋の歩道に、左右で 1本ずつ、ずらして。欄干の内側）
                SeasideBridges.Prepare(); var (bc, bd, bl, bhw) = SeasideBridges.RoadBridge; var bn = new Vector2(-bd.y, bd.x);
                foreach (float sg in new[] { -1f, 1f }) { var p = bc + bd * (sg * bl * 0.5f) + bn * (sg * (bhw - 0.16f)); Lamps.Add(Put(root.transform, lamp, "街灯（車道の橋の上）", p, 0f, SeasidePlan.Hr(p.x, p.y) + 0.004f)); nbl++; }
            }
            // ---- 街灯（海辺の遊歩道。堤防の側に 8 マスおき） ----
            int np = 0; var E = SeasidePlan.E; double total = E.CoastLength;
            for (double u = 0; u < total; u += 8)
            {
                var (q, inl) = E.CoastAt(u); var p = SeasidePlan.V(q + inl * (SeasideElevation.WallTop + 0.12));
                if (p.x < 0.5f || p.y < 0.5f || p.x > SeasideLayout.W - 0.5f || p.y > SeasideLayout.H - 0.5f) continue;
                if (SeasideGround.InRiverStrip(p.x, p.y, 0.5f)) continue;
                Lamps.Add(Put(root.transform, lamp, "海辺の遊歩道の街灯", p, YawFacing(-SeasidePlan.V(inl)), SeasidePlan.UY(SeasideElevation.PromLevel) + 0.004f)); np++;
            }
            // ---- ベンチ（海辺の遊歩道。街灯の間に、海を向けて） ----
            int nb = 0, trash = 0; var bench = Pf("Bench01_C3");
            for (double u = 4; u < total; u += 8)
            {
                var (q, inl) = E.CoastAt(u); var p = SeasidePlan.V(q + inl * (SeasideElevation.WallTop + 0.2));
                if (p.x < 0.8f || p.y < 0.8f || p.x > SeasideLayout.W - 0.8f || p.y > SeasideLayout.H - 0.8f) continue;
                if (SeasideGround.InRiverStrip(p.x, p.y, 0.8f)) continue;
                Put(root.transform, bench, "海辺の遊歩道のベンチ", p, YawFacing(-SeasidePlan.V(inl)), SeasidePlan.UY(SeasideElevation.PromLevel) + 0.004f); nb++;
                if (nb % 2 == 1) { var side = new Vector2(-(float)inl.Z, (float)inl.X); var tp = p + side * 0.45f; Put(root.transform, Pf("TrashBin01_C3"), "海辺の遊歩道のごみ箱", tp, YawFacing(-SeasidePlan.V(inl)), SeasidePlan.UY(SeasideElevation.PromLevel) + 0.004f); trash++; }
            }
            log.Add($"街灯 {nl + np + nbl}（道 {nl}、橋の上 {nbl}、海辺の遊歩道 {np}）、海辺の遊歩道のベンチ {nb}、ごみ箱 {trash}");
            // ---- 自動販売機（店の表の、入口から離れた角。2台：カフェと、平屋の大きな店） ----
            int vend = 0;
            foreach (var b in SeasidePlan.Buildings.Where(x => x.prefab == "Cafe01_C3" || x.prefab == "Shop04_C3"))
            {
                var p = b.box.c + b.front * (b.box.hz + 0.22f) + b.box.ax * (b.box.hx - 0.3f);
                Put(root.transform, Pf("Vending01_C3"), $"自動販売機（{b.label.Split('（')[0]}の前）", p, YawFacing(b.front), b.y); vend++;
            }
            log.Add($"自動販売機 {vend}");
            // ---- 信号機（J2） ----
            int sig = 0;
            for (int i = 0; i < S.nodes.Count; i++)
            {
                if (!S.nodes[i].signal) continue; float R = B.radius[i]; var c = S.nodes[i].p; int q = 0;
                for (int k = 0; k < S.roads.Count; k++)
                {
                    var r = S.roads[k]; if (r.a != i && r.b != i) continue; var poly = B.polys[k];
                    var outDir = ((r.a == i ? poly.At(B.cut0[k] + 0.5f) : poly.At(B.cut1[k] - 0.5f)) - c).normalized; var lft = new Vector2(outDir.y, -outDir.x);
                    var p = c + outDir * (R + 0.25f) + lft * (r.HalfLane + 0.2f);
                    Put(root.transform, Pf(q % 2 == 0 ? "TrafficSignal01_Green_C3" : "TrafficSignal01_Red_C3"), $"信号機（{S.nodes[i].name}・{r.name}）", p, YawFacing(-outDir) + 180f, SeasidePlan.Hr(p.x, p.y) + walkY); q++; sig++;
                }
            }
            // ---- 標識（止まれ）と、カーブミラー（T字路） ----
            var mirror = EnsureMirror(); int signs = 0, mirrors = 0;
            foreach (var kv in B.junctions)
            {
                int node = kv.Key; var J = kv.Value; if (S.nodes[node].signal) continue;
                foreach (var a in J.arms)
                {
                    if (!SeasideRoads.IsMinor(a.k, node)) continue;
                    var r = S.roads[a.k]; var outDir = a.d; var lft = new Vector2(outDir.y, -outDir.x); // 交差点から外へ向かう向きの右＝入ってくる車の左
                    float side = (a.atA ? r.Side(false) : r.Side(true));
                    var p = J.c + outDir * (a.cut + 0.6f) + lft * (r.HalfLane + Mathf.Min(0.3f, side - 0.1f));
                    Put(root.transform, Pf("RoadSignTriangle01_C3"), $"止まれ（{S.nodes[node].name}、{r.name}から入る車用）", p, YawFacing(-outDir) + 180f, SeasidePlan.Hr(p.x, p.y) + walkY); signs++;
                    // カーブミラー：突き当たる道の向かい（反対の側の道の歩道の外の縁）に、突き当たる道を向けて
                    var main = J.arms.Where(o => o != a).ToList(); var mr = S.roads[main[0].k]; float band = mr.HalfLane + Mathf.Max(mr.Side(true), mr.Side(false));
                    var mp = J.c - outDir * (band - 0.12f);
                    if (SeasideGround.RF.At(mp.x, mp.y) > 0.3f) mp = J.c - outDir * (mr.HalfLane + 0.2f);
                    Put(root.transform, mirror, $"カーブミラー（{S.nodes[node].name}）", mp, YawFacing(outDir), SeasidePlan.Hr(mp.x, mp.y) + walkY); mirrors++;
                }
            }
            // ---- バス停（S10） ----
            {
                var bs = SeasidePlan.V(SeasidePlan.L.SiteOf("S10").pos); int bk = -1; float bsS = 0, bd = 1e9f;
                for (int k = 0; k < S.roads.Count; k++) { if (SeasidePlan.Shape.source[k] != "R2") continue; float s = SeasidePlan.Project(B.polys[k], bs); float d = Vector2.Distance(B.polys[k].At(s), bs); if (d < bd) { bd = d; bk = k; bsS = s; } }
                var r = S.roads[bk]; var poly = B.polys[bk]; var c = poly.At(bsS); var n = ShapePoly.Left(poly.Dir(bsS)); if (Vector2.Dot(n, bs - c) < 0) n = -n; // 広場の側（S10 の側）
                // JSON の S10 の側（道の東）の歩道に置く
                var p = c + n * (r.HalfLane + 0.35f);
                Put(root.transform, Pf("BusStop01_C3"), $"バス停（{r.name}。噴水広場の前）", p, YawFacing(-n), SeasidePlan.Hr(p.x, p.y) + walkY);
                log.Add($"バス停 1（{r.name}、道に沿って {bsS * 4:F0}m の所）");
            }
            log.Add($"信号機 {sig}、止まれ {signs}、カーブミラー {mirrors}");
            log.Add(LampLightsFor(scene));
            if (SeasideCompact.On) foreach (var l in Lamps) if (l != null && Vector2.Distance(new Vector2(l.transform.position.x, l.transform.position.z), MouthLamp) < 0.1f) l.transform.position = new Vector3(l.transform.position.x, MouthLampY, l.transform.position.z); // 光と光の輪は、下げる前の高さのまま（今の町と同じ）
            return string.Join("、", log);
        }

        /// <summary>街灯の光（LampLights）を、この街の街灯で作り直す（光源と光の輪。標準の値）。</summary>
        public static string LampLightsFor(UnityEngine.SceneManagement.Scene scene)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "街灯の光"); if (root == null) return "街灯の光がない";
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) Object.DestroyImmediate(t.gameObject);
            var comp = root.GetComponent<LampLights>(); var lampMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
            var haloMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/LookTest/M_LampHalo_C3.mat"); var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var lights = new List<Light>(); var halos = new List<Renderer>();
            foreach (var lg in Lamps)
            {
                if (lg == null) continue;
                var head = lg.GetComponentsInChildren<MeshRenderer>().Select(r => (r, i: Array.IndexOf(r.sharedMaterials, lampMat))).FirstOrDefault(x => x.i >= 0);
                Vector3 c = head.r != null ? head.r.transform.TransformPoint(head.r.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(head.i).bounds.center) : lg.transform.position + Vector3.up * 0.95f;
                var go = new GameObject($"光源（{lg.name}）"); go.transform.SetParent(root.transform, false); go.transform.position = c - Vector3.up * 0.03f;
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = 2.2f; l.intensity = 0.55f; l.color = new Color(1f, 0.78f, 0.52f); l.shadows = LightShadows.None; lights.Add(l);
                var hg = new GameObject($"光の輪（{lg.name}）"); hg.transform.SetParent(root.transform, false); hg.transform.position = c;
                hg.AddComponent<MeshFilter>().sharedMesh = quad; var hr = hg.AddComponent<MeshRenderer>(); hr.sharedMaterial = haloMat; hr.shadowCastingMode = ShadowCastingMode.Off; hr.receiveShadows = false; halos.Add(hr);
            }
            comp.lampMaterial = lampMat; comp.lights = lights.ToArray(); comp.halos = halos.ToArray(); comp.shopLight = null;
            comp.nearRange = SeasideCompact.On ? 48f : 0f; comp.nearFade = 6f; // ★段1b 塊D：本物の光源はカメラから 48 マス（192m）までの街灯だけ（42〜48 マスで弱める）。遠い街灯は光の輪だけ（36 マスではキー F4 の遠くの交差点の光が消えた）
            EditorUtility.SetDirty(comp);
            return $"街灯の光源と光の輪 {lights.Count}";
        }

        /// <summary>★カーブミラー（柱 3m、丸い鏡 直径 0.8m、オレンジの縁）。今ある素材だけで作る。前（−Z）が鏡の面。</summary>
        public static GameObject EnsureMirror()
        {
            string path = $"{PixelAssetUtil.PrefabFolder}/CurveMirror01_Seaside.prefab";
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var pole = M("M_PaintSignalGray"); var rim = M("M_C3_Paint_D84436"); var face = M("M_PaintSilver");
            var g = new SchoolC3.MB(); const float H = 0.75f, R = 0.1f, Dot = 1f / 128f;
            g.Box(pole, new Vector3(0, H * 0.5f, 0.02f), new Vector3(4 * Dot, H, 4 * Dot));
            g.Box(pole, new Vector3(0, H - 0.02f, 0.0f), new Vector3(3 * Dot, 3 * Dot, 0.05f));
            int sr = g.S(rim, true), sf = g.S(face, true); var c = new Vector3(0, H - 0.02f, -0.03f); const int N = 16;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                Vector3 P(float r, float a, float z) => c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z);
                g.b.AddTriangle(sf, P(0, 0, -0.012f), P(R * 0.86f, a1, -0.008f), P(R * 0.86f, a0, -0.008f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector3.back);
                g.b.AddQuadFacing(sr, P(R * 0.86f, a0, -0.008f), P(R * 0.86f, a1, -0.008f), P(R, a1, -0.004f), P(R, a0, -0.004f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.back);
                g.b.AddQuadFacing(sr, P(R, a0, -0.004f), P(R, a1, -0.004f), P(R, a1, 0.006f), P(R, a0, 0.006f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector3(Mathf.Cos((a0 + a1) / 2), Mathf.Sin((a0 + a1) / 2), 0));
                g.b.AddTriangle(sr, P(0, 0, 0.006f), P(R, a0, 0.006f), P(R, a1, 0.006f), Vector2.zero, Vector2.zero, Vector2.zero, Vector3.forward);
            }
            if (!AssetDatabase.IsValidFolder(SeasideBuilder.Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, SeasideBuilder.Folder.Substring(PixelAssetUtil.ModelFolder.Length + 1));
            if (!AssetDatabase.IsValidFolder(PixelAssetUtil.ModelFolder + "/SeasideProps")) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "SeasideProps"); // 作り直しで消すフォルダ（Seaside）とは別
            var (mesh, mats) = g.Save($"{PixelAssetUtil.ModelFolder}/SeasideProps/CurveMirror01_Seaside_Mesh.asset");
            return PixelAssetUtil.SavePrefab(path, mesh, mats);
        }
    }
}
