using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 撮影のときだけ当てる光（朝・昼・夕方・夜）。値は Docs/絵柄仕様_材料.md 第3節と第12節。
    /// シーンに保存しているのは夕方の値だけ。ほかは撮影のあと Restore で元に戻す（シーンには保存しない）。
    /// 2026-12-07 Phase 2 塊A で、それまで撮影ごとに一時的なスクリプトで当てていた値を、ここにまとめた。
    /// 2026-12-08（重さの対策と作り込みの見本 塊A）：朝・昼・夜を、本人が決めた街の標準（LightCandidates の 朝A・昼C・夜A）にした。
    /// 明るさの補正（昼C は −0.05）も、画面効果の設定の複製に入れる。前の仮の昼（見本の撮影に使った値＝昼A）は DayOld で残す。
    /// </summary>
    public static class LightPresets
    {
        public const string Morning = "朝";
        public const string Day = "昼";
        public const string Evening = "夕方";
        public const string Night = "夜";
        /// <summary>2026-12-07 までの仮の昼（見本 Captures/見本_住宅01_* の昼の撮影の値。LightCandidates の昼A と同じ）。</summary>
        public const string DayOld = "昼（前の仮の値）";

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
            public IDisposable exposure; // 2026-12-08：明るさの補正を入れた画面効果の設定の複製（Restore で元に戻す）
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
            s.exposure?.Dispose();
            s.exposure = null;
        }

        /// <summary>名前の光の値（夕方は LightCandidates.Evening＝シーンの値と同じ）。</summary>
        public static LightSetting Setting(string preset)
        {
            switch (preset)
            {
                case Morning: return LightCandidates.StandardMorning;
                case Day: return LightCandidates.StandardDay;
                case Evening: return LightCandidates.Evening;
                case Night: return LightCandidates.StandardNight;
                case DayOld: return LightCandidates.Day[0];
                default: throw new ArgumentException("知らない光の名前: " + preset);
            }
        }

        /// <summary>光の設定を当てる（太陽、環境光、街灯の発光、窓の明かり、明るさの補正）。Restore で元に戻る。</summary>
        public static void Apply(LightSetting s, Saved saved)
        {
            Restore(saved);
            Set(saved.sun, s.sunEuler, s.kelvin, s.intensity, s.sky, s.equator, s.ground);
            if (saved.lamp != null) saved.lamp.SetColor("_EmissionColor", saved.lampEmission * s.lamps);
            if (saved.windowLights != null) saved.windowLights.SetActive(s.windows >= 0.5f);
            if (Mathf.Abs(s.exposureDelta) > 1e-5f)
                saved.exposure = SceneShot.OverrideProfile(p =>
                {
                    if (p.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
                    {
                        ca.postExposure.overrideState = true;
                        ca.postExposure.value += s.exposureDelta;
                    }
                });
        }

        /// <summary>光を当てる。夕方は、保存されている値（saved）に戻す。</summary>
        public static void Apply(string preset, Saved saved)
        {
            if (preset == Evening) { Restore(saved); return; }
            // 朝・昼は街灯の発光を消し、夜は窓の明かりを表示する（LightSetting の lamps・windows）
            Apply(Setting(preset), saved);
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
