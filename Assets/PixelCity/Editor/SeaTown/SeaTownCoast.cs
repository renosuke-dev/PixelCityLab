using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形 塊D）：海と砂浜。
    /// - 海岸線（海抜 0m の線。ゆるく波打つ）に沿って：岸の近くの明るい海（透明の帯、沖へうすく）、寄せて返す波の白い帯 3本（SeaWaves）、堤防（石の壁と、海の側の低い手すりの壁）。
    /// - 砂浜は、波打ち際の濡れた砂 → 乾いた砂 → 草の生えた砂 → 堤防 → 遊歩道（3m、敷石）。地面の高さと絵は、SeaElevation と SeaTownBuilder.Weights。
    /// - 遊歩道に、街灯（光源と光の輪）とベンチ（今の作りの Prefab）。
    /// </summary>
    public static class SeaTownCoast
    {
        static SeaElevation E;
        static readonly Vector2 Dir = new Vector2(1, -1).normalized, Off = new Vector2(-1, -1).normalized; // 海岸に沿う向き、沖の向き

        /// <summary>海岸に沿った位置 u（マス）で、海岸線からの距離が dc の点（海岸線は x−z の向きに波打つので、沖の向きに動かすと dc がそのまま変わる）。</summary>
        public static Vector2 CoastPoint(SeaElevation e, float u, float dc)
        {
            var b = new Vector2((float)e.CoastLine / 2, (float)e.CoastLine / 2) + Dir * u;
            return b + Off * ((float)e.CoastDistance(b.x, b.y) - dc);
        }

        static bool InMap(Vector2 p) => p.x > SeaTownBuilder.GX0 + 1 && p.x < SeaTownBuilder.GX1 - 1 && p.y > SeaTownBuilder.GZ0 + 1 && p.y < SeaTownBuilder.GZ1 - 1;
        static bool OnRiver(Vector2 p, float extra) { var (s, d, _, _, _) = E.Nearest(p.x, p.y); return Math.Abs(d) < E.At(s).half + 2.0 + extra && s < E.MouthS + 10; }

        static Material Transparent(string name, string tex, float alpha)
        {
            var m = CornerBuilder.Lit(name, $"SeaTown/{tex}.png", new Color(1f, 1f, 1f, alpha), 0.75f);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent - 10;
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>海岸線に沿った帯（dc0〜dc1）を、y の高さで作る。UV：u＝岸に沿った距離、v＝沖への距離。</summary>
        static Mesh Band(string asset, float dc0, float dc1, float y, float step = 1f)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (float u = -260; u < 260; u += step)
            {
                var a0 = CoastPoint(E, u, dc0); var a1 = CoastPoint(E, u + step, dc0); var b1 = CoastPoint(E, u + step, dc1); var b0 = CoastPoint(E, u, dc1);
                if (!InMap(a0) && !InMap(b1)) continue;
                int i = v.Count;
                v.Add(new Vector3(a0.x, y, a0.y)); v.Add(new Vector3(a1.x, y, a1.y)); v.Add(new Vector3(b1.x, y, b1.y)); v.Add(new Vector3(b0.x, y, b0.y));
                uv.Add(new Vector2(u, dc0)); uv.Add(new Vector2(u + step, dc0)); uv.Add(new Vector2(u + step, dc1)); uv.Add(new Vector2(u, dc1));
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

        /// <summary>海岸の帯の外の縁（海岸線からの距離）。地形の格子は、この内を作らない。</summary>
        public const float BeachOut = 9.0f, BeachIn = -12f;
        /// <summary>川の溝の帯にかかる所（海岸の帯は作らない）。</summary>
        public static bool RiverStripAt(SeaElevation e, float x, float z, float extra) { var (s, d, _, _, _) = e.Nearest(x, z); return Math.Abs(d) < SeaTownBuilder.StripReach(s) + extra && s > 0.3 && s < e.MouthS + 7.7; }

        /// <summary>★砂浜（海岸線に沿った帯のメッシュ）：濡れた砂・乾いた砂・草の生えた砂・堤防の下・遊歩道の敷石・芝。種類の境が、海岸線に沿った線になる（1マスの格子では、斜めの階段の形に見えた）。</summary>
        static string BuildBeach(Transform parent, string folder)
        {
            float[] rows = { BeachIn, -6f, -3f, -1.2f, 0f, 0.8f, 1.6f, 2.6f, 3.8f, 5.0f, 5.8f, 6.6f, (float)SeaElevation.WallDc, 7.3f, 7.8f, (float)SeaElevation.PromDc - 0.15f, BeachOut };
            var mb = new Dictionary<Material, (List<Vector3> v, List<Vector2> uv, List<int> t)>();
            Material Cl(SeaTownBuilder.Cls c, int d = 0) => SeaTownBuilder.Mat(c, d);
            void Q(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if (!mb.TryGetValue(m, out var l)) { l = (new List<Vector3>(), new List<Vector2>(), new List<int>()); mb[m] = l; }
                var sc = PixelAssetUtil.UvScaleFor(m); int i = l.v.Count;
                foreach (var p in new[] { a, b, c, d }) { l.v.Add(p); l.uv.Add(Vector2.Scale(new Vector2(p.x, p.z), sc)); }
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), Vector3.up) >= 0) l.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else l.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            int quads = 0;
            for (float u = -260; u < 260; u += 0.5f)
                for (int k = 0; k + 1 < rows.Length; k++)
                {
                    var a0 = CoastPoint(E, u, rows[k]); var a1 = CoastPoint(E, u + 0.5f, rows[k]); var b1 = CoastPoint(E, u + 0.5f, rows[k + 1]); var b0 = CoastPoint(E, u, rows[k + 1]);
                    var cen = (a0 + b1) * 0.5f; if (!InMap(cen)) continue;
                    if (RiverStripAt(E, cen.x, cen.y, 0.3f)) continue;
                    Vector3 P(Vector2 q) { float y = SeaTownBuilder.Hg(q.x, q.y); return new Vector3(q.x, y, q.y); }
                    var p0 = P(a0); var p1 = P(a1); var p2 = P(b1); var p3 = P(b0);
                    float mid = (rows[k] + rows[k + 1]) * 0.5f;
                    var cls = mid < 1.6f ? SeaTownBuilder.Cls.WetSand : mid < SeaElevation.WallDc ? SeaTownBuilder.Cls.Sand : mid < SeaElevation.PromDc - 0.15f ? SeaTownBuilder.Cls.Paving : SeaTownBuilder.Cls.Lawn;
                    Q(Cl(cls), p0, p1, p2, p3); quads++;
                    // 境目を、網点で混ぜる：濡れた砂 → 乾いた砂、乾いた砂 → 草（草の生えた砂）
                    var up = Vector3.up * 0.003f;
                    if (rows[k] >= 0.8f && rows[k + 1] <= 2.6f) Q(Cl(SeaTownBuilder.Cls.Sand, rows[k] < 1.6f ? 25 : 0) , p0 + up, p1 + up, p2 + up, p3 + up);
                    if (rows[k] >= 1.6f && rows[k + 1] <= 2.6f) Q(Cl(SeaTownBuilder.Cls.WetSand, 25), p0 + up, p1 + up, p2 + up, p3 + up);
                    if (rows[k] >= 3.8f && rows[k + 1] <= 6.6f) { float n = SeaTownBuilder.Noise(cen.x * 0.35f, cen.y * 0.35f); int dens = rows[k] < 4.9f ? (n > 0.55f ? 25 : 12) : rows[k] < 5.7f ? (n > 0.45f ? 37 : 25) : (n > 0.4f ? 50 : 37); Q(Cl(SeaTownBuilder.Cls.Meadow, dens), p0 + up, p1 + up, p2 + up, p3 + up); }
                }
            var go = new GameObject("砂浜（海岸線に沿った帯）"); go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "Beach_Mesh", indexFormat = IndexFormat.UInt32 }; var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var mats = mb.Keys.ToArray();
            mesh.subMeshCount = mats.Length; var subs = new List<List<int>>();
            foreach (var m in mats) { var l = mb[m]; int bo = vs.Count; vs.AddRange(l.v); uvs.AddRange(l.uv); subs.Add(l.t.Select(i => i + bo).ToList()); }
            mesh.SetVertices(vs); mesh.SetUVs(0, uvs); for (int i = 0; i < mats.Length; i++) mesh.SetTriangles(subs[i], i); mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, $"{folder}/Beach_Mesh.asset");
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return $"砂浜の帯 {quads}";
        }

        public static string Build(Transform parent, string folder, UnityEngine.SceneManagement.Scene scene, SeaElevation e)
        {
            E = e; var log = new List<string>();
            var go = new GameObject("海と砂浜（塊D）"); go.transform.SetParent(parent, false);
            log.Add(BuildBeach(go.transform, folder));
            float y0 = (float)SeaElevation.UnityY(0);
            // ---- 岸の近くの明るい海（沖へうすく。3段） ----
            int k = 0;
            foreach (var (a, b, alpha) in new[] { (-1.5f, 5f, 0.78f), (5f, 7.5f, 0.5f), (7.5f, 10f, 0.25f) })
            {
                k++; var m = Transparent($"M_Sea_SeaShore{k}", "sea_sea_shore", alpha);
                Put(go.transform, $"岸の近くの海 {k}（{alpha:P0}）", Band($"{folder}/SeaShore_{k}_Mesh.asset", -a, -b, y0 + 0.002f), m);
            }
            // ---- 寄せて返す波の白い帯（3本） ----
            var waves = go.AddComponent<SeaWaves>(); var wm = Transparent("M_Sea_Wave", "sea_wave", 0.9f); wm.renderQueue = (int)RenderQueue.Transparent - 5; EditorUtility.SetDirty(wm);
            var bands = new List<SeaWaves.Band>();
            foreach (var (dc, ph, reach) in new[] { (-1.2f, 0f, 1.6f), (-2.6f, 0.33f, 2.2f), (-4.0f, 0.66f, 2.8f) })
            {
                var holder = new GameObject($"波の帯（沖 {-dc}）"); holder.transform.SetParent(go.transform, false);
                var r = Put(holder.transform, "帯", Band($"{folder}/SeaWave_{bands.Count + 1}_Mesh.asset", dc, dc - 0.45f, y0 + 0.004f, 1f), wm);
                bands.Add(new SeaWaves.Band { renderer = r, phase = ph, reach = reach });
            }
            waves.bands = bands.ToArray(); waves.offshore = new Vector3(Off.x, 0, Off.y); waves.period = 6f; waves.Apply(); EditorUtility.SetDirty(waves);
            log.Add("岸の近くの海 3段、波の白い帯 3本");
            // ---- 堤防（砂浜のいちばん上から遊歩道まで。石の壁と、海の側の低い手すりの壁）。川を渡る所は作らない ----
            var stone = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_C3_Stone.mat");
            var g = new SchoolC3.MB(); int segs = 0;
            float wb = (float)SeaElevation.UnityY(E.BeachTop - 0.25), wt = (float)SeaElevation.UnityY(E.PromHeight), pt = wt + 0.14f;
            for (float u = -260; u < 260; u += 0.5f)
            {
                var a = CoastPoint(E, u, (float)SeaElevation.WallDc); var b = CoastPoint(E, u + 0.5f, (float)SeaElevation.WallDc);
                if (!InMap(a) || !InMap(b) || OnRiver((a + b) * 0.5f, 0.5f)) continue;
                var ai = CoastPoint(E, u, (float)SeaElevation.WallDc + 0.1f); var bi2 = CoastPoint(E, u + 0.5f, (float)SeaElevation.WallDc + 0.1f);
                int s = g.S(stone); var nOut = new Vector3(Off.x, 0, Off.y);
                // 海の側の面（砂浜から、手すりの壁の上まで）、上の面、遊歩道の側の面
                g.b.AddQuadFacing(s, new Vector3(a.x, wb, a.y), new Vector3(b.x, wb, b.y), new Vector3(b.x, pt, b.y), new Vector3(a.x, pt, a.y), new Vector2(u, wb), new Vector2(u + 0.5f, wb), new Vector2(u + 0.5f, pt), new Vector2(u, pt), nOut);
                g.b.AddQuadFacing(s, new Vector3(a.x, pt, a.y), new Vector3(b.x, pt, b.y), new Vector3(bi2.x, pt, bi2.y), new Vector3(ai.x, pt, ai.y), new Vector2(u, 0), new Vector2(u + 0.5f, 0), new Vector2(u + 0.5f, 0.1f), new Vector2(u, 0.1f), Vector3.up);
                g.b.AddQuadFacing(s, new Vector3(ai.x, wt - 0.02f, ai.y), new Vector3(bi2.x, wt - 0.02f, bi2.y), new Vector3(bi2.x, pt, bi2.y), new Vector3(ai.x, pt, ai.y), new Vector2(u, wt), new Vector2(u + 0.5f, wt), new Vector2(u + 0.5f, pt), new Vector2(u, pt), -nOut);
                segs++;
            }
            var (wmsh, wmats) = g.Save($"{folder}/SeaWall_Mesh.asset");
            var wgo = new GameObject("堤防"); wgo.transform.SetParent(go.transform, false); wgo.AddComponent<MeshFilter>().sharedMesh = wmsh; wgo.AddComponent<MeshRenderer>().sharedMaterials = wmats;
            log.Add($"堤防 {segs * 0.5f * 4:F0}m");
            // ---- 遊歩道の街灯とベンチ（街の近く。8 マスおき、交互） ----
            var props = new GameObject("遊歩道の街灯とベンチ"); props.transform.SetParent(go.transform, false);
            int n = 0, lamps = 0; var lampGos = new List<GameObject>();
            for (float u = -60; u < 60; u += 4f)
            {
                var p = CoastPoint(E, u, (float)SeaElevation.WallDc + 0.45f); if (!InMap(p) || OnRiver(p, 1.5f)) continue;
                if ((p - new Vector2(18.5f, 18f)).magnitude > 75) continue;
                bool lamp = n % 2 == 0; string pf = lamp ? "StreetLamp01_C3" : "Bench01_C3";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab"); n++; if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, props.transform);
                float yaw = Mathf.Atan2(Off.x, Off.y) * Mathf.Rad2Deg; // 海を向く
                inst.transform.SetPositionAndRotation(new Vector3(p.x, wt + 0.012f, p.y), Quaternion.Euler(0, yaw + (lamp ? 180f : 0f), 0)); inst.name = lamp ? "海沿いの街灯" : "海沿いのベンチ";
                if (lamp) { lampGos.Add(inst); lamps++; }
            }
            log.Add($"遊歩道の街灯 {lamps}、ベンチ {n - lamps}");
            log.Add(AddLampLights(scene, lampGos));
            return string.Join("、", log);
        }

        public static string AddLampLightsPublic(UnityEngine.SceneManagement.Scene scene, List<GameObject> lamps) => AddLampLights(scene, lamps);
        /// <summary>街灯の Prefab の、灯具の所に、光源と光の輪（街灯の光 LampLights と同じ作り）。</summary>
        static string AddLampLights(UnityEngine.SceneManagement.Scene scene, List<GameObject> lamps)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "街灯の光"); if (root == null) return "街灯の光がない";
            var comp = root.GetComponent<LampLights>(); if (comp == null || comp.lights == null || comp.lights.Length == 0 || comp.halos == null || comp.halos.Length == 0) return "LampLights がない";
            var lampMat = comp.lampMaterial; var refLight = comp.lights[0]; var refHalo = comp.halos[0];
            var lights = comp.lights.ToList(); var halos = comp.halos.ToList(); int n = 0;
            foreach (var lg in lamps)
                foreach (var r in lg.GetComponentsInChildren<MeshRenderer>())
                {
                    int i = Array.IndexOf(r.sharedMaterials, lampMat); if (i < 0) continue;
                    var mf = r.GetComponent<MeshFilter>(); var c = r.transform.TransformPoint(mf.sharedMesh.GetSubMesh(i).bounds.center);
                    var go = new GameObject("光源（海沿いの街灯）"); go.transform.SetParent(root.transform, false); go.transform.position = c - Vector3.up * 0.03f;
                    var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = refLight.range; l.intensity = refLight.intensity; l.color = refLight.color; l.shadows = LightShadows.None; lights.Add(l);
                    var hg = new GameObject("光の輪（海沿いの街灯）"); hg.transform.SetParent(root.transform, false); hg.transform.position = c; hg.transform.localScale = refHalo.transform.localScale;
                    hg.AddComponent<MeshFilter>().sharedMesh = refHalo.GetComponent<MeshFilter>().sharedMesh;
                    var hr = hg.AddComponent<MeshRenderer>(); hr.sharedMaterial = refHalo.sharedMaterial; hr.shadowCastingMode = ShadowCastingMode.Off; hr.receiveShadows = false; halos.Add(hr); n++;
                }
            comp.lights = lights.ToArray(); comp.halos = halos.ToArray(); EditorUtility.SetDirty(comp);
            return $"海沿いの街灯の光源と光の輪 {n}";
        }
    }
}
