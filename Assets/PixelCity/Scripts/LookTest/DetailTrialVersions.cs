using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-23（指示：Phase 2 人の目線での描き込みの試し）：住宅 1棟・東口の門 C2・人の橋の、描き込みの版（P0 今のまま → PA → PB → PC）を、キー 1 で、まとめて切り替える。
    /// - P0 の物は消さずに、描くのだけを止める（forceRenderingOff。シーンには保存されない）。版の物は、同じ位置に置いて、選んだ物だけを出す。
    /// - 住宅は、キー T（決まった作り／今の建物）で「今の建物」にしている間は、版の物も出さない（P0 の物が出ているときだけ、版に差し替える）。
    /// - PC は住宅だけ。門と橋は、PC のときは PB を出す。
    /// </summary>
    public class DetailTrialVersions : MonoBehaviour
    {
        [Serializable]
        public class Item
        {
            public string name;
            [Tooltip("今のままの物（P0）。この物が消えているとき（キー T）は、版の物も出さない")] public GameObject p0;
            [Tooltip("P0 のうち、版を出すときに描くのを止める物")] public Renderer[] hide = new Renderer[0];
            [Tooltip("版の物（PA・PB・PC の順）")] public GameObject[] versions = new GameObject[0];
        }

        public static readonly string[] Labels = { "P0 今のまま", "PA 絵の描き込みを足す", "PB PA＋形の細部", "PC 住宅は前の建物の絵（門と橋は PB のまま）" };
        public Key key = Key.Digit1;
        public string keyLabel = "1";
        [Tooltip("画面の下からの表示の位置（画素）")] public int labelRow = 198;
        public Item[] items = new Item[0];
        [Tooltip("出している版（0＝P0）")] public int index;
        public bool showLabel = true;

        void Start() => Apply();
        void OnDisable() { foreach (var it in items) foreach (var r in it.hide) if (r != null) r.forceRenderingOff = false; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[key].wasPressedThisFrame) { Set((index + 1) % Labels.Length); Debug.Log($"[PixelCity] 描き込みの試し：{Labels[index]}（キー {keyLabel}）"); }
        }
        void LateUpdate() => Apply(); // キー T で P0 の物が消えた・出たのに合わせる

        public void Set(int i) { index = Mathf.Clamp(i, 0, Labels.Length - 1); Apply(); }

        /// <summary>今の index の版だけを出す（編集中にも、撮影・測定の処理から呼ぶ）。</summary>
        public void Apply()
        {
            foreach (var it in items)
            {
                int v = Mathf.Min(index, it.versions.Length); bool on = v > 0 && it.p0 != null && it.p0.activeInHierarchy;
                foreach (var r in it.hide) if (r != null && r.forceRenderingOff != on) r.forceRenderingOff = on;
                for (int i = 0; i < it.versions.Length; i++) { var g = it.versions[i]; bool s = on && i == v - 1; if (g != null && g.activeSelf != s) g.SetActive(s); }
            }
        }

        void OnGUI() { if (showLabel && Application.isPlaying) ScreenLabel.Bottom("版 描き込みの試し", labelRow, 900, $"描き込みの試し（住宅 W08・東口の門・人の橋）：{Labels[index]}（{keyLabel}）"); }
    }
}
