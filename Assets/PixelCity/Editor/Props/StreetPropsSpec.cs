using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 設備の設定値（2026-12-07 建物と設備）。StreetPropsBuilder がこの値から形を作る。
    /// 塊A：カフェのテーブルと椅子、パラソル。塊E：街灯、ベンチ、木の柵、郵便ポスト、自動販売機、バス停、信号機、道路標識、消火栓、ゴミ箱。
    /// 単位は unit（1unit＝1マス＝128ドット＝約4m）。1ドット＝1/128（約3cm）。大きさの基準はドア（32×64ドット＝1m×2m）と人の背丈（約1.7m＝54ドット）。
    /// 寸法は4ドットの倍数を基本にする。例外：家具・柱の細い部材（脚、天板、背もたれ、細い柱）は2ドット（4ドットでは太すぎて、L2で別の物に見えるため）。
    /// 色は、塗装の下地の絵（paint_base_01、明るい灰色のまだら）にマテリアルの色を掛けて付ける（無地の面にしない）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Street Props Spec", fileName = "StreetProps_Spec")]
    public class StreetPropsSpec : ScriptableObject
    {
        public const float Dot = 1f / 128f;

        [Header("カフェのテーブル（丸、1本脚）と椅子2脚")]
        [Tooltip("天板の半径（16ドット＝直径1m。2026-12-07 の直しで12から大きくした：街角の距離で形が分かるように）")] public float tableRadius = 16 * Dot;
        [Tooltip("天板の上面の高さ（28ドット）")] public float tableHeight = 28 * Dot;
        [Tooltip("天板の厚み（4ドット）")] public float tableTop = 4 * Dot;
        [Tooltip("椅子の座面の大きさ（16ドット角）、座面の高さ（20ドット）、背もたれの高さ（座面から16ドット）。実物より大きい")] public Vector3 chair = new Vector3(16 * Dot, 20 * Dot, 16 * Dot);
        [Tooltip("椅子を置く、テーブルの中心からの距離")] public float chairDistance = 30 * Dot;

        [Header("パラソル（縞の布は日よけと同じ絵）")]
        [Tooltip("傘の頂点の高さ（72ドット＝2.25m）")] public float parasolHeight = 72 * Dot;
        [Tooltip("傘の半径（36ドット＝直径2.25m）")] public float parasolRadius = 36 * Dot;
        [Tooltip("頂点から縁までの下がり（8ドット）と、縁から垂れる布（4ドット）")] public Vector2 parasolDrop = new Vector2(8 * Dot, 4 * Dot);
        [Range(6, 16)] public int parasolSides = 8;
        [Tooltip("おもりの台（16ドット角、高さ4ドット）")] public Vector3 parasolBase = new Vector3(16 * Dot, 4 * Dot, 16 * Dot);

        [Header("E1 街灯（柱の上に灯具。高さ約4m＝128ドット）")]
        [Tooltip("灯具の下端までの高さ（108ドット）")] public float lampPost = 108 * Dot;
        [Tooltip("灯具のガラスの箱（幅・高さ。12×16ドット）")] public Vector2 lampGlass = new Vector2(12 * Dot, 16 * Dot);
        [Tooltip("灯具の光って見える色（HDR。夜の光で光のにじみが出る強さ）")] [ColorUsage(false, true)] public Color lampEmission = new Color(1.8f, 1.15f, 0.5f); // 2026-12-07：暖かい色に見え、夜の画面で光って見える値（6.0・4.6・3.0 と 4.0・2.7・1.3 では色調整のあと白く飛んだ）

        [Header("E2 ベンチ（木の座面、金属の脚）")]
        [Tooltip("長さ（48ドット＝1.5m）、座面の高さ（16ドット）、奥行き（16ドット）")] public Vector3 bench = new Vector3(48 * Dot, 16 * Dot, 16 * Dot);
        [Tooltip("背もたれの、座面からの高さ（12ドット）")] public float benchBack = 12 * Dot;

        [Header("E3 木の柵（高さ約1m）")]
        [Tooltip("作る長さの一覧（Prefab：Fence01_長さ×100）")] public List<float> fenceLengths = new List<float> { 0.75f, 1.0f, 2.0f };
        [Tooltip("柵の高さ（板の上端。28ドット）と、柱の高さ（32ドット）")] public Vector2 fenceHeight = new Vector2(28 * Dot, 32 * Dot);
        [Tooltip("柱の間隔（64ドット＝2m）")] public float fencePostSpacing = 64 * Dot;

        [Header("E4 郵便ポスト（丸い、赤）")]
        [Tooltip("半径（7ドット）、胴の高さ（40ドット）")] public Vector2 postBox = new Vector2(7 * Dot, 40 * Dot);

        [Header("E5 自動販売機（1m×0.75m×1.8m）")]
        public Vector3 vending = new Vector3(32 * Dot, 56 * Dot, 24 * Dot);

        [Header("E6 バス停（標識の柱、小さな屋根、ベンチ）")]
        [Tooltip("標識の柱の高さ（80ドット）と、丸い標識の半径（14ドット。sign_busstop_02 の28ドット角に合わせる）")] public Vector2 busSign = new Vector2(80 * Dot, 14 * Dot);
        [Tooltip("屋根の幅・高さ・奥行き（64×76×28ドット）")] public Vector3 busShelter = new Vector3(64 * Dot, 76 * Dot, 28 * Dot);

        [Header("E7 信号機（交差点用。灯りは色の面）")]
        [Tooltip("柱の高さ（144ドット）と、腕の長さ（112ドット＝3.5m。灯りの面が −Z を向くとき、腕は +X へ出る＝来る車から見て、柱が左、灯器が車線の中央の上）")] public Vector2 signalPole = new Vector2(144 * Dot, 112 * Dot);
        [Tooltip("灯器の箱（幅・高さ・奥行き。48×16×10ドット）")] public Vector3 signalHead = new Vector3(48 * Dot, 16 * Dot, 10 * Dot);

        [Header("E8 道路標識（丸と三角）")]
        [Tooltip("柱の高さ（板の下端まで。64ドット）と、板の大きさ（40ドット。実物より大きい）。柱の太さは4ドット")] public Vector2 roadSign = new Vector2(64 * Dot, 40 * Dot);

        [Header("E9 消火栓（赤）")]
        [Tooltip("半径（8ドット）、高さ（36ドット）。実物より大きい")] public Vector2 hydrant = new Vector2(8 * Dot, 36 * Dot);

        [Header("E10 ゴミ箱")]
        [Tooltip("半径（9ドット）、高さ（36ドット）。実物より大きい")] public Vector2 bin = new Vector2(9 * Dot, 36 * Dot);

        [Header("色（塗装。マテリアルが無ければ作る）")]
        [Tooltip("テーブルの天板、椅子の座面と背もたれ（明るい木の色。2026-12-07 の直しで濃い緑から変えた）")] public Color furnitureColor = new Color32(0xB5, 0x83, 0x4F, 0xFF);
        [Tooltip("テーブルと椅子の脚（生成り）")] public Color furnitureFrameColor = new Color32(0xE6, 0xDC, 0xC4, 0xFF);
        public Color poleColor = new Color32(0x3A, 0x3A, 0x3C, 0xFF);
        public Color concreteColor = new Color32(0xA8, 0xA4, 0x9C, 0xFF);

        [Header("素材（空なら用意して入れる）")]
        public Material furnitureMaterial;
        public Material furnitureFrameMaterial;
        public Material poleMaterial;
        public Material concreteMaterial;
        public Material canopyMaterial;
    }
}
