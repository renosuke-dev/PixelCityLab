using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-28（指示：Phase 4 段1 その1f A カメラの直し2）：崖と地面の「中」かどうかを、シーンの形から、その場で調べる。3人称のカメラが岩の内側に入って、画面が埋まるのを防ぐためだけに使う。
    /// - 始まりに、三角形を、上から見た Cell ごとの箱に分けておく。調べるときは、点の真上を見て、いちばん近い面が上向きなら「中」（その面の下にいる）。下向きの面（張り出しの裏）か、何もなければ「外」。
    /// - 物理の当たり（Collider）も、前もって作る表も、使わない。崖や階段を動かしても、作り直す物はない。
    /// </summary>
    public sealed class CapeSolid
    {
        const float Cell = 0.1f;
        readonly List<Vector3> _v = new List<Vector3>(); readonly int[] _start, _tri; readonly int _nx, _nz; readonly float _x0, _z0;

        public CapeSolid(IEnumerable<MeshFilter> from)
        {
            var mv = new List<Vector3>(); var mt = new List<int>(); Vector2 lo = Vector2.one * 1e9f, hi = -lo;
            foreach (var mf in from)
            {
                if (mf == null || mf.sharedMesh == null) continue; var m = mf.sharedMesh; var w = mf.transform.localToWorldMatrix; m.GetVertices(mv); for (int i = 0; i < mv.Count; i++) mv[i] = w.MultiplyPoint3x4(mv[i]);
                for (int s = 0; s < m.subMeshCount; s++) { m.GetTriangles(mt, s); foreach (int i in mt) { var p = mv[i]; _v.Add(p); lo = Vector2.Min(lo, new Vector2(p.x, p.z)); hi = Vector2.Max(hi, new Vector2(p.x, p.z)); } }
            }
            _x0 = lo.x; _z0 = lo.y; _nx = Mathf.Max(1, Mathf.CeilToInt((hi.x - lo.x) / Cell) + 1); _nz = Mathf.Max(1, Mathf.CeilToInt((hi.y - lo.y) / Cell) + 1); _start = new int[_nx * _nz + 1];
            for (int i = 0; i < _v.Count; i += 3) Cells(i, c => _start[c + 1]++); for (int i = 1; i < _start.Length; i++) _start[i] += _start[i - 1];
            _tri = new int[_start[_start.Length - 1]]; var at = (int[])_start.Clone(); for (int i = 0; i < _v.Count; i += 3) Cells(i, c => _tri[at[c]++] = i);
        }
        void Cells(int t, System.Action<int> put)
        {
            Vector3 a = _v[t], b = _v[t + 1], c = _v[t + 2]; int x0 = (int)((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - _x0) / Cell), x1 = (int)((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - _x0) / Cell), z0 = (int)((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - _z0) / Cell), z1 = (int)((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - _z0) / Cell);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) put(z * _nx + x);
        }

        /// <summary>点 p が、崖や地面の中にあるか。</summary>
        public bool Inside(Vector3 p)
        {
            int x = Mathf.FloorToInt((p.x - _x0) / Cell), z = Mathf.FloorToInt((p.z - _z0) / Cell); if (x < 0 || z < 0 || x >= _nx || z >= _nz) return false; int k = z * _nx + x; float best = 1e9f; bool under = false;
            for (int i = _start[k]; i < _start[k + 1]; i++)
            {
                int t = _tri[i]; Vector3 a = _v[t], b = _v[t + 1], c = _v[t + 2]; if (a.y <= p.y && b.y <= p.y && c.y <= p.y) continue; float det = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z); if (Mathf.Abs(det) < 1e-10f) continue;
                float u = ((p.x - a.x) * (c.z - a.z) - (c.x - a.x) * (p.z - a.z)) / det, v = ((b.x - a.x) * (p.z - a.z) - (p.x - a.x) * (b.z - a.z)) / det; if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f) continue;
                float y = a.y + (b.y - a.y) * u + (c.y - a.y) * v - p.y; if (y > 0 && y < best) { best = y; under = det < 0; } // det < 0 ＝ 上向きの面
            }
            return under;
        }

        /// <summary>カメラが、崖や地面の中に入っているか：目の点と、画面に写り始める面（近い面）の 25点で調べる。half＝その面の、横と縦の半分の大きさ。</summary>
        public bool Inside(Vector3 eye, Quaternion r, float near, Vector2 half)
        {
            if (Inside(eye)) return true; for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) if (Inside(eye + r * new Vector3(i * 0.5f * half.x, j * 0.5f * half.y, near))) return true; return false;
        }

        /// <summary>at から back の向きへ want だけ離れた所が、崖や地面の中のときだけ、中に入らない所まで、at の方へ近づけた距離を返す。中でなければ、want のまま（間に物があっても、近づけない）。入らない所がなければ、want のまま。</summary>
        public float Free(Vector3 at, Vector3 back, float want, Quaternion r, float near, Vector2 half)
        {
            if (!Inside(at + back * want, r, near, half)) return want; const int N = 80; for (int i = N - 1; i > N / 8; i--)
            {
                float a = want * i / N, b = want * (i + 1) / N; if (Inside(at + back * a, r, near, half)) continue;
                for (int k = 0; k < 6; k++) { float m = (a + b) * 0.5f; if (Inside(at + back * m, r, near, half)) b = m; else a = m; } return a;
            }
            return want;
        }
    }
}
