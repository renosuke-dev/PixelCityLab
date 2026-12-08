using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 見た目の上限テスト2の測る道具（目標の絵と今の画面を、同じ方法で数える）。画像は左上から（y は下へ）。
    /// - Region：範囲の中の、色の数（各色5ビットに丸めた数と、画素の90%を覆う色の数）、明暗の段（明るさを8に丸めた段のうち、画素の2%以上ある段の数）、
    ///   となりの画素との明るさの差の内訳（平ら：2未満、なめらか：2〜12、縁：12以上。0〜255）。
    /// - Diff：2枚の画像の違う画素の数（どれかの色が threshold より大きく違う画素）。
    /// - Zoom：範囲を切り出し、点で拡大する。
    /// </summary>
    public static class LookTestAnalysis
    {
        public sealed class Image
        {
            public int w, h; public Color32[] px; // 左上から
            public Color32 At(int x, int y) => px[y * w + x];
        }

        public static Image Load(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            var src = tex.GetPixels32(); int w = tex.width, h = tex.height;
            Object.DestroyImmediate(tex);
            var img = new Image { w = w, h = h, px = new Color32[w * h] };
            for (int y = 0; y < h; y++) System.Array.Copy(src, (h - 1 - y) * w, img.px, y * w, w); // Unity は左下から
            return img;
        }

        /// <summary>SceneShot の画素（左下から）を、左上からの Image にする。</summary>
        public static Image FromShot(Color32[] shot, int w, int h)
        {
            var img = new Image { w = w, h = h, px = new Color32[w * h] };
            for (int y = 0; y < h; y++) System.Array.Copy(shot, (h - 1 - y) * w, img.px, y * w, w);
            return img;
        }

        public static void Save(Image img, string path)
        {
            var tex = new Texture2D(img.w, img.h, TextureFormat.RGBA32, false);
            var dst = new Color32[img.px.Length];
            for (int y = 0; y < img.h; y++) System.Array.Copy(img.px, y * img.w, dst, (img.h - 1 - y) * img.w, img.w);
            tex.SetPixels32(dst); tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static float L(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        public sealed class Stats
        {
            public int pixels, colors5, colors90, levels;
            public float flat, smooth, edge, mean;
            public override string ToString() => $"画素 {pixels}、色（5ビット）{colors5}、90%を覆う色 {colors90}、明暗の段 {levels}、平ら {flat:P0}・なめらか {smooth:P0}・縁 {edge:P0}、平均の明るさ {mean:F0}";
        }

        public static Stats Region(Image img, RectInt r)
        {
            var count = new Dictionary<int, int>();
            var lv = new int[32];
            int n = 0, flat = 0, smooth = 0, edge = 0; double sum = 0;
            for (int y = r.yMin; y < r.yMax; y++)
                for (int x = r.xMin; x < r.xMax; x++)
                {
                    var c = img.At(x, y);
                    int key = (c.r >> 3) << 10 | (c.g >> 3) << 5 | (c.b >> 3);
                    count[key] = count.TryGetValue(key, out int k) ? k + 1 : 1;
                    float l = L(c); sum += l; n++;
                    lv[Mathf.Clamp((int)(l / 8f), 0, 31)]++;
                    void Pair(Color32 o) { float d = Mathf.Abs(l - L(o)); if (d < 2f) flat++; else if (d < 12f) smooth++; else edge++; }
                    if (x + 1 < r.xMax) Pair(img.At(x + 1, y));
                    if (y + 1 < r.yMax) Pair(img.At(x, y + 1));
                }
            var sorted = count.Values.OrderByDescending(v => v).ToList();
            int acc = 0, c90 = 0; foreach (var v in sorted) { acc += v; c90++; if (acc >= n * 0.9f) break; }
            int pairs = flat + smooth + edge;
            return new Stats
            {
                pixels = n, colors5 = count.Count, colors90 = c90, levels = lv.Count(v => v >= n * 0.02f),
                flat = pairs > 0 ? (float)flat / pairs : 0f, smooth = pairs > 0 ? (float)smooth / pairs : 0f, edge = pairs > 0 ? (float)edge / pairs : 0f, mean = (float)(sum / n),
            };
        }

        /// <summary>違う画素の数（RGB のどれかが threshold より大きく違う）。mask があれば、その中だけ。</summary>
        public static int Diff(Image a, Image b, int threshold = 8)
        {
            int n = 0;
            for (int i = 0; i < a.px.Length; i++)
            {
                var p = a.px[i]; var q = b.px[i];
                if (Mathf.Abs(p.r - q.r) > threshold || Mathf.Abs(p.g - q.g) > threshold || Mathf.Abs(p.b - q.b) > threshold) n++;
            }
            return n;
        }

        /// <summary>行ったり来たりした画素の数：a→b で変わり、b→c で a の色に戻った画素（ちらつき）。</summary>
        public static int FlipBack(Image a, Image b, Image c, int threshold = 8)
        {
            int n = 0;
            bool Same(Color32 p, Color32 q) => Mathf.Abs(p.r - q.r) <= threshold && Mathf.Abs(p.g - q.g) <= threshold && Mathf.Abs(p.b - q.b) <= threshold;
            for (int i = 0; i < a.px.Length; i++) if (!Same(a.px[i], b.px[i]) && Same(a.px[i], c.px[i]) && !Same(b.px[i], c.px[i])) n++;
            return n;
        }

        public static Image Crop(Image img, RectInt r, int scale)
        {
            var o = new Image { w = r.width * scale, h = r.height * scale };
            o.px = new Color32[o.w * o.h];
            for (int y = 0; y < o.h; y++)
                for (int x = 0; x < o.w; x++)
                {
                    int sx = Mathf.Clamp(r.xMin + x / scale, 0, img.w - 1), sy = Mathf.Clamp(r.yMin + y / scale, 0, img.h - 1);
                    o.px[y * o.w + x] = img.At(sx, sy);
                }
            return o;
        }

        /// <summary>縁の幅：x0,y0 から x1,y1 への線の上で、明るさが 10% から 90% へ変わるまでの画素の数（影の縁などを測る）。</summary>
        public static float EdgeWidth(Image img, Vector2 a, Vector2 b)
        {
            int n = Mathf.CeilToInt(Vector2.Distance(a, b));
            var v = new float[n + 1];
            for (int i = 0; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); v[i] = L(img.At(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y))); }
            float lo = v.Min(), hi = v.Max(); if (hi - lo < 10f) return -1f;
            float t10 = lo + (hi - lo) * 0.1f, t90 = lo + (hi - lo) * 0.9f;
            int first = -1, last = -1;
            bool rising = v[n] > v[0];
            for (int i = 0; i <= n; i++)
            {
                float x = rising ? v[i] : -v[i]; float a10 = rising ? t10 : -t10, a90 = rising ? t90 : -t90;
                if (first < 0 && x > a10) first = i;
                if (last < 0 && x >= a90) last = i;
            }
            return first >= 0 && last >= 0 ? last - first + 1 : -1f;
        }
    }
}
