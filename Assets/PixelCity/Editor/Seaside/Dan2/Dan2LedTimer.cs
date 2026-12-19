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
    /// 2026-12-19（指示：Phase 2 陸上競技場 その1d）：電光のタイマーを作り直す。海辺の町の競技場の、フィニッシュ一式に置く（その1c のタイマーは外す。ファイルは残す）。
    /// - 形：架空の大きなタイマー1台。横に長い黄色の箱（幅 2.0×高さ 0.60×奥行 0.25m。相談役の案）を、車輪4つの低い台車に載せる。横に押すための縦の柱（高さ 1.2m）、
    ///   地面を這う線（箱の後ろから、芝の奥へ）。表示は「00:00.00」で止まったまま（光の点の格子。字の形は自分で点で組んだ。ロゴ・メーカー名・ほかの文字はない）。
    /// - 作り方：その1c と同じ流れ。Pipeline/blender/led_timer/led_timer.py（Claude Code が書いた）を Blender 5.2.5 で画面なしで動かし、
    ///   形（OBJ。三角形 592、輪郭の線 0）と絵（筐体 1枚・表示 2枚）を書き出す → Art/Models/Seaside2/LedTimer（OBJ と、材質の名前のファイル LedTimer.mtl）と
    ///   Art/Textures/Seaside2/LedTimer に写す → ここで取り込む（Dan2FinishTimer の型。材質2つの置き換え）。
    /// - 取り込み：1m＝0.25マス、法線は OBJ の物、三角形の並びは OBJ のまま。材質は2つ（筐体 M_Sea2_LedTimer、表示の面 M_Sea2_LedTimerDisplay＝URP/Lit の発光）。
    ///   絵は sRGB・Point・圧縮なし・Clamp・縮小画像あり（Mip Bias −0.5。標準）。1m＝64ドット。
    /// - 向き：取り込んだ形の前（表示の面）は +Z。Blender の左（−X。前から見て左）は、Unity でも前から見て左（＝+X）。押す柱は前から見て左の端。
    /// - 置く所：走路の内側（芝の上）で、フィニッシュの線の延長の上に箱の中心。1レーンの内側の縁（縁石の内＝芝の縁。東の曲走路にかかる所は、中心からの半径で測る）から、
    ///   箱のいちばん近い所（ひさしを含む）まで 1.5m（案）＋★芝の奥へ 1.5m（周回板と重なって見えるので。Deeper の説明）＝3.0m。表示の面を、スタンド（南）と走ってくる選手の側（西）の、まん中の向き（南西。ホームの直線に 45°）へ向ける。
    ///   車輪は芝の面（地面＋0.003マス）の上。
    /// メニュー「PixelCity > 海辺の町（段2） > 電光のタイマーを作り直して置く（その1d。今の SeasideTown に）」。シーン全体の作り直し（Dan2Finish.Place）でも置く。
    /// </summary>
    public static class Dan2LedTimer
    {
        const float U = 0.25f; // 1m（マス）
        public const string ObjectName = "電光のタイマー（その1d。2026-12-19）";
        public const string Prefab = "Sea2_LedTimer";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/LedTimer";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/LedTimer";
        public const string Obj = "LedTimer_Blender525.obj";
        public const string Atlas = "ledtimer_atlas.png", DispBase = "ledtimer_display_base.png", DispEmit = "ledtimer_display_emit.png";
        public const string MatBody = "M_Sea2_LedTimer", MatDisplay = "M_Sea2_LedTimerDisplay";
        public const float Scale = 0.25f;

        // ---- 置き場の数字（m・度。★は自分で決めた値） ----
        /// <summary>1レーンの内側の縁から、箱のいちばん近い所まで（案 約1.5）。</summary>
        public const float Inside = 1.5f;
        /// <summary>★芝の奥へのずらし（フィニッシュの線の延長に沿って）。案の位置（1.5m）では、周回板（支柱・台・縁）が、どのレーンの 10〜40m 手前からも表示の面の一部に重なった。
        /// 0〜3m を 0.5m ずつ試し、0〜3m のどれでも 10m 手前の重なりは残った。20m 以上手前のどのレーンからも重ならない、いちばん小さいずらしが 1.5m（箱は縁から 3.0m）。</summary>
        public const float Deeper = 1.5f;
        /// <summary>向き：形の前（+Z）を南西へ（−135°＝南と西のまん中。ホームの直線に 45°）。</summary>
        public const float Yaw = -135f;
        /// <summary>箱の高さの範囲と、箱の幅の半分（ひさしを含む。押す柱・台車は含めない）。led_timer.py の数字。</summary>
        public const float BoxZ0 = 0.27f, BoxZ1 = 0.888f, BoxHalfW = 1.011f;
        /// <summary>★表示の面の発光の強さ（その1c と同じ）。</summary>
        public const float Emission = 1.5f;

        public static bool Ready => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab") != null;

        [MenuItem("PixelCity/海辺の町（段2）/電光のタイマーを作り直して置く（その1d。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>プレハブを作り、今の SeasideTown のフィニッシュ一式に新しいタイマーを置く（その1c のタイマーは外す）。シーンを保存する。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string> { BuildPrefab() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var fin = top.Find(Dan2Finish.RootName); if (fin == null) return "フィニッシュ一式がない（その1を先に）";
            log.Add(Place(fin, fin.GetComponent<StadiumFinishToggle>()));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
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

        static Material LitMat(string name, Texture2D tex, float smooth)
        {
            string mp = $"{PixelAssetUtil.MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", smooth); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            return mat;
        }

        public static string BuildPrefab()
        {
            string objPath = $"{ModelDir}/{Obj}";
            if (!File.Exists(objPath) || new[] { Atlas, DispBase, DispEmit }.Any(f => !File.Exists($"{TexDir}/{f}"))) return $"タイマー：ファイルがない（{objPath}、{TexDir}）";
            var atlas = ImportTex(Atlas); var dBase = ImportTex(DispBase); var dEmit = ImportTex(DispEmit);
            var body = LitMat(MatBody, atlas, 0.15f);
            BaseShaderGUI.SetMaterialKeywords(body, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(body);
            var disp = LitMat(MatDisplay, dBase, 0.3f);
            disp.SetTexture("_EmissionMap", dEmit); disp.SetColor("_EmissionColor", Color.white * Emission);
            disp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; disp.EnableKeyword("_EMISSION");
            BaseShaderGUI.SetMaterialKeywords(disp, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords); EditorUtility.SetDirty(disp);
            AssetDatabase.SaveAssets();
            var mi = (ModelImporter)AssetImporter.GetAtPath(objPath);
            mi.globalScale = Scale; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
            mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            // OBJ の材質の区切り（usemtl）を残すため、取り込みの材質を、ここで作った2つの材質に置き換える（LedTimer.mtl が OBJ の横に要る。その1c と同じ）
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "LedTimerBody"), body);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "LedTimerDisplay"), disp);
            mi.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault(); if (mesh == null) return "タイマー：OBJ の形が読めない";
            if (mesh.subMeshCount != 2) return $"タイマー：材質の区切りが {mesh.subMeshCount}（2のはず）";
            int dispSub = Enumerable.Range(0, 2).First(i => mesh.GetTriangles(i).Length / 3 == 2);
            var mats = dispSub == 1 ? new[] { body, disp } : new[] { disp, body };
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab", mesh, mats, r => { r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On; });
            var b = mesh.bounds;
            return $"タイマー（{Prefab}：三角形 {mesh.triangles.Length / 3}〔筐体 {mesh.GetTriangles(1 - dispSub).Length / 3}・表示 {mesh.GetTriangles(dispSub).Length / 3}〕、頂点 {mesh.vertexCount}、" +
                   $"外形 幅 {b.size.x / Scale:F3}×奥行 {b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m、表示の区切り {dispSub}、発光 {Emission}）";
        }

        // ================= 置く =================
        /// <summary>点 p（マス）から、1レーンの内側の縁（縁石の内＝芝の縁）までの距離（マス。芝の側が正）。フィニッシュの線より東は、東の曲走路（中心からの半径）で測る。</summary>
        public static float EdgeDist(Vector2 p)
        {
            var c = Dan2Stadium.C; float fx = Dan2Finish.FinishX;
            if (p.x <= fx) return p.y - (c.y - Dan2Stadium.RIn);
            return Dan2Stadium.RIn - Vector2.Distance(p, new Vector2(fx, c.y));
        }

        /// <summary>置いた時の頂点（世界の位置）。box＝箱だけ（ひさしを含む）。</summary>
        public static List<Vector3> WorldVerts(Mesh mesh, Vector3 pos, Quaternion rot, bool box)
        {
            var l = new List<Vector3>();
            foreach (var v in mesh.vertices)
            {
                if (box && (v.y < BoxZ0 * U - 1e-4f || v.y > BoxZ1 * U + 1e-4f || Mathf.Abs(v.x) > BoxHalfW * U + 1e-4f)) continue;
                l.Add(pos + rot * v);
            }
            return l;
        }

        static float RectDist(Vector2 p, Bounds b) { float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.y, 0f, p.y - b.max.z); return Mathf.Sqrt(dx * dx + dz * dz); }

        public static string Place(Transform finRoot, StadiumFinishToggle tg)
        {
            if (!Ready) BuildPrefab();
            // その1c のタイマー（とこの物の前の版）を外す。その1c のファイル（スクリプト・形・絵・プレハブ）は残す
            foreach (var n in new[] { Dan2FinishTimer.ObjectName, ObjectName }) { var old = finRoot.Find(n); if (old != null) Object.DestroyImmediate(old.gameObject); }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab"); if (src == null) return "タイマー：プレハブがない";
            var mesh = src.GetComponent<MeshFilter>().sharedMesh;
            var c = Dan2Stadium.C; float fx = Dan2Finish.FinishX, y = Dan2Stadium.Y0 + 0.003f; var rot = Quaternion.Euler(0, Yaw, 0);
            // 箱の中心を、フィニッシュの線の延長の上で、箱のいちばん近い所が縁から Inside になる所へ（東の曲走路にかかるので、数回くり返して合わせる）
            float want = (Inside + Deeper) * U, zc = c.y - Dan2Stadium.RIn + want + 0.85f * U;
            for (int it = 0; it < 8; it++)
            {
                float near = WorldVerts(mesh, new Vector3(fx, y, zc), rot, true).Min(v => EdgeDist(new Vector2(v.x, v.z)));
                zc += want - near; if (Mathf.Abs(want - near) < 1e-5f) break;
            }
            var pos = new Vector3(fx, y, zc);
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, finRoot); g.name = ObjectName;
            g.transform.SetPositionAndRotation(pos, rot);
            if (tg != null) { tg.added = tg.added.Where(x => x != null && x.name != ObjectName && x.name != Dan2FinishTimer.ObjectName).Append(g).ToArray(); tg.Apply(); EditorUtility.SetDirty(tg); }
            // まわりとの距離（m）
            var all = WorldVerts(mesh, pos, rot, false); var boxV = WorldVerts(mesh, pos, rot, true);
            float boxNear = boxV.Min(v => EdgeDist(new Vector2(v.x, v.z))) / U, allNear = all.Min(v => EdgeDist(new Vector2(v.x, v.z))) / U;
            string Gap(string name) { var t = finRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name); if (t == null) return name + "：なし"; var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return name + "：形なし"; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return $"{name} {all.Min(v => RectDist(new Vector2(v.x, v.z), b)) / U:F2}m"; }
            float west = all.Min(v => v.x), east = all.Max(v => v.x);
            return $"タイマー：中心 {pos.x:F3},{pos.y:F3},{pos.z:F3}（フィニッシュの線の延長の上。1レーンの内側の縁から箱の中心まで {EdgeDist(new Vector2(pos.x, pos.z)) / U:F2}m）、向き {Yaw:F0}°（表示の面は南西）。" +
                   $"箱のいちばん近い所 {boxNear:F2}m、タイマー全体（台車・車輪を含む）のいちばん近い所 {allNear:F2}m。東西の幅 {(west - fx) / U:F2}〜{(east - fx) / U:+0.00;-0.00}m（フィニッシュの線から）。" +
                   $"まわりとの間：{Gap("フィニッシュポスト（内）")}、{Gap("周回板と鐘")}、{Gap("フィニッシュポスト（外）")}。キー 0 で一式ごと出す・消す";
        }
    }
}
