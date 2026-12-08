using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 塊A-5（2026-12-08 Phase 2 光の反映）：夜、街灯の下の地面を照らす候補を切り替える（試験用のシーン Scenes/Candidates/LampTest_Town.unity だけ。標準には入れない）。
    /// 0 今のまま（灯具が光って見えるだけ）、1 明るい絵（街灯の下の地面に、丸い明るい絵を重ねる。光源なし）、2 本物の光源（カメラに近い8本）、3 本物の光源（全部）。影は付けない。
    /// 再生中：L キーで次の候補。左上に名前を出す。再生を始めると夜（21:00）の光になる（nightOnPlay）。
    /// </summary>
    public class LampLightTest : MonoBehaviour
    {
        public enum Mode { 今のまま = 0, 明るい絵 = 1, 光源_近い8本 = 2, 光源_全部 = 3 }
        public Mode mode = Mode.今のまま;
        public GameObject decals;
        public GameObject lightsNear, lightsFar;
        public bool showLabel = true;

        [Tooltip("再生を始めたら、夜（21:00）の光にする（シーンに保存してあるのは夕方 16:30 の光のため）")] public bool nightOnPlay = true;

        void Start()
        {
            if (!Application.isPlaying || !nightOnPlay) return;
            GameObject windows = null;
            foreach (var g in gameObject.scene.GetRootGameObjects()) if (g.name == "窓の明かり") windows = g;
            LightCandidates.Apply(TownSun.At(TownSun.NightHour), RenderSettings.sun, null, default, windows);
        }
        void OnEnable() => Apply();
        void OnValidate() { if (isActiveAndEnabled) Apply(); }

        public void Apply()
        {
            if (decals != null) decals.SetActive(mode == Mode.明るい絵);
            if (lightsNear != null) lightsNear.SetActive(mode == Mode.光源_近い8本 || mode == Mode.光源_全部);
            if (lightsFar != null) lightsFar.SetActive(mode == Mode.光源_全部);
        }

        public void Set(Mode m) { mode = m; Apply(); }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.lKey.wasPressedThisFrame) Set((Mode)(((int)mode + 1) % 4));
        }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            GUI.Label(new Rect(10, 10, 600, 24), $"街灯の下を照らす候補：{mode}（L で次へ）");
        }
    }
}
