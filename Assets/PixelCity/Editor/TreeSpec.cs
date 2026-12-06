using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>幹の輪切り1段分。下から順に並べる。</summary>
    [Serializable]
    public class TrunkRing
    {
        [Tooltip("根元からの高さ（unit）")] public float height;
        [Tooltip("半径（unit）")] public float radius;
        [Tooltip("中心のずれ（X, Z）。幹を少し曲げるため")] public Vector2 offset;

        public TrunkRing() { }
        public TrunkRing(float height, float radius, float offsetX = 0f, float offsetZ = 0f)
        {
            this.height = height;
            this.radius = radius;
            offset = new Vector2(offsetX, offsetZ);
        }
    }

    /// <summary>枝1本。幹の中から始まり、先に向かって細くなる。</summary>
    [Serializable]
    public class BranchSpec
    {
        [Tooltip("幹から分かれる高さ（unit）")] public float startHeight;
        [Tooltip("枝先の位置（樹木の原点＝幹の根元からの位置）")] public Vector3 tip;
        [Tooltip("付け根の半径")] public float baseRadius = 0.04f;
        [Tooltip("枝先の半径")] public float tipRadius = 0.015f;

        public BranchSpec() { }
        public BranchSpec(float startHeight, Vector3 tip, float baseRadius, float tipRadius)
        {
            this.startHeight = startHeight;
            this.tip = tip;
            this.baseRadius = baseRadius;
            this.tipRadius = tipRadius;
        }
    }

    /// <summary>葉の房1つ。芯（角の少ない楕円体）と、そのまわりの葉の板。</summary>
    [Serializable]
    public class LeafClusterSpec
    {
        [Tooltip("芯の中心（樹木の原点からの位置）")] public Vector3 center;
        [Tooltip("芯の半径（X, Y, Z）。縦横比を房ごとに変える")] public Vector3 radii = new Vector3(0.3f, 0.25f, 0.3f);
        [Tooltip("芯の水平方向の回転（度）。輪郭の角の向きを房ごとにずらす")] public float yaw;
        [Tooltip("葉の板の枚数。負の値なら共通の値（TreeSpec の cardsPerCluster）を使う")] public int cardCount = -1;
        [Tooltip("追加の葉の板の向き（x：方位 度。0°＝+Z（奥）、90°＝+X、180°＝−Z（道路側）。y：仰角 度。負は下向き）。芯の直線的な輪郭が目立つ箇所にだけ足す")]
        public List<Vector2> extraCards = new List<Vector2>();

        public LeafClusterSpec() { }
        public LeafClusterSpec(Vector3 center, Vector3 radii, float yaw)
        {
            this.center = center;
            this.radii = radii;
            this.yaw = yaw;
        }
    }

    /// <summary>葉の板の向き。</summary>
    public enum LeafCardOrientation
    {
        /// <summary>板の面を房の外へ向けて、芯の表面に沿わせる（芯の外へ向けて傾ける）。</summary>
        Outward,
        /// <summary>縦向きの板を、房の中心から外へ突き出す（板の面は房の中心を通る）。</summary>
        Radial,
    }

    /// <summary>
    /// 樹木1本の設定値。TreeBuilder がこの値から形を作る。
    /// 単位は unit（1unit＝1マス＝64ドット、実寸の目安は4m）。原点は幹の根元。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Tree Spec", fileName = "Tree_Spec")]
    public class TreeSpec : ScriptableObject
    {
        [Header("幹")]
        [Tooltip("幹の角の数")] [Range(4, 12)] public int trunkSides = 6;
        [Tooltip("幹の輪切り（下から順）。根元を少し太く、上へ向かって細くする")]
        public List<TrunkRing> trunk = DefaultTrunk();
        [Tooltip("枝。先端は葉の房の中で終わる")]
        public List<BranchSpec> branches = DefaultBranches();

        [Header("葉の房の芯")]
        [Tooltip("芯の球の横方向の分割数")] [Range(5, 16)] public int coreSegments = 8;
        [Tooltip("芯の球の縦方向の分割数")] [Range(3, 12)] public int coreRings = 6;
        public List<LeafClusterSpec> clusters = DefaultClusters();

        [Header("葉の板")]
        [Tooltip("葉の板を作る。OFFにすると芯だけになる")] public bool leafCards = true;
        [Tooltip("房1つあたりの葉の板の枚数（房ごとの cardCount が負のとき）")] [Min(0)] public int cardsPerCluster = 6;
        [Tooltip("板の向き。Outward：面を外へ向けて芯に沿わせる。Radial：縦の板を外へ突き出す")]
        public LeafCardOrientation cardOrientation = LeafCardOrientation.Outward;
        [Tooltip("絵1枚の大きさ（unit）。0.5＝32ドット")] public float cardPictureSize = 0.5f;
        [Tooltip("板の大きさ（unit）。絵1枚と同じなら絵の全体を使う。小さくすると、絵のうち外向きの端の部分だけを使う（1unit＝64ドットは変えない）")]
        public float cardSize = 0.5f;
        [Tooltip("絵1枚の中で葉がある範囲の半径（絵の大きさに対する割合）。葉先が芯から出る量の計算に使う")]
        [Range(0.1f, 0.71f)] public float cardFoliageRadius = 0.47f;
        [Tooltip("葉先が芯の表面から外へ出る長さ（unit）。0.0625＝4ドット")] public float cardProtrusion = 0.0625f;
        [Tooltip("葉先が出る長さのばらつき（±unit）")] public float cardProtrusionJitter = 0.02f;
        [Tooltip("板を置く仰角の範囲（度）。下はカメラからほとんど見えないため少なめにする")]
        public Vector2 cardElevationRange = new Vector2(-25f, 70f);
        [Tooltip("葉の板の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int cardVariants = 4;
        [Tooltip("葉の板が影を落とす。Phase 2 で重さを比べるための切り替え")] public bool leafCardsCastShadows = true;
        [Tooltip("並べ方の乱数の種")] public int seed = 1;

        [Header("素材")]
        public Material barkMaterial;
        [Tooltip("葉の房の芯")] public Material leafMaterial;
        [Tooltip("葉の板（切り抜き）")] public Material leafCardMaterial;

        public static List<TrunkRing> DefaultTrunk()
        {
            return new List<TrunkRing>
            {
                new TrunkRing(0f, 0.115f),
                new TrunkRing(0.0625f, 0.085f),
                new TrunkRing(0.35f, 0.07f, 0.01f, 0f),
                new TrunkRing(0.7f, 0.055f, 0.02f, -0.01f),
                new TrunkRing(1.15f, 0.03f, 0.01f, 0f),
            };
        }

        public static List<BranchSpec> DefaultBranches()
        {
            return new List<BranchSpec>
            {
                new BranchSpec(0.45f, new Vector3(-0.42f, 0.8f, 0.05f), 0.045f, 0.015f),
                new BranchSpec(0.5f, new Vector3(0.4f, 0.84f, -0.08f), 0.045f, 0.015f),
                new BranchSpec(0.42f, new Vector3(0.5f, 0.64f, -0.3f), 0.035f, 0.012f),
                new BranchSpec(0.55f, new Vector3(0.02f, 0.86f, 0.36f), 0.04f, 0.015f),
                new BranchSpec(0.6f, new Vector3(-0.22f, 1.1f, -0.16f), 0.035f, 0.012f),
            };
        }

        /// <summary>頂部は狭く、中段から下段が横に張り出す形。高さ約1.6、葉の広がり約1.5（葉先を含む）。</summary>
        public static List<LeafClusterSpec> DefaultClusters()
        {
            // 下段の房には、回して見たとき芯の下側の輪郭がむき出しになった向きにだけ、下向きの板を足す（extraCards）
            return new List<LeafClusterSpec>
            {
                // 下段（いちばん横に張り出す）
                new LeafClusterSpec(new Vector3(-0.4f, 0.8f, 0.05f), new Vector3(0.31f, 0.25f, 0.29f), 15f)
                    { extraCards = { new Vector2(230f, -45f), new Vector2(320f, -45f) } },
                new LeafClusterSpec(new Vector3(0.38f, 0.84f, -0.08f), new Vector3(0.3f, 0.24f, 0.27f), -20f)
                    { extraCards = { new Vector2(55f, -45f), new Vector2(150f, -45f) } },
                new LeafClusterSpec(new Vector3(0.04f, 0.76f, -0.36f), new Vector3(0.33f, 0.23f, 0.25f), 5f)
                    { extraCards = { new Vector2(125f, -45f), new Vector2(175f, -45f), new Vector2(225f, -45f) } },
                new LeafClusterSpec(new Vector3(0.02f, 0.86f, 0.34f), new Vector3(0.3f, 0.26f, 0.28f), 30f)
                    { extraCards = { new Vector2(315f, -45f), new Vector2(50f, -45f) } },
                new LeafClusterSpec(new Vector3(0.5f, 0.64f, -0.3f), new Vector3(0.19f, 0.16f, 0.18f), 40f)
                    { extraCards = { new Vector2(120f, -45f) } },
                // 中段
                new LeafClusterSpec(new Vector3(-0.22f, 1.1f, -0.16f), new Vector3(0.28f, 0.25f, 0.26f), -10f),
                new LeafClusterSpec(new Vector3(0.22f, 1.14f, 0.1f), new Vector3(0.26f, 0.24f, 0.25f), 25f),
                new LeafClusterSpec(new Vector3(-0.12f, 1.06f, 0.26f), new Vector3(0.24f, 0.22f, 0.22f), 10f),
                // 頂部（狭い）
                new LeafClusterSpec(new Vector3(0.02f, 1.34f, -0.02f), new Vector3(0.21f, 0.2f, 0.2f), 0f),
            };
        }
    }
}
