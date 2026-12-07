using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊C：商業の設定値（2026-12-07 建物と設備）。どれも角のカフェと同じ作り（CafeSpec・CafeBuilder：平らな屋根と縁の立ち上がり、店の窓、日よけ、看板）を使い回す。
    /// 店どうしで同じ部品（窓、ドア、基礎、縁材、日よけ、看板）を使い、寸法と並びだけを変える。
    /// - S2 間口の狭い商店（Shop02a_Spec・Shop02b_Spec）：間口1.5×奥行き2.0の2階建て。1階が店（店の窓、入口、日よけ、看板）、2階が住まい。
    ///   a と b は、日よけと看板の色だけが違う（a：深い緑の日よけ・BAKERY、b：紺の日よけ・FLOWERS）。外壁はレンガ。
    /// - S3 3階建ての店舗ビル（Shop03_Spec）：間口2.25×奥行き2.0。1階が店（BOOKS）、2・3階は同じ窓の並び（4つずつ）。外壁は白い塗り壁。
    /// - S4 平屋の大きな店（Shop04_Spec）：間口4.0×奥行き3.0、階高1.0（128ドット）。大きなガラスの面2つとガラスの入口、
    ///   入口の上の屋根の縁に横長の看板（MARKET）、前に駐車場（コンクリート、白い線）。外壁は白い塗り壁。
    /// - S5 アパート（Apartment05_Spec）：間口3.0×奥行き1.75の3階建て。同じ窓の並び、入口は1つ（表の中央）、2・3階に各2つのベランダ。
    ///   外壁は薄いベージュの塗り壁（白い塗り壁の絵に色を掛ける）、ベランダの手すりの壁は白い塗り壁。
    /// 2階より上の窓の高さ（床から窓の下端まで）は、看板を入れる店は36ドット（看板の上に2階の窓台が来るように）、アパートは32ドット（ベランダの手すりの上）。
    /// </summary>
    public static partial class BuildingSetup
    {
        static CafeOpening CO(CafeOpeningKind k, WallSide w, int floor, float c) => new CafeOpening(k, w, floor, c);
        const CafeOpeningKind ShopW = CafeOpeningKind.ShopWindow, DoorK = CafeOpeningKind.Door, WinK = CafeOpeningKind.Window;

        static void ShopBase(CafeSpec s)
        {
            s.awnings = new List<CafeAwning>(); s.signs = new List<CafeSign>(); s.roofBoxes = new List<CafeRoofBox>();
            s.forecourts = new List<CafeForecourt>(); s.balconies = new List<CafeBalcony>();
            var cafe = UnityEditor.AssetDatabase.LoadAssetAtPath<CafeSpec>($"{Models}/Cafe01_Spec.asset");
            s.trimMaterial = cafe.trimMaterial; s.windowMaterial = cafe.windowMaterial; s.doorMaterial = cafe.doorMaterial;
            s.stoneMaterial = cafe.stoneMaterial; s.roofMaterial = cafe.roofMaterial; s.shopWindowMaterial = cafe.shopWindowMaterial;
            s.awningMaterial = cafe.awningMaterial; s.signMaterial = cafe.signMaterial;
        }

        static void FillShop02(CafeSpec s, string awningTex, string awningMat, string signTex, string signMat, bool flowers = false)
        {
            ShopBase(s);
            s.width = 1.5f; s.depth = 2.0f; s.floors = 2;
            s.windowSillHeight = 0.28125f;
            s.openings = new List<CafeOpening>
            {
                CO(DoorK, WallSide.Front, 0, 0.3125f), CO(ShopW, WallSide.Front, 0, 0.9375f),
                CO(WinK, WallSide.Front, 1, 0.4375f), CO(WinK, WallSide.Front, 1, 1.0625f),
                CO(WinK, WallSide.Left, 0, 1.5f), CO(WinK, WallSide.Left, 1, 0.625f), CO(WinK, WallSide.Left, 1, 1.375f),
                CO(WinK, WallSide.Right, 0, 0.5f), CO(WinK, WallSide.Right, 1, 0.625f), CO(WinK, WallSide.Right, 1, 1.375f),
                CO(DoorK, WallSide.Back, 0, 0.375f), CO(WinK, WallSide.Back, 0, 1.0f), CO(WinK, WallSide.Back, 1, 0.5f), CO(WinK, WallSide.Back, 1, 1.0f),
            };
            s.awnings = new List<CafeAwning> { new CafeAwning { wall = WallSide.Front, start = 0.0625f, end = 1.4375f } };
            s.signs = new List<CafeSign> { new CafeSign { wall = WallSide.Front, center = 0.75f, size = new Vector2(1.25f, 0.21875f), bottom = 0.78125f } };
            s.roofBoxes = new List<CafeRoofBox> { new CafeRoofBox { center = new Vector2(0.25f, 0.5f), size = new Vector3(0.25f, 0.125f, 0.25f), brick = false } };
            s.wallMaterial = HouseVariantBuilder.Wall(WallFinish.Brick);
            s.awningMaterial = PixelAssetUtil.EnsureLitMaterial(awningMat, awningTex);
            s.signMaterial = PixelAssetUtil.EnsureLitMaterial(signMat, signTex);
            if (flowers)
            {
                // 2026-12-07 の直し：花屋（FLOWERS）の店先に、花の台（店の窓の前）と花の入ったバケツ（入口の左）を置く
                s.attachments = new List<CafeAttachment>
                {
                    new CafeAttachment { prefab = "FlowerStand01", position = new Vector3(0.1875f, 0f, -1.03125f - 0.15625f), yaw = 0f },
                    new CafeAttachment { prefab = "FlowerBuckets01", position = new Vector3(-0.66f, 0f, -1.03125f - 0.25f), yaw = 90f },
                };
            }
        }

        public static void FillShop03(CafeSpec s)
        {
            ShopBase(s);
            s.width = 2.25f; s.depth = 2.0f; s.floors = 3;
            s.windowSillHeight = 0.28125f;
            var o = new List<CafeOpening> { CO(DoorK, WallSide.Front, 0, 0.3125f), CO(ShopW, WallSide.Front, 0, 1.0f), CO(ShopW, WallSide.Front, 0, 1.8125f) };
            o.Add(CO(WinK, WallSide.Left, 0, 1.5f)); o.Add(CO(WinK, WallSide.Right, 0, 1.5f));
            o.Add(CO(WinK, WallSide.Back, 0, 0.5f)); o.Add(CO(WinK, WallSide.Back, 0, 1.5f)); // 2026-12-07 の直し：裏のドアは窓に（ドアの絵を表の自動ドアにしたため）
            for (int f = 1; f <= 2; f++)
            {
                foreach (float c in new[] { 0.375f, 0.875f, 1.375f, 1.875f }) o.Add(CO(WinK, WallSide.Front, f, c));
                foreach (float c in new[] { 0.5f, 1.0f, 1.5f }) { o.Add(CO(WinK, WallSide.Left, f, c)); o.Add(CO(WinK, WallSide.Right, f, c)); }
                foreach (float c in new[] { 0.5f, 1.125f, 1.75f }) o.Add(CO(WinK, WallSide.Back, f, c));
            }
            s.openings = o;
            s.signs = new List<CafeSign> { new CafeSign { wall = WallSide.Front, center = 1.40625f, size = new Vector2(1.5f, 0.21875f), bottom = 0.78125f } };
            s.roofBoxes = new List<CafeRoofBox>
            {
                new CafeRoofBox { center = new Vector2(0.5f, 0.375f), size = new Vector3(0.5f, 0.375f, 0.5f), brick = true },
                new CafeRoofBox { center = new Vector2(-0.625f, 0.5f), size = new Vector3(0.25f, 0.125f, 0.25f), brick = false },
            };
            // 2026-12-07 の直し：外壁を灰色のコンクリートに（S4・S5 と見分けるため。看板の赤とぶつからない）。入口はガラスの両引き戸の自動ドア（48×64ドット）
            s.wallMaterial = PixelAssetUtil.EnsureLitMaterial("M_ConcreteWallCool", "concrete_01.png", new Color(0.84f, 0.88f, 0.94f)); // 少し青みのある灰色（夕方の光でも、生成りに見えないように）
            s.signMaterial = PixelAssetUtil.EnsureLitMaterial("M_SignBooks", "sign_books_01.png");
            s.doorSize = new Vector2(0.375f, 0.5f);
            s.doorMaterial = PixelAssetUtil.EnsureLitMaterial("M_DoorAuto", "door_auto_01.png");
        }

        public static void FillShop04(CafeSpec s)
        {
            ShopBase(s);
            s.width = 4.0f; s.depth = 3.0f; s.floors = 1; s.floorHeight = 1.0f;
            s.shopWindowSize = new Vector2(1.25f, 0.75f); s.shopWindowSillHeight = 0.125f;
            s.doorSize = new Vector2(0.5f, 0.625f);
            s.openings = new List<CafeOpening>
            {
                CO(ShopW, WallSide.Front, 0, 0.875f), CO(DoorK, WallSide.Front, 0, 2.0f), CO(ShopW, WallSide.Front, 0, 3.125f),
                CO(DoorK, WallSide.Right, 0, 2.375f), CO(DoorK, WallSide.Back, 0, 1.0f),
            };
            s.signs = new List<CafeSign> { new CafeSign { wall = WallSide.Front, center = 2.0f, size = new Vector2(2.0f, 0.375f), onParapet = true } };
            s.roofBoxes = new List<CafeRoofBox>
            {
                new CafeRoofBox { center = new Vector2(-1.0f, 0.75f), size = new Vector3(0.375f, 0.1875f, 0.25f), brick = false },
                new CafeRoofBox { center = new Vector2(-0.375f, 0.75f), size = new Vector3(0.375f, 0.1875f, 0.25f), brick = false },
                new CafeRoofBox { center = new Vector2(1.125f, 0.5f), size = new Vector3(0.5f, 0.25f, 0.5f), brick = true },
            };
            // 駐車場：表の前 1.75（7m）、白い線は壁から 0.5 あけて長さ 1.125（4.5m）。入口の前（s 1.5〜2.5）は線を引かない
            s.forecourts = new List<CafeForecourt>
            {
                new CafeForecourt { wall = WallSide.Front, depth = 1.75f, extendStart = 0f, extendEnd = 0f, height = 4 * Dot,
                    lines = new List<float> { 0.25f, 0.875f, 1.5f, 2.5f, 3.125f, 3.75f }, lineSize = new Vector2(1.125f, 4 * Dot), lineStart = 0.5f },
            };
            // 2026-12-07 の直し：外壁を薄い青みのある灰色の塗り壁にし、下の48ドットをレンガの腰壁にする（S3・S5 と見分け、白い面を広くしないため）
            s.wallMaterial = PixelAssetUtil.EnsureLitMaterial("M_WallRenderBlueGray", "wall_render_01.png", new Color(0.82f, 0.88f, 0.94f));
            s.lowerWallMaterial = HouseVariantBuilder.Wall(WallFinish.Brick); s.lowerWallHeight = 0.375f;
            s.shopWindowMaterial = PixelAssetUtil.EnsureLitMaterial("M_ShopWindow02", "window_shop_02.png");
            s.doorMaterial = PixelAssetUtil.EnsureLitMaterial("M_DoorGlass", "door_glass_01.png");
            s.signMaterial = PixelAssetUtil.EnsureLitMaterial("M_SignMarket", "sign_market_01.png");
            s.forecourtMaterial = PixelAssetUtil.EnsureLitMaterial("M_Concrete", "concrete_01.png");
            s.lineMaterial = PixelAssetUtil.EnsureLitMaterial("M_RoadPaint", "road_paint_01.png");
        }

        public static void FillApartment05(CafeSpec s)
        {
            ShopBase(s);
            s.width = 3.0f; s.depth = 1.75f; s.floors = 3;
            s.windowSillHeight = 0.25f;
            var o = new List<CafeOpening> { CO(DoorK, WallSide.Front, 0, 1.5f) };
            foreach (float c in new[] { 0.5f, 1.0f, 2.0f, 2.5f }) o.Add(CO(WinK, WallSide.Front, 0, c));
            for (int f = 0; f < 3; f++)
            {
                // 2026-12-07 の直し：ベランダごとに、出入りの掃き出し窓（s 0.5 と 2.5）を1つ
                if (f > 0) { foreach (float c in new[] { 1.0f, 1.5f, 2.0f }) o.Add(CO(WinK, WallSide.Front, f, c)); o.Add(CO(CafeOpeningKind.BalconyDoor, WallSide.Front, f, 0.5f)); o.Add(CO(CafeOpeningKind.BalconyDoor, WallSide.Front, f, 2.5f)); }
                o.Add(CO(WinK, WallSide.Left, f, 0.875f)); o.Add(CO(WinK, WallSide.Right, f, 0.875f));
                foreach (float c in new[] { 0.5f, 1.25f, 1.75f, 2.5f }) o.Add(CO(WinK, WallSide.Back, f, c));
            }
            s.openings = o;
            s.balconies = new List<CafeBalcony>();
            for (int f = 1; f <= 2; f++)
            {
                s.balconies.Add(new CafeBalcony { wall = WallSide.Front, floor = f, start = 0.25f, end = 1.25f });
                s.balconies.Add(new CafeBalcony { wall = WallSide.Front, floor = f, start = 1.75f, end = 2.75f });
            }
            s.balconyDepth = 0.25f; s.balconyWall = new Vector2(0.21875f, 0.03125f);
            s.roofBoxes = new List<CafeRoofBox>
            {
                new CafeRoofBox { center = new Vector2(0.75f, 0.375f), size = new Vector3(0.375f, 0.3125f, 0.375f), brick = false }, // 2026-12-07 の点検：レンガの箱は煙突に見えるので、縁材の設備の箱に
                new CafeRoofBox { center = new Vector2(-0.75f, 0.375f), size = new Vector3(0.25f, 0.125f, 0.25f), brick = false },
            };
            s.wallMaterial = HouseVariantBuilder.Wall(WallFinish.Brick); // 2026-12-07 の直し：薄いベージュの塗り壁からレンガへ（S3・S4 と見分けるため）
            s.balconyMaterial = HouseVariantBuilder.Wall(WallFinish.Render);
        }

        static partial void EnsureShops(bool force, List<string> log)
        {
            Make<CafeSpec>("Shop02a_Spec", force, s => FillShop02(s, "awning_stripe_02.png", "M_Awning02", "sign_bakery_01.png", "M_SignBakery"), log);
            Make<CafeSpec>("Shop02b_Spec", force, s => FillShop02(s, "awning_stripe_03.png", "M_Awning03", "sign_flowers_01.png", "M_SignFlowers", true), log);
            Make<CafeSpec>("Shop03_Spec", force, FillShop03, log);
            Make<CafeSpec>("Shop04_Spec", force, FillShop04, log);
            Make<CafeSpec>("Apartment05_Spec", force, FillApartment05, log);
        }
    }
}
