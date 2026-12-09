using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊E：マップの端の道を、芝の板の上に出す。
    /// T2c は、道の先の芝生が丸く欠けないように、端の道を芝生の升（マップ ±20）の外まで延ばし、その先を外の大きな芝の板（y 0）で覆っていた（2026-12-09 塊C）。
    /// ところが、車道（y −0.031）だけが芝の板の下に隠れ、歩道と縁石（y 0.002）は芝の上に出ていた。西の端の「曲がった大通り 1」では、
    /// 芝生の升の端から先 約5マス、車道のない歩道が芝の上に続き、その上にバス停が立っていた（点検：車道が地面の下）。
    /// ここでは、外の芝の板から、道の帯（車道・縁石・歩道の幅）の所を切り抜く（芝の三角形から、道の帯の四角を引く）。道の線の先の端には、車道の高さから芝の高さまでの縁の面を足す。
    /// 平らな地面（T2c_Ground_Mesh）と、高低差の候補の地面（HeightsG の T2c_Ground_0_Mesh）に使う。
    /// </summary>
    public static class RoadEdgeClip
    {
        public const string FlatGround = "Assets/PixelCity/Art/Models/TownShapes/T2c_Ground_Mesh.asset";
        public const string FlatPrefab = "Assets/PixelCity/Prefabs/TownShapes/T2c_Ground.prefab";
        public const string GGround = "Assets/PixelCity/Art/Models/HeightsG/T2c_Ground_0_Mesh.asset";
        const float RoadY = -0.03125f;

        /// <summary>芝生の升の範囲（TownShapeBuilder.BuildGround と同じ）。この外の芝が、外の芝の板。</summary>
        public static Rect FieldRect(TownShapeLayout L) => Rect.MinMaxRect(-20f, -20f, L.W + 20f, L.H + 20f);

        [MenuItem("PixelCity/マップの端の道を芝の板の上に出す（2026-12-10 塊E）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Run());

        public static string Run()
        {
            var L = new TownShapeT2c(); var rect = FieldRect(L); var log = new List<string>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlatPrefab);
            var names = prefab.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "").ToArray();
            int grass = System.Array.IndexOf(names, "M_Grass");
            var B = TownShapeBuilder.PrepareForLife(L);
            var fg = AssetDatabase.LoadAssetAtPath<Mesh>(FlatGround);
            var (c1, e1) = OpenOuterGrass(fg, grass, B, rect, (x, z) => 0f, (x, z) => 0f);
            log.Add($"平らな地面（{FlatGround}）：道の帯を引いた芝の三角形 {c1}、道の先の端の面 {e1}");
            var gg = AssetDatabase.LoadAssetAtPath<Mesh>(GGround);
            if (gg != null)
            {
                var H = HeightsG.Heights();
                var (c3, e3) = OpenOuterGrass(gg, grass, B, rect, (x, z) => (float)H.Road(x, z), (x, z) => (float)H.Ground(x, z));
                log.Add($"高低差の候補の地面（{GGround}）：道の帯を引いた芝の三角形 {c3}、道の先の端の面 {e3}");
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>道の帯の下の芝を下げる量（高低差の候補だけ）。</summary>
        public const float GrassSink = 0.006f;

        /// <summary>2026-12-10 塊E：NewTown_G・NewTownLife_G の地面（T2c_Ground_0_Mesh）に、一度だけかける（HeightsG.Build は、作るときに同じことをする）。</summary>
        public static string SinkG()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlatPrefab);
            var names = prefab.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "").ToArray();
            var gg = AssetDatabase.LoadAssetAtPath<Mesh>(GGround);
            int n = SinkGrassUnderRoads(gg, System.Array.IndexOf(names, "M_Grass"), TownShapeBuilder.PrepareForLife(new TownShapeT2c()), GrassSink);
            AssetDatabase.SaveAssets();
            return $"高低差の候補の地面：道の帯の下の芝の頂点 {n} を {GrassSink} 下げた";
        }

        /// <summary>
        /// grass の小メッシュの頂点のうち、道の帯（車道＋縁石＋歩道または石の縁。帯の端より 0.01 内側）の下にあるものを drop 下げる。ほかの小メッシュと共有する頂点は動かさない。
        /// 坂（高低差の候補）では、芝と道で三角形の分け方が違い、道の縁の下の芝が、縁の上に出ることがある。平らな地面では要らない。
        /// </summary>
        public static int SinkGrassUnderRoads(Mesh m, int grass, TownShapeBuilder.Built B, float drop)
        {
            var vs = m.vertices; var used = new bool[vs.Length]; var other = new bool[vs.Length];
            for (int s = 0; s < m.subMeshCount; s++) foreach (int i in m.GetTriangles(s)) { if (s == grass) used[i] = true; else other[i] = true; }
            var roads = new List<(List<Vector2> p, float[] s, float c0, float c1, float wl, float wr, Rect box)>();
            for (int k = 0; k < B.polys.Count; k++)
            {
                var r = B.L.roads[k]; var poly = B.polys[k]; float wl = r.HalfLane + r.Side(true), wr = r.HalfLane + r.Side(false);
                var box = Rect.MinMaxRect(poly.p.Min(q => q.x) - 2f, poly.p.Min(q => q.y) - 2f, poly.p.Max(q => q.x) + 2f, poly.p.Max(q => q.y) + 2f);
                roads.Add((poly.p, poly.s, B.cut0[k], B.cut1[k], wl, wr, box));
            }
            int moved = 0;
            for (int i = 0; i < vs.Length; i++)
            {
                if (!used[i] || other[i]) continue;
                var q = new Vector2(vs[i].x, vs[i].z); bool under = false;
                foreach (var rd in roads)
                {
                    if (!rd.box.Contains(q)) continue;
                    for (int j = 1; j < rd.p.Count && !under; j++)
                    {
                        var a = rd.p[j - 1]; var b = rd.p[j]; var ab = b - a; float L = ab.magnitude; if (L < 1e-5f) continue; var d = ab / L;
                        float t = Vector2.Dot(q - a, d); if (t < 0f || t > L) continue;
                        float s = rd.s[j - 1] + t; if (s < rd.c0 || s > rd.c1) continue;
                        float lat = Cross(d, q - a); // 左が正
                        if (lat < rd.wl - 0.01f && lat > -(rd.wr - 0.01f)) under = true;
                    }
                    if (under) break;
                }
                if (under) { vs[i].y -= drop; moved++; }
            }
            m.vertices = vs; m.RecalculateBounds(); EditorUtility.SetDirty(m);
            return moved;
        }

        struct V { public Vector3 p, n; public Vector2 uv; public Vector4 t; }
        static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t), t = Vector4.Lerp(a.t, b.t, t) };
        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>
        /// grass の小メッシュのうち、rect の外の三角形（外の芝の板）から、端の道の帯（車道＋縁石＋歩道の幅。rect の外にかかる区間）を引く。
        /// 道の線の先の端が rect の外にあるときは、そこに、車道の高さ（road＋RoadY）から芝の高さ（ground）までの縁の面（道の側を向く）を足す。
        /// </summary>
        public static (int cut, int faces) OpenOuterGrass(Mesh m, int grass, TownShapeBuilder.Built B, Rect rect, System.Func<float, float, float> road, System.Func<float, float, float> ground)
        {
            // ---- 道の帯の四角（rect の外にかかる区間）と、道の先の端 ----
            var bands = new List<Vector2[]>(); var ends = new List<(Vector2 a, Vector2 b, Vector2 toRoad)>();
            bool Out(Vector2 p) => !rect.Contains(p);
            for (int k = 0; k < B.polys.Count; k++)
            {
                var r = B.L.roads[k]; var poly = B.polys[k]; float h = r.HalfLane, wl = h + r.Side(true), wr = h + r.Side(false);
                var st = poly.Stations(B.cut0[k], B.cut1[k]);
                for (int q = 0; q + 1 < st.Count; q++)
                {
                    Vector2 c0 = poly.At(st[q]), c1 = poly.At(st[q + 1]), n0 = ShapePoly.Left(poly.Dir(st[q])), n1 = ShapePoly.Left(poly.Dir(st[q + 1]));
                    var quad = new[] { c0 - n0 * wr, c1 - n1 * wr, c1 + n1 * wl, c0 + n0 * wl };
                    if (quad.Any(Out)) bands.Add(quad);
                }
                foreach (bool atEnd in new[] { false, true })
                {
                    float s = atEnd ? B.cut1[k] : B.cut0[k]; var c = poly.At(s); if (!Out(c)) continue;
                    var d = poly.Dir(s); var n = ShapePoly.Left(d); var toRoad = atEnd ? -d : d;
                    ends.Add((c - n * h, c + n * h, toRoad));
                }
            }
            var vs = new List<Vector3>(); m.GetVertices(vs); var ns = new List<Vector3>(); m.GetNormals(ns); var us = new List<Vector2>(); m.GetUVs(0, us); var ts = new List<Vector4>(); m.GetTangents(ts);
            bool hasT = ts.Count == vs.Count;
            V Get(int i) => new V { p = vs[i], n = ns[i], uv = us[i], t = hasT ? ts[i] : Vector4.zero };
            int Add(V v) { vs.Add(v.p); ns.Add(v.n); us.Add(v.uv); if (hasT) ts.Add(v.t); return vs.Count - 1; }
            var subs = new List<int[]>(); for (int s = 0; s < m.subMeshCount; s++) subs.Add(m.GetTriangles(s));
            var gt = subs[grass]; var outT = new List<int>(gt.Length); int cut = 0;
            // 凸の多角形 poly を、線 a→b の片側（sign 側）だけに切る
            List<V> Half(List<V> poly, Vector2 a, Vector2 b, float sign)
            {
                var res = new List<V>(); if (poly.Count == 0) return res;
                float D(V v) => sign * Cross(b - a, new Vector2(v.p.x, v.p.z) - a);
                for (int i = 0; i < poly.Count; i++)
                {
                    var p = poly[i]; var q = poly[(i + 1) % poly.Count]; float dp = D(p), dq = D(q);
                    if (dp >= 0f) res.Add(p);
                    if ((dp >= 0f) != (dq >= 0f)) res.Add(Lerp(p, q, dp / (dp - dq)));
                }
                return res;
            }
            float Area(List<V> poly) { float a = 0; for (int i = 0; i < poly.Count; i++) { var p = poly[i].p; var q = poly[(i + 1) % poly.Count].p; a += p.x * q.z - q.x * p.z; } return Mathf.Abs(a) * 0.5f; }
            for (int i = 0; i + 2 < gt.Length; i += 3)
            {
                var tri = new List<V> { Get(gt[i]), Get(gt[i + 1]), Get(gt[i + 2]) };
                var cen = new Vector2((tri[0].p.x + tri[1].p.x + tri[2].p.x) / 3f, (tri[0].p.z + tri[1].p.z + tri[2].p.z) / 3f);
                float x0 = tri.Min(v => v.p.x), x1 = tri.Max(v => v.p.x), z0 = tri.Min(v => v.p.z), z1 = tri.Max(v => v.p.z);
                var hit = rect.Contains(cen) ? new List<Vector2[]>() : bands.Where(qd => qd.Max(p => p.x) > x0 && qd.Min(p => p.x) < x1 && qd.Max(p => p.y) > z0 && qd.Min(p => p.y) < z1).ToList();
                if (hit.Count == 0) { outT.Add(gt[i]); outT.Add(gt[i + 1]); outT.Add(gt[i + 2]); continue; }
                cut++;
                var pieces = new List<List<V>> { tri };
                foreach (var qd in hit)
                {
                    float orient = Mathf.Sign(Cross(qd[1] - qd[0], qd[2] - qd[0]));
                    var next = new List<List<V>>();
                    foreach (var pc in pieces)
                    {
                        var rest = pc;
                        for (int e = 0; e < 4 && rest.Count >= 3; e++)
                        {
                            var a = qd[e]; var b = qd[(e + 1) % 4];
                            var outside = Half(rest, a, b, -orient); if (outside.Count >= 3 && Area(outside) > 1e-6f) next.Add(outside);
                            rest = Half(rest, a, b, orient);
                        }
                        // rest は道の帯の中：捨てる
                    }
                    pieces = next;
                }
                foreach (var pc in pieces)
                {
                    int i0 = Add(pc[0]);
                    for (int k = 1; k + 1 < pc.Count; k++) { int i1 = Add(pc[k]), i2 = Add(pc[k + 1]); outT.Add(i0); outT.Add(i1); outT.Add(i2); }
                }
            }
            // ---- 道の先の端の縁（車道の高さ → 芝の高さ。道の側を向く） ----
            int faces = 0;
            foreach (var (A, Bp, toRoad) in ends)
            {
                var nrm = new Vector3(toRoad.x, 0f, toRoad.y);
                int n = Mathf.Max(1, Mathf.CeilToInt((Bp - A).magnitude / 0.25f));
                for (int q = 0; q < n; q++)
                {
                    var a = Vector2.Lerp(A, Bp, (float)q / n); var b = Vector2.Lerp(A, Bp, (q + 1f) / n);
                    var p0 = new Vector3(a.x, road(a.x, a.y) + RoadY, a.y); var p1 = new Vector3(b.x, road(b.x, b.y) + RoadY, b.y);
                    var p2 = new Vector3(b.x, ground(b.x, b.y), b.y); var p3 = new Vector3(a.x, ground(a.x, a.y), a.y);
                    if (p3.y <= p0.y + 0.001f && p2.y <= p1.y + 0.001f) continue;
                    int b0 = vs.Count;
                    foreach (var p in new[] { p0, p1, p2, p3 }) { vs.Add(p); ns.Add(nrm); us.Add(new Vector2(Vector2.Dot(new Vector2(p.x, p.z), new Vector2(-toRoad.y, toRoad.x)), p.y)); if (hasT) ts.Add(new Vector4(1, 0, 0, 1)); }
                    // 表（Unity は、Cross(p1−p0, p2−p0) の向き）が道の側を向く順に並べる
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), nrm) > 0f) outT.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
                    else outT.AddRange(new[] { b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 });
                    faces++;
                }
            }
            subs[grass] = outT.ToArray();
            if (vs.Count > 65535) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); if (hasT) m.SetTangents(ts);
            m.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s, false);
            m.RecalculateBounds(); EditorUtility.SetDirty(m);
            return (cut, faces);
        }
    }
}
