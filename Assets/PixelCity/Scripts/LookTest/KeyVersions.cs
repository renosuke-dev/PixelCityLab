using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-19（指示：Phase 2 陸上競技場 その3c-1 北側のつなぎ）：同じ場所に置いた物の「版」を、1つのキーで順に切り替える（2つの版を同時に出さない）。
    /// HqTentVersions（本部テントの版。キー −）と同じ作りで、キーと、画面の下の表示の行を、選べるようにした物。
    /// 北の階段の手すり：A（C# だけで作った簡単な手すり）→ B（ChatGPT のスクリプトを Blender 5.2.5 で動かした手すり）→ B の遠くの形 → A …（キー @。JIS 配列で P の右。US 配列では [）。
    /// </summary>
    public class KeyVersions : MonoBehaviour
    {
        [Serializable]
        public class Version
        {
            public string label;
            [Tooltip("この版で出す物（ほかの版の物は消す）")] public GameObject[] show = new GameObject[0];
        }

        public string title = "版";
        public Key key = Key.LeftBracket;
        [Tooltip("キーの名前（画面の表示）")] public string keyLabel = "@";
        [Tooltip("画面の下からの表示の位置（画素）")] public int labelRow = 174; // 2026-12-22：126・150 は、ほかの表示が使う（ScreenLabel）
        public Version[] versions = new Version[0];
        [Tooltip("出している版（再生の始めの状態）")] public int index;
        public bool showLabel = true;

        void Start() => Apply();

        void Update()
        {
            var kb = Keyboard.current; if (kb == null || versions.Length == 0) return;
            if (kb[key].wasPressedThisFrame)
            {
                index = (index + 1) % versions.Length; Apply();
                Debug.Log($"[PixelCity] {title}：{versions[index].label}（キー {keyLabel}）");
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
            ScreenLabel.Bottom("版 " + title, labelRow, 900, $"{title}：{Label}（{keyLabel}）");
        }
    }
}
