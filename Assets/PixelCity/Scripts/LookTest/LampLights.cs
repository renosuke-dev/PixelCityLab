using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-09（指示の追加1：街灯）：新しい街の候補の街灯に、本物の光源（Point Light、影なし）と、灯具のまわりのやわらかい光の輪（カメラを向く板。URP 標準の Particles/Unlit、足し合わせ）を付ける。
    /// - 点け消し：街灯の灯具のマテリアル（lampMaterial）の発光の強さ（撮影の光 LightPresets と、街の暮らしの時刻 TownTimeOfDay がどちらもこれを変える）から、点き具合 0〜1 を求めて、光源の強さと光の輪の明るさに掛ける。
    ///   シーンを開いただけのとき（編集中、TownSunLight の時刻に街灯が消えている）は 0。
    /// - 雨・くもり：haze（0〜1）で、光の輪を少し大きく（最大 1.35倍）、少し淡くする。街の暮らしのシーンでは、天気から毎フレーム求める（TownLifeDriver があれば）。
    /// - 候補の切り替え（再生中）：L＝光源、O＝光の輪、G＝店の窓の前の明かり（候補）。
    /// 光の輪の板は、描く直前に、描くカメラの向きへ回す（編集中の撮影でも同じ）。
    /// 2026-12-11（海辺の町 段1b 塊D）：nearRange が 0 より大きいシーンでは、描くカメラから遠い街灯の光源を消す（光の輪は残す）。0 のシーンは前と同じ。
    /// </summary>
    [ExecuteAlways]
    public class LampLights : MonoBehaviour
    {
        public Material lampMaterial;
        [Tooltip("灯具の発光が「点いている」ときの、発光の色のいちばん大きい成分")] public float refEmission = 1f;
        public Light[] lights = new Light[0];
        public Renderer[] halos = new Renderer[0];
        [Tooltip("店の窓の前の歩道の明かり（候補。標準には入れない）")] public GameObject shopLight;
        public float lightIntensity = 0.55f, haloSize = 0.75f;
        public Color haloColor = new Color(1f, 0.74f, 0.42f, 1f);
        public bool lightsOn = true, halosOn = true;
        [Range(0f, 1f)] public float haze;
        [Tooltip("本物の光源にするのは、カメラからこの距離（マス）までの街灯だけ（遠い街灯は光の輪だけ）。0 なら全部（前と同じ）。2026-12-11 海辺の町 段1b")] [Min(0f)] public float nearRange = 0f;
        [Tooltip("nearRange の手前のこの幅（マス）で、光源を少しずつ弱める")] [Min(0f)] public float nearFade = 6f;
        public int LitCount { get; private set; }
        [Tooltip("街の暮らしの天気から haze を決める")] public bool hazeFromWeather = true;
        public float Level { get; private set; }

        MaterialPropertyBlock _mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCam; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; }

        float ComputeLevel()
        {
            if (lampMaterial == null || refEmission <= 0f) return 0f;
            var c = lampMaterial.GetColor("_EmissionColor");
            float lv = Mathf.Clamp01(Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / refEmission);
            if (!Application.isPlaying && TownSunLight.AllowEditOverride)
            {
                var mark = TownSunLight.Find();
                if (mark != null && TownSun.At(mark.hour).lamps < 0.01f) lv = 0f;
            }
            return lv;
        }

        float WeatherHaze()
        {
            if (!hazeFromWeather || !Application.isPlaying) return haze;
            var d = SceneFind.First<PixelCity.Behavior.TownLifeDriver>(); // 2026-12-11 軽くする：再生中は答えを覚える
            if (d == null || d.Town == null || d.Town.Weather == null) return haze;
            var w = d.Town.Weather.At(d.Town.Time);
            return w == PixelCity.Behavior.WeatherKind.Rain ? 1f : w == PixelCity.Behavior.WeatherKind.Cloudy ? 0.5f : 0f;
        }

        public void Apply() => Apply(null);

        /// <summary>cam があり nearRange が 0 より大きいときは、カメラから遠い街灯の光源を消す（光の輪はそのまま）。</summary>
        public void Apply(Camera cam)
        {
            Level = ComputeLevel();
            float hz = WeatherHaze(); int lit = 0; var cp = cam != null ? cam.transform.position : Vector3.zero;
            foreach (var l in lights)
            {
                if (l == null) continue;
                float f = 1f;
                if (cam != null && nearRange > 0f) { float d = Vector3.Distance(l.transform.position, cp); f = 1f - Mathf.Clamp01((d - (nearRange - nearFade)) / Mathf.Max(1e-3f, nearFade)); }
                l.enabled = lightsOn && Level > 0.001f && f > 0.001f;
                l.intensity = lightIntensity * Level * f;
                if (l.enabled) lit++;
            }
            LitCount = lit;
            _mpb ??= new MaterialPropertyBlock();
            float scale = haloSize * (1f + 0.35f * hz);
            var col = haloColor * Level * (1f - 0.25f * hz); col.a = 1f;
            foreach (var h in halos)
            {
                if (h == null) continue;
                h.enabled = halosOn && Level > 0.001f;
                h.transform.localScale = Vector3.one * scale;
                h.GetPropertyBlock(_mpb); _mpb.SetColor(BaseColor, col); h.SetPropertyBlock(_mpb);
            }
            if (shopLight != null)
                foreach (var r in shopLight.GetComponentsInChildren<Renderer>(true)) { r.GetPropertyBlock(_mpb); _mpb.SetColor(BaseColor, new Color(1f, 0.72f, 0.42f, 1f) * Level * 0.8f); r.SetPropertyBlock(_mpb); }
        }

        void OnCam(ScriptableRenderContext ctx, Camera cam)
        {
            Apply(cam);
            var rot = cam.transform.rotation;
            foreach (var h in halos) if (h != null) h.transform.rotation = rot;
        }

        /// <summary>岬のシーン（Cape_ で始まる名前。試し用のシーンも）か。町の写しから作ったシーンなので、町の切り替えのキー（G・K・L・O）が残っている。岬では、何もしない（2026-12-31。Phase 4 段2 その3 の D2）。</summary>
        public static bool CapeScene => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Cape_", System.StringComparison.Ordinal);

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            if ((kb.lKey.wasPressedThisFrame || kb.oKey.wasPressedThisFrame || kb.gKey.wasPressedThisFrame) && CapeScene) return;
            if (kb.lKey.wasPressedThisFrame) lightsOn = !lightsOn;
            if (kb.oKey.wasPressedThisFrame) halosOn = !halosOn;
            if (kb.gKey.wasPressedThisFrame && shopLight != null) shopLight.SetActive(!shopLight.activeSelf);
        }
    }
}
