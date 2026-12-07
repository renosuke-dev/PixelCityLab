using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum FactoryOpeningKind
    {
        /// <summary>高い位置の格子窓（window_factory_01、48×32ドット）。床から highWindowSill の高さ</summary>
        HighWindow,
        /// <summary>搬入口のシャッター（door_shutter_01、128×128ドット＝4m角）。上に縁材のまぐさ</summary>
        Shutter,
        /// <summary>人の出入りするドア（door_02、32×64ドット。住宅と同じ）</summary>
        Door,
    }

    [Serializable]
    public class FactoryOpening
    {
        public FactoryOpeningKind kind = FactoryOpeningKind.HighWindow;
        public WallSide wall = WallSide.Front;
        [Tooltip("壁を外から見たときの左端から、開口部の中心まで")] public float center = 0.5f;
        public FactoryOpening() { }
        public FactoryOpening(FactoryOpeningKind k, WallSide w, float c) { kind = k; wall = w; center = c; }
    }

    /// <summary>丸い煙突（レンガ）。下の台（レンガの箱）、少し細くなる筒、上の方の縁材の帯、てっぺんの縁と暗い穴。</summary>
    [Serializable]
    public class FactoryChimney
    {
        [Tooltip("本体の中心からの位置（X, Z）")] public Vector2 position;
        [Tooltip("筒の半径（下、上）")] public Vector2 radius = new Vector2(0.1875f, 0.140625f);
        [Tooltip("地面からてっぺんまでの高さ")] public float height = 4.5f;
        [Tooltip("下の台（レンガの角柱）の高さ。2026-12-07 まとめ作業 A-3：ボイラー室の屋根から立ち上げるときは、屋根より上まで")] public float baseHeight = 0.25f;
    }

    /// <summary>
    /// ボイラー室（2026-12-07 まとめ作業 A-3）。工場の裏の壁に付ける、平屋のレンガの小さな棟。平らな屋根（コンクリート）と縁材の立ち上がり、
    /// 人のドア（裏）、格子窓（右）。煙突はこの棟の屋根から立ち上げ、太い管（pipe）で本体とつなぐ。
    /// </summary>
    [Serializable]
    public class FactoryAnnex
    {
        [Tooltip("本体の中心からの、棟の中心（X, Z）。本体の裏の壁（+Z）に接する")] public Vector2 center = new Vector2(1.375f, 2.125f);
        [Tooltip("間口（X）と奥行き（Z）")] public Vector2 size = new Vector2(2.0f, 0.75f);
        [Tooltip("基礎の上から屋根の上面まで（128ドット＝4m）")] public float height = 1.0f;
        [Tooltip("太い管の高さ（基礎の上から）と半径")] public Vector2 pipe = new Vector2(0.6875f, 0.0625f);
        [Tooltip("太い管が本体の壁に入る位置の X（棟の左の壁から、本体の裏の壁に沿って伸ばす）")] public float pipeEndX = -0.625f;
    }

    /// <summary>
    /// 煙突のあるレンガの工場の設定値（2026-12-07 建物と設備 塊D、F1）。FactoryBuilder がこの値から形を作る。
    /// 大きな箱形（壁の高さは2階建て分）、のこぎり形の屋根（歯ごとに、表（−Z）へ下がる波板の斜面と、裏（+Z）を向く縦の明かり取り）、
    /// 高い煙突2本、大きな搬入口（シャッター）、高い位置に並ぶ小さな格子窓。妻側（左右）の壁は、のこぎりの形に立ち上げる。
    /// 住宅・商業と並べてひと目で工場と分かるよう、大きさ（間口5×奥行き3.5＝20m×14m）、のこぎり屋根、煙突で見分けられるようにする。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Factory Spec", fileName = "Factory_Spec")]
    public class FactorySpec : ScriptableObject
    {
        public float width = 5f;
        public float depth = 3.5f;
        [Tooltip("基礎の上から壁の上端まで（224ドット＝7m。2階建て分）")] public float wallHeight = 1.75f;
        [Tooltip("基礎（コンクリート）の高さと、外へ出る長さ")] public Vector2 plinth = new Vector2(0.0625f, 0.03125f);
        [Tooltip("のこぎりの歯の数（奥行きを等分）と、歯の高さ（明かり取りの高さ。48ドット）")] public int teeth = 4;
        public float toothHeight = 0.375f;
        [Tooltip("屋根が妻側の壁より外へ出る長さ")] public float verge = 0.0625f;
        [Tooltip("表と裏の壁の上端の帯（縁材）の高さと出")] public Vector2 eaveBand = new Vector2(0.0625f, 0.03125f);
        [Tooltip("高い窓の、床から下端まで（160ドット）")] public float highWindowSill = 1.25f;
        [Tooltip("窓とドアのへこみ（12ドット）")] public float recessDepth = 0.09375f;
        public List<FactoryOpening> openings = new List<FactoryOpening>();
        public List<FactoryChimney> chimneys = new List<FactoryChimney>();
        public List<FactoryAnnex> annexes = new List<FactoryAnnex>();

        [Header("素材（空なら用意して入れる）")]
        public Material wallMaterial, roofMaterial, glazingMaterial, windowMaterial, shutterMaterial, doorMaterial, trimMaterial, concreteMaterial, flueMaterial;
    }
}
