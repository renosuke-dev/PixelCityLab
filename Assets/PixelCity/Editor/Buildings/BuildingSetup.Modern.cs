using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B：H4 モダンな家（House04_Spec。ModernHouseSpec）と、建物をまとめて作り直すメニュー（2026-12-07 建物と設備）。
    /// H4：1階の箱（白い塗り壁、間口2.5×奥行き1.75、平らな屋根と縁の立ち上がり）の上に、2階の箱（板張り、1.75×1.5、薄い屋根の板）を
    /// 右の奥へ寄せてのせる（下の箱の縁から4ドット内側。前は0.1875下げ、左は0.6875あけて、1階の屋根を見せる）。
    /// 1階の表：玄関（モダンなドア）と大きな窓2つ、玄関の上に薄い庇（4ドット、前へ24ドット）。2階の表：大きな窓と横長の窓。
    /// </summary>
    public static partial class BuildingSetup
    {
        static ModernOpening MO(ModernOpeningKind k, WallSide w, float c) => new ModernOpening(k, w, c);

        public static void FillHouse04(ModernHouseSpec s)
        {
            const ModernOpeningKind L = ModernOpeningKind.Large, St = ModernOpeningKind.Strip, Wn = ModernOpeningKind.Window, D = ModernOpeningKind.Door;
            s.boxes = new List<ModernBox>
            {
                new ModernBox
                {
                    bottomCenter = Vector3.zero, size = new Vector3(2.5f, 0.8125f, 1.75f), wood = false, slabRoof = false,
                    openings = new List<ModernOpening>
                    {
                        MO(D, WallSide.Front, 0.5f), MO(L, WallSide.Front, 1.375f), MO(L, WallSide.Front, 2.0f),
                        MO(Wn, WallSide.Left, 0.875f), MO(L, WallSide.Right, 0.875f),
                        MO(Wn, WallSide.Back, 0.5f), MO(St, WallSide.Back, 1.5f),
                    },
                },
                new ModernBox
                {
                    bottomCenter = new Vector3(0.3125f, 0.8125f, 0.0625f), size = new Vector3(1.75f, 0.75f, 1.5f), wood = true, slabRoof = true,
                    openings = new List<ModernOpening>
                    {
                        MO(L, WallSide.Front, 0.5f), MO(St, WallSide.Front, 1.25f),
                        MO(Wn, WallSide.Left, 0.75f), MO(St, WallSide.Right, 0.75f),
                        MO(Wn, WallSide.Back, 0.5f), MO(Wn, WallSide.Back, 1.25f),
                    },
                },
            };
            s.canopies = new List<ModernCanopy> { new ModernCanopy { box = 0, wall = WallSide.Front, center = 0.5f, size = new Vector3(0.5f, 0.1875f, 0.03125f), height = 0.5625f } };
        }

        static partial void EnsureModern(bool force, List<string> log) => Make<ModernHouseSpec>("House04_Spec", force, FillHouse04, log);

        [MenuItem("PixelCity/建物を再生成")]
        public static void BuildMenu() => Debug.Log("[PixelCity] " + BuildAll());

        /// <summary>住宅（H1〜H3、色違い）、モダンな家（H4）、カフェと店（S2〜S5）、工場（F1・F2）を作り直す。</summary>
        public static string BuildAll()
        {
            var log = new List<string>();
            HouseBuilder.RegenerateAll();
            log.Add("住宅：HouseSpec をすべて");
            log.Add(HouseVariantBuilder.BuildAll());
            foreach (var guid in AssetDatabase.FindAssets("t:ModernHouseSpec", new[] { "Assets/PixelCity" }))
                log.Add(AssetDatabase.GetAssetPath(ModernHouseBuilder.Build(AssetDatabase.LoadAssetAtPath<ModernHouseSpec>(AssetDatabase.GUIDToAssetPath(guid)))));
            CafeBuilder.RegenerateAll();
            log.Add("カフェと店：CafeSpec をすべて");
            BuildFactories(log);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static partial void BuildFactories(List<string> log);
    }
}
