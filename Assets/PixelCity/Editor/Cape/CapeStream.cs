using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3d 滝の直し）：滝の水の出どころ。上の崖の足もとの泉 → 中の段を流れる沢 → 落ち口。滝の形 2（CapeFall.Ver＝2）のときだけ作る。
    /// 1. Plan：岬の高さの地図に雨を降らせ、低い方へ流して、通った水の量を足す（累積流量）。上の崖から中の段へ、いちばん水が集まって下りる所を、泉の候補にする。そこから落ち口まで、家の場所・道・階段の前をよけて、水が流れる道を求め、なめらかにする。答えは、表（Cape_Stream.txt）に書く。
    /// 2. Put：表だけを読んで、溝・底・水の面・土の岸・岩・渡る石・泉・草木を作る。
    /// - 地形は固定の決まりの、例外（指示の第2節）：中の段の草地に、沢の浅い溝だけを彫る（Dig）。落ち口では、崖の上の縁を、溝の幅だけ切り欠く（Notch。元の崖の形のファイルは、変えない）。
    /// - 沢の座標：x＝流れの右が正（ドット）、s＝泉からの道のり（ドット）。
    /// </summary>
    public static class CapeStream
    {
        const float D = P.D, Per = P.Person, C = 0.05f, X0 = -13.5f, Y0 = -3.5f; const int NX = 430, NY = 214;
        public const string TablePath = CapeBuilder.Folder + "/Cape_Stream.txt", Group = "沢", RockName = "沢の岩";
        /// <summary>これから作る形か（CapeBuilder が、始めに決める）。</summary>
        public static bool On => CapeFall.On && CapeFall.Ver == 2;
        /// <summary>開いているシーンに、沢があるか。</summary>
        public static bool Here => GameObject.Find(Group) != null;
        /// <summary>次に作るとき、沢の道を、計算し直す。</summary>
        public static bool Replan;

        // ================= 数字 =================
        /// <summary>幅の半分（ドット）：泉のそば、落ち口の手前。水の面の下り（ドット。段差を入れる）、段差の数と1つの高さ、水の深さ（上流・下流）。</summary>
        const float Half0 = 6.8f, Half1 = 11.5f, Fall0 = 0.8f, Slope = 0.8f, StepH = 1.4f, Deep0 = 2.2f, Deep1 = 3.0f; static readonly float[] StepAt = { 0.24f, 0.50f, 0.86f };
        /// <summary>渡る石：沢に沿った長さの半分（ドット）と、上の面の高さ。</summary>
        public const float SlabHalf = 14f, SlabY = P.Mid + 1.6f;
        /// <summary>落ち口の、水の面の高さ。</summary>
        public const float LipY = P.Mid - Fall0 - Slope - StepH * 3f;

        // ================= 線 =================
        public sealed class Line
        {
            public Vector2[] p; public float[] s, half, surf, bed; public Vector2 spring, face; public float area, cross; public float Length => s[s.Length - 1];
            /// <summary>いちばん近い所：返り値＝横のずれ（ドット。右が正）、at＝道のり。</summary>
            public float Near(Vector2 q, out float at) { float best = 1e9f, x = 0f; at = 0f; for (int i = 0; i + 1 < p.Length; i++) { Vector2 e = p[i + 1] - p[i], d = q - p[i]; float t = Mathf.Clamp01(Vector2.Dot(d, e) / e.sqrMagnitude), m = (d - e * t).sqrMagnitude; if (m < best) { best = m; at = Mathf.Lerp(s[i], s[i + 1], t); x = Mathf.Sign(e.y * d.x - e.x * d.y); } } return x * Mathf.Sqrt(best) * Per; }
            int K(float at, out float t) { int k = Array.BinarySearch(s, at); if (k < 0) k = ~k - 1; k = Mathf.Clamp(k, 0, s.Length - 2); t = Mathf.Clamp01(Mathf.InverseLerp(s[k], s[k + 1], at)); return k; }
            public float Read(float[] v, float at) { int k = K(at, out float t); return Mathf.Lerp(v[k], v[k + 1], t); }
            public Vector2 At(float at, float x = 0f) { int k = K(at, out float t); var e = Dir(at); return Vector2.Lerp(p[k], p[k + 1], t) + new Vector2(e.y, -e.x) * (x / Per); }
            public Vector2 Dir(float at) { Vector2 A(float v) { int k = K(v, out float t); return Vector2.Lerp(p[k], p[k + 1], t); } return (A(Mathf.Min(Length, at + 5f)) - A(Mathf.Max(0f, at - 5f))).normalized; }
            /// <summary>水の面の高さ（段差は、3ドットの間で落ちる）。</summary>
            public float Surf(float at) => Level(at / Length, Length); 
        }
        static float Sm(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static float Level(float u, float len) { float y = P.Mid - Fall0 - Slope * u; foreach (float k in StepAt) y -= StepH * Mathf.Clamp01((u - k) * len / 3f); return y; }
        static float HalfAt(float u, float len) => Mathf.Lerp(Mathf.Lerp(Half0, Half1, Sm(0f, 0.9f, u)) + 0.9f * Mathf.Sin(u * len * 0.11f + 1f) * Sm(0f, 0.1f, u) * (1f - Sm(0.8f, 0.95f, u)), CapeFall.LipHalf, Sm(0.88f, 1f, u));
        static float BedAt(float u, float len) { float d = Mathf.Lerp(Deep0, Deep1, u); foreach (float k in StepAt) { float x = (u - k) * len; d += 0.9f * Sm(1f, 5f, x) * (1f - Sm(10f, 24f, x)); } return Level(u, len) - d; }

        static Line _line; static string _from;
        public static Line Now { get { string t = File.Exists(TablePath) ? File.ReadAllText(TablePath) : null; if (t == null) throw new InvalidOperationException("沢の表がない：" + TablePath); if (_line == null || _from != t) { _line = Parse(t); _from = t; } return _line; } }
        static Line Parse(string text)
        {
            float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); var o = new Line(); var l = text.Split('\n').Where(q => q.Length > 0 && q[0] != '#').Select(q => q.Trim().Split('\t')).ToArray(); var h = l.First(q => q[0] == "泉"); o.spring = new Vector2(F(h[1]), F(h[2])); o.face = new Vector2(F(h[3]), F(h[4])); o.area = F(h[5]); o.cross = F(l.First(q => q[0] == "渡る所")[1]); o.p = l.Where(q => q[0] == "沢").Select(q => new Vector2(F(q[1]), F(q[2]))).ToArray(); int n = o.p.Length; o.s = new float[n]; for (int i = 1; i < n; i++) o.s[i] = o.s[i - 1] + (o.p[i] - o.p[i - 1]).magnitude * Per; float len = o.Length; o.half = o.s.Select(s => HalfAt(s / len, len)).ToArray(); o.surf = o.s.Select(s => Level(s / len, len)).ToArray(); o.bed = o.s.Select(s => BedAt(s / len, len)).ToArray(); return o;
        }

        // ================= 1. 水が集まる所の計算 =================
        /// <summary>絵にするとき用：高さ、通る水の量（岬の全体／中の段だけ）、求めた道、なめらかにした道。</summary>
        public static float[] MapH, MapAll, MapMid; public static Vector2[] Raw, Carved; public static List<(Vector2 q, float area, string why)> Spots;
        public static Vector2 Cell(int i) => new Vector2(X0 + (i % NX + 0.5f) * C, Y0 + (i / NX + 0.5f) * C); static int Id(Vector2 q) => Mathf.Clamp(Mathf.FloorToInt((q.y - Y0) / C), 0, NY - 1) * NX + Mathf.Clamp(Mathf.FloorToInt((q.x - X0) / C), 0, NX - 1); public static Vector4 Grid => new Vector4(X0, Y0, C, NX);
        static IEnumerable<int> Next(int i) { int x = i % NX, y = i / NX; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if ((dx != 0 || dy != 0) && x + dx >= 0 && x + dx < NX && y + dy >= 0 && y + dy < NY) yield return i + dy * NX + dx; }
        static float Far(int i, int j) { int dx = Mathf.Abs(i % NX - j % NX), dy = Mathf.Abs(i / NX - j / NX); return dx + dy == 2 ? 1.41421f : 1f; }
        /// <summary>くぼみを埋めて、必ず出口へ流れる高さにし（低い縁から順に広げる）、いちばん急な向きへ流して、通った量を足す。</summary>
        static float[] Rain(float[] z, Func<int, bool> land, Func<int, bool> outlet, float[] rain, out int[] to)
        {
            int n = NX * NY; var f = Enumerable.Repeat(float.PositiveInfinity, n).ToArray(); var q = new SortedSet<(float, int)>(); for (int i = 0; i < n; i++) if (land(i) && outlet(i)) { f[i] = z[i]; q.Add((z[i], i)); }
            while (q.Count > 0) { var m = q.Min; q.Remove(m); int i = m.Item2; foreach (int j in Next(i)) if (land(j) && float.IsPositiveInfinity(f[j])) { f[j] = Mathf.Max(z[j], m.Item1 + 2e-3f); q.Add((f[j], j)); } }
            to = new int[n]; for (int i = 0; i < n; i++) { to[i] = -1; if (!land(i) || outlet(i) || float.IsPositiveInfinity(f[i])) continue; float best = 0f; foreach (int j in Next(i)) if (land(j)) { float d = (f[i] - f[j]) / Far(i, j); if (d > best) { best = d; to[i] = j; } } }
            var a = (float[])rain.Clone(); foreach (int i in Enumerable.Range(0, n).Where(i => !float.IsPositiveInfinity(f[i])).OrderByDescending(i => f[i])) if (to[i] >= 0) a[to[i]] += a[i]; return a;
        }
        static float[] Heights(IEnumerable<MeshFilter> fs, CapeRelief.Set set)
        {
            var h = Enumerable.Repeat(-999f, NX * NY).ToArray(); foreach (var f in fs) { var m = f.sharedMesh; var v = m.vertices.Select(p => { var w = f.transform.TransformPoint(p); return new Vector3((Vector3.Dot(w, P.R) / P.S - X0) / C, w.y / D, (Vector3.Dot(w, P.F) / P.S - Y0) / C); }).ToArray(); var t = m.triangles; for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float d = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z); if (Mathf.Abs(d) < 1e-6f) continue; int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(NX - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1), z0 = Mathf.Max(0, (int)Mathf.Min(a.z, Mathf.Min(b.z, c.z))), z1 = Mathf.Min(NY - 1, (int)Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + 1); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float qx = x + 0.5f, qz = z + 0.5f, u = ((qx - a.x) * (c.z - a.z) - (c.x - a.x) * (qz - a.z)) / d, w = ((b.x - a.x) * (qz - a.z) - (qx - a.x) * (b.z - a.z)) / d; if (u < 0 || w < 0 || u + w > 1) continue; int k = z * NX + x; h[k] = Mathf.Max(h[k], a.y + (b.y - a.y) * u + (c.y - a.y) * w); } } }
            for (int i = 0; i < h.Length; i++) { var q = Cell(i); if (P.Inside(set.midLawn, q)) h[i] = Mathf.Max(h[i], P.Mid); if (P.Inside(set.upLawn, q)) h[i] = Mathf.Max(h[i], P.Up); } return h;
        }
        /// <summary>沢を通さない所（家の場所・道・階段の前・踏み分け道）。more＝広げる量（P）。</summary>
        static bool Kept(Vector2 q, float more) => P.Keeps.Any(k => k.y == P.Mid && !k.name.EndsWith("滝の口") && k.In(q, more)) || P.MidPaths.Select((l, i) => P.LineDist(l, q) - (i == 0 ? P.MainPath : 13f) / Per).Min() < more;

        /// <summary>泉の場所と沢の道を、計算で求めて、表に書く。</summary>
        public static string Plan(IEnumerable<MeshFilter> cliff, CapeRelief.Set set)
        {
            int n = NX * NY; float N(Vector2 q, float size, float o) => Mathf.PerlinNoise(q.x / size + 40f + o, q.y / size + 40f + o * 1.7f) - 0.5f; var h = MapH = Heights(cliff, set); var one = Enumerable.Range(0, n).Select(i => h[i] > 14f ? C * C : 0f).ToArray(); var sb = new StringBuilder();
            // 岬の全体：草地には、わずかなでこぼこ（±2ドット）。海と砂浜・岸壁の高さより下が、出口
            var all = MapAll = Rain(h.Select((y, i) => y + 3.4f * N(Cell(i), 0.9f, 3f) + 1.4f * N(Cell(i), 0.33f, 11f)).ToArray(), i => h[i] > -500f, i => h[i] < 40f, one, out var to); bool Mid(int i) => Mathf.Abs(h[i] - P.Mid) < 3f && P.Inside(set.midLawn, Cell(i));
            var foot = Enumerable.Range(0, n).Where(i => to[i] >= 0 && h[i] > P.Mid + 7f && Mid(to[i])).OrderByDescending(i => all[i]).ToList(); var cand = new List<(Vector2 q, float a)>(); foreach (int i in foot) { var q = Cell(to[i]); if (cand.Count < 12 && cand.All(c => (c.q - q).magnitude > 0.25f)) cand.Add((q, all[i])); }
            // 沢が通れるます：中の段の上で、幅の半分＋1.5ドットの円が、崖・縁・通さない所に、かからない
            float need = (Half0 + 1.5f) / Per; int R = Mathf.CeilToInt(need / C); var ok = new bool[n]; for (int i = 0; i < n; i++) { if (!Mid(i) || Kept(Cell(i), (Half0 + 2f) / Per)) continue; bool good = true; int x = i % NX, y = i / NX; for (int dy = -R; dy <= R && good; dy++) for (int dx = -R; dx <= R && good; dx++) if ((dx * dx + dy * dy) * C * C <= need * need) { int j = (y + dy) * NX + x + dx; good = j >= 0 && j < n && Mid(j); } ok[i] = good; }
            Vector2 end = CapeFall.Q(0f, -34f); int goal = Id(end); if (!ok[goal]) sb.AppendLine("★落ち口の手前のますが、通れない所になっている"); var con = new bool[n]; { var q = new Queue<int>(); con[goal] = true; q.Enqueue(goal); while (q.Count > 0) { int i = q.Dequeue(); foreach (int j in Next(i)) if (ok[j] && !con[j]) { con[j] = true; q.Enqueue(j); } } }
            Spots = new List<(Vector2, float, string)>(); int start = -1; Vector2 spring = default; float area = 0f; foreach (var (q, a) in cand) { int at = Enumerable.Range(0, n).Where(i => con[i] && (Cell(i) - q).magnitude < 0.34f).OrderBy(i => (Cell(i) - q).sqrMagnitude).DefaultIfEmpty(-1).First(); string why = at < 0 ? "落ち口まで、通れる道がない（家の場所・道・階段の前か、狭いすき間）" : start < 0 ? "泉に選んだ" : "（選んだ所より、水が少ない）"; Spots.Add((q, a, why)); if (at >= 0 && start < 0) { start = at; spring = q; area = a; } } foreach (var (q, a, why) in Spots) sb.AppendLine($"  下り口 ({q.x:F2}, {q.y:F2})：集まる広さ {a:F2}P²　{why}"); if (start < 0) throw new InvalidOperationException("泉の場所が決まらない\n" + sb);
            // 中の段の中の道：落ち口へ向かって、わずかに傾けた面（1P で 3ドット。でこぼこ ±1.5）に、泉の水と雨を流す
            var up = (spring - end).normalized; var z2 = Enumerable.Range(0, n).Select(i => { var q = Cell(i); return P.Mid + 3f * Vector2.Dot(q - end, up) + 3.0f * N(q, 0.75f, 23f); }).ToArray(); var r2 = Enumerable.Range(0, n).Select(i => ok[i] ? C * C : 0f).ToArray(); r2[start] += area; MapMid = Rain(z2, i => ok[i], i => i == goal, r2, out var to2); var raw = new List<Vector2> { spring }; for (int i = start, k = 0; i >= 0 && k < 2000; i = to2[i], k++) raw.Add(Cell(i)); Raw = raw.ToArray();
            // なめらかにする：両端を止めて、となりとの平均を、くり返す
            var l = Even(raw, 4f); l.AddRange(new[] { -22f, -12f, -4f, 3f }.Select(z => CapeFall.Q(0f, z))); for (int k = 0; k < 60; k++) { var o = l.ToArray(); for (int i = 1; i + 3 < l.Count; i++) { var m = (o[i - 1] + o[i] * 2f + o[i + 1]) * 0.25f; float clear = HalfAt(i / (l.Count - 1f), 215f) / Per + 0.03f; /* 空けておく所に近づいたら、離れる向きへ押しもどす */ for (int j = 0; j < 12 && Kept(m, clear); j++) { Vector2 aw = Vector2.zero; for (int a = 0; a < 16; a++) { var e = new Vector2(Mathf.Cos(a * 0.3927f), Mathf.Sin(a * 0.3927f)); if (!Kept(m + e * 0.10f, clear)) aw += e; } if (aw.sqrMagnitude < 1e-4f) break; m += aw.normalized * 0.01f; } l[i] = m; } } l = Even(l, 4f); Carved = l.ToArray(); float off = raw.Skip(1).Max(q => P.LineDist(l, q)), len = 0f; for (int i = 1; i < l.Count; i++) len += (l[i] - l[i - 1]).magnitude * Per;
            float gap = 9f, wall = 9f; for (int i = 0; i < l.Count; i++) { float u = i / (l.Count - 1f), hw = HalfAt(u, len) / Per; for (float m = 0f; m < 0.6f; m += 0.01f) if (Kept(l[i], m)) { gap = Mathf.Min(gap, m - hw); break; } }
            var mean = Vector2.zero; int c0 = 0; for (int i = 0; i < n; i++) if (h[i] > P.Mid + 30f && (Cell(i) - spring).magnitude < 0.5f) { mean += Cell(i); c0++; } var face = c0 > 0 ? (spring - mean / c0).normalized : new Vector2(0.9f, -0.4f);
            // 渡る所：道の左の端に、いちばん近い所（段差と、落ち口の近くは、さける）
            float cross = 0f, bd = 1e9f; { float s = 0f; for (int i = 1; i < l.Count; i++) { s += (l[i] - l[i - 1]).magnitude * Per; if (s < len * 0.3f || s > len - 46f || StepAt.Any(k => s > k * len - SlabHalf - 5f && s < k * len + SlabHalf + 12f)) continue; float d = (l[i] - P.MidPaths[0][0]).magnitude; if (d < bd) { bd = d; cross = s; } } }
            string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture); var t = new StringBuilder("# 岬の沢の表（2026-12-30。Phase 4 段1 その3d）。水が集まる所の計算（CapeStream.Plan）の答え。この表から、形を作る。r・f＝割り付けの右と奥（P）\n# 泉：r、f、崖から外への向き、集まる広さ（P²）／渡る所：泉からの道のり（ドット）／沢：泉から落ち口までの点（およそ 4ドットごと）\n"); t.Append($"泉\t{F(spring.x)}\t{F(spring.y)}\t{F(face.x)}\t{F(face.y)}\t{F(area)}\n渡る所\t{F(cross)}\n"); foreach (var q in l) t.Append($"沢\t{F(q.x)}\t{F(q.y)}\n"); if (!File.Exists(TablePath) || File.ReadAllText(TablePath) != t.ToString()) { File.WriteAllText(TablePath, t.ToString()); AssetDatabase.ImportAsset(TablePath); }
            return $"\n沢の道の計算：ます {C}P、岬に降らせた広さ {one.Sum():F0}P²\n{sb}  求めた道と、彫る道のずれ：いちばん大きい所 {off:F2}P。通さない所（家・道・階段の前）までのすき間：いちばん狭い所 {(gap > 8f ? "0.6 より広い" : gap.ToString("F2") + "P")}、長さ {len / Per:F2}P\n";
        }
        static List<Vector2> Even(IList<Vector2> p, float step) { var o = new List<Vector2> { p[0] }; float rest = step; for (int i = 0; i + 1 < p.Count; i++) { float l = (p[i + 1] - p[i]).magnitude * Per, at = 0f; while (l - at >= rest) { at += rest; o.Add(Vector2.Lerp(p[i], p[i + 1], at / l)); rest = step; } rest -= l - at; } if ((o[o.Count - 1] - p[p.Count - 1]).magnitude * Per > 0.5f) o.Add(p[p.Count - 1]); return o; }

        // ================= 溝 =================
        static float Bank(float w) => 3f + w * 0.9f;
        /// <summary>草地から下がる量（ドット）。溝の外は 0。</summary>
        public static float Dig(Vector2 q) { var l = Now; float d = Mathf.Abs(l.Near(q, out float s)); return DigAt(l, d, s); }
        static float DigAt(Line l, float d, float s) { float hw = l.Read(l.half, s), w = P.Mid - l.Surf(s), full = P.Mid - l.Read(l.bed, s); return d < hw * 0.55f ? full : d < hw ? Mathf.Lerp(full, w, Sm(hw * 0.55f, hw, d)) : w * (1f - Sm(hw, hw + Bank(w), d)); }
        /// <summary>溝の近くか（margin ドット外まで）。</summary>
        public static bool Close(Vector2 q, float margin) { var l = Now; float d = Mathf.Abs(l.Near(q, out float s)); return d < l.Read(l.half, s) + Bank(P.Mid - l.Surf(s)) + margin; }
        /// <summary>水ぎわから外への距離（P。水の中は負）。</summary>
        public static float Shore(Vector2 q) { var l = Now; float d = Mathf.Abs(l.Near(q, out float s)); return (d - l.Read(l.half, s)) / Per; }
        public static bool OnSlab(Vector2 q) { var l = Now; float x = Mathf.Abs(l.Near(q, out float s)); return Mathf.Abs(s - l.cross) < SlabHalf && x < l.Read(l.half, s) + 9f; }
        /// <summary>人が入れない、沢の水の中（渡る石の上は、のぞく）。</summary>
        public static bool InWater(Vector2 q) => Shore(q) < 0.01f && !OnSlab(q);
        /// <summary>乾いた草と草花を、置かない所（水ぎわから 0.34P まで。渡る石の、前と後ろ）。</summary>
        public static bool NoDry(Vector2 q) { if (Shore(q) < 0.34f) return true; var l = Now; float x = Mathf.Abs(l.Near(q, out float s)); return Mathf.Abs(s - l.cross) < SlabHalf && x < l.Read(l.half, s) + 34f; }

        /// <summary>落ち口：崖の上の縁を、溝の幅だけ切り欠いた、写しの形にする（元の形のファイルは、そのまま）。</summary>
        public static string Notch(MeshFilter f)
        {
            float xw = CapeFall.LipHalf + 0.6f, yb = (Now.bed[Now.bed.Length - 1] - 1.2f) * D; var src = f.sharedMesh; var v = src.vertices.ToList(); var nn = src.normals.ToList(); var uv = src.uv.ToList(); int cut = 0; var o = new Mesh { name = "中の段の崖_沢_Mesh", indexFormat = IndexFormat.UInt32 }; var subs = new List<List<int>>(); float X(Vector3 p) => CapeFall.Local(CapeSea.Plan(p)).x;
            for (int k = 0; k < src.subMeshCount; k++)
            {
                var t = src.GetTriangles(k); var r = new List<int>(); subs.Add(r); for (int i = 0; i < t.Length; i += 3)
                {
                    var tri = new List<int> { t[i], t[i + 1], t[i + 2] }; var q = CapeFall.Local(CapeSea.Plan((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f)); if (tri.All(a => v[a].y <= yb) || q.y < -45f || q.y > 45f || tri.All(a => X(v[a]) > xw) || tri.All(a => X(v[a]) < -xw)) { r.AddRange(tri); continue; }
                    cut++; int Mix(int a, int b, float w) { v.Add(Vector3.Lerp(v[a], v[b], w)); nn.Add(Vector3.Lerp(nn[a], nn[b], w).normalized); uv.Add(Vector2.Lerp(uv[a], uv[b], w)); return v.Count - 1; } (List<int> a, List<int> b) Split(List<int> p, Func<Vector3, float> g) { var a = new List<int>(); var b = new List<int>(); for (int j = 0; j < p.Count; j++) { int m = p[j], w = p[(j + 1) % p.Count]; float gm = g(v[m]), gw = g(v[w]); if (gm >= 0f) a.Add(m); else b.Add(m); if (gm >= 0f != gw >= 0f) { int c = Mix(m, w, gm / (gm - gw)); a.Add(c); b.Add(c); } } return (a, b); } void Out(List<int> p) { for (int j = 1; j + 1 < p.Count; j++) { r.Add(p[0]); r.Add(p[j]); r.Add(p[j + 1]); } }
                    var (right, rest) = Split(tri, p => X(p) - xw); Out(right); if (rest.Count < 3) continue; var (left, mid) = Split(rest, p => -xw - X(p)); Out(left); if (mid.Count < 3) continue; Out(Split(mid, p => yb - p.y).a);
                }
            }
            string path = $"{CapeBuilder.Folder}/中の段の崖_沢_Mesh.asset"; var m2 = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m2 == null; if (fresh) m2 = o; m2.Clear(); m2.indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; m2.SetVertices(v); m2.SetNormals(nn); m2.SetUVs(0, uv); m2.subMeshCount = subs.Count; for (int k = 0; k < subs.Count; k++) m2.SetTriangles(subs[k], k); m2.RecalculateBounds(); m2.RecalculateTangents(); if (fresh) AssetDatabase.CreateAsset(m2, path); else { EditorUtility.SetDirty(m2); UnityEngine.Object.DestroyImmediate(o); } f.sharedMesh = m2; return $"落ち口の切り欠き：崖の面 {cut} を切り直した（幅 {xw * 2f:F1}ドット、草地から {P.Mid - yb / D:F1}ドット下まで）";
        }

        // ================= 形 =================
        static Vector3 W3(Line l, float s, float x, float y) => P.W(l.At(s, x), y);
        /// <summary>底：小石と砂（海の底の絵）。w＝−10−厚み は、海の面とは別の高さの水の中（CapeSea）。落ち口の先まで続け、崖の切り口を隠す。</summary>
        static void Bed(CapeFall.Sh sh, Line l)
        {
            var rows = new List<int[]>(); float[] k = { -1.25f, -1f, -0.78f, -0.5f, 0f, 0.5f, 0.78f, 1f, 1.25f }; void Row(float s, Func<float, float, Vector3> at, float deepK) { float hw = l.Read(l.half, s), surf = l.Surf(s); rows.Add(k.Select(a => { float x = a * hw, y = P.Mid - DigAt(l, Mathf.Abs(x), s) + 0.8f; var p = at(x, y); float rock = 0.30f + 0.55f * Mathf.PerlinNoise(p.x * 5f + 7f, p.z * 5f + 3f); return sh.Add(p, Vector3.up, new Vector4(p.x, p.z + (s > l.Length - 1f ? -p.y : 0f), rock, -10f - Mathf.Max(0f, surf - y) * 1.7f * deepK / Per)); }).ToArray()); }
            for (float s = -l.Read(l.half, 0f) * 0.9f; s < l.Length; s += s < 0f ? 3f : 4.5f) { float a = s; Row(Mathf.Max(0f, s), (x, y) => a < 0f ? P.W(l.At(0f, x) + l.Dir(0f) * (a / Per), y) : W3(l, a, x, y), 1f); } foreach (var (z, dn) in new[] { (3.5f, 0f), (5.4f, 1.5f), (6.6f, 5f), (7f, 16f) }) Row(l.Length, (x, y) => CapeFall.W(-x, z, y - dn), 0.7f); /* 流れの右は、滝の座標の左 */
            for (int i = 0; i + 1 < rows.Count; i++) for (int j = 0; j + 1 < k.Length; j++) { var f = Vector3.up + CapeFall.N3 * 0.4f; sh.Tri(rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], f); sh.Tri(rows[i][j], rows[i + 1][j + 1], rows[i + 1][j], f); }
        }
        /// <summary>水の面：uv＝(2、横、道のり、幅の半分)。</summary>
        static void Face(CapeFall.Sh sh, Line l)
        {
            var rows = new List<int[]>(); float[] k = { -1f, -0.5f, 0f, 0.5f, 1f }; float hw0 = l.Read(l.half, 0f); for (float s = -hw0 * 0.75f; s < l.Length + 2f; s += s < 0f ? 3f : 3f) { float a = Mathf.Min(s, l.Length), hw = l.Read(l.half, Mathf.Max(0f, a)), w = (hw + 1.2f) * (a < 0f ? Mathf.Sqrt(Mathf.Max(0.05f, 1f - a * a / (hw0 * hw0))) : 1f), y = l.Surf(Mathf.Max(0f, a)); rows.Add(k.Select(q => sh.Add(a < 0f ? P.W(l.At(0f, q * w) + l.Dir(0f) * (a / Per), y) : W3(l, a, q * w, y), Vector3.up, new Vector4(2f, q * w, a, hw))).ToArray()); }
            { float hw = l.Read(l.half, l.Length), y = l.Surf(l.Length); foreach (var (z, dn) in new[] { (5f, 0.5f), (7f, 1.6f), (8.8f, 3.6f), (10.2f, 7f) }) rows.Add(k.Select(q => sh.Add(CapeFall.W(-q * hw, z, y - dn), Vector3.up, new Vector4(2f, q * hw, l.Length + z - 3f + dn, hw))).ToArray()); }
            for (int i = 0; i + 1 < rows.Count; i++) for (int j = 0; j + 1 < k.Length; j++) { sh.Tri(rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], Vector3.up); sh.Tri(rows[i][j], rows[i + 1][j + 1], rows[i + 1][j], Vector3.up); }
        }
        /// <summary>濡れた土の岸：水ぎわから、外へ 5〜12ドット。外の縁は、ドットのぎざぎざ。</summary>
        static PixelMeshBuilder Soil(Line l, Material dirt)
        {
            var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(dirt)); var g = new System.Random(51); const float St = 4f; Vector2 U(Vector3 p) => new Vector2(p.x, p.z); foreach (int side in new[] { -1, 1 }) for (float s = 2f; s < l.Length - 6f; s += St)
            {
                float hw = l.Read(l.half, s), w = P.Mid - l.Surf(s), wide = Mathf.Round(Bank(w) + 1f + (float)g.NextDouble() * 4.5f + 2.5f * Mathf.PerlinNoise(s * 0.06f + side * 9f + 20f, 3f)); if (Mathf.Abs(s - l.cross) < SlabHalf + 4f) wide += 3f; for (int k = 0; k < 14 && wide > 2f && (Kept(l.At(s, side * (hw + wide)), 0.01f) || Kept(l.At(Mathf.Min(l.Length, s + St), side * (hw + wide)), 0.01f)); k++) wide -= 1f; float[] x = { hw - 0.6f, hw + wide * 0.35f, hw + wide * 0.7f, hw + wide }; for (int j = 0; j < 3; j++) { Vector3 V(float a, float at) => W3(l, at, side * a, P.Mid - DigAt(l, a, at) + 0.95f); Vector3 A = V(x[j], s), B = V(x[j + 1], s), E = V(x[j + 1], Mathf.Min(l.Length, s + St)), F = V(x[j], Mathf.Min(l.Length, s + St)); b.AddQuadFacing(0, A, B, E, F, U(A), U(B), U(E), U(F), Vector3.up); }
            }
            return b;
        }
        /// <summary>泉の、濡れた崖：崖の面の写し（uv＝(5.25、横、草地からの高さ)）。割れ目の暗い線も、シェーダーが描く。</summary>
        static void WetSpring(CapeFall.Sh s, Line l, MeshFilter cliff)
        {
            var m = cliff.sharedMesh; var v = m.vertices; var t = m.triangles; Vector2 o = l.face, a = new Vector2(o.y, -o.x); for (int i = 0; i < t.Length; i += 3) { Vector3 A = v[t[i]], B = v[t[i + 1]], G = v[t[i + 2]], mid = (A + B + G) / 3f; var q = (CapeSea.Plan(mid) - l.spring) * Per; if (Mathf.Abs(Vector2.Dot(q, a)) > 46f || Mathf.Abs(Vector2.Dot(q, o)) > 40f || Mathf.Min(A.y, Mathf.Min(B.y, G.y)) > (P.Mid + 96f) * D || Mathf.Max(A.y, Mathf.Max(B.y, G.y)) < P.Mid * D) continue; var n = Vector3.Cross(B - A, G - A); if (n.sqrMagnitude < 1e-14f) continue; n = n.normalized; if (Vector3.Dot(n, P.Dir(o)) < -0.2f) continue; int V(Vector3 p) => s.Add(p + n * (0.25f * D), n, new Vector4(5.25f, Vector2.Dot((CapeSea.Plan(p) - l.spring) * Per, a), p.y / D - P.Mid, 0f)); int x = V(A), y = V(B), z = V(G); s.t.Add(x); s.t.Add(y); s.t.Add(z); }
        }

        // ================= 岩 =================
        struct R { public Vector2 at; public float y, w, d, h, turn; public int n; public bool grass, hang; }
        static List<R> Rocks(Line l)
        {
            var o = new List<R>(); float A(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; o.Add(new R { at = CapeFall.Q(-22f, -1f), y = P.Mid - 5f, w = 9.5f, d = 11f, h = 19f, turn = 8f, n = 3 }); o.Add(new R { at = CapeFall.Q(22.5f, -2f), y = P.Mid - 5f, w = 10f, d = 11.5f, h = 16f, turn = -14f, n = 3 }); foreach (var e in CapeFall.Ledges) o.Add(new R { at = CapeFall.Q(e.x, 6f), y = e.y - 11f, w = e.z, d = 16.5f, h = 11f, turn = e.x * 0.8f, n = 3, hang = true });
            // 泉：両わきの大きい岩
            Vector2 f = l.face, a = new Vector2(f.y, -f.x); void At(float x, float z, float w, float h, int n, bool g) => o.Add(new R { at = l.spring + (a * x + f * z) / Per, y = P.Mid - 2f, w = w, d = w * 0.85f, h = h, turn = x * 3f, n = n, grass = g }); At(-16f, 1f, 9.5f, 17f, 3, true); At(16.5f, 0f, 9f, 14f, 3, true); At(-9f, -3f, 6f, 9f, 2, false); At(10f, -3f, 5.5f, 8f, 2, false);
            // 岸：左右に、間をあけて。段差の所には、小さい岩を両わきと、流れの中に
            var g = new System.Random(77); float Rn(float x, float y) => x + (float)g.NextDouble() * (y - x); float s = 22f; int k = 0; while (s < l.Length - 34f) { int side = k % 2 == 0 ? 1 : -1; float w = k % 3 == 0 ? Rn(7.5f, 9.5f) : Rn(4.5f, 6.5f), hw = l.Read(l.half, s); float off = w > 7f ? hw - 4f : hw + w * 0.35f; /* 大きい岩は、水ぎわの中へ（人の歩ける所を、せまくしない） */ var q = l.At(s, side * off); if (Mathf.Abs(s - l.cross) > SlabHalf + w + 3f && !Kept(q, (w * 1.1f + 1f) / Per)) o.Add(new R { at = q, y = P.Mid - DigAt(l, off, s) - 2.5f, w = w, d = w * Rn(0.75f, 0.95f), h = w * Rn(1.0f, 1.5f), turn = Rn(0f, 180f), n = w > 7f ? 3 : 2, grass = w > 7f }); s += Rn(12f, 19f); k++; }
            foreach (float u in StepAt) { float at = u * l.Length, hw = l.Read(l.half, at); foreach (float x in new[] { -hw * 0.92f, hw * 0.35f, hw * 0.95f }) { var q = l.At(at + 1f, x); if (!Kept(q, 4f / Per)) o.Add(new R { at = q, y = l.Surf(at) - 3.4f, w = Rn(3.6f, 4.6f), d = 3.4f, h = 5.2f, turn = Rn(0f, 180f), n = 1 }); } }
            return o;
        }
        /// <summary>渡る石：平たい石 3つ。角を落とした板で、上の面は平ら。絵は、崖の岩の原案（cape_rock）の、明るい岩の面。</summary>
        static PixelMeshBuilder Slabs(Line l, Material rock)
        {
            var b = new PixelMeshBuilder(1); b.SetUvScale(0, PixelAssetUtil.UvScaleFor(rock)); float hw = l.Read(l.half, l.cross), span = hw + 9f, w = span / 3f; Vector2[] face = { new Vector2(225f, 162f), new Vector2(475f, 295f), new Vector2(725f, 427f) }; var g = new System.Random(9); float Rn(float x, float y) => x + (float)g.NextDouble() * (y - x); for (int i = -1; i <= 1; i++)
            {
                float cx = i * w * 2f, cs = l.cross + (i == 0 ? 1.2f : -0.6f), hx = w - 0.8f, hs = SlabHalf - (i == 0 ? 0f : 1.4f); const int N = 12; var o = new Vector2[N]; for (int k = 0; k < N; k++) { float t = (k + 0.5f) * 6.2832f / N, c = Mathf.Cos(t), s = Mathf.Sin(t), m = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 4.5f) + Mathf.Pow(Mathf.Abs(s), 4.5f), -1f / 4.5f) * Rn(0.94f, 1.02f); o[k] = new Vector2(c * m * hx, s * m * hs); }
                Vector3 V(Vector2 q, float grow, float y) { float k = 1f + grow / Mathf.Max(4f, q.magnitude); return P.W(l.At(cs + q.y * k, cx + q.x * k), y); } Vector2 U(Vector2 q, float d) { var c = face[i + 1]; float k = 1f + d / Mathf.Max(4f, q.magnitude); return new Vector2(c.x + q.x * k, 704f - c.y + q.y * k) * D; } var top = P.W(l.At(cs, cx), SlabY); for (int k = 0; k < N; k++) { var p = o[k]; var q = o[(k + 1) % N]; b.AddTriangle(0, top, V(p, 0f, SlabY), V(q, 0f, SlabY), U(Vector2.zero, 0f), U(p, 0f), U(q, 0f), Vector3.up); var side = V((p + q) * 0.5f, 6f, 0f) - V((p + q) * 0.5f, 0f, 0f); b.AddQuadFacing(0, V(p, 0f, SlabY), V(q, 0f, SlabY), V(q, 1.1f, SlabY - 1.1f), V(p, 1.1f, SlabY - 1.1f), U(p, 0f), U(q, 0f), U(q, 1.6f), U(p, 1.6f), side.normalized + Vector3.up); b.AddQuadFacing(0, V(p, 1.1f, SlabY - 1.1f), V(q, 1.1f, SlabY - 1.1f), V(q, 1.1f, SlabY - 9f), V(p, 1.1f, SlabY - 9f), U(p, 1.6f), U(q, 1.6f), U(q, 9f), U(p, 9f), side); }
            }
            return b;
        }
        static string BuildRocks(Func<string, Transform> root, Line l, List<(Vector3 a, Vector3 b, Vector3 c)> moss)
        {
            var list = Rocks(l); var parts = list.Select((r, i) => { var k = new CapeRocks.Rock { r = r.at.x, f = r.at.y, w = r.w / Per, d = r.d / Per, h = r.h / Per, turn = r.turn, n = r.n, grass = r.grass }; return CapeRocks.Stone(k, 400 + i, $"{RockName} {i + 1:00}"); }).ToList(); var ink = new CapeInk(CapeRelief.Seed + 31, new CapeCarveRule()); ink.Bake(parts); var mat = CapeRocks.Paint(ink, "Cape1/cape_relief_stream.png", "Cape1/M_Cape_ReliefStream"); var b = new PixelMeshBuilder(1); int tri = 0;
            for (int i = 0; i < parts.Count; i++) foreach (var t in parts[i].tris)
            {
                float up = list[i].y; Vector3 Up(Vector3 p) => CapeLine.World(p + Vector3.up * up); Vector3 Dn(Vector3 p) => CapeLine.World(new Vector3(p.x, CapeRocks.Low - (p.y - CapeRocks.Low) * 0.9f + up, p.z)); Vector3 M(Vector3 n) { var q = CapeLine.WorldDir(n); return new Vector3(q.x, -q.y, q.z); } if (t.sub == 1) { Vector3 x = Up(t.a), y = Up(t.b), z = Up(t.c); moss.Add(Vector3.Cross(y - x, z - x).y >= 0f ? (x, y, z) : (x, z, y)); continue; }
                b.AddTriangle(0, Up(t.a), Up(t.b), Up(t.c), ink.Uv(t.chart, t.ua), ink.Uv(t.chart, t.ub), ink.Uv(t.chart, t.uc), CapeLine.WorldDir(t.na), CapeLine.WorldDir(t.nb), CapeLine.WorldDir(t.nc), CapeLine.WorldDir(t.n)); tri++; if (list[i].hang) { b.AddTriangle(0, Dn(t.a), Dn(t.c), Dn(t.b), ink.Uv(t.chart, t.ua), ink.Uv(t.chart, t.uc), ink.Uv(t.chart, t.ub), M(t.na), M(t.nc), M(t.nb), M(t.n)); tri++; }
            }
            var g = new GameObject(RockName); g.transform.SetParent(root("崖"), false); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/{RockName}_Mesh.asset"); var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.On; return $"滝と沢の岩 {list.Count}個（出っぱり 2・落ち口 2・ほか {list.Count - 4}）、三角形 {tri}、絵 2048×{ink.height}";
        }

        // ================= 水辺の草木（表の「沢・」の行） =================
        public static bool Own(string row) => row.StartsWith("沢・");
        static List<CapePlants.Row> Green(Line l, Func<Vector2, bool> grass)
        {
            var g = new System.Random(3030); float Rn(float a, float b) => a + (float)g.NextDouble() * (b - a); var o = new List<CapePlants.Row>(); int seed = 97000; float Deg(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; foreach (int side in new[] { -1, 1 }) for (float s = 4f; s < l.Length - 10f; s += Rn(4.5f, 8.5f))
            {
                float hw = l.Read(l.half, s), u = Rn(0f, 1f), far = hw + (u < 0.45f ? Rn(5f, 9f) : Rn(10f, 24f)); var q = l.At(s, side * far); if (Mathf.Abs(s - l.cross) < SlabHalf + 5f || Kept(q, 0.17f) || !grass(q)) continue; float r = Rn(0f, 1f); string k = far < hw + 10f ? (r < 0.42f ? "草ひと株" : r < 0.74f ? "しだ" : "草") : r < 0.34f ? "しだ" : r < 0.60f ? "草" : r < 0.88f ? "白い花" : "草ひと株";
                var dir = l.Dir(s); o.Add(new CapePlants.Row { kind = "棚の株", name = "沢・" + k, r = q.x, f = q.y, y = P.Mid - DigAt(l, far, s), a = Deg(new Vector2(dir.y, -dir.x) * side), b = k == "草ひと株" ? Rn(0.6f, 0.95f) : Rn(0.4f, 0.95f), c = g.Next(4), d = g.Next(2), seed = ++seed });
            }
            return o;
        }

        // ================= 組み立て =================
        /// <summary>沢と、滝の形 2 を、開いているシーンに置く。</summary>
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            var l = Now; var moss = new List<(Vector3, Vector3, Vector3)>(); string log = BuildRocks(root, l, moss); Transform fall = root(CapeFall.Group), home = root(Group); GameObject Add(Transform to, string name, Mesh m, Material mat, int order = 0, bool shadow = false) { var g = new GameObject(name); g.transform.SetParent(to, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.sortingOrder = order; return g; }
            var bed = new CapeFall.Sh(); Bed(bed, l); Add(home, "沢の底", bed.Save("沢の底"), CapeSea.Mat("M_Cape_SeaBed")); var stone = CapeSea.Mat("M_Cape_Rock"); var slab = Add(home, "沢を渡る石", PixelAssetUtil.SaveMesh(Slabs(l, stone), $"{CapeBuilder.Folder}/沢を渡る石_Mesh.asset"), stone, 0, true); var dirt = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_sea_trail_dirt.mat"); Add(home, "沢の岸の土", PixelAssetUtil.SaveMesh(Soil(l, dirt), $"{CapeBuilder.Folder}/沢の岸の土_Mesh.asset"), dirt);
            var mat = CapeFall.Mat("M_Cape_SeaFall", CapeSea.Mat("M_Cape_SeaTop"), true); mat.SetVector("_StreamS", new Vector4(StepAt[0] * l.Length, StepAt[1] * l.Length, StepAt[2] * l.Length, l.Length)); var face = new CapeFall.Sh(); Face(face, l); CapeFall.Trickle(face, l); Add(home, "沢の水", face.Save("沢の水"), mat); var wet = new CapeFall.Sh(); WetSpring(wet, l, root("崖").Find("上の段の崖").GetComponent<MeshFilter>()); Add(home, "泉の濡れた岩", wet.Save("泉の濡れた岩"), mat, -1);
            if (moss.Count > 0) { var gm = CapePlants.Ground(moss, new Vector2[0]); Add(root("草と花"), "沢の岩の苔" + CapePlants.GroundName, gm.Save($"{CapeBuilder.Folder}/A_沢の岩の苔_Mesh.asset"), CapePlants.Mat(true)); }
            log += CapeFall.PutBundle(root, mat, Add); var rocks = root("崖").GetComponentsInChildren<MeshFilter>().Select(q => q.sharedMesh).ToArray(); log += CapePlants.PutExtra(root, "沢の草木", Own, () => { using var pr = new CapePlants.Probe(rocks); return Green(l, q => P.Inside(P.MidP, q) && P.EdgeDist(P.MidP, q) > 4f / Per && pr.Y(P.W(q) / D) < P.Mid + 2f); }, rocks, count); log += CapePlants.PutExtra(root, "滝の草木", CapeFall.Own, CapeFall.Plan, rocks, count, e => e.y < P.Mid - 0.5f); count("沢と滝の岩", 1); return log + "\n" + Stats();
        }
        /// <summary>試し用：開いているシーンの、沢と滝だけを作り直す（草地の溝と、海・歩ける所の表は、そのまま）。</summary>
        public static string Try()
        {
            Transform Root(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } void Kill(Transform t) { if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject); } Kill(Root(CapeFall.Group)); Kill(Root(Group)); Kill(Root("崖").Find(RockName)); foreach (var n in new[] { "滝の草木", "沢の草木", "沢の岩の苔" + CapePlants.GroundName }) Kill(Root("草と花").Find(n)); var f = Root("崖").Find("中の段の崖").GetComponent<MeshFilter>(); f.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{CapeBuilder.Folder}/中の段の崖_彫り_Mesh.asset"); return Put(Root, (_, __) => { });
        }
        /// <summary>沢の数字（報告用）。</summary>
        public static string Stats() { var l = Now; float hw(float u) => l.Read(l.half, u * l.Length) * 2f / Per; var deep = l.s.Select((_, i) => l.surf[i] - l.bed[i]).ToArray(); float turn = 0f; for (float s = 10f; s < l.Length - 10f; s += 10f) turn += Vector2.Angle(l.Dir(s), l.Dir(s + 10f)); return $"沢：長さ {l.Length / Per:F2}P、幅 上流 {hw(0.05f):F2}・中 {hw(0.5f):F2}・下流 {hw(0.85f):F2}・落ち口 {hw(1f):F2}P、水の深さ {deep.Min():F1}〜{deep.Max():F1}ドット、草地からの溝の深さ 上流 {P.Mid - l.bed[2]:F1}・落ち口 {P.Mid - l.bed[l.bed.Length - 1]:F1}ドット、水の面の下り {l.surf[0] - l.surf[l.surf.Length - 1]:F1}ドット（段差 {StepAt.Length}つ・1つ {StepH}ドット）、曲がりの合計 {turn:F0}度、渡る所 泉から {l.cross / Per:F2}P {l.At(l.cross).ToString("F2")}、泉 {l.spring.ToString("F2")}"; }
    }
}
