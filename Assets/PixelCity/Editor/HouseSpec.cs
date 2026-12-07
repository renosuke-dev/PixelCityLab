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
        [Tooltip("屋根板（下地）の厚み（屋根面に垂直な方向）。この上に瓦の段をのせる")] public float roofThickness = 0.0625f;

        // 2026-12-07 瓦の形（屋根の面を、瓦の絵の段ごとに少しずつ重なる段にする）
        [Header("屋根の瓦")]
        [Tooltip("瓦の段の間隔（屋根面に沿った長さ）。瓦の絵（roof_tile_02_hi）の1段16ドット＝0.125。絵の段の境目（隙間の行）と形の段の境目を合わせる")]
        public float tileCourse = 0.125f;
        [Tooltip("段の下の端の持ち上がり（屋根面に垂直）。大きいと、のこぎりの歯のように見える")] public float tileLift = 0.0234375f;
        [Tooltip("段の上面の陰影を、屋根の面の向きへ寄せる割合（0＝段の本当の傾き、1＝屋根の面と同じ）。段の上面は屋根の面より少しゆるい傾きなので、0だと夕方の低い日差しで屋根全体が暗くなる")]
        [Range(0f, 1f)] public float tileNormalToRoof = 1f;
        [Tooltip("瓦の厚み（段の上の端での、下地からの高さ）")] public float tileThickness = 0.015625f;
        [Tooltip("軒先と妻側で、瓦が下地（鼻隠し・破風）より外へ出る長さ")] public float tileOverhang = 0.015625f;
        [Tooltip("棟瓦1枚の長さ（棟の長さを、この長さに近い同じ長さで等分する）")] public float ridgeTileLength = 0.125f;
        [Tooltip("棟瓦の幅（棟から左右へ半分ずつ）")] public float ridgeTileWidth = 0.1875f;
        [Tooltip("棟瓦の頂部の高さ（下地の棟の線から）")] public float ridgeTileHeight = 0.0625f;
        [Tooltip("棟瓦どうしの重なりの段（1枚ごとの端の持ち上がり）")] public float ridgeTileLift = 0.015625f;

        [Header("煙突")]
        public bool chimney = true;
        [Tooltip("本体の中心からの位置（X, Z）。+Z は裏側")] public Vector2 chimneyPosition = new Vector2(0.5f, 0.375f);
        public float chimneySize = 0.25f;
        [Tooltip("棟の上面から煙突の上端までの高さ（1/16unit単位に切り上げる）")] public float chimneyAboveRidge = 0.25f;
        // 2026-12-07 煙道の穴（笠石の中央に1つ）
        [Tooltip("笠石の上面の中央にあける煙道の穴の大きさ（正方形）。笠石は煙突の太さ＋左右4ドットずつ（煙突0.25なら40ドット）。20ドット＝0.15625で縁が左右10ドットずつ（12〜24ドットをL2と近景で比べて決めた）。0なら穴なし")] public float flueSize = 0.15625f;
        [Tooltip("煙道の穴の深さ（笠石の上面から）")] public float flueDepth = 0.25f;
        [Tooltip("穴の内側の、上の帯（すすけたレンガ。flueMaterial）の深さ。その下は flueDeepMaterial")] public float flueRimDepth = 0.03125f;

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

        // 2026-12-07 Phase 2 建物と設備：L字の家（H3）。本体の表の壁から、前へ翼を出す。翼の棟は本体の棟と直角（Z方向）。
        // 翼の屋根は本体と同じ勾配で、本体の棟まで延ばす（本体の屋根より低い所は本体の屋根の下に隠れ、交わる線が谷になる）
        [Header("L字の翼（OFF なら、ふつうの長方形の家）")]
        public bool wing;
        [Tooltip("翼の中心の X（本体の中心から）")] public float wingCenterX = 0.6875f;
        [Tooltip("翼の幅（X方向。翼の先の妻面の幅）")] public float wingWidth = 1.25f;
        [Tooltip("翼が本体の表の壁から前へ出る長さ")] public float wingLength = 1.0f;
        [Tooltip("翼の窓とドア。壁の名前は、Front＝翼の先の妻面（道路の側）、Left＝翼の左の面（−X）、Right＝翼の右の面（+X）。Back は使わない。位置は外から見て左から")]
        public List<OpeningSpec> wingOpenings = new List<OpeningSpec>();

        [Header("素材")]
        [Tooltip("煙突の本体（2026-12-07 建物と設備）。空なら外壁と同じ。外壁が塗り壁・板張りの家では、レンガを入れる")] public Material chimneyMaterial;
        public Material wallMaterial;
        public Material roofMaterial;
        [Tooltip("軒裏・破風・窓台・開口部の内側・煙突の笠石など")] public Material trimMaterial;
        public Material windowMaterial;
        public Material doorMaterial;
        [Tooltip("基礎と玄関の踏み段（石積み）。空なら M_StoneBlock（stone_block_02_hi.png）を用意して入れる")] public Material stoneMaterial;
        [Tooltip("煙道の穴の内側の上の帯。空なら M_ChimneyFlue（外壁のレンガの絵を暗くした色）を用意して入れる")] public Material flueMaterial;
        [Tooltip("煙道の穴の奥と底。空なら M_ChimneyFlueDeep（さらに暗い色）を用意して入れる")] public Material flueDeepMaterial;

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
