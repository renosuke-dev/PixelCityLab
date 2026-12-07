using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B：H4 モダンな家（House04_Spec。ModernHouseSpec）と、建物をまとめて作り直すメニュー（2026-12-07 建物と設備）。
    /// H4 の形は FillHouse04 の説明（2026-12-07 の直しで作り直した）。
    /// （直す前：1階の箱の上に、2階の箱を縁から4ドット内側へ寄せてのせていた）
    /// 玄関の上に薄い庇（4ドット、前へ24ドット）。
    /// </summary>
    public static partial class BuildingSetup
    {
        static ModernOpening MO(ModernOpeningKind k, WallSide w, float c) => new ModernOpening(k, w, c);

        /// <summary>
        /// H4（2026-12-07 の直しで作り直した。本人の感想「構造がおかしい。2階のバルコニーへの出入り口がない。白い面積が多い。乗っているだけに見える」）。
        /// - 1階の箱 2.75×1.75（白い塗り壁）。2階の箱 1.5×1.25（板張り）を、1階の右の壁と裏の壁に面をそろえてのせる（その2辺は壁が下から上までつながる）。
        /// - 1階の壁の上端に濃い色の帯（8ドット）を回し、上下の箱をつなぐ。
        /// - 1階の屋根の、2階がない部分（表の帯0.5と、左の帯1.25）をバルコニーにし、立ち上がりの上に金属の手すり（屋根から36ドット）。
        ///   2階の表の壁に、バルコニーへ出る掃き出し窓（2m角、床から）。
        /// - 白い面を減らす：1階の表は玄関まわり（表の左0.875と、左の壁の前0.5）を板張りにし、大きな窓を表に2つ・左右に1つずつ。
        /// </summary>
        public static void FillHouse04(ModernHouseSpec s)
        {
            const ModernOpeningKind L = ModernOpeningKind.Large, St = ModernOpeningKind.Strip, Wn = ModernOpeningKind.Window, D = ModernOpeningKind.Door, Sl = ModernOpeningKind.Sliding;
            s.boxes = new List<ModernBox>
            {
                new ModernBox
                {
                    bottomCenter = Vector3.zero, size = new Vector3(2.75f, 0.8125f, 1.75f), wood = false, slabRoof = false, band = true, railing = true,
                    openings = new List<ModernOpening>
                    {
                        MO(D, WallSide.Front, 0.5f), MO(L, WallSide.Front, 1.375f), MO(L, WallSide.Front, 2.125f),
                        MO(L, WallSide.Left, 0.75f), MO(L, WallSide.Right, 0.875f),
                        MO(Wn, WallSide.Back, 0.5f), MO(St, WallSide.Back, 1.5f), MO(Wn, WallSide.Back, 2.375f),
                    },
                    woodZones = new List<ModernZone>
                    {
                        new ModernZone { wall = WallSide.Front, s0 = 0f, s1 = 0.875f },
                        new ModernZone { wall = WallSide.Left, s0 = 1.25f, s1 = 1.75f },
                    },
                },
                new ModernBox
                {
                    bottomCenter = new Vector3(0.625f, 0.8125f, 0.25f), size = new Vector3(1.5f, 0.75f, 1.25f), wood = true, slabRoof = true,
                    openings = new List<ModernOpening>
                    {
                        MO(Sl, WallSide.Front, 0.5f), MO(Wn, WallSide.Front, 1.125f),
                        MO(Wn, WallSide.Left, 0.625f), MO(St, WallSide.Right, 0.625f),
                        MO(Wn, WallSide.Back, 0.375f), MO(Wn, WallSide.Back, 1.125f),
                    },
                },
            };
            s.canopies = new List<ModernCanopy> { new ModernCanopy { box = 0, wall = WallSide.Front, center = 0.5f, size = new Vector3(0.5f, 0.1875f, 0.03125f), height = 0.5625f } };
        }

        // 2026-12-07 街への配置 A-1：白い塗り壁をグレーにする（本人が決定）。白い塗り壁の絵（地 #E2DDD1 前後）に色を掛け、黄みを消して灰色にする。
        // 明るいグレー：地が約 #B2B2AF。中くらいのグレー：地が約 #848482。板張り（#93694A 前後の茶）、濃い帯と手すり（#3A3A3C）と見分けがつく明るさ。
        // 2026-12-08 まとめ作業 A-1（本人「中くらいより濃いグレーに」）：濃いグレー（地が約 #6A6A68）と、さらに濃いグレー（地が約 #555553）を足した。
        // 帯と手すり（#3A3A3C）より、さらに濃いグレーでも 27 段ほど明るい。
        // House04（街に置く物）は TownGray（仮。本人が比較の画像を見て選ぶ）。ほかは House04_（名前）Gray（比較用）。
        public static readonly Color GrayLight = new Color(0.79f, 0.805f, 0.84f), GrayMid = new Color(0.585f, 0.598f, 0.625f);
        public static readonly Color GrayDark = new Color(0.469f, 0.48f, 0.498f), GrayDarker = new Color(0.376f, 0.385f, 0.398f);
        public enum H4Gray { Light, Mid, Dark, Darker }
        public const H4Gray TownGray = H4Gray.Dark;

        static Material GrayRender(H4Gray g)
        {
            var color = g == H4Gray.Light ? GrayLight : g == H4Gray.Mid ? GrayMid : g == H4Gray.Dark ? GrayDark : GrayDarker;
            return PixelAssetUtil.EnsureLitMaterial($"M_WallRenderGray{g}", "wall_render_01.png", color);
        }

        static partial void EnsureModern(bool force, List<string> log)
        {
            Make<ModernHouseSpec>("House04_Spec", force, s => { FillHouse04(s); s.renderMaterial = GrayRender(TownGray); }, log);
            foreach (H4Gray g in System.Enum.GetValues(typeof(H4Gray)))
                if (g != TownGray) Make<ModernHouseSpec>($"House04_{g}Gray_Spec", force, s => { FillHouse04(s); s.renderMaterial = GrayRender(g); }, log);
        }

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
