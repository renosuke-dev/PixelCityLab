using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-27（指示：Phase 4 段1 その1e 3人称視点のカメラの直し）：3人称のカメラの動き。操作する人物の全身が、いつも見えるように、向き・見下ろし・人物の大きさを動かす。
    /// - 物理の当たりは使わない。約1秒先までの人物の場所（path）で、カメラの表（CapeCameraMap）を読み、さえぎられる前に動き始める。
    /// - 大きさ（画素）は、ホイールで決めた値のまま。さえぎられても、寄らない。
    /// - 見下ろし：先の場所で要る角度に間に合うように、先に上げる。空いたら、ゆっくり戻す。
    /// - 向き：ふだんは、Q・E と、後ろへのゆっくりした回りこみ。このままでは見えない所が近いときだけ、15°ごとの向きを比べて、いちばん楽な向き（回る量・上げる量・後ろからのずれが小さい向き）へ回る。
    /// - Q・E で回す先に、45°より広い、見えない向きがあれば、その手前で止まる（崖の中や、高い段の縁の上へは回せない）。
    /// </summary>
    public sealed class CapeCamera
    {
        /// <summary>先を読む回数と、その間かく（秒）。</summary>
        public const int Steps = 12; public const float StepTime = 0.1f;
        // 速さ（度/秒、度/秒²）。RiseSpeed は、見下ろしが間に合うかの見積もり、Early は、先の角度に向けて、早めに上げ始める度合い
        const float RiseSpeed = 70f, Early = 30f, SoftAccel = 260f, HandAccel = 900f, Margin = 2f;
        // 向きを比べるときの重み：隠れる、間に合わない、上げる、回る（90°あたり）、後ろからずれる、今の行き先を続ける
        const float HideCost = 6f, LateCost = 4f, RaiseCost = 0.6f, TurnCost = 0.5f, BehindCost = 0.5f, Keep = 0.15f, Enough = 0.3f;

        public float basePitch = 25f, topPitch = 60f, manualTurn = 110f, followTurn = 40f, swingTurn = 90f;
        /// <summary>人物の、今の場所と、StepTime ごとの先の場所（Tick の前に入れる）。</summary>
        public readonly Vector2[] path = new Vector2[Steps + 1];

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>人物の大きさ（縦 720 の画面での画素）。</summary>
        public float Size { get; private set; }
        /// <summary>見えない向きをよけて、自動で回っているか。</summary>
        public bool Swinging { get; private set; }

        float _yawVel, _pitchVel, _sizeVel, _hand, _goal, _room; readonly float[] _need = new float[Steps + 1], _best = new float[Steps + 1];

        /// <summary>すぐに付ける（始まり、R、C）。向きは yaw のまま、見下ろしだけを合わせる。60° まで上げても見えないときだけ、見える、近い向きにする。</summary>
        public void Snap(CapeCameraMap m, float yaw, float size)
        {
            float best = 99f; for (int i = 0; i <= 24; i++)
            {
                float a = yaw + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 15f; m.Look(path[0], a, size, out float n, out float h); float c = HideCost * h + TurnCost * Mathf.Abs(Mathf.DeltaAngle(yaw, a)) / 90f;
                if (c < best - 0.001f) { best = c; Yaw = Mathf.Repeat(a, 360f); Pitch = Goal(n); }
            }
            Size = size; _yawVel = _pitchVel = _sizeVel = _hand = 0; Swinging = false;
        }

        /// <summary>1コマ進める。heading＝人物の向き、moving＝歩いているか、turn＝Q・E（−1・0・1）、size＝ホイールで決めた大きさ。</summary>
        public void Tick(CapeCameraMap m, float dt, float heading, bool moving, float turn, float size)
        {
            if (dt <= 0) return;
            _hand = turn != 0 ? 1.2f : Mathf.Max(0, _hand - dt); _room = turn != 0 ? Room(m, turn, size) : 999f;

            // 向き：このまま（Q・E、ゆっくりした回りこみ）と、ほかの向きへ回るのとを、先の 1.2秒で比べる
            float stay = Ahead(m, heading, moving, turn, null, size), best = stay; float? goal = null; System.Array.Copy(_need, _best, _need.Length);
            void Try(float a, float extra) { float c = Ahead(m, heading, moving, 0, a, size) + TurnCost * Mathf.Abs(Mathf.DeltaAngle(Yaw, a)) / 90f + extra; if (c < best) { best = c; goal = a; System.Array.Copy(_need, _best, _need.Length); } }
            if (turn == 0)
            {
                if (Swinging) Try(_goal, -Keep);
                if (stay > Enough) { float keep = goal.HasValue ? Keep : 0f; for (int i = -11; i <= 12; i++) if (i != 0) Try(Yaw + i * 15f, keep); }
            }
            Swinging = goal.HasValue && Mathf.Abs(Mathf.DeltaAngle(Yaw, goal.Value)) > 2f; if (Swinging) _goal = Mathf.Repeat(goal.Value, 360f);
            _yawVel = Mathf.MoveTowards(_yawVel, Rate(Yaw, heading, moving, turn, Swinging ? _goal : (float?)null), (_hand > 0 ? HandAccel : SoftAccel) * dt); Yaw = Mathf.Repeat(Yaw + _yawVel * dt, 360f);

            // 見下ろし：先の場所ほど、上げ始めを待つ
            float want = basePitch; for (int j = 0; j <= Steps; j++) want = Mathf.Max(want, Goal(_best[j]) - Early * Mathf.Max(0, j * StepTime - 0.3f));
            Pitch = Mathf.Clamp(Mathf.SmoothDamp(Pitch, want, ref _pitchVel, want > Pitch ? 0.22f : 0.6f, Mathf.Infinity, dt), basePitch, topPitch);
            Size = Mathf.SmoothDamp(Size, size, ref _sizeVel, 0.3f, Mathf.Infinity, dt);
        }

        float Goal(float need) => Mathf.Min(topPitch, need > basePitch + 0.5f ? need + Margin : basePitch);
        float Raise(float need) => Mathf.Pow(Mathf.Clamp01((need - basePitch) / (topPitch - basePitch)), 1.5f);

        /// <summary>この回り方で、先の 1.2秒を進んだときの、つらさ（小さいほどよい）。その間に要る見下ろしの角度を、_need に入れる。立っているときと、Q・E のあと 1.2秒は、見下ろしを上げるだけですむなら、回らない。</summary>
        float Ahead(CapeCameraMap m, float heading, bool moving, float turn, float? goal, float size)
        {
            float y = Yaw, v = _yawVel, sum = 0, all = 0, raise = moving && _hand <= 0 ? RaiseCost : 0f;
            for (int j = 0; j <= Steps; j++)
            {
                m.Look(path[j], y, size, out float n, out float h); _need[j] = n; float t = j * StepTime, w = 1f - 0.4f * j / Steps, reach = Mathf.Min(topPitch, Pitch + RiseSpeed * t);
                sum += w * (HideCost * h + LateCost * Mathf.Clamp01((n - 1f - reach) / 10f) + raise * Raise(n)); all += w;
                v = Mathf.MoveTowards(v, Rate(y, heading, moving, turn, goal), (_hand > 0 ? HandAccel : SoftAccel) * StepTime); y += v * StepTime;
            }
            return sum / all + (moving ? BehindCost * (1f - Mathf.Cos(Mathf.DeltaAngle(y, heading) * Mathf.Deg2Rad)) * 0.5f : 0f);
        }

        /// <summary>向き y のときに、回る速さ（度/秒）：Q・E、よけて回る行き先、または、横へ進むときの、後ろへのゆっくりした回りこみ（カメラへ向かって来るときは、回りこまない）。</summary>
        float Rate(float y, float heading, bool moving, float turn, float? goal)
        {
            if (turn != 0) return turn * Mathf.Min(manualTurn, 4f * Mathf.Max(0, _room - Mathf.Abs(Mathf.DeltaAngle(Yaw, y))));
            if (goal.HasValue) return Mathf.Clamp(Mathf.DeltaAngle(y, goal.Value) * 4f, -swingTurn, swingTurn);
            if (_hand > 0 || !moving) return 0; float d = Mathf.DeltaAngle(y, heading); return Mathf.Sin(d * Mathf.Deg2Rad) * followTurn * Mathf.InverseLerp(150f, 120f, Mathf.Abs(d));
        }

        /// <summary>Q・E で回せる角度。回す先の 60° の中に、45°より広い、見えない向きがなければ 999。</summary>
        float Room(CapeCameraMap m, float dir, float size)
        {
            bool Shut(float a) { m.Look(path[0], Yaw + dir * a, size, out _, out float h); return h > 0.2f; }
            if (Shut(0)) return 999f; for (float a = 5f; a <= 60f; a += 5f) if (Shut(a)) { float e = a; while (e < a + 50f && Shut(e)) e += 5f; return e - a > 45f ? a - 5f : 999f; }
            return 999f;
        }
    }
}
