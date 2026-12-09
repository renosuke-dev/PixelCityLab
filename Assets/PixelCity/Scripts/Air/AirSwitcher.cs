using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-09 空気感と地面（試験用のシーン AirGround_Town）：塊ごとの候補を、再生中にキーで切り替える。
    /// 3：かすみ（F0 → F1 → F2）、4：空中の粒（P0 → P1 → P2）、5：地面の足し物（今 → G1 → G2 → G3）、6：足元の小物（今 → S1 → S2）、7：色調整（T0 → T1 → T2 → T3）、8：全部入り ⇔ 新しい標準（全部を切る）。
    /// 左下に、今の候補を出す（H で消す。NewTownViews の表示と同じキー）。
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class AirSwitcher : MonoBehaviour
    {
        public AirFog fog;
        public AirMotes motes;
        public AirTone tone;
        [Tooltip("地面の足し物：G1・G2・G3 の親（今＝全部を隠す）")] public GameObject[] ground = new GameObject[0];
        [Tooltip("足元の小物：S1・S2 の親（今＝全部を隠す）")] public GameObject[] props = new GameObject[0];
        public int groundLevel, propLevel;
        public bool showLabel = true;

        public void SetGround(int lv) { groundLevel = lv; for (int i = 0; i < ground.Length; i++) if (ground[i] != null) ground[i].SetActive(i + 1 == lv); }
        public void SetProps(int lv) { propLevel = lv; for (int i = 0; i < props.Length; i++) if (props[i] != null) props[i].SetActive(i + 1 == lv); }

        /// <summary>★全部入りの仮の組み合わせ（塊E）：F1・P1・G2・S1・T2。</summary>
        public static readonly int[] AllIn = { 1, 1, 2, 1, 2 };
        int[] _lastAllIn;

        /// <summary>5つをまとめて（かすみ・粒・地面・小物・色調整）。</summary>
        public void SetAll(int f, int p, int g, int s, int t)
        {
            if (fog != null) fog.level = (AirFog.Level)f; if (motes != null) motes.level = (AirMotes.Level)p;
            SetGround(g); SetProps(s); if (tone != null) tone.level = (AirTone.Level)t;
        }
        public int[] Levels() => new[] { fog != null ? (int)fog.level : 0, motes != null ? (int)motes.level : 0, groundLevel, propLevel, tone != null ? (int)tone.level : 0 };

        void Start()
        {
            SetGround(groundLevel); SetProps(propLevel);
            // ビルドの重さの計測用：起動の引数 -airLevels f,p,g,s,t（例 0,0,0,0,0 で新しい標準と同じ）
            var args = System.Environment.GetCommandLineArgs(); int ai = System.Array.IndexOf(args, "-airLevels");
            if (ai >= 0 && ai + 1 < args.Length) { var v = args[ai + 1].Split(','); if (v.Length == 5) SetAll(int.Parse(v[0]), int.Parse(v[1]), int.Parse(v[2]), int.Parse(v[3]), int.Parse(v[4])); }
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit3Key.wasPressedThisFrame && fog != null) fog.level = (AirFog.Level)(((int)fog.level + 1) % 3);
            if (kb.digit4Key.wasPressedThisFrame && motes != null) motes.level = (AirMotes.Level)(((int)motes.level + 1) % 3);
            if (kb.digit5Key.wasPressedThisFrame) SetGround((groundLevel + 1) % (ground.Length + 1));
            if (kb.digit6Key.wasPressedThisFrame) SetProps((propLevel + 1) % (props.Length + 1));
            if (kb.digit7Key.wasPressedThisFrame && tone != null) tone.level = (AirTone.Level)(((int)tone.level + 1) % 4);
            if (kb.digit8Key.wasPressedThisFrame) // 全部入り ⇔ 新しい標準（全部を切る）
            {
                var cur = Levels();
                if (cur.Any(x => x != 0)) { _lastAllIn = cur; SetAll(0, 0, 0, 0, 0); }
                else { var l = _lastAllIn ?? AllIn; SetAll(l[0], l[1], l[2], l[3], l[4]); }
            }
            if (kb.hKey.wasPressedThisFrame) showLabel = !showLabel;
        }

        static string G(int lv) => lv == 0 ? "今" : "G" + lv;
        static string S(int lv) => lv == 0 ? "今" : "S" + lv;

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            string t = $"かすみ {(fog != null ? fog.level.ToString() : "-")}（3）／粒 {(motes != null ? motes.level.ToString() : "-")}（4）／地面 {G(groundLevel)}（5）／足元の小物 {S(propLevel)}（6）／色調整 {(tone != null ? tone.level.ToString() : "-")}（7）／全部入り⇔標準（8）";
            GUI.Label(new Rect(10, Screen.height - 54, 1200, 24), t);
        }
    }
}
