using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3c 動く水。案24）：動く水のために、作るときに用意する物。水を動かす計算は Shaders/CapeWater.compute と Scripts/Cape/CapeWater.cs（再生中だけ）。
    /// - 底の高さの絵（cape_water_bed.exr。4ドットのます目）：R 底の高さ（ドット。砂浜の上は正）、G 沖の縁で、うねりに合わせる強さ（−1＝岩・岸壁の中）、BA 岩のますから、いちばん近い水のますの番号。
    /// - 動く海の面：8ドットのます目の、平らな面（形は、シェーダーが水位で上下させる）、砂浜の上の面、台の縁の断面。
    /// - 岩と岸壁の、水に当たる所の写し：水位が上がったときに、海の面より上の岩にも、水の色が付くように。動く水のときだけ描く。
    /// 海 A・海 B の形と絵は、変えない。
    /// </summary>
    public static partial class CapeSea
    {
        /// <summary>水を動かすます目（ドット）と、沖の縁の、うねりを入れて返る波を吸いとる幅（P）。</summary>
        public const int WaterCell = 4; const float Rim = 0.60f; const string WaterBed = "cape_water_bed.exr";

        static void BakeWater(Field g)
        {
            bool port = CapeHarbor.Here;
            const int K = WaterCell / 2; int w = (g.w + K - 1) / K, h = (g.h + K - 1) / K, n = w * h; var b = new float[n]; var open = new float[n]; var id = new int[n]; float cell = g.cell * K;
            for (int i = 0; i < n; i++)
            {
                int x = i % w, y = i / w; var q = new Vector2(g.r0 + (x + 0.5f) * cell, g.f0 + (y + 0.5f) * cell); float all = g.Read(g.all, q), kind = g.Read(g.kind, q); bool stone = kind < 0.75f && kind > 0.25f && all < 0f, quay = P.Inside(P.QuayP, q) || port && (CapeHarbor.InMole(q) || CapeHarbor.InPile(q)), sand = !quay && !stone && P.Inside(P.Beach, q), land = stone || quay || all < 0f && !sand || P.Inside(P.UpP, q) && P.EdgeDist(P.UpP, q) > 0.6f; /* 崖の中は、岩 */
                b[i] = sand ? P.SandY(q) : land ? 0f : BedY(g, q); float e = P.EdgeDist(P.Base, q); bool rim = x == 0 || y == 0 || x == w - 1 || y == h - 1; open[i] = rim || land ? -1f : !P.Inside(P.Base, q) ? 0.30f : 0.30f * Mathf.Pow(Mathf.Clamp01(1f - e / Rim), 2f); id[i] = open[i] < 0f ? -1 : i;
            }
            // 沖とつながっていない水（崖の中の、形の計算で水に見える所）は、岩と同じにする
            var seen = new bool[n]; var go = new Queue<int>(); for (int i = 0; i < n; i++) if (open[i] > 0f) { seen[i] = true; go.Enqueue(i); } while (go.Count > 0) { int i = go.Dequeue(); foreach (int j in new[] { i - 1, i + 1, i - w, i + w }) if (j >= 0 && j < n && !seen[j] && open[j] >= 0f) { seen[j] = true; go.Enqueue(j); } } for (int i = 0; i < n; i++) if (!seen[i] && open[i] >= 0f) { open[i] = -1f; id[i] = -1; b[i] = 0f; }
            // 岩のますから、いちばん近い水のます（12ますまで）
            for (int pass = 0; pass < 12; pass++) { var o = (int[])id.Clone(); for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; if (id[i] >= 0) continue; int best = -1; float bd = 1e9f; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int j = id[i + dy * w + dx]; if (j < 0) continue; float d = new Vector2(j % w - x, j / w - y).sqrMagnitude; if (d < bd) { bd = d; best = j; } } o[i] = best; } id = o; }
            if (port) for (int i = 0; i < n; i++) if (open[i] == 0f) { float calm = CapeHarbor.Calm(new Vector2(g.r0 + (i % w + 0.5f) * cell, g.f0 + (i / w + 0.5f) * cell)); if (calm > 0.0002f) open[i] = 1f + calm * 50f; /* 小さすぎる値は、絵に入れると 1 に丸まり、沖の縁と間違えられるので、入れない */ } /* 段2 その3：1 より大きい値＝港の中の、波を弱める強さ（÷50 が、1刻みあたり） */
            var c = new Color[n]; for (int i = 0; i < n; i++) { int j = id[i] < 0 ? i : id[i]; c[i] = new Color(b[i], open[i], j % w, j / w); } var t = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true); t.SetPixels(c); t.Apply(); Write(WaterBed, t, true); Pic(WaterBed, false, FilterMode.Point, false, TextureWrapMode.Clamp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(PixelAssetUtil.TextureFolder + "/" + Tex + WaterBed); if (!ti.isReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
        }

        /// <summary>動く海の面。平らな面は 8ドットのます目を台の外形で切る。すっかり陸の下になる所は、作らない。</summary>
        static Shape MoveTop(Field g, MeshFilter sandF)
        {
            var s = new Shape(); const float C = 8f / Per; float x0 = P.Base.Min(q => q.x) - 0.37f * C, y0 = P.Base.Min(q => q.y) - 0.43f * C; int nx = Mathf.CeilToInt((P.Base.Max(q => q.x) - x0) / C), ny = Mathf.CeilToInt((P.Base.Max(q => q.y) - y0) / C); var at = new Dictionary<(int, int), int>(); var rim = P.Base.Select(_ => new List<Vector2>()).ToArray();
            int V(Vector2 q) => s.Add(P.W(q), Vector3.up, Vector4.zero); int G(int i, int j) { if (!at.TryGetValue((i, j), out int k)) at[(i, j)] = k = V(new Vector2(x0 + i * C, y0 + j * C)); return k; }
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
            {
                Vector2 a = new Vector2(x0 + i * C, y0 + j * C); var l = new List<Vector2> { a, a + new Vector2(C, 0), a + new Vector2(C, C), a + new Vector2(0, C) }; if (l.All(q => g.Read(g.main, q) < -0.30f)) continue;
                if (l.All(q => P.Inside(P.Base, q) && P.EdgeDist(P.Base, q) > 1e-3f)) { int A = G(i, j), B = G(i + 1, j), E = G(i + 1, j + 1), F = G(i, j + 1); if (((i + j) & 1) == 0) { s.Tri(A, B, E, Vector3.up); s.Tri(A, E, F, Vector3.up); } else { s.Tri(A, B, F, Vector3.up); s.Tri(B, E, F, Vector3.up); } continue; }
                var p = Clip(l, P.Base); if (p.Count < 3) continue; var id = p.Select(V).ToArray(); for (int k = 1; k + 1 < id.Length; k++) s.Tri(id[0], id[k], id[k + 1], Vector3.up); foreach (var q in p) for (int e = 0; e < P.Base.Length; e++) if (P.SegDist(P.Base[e], P.Base[(e + 1) % P.Base.Length], q) < 1e-4f) rim[e].Add(q);
            }
            // 台の縁の断面：上の縁は、面と同じ点（上下しても、すき間があかない）
            float u = 0f; for (int e = 0; e < rim.Length; e++)
            {
                Vector2 a0 = P.Base[e], c0 = P.Base[(e + 1) % P.Base.Length]; float T(Vector2 q) => Vector2.Dot(q - a0, c0 - a0) / (c0 - a0).sqrMagnitude; var l = rim[e].Append(a0).Append(c0).OrderBy(T).ToList(); l = l.Where((q, i) => i == 0 || (q - l[i - 1]).magnitude > 1e-3f).ToList(); var o = P.Dir(new Vector2((c0 - a0).normalized.y, -(c0 - a0).normalized.x));
                for (int i = 0; i + 1 < l.Count; i++) { Vector2 a = l[i], c = l[i + 1]; float w = (c - a).magnitude * S; s.Quad(P.W(a, BedY(g, a)), P.W(a, 0f), P.W(c, 0f), P.W(c, BedY(g, c)), new Vector4(2, u, 0, 0), new Vector4(2, u, 0, 0), new Vector4(2, u + w, 0, 0), new Vector4(2, u + w, 0, 0), o); u += w; }
            }
            { var m = sandF.sharedMesh; var v = m.vertices; var t = m.triangles; var one = new Vector4(1, 0, 0, 0); for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float lo = Mathf.Min(a.y, Mathf.Min(b.y, c.y)) / D, hi = Mathf.Max(a.y, Mathf.Max(b.y, c.y)) / D; if (hi > 0f && lo < 13f) s.Flat(a, b, c, one, one, one, Vector3.up); } } return s;
        }
        /// <summary>岩・岸壁の、水に当たる所（海の面の −5〜＋12ドット）の写し。0.15ドット外にかぶせる。岩は、海の面をまたぐ分は「海の底と水中の岩」にあるので、上だけ。</summary>
        static Shape Splash(bool quay)
        {
            var s = new Shape(); foreach (var f in Land())
            {
                var k = KindOf(f.name); if (f.name == CapeFall.RockName) continue; if (quay ? k != Kind.Quay : k != Kind.Rock && k != Kind.Stone) continue; var m = f.sharedMesh; var mx = f.transform.localToWorldMatrix; var v = m.vertices.Select(p => mx.MultiplyPoint3x4(p)).ToArray(); var uv = m.uv; var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float lo = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), hi = Mathf.Max(a.y, Mathf.Max(b.y, c.y)); if (lo >= 12f * D || hi <= -6f * D || !quay && lo < 0f) continue; var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-14f) continue; n = n.normalized; if (quay && Mathf.Abs(n.y) > 0.3f) continue; var o = n * (0.15f * D); bool flat = Mathf.Abs(n.y) > 0.75f, x = Mathf.Abs(n.x) > Mathf.Abs(n.z);
                    Vector4 U(int j) { var p = v[j]; return quay ? new Vector4(uv[j].x * 96f * D, uv[j].y * 96f * D, 1f, -1f) : flat ? new Vector4(p.x, p.z, 1f, -1f) : new Vector4(x ? p.z : p.x, p.y * 1.15f, 1f, -1f); } s.Flat(a + o, b + o, c + o, U(t[i]), U(t[i + 1]), U(t[i + 2]), n);
                }
            } return s;
        }

        static string PutWater(Field g, GameObject face, Func<string, Mesh, Material[], GameObject> add, Material[] mats)
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/Cape1/M_Cape_SeaMove.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(mats[2]); AssetDatabase.CreateAsset(m, p); } m.CopyPropertiesFromMaterial(mats[2]); m.EnableKeyword("_SURFACE"); m.EnableKeyword("_MOVE"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = mats[2].renderQueue; EditorUtility.SetDirty(m);
            var top = MoveTop(g, Land().First(f => f.name == "砂浜")); var rock = Splash(false); var quay = Splash(true); var made = new[] { add("動く海の面", top.Save("動く海の面"), new[] { m }), add("岩の水ぎわ（動く水）", rock.Save("岩の水ぎわ"), new[] { mats[0] }), add("岸壁の水ぎわ（動く水）", quay.Save("岸壁の水ぎわ"), new[] { mats[1] }) }.Select(o => (Renderer)o.GetComponent<MeshRenderer>()).ToArray(); foreach (var r in made) r.enabled = false;
            string T(string f) => PixelAssetUtil.TextureFolder + "/" + Tex + f; if (!face.TryGetComponent<CapeWater>(out var w)) w = face.AddComponent<CapeWater>(); w.compute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/PixelCity/Shaders/CapeWater.compute"); w.bed = AssetDatabase.LoadAssetAtPath<Texture2D>(T(WaterBed)); w.coast = AssetDatabase.LoadAssetAtPath<Texture2D>(T("cape_sea_map.exr")); w.still = face.GetComponent<MeshRenderer>(); w.moved = made; w.origin = new Vector2(g.r0, g.f0); w.cell = WaterCell; w.right = P.R; w.forward = P.F; w.dotsPerP = Per; w.unitsPerP = S; w.swellMid = new Vector2((Mathf.CeilToInt((P.BaseA.Max(q => q.x) - P.BaseA.Min(q => q.x)) / g.cell) + 17) / 2 * 0.5f, 40f) * WaterCell; /* うねりの時刻の基準は、前の台の、手前の縁のまん中（台を広げても、岬に波が届く時刻が、変わらないように） */ w.pours = CapeFall.On ? new[] { CapeFall.Pour() } : new CapeWater.Pour[0]; EditorUtility.SetDirty(w);
            return $"動く水：ます目 {w.bed.width}×{w.bed.height}（{WaterCell}ドット）、面の三角形 {top.t.Count / 3}、水ぎわの写し 岩 {rock.t.Count / 3}・岸壁 {quay.t.Count / 3}";
        }
    }
}
