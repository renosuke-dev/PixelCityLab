using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 Blenderで車を作る試し：試験用のシーン（Candidates/BlenderCar_Town）。
    /// ★前回の SportCar_Town を写し、その試しの車（前回の根）を除いて、次を置く（標準のシーンは変えない）。
    ///   L2（街角）と K5（近景）の注視点にいちばん近い道の、カメラに近い側の車線：今の乗用車（C#、赤）と Blender の乗用車（赤）、
    ///   前回のスポーツ寄り（C#、青）と Blender のスポーツ寄り（青）を前後に並べる（K5 は乗用車の2台と Blender のスポーツ寄り）。
    ///   L2 の道の、向こう側の車線：Blender の乗用車（青）を1台、走らせて止める（VehicleTestDrive。途中で少し車線を移る）。
    /// </summary>
    public static class BlenderCarScene
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/BlenderCar_Town.unity";
        public const string SourcePath = "Assets/PixelCity/Scenes/Candidates/SportCar_Town.unity";
        public const string RootName = "Blenderの車（試し。2026-12-10）";
        public const string DriveName = "走る車：Car01_B_Blue";

        [MenuItem("PixelCity/車/Blenderで作る/試験用のシーンを作る（2026-12-10 BlenderCar_Town。SportCar_Town の写し）")]
        public static void MenuBuild() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) EditorSceneManager.SaveScene(active); // 確認の窓を出さない
            // 2回目からは、シーンを写し直さず、試しの車の根だけを作り直す（シーンの GUID が変わらないように）
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !AssetDatabase.CopyAsset(SourcePath, ScenePath)) throw new System.Exception("シーンを写せません");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var log = new List<string>();
            foreach (var g in scene.GetRootGameObjects()) if (g.name == SportCarCandidate.RootName || g.name == RootName) Object.DestroyImmediate(g);
            var root = new GameObject(RootName);
            var rig = Object.FindFirstObjectByType<CameraRig>(); var views = Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>();
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var k5 = views.views[4];
            var targets = new List<(string n, Vector3 focus, float yaw, float pitch, float dist, string[] row, float[] off)>
            {
                // 2026-12-10 スポーツ寄りの描き込み 塊D：★L2 は、今の C# の乗用車・今回の青と白・前回の Blender のスポーツ寄り（Sport01_B1）。
                // 列を 1.0 単位ずらして、手前の街灯の頭が、いちばん手前の車にかからないようにした。K5 は、今回の青と白・今の C# の乗用車
                ("L2", rig.homeFocus, rig.homeYaw, rig.street.pitch, rig.street.distance, new[] { "Car01_C3_Red", "Sport01_B_Blue", "Sport01_B_White", "Sport01_B1_Blue" }, new[] { 0.8f, 2.2f, 3.6f, 5.0f }),
                ("K5", k5.focus, k5.yaw, k5.pitch, k5.distance, new[] { "Sport01_B_Blue", "Sport01_B_White", "Car01_C3_Red" }, new[] { 0.3f, 1.8f, 3.3f }),
            };
            foreach (var t in targets)
            {
                var f2 = new Vector2(t.focus.x, t.focus.z); int bk = -1; float bs = 0, bd = 1e9f;
                for (int k = 0; k < B.polys.Count; k++) for (float s = 0; s <= B.polys[k].Length; s += 0.25f) { float d = (B.polys[k].At(s) - f2).magnitude; if (d < bd) { bd = d; bk = k; bs = s; } }
                var poly = B.polys[bk]; var dir = poly.Dir(bs); var left = ShapePoly.Left(dir); float lane = B.L.roads[bk].HalfLane * 0.5f;
                var camPos = t.focus - Quaternion.Euler(t.pitch, t.yaw, 0f) * Vector3.forward * t.dist; var c2 = new Vector2(camPos.x, camPos.z);
                float sideSign = Vector2.Dot(c2 - poly.At(bs), left) > 0 ? 1f : -1f;
                var vdir = sideSign > 0 ? dir : -dir;
                var camF = Quaternion.Euler(0f, t.yaw, 0f) * Vector3.forward; float away = Vector2.Dot(vdir, new Vector2(camF.x, camF.z)) >= 0 ? 1f : -1f;
                var p0 = poly.At(bs);
                var placed = new List<string>();
                for (int i = 0; i < t.row.Length; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{t.row[i]}.prefab");
                    if (pf == null) continue; // まだ作っていない車（スポーツ寄りの Blender は塊C で作る）
                    var p = p0 + left * (lane * sideSign) + vdir * t.off[i] * away;
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
                    g.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.LookRotation(new Vector3(vdir.x, 0, vdir.y)));
                    g.transform.SetParent(root.transform, true); g.name = $"{t.n}：{t.row[i]}";
                    placed.Add(t.row[i]);
                }
                log.Add($"{t.n}：道 {B.L.roads[bk].name}、注視点から {bd:F2}、{string.Join("・", placed)}");
                // 走る車（L2 の道の、向こう側の車線。日本は左側通行：進む向きの左の車線）
                if (t.n == "L2")
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/Car01_B_Blue.prefab");
                    if (pf != null)
                    {
                        float far = -sideSign; // poly の dir の左を＋とした、向こう側
                        var travel = far > 0 ? dir : -dir; // 進む向きの左が、その車線
                        var pts = new List<Vector3>();
                        for (float s = -6f; s <= 6.01f; s += 0.5f)
                        {
                            float ss = Mathf.Clamp(bs + s * (far > 0 ? 1f : -1f), 0f, poly.Length);
                            var q = poly.At(ss) + left * (lane * far);
                            pts.Add(new Vector3(q.x, 0f, q.y));
                        }
                        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
                        g.name = DriveName; g.transform.SetParent(root.transform, true);
                        var drv = g.AddComponent<VehicleTestDrive>();
                        drv.points = pts.ToArray(); drv.laneShift = lane * 0.45f;
                        drv.Pose(0f, out var pos, out var rot); g.transform.SetPositionAndRotation(pos, rot);
                        log.Add($"走る車：道の線 {pts.Count} 点（{drv.Length:F1} 単位）、車線を {drv.laneShift:F2} 移る、1周 {(drv.Distance(0f, out var per) >= 0 ? per : 0):F1} 秒");
                    }
                }
            }
            log.Add(StopNaN());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return string.Join("\n", log);
        }

        /// <summary>
        /// 2026-12-10 スポーツ寄りの描き込み 塊A：画面をふさぐ白い光と黒い丸の直し（このシーンだけ）。
        /// 原因：今の C# の車（Car01_C3 など、2026-12-10b の描き込みの版）の前照灯に、向きの長さが 0 の頂点（乗用車で 150）があり、
        /// その三角形が写ると、光の計算が NaN（数でない値）になる。NaN の画素は、ブルームで最大の明るさとして広がり（白と黄色の大きな光）、
        /// 再生中のボケで黒い丸になる。★標準の車の形は変えず（本人が決めてから）、このシーンのカメラだけ、URP の標準の「Stop NaN」
        /// （画面の効果の前に NaN の画素を黒にする）を入れる。撮影の一時的なカメラは、このカメラを写して作るので、同じ設定になる。
        /// 2026-12-11 軽くする 塊0：車の形の傷は VehicleForm.Normals で直した（9台とも 0）。念のための守りとして、標準の街・街の暮らし・
        /// 海辺の町・SportCar_Town の作り直しでも、これを呼ぶ。
        /// </summary>
        public static string StopNaN()
        {
            var rig = Object.FindFirstObjectByType<CameraRig>();
            var cams = rig != null ? rig.GetComponentsInChildren<Camera>(true) : new Camera[0];
            foreach (var c in cams)
            {
                var d = c.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (d == null) d = c.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                d.stopNaN = true;
                EditorUtility.SetDirty(d);
            }
            return $"カメラの Stop NaN：{cams.Length} 台（このシーンだけ）";
        }
    }
}
