using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-28（指示：Phase 4 段1 その1f B 試し8 人と物の大きさの比を、歩いて比べる）：試し用のシーン（Cape_T8_Scale）だけで使う。
    /// キー 1・2・3 で、人の大きさ（操作する人物と、立っている2人）を切り替える。岬の物（崖・草木・建物・柵・階段）は、動かさない。
    /// 1＝前の大きさ（背丈 1P）、2＝0.85倍、3＝0.7倍（2026-12-28 から、岬の今の大きさ）。再生すると、1 で始まる。
    /// 人を 0.7倍にすると、3人称視点では、人物を画面で同じ大きさに写すので、物が 1.43倍に見える。
    /// 歩く速さ・カメラの距離・物にぶつかる半径・歩幅は、CapeWalker.SetScale が、いっしょに変える。
    /// </summary>
    public class CapeScaleSwitch : MonoBehaviour
    {
        public CapeWalker walker;
        [Tooltip("いっしょに大きさを変える、立っている人")] public Transform[] others = new Transform[0];
        public float[] scales = { 1f, 0.85f, 0.7f };
        public string[] names = { "比1（前の大きさ）", "比2（人 0.85倍）", "比3（人 0.7倍。今の岬）" };

        public int Index { get; private set; }

        void Start() => Set(0);

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Set(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Set(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Set(2);
        }

        public void Set(int i)
        {
            Index = Mathf.Clamp(i, 0, scales.Length - 1); foreach (var t in others) if (t != null) t.localScale = Vector3.one * scales[Index];
            walker.SetScale(scales[Index]); walker.note = $"1・2・3：人と物の大きさの比（今：{names[Index]}）";
        }
    }
}
