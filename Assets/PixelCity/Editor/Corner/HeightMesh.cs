using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊G：平らな地面のメッシュに、高さ（関数）を付ける。
    /// 三角形を、x と z の決まった線（格子）で切ってから、各頂点を高さの分だけ上下させる。
    /// 線の位置は三角形ではなく世界の座標で決まるので、となりの三角形と共有する辺は同じ所で切られ、すき間ができない（T字の継ぎ目ができない）。
    /// 上を向いた面（法線の y が 0.7 より大きい）は、高さの傾きから法線を求め直す。縦の面（縁石の側面など）は、そのまま上下させる（高さは保つ）。
    /// </summary>
    public static class HeightMesh
    {
        struct V { public Vector3 p, n; public Vector4 t; public Vector2 uv; }
        static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t), t = Vector4.Lerp(a.t, b.t, t), uv = Vector2.Lerp(a.uv, b.uv, t) };

        static List<V> Clip(List<V> poly, int axis, float c, bool keepGreater)
        {
            var res = new List<V>(poly.Count + 2);
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                float da = (axis == 0 ? a.p.x : a.p.z) - c, db = (axis == 0 ? b.p.x : b.p.z) - c;
                if (!keepGreater) { da = -da; db = -db; }
                bool ina = da >= 0f, inb = db >= 0f;
                if (ina) res.Add(a);
                if (ina != inb) { float t = da / (da - db); res.Add(Lerp(a, b, t)); }
            }
            return res;
        }

        /// <summary>軸の切る線：step おきの線と、extra（細かく切りたい所の線）。</summary>
        static List<float> Cuts(float min, float max, float step, IList<float> extra)
        {
            var cuts = new List<float>();
            for (float c = Mathf.Floor(min / step) * step + step; c < max - 1e-5f; c += step) if (c > min + 1e-5f) cuts.Add(c);
            if (extra != null) foreach (var e in extra) if (e > min + 1e-5f && e < max - 1e-5f) cuts.Add(e);
            cuts.Sort();
            for (int i = cuts.Count - 1; i > 0; i--) if (cuts[i] - cuts[i - 1] < 1e-4f) cuts.RemoveAt(i);
            return cuts;
        }

        static IEnumerable<List<V>> Slices(List<V> poly, int axis, float step, IList<float> extra)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in poly) { float c = axis == 0 ? v.p.x : v.p.z; min = Mathf.Min(min, c); max = Mathf.Max(max, c); }
            var cuts = Cuts(min, max, step, extra);
            if (cuts.Count == 0) { yield return poly; yield break; }
            var rest = poly;
            foreach (var c in cuts)
            {
                var lo = Clip(rest, axis, c, false);
                if (lo.Count >= 3) yield return lo;
                rest = Clip(rest, axis, c, true);
                if (rest.Count < 3) yield break;
            }
            if (rest.Count >= 3) yield return rest;
        }

        /// <summary>
        /// src（ローカル座標、変換 l2w）の三角形を、x・z の格子（step。extraX は x の追加の線）で切り、height(x, z) の分だけ上下させた新しいメッシュを返す。
        /// drop(submesh, 切ったあとの小片の中心の世界の座標) が true の小片は捨てる（橋の上の道など）。 remap は、三角形を入れる先の submesh（省くと同じ submesh）。 extraZ は z の追加の線。dropSlice（切ったあとの小片の中心）が true の小片は捨てる（ほかの地面の下に隠れる所）。
        /// </summary>
        public static Mesh Displace(Mesh src, Matrix4x4 l2w, Func<int, Func<float, float, float>> heightFor, float step, IList<float> extraX, Func<int, Vector3, bool> drop, out int trisIn, out int trisOut, Func<int, Vector3, int> remap = null, IList<float> extraZ = null, Func<Vector3, bool> dropSlice = null)
        {
            var w2l = l2w.inverse;
            var pv = src.vertices; var nv = src.normals; var tv = src.tangents; var uv = src.uv;
            bool hasN = nv != null && nv.Length == pv.Length, hasT = tv != null && tv.Length == pv.Length, hasUV = uv != null && uv.Length == pv.Length;
            var outP = new List<Vector3>(); var outN = new List<Vector3>(); var outT = new List<Vector4>(); var outUV = new List<Vector2>();
            var subs = new List<int>[src.subMeshCount];
            var weld = new Dictionary<(int, int, int, int, int, int, int, int), int>();
            trisIn = 0; trisOut = 0;
            for (int s = 0; s < src.subMeshCount; s++) subs[s] = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var h = heightFor(s);
                var tri = src.GetTriangles(s);
                weld.Clear();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    trisIn++;
                    var poly = new List<V>(3);
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tri[i + k];
                        var wp = l2w.MultiplyPoint3x4(pv[vi]);
                        var wn = hasN ? l2w.MultiplyVector(nv[vi]).normalized : Vector3.up;
                        var wt = hasT ? (Vector4)l2w.MultiplyVector(tv[vi]) : new Vector4(1, 0, 0, 1); if (hasT) wt.w = tv[vi].w;
                        poly.Add(new V { p = wp, n = wn, t = wt, uv = hasUV ? uv[vi] : Vector2.zero });
                    }
                    var cen = (poly[0].p + poly[1].p + poly[2].p) / 3f;
                    foreach (var sx in Slices(poly, 0, step, extraX))
                        foreach (var sz in Slices(sx, 2, step, extraZ))
                        {
                            var sc = Vector3.zero; foreach (var v in sz) sc += v.p; sc /= sz.Count; if (dropSlice != null && dropSlice(sc)) continue; if (drop != null && drop(s, sc)) continue;
                            int ts = remap != null ? remap(s, sc) : s; // 入れる先の submesh（川の溝にかかる畑の土を芝に、など。切ったあとの小片ごと）
                            // 扇で三角形に分ける
                            var idx = new int[sz.Count];
                            for (int k = 0; k < sz.Count; k++)
                            {
                                var v = sz[k];
                                float y = h(v.p.x, v.p.z);
                                var p = v.p + Vector3.up * y;
                                var n = v.n;
                                if (n.y > 0.7f)
                                {
                                    const float e = 0.05f;
                                    float dx = (h(v.p.x + e, v.p.z) - h(v.p.x - e, v.p.z)) / (2f * e), dz = (h(v.p.x, v.p.z + e) - h(v.p.x, v.p.z - e)) / (2f * e);
                                    var tilt = new Vector3(-dx, 1f, -dz).normalized;
                                    n = Quaternion.FromToRotation(Vector3.up, tilt) * n;
                                }
                                var lp = w2l.MultiplyPoint3x4(p); var ln = w2l.MultiplyVector(n).normalized; var lt = (Vector4)w2l.MultiplyVector(v.t); lt.w = v.t.w;
                                var key = (Mathf.RoundToInt(lp.x * 20000f), Mathf.RoundToInt(lp.y * 20000f), Mathf.RoundToInt(lp.z * 20000f), Mathf.RoundToInt(v.uv.x * 20000f), Mathf.RoundToInt(v.uv.y * 20000f), Mathf.RoundToInt(ln.x * 500f), Mathf.RoundToInt(ln.y * 500f), Mathf.RoundToInt(ln.z * 500f));
                                if (!weld.TryGetValue(key, out int vi))
                                {
                                    vi = outP.Count; weld[key] = vi;
                                    outP.Add(lp); outN.Add(ln); outT.Add(lt); outUV.Add(v.uv);
                                }
                                idx[k] = vi;
                            }
                            for (int k = 1; k + 1 < idx.Length; k++)
                            {
                                if (idx[0] == idx[k] || idx[k] == idx[k + 1] || idx[0] == idx[k + 1]) continue;
                                subs[ts].Add(idx[0]); subs[ts].Add(idx[k]); subs[ts].Add(idx[k + 1]); trisOut++;
                            }
                        }
                }
            }
            var m = new Mesh { name = src.name + "_Heights", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(outP); m.SetNormals(outN); if (hasT) m.SetTangents(outT); m.SetUVs(0, outUV);
            m.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            return m;
        }
    }
}
