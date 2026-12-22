using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-22（指示：段2の感想の残りの直し その2）：河口の浜。前は、砂浜の帯・川の溝の帯・地形の格子・砂の州の 4つの形が重なり、砂と芝の境が 2m の升目の階段になっていた。
    /// 河口のまわりだけ、4つを外し、1枚の面にする。
    /// - 高さは SeasideElevation.MouthGround の 1つの式（海の側の坂と川の側の坂を、丸い角でつなぐ）。
    /// - 色の境（川底・濡れた砂・砂・芝）は、升目ではなく、高さの式の等高線で三角形を切る（折れが小さい曲線になる）。
    /// - 地形の格子と接する縁は、同じ点を使う。砂浜の帯・川の溝の帯とは 0.5 マス重ね、下に 2cm もぐらせる。
    /// 絵と材質は、今ある物だけ。
    /// </summary>
    public static class SeasideMouth
    {
        static SeasideElevation E => SeasidePlan.E;
        const float R = 0.5f, Fine = 0.25f, Tuck = 0.005f, TuckBeach = 0.001f;
        public const string Name = "河口の浜（1枚の面）", CapName = "堤防の端の石";

        /// <summary>河口の浜の高さの式が効く範囲か。</summary>
        public static bool In(float x, float z) { if (!SeasideElevation.Mouth) return false; var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) > 14) return false; return E.MouthAlong(s, E.CoastDistance(x, z)) > SeasideElevation.MouthUp - 0.3 && Math.Abs(d) - E.HalfAt(s) < SeasideElevation.MouthSideB + 0.9; }
        /// <summary>砂浜の帯の砂の点のうち、河口の浜が受け持つ所（0.5 マス分は重ねる）。</summary>
        public static bool CoversSand(float x, float z) { if (!SeasideElevation.Mouth) return false; var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) > 14) return false; return E.MouthAlong(s, E.CoastDistance(x, z)) > SeasideElevation.MouthUp && Math.Abs(d) - E.HalfAt(s) < SeasideElevation.MouthSideB - 0.4; }
        /// <summary>地形の格子（0.5 マス）の升（まん中の点）が、河口の浜の升か。堤防の後ろの遊歩道の下は作らない（今の帯のまま）。</summary>
        public static bool InCell(float mx, float mz)
        {
            if (!In(mx, mz)) return false; double dc = E.CoastDistance(mx, mz); if (dc < -12.2) return false;
            var (s, d, _, _, _) = E.Nearest(mx, mz); double rb = Math.Abs(d) - E.HalfAt(s); return !(rb > SeasideElevation.MouthReach + 0.7 && dc > 6.0 && dc < 6.975);
        }

        // ---- 点の値：0 水面からの高さ（m）、1 砂と芝（正＝芝）、2 川底（負＝川底）、3 濡れた岸（負＝川の濡れた岸） ----
        struct V { public Vector3 p, n; public float a, b, c, d; public float F(int k) => k == 0 ? a : k == 1 ? b : k == 2 ? c : d; }
        static V Mix(V u, V v, float t) => new V { p = Vector3.Lerp(u.p, v.p, t), n = Vector3.Lerp(u.n, v.n, t), a = Mathf.Lerp(u.a, v.a, t), b = Mathf.Lerp(u.b, v.b, t), c = Mathf.Lerp(u.c, v.c, t), d = Mathf.Lerp(u.d, v.d, t) };
        /// <summary>凸の形を、値 k ＝ lv の線で 2つに切る（lo：小さい側、hi：大きい側）。</summary>
        static void Cut(List<V> poly, int k, float lv, out List<V> lo, out List<V> hi)
        {
            lo = new List<V>(); hi = new List<V>();
            for (int i = 0; i < poly.Count; i++)
            {
                var u = poly[i]; var v = poly[(i + 1) % poly.Count]; float fu = u.F(k) - lv, fv = v.F(k) - lv; if (fu <= 0) lo.Add(u); if (fu >= 0) hi.Add(u);
                if (fu * fv < 0) { var m = Mix(u, v, fu / (fu - fv)); lo.Add(m); hi.Add(m); }
            }
        }

        /// <summary>面の高さ（Unity）。堤防の前と遊歩道の下（川の縁から 14m より外）は、砂の高さのまま下へもぐらせる。</summary>
        static float MeshY(float x, float z)
        {
            double dc = E.CoastDistance(x, z);
            if (dc > 5.45 && dc < 6.9) { var (s, d, _, _, _) = E.Nearest(x, z); double rb = Math.Abs(d) - E.HalfAt(s); if (rb > SeasideElevation.MouthReach + 0.05) return SeasidePlan.UY(SeasideElevation.Coast(9, 5.45)); }
            float y = SeasideGround.TerrainY(x, z); if (dc > 5.45 && dc < 7.4) { var (s, d, _, _, _) = E.Nearest(x, z); if (Math.Abs(d) - E.HalfAt(s) > SeasideElevation.MouthReach - 0.05) y -= 0.006f; } // 遊歩道の端の下
            return y;
        }

        public static string Build(Transform parent, string folder)
        {
            // 範囲：川の線の、河口の始まりから海まで
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (double s = E.MouthS + SeasideElevation.MouthUp - 1; s <= E.MouthS + 12; s += 1) { var (px, pz) = E.PointAt(s); x0 = Mathf.Min(x0, (float)px); x1 = Mathf.Max(x1, (float)px); z0 = Mathf.Min(z0, (float)pz); z1 = Mathf.Max(z1, (float)pz); }
            float G(float v) => Mathf.Floor(v / R) * R; x0 = Mathf.Max(0, G(x0 - 13)); z0 = Mathf.Max(0, G(z0 - 13)); x1 = Mathf.Min((float)SeasideLayout.W, G(x1 + 13)); z1 = G(z1 + 13);
            int nx = Mathf.RoundToInt((x1 - x0) / R), nz = Mathf.RoundToInt((z1 - z0) / R); var on = new bool[nx, nz]; for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) on[i, j] = InCell(x0 + (i + 0.5f) * R, z0 + (j + 0.5f) * R);
            bool On(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && on[i, j];
            int fx = nx * 2 + 1, fz = nz * 2 + 1; var ys = new float[fx, fz]; var need = new bool[fx, fz];
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) if (on[i, j]) for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) need[i * 2 + a, j * 2 + b] = true;
            for (int i = 0; i < fx; i++) for (int j = 0; j < fz; j++) if (need[i, j]) ys[i, j] = MeshY(x0 + i * Fine, z0 + j * Fine);
            // 地形の格子と接する縁：辺のまん中の点は、両端の平均（すき間を作らない）
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                {
                    if (!on[i, j]) continue; int I = i * 2, J = j * 2;
                    if (!On(i - 1, j)) ys[I, J + 1] = (ys[I, J] + ys[I, J + 2]) * 0.5f; if (!On(i + 1, j)) ys[I + 2, J + 1] = (ys[I + 2, J] + ys[I + 2, J + 2]) * 0.5f;
                    if (!On(i, j - 1)) ys[I + 1, J] = (ys[I, J] + ys[I + 2, J]) * 0.5f; if (!On(i, j + 1)) ys[I + 1, J + 2] = (ys[I, J + 2] + ys[I + 2, J + 2]) * 0.5f;
                }
            var vs = new V[fx, fz];
            for (int i = 0; i < fx; i++) for (int j = 0; j < fz; j++)
                {
                    if (!need[i, j]) continue; float x = x0 + i * Fine, z = z0 + j * Fine; var (s, d, _, _, _) = E.Nearest(x, z); double dc = E.CoastDistance(x, z), half = E.HalfAt(s), water = E.MouthLevel(s, d); float rb = (float)(Math.Abs(d) - half), dr = (float)(s - E.MouthS), ds = (float)E.MouthAlong(s, dc);
                    float y = ys[i, j]; bool strip = (dr < SeasideElevation.MouthUp + 0.7 && rb < 3.3f) || (rb > SeasideElevation.MouthSideB - 0.7f && dc < 5.5); // 川の溝の帯・砂浜の帯の下へもぐらせる
                    if (strip) y -= dc < 5.5 && rb > 3.3f ? TuckBeach : Tuck;
                    const float e = 0.12f; float hx = MeshY(x + e, z) - MeshY(x - e, z), hz = MeshY(x, z + e) - MeshY(x, z - e);
                    float rel = (float)(SeasideElevation.RefMeters + ys[i, j] * 4 - water);
                    float nz1 = SeasideGround.Noise(x * 0.35f, z * 0.35f) - 0.5f, dt = Mathf.Lerp(ds, dr, (float)SeasideElevation.Smooth(5.0, 7.5, dc)), wide = (float)SeasideElevation.Smooth(-13, -5, dt); // 川の岸では、川に沿った位置で細くして、上流の岸の帯の手前で終える
                    vs[i, j] = new V
                    {
                        p = new Vector3(x, y, z), n = new Vector3(-hx, 2 * e, -hz).normalized, a = rel,
                        b = rel - (Mathf.Lerp(0.2f, 2.1f, wide) + 0.35f * wide * nz1),                                                 // 砂の上の縁：水面から 0.2m（上流）→ 約 2m（河口）
                        c = Mathf.Max(rb + 0.35f, (float)(-dc) - 1.0f),                                                                 // 川底：川の縁から 1.4m 内、海へ 4m まで
                        d = rel - 0.42f * (1f - (float)SeasideElevation.Smooth(-13.5, -7.5, dt + 1.5 * nz1)) + 0.01f,                      // 川の濡れた岸（上流から、くさびの形で終わる）
                    };
                }
            var mats = new List<Material>(); var tri = new Dictionary<Material, List<int>>(); var pv = new List<Vector3>(); var pn = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new Dictionary<(Material, Vector3), int>(); int tris = 0;
            void Emit(Material m, List<V> poly, float up)
            {
                if (poly.Count < 3) return; if (!tri.TryGetValue(m, out var t)) { t = new List<int>(); tri[m] = t; mats.Add(m); } var sc = PixelAssetUtil.UvScaleFor(m);
                int Id(V v) { var p = v.p + Vector3.up * up; if (idx.TryGetValue((m, p), out int k)) return k; k = pv.Count; idx[(m, p)] = k; pv.Add(p); pn.Add(v.n.normalized); uv.Add(new Vector2(p.x * sc.x, p.z * sc.y)); return k; }
                for (int i = 1; i + 1 < poly.Count; i++)
                {
                    var a = poly[0]; var b = poly[i]; var c = poly[i + 1]; float cr = (b.p.z - a.p.z) * (c.p.x - a.p.x) - (b.p.x - a.p.x) * (c.p.z - a.p.z); if (Mathf.Abs(cr) < 1e-7f) continue; // つぶれた三角形は作らない
                    if (cr > 0) t.AddRange(new[] { Id(a), Id(b), Id(c) }); else t.AddRange(new[] { Id(a), Id(c), Id(b) }); tris++;
                }
            }
            Material sand = SeaTownBuilder.Mat(Cls.Sand), wet = SeaTownBuilder.Mat(Cls.WetSand), bed = SeaTownBuilder.Mat(Cls.RiverBed), bank = SeaTownBuilder.Mat(Cls.WetBank), sand25 = SeaTownBuilder.Mat(Cls.Sand, 25), wet25 = SeaTownBuilder.Mat(Cls.WetSand, 25);
            const float WetTop = 0.248f, S0 = 0.10f, S1 = 0.483f, Up = 0.003f; // 今の砂浜の帯の境（海岸から 1.2・0.6・2.0 マス）の高さと同じ
            for (int i = 0; i < nx * 2; i++) for (int j = 0; j < nz * 2; j++)
                {
                    int ci = i / 2, cj = j / 2; if (!on[ci, cj]) continue; var q = new[] { vs[i, j], vs[i, j + 1], vs[i + 1, j + 1], vs[i + 1, j] };
                    float mx = x0 + (ci + 0.5f) * R, mz = z0 + (cj + 0.5f) * R; Material g0 = null, g1 = null; // 芝の絵は、地形の格子と同じ決め方（升ごと。隣の升と同じ絵）
                    foreach (var tr in new[] { new List<V> { q[0], q[1], q[2] }, new List<V> { q[0], q[2], q[3] } })
                    {
                        Cut(tr, 1, 0f, out var low, out var grass);
                        if (grass.Count >= 3)
                        {
                            if (g0 == null) { var (ca, cb, share) = SeaTownBuilder.TopTwo(SeasideGround.Weights(mx, mz)); g0 = SeaTownBuilder.Mat(ca); share = Mathf.Clamp01(share + 0.16f * (SeasideGround.Noise(mx * 0.7f, mz * 0.7f) - 0.5f)); if (share >= 0.1f) g1 = SeaTownBuilder.Mat(cb, share < 0.2f ? 12 : share < 0.29f ? 25 : share < 0.39f ? 37 : 50); }
                            Emit(g0, grass, 0); if (g1 != null) Emit(g1, grass, 0.004f);
                        }
                        if (low.Count < 3) continue;
                        Cut(low, 2, 0f, out var under, out var rest); if (under.Count >= 3) Emit(bed, under, 0); if (rest.Count < 3) continue;
                        Cut(rest, 3, 0f, out var bk, out var beach); if (bk.Count >= 3) Emit(bank, bk, 0); if (beach.Count < 3) continue;
                        Cut(beach, 0, WetTop, out var w, out var dry);
                        if (w.Count >= 3) { Emit(wet, w, 0); Cut(w, 0, S0, out _, out var w2); if (w2.Count >= 3) Emit(sand25, w2, Up); }
                        if (dry.Count >= 3) { Emit(sand, dry, 0); Cut(dry, 0, S1, out var d2, out _); if (d2.Count >= 3) Emit(wet25, d2, Up); }
                    }
                }
            var mesh = new Mesh { name = "Mouth_Mesh", indexFormat = pv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(pv); mesh.SetNormals(pn); mesh.SetUVs(0, uv); mesh.subMeshCount = mats.Count; for (int i = 0; i < mats.Count; i++) mesh.SetTriangles(tri[mats[i]], i); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, $"{folder}/Mouth_Mesh.asset"); var go = new GameObject(Name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            return $"河口の浜：升 {on.Cast<bool>().Count(v => v)}、三角形 {tris}、" + Caps(parent, folder);
        }

        /// <summary>堤防の壁の、河口の側の 2つの端をふさぐ石（壁の断面が開いていて、裏側が見えていた）。堤防の形は変えない。</summary>
        static string Caps(Transform parent, string folder)
        {
            var kit = new Dan2Kit(SeaTownBuilder.WallMaterial); double end = SeasideElevation.SandEnd, wall = SeasideElevation.WallTop; int n = 0; bool? prev = null; double total = E.CoastLength;
            bool InM(Vector2 p) => p.x > -0.01f && p.x < SeasideLayout.W + 0.01f && p.y > -0.01f && p.y < SeasideLayout.H + 0.01f;
            for (double u = 0; u <= total; u += 0.5)
            {
                var (p, inl) = E.CoastAt(u); var a = SeasidePlan.V(p + inl * end); if (!InM(a)) { prev = null; continue; } var (s, d, _, _, _) = E.Nearest(a.x, a.y); bool wallHere = !(Math.Abs(d) < SeasideGround.StripReach(s) && s > 0.3 && s < E.MouthS + 12);
                if (prev.HasValue && prev.Value != wallHere)
                {
                    double ue = wallHere ? u : u - 0.5; var (p2, in2) = E.CoastAt(ue); var c = SeasidePlan.V(p2 + in2 * ((end + wall) * 0.5)); var iv = SeasidePlan.V(in2); float hw = (float)(wall - end) * 0.5f + 0.012f, y0 = SeasidePlan.UY(SeasideElevation.SandTop - 0.6), y1 = SeasidePlan.UY(SeasideElevation.PromLevel) + 0.14f + 0.01f;
                    // 壁の端から、遊歩道の敷石の端（川の縁から 14m の線。最大 2m）まで延ばす
                    var tan = (SeasidePlan.V(E.CoastAt(ue + (wallHere ? -0.3 : 0.3)).p) - SeasidePlan.V(p2)).normalized; float ext = 0; for (int i = 0; i < 30; i++) { var q = c + tan * ext; var (s2, d2, _, _, _) = E.Nearest(q.x, q.y); if (Math.Abs(d2) < SeasideGround.StripReach(s2) - 0.02f) break; ext += 0.02f; }
                    var rt = new Vector2(iv.y, -iv.x); bool pos = Vector2.Dot(rt, tan) > 0; kit.b.SetTransform(Matrix4x4.TRS(new Vector3(c.x, 0, c.y), Quaternion.LookRotation(new Vector3(iv.x, 0, iv.y)), Vector3.one)); kit.Box(0, new Vector3(pos ? -0.02f : -ext - 0.02f, y0, -hw), new Vector3(pos ? ext + 0.02f : 0.02f, y1, hw)); n++;
                    // 遊歩道の端（川の縁から 14m の線）に沿う袖の壁：堤防から、芝まで
                    var pts = new List<Vector2>(); float xs = 0; for (double dc = (end + wall) * 0.5; dc <= 7.3; dc += 0.1) { Vector2 At(float t) => SeasidePlan.V(p2 + in2 * dc) + tan * t; float t0 = -3f; for (int i = 0; i < 300; i++) { var q = At(t0); var (s2, d2, _, _, _) = E.Nearest(q.x, q.y); if (Math.Abs(d2) < SeasideGround.StripReach(s2)) break; t0 += 0.02f; } xs = t0; pts.Add(At(xs)); }
                    var pa = pts[0]; var pb = pts[pts.Count - 1]; var dv = (pb - pa).normalized; float Lw = (pb - pa).magnitude; kit.b.SetTransform(Matrix4x4.TRS(new Vector3(pa.x, 0, pa.y), Quaternion.LookRotation(new Vector3(dv.x, 0, dv.y)), Vector3.one)); kit.Box(0, new Vector3(-hw, y0, -hw), new Vector3(hw, y1 - 0.002f, Lw + hw));
                }
                prev = wallHere;
            }
            kit.b.SetTransform(null); if (n > 0) Dan2Place.Save(parent, kit, CapName, $"{folder}/SeaWallCap_Mesh.asset"); return $"堤防の端の石 {n}";
        }

        // ================= 今のシーンに当てる =================
        [MenuItem("PixelCity/海辺の町（段2）/感想の残りの直し その2 河口の浜（12-22。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());
        public static string Apply()
        {
            SeasideCompact.On = true; var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root).transform; Transform ground = root.Find("地面"), water = root.Find("水"); var log = new List<string>(); string F = SeasideBuilder.Folder;
            // 前の地面の高さ（草や小物を、同じ高さの差で動かすため）
            SeasideElevation.MouthOn = false; SeasidePlan.Prepare(); SeaTownBuilder.InitMaterials(); SeasideGround.BuildField(); var old = new Dictionary<Vector2, float>(); var oldE = SeasidePlan.E;
            float OldY(Vector2 q) => old[q];
            var cards = new List<(PixelBillboards pb, int i, Vector2 q)>(); var gr = scene.GetRootGameObjects().FirstOrDefault(x => x.name == SeasideGrass.RootName);
            bool Near(Vector2 q) { var (s, d, _, _, _) = oldE.Nearest(q.x, q.y); return oldE.MouthAlong(s, oldE.CoastDistance(q.x, q.y)) > SeasideElevation.MouthUp - 1 && Math.Abs(d) < 15; }
            if (gr != null) foreach (var pb in gr.GetComponentsInChildren<PixelBillboards>(true)) for (int i = 0; i < pb.cards.Count; i++) { var w = pb.transform.TransformPoint(pb.cards[i].position); var q = new Vector2(w.x, w.z); if (q.x > 75 || q.y > 28 || !Near(q)) continue; cards.Add((pb, i, q)); old[q] = SeasideGround.TerrainY(q.x, q.y); }
            var objs = new List<(Transform t, Vector2 q)>(); foreach (var r in scene.GetRootGameObjects()) foreach (var t in r.GetComponentsInChildren<Transform>(true)) { if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && !t.name.StartsWith("川岸の低木")) continue; if (t.parent != null && PrefabUtility.IsPartOfPrefabInstance(t.parent)) continue; var q = new Vector2(t.position.x, t.position.z); if (q.x > 75 || q.y > 28 || !Near(q)) continue; objs.Add((t, q)); old[q] = SeasideGround.TerrainY(q.x, q.y); }
            SeasideElevation.MouthOn = true; SeasidePlan.Prepare(); SeasideGround.BuildField(); SeasideBridges.Prepare();
            // 地面：地形の 1区画（48,0 と 24,0）・砂浜の帯・川の溝・河口の浜・地図の端
            var terr = ground.Find("地形（海抜の地面）"); foreach (var (ci, cj) in new[] { (1, 0), (2, 0), (3, 0) }) { var t = terr.Cast<Transform>().FirstOrDefault(x => x.name.StartsWith($"区画 {ci * 24},{cj * 24}（")); if (t != null) log.Add(Dan2NorthLink.Swap(terr, t.name, p => SeasideGround.BuildOneChunk(p, F, ci, cj))); }
            log.Add(Dan2NorthLink.Swap(ground, "砂浜・堤防の上・遊歩道（海岸の曲線に沿った帯）", p => SeasideGround.BuildBeach(p, F))); { var wall = ground.Find("堤防"); wall.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{F}/SeaWall_Mesh.asset"); }
            Replace(ground, "川の溝（川底・岸・護岸・河川敷）", p => SeasideGround.BuildRiverBed(p, F), log); foreach (var n in new[] { "河口の砂の州（なめらかな外形）", Name, CapName }) foreach (var t in ground.Cast<Transform>().Where(x => x.name == n).ToList()) Object.DestroyImmediate(t.gameObject);
            log.Add(Build(ground, F)); log.Add(Dan2NorthLink.Swap(ground, "地図の端の土の側面（ジオラマの台の縁）", p => SeasideGround.BuildSkirt(p, F)));
            Replace(water, "川の水面（流れ）", p => SeasideWater.BuildRiver(p, F), log); { var sea = water.Find("海（水面 0m）"); log.Add(Dan2NorthLink.Swap(sea, "地図の端の海の断面（段1b）", p => { SeasideWater.BuildSeaCutOnly(p, F); return "海の断面"; })); }
            log.Add(SeasideGround.ClampToMap(ground, water));
            // 草と小物：地面といっしょに上下。濡れた砂・水の上になった草は外す
            int moved = 0, cut = 0; foreach (var g in cards.GroupBy(c => c.pb)) { var pb = g.Key; var list = pb.cards.ToList(); var drop = new HashSet<int>(); foreach (var (_, i, q) in g) { float ny = SeasideGround.TerrainY(q.x, q.y), dy = ny - OldY(q); if (IsWet(q, 0.45f)) { drop.Add(i); cut++; continue; } if (Mathf.Abs(dy) < 1e-4f) continue; var c = list[i]; var w = pb.transform.TransformPoint(c.position); w.y += dy; c.position = pb.transform.InverseTransformPoint(w); list[i] = c; moved++; } pb.cards = list.Where((_, i) => !drop.Contains(i)).ToList(); EditorUtility.SetDirty(pb); }
            int om = 0, oc = 0; foreach (var (t, q) in objs) { if (t == null) continue; float dy = SeasideGround.TerrainY(q.x, q.y) - OldY(q); if (t.name.StartsWith("川岸の低木") && IsWet(q, 0.45f)) { Object.DestroyImmediate(t.gameObject); oc++; continue; } if (Mathf.Abs(dy) < 1e-4f) continue; log.Add($"{t.name}({q.x:F1},{q.y:F1}) {dy * 400:F0}cm"); t.position += Vector3.up * dy; om++; }
            log.Add($"草 {moved} を上下・{cut} を外した、物 {om} を上下・{oc} を外した"); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); return string.Join("\n", log);
        }
        static bool IsWet(Vector2 q, float m) { var (s, d, _, _, _) = E.Nearest(q.x, q.y); return SeasideElevation.RefMeters + SeasidePlan.Hg(q.x, q.y) * 4 - E.MouthLevel(s, d) < m; }
        static void Replace(Transform parent, string name, Func<Transform, string> build, List<string> log) { var t = parent.Find(name); int at = t != null ? t.GetSiblingIndex() : parent.childCount; if (t != null) Object.DestroyImmediate(t.gameObject); log.Add(build(parent)); parent.Find(name).SetSiblingIndex(at); }
    }
}
