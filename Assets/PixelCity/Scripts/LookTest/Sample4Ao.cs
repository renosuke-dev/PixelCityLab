using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-17 画面の陰影の効果（SSAO）の、強さと半径を変えた版 S0〜S5 を、試験用のシーン（Sample4_Town）の中だけで切り替える。
    /// - F：次の版（Shift で逆）。H：表示（Sample4Switcher と同じ）。
    /// - S0 は、標準の設定のまま（URP の設定もレンダラーも、標準のファイル）。S1〜S5 は、標準の設定の複製（Settings/AoTest）に切り替え、カメラが使うレンダラーの番号を変える。
    /// - 標準の設定のファイルは変えない。このシーンを抜ける・再生を止めると、元の URP の設定に戻す。
    /// - 編集中は、撮影のスクリプトが Apply と Restore を呼ぶ（シーンは保存しない）。
    /// </summary>
    [DefaultExecutionOrder(130)]
    public class Sample4Ao : MonoBehaviour
    {
        public CameraRig rig;
        public Sample4Switcher switcher;
        [Tooltip("URP の設定の複製。レンダラーの一覧：0＝PC_Renderer、1＝PixelCity_Renderer（標準と同じ物）、2〜6＝S1〜S5")]
        public UniversalRenderPipelineAsset aoAsset;
        [Tooltip("版の表示の名前（S0〜S5）")] public string[] labels = new string[0];
        [Tooltip("版ごとの、aoAsset の中のレンダラーの番号（S0 は標準のままなので使わない）")] public int[] renderers = new int[0];
        public int version;

        const int StandardRenderer = 1; // PC_RPAsset の2番目（PixelCity_Renderer）。標準の街のカメラと同じ
        bool _saved; RenderPipelineAsset _orig;

        Camera Cam => rig != null ? rig.TargetCamera : Camera.main;

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null || labels.Length == 0 || !kb.fKey.wasPressedThisFrame) return;
            Apply(((version + (kb.shiftKey.isPressed ? -1 : 1)) % labels.Length + labels.Length) % labels.Length);
        }

        void OnDisable() => Restore();

        /// <summary>版 v を当てる。</summary>
        public void Apply(int v)
        {
            if (!_saved) { _orig = QualitySettings.renderPipeline; _saved = true; }
            version = v;
            bool std = v <= 0 || aoAsset == null || v >= renderers.Length;
            var want = std ? _orig : aoAsset;
            var cam = Cam; var data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
            if (data != null) data.SetRenderer(StandardRenderer); // 一覧の長さが違うので、設定を替える前に、両方にある番号へ戻す
            if (QualitySettings.renderPipeline != want) QualitySettings.renderPipeline = want;
            if (data != null && !std) data.SetRenderer(renderers[v]);
        }

        /// <summary>標準の設定に戻す。</summary>
        public void Restore()
        {
            if (!_saved) return;
            Apply(0); _saved = false;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || labels.Length == 0 || (switcher != null && !switcher.showLabel)) return;
            ScreenLabel.Draw("陰影の効果", new Rect(10, ScreenLabel.TopNext + 24f, 1400, 24), $"画面の陰影の効果：{labels[Mathf.Clamp(version, 0, labels.Length - 1)]}（F。Shift で逆）");
        }
    }
}
