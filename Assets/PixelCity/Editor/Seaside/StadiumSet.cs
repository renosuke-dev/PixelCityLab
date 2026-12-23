using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.Behavior;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-24（指示：Phase 2 描き込み その3）：東口の門 G2 とそろいの、学校と競技場の門・競技場の柵・ナイターの照明塔と、森の門。「今の物」は消さず、キーで切り替える。
    /// - 門 5つ（学校の正門・通用門・北の門・南口・森の門）：キー「,」（今 → 新。はじめは新）。通れる幅・位置・扉の開き方は、前と同じ。
    /// - 競技場の柵：キー「.」（今 → F1 石の縁と黒い鉄の格子 → F2 レンガの腰壁と格子。はじめは F1）。区間は、同じ形を並べ、長さの倍率で合わせる。遠くでは、細い桟を、透ける絵 1枚に替える（ちらつきと重さのため）。
    /// - 照明塔 4：キー「/」（今 → 新。はじめは新）。夜の光（光る材質・光の輪）は、前と同じ仕組み。本物の光源は足さない。
    /// 形と絵は Pipeline/blender/stadium_set/stadium_set.py（Blender）。町を作る流れ（SeasideKitBlock.PlaceInChain）が InChain を呼ぶ。
    /// </summary>
    public static class StadiumSet
    {
        public const string GateRoot = "門 5つの版（今・新。キー ,）", FenceRoot = "競技場の柵の版（今・F1・F2。キー .）", LightRoot = "ナイターの照明塔の版（今・新。キー /）";
        const string Dir = DetailTrial.ModelDir + "/StadiumSet", GateHalo = "正門の灯り"; const float U = 0.25f;
        static Mesh P(string n) => DetailTrial.ProtoAt($"{Dir}/{n}.obj");
        static Material Kit(string n) => DetailTrial.Mat("M_PBT_" + n, DetailTrial.Load("M_Sea2_EastGate2Kit"), DetailTrial.AtlasTex(n + "_Atlas"));
        static Material Glow => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_LampGlowD.mat");
        static List<Transform> All(UnityEngine.SceneManagement.Scene s) => s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        static CombineInstance C(Mesh m, Matrix4x4 t) => new CombineInstance { mesh = m, transform = t };
        static Mesh Merge(params CombineInstance[] c) { var m = new Mesh(); m.CombineMeshes(c, true, true); return m; }
        /// <summary>材質ごとの形を、材質の数だけの面の組にまとめる。</summary>
        static Mesh Subs(params Mesh[] ms) { var m = new Mesh(); m.CombineMeshes(ms.Select(x => new CombineInstance { mesh = x }).ToArray(), false, false); return m; }
        static MeshRenderer Put(Transform parent, string name, Mesh mesh, params Material[] mats) { var g = DetailTrial.Child(parent, name); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; return r; }
        /// <summary>前に置いた版を外す。前に隠した「今の物」は、出してから外す。</summary>
        static void Clear(UnityEngine.SceneManagement.Scene scene, string root)
        {
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == root).ToList()) { var kv = g.GetComponent<KeyVersions>(); if (kv != null && kv.versions.Length > 0) kv.Set(0); Object.DestroyImmediate(g); }
            foreach (var l in Object.FindObjectsByType<LampLights>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (l.halos.Any(h => h == null)) { l.halos = l.halos.Where(h => h != null).ToArray(); EditorUtility.SetDirty(l); }
            foreach (var p in Object.FindObjectsByType<PropGlows>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.items.RemoveAll(i => i.halo == null) > 0) EditorUtility.SetDirty(p);
        }
        static KeyVersions Keys(UnityEngine.SceneManagement.Scene scene, string root, string title, Key key, string label, int row)
        {
            var g = new GameObject(root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene); var kv = g.AddComponent<KeyVersions>(); kv.title = title; kv.key = key; kv.keyLabel = label; kv.labelRow = row; return kv;
        }
        static KeyVersions.Version V(string label, IEnumerable<GameObject> show) => new KeyVersions.Version { label = label, show = show.ToArray() };

        // ================= 門 =================
        sealed class GateDef { public string old, stem, label, atlas = "StadiumGates"; public Vector3 pos; public float yaw; public double outer; public double clear; public double fenceH; }
        /// <summary>門の並び。pos：門の中心の地面。yaw：原型の「外の向き」（+x）を、外へ向ける角度。outer：柵の端の柱の面まで（m）。clear：通れる幅の半分（m。前の門と同じ）。</summary>
        static List<GateDef> Gates()
        {
            double hu = Dan2NorthLink.HU, gx = Dan2NorthLink.GX; var s = SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03")).First(g => g.label == "南口"); var (sx, sz) = Dan2NorthLink.Mm(SeasidePlan.V(s.p));
            return new List<GateDef>
            {
                new GateDef { old = "学校の正門（G1", stem = "SchoolGate", label = "学校の正門", pos = Dan2NorthLink.W(Dan2EastSide.G1X, hu, Dan2EastSide.G1Z), yaw = 0, outer = 3.395, clear = 3.0 },
                new GateDef { old = "学校の通用門（G2", stem = "SideGate", label = "学校の通用門", pos = Dan2NorthLink.W(gx, hu, Dan2NorthLink.G2Z), yaw = 90, outer = 2.395, clear = 2.0 },
                new GateDef { old = "競技場の北の門（G3", stem = "NorthGate", label = "競技場の北の門", pos = Dan2NorthLink.W(gx, 0, Dan2NorthLink.G3Z), yaw = -90, outer = 2.395, clear = 2.0 },
                new GateDef { old = "競技場の門（南口", stem = "SouthGate", label = "競技場の南口", pos = Dan2NorthLink.W(sx, 0, sz), yaw = 90, outer = 3.80, clear = 2.76 },
                new GateDef { old = "森の入口の木の門", stem = "ForestGate", label = "森の門", atlas = "ForestGate", yaw = 90, outer = -1, clear = 2.76 },
            };
        }
        public static string GatesInChain(UnityEngine.SceneManagement.Scene scene)
        {
            Clear(scene, GateRoot); var all = All(scene); var log = new List<string>(); var defs = Gates(); var olds = defs.Select(d => all.FirstOrDefault(t => t.name.StartsWith(d.old))).ToList(); if (olds.Any(o => o == null)) return "門の版：今の門がない（" + string.Join("・", defs.Where((d, i) => olds[i] == null).Select(d => d.label)) + "）ので、置かない";
            var kv = Keys(scene, GateRoot, "門 5つ", Key.Comma, ",", 198); var neu = new List<GameObject>();
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i]; if (d.stem == "ForestGate") d.pos = olds[i].position; var mats = new List<Material> { Kit(d.atlas) }; var mesh = P(d.stem); bool lamp = d.stem == "SchoolGate"; if (lamp) { mesh = DetailTrial.Save(Subs(mesh, P("SchoolGate_Glass")), "SchoolGate_Mesh"); mats.Add(Glow); }
                var r = Put(kv.transform, "新しい門：" + d.label, mesh, mats.ToArray()); r.transform.SetPositionAndRotation(d.pos, Quaternion.Euler(0, d.yaw, 0)); neu.Add(r.gameObject); if (lamp) Halos(r.transform, P("SchoolGate_Glass"), log); log.Add($"{d.label}：三角形 {mesh.triangles.Length / 3}");
            }
            kv.versions = new[] { V("今の門", olds.Select(o => o.gameObject)), V("新しい門（G2 とそろい）", neu) }; kv.Set(1); EditorUtility.SetDirty(kv); return string.Join("、", log);
        }
        /// <summary>灯りの前の、丸い光の板（夜だけ。玄関の灯りと同じ材質。本物の光源は足さない）。灯り 1つに、板 1枚（いつもカメラを向く）。</summary>
        static void Halos(Transform gate, Mesh glass, List<string> log)
        {
            var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include); var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/LookTest/M_PropGlowRound_C3.mat"); if (glows == null || m == null) { log.Add("正門の灯り：光の板の材質がない"); return; }
            foreach (var c in glass.vertices.GroupBy(v => v.z > 0))
            {
                var b = new Bounds(c.First(), Vector3.zero); foreach (var v in c) b.Encapsulate(v); var h = Put(gate, GateHalo, Resources.GetBuiltinResource<Mesh>("Quad.fbx"), m); h.transform.localPosition = b.center + Vector3.right * (b.extents.x + 0.02f); h.transform.localScale = Vector3.one * 0.34f;
                h.shadowCastingMode = ShadowCastingMode.Off; h.receiveShadows = false; h.lightProbeUsage = LightProbeUsage.Off; h.reflectionProbeUsage = ReflectionProbeUsage.Off; h.enabled = false; glows.items.Add(new PropGlows.Item { kind = GateHalo, halo = h, color = PropGlowsC3.WarmCol * 0.6f, faceCamera = true, faceNormal = Vector3.right });
            }
            EditorUtility.SetDirty(glows);
        }

        // ================= 競技場の柵 =================
        /// <summary>1区間の長さ（柱の芯の間 m）・遠くの形に替わる距離（m）・柱の胴の半分。</summary>
        const double Bay = 7.0, FarM = 40, Half = 0.17, PanelL = 6.66;
        static Material Grille()
        {
            string p = $"{PixelAssetUtil.TextureFolder}/{DetailTrial.TexSub}/StadiumFence_Grille.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p) ?? throw new InvalidOperationException("絵がない: " + p);
            if (ti.filterMode != FilterMode.Trilinear || ti.mipMapBias != 0f || ti.wrapMode != TextureWrapMode.Clamp) { ti.filterMode = FilterMode.Trilinear; ti.mipmapEnabled = true; ti.mipMapBias = 0f; ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (PixelDensitySettings.Load().DotsPerUnitFor(tex) != 256) { PixelDensitySettings.Set(tex, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); }
            var m = DetailTrial.Mat("M_PBT_StadiumFenceGrille", DetailTrial.Load("M_Sea2_EastGate2Kit"), tex); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_BlendModePreserveSpecular", 0f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Smoothness", 0f); m.renderQueue = 3000; UnityEditor.BaseShaderGUI.SetMaterialKeywords(m); UnityEditor.BaseShaderGUI.SetupMaterialBlendMode(m); EditorUtility.SetDirty(m); return m;
        }
        static Mesh Quad(float y0, float y1, Matrix4x4 at)
        {
            var m = new Mesh(); float L = (float)PanelL * U; m.vertices = new[] { new Vector3(0, y0 * U, 0), new Vector3(0, y1 * U, 0), new Vector3(0, y1 * U, L), new Vector3(0, y0 * U, L) }.Select(at.MultiplyPoint3x4).ToArray(); m.normals = Enumerable.Repeat(Vector3.right, 4).ToArray(); m.uv = new[] { new Vector2(0, y0), new Vector2(0, y1), new Vector2(1, y1), new Vector2(1, y0) }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; return m;
        }
        /// <summary>柵のまとまりの形（向き：+z へ伸び、+x が外）。kind：2＝2区間、1＝1区間、s＝門から始まる 1区間、e＝門で終わる 1区間。長さは、区間 7m のとき。</summary>
        static Mesh Chunk(string f, char kind, bool far)
        {
            var solid = new List<CombineInstance>(); var see = new List<CombineInstance>(); var pier = P("FencePier"); var panel = P(f + (far ? "Far" : "")); var end = P(f + "End"); Matrix4x4 At(double z, double sc = 1, float yaw = 0) => Matrix4x4.TRS(new Vector3(0, 0, (float)z * U), Quaternion.Euler(0, yaw, 0), new Vector3(1, 1, (float)sc));
            for (int i = 0; i < (kind == '2' ? 2 : 1); i++)
            {
                double a = i * Bay + (kind == 's' ? 0 : Half), b = (i + 1) * Bay - (kind == 'e' ? 0 : Half); var t = At(a, (b - a) / PanelL); if (kind != 's') solid.Add(C(pier, At(i * Bay))); solid.Add(C(panel, t)); if (far) see.Add(C(Quad(f == "Fence1" ? 0.12f : 0.60f, 1f, t), Matrix4x4.identity));
            }
            if (kind == 's') solid.Add(C(end, At(0, 1, 180))); if (kind == 'e') solid.Add(C(end, At(Bay)));
            var body = Merge(solid.ToArray()); return DetailTrial.Save(far ? Subs(body, Merge(see.ToArray())) : body, $"{f}_{kind}_{(far ? "Far" : "Near")}_Mesh");
        }
        /// <summary>柵の線を、門の切れ目で分けた区間。s0・s1：辺の始まりからの長さ（マス）。g0・g1：その端が門か。</summary>
        static List<(int side, Vector2 a, Vector2 dir, double s0, double s1, bool g0, bool g1)> Runs()
        {
            var s03 = SeasidePlan.L.SiteOf("S03"); var gs = SeasideCompact.FenceGates(s03); var res = new List<(int, Vector2, Vector2, double, double, bool, bool)>(); int k = 0;
            foreach (var (pa, pb) in SeasideCompact.FenceSides(s03))
            {
                Vector2 a = SeasidePlan.V(pa), b = SeasidePlan.V(pb); double len = (b - a).magnitude, s = 0; bool g0 = false; var dir = (b - a) / (float)len;
                foreach (var g in gs.Where(g => g.side == k).OrderBy(g => g.along)) { res.Add((k, a, dir, s, g.along - g.outer, g0, true)); s = g.along + g.outer; g0 = true; } res.Add((k, a, dir, s, len, g0, false)); k++;
            }
            return res;
        }
        static GameObject Fence(Transform parent, string f, string label, Material kit, Material grille, List<string> log)
        {
            var root = DetailTrial.Child(parent, "新しい柵：" + label); int n = 0, near = 0, far = 0; double lo = 99, hi = 0; var made = "21se".ToDictionary(c => c, c => (Chunk(f, c, false), Chunk(f, c, true)));
            foreach (var r in Runs())
            {
                double len = (r.s1 - r.s0) / U; int bays = Mathf.Max(1, Mathf.RoundToInt((float)(len / Bay))); double d = len / bays; lo = Math.Min(lo, d); hi = Math.Max(hi, d); float yaw = Mathf.Atan2(r.dir.x, r.dir.y) * Mathf.Rad2Deg;
                for (int i = 0; i < bays;)
                {
                    char kind = i == 0 && r.g0 ? 's' : i == bays - 1 && r.g1 ? 'e' : i + 1 < bays - (r.g1 ? 1 : 0) ? '2' : '1'; var (mn, mf) = made[kind]; var p = r.a + r.dir * (float)(r.s0 + i * d * U); var g = DetailTrial.Child(root.transform, $"柵 {f} 辺{r.side} {i + 1}{(kind == '2' ? "・" + (i + 2) : "")}"); g.transform.SetPositionAndRotation(new Vector3(p.x, (float)Dan2NorthLink.Y0, p.y), Quaternion.Euler(0, yaw, 0)); g.transform.localScale = new Vector3(1, 1, (float)(d / Bay));
                    var rn = Put(g.transform, "近く", mn, kit); var rf = Put(g.transform, "遠く", mf, kit, grille); var lg = g.AddComponent<LODGroup>(); lg.fadeMode = LODFadeMode.None; lg.SetLODs(new[] { new LOD(0.5f, new Renderer[] { rn }), new LOD(0f, new Renderer[] { rf }) }); lg.RecalculateBounds();
                    float rel = (float)(lg.size / U / (2 * FarM * Math.Tan(15 * Math.PI / 180))) * QualitySettings.lodBias; lg.SetLODs(new[] { new LOD(Mathf.Min(0.99f, rel), new Renderer[] { rn }), new LOD(0.0001f, new Renderer[] { rf }) }); n++; near += mn.triangles.Length / 3; far += mf.triangles.Length / 3; i += kind == '2' ? 2 : 1;
                }
            }
            log.Add($"{label}：まとまり {n}、区間 {lo:F2}〜{hi:F2}m、三角形 近く {near}・遠く {far}"); return root;
        }
        public static string FenceInChain(UnityEngine.SceneManagement.Scene scene)
        {
            Clear(scene, FenceRoot); var old = All(scene).Where(t => t.name == Dan2Stadium.FenceName).ToList(); if (old.Count == 0) return "柵の版：今の柵がないので、置かない"; var kv = Keys(scene, FenceRoot, "競技場の柵", Key.Period, ".", 222); var log = new List<string>(); var kit = Kit("StadiumFence"); var gr = Grille();
            var f1 = Fence(kv.transform, "Fence1", "F1 石の縁と、黒い鉄の格子", kit, gr, log); var f2 = Fence(kv.transform, "Fence2", "F2 レンガの腰壁と、黒い鉄の格子", kit, gr, log); kv.versions = new[] { V("今の柵（木）", old.Select(t => t.gameObject)), V("F1 石の縁と、黒い鉄の格子", new[] { f1 }), V("F2 レンガの腰壁と、黒い鉄の格子", new[] { f2 }) }; kv.Set(1); EditorUtility.SetDirty(kv); return string.Join("、", log);
        }

        // ================= ナイターの照明塔 =================
        public static string LightsInChain(UnityEngine.SceneManagement.Scene scene)
        {
            Clear(scene, LightRoot); var old = All(scene).Where(t => t.name == "照明の柱").ToList(); if (old.Count == 0) return "照明塔の版：今の照明がないので、置かない"; var kv = Keys(scene, LightRoot, "ナイターの照明", Key.Slash, "/", 246); var kit = Kit("StadiumTower"); var body = DetailTrial.Save(Subs(P("Tower"), P("Tower_Glass")), "StadiumTower_Mesh"); var fine = P("TowerFine"); var neu = new List<GameObject>(); var halos = new List<Renderer>();
            foreach (var o in old)
            {
                var g = DetailTrial.Child(kv.transform, "新しい照明塔"); g.transform.SetPositionAndRotation(o.position, o.rotation * Quaternion.Euler(0, 90, 0)); var rb = Put(g.transform, "柱・台・灯具", body, kit, Glow); var rf = Put(g.transform, "はしご・手すり・ボルト（近くだけ）", fine, kit); // 灯具の向き：今の物は −z、原型は +x
                var lg = g.AddComponent<LODGroup>(); lg.fadeMode = LODFadeMode.None; lg.SetLODs(new[] { new LOD(0.5f, new Renderer[] { rb, rf }), new LOD(0f, new Renderer[] { rb }) }); lg.RecalculateBounds(); float rel = (float)(lg.size / U / (2 * 70 * Math.Tan(15 * Math.PI / 180))) * QualitySettings.lodBias; lg.SetLODs(new[] { new LOD(Mathf.Min(0.99f, rel), new Renderer[] { rb, rf }), new LOD(0.0001f, new Renderer[] { rb }) });
                var oh = o.Find("光の輪"); if (oh != null) { var h = Object.Instantiate(oh.gameObject, g.transform); h.name = "光の輪"; h.transform.position = oh.position; halos.Add(h.GetComponent<Renderer>()); } neu.Add(g);
            }
            Dan2Stadium.AddHalos(halos); kv.versions = new[] { V("今", old.Select(t => t.gameObject)), V("新しい照明塔", neu) }; kv.Set(1); EditorUtility.SetDirty(kv); return $"照明塔 {neu.Count}：三角形 1つ {body.triangles.Length / 3 + fine.triangles.Length / 3}（遠く {body.triangles.Length / 3}）、光の輪 {halos.Count}";
        }

        // ================= 置く =================
        public static string InChain(UnityEngine.SceneManagement.Scene scene) => GatesInChain(scene) + "\n" + FenceInChain(scene) + "\n" + LightsInChain(scene);
        [MenuItem("PixelCity/海辺の町（段2）/描き込み：門 5つ・競技場の柵・照明塔の版を置く（12-24。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply("gfl"));
        public static string Apply(string what)
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path); var log = new List<string>();
            if (what.Contains('g')) log.Add(GatesInChain(scene)); if (what.Contains('f')) log.Add(FenceInChain(scene)); if (what.Contains('l')) log.Add(LightsInChain(scene)); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return string.Join("\n", log);
        }

        // ================= 点検 =================
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            KeyVersions Kv(string root) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == root)?.GetComponent<KeyVersions>(); int Broken(KeyVersions k, int n) => k == null ? 1 : (k.versions.Length == n ? 0 : 1) + k.versions.Sum(v => v.show.Count(g => g == null) + (v.show.Length == 0 ? 1 : 0));
            var kg = Kv(GateRoot); rows.Add(("描き込み：門 5つの版の切り替え（コンマのキー）の中身がない", Broken(kg, 2), kg == null ? "" : "今は「" + kg.Label + "」"));
            if (kg != null)
            {
                int bad = 0; var note = new List<string>(); var defs = Gates();
                for (int i = 0; i < defs.Count && i < kg.versions[1].show.Length; i++)
                {
                    var d = defs[i]; var g = kg.versions[1].show[i]; var v = g.GetComponent<MeshFilter>().sharedMesh.vertices; double clear = v.Where(p => p.y < 0.52f).Min(p => Mathf.Abs(p.z)) / U, over = v.Where(p => p.y > 0.54f && Mathf.Abs(p.z) < d.clear * U - 0.16f).Select(p => p.y).DefaultIfEmpty(9).Min() / U, foot = v.Min(p => p.y) / U;
                    double outer = d.outer < 0 ? 0 : v.Where(p => p.y < 0.2f && p.x > -0.028f && p.x < 0f && p.z < 0 != (d.stem != "NorthGate" ? false : true)).Max(p => Mathf.Abs(p.z)) / U; // 扉のない側
                    bool ok = clear > d.clear - 0.0011 && over > 2.1 && foot < 0 && (d.outer < 0 || Math.Abs(outer - d.outer) < 0.011); if (!ok) bad++; note.Add($"{d.label}：通れる幅の半分 {clear:F3}・上の材の下 {over:F2}・柵の端まで {(d.outer < 0 ? "—" : ((d.outer - outer) * 100).ToString("F1") + "cm")}・三角形 {g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}");
                }
                rows.Add(("描き込み：新しい門で、通れる幅・上の材の下 2.1m・足・柵の端と合わない物", bad, string.Join("、", note)));
            }
            var kf = Kv(FenceRoot); if (kf != null)
            {
                rows.Add(("描き込み：競技場の柵の版の切り替え（ピリオドのキー）の中身がない", Broken(kf, 3), "今は「" + kf.Label + "」")); var bands = new List<(Vector2 a, Vector2 b, float hw)>(); foreach (var p in SeasidePlan.L.Paths) for (int i = 1; i < p.pts.Count; i++) bands.Add((SeasidePlan.V(p.pts[i - 1]), SeasidePlan.V(p.pts[i]), (float)p.width * 0.5f)); var ls = Dan2WaitArea.Lines; for (int li = 0; li < ls.Count; li++) for (int i = 1; i < ls[li].Count; i++) bands.Add((ls[li][i - 1], ls[li][i], Dan2WaitArea.LineHalf[li]));
                bool OnPath(Vector2 q) => bands.Any(s => { var ab = s.b - s.a; float t = ab.sqrMagnitude < 1e-8f ? 0 : Mathf.Clamp01(Vector2.Dot(q - s.a, ab) / ab.sqrMagnitude); return (s.a + ab * t - q).magnitude < s.hw; });
                foreach (var ver in kf.versions.Skip(1))
                {
                    int on = 0, open = 0, inGate = 0; var root = ver.show[0].transform; var gs = SeasideCompact.FenceGates(SeasidePlan.L.SiteOf("S03")); var runs = Runs(); var cover = new List<(int side, double s0, double s1)>();
                    foreach (Transform c in root)
                    {
                        var m = c.Find("近く").GetComponent<MeshFilter>().sharedMesh; var pts = m.vertices.Select(c.TransformPoint).Select(w => new Vector2(w.x, w.z)).Distinct().ToList(); if (pts.Any(OnPath)) on++; var pc = new Vector2(c.position.x, c.position.z); var f2 = new Vector2(c.forward.x, c.forward.z); var r = runs.First(q => (q.dir - f2).magnitude < 0.01f && Mathf.Abs(Vector2.Dot(pc - q.a, new Vector2(-q.dir.y, q.dir.x))) < 0.01f); var al = pts.Select(p => Vector2.Dot(p - r.a, r.dir)).ToList(); cover.Add((r.side, al.Min(), al.Max()));
                    }
                    foreach (var g in gs) inGate += cover.Count(c => c.side == g.side && c.s1 > g.along - g.outer + 0.002 && c.s0 < g.along + g.outer - 0.002); foreach (var r in runs) { double cur = r.s0; foreach (var c in cover.Where(c => c.side == r.side && c.s1 > r.s0 && c.s0 < r.s1).OrderBy(c => c.s0)) { if (c.s0 > cur + 0.003) open++; cur = Math.Max(cur, c.s1); } if (cur < r.s1 - 0.003 - (r.g1 ? 0 : Half * U)) open++; }
                    rows.Add(($"描き込み：柵 {ver.label.Substring(0, 2)} が、道の帯・門の中に入る、切れ目がある", on + inGate + open, $"まとまり {root.childCount}、道 {on}・門 {inGate}・切れ目 {open}"));
                }
            }
            var kl = Kv(LightRoot); if (kl != null)
            {
                rows.Add(("描き込み：照明塔の版の切り替え（スラッシュのキー）の中身がない", Broken(kl, 2), "今は「" + kl.Label + "」")); int bad = 0; for (int i = 0; i < kl.versions[1].show.Length; i++) { var a = kl.versions[0].show[i].transform; var b = kl.versions[1].show[i].transform; if ((a.position - b.position).magnitude > 1e-3f || b.Find("光の輪") == null || Vector3.Dot(-a.forward, b.right) < 0.999f || b.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds.max.y > 5.37f) bad++; }
                rows.Add(("描き込み：新しい照明塔の、位置・向き・高さ・光の輪が、今の物と合わない", bad, $"{kl.versions[1].show.Length} 基"));
            }
        }
    }
}
