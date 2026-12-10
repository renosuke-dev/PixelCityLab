using System.Collections.Generic;
using System.Linq;
using System.Text;
using PixelCity.BoardGpu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 塊F：カメラを向く板と風の計算を、GPU の側へ移せるかの調査。試験用のシーンを作る（標準・塊A〜E の候補には入れない）。
    /// ★試験用のシーン：Scenes/Candidates/BoardGpu_Town.unity（新しい標準の静止の街 StandardTown の複製）。
    /// PixelBillboards を持つ物すべてに PixelBillboardsGpu を足し、試作のシェーダー（PixelCity/BoardGpuLit。2026-12-10 に名前から Test を外した）の素材を作る。9キーで今の標準（CPU）と切り替える。
    /// </summary>
    public static class BoardGpuBuilder
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/BoardGpu_Town.unity";
        public const string MatFolder = "Assets/PixelCity/Materials/BoardGpu";
        public const string ShaderPath = "Assets/PixelCity/Shaders/BoardGpu/PixelBoardGpuLit.shader";
        public const string Root = "板の計算の試作（2026-12-09）";

        [MenuItem("PixelCity/板の計算の試作（2026-12-09）/試験用のシーンを作る（塊F）")]
        public static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            TownLabBuilder.CopySceneKeepGuid(StandardTownC3.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) return "試作のシェーダーがない：" + ShaderPath;
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/PixelCity/Materials", "BoardGpu");
            foreach (var old in scene.GetRootGameObjects().Where(x => x.name == Root).ToList()) Object.DestroyImmediate(old);
            var root = new GameObject(Root); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            string crops = AddOuterCrops(root.transform);
            var cache = new Dictionary<Material, Material>(); int boards = 0, sgMats = 0;
            foreach (var pb in Object.FindObjectsByType<PixelBillboards>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                var g = pb.GetComponent<PixelBillboardsGpu>(); if (g == null) g = pb.gameObject.AddComponent<PixelBillboardsGpu>();
                int n = pb.materials.Length;
                g.gpuMaterials = new Material[n]; g.sgWind = new bool[n]; g.sgWindParams = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var src = pb.materials[i]; if (src == null) continue;
                    bool sg = src.shader != null && src.shader.name.Contains("SG_PixelWindLit");
                    g.sgWind[i] = sg;
                    if (sg) g.sgWindParams[i] = new Vector3(src.GetFloat("_WindAmplitudeDots"), src.GetFloat("_WindDotsPerUnit"), src.GetFloat("_WindFrequency"));
                    if (!cache.TryGetValue(src, out var gm)) { gm = GpuMaterial(src, shader, sg); cache[src] = gm; if (sg) sgMats++; }
                    g.gpuMaterials[i] = gm;
                }
                EditorUtility.SetDirty(g); boards++;
            }
            root.AddComponent<BoardGpuSwitch>();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            return $"板の計算の試作：板の物 {boards}、試作の素材 {cache.Count}（草の風のシェーダーから {sgMats}）、{crops}、保存 {ScenePath}";
        }


        public const string CropsName = "外周の作物の列（余裕の計測用。ふだんは隠す）";

        /// <summary>F-4 の余裕：外周の畑 8つに、作物の列を、街の中の畑と同じ並べ方（TownShapeDecor）で置く。4つの組に順に分け（25%ずつ）、ふだんは隠す。</summary>
        static string AddOuterCrops(Transform root)
        {
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var hedge = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Hedge01.prefab");
            var par = new GameObject(CropsName); par.transform.SetParent(root, false);
            var groups = Enumerable.Range(0, 4).Select(i => { var g = new GameObject($"組 {i + 1}（25%）"); g.transform.SetParent(par.transform, false); g.SetActive(false); return g.transform; }).ToArray();
            int n = 0, fields = 0;
            foreach (var f in B.L.areas.Where(a => a.kind == ShapeAreaKind.Field && a.name.StartsWith("外周の")))
            {
                fields++;
                float x0 = f.poly.Min(p => p.x) + 0.3f, x1 = f.poly.Max(p => p.x) - 0.3f, z0 = f.poly.Min(p => p.y) + 0.35f, z1 = f.poly.Max(p => p.y) - 0.35f;
                for (float z = z0; z <= z1; z += 0.55f)
                    for (float x = x0; x + 0.5f <= x1; x += 0.6f)
                    {
                        if (!f.Contains(new Vector2(x, z))) continue;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(hedge, groups[n % 4]);
                        go.transform.SetPositionAndRotation(new Vector3(x, 0.005f, z), Quaternion.identity); go.transform.localScale = new Vector3(0.55f, 0.45f, 0.35f);
                        go.name = $"作物（{f.name}）"; n++;
                    }
            }
            return $"外周の作物の列 {n}（畑 {fields}、4つの組、隠す）";
        }

        /// <summary>元の素材と同じ値で、試作のシェーダーの素材を作る（アセット）。URP Lit はそのまま写す。草の風のシェーダーは、同じ値を Lit の名前へ移す。</summary>
        public static Material GpuMaterial(Material src, Shader shader, bool sg)
        {
            string path = $"{MatFolder}/M_BoardGpu_{src.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (!sg)
            {
                var keys = src.shaderKeywords;
                if (isNew) m = new Material(src); else m.CopyPropertiesFromMaterial(src);
                m.shader = shader; m.shaderKeywords = keys; m.renderQueue = src.renderQueue;
            }
            else
            {
                if (isNew) m = new Material(shader); else m.shader = shader;
                var tex = src.GetTexture("_BaseMap"); m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap")); m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
                m.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                m.SetFloat("_Cutoff", src.GetFloat("_Cutoff"));
                if (src.HasProperty("_Metallic")) m.SetFloat("_Metallic", src.GetFloat("_Metallic"));
                if (src.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
                m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.SetFloat("_ReceiveShadows", 1f);
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            m.enableInstancing = src.enableInstancing;
            m.name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>F-1：今の板の仕組みの棚卸し（開いているシーン）。種類ごとの物の数・板の数・頂点の数・毎フレームの計算。</summary>
        [MenuItem("PixelCity/板の計算の試作（2026-12-09）/板の棚卸し（塊F）")]
        public static void MenuInventory() => Debug.Log("[PixelCity] " + Inventory());

        public static string Inventory()
        {
            var rows = new Dictionary<string, (int objs, int cards, int verts, int shadow, int renderer, int hide, string facing, string wind, string mats)>();
            foreach (var pb in Object.FindObjectsByType<PixelBillboards>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (!pb.isActiveAndEnabled && pb.GetComponent<PixelBillboardsGpu>() == null) continue;
                string kind = Kind(pb);
                bool bulge = pb.depthBulge > 0f; int g = bulge ? Mathf.Max(1, pb.grid) : 1; int vpc = (g + 1) * (g + 1);
                string wind = (pb.windSwayDots > 0f || pb.windGroupDots > 0f || pb.windAmplitudeDots > 0f) ? $"板の風（しなり {pb.windSwayDots}・組 {pb.windGroupDots}・細かい {pb.windAmplitudeDots} ドット）" : "板の風なし";
                bool sg = pb.materials.Any(m => m != null && m.shader != null && m.shader.name.Contains("SG_PixelWindLit"));
                if (sg) wind += "＋草のシェーダーの風";
                string facing = (pb.facing == PixelBillboards.FacingMode.Camera ? "カメラ" : "縦軸") + (bulge ? $"・ふくらみ {pb.depthBulge}（格子 {g}）" : "");
                string mats = string.Join("／", pb.materials.Where(m => m != null).Select(m => m.shader.name.Replace("Universal Render Pipeline/", "URP ").Replace("Shader Graphs/", "")).Distinct());
                rows.TryGetValue(kind, out var r);
                r.objs++; r.cards += pb.cards.Count; r.verts += pb.cards.Count * vpc; if (pb.castShadows != ShadowCastingMode.Off) r.shadow++; if (pb.drawWithRenderer) r.renderer++; if (pb.hideBelowPixelsPerUnit > 0f) r.hide++;
                r.facing = r.facing == null || r.facing == facing ? facing : r.facing + "・ほか"; r.wind = r.wind == null || r.wind == wind ? wind : r.wind + "／" + wind; r.mats = mats;
                rows[kind] = r;
            }
            var sb = new StringBuilder();
            sb.AppendLine("| 種類（親の名前） | 物 | 板 | 頂点 | 向け方 | 風 | 素材 | 影を落とす物 | MeshRenderer で描く物 | 小さいと描かない物 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var kv in rows.OrderByDescending(k => k.Value.verts))
                sb.AppendLine($"| {kv.Key} | {kv.Value.objs} | {kv.Value.cards} | {kv.Value.verts} | {kv.Value.facing} | {kv.Value.wind} | {kv.Value.mats} | {kv.Value.shadow} | {kv.Value.renderer} | {kv.Value.hide} |");
            sb.AppendLine($"| 計 | {rows.Values.Sum(r => r.objs)} | {rows.Values.Sum(r => r.cards)} | {rows.Values.Sum(r => r.verts)} | | | | {rows.Values.Sum(r => r.shadow)} | {rows.Values.Sum(r => r.renderer)} | {rows.Values.Sum(r => r.hide)} |");
            int people = Object.FindObjectsByType<PersonBillboard>(FindObjectsSortMode.None).Length;
            sb.AppendLine($"人物の板（PersonBillboard）：{people}");
            return sb.ToString();
        }

        static string Kind(PixelBillboards pb)
        {
            var t = pb.transform; string n = t.name;
            for (var p = t.parent; p != null; p = p.parent) { if (p.parent == null) break; n = p.name; }
            return System.Text.RegularExpressions.Regex.Replace(n, @"\s*\(\d+\)|[0-9_]+$", "");
        }
    }
}
