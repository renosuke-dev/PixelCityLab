using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 車の撮影（2026-12-08 重さの対策と作り込みの見本 塊C・D）。自然物の一覧の撮影用のシーン（芝生だけ）に車を一時的に置いて撮り、消す（シーンは保存しない）。
    /// - 一覧：乗用車4色・バン・トラック・バスを並べ、街角の距離（距離10・俯角25°・画角30°）、夕方。
    /// - 1周：1台を、カメラを30°ずつ回して12コマ（距離4・俯角25°・画角30°）、夕方。
    /// - 近景：1台を、距離2.5・俯角18°・画角30°で。
    /// </summary>
    public static class VehicleGallery
    {
        public const float Yaw = 30f;

        /// <summary>並べ方（Spot からの位置。カメラの右 r と奥 f で決める）。車は、カメラから見て左向きに斜め（前とひだりの横が見える）。</summary>
        static readonly (string prefab, float r, float f)[] Layout =
        {
            ("Car01_Red", -2.0f, 1.1f), ("Car01_Blue", -0.8f, 1.1f), ("Car01_White", 0.4f, 1.1f), ("Car01_Silver", 1.6f, 1.1f),
            ("Van01", -1.6f, -0.6f), ("Truck01", 0.1f, -0.6f), ("Bus01", 2.3f, -0.9f),
        };

        static void OpenStudio()
        {
            EditorSceneManager.OpenScene(NatureGallery.ScenePath, OpenSceneMode.Single);
            foreach (var g in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if (g.name.StartsWith("一覧_")) g.SetActive(false);
        }

        static GameObject Put(string prefab, Vector3 position, float yaw)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{prefab}.prefab");
            if (p == null) throw new System.Exception("Prefab がありません: " + prefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        static Vector3 Right => Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
        static Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        /// <summary>一覧（suffix は Prefab の名前の後ろに付ける。見本の別名 "_Detail" など。無ければ元の名前）。</summary>
        public static string Lineup(string path, string suffix = "")
        {
            OpenStudio();
            var made = new List<GameObject>();
            try
            {
                foreach (var (prefab, r, f) in Layout)
                {
                    string name = prefab + suffix;
                    if (AssetDatabase.LoadAssetAtPath<GameObject>($"{PixelAssetUtil.PrefabFolder}/{name}.prefab") == null) name = prefab;
                    made.Add(Put(name, NatureGallery.Spot + Right * r + Forward * f, Yaw + 180f + 50f));
                }
                SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * 0.3f, Yaw, 25f, 10f, 30f);
            }
            finally { foreach (var g in made) Object.DestroyImmediate(g); }
            return path;
        }

        /// <summary>1台を、カメラを30°ずつ回して12コマ。outDir に orbit_00.png〜orbit_11.png。</summary>
        public static string Orbit(string outDir, string prefab, float distance = 4f)
        {
            OpenStudio(); Directory.CreateDirectory(outDir);
            var go = Put(prefab, NatureGallery.Spot, 0f);
            var log = new List<string>();
            try
            {
                for (int i = 0; i < 12; i++)
                {
                    string path = Path.Combine(outDir, $"orbit_{i:00}.png");
                    SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * 0.2f, i * 30f, 25f, distance, 30f);
                    log.Add(path);
                }
            }
            finally { Object.DestroyImmediate(go); }
            return string.Join("\n", log);
        }

        /// <summary>1台の近景（カメラから見て左前が見える向き）。</summary>
        public static string Near(string path, string prefab, float distance = 2.5f, float pitch = 18f)
        {
            OpenStudio();
            var go = Put(prefab, NatureGallery.Spot, Yaw + 180f + 50f);
            try { SceneShot.ShotView(path, NatureGallery.Spot + Vector3.up * 0.18f, Yaw, pitch, distance, 30f); }
            finally { Object.DestroyImmediate(go); }
            return path;
        }
    }
}
