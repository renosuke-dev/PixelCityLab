using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity
{
    /// <summary>光の設定1つ分（太陽・環境光・明るさの補正・街灯と窓の明かり）。</summary>
    [Serializable]
    public struct LightSetting
    {
        public string name;
        [Tooltip("太陽（Directional Light）の回転。X＝俯角、Y＝向き")] public Vector3 sunEuler;
        public float kelvin, intensity;
        public Color sky, equator, ground;
        [Tooltip("色調整（Color Adjustments）の明るさに足す値。標準の値は変えず、撮影と時間の変化のときだけ足す")] public float exposureDelta;
        [Tooltip("街灯の灯具の発光（0＝消す、1＝標準）")] public float lamps;
        [Tooltip("窓の明かり（0＝消す、1＝表示）")] public float windows;

        public LightSetting(string name, Vector3 euler, float kelvin, float intensity, Color sky, Color equator, Color ground, float exposure, float lamps, float windows)
        { this.name = name; sunEuler = euler; this.kelvin = kelvin; this.intensity = intensity; this.sky = sky; this.equator = equator; this.ground = ground; exposureDelta = exposure; this.lamps = lamps; this.windows = windows; }

        public static LightSetting Lerp(LightSetting a, LightSetting b, float t)
        {
            return new LightSetting($"{a.name}→{b.name}",
                new Vector3(Mathf.LerpAngle(a.sunEuler.x, b.sunEuler.x, t), Mathf.LerpAngle(a.sunEuler.y, b.sunEuler.y, t), 0f),
                Mathf.Lerp(a.kelvin, b.kelvin, t), Mathf.Lerp(a.intensity, b.intensity, t),
                Color.Lerp(a.sky, b.sky, t), Color.Lerp(a.equator, b.equator, t), Color.Lerp(a.ground, b.ground, t),
                Mathf.Lerp(a.exposureDelta, b.exposureDelta, t), Mathf.Lerp(a.lamps, b.lamps, t), Mathf.Lerp(a.windows, b.windows, t));
        }
    }

    /// <summary>
    /// 朝・昼・夜の光の候補（2026-12-08 まとめ作業 塊E-2）。シーンには保存しない（シーンに保存するのは夕方の値だけ）。
    /// 本人が 朝A・昼C・夜A を選んだ（2026-12-08）。街の暮らしの時間の変化は、Chosen と夕方の標準を、時刻でつなぐ。
    /// 絵柄仕様の決まり：テクスチャは昼の色のまま。時間帯の色は光（太陽の色温度・強さ・向き、環境光）と、明るさの補正だけで付ける。
    /// 太陽の向き（Y）は、光が進む向き。夕方の標準は (30, 330)：光は北北西へ進む（太陽は南南東の低い所）。
    /// </summary>
    public static class LightCandidates
    {
        /// <summary>夕方の標準（シーンに保存してある値。Docs/絵柄仕様_材料.md 第3節）。</summary>
        public static readonly LightSetting Evening = new LightSetting("夕方（標準）", new Vector3(30f, 330f, 0f), 3400f, 2.4f,
            new Color(0.28f, 0.30f, 0.34f), new Color(0.74f, 0.64f, 0.54f), new Color(0.28f, 0.26f, 0.20f), 0f, 1f, 0f);

        public static readonly LightSetting[] Morning =
        {
            new LightSetting("朝A（低い日、やや暖かい）", new Vector3(20f, 290f, 0f), 4300f, 1.9f,
                new Color(0.40f, 0.45f, 0.56f), new Color(0.62f, 0.55f, 0.48f), new Color(0.24f, 0.23f, 0.20f), 0f, 0f, 0f),
            new LightSetting("朝B（白っぽい、空の青み）", new Vector3(28f, 300f, 0f), 5400f, 1.5f,
                new Color(0.48f, 0.53f, 0.62f), new Color(0.52f, 0.52f, 0.52f), new Color(0.26f, 0.26f, 0.24f), 0f, 0f, 0f),
            new LightSetting("朝C（もや、弱い日）", new Vector3(16f, 285f, 0f), 4800f, 1.2f,
                new Color(0.52f, 0.54f, 0.58f), new Color(0.62f, 0.60f, 0.58f), new Color(0.30f, 0.29f, 0.27f), 0.1f, 0f, 0f),
        };

        public static readonly LightSetting[] Day =
        {
            new LightSetting("昼A（今までの仮の昼）", new Vector3(45f, 330f, 0f), 6500f, 0.9f,
                new Color(0.55f, 0.58f, 0.62f), new Color(0.48f, 0.49f, 0.51f), new Color(0.30f, 0.29f, 0.26f), 0f, 0f, 0f),
            new LightSetting("昼B（高い日、強い日ざし）", new Vector3(58f, 340f, 0f), 5800f, 1.6f,
                new Color(0.46f, 0.50f, 0.58f), new Color(0.48f, 0.48f, 0.48f), new Color(0.28f, 0.27f, 0.24f), -0.1f, 0f, 0f),
            new LightSetting("昼C（明るい空、やわらかい影）", new Vector3(50f, 320f, 0f), 6000f, 1.2f,
                new Color(0.60f, 0.64f, 0.72f), new Color(0.56f, 0.57f, 0.58f), new Color(0.33f, 0.32f, 0.29f), -0.05f, 0f, 0f),
        };

        public static readonly LightSetting[] Night =
        {
            new LightSetting("夜A（今までの仮の夜）", new Vector3(45f, 330f, 0f), 10000f, 0.3f,
                new Color(0.16f, 0.20f, 0.30f), new Color(0.10f, 0.12f, 0.18f), new Color(0.05f, 0.05f, 0.07f), 0f, 1f, 1f),
            new LightSetting("夜B（月の光を強く、環境光を暗く）", new Vector3(52f, 200f, 0f), 9000f, 0.5f,
                new Color(0.12f, 0.15f, 0.24f), new Color(0.09f, 0.10f, 0.16f), new Color(0.04f, 0.04f, 0.06f), 0.15f, 1f, 1f),
            new LightSetting("夜C（青い環境光を明るく）", new Vector3(40f, 340f, 0f), 12000f, 0.25f,
                new Color(0.22f, 0.27f, 0.40f), new Color(0.15f, 0.18f, 0.27f), new Color(0.07f, 0.07f, 0.10f), 0.3f, 1f, 1f),
        };

        /// <summary>
        /// 街の標準の朝・昼・夜（番号）。本人が決定（2026-12-08）：朝A・昼C・夜A。
        /// 街の暮らし（TownTimeOfDay）の時間の変化と、街の撮影の光（エディタの LightPresets の 朝・昼・夜）が使う。
        /// GraphicsLab と見本（Captures/見本_住宅01_*）は変えていない（見本の昼と夜は、前の値で撮った物のまま）。
        /// </summary>
        public static int ChosenMorning = 0, ChosenDay = 2, ChosenNight = 0;

        public static LightSetting StandardMorning => Morning[ChosenMorning];
        public static LightSetting StandardDay => Day[ChosenDay];
        public static LightSetting StandardNight => Night[ChosenNight];

        /// <summary>光を当てる。sun が null なら RenderSettings.sun。lampMaterial・windowLights・colorAdjustments・baseExposure は、あれば変える。</summary>
        public static void Apply(LightSetting s, Light sun, Material lampMaterial = null, Color lampEmission = default, GameObject windowLights = null,
            ColorAdjustments colorAdjustments = null, float baseExposure = 0f)
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(s.sunEuler);
                sun.useColorTemperature = true; sun.colorTemperature = s.kelvin; sun.color = Color.white; sun.intensity = s.intensity;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.sky; RenderSettings.ambientEquatorColor = s.equator; RenderSettings.ambientGroundColor = s.ground;
            if (lampMaterial != null) lampMaterial.SetColor("_EmissionColor", lampEmission * s.lamps);
            if (windowLights != null) TownSun.ApplyWindows(windowLights, s.windows); // 2026-12-08 光の反映：点く順の組があれば割合で
            if (colorAdjustments != null) colorAdjustments.postExposure.value = baseExposure + s.exposureDelta;
        }
    }
}
