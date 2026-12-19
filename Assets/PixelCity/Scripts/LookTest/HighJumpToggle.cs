using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その2 高跳び）：海辺の町の競技場の高跳びを、キー ^（日本語の配列で − の右。Input System の Equals）で、
    /// 今の物（マットだけ）／新しい物（マット・支柱2本・バー・助走面）に切り替える。2つを同時に出さない。再生の始めは「新しい物」（showNew）。
    /// このコンポーネントは、高跳びの一式の根（段2の設備の子）に付く。今の物と新しい物は、根の子。
    /// 2026-12-19（その2b。本人が新しい物に決めた）から、どこにも付けていない（キー ^ は空き）。ファイルは残す。
    /// </summary>
    public class HighJumpToggle : MonoBehaviour
    {
        [Tooltip("今の物（段2のマットだけ）")] public GameObject[] oldSet = new GameObject[0];
        [Tooltip("新しい物（マット・支柱・バー・助走面）")] public GameObject[] newSet = new GameObject[0];
        [Tooltip("新しい物を出しているか（再生の始めの状態）")] public bool showNew = true;
        public bool showLabel = true;

        void Start() => Apply();

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.equalsKey.wasPressedThisFrame) { showNew = !showNew; Apply(); Debug.Log("[PixelCity] 競技場の高跳び：" + Label + "（キー ^）"); }
        }

        /// <summary>今の showNew のとおりに出す・消す（編集中にも、撮影・測定の処理から呼ぶ）。</summary>
        public void Apply()
        {
            foreach (var g in oldSet) if (g != null) g.SetActive(!showNew);
            foreach (var g in newSet) if (g != null) g.SetActive(showNew);
        }

        public void Set(bool newOne) { showNew = newOne; Apply(); }

        public string Label => showNew ? "新しい物（マット・支柱・バー・助走面）" : "今の物（マットだけ）";

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            GUI.Label(new Rect(10, Screen.height - 102, 700, 24), "競技場の高跳び：" + Label + "（^）");
        }
    }
}
