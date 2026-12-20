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
    /// 2026-12-11（指示：海辺の町 段2）：新しい建物と設備を、段1b の置き場に置く。
    /// - 建物（商店 S08・集会所 S09・料金所 S13・森の小屋 S14・農具小屋 S19・灯台 S20 と付属の建物・駐車場のトイレ）は、SeasidePlan.Buildings に足す
    ///   （今の建物と同じく、足元の平らな面・入口の通路・草・足元の小物・点検に乗る）。東岸の住宅は、木造の住宅 8棟に入れ替える。
    /// - 競技場（Dan2Stadium）、料金所と駐車場の設備、森の小屋の前、農具小屋と畑、灯台のまわり、集会所の旗竿、東岸の住宅の庭は、Build で置く。
    /// - 位置の切り替え（競技場 4か所）と、人物の目線（競技場）を足す。
    /// </summary>
    public static class Dan2Place
    {
        public static readonly string[] BuiltSites = { "S08", "S09", "S13", "S14", "S19", "S20" };
        public static string[] EastHouses => Dan2Buildings.WoodHouses.Select(h => h.name).ToArray();
        public static bool Ready => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Sea2_Lighthouse.prefab") != null;

        static Vector2 Site(string id) => SeasidePlan.V(SeasidePlan.L.SiteOf(id).pos);
        /// <summary>★灯台：つめた形では、岬の印（S20）が砂浜の上（地面は海面の高さ）だったので、陸の平らな所（海抜 3.2m）へ 7.2マス寄せる。</summary>
        public static readonly Vector2 LighthouseShift = new Vector2(1.46f, 7.02f);
        /// <summary>★駐車場のトイレ：駐車場（S11）の南の外（敷地の重なりを避ける）。足元の平らな面は SeasideElevation（駐車場のトイレの敷地）。</summary>
        public static Vector2 ToiletC { get { var s = SeasidePlan.L.SiteOf("S11"); return SeasidePlan.V(s.pos) + new Vector2(2.0f, -(float)s.sz * 0.5f - 1.1f); } }
        static Vector2 Toward(Vector2 from, Vector2 to) { var d = to - from; return d.sqrMagnitude < 1e-6f ? Vector2.down : d.normalized; }
        /// <summary>いちばん近い道の点（中心線）。</summary>
        static Vector2 NearestRoad(Vector2 q)
        {
            var B = SeasidePlan.B; Vector2 best = q; float bd = float.MaxValue;
            for (int k = 0; k < B.polys.Count; k++) { var p = B.polys[k]; float s = SeasidePlan.Project(p, q); var r = p.At(s); float d = (r - q).sqrMagnitude; if (d < bd) { bd = d; best = r; } }
            return best;
        }
        /// <summary>向きを 90°ごとにそろえる（★建物は東西南北のどれかを向く）。</summary>
        static Vector2 Snap(Vector2 d) => Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0) : new Vector2(0, Mathf.Sign(d.y));

        /// <summary>SeasidePlan.PlanBuildings から呼ぶ：段2の建物の、置き場と向き（label, prefab, kind, 中心, 表の向き, 入口の通路の先）。</summary>
        public static List<(string label, string prefab, string kind, Vector2 c, Vector2 front, Vector2 access)> Sites()
        {
            var res = new List<(string, string, string, Vector2, Vector2, Vector2)>();
            var plaza = Site("S07");
            void Add(string label, string pf, string kind, Vector2 c, Vector2 front, Vector2? access = null) => res.Add((label, pf, kind, c, front, access ?? c + front * 3f));
            { var c = Site("S08"); Add("商店（噴水広場の北。広場を向く）", "Sea2_Shop", "店", c, Snap(Toward(c, plaza)), plaza); }
            { var c = Site("S09"); Add("集会所（噴水広場の南。広場を向く）", "Sea2_Hall", "集会所", c, Snap(Toward(c, plaza)), plaza); }
            { var c = Site("S13"); var r = NearestRoad(c); Add("料金所（登山口の駐車場の入口）", "Sea2_TollBooth", "料金所", c, Snap(Toward(c, r)), r); }
            { var c = Site("S14"); var park = Site("S11"); Add("森の小屋", "Sea2_Cabin", "森の小屋", c, Snap(Toward(c, park)), park); }
            { var c = Site("S19"); var field = Site("S18"); Add("農具小屋（共同畑の北）", "Sea2_FarmShed", "農具小屋", c, Snap(Toward(c, field)), NearestRoad(c)); }
            { var c = Site("S20") + LighthouseShift; var r = NearestRoad(c); var f = Snap(Toward(c, r)); Add("灯台（河口の西の岬）", "Sea2_Lighthouse", "灯台", c, f, r);
              var side = new Vector2(-f.y, f.x); Add("灯台の付属の建物", "Sea2_LighthouseAnnex", "灯台", c + side * 2.4f + f * 0.2f, f, r); }
            { var s = SeasidePlan.L.SiteOf("S11"); var pc = SeasidePlan.V(s.pos); float hx = (float)s.sx * 0.5f, hz = (float)s.sz * 0.5f;
              var c = ToiletC; Add("駐車場のトイレ（登山口。駐車場の南）", "Sea2_Toilet", "トイレ", c, new Vector2(0, 1), pc); }
            return res;
        }

        // ================= 置く =================
        public static string Build(UnityEngine.SceneManagement.Scene scene, Transform root)
        {
            var m = Dan2Buildings.Mats(); var log = new List<string>();
            var top = new GameObject("段2の設備（2026-12-11）"); top.transform.SetParent(root, false);
            log.Add(Dan2Stadium.Build(top.transform, m));
            Transform Put(string pf, string label, Vector2 p, float yaw, float dy = 0f, Transform parent = null)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); if (src == null) return null;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, parent ?? top.transform); g.name = label;
                g.transform.SetPositionAndRotation(new Vector3(p.x, SeasidePlan.Hg(p.x, p.y) + dy, p.y), Quaternion.Euler(0, yaw, 0)); return g.transform;
            }
            float Yaw(Vector2 f) => Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg; // 表（-Z の面）が f を向く物は、Yaw(-f)
            Dictionary<string, SeasidePlan.Bldg> B = SeasidePlan.Buildings.Where(b => b.prefab.StartsWith("Sea2_")).GroupBy(b => b.prefab).ToDictionary(g => g.Key, g => g.First());
            int n = 0;
            // ---- 料金所：遮断機（柱と棒は別の物）・料金の板・止まれの線 ----
            if (B.TryGetValue("Sea2_TollBooth", out var tb))
            {
                var f = tb.front; var side = new Vector2(-f.y, f.x); var p = tb.c + f * 0.7f;
                var post = Put("Sea2_BarrierPost", "遮断機の柱", p + side * 0.55f, Yaw(side));
                Put("Sea2_BarrierArm", "遮断機の棒（段4で動かす）", p + side * 0.55f, Yaw(side) - 90f, 0f, post != null ? post.parent : null);
                Put("Sea2_FeeBoard", "料金の板", tb.c + f * 0.2f - side * 0.55f, Yaw(-f));
                var k = new Dan2Kit(AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_RoadPaint.mat") ?? m.white);
                var rr = NearestRoad(tb.c); // ★道の上（料金所の前の車線を横切る）。道の面に沿って 10に分ける
                for (int i = 0; i < 10; i++) { var a = rr + f * (-0.45f + 0.09f * i); var b = rr + f * (-0.45f + 0.09f * (i + 1)); var mid = (a + b) * 0.5f; k.Strip(0, a, b, 0.09f, SeasidePlan.Hr(mid.x, mid.y) + SeasideGround.RoadY + 0.004f); } // 車道の面（道の高さ −3cm）＋白線の 4mm
                Save(top.transform, k, "白線（止まれの線・料金所）", $"{SeasideBuilder.Folder}/Dan2_StopLine_Mesh.asset", false); n += 4;
            }
            // ---- 駐車場の設備：案内の地図・自動販売機・ごみ箱・車止め・街灯・森の入口の門と道しるべ ----
            {
                var s = SeasidePlan.L.SiteOf("S11"); var pc = SeasidePlan.V(s.pos); float hx = (float)s.sx * 0.5f, hz = (float)s.sz * 0.5f;
                Put("Sea2_MapSign", "案内の地図の看板（森の入口）", pc + new Vector2(-hx + 1.6f, hz - 0.35f), 180f);
                Put("Vending01_C3", "自動販売機（駐車場）", pc + new Vector2(hx - 1.9f, hz - 0.45f), 180f);
                foreach (var dx in new[] { -2.4f, -2.1f }) Put("TrashBin01_C3", "ごみ箱（駐車場）", pc + new Vector2(hx + dx, hz - 0.35f), 180f);
                for (int i = 0; i < 6; i++) Put("Sea2_WheelStop", "車止め", pc + new Vector2(-hx + 2.6f + i * 0.75f, -hz + 0.45f), 0f, 0.002f);
                Put("StreetLamp01_C3", "街灯（駐車場）", pc + new Vector2(0f, hz - 0.3f), 180f);
                Put("Sea2_ForestGate", "森の入口の木の門", pc + new Vector2(-hx + 3.4f, hz + 0.6f), 0f);
                Put("Sea2_Signpost", "道しるべ（森の入口）", pc + new Vector2(-hx + 4.4f, hz + 0.9f), 0f);
                n += 12;
            }
            // ---- 森の小屋の前：机とベンチ、焚き火の石の輪（火は段3）。まわりの木は、小屋の敷地だけ空ける（下の ClearTrees） ----
            if (B.TryGetValue("Sea2_Cabin", out var cb))
            {
                var f = cb.front; var side = new Vector2(-f.y, f.x);
                Put("Sea2_PicnicTable", "机とベンチ（森の小屋の前）", cb.c + f * 1.75f + side * 0.9f, Yaw(side));
                Put("Sea2_FireRing", "焚き火の場所（石の輪。火は段3）", cb.c + f * 2.6f - side * 0.5f, 0f, 0.002f);
                n += 2;
            }
            // ---- 農具小屋：手押し車・水のタンク・堆肥の囲い ----
            if (B.TryGetValue("Sea2_FarmShed", out var fs))
            {
                var f = fs.front; var side = new Vector2(-f.y, f.x);
                Put("Sea2_Wheelbarrow", "手押し車", fs.c + f * 0.95f + side * 0.55f, Yaw(side) + 20f);
                Put("Sea2_WaterTank", "水のタンク", fs.c + side * 1.05f, 0f);
                Put("Sea2_Compost", "堆肥の囲い", fs.c - side * 1.35f + f * 0.1f, Yaw(side));
                n += 3;
            }
            // ---- 集会所：旗竿（自転車置き場・掲示板・ベンチは、建物の付属） ----
            if (B.TryGetValue("Sea2_Hall", out var hl)) { var side = new Vector2(-hl.front.y, hl.front.x); Put("Sea2_Flagpole", "旗竿（集会所）", hl.c + hl.front * 1.25f + side * 1.2f, Yaw(side)); n++; }
            // ---- 灯台：光の輪を夜だけに（街灯の光に足す）、まわりの柵 ----
            var lhHalos = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == "光の輪（灯室）").Cast<Renderer>().ToList();
            Dan2Stadium.AddHalos(lhHalos);
            if (B.TryGetValue("Sea2_Lighthouse", out var lh))
            {
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI * 2f / 12f; if (Vector2.Dot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), lh.front) > 0.85f) continue; var p = lh.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.3f; Put("Fence01_075_C3", "灯台の柵", p, a * Mathf.Rad2Deg * -1f); }
                n += 12;
            }
            log.Add($"設備 {n}（料金所・駐車場・森の小屋・農具小屋・集会所・灯台）");
            log.Add(Fields(top.transform, m));
            log.Add(Lots(top.transform, m, Put));
            log.Add(Views(scene));
            log.Add(People(top.transform));
            log.Add(Dan2Finish.Place(top.transform)); // 2026-12-18 陸上競技場その1：フィニッシュ一式（周回板と鐘・ポスト・本部席。キー 0 で出す・消す）
            log.Add(Dan2HighJump.Place(top.transform)); // 2026-12-19 陸上競技場その2：高跳びの一式（マット・支柱・バー）。その2b から、助走面とキー ^ の切り替えは外した（半円がぜんぶ舗装。段2のマットは出ない状態で残す）
            log.Add(Dan2Stadium.AddViews2c()); // 2026-12-19 陸上競技場その2c：位置の切り替え N に、走幅跳（北の直線の外）と 1500m のスタートの近景を足す（高跳びの次）
            log.Add(Dan2WaitArea.Place(top.transform)); // 2026-12-19 陸上競技場その3：競技場の中の道（門から待機所と走路へ・南口から本部テントの横へ）と、待機所（テント・机・椅子・荷物・水筒）。位置の切り替え N に待機所を足す
            log.Add(Dan2EastSide.Place(top.transform)); // 2026-12-20 陸上競技場その3c-2：東側（穴の地面・学校の柵の東・北・西の辺・正門）。北側のつなぎより先に（南の辺の柵の東の端が、穴の地面に立つ）
            log.Add(Dan2NorthLink.Place(top.transform)); // 2026-12-19 陸上競技場その3c-1：北側のつなぎ（地面・階段・坂・壁・手すり・門・学校の柵・校内の道）。地形の穴・敷地の印・草・木は、それぞれを作る所で外す
            log.Add(Dan2NorthLink.AddViews());
            log.Add(Dan2EastSide.AddViews());
            log.Add(Dan2Stand.PlaceInChain(scene)); // 2026-12-20 陸上競技場その4b：スタンドの全体（区画 9）・裏の道・用具庫への道。見る位置 32〜36 と、3つを足す
            log.Add(Dan2Ground5.PlaceInChain(scene)); // 2026-12-20 陸上競技場その5：芝・走路の新しい絵、内側の縁石と排水のふた、第1レーンの擦れ、芝の試しのシェーダー（その5b：地面は 後＋シェーダーだけ・キー ^ はなし）。見る位置 40
            log.Add(Dan2TurfBlades.PlaceInChain(scene)); // 2026-12-20 陸上競技場その5b：芝の上の、風で揺れる低い草の板（その6 A：低い板とやや高い板を混ぜた 1つの版）。見る位置 41（芝の上の目線）
            log.Add(Dan2Practice.PlaceInChain(scene)); // 2026-12-20 陸上競技場その6：放課後の練習の風景（走る仮の人物 6・立つ人 8・練習の小物。キー ^）。見る位置 42〜44
            log.Add(SeasideAoSetup.Attach(scene)); // 2026-12-19：画面の陰影の効果 S1（海辺の町だけ。標準の設定の写しを、再生の始めに当てる）
            log.Add(ClearS2(scene, top.transform));
            return string.Join("\n", log);
        }

        /// <summary>足元の小物（S2。先に置かれる）のうち、段2の設備（郵便受け・薪の山・机 など）と重なる物を外す。</summary>
        static string ClearS2(UnityEngine.SceneManagement.Scene scene, Transform top)
        {
            var air = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("空気感")); var s2 = air != null ? air.transform.Find("足元の小物 S2") : null; if (s2 == null) return "足元の小物：なし";
            var boxes = new List<Bounds>(); foreach (Transform t in top) foreach (var r in t.GetComponentsInChildren<Renderer>()) { var b = r.bounds; if (b.size.x > 8 || b.size.z > 8) continue; b.Expand(new Vector3(0.3f, 10f, 0.3f)); boxes.Add(b); }
            var lhs = SeasidePlan.Buildings.Where(b => b.kind == "灯台").Select(b => b.c).ToList(); // ★灯台のまわり（岬の上）には、物干しなどの生活の小物を置かない
            int n = 0; foreach (var t in s2.Cast<Transform>().ToList()) if (boxes.Any(b => b.Contains(t.position)) || lhs.Any(c => Vector2.Distance(c, new Vector2(t.position.x, t.position.z)) < 3.5f)) { Object.DestroyImmediate(t.gameObject); n++; }
            return $"段2の設備と重なる足元の小物を外した：{n}";
        }

        // ================= F. 共同畑：畝と作物の列（板）、支柱、水場 =================
        static string Fields(Transform parent, Dan2Buildings.M m)
        {
            var s = SeasidePlan.L.SiteOf("S18"); var c = SeasidePlan.V(s.pos); float hx = (float)s.sx * 0.5f - 0.6f, hz = (float)s.sz * 0.5f - 0.6f;
            var soil = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Soil.mat") ?? SeaTownBuilder.Mat(SeaTownBuilder.Cls.ForestSoil);
            var k = new Dan2Kit(soil); var cards = new List<(Vector3 p, int mat, Vector2 size, bool mirror)>(); int rows = 0;
            var rng = new System.Random(20261211);
            for (float z = -hz; z <= hz; z += 0.375f, rows++)
            {
                // 畝（低い土の盛り上がり）
                var a = c + new Vector2(-hx, z); var b = c + new Vector2(hx, z); float y = SeasidePlan.Hg(c.x, c.y);
                k.Beam(0, new Vector3(a.x, y + 0.006f, a.y), new Vector3(b.x, y + 0.006f, b.y), 0.16f, 0.03f);
                int kind = (rows / 4) % 3; // 4列ずつ、キャベツ・レタス／トマト／空き（耕した土だけ）
                if (kind == 2) continue;
                for (float x = -hx + 0.2f; x < hx - 0.2f; x += kind == 0 ? 0.5f : 0.34f)
                {
                    var q = c + new Vector2(x + (float)(rng.NextDouble() - 0.5) * 0.04f, z);
                    cards.Add((new Vector3(q.x, SeasidePlan.Hg(q.x, q.y) + 0.02f, q.y), kind, kind == 0 ? new Vector2(0.5f, 0.125f) : new Vector2(0.3125f, 0.5f), rng.Next(2) == 1));
                }
            }
            Save(parent, k, "共同畑の畝", $"{SeasideBuilder.Folder}/Dan2_Ridges_Mesh.asset");
            // 作物の板（草と同じ、縦軸のまわりだけカメラを向く板。根元が下端）。区画ごと（4マス角）
            int total = 0; var rootGo = new GameObject("共同畑の作物（板）"); rootGo.transform.SetParent(parent, false);
            foreach (var g in cards.GroupBy(t => (Mathf.FloorToInt(t.p.x / 4f), Mathf.FloorToInt(t.p.z / 4f))))
            {
                var list = g.ToList(); var origin = new Vector3((g.Key.Item1 + 0.5f) * 4f, list.Min(t => t.p.y), (g.Key.Item2 + 0.5f) * 4f);
                var go = new GameObject($"作物の区画 {g.Key.Item1},{g.Key.Item2}"); go.transform.SetParent(rootGo.transform, false); go.transform.position = origin;
                var used = list.Select(t => t.mat).Distinct().OrderBy(x => x).ToList(); var bc = new List<PixelBillboards.Card>(); var mn = Vector3.positiveInfinity; var mx = Vector3.negativeInfinity;
                foreach (var t in list)
                {
                    var local = t.p - origin; float u0 = t.mirror ? 1 : 0, u1 = t.mirror ? 0 : 1;
                    bc.Add(new PixelBillboards.Card { position = local, size = t.size, uvRect = new Vector4(u0, 0, u1, 1), normal = Vector3.up, material = used.IndexOf(t.mat), phase = Mathf.Repeat(t.p.x * 0.37f + t.p.z * 0.61f, 1f) });
                    mn = Vector3.Min(mn, local - new Vector3(t.size.x, 0, t.size.x)); mx = Vector3.Max(mx, local + new Vector3(t.size.x, t.size.y, t.size.x));
                }
                var bb = go.AddComponent<PixelBillboards>(); bb.facing = PixelBillboards.FacingMode.VerticalAxis; bb.pivot = PixelBillboards.PivotMode.Bottom; bb.cards = bc;
                bb.materials = used.Select(x => x == 0 ? m.crops : m.tomato).ToArray(); bb.drawWithRenderer = false; bb.castShadows = ShadowCastingMode.On; bb.receiveShadows = true;
                bb.depthBulge = 0.6f; bb.grid = 4; bb.hideBelowPixelsPerUnit = SeasideGrass.HidePpu; bb.windSwayDots = 0; bb.windGroupDots = 0; bb.windAmplitudeDots = 0;
                bb.localBounds = new Bounds((mn + mx) * 0.5f, mx - mn + Vector3.one * 0.1f); total += bc.Count;
            }
            // 水場（畑の南西の角）
            var tap = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Sea2_WaterTap.prefab");
            if (tap != null) { var g = (GameObject)PrefabUtility.InstantiatePrefab(tap, parent); g.name = "畑の水場"; var p = c + new Vector2(-hx - 0.35f, -hz - 0.35f); g.transform.SetPositionAndRotation(new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y), Quaternion.identity); }
            return $"共同畑：畝 {rows}列、作物の板 {total}枚（キャベツとレタス・トマト）、水場";
        }

        // ================= C. 東岸の住宅の庭：郵便受け・薪の山・菜園。増設の候補に「売地」の板（★） =================
        delegate Transform PutFn(string pf, string label, Vector2 p, float yaw, float dy = 0f, Transform parent = null);
        static string Lots(Transform parent, Dan2Buildings.M m, PutFn put)
        {
            int n = 0;
            foreach (var b in SeasidePlan.Buildings.Where(x => x.prefab.StartsWith("Sea2_Cottage") || x.prefab.StartsWith("Sea2_Farmhouse")))
            {
                var f = b.front; var side = new Vector2(-f.y, f.x);
                var path = SeasidePlan.FrontPath(b); var gateP = path != null && path.Count > 1 ? path[path.Count - 1] : b.door + f * 1.2f;
                put("Sea2_Mailbox", "郵便受け", gateP + side * 0.35f - f * 0.15f, Mathf.Atan2(-f.x, -f.y) * Mathf.Rad2Deg);
                put("Sea2_Woodpile", "薪の山", b.c - side * (b.box.hx + 0.3f) - f * 0.2f, Mathf.Atan2(side.x, side.y) * Mathf.Rad2Deg);
                n += 2;
            }
            foreach (var id in new[] { "F01", "F02", "F03", "F04" })
            {
                var lot = SeasidePlan.L.Lots.FirstOrDefault(l => l.id == id); if (lot == null) continue;
                var c = SeasidePlan.V(lot.center); var r = NearestRoad(c); var f = (r - c).normalized; put("Sea2_FeeBoard", "売地の板（★）", c + f * ((float)lot.sz * 0.5f - 0.4f), Mathf.Atan2(-f.x, -f.y) * Mathf.Rad2Deg); n++;
            }
            return $"東岸の住宅の庭：郵便受け・薪の山 {n}";
        }

        // ================= 位置の切り替え（競技場）と、人物の目線 =================
        public static string Views(UnityEngine.SceneManagement.Scene scene)
        {
            var v = Object.FindFirstObjectByType<NewTownViews>(); if (v == null) return "NewTownViews がない";
            var c = Dan2Stadium.C; float y = Dan2Stadium.Y0, h = Dan2Stadium.HalfS; float zHome = c.y - (Dan2Stadium.InnerR + 2f * Dan2Stadium.Lane);
            var extra = new List<LookView>
            {
                new LookView { name = "（N）競技場：直線を真横から", focus = new Vector3(c.x + 2f, y + 0.25f, zHome), yaw = 180f, pitch = 8f, distance = 4.5f, fov = 30f }, // フィールドの側から、南の直線（向こうにスタンド）
                new LookView { name = "（N）競技場：スタートの後ろから", focus = new Vector3(c.x + h - 25f + 3f, y + 0.25f, zHome), yaw = 90f, pitch = 10f, distance = 4f, fov = 30f },
                new LookView { name = "（N）競技場：スタンドから", focus = new Vector3(c.x + 3f, y - 0.03f, c.y - 8.95f), yaw = 0f, pitch = 15f, distance = 3f, fov = 40f }, // いちばん上の段の席から
                new LookView { name = "（N）競技場：曲走路の外から", focus = new Vector3(c.x + h + 4f, y + 0.2f, c.y), yaw = 270f, pitch = 12f, distance = 9f, fov = 30f },
            };
            v.views = v.views.Where(x => !x.name.StartsWith("（N）競技場：")).Concat(extra).ToArray(); // 前に足した物だけ外す（「F5 学校と競技場の前」は残す）
            v.targets = new Transform[v.views.Length]; v.defaultDof = Enumerable.Repeat(PersonDof.なし, v.views.Length).ToArray(); v.dof = PersonDof.なし; v.view = -1; EditorUtility.SetDirty(v); NewTownC3.NoDofAtStart(); // 2026-12-11：ボケは、なしが標準（本人の決定。再生の始めも、なし）
            var pe = Object.FindFirstObjectByType<PersonEyeViews>();
            if (pe != null)
            {
                var pts = pe.points.Where(p => !p.name.StartsWith("競技場（")).ToList();
                var e = new Vector3(c.x + h - 10f, y + SeasidePersonEye.Eye, c.y - Dan2Stadium.ROut - 0.15f);
                pts.Add(new PersonEyeViews.Point { name = "競技場（走路の外から、直線を見る）", eye = e, yaw = 315f, pitch = -2f });
                pe.points = pts.ToArray(); EditorUtility.SetDirty(pe);
            }
            return $"位置の切り替え {v.views.Length}（競技場 4 を足した）、人物の目線 {(pe != null ? pe.points.Length : 0)}";
        }

        /// <summary>確かめ用の人物（走路に 3人、スタンドに 1人。今ある人物。立っている姿）。</summary>
        static string People(Transform parent)
        {
            string[] who = { "Person_Man_A", "Person_Woman_A", "Person_Child_A", "Person_Man_B" };
            var c = Dan2Stadium.C; float y = Dan2Stadium.Y0, h = Dan2Stadium.HalfS; int n = 0;
            var root = new GameObject("競技場の人物（確かめ用）"); root.transform.SetParent(parent, false);
            void P(string pf, Vector2 p, float yaw, float dy)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); if (src == null) return;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); g.name = "人物（競技場）"; g.transform.SetPositionAndRotation(new Vector3(p.x, y + dy, p.y), Quaternion.Euler(0, yaw, 0)); n++;
            }
            for (int ln = 1; ln <= 3; ln++) P(who[ln - 1], new Vector2(c.x + h - 3.2f + ln * 0.45f, c.y - (Dan2Stadium.InnerR + (ln - 0.5f) * Dan2Stadium.Lane)), 90f, 0.006f); // フィニッシュの手前（白線・番号と一緒に写る）
            P(who[3], new Vector2(c.x + 2f, c.y - Dan2Stadium.ROut - 0.75f - 0.6f), 0f, 0.25f + 0.2f);
            return $"競技場の人物 {n}";
        }

        static void Save(Transform parent, Dan2Kit k, string name, string path, bool shadows = true)
        {
            var used = k.b.KeepUsed(k.mats); var mesh = k.Save(path);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
