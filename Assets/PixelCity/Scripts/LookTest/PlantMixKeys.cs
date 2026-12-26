using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 試し6b 草木の組み合わせ）：見本のシーンだけに置く。F1〜F9（NewTownViews）に続けて、組み合わせ A・B を見るキー。
    /// F10：組み合わせ A、F11：組み合わせ B（固定アングルか近くかは、そのまま）、F12：固定アングル ↔ 近く（今・計算・A・B の、どれを見ているときも）。
    /// </summary>
    public class PlantMixKeys : MonoBehaviour
    {
        public NewTownViews views;
        [Tooltip("固定アングルの視点の番号：今、計算、A、B")] public int[] far = { 0, 1, 10, 11 };
        [Tooltip("近くの視点の番号：今、計算、A、B")] public int[] near = { 2, 3, 12, 13 };

        void Update()
        {
            var kb = Keyboard.current; if (views == null || kb == null) return;
            bool close = System.Array.IndexOf(near, views.view) >= 0;
            if (kb.f10Key.wasPressedThisFrame) views.Set(close ? near[2] : far[2]);
            if (kb.f11Key.wasPressedThisFrame) views.Set(close ? near[3] : far[3]);
            if (kb.f12Key.wasPressedThisFrame) { int i = System.Array.IndexOf(close ? near : far, views.view); if (i < 0) i = 2; views.Set(close ? far[i] : near[i]); }
        }
    }
}
