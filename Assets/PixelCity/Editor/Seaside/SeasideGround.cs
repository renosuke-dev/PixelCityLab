using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊B）：地面。
    /// - 地形（★区画 25 マス四方ごとのメッシュ。街・道・川・海辺の近くは 0.5 マス、そのまわりは 1 マス、離れた森は 2 マスの格子。細かさの違う区画の境は、粗い側の線に高さをそろえて、すき間を作らない）。地図の外は作らない。
    /// - 場所で変える地面の絵（街の芝、草地、森の地面、森の土、岩）。境は、網点で抜いた板を重ねて混ぜる（前回と同じ作り。SeaTownBuilder.Mat）。
    /// - 道の帯（車道＋歩道）の下は、車道より下げる。帯の外 0.1〜0.9 マスで、道の高さから土地の高さへ移る（芝が歩道の上に出ない）。
    /// - 砂浜（★海岸の曲線に沿った帯のメッシュ。1本の曲線から決めた幅でずらす）：海の底 → 濡れた砂 → 乾いた砂 → 草の生えた砂 → 堤防 → 遊歩道（敷石）→ 芝。川の溝の帯にかかる点は、帯の縁へ寄せる（河口の縁が、なめらかな曲線になる）。
    /// - 川の溝（中心の線に沿った帯）：川底・濡れた岸・砂利の州・岩・護岸（石の壁）・河川敷の芝。
    /// - 地図の端：土の側面（★ジオラマの台の縁。海の中は作らない）。
    /// </summary>
    public static class SeasideGround
    {
        static SeasideElevation E => SeasidePlan.E;
        public const float RoadY = -0.03125f, Chunk = 24f; // 24 マス（0.5・1・2 マスで割り切れる）。地図の外の分は、地図の端で切る

        // ================= 道の帯からの距離の升目 =================
        public sealed class DistField
        {
            public readonly float x0 = -2, z0 = -2, cell = 0.25f; public readonly int nx, nz; public readonly float[] d; public readonly bool[] paved;
            public DistField() { nx = Mathf.CeilToInt((float)(SeasideLayout.W + 4) / cell) + 1; nz = Mathf.CeilToInt((float)(SeasideLayout.H + 4) / cell) + 1; d = new float[nx * nz]; paved = new bool[nx * nz]; for (int i = 0; i < d.Length; i++) d[i] = 30f; }
            public float At(float x, float z)
            {
                float fx = (x - x0) / cell, fz = (z - z0) / cell; int i = Mathf.Clamp(Mathf.FloorToInt(fx), 0, nx - 2), j = Mathf.Clamp(Mathf.FloorToInt(fz), 0, nz - 2); float tx = Mathf.Clamp01(fx - i), tz = Mathf.Clamp01(fz - j);
                return Mathf.Lerp(Mathf.Lerp(d[j * nx + i], d[j * nx + i + 1], tx), Mathf.Lerp(d[(j + 1) * nx + i], d[(j + 1) * nx + i + 1], tx), tz);
            }
            public bool Paved(float x, float z) { int i = Mathf.Clamp(Mathf.RoundToInt((x - x0) / cell), 0, nx - 1), j = Mathf.Clamp(Mathf.RoundToInt((z - z0) / cell), 0, nz - 1); return paved[j * nx + i]; }
        }
        public static DistField RF;

        /// <summary>道の帯（橋の上を含む）・交差点・駐車場からの距離の升目を作る。広場・駐車場・建物の置き場は「舗装」（地形を少し下げる）。</summary>
        public static void BuildField()
        {
            var f = new DistField(); var S = SeasidePlan.Shape; var B = SeasidePlan.B;
            for (int k = 0; k < S.roads.Count; k++)
            {
                var r = S.roads[k]; var poly = B.polys[k]; float wl = r.HalfLane + r.Side(true), wr = r.HalfLane + r.Side(false); const float reach = 14f;
                for (int s = 1; s < poly.p.Count; s++)
                {
                    var a = poly.p[s - 1]; var b = poly.p[s]; var ab = b - a; float L = ab.magnitude; if (L < 1e-5f) continue; var dd = ab / L;
                    int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach - f.x0) / f.cell)), i1 = Mathf.Min(f.nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach - f.x0) / f.cell));
                    int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach - f.z0) / f.cell)), j1 = Mathf.Min(f.nz - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach - f.z0) / f.cell));
                    for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                        {
                            var q = new Vector2(f.x0 + i * f.cell, f.z0 + j * f.cell);
                            float t = Vector2.Dot(q - a, dd), lat = dd.x * (q.y - a.y) - dd.y * (q.x - a.x);
                            // 線の両端は、となりの線分（または交差点）が受け持つ。道の端（地図の端・行き止まり）だけ、帯の端で切る
                            bool startEnd = s == 1, endEnd = s == poly.p.Count - 1;
                            float along = t < 0 ? (startEnd ? -t : 0) : t > L ? (endEnd ? t - L : 0) : 0;
                            if ((t < 0 && !startEnd && t < -1.5f) || (t > L && !endEnd && t > L + 1.5f)) continue;
                            if (k == SeasidePlan.BridgeRoad) { float sAt = poly.s[s - 1] + Mathf.Clamp(t, 0, L); if (sAt > SeasidePlan.BridgeS0 + 0.2f && sAt < SeasidePlan.BridgeS1 - 0.2f) continue; } // 車道の橋の床の下は、道の帯にしない（川の谷を残す）
                            float o = lat >= 0 ? lat - wl : -lat - wr; float dist = Mathf.Max(0f, Mathf.Max(o, along));
                            int idx = j * f.nx + i; if (dist < f.d[idx]) f.d[idx] = dist;
                        }
                }
            }
            foreach (var J in B.junctions.Values)
            {
                var poly = new List<Vector2>(); for (int i = 0; i < J.arms.Count; i++) { var A = J.arms[i]; var cr = J.corners[i]; poly.Add(J.c - A.n * (A.h + A.sideR) + A.d * A.cut); poly.Add(J.c + A.n * (A.h + A.sideL) + A.d * A.cut); if (cr.fillet) poly.Add(cr.outer); }
                StampPoly(f, poly, true, false);
            }
            // 駐車場（道の高さの舗装）と、広場（台の高さの舗装）
            var park = SeasidePlan.L.SiteOf("S11"); StampRect(f, park.pos.X, park.pos.Z, park.sx, park.sz, true);
            var sp = SeasideLayout.SeaParkingM; StampRect(f, sp.c.X / 4, sp.c.Z / 4, sp.sx / 4, sp.sz / 4, true);
            var pl = SeasidePlan.L.SiteOf("S07"); StampRect(f, pl.pos.X, pl.pos.Z, pl.sx, pl.sz, false);
            RF = f;
        }
        static void StampRect(DistField f, double cx, double cz, double sx, double sz, bool asRoad)
        {
            var poly = new List<Vector2> { new Vector2((float)(cx - sx / 2), (float)(cz - sz / 2)), new Vector2((float)(cx + sx / 2), (float)(cz - sz / 2)), new Vector2((float)(cx + sx / 2), (float)(cz + sz / 2)), new Vector2((float)(cx - sx / 2), (float)(cz + sz / 2)) };
            StampPoly(f, poly, asRoad, true);
        }
        static void StampPoly(DistField f, List<Vector2> poly, bool asRoad, bool paved)
        {
            float minx = poly.Min(p => p.x) - 0.3f, maxx = poly.Max(p => p.x) + 0.3f, minz = poly.Min(p => p.y) - 0.3f, maxz = poly.Max(p => p.y) + 0.3f;
            for (int j = Mathf.Max(0, (int)((minz - f.z0) / f.cell)); j <= Mathf.Min(f.nz - 1, (int)((maxz - f.z0) / f.cell) + 1); j++)
                for (int i = Mathf.Max(0, (int)((minx - f.x0) / f.cell)); i <= Mathf.Min(f.nx - 1, (int)((maxx - f.x0) / f.cell) + 1); i++)
                {
                    var q = new Vector2(f.x0 + i * f.cell, f.z0 + j * f.cell); bool inside = false;
                    for (int a = 0, b = poly.Count - 1; a < poly.Count; b = a++) if ((poly[a].y > q.y) != (poly[b].y > q.y) && q.x < (poly[b].x - poly[a].x) * (q.y - poly[a].y) / (poly[b].y - poly[a].y) + poly[a].x) inside = !inside;
                    if (!inside) continue; int idx = j * f.nx + i;
                    if (asRoad) f.d[idx] = 0; if (paved) f.paved[idx] = true;
                }
        }

        // ================= 地形の高さ =================
        /// <summary>地形の格子の頂点の高さ（Unity）：地面。道の帯の中は車道の下、帯の外 0.1〜0.9 で道の高さから地面へ。舗装の下は 2cm 下げる。</summary>
        public static float TerrainY(float x, float z)
        {
            float g = SeasidePlan.Hg(x, z); float rd = RF.At(x, z);
            if (rd < 1.0f)
            {
                float hr = SeasidePlan.Hr(x, z);
                if (RF.Paved(x, z)) { var pad = E.PadAt(x, z); if (pad != null) hr = SeasidePlan.UY(pad.level); } // 駐車場：舗装は台の高さ（＝道の終わりの高さ）
                if (rd <= 0.02f) return Mathf.Min(g, hr + RoadY - 0.016f);
                g = hr + (g - hr) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, rd));
                g = Mathf.Min(g, hr + (rd < 0.1f ? 0f : 99f));
            }
            if (RF.Paved(x, z)) g -= 0.02f;
            return g;
        }

        // ================= 地面の種類 =================
        public static float Noise(float x, float z) => SeaTownBuilder.Noise(x, z);
        /// <summary>その所の地面の種類の重み（川の溝の帯・砂浜の帯の外）。</summary>
        public static float[] Weights(float x, float z)
        {
            var w = new float[12];
            // 海岸の帯の中（河口のそばで、地形の格子が残る所）：濡れた砂・乾いた砂（芝や草地の絵が、砂浜の上に出ないように）
            float dcs = (float)E.CoastDistance(x, z); if (dcs < BeachOut - 0.6f && !SeasideMouth.In(x, z)) // 2026-12-22：河口の浜の砂は、SeasideMouth が曲線で切る
             { if (dcs < 1.2f) w[(int)Cls.WetSand] = 1; else w[(int)Cls.Sand] = 1; return w; }
            float v = z - (float)SeasideElevation.ForestEdge(x);
            float forest = (float)SeasideElevation.Smooth(-4, 9, v + 7f * (Noise(x * 0.09f, z * 0.09f) - 0.5f) + 3f * (Noise(x * 0.33f + 3f, z * 0.33f) - 0.5f)); // ★縁を広く、細かいむらも（格子の階段に見えにくく）
            float gx = SeasidePlan.Hg(x + 0.5f, z) - SeasidePlan.Hg(x - 0.5f, z), gz = SeasidePlan.Hg(x, z + 0.5f) - SeasidePlan.Hg(x, z - 0.5f); float slope = Mathf.Sqrt(gx * gx + gz * gz);
            float rock = (float)SeasideElevation.Smooth(0.6, 0.95, slope) * Mathf.Max(forest, 0.3f);
            // 街の芝：道の帯と建物の置き場の近く（★6〜12 マスで草地へ。境はむらで）。川の河川敷（街のそば）も芝
            float near = RF.At(x, z); var pad = E.PadAt(x, z, 5f); if (pad != null) near = Mathf.Min(near, (float)SeasideElevation.PadOutside(pad, x, z));
            float lawnW = 1f - (float)SeasideElevation.Smooth(10, 18, near + 6f * (Noise(x * 0.07f, z * 0.07f) - 0.5f)); // ★街の中（道と建物の置き場から 10〜18 マス）は芝
            var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) < E.RiverReach(s, z) + 0.5 && E.TownWeight(s) > 0.5) lawnW = 1f;
            float noise = 0.65f * Noise(x * 0.18f, z * 0.18f) + 0.35f * Noise(x * 0.5f + 13f, z * 0.5f - 7f);
            float soil = (float)SeasideElevation.Smooth(0.62, 0.78, noise);
            float rest = 1f - rock;
            w[(int)Cls.Rock] = rock;
            w[(int)Cls.ForestFloor] = rest * forest * (1 - soil); w[(int)Cls.ForestSoil] = rest * forest * soil;
            w[(int)Cls.Lawn] = rest * (1 - forest) * lawnW; w[(int)Cls.Meadow] = rest * (1 - forest) * (1 - lawnW);
            return w;
        }

        // ================= メッシュを組む補助 =================
        static readonly Dictionary<Material, Vector2> uvScale = new Dictionary<Material, Vector2>();
        static Vector2 Scale(Material m) { if (!uvScale.TryGetValue(m, out var s)) { s = PixelAssetUtil.UvScaleFor(m); uvScale[m] = s; } return s; }
        public sealed class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> tri = new Dictionary<Material, List<int>>();
            public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3? normal = null, Vector2[] uvs = null)
            {
                if (!tri.TryGetValue(m, out var t)) { t = new List<int>(); tri[m] = t; }
                // 2026-12-11 軽くする 塊0：Vector3.normalized は長さ 1e-5 未満で 0 を返す（小さい四角の向きが 0 → 光の計算が NaN）。自分で割る
                var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-24f) cr = Vector3.Cross(c - a, d - a); float cl = cr.magnitude;
                int i0 = v.Count; var nn = normal ?? (cl > 1e-12f ? cr / cl : Vector3.up); if (nn.y < 0 && normal == null) nn = -nn;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                var sc = Scale(m);
                if (uvs != null) foreach (var q in uvs) uv.Add(Vector2.Scale(q, sc));
                else { uv.Add(Vector2.Scale(new Vector2(a.x, a.z), sc)); uv.Add(Vector2.Scale(new Vector2(b.x, b.z), sc)); uv.Add(Vector2.Scale(new Vector2(c.x, c.z), sc)); uv.Add(Vector2.Scale(new Vector2(d.x, d.z), sc)); }
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) >= 0) t.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                else t.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }
            public int Tris => tri.Values.Sum(l => l.Count) / 3;
            public GameObject Save(Transform parent, string name, string asset, bool shadows = true, bool smoothNormals = false)
            {
                var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(asset), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                var mats = tri.Keys.ToArray(); mesh.subMeshCount = mats.Length; for (int i = 0; i < mats.Length; i++) mesh.SetTriangles(tri[mats[i]], i);
                if (smoothNormals)
                {
                    mesh.RecalculateNormals();
                    // 2026-12-11 軽くする 塊0：つぶれた三角形（砂の州の中心など）だけに付く頂点は、向きの和が 0 になる。四角の向きで埋める
                    var rn = mesh.normals; bool fixN = false;
                    for (int i = 0; i < rn.Length; i++) if (float.IsNaN(rn[i].x) || rn[i].sqrMagnitude < 1e-6f) { rn[i] = n[i].sqrMagnitude > 1e-6f ? n[i] : Vector3.up; fixN = true; }
                    if (fixN) mesh.normals = rn;
                }
                mesh.RecalculateBounds(); mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, asset);
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
                if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }
        }

        // ================= 帯の範囲 =================
        /// <summary>川の溝の帯の半幅（中心の線から。マス）。</summary>
        public static float StripReach(double s) => (float)E.HalfAt(s) + 3.5f;
        public static bool InRiverStrip(float x, float z, float extra) { var (s, d, _, _, _) = E.Nearest(x, z); return Math.Abs(d) < StripReach(s) + extra && s > 0.3 && s < E.MouthS + 12; }
        /// <summary>砂浜の帯（海岸線からの距離。マス）。</summary>
        public static float BeachOut => (float)SeasideElevation.PromIn + 1.0f;
        public const float BeachIn = -12f;

        // ================= 地形 =================
        /// <summary>区画ごとの格子の細かさ（マス）。</summary>
        static float ResOf(int ci, int cj)
        {
            float x0 = ci * Chunk, z0 = cj * Chunk, x1 = x0 + Chunk, z1 = z0 + Chunk;
            bool roads = false; for (float x = x0 - 2; x <= x1 + 2 && !roads; x += 1f) for (float z = z0 - 2; z <= z1 + 2 && !roads; z += 1f) if (RF.At(x, z) < 6f) roads = true;
            if (roads) return 0.5f;
            if (SeasideCompact.On) { bool edge = false; for (float x = x0; x <= x1 + 0.01f && !edge; x += 2f) { float fe = (float)SeasideElevation.ForestEdge(x); if (fe > z0 - 6f && fe < z1 + 6f) edge = true; } if (edge) return 0.5f; } // ★段1b：森の縁は細かい格子（格子の階段に見えにくく）
            bool near = z0 < 185 || E.CoastDistance((x0 + x1) / 2, (z0 + z1) / 2) < 30;
            for (float x = x0; x <= x1 && !near; x += 5) for (float z = z0; z <= z1 && !near; z += 5) { var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) < E.RiverReach(s, z) + 4) near = true; }
            return near ? 1f : 2f;
        }

        /// <summary>
        /// 2026-12-19（陸上競技場その3c-1）：地形の穴。北側のつなぎの区画（Dan2NorthLink.HoleU。地形の格子にそろえた四角）の中の格子は、地形を作らない
        /// （その区画の地面は、Dan2NorthLink が、穴の縁の格子の点と同じ点を使って作る）。つめた地図のときだけ。
        /// </summary>
        public static bool InHole(float x, float z) { if (!SeasideCompact.On) return false; var q = new Vector2(x, z); foreach (var h in Holes) if (h.Contains(q)) return true; return false; }
        /// <summary>地形の穴（マス）：2026-12-19 北側のつなぎ（Dan2NorthLink.HoleU）、2026-12-20（その3c-2）東側の 2つ（Dan2EastSide.HolesU：東口の前・正門の前）。つめた地図のときだけ。</summary>
        public static List<Rect> Holes { get { var l = new List<Rect>(); if (!SeasideCompact.On) return l; l.Add(Dan2NorthLink.HoleU); l.AddRange(Dan2EastSide.HolesU); return l; } }
        /// <summary>2026-12-19（その3c-1）：穴の北の、学校の台の縁の坂の上の格子（校内の道の幹の通る所）は、地形の格子のまま、絵を敷石にする（同じ点。帯を重ねない）。</summary>
        public static bool InPavedCells(float x, float z) => SeasideCompact.On && Dan2NorthLink.PaveCellsU.Contains(new Vector2(x, z));

        public static string BuildTerrain(Transform parent, string folder)
        {
            var go = new GameObject("地形（海抜の地面）"); go.transform.SetParent(parent, false);
            int nci = Mathf.CeilToInt((float)SeasideLayout.W / Chunk), ncj = Mathf.CeilToInt((float)SeasideLayout.H / Chunk);
            var res = new float[nci, ncj]; for (int i = 0; i < nci; i++) for (int j = 0; j < ncj; j++) res[i, j] = ResOf(i, j);
            int cells = 0, overlays = 0, tris = 0, chunks = 0; var count = new Dictionary<float, int>();
            for (int ci = 0; ci < nci; ci++) for (int cj = 0; cj < ncj; cj++)
                {
                    var (mb, c1, o1, r) = TerrainChunk(res, ci, cj); cells += c1; overlays += o1;
                    if (mb.v.Count == 0) continue;
                    tris += mb.Tris; chunks++; count[r] = count.TryGetValue(r, out var cc) ? cc + 1 : 1;
                    mb.Save(go.transform, ChunkName(ci, cj, r), ChunkAsset(folder, ci, cj));
                }
            return $"地形：区画 {chunks}（0.5マス {count.GetValueOrDefault(0.5f)}・1マス {count.GetValueOrDefault(1f)}・2マス {count.GetValueOrDefault(2f)}）、格子 {cells}（重ねる網点の板 {overlays}）、三角形 {tris}";
        }
        public static string ChunkName(int ci, int cj, float r) => $"区画 {ci * Chunk:F0},{cj * Chunk:F0}（{r}マス）";
        public static string ChunkAsset(string folder, int ci, int cj) => $"{folder}/Terrain_{ci * Chunk:F0}_{cj * Chunk:F0}_Mesh.asset";

        /// <summary>2026-12-19（その3c-1）：区画 1つだけを作り直す（parent の下に、同じ名前・同じファイルで。呼ぶ側が、今のシーンの区画の形と入れ替える）。</summary>
        public static string BuildOneChunk(Transform parent, string folder, int ci, int cj)
        {
            int nci = Mathf.CeilToInt((float)SeasideLayout.W / Chunk), ncj = Mathf.CeilToInt((float)SeasideLayout.H / Chunk);
            var res = new float[nci, ncj]; for (int i = Mathf.Max(0, ci - 1); i <= Mathf.Min(nci - 1, ci + 1); i++) for (int j = Mathf.Max(0, cj - 1); j <= Mathf.Min(ncj - 1, cj + 1); j++) res[i, j] = ResOf(i, j);
            var (mb, cells, overlays, r) = TerrainChunk(res, ci, cj);
            mb.Save(parent, ChunkName(ci, cj, r), ChunkAsset(folder, ci, cj));
            return $"区画 {ci * Chunk:F0},{cj * Chunk:F0}：格子 {cells}（網点の板 {overlays}）、三角形 {mb.Tris}";
        }

        /// <summary>区画 1つの形（BuildTerrain の中身。2026-12-19 に、区画 1つだけを作り直せるように分けた。形は前と同じ。穴の中の格子は作らない）。</summary>
        static (MB mb, int cells, int overlays, float r) TerrainChunk(float[,] res, int ci, int cj)
        {
                    int nci = res.GetLength(0), ncj = res.GetLength(1); int cells = 0, overlays = 0;
                    float ResAt(int i, int j) => i < 0 || j < 0 || i >= nci || j >= ncj ? 0f : res[i, j];
                    float r = res[ci, cj], x0 = ci * Chunk, z0 = cj * Chunk; int n = Mathf.RoundToInt(Chunk / r);
                    var hy = new float[(n + 1) * (n + 1)];
                    // 境の頂点：となりの区画が粗いなら、粗い格子の線の上の高さにそろえる（すき間をなくす）
                    float Hv(int i, int j)
                    {
                        float x = Mathf.Min(x0 + i * r, (float)SeasideLayout.W), z = Mathf.Min(z0 + j * r, (float)SeasideLayout.H);
                        float rn = 0f; bool onX = false;
                        if (i == 0) { rn = ResAt(ci - 1, cj); onX = false; } else if (i == n) { rn = ResAt(ci + 1, cj); onX = false; }
                        if (rn > r) { float zc0 = Mathf.Floor((z - z0) / rn + 1e-4f) * rn + z0, zc1 = zc0 + rn; float t = (z - zc0) / rn; if (t > 1e-4f) return Mathf.Lerp(TerrainY(x, zc0), TerrainY(x, Mathf.Min(zc1, z0 + Chunk)), t); }
                        rn = 0f;
                        if (j == 0) rn = ResAt(ci, cj - 1); else if (j == n) rn = ResAt(ci, cj + 1);
                        if (rn > r) { float xc0 = Mathf.Floor((x - x0) / rn + 1e-4f) * rn + x0, xc1 = xc0 + rn; float t = (x - xc0) / rn; if (t > 1e-4f) return Mathf.Lerp(TerrainY(xc0, z), TerrainY(Mathf.Min(xc1, x0 + Chunk), z), t); }
                        _ = onX; return TerrainY(x, z);
                    }
                    for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++) hy[j * (n + 1) + i] = Hv(i, j);
                    var mb = new MB();
                    for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                        {
                            float x = x0 + i * r, z = z0 + j * r; if (x >= SeasideLayout.W - 1e-3f || z >= SeasideLayout.H - 1e-3f) continue; float mx = Mathf.Min(x + r * 0.5f, (float)SeasideLayout.W), mz = Mathf.Min(z + r * 0.5f, (float)SeasideLayout.H);
                            if (SeasideMouth.InCell(mx, mz)) continue; // 2026-12-22：河口の浜（SeasideMouth が、同じ格子の点で作る）
                            double dc = E.CoastDistance(mx, mz); if (dc < -10) continue;                                                  // 深い海の底（水面が覆う）
                            if (dc < BeachOut - 0.4 && dc > BeachIn + 0.4) continue; // 砂浜の帯が覆う（★川の帯のそばも。砂浜の点を川の帯の縁へ寄せたので、すき間はない）
                            var (s, d, _, _, _) = E.Nearest(mx, mz); if (Math.Abs(d) < StripReach(s) - 0.7f && s > 0.3 && s < E.MouthS + 12) continue; // 川の溝の帯が覆う
                            if (SeasideTrail.InCell(mx, mz)) continue; // 2026-12-24：山道（SeasideTrail が、切り込んだ細かい格子で作る。縁の高さは同じ）
                            if (InHole(mx, mz)) continue; // 2026-12-19（その3c-1）：北側のつなぎの区画（Dan2NorthLink が、同じ縁の点で作る）
                            Vector3 P(int ii, int jj) => new Vector3(Mathf.Min(x0 + ii * r, (float)SeasideLayout.W), hy[jj * (n + 1) + ii], Mathf.Min(z0 + jj * r, (float)SeasideLayout.H));
                            var a = P(i, j); var b = P(i, j + 1); var c = P(i + 1, j + 1); var e = P(i + 1, j);
                            var (ca, cb, share) = SeaTownBuilder.TopTwo(Weights(mx, mz));
                            if (InPavedCells(mx, mz)) { mb.Quad(Dan2NorthLink.PavingMat, a, b, c, e); cells++; continue; } // 2026-12-19（その3c-1）
                            mb.Quad(SeaTownBuilder.Mat(ca), a, b, c, e); cells++;
                            share = Mathf.Clamp01(share + 0.16f * (Noise(mx * 0.7f, mz * 0.7f) - 0.5f));
                            if (share >= 0.1f) { var up = Vector3.up * 0.004f; int dens = share < 0.2f ? 12 : share < 0.29f ? 25 : share < 0.39f ? 37 : 50; mb.Quad(SeaTownBuilder.Mat(cb, dens), a + up, b + up, c + up, e + up); overlays++; }
                        }
                    return (mb, cells, overlays, r);
        }

        // ================= 畑の土の区画 =================
        /// <summary>畑の土（M_C3_Soil）の区画を、地面の 1cm 上に、0.5 マスの格子で（地面の起伏に沿う）。縁は、網点 50% の帯で草地へ混ぜる。</summary>
        public static string BuildFields(Transform parent, string folder)
        {
            var soil = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Soil.mat"); var mb = new MB(); int n = 0;
            foreach (var f in SeasideLayout.Fields.Where(f => f.kind == "soil"))
            {
                float x0 = (float)f.x0 / 4, z0 = (float)f.z0 / 4, x1 = (float)f.x1 / 4, z1 = (float)f.z1 / 4;
                for (float x = x0; x < x1 - 1e-3f; x += 0.5f) for (float z = z0; z < z1 - 1e-3f; z += 0.5f)
                    {
                        float xa = x, xb = Mathf.Min(x1, x + 0.5f), za = z, zb = Mathf.Min(z1, z + 0.5f);
                        Vector3 P(float px, float pz) => new Vector3(px, TerrainY(px, pz) + 0.01f, pz);
                        mb.Quad(soil, P(xa, za), P(xa, zb), P(xb, zb), P(xb, za)); n++;
                    }
            }
            mb.Save(parent, "畑の土の区画", $"{folder}/Fields_Mesh.asset", true);
            return $"畑の土の区画 {SeasideLayout.Fields.Count(f => f.kind == "soil")}（格子 {n}）";
        }

        // ================= 河口の砂の州（なめらかな外形） =================
        /// <summary>★河口の砂の州を、だ円の丘の面にする（輪 6 × 32 方向）。高さは地面に沿い、外の輪は水面の 2cm 上（外形が水面の上の、なめらかな曲線になる）。</summary>
        public static string BuildSandBar(Transform parent, string folder)
        {
            double sc = E.MouthS - 6.0; var (cx, cz) = E.PointAt(sc); var (dx, dz) = E.DirAt(sc); var (water, half) = E.At(sc);
            var along = new Vector2((float)dx, (float)dz); var left = new Vector2(-(float)dz, (float)dx);
            var c = new Vector2((float)cx, (float)cz) + left * (float)(-0.42 * half);
            float ra = 3.6f, rb = (float)(0.27 * half); var mb = new MB(); var sand = SeaTownBuilder.Mat(Cls.Sand); float wy = SeasidePlan.UY(water);
            if (SeasideCompact.On) { ra = 5.6f; rb = (float)(0.24 * half); } // ★段1b：流れに沿って長く（22m）、ふぞろいな形に
            Vector3 P(float t, float a)
            {
                Vector2 q;
                if (SeasideCompact.On)
                {
                    // 外形の半径を、角度でふぞろいに（なめらかな卵の形をやめる）。上流側は太く、下流側は細く尖る。川の曲がりに沿わせる
                    float jag = 1f + 0.16f * Mathf.Sin(3f * a + 1.3f) + 0.09f * Mathf.Sin(7f * a + 0.4f) + 0.05f * Mathf.Sin(13f * a + 2.1f);
                    float al = Mathf.Cos(a) * ra * t * jag, taper = 1f - 0.5f * Mathf.Clamp01((al / ra + 1f) * 0.5f);
                    var (px, pz) = E.PointAt(sc + al); var (ddx, ddz) = E.DirAt(sc + al); var lf = new Vector2(-(float)ddz, (float)ddx);
                    q = new Vector2((float)px, (float)pz) + lf * (float)(-0.42 * half + Mathf.Sin(a) * rb * t * jag * taper * 1.5f);
                }
                else q = c + along * (Mathf.Cos(a) * ra * t) + left * (Mathf.Sin(a) * rb * t);
                float y = Mathf.Max(SeasidePlan.Hg(q.x, q.y) + 0.004f, wy + 0.02f); if (t >= 0.999f) y = wy + 0.02f; return new Vector3(q.x, y, q.y);
            }
            const int R = 6, A = 32;
            for (int i = 0; i < R; i++) for (int k = 0; k < A; k++)
                {
                    float t0 = i / (float)R, t1 = (i + 1f) / R, a0 = k * Mathf.PI * 2 / A, a1 = (k + 1) * Mathf.PI * 2 / A;
                    mb.Quad(sand, P(t0, a0), P(t1, a0), P(t1, a1), P(t0, a1));
                }
            mb.Save(parent, "河口の砂の州（なめらかな外形）", $"{folder}/SandBar_Mesh.asset", true, true);
            return $"河口の砂の州（長さ {ra * 8:F0}m、幅 {rb * 8:F0}m）";
        }

        // ================= ★地図の外の台（ジオラマを置く台。地形ではない） =================
        /// <summary>地図の外は作らない（指示）。そのままでは、俯瞰で地図の外に空の下の側（暗い茶色）が写るので、地図の端の土の側面の下の高さ（海抜 −6m）に、平らな台を 1枚置く。</summary>
        public static string BuildTable(Transform parent, string folder)
        {
            // ★段1b：夕方に暗い灰色に見えたので、ジオラマの台らしい、明るい木の色の台にした（段1の物と名前を分ける）
            var m = SeasideCompact.On ? CornerBuilder.Lit("M_Seaside_Table_1b", "SeaTown/sea_forest_soil.png", new Color(0.74f, 0.58f, 0.40f), 0.08f)
                                      : CornerBuilder.Lit("M_Seaside_Table", "SeaTown/sea_forest_soil.png", new Color(0.42f, 0.42f, 0.38f), 0.02f);
            var mb = new MB(); float y = SeasidePlan.UY(-6) - 0.01f;
            for (float x = -400; x < 600; x += 100) for (float z = -400; z < 600; z += 100) mb.Quad(m, new Vector3(x, y, z), new Vector3(x, y, z + 100), new Vector3(x + 100, y, z + 100), new Vector3(x + 100, y, z), Vector3.up);
            mb.Save(parent, "地図の外の台（ジオラマを置く台。1枚の平らな面）", $"{folder}/Table_Mesh.asset", false);
            return "地図の外の台";
        }

        /// <summary>★段1b 塊D：地面と水の物の頂点を、地図の四角（0〜W、0〜H）の中へ寄せる（外の三角形はつぶれて見えなくなる）。台・土の側面・海の断面は除く。</summary>
        public static string ClampToMap(params Transform[] roots)
        {
            float W = (float)SeasideLayout.W, H = (float)SeasideLayout.H; int meshes = 0, moved = 0;
            foreach (var root in roots)
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.name.StartsWith("地図の外の台") || mf.name.StartsWith("地図の端")) continue;
                    if (mf.GetComponentInParent<SeaWaves>() != null && mf.name == "帯") continue; // 波の帯は動くので、作るときに内側で切ってある
                    var m = mf.sharedMesh; var v = m.vertices; int n = 0; var t = mf.transform;
                    for (int i = 0; i < v.Length; i++)
                    {
                        var w = t.TransformPoint(v[i]); float x = Mathf.Clamp(w.x, 0, W), z = Mathf.Clamp(w.z, 0, H);
                        if (x != w.x || z != w.z) { v[i] = t.InverseTransformPoint(new Vector3(x, w.y, z)); n++; }
                    }
                    if (n == 0) continue;
                    m.SetVertices(v); m.RecalculateBounds(); EditorUtility.SetDirty(m); meshes++; moved += n;
                }
            AssetDatabase.SaveAssets();
            return $"地図の四角の外の頂点を寄せた：形 {meshes}、頂点 {moved}";
        }

        // ================= 地図の端の土の側面（ジオラマの台の縁） =================
        public static string BuildSkirt(Transform parent, string folder)
        {
            var soil = SeaTownBuilder.Mat(Cls.ForestSoil); var mb = new MB(); float bottom = SeasidePlan.UY(-6); float len = 0;
            void Edge(Vector2 a, Vector2 b, Vector3 outN)
            {
                int n = Mathf.CeilToInt((b - a).magnitude / 0.5f);
                for (int k = 0; k < n; k++)
                {
                    var p0 = Vector2.Lerp(a, b, k / (float)n); var p1 = Vector2.Lerp(a, b, (k + 1f) / n);
                    float y0 = TerrainY(p0.x, p0.y), y1 = TerrainY(p1.x, p1.y); if (y0 < SeasidePlan.UY(0.05) && y1 < SeasidePlan.UY(0.05)) continue; // 海の中は作らない
                    float u0 = Vector2.Dot(p0, new Vector2(-outN.z, outN.x)), u1 = Vector2.Dot(p1, new Vector2(-outN.z, outN.x));
                    mb.Quad(soil, new Vector3(p0.x, bottom, p0.y), new Vector3(p1.x, bottom, p1.y), new Vector3(p1.x, y1, p1.y), new Vector3(p0.x, y0, p0.y), outN, new[] { new Vector2(u0, bottom), new Vector2(u1, bottom), new Vector2(u1, y1), new Vector2(u0, y0) });
                    len += 0.5f;
                }
            }
            float W = (float)SeasideLayout.W, H = (float)SeasideLayout.H;
            Edge(new Vector2(0, 0), new Vector2(W, 0), Vector3.back); Edge(new Vector2(W, 0), new Vector2(W, H), Vector3.right);
            Edge(new Vector2(W, H), new Vector2(0, H), Vector3.forward); Edge(new Vector2(0, H), new Vector2(0, 0), Vector3.left);
            mb.Save(parent, "地図の端の土の側面（ジオラマの台の縁）", $"{folder}/Skirt_Mesh.asset", false);
            return $"地図の端の土の側面 {len * 4:F0}m";
        }

        // ================= 砂浜（海岸の曲線に沿った帯） =================
        /// <summary>海岸の曲線の位置 u（マス）で、海岸から dc 内の点。川の溝の帯にかかる点は、帯の縁へ寄せる（pushed＝寄せた側の符号、0 は寄せない）。</summary>
        static Vector2 BeachPoint(double u, double dc, out int pushed)
        {
            var (p, inl) = E.CoastAt(u); var q = p + inl * dc; pushed = 0;
            var (s, d, _, cx, cz) = E.Nearest(q.X, q.Z); double reach = StripReach(s);
            if (Math.Abs(d) < reach && s > 0.3 && s < E.MouthS + 12)
            {
                var (dx, dz) = E.DirAt(s); var nl = new Vec2(-dz, dx); // 下流へ向いて左
                double sg = d >= 0 ? 1 : -1; q = new Vec2(cx, cz) + nl * (sg * reach); pushed = (int)sg;
            }
            return SeasidePlan.V(q);
        }

        public static string BuildBeach(Transform parent, string folder)
        {
            double sandEnd = SeasideElevation.SandEnd, wall = SeasideElevation.WallTop, prom = SeasideElevation.PromIn;
            double[] rows = { BeachIn, -6, -3, -1.2, 0, 0.6, 1.2, 2.0, 2.9, 3.8, 4.5, 5.0, sandEnd - 0.02, sandEnd + 0.02, wall, (wall + prom) / 2, prom - 0.05, prom + 0.4, BeachOut };
            var mb = new MB(); int quads = 0; double total = E.CoastLength;
            bool InMap(Vector2 p) => p.x > -0.01f && p.x < SeasideLayout.W + 0.01f && p.y > -0.01f && p.y < SeasideLayout.H + 0.01f;
            for (double u = 0; u < total; u += 0.5)
                for (int k = 0; k + 1 < rows.Length; k++)
                {
                    var a0 = BeachPoint(u, rows[k], out int pa0); var a1 = BeachPoint(u + 0.5, rows[k], out int pa1); var b1 = BeachPoint(u + 0.5, rows[k + 1], out int pb1); var b0 = BeachPoint(u, rows[k + 1], out int pb0);
                    var cen = (a0 + b1) * 0.5f; if (!InMap(a0) && !InMap(a1) && !InMap(b0) && !InMap(b1)) continue;
                    Vector2 Cl(Vector2 q) => new Vector2(Mathf.Clamp(q.x, 0f, (float)SeasideLayout.W), Mathf.Clamp(q.y, 0f, (float)SeasideLayout.H)); a0 = Cl(a0); a1 = Cl(a1); b1 = Cl(b1); b0 = Cl(b0); // 地図の端で、まっすぐ切る
                    if (pa0 != 0 && pa1 != 0 && pb0 != 0 && pb1 != 0) continue;                         // 4点とも川の帯の縁 → 川の帯が覆う
                    if ((pa0 * pa1 < 0) || (pb0 * pb1 < 0) || (pa0 * pb0 < 0) || (pa1 * pb1 < 0)) continue; // 川をまたぐ
                    Vector3 P(Vector2 q) => new Vector3(q.x, TerrainY(q.x, q.y), q.y);
                    var p0 = P(a0); var p1 = P(a1); var p2 = P(b1); var p3 = P(b0);
                    if (Vector3.Cross(p1 - p0, p3 - p0).sqrMagnitude < 1e-6f && Vector3.Cross(p2 - p1, p3 - p2).sqrMagnitude < 1e-6f) continue;
                    double mid = (rows[k] + rows[k + 1]) * 0.5;
                    if (mid < sandEnd && new[] { a0, a1, b0, b1 }.Any(q => SeasideMouth.CoversSand(q.x, q.y))) continue; // 2026-12-22：河口の浜の砂は、SeasideMouth が作る
                    var cls = mid < 1.2 ? Cls.WetSand : mid < sandEnd ? Cls.Sand : mid < prom - 0.05 ? Cls.Paving : Cls.Lawn;
                    if (mid > sandEnd - 0.02 && mid < wall) cls = Cls.Wall; // 堤防の上の縁（壁は別に作る）
                    mb.Quad(SeaTownBuilder.Mat(cls), p0, p1, p2, p3); quads++;
                    var up = Vector3.up * 0.003f;
                    if (rows[k] >= 0.6 && rows[k + 1] <= 2.0) mb.Quad(SeaTownBuilder.Mat(Cls.Sand, rows[k] < 1.2 ? 25 : 0), p0 + up, p1 + up, p2 + up, p3 + up);
                    if (rows[k] >= 1.2 && rows[k + 1] <= 2.0) mb.Quad(SeaTownBuilder.Mat(Cls.WetSand, 25), p0 + up, p1 + up, p2 + up, p3 + up);
                    if (rows[k] >= 3.8 && rows[k + 1] <= 5.0 && pa0 == 0 && pa1 == 0 && pb0 == 0 && pb1 == 0) { float nz = Noise(cen.x * 0.35f, cen.y * 0.35f); int dens = rows[k] < 4.4 ? (nz > 0.5f ? 25 : 12) : (nz > 0.45f ? 25 : 12); mb.Quad(SeaTownBuilder.Mat(Cls.Meadow, dens), p0 + up, p1 + up, p2 + up, p3 + up); }
                }
            var go = mb.Save(parent, "砂浜・堤防の上・遊歩道（海岸の曲線に沿った帯）", $"{folder}/Beach_Mesh.asset", true, true);
            // 堤防：砂浜のいちばん上から、遊歩道の上の低い手すりの壁まで（石。川を渡る所は作らない）
            var stone = SeaTownBuilder.WallMaterial; var g = new SchoolC3.MB(); int segs = 0;
            float wb = SeasidePlan.UY(SeasideElevation.SandTop - 0.3), wt = SeasidePlan.UY(SeasideElevation.PromLevel), pt = wt + 0.14f;
            for (double u = 0; u < total; u += 0.5)
            {
                var a = BeachPoint(u, sandEnd, out int pa); var b = BeachPoint(u + 0.5, sandEnd, out int pb); if (pa != 0 || pb != 0) continue;
                if (!InMap((a + b) * 0.5f)) continue;
                var ai = BeachPoint(u, wall, out _); var bi = BeachPoint(u + 0.5, wall, out _);
                var off = (a - ai).normalized; var nOut = new Vector3(off.x, 0, off.y);
                int s = g.S(stone); float uu = (float)u;
                g.b.AddQuadFacing(s, new Vector3(a.x, wb, a.y), new Vector3(b.x, wb, b.y), new Vector3(b.x, pt, b.y), new Vector3(a.x, pt, a.y), new Vector2(uu, wb), new Vector2(uu + 0.5f, wb), new Vector2(uu + 0.5f, pt), new Vector2(uu, pt), nOut);
                g.b.AddQuadFacing(s, new Vector3(a.x, pt, a.y), new Vector3(b.x, pt, b.y), new Vector3(bi.x, pt, bi.y), new Vector3(ai.x, pt, ai.y), new Vector2(uu, 0), new Vector2(uu + 0.5f, 0), new Vector2(uu + 0.5f, 0.12f), new Vector2(uu, 0.12f), Vector3.up);
                g.b.AddQuadFacing(s, new Vector3(ai.x, wt - 0.02f, ai.y), new Vector3(bi.x, wt - 0.02f, bi.y), new Vector3(bi.x, pt, bi.y), new Vector3(ai.x, pt, ai.y), new Vector2(uu, wt), new Vector2(uu + 0.5f, wt), new Vector2(uu + 0.5f, pt), new Vector2(uu, pt), -nOut);
                segs++;
            }
            var (wm, wmats) = g.Save($"{folder}/SeaWall_Mesh.asset");
            var wgo = new GameObject("堤防"); wgo.transform.SetParent(parent, false); wgo.AddComponent<MeshFilter>().sharedMesh = wm; wgo.AddComponent<MeshRenderer>().sharedMaterials = wmats;
            return $"砂浜の帯 {quads}、堤防 {segs * 0.5f * 4:F0}m";
        }

        // ================= 川の溝（中心の線に沿った帯） =================
        public static string BuildRiverBed(Transform parent, string folder)
        {
            var go = new GameObject("川の溝（川底・岸・護岸・河川敷）"); go.transform.SetParent(parent, false);
            double L = SeasideElevation.Mouth ? E.MouthS + SeasideElevation.MouthUp + 0.5 : E.MouthS + 12; int segs = 0, tris = 0; const double ds = 0.5, segLen = 40; // 2026-12-22：河口の浜（SeasideMouth）の手前まで
            for (double s0 = 0; s0 < L; s0 += segLen)
            {
                var mb = new MB();
                for (double s = s0; s < Math.Min(L, s0 + segLen); s += ds)
                {
                    double sA = s, sB = Math.Min(L, s + ds);
                    var offA = Offsets(sA); var offB = Offsets(sB);
                    var (ax, az) = E.PointAt(sA); var (bx, bz) = E.PointAt(sB); var (dax, daz) = E.DirAt(sA); var (dbx, dbz) = E.DirAt(sB);
                    for (int k = 0; k + 1 < offA.Length; k++)
                    {
                        Vector3 Pt(double cx, double cz, double dx, double dz, double off) { float x = (float)(cx - dz * off), z = (float)(cz + dx * off); return new Vector3(x, TerrainY(x, z), z); }
                        var p0 = Pt(ax, az, dax, daz, offA[k]); var p1 = Pt(bx, bz, dbx, dbz, offB[k]); var p2 = Pt(bx, bz, dbx, dbz, offB[k + 1]); var p3 = Pt(ax, az, dax, daz, offA[k + 1]);
                        if (p0.x < -0.5f && p1.x < -0.5f) continue;
                        double mid = (offA[k] + offA[k + 1]) * 0.5; var mat = BandMat(sA, mid, (p0 + p2) * 0.5f);
                        bool wallM = mat == SeaTownBuilder.WallMaterial;
                        mb.Quad(mat, p0, p1, p2, p3, null, wallM ? new[] { new Vector2((float)sA, p0.y), new Vector2((float)sB, p1.y), new Vector2((float)sB, p2.y), new Vector2((float)sA, p3.y) } : null);
                    }
                }
                if (mb.v.Count == 0) continue;
                tris += mb.Tris; segs++;
                mb.Save(go.transform, $"区間 {s0 * 4:F0}m〜", $"{folder}/RiverBed_{segs}_Mesh.asset");
            }
            return $"川の溝：区間 {segs}、三角形 {tris}";
        }

        static double[] Offsets(double s)
        {
            var (_, half) = E.At(s); double tw = E.TownWeight(s); var l = new List<double>();
            foreach (double f in new[] { 0.0, 0.25, 0.5, 0.75, 0.92 }) l.Add(f * half);
            l.Add(half - 0.02); l.Add(half + 0.02);
            foreach (var (nat, town) in new[] { (0.35, 0.10), (1.0, 0.14), (2.0, 0.8), (2.75, 1.8) }) l.Add(half + nat + (town - nat) * tw);
            l.Add(half + 3.5);
            return l.Where(v => v > 0).Select(v => -v).Concat(l).OrderBy(v => v).ToArray();
        }

        static Material BandMat(double s, double off, Vector3 p)
        {
            var (water, half) = E.At(s); double ad = Math.Abs(off); bool town = E.TownReach(s);
            if (ad < half - 0.01) return SeaTownBuilder.Mat(Cls.RiverBed); // 河口の砂の州は、なめらかな外形の別の面（BuildSandBar）
            if (town && ad < half + 0.16) return SeaTownBuilder.WallMaterial;
            // ★河口の近く（砂浜の帯のそば）は、横の位置だけで絵を決める（乱数で決めると、境が帯の四角の階段に見えた）
            if (!SeasideElevation.Mouth && E.CoastDistance(p.x, p.z) < BeachOut + 3) return ad < half + 0.35 ? SeaTownBuilder.Mat(Cls.WetSand) : SeaTownBuilder.Mat(Cls.Sand);
            if (ad < half + 0.3) return SeaTownBuilder.Mat(Cls.WetBank);
            if (!town)
            {
                var (_, d, curve, _, _) = E.Nearest(p.x, p.z); double bend = SeasideElevation.Smooth(0.1, 0.5, Math.Abs(curve));
                bool outer = Math.Sign(d) == -Math.Sign(curve);
                double bar = 0.3 + 1.9 * bend + 0.4 * Noise(p.x * 0.3f, p.z * 0.3f);
                if (!outer && ad < half + bar) return SeaTownBuilder.Mat(Cls.Gravel);
                if (outer && bend > 0.4 && ad < half + 0.5 + 0.4 * Noise(p.x * 0.4f, p.z * 0.4f) && E.Hills(p.x, p.z) > 1.0) return SeaTownBuilder.Mat(Cls.Rock);
                if (ad < half + 0.5 + 0.5 * Noise(p.x * 0.35f + 5f, p.z * 0.35f)) return SeaTownBuilder.Mat(Cls.WetBank);
                if (!SeasideElevation.Mouth && E.CoastDistance(p.x, p.z) < BeachOut) return SeaTownBuilder.Mat(E.CoastDistance(p.x, p.z) < 1.2 ? Cls.WetSand : Cls.Sand);
            }
            return SeaTownBuilder.Mat(SeaTownBuilder.TopTwo(Weights(p.x, p.z)).a);
        }
    }
}
