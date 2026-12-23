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
    /// 2026-12-24（指示：Phase 2 描き込み その3・その4）：東口の門 G2 とそろいの、学校と競技場の門・競技場の柵・ナイターの照明塔と、森の門・車道の橋。
    /// - 決まった物（2026-12-24 に本人が決定。前の版は、シーンから外した）：門 4つ（学校の正門・通用門・北の門・南口）、競技場の柵 F2（レンガの腰壁と黒い鉄の格子）、照明塔 4。
    ///   町を作る流れでは、前の作り（Dan2EastSide・Dan2NorthLink・Dan2Stadium）が置いた物を、ここで外して、置き換える。点検（競技場の柵・照明の柱）は、置き換えた後の物を測る（FencePieces）。
    /// - 森の門：入口の位置・通れる幅は、前の門と同じ。
    /// - 柵は、区間ごとに同じ形を並べ、長さの倍率で合わせる。遠くでは、細い桟を、透ける絵 1枚に替える（ちらつきと重さのため）。夜の光（光る材質・光の輪）は、前と同じ仕組み。本物の光源は足さない。
    /// 形と絵は Pipeline/blender/stadium_set/stadium_set.py（Blender）。町を作る流れ（SeasideKitBlock.PlaceInChain）が InChain を呼ぶ。
    /// </summary>
    public static class StadiumSet
    {
        public const string GateRoot = "学校と競技場の門（描き込みの版。2026-12-24）", ForestRoot = "森の門の版（今・M1・M2・M3。キー ,）", FenceRoot = "競技場の柵（F2。2026-12-24）", LightRoot = "ナイターの照明塔（描き込みの版。2026-12-24）", TowerName = "照明の柱", OldSchoolGate = "校門（学校と競技場の共用入口）";
        /// <summary>その3で置いた、切り替えの親（外した物。シーンにあれば、消す）。</summary>
        static readonly string[] Retired = { "門 5つの版", "競技場の柵の版", "ナイターの照明塔の版", "ナイターの照明塔と車道の橋の版" };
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
        /// <summary>前に置いた物（root）と、その3の切り替えの親を外す。隠していた物は、出してから外す。</summary>
        static void Clear(UnityEngine.SceneManagement.Scene scene, string root)
        {
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == root || Retired.Any(g.name.StartsWith)).ToList()) { var kv = g.GetComponent<KeyVersions>(); if (kv != null && kv.versions.Length > 0) kv.Set(0); Object.DestroyImmediate(g); }
            CleanGlows();
        }
        /// <summary>消した物の、夜の光の登録を外す。</summary>
        static void CleanGlows()
        {
            foreach (var l in Object.FindObjectsByType<LampLights>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (l.halos.Any(h => h == null)) { l.halos = l.halos.Where(h => h != null).ToArray(); EditorUtility.SetDirty(l); }
            foreach (var p in Object.FindObjectsByType<PropGlows>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.items.RemoveAll(i => i.halo == null) > 0) EditorUtility.SetDirty(p);
        }
        static Transform Root(UnityEngine.SceneManagement.Scene scene, string n) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == n)?.transform;
        static Transform NewRoot(UnityEngine.SceneManagement.Scene scene, string n) { var g = new GameObject(n); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene); return g.transform; }
        static void Drop(IEnumerable<Transform> ts) { foreach (var t in ts.ToList()) if (t != null) Object.DestroyImmediate(t.gameObject); }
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
            };
        }
        public static string GatesInChain(UnityEngine.SceneManagement.Scene scene)
        {
            bool had = Root(scene, GateRoot) != null; Clear(scene, GateRoot); var all = All(scene); var log = new List<string>(); var defs = Gates(); var olds = all.Where(t => defs.Any(d => t.name.StartsWith(d.old))).ToList(); if (!had && olds.Count == 0) return "門：学校と競技場の門がないので、置かない";
            var root = NewRoot(scene, GateRoot);
            foreach (var d in defs)
            {
                var mats = new List<Material> { Kit("StadiumGates") }; var mesh = P(d.stem); bool lamp = d.stem == "SchoolGate"; if (lamp) { mesh = DetailTrial.Save(Subs(mesh, P("SchoolGate_Glass")), "SchoolGate_Mesh"); mats.Add(Glow); }
                var r = Put(root, "門：" + d.label, mesh, mats.ToArray()); r.transform.SetPositionAndRotation(d.pos, Quaternion.Euler(0, d.yaw, 0)); if (lamp) Halos(r.transform, P("SchoolGate_Glass"), log); log.Add($"{d.label}：三角形 {mesh.triangles.Length / 3}");
            }
            int no = olds.Count; Drop(olds); return string.Join("、", log) + $"、外した前の門 {no}";
        }
        /// <summary>
        /// 森の門（2026-12-24 描き込み その4。キー「,」：今 → M1 屋根のある木の門 → M2 自然石の低い門柱と木の柵 → M3 丸太を組んだ門。はじめは M1）。位置は、前の作り（Dan2Place）が置いた門か、いまある門から。形は Pipeline/blender/forest_gate/forest_gate.py。
        /// </summary>
        public static readonly string[] ForestLabels = { "今の門（その3の版）", "M1 屋根のある木の門", "M2 自然石の門柱と、木の柵", "M3 丸太を組んだ門" };
        public static string ForestInChain(UnityEngine.SceneManagement.Scene scene)
        {
            var all = All(scene); var old = all.FirstOrDefault(t => t.name.StartsWith("森の入口の木の門")); var had = Root(scene, ForestRoot) ?? all.FirstOrDefault(t => t.name == "新しい門：森の門" || t.parent == null && t.name.StartsWith("森の門（描き込みの版")); if (old == null && had == null) return "森の門：入口の門がないので、置かない";
            var pos = old != null ? old.position : had.position; Drop(all.Where(t => t.parent == null && t.name.StartsWith("森の門（描き込みの版"))); Clear(scene, ForestRoot); var kv = Keys(scene, ForestRoot, "森の門", Key.Comma, ",", 198); kv.transform.position = pos; var log = new List<string>(); var kit = Kit("ForestGates4"); var shows = new List<GameObject>();
            MeshRenderer At(int i, Mesh m, params Material[] mats) { var r = Put(kv.transform, "森の門：" + ForestLabels[i], m, mats); r.transform.localRotation = Quaternion.Euler(0, 90, 0); shows.Add(r.gameObject); log.Add($"{ForestLabels[i].Split(' ')[0]} 三角形 {m.triangles.Length / 3}"); return r; }
            At(0, P("ForestGate"), Kit("ForestGate")); At(1, P("ForestM1"), kit); At(2, P("ForestM2"), kit); Material fern = DetailTrial.Load("M_Seaside1b_Fern"), tall = DetailTrial.Load("M_GrassTall"); var (cf, ct) = Undergrowth(pos);
            var m3 = At(3, DetailTrial.Save(Subs(P("ForestM3"), P("ForestM3_Glass"), cf, ct), "ForestM3_Mesh"), kit, Glow, fern, tall); Halos(m3.transform, P("ForestM3_Glass"), log);
            if (old != null) Drop(new[] { old }); kv.versions = ForestLabels.Select((l, i) => V(l, new[] { shows[i] })).ToArray(); kv.Set(1); EditorUtility.SetDirty(kv); return "森の門：" + string.Join("、", log);
        }
        /// <summary>M3 の柱の足もとの下草（十字に組んだ板。海辺の町の草と同じ材質）。門の形と同じ向きの、門からの位置。高さは、地面の形（SeasidePlan.Hg）から。</summary>
        static (Mesh fern, Mesh tall) Undergrowth(Vector3 gate)
        {
            Mesh Make(IEnumerable<(float x, float y, float s, float yaw)> l, Vector2 size)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var rot = Quaternion.Euler(0, 90, 0); var inv = Quaternion.Inverse(rot);
                foreach (var (x, y, s, yaw) in l) { var w = gate + rot * new Vector3(x, 0, y) * U; w.y = SeasidePlan.Hg(w.x, w.z) - 0.006f; var o = inv * (w - gate); for (int k = 0; k < 2; k++) { var d = Quaternion.Euler(0, yaw + k * 90f, 0) * Vector3.right * size.x * s * 0.5f; int b = v.Count; v.AddRange(new[] { o - d, o + d, o + d + Vector3.up * size.y * s, o - d + Vector3.up * size.y * s }); float u = (v.Count / 4 + k) % 4 * 0.25f; uv.AddRange(new[] { new Vector2(u, 0), new Vector2(u + 0.25f, 0), new Vector2(u + 0.25f, 1), new Vector2(u, 1) }); t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 }); } }
                var m = new Mesh(); m.SetVertices(v); m.SetNormals(v.Select(_ => Vector3.up).ToList()); m.SetUVs(0, uv); m.SetTriangles(t, 0); return m;
            }
            var a = new List<(float, float, float, float)>(); var c = new List<(float, float, float, float)>(); foreach (float sg in new[] { -1f, 1f }) { a.Add((0.62f, sg * 3.62f, 0.50f, 20f)); a.Add((-0.45f, sg * 3.10f, 0.42f, 50f)); a.Add((0.30f, sg * 4.55f, 0.46f, 75f)); c.Add((0.75f, sg * 4.25f, 0.42f, 35f)); c.Add((-0.35f, sg * 4.45f, 0.48f, 10f)); }
            Vector2 Size(string n) { var tx = DetailTrial.Load(n).GetTexture("_BaseMap"); return new Vector2(tx.width / 4, tx.height) / PixelAssetUtil.DotsPerUnit; /* 1枚に 4株 */ } return (Make(a, Size("M_Seaside1b_Fern")), Make(c, Size("M_GrassTall")));
        }
        /// <summary>学校の敷地の東の柵の外の芝に残っていた、段1b のころの校門（S05。今の町を作る流れでは、置かない）を消す。</summary>
        public static string RemoveOldSchoolGate(UnityEngine.SceneManagement.Scene scene) { var t = All(scene).Where(x => x.name == OldSchoolGate).ToList(); Drop(t); return $"古い校門：消した {t.Count}"; }
        /// <summary>灯りの前の、丸い光の板（夜だけ。玄関の灯りと同じ材質。本物の光源は足さない）。灯り 1つに、板 1枚（いつもカメラを向く）。</summary>
        static void Halos(Transform gate, Mesh glass, List<string> log)
        {
            var glows = Object.FindFirstObjectByType<PropGlows>(FindObjectsInactive.Include); var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/LookTest/M_PropGlowRound_C3.mat"); if (glows == null || m == null) { log.Add("正門の灯り：光の板の材質がない"); return; }
            foreach (var c in glass.vertices.GroupBy(v => Mathf.RoundToInt(v.z / 0.5f))) // 門の線に沿って 2m より離れた灯りごと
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
            var root = DetailTrial.Child(parent, "柵：" + label); int n = 0, near = 0, far = 0; double lo = 99, hi = 0; var made = "21se".ToDictionary(c => c, c => (Chunk(f, c, false), Chunk(f, c, true)));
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
            bool had = Root(scene, FenceRoot) != null; Clear(scene, FenceRoot); var old = All(scene).Where(t => t.name == Dan2Stadium.FenceName).ToList(); if (!had && old.Count == 0) return "競技場の柵がないので、置かない"; var log = new List<string>();
            Fence(NewRoot(scene, FenceRoot), "Fence2", "F2 レンガの腰壁と、黒い鉄の格子", Kit("StadiumFence"), Grille(), log); int no = old.Count; Drop(old); return string.Join("、", log) + $"、外した前の柵の部品 {no}";
        }
        /// <summary>競技場の柵のまとまり（点検が使う）。t：区間の始まりの柱の芯（ローカルの +z へ伸び、+x が外）、len：長さ（マス）。</summary>
        public static List<(Transform t, float len)> FencePieces(UnityEngine.SceneManagement.Scene scene)
        {
            var r = Root(scene, FenceRoot); var l = new List<(Transform, float)>(); if (r == null || r.childCount == 0) return l;
            foreach (Transform c in r.GetChild(0)) { var b = c.Find("近く").GetComponent<MeshFilter>().sharedMesh.bounds; l.Add((c, Mathf.Round((b.max.z - 0.05f) / ((float)Bay * U)) * (float)Bay * U * c.localScale.z)); } return l;
        }
        /// <summary>柵のまとまりの形の足もと（高さ 0.5m まで）の、内の面・芯・外の面を、1/32マスおきに。</summary>
        public static List<Vector3> FenceSamples(Transform t)
        {
            var v = t.Find("近く").GetComponent<MeshFilter>().sharedMesh.vertices.Where(p => p.y < 0.125f).ToList(); float x0 = v.Min(p => p.x), x1 = v.Max(p => p.x), z0 = v.Min(p => p.z), z1 = v.Max(p => p.z), sc = t.localScale.z; var l = new List<Vector3>(); int n = Mathf.CeilToInt((z1 - z0) * sc * 32f);
            for (int i = 0; i <= n; i++) foreach (float x in new[] { x0, 0f, x1 }) l.Add(t.TransformPoint(new Vector3(x, 0, Mathf.Lerp(z0, z1, i / (float)n)))); return l;
        }

        // ================= ナイターの照明塔 =================
        public static string LightsInChain(UnityEngine.SceneManagement.Scene scene)
        {
            var had = Root(scene, LightRoot); var old = All(scene).Where(t => t.name == TowerName && (had == null || t.parent != had)).ToList(); if (had == null && old.Count == 0) return "照明塔：照明の柱がないので、置かない";
            // 位置と向き：前の作り（Dan2Stadium）が置いた柱から。なければ、いまある照明塔から（灯具の向き：前の物は −z、原型は +x）
            var at = (old.Count > 0 ? old.Select(o => (o.position, rot: o.rotation * Quaternion.Euler(0, 90, 0), halo: o.Find("光の輪"))) : had.Cast<Transform>().Select(o => (o.position, rot: o.rotation, halo: o.Find("光の輪")))).ToList(); var root = NewRoot(scene, LightRoot + "（置く途中）");
            var kit = Kit("StadiumTower"); var body = DetailTrial.Save(Subs(P("Tower"), P("Tower_Glass")), "StadiumTower_Mesh"); var fine = P("TowerFine"); var halos = new List<Renderer>();
            foreach (var (pos, rot, halo) in at)
            {
                var g = DetailTrial.Child(root, TowerName); g.transform.SetPositionAndRotation(pos, rot); var rb = Put(g.transform, "柱・台・灯具", body, kit, Glow); var rf = Put(g.transform, "はしご・手すり・ボルト（近くだけ）", fine, kit); NearOnly(g, 70, new Renderer[] { rb }, rf);
                if (halo != null) { var h = Object.Instantiate(halo.gameObject, g.transform); h.name = "光の輪"; h.transform.position = halo.position; halos.Add(h.GetComponent<Renderer>()); }
            }
            int no = old.Count; Drop(old); Clear(scene, LightRoot); root.name = LightRoot; Dan2Stadium.AddHalos(halos); return $"照明塔 {at.Count}：三角形 1つ {body.triangles.Length / 3 + fine.triangles.Length / 3}（遠く {body.triangles.Length / 3}）、光の輪 {halos.Count}、外した前の柱 {no}";
        }
        /// <summary>far m より遠くで、near の物を消す（カメラの縦の画角 30°のとき）。</summary>
        static void NearOnly(GameObject g, double far, Renderer[] always, params Renderer[] near)
        {
            var lg = g.AddComponent<LODGroup>(); lg.fadeMode = LODFadeMode.None; var both = always.Concat(near).ToArray(); lg.SetLODs(new[] { new LOD(0.5f, both), new LOD(0f, always) }); lg.RecalculateBounds(); float rel = (float)(lg.size / U / (2 * far * Math.Tan(15 * Math.PI / 180))) * QualitySettings.lodBias; lg.SetLODs(new[] { new LOD(Mathf.Min(0.99f, rel), both), new LOD(0.0001f, always) });
        }

        // ================= 車道の橋 =================
        const string OldBridge = "車道の橋（海岸通り。歩道つき）", NewBridge = "車道の橋（描き込みの版）";
        /// <summary>車道の橋の描き込み。元の形は、橋の処理（SeasideBridges）が保存した RoadBridge_Mesh（書き換えない）。床・縁石・歩道の絵は、前のまま（道とつながる所なので）。</summary>
        public static string BridgeInChain(UnityEngine.SceneManagement.Scene scene)
        {
            var halos = new List<Renderer>(); var t = All(scene).FirstOrDefault(x => x.name == OldBridge); if (t == null) return All(scene).Any(x => x.name == NewBridge) ? "車道の橋：描き込みの版は、そのまま" : "車道の橋がない"; var src = t.GetComponent<MeshFilter>().sharedMesh; var sm = t.GetComponent<MeshRenderer>().sharedMaterials; Texture2D Tx(string n) { var x = DetailTrial.Tex(n); if (PixelDensitySettings.Load().DotsPerUnitFor(x) != 256) { PixelDensitySettings.Set(x, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); } return x; }
            var likeS = SeasideBridges1b.Steel; var teal = DetailTrial.Tint(new Color32(62, 107, 113, 255)); Material steel = DetailTrial.Mat("M_PBT_RoadBridgeSteel", likeS, DetailTrial.Tex("pbt_strip_metal"), teal), wide = DetailTrial.Mat("M_PBT_RoadBridgeSteelWide", likeS, DetailTrial.Tex("pbt_planks_metal"), teal), iron = DetailTrial.Mat("M_PBT_RoadBridgeIron", likeS, DetailTrial.Tex("pbt_strip_metal"), DetailTrial.Tint(new Color32(0x4E, 0x55, 0x5D, 255)));
            Material conc = DetailTrial.Mat("M_PBT_RoadBridgeConcrete", SeasideBridges1b.Pier, Tx("pbt_bridge_conc")), stone = DetailTrial.Mat("M_PBT_RoadBridgeStone", SeasideBridges1b.Stone, DetailTrial.Tex("pbt_bridge_stone")), ivory = DetailTrial.Mat("M_PBT_RoadBridgePlate", likeS, DetailTrial.Tex("pbt_strip_metal"), DetailTrial.Tint(new Color32(0xD6, 0xD1, 0xC0, 255)));
            var rail = DetailTrial.Mat("M_PBT_RoadBridgeRailing", sm.First(m => m.name == "M_C3_BridgeRailing"), Tx("part_pbt_bridge_rail")); var S = new DetailTrial.Rule { kind = DetailTrial.Kind.Strip, mat = steel, wide = wide, along = 0.25f, check = true };
            DetailTrial.Rule R(Material m) => m.name.Contains("BridgeSteel") ? S : m.name == "M_C3_BridgeRailing" ? new DetailTrial.Rule { mat = rail } : m.name == "M_C3_BridgeConcrete" ? new DetailTrial.Rule { mat = conc } : m.name.EndsWith("BridgePier") ? new DetailTrial.Rule { kind = DetailTrial.Kind.Tile, mat = conc, scale = Vector2.one * 0.25f } : m.name.EndsWith("BridgeStone") ? new DetailTrial.Rule { kind = DetailTrial.Kind.Tile, mat = stone, scale = Vector2.one * 0.25f } : null;
            var m1 = DetailTrial.Remap(src, sm, R, out var ms1); var b = new PixelMeshBuilder(5); BridgeParts(b); var dm = new Mesh(); var dmats = b.KeepUsed(new[] { steel, iron, stone, conc, ivory }); b.WriteTo(dm);
            var m2 = DetailTrial.Remap(dm, dmats, m => m == stone || m == conc ? null : new DetailTrial.Rule { kind = DetailTrial.Kind.Strip, mat = m }, out var ms2); var all = ms1.Concat(ms2).Distinct().ToArray(); var subs = new List<Mesh>();
            foreach (var a in all) { var c = new List<CombineInstance>(); for (int i = 0; i < ms1.Length; i++) if (ms1[i] == a) c.Add(new CombineInstance { mesh = m1, subMeshIndex = i }); for (int i = 0; i < ms2.Length; i++) if (ms2[i] == a) c.Add(new CombineInstance { mesh = m2, subMeshIndex = i }); var q = new Mesh { indexFormat = IndexFormat.UInt32 }; q.CombineMeshes(c.ToArray(), true, false); subs.Add(q); }
            var mesh = DetailTrial.Save(Subs(subs.ToArray()), "RoadBridgePB_Mesh"); foreach (var z in All(scene).Where(x => x != null && x.name == NewBridge).ToList()) if (z != null) Object.DestroyImmediate(z.gameObject);
            var r = Put(t.parent, NewBridge, mesh, all); /* 前の橋のとなり（町のまとまりの中）に置く：点検は、町のまとまりの中の、見えている橋を測る */ r.transform.SetPositionAndRotation(t.position, t.rotation); var lights = Object.FindObjectsByType<LampLights>(FindObjectsInactive.Include, FindObjectsSortMode.None).SelectMany(l => l.halos).Where(h => h != null).ToHashSet();
            foreach (Transform c in t) { var k = Object.Instantiate(c.gameObject, r.transform); k.name = c.name; k.transform.SetPositionAndRotation(c.position, c.rotation); foreach (var (x, y) in c.GetComponentsInChildren<Renderer>(true).Zip(k.GetComponentsInChildren<Renderer>(true), (x, y) => (x, y))) if (lights.Contains(x)) halos.Add(y); }
            int ot = src.triangles.Length / 3; Drop(new[] { t }); r.gameObject.SetActive(true); CleanGlows(); Dan2Stadium.AddHalos(halos); return $"車道の橋：三角形 {mesh.triangles.Length / 3}（橋の処理の形 {ot}）";
        }
        /// <summary>橋の細部：欄干の柱の足と頭・手すりの継ぎ手、吊り材の上下の留め金、アーチの継ぎ目の板とボルト、橋げたの縦の板・水切り・下の縁、排水の口、伸縮の継ぎ目の金物、橋脚の頭、親柱の足・笠石・無地の銘板。位置は SeasideBridges と同じ式。</summary>
        static void BridgeParts(PixelMeshBuilder b)
        {
            const int S = 0, I = 1, T = 2, K = 3, V = 4; SeasideBridges.Prepare(); var (C0, D, L, hw) = SeasideBridges.RoadBridge; var N = new Vector2(-D.y, D.x); Vector3 D3 = new Vector3(D.x, 0, D.y), N3 = new Vector3(N.x, 0, N.y), up = Vector3.up; float rh = SeasidePlan.Shape.roads[SeasidePlan.BridgeRoad].HalfLane, dw = SeasideBridges.DeckWalk, dr = SeasideBridges.DeckRoad, under = -0.27f;
            Vector3 Pt(float s, float off, float dy) { var q = C0 + D * s + N * off; return new Vector3(q.x, SeasidePlan.Hr(q.x, q.y) + dy, q.y); }
            void Q(int sub, Vector3 a, Vector3 c, Vector3 e, Vector3 g, Vector3 n, float u0 = 0, float v0 = 0) { float w = (c - a).magnitude, h = (g - a).magnitude; b.AddQuadFacing(sub, a, c, e, g, new Vector2(u0, v0), new Vector2(u0 + w, v0), new Vector2(u0 + w, v0 + h), new Vector2(u0, v0 + h), n); }
            void Box(int sub, Vector3 c, float hd, float hn, float y0, float y1, string omit = "")
            { // 面の名前：t 上・b 下・d/D 長さの向きの −/＋・n/N 横の向きの −/＋
                Vector3 A(float a, float n, float y) => c + D3 * a + N3 * n + up * y;
                foreach (var (sg, k) in new[] { (-1f, 'd'), (1f, 'D') }) if (!omit.Contains(k)) Q(sub, A(sg * hd, -hn, y0), A(sg * hd, hn, y0), A(sg * hd, hn, y1), A(sg * hd, -hn, y1), D3 * sg, 0, y0);
                foreach (var (sg, k) in new[] { (-1f, 'n'), (1f, 'N') }) if (!omit.Contains(k)) Q(sub, A(-hd, sg * hn, y0), A(hd, sg * hn, y0), A(hd, sg * hn, y1), A(-hd, sg * hn, y1), N3 * sg, 0, y0);
                if (!omit.Contains('t')) Q(sub, A(-hd, -hn, y1), A(hd, -hn, y1), A(hd, hn, y1), A(-hd, hn, y1), up); if (!omit.Contains('b')) Q(sub, A(-hd, -hn, y0), A(hd, -hn, y0), A(hd, hn, y0), A(-hd, hn, y0), -up);
            }
            float rA = -L + 0.35f, rB = L - 0.35f, Ls = L - 0.22f; float ArchY(float s, float off) => Pt(s, off, dw).y + 0.05f + 2f * (1 - (s / Ls) * (s / Ls)); int np = Mathf.Max(2, Mathf.RoundToInt((rB - rA) / 0.7f));
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = sg * (hw - 0.03f), ao = sg * (rh + 0.045f); string outer = sg > 0 ? "n" : "N"; // outer：橋の内の側の面（隠れる）
                for (int i = 0; i <= np; i++)
                {
                    float s = Mathf.Lerp(rA, rB, i / (float)np); var f = Pt(s, off, dw); Box(S, f, 0.026f, 0.026f, 0f, 0.022f, "b"); Box(S, f, 0.021f, 0.027f, 0.236f, 0.285f, "b"); // 柱の足、手すりの受け
                    if (i % 2 == 0 && i < np) { float q = Mathf.Lerp(rA, rB, (i + 0.5f) / np); Box(I, Pt(q, off, dw), 0.022f, 0.0225f, 0.2495f, 0.2805f, "b"); } // 手すりの継ぎ手
                    if (i % 2 == 1) Box(S, Pt(s, sg * (hw + 0.012f), 0), 0.009f, 0.0125f, under + 0.022f, dw - 0.032f, "tb" + outer); // 橋げたの縦の板
                }
                const int Seg = 12; foreach (var (y0, y1, w) in new[] { (dw - 0.034f, dw - 0.004f, 0.034f), (under - 0.004f, under + 0.022f, 0.028f) }) for (int i = 0; i < Seg; i++) // 床の縁の水切り・橋げたの下の縁
                    {
                        float s0 = Mathf.Lerp(-L, L, i / (float)Seg), s1 = Mathf.Lerp(-L, L, (i + 1f) / Seg); Vector3 a = Pt(s0, sg * (hw + w), 0), c = Pt(s1, sg * (hw + w), 0), a2 = Pt(s0, sg * (hw - 0.002f), 0), c2 = Pt(s1, sg * (hw - 0.002f), 0); Q(S, a + up * y0, c + up * y0, c + up * y1, a + up * y1, N3 * sg); Q(S, a2 + up * y1, c2 + up * y1, c + up * y1, a + up * y1, up);
                    }
                for (int k = 1; k <= 7; k++) { float s = -Ls + 2 * Ls * k / 8f; var f = Pt(s, ao, dw); Box(I, f, 0.030f, 0.020f, 0f, 0.030f, "b"); float y = ArchY(s, ao) - f.y - 0.0475f; Box(I, f, 0.020f, 0.017f, y - 0.055f, y + 0.012f, "tb"); } // 吊り材の留め金
                foreach (float f in new[] { -0.75f, -0.25f, 0.25f, 0.75f })
                { // アーチの継ぎ目：太い板と、外と内のボルト
                    float s = f * Ls, e = 0.045f; Vector3 A(float q) { var p = Pt(q, ao, 0); return new Vector3(p.x, ArchY(q, ao), p.z); } var c = A(s); var tn = (A(s + 0.02f) - A(s - 0.02f)).normalized; var un = Vector3.Cross(tn, N3).normalized; if (un.y < 0) un = -un; Vector3 X(float a, float n, float u) => c + tn * a + N3 * n + un * u; const float hn = 0.0405f, hu = 0.0505f;
                    foreach (float g in new[] { -1f, 1f }) { Q(I, X(-e, g * hn, -hu), X(e, g * hn, -hu), X(e, g * hn, hu), X(-e, g * hn, hu), N3 * g); Q(I, X(-e, -hn, g * hu), X(e, -hn, g * hu), X(e, hn, g * hu), X(-e, hn, g * hu), un * g); Q(I, X(g * e, -hn, -hu), X(g * e, hn, -hu), X(g * e, hn, hu), X(g * e, -hn, hu), tn * g); foreach (float h in new[] { -0.024f, 0.024f }) { const float r = 0.0075f; float n1 = g * (hn + 0.006f); Q(S, X(h - r, n1, -r), X(h + r, n1, -r), X(h + r, n1, r), X(h - r, n1, r), N3 * g); Q(S, X(h - r, g * hn, r), X(h + r, g * hn, r), X(h + r, n1, r), X(h - r, n1, r), un); } }
                }
                foreach (float f in new[] { -0.62f, 0.0f, 0.62f }) { float s = f * L + 0.18f; Box(I, Pt(s, sg * (hw + 0.03f), 0), 0.022f, 0.045f, -0.125f, -0.085f, outer); Vector3 g = Pt(s, sg * (rh - 0.035f), dr + 0.004f), h = Pt(s + 0.09f, sg * (rh - 0.035f), dr + 0.004f); for (int k = 0; k < 3; k++) { var o = N3 * sg * (k * 0.018f - 0.018f); Q(I, g + o - N3 * 0.006f, h + o - N3 * 0.006f, h + o + N3 * 0.006f, g + o + N3 * 0.006f, up); } } // 橋げたの外の、水の出口と、車道の端の格子
                foreach (float se in new[] { -1f, 1f })
                { // 伸縮の継ぎ目の金物（車道・縁石と歩道）と、親柱
                    float s = se * (L - 0.06f), cb = rh + TownLayoutBase.Curb; foreach (var (o0, o1, dy) in new[] { (-rh, rh, dr), (rh, cb, dw), (cb, hw - 0.05f, dw) }.Where(x => sg > 0 || x.Item3 != dr)) foreach (float q in new[] { -0.016f, 0.016f }) { Vector3 A(float a, float o) => Pt(s + a, sg * o, dy + 0.002f); Q(I, A(q - 0.0125f, o0), A(q - 0.0125f, o1), A(q + 0.0125f, o1), A(q + 0.0125f, o0), up); }
                    var p = Pt(se * (L - 0.23f), sg * (hw + 0.06f), dw); Box(T, p, 0.158f, 0.158f, -0.10f, 0.075f, "b"); Box(T, p, 0.162f, 0.162f, 0.445f, 0.504f); Box(I, p + D3 * se * 0.141f, 0.006f, 0.085f, 0.17f, 0.37f, se > 0 ? "d" : "D"); Box(V, p + D3 * se * 0.147f, 0.004f, 0.074f, 0.182f, 0.358f, se > 0 ? "d" : "D");
                }
            }
            { // 橋脚の頭（水切りの形のまま、一回り大きい石の帯）
                var E = SeasidePlan.E; var (sc, _, _, _, _) = E.Nearest(C0.x, C0.y); var (cx, cz) = E.PointAt(sc); var (rx, rz) = E.DirAt(sc); Vector3 al = new Vector3((float)rx, 0, (float)rz), ac = new Vector3(-(float)rz, 0, (float)rx), c = new Vector3((float)cx, 0, (float)cz); float hl = SeasideBridges.PierHalfAlong(al) + 0.03f, ht = 0.16f, tip = ht * 1.4f, y1 = Pt(0, 0, under).y - 0.012f, y0 = y1 - 0.10f;
                var pl = new[] { c - al * hl, c - al * (hl - tip) - ac * ht, c + al * (hl - tip) - ac * ht, c + al * hl, c + al * (hl - tip) + ac * ht, c - al * (hl - tip) + ac * ht }; for (int i = 0; i < 6; i++) { Vector3 a = pl[i], g = pl[(i + 1) % 6]; var n = Vector3.Cross(up, g - a).normalized; if (Vector3.Dot(n, (a + g) * 0.5f - c) < 0) n = -n; Q(K, a + up * y0, g + up * y0, g + up * y1, a + up * y1, n, i * 0.37f, 0); }
            }
        }

        // ================= 置く =================
        public static string InChain(UnityEngine.SceneManagement.Scene scene) => string.Join("\n", GatesInChain(scene), ForestInChain(scene), FenceInChain(scene), LightsInChain(scene), BridgeInChain(scene), BridgeVersions(scene), RemoveOldSchoolGate(scene));
        [MenuItem("PixelCity/海辺の町（段2）/描き込み：門・競技場の柵・照明塔・森の門・車道の橋を置く（12-24。今の SeasideTown に）")] static void M() => Debug.Log("[PixelCity] " + Apply());
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare(); var scene = EditorSceneManager.GetActiveScene(); if (scene.path != SeasideBuilder.ScenePath) throw new InvalidOperationException("SeasideTown を開いてから: " + scene.path);
            string log = InChain(scene); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); return log;
        }

        // ---- 車道の橋の版（2026-12-24 描き込み その4。キー「/」：今 → B1 下路式アーチ → B2 桁橋。はじめは B1）----
        const string BridgeRoot = "車道の橋の版（今・B1・B2。キー /）", LampName = "橋の親柱の灯り（車道の橋）", FoamName = "橋脚の下流の白い泡（車道の橋）"; public static readonly string[] BridgeLabels = { "今の橋（その3の版）", "B1 下路式アーチ", "B2 桁橋" }; const float NearM = 70f;
        static string BridgeName(int i) => "車道の橋：" + BridgeLabels[i];
        /// <summary>形は Pipeline/blender/road_bridge/road_bridge.py（橋の長さの向き・横・道の面からの高さ）。ここで、橋の位置と向きへ置き、道の計画の高さ（反りと横の傾き）を足す。床・縁石・歩道・水面の影は、今の橋の形から。</summary>
        public static string BridgeVersions(UnityEngine.SceneManagement.Scene scene)
        {
            Clear(scene, BridgeRoot); var all = All(scene); Drop(all.Where(t => t.name == BridgeName(1) || t.name == BridgeName(2) || t.name == FoamName)); var cur = All(scene).FirstOrDefault(t => t.name == NewBridge); if (cur == null) return "車道の橋の版：今の橋がないので、置かない";
            // 親柱の灯りは、どの版でも同じ位置なので、外へ出して、いつも出す
            var lamp = all.FirstOrDefault(t => t != null && t.name == LampName); if (cur.childCount > 0) { if (lamp != null) Drop(new[] { lamp }); lamp = DetailTrial.Child(cur.parent, LampName).transform; lamp.SetPositionAndRotation(cur.position, cur.rotation); foreach (var c in cur.Cast<Transform>().ToList()) c.SetParent(lamp, true); CleanGlows(); }
            var src = cur.GetComponent<MeshFilter>().sharedMesh; var sm = cur.GetComponent<MeshRenderer>().sharedMaterials; Material kit = Kit("RoadBridge4"), stone = sm.First(m => m.name == "M_PBT_RoadBridgeStone"), conc = sm.First(m => m.name == "M_PBT_RoadBridgeConcrete"); var shows = new List<List<GameObject>> { new List<GameObject> { cur.gameObject } }; var log = new List<string>();
            foreach (var (i, key, front) in new[] { (1, "B1", 12.20f), (2, "B2", 12.20f) })
            {
                var parts = new List<(Mesh m, Material mat)> { (Bend(key + "_Steel", cur, null), kit), (Merge(C(Bend(key + "_Stone", cur, stone), Matrix4x4.identity), C(Pitching(cur, stone, front), Matrix4x4.identity)), stone), (Bend(key + "_Conc", cur, conc), conc) };
                for (int k = 0; k < sm.Length; k++) { string n = sm[k].name; bool rail = i == 2 && n == "M_PBT_RoadBridgeRailing"; if (n is "M_C3_Road" or "M_C3_Curb" or "M_C3_Sidewalk" || n.Contains("BridgeShadow") || rail) { var q = new Mesh(); q.CombineMeshes(new[] { new CombineInstance { mesh = src, subMeshIndex = k } }, true, false); parts.Add((rail ? RailTo(q, cur) : q, sm[k])); } }
                var mesh = DetailTrial.Save(Subs(parts.Select(x => x.m).ToArray()), $"RoadBridge4_{key}_Mesh"); var r = Put(cur.parent, BridgeName(i), mesh, parts.Select(x => x.mat).ToArray()); r.transform.SetPositionAndRotation(cur.position, cur.rotation);
                var nm = DetailTrial.Save(Bend(key + "_Near", cur, null), $"RoadBridge4_{key}_Near_Mesh"); var nr = Put(r.transform, "車道の橋の細部（近くだけ）", nm, kit); nr.shadowCastingMode = ShadowCastingMode.Off; NearOnly(r.gameObject, NearM, new Renderer[] { r }, nr); shows.Add(new List<GameObject> { r.gameObject }); log.Add($"{key} 三角形 {mesh.triangles.Length / 3 + nm.triangles.Length / 3}（遠く {mesh.triangles.Length / 3}）");
            }
            var foam = SplitFoam(scene, cur.parent, log); if (foam != null) { shows[0].Add(foam); shows[2].Add(foam); }
            var kv = Keys(scene, BridgeRoot, "車道の橋", Key.Slash, "/", 222); kv.versions = BridgeLabels.Select((l, i) => V(l, shows[i])).ToArray(); kv.Set(1); EditorUtility.SetDirty(kv); return "車道の橋の版：" + string.Join("、", log);
        }
        /// <summary>原型（m を 0.25 倍した、まっすぐな形）を、橋の位置・向き・道の高さに合わせる。tile：石・コンクリートの材質なら、まっすぐな形の面の向きから、UV を付ける。</summary>
        static Mesh Bend(string file, Transform t, Material tile)
        {
            SeasideBridges.Prepare(); var (c, d, _, _) = SeasideBridges.RoadBridge; var nn = new Vector2(-d.y, d.x); var m = Object.Instantiate(P(file)); var v = m.vertices; var n = m.normals; var uv = m.uv; float tu = tile == null ? 1 : tile.GetTexture("_BaseMap").width / 256f;
            for (int i = 0; i < v.Length; i++)
            {
                var p = v[i]; if (tile != null) { float ax = Mathf.Abs(n[i].x), ay = Mathf.Abs(n[i].y), az = Mathf.Abs(n[i].z); uv[i] = (ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax > az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / tu; }
                var g = c + d * p.x + nn * p.z; v[i] = t.InverseTransformPoint(new Vector3(g.x, RoadY(p.x, p.z) + p.y, g.y)); n[i] = t.InverseTransformDirection(new Vector3(d.x * n[i].x + nn.x * n[i].z, n[i].y, d.y * n[i].x + nn.y * n[i].z));
            }
            m.vertices = v; m.normals = n; m.uv = uv; m.RecalculateBounds(); return m;
        }
        /// <summary>道の計画の高さ（橋の長さの向き s、横 o。マス）。橋の幅の外は、幅の端の高さ。</summary>
        static float RoadY(float s, float o) { var (c, d, _, _) = SeasideBridges.RoadBridge; var q = c + d * s + new Vector2(-d.y, d.x) * Mathf.Clamp(o, -1.4f, 1.4f); return SeasidePlan.Hr(q.x, q.y); }
        /// <summary>橋の下の土手の、石張り（護岸のふちから、橋台の前まで。地面の 5cm 上）。</summary>
        static Mesh Pitching(Transform t, Material tile, float front)
        {
            var (c, d, _, _) = SeasideBridges.RoadBridge; var nn = new Vector2(-d.y, d.x); float tu = tile.GetTexture("_BaseMap").width / 256f; var b = new PixelMeshBuilder(1); const int No = 6;
            Vector3 A(float s, float o, float up) { var q = c + (d * s + nn * o) * U; return t.InverseTransformPoint(new Vector3(q.x, SeasidePlan.Hg(q.x, q.y) + up * U, q.y)); }
            void Q(float s0, float o0, float s1, float o1, bool skirt) { Vector3 a = A(s0, o0, 0.05f), e = A(s1, o0, 0.05f), f = A(s1, o1, 0.05f), g = A(s0, o1, 0.05f); if (skirt) { e = A(s1, o1, 0.05f); f = A(s1, o1, -0.25f); g = A(s0, o0, -0.25f); } Vector2 W(float s, float o) => new Vector2(s, o) * U / tu; var k = Vector3.Cross(new Vector3(d.x, 0, d.y) * (s1 - s0) + new Vector3(nn.x, 0, nn.y) * (o1 - o0), Vector3.up).normalized; if (skirt && Vector3.Dot(t.TransformPoint(a) - new Vector3(c.x, 0, c.y) - new Vector3(d.x, 0, d.y) * (Mathf.Sign(s0) * (front + 8f) * 0.5f * U), k) < 0) k = -k; if (skirt) b.AddQuadFacing(0, a, e, f, g, W(s0 + o0, 0), W(s1 + o1, 0), W(s1 + o1, 0.3f), W(s0 + o0, 0.3f), k); else b.AddQuadFacing(0, a, e, f, g, W(s0, o0), W(s1, o0), W(s1, o1), W(s0, o1), Vector3.up); }
            foreach (float sg in new[] { -1f, 1f })
            {
                float near = 7.9f; int ns = Mathf.CeilToInt((front + 0.1f - near) / 1.1f); float S(int i) => sg * Mathf.Lerp(near, front + 0.1f, i / (float)ns); float O(int j) => Mathf.Lerp(-6.4f, 6.4f, j / (float)No);
                for (int i = 0; i < ns; i++) { for (int j = 0; j < No; j++) Q(S(i), O(j), S(i + 1), O(j + 1), false); Q(S(i), -6.4f, S(i + 1), -6.4f, true); Q(S(i), 6.4f, S(i + 1), 6.4f, true); } for (int j = 0; j < No; j++) Q(S(0), O(j), S(0), O(j + 1), true);
            }
            var m = new Mesh(); b.WriteTo(m); return m;
        }
        /// <summary>B2 の高欄：今の欄干の絵 13枚のうち、中央の 9枚を、地覆の上（橋の中心から 5.96m）へ、橋の長さ（胸壁の間）に合わせて移す。</summary>
        static Mesh RailTo(Mesh q, Transform t)
        {
            var (c, d, l, hw) = SeasideBridges.RoadBridge; var nn = new Vector2(-d.y, d.x); var v = q.vertices; var tr = q.triangles; float half = l - 0.35f, k = 13.38f * U / (half * 9 / 13f), dn = 5.96f * U - (hw - 0.02f); var keep = new List<int>(); (float s, float o) So(Vector3 p) { var w = t.TransformPoint(p); var g = new Vector2(w.x, w.z) - c; return (Vector2.Dot(g, d), Vector2.Dot(g, nn)); }
            for (int i = 0; i < tr.Length; i += 3) { float m = (So(v[tr[i]]).s + So(v[tr[i + 1]]).s + So(v[tr[i + 2]]).s) / 3; if (Mathf.Abs(m) < half * 9 / 13f) keep.AddRange(new[] { tr[i], tr[i + 1], tr[i + 2] }); }
            var nv = v.Select(p => { var (s, o) = So(p); float up = t.TransformPoint(p).y - RoadY(s, o), s1 = s * k, o1 = o + Mathf.Sign(o) * dn; var g = c + d * s1 + nn * o1; return t.InverseTransformPoint(new Vector3(g.x, RoadY(s1, o1) + up, g.y)); }).ToArray(); q.triangles = keep.ToArray(); q.vertices = nv; var one = new Mesh(); one.CombineMeshes(new[] { new CombineInstance { mesh = q } }, true, false); one.Optimize(); return one;
        }
        /// <summary>川の白い水のうち、橋脚の下流の泡（18枚の三角形）を、別の物に分ける（川の中に橋脚のない B1 では、消すため）。もう分けてあれば、前に分けた形を使う。</summary>
        static GameObject SplitFoam(UnityEngine.SceneManagement.Scene scene, Transform parent, List<string> log)
        {
            var o = All(scene).FirstOrDefault(t => t.name.StartsWith("白い水と泡（滝の段の下")); if (o == null) { log.Add("橋脚の泡：川の白い水がない"); return null; } var f = o.GetComponent<MeshFilter>(); var src = AssetDatabase.LoadAllAssetsAtPath($"{PixelAssetUtil.ModelFolder}/Seaside/RiverFoam_Mesh.asset").OfType<Mesh>().FirstOrDefault() ?? f.sharedMesh; var c = SeasideBridges.RoadBridge.c; Mesh Part(bool pier) { var m = Object.Instantiate(src); var v = m.vertices; var tr = m.triangles; var l = new List<int>(); for (int i = 0; i < tr.Length; i += 3) { var w = o.TransformPoint((v[tr[i]] + v[tr[i + 1]] + v[tr[i + 2]]) / 3); if ((new Vector2(w.x, w.z) - c).magnitude < 8f == pier) l.AddRange(new[] { tr[i], tr[i + 1], tr[i + 2] }); } m.triangles = l.ToArray(); return m; }
            Mesh fall = Part(false), pf = Part(true); if (pf.triangles.Length == 0) { log.Add("橋脚の泡：見つからない"); return null; } int np = pf.triangles.Length / 3, nf = fall.triangles.Length / 3; f.sharedMesh = DetailTrial.Save(fall, "RiverFoamFall_Mesh"); var r0 = o.GetComponent<MeshRenderer>(); var r = Put(parent, FoamName, DetailTrial.Save(pf, "RiverFoamPier_Mesh"), r0.sharedMaterials); r.transform.SetPositionAndRotation(o.position, o.rotation); r.shadowCastingMode = r0.shadowCastingMode; r.receiveShadows = r0.receiveShadows;
            var rf = Object.FindFirstObjectByType<RiverFlow>(FindObjectsInactive.Include); rf.parts = rf.parts.Where(p => p.renderer != null).Append(new RiverFlow.Part { renderer = r, speed = rf.parts.First(p => p.renderer == r0).speed }).ToArray(); EditorUtility.SetDirty(rf); log.Add($"橋脚の泡 {np}（滝の白い水 {nf}）"); return r.gameObject;
        }

        // ================= 点検 =================
        /// <summary>森の門：版の中身・通れる幅（半分 2.76m。前の門と同じ）・上の材の下 2.1m・足が地面の下・三角形 1,500まで。</summary>
        static void ForestRows(Transform root, List<(string name, int n, string note)> rows)
        {
            var kv = root == null ? null : root.GetComponent<KeyVersions>(); int bad = kv == null || kv.versions.Length != ForestLabels.Length || kv.versions.Any(v => v.show.Length != 1 || v.show[0] == null) ? 1 : 0; rows.Add(("描き込み：森の門の版の切り替え（コンマのキー）の中身がない", bad, kv == null ? "" : "今は「" + kv.Label + "」")); if (bad > 0) return; var note = new List<string>(); int n = 0;
            for (int i = 1; i < 4; i++)
            {
                var g = kv.versions[i].show[0].transform; var m = g.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var use = Enumerable.Range(0, m.subMeshCount).Where(s => s < 2).SelectMany(s => m.GetTriangles(s)).Distinct().Select(k => v[k]).ToList(); double clear = use.Where(p => p.y < 2.1f * U).Min(p => Mathf.Abs(p.z)) / U, under = use.Where(p => p.y > 2.1f * U && Mathf.Abs(p.z) < 0.6f).Select(p => p.y).DefaultIfEmpty(9 * U).Min() / U; int tri = m.triangles.Length / 3;
                // 足：0.6m のますごとの、いちばん低い点が、地面より下（その点から 45cm の中に、地面より下の点がある）
                int fl = 0; foreach (var c in use.GroupBy(p => (Mathf.FloorToInt(p.x / 0.15f), Mathf.FloorToInt(p.z / 0.15f)))) { var lo = c.OrderBy(p => p.y).First(); var w = g.TransformPoint(lo); float h = SeasidePlan.Hg(w.x, w.z); if (lo.y < 0.25f * U && w.y > h + 0.002f && !use.Any(p => { if (new Vector2(p.x - lo.x, p.z - lo.z).magnitude > 0.45f * U) return false; var q = g.TransformPoint(p); return q.y < SeasidePlan.Hg(q.x, q.z); })) fl++; }
                bool ok = clear > 2.759 && under > 2.1 && fl == 0 && tri <= 1500; if (!ok) n++; note.Add($"{ForestLabels[i].Split(' ')[0]}：通れる幅の半分 {clear:F3}・上の材の下 {(under > 8 ? "なし" : under.ToString("F2"))}・浮いた足 {fl}・三角形 {tri}");
            }
            rows.Add(("描き込み：森の門の M1〜M3 で、通れる幅・上の材の下 2.1m・足・三角形 1500 と合わない物", n, string.Join("、", note)));
        }
        /// <summary>車道の橋の B1・B2：版の中身・三角形・車道の上の空き 4.7m（歩道は 2.5m）・桁の下と水面の空き・床が今の橋と同じ・橋脚と橋台の足。下から上・上から下への光線で、実物の形を測る。</summary>
        static void BridgeRows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var kv = Root(scene, BridgeRoot)?.GetComponent<KeyVersions>(); int bad = kv == null || kv.versions.Length != 3 || kv.versions.Any(v => v.show.Length == 0 || v.show.Any(g => g == null)) || kv.versions[1].show.Any(g => g.name == FoamName) || !kv.versions[2].show.Any(g => g.name == FoamName) || All(scene).All(t => t.name != LampName || !t.gameObject.activeInHierarchy) ? 1 : 0;
            rows.Add(("描き込み：車道の橋の版の切り替え（スラッシュのキー）の中身・親柱の灯り・橋脚の泡がない", bad, kv == null ? "" : "今は「" + kv.Label + "」")); if (bad > 0) return; SeasideBridges.Prepare(); var (c, d, l, _) = SeasideBridges.RoadBridge; var nn = new Vector2(-d.y, d.x); var E = SeasidePlan.E; int n = 0; var note = new List<string>(); var tmp = new GameObject("tmp 橋の点検"); var mc = tmp.AddComponent<MeshCollider>(); var qh = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var g = kv.versions[i].show[0]; var m = g.GetComponent<MeshFilter>().sharedMesh; var mats = g.GetComponent<MeshRenderer>().sharedMaterials; var near = g.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.gameObject != g && f.name.StartsWith("車道の橋の細部")); int tri = m.triangles.Length / 3 + (near == null ? 0 : near.sharedMesh.triangles.Length / 3);
                    // 水面の影の板を除いた形で測る
                    var solid = new Mesh { indexFormat = IndexFormat.UInt32 }; solid.CombineMeshes(Enumerable.Range(0, m.subMeshCount).Where(k => !mats[k].name.Contains("BridgeShadow")).Select(k => new CombineInstance { mesh = m, subMeshIndex = k }).ToArray(), true, false); tmp.transform.SetPositionAndRotation(g.transform.position, g.transform.rotation); mc.sharedMesh = solid; Physics.SyncTransforms();
                    float Up(float s, float o, float from) { var q = c + (d * s + nn * o) * U; return mc.Raycast(new Ray(new Vector3(q.x, from, q.y), Vector3.up), out var h, 20f) ? h.distance / U : 99f; }
                    float lane = 99, walk = 99, water = 99; for (float s = -19f; s <= 19f; s += 0.25f) { foreach (float o in new[] { -3.4f, -2.6f, -1.75f, -0.9f, 0f, 0.9f, 1.75f, 2.6f, 3.4f }) lane = Mathf.Min(lane, Up(s, o, RoadY(s * U, o * U) + SeasideBridges.DeckRoad + 0.02f) + 0.02f / U); foreach (float o in new[] { -5.3f, -4.7f, -4.1f, 4.1f, 4.7f, 5.3f }) if (Mathf.Abs(s) < 17.6f) walk = Mathf.Min(walk, Up(s, o, RoadY(s * U, o * U) + SeasideBridges.DeckWalk + 0.02f) + 0.02f / U); }
                    for (float s = -6.4f; s <= 6.0f; s += 0.4f) for (float o = -6.4f; o <= 6.4f; o += 0.4f) { if (Mathf.Abs(s) < 1.1f) continue; var q = c + (d * s + nn * o) * U; var (rs, off, _, _, _) = E.Nearest(q.x, q.y); var (w, half) = E.At(rs); if (Mathf.Abs((float)off) > half) continue; water = Mathf.Min(water, Up(s, o, SeasidePlan.UY(w) + 0.02f) + 0.02f / U); }
                    // 足：石とコンクリートのいちばん低い所が、その位置の地面（川底）より下
                    float foot = 0; if (i > 0) { var lows = Enumerable.Range(0, m.subMeshCount).Where(k => mats[k].name.EndsWith("BridgeStone") || mats[k].name.EndsWith("BridgeConcrete")).SelectMany(k => m.GetTriangles(k)).Distinct().Select(k => g.transform.TransformPoint(_v(m)[k])).Where(p => p.y < RoadY(0, 0) - 4.3f * U).ToList(); foot = lows.Count == 0 ? 9 : lows.Max(p => p.y - SeasidePlan.Hg(p.x, p.z)) / U; }
                    int limit = i == 1 ? 9000 : i == 2 ? 7000 : 99999; bool ok = i == 0 || lane >= 4.7f && walk >= 2.5f && tri <= limit && foot < 0; if (!ok) n++; note.Add($"{(i == 0 ? "今" : "B" + i)}：車道の上の空き {lane:F2}m・歩道の上 {(walk > 90 ? "なし" : walk.ToString("F2") + "m")}・桁の下と水面 {water:F2}m・足 {foot:F2}m・三角形 {tri}");
                }
            }
            finally { Physics.queriesHitBackfaces = qh; Object.DestroyImmediate(tmp); }
            rows.Add(("描き込み：車道の橋の B1・B2 で、車道の上 4.7m・歩道の上 2.5m・橋台と橋脚の足・三角形（B1 9000・B2 7000）と合わない物", n, string.Join("、", note)));
        }
        static Mesh _vm; static Vector3[] _vv; static Vector3[] _v(Mesh m) { if (_vm != m) { _vm = m; _vv = m.vertices; } return _vv; }
        public static void Rows(UnityEngine.SceneManagement.Scene scene, List<(string name, int n, string note)> rows)
        {
            var all = All(scene); var tg = Root(scene, GateRoot); var tf = Root(scene, ForestRoot); var defs = Gates(); int bad = 0; var note = new List<string>();
            var left = all.Where(t => t.name == OldSchoolGate || t.name == Dan2Stadium.FenceName || t.name.StartsWith("森の入口の木の門") || t.name == OldBridge || defs.Any(d => t.name.StartsWith(d.old)) || t.parent == null && Retired.Any(t.name.StartsWith) || t.name == TowerName && (t.parent == null || t.parent.name != LightRoot)).Select(t => t.name).Distinct().ToList();
            rows.Add(("描き込み：外した物（前の門・前の柵・前の照明・前の橋・古い校門・切り替え）が残っている", left.Count, string.Join("・", left)));
            foreach (var d in defs)
            {
                var g = tg == null ? null : tg.Find("門：" + d.label); if (g == null) { bad++; note.Add(d.label + "：ない"); continue; }
                var v = g.GetComponent<MeshFilter>().sharedMesh.vertices; double clear = v.Where(p => p.y < 0.52f).Min(p => Mathf.Abs(p.z)) / U, over = v.Where(p => p.y > 0.54f && Mathf.Abs(p.z) < d.clear * U - 0.16f).Select(p => p.y).DefaultIfEmpty(9).Min() / U, foot = v.Min(p => p.y) / U;
                double outer = v.Where(p => p.y < 0.2f && p.x > -0.028f && p.x < 0f && p.z < 0 != (d.stem != "NorthGate" ? false : true)).Max(p => Mathf.Abs(p.z)) / U; // 扉のない側
                bool ok = clear > d.clear - 0.0011 && over > 2.1 && foot < 0 && Math.Abs(outer - d.outer) < 0.011 && (g.position - d.pos).magnitude < 1e-3f; if (!ok) bad++; note.Add($"{d.label}：通れる幅の半分 {clear:F3}・上の材の下 {over:F2}・柵の端まで {(d.outer - outer) * 100:F1}cm・三角形 {g.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}");
            }
            rows.Add(("描き込み：学校と競技場の門 4つで、位置・通れる幅・上の材の下 2.1m・足・柵の端と合わない物", bad, string.Join("、", note)));
            ForestRows(tf, rows);
            var tl = Root(scene, LightRoot); int tb = tl == null ? 4 : Math.Abs(tl.childCount - 4); if (tl != null) foreach (Transform b in tl) if (b.Find("光の輪") == null || b.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds.max.y > 5.37f || Vector3.Dot(b.right, (new Vector3(Dan2Stadium.C.x, b.position.y, Dan2Stadium.C.y) - b.position).normalized) < 0.999f) tb++;
            rows.Add(("描き込み：照明塔 4つの、数・向き（走路の中心へ）・高さ・光の輪が合わない", tb, "")); var nb = all.FirstOrDefault(t => t.name == NewBridge); rows.Add(("描き込み：車道の橋の描き込みの版がない", nb != null ? 0 : 1, nb == null ? "" : $"三角形 {nb.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}")); BridgeRows(scene, rows);
        }
    }
}
