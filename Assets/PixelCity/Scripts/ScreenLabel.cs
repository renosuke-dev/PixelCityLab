using System.Collections.Generic;
using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-22（指示：Phase 2 陸上競技場 その8）：再生中の画面の、キーの表示（1行の文）を描く所。どの行にも、1つの表示だけを置く。
    /// 画面の下の行（下の端からの画素）：28 競技場のフィニッシュ一式（0）／54 空気感の候補（3〜8）／78 板の計算（9）／102 練習の風景（^）／126 本部テントの版（−）／150 ドアミラー（M。切り替えた直後だけ）。
    /// 画面の上の行：10 位置とボケ（NewTownViews。長くて入らないときは 2行に折る）／その下（TopNext）人物の目線など。
    /// エディタでは、描いた四角と文を覚える（重なり・はみ出しを、確かめの処理が読む）。
    /// </summary>
    public static class ScreenLabel
    {
        public const float RowHeight = 24f;
        public const int Finish = 28, Air = 54, BoardGpu = 78, Practice = 102, HqTent = 126, Mirror = 150;

        /// <summary>画面の上の、位置の表示の、次の行の上の端（1行なら 34 のまま）。</summary>
        public static float TopNext { get; private set; } = 34f;

        public struct Item { public Rect rect; public string text; public float need; public int frame; }
        /// <summary>描いた表示（エディタだけ。確かめ用）。</summary>
        public static readonly Dictionary<string, Item> Drawn = new Dictionary<string, Item>();

        public static void Bottom(string id, int row, float width, string text) => Draw(id, new Rect(10, Screen.height - row, width, RowHeight), text);

        /// <summary>画面のいちばん上の行。画面の幅に入らないときは、折った行の高さまで広げ、次の行を下げる。</summary>
        public static void Top(string id, string text)
        {
            float w = Screen.width - 20f, h = Mathf.Max(RowHeight, GUI.skin.label.CalcHeight(new GUIContent(text), w));
            TopNext = 10f + h; Draw(id, new Rect(10, 10, w, h), text);
        }
        public static void TopHidden() => TopNext = 34f;

        public static void Draw(string id, Rect rect, string text)
        {
#if UNITY_EDITOR
            if (Event.current.type == EventType.Repaint) Drawn[id] = new Item { rect = rect, text = text, need = GUI.skin.label.CalcHeight(new GUIContent(text), rect.width), frame = Time.frameCount };
#endif
            GUI.Label(rect, text);
        }
    }
}
