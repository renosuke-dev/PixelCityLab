using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    public enum PlantCardKind
    {
        /// <summary>花壇の花の株（flower_bed_01。0＝赤、1＝黄、2＝白、3＝薄紫）。板0.1875（24ドット）。</summary>
        Flower,
        /// <summary>背の高い草（grass_tuft_tall_01。0・3＝ススキ、1＝葦、2＝葉だけ）。板0.5（64ドット）。</summary>
        TallGrass,
        /// <summary>今の草の房（grass_tuft_02）。板0.4375（56ドット）。</summary>
        GrassTuft,
        /// <summary>花壇の花の株・大きめ（flower_bed_02。色の並びは Flower と同じ）。板0.21875（28ドット）。2026-12-07 建物と設備：花壇を大きくしたときに使う</summary>
        FlowerLarge,
    }

    /// <summary>Prefab 1つの配置。</summary>
    [Serializable]
    public class NaturePlacement
    {
        public string label;
        [Tooltip("Assets/PixelCity/Prefabs/ の中の名前（.prefab なし）")] public string prefab;
        public Vector3 position;
        public float yaw;
        public float scale = 1f;
    }

    /// <summary>縦軸のまわりにカメラを向く板（草・花）の、まとまり1つ。</summary>
    [Serializable]
    public class PlantPatch
    {
        public string label;
        public PlantCardKind kind;
        [Tooltip("まとまりの中心（X, Z）")] public Vector2 center;
        [Tooltip("散らす範囲。x と y の両方が0より大きいとき長方形（幅, 奥行き）。そうでなければ円（radius）")] public Vector2 box;
        public float radius = 0.2f;
        [Tooltip("回す角度（度。長方形のとき）")] public float yaw;
        [Min(1)] public int count = 5;
        [Tooltip("絵の番号ごとの選ばれやすさ（0番から）。空なら同じ割合")] public List<float> variantWeights = new List<float>();
        [Tooltip("根元の高さ（鉢や花壇の土の面）")] public float baseHeight;
        public Vector2 scaleRange = new Vector2(0.9f, 1.1f);
        [Tooltip("ON：長方形の長い向きに、ほぼ等間隔に並べる（間隔の0.3倍まで前後にずらす）。花壇の株に使う（2026-12-07 建物と設備）。OFF：範囲の中にばらばらに置く")] public bool even;
        public int seed = 1;
    }

    /// <summary>
    /// TownLab の自然物の配置（2026-12-07 Phase 2 塊C）。TownNatureBuilder がこの値から、シーンの子「自然物」の下に置く。
    /// 絵柄仕様の第6章・第9章に従う：均等に並べない、草はまとめて置き何もない区間を長く取る、玄関の前は空ける。
    /// 一覧の撮影用の配置は、撮影の処理（NatureGallery）が持つ。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Town Nature Spec", fileName = "TownNature_Spec")]
    public class TownNatureSpec : ScriptableObject
    {
        public List<NaturePlacement> placements = new List<NaturePlacement>();
        public List<PlantPatch> patches = new List<PlantPatch>();

        [Header("板の素材（空なら用意して入れる）")]
        public Material flowerMaterial;
        [Tooltip("花壇の花（大きめ。flower_bed_02）")] public Material flowerLargeMaterial;
        public Material tallGrassMaterial;
        public Material grassTuftMaterial;
        [Tooltip("1unitが画面の何画素より小さく映ったら、草と花の板を描かない（L1 では出さない。草花の配置と同じ56）")] public float hideBelowPixelsPerUnit = 56f;
    }
}
