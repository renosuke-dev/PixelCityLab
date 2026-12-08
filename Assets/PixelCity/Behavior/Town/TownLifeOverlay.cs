using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-2 の画面の表示（2026-12-08 まとめ作業 塊F。B-1 の本人の感想「文字の情報が多すぎて、ぱっと見で何をしているかが分かりにくい」を受けた、仮の作り）。
    /// - ふだん：住民の頭の上に、今の行動を2〜4文字だけ（仕事・外食・食事・休憩・散歩・睡眠。移動中は「→仕事」のように行き先の行動）。行動ごとに色を変える。
    /// - 選んだ住民（クリックか Tab。Esc で外す）だけ：名前と、左下の枠に、性格、家・職場・店、空腹と疲労、今の行動、選んだ理由（点数の内訳の大きい順）、ほかの候補の点数。
    /// - 左上：時刻、速さ、操作の説明、信号機の灯り、何人が何をしているか。
    /// - キー：L＝頭の上の表示を消す・出す、H＝左下の枠を消す・出す、F1＝全部を消す・出す。
    /// </summary>
    [RequireComponent(typeof(TownLifeDriver))]
    public class TownLifeOverlay : MonoBehaviour
    {
        public Camera targetCamera;
        public int fontSize = 13;
        public bool showLabels = true, showDetail = true, showAll = true;
        TownLifeDriver _d;
        GUIStyle _label, _box, _small, _title, _chip;
        Texture2D _bg;

        void Awake() => _d = GetComponent<TownLifeDriver>();

        public static string Short(ActionKind k)
        {
            switch (k)
            {
                case ActionKind.Sleep: return "睡眠";
                case ActionKind.EatHome: return "食事";
                case ActionKind.EatOut: return "外食";
                case ActionKind.Work: return "仕事";
                case ActionKind.Rest: return "休憩";
                case ActionKind.School: return "学校";
                case ActionKind.Shop: return "買物";
                case ActionKind.Park: return "公園";
                case ActionKind.Cafe: return "喫茶";
                case ActionKind.Meet: return "会う";
                default: return "散歩";
            }
        }

        static Color ColorOf(ActionKind k)
        {
            switch (k)
            {
                case ActionKind.Sleep: return new Color(0.35f, 0.38f, 0.6f);
                case ActionKind.EatHome: case ActionKind.EatOut: return new Color(0.85f, 0.5f, 0.2f);
                case ActionKind.Work: return new Color(0.3f, 0.5f, 0.75f);
                case ActionKind.Rest: return new Color(0.45f, 0.6f, 0.4f);
                case ActionKind.School: return new Color(0.4f, 0.55f, 0.75f);
                case ActionKind.Shop: return new Color(0.8f, 0.4f, 0.55f);
                case ActionKind.Park: return new Color(0.35f, 0.65f, 0.35f);
                case ActionKind.Cafe: return new Color(0.65f, 0.5f, 0.35f);
                case ActionKind.Meet: return new Color(0.85f, 0.6f, 0.75f);
                default: return new Color(0.6f, 0.45f, 0.65f);
            }
        }

        public static string ShortLabel(Resident r)
        {
            if (r.Action == null) return "…";
            if (r.Bus == BusPhase.Waiting) return "バス待ち";
            return (r.Traveling ? "→" : "") + Short(r.Action.Kind);
        }

        /// <summary>行動の色（候補の表示 F-1 でも使う）。</summary>
        public static Color KindColor(ActionKind k) => ColorOf(k);

        void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.lKey.wasPressedThisFrame) showLabels = !showLabels;
                if (k.hKey.wasPressedThisFrame) showDetail = !showDetail;
                if (k.f1Key.wasPressedThisFrame) showAll = !showAll;
            }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame && _d.Town != null && targetCamera != null)
            {
                var pos = m.position.ReadValue(); int best = -1; float bestD = 28f;
                for (int i = 0; i < _d.ResidentViews.Count; i++)
                {
                    var v = _d.ResidentViews[i]; if (!v.gameObject.activeInHierarchy) continue;
                    var sp = targetCamera.WorldToScreenPoint(v.position + Vector3.up * 0.25f);
                    if (sp.z < 0) continue;
                    float d = Vector2.Distance(pos, new Vector2(sp.x, sp.y));
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best >= 0) _d.SelectedResident = best;
            }
        }

        void Styles()
        {
            if (_label != null && _label.fontSize == fontSize) return;
            _bg = new Texture2D(1, 1); _bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.8f)); _bg.Apply();
            _box = new GUIStyle(GUI.skin.box) { normal = { background = _bg }, padding = new RectOffset(6, 6, 4, 4) };
            _label = new GUIStyle(GUI.skin.label) { fontSize = fontSize, richText = true, wordWrap = false, normal = { textColor = Color.white } };
            _small = new GUIStyle(_label) { fontSize = fontSize - 1 };
            _title = new GUIStyle(_label) { fontSize = fontSize + 2, fontStyle = FontStyle.Bold };
            _chip = new GUIStyle(_label) { fontSize = fontSize - 1, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }

        void OnGUI()
        {
            if (!showAll || _d == null || _d.Town == null) return;
            if (targetCamera == null) targetCamera = Camera.main;
            Styles();
            var sim = _d.Simulation;
            if (showLabels) for (int i = 0; i < _d.ResidentViews.Count; i++) DrawChip(i, sim.Residents[i]);
            DrawClock();
            if (_d.SelectedResident >= 0 && _d.SelectedResident < sim.Residents.Count)
            {
                DrawSelectedName(sim.Residents[_d.SelectedResident]);
                if (showDetail) DrawDetail(sim.Residents[_d.SelectedResident]);
            }
        }

        bool ScreenPos(Vector3 world, out Vector2 gui)
        {
            var sp = targetCamera.WorldToScreenPoint(world);
            gui = new Vector2(sp.x, Screen.height - sp.y);
            return sp.z > 0;
        }

        void DrawChip(int i, Resident r)
        {
            var v = _d.ResidentViews[i];
            if (!v.gameObject.activeInHierarchy) return;
            if (!ScreenPos(v.position + Vector3.up * 0.62f, out var p)) return;
            string text = ShortLabel(r);
            var size = _chip.CalcSize(new GUIContent(text));
            var rect = new Rect(p.x - size.x * 0.5f - 3, p.y - size.y, size.x + 6, size.y);
            var c = r.Action != null ? ColorOf(r.Action.Kind) : Color.gray; c.a = i == _d.SelectedResident ? 1f : 0.82f;
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = old;
            GUI.Label(rect, text, _chip);
        }

        void DrawSelectedName(Resident r)
        {
            var v = _d.ResidentViews[r.Id];
            Vector3 world = v.gameObject.activeInHierarchy ? v.position : new Vector3((float)r.Position.X, 0f, (float)r.Position.Z);
            if (!ScreenPos(world + Vector3.up * 0.95f, out var p)) return;
            string text = $"<b>{r.Name}</b>" + (_d.Indoors(r) ? "（建物の中）" : "");
            var size = _label.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(p.x - size.x * 0.5f - 6, p.y - size.y - 4, size.x + 12, size.y + 6), GUIContent.none, _box);
            GUI.Label(new Rect(p.x - size.x * 0.5f, p.y - size.y - 2, size.x + 4, size.y + 2), text, _label);
        }

        void DrawClock()
        {
            var sim = _d.Simulation; var t = _d.Town;
            var sb = new StringBuilder();
            sb.Append("<b>").Append(t.Weather != null ? GameTime.FormatWithWeekday(sim.Time) : GameTime.Format(sim.Time)).Append("</b>");
            if (t.Weather != null) sb.Append("　").Append(WeatherPlan.Name(t.Weather.At(sim.Time))).Append(t.Weather.Override.HasValue ? "（W で固定中）" : "");
            sb.Append("　×").Append(_d.Speed).Append(_d.paused ? "（一時停止）" : "").Append('\n');
            var counts = sim.Residents.GroupBy(r => r.Bus == BusPhase.Riding ? "バス" : r.Traveling ? "移動" : Short(r.Action.Kind)).OrderByDescending(g => g.Count()).Select(g => g.Key + g.Count());
            sb.Append("住民 ").Append(sim.Residents.Count).Append("人：").Append(string.Join("・", counts)).Append('\n');
            var sig = t.Traffic.Signals;
            for (int i = 0; i < sig.Crossings.Count; i++)
                sb.Append("信号機").Append(i + 1).Append("：東西 ").Append(Lamp(sig.Light(i, true, sim.Time))).Append("　南北 ").Append(Lamp(sig.Light(i, false, sim.Time))).Append('\n');
            if (t.Bus != null) sb.Append("バス：").Append(t.Bus.Car.State).Append("　乗った人 ").Append(t.Bus.Boardings).Append("人（再生を始めてから）\n");
            sb.Append("<size=").Append(fontSize - 2).Append(">Space 一時停止　↑↓ 速さ　クリック・Tab 住民を選ぶ　Esc 外す　L 頭の上　H 詳しく　I 建物の中の人　F1 表示　N 次の日　W 天気</size>");
            var content = new GUIContent(sb.ToString());
            var size = _small.CalcSize(content);
            GUI.Box(new Rect(8, 8, size.x + 16, size.y + 10), GUIContent.none, _box);
            GUI.Label(new Rect(16, 12, size.x + 4, size.y + 4), content, _small);
        }

        static string Lamp(SignalLight l) => l == SignalLight.Green ? "<color=#5BE08F>青</color>" : l == SignalLight.Yellow ? "<color=#F0C850>黄</color>" : "<color=#F06A5A>赤</color>";

        void DrawDetail(Resident r)
        {
            var sb = new StringBuilder();
            sb.Append("<b>").Append(r.Name).Append("</b>　").Append(r.Traits.Describe()).Append('\n');
            sb.Append("家：").Append(r.Home.Name).Append("　職場：").Append(r.Workplace.Name).Append("　店：").Append(r.Restaurant != null ? r.Restaurant.Name : "-").Append('\n');
            sb.Append("空腹 ").Append(r.Hunger.ToString("0")).Append("　疲労 ").Append(r.Fatigue.ToString("0"));
            if (_d.Town.Weather != null) sb.Append("　退屈 ").Append(r.Boredom.ToString("0")).Append("　買い物の必要 ").Append(r.ShoppingNeed.ToString("0")).Append(r.IsChild ? "　（子ども）" : "");
            sb.Append("　今：").Append(r.StatusText).Append('\n');
            if (r.Meet != null && r.Meet.Day == GameTime.Day(_d.Simulation.Time)) sb.Append("今日の約束：").Append(GameTime.Clock(r.Meet.Time)).Append(" ").Append(r.Meet.Place.Name).Append("で ").Append(r.Meet.Partner.Name).Append(r.Meet.Done ? "（済み）" : "").Append('\n');
            var d = r.LastDecision;
            if (d != null)
            {
                sb.Append("選んだ時刻 ").Append(GameTime.Clock(d.Time)).Append("（").Append(d.TriggerText).Append("）\n");
                sb.Append("理由：").Append(d.Chosen.Action.Label).Append(' ').Append(d.Chosen.Total.ToString("0.00")).Append("　").Append(d.Chosen.TopTerms(3)).Append('\n');
                sb.Append("ほかの候補：");
                foreach (var c in d.Candidates.Where(c => c != d.Chosen).OrderByDescending(c => c.Available ? c.Total : -9))
                    sb.Append(c.Action.Label).Append(c.Available ? " " + c.Total.ToString("0.00") : "（" + c.UnavailableReason + "）").Append("　");
            }
            var content = new GUIContent(sb.ToString());
            var size = _small.CalcSize(content);
            float w = Mathf.Min(size.x + 16, Screen.width - 16);
            var rect = new Rect(8, Screen.height - size.y - 18, w, size.y + 10);
            GUI.Box(rect, GUIContent.none, _box);
            GUI.Label(new Rect(16, rect.y + 4, w - 12, size.y + 4), content, _small);
        }
    }
}
