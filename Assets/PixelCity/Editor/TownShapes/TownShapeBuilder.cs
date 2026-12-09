using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 街の形の候補（塊C）を作る。候補ごとの道路・広場・区域は TownShapeLayouts、ここは共通の作り方。
    /// - シーン：GraphicsLab の複製から（光・画面効果・カメラ・風は標準のまま）。庭の物は外す（StandardTownBuilder と同じ）。Scenes/Candidates/TownShape_T1〜T3.unity。
    /// - 地面：芝生は 1/4 マスの升を、道路の帯（歩道のまん中まで）を除いて並べる（行ごとにまとめる）。車道は縁石の高さ（4ドット）だけ低い。
    ///   車道の帯の絵は、世界の位置で貼る（曲がった道でも引き伸ばさない）。歩道・縁石は、道に沿った長さで貼る（絵が道の向きに沿う。継ぎ目でずれない）。
    ///   交差点は、車道の円と、そのまわりの縁石と歩道の輪（入ってくる道の所は切る）。行き止まりも同じ（回れる円）。
    /// - 建物：今ある32棟（StandardTown と同じ一覧）。道に面して並べ、入口を道へ向ける。区域（商業・工場・住宅）は候補ごと。カフェは候補ごとに決めた角か広場の前。
    /// - 自然物と設備：街灯・街路樹は道に沿って、生け垣と庭木は住宅のまわり、公園と広場に木とベンチ。数は StandardTown と同じくらい。車と人物は置くだけ。
    /// 乱数の種は候補ごとに固定。メニュー「PixelCity > 街の形の候補 > T1・T2・T3 を作り直す」。
    /// </summary>
    public static class TownShapeBuilder
    {
        const string SourceScene = "Assets/PixelCity/Scenes/GraphicsLab.unity";
        static readonly string[] RemoveRoots = { "LabGround", "LabDecor", "Tree01", "植え込み", "House01" };
        const string ModelFolder = PixelAssetUtil.ModelFolder + "/TownShapes";
        const string PrefabFolder = PixelAssetUtil.PrefabFolder + "/TownShapes";
        const float RoadY = -0.03125f, WalkY = 0.002f, RingY = 0.0035f, PlazaY = 0.005f, PaintY = RoadY + 0.004f, DiscY = RoadY + 0.0015f;
        const float Dot = 1f / 128f;

        public static readonly TownShapeLayout[] All = { new TownShapeT1(), new TownShapeT2(), new TownShapeT3() };

        [MenuItem("PixelCity/街の形の候補/T1・T2・T3 を作り直す")]
        static void Menu()
        {
            if (!EditorUtility.DisplayDialog("街の形の候補を作り直す", "Scenes/Candidates/TownShape_T1〜T3 を、GraphicsLab の複製から作り直します。", "作り直す", "やめる")) return;
            foreach (var L in All) Debug.Log("[PixelCity] " + Build(L));
        }

        // ---- 道路の形 ----
        public class Built
        {
            public TownShapeLayout L; public List<ShapePoly> polys = new List<ShapePoly>(); public float[] radius; public int[] degree;
            public float[] cut0, cut1; // 帯の始まりと終わり（交差点の円の分を除く）
            public ShapeField field; public List<(ShapeOBB box, string label, string prefab, ShapeZone zone)> buildings = new List<(ShapeOBB, string, string, ShapeZone)>();
            public List<NaturePlacement> props = new List<NaturePlacement>(), nature = new List<NaturePlacement>(), cars = new List<NaturePlacement>(), people = new List<NaturePlacement>();
            public Vector3 cafeFront; public float cafeYaw; public System.Random rng;
            public Dictionary<int, ShapeJunction> junctions = new Dictionary<int, ShapeJunction>(); // 2026-12-08 塊D
            public List<(int node, int k, bool atA)> deadEnds = new List<(int, int, bool)>(); public List<TownShapeOutskirts.Lot> lots; // 2026-12-09 塊C
        }

        /// <summary>2026-12-08 塊E：シーンを作らずに、道路・交差点・建物・設備の配置だけを求める（街の暮らしの定義を書き出すため。乱数の使い方は Build と同じ）。</summary>
        public static Built PrepareForLife(TownShapeLayout L)
        {
            var B = Prepare(L);
            B.field = new ShapeField(0f, 0f, L.W, L.H, 0.125f);
            FillField(B, B.field);
            var log = new List<string>();
            if (L.Junctions) PlaceBuildingsPacked(B, log); else PlaceBuildings(B, log);
            PlaceProps(B, log);
            return B;
        }

        static Built Prepare(TownShapeLayout L)
        {
            L.nodes.Clear(); L.roads.Clear(); L.areas.Clear(); L.busStops.Clear(); L.eyeViews.Clear(); L.frontage.Clear();
            L.Define();
            var B = new Built { L = L, rng = new System.Random(L.Seed) };
            int n = L.nodes.Count;
            B.degree = new int[n]; B.radius = new float[n];
            foreach (var r in L.roads) { B.degree[r.a]++; B.degree[r.b]++; }
            for (int i = 0; i < n; i++)
            {
                if (L.nodes[i].edge) { B.radius[i] = 0f; continue; }
                if (L.StraightDeadEnds && B.degree[i] <= 1) { B.radius[i] = 0f; continue; } // 2026-12-09 塊C：行き止まりは円にしない
                float h = L.roads.Where(r => r.a == i || r.b == i).Select(r => r.HalfLane).DefaultIfEmpty(1f).Max();
                B.radius[i] = B.degree[i] <= 1 ? h + 0.5f : h + 0.375f;
            }
            B.cut0 = new float[L.roads.Count]; B.cut1 = new float[L.roads.Count];
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k];
                var pts = new List<Vector2>(r.pts);
                // マップの端の道は、外へ 18 マス延ばす（俯瞰で、道が端で切れて見えないように）
                float ext = L.StraightDeadEnds ? 26f : 18f; // 2026-12-09 塊C：T2c は芝生の升の外（マップ ±20）まで延ばす（18 では、道の先の芝生が丸く欠け、暗い円に見えた）
                if (L.nodes[r.a].edge) pts.Insert(0, pts[0] + (pts[0] - pts[1]).normalized * ext);
                if (L.nodes[r.b].edge) pts.Add(pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]).normalized * ext);
                var poly = new ShapePoly(pts);
                B.polys.Add(poly);
                float h = r.HalfLane;
                float Cut(int node) => B.radius[node] > 0f ? Mathf.Sqrt(Mathf.Max(0f, B.radius[node] * B.radius[node] - h * h)) - 0.02f : 0f;
                B.cut0[k] = Cut(r.a); B.cut1[k] = poly.Length - Cut(r.b);
            }
            // 2026-12-08 塊D：交差点（腕が2本以上）は円にせず、車道の縁どうしをつなぐ形（ShapeJunction）。腕の帯は、角の丸みが終わる所から始める。行き止まりは円のまま
            if (L.Junctions)
                for (int i = 0; i < n; i++)
                {
                    if (L.nodes[i].edge || B.degree[i] < 2) continue;
                    var J = ShapeJunction.Make(B, i);
                    B.junctions[i] = J;
                    foreach (var a in J.arms) { if (a.atA) B.cut0[a.k] = a.cut; else B.cut1[a.k] = B.polys[a.k].Length - a.cut; }
                    B.radius[i] = J.arms.Max(a => a.cut);
                }
            // 2026-12-09 塊C：まっすぐ終える行き止まりと、外周の畑・空き地
            if (L.StraightDeadEnds)
                for (int k = 0; k < L.roads.Count; k++)
                    foreach (bool atA in new[] { true, false })
                    {
                        int nd = atA ? L.roads[k].a : L.roads[k].b;
                        if (!L.nodes[nd].edge && B.degree[nd] <= 1) B.deadEnds.Add((nd, k, atA));
                    }
            if (L.Outskirts) B.lots = TownShapeOutskirts.AddAreas(B);
            return B;
        }

        static void FillField(Built B, ShapeField f)
        {
            for (int k = 0; k < B.L.roads.Count; k++) { var r = B.L.roads[k]; f.StampRoad(B.polys[k], r.HalfLane, r.Side(true), r.Side(false)); }
            for (int i = 0; i < B.L.nodes.Count; i++)
                if (B.junctions.TryGetValue(i, out var J)) J.Stamp(f);
                else if (B.radius[i] > 0f) f.StampDisc(B.L.nodes[i].p, B.radius[i] + T.Curb + 0.25f, B.radius[i] + T.Curb + T.Walk);
            foreach (var (nd, k, atA) in B.deadEnds) // 2026-12-09 塊C：突き当たりの縁石と歩道（または石の縁）
            {
                var r = B.L.roads[k]; var poly = B.polys[k];
                var end = atA ? poly.At(0f) : poly.At(poly.Length); var d = atA ? -poly.Dir(0f) : poly.Dir(poly.Length);
                float side = Mathf.Max(r.Side(true), r.Side(false));
                f.StampRoad(new ShapePoly(new List<Vector2> { end - d * 0.05f, end + d * side }), r.HalfLane, r.Side(true), r.Side(false));
            }
        }

        // ---- 地面 ----
        static (Mesh ground, Mesh lines) BuildGround(Built B)
        {
            var L = B.L;
            LabPropsBuilder.EnsureMaterials();
            Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");
            var mats = new[] { Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_StoneBlock"), PixelAssetUtil.EnsureLitMaterial("M_Paving", "paving_stone_01.png"), Mat("M_Soil") }; // 2026-12-08 塊D：畑の土（M_Soil）を足した
            const int Grass = 0, Walk = 1, Road = 2, Curb = 3, Paving = 4, Soil = 5;
            var b = new PixelMeshBuilder(mats.Length);
            for (int i = 0; i < mats.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));

            // 芝生：1/4 マスの升（マップ ±20）。外は大きな板
            float gx0 = -20f, gz0 = -20f, gx1 = L.W + 20f, gz1 = L.H + 20f;
            var grass = new ShapeField(gx0, gz0, gx1, gz1, 0.25f);
            FillField(B, grass);
            for (int j = 0; j < grass.nz; j++)
            {
                int i = 0;
                while (i < grass.nx)
                {
                    while (i < grass.nx && grass.F[j * grass.nx + i] <= 0f) i++;
                    int start = i;
                    while (i < grass.nx && grass.F[j * grass.nx + i] > 0f) i++;
                    if (i > start) Top(b, Grass, gx0 + start * 0.25f, gx0 + i * 0.25f, gz0 + j * 0.25f, gz0 + (j + 1) * 0.25f, 0f);
                }
            }
            float ox0 = -60f, oz0 = -60f, ox1 = L.W + 60f, oz1 = L.H + 60f;
            Top(b, Grass, ox0, gx0, oz0, oz1, 0f); Top(b, Grass, gx1, ox1, oz0, oz1, 0f);
            Top(b, Grass, gx0, gx1, oz0, gz0, 0f); Top(b, Grass, gx0, gx1, gz1, oz1, 0f);

            // 道路の帯
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k]; var poly = B.polys[k]; float h = r.HalfLane;
                var st = poly.Stations(B.cut0[k], B.cut1[k]);
                for (int q = 0; q + 1 < st.Count; q++)
                {
                    float s0 = st[q], s1 = st[q + 1];
                    Vector2 c0 = poly.At(s0), c1 = poly.At(s1), n0 = ShapePoly.Left(poly.Dir(s0)), n1 = ShapePoly.Left(poly.Dir(s1));
                    Vector3 P(Vector2 c, Vector2 n, float off, float y) => new Vector3(c.x + n.x * off, y, c.y + n.y * off);
                    Vector2 W(Vector3 p) => new Vector2(p.x, p.z);
                    // 車道（世界の位置で貼る）
                    var a0 = P(c0, n0, -h, RoadY); var a1 = P(c1, n1, -h, RoadY); var a2 = P(c1, n1, h, RoadY); var a3 = P(c0, n0, h, RoadY);
                    b.AddQuad(Road, a0, a1, a2, a3, W(a0), W(a1), W(a2), W(a3), Vector3.up);
                    foreach (bool left in new[] { true, false })
                    {
                        float sg = left ? 1f : -1f, side = r.Side(left);
                        bool walk = left ? r.walkL : r.walkR;
                        // 縁石の側面（車道の側を向く）
                        var f0 = P(c0, n0, sg * h, RoadY); var f1 = P(c1, n1, sg * h, RoadY); var f2 = P(c1, n1, sg * h, WalkY); var f3 = P(c0, n0, sg * h, WalkY);
                        var fn = new Vector3(-sg * (n0.x + n1.x), 0f, -sg * (n0.y + n1.y)).normalized;
                        b.AddQuad(Curb, f0, f1, f2, f3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, WalkY - RoadY), new Vector2(s0, WalkY - RoadY), fn);
                        // 縁石の上面と、歩道（または石の縁）。u＝道に沿った長さ、v＝縁石の側からの距離
                        float o0 = sg * h, o1 = sg * (h + T.Curb), o2 = sg * (h + side);
                        var t0 = P(c0, n0, o0, WalkY); var t1 = P(c1, n1, o0, WalkY); var t2 = P(c1, n1, o1, WalkY); var t3 = P(c0, n0, o1, WalkY);
                        b.AddQuad(Curb, t0, t1, t2, t3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, T.Curb), new Vector2(s0, T.Curb), Vector3.up);
                        var w0 = P(c0, n0, o1, WalkY); var w1 = P(c1, n1, o1, WalkY); var w2 = P(c1, n1, o2, WalkY); var w3 = P(c0, n0, o2, WalkY);
                        b.AddQuad(walk ? Walk : Curb, w0, w1, w2, w3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, side - T.Curb), new Vector2(s0, side - T.Curb), Vector3.up);
                    }
                }
            }
            // 2026-12-09 塊C：まっすぐ終える行き止まり。車道の端に縁石（側面と上面）、その先に歩道（歩道のない路地は石の縁）を、道の幅いっぱいに
            foreach (var (nd, k, atA) in B.deadEnds)
            {
                var r = L.roads[k]; var poly = B.polys[k]; float h = r.HalfLane;
                var c = atA ? poly.At(0f) : poly.At(poly.Length); var d = atA ? -poly.Dir(0f) : poly.Dir(poly.Length); var nn = ShapePoly.Left(d);
                float side = Mathf.Max(r.Side(true), r.Side(false)), Wd = h + side, hc = h + T.Curb; int mat = (r.walkL || r.walkR) ? Walk : Curb;
                Vector3 Q(float lat, float dep, float y) { var p = c + nn * lat + d * dep; return new Vector3(p.x, y, p.y); }
                Vector2 U(Vector3 p) => new Vector2(p.x, p.z);
                var d3 = new Vector3(-d.x, 0f, -d.y);
                b.AddQuad(Curb, Q(-h, 0f, RoadY), Q(h, 0f, RoadY), Q(h, 0f, WalkY), Q(-h, 0f, WalkY), new Vector2(0f, 0f), new Vector2(2f * h, 0f), new Vector2(2f * h, WalkY - RoadY), new Vector2(0f, WalkY - RoadY), d3);
                void Top(int m, float l0, float l1, float e0, float e1) { var a0 = Q(l0, e0, WalkY); var a1 = Q(l1, e0, WalkY); var a2 = Q(l1, e1, WalkY); var a3 = Q(l0, e1, WalkY); b.AddQuadFacing(m, a0, a1, a2, a3, U(a0), U(a1), U(a2), U(a3), Vector3.up); }
                Top(Curb, -hc, hc, 0f, T.Curb);
                Top(mat, -Wd, Wd, T.Curb, side);
                Top(r.walkR ? Walk : Curb, -Wd, -hc, 0f, T.Curb); Top(r.walkL ? Walk : Curb, hc, Wd, 0f, T.Curb);
            }
            // 交差点・行き止まり：車道の円、縁石と歩道の輪（入ってくる道の所は切る）
            for (int i = 0; i < L.nodes.Count; i++)
            {
                if (B.junctions.TryGetValue(i, out var Jn)) { Jn.Draw(b, Road, Walk, Curb, DiscY, RingY); continue; } // 2026-12-08 塊D
                float R = B.radius[i]; if (R <= 0f) continue;
                var c = L.nodes[i].p;
                int seg = 48;
                for (int q = 0; q < seg; q++)
                {
                    float t0 = q * Mathf.PI * 2f / seg, t1 = (q + 1) * Mathf.PI * 2f / seg;
                    var p0 = new Vector3(c.x, DiscY, c.y); var p1 = new Vector3(c.x + Mathf.Cos(t0) * R, DiscY, c.y + Mathf.Sin(t0) * R); var p2 = new Vector3(c.x + Mathf.Cos(t1) * R, DiscY, c.y + Mathf.Sin(t1) * R);
                    b.AddTriangle(Road, p0, p2, p1, new Vector2(p0.x, p0.z), new Vector2(p2.x, p2.z), new Vector2(p1.x, p1.z), Vector3.up);
                }
                // 入ってくる道の向きと、切る角度
                var gaps = new List<(float ang, float half)>();
                for (int k = 0; k < L.roads.Count; k++)
                {
                    var r = L.roads[k]; if (r.a != i && r.b != i) continue;
                    var poly = B.polys[k]; var dir = r.a == i ? poly.At(Mathf.Min(poly.Length, B.cut0[k] + 0.5f)) - c : poly.At(Mathf.Max(0f, B.cut1[k] - 0.5f)) - c;
                    gaps.Add((Mathf.Atan2(dir.y, dir.x), Mathf.Asin(Mathf.Clamp01((r.HalfLane + 0.01f) / R))));
                }
                bool InGap(float a) { foreach (var g in gaps) if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, g.ang * Mathf.Rad2Deg)) * Mathf.Deg2Rad < g.half) return true; return false; }
                int ringSeg = 96; float rc = R + T.Curb, rw = R + T.Curb + T.Walk;
                for (int q = 0; q < ringSeg; q++)
                {
                    float t0 = q * Mathf.PI * 2f / ringSeg, t1 = (q + 1) * Mathf.PI * 2f / ringSeg;
                    if (InGap((t0 + t1) * 0.5f)) continue;
                    Vector3 Pt(float rr, float t, float y) => new Vector3(c.x + Mathf.Cos(t) * rr, y, c.y + Mathf.Sin(t) * rr);
                    float u0 = t0 * (R + 0.3f), u1 = t1 * (R + 0.3f);
                    var nOut = new Vector3(-Mathf.Cos((t0 + t1) * 0.5f), 0f, -Mathf.Sin((t0 + t1) * 0.5f)); // 縁石の側面は円の中心（車道）を向く
                    b.AddQuad(Curb, Pt(R, t0, RoadY), Pt(R, t1, RoadY), Pt(R, t1, RingY), Pt(R, t0, RingY), new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, RingY - RoadY), new Vector2(u0, RingY - RoadY), nOut);
                    b.AddQuad(Curb, Pt(R, t0, RingY), Pt(R, t1, RingY), Pt(rc, t1, RingY), Pt(rc, t0, RingY), new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, T.Curb), new Vector2(u0, T.Curb), Vector3.up);
                    b.AddQuad(Walk, Pt(rc, t0, RingY), Pt(rc, t1, RingY), Pt(rw, t1, RingY), Pt(rw, t0, RingY), new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, T.Walk), new Vector2(u0, T.Walk), Vector3.up);
                }
            }
            // 広場の敷石（扇形に分ける。凸の形を前提）
            foreach (var a in L.areas.Where(a => a.kind == ShapeAreaKind.Plaza || a.kind == ShapeAreaKind.Parking))
            {
                var c = a.Center;
                for (int q = 0; q < a.poly.Count; q++)
                {
                    var p1 = a.poly[q]; var p2 = a.poly[(q + 1) % a.poly.Count];
                    b.AddTriangle(Paving, new Vector3(c.x, PlazaY, c.y), new Vector3(p2.x, PlazaY, p2.y), new Vector3(p1.x, PlazaY, p1.y), c, p2, p1, Vector3.up);
                }
            }
            // 2026-12-08 塊D：畑の土（凸の形を前提）
            foreach (var a in L.areas.Where(a => a.kind == ShapeAreaKind.Field))
            {
                var c = a.Center;
                for (int q = 0; q < a.poly.Count; q++)
                {
                    var p1 = a.poly[q]; var p2 = a.poly[(q + 1) % a.poly.Count];
                    b.AddTriangle(Soil, new Vector3(c.x, PlazaY, c.y), new Vector3(p2.x, PlazaY, p2.y), new Vector3(p1.x, PlazaY, p1.y), c, p2, p1, Vector3.up);
                }
            }
            var mesh = PixelAssetUtil.SaveMesh(b, $"{ModelFolder}/{L.Id}_Ground_Mesh.asset");
            // 2026-12-10 塊E：芝生の升の外まで延ばした端の道の所を、外の芝の板から切り抜く（車道だけが芝の板の下に隠れ、歩道は芝の上に出ていた）。道の先の端に芝の縁を足す
            if (L.StraightDeadEnds) RoadEdgeClip.OpenOuterGrass(mesh, Grass, B, RoadEdgeClip.FieldRect(L), (x, z) => 0f, (x, z) => 0f);
            PixelAssetUtil.SavePrefab($"{PrefabFolder}/{L.Id}_Ground.prefab", mesh, b.KeepUsed(mats));

            // 道路の線：大通りの中央の破線、信号機のある交差点の横断歩道と停止線
            var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            var lb = new PixelMeshBuilder(1); lb.SetUvScale(0, PixelAssetUtil.UvScaleFor(paint));
            float stripe = TownGroundBuilder.Stripe, line = TownGroundBuilder.LineWidth, dash = TownGroundBuilder.DashLen, gap = TownGroundBuilder.DashGap, stop = TownGroundBuilder.StopWidth;
            void Band(ShapePoly poly, float s0, float s1, float lat0, float lat1)
            {
                foreach (var pair in Pairs(poly.Stations(s0, s1)))
                {
                    Vector2 c0 = poly.At(pair.Item1), c1 = poly.At(pair.Item2), n0 = ShapePoly.Left(poly.Dir(pair.Item1)), n1 = ShapePoly.Left(poly.Dir(pair.Item2));
                    var q0 = new Vector3(c0.x + n0.x * lat0, PaintY, c0.y + n0.y * lat0); var q1 = new Vector3(c1.x + n1.x * lat0, PaintY, c1.y + n1.y * lat0);
                    var q2 = new Vector3(c1.x + n1.x * lat1, PaintY, c1.y + n1.y * lat1); var q3 = new Vector3(c0.x + n0.x * lat1, PaintY, c0.y + n0.y * lat1);
                    lb.AddQuad(0, q0, q1, q2, q3, new Vector2(q0.x, q0.z), new Vector2(q1.x, q1.z), new Vector2(q2.x, q2.z), new Vector2(q3.x, q3.z), Vector3.up);
                }
            }
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k]; var poly = B.polys[k];
                bool sigA = L.nodes[r.a].signal, sigB = L.nodes[r.b].signal;
                float from = B.cut0[k] + (sigA ? 1.2f : 0.6f), to = B.cut1[k] - (sigB ? 1.2f : 0.6f);
                if (r.kind == ShapeRoadKind.Main)
                    for (float s = from; s + dash <= to; s += dash + gap) Band(poly, s, s + dash, -line * 0.5f, line * 0.5f);
                foreach (bool atA in new[] { true, false })
                {
                    if (!(atA ? sigA : sigB)) continue;
                    float edge = atA ? B.cut0[k] + 0.12f : B.cut1[k] - 0.12f - 0.5f;
                    for (float o = -r.HalfLane + stripe * 0.5f; o + stripe <= r.HalfLane; o += 2f * stripe) Band(poly, edge, edge + 0.5f, o, o + stripe);
                    // 停止線：左側通行。a へ向かう車は a→b の右の車線、b へ向かう車は左の車線
                    if (atA) Band(poly, edge + 0.5f + 0.125f, edge + 0.5f + 0.125f + stop, -r.HalfLane, 0f);
                    else Band(poly, edge - 0.125f - stop, edge - 0.125f, 0f, r.HalfLane);
                }
            }
            var lmesh = PixelAssetUtil.SaveMesh(lb, $"{ModelFolder}/{L.Id}_RoadLines_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PrefabFolder}/{L.Id}_RoadLines.prefab", lmesh, new[] { paint }, go => go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off);
            return (mesh, lmesh);
        }

        static IEnumerable<(float, float)> Pairs(List<float> st) { for (int i = 0; i + 1 < st.Count; i++) yield return (st[i], st[i + 1]); }
        static void Top(PixelMeshBuilder b, int sub, float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 < 1e-5f || z1 - z0 < 1e-5f) return;
            b.AddRect(sub, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), new Vector2(x0, z0), Vector3.up);
        }

        // ---- 建物 ----
        /// <summary>StandardTown と同じ32棟（商業8、工場4、住宅20）。並べる順：カフェ → 商業 → 工場 → アパート → 住宅。</summary>
        static readonly (string label, string prefab, ShapeZone zone, float setback)[] BuildingList =
        {
            ("S1 角のカフェ", "Cafe01", ShapeZone.Commercial, 0.6f),
            ("S4 平屋の大きな店", "Shop04", ShapeZone.Commercial, 0.1f), ("S3 3階建ての店舗ビル", "Shop03", ShapeZone.Commercial, 0.1f), ("S3 3階建ての店舗ビル", "Shop03", ShapeZone.Commercial, 0.1f),
            ("S2 商店（パン屋）", "Shop02a", ShapeZone.Commercial, 0.1f), ("S2 商店（花屋）", "Shop02b", ShapeZone.Commercial, 0.1f), ("S2 商店（パン屋）", "Shop02a", ShapeZone.Commercial, 0.1f), ("S2 商店（花屋）", "Shop02b", ShapeZone.Commercial, 0.1f),
            ("F1 煙突のあるレンガの工場", "Factory01", ShapeZone.Industrial, 0.12f), ("F1 煙突のあるレンガの工場", "Factory01", ShapeZone.Industrial, 0.12f), ("F2 倉庫", "Warehouse02", ShapeZone.Industrial, 0.12f), ("F2 倉庫", "Warehouse02", ShapeZone.Industrial, 0.12f),
            ("S5 アパート", "Apartment05", ShapeZone.Residential, 0.25f), ("S5 アパート", "Apartment05", ShapeZone.Residential, 0.25f), ("S5 アパート", "Apartment05", ShapeZone.Residential, 0.25f), ("S5 アパート", "Apartment05", ShapeZone.Residential, 0.25f),
            ("H3 L字の2階建て", "House03", ShapeZone.Residential, 0.3f), ("H3 L字の色違い", "House03_RedBrown_Brick", ShapeZone.Residential, 0.3f),
            ("H4 モダンな家", "House04", ShapeZone.Residential, 0.3f), ("H4 モダンな家", "House04", ShapeZone.Residential, 0.3f),
            ("H2 平屋", "House02", ShapeZone.Residential, 0.3f), ("H2 平屋", "House02", ShapeZone.Residential, 0.3f), ("H2 平屋（緑灰×板張り）", "House02_GreenGray_Wood", ShapeZone.Residential, 0.3f),
            ("H1 住宅01（見本）", "House01", ShapeZone.Residential, 0.3f), ("H1 住宅01（赤茶×白い塗り壁）", "House01_RedBrown_Render", ShapeZone.Residential, 0.3f), ("H1 住宅01（緑灰×板張り）", "House01_GreenGray_Wood", ShapeZone.Residential, 0.3f),
            ("H1 住宅01（灰青×白い塗り壁）", "House01_BlueGray_Render", ShapeZone.Residential, 0.3f), ("H1 住宅01（赤茶×板張り）", "House01_RedBrown_Wood", ShapeZone.Residential, 0.3f), ("H1 住宅01（緑灰×レンガ）", "House01_GreenGray_Brick", ShapeZone.Residential, 0.3f),
            ("H1 住宅01（緑灰×白い塗り壁）", "House01_GreenGray_Render", ShapeZone.Residential, 0.3f), ("H1 住宅01（灰青×板張り）", "House01_BlueGray_Wood", ShapeZone.Residential, 0.3f), ("H1 住宅01（赤茶×レンガ）", "House01_RedBrown_Brick", ShapeZone.Residential, 0.3f),
        };

        static float YawFacing(Vector2 front) => Mathf.Atan2(-front.x, -front.y) * Mathf.Rad2Deg; // 建物の表（ローカルの −Z）を front へ向ける

        /// <summary>道 k の位置 s の、側 left に、建物を置いたときの範囲と原点（表の端を、道の帯の外の端から setback 離す）。</summary>
        static (ShapeOBB box, Vector3 origin, float yaw, Vector2 slot) Fit(Built B, int k, float s, bool left, Rect local, float setback)
        {
            var r = B.L.roads[k]; var poly = B.polys[k];
            var c = poly.At(s); var dir = poly.Dir(s); var n = ShapePoly.Left(dir) * (left ? 1f : -1f);
            float yaw = YawFacing(-n);
            // ローカル x → 世界 xd、ローカル z → n（表は −z）
            var q = Quaternion.Euler(0f, yaw, 0f); var xd3 = q * Vector3.right; var xd = new Vector2(xd3.x, xd3.z);
            float band = r.HalfLane + r.Side(left) + setback;
            var origin2 = c + n * (band - local.yMin) - xd * local.center.x;
            var center = origin2 + xd * local.center.x + n * local.center.y;
            var box = new ShapeOBB { c = center, ax = xd, az = n, hx = local.width * 0.5f, hz = local.height * 0.5f };
            return (box, new Vector3(origin2.x, 0f, origin2.y), yaw, c);
        }

        static bool Free(Built B, ShapeOBB box, float roadMargin, float buildMargin)
        {
            var L = B.L;
            foreach (var p in box.Samples())
            {
                if (p.x < 0.3f || p.y < 0.3f || p.x > L.W - 0.3f || p.y > L.H - 0.3f) return false;
                if (B.field.GAt(p) < roadMargin) return false;
                foreach (var a in L.areas) if (a.Contains(p)) return false;
            }
            foreach (var o in B.buildings) if (o.box.Overlaps(box, buildMargin)) return false;
            return true;
        }
        /// <summary>置けない理由（数えるため。Free と同じ判定）。</summary>
        static string Why(Built B, ShapeOBB box, float roadMargin, float buildMargin)
        {
            var L = B.L;
            foreach (var p in box.Samples())
            {
                if (p.x < 0.3f || p.y < 0.3f || p.x > L.W - 0.3f || p.y > L.H - 0.3f) return "マップの外";
                if (B.field.GAt(p) < roadMargin) return "道路";
                foreach (var a in L.areas) if (a.Contains(p)) return "広場など";
            }
            foreach (var o in B.buildings) if (o.box.Overlaps(box, buildMargin)) return "建物";
            return null;
        }

        static void PlaceBuildings(Built B, List<string> log)
        {
            var L = B.L;
            var root = new List<NaturePlacement>();
            // 候補の位置：道ごと・側ごとに 0.5 おき
            var slots = new List<(int k, float s, bool left)>();
            for (int k = 0; k < L.roads.Count; k++)
                foreach (bool left in new[] { true, false })
                    for (float s = B.cut0[k] + 1.2f; s < B.cut1[k] - 1.2f; s += 0.5f) slots.Add((k, s, left));
            var order = slots.OrderBy(_ => B.rng.Next()).ToList();
            int placed = 0; var failed = new List<string>();
            for (int bi = 0; bi < BuildingList.Length; bi++)
            {
                var (label, prefab, zone, setback) = BuildingList[bi];
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
                var local = StandardTownBuilder.LocalFootprint(go, 0f);
                IEnumerable<(int k, float s, bool left)> cands;
                if (bi == 0) cands = new[] { L.cafe }.Concat(Enumerable.Range(1, 32).SelectMany(d => new[] { (L.cafe.road, L.cafe.s + d * 0.25f, L.cafe.left), (L.cafe.road, L.cafe.s - d * 0.25f, L.cafe.left) })).Concat(Enumerable.Range(0, 33).SelectMany(d => new[] { (L.cafe.road, L.cafe.s + d * 0.25f, !L.cafe.left), (L.cafe.road, L.cafe.s - d * 0.25f, !L.cafe.left) })); // 決めた位置から前後8マス、置けなければ反対の側
                else
                {
                    // 商業は広場・中心の近くから、工場と住宅は種で混ぜた順
                    var anchor = L.areas.FirstOrDefault(a => a.kind == ShapeAreaKind.Plaza)?.Center ?? new Vector2(L.W * 0.5f, L.H * 0.5f);
                    cands = zone == ShapeZone.Commercial ? order.OrderBy(sl => Vector2.Distance(B.polys[sl.k].At(sl.s), anchor)) : (IEnumerable<(int, float, bool)>)order;
                }
                bool ok = false;
                foreach (var sl in cands)
                {
                    if (sl.s < B.cut0[sl.k] + 0.5f || sl.s > B.cut1[sl.k] - 0.5f) continue;
                    var fit = Fit(B, sl.k, sl.s, sl.left, local, setback);
                    if (bi != 0 && L.ZoneAt(fit.box.c) != zone) continue;
                    if (!Free(B, fit.box, Mathf.Max(0f, setback - 0.15f), zone == ShapeZone.Residential ? 0.45f : 0.12f)) continue; // 升目（1/8 マス）の丸めの分だけ、余白の判定をゆるめる
                    B.buildings.Add((fit.box, label, prefab, zone));
                    root.Add(new NaturePlacement { label = label, prefab = prefab, position = fit.origin, yaw = fit.yaw, scale = 1f });
                    if (bi == 0) { B.cafeFront = new Vector3(fit.slot.x, 0f, fit.slot.y); B.cafeYaw = fit.yaw; }
                    ok = true; placed++;
                    break;
                }
                if (!ok) failed.Add(label);
            }
            B.nature.Clear();
            log.Add($"建物 {placed}棟" + (failed.Count > 0 ? "（置けなかった：" + string.Join("、", failed) + "）" : ""));
            BuildingsPlacements = root;
        }
        static List<NaturePlacement> BuildingsPlacements;
        public static List<NaturePlacement> BuildingsPlacementsPublic => BuildingsPlacements; // 2026-12-08 塊E

        /// <summary>
        /// 2026-12-08 塊D：道に面して建物を続けて並べる（T2 を直した物）。道の優先の順（L.frontage。無ければ大通り→細い道）に、道の側ごとに、
        /// 切り口の先から順に、その場所の区域の、次の建物を置く（置けなければ 0.25 進める）。置いたら、建物の幅＋すき間（商業 0.06、工場 0.3、住宅 0.35）だけ進める。
        /// カフェは決めた位置。全部を置き終えたら止める（残った道の側は、公園・広場・駐車場・畑の場所として残す）。
        /// </summary>
        static void PlaceBuildingsPacked(Built B, List<string> log)
        {
            var L = B.L;
            var root = new List<NaturePlacement>();
            var queues = new Dictionary<ShapeZone, Queue<int>>();
            foreach (ShapeZone z in System.Enum.GetValues(typeof(ShapeZone))) queues[z] = new Queue<int>();
            var whyCount = new Dictionary<string, int>();
            for (int bi = 1; bi < BuildingList.Length; bi++) queues[BuildingList[bi].zone].Enqueue(bi);
            int placed = 0; var failed = new List<string>();
            Rect Local(int bi) => StandardTownBuilder.LocalFootprint(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{BuildingList[bi].prefab}.prefab"), 0f);
            bool TryPlace(int bi, int k, float s, bool left)
            {
                var (label, prefab, zone, setback) = BuildingList[bi];
                var local = Local(bi);
                var fit = Fit(B, k, s, left, local, setback);
                if (bi != 0 && L.ZoneAt(fit.box.c) != zone) { whyCount["区域"] = whyCount.TryGetValue("区域", out var z0) ? z0 + 1 : 1; return false; }
                var why = Why(B, fit.box, Mathf.Max(0f, setback - 0.2f), zone == ShapeZone.Residential ? 0.15f : 0.05f);
                if (why != null) { whyCount[why] = whyCount.TryGetValue(why, out var w0) ? w0 + 1 : 1; return false; }
                B.buildings.Add((fit.box, label, prefab, zone));
                root.Add(new NaturePlacement { label = label, prefab = prefab, position = fit.origin, yaw = fit.yaw, scale = 1f });
                if (bi == 0) { B.cafeFront = new Vector3(fit.slot.x, 0f, fit.slot.y); B.cafeYaw = fit.yaw; }
                placed++; return true;
            }
            // カフェ
            bool cafeOk = false;
            for (int d = 0; d < 40 && !cafeOk; d++) foreach (float s in new[] { L.cafe.s + d * 0.25f, L.cafe.s - d * 0.25f }) if (!cafeOk && TryPlace(0, L.cafe.road, s, L.cafe.left)) cafeOk = true;
            if (!cafeOk) failed.Add(BuildingList[0].label);
            var order = L.frontage.Count > 0 ? L.frontage : Enumerable.Range(0, L.roads.Count).OrderBy(k => L.roads[k].kind == ShapeRoadKind.Main ? 0 : 1).SelectMany(k => new[] { (k, true), (k, false) }).ToList();
            foreach (var (k, left) in order)
            {
                for (float s = B.cut0[k] + 0.3f; s < B.cut1[k] - 0.3f;)
                {
                    var c = B.polys[k].At(s); var n = ShapePoly.Left(B.polys[k].Dir(s)) * (left ? 1f : -1f);
                    var probe = c + n * (L.roads[k].HalfLane + L.roads[k].Side(left) + 1.0f);
                    var zone = L.ZoneAt(probe);
                    if (queues[zone].Count == 0) { s += 0.25f; continue; }
                    // 残っている建物を順に試し、建物の幅の半分だけ先を中心にして置ける物を置く（大きな建物で止まらないように）
                    bool done = false;
                    foreach (int bi in queues[zone].ToList())
                    {
                        var local = Local(bi);
                        float sc = s + local.width * 0.5f;
                        if (sc > B.cut1[k] - 0.3f) continue;
                        if (!TryPlace(bi, k, sc, left)) continue;
                        var rest = queues[zone].Where(x => x != bi).ToList(); queues[zone].Clear(); foreach (var x in rest) queues[zone].Enqueue(x);
                        s = sc + local.width * 0.5f + (zone == ShapeZone.Commercial ? 0.06f : zone == ShapeZone.Industrial ? 0.3f : 0.25f);
                        done = true; break;
                    }
                    if (!done) s += 0.25f;
                }
            }
            // 残った建物：すべての道の側を 0.25 おきに試す（同じ区域の中で、置ける所を探す）
            foreach (var zq in queues)
                foreach (int bi in zq.Value.ToList())
                {
                    bool ok = false;
                    for (int k = 0; k < L.roads.Count && !ok; k++)
                        foreach (bool left in new[] { true, false })
                        {
                            for (float s = B.cut0[k] + 0.6f; s < B.cut1[k] - 0.6f && !ok; s += 0.25f) ok = TryPlace(bi, k, s, left);
                            if (ok) break;
                        }
                    if (ok) { var rest = zq.Value.Where(x => x != bi).ToList(); zq.Value.Clear(); foreach (var x in rest) zq.Value.Enqueue(x); }
                }
            foreach (var q in queues.Values) while (q.Count > 0) failed.Add(BuildingList[q.Dequeue()].label);
            B.nature.Clear();
            log.Add("置けなかった試しの理由：" + string.Join("、", whyCount.Select(kv => kv.Key + " " + kv.Value)));
            log.Add($"建物 {placed}棟（道に面して続けて並べた）" + (failed.Count > 0 ? "（置けなかった：" + string.Join("、", failed) + "）" : ""));
            BuildingsPlacements = root;
        }

        // ---- 設備・自然物・車・人物 ----
        static NaturePlacement P(string label, string prefab, Vector2 p, float yaw, float scale = 1f, float y = 0f) => new NaturePlacement { label = label, prefab = prefab, position = new Vector3(p.x, y, p.y), yaw = yaw, scale = scale };

        static bool PointFree(Built B, Vector2 p, float bMargin, bool allowAreas = false)
        {
            if (p.x < 0.2f || p.y < 0.2f || p.x > B.L.W - 0.2f || p.y > B.L.H - 0.2f) return false;
            if (!allowAreas) foreach (var a in B.L.areas) if (a.Contains(p)) return false;
            foreach (var o in B.buildings) if (o.box.Contains(p, bMargin)) return false;
            return true;
        }

        static void PlaceProps(Built B, List<string> log)
        {
            var L = B.L; var rng = B.rng;
            int lamp = 0, street = 0;
            // 街灯（4マスおき、左右交互）と街路樹（大通り、6マスおき）
            for (int k = 0; k < L.roads.Count; k++)
            {
                var r = L.roads[k]; var poly = B.polys[k]; int i = 0;
                for (float s = B.cut0[k] + 1.0f; s < B.cut1[k] - 0.8f; s += 4f, i++)
                {
                    bool left = i % 2 == 0; if (!(left ? r.walkL : r.walkR) && (left ? r.walkR : r.walkL)) left = !left;
                    var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1);
                    var p = c + n * (r.HalfLane + 0.12f);
                    if (p.x < 0 || p.y < 0 || p.x > L.W || p.y > L.H) continue;
                    B.props.Add(P($"街灯（{r.name}）", "StreetLamp01", p, 0f)); lamp++;
                }
                if (r.kind != ShapeRoadKind.Main) continue;
                i = 0;
                for (float s = B.cut0[k] + 3.0f; s < B.cut1[k] - 2f; s += 6f, i++)
                {
                    bool left = i % 2 == 1;
                    var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1);
                    var p = c + n * (r.HalfLane + r.Side(left) - 0.18f);
                    if (p.x < 0 || p.y < 0 || p.x > L.W || p.y > L.H || !PointFree(B, p, 0.2f)) continue;
                    B.nature.Add(P($"街路樹（{r.name}）", "StreetTree01", p, rng.Next(360))); street++;
                }
            }
            // 信号機：交差点の輪の上、入ってくる道ごとに、左側（左側通行の手前）に立てて道の外を向ける
            int sig = 0;
            for (int i = 0; i < L.nodes.Count; i++)
            {
                if (!L.nodes[i].signal) continue; float R = B.radius[i]; var c = L.nodes[i].p; int q = 0;
                for (int k = 0; k < L.roads.Count; k++)
                {
                    var r = L.roads[k]; if (r.a != i && r.b != i) continue;
                    var poly = B.polys[k]; var outDir = (r.a == i ? poly.At(B.cut0[k] + 0.5f) : poly.At(B.cut1[k] - 0.5f)) - c; outDir.Normalize();
                    var left = new Vector2(outDir.y, -outDir.x); // 交差点から外へ向かう向きの右＝入ってくる車の左
                    var p = c + outDir * (R + 0.25f) + left * (r.HalfLane + 0.2f);
                    B.props.Add(P($"信号機（{L.nodes[i].name}・{r.name}）", q % 2 == 0 ? "TrafficSignal01_Green" : "TrafficSignal01_Red", p, YawFacing(-outDir) + 180f)); q++; sig++;
                }
            }
            // 住宅の生け垣と庭木、店のまわりの植え込み
            int hedge = 0, tree = 0, shrub = 0;
            string[] trees = { "Tree01", "Conifer01", "BlossomTree01", "Tree01", "Conifer01" };
            foreach (var bd in B.buildings)
            {
                var box = bd.box;
                if (bd.zone == ShapeZone.Residential)
                {
                    foreach (int sgn in new[] { -1, 1 })
                    {
                        // 生け垣（長さ 2.1 マス）は道に直角。前の端を、建物の表の線より 0.05 内側にする（歩道へはみ出さない）
                        var p = box.c + box.ax * sgn * (box.hx + 0.35f) - box.az * box.hz + box.az * 1.1f;
                        if (B.field.GAt(p) > 0.15f && PointFree(B, p, 0.2f)) { B.props.Add(P("生け垣", "Hedge01", p, YawFacing(box.az) + 90f)); hedge++; }
                    }
                    var t = box.c + box.az * (box.hz + 0.9f) + box.ax * (float)(rng.NextDouble() - 0.5) * box.hx;
                    if (B.field.GAt(t) > 0.6f && PointFree(B, t, 0.5f)) { B.nature.Add(P("庭木", trees[rng.Next(trees.Length)], t, rng.Next(360))); tree++; }
                    var t2 = box.c + box.ax * (rng.Next(2) == 0 ? -1f : 1f) * (box.hx + 0.8f) + box.az * (box.hz * 0.3f);
                    if (B.field.GAt(t2) > 0.6f && PointFree(B, t2, 0.5f)) { B.nature.Add(P("庭木（横）", trees[rng.Next(trees.Length)], t2, rng.Next(360))); tree++; }
                }
                else if (bd.zone == ShapeZone.Commercial && shrub < 10)
                {
                    var p = box.c + box.ax * (box.hx + 0.3f) - box.az * (box.hz - 0.2f);
                    if (B.field.GAt(p) > 0.1f && PointFree(B, p, 0.15f)) { B.nature.Add(P("植え込み", "Shrub01", p, rng.Next(360))); shrub++; }
                }
            }
            // 公園と広場：木を格子に、ベンチ、花壇
            int bench = 0, parkTree = 0;
            foreach (var a in L.areas.Where(a => !(L.Outskirts && a.name.StartsWith("外周の")))) // 2026-12-09 塊E：外周の畑（マップの外）には、木・ベンチ・花壇を置かない
            {
                var c = a.Center; float minX = a.poly.Min(p => p.x), maxX = a.poly.Max(p => p.x), minZ = a.poly.Min(p => p.y), maxZ = a.poly.Max(p => p.y);
                float step = a.kind == ShapeAreaKind.Park ? 2.4f : 3.0f;
                for (float x = minX + 1.2f; x < maxX - 0.8f; x += step)
                    for (float z = minZ + 1.2f; z < maxZ - 0.8f; z += step)
                    {
                        var p = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 0.6f, z + (float)(rng.NextDouble() - 0.5) * 0.6f);
                        if (!a.Contains(p) || Vector2.Distance(p, c) < (a.kind == ShapeAreaKind.Plaza ? 1.6f : 0.8f) || B.field.GAt(p) < 0.5f) continue;
                        B.nature.Add(P($"{a.name}の木", a.kind == ShapeAreaKind.Plaza ? "StreetTree01" : trees[rng.Next(trees.Length)], p, rng.Next(360), 1f, a.kind == ShapeAreaKind.Plaza ? PlazaY : 0f)); parkTree++;
                    }
                for (int q = 0; q < 4; q++)
                {
                    float ang = q * 90f + 45f; var d = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                    var p = c + d * (a.kind == ShapeAreaKind.Plaza ? 1.1f : 1.4f);
                    if (!a.Contains(p)) continue;
                    B.props.Add(P($"{a.name}のベンチ", "Bench01", p, YawFacing(d) , 1f, a.kind == ShapeAreaKind.Plaza ? PlazaY : 0f)); bench++;
                    if (q % 2 == 0) B.props.Add(P($"{a.name}のごみ箱", "TrashBin01", p + new Vector2(-d.y, d.x) * 0.45f, 0f, 1f, a.kind == ShapeAreaKind.Plaza ? PlazaY : 0f));
                }
                B.nature.Add(P($"{a.name}の花壇", "FlowerBed01", c, 0f, 1f, a.kind == ShapeAreaKind.Plaza ? PlazaY : 0f));
            }
            // 空いた芝生に木（今の街と同じくらいの本数になるまで。道と建物から離す）
            int fill = 0;
            for (int tries = 0; tries < 3000 && B.nature.Count(x => x.prefab != "Shrub01" && x.prefab != "FlowerBed01") < 52; tries++)
            {
                var p = new Vector2((float)rng.NextDouble() * L.W, (float)rng.NextDouble() * L.H);
                if (B.field.GAt(p) < 1.0f || !PointFree(B, p, 1.2f) || B.nature.Any(x => Vector2.Distance(new Vector2(x.position.x, x.position.z), p) < 1.6f)) continue;
                B.nature.Add(P("空き地の木", trees[rng.Next(trees.Length)], p, rng.Next(360))); fill++;
            }
            // バス停、自動販売機
            foreach (var (k, s, left) in L.busStops)
            {
                var r = L.roads[k]; var poly = B.polys[k]; var c = poly.At(s); var n = ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1);
                B.props.Add(P($"バス停（{r.name}）", "BusStop01", c + n * (r.HalfLane + 0.35f), YawFacing(-n)));
            }
            var shops = B.buildings.Where(x => x.zone == ShapeZone.Commercial).Take(2).ToList();
            foreach (var sh in shops)
            {
                var p = sh.box.c - sh.box.az * (sh.box.hz + 0.25f) + sh.box.ax * (sh.box.hx - 0.3f);
                B.props.Add(P("自動販売機", "Vending01", p, YawFacing(-sh.box.az)));
            }
            // 車（左側通行の車線に、交差点から離して）と人物（歩道と広場）
            string[] carPrefabs = { "Car01_Red", "Car01_White", "Car01_Blue", "Car01_Silver", "Car01_Red", "Car01_White", "Car01_Silver", "Van01", "Truck01", "Bus01" };
            var carPos = new List<Vector2>();
            for (int tries = 0; tries < 400 && B.cars.Count < carPrefabs.Length; tries++)
            {
                int k = rng.Next(L.roads.Count); var r = L.roads[k]; var poly = B.polys[k];
                float s = Mathf.Lerp(B.cut0[k] + 1.5f, B.cut1[k] - 1.5f, (float)rng.NextDouble());
                bool forward = rng.Next(2) == 0; var dir = poly.Dir(s) * (forward ? 1 : -1); var c = poly.At(s) + ShapePoly.Left(dir) * (r.HalfLane * 0.5f);
                if (c.x < 1 || c.y < 1 || c.x > L.W - 1 || c.y > L.H - 1 || carPos.Any(q => Vector2.Distance(q, c) < 2f)) continue;
                carPos.Add(c); string pf = carPrefabs[B.cars.Count];
                B.cars.Add(P($"車（{r.name}）", pf, c, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg));
            }
            string[] people = { "Person_Man_A", "Person_Woman_A", "Person_Child_A", "Person_Elder_A", "Person_Worker_A", "Person_Woman_B", "Person_Man_B", "Person_Worker_B", "Person_SitWoman", "Person_SitMan" };
            for (int tries = 0; tries < 400 && B.people.Count < people.Length; tries++)
            {
                Vector2 p; float yaw = rng.Next(360);
                if (B.people.Count < 3 && L.areas.Count > 0) { var a = L.areas[B.people.Count % L.areas.Count]; p = a.Center + new Vector2((float)(rng.NextDouble() - 0.5) * 2.5f, (float)(rng.NextDouble() - 0.5) * 2.5f); if (!a.Contains(p)) continue; }
                else { int k = rng.Next(L.roads.Count); var r = L.roads[k]; var poly = B.polys[k]; float s = Mathf.Lerp(B.cut0[k] + 1f, B.cut1[k] - 1f, (float)rng.NextDouble()); bool left = rng.Next(2) == 0; if (!(left ? r.walkL : r.walkR)) continue; p = poly.At(s) + ShapePoly.Left(poly.Dir(s)) * (left ? 1 : -1) * (r.HalfLane + 0.33f); var d = poly.Dir(s); yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + (rng.Next(2) == 0 ? 0 : 180); }
                if (p.x < 0.5f || p.y < 0.5f || p.x > L.W - 0.5f || p.y > L.H - 0.5f) continue;
                B.people.Add(P("人物", people[B.people.Count], p, yaw, 1f, L.areas.Any(a => a.kind == ShapeAreaKind.Plaza && a.Contains(p)) ? PlazaY : WalkY));
            }
            log.Add($"街灯 {lamp}、街路樹 {street}、信号機 {sig}、生け垣 {hedge}、庭木 {tree}、空き地の木 {fill}、公園と広場の木 {parkTree}、植え込み {shrub}、ベンチ {bench}、車 {B.cars.Count}、人物 {B.people.Count}");
            // 2026-12-09 塊C：まっすぐ終える行き止まりの先に生け垣、外周の畑・空き地・生け垣・木立
            int endHedge = 0;
            foreach (var (nd, k, atA) in B.deadEnds)
            {
                var r = L.roads[k]; var poly = B.polys[k];
                var c = atA ? poly.At(0f) : poly.At(poly.Length); var d = atA ? -poly.Dir(0f) : poly.Dir(poly.Length); var nn = ShapePoly.Left(d);
                float side = Mathf.Max(r.Side(true), r.Side(false)), Wd = r.HalfLane + side;
                for (float lat = -Wd + 0.3f; lat <= Wd - 0.3f + 0.01f; lat += 0.6f)
                {
                    var p = c + d * (side + 0.35f) + nn * lat;
                    if (!PointFree(B, p, 0.1f)) continue;
                    B.nature.Add(P("行き止まりの生け垣", "Hedge01", p, Mathf.Atan2(nn.x, nn.y) * Mathf.Rad2Deg)); endHedge++;
                }
            }
            if (B.deadEnds.Count > 0) log.Add($"行き止まり（まっすぐ終える）{B.deadEnds.Count}、その先の生け垣 {endHedge}");
            if (L.Outskirts && B.lots != null) TownShapeOutskirts.Place(B, B.lots, log);
        }

        // ---- シーン ----
        public static string Build(TownShapeLayout L)
        {
            var log = new List<string> { L.Title };
            foreach (var f in new[] { ModelFolder, PrefabFolder }) LookTestSceneBuilder.EnsureFolder(f);
            var B = Prepare(L);
            B.field = new ShapeField(0f, 0f, L.W, L.H, 0.125f);
            FillField(B, B.field);
            BuildGround(B);
            if (L.Junctions) PlaceBuildingsPacked(B, log); else PlaceBuildings(B, log);
            PlaceProps(B, log);
            AssetDatabase.SaveAssets();

            TownLabBuilder.CopySceneKeepGuid(SourceScene, L.ScenePath);
            var scene = EditorSceneManager.OpenScene(L.ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects()) if (RemoveRoots.Contains(go.name)) Object.DestroyImmediate(go);
            foreach (var p in new[] { $"{PrefabFolder}/{L.Id}_Ground.prefab", $"{PrefabFolder}/{L.Id}_RoadLines.prefab" })
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p), scene);
            void Root(string name, List<NaturePlacement> list) { var r = new GameObject(name); foreach (var p in list) TownNatureBuilder.PlacePrefab(p, r.transform); }
            Root("建物", BuildingsPlacements); Root("設備", B.props); Root("自然物", B.nature); Root("車", B.cars); Root("人物", B.people);
            if (L.Junctions) { log.Add(TownShapeDecor.Decorate(B, scene)); log.Add(LightPresets.SetupTownScene()); } // 2026-12-08 塊D：短い草・通路・柵・標識・畑・窓の明かり・煙、街の光（16:30）

            var rig = Object.FindFirstObjectByType<CameraRig>();
            // L2：カフェの表の前の道から、カフェの角を見る（StandardTown の L2 と同じ距離・俯角・画角）
            var cafe = B.buildings[0].box;
            var front = -cafe.az; var corner = cafe.c + front * cafe.hz + cafe.ax * cafe.hx;
            rig.homeFocus = new Vector3(corner.x, 0.75f, corner.y) + new Vector3(front.x, 0f, front.y) * 1.2f;
            rig.homeYaw = Mathf.Atan2(-front.x, -front.y) * Mathf.Rad2Deg - 25f;
            if (L.Junctions)
            {
                // 2026-12-08 塊D：カメラと注視点のあいだに建物が入らない向きを、今の向きに近い順に探す（俯角25°、距離10。高さ3.5マスを超えるまで）
                var f2 = new Vector2(rig.homeFocus.x, rig.homeFocus.z); float baseYaw = rig.homeYaw;
                foreach (float dy in new[] { 0f, -10f, 10f, -20f, 20f, -30f, 30f, -40f, 40f, -50f, 50f, -60f, 60f })
                {
                    float yw = baseYaw + dy; var back = -new Vector2(Mathf.Sin(yw * Mathf.Deg2Rad), Mathf.Cos(yw * Mathf.Deg2Rad));
                    bool hit = false;
                    for (float t = 0.6f; t < 6.5f && !hit; t += 0.2f) { var q = f2 + back * t * Mathf.Cos(25f * Mathf.Deg2Rad); foreach (var bb in B.buildings) if (bb.box.Contains(q, 0.1f)) { hit = true; break; } }
                    if (!hit) { rig.homeYaw = yw; log.Add($"L2 の向き：{yw:F0}°（はじめの向きから {dy:+0;-0;0}°）"); break; }
                }
            }
            rig.overview.distance = 108f * Mathf.Max(L.W, L.H) / 30f;
            rig.overviewFocusOffset = new Vector3(L.W * 0.5f, 0f, L.H * 0.5f) - rig.homeFocus;
            rig.ApplyStreet();
            EditorUtility.SetDirty(rig);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Add("保存：" + L.ScenePath);
            log.Add(Stats(B));
            return string.Join("\n", log);
        }

        // ---- 数える（C-3 の 1） ----
        static string Stats(Built B)
        {
            var L = B.L;
            float roadLen = 0f;
            for (int k = 0; k < L.roads.Count; k++)
            {
                // マップの中の長さ（延ばした所を除く）
                var poly = B.polys[k]; float len = 0f;
                for (int i = 1; i < poly.p.Count; i++)
                {
                    var a = poly.p[i - 1]; var b = poly.p[i]; var m = (a + b) * 0.5f;
                    if (m.x >= 0 && m.y >= 0 && m.x <= L.W && m.y <= L.H) len += Vector2.Distance(a, b);
                }
                roadLen += len;
            }
            int t3 = 0, x4 = 0, dead = 0;
            for (int i = 0; i < L.nodes.Count; i++) { if (L.nodes[i].edge) continue; if (B.degree[i] == 1) dead++; else if (B.degree[i] == 3) t3++; else if (B.degree[i] >= 4) x4++; }
            // 区画：マップの中で、道路の帯（G<0）と広場・公園でない所のつながり（升 1/8 マス）
            var f = B.field; var lab = new int[f.nx * f.nz]; int blocks = 0; var areasList = new List<float>();
            for (int j = 0; j < f.nz; j++)
                for (int i = 0; i < f.nx; i++)
                {
                    int idx = j * f.nx + i; if (lab[idx] != 0 || f.G[idx] < 0f) continue;
                    blocks++; int cnt = 0; var st = new Stack<int>(); st.Push(idx); lab[idx] = blocks;
                    while (st.Count > 0)
                    {
                        int c = st.Pop(); cnt++; int ci = c % f.nx, cj = c / f.nx;
                        foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            int ni = ci + di, nj = cj + dj; if (ni < 0 || nj < 0 || ni >= f.nx || nj >= f.nz) continue;
                            int nidx = nj * f.nx + ni; if (lab[nidx] != 0 || f.G[nidx] < 0f) continue;
                            lab[nidx] = blocks; st.Push(nidx);
                        }
                    }
                    areasList.Add(cnt * f.cell * f.cell);
                }
            var big = areasList.Where(a => a >= 2f).OrderByDescending(a => a).ToList();
            int trees = B.nature.Count(n => n.prefab != "Shrub01" && n.prefab != "FlowerBed01" && n.prefab != "Pot01");
            return $"数：マップ {L.W}×{L.H} マス（{L.W * 4}m×{L.H * 4}m、面積 {L.W * L.H:F0}マス²）、道路の長さ {roadLen:F0} マス（{roadLen * 4:F0}m）、" +
                   $"交差点 {t3 + x4}（T字 {t3}、十字以上 {x4}）、行き止まり {dead}、区画 {big.Count}（2マス²以上。面積 {string.Join("・", big.Select(a => a.ToString("F0")))}）、" +
                   $"建物 {B.buildings.Count}、木 {trees}（街路樹・庭木・公園と広場の木）、広場・公園 {L.areas.Count}";
        }
    }
}

namespace PixelCity.EditorTools
{
    /// <summary>街の形の候補の撮影（配置の図、俯瞰、通りの目線、カフェの街角）。</summary>
    public static class TownShapeShots
    {
        /// <summary>真上から（北が上、平行投影、ボケなし）。範囲 x：x0〜x1、z：z0〜z1。1マスを pxPerUnit 画素で。</summary>
        public static void TopView(string path, float x0, float z0, float x1, float z1, int pxPerUnit)
        {
            var main = SceneShot.MainCamera();
            var go = Object.Instantiate(main.gameObject);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            int w = Mathf.RoundToInt((x1 - x0) * pxPerUnit), h = Mathf.RoundToInt((z1 - z0) * pxPerUnit);
            try
            {
                var cam = go.GetComponent<Camera>();
                go.transform.SetPositionAndRotation(new Vector3((x0 + x1) * 0.5f, 80f, (z0 + z1) * 0.5f), Quaternion.Euler(90f, 0f, 0f));
                cam.orthographic = true; cam.orthographicSize = (z1 - z0) * 0.5f; cam.farClipPlane = 200f;
                using (SceneShot.OverrideProfile(p => { if (p.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var d)) d.active = false; }))
                    SceneShot.Shot(path, cam, w, h);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>通りの目線（ボケなし。画角50°）。</summary>
        public static void Eye(string path, ShapeEyeView v)
        {
            using (SceneShot.OverrideProfile(p => { if (p.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var d)) d.active = false; }))
            {
                var rot = Quaternion.Euler(v.pitch, v.yaw, 0f);
                var focus = v.eye + rot * Vector3.forward * 4f;
                SceneShot.ShotView(path, focus, v.yaw, v.pitch, 4f, 50f);
            }
        }
    }
}
