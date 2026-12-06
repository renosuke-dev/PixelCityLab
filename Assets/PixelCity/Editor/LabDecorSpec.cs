using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum DecorAreaShape
    {
        /// <summary>XZ平面の長方形（min〜max）。</summary>
        Band,
        /// <summary>center のまわりの輪（innerRadius〜outerRadius）。</summary>
        Ring,
    }

    /// <summary>草花を置く範囲1つ。位置は LabDecor の原点（シーンでは世界の原点）からの X, Z。</summary>
    [Serializable]
    public class DecorArea
    {
        public string label;
        public DecorAreaShape shape = DecorAreaShape.Band;
        [Tooltip("帯：X, Z の最小")] public Vector2 min;
        [Tooltip("帯：X, Z の最大")] public Vector2 max;
        [Tooltip("輪：中心の X, Z")] public Vector2 center;
        [Tooltip("輪：内側の半径")] public float innerRadius;
        [Tooltip("輪：外側の半径")] public float outerRadius;
        [Tooltip("束の数。束の中心をこの範囲から選ぶ")] [Min(0)] public int bundles = 10;
        [Tooltip("1束あたりの株の数（最小, 最大）")] public Vector2Int tuftsPerBundle = new Vector2Int(3, 5);
        [Tooltip("束の半径（株を散らす範囲、unit）")] public float bundleRadius = 0.15f;
        [Tooltip("花の株の割合")] [Range(0f, 1f)] public float flowerRatio = 0.3f;

        // ---- 2026-12-06 見た目の上限テストで追加。既定値なら前と同じ置き方になる ----
        [Tooltip("種類。Tuft：草の房と花（板 cardWidth×cardHeight）。Short：短い草（板 shortCardWidth×shortCardHeight、影は shortCastShadows）")]
        public DecorKind kind = DecorKind.Tuft;
        [Tooltip("株ごとの大きさの倍率（最小, 最大）。同じ値なら倍率を変えない")] public Vector2 scaleRange = Vector2.one;
        [Tooltip("板の向き（度、0＝板の面が X 方向に沿う）。負なら全方向（前の作り）")] public float yaw = -1f;
        [Tooltip("向きのばらつき（±度）。yaw が0以上のときだけ使う")] public float yawJitter;
        [Tooltip("使う絵の番号の範囲（最小, 最大）。最大が負なら全部（前の作り）")] public Vector2Int variantRange = new Vector2Int(0, -1);
        [Tooltip("十字（板2枚）にする。OFFなら板1枚")] public bool cross = true;

        // ---- 2026-12-06 自然物の作り込み1で追加。既定値なら前と同じ置き方になる ----
        [Tooltip("置く。OFFにすると、乱数は置いたときと同じだけ使い、何も置かない（後ろの範囲の置き方を変えずに、この範囲だけ外すため）")]
        public bool place = true;
        [Tooltip("絵の番号ごとの選ばれやすさ（0番から順）。空なら前の作り（variantRange と flowerRatio）。" +
                 "指定すると、草の房の絵（grassMaterial）から重みで1つ選び、十字の2枚とも同じ絵にする（flowerRatio は使わない）")]
        public List<float> variantWeights = new List<float>();
    }

    /// <summary>草の房の板の向け方。</summary>
    public enum TuftFacing
    {
        /// <summary>板2枚を十字に組む（前の作り）。区画のメッシュに入れる。</summary>
        Cross,
        /// <summary>板1枚を、縦軸のまわりにだけカメラへ向ける（区画の子「Tufts」の PixelBillboards）。</summary>
        VerticalBillboard,
    }

    public enum DecorKind
    {
        /// <summary>草の房と小花。</summary>
        Tuft,
        /// <summary>芝生の上に薄く敷く短い草、境目に並べる短い草。</summary>
        Short,
    }

    /// <summary>
    /// GraphicsLab の草の房と小花の配置の設定値。LabDecorBuilder がこの値から作る。
    /// 1株＝板2枚の十字（上から見てX字）。数株をまとめて1束として置き、株ごとに水平方向の向きを変える。
    /// 1本ずつ手で動かすことはできない。
    /// 遠くで点滅しないように、範囲を区画（chunkSize 四方）に分け、区画ごとの LOD Group で遠いときは表示しない。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Lab Decor Spec", fileName = "LabDecor_Spec")]
    public class LabDecorSpec : ScriptableObject
    {
        [Header("板")]
        [Tooltip("板の幅（unit）。0.25＝16ドット")] public float cardWidth = 0.25f;
        [Tooltip("板の高さ（unit）。0.25＝16ドット")] public float cardHeight = 0.25f;
        [Tooltip("草の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int grassVariants = 4;
        [Tooltip("花の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int flowerVariants = 4;
        [Tooltip("影を落とす（今回はOFF）")] public bool castShadows;
        [Tooltip("草の房（kind＝Tuft）の板の向け方。Cross：十字（前の作り）。VerticalBillboard：縦軸のまわりにだけカメラを向く板1枚（2026-12-06 自然物の作り込み1で追加）")]
        public TuftFacing tuftFacing = TuftFacing.Cross;
        [Tooltip("VerticalBillboard のときの奥行きのふくらみ（PixelBillboards.depthBulge）")] [Range(0f, 1.5f)] public float tuftDepthBulge = 0.6f;

        [Header("配置")]
        [Tooltip("乱数の種")] public int seed = 1;
        public List<DecorArea> areas = DefaultAreas();
        [Tooltip("置かない範囲（x, y＝X, Z の最小、width, height＝X, Z の大きさ）。株の中心がこの中なら置かない")]
        public List<Rect> exclusions = DefaultExclusions();

        [Header("遠いときに表示しない（LOD Group）")]
        [Tooltip("区画の大きさ（unit）。区画ごとに1つの LOD Group と描画を持つ")] [Min(0.5f)] public float chunkSize = 2f;
        [Tooltip("LOD Group の大きさ（unit）。どの区画も同じ値にして、消える距離をそろえる")] [Min(0.01f)] public float lodSize = 1f;
        [Tooltip("1unitが画面の何画素より小さく映ったら消すか（1280×720、LOD Bias 2 のとき）。64で1ドット＝1画素。56は基準の注視点でズーム約0.3")]
        [Min(1f)] public float hideBelowPixelsPerUnit = 56f;
        [Tooltip("消えるときに、ディザで少しずつ消す（LOD Group の Cross Fade）。区画が一瞬で消えるのを和らげる")] public bool crossFade = true;
        [Tooltip("Cross Fade の幅（LOD Group の Fade Transition Width。0〜1）。animateCrossFade がOFFのときに使う")] [Range(0f, 1f)] public float fadeTransitionWidth = 0.1f;
        [Tooltip("Cross Fade を時間で行う（切り替わった瞬間から LODGroup.crossFadeAnimationDuration 秒、既定0.5秒で消す）。crossFade がONのときだけ。OFFにすると映る大きさで消える幅が決まり、ディザの点が長く残ってちらつく")] public bool animateCrossFade = true;

        [Header("短い草（2026-12-06 見た目の上限テストで追加。kind＝Short の範囲で使う）")]
        [Tooltip("板の幅（unit）。0.125＝128ドット/unit で16ドット")] public float shortCardWidth = 0.125f;
        [Tooltip("板の高さ（unit）。0.0625＝128ドット/unit で8ドット")] public float shortCardHeight = 0.0625f;
        [Tooltip("短い草の絵の種類の数（テクスチャを横に等分した数）")] [Min(1)] public int shortVariants = 4;
        [Tooltip("短い草が影を落とす")] public bool shortCastShadows;

        [Header("素材")]
        public Material grassMaterial;
        public Material flowerMaterial;
        [Tooltip("短い草（kind＝Short）。区画ごとの子「Short」の Renderer に付ける")] public Material shortMaterial;

        /// <summary>
        /// LOD Group の Transition に入れる値。LOD Group は「大きさ ÷ 画面の高さに映る範囲」に LOD Bias を掛けた値で切り替える。
        /// lodSize の物が hideBelowPixelsPerUnit×lodSize 画素（720画素の画面）より小さく映ったら消える値にする。
        /// </summary>
        public float LodTransitionHeight(float lodBias, float screenHeight = 720f)
        {
            return hideBelowPixelsPerUnit / screenHeight * lodBias;
        }

        /// <summary>
        /// 手入れされた庭に見える置き方（2026-12-06 見た目の改善2）。
        /// 幹の根元と基礎の角に少数をまとめ、歩道沿いは短い区間だけ（草のない区間のほうを長く）、
        /// 庭の中はごく少数を不規則な3か所にだけ置く。玄関の前は空ける（DefaultExclusions）。
        /// </summary>
        public static List<DecorArea> DefaultAreas()
        {
            return new List<DecorArea>
            {
                // Tree01 は (-0.75, 0, 1.0)。幹の根元の半径は約0.115
                new DecorArea { label = "幹の根元", shape = DecorAreaShape.Ring, center = new Vector2(-0.75f, 1f), innerRadius = 0.18f, outerRadius = 0.3f, bundles = 3, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                // House01 の基礎の外面は x・z とも 0.46875〜2.53125。角から斜め外へ約0.1ずらした点のまわりに置く
                new DecorArea { label = "基礎の角（表・左）", shape = DecorAreaShape.Ring, center = new Vector2(0.37f, 0.37f), innerRadius = 0f, outerRadius = 0.08f, bundles = 2, tuftsPerBundle = new Vector2Int(3, 4), bundleRadius = 0.08f, flowerRatio = 0.2f },
                new DecorArea { label = "基礎の角（表・右）", shape = DecorAreaShape.Ring, center = new Vector2(2.63f, 0.37f), innerRadius = 0f, outerRadius = 0.08f, bundles = 2, tuftsPerBundle = new Vector2Int(3, 4), bundleRadius = 0.08f, flowerRatio = 0.2f },
                new DecorArea { label = "基礎の角（裏・左）", shape = DecorAreaShape.Ring, center = new Vector2(0.37f, 2.63f), innerRadius = 0f, outerRadius = 0.08f, bundles = 1, tuftsPerBundle = new Vector2Int(3, 4), bundleRadius = 0.08f, flowerRatio = 0.2f },
                new DecorArea { label = "基礎の角（裏・右）", shape = DecorAreaShape.Ring, center = new Vector2(2.63f, 2.63f), innerRadius = 0f, outerRadius = 0.08f, bundles = 1, tuftsPerBundle = new Vector2Int(3, 4), bundleRadius = 0.08f, flowerRatio = 0.2f },
                // 敷地側の歩道の端は z＝0（ここから +Z が芝生）。L2の基準の画面に入る x −3.35〜7.6 のうち、草のある区間は合計2.8、ない区間は7.2以上
                new DecorArea { label = "歩道沿い1", shape = DecorAreaShape.Band, min = new Vector2(-3.3f, 0.1f), max = new Vector2(-2.8f, 0.2f), bundles = 2, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                new DecorArea { label = "歩道沿い2", shape = DecorAreaShape.Band, min = new Vector2(-1.6f, 0.1f), max = new Vector2(-1.0f, 0.2f), bundles = 3, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                new DecorArea { label = "歩道沿い3", shape = DecorAreaShape.Band, min = new Vector2(2.0f, 0.1f), max = new Vector2(2.5f, 0.2f), bundles = 2, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                new DecorArea { label = "歩道沿い4", shape = DecorAreaShape.Band, min = new Vector2(3.9f, 0.1f), max = new Vector2(4.6f, 0.2f), bundles = 3, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                new DecorArea { label = "歩道沿い5", shape = DecorAreaShape.Band, min = new Vector2(6.2f, 0.1f), max = new Vector2(6.7f, 0.2f), bundles = 2, tuftsPerBundle = new Vector2Int(3, 5), bundleRadius = 0.1f, flowerRatio = 0.25f },
                // 庭の中（住宅の側の芝生）。間隔が不規則な3か所に、ごく少数
                new DecorArea { label = "庭の中1", shape = DecorAreaShape.Ring, center = new Vector2(-2.4f, 3.1f), innerRadius = 0f, outerRadius = 0.3f, bundles = 2, tuftsPerBundle = new Vector2Int(2, 3), bundleRadius = 0.12f, flowerRatio = 0.2f },
                new DecorArea { label = "庭の中2", shape = DecorAreaShape.Ring, center = new Vector2(4.6f, 1.7f), innerRadius = 0f, outerRadius = 0.3f, bundles = 2, tuftsPerBundle = new Vector2Int(2, 3), bundleRadius = 0.12f, flowerRatio = 0.2f },
                new DecorArea { label = "庭の中3", shape = DecorAreaShape.Ring, center = new Vector2(6.4f, 4.4f), innerRadius = 0f, outerRadius = 0.3f, bundles = 1, tuftsPerBundle = new Vector2Int(2, 3), bundleRadius = 0.12f, flowerRatio = 0.2f },
            };
        }

        public static List<Rect> DefaultExclusions()
        {
            return new List<Rect>
            {
                new Rect(0.55f, 0f, 0.9f, 0.5f),       // 玄関の前（ドアの段から歩道まで、何も生やさない）
                new Rect(0.42f, 0.42f, 2.16f, 2.16f),  // 住宅の中（基礎の外面は 0.47〜2.53）
                new Rect(-0.88f, 0.87f, 0.26f, 0.26f), // 幹
            };
        }
    }
}
