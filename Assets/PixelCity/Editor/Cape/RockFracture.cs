using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し5 崖の面を割れ方の計算で作る。案56）：岩のかたまり1つ。平らな面で囲まれた、へこみのない立体。
    /// 割れ目も、角の欠けも、「平らな面で切り落とす」（Clip）だけで作る。割れ目の面は、となりどうしで同じ面を使うので、すき間も重なりもできない。
    /// 単位はドット（1マス＝128ドット）。
    /// </summary>
    public sealed class RockSolid
    {
        /// <summary>面の種類：表（崖の前の面）、割れ目、欠け（角を落とした面）、上（草が乗る平らな面）、うしろ。</summary>
        public enum Kind { Front, Cut, Chip, Top, Back }
        public sealed class Face { public List<Vector3> p; public Vector3 n; public Kind kind; public float Area { get { Vector3 s = Vector3.zero; for (int i = 1; i + 1 < p.Count; i++) s += Vector3.Cross(p[i] - p[0], p[i + 1] - p[0]); return s.magnitude * 0.5f; } } public Vector3 Mid { get { Vector3 s = Vector3.zero; foreach (var q in p) s += q; return s / p.Count; } } }
        public List<Face> f = new List<Face>();
        /// <summary>どの張り出しの、どの向きの岩か（外の向き）。色を決めるときの値（0＝へこみの奥、1＝前）。</summary>
        public Vector3 outN; public float front = 1f; public int group; public Bounds box; public Vector3 mid; public int pic = -1, ox, oy, flip = 1; public bool foot, deep; /// <summary>角の面の明るさを、となりの面へなめらかにつなぐ度合い（0＝角ばったまま。試し5b：侵食で丸くなった岩）。</summary>
        public float soft; /// <summary>試し5c：侵食で落とす角の丸みの半径（となりの岩と接しない角）、波の強さ、丸みの上限、上の縁の岩か。</summary>
        public float wear, wave, lim; public bool rim, join; public RockSolid host; /// <summary>岩ごとの明るさ（試し5c）。</summary>
        public float tone = 1f;
        const float E = 1e-3f;

        public static RockSolid Box(Vector3 lo, Vector3 hi)
        {
            var s = new RockSolid(); Vector3 P(int i) => new Vector3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z);
            void F(int a, int b, int c, int d, Vector3 n) => s.f.Add(new Face { p = new List<Vector3> { P(a), P(b), P(c), P(d) }, n = n, kind = Kind.Back });
            F(0, 2, 6, 4, Vector3.left); F(1, 3, 7, 5, Vector3.right); F(0, 1, 5, 4, Vector3.down); F(2, 3, 7, 6, Vector3.up); F(0, 1, 3, 2, Vector3.back); F(4, 5, 7, 6, Vector3.forward); return s;
        }

        /// <summary>面（n・x ＝ d）の、n の側を切り落とす。全部なくなったら false。</summary>
        public bool Clip(Vector3 n, float d, Kind kind)
        {
            bool any = false, all = true; foreach (var a in f) foreach (var p in a.p) { float s = Vector3.Dot(n, p) - d; if (s > E) any = true; else if (s < -E) all = false; }
            if (!any) return f.Count > 0; if (all) { f.Clear(); return false; }
            var cap = new List<Vector3>(); var o = new List<Face>();
            foreach (var a in f)
            {
                var q = new List<Vector3>(); int c = a.p.Count; for (int i = 0; i < c; i++)
                {
                    Vector3 u = a.p[i], v = a.p[(i + 1) % c]; float su = Vector3.Dot(n, u) - d, sv = Vector3.Dot(n, v) - d; if (su <= E) { q.Add(u); if (su >= -E) cap.Add(u); }
                    if (su > E && sv < -E || su < -E && sv > E) { var x = Vector3.Lerp(u, v, su / (su - sv)); q.Add(x); cap.Add(x); }
                }
                if (q.Count >= 3) { a.p = q; o.Add(a); }
            }
            var uq = new List<Vector3>(); foreach (var p in cap) if (!uq.Any(k => (k - p).sqrMagnitude < 1e-4f)) uq.Add(p);
            if (uq.Count >= 3) { Vector3 m = Vector3.zero; foreach (var p in uq) m += p; m /= uq.Count; Vector3 ax = (uq[0] - m).normalized, ay = Vector3.Cross(n, ax); o.Add(new Face { p = uq.OrderBy(p => Mathf.Atan2(Vector3.Dot(p - m, ay), Vector3.Dot(p - m, ax))).ToList(), n = n, kind = kind }); }
            f = o; return true;
        }
        public RockSolid Copy() { var s = (RockSolid)MemberwiseClone(); s.f = f.Select(a => new Face { p = new List<Vector3>(a.p), n = a.n, kind = a.kind }).ToList(); return s; }
        public Vector3 Size { get { Finish(); return box.size; } }
        public void Finish() { box = new Bounds(f[0].p[0], Vector3.zero); mid = Vector3.zero; int c = 0; foreach (var a in f) foreach (var p in a.p) { box.Encapsulate(p); mid += p; c++; } mid /= c; }
        public bool Inside(Vector3 q, float m) { if (!box.Contains(q)) return false; foreach (var a in f) if (Vector3.Dot(a.n, q - a.p[0]) > -m) return false; return true; }
        /// <summary>局所の座標（x＝縁に沿う、y＝上、z＝外）を、世界の向きへ移す。</summary>
        public void Move(Vector3 at, Vector3 t, Vector3 o) { Vector3 V(Vector3 v) => t * v.x + Vector3.up * v.y + o * v.z; foreach (var a in f) { for (int i = 0; i < a.p.Count; i++) a.p[i] = at + V(a.p[i]); a.n = V(a.n).normalized; } outN = o; Finish(); }

        /// <summary>角を欠けさせる：表の面と割れ目の面の間の稜線（上の稜線ほど大きく）と、上下の角。size：かたまりの小さい方の幅。</summary>
        public void Weather(System.Random rng, float worn)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector3 Jig(float k) => new Vector3(R(-k, k), R(-k, k), R(-k, k)); var sz = Size; float lim = Mathf.Min(sz.x, sz.y) * 0.24f; var cuts = new List<(Vector3 n, float d)>(); var src = f.ToList();
            var done = new HashSet<Face>(); foreach (var (a, i) in src.Where(q => q.kind == Kind.Front).SelectMany(q => Enumerable.Range(0, q.p.Count).Select(k => (q, k))).OrderByDescending(q => (q.q.p[q.k] - q.q.p[(q.k + 1) % q.q.p.Count]).sqrMagnitude))
            {
                Vector3 u = a.p[i], v = a.p[(i + 1) % a.p.Count]; if ((u - v).magnitude < 3f) continue; var b = src.FirstOrDefault(q => q != a && q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f) && q.p.Any(k => (k - v).sqrMagnitude < 1e-2f)); if (b == null || !done.Add(b) && R(0, 1) > 0.25f || b.n.y < -0.45f && R(0, 1) > 0.35f) continue;
                float c = Mathf.Min(lim, (b.n.y > 0.45f ? R(3.5f, 9f) : b.n.y < -0.45f ? R(1.5f, 4f) : R(2.2f, 6f)) * worn); var m = (a.n * R(0.7f, 1.35f) + b.n * R(0.7f, 1.35f) + Jig(0.16f)).normalized; cuts.Add((m, Vector3.Dot(m, (u + v) * 0.5f) - c * 0.7f));
            }
            foreach (var a in src.Where(q => q.kind == Kind.Front)) foreach (var u in a.p)
            {
                var at = src.Where(q => q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f)).ToList(); if (at.Count < 2) continue; bool up = at.Any(q => q.n.y > 0.45f); if (R(0, 1) > (up ? 0.45f : 0.12f)) continue;
                var m = a.n; foreach (var q in at) m += q.n * R(0.7f, 1.3f); m = m.normalized; cuts.Add((m, Vector3.Dot(m, u) - Mathf.Min(lim * 1.5f, (up ? R(5f, 11f) : R(3f, 7f)) * worn)));
            }
            foreach (var (n, d) in cuts) { var keep = Copy(); if (!Clip(n, d, Kind.Chip) || f.Count < 5) f = keep.f; }
        }

        /// <summary>
        /// 角を、半径 r（ドット）の丸みに沿って落とす（試し5b：風と波の侵食）。丸みに接する平らな面を、r が大きいときは2枚（2回に分けて落とす）、小さいときは1枚入れる。
        /// 面は、いつも丸みに接するので、r より深くは削れない。下を向いた角は、見下ろすカメラから見えにくいので、一部だけ。skip：横の角を、落とさずに残す割合（角ばったままの所）。
        /// </summary>
        public void Round(System.Random rng, float r, float two = 4.5f, float skip = 0f)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector3 Jig(float k) => new Vector3(R(-k, k), R(-k, k), R(-k, k)); var sz = Size; r = Mathf.Min(r, Mathf.Min(sz.x, sz.y) * 0.42f); var cuts = new List<(Vector3 n, float d)>(); var src = f.ToList(); var done = new HashSet<Face>();
            Face Next(Face a, Vector3 u, Vector3 v) => src.FirstOrDefault(q => q != a && q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f) && q.p.Any(k => (k - v).sqrMagnitude < 1e-2f));
            foreach (var (a, i) in src.Where(q => q.kind == Kind.Front).SelectMany(q => Enumerable.Range(0, q.p.Count).Select(k => (q, k))).OrderByDescending(q => (q.q.p[q.k] - q.q.p[(q.k + 1) % q.q.p.Count]).sqrMagnitude))
            {
                Vector3 u = a.p[i], v = a.p[(i + 1) % a.p.Count]; if ((u - v).magnitude < 3f) continue; var b = Next(a, u, v); if (b == null || !done.Add(b) && (r < two || (u - v).magnitude < 9f)) continue; bool low = b.n.y < -0.45f; if (skip > 0f && b.n.y < 0.45f && R(0, 1) < skip) continue; if (low && R(0, 1) > 0.05f) continue;
                float c = Vector3.Dot(a.n, b.n), q = r * (b.n.y > 0.45f ? R(1.05f, 1.35f) : low ? 0.7f : R(0.8f, 1.15f)); if (c > 0.8f) continue; var mid = (u + v) * 0.5f - (a.n + b.n) * (q / (1f + c));
                foreach (float k in r >= two && !low ? new[] { R(0.27f, 0.37f), R(0.63f, 0.73f) } : new[] { R(0.38f, 0.62f) }) { var m = (Vector3.Slerp(a.n, b.n, k) + Jig(0.07f)).normalized; cuts.Add((m, Vector3.Dot(m, mid) + q)); }
            }
            foreach (var a in src.Where(q => q.kind == Kind.Front)) foreach (var u in a.p)
            {
                var at = src.Where(q => q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f)).ToList(); if (at.Count < 2) continue; bool up = at.Any(q => q.n.y > 0.45f); if (R(0, 1) > (up ? r >= two ? 0.9f : 0.3f : r >= two ? 0.2f : 0.04f)) continue;
                var s = a.n; foreach (var q in at) s += q.n; var m = (s + Jig(0.2f)).normalized; float e = r * R(1f, 1.3f); cuts.Add((m, Vector3.Dot(m, u - s * e) + e));
            }
            foreach (var (n, d) in cuts) { var keep = Copy(); if (!Clip(n, d, Kind.Chip) || f.Count < 5) f = keep.f; }
        }

        /// <summary>角を、角ごとに決めた半径（radius。稜線の両端、表の面の向き、割れ目の面の向き → ドット）の丸みに沿って落とす（試し5c）。外へ出ている角の落とし方は Round と同じ。</summary>
        public void Wear(System.Random rng, Func<Vector3, Vector3, Vector3, Vector3, float> radius)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector3 Jig(float k) => new Vector3(R(-k, k), R(-k, k), R(-k, k)); var cuts = new List<(Vector3 n, float d)>(); var src = f.ToList(); var done = new Dictionary<Face, float>(); const float Two = 4.5f;
            foreach (var (a, i) in src.Where(q => q.kind == Kind.Front).SelectMany(q => Enumerable.Range(0, q.p.Count).Select(k => (q, k))).OrderByDescending(q => (q.q.p[q.k] - q.q.p[(q.k + 1) % q.q.p.Count]).sqrMagnitude))
            {
                Vector3 u = a.p[i], v = a.p[(i + 1) % a.p.Count]; float len = (u - v).magnitude; if (len < 3f) continue; var b = src.FirstOrDefault(q => q != a && q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f) && q.p.Any(k => (k - v).sqrMagnitude < 1e-2f)); if (b == null) continue;
                float c = Vector3.Dot(a.n, b.n), r = radius(u, v, a.n, b.n); done[b] = done.TryGetValue(b, out float was) ? Mathf.Min(was, r) : r; bool low = b.n.y < -0.45f; if (c > 0.8f || was > 0f && len < 9f) continue; if (r < 3f) { if (len < 6f || was > 0f) continue; /* 接する角：浅く広い面。継ぎ目の深さは 1〜2ドットのまま、岩の面だけが、ふくらんで見える */ var w = Vector3.Slerp(a.n, b.n, R(0.15f, 0.26f)).normalized; cuts.Add((w, Vector3.Dot(w, (u + v) * 0.5f - a.n * R(0.7f, 1.5f)))); continue; } if (low && r < Two) continue;
                float q = r * (b.n.y > 0.45f ? R(1.0f, 1.2f) : low ? 0.7f : R(0.85f, 1.1f)); var mid = (u + v) * 0.5f - (a.n + b.n) * (q / (1f + c)); foreach (float k in r >= Two && !low ? new[] { R(0.27f, 0.37f), R(0.63f, 0.73f) } : new[] { R(0.38f, 0.62f) }) { var m = (Vector3.Slerp(a.n, b.n, k) + Jig(0.05f)).normalized; cuts.Add((m, Vector3.Dot(m, mid) + q)); }
            }
            // 角の先：集まる角が、どれも外へ出ているときだけ
            foreach (var a in src.Where(q => q.kind == Kind.Front)) foreach (var u in a.p)
            {
                var at = src.Where(q => q.kind == Kind.Cut && q.p.Any(k => (k - u).sqrMagnitude < 1e-2f)).ToList(); if (at.Count < 2) continue; float r = at.Min(q => done.TryGetValue(q, out float z) ? z : 0f); if (r < 3f || R(0, 1) > (at.Any(q => q.n.y > 0.45f) ? 0.9f : 0.3f)) continue;
                var s = a.n; foreach (var q in at) s += q.n; var m = (s + Jig(0.2f)).normalized; float e = r * R(1f, 1.3f); cuts.Add((m, Vector3.Dot(m, u - s * e) + e));
            }
            foreach (var (n, d) in cuts) { var keep = Copy(); if (!Clip(n, d, Kind.Chip) || f.Count < 5) f = keep.f; } Finish();
        }
    }

    /// <summary>
    /// かたまりの集まりを、1つの形と、1枚の絵にする。見えない面（ほかのかたまりの中に入っている面）は、捨てる。
    /// 絵は、かたまり1個ずつ、その面の大きさのドット数で塗る：模様と色は Codex の原案（12個の岩）から読み取り、面の境・上の縁・下の割れ目に置く色だけを、形から決める。
    /// </summary>
    public sealed class RockSkin
    {
        const float D = CapePlan.D; const int AW = 1024, SideW = 72, SideH = 56, TopW = 64, TopH = 64, Pad = 2;
        readonly System.Random rng; readonly Color32[][] pic = new Color32[12][]; readonly int[][] order = new int[12][]; readonly Color32[][] pal = new Color32[12][]; const int PW = 42, PH = 54;
        /// <summary>原案の12個の、色の仲間：0 茶、1 紫、2 黄土、3 赤茶。</summary>
        static readonly int[] Family = { 0, 1, 2, 3, 3, 2, 0, 1, 2, 1, 3, 0 };
        public int kept, dropped, under, charts, sameNext, samePic, height; public readonly List<(Vector3 p, Vector3 n, float depth, float area)> ledges = new List<(Vector3, Vector3, float, float)>();
        /// <summary>草の絵にした面（垂れる草を付ける所）と、見える岩の大きさ（横、縦。ドット）。</summary>
        public readonly List<(Vector3 a, Vector3 c, Vector3 e, bool rim, int id)> green = new List<(Vector3, Vector3, Vector3, bool, int)>(); int greenId; /// <summary>低い張り出しの上の、草を置ける所。</summary>
        public readonly List<Vector3> shelf = new List<Vector3>(); float high; public readonly List<Vector2> size = new List<Vector2>();
        /// <summary>試し5b で足した物（既定の値は、試し5 と同じ絵になる）：濡れた所か（世界の座標、ドット。0〜1）、割れ目の線の濃さ、割れ目の横の面の明るさ。</summary>
        public Func<Vector3, float> wet; public float crack = 0.74f, side = 0.70f; /// <summary>見える所がこれより小さい岩（ドット）は、はぶいて、となりの岩の横の面を見せる（0＝しない）。</summary>
        public float sliver; public int merged; /// <summary>この高さ（ドット）より上では、真下を向いた面も作る（3人称視点のカメラより上の岩は、下の面が見える）。</summary>
        public float underFrom = 1e9f; /// <summary>試し5c：割れ目の線を引かない版（測るため）。</summary>
        public bool noLine;
        /// <summary>試し5c：ぴったり付いた岩の絵。割れ目の線は、見る人の右と下の側だけに1ドット（となりと合わせて2ドットにならないように）、いちばん暗い色より明るい色で引く。となりの岩が 3ドットより深く下がっている角には、引かない。細い破片は、はぶかずに、となりの岩と同じ絵で塗る。line：線の色（原案の色を暗い順に並べた、下からの割合）。</summary>
        public bool tight; public float line = 0.2f, vary = 0.1f;
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public RockSkin(int seed, float even)
        {
            rng = new System.Random(seed); var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(PixelAssetUtil.TextureFolder + "/Cape1/cape_rock.png")); var px = t.GetPixels32(); int w = t.width, h = t.height; UnityEngine.Object.DestroyImmediate(t);
            // 今の崖の絵の中の、いちばん大きい12個（48×60）の、まわりの割れ目を除いた所
            for (int k = 0; k < 12; k++) { int s = k * 15 + 14, x0 = s % 20 * 50 + 1 + 3, y0 = s / 20 * 66 + 1 + 3; pic[k] = new Color32[PW * PH]; for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++) pic[k][y * PW + x] = px[(h - 1 - (y0 + y)) * w + x0 + x]; }
            // 岩ごとの色の差を、少し縮める（となりどうしで、色がばらばらに見えないように）
            Vector3 V(Color32 c) => new Vector3(c.r, c.g, c.b); Color32 C(Vector3 v) => new Color32((byte)Mathf.Clamp(Mathf.Round(v.x), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.y), 0, 255), (byte)Mathf.Clamp(Mathf.Round(v.z), 0, 255), 255);
            var mean = pic.Select(p => p.Aggregate(Vector3.zero, (a, c) => a + V(c)) / p.Length).ToArray(); var all = mean.Aggregate(Vector3.zero, (a, c) => a + c) / 12f;
            for (int k = 0; k < 12; k++) { var add = (all - mean[k]) * even; for (int i = 0; i < pic[k].Length; i++) pic[k][i] = C(V(pic[k][i]) + add); pal[k] = pic[k].Distinct().OrderBy(c => Lum(c)).ToArray(); order[k] = pic[k].Select(c => Array.IndexOf(pal[k], c)).ToArray(); }
        }
        static float Lum(Color32 c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
        static Color32 Mul(Color32 c, float k) => new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
        static int Fold(int i, int n) { i = ((i % (2 * n)) + 2 * n) % (2 * n); return i < n ? i : 2 * n - 1 - i; }
        /// <summary>原案 k の模様の1ドットを、明るさの段を step だけずらして読む。</summary>
        Color32 Read(int k, int x, int y, int step, float wet = 0f) { int i = order[k][Fold(y, PH) * PW + Fold(x, PW)] + step; if (wet > 0f) { i = Mathf.RoundToInt(Mathf.Clamp(i, 0, pal[k].Length - 1) * Mathf.Lerp(1f, 0.27f, wet)); if (wet > 0.9f) k = 7; } /* 濡れた所：模様はそのままで、紫の原案の、暗い方の色だけを使う */ return pal[k][Mathf.Clamp(i, 0, pal[k].Length - 1)]; }

        sealed class Chart { public int solid, x, y, w, h; public Vector3 u, v; public float u0, v0; public List<int> face = new List<int>(); /// <summary>まわりの辺（絵の座標）と、そこに割れ目の線を引くか。</summary>
            public List<(Vector2 a, Vector2 b, bool seam)> rim = new List<(Vector2, Vector2, bool)>(); }

        /// <summary>covered：土台の中に入っている点か。b の材質の番号 0＝岩、1＝草、2＝垂れる草。png：絵を書く所。</summary>
        public void Build(List<RockSolid> rocks, PixelMeshBuilder b, Func<Vector3, bool> covered, string png)
        {
            if (tight) { foreach (var q in Slivers(rocks, covered)) q.join = true; merged = rocks.Count(q => q.join); } else for (int pass = 0; pass < 6 && sliver > 0f; pass++) { var bad = Slivers(rocks, covered); if (bad.Count == 0) break; merged += bad.Count; rocks.RemoveAll(bad.Contains); }
            var near = rocks.Select((r, i) => Enumerable.Range(0, rocks.Count).Where(j => j != i && rocks[j].box.Intersects(new Bounds(r.box.center, r.box.size + Vector3.one * 3f))).ToArray()).ToArray();
            bool Hid(int i, Vector3 q) { if (covered(q)) return true; foreach (int j in near[i]) if (rocks[j].Inside(q, 0.05f)) return true; return false; }
            high = rocks.Max(r => r.f.Where(q => q.kind == RockSolid.Kind.Top).Select(q => q.Mid.y).DefaultIfEmpty(-99f).Max()); var see = new List<int>[rocks.Count]; for (int i = 0; i < rocks.Count; i++)
            {
                see[i] = new List<int>(); for (int k = 0; k < rocks[i].f.Count; k++)
                {
                    var f = rocks[i].f[k]; if (f.kind != RockSolid.Kind.Front && f.kind != RockSolid.Kind.Chip && f.n.y < -0.85f && f.Mid.y < underFrom) { under++; continue; } /* 真下を向いた面は、見下ろすカメラからは見えないので、作らない */ var m = f.Mid; bool hid = Hid(i, m + f.n * 0.6f); for (int e = 0; e < f.p.Count && hid; e++) { Vector3 p = f.p[e], q = f.p[(e + 1) % f.p.Count]; for (int g = 0; g < 4 && hid; g++) hid = Hid(i, Vector3.MoveTowards(Vector3.Lerp(p, q, g * 0.25f), m, 0.45f) + f.n * 0.5f); /* 試し5b：面の途中も調べる（はぶいた破片のうしろの、大きい面を、捨てないように） */ for (int g = 0; g < 2 && hid && sliver > 0f; g++) for (int j = 1; j < 3 && hid; j++) hid = Hid(i, Vector3.Lerp(m, Vector3.Lerp(p, q, g * 0.5f), j / 3f) + f.n * 0.5f); }
                    if (hid) dropped++; else { see[i].Add(k); kept++; }
                }
            }
            var deep = new HashSet<int>(Enumerable.Range(0, rocks.Count).Where(i => rocks[i].deep));
            // 奥の壁の岩：両わきに張り出しがある所だけ、暗い岩にする
            foreach (var r in rocks.Where(q => q.deep)) { var al = Vector3.Cross(Vector3.up, r.outN); bool Near(float sg) { for (float d = 12f; d < 62f; d += 10f) if (rocks.Any(q => q != r && q.Inside(r.mid + r.outN * 22f + al * (sg * d), 0f))) return true; return false; } r.front = (Near(-1) ? 0f : 0.5f) + (Near(1) ? 0f : 0.5f); }
            if (tight) for (int i = 0; i < rocks.Count; i++) if (rocks[i].join) { int h = near[i].Where(j => !rocks[j].join && !rocks[j].foot && see[j].Count > 0).OrderBy(j => (rocks[j].mid - rocks[i].mid).magnitude - rocks[j].box.size.magnitude * 0.3f + (rocks[j].group == rocks[i].group ? 0f : 40f)).DefaultIfEmpty(-1).First(); if (h < 0) rocks[i].join = false; else rocks[i].host = rocks[h]; }
            for (int i = 0; i < rocks.Count; i++) { var r = rocks[i]; if (r.join && tight) continue; var al = Vector3.Cross(Vector3.up, r.outN); var p = see[i].Where(k => r.f[k].kind == RockSolid.Kind.Front || r.f[k].kind == RockSolid.Kind.Chip).SelectMany(k => r.f[k].p).ToList(); if (p.Count > 0) size.Add(new Vector2(p.Max(q => Vector3.Dot(q, al)) - p.Min(q => Vector3.Dot(q, al)), p.Max(q => q.y) - Mathf.Max(0f, p.Min(q => q.y)))); }
            // 絵の割り当て：となりの岩と、同じ原案にしない
            var links = near.Select((q, i) => q.Where(j => see[j].Count > 0 && see[i].Count > 0 && rocks[j].box.Intersects(new Bounds(rocks[i].box.center, rocks[i].box.size - Vector3.one * 1f))).ToArray()).ToArray(); var todo = Enumerable.Range(0, rocks.Count).Where(i => see[i].Count > 0 && !(tight && rocks[i].join)).ToList();
            while (todo.Count > 0)
            {
                int i = todo.OrderByDescending(q => links[q].Where(j => rocks[j].pic >= 0).Select(j => rocks[j].pic).Distinct().Count() * 100 + links[q].Length).First(); todo.Remove(i); var r = rocks[i]; var by = links[i].Where(j => rocks[j].pic >= 0).Select(j => rocks[j]).ToList();
                float n = Mathf.PerlinNoise(r.mid.x / 95f + 7.3f + r.group * 0.37f, r.mid.y / 120f + r.mid.z / 95f + 3.1f) + R(-0.16f, 0.16f); n += (r.front - 0.62f) * 0.42f; int fam = n < 0.31f ? 1 : n < 0.47f ? 0 : n < 0.64f ? 3 : 2;
                r.pic = Enumerable.Range(0, 12).OrderBy(k => by.Count(q => q.pic == k) * 10f + (Family[k] == fam ? 0f : 1f) + R(0, 0.5f)).First(); var same = by.Where(q => q.pic == r.pic).ToList(); int best = -1; for (int k = 0; k < 24; k++) { int x = rng.Next(PW), y = rng.Next(PH), mir = rng.Next(2) * 2 - 1, gap = same.Count == 0 ? 99 : same.Min(q => q.flip != mir ? 60 : Mathf.Max(Mathf.Abs(q.ox - x), Mathf.Abs(q.oy - y))); if (gap > best) { best = gap; r.ox = x; r.oy = y; r.flip = mir; } }
                if (same.Count > 0) { samePic++; if (best < 14) sameNext++; }
            }
            if (tight) foreach (var r in rocks) if (!r.join) r.tone = R(1f - vary, 1f + vary); if (tight) foreach (var r in rocks) if (r.join) { r.tone = r.host.tone; r.pic = r.host.pic; r.ox = r.host.ox; r.oy = r.host.oy; r.flip = r.host.flip; r.front = r.host.front; }
            // 面を、向きの近い物どうしの組（1枚の絵）にする
            var chart = new List<Chart>(); var where = new Dictionary<(int, int), Chart>();
            for (int i = 0; i < rocks.Count; i++)
            {
                var left = see[i].Where(k => rocks[i].f[k].kind == RockSolid.Kind.Front || rocks[i].f[k].kind == RockSolid.Kind.Chip).OrderByDescending(k => (rocks[i].f[k].kind == RockSolid.Kind.Front ? 1000f : 0f) + rocks[i].f[k].Area).ToList(); int guard = 0;
                while (left.Count > 0 && guard++ < 5)
                {
                    var N = Vector3.zero; foreach (int k in left) { var f = rocks[i].f[k]; if (Vector3.Dot(f.n, rocks[i].f[left[0]].n) > 0.6f) N += f.n * f.Area; } N = N.normalized; var take = left.Where(k => k == left[0] || Vector3.Dot(rocks[i].f[k].n, N) > (guard == 1 ? 0.5f : 0.4f)).ToList();
                    var c = new Chart { solid = i, face = take }; c.u = Vector3.Cross(Vector3.up, N); if (c.u.sqrMagnitude < 0.05f) c.u = Vector3.Cross(Vector3.up, rocks[i].outN); c.u = c.u.normalized; c.v = Vector3.Cross(N, c.u).normalized; if (c.v.y < 0 && Mathf.Abs(N.y) < 0.95f) { c.v = -c.v; }
                    float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f; foreach (int k in take) foreach (var p in rocks[i].f[k].p) { float a = Vector3.Dot(p, c.u), d = Vector3.Dot(p, c.v); a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, d); b1 = Mathf.Max(b1, d); }
                    c.u0 = Mathf.Floor(a0); c.v0 = Mathf.Floor(b0); c.w = Mathf.CeilToInt(a1 - c.u0) + 1; c.h = Mathf.CeilToInt(b1 - c.v0) + 1; chart.Add(c); foreach (int k in take) { where[(i, k)] = c; left.Remove(k); }
                }
            }
            charts = chart.Count; Tally = "大きい順 " + string.Join("、", Enumerable.Range(0, rocks.Count).Where(i => see[i].Count > 0).OrderByDescending(i => rocks[i].box.size.magnitude).Take(4).Select(i => $"{rocks[i].box.size:F0} {(rocks[i].deep ? "奥" : rocks[i].foot ? "海" : "前")}")) + "\n" + string.Join("、", Enumerable.Range(0, rocks.Count).SelectMany(i => see[i].Select(k => (key: (rocks[i].outN == Vector3.zero ? "" : deep.Contains(i) ? "奥" : "前") + rocks[i].f[k].kind + (rocks[i].f[k].kind == RockSolid.Kind.Cut ? rocks[i].f[k].n.y > 0.5f ? "上" : rocks[i].f[k].n.y < -0.5f ? "下" : "横" : ""), n: rocks[i].f[k].p.Count - 2))).GroupBy(q => q.key).OrderByDescending(g => g.Sum(q => q.n)).Select(g => $"{g.Key} {g.Sum(q => q.n)}（{g.Count()}面）"));
            // 1枚の絵の中に、棚のように詰める。はじめの2段は、割れ目の横の面と、上の面の絵
            int X = 0, Y = (SideH + 2 * Pad) + (TopH + 2 * Pad), row = 0; foreach (var c in chart.OrderByDescending(q => q.h).ThenByDescending(q => q.w)) { int w = c.w + 2 * Pad, h = c.h + 2 * Pad; if (X + w > AW) { X = 0; Y += row; row = 0; } c.x = X + Pad; c.y = Y + Pad; X += w; row = Mathf.Max(row, h); } height = (Y + row + 3) / 4 * 4; var img = new Color32[AW * height];
            for (int k = 0; k < 12; k++) for (int y = -Pad; y < SideH + Pad; y++) for (int x = -Pad; x < SideW + Pad; x++) { int px = k * (SideW + 2 * Pad) + Pad + x; if (px < AW) img[(y + Pad) * AW + px] = Mul(Read(k, 40 - x, y + 2, -1), side); }
            for (int k = 0; k < 12; k++) for (int y = -Pad; y < TopH + Pad; y++) for (int x = -Pad; x < TopW + Pad; x++) { int px = k * (TopW + 2 * Pad) + Pad + x; img[(SideH + 2 * Pad + y + Pad) * AW + px] = Read(k, x + 5, y, 1); }
            if (tight) foreach (var c in chart) foreach (int k in c.face)
            {
                // 絵のまわりの辺：外がわの、3ドット下までに、となりの岩があれば、割れ目。同じ岩の、別の絵とのつなぎ目には、線を引かない
                var f = rocks[c.solid].f[k]; for (int e = 0; e < f.p.Count; e++) { Vector3 u = f.p[e], v = f.p[(e + 1) % f.p.Count]; if (c.face.Any(q => q != k && Shares(rocks[c.solid].f[q], u, v))) continue; var m = (u + v) * 0.5f; var o = Vector3.Cross(f.n, v - u).normalized; if (Vector3.Dot(o, m - f.Mid) < 0f) o = -o; bool other = see[c.solid].Any(q => q != k && !c.face.Contains(q) && where.ContainsKey((c.solid, q)) && Shares(rocks[c.solid].f[q], u, v)), seam = !other && (Hid(c.solid, m + o * 1.2f - f.n * 3f) || Hid(c.solid, m + o * 1.2f - f.n * 1f)); Vector2 T(Vector3 p) => new Vector2(Vector3.Dot(p, c.u) - c.u0, c.h - (Vector3.Dot(p, c.v) - c.v0)); c.rim.Add((T(u), T(v), seam && !rocks[c.solid].join)); }
            }
            foreach (var c in chart) Paint(rocks[c.solid], c, img);
            // 形
            Vector2 Uv(float x, float y) => new Vector2(x / AW, 1f - y / height);
            for (int i = 0; i < rocks.Count; i++) foreach (int k in see[i])
            {
                var r = rocks[i]; var f = r.f[k]; Vector2[] uv; int sub = 0; if (f.kind == RockSolid.Kind.Top) { sub = 1; Hang(i, r, f, true, Hid); if (f.Mid.y < high - 18f && f.n.y > 0.98f) for (float a = -60f; a < 60f; a += 11f) for (float z = -60f; z < 60f; z += 11f) { var q = f.Mid + new Vector3(a + R(-4f, 4f), 0, z + R(-4f, 4f)); if (In(f, q) && !Hid(i, q + Vector3.up * 2f) && !Hid(i, q + Vector3.up * 14f)) shelf.Add(q); } uv = f.p.Select(p => new Vector2(p.x, p.z) * D).ToArray(); }
                else if (where.TryGetValue((i, k), out var c)) uv = f.p.Select(p => Uv(c.x + Vector3.Dot(p, c.u) - c.u0, c.y + c.h - (Vector3.Dot(p, c.v) - c.v0))).ToArray();
                else if (f.n.y > 0.5f)
                {
                    // 段の上の面：広く出ている所は、棚（草を置く所）になる
                    var (area, at, dep) = Shown(i, f, r.outN, Hid); if (area > 0f) ledges.Add((at, r.outN, dep, area)); if (area > 300f && dep > 12f && !r.foot && !r.deep && R(0, 1) < 0.6f) { sub = 1; Hang(i, r, f, false, Hid); } Vector3 tx = Vector3.Cross(r.outN, Vector3.up).normalized; float x0 = f.p.Min(p => Vector3.Dot(p, tx)), z1 = f.p.Max(p => Vector3.Dot(p, r.outN)); int q = r.pic; uv = f.p.Select(p => Uv(q * (TopW + 2 * Pad) + Pad + Mathf.Min(TopW, Vector3.Dot(p, tx) - x0), SideH + 3 * Pad + Mathf.Min(TopH, z1 - Vector3.Dot(p, r.outN)))).ToArray(); if (sub == 1) uv = f.p.Select(p => new Vector2(p.x, p.z) * D).ToArray();
                }
                else { var ax = Mathf.Abs(f.n.y) > 0.6f ? Vector3.Cross(r.outN, Vector3.up).normalized : r.outN; float o1 = f.p.Max(p => Vector3.Dot(p, r.outN)), y1 = f.p.Max(p => p.y); int q = r.pic; bool dn = f.n.y < -0.6f; float x0 = f.p.Min(p => Vector3.Dot(p, ax)); uv = f.p.Select(p => Uv(q * (SideW + 2 * Pad) + Pad + Mathf.Min(SideW, dn ? Vector3.Dot(p, ax) - x0 : o1 - Vector3.Dot(p, r.outN)), Pad + Mathf.Min(SideH, dn ? o1 - Vector3.Dot(p, r.outN) : y1 - p.y))).ToArray(); }
                float soft = sub == 1 ? 0f : f.kind == RockSolid.Kind.Chip ? r.soft : f.kind == RockSolid.Kind.Front ? r.soft * (r.foot ? 0.8f : 0.4f) : 0f; var vn = soft > 0f ? f.p.Select(p => Blend(r, f, p, soft)).ToArray() : null;
                for (int e = 1; e + 1 < f.p.Count; e++) if (vn == null) b.AddTriangle(sub, f.p[0] * D, f.p[e] * D, f.p[e + 1] * D, uv[0], uv[e], uv[e + 1], f.n); else b.AddTriangle(sub, f.p[0] * D, f.p[e] * D, f.p[e + 1] * D, uv[0], uv[e], uv[e + 1], vn[0], vn[e], vn[e + 1], f.n);
            }
            var t = new Texture2D(AW, height, TextureFormat.RGBA32, false); var fl = new Color32[img.Length]; for (int y = 0; y < height; y++) Array.Copy(img, y * AW, fl, (height - 1 - y) * AW, AW); t.SetPixels32(fl); File.WriteAllBytes(png, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        static bool Shares(RockSolid.Face f, Vector3 u, Vector3 v) => f.p.Any(p => (p - u).sqrMagnitude < 1e-2f) && f.p.Any(p => (p - v).sqrMagnitude < 1e-2f);

        /// <summary>見える所が、細い破片になっている岩（海に落ちた岩は、のぞく）。大きさは、数えるときと同じ：見える前の面・欠けの、幅×高さの平方根。</summary>
        HashSet<RockSolid> Slivers(List<RockSolid> rocks, Func<Vector3, bool> covered)
        {
            var bad = new HashSet<RockSolid>(); foreach (var r in rocks)
            {
                if (r.foot) continue; var near = rocks.Where(q => q != r && q.box.Intersects(new Bounds(r.box.center, r.box.size + Vector3.one * 3f))).ToArray(); bool Hid(Vector3 q) => covered(q) || near.Any(j => j.Inside(q, 0.05f)); var al = Vector3.Cross(Vector3.up, r.outN); float a0 = 1e9f, a1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
                foreach (var f in r.f) { if (f.kind != RockSolid.Kind.Front && f.kind != RockSolid.Kind.Chip) continue; var m = f.Mid; bool hid = Hid(m + f.n * 0.6f); for (int e = 0; e < f.p.Count && hid; e++) for (int g = 0; g < 4 && hid; g++) hid = Hid(Vector3.MoveTowards(Vector3.Lerp(f.p[e], f.p[(e + 1) % f.p.Count], g * 0.25f), m, 0.45f) + f.n * 0.5f); for (int e = 0; e < f.p.Count && hid; e++) for (int g = 0; g < 2 && hid; g++) for (int j = 1; j < 3 && hid; j++) hid = Hid(Vector3.Lerp(m, Vector3.Lerp(f.p[e], f.p[(e + 1) % f.p.Count], g * 0.5f), j / 3f) + f.n * 0.5f); if (hid) continue; foreach (var p in f.p) { float a = Vector3.Dot(p, al); a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); } }
                if (a1 > a0 && Mathf.Sqrt((a1 - a0) * Mathf.Max(0f, y1 - Mathf.Max(0f, y0))) < sliver) bad.Add(r);
            }
            return bad;
        }
        /// <summary>角の、なめらかな向き：同じ岩の、その角に集まる面の向きの平均へ、k だけ寄せる。</summary>
        static Vector3 Blend(RockSolid r, RockSolid.Face f, Vector3 p, float k) { var s = Vector3.zero; foreach (var a in r.f) foreach (var q in a.p) if ((q - p).sqrMagnitude < 1e-2f) { s += a.n; break; } return Vector3.Slerp(f.n, s.normalized, k); }

        /// <summary>三角形の内わけ（奥・前 × 面の種類）。</summary>
        public string Tally = "";

        /// <summary>草の面の、外側の辺（ほかの岩に隠れていない所だけ）。</summary>
        void Hang(int i, RockSolid r, RockSolid.Face f, bool rim, Func<int, Vector3, bool> hid)
        {
            greenId++; for (int k = 0; k < f.p.Count; k++) { Vector3 a = f.p[k], c = f.p[(k + 1) % f.p.Count], e = Vector3.Cross(f.n, c - a).normalized; if (Vector3.Dot(e, a - f.Mid) < 0) e = -e; e.y = 0; e.Normalize(); if ((c - a).magnitude < 2.5f || Vector3.Dot(e, r.outN) < 0.1f) continue; if (r.f.Any(t => t != f && t.kind == RockSolid.Kind.Top && t.p.Any(z => (z - a).sqrMagnitude < 1e-2f) && t.p.Any(z => (z - c).sqrMagnitude < 1e-2f))) continue; int open = 0; for (int q = 1; q < 4; q++) if (!hid(i, Vector3.Lerp(a, c, q / 4f) + e * 2f + Vector3.down * 5f)) open++; if (open >= 2) green.Add((a, c, e, rim, greenId)); }
        }

        /// <summary>岩のうしろの、まっすぐな壁（割れ目の横の面と同じ、暗い絵）。岩と岩の間から見えても、穴にならない。</summary>
        public void Backing(PixelMeshBuilder b, Vector3 a, Vector3 c, float y0, float y1, Vector3 o)
        {
            Vector2 Uv(float x, float y) => new Vector2(x / AW, 1f - y / height); float len = (c - a).magnitude; int nx = Mathf.CeilToInt(len / SideW), ny = Mathf.CeilToInt((y1 - y0) / SideH);
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { Vector3 p = Vector3.Lerp(a, c, i / (float)nx), q = Vector3.Lerp(a, c, (i + 1f) / nx), lo = Vector3.up * Mathf.Lerp(y0, y1, j / (float)ny), hi = Vector3.up * Mathf.Lerp(y0, y1, (j + 1f) / ny); float x = rng.Next(12) * (SideW + 2 * Pad) + Pad, w = len / nx, h = (y1 - y0) / ny; b.AddQuadFacing(0, (p + lo) * D, (p + hi) * D, (q + hi) * D, (q + lo) * D, Uv(x, Pad + h), Uv(x, Pad), Uv(x + w, Pad), Uv(x + w, Pad + h), o); }
        }

        /// <summary>上の面の、ほかの岩に隠れていない所の広さ（ドットの2乗）、真ん中、奥行き。</summary>
        (float area, Vector3 at, float depth) Shown(int i, RockSolid.Face f, Vector3 o, Func<int, Vector3, bool> hid)
        {
            Vector3 t = Vector3.Cross(o, Vector3.up).normalized; float a0 = f.p.Min(p => Vector3.Dot(p, t)), a1 = f.p.Max(p => Vector3.Dot(p, t)), z0 = f.p.Min(p => Vector3.Dot(p, o)), z1 = f.p.Max(p => Vector3.Dot(p, o)); int n = 0; Vector3 s = Vector3.zero; float lo = 1e9f, hi = -1e9f; const float S = 2f;
            for (float a = a0 + 1; a < a1; a += S) for (float z = z0 + 1; z < z1; z += S) { var q = t * a + o * z; float y = f.p[0].y - (f.n.x * (q.x - f.p[0].x) + f.n.z * (q.z - f.p[0].z)) / f.n.y; q.y = y; if (!In(f, q) || hid(i, q + f.n * 1.2f)) continue; n++; s += q; lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z); }
            return n == 0 ? (0, s, 0) : (n * S * S, s / n, hi - lo);
        }
        static bool In(RockSolid.Face f, Vector3 q) { float s = 0; for (int i = 0; i < f.p.Count; i++) { float c = Vector3.Dot(Vector3.Cross(f.p[(i + 1) % f.p.Count] - f.p[i], q - f.p[i]), f.n); if (Mathf.Abs(c) < 1e-4f) continue; if (s == 0) s = c; else if (s * c < 0) return false; } return true; }

        /// <summary>かたまり1個の絵：模様は原案のまま。欠けた面は、上向きなら1〜2段明るく、下向きなら暗く。上の縁に明るい線、下と横の割れ目に暗い線（ところどころ切る）。</summary>
        void Paint(RockSolid r, Chart c, Color32[] img)
        {
            int w = c.w, h = c.h, k = r.pic, ox = r.ox % Mathf.Max(1, PW - w + 1), oy = r.oy % Mathf.Max(1, PH - h + 1), flip = r.flip; /* 絵の端で折り返さないように、原案の中におさまる所から切り出す */ var id = new int[w * h]; var poly = c.face.Select(q => r.f[q].p.Select(p => new Vector2(Vector3.Dot(p, c.u) - c.u0, c.h - (Vector3.Dot(p, c.v) - c.v0))).ToArray()).ToArray();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { id[y * w + x] = -1; var q = new Vector2(x + 0.5f, y + 0.5f); for (int j = 0; j < poly.Length; j++) if (CapePlan.Inside(poly[j], q)) { id[y * w + x] = j; break; } }
            int At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? -1 : id[y * w + x]; float ny0 = c.face.Where(q => r.f[q].kind == RockSolid.Kind.Front).Select(q => r.f[q].n.y).DefaultIfEmpty(0f).Average(); float phase = R(0, 100); float Worn(int x, int y) => Mathf.PerlinNoise(x * 0.07f + phase, y * 0.07f + phase * 1.7f);
            var o = new Color32[w * h]; var has = new bool[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int j = At(x, y); if (j < 0) continue; var f = r.f[c.face[j]]; int step = 0; if (f.kind == RockSolid.Kind.Chip) step = f.n.y > ny0 + 0.25f ? 2 : f.n.y < ny0 - 0.25f ? -2 : 0; if (y > h * 0.72f && Worn(x + 40, y) > 0.45f) step -= 1;
                int up = At(x, y - 1), dn = At(x, y + 1), lf = At(x - 1, y), rt = At(x + 1, y); float wn = Worn(x, y); bool dark = false; if (tight)
                {
                    /* 絵の右は、見る人の左。光の来る左の側は明るく、右の側は暗く（目標の絵の、光の向き） */ if (f.kind == RockSolid.Kind.Chip && Mathf.Abs(f.n.y - ny0) <= 0.25f) { float lr = Vector3.Dot(f.n, c.u); step += lr > 0.1f ? 1 : lr < -0.1f ? -2 : 0; }
                    bool seam = false; if (!noLine && (dn < 0 || lf < 0)) { var q = new Vector2(x + 0.5f, y + 0.5f); float best = 1e9f; foreach (var (a, b, on) in c.rim) { var ab = b - a; var g = q - a - ab * Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)); if (g.sqrMagnitude < best) { best = g.sqrMagnitude; seam = on; } } }
                    if (seam && wn > 0.2f) { if (r.front < 0.3f) dark = true; else step = -98; } else if (up < 0 && wn > 0.25f) step += 4; else if (rt < 0 && wn > 0.35f) step += 3; else if (up >= 0 && up != j && r.f[c.face[up]].n.y > f.n.y + 0.2f && wn > 0.34f) step += 3; else if (dn >= 0 && dn != j && r.f[c.face[dn]].n.y < f.n.y - 0.2f && wn > 0.5f) step -= 2;
                }
                else if (noLine && (dn < 0 || lf < 0 || rt < 0)) { } else if (dn < 0) dark = true; else if ((lf < 0 || rt < 0) && wn > 0.27f) step = -99; else if (up < 0 && wn > 0.3f) step += 4; else if (up >= 0 && up != j && r.f[c.face[up]].n.y > f.n.y + 0.2f && wn > 0.34f) step += 3; else if (dn >= 0 && dn != j && r.f[c.face[dn]].n.y < f.n.y - 0.2f && wn > 0.5f) step -= 2;
                float damp = 0f; if (wet != null) { float cu = c.u0 + x + 0.5f, cv = c.v0 + c.h - y - 0.5f; var nn = Vector3.Cross(c.u, c.v); if (Vector3.Dot(nn, f.n) < 0f) nn = -nn; var q = c.u * cu + c.v * cv; q += nn * ((Vector3.Dot(f.n, f.p[0]) - Vector3.Dot(f.n, q)) / Mathf.Max(0.2f, Vector3.Dot(f.n, nn))); damp = wet(q); }
                var col = step == -98 ? Mul(pal[k][Mathf.RoundToInt((pal[k].Length - 1) * line * (1f - 0.6f * damp))], 1f) : Read(k, flip > 0 ? ox + x : PW - 1 - ox - x, oy + y, step, damp); if (dark) col = Mul(pal[k][0], crack * Mathf.Lerp(0.62f, 1f, r.front)); else col = Mul(col, Mathf.Lerp(0.52f, 1.10f, r.front) * r.tone); o[y * w + x] = col; has[y * w + x] = true;
            }
            // 面の外は、いちばん近い色で埋める（縮めて見たときに、となりの絵の色がまざらないように）
            for (int pass = 0; pass < 7; pass++) { bool more = false; var h2 = (bool[])has.Clone(); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (has[y * w + x]) continue; foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1) }) { int X = x + dx, Y = y + dy; if (X >= 0 && Y >= 0 && X < w && Y < h && has[Y * w + X]) { o[y * w + x] = o[Y * w + X]; h2[y * w + x] = true; more = true; break; } } } has = h2; if (!more) break; }
            for (int y = -Pad; y < h + Pad; y++) for (int x = -Pad; x < w + Pad; x++) { int q = Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1); img[(c.y + y) * AW + c.x + x] = has[q] ? o[q] : pal[k][0]; }
        }
    }
}
