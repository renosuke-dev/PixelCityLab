using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using T = PixelCity.EditorTools.TownLayoutBase;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊C）：道の網、人の道、駐車場、橋。
    /// - 車道・縁石・歩道：これまでの作り（TownShapeBuilder の帯。交差点は ShapeJunction：円を作らず、車道の縁どうしを丸みでつなぐ）を平らに組み、頂点ごとに道の高さ（RoadLand）へ上げる。
    ///   車道の絵は世界の位置で、歩道・縁石は道に沿った長さで貼る。車道の橋の床の範囲は、帯を作らない（橋が受け持つ）。
    /// - ★歩道の外の縁に、芝の縁（幅 0.75 マス。地面の絵と同じ）：地形の格子の、帯のそばの小さなくぼみを覆う。
    /// - 白線：海岸通りの中央の破線、信号の十字路の横断歩道と停止線、T字路の細い側の停止線、人の道が車道を渡る所の横断歩道。
    /// - 地図の端：道の切り口に、土の側面（地図の端の土の側面と同じ）。★木立は塊D。
    /// - 人の道：西岸は敷石、東岸は砂利、あぜ道は土。線に沿った帯。砂利と土は、縁を網点で地面へ混ぜる。車道の帯の上は作らない。
    /// - 駐車場（登山口・海辺）：舗装と白線。噴水広場：敷石の地面だけ（噴水は段3）。
    /// - 車道の橋（歩道つき）：床（車道・縁石・歩道）、欄干（左右でそろえる）、親柱 4、橋げた 2、橋脚（川の中）、両岸の橋台。人の橋：敷石の床、欄干、両岸の台。
    /// </summary>
    public static class SeasideRoads
    {
        internal const float RoadY = -0.03125f; const float WalkY = 0.002f, RingY = 0.0035f, PaintY = RoadY + 0.004f, DiscY = RoadY + 0.0015f, Dot = 1f / 128f;
        static Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{n}.mat");

        /// <summary>平らに組んだメッシュを、頂点ごとに道の高さへ上げる。</summary>
        static Mesh Lifted(PixelMeshBuilder b, string asset, Func<float, float, float> h)
        {
            var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(asset) }; b.WriteTo(mesh);
            var v = mesh.vertices; for (int i = 0; i < v.Length; i++) v[i].y += h(v[i].x, v[i].z);
            mesh.vertices = v; mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, asset); return mesh;
        }
        static GameObject Put(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows = true)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off; return go;
        }

        public static string Build(Transform parent, string folder)
        {
            var log = new List<string>();
            var S = SeasidePlan.Shape; var B = SeasidePlan.B;
            var go = new GameObject("道の網（車道・縁石・歩道・白線）"); go.transform.SetParent(parent, false);
            var mats = new[] { M("M_C3_Road"), M("M_C3_Sidewalk"), M("M_C3_Curb"), M("M_C3_Paving") };
            const int Road = 0, Walk = 1, Curb = 2;
            var b = new PixelMeshBuilder(mats.Length); for (int i = 0; i < mats.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(mats[i]));
            float roadLen = 0;
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k]; float h = r.HalfLane;
                var spans = new List<(float a, float c)>();
                if (k == SeasidePlan.BridgeRoad) { spans.Add((B.cut0[k], SeasidePlan.BridgeS0)); spans.Add((SeasidePlan.BridgeS1, B.cut1[k])); } else spans.Add((B.cut0[k], B.cut1[k]));
                foreach (var (sa, sc) in spans)
                {
                    if (sc - sa < 0.01f) continue; roadLen += sc - sa;
                    var st = poly.Stations(sa, sc);
                    // 長い線分は 1 マスおきに区切る（高さへ上げたとき、面が地面の起伏に沿うように）
                    var st2 = new List<float>(); for (int q = 0; q + 1 < st.Count; q++) { int n = Mathf.Max(1, Mathf.CeilToInt((st[q + 1] - st[q]) / 1.0f)); for (int m = 0; m < n; m++) st2.Add(Mathf.Lerp(st[q], st[q + 1], m / (float)n)); } st2.Add(st[st.Count - 1]);
                    for (int q = 0; q + 1 < st2.Count; q++)
                    {
                        float s0 = st2[q], s1 = st2[q + 1];
                        Vector2 c0 = poly.At(s0), c1 = poly.At(s1), n0 = ShapePoly.Left(poly.Dir(s0)), n1 = ShapePoly.Left(poly.Dir(s1));
                        Vector3 P(Vector2 c, Vector2 n, float off, float y) => new Vector3(c.x + n.x * off, y, c.y + n.y * off);
                        Vector2 W(Vector3 p) => new Vector2(p.x, p.z);
                        var a0 = P(c0, n0, -h, RoadY); var a1 = P(c1, n1, -h, RoadY); var a2 = P(c1, n1, h, RoadY); var a3 = P(c0, n0, h, RoadY);
                        if (SeasideCompact.On)
                        {
                            // ★段1b：車道を中央の線で 2つに分ける（道の横の傾きが曲がる所で、まん中が地面より下に写らないように）
                            var m0 = P(c0, n0, 0f, RoadY); var m1 = P(c1, n1, 0f, RoadY);
                            b.AddQuad(Road, a0, a1, m1, m0, W(a0), W(a1), W(m1), W(m0), Vector3.up); b.AddQuad(Road, m0, m1, a2, a3, W(m0), W(m1), W(a2), W(a3), Vector3.up);
                        }
                        else b.AddQuad(Road, a0, a1, a2, a3, W(a0), W(a1), W(a2), W(a3), Vector3.up);
                        foreach (bool left in new[] { true, false })
                        {
                            float sg = left ? 1f : -1f, side = r.Side(left); bool walk = left ? r.walkL : r.walkR;
                            var f0 = P(c0, n0, sg * h, RoadY); var f1 = P(c1, n1, sg * h, RoadY); var f2 = P(c1, n1, sg * h, WalkY); var f3 = P(c0, n0, sg * h, WalkY);
                            var fn = new Vector3(-sg * (n0.x + n1.x), 0f, -sg * (n0.y + n1.y)).normalized;
                            b.AddQuad(Curb, f0, f1, f2, f3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, WalkY - RoadY), new Vector2(s0, WalkY - RoadY), fn);
                            float o0 = sg * h, o1 = sg * (h + T.Curb), o2 = sg * (h + side);
                            var t0 = P(c0, n0, o0, WalkY); var t1 = P(c1, n1, o0, WalkY); var t2 = P(c1, n1, o1, WalkY); var t3 = P(c0, n0, o1, WalkY);
                            b.AddQuad(Curb, t0, t1, t2, t3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, T.Curb), new Vector2(s0, T.Curb), Vector3.up);
                            var w0 = P(c0, n0, o1, WalkY); var w1 = P(c1, n1, o1, WalkY); var w2 = P(c1, n1, o2, WalkY); var w3 = P(c0, n0, o2, WalkY);
                            b.AddQuad(walk ? Walk : Curb, w0, w1, w2, w3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, side - T.Curb), new Vector2(s0, side - T.Curb), Vector3.up);
                            // ★歩道の外の縁の側面（地面へ 6cm 下りる。地面のくぼみの所で、すき間に見えないように）
                            var e0 = P(c0, n0, o2, WalkY); var e1 = P(c1, n1, o2, WalkY); var e2 = P(c1, n1, o2, WalkY - 0.06f); var e3 = P(c0, n0, o2, WalkY - 0.06f);
                            b.AddQuad(walk ? Walk : Curb, e0, e1, e2, e3, new Vector2(s0, 0f), new Vector2(s1, 0f), new Vector2(s1, 0.06f), new Vector2(s0, 0.06f), new Vector3(sg * (n0.x + n1.x), 0, sg * (n0.y + n1.y)).normalized);
                        }
                    }
                }
            }
            foreach (var J in B.junctions.Values) J.Draw(b, Road, Walk, Curb, DiscY, RingY);
            // 地図の端の、道の切り口（土の側面に合わせて、下まで）
            var soil = SeaTownBuilder.Mat(Cls.ForestSoil); int soilSub = -1;
            for (int k = 0; k < S.roads.Count; k++)
                foreach (bool atA in new[] { true, false })
                {
                    int nd = atA ? S.roads[k].a : S.roads[k].b; if (!S.nodes[nd].edge) continue;
                    var r = S.roads[k]; var poly = B.polys[k]; var c = atA ? poly.At(0) : poly.At(poly.Length); var d = atA ? -poly.Dir(0) : poly.Dir(poly.Length); var nn = ShapePoly.Left(d);
                    float wl = r.HalfLane + r.Side(true), wr = r.HalfLane + r.Side(false); float bottom = SeasidePlan.UY(-6) - SeasidePlan.Hr(c.x, c.y);
                    var p0 = new Vector3(c.x - nn.x * wr, WalkY, c.y - nn.y * wr); var p1 = new Vector3(c.x + nn.x * wl, WalkY, c.y + nn.y * wl);
                    b.AddQuad(Curb, p0, p1, new Vector3(p1.x, bottom, p1.z), new Vector3(p0.x, bottom, p0.z), new Vector2(0, 0), new Vector2(wl + wr, 0), new Vector2(wl + wr, bottom), new Vector2(0, bottom), new Vector3(d.x, 0, d.y));
                }
            _ = soil; _ = soilSub;
            var mesh = Lifted(b, $"{folder}/Roads_Mesh.asset", (x, z) => SeasidePlan.Hr(x, z));
            Put(go.transform, "車道・縁石・歩道", mesh, b.KeepUsed(mats));
            log.Add($"道 {roadLen * 4:F0}m（交差点 {B.junctions.Count}）、三角形 {mesh.triangles.Length / 3}");
            log.Add(Lines(go.transform, folder));
            log.Add(Verges(go.transform, folder));
            return string.Join("、", log);
        }

        // ================= 芝の縁 =================
        /// <summary>歩道の外の縁から外へ 0.75 マスの帯（地面の絵。地面の 3mm 上）。地形の格子の、道のそばのくぼみを覆う。交差点の角は、角の外の線に沿って。</summary>
        static string Verges(Transform parent, string folder)
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; var mb = new SeasideGround.MB(); int n = 0;
            void Strip(Vector2 a, Vector2 bb, Vector2 outA, Vector2 outB)
            {
                const float w = 0.75f;
                Vector3 In(Vector2 p) => new Vector3(p.x, SeasidePlan.Hr(p.x, p.y) + WalkY - 0.004f, p.y);
                Vector3 Out(Vector2 p) => new Vector3(p.x, SeasideGround.TerrainY(p.x, p.y) + 0.003f, p.y);
                var p0 = In(a); var p1 = In(bb); var p2 = Out(bb + outB * w); var p3 = Out(a + outA * w);
                var mid = (a + bb) * 0.5f + (outA + outB) * 0.25f * w;
                if (SeasideGround.RF.At(mid.x, mid.y) < 0.05f) return; // ほかの道の帯の上
                if (SeasideGround.InHole(mid.x, mid.y) || SeasideGround.InHole(a.x, a.y) || SeasideGround.InHole(bb.x, bb.y)) return; // 2026-12-20（その3c-2）：地形の穴の中は、穴の地面が歩道の縁まで作る
                var mat = SeaTownBuilder.Mat(SeaTownBuilder.TopTwo(SeasideGround.Weights(mid.x, mid.y)).a);
                mb.Quad(mat, p0, p1, p2, p3); n++;
            }
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k];
                foreach (bool left in new[] { true, false })
                {
                    float sg = left ? 1 : -1, off = r.HalfLane + r.Side(left);
                    for (float s = B.cut0[k]; s < B.cut1[k] - 1e-3f; s += 0.5f)
                    {
                        float s1 = Mathf.Min(B.cut1[k], s + 0.5f);
                        if (k == SeasidePlan.BridgeRoad && s1 > SeasidePlan.BridgeS0 - 0.6f && s < SeasidePlan.BridgeS1 + 0.6f) continue;
                        var n0 = ShapePoly.Left(poly.Dir(s)) * sg; var n1 = ShapePoly.Left(poly.Dir(s1)) * sg;
                        Strip(poly.At(s) + n0 * off, poly.At(s1) + n1 * off, n0, n1);
                    }
                }
            }
            foreach (var J in B.junctions.Values)
                foreach (var cr in J.corners)
                {
                    if (!cr.fillet) continue;
                    var A = J.arms[cr.i]; var Bm = J.arms[cr.j];
                    var aOut = J.c + A.n * (A.h + A.sideL) + A.d * A.cut; var bOut = J.c - Bm.n * (Bm.h + Bm.sideR) + Bm.d * Bm.cut;
                    foreach (var (p, q) in new[] { (aOut, cr.outer), (cr.outer, bOut) })
                    {
                        var dir = (q - p).normalized; var o = new Vector2(dir.y, -dir.x); if (Vector2.Dot(o, p - J.c) < 0) o = -o;
                        int m = Mathf.Max(1, Mathf.CeilToInt((q - p).magnitude / 0.5f));
                        for (int i = 0; i < m; i++) Strip(Vector2.Lerp(p, q, i / (float)m), Vector2.Lerp(p, q, (i + 1f) / m), o, o);
                    }
                }
            mb.Save(parent, "芝の縁（歩道の外の縁）", $"{folder}/Verges_Mesh.asset", false);
            return $"芝の縁 {n}";
        }

        // ================= 白線 =================
        static string Lines(Transform parent, string folder)
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B;
            var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            var lb = new PixelMeshBuilder(1); lb.SetUvScale(0, PixelAssetUtil.UvScaleFor(paint));
            float stripe = TownGroundBuilder.Stripe, line = TownGroundBuilder.LineWidth, dash = TownGroundBuilder.DashLen, gap = TownGroundBuilder.DashGap, stop = TownGroundBuilder.StopWidth;
            void Band(ShapePoly poly, float s0, float s1, float lat0, float lat1)
            {
                var st = poly.Stations(s0, s1);
                for (int i = 0; i + 1 < st.Count; i++)
                {
                    Vector2 c0 = poly.At(st[i]), c1 = poly.At(st[i + 1]), n0 = ShapePoly.Left(poly.Dir(st[i])), n1 = ShapePoly.Left(poly.Dir(st[i + 1]));
                    var q0 = new Vector3(c0.x + n0.x * lat0, PaintY, c0.y + n0.y * lat0); var q1 = new Vector3(c1.x + n1.x * lat0, PaintY, c1.y + n1.y * lat0);
                    var q2 = new Vector3(c1.x + n1.x * lat1, PaintY, c1.y + n1.y * lat1); var q3 = new Vector3(c0.x + n0.x * lat1, PaintY, c0.y + n0.y * lat1);
                    lb.AddQuad(0, q0, q1, q2, q3, new Vector2(q0.x, q0.z), new Vector2(q1.x, q1.z), new Vector2(q2.x, q2.z), new Vector2(q3.x, q3.z), Vector3.up);
                }
            }
            int cross = 0, stops = 0;
            void Crossing(int k, float s, float width) // 横断歩道（道に直角の縞）と、その前後の停止線
            {
                var r = S.roads[k]; var poly = B.polys[k];
                for (float o = -r.HalfLane + stripe * 0.5f; o + stripe <= r.HalfLane; o += 2f * stripe) Band(poly, s - width * 0.5f, s + width * 0.5f, o, o + stripe);
                cross++;
            }
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k];
                bool sigA = S.nodes[r.a].signal, sigB = S.nodes[r.b].signal;
                float from = B.cut0[k] + (sigA ? 1.6f : 0.6f), to = B.cut1[k] - (sigB ? 1.6f : 0.6f);
                if (r.kind == ShapeRoadKind.Main)
                    for (float s = from; s + dash <= to; s += dash + gap) { if (k == SeasidePlan.BridgeRoad && s + dash > SeasidePlan.BridgeS0 && s < SeasidePlan.BridgeS1) { } Band(poly, s, s + dash, -line * 0.5f, line * 0.5f); }
                foreach (bool atA in new[] { true, false })
                {
                    int nd = atA ? r.a : r.b; if (S.nodes[nd].edge || B.degree[nd] < 2) continue;
                    bool sig = S.nodes[nd].signal; float edge = atA ? B.cut0[k] + 0.12f : B.cut1[k] - 0.12f - 0.5f;
                    if (sig) { Crossing(k, edge + 0.25f, 0.5f); if (atA) Band(poly, edge + 0.625f, edge + 0.625f + stop, -r.HalfLane, 0f); else Band(poly, edge - 0.125f - stop, edge - 0.125f, 0f, r.HalfLane); stops++; continue; }
                    // T字路：細い側の道（海岸通りでない側）に停止線
                    if (S.roads[k].kind == ShapeRoadKind.Narrow && IsMinor(k, nd)) { float e2 = atA ? B.cut0[k] + 0.3f : B.cut1[k] - 0.3f - stop; Band(poly, e2, e2 + stop, atA ? -r.HalfLane : 0f, atA ? 0f : r.HalfLane); stops++; }
                }
            }
            // 人の道が車道を渡る所
            foreach (var (k, s) in PathCrossings()) { Crossing(k, s, 0.75f); }
            var lmesh = Lifted(lb, $"{folder}/RoadLines_Mesh.asset", (x, z) => SeasidePlan.Hr(x, z));
            Put(parent, "白線（中央線・横断歩道・停止線）", lmesh, new[] { paint }, false);
            return $"白線：横断歩道 {cross}、停止線 {stops}";
        }

        /// <summary>T字路で、その道が「突き当たる側」（海岸通りへ出る道、輪の道へ出る登山口への道）か。</summary>
        public static bool IsMinor(int k, int node)
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; if (!B.junctions.TryGetValue(node, out var J)) return false;
            if (J.arms.Count != 3) return false;
            bool mainHere = J.arms.Any(a => S.roads[a.k].kind == ShapeRoadKind.Main);
            if (mainHere) return S.roads[k].kind != ShapeRoadKind.Main;
            return SeasidePlan.Shape.source[k] == "R4"; // J5：登山口への道が、西岸の輪へ出る
        }

        /// <summary>人の道（段1）が、車道を渡る所（道の番号と、道に沿った位置）。</summary>
        public static List<(int k, float s)> PathCrossings()
        {
            var S = SeasidePlan.Shape; var B = SeasidePlan.B; var res = new List<(int, float)>();
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
                for (int i = 1; i < p.pts.Count; i++)
                {
                    var a = SeasidePlan.V(p.pts[i - 1]); var bb = SeasidePlan.V(p.pts[i]);
                    for (int k = 0; k < S.roads.Count; k++)
                    {
                        var poly = B.polys[k];
                        for (int j = 1; j < poly.p.Count; j++)
                        {
                            if (!SegHit(a, bb, poly.p[j - 1], poly.p[j], out float tq)) continue;
                            float s = poly.s[j - 1] + (poly.p[j] - poly.p[j - 1]).magnitude * tq;
                            if (s < B.cut0[k] + 0.5f || s > B.cut1[k] - 0.5f) continue;
                            if (k == SeasidePlan.BridgeRoad && s > SeasidePlan.BridgeS0 - 1 && s < SeasidePlan.BridgeS1 + 1) continue;
                            if (!res.Any(x => x.Item1 == k && Mathf.Abs(x.Item2 - s) < 2f)) res.Add((k, s));
                        }
                    }
                }
            // 道の端で、車道に届いて終わる人の道（P04 と P05 は、海岸通りの同じ所で向かい合う）
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
                foreach (var e in new[] { SeasidePlan.V(p.pts[0]), SeasidePlan.V(p.pts[p.pts.Count - 1]) })
                    for (int k = 0; k < S.roads.Count; k++)
                    {
                        if (S.roads[k].kind != ShapeRoadKind.Main) continue;
                        float s = SeasidePlan.Project(B.polys[k], e); if (Vector2.Distance(B.polys[k].At(s), e) > 1.0f) continue;
                        if (s < B.cut0[k] + 0.5f || s > B.cut1[k] - 0.5f) continue;
                        if (k == SeasidePlan.BridgeRoad && s > SeasidePlan.BridgeS0 - 1 && s < SeasidePlan.BridgeS1 + 1) continue;
                        if (!res.Any(x => x.Item1 == k && Mathf.Abs(x.Item2 - s) < 2f)) res.Add((k, s));
                    }
            // 2026-12-20（その3c-2）：競技場と学校の東の一角では、「道と車道が交わったら自動で白線」をやめて、1つずつ指定する（Dan2EastSide.Crosswalks）
            if (SeasideCompact.On)
            {
                res.RemoveAll(x => Dan2EastSide.InCrosswalkArea(B.polys[x.Item1].At(x.Item2)));
                foreach (var (name, p) in Dan2EastSide.Crosswalks)
                {
                    var q = Dan2NorthLink.P2(p.x, p.y); int bk = -1; float bd = float.MaxValue, bs = 0;
                    for (int k = 0; k < S.roads.Count; k++) { float s = SeasidePlan.Project(B.polys[k], q); float d = Vector2.Distance(B.polys[k].At(s), q); if (d < bd) { bd = d; bk = k; bs = s; } }
                    if (bk >= 0 && bd < 1f) res.Add((bk, bs));
                }
            }
            return res;
        }
        static bool SegHit(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out float tq)
        {
            var r = p2 - p; var s = q2 - q; float den = r.x * s.y - r.y * s.x; tq = 0; if (Mathf.Abs(den) < 1e-8f) return false;
            float t = ((q.x - p.x) * s.y - (q.y - p.y) * s.x) / den; float u = ((q.x - p.x) * r.y - (q.y - p.y) * r.x) / den; tq = u;
            return t >= 0 && t <= 1 && u >= 0 && u <= 1;
        }

        // ================= 人の道・駐車場・広場 =================
        public static string BuildPaths(Transform parent, string folder)
        {
            var mb = new SeasideGround.MB(); var paving = M("M_C3_Paving"); var gravel = SeaTownBuilder.Mat(Cls.Gravel); var dirt = M("M_C3_Soil_Town") ?? M("M_C3_Soil");
            int quads = 0; float len = 0;
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path))
            {
                var pts = p.pts.Select(SeasidePlan.V).ToList(); float hw = (float)p.width * 0.5f;
                bool farm = p.type == "farm_path"; bool east = !farm && (pts.Average(q => q.x) > 128f && p.id != "P07" || p.id == "P03");
                var mat = farm ? dirt : east ? gravel : paving;
                var poly = new ShapePoly(pts);
                for (float s = 0; s < poly.Length - 1e-3f; s += 0.5f)
                {
                    float s1 = Mathf.Min(poly.Length, s + 0.5f); var c0 = poly.At(s); var c1 = poly.At(s1); var n0 = ShapePoly.Left(poly.Dir(s)); var n1 = ShapePoly.Left(poly.Dir(s1));
                    var mid = (c0 + c1) * 0.5f; if (SeasideGround.RF.At(mid.x, mid.y) < 0.02f) continue; // 車道と歩道の帯の上は作らない
                    if (SeasideGround.InRiverStrip(mid.x, mid.y, -2.5f) && !p.id.Equals("P07")) continue;          // 川の上（橋が受け持つ）
                    if (OnBridge(mid)) continue;
                    Vector3 Q(Vector2 c, Vector2 n, float o, float lift) { var q = c + n * o; return new Vector3(q.x, SeasideGround.TerrainY(q.x, q.y) + lift, q.y); }
                    mb.Quad(mat, Q(c0, n0, -hw, 0.012f), Q(c1, n1, -hw, 0.012f), Q(c1, n1, hw, 0.012f), Q(c0, n0, hw, 0.012f)); quads++; len += s1 - s;
                    if (mat != paving) // 縁を網点で地面へ混ぜる（50% → 25%）
                        foreach (float sg in new[] { -1f, 1f })
                        {
                            var m50 = farm ? SeasideWater.DitherMat("seaside_dirt_d50", AssetDatabase.GetAssetPath(dirt.GetTexture("_BaseMap")), 50) : SeaTownBuilder.Mat(Cls.Gravel, 50);
                            var m25 = farm ? SeasideWater.DitherMat("seaside_dirt_d25", AssetDatabase.GetAssetPath(dirt.GetTexture("_BaseMap")), 25) : SeaTownBuilder.Mat(Cls.Gravel, 25);
                            mb.Quad(m50, Q(c0, n0, sg * hw, 0.011f), Q(c1, n1, sg * hw, 0.011f), Q(c1, n1, sg * (hw + 0.16f), 0.011f), Q(c0, n0, sg * (hw + 0.16f), 0.011f));
                            mb.Quad(m25, Q(c0, n0, sg * (hw + 0.16f), 0.011f), Q(c1, n1, sg * (hw + 0.16f), 0.011f), Q(c1, n1, sg * (hw + 0.32f), 0.011f), Q(c0, n0, sg * (hw + 0.32f), 0.011f));
                        }
                }
            }
            mb.Save(parent, "人の道（西岸の敷石・東岸の砂利・あぜ道の土）", $"{folder}/Paths_Mesh.asset", true);
            // 噴水広場（敷石の地面だけ）
            var pl = SeasidePlan.L.SiteOf("S07"); var pm = new SeasideGround.MB(); float plY = SeasidePlan.UY(SeasidePlan.E.PadAt(pl.pos.X, pl.pos.Z).level) + 0.005f;
            Rect((float)(pl.pos.X - pl.sx / 2), (float)(pl.pos.Z - pl.sz / 2), (float)(pl.pos.X + pl.sx / 2), (float)(pl.pos.Z + pl.sz / 2), (x, z) => plY, paving, pm);
            pm.Save(parent, "噴水広場（敷石の地面だけ。噴水は段3）", $"{folder}/Plaza_Mesh.asset", true);
            return $"人の道 {len * 4:F0}m（四角 {quads}）、噴水広場の敷石";
        }
        public static bool OnBridgePublic(Vector2 q) => OnBridge(q);
        static bool OnBridge(Vector2 q)
        {
            foreach (var br in SeasidePlan.L.Bridges) { var a = SeasidePlan.V(br.a); var b = SeasidePlan.V(br.b); var d = (b - a).normalized; float t = Vector2.Dot(q - a, d); float lat = Mathf.Abs(d.x * (q.y - a.y) - d.y * (q.x - a.x)); if (t > 0.2f && t < (b - a).magnitude - 0.2f && lat < (float)br.deckWidth * 0.5f + 0.3f) return true; }
            return false;
        }
        static void Rect(float x0, float z0, float x1, float z1, Func<float, float, float> y, Material m, SeasideGround.MB mb)
        {
            for (float x = x0; x < x1 - 1e-3f; x += 0.5f) for (float z = z0; z < z1 - 1e-3f; z += 0.5f)
                {
                    float xb = Mathf.Min(x1, x + 0.5f), zb = Mathf.Min(z1, z + 0.5f);
                    mb.Quad(m, new Vector3(x, y(x, z), z), new Vector3(x, y(x, zb), zb), new Vector3(xb, y(xb, zb), zb), new Vector3(xb, y(xb, z), z));
                }
        }

        /// <summary>駐車場（登山口 10台・海辺 8台）：舗装（道の高さ）と白線。</summary>
        /// <summary>2026-12-24（森の入口を作り直す）：登山口の駐車場の、歩く人の帯。区画の前（南側）に沿って西へ、入口前の広場で北へ折れて、山道の階段の上り口まで。幅 1.5m の敷石の面と、両わきの白線（5cm×2）。</summary>
        public const float LotWalkW = 0.375f;
        static void LotWalk(SeasideGround.MB mb, Material paint)
        {
            var s = SeasidePlan.L.SiteOf("S11"); var c = SeasidePlan.V(s.pos); float y = SeasideTrail.LotY + 0.003f, yl = y + 0.001f, zs = c.y + (float)s.sz / 2 - 0.1f - 1.25f - 0.03f, z1 = zs - 0.05f, z0 = z1 - LotWalkW, xe = c.x + 5 * 0.625f, xw = SeasideTrail.StairX - LotWalkW / 2, xi = xw + LotWalkW, zn = SeasideTrail.EdgeZ; const float h = 0.0125f; var pav = M("M_C3_Paving");
            Rect(xw, z0, xe, z1, (a, b) => y, pav, mb); Rect(xw, z1, xi, zn, (a, b) => y, pav, mb);
            foreach (var (ax, az, bx, bz) in new[] { (xw - h, z0 - h, xe, z0 + h), (xi - h, z1 - h, xe, z1 + h), (xw - h, z0 + h, xw + h, zn), (xi - h, z1 + h, xi + h, zn) }) mb.Quad(paint, new Vector3(ax, yl, az), new Vector3(ax, yl, bz), new Vector3(bx, yl, bz), new Vector3(bx, yl, az));
        }
        public static string BuildParking(Transform parent, string folder)
        {
            var road = M("M_C3_Road"); var paint = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
            var mb = new SeasideGround.MB(); int stalls = 0;
            var park = SeasidePlan.L.SiteOf("S11"); var sp = SeasideLayout.SeaParkingM;
            foreach (var (cx, cz, sx, sz, n, entryNorth) in new[] { ((float)park.pos.X, (float)park.pos.Z, (float)park.sx, (float)park.sz, 10, false), ((float)sp.c.X / 4, (float)sp.c.Z / 4, (float)sp.sx / 4, (float)sp.sz / 4, 8, true) })
            {
                var pad = SeasidePlan.E.PadAt(cx, cz); float y0 = SeasidePlan.UY(pad.level) + RoadY;
                Rect(cx - sx / 2, cz - sz / 2, cx + sx / 2, cz + sz / 2, (x, z) => y0, road, mb);
                // 区画の白線：奥の側に、2.5m おきに奥行き 5m（入口の反対の側）
                float sw = 0.625f, dep = 1.25f, lw = 0.03f;
                float zr = entryNorth ? cz - sz / 2 + 0.1f : cz + sz / 2 - dep - 0.1f; // 入口の反対の側に、2.5m おきに奥行き 5m
                for (int i = 0; i <= n; i++)
                {
                    float x = cx - n * sw * 0.5f + i * sw;
                    mb.Quad(paint, new Vector3(x - lw, y0 + 0.004f, zr), new Vector3(x - lw, y0 + 0.004f, zr + dep), new Vector3(x + lw, y0 + 0.004f, zr + dep), new Vector3(x + lw, y0 + 0.004f, zr)); if (i < n) stalls++;
                }
                // 区画の手前の線
                float zf = entryNorth ? zr + dep : zr; mb.Quad(paint, new Vector3(cx - n * sw * 0.5f, y0 + 0.004f, zf - lw), new Vector3(cx - n * sw * 0.5f, y0 + 0.004f, zf + lw), new Vector3(cx + n * sw * 0.5f, y0 + 0.004f, zf + lw), new Vector3(cx + n * sw * 0.5f, y0 + 0.004f, zf - lw));
            }
            if (SeasideCompact.On) LotWalk(mb, paint); // 2026-12-24：登山口の駐車場の、歩く人の帯
            mb.Save(parent, "駐車場（舗装と白線）", $"{folder}/Parking_Mesh.asset", true);
            return $"駐車場 2（区画 {stalls}）";
        }
    }
}
