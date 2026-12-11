using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-12 作り込みの見本：車の4枚比べ（スポーツ寄りの青い車）。A＝今の Sport01_B（変えない）。B・C・D は Blender の
    /// Pipeline/blender/car_sport_s4.py（car_sport.py を写した物。--variant B／C／D）で、別の名前 Sport01_S4B・S4C・S4D に作る。D は白も作る。
    /// メニュー「PixelCity > 作り込みの見本（4枚比べ） > 車の B・C・D を作る（Blender）」。そのあと「… > 試験用のシーンを作る」。
    /// </summary>
    public static class Sample4Car
    {
        public static readonly BlenderCars.CarDef[] Defs =
        {
            new BlenderCars.CarDef { key = "s4b", script = "car_sport_s4.py", name = "Sport01_S4B", label = "スポーツ寄り 4枚比べ B（絵だけ直す）", colors = new[] { "Blue" } },
            new BlenderCars.CarDef { key = "s4c", script = "car_sport_s4.py", name = "Sport01_S4C", label = "スポーツ寄り 4枚比べ C（形だけ直す）", colors = new[] { "Blue" } },
            new BlenderCars.CarDef { key = "s4d", script = "car_sport_s4.py", name = "Sport01_S4D", label = "スポーツ寄り 4枚比べ D（Cの形にBの絵）", colors = new[] { "Blue", "White" } },
        };

        [MenuItem("PixelCity/作り込みの見本（4枚比べ）/車の B・C・D を作る（Blender）")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll(true));

        /// <summary>runBlender：false なら、もう書き出した FBX と絵から、Prefab だけ作る。</summary>
        public static string BuildAll(bool runBlender)
        {
            var log = new List<string>();
            foreach (var d in Defs)
            {
                string v = d.name.Substring(d.name.Length - 1);
                if (runBlender) log.Add(BlenderCars.Build(d, "--variant " + v));
                else { var l = new List<string> { d.name + "（Blender は動かさない）" }; log.Add(BlenderCars.ImportAndPrefab(d, l)); }
            }
            return string.Join("\n", log);
        }

        /// <summary>
        /// 車輪の点検（A〜D）：VehicleWheels の回る物が 4つあり、90°回したときに、車輪の見た目の中心が動かない（軸が車輪の中心）こと。
        /// </summary>
        public static string WheelCheck()
        {
            var sb = new StringBuilder();
            foreach (var n in new[] { "Sport01_B_Blue", "Sport01_S4B_Blue", "Sport01_S4C_Blue", "Sport01_S4D_Blue", "Sport01_S4D_White" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{n}.prefab");
                if (prefab == null) { sb.AppendLine($"{n}：Prefab がない"); continue; }
                var go = (GameObject)Object.Instantiate(prefab); go.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    var w = go.GetComponent<VehicleWheels>();
                    if (w == null) { sb.AppendLine($"{n}：VehicleWheels がない"); continue; }
                    var before = w.spin.Select(t => t.GetComponentInChildren<Renderer>().bounds.center).ToArray();
                    var rot0 = w.spin.Select(t => t.localRotation).ToArray();
                    w.Set(90f, 0f);
                    var after = w.spin.Select(t => t.GetComponentInChildren<Renderer>().bounds.center).ToArray();
                    float maxMove = before.Zip(after, (a, b) => (a - b).magnitude).Max();
                    float minTurn = w.spin.Select((t, i) => Quaternion.Angle(rot0[i], t.localRotation)).Min();
                    sb.AppendLine($"{n}：回る車輪 {w.spin.Length}、90°回して 回った角度の最小 {minTurn:F0}°、中心の動きの最大 {maxMove * 400f:F1}cm");
                }
                finally { Object.DestroyImmediate(go); }
            }
            return sb.ToString();
        }
    }
}
