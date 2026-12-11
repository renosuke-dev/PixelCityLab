using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>カフェの開口部の種類。</summary>
    public enum CafeOpeningKind
    {
        /// <summary>1階の大きな店の窓（window_shop_01、96×64ドット）。</summary>
        ShopWindow,
        /// <summary>入口のドア（door_02）。</summary>
        Door,
        /// <summary>住宅と同じ大きさの窓（window_02）。</summary>
        Window,
        /// <summary>ベランダへ出る掃き出し窓（door_balcony_01、32×64ドット。床から）。2026-12-07 建物と設備の直し</summary>
        BalconyDoor,
    }

    [Serializable]
    public class CafeOpening
    {
        public CafeOpeningKind kind = CafeOpeningKind.Window;
        public WallSide wall = WallSide.Front;
        [Min(0)] public int floor;
        [Tooltip("壁を外から見たときの左端から、開口部の中心までの距離（unit）")] public float center = 0.5f;

        public CafeOpening() { }
        public CafeOpening(CafeOpeningKind kind, WallSide wall, int floor, float center)
        {
            this.kind = kind; this.wall = wall; this.floor = floor; this.center = center;
        }
    }

    /// <summary>日よけ1つ。壁を外から見たときの左端からの範囲（start〜end）に付ける。</summary>
    [Serializable]
    public class CafeAwning
    {
        public WallSide wall = WallSide.Front;
        public float start = 0.125f;
        public float end = 1f;
    }

    /// <summary>看板の板1枚（文字なし）。</summary>
    [Serializable]
    public class CafeSign
    {
        public WallSide wall = WallSide.Front;
        [Tooltip("壁を外から見たときの左端から、看板の中心まで")] public float center = 1.25f;
        [Tooltip("幅と高さ。sign_board_01（192×16ドット）なら 1.5×0.125")] public Vector2 size = new Vector2(1.5f, 0.125f);
        [Tooltip("地面から看板の下端まで（壁に付ける看板だけ）")] public float bottom = 0.796875f;
        [Tooltip("ON：屋根の縁（立ち上がりと笠木）の上に立てる看板（2026-12-07 建物と設備）。下端は笠木の上、厚みは立ち上がりの壁と同じ。OFF：壁に付ける板")]
        public bool onParapet;
    }

    /// <summary>
    /// 建物の前の床（2026-12-07 建物と設備）。カフェのテラス（敷石）、大きな店の駐車場など。
    /// 壁（wall）の外側に、基礎の外面から depth（壁の面から測る）まで。壁に沿って、壁の左端より extendStart、右端より extendEnd だけ広げる。
    /// 高さ height の板（上面と、外へ向く3つの側面）。駐車場の線（lines）は、床の上に1ドット浮かせた細い板。
    /// </summary>
    [Serializable]
    public class CafeForecourt
    {
        public WallSide wall = WallSide.Front;
        [Tooltip("壁の面から、床の外の端まで")] public float depth = 0.5f;
        [Tooltip("壁の左端（外から見て）より外へ広げる長さ")] public float extendStart;
        [Tooltip("壁の右端より外へ広げる長さ")] public float extendEnd;
        [Tooltip("床の高さ（4ドット）")] public float height = 0.03125f;
        [Tooltip("駐車場の線：壁に沿った位置（壁の左端から）。線は壁から外へ向かう。空なら線なし")] public List<float> lines = new List<float>();
        [Tooltip("線の長さ（壁の側の端から）と、線の太さ（4ドット）")] public Vector2 lineSize = new Vector2(0.5f, 0.03125f);
        [Tooltip("線を始める位置（壁の面から）")] public float lineStart = 0.25f;
    }

    /// <summary>建物に付ける物（2026-12-07 建物と設備の直し）。Prefabs/ の Prefab を、建物の Prefab の子（名前「付属_…」）として置く。位置は建物の原点から（地面が y＝0）。</summary>
    [Serializable]
    public class CafeAttachment
    {
        public string prefab;
        public Vector3 position;
        public float yaw;
    }

    /// <summary>ベランダ1つ（2026-12-07 建物と設備）。床の板（縁材）と、手すりの壁（外壁と同じ素材）。</summary>
    [Serializable]
    public class CafeBalcony
    {
        public WallSide wall = WallSide.Front;
        [Min(1)] public int floor = 1;
        [Tooltip("壁を外から見たときの左端から、ベランダの左端・右端まで")] public float start = 0.25f;
        public float end = 1.0f;
    }

    /// <summary>屋上の箱（換気口、点検口など）。</summary>
    [Serializable]
    public class CafeRoofBox
    {
        [Tooltip("本体の中心からの位置（X, Z）")] public Vector2 center;
        [Tooltip("大きさ（X, 高さ, Z）")] public Vector3 size = new Vector3(0.25f, 0.25f, 0.25f);
        [Tooltip("ON：外壁のレンガ、OFF：縁材")] public bool brick = true;
        [Tooltip("ON：表（−Z）の面にドア（へこませる）。屋上へ上がる階段の出口の小屋（2026-12-07 建物と設備の直し）")] public bool door;
        [Tooltip("ON：点検の口（低い縁材の立ち上がりに、金属のふた。ふたは railMaterial、1ドット外へ出る）。2026-12-12 商店を仕上げる")] public bool hatch;
    }

    /// <summary>
    /// 角のカフェの設定値（2026-12-07 Phase 2 塊B）。CafeBuilder がこの値から形を作る。
    /// 住宅（HouseSpec）とは別の種類の建物として、設定値の種類を足した（汎用の建物生成ツールにはしない）。
    /// 2階建て、平らな屋根（陸屋根）と屋根の縁の立ち上がり（パラペット）、1階に店の窓・入口・日よけ・看板の板。
    /// 単位は unit（1unit＝1マス＝128ドット、実寸の目安は4m）。寸法は 1/32unit（4ドット）単位にそろえる（例外は書いた）。
    /// 壁の名前（Front など）は住宅と同じ：Front は −Z 側、外から見て左から右へ位置を数える。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Cafe Spec", fileName = "Cafe_Spec")]
    public class CafeSpec : ScriptableObject
    {
        [Header("本体")]
        [Tooltip("間口（X方向）。住宅01は2")] public float width = 2.5f;
        [Tooltip("奥行き（Z方向）。住宅01は2")] public float depth = 2.25f;
        [Min(1)] public int floors = 2;
        [Tooltip("1階分の高さ（住宅と同じ96ドット）")] public float floorHeight = 0.75f;
        [Tooltip("基礎の高さ（店なので低い。8ドット）")] public float foundationHeight = 0.0625f;
        [Tooltip("基礎が外壁より外へ出る長さ（4ドット）")] public float foundationOutset = 0.03125f;

        [Header("平らな屋根と縁")]
        [Tooltip("屋根の面から立ち上がりの上端まで（笠木の下まで。16ドット）")] public float parapetHeight = 0.125f;
        [Tooltip("立ち上がりの壁の厚み（8ドット）")] public float parapetThickness = 0.0625f;
        [Tooltip("笠木（立ち上がりの上にのせる縁材）の厚み（8ドット）")] public float copingThickness = 0.0625f;
        [Tooltip("笠木が立ち上がりの壁より内外へ出る長さ（4ドット）")] public float copingOverhang = 0.03125f;
        [Tooltip("屋根の高さに回す軒の帯（縁材）の高さ（8ドット）")] public float corniceHeight = 0.0625f;
        [Tooltip("軒の帯が外壁から出る長さ（4ドット）")] public float corniceProjection = 0.03125f;
        public List<CafeRoofBox> roofBoxes = new List<CafeRoofBox>
        {
            new CafeRoofBox { center = new Vector2(0.75f, 0.625f), size = new Vector3(0.25f, 0.25f, 0.25f), brick = true },
            new CafeRoofBox { center = new Vector2(-0.625f, 0.5f), size = new Vector3(0.25f, 0.09375f, 0.1875f), brick = false },
        };

        [Header("窓・ドア")]
        [Tooltip("住宅と同じ窓（window_02、32×48ドット）")] public Vector2 windowSize = new Vector2(0.25f, 0.375f);
        [Tooltip("各階の床から窓の下端まで")] public float windowSillHeight = 0.1875f;
        [Tooltip("店の窓（window_shop_01、96×64ドット）")] public Vector2 shopWindowSize = new Vector2(0.75f, 0.5f);
        [Tooltip("床から店の窓の下端まで（腰壁。24ドット）")] public float shopWindowSillHeight = 0.1875f;
        [Tooltip("ドア（door_02、32×64ドット）")] public Vector2 doorSize = new Vector2(0.25f, 0.5f);
        [Tooltip("窓とドアが壁からへこむ深さ（12ドット。住宅と同じ）")] public float recessDepth = 0.09375f;
        [Tooltip("窓台が壁から出る長さ")] public float sillProjection = 0.0625f;
        [Tooltip("窓台の厚み")] public float sillThickness = 0.0625f;
        [Tooltip("窓台が窓より左右にはみ出す長さ")] public float sillExtension = 0.03125f;
        [Tooltip("店の窓の窓台（細い）の出と厚み（4ドット）")] public float shopSill = 0.03125f;
        [Tooltip("ドアの前の段の奥行き（段は基礎の高さで1段）")] public float doorStepDepth = 0.125f;
        public List<CafeOpening> openings = DefaultOpenings();

        [Header("日よけ（布の庇）")]
        [Tooltip("1階の床から、日よけの上端（壁に付く線）まで。店の窓の上端（0.6875）の2ドット上（例外：2ドット）")] public float awningTop = 0.703125f;
        [Tooltip("壁から前へ出る長さ（32ドット＝1m。2026-12-07：48ドットでは L2 の俯角で店の窓がほぼ隠れたため縮めた）")] public float awningProjection = 0.25f;
        [Tooltip("前の端の下がり（16ドット）")] public float awningDrop = 0.125f;
        [Tooltip("前の端から垂れる布の高さ（8ドット）")] public float valanceHeight = 0.0625f;
        public List<CafeAwning> awnings = new List<CafeAwning>
        {
            new CafeAwning { wall = WallSide.Front, start = 0.125f, end = 2.4375f },
            new CafeAwning { wall = WallSide.Left, start = 0.25f, end = 2.1875f },
        };

        [Header("看板")]
        [Tooltip("看板が壁から出る長さ（4ドット）")] public float signProjection = 0.03125f;
        public List<CafeSign> signs = new List<CafeSign> { new CafeSign() };

        [Header("前の床（テラス・駐車場。2026-12-07 建物と設備）")]
        public List<CafeForecourt> forecourts = new List<CafeForecourt>();

        [Header("ベランダ（2026-12-07 建物と設備）")]
        [Tooltip("床の板の出（壁から）")] public float balconyDepth = 0.25f;
        [Tooltip("床の板の厚み（8ドット）")] public float balconySlab = 0.0625f;
        [Tooltip("手すりの壁の高さ（床の上面から。32ドット＝1m）と厚み（4ドット）")] public Vector2 balconyWall = new Vector2(0.25f, 0.03125f);
        public List<CafeBalcony> balconies = new List<CafeBalcony>();

        // 2026-12-07 建物と設備の直し
        [Header("屋上の手すり（屋根の縁の上。屋上の客席）")]
        public bool roofRailing;
        [Tooltip("手すりの上端の、屋根の面からの高さ（40ドット＝1.25m）")] public float roofRailingHeight = 0.3125f;
        [Header("腰壁（外壁の下の部分を別の素材にする。白い面を広くしないため）")]
        [Tooltip("基礎の上からの高さ。0 なら腰壁なし")] public float lowerWallHeight;
        [Header("付ける物（テーブル、パラソル、花の台など。Prefab を子として置く）")]
        public List<CafeAttachment> attachments = new List<CafeAttachment>();

        // 2026-12-11 作り込みの見本（4枚比べ）の C：大きな前後関係。既定（0・false）は、今までと同じ形（今の建物は変わらない）
        [Header("前後関係（作り込みの見本 2026-12-11。既定は今までと同じ）")]
        [Tooltip("入口（ドア）のへこみの深さ。0 なら recessDepth と同じ")] public float doorRecessDepth;
        [Tooltip("入口のへこみの内側の左右の面を、外壁の素材にする（深い入口の内側の壁）。OFF は縁材")] public bool doorRevealWall;
        [Tooltip("布の日よけの厚み（上の面と下の面の間。垂れにも同じ厚み）。0 なら厚みなし（表と裏の板）")] public float awningThickness;
        [Tooltip("日よけの支えの腕の数（壁から、前の端の下へ斜めに。両端と、その間に等間隔。素材は railMaterial）。0 ならなし")] public int awningArms;
        [Tooltip("1階と2階の間に回す帯（縁材）の高さ。0 ならなし。開口部とは重ねない")] public float beltHeight;
        [Tooltip("帯が壁から出る長さ")] public float beltProjection;
        [Tooltip("建物の4つの角の柱（縁材）の、壁に沿った幅。0 ならなし")] public float pilasterWidth;
        [Tooltip("角の柱が壁から出る長さ")] public float pilasterProjection;
        [Tooltip("壁に付ける看板を、壁から離す長さ（支えの金具 2本で留める。素材は railMaterial）。0 なら今まで（壁に付いた板）")] public float signStandoff;
        [Tooltip("看板の板の厚み（signStandoff を使うときだけ）")] public float signThickness = 0.03125f;

        // 2026-12-12 商店を仕上げる（E）：残っていた所。既定（0・false）は、今までと同じ形
        [Header("仕上げ（商店を仕上げる 2026-12-12。既定は今までと同じ）")]
        [Tooltip("屋上の床を、立ち上がりの下端（WallTop）より下げる長さ（立ち上がりの内側の面が、その分高く見える）。0 なら今まで")] public float roofDrop;
        [Tooltip("基礎の上に回す、腰の石の帯（石材）の高さ。0 ならなし。入口とは重ねない。角の柱は、この帯の上から")] public float plinthHeight;
        [Tooltip("腰の石の帯が壁から出る長さ（角の柱より出す）")] public float plinthProjection;
        [Tooltip("日よけの前のふちの棒と、両端の金具（壁の金具から前の棒まで、日よけの端に沿った平たい棒）。素材は railMaterial。腕（awningArms）の代わり")] public bool awningFrame;

        [Header("素材")]
        public Material wallMaterial;
        [Tooltip("平らな屋根の面（roof_flat_01）")] public Material roofMaterial;
        [Tooltip("笠木、軒の帯、窓台、開口部の内側、看板の小口")] public Material trimMaterial;
        public Material windowMaterial;
        public Material doorMaterial;
        [Tooltip("基礎とドアの前の段")] public Material stoneMaterial;
        public Material shopWindowMaterial;
        public Material awningMaterial;
        public Material signMaterial;
        [Tooltip("前の床（敷石・コンクリート）。空なら M_Paving（paving_stone_01）")] public Material forecourtMaterial;
        [Tooltip("駐車場の線。空なら M_RoadPaint")] public Material lineMaterial;
        [Tooltip("ベランダの手すりの壁。空なら外壁と同じ")] public Material balconyMaterial;
        [Tooltip("屋上の手すり。空なら M_PaintCharcoal")] public Material railMaterial;
        [Tooltip("腰壁")] public Material lowerWallMaterial;
        [Tooltip("ベランダへ出る掃き出し窓。空なら M_DoorBalcony（door_balcony_01）")] public Material balconyDoorMaterial;

        public float WallTop => foundationHeight + floors * floorHeight;

        /// <summary>
        /// 1軒目（Cafe01）の開口部。Front（−Z、表の道路）と Left（−X、横の道路）が道路に面する。交差点の角は Front の左端＝Left の右端。
        /// 1階：表に入口と店の窓2つ、横に店の窓2つ。2階：住宅と同じ窓。裏（Back）と Right（住宅01の側）は窓を少なめ。
        /// </summary>
        public static List<CafeOpening> DefaultOpenings()
        {
            var k = CafeOpeningKind.ShopWindow; var d = CafeOpeningKind.Door; var w = CafeOpeningKind.Window;
            return new List<CafeOpening>
            {
                new CafeOpening(d, WallSide.Front, 0, 0.375f),
                new CafeOpening(k, WallSide.Front, 0, 1.125f),
                new CafeOpening(k, WallSide.Front, 0, 2.0f),
                new CafeOpening(w, WallSide.Front, 1, 0.375f),
                new CafeOpening(w, WallSide.Front, 1, 1.0f),
                new CafeOpening(w, WallSide.Front, 1, 1.625f),
                new CafeOpening(w, WallSide.Front, 1, 2.25f),
                new CafeOpening(k, WallSide.Left, 0, 0.75f),
                new CafeOpening(k, WallSide.Left, 0, 1.6875f),
                new CafeOpening(w, WallSide.Left, 1, 0.5f),
                new CafeOpening(w, WallSide.Left, 1, 1.125f),
                new CafeOpening(w, WallSide.Left, 1, 1.75f),
                new CafeOpening(w, WallSide.Right, 0, 1.125f),
                new CafeOpening(w, WallSide.Right, 1, 0.75f),
                new CafeOpening(w, WallSide.Right, 1, 1.5f),
                new CafeOpening(d, WallSide.Back, 0, 0.5f),
                new CafeOpening(w, WallSide.Back, 0, 1.5f),
                new CafeOpening(w, WallSide.Back, 1, 0.75f),
                new CafeOpening(w, WallSide.Back, 1, 1.75f),
            };
        }
    }
}
