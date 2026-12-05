using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// GraphicsLab（Phase 1の検証シーン）用の地面・歩道・道路と、樹木1本を作る。
    /// 検証シーン専用で、汎用の道路や樹木の生成ツールにはしない。UVの規則は住宅と同じ（1unit＝64ドット）。
    /// </summary>
    public static class LabPropsBuilder
    {
        // 地面の範囲（unit、1マス＝1unit）。回転しても空が見えにくいよう広めにとる
        const float MinX = -18f, MaxX = 21f, MinZ = -18f, MaxZ = 21f;

        // 道路の帯（Z方向）。手前から 歩道 0.5、車道 2、歩道 0.5 の合計3マス
        const float BandNear = 0f;     // 敷地側の歩道の端（ここから +Z が敷地）
        const float RoadNear = -0.5f;  // 敷地側の縁石
        const float RoadFar = -2.5f;   // 向かい側の縁石
        const float BandFar = -3f;     // 向かい側の歩道の端
        const float CurbHeight = 0.0625f; // 車道を歩道より下げる高さ

        public const int GroundGrass = 0, GroundSidewalk = 1, GroundRoad = 2, GroundTrim = 3;
        public const int TreeBark = 0, TreeLeaf = 1;

        [MenuItem("PixelCity/検証用の地面と樹木を再生成")]
        public static void RegenerateAll()
        {
            EnsureMaterials();
            BuildGround();
            BuildTree();
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelCity] 地面と樹木を再生成しました");
        }

        /// <summary>Phase 1で使うマテリアル（標準のURP Lit）を用意する。既にあるものは変更しない。</summary>
        public static void EnsureMaterials()
        {
            PixelAssetUtil.EnsureLitMaterial("M_WallBrick", "wall_brick_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_RoofTile", "roof_tile_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Trim", "trim_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Window", "window_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Door", "door_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Grass", "ground_grass_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Sidewalk", "ground_sidewalk_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Road", "ground_road_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_TreeBark", "tree_bark_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_TreeLeaf", "tree_leaf_01.png");
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat");

        static void AddTop(PixelMeshBuilder b, int submesh, float x0, float x1, float z0, float z1, float y)
        {
            b.AddRect(submesh, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0),
                new Vector2(x0, z0), Vector3.up);
        }

        static void BuildGround()
        {
            var b = new PixelMeshBuilder(4);
            float width = MaxX - MinX;

            // 芝生（道路の両側）
            AddTop(b, GroundGrass, MinX, MaxX, BandNear, MaxZ, 0f);
            AddTop(b, GroundGrass, MinX, MaxX, MinZ, BandFar, 0f);
            // 歩道
            AddTop(b, GroundSidewalk, MinX, MaxX, RoadNear, BandNear, 0f);
            AddTop(b, GroundSidewalk, MinX, MaxX, BandFar, RoadFar, 0f);
            // 車道（縁石の高さだけ下げる）
            AddTop(b, GroundRoad, MinX, MaxX, RoadFar, RoadNear, -CurbHeight);
            // 縁石の側面
            b.AddRect(GroundTrim, new Vector3(MinX, -CurbHeight, RoadNear), Vector3.right * width, Vector3.up * CurbHeight,
                new Vector2(MinX, -CurbHeight), Vector3.back);
            b.AddRect(GroundTrim, new Vector3(MaxX, -CurbHeight, RoadFar), Vector3.left * width, Vector3.up * CurbHeight,
                new Vector2(-MaxX, -CurbHeight), Vector3.forward);

            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/LabGround_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/LabGround.prefab", mesh,
                new[] { Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_Trim") });
        }

        /// <summary>樹木1本。高さ1.5unit（6m相当）、葉の広がり約1.25unit。原点は幹の根元。</summary>
        static void BuildTree()
        {
            var b = new PixelMeshBuilder(2);
            // 幹（12ドット角）
            b.AddBox(TreeBark, new Vector3(-0.09375f, 0f, -0.09375f), new Vector3(0.09375f, 0.75f, 0.09375f), BoxFaces.Sides);
            // 葉のかたまり
            b.AddBox(TreeLeaf, new Vector3(-0.5f, 0.5625f, -0.5f), new Vector3(0.5f, 1.125f, 0.5f));
            b.AddBox(TreeLeaf, new Vector3(-0.375f, 1.125f, -0.3125f), new Vector3(0.3125f, 1.5f, 0.375f), BoxFaces.All & ~BoxFaces.Bottom);
            b.AddBox(TreeLeaf, new Vector3(0.25f, 0.75f, -0.25f), new Vector3(0.625f, 1.0625f, 0.1875f));
            b.AddBox(TreeLeaf, new Vector3(-0.625f, 0.6875f, 0f), new Vector3(-0.3125f, 1f, 0.375f));

            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/Tree01_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/Tree01.prefab", mesh,
                new[] { Mat("M_TreeBark"), Mat("M_TreeLeaf") });
        }
    }
}
