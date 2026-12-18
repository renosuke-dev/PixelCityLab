using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その1b 本部テントの作り方の比べ）：海辺の町の競技場の本部テントを、同じ位置・同じ向きで、
    /// キー −（マイナス。0 の右）で順に切り替える（V0 → V1 → … → 最後の版 → V0）。2つの版を同時に出さない。再生の始めは index の版（2026-12-19 その1c から V4。本人の決定）。
    /// 版ごとに「出す物」を並べる（版のテントと、版によっては机と椅子）。ほかの版の物は消す。
    /// このコンポーネントは、版の物の親（フィニッシュ一式の根の子）に付く。キー 0（StadiumFinishToggle）は、この親ごと出す・消す。
    /// </summary>
    public class HqTentVersions : MonoBehaviour
    {
        [Serializable]
        public class Version
        {
            public string label;
            [Tooltip("この版で出す物（ほかの版の物は消す）")] public GameObject[] show = new GameObject[0];
        }

        public Version[] versions = new Version[0];
        [Tooltip("出している版（再生の始めの状態）")] public int index;
        public bool showLabel = true;

        void Start() => Apply();

        void Update()
        {
            var kb = Keyboard.current; if (kb == null || versions.Length == 0) return;
            if (kb.minusKey.wasPressedThisFrame)
            {
                index = (index + 1) % versions.Length; Apply();
                Debug.Log("[PixelCity] 本部テントの版：" + versions[index].label + "（キー −）");
            }
        }

        /// <summary>今の index の版だけを出す（編集中にも、撮影・測定の処理から呼ぶ）。</summary>
        public void Apply()
        {
            if (versions.Length == 0) return;
            index = Mathf.Clamp(index, 0, versions.Length - 1);
            foreach (var v in versions) foreach (var g in v.show) if (g != null) g.SetActive(false);
            foreach (var g in versions[index].show) if (g != null) g.SetActive(true);
        }

        public void Set(int i) { index = i; Apply(); }

        public string Label => versions.Length == 0 ? "" : versions[Mathf.Clamp(index, 0, versions.Length - 1)].label;

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying || versions.Length == 0) return;
            GUI.Label(new Rect(10, Screen.height - 52, 700, 24), "本部テントの版：" + Label + "（−）");
        }
    }
}
