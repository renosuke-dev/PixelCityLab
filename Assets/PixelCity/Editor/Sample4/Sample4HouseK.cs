using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-17 住宅 E（House01_S4E）の、角の板と玄関の直しを、1つずつ当てた版。比べるためだけ。E・商店・カフェ・部品・HouseBuilder は変えない。
    /// - 変えるのは、角の板（と、同じ色の帯）と、入口のへこみだけ。ほかの数字・絵・部品は、E と同じ処理（Sample4HouseE.Build）で作る。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 住宅の角の板と玄関の版 K1〜KG を作る」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4HouseK
    {
        /// <summary>
        /// K2・K3・KG の色★：窓の枠の絵（windowframe_cafe.png）の、影の色。明るさ 155 は、壁の板の平均（#8F6244＝105）と、E の角の板（#E0CEAE＝208）の真ん中。
        /// 壁の色相のまま明るくした #B08C6C は、夕方の光で、鮮やかさ（HSV の S）が 0.91 の橙に写った（E 0.56、この色 0.77）ので、使わなかった。
        /// </summary>
        public const uint Calm = 0xA69A84;

        public static readonly Sample4HouseE.V[] Versions =
        {
            new Sample4HouseE.V { name = "House01_S4K1", shortName = "K1", label = "K1（角の板を細く：幅 12→6・出 3→2）", pilW = 6, pilP = 2 },
            new Sample4HouseE.V { name = "House01_S4K2", shortName = "K2", label = "K2（角の板の色だけ、壁に寄せる）", corner = Calm },
            new Sample4HouseE.V { name = "House01_S4K3", shortName = "K3", label = "K3（角の板と帯の色を、壁に寄せる）", corner = Calm, belt = Calm },
            new Sample4HouseE.V { name = "House01_S4K4", shortName = "K4", label = "K4（角の板なし）", pilW = 0, pilP = 0 },
            new Sample4HouseE.V { name = "House01_S4G1", shortName = "G1", label = "G1（入口のへこみ 24→12）", doorRecess = 12 },
            new Sample4HouseE.V { name = "House01_S4G2", shortName = "G2", label = "G2（入口のへこみ 24→8・扉の枠を壁の面の近くへ）", doorRecess = 8, doorFrame = true },
            new Sample4HouseE.V { name = "House01_S4KG", shortName = "KG", label = "KG（組み合わせ：K1 の細さ・K3 の色・G2 の玄関）", pilW = 6, pilP = 2, corner = Calm, belt = Calm, doorRecess = 8, doorFrame = true },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/住宅の角の板と玄関の版 K1〜KG を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() => string.Join("\n", Versions.Select(Sample4HouseE.Build));
    }
}
