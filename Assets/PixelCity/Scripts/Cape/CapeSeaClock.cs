using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-29（指示：Phase 4 段1 その3a 海の見せ方）：岬の海の時計と、海 A・B の切り替え。シーンに1つ置く。
    /// シェーダー（Shaders/CapeSea）へ、2つの値を渡す：_CapeSeaTime（秒）、_CapeSeaB（0＝海 A 段がはっきり分かれる、1＝海 B 段の境を網点でつなぐ）。
    /// 再生していないとき（編集中）は、決まった時刻（still）で止まる。撮るときは、Hold に時刻を入れると、その時刻で止まる。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CapeSeaClock : MonoBehaviour
    {
        [Tooltip("海の時間の進む速さ（倍）。0で止まる")][Min(0f)] public float speed = 1f;
        [Tooltip("再生していないときに見せる時刻（秒）")] public float still = 14f;
        [Tooltip("海 B（段の境を網点でつなぐ）にする。OFF は海 A（段がはっきり分かれる）")] public bool seaB;

        /// <summary>今の時刻（秒）。</summary>
        public float Now { get; private set; }
        /// <summary>0以上なら、その時刻で止める（撮影・計測用）。</summary>
        public float Hold { get; set; } = -1f;

        static readonly int TimeId = Shader.PropertyToID("_CapeSeaTime"), BId = Shader.PropertyToID("_CapeSeaB");

        void OnEnable() { Now = still; Push(); }
        void Update() { Now = Hold >= 0f ? Hold : Application.isPlaying ? Now + Time.deltaTime * speed : still; Push(); }
        void OnValidate() { if (isActiveAndEnabled) Push(); }
        /// <summary>値を、すぐにシェーダーへ渡す。</summary>
        public void Push() { Shader.SetGlobalFloat(TimeId, Hold >= 0f ? Hold : Now); Shader.SetGlobalFloat(BId, seaB ? 1f : 0f); }
    }
}
