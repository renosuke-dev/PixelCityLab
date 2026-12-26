using System;
using System.Collections.Generic;
using System.Linq;
using PixelCity.Air;
using PixelCity.LookTest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し4 A 家1軒の作り込み）：試し3 の H3 と同じ大きさ・同じ形の家を、もう1軒作り、3つだけを変えた試験用の家。標準ではない。
    /// ① 瓦・腰の石・煙突のレンガの模様を、小さい家に合う大きさに（瓦の段の間隔 16 → 8ドット、棟瓦の長さ 16 → 8ドット）。② 1枚ごとの色と、継ぎ目・上の端の線。塗り壁は、角と窓のまわりの線。③ 窓を、点いた状態に。
    /// 絵は Pipeline/phase4_t4/make_house_textures.py（元は Codex の原案）。元の H3（DensitySample_H3）は変えない。
    /// メニュー「PixelCity > 海辺の町（Phase 4 試し4） > 家1軒のシーンを作る」。
    /// </summary>
    public static class DetailHouse
    {
        const float D = BuildingRules.Dot;
        public const string Name = "DensitySample2_H3Detail", ScenePath = "Assets/PixelCity/Scenes/Candidates/DetailHouse_Phase4.unity", TexFolder = PixelAssetUtil.TextureFolder + "/DensitySample2", MatFolder = PixelAssetUtil.MaterialFolder + "/DensitySample2", Folder = PixelAssetUtil.ModelFolder + "/DensitySample2";
        const string Town = "Assets/PixelCity/Scenes/Candidates/SeasideTown.unity";
        /// <summary>瓦の段の間隔と、棟瓦の長さ（ドット）。</summary>
        public const float Course = 8f, RidgeLen = 8f;

        internal static void Folders() { foreach (var f in new[] { MatFolder, Folder }) if (!AssetDatabase.IsValidFolder(f)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(f).Replace('\\', '/'), System.IO.Path.GetFileName(f)); }

        /// <summary>材質：今の材質の写しに、新しい絵を入れる（凹凸の絵は、新しい絵と合わないので外す）。</summary>
        static Material Mat(string key, Material src, string tex)
        {
            string path = $"{MatFolder}/M_DS2_{key}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); } else m.CopyPropertiesFromMaterial(src);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/{tex}.png"); if (t == null) throw new InvalidOperationException("絵がない：" + tex);
            m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t); if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>点いた窓：今のガラスの材質の写しに、発光の絵を付ける（今の「窓の明かり」〔TownEffectsBuilder〕と同じ色と強さ）。</summary>
        internal static Material LitGlass()
        {
            var src = WindowKit.SmallGlass; string path = MatFolder + "/M_DS2_Lit_Window.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); } else m.CopyPropertiesFromMaterial(src);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/ds2_window_glow.png")); m.SetColor("_EmissionColor", TownEffectsBuilder.GlowIntensity); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(m); return m;
        }

        /// <summary>屋根まわりを別のメッシュに作らせ、材質の番号ごとに写す。棟瓦の絵は、16ドットの瓦に合わせた割り付けなので、半分にして、8ドットの瓦に合わせる。</summary>
        internal static void Roof(HouseSpec s, BuildingRules r, PixelMeshBuilder b)
        {
            var tmp = new PixelMeshBuilder(WallKit.Subs); RoofKit.Gable(s, r, tmp); var m = new Mesh();
            try
            {
                tmp.WriteTo(m); var v = m.vertices; var n = m.normals; var uv = m.uv; float hw = s.ridgeTileWidth * 0.5f + 0.01f * D;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    var t = m.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3) { float k = sub == WallKit.Roof && Mathf.Abs(v[t[i]].z) < hw && Mathf.Abs(v[t[i + 1]].z) < hw && Mathf.Abs(v[t[i + 2]].z) < hw ? 0.5f : 1f; b.AddTriangleOrdered(sub, v[t[i]], v[t[i + 1]], v[t[i + 2]], uv[t[i]] * k, uv[t[i + 1]] * k, uv[t[i + 2]] * k, n[t[i]], n[t[i + 1]], n[t[i + 2]]); }
                }
            }
            finally { Object.DestroyImmediate(m); }
        }

        internal static DensitySample.House H3 => DensitySample.Houses.First(h => h.name == "DensitySample_H3");

        public static string BuildHouse()
        {
            Folders(); var o = H3; var h = new DensitySample.House { name = Name, wall = o.wall, roof = o.roof, door = o.door, W = o.W, Dep = o.Dep, doorAt = o.doorAt, win = o.win, back = o.back, chimney = o.chimney, side = o.side };
            string log = DensitySample.BuildHouse(h, (s, d) =>
            {
                s.tileCourse = Course * D; s.ridgeTileLength = RidgeLen * D;
                d.mats[WallKit.Wall] = Mat("Wall_H3", d.mats[WallKit.Wall], "ds2_wall_h3"); d.mats[WallKit.Roof] = Mat("RoofTile", d.mats[WallKit.Roof], "ds2_roof_tile"); d.mats[WallKit.Stone] = Mat("FootStone", d.mats[WallKit.Stone], "ds2_foot_stone"); d.mats[WallKit.Chimney] = Mat("ChimneyBrick", d.mats[WallKit.Chimney], "ds2_chimney_brick"); d.mats[WallKit.Window] = LitGlass();
                var rules = d.rules; d.roof = q => Roof(s, rules, q);
            });
            return log + $"、瓦の段の縁の線を外した {DropCourseLines(h)} 三角形";
        }

        /// <summary>縁の線のうち、瓦の段の境目の線（明るい色）だけを外す：絵の、継ぎ目の暗い線を隠すため。棟・軒・けらばの線は、そのまま。</summary>
        internal static int DropCourseLines(DensitySample.House h)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Sample4Shop.Folder}/{h.name}_Edges.asset"); var v = mesh.vertices; float pitch = h.rise / (h.Dep * 0.5f), zo = h.Dep * 0.5f + 6f; int n = 0;
            // 屋根の面（下地の上）からの高さが 0〜8ドット、軒と棟から離れていて、間口いっぱいに横へ通る線
            bool On(Vector3 p) { p /= D; float z = Mathf.Abs(p.z), y = h.eave + h.rise - pitch * z; return z > 7.5f && z < zo - 1f && p.y > y && p.y < y + 12f; }
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float dx = Mathf.Max(a.x, b.x, c.x) - Mathf.Min(a.x, b.x, c.x), dz = Mathf.Max(a.z, b.z, c.z) - Mathf.Min(a.z, b.z, c.z); if (On(a) && On(b) && On(c) && dx > 20f * D && dz < 4f * D) { n++; continue; } keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                mesh.SetTriangles(keep, s);
            }
            EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets(); return n;
        }

        // ================= シーン（A・B 共通の土台） =================
        internal sealed class Stage { public Scene scene; public LampLights lamps; public PropGlows glows; }
        /// <summary>海辺の町のシーンの写しから、町の物を外した土台（太陽・環境光・画面効果・カメラが、町と同じになる。試し2・試し3 と同じ）。</summary>
        internal static Stage Open(string path)
        {
            TownLabBuilder.CopySceneKeepGuid(Town, path); var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Transform Root(string n) => scene.GetRootGameObjects().First(g => g.name.StartsWith(n)).transform; void Clear(Transform t) { foreach (Transform c in t.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject); }
            var keep = new[] { "Directional Light", "CameraRig", "Volume", "PixelWind", "街灯の光", "新しい街の候補の位置", "人物の光の受け方", "空気感", "設備の光", "板の計算", "画面の陰影の効果" };
            foreach (var g in scene.GetRootGameObjects()) if (!keep.Any(k => g.name.StartsWith(k))) Object.DestroyImmediate(g);
            foreach (Transform c in Root("空気感").Cast<Transform>().ToList()) if (c.name.StartsWith("足元の小物")) Object.DestroyImmediate(c.gameObject);
            var lights = Root("街灯の光").GetComponent<LampLights>(); Clear(lights.transform); var glows = Root("設備の光").GetComponent<PropGlows>(); Clear(glows.transform); glows.items.Clear(); glows.lights = new Light[0]; glows.lightIntensity = new float[0]; glows.fixtures = new Renderer[0]; glows.nightOnly = new Renderer[0];
            return new Stage { scene = scene, lamps = lights, glows = glows };
        }
        /// <summary>街灯の光源と光の輪、玄関の灯りの板（試し2・試し3 と同じ比）。</summary>
        internal static void Lights(Stage st, IEnumerable<GameObject> lamps, IEnumerable<Transform> houses)
        {
            const float K = ScaleSample.KLamp; SeasideProps.Lamps.Clear(); SeasideProps.Lamps.AddRange(lamps); var c = st.lamps; c.name = "街灯の光"; c.transform.localScale = Vector3.one * K; SeasideProps.LampLightsFor(st.scene); SeasideProps.Lamps.Clear(); c.name = "街灯の光（街灯と同じ比）"; c.lightIntensity *= K * K; foreach (var l in c.lights) l.range *= K;
            var holder = new GameObject("玄関の灯り（部品と同じ比）").transform; holder.SetParent(st.glows.transform, false); holder.localScale = Vector3.one * ScaleSample.Part; foreach (var t in houses) PropGlowsC3.AddFor(st.glows, t, holder, true);
        }
        internal static void Finish(Stage st, LookView[] views)
        {
            var v = Object.FindFirstObjectByType<NewTownViews>(); v.views = views; v.targets = new Transform[views.Length]; v.defaultDof = views.Select(_ => PersonDof.なし).ToArray(); v.persons1x = v.persons2x = new GameObject[0]; v.view = 0; v.showLabel = false; foreach (var a in Object.FindObjectsByType<AirSwitcher>(FindObjectsSortMode.None)) a.showLabel = false;
            var eye = Object.FindFirstObjectByType<PersonEyeViews>(); if (eye != null) Object.DestroyImmediate(eye); foreach (var a in Object.FindObjectsByType<PixelCity.BoardGpu.BoardGpuSwitch>(FindObjectsSortMode.None)) a.showLabel = false;
            v.ApplyView(); SeasideBuilder.DrawState(); EditorSceneManager.MarkSceneDirty(st.scene); EditorSceneManager.SaveScene(st.scene); AssetDatabase.SaveAssets();
        }
        internal static void Grass(Transform parent)
        {
            var grass = AssetDatabase.LoadAssetAtPath<Material>(PixelAssetUtil.MaterialFolder + "/M_Grass.mat"); var gb = new PixelMeshBuilder(1); gb.SetUvScale(0, PixelAssetUtil.UvScaleFor(grass)); const float E = 160f; gb.AddRect(0, new Vector3(-E, 0, -E), Vector3.right * (2 * E), Vector3.forward * (2 * E), new Vector2(-E, -E), Vector3.up);
            var g = new GameObject("平らな芝"); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = PixelAssetUtil.SaveMesh(gb, Folder + "/DS2_Grass_Mesh.asset"); g.AddComponent<MeshRenderer>().sharedMaterial = grass;
        }

        /// <summary>A のシーン：平らな芝に、今の家（H3）と、作り込んだ家を、60マス離して1軒ずつ。向き・カメラは試し3 の H3 と同じ。街灯1本と人1人を、同じ所に立たせる。</summary>
        public static readonly string[] Views = { "今の家（試し3 の H3）", "作り込んだ家" };
        public const float HouseYaw = -8.46f; // 試し3 の H3 の向き（小道の向き −11.46°＋3°）

        [MenuItem("PixelCity/海辺の町（Phase 4 試し4）/家1軒のシーンを作る")] static void M() => Debug.Log("[PixelCity] " + Build());
        public static string Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string log = BuildHouse(); AssetDatabase.SaveAssets(); var st = Open(ScenePath); Grass(null);
            var step = new Vector3(Mathf.Sin(135f * Mathf.Deg2Rad), 0, Mathf.Cos(135f * Mathf.Deg2Rad)) * 60f; var lamps = new List<GameObject>(); var houses = new List<Transform>(); var views = new List<LookView>(); DensitySample.Made.Clear(); var lampPf = DensitySample.Thick("StreetLamp01_C3", Vector3.one * ScaleSample.KLamp, 4.2f, 0f, true);
            for (int i = 0; i < 2; i++)
            {
                var root = new GameObject(Views[i]).transform; var h = new DensitySample.House { W = H3.W, Dep = H3.Dep, pos = step * i, rot = Quaternion.Euler(0, HouseYaw, 0) };
                GameObject Pf(string n, Vector3 at, float yaw) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab"), root); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); return g; }
                houses.Add(Pf(i == 0 ? "DensitySample_H3" : Name, h.pos, HouseYaw).transform); var person = Pf("Person_Man_A", h.P(WallSide.Front, 74, 40), ScaleSample.Yaw + 180f).transform.position;
                var l = Object.Instantiate(lampPf); l.name = "街灯 StreetLamp01_C3"; l.transform.SetParent(root, false); l.transform.position = h.P(WallSide.Front, -39, 38); lamps.Add(l);
                var f = h.pos + new Vector3(0, 0.3f, 0); var rot = Quaternion.Euler(ScaleSample.Pitch, ScaleSample.Yaw, 0); float lo = 3f, hi = 60f, px = 360f / Mathf.Tan(ScaleSample.Fov * 0.5f * Mathf.Deg2Rad);
                float Ht(float dist) { Vector2 S(Vector3 p) { var q = Quaternion.Inverse(rot) * (p - (f - rot * Vector3.forward * dist)); return new Vector2(q.x, q.y) / q.z * px; } return S(person + Vector3.up * (ScaleSample.Person * D)).y - S(person).y; }
                for (int k = 0; k < 40; k++) { float m = (lo + hi) * 0.5f; if (Ht(m) > ScaleSample.PersonPx) lo = m; else hi = m; } views.Add(new LookView { name = Views[i], focus = f, yaw = ScaleSample.Yaw, pitch = ScaleSample.Pitch, distance = lo, fov = ScaleSample.Fov });
            }
            foreach (var g in DensitySample.Made.Values) if (g != null) Object.DestroyImmediate(g); DensitySample.Made.Clear();
            Lights(st, lamps, houses); Finish(st, views.ToArray()); return $"{log}\nカメラの距離 {views[0].distance:F3}・{views[1].distance:F3}";
        }
    }
}
