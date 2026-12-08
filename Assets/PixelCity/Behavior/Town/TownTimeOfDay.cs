using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 時刻で変わる光（2026-12-08 まとめ作業 塊F）。TownLifeDriver の時刻から、太陽の向きと色、環境光、明るさの補正、街灯の灯具、窓の明かりを、少しずつ変える。
    /// 時刻と光（LightCandidates の、本人が決めた朝A・昼C・夜A（2026-12-08）と、夕方の標準）：
    ///   0:00〜4:30 夜 → 6:30 朝 → 9:00 昼 → 15:00 昼 → 17:30 夕方（標準） → 18:30 夕方 → 19:45 夜 → 24:00 夜。あいだは直線でつなぐ。
    /// 街灯と窓の明かりは、光の設定の値（夜・夕方は街灯あり、夜は窓の明かりあり）を同じくつなぎ、窓は 0.5 を境に表示する。
    /// 街灯の灯具のマテリアルはアセットなので、終わるとき（OnDisable）に元の発光へ戻す。明るさの補正は、再生中の画面効果の複製（volume.profile）に入れる。
    /// </summary>
    public class TownTimeOfDay : MonoBehaviour
    {
        public TownLifeDriver driver;
        public Light sun;
        public Material lampMaterial;
        public GameObject windowLights;
        [Tooltip("false にすると、光を変えない（シーンの夕方のまま）")] public bool applyLighting = true;

        public static readonly (float hour, int kind)[] Keys =
        {
            (0f, 3), (4.5f, 3), (6.5f, 0), (9f, 1), (15f, 1), (17.5f, 2), (18.5f, 2), (19.75f, 3), (24f, 3),
        };

        Color _lampEmission; bool _saved; ColorAdjustments _ca; float _baseExposure;
        Quaternion _sunRot; float _sunI, _sunK; Color _sky, _eq, _gr; bool _windowsWasActive;

        public static LightSetting Kind(int k)
        {
            switch (k)
            {
                case 0: return LightCandidates.Morning[LightCandidates.ChosenMorning];
                case 1: return LightCandidates.Day[LightCandidates.ChosenDay];
                case 2: return LightCandidates.Evening;
                default: return LightCandidates.Night[LightCandidates.ChosenNight];
            }
        }

        public static LightSetting Evaluate(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            for (int i = 0; i + 1 < Keys.Length; i++)
                if (hour >= Keys[i].hour && hour <= Keys[i + 1].hour)
                {
                    float t = Mathf.InverseLerp(Keys[i].hour, Keys[i + 1].hour, hour);
                    t = t * t * (3f - 2f * t); // 端をゆるやかに
                    return LightSetting.Lerp(Kind(Keys[i].kind), Kind(Keys[i + 1].kind), t);
                }
            return Kind(3);
        }

        void OnEnable()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (lampMaterial != null) { _lampEmission = lampMaterial.GetColor("_EmissionColor"); }
            if (sun != null) { _sunRot = sun.transform.rotation; _sunI = sun.intensity; _sunK = sun.colorTemperature; }
            _sky = RenderSettings.ambientSkyColor; _eq = RenderSettings.ambientEquatorColor; _gr = RenderSettings.ambientGroundColor;
            if (windowLights != null) _windowsWasActive = windowLights.activeSelf;
            var vol = FindFirstObjectByType<Volume>();
            if (vol != null && Application.isPlaying && vol.profile.TryGet(out _ca)) _baseExposure = _ca.postExposure.value;
            _saved = true;
        }

        void OnDisable()
        {
            if (!_saved) return;
            if (lampMaterial != null) lampMaterial.SetColor("_EmissionColor", _lampEmission);
            if (sun != null) { sun.transform.rotation = _sunRot; sun.intensity = _sunI; sun.colorTemperature = _sunK; }
            RenderSettings.ambientSkyColor = _sky; RenderSettings.ambientEquatorColor = _eq; RenderSettings.ambientGroundColor = _gr;
            if (windowLights != null) windowLights.SetActive(_windowsWasActive);
            if (_ca != null) _ca.postExposure.value = _baseExposure;
            _saved = false;
        }

        void LateUpdate() => ApplyNow();

        // ---- 天気（2026-12-08 重さの対策と作り込みの見本 塊E）。標準の光の値は変えず、街の暮らしの時間の変化の中でだけ掛ける ----
        float _cloud, _rain; long _weatherTime = long.MinValue; WeatherKind? _lastOverride;

        /// <summary>
        /// くもり：太陽を 0.55倍、環境光を 40% 灰色へ、明るさ −0.08。雨：太陽を 0.3倍、環境光を 70% 青みのある灰色へ寄せて 0.85倍、色温度 +1500K、明るさ −0.25。
        /// 灰色は、元の環境光の明るさのまま色だけを抜いた色に、わずかな青み（0.94・0.98・1.08）を掛ける（夜を明るくしないため）。
        /// 切り替わりは、ゲーム内の約20分でなめらかに。
        /// </summary>
        LightSetting ApplyWeather(LightSetting s)
        {
            var town = driver.Town;
            if (town?.Weather == null) return s;
            var w = town.Weather.At(town.Time);
            float cloudTarget = w == WeatherKind.Cloudy ? 1f : 0f, rainTarget = w == WeatherKind.Rain ? 1f : 0f;
            long now = town.Time;
            // 天気を W で切り替えたとき・時刻を飛ばしたときは、すぐ切り替える
            bool jump = _weatherTime == long.MinValue || now < _weatherTime || now - _weatherTime > 3600 || town.Weather.Override != _lastOverride;
            _lastOverride = town.Weather.Override;
            float step = jump ? 1f : Mathf.Clamp01((now - _weatherTime) / 1200f);
            _weatherTime = now;
            _cloud = Mathf.MoveTowards(_cloud, cloudTarget, step); _rain = Mathf.MoveTowards(_rain, rainTarget, step);
            float sunK = Mathf.Lerp(1f, 0.55f, _cloud) * Mathf.Lerp(1f, 0.3f, _rain);
            float grayK = Mathf.Max(0.4f * _cloud, 0.7f * _rain), ambK = Mathf.Lerp(1f, 0.85f, _rain);
            Color Gray(Color c) { float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; return new Color(l * 0.94f, l * 0.98f, l * 1.08f); }
            s.intensity *= sunK;
            s.kelvin += 1500f * _rain;
            s.sky = Color.Lerp(s.sky, Gray(s.sky), grayK) * ambK; s.equator = Color.Lerp(s.equator, Gray(s.equator), grayK) * ambK; s.ground = Color.Lerp(s.ground, Gray(s.ground), grayK) * ambK;
            s.exposureDelta += -0.08f * _cloud - 0.25f * _rain;
            return s;
        }

        /// <summary>今の天気の掛かり具合（くもり、雨。0〜1）。確認用。</summary>
        public Vector2 WeatherAmount => new Vector2(_cloud, _rain);

        /// <summary>今の時刻の光にする（撮影のときに、フレームを待たずに呼ぶ）。</summary>
        public void ApplyNow()
        {
            if (!applyLighting || driver == null || driver.Town == null) return;
            float hour = (float)((driver.SmoothTime % GameTime.SecondsPerDay) / GameTime.SecondsPerHour);
            var s = Evaluate(hour);
            s = ApplyWeather(s);
            LightCandidates.Apply(s, sun, lampMaterial, _lampEmission, windowLights, _ca, _baseExposure);
        }
    }
}
