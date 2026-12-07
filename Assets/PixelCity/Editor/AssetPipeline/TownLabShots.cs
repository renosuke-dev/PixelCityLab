using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// TownLab の撮影の一式（2026-12-07 Phase 2 塊B・C）。編集中に、RenderTexture（1280×720）へ描いて保存する。風は止まった状態。
    /// - L2：CameraRig の基準の注視点と向き（TownLabBuilder.HomeFocus）。夕方（シーンの値）・昼・夜（LightPresets の仮の値）
    /// - L1：夕方。ボケの焦点を L1 の距離（60）に合わせる（シーンの設定はL2の距離10のため）
    /// - 近景：一時的なカメラ。カフェの角
    /// 光は撮ったあと元に戻し、シーンは保存しない。
    /// </summary>
    public static class TownLabShots
    {
        public static readonly Vector3 CafeCloseFocus = new Vector3(0.3f, 0.45f, 0.8f); // 2026-12-07 建物と設備：カフェを0.5奥へ下げ、前にテラスを足したので、注視点を奥へ

        public static string L2(string pathPrefix, params string[] lights)
        {
            var log = new List<string>();
            var rig = Object.FindFirstObjectByType<CameraRig>();
            rig.ApplyStreet();
            var saved = LightPresets.Save();
            try
            {
                foreach (var light in lights)
                {
                    LightPresets.Apply(light, saved);
                    string path = $"{pathPrefix}_L2_{light}.png";
                    SceneShot.Shot(path);
                    log.Add(path);
                }
            }
            finally { LightPresets.Restore(saved); }
            return string.Join("\n", log);
        }

        /// <summary>
        /// L1。L2 から切り替えた直後は、遠くの草が0.5秒かけて消える途中なので、何度か描きながら約2.5秒待ってから撮る。
        /// 撮ったあと L2 には戻さない（続けて L1 を撮るときに、消える途中にならないように）。戻すときは Reopen。
        /// </summary>
        public static string L1(string path)
        {
            var rig = Object.FindFirstObjectByType<CameraRig>();
            rig.ApplyOverview();
            var cam = SceneShot.MainCamera();
            using (SceneShot.OverrideFocus(rig.overview.distance))
            {
                for (int i = 0; i < 6; i++) { SceneShot.Render(cam, 320, 180); System.Threading.Thread.Sleep(450); }
                SceneShot.Shot(path);
            }
            return path;
        }

        public static string Near(string path, Vector3 focus, float yaw = 30f, float pitch = 18f, float distance = 5f)
        {
            SceneShot.ShotView(path, focus, yaw, pitch, distance, 30f);
            return path;
        }

        /// <summary>撮影で動かしたカメラなど（シーンの未保存の変更）を捨てて、保存した状態に戻す。</summary>
        public static void Reopen() => EditorSceneManager.OpenScene(EditorSceneManager.GetActiveScene().path, OpenSceneMode.Single);
    }
}
