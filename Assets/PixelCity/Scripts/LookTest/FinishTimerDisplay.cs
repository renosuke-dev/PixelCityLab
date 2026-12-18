using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その1c）：海辺の町の競技場の、電光のタイマーの表示（数字・文字なし）を、あらかじめ用意したコマの絵の切り替えで動かす。
    /// - 版：T1 光の点の列（点が左から右へ増え、横の丸い灯りが一定の速さで点滅）／T2 円の光の点（目盛りのない円の上を、光の点が回る）／T3 上下2本の帯（上が伸び、下は止まったまま）。
    /// - キー ^（− の右。英字の配列では =）で T1 → T2 → T3 → T1。再生の始めは index の版（T1）。形は同じで、表示の絵だけを替える。
    /// - 表示の面は、タイマーの形の2つ目の材質（URP/Lit の発光）。絵は 3つの版（列）×8コマ（行）を1枚に並べた物で、版とコマに合わせて、
    ///   絵の位置のずらし（_BaseMap_ST。URP/Lit は発光の絵にも同じずらしを使う）を MaterialPropertyBlock で変える（材質のアセットは変えない。毎フレームの処理は、コマが替わる時だけ）。
    /// このコンポーネントは、タイマーの物に付く。キー 0（StadiumFinishToggle）は、タイマーごと出す・消す。
    /// </summary>
    public class FinishTimerDisplay : MonoBehaviour
    {
        [Serializable]
        public class Version
        {
            public string label;
            [Tooltip("絵の中の列（0 から）")] public int column;
            public int frames = 8;
            [Tooltip("1コマの秒数")] public float seconds = 0.5f;
        }

        public Version[] versions = new Version[0];
        [Tooltip("出している版（再生の始めの状態）")] public int index;
        [Tooltip("表示の面の材質の番号（形の2つ目の材質）")] public int displaySlot = 1;
        [Tooltip("絵の中の、1つの版・1コマの区画の大きさ（絵の幅・高さに対する割合）")] public Vector2 step = new Vector2(72f / 256f, 24f / 256f);
        public Renderer target;
        public bool showLabel = true;

        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        MaterialPropertyBlock _mpb;
        int _shown = -1;

        void Start() { _shown = -1; Tick(); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && versions.Length > 0 && kb.equalsKey.wasPressedThisFrame)
            {
                index = (index + 1) % versions.Length; _shown = -1;
                Debug.Log("[PixelCity] 電光のタイマーの表示：" + Label + "（キー ^）");
            }
            Tick();
        }

        void Tick()
        {
            if (versions.Length == 0) return;
            int vi = Mathf.Clamp(index, 0, versions.Length - 1); var v = versions[vi];
            int f = Mathf.FloorToInt(Time.time / Mathf.Max(0.05f, v.seconds)) % Mathf.Max(1, v.frames);
            int key = vi * 1000 + f; if (key == _shown) return;
            _shown = key; Show(vi, f);
        }

        /// <summary>版 version のコマ frame を出す（編集中の撮影・測定からも呼ぶ。再生中は、次のコマで時刻のコマに戻る）。</summary>
        public void Show(int version, int frame)
        {
            if (target == null || versions.Length == 0) return;
            var v = versions[Mathf.Clamp(version, 0, versions.Length - 1)];
            _mpb ??= new MaterialPropertyBlock();
            _mpb.Clear();
            _mpb.SetVector(BaseMapST, new Vector4(1f, 1f, v.column * step.x, Mathf.Clamp(frame, 0, v.frames - 1) * step.y));
            target.SetPropertyBlock(_mpb, displaySlot);
        }

        /// <summary>表示の絵のずらしを外す（材質のまま＝T1 の1コマ目）。</summary>
        public void Clear() { if (target != null) target.SetPropertyBlock(null, displaySlot); _shown = -1; }

        public string Label => versions.Length == 0 ? "" : versions[Mathf.Clamp(index, 0, versions.Length - 1)].label;

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying || versions.Length == 0) return;
            GUI.Label(new Rect(10, Screen.height - 102, 760, 24), "電光のタイマーの表示：" + Label + "（^）");
        }
    }
}
