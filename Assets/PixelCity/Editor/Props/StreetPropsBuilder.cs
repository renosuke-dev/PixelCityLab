using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// StreetPropsSpec（設定値）から設備の Prefab を作る（2026-12-07 建物と設備）。
    /// メッシュは Art/Models/Props/（名前）_Mesh.asset、Prefab は Prefabs/（名前）.prefab。
    /// 作り直しはメニュー「PixelCity > 設備を再生成」。どれも動かない（風で揺らさない）。
    /// </summary>
    public static partial class StreetPropsBuilder
    {
        public const string SpecPath = PixelAssetUtil.ModelFolder + "/StreetProps_Spec.asset";
        const string MeshFolder = PixelAssetUtil.ModelFolder + "/Props";
        const float Dot = StreetPropsSpec.Dot;

        [MenuItem("PixelCity/設備を再生成")]
        public static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static StreetPropsSpec LoadOrCreate()
        {
            var spec = AssetDatabase.LoadAssetAtPath<StreetPropsSpec>(SpecPath);
            if (spec != null) return spec;
            spec = ScriptableObject.CreateInstance<StreetPropsSpec>();
            AssetDatabase.CreateAsset(spec, SpecPath);
            return spec;
        }

        /// <summary>塗装の色のマテリアル（paint_base_01 に色を掛ける。下地の平均の明るさ約0.85で割って、画面の色を指定の色に近づける）。</summary>
        public static Material Paint(string name, Color c, float smoothness = 0.25f)
        {
            var col = new Color(Mathf.Min(1f, c.r / 0.85f), Mathf.Min(1f, c.g / 0.85f), Mathf.Min(1f, c.b / 0.85f), 1f);
            bool isNew = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat") == null;
            var m = PixelAssetUtil.EnsureLitMaterial(name, "paint_base_01.png", col);
            if (isNew) { m.SetFloat("_Smoothness", smoothness); EditorUtility.SetDirty(m); }
            return m;
        }

        static void EnsureMaterials(StreetPropsSpec s)
        {
            bool c = false;
            if (s.furnitureMaterial == null) { s.furnitureMaterial = Paint("M_PaintWoodLight", s.furnitureColor); c = true; }
            if (s.furnitureFrameMaterial == null) { s.furnitureFrameMaterial = Paint("M_PaintCream", s.furnitureFrameColor); c = true; }
            if (s.poleMaterial == null) { s.poleMaterial = Paint("M_PaintCharcoal", s.poleColor); c = true; }
            if (s.concreteMaterial == null) { s.concreteMaterial = Paint("M_PaintConcrete", s.concreteColor, 0.1f); c = true; }
            if (s.canopyMaterial == null) { s.canopyMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_Awning.mat"); c = true; }
            c |= EnsureStreetMaterials(s);
            if (c) EditorUtility.SetDirty(s);
        }

        public static string BuildAll()
        {
            var s = LoadOrCreate();
            EnsureMaterials(s);
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Props");
            var log = new List<string>
            {
                Save("CafeTableSet01", BuildTableSet(s), s.furnitureMaterial, s.furnitureFrameMaterial),
                Save("Parasol01", BuildParasol(s), s.poleMaterial, s.canopyMaterial, s.concreteMaterial),
            };
            log.AddRange(BuildStreet(s));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static string Save(string name, PixelMeshBuilder b, params Material[] materials)
        {
            materials = b.KeepUsed(materials);
            var mesh = PixelAssetUtil.SaveMesh(b, $"{MeshFolder}/{name}_Mesh.asset");
            var prefab = PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, materials);
            return $"{AssetDatabase.GetAssetPath(prefab)}（三角形 {mesh.triangles.Length / 3}）";
        }

        // ---- 塊A：カフェのテーブルと椅子、パラソル ----

        /// <summary>丸いテーブル（1本脚）と、両わき（±X）の椅子2脚。原点はテーブルの中心の地面。</summary>
        static PixelMeshBuilder BuildTableSet(StreetPropsSpec s)
        {
            var b = new PixelMeshBuilder(2);
            // テーブル：台座（半径8ドット、高さ2ドット）、柱、天板。天板は明るい木の色（0番）、脚は生成り（1番）
            PropMesh.Cylinder(b, 1, Vector3.zero, 8 * Dot, 7 * Dot, 2 * Dot, 8);
            PropMesh.Cylinder(b, 1, new Vector3(0f, 2 * Dot, 0f), 1.5f * Dot, 1.5f * Dot, s.tableHeight - s.tableTop - 2 * Dot, 6, false);
            PropMesh.Cylinder(b, 0, new Vector3(0f, s.tableHeight - s.tableTop, 0f), s.tableRadius, s.tableRadius, s.tableTop, 12, true, true);
            foreach (int side in new[] { -1, 1 }) Chair(b, s, new Vector3(side * s.chairDistance, 0f, 0f), side);
            return b;
        }

        /// <summary>椅子1脚。outward：背もたれを付ける側（テーブルと反対の側。−1 なら −X）。</summary>
        static void Chair(PixelMeshBuilder b, StreetPropsSpec s, Vector3 c, int outward)
        {
            float w = s.chair.x, h = s.chair.y, back = s.chair.z, t = 2 * Dot, seat = 4 * Dot;
            // 脚（2ドット角）
            foreach (int ix in new[] { -1, 1 })
                foreach (int iz in new[] { -1, 1 })
                    PropMesh.BoxOnGround(b, 1, c + new Vector3(ix * (w * 0.5f - t), 0f, iz * (w * 0.5f - t)), new Vector3(t, h - seat, t), BoxFaces.Sides);
            // 座面（4ドット。明るい木の色）
            PropMesh.BoxOnGround(b, 0, c + new Vector3(0f, h - seat, 0f), new Vector3(w, seat, w), BoxFaces.All);
            // 背もたれ（テーブルと反対の端）
            PropMesh.BoxOnGround(b, 0, c + new Vector3(outward * (w * 0.5f - t), h, 0f), new Vector3(2 * t, back, w), BoxFaces.All & ~BoxFaces.Bottom);
        }

        /// <summary>パラソル：おもりの台（コンクリート）、柱、縞の傘、てっぺんの飾り。原点は柱の根元。</summary>
        static PixelMeshBuilder BuildParasol(StreetPropsSpec s)
        {
            var b = new PixelMeshBuilder(3);
            b.SetUvScale(1, PixelAssetUtil.UvScaleFor(s.canopyMaterial));
            b.SetUvScale(2, PixelAssetUtil.UvScaleFor(s.concreteMaterial));
            PropMesh.BoxOnGround(b, 2, Vector3.zero, s.parasolBase);
            float top = s.parasolHeight;
            PropMesh.Cylinder(b, 0, new Vector3(0f, s.parasolBase.y, 0f), 1.5f * Dot, 1.5f * Dot, top + 4 * Dot - s.parasolBase.y, 6);
            PropMesh.Canopy(b, 1, new Vector3(0f, top, 0f), s.parasolRadius, s.parasolDrop.x, s.parasolDrop.y, s.parasolSides);
            return b;
        }
    }
}
