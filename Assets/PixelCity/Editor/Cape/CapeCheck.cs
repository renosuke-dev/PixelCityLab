using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台）：土台の確かめ。開いている岬のシーンの形（MeshFilter）を、計算だけで調べる。シーンは変えない。
    /// - Holes：4つの向きから、画面の1画素ごとに、いちばん手前の面を求める。それが裏向き（描かれない面）なら、中が見えている＝穴。両面の材質（草・葉）は除く。
    /// - Stairs：階段の1段ごとに、上に人の背丈の高さまで物がないか、段の高さが決めた数字と同じかを調べる。
    /// - Untextured：絵のない材質の面。
    /// </summary>
    public static class CapeCheck
    {
        struct Tri { public Vector3 a, b, c; public int obj; }
        static List<Tri> Collect(out List<string> names, Func<Renderer, Material, bool> use)
        {
            names = new List<string>(); var o = new List<Tri>();
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var r = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh; if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy || m == null) continue; var v = m.vertices; var w = mf.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = w.MultiplyPoint3x4(v[i]); bool flip = w.determinant < 0; int id = -1;
                for (int s = 0; s < m.subMeshCount; s++) { var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (mat == null || !use(r, mat)) continue; if (id < 0) { id = names.Count; names.Add((mf.transform.parent ? mf.transform.parent.name + "/" : "") + mf.name); } var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) o.Add(new Tri { a = v[t[i]], b = v[t[flip ? i + 2 : i + 1]], c = v[t[flip ? i + 1 : i + 2]], obj = id }); }
            }
            return o;
        }
        static bool Solid(Renderer r, Material m) => (!m.HasProperty("_Cull") || m.GetFloat("_Cull") == 2f) && (!m.HasProperty("_AlphaClip") || m.GetFloat("_AlphaClip") == 0f) && m.renderQueue < 2500;

        public static string Holes(float dist)
        {
            const int W = 1280, H = 720; var tris = Collect(out var names, Solid); var sb = new StringBuilder($"面 {tris.Count}\n"); float px = H * 0.5f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad);
            for (int k = 0; k < 4; k++)
            {
                var rot = Quaternion.Euler(P.Pitch, P.Yaw + k * 90, 0); var eye = CapeBuilder.Focus - rot * Vector3.forward * (k == 0 ? dist : dist * 1.12f); var inv = Quaternion.Inverse(rot); var z = new float[W * H]; var hit = new int[W * H]; // z は 1/奥行き。hit は、表なら 物の番号+1、裏ならその負
                foreach (var t in tris)
                {
                    Vector3 a = inv * (t.a - eye), b = inv * (t.b - eye), c = inv * (t.c - eye); if (a.z < 0.1f || b.z < 0.1f || c.z < 0.1f) continue; float ax = W * 0.5f + a.x / a.z * px, ay = H * 0.5f + a.y / a.z * px, bx = W * 0.5f + b.x / b.z * px, by = H * 0.5f + b.y / b.z * px, cx = W * 0.5f + c.x / c.z * px, cy = H * 0.5f + c.y / c.z * px;
                    float det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay); if (Mathf.Abs(det) < 1e-5f) continue; bool front = det < 0; int x0 = Mathf.Max(0, (int)Mathf.Min(ax, Mathf.Min(bx, cx))), x1 = Mathf.Min(W - 1, (int)Mathf.Max(ax, Mathf.Max(bx, cx)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(ay, Mathf.Min(by, cy))), y1 = Mathf.Min(H - 1, (int)Mathf.Max(ay, Mathf.Max(by, cy)) + 1); float ia = 1f / a.z, ib = 1f / b.z, ic = 1f / c.z;
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - ax) * (cy - ay) - (cx - ax) * (qy - ay)) / det, v = ((bx - ax) * (qy - ay) - (qx - ax) * (by - ay)) / det; if (u < 0 || v < 0 || u + v > 1) continue; float d = ia + (ib - ia) * u + (ic - ia) * v; int i = y * W + x; if (d > z[i]) { z[i] = d; hit[i] = front ? t.obj + 1 : -(t.obj + 1); } }
                }
                var back = hit.Select((h, i) => (h, i)).Where(q => q.h < 0).ToList(); sb.AppendLine($"向き {P.Yaw + k * 90}°：物のある画素 {hit.Count(h => h != 0)}、裏の面が手前の画素 {back.Count}" + (back.Count > 0 ? "　" + string.Join("、", back.GroupBy(q => q.h).OrderByDescending(g => g.Count()).Take(6).Select(g => $"{names[-g.Key - 1]} {g.Count()}（例 {g.First().i % W},{H - 1 - g.First().i / W}）")) : ""));
            }
            return sb.ToString();
        }

        /// <summary>真下へ下ろした線が、最初に当たる高さ（ドット）と物。from：始める高さ（ドット）。</summary>
        static (float y, int obj) Down(List<Tri> t, Vector3 p, float from)
        {
            float best = -1e9f; int o = -1; float top = from * P.D; foreach (var q in t) { float d = (q.b.x - q.a.x) * (q.c.z - q.a.z) - (q.c.x - q.a.x) * (q.b.z - q.a.z); if (Mathf.Abs(d) < 1e-9f) continue; float u = ((p.x - q.a.x) * (q.c.z - q.a.z) - (q.c.x - q.a.x) * (p.z - q.a.z)) / d, v = ((q.b.x - q.a.x) * (p.z - q.a.z) - (p.x - q.a.x) * (q.b.z - q.a.z)) / d; if (u < 0 || v < 0 || u + v > 1) continue; float y = q.a.y + (q.b.y - q.a.y) * u + (q.c.y - q.a.y) * v; if (y <= top && y > best) { best = y; o = q.obj; } } return (best / P.D, o);
        }
        /// <summary>階段と踊り場：段の高さ、つながり、ふさぐ物。幅の中の 7点 × 1段ごと。</summary>
        public static string Stairs()
        {
            var all = Collect(out var names, (r, m) => true); var sb = new StringBuilder(); int bad = 0, n = 0; var why = new List<string>(); float prev = P.Quay, maxRise = 0; var line = new List<(Vector2 p, float y, string s)>(); int nl = Mathf.RoundToInt((P.Mid - P.Quay) / P.Riser), nh = Mathf.RoundToInt((P.Up - P.Mid) / P.Riser); float U = 1f / P.Person; float rl = P.LowStair.x + ((nl - 1) * P.Tread + 4f) * U;
            line.Add((new Vector2(P.LowStair.x - 0.3f, P.LowStair.y), P.Quay, "岸壁")); for (int i = 0; i < nl; i++) line.Add((new Vector2(P.LowStair.x + (i * P.Tread + (i == nl - 1 ? 2f : 5f)) * U, P.LowStair.y), P.Quay + (i + 1) * P.Riser, $"下 {i + 1}段目")); foreach (float x in new[] { 0.3f, 0.75f, 1.2f }) line.Add((new Vector2(rl + x, P.LowStair.y), P.Mid, "踊り場"));
            line.Add((new Vector2(P.HighStair.x + 0.3f, P.HighStair.y), P.Mid, "中の段")); for (int i = 0; i < nh; i++) line.Add((new Vector2(P.HighStair.x - (i * P.Tread + (i == nh - 1 ? 2f : 5f)) * U, P.HighStair.y), P.Mid + (i + 1) * P.Riser, $"上 {i + 1}段目")); line.Add((new Vector2(P.HighStair.x - ((nh - 1) * P.Tread + 4f) * U - 0.35f, P.HighStair.y), P.Up, "上の段"));
            foreach (var (p, y, s) in line) { maxRise = Mathf.Max(maxRise, Mathf.Abs(y - prev)); prev = y; for (int k = 0; k < 7; k++) { n++; var q = p + new Vector2(0, (4f + k * (P.StairW - 8f) / 6f) * U); var h = Down(all, P.W(q), y + P.Person); if (Mathf.Abs(h.y - y) > 1.2f) { bad++; if (why.Count < 12) why.Add($"{s} の {k + 1}点目：高さ {h.y:F1}（決めた高さ {y}）{(h.obj >= 0 ? names[h.obj] : "なし")}"); } } }
            return $"調べた点 {n}、高さが合わない・上に物がある点 {bad}、となりとの高さの差の最大 {maxRise}ドット\n" + string.Join("\n", why);
        }

        /// <summary>空けておく所（家 3軒分、岸壁の真ん中）が、平らか。円の中を 0.15 ごと。</summary>
        public static string Keep()
        {
            var all = Collect(out var names, Solid); var sb = new StringBuilder(); foreach (var (c, y, s) in P.KeepMid.Select((k, i) => (k, P.Mid, $"中の段 {i + 1}")).Append((P.KeepQuay, P.Quay, "岸壁"))) { int n = 0, bad = 0; var who = new Dictionary<string, int>(); for (float r = -c.z; r <= c.z; r += 0.15f) for (float f = -c.z; f <= c.z; f += 0.15f) { if (r * r + f * f > c.z * c.z) continue; n++; var h = Down(all, P.W(c.x + r, c.y + f), y + P.Person * 1.6f); if (Mathf.Abs(h.y - y) > 2f) { bad++; string k = h.obj >= 0 ? names[h.obj] : "なし"; who[k] = (who.TryGetValue(k, out int q) ? q : 0) + 1; } } sb.AppendLine($"{s}（中心 {c.x},{c.y}、半径 {c.z}）：点 {n}、平らでない {bad} {string.Join("、", who.Select(w => w.Key + " " + w.Value))}"); }
            return sb.ToString();
        }

        public static string Untextured()
        {
            int faces = 0, line = 0; var o = new List<string>(); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { var m = r.GetComponent<MeshFilter>()?.sharedMesh; if (m == null || !r.enabled) continue; for (int s = 0; s < m.subMeshCount; s++) { var mat = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (mat != null && (!mat.HasProperty("_BaseMap") || mat.GetTexture("_BaseMap") != null)) continue; if (mat != null && mat.name.StartsWith("M_Line_")) { line += (int)m.GetIndexCount(s) / 3; continue; } faces += (int)m.GetIndexCount(s) / 3; o.Add($"{(r.transform.parent ? r.transform.parent.name + "/" : "")}{r.name}:{(mat ? mat.name : "材質なし")}"); } }
            return $"絵のない面 {faces}（{string.Join("、", o.Distinct().Take(12))}）。ほかに、今ある部品の縁の線（1色の材質。標準の作り）{line}";
        }
    }
}
