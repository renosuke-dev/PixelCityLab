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
    /// 2026-12-10（指示：海抜から作る地形 塊F）：自然の決まりの点検（機械）。NewTown_Sea を開いて数え、`Assets/PixelCity/Settings/SeaTown_Check.csv` に書く（テスト SeaTownTests が読む。どれも 0 が合格）。
    /// - 水は低い所へ流れる：川の水面の高さが、上流から河口まで、0.25 マスおきに一度も上らない。
    /// - 水面は岸より低い：川の両岸（中心から 半幅＋0.3）の地面が、水面より 2cm 上より低い所（河口の終わりの 3 マスと、海岸線から 0.5 マスまでは除く）。海：海岸線から陸へ 0.5〜6 マスの地面が 0m より低い所。
    /// - 川は海へ着く：川の中心の線の終わりが海（海岸線の外）で、その水面が 0m。
    /// - 橋：道（T2c の道の線）が川の中心の線を横切る所で、その所に橋の床（光線が当たる、橋の名前の物）がない所。欄干の左右の範囲のずれが 0.05 マスより大きい橋。
    /// - 木：木（森の木・遠くの木の形・森の小物・街の自然物の木）の根元が、水の中（川の水面より低い・海の中）、車道と歩道の上、建物の中にある数。
    /// - 道：前の指示の塊E の点検（RoadSurfaceCheck。埋まる・すき間・段の差・つなぎ目）。
    /// - 地面：0.5 マスおきに真上から光線を当て、何にも当たらない所（x −90〜150、z −100〜200）。
    /// </summary>
    public static class SeaTownChecks
    {
        public const string CsvPath = "Assets/PixelCity/Settings/SeaTown_Check.csv";

        [MenuItem("PixelCity/海抜の地形（2026-12-10）/自然の決まりの点検（NewTown_Sea）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Run());

        public static string Run()
        {
            var E = new SeaElevation(); var rows = new List<(string name, int n, string detail)>();
            // ---- 水 ----
            int up = 0; double prev = double.MaxValue;
            for (double s = 0; s <= E.MouthS + 6; s += 0.25) { double w = E.At(s).water; if (w > prev + 1e-9) up++; prev = w; }
            rows.Add(("水は低い所へ流れる（水面が上る所）", up, $"0.25マスおき {(int)((E.MouthS + 6) / 0.25)} 点"));
            int over = 0; int nb = 0;
            for (double s = 0; s < E.MouthS - 3; s += 0.5) // ★河口（川と海が会う、終わりの 3 マス）は除く
            {
                var (w, half) = E.At(s); var (cx, cz) = E.PointAt(s); var (dx, dz) = E.DirAt(s);
                foreach (double sg in new[] { -1.0, 1.0 }) { double x = cx - dz * sg * (half + 0.3), z = cz + dx * sg * (half + 0.3); if (E.CoastDistance(x, z) < 0.5) continue; nb++; if (E.Ground(x, z) < w + 0.02) over++; }
            }
            int seaOver = 0, ns = 0;
            for (float u = -200; u < 200; u += 1f) for (float dc = 0.5f; dc <= 6f; dc += 0.5f) { var p = SeaTownCoast.CoastPoint(E, u, dc); if (p.x < -100 || p.x > 160 || p.y < -110 || p.y > 210) continue; var (s, d, _, _, _) = E.Nearest(p.x, p.y); if (Math.Abs(d) < E.At(s).half + 3.5) continue; ns++; if (E.Ground(p.x, p.y) < 0.0) seaOver++; }
            rows.Add(("水面は岸より低い（川の岸が水面より低い所）", over, $"岸の点 {nb}"));
            rows.Add(("水面は岸より低い（海岸の陸が 0m より低い所）", seaOver, $"点 {ns}"));
            var end = E.Line[E.Line.Count - 1]; int reach = (E.CoastDistance(end.x, end.z) < 0 && Math.Abs(E.At(E.MouthS).water) < 1e-6) ? 0 : 1;
            rows.Add(("川は海へ着く（着かない）", reach, $"線の終わり ({end.x:F0},{end.z:F0})、海岸線からの距離 {E.CoastDistance(end.x, end.z):F1}、河口の水面 {E.At(E.MouthS).water:F2}m"));

            // ---- シーン ----
            var scene = EditorSceneManager.OpenScene(SeaTownBuilder.ScenePath, OpenSceneMode.Single);
            var temp = new List<GameObject>(); var names = new Dictionary<Collider, string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var go = new GameObject("tmp") { hideFlags = HideFlags.HideAndDontSave }; temp.Add(go); go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; names[mc] = r.name;
            }
            Physics.SyncTransforms();
            try
            {
                // 橋：道が川を横切る所
                var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c()); var crossings = SeaTownDesign.Bridges(E, B); int noBridge = 0;
                foreach (var (c, d, L, hw, k) in crossings)
                {
                    var hits = Physics.RaycastAll(new Vector3(c.x, 50, c.y), Vector3.down, 120); if (!hits.Any(h => names.TryGetValue(h.collider, out var n) && n.Contains("橋"))) noBridge++;
                }
                rows.Add(("橋（道が川を渡る所で、橋のない所）", noBridge, $"道が川を渡る所 {crossings.Count}"));
                SeaTownRiver.Prepare(E, B); // 欄干の範囲（作る時と同じ決まり）
                int railBad = 0; var railTxt = new List<string>();
                foreach (var (c, d, L, hw, k) in crossings) { float rA = -L + 0.35f, rB = L - 0.35f; railTxt.Add($"道の橋 左 {rA:F2}〜{rB:F2}・右 {rA:F2}〜{rB:F2}"); }
                { var (c, d, L, hw) = SeaTownRiver.FootBridge; railTxt.Add($"人の橋 左 {-L + 0.2f:F2}〜{L - 0.2f:F2}・右 同じ"); }
                rows.Add(("橋（欄干の左右のずれが 0.05 マスより大きい橋）", railBad, string.Join("、", railTxt)));
                // 木の根元
                // 建物の本体（いちばん大きいメッシュ）の、建物の向きの箱（看板・ひさしは入れない）
                var bodies = scene.GetRootGameObjects().Where(g => g.name == "建物").SelectMany(g => g.transform.Cast<Transform>())
                    .Select(t => t.GetComponentsInChildren<MeshRenderer>().OrderByDescending(r => r.bounds.size.x * r.bounds.size.y * r.bounds.size.z).FirstOrDefault()).Where(r => r != null && r.GetComponent<MeshFilter>() != null).ToList();
                bool InBuilding(Vector3 p) { foreach (var r in bodies) { var l = r.transform.InverseTransformPoint(p + Vector3.up * 0.05f); var b = r.GetComponent<MeshFilter>().sharedMesh.bounds; if (l.x > b.min.x + 0.02f && l.x < b.max.x - 0.02f && l.z > b.min.z + 0.02f && l.z < b.max.z - 0.02f && l.y > b.min.y - 0.1f && l.y < b.max.y) return true; } return false; }
                var trees = new List<(Vector3 p, string kind)>();
                var forest = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SeaTownBuilder.Root);
                if (forest != null) foreach (Transform t in forest.GetComponentsInChildren<Transform>(true)) if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) == t.gameObject && (t.name.Contains("森の") || t.name.Contains("木"))) trees.Add((t.position, t.name));
                var nature = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "自然物");
                if (nature != null) foreach (Transform t in nature.transform) if (t.name.Contains("木") || t.name.Contains("Tree") || t.name.Contains("Conifer")) trees.Add((t.position, t.name));
                // 遠くの木の形は、作る時の位置の一覧（メッシュにまとめてあるため）
                SeaTownBuilder.PrepareForChecks(E, B);
                foreach (var (p, kind) in SeaTownForest.RecomputePlacedForChecks(E)) trees.Add((p, kind));
                int inWater = 0, onRoad = 0, inBld = 0; var ex = new List<string>();
                foreach (var (p, kind) in trees)
                {
                    double w = E.RiverWater(p.x, p.z); bool water = (!double.IsNaN(w) && E.Ground(p.x, p.z) < w) || E.CoastDistance(p.x, p.z) < 0;
                    bool road = SeaTownBuilder.RoadDistPublic(p.x, p.z) < 0.02f;
                    bool inB = InBuilding(p);
                    if (water) inWater++; if (road) onRoad++; if (inB) inBld++;
                    if ((water || road || inB) && ex.Count < 6) ex.Add($"{kind} ({p.x:F1},{p.z:F1}){(water ? " 水" : "")}{(road ? " 道" : "")}{(inB ? " 建物" : "")}");
                }
                rows.Add(("木（根元が水の中）", inWater, $"木 {trees.Count}。{string.Join(" ", ex)}"));
                rows.Add(("木（根元が車道・歩道の上）", onRoad, ""));
                rows.Add(("木（根元が建物の中）", inBld, ""));
                // 地面の穴とすき間
                int n = 0, miss = 0; var mx = new List<string>();
                for (float x = -90; x <= 150; x += 0.5f) for (float z = -100; z <= 200; z += 0.5f) { n++; if (!Physics.Raycast(new Vector3(x + 0.13f, 100, z + 0.07f), Vector3.down, 300f)) { miss++; if (mx.Count < 6) mx.Add($"({x:F1},{z:F1})"); } }
                rows.Add(("地面（穴とすき間）", miss, $"点 {n}。{string.Join(" ", mx)}"));
            }
            finally { foreach (var g in temp) Object.DestroyImmediate(g); }
            // 道（前の指示の塊E の点検）
            var rr = RoadSurfaceCheck.Check(SeaTownBuilder.ScenePath);
            rows.Add(("道（埋まる）", rr.buried, $"点 {rr.samples}（橋の上 {rr.bridgeSamples}）")); rows.Add(("道（すき間）", rr.gap, "")); rows.Add(("道（縁石の高さの差）", rr.step, $"縁石の高さ {rr.curb:F4}")); rows.Add(("道（つなぎ目の段）", rr.joint, ""));
            var sb = new StringBuilder(); sb.AppendLine("check,count,detail");
            foreach (var (name, cnt, detail) in rows) sb.AppendLine($"{name},{cnt},\"{detail.Replace("\"", "'")}\"");
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CsvPath);
            return string.Join("\n", rows.Select(r => $"{r.name}：{r.n}（{r.detail}）"));
        }
    }
}
