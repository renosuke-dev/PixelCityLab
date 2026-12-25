using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.LookTest;
using House = PixelCity.EditorTools.DensitySample.House;
using K = PixelCity.EditorTools.DensitySample.K;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し4 B 密度の見本 その2）：試し3（DensitySample）の縮尺・光・カメラのまま、植物を約4割にし、敷石の広場と3方向の小道、家 16棟（大きい建物 2棟、作り込んだ家 1軒を含む）で、道と建物の割合を増やした、試験用のシーン。標準ではない。
    /// - 数字と置き場所は、このファイルだけに書く。試し3 のシーン・家は変えない。ほかの家は、試し3 の家（DensitySample_H1〜H6）をそのまま使う（ログハウスだけ、屋根をつき抜ける丸太の端を直した写し）。
    /// - 座標（マス）：x が画面の右上、z が画面の左上の向き。乱数の種は固定。
    /// メニュー「PixelCity > 海辺の町（Phase 4 試し4） > 密度の見本 その2 のシーンを作る」。
    /// </summary>
    public static class DensitySample2
    {
        const float D = BuildingRules.Dot, Person = ScaleSample.Person, Half = 0.315f; // 小道の幅 0.63マス＝81ドット＝人の背丈の 1.49倍
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/DensitySample2_Phase4.unity", Folder = DetailHouse.Folder, Log = "DensitySample2_H2", Big1 = "DensitySample2_StoneWarehouse", Big2 = "DensitySample2_BrickStore";
        /// <summary>広場（x0, x1, z0, z1）。2.87×2.54マス。</summary>
        static readonly Vector4 Plaza = new Vector4(-1.75f, 1.12f, -1.62f, 0.92f);
        static readonly Vector2[][] Lines =
        {
            new[] { new Vector2(1.0f, 0.10f), new Vector2(2.6f, 0.10f), new Vector2(5.0f, 0.45f), new Vector2(8.0f, 0.62f), new Vector2(13.5f, 1.3f) },   // 画面の右上へ
            new[] { new Vector2(-0.42f, 0.8f), new Vector2(-0.34f, 2.4f), new Vector2(0.12f, 4.6f), new Vector2(1.3f, 7.4f), new Vector2(3.6f, 12.8f) },   // 画面の左上へ
            new[] { new Vector2(-1.6f, -0.42f), new Vector2(-3.0f, -0.48f), new Vector2(-5.8f, -0.85f) },                                                       // 画面の左下へ
        };

        // ================= 家 =================
        /// <summary>置く家：家の作り（試し3 の番号か、名前）、家の中心、向き（0＝扉が画面の右下、90＝左下、180＝左上、270＝右上）、扉の前の敷石の奥行き、煙。</summary>
        sealed class Lot { public string id, of; public float x, z, yaw, fore; public bool smoke; public House h; }
        static readonly House Warehouse = new House { name = Big1, wall = "", roof = "", door = "BarnDoor", W = 196, Dep = 164, doorAt = 98, doorW = 48, doorHigh = 48, win = new[] { 38f, 158f }, back = new[] { 58f, 138f }, eave = 1.4f * Person, ridge = 2.7f * Person, rise = 64f };
        static readonly House Store = new House { name = Big2, wall = "Brick", roof = "RoofGreenGray", door = "WoodDoor", W = 176, Dep = 160, doorAt = 88, doorW = 24, doorHigh = 42, win = new[] { 26f, 54f, 122f, 150f }, back = new[] { 48f, 128f }, eave = 1.4f * Person, ridge = 2.7f * Person, rise = 64f };
        static readonly Lot[] Lots =
        {
            new Lot { id = "倉庫", of = Big1, x = 0.93f, z = 1.72f, yaw = 2, fore = 0.22f }, new Lot { id = "店", of = Big2, x = 1.98f, z = -1.08f, yaw = 91, fore = 0.32f },
            new Lot { id = "D", of = DetailHouse.Name, x = -1.36f, z = 1.38f, yaw = 2, fore = 0.22f }, new Lot { id = "a", of = "DensitySample_H5", x = -2.46f, z = 0.53f, yaw = -4, fore = 0.44f },
            new Lot { id = "b", of = "DensitySample_H1", x = -3.58f, z = 0.42f, yaw = 5, fore = 0.44f, smoke = true }, new Lot { id = "c", of = "DensitySample_H5", x = -2.22f, z = -1.46f, yaw = 174, fore = 0.44f },
            new Lot { id = "d", of = "DensitySample_H6", x = -1.32f, z = 2.74f, yaw = -86, fore = 0.42f }, new Lot { id = "e", of = "DensitySample_H3", x = -1.10f, z = 3.80f, yaw = -95, fore = 0.42f, smoke = true },
            new Lot { id = "f", of = Log, x = 0.90f, z = 3.36f, yaw = 78, fore = 0.44f }, new Lot { id = "g", of = "DensitySample_H1", x = 1.34f, z = 4.46f, yaw = 70, fore = 0.50f, smoke = true },
            new Lot { id = "m", of = "DensitySample_H4", x = 1.82f, z = 5.54f, yaw = 67, fore = 0.55f }, new Lot { id = "h", of = "DensitySample_H4", x = 2.80f, z = 1.13f, yaw = -3, fore = 0.44f, smoke = true },
            new Lot { id = "i", of = Log, x = 3.88f, z = 1.24f, yaw = -8, fore = 0.42f }, new Lot { id = "j", of = "DensitySample_H1", x = 4.98f, z = 1.44f, yaw = -4, fore = 0.44f, smoke = true },
            new Lot { id = "l", of = "DensitySample_H6", x = -1.22f, z = -2.26f, yaw = 176, fore = 0.44f, smoke = true }, new Lot { id = "k", of = "DensitySample_H5", x = -0.12f, z = -2.38f, yaw = 178, fore = 0.56f },
        };
        static House Spec(string of) => of == Big1 ? Warehouse : of == Big2 ? Store : DensitySample.Houses.First(h => h.name == (of == Log ? "DensitySample_H2" : of == DetailHouse.Name ? "DensitySample_H3" : of));

        /// <summary>この場面用の家：作り込んだ家、大きい建物 2棟、ログハウスの直し。（ほかは、試し3 の家をそのまま使う）</summary>
        public static string BuildHouses()
        {
            DetailHouse.Folders(); var log = new List<string>();
            log.Add(DensitySample.BuildHouse(Warehouse, (s, d) => d.mats[WallKit.Wall] = d.mats[WallKit.Stone])); // 石の壁（今の腰の石の絵）
            log.Add(DensitySample.BuildHouse(Store));
            var o = Spec(Log); var h = new House { name = Log, log = true, W = o.W, Dep = o.Dep, doorAt = o.doorAt, win = o.win, back = o.back, side = o.side };
            log.Add(DensitySample.BuildHouse(h, (s, d) =>
            {
                // 角の丸太の端のうち、屋根の下の面より上に出る所を、屋根の下の面まで下げる（試し3 では、いちばん上の段が屋根をつき抜けていた）
                var r = d.rules; var b = d.shell; float pitch = s.roofRise / (s.depth * 0.5f), ridge = s.WallTop + s.roofRise;
                d.roof = q =>
                {
                    RoofKit.Gable(s, r, q); var tmp = new PixelMeshBuilder(WallKit.Subs); LogKit.Corners(b, tmp, r.logCourse * D); var m = new Mesh();
                    try
                    {
                        tmp.WriteTo(m); var v = m.vertices; var n = m.normals; var uv = m.uv; for (int i = 0; i < v.Length; i++) v[i].y = Mathf.Min(v[i].y, ridge - pitch * Mathf.Abs(v[i].z));
                        for (int sub = 0; sub < m.subMeshCount; sub++) { var t = m.GetTriangles(sub); for (int i = 0; i < t.Length; i += 3) q.AddTriangleOrdered(sub, v[t[i]], v[t[i + 1]], v[t[i + 2]], uv[t[i]], uv[t[i + 1]], uv[t[i + 2]], n[t[i]], n[t[i + 1]], n[t[i + 2]]); }
                    }
                    finally { Object.DestroyImmediate(m); }
                };
            }));
            log.Add(DetailHouse.BuildHouse()); AssetDatabase.SaveAssets(); return string.Join("\n", log);
        }

        // ================= 小道 =================
        /// <summary>小道の真ん中の線（制御点を、なめらかにつなぐ。0.05マスごと）。</summary>
        sealed class Way
        {
            public readonly List<Vector2> p = new List<Vector2>(); public readonly List<float> s = new List<float>();
            public Way(Vector2[] c)
            {
                var q = new List<Vector2> { 2 * c[0] - c[1] }; q.AddRange(c); q.Add(2 * c[c.Length - 1] - c[c.Length - 2]); var raw = new List<Vector2>();
                for (int i = 1; i + 2 < q.Count; i++) for (int k = 0; k < 200; k++) { float t = k / 200f; Vector2 a = q[i - 1], b = q[i], d = q[i + 1], e = q[i + 2]; raw.Add(0.5f * (2 * b + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t * t * t)); }
                raw.Add(c[c.Length - 1]); float len = 0; p.Add(raw[0]); s.Add(0); for (int i = 1; i < raw.Count; i++) { len += (raw[i] - raw[i - 1]).magnitude; if (len - s[s.Count - 1] >= 0.05f) { p.Add(raw[i]); s.Add(len); } }
            }
            public float Length => s[s.Count - 1];
            public Vector2 At(float d, out Vector2 dir) { int i = Mathf.Clamp(s.BinarySearch(d) is int k && k < 0 ? ~k : k, 1, s.Count - 1); dir = (p[i] - p[i - 1]).normalized; return Vector2.Lerp(p[i - 1], p[i], Mathf.InverseLerp(s[i - 1], s[i], d)); }
            /// <summary>始めから d 進んだ所の、進む向きの左へ off の点。</summary>
            public Vector3 Side(float d, float off) { var c = At(d, out var t); return new Vector3(c.x - t.y * off, 0, c.y + t.x * off); }
            public float Yaw(float d) { At(d, out var t); return -Mathf.Atan2(t.y, t.x) * Mathf.Rad2Deg; }
            public float Dist(Vector2 q) { float b = 1e9f; for (int i = 1; i < p.Count; i++) { var ab = p[i] - p[i - 1]; b = Mathf.Min(b, (q - p[i - 1] - ab * Mathf.Clamp01(Vector2.Dot(q - p[i - 1], ab) / ab.sqrMagnitude)).sqrMagnitude); } return Mathf.Sqrt(b); }
        }
        static Way[] ways; static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
        /// <summary>小道の端からの距離（道の上は負）。</summary>
        public static float WayEdge(Vector3 p) => (ways ??= Lines.Select(l => new Way(l)).ToArray()).Min(w => w.Dist(XZ(p))) - Half;
        static float PlazaEdge(Vector3 p) { float dx = Mathf.Max(Plaza.x - p.x, p.x - Plaza.y), dz = Mathf.Max(Plaza.z - p.z, p.z - Plaza.w); return dx > 0 && dz > 0 ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz); }
        /// <summary>小道か広場の端からの距離（上は負）。</summary>
        public static float RoadEdge(Vector3 p) { ways ??= Lines.Select(l => new Way(l)).ToArray(); return Mathf.Min(WayEdge(p), PlazaEdge(p)); }

        // ================= カメラ =================
        static readonly Vector3 Focus = new Vector3(0.05f, 0.3f, 0.10f), PersonAt = new Vector3(0.12f, 0f, 0.1535f); // 見る点と、人の大きさを合わせる人は、試し3 と同じ所
        static float dist; static Quaternion Rot => Quaternion.Euler(ScaleSample.Pitch, ScaleSample.Yaw, 0);
        static Vector3 Screen(Vector3 p) { var q = Quaternion.Inverse(Rot) * (p - (Focus - Rot * Vector3.forward * dist)); float f = 360f / Mathf.Tan(ScaleSample.Fov * 0.5f * Mathf.Deg2Rad); return new Vector3(q.x / q.z * f, q.y / q.z * f, q.z); }
        static bool Seen(Vector3 p, float mx, float below) { var s = Screen(p); return s.z > 1f && Mathf.Abs(s.x) < 640f + mx && s.y > -360f - below && s.y < 372f; }

        /// <summary>草と花の板を置く割合。</summary>
        public static float CardRate = 0.32f, YardRate = 0.15f;

        [MenuItem("PixelCity/海辺の町（Phase 4 試し4）/密度の見本 その2 のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build(true));

        public static string Build(bool houses)
        {
            DetailHouse.Folders(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string log = houses ? BuildHouses() : ""; DensitySample.Made.Clear(); DensitySample.ThickLog.Clear(); ways = Lines.Select(l => new Way(l)).ToArray();
            var st = DetailHouse.Open(ScenePath); { float lo = 3f, hi = 60f; for (int i = 0; i < 40; i++) { dist = (lo + hi) * 0.5f; if (Screen(PersonAt + Vector3.up * (Person * D)).y - Screen(PersonAt).y > ScaleSample.PersonPx) lo = dist; else hi = dist; } }
            var count = new SortedDictionary<string, int>(); void Count(string k, int n = 1) => count[k] = (count.TryGetValue(k, out int c) ? c : 0) + n; var rng = new System.Random(20261226); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var top = new Dictionary<string, Transform>(); Transform Top(string n) { if (!top.TryGetValue(n, out var t)) top[n] = t = new GameObject(n).transform; return t; }
            var used = new List<(Vector3 p, float r)>(); bool Free(Vector3 p, float r) { foreach (var u in used) { float dx = u.p.x - p.x, dz = u.p.z - p.z, q = u.r + r; if (dx * dx + dz * dz <= q * q) return false; } return true; }
            GameObject Pf(string n, string group, string kind, Vector3 at, float yaw, float k, float r = 0f, GameObject made = null)
            {
                var g = made != null ? Object.Instantiate(made) : (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab")); if (g == null) throw new InvalidOperationException("Prefab がない：" + n);
                g.name = kind + " " + n; g.transform.SetParent(Top(group), false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); g.transform.localScale = Vector3.one * k; if (r > 0f) used.Add((at, r)); Count(kind); return g;
            }
            var cards = new List<(Vector3 p, K k, int v, float s, bool m)>(); void Card(Vector3 p, K k, float s) => cards.Add((p, k, rng.Next(4), s, rng.Next(2) == 0));

            // ---- 地面：芝、広場、小道、扉の前の敷石（高さを 1/4ドットずつ変えて重ねる） ----
            DetailHouse.Grass(Top("地面")); var pave = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Paving.mat"); var ps = PixelAssetUtil.UvScaleFor(pave);
            void Ground(string n, string mesh, PixelMeshBuilder b) { var g = new GameObject(n); g.transform.SetParent(Top("地面"), false); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{Folder}/{mesh}_Mesh.asset"); g.AddComponent<MeshRenderer>().sharedMaterial = pave; }
            { var b = new PixelMeshBuilder(1); b.SetUvScale(0, ps); b.AddRect(0, new Vector3(Plaza.x, 1.75f * D, Plaza.z), Vector3.right * (Plaza.y - Plaza.x), Vector3.forward * (Plaza.w - Plaza.z), new Vector2(Plaza.x, Plaza.z), Vector3.up); Ground("広場", "DS2_Plaza", b); }
            {
                var b = new PixelMeshBuilder(1); b.SetUvScale(0, ps); const float St = 0.125f; // 石の絵の1段ごとに、道の端を少し出し入れする（試し3 と同じ）
                foreach (var w in ways) for (int i = 0; (i + 1) * St < w.Length; i++) { float a = i * St, c = a + St, l = Half + Mathf.Round(R(-3f, 4f)) * D, r = Half + Mathf.Round(R(-3f, 4f)) * D; Vector3 Q(float s, float o) { var p = w.Side(s, o); p.y = 1.5f * D; return p; } b.AddQuadFacing(0, Q(a, -r), Q(a, l), Q(c, l), Q(c, -r), new Vector2(-r, a), new Vector2(l, a), new Vector2(l, c), new Vector2(-r, c), Vector3.up); }
                Ground("石畳の小道", "DS2_Paths", b);
            }

            // ---- 家と、扉の前の敷石 ----
            var doors = new List<(Vector3 a, Vector3 b)>(); var glowBy = new List<Transform>(); var skirts = new List<(Vector3 o, Vector3 u, Vector3 v)>(); var fb = new PixelMeshBuilder(1); fb.SetUvScale(0, ps);
            foreach (var t in Lots)
            {
                var o = Spec(t.of); var h = t.h = new House { name = t.of, W = o.W, Dep = o.Dep, doorAt = o.doorAt, win = o.win, back = o.back, chimney = o.chimney, side = o.side, eave = o.eave, ridge = o.ridge, pos = new Vector3(t.x, 0, t.z), rot = Quaternion.Euler(0, t.yaw, 0) };
                var g = Pf(t.of, "家", t.of == Big1 || t.of == Big2 ? "大きい建物" : t.of == DetailHouse.Name ? "作り込んだ家" : "家", h.pos, t.yaw, 1f); g.name = t.id + " " + g.name; glowBy.Add(g.transform); float f = t.fore / D;
                Vector3 P(float s, float off) => h.P(WallSide.Front, s, off, 1.25f); const float Side = 20f; float s0 = -Side, s1 = h.W + Side; fb.AddQuadFacing(0, P(s0, f), P(s0, 0), P(s1, 0), P(s1, f), new Vector2(s0, -f) * D, new Vector2(s0, 0) * D, new Vector2(s1, 0) * D, new Vector2(s1, -f) * D, Vector3.up);
                void Skirt(WallSide w, float a0, float a1, float dep) { Vector3 Q(float s, float off) => h.P(w, s, off, 1f); fb.AddQuadFacing(0, Q(a0, dep), Q(a0, 0), Q(a1, 0), Q(a1, dep), new Vector2(a0, -dep) * D, new Vector2(a0, 0) * D, new Vector2(a1, 0) * D, new Vector2(a1, -dep) * D, Vector3.up); skirts.Add((Q(a0, 0), (Q(a1, 0) - Q(a0, 0)), (Q(a0, dep) - Q(a0, 0)))); }
                if (t.of == Big1) Skirt(WallSide.Left, -24, h.Dep + 24, 40); if (t.of == Big2) Skirt(WallSide.Right, -50, h.Dep + 70, 124); // 店の裏は、荷を置く庭
                doors.Add((h.P(WallSide.Front, h.doorAt, 2), h.P(WallSide.Front, h.doorAt, f + 4)));
                if (t.smoke) { var c = DensitySample.Chimney(h); var s = new GameObject("煙突の煙"); s.transform.SetParent(Top("煙"), false); s.transform.position = h.pos + h.rot * (new Vector3(c.x, h.ridge + 32 * ScaleSample.Part + 2f, c.y) * D); s.transform.localScale = Vector3.one * 0.30f; TownEffectsBuilder.Setup(s.AddComponent<ParticleSystem>(), AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_SmokePuff.mat"), new Vector3(0.25f, 0f, 0.10f), 7 + glowBy.Count); Count("煙突の煙"); }
            }
            Ground("扉の前の敷石", "DS2_Fores", fb);
            /* 家の中の座標（ドット）：表の壁からの距離 */
            (float x, float z) In(Lot t, Vector3 p) { var q = Quaternion.Inverse(t.h.rot) * (p - t.h.pos) / D; return (q.x, q.z); }
            bool InHouse(Vector3 p, float m) { foreach (var t in Lots) { var (x, z) = In(t, p); if (Mathf.Abs(x) < t.h.W * 0.5f + m / D && Mathf.Abs(z) < t.h.Dep * 0.5f + m / D) return true; } return false; }
            bool InFore(Vector3 p, float m) { foreach (var t in Lots) { var (x, z) = In(t, p); if (Mathf.Abs(x) < t.h.W * 0.5f + 20 + m / D && z < 0 && z > -t.h.Dep * 0.5f - (t.fore + m) / D) return true; } foreach (var (o, u, v) in skirts) { var q = p - o; float a = Vector3.Dot(q, u.normalized), b = Vector3.Dot(q, v.normalized); if (a > -m && a < u.magnitude + m && b > -m && b < v.magnitude + m) return true; } return false; }
            float DoorDist(Vector3 p) { float best = 9f; foreach (var (a, b) in doors) { var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude); best = Mathf.Min(best, (p - a - ab * t).magnitude); } return best; }
            float Road(Vector3 p) => RoadEdge(p);
            // 庭（道と広場のわき、家のまわり、畑）：背の高い草と低木を、ばらまかない
            bool Yard(Vector3 p)
            {
                if (Road(p) < 0.30f || (p.x > 0.75f && p.x < 3.75f && p.z < -1.7f && p.z > -3.95f)) return true;
                foreach (var t in Lots) { var (x, z) = In(t, p); bool back = t.h.side < 0; if (Mathf.Abs(x) < t.h.W * 0.5f + 16 && z > -t.h.Dep * 0.5f - 60 && z < t.h.Dep * 0.5f + (back ? 78 : 10)) return true; }
                return false;
            }
            // 手前の高さ h（マス）の物が、その後ろ（画面の奥の側）の道・広場・扉の前を隠すか（見下ろす角度 30°なので、高さの 1.73倍の奥まで隠れる）
            var fwd = Quaternion.Euler(0, ScaleSample.Yaw, 0) * Vector3.forward; bool Hides(Vector3 p, float h) { for (float t = 0.04f; t <= h * 1.73f; t += 0.05f) { var q = p + fwd * t; if (Road(q) < -0.02f || InFore(q, 0f)) return true; } return false; }
            bool Open(Vector3 p, float r) => Road(p) > r && !InFore(p, r * 0.6f) && DoorDist(p) > 0.13f + r && !InHouse(p, r);

            // ---- 小物 ----
            void Pot(Vector3 p, float k = 1.2f) { Pf("Pot01_C3", "小物", "鉢植え", p, R(0, 90), k, 9 * k * D); Card(p + Vector3.up * (13f * k * D), rng.Next(3) == 0 ? K.Flower : K.Flower2, k); }
            void Prop(string n, string kind, Vector3 p, float yaw, float k, float r) => Pf(n, "小物", kind, p, yaw, k, r);
            void Fat(string n, string kind, Vector3 p, float yaw, float k, float r) => Pf(n, "小物", kind, p, yaw, 1f, r, DensitySample.Thick(n, Vector3.one * k, 3.8f));
            void Bed(Vector3 p, float yaw) { Prop("FlowerBed01_C3", "花壇", p, yaw, 1f, 0.2f); var q = Quaternion.Euler(0, yaw, 0); used.Add((p + q * Vector3.right * 0.28f, 0.16f)); used.Add((p + q * Vector3.left * 0.28f, 0.16f)); for (int i = 0; i < 7; i++) for (int j = 0; j < 2; j++) Card(p + q * (new Vector3(-45 + i * 15 + R(-2, 2), 10, -5 + j * 9 + R(-1, 1)) * D), i % 3 == 0 ? K.Flower : K.Flower2, R(1.0f, 1.3f)); }
            Lot L(string id) => Lots.First(t => t.id == id); const WallSide F = WallSide.Front, Le = WallSide.Left, B = WallSide.Back, Rt = WallSide.Right;
            foreach (var t in Lots)
            {
                var h = t.h; bool left = h.doorAt < h.W * 0.5f, big = h.eave > 60f; float d = big ? 34 : 23;
                Pot(h.P(F, h.doorAt + (left ? d : -d), 13), big ? 1.5f : 1.2f); Pot(h.P(F, h.doorAt + (left ? -d : d), 13), big ? 1.5f : 1.1f);
                foreach (var w in h.win.Where(w => Mathf.Abs(w - h.doorAt) > 36)) Prop("Prop_Planter_Air", "プランター", h.P(F, w, 13), h.Yaw(F), 1.0f, 0.13f);
                if (h.side < 0) { Prop("Prop_Planter_Air", "プランター", h.P(B, h.W * 0.5f, 13), h.Yaw(B), 1.0f, 0.13f); Pot(h.P(B, 14, 15)); Pot(h.P(B, h.W - 14, 15), 1.3f); }
            }
            void At(string id, string n, string kind, WallSide w, float s, float off, float turn, float k, float r, bool fat = false) { var h = L(id).h; if (fat) Fat(n, kind, h.P(w, s, off), h.Yaw(w) + turn, k, r); else Prop(n, kind, h.P(w, s, off), h.Yaw(w) + turn, k, r); }
            // 倉庫：木箱・ドラム缶・手押し車（表と、画面の左下を向く側）
            At("倉庫", "Prop_Boxes_Air", "木箱", F, 20, 14, 0, 1.2f, 0.14f); At("倉庫", "Prop_Boxes_Air", "木箱", F, 176, 15, 8, 1.2f, 0.14f); At("倉庫", "Prop_Drum_Air", "ドラム缶", F, 136, 12, 0, 1.1f, 0.1f); At("倉庫", "Prop_Drum_Air", "ドラム缶", F, 194, 24, 0, 1.0f, 0.1f);
            At("倉庫", "Sea2_Woodpile", "薪の棚", Le, 60, 20, 0, 0.62f, 0.25f); At("倉庫", "Prop_Boxes_Air", "木箱", Le, 112, 14, 5, 1.1f, 0.13f); At("倉庫", "Prop_Drum_Air", "ドラム缶", Le, 138, 14, 0, 1.0f, 0.1f);
            // 店：花の台・木箱・ベンチ（表＝画面の左下）、右下の側に洗濯物と薪
            At("店", "FlowerStand01_C3", "花の台", F, 28, 22, 0, 1.0f, 0.18f); At("店", "FlowerBuckets01_C3", "花の桶", F, 126, 28, 0, 1.0f, 0.14f); At("店", "Bench01_C3", "ベンチ", F, 160, 24, 0, 1.1f, 0.2f, true); At("店", "Prop_Boxes_Air", "木箱", Le, 40, 14, 0, 1.1f, 0.13f);
            At("店", "Sea2_Woodpile", "薪の棚", Rt, 60, 20, 0, 0.62f, 0.25f); At("店", "Prop_Drum_Air", "ドラム缶", Rt, 104, 14, 0, 1.0f, 0.1f); At("店", "Prop_Boxes_Air", "木箱", Rt, 126, 14, 0, 1.0f, 0.13f); At("店", "Prop_Boxes_Air", "木箱", Rt, 176, 20, 8, 1.2f, 0.14f); At("店", "Prop_Drum_Air", "ドラム缶", Rt, 176, 52, 0, 1.0f, 0.1f); At("店", "Prop_Boxes_Air", "木箱", Rt, 84, 100, 30, 1.1f, 0.14f);
            // 小さい家のまわり
            At("D", "Prop_WateringCan_Air", "じょうろ", F, 104, 24, -30, 1.0f, 0.08f); At("a", "FlowerBuckets01_C3", "花の桶", F, 90, 30, 6, 1.0f, 0.14f); At("a", "Prop_Boxes_Air", "木箱", Le, 40, 14, 0, 0.9f, 0.1f); At("b", "Sea2_Woodpile", "薪の棚", Le, 40, 20, 0, 0.62f, 0.25f); At("b", "Prop_Drum_Air", "ドラム缶", Le, 74, 18, 0, 1.0f, 0.1f); At("b", "Prop_WateringCan_Air", "じょうろ", F, 92, 28, 20, 1.0f, 0.08f);
            At("c", "Prop_Laundry_Air", "洗濯物", B, 44, 58, 5, 1.2f, 0.2f, true); At("c", "Prop_Drum_Air", "ドラム缶", Rt, 40, 15, 0, 1.0f, 0.1f); At("c", "Sea2_Woodpile", "薪の棚", Le, 40, 20, 0, 0.62f, 0.25f); At("l", "Prop_Laundry_Air", "洗濯物", B, 26, 56, 4, 1.2f, 0.2f, true); At("l", "Prop_Boxes_Air", "木箱", Rt, 36, 14, 0, 1.0f, 0.12f); At("k", "Sea2_Woodpile", "薪の棚", Le, 36, 20, 0, 0.62f, 0.25f);
            At("d", "Prop_Boxes_Air", "木箱", Rt, 36, 14, 0, 1.0f, 0.12f); At("e", "Sea2_Woodpile", "薪の棚", B, 60, 34, 0, 0.62f, 0.25f); At("d", "Prop_Laundry_Air", "洗濯物", B, 40, 52, 4, 1.2f, 0.2f, true); At("k", "Prop_Laundry_Air", "洗濯物", B, 50, 50, 4, 1.2f, 0.2f, true); At("k", "Prop_Drum_Air", "ドラム缶", Rt, 34, 15, 0, 1.0f, 0.1f);
            At("f", "Prop_Drum_Air", "ドラム缶", Rt, 20, 14, 0, 1.0f, 0.1f); At("g", "Prop_Boxes_Air", "木箱", F, 94, 28, 0, 1.0f, 0.12f); At("h", "Prop_Boxes_Air", "木箱", Le, 36, 14, 0, 1.0f, 0.12f); At("h", "FlowerBuckets01_C3", "花の桶", F, 92, 32, 0, 1.0f, 0.14f); At("j", "Prop_Drum_Air", "ドラム缶", F, 96, 24, 0, 1.0f, 0.1f);
            // 広場
            Fat("Sea2_ProduceStand", "野菜の台", new Vector3(-0.86f, 0, -1.24f), 182f, 1.1f, 0.28f); Fat("Sea2_ProduceStand", "野菜の台", new Vector3(0.62f, 0, -1.30f), 176f, 1.1f, 0.28f); Prop("Prop_Boxes_Air", "木箱", new Vector3(-0.44f, 0, -1.34f), 200f, 1.1f, 0.13f); Prop("Prop_Boxes_Air", "木箱", new Vector3(0.24f, 0, -1.38f), 170f, 1.2f, 0.13f); Prop("Prop_Drum_Air", "ドラム缶", new Vector3(0.98f, 0, -1.48f), 0f, 1.1f, 0.1f); Prop("Prop_Drum_Air", "ドラム缶", new Vector3(-1.24f, 0, -1.38f), 0f, 1.1f, 0.1f);
            Fat("Sea2_Wheelbarrow", "手押し車", new Vector3(0.30f, 0, 0.56f), 60f, 1.0f, 0.24f); Fat("Bench01_C3", "ベンチ", new Vector3(-1.60f, 0, 0.18f), 90f, 1.1f, 0.2f); Pf("Person_SitWoman", "人物", "人（座った姿）", new Vector3(-1.50f, 0, 0.20f), 270f, 1f, 0.1f); Prop("Sea2_Signpost", "道しるべ", new Vector3(1.62f, 0, 0.70f), 0f, 1.0f, 0.12f); Prop("Sea2_Mailbox", "郵便受け", new Vector3(-0.92f, 0, 0.78f), 0f, 1.0f, 0.08f);
            // 畑（店の右下）と、花壇
            for (int j = 0; j < 2; j++) for (int i = 0; i < 3; i++) Bed(new Vector3(1.28f + i * 0.98f, 0, -3.10f - j * 0.44f), R(-3, 3)); Fat("Sea2_PicnicTable", "木のテーブル", new Vector3(2.70f, 0, -2.42f), 24f, 1.0f, 0.36f); Prop("Prop_WateringCan_Air", "じょうろ", new Vector3(1.60f, 0, -2.96f), 40f, 1.0f, 0.1f); Fat("Sea2_Wheelbarrow", "手押し車", new Vector3(1.42f, 0, -2.36f), 30f, 1.0f, 0.24f);
            Bed(new Vector3(-4.75f, 0, -1.35f), 8f); Bed(new Vector3(-4.6f, 0, 0.32f), 4f); Bed(new Vector3(6.35f, 0, 1.32f), 5f); Bed(new Vector3(3.05f, 0, -0.62f), 2f); Bed(new Vector3(5.6f, 0, -0.30f), 4f);
            foreach (var (x, z, y, k) in new[] { (-3.95f, -1.62f, 70f, 1.1f), (0.15f, -3.55f, 130f, 1.3f), (4.15f, -2.35f, 300f, 1.2f), (-2.25f, 1.75f, 10f, 1.2f), (6.0f, -0.45f, 200f, 1.2f), (-0.95f, 5.1f, 30f, 1.3f) }) Prop("RockSet01", "庭石", new Vector3(x, 0, z), y, k, 0.3f * k);
            foreach (var (x, z, k) in new[] { (-2.55f, -2.5f, 1.2f), (3.05f, 2.15f, 1.2f), (-2.55f, 2.6f, 1.2f), (4.1f, -3.1f, 1.3f) }) Prop("Stump01", "切り株", new Vector3(x, 0, z), R(0, 360), k, 0.14f * k); foreach (var (x, z, y, k) in new[] { (-2.6f, -3.0f, 25f, 1.0f), (-2.95f, 1.65f, 10f, 1.0f) }) Prop("Log01", "丸太", new Vector3(x, 0, z), y, k, 0.32f);

            // ---- 街灯：広場の角と、小道のわき ----
            var E = ways[0]; var N = ways[1]; var W = ways[2]; var lampAt = new[] { new Vector3(-1.68f, 0, 0.72f), new Vector3(1.05f, 0, -0.44f), new Vector3(-0.10f, 0, -1.52f), new Vector3(-0.02f, 0, 0.84f), W.Side(1.05f, -Half - 0.10f), W.Side(2.55f, -Half - 0.10f), W.Side(3.75f, Half + 0.10f), N.Side(1.25f, Half + 0.10f), N.Side(3.05f, -Half - 0.10f), N.Side(5.0f, Half + 0.10f), E.Side(1.05f, Half + 0.10f), E.Side(2.55f, -Half - 0.10f), E.Side(4.65f, Half + 0.10f), E.Side(6.4f, -Half - 0.10f) };
            var lamps = lampAt.Select(p => Pf("StreetLamp01_C3", "街灯", "街灯", p, 0f, 1f, 0.09f, DensitySample.Thick("StreetLamp01_C3", Vector3.one * ScaleSample.KLamp, 4.2f, 0f, true))).ToList();

            // ---- 柵：小道の両側（家の前・広場・ほかの小道の所は、あける）、畑、裏庭 ----
            void Fence(Vector3 a, Vector3 b) { const float kx = 1.3f; float len = (b - a).magnitude / D; int n = Mathf.Max(1, Mathf.CeilToInt(len / (96f * kx + 6f))); for (int i = 0; i < n; i++) { float one = len / n; if (one < 20f) return; float cut = Mathf.Clamp(Mathf.Round(one / kx / 8f) * 8f, 16f, 96f); var p = Vector3.Lerp(a, b, i / (float)n); var g = Pf("Fence01_075_C3", "柵", "柵", p, 0f, 1f, 0f, DensitySample.Thick("Fence01_075_C3", new Vector3(kx, 0.3f * Person / 32f, kx), Screen(p).z < 11.8f ? 4f : 5.2f, cut)); g.transform.rotation = Quaternion.FromToRotation(Vector3.right, (b - a).normalized); g.transform.localScale = new Vector3(one / (cut * kx), 1f, 1f); } }
            foreach (var w in ways) foreach (int side in new[] { 1, -1 })
            {
                var mid = w.Side(w.Length * 0.4f, side) - w.Side(w.Length * 0.4f, 0); float off = Half + (Vector3.Dot(mid, fwd) < 0f ? 0.24f : 0.06f); // 手前の側の柵は、小道から離して、小道を隠さない
                float from = -1f; for (float s = 0.1f; s <= w.Length; s += 0.02f)
                {
                    var p = w.Side(s, side * off); bool ok = !InFore(p, 0.03f) && !InHouse(p, 0.08f) && Road(p) > 0.045f && PlazaEdge(p) > 0.10f && Free(p, 0.02f) && Screen(p).z < 21f;
                    if (ok && from < 0f) from = s; if (from >= 0f && (!ok || s - from > 0.92f || s + 0.02f > w.Length)) { if (s - from > 0.16f) Fence(w.Side(from, side * off), w.Side(s - 0.02f, side * off)); from = ok ? s - 0.02f : -1f; }
                }
            }
            foreach (var line in new[] { new[] { (0.78f, -2.86f), (2.2f, -2.82f), (3.78f, -2.84f), (3.86f, -3.3f), (3.80f, -3.80f), (2.3f, -3.84f), (0.80f, -3.78f) }, new[] { (-2.98f, -1.86f), (-2.96f, -2.30f), (-2.5f, -2.38f), (-1.95f, -2.36f) }, new[] { (-1.78f, -3.12f), (-1.1f, -3.18f), (-0.3f, -3.20f), (0.42f, -3.14f) }, new[] { (-2.12f, 2.35f), (-2.16f, 3.2f), (-2.05f, 4.3f), (-1.75f, 4.95f) } })
                for (int i = 0; i + 1 < line.Length; i++) Fence(new Vector3(line[i].Item1, 0, line[i].Item2), new Vector3(line[i + 1].Item1, 0, line[i + 1].Item2));

            // ---- 木：家の裏と、画面の端に、まとめて ----
            var trees = new[] { ("Tree01", 229.4f, "広葉樹"), ("BlossomTree01", 165.9f, "花の咲く木"), ("Conifer01", 274.9f, "針葉樹") };
            void Tree(int kind, float x, float z, float ratio) { var (n, now, label) = trees[kind]; Pf(n, "木", label, new Vector3(x, 0, z), R(0, 360), ratio * Person / now, 0.17f); }
            foreach (var (t, x, z, h) in new[] { (0, -2.55f, 1.42f, 1.7f), (1, -3.35f, 1.30f, 1.5f), (2, -4.2f, 1.25f, 1.9f), (1, -2.15f, 2.05f, 1.45f), (2, 1.95f, 3.05f, 2.0f), (0, 2.2f, 2.1f, 1.8f), (1, 2.35f, 4.35f, 1.6f), (0, 2.05f, 3.75f, 1.8f), (1, 3.45f, 2.05f, 1.6f), (2, 4.45f, 2.15f, 2.0f), (0, 5.4f, 2.45f, 1.8f), (0, 3.25f, -1.75f, 1.6f), (1, 3.7f, -1.35f, 1.5f), (1, 5.15f, -1.05f, 1.6f), (0, 4.45f, -1.05f, 1.6f), (1, -2.05f, -2.75f, 1.4f), (0, -4.05f, -2.1f, 1.5f), (0, -1.9f, 5.0f, 1.8f), (1, -0.55f, 5.35f, 1.6f) }) Tree(t, x, z, h);
            bool Grove(float x, float z) => (z > 4.6f && x < -1.4f) || x < -4.9f || (x > 2.9f && z > 2.5f) || (x > 4.2f && z < -1.5f) || z < -4.4f || (x > 6.6f && z > 1.9f) || (x > 6.4f && z < 0f) || (x < -3.0f && z > 1.9f) || (x > 0.9f && z > 7.4f) || (z > 6f && x < 0.1f);
            for (int i = 0; i < 9000; i++)
            {
                float x = R(-8f, 20f), z = R(-7f, 20f); var p = new Vector3(x, 0, z); if (!Grove(x, z) || !Seen(p, 60f, 30f) || Road(p) < 0.40f || InHouse(p, 0.30f) || Hides(p, 0.62f)) continue; float gap = z < 0f || x < -3f ? 0.36f : 0.31f; if (!Free(p, gap)) continue;
                double q = rng.NextDouble(); bool far = Screen(p).z > 12f; var (n, now, label) = trees[far ? (q < 0.40 ? 2 : q < 0.72 ? 0 : 1) : (q < 0.5 ? 1 : 0)]; Pf(n, "木", label, p, R(0, 360), R(far ? 1.5f : 1.3f, 2.0f) * Person / now, gap * 0.9f);
            }

            // ---- 生け垣と低木 ----
            foreach (var (x, z, y, h) in new[] { (-3.05f, 1.18f, 2f, 0.5f), (3.35f, 1.78f, -4f, 0.55f), (4.6f, 1.95f, -8f, 0.55f), (4.35f, -0.62f, 4f, 0.5f), (1.95f, 4.0f, 74f, 0.55f), (-1.85f, 3.35f, 88f, 0.5f) }) { var p = new Vector3(x, 0, z); Pf("Hedge01", "生け垣と低木", "生け垣", p, y, h * Person / 45.1f, 0.2f); var d = Quaternion.Euler(0, y, 0) * Vector3.right; used.Add((p + d * 0.4f, 0.2f)); used.Add((p - d * 0.4f, 0.2f)); }
            foreach (var t in Lots) foreach (var (w, s) in new[] { (Rt, 0.28f), (Rt, 0.8f), (Le, 0.75f), (B, 0.3f), (B, 0.75f) }) { bool visible = w == B && t.h.side < 0; if (visible) continue; float len = w == B ? t.h.W : t.h.Dep; var p = t.h.P(w, len * s, 20); if (Open(p, 0.08f) && Free(p, 0.10f)) Pf("Shrub01", "生け垣と低木", "低木", p, R(0, 360), R(0.4f, 0.55f) * Person / 43f, 0.14f); }
            for (int i = 0; i < 7000; i++) { var p = new Vector3(R(-8f, 18f), 0, R(-7f, 18f)); if (!Seen(p, 40f, 30f) || !Open(p, 0.17f) || Yard(p) || !Free(p, 0.17f) || Hides(p, 0.2f)) continue; if (rng.Next(Screen(p).z > 14f ? 2 : 3) > 0 == (Screen(p).z > 14f)) continue; Pf("Shrub01", "生け垣と低木", "低木", p, R(0, 360), R(0.4f, 0.6f) * Person / 43f, 0.17f); }

            // ---- 草と花の板 ----
            float Noise(Vector3 p, float f, float o) => Mathf.PerlinNoise(p.x * f + o, p.z * f + o * 1.7f);
            for (int i = 0; i < 60000; i++)
            {
                var p = new Vector3(R(-8f, 20f), 0, R(-7f, 20f)); if (!Seen(p, 20f, 20f) || !Open(p, 0.03f)) continue; bool yard = Yard(p); if (R(0f, 1f) > (yard ? YardRate : CardRate)) continue; float ur = yard ? 0.95f : 0.55f; bool hit = false; foreach (var u in used) { float dx = u.p.x - p.x, dz = u.p.z - p.z, q0 = u.r * ur; if (dx * dx + dz * dz < q0 * q0) { hit = true; break; } } if (hit) continue; if (Hides(p, 0.13f)) { cards.Add((p, K.Tuft, 0, 1f, false)); continue; }
                float n = Noise(p, 0.9f, 31f), m = Noise(p, 1.3f, 77f); double q = rng.NextDouble(); var flower = m > 0.5f ? K.Flower2 : K.Flower;
                if (yard) { if (q < 0.35) cards.Add((p, K.Tuft, 0, 1f, false)); else Card(p, n > 0.5f ? flower : K.Flower, R(1.0f, 1.15f)); continue; }
                if (n > 0.50f && q < 0.80) Card(p, flower, R(1.0f, 1.45f)); else if (q < 0.03) Card(p, K.Tall, 1.0f); else if (q < 0.07) Card(p, K.White, 1.0f); else if (q < 0.15) Card(p, K.Fern, 1.0f); else Card(p, q < 0.72 ? K.Flower2 : K.Tuft, R(1.0f, 1.2f));
            }
            DensitySample.Cards(Top("草と花"), cards); foreach (var g in cards.GroupBy(c => c.k)) count["板：" + new[] { "短い草", "背の高い草", "白い穂の草", "花（小）", "シダ", "花（大）" }[(int)g.Key]] = g.Count();

            // ---- 人（立った姿 7人） ----
            void Stand(string n, Vector3 p, float turn) => Pf(n, "人物", "人（立った姿）", p, ScaleSample.Yaw + 180f + turn, 1f);
            Stand("Person_Man_A", PersonAt, 0); Stand("Person_Woman_A", new Vector3(-0.98f, 0, 0.34f), 30); Stand("Person_Child_A", new Vector3(-1.10f, 0, -0.04f), -20); Stand("Person_Worker_A", new Vector3(0.66f, 0, -0.98f), 10); Stand("Person_Elder_A", new Vector3(-0.80f, 0, -0.88f), -10); Stand("Person_Woman_B", W.Side(1.75f, 0.06f), 40); Stand("Person_Man_B", N.Side(1.95f, 0.05f), 0);

            // ---- 光、カメラ、保存 ----
            foreach (var g in DensitySample.Made.Values) if (g != null) Object.DestroyImmediate(g); DensitySample.Made.Clear(); DetailHouse.Lights(st, lamps, glowBy); Count("光源（街灯の Point Light）", st.lamps.lights.Length);
            var views = new[] { new LookView { name = "密度の見本 その2", focus = Focus, yaw = ScaleSample.Yaw, pitch = ScaleSample.Pitch, distance = dist, fov = ScaleSample.Fov } }; DetailHouse.Finish(st, views); string gpu = BoardGpuStandard.Apply(ScenePath, true); DetailHouse.Finish(st, views);
            return $"{log}\n{string.Join("\n", DensitySample.ThickLog)}\nカメラの距離 {dist:F3}\n{gpu}\n" + string.Join("、", count.Select(c => $"{c.Key} {c.Value}"));
        }
    }
}
