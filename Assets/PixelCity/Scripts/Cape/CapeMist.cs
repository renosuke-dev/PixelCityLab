using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3d 滝の直し）：滝つぼの水けむり。もやの小さいかたまりを、いくつも生み、上げ、広げ、風で流し、うすくして消す。
    /// - ここでは、かたまりの場所・大きさ・濃さだけを、時刻から計算する（前のコマの答えは使わない。同じ時刻と同じ風なら、いつも同じ）。描くのは Shaders/CapeMist。
    /// - ふくらみ：Swells 組が、ずれた時刻に、次々に生まれる。1組は Puffs 個のかたまり。別に、根元と、滝の下の 3分の1 にまとわる、うすいかたまりが Still 個。
    /// - 風：岬の風（PixelWind）。生まれてから今までの、風の強さを足し合わせた分だけ、風下へ動く。突風のときは、大きく動く。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer)), DefaultExecutionOrder(60)]
    public sealed class CapeMist : MonoBehaviour
    {
        public const int Swells = 5, Puffs = 3, Still = 6, Count = Swells * Puffs + Still;
        [Tooltip("落ちる所（世界の場所。海の面）")] public Vector3 land; public Vector3 along = Vector3.right, outward = Vector3.back; [Tooltip("1P の長さ（マス）")] public float unit = 0.421875f;
        [Header("かたまり（長さは P）")] [Tooltip("消えるまでの秒（短い・長い）")] public Vector2 life = new Vector2(2.6f, 4.0f); [Tooltip("上がる速さ（1秒に。遅い・速い）")] public Vector2 rise = new Vector2(0.34f, 0.58f); [Tooltip("大きさ（半径）：生まれた時、消える時")] public Vector2 size = new Vector2(0.20f, 0.50f); [Tooltip("外へ広がる速さ")] public float spread = 0.17f;
        [Tooltip("風で流れる速さ：いつもの分、風の強さに応じた分（1秒に）")] public Vector2 blow = new Vector2(0.05f, 0.24f); [Tooltip("濃さ：ふくらみ、根元、滝の下のまわり")] public Vector3 dense = new Vector3(1.9f, 2.4f, 1.15f);

        readonly Vector4[] _puff = new Vector4[Count]; readonly float[] _amp = new float[Count]; readonly Vector2[] _seed = new Vector2[Count]; readonly Vector4[] _send = new Vector4[Count]; MaterialPropertyBlock _b; Renderer _r; CapeSeaClock _clock;
        static readonly int PuffId = Shader.PropertyToID("_Puff"), AmpId = Shader.PropertyToID("_PuffA"), CenterId = Shader.PropertyToID("_MistC");
        /// <summary>今のかたまり（xyz＝世界の場所、w＝半径）と、濃さ。計るとき用。</summary>
        public Vector4[] Now => _puff; public float[] Amp => _amp;
        static float Hash(float k) { float s = Mathf.Sin(k * 12.9898f + 4.137f) * 43758.5453f; return s - Mathf.Floor(s); }

        /// <summary>生まれてから age 秒の間に、風で流れた長さ（P）。</summary>
        float Drift(float age, PixelWind w) { if (w == null || age <= 0f) return blow.x * Mathf.Max(0f, age); const int N = 6; float s = 0f, dt = age / N; for (int i = 0; i < N; i++) s += blow.x + blow.y * Mathf.Max(0f, w.Bend(land, age - (i + 0.5f) * dt)) * w.Strength * Mathf.Clamp01(((i + 0.5f) * dt + 0.3f) / 1.2f); return s * dt; }

        public void Fill(float t)
        {
            PixelWind.TryGet(out var w); var down = w != null ? w.Direction : new Vector3(0.94f, 0f, 0.342f); int n = 0; for (int j = 0; j < Swells; j++)
            {
                float lf = Mathf.Lerp(life.x, life.y, Hash(j * 3.7f + 1f)), at = t / lf + j / (float)Swells + 0.13f * Hash(j + 9f), k = Mathf.Floor(at), age = (at - k) * lf, drift = Drift(age, w); for (int i = 0; i < Puffs; i++)
                {
                    float q = j * 17f + i * 5f + k * 3f, h1 = Hash(q + 1f), h2 = Hash(q + 2f), h3 = Hash(q + 3f), h4 = Hash(q + 4f), a = age / lf; float x = (h1 - 0.5f) * 1.0f, z = (h2 - 0.35f) * 0.42f, up = Mathf.Lerp(rise.x, rise.y, h3), y = 0.06f + up * age * (1f - 0.16f * a), go = spread * age * (0.6f + 0.8f * h4); var p = land + (along * (x + Mathf.Sign(x) * go * Mathf.Min(1f, Mathf.Abs(x) * 3f)) + outward * (z + go * (h2 - 0.3f)) + Vector3.up * y + down * drift) * unit;
                    float r = Mathf.Lerp(size.x, size.y, Mathf.Pow(a, 0.8f)) * Mathf.Lerp(0.8f, 1.15f, h4); _puff[n] = new Vector4(p.x, p.y, p.z, r * unit); _seed[n] = new Vector2(h2, h3); _amp[n++] = dense.x * Mathf.SmoothStep(0f, 1f, age / 0.3f) * Mathf.Pow(1f - a, 1.35f) * Mathf.Lerp(0.75f, 1.1f, h1);
                }
            }
            for (int i = 0; i < Still; i++) { bool low = i < 4; float h = Hash(i * 2.3f + 5f), s = Mathf.Sin(t * (0.9f + 0.35f * i) + i * 1.9f); var p = low ? along * ((i - 1.5f) * 0.40f + 0.03f * s) + outward * (0.10f * (i % 2 * 2 - 1) + 0.05f) + Vector3.up * (0.13f + 0.03f * s) : along * (0.05f * s) - outward * 0.05f + Vector3.up * (i == 4 ? 0.45f : 0.85f); p = land + p * unit; _puff[n] = new Vector4(p.x, p.y, p.z, (low ? 0.31f + 0.03f * s : 0.34f) * unit); _seed[n] = new Vector2(h + 0.02f * t, h * 3.3f - 0.05f * t); _amp[n++] = (low ? dense.y : dense.z * (i == 4 ? 1f : 0.6f)) * (0.85f + 0.2f * s * h); }
        }
        void OnEnable() { _r = GetComponent<Renderer>(); LateUpdate(); }
        void LateUpdate()
        {
            if (_clock == null) _clock = FindFirstObjectByType<CapeSeaClock>(); Fill(_clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : 14f); if (_r == null) _r = GetComponent<Renderer>(); _b ??= new MaterialPropertyBlock(); for (int i = 0; i < Count; i++) _send[i] = new Vector4(_amp[i], _seed[i].x, _seed[i].y, 0); _b.SetVectorArray(PuffId, _puff); _b.SetVectorArray(AmpId, _send); _b.SetVector(CenterId, new Vector4(land.x, land.y, land.z, unit)); _r.SetPropertyBlock(_b);
        }
    }
}
