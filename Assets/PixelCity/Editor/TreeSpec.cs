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

    /// <summary>カメラを向く房の並べ方。</summary>
    public enum ClumpLayout
    {
        /// <summary>樹冠全体（上が細く下が広い楕円体）の表面近くと内側に並べる。ひとつのまとまりに見える。</summary>
        Envelope,
        /// <summary>房の芯（clusters）ごとに、芯の表面より内側に並べる。芯の並びがそのまま段々に見える。</summary>
        PerCore,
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

        [Header("カメラを向く房（2026-12-06 自然物の作り込み1で追加。OFFなら前の作り）")]
        [Tooltip("ON：葉を「房の絵を貼った板」で作り、板をカメラごとにカメラへ向ける（子「Clumps」の PixelBillboards）。" +
                 "房の芯は見えない影の係になり（子「Cores」、影だけを落とす）、葉の板（leafCards）は作らない")]
        public bool clumpBillboards;
        [Tooltip("房の並べ方。Envelope：樹冠全体（上が細く下が広い楕円体）の表面と内側に並べる。PerCore：房の芯ごとに並べる")]
        public ClumpLayout clumpLayout = ClumpLayout.Envelope;
        [Tooltip("Envelope：外側の層の房の数")] [Min(0)] public int clumpOuterCount = 56;
        [Tooltip("Envelope：外側の層の位置（樹冠の楕円体の半径に対する割合）")] [Range(0f, 1.2f)] public float clumpOuterShell = 0.85f;
        [Tooltip("Envelope：内側の層の房の数（すき間から向こうが見えないように埋める。暗い房）")] [Min(0)] public int clumpInnerCount = 14;
        [Tooltip("Envelope：内側の層の位置（樹冠の楕円体の半径に対する割合）")] [Range(0f, 1f)] public float clumpInnerShell = 0.45f;
        [Tooltip("Envelope：樹冠の頂部の横幅の倍率（下端を1として）。1より小さいと上が細くなる")] [Range(0.3f, 1.5f)] public float clumpTopWidth = 0.75f;
        [Tooltip("Envelope：位置のばらつき（樹冠の楕円体の半径に対する割合）")] [Range(0f, 0.3f)] public float clumpJitter = 0.08f;
        [Tooltip("Envelope：樹冠の底の真ん中を空ける範囲（らせんの高さ −1〜1 のうち、これより下の房を置かない）。下から枝の分かれ目が見えるようにする。−1で空けない")]
        [Range(-1f, 0f)] public float clumpOpenBottom = -1f;
        [Tooltip("Envelope：樹冠の楕円体の半径の倍率（房の芯から自動で決めた大きさに掛ける）")] public Vector3 clumpCrownScale = Vector3.one;
        [Tooltip("Envelope：樹冠の楕円体の中心のずれ")] public Vector3 clumpCrownOffset;
        [Tooltip("房の絵1枚の大きさ（unit）。48ドットの絵を1マス128ドットで貼るなら0.375")] [Min(0.01f)] public float clumpSize = 0.375f;
        [Tooltip("房の大きさのばらつき（±割合）")] [Range(0f, 0.5f)] public float clumpSizeJitter = 0.1f;
        [Tooltip("芯1つあたりの房の数の目安（平均の半径0.27の芯のとき）。芯の大きさ（半径の2乗）に比例して増減する。最小2")]
        [Min(0f)] public float clumpsPerCore = 4f;
        [Tooltip("房を置く位置（芯の半径に対する割合）。1より小さくすると、房の絵の葉先が芯の輪郭のあたりに来る")]
        [Range(0f, 1.5f)] public float clumpShell = 0.65f;
        [Tooltip("芯ごとに、中心にも房を1つ置く（内側を埋める。すき間から芯の向こうが見えないようにする）")] public bool clumpAtCoreCenter = true;
        [Tooltip("房の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int clumpVariants = 4;
        [Tooltip("暗い房にする高さ。樹冠の楕円体の中での高さ（−1＝下端、0＝中心、+1＝上端）がこれより下なら暗い房")]
        [Range(-1f, 1f)] public float clumpDarkBelow = -0.25f;
        [Tooltip("暗い房にする内側の範囲。樹冠の楕円体の中心からの距離（0＝中心、1＝表面）がこれより小さければ暗い房")]
        [Range(0f, 1f)] public float clumpDarkInside = 0.55f;
        [Tooltip("房の法線を上へ寄せる量（0＝樹冠の楕円体の法線のまま）。平たい植え込みで、下を向いた房が真っ暗になるのを防ぐ（2026-12-06 自然物の作り込み2）")]
        [Min(0f)] public float clumpNormalUpBias;
        [Tooltip("奥行きのふくらみ（PixelBillboards.depthBulge）。重なった房の前後が、回したときに一度に入れ替わらないようにする。0で平らな板")]
        [Range(0f, 1.5f)] public float clumpDepthBulge = 0.6f;
        [Tooltip("房の板が影を落とす")] public bool clumpsCastShadows;
        [Tooltip("（効かない。2026-12-06 自然物の作り込み2で確認）URP Lit では、房の板が影を受けるかは房のマテリアルの Receive Shadows で決まる。" +
                 "PixelBillboards.receiveShadows にそのまま入れるが、描画には使われない。今の房のマテリアルは受ける設定（住宅の影がかかったときに房も暗くなる）")]
        public bool clumpsReceiveShadows = true;
        [Tooltip("見えない芯（影の係）の大きさの倍率")] [Min(0.01f)] public float shadowCoreScale = 1f;
        [Tooltip("明るい房の絵（樹冠の上側と外側）。切り抜きの URP Lit")] public Material clumpBrightMaterial;
        [Tooltip("暗い房の絵（樹冠の下側と内側）。切り抜きの URP Lit")] public Material clumpDarkMaterial;
        [Header("風（2026-12-06 自然物の作り込み2で作り直し。向き・速さ・波は PixelWind）")]
        [Tooltip("木全体のしなりの大きさ（ドット）。いちばん上の房で、しなり1のとき。高い所ほど大きい（高さの2乗）")] [Min(0f)] public float clumpWindSwayDots = 1.0f;
        [Tooltip("枝ごとの組の揺れの大きさ（ドット）")] [Min(0f)] public float clumpWindGroupDots = 0.6f;
        [Tooltip("枝ごとの組の数（房を近いものどうしでまとめる）")] [Range(1, 8)] public int clumpGroups = 4;
        [Tooltip("組どうしのタイミングのずれの最大（秒）。組ごとに0〜この値を乱数で決める")] [Min(0f)] public float clumpGroupDelay = 0.25f;
        [Tooltip("房ごとの細かい揺れの大きさ（ドット）。ごく小さく")] [Min(0f)] public float clumpWindDots = 0.25f;
        [Tooltip("房ごとの細かい揺れの速さ（往復/秒）")] [Min(0f)] public float clumpWindFrequency = 0.8f;
        [Tooltip("影を落とす見えない芯を、枝ごとの組に分けて、組と一緒に動かす（再生中だけ）。OFFなら芯は動かない")]
        public bool coresFollowGroups = true;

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
