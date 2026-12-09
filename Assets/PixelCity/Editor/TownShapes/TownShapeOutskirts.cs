using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using T = PixelCity.EditorTools.TownLayoutBase;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊C（2026-12-09 描き込みと車と街の直し）：街の外周（マップの外、0.5〜24マス）に、何もない芝生が画面いっぱいに写らないよう、
    /// 畑（土と作物の列）、柵で囲った空き地（草地。石・切り株・低木）、生け垣の列、木立を置く。塊F で地形を入れる前提の仮の物。
    /// - 置く場所は、外周に並べた候補の長方形（6×4マス）から、マップの外へ延ばした道の帯にかからない物を選ぶ（3つに2つを畑、1つを空き地。マップの外 4.2マスと 11.5マスの2列）。
    /// - 木は 1.6マスおきの点を少しずらし、外ほど多く（35%〜75%）、道・畑・空き地から離して置く（上限 MaxTrees。2026-12-09 に 60 → 110 本。110本では俯瞰が約10 fps 下がったので一度 60 にしたが、Burst で軽くした分で戻した）。
    /// - 乱数の種は街の種＋7（いつも同じ配置）。
    /// </summary>
    public static class TownShapeOutskirts
    {
        /// <summary>木立の上限。2026-12-09 人物と車の直し 塊E：カメラを向く板の頂点の計算を Burst にして軽くなった分で、60 → 110 本に戻した（★。俯瞰の fps はエディタで 48.6 → 45.1）。</summary>
        public static int MaxTrees = 110;

        static float DistToPoly(ShapePoly poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < poly.p.Count; i++)
            {
                var a = poly.p[i - 1]; var e = poly.p[i] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-8f, e.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + e * t));
            }
            return best;
        }

        public static bool ClearOfRoads(TownShapeBuilder.Built B, Vector2 p, float margin)
        {
            for (int k = 0; k < B.L.roads.Count; k++) if (DistToPoly(B.polys[k], p) < B.L.roads[k].Band + margin) return false;
            return true;
        }

        static bool RectClear(TownShapeBuilder.Built B, Vector2 c, Vector2 ax, float hx, float hz, float margin)
        {
            var az = ShapePoly.Left(ax);
            for (float u = -1f; u <= 1.01f; u += 0.25f)
                for (float v = -1f; v <= 1.01f; v += 0.5f)
                    if (!ClearOfRoads(B, c + ax * hx * u + az * hz * v, margin)) return false;
            return true;
        }

        public sealed class Lot { public Vector2 c, ax; public float hx, hz; public bool field; public List<Vector2> Poly() { var az = ShapePoly.Left(ax); return new List<Vector2> { c - ax * hx - az * hz, c + ax * hx - az * hz, c + ax * hx + az * hz, c - ax * hx + az * hz }; } }

        /// <summary>畑と空き地の場所を決め、畑は街の区域（ShapeArea の Field）に足す（地面の土と作物の列は、今の処理で作られる）。</summary>
        public static List<Lot> AddAreas(TownShapeBuilder.Built B)
        {
            var L = B.L; var lots = new List<Lot>();
            const float hx = 3f, hz = 2f;
            var cands = new List<(Vector2 c, Vector2 ax)>();
            foreach (float out0 in new[] { 4.2f, 11.5f })
            foreach (float t in new[] { 0.18f, 0.5f, 0.82f })
            {
                cands.Add((new Vector2(L.W * t, -out0), Vector2.right));
                cands.Add((new Vector2(L.W * t, L.H + out0), Vector2.right));
                cands.Add((new Vector2(-out0, L.H * t), Vector2.up));
                cands.Add((new Vector2(L.W + out0, L.H * t), Vector2.up));
            }
            foreach (var (c, ax) in cands)
            {
                if (!RectClear(B, c, ax, hx, hz, 0.6f)) continue;
                if (lots.Any(o => Vector2.Distance(o.c, c) < 7f)) continue;
                lots.Add(new Lot { c = c, ax = ax, hx = hx, hz = hz, field = lots.Count % 3 != 2 }); // 3つに2つは畑、1つは柵で囲った空き地
                if (lots.Count >= 12) break;
            }
            int n = 0;
            foreach (var l in lots.Where(l => l.field)) L.areas.Add(new ShapeArea($"外周の畑 {++n}", ShapeAreaKind.Field, l.Poly()));
            return lots;
        }

        static NaturePlacement P(string label, string prefab, Vector2 p, float yaw, float scale = 1f) => new NaturePlacement { label = label, prefab = prefab, position = new Vector3(p.x, 0f, p.y), yaw = yaw, scale = scale };

        public static void Place(TownShapeBuilder.Built B, List<Lot> lots, List<string> log)
        {
            var L = B.L; var rng = new System.Random(L.Seed + 7);
            int fences = 0, lotProps = 0, hedges = 0, trees = 0;
            // 柵で囲った空き地：まわりに柵（2マスの板。表の真ん中に、1枚分の入口）、中に石・切り株・低木
            foreach (var l in lots.Where(l => !l.field))
            {
                var az = ShapePoly.Left(l.ax);
                var corners = l.Poly();
                for (int e = 0; e < 4; e++)
                {
                    var a = corners[e]; var b2 = corners[(e + 1) % 4]; var dir = (b2 - a).normalized; float len = Vector2.Distance(a, b2);
                    float yaw = Mathf.Atan2(dir.y, dir.x) * -Mathf.Rad2Deg; // 柵のローカル +X を dir に
                    for (float s = 0f; s + 2f <= len + 0.01f; s += 2f)
                    {
                        if (e == 0 && Mathf.Abs(s + 1f - len * 0.5f) < 1.1f) continue; // 入口
                        B.props.Add(P("外周の空き地の柵", "Fence01_200", a + dir * s, yaw)); fences++;
                    }
                }
                string[] stuff = { "RockSet01", "Stump01", "Shrub01", "Log01", "Shrub01" };
                for (int i = 0; i < 6; i++)
                {
                    var p = l.c + l.ax * (float)((rng.NextDouble() - 0.5) * 2 * (l.hx - 0.6)) + az * (float)((rng.NextDouble() - 0.5) * 2 * (l.hz - 0.6));
                    B.nature.Add(P("外周の空き地", stuff[i % stuff.Length], p, rng.Next(360))); lotProps++;
                }
            }
            // 生け垣の列：マップの縁のすぐ外に、2マスおきの低木を4列（道にかからない所だけ）
            foreach (var (a, b2) in new[] { (new Vector2(2f, -0.9f), new Vector2(L.W - 2f, -0.9f)), (new Vector2(2f, L.H + 0.9f), new Vector2(L.W - 2f, L.H + 0.9f)), (new Vector2(-0.9f, 2f), new Vector2(-0.9f, L.H - 2f)), (new Vector2(L.W + 0.9f, 2f), new Vector2(L.W + 0.9f, L.H - 2f)) })
            {
                var dir = (b2 - a).normalized; float len = Vector2.Distance(a, b2);
                for (float s = 0f; s <= len; s += 1.8f)
                {
                    var p = a + dir * s;
                    if (!ClearOfRoads(B, p, 0.7f) || lots.Any(l => Vector2.Distance(l.c, p) < 4f)) continue;
                    if ((int)(s / 6f) % 2 == 1) continue; // 6マスごとに、あける
                    B.nature.Add(P("外周の生け垣", "Hedge01", p, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + 90f)); hedges++;
                }
            }
            // 木立
            string[] treeKinds = { "Conifer01", "Tree01", "Conifer01", "Tree01", "BlossomTree01", "Conifer01" };
            var placed = new List<Vector2>();
            // 候補の点（1.6マスおき、少しずらす）を並べ、混ぜてから順に試す（南から順に試すと、上限に南の側だけで達したため）
            var cand = new List<Vector2>();
            for (float z = -24f; z <= L.H + 24f; z += 1.6f)
                for (float x = -24f; x <= L.W + 24f; x += 1.6f)
                    cand.Add(new Vector2(x + (float)(rng.NextDouble() - 0.5) * 1.2f, z + (float)(rng.NextDouble() - 0.5) * 1.2f));
            for (int i = cand.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var tmp = cand[i]; cand[i] = cand[j]; cand[j] = tmp; }
            foreach (var p in cand)
            {
                if (trees >= MaxTrees) break;
                {
                    float outDist = Mathf.Max(Mathf.Max(-p.x, p.x - L.W), Mathf.Max(-p.y, p.y - L.H));
                    if (outDist < 1.8f) continue;
                    double chance = 0.10 + 0.30 * Mathf.Clamp01(outDist / 24f);
                    if (rng.NextDouble() > chance) continue;
                    if (!ClearOfRoads(B, p, 1.0f)) continue;
                    if (lots.Any(l => Mathf.Abs(Vector2.Dot(p - l.c, l.ax)) < l.hx + 1.0f && Mathf.Abs(Vector2.Dot(p - l.c, ShapePoly.Left(l.ax))) < l.hz + 1.0f)) continue;
                    if (placed.Any(q => Vector2.Distance(q, p) < 1.2f)) continue;
                    placed.Add(p);
                    B.nature.Add(P("外周の木立", treeKinds[rng.Next(treeKinds.Length)], p, rng.Next(360), 0.9f + (float)rng.NextDouble() * 0.3f)); trees++;
                }
            }
            log.Add($"外周：畑 {lots.Count(l => l.field)}、柵で囲った空き地 {lots.Count(l => !l.field)}（柵 {fences}、中の物 {lotProps}）、生け垣 {hedges}、木立の木 {trees}");
        }
    }
}
