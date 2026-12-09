using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊D：標準の街を入れ替えた（本人が決めた）。新しい標準は、新しい街の候補（NewTown_C3・NewTownLife_C3）と同じ作り方で作る。
    /// - 静止の街：Scenes/StandardTown.unity（T2c の形、作り込んだ建物・設備・地面 _C3、直した車、人物の光 P3、街灯の光源と光の輪、設備の光の輪、K1〜K6・C1〜C3）。
    ///   確かめ用の2倍の細かさの人物は置かない（試験用のシーン NewTown_C3 に残す）。ボケは C1〜C3 が「なし」、街を写す位置は前のまま。
    /// - 街の暮らし：Scenes/TownLife.unity（静止の街の複製から作る。住民30人、車10台）。街の定義：Behavior/Town/TownSpec_StandardTown.txt（T2c の道路の形から書き出す）。
    /// 前の標準（2026-12-08 の32棟の格子の街）は、StandardTown_20261208・TownLife_20261208・TownSpec_StandardTown_20261208.txt に残した
    /// （メニュー「PixelCity > 前の標準（2026-12-08） > …」）。
    /// </summary>
    public static class StandardTownC3
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/StandardTown.unity";
        public const string LifeScenePath = "Assets/PixelCity/Scenes/TownLife.unity";
        public const string SpecPath = "Assets/PixelCity/Behavior/Town/TownSpec_StandardTown.txt";

        [MenuItem("PixelCity/標準の街を作り直す")]
        static void Menu()
        {
            if (!EditorUtility.DisplayDialog("標準の街を作り直す", ScenePath + " を、T2c の形から作り直します（手で加えた変更は消えます）。", "作り直す", "やめる")) return;
            Debug.Log("[PixelCity] " + Build());
        }

        [MenuItem("PixelCity/実験B/街の暮らしのシーンを作り直す")]
        static void LifeMenu() => Debug.Log("[PixelCity] " + BuildLife());

        public static string Build() => NewTownC3.Build(ScenePath, true);

        public static string BuildLife() => PixelCity.BehaviorEditor.TownLifeNewTownBuilder.Rebuild(ScenePath, LifeScenePath, SpecPath);
    }
}
