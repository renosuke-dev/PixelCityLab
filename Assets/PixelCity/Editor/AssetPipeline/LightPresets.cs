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

        /// <summary>
        /// 2026-12-08 Phase 2 光の反映 塊A：街のシーン（太陽に TownSunLight の印がある）では、朝・昼・夕方・夜は TownSun の時刻（7:30、12:00、16:30、21:00）の光。
        /// それまでの街の光（朝A・昼C・夕方の標準・夜A。太陽の向きは固定）は、次の名前で残す。GraphicsLab など印のないシーンの 朝・昼・夕方・夜 は、今までと同じ。
        /// </summary>
        public const string MorningPrev = "朝（前の値 朝A）", DayPrev = "昼（前の値 昼C）", EveningPrev = "夕方（前の標準）", NightPrev = "夜（前の値 夜A）";

        /// <summary>開いているシーンが、時刻から太陽を計算する街か（太陽に TownSunLight の印がある）。</summary>
        public static bool IsTownScene() { var s = FindSun(); return s != null && s.GetComponent<TownSunLight>() != null; }

        /// <summary>
        /// 開いている街のシーンの光を、TownSun の時刻（既定は夕方 16:30）の値にし、太陽に TownSunLight の印を付ける（シーンの保存は呼ぶ側）。
        /// 明るさの補正は TownSun が強さに掛けているので、画面効果の設定は変えない。
        /// </summary>
        public static string SetupTownScene(float hour = TownSun.EveningHour)
        {
            var sun = FindSun();
            if (sun == null) return "太陽がありません";
            var mark = sun.GetComponent<TownSunLight>();
            if (mark == null) mark = sun.gameObject.AddComponent<TownSunLight>();
            mark.hour = hour;
            mark.lampMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/" + StreetPropsBuilder.LampGlowMaterial + ".mat");
            var st = TownSun.Evaluate(hour);
            var s = st.setting;
            Set(sun, s.sunEuler, s.kelvin, s.intensity, s.sky, s.equator, s.ground);
            sun.shadowStrength = 1f;
            UnityEditor.EditorUtility.SetDirty(sun); UnityEditor.EditorUtility.SetDirty(mark);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sun.gameObject.scene);
            mark.Refresh();
            return $"街の光：{hour:F2}時（太陽 方位{st.sunAzimuth:F1}°・高さ{st.sunAltitude:F1}°、{s.kelvin:F0}K、強さ{s.intensity:F2}、街灯 {s.lamps:F2}、窓 {s.windows:F2}）";
        }

        /// <summary>街のシーンの、撮影の光の時刻。</summary>
        public static float TownHour(string preset) => preset == Morning ? TownSun.MorningHour : preset == Day ? TownSun.DayHour : preset == Evening ? TownSun.EveningHour : TownSun.NightHour;

        public sealed class Saved
        {
            public Light sun;
            public Quaternion rotation;
            public float intensity, temperature;
            public bool useTemperature;
            public Color color, sky, equator, ground;
            public AmbientMode ambientMode;
            public Material lamp; public Color lampEmission; // 2026-12-07 建物と設備：街灯の灯具の発光（昼は消す）
            public Material lamp2; public Color lamp2Emission; // 2026-12-08 塊B：作り込みの見本の街灯の灯具（M_LampGlowD）。同じく昼は消す
            public GameObject windowLights; public bool windowLightsActive; // 2026-12-08 まとめ作業 塊D：夜の窓の明かり（夜だけ表示）
            public bool[] windowGroupsActive; // 2026-12-08 光の反映 塊A：窓の明かりの、点く順の組（子）
            public float shadowStrength;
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
            var lamp2Mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/PixelCity/Materials/M_LampGlowD.mat");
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
                lamp2 = lamp2Mat, lamp2Emission = lamp2Mat != null ? lamp2Mat.GetColor("_EmissionColor") : Color.black,
                windowLights = WindowLights(), windowLightsActive = WindowLights() != null && WindowLights().activeSelf,
                windowGroupsActive = WindowLights() == null ? null : Enumerable.Range(0, WindowLights().transform.childCount).Select(i => WindowLights().transform.GetChild(i).gameObject.activeSelf).ToArray(),
                shadowStrength = sun.shadowStrength,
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
            if (s.lamp2 != null) s.lamp2.SetColor("_EmissionColor", s.lamp2Emission);
            if (s.windowLights != null)
            {
                s.windowLights.SetActive(s.windowLightsActive);
                for (int i = 0; s.windowGroupsActive != null && i < s.windowGroupsActive.Length && i < s.windowLights.transform.childCount; i++)
                    s.windowLights.transform.GetChild(i).gameObject.SetActive(s.windowGroupsActive[i]);
            }
            s.sun.shadowStrength = s.shadowStrength;
            s.exposure?.Dispose();
            s.exposure = null;
            PixelCity.TownClock.ShotHour = null;
            // 街のシーン：編集中の街灯の上書き（TownSunLight）を戻す
            TownSunLight.AllowEditOverride = true;
            var mark = TownSunLight.Find(); if (mark != null) mark.Refresh();
        }

        /// <summary>名前の光の値（夕方は LightCandidates.Evening＝シーンの値と同じ）。</summary>
        public static LightSetting Setting(string preset)
        {
            switch (preset)
            {
                case MorningPrev: return LightCandidates.StandardMorning;
                case DayPrev: return LightCandidates.StandardDay;
                case EveningPrev: return LightCandidates.Evening;
                case NightPrev: return LightCandidates.StandardNight;
            }
            if (IsTownScene() && (preset == Morning || preset == Day || preset == Evening || preset == Night)) return TownSun.At(TownHour(preset));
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
            TownSunLight.AllowEditOverride = false;
            var mark = TownSunLight.Find(); if (mark != null) mark.Refresh();
            Set(saved.sun, s.sunEuler, s.kelvin, s.intensity, s.sky, s.equator, s.ground);
            if (saved.lamp != null) saved.lamp.SetColor("_EmissionColor", saved.lampEmission * s.lamps);
            if (saved.lamp2 != null) saved.lamp2.SetColor("_EmissionColor", saved.lamp2Emission * s.lamps);
            if (saved.windowLights != null) TownSun.ApplyWindows(saved.windowLights, s.windows);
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
            if (preset == Evening && !IsTownScene()) { Restore(saved); return; }
            // 朝・昼は街灯の発光を消し、夜は窓の明かりを表示する（LightSetting の lamps・windows）
            Apply(Setting(preset), saved);
            // 2026-12-09 塊C：街の時刻（校舎の時計など）は、撮影の光の時刻を指す。Apply(LightSetting) の始めの Restore で外れるので、そのあとに入れる（Restore で外す）
            if (IsTownScene()) PixelCity.TownClock.ShotHour = TownHour(preset);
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
