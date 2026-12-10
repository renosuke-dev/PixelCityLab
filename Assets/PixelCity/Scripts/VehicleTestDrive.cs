using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-10 Blenderで車を作る試し 塊D：試験用のシーンで、車を1台、道に沿って走らせ、止まらせる（街の暮らしの交通は使わない。★）。
    /// 道の線（points、y は無視）に沿って：走り出し → 一定の速さ（途中で車線を1つ移る＝前輪の向きが変わる）→ 止まる（waitStop 秒）
    /// → ゆっくり後ろへ下がる（backDistance）→ 止まる（waitBack 秒）→ 始めへ置き直して、くり返す。
    /// 位置は時刻から決まる（Pose）。車輪は VehicleWheels が、動いた分から回す。
    /// </summary>
    public class VehicleTestDrive : MonoBehaviour
    {
        public Vector3[] points = new Vector3[0];   // 道の線（世界の座標。始め → 終わり）
        public float laneShift = 0.0f;              // 途中で移る横の幅（左が＋。Unity の単位）
        public float shiftStart = 0.35f, shiftEnd = 0.6f; // 車線を移る区間（道の線の長さの割合）
        public float speed = 2.0f;                  // 一定の速さ（単位/秒。2.0 ≒ 時速29km）
        public float accel = 1.2f, decel = 1.6f;    // 加速・減速（単位/秒²）
        public float waitStop = 2.0f, backDistance = 1.2f, backSpeed = 0.5f, waitBack = 1.5f;

        float _t;
        void OnEnable() { _t = 0f; }

        void Update()
        {
            _t += Time.deltaTime;
            Pose(_t, out var p, out var r);
            transform.SetPositionAndRotation(p, r);
        }

        public float Length
        {
            get { float L = 0f; for (int i = 1; i < points.Length; i++) L += Flat(points[i] - points[i - 1]).magnitude; return L; }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>1周の時間と、時刻 t の、道の線の上の距離 s。</summary>
        public float Distance(float t, out float period)
        {
            float L = Length;
            float tAcc = speed / accel, dAcc = 0.5f * accel * tAcc * tAcc;
            float tDec = speed / decel, dDec = 0.5f * decel * tDec * tDec;
            float dCruise = Mathf.Max(0f, L - dAcc - dDec), tCruise = dCruise / speed;
            float tFwd = tAcc + tCruise + tDec;
            float tBack = backDistance / backSpeed + 1.0f; // 後ろへ：0.5 秒で加速、0.5 秒で減速を足す
            period = tFwd + waitStop + tBack + waitBack;
            t = Mathf.Repeat(t, period);
            if (t < tAcc) return 0.5f * accel * t * t;
            if (t < tAcc + tCruise) return dAcc + speed * (t - tAcc);
            if (t < tFwd) { float u = t - tAcc - tCruise; return dAcc + dCruise + speed * u - 0.5f * decel * u * u; }
            float sEnd = dAcc + dCruise + dDec;
            if (t < tFwd + waitStop) return sEnd;
            float tb = t - tFwd - waitStop;
            if (tb < tBack)
            {
                // 速さを、0.5 秒で上げ、0.5 秒で下げる台形
                float vb = backSpeed, ta = 0.5f, run = tBack - 2f * ta;
                float d = tb < ta ? 0.5f * vb / ta * tb * tb
                        : tb < ta + run ? 0.5f * vb * ta + vb * (tb - ta)
                        : 0.5f * vb * ta + vb * run + vb * (tb - ta - run) - 0.5f * vb / ta * (tb - ta - run) * (tb - ta - run);
                return sEnd - d;
            }
            return sEnd - backDistance;
        }

        /// <summary>時刻 t の位置と向き（道の線の上の位置に、車線の移りを足す。向きは、少し先の点を向く）。</summary>
        public void Pose(float t, out Vector3 pos, out Quaternion rot)
        {
            float s = Distance(t, out _);
            pos = At(s); var ahead = At(s + 0.25f); var behind = At(s - 0.25f);
            var dir = Flat(ahead - behind);
            rot = dir.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : transform.rotation;
        }

        public Vector3 At(float s)
        {
            if (points.Length < 2) return transform.position;
            float L = Length; float sc = Mathf.Clamp(s, 0f, L);
            float acc = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                var a = points[i - 1]; var b = points[i]; float seg = Flat(b - a).magnitude;
                if (acc + seg >= sc || i == points.Length - 1)
                {
                    float u = seg > 1e-6f ? (sc - acc) / seg : 0f;
                    var p = Vector3.Lerp(a, b, u);
                    var d = Flat(b - a).normalized; var left = new Vector3(-d.z, 0f, d.x);
                    // 車線を移る（なめらかな S 字）。s が範囲の外へ出ても、移った分は保つ
                    float k = Mathf.InverseLerp(shiftStart * L, shiftEnd * L, s);
                    k = k * k * (3f - 2f * k);
                    p += left * laneShift * k;
                    // 範囲の外（後ろへ下がるとき、始めより前など）は、線をのばす
                    if (s < 0f) p += Flat(points[1] - points[0]).normalized * s;
                    if (s > L) p += d * (s - L);
                    p.y = 0f;
                    return p;
                }
                acc += seg;
            }
            return points[points.Length - 1];
        }
    }
}
