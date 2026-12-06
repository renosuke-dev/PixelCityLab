using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 画面の表示（E5：各住民が今なにを、なぜ選んだか）。標準の IMGUI で描く（パッケージを足さないため）。
    /// - 住民の頭の上：名前、今の行動、選んだ理由（点数の内訳の大きい順に3つ）、空腹と疲労。
    /// - 左上：時刻、速さ、店と職場の営業状態、操作のボタン。
    /// - 左下：選んだ住民（Tab で切り替え）の、全候補の点数と内訳、最近の判断。
    /// </summary>
    [RequireComponent(typeof(BehaviorLabDriver))]
    public class BehaviorLabOverlay : MonoBehaviour
    {
        public Camera targetCamera;
        [Tooltip("文字の大きさ（1280×720 で読める大きさ）")]
        public int fontSize = 13;
        public bool showDetailPanel = true;

        BehaviorLabDriver _driver;
        GUIStyle _label, _box, _small, _title;
        readonly List<Rect> _placed = new List<Rect>();

        void Awake()
        {
            _driver = GetComponent<BehaviorLabDriver>();
        }

        void EnsureStyles()
        {
            if (_label != null && _label.fontSize == fontSize) return;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.78f));
            bg.Apply();
            _box = new GUIStyle(GUI.skin.box) { normal = { background = bg }, padding = new RectOffset(6, 6, 4, 4) };
            _label = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true, wordWrap = false, normal = { textColor = Color.white } };
            _small = new GUIStyle(_label) { fontSize = fontSize - 1 };
            _title = new GUIStyle(_label) { fontSize = fontSize + 2, fontStyle = FontStyle.Bold };
        }

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.hKey.wasPressedThisFrame) showDetailPanel = !showDetailPanel;
        }

        void OnGUI()
        {
            var sim = _driver != null ? _driver.Simulation : null;
            if (sim == null) return;
            if (targetCamera == null) targetCamera = Camera.main;
            EnsureStyles();

            DrawPlaceLabels(sim);
            _placed.Add(ClockPanelRect); // 名札が左上の枠に隠れないように
            DrawResidentLabels(sim);
            DrawClockPanel(sim);
            if (showDetailPanel) DrawDetailPanel(sim);
        }

        // ---- 住民の頭の上 ----

        void DrawResidentLabels(Simulation sim)
        {
            if (targetCamera == null) return;
            var order = new List<(Resident r, Vector2 screen)>();
            for (int i = 0; i < sim.Residents.Count; i++)
            {
                var r = sim.Residents[i];
                var head = _driver.Views[i].position + Vector3.up * (_driver.residentHeight * 0.5f + 0.1f);
                var sp = targetCamera.WorldToScreenPoint(head);
                if (sp.z <= 0) continue;
                order.Add((r, new Vector2(sp.x, Screen.height - sp.y)));
            }
            // 手前（画面の下）の住民から置き、重なったら上へずらす
            foreach (var (r, screen) in order.OrderByDescending(o => o.screen.y))
            {
                string text = ResidentText(r, r.Id == _driver.SelectedResident);
                var content = new GUIContent(text);
                var size = _box.CalcSize(content);
                size.x = Mathf.Max(size.x, _label.CalcSize(content).x + 12);
                var rect = new Rect(screen.x - size.x * 0.5f, screen.y - size.y - 4, size.x, size.y);
                rect.x = Mathf.Clamp(rect.x, 2, Screen.width - rect.width - 2);
                for (int guard = 0; guard < 20 && _placed.Any(p => p.Overlaps(rect)); guard++)
                    rect.y = _placed.Where(p => p.Overlaps(rect)).Min(p => p.yMin) - size.y - 2;
                if (rect.yMin < 2)
                {
                    // 上に置く場所がなければ、足元の下へ並べる
                    rect.y = screen.y + _driver.residentHeight * 40f + 8;
                    for (int guard = 0; guard < 20 && _placed.Any(p => p.Overlaps(rect)); guard++)
                        rect.y = _placed.Where(p => p.Overlaps(rect)).Max(p => p.yMax) + 2;
                }
                _placed.Add(rect);
                GUI.Box(rect, GUIContent.none, _box);
                GUI.Label(new Rect(rect.x + 6, rect.y + 3, rect.width - 8, rect.height - 4), text, _label);
            }
        }

        static string ResidentText(Resident r, bool selected)
        {
            var sb = new StringBuilder();
            sb.Append(selected ? "<color=#ffd75e><b>▶" : "<b>").Append(r.Name).Append(selected ? "</b></color>" : "</b>");
            sb.Append(" ").Append(r.StatusText);
            sb.Append("　<color=#cccccc>空腹").Append(r.Hunger.ToString("0")).Append(" 疲労").Append(r.Fatigue.ToString("0")).Append("</color>\n");
            var d = r.LastDecision;
            if (d != null && d.Trigger != DecisionTrigger.Start)
                sb.Append("<color=#a8e0ff>").Append(GameTime.Clock(d.Time)).Append("に選んだ理由 ").Append(d.Chosen.Total.ToString("0.00")).Append("：").Append(d.Chosen.TopTerms(3)).Append("</color>");
            else
                sb.Append("<color=#a8e0ff>理由：開始時の状態</color>");
            return sb.ToString();
        }

        // ---- 建物の名前と営業状態 ----

        void DrawPlaceLabels(Simulation sim)
        {
            _placed.Clear();
            if (targetCamera == null) return;
            foreach (var p in sim.World.Places)
            {
                var top = BehaviorLabGeometry.ToWorld(p.Center, (float)p.Height + 0.15f);
                var sp = targetCamera.WorldToScreenPoint(top);
                if (sp.z <= 0) continue;
                string text = "<b>" + p.Name + "</b>" + (p.Hours != null ? "\n" + OpenText(p, sim.Time) : "");
                var content = new GUIContent(text);
                var size = _small.CalcSize(content) + new Vector2(12, 6);
                var rect = new Rect(sp.x - size.x * 0.5f, Screen.height - sp.y - size.y, size.x, size.y);
                _placed.Add(rect); // 住民の名札が建物の名前を隠さないように
                GUI.Box(rect, GUIContent.none, _box);
                GUI.Label(new Rect(rect.x + 6, rect.y + 3, rect.width, rect.height), text, _small);
            }
        }

        static string OpenText(Place p, long time)
        {
            if (p.Hours == null) return "";
            int left = p.Hours.MinutesUntilClose(time);
            if (left > 0) return "<color=#9dff9d>営業中</color>（" + GameTime.Clock(time + left * 60L) + "まで）";
            int next = p.Hours.NextOpeningMinute(time);
            return "<color=#ff9d9d>閉まっている</color>" + (next >= 0 ? "（" + (next / 60) + ":" + (next % 60).ToString("00") + "から）" : "（明日）");
        }

        // ---- 左上：時刻と操作 ----

        static readonly Rect ClockPanelRect = new Rect(10, 10, 430, 104);

        void DrawClockPanel(Simulation sim)
        {
            var rect = ClockPanelRect;
            GUI.Box(rect, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(rect.x + 8, rect.y + 4, rect.width - 16, rect.height - 8));
            GUILayout.Label(GameTime.Format(sim.Time) + "　　速さ ×" + _driver.Speed.ToString("0") + (_driver.paused ? "（一時停止中）" : "") +
                            "　　種 " + sim.Settings.Seed, _title);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_driver.paused ? "再開 (Space)" : "一時停止 (Space)", GUILayout.Width(118))) _driver.paused = !_driver.paused;
            for (int i = 0; i < _driver.speeds.Length; i++)
            {
                bool on = i == _driver.speedIndex;
                if (GUILayout.Toggle(on, "×" + _driver.speeds[i].ToString("0"), "Button", GUILayout.Width(46)) && !on) _driver.speedIndex = i;
            }
            if (GUILayout.Button("次の人 (Tab)", GUILayout.Width(96))) _driver.SelectedResident = (_driver.SelectedResident + 1) % sim.Residents.Count;
            GUILayout.EndHorizontal();
            GUILayout.Label("等速（×1）＝ゲーム内の1分が1秒。↑↓ で速さ、H で下の詳細を隠す。", _small);
            GUILayout.EndArea();
        }

        // ---- 左下：選んだ住民の、全候補の点数 ----

        void DrawDetailPanel(Simulation sim)
        {
            var r = sim.Residents[Mathf.Clamp(_driver.SelectedResident, 0, sim.Residents.Count - 1)];
            var d = r.LastDecision;
            var sb = new StringBuilder();
            sb.Append("<b>").Append(r.Name).Append("</b>（").Append(r.Home.Name).Append("）　").Append(r.Traits.Describe()).Append('\n');
            sb.Append("今：").Append(r.StatusText).Append("　空腹 ").Append(r.Hunger.ToString("0")).Append("　疲労 ").Append(r.Fatigue.ToString("0"))
              .Append("　今日の仕事 ").Append(GameTime.Duration(r.WorkedMinutesToday)).Append('\n');
            if (d != null)
            {
                sb.Append("<color=#a8e0ff>").Append(GameTime.Clock(d.Time)).Append(" に選んだ（").Append(d.TriggerText).Append("）</color>\n");
                foreach (var c in d.Candidates.OrderByDescending(c => c.Total))
                {
                    string head = c == d.Chosen ? "<color=#ffd75e>▶ " : c.Available ? "　 " : "<color=#999999>× ";
                    string tail = c == d.Chosen || !c.Available ? "</color>" : "";
                    sb.Append(head).Append(c.Describe()).Append(c.Available ? "" : "　← " + c.UnavailableReason).Append(tail).Append('\n');
                }
            }
            sb.Append("<color=#cccccc>最近の判断：");
            sb.Append(string.Join(" → ", _driver.History(r.Id).Select(h => GameTime.Clock(h.Time) + " " + h.Chosen.Action.Label)));
            sb.Append("</color>");

            string text = sb.ToString();
            var content = new GUIContent(text);
            var size = _small.CalcSize(content);
            var rect = new Rect(10, Screen.height - size.y - 18, Mathf.Min(size.x + 16, Screen.width - 20), size.y + 10);
            GUI.Box(rect, GUIContent.none, _box);
            GUI.Label(new Rect(rect.x + 8, rect.y + 5, rect.width - 10, rect.height), text, _small);
        }
    }
}
