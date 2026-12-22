using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using Object = UnityEngine.Object;
using Cls = PixelCity.EditorTools.SeaTownBuilder.Cls;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊B）：水。前回（NewTown_Sea の SeaTownCoast・SeaTownRiver）の作りを、海辺の町の海岸の曲線と川に合わせた物。
    /// - 海：海面 0m の、沖の濃い青の板（★地図の外の海の側まで延ばす。陸の地面は地図の外に作らない）、岸の近くの明るい海（海岸の曲線に沿った透明の帯 3段）、寄せて返す波の白い帯 3本（SeaWaves）。
    /// - 川：水面は中心の線に沿った帯。区間ごとの速さで、絵を下流へ送る（RiverFlow）。滝の段（段3で作る）の下に白い水。河口は、川の水を海の上へ延ばし、網点の濃さを下げて混ぜる。流れていく落ち葉。
    /// 標準の素材（URP Lit。水面は透明）だけ。
    /// </summary>
    public static class SeasideWater
    {
        static SeasideElevation E => SeasidePlan.E;
        const float Dot = 1f / 128f;

        static Material Transparent(string name, string tex, float alpha, float smooth)
        {
            var m = CornerBuilder.Lit(name, $"SeaTown/{tex}.png", new Color(1f, 1f, 1f, alpha), smooth);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            // 2026-12-22（その8）：URP の検査（ShaderGUI）が付ける値にそろえてから書く（_SrcBlend 5→1、描く順 3000）。そろえないと、再生・保存のたびに、材質のファイルが書き換わる
            UnityEditor.BaseShaderGUI.SetupMaterialBlendMode(m);
            EditorUtility.SetDirty(m); return m;
        }

        sealed class Strip
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count; v.AddRange(new[] { a, b, c, d }); uv.AddRange(new[] { ua, ub, uc, ud });
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), Vector3.up) >= 0) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            public Renderer Save(Transform parent, string name, string asset, Material m)
            {
                var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(asset), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, asset);
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
                return r;
            }
        }

        // ================= 海 =================
        /// <summary>沖の向き（海岸の曲線の、地図の中の部分の平均）。</summary>
        public static Vector3 Offshore()
        {
            var acc = Vector2.zero; double total = E.CoastLength;
            for (double u = 0; u < total; u += 2) { var (p, inl) = E.CoastAt(u); if (p.X < 0 || p.X > SeasideLayout.W || p.Z < 0 || p.Z > SeasideLayout.H) continue; acc -= SeasidePlan.V(inl); }
            acc.Normalize(); return new Vector3(acc.x, 0, acc.y);
        }

        public static string BuildSea(Transform parent, string folder)
        {
            var go = new GameObject("海（水面 0m）"); go.transform.SetParent(parent, false);
            float y0 = SeasidePlan.UY(0);
            // 沖の濃い青：地図の南西の外まで（陸の地面の下に入る所は、地面が覆う）
            var seaMat = CornerBuilder.Lit("M_Sea_SeaWater", "SeaTown/sea_sea_deep.png", Color.white, 0.6f);
            var mb = new SeasideGround.MB();
            if (SeasideCompact.On)
            {
                // ★段1b 塊D：海は地図の台の縁で切る（地図の四角の中だけ。5 マスの板）。地図の端の海の所には、水の断面（ジオラマの海の切り口）を立てる
                float W = (float)SeasideLayout.W, H = (float)SeasideLayout.H;
                for (float x = 0; x < W - 1e-3f; x += 5) for (float z = 0; z < H - 1e-3f; z += 5)
                    {
                        float x1 = Mathf.Min(W, x + 5), z1 = Mathf.Min(H, z + 5); bool any = false;
                        foreach (var (cx, cz) in new[] { (x, z), (x1, z), (x, z1), (x1, z1) }) if (E.CoastDistance(cx, cz) < 2) any = true;
                        if (any) mb.Quad(seaMat, new Vector3(x, y0, z), new Vector3(x, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y0, z), Vector3.up);
                    }
                mb.Save(go.transform, "沖の海（地図の中だけ）", $"{folder}/SeaWater_Mesh.asset", false);
                BuildSeaCut(go.transform, folder, y0);
            }
            else
            for (float x = -320; x < 140; x += 20) for (float z = -280; z < 120; z += 20)
                {
                    // 海岸の曲線の陸の側に、まるごと入る板は作らない
                    bool any = false; foreach (var (cx, cz) in new[] { (x, z), (x + 20, z), (x, z + 20), (x + 20, z + 20) }) if (E.CoastDistance(cx, cz) < 2) any = true;
                    if (!any) continue;
                    mb.Quad(seaMat, new Vector3(x, y0, z), new Vector3(x, y0, z + 20), new Vector3(x + 20, y0, z + 20), new Vector3(x + 20, y0, z), Vector3.up);
                }
            if (!SeasideCompact.On) mb.Save(go.transform, "沖の海", $"{folder}/SeaWater_Mesh.asset", false);
            // 岸の近くの明るい海（沖へうすく。3段）
            int k = 0;
            foreach (var (a, b, alpha) in new[] { (-1.5f, 5f, 0.78f), (5f, 7.5f, 0.5f), (7.5f, 10f, 0.25f) })
            {
                k++; var m = Transparent($"M_Seaside_SeaShore{k}", "sea_sea_shore", alpha, 0.75f);
                Put(go.transform, $"岸の近くの海 {k}（{alpha:P0}）", Band($"{folder}/SeaShore_{k}_Mesh.asset", -a, -b, y0 + 0.002f, 1f, false, 0f), m);
            }
            // 寄せて返す波の白い帯（3本）
            var waves = go.AddComponent<SeaWaves>(); var wm = Transparent("M_Seaside_Wave", "sea_wave", 0.9f, 0.75f);
            var bands = new List<SeaWaves.Band>();
            foreach (var (dc, ph, reach) in new[] { (-1.2f, 0f, 1.6f), (-2.6f, 0.33f, 2.2f), (-4.0f, 0.66f, 2.8f) })
            {
                var holder = new GameObject($"波の帯（沖 {-dc}）"); holder.transform.SetParent(go.transform, false);
                var r = Put(holder.transform, "帯", Band($"{folder}/SeaWave_{bands.Count + 1}_Mesh.asset", dc, dc - 0.45f, y0 + 0.004f, 1f, true, reach + 0.4f), wm); // 段1b：波は岸へ reach まで動くので、地図の端から reach＋0.4 内側で切る
                bands.Add(new SeaWaves.Band { renderer = r, phase = ph, reach = reach });
            }
            waves.bands = bands.ToArray(); waves.offshore = Offshore(); waves.period = 6f; waves.Apply(); EditorUtility.SetDirty(waves);
            return "海：沖の板、岸の近くの海 3段、波の白い帯 3本";
        }

        static bool InMapish(Vector2 p) => p.x > -6 && p.x < SeasideLayout.W + 6 && p.y > -6 && p.y < SeasideLayout.H + 6;
        /// <summary>海岸の曲線に沿った帯（dc0〜dc1）。川の溝の帯の中は作らない（河口の混ざる水が覆う）。UV：u＝岸に沿った距離、v＝沖への距離。</summary>
        /// <summary>★段1b：地図の四角（inset だけ内側）に点を入れる。つめた形だけ（段1の形は、そのまま）。</summary>
        static Vector2 ClipMap(Vector2 p, float inset) => !SeasideCompact.On ? p : new Vector2(Mathf.Clamp(p.x, inset, (float)SeasideLayout.W - inset), Mathf.Clamp(p.y, inset, (float)SeasideLayout.H - inset));
        static bool InMap(Vector2 p, float inset) => !SeasideCompact.On || (p.x > inset && p.x < SeasideLayout.W - inset && p.y > inset && p.y < SeasideLayout.H - inset);

        /// <summary>★段1b 塊D：地図の端の海の所の、水の断面（海の底の土 → 水面）。土の側面（BuildSkirt）が作らない所だけ。</summary>
        public static void BuildSeaCutOnly(Transform parent, string folder) => BuildSeaCut(parent, folder, SeasidePlan.UY(0));
        static void BuildSeaCut(Transform parent, string folder, float y0)
        {
            var water = CornerBuilder.Lit("M_Seaside_SeaCut_1b", "SeaTown/sea_sea_deep.png", new Color(0.62f, 0.74f, 0.86f), 0.5f);
            var soil = SeaTownBuilder.Mat(Cls.ForestSoil); var mb = new SeasideGround.MB(); float bottom = SeasidePlan.UY(-6); float len = 0;
            void Edge(Vector2 a, Vector2 b, Vector3 outN)
            {
                int n = Mathf.CeilToInt((b - a).magnitude / 0.5f);
                for (int k = 0; k < n; k++)
                {
                    var p0 = Vector2.Lerp(a, b, k / (float)n); var p1 = Vector2.Lerp(a, b, (k + 1f) / n);
                    float t0 = SeasideGround.TerrainY(p0.x, p0.y), t1 = SeasideGround.TerrainY(p1.x, p1.y); if (t0 >= SeasidePlan.UY(0.05) && t1 >= SeasidePlan.UY(0.05)) continue; // 陸は土の側面
                    float u0 = Vector2.Dot(p0, new Vector2(-outN.z, outN.x)), u1 = Vector2.Dot(p1, new Vector2(-outN.z, outN.x));
                    float s0 = Mathf.Min(t0, y0), s1 = Mathf.Min(t1, y0);
                    mb.Quad(soil, new Vector3(p0.x, bottom, p0.y), new Vector3(p1.x, bottom, p1.y), new Vector3(p1.x, s1, p1.y), new Vector3(p0.x, s0, p0.y), outN, new[] { new Vector2(u0, bottom), new Vector2(u1, bottom), new Vector2(u1, s1), new Vector2(u0, s0) });
                    if (s0 < y0 - 1e-4f || s1 < y0 - 1e-4f)
                        mb.Quad(water, new Vector3(p0.x, s0, p0.y), new Vector3(p1.x, s1, p1.y), new Vector3(p1.x, y0, p1.y), new Vector3(p0.x, y0, p0.y), outN, new[] { new Vector2(u0, s0), new Vector2(u1, s1), new Vector2(u1, y0), new Vector2(u0, y0) });
                    len += 0.5f;
                }
            }
            float W = (float)SeasideLayout.W, H = (float)SeasideLayout.H;
            Edge(new Vector2(0, 0), new Vector2(W, 0), Vector3.back); Edge(new Vector2(W, 0), new Vector2(W, H), Vector3.right);
            Edge(new Vector2(W, H), new Vector2(0, H), Vector3.forward); Edge(new Vector2(0, H), new Vector2(0, 0), Vector3.left);
            if (len > 0) mb.Save(parent, "地図の端の海の断面（段1b）", $"{folder}/SeaCut_Mesh.asset", false);
        }

        static Mesh Band(string asset, float dc0, float dc1, float y, float step, bool skipRiver = true, float inset = 0f)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); double total = E.CoastLength;
            for (double u = 0; u < total; u += step)
            {
                Vector2 P(double uu, double dc) { var (p, inl) = E.CoastAt(uu); return SeasidePlan.V(p + inl * dc); }
                var a0 = P(u, dc0); var a1 = P(u + step, dc0); var b1 = P(u + step, dc1); var b0 = P(u, dc1);
                if (!InMapish(a0) && !InMapish(b1)) continue;
                if (!InMap((a0 + a1 + b1 + b0) * 0.25f, inset)) continue; // 段1b：地図の四角の外は作らない
                a0 = ClipMap(a0, inset); a1 = ClipMap(a1, inset); b1 = ClipMap(b1, inset); b0 = ClipMap(b0, inset);
                var c = (a0 + b1) * 0.5f; var (s, d, _, _, _) = E.Nearest(c.x, c.y); if (skipRiver && Math.Abs(d) < E.HalfAt(s) + 1.5 && s < E.MouthS + 14) continue; // 波の帯だけ、川の所は作らない（岸の近くの明るい海は、河口の上も続ける）
                int i = v.Count;
                v.Add(new Vector3(a0.x, y, a0.y)); v.Add(new Vector3(a1.x, y, a1.y)); v.Add(new Vector3(b1.x, y, b1.y)); v.Add(new Vector3(b0.x, y, b0.y));
                uv.Add(new Vector2((float)u, dc0)); uv.Add(new Vector2((float)(u + step), dc0)); uv.Add(new Vector2((float)(u + step), dc1)); uv.Add(new Vector2((float)u, dc1));
                if (Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), Vector3.up) >= 0) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(asset), indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList()); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, asset); return mesh;
        }
        static Renderer Put(Transform parent, string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return r;
        }

        // ================= 川の水面 =================
        public static string BuildRiver(Transform parent, string folder)
        {
            var go = new GameObject("川の水面（流れ）"); go.transform.SetParent(parent, false);
            var flow = go.AddComponent<RiverFlow>();
            double sFall = E.Steps[0].s, sEdge = E.SAtZ(SeasideElevation.ForestEdge(SeasideCompact.Xu(560)) + 2), sTown = E.TownReachS0, sBr = E.SAtZ(SeasideCompact.Zu(278));
            var secs = new List<(double a, double b, string tex, float speed, float alpha, string name)>
            {
                (0, sFall, "sea_river_fast", 0.85f, 0.72f, "上流（森の谷）"),
                (sFall, sEdge, "sea_river_fast", 0.65f, 0.75f, "滝の段の下（森の中）"),
                (sEdge, sTown, "sea_river_slow", 0.45f, 0.8f, "森の縁から街の北"),
                (sTown, sBr, "sea_river_slow", 0.3f, 0.84f, "街のそば"),
                (sBr, E.MouthS, "sea_river_slow", 0.22f, 0.86f, "車道の橋から河口"),
            };
            var parts = new List<RiverFlow.Part>(); int ns = 0; const double ds = 0.5;
            Vector3 Pt(double s, double off, double w) { var (cx, cz) = E.PointAt(s); var (dx, dz) = E.DirAt(s); return new Vector3((float)(cx - dz * off), SeasidePlan.UY(w), (float)(cz + dx * off)); }
            foreach (var (a, b, tex, speed, alpha, name) in secs)
            {
                if (b <= a) continue; ns++;
                var main = Transparent($"M_Seaside_River{ns}", tex, alpha, 0.7f); var edge = Transparent($"M_Seaside_River{ns}_Edge", "sea_river_slow", Mathf.Min(0.9f, alpha + 0.04f), 0.6f);
                var sm = new Strip(); var se = new Strip();
                for (double s = a; s < b - 1e-6; s += ds)
                {
                    double s1 = Math.Min(b, s + ds); var (w0, h0) = E.At(s + 1e-4); var (w1, h1) = E.At(s1 - 1e-4);
                    double e0 = 0.15, e1 = 0.15; if (SeasideElevation.Mouth) { double Ex(double q) => 0.15 + 0.6 * SeasideElevation.Smooth(-12, -6, q - E.MouthS); e0 = Ex(s); e1 = Ex(s1); } // 2026-12-22：河口の近くは、砂の下まで広げる（水ぎわの線は、砂の面の高さで決まる）
                    double[] o0 = { -h0 - e0, -0.7 * h0, 0.7 * h0, h0 + e0 }, o1 = { -h1 - e1, -0.7 * h1, 0.7 * h1, h1 + e1 };
                    for (int k = 0; k < 3; k++)
                    {
                        var p0 = Pt(s, o0[k], w0); var p1 = Pt(s1, o1[k], w1); var p2 = Pt(s1, o1[k + 1], w1); var p3 = Pt(s, o0[k + 1], w0);
                        (k == 1 ? sm : se).Quad(p0, p1, p2, p3, new Vector2((float)o0[k], (float)s), new Vector2((float)o1[k], (float)s1), new Vector2((float)o1[k + 1], (float)s1), new Vector2((float)o0[k + 1], (float)s));
                    }
                }
                var rm = sm.Save(go.transform, $"水面 {ns}：{name}（速さ {speed}）", $"{folder}/RiverWater_{ns}_Mesh.asset", main);
                var re = se.Save(go.transform, $"水面 {ns}：{name}・岸の近くのゆるい帯", $"{folder}/RiverWater_{ns}_Edge_Mesh.asset", edge);
                parts.Add(new RiverFlow.Part { renderer = rm, speed = speed }); parts.Add(new RiverFlow.Part { renderer = re, speed = speed * 0.45f });
            }
            // 滝の段（段3で作る）の下の白い水
            var foam = Transparent("M_Seaside_RiverFoam", "sea_foam", 0.9f, 0.4f); var sf = new Strip();
            foreach (var (s0, kind) in E.Steps)
                for (double s = s0 - 0.3; s < s0 + 2.4; s += 0.3)
                {
                    double s1 = s + 0.3; var (w0, h0) = E.At(s); var (w1, h1) = E.At(s1);
                    var p0 = Pt(s, -h0, w0); var p1 = Pt(s1, -h1, w1); var p2 = Pt(s1, h1, w1); var p3 = Pt(s, h0, w0); p0.y += 0.004f; p1.y += 0.004f; p2.y += 0.004f; p3.y += 0.004f;
                    sf.Quad(p0, p1, p2, p3, new Vector2((float)-h0, (float)s), new Vector2((float)-h1, (float)s1), new Vector2((float)h1, (float)s1), new Vector2((float)h0, (float)s));
                }
            int pierFoam = 0;
            if (SeasideCompact.On)
            {
                // ★段1b 塊B：車道の橋の橋脚の下流の白い泡（段1の NewTown_Sea と同じ作り。流れの向きに細くなる帯。水面と一緒に流れる）
                SeasideBridges.Prepare(); var bc = SeasideBridges.RoadBridge.c; var (s0, _, _, _, _) = E.Nearest(bc.x, bc.y); var (adx, adz) = E.DirAt(s0);
                double sStart = s0 + SeasideBridges.PierHalfAlong(new Vector3((float)adx, 0, (float)adz)) * 0.85;
                for (double s = sStart; s < sStart + 2.5; s += 0.3)
                {
                    double s1 = s + 0.3, wdt = 0.24 * (1 - (s - sStart) / 2.9), wdt1 = 0.24 * (1 - (s1 - sStart) / 2.9); var (w0, _) = E.At(s); var (w1, _) = E.At(s1);
                    var p0 = Pt(s, -wdt, w0); var p1 = Pt(s1, -wdt1, w1); var p2 = Pt(s1, wdt1, w1); var p3 = Pt(s, wdt, w0); p0.y += 0.004f; p1.y += 0.004f; p2.y += 0.004f; p3.y += 0.004f;
                    sf.Quad(p0, p1, p2, p3, new Vector2((float)-wdt, (float)s), new Vector2((float)-wdt1, (float)s1), new Vector2((float)wdt1, (float)s1), new Vector2((float)wdt, (float)s));
                }
                pierFoam = 1;
            }
            var rf = sf.Save(go.transform, pierFoam > 0 ? "白い水と泡（滝の段の下・橋脚の下流）" : "白い水（滝の段の下）", $"{folder}/RiverFoam_Mesh.asset", foam);
            parts.Add(new RiverFlow.Part { renderer = rf, speed = 1.1f });
            // 河口：川の水の先を、海の上へ。網点の濃さを下げながら、海の色へ混ぜる（50 → 25 → 12%）
            int seg = 0;
            // ★河口の混ざる水の先は、横の筋（12本）ごとに長さを変えた、丸い先（だ円）にする（前回は、先がまっすぐで四角く見えた）
            foreach (var (a, b, dens) in new[] { (E.MouthS - 3.0, E.MouthS + 2.5, 50), (E.MouthS + 2.5, E.MouthS + 6.5, 25), (E.MouthS + 6.5, E.MouthS + 11.0, 12) })
            {
                var mm = DitherMat($"sea_mouth_d{dens}", $"{SeaTownBuilder.TexDir}/sea_mouth.png", dens); var st = new Strip(); seg++;
                double W(double s) { var (_, hh) = E.At(s); return hh + 0.15 + 1.2 * SeasideElevation.Smooth(E.MouthS - 3, E.MouthS + 11, s); }
                const int lanes = 12;
                for (int ln = 0; ln < lanes; ln++)
                {
                    double u0 = -1 + 2.0 * ln / lanes, u1 = -1 + 2.0 * (ln + 1) / lanes, um = Math.Max(Math.Abs(u0), Math.Abs(u1));
                    // 段の境も、横の筋ごとに丸く（入れ子のだ円）。始まりは前の段の終わり
                    double Bd(double edge) => edge <= E.MouthS - 3.0 + 1e-6 ? edge : E.MouthS - 3.0 + (edge - (E.MouthS - 3.0)) * Math.Sqrt(Math.Max(0.05, 1 - um * um)) * (0.88 + 0.12 * Math.Sin(ln * 1.7));
                    double sFrom = Bd(a), sTo = Bd(b);
                    for (double s = sFrom; s < sTo - 1e-6; s += ds)
                    {
                        double s1 = Math.Min(sTo, s + ds); double h0 = W(s), h1 = W(s1);
                        var p0 = Pt(s, u0 * h0, 0); var p1 = Pt(s1, u0 * h1, 0); var p2 = Pt(s1, u1 * h1, 0); var p3 = Pt(s, u1 * h0, 0); p0.y += 0.006f; p1.y += 0.006f; p2.y += 0.006f; p3.y += 0.006f;
                        if (SeasideCompact.On) // 段1b：河口の混ざる水も、地図の四角で切る
                        {
                            var cc = new Vector2((p0.x + p1.x + p2.x + p3.x) * 0.25f, (p0.z + p1.z + p2.z + p3.z) * 0.25f); if (!InMap(cc, 0)) continue;
                            Vector3 C3(Vector3 p) { var q = ClipMap(new Vector2(p.x, p.z), 0); return new Vector3(q.x, p.y, q.y); }
                            p0 = C3(p0); p1 = C3(p1); p2 = C3(p2); p3 = C3(p3);
                        }
                        st.Quad(p0, p1, p2, p3, new Vector2((float)(u0 * h0), (float)s), new Vector2((float)(u0 * h1), (float)s1), new Vector2((float)(u1 * h1), (float)s1), new Vector2((float)(u1 * h0), (float)s));
                    }
                }
                var r = st.Save(go.transform, $"河口の混ざる水（網点 {dens}%）", $"{folder}/RiverMouth_{seg}_Mesh.asset", mm);
                parts.Add(new RiverFlow.Part { renderer = r, speed = 0.12f });
            }
            flow.parts = parts.ToArray();
            // 流れていく落ち葉（森の縁から河口まで 12枚）
            var leafMat = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Air_ground_leaves_air.mat");
            var path = new List<Vector3>(); var pathS = new List<float>();
            for (double s = sEdge; s < E.MouthS; s += 1.0) { var (w, _) = E.At(s); var (cx, cz) = E.PointAt(s); path.Add(new Vector3((float)cx, SeasidePlan.UY(w) + 0.006f, (float)cz)); pathS.Add((float)(s - sEdge)); }
            var leaves = new List<Transform>(); var side = new List<float>(); var start = new List<float>(); var rng = new System.Random(20261210);
            if (leafMat != null)
            {
                var quad = new Mesh { name = "SeasideRiverLeaf" }; float q = 10 * Dot;
                quad.vertices = new[] { new Vector3(-q, 0, -q), new Vector3(-q, 0, q), new Vector3(q, 0, q), new Vector3(q, 0, -q) }; quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 0.25f), new Vector2(0.25f, 0.25f), new Vector2(0.25f, 0) };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 }; quad.normals = Enumerable.Repeat(Vector3.up, 4).ToArray(); AssetDatabase.CreateAsset(quad, $"{folder}/RiverLeaf_Mesh.asset");
                for (int i = 0; i < 12; i++)
                {
                    var lg = new GameObject($"落ち葉 {i + 1}"); lg.transform.SetParent(go.transform, false);
                    lg.AddComponent<MeshFilter>().sharedMesh = quad; var lr = lg.AddComponent<MeshRenderer>(); lr.sharedMaterial = leafMat; lr.shadowCastingMode = ShadowCastingMode.Off;
                    leaves.Add(lg.transform); side.Add((float)(rng.NextDouble() - 0.5) * 1.2f); start.Add((float)rng.NextDouble() * pathS[pathS.Count - 1]);
                }
            }
            flow.leaves = leaves.ToArray(); flow.path = path.ToArray(); flow.pathS = pathS.ToArray(); flow.leafSide = side.ToArray(); flow.leafStart = start.ToArray(); flow.leafSpeed = 0.28f;
            flow.Apply(); EditorUtility.SetDirty(flow);
            return $"川の水面：区間 {ns}（中の帯と岸の近くのゆるい帯）、滝の段の下の白い水 {E.Steps.Count}、橋脚の下流の泡 {pierFoam}、河口の混ざる水 3段、流れていく落ち葉 {leaves.Count}";
        }

        public static Material DitherMat(string name, string src, int density)
        {
            string dst = $"{SeaTownBuilder.TexDir}/{name}.png";
            if (!System.IO.File.Exists(dst))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(System.IO.File.ReadAllBytes(src)); var px = t.GetPixels32(); int w = t.width, h = t.height; Object.DestroyImmediate(t);
                int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; px[i].a = (byte)(bayer[(y % 4) * 4 + (x % 4)] < Mathf.RoundToInt(density * 16 / 100f) ? 255 : 0); }
                var o = new Texture2D(w, h, TextureFormat.RGBA32, false); o.SetPixels32(px); System.IO.File.WriteAllBytes(dst, o.EncodeToPNG()); Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(dst); if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            }
            return PixelAssetUtil.EnsureCutoutMaterial($"M_Sea_{name}", dst.Substring(PixelAssetUtil.TextureFolder.Length + 1), 0.6f, 0.5f);
        }
    }
}
