using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 塊C：明かりのある設備の光の輪を、開いているシーンに置く（シーンの子「設備の光」、部品 PropGlows）。
    /// 光る面は、Prefab のメッシュの「光る物のマテリアル」の面を、向きとつながりでまとめて見つける（面ごとに1つの光の板）。
    /// | 物 | マテリアル | 光の輪 | 地面の明かり | 本物の光源 |
    /// | 自動販売機 | M_SignVendingD（前面） | 白っぽい四角（面の 1.5倍） | 前に白っぽく | ★あり |
    /// | 信号機 | M_Lamp(Green|Yellow|Red)(On|Off) | 点いている色の丸（カメラを向く） | なし | なし |
    /// | バス停 | M_SignBusStop02（時刻表の板） | 白い四角 | なし | なし |
    /// | 店の看板 | M_Sign（Cafe・Bakery・Flowers・Books・Market） | 暖かい四角 | なし | なし |
    /// | 店の窓 | M_C3_ShopWindow… | 暖かい四角 | 窓の前の歩道まで暖かく（前回の G の候補を含める） | ★あり（店の窓の面ごと） |
    /// | 玄関の灯り | 住宅・アパート・工場の玄関（M_C3_Door）の扉の上に、小さな壁の灯り（形、灯具と同じ M_LampGlowD）を足す | 暖かい丸 | 玄関の前に小さく | なし |
    /// | 車のライト | 街の暮らしの動く車（実行中に付ける） | 前は白っぽく、後ろは赤 | 前の路面 | なし |
    /// </summary>
    public static class PropGlowsC3
    {
        public const string RootName = "設備の光";
        const string TexDir = "Assets/PixelCity/Art/Textures/LookTest";

        [MenuItem("PixelCity/街角の作り込み3/設備の光の輪を、開いているシーンに置く（塊C）")]
        public static void Menu() { Debug.Log("[PixelCity] " + Build(EditorSceneManager.GetActiveScene(), true)); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); }

        static Texture2D Pixel(string file, int n, System.Func<float, float, float> f)
        {
            Directory.CreateDirectory(TexDir);
            string tp = $"{TexDir}/{file}";
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    // 8段に丸め、段の境は 2×2 の点のずらしで混ぜる（街灯の光の輪と同じ）
                    float q = v * 8f; int lo = Mathf.FloorToInt(q); float frac = q - lo;
                    float bayer = ((x & 1) * 2 + (y & 1) * 3) % 4 / 4f + 0.125f;
                    float vv = Mathf.Clamp01((lo + (frac > bayer ? 1 : 0)) / 8f);
                    t.SetPixel(x, y, new Color(vv, vv, vv, 1f));
                }
            t.Apply(); File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp);
            var imp = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (imp != null && (imp.wrapMode != TextureWrapMode.Clamp)) { imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        }

        static Material Additive(string name, Texture2D tex)
        {
            string mp = $"Assets/PixelCity/Materials/LookTest/{name}.mat"; Directory.CreateDirectory(Path.GetDirectoryName(mp));
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
            UnityEditor.BaseShaderGUI.SetupMaterialBlendMode(m); // 2026-12-22（その8）：URP の検査が付ける値にそろえる（_SrcBlend 1→5。そろえないと、再生・保存のたびにファイルが書き換わる）
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>光る面のまとまり（ワールド座標）。center、外向きの法線、面の右、幅、高さ。</summary>
        public struct Face { public Vector3 c, n, right; public float w, h; }

        /// <summary>Renderer の submesh の面を、向き（0.1 に丸めた法線）と、頂点の位置のつながりでまとめる。小さすぎる物（minArea 未満）は除く。</summary>
        public static List<Face> Faces(MeshRenderer r, int sub, float minArea, bool horizontalOnly)
        {
            var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null;
            var res = new List<Face>(); if (mesh == null || sub >= mesh.subMeshCount) return res;
            var v = mesh.vertices; var tri = mesh.GetTriangles(sub);
            var M = r.transform.localToWorldMatrix;
            int nt = tri.Length / 3;
            var tn = new Vector3[nt]; var key = new Vector3Int[nt]; var area = new float[nt];
            for (int t = 0; t < nt; t++)
            {
                Vector3 a = M.MultiplyPoint3x4(v[tri[t * 3]]), b = M.MultiplyPoint3x4(v[tri[t * 3 + 1]]), c = M.MultiplyPoint3x4(v[tri[t * 3 + 2]]);
                var cr = Vector3.Cross(b - a, c - a); area[t] = cr.magnitude * 0.5f; tn[t] = cr.normalized;
                key[t] = new Vector3Int(Mathf.RoundToInt(tn[t].x * 10f), Mathf.RoundToInt(tn[t].y * 10f), Mathf.RoundToInt(tn[t].z * 10f));
            }
            // 頂点の位置で、三角形をつなぐ（同じ向きどうしだけ）
            var parent = Enumerable.Range(0, nt).ToArray();
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var byPos = new Dictionary<(Vector3Int, Vector3Int), int>();
            for (int t = 0; t < nt; t++)
                for (int k = 0; k < 3; k++)
                {
                    var p = M.MultiplyPoint3x4(v[tri[t * 3 + k]]);
                    var pk = (new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f)), key[t]);
                    if (byPos.TryGetValue(pk, out int o)) parent[Find(t)] = Find(o); else byPos[pk] = t;
                }
            foreach (var g in Enumerable.Range(0, nt).GroupBy(Find))
            {
                var ts = g.ToList(); float A = ts.Sum(t => area[t]); if (A < minArea) continue;
                var n = ts.Aggregate(Vector3.zero, (acc, t) => acc + tn[t] * area[t]).normalized;
                if (horizontalOnly && Mathf.Abs(n.y) > 0.5f) continue;
                var right = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                var up = Vector3.Cross(n, right).normalized;
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue; Vector3 any = Vector3.zero; float dsum = 0f; int cnt = 0;
                foreach (var t in ts)
                    for (int k = 0; k < 3; k++)
                    {
                        var p = M.MultiplyPoint3x4(v[tri[t * 3 + k]]);
                        float px = Vector3.Dot(p, right), py = Vector3.Dot(p, up);
                        x0 = Mathf.Min(x0, px); x1 = Mathf.Max(x1, px); y0 = Mathf.Min(y0, py); y1 = Mathf.Max(y1, py); dsum += Vector3.Dot(p, n); cnt++;
                    }
                float d = dsum / cnt;
                var c = right * ((x0 + x1) * 0.5f) + up * ((y0 + y1) * 0.5f) + n * d;
                res.Add(new Face { c = c, n = n, right = right, w = x1 - x0, h = y1 - y0 });
            }
            return res;
        }

        sealed class Ctx
        {
            public Transform root; public PropGlows comp; public Mesh quad;
            public Material rect, round, floorSide, floorRound;
            public List<Light> lights = new List<Light>(); public List<float> li = new List<float>(); public List<Renderer> fixtures = new List<Renderer>();
            public Dictionary<string, int> counts = new Dictionary<string, int>();
            public void Count(string k) => counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1;
        }

        static MeshRenderer Quad(Ctx x, string name, Material m)
        {
            var g = new GameObject(name); g.transform.SetParent(x.root, false);
            g.AddComponent<MeshFilter>().sharedMesh = x.quad;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <summary>面に重ねる四角い光の板（面の 1.5倍。板の外向き＝面の法線）。</summary>
        static void RectHalo(Ctx x, string kind, string label, Face f, Color col, float scale = 1.5f)
        {
            var r = Quad(x, $"{kind}（{label}）", x.rect);
            r.transform.position = f.c + f.n * 0.012f;
            r.transform.rotation = Quaternion.LookRotation(-f.n, Vector3.Cross(f.n, f.right));
            r.transform.localScale = new Vector3(f.w * scale, f.h * scale, 1f);
            x.comp.items.Add(new PropGlows.Item { kind = kind, halo = r, color = col, faceNormal = f.n });
        }

        static void RoundHalo(Ctx x, string kind, string label, Vector3 c, float size, Color col, Vector3 n, Renderer signal = null, int sub = -1)
        {
            var r = Quad(x, $"{kind}（{label}）", x.round);
            r.transform.position = c; r.transform.localScale = Vector3.one * size;
            x.comp.items.Add(new PropGlows.Item { kind = kind, halo = r, color = col, faceCamera = true, signal = signal, signalSubmesh = sub, faceNormal = n });
        }

        /// <summary>地面の明かり（水平の板）。side＝true は「面の側が明るく、外へ消える」絵、false は丸い絵。</summary>
        static void Floor(Ctx x, string kind, string label, Vector3 c, Vector3 outward, float w, float depth, Color col, bool side, float groundY)
        {
            var r = Quad(x, $"{kind}・地面（{label}）", side ? x.floorSide : x.floorRound);
            outward.y = 0f; outward.Normalize();
            r.transform.position = new Vector3(c.x, groundY + 0.012f, c.z) + outward * (depth * 0.5f);
            r.transform.rotation = Quaternion.LookRotation(Vector3.down, -outward); // 板の上（+Y）を面の側へ
            r.transform.localScale = new Vector3(w, depth, 1f);
            x.comp.items.Add(new PropGlows.Item { kind = kind, halo = r, color = col });
        }

        static void PointLight(Ctx x, string label, Vector3 p, Color col, float range, float intensity)
        {
            var g = new GameObject($"光源（{label}）"); g.transform.SetParent(x.root, false); g.transform.position = p;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = col; l.shadows = LightShadows.None;
            x.lights.Add(l); x.li.Add(intensity);
        }

        public static readonly Color VendCol = new Color(0.78f, 0.9f, 1f), WarmCol = new Color(1f, 0.74f, 0.44f), SignCol = new Color(1f, 0.86f, 0.62f),
            GreenCol = new Color(0.25f, 1f, 0.55f), YellowCol = new Color(1f, 0.78f, 0.2f), RedCol = new Color(1f, 0.22f, 0.15f);

        /// <summary>
        /// 開いているシーンの「設備」「建物」の Prefab から、光る面を探して置く。withLights：★本物の光源を付けるか（自動販売機・店の窓）。
        /// 前回の候補「店の窓の前の明かり（G）」は、この中の店の窓の地面の明かりに置き換え、元の物は消す。
        /// </summary>
        public static string Build(UnityEngine.SceneManagement.Scene scene, bool withLights)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(RootName); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var lampMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/M_LampGlowD.mat");
            var comp = root.AddComponent<PropGlows>();
            comp.lampMaterial = lampMat;
            var e = lampMat.GetColor("_EmissionColor"); comp.refEmission = Mathf.Max(0.01f, Mathf.Max(e.r, Mathf.Max(e.g, e.b)));
            var x = new Ctx { root = root.transform, comp = comp, quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx") };
            // 絵：四角（内側 3分の2 が面。面の上は 0.45、外へなめらかに消える）、丸（街灯の光の輪と同じ形）、地面（面の側が明るい／丸い）
            x.rect = Additive("M_PropGlowRect_C3", Pixel("prop_glow_rect_c3.png", 48, (u, v) =>
            {
                float k = 2f / 3f; float d = Mathf.Max(Mathf.Max(Mathf.Abs(u) - k, Mathf.Abs(v) - k), 0f) / (1f - k);
                return d <= 0f ? 0.45f : 0.6f * Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            }));
            x.round = Additive("M_PropGlowRound_C3", Pixel("prop_glow_round_c3.png", 32, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 2.2f)));
            x.floorSide = Additive("M_PropGlowFloorSide_C3", Pixel("prop_glow_floor_side_c3.png", 32, (u, v) => { float d = (1f - v) * 0.5f; float s = Mathf.Clamp01(1f - Mathf.Abs(u) * 1.1f); return Mathf.Pow(Mathf.Clamp01(1f - d), 2.0f) * Mathf.Pow(s, 0.6f) * 0.8f; }));
            x.floorRound = Additive("M_PropGlowFloorRound_C3", Pixel("prop_glow_floor_round_c3.png", 32, (u, v) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 1.6f) * 0.8f));
            comp.carHaloMaterial = x.round; comp.carFloorMaterial = x.floorRound;

            var wallLampMesh = WallLampMesh();
            foreach (var rootName in new[] { "設備", "建物" })
            {
                var rt = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName); if (rt == null) continue;
                foreach (Transform t in rt.transform)
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject); string pn = src != null ? src.name : t.name;
                    float groundY = t.position.y;
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var m = mats[i]; if (m == null) continue; string mn = m.name;
                            if (mn == "M_SignVendingD")
                                foreach (var f in Faces(r, i, 0.004f, true))
                                {
                                    RectHalo(x, "自動販売機", t.name, f, VendCol * 0.75f);
                                    Floor(x, "自動販売機", t.name, f.c, f.n, f.w * 2.2f, 0.7f, VendCol * 0.5f, true, groundY);
                                    if (withLights) PointLight(x, t.name, f.c + f.n * 0.25f, VendCol, 1.3f, 0.45f);
                                    x.Count("自動販売機");
                                }
                            else if (mn.StartsWith("M_LampGreen") || mn.StartsWith("M_LampYellow") || mn.StartsWith("M_LampRed"))
                            {
                                var col = mn.StartsWith("M_LampGreen") ? GreenCol : mn.StartsWith("M_LampYellow") ? YellowCol : RedCol;
                                foreach (var f in Faces(r, i, 0.0005f, false)) { RoundHalo(x, "信号機", t.name, f.c + f.n * 0.02f, 0.34f, col * 0.9f, f.n, r, i); }
                                x.Count("信号機の灯（3色）");
                            }
                            else if (mn == "M_SignBusStop02")
                                foreach (var f in Faces(r, i, 0.004f, true)) { RoundHalo(x, "バス停", t.name, f.c + f.n * 0.02f, Mathf.Max(f.w, f.h) * 1.8f, SignCol * 0.8f, f.n); x.Count("バス停の標識"); }
                            else if (rootName == "建物" && mn.StartsWith("M_Sign"))
                                foreach (var f in Faces(r, i, 0.01f, false)) { RectHalo(x, "店の看板", t.name, f, SignCol * 0.3f, 1.3f); x.Count("店の看板"); }
                            else if (rootName == "建物" && (mn.StartsWith("M_C3_ShopWindow") || mn == "M_Sea2_ShopWindow" || mn == "M_S4B_ShopWindow" || mn == "M_S4E_ShopWindow")) // 2026-12-11 段2：商店も。作り込みの見本の B の絵も（12-12：E の絵も）
                                foreach (var f in Faces(r, i, 0.02f, true))
                                {
                                    RectHalo(x, "店の窓", t.name, f, WarmCol * 0.35f, 1.2f);
                                    Floor(x, "店の窓", t.name, new Vector3(f.c.x, groundY, f.c.z), f.n, f.w * 1.1f, 0.75f, WarmCol * 0.55f, true, groundY);
                                    if (withLights) PointLight(x, t.name, new Vector3(f.c.x, groundY + 0.15f, f.c.z) + f.n * 0.4f, WarmCol, 1.6f, 0.3f);
                                    x.Count("店の窓");
                                }
                            else if (rootName == "建物" && (mn == "M_C3_Door" || mn == "M_Sea2_DoorWood") && (pn.StartsWith("House") || pn.StartsWith("Apartment") || pn.StartsWith("Factory") || pn.StartsWith("Warehouse") || pn.StartsWith("Sea2_Cottage") || pn.StartsWith("Sea2_Farmhouse") || pn.StartsWith("Sea2_Cabin"))) // 2026-12-11 海辺の町 段2：木造の住宅・森の小屋も
                                foreach (var f in Faces(r, i, 0.02f, true))
                                {
                                    if (f.c.y - groundY > 0.9f) continue; // 1階の玄関だけ
                                    // 玄関の扉の上に小さな壁の灯り（形）。灯具と同じマテリアルなので、街灯と同じ時刻に光る
                                    var p = f.c + Vector3.up * (f.h * 0.5f + 0.07f) + f.n * 0.05f; // 扉の上
                                    var g = new GameObject($"玄関の灯り（{t.name}）"); g.transform.SetParent(root.transform, false);
                                    g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(f.n, Vector3.up);
                                    g.AddComponent<MeshFilter>().sharedMesh = wallLampMesh;
                                    var gr = g.AddComponent<MeshRenderer>(); gr.sharedMaterials = new[] { AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/M_C3_Paint_2A2A2C.mat"), lampMat };
                                    x.fixtures.Add(gr);
                                    RoundHalo(x, "玄関の灯り", t.name, p + f.n * 0.03f, 0.36f, WarmCol * 0.9f, f.n);
                                    Floor(x, "玄関の灯り", t.name, new Vector3(f.c.x, groundY, f.c.z), f.n, 0.55f, 0.45f, WarmCol * 0.45f, false, groundY);
                                    x.Count("玄関の灯り");
                                }
                        }
                    }
                }
            }
            // 2026-12-09 塊F：学校の夜の明かり（昇降口と職員室）。子「夜の明かり」を夜だけ表示し、窓の前に四角い光の板と、昇降口の前に地面の明かり
            var night = new List<Renderer>();
            foreach (var rt in scene.GetRootGameObjects())
                foreach (var r in rt.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "夜の明かり"))
                {
                    night.Add(r);
                    var mats = r.sharedMaterials; float gy = r.transform.root == r.transform ? r.transform.position.y : r.transform.parent.position.y;
                    for (int i = 0; i < mats.Length; i++)
                        foreach (var f in Faces(r, i, 0.02f, true))
                        {
                            bool ent = mats[i] != null && mats[i].name.Contains("Entrance");
                            RectHalo(x, ent ? "学校の昇降口" : "学校の職員室の窓", r.transform.parent != null ? r.transform.parent.name : r.name, f, WarmCol * 0.4f, 1.25f);
                            if (ent) { Floor(x, "学校の昇降口", r.transform.parent.name, new Vector3(f.c.x, gy, f.c.z), f.n, f.w * 1.6f, 0.9f, WarmCol * 0.5f, true, gy); if (withLights) PointLight(x, "学校の昇降口", new Vector3(f.c.x, gy + 0.2f, f.c.z) + f.n * 0.4f, WarmCol, 1.6f, 0.3f); }
                            x.Count(ent ? "学校の昇降口" : "学校の職員室の窓");
                        }
                }
            comp.nightOnly = night.ToArray();
            comp.lights = x.lights.ToArray(); comp.lightIntensity = x.li.ToArray(); comp.fixtures = x.fixtures.ToArray();
            // 前回の候補（G）の店の窓の前の明かりは消す（ここの店の窓の地面の明かりに置き換えた）
            var ll = Object.FindFirstObjectByType<LampLights>();
            if (ll != null && ll.shopLight != null) { Object.DestroyImmediate(ll.shopLight); ll.shopLight = null; EditorUtility.SetDirty(ll); }
            EditorUtility.SetDirty(comp);
            comp.Apply(null);
            return $"設備の光：{string.Join("、", x.counts.Select(k => k.Key + " " + k.Value))}、光の板 {comp.items.Count}、本物の光源 {x.lights.Count}";
        }

        /// <summary>
        /// 2026-12-23（街へ広げる その1）：あとから足した建物 1棟の、夜の光の板（店の看板・店の窓・玄関の灯り）を、今ある PropGlows に足す。色・大きさは Build と同じ。板は parent の子に置く。
        /// 本物の光源と、灯具の形は足さない（窓の位置が今の建物と同じなので、光源は今ある物が両方の版を照らす。灯具は、部品の辞書の灯り）。house：玄関の灯りを付ける建物。
        /// </summary>
        public static string AddFor(PropGlows comp, Transform building, Transform parent, bool house)
        {
            Material L(string n) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/PixelCity/Materials/LookTest/{n}.mat");
            var x = new Ctx { root = parent, comp = comp, quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx"), rect = L("M_PropGlowRect_C3"), round = L("M_PropGlowRound_C3"), floorSide = L("M_PropGlowFloorSide_C3"), floorRound = L("M_PropGlowFloorRound_C3") };
            float groundY = building.position.y; var rs = building.GetComponentsInChildren<MeshRenderer>(true); var lamps = new List<Face>();
            foreach (var r in rs) for (int i = 0; i < r.sharedMaterials.Length; i++) if (r.sharedMaterials[i] == comp.lampMaterial) lamps.AddRange(Faces(r, i, 0f, false));
            foreach (var r in rs)
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    var m = r.sharedMaterials[i]; if (m == null) continue; string mn = m.name;
                    if (mn.StartsWith("M_Sign"))
                        foreach (var f in Faces(r, i, 0.01f, false)) { RectHalo(x, "店の看板", building.name, f, SignCol * 0.3f, 1.3f); x.Count("店の看板"); }
                    else if (mn.EndsWith("ShopWindow") && !mn.Contains("Frame"))
                        foreach (var f in Faces(r, i, 0.02f, true))
                        {
                            RectHalo(x, "店の窓", building.name, f, WarmCol * 0.35f, 1.2f);
                            Floor(x, "店の窓", building.name, new Vector3(f.c.x, groundY, f.c.z), f.n, f.w * 1.1f, 0.75f, WarmCol * 0.55f, true, groundY); x.Count("店の窓");
                        }
                    else if (house && mn.EndsWith("Door"))
                        foreach (var f in Faces(r, i, 0.02f, true))
                        {
                            if (f.c.y - groundY > 0.9f) continue;
                            var near = lamps.Where(l => (l.c - f.c).magnitude < 0.8f).ToList(); if (near.Count == 0) continue;
                            var c = near.Aggregate(Vector3.zero, (a, l) => a + l.c) / near.Count; float d = near.Max(l => Vector3.Dot(l.c - f.c, f.n));
                            RoundHalo(x, "玄関の灯り", building.name, c + f.n * (d - Vector3.Dot(c - f.c, f.n) + 0.02f), 0.36f, WarmCol * 0.9f, f.n);
                            Floor(x, "玄関の灯り", building.name, new Vector3(f.c.x, groundY, f.c.z), f.n, 0.55f, 0.45f, WarmCol * 0.45f, false, groundY); x.Count("玄関の灯り");
                        }
                }
            EditorUtility.SetDirty(comp);
            return x.counts.Count == 0 ? "なし" : string.Join("、", x.counts.Select(k => k.Key + " " + k.Value));
        }

        /// <summary>玄関の壁の灯り（形）：壁の台（暗い塗装）と、灯具（M_LampGlowD）。前＝+Z。高さ 0.075、幅 0.045。</summary>
        static Mesh WallLampMesh()
        {
            string path = $"{PixelAssetUtil.ModelFolder}/WallLamp01_C3_Mesh.asset";
            var b = new PixelMeshBuilder(2);
            b.AddBox(0, new Vector3(-0.018f, -0.03f, -0.02f), new Vector3(0.018f, 0.03f, -0.012f));
            b.AddBox(1, new Vector3(-0.022f, -0.035f, -0.012f), new Vector3(0.022f, 0.04f, 0.018f));
            return PixelAssetUtil.SaveMesh(b, path);
        }
    }
}
