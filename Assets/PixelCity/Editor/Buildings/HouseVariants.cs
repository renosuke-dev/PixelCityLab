using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>屋根の瓦の色（2026-12-07 建物と設備）。今の瓦の絵から計算で作った色違い。</summary>
    public enum RoofColor
    {
        /// <summary>今の青みのある灰色（roof_tile_02_hi）</summary>
        BlueGray,
        /// <summary>赤茶色（roof_tile_02_hi_redbrown）</summary>
        RedBrown,
        /// <summary>緑がかった灰色（roof_tile_02_hi_greengray）</summary>
        GreenGray,
    }

    /// <summary>外壁（2026-12-07 建物と設備）。</summary>
    public enum WallFinish
    {
        /// <summary>赤レンガ（今の採用品 wall_brick_02_hi）</summary>
        Brick,
        /// <summary>白い塗り壁（wall_render_01）</summary>
        Render,
        /// <summary>板張り（wall_wood_01）</summary>
        Wood,
    }

    /// <summary>色違いの素材と、色違いの Prefab を作る処理。</summary>
    public static class HouseVariantBuilder
    {
        const string MeshFolder = PixelAssetUtil.ModelFolder + "/Houses";

        public static string Name(RoofColor r) => r switch { RoofColor.RedBrown => "赤茶", RoofColor.GreenGray => "緑灰", _ => "灰青" };
        public static string Name(WallFinish w) => w switch { WallFinish.Render => "白い塗り壁", WallFinish.Wood => "板張り", _ => "レンガ" };

        /// <summary>瓦の色のマテリアル。青みのある灰色は今の M_RoofTile、ほかは M_RoofTile を複製して絵だけ替える（ノーマルマップと設定は同じ）。</summary>
        public static Material Roof(RoofColor r) => r switch
        {
            RoofColor.RedBrown => NatureTreeSetup.CopyMaterial("M_RoofTile", "M_RoofTileRedBrown", "roof_tile_02_hi_redbrown.png"),
            RoofColor.GreenGray => NatureTreeSetup.CopyMaterial("M_RoofTile", "M_RoofTileGreenGray", "roof_tile_02_hi_greengray.png"),
            _ => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_RoofTile.mat"),
        };

        /// <summary>外壁のマテリアル。レンガは今の M_WallBrick（ノーマルマップあり）。塗り壁と板張りはノーマルマップなし。</summary>
        public static Material Wall(WallFinish w) => w switch
        {
            WallFinish.Render => PixelAssetUtil.EnsureLitMaterial("M_WallRender", "wall_render_01.png"),
            WallFinish.Wood => PixelAssetUtil.EnsureLitMaterial("M_WallWood", "wall_wood_01.png"),
            _ => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/M_WallBrick.mat"),
        };

        /// <summary>設定値に、屋根と外壁の素材を入れる（外壁がレンガでなければ、煙突はレンガ）。</summary>
        public static void Apply(HouseSpec s, RoofColor roof, WallFinish wall)
        {
            s.roofMaterial = Roof(roof);
            s.wallMaterial = Wall(wall);
            s.chimneyMaterial = wall == WallFinish.Brick ? null : Wall(WallFinish.Brick);
        }

        public static string PrefabName(HouseSpec baseSpec, HouseVariant v)
        {
            string b = baseSpec.name.EndsWith("_Spec") ? baseSpec.name.Substring(0, baseSpec.name.Length - 5) : baseSpec.name;
            return $"{b}_{v.roof}_{v.wall}";
        }

        [MenuItem("PixelCity/住宅の色違いを再生成")]
        public static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll()
        {
            var log = new List<string>();
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(PixelAssetUtil.ModelFolder, "Houses");
            foreach (var guid in AssetDatabase.FindAssets("t:HouseVariantsSpec", new[] { "Assets/PixelCity" }))
            {
                var vs = AssetDatabase.LoadAssetAtPath<HouseVariantsSpec>(AssetDatabase.GUIDToAssetPath(guid));
                if (vs.baseSpec == null) continue;
                foreach (var v in vs.variants)
                {
                    var tmp = UnityEngine.Object.Instantiate(vs.baseSpec);
                    try
                    {
                        Apply(tmp, v.roof, v.wall);
                        string name = PrefabName(vs.baseSpec, v);
                        var prefab = HouseBuilder.Build(tmp, name, MeshFolder);
                        log.Add($"{AssetDatabase.GetAssetPath(prefab)}（{Name(v.roof)}×{Name(v.wall)}）");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(tmp); }
                }
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
    }
}
