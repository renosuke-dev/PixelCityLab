using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 商店 E1 に、窓の決まり W4 を当てた版（Sea2_Shop_S4W4）。E1 の設定値を写し、窓（2階・左・裏・右の窓と、店の窓）だけを変える。E1・部品・CafeBuilder は変えない。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 商店の窓 W4 を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4ShopW
    {
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;
        public const string Name = "Sea2_Shop_S4W4";

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/商店の窓 W4 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var log = new List<string>(); var c3 = CornerC3.Materials(); string F = Sample4Shop.Folder, e1 = Sample4ShopE.Names[0];
            foreach (var old in new[] { $"{F}/{Name}_Mesh.asset", $"{F}/{Name}_Lights_Mesh.asset", $"{F}/{Name}_Edges.asset", $"{CornerC3.MeshFolder}/{Name}_Parts_Mesh.asset" })
                if (AssetDatabase.LoadAssetAtPath<Object>(old) != null) AssetDatabase.DeleteAsset(old);
            var e = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{F}/{e1}_Spec.asset");
            string path = $"{F}/{Name}_Spec.asset"; var s = AssetDatabase.LoadAssetAtPath<CafeSpec>(path);
            if (s == null) { s = ScriptableObject.CreateInstance<CafeSpec>(); AssetDatabase.CreateAsset(s, path); }
            EditorUtility.CopySerialized(e, s); s.name = Name + "_Spec";

            s.recessDepth = BuildingRules.BrickShop.glassRecess * Dot; // 扉は doorRecessDepth（24）なので変わらない
            var pat = WindowKit.ShopWin; var tex = e.shopWindowMaterial.GetTexture("_BaseMap") as Texture2D;
            var glass = WindowKit.Glass(LookTestP4Builder.ReadPixels(tex), pat, BuildingRules.BrickShop.glassLum, out float before, out float after, out float gamma);
            s.windowMaterial = WindowKit.SmallGlass;
            s.shopWindowMaterial = Sample4ShopE.Save("ShopW4_ShopWindow", "window_shop_w4", e.shopWindowMaterial, glass, tex, log, $"ガラスの平均の明るさ {before:F0} → {after:F0}（γ{gamma:F2}）");
            var frameMat = Sample4ShopE.Save("ShopFrame_ShopWindow", "windowframe_shop", e.shopWindowMaterial, WindowKit.ShopFrame(pat), tex, log, "前へ出す枠（緑4色で引き直し）");
            EditorUtility.SetDirty(s);

            CafeBuilder.Build(s);
            CornerC3.CafeParts(s, Name, c3, false, false); Sample4Shop.ShopLights(Name, -0.03f, c3); // E1 と同じ小物と灯り
            string edges = Sample4Shop.PartialEdges(Name), prefab = $"{PixelAssetUtil.PrefabFolder}/{Name}.prefab";
            string attach = BuildingParts.Attach(null, s, prefab, Sample4ShopE.Places(s), out _, true);
            var b = new PixelMeshBuilder(2);
            foreach (var o in s.openings)
            {
                if (o.kind != CafeOpeningKind.Window && o.kind != CafeOpeningKind.ShopWindow) continue;
                bool shop = o.kind == CafeOpeningKind.ShopWindow; var (origin, right, normal) = Sample4CafeW.Frame(s, o, shop);
                WindowKit.AddFrame(b, shop ? 1 : 0, shop ? pat : WindowKit.Small, origin, right, normal, BuildingRules.BrickShop);
            }
            int frames = WindowKit.SaveFrames(b, new[] { WindowKit.SmallFrame, frameMat }, Name);
            AssetDatabase.SaveAssets();
            int T(string n) => Sample4Shop.Triangles(AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab"));
            log.Insert(0, $"{Name}：三角形 {T(Name)}（E1 {T(e1)}、うち枠 {frames}）、{edges}、{attach}");
            return string.Join("\n  ", log);
        }
    }
}
