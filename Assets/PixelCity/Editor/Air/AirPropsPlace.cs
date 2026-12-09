using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊C：建物の足元に小物を置く（C-2 の規則）。
    /// - 建物：置いてある Prefab の名前で種類を決める（住宅＝House・Modern、アパート＝Apartment、店＝Cafe・Shop・Market・Bakery・Florist・Book、工場・倉庫＝Factory・Warehouse。学校は対象外）。
    /// - 壁：建物の根のメッシュの外枠（建物の向きの箱）の4つの面。壁の外 0.15〜0.6 の地面の種類が、歩道・敷石・車道なら「表」、ほかは「横・裏」。
    /// - 扉と1階の窓：建物のメッシュの、扉・窓のマテリアルの面の位置（1階＝高さ 0.6 未満）。扉の前（壁に沿って ±0.45）には置かない。窓の前には、高さ 0.25（約1m）以下の物だけ。
    /// - すき間：壁から 0.04。歩道では、小物の外の縁から 0.3（約1.2m）は歩道のまま空ける（車道・縁石にかからない）。
    /// - ほかの物（設備・生け垣・柵・ベンチ・自動販売機・建物の壁の小物など、外枠の高さ 0.1 以上）の外枠から 0.05 離す。小物どうしも重ねない。
    /// - 表には見せる物、横と裏には設備。1棟あたり S2＝6個前後（S1＝その最初の3個前後）。種で決まり、同じ種類の建物でも並びが変わる。
    /// </summary>
    public static class AirPropsPlace
    {
        public enum BKind { House, Apartment, Shop, Factory }
        public sealed class PropDef { public string prefab; public Vector2 size; public float height; public bool front; public PropDef(string p, float w, float d, float h, bool f) { prefab = p; size = new Vector2(w, d) / 128f; height = h / 128f; front = f; } }

        // 小物（幅・奥行き・高さはドット）。front＝表に置く物
        static readonly Dictionary<string, PropDef> P = new Dictionary<string, PropDef>
        {
            { "aboard", new PropDef("Prop_Aboard_Air", 28, 16, 38, true) }, { "planter", new PropDef("Prop_Planter_Air", 40, 12, 28, true) },
            { "umbrella", new PropDef("Prop_UmbrellaStand_Air", 16, 16, 32, true) }, { "boxes", new PropDef("Prop_Boxes_Air", 32, 14, 28, true) },
            { "aircon", new PropDef("Prop_AirCon_Air", 36, 12, 28, false) }, { "wcan", new PropDef("Prop_WateringCan_Air", 32, 12, 20, true) },
            { "laundry", new PropDef("Prop_Laundry_Air", 48, 16, 40, false) }, { "garbage", new PropDef("Prop_GarbageStation_Air", 48, 20, 28, false) },
            { "mailbox", new PropDef("Prop_Mailboxes_Air", 32, 10, 28, true) }, { "pallet", new PropDef("Prop_Pallet_Air", 40, 36, 12, false) },
            { "drum", new PropDef("Prop_Drum_Air", 24, 24, 32, false) }, { "cone", new PropDef("Prop_Cone_Air", 16, 16, 24, true) },
            { "pot", new PropDef("Pot01_C3", 20, 20, 24, true) }, { "trash", new PropDef("TrashBin01_C3", 20, 20, 34, false) },
        };

        // 建物の種類ごとの、表と横・裏の候補（並びの順に引く。種でくり返し混ぜる）
        static (string[] front, string[] back) Set(BKind k) => k switch
        {
            BKind.House => (new[] { "planter", "pot", "wcan", "pot" }, new[] { "aircon", "laundry", "aircon" }),
            BKind.Apartment => (new[] { "mailbox", "planter", "pot" }, new[] { "aircon", "garbage", "aircon", "trash" }),
            BKind.Shop => (new[] { "aboard", "planter", "umbrella", "boxes" }, new[] { "aircon", "boxes", "aircon" }),
            _ => (new[] { "cone", "pallet", "drum" }, new[] { "drum", "pallet", "aircon", "cone" }),
        };

        public static BKind? KindOf(string n)
        {
            if (n.Contains("School") || n.Contains("Gym")) return null;
            if (n.Contains("Apartment")) return BKind.Apartment;
            if (n.Contains("Factory") || n.Contains("Warehouse")) return BKind.Factory;
            if (n.Contains("Cafe") || n.Contains("Shop") || n.Contains("Market") || n.Contains("Bakery") || n.Contains("Florist") || n.Contains("Book") || n.Contains("Store")) return BKind.Shop;
            if (n.Contains("House") || n.Contains("Modern")) return BKind.House;
            return null;
        }

        public struct Placed { public string kind, prefab, building; public bool front; public Vector3 pos; public float yaw; public int level; public Vector2 size; public float height; public float doorDist; }

        /// <summary>ほかの物の外枠：外枠の高さ 0.1 以上で、地面に近い物。建物の本体（根のメッシュ）、地面、この候補の物（airRoot の下）、低く広い草のまとまり（4マスより広く 0.6 より低い）は除く。</summary>
        public static List<Bounds> Obstacles(Transform airRoot)
        {
            var res = new List<Bounds>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.InstanceID))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue; var b = r.bounds;
                if (b.size.y < 0.1f || b.min.y > 0.6f) continue;
                if (airRoot != null && r.transform.IsChildOf(airRoot)) continue;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(r.gameObject)) { var src = PrefabUtility.GetCorrespondingObjectFromSource(r.gameObject); string n = src != null ? src.name : r.name; if (KindOf(n) != null || n.Contains("School") || n.Contains("Gym")) continue; }
                if (r.sharedMaterials.Any(mm => AirGroundDecor.ClassOf(mm) != AirGroundDecor.Cls.Other) && b.size.y < 0.6f) continue;
                if ((b.size.x > 4f || b.size.z > 4f) && b.size.y < 0.6f) continue;
                if (b.size.x > 30f || b.size.z > 30f) continue;
                res.Add(b);
            }
            return res;
        }

        struct Wall { public Vector2 a, b, n; public bool front; public int side; }

        /// <summary>置く物を決める。S1＝level 1、S2 だけ＝level 2（S2 は両方を出す）。</summary>
        public static List<Placed> Plan(AirGroundDecor.ClassMap m, int seed, Transform airRoot, out string note, out string check)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble();
            var res = new List<Placed>(); var cnt = new Dictionary<string, int>(); int buildings = 0;
            // 建物
            var roots = Object.FindObjectsByType<Transform>(FindObjectsSortMode.InstanceID).Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToList();
            var bl = new List<(Transform t, BKind k, string name)>();
            foreach (var t in roots)
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); string n = src != null ? src.name : t.name;
                var k = KindOf(n); if (k == null || t.GetComponent<MeshFilter>() == null) continue;
                bl.Add((t, k.Value, n));
            }
            var obstacles = Obstacles(airRoot);
            var placedBoxes = new List<(Vector2 c, Vector2 ax, Vector2 half)>();
            bool Hits(Vector2 c, Vector2 ax, Vector2 half, float pad)
            {
                var az = new Vector2(-ax.y, ax.x);
                // 小物の外枠（世界の軸の箱）
                float ex = Mathf.Abs(ax.x) * half.x + Mathf.Abs(az.x) * half.y, ez = Mathf.Abs(ax.y) * half.x + Mathf.Abs(az.y) * half.y;
                foreach (var b in obstacles) if (c.x + ex + pad > b.min.x && c.x - ex - pad < b.max.x && c.y + ez + pad > b.min.z && c.y - ez - pad < b.max.z) return true;
                foreach (var p in placedBoxes) { float d = Vector2.Distance(p.c, c); if (d < p.half.magnitude + half.magnitude * 0.9f) return true; }
                return false;
            }
            var sb = new StringBuilder(); sb.AppendLine("kind,building,side,x,z,obstacle,door,walkway,road");
            foreach (var (t, k, name) in bl)
            {
                buildings++;
                var mesh = t.GetComponent<MeshFilter>().sharedMesh; var lb = mesh.bounds;
                // 扉と1階の窓（世界の位置）
                var mats = t.GetComponent<MeshRenderer>().sharedMaterials; var doors = new List<Vector3>(); var wins = new List<Vector3>();
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    string mn = mats[s] != null ? mats[s].name : ""; bool door = mn.Contains("Door"), win = mn.Contains("Window") || mn.Contains("Glass");
                    if (!door && !win) continue;
                    var tri = mesh.GetTriangles(s); var v = mesh.vertices;
                    for (int i = 0; i < tri.Length; i += 3) { var c = t.TransformPoint((v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3f); if (c.y - t.position.y > 0.6f) continue; (door ? doors : wins).Add(c); }
                }
                // 4つの壁（建物の向きの箱）
                var walls = new List<Wall>();
                Vector3 W(float x, float z) => t.TransformPoint(new Vector3(x, 0, z));
                var corners = new[] { W(lb.min.x, lb.min.z), W(lb.max.x, lb.min.z), W(lb.max.x, lb.max.z), W(lb.min.x, lb.max.z) };
                var cen = t.TransformPoint(new Vector3(lb.center.x, 0, lb.center.z)); var c2 = new Vector2(cen.x, cen.z);
                for (int i = 0; i < 4; i++)
                {
                    var a = new Vector2(corners[i].x, corners[i].z); var b = new Vector2(corners[(i + 1) % 4].x, corners[(i + 1) % 4].z);
                    var dir = (b - a).normalized; var n = new Vector2(-dir.y, dir.x); if (Vector2.Dot(n, (a + b) * 0.5f - c2) < 0) n = -n;
                    int walk = 0, tot = 0;
                    for (float s = 0.3f; s < (b - a).magnitude - 0.3f; s += 0.25f) for (float d = 0.15f; d <= 0.6f; d += 0.15f) { var q = a + dir * s + n * d; var cc = m.At(q.x, q.y); tot++; if (cc == AirGroundDecor.Cls.Sidewalk || cc == AirGroundDecor.Cls.Paving || cc == AirGroundDecor.Cls.Road) walk++; }
                    walls.Add(new Wall { a = a, b = b, n = n, front = tot > 0 && walk * 2 >= tot, side = i });
                }
                var (fr, bk) = Set(k);
                int want = 5 + rng.Next(3); int nf = 0, nb = 0, placedHere = 0;
                for (int attempt = 0; attempt < 40 && placedHere < want; attempt++)
                {
                    bool wantFront = placedHere % 2 == 0;
                    var cand = walls.Where(w => w.front == wantFront).ToList(); if (cand.Count == 0) cand = walls;
                    var w = cand[rng.Next(cand.Count)];
                    string key = w.front ? fr[(nf + rng.Next(2)) % fr.Length] : bk[(nb + rng.Next(2)) % bk.Length];
                    var def = P[key]; var dir = (w.b - w.a).normalized; float len = (w.b - w.a).magnitude;
                    float s = 0.3f + def.size.x * 0.5f + R() * Mathf.Max(0.01f, len - 0.6f - def.size.x);
                    var c = w.a + dir * s + w.n * (0.04f + def.size.y * 0.5f);
                    var half = def.size * 0.5f;
                    // 扉の前
                    float doorDist = doors.Count == 0 ? 99f : doors.Where(d => Mathf.Abs(Vector2.Dot(new Vector2(d.x, d.z) - (w.a + dir * s), w.n)) < 0.2f).Select(d => Mathf.Abs(Vector2.Dot(new Vector2(d.x, d.z) - (w.a + dir * s), dir)) - half.x).DefaultIfEmpty(99f).Min();
                    if (doorDist < 0.45f) continue;
                    bool window = wins.Any(d => { var q = new Vector2(d.x, d.z) - (w.a + dir * s); return Mathf.Abs(Vector2.Dot(q, dir)) < half.x + 0.05f && Mathf.Abs(Vector2.Dot(q, w.n)) < 0.2f; });
                    if (window && def.height > 0.25f) continue;
                    // 地面：4隅が、車道・縁石・塗装でない（障害物の下でもない）
                    var az = w.n; var ax = dir; bool ground = true; float gy = float.MinValue;
                    foreach (var q in new[] { c + ax * half.x + az * half.y, c - ax * half.x + az * half.y, c + ax * half.x - az * half.y, c - ax * half.x - az * half.y, c })
                    {
                        var cc = m.At(q.x, q.y); if (cc == AirGroundDecor.Cls.Road || cc == AirGroundDecor.Cls.Curb || cc == AirGroundDecor.Cls.Paint || cc == AirGroundDecor.Cls.None || cc == AirGroundDecor.Cls.Other) { ground = false; break; }
                        gy = Mathf.Max(gy, m.Y(q.x, q.y));
                    }
                    if (!ground) continue;
                    // 人が通る幅：小物の外の縁から 0.3 は、車道・縁石でない
                    bool walkway = true; var outer = c + w.n * half.y;
                    for (float d = 0.05f; d <= 0.3f; d += 0.05f) foreach (float o in new[] { -half.x, 0f, half.x }) { var q = outer + w.n * d + dir * o; var cc = m.At(q.x, q.y); if (cc == AirGroundDecor.Cls.Road || cc == AirGroundDecor.Cls.Curb || cc == AirGroundDecor.Cls.Paint) walkway = false; }
                    if (!walkway) continue;
                    if (Hits(c, ax, half, 0.05f)) continue;
                    placedBoxes.Add((c, ax, half));
                    float yaw = Mathf.Atan2(-w.n.x, -w.n.y) * Mathf.Rad2Deg; // 小物の前（−z）を外へ
                    res.Add(new Placed { kind = key, prefab = def.prefab, building = name, front = w.front, pos = new Vector3(c.x, gy, c.y), yaw = yaw, level = placedHere < 3 ? 1 : 2, size = def.size, height = def.height, doorDist = doorDist });
                    sb.AppendLine($"{key},{t.name.Replace(',', ' ')},{(w.front ? "表" : "横・裏")},{c.x:F3},{c.y:F3},0,0,0,0");
                    cnt.TryGetValue(key, out int cc2); cnt[key] = cc2 + 1;
                    placedHere++; if (w.front) nf++; else nb++;
                }
            }
            note = $"建物 {buildings}、小物 {res.Count}（S1 {res.Count(p => p.level == 1)}、S2 {res.Count}）：" + string.Join("、", cnt.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"));
            check = sb.ToString();
            return res;
        }

        /// <summary>S1・S2 の親を作る（S2 は S1 の物も含む）。</summary>
        public static GameObject[] BuildLevels(Transform root, List<Placed> list)
        {
            var levels = new GameObject[2];
            for (int lv = 1; lv <= 2; lv++)
            {
                var par = new GameObject($"足元の小物 S{lv}"); par.transform.SetParent(root, false); levels[lv - 1] = par;
                foreach (var p in list.Where(x => x.level <= lv))
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p.prefab}.prefab"); if (pf == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, par.transform);
                    go.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0f, p.yaw, 0f));
                }
            }
            return levels;
        }
    }
}
