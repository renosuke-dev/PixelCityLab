using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 AIの形の試し（設備1つ）：自動販売機「AIの形」（Vending01_AI_T3）の Prefab を作る。比べるためだけ（Sample4_Town だけに置く）。
    /// Blender の Pipeline/blender/ai_pixel_vending.py（bash から動かす）で書き出した FBX（部品 Body 1つ、正面は −Z）と絵を読む。今の自動販売機（Vending01_C3）の物は変えない。
    /// 光の作り（PropGlowsC3 の「自動販売機」）は使わない。窓の中は、材質を分けてある（M_Vending01_AI_T3_Window）。
    /// </summary>
    public static class Sample4Vending
    {
        public const string Name = "Vending01_AI_T3";
        public const string ModelDir = PixelAssetUtil.ModelFolder + "/Props/Blender";
        const string TexRel = "Props/Blender/" + Name + ".png";
        /// <summary>材質の枠（Blender の材質の名前）と、つや。★塗装・黒い樹脂は今の自動販売機の塗装（M_C3_Paint…）、窓は今の正面の絵（M_SignVendingD）、金属は作り込みの見本の銀（M_PaintSilverD）と同じ値。</summary>
        static readonly (string slot, float smooth)[] Slots = { ("Paint", 0.25f), ("Trim", 0.25f), ("Window", 0.35f), ("Metal", 0.45f) };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/自動販売機（AIの形）の Prefab を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            string fbx = ModelDir + "/" + Name + ".fbx", tp = PixelAssetUtil.TextureFolder + "/" + TexRel;
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(tp, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            PixelDensitySettings.Set(tex, BlenderCars.DotsPerUnit);
            var mats = Slots.ToDictionary(s => s.slot, s => CornerBuilder.Lit($"M_{Name}_{s.slot}", TexRel, Color.white, s.smooth));

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentInChildren<MeshFilter>();
            var mesh = src.sharedMesh; var srcMats = src.GetComponent<MeshRenderer>().sharedMaterials;
            string path = $"{PixelAssetUtil.PrefabFolder}/{Name}.prefab";
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Name);
            try
            {
                var mf = root.GetComponent<MeshFilter>(); if (mf == null) mf = root.AddComponent<MeshFilter>();
                var mr = root.GetComponent<MeshRenderer>(); if (mr == null) mr = root.AddComponent<MeshRenderer>();
                mf.sharedMesh = mesh; mr.sharedMaterials = srcMats.Select(m => mats[m.name]).ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();

            var b = mesh.bounds; var t = src.transform;
            var log = new List<string>
            {
                $"Prefab：{path}、絵 {tex.width}×{tex.height} {tex.filterMode}・ミップ {tex.mipmapCount}",
                $"  変換：位置 {t.localPosition}、回転 {t.localRotation.eulerAngles}、大きさ {t.localScale}",
                $"  外枠（m）：幅 {b.size.x * 4f:F4}・高さ {b.size.y * 4f:F4}・奥行き {b.size.z * 4f:F4}、x {b.min.x * 4f:F3}〜{b.max.x * 4f:F3}、y {b.min.y * 4f:F3}〜、z {b.min.z * 4f:F3}〜{b.max.z * 4f:F3}",
                $"  点検：{VehicleShell2.CheckMesh(mesh).Text}、向きの長さ 0 の頂点 {mesh.normals.Count(n => float.IsNaN(n.x) || n.sqrMagnitude < 1e-6f)}",
                $"  材質（三角形）：{string.Join("・", srcMats.Select((m, i) => m.name + " " + mesh.GetTriangles(i).Length / 3))}",
            };
            return string.Join("\n", log);
        }
    }
}
