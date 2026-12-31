using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-31（指示：Phase 4 段2 その1b）：岬の、固定アングルのズームとパン。CapeWalker が使う（岬のシーンと、その写しの試し用のシーンだけ）。
    /// - カメラの向き・見下ろし・画角は、変えない。ズーム＝見ている向きに沿って、前へ進む（In。0 が基準）。パン＝画面の右・上へ、平行に動く（Pan。0 が基準）。
    /// - 寄せる限り：画面のまん中の地面に立つ人が、縦 720 の画面で NearPx 画素になる所まで。そのほか、灯台の頭など、手前の物が Close より近くなる所へは、行かない（パンの途中でも、その分だけ、カメラが引く）。
    /// - 動く限り：台の外（海の絵だけの所）が、画面の端に、細くしか写らない範囲（Fit）。
    /// - 地面の奥行きは、崖・地面・建物の形から、カメラの向きに見た表（0.1マスごと）を、始めの1回だけ作って調べる。物理の仕組みは使わない。
    /// - 基準へ戻り切ったら、カメラの場所は、基準の値そのもの（計算の端数が残らない）。
    /// </summary>
    public sealed class CapeZoom
    {
        /// <summary>いちばん寄せたときの人の高さ（縦 720 の画面での画素）、ホイール1目盛りで距離が変わる割合、手前の物に近づける限り（マス）、動きのなめらかさ（秒）。</summary>
        public const float NearPx = 100f, Notch = 0.14f, Close = 2.0f, Ease = 0.10f;
        /// <summary>基準の位置で、台の左右の縁・手前の縁・奥の縁が、カメラからどれだけ先か（マス）と、画面の半分に対して、どこに見えるか。台の縁より外を、画面の半分の (1−Out) まで見せる。</summary>
        const float SideZ = 15.2f, SideAt = 0.965f, LowZ = 13.9f, LowAt = 0.93f, OutX = 0.90f, OutY = 0.86f;

        public Vector3 Home { get; } public Vector2 Pan { get; private set; } public float In { get; private set; }
        public bool AtHome => In == 0f && Pan == Vector2.zero;
        readonly Quaternion _rot; readonly float _tanX, _tanY, _nearZ, _px, _x0, _y0; readonly int _nx, _ny; readonly float[] _z; float _top; Vector2 _panTo, _panVel; float _inTo, _inVel; const float Cell = 0.1f;

        public CapeZoom(Camera cam, float tall, IEnumerable<MeshFilter> solid, IEnumerable<MeshFilter> more)
        {
            Home = cam.transform.position; _rot = cam.transform.rotation; _tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad); _tanX = _tanY * 16f / 9f; _px = 360f / _tanY; float down = Mathf.Cos(_rot.eulerAngles.x * Mathf.Deg2Rad); _nearZ = tall * down * _px / NearPx;
            // カメラの向きに見た、いちばん手前の面までの奥行きの表。はじめは、海の面（高さ 0）
            _x0 = -9f; _y0 = -6f; _nx = 180; _ny = 120; _z = new float[_nx * _ny]; var inv = Quaternion.Inverse(_rot); Vector3 f = _rot * Vector3.forward, u = _rot * Vector3.up; for (int i = 0; i < _z.Length; i++) _z[i] = (Home.y + u.y * (_y0 + (i / _nx + 0.5f) * Cell)) / -f.y;
            var v = new List<Vector3>(); var t = new List<int>(); void Set(float x, float y, float z) { int i = Mathf.FloorToInt((x - _x0) / Cell), j = Mathf.FloorToInt((y - _y0) / Cell); if (i < 0 || j < 0 || i >= _nx || j >= _ny) return; int k = j * _nx + i; if (z < _z[k]) _z[k] = z; if (y > _top) _top = y; }
            foreach (var list in new[] { solid, more }) foreach (var mf in list)
            {
                if (mf == null || mf.sharedMesh == null) continue; var m = mf.sharedMesh; var w = mf.transform.localToWorldMatrix; m.GetVertices(v); for (int i = 0; i < v.Count; i++) v[i] = inv * (w.MultiplyPoint3x4(v[i]) - Home);
                for (int s = 0; s < m.subMeshCount; s++) { m.GetTriangles(t, s); for (int i = 0; i < t.Count; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float l = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude)); int n = Mathf.Clamp(Mathf.CeilToInt(l / (Cell * 0.8f)), 1, 200); for (int p = 0; p <= n; p++) for (int q = 0; p + q <= n; q++) { var e = a + (b - a) * (p / (float)n) + (c - a) * (q / (float)n); Set(e.x, e.y, e.z); } } }
            }
        }
        /// <summary>基準の位置から、画面の p（マス）の所の、いちばん手前の面までの奥行き。</summary>
        public float Depth(Vector2 p) => _z[Mathf.Clamp(Mathf.FloorToInt((p.y - _y0) / Cell), 0, _ny - 1) * _nx + Mathf.Clamp(Mathf.FloorToInt((p.x - _x0) / Cell), 0, _nx - 1)];
        /// <summary>p で、寄せられる限り（マス）。</summary>
        public float Most(Vector2 p)
        {
            float most = Depth(p) - _nearZ; int rx = Mathf.CeilToInt(Close * _tanX / Cell), ry = Mathf.CeilToInt(Close * _tanY / Cell); for (int j = -ry; j <= ry; j++) for (int i = -rx; i <= rx; i++) most = Mathf.Min(most, Depth(p + new Vector2(i, j) * Cell) - Close); return Mathf.Max(0f, most);
        }
        /// <summary>寄せた量 s のときに、動ける範囲へ収める。</summary>
        public Vector2 Fit(Vector2 p, float s)
        {
            float x = Mathf.Max(0f, SideAt * SideZ - OutX * (SideZ - s)) * _tanX, y0 = -Mathf.Max(0f, LowAt * LowZ - OutY * (LowZ - s)) * _tanY, y1 = Mathf.Max(0f, Mathf.Min(_top, (s + (1.07f - 1f) * SideZ) * _tanY)); return new Vector2(Mathf.Clamp(p.x, -x, x), Mathf.Clamp(p.y, y0, y1));
        }
        /// <summary>画面のまん中の地面に立つ人の、画面での高さ（縦 720 での画素）。</summary>
        public float PersonPx => NearPx * _nearZ / (Depth(Pan) - In);

        /// <summary>ホイール：n 目盛り（正＝寄せる）。</summary>
        public void Wheel(float n) { float z = Depth(_panTo), d = (z - _inTo) * Mathf.Exp(-Notch * n); _inTo = Mathf.Clamp(z - d, 0f, Most(_panTo)); if (_inTo < 0.02f) _inTo = 0f; _panTo = Fit(_panTo, _inTo); }
        /// <summary>画面を動かす：d＝画面の高さを 1 とした量（右・上が正）。now＝true は、すぐに（マウスで、つかんで動かすとき）。</summary>
        public void Move(Vector2 d, bool now) { var w = d * (2f * _tanY * (Depth(Pan) - In)); _panTo = Fit(_panTo + w, _inTo); if (now) { Pan = Fit(Pan + w, In); _panTo = Pan; _panVel = Vector2.zero; } }
        /// <summary>決まった値にする（確かめ用、撮ったあとに戻す用）。動ける範囲に収める。</summary>
        public void Set(Vector2 pan, float s) { _panTo = Fit(pan, s); _inTo = Mathf.Clamp(s, 0f, Most(_panTo)); Pan = _panTo = Fit(_panTo, _inTo); In = _inTo; _panVel = Vector2.zero; _inVel = 0f; }
        public void GoHome(bool now) { _panTo = Vector2.zero; _inTo = 0f; if (now) { Pan = Vector2.zero; In = 0f; _panVel = Vector2.zero; _inVel = 0f; } }
        public void Tick(float dt)
        {
            if (dt <= 0f) return; float want = Mathf.Min(_inTo, Most(Pan)); In = Mathf.Abs(In - want) < 1e-3f ? want : Mathf.SmoothDamp(In, want, ref _inVel, want < _inTo ? Ease * 1.6f : Ease, Mathf.Infinity, dt); Pan = (Pan - _panTo).sqrMagnitude < 1e-6f ? _panTo : Vector2.SmoothDamp(Pan, _panTo, ref _panVel, Ease, Mathf.Infinity, dt); if (In < 0f) In = 0f; Pan = Fit(Pan, In); if (In == want) _inVel = 0f;
        }
        public void Put(Camera cam) => cam.transform.SetPositionAndRotation(AtHome ? Home : Home + _rot * new Vector3(Pan.x, Pan.y, In), _rot);
    }
}
