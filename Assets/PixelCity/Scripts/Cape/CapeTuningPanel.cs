using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4b）：岬の調整の画面の、帯とスライダー。CapeTuning が、再生中に足し、帯を開いている間だけ動かす（閉じている間は、何も描かず、何も計算しない）。
    /// - 描くのは IMGUI。マウスは、Input System から読む（このプロジェクトの入力の設定〔Input System だけ〕では、IMGUI のボタンとスライダーに、マウスが届かないため）。
    /// - 画面の左か右の端の、細い帯。組は 8つ。押した組だけが開く。大きさは、画面の高さ 720 を基準に、画面に合わせる。
    /// - スライダーの白い細い線＝はじめの値、だいだい色の細い線＝保存してある値。
    /// - マウスが帯の上にある間と、スライダーをつかんでいる間は、ホイールでカメラが寄らない（CapeWalker.mouseBusy）。
    /// </summary>
    public sealed class CapeTuningPanel : MonoBehaviour
    {
        const float W = 300f, Pad = 10f, RowH = 38f, HeadH = 21.5f; /* 段2 その4：組が10になったので、少しつめた（いちばん多い「明かり」7行でも、下のボタンに重ならない） */
        [NonSerialized] public CapeTuning tuning; [NonSerialized] public bool right;
        /// <summary>押せる所：組の名前（group）、数字の行（item。track がスライダー）、ボタン（text）。座標は、画面の高さを 720 としたとき。左上が 0。</summary>
        public sealed class Zone { public Rect rect, track; public int group = -1; public CapeTuning.Item item; public string text; public Action click; }
        public readonly List<Zone> Zones = new List<Zone>(); Zone _held; float _hintY;
        GUIStyle _title, _text, _small, _value, _range, _head, _button; Texture2D _white; Vector2 _mouse;
        static readonly Color Back = new Color(0.05f, 0.05f, 0.10f, 0.88f), Orange = new Color(1f, 0.68f, 0.32f), Dim = new Color(0.62f, 0.62f, 0.70f), Line = new Color(1f, 1f, 1f, 0.14f);

        const string Locked = "今までの光（16:30）では、動かせない。メニュー「光を見比べる」で、日没直後の光にすると、動かせる";
        static float Scale => Screen.height / 720f;
        /// <summary>帯の場所。</summary>
        public Rect Area => new Rect(right ? Screen.width / Scale - W : 0f, 0f, W, 720f);
        /// <summary>値 v の、スライダーの上の場所（横）。</summary>
        public static float At(Zone z, float v) => z.track.x + 5f + (z.track.width - 10f) * Mathf.InverseLerp(z.item.min, z.item.max, v);

        void Awake() => useGUILayout = false;
        void OnEnable() { _held = null; if (tuning != null) Lay(); }
        void OnDestroy() { if (_white != null) Destroy(_white); }

        // ================= 場所 =================
        void Lay()
        {
            Zones.Clear(); var a = Area; float x = a.x + Pad, w = W - 2f * Pad, y = 78f; void Button(Rect r, string text, Action click) => Zones.Add(new Zone { rect = r, text = text, click = click }); Button(new Rect(a.xMax - Pad - 104f, 6f, 104f, 24f), right ? "◀ 左の端へ" : "右の端へ ▶", () => right = !right);
            for (int g = 0; g < CapeTuning.Groups.Length; g++)
            {
                int k = g; Zones.Add(new Zone { rect = new Rect(x, y, w, HeadH - 3f), group = g, click = () => tuning.Group = k }); y += HeadH; if (g != tuning.Group) continue;
                foreach (var i in tuning.Items) if (i.group == CapeTuning.Groups[g]) { Zones.Add(new Zone { rect = new Rect(x, y, w, RowH), track = new Rect(x + 40f, y + 19f, w - 80f, 18f), item = i }); y += RowH; } y += 4f;
            }
            y = 720f - 150f; _hintY = y; y += 52f; Button(new Rect(x, y, w, 26f), "この組を、保存してある値に戻す", () => tuning.ResetGroup(tuning.Group)); y += 30f; Button(new Rect(x, y, w, 26f), "全部を、はじめの値に戻す", tuning.ResetAll); y += 30f; Button(new Rect(x, y, w, 30f), tuning.Unsaved > 0 ? $"保存（{tuning.Unsaved}個の変更）" : "保存", () => tuning.Save());
        }

        // ================= マウス =================
        void Update()
        {
            var m = Mouse.current; bool over = false; if (m != null)
            {
                var p = m.position.ReadValue(); _mouse = new Vector2(p.x, Screen.height - p.y) / Scale; over = Area.Contains(_mouse); if (m.leftButton.wasPressedThisFrame) { _held = Zones.Find(z => z.item != null ? new Rect(z.track.x - 6f, z.track.y - 3f, z.track.width + 12f, z.track.height + 6f).Contains(_mouse) : z.rect.Contains(_mouse)); }
                if (_held != null && _held.item != null && m.leftButton.isPressed) tuning.Set(_held.item, Mathf.Lerp(_held.item.min, _held.item.max, Mathf.InverseLerp(_held.track.x + 5f, _held.track.xMax - 5f, _mouse.x)));
                if (!m.leftButton.isPressed && _held != null) { var z = _held; _held = null; if (z.click != null && z.rect.Contains(_mouse)) z.click(); }
            }
            var w = tuning.walker; if (w != null) { w.mouseBusy = over || _held != null; w.coverHelp = !right; } Lay();
        }

        // ================= 描く =================
        void Styles()
        {
            if (_title != null) return; _white = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave }; _white.SetPixel(0, 0, Color.white); _white.Apply();
            GUIStyle T(int size, TextAnchor a, FontStyle f = FontStyle.Normal, bool wrap = false) => new GUIStyle { fontSize = size, alignment = a, fontStyle = f, wordWrap = wrap, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            _title = T(17, TextAnchor.MiddleLeft, FontStyle.Bold); _text = T(14, TextAnchor.MiddleLeft); _range = T(14, TextAnchor.MiddleRight); _value = T(15, TextAnchor.MiddleRight, FontStyle.Bold); _small = T(13, TextAnchor.UpperLeft, FontStyle.Normal, true); _head = T(15, TextAnchor.MiddleLeft, FontStyle.Bold); _button = T(14, TextAnchor.MiddleCenter);
        }
        void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, _white); GUI.color = Color.white; }
        static void Say(Rect r, string s, GUIStyle st, Color c) { GUI.color = c; st.Draw(r, s, false, false, false, false); GUI.color = Color.white; }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return; Styles(); var keep = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f)); var a = Area; string hint = null; float x = a.x + Pad, w = W - 2f * Pad; int n = tuning.Unsaved; Fill(a, Back); Fill(new Rect(right ? a.x : a.xMax - 1f, 0f, 1f, 720f), Line); Say(new Rect(x, 6f, 160f, 24f), "調整の画面", _title, Color.white);
            Say(new Rect(x, 32f, w, 20f), "見ている値：" + (tuning.ShowSaved ? "保存してある値" : "動かした値") + "（X で切り替え）", _text, tuning.ShowSaved ? Orange : Color.white); Say(new Rect(x, 52f, w, 20f), tuning.ShowSaved ? "もう一度 X を押すと、動かせます" : n == 0 ? "保存していない変更：なし" : $"保存していない変更：{n}個", _text, n > 0 ? Orange : Dim);
            foreach (var z in Zones)
            {
                bool over = _held == null ? z.rect.Contains(_mouse) : _held.rect == z.rect; var r = z.rect;
                if (z.group >= 0) { bool open = z.group == tuning.Group, live = tuning.Live(z.group); if (over && !live) hint = Locked; Fill(r, open ? new Color(1f, 0.68f, 0.32f, 0.30f) : new Color(1f, 1f, 1f, over ? 0.18f : 0.08f)); Say(new Rect(r.x + 8f, r.y, r.width - 16f, r.height), (open ? "▼ " : "▶ ") + CapeTuning.Groups[z.group] + (live ? "" : "（動かせない）"), _head, live ? Color.white : Dim); continue; }
                if (z.item == null) { Fill(r, new Color(1f, 1f, 1f, over ? (_held != null ? 0.40f : 0.26f) : 0.14f)); Say(r, z.text, _button, Color.white); continue; }
                var i = z.item; var s = z.track; bool can = tuning.Live(i) && !tuning.ShowSaved, moved = i.shown != i.saved; if (over) hint = tuning.Live(i) ? i.what : i.group == "海" ? "「海 B＋動く水」のときだけ、動かせる" : Locked; Say(new Rect(r.x + 2f, r.y, r.width - 90f, 20f), i.name, _text, can ? Color.white : Dim); Say(new Rect(r.xMax - 122f, r.y, 120f, 20f), i.Text(i.shown) + i.unit, _value, !can ? Dim : moved ? Orange : Color.white);
                Say(new Rect(r.x + 2f, s.y, 38f, 18f), i.Text(i.min), _text, Dim); Say(new Rect(s.xMax, s.y, 38f, 18f), i.Text(i.max), _range, Dim); Fill(new Rect(s.x, s.y + 7f, s.width, 4f), new Color(1f, 1f, 1f, over ? 0.32f : 0.22f)); Fill(new Rect(At(z, i.first) - 0.5f, s.y + 1f, 1f, 16f), Color.white); if (i.saved != i.first) Fill(new Rect(At(z, i.saved) - 0.5f, s.y + 1f, 1f, 16f), Orange); Fill(new Rect(At(z, i.shown) - 4f, s.y + 2f, 8f, 14f), !can ? Dim : moved ? Orange : new Color(0.92f, 0.92f, 1f));
            }
            Fill(new Rect(x, _hintY - 6f, w, 1f), Line); Say(new Rect(x, _hintY - 2f, w, 52f), hint ?? tuning.Message, _small, hint != null ? Color.white : Orange); GUI.matrix = keep;
        }
    }
}
