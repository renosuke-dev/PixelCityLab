using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-09 空気感 塊A-2：空中の粒（標準の Particle System）。候補 P0（なし）・P1（少ない）・P2（多い）。
    /// - 夕方（日の入りの前後。★15:30〜18:00）：低い太陽の光を受けて光る細かい粒が、カメラが見ている所のまわりの箱の中を、ゆっくり漂う。色は太陽の光の色。
    /// - 夜（街灯が点いている間）：箱の中の、光源（街灯・設備の光）の近くにだけ、少し。色は街灯の光の色。
    /// - 朝・昼：なし（★）。俯瞰（L1。見ている地面の点まで 30マスより遠い）では出さない。
    /// - 粒は、絵の 1〜2ドット（1/128〜1/64マス）の四角（Point の白い 2×2 の絵。ぼかした丸にしない）。
    /// - ボケのある位置で、手前の粒が大きくぼけて画面をふさがないよう、カメラから 2.5マスより近い所には出さない。
    /// - 同じ種（seed）で、同じ出方になる。編集中の撮影は Prewarm と Step で時間を進める（再生中は Update が進める）。
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class AirMotes : MonoBehaviour
    {
        public enum Level { P0 = 0, P1 = 1, P2 = 2 }
        public Level level = Level.P1;
        [Tooltip("夕方の1秒あたりの粒（P1、P2）")] public Vector2 eveningRate = new Vector2(25f, 80f);
        [Tooltip("夜の、光源1つあたりの1秒あたりの粒（P1、P2）")] public Vector2 nightRate = new Vector2(0.6f, 1.8f);
        [Tooltip("見ている地面の点のまわりの箱（横・高さ・奥行きの半分）")] public Vector3 box = new Vector3(7f, 2.2f, 7f);
        public float lifetime = 9f, nearCut = 2.5f, l1Distance = 30f;
        public uint seed = 20261209;
        public Light sun;
        public Transform[] nightAnchors = new Transform[0];
        public Color lampColor = new Color(1f, 0.82f, 0.55f);

        ParticleSystem _ps; System.Random _rng; float _acc;
        readonly List<Vector3> _near = new List<Vector3>();

        void OnEnable() => ResetSeed();

        public void ResetSeed()
        {
            _ps = GetComponent<ParticleSystem>(); _rng = new System.Random((int)seed); _acc = 0f;
            if (_ps != null) _ps.Clear();
        }

        float Rand() => (float)_rng.NextDouble();

        void Update()
        {
            if (!Application.isPlaying) return;
            var cam = Camera.main; if (cam == null) return;
            Step(cam.transform.position, cam.transform.forward, Time.deltaTime, false);
        }

        /// <summary>編集中の撮影：種を戻し、seconds 秒ぶん、dt ごとに進める。</summary>
        public void Prewarm(Vector3 camPos, Vector3 camForward, float seconds, float dt = 1f / 30f)
        {
            ResetSeed();
            for (float t = 0f; t < seconds; t += dt) Step(camPos, camForward, dt, true);
        }

        /// <summary>粒を dt 秒ぶん出す。simulate のとき、Particle System も dt 秒進める（編集中）。</summary>
        public void Step(Vector3 camPos, Vector3 camForward, float dt, bool simulate)
        {
            if (_ps == null) _ps = GetComponent<ParticleSystem>();
            if (_rng == null) ResetSeed();
            if (level == Level.P0) { if (_ps.particleCount > 0) _ps.Clear(); return; }
            float g = camForward.y > -0.05f ? 8f : Mathf.Clamp(camPos.y / -camForward.y, 2f, 500f);
            if (g > l1Distance) { if (_ps.particleCount > 0) _ps.Clear(); return; }
            var focus = camPos + camForward * g;
            float hour = TownClock.Hour();
            TownSun.Position(hour, out _, out float alt);
            float lamps = TownSun.At(hour).lamps;
            bool evening = hour >= 15.5f && hour <= 18f; // ★夕方＝15:30〜18:00（日の入り 17:10 ごろの前後。撮影の夕方 16:30 を含む）
            int li = level == Level.P1 ? 0 : 1;
            if (evening)
            {
                Color col = new Color(1f, 0.8f, 0.6f);
                if (sun != null) { col = sun.color * Mathf.Clamp01(sun.intensity); if (sun.useColorTemperature) col *= Mathf.CorrelatedColorTemperatureToRGB(sun.colorTemperature); }
                Emit(eveningRate[li] * dt, () => focus + new Vector3((Rand() * 2f - 1f) * box.x, Rand() * box.y * 2f - 0.2f, (Rand() * 2f - 1f) * box.z), col, camPos);
            }
            else if (lamps > 0.05f && nightAnchors.Length > 0)
            {
                _near.Clear();
                foreach (var a in nightAnchors) if (a != null && Mathf.Abs(a.position.x - focus.x) < box.x && Mathf.Abs(a.position.z - focus.z) < box.z) _near.Add(a.position);
                if (_near.Count > 0)
                    Emit(nightRate[li] * _near.Count * dt * lamps, () => { var p = _near[_rng.Next(_near.Count)]; return p + new Vector3((Rand() * 2f - 1f) * 0.8f, (Rand() * 2f - 1f) * 0.6f, (Rand() * 2f - 1f) * 0.8f); }, lampColor, camPos);
            }
            if (simulate) _ps.Simulate(dt, true, false, false);
        }

        void Emit(float amount, System.Func<Vector3> pos, Color col, Vector3 camPos)
        {
            _acc += amount;
            var ep = new ParticleSystem.EmitParams();
            while (_acc >= 1f)
            {
                _acc -= 1f;
                var p = pos();
                var v = new Vector3((Rand() - 0.5f) * 0.06f, (Rand() - 0.3f) * 0.03f, (Rand() - 0.5f) * 0.06f);
                float life = lifetime * (0.7f + 0.6f * Rand()), size = (Rand() < 0.6f ? 1f : 2f) / 128f;
                if (Vector3.Distance(p, camPos) < nearCut) continue;
                ep.position = p; ep.velocity = v; ep.startLifetime = life; ep.startSize = size;
                ep.startColor = new Color(col.r, col.g, col.b, 0.85f);
                _ps.Emit(ep, 1);
            }
        }
    }
}
