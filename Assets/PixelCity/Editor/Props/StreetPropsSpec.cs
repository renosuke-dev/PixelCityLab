using System;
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
        [Tooltip("天板の半径（12ドット＝直径75cm）")] public float tableRadius = 12 * Dot;
        [Tooltip("天板の上面の高さ（24ドット＝75cm）")] public float tableHeight = 24 * Dot;
        [Tooltip("天板の厚み（2ドット。例外）")] public float tableTop = 2 * Dot;
        [Tooltip("椅子の座面の大きさ（12ドット角）、座面の高さ（16ドット＝50cm）、背もたれの高さ（座面から12ドット）")] public Vector3 chair = new Vector3(12 * Dot, 16 * Dot, 12 * Dot);
        [Tooltip("椅子を置く、テーブルの中心からの距離")] public float chairDistance = 22 * Dot;

        [Header("パラソル（縞の布は日よけと同じ絵）")]
        [Tooltip("傘の頂点の高さ（72ドット＝2.25m）")] public float parasolHeight = 72 * Dot;
        [Tooltip("傘の半径（36ドット＝直径2.25m）")] public float parasolRadius = 36 * Dot;
        [Tooltip("頂点から縁までの下がり（8ドット）と、縁から垂れる布（4ドット）")] public Vector2 parasolDrop = new Vector2(8 * Dot, 4 * Dot);
        [Range(6, 16)] public int parasolSides = 8;
        [Tooltip("おもりの台（16ドット角、高さ4ドット）")] public Vector3 parasolBase = new Vector3(16 * Dot, 4 * Dot, 16 * Dot);

        [Header("色（塗装。マテリアルが無ければ作る）")]
        public Color furnitureColor = new Color32(0x2F, 0x4A, 0x3A, 0xFF);
        public Color poleColor = new Color32(0x3A, 0x3A, 0x3C, 0xFF);
        public Color concreteColor = new Color32(0xA8, 0xA4, 0x9C, 0xFF);

        [Header("素材（空なら用意して入れる）")]
        public Material furnitureMaterial;
        public Material poleMaterial;
        public Material concreteMaterial;
        public Material canopyMaterial;
    }
}
