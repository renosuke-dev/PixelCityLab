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
    /// 2026-12-19（指示：Phase 2 陸上競技場 その1c）：海辺の町の競技場の、フィニッシュ一式に、電光のタイマー（架空の横長の箱1台。数字・文字なし）を足す。
    /// - 作り方：その1b の本部テント V4 と同じ流れ。Pipeline/blender/finish_timer/finish_timer.py（Claude Code が書いた）を Blender 5.2.5 で画面なしで動かし、
    ///   形（OBJ。三角形 360、輪郭の線 0）と、絵（筐体の絵 1枚・表示の絵 2枚）を書き出す → Art/Models/Seaside2/FinishTimer（OBJ と、材質の名前のファイル Timer.mtl。Timer.mtl がないと、Unity は材質の区切りを1つにまとめる）と Art/Textures/Seaside2/FinishTimer に写す → ここで取り込む（Dan2HqTent の型）。
    /// - 取り込み：1m＝0.25マス、法線は OBJ の物、三角形の並びは OBJ のまま。材質は2つ（筐体 M_Sea2_FinishTimer、表示の面 M_Sea2_FinishTimerDisplay＝URP/Lit の発光。OBJ の材質を、この2つに置き換えて取り込む）。
    ///   絵は sRGB・Point・圧縮なし・Clamp・★縮小画像あり（Mip Bias −0.5。プロジェクトの標準）。1m＝64ドット（設備の決まり）。
    /// - 向き：Blender の前（−Y）は、OBJ の +Z。Unity の OBJ の取り込みは X を鏡写しにするので、取り込んだ形の前は +Z、Blender の右（+X。前から見て右）は −X。
    /// - 置く所（★案からの値）：フィニッシュの線から進む向きへ 2.5m、走路の外側の縁（東の曲走路の始まり。半径で測る）から外へ 2.0m。
    ///   表示の面を、走ってくる人（2レーンの、フィニッシュの 20m 手前）へ向ける。周回板（芝の側）の反対の側（スタンドの側）。
    /// - 表示：FinishTimerDisplay（キー ^ で T1・T2・T3）。出す・消す：キー 0（フィニッシュ一式と一緒）。
    /// 2026-12-19（その1d）：本人が形・表示・位置を決め直したので、競技場からは外した（Dan2Finish.Place は Dan2LedTimer を置く。Dan2LedTimer.Place がこの物を消す）。
    /// メニューは外した。ファイル（このコード・FinishTimerDisplay・finish_timer.py・形・絵・プレハブ Sea2_FinishTimer）は残す。キー ^ は、どの物にも付いていない。
    /// </summary>
    public static class Dan2FinishTimer
    {
        const float U = 0.25f; // 1m（マス）
        public const string ObjectName = "電光のタイマー（その1c。2026-12-19）";
        public const string Prefab = "Sea2_FinishTimer";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/FinishTimer";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/FinishTimer";
        public const string Obj = "FinishTimer_Blender525.obj";
        public const string Atlas = "finishtimer_atlas.png", DispBase = "finishtimer_display_base.png", DispEmit = "finishtimer_display_emit.png";
        public const string MatBody = "M_Sea2_FinishTimer", MatDisplay = "M_Sea2_FinishTimerDisplay";
        /// <summary>OBJ の 1（m）を、0.25マスにする。</summary>
        public const float Scale = 0.25f;

        // ---- 置き場の数字（m。★は自分で決めた値） ----
        public const float After = 2.5f, Out = 2.0f, AimBefore = 20f; // フィニッシュの先、走路の外側の縁から外、向ける先（2レーンの、フィニッシュの手前）
        /// <summary>★表示の面の発光の強さ（発光の絵の色に掛ける）。</summary>
        public const float Emission = 1.5f;

        public static readonly FinishTimerDisplay.Version[] Versions =
        {
            new FinishTimerDisplay.Version { label = "T1 光の点の列（点が左から右へ増える・横の丸い灯りが点滅）", column = 0, frames = 8, seconds = 0.5f },
            new FinishTimerDisplay.Version { label = "T2 円の光の点（目盛りのない円の上を、光の点が回る）", column = 1, frames = 8, seconds = 0.5f },
            new FinishTimerDisplay.Version { label = "T3 上下2本の帯（上の帯が伸びる・下の帯は止まったまま）", column = 2, frames = 8, seconds = 0.75f },
        };

        public static bool Ready => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab") != null;

        // 2026-12-19（その1d）：競技場には置かなくなった（作り直した物は Dan2LedTimer）。メニューは外し、ファイル・プレハブ・形・絵は残す（比べ用に BuildPrefab は使える）。

        /// <summary>プレハブを作り、今の SeasideTown のフィニッシュ一式にタイマーを置く。本部テントの版を、始めの版（V4）にそろえる。シーンを保存する。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string> { BuildPrefab() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            var fin = top.Find(Dan2Finish.RootName); if (fin == null) return "フィニッシュ一式がない（その1を先に）";
            var sw = fin.GetComponentInChildren<HqTentVersions>(true);
            if (sw != null) { sw.Set(Dan2HqTent.StartIndex); EditorUtility.SetDirty(sw); log.Add("本部テントの版：始めは " + sw.Label); }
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
            // 材質の取り込みを「なし」にすると、OBJ の材質の区切り（usemtl）が1つにまとまる（その1b のテントは材質1つなので起きなかった）。
            // 区切りを残すため、取り込みの材質を、ここで作った2つの材質に置き換える（OBJ の材質の名前 TimerBody・TimerDisplay で）。
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "TimerBody"), body);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "TimerDisplay"), disp);
            mi.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault(); if (mesh == null) return "タイマー：OBJ の形が読めない";
            if (mesh.subMeshCount != 2) return $"タイマー：材質の区切りが {mesh.subMeshCount}（2のはず）";
            // 表示の面の区切り（三角形 2）を探す（OBJ の usemtl の順。筐体が先）
            int dispSub = Enumerable.Range(0, 2).First(i => mesh.GetTriangles(i).Length / 3 == 2);
            var mats = dispSub == 1 ? new[] { body, disp } : new[] { disp, body };
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab", mesh, mats, r =>
            {
                r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                var d = r.GetComponent<FinishTimerDisplay>(); if (d == null) d = r.AddComponent<FinishTimerDisplay>();
                d.versions = Versions.Select(v => new FinishTimerDisplay.Version { label = v.label, column = v.column, frames = v.frames, seconds = v.seconds }).ToArray();
                d.index = 0; d.displaySlot = dispSub; d.step = new Vector2(72f / 256f, 24f / 256f); d.target = r.GetComponent<MeshRenderer>();
            });
            var b = mesh.bounds;
            return $"タイマー（{Prefab}：三角形 {mesh.triangles.Length / 3}〔筐体 {mesh.GetTriangles(1 - dispSub).Length / 3}・表示 {mesh.GetTriangles(dispSub).Length / 3}〕、頂点 {mesh.vertexCount}、" +
                   $"外形 幅 {b.size.x / Scale:F3}×奥行 {b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m、表示の区切り {dispSub}、発光 {Emission}）";
        }

        // ================= 置く =================
        /// <summary>タイマーの位置（マス）：フィニッシュの線から進む向きへ After、走路の外側の縁（東の曲走路。中心からの半径）から外へ Out。</summary>
        public static Vector2 Pos
        {
            get
            {
                var c = Dan2Stadium.C; float fx = Dan2Finish.FinishX, x = fx + After * U, r = Dan2Stadium.ROut + Out * U;
                return new Vector2(x, c.y - Mathf.Sqrt(r * r - (x - fx) * (x - fx)));
            }
        }
        /// <summary>表示の面を向ける先（2レーンの、フィニッシュの 20m 手前）。</summary>
        public static Vector2 Aim => new Vector2(Dan2Finish.FinishX - AimBefore * U, Dan2Stadium.C.y - (Dan2Stadium.InnerR + 1.5f * Dan2Stadium.Lane));

        public static string Place(Transform finRoot, StadiumFinishToggle tg)
        {
            if (!Ready) BuildPrefab();
            var old = finRoot.Find(ObjectName); if (old != null) Object.DestroyImmediate(old.gameObject);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{Prefab}.prefab"); if (src == null) return "タイマー：プレハブがない";
            var p = Pos; var d = (Aim - p).normalized; float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; // 形の前（+Z）を、向ける先へ
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src, finRoot); g.name = ObjectName;
            g.transform.SetPositionAndRotation(new Vector3(p.x, SeasidePlan.Hg(p.x, p.y), p.y), Quaternion.Euler(0, yaw, 0));
            if (tg != null) { tg.added = tg.added.Where(x => x != null && x.name != ObjectName).Append(g).ToArray(); tg.Apply(); EditorUtility.SetDirty(tg); }
            var c = Dan2Stadium.C; float fx = Dan2Finish.FinishX;
            float edge = Vector2.Distance(p, new Vector2(fx, c.y)) - Dan2Stadium.ROut;
            return $"タイマー：中心 {p.x:F3},{p.y:F3}（フィニッシュの線の {(p.x - fx) / U:F2}m 先、走路の外側の縁から {edge / U:F2}m 外）、向き {yaw:F1}°（表示の面を 2レーンの {AimBefore}m 手前へ）。キー ^ で T1・T2・T3、キー 0 で一式ごと出す・消す";
        }
    }
}
