using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using P = PixelCity.EditorTools.CapePlan;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2027-01-01（指示：Phase 4 段2 その4）：岬のランタン 17本、窓の明かり（建物ごとに、順に点く）、煙突の煙 3本、水面への映り込み 6か所。
    /// - ランタンの場所は、箱の表（Cape_Layout.txt の「明かり・ランタン」の行）。（台）は、いちばん近い台（階段の柱、防波堤の先の台、桟橋の杭）の上へ合わせる。（柱）は、地面に立つ、高さ 1.0P。
    /// - 地面と壁に当たる光・光の輪・映り込みは、「日没直後の光」の子に置く（日没直後の光のときだけ見える）。本物の光源は、使わない。描き方は CapeDusk.shader（_LAMP・_GLOW）と CapeSea.shader（映り込み）。
    /// - 点く秒・明るさは、部品 CapeLamps（シーンの中）。煙は CapeSmoke。値は、作り直すと、部品に書いた初めの値になる。
    /// 明かりのない岬は、メニュー「2n」。
    /// </summary>
    public static class CapeLantern
    {
        const float D = P.D, Per = P.Person, S = P.S; public const string Root = "ランタン", SmokeRoot = "煙", LightName = "明かりが当たる所", HaloName = "ランタンの光の輪", GlintName = "水面の映り込み";
        /// <summary>明かりと煙を入れるか（メニュー「2n」と、前の形の岬では、false）。</summary>
        public static bool On = true; public static bool Here => GameObject.Find(Root) != null;

        // ================= 場所 =================
        /// <summary>ランタン1本：場所、置く面の高さ（ドット）、地面に立つか、どこか（台の名前）。</summary>
        public sealed class Lamp { public Vector2 q; public float y; public bool post; public string on; /// <summary>明かりのまん中の高さ（ドット）。</summary>
            public float Glow => y + (post ? PostH : 0f) + 8.8f; }
        /// <summary>置き型の高さ（19ドット＝0.35P）と、柱の高さ（足して 54ドット＝1.0P）。</summary>
        const float PostH = 35f;
        public static List<Lamp> Lamps()
        {
            float F(string v) => float.Parse(v, CultureInfo.InvariantCulture); var bases = CapeHarbor.Posts().Select(p => (q: p.s.at(p.x, p.z), y: p.top, n: p.name)).Concat(CapeHarbor.Moles.Select(m => { var h = CapeHarbor.HeadTop(m); return (q: h.at, h.y, n: m.name + "の防波堤の先"); })).Concat(CapeHarbor.Piles.Select((p, i) => (p.q, y: p.top - 0.3f, n: "桟橋の杭"))).ToArray();
            return File.ReadAllLines(CapeBuilder.Folder + "/Cape_Layout.txt").Select(l => l.Split('\t')).Where(c => c.Length > 9 && (c[0] == "共" || c[0] == "イ") && c[2].StartsWith("ランタン（")).Select(c =>
            {
                var l = new Lamp { q = new Vector2(F(c[3]), F(c[4])), y = F(c[5]), post = c[2].Contains("柱"), on = "地面" }; if (l.post) return l; var b = bases.OrderBy(e => (e.q - l.q).sqrMagnitude).First(); if ((b.q - l.q).magnitude > 0.25f) throw new InvalidOperationException($"ランタン {l.q} の近くに、台がない"); l.q = b.q; l.y = b.y; l.on = b.n; return l;
            }).ToList();
        }
        static List<Lamp> _posts;
        /// <summary>地面に立つ柱の所か（歩けない所）。</summary>
        public static bool Solid(Vector2 q, float ground) { _posts ??= Lamps().Where(l => l.post).ToList(); foreach (var l in _posts) if (Mathf.Abs(l.y - ground) < 6f && (l.q - q).sqrMagnitude * Per * Per < 68f) return true; /* 笠と皿の角（7.9ドット）まで。人の頭（38ドット）が、明かりの皿（35ドットから上）に当たらないように */ return false; }

        /// <summary>窓の明かり：建物の名前と、点く秒（動画の秒）。倉庫は、海に向いた窓の映り込みと、同時。</summary>
        static readonly (string name, float at)[] Times = { ("付属の建物", 3.0f), ("家1", 3.6f), ("家2", 4.3f), ("家3", 5.0f), ("低い建物", 5.5f), ("石の倉庫", 9.5f) };
        /// <summary>水面の映り込み：明かりの真下の水面（防波堤の先と、倉庫の窓は、手前が陸なので、いちばん近い、見える水面へずらす）、明かりの高さ（ドット）、窓なら建物の番号＋1。</summary>
        static List<(Vector2 q, float h, int id)> Glints(List<Lamp> all)
        {
            var o = new List<(Vector2, float, int)>(); foreach (var l in all.Where(l => l.on == "桟橋の杭")) o.Add((l.q + new Vector2(0f, -0.16f), l.Glow, 0)); var main = all.First(l => l.on.StartsWith("主の")); o.Add((main.q + new Vector2(-0.95f, 0.35f), main.Glow, 0)); var sub = all.First(l => l.on.StartsWith("副の")); o.Add((sub.q + new Vector2(-0.30f, -0.62f), sub.Glow, 0)); o.Add((new Vector2(10.95f, 0.10f), 80f, 6)); return o;
        }

        // ================= 形 =================
        static void Body(PixelMeshBuilder b, Lamp l, float turn)
        {
            b.SetTransform(Matrix4x4.TRS(P.W(l.q, l.y), Quaternion.Euler(0f, P.Yaw - turn, 0f), Vector3.one)); void Box(int sub, float x, float z, float y0, float y1, float top = -1f) { float t = top < 0f ? x : top, tz = top < 0f ? z : top; Vector3 V(float a, float c, float y) => new Vector3(a, y, c) * D; foreach (var (sx, sz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { Vector3 n = new Vector3(sx, 0, sz), r = new Vector3(-sz, 0, sx); Vector3 E(float w, float h, float y) { var p = new Vector3(sx * w, 0, sz * h); return V(p.x, p.z, y); } Vector3 At(float s, bool up) { float w = up ? t : x, h = up ? tz : z; return E(w, h, up ? y1 : y0) + new Vector3(r.x * w, 0, r.z * h) * (s * D); } var slope = n + Vector3.up * ((x - t) / Mathf.Max(0.1f, y1 - y0)); b.AddQuadFacing(sub, At(-1, false), At(-1, true), At(1, true), At(1, false), Vector2.zero, Vector2.up * 0.05f, Vector2.one * 0.05f, Vector2.right * 0.05f, slope.normalized); } foreach (var (y, u) in new[] { (y1, 1f), (y0, -1f) }) { float w = u > 0 ? t : x, h = u > 0 ? tz : z; b.AddQuadFacing(sub, V(-w, -h, y), V(-w, h, y), V(w, h, y), V(w, -h, y), Vector2.zero, Vector2.up * 0.05f, Vector2.one * 0.05f, Vector2.right * 0.05f, Vector3.up * u); } }
            float o = 0f; if (l.post) { Box(0, 4.6f, 4.6f, -4f, 5f); Box(0, 2.6f, 2.6f, 5f, PostH - 2f); Box(0, 3.9f, 3.9f, PostH - 2f, PostH + 0.1f); o = PostH; } // 柱：太さ 5.2（固定アングルで 3画素より太い）
            Box(0, 5.6f, 5.6f, o, o + 4.8f); Box(1, 3.9f, 3.9f, o + 4.8f, o + 12.8f); /* 枠は、上の笠と下の皿だけ。四隅の細い棒は、固定アングルで 1画素になり、明かりが欠けて見えたので、付けない */ Box(0, 6.3f, 6.3f, o + 12.8f, o + 14.4f); Box(0, 5.4f, 5.4f, o + 14.4f, o + 17.4f, 1.7f); Box(0, 1.4f, 1.4f, o + 17.4f, o + 19f); b.SetTransform(null);
        }
        static Mesh Points(string name, List<(Vector3 p, Vector3 n, Vector4 uv)> v, List<int> t, Vector3 grow) { string path = $"{CapeBuilder.Folder}/{name}_Mesh.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = m == null; if (fresh) m = new Mesh(); m.Clear(); m.name = name + "_Mesh"; m.SetVertices(v.Select(e => e.p).ToList()); m.SetNormals(v.Select(e => e.n).ToList()); m.SetUVs(0, v.Select(e => e.uv).ToList()); m.SetTriangles(t, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(grow); m.bounds = b; if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m; }

        // ================= 岬に置く =================
        /// <summary>日没直後の光（CapeLight.Put）と、海のあとに呼ぶ。</summary>
        public static string Put(Func<string, Transform> root, Action<string, int> count)
        {
            _posts = null; var all = Lamps(); var home = root(CapeLight.Name); var lamps = home.gameObject.AddComponent<CapeLamps>(); GameObject New(Transform at, string name, Mesh m, Material mat, int order, bool hide) { var g = new GameObject(name); g.transform.SetParent(at, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.sortingOrder = order; if (hide) g.SetActive(false); return g; }
            // 本体
            var iron = CornerBuilder.Lit("Cape1/M_Cape_Lamp_Iron", "Cape1/cape_har_pile.png", new Color(0.20f, 0.20f, 0.25f), 0.1f); var core = CornerBuilder.Lit("Cape1/M_Cape_Lamp_Core", "Cape1/cape_bld_plaster.png", new Color(1f, 0.74f, 0.38f), 0f); core.EnableKeyword("_EMISSION"); core.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; core.SetColor("_EmissionColor", lamps.coreGlow); EditorUtility.SetDirty(core); var b = new PixelMeshBuilder(2); int k = 0; foreach (var l in all) Body(b, l, k++ * 37f % 90f * 0.3f + 8f); var body = new GameObject("ランタンの本体"); body.transform.SetParent(root(Root), false); body.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(b, $"{CapeBuilder.Folder}/ランタン_Mesh.asset"); var br = body.AddComponent<MeshRenderer>(); br.sharedMaterials = new[] { iron, core }; br.shadowCastingMode = ShadowCastingMode.On; lamps.bodies = br; lamps.core = 1; lamps.unit = S; count("ランタン", all.Count);
            // 窓：材質の場所と、点く番号
            lamps.names = Times.Select(e => e.name).ToArray(); lamps.at = Times.Select(e => e.at).ToArray(); var panes = new List<CapeLamps.Pane>(); var houses = root("建物"); MeshRenderer House(string n) => n == "付属の建物" ? houses.Find("付属の建物 " + CapeBuilder.AnnexName).GetComponent<MeshRenderer>() : houses.Find(CapeHouses.ObjectName(CapeHouses.Lots.First(l => l.name == n))).GetComponentsInChildren<MeshRenderer>().First(r => r.sharedMaterials.Any(m => m != null && m.name == "M_DS2_Lit_Window")); for (int g = 0; g < Times.Length; g++) { var r = House(Times[g].name); for (int i = 0; i < r.sharedMaterials.Length; i++) { string n = r.sharedMaterials[i].name; if (n == "M_DS2_Lit_Window" || n == "M_Cape_Bld_Doors") panes.Add(new CapeLamps.Pane { r = r, slot = i, group = g }); } } lamps.panes = panes.ToArray();
            // 明かりが当たる所：ランタン（半径は、調整の画面の数字）と、窓（半径 0.95P）
            var v = new List<(Vector3, Vector3, Vector4)>(); var t = new List<int>(); void Quad(Vector3 c, Vector3 n, float z, float w) { int a = v.Count; foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) v.Add((c, n, new Vector4(x, y, z, w))); t.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }); }
            foreach (var l in all) Quad(P.W(l.q, l.Glow), Vector3.zero, 1f, 0f); int wins = 0; void Win(Vector3 c, Vector3 n, float h, int g) { Quad(c + n * (7f * D) - Vector3.up * (h * 0.35f), n, 0.95f * S, g + 1); wins++; }
            foreach (var (c, n, w, h) in CapeLight.Windows(House("付属の建物"))) Win(c, n, h, 0); foreach (var l in CapeHouses.Lots) { int g = Array.FindIndex(Times, e => e.name == l.name); foreach (var o in l.s.open) { bool door = o.kind == 'd' && o.pic == 1; if (o.kind != 'w' && o.kind != 'a' && !door) continue; var (a, n) = l.Foot(o.side, o.s, 1f); Win(P.W(a, l.y + (door ? 36f : o.y + o.h * 0.5f)), P.Dir(n).normalized, (door ? 10f : o.h) * D, g); } }
            New(home, LightName, Points(LightName, v, t, Vector3.one * 2.4f), CapeLight.Mat("LampPool", "_LAMP", (int)BlendMode.DstColor, 1, 8, 2945, 0f, new Color(1.55f, 1.05f, 0.50f), 0.95f), 0, true);
            // 光の輪
            v.Clear(); t.Clear(); k = 0; foreach (var l in all) Quad(P.W(l.q, l.Glow), Vector3.up, 0.30f, ++k); New(home, HaloName, Points(HaloName, v, t, Vector3.one), CapeLight.Mat("LampHalo", "_GLOW", 1, 1, 4, 2941, 0f, new Color(1f, 0.60f, 0.28f), 0.36f), 0, true);
            // 水面の映り込み：道のりの向きに 10こま（水のゆれに、ついていく）
            v.Clear(); t.Clear(); var gl = Glints(all); k = 0; foreach (var (q, h, id) in gl) { k++; const int N = 10; int a = v.Count; for (int i = 0; i <= N; i++) foreach (float x in new[] { -16f, 16f }) v.Add((P.W(q), new Vector3(id, k, 0f), new Vector4(30f, x, i / (float)N, h))); for (int i = 0; i < N; i++) { int c = a + i * 2; t.AddRange(new[] { c, c + 1, c + 3, c, c + 3, c + 2, c, c + 3, c + 1, c, c + 2, c + 3 }); } }
            New(home, GlintName, Points(GlintName, v, t, new Vector3(4f, 1f, 4f)), CapeFall.Mat("M_Cape_SeaGlint", CapeSea.Mat("M_Cape_SeaTop"), true), 2, true);
            // 煙
            string smoke = ""; var sm = AssetDatabase.LoadAssetAtPath<Material>($"{CapeBuilder.MatFolder}/M_Cape_Smoke.mat"); var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PixelCity/Shaders/CapeMist.shader"); if (sm == null) { sm = new Material(sh); AssetDatabase.CreateAsset(sm, $"{CapeBuilder.MatFolder}/M_Cape_Smoke.mat"); } sm.shader = sh; CapeSea.Defaults(sm); sm.SetTexture("_Noise", CapeSea.Mat("M_Cape_SeaTop").GetTexture("_Noise")); sm.SetColor("_MistLit", new Color(0.86f, 0.75f, 0.80f)); sm.SetColor("_MistShade", new Color(0.56f, 0.51f, 0.64f)); sm.SetVector("_Steps", new Vector4(0.16f, 0.30f, 0.44f, 0.56f)); sm.SetVector("_Half", new Vector4(1.75f, 1.75f, 0.30f, 0f)); sm.SetFloat("_Lift", 1.0f); sm.SetVector("_Billow", new Vector4(0.085f, 0.55f, 0.45f, 0f)); sm.renderQueue = 2982; EditorUtility.SetDirty(sm);
            v.Clear(); t.Clear(); foreach (float z in new[] { 1f, 0f, -1f }) { int a = v.Count; foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) v.Add((Vector3.zero, Vector3.up, new Vector4(x, y, z, 0f))); t.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }); } var board = Points("煙の面", v, t, Vector3.one * 200f); Vector3 Mouth(string n) { if (n == "付属の建物") { var m = House(n).GetComponent<MeshFilter>(); var w = m.sharedMesh.vertices.Select(m.transform.TransformPoint).ToArray(); float top = w.Max(p => p.y); var e = w.Where(p => p.y > top - 0.02f).ToArray(); return new Vector3(e.Average(p => p.x), top, e.Average(p => p.z)); } var l = CapeHouses.Lots.First(q => q.name == n); return P.W(l.Local(l.s.chimney.x, l.s.chimney.y), l.y + l.s.chimney.z); }
            int s0 = 0; foreach (var n in new[] { "付属の建物", "家1", "家3" }) { var g = New(root(SmokeRoot), $"煙 {n}", board, sm, 3, false); var c = g.AddComponent<CapeSmoke>(); c.mouth = Mouth(n) + Vector3.up * (1f * D); c.unit = S; c.phase = 100f + 3.7f * s0++; EditorUtility.SetDirty(c); var q = CapeSea.Plan(c.mouth); smoke += $"{n}（{q.x:F2}, {q.y:F2}、高さ {c.mouth.y / D:F0}ドット）、"; }
            EditorUtility.SetDirty(lamps); return $"明かり：ランタン {all.Count}本（{string.Join("、", all.GroupBy(l => l.on).Select(g => g.Key + " " + g.Count()))}）、三角形 {body.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}、窓の光 {wins}、映り込み {gl.Count}、煙 {smoke}";
        }

        /// <summary>試し用：開いている岬のシーン（再生していないとき）の、日没直後の光・明かり・煙だけを作り直し、調整の画面につなぎ直す。保存はしない。</summary>
        public static string Try()
        {
            Transform Of(string n) { var o = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(q => q.name == n); return (o != null ? o : new GameObject(n)).transform; } foreach (var n in new[] { CapeLight.Name, Root, SmokeRoot }) UnityEngine.Object.DestroyImmediate(Of(n).gameObject); string log = CapeLight.Put(Of) + "\n" + Put(Of, (a, n) => { });
            var tune = UnityEngine.Object.FindFirstObjectByType<CapeTuning>(FindObjectsInactive.Include); if (tune != null) { tune.dusk = CapeLight.Find(); tune.lamps = UnityEngine.Object.FindFirstObjectByType<CapeLamps>(FindObjectsInactive.Include); tune.smoke = UnityEngine.Object.FindObjectsByType<CapeSmoke>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(s => s.name).ToArray(); } return log;
        }
    }
}
