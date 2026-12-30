using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段2 その1 割り付け）：岬のシーンの写しに、これから作る物（建物・港の物・明かり・段3 の予約）の場所を、1色の箱で置く。作り込まない。
    /// - 箱の表は、TablePath の1か所（案＝共・ア・イ・ウ）。直したら、メニュー「シーンを作る」で作り直す。
    /// - 案ア：台とカメラは、今のまま。桟橋は、右へ、入る長さ。案イ：台を右と手前へ広げ（足す分の海は、平らな板）、カメラを引く。案ウ：台とカメラは今のまま。桟橋を、右の奥へ向ける。
    /// - 案は、メニューで替える（再生中も）。岬のシーン（Cape_Phase4）・割り付けの数字・歩ける所の表は、変えない（箱は、すり抜ける）。
    /// - 調整の画面は置かない（岬のシーンだけの物なので）。本人が保存した値のうち、太陽・風・うねりは、このシーンに書き込む。灯台の光の強さは、材質の値（0.60）のまま。
    /// </summary>
    public static class CapeLayout
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/Cape_T9_Layout.unity", TablePath = CapeBuilder.Folder + "/Cape_Layout.txt", RootName = "割り付けの箱"; const string Menu = "PixelCity/灯台の岬（Phase 4 段2）/割り付け "; const float D = P.D, S = P.S;
        /// <summary>案イ：広げた台の形、カメラの見る点（横・高さ・奥。P）と、距離（マス）。</summary>
        public static readonly Vector2[] Wide = { new Vector2(8.1f, -9.3f), new Vector2(14.2f, -9.3f), new Vector2(19.2f, -5.2f), new Vector2(19.2f, 7.7f), new Vector2(12.9f, 7.7f), new Vector2(12.9f, -5.4f) };
        public static readonly Vector3 LookI = new Vector3(2.75f, 2.30f, -0.72f); public const float DistI = 16.2f;

        public sealed class Row { public string opt, grp, name; public float r, f, y, w, d, h, a, eave; public int roof; public bool tag; }
        public static List<Row> Read() { float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); return File.ReadAllLines(TablePath).Where(l => l.Length > 0 && l[0] != '#').Skip(1).Select(l => l.Split('\t')).Select(c => new Row { opt = c[0], grp = c[1], name = c[2], r = F(c[3]), f = F(c[4]), y = F(c[5]), w = F(c[6]), d = F(c[7]), h = F(c[8]), a = F(c[9]), roof = int.Parse(c[10]), eave = F(c[11]), tag = c[12].Trim() == "1" }).ToList(); }

        [MenuItem(Menu + "シーンを作る（箱の表から）")] static void M0() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log("[PixelCity] " + Build()); }
        [MenuItem(Menu + "案ア（台とカメラは今のまま。桟橋は右へ短く）")] static void MA() => Debug.Log("[PixelCity] " + Use("ア"));
        [MenuItem(Menu + "案イ（台を広げ、カメラを引く）")] static void MI() => Debug.Log("[PixelCity] " + Use("イ"));
        [MenuItem(Menu + "案ウ（台とカメラは今のまま。桟橋は右の奥へ）")] static void MU() => Debug.Log("[PixelCity] " + Use("ウ"));

        static Vector3 _pos; static Quaternion _rot;
        /// <summary>案を替える：箱と、固定アングルのカメラ。</summary>
        public static string Use(string opt)
        {
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == RootName); if (root == null) return "割り付けのシーン（Cape_T9_Layout）を開いてから使う"; foreach (Transform t in root.transform) t.gameObject.SetActive(t.name == "共" || t.name == opt);
            var w = UnityEngine.Object.FindFirstObjectByType<CapeWalker>(); bool third = w.ThirdPerson; if (third) w.SetThirdPerson(false); bool wide = opt == "イ"; var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0f); var look = wide ? LookI : P.Look; float dist = wide ? DistI : Dist(); w.cam.transform.SetPositionAndRotation(P.W(look.x, look.z) + Vector3.up * (look.y * S) - rot * Vector3.forward * dist, rot);
            var d = CapeLight.Find(); if (d != null) { float more = wide ? DistI - Dist() : 0f; d.hazeFixed = new Vector4(13.6f + more, 14.7f + more, 15.8f + more, 0.25f); } if (third) w.SetThirdPerson(true); return "案" + opt;
        }
        /// <summary>今の固定アングルの、カメラの距離（岬のシーンの視点の値）。</summary>
        public static float Dist() { var rot = Quaternion.Euler(P.Pitch, P.Yaw, 0f); float px = 360f / Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad), lo = 3f, hi = 60f; var a = P.W(P.PersonRef, P.Mid); float Y(Vector3 p, float d) { var q = Quaternion.Inverse(rot) * (p - (CapeBuilder.Focus - rot * Vector3.forward * d)); return q.y / q.z * px; } for (int i = 0; i < 50; i++) { float m = (lo + hi) * 0.5f; if (Y(a + Vector3.up * S, m) - Y(a, m) > P.RefPx) lo = m; else hi = m; } return lo; }

        // ================= 組み立て =================
        static Material Mat(string key, Color c, float glow) { string p = $"{CapeBuilder.MatFolder}/M_Cape_T9_{key}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); } m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0f); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", c * glow); EditorUtility.SetDirty(m); return m; }
        static Mesh Save(string name, List<Vector3[]> quads) { var v = new List<Vector3>(); var t = new List<int>(); foreach (var q in quads) { int i = v.Count; v.AddRange(q); for (int k = 1; k + 1 < q.Length; k++) t.AddRange(new[] { i, i + k, i + k + 1 }); } string p = $"{CapeBuilder.Folder}/{name}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(p); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = name + "_Mesh"; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(m, p); else EditorUtility.SetDirty(m); return m; }
        /// <summary>8つの角（下の4つ・上の4つ。上から見て時計回り）→ 6つの面。</summary>
        static IEnumerable<Vector3[]> Hexa(Vector3[] b, Vector3[] u) { yield return new[] { u[0], u[1], u[2], u[3] }; yield return new[] { b[3], b[2], b[1], b[0] }; for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; yield return new[] { b[i], b[j], u[j], u[i] }; } }

        public static string Build() { string s; using (new CapeSaveGuard()) s = Scene(); return s + "\n" + CapeSaveGuard.Last; }
        static string Scene()
        {
            if (Application.isPlaying) return "再生中は使えない"; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); TownLabBuilder.CopySceneKeepGuid(CapeBuilder.ScenePath, ScenePath); var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // 保存した値（太陽・風・うねり）を、このシーンに書く。調整の画面は、外す
            var val = File.ReadAllLines(CapeTuning.FilePath).Where(l => l.Length > 0 && l[0] != '#').Select(l => l.Split('\t')).ToDictionary(c => c[0], c => float.Parse(c[1], CultureInfo.InvariantCulture)); var tune = UnityEngine.Object.FindFirstObjectByType<CapeTuning>(); tune.dusk.sunIntensity = val["sun"]; tune.wind.strength = val["wind"]; tune.wind.speed = val["windSpeed"]; tune.water.height *= val["swell"] / 6.8f; foreach (var o in new UnityEngine.Object[] { tune.dusk, tune.wind, tune.water }) EditorUtility.SetDirty(o); foreach (var t in scene.GetRootGameObjects().Where(o => o.name == CapeTune.RootName)) UnityEngine.Object.DestroyImmediate(t);
            var mats = new Dictionary<string, Material> { { "建物", Mat("House", new Color(0.82f, 0.40f, 0.30f), 0.22f) }, { "港", Mat("Harbor", new Color(0.86f, 0.68f, 0.26f), 0.22f) }, { "明かり", Mat("Light", new Color(1f, 0.92f, 0.45f), 1.3f) }, { "予約", Mat("Later", new Color(0.62f, 0.78f, 0.88f), 0.28f) }, { "海", Mat("Sea", new Color(0.05f, 0.22f, 0.27f), 0.25f) } };
            var prism = Save("T9_屋根", new List<Vector3[]> { new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 1, 0), new Vector3(.5f, 1, 0), new Vector3(.5f, 0, -.5f) }, new[] { new Vector3(.5f, 0, .5f), new Vector3(.5f, 1, 0), new Vector3(-.5f, 1, 0), new Vector3(-.5f, 0, .5f) }, new[] { new Vector3(-.5f, 0, .5f), new Vector3(-.5f, 1, 0), new Vector3(-.5f, 0, -.5f) }, new[] { new Vector3(.5f, 0, -.5f), new Vector3(.5f, 1, 0), new Vector3(.5f, 0, .5f) }, new[] { new Vector3(-.5f, 0, .5f), new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(.5f, 0, .5f) } });
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var box = cube.GetComponent<MeshFilter>().sharedMesh; UnityEngine.Object.DestroyImmediate(cube); var root = new GameObject(RootName).transform; var tops = new Dictionary<string, Transform>(); Transform Top(string n) { if (!tops.TryGetValue(n, out var t)) { tops[n] = t = new GameObject(n).transform; t.SetParent(root, false); } return t; }
            void Put(string opt, string name, Mesh m, string grp, Vector3 at, float ang, Vector3 size) { var g = new GameObject(name); g.transform.SetParent(Top(opt), false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, P.Yaw - ang, 0f)); g.transform.localScale = size; g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mats[grp]; }
            int n = 0; foreach (var e in Read())
            {
                n++; float body = e.roof == 0 ? e.h : e.eave; Put(e.opt, e.grp + "・" + e.name, box, e.grp, P.W(e.r, e.f, e.y) + Vector3.up * (body * S * 0.5f), e.a, new Vector3(e.w, body, e.d) * S); if (e.roof > 0) { bool along = e.roof == 1; float o = 0.16f; Put(e.opt, e.grp + "・" + e.name + "（屋根）", prism, e.grp, P.W(e.r, e.f, e.y) + Vector3.up * (body * S), along ? e.a : e.a + 90f, new Vector3((along ? e.w : e.d) + o, e.h - e.eave, (along ? e.d : e.w) + o * 2f) * S); }
                if (e.name != "桟橋") continue; int m = Mathf.Max(2, Mathf.RoundToInt(e.w / 1.15f)); float a = e.a * Mathf.Deg2Rad; for (int i = 0; i <= m; i++) foreach (float s in new[] { -1f, 1f }) { float x = (i / (float)m - 0.5f) * (e.w - 0.2f), z = s * (e.d * 0.5f - 0.02f); var q = new Vector2(e.r + Mathf.Cos(a) * x - Mathf.Sin(a) * z, e.f + Mathf.Sin(a) * x + Mathf.Cos(a) * z); if (P.Inside(P.QuayP, q)) continue; const float y0 = -12f, y1 = 57f; Put(e.opt, "港・杭", box, "港", P.W(q, (y0 + y1) * 0.5f), e.a, new Vector3(0.2f, (y1 - y0) / P.Person, 0.2f) * S); }
            }
            // 階段の両側の、石の低い壁：段の坂から 0.3P 上まで
            var wall = new List<Vector3[]>(); foreach (var (at, y0, k) in new (Func<float, float, Vector2>, float, float)[] { (P.Low, P.Quay, (P.Mid - P.Quay) / P.Riser), (P.High, P.Mid, (P.Up - P.Mid) / P.Riser) }) { float x1 = (k - 1) * P.Tread + 4f; foreach (var (z0, z1) in new[] { (-8f, 0.5f), (P.StairW - 0.5f, P.StairW + 8f) }) { float Y(float x) => y0 + P.Riser * (x / P.Tread + 0.5f); Vector3 V(float x, float z, float up) => P.W(at(x, z), Y(x) + up); var q = new[] { (0f, z0), (0f, z1), (x1, z1), (x1, z0) }; if (at(10, 0).x < at(0, 0).x) Array.Reverse(q); wall.AddRange(Hexa(q.Select(p => V(p.Item1, p.Item2, -4f)).ToArray(), q.Select(p => V(p.Item1, p.Item2, 16f)).ToArray())); } }
            Put("共", "港・階段の石の低い壁", Save("T9_階段の壁", wall), "港", Vector3.zero, P.Yaw, Vector3.one);
            // 案イの、足す海（平らな板と、台の横の面）
            var sea = P.Tris(Wide).Select(t => new[] { P.W(Wide[t.a]), P.W(Wide[t.c]), P.W(Wide[t.b]) }).ToList(); for (int i = 0; i < 3; i++) { Vector2 a = Wide[i], c = Wide[i + 1]; sea.Add(new[] { P.W(a, P.Bottom), P.W(a), P.W(c), P.W(c, P.Bottom) }); } Put("イ", "海・広げる分の海（板）", Save("T9_広げる海", sea), "海", Vector3.zero, P.Yaw, Vector3.one);
            Use("ア"); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return $"割り付けのシーン：{ScenePath}。箱 {n}行。カメラの距離 今 {Dist():F3}・案イ {DistI}";
        }
    }
}
