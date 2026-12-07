using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 標準の街の撮影（2026-12-07 街への配置。2026-12-08 まとめ作業 塊B で、街ごとの配置 TownLayoutBase を受け取るようにした）。
    /// L1・L2・近景は TownLabShots をそのまま使う（どのシーンでも、CameraRig の基準の値で撮る）。
    /// ここには、真上から見た配置の図（平行投影）と、図に書き込む文字の位置（区画の種類、建物の記号）を出す処理だけを置く。
    /// 文字は Unity では描かない（日本語のフォントが要るため）。位置の一覧（TSV）を返し、外の道具（PowerShell の System.Drawing）で書き込む。
    /// </summary>
    public static class StandardTownShots
    {
        /// <summary>32棟の標準の街の配置の図（前の名前のまま残した入口）。</summary>
        public static string TopView(string path, int pxPerUnit = 56, float margin = 1f) => TopView(StandardTownBuilder.Town, path, pxPerUnit, margin);

        /// <summary>
        /// 真上から（北が上）。範囲は x：−margin〜幅＋margin、z：−margin〜奥行き＋margin。1マスを pxPerUnit 画素で。昼の光は呼ぶ側で当てる。
        /// 返り値：1行目は画像の場所、2行目から「種類（block/building）\t文字\t画素x\t画素y（上から）」。
        /// </summary>
        public static string TopView(TownLayoutBase L, string path, int pxPerUnit = 56, float margin = 1f)
        {
            var main = SceneShot.MainCamera();
            var go = Object.Instantiate(main.gameObject);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var l in go.GetComponents<AudioListener>()) Object.DestroyImmediate(l);
            float x0 = -margin, x1 = L.Width + margin, z0 = -margin, z1 = L.Depth + margin, height = 60f;
            int w = Mathf.RoundToInt((x1 - x0) * pxPerUnit), h = Mathf.RoundToInt((z1 - z0) * pxPerUnit);
            try
            {
                var cam = go.GetComponent<Camera>();
                go.transform.SetPositionAndRotation(new Vector3((x0 + x1) * 0.5f, height, (z0 + z1) * 0.5f), Quaternion.Euler(90f, 0f, 0f));
                cam.orthographic = true;
                cam.orthographicSize = (z1 - z0) * 0.5f;
                cam.farClipPlane = 200f;
                using (SceneShot.OverrideFocus(height))
                {
                    // 平行投影ではボケの距離が合わず、全体がぼけるので、ボケを切る（複製した設定の中だけ）
                    var volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
                    if (volume != null && volume.sharedProfile.TryGet<UnityEngine.Rendering.Universal.DepthOfField>(out var dof)) dof.active = false;
                    SceneShot.Shot(path, cam, w, h);
                }
            }
            finally { Object.DestroyImmediate(go); }

            var ci = CultureInfo.InvariantCulture;
            var lines = new List<string> { path };
            Vector2 Px(float x, float z) => new Vector2((x - x0) * pxPerUnit, (z1 - z) * pxPerUnit);
            foreach (var b in L.BlockLabels) { var p = Px(b.x, b.z); lines.Add($"block\t{b.name}\t{p.x.ToString("F0", ci)}\t{p.y.ToString("F0", ci)}"); }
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
