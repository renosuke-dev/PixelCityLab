using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-28（指示：Phase 4 段1 その2c）：岬の、洞窟・アーチの岩・海の岩。
    /// 作り方：①なめらかな元の形を、式で作る（かたまりを足す・くり抜く）→ ②表面を、崖と同じくらいの大きさの区画に割る → ③区画ごとに、崖（CapeSheet.Carve）と同じ決まりで、平らな面・角の丸み・溝を彫る → ④崖と同じ塗り方（CapeInk）で、1枚の絵に焼く。
    /// 崖とつなぐ所（アーチの付け根、洞窟の口）は、崖の区画をいくつか外し、残った縁の点を、そのまま新しい区画の角に使う（だから、合わない点は出ない）。長さはドット、座標は L（画面の右、高さ、手前）。
    /// </summary>
    public static class CapeRocks
    {
        const float Per = P.Person; public const float Low = -5.5f; public const int Seed = 41;
        static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float SMin(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k; return Mathf.Min(a, b) - h * h * k * 0.25f; }
        static float SMax(float a, float b, float k) => -SMin(-a, -b, k);
        static float Noise(Vector3 p, float w, float h, float o) => Mathf.PerlinNoise(p.x / w + 50f + o, p.y / h + 20f + o * 1.7f) + Mathf.PerlinNoise(p.z / w + 70f + o * 2.3f, p.y / h + 30f + o * 0.6f) - 1f;
        static float Band(float y) => Sm(-6f, 9f, y) * (1f - Sm(16f, 42f, y));
        static Vector3 L(float r, float f, float y = 0f) => new Vector3(r * Per, y, -f * Per);

        /// <summary>上がやや平たく、角の丸い、岩のかたまり。</summary>
        static float Boulder(Vector3 p, Vector3 r) { float a = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x) / r.x, 2.4f) + Mathf.Pow(Mathf.Abs(p.z) / r.z, 2.4f), 1f / 2.4f), b = Mathf.Abs(p.y) / r.y; return (Mathf.Pow(Mathf.Pow(a, 2.7f) + Mathf.Pow(b, 2.7f), 1f / 2.7f) - 1f) * Mathf.Min(r.x, Mathf.Min(r.y, r.z)); }

        /// <summary>1つの元の形と、彫り方の数字。</summary>
        public sealed class Body
        {
            public string name; public Func<Vector3, float> f; public Vector3 lo, hi; public float step = 4f, small = 19f, large = 31f, tall = 0.78f, edge = 5f, wear = 1f, fold = 0.6f, tilt = 0.07f; public int seed;
            public Func<Vector3, float> wave = q => 1f - Sm(24f, 57f, q.y), wind = _ => 0.3f, dark; public Func<Vector3, Vector3, bool> grass = (_, __) => false; public Func<Vector3, bool> keep; public List<Vector3> rim; /// <summary>区画の長い向き（なければ上）と、大きさのばらつき、面の出入り（ドット）。</summary>
            public Func<Vector3, Vector3> along; public float mix = 0.12f, bump = 0f;
        }

        // ================= ① なめらかな元の形 =================
        sealed class Net { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<(int a, int b, int c)> t = new List<(int, int, int)>(); public int fix = int.MaxValue; }
        static Net Surface(Body b)
        {
            float h = b.step; var lo = b.lo; lo.y = Low - h; int X = Mathf.CeilToInt((b.hi.x - lo.x) / h), Y = Mathf.CeilToInt((b.hi.y - lo.y) / h), Z = Mathf.CeilToInt((b.hi.z - lo.z) / h), W = X + 1, H = Y + 1; var val = new float[W * H * (Z + 1)]; Parallel.For(0, Z + 1, k => { for (int j = 0; j <= Y; j++) for (int i = 0; i <= X; i++) val[(k * H + j) * W + i] = b.f(lo + new Vector3(i, j, k) * h); });
            var o = new Net(); var id = new int[X * Y * Z]; int At(int i, int j, int k) => (k * Y + j) * X + i; float V(int i, int j, int k) => val[(k * H + j) * W + i]; for (int k = 0; k < Z; k++) for (int j = 0; j < Y; j++) for (int i = 0; i < X; i++)
            {
                id[At(i, j, k)] = -1; Vector3 s = Vector3.zero; int c = 0; void E(int i0, int j0, int k0, int i1, int j1, int k1) { float a = V(i + i0, j + j0, k + k0), d = V(i + i1, j + j1, k + k1); if (a < 0f == d < 0f) return; float u = a / (a - d); s += new Vector3(i + Mathf.Lerp(i0, i1, u), j + Mathf.Lerp(j0, j1, u), k + Mathf.Lerp(k0, k1, u)); c++; }
                for (int p = 0; p < 2; p++) for (int q = 0; q < 2; q++) { E(0, p, q, 1, p, q); E(p, 0, q, p, 1, q); E(p, q, 0, p, q, 1); } if (c == 0) continue; id[At(i, j, k)] = o.v.Count; var w = lo + s / c * h; if (w.y < Low || j == 0) w.y = Low; o.v.Add(w);
            }
            void Quad(int a, int c, int d, int e, bool flip) { if (a < 0 || c < 0 || d < 0 || e < 0) return; if (flip) (c, e) = (e, c); if ((o.v[a] - o.v[d]).sqrMagnitude <= (o.v[c] - o.v[e]).sqrMagnitude) { o.t.Add((a, c, d)); o.t.Add((a, d, e)); } else { o.t.Add((a, c, e)); o.t.Add((c, d, e)); } }
            for (int k = 0; k <= Z; k++) for (int j = 0; j <= Y; j++) for (int i = 0; i <= X; i++)
            {
                float a = V(i, j, k); if (i < X && j > 0 && k > 0 && j < Y && k < Z && a < 0f != V(i + 1, j, k) < 0f) Quad(id[At(i, j - 1, k - 1)], id[At(i, j, k - 1)], id[At(i, j, k)], id[At(i, j - 1, k)], a >= 0f);
                if (j < Y && i > 0 && k > 0 && i < X && k < Z && a < 0f != V(i, j + 1, k) < 0f) Quad(id[At(i - 1, j, k - 1)], id[At(i - 1, j, k)], id[At(i, j, k)], id[At(i, j, k - 1)], a >= 0f); if (k < Z && i > 0 && j > 0 && i < X && j < Y && a < 0f != V(i, j, k + 1) < 0f) Quad(id[At(i - 1, j - 1, k)], id[At(i, j - 1, k)], id[At(i, j, k)], id[At(i - 1, j, k)], a >= 0f);
            }
            return o;
        }
        static Dictionary<int, int> Border(List<(int a, int b, int c)> t) { var e = new HashSet<(int, int)>(); foreach (var (a, b, c) in t) { e.Add((a, b)); e.Add((b, c)); e.Add((c, a)); } var o = new Dictionary<int, int>(); foreach (var (a, b) in e) if (!e.Contains((b, a))) o[a] = b; return o; }
        /// <summary>要らない所を外し、いちばん大きいつながりだけを残す。縁が1点で触れる所は、まわりの面を外す。</summary>
        static void Trim(Net m, Func<Vector3, bool> keep)
        {
            if (keep != null) { var ok = m.v.Select(keep).ToArray(); m.t.RemoveAll(t => !ok[t.a] || !ok[t.b] || !ok[t.c]); }
            for (int pass = 0; pass < 30; pass++)
            {
                var up = Enumerable.Range(0, m.v.Count).ToArray(); int Find(int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; } foreach (var (a, b, c) in m.t) { up[Find(a)] = Find(b); up[Find(b)] = Find(c); } if (keep != null) { var big = m.t.GroupBy(t => Find(t.a)).OrderByDescending(g => g.Count()).First().Key; m.t.RemoveAll(t => Find(t.a) != big); }
                var e = new HashSet<(int, int)>(); foreach (var (a, b, c) in m.t) { e.Add((a, b)); e.Add((b, c)); e.Add((c, a)); } var bad = new HashSet<int>(e.Where(q => !e.Contains((q.Item2, q.Item1))).GroupBy(q => q.Item1).Where(g => g.Count() > 1).Select(g => g.Key)); if (bad.Count == 0) break; m.t.RemoveAll(t => bad.Contains(t.a) || bad.Contains(t.b) || bad.Contains(t.c));
            }
        }
        /// <summary>崖に残った縁（rim）と、元の形の縁の間を、三角形の帯でつなぐ。rim の点は、そのまま使う。</summary>
        static void Zip(Net m, List<Vector3> rim)
        {
            var nx = Border(m.t); bool Bot(int i) => m.v[i].y < Low + 0.01f; var prev = nx.ToDictionary(q => q.Value, q => q.Key); List<int> best = null; foreach (int s in nx.Keys.Where(a => !(Bot(a) && Bot(nx[a])) && Bot(a) && Bot(prev[a]))) { var l = new List<int> { s }; int c = nx[s]; while (l.Count < 9999) { l.Add(c); if (Bot(c) && Bot(nx[c])) break; c = nx[c]; } if (best == null || l.Count > best.Count) best = l; }
            if (best == null) throw new InvalidOperationException("元の形の縁が、見つからない"); m.fix = m.v.Count; m.v.AddRange(rim); int i = 0, j = 0; while (i < rim.Count - 1 || j < best.Count - 1) { float a = i < rim.Count - 1 ? (rim[i + 1] - m.v[best[j]]).sqrMagnitude : 1e9f, b = j < best.Count - 1 ? (m.v[best[j + 1]] - rim[i]).sqrMagnitude : 1e9f; if (a <= b) { m.t.Add((m.fix + i, m.fix + i + 1, best[j])); i++; } else { m.t.Add((best[j + 1], best[j], m.fix + i)); j++; } }
        }

        // ================= ② 区画に割る =================
        sealed class Split { public List<Vector3> pos = new List<Vector3>(); public List<bool> fix = new List<bool>(), low = new List<bool>(); public List<int[]> ring = new List<int[]>(); public List<Vector3> nrm = new List<Vector3>(); }
        static Split Divide(Net m, Body b, System.Random g)
        {
            float R(float x, float y) => x + (float)g.NextDouble() * (y - x); int n = m.v.Count; var nv = new Vector3[n]; foreach (var (a, c, d) in m.t) { var x = Vector3.Cross(m.v[c] - m.v[a], m.v[d] - m.v[a]); nv[a] += x; nv[c] += x; nv[d] += x; } for (int i = 0; i < n; i++) nv[i] = nv[i].normalized;
            var used = m.t.SelectMany(t => new[] { t.a, t.b, t.c }).Distinct().ToArray(); var nx = Border(m.t); var edgeV = nx.Keys.Where(i => m.v[i].y > Low + 0.1f || i >= m.fix).Select(i => m.v[i]).ToArray(); float Far(Vector3 p, Vector3 q) { var d = p - q; if (b.along == null) d.y *= b.tall; else { var w = b.along((p + q) * 0.5f); d -= w * (Vector3.Dot(d, w) * (1f - b.tall)); } return d.magnitude; }
            var seed = new List<int>(); foreach (int i in used.OrderBy(_ => g.Next())) { if (i >= m.fix || m.v[i].y < Mathf.Min(3f, b.small * 0.15f)) continue; float r = R(b.small, b.large); if (edgeV.Any(q => Far(q, m.v[i]) < r * 0.42f)) continue; if (seed.All(s => Far(m.v[s], m.v[i]) * (1f + 0.6f * (1f - Vector3.Dot(nv[s], nv[i]))) > r)) seed.Add(i); }
            var nb = new Dictionary<int, List<int>>(); void Nb(int a, int c) { if (!nb.TryGetValue(a, out var l)) nb[a] = l = new List<int>(); if (!l.Contains(c)) l.Add(c); } foreach (var (a, c, d) in m.t) { Nb(a, c); Nb(c, a); Nb(c, d); Nb(d, c); Nb(d, a); Nb(a, d); }
            var lab = Enumerable.Repeat(-1, n).ToArray(); var dist = Enumerable.Repeat(1e9f, n).ToArray(); var open = new SortedSet<(float, int)>(); for (int s = 0; s < seed.Count; s++) { lab[seed[s]] = s; dist[seed[s]] = R(-b.mix, b.mix) * b.small; open.Add((dist[seed[s]], seed[s])); }
            while (open.Count > 0) { var q = open.Min; open.Remove(q); int i = q.Item2; foreach (int j in nb[i]) { float d = q.Item1 + Far(m.v[i], m.v[j]) * (1f + 4f * (1f - Vector3.Dot(nv[i], nv[j]))); if (d >= dist[j] - 1e-5f) continue; if (dist[j] < 1e8f) open.Remove((dist[j], j)); dist[j] = d; lab[j] = lab[i]; open.Add((d, j)); } }
            var et = new Dictionary<(int, int), int>(); for (int i = 0; i < m.t.Count; i++) { var (a, c, d) = m.t[i]; et[(a, c)] = i; et[(c, d)] = i; et[(d, a)] = i; }
            for (int pass = 0; pass < 60; pass++)
            {
                var o = new Split(); int New(Vector3 p, bool fix) { o.pos.Add(p); o.fix.Add(fix); o.low.Add(!fix && p.y < Low + 0.2f); return o.pos.Count - 1; } var jt = new Dictionary<int, int>(); var jb = new Dictionary<(int, int), int>(); var jf = new Dictionary<int, int>(); int F(int x) { if (!jf.TryGetValue(x, out int k)) jf[x] = k = New(m.v[x], true); return k; } int B(int x, int y) { if (x >= m.fix) return F(x); if (y >= m.fix) return F(y); if (!jb.TryGetValue((x, y), out int k)) jb[(x, y)] = k = New((m.v[x] + m.v[y]) * 0.5f, false); return k; }
                var enter = new Dictionary<int, List<int>>(); for (int i = 0; i < m.t.Count; i++) { var (a, c, d) = m.t[i]; if (lab[a] == lab[c] && lab[c] == lab[d]) continue; foreach (int l in new[] { lab[a], lab[c], lab[d] }.Distinct()) { if (!enter.TryGetValue(l, out var q)) enter[l] = q = new List<int>(); q.Add(i); } }
                bool again = false; foreach (int l in enter.Keys.OrderBy(k => k).ToArray())
                {
                    var ring = new List<int>(); int start = enter[l][0], cur = start, seen = 0; var near = new Dictionary<int, int>(); bool bad = false; do
                    {
                        seen++; var (a, c, d) = m.t[cur]; int[] v = { a, c, d }; foreach (int x in v) if (lab[x] != l) { near.TryGetValue(lab[x], out int z); near[lab[x]] = z + 1; } if (lab[a] != lab[c] && lab[c] != lab[d] && lab[d] != lab[a]) { if (!jt.TryGetValue(cur, out int k)) jt[cur] = k = New((m.v[a] + m.v[c] + m.v[d]) / 3f, false); ring.Add(k); }
                        int w = -1, u = -1; for (int e = 0; e < 3; e++) if (lab[v[e]] != l && lab[v[(e + 1) % 3]] == l) { w = v[e]; u = v[(e + 1) % 3]; } if (et.TryGetValue((u, w), out int next)) { cur = next; continue; }
                        ring.Add(B(w, u)); int p = u, guard = 0; while (guard++ < 9999) { if (p >= m.fix) ring.Add(F(p)); int y = nx[p]; if (lab[y] != l) { ring.Add(B(p, y)); cur = et[(p, y)]; break; } p = y; } if (guard >= 9999) { bad = true; break; }
                    } while (cur != start && seen < 9999);
                    var r = new List<int>(); foreach (int q in ring) if (r.Count == 0 || r[r.Count - 1] != q) r.Add(q); while (r.Count > 1 && r[0] == r[r.Count - 1]) r.RemoveAt(r.Count - 1);
                    if (bad || seen < enter[l].Count || r.Count < 3 || r.Distinct().Count() < r.Count) { if (enter.Count < 3) throw new InvalidOperationException($"{b.name}：区画に割れない"); var all = m.t.Where(t => lab[t.a] == l || lab[t.b] == l || lab[t.c] == l).SelectMany(t => new[] { lab[t.a], lab[t.b], lab[t.c] }).Where(q => q != l).Distinct().ToArray(); int size(int q) => lab.Count(z => z == q); if (seen < enter[l].Count) { int small = all.OrderBy(size).First(); for (int i = 0; i < n; i++) if (lab[i] == small) lab[i] = l; } else { int to = near.OrderByDescending(q => q.Value).First().Key; for (int i = 0; i < n; i++) if (lab[i] == l) lab[i] = to; } again = true; break; }
                    var nn = Vector3.zero; for (int i = 0; i < n; i++) if (lab[i] == l) nn += nv[i]; o.ring.Add(r.ToArray()); o.nrm.Add(nn.normalized);
                }
                if (again) continue;
                // 短すぎる辺は、1つの点にまとめる
                var to2 = Enumerable.Range(0, o.pos.Count).ToArray(); int Root(int x) { while (to2[x] != x) x = to2[x]; return x; } foreach (var r in o.ring) for (int i = 0; i < r.Length; i++) { int x = Root(r[i]), y = Root(r[(i + 1) % r.Length]); if (x == y || o.fix[x] && o.fix[y] || (o.pos[x] - o.pos[y]).magnitude > b.edge) continue; if (o.fix[y] || o.low[y] && !o.fix[x]) (x, y) = (y, x); if (!o.fix[x]) { var p = (o.pos[x] + o.pos[y]) * 0.5f; if (o.low[x]) p.y = Low; o.pos[x] = p; } to2[y] = x; }
                var rg = new List<int[]>(); var ns = new List<Vector3>(); for (int q = 0; q < o.ring.Count; q++) { var r = new List<int>(); foreach (int x in o.ring[q].Select(Root)) if (r.Count == 0 || r[r.Count - 1] != x) r.Add(x); while (r.Count > 1 && r[0] == r[r.Count - 1]) r.RemoveAt(r.Count - 1); if (r.Count < 3) continue; if (r.Distinct().Count() < r.Count) throw new InvalidOperationException($"{b.name}：区画の輪が、つぶれた"); rg.Add(r.ToArray()); ns.Add(o.nrm[q]); } o.ring = rg; o.nrm = ns; return o;
            }
            throw new InvalidOperationException($"{b.name}：区画が、まとまらない");
        }

        // ================= ③ 彫る（CapeSheet.Carve と同じ決まり。棚の段はない） =================
        static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); static float PolyArea(IList<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; } return a * 0.5f; }
        /// <summary>最後に彫った物の、元のなめらかな形（確かめ用。正＝外）。</summary>
        public static Func<Vector3, float> LastF;
        public static CapeSheet Carve(Body b)
        {
            LastF = b.f;
            for (int tryNo = 0; ; tryNo++) try { return Carve(b, new System.Random(b.seed + 7919 * tryNo)); } catch (InvalidOperationException) when (tryNo < 12) { }
        }
        static CapeSheet Carve(Body b, System.Random g)
        {
            float R(float x, float y) => x + (float)g.NextDouble() * (y - x); var k = new CapeCarveRule(); var net = Surface(b); Trim(net, b.keep); if (b.rim != null) Zip(net, b.rim); var sp = Divide(net, b, g); int count = sp.pos.Count; var sh = new CapeSheet(b.name, Low);
            var lawn = new HashSet<CapeSheet.Cell>(); var use = new List<(CapeSheet.Cell c, int q)>[count]; for (int i = 0; i < count; i++) use[i] = new List<(CapeSheet.Cell, int)>(); for (int q = 0; q < sp.ring.Count; q++) { var c = new CapeSheet.Cell { i = q % 9 }; foreach (int id in sp.ring[q]) { use[id].Add((c, c.ring.Count)); c.ring.Add((Vector2.zero, true, id)); } sh.cells.Add(c); }
            void Frame(CapeSheet.Cell c) { var u = Vector3.Cross(Vector3.up, c.n); if (u.sqrMagnitude < 0.03f) u = Vector3.right - c.n * c.n.x; c.U = u.normalized; c.V = Vector3.Cross(c.n, c.U); }
            for (int z = 0; z < sh.cells.Count; z++)
            {
                var c = sh.cells[z]; int n = c.ring.Count; c.Q = c.ring.Select(r => sp.pos[r.id]).ToArray(); var mid = c.Q.Aggregate(Vector3.zero, (s, q) => s + q) / n; var nn = Vector3.zero; for (int q = 0; q < n; q++) nn += Vector3.Cross(c.Q[q] - mid, c.Q[(q + 1) % n] - mid); float ar = Mathf.Sqrt(nn.magnitude * 0.5f); nn = nn.normalized; if (Vector3.Dot(nn, sp.nrm[z]) < 0.5f) nn = (nn * 0.3f + sp.nrm[z]).normalized; c.n = nn; Frame(c); c.n = (nn + c.U * R(-b.tilt, b.tilt) + c.V * R(-b.tilt, b.tilt)).normalized; Frame(c); c.c = mid + c.n * (R(-k.shift - b.bump, k.shift + b.bump) + ar * 0.03f);
                c.o = new Vector3(c.n.x, 0, c.n.z).normalized; c.s = Vector3.Dot(c.c, c.U); c.wave = b.wave(mid); c.wind = b.wind(mid); c.tone = R(1f - k.vary, 1f + k.vary); float oc = 0, f0 = b.f(c.c), sl = Mathf.Clamp((b.f(c.c + c.n * 3f) - f0) / 3f, 0.35f, 1f); foreach (float h in new[] { 10f, 20f, 34f }) oc += Mathf.Clamp01((b.f(c.c + c.n * h) - f0) / (h * sl)) / 3f; c.front = Mathf.Lerp(0.12f, 1f, Mathf.InverseLerp(0.45f, 0.97f, oc)); if (b.grass(c.c, c.n)) lawn.Add(c); if (b.dark != null) { float d = b.dark(mid); c.front *= d; c.tone *= Mathf.Lerp(0.16f, 1f, d); }
            }
            // 共有する点：となり合う面の交わる所へ寄せてから、溝の深さだけ沈める
            var bas = new Vector3[count]; var at = new Vector3[count]; var nrm = new Vector3[count]; for (int id = 0; id < count; id++)
            {
                var l = use[id]; if (l.Count == 0) continue; var N = l.Aggregate(Vector3.zero, (s, z) => s + z.c.n).normalized; nrm[id] = N; var p = sp.pos[id]; float deep = R(k.deep0, k.deep1); if (sp.fix[id]) { bas[id] = at[id] = p; continue; } float lim = Mathf.Min(8f, b.small * 0.3f); p += N * l.Average(z => Mathf.Clamp(Vector3.Dot(z.c.n, z.c.c - p) / Mathf.Max(0.4f, Vector3.Dot(z.c.n, N)), -lim, lim)); if (sp.low[id]) p.y = Low; bas[id] = p; float low = 0f; foreach (var z in l) low = Mathf.Min(low, Vector3.Dot(z.c.n, z.c.c - p) / Mathf.Max(0.35f, Vector3.Dot(z.c.n, N))); at[id] = p + N * (Mathf.Clamp(low, -lim * 0.75f, 0f) - deep); if (sp.low[id]) at[id].y = Low;
            }
            foreach (var c in sh.cells) { int n = c.ring.Count; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V)); var q2 = c.ring.Select(r => To(bas[r.id])).ToArray(); var turn = Enumerable.Range(0, n).Select(q => { Vector2 d1 = (q2[q] - q2[(q + n - 1) % n]).normalized, d2 = (q2[(q + 1) % n] - q2[q]).normalized; return Vector2.Dot(d1, d2) < 0f ? 2f : Mathf.Abs(d1.x * d2.y - d1.y * d2.x); }).ToArray(); float cut = Mathf.Min(0.13f, turn.OrderByDescending(v => v).ElementAt(2) - 1e-5f); for (int q = 0; q < n; q++) c.ring[q] = (q2[q], turn[q] > cut, c.ring[q].id); }

            bool Soft(CapeSheet.Cell c, List<int> os) { if (!lawn.Contains(c)) return false; for (int q = 0; q + 1 < os.Count; q++) { int i0 = c.ring[os[q]].id, i1 = c.ring[os[q + 1]].id; var other = use[i0].Where(z => z.c != c && use[i1].Any(w => w.c == z.c)).Select(z => z.c).FirstOrDefault(); if (other == null || !lawn.Contains(other)) return false; } return true; }
            var shape = new Dictionary<CapeSheet.Cell, (int[] ci, Vector2[] dir, Vector2[] outw, float[] bev, List<int>[] outer, Vector2[] in2, Vector3[] in3, Vector2[] ha2, Vector3[] ha3, Vector3[] mid3, Vector2[] mc, int fa, int fb, float fs)>(); var need = new float[count];
            foreach (var c in sh.cells)
            {
                int n = c.ring.Count; var ci = Enumerable.Range(0, n).Where(q => c.ring[q].real).ToArray(); int m = ci.Length; Vector3 Up3(Vector2 q, float low) => c.c + c.U * q.x + c.V * q.y - c.n * low; var c2 = ci.Select(q => c.ring[q].q).ToArray(); float ext = Mathf.Min(c2.Max(q => q.x) - c2.Min(q => q.x), c2.Max(q => q.y) - c2.Min(q => q.y));
                var dir = new Vector2[m]; var outw = new Vector2[m]; var bev = new float[m]; var outer = new List<int>[m]; for (int j = 0; j < m; j++)
                {
                    var d = (c2[(j + 1) % m] - c2[j]).normalized; dir[j] = d; outw[j] = new Vector2(d.y, -d.x); outer[j] = new List<int>(); for (int q = ci[j]; ; q = (q + 1) % n) { outer[j].Add(q); if (q == ci[(j + 1) % m]) break; } float back = outer[j].Average(q => -Vector3.Dot(at[c.ring[q].id] - c.c, c.n));
                    float wear = Mathf.Lerp(Mathf.Lerp(k.other, k.high, c.wind), k.wave, c.wave) * R(0.85f, 1.25f) * b.wear; bool worn = c.wave > 0.5f && back > 0.6f; bev[j] = Soft(c, outer[j]) ? 0f : back > 2.4f || worn ? Mathf.Min(Mathf.Min(wear, back * 0.8f + (worn ? 8f * c.wave : 0f)), ext * Mathf.Lerp(0.27f, 0.42f, c.wave)) : 0f;
                }
                Vector2[] Inset(Func<int, float> by) { for (float s = 1f; s > 0.2f; s -= 0.25f) { var o = new Vector2[m]; for (int j = 0; j < m; j++) { int h = (j + m - 1) % m; Vector2 p0 = c2[j] - outw[h] * by(h) * s, p1 = c2[j] - outw[j] * by(j) * s; float cr = dir[h].x * dir[j].y - dir[h].y * dir[j].x; o[j] = Mathf.Abs(cr) < 0.12f ? (p0 + p1) * 0.5f : p0 + dir[h] * (((p1 - p0).x * dir[j].y - (p1 - p0).y * dir[j].x) / cr); } bool ok = PolyArea(o) > 0f; for (int j = 0; j < m && ok; j++) ok = Vector2.Dot(o[(j + 1) % m] - o[j], dir[j]) > 0.3f; if (ok) return o; } var w = c2.Aggregate(Vector2.zero, (a, q) => a + q) / m; return c2.Select(q => Vector2.Lerp(q, w, 0.12f)).ToArray(); }
                var mid2 = Inset(_ => Mathf.Min(k.half, ext * 0.05f)); var in2 = bev.Any(q => q > 0f) ? Inset(j => Mathf.Min(k.half, ext * 0.05f) + bev[j] * 0.9f) : mid2; var low = Enumerable.Range(0, m).Select(j => Mathf.Max(bev[j], bev[(j + m - 1) % m]) * 0.75f).ToArray(); var ha2 = in2.Select((q, j) => Vector2.Lerp(q, mid2[j], 0.707f)).ToArray();
                int fa = -1, fb = -1; float fs = 0f, tan = 0f; if (m >= 4 && ext > 13f && R(0, 1) < b.fold) { float bestD = 9f; for (int a = 0; a < m; a++) for (int e = a + 2; e < m; e++) { if (a == 0 && e == m - 1) continue; bool split = true; for (int q = 0; q < m && split; q++) if (q != a && q != e) { float z = Turn(in2[a], in2[e], in2[q]); split = q > a && q < e ? z < 0f : z > 0f; } if (!split) continue; float ls = Mathf.Abs(PolyArea(in2.Skip(a).Take(e - a + 1).ToArray())), all = Mathf.Abs(PolyArea(in2)), d = Mathf.Abs(ls / all - 0.5f) + R(0f, 0.22f); if (d < bestD) { bestD = d; fa = a; fb = e; } } if (fa >= 0) { fs = R(0, 1) < 0.5f ? 1f : -1f; tan = Mathf.Tan(R(k.fold0, k.fold1) * Mathf.Deg2Rad); } }
                float Fold(Vector2 q) { if (fa < 0) return 0f; var d = (in2[fb] - in2[fa]).normalized; float s = (d.x * (q.y - in2[fa].y) - d.y * (q.x - in2[fa].x)) * fs; return s > 0f ? Mathf.Min(s * tan, 5f) : 0f; }
                bool Sharp(int j) => bev[j] <= 0f && bev[(j + m - 1) % m] <= 0f; var in3 = in2.Select(q => Up3(q, Fold(q))).ToArray(); var ha3 = ha2.Select((q, j) => Sharp(j) ? in3[j] : Up3(q, Fold(q) + low[j] * 0.293f)).ToArray(); var mid3 = mid2.Select((q, j) => Sharp(j) ? in3[j] : Up3(q, Fold(q) + low[j])).ToArray(); var mc = mid2.Select((q, j) => Sharp(j) ? in2[j] : q).ToArray(); for (int j = 0; j < m; j++) if (Sharp(j)) ha2[j] = in2[j];
                shape[c] = (ci, dir, outw, bev, outer, in2, in3, ha2, ha3, mid3, mc, fa, fb, fs);
                for (int j = 0; j < m; j++) { int j2 = (j + 1) % m; float l0 = -Vector3.Dot(mid3[j] - c.c, c.n), l1 = -Vector3.Dot(mid3[j2] - c.c, c.n); for (int q = 0; q < outer[j].Count; q++) { int id = c.ring[outer[j][q]].id; float want = Mathf.Lerp(l0, l1, q / (outer[j].Count - 1f)) + 0.3f, depth = -Vector3.Dot(at[id] - c.c, c.n); need[id] = Mathf.Max(need[id], (want - depth) / Mathf.Max(0.35f, Vector3.Dot(c.n, nrm[id]))); } }
            }
            for (int id = 0; id < count; id++) { if (use[id].Count == 0 || sp.fix[id]) continue; at[id] -= nrm[id] * Mathf.Min(need[id], 8f); if (sp.low[id]) at[id].y = Low; }
            foreach (var c in sh.cells)
            {
                var (ci, dir, outw, bev, outer, in2, in3, ha2, ha3, mid3, mc, fa, fb, fs) = shape[c]; int m = ci.Length; bool green = lawn.Contains(c), soft = false; Vector2 To(Vector3 q) => new Vector2(Vector3.Dot(q - c.c, c.U), Vector3.Dot(q - c.c, c.V)); var av = ci.Select(q => nrm[c.ring[q].id]).ToArray(); var ed = Enumerable.Range(0, m).Select(j => { int h = (j + m - 1) % m; var v = outw[j] * bev[j] + outw[h] * bev[h]; return v.sqrMagnitude < 1e-6f ? Vector3.zero : (c.U * v.x + c.V * v.y).normalized; }).ToArray();
                bool two = bev.Max() > 3f; var now = c.main; Vector3 NI(int j, Vector3 f) => Vector3.Lerp(f, av[j], k.round).normalized; Vector3 NH(int j) => (c.n * 0.8f + ed[j] * 0.6f).normalized; Vector3 NM(int j) => (c.n * 0.5f + ed[j] * 0.87f).normalized;
                void Add3(Vector3 a, Vector3 p, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud, Vector3 na, Vector3 nb, Vector3 nd) { if (a == p || p == d || d == a) return; var x = Vector3.Cross(p - a, d - a); var f = x.magnitude < 0.12f ? c.n : x.normalized; sh.tris.Add(new CapeSheet.Tri { sub = green && (f.y > 0.45f || soft) ? 1 : 0, a = a, b = p, c = d, n = f, na = na == default ? f : na, nb = nb == default ? f : nb, nc = nd == default ? f : nd, ua = ua, ub = ub, uc = ud, cell = c, chart = now }); }
                void Face(int a, int p, int d) { var x = Vector3.Cross(in3[p] - in3[a], in3[d] - in3[a]); var f = x.magnitude < 0.12f ? c.n : x.normalized; Add3(in3[a], in3[p], in3[d], in2[a], in2[p], in2[d], NI(a, f), NI(p, f), NI(d, f)); }
                void Poly(int[] v, int kind) { var l = v.ToList(); while (l.Count > 3) { int best = -1; float bw = -1e9f; for (int q = 0; q < l.Count; q++) { Vector2 a = in2[l[(q + l.Count - 1) % l.Count]], p = in2[l[q]], d = in2[l[(q + 1) % l.Count]]; float ar = Turn(a, p, d); if (ar <= 0f || l.Any(z => { var w2 = in2[z]; return w2 != a && w2 != p && w2 != d && Turn(a, p, w2) >= 0f && Turn(p, d, w2) >= 0f && Turn(d, a, w2) >= 0f; })) continue; float fat = ar / Mathf.Max(1e-3f, Mathf.Max((p - a).sqrMagnitude, Mathf.Max((d - p).sqrMagnitude, (a - d).sqrMagnitude))); if (fat > bw) { bw = fat; best = q; } } if (best < 0) best = 0; Face(l[(best + l.Count - 1) % l.Count], l[best], l[(best + 1) % l.Count]); l.RemoveAt(best); } Face(l[0], l[1], l[2]); c.face.Add((v.Select(q => in2[q]).ToArray(), kind, Vector2.zero, 0f)); }
                if (fa < 0) Poly(Enumerable.Range(0, m).ToArray(), 0); else { Poly(Enumerable.Range(fa, fb - fa + 1).ToArray(), fs < 0f ? 1 : 0); Poly(Enumerable.Range(fb, m - fb + fa + 1).Select(q => q % m).ToArray(), fs < 0f ? 0 : 1); }
                for (int j = 0; j < m; j++)
                {
                    int j2 = (j + 1) % m; soft = Soft(c, outer[j]); c.edge.Add((in2[j], in2[j2], outw[j])); if (mid3[j] != in3[j] || mid3[j2] != in3[j2])
                    {
                        Vector3 f0 = NI(j, c.n), f1 = NI(j2, c.n), m0 = mid3[j] == in3[j] ? f0 : NM(j), m1 = mid3[j2] == in3[j2] ? f1 : NM(j2); if (two) { Vector3 h0 = mid3[j] == in3[j] ? f0 : NH(j), h1 = mid3[j2] == in3[j2] ? f1 : NH(j2); Add3(in3[j], ha3[j], ha3[j2], in2[j], ha2[j], ha2[j2], f0, h0, h1); Add3(in3[j], ha3[j2], in3[j2], in2[j], ha2[j2], in2[j2], f0, h1, f1); Add3(ha3[j], mid3[j], mid3[j2], ha2[j], mc[j], mc[j2], h0, m0, m1); Add3(ha3[j], mid3[j2], ha3[j2], ha2[j], mc[j2], ha2[j2], h0, m1, h1); }
                        else { Add3(in3[j], mid3[j], mid3[j2], in2[j], mc[j], mc[j2], f0, m0, m1); Add3(in3[j], mid3[j2], in3[j2], in2[j], mc[j2], in2[j2], f0, m1, f1); } c.face.Add((new[] { in2[j], mc[j], mc[j2], in2[j2] }, 2, outw[j], bev[j]));
                    }
                    var a = mc[j]; var dv = mc[j2] - mc[j]; float len = dv.magnitude; dv /= Mathf.Max(1e-4f, len); var ev = new Vector2(dv.y, -dv.x); var os = outer[j]; var pos = new List<(Vector3 p, Vector2 u)>(); float far = 0f; foreach (int q in os) { var w = at[c.ring[q].id]; float s = Vector2.Dot(To(w) - a, dv), sc = Mathf.Clamp(s, 0f, len), dd = (w - Vector3.Lerp(mid3[j], mid3[j2], len < 1e-3f ? 0f : sc / len)).magnitude; far = Mathf.Max(far, dd); pos.Add((w, new Vector2(Mathf.Clamp(s, -4f, len + 4f), -dd))); }
                    Vector2 oa = a, ob = mc[j2]; if (far < 5f) { for (int q = 0; q < pos.Count; q++) pos[q] = (pos[q].p, a + dv * pos[q].u.x - ev * pos[q].u.y); } else { now = new CapeSheet.Chart { far = true, from = a, dir = dv }; c.far.Add(now); oa = Vector2.zero; ob = new Vector2(len, 0f); }
                    int half = os.Count / 2; for (int q = 0; q + 1 < os.Count; q++) { bool left = q < half; Add3(left ? mid3[j] : mid3[j2], pos[q].p, pos[q + 1].p, left ? oa : ob, pos[q].u, pos[q + 1].u, default, default, default); } { var h = pos[Mathf.Min(half, os.Count - 1)]; Add3(mid3[j], h.p, mid3[j2], oa, h.u, ob, default, default, default); }
                    now.face.Add((new[] { oa }.Concat(pos.Select(q => q.u)).Append(ob).ToArray(), 3, outw[j], far)); now = c.main;
                }
            }
            for (int q = 0; q < sh.tris.Count; q++) { var t = sh.tris[q]; t.a.y = Mathf.Max(t.a.y, Low - 0.5f); t.b.y = Mathf.Max(t.b.y, Low - 0.5f); t.c.y = Mathf.Max(t.c.y, Low - 0.5f); sh.tris[q] = t; } /* 海面の下の端は、崖と同じ深さでそろえる */
            return sh;
        }

        // ================= 崖とつなぐ =================
        static Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt(v * 64f);
        /// <summary>崖の区画を外して、残った縁の点の列を返す（外から見て、右の足もとから、上を通って、左の足もとへ）。</summary>
        public static List<Vector3> Open(CapeChain c, Func<CapeSheet.Cell, bool> off, out int cells)
        {
            var gone = new HashSet<CapeSheet.Cell>(c.parts.SelectMany(s => s.cells).Where(off)); cells = gone.Count; var cut = c.parts.SelectMany(s => s.tris).Where(t => gone.Contains(t.cell)).ToList(); foreach (var s in c.parts) s.tris = s.tris.Where(t => !gone.Contains(t.cell)).ToList(); var e = new Dictionary<(Vector3Int, Vector3Int), (Vector3 a, Vector3 b)>(); foreach (var t in cut) foreach (var (a, b) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) if (Key(a) != Key(b)) e[(Key(a), Key(b))] = (a, b);
            var nx = new Dictionary<Vector3Int, (Vector3 a, Vector3 b)>(); foreach (var q in e) if (!e.ContainsKey((q.Key.Item2, q.Key.Item1)) && !(q.Value.a.y < -4.9f && q.Value.b.y < -4.9f)) { if (nx.ContainsKey(q.Key.Item1)) throw new InvalidOperationException("外した所の縁が、1点で触れている"); nx[q.Key.Item1] = q.Value; } var ends = new HashSet<Vector3Int>(nx.Values.Select(q => Key(q.b))); var start = nx.Where(q => !ends.Contains(q.Key)).ToList(); if (start.Count != 1) throw new InvalidOperationException($"外した所の縁が、1本でない（{start.Count}）"); var o = new List<Vector3> { start[0].Value.a }; var k = start[0].Key; while (nx.TryGetValue(k, out var s2)) { o.Add(s2.b); k = Key(s2.b); } return o;
        }
        /// <summary>となりの三角形と、共有していない辺の数（海の中の下の縁は、数えない）。</summary>
        public static int Loose(IEnumerable<CapeSheet.Tri> tris, Func<Vector3, bool> where = null) { var n = new Dictionary<(Vector3Int, Vector3Int), int>(); void E(Vector3 a, Vector3 b) { var x = Key(a); var y = Key(b); if (x == y) return; n.TryGetValue((x, y), out int c); n[(x, y)] = c + 1; } foreach (var t in tris) { E(t.a, t.b); E(t.b, t.c); E(t.c, t.a); } return n.Count(e => { n.TryGetValue((e.Key.Item2, e.Key.Item1), out int r); if (r == e.Value) return false; Vector3 a = (Vector3)e.Key.Item1 / 64f, b = (Vector3)e.Key.Item2 / 64f; return !(a.y < -4.9f && b.y < -4.9f) && (where == null || where(a) && where(b)); }); }

        // ================= 洞窟 =================
        /// <summary>洞窟の数字（ドット）：口の半分の幅、口の高さ、奥行き、奥の半分の幅と高さ、奥の曲がり、奥の岩の床の高さ、口のまん中の、横のずれ（右は岸壁の角が近いので、左へ寄せる）。</summary>
        public static float CaveW = 36f, CaveTop = 62f, CaveDeep = 118f, CaveW1 = 19f, CaveTop1 = 36f, CaveBend = 16f, CaveFloor = 13f, CaveX = -8f;
        /// <summary>洞窟の口のまわりの面を、岸壁の上へ出さないための数字（ドット）：岸壁の縁からの距離の、始めと終わり、岸壁の上での出っぱり。</summary>
        public static Vector3 CaveFit = new Vector3(8f, 24f, -2f); public static int CaveSeed = 1;
        public static CapeSheet Cave(CapeRelief.Set set, out string log)
        {
            var c = set.mid; var f = c.flats.First(q => q.n == "洞窟の口"); Vector2 a = P.CaveFace[0] * Per, b = P.CaveFace[1] * Per, t = (b - a).normalized, n = new Vector2(t.y, -t.x), o = (a + b) * 0.5f; Vector3 T = new Vector3(t.x, 0, -t.y), N = new Vector3(n.x, 0, -n.y), O = new Vector3(o.x, 0, -o.y); float half = (f.s1 - f.s0) * 0.5f, sc = (f.s0 + f.s1) * 0.5f; Vector3 Q(Vector3 p) { p -= O; return new Vector3(Vector3.Dot(p, T), p.y, Vector3.Dot(p, N)); }
            /* 外す区画：下の列は、滝の崖のきわから岸壁のきわまで。上の列は、まん中だけ。崖の深いみぞの点が、縁に入らないように選ぶ（入ると、ふちの岩が裏返る） */ var rim = Open(c, z => { float x = Q(z.c).x; return z.flat > 0.4f && (z.c.y < 70f ? x > -48f && x < 44f : z.c.y < 97f && x > -8f && x < 22f); }, out int cells); var poly = rim.Select(p => { var q = Q(p); return new Vector2(q.x, q.y); }).ToArray(); poly[0].y = poly[poly.Length - 1].y = -40f;
            float Void(Vector3 q) { float d = Mathf.Clamp01((3f - q.z) / CaveDeep), rx = Mathf.Lerp(CaveW, CaveW1, Mathf.Pow(d, 0.8f)), ry = Mathf.Lerp(CaveTop, CaveTop1, Mathf.Pow(d, 0.75f)), x = q.x - CaveX - CaveBend * d * d; float w = 3.2f * Noise(q, 24f, 27f, 3.3f); float v = SMax((Mathf.Pow(Mathf.Pow(Mathf.Abs(x) / rx, 2.4f) + Mathf.Pow(Mathf.Max(q.y, 0f) / ry, 2.4f), 1f / 2.4f) - 1f) * rx + w, -(q.z + CaveDeep - 3f), 22f); return SMax(v, Mathf.Lerp(CaveFloor, -16f, Sm(-72f, -14f, q.z)) + 2f * w - q.y, 8f); }
            var body = new Body { name = "洞窟", seed = Seed + 1 + CaveSeed * 1013, lo = O - T * 0f - new Vector3(80f, 0f, 20f), hi = O + new Vector3(80f, 118f, 26f), step = 3.4f, rim = rim, small = 14f, large = 28f, tall = 0.66f, tilt = 0.11f, edge = 4.5f }; { var pts = new[] { Q0(-66f, 14f), Q0(66f, 14f), Q0(-60f, -130f), Q0(60f, -130f) }; Vector3 Q0(float x, float z) => O + T * x + N * z; body.lo = new Vector3(pts.Min(p => p.x), 0, pts.Min(p => p.z)); body.hi = new Vector3(pts.Max(p => p.x), 132f, pts.Max(p => p.z)); }
            /* 口のまわりの面は、外した縁の点の出入りに合わせる（縁より引っこむと、口とは別の、黒いくぼみになる） */ var edge = rim.Select(p => Q(p)).Where(q => q.y > 0f).ToArray(); float Front(Vector3 q, float v) { float a = 0f, w = 0f; foreach (var e in edge) { float d = 1f / (((e.x - q.x) * (e.x - q.x) + (e.y - q.y) * (e.y - q.y)) + 30f); d *= d; a += d * e.z; w += d; } float z = Mathf.Lerp(5f, Mathf.Max(a / w, 1f), Sm(2f, 24f, v)); /* 岸壁の上へは出さない（歩ける所の表を変えない） */ var g = (o + t * q.x + n * z) / Per; float low = Mathf.Min(z, CaveFit.z); return P.Inside(P.QuayP, g) ? low : Mathf.Lerp(low, z, Sm(CaveFit.x, CaveFit.y, P.EdgeDist(P.QuayP, g) * Per)); }
            body.f = p => { var q = Q(p); float v = Void(q); return SMax(q.z - Front(q, v) - 3f * Mathf.Exp(-v * v / 260f), -v, 9f); }; body.keep = p => { var q = Q(p); { float v = Void(q); if (q.z < Front(q, v) - 14f) return v < 9f; } var u = new Vector2(q.x, q.y); return P.Inside(poly, u) && Near(poly, u) > 5f || Void(q) < 4f && q.z < 0f; };
            body.dark = p => { var q = Q(p); return Mathf.Lerp(0.03f, 1f, Sm(-40f, 4f, q.z)); }; body.wave = p => 1f - Sm(20f, 50f, p.y); var sh = Carve(body); LastRim = rim; log = $"洞窟：外した崖の区画 {cells}、区画 {sh.cells.Count}、三角形 {sh.tris.Count}"; return sh;
        }
        static float Near(Vector2[] line, Vector2 p) { float d = 1e9f; for (int i = 0; i + 1 < line.Length; i++) d = Mathf.Min(d, P.SegDist(line[i], line[i + 1], p)); return d; }

        // ================= アーチの岩 =================
        /// <summary>アーチの数字：穴のまん中（割り付けの r・f）、壁の向き（度。0＝画面と平行）、ドットで、穴の半分の幅・高さ、岩の半分の厚み、いちばん高い所。海の側の足の、下の太さ・下ほど厚くなる量・足もとの角の丸み・上の太さ。割り方の種（12〜24個を数字で比べて選んだ。とげが出ず、大きさの目安が全部入る物）。</summary>
        public static Vector2 ArchAt = new Vector2(-10.62f, -5.56f); public static float ArchTurn = 32f, ArchW = 43.5f, ArchH = 91f, ArchT = 30f, ArchTop = 142f, ArchLeg = 77f, ArchFoot = 7f, ArchRound = 58f, ArchNeck = 62f; public static int ArchSeed = 10;
        public static Vector3 ArchA => new Vector3(-Mathf.Cos(ArchTurn * Mathf.Deg2Rad), 0f, Mathf.Sin(ArchTurn * Mathf.Deg2Rad)); public static Vector3 ArchN => new Vector3(Mathf.Sin(ArchTurn * Mathf.Deg2Rad), 0f, Mathf.Cos(ArchTurn * Mathf.Deg2Rad));
        /// <summary>アーチの中の座標：x＝海の側の足へ、y＝高さ、z＝穴を抜けて手前へ。</summary>
        public static Vector3 ArchQ(Vector3 p) { p -= L(ArchAt.x, ArchAt.y); return new Vector3(Vector3.Dot(p, ArchA), p.y, Vector3.Dot(p, ArchN)); }
        public static float ArchHalf(float y) => ArchT + ArchFoot * (1f - Sm(5f, 95f, y)) - 6f * Band(y);
        /// <summary>穴の外なら正、中なら負。</summary>
        public static float ArchHole(Vector3 q) => (Mathf.Pow(Mathf.Pow(Mathf.Abs(q.x) / ArchW, 2.4f) + Mathf.Pow(Mathf.Max(q.y, 0f) / ArchH, 2.4f), 1f / 2.4f) - 1f) * ArchW;
        static float ArchWall(Vector3 q)
        {
            float y = q.y, nb = Band(y), leg = Mathf.Lerp(ArchLeg, ArchNeck, Sm(0f, 100f, y)) - 6.5f * nb, pier = 49f + 8f * (1f - Sm(5f, 90f, y)) - 6f * nb, top = ArchTop - 23f * (1f - Sm(-95f, -15f, q.x)) - 9f * Sm(20f, 70f, q.x), ends = SMax(q.x - ArchW - leg, -q.x - ArchW - pier, 6f); return SMax(SMax(SMax(Mathf.Abs(q.z) - ArchHalf(y), y - top, 20f), ends, Mathf.Lerp(ArchRound, 24f, Sm(45f, 105f, y))), -ArchHole(q), 9f);
        }
        public static CapeSheet Arch(CapeRelief.Set set, out string log)
        {
            var c = set.up; var f = c.flats.First(q => q.n == "アーチの付け根"); Vector3 Q(Vector3 p) { var u = c.line.Unmap(new Vector2(p.x, -p.z)); return new Vector3(u.x - f.s0, p.y, u.y); }
            var rim = Open(c, z => z.s > f.s0 + 2f && z.s < f.s0 + 80f && z.c.y < 122f && z.flat > 0.9f, out int cells); var poly = rim.Select(p => { var q = Q(p); return new Vector2(q.x, q.y); }).ToArray(); poly[0].y = poly[poly.Length - 1].y = -40f; var root = L(-10.2f, -4.66f);
            float F(Vector3 p) { var q = Q(p); float x = (p.x - root.x) / 31f, z = (p.z - root.z) / 26f, foot = SMax((Mathf.Sqrt(x * x + z * z) - 1f) * 26f, p.y - 113f, 14f), body = SMin(ArchWall(ArchQ(p)), foot, 16f) + 6.5f * Noise(p, 34f, 74f, 1.9f) + 2.4f * Noise(p, 60f, 17f, 4.4f) + 1.8f * Noise(p, 13f, 22f, 7.1f); return SMin(body, q.z - 9f, 12f); }
            var ends = new[] { (-125f, -46f), (-125f, 46f), (128f, -46f), (128f, 46f) }.Select(e => L(ArchAt.x, ArchAt.y) + ArchA * e.Item1 + ArchN * e.Item2).Append(c.line.Map(f.s0 - 6f, 0f, 0f)).Append(c.line.Map(f.s0 + 92f, 0f, 0f)).ToArray();
            var body2 = new Body { name = "アーチの岩", seed = Seed + 2 + ArchSeed * 1009, step = 4f, f = F, rim = rim, small = 13f, large = 33f, tall = 0.46f, mix = 0.38f, bump = 1.4f, tilt = 0.15f, fold = 0.85f, edge = 5f, lo = new Vector3(ends.Min(p => p.x), 0f, ends.Min(p => p.z)), hi = new Vector3(ends.Max(p => p.x), ArchTop + 16f, ends.Max(p => p.z)) };
            body2.keep = p => { var q = Q(p); if (q.z > 17f) return true; var u = new Vector2(q.x, q.y); return P.Inside(poly, u) && Near(poly, u) > 5f; }; body2.dark = p => { var q = ArchQ(p); return Mathf.Abs(q.z) < ArchHalf(q.y) - 6f && ArchHole(q) < 9f && q.y < ArchH + 9f ? 0.66f : 1f; };
            body2.grass = (p, n) => n.y > 0.74f && p.y > 95f; body2.wind = p => Sm(70f, 120f, p.y); /* 足では縦に、穴の上では穴から外へ向けて、長い区画にする */ body2.along = p => { var q = ArchQ(p); var o = ArchA * q.x + Vector3.up * Mathf.Max(8f, q.y - 34f); return Vector3.Lerp(Vector3.up, o.normalized, Sm(40f, 92f, q.y) * (1f - Sm(56f, 92f, Mathf.Abs(q.x)))).normalized; }; var sh = Carve(body2); LastRim = rim; log = $"アーチ：外した崖の区画 {cells}、区画 {sh.cells.Count}、三角形 {sh.tris.Count}"; return sh;
        }

        // ================= 海の岩 =================
        /// <summary>海の岩。滝つぼ（2×2P）・洞窟の口の正面・砂浜・岸壁の前の海には、置かない。海の岩1つ：r・f＝場所、w・d・h＝左右と奥行きの半分の幅・海の面からの高さ（人の背丈＝1）、turn＝向き（度）、n＝かたまりの数、grass＝上に草。</summary>
        public struct Rock { public float r, f, w, d, h, turn; public int n, seed; public bool grass; public string at; public float Size => Mathf.Max(w, d) * 2f; public int Class => Size >= 0.8f ? 0 : Size >= 0.4f ? 1 : 2; public Vector2 Q => new Vector2(r, f); }
        static Rock K(string at, float r, float f, float w, float d, float h, float turn, int n, bool grass = false) => new Rock { at = at, r = r, f = f, w = w, d = d, h = h, turn = turn, n = n, grass = grass };
        public static readonly Rock[] Rocks = new[]
        {
            // 大きい岩（0.8〜1.3P）
            K("岩場", -8.20f, -6.85f, 0.62f, 0.50f, 0.66f, 12f, 6, true), K("岩場", -6.72f, -6.62f, 0.46f, 0.38f, 0.46f, -20f, 5, true), K("アーチの足", -10.72f, -7.28f, 0.48f, 0.38f, 0.46f, 25f, 5, true), K("崖の足もと", -8.02f, -4.98f, 0.50f, 0.36f, 0.58f, -8f, 5, true),
            // 中くらいの岩（0.4〜0.8P）
            K("岩場", -7.46f, -7.16f, 0.35f, 0.29f, 0.36f, 30f, 4), K("岩場", -8.96f, -7.10f, 0.29f, 0.24f, 0.28f, -25f, 3), K("アーチの足", -12.55f, -6.02f, 0.27f, 0.24f, 0.30f, 10f, 3), K("アーチの足", -11.32f, -6.98f, 0.33f, 0.26f, 0.38f, -15f, 4), K("アーチの付け根", -9.42f, -5.66f, 0.36f, 0.28f, 0.40f, 20f, 4), K("滝つぼのまわり", -7.26f, -3.98f, 0.35f, 0.27f, 0.40f, 35f, 4), K("滝つぼのまわり", -5.62f, -4.16f, 0.27f, 0.22f, 0.26f, -30f, 3),
            // 小さい岩（0.15〜0.4P）。大きい岩のまわりに寄せる
            K("岩場", -8.62f, -7.46f, 0.18f, 0.15f, 0.17f, 0f, 2), K("岩場", -8.20f, -7.58f, 0.14f, 0.12f, 0.13f, 40f, 1), K("岩場", -7.52f, -6.52f, 0.16f, 0.13f, 0.15f, 20f, 2), K("岩場", -6.16f, -6.78f, 0.17f, 0.14f, 0.15f, -35f, 2), K("岩場", -6.98f, -7.12f, 0.15f, 0.12f, 0.12f, 10f, 1), K("岩場", -6.36f, -7.12f, 0.13f, 0.11f, 0.13f, 70f, 1),
            K("アーチの足", -10.12f, -7.44f, 0.18f, 0.15f, 0.16f, 15f, 2), K("アーチの足", -11.22f, -7.46f, 0.14f, 0.12f, 0.11f, -20f, 1), K("アーチの足", -10.30f, -6.90f, 0.14f, 0.12f, 0.13f, 50f, 1), K("アーチの付け根", -9.02f, -5.92f, 0.17f, 0.14f, 0.15f, -10f, 2),
            K("崖の足もと", -7.40f, -4.86f, 0.19f, 0.16f, 0.20f, 30f, 2), K("崖の足もと", -8.60f, -5.36f, 0.16f, 0.13f, 0.13f, -40f, 1), K("滝つぼのまわり", -6.72f, -4.14f, 0.18f, 0.14f, 0.16f, 5f, 2), K("滝つぼのまわり", -5.16f, -4.02f, 0.15f, 0.12f, 0.14f, 25f, 1), K("滝つぼのまわり", -7.06f, -3.20f, 0.16f, 0.14f, 0.19f, -15f, 2), K("滝つぼのまわり", -4.60f, -3.36f, 0.15f, 0.13f, 0.13f, 40f, 2), K("洞窟の口の横", -4.60f, -1.98f, 0.15f, 0.13f, 0.20f, 15f, 2), K("洞窟の口の横", -4.62f, -2.42f, 0.12f, 0.11f, 0.13f, 45f, 1),
        };
        public static CapeSheet Stone(int no) => Stone(Rocks[no], no, $"海の岩 {no + 1:00}"); /// <summary>岩1つを、海の面の高さで作る（滝の岩〔CapeFall〕も、同じ作り。高さは、あとで上げる）。</summary>
        public static CapeSheet Stone(Rock k, int no, string name)
        {
            var g = new System.Random(Seed * 100 + no * 17 + k.seed); float R(float x, float y) => x + (float)g.NextDouble() * (y - x); float ca = Mathf.Cos(k.turn * Mathf.Deg2Rad), sa = Mathf.Sin(k.turn * Mathf.Deg2Rad), w = k.w * Per, d = k.d * Per, h = k.h * Per, o = R(0f, 40f); var at = L(k.r, k.f); var l = new List<(Vector3 c, Vector3 r)>(); float big = k.n == 1 ? 1f : k.n == 2 ? 0.74f : 0.62f;
            l.Add((new Vector3(R(-0.08f, 0.08f) * w * (k.n > 1 ? 1.6f : 0f), -h * 0.12f, -d * (k.n > 1 ? 0.12f : 0f)), new Vector3(w * big, h * 1.08f, d * Mathf.Min(1f, big * 1.18f)))); float a0 = R(0f, 6.28f); for (int i = 1; i < k.n; i++) { float a = a0 + (i - 1 + R(-0.18f, 0.18f)) * 6.28f / (k.n - 1), s = R(0.40f, 0.54f) * (k.n == 2 ? 1.1f : 1f); l.Add((new Vector3(Mathf.Cos(a) * w * (1f - s), -h * 0.10f, Mathf.Sin(a) * d * (1f - s)), new Vector3(w * s, h * R(0.45f, 0.84f), d * s * 1.1f))); }
            float F(Vector3 p) { var q = p - at; q = new Vector3(q.x * ca + q.z * sa, q.y, -q.x * sa + q.z * ca); float v = 1e9f; foreach (var (c, r) in l) { var u = q; u.y = Mathf.Max(u.y, c.y); float e = Boulder(u - c, r); v = v > 1e8f ? e : SMin(v, e, 0.03f * w + 0.6f); } return v + 0.055f * w * Noise(p, w * 0.8f, h * 0.9f, o) + 0.05f * w * Band(p.y) * (h > 14f ? 1f : 0f); }
            float m = Mathf.Max(w, d) + 6f, z = Mathf.Sqrt(w * d); return Carve(new Body { name = name, seed = Seed * 31 + no * 101, f = F, lo = at - new Vector3(m, 0f, m), hi = at + new Vector3(m, h * 1.2f + 6f, m), step = Mathf.Clamp(z * 0.13f, 1.2f, 3f), small = Mathf.Lerp(5.5f, 11f, Mathf.InverseLerp(6f, 28f, z)), large = Mathf.Lerp(8.5f, 20f, Mathf.InverseLerp(6f, 28f, z)), tall = 0.55f, mix = 0.34f, bump = Mathf.Min(1f, z * 0.03f), edge = Mathf.Lerp(1.6f, 3.4f, Mathf.InverseLerp(6f, 28f, z)), wear = 0.8f, fold = 0.7f, tilt = 0.14f, wave = p => Mathf.Lerp(1f, 0.45f, Sm(8f, 17f, p.y)), wind = _ => 0.6f, grass = (p, n) => k.grass && n.y > 0.80f && p.y > h * 0.62f });
        }

        // ================= 計測（指示の第5節） =================
        static float[] Span(IEnumerable<Vector3> v, Func<Vector3, float> by) { var l = v.Select(by).ToArray(); return new[] { l.Min(), l.Max() }; }
        /// <summary>出来た形から測る：アーチ（外の高さ、穴の高さ・幅、上の岩の厚み、奥行き、足の太さ）、洞窟の口（幅・高さ・奥行き）、海の岩（大・中・小、海の面に占める割合）。単位は、人の背丈＝1。</summary>
        public static string Size(IList<CapeSheet> parts)
        {
            string log = ""; const float p = Per; foreach (var s in parts.Where(q => q.name == "アーチの岩"))
            {
                // 穴のまん中の列から、上・左右・前後へ、光線で測る
                var t = s.tris.Select(q => (a: ArchQ(q.a), b: ArchQ(q.b), c: ArchQ(q.c))).ToArray(); float Hit(Vector3 o, Vector3 d, bool last = false) { float best = last ? -1f : 1e9f; foreach (var (a, b, c) in t) { Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2); float k = Vector3.Dot(e1, h); if (Mathf.Abs(k) < 1e-6f) continue; var w = o - a; float u = Vector3.Dot(w, h) / k; if (u < 0f || u > 1f) continue; var q = Vector3.Cross(w, e1); float v = Vector3.Dot(d, q) / k; if (v < 0f || u + v > 1f) continue; float x = Vector3.Dot(e2, q) / k; if (x > 0.01f) best = last ? Mathf.Max(best, x) : Mathf.Min(best, x); } return best; }
                var mid = new Vector3(0f, 4f, 0f); float top = new[] { -8f, 0f, 8f }.Max(x => Hit(new Vector3(x, 4f, 0f), Vector3.up)) + 4f, roof = Hit(new Vector3(0f, 4f, 0f), Vector3.up, true) + 4f, wide = new[] { 12f, 24f, 36f, 48f }.Max(y => Hit(new Vector3(0f, y, 0f), Vector3.right) + Hit(new Vector3(0f, y, 0f), Vector3.left)), crest = s.tris.Max(q => Mathf.Max(q.a.y, Mathf.Max(q.b.y, q.c.y)));
                float Thick(float y) => Hit(new Vector3(0f, y, 0f), Vector3.right, true) - Hit(new Vector3(0f, y, 0f), Vector3.right); float Deep(float x, float y) => Hit(new Vector3(x, y, 0f), Vector3.forward, true) + Hit(new Vector3(x, y, 0f), Vector3.back, true); var dp = new[] { (0f, 112f), (-14f, 112f), (14f, 112f), (62f, 60f), (62f, 30f) }.Select(q => Deep(q.Item1, q.Item2)).ToArray();
                log += $"アーチ：外の高さ {crest / p:F2}、穴の高さ {top / p:F2}・幅 {wide / p:F2}、穴の上の岩の厚み {(roof - top) / p:F2}、奥行き（穴を抜ける向き） {dp.Min() / p:F2}〜{dp.Max() / p:F2}、海の側の足の太さ 下 {Thick(2f) / p:F2}・波の帯 {Thick(13f) / p:F2}・中 {Thick(45f) / p:F2}・上 {Thick(80f) / p:F2}\n";
            }
            if (parts.Any(q => q.name == "洞窟")) log += $"洞窟：口の幅 {CaveW * 2f / p:F2}・高さ {CaveTop / p:F2}、奥行き {CaveDeep / p:F2}、奥の幅 {CaveW1 * 2f / p:F2}・高さ {CaveTop1 / p:F2}（元の形の数字。彫ったあとの口は、固定アングルの画面で測る）\n";
            var st = parts.Where(q => q.name.StartsWith("海の岩")).ToArray(); if (st.Length > 0)
            {
                var size = st.Select(s => { var v = s.tris.SelectMany(q => new[] { q.a, q.b, q.c }).ToArray(); return Enumerable.Range(0, 18).Max(i => { float a = i * 10f * Mathf.Deg2Rad; var e = Span(v, q => q.x * Mathf.Cos(a) + q.z * Mathf.Sin(a)); return e[1] - e[0]; }) / p; }).ToArray(); int[] n = { size.Count(x => x >= 0.8f), size.Count(x => x >= 0.4f && x < 0.8f), size.Count(x => x < 0.4f) }; log += $"海の岩 {st.Length}：大（0.8〜） {n[0]}・中（0.4〜0.8） {n[1]}・小（〜0.4） {n[2]}、大きさ {size.Min():F2}〜{size.Max():F2}\n　" + string.Join(" ", size.Select((x, i) => $"{Rocks[i].at}{x:F2}")) + "\n";
            }
            return log;
        }

        // ================= 組み立て =================
        /// <summary>作る物：c＝洞窟、a＝アーチ、r＝海の岩。</summary>
        public static string Use = "car";
        /// <summary>次に組み立てるとき、アーチと岩の草木の行（Cape_Plants.txt）を、決まりから作り直す。</summary>
        public static bool Replan;
        public const string Pic = "Cape1/cape_relief_rocks.png"; static readonly string[] Names = { "洞窟の岩", "アーチの岩", "海の岩" };
        public static bool Mine(string name) => Array.IndexOf(Names, name) >= 0; public static bool Own(string row) => row.StartsWith("アーチ・") || row.StartsWith("アーチの上の縁") || row.StartsWith("海の岩・");
        public sealed class Made { public List<CapeSheet>[] parts = { new List<CapeSheet>(), new List<CapeSheet>(), new List<CapeSheet>() }; public CapeInk ink; public string log = ""; public IEnumerable<CapeSheet> All => parts.SelectMany(p => p); }

        /// <summary>崖の区画を外し、岩を作って、絵を焼く。set の崖は、外した所が開いた形になる（崖の絵は、変わらない）。</summary>
        public static Made Make(CapeRelief.Set set)
        {
            var m = new Made(); int Around(CapeChain c, IEnumerable<CapeSheet.Tri> add, string flat) { var f = c.flats.First(q => q.n == flat); return Loose(c.parts.SelectMany(s => s.tris).Concat(add), v => { var q = c.line.Unmap(new Vector2(v.x, -v.z)); return q.x > f.s0 - 30f && q.x < f.s1 + 40f && v.y < f.y1 + 45f; }); }
            string Seam(CapeSheet s, List<Vector3> rim) { var v = s.tris.SelectMany(t => new[] { t.a, t.b, t.c }).ToArray(); var d = rim.Select(q => v.Min(w => (w - q).magnitude)).ToArray(); return $"つなぎ目の点 {rim.Count}、合わない点 {d.Count(x => x > 0.01f)}、いちばん大きいずれ {d.Max():F3}ドット"; }
            if (Use.Contains("c")) { int was = Around(set.mid, new CapeSheet.Tri[0], "洞窟の口"); var s = Cave(set, out string l); m.parts[0].Add(s); m.log += $"\n{l}、{Seam(s, LastRim)}、まわりの共有していない辺 {Around(set.mid, s.tris, "洞窟の口")}（彫る前 {was}）"; }
            if (Use.Contains("a")) { int was = Around(set.up, new CapeSheet.Tri[0], "アーチの付け根"); var s = Arch(set, out string l); m.parts[1].Add(s); m.log += $"\n{l}、{Seam(s, LastRim)}、まわりの共有していない辺 {Around(set.up, s.tris, "アーチの付け根")}（彫る前 {was}）"; }
            if (Use.Contains("r")) { for (int i = 0; i < Rocks.Length; i++) m.parts[2].Add(Stone(i)); m.log += $"\n海の岩 {Rocks.Length}、区画 {m.parts[2].Sum(q => q.cells.Count)}、三角形 {m.parts[2].Sum(q => q.tris.Count)}、共有していない辺 {m.parts[2].Sum(q => Loose(q.tris))}"; }
            m.ink = new CapeInk(CapeRelief.Seed + 9, new CapeCarveRule()); m.ink.Bake(m.All.ToList()); m.log += $"\n岩の絵 2048×{m.ink.height}（使った所 {m.ink.used}ドット）\n" + Size(m.All.ToList()); return m;
        }
        static List<Vector3> LastRim;
        static Material Save(CapeInk k) => Paint(k, Pic, "Cape1/M_Cape_ReliefRocks"); public static Material Paint(CapeInk k, string Pic, string material)
        {
            string p = PixelAssetUtil.TextureFolder + "/" + Pic; var t = k.Texture(); var png = t.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(t); if (!File.Exists(p) || !File.ReadAllBytes(p).SequenceEqual(png)) { File.WriteAllBytes(p, png); AssetDatabase.ImportAsset(p); } var m = CornerBuilder.Lit(material, Pic, Color.white, 0.1f); if (m.GetFloat("_Cull") != 0f) { m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); } return m;
        }
        /// <summary>シーンに置く。今ある草木を置いたあとに呼ぶ（今ある草木の形を、変えないため）。</summary>
        public static string Place(Made m, Func<string, Transform> root, Action<string, PixelMeshBuilder, Material> put, Action<string, int> count)
        {
            var mat = Save(m.ink); var turf = new List<(Vector3 a, Vector3 b, Vector3 c)>(); for (int i = 0; i < 3; i++) if (m.parts[i].Count > 0) { put(Names[i], Mesh(m.parts[i], m.ink, turf), mat); count(Names[i], m.parts[i].Count); }
            string log = m.log; if (turf.Count > 0) log += CapePlants.PutRocks(root, turf, root("崖").GetComponentsInChildren<MeshFilter>().Where(f => Mine(f.name)).Select(f => f.sharedMesh), () => Rows(m), Replan, count); Replan = false; return log;
        }

        /// <summary>アーチと海の岩の草木の行を、決まりから作る：芝の面の上に株を散らし、芝の手前の縁に、垂れる草とつるを付ける。</summary>
        static List<CapePlants.Row> Rows(Made m)
        {
            var g = new System.Random(Seed + 900); float R(float x, float y) => x + (float)g.NextDouble() * (y - x); var o = new List<CapePlants.Row>(); int seed = 91000; void Add(string kind, string name, Vector3 p, float a, float b, float c, float d) => o.Add(new CapePlants.Row { kind = kind, name = name, r = p.x / Per, f = -p.z / Per, y = p.y, a = a, b = b, c = c, d = d, seed = ++seed }); float Deg(Vector3 e) => Mathf.Atan2(-e.z, e.x) * Mathf.Rad2Deg;
            string Pick() { float r = R(0f, 1f); return r < 0.52f ? "草" : r < 0.74f ? "花2" : r < 0.88f ? "花" : r < 0.96f ? "白い花" : "しだ"; }
            foreach (var s in m.parts[1].Concat(m.parts[2]))
            {
                var lawn = s.tris.Where(t => t.sub == 1).ToArray(); if (lawn.Length == 0) continue; bool arch = s.name == "アーチの岩"; float gap = arch ? 12f : 4.5f, ox = R(0f, 50f); var acc = new List<float>(); float sum = 0; foreach (var t in lawn) { sum += t.n.y > 0.6f ? Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f : 0f; acc.Add(sum); } var at = new List<Vector3>(); var mid = lawn.Aggregate(Vector3.zero, (q, t) => q + (t.a + t.b + t.c) / 3f) / lawn.Length;
                for (int n = 0; n < (arch ? 1500 : 60); n++) { float x = R(0f, sum); var t = lawn[Mathf.Min(acc.FindIndex(q => q >= x), lawn.Length - 1)]; float u = R(0f, 1f), v = R(0f, 1f); if (u + v > 1f) { u = 1f - u; v = 1f - v; } var p = t.a + (t.b - t.a) * u + (t.c - t.a) * v; if (at.Any(q => (q - p).magnitude < gap) || arch && Mathf.PerlinNoise(p.x / 34f + 50f + ox, p.z / 34f + 50f) < 0.50f) continue; if (!arch && at.Count >= Mathf.Clamp(sum / 38f, 3f, 8f)) break; at.Add(p); var e = arch ? ArchN * (ArchQ(p).z >= -4f ? 1f : -1f) : (p - mid).sqrMagnitude > 1f ? p - mid : Vector3.forward; string k = arch ? Pick() : "草ひと株"; Add("棚の株", (arch ? "アーチ・" : "海の岩・") + k, p, Deg(e), arch ? R(0.42f, 0.95f) : R(0.2f, 0.8f), g.Next(4), g.Next(2)); }
                if (!arch) continue;
                // 芝の縁：手前は、ほとんど全部に垂れる草。うしろは、まばらに。つるは、手前と海の側に、間をあけて
                Vector3Int K(Vector3 v) => Vector3Int.RoundToInt(v * 64f); var e2 = new HashSet<(Vector3Int, Vector3Int)>(lawn.SelectMany(t => new[] { (K(t.a), K(t.b)), (K(t.b), K(t.c)), (K(t.c), K(t.a)) })); var edge = lawn.SelectMany(t => new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }).Where(q => (q.Item1 - q.Item2).magnitude > 1.5f && !e2.Contains((K(q.Item2), K(q.Item1)))).Select(q => (a: q.Item1, b: q.Item2, o: Vector3.Cross(q.Item2 - q.Item1, Vector3.up).normalized)).OrderBy(q => ArchQ(q.a).x).ToArray(); var vine = new List<Vector3>(); var hang = new List<Vector3>();
                foreach (var (a, b, e) in edge) { float f = Vector3.Dot(e, ArchN), sea = Vector3.Dot(e, ArchA), len = (b - a).magnitude; bool front = f > 0.25f || sea > 0.6f; for (float d = 4f; d < Mathf.Max(5f, len); d += 9f) { var p = Vector3.Lerp(a, b, Mathf.Clamp01(d / len)); if (hang.Any(q => (q - p).magnitude < 7f) || R(0, 1) > (front ? 0.86f : 0.45f)) continue; hang.Add(p); Add("棚の垂れる草", "アーチ・縁", p, Deg(e), R(8f, 13f), 0f, 0f); } var c = (a + b) * 0.5f; if (!front || vine.Any(q => (q - c).magnitude < 19f)) continue; vine.Add(c); bool over = Mathf.Abs(ArchQ(c).x) < ArchW + 6f; Add("つる", "アーチの上の縁", c, Deg(e), over ? R(22f, 46f) : R(34f, 74f), g.Next(2), R(0, 1) < 0.65f ? 0f : 1f); }
            }
            return o;
        }

        // ================= 絵と形 =================
        public static PixelMeshBuilder Mesh(IEnumerable<CapeSheet> parts, CapeInk ink, List<(Vector3 a, Vector3 b, Vector3 c)> turf)
        {
            var b = new PixelMeshBuilder(1); foreach (var s in parts) foreach (var t in s.tris) { Vector3 A = CapeLine.World(t.a), B = CapeLine.World(t.b), C = CapeLine.World(t.c), n = CapeLine.WorldDir(t.n); if (t.sub == 1) turf.Add(Vector3.Cross(B - A, C - A).y >= 0 ? (A, B, C) : (A, C, B)); else b.AddTriangle(0, A, B, C, ink.Uv(t.chart, t.ua), ink.Uv(t.chart, t.ub), ink.Uv(t.chart, t.uc), CapeLine.WorldDir(t.na), CapeLine.WorldDir(t.nb), CapeLine.WorldDir(t.nc), n); } return b;
        }
    }
}
