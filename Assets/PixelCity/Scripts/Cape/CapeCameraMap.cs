using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-27（指示：Phase 4 段1 その1e 3人称視点のカメラの直し）：岬の、カメラの表。人物がここにいて、カメラがこの向きで見るとき、人物の全身が見える、いちばん低い見下ろしの角度を持つ。
    /// 場所（人の背丈＝1 の 0.25 ごと）× カメラの向き（10°ごと）× 人物の大きさ（画面での画素。3段）。作るのは Editor/Cape/CapeCameraBake（シーンの形から計算する）。
    /// - いちばん上の角度まで上げても見えない向きは、隠れる点がいちばん少ない角度と、その数（人物の 8点のうち）を持つ。
    /// - 場所と向きの座標は、CapeWalkMap と同じ割り付け（x＝固定アングルの画面の右、y＝奥。向き 0＝奥、90＝右）。
    /// </summary>
    public sealed class CapeCameraMap
    {
        public const int Magic = 0x43414D45;
        /// <summary>隠れるかを見る、人物の点の数（頭の上・肩・腰・足）。</summary>
        public const int Points = 8;

        public readonly float x0, y0, cell;
        public readonly int nx, ny, yaws;
        /// <summary>表を作ったときの、人物の大きさ（縦 720 の画面での画素）。小さい順。</summary>
        public readonly float[] px;
        readonly byte[][] _need, _hidden;

        public CapeCameraMap(byte[] gz)
        {
            using var b = new BinaryReader(new GZipStream(new MemoryStream(gz), CompressionMode.Decompress));
            if (b.ReadInt32() != Magic) throw new InvalidDataException("カメラの表ではない");
            x0 = b.ReadSingle(); y0 = b.ReadSingle(); cell = b.ReadSingle(); nx = b.ReadInt32(); ny = b.ReadInt32(); yaws = b.ReadInt32(); px = new float[b.ReadInt32()];
            for (int i = 0; i < px.Length; i++) px[i] = b.ReadSingle();
            _need = new byte[px.Length][]; _hidden = new byte[px.Length][]; int n = nx * ny * yaws;
            for (int i = 0; i < px.Length; i++) { _need[i] = b.ReadBytes(n); _hidden[i] = b.ReadBytes(n); }
        }

        public static byte[] Write(float x0, float y0, float cell, int nx, int ny, int yaws, float[] px, byte[][] need, byte[][] hidden)
        {
            var ms = new MemoryStream();
            using (var b = new BinaryWriter(new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal)))
            {
                b.Write(Magic); b.Write(x0); b.Write(y0); b.Write(cell); b.Write(nx); b.Write(ny); b.Write(yaws); b.Write(px.Length); foreach (float p in px) b.Write(p);
                for (int i = 0; i < px.Length; i++) { b.Write(need[i]); b.Write(hidden[i]); }
            }
            return ms.ToArray();
        }

        /// <summary>場所 q で、向き yaw・大きさ size のとき：need＝要る見下ろしの角度、hidden＝その角度でも隠れる割合（0〜1）。となりのます・向き・大きさの間を、なめらかにつなぐ。要る角度は、まわりの大きいほうへ寄せる（足りないより、上げすぎるほうがよいため）。</summary>
        public void Look(Vector2 q, float yaw, float size, out float need, out float hidden)
        {
            float x = Mathf.Clamp((q.x - x0) / cell - 0.5f, 0, nx - 1.001f), y = Mathf.Clamp((q.y - y0) / cell - 0.5f, 0, ny - 1.001f), k = Mathf.Repeat(yaw, 360f) / 360f * yaws;
            int ix = (int)x, iy = (int)y, k0 = (int)k, s = 0; float u = x - ix, v = y - iy, w = k - k0; k0 %= yaws; int k1 = (k0 + 1) % yaws;
            while (s < px.Length - 2 && size > px[s + 1]) s++; float t = Mathf.Clamp01((size - px[s]) / (px[s + 1] - px[s])), most = 0; need = hidden = 0;
            for (int l = 0; l < 2; l++)
            {
                float wl = l == 0 ? 1 - t : t; if (wl < 0.001f) continue; var nn = _need[s + l]; var hh = _hidden[s + l];
                for (int c = 0; c < 4; c++)
                {
                    float wc = wl * ((c & 1) == 0 ? 1 - u : u) * (c < 2 ? 1 - v : v); if (wc < 0.001f) continue;
                    int i = ((iy + (c >> 1)) * nx + ix + (c & 1)) * yaws; float a = nn[i + k0], b = nn[i + k1]; need += wc * Mathf.Lerp(a, b, w); hidden += wc * Mathf.Lerp(hh[i + k0], hh[i + k1], w);
                    if (wc > 0.12f) most = Mathf.Max(most, Mathf.Max(w < 0.85f ? a : 0, w > 0.15f ? b : 0));
                }
            }
            need = Mathf.Lerp(need, most, 0.5f); hidden /= Points;
        }
    }
}
