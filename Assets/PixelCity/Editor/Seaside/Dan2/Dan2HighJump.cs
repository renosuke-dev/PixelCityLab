using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using PixelCity.Behavior;
using PixelCity.LookTest;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その2 高跳び）：海辺の町の競技場の、東の半円（曲走路の内側）の高跳びを、マットだけの物から、一式に替える。
    /// - マット・支柱2本・バー1本：Pipeline/blender/high_jump/high_jump.py（Claude Code が書いた）を Blender 5.2.5 で画面なしで動かし、形（OBJ。三角形 340、輪郭の線 0、材質 1）と
    ///   絵（512×512、1m＝64ドット、5材料×明暗4段）を書き出す → Art/Models/Seaside2/HighJump・Art/Textures/Seaside2/HighJump に写す → ここで取り込む（Dan2LedTimer の型。材質は1つ）。
    ///   マット 6.0×3.0×0.70m（案のまま）を、すのこ（高さ 0.10m）に載せる。支柱は高さ 2.31m・太さ 0.0625m、バーは長さ 4.0m・太さ 0.05m・上の面の高さ 1.60m。
    /// - 助走面：今の走路と同じ作り（Dan2Kit の水平な面、走路の材質 M_Sea2_Track、UV は世界の xz）。バーの線から 15m・幅 16m（資料の値）。奥の2つの角を半径 6m で丸めた（★）。
    ///   芝の面（地面＋0.003マス）より 0.0015マス（6mm）上（走幅跳の助走路と同じ）。手前の縁はマットの前の面。影は落とさない（走路と同じ）。
    /// - 置く所：マットの中心＝今のマットの中心（段2）。★向きを 90° 回した：今のマットは長い辺が東西。新しい物は、バーを南北に置き、助走面を西（フィールドのまん中の側）へ伸ばす。
    /// - 今の物：段2のマット（走路のメッシュの中の箱）を、走路のメッシュから外して、同じ形・同じ材質・同じ位置の別の物（Dan2Stadium.OldMatName）にした。走路のメッシュのほかの三角形は変えない。
    /// - 切り替え：キー ^（HighJumpToggle。高跳びの一式の根に付く）。再生の始めは新しい物。位置の切り替え N に「（N）競技場：高跳び（その2）」を足す（フィニッシュのまわりの次。F9 → N を9回）。
    /// メニュー「PixelCity > 海辺の町（段2） > 高跳びの一式を作り直して置く（その2。今の SeasideTown に）」。シーン全体の作り直し（Dan2Place）でも、フィニッシュ一式の次に置く。
    /// </summary>
    public static class Dan2HighJump
    {
        const float U = 0.25f; // 1m（マス）
        public const string RootName = "高跳びの一式（競技場その2。2026-12-19）";
        public const string SetName = "高跳びのマット・支柱・バー（その2）";
        public const string RunupName = "高跳びの助走面（その2）";
        public const string ViewName = "（N）競技場：高跳び（その2）";
        public const string Prefab = "Sea2_HighJump";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/HighJump";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/HighJump";
        public const string Obj = "HighJump_Blender525.obj", Atlas = "highjump_atlas.png", Mat = "M_Sea2_HighJump";
        public const float Scale = 0.25f;

        // ---- high_jump.py の数字（m） ----
        public const float MatW = 6.0f, MatD = 3.0f, MatTop = 0.80f;
        /// <summary>マットの中心から、バーの線（支柱の中心）まで。</summary>
        public const float BarLine = 1.63125f;
        /// <summary>マットの中心から、足の板の前の端まで。</summary>
        public const float PlateFront = 2.15f;
        public const float BarTop = 1.60f, BarHalf = 2.0f, UprightX = 2.05125f, UprightTop = 2.31f, Pave = 0.006f;

        // ---- 助走面（m。★は自分で決めた値） ----
        /// <summary>バーの線からの長さと、幅（資料：助走 15 以上×幅 16 以上）。</summary>
        public const float RunLen = 15f, RunW = 16f;
        /// <summary>★奥の2つの角の丸みの半径（扇形に近づける）。</summary>
        public const float RunCorner = 6f;
        /// <summary>向き：形の前（+Z。バーと助走の側）を西へ。</summary>
        public const float Yaw = -90f;

        public static Vector2 Centre => new Vector2(Dan2Stadium.OldMatMin.x + Dan2Stadium.OldMatMax.x, Dan2Stadium.OldMatMin.z + Dan2Stadium.OldMatMax.z) * 0.5f;
        /// <summary>バーの線の世界の x（マス）。</summary>
        public static float BarX => Centre.x - BarLine * U;
        public static Vector3 BarCentre => new Vector3(BarX, Dan2Stadium.Y0 + 0.003f + (BarTop - 0.025f) * U, Centre.y);

        public static bool Ready => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab") != null;

        [MenuItem("PixelCity/海辺の町（段2）/高跳びの一式を作り直して置く（その2。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>プレハブを作り、今の SeasideTown の競技場で、段2のマットを走路のメッシュから外し、高跳びの一式を置く。シーンを保存する。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string> { BuildPrefab() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var stadium = top.Find(Dan2Stadium.RootName); if (stadium == null) return "競技場がない";
            log.Add(SplitOldMat(stadium));
            log.Add(Place(top));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>走路のメッシュを、段2のマットを除いて作り直し（同じファイルに上書き）、マットを別の物にする（まだ分けていないときだけ）。</summary>
        public static string SplitOldMat(Transform stadium)
        {
            if (stadium.Find(Dan2Stadium.OldMatName) != null) return "段2のマット：もう分けてある";
            var trk = stadium.Find("走路・線・フィールド"); if (trk == null) return "走路の形がない";
            var m = Dan2Buildings.Mats(); var lg = new List<string>();
            var k = Dan2Stadium.TrackKit(m, lg); var used = k.b.KeepUsed(k.mats);
            var mesh = k.Save($"{SeasideBuilder.Folder}/Dan2_Track_Mesh.asset");
            trk.GetComponent<MeshFilter>().sharedMesh = mesh; trk.GetComponent<MeshRenderer>().sharedMaterials = used;
            var old = Dan2Stadium.OldMat(stadium, m.mat);
            return $"段2のマット：走路のメッシュから外した（走路 三角形 {mesh.triangles.Length / 3}・材質 {used.Length}）。別の物「{old.name}」（三角形 {old.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}）";
        }

        // ================= プレハブ =================
        static Texture2D ImportTex(string file)
        {
            string p = $"{TexDir}/{file}";
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = true; ti.mipMapBias = -0.5f;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        public static string BuildPrefab()
        {
            string objPath = $"{ModelDir}/{Obj}";
            if (!File.Exists(objPath) || !File.Exists($"{TexDir}/{Atlas}")) return $"高跳び：ファイルがない（{objPath}、{TexDir}）";
            var atlas = ImportTex(Atlas);
            PixelDensitySettings.Set(atlas, 256); AssetDatabase.SaveAssetIfDirty(PixelDensitySettings.Load()); // 標準（128ドット/マス）と違う密度（1m＝64ドット＝256ドット/マス）。形の UV は OBJ の物なので、写り方は変わらない（記録のため）
            string mp = $"{PixelAssetUtil.MaterialFolder}/{Mat}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Mat }; AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", atlas); mat.SetTexture("_MainTex", atlas); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.15f); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            var mi = (ModelImporter)AssetImporter.GetAtPath(objPath);
            mi.globalScale = Scale; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
            mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.materialImportMode = ModelImporterMaterialImportMode.None; // 材質は1つ。ここで作った材質を当てる
            mi.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault(); if (mesh == null) return "高跳び：OBJ の形が読めない";
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab", mesh, new[] { mat }, r => { r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On; });
            var b = mesh.bounds;
            return $"高跳び（{Prefab}：三角形 {mesh.triangles.Length / 3}、頂点 {mesh.vertexCount}、材質の区切り {mesh.subMeshCount}、" +
                   $"外形 幅 {b.size.x / Scale:F3}×奥行 {b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m）";
        }

        // ================= 助走面 =================
        /// <summary>助走面の縁（マス。世界の xz）。手前の縁＝マットの前の面、奥＝バーの線から RunLen、幅 RunW、奥の2つの角を RunCorner の円弧で丸める（各 8 区切り）。</summary>
        public static List<Vector2> RunupOutline()
        {
            float s0 = MatD * 0.5f - BarLine; // バーの線から、マットの前の面まで（マットの側が負。-0.13125m）
            float hw = RunW * 0.5f, r = RunCorner, L = RunLen; var st = new List<Vector2>();
            st.Add(new Vector2(s0, -hw)); st.Add(new Vector2(s0, hw));
            for (int i = 0; i <= 8; i++) { float a = Mathf.PI * 0.5f * (1f - i / 8f); st.Add(new Vector2(L - r + Mathf.Cos(a) * r, hw - r + Mathf.Sin(a) * r)); }
            for (int i = 0; i <= 8; i++) { float a = -Mathf.PI * 0.5f * (i / 8f); st.Add(new Vector2(L - r + Mathf.Cos(a) * r, -hw + r + Mathf.Sin(a) * r)); }
            // (s, t)：s はバーの線から西へ、t は北へ（m） → 世界（マス）
            return st.Select(p => new Vector2(BarX - p.x * U, Centre.y + p.y * U)).ToList();
        }

        static GameObject Runup(Transform parent)
        {
            var track = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Sea2_Track.mat");
            var k = new Dan2Kit(track); var ol = RunupOutline(); float y = Dan2Stadium.Y0 + 0.0045f;
            var cen = new Vector2(ol.Average(p => p.x), ol.Average(p => p.y));
            Vector3 P(Vector2 q) => new Vector3(q.x, y, q.y);
            for (int i = 0; i < ol.Count; i++)
            {
                var a = ol[i]; var b = ol[(i + 1) % ol.Count]; if ((a - b).sqrMagnitude < 1e-10f) continue;
                k.b.AddTriangle(0, P(cen), P(a), P(b), cen, a, b, Vector3.up); // 凸な形。中心から扇に分ける（向きは上）
            }
            var used = k.b.KeepUsed(k.mats); var mesh = k.Save($"{SeasideBuilder.Folder}/Dan2_HighJumpRunup_Mesh.asset");
            var go = new GameObject(RunupName); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = used; r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ================= 置く =================
        /// <summary>点 p（マス）から、1レーンの内側の縁（芝の縁）までの距離（マス。芝の側が正）。直線の間は z、半円は中心からの半径で測る。</summary>
        public static float EdgeDist(Vector2 p)
        {
            var c = Dan2Stadium.C; float h = Dan2Stadium.HalfS, dx = Mathf.Abs(p.x - c.x);
            if (dx <= h) return Dan2Stadium.RIn - Mathf.Abs(p.y - c.y);
            return Dan2Stadium.RIn - Vector2.Distance(p, new Vector2(c.x + Mathf.Sign(p.x - c.x) * h, c.y));
        }

        static float RectDist(Vector2 p, Vector2 min, Vector2 max) { float dx = Mathf.Max(min.x - p.x, 0f, p.x - max.x), dz = Mathf.Max(min.y - p.y, 0f, p.y - max.y); return Mathf.Sqrt(dx * dx + dz * dz); }

        public static string Place(Transform top)
        {
            if (!Ready) BuildPrefab();
            var stadium = top.Find(Dan2Stadium.RootName); if (stadium == null) return "高跳び：競技場がない";
            var oldMat = stadium.Find(Dan2Stadium.OldMatName);
            var prev = top.Find(RootName); if (prev != null) Object.DestroyImmediate(prev.gameObject);
            var root = new GameObject(RootName); root.transform.SetParent(top, false);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab"); if (src == null) return "高跳び：プレハブがない";
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); g.name = SetName;
            var c = Centre; var pos = new Vector3(c.x, Dan2Stadium.Y0 + 0.003f, c.y); var rot = Quaternion.Euler(0, Yaw, 0);
            g.transform.SetPositionAndRotation(pos, rot);
            var run = Runup(root.transform);
            var tg = root.AddComponent<HighJumpToggle>(); tg.oldSet = oldMat != null ? new[] { oldMat.gameObject } : new GameObject[0]; tg.newSet = new[] { g, run }; tg.showNew = true; tg.Apply(); EditorUtility.SetDirty(tg);
            // ★位置の切り替え（N）に、高跳びの近景を1つ足す（フィニッシュのまわりの次。いつも最後に置く）
            var views = Object.FindFirstObjectByType<NewTownViews>();
            if (views != null)
            {
                var list = views.views.Where(x => x.name != ViewName).ToList();
                list.Add(new LookView { name = ViewName, focus = NearFocus, yaw = NearYaw, pitch = 22f, distance = 6f, fov = 30f });
                views.views = list.ToArray(); System.Array.Resize(ref views.targets, views.views.Length);
                var dd = views.defaultDof.Take(views.views.Length).ToList(); while (dd.Count < views.views.Length) dd.Add(PersonDof.なし); views.defaultDof = dd.ToArray();
                EditorUtility.SetDirty(views);
            }
            // まわりとの距離（m）
            var mesh = src.GetComponent<MeshFilter>().sharedMesh;
            var setV = mesh.vertices.Select(v => pos + rot * v).ToList(); var runV = run.GetComponent<MeshFilter>().sharedMesh.vertices.ToList();
            var all = setV.Concat(runV).Select(v => new Vector2(v.x, v.z)).ToList();
            float edgeSet = setV.Min(v => EdgeDist(new Vector2(v.x, v.z))) / U, edgeRun = runV.Min(v => EdgeDist(new Vector2(v.x, v.z))) / U;
            string Gap(string name)
            {
                var t = top.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name); if (t == null) return name + "：なし";
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return name + "：形なし"; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                return $"{name} {all.Min(p => RectDist(p, new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.max.z))) / U:F2}m";
            }
            var sc = Dan2Stadium.C; float h = Dan2Stadium.HalfS, zc = sc.y + 1.5f, rx0 = sc.x - h - 6f, rx1 = sc.x - h + 4f;
            float lj = all.Min(p => Mathf.Min(RectDist(p, new Vector2(rx0, zc - 0.15f), new Vector2(rx1, zc + 0.15f)), RectDist(p, new Vector2(rx0 - 2.3f, zc - 0.39f), new Vector2(rx0 + 0.02f, zc + 0.39f)))) / U;
            var ol = RunupOutline();
            return $"高跳び：マットの中心 {pos.x:F4},{pos.y:F4},{pos.z:F4}（段2のマットと同じ中心）、向き {Yaw:F0}°（バーと助走面は西）、バーの線 x {BarX:F4}。" +
                   $"助走面：x {ol.Min(p => p.x):F4}〜{ol.Max(p => p.x):F4}、z {ol.Min(p => p.y):F4}〜{ol.Max(p => p.y):F4}（{(ol.Max(p => p.x) - ol.Min(p => p.x)) / U:F2}×{(ol.Max(p => p.y) - ol.Min(p => p.y)) / U:F2}m）、三角形 {run.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3}。" +
                   $"1レーンの内側の縁から：一式 {edgeSet:F2}m・助走面 {edgeRun:F2}m。まわりとの間：{Gap(Dan2LedTimer.ObjectName)}、{Gap("周回板と鐘")}、走幅跳（助走路と砂場）{lj:F2}m。" +
                   $"今の物：{(oldMat != null ? oldMat.name : "なし")}。キー ^ で切り替え（始めは新しい物）";
        }

        /// <summary>近景（N）の注視点と向き（★南西の斜め上から、北東を見る）。</summary>
        public static Vector3 NearFocus => new Vector3(BarX + 0.15f, Dan2Stadium.Y0 + 0.2f, Centre.y);
        public const float NearYaw = 55f;
    }
}
