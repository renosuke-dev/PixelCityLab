using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段1 その5 の C。案63）：踏み跡。人がよく通る所ほど、草を減らし、土を見せる。
    /// 1. Plan：歩ける所の表（Cape_WalkMap.bytes）の上で、行き先（Places）どうしを結ぶ、いちばん楽な道を求め、通る回数を数える。前に人が通った所は、次の人も通りやすい（3回くり返す）。
    /// 2. Put：草地の上に、3ドットのますで、土／まばらな草／そのまま、の3段を張る。今ある土の道の縁も、同じますで、不ぞろいにする（道の形・歩ける所の表は、変えない）。
    /// 3. Thin：道と踏み跡に近い、草花の群れを離し、草の群れを、小さく、低くする。場所の表（Cape_Plants.txt）の行は、そのまま（沢の低木 CapePlants.Aside と同じやり方）。
    /// 歩く所の表は、1つ前の組み立てで焼いた物を読む（踏み跡は、表の形に関係しない）。家・倉庫の場所の中は、通らず、変えない。
    /// </summary>
    public static class CapeTread
    {
        const float D = P.D, Per = P.Person, G = 0.1f, C = 3f / P.Person, X0 = -13.6f, Y0 = -5f; const int NX = 394, NY = 222;
        /// <summary>false にすると、踏み跡のない岬を作る（比べる時用。メニュー 2j）。</summary>
        public static bool On = true;
        /// <summary>土・まばらな草になる、通る回数（いちばん多い所を 1 とする）。Sigma：1人が踏む幅（P）。Clear：道と踏み跡の縁から、草花の群れを離す幅（P）。</summary>
        public static float Soil = 0.075f, Thin1 = 0.035f, Sigma = 0.125f, Clear = 0.30f;

        // ================= 1. 通る回数 =================
        public sealed class Map
        {
            public float[] use = new float[NX * NY], gap = new float[NX * NY]; public List<(string a, string b, float trips, List<Vector2> line)> lines = new List<(string, string, float, List<Vector2>)>(); public List<(string n, Vector2 q, float w)> places; public float top;
            static int Id(Vector2 q) => Mathf.Clamp(Mathf.FloorToInt((q.y - Y0) / C), 0, NY - 1) * NX + Mathf.Clamp(Mathf.FloorToInt((q.x - X0) / C), 0, NX - 1);
            /// <summary>通る回数（0〜1）。踏み跡（土になる所。今ある道は除く）の縁までの距離（P。中は 0）。</summary>
            public float Use(Vector2 q) => use[Id(q)]; public float Gap(Vector2 q) => gap[Id(q)];
        }
        static Vector2 Cell(int i) => new Vector2(X0 + (i % NX + 0.5f) * C, Y0 + (i / NX + 0.5f) * C);

        /// <summary>行き先と、重み（家・階段・岸壁を多く、砂浜・縁を少なく）。</summary>
        static List<(string n, Vector2 q, float w)> Places()
        {
            var l = new List<(string, Vector2, float)>(); void A(string n, Vector2 q, float w) => l.Add((n, q, w)); P.Keep K(string e) => P.Keeps.First(k => k.name.EndsWith(e)); Vector2 Front(P.Keep k, float more) { float a = k.ang * Mathf.Deg2Rad; return k.At(0f, -0.5f) + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * more; }
            float xl = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 4f, xh = ((P.Up - P.Mid) / P.Riser - 1) * P.Tread + 4f; for (int i = 1; i <= 3; i++) A("家" + i, Front(K("家の場所 " + i), 0.2f), 3f);
            A("下の階段の下", P.Low(-18f, 30f), 3f); A("下の階段の上", P.Low(xl + 33f, 60f), 3f); A("上の階段の下", P.High(-18f, 30f), 3f); A("上の階段の上", P.High(xh + 24f, 30f), 3f); A("岸壁", K("広場").c, 3f); A("倉庫", Front(K("倉庫の場所"), 0.25f), 2f);
            A("灯台の扉", P.Lighthouse + new Vector2(0.94f, -0.34f).normalized * 1.0f, 3f); A("付属の扉", P.AnnexDoor + new Vector2(0.12f, -0.30f), 3f); A("砂浜", new Vector2(-2.2f, -6.6f), 1f); if (CapeStream.On) { var s = CapeStream.Now; A("沢の石", s.At(s.cross), 1f); } A("滝が見える縁", new Vector2(-7.75f, -2.55f), 1.5f); return l;
        }

        public static Map Plan(CapePlants.Land land)
        {
            if (!File.Exists(CapeWalk.MapPath)) return null; var walk = new CapeWalkMap(File.ReadAllBytes(CapeWalk.MapPath)); int nx = Mathf.FloorToInt(walk.nx * walk.cell / G), ny = Mathf.FloorToInt(walk.ny * walk.cell / G), n = nx * ny; Vector2 At(int i) => new Vector2(walk.x0 + (i % nx + 0.5f) * G, walk.y0 + (i / nx + 0.5f) * G); int Id(Vector2 q) => Mathf.Clamp((int)((q.y - walk.y0) / G), 0, ny - 1) * nx + Mathf.Clamp((int)((q.x - walk.x0) / G), 0, nx - 1);
            var cost = new float[n]; var lawn = new int[n]; for (int i = 0; i < n; i++) { var q = At(i); float d = walk.Dist(q); if (d < P.Human * 0.2f) { cost[i] = -1f; continue; } float h = walk.Height(q); int t = Mathf.Abs(h - P.Up) < 4f ? 2 : Mathf.Abs(h - P.Mid) < 4f ? 1 : 0; if (t > 0 && CapePlants.Land.Kept(q, t == 2 ? P.Up : P.Mid, 0.02f)) { cost[i] = -1f; continue; } bool grass = t > 0 && !land.OnWay(q, t == 2); lawn[i] = grass ? t : 0; cost[i] = (grass ? 1f : 0.72f) + 0.5f * Mathf.Clamp01(1f - d / 0.4f); }
            var m = new Map { places = Places().Select(p => (p.n, walk.Settle(p.q, 0.16f), p.w)).ToList() }; var trod = new float[n]; int[] near(int i) => new[] { i - 1, i + 1, i - nx, i + nx, i - nx - 1, i - nx + 1, i + nx - 1, i + nx + 1 };
            for (int turn = 0; turn < 3; turn++)
            {
                m.lines.Clear(); var next = new float[n]; float big = trod.Max(); float Cost(int i) => cost[i] < 0f ? -1f : lawn[i] > 0 && big > 0f ? cost[i] * Mathf.Lerp(1f, 0.70f, Mathf.Clamp01(trod[i] / (big * 0.35f))) : cost[i];
                for (int a = 0; a < m.places.Count; a++)
                {
                    var far = new float[n]; var from = new int[n]; for (int i = 0; i < n; i++) { far[i] = 1e9f; from[i] = -1; } int st = Id(m.places[a].q); far[st] = 0f; var heap = new SortedSet<(float, int)> { (0f, st) }; while (heap.Count > 0)
                    {
                        var top = heap.Min; heap.Remove(top); int i = top.Item2; if (top.Item1 > far[i]) continue; int x = i % nx, y = i / nx; if (x < 1 || y < 1 || x >= nx - 1 || y >= ny - 1) continue; int k = 0; foreach (int j in near(i)) { float c = Cost(j), v = far[i] + (k++ < 4 ? 1f : 1.4142f) * c; if (c < 0f || v >= far[j]) continue; far[j] = v; from[j] = i; heap.Add((v, j)); }
                    }
                    for (int b = a + 1; b < m.places.Count; b++) { int e = Id(m.places[b].q); if (from[e] < 0) continue; var l = new List<Vector2>(); float trips = m.places[a].w * m.places[b].w; for (int i = e; i >= 0; i = from[i]) { l.Add(At(i)); next[i] += trips; } m.lines.Add((m.places[a].n, m.places[b].n, trips, l)); }
                }
                trod = next;
            }
            // 道の角を、まわり 9点の平均で、なめらかにして、踏む幅で広げる（まん中がいちばん多い）
            foreach (var (_, _, trips, l) in m.lines)
            {
                var s = new List<Vector2>(); for (int i = 0; i < l.Count; i++) { int w = Mathf.Min(4, Mathf.Min(i, l.Count - 1 - i)); var c = Vector2.zero; for (int k = -w; k <= w; k++) c += l[i + k]; s.Add(c / (2 * w + 1)); }
                int r = Mathf.CeilToInt(Sigma * 2.6f / C); for (int i = 0; i + 1 < s.Count; i++) { float len = (s[i + 1] - s[i]).magnitude; var q = (s[i] + s[i + 1]) * 0.5f; int cx = Mathf.FloorToInt((q.x - X0) / C), cy = Mathf.FloorToInt((q.y - Y0) / C); for (int y = cy - r; y <= cy + r; y++) for (int x = cx - r; x <= cx + r; x++) { if (x < 0 || y < 0 || x >= NX || y >= NY) continue; int k = y * NX + x; float d = (Cell(k) - q).magnitude / Sigma; m.use[k] += trips * len * Mathf.Exp(-d * d); } }
            }
            m.top = m.use.Max(); for (int i = 0; i < m.use.Length; i++) m.use[i] /= m.top;
            // 踏み跡の縁までの距離
            var trail = new List<Vector2>(); for (int i = 0; i < m.use.Length; i++) { var q = Cell(i); bool up = land.On(q, true), mid = !up && land.On(q, false); if (m.use[i] > Soil && (up || mid) && !land.OnWay(q, up)) { trail.Add(q); m.gap[i] = 0f; } else m.gap[i] = 9f; } const int W = 30; var hit = new HashSet<int>(trail.Select(q => Mathf.FloorToInt((q.y - Y0) / C) * NX + Mathf.FloorToInt((q.x - X0) / C)));
            foreach (int i in hit) { int x = i % NX, y = i / NX; if (hit.Contains(i - 1) && hit.Contains(i + 1) && hit.Contains(i - NX) && hit.Contains(i + NX)) continue; for (int dy = -W; dy <= W; dy++) for (int dx = -W; dx <= W; dx++) { int X = x + dx, Y = y + dy; if (X < 0 || Y < 0 || X >= NX || Y >= NY) continue; int j = Y * NX + X; if (m.gap[j] > 0f) m.gap[j] = Mathf.Min(m.gap[j], Mathf.Sqrt(dx * dx + dy * dy) * C); } } return m;
        }

        // ================= 2. 土・まばらな草 =================
        static float Noise(Vector2 q, float dots, float o) => (Mathf.PerlinNoise(q.x * Per / dots + o, q.y * Per * 0.55f / dots + o * 1.7f) - 0.5f) * 2f;
        /// <summary>1ますの段：0 今のまま、1 土、2 草（土の道の縁に、草がかかる所）、3 まばらな草（色を、土へ寄せた草）。</summary>
        static int Kind(Vector2 q, float use, float e, bool past)
        {
            if (past) return Kind1(q, use, e, true); float big = e + 4.5f * Noise(q, 38f, 11f); int k = Kind1(q, use, big, false); return k == 0 && e <= 0f && big > 0f ? 2 : k == 0 && e > 0f && big <= 0f ? 1 : k; // 道の縁を、大きくも、ゆらす
        }
        static int Kind1(Vector2 q, float use, float e, bool past)
        {
            float n = Noise(q, 11f, 31f) * 0.65f + Noise(q, 4.6f, 57f) * 0.45f, h = Noise(q, 3.4f, 83f); float s = use / Soil + 0.35f * n; if (past && e <= 0f) return s > 1f || e < -13f + 9f * n ? 1 : h > 0.1f ? 1 : 3; /* 道の端の先：道の形は、まっすぐ切れているので、丸く、不ぞろいに続ける */ if (e <= 0f) return e > -7f && -e < 1.6f + 5.5f * n && s < 1.6f ? 2 : 0;
            if (e < 2.2f + 6f * n || s > 1f) return 1; bool sparse = use > Thin1 * (1f - 0.45f * n) || e < 7f + 9f * n; if (sparse) return h > 0.16f ? 1 : 3; return e < 4f ? 2 : 0;
        }
        /// <summary>結果（報告用）：草地のうち、土が見える割合（前・後）、踏み跡のます。</summary>
        public static string Last = ""; public static Map Now;

        public static string Put(Map m, CapePlants.Land land, Func<bool, Vector2[]> feet, Func<string, Transform> root, Func<bool, Vector2[]> poly)
        {
            Now = m; var dirt = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_sea_trail_dirt.mat"); var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(dirt)); var g = new MixMesh(); int lawn = 0, was = 0, now = 0; const float Lift = 0.95f;
            foreach (bool t in new[] { true, false })
            {
                float y = (t ? P.Up : P.Mid) + Lift; var foot = feet(t); int Gr(float r, float f, Color k) { var q = new Vector2(r, f); return g.V(P.W(q, y) / D, Vector3.up, PlantMix.Tone(q) * k, PlantTrial6.Under(foot, q), r * P.S * 0.5f, f * P.S * 0.5f, 0, 0, default, default, 7); }
                for (int j = 0; j < NY; j++)
                {
                    int from = 0, kind = 0; for (int i = 0; i <= NX; i++)
                    {
                        int k = 0; if (i < NX) { int c = j * NX + i; var q = Cell(c); if (land.On(q, t) && !(!t && CapeStream.On && CapeStream.Shore(q) < 0.16f)) { lawn++; float e = land.PathEdge(q, t) * Per; bool kept = CapePlants.Land.Kept(q, t ? P.Up : P.Mid, 0.02f), old = e <= 0f; if (old) was++; if (!kept) k = Kind(q, m.use[c], e, old && land.Past(q, t)); if (k == 1 || old && k == 0) now++; } }
                        if (k == kind && i - from < 8 && i < NX) continue; if (kind > 0) { float r0 = X0 + from * C, r1 = X0 + i * C, f0 = Y0 + j * C, f1 = f0 + C; if (kind == 1) { Vector3 A = P.W(r0, f0, y), B = P.W(r0, f1, y), E = P.W(r1, f1, y), H = P.W(r1, f0, y); Vector2 U(Vector3 p) => new Vector2(p.x, p.z); b.AddQuad(0, A, B, E, H, U(A), U(B), U(E), U(H), Vector3.up); } else { var tint = kind == 3 ? new Color(1.10f, 0.86f, 0.66f) : Color.white; int a = Gr(r0, f0, tint); Gr(r0, f1, tint); Gr(r1, f1, tint); Gr(r1, f0, tint); g.T(a, a + 1, a + 2); g.T(a, a + 2, a + 3); } } from = i; kind = k;
                    }
                }
            }
            void New(string name, Mesh s, Material mat) { var o = new GameObject(name); o.transform.SetParent(root("草と花"), false); o.AddComponent<MeshFilter>().sharedMesh = s; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; }
            New("踏み跡（土）", PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/踏み跡_土_Mesh.asset"), dirt); New("踏み跡（草）" + CapePlants.GroundName, g.Save($"{CapeBuilder.Folder}/踏み跡_草_Mesh.asset"), CapePlants.Mat(true)); return Last = $"\n踏み跡：行き先 {m.places.Count}、道 {m.lines.Count}本。草地の中で土が見える割合 {100f * was / lawn:F1}% → {100f * now / lawn:F1}%（草地 {lawn * C * C:F1} P×P）、三角形 草 {g.Triangles}";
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
