using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 倉庫の設定値（2026-12-07 建物と設備 塊D、F2）。FactoryBuilder.BuildWarehouse がこの値から形を作る。
    /// 切妻の大屋根の平屋。棟は奥行きの向き（Z）で、表（−Z）の妻面に大きな引き戸。壁と屋根は波板（同じ絵に、マテリアルで色を変える）。
    /// 引き戸は壁の外に付ける（4ドット出す）。上に戸車のレール（縁材の箱）。横の壁の高い位置に、工場と同じ格子窓。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Warehouse Spec", fileName = "Warehouse_Spec")]
    public class WarehouseSpec : ScriptableObject
    {
        [Tooltip("間口（X、妻面の幅）")] public float width = 3f;
        [Tooltip("奥行き（Z、棟の向き）")] public float length = 4f;
        [Tooltip("基礎の上から軒（壁の上端）まで（128ドット＝4m）")] public float eaveHeight = 1f;
        [Tooltip("軒から棟まで（64ドット。勾配 1/3）")] public float roofRise = 0.5f;
        [Tooltip("屋根が壁より外へ出る長さ（軒と妻側。8ドット）")] public float overhang = 0.0625f;
        [Tooltip("屋根の板の厚み（4ドット）")] public float roofThickness = 0.03125f;
        public Vector2 plinth = new Vector2(0.0625f, 0.03125f);
        [Tooltip("引き戸の大きさ（128×112ドット）と、壁から出す長さ（4ドット）")] public Vector2 doorSize = new Vector2(1f, 0.875f);
        public float doorOffset = 0.03125f;
        [Tooltip("引き戸の中心（表の壁の左端から）")] public float doorCenter = 1.5f;
        [Tooltip("横の壁の高い窓の、床から下端まで（88ドット）と、窓の中心の並び（壁の左端から）")] public float windowSill = 0.6875f;
        public List<float> sideWindows = new List<float> { 0.75f, 1.5f, 2.5f, 3.25f };

        [Header("素材（空なら用意して入れる）")]
        public Material wallMaterial, roofMaterial, doorMaterial, windowMaterial, trimMaterial, concreteMaterial;
    }
}
