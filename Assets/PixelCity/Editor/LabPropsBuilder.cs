using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// GraphicsLab（Phase 1の検証シーン）用の地面・歩道・道路を作る。樹木は TreeBuilder、草花は LabDecorBuilder で作る。
    /// 検証シーン専用で、汎用の道路の生成ツールにはしない。UVの規則は住宅と同じ（1unit＝128ドット）。
    /// 画像の画素数からUVの倍率を決めて、1unit＝128ドット（PixelDensitySettings の値）にそろえる。
    /// </summary>
    public static class LabPropsBuilder
    {
        // 地面の範囲（unit、1マス＝1unit）。回転しても空が見えにくいよう広めにとる
        const float MinX = -18f, MaxX = 21f, MinZ = -18f, MaxZ = 21f;

        // 道路の帯（Z方向）。手前から 歩道 0.5、縁石 0.0625、車道 2、縁石 0.0625、歩道 0.5
        // （2026-12-07 Phase 1の締め：歩道の幅を、レンガ4段（16ドット×4＝0.5unit）がちょうど入る幅にした。縁石はその外側。
        //   足りない幅は芝生の側を削った。車道の幅は変えていない）
        const float BandNear = 0.0625f;  // 敷地側の歩道の芝生の側の端（ここから +Z が敷地の芝生）
        const float RoadNear = -0.5f;    // 敷地側の縁石の車道の側の面
        const float RoadFar = -2.5f;     // 向かい側の縁石の車道の側の面
        const float BandFar = -3.0625f;  // 向かい側の歩道の芝生の側の端
        // 縁石（2026-12-06 見た目の改善2）：歩道の車道側の端に、上面（歩道と同じ高さ）と車道側の側面が見える石を置く。
        // 高さ＝車道を歩道より下げる量 0.03125（4ドット、実寸12.5cm）。上面の幅 0.0625（8ドット、25cm）。絵は石積み（stone_block_02_hi）
        const float CurbHeight = 0.03125f;
        const float CurbWidth = 0.0625f;
        // 石積みの絵は、石1段が16ドット（横32ドット）で、各段の一番下の1行（下から数えて16で割った余りが0の行）が目地。
        // 縁石は石1段より低いので、側面（4ドット）と上面（8ドット）を同じ段の、目地を含まない行に貼る：
        // 側面＝その段の上から4行（12〜15行目）、上面＝4〜11行目。同じ段なので、縦の目地の位置は上面と側面でそろう。
        const int CurbSideTopRow = 0;  // 側面の上端の行（UVのvをドットで数えた値）。側面は −4〜−1 行＝段の12〜15行目
        const int CurbTopNearRow = -4; // 上面の車道側の端。上面は −12〜−5 行＝段の4〜11行目

        public const int GroundGrass = 0, GroundSidewalk = 1, GroundRoad = 2, GroundCurb = 3;

        [MenuItem("PixelCity/検証用の地面を再生成")]
        public static void RegenerateAll()
        {
            EnsureMaterials();
            BuildGround("LabGround", new[] { Mat("M_Grass"), Mat("M_Sidewalk"), Mat("M_Road"), Mat("M_StoneBlock") });
            // 見た目の上限テスト（GraphicsLab_LookTest）用の地面。マテリアルが無ければ作らない
            BuildLookTestGround();
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelCity] 地面を再生成しました");
        }

        /// <summary>
        /// 見た目の上限テスト用の地面。マテリアルは Materials/LookTest/ の（名前）_LookTest.mat。1つでも無ければ作らない。
        /// - LabGround_LookTest：芝生 M_Grass_LookTest（段階0〜4の芝生）
        /// - LabGround02_LookTest：芝生 M_Grass02_LookTest（段階5の新しい芝生。画像の大きさとドット数が違うのでUVも違う）
        /// 歩道・車道・石積みは両方とも M_Sidewalk_LookTest・M_Road_LookTest・M_StoneBlock_LookTest。
        /// </summary>
        public static void BuildLookTestGround()
        {
            foreach (var (prefabName, lawn) in new[] { ("LabGround_LookTest", "M_Grass"), ("LabGround02_LookTest", "M_Grass02") })
            {
                var lookTest = new[] { LookTestMat(lawn), LookTestMat("M_Sidewalk"), LookTestMat("M_Road"), LookTestMat("M_StoneBlock") };
                if (System.Array.TrueForAll(lookTest, m => m != null)) BuildGround(prefabName, lookTest);
            }
        }

        static Material LookTestMat(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/LookTest/{name}_LookTest.mat");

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
            PixelAssetUtil.EnsureLitMaterial("M_StoneBlock", "stone_block_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_TreeBark", "tree_bark_01.png");
            PixelAssetUtil.EnsureLitMaterial("M_TreeLeaf", "tree_leaf_01.png");
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat");

        static void AddTop(PixelMeshBuilder b, int submesh, float x0, float x1, float z0, float z1, float y)
        {
            b.AddRect(submesh, new Vector3(x0, y, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0),
                new Vector2(x0, z0), Vector3.up);
        }

        /// <summary>
        /// 縁石の上面。zRoad が車道側の端、zWalk が歩道側の端。uSign＝+1 なら u＝x、−1 なら u＝−x（側面と同じ向き）。
        /// v は車道側の端を CurbTopNearRow 行目とし、歩道側へ向かって行が減る（8ドットで −12 行まで）。
        /// </summary>
        static void AddCurbTop(PixelMeshBuilder b, float zRoad, float zWalk, float uSign)
        {
            float dot = 1f / PixelAssetUtil.DotsPerUnit;
            float vRoad = CurbTopNearRow * dot;
            float vWalk = vRoad - Mathf.Abs(zWalk - zRoad);
            b.AddQuad(GroundCurb,
                new Vector3(MinX, 0f, zRoad), new Vector3(MinX, 0f, zWalk), new Vector3(MaxX, 0f, zWalk), new Vector3(MaxX, 0f, zRoad),
                new Vector2(uSign * MinX, vRoad), new Vector2(uSign * MinX, vWalk), new Vector2(uSign * MaxX, vWalk), new Vector2(uSign * MaxX, vRoad),
                Vector3.up);
        }

        /// <summary>
        /// 歩道の上面。zCurb が縁石の側の端、zGrass が芝生の側の端。
        /// レンガ（ground_sidewalk_02_hi）は1段16ドットで、各段の縁石側の1行が目地（v を縁石の側から芝生の側へ増やすため）。
        /// 縁石の側の端を段の境目（v＝0）にして、縁石の側から丸ごとの段を並べる。歩道の幅は0.5unit（64ドット）で、
        /// ちょうど4段が入る（芝生の側の端で半分に切れない）。uSign＝−1 の向かい側は、絵を180°回した向き（u＝−x）。
        /// </summary>
        static void AddSidewalk(PixelMeshBuilder b, float zCurb, float zGrass, float uSign)
        {
            float vGrass = Mathf.Abs(zGrass - zCurb);
            b.AddQuad(GroundSidewalk,
                new Vector3(MinX, 0f, zCurb), new Vector3(MinX, 0f, zGrass), new Vector3(MaxX, 0f, zGrass), new Vector3(MaxX, 0f, zCurb),
                new Vector2(uSign * MinX, 0f), new Vector2(uSign * MinX, vGrass), new Vector2(uSign * MaxX, vGrass), new Vector2(uSign * MaxX, 0f),
                Vector3.up);
        }

        /// <summary>
        /// 地面を作る。materials は 芝生・歩道・車道・石積み（縁石）の順。
        /// メッシュは Art/Models/（名前）_Mesh.asset（LookTest 用は Art/Models/LookTest/）、Prefabは Prefabs/（名前）.prefab。
        /// </summary>
        static void BuildGround(string name, Material[] materials)
        {
            var b = new PixelMeshBuilder(4);
            // テクスチャの画素数からUVの倍率を決め、1unit＝128ドット（標準）を保つ（128×128なら倍率1）。
            // 画像の大きさを変えたときは、このメニューで地面を再生成する。
            for (int i = 0; i < materials.Length; i++) b.SetUvScale(i, PixelAssetUtil.UvScaleFor(materials[i]));
            float width = MaxX - MinX;

            // 芝生（道路の両側）
            AddTop(b, GroundGrass, MinX, MaxX, BandNear, MaxZ, 0f);
            AddTop(b, GroundGrass, MinX, MaxX, MinZ, BandFar, 0f);
            // 歩道（車道側の端は縁石の上面）。レンガの段は縁石の側からそろえ、半分の高さの段は芝生の側に寄せる
            AddSidewalk(b, RoadNear + CurbWidth, BandNear, +1f);
            AddSidewalk(b, RoadFar - CurbWidth, BandFar, -1f);
            // 縁石の上面（UVは目地を含まない行に合わせる。向かい側は側面と同じく u＝−x にして縦の目地をそろえる）
            AddCurbTop(b, RoadNear, RoadNear + CurbWidth, +1f);
            AddCurbTop(b, RoadFar, RoadFar - CurbWidth, -1f);
            // 車道（縁石の高さだけ下げる）
            AddTop(b, GroundRoad, MinX, MaxX, RoadFar, RoadNear, -CurbHeight);
            // 縁石の車道側の側面
            float side0 = CurbSideTopRow / (float)PixelAssetUtil.DotsPerUnit - CurbHeight;
            b.AddRect(GroundCurb, new Vector3(MinX, -CurbHeight, RoadNear), Vector3.right * width, Vector3.up * CurbHeight,
                new Vector2(MinX, side0), Vector3.back);
            b.AddRect(GroundCurb, new Vector3(MaxX, -CurbHeight, RoadFar), Vector3.left * width, Vector3.up * CurbHeight,
                new Vector2(-MaxX, side0), Vector3.forward);

            string folder = name.EndsWith("_LookTest") ? $"{PixelAssetUtil.ModelFolder}/LookTest" : PixelAssetUtil.ModelFolder;
            var mesh = PixelAssetUtil.SaveMesh(b, $"{folder}/{name}_Mesh.asset");
            PixelAssetUtil.SavePrefab($"{PixelAssetUtil.PrefabFolder}/{name}.prefab", mesh, materials);
        }
    }
}
