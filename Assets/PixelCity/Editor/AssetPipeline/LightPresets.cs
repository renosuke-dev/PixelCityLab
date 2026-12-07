using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 撮影のときだけ当てる光（昼・夕方・夜）。値は Docs/絵柄仕様_材料.md 第3節。
    /// シーンに保存しているのは夕方の値だけ。昼と夜は仮の値で、撮影のあと Restore で元に戻す（シーンには保存しない）。
    /// 2026-12-07 Phase 2 塊A で、それまで撮影ごとに一時的なスクリプトで当てていた値を、ここにまとめた。
    /// </summary>
    public static class LightPresets
    {
        public const string Day = "昼";
        public const string Evening = "夕方";
        public const string Night = "夜";

        public sealed class Saved
        {
            public Light sun;
            public Quaternion rotation;
            public float intensity, temperature;
            public bool useTemperature;
            public Color color, sky, equator, ground;
            public AmbientMode ambientMode;
            public Material lamp; public Color lampEmission; // 2026-12-07 建物と設備：街灯の灯具の発光（昼は消す）
            public GameObject windowLights; public bool windowLightsActive; // 2026-12-08 まとめ作業 塊D：夜の窓の明かり（夜だけ表示）
        }

        /// <summary>開いているシーンの「窓の明かり」（表示していなくても探す）。</summary>
        public static GameObject WindowLights() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == TownEffectsBuilder.WindowRoot);

        public static Light FindSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            return UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID).FirstOrDefault(l => l.type == LightType.Directional);
        }

        public static Saved Save()
        {
            var sun = FindSun();
            if (sun == null) throw new InvalidOperationException("シーンに太陽（Directional Light）がありません");
            var lampMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/" + StreetPropsBuilder.LampGlowMaterial + ".mat");
            return new Saved
            {
                sun = sun,
                rotation = sun.transform.rotation,
                intensity = sun.intensity,
                temperature = sun.colorTemperature,
                useTemperature = sun.useColorTemperature,
                color = sun.color,
                sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                ambientMode = RenderSettings.ambientMode,
                lamp = lampMat, lampEmission = lampMat != null ? lampMat.GetColor("_EmissionColor") : Color.black,
                windowLights = WindowLights(), windowLightsActive = WindowLights() != null && WindowLights().activeSelf,
            };
        }

        public static void Restore(Saved s)
        {
            if (s == null || s.sun == null) return;
            s.sun.transform.rotation = s.rotation;
            s.sun.intensity = s.intensity;
            s.sun.colorTemperature = s.temperature;
            s.sun.useColorTemperature = s.useTemperature;
            s.sun.color = s.color;
            RenderSettings.ambientMode = s.ambientMode;
            RenderSettings.ambientSkyColor = s.sky;
            RenderSettings.ambientEquatorColor = s.equator;
            RenderSettings.ambientGroundColor = s.ground;
            if (s.lamp != null) s.lamp.SetColor("_EmissionColor", s.lampEmission);
            if (s.windowLights != null) s.windowLights.SetActive(s.windowLightsActive);
        }

        /// <summary>光を当てる。夕方は、保存されている値（saved）に戻す。</summary>
        public static void Apply(string preset, Saved saved)
        {
            var sun = saved.sun;
            switch (preset)
            {
                case Evening:
                    Restore(saved);
                    return;
                case Day:
                    if (saved.lamp != null) saved.lamp.SetColor("_EmissionColor", Color.black); // 昼は街灯の発光を消す（夕方と夜は Restore・Set のあとも元の値のまま）
                    if (saved.windowLights != null) saved.windowLights.SetActive(false);
                    Set(sun, new Vector3(45f, 330f, 0f), 6500f, 0.9f,
                        new Color(0.55f, 0.58f, 0.62f), new Color(0.48f, 0.49f, 0.51f), new Color(0.30f, 0.29f, 0.26f));
                    return;
                case Night:
                    if (saved.lamp != null) saved.lamp.SetColor("_EmissionColor", saved.lampEmission);
                    if (saved.windowLights != null) saved.windowLights.SetActive(true); // 夜は窓の明かりを表示
                    Set(sun, new Vector3(45f, 330f, 0f), 10000f, 0.3f,
                        new Color(0.16f, 0.20f, 0.30f), new Color(0.10f, 0.12f, 0.18f), new Color(0.05f, 0.05f, 0.07f));
                    return;
                default:
                    throw new ArgumentException("知らない光の名前: " + preset);
            }
        }

        static void Set(Light sun, Vector3 euler, float kelvin, float intensity, Color sky, Color equator, Color ground)
        {
            sun.transform.rotation = Quaternion.Euler(euler);
            sun.useColorTemperature = true;
            sun.colorTemperature = kelvin;
            sun.color = Color.white;
            sun.intensity = intensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
        }
    }
}
