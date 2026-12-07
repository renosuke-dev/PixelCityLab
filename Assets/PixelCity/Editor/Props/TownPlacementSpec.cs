using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// TownLab に Prefab を置く一覧（2026-12-07 建物と設備）。TownPlacementBuilder が、シーンの子 rootName の下に置き直す。
    /// 設備（TownProps_Spec：カフェのテーブル・パラソル、街灯、信号機など）と、新しい建物（TownBuildings_Spec）に使う。
    /// 1行の中身は自然物の配置と同じ（Prefab の名前、位置、向き、倍率）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/Town Placement Spec", fileName = "TownPlacement_Spec")]
    public class TownPlacementSpec : ScriptableObject
    {
        [Tooltip("シーンの中の親の名前（置き直すとき、この名前の物を消して作り直す）")] public string rootName = "設備";
        public List<NaturePlacement> placements = new List<NaturePlacement>();
    }
}
