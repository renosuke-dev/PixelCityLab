using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 街の光（2026-12-08 Phase 2 光の反映 塊A。見た目の上限テスト2の候補R を、街の標準にした）。
    /// 想定：北は +Z（TownLayoutBase の決まり）、北緯35.7°（東京）、10月15日（通日288）。時刻は地方の太陽の時刻（均時差と経度の差は入れない）。
    /// - 太陽の方位と高さ：時刻から計算する（赤緯は −23.44°×cos(360/365×(通日＋10))）。
    /// - 太陽の直射の強さ：空気の厚さ（Kasten–Young の式）から 1.353×0.7^(AM^0.678) を求め、正午との比を NoonIntensity（候補R の正午 2.0）に掛ける。
    ///   地平線の近く（高さ −0.5°〜2°）で 0 にする。日が沈んだあと（高さ −4°〜−10°）に、月の光（夜A の向き・色・強さ）に入れ替える（強さ 0 の所で入れ替えるので、向きが飛んで見えない）。
    /// - 色（太陽の色温度、環境光の3色）：本人が選んだ 朝A・昼C・夜A と、夕方の標準の値のまま（色の方向を保つ）。時刻のキーで、なめらかにつなぐ。
    /// - 明るさの補正：候補R の値（朝 +0.1、昼 −0.15、夕方 +0.1）を、色調整の Post Exposure ではなく、太陽と環境光の強さに 2^補正 で掛ける
    ///   （画面効果の設定は GraphicsLab と共通なので変えない。シーンに保存できる値だけで表す）。
    /// - 街灯：太陽の高さが 5° から −1° に下がる間に点く（日の入りの前後。朝は逆）。
    /// - 窓の明かり：16:45〜20:00 に、少しずつ増える（窓ごとに点く順が決まっている）。朝 5:15〜7:15 に、逆の順で消える。
    /// - くもり：直射 0.15倍、環境光を灰色へ 60% 寄せて 1.35倍、影の濃さ 0.4。雨：直射 0倍、環境光を灰色へ 80% 寄せて 1.15倍、色温度 +1500K。
    /// </summary>
    public static class TownSun
    {
        public const float LatitudeDeg = 35.7f;
        public const int DayOfYear = 288; // 10月15日
        public const float NoonIntensity = 2.0f;
        /// <summary>撮影の光の時刻（候補R）。夜は 21:00。</summary>
        public const float MorningHour = 7.5f, DayHour = 12f, EveningHour = 16.5f, NightHour = 21f;

        /// <summary>月の光（夜A と同じ：向き (45, 330)、10000K、0.3）。</summary>
        public static readonly Vector3 MoonEuler = new Vector3(45f, 330f, 0f);
        public const float MoonKelvin = 10000f, MoonIntensity = 0.3f;

        /// <summary>色のキー：時刻、太陽の色温度、環境光（空・地平・地面）、明るさの補正（2^ev を直射と環境光に掛ける）。</summary>
        public struct ColorKey
        {
            public float hour, kelvin, ev; public Color sky, equator, ground; public string name;
            public ColorKey(string name, float hour, float kelvin, Color sky, Color equator, Color ground, float ev)
            { this.name = name; this.hour = hour; this.kelvin = kelvin; this.sky = sky; this.equator = equator; this.ground = ground; this.ev = ev; }
        }

        static ColorKey Night(float h) { var n = LightCandidates.StandardNight; return new ColorKey("夜A", h, MoonKelvin, n.sky, n.equator, n.ground, 0f); }
        static ColorKey Morning(float h) { var m = LightCandidates.StandardMorning; return new ColorKey("朝A", h, m.kelvin, m.sky, m.equator, m.ground, 0.1f); }
        static ColorKey Day(float h) { var d = LightCandidates.StandardDay; return new ColorKey("昼C", h, d.kelvin, d.sky, d.equator, d.ground, -0.15f); }
        static ColorKey Evening(float h) { var e = LightCandidates.Evening; return new ColorKey("夕方（標準）", h, e.kelvin, e.sky, e.equator, e.ground, 0.1f); }

        /// <summary>色のキー（0:00 夜 → 5:00 夜 → 7:30 朝A → 12:00 昼C → 16:30 夕方 → 17:35 夕方（日の入り） → 18:45 夜 → 24:00 夜）。</summary>
        public static ColorKey[] Keys => new[]
        {
            Night(0f), Night(5f), Morning(MorningHour), Day(DayHour), Evening(EveningHour), Evening(17.6f), Night(18.75f), Night(24f),
        };

        public static float DeclinationDeg => -23.44f * Mathf.Cos(Mathf.Deg2Rad * 360f / 365f * (DayOfYear + 10));

        /// <summary>太陽の方位（北から東回り、度）と高さ（度）。</summary>
        public static void Position(float hour, out float azimuth, out float altitude)
        {
            float phi = LatitudeDeg * Mathf.Deg2Rad, dec = DeclinationDeg * Mathf.Deg2Rad, h = (hour - 12f) * 15f * Mathf.Deg2Rad;
            float sinAlt = Mathf.Sin(phi) * Mathf.Sin(dec) + Mathf.Cos(phi) * Mathf.Cos(dec) * Mathf.Cos(h);
            altitude = Mathf.Asin(Mathf.Clamp(sinAlt, -1f, 1f)) * Mathf.Rad2Deg;
            // 南から西回りの方位 → 北から東回り
            float a = Mathf.Atan2(Mathf.Sin(h), Mathf.Cos(h) * Mathf.Sin(phi) - Mathf.Tan(dec) * Mathf.Cos(phi)) * Mathf.Rad2Deg;
            azimuth = Mathf.Repeat(a + 180f, 360f);
        }

        /// <summary>空気の厚さで弱まった直射の、正午との比（地平線の近くで 0 へ）。</summary>
        public static float DirectRatio(float altitude)
        {
            float Direct(float alt)
            {
                if (alt <= -0.5f) return 0f;
                float am = 1f / (Mathf.Sin(Mathf.Max(alt, 0f) * Mathf.Deg2Rad) + 0.50572f * Mathf.Pow(Mathf.Max(alt, 0f) + 6.07995f, -1.6364f));
                return 1.353f * Mathf.Pow(0.7f, Mathf.Pow(am, 0.678f));
            }
            Position(12f, out _, out float noonAlt);
            return Direct(altitude) / Direct(noonAlt) * Smooth(-0.5f, 2f, altitude);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>影の伸びる向き（北から東回り、度）＝太陽の方位の反対。</summary>
        public static float ShadowAzimuth(float hour) { Position(hour, out float az, out _); return Mathf.Repeat(az + 180f, 360f); }

        /// <summary>今の光の全部（LightSetting と、影の濃さ）。</summary>
        public struct State
        {
            public LightSetting setting; public float shadowStrength, sunAzimuth, sunAltitude, sunPart, moonPart;
        }

        /// <summary>
        /// 時刻の光。cloud・rain は天気の掛かり具合（0〜1）。
        /// setting.lamps＝街灯の灯具（0〜1）、setting.windows＝点いている窓の割合（0〜1）、setting.exposureDelta＝0（明るさは強さに掛けた）。
        /// </summary>
        public static State Evaluate(float hour, float cloud = 0f, float rain = 0f)
        {
            hour = Mathf.Repeat(hour, 24f);
            Position(hour, out float az, out float alt);
            var keys = Keys;
            ColorKey a = keys[0], b = keys[keys.Length - 1]; float t = 0f;
            for (int i = 0; i + 1 < keys.Length; i++)
                if (hour >= keys[i].hour && hour <= keys[i + 1].hour)
                {
                    a = keys[i]; b = keys[i + 1];
                    t = Mathf.InverseLerp(a.hour, b.hour, hour); t = t * t * (3f - 2f * t);
                    break;
                }
            float ev = Mathf.Lerp(a.ev, b.ev, t);
            float k = Mathf.Pow(2f, ev);
            Color sky = Color.Lerp(a.sky, b.sky, t) * k, eq = Color.Lerp(a.equator, b.equator, t) * k, gr = Color.Lerp(a.ground, b.ground, t) * k;
            // 太陽の色温度：太陽が出ている間は、朝〜夕方のキーだけでつなぐ（夜のキーの 10000K を混ぜない）
            float sunKelvin = hour < MorningHour ? LightCandidates.StandardMorning.kelvin : hour > EveningHour ? LightCandidates.Evening.kelvin : Mathf.Lerp(a.kelvin, b.kelvin, t);

            float sunPart = DirectRatio(alt);
            float moonPart = Smooth(-4f, -10f, alt);
            // 天気
            float sunK = Mathf.Lerp(1f, 0.15f, cloud) * Mathf.Lerp(1f, 0f, rain);
            float grayK = Mathf.Max(0.6f * cloud, 0.8f * rain), ambK = rain > 0f ? Mathf.Lerp(1f, 1.15f, rain) : Mathf.Lerp(1f, 1.35f, cloud);
            Color Gray(Color c) { float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; return new Color(l * 0.94f, l * 0.98f, l * 1.08f); }
            sky = Color.Lerp(sky, Gray(sky), grayK) * ambK; eq = Color.Lerp(eq, Gray(eq), grayK) * ambK; gr = Color.Lerp(gr, Gray(gr), grayK) * ambK;
            sky.a = eq.a = gr.a = 1f;

            bool useSun = alt > -2f;
            Vector3 euler = useSun ? new Vector3(Mathf.Max(alt, 0.5f), az - 180f, 0f) : MoonEuler;
            float intensity = (useSun ? NoonIntensity * sunPart * k : MoonIntensity * moonPart) * sunK;
            float kelvin = (useSun ? sunKelvin : MoonKelvin) + 1500f * rain;

            float lamps = Smooth(5f, -1f, alt);
            float windows = hour >= 12f ? Smooth(16.75f, 20f, hour) : 1f - Smooth(5.25f, 7.25f, hour);
            var s = new LightSetting($"{(int)hour}:{(int)Mathf.Round((hour % 1f) * 60f):00}（方位{az:F0}° 高さ{alt:F0}°）", euler, kelvin, intensity, sky, eq, gr, 0f, lamps, windows);
            return new State
            {
                setting = s, sunAzimuth = az, sunAltitude = alt, sunPart = sunPart, moonPart = moonPart,
                shadowStrength = Mathf.Lerp(1f, 0.4f, cloud) * Mathf.Lerp(1f, 0f, rain),
            };
        }

        public static LightSetting At(float hour) => Evaluate(hour).setting;

        /// <summary>
        /// 窓の明かり（シーンの子「窓の明かり」）に、点いている割合を当てる。子（点く順の組）があれば、組の番号の順に点ける（割合 ＞ (番号＋0.5)／組の数）。
        /// 子が無い古い作り（1つのメッシュ）なら、割合 0.5 以上で全部を表示する。
        /// </summary>
        public static void ApplyWindows(GameObject root, float fraction)
        {
            if (root == null) return;
            int n = root.transform.childCount;
            if (n == 0) { root.SetActive(fraction >= 0.5f); return; }
            root.SetActive(fraction > 0.5f / n);
            for (int i = 0; i < n; i++)
            {
                var c = root.transform.GetChild(i).gameObject;
                bool on = fraction > (i + 0.5f) / n;
                if (c.activeSelf != on) c.SetActive(on);
            }
        }
    }
}
