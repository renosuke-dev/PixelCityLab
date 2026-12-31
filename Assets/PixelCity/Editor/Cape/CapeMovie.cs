using System;
using System.IO;
using System.Linq;
using PixelCity.Cape;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4b。案51）：岬の動画を、連番の画像（PNG）で書き出す。固定アングル、1280×720、1秒に 24コマ。
    /// - 時計は1つ：海の時計（CapeSeaClock。水・もや・光の道・光の帯・雲・しぶき）と、風の時計（PixelWind）を、同じ時刻で止め、1コマごとに、ちょうど 1/24秒ぶん進める。PC の速さは、関係しない。
    /// - 水は、いつも時刻 0（平らな水）から計算し直すので、同じ始まりの時刻なら、同じ絵になる。
    /// - 再生中に使う。調整の画面で保存した値（保存していないときは、今、動かした値）で写る。帯・説明・人物は、写さない。
    /// - 連番は Captures/（名前）_連番/0000.png から。Git には入れない（.gitignore）。1本の動画にするのは ffmpeg（下の Command）。
    /// </summary>
    public static class CapeMovie
    {
        public const int Fps = 24, Wide = 1280, High = 720; /// <summary>始まりの時刻（秒）。水が、平らな所から 14秒動いて、落ち着いた所。</summary>
        public const float From = 14f;
        /// <summary>前の回の結果。</summary>
        public static string Last = ""; public static bool Busy { get; private set; }
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/6 動画の試し撮り（再生中。2秒、48枚の連番。12秒の動画の 3.0〜5.0秒＝窓が点く所）")] static async void Menu() => Debug.Log("[PixelCity] " + await ShootPart($"{DateTime.Now:yyyyMMdd}_Phase4_段2_4_試し撮り_2秒_連番", 3f, 2 * Fps));
        // ---- 12秒の動画（2026-12-30。指示：Phase 4 段1 その4c） ----
        /// <summary>12秒の動画で、灯台の光を、いちばん右へ向ける動画の秒と、そのときの向き（度）。</summary>
        public const float BeamAt = 7.5f, BeamTo = 155f;
        [MenuItem("PixelCity/灯台の岬（Phase 4 段1）/7 動画 12秒（再生中。288枚の連番。保存した値で撮る）")] static async void Menu12() => Debug.Log("[PixelCity] " + await Shoot12($"{DateTime.Now:yyyyMMdd}_Phase4_段1_5_動画_12秒_連番"));
        /// <summary>
        /// 12秒（288枚）を撮る。灯台の光の「始まりの向き」が、はじめの値のままなら、撮る間だけ、BeamAt 秒に BeamTo の向きになるように合わせて、終わったら戻す（保存した値は、変えない）。
        /// 本人が、始まりの向きを変えて保存しているときは、その値のまま撮る。突風は、今の始まり（風の時計 14秒）で、2.7秒に、草地のまん中を通るので、風の時計は、ずらさない。
        /// </summary>
        public static async Awaitable<string> Shoot12(string folder) => await ShootPart(folder, 0f, 12 * Fps);
        /// <summary>12秒の動画の、at 秒から frames 枚（段2 その4 の試し撮り）。灯台の光の向きは、12秒の動画と同じ。</summary>
        public static async Awaitable<string> ShootPart(string folder, float at, int frames)
        {
            var tune = UnityEngine.Object.FindFirstObjectByType<CapeTuning>(); if (!Application.isPlaying || tune == null || tune.dusk == null) return Last = "岬のシーン（Cape_Phase4）を再生してから使う";
            var dusk = tune.dusk; float keep = dusk.turnStart; var i = tune.Find("turnStart"); bool fit = i.now == i.first; string how = $"始まりの向きは、保存した値 {keep:F0}° のまま";
            try { if (fit) { dusk.turnStart = Mathf.Repeat(BeamTo - (From + BeamAt) * 360f / Mathf.Max(1f, dusk.turnSeconds), 360f); how = $"灯台の光の始まりの向きは、撮る間だけ {dusk.turnStart:F1}°（{BeamAt}秒に {BeamTo}°）"; } return Last = await Shoot(folder, From + at, frames) + "\n" + how; }
            finally { dusk.turnStart = keep; }
        }

        /// <summary>連番から、1本の動画にする命令（Captures の中で行う）。</summary>
        public static string Command(string folder, string mp4) => $"ffmpeg -y -framerate {Fps} -i \"{folder}/%04d.png\" -vf scale=out_color_matrix=bt709:out_range=tv -c:v libx264 -preset slow -crf 14 -pix_fmt yuv420p -color_primaries bt709 -color_trc bt709 -colorspace bt709 -movflags +faststart \"{mp4}\"";

        /// <summary>frames 枚を撮る。folder は Captures の下の名前。each：1コマ書くたびに呼ぶ（確かめ用）。</summary>
        public static async Awaitable<string> Shoot(string folder, float from, int frames, bool people = false)
        {
            if (!Application.isPlaying || EditorSceneManager.GetActiveScene().path != CapeBuilder.ScenePath) return Last = "岬のシーン（Cape_Phase4）を再生してから使う"; if (Busy) return "撮っている途中"; if (Screen.width != Wide || Screen.height != High) return Last = $"Game の画面が {Screen.width}×{Screen.height}。{Wide}×{High} にする";
            Busy = true; var clock = UnityEngine.Object.FindFirstObjectByType<CapeSeaClock>(); var wind = UnityEngine.Object.FindFirstObjectByType<PixelWind>(); var water = UnityEngine.Object.FindFirstObjectByType<CapeWater>(); var walk = UnityEngine.Object.FindFirstObjectByType<CapeWalker>(); var tune = UnityEngine.Object.FindFirstObjectByType<CapeTuning>(); string dir = $"Captures/{folder}"; Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir, "????.png")) File.Delete(f);
            bool third = walk.ThirdPerson; walk.SetThirdPerson(false); var view = walk.KeepView(); /* いつも、固定アングルの基準の位置（ズームなし・パンなし）で撮る。終わったら、元に戻す */ var show = tune != null ? tune.HideForShot() : null; var men = GameObject.Find("人物"); bool menOn = men != null && men.activeSelf; var own = walk.board; bool ownOn = own.enabled; if (!people) { if (men != null) men.SetActive(false); own.enabled = false; } float scale = Time.timeScale, t0 = Time.realtimeSinceStartup, first = 0f, longest = 0f; long bytes = 0; Time.timeScale = 0f; var pic = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            try
            {
                water.Restart(); for (int i = 0; i < frames; i++)
                {
                    float a = Time.realtimeSinceStartup, t = from + i / (float)Fps; clock.Hold = t; wind.Hold = t; int guard = 0; do await Awaitable.EndOfFrameAsync(); while ((clock.Now != t || wind.Time != t || water.Running && (!water.Ready || water.Seconds > t + 0.001f || water.Seconds < t - 0.02f) || ShaderUtil.anythingCompiling || i == 0 && guard < 5) && ++guard < 600); if (guard >= 600) throw new InvalidOperationException($"{i}コマ目の時刻に、追いつかない（水 {water.Seconds}、時計 {clock.Now}）");
                    var s = ScreenCapture.CaptureScreenshotAsTexture(); pic.SetPixels32(s.GetPixels32()); UnityEngine.Object.Destroy(s); var png = pic.EncodeToPNG(); File.WriteAllBytes($"{dir}/{i:0000}.png", png); bytes += png.Length; float d = Time.realtimeSinceStartup - a; if (i == 0) first = d; else longest = Mathf.Max(longest, d);
                }
                float all = Time.realtimeSinceStartup - t0; Last = $"{frames}枚：{all:F1}秒（1コマ目 {first:F2}秒〔水を {from:F0}秒ぶん進める分を含む〕、そのあとは 1コマ {(all - first) / Mathf.Max(1, frames - 1):F3}秒、いちばん長いコマ {longest:F3}秒）。大きさ 合わせて {bytes / 1048576f:F1}MB。{dir}\n動画にする：{Command(folder, folder.Replace("_連番", "") + ".mp4")}";
            }
            catch (Exception e) { Last = "撮れなかった：" + e.Message; Debug.LogException(e); }
            finally { Time.timeScale = scale; clock.Hold = -1f; wind.Hold = -1f; UnityEngine.Object.Destroy(pic); if (!people) { if (men != null) men.SetActive(menOn); own.enabled = ownOn; } show?.Invoke(); view(); if (third) walk.SetThirdPerson(true); Busy = false; }
            return Last;
        }
    }
}
