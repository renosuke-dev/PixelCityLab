using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-09 空気感 塊D：色調整の候補（画面効果の色調整だけ。絵と光は変えない）。T0（今の標準）・T1・T2・T3。
    /// - 標準の Volume（PixelCity_VolumeProfile）は変えない。この候補だけの Volume（優先度 50、全体）を足し、実行中に作った Profile の値を、時刻で変える。
    /// - T1：中間の明るさを持ち上げる（Shadows Midtones Highlights の中間を明るく。暗い所の範囲は動かさず、明るい所は白く飛ばさない）。
    /// - T2：T1 ＋ 彩度（Color Adjustments の Saturation を、標準の値に足す）。
    /// - T3：T2 ＋ 昼と夕方だけ、影の側を少し青く、光の側を少し暖かく（Split Toning）。
    /// - 時刻ごとの強さ：朝・昼・夕方は 1、夜は 0（夜の暗さを保つ）。時刻のつなぎ方は、太陽の色のキーと同じ時刻。時刻は TownClock。
    /// </summary>
    [ExecuteAlways]
    public class AirTone : MonoBehaviour
    {
        public enum Level { T0 = 0, T1 = 1, T2 = 2, T3 = 3 }
        public Level level = Level.T2;
        [Tooltip("T1：中間の明るさ（SMH の Midtones の w。0 が今のまま）")] public float midLift = 0.12f;
        [Tooltip("T2：彩度（Color Adjustments の Saturation、−100〜100）")] public float saturation = 15f;
        [Tooltip("T3：影の側の色（Split Toning の Shadows）・光の側の色（Highlights）・つり合い")] public Color splitShadows = new Color(0.42f, 0.5f, 0.62f), splitHighlights = new Color(0.62f, 0.52f, 0.4f);
        public float splitBalance = 0f;

        Volume _vol; VolumeProfile _profile; float _baseSat; ShadowsMidtonesHighlights _smh; ColorAdjustments _ca; SplitToning _st;

        public static float Strength(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            (float h, float s)[] k = { (0f, 0f), (5f, 0f), (TownSun.MorningHour, 1f), (TownSun.DayHour, 1f), (TownSun.EveningHour, 1f), (17.6f, 1f), (18.75f, 0f), (24f, 0f) };
            for (int i = 0; i + 1 < k.Length; i++) if (hour >= k[i].h && hour <= k[i + 1].h) return Mathf.Lerp(k[i].s, k[i + 1].s, Mathf.InverseLerp(k[i].h, k[i + 1].h, hour));
            return 0f;
        }

        /// <summary>T3 の影と光の色の強さ：昼と夕方だけ 1（朝から昼へ、夕方から夜へは、つなぐ）。</summary>
        public static float SplitStrength(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            (float h, float s)[] k = { (0f, 0f), (TownSun.MorningHour, 0f), (TownSun.DayHour, 1f), (TownSun.EveningHour, 1f), (17.6f, 1f), (18.75f, 0f), (24f, 0f) };
            for (int i = 0; i + 1 < k.Length; i++) if (hour >= k[i].h && hour <= k[i + 1].h) return Mathf.Lerp(k[i].s, k[i + 1].s, Mathf.InverseLerp(k[i].h, k[i + 1].h, hour));
            return 0f;
        }

        void OnEnable()
        {
            _vol = GetComponent<Volume>(); if (_vol == null) _vol = gameObject.AddComponent<Volume>();
            _vol.hideFlags = HideFlags.DontSave; _vol.isGlobal = true; _vol.priority = 50f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>(); _profile.hideFlags = HideFlags.DontSave; _profile.name = "AirTone（実行中に作る）";
            // 変える値だけを上書きする（ほかの値は標準の Volume のまま。標準の SMH は、影を少し青く・光を少し暖かくしてある）
            _smh = _profile.Add<ShadowsMidtonesHighlights>(false); _ca = _profile.Add<ColorAdjustments>(false); _st = _profile.Add<SplitToning>(false);
            _baseSat = 0f; float bestPri = float.MinValue;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v != _vol && v.isGlobal && v.sharedProfile != null && v.priority > bestPri && v.sharedProfile.TryGet<ColorAdjustments>(out var bca) && bca.saturation.overrideState) { bestPri = v.priority; _baseSat = bca.saturation.value; }
            _ca.saturation.overrideState = true;
            _st.shadows.overrideState = true; _st.highlights.overrideState = true; _st.balance.overrideState = true;
            _vol.sharedProfile = _profile;
            RenderPipelineManager.beginCameraRendering += OnCam;
            Apply();
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCam;
            if (_vol != null) { _vol.sharedProfile = null; }
            if (_profile != null) DestroyImmediate(_profile);
        }

        void OnCam(ScriptableRenderContext ctx, Camera cam) => Apply();

        public void Apply()
        {
            if (_profile == null) return;
            float s = level == Level.T0 ? 0f : Strength(TownClock.Hour());
            _vol.weight = 1f;
            _smh.active = level != Level.T0;
            _smh.midtones.overrideState = true; _smh.midtones.value = new Vector4(1f, 1f, 1f, midLift * s);
            _ca.active = level >= Level.T2;
            _ca.saturation.value = _baseSat + saturation * s; // 標準の彩度に足す
            float ss = level == Level.T3 ? SplitStrength(TownClock.Hour()) : 0f; bool split = ss > 0.001f;
            _st.active = split;
            _st.shadows.value = Color.Lerp(Color.gray, splitShadows, ss); _st.highlights.value = Color.Lerp(Color.gray, splitHighlights, ss); _st.balance.value = splitBalance;
        }
    }
}
