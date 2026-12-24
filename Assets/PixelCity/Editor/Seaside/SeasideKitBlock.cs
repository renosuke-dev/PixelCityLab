using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-23（指示：街へ広げる その1）：広場の西の区画の 6棟を、決まった作りの建物に置き換え、今の建物とキー T で切り替える。
    /// - 位置・向きは、今の建物の Transform と同じ。今の建物は、「建物」の下に残し、「今の建物」の版のときだけ出す。
    /// - 夜の光の板は、版ごとに持つ。本物の光源は、今ある物をそのまま使う（窓の位置が同じ）。
    /// - 足元の小物（S1・S2）は、決まった作りの基礎・雨水の管・室外機などに重なる物だけ、決まった作りの版では、少しずらした写しを出す。
    /// 2026-12-23（その2）：置く形は、部品をまとめた版（BuildingMerge）。扉・看板・窓の位置と、重なりの判定は、まとめる前の Prefab を、一時的に同じ位置へ置いて測る（Sources）。
    /// 2026-12-23（その3）：残りの23棟も、同じ処理で置き換える（Block に足した。キー T 1つで、29棟を切り替える）。
    /// メニュー「PixelCity > 海辺の町（段2） > 街へ広げる 決まった作りの建物を置く（12-23。今の SeasideTown に）」。町の作り直し（SeasideBuilder）でも、同じ処理を呼ぶ。
    /// </summary>
    public static class SeasideKitBlock
    {
        public const string RootName = "街へ広げる 決まった作りの建物";
        const string GlowName = "夜の光（決まった作り）", PropMark = "（決まった作りの版）";
        const float Dot = BuildingRules.Dot;

        /// <summary>建物の名前（SeasidePlan の label）、決まった作りの Prefab、玄関の灯りを付けるか。</summary>
        public static readonly (string label, string kit, bool house)[] Block =
        {
            ("カフェ（噴水広場の西。広場を向く）", DecidedBuildings.Cafe, false), ("花屋（噴水広場の西。広場を向く）", KitTownBuildings.Flower, false),
            ("店舗ビル（噴水広場の西。通学路を向く）", KitTownBuildings.Books, false), ("パン屋（噴水広場の西。通学路を向く）", KitTownBuildings.Bakery, false),
            ("西岸の住宅 W05", KitTownBuildings.HouseRender, true), ("西岸の住宅 W06", DecidedBuildings.Modern, true),
            // その3 組1
            ("西岸の住宅 W12", DecidedBuildings.Modern, true), ("西岸の住宅 W15", DecidedBuildings.House, true), ("商店（噴水広場の北。広場を向く）", DecidedBuildings.Shop, false),
            ("西岸の住宅 W17", "House01_RedBrown_Wood_Kit", true), ("西岸の住宅 W18", "House01_GreenGray_Wood_Kit", true), ("西岸の住宅 W09", "House01_BlueGray_Render_Kit", true), ("西岸の住宅 W13", "House01_GreenGray_Render_Kit", true),
            // その3 組2
            ("西岸の住宅 W01", "House01_Brick_Kit", true), ("西岸の住宅 W07", "House01_GreenGray_Brick_Kit", true), ("西岸の住宅 W11", "House01_RedBrown_Brick_Kit", true),
            ("平屋の大きな店（信号の十字路の北東。海岸通りを向く）", KitTownHouses.Shop04, false), ("集会所（噴水広場の南。広場を向く）", KitTownHouses.Hall, false),
            // その3 組3
            ("西岸の住宅 W04", "House02_Kit", true), ("西岸の住宅 W10", "House02_GreenGray_Wood_Kit", true), ("西岸の住宅 W16", "House02_Kit", true),
            ("農具小屋（共同畑の北）", KitTownHouses.Shed, false), ("灯台の付属の建物", KitTownHouses.Annex, false), ("駐車場のトイレ（登山口。駐車場の南）", KitTownHouses.Toilet, false), ("森の小屋", KitTownHouses.Cabin, true),
            // その3 組4
            ("西岸の住宅 W08", DetailTrial.HousePB, true), ("西岸の住宅 W14", "House03_RedBrown_Brick_Kit", true), ("アパート W02", KitTownHouses.Apartment, true), ("アパート W03", KitTownHouses.Apartment, true),
        };

        [MenuItem("PixelCity/海辺の町（段2）/街へ広げる 決まった作りの建物を置く（12-23。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());

        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); SeasideGround.BuildField();
            var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            var log = PlaceInChain(scene); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); return log;
        }

        /// <summary>2026-12-24（森の入口を作り直す）：玄関の通路（まっすぐな敷石）を持たない建物。森の小屋は、山道（SeasideTrail）が玄関の前へ着く。</summary>
        static bool HasPath(string label) => label != "森の小屋";
        /// <summary>玄関の通路 2つ（今の建物・決まった作り）だけを、作り直す。</summary>
        public static string RebuildPaths(UnityEngine.SceneManagement.Scene scene)
        {
            var root = Root(scene).transform; var bs = Block.Where(k => HasPath(k.label)).Select(k => SeasidePlan.Buildings.First(x => x.label == k.label)).ToList(); using var srcs = new Sources(l => root.Cast<Transform>().First(t => t.name == l));
            return Dan2NorthLink.Swap(root, "玄関の通路（今の建物）", t => SeasidePlace.EntryPaths(t, SeasideBuilder.Folder, bs.Select(SeasidePlan.FrontPath).ToList(), "玄関の通路（今の建物）", "EntryPaths_Block_Old_Mesh")) + "、" + Dan2NorthLink.Swap(root, "玄関の通路（決まった作り）", t => SeasidePlace.EntryPaths(t, SeasideBuilder.Folder, bs.Select(b => NewPath(b, srcs[b.label])).ToList(), "玄関の通路（決まった作り）", "EntryPaths_Block_Kit_Mesh"));
        }
        public static bool Has(string label) => Block.Any(b => b.label == label);

        /// <summary>扉の面の中心（表の面の、1階の扉。同じ面に2つあるとき〔集会所の2枚扉・トイレ〕は、その真ん中）。扉は、材質の名前に Door が付く。</summary>
        static Vector3 DoorCenter(Transform t, Vector2 front)
        {
            var f3 = new Vector3(front.x, 0, front.y);
            var fs = t.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.Contains("枠")).SelectMany(r => Enumerable.Range(0, r.sharedMaterials.Length).Where(i => r.sharedMaterials[i] != null && r.sharedMaterials[i].name.Contains("Door")).SelectMany(i => PropGlowsC3.Faces(r, i, 0.02f, true)))
                .Where(f => Vector3.Dot(f.n, f3) > 0.9f && f.c.y - t.position.y < 0.9f && f.h > 0.35f).OrderByDescending(f => Vector3.Dot(f.c, f3)).ToList();
            var same = fs.Where(f => Vector3.Dot(fs[0].c - f.c, f3) < 0.01f).ToList(); return same.Aggregate(Vector3.zero, (a, f) => a + f.c) / same.Count;
        }
        /// <summary>決まった作りの版の、玄関の通路：今の通路（SeasidePlan.FrontPath）と同じ向き・同じ決まりで、始まりを扉の中心の前へ横にずらす。</summary>
        static List<Vector2> NewPath(SeasidePlan.Bldg b, Transform t)
        {
            var c = DoorCenter(t, b.front); var side = new Vector2(-b.front.y, b.front.x); var d = side * Vector2.Dot(new Vector2(c.x, c.z) - b.door, side);
            return SeasidePlan.FrontPath(new SeasidePlan.Bldg { label = b.label, kind = b.kind, front = b.front, door = b.door + d, access = b.access + d });
        }

        /// <summary>まとめる前の建物を、置いた建物と同じ位置に、一時的に出す（材質の名前・部品の名前で、扉や看板を探すため。使い終わったら消す）。</summary>
        sealed class Sources : IDisposable
        {
            public readonly List<GameObject> all = new List<GameObject>();
            public Sources(Func<string, Transform> at) { foreach (var (label, kit, _) in Block) { var t = at(label); var g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(kit)), t.position, t.rotation); g.name = label; g.hideFlags = HideFlags.HideAndDontSave; all.Add(g); } }
            public Transform this[string label] => all.First(g => g.name == label).transform;
            public void Dispose() { foreach (var g in all) Object.DestroyImmediate(g); }
        }

        static GameObject Root(UnityEngine.SceneManagement.Scene scene) => scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("街へ広げる"));
        static Transform Old(UnityEngine.SceneManagement.Scene scene, string label) => scene.GetRootGameObjects().First(g => g.name == "建物").transform.Cast<Transform>().First(t => t.name == label);

        public static string PlaceInChain(UnityEngine.SceneManagement.Scene scene)
        {
            var log = new List<string>(); var none = KitTownBuildings.All.Where(n => AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(n)) == null).ToList(); if (none.Count > 0) { KitTownBuildings.Pictures(log); KitTownHouses.Pictures(log); foreach (var n in none) log.Add(BuildingKit.Build(KitTownBuildings.Def(n))); } // 無い物だけ作る（今ある Prefab の番号を変えない）
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BuildingKit.PrefabPath(DetailTrial.HousePB)) == null) log.Add(DetailTrial.House()); // 2026-12-23（描き込み その2）：W08 は、描き込みの版 PB
            foreach (var b in Block) if (!BuildingMerge.Exists(b.kit)) log.Add(BuildingMerge.Build(b.kit));
            using var srcs = new Sources(l => Old(scene, l));
            var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include); var air = scene.GetRootGameObjects().First(g => g.name.StartsWith("空気感")).transform;
            // 前に置いた物を外す（もう一度呼んでも、同じ結果になる）
            var prev = Root(scene); if (prev != null) { prev.GetComponent<KeyVersions>().Set(1); Object.DestroyImmediate(prev); }
            glows.items.RemoveAll(i => i.halo == null);
            foreach (var t in air.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith(PropMark)).ToList()) Object.DestroyImmediate(t.gameObject);

            var root = new GameObject(RootName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var neu = new List<GameObject>(); var old = new List<GameObject>(); var glow = new GameObject(GlowName); glow.transform.SetParent(root.transform, false); neu.Add(glow);
            foreach (var (label, kit, house) in Block)
            {
                var o = Old(scene, label); var pf = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingMerge.PrefabPath(kit)); if (pf == null) throw new InvalidOperationException("Prefab がない: " + kit);
                var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, root.transform); g.name = label; g.transform.SetPositionAndRotation(o.position, o.rotation); neu.Add(g); old.Add(o.gameObject);
                old.AddRange(glows.transform.Cast<Transform>().Where(t => t.name.EndsWith($"（{label}）") && t.GetComponent<Light>() == null).Select(t => t.gameObject));
                log.Add($"{label}：{o.name} → {kit}、三角形 {Sample4Shop.Triangles(o.gameObject)} → {Sample4Shop.Triangles(srcs[label].gameObject)}、夜の光 {PropGlowsC3.AddFor(glows, srcs[label], glow.transform, house)}");
            }
            // 玄関の通路：6棟の分を、版ごとに持つ（ほかの建物の通路は、今のまま）
            var town = scene.GetRootGameObjects().First(g => g.name.StartsWith("海辺の町")).transform; log.Add("ほかの建物の" + Dan2Remains.Entry(town));
            var bs = Block.Where(k => HasPath(k.label)).Select(k => SeasidePlan.Buildings.First(x => x.label == k.label)).ToList(); var lines = bs.Select(b => NewPath(b, srcs[b.label])).ToList();
            log.Add("今の建物の" + SeasidePlace.EntryPaths(root.transform, SeasideBuilder.Folder, bs.Select(SeasidePlan.FrontPath).ToList(), "玄関の通路（今の建物）", "EntryPaths_Block_Old_Mesh")); old.Add(root.transform.Find("玄関の通路（今の建物）").gameObject);
            log.Add("決まった作りの" + SeasidePlace.EntryPaths(root.transform, SeasideBuilder.Folder, lines, "玄関の通路（決まった作り）", "EntryPaths_Block_Kit_Mesh")); neu.Add(root.transform.Find("玄関の通路（決まった作り）").gameObject);
            log.Add($"通路の上の草 {Dan2Remains.CutGrass(scene, q => lines.Any(l => Near(q, l) < 0.2f))}");
            log.Add(Props(scene, air, srcs.all, neu, old, lines));
            var kv = root.AddComponent<KeyVersions>(); kv.title = "町の建物"; kv.key = Key.T; kv.keyLabel = "T";
            kv.versions = new[] { new KeyVersions.Version { label = "決まった作り", show = neu.ToArray() }, new KeyVersions.Version { label = "今の建物", show = old.ToArray() } }; kv.Set(0);
            EditorUtility.SetDirty(kv); EditorUtility.SetDirty(glows);
            log.Add(DetailTrial.BridgeInChain(scene)); log.Add(DetailTrial.GateInChain(scene)); if (scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).All(t => t.name != Dan2Stand.DetailRoot) || scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Any(t => t.name.StartsWith("スタンドの版（"))) log.Add(Dan2Stand.ImportKit() + "\n" + Dan2Stand.PlaceDetail(scene)); log.Add(SeasideTrail.InChain(scene)); log.Add(StadiumSet.InChain(scene)); // 2026-12-24（描き込み その3）：門 5つ・競技場の柵・照明塔の版（StadiumSet）と、：人の橋の PB、東口の門 G2、スタンドの描き込みの版（決まった物）
            return string.Join("\n", log);
        }

        // ---- 足元の小物 ----

        static (Vector3 c, Vector3 h) PropBox(Transform t)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); var he = AirPropsPlace.HalfExtents(src != null ? src.name : t.name); float y = Mathf.Max(he.y, 0.1f);
            return (new Vector3(0, y * 0.5f + 0.02f, 0), new Vector3(Mathf.Max(0.01f, he.x - 0.004f), y * 0.5f, Mathf.Max(0.01f, he.z - 0.004f)));
        }

        /// <summary>建物の形に、当たりの判定を一時的に付ける（使い終わったら消す）。</summary>
        sealed class Colliders : IDisposable
        {
            readonly List<GameObject> made = new List<GameObject>(); public readonly HashSet<Collider> all = new HashSet<Collider>();
            public Colliders(IEnumerable<GameObject> gs)
            {
                foreach (var g in gs) foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || mf.name == "縁の線" || mf.name.StartsWith("板（GPU")) continue;
                        var c = new GameObject("当たり（一時）") { hideFlags = HideFlags.HideAndDontSave }; c.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); c.transform.localScale = mf.transform.lossyScale;
                        var mc = c.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; all.Add(mc); made.Add(c);
                    }
                Physics.SyncTransforms();
            }
            public bool Hit(Vector3 p, Quaternion q, (Vector3 c, Vector3 h) b) => Physics.OverlapBox(p + q * b.c, b.h, q).Any(all.Contains);
            public void Dispose() { foreach (var g in made) Object.DestroyImmediate(g); }
        }

        /// <summary>小物が、玄関の通路（扉の前から道まで。幅 1.28m）にかかるか。</summary>
        static bool OnPath(Vector3 p, Quaternion q, (Vector3 c, Vector3 h) b, List<List<Vector2>> lines)
        {
            Vector2 A(Vector3 v) => new Vector2(v.x, v.z);
            foreach (var l in lines) { var d = l[l.Count - 1] - l[0]; float L = d.magnitude; if (L < 0.05f) continue; d /= L; if (AirPropsPlace.ObbOverlap(A(p), A(q * Vector3.right), new Vector2(b.h.x, b.h.z), (l[0] + l[l.Count - 1]) * 0.5f, d, new Vector2(L * 0.5f, 0.16f), 0f)) return true; }
            return false;
        }

        static bool OnBlock(Vector3 p) => Block.Any(b => SeasidePlan.Buildings.First(x => x.label == b.label).box.Contains(new Vector2(p.x, p.z), 0.5f));

        /// <summary>決まった作りの建物に重なる小物は、その版だけ、いちばん近い空いた所へずらした写しを出す（壁から離す・壁に沿って動かす。1ドットおき、上限 壁から 24・横へ 64）。空きがなければ、その版では出さない。</summary>
        static string Props(UnityEngine.SceneManagement.Scene scene, Transform air, List<GameObject> srcs, List<GameObject> neu, List<GameObject> old, List<List<Vector2>> lines)
        {
            int n = 0, moved = 0, gone = 0; float far = 0f;
            using var col = new Colliders(srcs);
            foreach (Transform group in air.Cast<Transform>().Where(t => t.name.StartsWith("足元の小物")).ToList())
            {
                var ps = group.Cast<Transform>().Where(t => OnBlock(t.position)).ToList(); var taken = ps.Select(t => (t, p: t.position, q: t.rotation, b: PropBox(t))).ToList();
                bool Clear(Transform self, Vector3 p, Quaternion q, (Vector3 c, Vector3 h) b)
                {
                    if (col.Hit(p, q, b)) return false; Vector2 A(Vector3 v) => new Vector2(v.x, v.z);
                    foreach (var o in taken) if (o.t != self && AirPropsPlace.ObbOverlap(A(p), A(q * Vector3.right), new Vector2(b.h.x, b.h.z), A(o.p), A(o.q * Vector3.right), new Vector2(o.b.h.x, o.b.h.z), 0.02f)) return false;
                    foreach (var k in new[] { new Vector3(b.h.x, 0, b.h.z), new Vector3(-b.h.x, 0, b.h.z), new Vector3(b.h.x, 0, -b.h.z), new Vector3(-b.h.x, 0, -b.h.z) }) { var w = p + q * k; if (SeasideGround.RF.At(w.x, w.z) < 0.1f || Mathf.Abs(SeasideGround.TerrainY(w.x, w.z) - p.y) > 0.01f || SeasidePlan.PathDist(new Vector2(w.x, w.z)) < 0f) return false; }
                    return !OnPath(p, q, b, lines);
                }
                foreach (var t in ps)
                {
                    n++; var b = PropBox(t); if (!col.Hit(t.position, t.rotation, b) && !OnPath(t.position, t.rotation, b, lines)) continue;
                    Vector3 outw = -t.forward, side = t.right; Vector3? best = null; float bd = 99f;
                    for (int a = 0; a <= 24; a++) for (int s = -64; s <= 64; s++)
                        {
                            float d = a + Mathf.Abs(s) * 0.5f; if (d >= bd) continue; var p = t.position + outw * (a * Dot) + side * (s * Dot); if (Clear(t, p, t.rotation, b)) { best = p; bd = d; }
                        }
                    old.Add(t.gameObject); if (best == null) { gone++; continue; }
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); var g = (GameObject)PrefabUtility.InstantiatePrefab(src, group); g.name = t.name + PropMark; g.transform.SetPositionAndRotation(best.Value, t.rotation); g.transform.localScale = t.localScale;
                    neu.Add(g); moved++; far = Mathf.Max(far, (best.Value - t.position).magnitude); int i = taken.FindIndex(x => x.t == t); taken[i] = (t, best.Value, t.rotation, b);
                }
            }
            return $"足元の小物：区画の {n} のうち、新しい建物か、新しい玄関の通路に重なる {moved + gone}（ずらした {moved}・いちばん長くて {far * 4:F2}m、空きがなく出さない {gone}）";
        }
        static float Near(Vector2 q, List<Vector2> l) { float best = 99; for (int i = 1; i < l.Count; i++) { var a = l[i - 1]; var ab = l[i] - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-6f) continue; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); best = Mathf.Min(best, (q - (a + ab * t)).magnitude); } return best; }

        // ---- 点検 ----

        static IEnumerable<Vector3> Verts(Transform t) => t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.name != "縁の線" && !f.name.StartsWith("板（GPU")).SelectMany(f => { var m = f.transform.localToWorldMatrix; return f.sharedMesh.vertices.Select(v => m.MultiplyPoint3x4(v)); });

        /// <summary>海辺の町の点検（SeasideChecks）に足す行。</summary>
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var root = Root(scene); if (root == null) { rows.Add(("決まった作りの建物がない", 1, "")); return; }
            var kv = root.GetComponent<KeyVersions>(); int pos = 0, road = 0, path = 0, near = 0, door = 0; var lines = new List<List<Vector2>>(); var dn = new List<string>(); var note = new List<string>(); var nn = new List<string>(); var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include);
            using var srcs = new Sources(l => root.transform.Cast<Transform>().First(t => t.name == l));
            foreach (var (label, kit, _) in Block)
            {
                var o = Old(scene, label); var g = root.transform.Cast<Transform>().First(t => t.name == label); if ((o.position - g.position).magnitude > 1e-4f || Quaternion.Angle(o.rotation, g.rotation) > 0.01f) pos++;
                var b = SeasidePlan.Buildings.First(x => x.label == label); float gy = o.position.y;
                (float road, float path, float near) Min(Transform t)
                {
                    float r = 9, p = 9, q = 9; foreach (var v in Verts(t).Select(v => new Vector2(Mathf.Round(v.x * 64) / 64, Mathf.Round(v.z * 64) / 64)).Distinct())
                    {
                        r = Mathf.Min(r, SeasideGround.RF.At(v.x, v.y)); p = Mathf.Min(p, SeasidePlan.PathDist(v)); foreach (var c in SeasidePlan.Buildings) if (c != b && (c.c - b.c).magnitude < 8f) { var dv = v - c.box.c; q = Mathf.Min(q, Mathf.Max(Mathf.Abs(Vector2.Dot(dv, c.box.ax)) - c.box.hx, Mathf.Abs(Vector2.Dot(dv, c.box.az)) - c.box.hz)); }
                    }
                    return (r, p, q);
                }
                var a0 = Min(o); var a1 = Min(srcs[label]); if (a1.road < 0f && a1.road < a0.road - 0.02f) road++; if (a1.path < 0f && a1.path < a0.path - 0.02f) path++; if (a1.near < 0.05f) near++;
                note.Add($"{kit} 道 {a0.road * 4:F2}→{a1.road * 4:F2}m・人の道 {a0.path * 4:F2}→{a1.path * 4:F2}m"); nn.Add($"{kit} {a1.near * 4:F2}m");
                if (HasPath(label)) { var l = NewPath(b, srcs[label]); lines.Add(l); var c = DoorCenter(srcs[label], b.front); var side = new Vector2(-b.front.y, b.front.x); float off = l == null ? 9f : Mathf.Abs(Vector2.Dot(new Vector2(c.x, c.z) - l[0], side)); if (off > 0.02f || l.Count < 2) door++; var c0 = DoorCenter(o, b.front); dn.Add($"{kit} {Mathf.Abs(Vector2.Dot(new Vector2(c0.x, c0.z) - b.door, side)) * 4:F2}→{off * 4:F2}m"); }
            }
            rows.Add(("決まった作り：決まった作りの建物の位置・向きが、今の建物と違う", pos, $"{Block.Length}棟"));
            rows.Add(("決まった作り：決まった作りの建物が、道（車道・歩道）に新しくかかる", road, string.Join("、", note)));
            rows.Add(("決まった作り：決まった作りの建物が、人の道に新しくかかる", path, "上の行の「人の道」"));
            rows.Add(("決まった作り：決まった作りの建物と、となりの建物の間が 0.2m より狭い", near, string.Join("、", nn)));
            rows.Add(("決まった作り：玄関の通路の中心が、扉の中心から外れる", door, "今の建物→決まった作り：" + string.Join("、", dn)));
            int Kind(string k, bool isNew) => glows.items.Count(i => i.kind == k && i.halo != null && !i.halo.name.Contains("地面") && i.halo.transform.IsChildOf(root.transform) == isNew && Block.Any(b => i.halo.name.EndsWith($"（{b.label}）")));
            int gl = 0; var gn = new List<string>(); foreach (var k in new[] { "店の看板", "店の窓", "玄関の灯り" }) { int a = Kind(k, false), c = Kind(k, true); if (c < a) gl++; gn.Add($"{k} 今 {a}・決まった作り {c}"); }
            rows.Add(("決まった作り：夜の光の板が、今の建物より少ない種類", gl, string.Join("、", gn)));
            int hit = 0, np = 0; using (var col = new Colliders(srcs.all))
                foreach (var gr in scene.GetRootGameObjects().First(g => g.name.StartsWith("空気感")).transform.Cast<Transform>().Where(t => t.name.StartsWith("足元の小物"))) foreach (Transform t in gr) if (OnBlock(t.position) && !kv.versions[1].show.Contains(t.gameObject)) { np++; if (col.Hit(t.position, t.rotation, PropBox(t)) || OnPath(t.position, t.rotation, PropBox(t), lines)) hit++; }
            rows.Add(("決まった作り：足元の小物が、決まった作りの建物か、その玄関の通路に重なる", hit, $"S1・S2 の {np}"));
            // 2026-12-23（その3）：家のまわりの物（車・物置・花壇・生け垣・柵）、設備、道ばたの車、木の幹に、今の建物は重ならず、決まった作りの建物だけが重なる物
            int yard = 0, yn = 0; var yl = new List<string>(); using (var neu = new Colliders(srcs.all)) using (var was = new Colliders(Block.Select(k => Old(scene, k.label).gameObject)))
                foreach (var gr in scene.GetRootGameObjects().Where(g => g.name.StartsWith("住宅のまわり") || g.name == "設備" || g.name == "車" || g.name == "自然物")) foreach (Transform t in gr.transform)
                    {
                        if (!Block.Any(k => (SeasidePlan.Buildings.First(x => x.label == k.label).box.c - new Vector2(t.position.x, t.position.z)).sqrMagnitude < 25f)) continue; yn++;
                        foreach (var mf in t.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null && f.name != "縁の線" && !f.name.StartsWith("板（GPU")))
                        {
                            var bd = mf.sharedMesh.bounds; var sc = mf.transform.lossyScale; bool tree = gr.name == "自然物"; var c = tree ? new Vector3(0f, 0.4f, 0f) : Vector3.Scale(bd.center, sc); var h = tree ? new Vector3(0.06f, 0.3f, 0.06f) : Vector3.Max(Vector3.Scale(bd.extents, sc) - Vector3.one * 0.005f, Vector3.one * 0.002f); // 木は幹だけ
                            if (neu.Hit(mf.transform.position, mf.transform.rotation, (c, h)) && !was.Hit(mf.transform.position, mf.transform.rotation, (c, h))) { yard++; yl.Add(t.name); break; }
                        }
                    }
            rows.Add(("決まった作り：家のまわりの物・設備・車・木の幹に、新しく重なる", yard, $"近くの {yn}" + string.Concat(yl.Select(q => "、" + q))));
            int md = 0; var mn = new List<string>(); var done = new HashSet<string>(); foreach (var (label, kit, _) in Block)
            {
                var g = root.transform.Cast<Transform>().First(t => t.name == label); if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g.gameObject) != BuildingMerge.PrefabPath(kit)) { md++; mn.Add(kit + " まとめた版ではない"); continue; }
                if (!done.Add(kit)) continue; int d = BuildingMerge.Diff(kit, out var dn2); md += d; mn.Add(dn2);
            }
            rows.Add(("決まった作り：まとめた版の三角形（位置・向き・色・影）が、まとめる前と違う", md, string.Join("、", mn)));
            rows.Add(("決まった作り：切り替え（キー T）の中身がない", kv.versions.Sum(v => v.show.Count(g => g == null)) + (kv.versions.Length == 2 && kv.key == Key.T ? 0 : 1), $"決まった作り {kv.versions[0].show.Length}・今の建物 {kv.versions[1].show.Length}、今は「{kv.Label}」"));
        }
    }
}
