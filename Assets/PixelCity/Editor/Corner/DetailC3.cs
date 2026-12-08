using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊D（2026-12-09 描き込みと車と街の直し）：塊A（CornerC3）の水準を、残りの建物・設備・地面へ広げる。今ある物は変えず、名前の後ろに _C3 を付けて作る。
    /// - 建物：今の設定値（Art/Models/*_Spec.asset）を複製し（Art/Models/Detail3/）、マテリアルを今回の絵（Art/Textures/Corner3/）に替え、
    ///   窓とドアのへこみ 4ドット・窓台 4ドット厚 6ドット出・瓦の段 1ドット（塊A と同じ）にして、同じ作り方（HouseBuilder・CafeBuilder・ModernHouseBuilder・FactoryBuilder）で作り直す。
    ///   そのあと、縁の線（塊A と同じ）と、住宅には雨どいと面の上の小物（塊A と同じ置き方）、店とアパートには雨だれ・換気口・花台を足す。
    /// - 住宅の色違い：屋根3（灰青＝スレートの元の色、赤茶・緑灰＝計算で色を変えた）× 外壁3（レンガ、白い塗り壁、板張り）。
    /// - 店の窓は、店ごとに中の品物が違う絵（パン屋・花屋・本屋・大きな店）。日よけは、赤い縞を計算で緑・紺に変えた色違い。
    /// - 設備：バス停、木の柵（3つの長さ）、道路標識（丸・三角）、鉢植え、花の台、花のバケツ（塊A で作った物のほかすべて）。
    /// 看板の文字の絵、窓の夜の明かり、煙突の煙道は、今のまま。
    /// メニュー「PixelCity > 街角の作り込み3 > 残りの建物と設備を作る（塊D）」。
    /// </summary>
    public static class DetailC3
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Folder = PixelAssetUtil.ModelFolder + "/Detail3";
        static string T(string f) => $"{CornerC3.TexSub}/{f}";

        [MenuItem("PixelCity/街角の作り込み3/残りの建物と設備を作る（塊D）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public sealed class DMats
        {
            public CornerC3.Mats a;
            public Material render, renderBlueGray, renderDark, wood, roofFlat, concrete, concreteCool, slateRed, slateGreen, awningGreen, awningNavy;
            public Material winModern1, winModern2, winModern3, doorModern, winBakery, winFlower, winBooks, winMarket, doorShop2, doorAuto, doorGlass, doorBalcony;
            public Material shutter, sliding, winFactory, glazing, soil;
            public readonly Dictionary<string, Material> corrugated = new Dictionary<string, Material>();
            public Material Corrugated(Material src)
            {
                var c = src.GetColor("_BaseColor"); string key = src.name;
                if (!corrugated.TryGetValue(key, out var m)) corrugated[key] = m = CornerBuilder.Lit("M_C3_" + src.name.Substring(2), T("corrugated_c3.png"), c, src.GetFloat("_Smoothness"));
                return m;
            }
        }

        public static DMats Materials()
        {
            var a = CornerC3.Materials();
            Material L(string n, string tex, Color c, float sm = 0.05f, string nrm = null, float bump = 0.6f) => CornerBuilder.Lit(n, T(tex), c, sm, nrm != null ? T(nrm) : null, bump);
            return new DMats
            {
                a = a,
                render = L("M_C3_WallRender", "wall_render_c3.png", Color.white),
                renderBlueGray = L("M_C3_WallRenderBlueGray", "wall_render_c3.png", new Color(0.82f, 0.88f, 0.94f)),
                renderDark = L("M_C3_WallRenderDark", "wall_render_dark_c3.png", Color.white),
                wood = L("M_C3_WallWood", "wall_wood_c3.png", Color.white, 0.08f),
                roofFlat = L("M_C3_RoofFlat", "roof_flat_c3.png", Color.white),
                concrete = L("M_C3_Concrete", "concrete_c3.png", Color.white),
                concreteCool = L("M_C3_ConcreteWallCool", "concrete_c3.png", new Color(0.84f, 0.88f, 0.94f)),
                slateRed = L("M_C3_SlateRedBrown", "roof_slate_c3_redbrown.png", Color.white, 0.15f, "roof_slate_c3_redbrown_n.png"),
                slateGreen = L("M_C3_SlateGreenGray", "roof_slate_c3_greengray.png", Color.white, 0.15f, "roof_slate_c3_greengray_n.png"),
                awningGreen = L("M_C3_AwningGreen", "awning_c3_green.png", Color.white),
                awningNavy = L("M_C3_AwningNavy", "awning_c3_navy.png", Color.white),
                winModern1 = L("M_C3_WindowModernLarge", "window_modern_01_c3.png", Color.white, 0.5f),
                winModern2 = L("M_C3_WindowModernStrip", "window_modern_02_c3.png", Color.white, 0.5f),
                winModern3 = L("M_C3_WindowModern", "window_modern_03_c3.png", Color.white, 0.5f),
                doorModern = L("M_C3_DoorModern", "door_modern_01_c3.png", Color.white, 0.2f),
                winBakery = L("M_C3_ShopWindowBakery", "window_shop_bakery_c3.png", Color.white, 0.5f),
                winFlower = L("M_C3_ShopWindowFlower", "window_shop_flower_c3.png", Color.white, 0.5f),
                winBooks = L("M_C3_ShopWindowBooks", "window_shop_books_c3.png", Color.white, 0.5f),
                winMarket = L("M_C3_ShopWindowMarket", "window_shop_market_c3.png", Color.white, 0.5f),
                doorShop2 = L("M_C3_DoorShop2", "door_shop2_c3.png", Color.white, 0.4f),
                doorAuto = L("M_C3_DoorAuto", "door_auto_c3.png", Color.white, 0.5f),
                doorGlass = L("M_C3_DoorGlass", "door_glass_c3.png", Color.white, 0.5f),
                doorBalcony = L("M_C3_DoorBalcony", "door_balcony_c3.png", Color.white, 0.4f),
                shutter = L("M_C3_DoorShutter", "door_shutter_c3.png", Color.white, 0.25f),
                sliding = L("M_C3_DoorSliding", "door_sliding_c3.png", Color.white, 0.25f),
                winFactory = L("M_C3_WindowFactory", "window_factory_c3.png", Color.white, 0.4f),
                glazing = L("M_C3_GlazingFactory", "glazing_factory_c3.png", Color.white, 0.4f),
                soil = L("M_C3_Soil", "soil_c3.png", Color.white),
            };
        }

        /// <summary>今のマテリアル → 今回のマテリアル。building：建物の名前（店の窓とドアを、店ごとに選ぶため）。替えない物は src のまま。</summary>
        public static Material Map(DMats d, Material src, string building)
        {
            if (src == null) return null;
            var a = d.a;
            switch (src.name)
            {
                case "M_WallBrick": return a.brick;
                case "M_WallRender": return d.render;
                case "M_WallRenderBlueGray": return d.renderBlueGray;
                case "M_WallRenderGrayDark": case "M_WallRenderGrayDarker": case "M_WallRenderGrayLight": case "M_WallRenderGrayMid": return d.renderDark;
                case "M_WallWood": return d.wood;
                case "M_RoofTile": return a.slate;
                case "M_RoofTileRedBrown": return d.slateRed;
                case "M_RoofTileGreenGray": return d.slateGreen;
                case "M_Trim": return a.trim;
                case "M_Window": return a.window;
                case "M_Door": return building.StartsWith("Shop") ? d.doorShop2 : a.door;
                case "M_StoneBlock": return a.stone;
                case "M_RoofFlat": return d.roofFlat;
                case "M_Concrete": return d.concrete;
                case "M_ConcreteWallCool": return d.concreteCool;
                case "M_WindowModernLarge": return d.winModern1;
                case "M_WindowModernStrip": return d.winModern2;
                case "M_WindowModern": return d.winModern3;
                case "M_DoorModern": return d.doorModern;
                case "M_ShopWindow": return building.StartsWith("Shop02a") ? d.winBakery : building.StartsWith("Shop02b") ? d.winFlower : d.winBooks;
                case "M_ShopWindow02": return d.winMarket;
                case "M_Awning02": return d.awningGreen;
                case "M_Awning03": return d.awningNavy;
                case "M_DoorAuto": return d.doorAuto;
                case "M_DoorGlass": return d.doorGlass;
                case "M_DoorBalcony": return d.doorBalcony;
                case "M_GlazingFactory": return d.glazing;
                case "M_WindowFactory": return d.winFactory;
                case "M_DoorShutter": return d.shutter;
                case "M_DoorSliding02": case "M_DoorSliding": return d.sliding;
                case "M_Paving": return a.paving;
            }
            if (src.name.StartsWith("M_Corrugated")) return d.Corrugated(src);
            return CornerC3.Remap(a, src);
        }

        // ---- 設定値の複製 ----
        static void EnsureFolder() { if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Detail3"); }

        /// <summary>設定値を複製し、マテリアル（Material の欄と、マテリアルを持つ入れ子の欄）を替え、へこみ・窓台・瓦の段を塊A と同じにする。</summary>
        static T Copy<T>(T src, string dst, Func<Material, Material> map) where T : ScriptableObject
        {
            EnsureFolder();
            string path = $"{Folder}/{dst}_Spec.asset";
            var s = AssetDatabase.LoadAssetAtPath<T>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(src, s); s.name = dst + "_Spec";
            foreach (var f in typeof(T).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(Material)) f.SetValue(s, map((Material)f.GetValue(s)));
                else if (f.FieldType == typeof(float))
                {
                    if (f.Name == "recessDepth") f.SetValue(s, 4 * Dot);
                    else if (f.Name == "sillThickness") f.SetValue(s, 4 * Dot);
                    else if (f.Name == "sillProjection") f.SetValue(s, 6 * Dot);
                    else if (f.Name == "tileLift") f.SetValue(s, 1 * Dot);
                }
            }
            EditorUtility.SetDirty(s);
            return s;
        }

        static T Load<T>(string name) where T : ScriptableObject => AssetDatabase.LoadAssetAtPath<T>($"{PixelAssetUtil.ModelFolder}/{name}_Spec.asset");

        // ---- 住宅 ----
        public enum Roof { BlueGray, RedBrown, GreenGray }
        public enum Wall { Brick, Render, Wood }
        static Material RoofMat(DMats d, Roof r) => r == Roof.RedBrown ? d.slateRed : r == Roof.GreenGray ? d.slateGreen : d.a.slate;
        static Material WallMat(DMats d, Wall w) => w == Wall.Render ? d.render : w == Wall.Wood ? d.wood : d.a.brick;

        static string House(DMats d, string srcSpec, string name, Roof? roof, Wall? wall)
        {
            var s = Copy(Load<HouseSpec>(srcSpec), name, m => Map(d, m, name));
            if (roof.HasValue) s.roofMaterial = RoofMat(d, roof.Value);
            if (wall.HasValue) { s.wallMaterial = WallMat(d, wall.Value); s.chimneyMaterial = wall.Value == Wall.Brick ? null : d.a.brick; }
            EditorUtility.SetDirty(s);
            var go = HouseBuilder.Build(s, name, Folder);
            CornerC3.Gutters(s, name, d.a);
            int n = CornerC3.HouseParts(s, name, d.a);
            return $"{name}：小物 {n}";
        }

        /// <summary>作る住宅（今の名前 → 今回の名前。屋根と外壁）。H1 は 3×3（灰青×レンガ は塊A の House01_C3）。</summary>
        public static readonly (string src, string spec, string name, Roof? roof, Wall? wall)[] Houses =
        {
            ("House01_RedBrown_Brick", "House01", "House01_C3_RedBrown_Brick", Roof.RedBrown, Wall.Brick),
            ("House01_GreenGray_Brick", "House01", "House01_C3_GreenGray_Brick", Roof.GreenGray, Wall.Brick),
            ("House01_BlueGray_Render", "House01", "House01_C3_BlueGray_Render", Roof.BlueGray, Wall.Render),
            ("House01_RedBrown_Render", "House01", "House01_C3_RedBrown_Render", Roof.RedBrown, Wall.Render),
            ("House01_GreenGray_Render", "House01", "House01_C3_GreenGray_Render", Roof.GreenGray, Wall.Render),
            ("House01_BlueGray_Wood", "House01", "House01_C3_BlueGray_Wood", Roof.BlueGray, Wall.Wood),
            ("House01_RedBrown_Wood", "House01", "House01_C3_RedBrown_Wood", Roof.RedBrown, Wall.Wood),
            ("House01_GreenGray_Wood", "House01", "House01_C3_GreenGray_Wood", Roof.GreenGray, Wall.Wood),
            ("House02", "House02", "House02_C3", null, null),
            ("House02_GreenGray_Wood", "House02", "House02_C3_GreenGray_Wood", Roof.GreenGray, Wall.Wood),
            ("House03", "House03", "House03_C3", null, null),
            ("House03_RedBrown_Brick", "House03", "House03_C3_RedBrown_Brick", Roof.RedBrown, Wall.Brick),
        };

        // ---- 店とアパート（CafeSpec）、モダンな家、工場、倉庫 ----
        static string Shop(DMats d, string srcSpec, string name)
        {
            var s = Copy(Load<CafeSpec>(srcSpec), name, m => Map(d, m, name));
            foreach (var at in s.attachments) { string c3 = at.prefab + "_C3"; if (AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{c3}.prefab") != null) at.prefab = c3; }
            EditorUtility.SetDirty(s);
            CafeBuilder.Build(s);
            int n = CornerC3.CafeParts(s, name, d.a, false);
            return $"{name}：小物 {n}";
        }

        static string Modern(DMats d, string srcSpec, string name)
        {
            var s = Copy(Load<ModernHouseSpec>(srcSpec), name, m => Map(d, m, name));
            ModernHouseBuilder.Build(s);
            return name;
        }

        static string Factory(DMats d, string srcSpec, string name)
        {
            var s = Copy(Load<FactorySpec>(srcSpec), name, m => Map(d, m, name));
            FactoryBuilder.BuildFactory(s);
            return name;
        }

        static string Warehouse(DMats d, string srcSpec, string name)
        {
            var s = Copy(Load<WarehouseSpec>(srcSpec), name, m => Map(d, m, name));
            FactoryBuilder.BuildWarehouse(s);
            return name;
        }

        public static readonly (string src, string name)[] Others =
        {
            ("Shop02a", "Shop02a_C3"), ("Shop02b", "Shop02b_C3"), ("Shop03", "Shop03_C3"), ("Shop04", "Shop04_C3"), ("Apartment05", "Apartment05_C3"),
            ("House04", "House04_C3"), ("Factory01", "Factory01_C3"), ("Warehouse02", "Warehouse02_C3"),
        };

        public static readonly (string src, string dst)[] Props =
        {
            ("BusStop01", "BusStop01_C3"), ("Fence01_075", "Fence01_075_C3"), ("Fence01_100", "Fence01_100_C3"), ("Fence01_200", "Fence01_200_C3"),
            ("RoadSignCircle01", "RoadSignCircle01_C3"), ("RoadSignTriangle01", "RoadSignTriangle01_C3"), ("Pot01", "Pot01_C3"), ("FlowerStand01", "FlowerStand01_C3"), ("FlowerBuckets01", "FlowerBuckets01_C3"),
        };

        /// <summary>今の名前 → 今回の名前（街の候補で入れ替えるため）。塊A の物を含む。</summary>
        public static Dictionary<string, string> PrefabMap()
        {
            var m = new Dictionary<string, string> { { "House01", "House01_C3" }, { "Cafe01", "Cafe01_C3" } };
            foreach (var h in Houses) m[h.src] = h.name;
            foreach (var o in Others) m[o.src] = o.name;
            foreach (var p in Props) m[p.src] = p.dst;
            foreach (var p in CornerC3.PropSources) m[p.src.Replace("_C2", "").Replace("_Detail", "")] = p.dst;
            return m;
        }

        public static string BuildAll()
        {
            var d = Materials();
            var log = new List<string>();
            foreach (var (src, dst) in Props) log.Add(CornerC3.Prop(d.a, src, dst)); // 設備を先に（店の付属の物を、今回の物に差し替えるため）
            foreach (var h in Houses) log.Add(House(d, h.spec, h.name, h.roof, h.wall));
            log.Add(Shop(d, "Shop02a", "Shop02a_C3")); log.Add(Shop(d, "Shop02b", "Shop02b_C3")); log.Add(Shop(d, "Shop03", "Shop03_C3")); log.Add(Shop(d, "Shop04", "Shop04_C3")); log.Add(Shop(d, "Apartment05", "Apartment05_C3"));
            log.Add(Modern(d, "House04", "House04_C3"));
            log.Add(Factory(d, "Factory01", "Factory01_C3"));
            log.Add(Warehouse(d, "Warehouse02", "Warehouse02_C3"));
            AssetDatabase.SaveAssets();
            foreach (var n in Houses.Select(h => h.name).Concat(Others.Select(o => o.name)).Concat(Props.Select(p => p.dst))) log.Add(CornerC3.Edges(n));
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
    }
}
