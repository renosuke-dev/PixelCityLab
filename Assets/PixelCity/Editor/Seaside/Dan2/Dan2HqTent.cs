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
    /// 2026-12-19（指示：Phase 2 陸上競技場 その1b 本部テントの作り方の比べ）：海辺の町の競技場の本部テントを、版 V0〜V4 にして、
    /// 同じ位置・同じ向きで キー −（マイナス）で順に切り替える（HqTentVersions。フィニッシュ一式の根の子「本部テントの版」に付く。キー 0 は、その親ごと出す・消す）。
    /// - V0：その1の本部席（Sea2_HqTent。テント・机・椅子と縁の線。そのまま）。
    /// - V1：V0 のテントの形から、縁の線だけを外した物（Sea2_HqTentV1）。机と椅子は、縁の線つきの別のプレハブ（Sea2_HqDesk。その1と同じ作り）。
    /// - V2・V3：ChatGPT が Blender 4.3.2 のスクリプトで作った試作（ZIP の thin・model。脚 0.04・0.07m）の OBJ と絵を、そのまま取り込んだ物（ア）。
    ///   絵の、妻（三角の面）の「文字のように見える四角の列」は、取り込むときに、まわりの色で塗る（CleanTextRow）。
    /// - V4：同じスクリプトを Blender 5.2.5 で動かして作り直した物（脚 0.07m。イ）。その列を描く1行を外した写し：Pipeline/blender/hq_tent/tent_study_notext.py。
    /// 取り込みの設定（実装メモ 1.1・README のとおり）：1m＝0.25マス、法線は OBJ の物、材質は URP/Lit 1つ（白・金属 0・滑らかさ 0.1・不透明・影あり）、
    /// 絵は sRGB・Point・圧縮なし・縮小画像なし・Clamp（★プロジェクトの標準〔縮小画像あり・Mip Bias −0.5〕と違う）。2026-12-19 その1c：V4 だけ、標準（縮小画像あり・Mip Bias −0.5）にした（全体の斜め上で、カメラを少し動かしたときの明るさの変わりが、縮小画像なしは約1.9倍。Imported.mips）。縁の線は付けない。三角形の並びは OBJ のまま（最適化しない）。
    /// 元の OBJ と絵：SourceArt/3D原案/設備_本部テント/ の ZIP（変えない）。Art/Models/Seaside2/HqTent と Art/Textures/Seaside2/HqTent に、名前を変えて写した。
    /// 2026-12-19（その1c。本人の決定：本部テントは V4）：再生の始めの版を V4 にした（StartIndex。作り直しても V4）。V0〜V3 は、キー − の切り替えに残す。
    /// </summary>
    public static class Dan2HqTent
    {
        /// <summary>再生の始めに出す版（2026-12-19 その1c から V4。本人の決定）。</summary>
        public const int StartIndex = 4;
        public const string HolderName = "本部テントの版（その1b。2026-12-19）";
        public const string HqName = "本部席（テント・長机・椅子）";
        public const string Desk = "Sea2_HqDesk", TentV1 = "Sea2_HqTentV1";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Seaside2/HqTent";
        public const string TexDir = PixelAssetUtil.TextureFolder + "/Seaside2/HqTent";
        /// <summary>OBJ の 1（m）を、0.25マスにする。</summary>
        public const float Scale = 0.25f;

        public sealed class Imported { public string ver, prefab, obj, png, mat; public bool cleanRow, mips; }
        public static readonly Imported[] Imports =
        {
            new Imported { ver = "V2", prefab = "Sea2_HqTentV2", obj = "HqTent_V2_ChatGPT_thin.obj", png = "hqtent_atlas_v2_chatgpt_thin.png", mat = "M_Sea2_HqTentV2", cleanRow = true },
            new Imported { ver = "V3", prefab = "Sea2_HqTentV3", obj = "HqTent_V3_ChatGPT_model.obj", png = "hqtent_atlas_v3_chatgpt_model.png", mat = "M_Sea2_HqTentV3", cleanRow = true },
            new Imported { ver = "V4", prefab = "Sea2_HqTentV4", obj = "HqTent_V4_Blender525.obj", png = "hqtent_atlas_v4_blender525.png", mat = "M_Sea2_HqTentV4", cleanRow = false, mips = true },
        };

        public static readonly string[] Labels =
        {
            "V0 今のテント（その1。脚 0.04m・縁の線つき）",
            "V1 今のテントから縁の線だけ外す",
            "V2 ChatGPT の試作 thin（脚 0.04m）",
            "V3 ChatGPT の試作 model（脚 0.07m）",
            "V4 同じスクリプトを Blender 5.2.5 で作り直し（脚 0.07m）",
        };

        public static IEnumerable<string> PrefabNames => new[] { Desk, TentV1 }.Concat(Imports.Select(i => i.prefab));
        public static bool Ready => PrefabNames.All(p => AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{p}.prefab") != null);

        [MenuItem("PixelCity/海辺の町（段2）/本部テントの版を作って置く（その1b。今の SeasideTown に）")]
        static void Menu() { SeasideCompact.On = true; Debug.Log("[PixelCity] " + Apply()); }

        /// <summary>プレハブを作り、今の SeasideTown の本部席を版の親の下へ移して、版を置く（給水の机が残っていれば消す）。シーンを保存する。</summary>
        public static string Apply()
        {
            SeasideCompact.On = true; SeasidePlan.Prepare();
            var log = new List<string> { BuildPrefabs() };
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != SeasideBuilder.ScenePath) scene = EditorSceneManager.OpenScene(SeasideBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(g => g.name == SeasideBuilder.Root);
            var top = root.transform.Find("段2の設備（2026-12-11）"); if (top == null) return "段2の設備がない（段2を先に）";
            // 給水の机（2026-12-19 から置かない）
            var water = top.GetComponentsInChildren<Transform>(true).Where(t => t.name == "給水の机").ToList();
            foreach (var t in water) Object.DestroyImmediate(t.gameObject);
            log.Add($"給水の机を消した：{water.Count}");
            var fin = top.Find(Dan2Finish.RootName); if (fin == null) return "フィニッシュ一式がない（その1を先に）";
            var holder = fin.Find(HolderName);
            var hq = (holder != null ? holder : fin).Find(HqName); if (hq == null) return "本部席がない";
            log.Add(Place(fin, fin.GetComponent<StadiumFinishToggle>(), hq));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        // ================= プレハブ =================
        public static string BuildPrefabs()
        {
            var m = Dan2Finish.Mats(); string F = Dan2Buildings.Folder; var log = new List<string>();
            var kd = Dan2Finish.HqKitEmpty(m); Dan2Finish.HqDeskPart(kd); kd.SavePrefab(Desk, F, null, true); CornerC3.Edges(Desk);
            log.Add($"{Desk}（本体 {Dan2Finish.Tris(Desk, false)}・縁の線 {Dan2Finish.Tris(Desk, true)}）");
            var kt = Dan2Finish.HqKitEmpty(m); Dan2Finish.HqTentPart(kt); kt.SavePrefab(TentV1, F, null, true);
            log.Add($"{TentV1}（本体 {Dan2Finish.Tris(TentV1, false)}・縁の線 {Dan2Finish.Tris(TentV1, true)}）");
            foreach (var im in Imports) log.Add(ImportOne(im));
            return "本部テントの版のプレハブ：" + string.Join("、", log);
        }

        static string ImportOne(Imported im)
        {
            string objPath = $"{ModelDir}/{im.obj}", pngPath = $"{TexDir}/{im.png}";
            if (!File.Exists(objPath) || !File.Exists(pngPath)) return $"{im.ver}：ファイルがない（{objPath}、{pngPath}）";
            // 絵（ア：文字のように見える列を、まわりの色で塗る）
            int painted = im.cleanRow ? CleanTextRow(pngPath) : 0;
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = im.mips;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.wrapMode = TextureWrapMode.Clamp; ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaSource = TextureImporterAlphaSource.None; ti.mipMapBias = im.mips ? -0.5f : 0f; ti.SaveAndReimport();
            // 形
            var mi = (ModelImporter)AssetImporter.GetAtPath(objPath);
            mi.globalScale = Scale; mi.useFileScale = true; mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.isReadable = true; mi.optimizeMeshPolygons = false; mi.optimizeMeshVertices = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(objPath).OfType<Mesh>().FirstOrDefault(); if (mesh == null) return $"{im.ver}：OBJ の形が読めない";
            // 材質（URP/Lit 1つ）
            string mp = $"{PixelAssetUtil.MaterialFolder}/{im.mat}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = im.mat }; AssetDatabase.CreateAsset(mat, mp); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.1f); mat.SetFloat("_Surface", 0f); mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Back); mat.SetFloat("_ReceiveShadows", 1f); mat.SetFloat("_CastShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(mat, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(mat);
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{im.prefab}.prefab", mesh, new[] { mat }, r => r.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On);
            var b = mesh.bounds;
            return $"{im.ver}（{im.prefab}：三角形 {mesh.triangles.Length / 3}、頂点 {mesh.vertexCount}、外形 幅 {b.size.x / Scale:F3}×奥行 {b.size.z / Scale:F3}×高さ {b.size.y / Scale:F3}m、下の端 {b.min.y / Scale:F4}m、絵の塗り直し {painted}画素）";
        }

        /// <summary>
        /// 試作の絵の、妻（三角の面）の「文字のように見える四角の列」を、まわりの色（E5D5B0）で塗る（ア）。
        /// 列は、絵の左下から u 103〜143・v 163〜166 の B6A587 の四角（1行 32画素×4行）。妻のまん中の縫い目（u 123）は残す。もう塗った絵では、何もしない。
        /// </summary>
        public static int CleanTextRow(string pngPath)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                t.LoadImage(File.ReadAllBytes(pngPath));
                var px = t.GetPixels32(); int w = t.width, n = 0;
                for (int v = 163; v <= 166; v++)
                    for (int u = 103; u <= 143; u++)
                    {
                        if (u == 123) continue;
                        int i = v * w + u; var c = px[i];
                        if (c.r == 0xB6 && c.g == 0xA5 && c.b == 0x87) { px[i] = new Color32(0xE5, 0xD5, 0xB0, 255); n++; }
                    }
                if (n > 0) { t.SetPixels32(px); t.Apply(); File.WriteAllBytes(pngPath, t.EncodeToPNG()); }
                return n;
            }
            finally { Object.DestroyImmediate(t); }
        }

        // ================= 置く =================
        /// <summary>本部席（hq）を、版の親の下へ移し、版の物（机と椅子、V1〜V4 のテント）を同じ位置・向きに置く。キー 0 の出す・消す物を、本部席から版の親に替える。</summary>
        public static string Place(Transform finRoot, StadiumFinishToggle tg, Transform hq)
        {
            if (!Ready) BuildPrefabs();
            var old = finRoot.Find(HolderName);
            if (old != null) { hq.SetParent(finRoot, true); Object.DestroyImmediate(old.gameObject); }
            var holder = new GameObject(HolderName); holder.transform.SetParent(finRoot, false); holder.transform.localPosition = new Vector3(3.2250023f, 0f, 0f); // 2026-12-20 に本部テントを東へ 12.9m 動かしたときの、親の位置（中の物の位置は、変わらない）
            hq.SetParent(holder.transform, true);
            GameObject Put(string pf, string label)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{pf}.prefab");
                var g = (GameObject)PrefabUtility.InstantiatePrefab(src, holder.transform); g.name = label;
                g.transform.SetPositionAndRotation(hq.position, hq.rotation); return g;
            }
            var desk = Put(Desk, "長机と椅子（V1〜。その1と同じ作り）");
            var list = new List<HqTentVersions.Version>
            {
                new HqTentVersions.Version { label = Labels[0], show = new[] { hq.gameObject } },
                new HqTentVersions.Version { label = Labels[1], show = new[] { desk, Put(TentV1, "テント V1（今のテント・縁の線なし）") } },
            };
            for (int i = 0; i < Imports.Length; i++)
                list.Add(new HqTentVersions.Version { label = Labels[2 + i], show = new[] { desk, Put(Imports[i].prefab, $"テント {Imports[i].ver}（{Labels[2 + i].Substring(3)}）") } });
            var sw = holder.AddComponent<HqTentVersions>(); sw.versions = list.ToArray(); sw.index = Mathf.Min(StartIndex, list.Count - 1); sw.Apply(); EditorUtility.SetDirty(sw);
            if (tg != null)
            {
                tg.added = tg.added.Where(g => g != null && g != hq.gameObject).Append(holder).ToArray();
                tg.Apply(); EditorUtility.SetDirty(tg);
            }
            return $"本部テントの版：{list.Count}（キー −。始めは V{sw.index}）。机と椅子は V1〜V{list.Count - 1} で共通";
        }
    }
}
