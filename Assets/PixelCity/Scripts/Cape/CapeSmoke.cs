using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2027-01-01（指示：Phase 4 段2 その4 煙）：煙突の煙 1本。煙突の口から、丸いかたまりが、1秒に rate 個ずつ生まれ、上がり、風下へ流れ、広がって、life 秒で消える。
    /// - ここでは、かたまりの場所・大きさ・濃さだけを、時刻から計算する（前のコマの答えは使わない。最初のコマから、出ている）。描くのは、滝の水けむりと同じシェーダー（CapeMist。色だけ違う材質）。
    /// - 風は、草木と同じ風（PixelWind）。向きも強さも、そのまま受ける。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer)), DefaultExecutionOrder(60)]
    public sealed class CapeSmoke : MonoBehaviour
    {
        /// <summary>かたまりの数（シェーダーの配列の大きさ）。</summary>
        public const int Count = 21;
        [Tooltip("煙突の口（世界の場所）")] public Vector3 mouth; public float unit = 0.421875f; [Tooltip("ずらす時間（秒。煙突ごとに違う形にする）")] public float phase;
        [Tooltip("1秒に生まれる数")] public float rate = 2.5f; [Tooltip("消えるまでの秒")] public float life = 6f; [Tooltip("上がる速さ（P/秒。始め・終わり）")] public Vector2 rise = new Vector2(0.44f, 0.20f); [Tooltip("上がる速さ（倍）")] public float up = 1f; [Tooltip("風で流れる速さ（P/秒）：いつもの分、風の強さに応じた分")] public Vector2 blow = new Vector2(0.10f, 0.20f); [Tooltip("大きさ（半径。P）：生まれた時、消える時")] public Vector2 size = new Vector2(0.125f, 0.34f); public float dense = 2.3f;
        readonly Vector4[] _puff = new Vector4[Count], _send = new Vector4[Count]; readonly float[] _amp = new float[Count]; MaterialPropertyBlock _b; Renderer _r; CapeSeaClock _clock; static readonly int PuffId = Shader.PropertyToID("_Puff"), AmpId = Shader.PropertyToID("_PuffA"), CenterId = Shader.PropertyToID("_MistC");
        /// <summary>今のかたまり（xyz＝世界の場所、w＝半径）と、濃さ。計るとき用。</summary>
        public Vector4[] Now => _puff; public float[] Amp => _amp;
        static float Hash(float k) { float s = Mathf.Sin(k * 12.9898f + 4.137f) * 43758.5453f; return s - Mathf.Floor(s); }
        /// <summary>生まれてから age 秒の間に、風で流れた長さ（P）。上がるほど、風をよく受ける。</summary>
        float Drift(float age, PixelWind w) { const int N = 6; float s = 0f, dt = age / N; for (int i = 0; i < N; i++) { float a = (i + 0.5f) * dt; s += (blow.x + (w != null ? blow.y * Mathf.Max(0f, w.Bend(mouth, age - a)) * w.Strength : 0f)) * Mathf.Clamp01(a / 1.2f + 0.15f); } return s * dt; }
        /// <summary>生まれてから age 秒の高さ（P）。だんだん、ゆっくりになる。</summary>
        float High(float age) => up * (rise.y * age + (rise.x - rise.y) * 1.8f * (1f - Mathf.Exp(-age / 1.8f)));

        public void Fill(float t)
        {
            t += phase; PixelWind.TryGet(out var w); var down = w != null ? w.Direction : new Vector3(0.94f, 0f, 0.342f); var side = Vector3.Cross(Vector3.up, down); int newest = Mathf.FloorToInt(t * rate); for (int i = 0; i < Count; i++)
            {
                int k = newest - i; float age = t - k / rate, a = age / life; if (a >= 1f || k < 0) { _puff[i] = new Vector4(mouth.x, -99f, mouth.z, 0.01f); _amp[i] = 0f; _send[i] = Vector4.zero; continue; }
                float h1 = Hash(k + 1f), h2 = Hash(k * 1.7f + 2f), h3 = Hash(k * 2.3f + 3f), wob = Mathf.Sin(age * 1.9f + h1 * 6.28f) * 0.05f * Mathf.Clamp01(age); var p = mouth + (down * (Drift(age, w) + wob * 0.6f) + side * ((h2 - 0.5f) * 0.10f * (0.4f + age * 0.35f) + wob) + Vector3.up * (High(age) * Mathf.Lerp(0.92f, 1.08f, h3))) * unit;
                _puff[i] = new Vector4(p.x, p.y, p.z, Mathf.Lerp(size.x, size.y, Mathf.Pow(a, 0.75f)) * Mathf.Lerp(0.85f, 1.15f, h1) * unit); _amp[i] = dense * Mathf.Clamp01(age / 0.35f) * Mathf.Pow(1f - a, 1.2f) * Mathf.Lerp(0.75f, 1.1f, h2); _send[i] = new Vector4(_amp[i], h2, h3, 0f);
            }
        }
        void OnEnable() { _r = GetComponent<Renderer>(); LateUpdate(); }
        void LateUpdate()
        {
            if (_clock == null) _clock = FindFirstObjectByType<CapeSeaClock>(); Fill(_clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : 14f); if (_r == null) _r = GetComponent<Renderer>(); _b ??= new MaterialPropertyBlock(); PixelWind.TryGet(out var w); var c = mouth + (w != null ? w.Direction : Vector3.right) * (0.8f * unit); /* 面のまん中は、少し風下 */ _b.SetVectorArray(PuffId, _puff); _b.SetVectorArray(AmpId, _send); _b.SetVector(CenterId, new Vector4(c.x, c.y, c.z, unit)); _r.SetPropertyBlock(_b);
        }
    }
}
