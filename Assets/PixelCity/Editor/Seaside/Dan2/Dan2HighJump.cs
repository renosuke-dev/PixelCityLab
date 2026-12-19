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
    /// - 切り替え：キー ^（HighJumpToggle。高跳びの一式の根に付く）。再生の始めは新しい物。（2026-12-19 その2b で外した。下）位置の切り替え N に「（N）競技場：高跳び（その2）」を足す（フィニッシュのまわりの次。F9 → N を9回）。
    /// メニュー「PixelCity > 海辺の町（段2） > 高跳びの一式を作り直して置く（その2。今の SeasideTown に）」。シーン全体の作り直し（Dan2Place）でも、フィニッシュ一式の次に置く。
    /// - 2026-12-19（その2b。本人の決定「見た目はよい」「タータンをマットの下まで広げる。芝は長方形だけ」）：半円がぜんぶ舗装になった（Dan2Stadium.InfieldPaving）ので、
    ///   助走面（別の形）は置かない。キー ^ の切り替え（HighJumpToggle）も付けない。段2のマットは、消さずに、出ない状態（SetActive(false)）で残す。
    /// </summary>
    public static class Dan2HighJump
    {
        const float U = 0.25f; // 1m（マス）
        public const string RootName = "高跳びの一式（競技場その2。2026-12-19）";
        public const string SetName = "高跳びのマット・支柱・バー（その2）";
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
        /// <summary>Pave：形の中で、足の板の下の面が、すのこの下の面より上にある量（m）。その2 では 0.006（助走面〔芝＋6mm〕に合わせた。その2b で助走面を外したので、足の板が 0.6cm 浮いた）。
        /// 2026-12-19（その2c）から 0（high_jump.py の PAVE ＝ 0。足の板・すのこの下の面が、どちらも舗装の面に載る。柱の下の端も足の板の上の面まで 6mm 下がる。マット・支柱の上の端・バーは同じ）。</summary>
        public const float BarTop = 1.60f, BarHalf = 2.0f, UprightX = 2.05125f, UprightTop = 2.31f, Pave = 0.0f;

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
            if (oldMat != null) oldMat.gameObject.SetActive(false); // 2026-12-19 その2b：段2のマットは、出ない状態で残す（キー ^ の切り替えは外した）
            var prev = top.Find(RootName); if (prev != null) Object.DestroyImmediate(prev.gameObject); // 前の根（助走面・キー ^ の切り替えを含む）ごと作り直す
            var root = new GameObject(RootName); root.transform.SetParent(top, false);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab"); if (src == null) return "高跳び：プレハブがない";
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform); g.name = SetName;
            var c = Centre; var pos = new Vector3(c.x, Dan2Stadium.Y0 + 0.003f, c.y); var rot = Quaternion.Euler(0, Yaw, 0);
            g.transform.SetPositionAndRotation(pos, rot);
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
            var setV = mesh.vertices.Select(v => pos + rot * v).ToList();
            var all = setV.Select(v => new Vector2(v.x, v.z)).ToList();
            float edgeSet = setV.Min(v => EdgeDist(new Vector2(v.x, v.z))) / U;
            string Gap(string name)
            {
                var t = top.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name); if (t == null) return name + "：なし";
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return name + "：形なし"; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                return $"{name} {all.Min(p => RectDist(p, new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.max.z))) / U:F2}m";
            }
            // 走幅跳（助走路と砂場）：2026-12-19（その2c）から北の直線の外（Dan2Stadium.LjRunway・LjPit）
            Rect rw = Dan2Stadium.LjRunway, pit = Dan2Stadium.LjPit;
            float lj = all.Min(p => Mathf.Min(RectDist(p, rw.min, rw.max), RectDist(p, pit.min, pit.max))) / U;
            return $"高跳び：マットの中心 {pos.x:F4},{pos.y:F4},{pos.z:F4}（段2のマットと同じ中心）、向き {Yaw:F0}°（バーと助走は西）、バーの線 x {BarX:F4}。" +
                   $"1レーンの内側の縁から：一式 {edgeSet:F2}m。まわりとの間：{Gap(Dan2LedTimer.ObjectName)}、{Gap("周回板と鐘")}、走幅跳（助走路と砂場）{lj:F2}m。" +
                   $"段2のマット：{(oldMat != null ? oldMat.name + "（出ない状態で残す）" : "なし")}。助走面・キー ^ の切り替えは、2026-12-19 その2b から置かない（半円がぜんぶ舗装）";
        }

        /// <summary>近景（N）の注視点と向き（★南西の斜め上から、北東を見る）。</summary>
        public static Vector3 NearFocus => new Vector3(BarX + 0.15f, Dan2Stadium.Y0 + 0.2f, Centre.y);
        public const float NearYaw = 55f;
    }
}
