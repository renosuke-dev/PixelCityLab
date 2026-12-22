using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-18（指示：Phase 2 陸上競技場の雰囲気 その1 フィニッシュ一式）：海辺の町の競技場に足した物（周回板と鐘・フィニッシュポスト・本部席）を、キー 0 で出す・消す。
    /// 消すと、フィニッシュの外へ動かした人物を、スタンドの元の位置と向きに戻す（足す前の見た目）。再生の始めは「出す」。
    /// このコンポーネントは、足した物の親（フィニッシュ一式の根）に付く。足した物は子なので、根は消さない（キーを受け続けるため）。
    /// </summary>
    public class StadiumFinishToggle : MonoBehaviour
    {
        [Tooltip("出す・消す物（根の子）")] public GameObject[] added = new GameObject[0];
        [Tooltip("動かした人物（競技場の確かめ用の人物の1人）")] public Transform person;
        public Vector3 personOnPosition, personOffPosition;
        public Quaternion personOnRotation = Quaternion.identity, personOffRotation = Quaternion.identity;
        [Tooltip("出しているか（再生の始めの状態）")] public bool shown = true;
        public bool showLabel = true;

        void Start() => Apply();

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit0Key.wasPressedThisFrame) { shown = !shown; Apply(); Debug.Log("[PixelCity] 競技場のフィニッシュ一式：" + (shown ? "出す" : "消す（足す前）") + "（キー 0）"); }
        }

        /// <summary>今の shown のとおりに、出す・消すと、人物の位置をそろえる（編集中にも、撮影の処理から呼ぶ）。</summary>
        public void Apply()
        {
            foreach (var g in added) if (g != null) g.SetActive(shown);
            if (person != null)
            {
                if (shown) person.SetPositionAndRotation(personOnPosition, personOnRotation);
                else person.SetPositionAndRotation(personOffPosition, personOffRotation);
            }
        }

        public void Set(bool on) { shown = on; Apply(); }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            ScreenLabel.Bottom("フィニッシュ一式", ScreenLabel.Finish, 600, "競技場のフィニッシュ一式：" + (shown ? "出す" : "消す（足す前）") + "（0）");
        }
    }
}
