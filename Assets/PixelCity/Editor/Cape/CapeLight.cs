using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4a 光）：日没直後の光の物を、岬のシーンに置く。光の値は、部品 CapeDusk（シーンの中）が持つ。
    /// - 置く物（再生して、日没直後の光のときだけ見える）：灯台の光の帯（細長い面）、灯室のまわりの光の輪、窓の外の壁と地面に、もれる光、遠くのもやの面。
    /// - 切り替え：メニュー「光を見比べる」。再生中は、すぐに替わる（再生を止めると、保存の値へもどる）。
    /// - 作り直すと、値は、CapeDusk.cs に書いた初めの値になる。
    /// </summary>
    public static class CapeLight
    {
        const float D = P.D, S = P.S; public const string Name = "日没直後の光"; const string Menu = "PixelCity/灯台の岬（Phase 4 段1）/光を見比べる/";
        /// <summary>灯室のまん中の高さ（灯台の足もとから。ドット）、光の帯の長さと、先の幅の半分（マス）。</summary>
        const float Lamp = 153f, Long = 13f, Wide = 0.85f;

        public static CapeDusk Find() => UnityEngine.Object.FindFirstObjectByType<CapeDusk>(FindObjectsInactive.Include);
        [MenuItem(Menu + "日没直後の光")] static void A() => Debug.Log("[PixelCity] " + Use(true));
        [MenuItem(Menu + "今までの光（16:30）")] static void B() => Debug.Log("[PixelCity] " + Use(false));
        /// <summary>光を選ぶ。dusk＝日没直後、false＝前の光（16:30。試し1 の値）。</summary>
        public static string Use(bool dusk)
        {
            var d = Find(); if (d == null) return "日没直後の光が、このシーンにない（メニュー 2 で作る）"; if (dusk) { Phase4Look.Remove(); d.Set(true); return "日没直後の光"; } d.Set(false); return Application.isPlaying ? "今までの光（16:30）：" + Phase4Look.Apply() : "今までの光（16:30）にした。再生すると、この光になる（保存はしていない）";
        }
        /// <summary>再生が始まったとき：シーンに保存してある方の光を入れる。</summary>
        public static string Begin() { var d = Find(); if (d != null && d.on) return "日没直後の光"; return Phase4Look.On ? "" : Phase4Look.Apply(); }

        // ================= 材質 =================
        internal static Material Mat(string name, string key, int src, int dst, int ztest, int queue, float shape, Color light, float power)
        {
            string p = $"{PixelAssetUtil.MaterialFolder}/Cape1/M_Cape_Dusk{name}.mat"; var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PixelCity/Shaders/CapeDusk.shader") ?? throw new InvalidOperationException("シェーダーがない：CapeDusk"); var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; CapeSea.Defaults(m); m.shaderKeywords = new[] { key }; m.SetTexture("_Noise", CapeSea.Mat("M_Cape_SeaTop").GetTexture("_Noise")); m.SetFloat("_Src", src); m.SetFloat("_Dst", dst); m.SetFloat("_ZT", ztest); m.SetFloat("_ZW", 0f); m.SetFloat("_Shape", shape); m.SetColor("_Light", light); m.SetFloat("_Power", power); m.renderQueue = queue; EditorUtility.SetDirty(m); return m;
        }
        internal sealed class Quads
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector4> uv = new List<Vector4>(); readonly List<int> t = new List<int>();
            public void Add(Vector3[] p, Vector3 nn, Vector4[] u) { int i = v.Count; v.AddRange(p); for (int k = 0; k < p.Length; k++) n.Add(nn); uv.AddRange(u); for (int k = 0; k + 3 < p.Length; k += 2) t.AddRange(new[] { i + k, i + k + 1, i + k + 3, i + k, i + k + 3, i + k + 2 }); }
            public Mesh Save(string name, Bounds? b = null) { string path = $"{CapeBuilder.Folder}/{name}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = name + "_Mesh"; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); if (b.HasValue) m.bounds = b.Value; if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m; }
        }

        // ================= 組み立て =================
        /// <summary>明かりの付いた窓（まん中、外の向き、大きさ）：窓の材質の面を、向きと近さでまとめる。</summary>
        internal static List<(Vector3 c, Vector3 n, float w, float h)> Windows(MeshRenderer r)
        {
            var o = new List<(Vector3, Vector3, float, float)>(); var m = r.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var g = new List<(Vector3 n, List<Vector3> p)>(); for (int k = 0; k < r.sharedMaterials.Length; k++) { if (r.sharedMaterials[k].name != "M_DS2_Lit_Window") continue; var t = m.GetTriangles(k); for (int i = 0; i < t.Length; i += 3) { Vector3 a = r.transform.TransformPoint(v[t[i]]), b = r.transform.TransformPoint(v[t[i + 1]]), c = r.transform.TransformPoint(v[t[i + 2]]), n = Vector3.Cross(b - a, c - a).normalized; var hit = g.FirstOrDefault(q => Vector3.Dot(q.n, n) > 0.95f && q.p.Any(p => (p - a).magnitude < 0.02f || (p - b).magnitude < 0.02f || (p - c).magnitude < 0.02f)); if (hit.p == null) g.Add(hit = (n, new List<Vector3>())); hit.p.AddRange(new[] { a, b, c }); } }
            foreach (var (n, p) in g) { var b = new Bounds(p[0], Vector3.zero); foreach (var q in p) b.Encapsulate(q); var side = Vector3.Cross(Vector3.up, n).normalized; float w = p.Max(q => Vector3.Dot(q, side)) - p.Min(q => Vector3.Dot(q, side)); if (b.size.y > 0.06f && w > (r.name.StartsWith("灯台") ? 0.03f : 0.05f)) o.Add((b.center, n, w, b.size.y)); } return o;
        }
        public static string Put(Func<string, Transform> root)
        {
            var home = root(Name); var dusk = home.gameObject.AddComponent<CapeDusk>(); GameObject New(string name, Mesh m, Material mat, int order) { var g = new GameObject(name); g.transform.SetParent(home, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.sortingOrder = order; g.SetActive(false); return g; }
            dusk.sky = Mat("Sky", "_SKY", 1, 0, 4, 1000, 0f, Color.white, 1f); var lamp = P.W(P.Lighthouse, P.Up + Lamp);
            // 光の帯：灯室のまん中から、+Z へ伸びる。横の幅は、シェーダーが、カメラの方へ向けて広げる
            var q = new Quads(); const int N = 14; var pts = new List<Vector3>(); var uv = new List<Vector4>(); for (int i = 0; i <= N; i++) { float l = i / (float)N; l *= l; foreach (float x in new[] { -1f, 1f }) { pts.Add(new Vector3(0, 0, 0.12f + l * Long)); uv.Add(new Vector4(x, l, Mathf.Lerp(0.075f, Wide, l), 0f)); } } q.Add(pts.ToArray(), Vector3.forward, uv.ToArray()); var beam = New("灯台の光の帯", q.Save("灯台の光の帯", new Bounds(Vector3.forward * Long * 0.5f, new Vector3(3f, 3f, Long + 2f))), Mat("Beam", "_BEAM", 1, 1, 4, 2985, 0f, new Color(1f, 0.76f, 0.46f), 0.60f), 5); beam.transform.position = lamp; dusk.beam = beam.transform;
            // 灯室のまわりの光の輪（光の帯より先に描く。あとに描くと、足し算の順が入れ替わり、同じ時刻でも、まれに 1段だけ違う画素が出る）
            q = new Quads(); void Halo(Vector3 c, float r) => q.Add(new[] { c, c, c, c }, Vector3.up, new[] { new Vector4(-1, -1, r, 0), new Vector4(-1, 1, r, 0), new Vector4(1, -1, r, 0), new Vector4(1, 1, r, 0) }); Halo(lamp, 0.46f); New("灯室の光の輪", q.Save("灯室の光の輪", new Bounds(lamp, Vector3.one * 1.2f)), Mat("Halo", "_GLOW", 1, 1, 4, 2940, 0f, new Color(1f, 0.72f, 0.40f), 0.55f), 0);
            // 窓の外の、壁と地面
            q = new Quads(); int walls = 0, pools = 0; var up = Vector3.up; var tower = root("建物").Find("灯台 " + CapeBuilder.TowerName).GetComponent<MeshRenderer>(); var annex = root("建物").Find("付属の建物 " + CapeBuilder.AnnexName).GetComponent<MeshRenderer>(); foreach (var r in CapeLantern.On ? new[] { tower } : new[] { tower, annex }) /* 段2 その4：付属の建物の窓は、点く秒があるので、CapeLantern が作る */ foreach (var (c, n, w, h) in Windows(r)) { var side = Vector3.Cross(up, n).normalized; float k = 0.95f; Vector3 e = c + n * (2.2f * D), a = side * (w * k + 0.02f), b = up * (h * k * 0.92f); q.Add(new[] { e - a - b, e - a + b, e + a - b, e + a + b }, n, new[] { new Vector4(-1, -1, 0, 0.30f), new Vector4(-1, 1, 0, 0.30f), new Vector4(1, -1, 0, 0.30f), new Vector4(1, 1, 0, 0.30f) }); walls++; if (r != annex) continue; /* 地面：窓の前。壁ぎわから、外へ */ float y = P.Up * D + 1.3f * D; Vector3 f = new Vector3(c.x, y, c.z) + n * 0.02f, o = n * 0.30f, s0 = side * (w * 0.75f), s1 = side * (w * 1.15f); q.Add(new[] { f - s0, f - s1 + o, f + s0, f + s1 + o }, up, new[] { new Vector4(-1, -0.35f, 0, 0.15f), new Vector4(-1, 1, 0, 0.15f), new Vector4(1, -0.35f, 0, 0.15f), new Vector4(1, 1, 0, 0.15f) }); pools++; }
            New("窓からもれる光", q.Save("窓からもれる光"), Mat("Pool", "_GLOW", (int)BlendMode.DstColor, 1, 4, 2950, 1f, new Color(1.9f, 1.25f, 0.62f), 0.8f), 1);
            // もや：画面いっぱいの面1枚
            q = new Quads(); q.Add(new[] { Vector3.zero, Vector3.up, Vector3.right, Vector3.one }, Vector3.up, new[] { new Vector4(-1, -1, 0, 0), new Vector4(-1, 1, 0, 0), new Vector4(1, -1, 0, 0), new Vector4(1, 1, 0, 0) }); New("遠くのもや", q.Save("遠くのもや", new Bounds(Vector3.zero, Vector3.one * 400f)), Mat("Haze", "_HAZE", (int)BlendMode.SrcAlpha, (int)BlendMode.OneMinusSrcAlpha, 8, 2984, 0f, Color.white, 1f), 4);
            dusk.tower = tower; dusk.lanternSlot = Array.FindIndex(tower.sharedMaterials, m => m.name == "M_Cape_Lantern"); var at = new Vector2(13.0f, 7.7f); dusk.hazeEye = CapeBuilder.EyeA; /* もやの奥行きは、前のカメラで決めた値 */
            if (P.WideSea)
            {
                // 案イのカメラ（段2 その1b）：夕日・水平線・光の道が、台の奥の縁に対して、画面で前と同じ所に来るように、場所と数字を計算する
                var rot = Quaternion.Inverse(Quaternion.Euler(P.Pitch, P.Yaw, 0f)); float tan = Mathf.Tan(P.Fov * 0.5f * Mathf.Deg2Rad); Vector3 See(Vector2 p, Vector3 eye) => rot * (P.W(p) - eye); /* 画面の右・上・奥行き（マス） */ Vector3 a = See(at, CapeBuilder.EyeA), b = See(at, CapeBuilder.Eye); float gap = dusk.horizon - (0.5f + 0.5f * a.y / a.z / tan); /* 台の奥の縁から、水平線まで（画面の高さに対する割合） */ dusk.horizon = 0.5f + 0.5f * b.y / b.z / tan + gap; at.x += (a.x / a.z * b.z - b.x) / P.S; dusk.pathWide = b.z / a.z;
            }
            var from = P.W(at); dusk.pathFrom = new Vector2(from.x, from.z); EditorUtility.SetDirty(dusk); return $"日没直後の光：窓 {walls}（地面の光 {pools}）、灯室 {lamp.ToString("F2")}、水平線の高さ {dusk.horizon:F4}、光の道の奥の端 {at.x:F2}、幅 {dusk.pathWide:F3}倍";
        }
        /// <summary>試し用：開いているシーンの、光の物だけを作り直す。</summary>
        public static string Try() { if (CapeLantern.Here) return CapeLantern.Try(); Transform Root(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } UnityEngine.Object.DestroyImmediate(Root(Name).gameObject); return Put(Root); }
    }
}
