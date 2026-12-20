using System;
using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その6 放課後の練習の風景）：走る、仮の人物（走りのコマの板）を、走路の線に沿って動かす。
    /// - 板：町の人物と同じ PersonBillboard（縦の軸でカメラを向く・足もとが下端・光は P3・影を落とす）。絵は 4つの向き×frames コマ（前 0〜・後ろ frames〜・左向き 2frames〜・右向き 3frames〜）。
    ///   向き：この物の向き（transform.forward）＝走る向き。カメラから見た向きで、PersonBillboard が 4枚の 1つを選ぶ（正面 ±45° は前、135° より後ろは後ろ、ほかは横）。
    /// - 道すじ（単位はマス。1マス＝4m）：
    ///   周回（path 0）：中心 center・直線の半分 halfStraight の楕円の走路で、半径 loopR の線（基準の線）を、反時計回り（上から見て。南の直線を東へ）に回る。
    ///     along＝基準の線の上の、前後のずらし（m）、lateral＝基準の線から外への横のずらし（m）。曲走路では、外の人ほど長く走る（コマは自分の進んだ距離で送る）。
    ///   スプリント（path 1。2026-12-21 その7 で、ジョグの折り返しから直した）：北の直線（向こう正面）の、x0〜x1 の間を、半径 shuttleR の線の横 lateral で、片道ずつ走る。
    ///     止まった所から走り出す → accelM（m）で speed まで加速（加速は一定）→ speed で走る → decelM（m）で減速して止まる → 休む → 反対向きに、もう1本。
    ///     片道を走り始めてから次の片道を走り始めるまでを sprintHalf（秒）にそろえる（速さのちがう人も、いっしょに走り出す。速い人ほど長く休む）。休みのまん中で、向きを反対にする。
    ///     再生を始めたときは、東の端で休んでいて、sprintWait 秒あとに西へ走り出す。
    /// - コマ送り：自分の進んだ距離 ÷ strideM（1周期で進む距離。コマの絵の、地面に着いた足が後ろへ動く量から決めた）× frames。進む速さと足の動きが合う（速さを変えても、すべらない）。
    /// - 時刻：再生中は、再生を始めてからの時刻＋timeOffset。hold のときは holdTime（撮影・測定用）。編集中は previewTime。
    /// </summary>
    [ExecuteAlways]
    public class PracticeRunners : MonoBehaviour
    {
        [Serializable]
        public class Runner
        {
            public PersonBillboard board;
            [Tooltip("0：周回、1：スプリント（向こう正面を片道ずつ）")] public int path;
            [Tooltip("基準の線の上の前後のずらし（m。周回：前が +。スプリントでは使わない）")] public float along;
            [Tooltip("基準の線から外への、横のずらし（m）")] public float lateral;
            [Tooltip("走る速さ（m/秒。スプリントでは、いちばん速い所の速さ）")] public float speed = 5f;
            [Tooltip("コマの位相のずらし（0〜1）")] public float phase0;
        }

        const float U = 0.25f; // 1m ＝ 0.25マス

        [Header("走路（マス）")]
        public Vector2 center;
        public float halfStraight = 10.54875f;
        [Tooltip("足もとの高さ（走路の面）")] public float y;
        [Tooltip("周回の基準の線の半径")] public float loopR = 9.43f;
        [Tooltip("スプリントの基準の線の半径（北の直線の z＝center.y＋shuttleR）")] public float shuttleR = 10.0f;
        [Tooltip("スプリントの西の端・東の端の x（止まる所）")] public float shuttleX0, shuttleX1;
        [Header("スプリント（path 1）")]
        [Tooltip("止まった所から、いちばん速い所になるまでの距離（m）")] public float accelM = 9f;
        [Tooltip("いちばん速い所から、止まるまでの距離（m）")] public float decelM = 11f;
        [Tooltip("片道を走り始めてから、次の片道を走り始めるまでの時間（秒。走る時間＋休み。みんなで同じ）")] public float sprintHalf = 16.4f;
        [Tooltip("再生を始めたとき（時刻 0）、東の端で休んでいて、西へ走り出すまでの時間（秒）")] public float sprintWait = 2f;
        [Header("コマ")]
        [Tooltip("1周期（frames コマ）で進む距離（m）")] public float strideM = 3.42f;
        public int frames = 10;
        [Header("時刻")]
        public float timeOffset;
        public bool hold; public float holdTime;
        [Tooltip("編集中に見せる時刻（秒）")] public float previewTime;
        public Runner[] runners = new Runner[0];

        float _lastT = float.NaN;

        void OnEnable() { _lastT = float.NaN; Pose(CurrentTime); }
        void OnValidate() { _lastT = float.NaN; if (isActiveAndEnabled) Pose(CurrentTime); }
        void Update() { Pose(CurrentTime); }

        public float CurrentTime => hold ? holdTime : Application.isPlaying ? Time.timeSinceLevelLoad + timeOffset : previewTime;

        // ================= 周回の線 =================
        public float LoopLength(float r) => 4f * halfStraight + 2f * Mathf.PI * r;

        /// <summary>半径 r の線の、南の直線の西の端からの長さ s（マス）の点と、進む向き（xz）。反時計回り。</summary>
        public void LoopPoint(float r, float s, out Vector2 p, out Vector2 dir)
        {
            float S = 2f * halfStraight, L = LoopLength(r); s = Mathf.Repeat(s, L); var c = center; float h = halfStraight;
            if (s < S) { p = new Vector2(c.x - h + s, c.y - r); dir = new Vector2(1f, 0f); return; }
            s -= S; float arc = Mathf.PI * r;
            if (s < arc) { float a = -Mathf.PI * 0.5f + s / r; p = new Vector2(c.x + h + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r); dir = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)); return; }
            s -= arc;
            if (s < S) { p = new Vector2(c.x + h - s, c.y + r); dir = new Vector2(-1f, 0f); return; }
            s -= S; { float a = Mathf.PI * 0.5f + s / r; p = new Vector2(c.x - h + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r); dir = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)); }
        }

        /// <summary>基準の線の長さ s までに、曲走路で回った角度（ラジアン。周を重ねると 2π ずつ増える）。外へ d（マス）ずれた人の進んだ距離 ＝ s ＋ d × この角度。</summary>
        public float TurnedAngle(float r, float s)
        {
            float S = 2f * halfStraight, L = LoopLength(r), arc = Mathf.PI * r;
            float laps = Mathf.Floor(s / L), q = s - laps * L, a = laps * 2f * Mathf.PI;
            if (q > S) a += Mathf.Min(q - S, arc) / r;
            if (q > 2f * S + arc) a += Mathf.Min(q - 2f * S - arc, arc) / r;
            return a;
        }

        // ================= スプリント =================
        /// <summary>スプリントの片道の長さ（m。止まる所から止まる所まで）。</summary>
        public float SprintLength => (shuttleX1 - shuttleX0) / U;

        /// <summary>いちばん速い所の速さ vmax の人が、片道を走る時間（秒。加速・速い所・減速）。</summary>
        public float SprintLeg(float vmax)
        {
            float Ls = SprintLength, v = Mathf.Max(vmax, 0.01f), a = Mathf.Min(accelM, Ls * 0.5f), d = Mathf.Min(decelM, Ls - a);
            return 2f * a / v + (Ls - a - d) / v + 2f * d / v;
        }

        /// <summary>止まってから、次に走り出すまでの休み（秒）。</summary>
        public float SprintRest(float vmax) => Mathf.Max(sprintHalf, SprintLeg(vmax)) - SprintLeg(vmax);

        /// <summary>時刻 t の、スプリントの位置（西の端からの距離 m）と、向き（−1 西・+1 東）、進んだ距離（m。時刻 0 で 0）、今の速さ（m/秒）。</summary>
        public void SprintAt(float vmax, float t, out float pos, out float sign, out float dist, out float speedNow)
        {
            float Ls = SprintLength, v = Mathf.Max(vmax, 0.01f), a = Mathf.Min(accelM, Ls * 0.5f), d = Mathf.Min(decelM, Ls - a);
            float ta = 2f * a / v, tc = (Ls - a - d) / v, td = 2f * d / v, leg = ta + tc + td, half = Mathf.Max(sprintHalf, leg), cyc = 2f * half;
            // 時刻の起点：西へ走り出す時（q＝0）。時刻 0 は、東の端で休んでいて、走り出す sprintWait 秒前
            float tt = t + cyc - Mathf.Clamp(sprintWait, 0f, half - leg); float n = Mathf.Floor(tt / cyc); float q = tt - n * cyc;
            dist = n * 2f * Ls;
            bool second = false;
            if (q >= half) { q -= half; second = true; dist += Ls; }
            float x;
            if (q < ta) { x = 0.5f * v / ta * q * q; speedNow = v * q / ta; }
            else if (q < ta + tc) { x = a + v * (q - ta); speedNow = v; }
            else if (q < leg) { float r = leg - q; x = Ls - 0.5f * v / td * r * r; speedNow = v * r / td; }
            else { x = Ls; speedNow = 0f; }
            dist += x;
            // 西へ走る片道（1本目）：東の端から西へ。休み（leg〜half）は、前半は走ってきた向き、後半は次に走る向き
            bool turned = q >= leg + (half - leg) * 0.5f;
            if (!second) { pos = Ls - x; sign = turned ? 1f : -1f; }
            else { pos = x; sign = turned ? -1f : 1f; }
            dist -= 2f * Ls; // 時刻 0（東の端で休んでいる）で 0
        }

        // ================= 置く =================
        public void Pose(float t)
        {
            if (t == _lastT) return; _lastT = t;
            if (runners == null) return;
            foreach (var r in runners)
            {
                if (r == null || r.board == null) continue;
                Compute(r, t, out var p, out var dir, out var dist);
                var tr = r.board.transform;
                var wp = new Vector3(p.x, y, p.y); var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up);
                if (tr.position != wp || tr.rotation != rot) tr.SetPositionAndRotation(wp, rot);
                SetFrame(r.board, FrameAt(dist, r.phase0));
            }
        }

        /// <summary>時刻 t の、位置（xz。マス）・進む向き・進んだ距離（m）。物は動かさない（点検にも使う）。</summary>
        public void Compute(Runner r, float t, out Vector2 p, out Vector2 dir, out float dist)
        {
            if (r.path == 0)
            {
                float s = r.along * U + r.speed * U * t; // 基準の線の上の長さ（マス）
                LoopPoint(loopR, s, out p, out dir);
                var outN = new Vector2(dir.y, -dir.x); // 進む向きの右＝外
                p += outN * (r.lateral * U);
                dist = (s + r.lateral * U * TurnedAngle(loopR, s)) / U;
            }
            else
            {
                SprintAt(r.speed, t, out float pos, out float sign, out dist, out _);
                float z = center.y + shuttleR + r.lateral * U; // 北の直線：外＝北
                p = new Vector2(shuttleX0 + pos * U, z); dir = new Vector2(sign, 0f);
            }
        }

        public int FrameAt(float distM, float phase0)
        {
            float ph = distM / Mathf.Max(strideM, 0.01f) + phase0;
            return Mathf.Clamp(Mathf.FloorToInt((ph - Mathf.Floor(ph)) * frames), 0, frames - 1);
        }

        public void SetFrame(PersonBillboard pb, int f)
        {
            if (pb.cells != frames * 4) pb.cells = frames * 4;
            var idx = new Vector4(f, frames + f, 2 * frames + f, 3 * frames + f);
            if (pb.cellIndex != idx) pb.cellIndex = idx;
        }
    }
}
