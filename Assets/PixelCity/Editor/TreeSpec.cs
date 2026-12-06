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

    /// <summary>房の芯のUVの付け方。</summary>
    public enum CoreUvMapping
    {
        /// <summary>三角形ごとに、その面の向きで貼る。どの面も1unit＝64ドット。絵の縦は、真上を面に写した向き。三角形の境目で模様はつながらない。</summary>
        FacePlanar,
        /// <summary>X・Y・Zのうち面の向きに近い軸の方向から貼る（2026-12-06 見た目の改善2より前の作り）。斜めの面ではドットが最大約1.7倍に伸びる。</summary>
        AxisBox,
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
        [Tooltip("芯のUVの付け方。FacePlanar：どの面も1unit＝64ドット。AxisBox：前の作り（斜めの面でドットが伸びる）")]
        public CoreUvMapping coreUvMapping = CoreUvMapping.FacePlanar;
        public List<LeafClusterSpec> clusters = DefaultClusters();

        [Header("樹冠の陰影")]
        [Tooltip("芯と葉の板の陰影に使う法線を、房ごとの球の法線から、樹冠全体の楕円体の法線へ寄せる割合。0＝房ごとに球のように光る（前の作り）。1＝樹冠全体がひとつの球のように光る")]
        [Range(0f, 1f)] public float crownNormalBlend = 0.8f;
        [Tooltip("樹冠全体の楕円体の中心（樹木の原点からの位置）。crownRadii が0のときは使わない")]
        public Vector3 crownCenter;
        [Tooltip("樹冠全体の楕円体の半径。0なら、房の芯の範囲（外接する箱）から中心と半径を自動で決める")]
        public Vector3 crownRadii;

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
        [Tooltip("葉の板の面の向き（法線）の仰角の下限（度）。これより下を向く板は、方位と位置を変えずにこの仰角まで上へ傾ける。" +
                 "真横を向いた板は、L2（俯角25°）で横から見ると絵が押しつぶされた細い筋に見えるため。傾けるのは面が水平より上を向く板だけ（下側の板は傾けると房の下に垂れて見えるため）。−90で傾けない（前の作り）")]
        [Range(-90f, 90f)] public float cardFacingMinElevation = -90f;
        [Tooltip("葉の板の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int cardVariants = 4;
        [Tooltip("葉の板が影を落とす。Phase 2 で重さを比べるための切り替え")] public bool leafCardsCastShadows = true;
        [Tooltip("並べ方の乱数の種。板の向きの並びが変わり、細い筋に見える板の数が大きく変わる（2026-12-06：種1〜8を比べて2にした）")] public int seed = 2;

        [Header("房の内側と下側の暗さ（2026-12-06 見た目の上限テストで追加）")]
        [Tooltip("葉の板を暗さの段に分けて塗るマテリアル（上から順に暗い）。空なら全部 leafCardMaterial（前の作り）。" +
                 "樹冠の下側・内側にある板ほど後ろのマテリアルになる。Base Color を暗くした標準の URP Lit を入れる")]
        public List<Material> leafCardShadeMaterials = new List<Material>();
        [Tooltip("下側ほど暗くする強さ（0〜1）。樹冠の楕円体の高さで、中心より下ほど暗い段になる")]
        [Range(0f, 1f)] public float shadeByLow = 1f;
        [Tooltip("内側ほど暗くする強さ（0〜1）。樹冠の楕円体の中心に近い板ほど暗い段になる")]
        [Range(0f, 1f)] public float shadeByInner = 1f;

        [Header("素材")]
        public Material barkMaterial;
        [Tooltip("葉の房の芯")] public Material leafMaterial;
        [Tooltip("葉の板（切り抜き）")] public Material leafCardMaterial;

        /// <summary>根元を少し太く、0.55前後で太い枝に分かれる幹。上は樹冠の中へ細く続く。</summary>
        public static List<TrunkRing> DefaultTrunk()
        {
            return new List<TrunkRing>
            {
                new TrunkRing(0f, 0.115f),
                new TrunkRing(0.0625f, 0.085f),
                new TrunkRing(0.35f, 0.07f, 0.01f, 0f),
                new TrunkRing(0.6f, 0.06f, 0.02f, -0.01f),
                new TrunkRing(0.9f, 0.04f, 0.01f, 0f),
                new TrunkRing(1.15f, 0.028f, 0.01f, 0f),
            };
        }

        /// <summary>0.48〜0.6で分かれる太い枝4本（下から見える分岐）と、樹冠の中の細い枝2本。</summary>
        public static List<BranchSpec> DefaultBranches()
        {
            return new List<BranchSpec>
            {
                new BranchSpec(0.52f, new Vector3(-0.42f, 0.82f, 0.05f), 0.05f, 0.018f),   // 左の張り出しへ
                new BranchSpec(0.56f, new Vector3(0.4f, 0.9f, -0.04f), 0.05f, 0.018f),     // 右の張り出しへ
                new BranchSpec(0.6f, new Vector3(0.06f, 0.92f, -0.3f), 0.04f, 0.015f),     // 前（持ち上げた房）へ
                new BranchSpec(0.58f, new Vector3(-0.05f, 0.86f, 0.32f), 0.04f, 0.015f),   // 奥へ
                new BranchSpec(0.48f, new Vector3(0.38f, 0.7f, -0.28f), 0.035f, 0.012f),   // 右手前の低い小房へ
                new BranchSpec(0.75f, new Vector3(-0.2f, 1.18f, -0.12f), 0.035f, 0.012f),  // 中段へ
            };
        }

        /// <summary>
        /// 上が細く下が広い、ひとつの樹冠（2026-12-06 見た目の改善2）。高さ約1.6、葉の広がり約1.6（葉先を含む）。
        /// 中央の大きな房（F）が下段の房どうしのすき間を深く埋め、房が1つずつ読めないようにする。
        /// 左右の張り出しは高さと前後をずらす（左は低くやや奥、右は高くやや道路側）。
        /// 前の房（C）を持ち上げて下端の一部を上げ、幹の分岐が見えるようにする。右手前の小房（E）は低いまま残し、下端の線を不ぞろいにする。
        /// </summary>
        public static List<LeafClusterSpec> DefaultClusters()
        {
            // 下段の房には、芯の下側の輪郭を隠す下向きの板を足す（extraCards）。持ち上げた前の房（C）には足さない（分岐を隠さないため）
            return new List<LeafClusterSpec>
            {
                // 下段
                new LeafClusterSpec(new Vector3(-0.46f, 0.8f, 0.06f), new Vector3(0.3f, 0.23f, 0.29f), 15f)    // A 左の張り出し（低い）
                    { extraCards = { new Vector2(250f, -45f), new Vector2(300f, -45f) } },
                new LeafClusterSpec(new Vector3(0.44f, 0.88f, -0.04f), new Vector3(0.28f, 0.23f, 0.27f), -20f) // B 右の張り出し（高い）
                    { extraCards = { new Vector2(80f, -45f), new Vector2(130f, -45f) } },
                new LeafClusterSpec(new Vector3(0.06f, 0.95f, -0.34f), new Vector3(0.3f, 0.24f, 0.24f), 5f),  // C 前（持ち上げた房）
                new LeafClusterSpec(new Vector3(-0.06f, 0.84f, 0.36f), new Vector3(0.32f, 0.24f, 0.27f), 30f)  // D 奥
                    { extraCards = { new Vector2(330f, -45f), new Vector2(30f, -45f) } },
                new LeafClusterSpec(new Vector3(0.42f, 0.68f, -0.32f), new Vector3(0.18f, 0.15f, 0.17f), 40f)  // E 右手前の小房（低い）
                    { extraCards = { new Vector2(140f, -45f) } },
                // 中段
                new LeafClusterSpec(new Vector3(0f, 1.06f, 0f), new Vector3(0.4f, 0.3f, 0.38f), 0f) { cardCount = 8 }, // F 中央の大きな房
                new LeafClusterSpec(new Vector3(-0.24f, 1.18f, -0.14f), new Vector3(0.26f, 0.23f, 0.25f), -10f),     // G 中段・左
                new LeafClusterSpec(new Vector3(0.22f, 1.24f, 0.1f), new Vector3(0.25f, 0.22f, 0.24f), 25f),         // H 中段・右
                // 頂部（狭い）
                new LeafClusterSpec(new Vector3(0f, 1.38f, -0.02f), new Vector3(0.22f, 0.19f, 0.21f), 0f),          // I 頂部
            };
        }
    }
}
