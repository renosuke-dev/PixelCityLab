using System.Collections.Generic;
using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-10 Blenderで車を作る試し 塊D：車輪を回す。
    /// 車（この物）が動いた分から、すべらないように車輪を回す：回る角度＝進んだ距離（前へ＋、後ろへ−）÷ 車輪の半径。止まれば止まり、後ろへ下がれば逆に回る。
    /// 前輪は、進む向きの変わり方（進んだ距離あたりの向きの変化）から、左右に向きを変える（自転車の模型：舵角＝atan(軸距 × 曲がり方)。最大 maxSteer 度、なめらかに追う）。
    /// 車を動かす側（街の暮らし、試験用の走らせ方）は、車の位置と向きを変えるだけでよい（この部品は、毎フレームの終わりに、変わった分を読む）。
    /// Prefab の作り：子「車輪_FL」など（軸の位置。前輪は、ここで向きを変える）の下に、回る物「Wheel_FL」など。
    /// </summary>
    [DisallowMultipleComponent]
    public class VehicleWheels : MonoBehaviour
    {
        public Transform[] spin = new Transform[0];   // 回る物（車軸＝ローカルの X）
        public Transform[] steer = new Transform[0];  // 向きを変える軸（前輪）
        public float radius = 0.075f;                 // 車輪の半径（Unity の単位。0.30m＝0.075）
        public float wheelbase = 0.65f;               // 前後の車軸の間（Unity の単位）
        public float maxSteer = 28f;                  // 前輪の向きの最大（度）
        public float steerResponse = 6f;              // 向きを追う速さ（大きいほど速い）
        public float jumpDistance = 2f;               // これより大きく動いたフレームは、置き直し（回さない）

        Vector3 _lastPos; float _lastYaw; bool _has;
        float _angle, _steer;
        public float SpinAngle => _angle;
        public float SteerAngle => _steer;

        /// <summary>子の名前から、回る物と向きを変える軸を集める。半径と軸距は、車輪のメッシュの大きさと位置から。</summary>
        public void Collect()
        {
            var sp = new List<Transform>(); var st = new List<Transform>();
            float r = 0f; float zMin = float.MaxValue, zMax = float.MinValue;
            foreach (Transform pivot in transform)
            {
                if (!pivot.name.StartsWith("車輪_")) continue;
                foreach (Transform w in pivot)
                {
                    if (!w.name.StartsWith("Wheel_")) continue;
                    sp.Add(w);
                    var mf = w.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) r = Mathf.Max(r, mf.sharedMesh.bounds.extents.y);
                }
                if (pivot.name.EndsWith("FL") || pivot.name.EndsWith("FR")) st.Add(pivot);
                zMin = Mathf.Min(zMin, pivot.localPosition.z); zMax = Mathf.Max(zMax, pivot.localPosition.z);
            }
            spin = sp.ToArray(); steer = st.ToArray();
            if (r > 0f) radius = r;
            if (zMax > zMin) wheelbase = zMax - zMin;
        }

        void OnEnable() { _has = false; }

        void LateUpdate()
        {
            var t = transform; var p = t.position; float yaw = t.eulerAngles.y;
            if (!_has) { _lastPos = p; _lastYaw = yaw; _has = true; return; }
            var d = p - _lastPos;
            if (d.magnitude < jumpDistance) Advance(Vector3.Dot(d, t.forward), Mathf.DeltaAngle(_lastYaw, yaw), Time.deltaTime);
            _lastPos = p; _lastYaw = yaw;
        }

        /// <summary>dist だけ進み（後ろへは負）、向きが dyawDeg 度変わった。</summary>
        public void Advance(float dist, float dyawDeg, float dt)
        {
            _angle = Mathf.Repeat(_angle + dist / Mathf.Max(1e-4f, radius) * Mathf.Rad2Deg, 360f);
            if (Mathf.Abs(dist) > 1e-5f)
            {
                float k = dyawDeg * Mathf.Deg2Rad / dist; // 進んだ距離あたりの向きの変化（曲がり方）
                float target = Mathf.Clamp(Mathf.Atan(wheelbase * k) * Mathf.Rad2Deg, -maxSteer, maxSteer);
                _steer = Mathf.Lerp(_steer, target, 1f - Mathf.Exp(-steerResponse * Mathf.Max(dt, 1e-3f)));
            }
            Apply();
        }

        /// <summary>角度を直接決める（撮影用）。</summary>
        public void Set(float spinDeg, float steerDeg) { _angle = spinDeg; _steer = steerDeg; Apply(); }

        void Apply()
        {
            foreach (var s in spin) if (s != null) s.localRotation = Quaternion.Euler(_angle, 0f, 0f);
            foreach (var s in steer) if (s != null) s.localRotation = Quaternion.Euler(0f, _steer, 0f);
        }
    }
}
