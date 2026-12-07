using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using L = PixelCity.EditorTools.StandardTownLayout;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 標準の街の撮影（2026-12-07 街への配置）。L1・L2・近景は TownLabShots をそのまま使う（どのシーンでも、CameraRig の基準の値で撮る）。
    /// ここには、真上から見た配置の図（平行投影）と、図に書き込む文字の位置（区画の種類、建物の記号）を出す処理だけを置く。
    /// 文字は Unity では描かない（日本語のフォントが要るため）。位置の一覧（TSV）を返し、外の道具（PowerShell の System.Drawing）で書き込む。
    /// </summary>
    public static class StandardTownShots
    {
        public static readonly (string name, float x, float z)[] Blocks =
        {
            ("住宅", 1.625f, 18.25f), ("住宅", 9.25f, 18.25f), ("工場（倉庫）", 17.625f, 18.25f),
            ("住宅（花屋）", 1.625f, 9.75f), ("商業（中心）", 9.25f, 9.75f), ("工場", 17.625f, 12.6f),
            ("住宅", 1.625f, 1.5f), ("公園とアパート", 9.25f, 1.5f), ("住宅（モダン）", 17.625f, 1.5f),
        };

        /// <summary>
        /// 真上から（北が上）。範囲は x・z とも margin〜20＋margin。画素は size×size。昼の光は呼ぶ側で当てる。
        /// 返り値：1行目は画像の場所、2行目から「種類（block/building）\t文字\t画素x\t画素y（上から）」。
        /// </summary>
        public static string TopView(string path, int size = 1400, float margin = 1f)
        {
            var main = SceneShot.MainCamera();
            var go = Object.Instantiate(main.gameObject);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            float half = 10f + margin, height = 40f;
            try
            {
                var cam = go.GetComponent<Camera>();
                go.transform.SetPositionAndRotation(new Vector3(10f, height, 10f), Quaternion.Euler(90f, 0f, 0f));
                cam.orthographic = true;
                cam.orthographicSize = half;
                cam.farClipPlane = 200f;
                using (SceneShot.OverrideFocus(height))
                {
                    // 平行投影ではボケの距離が合わず、全体がぼけるので、ボケを切る（複製した設定の中だけ）
                    var volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
                    if (volume != null && volume.sharedProfile.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var dof)) dof.active = false;
                    SceneShot.Shot(path, cam, size, size);
                }
            }
            finally { Object.DestroyImmediate(go); }

            var ci = CultureInfo.InvariantCulture;
            var lines = new List<string> { path };
            Vector2 Px(float x, float z) => new Vector2((x - (10f - half)) / (2f * half) * size, ((10f + half) - z) / (2f * half) * size);
            foreach (var b in Blocks) { var p = Px(b.x, b.z); lines.Add($"block\t{b.name}\t{p.x.ToString("F0", ci)}\t{p.y.ToString("F0", ci)}"); }
            foreach (var bld in L.Buildings())
            {
                var r = StandardTownBuilder.Footprint(bld, 0f);
                var p = Px(r.center.x, r.center.y);
                string code = bld.label.Split(' ')[0];
                lines.Add($"building\t{code}\t{p.x.ToString("F0", ci)}\t{p.y.ToString("F0", ci)}");
            }
            return string.Join("\n", lines);
        }
    }
}
