using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 空気感と地面 塊B：地面の足し物（車道のふた・排水のふた・補修の跡・ひび、歩道のしみ・欠け、すき間の草、落ち葉、芝生の花と土）。
    /// - 地面の種類と高さ：地面のメッシュ（車道・歩道・縁石・敷石・芝・道の塗装）に一時的な当たり判定を付け、0.25マスおきに真上から調べる（ClassMap）。
    ///   高さは当たった所の高さ（平らな街では 0 付近。高低差の街でも、そのまま地面の高さが返る＝「位置を入れると地面の高さが返る関数」）。
    /// - 置き方：規則と種（seed）。道の線（街の形の定義）から、ふた（道の途中と交差点の近く、中心から少しずらす）と排水のふた（縁石沿い、一定の間隔）。
    ///   ほかは、その種類の地面の上に、決まった密度で。道の種類（大通り・細い道）と場所（交差点の近く・外周）で密度を変える。
    /// - 横断歩道と停止線（道の塗装）の上と、そのまわり 0.3マスには置かない。ふたは近くに固めない（3マス以上離す）。足し物どうしは重ねない。
    /// - 量：G3 の全部の物に 0〜1 の順位を付け、G1＝0.33 未満、G2＝0.6 未満、G3＝全部。
    /// - 作り：地面に寝かせた板（★Decal ではなく板。数が多くても、まとめたメッシュで描く数が少ない）。すき間の草は、動かない十字の小さな板（風で揺らさない）。
    /// </summary>
    public static class AirGroundDecor
    {
        public enum Cls : byte { None = 0, Road = 1, Sidewalk = 2, Curb = 3, Paving = 4, Lawn = 5, Paint = 6, Other = 7 }
        public const float Step = 0.25f;
        const float Dot = 1f / 128f;

        public sealed class ClassMap
        {
            public float x0, z0; public int nx, nz; public Cls[] c; public float[] y; public bool[] blocked;
            public int I(float x, float z) { int i = Mathf.FloorToInt((x - x0) / Step), j = Mathf.FloorToInt((z - z0) / Step); return i < 0 || j < 0 || i >= nx || j >= nz ? -1 : j * nx + i; }
            public Cls At(float x, float z) { int i = I(x, z); return i < 0 ? Cls.None : (blocked[i] ? Cls.Other : c[i]); }
            public float Y(float x, float z) { int i = I(x, z); return i < 0 ? 0f : y[i]; }
            public bool Near(float x, float z, float r, Cls k) { for (float dx = -r; dx <= r + 1e-4f; dx += Step) for (float dz = -r; dz <= r + 1e-4f; dz += Step) if (dx * dx + dz * dz <= r * r + 1e-4f && At(x + dx, z + dz) == k) return true; return false; }
        }

        public static Cls ClassOf(Material m)
        {
            if (m == null) return Cls.Other; string n = m.name;
            if (n.Contains("Crossing") || n.Contains("RoadPaint") || n.Contains("StopLine") || n.Contains("RoadLine")) return Cls.Paint; // 縁の線（M_Line_*）は塗装ではない
            if (n.Contains("Road")) return Cls.Road;
            if (n.Contains("Sidewalk")) return Cls.Sidewalk;
            if (n.Contains("Curb")) return Cls.Curb;
            if (n.Contains("Paving") || n.Contains("StoneBlock")) return Cls.Paving;
            if (n.Contains("Grass") || n.Contains("Lawn")) return Cls.Lawn;
            return Cls.Other;
        }

        /// <summary>地面の種類と高さを、0.25マスおきに調べる。障害物（建物など、地面から 0.25 以上の高さの物）の外枠の下は blocked。</summary>
        public static ClassMap Classify(Rect area, out string note)
        {
            var temp = new List<GameObject>(); var map = new Dictionary<Collider, (Mesh mesh, Material[] mats)>(); var obst = new HashSet<Collider>();
            int ground = 0, obstacles = 0;
            var m = new ClassMap { x0 = area.xMin, z0 = area.yMin, nx = Mathf.CeilToInt(area.width / Step), nz = Mathf.CeilToInt(area.height / Step) };
            m.c = new Cls[m.nx * m.nz]; m.y = new float[m.nx * m.nz]; m.blocked = new bool[m.nx * m.nz];
            try
            {
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r.gameObject.name == "縁の線" || r.gameObject.name.StartsWith("地面の足し物") || (r.transform.parent != null && r.transform.parent.name.StartsWith("地面の足し物"))) continue;
                    var mats = r.sharedMaterials; var b = r.bounds;
                    bool isGround = mats.Any(x => { var k = ClassOf(x); return k != Cls.Other; }) && b.size.y < 0.6f;
                    bool isObstacle = !isGround && b.size.y > 0.25f && b.min.y < 0.15f; // 地面まで届く物だけ（樹木の葉の芯のように浮いた物は除く）
                    if (!isGround && !isObstacle) continue;
                    var go = new GameObject("tmp_classify") { hideFlags = HideFlags.HideAndDontSave };
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(go);
                    if (isGround) { map[mc] = (mf.sharedMesh, mats); ground++; } else { obst.Add(mc); obstacles++; }
                }
                Physics.SyncTransforms();
                var hits = new RaycastHit[16];
                for (int j = 0; j < m.nz; j++)
                    for (int i = 0; i < m.nx; i++)
                    {
                        float x = m.x0 + (i + 0.5f) * Step, z = m.z0 + (j + 0.5f) * Step; int k = j * m.nx + i;
                        int n = Physics.RaycastNonAlloc(new Vector3(x, 40f, z), Vector3.down, hits, 80f);
                        System.Array.Sort(hits, 0, n, Comparer<RaycastHit>.Create((a, bb) => a.distance.CompareTo(bb.distance)));
                        m.c[k] = Cls.None;
                        // 障害物（建物・柵・塀・生け垣など）の形が、地面より上にあれば blocked。地面の種類と高さは、いちばん上の地面
                        for (int h = 0; h < n; h++)
                        {
                            var col = hits[h].collider;
                            if (obst.Contains(col)) { m.blocked[k] = true; continue; }
                            if (!map.TryGetValue(col, out var e)) continue;
                            m.y[k] = hits[h].point.y;
                            int sub = SubmeshOf(e.mesh, hits[h].triangleIndex);
                            m.c[k] = sub >= 0 && sub < e.mats.Length ? ClassOf(e.mats[sub]) : Cls.Other;
                            break;
                        }
                    }
            }
            finally { foreach (var g in temp) Object.DestroyImmediate(g); }
            var counts = Enum.GetValues(typeof(Cls)).Cast<Cls>().Select(k => $"{k} {m.c.Count(v => v == k)}");
            note = $"地面のメッシュ {ground}、障害物 {obstacles}、{m.nx}×{m.nz} 点（{string.Join("、", counts)}、障害物の下 {m.blocked.Count(v => v)}）";
            return m;
        }

        static readonly Dictionary<Mesh, int[]> _subStarts = new Dictionary<Mesh, int[]>();
        static int SubmeshOf(Mesh mesh, int tri)
        {
            if (!_subStarts.TryGetValue(mesh, out var starts))
            {
                starts = new int[mesh.subMeshCount + 1]; int acc = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) { starts[s] = acc; acc += (int)mesh.GetIndexCount(s) / 3; }
                starts[mesh.subMeshCount] = acc; _subStarts[mesh] = starts;
            }
            for (int s = 0; s + 1 < starts.Length; s++) if (tri >= starts[s] && tri < starts[s + 1]) return s;
            return -1;
        }

        // ---------------- 置く物 ----------------
        public sealed class Kind { public string name, tex; public int w, h; public bool upright; public float lift; }
        public static readonly Kind[] Kinds =
        {
            new Kind { name = "manhole", tex = "ground_manhole_air", w = 24, h = 24, lift = 0.004f },
            new Kind { name = "grate", tex = "ground_grate_air", w = 32, h = 12, lift = 0.004f },
            new Kind { name = "patch", tex = "ground_patch_air", w = 64, h = 40, lift = 0.003f },
            new Kind { name = "crack", tex = "ground_crack_air", w = 80, h = 40, lift = 0.0035f },
            new Kind { name = "stain", tex = "ground_stain_air", w = 56, h = 40, lift = 0.003f },
            new Kind { name = "chip", tex = "ground_chip_air", w = 40, h = 40, lift = 0.0035f },
            new Kind { name = "leaves", tex = "ground_leaves_air", w = 64, h = 48, lift = 0.005f },
            new Kind { name = "leafpile", tex = "ground_leafpile_air", w = 48, h = 36, lift = 0.006f },
            new Kind { name = "flowers", tex = "ground_flowers_air", w = 48, h = 40, lift = 0.004f },
            new Kind { name = "dirt", tex = "ground_dirt_air", w = 64, h = 44, lift = 0.003f },
            new Kind { name = "weed", tex = "ground_weed_air", w = 40, h = 24, upright = true },
            new Kind { name = "weed2", tex = "ground_weed2_air", w = 32, h = 20, upright = true },
        };

        public struct Item { public int kind; public Vector2 p; public float angle, rank, y; }

        /// <summary>置く物を決める（G3 の全部。rank で G1・G2 を選ぶ）。</summary>
        public static List<Item> Place(ClassMap m, int seed, List<(Vector2[] pts, float halfLane, bool main)> roads, List<Vector2> poles, List<Vector2> trees, out string note)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); float lastY = 0f;
            var items = new List<Item>(); var occupied = new List<(Vector2 p, float r)>();
            int K(string n) => Array.FindIndex(Kinds, k => k.name == n);
            float Radius(int kind) { var k = Kinds[kind]; return Mathf.Max(k.w, k.upright ? k.w * 0.5f : k.h) * Dot * 0.5f; }
            // 置けるか：中心と4隅が許す地面の上、塗装から 0.3 以上離れる、ほかの物と重ならない
            bool Ok(int kind, Vector2 p, float ang, Cls[] allowed)
            {
                var k = Kinds[kind]; float hw = k.w * Dot * 0.5f, hh = (k.upright ? k.w * 0.5f : k.h) * Dot * 0.5f;
                var ax = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); var az = new Vector2(-ax.y, ax.x);
                float gmin = float.MaxValue, gmax = float.MinValue;
                foreach (var q in new[] { p, p + ax * hw + az * hh, p - ax * hw + az * hh, p + ax * hw - az * hh, p - ax * hw - az * hh })
                { var c = m.At(q.x, q.y); if (Array.IndexOf(allowed, c) < 0) return false; float gy = m.Y(q.x, q.y); gmin = Mathf.Min(gmin, gy); gmax = Mathf.Max(gmax, gy); }
                if (!k.upright && gmax - gmin > 0.006f) return false; // 段（縁石など）をまたがない
                lastY = k.upright ? gmin : gmax;
                if (m.Near(p.x, p.y, Mathf.Max(hw, hh) + 0.3f, Cls.Paint)) return false;
                float r = Radius(kind); foreach (var o in occupied) if ((o.p - p).sqrMagnitude < (o.r + r) * (o.r + r)) return false;
                return true;
            }
            void Add(int kind, Vector2 p, float ang)
            {
                items.Add(new Item { kind = kind, p = p, angle = ang, rank = R(), y = lastY }); occupied.Add((p, Radius(kind)));
            }
            float Ang90() => rng.Next(4) * 90f * Mathf.Deg2Rad;
            var cnt = new Dictionary<string, int>();
            void Count(string n) { cnt.TryGetValue(n, out int c); cnt[n] = c + 1; }
            // ① ふた（マンホール）：道の線に沿って、大通り 10マス・細い道 14マスおき（端から 2マス）、中心から 0.3 ずらす。交差点の近く（道の端から 3マス以内）にも1つ
            var manholes = new List<Vector2>();
            foreach (var (pts, half, main) in roads)
            {
                float gap = main ? 8f : 10f; var poly = new ShapePoly(pts.ToList());
                var sts = new List<float>(); for (float s = 2f + R() * 3f; s < poly.Length - 2f; s += gap * (0.8f + 0.4f * R())) sts.Add(s);
                if (poly.Length > 6f) sts.Add(poly.Length - 3f);
                foreach (float s in sts)
                {
                    var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)); var p = c + n * ((R() < 0.5f ? -1f : 1f) * 0.3f);
                    if (manholes.Any(q => (q - p).sqrMagnitude < 9f)) continue;
                    int k = K("manhole"); if (!Ok(k, p, 0f, new[] { Cls.Road })) continue;
                    Add(k, p, Ang90()); manholes.Add(p); Count("manhole");
                }
            }
            // ② 排水のふた：縁石沿い（車道の端から 0.12 内側）、大通り 6マス・細い道 8マスおき。道の向きにそろえる
            foreach (var (pts, half, main) in roads)
            {
                var poly = new ShapePoly(pts.ToList()); float gap = main ? 4f : 5f;
                foreach (float side in new[] { -1f, 1f })
                    for (float s = 1.5f + R() * 2f; s < poly.Length - 1.5f; s += gap)
                    {
                        var d = poly.Dir(s); var p = poly.At(s) + ShapePoly.Left(d) * side * (half - 0.12f);
                        int k = K("grate"); float a = Mathf.Atan2(d.y, d.x);
                        if (!Ok(k, p, a, new[] { Cls.Road })) continue;
                        Add(k, p, a); Count("grate");
                    }
            }
            // ③ 面に散らす物：1マス四方ごとの確率（場所の種類で変える。外周＝街の範囲の外側 8マスは半分）
            // 街の範囲：建物など（障害物の下）の外枠＋4マス。その外（外周の野原）は密度を下げる
            float bx0 = float.MaxValue, bz0 = float.MaxValue, bx1 = float.MinValue, bz1 = float.MinValue;
            for (int jj = 0; jj < m.nz; jj++) for (int ii = 0; ii < m.nx; ii++) if (m.blocked[jj * m.nx + ii]) { float xx = m.x0 + ii * Step, zz = m.z0 + jj * Step; bx0 = Mathf.Min(bx0, xx); bz0 = Mathf.Min(bz0, zz); bx1 = Mathf.Max(bx1, xx); bz1 = Mathf.Max(bz1, zz); }
            Rect town = bx0 < bx1 ? Rect.MinMaxRect(bx0 - 4f, bz0 - 4f, bx1 + 4f, bz1 + 4f) : new Rect(m.x0, m.z0, m.nx * Step, m.nz * Step);
            void Scatter(string kind, Cls[] on, float perUnit)
            {
                int k = K(kind);
                for (float x = m.x0; x < m.x0 + m.nx * Step; x += 1f)
                    for (float z = m.z0; z < m.z0 + m.nz * Step; z += 1f)
                    {
                        var p = new Vector2(x + R(), z + R()); float a = Ang90(); float prob = perUnit * (town.Contains(p) ? 1f : (Array.IndexOf(on, Cls.Lawn) >= 0 ? 0.1f : 0.5f));
                        if (R() >= prob) continue;
                        if (!Ok(k, p, a, on)) continue;
                        Add(k, p, a); Count(kind);
                    }
            }
            Scatter("patch", new[] { Cls.Road }, 0.10f);
            Scatter("crack", new[] { Cls.Road }, 0.12f);
            Scatter("stain", new[] { Cls.Sidewalk, Cls.Paving }, 0.6f);
            Scatter("chip", new[] { Cls.Sidewalk, Cls.Paving }, 0.35f);
            Scatter("flowers", new[] { Cls.Lawn }, 0.08f);
            Scatter("dirt", new[] { Cls.Lawn }, 0.025f);
            // ④ 落ち葉：樹木の根元のまわり（半径 1.4）、歩道・敷石・芝の上に 2〜4枚と、根元に小さな山
            foreach (var t in trees)
            {
                int n = 2 + rng.Next(3);
                for (int i = 0; i < n * 3 && n > 0; i++)
                {
                    float r = 0.3f + R() * 1.1f, th = R() * Mathf.PI * 2f; var p = t + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * r; float a = Ang90();
                    if (!Ok(K("leaves"), p, a, new[] { Cls.Sidewalk, Cls.Paving, Cls.Lawn })) continue;
                    Add(K("leaves"), p, a); Count("leaves"); n--;
                }
                if (R() < 0.5f) { var p = t + new Vector2(R() - 0.5f, R() - 0.5f) * 0.6f; float a = Ang90(); if (Ok(K("leafpile"), p, a, new[] { Cls.Sidewalk, Cls.Paving, Cls.Lawn })) { Add(K("leafpile"), p, a); Count("leafpile"); } }
            }
            // ⑤ すき間の草：縁石と歩道の境、建物の際（障害物の下と隣り合う歩道・敷石）、柱（街灯・標識・柵）の根元
            var walk = new[] { Cls.Sidewalk, Cls.Paving };
            for (int j = 1; j + 1 < m.nz; j++)
                for (int i = 1; i + 1 < m.nx; i++)
                {
                    int idx = j * m.nx + i; var c = m.blocked[idx] ? Cls.Other : m.c[idx]; if (c != Cls.Sidewalk && c != Cls.Paving) continue;
                    bool curb = false, wall = false;
                    for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                    { int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= m.nx || jj >= m.nz) continue; int k2 = jj * m.nx + ii; if (Mathf.Abs(di) <= 1 && Mathf.Abs(dj) <= 1 && m.blocked[k2]) wall = true; else if (!m.blocked[k2] && (m.c[k2] == Cls.Curb || m.c[k2] == Cls.Road)) curb = true; }
                    float prob = wall ? 0.12f : curb ? 0.06f : 0f; if (prob <= 0f || R() >= prob) continue;
                    var p = new Vector2(m.x0 + (i + 0.5f) * Step, m.z0 + (j + 0.5f) * Step); int kk = R() < 0.65f ? K("weed") : K("weed2"); float a = R() * Mathf.PI;
                    if (!Ok(kk, p, a, walk)) continue;
                    Add(kk, p, a); Count(wall ? "weed（建物の際）" : "weed（縁石沿い）");
                }
            foreach (var pole in poles)
            {
                if (R() > 0.55f) continue;
                for (int t = 0; t < 4; t++)
                {
                    float th = R() * Mathf.PI * 2f; var p = pole + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * (0.12f + R() * 0.1f); int kk = R() < 0.65f ? K("weed") : K("weed2"); float a = R() * Mathf.PI;
                    if (!Ok(kk, p, a, new[] { Cls.Sidewalk, Cls.Paving, Cls.Lawn })) continue;
                    Add(kk, p, a); Count("weed（柱の根元）"); break;
                }
            }
            note = string.Join("、", cnt.Select(kv => $"{kv.Key} {kv.Value}")) + $"、計 {items.Count}";
            return items;
        }

        static Material Mat(Kind k)
        {
            var m = PixelAssetUtil.EnsureCutoutMaterial($"M_Air_{k.tex}", $"Air/{k.tex}.png", 0.1f);
            return m;
        }

        /// <summary>G1〜G3 の親（それぞれ、16マス四方のまとまりごとに1つのメッシュ）を作る。</summary>
        public static (GameObject[] levels, string note) BuildMeshes(Transform root, List<Item> items, string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, Path.GetFileName(folder));
            // 前に作ったまとまりのメッシュを消す（まとまりの数が変わっても、使われないメッシュが残らないように）
            foreach (var g in AssetDatabase.FindAssets("AirGround_G t:Mesh", new[] { folder })) AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(g));
            var mats = Kinds.Select(Mat).ToArray();
            float[] cut = { 0.33f, 0.6f, 1.01f }; var levels = new GameObject[3]; int meshes = 0;
            for (int lv = 0; lv < 3; lv++)
            {
                var par = new GameObject($"地面の足し物 G{lv + 1}"); par.transform.SetParent(root, false); levels[lv] = par;
                var sel = items.Where(it => it.rank < cut[lv]).GroupBy(it => (Mathf.FloorToInt(it.p.x / 16f), Mathf.FloorToInt(it.p.y / 16f)));
                foreach (var g in sel)
                {
                    var b = new PixelMeshBuilder(Kinds.Length);
                    foreach (var it in g)
                    {
                        var k = Kinds[it.kind]; float hw = k.w * Dot * 0.5f;
                        var ax = new Vector3(Mathf.Cos(it.angle), 0f, Mathf.Sin(it.angle));
                        if (!k.upright)
                        {
                            float hh = k.h * Dot * 0.5f; var az = new Vector3(-ax.z, 0f, ax.x); var c = new Vector3(it.p.x, it.y + k.lift, it.p.y);
                            b.AddQuad(it.kind, c - ax * hw - az * hh, c - ax * hw + az * hh, c + ax * hw + az * hh, c + ax * hw - az * hh, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Vector3.up);
                        }
                        else
                        {
                            float h = k.h * Dot; var c = new Vector3(it.p.x, it.y - Dot, it.p.y);
                            foreach (var dir in new[] { ax, new Vector3(-ax.z, 0f, ax.x) })
                                foreach (float side in new[] { 1f, -1f }) // 両面（裏からも見える）
                                {
                                    var n = Vector3.Cross(dir, Vector3.up) * side;
                                    b.AddQuad(it.kind, c - dir * hw, c - dir * hw + Vector3.up * h, c + dir * hw + Vector3.up * h, c + dir * hw, new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), n);
                                }
                        }
                    }
                    var used = b.KeepUsed(mats);
                    var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/AirGround_G{lv + 1}_{g.Key.Item1}_{g.Key.Item2}_Mesh.asset");
                    var go = new GameObject($"まとまり {g.Key.Item1},{g.Key.Item2}"); go.transform.SetParent(par.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    meshes++;
                }
            }
            return (levels, $"メッシュ {meshes}（G1 {items.Count(i => i.rank < cut[0])}、G2 {items.Count(i => i.rank < cut[1])}、G3 {items.Count}）");
        }

        /// <summary>配置の図（真上から）：地面の種類の色の上に、置いた物の種類ごとの色の点。1マス＝4画素×scale。</summary>
        public static void MapImage(ClassMap m, List<Item> items, string path, int scale = 2)
        {
            int W = m.nx * scale, H = m.nz * scale; var px = new Color32[W * H];
            Color32 C(int i) { if (m.blocked[i]) return new Color32(110, 82, 74, 255); switch (m.c[i]) { case Cls.Road: return new Color32(58, 58, 62, 255); case Cls.Sidewalk: return new Color32(176, 150, 138, 255); case Cls.Curb: return new Color32(205, 205, 200, 255); case Cls.Paving: return new Color32(150, 140, 118, 255); case Cls.Lawn: return new Color32(84, 120, 66, 255); case Cls.Paint: return new Color32(245, 245, 245, 255); case Cls.Other: return new Color32(120, 100, 90, 255); default: return new Color32(24, 24, 24, 255); } }
            for (int j = 0; j < m.nz; j++) for (int i = 0; i < m.nx; i++) { var c = C(j * m.nx + i); for (int y = 0; y < scale; y++) for (int x = 0; x < scale; x++) px[(j * scale + y) * W + i * scale + x] = c; }
            var kc = new Dictionary<string, Color32> {
                { "manhole", new Color32(0, 0, 0, 255) }, { "grate", new Color32(30, 60, 200, 255) }, { "patch", new Color32(255, 140, 0, 255) }, { "crack", new Color32(255, 0, 0, 255) },
                { "stain", new Color32(255, 220, 0, 255) }, { "chip", new Color32(170, 0, 255, 255) }, { "leaves", new Color32(255, 255, 120, 255) }, { "leafpile", new Color32(140, 70, 20, 255) },
                { "flowers", new Color32(255, 120, 200, 255) }, { "dirt", new Color32(200, 160, 110, 255) }, { "weed", new Color32(0, 255, 0, 255) }, { "weed2", new Color32(0, 255, 255, 255) } };
            foreach (var it in items)
            {
                var col = kc[Kinds[it.kind].name]; int ci = Mathf.RoundToInt((it.p.x - m.x0) / Step * scale), cj = Mathf.RoundToInt((it.p.y - m.z0) / Step * scale);
                for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) { int xx = ci + x, yy = cj + y; if (xx >= 0 && yy >= 0 && xx < W && yy < H) px[yy * W + xx] = col; }
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        }

        /// <summary>点検（テストが読む）：物ごとに、種類・位置・高さ・地面の高さ・4隅と中心の地面の種類を書き出す。</summary>
        public static string WriteCheck(ClassMap m, List<Item> items, string path)
        {
            var sb = new StringBuilder(); sb.AppendLine("kind,x,z,y,groundMax,lift,upright,rank,classes,paintNear,groundMin");
            int bad = 0;
            foreach (var it in items)
            {
                var k = Kinds[it.kind]; float hw = k.w * Dot * 0.5f, hh = (k.upright ? k.w * 0.5f : k.h) * Dot * 0.5f;
                var ax = new Vector2(Mathf.Cos(it.angle), Mathf.Sin(it.angle)); var az = new Vector2(-ax.y, ax.x);
                var pts = new[] { it.p, it.p + ax * hw + az * hh, it.p - ax * hw + az * hh, it.p + ax * hw - az * hh, it.p - ax * hw - az * hh };
                var cls = pts.Select(q => (int)m.At(q.x, q.y)); float gMax = pts.Max(q => m.Y(q.x, q.y)), gMin = pts.Min(q => m.Y(q.x, q.y));
                bool paint = m.Near(it.p.x, it.p.y, Mathf.Max(hw, hh), Cls.Paint);
                if (paint) bad++;
                sb.AppendLine($"{k.name},{it.p.x:F3},{it.p.y:F3},{it.y + k.lift:F4},{gMax:F4},{k.lift:F4},{(k.upright ? 1 : 0)},{it.rank:F3},{string.Join("|", cls)},{(paint ? 1 : 0)},{gMin:F4}");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
            return $"点検の書き出し {items.Count}（塗装の近く {bad}）";
        }
    }
}
