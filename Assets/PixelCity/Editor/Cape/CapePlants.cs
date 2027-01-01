using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-27（指示：Phase 4 段1 その2b）：岬の草木（組み合わせ A）。骨組み・動き・明るさは計算（PlantMix・PlantGrow）、絵は試し6b の A。
    /// 2段に分けてある。
    /// 1. Plan：置く場所と種類の表（Art/Models/Cape1/Cape_Plants.txt）を、決まりから作る。表がないときと、メニュー「2d」のときだけ。木と低木の場所・種類は CapePlan、崖の縁と棚の場所は、段1 その2a の表（CapeRelief.Dress）から。
    /// 2. Put：表だけを読んで、形を作り、シーンに置く。1行ごとに種の数字を持つので、1つを動かしても、消しても、ほかは変わらない。
    /// 人が歩く所（踏み分け道、道の長方形、階段と、その上り口・下り口、扉の前）と、空けておく所の決まりは、Land の中の1か所だけに書く。
    /// 前の草木（町の草木を縮めた物）は、CapeBuilder.Build(true, false) で作り直せる。
    /// </summary>
    public static class CapePlants
    {
        const float D = P.D, Per = P.Person; public const int Seed = 27; public const string TablePath = CapeBuilder.Folder + "/Cape_Plants.txt", GroundName = "（草地の地面）";
        /// <summary>歩く所の縁から、草・草花の株を置かない幅（人の背丈＝1。試し6b と同じ）。踏み分け道は、土の縁から 0.08・0.14。</summary>
        public const float GrassGap = 0.28f, StockGap = 0.34f, PathEase = 0.20f;
        /// <summary>草花の群れと、むらの草の群れの数（草木を置ける広さ 1 あたり。試し6b の見本：27群・9群 ÷ 36）。上の段の草花は、同じ数だと、地面の見える割合が 43% になるので、減らす。</summary>
        public const float Groups = 0.75f, GroupsUp = 0.50f, Patches = 0.25f;

        /// <summary>次の Put で、表を、決まりから作り直す（表を直した分は、消える）。段の形・道・空けておく所を変えたときに使う。</summary>
        public static bool Replan;

        // ================= 表 =================
        /// <summary>表の1行。r・f＝割り付けの右と奥（人の背丈＝1）、y＝高さ（海の面からのドット）、a〜d＝種類ごとの値（表の頭に書く）、seed＝形の種。</summary>
        public sealed class Row { public string kind, name; public float r, f, y, a, b, c, d; public int seed; public Vector2 Q => new Vector2(r, f); public bool Top => y > P.Up - 4f; }
        const string Head = "# 岬の草木（組み合わせ A）の場所の表（2026-12-27。Phase 4 段1 その2b）。この表から、形を作る（CapePlants.Put）。1行を直す・消すと、その物だけが変わる\n"
            + "# r・f＝割り付けの右と奥（人の背丈＝1）、高さ＝海の面からのドット。値：木・低木＝背丈（人の背丈＝1）／草の群れ＝横の半径・奥の半径（ドット）・向き（ラジアン）・中くらいの草の割合／草花の群れ＝株の数・並びの向き（ラジアン）\n"
            + "# 縁の束＝幅（ドット）／つる＝外の向き（度。右が 0、奥が 90）・長さ（ドット）・絵・花の色／棚の株＝外の向き・大きさ・絵・裏返し／棚の垂れる草＝外の向き・幅（ドット）\n種類\t名前\tr\tf\t高さ\t値1\t値2\t値3\t値4\t種\n";
        static string Text(IEnumerable<Row> l) { var s = new StringBuilder(Head); string F(float v, int n) => v.ToString("F" + n, CultureInfo.InvariantCulture); foreach (var e in l) s.Append($"{e.kind}\t{e.name}\t{F(e.r, 3)}\t{F(e.f, 3)}\t{F(e.y, 1)}\t{F(e.a, 3)}\t{F(e.b, 3)}\t{F(e.c, 3)}\t{F(e.d, 3)}\t{e.seed}\n"); return s.ToString(); }
        public static List<Row> Read(string path = TablePath) { float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); return File.ReadAllLines(path).Where(l => l.Length > 0 && l[0] != '#').Skip(1).Select(l => l.Split('\t')).Select(c => new Row { kind = c[0], name = c[1], r = F(c[2]), f = F(c[3]), y = F(c[4]), a = F(c[5]), b = F(c[6]), c = F(c[7]), d = F(c[8]), seed = int.Parse(c[9]) }).ToList(); }

        // ================= 木の背丈 =================
        /// <summary>木の背丈と、図面の場所からのずらし（横・奥）、形の種（0 なら、順番から決める）。CapePlan.UpTrees・MidTrees の順。段2 その6（2027-01-02）：カメラを引いて、画面の上が空いたので、高くした。針葉樹 2.3〜2.9（いちばん高い木が、灯台の 約8割）、広葉樹と花の木 1.8〜2.4。場所は、変えていない。</summary>
        static readonly (float h, float dr, float df, int seed)[] UpSize =
        {
            (2.85f, 0, 0, 0), (2.52f, -0.05f, 0, 0), (2.10f, -0.12f, 0, 0), (2.70f, 0, 0, 0), (2.38f, 0, 0, 0), (2.80f, 0, 0, 0), (1.92f, 0, 0, 0), (2.44f, 0, 0, 0), (2.72f, 0, 0, 0), (2.34f, 0, 0, 0), (2.60f, -0.08f, 0, 0),
            (2.46f, 0, 0, 0), (2.04f, 0, 0, 0), (2.66f, 0, 0, 0), (2.20f, 0, 0, 0), (2.40f, 0, 0, 0), (2.78f, 0, 0, 0), (1.86f, 0, 0, 0)
        };
        static readonly (float h, float dr, float df, int seed)[] MidSize = { (1.90f, 0.23f, 0, 2807), (2.40f, 0.25f, 0, 0) };
        /// <summary>低木のずらし（上の段・中の段・岸壁の、図面の順の番号 → 横・奥・背丈の差）。2・7＝針葉樹の根元の幹を、手前で隠していた物。10＝滝の口のわき、13＝下の階段の上り口の前のわき（葉がかからないように）。14・15＝図面では、土の道の終わりに乗っていた物（低木は、人がぶつかる物になったので、道の外へ）。</summary>
        static readonly Dictionary<int, Vector3> ShrubMove = new Dictionary<int, Vector3> { { 2, new Vector3(0.10f, 0, -0.05f) }, { 7, new Vector3(-0.15f, -0.05f, 0) }, { 10, new Vector3(-0.03f, 0.03f, 0) }, { 13, new Vector3(-0.09f, 0.03f, 0) }, { 14, new Vector3(-0.10f, 0.32f, 0) }, { 15, new Vector3(0.11f, 0.55f, 0) } };

        // ================= 歩く所・空けておく所 =================
        public sealed class Land
        {
            public readonly Vector2[] up, mid; readonly Vector2[][] upLine, midLine; readonly Vector2[] high, low; readonly Dictionary<Vector2Int, float> top = new Dictionary<Vector2Int, float>(); Probe pr;
            public Land(Vector2[] up, Vector2[] mid)
            {
                this.up = up; this.mid = mid; upLine = P.UpPaths.Select(l => P.Smooth(l, 0.15f).ToArray()).ToArray(); midLine = P.MidPaths.Select(l => P.Smooth(l, 0.15f).ToArray()).ToArray(); float hi = ((P.Up - P.Mid) / P.Riser - 1) * P.Tread + 4f, lo = ((P.Mid - P.Quay) / P.Riser - 1) * P.Tread + 11f + P.LandL;
                Vector2[] Box(Func<float, float, Vector2> g, float x0, float z0, float x1, float z1) { var b = new[] { g(x0, z0), g(x1, z0), g(x1, z1), g(x0, z1) }; if (P.Area(b) < 0) Array.Reverse(b); return b; } high = Box(P.High, -6, -7, hi, P.StairW + 24); low = Box(P.Low, 0, -7, lo, P.LandDepth);
            }
            public void Use(Probe p) => pr = p;
            /// <summary>踏み跡（段1 その5。CapeTread）。入れると、草と草花は、踏み跡も、道と同じように、よける。</summary>
            public CapeTread.Map tread;
            /// <summary>今ある土の道の縁まで（P。道の中は負）。踏み跡も入れた縁まで。</summary>
            public float PathEdge(Vector2 q, bool t) { float w = 9f; var l = t ? upLine : midLine; for (int i = 0; i < l.Length; i++) w = Mathf.Min(w, P.LineDist(l[i], q) - (!t && i == 0 ? P.MainPath : 13f) / Per); return w; }
            /// <summary>今ある土の道の、端の先か（道の形は、端で、まっすぐ切れている）。どれか1本の道の上なら、false。</summary>
            public bool Past(Vector2 q, bool t) { var l = t ? upLine : midLine; bool any = false; for (int i = 0; i < l.Length; i++) { if (P.LineDist(l[i], q) >= (!t && i == 0 ? P.MainPath : 13f) / Per) continue; var s = l[i]; int n = s.Length; if (Vector2.Dot(q - s[0], s[1] - s[0]) < 0f && (q - s[0]).magnitude <= P.LineDist(s, q) + 1e-4f || Vector2.Dot(q - s[n - 1], s[n - 1] - s[n - 2]) > 0f && (q - s[n - 1]).magnitude <= P.LineDist(s, q) + 1e-4f) any = true; else return false; } return any; }
            public float Edge(Vector2 q, bool t) => tread == null ? PathEdge(q, t) : Mathf.Min(PathEdge(q, t), tread.Gap(q, t));
            /// <summary>人が歩く所か（ほかの空けておく所は、物を置く所）。</summary>
            public static bool Walked(P.Keep k) => k.name.Contains("道") || k.name.Contains("階段") || k.name.Contains("広場");
            static float Out(P.Keep k, Vector2 q) { var d = k.Local(q); return new Vector2(Mathf.Max(0f, Mathf.Abs(d.x) - k.size.x * 0.5f), Mathf.Max(0f, Mathf.Abs(d.y) - k.size.y * 0.5f)).magnitude; }
            static float Out(Vector2[] p, Vector2 q) => P.Inside(p, q) ? 0f : P.EdgeDist(p, q);
            /// <summary>付属の建物の壁の外までの距離（人の背丈＝1）。</summary>
            public static float Annex(Vector2 q) { var d = (P.W(q) - P.W(P.Annex)) / D; return new Vector2(Mathf.Max(0f, Mathf.Abs(d.x) - 56f), Mathf.Max(0f, Mathf.Abs(d.z) - 38f)).magnitude / Per; }
            /// <summary>歩く所の縁までの距離（中は 0）。GrassGap・StockGap と比べる。踏み分け道・建物の足もとは、その分だけ、ゆるめてある。</summary>
            public float Way(Vector2 q, bool t)
            {
                float y = t ? P.Up : P.Mid, w = 9f; foreach (var k in P.Keeps) if (k.y == y && Walked(k)) w = Mathf.Min(w, Out(k, q)); var l = t ? upLine : midLine; for (int i = 0; i < l.Length; i++) w = Mathf.Min(w, P.LineDist(l[i], q) - (!t && i == 0 ? P.MainPath : 13f) / Per + PathEase); if (tread != null) w = Mathf.Min(w, tread.Gap(q, t) + PathEase); w = Mathf.Min(w, Out(high, q)); if (!t) return Mathf.Min(w, Out(low, q));
                w = Mathf.Min(w, (q - P.Lighthouse).magnitude - 41f / Per + 0.17f); w = Mathf.Min(w, Annex(q) + 0.17f); w = Mathf.Min(w, P.SegDist(P.AnnexDoor, P.AnnexDoor + new Vector2(0.4f, -0.6f), q) - 0.10f); w = Mathf.Min(w, P.SegDist(P.Lighthouse, P.Lighthouse + new Vector2(1.0f, -0.3f), q) - 0.10f); return Mathf.Min(w, (q - P.PersonUp).magnitude - 0.06f);
            }
            /// <summary>土・石の、歩く所の中か（余裕なし。点検で使う）。</summary>
            public bool OnWay(Vector2 q, bool t) { float y = t ? P.Up : P.Mid; if (P.Keeps.Any(k => k.y == y && Walked(k) && k.In(q, 0f)) || P.Inside(high, q) || !t && P.Inside(low, q)) return true; var l = t ? upLine : midLine; for (int i = 0; i < l.Length; i++) if (P.LineDist(l[i], q) < (!t && i == 0 ? P.MainPath : 13f) / Per) return true; return false; }
            /// <summary>物を置くために、空けておく所（家・倉庫・滝の口）の中か。</summary>
            public static bool Kept(Vector2 q, float y, float margin) => P.Keeps.Any(k => k.y == y && !Walked(k) && k.In(q, margin));
            /// <summary>草地の上か（上から見て、いちばん高い面が、その段の地面。縁から 2.5ドットは除く）。</summary>
            public bool On(Vector2 q, bool t) { var poly = t ? up : mid; if (!P.Inside(poly, q) || P.EdgeDist(poly, q) < 2.5f / Per || !t && P.Inside(P.UpP, q)) return false; return pr == null || Mathf.Abs(pr.Y(P.W(q) / D) - (t ? P.Up : P.Mid)) < 1.5f; }
            /// <summary>つるが、ここまで下りてよい高さ（ドット）：下の地面から 8 上。階段の上では、頭の上まで。</summary>
            public static float Floor(Vector2 q, float from)
            {
                if (CapeWalk.OnStair(q, out float ramp) && from > ramp + 30f) return ramp + 1.5f * Per; float y = P.Inside(P.MidP, q) && from > P.Mid + 8f ? P.Mid : P.Inside(P.QuayP, q) && from > P.Quay + 8f ? P.Quay : P.Inside(P.Beach, q) ? P.BeachTop : 0f; return y + 8f;
            }
        }

        /// <summary>崖と草地の形を、線で調べる（一時の当たり判定。シーンには残さない）。場所は、ドット。</summary>
        public sealed class Probe : IDisposable
        {
            readonly GameObject g; readonly MeshCollider c; readonly Mesh m;
            public Probe(IEnumerable<Mesh> from) { m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(from.Select(s => { var o = new Mesh { indexFormat = IndexFormat.UInt32 }; o.vertices = s.vertices; o.triangles = s.triangles; return new CombineInstance { mesh = o, transform = Matrix4x4.identity }; }).ToArray(), true); g = new GameObject("一時") { hideFlags = HideFlags.HideAndDontSave }; c = g.AddComponent<MeshCollider>(); c.sharedMesh = m; }
            public float Y(Vector3 q) => c.Raycast(new Ray(new Vector3(q.x * D, 6f, q.z * D), Vector3.down), out var h, 12f) ? h.point.y / D : -99f;
            /// <summary>q（高さも入れた点）から外の向き o へ見た、岩の面の位置（ドット）。70 外から、内へ向けて調べる。なければ −99。</summary>
            public float Out(Vector3 q, Vector3 o) => c.Raycast(new Ray((q + o * 70f) * D, -o), out var h, 150f * D) ? 70f - h.distance / D : -99f;
            public void Dispose() { UnityEngine.Object.DestroyImmediate(g); UnityEngine.Object.DestroyImmediate(m); }
        }

        /// <summary>段の上の縁の線（場所は、世界の座標のドット）。</summary>
        sealed class Lip
        {
            public readonly CapeChain c; readonly List<(Vector3 p, float s)> rim; readonly float[] len; public float Length => len[len.Length - 1];
            public Lip(CapeChain c) { this.c = c; rim = CapeRelief.Rim(c); len = new float[rim.Count]; for (int i = 1; i < len.Length; i++) len[i] = len[i - 1] + (rim[i].p - rim[i - 1].p).magnitude; }
            static Vector3 W(Vector3 l) => CapeLine.World(l) / D;
            Vector3 Raw(float d, out int k) { k = Array.BinarySearch(len, d); if (k < 0) k = ~k - 1; k = Mathf.Clamp(k, 0, len.Length - 2); return Vector3.Lerp(rim[k].p, rim[k + 1].p, Mathf.InverseLerp(len[k], len[k + 1], d)); }
            public Vector3 At(float d) => W(Raw(d, out _));
            /// <summary>外の向き（まわり 12ドットの平均）。</summary>
            public Vector3 Out(float d) { var e = Vector3.Cross(Raw(Mathf.Min(Length, d + 6f), out _) - Raw(Mathf.Max(0f, d - 6f), out _), Vector3.up); e.y = 0; return CapeLine.WorldDir(e.normalized); }
            /// <summary>草を垂らしてよい所か（隠れる所、階段の口、滝の口は、だめ）。</summary>
            public bool Ok(float d, float half) { if (d < 0f || d > Length) return false; Raw(d, out int k); return !CapeRelief.Bare(c, rim[k].s) && !CapeRelief.Bare(c, rim[k + 1].s) && !CapeRelief.Fall(c, rim[k].s, half); }
            /// <summary>縁の長さに数える所か（段の中に隠れる所は除く）。back：固定アングルから見えない側。</summary>
            public bool Real(float d, out bool back) { Raw(d, out int k); c.line.Read(Mathf.Clamp(rim[k].s, 0f, c.line.Length), out _, out _, out int e); back = c.Any(c.light, rim[k].s, rim[k].s); return e != 99 && (rim[k + 1].p - rim[k].p).magnitude < 60f; }
            public float Near(Vector3 w) { float best = 1e9f, at = 0f; for (int i = 0; i + 1 < rim.Count; i++) { Vector3 a = W(rim[i].p), b = W(rim[i + 1].p), ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)), m = (w - a - ab * t).sqrMagnitude; if (m < best) { best = m; at = Mathf.Lerp(len[i], len[i + 1], t); } } return at; }
        }
        /// <summary>針葉樹の、根元の幹の手前か（固定アングルの側）。half＝左右、deep＝手前への長さ。背の高さ 0.45 の草は、0.8 手前までの幹を隠す。</summary>
        static bool Before(Row[] stand, Vector2 q, bool t, float half, float deep) => stand.Any(e => e.name == "針葉樹" && e.Top == t && Mathf.Abs(q.x - e.r) < half && q.y < e.f && e.f - q.y < deep);
        static Vector2 Q(Vector3 w) => new Vector2(Vector3.Dot(w, P.R), Vector3.Dot(w, P.F)) / Per;
        static Vector3 W(Vector2 q, float y) { var w = P.W(q) / D; w.y = y; return w; }
        static Vector3 Dir(float deg) => P.Dir(new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)));
        static float Deg(Vector3 o) => Mathf.Atan2(Vector3.Dot(o, P.F), Vector3.Dot(o, P.R)) * Mathf.Rad2Deg;

        // ================= 1. 場所を決める =================
        public static List<Row> Plan(CapeRelief.Set set, List<CapeRelief.Plant> cliff, Land land, out string log)
        {
            var o = new List<Row>(); var sb = new StringBuilder(); System.Random g = null; float R(float a, float b) => a + (float)g.NextDouble() * (b - a); int Next() => g.Next(1, 999999); float N(Vector2 q, float k, float d) => Mathf.PerlinNoise(q.x * k + d, q.y * k + d * 1.7f); void Sec(int i) => g = new System.Random(Seed * 1000 + i);
            // ---- 木と低木 ---- 場所と種類は、図面のまま。背丈だけを上げる
            string[] kinds = PlantTrial6.Kind; void Trees((int k, float r, float f, float h)[] t, (float h, float dr, float df, int seed)[] s, float y, int from) { for (int i = 0; i < t.Length; i++) o.Add(new Row { kind = "木", name = kinds[t[i].k], r = t[i].r + s[i].dr, f = t[i].f + s[i].df, y = y, a = s[i].h, seed = s[i].seed > 0 ? s[i].seed : 900 + (from + i) * 17 + t[i].k }); }
            Trees(P.UpTrees, UpSize, P.Up, 0); Trees(P.MidTrees, MidSize, P.Mid, P.UpTrees.Length); int sh = 0; foreach (var (l, y) in new[] { (P.UpShrubs, P.Up), (P.MidShrubs, P.Mid), (P.QuayShrubs, P.Quay) }) foreach (var q in l) { ShrubMove.TryGetValue(sh, out var mv); o.Add(new Row { kind = "低木", name = kinds[3], r = q.x + mv.x, f = q.y + mv.y, y = y, a = q.z + mv.z, seed = 1400 + sh++ * 17 }); }
            var stand = o.ToArray(); bool Front(Vector2 q, float y) => Before(stand, q, y > P.Up - 4f, 0.2f, 0.9f);
            // ---- 崖の縁 ---- 表の「草の縁」のひと続きの中に、束を、間をあけて置く。つるは、表の場所と、束の中
            Sec(1); foreach (var c in new[] { set.up, set.mid })
            {
                var lip = new Lip(c); float real = 0, front = 0, cov = 0, covFront = 0; for (float d = 1f; d < lip.Length; d += 2f) if (lip.Real(d, out bool bk)) { real += 2f; if (!bk) front += 2f; } var run = new List<(float a, float b)>(); foreach (var p in cliff.Where(p => p.place == c.name + "の上の縁" && p.kind == "草の縁")) { float a = lip.Near(CapeLine.World(p.a) / D), b = lip.Near(CapeLine.World(p.b) / D); if (b < a) (a, b) = (b, a); if (run.Count > 0 && a - run[run.Count - 1].b < 4f && a >= run[run.Count - 1].a) run[run.Count - 1] = (run[run.Count - 1].a, Mathf.Max(b, run[run.Count - 1].b)); else run.Add((a, b)); }
                foreach (var (a, b) in run)
                {
                    float at = a + R(0f, 6f); while (at < b - 13f)
                    {
                        float w = Mathf.Min(R(26f, 52f), b - at); if (b - at - w < 13f) w = b - at; float m = at + w * 0.5f; lip.Real(m, out bool bk); if (lip.Ok(at, 2f) && lip.Ok(at + w, 2f)) { var v = lip.At(m); var q = Q(v); o.Add(new Row { kind = "縁の束", name = c.name, r = q.x, f = q.y, y = c.top, a = w, seed = Next() }); cov += w; if (!bk) covFront += w; }
                        // 束のつる：短い物を多く、長い物を少し
                        int n = bk ? (R(0, 1) < 0.4f ? 1 : 0) : w > 40f ? 2 : R(0, 1) < 0.75f ? 1 : 0; for (int i = 0; i < n; i++) { float x = at + w * (i + R(0.25f, 0.75f)) / n, u = R(0, 1); if (!lip.Ok(x, 14f)) continue; var q = Q(lip.At(x)); o.Add(new Row { kind = "つる", name = "束", r = q.x, f = q.y, y = c.top, a = Deg(lip.Out(x)), b = u < 0.22f ? R(64f, 118f) : u < 0.5f ? R(34f, 62f) : R(16f, 34f), c = R(0, 1) < 0.6f ? 2 + i % 2 : g.Next(4), d = g.Next(2), seed = Next() }); }
                        at += w + (c == set.mid ? R(0, 1) < 0.7f ? R(13f, 24f) : R(24f, 42f) : R(0, 1) < 0.6f ? R(16f, 30f) : R(30f, 52f));
                    }
                }
                sb.Append($"{c.name}の縁：長さ {real / Per:F1}（固定アングルから見える側 {front / Per:F1}）、束の長さ {100f * cov / real:F0}%（見える側 {100f * covFront / Mathf.Max(1f, front):F0}%）。");
            }
            foreach (var p in cliff.Where(p => p.kind == "つる")) { var v = CapeLine.World(p.Mid) / D; var q = Q(v); float u = R(0, 1); bool rim = p.place.EndsWith("上の縁"); o.Add(new Row { kind = "つる", name = p.place, r = q.x, f = q.y, y = p.Mid.y, a = Deg(CapeLine.WorldDir(p.o)), b = rim ? (u < 0.45f ? R(62f, 128f) : R(24f, 60f)) : u < 0.3f ? R(44f, 80f) : R(16f, 44f), c = g.Next(4), d = g.Next(2), seed = Next() }); }
            // ---- 崖の棚 ---- 表の場所のまま。草 → 草の株、花 → 草花の株、しだ → しだ
            Sec(2); foreach (var p in cliff.Where(p => p.kind != "つる"))
            {
                var q = Q(CapeLine.World(p.Mid) / D); float an = Deg(CapeLine.WorldDir(p.o)); if (p.kind == "草の縁") { if (!p.place.EndsWith("上の縁")) o.Add(new Row { kind = "棚の垂れる草", name = p.place, r = q.x, f = q.y, y = p.Mid.y, a = an, b = (p.b - p.a).magnitude, seed = Next() }); continue; }
                bool rim = p.place.EndsWith("上の縁"); if (rim && (Land.Kept(q, p.Mid.y, 0.1f) || Front(q, p.Mid.y))) continue; o.Add(new Row { kind = "棚の株", name = p.place + "・" + p.kind, r = q.x, f = q.y, y = p.Mid.y, a = an, b = p.size, c = p.v, d = p.mirror ? 1 : 0, seed = Next() });
            }
            // ---- 棚の低木 ---- 棚の草のうち、いちばん大きい所から、離して 10か所
            { var big = new List<Row>(); foreach (var e in o.Where(e => e.kind == "棚の株" && e.name.EndsWith("棚・草") || e.kind == "棚の株" && e.name.EndsWith("棚・しだ")).OrderByDescending(e => e.b).ToList()) { if (big.Count >= 10) break; if (big.Any(u => (u.Q - e.Q).magnitude < 0.9f && Mathf.Abs(u.y - e.y) < 60f)) continue; big.Add(e); e.kind = "低木"; e.name = "崖の低木"; e.a = R(0.27f, 0.36f); e.b = e.c = e.d = 0; } }
            // ---- 草の群れ ----
            foreach (bool t in new[] { true, false })
            {
                Sec(t ? 3 : 4); float y = t ? P.Up : P.Mid; var poly = t ? land.up : land.mid; float x0 = poly.Min(q => q.x), x1 = poly.Max(q => q.x), y0 = poly.Min(q => q.y), y1 = poly.Max(q => q.y); int first = o.Count; void Patch(string n, Vector2 q, float rx, float ry, float turn, float tall) => o.Add(new Row { kind = "草の群れ", name = n, r = q.x, f = q.y, y = y, a = rx, b = ry, c = turn, d = tall, seed = Next() });
                bool Good(Vector2 q, float way) => land.On(q, t) && land.Way(q, t) > way && !Land.Kept(q, y, 0.05f); var trunk = stand.Where(e => e.y == y && e.kind == "木").Select(e => e.Q).ToArray(); var bush = stand.Where(e => e.y == y && e.kind == "低木").Select(e => e.Q).ToArray(); float Close(Vector2[] a, Vector2 q) => a.Length == 0 ? 9f : a.Min(u => (u - q).magnitude);
                float area = 0, keep = 0; for (float x = x0; x < x1; x += 0.2f) for (float f = y0; f < y1; f += 0.2f) { var q = new Vector2(x, f); if (Good(q, GrassGap)) area += 0.04f; else if (land.On(q, t) && Land.Kept(q, y, 0f)) keep += 0.04f; }
                // 木と低木の足もと：幹の手前をあけて、左右と奥に
                foreach (var u in trunk) { float a0 = R(-0.5f, 0.5f); int two = !t || u.y < 4.5f ? 2 : 1, side = g.Next(2); for (int i = 0; i < two; i++) { float an = ((i + side) % 2 == 0 ? 0.35f : 2.80f) + a0 * 0.5f; Patch("木の足もと", u + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * R(15f, 19f) / Per, R(13f, 19f), R(9f, 13f), 0f, 0.35f); } }
                foreach (var u in bush) { float an = 0.35f + R(-0.25f, 0.25f); Patch("低木の足もと", u + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * 13f / Per, R(13f, 19f), R(9f, 13f), 0f, 0.35f); }
                // 縁の束の、すぐ内側（2つに1つ）
                int nth = 0; foreach (var e in o.Where(e => e.kind == "縁の束" && e.y == y).ToList()) { if (nth++ % (t ? 3 : 2) != 0) continue; var lip = new Lip(t ? set.up : set.mid); float d = lip.Near(W(e.Q, y)); var ou = Q(lip.Out(d) * Per); var q = e.Q - ou * (13f / Per); if (land.Way(q, t) > 0.2f && !Land.Kept(q, y, 0f)) Patch("縁の内側", q, e.a * 0.5f + 3f, R(10f, 16f), Mathf.Atan2(ou.x, -ou.y), 0.35f); }
                // 崖の足もと（中の段の奥）：岩との、つなぎ目
                if (!t) for (int i = 2; i < 16; i++) { Vector2 a = P.UpP[i], b = P.UpP[i + 1], e = (b - a).normalized, n = new Vector2(e.y, -e.x); float l = (b - a).magnitude; for (float s = R(0.2f, 0.7f); s < l; s += R(0.8f, 1.5f)) for (float d = 0.05f; d < 1f; d += 0.05f) { var q = a + e * s + n * d; if (!land.On(q, false)) continue; q += n * 0.10f; if (Good(q, 0.2f)) Patch("崖の足もと", q, R(14f, 24f), R(8f, 12f), Mathf.Atan2(e.y, e.x), 0.4f); break; } }
                // むらの濃い所：離して置く
                var used = new List<Vector2>(); int want = Mathf.RoundToInt(area * Patches); for (int i = 0; i < 30000 && used.Count < want; i++) { var q = new Vector2(R(x0, x1), R(y0, y1)); float rx = R(20f, 40f), ry = R(12f, 21f), tn = R(-0.5f, 0.5f); if (N(q, 0.55f, 57f) < 0.44f || !Good(q, 0.42f) || Close(trunk, q) < 0.62f || used.Count > 0 && Close(used.ToArray(), q) < 1.15f) continue; used.Add(q); Patch("むら", q, rx, ry, tn, 0.55f); }
                // 空けておく所：まばらな草だけ
                foreach (var k in P.Keeps.Where(k => k.y == y && !Land.Walked(k) && k.size.x > 2f)) for (int i = 0; i < 7; i++) { var q = k.At(R(-0.42f, 0.42f), R(-0.42f, 0.42f)); if (land.On(q, t)) Patch("まばら", q, R(11f, 17f), R(7f, 10f), R(-0.5f, 0.5f), 0.15f); }
                var spots = o.Skip(first).Select(e => (q: e.Q, r: Mathf.Sqrt(e.a * e.b) / Per)).ToList();
                // ---- 草花の群れ ---- 3〜7株。群れの中は、同じ種類
                var at0 = new List<(Vector2 q, float r)>(); int groups = Mathf.RoundToInt(area * (t ? GroupsUp : Groups)); var con = stand.Where(e => e.y == y && e.name == kinds[2]).Select(e => e.Q).ToArray(); for (int i = 0; i < 60000 && at0.Count < groups; i++)
                {
                    var q = new Vector2(R(x0, x1), R(y0, y1)); float dense = N(q, 0.9f, 41f), hue = N(q, 0.42f, 71f) + R(-0.13f, 0.13f); int n = 3 + Mathf.Max(g.Next(5), g.Next(5)); float gr = 12.5f * Mathf.Sqrt(n - 0.5f) / Per; if (dense < R(PlantMix.Bed[2], PlantMix.Bed[3]) || !Good(q, PlantMix.Bed[4]) || Land.Kept(q, y, gr) || spots.Any(e => (e.q - q).magnitude < e.r + gr * PlantMix.Bed[1]) || Close(bush, q) < 0.42f || Close(trunk, q) < 0.30f || at0.Any(u => (u.q - q).magnitude < u.r + gr + PlantMix.Bed[0]) || con.Any(u => Mathf.Abs(q.x - u.x) < gr * 0.7f + 0.1f && q.y < u.y && u.y - q.y < gr * 0.5f + 0.8f)) continue;
                    string kind = R(0, 1) < 0.12f ? "fern" : hue < 0.36f ? "violet" : hue < 0.47f ? "cream" : hue < 0.58f ? "white" : hue < 0.68f ? "gold" : hue < 0.80f ? "yellow" : "red"; if (kind == "fern") n = 3; at0.Add((q, gr)); o.Add(new Row { kind = "草花の群れ", name = kind, r = q.x, f = q.y, y = y, a = n, b = R(0, 6.28f), seed = Next() });
                }
                sb.Append($"\n{(t ? "上の段" : "中の段")}：草木を置ける広さ {area:F1}（人の背丈＝1 の四角）、空けておく所（家・滝の口） {keep:F1}、草の群れ {o.Skip(first).Count(e => e.kind == "草の群れ")}（{string.Join("・", o.Skip(first).Where(e => e.kind == "草の群れ").GroupBy(e => e.name).Select(z => z.Key + " " + z.Count()))}）、草花の群れ {at0.Count}／{groups}");
            }
            log = sb + "\n"; return o;
        }

        // ================= 2. 形を作る =================
        /// <summary>木の形だけを、表から作り直す（シーンの置き場所は、変えない）。背丈や種を見比べるとき用。</summary>
        public static string TreesOnly() { var k = new Maker(); int no = 0, tri = 0; foreach (var e in Read().Where(e => e.kind == "木" || e.kind == "低木")) { no++; if (e.kind != "木") continue; var m = k.Tree(e); m.Save($"{CapeBuilder.Folder}/A_木_{no:00}_Mesh.asset"); tri += m.Triangles; } return $"木の三角形 {tri}"; }
        sealed class Maker
        {
            public readonly MixSheet s = new MixSheet(PlantMixScene.Tex + "/sheet_a.txt"), size = new MixSheet(PlantMixScene.Tex + "/sheet_b.txt"); public Land land; public Probe pr; public Row[] stand; /// <summary>海の空けておく所の上でも、つるを止めない（アーチの岩。段1 その2c）。</summary>
            public bool sea; /// <summary>数えるとき用：立てた株の場所。</summary>
            public List<Vector2> roots; System.Random g; public int tufts, stocks, hang, vines, ledge; public readonly List<float> vineLen = new List<float>(); static readonly Vector3 Up = Vector3.up;
            float R(float a, float b) => a + (float)g.NextDouble() * (b - a);
            /// <summary>草・株を立ててよい所か。木の幹の手前（針葉樹は 0.8、ほかは 14ドット）は、あける。</summary>
            bool Ok(Vector2 q, bool t, float way, bool sparse) { if (!t && CapeStream.On && CapeStream.NoDry(q)) return false; if (CapeHouses.NoPlant(q, t ? P.Up : P.Mid)) return false; /* 段2 その2：建物の中 */ if (!land.On(q, t) || land.Way(q, t) <= way || Land.Kept(q, t ? P.Up : P.Mid, sparse ? 0f : 0.02f) != sparse) return false; foreach (var e in stand) { if (e.Top != t || e.kind != "木") continue; var d = q - e.Q; if (d.magnitude < 5f / Per || Mathf.Abs(d.x) < 8f / Per && d.y < 0f && -d.y < 14f / Per) return false; } return !Before(stand, q, t, 0.2f, 0.8f); }
            Vector2[] feetUp, feetMid; Vector2[] Feet(bool t) => t ? feetUp ??= stand.Where(e => e.y == P.Up).Select(e => e.Q).ToArray() : feetMid ??= stand.Where(e => e.y == P.Mid).Select(e => e.Q).ToArray();
            void Stock(MixMesh m, string kind, int pic, Vector2 q, Vector2 mid, bool t, Color tint, float bend, float ph, bool mirror) => m.Tuft(s[kind][pic], W(q, t ? P.Up : P.Mid), tint * new Color(0.90f, 0.94f, 0.94f), tint * 1.04f, Mathf.Lerp(PlantTrial6.Under(Feet(t), q), 1f, 0.45f), bend, ph + R(-0.05f, 0.05f), (P.W(mid) - P.W(q)) / D, mirror);
            /// <summary>草の群れ。まん中が中くらいの草、まわりが短い草（試し6b と同じ、間 8.6ドット・倒れ方）。</summary>
            public void Patch(MixMesh m, Row e)
            {
                g = new System.Random(e.seed); bool t = e.Top, sparse = e.name == "まばら"; var mid = e.Q; float rx = e.a, ry = e.b, ca = Mathf.Cos(e.c), sa = Mathf.Sin(e.c), ph = R(0, 1); var tint = Color.Lerp(PlantMix.Tone(mid), Color.white, 0.35f) * R(0.94f, 1.04f); const float cell = 8.6f; for (float y = -ry; y <= ry; y += cell * 0.78f) for (float x = -rx; x <= rx; x += cell)
                {
                    float jx = x + R(-2.6f, 2.6f), jy = y + R(-2.0f, 2.0f), k = Mathf.Sqrt(jx * jx / (rx * rx) + jy * jy / (ry * ry)) + R(-0.10f, 0.10f); int a = g.Next(4), b = g.Next(2); bool flip = g.Next(2) == 0; float u = R(0, 1); if (k > 1f) continue; var q = mid + new Vector2(jx * ca - jy * sa, jx * sa + jy * ca) / Per; if (!Ok(q, t, GrassGap, sparse)) continue;
                    if (k < 0.62f && u < e.d) Stock(m, "grassM", b, q, mid, t, tint, 4.4f, ph, flip); else Stock(m, "grassS", a, q, mid, t, tint, 2.2f, ph, flip); tufts++;
                }
            }
            /// <summary>草花の群れ。</summary>
            public void Group(MixMesh m, Row e)
            {
                g = new System.Random(e.seed); bool t = e.Top; var q = e.Q; string kind = e.name; var tint = Color.Lerp(PlantMix.Tone(q), Color.white, 0.7f) * R(0.97f, 1.04f); bool bush = kind != "fern" && kind != "white" && kind != "yellow"; float ph = R(0, 1), gap = bush ? 11.5f : 10f; int n = Mathf.RoundToInt(e.a);
                for (int j = 0; j < n; j++) { float r = gap * Mathf.Sqrt(j + 0.25f), an = e.b + j * 2.39996f; var v = q + new Vector2(Mathf.Cos(an) * r * 1.15f, Mathf.Sin(an) * r * 1.05f) / Per + new Vector2(R(-1.5f, 1.5f), R(-1.5f, 1.5f)) / Per; int len = s[kind].Length, pic = bush ? (j < 2 ? 0 : g.Next(len)) : g.Next(len); bool flip = g.Next(2) == 0; if (!Ok(v, t, StockGap, false)) continue; Stock(m, kind, pic, v, q, t, tint, bush ? 1.9f : 3.6f, ph, flip); stocks++; roots?.Add(v); }
            }
            /// <summary>縁から外へかぶさって、垂れる草1つ。b 付け根（縁の上）、ou 外の向き。</summary>
            void Hang(MixMesh m, Vector3 b, Vector3 ou, bool big, Color tint, float ph, Vector3 anchor, float sky)
            {
                int pic = g.Next(big ? 2 : 4); float s0 = R(-0.3f, 0.3f), s1 = R(0.05f, 0.18f), s2 = R(0.42f, 0.55f), s3 = R(0.34f, 0.62f), l = size[big ? "grassM" : "grassS"][pic].h; var side = Vector3.Cross(Up, ou) * s0; m.Strip(s[big ? "grassM" : "grassS"][pic], new[] { b - ou * 1.5f + Up * 2f, b + ou * (2.2f + l * s1) + side * l * 0.3f - Up * (l * s3 * 0.45f), b + ou * (2.6f + l * s1) + side * l * 0.6f - Up * (l * (0.35f + s2)) }, 0f, 2,
                    i => ((ou * 0.7f + Up).normalized, tint * (i == 0 ? 0.92f : 1.04f), sky, new MixMesh.Wind { limb = i == 0 ? 0f : i == 1 ? 1f : 2.6f, phase = ph, at = anchor, delay = 0.1f })); hang++;
            }
            /// <summary>縁の束：縁の線に沿って、幅 a の中に。</summary>
            public void Bunch(MixMesh m, Row e, Lip lip)
            {
                g = new System.Random(e.seed); float mid = lip.Near(W(e.Q, e.y)), w = e.a; var tint = Color.Lerp(PlantMix.Tone(e.Q), Color.white, 0.35f) * R(0.96f, 1.03f); float ph = R(0, 1); var anchor = lip.At(mid); for (float x = 2f; x < w; x += R(5.5f, 9f)) { float q = Mathf.Abs(x / w - 0.5f) * 2f, d = mid - w * 0.5f + x; bool big = R(0, 1) < 0.72f - 0.4f * q; if (!lip.Ok(d, 2f) || Before(stand, Q(lip.At(d)), e.Top, 0.2f, 0.9f)) continue; Hang(m, lip.At(d), lip.Out(d), big, tint, ph, anchor, 1f); }
            }
            public void LedgeHang(MixMesh m, Row e) { g = new System.Random(e.seed); var ou = Dir(e.a); var c = W(e.Q, e.y); var al = Vector3.Cross(Up, ou); float ph = R(0, 1), w = e.b; int n = Mathf.Max(1, Mathf.RoundToInt(w / 8f)); var tint = new Color(1.00f, 1.02f, 0.95f) * R(0.96f, 1.04f); for (int i = 0; i < n; i++) Hang(m, c + al * (w * ((i + 0.5f) / n - 0.5f) + R(-1f, 1f)), ou, R(0, 1) < 0.5f, tint, ph, c, 0.97f); }
            /// <summary>棚の株：草は 3株、花は 2株、しだと「草ひと株」は 1株。</summary>
            public void LedgeStock(MixMesh m, Row e)
            {
                g = new System.Random(e.seed); var ou = Dir(e.a); var c = W(e.Q, e.y); var al = Vector3.Cross(Up, ou); float ph = R(0, 1); string k = e.name.Substring(e.name.IndexOf('・') + 1); var tint = new Color(1.00f, 1.02f, 0.96f) * R(0.97f, 1.05f); int v = Mathf.RoundToInt(e.c); ledge++; void One(string kind, float x, float z, float bend) { var l = s[kind]; m.Tuft(l[g.Next(l.Length)], c + al * x + ou * z, tint * 0.94f, tint * 1.05f, 0.97f, bend, ph, (al * -x) - ou * z, g.Next(2) == 0); }
                if (k == "草") { for (int i = 0; i < 3; i++) One(i == 1 && e.b > 0.5f ? "grassM" : "grassS", (i - 1) * 6.5f + R(-1.5f, 1.5f), i == 1 ? -1.5f : 0.5f, i == 1 ? 2.6f : 1.8f); return; }
                if (k == "草ひと株") { One(e.b > 0.5f ? "grassM" : "grassS", 0f, 0f, e.b > 0.5f ? 2.6f : 1.8f); return; } // 海の岩の上（せまいので、1株ずつ散らす）
                if (k == "しだ") { One("fern", 0f, 0f, 1.6f); return; } string f = k == "白い花" ? (v % 2 == 0 ? "white" : "yellow") : k == "花" ? (v % 2 == 0 ? "violet" : "cream") : v % 2 == 0 ? "gold" : "red"; bool tall = k == "白い花"; One(f, -4.5f + R(-1f, 1f), 0f, tall ? 3f : 1.9f); if (e.b > 0.45f) One(f, 4.5f + R(-1f, 1f), R(-1f, 1.5f), tall ? 3f : 1.9f);
            }
            /// <summary>つる（試し6b と同じ伸び方：1歩 6ドット。岩の面に沿って、横へゆっくり曲がりながら下りる）。平らに彫った所（滝の崖・洞窟の口・アーチの付け根）の前と、海の空けておく所の上、階段の頭の上で、止める。</summary>
            public void Vine(MixMesh m, Row e, CapeChain[] chains) { g = new System.Random(e.seed); Grow(m, W(e.Q, e.y), Dir(e.a), 0f, 0f, e.y, e.b, Mathf.RoundToInt(e.c), Mathf.RoundToInt(e.d), e.name == "束" || e.name.EndsWith("上の縁"), 0, chains); }
            void Grow(MixMesh m, Vector3 root, Vector3 ou, float x, float z, float top, float L, int pic, int col, bool lip, int depth, CapeChain[] chains)
            {
                var a = new Vector3(root.x, 0, root.z); var t = Vector3.Cross(Up, ou); var q = new List<Vector3>(); float y = top + (lip ? 1f : 0f), turn = R(-0.25f, 0.25f), gone = 0f; if (lip) q.Add(a + t * x + ou * (z - 7f) + Up * (top + 2f)); q.Add(a + t * x + ou * (z + 1.5f) + Up * y); while (gone < L)
                {
                    turn = Mathf.Clamp(turn + R(-0.22f, 0.22f) - turn * 0.12f, -0.6f, 0.6f); x += turn * 6f; y -= 6f * Mathf.Sqrt(1f - turn * turn * 0.6f); var at = a + t * x + ou * z + Up * y; var pl = Q(at); if (y < Land.Floor(pl, top)) break; bool stop = false; foreach (var c in chains) { var u = c.line.Unmap(pl * Per); if (Mathf.Abs(u.y) < 60f && u.x > 0f && u.x < c.line.Length && c.Flat(u.x, y) > 0.12f) stop = true; } if (stop || !sea && P.SeaKeeps.Any(k => k.In(pl, 0.06f))) break;
                    float f = pr.Out(a + t * x + Up * y, ou) + 2.2f; if (f > z + 26f) break; z = Mathf.Max(f, z - 1.6f); if (z > f + 9f) z = Mathf.Lerp(z, f, 0.2f); q.Add(a + t * x + ou * z + Up * y); gone += 6f; if (depth < 1 && gone > 14f && L - gone > 22f && R(0, 1) < 0.08f) Grow(m, root, ou, x + R(-3f, 3f), z, y, (L - gone) * R(0.4f, 0.9f), g.Next(2), col, false, depth + 1, chains);
                }
                if (q.Count < 3) return; vines++; vineLen.Add(gone); var p = s["vine"][pic]; float all = 0; for (int i = 1; i < q.Count; i++) all += (q[i] - q[i - 1]).magnitude; var start = q[0]; float ph = R(0, 1), dl = R(0.05f, 0.35f); var hue = new Color(0.90f, 0.95f, 0.94f) * R(0.94f, 1.06f); int n = q.Count; var nn = (ou + Up * 0.55f).normalized;
                MixMesh.Wind Wd(float k) => new MixMesh.Wind { limb = Mathf.Min(3.2f, all * 0.034f) * Mathf.Pow(k, 1.4f), leaf = 0.3f * k, phase = ph, at = start, delay = dl }; (Vector3, Color, float, MixMesh.Wind) At(int i) { float k = i / (n - 1f); return (nn, hue * Mathf.Lerp(1.06f, 0.88f, k), Mathf.Lerp(1f, 0.85f, k), Wd(k)); }
                if (all <= p.h) m.Strip(p, q, p.h - all, 1, At, g.Next(2) == 0); else { int cut = 0; float run = 0; while (run < all - p.h + 10f) { cut++; run += (q[cut] - q[cut - 1]).magnitude; } bool mi = g.Next(2) == 0; m.Strip(s["vine"][g.Next(2)], q.Take(cut + 2).ToList(), 0f, 1, At, !mi); int c0 = cut; m.Strip(p, q.Skip(c0).ToList(), Mathf.Max(0f, p.h - (all - run)), 1, i => At(i + c0), mi); }
                var fl = s[col == 0 ? "vinePink" : "vineWhite"]; var lf = s["vineLeaf"]; if (lip) m.Card(R(0, 1) < 0.5f ? fl[g.Next(3)] : lf[g.Next(2)], q[1] + ou * 1.5f + Up * R(-1f, 3f), (ou + Up).normalized, hue * 1.04f, 1f, Wd(0.05f), 1, g.Next(2) == 0, 2.5f); for (int i = 3; i < n; i++) if (R(0, 1) < 0.10f) m.Card(fl[g.Next(3)], q[i] + ou * 2f + t * R(-4f, 4f), nn, hue, 0.95f, Wd(i / (n - 1f)), 1, g.Next(2) == 0, 2f);
            }
            /// <summary>大きく育てた木の決まり（段2 その6）：幹の太さ・ゆれは背丈に合わせ、光の点（枝先の数）は、葉の広がりの面に合わせて増やす。葉の房の大きさと間は、変えない（房の数が増える）。</summary>
            static TreeRule Big(TreeRule k) { float s = k.height / 85f; k.trunk *= s; k.light = Mathf.RoundToInt(k.light * s * s); k.swayTree *= k.height / 100f; k.reach *= Mathf.Max(1f, s * 1.1f); /* 枝先が、光の点に届くように */ return k; }
            public MixMesh Tree(Row e) { float H = e.a * Per; return e.name == "針葉樹" ? PlantMix.Conifer(s, H, e.seed, cap: 14f, taper: 1.05f, full: true) : e.name == "花の咲く木" ? PlantMix.Tree(s, Big(TreeRule.Blossom(H)), e.seed, PlantMix.For(1)) : e.name == "広葉樹" ? PlantMix.Tree(s, Big(TreeRule.Broad(H)), e.seed, PlantMix.For(0)) : PlantMix.Tree(s, TreeRule.Shrub(H), e.seed, PlantMix.For(3)); }
        }

        /// <summary>草地の地面：草の面を、升目（24ドット）で切り分けた、1枚の絵の面（試し6b と同じ絵・同じ色のむら）。絵の縦を、画面の奥の向きにそろえる。試し6b と違い、前の草の面に重ねず、入れ替える（高さは、もとの面のまま）。</summary>
        internal static MixMesh Ground(IEnumerable<(Vector3 a, Vector3 b, Vector3 c)> tris, Vector2[] trunks)
        {
            const float C = 24f * D, Fine = 3f * D; bool dig = CapeStream.On; /* 段1 その3d：沢の近くの升目だけ、3ドットに細かく分けて、溝の分だけ下げる */ Vector2 Pl(Vector3 q) => new Vector2(Vector3.Dot(q, P.R), Vector3.Dot(q, P.F)) / P.S; float Dg(Vector2 q) => CapeStream.Dig(q); var o = new MixMesh(); int At(Vector3 q, Vector3 n) { float r = Vector3.Dot(q, P.R), f = Vector3.Dot(q, P.F); var at = new Vector2(r, f) / P.S; return o.V(q / D, n, PlantMix.Tone(at), PlantTrial6.Under(trunks, at), r * 0.5f, f * 0.5f, 0, 0, default, default, 7); }
            foreach (var (p0, p1, p2) in tris)
            {
                var n = Vector3.Cross(p1 - p0, p2 - p0).normalized; var a = new List<Vector3> { p0, p1, p2 }; if (n.sqrMagnitude < 0.5f) continue; List<Vector3> Cut(List<Vector3> s, Func<Vector3, float> f) { var r = new List<Vector3>(); for (int k = 0; k < s.Count; k++) { Vector3 b = s[k], c = s[(k + 1) % s.Count]; float fb = f(b), fc = f(c); if (fb >= 0) r.Add(b); if (fb >= 0 != fc >= 0) r.Add(Vector3.Lerp(b, c, fb / (fb - fc))); } return r; }
                int x0 = Mathf.FloorToInt(a.Min(q => q.x) / C), x1 = Mathf.FloorToInt(a.Max(q => q.x) / C), z0 = Mathf.FloorToInt(a.Min(q => q.z) / C), z1 = Mathf.FloorToInt(a.Max(q => q.z) / C); for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { var s = Cut(Cut(Cut(Cut(a, q => q.x - x * C), q => (x + 1) * C - q.x), q => q.z - z * C), q => (z + 1) * C - q.z); if (s.Count < 3) continue; if (dig && n.y > 0.7f && Mathf.Abs(s[0].y / D - P.Mid) < 3f && CapeStream.Close(Pl(new Vector3((x + 0.5f) * C, 0f, (z + 0.5f) * C)), 20f))
                    {
                        for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { float ax = x * C + i * Fine, az = z * C + j * Fine; var u = Cut(Cut(Cut(Cut(s, q => q.x - ax), q => ax + Fine - q.x), q => q.z - az), q => az + Fine - q.z); if (u.Count < 3) continue; int g0 = -1; foreach (var q in u) { var pl = Pl(q); const float e = 1.5f / Per; float d0 = Dg(pl), dx = (Dg(pl + new Vector2(e, 0)) - Dg(pl - new Vector2(e, 0))) / 3f, dy = (Dg(pl + new Vector2(0, e)) - Dg(pl - new Vector2(0, e))) / 3f; int id = At(q - Vector3.up * (d0 * D), (n + P.R * dx + P.F * dy).normalized); if (g0 < 0) g0 = id; } for (int k = 1; k + 1 < u.Count; k++) o.T(g0, g0 + k, g0 + k + 1); } continue;
                    }
                    int f0 = -1; foreach (var q in s) { int id = At(q, n); if (f0 < 0) f0 = id; } for (int k = 1; k + 1 < s.Count; k++) o.T(f0, f0 + k, f0 + k + 1); }
            }
            return o;
        }

        /// <summary>材質：草木（試し6b の A の絵）と、草地の地面。値は、試し6b と同じ（PlantMixScene）。試し6b の見本の材質は使わず、岬の物を別に持つ。</summary>
        public static Material Mat(bool ground)
        {
            string p = $"{CapeBuilder.MatFolder}/M_Cape_{(ground ? "Ground" : "Plant")}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); var sh = Shader.Find("PixelCity/PlantMix") ?? throw new InvalidOperationException("シェーダーがない"); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PlantMixScene.Tex + (ground ? "/ground_grass_cape_t6b.png" : "/tree_clump_cape_t6b_a.png")) ?? throw new InvalidOperationException("絵がない"));
            m.SetFloat("_AoKeep", PlantMixScene.AoKeep); m.SetFloat("_Ground", ground ? 1f : 0f); if (ground) { m.EnableKeyword("_GROUND"); m.SetFloat("_WaveLight", PlantMixScene.GroundWave); m.SetColor("_BaseColor", PlantMixScene.GroundTint); } else m.DisableKeyword("_GROUND"); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>段1 その2c：アーチと海の岩の、芝・草花の株・垂れる草・つる。行は、同じ表（Cape_Plants.txt）の「アーチ・」「アーチの上の縁」「海の岩・」。表に行がないとき（と remake のとき）は、plan の行を足して、書く。</summary>
        public static string PutRocks(Func<string, Transform> root, List<(Vector3 a, Vector3 b, Vector3 c)> turf, IEnumerable<Mesh> rock, Func<List<Row>> plan, bool remake, Action<string, int> count)
        {
            var rows = Read(); if (remake || !rows.Any(e => CapeRocks.Own(e.name))) { rows.RemoveAll(e => CapeRocks.Own(e.name)); rows.AddRange(plan()); string tb = Text(rows); if (File.ReadAllText(TablePath) != tb) { File.WriteAllText(TablePath, tb); AssetDatabase.ImportAsset(TablePath); } rows = Read(); }
            using var pr = new Probe(rock); var k = new Maker { pr = pr, stand = new Row[0], sea = true }; var m = new MixMesh(); var own = rows.Where(e => CapeRocks.Own(e.name)).ToArray(); foreach (var e in own) if (e.kind == "つる") k.Vine(m, e, new CapeChain[0]); else if (e.kind == "棚の垂れる草") k.LedgeHang(m, e); else if (e.kind == "棚の株") k.LedgeStock(m, e);
            void New(string name, Mesh s, Material mat, bool shadow) { var g = new GameObject(name); g.transform.SetParent(root("草と花"), false); g.AddComponent<MeshFilter>().sharedMesh = s; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            var gd = Ground(turf, new Vector2[0]); New("アーチと岩の上の芝" + GroundName, gd.Save($"{CapeBuilder.Folder}/A_岩の芝_Mesh.asset"), Mat(true), false); New("アーチと岩の草木", m.Save($"{CapeBuilder.Folder}/A_岩の草木_Mesh.asset"), Mat(false), true); foreach (var q in own.GroupBy(e => "岩の" + e.kind)) count(q.Key, q.Count());
            return $"\nアーチと岩の草木：{string.Join("、", own.GroupBy(e => e.kind).Select(q => $"{q.Key} {q.Count()}"))}（つる {k.vines}本、長さ {(k.vineLen.Count > 0 ? $"{k.vineLen.Min():F0}〜{k.vineLen.Max():F0}" : "なし")}ドット）、三角形 芝 {gd.Triangles}・草木 {m.Triangles}\n";
        }

        /// <summary>段1 その3b：ほかの物のまわりの草木（滝）。own の行を、同じ表から読む。表に行がないときは、plan の行を足して、書く。</summary>
        public static string PutExtra(Func<string, Transform> root, string name, Func<string, bool> mine, Func<List<Row>> plan, IEnumerable<Mesh> rock, Action<string, int> count, Func<Row, bool> use = null)
        {
            var rows = Read(); if (Replan || !rows.Any(e => mine(e.name))) { rows.RemoveAll(e => mine(e.name)); rows.AddRange(plan()); string tb = Text(rows); if (File.ReadAllText(TablePath) != tb) { File.WriteAllText(TablePath, tb); AssetDatabase.ImportAsset(TablePath); } rows = Read(); }
            using var pr = new Probe(rock); var k = new Maker { pr = pr, stand = new Row[0], sea = true }; var m = new MixMesh(); var own = rows.Where(e => mine(e.name) && (use == null || use(e))).ToArray(); foreach (var e in own) if (e.kind == "棚の垂れる草") k.LedgeHang(m, e); else if (e.kind == "棚の株") k.LedgeStock(m, e);
            var g = new GameObject(name); g.transform.SetParent(root("草と花"), false); g.AddComponent<MeshFilter>().sharedMesh = m.Save($"{CapeBuilder.Folder}/A_{name}_Mesh.asset"); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(false); r.shadowCastingMode = ShadowCastingMode.On; count(name, own.Length); return $"\n{name}：{own.Length}行、三角形 {m.Triangles}";
        }

        /// <summary>段1 その3d：沢の上と岸にかかる低木を、表の行はそのままに、沢から離れる向きへ動かす。</summary>
        static string Aside(List<Row> rows) { string s = ""; foreach (var e in rows.Where(e => e.kind == "低木" && e.y == P.Mid)) { var was = e.Q; float need = e.a * 0.62f + 0.36f; for (int i = 0; i < 60 && CapeStream.Shore(e.Q) < need; i++) { var l = CapeStream.Now; float x = l.Near(e.Q, out float at); var d = l.Dir(at); e.r += Mathf.Sign(x) * d.y * 0.02f; e.f -= Mathf.Sign(x) * d.x * 0.02f; } if (was != e.Q) s += $"\n沢の岸にかかる低木を、{was.ToString("F2")} → {e.Q.ToString("F2")} へ動かした"; } return s; }

        /// <summary>道の縁（after なら、踏み跡の縁も）から 0.3P 以内に、株が1つでもある、草花の群れの数。</summary>
        static string Near(List<Row> rows, Land land, bool after) { var keep = land.tread; if (!after) land.tread = null; var k = new Maker { land = land, stand = rows.Where(e => e.kind == "木" || e.kind == "低木" && !e.name.StartsWith("崖")).ToArray(), roots = new List<Vector2>() }; int n = 0, all = 0; foreach (var e in rows.Where(e => e.kind == "草花の群れ" && (e.y == P.Up || e.y == P.Mid))) { k.roots.Clear(); k.Group(new MixMesh(), e); all++; if (k.roots.Any(q => land.Edge(q, e.Top) < 0.30f)) n++; } land.tread = keep; return $"道の縁から 0.3P 以内に株がある、草花の群れ {n}／{all}"; }

        /// <summary>シーンに置く。turf＝崖の岩の上の、草の面（崖の形から外してある。同じ場所に、草地の地面の絵で張る）。</summary>
        public static string Put(Func<string, Transform> root, CapeRelief.Set set, List<CapeRelief.Plant> cliff, List<(Vector3 a, Vector3 b, Vector3 c)> turf, IEnumerable<Mesh> rock, Action<string, int> count)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); IEnumerable<(Vector3, Vector3, Vector3)> Poly(Vector2[] p, float y) => P.Tris(p).Select(t => { Vector3 a = P.W(p[t.a], y), b = P.W(p[t.b], y), c = P.W(p[t.c], y); return Vector3.Cross(b - a, c - a).y >= 0 ? (a, b, c) : (a, c, b); }); GameObject New(string group, string name, Mesh m, Material mat, bool shadow) { var g = new GameObject(name); g.transform.SetParent(root(group), false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            var land = new Land(set.upLawn, set.midLawn); var plane = new Mesh { indexFormat = IndexFormat.UInt32 }; { var v = Poly(set.upLawn, P.Up).Concat(Poly(set.midLawn, P.Mid)).Concat(turf).SelectMany(t => new[] { t.Item1, t.Item2, t.Item3 }).ToArray(); plane.vertices = v; plane.triangles = Enumerable.Range(0, v.Length).ToArray(); }
            using var pr = new Probe(rock.Append(plane)); UnityEngine.Object.DestroyImmediate(plane); land.Use(pr); string log = ""; if (CapeTread.On) land.tread = CapeTread.Plan(); if (Replan || !File.Exists(TablePath)) { Replan = false; var made = Plan(set, cliff, land, out string pl); log += pl; string tb = Text(made); if (!File.Exists(TablePath) || File.ReadAllText(TablePath) != tb) { File.WriteAllText(TablePath, tb); AssetDatabase.ImportAsset(TablePath); } }
            var rows = Read(); if (CapeStream.On) log += Aside(rows); if (land.tread != null) { log += "\n踏み跡の前：" + Near(rows, land, false); log += CapeTread.Thin(rows, land); log += "\n踏み跡の後：" + Near(rows, land, true); } var k = new Maker { land = land, pr = pr, stand = rows.Where(e => e.kind == "木" || e.kind == "低木" && !e.name.StartsWith("崖")).ToArray() }; var mat = Mat(false); var gm = Mat(true); string F(string n) => $"{CapeBuilder.Folder}/A_{n}_Mesh.asset"; int tri = 0;
            // 木と低木：1本ずつ
            int no = 0; foreach (var e in rows.Where(e => e.kind == "木" || e.kind == "低木")) { var m = k.Tree(e); no++; string n = $"{e.kind}_{no:00}"; New(e.kind, $"{e.name} A {no:00}", m.Save(F(n)), mat, true).transform.position = P.W(e.Q, e.y); tri += m.Triangles; count(e.name.StartsWith("崖") ? "崖の低木" : e.name, 1); }
            // 草地の地面・草・株・縁と棚：段ごとに1つ
            var lips = new[] { new Lip(set.up), new Lip(set.mid) }; var chains = new[] { set.up, set.mid }; foreach (bool t in new[] { true, false })
            {
                string nm = t ? "上の段" : "中の段"; float y = t ? P.Up : P.Mid; var feet = k.stand.Where(e => e.y == y).Select(e => e.Q).ToArray(); var gd = Ground(Poly(t ? set.upLawn : set.midLawn, y), feet); New(CapeBuilder.WalkRoot, nm + GroundName, gd.Save(F(nm + "_草地の地面")), gm, false); MixMesh grass = new MixMesh(), bloom = new MixMesh(), rim = new MixMesh();
                foreach (var e in rows.Where(e => e.y == y && e.kind == "草の群れ")) k.Patch(grass, e); foreach (var e in rows.Where(e => e.y == y && e.kind == "草花の群れ")) k.Group(bloom, e); bool Mine(Row e) => e.name.StartsWith(nm) || e.name == "束" && e.y == y; foreach (var e in rows.Where(e => e.kind == "縁の束" && Mine(e))) k.Bunch(rim, e, lips[t ? 0 : 1]); foreach (var e in rows.Where(e => e.kind == "つる" && Mine(e))) k.Vine(rim, e, chains); foreach (var e in rows.Where(e => e.kind == "棚の垂れる草" && Mine(e))) k.LedgeHang(rim, e); foreach (var e in rows.Where(e => e.kind == "棚の株" && Mine(e))) k.LedgeStock(rim, e);
                New("草と花", $"草（{nm}）", grass.Save(F(nm + "_草")), mat, false); New("草と花", $"草花の株（{nm}）", bloom.Save(F(nm + "_草花")), mat, false); New("草と花", $"崖の縁と棚の草木（{nm}）", rim.Save(F(nm + "_縁と棚")), mat, true); tri += gd.Triangles + grass.Triangles + bloom.Triangles + rim.Triangles; log += $"\n{nm}：三角形 地面 {gd.Triangles}・草 {grass.Triangles}・株 {bloom.Triangles}・縁と棚 {rim.Triangles}";
            }
            if (land.tread != null) log += CapeTread.Put(land, root);
            if (turf.Count > 0) { var gt = Ground(turf, new Vector2[0]); New("草と花", "崖の岩の上の芝" + GroundName, gt.Save(F("崖の芝")), gm, false); tri += gt.Triangles; }
            foreach (var (n, c) in new[] { ("草の群れ", "草の群れ"), ("草花の群れ", "草花の群れ"), ("縁の束", "縁の束"), ("棚の株", "棚の株"), ("棚の垂れる草", "棚の垂れる草") }) count(c, rows.Count(e => e.kind == n && !CapeRocks.Own(e.name))); count("草の株（草の群れの中）", k.tufts); count("草花の株（群れの中）", k.stocks); count("垂れる草", k.hang); count("つる", k.vines); k.vineLen.Sort(); float V(float q) => k.vineLen[(int)((k.vineLen.Count - 1) * q)];
            return $"{log}\nつるの長さ（ドット）：10% {V(.1f):F0}・真ん中 {V(.5f):F0}・90% {V(.9f):F0}・最大 {V(1f):F0}。草木の三角形 {tri}（{sw.Elapsed.TotalSeconds:F1}秒）\n";
        }
    }
}
