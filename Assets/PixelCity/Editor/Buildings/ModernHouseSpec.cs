using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum ModernOpeningKind
    {
        /// <summary>大きな窓（window_modern_01、64×64ドット＝2m角）。床から16ドット上</summary>
        Large,
        /// <summary>横長の窓（window_modern_02、96×24ドット）。床から48ドット上</summary>
        Strip,
        /// <summary>住宅と同じ大きさの窓（window_modern_03、32×48ドット）。床から24ドット上（住宅と同じ）</summary>
        Window,
        /// <summary>ドア（door_modern_01、32×64ドット）</summary>
        Door,
        /// <summary>掃き出し窓（バルコニーへ出る。window_modern_01 を床から。64×64ドット）。2026-12-07 建物と設備の直し</summary>
        Sliding,
    }

    [Serializable]
    public class ModernOpening
    {
        public ModernOpeningKind kind = ModernOpeningKind.Window;
        public WallSide wall = WallSide.Front;
        [Tooltip("壁を外から見たときの左端から、開口部の中心まで")] public float center = 0.5f;
        public ModernOpening() { }
        public ModernOpening(ModernOpeningKind k, WallSide w, float c) { kind = k; wall = w; center = c; }
    }

    /// <summary>箱1つ。下の面の中心 (x, y, z) と大きさ。外壁は白い塗り壁か板張り。屋根は、縁の立ち上がり（Parapet）か、薄い屋根の板（Slab）。</summary>
    [Serializable]
    public class ModernBox
    {
        public Vector3 bottomCenter;
        public Vector3 size = new Vector3(2f, 0.75f, 1.5f);
        [Tooltip("ON：板張り、OFF：白い塗り壁")] public bool wood;
        [Tooltip("ON：薄い屋根の板（四方へ出す）、OFF：縁の立ち上がりと笠木")] public bool slabRoof;
        public List<ModernOpening> openings = new List<ModernOpening>();
        // 2026-12-07 建物と設備の直し
        [Tooltip("壁の一部を板張りにする範囲（白い面を広くしないため。wood が OFF の箱だけ）")] public List<ModernZone> woodZones = new List<ModernZone>();
        [Tooltip("ON：壁の上端に、濃い色の帯（8ドット、4ドット出す）を回す。上の箱とのあいだをつなぐ")] public bool band;
        [Tooltip("ON：屋根の縁の立ち上がりの上に、金属の手すり（屋根の面から36ドット）を付ける（バルコニー）")] public bool railing;
    }

    /// <summary>壁の一部の範囲（外から見て左からの位置 s0〜s1、高さは壁の全部）。</summary>
    [Serializable]
    public class ModernZone
    {
        public WallSide wall = WallSide.Front;
        public float s0, s1 = 0.5f;
    }

    /// <summary>玄関の上の薄い庇（板）。</summary>
    [Serializable]
    public class ModernCanopy
    {
        public int box;
        public WallSide wall = WallSide.Front;
        public float center = 0.5f;
        [Tooltip("幅、前へ出す長さ、厚み（4ドット）")] public Vector3 size = new Vector3(0.5f, 0.1875f, 0.03125f);
        [Tooltip("箱の床から、庇の下面まで")] public float height = 0.5625f;
    }

    /// <summary>
    /// モダンな家の設定値（2026-12-07 建物と設備 塊B、H4）。ModernHouseBuilder がこの値から形を作る。
    /// 箱を組み合わせた2階建て（平らな屋根）。大きな窓、白い塗り壁に一部板張り、玄関の上に薄い庇。
    /// ほかの住宅と同じ街に見えるよう、ドット（1マス128ドット）、窓とドアの大きさ（窓32×48・ドア32×64）、へこみ（12ドット）、基礎の段差（4ドット）、
    /// 縁の厚み（8ドット）を住宅01と合わせる。2つ目の箱は、下の箱の縁から4ドット以上内側に置く（壁の面が重なってちらつかないように）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Modern House Spec", fileName = "ModernHouse_Spec")]
    public class ModernHouseSpec : ScriptableObject
    {
        public List<ModernBox> boxes = new List<ModernBox>();
        public List<ModernCanopy> canopies = new List<ModernCanopy>();
        [Tooltip("基礎（コンクリート）の高さと、外へ出る長さ")] public Vector2 plinth = new Vector2(0.0625f, 0.03125f);
        [Tooltip("窓とドアのへこみ（12ドット。住宅と同じ）")] public float recessDepth = 0.09375f;
        [Tooltip("縁の立ち上がりの高さ・厚み（8・4ドット）")] public Vector2 parapet = new Vector2(0.0625f, 0.03125f);
        [Tooltip("笠木の厚みと出（4・4ドット）")] public Vector2 coping = new Vector2(0.03125f, 0.03125f);
        [Tooltip("薄い屋根の板の厚みと出（8・12ドット）")] public Vector2 slab = new Vector2(0.0625f, 0.09375f);
        [Tooltip("ドアの前の段の奥行き（1段。高さは基礎と同じ）")] public float doorStepDepth = 0.125f;

        [Header("素材（空なら用意して入れる）")]
        public Material renderMaterial, woodMaterial, trimMaterial, roofMaterial, concreteMaterial;
        public Material largeWindowMaterial, stripWindowMaterial, windowMaterial, doorMaterial, canopyMaterial;

        // 2026-12-08 重さの対策と作り込みの見本 塊D：作り込み（見本 House04_Detail だけ ON。House04 は OFF のまま）
        [Tooltip("ON：窓の枠と窓台、玄関の枠・表札・灯り・郵便受け、帯の水切り、手すりの下の横木と台座、壁の下の水切り、雨どい、庇の鼻先を足す")] public bool detail;
        [Tooltip("詳しい部品（金属）のマテリアル。空なら canopyMaterial")] public Material detailMetalMaterial;
        [Tooltip("表札・灯りのかさなど、明るい部品のマテリアル。空なら trimMaterial")] public Material detailLightMaterial;
    }
}
