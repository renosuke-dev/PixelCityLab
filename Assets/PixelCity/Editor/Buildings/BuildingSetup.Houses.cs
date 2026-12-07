using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B：住宅の設定値（2026-12-07 建物と設備）。
    /// - H2 平屋（House02_Spec）：住宅01の形違い。切妻の1階建て。間口2.5×奥行き1.75。勾配は住宅01と同じ（0.75）。
    /// - H3 L字の2階建て（House03_Spec）：本体（間口2.75×奥行き1.75）の表の右寄りに、前へ1.0出る翼（幅1.25）。2つの切妻が直角に交わる。
    /// - 色違い（House01・02・03_Variants）：屋根3×外壁3。住宅01は9通りのうち、住宅01そのもの（灰青×レンガ）以外の8通り。H2・H3は2通りずつ
    ///   （設定値そのものが1通り目、色違いの一覧が2通り目）。
    /// 住宅01の設定値と Prefab は変えない。窓・ドア・基礎・縁材・瓦の段・棟瓦・煙突は住宅01と同じ値（同じ部品を使い回す）。
    /// </summary>
    public static partial class BuildingSetup
    {
        static OpeningSpec Win(WallSide w, int floor, float c) => new OpeningSpec(OpeningKind.Window, w, floor, c);
        static OpeningSpec Door(WallSide w, float c) => new OpeningSpec(OpeningKind.Door, w, 0, c);

        static HouseSpec House01() => AssetDatabase.LoadAssetAtPath<HouseSpec>($"{Models}/House01_Spec.asset");

        /// <summary>住宅01の値を写す（部品の寸法と素材を同じにするため）。</summary>
        static void CopyHouse01(HouseSpec s)
        {
            var h1 = House01();
            EditorUtility.CopySerialized(h1, s);
        }

        static partial void EnsureHouses(bool force, List<string> log)
        {
            var h2 = Make<HouseSpec>("House02_Spec", force, s =>
            {
                CopyHouse01(s);
                s.width = 2.5f; s.depth = 1.75f; s.floors = 1;
                s.roofRise = 0.65625f; // 84ドット。勾配 0.75（住宅01と同じ）
                s.chimneyPosition = new Vector2(0.75f, 0.25f);
                s.openings = new List<OpeningSpec>
                {
                    Win(WallSide.Front, 0, 0.375f), Door(WallSide.Front, 1.0f), Win(WallSide.Front, 0, 1.625f), Win(WallSide.Front, 0, 2.125f),
                    Win(WallSide.Right, 0, 0.875f), Win(WallSide.Left, 0, 0.875f),
                    Win(WallSide.Back, 0, 0.625f), Win(WallSide.Back, 0, 1.5f), Win(WallSide.Back, 0, 2.0f),
                };
                HouseVariantBuilder.Apply(s, RoofColor.RedBrown, WallFinish.Render);
            }, log);

            var h3 = Make<HouseSpec>("House03_Spec", force, s =>
            {
                CopyHouse01(s);
                s.width = 2.75f; s.depth = 1.75f; s.floors = 2;
                s.roofRise = 0.65625f;
                s.chimneyPosition = new Vector2(-0.75f, 0.25f);
                // 本体の表：翼（x 0.0625〜1.3125＝表の壁の s 1.4375〜2.6875）にかからない左側に、玄関と窓
                s.openings = new List<OpeningSpec>
                {
                    Win(WallSide.Front, 0, 0.375f), Door(WallSide.Front, 1.0f), Win(WallSide.Front, 1, 0.375f), Win(WallSide.Front, 1, 1.0f),
                    Win(WallSide.Left, 0, 0.875f), Win(WallSide.Left, 1, 0.875f),
                    Win(WallSide.Right, 0, 1.25f), Win(WallSide.Right, 1, 1.25f),
                    Win(WallSide.Back, 0, 0.5f), Win(WallSide.Back, 0, 1.375f), Win(WallSide.Back, 0, 2.25f),
                    Win(WallSide.Back, 1, 0.5f), Win(WallSide.Back, 1, 1.375f), Win(WallSide.Back, 1, 2.25f),
                };
                s.wing = true; s.wingCenterX = 0.6875f; s.wingWidth = 1.25f; s.wingLength = 1.0f;
                s.wingOpenings = new List<OpeningSpec>
                {
                    Win(WallSide.Front, 0, 0.375f), Win(WallSide.Front, 0, 0.875f), Win(WallSide.Front, 1, 0.625f),
                    Win(WallSide.Left, 0, 0.5f), Win(WallSide.Left, 1, 0.5f),
                    Win(WallSide.Right, 0, 0.5f), Win(WallSide.Right, 1, 0.5f),
                };
                HouseVariantBuilder.Apply(s, RoofColor.BlueGray, WallFinish.Wood);
            }, log);

            Make<HouseVariantsSpec>("House01_Variants", force, v =>
            {
                v.baseSpec = House01();
                foreach (RoofColor r in System.Enum.GetValues(typeof(RoofColor)))
                    foreach (WallFinish w in System.Enum.GetValues(typeof(WallFinish)))
                        if (!(r == RoofColor.BlueGray && w == WallFinish.Brick)) // 住宅01そのもの
                            v.variants.Add(new HouseVariant { roof = r, wall = w });
            }, log);
            Make<HouseVariantsSpec>("House02_Variants", force, v => { v.baseSpec = h2; v.variants.Add(new HouseVariant { roof = RoofColor.GreenGray, wall = WallFinish.Wood }); }, log);
            Make<HouseVariantsSpec>("House03_Variants", force, v => { v.baseSpec = h3; v.variants.Add(new HouseVariant { roof = RoofColor.RedBrown, wall = WallFinish.Brick }); }, log);
        }
    }
}
