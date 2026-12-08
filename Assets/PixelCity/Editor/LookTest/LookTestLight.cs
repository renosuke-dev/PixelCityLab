using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// A-5：光と自然の現実味の点検（見た目の上限テスト2）。標準の値（LightCandidates）は変えない。ここの値は、試験用のシーンで撮るときだけ当てる。
    /// 想定：北は +Z（TownLayoutBase の決まり）、北緯35.7°（東京）、10月15日（目標の全体図の「OCT」）。時刻は地方の太陽の時刻（均時差と経度の差は入れない）。
    /// 直した値の候補 R：太陽の向きと高さを、その時刻の計算の値にする。直射の強さは、空気の厚さの式（0.7^(AM^0.678)）で正午との比を掛ける。
    /// 影の中の色（環境光の空の色）は、晴れの日の空の青に寄せる。夕方の街灯は、日の入り前は消す。
    /// くもり・雨の直し案：太陽の直射をほぼ無くし（くもり 0.15倍、雨 0倍）、空の明るさ（環境光）を上げる（影が薄くなり、面の向きによる差が小さくなる）。
    /// </summary>
    public static class LookTestLight
    {
        // 今の値と同じ色の考え方（テクスチャは昼の色。時間帯の色は光と明るさの補正だけ）で、向きと強さを現実に合わせた候補
        public static readonly LightSetting MorningR = new LightSetting("朝R（7:30 方位111° 高さ12°）", new Vector3(12f, 291f, 0f), 4000f, 1.15f,
            new Color(0.38f, 0.44f, 0.58f), new Color(0.56f, 0.51f, 0.47f), new Color(0.24f, 0.23f, 0.20f), 0.1f, 0f, 0f);
        public static readonly LightSetting DayR = new LightSetting("昼R（12:00 方位180° 高さ45°）", new Vector3(45f, 0f, 0f), 5800f, 2.0f,
            new Color(0.44f, 0.50f, 0.64f), new Color(0.50f, 0.51f, 0.53f), new Color(0.30f, 0.29f, 0.26f), -0.15f, 0f, 0f);
        public static readonly LightSetting EveningR = new LightSetting("夕方R（16:30 方位249° 高さ12°）", new Vector3(12f, 69f, 0f), 3300f, 1.15f,
            new Color(0.30f, 0.36f, 0.52f), new Color(0.62f, 0.50f, 0.40f), new Color(0.24f, 0.22f, 0.18f), 0.1f, 0f, 0f);
        /// <summary>夜は今の夜A のまま（月の光。方位150°・高さ45°、10000K、0.3）。街灯と窓の明かりも同じ。</summary>
        public static LightSetting NightR => LightCandidates.Night[0];

        public static readonly string[] Times = { "朝", "昼", "夕方", "夜" };
        public static LightSetting Current(string t) => LightPresets.Setting(t);
        public static LightSetting Real(string t) => t == "朝" ? MorningR : t == "昼" ? DayR : t == "夕方" ? EveningR : NightR;

        /// <summary>今の天気の掛け方（TownTimeOfDay.ApplyWeather と同じ式）。</summary>
        public static LightSetting WeatherNow(LightSetting s, float cloud, float rain)
        {
            float sunK = Mathf.Lerp(1f, 0.55f, cloud) * Mathf.Lerp(1f, 0.3f, rain);
            float grayK = Mathf.Max(0.4f * cloud, 0.7f * rain), ambK = Mathf.Lerp(1f, 0.85f, rain);
            s.intensity *= sunK; s.kelvin += 1500f * rain;
            s.sky = Color.Lerp(s.sky, Gray(s.sky), grayK) * ambK; s.equator = Color.Lerp(s.equator, Gray(s.equator), grayK) * ambK; s.ground = Color.Lerp(s.ground, Gray(s.ground), grayK) * ambK;
            s.exposureDelta += -0.08f * cloud - 0.25f * rain;
            return s;
        }

        /// <summary>直し案：くもりは太陽を 0.15倍、雨は 0倍。空の光（環境光）は灰色に寄せて明るく（くもり 1.35倍、雨 1.15倍）。</summary>
        public static LightSetting WeatherReal(LightSetting s, float cloud, float rain)
        {
            float sunK = Mathf.Lerp(1f, 0.15f, cloud) * Mathf.Lerp(1f, 0f, rain);
            float grayK = Mathf.Max(0.6f * cloud, 0.8f * rain), ambK = rain > 0f ? Mathf.Lerp(1f, 1.15f, rain) : Mathf.Lerp(1f, 1.35f, cloud);
            s.intensity *= sunK; s.kelvin += 1500f * rain;
            s.sky = Color.Lerp(s.sky, Gray(s.sky), grayK) * ambK; s.equator = Color.Lerp(s.equator, Gray(s.equator), grayK) * ambK; s.ground = Color.Lerp(s.ground, Gray(s.ground), grayK) * ambK;
            s.exposureDelta += -0.05f * cloud - 0.15f * rain;
            return s;
        }

        static Color Gray(Color c) { float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; return new Color(l * 0.94f, l * 0.98f, l * 1.08f); }

        /// <summary>光 s を当てて、候補 c・位置 view で撮る（夕方の標準の値も、LightPresets.Apply で同じように当てる）。</summary>
        public static Color32[] Shot(LookCandidate c, int view, LightSetting s, string path)
        {
            var sw = LookTestShots.Switcher();
            sw.Set(c, view);
            var saved = LightPresets.Save();
            try { LightPresets.Apply(s, saved); return SceneShot.Shot(path, SceneShot.MainCamera()); }
            finally { LightPresets.Restore(saved); }
        }

        /// <summary>
        /// 影の中の明るさと色：同じ光で、太陽の影ありと影なし（Light.shadows＝None）を撮り、影で暗くなった画素（明るさが15より大きく下がった画素）だけで、
        /// 影あり÷影なし の比（明るさ、R・G・B）を平均する。比が小さいほど影が濃い。B の比が R の比より大きいほど、影が青い。
        /// </summary>
        public static string ShadowStats(LookCandidate c, int view, LightSetting s)
        {
            var sw = LookTestShots.Switcher();
            sw.Set(c, view);
            var saved = LightPresets.Save();
            var sun = saved.sun; var prev = sun.shadows;
            try
            {
                LightPresets.Apply(s, saved);
                var a = SceneShot.Render(SceneShot.MainCamera());
                sun.shadows = LightShadows.None;
                var b = SceneShot.Render(SceneShot.MainCamera());
                sun.shadows = prev;
                double lr = 0, rr = 0, gr = 0, br = 0; int n = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    float la = SceneShot.Luma(a[i]), lb = SceneShot.Luma(b[i]);
                    if (lb - la <= 15f || lb < 20f) continue;
                    lr += la / lb; rr += (a[i].r + 1f) / (b[i].r + 1f); gr += (a[i].g + 1f) / (b[i].g + 1f); br += (a[i].b + 1f) / (b[i].b + 1f); n++;
                }
                if (n == 0) return "影の画素なし";
                return $"影の画素 {n}（{100f * n / a.Length:F0}%）、影の中の明るさ＝日なたの {lr / n:P0}、色の比 R {rr / n:F2}・G {gr / n:F2}・B {br / n:F2}（B÷R {br / rr:F2}）";
            }
            finally { sun.shadows = prev; LightPresets.Restore(saved); }
        }

        /// <summary>夜の窓と街灯の明るさ：窓の明かり・街灯の発光を出したときと消したときの差から、光った画素を見つけ、その明るさと、まわり（光った画素から8画素以内で、光っていない画素）の明るさを比べる。</summary>
        public static string GlowStats(LookCandidate c, int view, LightSetting s)
        {
            var sw = LookTestShots.Switcher();
            sw.Set(c, view);
            var saved = LightPresets.Save();
            try
            {
                LightPresets.Apply(s, saved);
                var on = SceneShot.Render(SceneShot.MainCamera());
                var off = s; off.windows = 0f; off.lamps = 0f;
                LightPresets.Apply(off, saved);
                var dark = SceneShot.Render(SceneShot.MainCamera());
                int w = SceneShot.Width, h = SceneShot.Height;
                var glow = new bool[on.Length];
                for (int i = 0; i < on.Length; i++) glow[i] = SceneShot.Luma(on[i]) - SceneShot.Luma(dark[i]) > 25f;
                double gl = 0, nl = 0; int gn = 0, nn = 0; int sat = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (glow[i]) { gl += SceneShot.Luma(on[i]); gn++; if (on[i].r > 250 && on[i].g > 250) sat++; continue; }
                        bool near = false;
                        for (int dy = -8; dy <= 8 && !near; dy += 4) for (int dx = -8; dx <= 8 && !near; dx += 4)
                        { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < w && yy < h && glow[yy * w + xx]) near = true; }
                        if (near) { nl += SceneShot.Luma(on[i]); nn++; }
                    }
                if (gn == 0) return "光った画素なし";
                return $"光った画素 {gn}、その明るさ {gl / gn:F0}（白く飛んだ画素 {100f * sat / gn:F0}%）、まわりの明るさ {nl / Mathf.Max(1, nn):F0}、比 {gl / gn / Mathf.Max(1f, (float)(nl / Mathf.Max(1, nn))):F1}倍、画面全体の平均 {on.Average(p => SceneShot.Luma(p)):F0}";
            }
            finally { LightPresets.Restore(saved); }
        }
    }
}
