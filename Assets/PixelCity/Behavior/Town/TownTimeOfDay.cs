using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 時刻で変わる光（2026-12-08 まとめ作業 塊F。2026-12-08 Phase 2 光の反映 塊A で、太陽を時刻から計算する TownSun に替えた）。
    /// TownLifeDriver の時刻から、太陽の向き・高さ・強さ・色、環境光、街灯の灯具、窓の明かり（点く順の組ごと）、天気を当てる。
    /// - 太陽：TownSun.Evaluate（北緯35.7°、10月15日）。日の出・南中・日の入りが1日を通してつながり、朝と夕方で影が逆の側へ伸びる。夜は月（夜A）。
    /// - 色（色温度、環境光）：朝A・昼C・夕方の標準・夜A のまま、時刻のキーでつなぐ（TownSun.Keys）。
    /// - 天気：くもりは直射 0.15倍・影の濃さ 0.4、雨は直射 0。環境光を灰色へ寄せて明るく。切り替わりはゲーム内の約20分でなめらかに。
    /// - それまでの時間の変化（朝A・昼C・夕方・夜A を、太陽の向きごと直線でつなぐ）は LegacyEvaluate に残した（使っていない）。
    /// 街灯の灯具のマテリアルはアセットなので、終わるとき（OnDisable）に元の発光へ戻す。
    /// </summary>
    public class TownTimeOfDay : MonoBehaviour
    {
        public TownLifeDriver driver;
        public Light sun;
        public Material lampMaterial;
        public GameObject windowLights;
        [Tooltip("false にすると、光を変えない（シーンの夕方のまま）")] public bool applyLighting = true;

        /// <summary>2026-12-08 光の反映の前の時間の変化のキー（時刻、0 朝A・1 昼C・2 夕方・3 夜A）。比べるためだけに残した。</summary>
        public static readonly (float hour, int kind)[] LegacyKeys =
        {
            (0f, 3), (4.5f, 3), (6.5f, 0), (9f, 1), (15f, 1), (17.5f, 2), (18.5f, 2), (19.75f, 3), (24f, 3),
        };

        Color _lampEmission; bool _saved; ColorAdjustments _ca; float _baseExposure;
        Quaternion _sunRot; float _sunI, _sunK, _sunShadow; Color _sky, _eq, _gr; bool _windowsWasActive; bool[] _groupsWasActive;

        public static LightSetting LegacyKind(int k)
        {
            switch (k)
            {
                case 0: return LightCandidates.StandardMorning;
                case 1: return LightCandidates.StandardDay;
                case 2: return LightCandidates.Evening;
                default: return LightCandidates.StandardNight;
            }
        }

        public static LightSetting LegacyEvaluate(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            for (int i = 0; i + 1 < LegacyKeys.Length; i++)
                if (hour >= LegacyKeys[i].hour && hour <= LegacyKeys[i + 1].hour)
                {
                    float t = Mathf.InverseLerp(LegacyKeys[i].hour, LegacyKeys[i + 1].hour, hour);
                    t = t * t * (3f - 2f * t);
                    return LightSetting.Lerp(LegacyKind(LegacyKeys[i].kind), LegacyKind(LegacyKeys[i + 1].kind), t);
                }
            return LegacyKind(3);
        }

        void OnEnable()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (lampMaterial != null) { _lampEmission = lampMaterial.GetColor("_EmissionColor"); }
            if (sun != null) { _sunRot = sun.transform.rotation; _sunI = sun.intensity; _sunK = sun.colorTemperature; _sunShadow = sun.shadowStrength; }
            _sky = RenderSettings.ambientSkyColor; _eq = RenderSettings.ambientEquatorColor; _gr = RenderSettings.ambientGroundColor;
            if (windowLights != null)
            {
                _windowsWasActive = windowLights.activeSelf;
                _groupsWasActive = new bool[windowLights.transform.childCount];
                for (int i = 0; i < _groupsWasActive.Length; i++) _groupsWasActive[i] = windowLights.transform.GetChild(i).gameObject.activeSelf;
            }
            // 2026-12-10 塊B：色調整の Volume（AirTone が足す、優先度 50）ではなく、標準の Volume を選ぶ（先に見つかると、その Profile を複製してしまい、色調整が効かなくなるため）
            Volume vol = null; foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.InstanceID)) if (v.GetComponent<PixelCity.Air.AirTone>() == null && (vol == null || v.priority < vol.priority)) vol = v;
            if (vol != null && Application.isPlaying && vol.profile.TryGet(out _ca)) _baseExposure = _ca.postExposure.value;
            _saved = true;
        }

        void OnDisable()
        {
            if (!_saved) return;
            if (lampMaterial != null) lampMaterial.SetColor("_EmissionColor", _lampEmission);
            if (sun != null) { sun.transform.rotation = _sunRot; sun.intensity = _sunI; sun.colorTemperature = _sunK; sun.shadowStrength = _sunShadow; }
            RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _eq; RenderSettings.ambientGroundColor = _gr;
            if (windowLights != null)
            {
                windowLights.SetActive(_windowsWasActive);
                for (int i = 0; _groupsWasActive != null && i < _groupsWasActive.Length && i < windowLights.transform.childCount; i++) windowLights.transform.GetChild(i).gameObject.SetActive(_groupsWasActive[i]);
            }
            if (_ca != null) _ca.postExposure.value = _baseExposure;
            _saved = false;
        }

        void LateUpdate() => ApplyNow();

        // ---- 天気 ----
        float _cloud, _rain; long _weatherTime = long.MinValue; WeatherKind? _lastOverride;

        /// <summary>天気の掛かり具合（くもり、雨。0〜1）を、今の時刻へ進める。切り替わりは、ゲーム内の約20分でなめらかに。</summary>
        void UpdateWeather()
        {
            var town = driver.Town;
            if (town?.Weather == null) { _cloud = _rain = 0f; return; }
            var w = town.Weather.At(town.Time);
            float cloudTarget = w == WeatherKind.Cloudy ? 1f : 0f, rainTarget = w == WeatherKind.Rain ? 1f : 0f;
            long now = town.Time;
            // 天気を W で切り替えたとき・時刻を飛ばしたときは、すぐ切り替える
            bool jump = _weatherTime == long.MinValue || now < _weatherTime || now - _weatherTime > 3600 || town.Weather.Override != _lastOverride;
            _lastOverride = town.Weather.Override;
            float step = jump ? 1f : Mathf.Clamp01((now - _weatherTime) / 1200f);
            _weatherTime = now;
            _cloud = Mathf.MoveTowards(_cloud, cloudTarget, step); _rain = Mathf.MoveTowards(_rain, rainTarget, step);
        }

        /// <summary>今の天気の掛かり具合（くもり、雨。0〜1）。確認用。</summary>
        public Vector2 WeatherAmount => new Vector2(_cloud, _rain);

        /// <summary>今の時刻（時、0〜24）。</summary>
        public float Hour => driver == null || driver.Town == null ? 0f : (float)((driver.SmoothTime % GameTime.SecondsPerDay) / GameTime.SecondsPerHour);

        /// <summary>今の時刻の光にする（撮影のときに、フレームを待たずに呼ぶ）。</summary>
        public void ApplyNow()
        {
            if (!applyLighting || driver == null || driver.Town == null) return;
            UpdateWeather();
            var st = TownSun.Evaluate(Hour, _cloud, _rain);
            LightCandidates.Apply(st.setting, sun, lampMaterial, _lampEmission, windowLights, _ca, _baseExposure);
            if (sun != null) sun.shadowStrength = st.shadowStrength;
        }
    }
}
