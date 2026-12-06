using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// GraphicsLab（Phase 1の検証シーン）用の地面・歩道・道路を作る。樹木は TreeBuilder、草花は LabDecorBuilder で作る。
    /// 検証シーン専用で、汎用の道路の生成ツールにはしない。UVの規則は住宅と同じ（1unit＝64ドット）。
    /// 64×64以外の画像（芝生の202×202など）は、画素数からUVの倍率を決めて1unit＝64ドットにそろえる。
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
        // 縁石（2026-12-06 見た目の改善2）：歩道の車道側の端に、上面（歩道と同じ高さ）と車道側の側面が見える石を置く。
        // 高さ＝車道を歩道より下げる量 0.03125（2ドット、実寸12.5cm）。上面の幅 0.0625（4ドット、25cm）。絵は縁材の仮テクスチャ
        const float CurbHeight = 0.03125f;
        const float CurbWidth = 0.0625f;

        public const int GroundGrass = 0, GroundSidewalk = 1, GroundRoad = 2, GroundTrim = 3;

        [MenuItem("PixelCity/検証用の地面を再生成")]
        public static void RegenerateAll()
        {
            EnsureMaterials();
            BuildGround();
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelCity] 地面を再生成しました");
        }

        /// <summary>Phase 1で使うマテリアル（標準のURP Lit）を用意する。既にあるものは変更しない。</summary>
        public static void EnsureMaterials()
        {
            PixelAssetUtil.EnsureLitMaterial("M_WallBrick", "wall_brick_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_RoofTile", "roof_tile_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Trim", "trim_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Window", "window_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Door", "door_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_Grass", "ground_grass_01_calm.png");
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
            var materials = new[] { Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_Trim") };
            var b = new PixelMeshBuilder(4);
            // テクスチャの画素数からUVの倍率を決め、1unit＝64ドットを保つ（64×64なら倍率1）。
            // 画像の大きさを変えたときは、このメニューで地面を再生成する。
            for (int i = 0; i < materials.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(materials[i]));
            float width = MaxX - MinX;

            // 芝生（道路の両側）
            AddTop(b, GroundGrass, MinX, MaxX, BandNear, MaxZ, 0f);
            AddTop(b, GroundGrass, MinX, MaxX, MinZ, BandFar, 0f);
            // 歩道（車道側の端は縁石の上面）
            AddTop(b, GroundSidewalk, MinX, MaxX, RoadNear + CurbWidth, BandNear, 0f);
            AddTop(b, GroundSidewalk, MinX, MaxX, BandFar, RoadFar - CurbWidth, 0f);
            // 縁石の上面
            AddTop(b, GroundTrim, MinX, MaxX, RoadNear, RoadNear + CurbWidth, 0f);
            AddTop(b, GroundTrim, MinX, MaxX, RoadFar - CurbWidth, RoadFar, 0f);
            // 車道（縁石の高さだけ下げる）
            AddTop(b, GroundRoad, MinX, MaxX, RoadFar, RoadNear, -CurbHeight);
            // 縁石の車道側の側面
            b.AddRect(GroundTrim, new Vector3(MinX, -CurbHeight, RoadNear), Vector3.right * width, Vector3.up * CurbHeight,
                new Vector2(MinX, -CurbHeight), Vector3.back);
            b.AddRect(GroundTrim, new Vector3(MaxX, -CurbHeight, RoadFar), Vector3.left * width, Vector3.up * CurbHeight,
                new Vector2(-MaxX, -CurbHeight), Vector3.forward);

            var mesh = PixelAssetUtil.SaveMesh(b, $"{PixelAssetUtil.ModelFolder}/LabGround_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/LabGround.prefab", mesh, materials);
        }
    }
}
