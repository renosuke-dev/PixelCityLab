using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PixelCity.Behavior;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3c-1 の6。`Docs/決まり_敷地と道の作り.md` の5）：点検を足す。海辺の町ぜんぶで数える。
    /// 行の数（合格は 0）は、今回作った所（北側のつなぎ・校内の道・新しい柵と手すり・競技場の柵）の数。今回触らない所で出た数は、直さずに、備考に一覧で書く。
    /// ① 道の端のつながり ② 道の勾配（0.5m ごと。中心と両端。縦 5%・横 1%） ③ 柵の埋まり・浮き（と、手すり・柵の柱の足と歩く面の差） ④ 行けるか（3つの棟の玄関 → 集合の場所。階段あり・なし。車道を渡る回数）。
    /// 位置は m（走路の中心から）。高さは、最後にできた面（地面・道の形）に、上から光線を当てて測る。
    /// </summary>
    public static class Dan2NorthLinkChecks
    {
        const float U = 0.25f;
        public sealed class Line { public string name; public List<Vector2> pts; public double width; public bool mine; public (double z0, double z1)? stairs; public double crossSkipEnd; } // crossSkipEnd：線の始まり（歩道の側）から、この長さの所までは、横の勾配を測らない

        /// <summary>北側のつなぎの中の道（m）：階段の道（G2 → 階段 → G3 → 集合の場所）と、坂の道（G2 の前 → 上の坂 → 折り返し → 下の坂 → G3 の前）。</summary>
        public static List<Line> ZoneLines => new List<Line>
        {
            new Line { name = "北側のつなぎ：階段の道（G2 → 階段 → G3 → 北の選手の道 → 集合の場所）", width = 3.0, mine = true, stairs = (Dan2NorthLink.SZ0, Dan2NorthLink.SZ1),
                pts = new List<Vector2> { new Vector2(39.9f, (float)Dan2NorthLink.PZ1), new Vector2(39.9f, 61.0f), new Vector2(39.9f, 57.9f), new Vector2(39.9f, 55.1f), new Vector2(39.9f, 52.0f), new Vector2(39.9f, 48.5f), new Vector2(45.0f, 48.5f), new Vector2(48.0f, 47.0f) } },
            new Line { name = "北側のつなぎ：坂の道（上の平らな所 → 上の坂 → 折り返し → 下の坂 → 下の平らな所）", width = 2.4, mine = true,
                pts = new List<Vector2> { new Vector2(39.9f, 59.5f), new Vector2(42.0f, 59.5f), new Vector2(58.0f, 59.5f), new Vector2(59.6f, 59.5f), new Vector2(59.6f, 53.5f), new Vector2(58.0f, 53.5f), new Vector2(42.0f, 53.5f), new Vector2(39.9f, 53.5f) } },
        };

        static Vector2 M(Vector2 u) { var (x, z) = Dan2NorthLink.Mm(u); return new Vector2((float)x, (float)z); }
        public static Vector2 Mx(Vector2 u) => M(u);
        /// <summary>海辺の町の道（m）：町の人の道、競技場の中の道、学校の玄関の通路、校内の道（新）、北側のつなぎの道（新）。</summary>
        public static List<Line> AllLines()
        {
            var o = new List<Line>();
            foreach (var p in SeasidePlan.L.Paths.Where(SeasideLayout.Stage1Path)) o.Add(new Line { name = $"{p.id} {p.name}", pts = p.pts.Select(SeasidePlan.V).Select(M).ToList(), width = p.width * 4 });
            foreach (var pl in Dan2WaitArea.PathLines) o.Add(new Line { name = pl.name, pts = pl.pts.Select(M).ToList(), width = pl.half * 8, mine = !pl.name.EndsWith("南") }); // 2026-12-20（その3c-2）：東口からの道・東の選手の道・待機所への枝（今回）と、南の道
            foreach (var b in SeasidePlan.Buildings) { var fp = SeasidePlan.FrontPath(b); if (fp != null && fp.Count >= 2) o.Add(new Line { name = $"玄関の通路（{b.label}）", pts = fp.Select(M).ToList(), width = 0.16 * 8 }); }
            foreach (var np in Dan2NorthLink.SchoolPaths) o.Add(new Line { name = np.name, pts = np.pts.ToList(), width = np.width, mine = true });
            o.AddRange(ZoneLines);
            foreach (var (n, pts, w) in Dan2Stand.CheckLines(Dan2Stand.Full)) o.Add(new Line { name = n, pts = pts, width = w, mine = true }); // 2026-12-20（その4b）：スタンドの裏の道・入口への入り口・用具庫への道
            foreach (var (n, pts, w) in Dan2EastSide.CheckLines()) o.Add(new Line { name = n, pts = pts, width = w, mine = true, crossSkipEnd = n.StartsWith("正門への道") ? Dan2EastSide.MainPathEnd.x - Math.Min(Dan2EastSide.MainPathPlane.x1, Dan2EastSide.MainPathPlane.x2) + 0.05 : 0 }); // 2026-12-20（その3c-2）：正門・東口の外の道と前庭、東の選手の道の敷石
            return o;
        }

        static double SegDist(Vector2 q, Vector2 a, Vector2 b, out Vector2 at) { var ab = b - a; float l2 = ab.sqrMagnitude; float t = l2 < 1e-9f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2); at = a + ab * t; return (at - q).magnitude; }
        static double LineDist(Vector2 q, List<Vector2> l, out Vector2 at) { double best = double.MaxValue; at = l[0]; for (int i = 1; i < l.Count; i++) { double d = SegDist(q, l[i - 1], l[i], out var a); if (d < best) { best = d; at = a; } } return best; }

        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows, Func<float, float, float?> groundU)
        {
            double? G(double x, double z) { var p = Dan2NorthLink.P2(x, z); var y = groundU(p.x, p.y); return y.HasValue ? (y.Value - Dan2NorthLink.Y0) / U : (double?)null; }
            var lines = AllLines();
            // ---- ① 道の端のつながり ----
            var gates = new List<(string n, Vector2 p)>();
            foreach (var g in SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03"))) gates.Add(("競技場の" + g.label, M(SeasidePlan.V(g.p))));
            gates.Add(("学校の通用門（G2）", new Vector2((float)Dan2NorthLink.GX, (float)Dan2NorthLink.G2Z)));
            gates.Add(("学校の正門（G1）", new Vector2((float)Dan2EastSide.G1X, (float)Dan2EastSide.G1Z))); // 2026-12-20（その3c-2）：校門（S05）はなくした
            var doors = SeasidePlan.Buildings.Select(b => M(b.door)).ToList();
            doors.AddRange(Dan2Stand.Destinations(Dan2Stand.Full).Select(d => d.p)); // 2026-12-20（その4b）：スタンドの入口（通り抜け）と、用具庫と更衣室の戸
            var sites = SeasidePlan.L.Sites.Where(s => s.sx > 0 && s.sz > 0).Select(s => (s.name, Rect.MinMaxRect(M(SeasidePlan.V(new Vec2(s.pos.X - s.sx / 2, s.pos.Z - s.sz / 2))).x, M(SeasidePlan.V(new Vec2(s.pos.X - s.sx / 2, s.pos.Z - s.sz / 2))).y, M(SeasidePlan.V(new Vec2(s.pos.X + s.sx / 2, s.pos.Z + s.sz / 2))).x, M(SeasidePlan.V(new Vec2(s.pos.X + s.sx / 2, s.pos.Z + s.sz / 2))).y))).ToList();
            var fenceLines = new List<(string n, Vector2 a, Vector2 b)>();
            foreach (var (a, b) in SeasideCompact.FenceSides(SeasidePlan.L.SiteOf("S03"))) fenceLines.Add(("競技場の柵", M(SeasidePlan.V(a)), M(SeasidePlan.V(b))));
            { float x0 = (float)Dan2EastSide.SX0, x1 = (float)Dan2EastSide.SX1, z0 = (float)Dan2EastSide.SZ0, z1 = (float)Dan2EastSide.SZ1; fenceLines.Add(("学校の柵（南）", new Vector2(x0, z0), new Vector2(x1, z0))); fenceLines.Add(("学校の柵（東）", new Vector2(x1, z0), new Vector2(x1, z1))); fenceLines.Add(("学校の柵（北）", new Vector2(x1, z1), new Vector2(x0, z1))); fenceLines.Add(("学校の柵（西）", new Vector2(x0, z1), new Vector2(x0, z0))); } // 2026-12-20（その3c-2）：1周
            int endMine = 0, endOther = 0, fenceEndMine = 0, fenceEndOther = 0; var endList = new List<string>(); var fenceList = new List<string>();
            var trackC = M(Dan2Stadium.C); float trackOut = Dan2Stadium.ROut / U, halfS = Dan2Stadium.HalfS / U;
            foreach (var l in lines)
                foreach (var end in new[] { l.pts[0], l.pts[l.pts.Count - 1] })
                {
                    var eu = Dan2NorthLink.P2(end.x, end.y);
                    bool ok = false; string why = "";
                    foreach (var o in lines) { if (o == l) continue; if (LineDist(end, o.pts, out _) < o.width * 0.5 + 0.5) { ok = true; why = o.name; break; } }
                    if (!ok && SeasideGround.RF.At(eu.x, eu.y) < 0.4f) { ok = true; why = "車道・歩道"; }
                    if (!ok && doors.Any(d => (d - end).magnitude < 2.5f)) { ok = true; why = "建物の入口"; }
                    if (!ok && gates.Any(g => (g.p - end).magnitude < 3.0f)) { ok = true; why = "門"; }
                    if (!ok && sites.Any(s => s.Item2.Contains(end))) { ok = true; why = "敷地・広場"; }
                    if (!ok) { float ax = Mathf.Clamp(end.x, trackC.x - halfS, trackC.x + halfS); float d = (new Vector2(ax, trackC.y) - end).magnitude; if (Mathf.Abs(d - trackOut) < 1.0f) { ok = true; why = "走路の縁（登録した行き先）"; } }
                    if (!ok && (eu.x < 1f || eu.y < 1f || eu.x > SeasideLayout.W - 1f || eu.y > SeasideLayout.H - 1f)) { ok = true; why = "町の外"; }
                    if (!ok && SeasidePlan.E.CoastDistance(eu.x, eu.y) < 4) { ok = true; why = "海岸（登録した行き先）"; }
                    if (!ok) { if (l.mine) endMine++; else endOther++; endList.Add($"{l.name}（{end.x:F1},{end.y:F1}）"); }
                    // 柵の前で終わる道（端が、柵の線から 3m 以内で、門から 3m より遠い）
                    foreach (var (fn, a, b) in fenceLines)
                        if (SegDist(end, a, b, out _) < 3.0 && !gates.Any(g => (g.p - end).magnitude < 3.5f)) { if (l.mine) fenceEndMine++; else fenceEndOther++; fenceList.Add($"{l.name}（{end.x:F1},{end.y:F1}）→{fn}"); break; }
                }
            // 門の片側にしか道がない門
            int oneSided = 0; var oneList = new List<string>();
            foreach (var (gn, gp) in gates)
            {
                Vector2 nrm = gn.Contains("G2") || gn.Contains("北口") || gn.Contains("南口") ? new Vector2(0, 1) : new Vector2(1, 0);
                bool a = lines.Any(l => LineDist(gp + nrm * 1.5f, l.pts, out _) < l.width * 0.5 + 0.3), b = lines.Any(l => LineDist(gp - nrm * 1.5f, l.pts, out _) < l.width * 0.5 + 0.3);
                if (!(a && b)) { oneSided++; oneList.Add(gn); }
            }
            rows.Add(("道の端のつながり：目的のない端（今回の所）", endMine, $"触らない所 {endOther}：{string.Join("／", endList.Take(8))}"));
            rows.Add(("道の端のつながり：柵の前で終わる道（今回の所）", fenceEndMine, $"触らない所 {fenceEndOther}：{string.Join("／", fenceList.Take(6))}"));
            rows.Add(("道の端のつながり：内か外の片側にしか道がない門", oneSided, $"門 {gates.Count}：{string.Join("・", gates.Select(g => g.n))}"));
            // ---- ② 道の勾配（0.5m ごと。中心と両端） ----
            int gradeMine = 0, crossMine = 0, gradeOther = 0, crossOther = 0; double worstMine = 0, worstCrossMine = 0; var gradeList = new List<string>(); int samples = 0;
            foreach (var l in lines)
            {
                double worst = 0, worstX = 0; Vector2 at = default, atX = default; int over = 0, overX = 0; double? prevC = null; Vector2 prevP = default;
                for (int i = 1; i < l.pts.Count; i++)
                {
                    var a = l.pts[i - 1]; var b = l.pts[i]; var d = b - a; float L = d.magnitude; if (L < 1e-4f) continue; d /= L; var nn = new Vector2(-d.y, d.x);
                    int k = Math.Max(1, (int)Math.Ceiling(L / 0.5));
                    for (int q = (i == 1 ? 0 : 1); q <= k; q++)
                    {
                        var p = a + d * (L * q / k);
                        if (i == 1 && q == 0) p += d * 0.05f; if (i == l.pts.Count - 1 && q == k) p -= d * 0.05f; // ★線の両端の 5cm は除く（帯の縁の、ちょうど上の光線を避ける）
                        bool onStairs = l.stairs.HasValue && p.y > l.stairs.Value.z0 - 0.01 && p.y < l.stairs.Value.z1 + 0.01 && Math.Abs(p.x - Dan2NorthLink.GX) < 2;
                        var c = G(p.x, p.y); if (!c.HasValue) continue; samples++;
                        if (prevC.HasValue && !onStairs) { double gr = Math.Abs(c.Value - prevC.Value) / Math.Max(1e-6, (p - prevP).magnitude); if (gr > 0.0505) over++; if (gr > worst) { worst = gr; at = p; } }
                        bool skipX = l.crossSkipEnd > 0 && (p - l.pts[0]).magnitude < l.crossSkipEnd; // 2026-12-20（その3c-2）：歩道の斜めの縁に入った所（片側が歩道）は、横の勾配を測らない（歩道の縁の差は、別に数える）
                        if (!onStairs && !skipX) { var le = G(p.x + nn.x * (float)(l.width * 0.5 - 0.02), p.y + nn.y * (float)(l.width * 0.5 - 0.02)); var ri = G(p.x - nn.x * (float)(l.width * 0.5 - 0.02), p.y - nn.y * (float)(l.width * 0.5 - 0.02)); if (le.HasValue && ri.HasValue) { double cx = Math.Abs(le.Value - ri.Value) / (l.width - 0.04); if (cx > 0.0105) overX++; if (cx > worstX) { worstX = cx; atX = p; } } }
                        prevC = onStairs ? (double?)null : c; prevP = p;
                    }
                }
                if (l.mine) { gradeMine += over; crossMine += overX; worstMine = Math.Max(worstMine, worst); worstCrossMine = Math.Max(worstCrossMine, worstX); }
                else { gradeOther += over; crossOther += overX; }
                if (over > 0 || overX > 0 || l.mine) gradeList.Add($"{l.name}：縦 いちばん急 {worst * 100:F1}%（{at.x:F1},{at.y:F1}）・5%超 {over}点、横 いちばん急 {worstX * 100:F1}%（{atX.x:F1},{atX.y:F1}）・1%超 {overX}点");
            }
            rows.Add(("道の勾配：縦 5% を超える 0.5m（今回の所。階段を除く）", gradeMine, $"今回の所のいちばん急 {worstMine * 100:F2}%。触らない所 {gradeOther}"));
            rows.Add(("道の勾配：横 1% を超える点（今回の所。階段を除く）", crossMine, $"今回の所のいちばん急 {worstCrossMine * 100:F2}%。触らない所 {crossOther}。測った点 {samples}"));
            GradeDetail = gradeList;
            // ---- ③ 柵の埋まり・浮き、柱の足と歩く面 ----
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            int buriedMine = 0, floatMine = 0, buriedOther = 0, floatOther = 0; var fenceNotes = new List<string>();
            foreach (var t in all)
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue; var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); if (src == null || !src.name.StartsWith("Fence01")) continue;
                float L = src.name.StartsWith("Fence01_075") ? 0.75f : src.name.StartsWith("Fence01_100") ? 1f : 2f; bool mine = t.name == Dan2Stadium.FenceName;
                double worstB = 0, worstF = 0;
                for (float x = 0; x <= L + 1e-4f; x += 1f / 32f) { var w = t.TransformPoint(new Vector3(x, 0, 0)); var gy = groundU(w.x, w.z); if (!gy.HasValue) continue; double d = (gy.Value - w.y) / U; worstB = Math.Max(worstB, d); worstF = Math.Max(worstF, -d); }
                bool bur = worstB > 0.02, flo = worstF > 0.05;
                if (mine) { if (bur) buriedMine++; if (flo) floatMine++; } else { if (bur) buriedOther++; if (flo) floatOther++; }
                if ((bur || flo) && fenceNotes.Count < 6) fenceNotes.Add($"{t.name}（{M(new Vector2(t.position.x, t.position.z)).x:F1},{M(new Vector2(t.position.x, t.position.z)).y:F1}）{(bur ? $"埋まり {worstB * 100:F0}cm" : $"浮き {worstF * 100:F0}cm")}");
            }
            // 2026-12-24（描き込み その4）：競技場の柵は、決まった柵 F2 のまとまり。前の柵と同じ、柵の線（芯）の上で測る（足は地面の下 30cm まである）
            foreach (var (t, _) in StadiumSet.FencePieces(scene))
            {
                double worstB = 0, worstF = 0; foreach (var w in StadiumSet.FenceSamples(t).Where((_, i) => i % 3 == 1)) { var gy = groundU(w.x, w.z); if (!gy.HasValue) continue; double d = (gy.Value - w.y) / U; worstB = Math.Max(worstB, d); worstF = Math.Max(worstF, -d); }
                bool bur = worstB > 0.02, flo = worstF > 0.05; if (bur) buriedMine++; if (flo) floatMine++; if ((bur || flo) && fenceNotes.Count < 6) fenceNotes.Add($"{t.name}（{M(new Vector2(t.position.x, t.position.z)).x:F1},{M(new Vector2(t.position.x, t.position.z)).y:F1}）{(bur ? $"埋まり {worstB * 100:F0}cm" : $"浮き {worstF * 100:F0}cm")}");
            }
            // 新しい柵・手すりの柱：形の頂点のいちばん低い所（柱の足）と、その所の歩く面の差
            var feet = new List<(string n, Vector2 m, double foot, double ground)>();
            foreach (var mf in all.Select(t => t.GetComponent<MeshFilter>()).Where(m => m != null && m.sharedMesh != null && m.transform.parent != null && (m.transform.parent.name == Dan2NorthLink.RootName || m.transform.parent.parent?.name == Dan2NorthLink.RootName || m.transform.parent.name == Dan2EastSide.RootName)))
            {
                if (mf.name.StartsWith("地面") || mf.name.StartsWith("校内の道") || !mf.gameObject.activeInHierarchy && !mf.name.Contains("手すり")) continue;
                foreach (var post in (mf.transform.parent.name == Dan2EastSide.RootName ? Dan2EastSide.PostPlanFor(mf.name) : PostPlan(mf.name)))
                {
                    var pu = Dan2NorthLink.P2(post.x, post.y); var vs = mf.sharedMesh.vertices; double low = double.MaxValue;
                    foreach (var v in vs) { var w = mf.transform.TransformPoint(v); if (new Vector2(w.x - pu.x, w.z - pu.y).magnitude < 0.021f) low = Math.Min(low, (w.y - Dan2NorthLink.Y0) / U); }
                    var gr = G(post.x, post.y); if (low < double.MaxValue && gr.HasValue) feet.Add((mf.name, post, low, gr.Value));
                }
            }
            int badFeet = feet.Count(f => Math.Abs(f.foot - f.ground) > 0.001); double worstFoot = feet.Count > 0 ? feet.Max(f => Math.Abs(f.foot - f.ground)) : 0;
            rows.Add(("柵の埋まり（2cm 以上）・浮き（5cm 以上）：競技場の柵", buriedMine + floatMine, $"埋まり {buriedMine}・浮き {floatMine}。触らない所の柵（家のまわり・灯台など Fence01）：埋まり {buriedOther}・浮き {floatOther} {string.Join("／", fenceNotes)}"));
            rows.Add(("新しい柵・手すりの柱の足と、歩く面の差が 1mm を超える", badFeet, $"柱 {feet.Count}、いちばん大きい差 {worstFoot * 1000:F2}mm"));
            FeetDetail = feet;
            // ---- ④ 行けるか（3つの棟の玄関 → 集合の場所。階段あり・なし） ----
            var ga = new Vector2(48.0f, 47.0f); int unreachable = 0; var reach = new List<string>(); int crossings = 0;
            var roads = SeasidePlan.Shape.roads.Select(r => r.pts.Select(M).ToList()).ToList();
            foreach (var b in SeasidePlan.Buildings.Where(b => b.kind == "学校"))
                foreach (bool stairs in new[] { true, false })
                {
                    var (len, route) = Route(lines, M(b.door), ga, stairs);
                    if (double.IsInfinity(len)) { unreachable++; reach.Add($"{b.label}（{(stairs ? "階段あり" : "階段なし")}）：行けない"); continue; }
                    int cr = 0; for (int i = 1; i < route.Count; i++) foreach (var rd in roads) for (int j = 1; j < rd.Count; j++) if (Cross(route[i - 1], route[i], rd[j - 1], rd[j])) cr++;
                    crossings += cr; reach.Add($"{b.label}（{(stairs ? "階段あり" : "階段なし")}）：{len:F1}m・車道を渡る {cr}");
                }
            rows.Add(("行けるか：3つの棟の玄関から集合の場所へ行けない組（階段あり・なし）", unreachable, string.Join("／", reach)));
            rows.Add(("行けるか：集合の場所までの道で、車道を渡る回数", crossings, ""));
            ReachDetail = reach;
            RailEndRows(rows);
            EastRows(rows, lines);
            Dan2EastSide.EastHoleRows(scene, rows); // 2026-12-20（その3c-3）：東側の穴の地面の開いた辺（その4a：門 C の 6行は、C を外したので消した）
            foreach (var v in Dan2EastSide.Gate2Vers) Dan2EastSide.Gate2Rows(scene, rows, G, v); // 2026-12-20（その3c-4）：東口の門 C2（6行。C3 は本人の決定で外した）
            Dan2Stand.StandRows(scene, rows); // 2026-12-20（その4a の 7行を、その4b で全体に）：スタンド。その4b：動かした物の重なり・用具庫と柵の間（2行）
        }

        // ================= 2026-12-20（その3c-2 A-4-4）：手すりの端の集まる所 =================
        /// <summary>箱（m。x 東・y 高さ・z 北の最小と最大）。</summary>
        public sealed class Box { public string name; public Vector3 min, max; }
        static float SegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {   // 2本の線分のいちばん近い距離
            var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2; float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r); float s, t;
            if (a < 1e-12f && e < 1e-12f) return r.magnitude;
            if (a < 1e-12f) { s = 0; t = Mathf.Clamp01(f / e); }
            else { float c = Vector3.Dot(d1, r); if (e < 1e-12f) { t = 0; s = Mathf.Clamp01(-c / a); } else { float b = Vector3.Dot(d1, d2), den = a * e - b * b; s = den > 1e-12f ? Mathf.Clamp01((b * f - c * e) / den) : 0f; t = (b * s + f) / e; if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); } else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); } } }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }
        /// <summary>2つの形の芯の、表面どうしのいちばん近い距離（負は重なり。m）。</summary>
        public static float Gap(Dan2NorthLink.Part a, Dan2NorthLink.Part b)
        {
            float best = float.MaxValue;
            for (int i = 1; i < a.pts.Count; i++) for (int j = 1; j < b.pts.Count; j++) best = Mathf.Min(best, SegSeg(a.pts[i - 1], a.pts[i], b.pts[j - 1], b.pts[j]));
            if (a.pts.Count == 1 || b.pts.Count == 1) foreach (var p in a.pts) foreach (var q in b.pts) best = Mathf.Min(best, (p - q).magnitude);
            return best - a.r - b.r;
        }
        /// <summary>形の芯と箱の、表面と箱のいちばん近い距離（負は重なり。芯を 5mm ごとに見る）。plan＝true なら高さを見ない。</summary>
        public static float Gap(Dan2NorthLink.Part a, Box b, bool plan = false)
        {
            float best = float.MaxValue;
            for (int i = 1; i < a.pts.Count; i++)
            {
                var p0 = a.pts[i - 1]; var p1 = a.pts[i]; int k = Math.Max(1, Mathf.CeilToInt((p1 - p0).magnitude / 0.005f));
                for (int q = 0; q <= k; q++)
                {
                    var p = Vector3.Lerp(p0, p1, q / (float)k); float dx = Mathf.Max(b.min.x - p.x, 0, p.x - b.max.x), dy = plan ? 0 : Mathf.Max(b.min.y - p.y, 0, p.y - b.max.y), dz = Mathf.Max(b.min.z - p.z, 0, p.z - b.max.z);
                    float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d == 0) { float ix = Mathf.Min(p.x - b.min.x, b.max.x - p.x), iz = Mathf.Min(p.z - b.min.z, b.max.z - p.z), iy = plan ? float.MaxValue : Mathf.Min(p.y - b.min.y, b.max.y - p.y); d = -Mathf.Min(ix, Mathf.Min(iy, iz)); }
                    best = Mathf.Min(best, d);
                }
            }
            return best - a.r;
        }

        /// <summary>手すり（坂の外・内、階段の B）の形の芯、門の柱、通れる所、扉の動く範囲と柵の帯（m）。</summary>
        public static (List<Dan2NorthLink.Part> rails, List<Box> pillars, List<Box> passages, List<Box> doorsFences) EndZone()
        {
            var rails = Dan2NorthLink.RampLines.SelectMany(Dan2NorthLink.RailParts).Concat(Dan2NorthLink.StairRailParts()).ToList();
            double gx = Dan2NorthLink.GX, pc = Dan2NorthLink.PillarC, ph = Dan2NorthLink.PillarHalf;
            var pillars = new List<Box>();
            foreach (var (g, z, h) in new[] { ("G3", Dan2NorthLink.G3Z, 0.0), ("G2", Dan2NorthLink.G2Z, Dan2NorthLink.HU) })
                foreach (var sx in new[] { -1, 1 })
                {
                    float cx = (float)(gx + sx * pc);
                    pillars.Add(new Box { name = $"{g} の{(sx > 0 ? "東" : "西")}の柱", min = new Vector3(cx - (float)ph, (float)h, (float)(z - ph)), max = new Vector3(cx + (float)ph, (float)h + 1.95f, (float)(z + ph)) });
                    pillars.Add(new Box { name = $"{g} の{(sx > 0 ? "東" : "西")}の柱の笠", min = new Vector3(cx - 0.22f, (float)h + 1.95f, (float)z - 0.22f), max = new Vector3(cx + 0.22f, (float)h + 2.03f, (float)z + 0.22f) });
                }
            Box B(string n, double x0, double z0, double x1, double z1, double y0 = -10, double y1 = 10) => new Box { name = n, min = new Vector3((float)x0, (float)y0, (float)z0), max = new Vector3((float)x1, (float)y1, (float)z1) };
            double gc = Dan2NorthLink.GateClear / 2;
            var passages = new List<Box>
            {
                B("G3 の通れる幅（4.0）", gx - gc, Dan2NorthLink.G3Z - 1.5, gx + gc, Dan2NorthLink.G3Z + 1.5), B("G2 の通れる幅（4.0）", gx - gc, Dan2NorthLink.G2Z - 1.5, gx + gc, Dan2NorthLink.G2Z + 1.5),
                B("階段の通れる幅（3.0。上と下の平らな所 0.75 を含む）", gx - Dan2NorthLink.StairClear / 2, Dan2NorthLink.SZ0 - 0.75, gx + Dan2NorthLink.StairClear / 2, Dan2NorthLink.SZ1 + 0.75),
                B("下の坂の通れる幅（2.4）", Dan2NorthLink.RX0, Dan2NorthLink.LRZ0 + Dan2NorthLink.Strip, Dan2NorthLink.RX1, Dan2NorthLink.LRZ1 - Dan2NorthLink.Strip),
                B("上の坂の通れる幅（2.4）", Dan2NorthLink.RX0, Dan2NorthLink.URZ0 + Dan2NorthLink.Strip, Dan2NorthLink.RX1, Dan2NorthLink.URZ1 - Dan2NorthLink.Strip),
                B("折り返し（3.0）", Dan2NorthLink.RX1, Dan2NorthLink.LRZ0 + Dan2NorthLink.Strip, Dan2NorthLink.TX1 - Dan2NorthLink.Strip, Dan2NorthLink.URZ1 - Dan2NorthLink.Strip),
            };
            // 扉の動く範囲（引き戸 2枚の厚み ±0.02、高さ 1.60。Gate と同じ位置）と、柵の帯（学校の柵 ±0.038・高さ 1.80、区画の柵、競技場の北の柵 ±0.035・高さ 1.0）
            double dFrom = gx - gc - 0.05, dTo = gx + pc + ph + 0.10 + 2.10;
            var df = new List<Box>
            {
                B("G2 の扉の動く範囲", dFrom, Dan2NorthLink.G2Z + 0.13 - 0.02, dTo, Dan2NorthLink.G2Z + 0.19 + 0.02, Dan2NorthLink.HU, Dan2NorthLink.HU + 1.6),
                B("G3 の扉の動く範囲", dFrom, Dan2NorthLink.G3Z - 0.22 - 0.02, dTo, Dan2NorthLink.G3Z - 0.16 + 0.02, 0, 1.6),
                B("学校の柵（G2 の西）", -33.6, Dan2NorthLink.G2Z - 0.038, gx - pc - ph, Dan2NorthLink.G2Z + 0.038, -1, Dan2NorthLink.HU + 1.8),
                B("学校の柵（G2 の東）", gx + pc + ph, Dan2NorthLink.G2Z - 0.038, 91.0, Dan2NorthLink.G2Z + 0.038, -1, Dan2NorthLink.HU + 1.8),
                B("連絡の区画の柵（西）", Dan2NorthLink.ZX0 - 0.038, Dan2NorthLink.G3Z, Dan2NorthLink.ZX0 + 0.038, Dan2NorthLink.G2Z, -1, Dan2NorthLink.HU + 1.8),
                B("連絡の区画の柵（東）", Dan2NorthLink.ZX1 - 0.038, Dan2NorthLink.G3Z, Dan2NorthLink.ZX1 + 0.038, Dan2NorthLink.G2Z, -1, Dan2NorthLink.HU + 1.8),
                B("競技場の北の柵（G3 の西）", -91.8, Dan2NorthLink.G3Z - 0.035, gx - SeasideCompact.NorthGateOuterM, Dan2NorthLink.G3Z + 0.035, -1, 1.0),
                B("競技場の北の柵（G3 の東）", gx + SeasideCompact.NorthGateOuterM, Dan2NorthLink.G3Z - 0.035, 91.8, Dan2NorthLink.G3Z + 0.035, -1, 1.0),
            };
            return (rails, pillars, passages, df);
        }


        // ================= 2026-12-20（その3c-2 B-4）：東側の点検 =================
        public static List<string> EastDetail = new List<string>();
        static void EastRows(List<(string name, int n, string note)> rows, List<Line> lines)
        {
            var det = new List<string>(); var roads = SeasidePlan.Shape.roads.Select(r => r.pts.Select(M).ToList()).ToList();
            int Cr(List<Vector2> route) { int c = 0; for (int i = 1; i < route.Count; i++) foreach (var rd in roads) for (int j = 1; j < rd.Count; j++) if (Cross(route[i - 1], route[i], rd[j - 1], rd[j])) c++; return c; }
            bool InSchool(Vector2 p) => p.x > Dan2EastSide.SX0 + 0.1 && p.x < Dan2EastSide.SX1 - 0.1 && p.y > Dan2EastSide.SZ0 + 0.1 && p.y < Dan2EastSide.SZ1 - 0.1;
            // ① 広場 → 東口 → 待機所・集合の場所（町の人・選手。学校の中を通らない）
            var p01 = lines.First(l => l.name.StartsWith("P01")); var plaza = new Vector2(206.6f, 0f); var start = p01.pts.OrderBy(p => (p - plaza).magnitude).First();
            int bad1 = 0; var g4 = new Vector2((float)Dan2EastSide.G4X, 0f);
            foreach (var (n, to) in new[] { ("待機所のテントの前", new Vector2((float)Dan2EastSide.WaitBranchEndXM, (float)Dan2EastSide.WaitBranchZM)), ("集合の場所", new Vector2(48f, 47f)) })
            {
                var (len, route) = Route(lines, start, to, true);
                if (double.IsInfinity(len)) { bad1++; det.Add($"① 広場 → {n}：行けない"); continue; }
                bool viaG4 = route.Any(p => (p - g4).magnitude < 3f), school = route.Any(InSchool); if (!viaG4 || school) bad1++;
                det.Add($"① 広場 → 東口 → {n}：{len:F1}m・車道を渡る {Cr(route)}・東口を通る {(viaG4 ? "はい" : "いいえ")}・学校の中 {(school ? "通る" : "通らない")}");
            }
            rows.Add(("行けるか：広場 → 東口 → 待機所・集合の場所（学校の中を通らない）", bad1, string.Join("／", det.Where(d => d.StartsWith("①")))));
            // ② 道路の歩道 → 正門 → 3つの棟
            var (xe, _) = Dan2EastSide.MainPathEnd; var sw = new Vector2((float)xe, (float)((Dan2EastSide.PMz0 + Dan2EastSide.PMz1) / 2)); int bad2 = 0; var g1 = new Vector2((float)Dan2EastSide.G1X, (float)Dan2EastSide.G1Z);
            foreach (var b in SeasidePlan.Buildings.Where(b => b.kind == "学校"))
            {
                var (len, route) = Route(lines, sw, M(b.door), true);
                if (double.IsInfinity(len)) { bad2++; det.Add($"② 歩道 → 正門 → {b.label}：行けない"); continue; }
                bool viaG1 = route.Any(p => (p - g1).magnitude < 3f); if (!viaG1) bad2++;
                det.Add($"② 歩道 → 正門 → {b.label}：{len:F1}m・車道を渡る {Cr(route)}");
            }
            rows.Add(("行けるか：道路の歩道 → 正門 → 3つの棟", bad2, string.Join("／", det.Where(d => d.StartsWith("②")))));
            // 門をぜんぶ閉めたとき：学校の柵 1周の切れ目（門を除く）と、門のない所で学校の柵を横切る道
            double x0 = Dan2EastSide.SX0, x1 = Dan2EastSide.SX1, z0 = Dan2EastSide.SZ0, z1 = Dan2EastSide.SZ1;
            var cover = new List<(int side, double a, double b, string what)>(); // 辺 0 南（x）、1 東（z）、2 北（x）、3 西（z）
            int Side(Vector2 a, Vector2 b) => Math.Abs(a.y - z0) < 0.05 && Math.Abs(b.y - z0) < 0.05 ? 0 : Math.Abs(a.x - x1) < 0.05 && Math.Abs(b.x - x1) < 0.05 ? 1 : Math.Abs(a.y - z1) < 0.05 && Math.Abs(b.y - z1) < 0.05 ? 2 : Math.Abs(a.x - x0) < 0.05 && Math.Abs(b.x - x0) < 0.05 ? 3 : -1;
            void Add(Vector2 a, Vector2 b, string w) { int s = Side(a, b); if (s < 0) return; double u0 = s % 2 == 0 ? a.x : a.y, u1 = s % 2 == 0 ? b.x : b.y; cover.Add((s, Math.Min(u0, u1) - 0.03, Math.Max(u0, u1) + 0.03, w)); }
            foreach (var (line, obj, a, b, forced) in Dan2NorthLink.FenceSections()) Add(a, b, obj);
            foreach (var (n, a, b, _, _) in Dan2EastSide.FenceLines()) Add(a, b, n);
            double gx = Dan2NorthLink.GX, gpc = Dan2NorthLink.PillarC + Dan2NorthLink.PillarHalf; cover.Add((0, gx - gpc, gx + gpc, "G2"));
            double gz = Dan2EastSide.G1Z, g1c = Dan2EastSide.G1PillarC + Dan2EastSide.PillarHalf; cover.Add((1, gz - g1c, gz + g1c, "G1"));
            int gaps = 0; var gapList = new List<string>();
            for (int s = 0; s < 4; s++)
            {
                double lo = s % 2 == 0 ? x0 : z0, hi = s % 2 == 0 ? x1 : z1; var iv = cover.Where(c => c.side == s).OrderBy(c => c.a).ToList(); double cur = lo;
                foreach (var c in iv) { if (c.a > cur + 0.02) { gaps++; gapList.Add($"辺{s} {cur:F2}〜{c.a:F2}"); } cur = Math.Max(cur, c.b); }
                if (cur < hi - 0.02) { gaps++; gapList.Add($"辺{s} {cur:F2}〜{hi:F2}"); }
            }
            rows.Add(("門をぜんぶ閉めたとき：学校の柵 1周の切れ目（門を除く）", gaps, string.Join(" ", gapList) + $" 区間 {cover.Count}"));
            var sides = new[] { (new Vector2((float)x0, (float)z0), new Vector2((float)x1, (float)z0)), (new Vector2((float)x1, (float)z0), new Vector2((float)x1, (float)z1)), (new Vector2((float)x1, (float)z1), new Vector2((float)x0, (float)z1)), (new Vector2((float)x0, (float)z1), new Vector2((float)x0, (float)z0)) };
            int through = 0; var thrList = new List<string>();
            foreach (var l in lines) for (int i = 1; i < l.pts.Count; i++) for (int s = 0; s < 4; s++)
                    {
                        var (a, b) = sides[s]; var p = l.pts[i - 1]; var q = l.pts[i];
                        if (!Cross(p, q, a, b)) continue; var r = q - p; var t2 = b - a; float den = r.x * t2.y - r.y * t2.x; float t = ((a.x - p.x) * t2.y - (a.y - p.y) * t2.x) / den; var x = p + r * t;
                        bool inGate = (s == 0 && Math.Abs(x.x - gx) < Dan2NorthLink.GateClear / 2) || (s == 1 && Math.Abs(x.y - gz) < Dan2EastSide.G1Clear / 2);
                        if (!inGate) { through++; if (thrList.Count < 6) thrList.Add($"{l.name}（{x.x:F1},{x.y:F1}）"); }
                    }
            rows.Add(("門をぜんぶ閉めたとき：門のない所で、学校の柵を横切る道", through, string.Join("／", thrList)));
            // 予備の場所：新しい道の線・門が入る
            int inRes = 0; var resList = new List<string>();
            foreach (var (rn, rx0, rz0, rx1, rz1) in Dan2EastSide.Reserves)
            {
                var rect = Rect.MinMaxRect((float)rx0, (float)rz0, (float)rx1, (float)rz1);
                foreach (var l in lines.Where(l => l.mine)) for (int i = 1; i < l.pts.Count; i++) { var a = l.pts[i - 1]; var b = l.pts[i]; int k = Math.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.25f)); bool hit = false; for (int q = 0; q <= k && !hit; q++) { var p = Vector2.Lerp(a, b, q / (float)k); var e = new Rect(rect.xMin - (float)l.width / 2, rect.yMin - (float)l.width / 2, rect.width + (float)l.width, rect.height + (float)l.width); if (e.Contains(p)) hit = true; } if (hit) { inRes++; resList.Add($"{rn}×{l.name}"); break; } }
                foreach (var (gn, gp) in new[] { ("正門 G1", g1), ("東口 G4", g4) }) if (rect.Contains(gp)) { inRes++; resList.Add($"{rn}×{gn}"); }
            }
            rows.Add(("予備の場所（車の門 G5・G7、学校の受付、選手のトイレ）に、新しい道・門がある", inRes, string.Join("／", resList)));
            det.Add("学校の柵の区間：" + string.Join("・", cover.Select(c => $"{c.what}")));
            EastDetail = det;
        }

        public static List<string> RailEndDetail = new List<string>();
        static void RailEndRows(List<(string name, int n, string note)> rows)
        {
            var (rails, pillars, passages, df) = EndZone(); var det = new List<string>();
            // ① 管どうし・管と柱・端の返しどうし（ちがう手すりの間）と、手すりと門の柱
            int over = 0; var overList = new List<string>(); var groups = rails.Select(p => p.group).Distinct().ToList();
            var pairMin = new Dictionary<string, (float gap, string a, string b)>();
            for (int i = 0; i < rails.Count; i++) for (int j = i + 1; j < rails.Count; j++)
                {
                    if (rails[i].group == rails[j].group) continue; float g = Gap(rails[i], rails[j]); string key = string.Join("／", new[] { rails[i].group, rails[j].group }.OrderBy(s => s));
                    if (!pairMin.TryGetValue(key, out var pm) || g < pm.gap) pairMin[key] = (g, rails[i].kind, rails[j].kind);
                    if (g < 0) { over++; if (overList.Count < 6) overList.Add($"{rails[i].group}の{rails[i].kind}×{rails[j].group}の{rails[j].kind} {g * 100:F1}cm"); }
                }
            foreach (var p in rails) foreach (var b in pillars) { float g = Gap(p, b); string key = $"{p.group}／門の柱"; if (!pairMin.TryGetValue(key, out var pm) || g < pm.gap) pairMin[key] = (g, p.kind, b.name); if (g < 0) { over++; if (overList.Count < 6) overList.Add($"{p.group}の{p.kind}×{b.name} {g * 100:F1}cm"); } }
            foreach (var kv in pairMin.OrderBy(k => k.Value.gap)) det.Add($"いちばん近い：{kv.Key}（{kv.Value.a}・{kv.Value.b}）{kv.Value.gap * 100:F1}cm");
            rows.Add(("手すりの端：管どうし・管と柱・端の返しどうし・手すりと門の柱が重なる（北側のつなぎ）", over, string.Join("／", overList) + $" 形の芯 {rails.Count}"));
            // ② 端の返しが、通れる幅に入る（平面で）
            int inPass = 0; var passList = new List<string>(); float minPass = float.MaxValue; string minPassAt = "";
            foreach (var p in rails.Where(r => r.kind == "端の返し")) foreach (var b in passages) { float g = Gap(p, b, true); if (g < minPass) { minPass = g; minPassAt = $"{p.group}×{b.name}"; } if (g < 0) { inPass++; if (passList.Count < 6) passList.Add($"{p.group}×{b.name} {g * 100:F1}cm"); } }
            rows.Add(("手すりの端：端の返しが、門・階段・坂・折り返しの通れる幅に入る", inPass, string.Join("／", passList) + $" いちばん近い {minPassAt} {minPass * 100:F1}cm"));
            det.Add($"端の返しと通れる幅：いちばん近い {minPassAt} {minPass * 100:F1}cm");
            // ③ 手すりの端（端の返しと、端の柱）が、柵・扉の動く範囲に入る
            int inDf = 0; var dfList = new List<string>(); float minDf = float.MaxValue; string minDfAt = "";
            var endParts = rails.Where(r => r.kind == "端の返し").ToList();
            foreach (var rl in Dan2NorthLink.RampLines) { var ps = Dan2NorthLink.RailPosts(rl); foreach (var e in new[] { ps[0], ps[ps.Count - 1] }) endParts.AddRange(rails.Where(r => r.group == rl.name && r.kind == "柱" && Mathf.Abs(r.pts[0].x - e.x) < 1e-4f && Mathf.Abs(r.pts[0].z - e.y) < 1e-4f)); }
            foreach (var p in endParts) foreach (var b in df) { float g = Gap(p, b); if (g < minDf) { minDf = g; minDfAt = $"{p.group}の{p.kind}×{b.name}"; } if (g < 0) { inDf++; if (dfList.Count < 6) dfList.Add($"{p.group}の{p.kind}×{b.name} {g * 100:F1}cm"); } }
            rows.Add(("手すりの端：端の返し・端の柱が、柵・門の扉の動く範囲に入る", inDf, string.Join("／", dfList) + $" いちばん近い {minDfAt} {minDf * 100:F1}cm"));
            det.Add($"手すりの端と柵・扉：いちばん近い {minDfAt} {minDf * 100:F1}cm");
            RailEndDetail = det;
        }
        public static List<string> GradeDetail = new List<string>(), ReachDetail = new List<string>();
        public static List<(string n, Vector2 m, double foot, double ground)> FeetDetail = new List<(string, Vector2, double, double)>();

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float D(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            float d1 = D(c, d, a), d2 = D(c, d, b), d3 = D(a, b, c), d4 = D(a, b, d); return d1 * d2 < 0 && d3 * d4 < 0;
        }

        /// <summary>柱の位置（m）を、柵・手すりの形の名前から（Dan2NorthLink と同じ並べ方を、もう一度計算する）。</summary>
        public static List<Vector2> PostPlan(string meshObjName) => Dan2NorthLink.PostPlanFor(meshObjName);

        /// <summary>道の網の、いちばん短い道（m）。端が、ほかの道の帯の中にあれば、そこでつなぐ。線と線の交わりもつなぐ。stairs＝false なら、階段の区間を使わない。</summary>
        public static (double len, List<Vector2> route) Route(List<Line> lines, Vector2 from, Vector2 to, bool stairs)
        {
            var nodes = new List<Vector2>(); var adj = new List<List<(int j, double w)>>();
            int Node(Vector2 p) { for (int i = 0; i < nodes.Count; i++) if ((nodes[i] - p).sqrMagnitude < 1e-6f) return i; nodes.Add(p); adj.Add(new List<(int, double)>()); return nodes.Count - 1; }
            void Edge(int a, int b) { double w = (nodes[a] - nodes[b]).magnitude; adj[a].Add((b, w)); adj[b].Add((a, w)); }
            // 点を足す所：各線の頂点、ほかの線の端からいちばん近い点、線と線の交わり
            var extra = lines.Select(l => new List<(int seg, float t, Vector2 p)>()).ToList();
            for (int li = 0; li < lines.Count; li++)
                foreach (var end in new[] { lines[li].pts[0], lines[li].pts[lines[li].pts.Count - 1] })
                    for (int oi = 0; oi < lines.Count; oi++)
                    {
                        if (oi == li) continue; var o = lines[oi];
                        for (int s = 1; s < o.pts.Count; s++) { double d = SegDist(end, o.pts[s - 1], o.pts[s], out var at); if (d < o.width * 0.5 + 0.5) { var ab = o.pts[s] - o.pts[s - 1]; float t = ab.sqrMagnitude < 1e-9f ? 0 : Vector2.Dot(at - o.pts[s - 1], ab) / ab.sqrMagnitude; extra[oi].Add((s, t, at)); } }
                    }
            for (int li = 0; li < lines.Count; li++) for (int oi = li + 1; oi < lines.Count; oi++)
                    for (int s = 1; s < lines[li].pts.Count; s++) for (int r = 1; r < lines[oi].pts.Count; r++)
                        {
                            var a = lines[li].pts[s - 1]; var b = lines[li].pts[s]; var c = lines[oi].pts[r - 1]; var d = lines[oi].pts[r];
                            var rr = b - a; var ss = d - c; float den = rr.x * ss.y - rr.y * ss.x; if (Mathf.Abs(den) < 1e-8f) continue;
                            float t = ((c.x - a.x) * ss.y - (c.y - a.y) * ss.x) / den, u = ((c.x - a.x) * rr.y - (c.y - a.y) * rr.x) / den;
                            if (t < 0 || t > 1 || u < 0 || u > 1) continue; var x = a + rr * t; extra[li].Add((s, t, x)); extra[oi].Add((r, u, x));
                        }
            var ends = new List<(int a, int b)>();
            for (int li = 0; li < lines.Count; li++)
            {
                var l = lines[li]; int prev = -1;
                for (int s = 0; s < l.pts.Count; s++)
                {
                    if (s > 0)
                        foreach (var e in extra[li].Where(e => e.seg == s).OrderBy(e => e.t)) { int n = Node(e.p); if (prev >= 0 && n != prev && Allowed(l, nodes[prev], nodes[n], stairs)) Edge(prev, n); prev = n; }
                    int m = Node(l.pts[s]); if (prev >= 0 && m != prev && Allowed(l, nodes[prev], nodes[m], stairs)) Edge(prev, m); prev = m;
                }
                foreach (var end in new[] { l.pts[0], l.pts[l.pts.Count - 1] }) { int ne = Node(end); foreach (var e in extra.SelectMany((x, oi) => x.Where(q => oi != li).Select(q => q.p))) if ((e - end).magnitude < Math.Max(l.width, 3.0)) { int n2 = Node(e); if (n2 != ne) Edge(ne, n2); } }
            }
            int start = nodes.Select((p, i) => (p, i)).OrderBy(q => (q.p - from).magnitude).First().i, goal = nodes.Select((p, i) => (p, i)).OrderBy(q => (q.p - to).magnitude).First().i;
            if ((nodes[start] - from).magnitude > 3 || (nodes[goal] - to).magnitude > 3) return (double.PositiveInfinity, null);
            var dist = Enumerable.Repeat(double.PositiveInfinity, nodes.Count).ToArray(); var from_ = new int[nodes.Count]; var done = new bool[nodes.Count]; dist[start] = 0;
            for (int it = 0; it < nodes.Count; it++)
            {
                int u = -1; for (int i = 0; i < nodes.Count; i++) if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i; if (u < 0 || double.IsInfinity(dist[u])) break; done[u] = true;
                foreach (var (j, w) in adj[u]) if (dist[u] + w < dist[j]) { dist[j] = dist[u] + w; from_[j] = u; }
            }
            if (double.IsInfinity(dist[goal])) return (double.PositiveInfinity, null);
            var route = new List<Vector2>(); for (int v = goal; ; v = from_[v]) { route.Add(nodes[v]); if (v == start) break; }
            route.Reverse(); return (dist[goal] + (nodes[start] - from).magnitude, route);
        }
        static bool Allowed(Line l, Vector2 a, Vector2 b, bool stairs)
        {
            if (stairs || !l.stairs.HasValue) return true;
            double lo = Math.Min(a.y, b.y), hi = Math.Max(a.y, b.y); return !(hi > l.stairs.Value.z0 + 0.01 && lo < l.stairs.Value.z1 - 0.01 && Math.Abs(a.x - Dan2NorthLink.GX) < 2);
        }
    }
}
