using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-10 塊B：スポーツ寄りの乗用車の試験用のシーン（Candidates/SportCar_Town）。
    /// 標準の静止の街（StandardTown）を写し、L2（街角）と K5（近景）の注視点にいちばん近い道の、カメラに近い側の車線に、
    /// 今の乗用車（青）とスポーツ寄りの乗用車（青）を前後に並べる（★止めてある車と重ならない所）。白は、L2 の並びの後ろに置く。
    /// 標準のシーンは変えない。
    /// </summary>
    public static class SportCarCandidate
    {
        public const string ScenePath = "Assets/PixelCity/Scenes/Candidates/SportCar_Town.unity";
        public const string RootName = "スポーツ寄りの乗用車（試し。2026-12-10 塊B）";

        [MenuItem("PixelCity/車/スポーツ寄りの乗用車の試験用のシーンを作る（2026-12-10 塊B。標準の静止の街の写し）")]
        public static void MenuBuild() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) EditorSceneManager.SaveScene(active); // 確認の窓を出さない
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset("Assets/PixelCity/Scenes/StandardTown.unity", ScenePath)) throw new System.Exception("シーンを写せません");
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var log = new List<string>();
            var root = new GameObject(RootName);
            var rig = Object.FindFirstObjectByType<CameraRig>(); var views = Object.FindFirstObjectByType<PixelCity.LookTest.NewTownViews>();
            var B = TownShapeBuilder.PrepareForLife(new TownShapeT2c());
            var targets = new List<(string n, Vector3 focus, float yaw, float pitch, float dist, string[] row, float[] off)>
            {
                ("L2", rig.homeFocus, rig.homeYaw, rig.street.pitch, rig.street.distance, new[] { "Car01_C3_Blue", "Sport01_C3_Blue", "Sport01_C3_White" }, new[] { 0.3f, 1.9f, 3.5f }),
            };
            var k5 = views.views[4]; targets.Add(("K5", k5.focus, k5.yaw, k5.pitch, k5.distance, new[] { "Car01_C3_Blue", "Sport01_C3_Blue" }, new[] { 0.3f, 1.9f }));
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
                for (int i = 0; i < t.row.Length; i++)
                {
                    var p = p0 + left * (lane * sideSign) + vdir * t.off[i] * away;
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{t.row[i]}.prefab");
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
                    g.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.LookRotation(new Vector3(vdir.x, 0, vdir.y)));
                    g.transform.SetParent(root.transform, true); g.name = $"{t.n}：{t.row[i]}";
                }
                log.Add($"{t.n}：道 {B.L.roads[bk].name}、注視点から {bd:F2}、{string.Join("・", t.row)}");
            }
            log.Add(BlenderCarScene.StopNaN()); // 2026-12-11 軽くする 塊0：念のための守り
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return string.Join("\n", log);
        }
    }
}
