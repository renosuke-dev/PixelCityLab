using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-28（指示：Phase 4 段1 その1f A カメラの直し2）：3人称のカメラの、向き・見下ろし・人物の大きさ。人物に対して、いつも同じ位置にある。カメラは、自分からは動かない。
    /// - 向き：Q・E を押している間だけ回る（どの向きでも、止めない）。横へ進むときは、ゆっくり後ろへ回りこむ（最初の版〔その1b〕と同じ式）。
    /// - 見下ろし：1つの値で固定。本人がキーで変えたときだけ、PitchTime の間に、なめらかに変わり、そのまま止まる。
    /// - 人物の大きさ（画素）：ホイールで決めた値のまま。
    /// - 人物が物に隠れても、何もしない（その1e の、前もって作った表と、よける動きは、なくした。前の作りは、コミット ee49756f）。
    /// </summary>
    public sealed class CapeCamera
    {
        /// <summary>見下ろしの、いちばん浅い角度・深い角度、キー1回で変わる角度、変わる時間（秒）。</summary>
        public const float PitchMin = 15f, PitchMax = 60f, PitchStep = 5f, PitchTime = 0.3f;
        /// <summary>Q・E をはなしてから、後ろへの回りこみを始めるまでの時間（秒）と、Q・E の動き始め・止まり方（度/秒²）。</summary>
        const float HandTime = 1.2f, HandAccel = 900f;

        public float manualTurn = 110f, followTurn = 40f;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>キーで決めた見下ろし（変わっている途中は、その行き先）。</summary>
        public float WantPitch { get; private set; }
        /// <summary>人物の大きさ（縦 720 の画面での画素）。</summary>
        public float Size { get; private set; }

        float _yawVel, _yawAcc, _sizeVel, _hand, _from, _t = 1f;

        /// <summary>すぐに付ける（始まり、R、C）。見下ろしは、今の値のまま。</summary>
        public void Snap(float yaw, float size) { Yaw = Mathf.Repeat(yaw, 360f); Size = size; Pitch = WantPitch; _t = 1f; _yawVel = _yawAcc = _sizeVel = _hand = 0; }

        /// <summary>見下ろしを決める。now＝true は、すぐに。false は、PitchTime の間に、なめらかに。</summary>
        public void SetPitch(float p, bool now) { WantPitch = Mathf.Clamp(p, PitchMin, PitchMax); _from = Pitch; _t = 0; if (now) { _t = 1f; Pitch = WantPitch; } }

        /// <summary>1コマ進める。heading＝人物の向き、moving＝歩いているか、turn＝Q・E（−1・0・1）、size＝ホイールで決めた大きさ。</summary>
        public void Tick(float dt, float heading, bool moving, float turn, float size)
        {
            if (dt <= 0) return;
            _hand = turn != 0 ? HandTime : Mathf.Max(0, _hand - dt);
            if (_hand > 0) { _yawVel = Mathf.MoveTowards(_yawVel, turn * manualTurn, HandAccel * dt); _yawAcc = 0; }
            else
            {
                // 後ろへの回りこみ。カメラへ向かって来るときは、回りこまない
                float d = Mathf.DeltaAngle(Yaw, heading), want = moving ? Mathf.Sin(d * Mathf.Deg2Rad) * followTurn * Mathf.InverseLerp(150f, 120f, Mathf.Abs(d)) : 0f;
                _yawVel = Mathf.SmoothDamp(_yawVel, want, ref _yawAcc, 0.25f, Mathf.Infinity, dt);
            }
            Yaw = Mathf.Repeat(Yaw + _yawVel * dt, 360f);
            if (_t < 1f) { _t = Mathf.Min(1f, _t + dt / PitchTime); Pitch = _t < 1f ? Mathf.Lerp(_from, WantPitch, Mathf.SmoothStep(0f, 1f, _t)) : WantPitch; }
            Size = Mathf.Abs(Size - size) < 0.05f ? size : Mathf.SmoothDamp(Size, size, ref _sizeVel, 0.3f, Mathf.Infinity, dt);
        }
    }
}
