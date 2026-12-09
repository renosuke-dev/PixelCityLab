using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Air;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊C：足元の小物を、試験用のシーンに置く（S1・S2）、置いた後の点検、今ある設備の重さの表。
    /// </summary>
    public static class AirPropsBuild
    {
        public const string CheckPath = "Assets/PixelCity/Settings/AirGround_PropsCheck.csv";
        public const int PropSeed = 20261210;

        /// <summary>今ある設備の、三角形の数・縁の線の本数・絵の大きさ（いちばん大きい絵、ドット）。</summary>
        public static (int tris, int edges, int tex) Metrics(string prefab)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            if (go == null) return (-1, -1, -1);
            int tris = 0, edges = 0, tex = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (mf.gameObject.name == "縁の線") { edges += mf.sharedMesh.triangles.Length / 6; continue; } // 縁の線は1本＝細い四角（三角形2つ）
                tris += mf.sharedMesh.triangles.Length / 3;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) { if (m == null || r.gameObject.name == "縁の線") continue; var t = m.mainTexture; if (t != null) tex = Mathf.Max(tex, Mathf.Max(t.width, t.height)); }
            return (tris, edges, tex);
        }

        public static readonly string[] Existing = { "StreetLamp01_C3", "Bench01_C3", "TrashBin01_C3", "Vending01_C3", "BusStop01_C3", "RoadSignCircle01_C3", "RoadSignTriangle01_C3", "Fence01_100_C3", "Hydrant01_C3", "PostBox01_C3", "Pot01_C3" };

        public static string MetricsTable()
        {
            var sb = new StringBuilder(); sb.AppendLine("| 設備 | 三角形 | 縁の線（本） | 絵の大きさ（いちばん大きい絵の長い辺、ドット） |"); sb.AppendLine("| --- | --- | --- | --- |");
            var rows = Existing.Select(n => (n, m: Metrics(n))).Where(x => x.m.tris >= 0).ToList();
            foreach (var (n, m) in rows) sb.AppendLine($"| {n} | {m.tris} | {m.edges} | {m.tex} |");
            int Med(IEnumerable<int> v) { var l = v.OrderBy(x => x).ToList(); return l[l.Count / 2]; }
            sb.AppendLine($"| **中央値** | {Med(rows.Select(r => r.m.tris))} | {Med(rows.Select(r => r.m.edges))} | {Med(rows.Select(r => r.m.tex))} |");
            sb.AppendLine($"| **最大** | {rows.Max(r => r.m.tris)} | {rows.Max(r => r.m.edges)} | {rows.Max(r => r.m.tex)} |");
            sb.AppendLine(); sb.AppendLine("| 新しい小物 | 三角形 | 縁の線（本） | 絵の大きさ |"); sb.AppendLine("| --- | --- | --- | --- |");
            foreach (var s in AirProps.Specs) { var m = Metrics(s.name); sb.AppendLine($"| {s.label}（{s.name}） | {m.tris} | {m.edges} | {m.tex} |"); }
            return sb.ToString();
        }

        [MenuItem("PixelCity/空気感と地面（2026-12-09）/足元の小物だけを置き直す（塊C）")]
        public static void MenuProps() => Debug.Log("[PixelCity] " + RebuildPropsOnly());

        public static string RebuildPropsOnly()
        {
            var scene = EditorSceneManager.OpenScene(AirGroundBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == AirGroundBuilder.Root);
            foreach (Transform t in root.transform.Cast<Transform>().ToList()) if (t.name.StartsWith("足元の小物")) Object.DestroyImmediate(t.gameObject);
            var r = BuildProps(root.transform, root.GetComponent<AirSwitcher>());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return r;
        }

        public static string BuildProps(Transform root, AirSwitcher sw)
        {
            // 地面の種類（小物の親を消した状態で調べる）
            var B2 = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var all = B2.polys.SelectMany(p => p.p).ToList();
            var area = Rect.MinMaxRect(all.Min(p => p.x) - 8f, all.Min(p => p.y) - 8f, all.Max(p => p.x) + 8f, all.Max(p => p.y) + 8f);
            var map = AirGroundDecor.Classify(area, out _);
            var list = AirPropsPlace.Plan(map, PropSeed, root, out string note, out _);
            var levels = AirPropsPlace.BuildLevels(root, list);
            string v = Verify(map, root, levels[1], list);
            foreach (var l in levels) l.SetActive(false);
            sw.props = levels; sw.propLevel = 0;
            return $"足元の小物：{note}／{v}";
        }

        /// <summary>置いた後の点検（S2 の全部）：小物の向きの箱が、ほかの物の形（建物の本体を除く設備・柵・生け垣など。一時的な当たり判定）や小物どうしの向きの箱と重ならない、扉の前でない、外の縁から 0.3 が車道・縁石・塗装でない。CSV に書く（テストが読む）。</summary>
        public static string Verify(AirGroundDecor.ClassMap m, Transform airRoot, GameObject s2, List<AirPropsPlace.Placed> list)
        {
            var props = s2.GetComponentsInChildren<Transform>().Where(t => t.parent == s2.transform).ToList();
            using var obstacles = new AirPropsPlace.ObstacleSet(airRoot);
            var sb = new StringBuilder(); sb.AppendLine("kind,building,side,x,z,obstacle,door,walkway,overlapProps");
            int ob = 0, dr = 0, wk = 0, ov = 0;
            for (int i = 0; i < props.Count && i < list.Count; i++)
            {
                var p = list[i]; var t = props[i];
                // 小物どうし：置いた物の向きの長方形（形から測る。縁の線・切り抜きの板を含む）が重ならない
                Vector2 C(Transform x) => new Vector2(x.position.x, x.position.z); Vector2 A(Transform x) => new Vector2(x.right.x, x.right.z).normalized;
                Vector2 Hf(int k) { var e = AirPropsPlace.HalfExtents(list[k].prefab); return new Vector2(e.x, e.z) - Vector2.one * 0.002f; }
                bool o = obstacles.Hits(C(t), A(t), Hf(i), p.pos.y, AirPropsPlace.HalfExtents(p.prefab).y, 0f, out _); // ほかの物：その形（一時的な当たり判定）と、小物の向きの箱
                bool ovp = false; for (int j = 0; j < props.Count && j < list.Count; j++) if (j != i && AirPropsPlace.ObbOverlap(C(t), A(t), Hf(i), C(props[j]), A(props[j]), Hf(j), 0f)) ovp = true;
                bool d = p.doorDist < 0.45f;
                // 外の縁から 0.3（小物の前の向き＝外）
                var fwd = t.rotation * Vector3.back; var outer = p.pos + fwd * (p.size.y * 0.5f); bool w = false;
                for (float s = 0.05f; s <= 0.3f; s += 0.05f) { var q = outer + fwd * s; var c = m.At(q.x, q.z); if (c == AirGroundDecor.Cls.Road || c == AirGroundDecor.Cls.Curb || c == AirGroundDecor.Cls.Paint) w = true; }
                if (o) ob++; if (d) dr++; if (w) wk++; if (ovp) ov++;
                sb.AppendLine($"{p.kind},{p.building},{(p.front ? "表" : "横・裏")},{p.pos.x:F3},{p.pos.z:F3},{(o ? 1 : 0)},{(d ? 1 : 0)},{(w ? 1 : 0)},{(ovp ? 1 : 0)}");
            }
            File.WriteAllText(CheckPath, sb.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CheckPath);
            return $"点検（S2 の {props.Count}）：ほかの物と重なる {ob}、扉の前 {dr}、人が通る幅にかかる {wk}、小物どうしで重なる {ov}";
        }
    }
}
