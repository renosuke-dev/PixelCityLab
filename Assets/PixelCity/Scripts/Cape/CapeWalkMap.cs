using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1b 歩いて見る仕組み）：岬の、歩ける所の表。上から見たます（人の背丈＝1 の 0.05）ごとに、
    /// 「歩けない所までの距離」と「足もとの高さ」を持つ。作るのは Editor/Cape/CapeWalk（シーンの形から計算する）。
    /// - 物理の仕組み（Rigidbody）は使わない。動いた先が、歩けない所に人の半径より近ければ、離れる向きへ押し戻す。だから、柵や崖に沿って、すべるように進む。
    /// - 階段の足もとは、段ごとではなく、まっすぐな坂の高さ（段のまん中を通る線）。上り下りで、がたつかない。
    /// - 場所（Vector2）は、CapePlan と同じ割り付けの座標（x＝固定アングルの画面の右、y＝奥。人の背丈＝1）。
    /// </summary>
    public sealed class CapeWalkMap
    {
        public const int Magic = 0x43415045;
        /// <summary>距離の細かさ（人の背丈＝1）と、高さの細かさ・ずらし（ドット）。</summary>
        public const float DistStep = 0.005f, HeightStep = 0.01f, HeightBase = 100f;

        public readonly float yaw, person, x0, y0, cell;
        public readonly int nx, ny;
        readonly byte[] _dist; readonly ushort[] _height;
        readonly Vector3 _r, _f;

        public CapeWalkMap(byte[] gz)
        {
            using var b = new BinaryReader(new GZipStream(new MemoryStream(gz), CompressionMode.Decompress));
            if (b.ReadInt32() != Magic) throw new InvalidDataException("歩ける所の表ではない");
            yaw = b.ReadSingle(); person = b.ReadSingle(); x0 = b.ReadSingle(); y0 = b.ReadSingle(); cell = b.ReadSingle(); nx = b.ReadInt32(); ny = b.ReadInt32();
            _dist = new byte[nx * ny]; _height = new ushort[nx * ny];
            for (int i = 0; i < _dist.Length; i++) _dist[i] = b.ReadByte();
            for (int i = 0; i < _height.Length; i++) _height[i] = b.ReadUInt16();
            float a = yaw * Mathf.Deg2Rad; _r = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)); _f = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        }

        public static byte[] Write(float yaw, float person, float x0, float y0, float cell, int nx, int ny, float[] dist, float[] height)
        {
            var ms = new MemoryStream();
            using (var b = new BinaryWriter(new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal)))
            {
                b.Write(Magic); b.Write(yaw); b.Write(person); b.Write(x0); b.Write(y0); b.Write(cell); b.Write(nx); b.Write(ny);
                foreach (float d in dist) b.Write((byte)Mathf.Clamp(Mathf.RoundToInt(d / DistStep), 0, 255));
                foreach (float h in height) b.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((h + HeightBase) / HeightStep), 0, 65535));
            }
            return ms.ToArray();
        }

        // ---- 座標 ----
        public Vector2 ToPlan(Vector3 world) => new Vector2(Vector3.Dot(world, _r), Vector3.Dot(world, _f)) / person;
        public Vector3 DirToWorld(Vector2 d) => _r * d.x + _f * d.y;
        /// <summary>割り付けの場所 → 世界の座標（足もとの高さつき）。</summary>
        public Vector3 ToWorld(Vector2 q) => DirToWorld(q) * person + Vector3.up * (Height(q) / 128f);

        // ---- 表を読む（となりの4ますの間を、なめらかにつなぐ） ----
        void Cell(Vector2 q, out int i, out float u, out float v)
        {
            float x = Mathf.Clamp((q.x - x0) / cell - 0.5f, 0, nx - 1.001f), y = Mathf.Clamp((q.y - y0) / cell - 0.5f, 0, ny - 1.001f);
            int ix = (int)x, iy = (int)y; u = x - ix; v = y - iy; i = iy * nx + ix;
        }
        /// <summary>歩けない所までの距離（人の背丈＝1。1.27 より遠い所は 1.27）。</summary>
        public float Dist(Vector2 q) { Cell(q, out int i, out float u, out float v); return Mathf.Lerp(Mathf.Lerp(_dist[i], _dist[i + 1], u), Mathf.Lerp(_dist[i + nx], _dist[i + nx + 1], u), v) * DistStep; }
        /// <summary>足もとの高さ（ドット。海面＝0）。</summary>
        public float Height(Vector2 q) { Cell(q, out int i, out float u, out float v); return Mathf.Lerp(Mathf.Lerp(_height[i], _height[i + 1], u), Mathf.Lerp(_height[i + nx], _height[i + nx + 1], u), v) * HeightStep - HeightBase; }

        Vector2 Away(Vector2 q)
        {
            float e = cell; var g = new Vector2(Dist(q + new Vector2(e, 0)) - Dist(q - new Vector2(e, 0)), Dist(q + new Vector2(0, e)) - Dist(q - new Vector2(0, e)));
            return g.sqrMagnitude > 1e-10f ? g.normalized : Vector2.zero;
        }

        /// <summary>場所 q から delta だけ動いた先。歩けない所に radius より近づくと、押し戻す。すり抜けないように、小さく分けて動く。</summary>
        public Vector2 Move(Vector2 q, Vector2 delta, float radius)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.04f)); var step = delta / n;
            for (int k = 0; k < n; k++)
            {
                var p = q + step;
                for (int i = 0; i < 4; i++) { float d = Dist(p); if (d >= radius) break; p += Away(p) * (radius - d + 0.001f); }
                // 押し戻しても離れられない（すきまが狭い）、または、大きく跳ぶときは、動かない
                if (Dist(p) < radius - 0.01f || (p - q).magnitude > step.magnitude * 1.5f + 0.01f) return q;
                q = p;
            }
            return q;
        }

        /// <summary>場所 q が、歩けない所に radius より近いとき、離れられる、いちばん近い所を返す（試し8 で、人を大きくしたとき）。なければ q のまま。</summary>
        public Vector2 Settle(Vector2 q, float radius)
        {
            var p = q; for (int i = 0; i < 40; i++) { float d = Dist(p); if (d >= radius) return p; p += Away(p) * (radius - d + 0.001f); }
            for (float r = 0.05f; r < 1.5f; r += 0.05f) for (int a = 0; a < 24; a++) { var o = q + new Vector2(Mathf.Cos(a * Mathf.PI / 12f), Mathf.Sin(a * Mathf.PI / 12f)) * r; if (Dist(o) >= radius) return o; }
            return q;
        }
    }
}
