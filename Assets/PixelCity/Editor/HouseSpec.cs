using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>屋根の形。Phase 1では切妻だけを作る。</summary>
    public enum RoofShape
    {
        Gable,
    }

    /// <summary>壁の面。Front は -Z 側（道路側）。棟は X 方向に通るので、Left と Right が妻側。</summary>
    public enum WallSide
    {
        Front,
        Right,
        Back,
        Left,
    }

    public enum OpeningKind
    {
        Window,
        Door,
    }

    /// <summary>窓またはドア1つ分の配置。</summary>
    [Serializable]
    public class OpeningSpec
    {
        public OpeningKind kind = OpeningKind.Window;
        public WallSide wall = WallSide.Front;
        [Tooltip("何階か（0＝1階）")]
        [Min(0)] public int floor;
        [Tooltip("壁を外から見たときの左端から、開口部の中心までの距離（unit）")]
        public float center = 0.5f;

        public OpeningSpec() { }

        public OpeningSpec(OpeningKind kind, WallSide wall, int floor, float center)
        {
            this.kind = kind;
            this.wall = wall;
            this.floor = floor;
            this.center = center;
        }
    }

    /// <summary>
    /// 住宅1軒の設定値。HouseBuilder がこの値から形を作る。
    /// 単位は unit（1unit＝1マス＝128ドット、実寸の目安は4m）。寸法は 1/32unit（4ドット）単位にそろえる。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/House Spec", fileName = "House_Spec")]
    public class HouseSpec : ScriptableObject
    {
        [Header("本体")]
        [Tooltip("間口（X方向）")] public float width = 2f;
        [Tooltip("奥行き（Z方向）")] public float depth = 2f;
        [Min(1)] public int floors = 2;
        [Tooltip("1階分の高さ")] public float floorHeight = 0.75f;
        [Tooltip("基礎の高さ。外壁はこの上から始まる")] public float foundationHeight = 0.125f;
        [Tooltip("基礎が外壁より外へ出る長さ")] public float foundationOutset = 0.03125f;

        [Header("屋根")]
        public RoofShape roofShape = RoofShape.Gable;
        [Tooltip("外壁の上端から棟（屋根板の下面）までの高さ")] public float roofRise = 0.75f;
        [Tooltip("軒の出（水平距離）")] public float eaveOverhang = 0.1875f;
        [Tooltip("妻側で屋根が外壁より外へ出る長さ")] public float vergeOverhang = 0.1875f;
        [Tooltip("屋根板の厚み（屋根面に垂直な方向）")] public float roofThickness = 0.0625f;
        [Tooltip("棟の上にのせる部材の幅と高さ")] public float ridgeCapSize = 0.125f;

        [Header("煙突")]
        public bool chimney = true;
        [Tooltip("本体の中心からの位置（X, Z）。+Z は裏側")] public Vector2 chimneyPosition = new Vector2(0.5f, 0.375f);
        public float chimneySize = 0.25f;
        [Tooltip("棟の上面から煙突の上端までの高さ（4ドット単位に切り上げる）")] public float chimneyAboveRidge = 0.25f;

        [Header("窓・ドア")]
        [Tooltip("窓の幅と高さ。テクスチャ window_02 は 32×48 ドット（1マス128ドット）")] public Vector2 windowSize = new Vector2(0.25f, 0.375f);
        [Tooltip("各階の床から窓の下端まで")] public float windowSillHeight = 0.1875f;
        [Tooltip("ドアの幅と高さ。テクスチャ door_02 は 32×64 ドット（1マス128ドット）")] public Vector2 doorSize = new Vector2(0.25f, 0.5f);
        [Tooltip("窓とドアが壁からへこむ深さ。0.09375＝12ドット（2026-12-06：0.0625では窓の中に影が出なかったため深くした）")] public float recessDepth = 0.09375f;
        [Tooltip("窓台が壁から出る長さ")] public float sillProjection = 0.0625f;
        [Tooltip("窓台の厚み")] public float sillThickness = 0.0625f;
        [Tooltip("窓台が窓より左右にはみ出す長さ")] public float sillExtension = 0.03125f;
        [Tooltip("ドアの前の段1段分の奥行き")] public float doorStepDepth = 0.125f;
        [Tooltip("ドアの前の段の数。段の高さは基礎の高さを等分する（基礎0.125で2段なら1段0.0625＝8ドット）")] [Min(1)] public int doorStepCount = 2;
        public List<OpeningSpec> openings = DefaultOpenings();

        [Header("素材")]
        public Material wallMaterial;
        public Material roofMaterial;
        [Tooltip("軒裏・破風・窓台・開口部の内側・煙突の笠石など")] public Material trimMaterial;
        public Material windowMaterial;
        public Material doorMaterial;
        [Tooltip("基礎と玄関の踏み段（石積み）。空なら M_StoneBlock（stone_block_02_hi.png）を用意して入れる")] public Material stoneMaterial;

        public float WallTop => foundationHeight + floors * floorHeight;

        /// <summary>1軒目（House01）の窓とドアの配置。</summary>
        public static List<OpeningSpec> DefaultOpenings()
        {
            return new List<OpeningSpec>
            {
                new OpeningSpec(OpeningKind.Door, WallSide.Front, 0, 0.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Front, 0, 1.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Front, 1, 0.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Front, 1, 1.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Right, 0, 1f),
                new OpeningSpec(OpeningKind.Window, WallSide.Right, 1, 1f),
                new OpeningSpec(OpeningKind.Window, WallSide.Back, 0, 0.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Back, 0, 1.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Back, 1, 0.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Back, 1, 1.5f),
                new OpeningSpec(OpeningKind.Window, WallSide.Left, 0, 1f),
                new OpeningSpec(OpeningKind.Window, WallSide.Left, 1, 1f),
            };
        }
    }
}
