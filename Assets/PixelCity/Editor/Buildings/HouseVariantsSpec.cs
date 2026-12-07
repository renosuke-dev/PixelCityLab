using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    [Serializable]
    public class HouseVariant
    {
        public RoofColor roof;
        public WallFinish wall;
    }

    /// <summary>
    /// 住宅の色違いの設定値（2026-12-07 建物と設備 塊B）。元の住宅の設定値（baseSpec）の形はそのままで、屋根と外壁の素材だけを替えた Prefab を作る。
    /// 作る Prefab の名前：（元の名前）_（屋根）_（外壁）。例：House01_RedBrown_Render。元の住宅の Prefab と設定値は変えない。
    /// 屋根3×外壁3の9通りのうち、作る組み合わせを variants に並べる（切り替えは、この一覧の値だけ）。
    /// 外壁がレンガでない家は、煙突の本体をレンガにする（板張りの煙突にしないため）。
    /// </summary>
    [CreateAssetMenu(menuName = "PixelCity/House Variants Spec", fileName = "House_Variants")]
    public class HouseVariantsSpec : ScriptableObject
    {
        public HouseSpec baseSpec;
        public List<HouseVariant> variants = new List<HouseVariant>();
    }

}
