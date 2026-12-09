using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-09 車の窓とミラー 塊A：車のドアミラー（車の Prefab の子 "ドアミラー"）。
    /// 「ミラーあり」と「ミラーなし」を比べるため、再生中に M キーで、全部の車のミラーの表示を切り替える（標準は「ミラーあり」）。
    /// あとから現れる車（街の暮らしで走り出す車）にも、今の切り替えを当てる。
    /// 車のライトの光の輪（PropGlows）は、車の外枠からライトの位置を決めるので、この部品を外枠に入れない。
    /// </summary>
    [DisallowMultipleComponent]
    public class VehicleMirror : MonoBehaviour
    {
        public static bool Show = true;
        static readonly HashSet<VehicleMirror> s_all = new HashSet<VehicleMirror>();
        static int s_frame = -1;

        public static int Count => s_all.Count;

        public static void SetVisible(bool show)
        {
            Show = show;
            foreach (var m in s_all) if (m != null) m.Apply();
        }

        void OnEnable() { s_all.Add(this); Apply(); }
        void OnDisable() => s_all.Remove(this);

        void Apply()
        {
            var r = GetComponent<MeshRenderer>();
            if (r != null) r.enabled = Show;
        }

        void Update()
        {
            if (!Application.isPlaying || s_frame == Time.frameCount) return;
            var kb = Keyboard.current;
            if (kb == null || !kb.mKey.wasPressedThisFrame) return;
            s_frame = Time.frameCount;
            SetVisible(!Show);
        }

        void OnGUI()
        {
            // 切り替えた直後の1秒だけ、左下に今の状態を出す（どの車の分かは関係ないので、1台だけが描く）
            if (!Application.isPlaying || Time.frameCount - s_frame > 60 || s_frame < 0) return;
            foreach (var m in s_all) { if (m != this) return; break; }
            GUI.Label(new Rect(10, Screen.height - 30, 600, 24), $"ドアミラー：{(Show ? "あり" : "なし")}（M）");
        }
    }
}
