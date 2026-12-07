using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊D：工場の設定値（2026-12-07 建物と設備）。
    /// - F1 煙突のあるレンガの工場（Factory01_Spec）：間口5×奥行き3.5、壁の高さ1.75（2階建て分）、のこぎり屋根4歯（歯の高さ48ドット）、
    ///   表に搬入口のシャッター（4m角）と人のドア、高い位置の格子窓を表・裏・左右に並べる。煙突2本（高さ18mと16m）は裏の外。
    /// - F2 倉庫（Warehouse02_Spec）：間口3×奥行き4、軒の高さ1.0、切妻の大屋根（勾配1/3）。壁と屋根は波板、表の妻面に大きな引き戸。
    /// </summary>
    public static partial class BuildingSetup
    {
        static FactoryOpening FO(FactoryOpeningKind k, WallSide w, float c) => new FactoryOpening(k, w, c);

        public static void FillFactory01(FactorySpec s)
        {
            const FactoryOpeningKind HW = FactoryOpeningKind.HighWindow;
            var o = new List<FactoryOpening> { FO(FactoryOpeningKind.Shutter, WallSide.Front, 1.25f), FO(FactoryOpeningKind.Door, WallSide.Front, 2.25f), FO(FactoryOpeningKind.Shutter, WallSide.Back, 3.75f) };
            for (float c = 0.5f; c <= 4.5f + 1e-4f; c += 0.5f) { o.Add(FO(HW, WallSide.Front, c)); o.Add(FO(HW, WallSide.Back, c)); }
            for (float c = 0.5f; c <= 3.0f + 1e-4f; c += 0.5f) { o.Add(FO(HW, WallSide.Left, c)); o.Add(FO(HW, WallSide.Right, c)); }
            s.openings = o;
            // 2026-12-07 まとめ作業 A-3（本人「工場の横にある2本の煙突は何か。あまり意味がないように見える」）：
            // 地面に離れて立っていた2本をやめ、裏の壁にボイラー室（平屋のレンガの棟、2.0×0.75、高さ4m）を付け、煙突1本（高さ18m）をその屋根から立ち上げる。
            // ボイラー室の左の壁から太い管（半径8ドット）を本体の裏の壁に沿わせて、本体へ入れる。裏のシャッター（x −1.75〜−0.75）はふさがない。
            s.annexes = new List<FactoryAnnex> { new FactoryAnnex { center = new Vector2(1.375f, 2.125f), size = new Vector2(2.0f, 0.75f), height = 1.0f, pipe = new Vector2(0.6875f, 0.0625f), pipeEndX = -0.5f } };
            s.chimneys = new List<FactoryChimney>
            {
                new FactoryChimney { position = new Vector2(1.875f, 2.25f), radius = new Vector2(0.1875f, 0.140625f), height = 4.5f, baseHeight = 1.375f },
            };
        }

        static partial void EnsureFactories(bool force, List<string> log)
        {
            Make<FactorySpec>("Factory01_Spec", force, FillFactory01, log);
            // 2026-12-07 の直し：引き戸を、筋かいのない金属の引き戸（door_sliding_02）に
            Make<WarehouseSpec>("Warehouse02_Spec", force, s => { s.doorMaterial = PixelAssetUtil.EnsureLitMaterial("M_DoorSliding02", "door_sliding_02.png"); }, log);
        }

        static partial void BuildFactories(List<string> log)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:FactorySpec", new[] { "Assets/PixelCity" }))
                log.Add(FactoryBuilder.BuildFactory(AssetDatabase.LoadAssetAtPath<FactorySpec>(AssetDatabase.GUIDToAssetPath(guid))));
            foreach (var guid in AssetDatabase.FindAssets("t:WarehouseSpec", new[] { "Assets/PixelCity" }))
                log.Add(FactoryBuilder.BuildWarehouse(AssetDatabase.LoadAssetAtPath<WarehouseSpec>(AssetDatabase.GUIDToAssetPath(guid))));
        }
    }
}
