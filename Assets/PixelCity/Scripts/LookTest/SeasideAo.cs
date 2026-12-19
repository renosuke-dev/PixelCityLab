using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-19（本人の決定「画面の陰影の効果を、海辺の町でも S1 にする」。陸上競技場その3）：海辺の町（SeasideTown）だけ、画面の陰影の効果（SSAO）を S1（強さ 1.2。半径・そのほかは標準のまま）にする。
    /// - 標準の設定のファイル（Assets/Settings/PC_RPAsset・Settings/PixelCity_Renderer。標準の街・街の暮らし・試験用のシーンと共有）は書き換えない。
    ///   写し（Settings/Seaside の PC_RPAsset_Seaside と PixelCity_Renderer_SeasideS1。レンダラーの一覧の 0＝PC_Renderer、1＝S1。カメラの番号 1 のまま S1 になる）を、
    ///   再生の始めに URP の設定として当て、このシーンを抜ける・再生を止めると、元の設定に戻す（Sample4Ao と同じ当て方）。
    /// - 編集中（再生していない時）は当てない（プロジェクトの設定のファイルを書き換えないため）。編集中の撮影は、撮るスクリプトが Apply と Restore を呼ぶ。
    /// - 切り替えのキーや画面の表示はない（描画の設定を実行中に切り替える UI は作らない決まり）。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class SeasideAo : MonoBehaviour
    {
        [Tooltip("URP の設定の写し（レンダラーの一覧：0＝PC_Renderer、1＝PixelCity_Renderer の写しで、画面の陰影の効果の強さ 1.2）")]
        public UniversalRenderPipelineAsset seasideAsset;
        RenderPipelineAsset _orig; bool _on;

        public bool IsOn => _on;

        void OnEnable() { if (Application.isPlaying) Apply(); }
        void OnDisable() => Restore();

        /// <summary>写しの設定を当てる（もう当てていれば何もしない）。</summary>
        public void Apply()
        {
            if (_on || seasideAsset == null) return;
            _orig = QualitySettings.renderPipeline; QualitySettings.renderPipeline = seasideAsset; _on = true;
        }

        /// <summary>元の設定に戻す。</summary>
        public void Restore()
        {
            if (!_on) return;
            if (QualitySettings.renderPipeline != _orig) QualitySettings.renderPipeline = _orig;
            _on = false;
        }
    }
}
