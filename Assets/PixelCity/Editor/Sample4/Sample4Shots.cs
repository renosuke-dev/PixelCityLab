using System.Collections.Generic;
using System.Linq;
using System.Text;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-11 作り込みの見本（4枚比べ）：試験用のシーンの、決まった位置からの撮影と、市松模様の確かめの数字。
    /// - 撮影は編集中に、シーンのカメラ（CameraRig）を Sample4Switcher の位置へ動かして描く（1280×720、ボケなし）。時刻は LightPresets（夕方 16:30・昼 12:00・夜 21:00）。
    /// - シーンは保存しない（切り替えは、撮ったあと開き直して捨てる）。
    /// </summary>
    public static class Sample4Shots
    {
        public static Sample4Switcher Open()
        {
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(Sample4Scene.ScenePath, OpenSceneMode.Single);
            return Object.FindFirstObjectByType<Sample4Switcher>();
        }

        /// <summary>1枚撮る。time：LightPresets の 夕方・昼・夜。gray：灰色の確かめ（時刻は使わない）。</summary>
        public static Color32[] Shot(Sample4Switcher sw, string path, int item, int version, int view, string time = LightPresets.Evening, bool gray = false, bool checker = false, bool row = false)
        {
            sw.item = item; sw.version = version; sw.view = view; sw.gray = gray; sw.checker = checker; sw.atRow = row;
            sw.Apply(true);
            LightPresets.Saved saved = null;
            try
            {
                if (!gray) { saved = LightPresets.Save(); if (time != LightPresets.Evening) LightPresets.Apply(time, saved); }
                using (SceneShot.OverrideProfile(p => { if (p.TryGet<DepthOfField>(out var d)) d.active = false; }))
                    return SceneShot.Shot(path, SceneShot.MainCamera());
            }
            finally
            {
                if (saved != null) LightPresets.Restore(saved);
                sw.gray = false; sw.checker = false; sw.Apply(false);
            }
        }

        /// <summary>
        /// 夜（窓の明かり）の1枚。この版を、一時的に「建物」の下へ移して「設備の光」（店の窓の光の板と光源）を作り直し、
        /// 窓・扉・店の窓の材質を、ガラス（暗い画素）が暖かく光る複製に替えて撮る（標準の街の窓の明かりと同じ決め方。全部の窓を点ける）。
        /// シーンは保存しない。撮ったあと、呼ぶ側でシーンを開き直す。
        /// </summary>
        public static Color32[] NightShot(Sample4Switcher sw, string path, int item, int version, int view)
        {
            var go = sw.items[item].versions[version];
            sw.item = item; sw.version = version; sw.view = view; sw.gray = false; sw.checker = false; sw.Apply(true);
            var scene = go.scene;
            var buildings = scene.GetRootGameObjects().First(g => g.name == "建物");
            go.transform.SetParent(buildings.transform, true);
            PropGlowsC3.Build(scene, true);
            var made = new List<Object>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null || !(m.name.Contains("Window") || m.name.Contains("Door"))) continue;
                    var tex = m.GetTexture("_BaseMap") as Texture2D; if (tex == null) continue;
                    var px = LookTestP4Builder.ReadPixels(tex);
                    var glow = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
                    var gp = new Color32[px.Length];
                    for (int k = 0; k < px.Length; k++) gp[k] = SceneShot.Luma(px[k]) < 0.45f * 255f ? new Color32(255, 196, 128, 255) : new Color32(0, 0, 0, 255);
                    glow.SetPixels32(gp); glow.Apply();
                    var lit = new Material(m) { hideFlags = HideFlags.DontSave, name = m.name + "（夜）" };
                    lit.SetTexture("_EmissionMap", glow); lit.SetColor("_EmissionColor", new Color(1.8f, 1.15f, 0.5f));
                    lit.EnableKeyword("_EMISSION"); lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mats[i] = lit; changed = true; made.Add(glow); made.Add(lit);
                }
                if (changed) r.sharedMaterials = mats;
            }
            try { return Shot(sw, path, item, version, view, LightPresets.Night); }
            finally { foreach (var o in made) Object.DestroyImmediate(o); }
        }

        // ---- 市松模様の確かめの数字 ----

        /// <summary>
        /// 材質ごとの、1m あたりのドット数（絵の画素 × 繰り返し ÷ 面の広さ。三角形ごとに求め、面積で重みを付けた中央値・最小・最大）。
        /// 縦横の比（引き伸ばし）も、三角形ごとの UV の向きから求める。縁の線（絵のない線）は数えない。
        /// </summary>
        public static string Density(GameObject root, float expected)
        {
            var rows = new Dictionary<string, List<(float d, float a, float aniso)>>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool edge = false; for (var p = r.transform; p != null; p = p.parent) if (p.name == "縁の線") edge = true;
                if (edge) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh; var v = mesh.vertices; var uv = mesh.uv; if (uv == null || uv.Length != v.Length) continue;
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    var m = mats[s]; if (m == null || !m.HasProperty("_BaseMap")) continue;
                    var tex = m.GetTexture("_BaseMap") as Texture2D; if (tex == null) continue;
                    var st = m.GetTextureScale("_BaseMap");
                    string key = $"{m.name}（{tex.name} {tex.width}×{tex.height}）";
                    if (!rows.TryGetValue(key, out var list)) rows[key] = list = new List<(float, float, float)>();
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = r.transform.TransformPoint(v[t[i]]), b = r.transform.TransformPoint(v[t[i + 1]]), c = r.transform.TransformPoint(v[t[i + 2]]);
                        float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f * 16f; // ㎡（1マス＝4m）
                        if (area < 1e-6f) continue;
                        Vector2 ua = Tex(uv[t[i]], st, tex), ub = Tex(uv[t[i + 1]], st, tex), uc = Tex(uv[t[i + 2]], st, tex);
                        float tarea = Mathf.Abs((ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y)) * 0.5f;
                        if (tarea < 1e-6f) { list.Add((0f, area, 1f)); continue; }
                        // 引き伸ばし：辺ごとの「ドット/m」の比（最大÷最小）
                        float e1 = (ub - ua).magnitude / ((b - a).magnitude * 4f), e2 = (uc - ua).magnitude / ((c - a).magnitude * 4f), e3 = (uc - ub).magnitude / ((c - b).magnitude * 4f);
                        float aniso = Mathf.Max(e1, Mathf.Max(e2, e3)) / Mathf.Max(1e-4f, Mathf.Min(e1, Mathf.Min(e2, e3)));
                        list.Add((Mathf.Sqrt(tarea / area), area, aniso));
                    }
                }
            }
            var sb = new StringBuilder();
            sb.AppendLine($"| 材質（絵） | 面の広さ（㎡） | 1mあたりのドット（中央値） | 最小〜最大 | 標準（{expected:F0}）から±10%を外れる面の割合 | 縦横の比の最大 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
            foreach (var kv in rows.OrderByDescending(k => k.Value.Sum(x => x.a)))
            {
                var l = kv.Value.OrderBy(x => x.d).ToList(); float total = l.Sum(x => x.a); if (total <= 0f) continue;
                float acc = 0f, med = 0f; foreach (var x in l) { acc += x.a; if (acc >= total * 0.5f) { med = x.d; break; } }
                float off = l.Where(x => Mathf.Abs(x.d - expected) > expected * 0.1f).Sum(x => x.a) / total;
                sb.AppendLine($"| {kv.Key} | {total:F2} | {med:F1} | {l.First().d:F1}〜{l.Last().d:F1} | {off * 100f:F0}% | {l.Max(x => x.aniso):F2} |");
            }
            return sb.ToString();
        }

        static Vector2 Tex(Vector2 uv, Vector2 st, Texture2D t) => new Vector2(uv.x * st.x * t.width, uv.y * st.y * t.height);
    }
}
