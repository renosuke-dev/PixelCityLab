using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊C（2026-12-08 描き込みと車と街の直し）：街の形の地面を、機械で点検する。
    /// 地面の Prefab（{Id}_Ground）のメッシュの、上を向いた三角形を、1/16 マスの升に塗る（マテリアルで種類を分ける：車道・歩道・縁石・敷石・土・芝生）。
    /// 数える物：
    ///  ①重なり：車道と、歩道・縁石の上面・敷石・土が、同じ升にある（歩道や縁石が車道にかかっている、縁石が車道の中へ出ている）。
    ///  ②敷石・土と歩道の重なり（広場・駐車場・畑が歩道にかかっている）。
    ///  ③歩道の途切れ：車道の升のとなり（4方向）が、芝生か何もない（車道が縁石なしで芝生に接している）。マップの外へ延ばした道は数えない。
    /// 見つけた升を、つながりごとにまとめ、数と場所（中心の座標と、いちばん近い節の名前）を返す。
    /// </summary>
    public static class TownShapeCheck
    {
        public const float Cell = 1f / 16f;
        enum K { None = 0, Grass = 1, Road = 2, Walk = 4, Curb = 8, Paving = 16, Soil = 32 }

        public sealed class Result
        {
            public int overlapRW, overlapPW, gaps; public int cellsRW, cellsPW, cellsGap;
            public List<string> lines = new List<string>();
            public override string ToString() => $"車道と歩道・縁石・敷石の重なり {overlapRW}か所（{cellsRW}升）、敷石・土と歩道の重なり {overlapPW}か所（{cellsPW}升）、歩道の途切れ {gaps}か所（{cellsGap}升）";
        }

        public static Result Run(TownShapeLayout L, string prefabPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh; var mats = go.GetComponent<MeshRenderer>().sharedMaterials;
            int nx = Mathf.CeilToInt(L.W / Cell), nz = Mathf.CeilToInt(L.H / Cell);
            var g = new K[nx * nz]; var gi = new K[nx * nz]; // g：升の中心が三角形の中（重なりを数える）、gi：境目の升も含める（途切れを数える。三角形の境目のすき間を、途切れと数えないため）
            var v = mesh.vertices; var nrm = mesh.normals;
            for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
            {
                string m = mats[s] != null ? mats[s].name : "";
                K kind = m.Contains("Road") ? K.Road : m.Contains("Sidewalk") ? K.Walk : m.Contains("StoneBlock") || m.Contains("Curb") ? K.Curb : m.Contains("Paving") ? K.Paving : m.Contains("Soil") ? K.Soil : m.Contains("Grass") ? K.Grass : K.None;
                if (kind == K.None) continue;
                var tris = mesh.GetTriangles(s);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
                    var fn = Vector3.Cross(b - a, c - a); if (fn.sqrMagnitude < 1e-12f || Mathf.Abs(fn.normalized.y) < 0.9f) continue; // 上を向いた面だけ
                    Raster(g, nx, nz, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z), kind, 1e-4f);
                    Raster(gi, nx, nz, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z), kind, -0.6f);
                }
            }
            var res = new Result();
            // ① ② ③ の升
            var mRW = new bool[g.Length]; var mPW = new bool[g.Length]; var mGap = new bool[g.Length];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    var k = g[j * nx + i];
                    if ((k & K.Road) != 0 && (k & (K.Walk | K.Curb | K.Paving | K.Soil)) != 0) mRW[j * nx + i] = true;
                    if ((k & K.Walk) != 0 && (k & (K.Paving | K.Soil)) != 0) mPW[j * nx + i] = true;
                    if ((k & K.Road) != 0 && i > 1 && j > 1 && i < nx - 2 && j < nz - 2)
                        foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            var kk = gi[(j + dj) * nx + i + di];
                            if ((kk & (K.Road | K.Walk | K.Curb | K.Paving | K.Soil)) == 0) { mGap[j * nx + i] = true; break; }
                        }
                }
            (res.overlapRW, res.cellsRW) = Clusters(L, mRW, nx, nz, "車道と歩道・縁石・敷石の重なり", res.lines);
            (res.overlapPW, res.cellsPW) = Clusters(L, mPW, nx, nz, "敷石・土と歩道の重なり", res.lines);
            (res.gaps, res.cellsGap) = Clusters(L, mGap, nx, nz, "歩道の途切れ（車道が芝生に接する）", res.lines);
            return res;
        }

        static void Raster(K[] g, int nx, int nz, Vector2 a, Vector2 b, Vector2 c, K kind, float margin)
        {
            float minx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxx = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float minz = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxz = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            float ex = margin < 0f ? -margin * Cell : 0f; minx -= ex; maxx += ex; minz -= ex; maxz += ex;
            int i0 = Mathf.Max(0, Mathf.FloorToInt(minx / Cell)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt(maxx / Cell));
            int j0 = Mathf.Max(0, Mathf.FloorToInt(minz / Cell)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt(maxz / Cell));
            float Edge(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            float area = Edge(a, b, c); if (Mathf.Abs(area) < 1e-9f) return;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    var p = new Vector2((i + 0.5f) * Cell, (j + 0.5f) * Cell);
                    float w0 = Edge(b, c, p) / area, w1 = Edge(c, a, p) / area, w2 = Edge(a, b, p) / area;
                    // margin：正なら升の中心が三角形の内側（境目の升は数えない）。負なら、升の半分の幅（margin×升）まで外側も含める
                    if (margin > 0f) { if (w0 > margin && w1 > margin && w2 > margin) g[j * nx + i] |= kind; }
                    else if (Inside(a, b, c, p, -margin * Cell)) g[j * nx + i] |= kind;
                }
        }

        /// <summary>点 p が三角形の中か、三角形から d 以内にあるか。</summary>
        static bool Inside(Vector2 a, Vector2 b, Vector2 c, Vector2 p, float d)
        {
            float Edge(Vector2 q, Vector2 r, Vector2 s) => (r.x - q.x) * (s.y - q.y) - (r.y - q.y) * (s.x - q.x);
            float area = Edge(a, b, c);
            float w0 = Edge(b, c, p) / area, w1 = Edge(c, a, p) / area, w2 = Edge(a, b, p) / area;
            if (w0 >= 0f && w1 >= 0f && w2 >= 0f) return true;
            float Seg(Vector2 q, Vector2 r) { var e = r - q; float t = Mathf.Clamp01(Vector2.Dot(p - q, e) / Mathf.Max(1e-12f, e.sqrMagnitude)); return Vector2.Distance(p, q + e * t); }
            return Mathf.Min(Seg(a, b), Mathf.Min(Seg(b, c), Seg(c, a))) <= d;
        }

        static (int count, int cells) Clusters(TownShapeLayout L, bool[] m, int nx, int nz, string what, List<string> lines)
        {
            var seen = new bool[m.Length]; int count = 0, cells = 0;
            for (int s = 0; s < m.Length; s++)
            {
                if (!m[s] || seen[s]) continue;
                var q = new Queue<int>(); q.Enqueue(s); seen[s] = true; int n = 0; double sx = 0, sz = 0;
                while (q.Count > 0)
                {
                    int c = q.Dequeue(); n++; int ci = c % nx, cj = c / nx; sx += ci; sz += cj;
                    for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
                    {
                        int ii = ci + di, jj = cj + dj; if (ii < 0 || jj < 0 || ii >= nx || jj >= nz) continue;
                        int o = jj * nx + ii; if (m[o] && !seen[o]) { seen[o] = true; q.Enqueue(o); }
                    }
                }
                if (n < 2) continue; // 1升だけは、三角形の境目の丸めとして数えない
                count++; cells += n;
                var p = new Vector2((float)(sx / n + 0.5) * Cell, (float)(sz / n + 0.5) * Cell);
                var near = L.nodes.OrderBy(nd => Vector2.Distance(nd.p, p)).First();
                lines.Add($"{what}\t({p.x:F2}, {p.y:F2})\t{n}升（{n * Cell * Cell:F3}マス²）\t近い節：{near.name}（{Vector2.Distance(near.p, p):F1}マス）");
            }
            return (count, cells);
        }
    }
}
