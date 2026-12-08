using System.Collections.Generic;
using System.IO;
using PixelCity.LookTest;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 見た目の上限テスト2の撮影（編集中に、試験用のシーンのカメラを RenderTexture へ描く。SceneShot と同じ方法）。
    /// 候補を当てる → 光を当てる → 撮る → 光を戻す、の順にする（画面効果の設定の複製を、入れた順と逆に戻すため）。
    /// 終わったら Done で、候補とカメラの位置を元に戻す（シーンは保存しない）。
    /// </summary>
    public static class LookTestShots
    {
        public static LookTestSwitcher Switcher()
        {
            var sw = Object.FindFirstObjectByType<LookTestSwitcher>();
            if (sw == null) throw new System.InvalidOperationException("試験用のシーン（" + LookTestSceneBuilder.ScenePath + "）を開いてください");
            return sw;
        }

        static int _lastView = -99;

        /// <summary>候補 c、位置 view（0＝K1 … 5＝K6）、光 light（null か "夕方" ならシーンのまま）で撮る。path が null なら保存しない。</summary>
        public static Color32[] Shot(LookCandidate c, int view, string path, string light = null, int w = SceneShot.Width, int h = SceneShot.Height)
        {
            var sw = Switcher();
            sw.Set(c, view);
            var cam = SceneShot.MainCamera();
            // 俯瞰は、草の板が0.5秒かけて消える（LOD の切り替え）ので、位置を変えた直後は何度か描きながら待つ
            if (view == 0 && _lastView != 0) for (int i = 0; i < 6; i++) { SceneShot.Render(cam, 320, 180); System.Threading.Thread.Sleep(450); }
            _lastView = view;
            LightPresets.Saved saved = null;
            if (light != null && light != LightPresets.Evening) { saved = LightPresets.Save(); LightPresets.Apply(light, saved); }
            try { return SceneShot.Shot(path, cam, w, h); }
            finally { if (saved != null) LightPresets.Restore(saved); }
        }

        public static void Done()
        {
            var sw = Object.FindFirstObjectByType<LookTestSwitcher>();
            if (sw != null) sw.ResetAll();
            _lastView = -99;
        }

        /// <summary>
        /// 動かしたときの見え方：位置 view から、向きを stepDeg ずつ回して frames コマ撮る（編集中なので風は止まっている。違いはカメラの動きだけ）。
        /// 返り値：コマごとの「となりのコマとの違う画素の数（しきい値8）」「大きく違う画素の数（しきい値48）」「行ったり来たりした画素の数（しきい値8）」。
        /// </summary>
        public static string Orbit(LookCandidate c, int view, int frames, float stepDeg, string outDir)
        {
            Directory.CreateDirectory(outDir);
            var sw = Switcher();
            var imgs = new List<LookTestAnalysis.Image>();
            var lines = new List<string>();
            try
            {
                sw.Set(c, view);
                var rig = sw.rig;
                float yaw0 = rig.yaw;
                for (int i = 0; i < frames; i++)
                {
                    rig.yaw = yaw0 + stepDeg * i;
                    rig.Apply();
                    string p = $"{outDir}/{c}_{i}.png";
                    var px = SceneShot.Shot(p, SceneShot.MainCamera());
                    imgs.Add(LookTestAnalysis.FromShot(px, SceneShot.Width, SceneShot.Height));
                }
                int sumDiff = 0, sumFlip = 0, sumBig = 0;
                for (int i = 1; i < imgs.Count; i++)
                {
                    int d = LookTestAnalysis.Diff(imgs[i - 1], imgs[i]);
                    int big = LookTestAnalysis.Diff(imgs[i - 1], imgs[i], 48);
                    int f = i + 1 < imgs.Count ? LookTestAnalysis.FlipBack(imgs[i - 1], imgs[i], imgs[i + 1]) : 0;
                    sumDiff += d; sumFlip += f; sumBig += big;
                    lines.Add($"{c}\t{i - 1}→{i}\t{d}\t{big}\t{f}");
                }
                lines.Add($"{c}\t平均\t{sumDiff / (imgs.Count - 1)}\t{sumBig / (imgs.Count - 1)}\t{sumFlip / (imgs.Count - 2)}");
            }
            finally { Done(); }
            return string.Join("\n", lines);
        }

        /// <summary>候補の一覧を、位置ごとに撮る。返り値：「位置\t候補\t画像」の行。</summary>
        public static string Grid(string outDir, LookCandidate[] candidates, int[] viewsToShoot, string light = null)
        {
            Directory.CreateDirectory(outDir);
            var lines = new List<string>();
            try
            {
                foreach (int v in viewsToShoot)
                    foreach (var c in candidates)
                    {
                        string p = $"{outDir}/K{v + 1}_{c}{(light != null ? "_" + light : "")}.png";
                        Shot(c, v, p, light);
                        lines.Add($"K{v + 1}\t{c}\t{p}");
                    }
            }
            finally { Done(); }
            return string.Join("\n", lines);
        }
    }
}
