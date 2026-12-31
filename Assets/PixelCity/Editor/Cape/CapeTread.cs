using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段1 その5 の C。案63 → 段2 その1c の B で作り直した）：踏み跡＝細い土の道。
    /// 1. Trails：3本（通る回数の多い順。回数は、段1 その5 で、行き先 14か所を結ぶ道を計算して数えた。その計算は、コミット f37d673b の CapeTread.Plan）。幅は1本の中で一定、なめらかな曲線。
    /// 2. Put：今ある土の道（CapeBuilder の Ground）と、同じ絵・同じ縁の作り（4ドットごとの四角い段）で張る。道と草地は、はっきり分ける（まばらな草の段は、ない）。今ある道とつながる所と、行き先で、少し広がり、先は丸い。
    /// 2b. Fill：道と細い道の、四角の継ぎ目にできる、数ドットの草の点を、土で埋める（今ある道の形は、変えない）。
    /// 3. Thin：道と細い道に近い、草花の群れを離し、草の群れを、小さく、低くする。場所の表（Cape_Plants.txt）の行は、そのまま（沢の低木 CapePlants.Aside と同じやり方）。
    /// 歩ける所の表には、関係しない（「草と花」の下に置く）。家・倉庫の場所の中は、通らない。
    /// </summary>
    public static class CapeTread
    {
        const float D = P.D, Per = P.Person;
        /// <summary>false にすると、踏み跡のない岬を作る（比べる時用。メニュー 2j）。</summary>
        public static bool On = true;
        /// <summary>踏み跡の細い道（下の Base の3本）を張るか。段2 その3 の D3（2026-12-31。本人：「無駄な道に見えます」）で、やめた。計算と場所は、残してある。扉の前の短い道（CapeHouses.Trails）は、これに関係なく張る。</summary>
        public static bool Narrow = false;
        /// <summary>幅の半分（ドット。22ドット＝0.41P）、端の広がり（倍）と、広がりの長さ（P）。Clear：道と細い道の縁から、草花の群れを離す幅（P）。</summary>
        public const float Half = 11f, Flare = 1.45f, FlareL = 0.42f, Clear = 0.30f;
        /// <summary>細い道：名前、上の段か、線の点（割り付け）、始まりと終わりが、今ある道の中か（中なら、丸い先は付けない）。</summary>
        public sealed class Trail { public string name; public bool top, in0, in1; public Vector2[] line; }
        static Trail T(string n, bool top, bool in0, bool in1, params float[] v) => Make(n, top, in0, in1, Enumerable.Range(0, v.Length / 2).Select(i => new Vector2(v[2 * i], v[2 * i + 1])).ToArray());
        public static Trail Make(string n, bool top, bool in0, bool in1, Vector2[] v) => new Trail { name = n, top = top, in0 = in0, in1 = in1, line = P.Smooth(v, 4f / Per).ToArray() };
        /// <summary>張る細い道の全部：建物を入れたとき（段2 その2）の、扉の前から道までの3本。Narrow なら、下の3本も。</summary>
        public static Trail[] Trails { get { int k = (Narrow ? 1 : 0) + (CapeHouses.On ? 2 : 0); if (_all == null || _key != k) { _key = k; _all = (Narrow || !CapeHouses.On ? Base : new Trail[0]).Concat(CapeHouses.On ? CapeHouses.Trails : new Trail[0]).ToArray(); } return _all; } } static Trail[] _all; static int _key; /* 建物を入れる前の岬（メニュー 2l など）は、前のまま3本 */
        static readonly Trail[] Base =
        {
            T("家の場所1・2 の前 → 上の階段の下", false, true, true, 0.45f, 0.20f, 0.90f, 0.62f, 1.10f, 1.45f, 1.10f, 2.45f, 1.30f, 3.35f, 1.72f, 4.08f),
            T("灯台の前の道 → 滝が見える縁", true, true, false, -7.62f, -0.30f, -7.86f, -0.95f, -7.66f, -1.70f, -7.76f, -2.50f),
            T("家の場所3 の前 → 上の階段の下", false, true, true, 5.45f, 0.95f, 4.95f, 1.42f, 4.35f, 1.95f, 3.85f, 2.62f, 3.10f, 3.02f, 2.34f, 2.98f)
        };
        /// <summary>道のりの割合での、幅の半分（ドット）：両端で、少し広がる。</summary>
        static float Wide(Trail t, int i) { int n = t.line.Length - 1; float s = 4f / Per, a = i * s / FlareL, b = (n - i) * s / FlareL; return Half * (1f + (Flare - 1f) * Mathf.Max(Mathf.Exp(-a * a), Mathf.Exp(-b * b))); }

        /// <summary>細い道の縁までの距離（P。中は 0）。</summary>
        public sealed class Map
        {
            public float Gap(Vector2 q, bool top) { float w = 9f; foreach (var t in Trails) if (t.top == top) for (int i = 0; i < t.line.Length; i++) w = Mathf.Min(w, (t.line[i] - q).magnitude - Wide(t, i) / Per); return Mathf.Max(0f, w); }
        }
        public static Map Plan() => new Map();

        /// <summary>結果（報告用）。</summary>
        public static string Last = "";
        public static string Put(CapePlants.Land land, Func<string, Transform> root)
        {
            var dirt = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_sea_trail_dirt.mat"); var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(dirt)); var rng = new System.Random(20261231); Vector2 U(Vector3 p) => new Vector2(p.x, p.z); var quads = new List<(bool top, Vector2[] q)>(); string log = "\n細い道："; int nth = 0; foreach (var t in Trails)
            {
                // 高さは、今ある道（地面から 0.4＋0.12×番号 ドット）の、すぐ上。今ある道と同じ、4ドットごとの四角い段。右と左の縁を、2ドットまで、不ぞろいに
                float y = (t.top ? P.Up : P.Mid) + 0.4f + (4 + nth++) * 0.12f; var c = t.line; int n = c.Length - 1; void Step(Vector2 a, Vector2 e, float half, int rough) { Vector2 u = (e - a).normalized, s = new Vector2(-u.y, u.x) / Per; float l = half + rng.Next(-rough, rough + 1), r = half + rng.Next(-rough, rough + 1); Vector2 pa = a - s * r, pb = a + s * l, pg = e + s * l + u * 0.01f, ph = e - s * r + u * 0.01f; quads.Add((t.top, new[] { pa, pb, pg, ph })); Vector3 A = P.W(pa, y), B = P.W(pb, y), G = P.W(pg, y), H = P.W(ph, y); b.AddQuadFacing(0, A, B, G, H, U(A), U(B), U(G), U(H), Vector3.up); }
                for (int i = 0; i < n; i++) Step(c[i], c[i + 1], Mathf.Round((Wide(t, i) + Wide(t, i + 1)) * 0.5f), 2);
                void Cap(Vector2 at, Vector2 d, float half) { const float s = 2f; for (float x = 0f; x < half; x += s) { float w = Mathf.Sqrt(Mathf.Max(0f, half * half - (x + s * 0.5f) * (x + s * 0.5f))); if (w > 1f) Step(at + d * (x / Per), at + d * ((x + s) / Per), Mathf.Round(w), 0); } } // 丸い先
                if (!t.in0) Cap(c[0], (c[0] - c[1]).normalized, Wide(t, 0)); if (!t.in1) Cap(c[n], (c[n] - c[n - 1]).normalized, Wide(t, n));
                float len = 0f; for (int i = 0; i < n; i++) if (land.PathEdge((c[i] + c[i + 1]) * 0.5f, t.top) > 0f) len += (c[i + 1] - c[i]).magnitude; log += $"{t.name}（幅 {2f * Half / Per:F2}P、端 {2f * Half * Flare / Per:F2}P、今ある道の外の長さ {len:F1}P）、";
            }
            int dots = Fill(b, quads, root, dirt); log += $"継ぎ目の草の点を埋めた {dots}ドット";
            var o = new GameObject("細い道（土）"); o.transform.SetParent(root("草と花"), false); o.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/細い道_土_Mesh.asset"); var r2 = o.AddComponent<MeshRenderer>(); r2.sharedMaterial = dirt; r2.shadowCastingMode = ShadowCastingMode.Off; return Last = log;
        }

        /// <summary>今ある道と細い道の土を、1ドットのますに写し、土に囲まれた 0.2P² より小さい草を探して、1ドットずつ、土で埋める。返り値は、埋めたドットの数。</summary>
        static int Fill(PixelMeshBuilder b, List<(bool top, Vector2[] q)> quads, Func<string, Transform> root, Material dirt)
        {
            const int NX = 1190, NY = 670; const float X0 = -13.6f, Y0 = -5f; int filled = 0; foreach (bool top in new[] { true, false })
            {
                var soil = new bool[NX * NY]; void Tri(Vector2 a, Vector2 e, Vector2 c)
                {
                    Vector2 G(Vector2 p) => new Vector2((p.x - X0) * Per, (p.y - Y0) * Per); a = G(a); e = G(e); c = G(c); float d = (e.x - a.x) * (c.y - a.y) - (c.x - a.x) * (e.y - a.y); if (Mathf.Abs(d) < 1e-6f) return; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(e.x, c.x))), x1 = Mathf.Min(NX - 1, (int)Mathf.Max(a.x, Mathf.Max(e.x, c.x)) + 1), y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(e.y, c.y))), y1 = Mathf.Min(NY - 1, (int)Mathf.Max(a.y, Mathf.Max(e.y, c.y)) + 1);
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qy = y + 0.5f, u = ((qx - a.x) * (c.y - a.y) - (c.x - a.x) * (qy - a.y)) / d, v = ((e.x - a.x) * (qy - a.y) - (qx - a.x) * (e.y - a.y)) / d; if (u >= 0f && v >= 0f && u + v <= 1f) soil[y * NX + x] = true; }
                }
                var road = root(CapeBuilder.WalkRoot).Find(top ? "上の段（草地と道）" : "中の段（草地と道）"); var m = road.GetComponent<MeshFilter>().sharedMesh; var mats = road.GetComponent<MeshRenderer>().sharedMaterials; var vs = m.vertices.Select(p => CapeWalk.Q(road.TransformPoint(p))).ToArray(); for (int s = 0; s < m.subMeshCount; s++) { if (mats[s] != dirt) continue; var t = m.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) Tri(vs[t[i]], vs[t[i + 1]], vs[t[i + 2]]); } foreach (var q in quads) if (q.top == top) { Tri(q.q[0], q.q[1], q.q[2]); Tri(q.q[0], q.q[2], q.q[3]); }
                var seen = new bool[NX * NY]; var part = new List<int>(); float yy = (top ? P.Up : P.Mid) + 0.4f + 8 * 0.12f; for (int i0 = 0; i0 < seen.Length; i0++)
                {
                    if (seen[i0] || soil[i0]) continue; part.Clear(); part.Add(i0); seen[i0] = true; for (int k = 0; k < part.Count; k++) { int i = part[k], x = i % NX, y = i / NX; foreach (int j in new[] { x > 0 ? i - 1 : -1, x < NX - 1 ? i + 1 : -1, y > 0 ? i - NX : -1, y < NY - 1 ? i + NX : -1 }) if (j >= 0 && !seen[j] && !soil[j]) { seen[j] = true; part.Add(j); } } if (part.Count >= 0.2f * Per * Per) continue;
                    foreach (int i in part) { filled++; float r = X0 + (i % NX - 0.25f) / Per, f = Y0 + (i / NX - 0.25f) / Per, e = 1.5f / Per; Vector3 A = P.W(r, f, yy), B = P.W(r, f + e, yy), G = P.W(r + e, f + e, yy), H = P.W(r + e, f, yy); Vector2 U(Vector3 p) => new Vector2(p.x, p.z); b.AddQuadFacing(0, A, B, G, H, U(A), U(B), U(G), U(H), Vector3.up); }
                }
            }
            return filled;
        }

        // ================= 3. 草花を減らす =================
        public static float Radius(CapePlants.Row e) => 12.5f * Mathf.Sqrt(Mathf.Max(1f, e.a - 0.5f)) / Per;
        public static string Thin(List<CapePlants.Row> rows, CapePlants.Land land)
        {
            int moved = 0, cut = 0, low = 0, gone = 0, away = 0; var groups = rows.Where(e => e.kind == "草花の群れ").ToList(); int all = groups.Count, patches = rows.Count(e => e.kind == "草の群れ"); var stand = rows.Where(e => e.kind == "木" || e.kind == "低木").ToArray(); float Y(CapePlants.Row e) => e.Top ? P.Up : P.Mid;
            foreach (var e in rows.Where(e => e.kind == "草の群れ" && e.name != "まばら").ToList())
            {
                float d = land.Edge(e.Q, e.Top); if (d > 0.45f) continue; var q = e.Q; for (int i = 0; i < 30 && land.Edge(q, e.Top) < 0.16f; i++) { const float s = 0.06f; var u = new Vector2(land.Edge(q + new Vector2(s, 0), e.Top) - land.Edge(q - new Vector2(s, 0), e.Top), land.Edge(q + new Vector2(0, s), e.Top) - land.Edge(q - new Vector2(0, s), e.Top)); if (u.sqrMagnitude < 1e-8f) u = Vector2.up; q += u.normalized * 0.04f; }
                if (land.Edge(q, e.Top) < 0.12f || !land.On(q, e.Top) || (q - e.Q).magnitude > 0.7f || CapePlants.Land.Kept(q, Y(e), 0.02f)) { if (gone < patches * 0.08f) { rows.Remove(e); gone++; } continue; } if (q != e.Q) away++; e.r = q.x; e.f = q.y; if (d < 0.32f) { e.a *= 0.8f; e.b *= 0.8f; e.d = 0f; low++; }
            }
            foreach (var e in groups)
            {
                float r = Radius(e); if (land.Edge(e.Q, e.Top) - r >= Clear) continue; var g = new System.Random(e.seed); bool ok = false; for (int turn = 0; turn < 3 && !ok; turn++) { for (int i = 0; i < 900 && !ok; i++) { float a = (float)g.NextDouble() * 6.2832f, l = 0.1f + 3.6f * i / 900f; var q = e.Q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * l; if (land.Edge(q, e.Top) - r < Clear || !land.On(q, e.Top) || land.Way(q, e.Top) < PlantMix.Bed[4] || CapePlants.Land.Kept(q, Y(e), r) || !e.Top && CapeStream.On && CapeStream.Shore(q) < 0.34f + r || groups.Any(o => o != e && o.Top == e.Top && (o.Q - q).magnitude < Radius(o) + r + PlantMix.Bed[0]) || stand.Any(o => o.Top == e.Top && (o.Q - q).magnitude < (o.kind == "木" ? 0.30f : 0.42f))) continue; e.r = q.x; e.f = q.y; ok = true; moved++; } if (!ok && e.a > 3f) { e.a = Mathf.Max(3f, e.a - 2f); r = Radius(e); } }
                if (!ok) { rows.Remove(e); cut++; }
            }
            return $"\n踏み跡：草花の群れ {all} → {all - cut}（動かした {moved}）、草の群れ {patches} → {patches - gone}（動かした {away}、低くした {low}）";
        }
    }
}
