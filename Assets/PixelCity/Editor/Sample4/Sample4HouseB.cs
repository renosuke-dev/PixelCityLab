using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-18 住宅の決定版（House01_Kit。角の板 K1＋玄関 G2）の、帯を細くした版 B1〜B3。比べるためだけ。決定版と、決まりの数字（BuildingRules.WoodHouse）は変えない。
    /// - 変えるのは、階の境の帯と、妻の三角の下の帯の高さだけ（With で写しを作る）。中心の高さ・出・色は同じ。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 住宅の帯の版 B1〜B3 を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4HouseB
    {
        public static readonly (string name, string shortName, string label, float h)[] Versions =
        {
            ("House01_KitB1", "B1", "B1（決定版の帯の高さ 10→8）", 8),
            ("House01_KitB2", "B2", "B2（決定版の帯の高さ 10→6。角の板と同じ太さ）", 6),
            ("House01_KitB3", "B3", "B3（決定版の帯の高さ 10→4）", 4),
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/住宅の帯の版 B1〜B3 を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() => string.Join("\n", Versions.Select(v => BuildingKit.Build(Def(v.name, v.h))));
        public static BuildingDef Def(string name, float h) => DecidedBuildings.HouseDef(name, BuildingRules.WoodHouse.With(r => { r.beltH = h; r.gableBandH = h; }));
    }
}
