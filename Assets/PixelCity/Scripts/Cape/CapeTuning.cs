using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その4b 調整の画面。案54）：岬のシーン（Cape_Phase4）だけに置く。光・風・水の速さと量を、本人が、再生中に動かして決めるための、数字の表。
    /// - 出す数字は、下の Table の1か所：組、名前、何が変わるか、はじめの値、幅、入れ方。画面（帯とスライダー）は CapeTuningPanel。
    /// - 値は3つ：はじめの値（2026-12-30 の岬。first）、保存してある値（saved。ファイル FilePath）、今、動かした値（now）。再生を始めると、保存してある値を入れる。
    /// - 「はじめの値」のときは、シーンと材質に書いてある値を、そのまま入れる（計算し直さない）。だから、全部がはじめの値なら、画面は1画素も変わらない。
    /// - 材質の値を変える物（雲、灯台の光の強さ、泡、滝、草木の揺れ幅）は、再生を止めるときに、元へ戻す（材質のファイルは変えない）。
    /// - 保存：FilePath（次の再生で読む）と、NotePath（本人と相談役が読む表）を書く。エディタの中だけ。
    /// - キー：T＝帯を開く・閉じる、X＝保存してある値と、動かした値を切り替える（帯が開いているときだけ）。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-50)]
    public sealed class CapeTuning : MonoBehaviour
    {
        public const string FilePath = "Assets/PixelCity/Art/Models/Cape1/Cape_Tuning.txt", NotePath = "Docs/調整_Phase4_段1_保存した値.md";
        public const Key OpenKey = Key.T, CompareKey = Key.X;

        [Tooltip("保存した値のファイル（エディタでは、ファイルを直接読む）")] public TextAsset file;
        public CapeDusk dusk; public CapeWater water; public CapeMist mist; public PixelWind wind; public CapeWalker walker; [Tooltip("段2 その4：ランタンと窓の明かり、煙突の煙")] public CapeLamps lamps; public CapeSmoke[] smoke = new CapeSmoke[0];
        [Tooltip("空、灯台の光の帯、滝、草木")] public Material sky, beam, fall, plant; [Tooltip("海の材質（泡の色を持つ物）")] public Material[] sea = new Material[0];

        public sealed class Item
        {
            public string key, group, name, what, unit; public float first, min, max, step; public Action<float> set; public Func<float> read;
            /// <summary>保存してある値、今、動かした値、今、画面に入れてある値。</summary>
            public float saved, now, shown;
            public string Text(float v) => v.ToString(step >= 1f ? "0" : step >= 0.1f || step == 0.5f ? "0.0" : "0.00", CultureInfo.InvariantCulture);
            /// <summary>決まった刻みと、幅の中にそろえる。</summary>
            public float Fit(float v) => Mathf.Clamp((float)Math.Round(Math.Round(v / (double)step) * step, 4), min, max);
        }
        public static readonly string[] Groups = { "光", "空", "光の道", "灯台の光", "もや", "風", "海", "滝", "明かり", "煙" };
        /// <summary>日没直後の光の物（今までの光〔16:30〕では、動かせない）は、始めの5組と、「明かり」。</summary>
        const int DuskGroups = 5;

        public List<Item> Items { get; private set; } = new List<Item>();
        /// <summary>帯が開いているか、今、開いている組、保存してある値の方を見ているか。</summary>
        public bool Open { get; private set; } public int Group = 0; public bool ShowSaved { get; private set; }
        /// <summary>帯の下に出す、いちばん新しい知らせ。</summary>
        public string Message { get; private set; } = "";
        public int Unsaved => Items.Count(i => i.now != i.saved);
        CapeTuningPanel _panel; readonly List<Action> _back = new List<Action>();

        // ================= 表 =================
        void Table()
        {
            Items.Clear(); string g = ""; void Add(string key, string name, string unit, float first, float min, float max, float step, Func<float> read, Action<float> set, string what) => Items.Add(new Item { key = key, group = g, name = name, unit = unit, first = first, min = min, max = max, step = step, read = read, set = set, what = what, saved = first, now = first, shown = first });
            float F(Material m, string p) { float v = m.GetFloat(p); _back.Add(() => m.SetFloat(p, v)); return v; } Vector4 V(Material m, string p) { var v = m.GetVector(p); _back.Add(() => m.SetVector(p, v)); return v; }
            Vector4 cloud = V(sky, "_Cloud"), far = V(sky, "_FarPath"), fallV = V(fall, "_FallV"); float power = F(beam, "_Power"), wGrass = F(plant, "_WindGrass"), wTree = F(plant, "_WindTree"), wLimb = F(plant, "_WindLimb"), wLeaf = F(plant, "_WindLeaf"); var foam = sea.Select(m => { var c = m.GetColor("_FoamCol"); _back.Add(() => m.SetColor("_FoamCol", c)); return c; }).ToArray();
            var path = dusk.path; var haze = dusk.haze; Vector4 hz0 = dusk.hazeFixed, hz1 = dusk.hazeThird; var size = dusk.sunSize; var swell = water.height; Vector2 rise = mist.rise, blow = mist.blow; var dense = mist.dense;

            g = "光";
            Add("sun", "太陽の強さ", "", 0.60f, 0.3f, 1.6f, 0.01f, () => dusk.sunIntensity, v => dusk.sunIntensity = v, "岩・木・灯台に当たる、だいだい色の光の強さ");
            Add("sunDir", "光の向き", "°", 110f, 80f, 130f, 1f, () => dusk.lightAzimuth, v => dusk.lightAzimuth = v, "岩や木を照らす光が来る向き。小さい＝右の奥から、大きい＝右の手前から");
            Add("sunHigh", "太陽の高さ", "°", 12f, 6f, 20f, 0.5f, () => dusk.sunHeight, v => dusk.sunHeight = v, "照らす光の高さ。低いほど、影が長い（絵の夕日は、動かない）");
            Add("bright", "画面の明るさ", "", 0.34f, 0f, 0.7f, 0.01f, () => dusk.exposure, v => dusk.exposure = v, "画面全体の明るさ。1 上がると、2倍");
            Add("color", "彩度", "", 27f, 10f, 45f, 1f, () => dusk.saturation, v => dusk.saturation = v, "色のあざやかさ");
            g = "空";
            Add("cloud", "雲の多さ", "%", 65f, 0f, 100f, 1f, () => (0.75f - cloud.z) / 0.2f * 100f, v => { var c = sky.GetVector("_Cloud"); c.z = v == 65f ? cloud.z : 0.75f - 0.2f * v / 100f; sky.SetVector("_Cloud", c); }, "空の雲の量。0 で、雲なし");
            Add("cloudSpeed", "雲の流れる速さ", "°/分", 2f, 0f, 11.4f, 0.1f, () => cloud.w / cloud.x * 60f, v => { var c = sky.GetVector("_Cloud"); c.w = v == 2f ? cloud.w : v * cloud.x / 60f; sky.SetVector("_Cloud", c); }, "雲が、1分に横へ動く角度（動かすと、雲の場所も変わる）");
            Add("sunSize", "夕日の大きさ", "°", 1.05f, 0.6f, 1.4f, 0.01f, () => size.x, v => dusk.sunSize = new Vector2(v, Mathf.Min(2.5f, size.y * (v / 1.05f))), "夕日の円の半径。3人称視点の夕日も、同じ割合で変わる");
            g = "光の道";
            Add("lines", "線の多さ", "%", 86f, 40f, 100f, 1f, () => path.z * 100f, v => { var p = dusk.path; p.z = v / 100f; dusk.path = p; }, "台の上の海の、光の道の線の数");
            Add("blink", "点いたり消えたりする割合", "%", 10f, 0f, 25f, 1f, () => path.w * 100f, v => { var p = dusk.path; p.w = v / 100f; dusk.path = p; }, "5秒に1回、点くか消えるかを決め直す線の割合。12 をこえると、1秒に 8本より多く替わる");
            Add("pathWide", "奥の幅", "ドット", 60f, 30f, 120f, 2f, () => path.x * 2f, v => { var p = dusk.path; p.x = v * 0.5f; dusk.path = p; var f = sky.GetVector("_FarPath"); f.x = far.x * (v / 60f); sky.SetVector("_FarPath", f); }, "光の道の、奥の端の幅。沖の海の光の道も、同じ割合で変わる");
            g = "灯台の光";
            Add("turn", "1回りの秒", "秒", 36f, 30f, 45f, 0.5f, () => dusk.turnSeconds, v => dusk.SetTurn(v), "光が1回りする時間。大きいほど、ゆっくり");
            Add("beam", "強さ", "", 0.60f, 0.3f, 1.5f, 0.01f, () => power, v => beam.SetFloat("_Power", v), "光の帯の明るさ");
            Add("beamFront", "物の手前での濃さ", "%", 45f, 0f, 100f, 1f, () => dusk.beamFront * 100f, v => dusk.beamFront = v / 100f, "木・崖・建物・草地の手前での、光の帯の濃さ。空と海の上に対する割合。0 で消え、100 で同じ");
            Add("turnStart", "始まりの向き", "°", 95f, 0f, 360f, 1f, () => dusk.turnStart, v => dusk.turnStart = v, "時刻 0 の光の向き。固定アングルでは、130 が画面の真右、155 が右の少し下、310 が左");
            g = "もや";
            Add("haze", "遠くのもやの濃さ", "%", 17f, 0f, 30f, 0.5f, () => haze.z * 100f, v => dusk.haze = haze * (v / 17f), "いちばん遠い段の濃さ。手前の2段も、同じ割合で変わる");
            Add("hazeFrom", "始まる奥行き", "マス", 13.6f, 12f, 14.8f, 0.1f, () => hz0.x, v => { float d = v - 13.6f; dusk.hazeFixed = new Vector4(hz0.x + d, hz0.y + d, hz0.z + d, hz0.w); float k = v / 13.6f; dusk.hazeThird = new Vector4(hz1.x * k, hz1.y * k, hz1.z * k, hz1.w); }, "カメラから、もやが始まる所まで。小さいほど、手前から、もやがかかる");
            g = "風";
            Add("wind", "強さ", "倍", 1f, 0.4f, 2f, 0.05f, () => wind.strength, v => wind.strength = v, "風の強さ。草・木・つる・水けむりが、全部いっしょに変わる");
            Add("windSpeed", "速さ", "マス/秒", 1f, 0.5f, 2f, 0.05f, () => wind.speed, v => { float o = wind.speed; wind.speed = v; Keep(t => t * o / v); }, "風の波が、草の上を進む速さ");
            Add("windWave", "波の間隔", "マス", 4f, 2f, 8f, 0.1f, () => wind.wavelength, v => { float o = wind.wavelength; wind.wavelength = v; Keep(t => t * (v / o) + Middle() / Mathf.Max(0.05f, wind.speed) * (1f - v / o)); }, "強い所から、次の強い所までの長さ。大きいほど、草木が、広くまとまって揺れる");
            Add("gust", "突風の強さ", "", 0.6f, 0f, 1.2f, 0.05f, () => wind.gust, v => wind.gust = v, "時々通る、強い風。0 で、なし");
            Add("grass", "草の揺れ幅", "倍", 1f, 0f, 3f, 0.05f, () => wGrass, v => plant.SetFloat("_WindGrass", wGrass * v), "草と花の、倒れる大きさだけを変える");
            Add("tree", "木の揺れ幅", "倍", 1f, 0f, 3f, 0.05f, () => wTree, v => { plant.SetFloat("_WindTree", wTree * v); plant.SetFloat("_WindLimb", wLimb * v); plant.SetFloat("_WindLeaf", wLeaf * v); }, "木・低い木・つるの、揺れる大きさだけを変える");
            g = "海";
            Add("swell", "うねりの高さ", "ドット", 6.8f, 4.1f, 8.8f, 0.1f, () => swell.y, v => water.height = v == 6.8f ? swell : swell * (v / 6.8f), "沖から来る、大きい波の高さ。小さい波も、同じ割合で変わる（新しい波が届くまで、数秒かかる）");
            Add("period", "うねりの周期", "秒", 6f, 5f, 8f, 0.1f, () => water.period, v => water.SetPeriod(v), "波が、何秒ごとに来るか（変わるまで、数秒かかる）");
            Add("foam", "泡の明るさ", "倍", 1f, 0.7f, 1.2f, 0.01f, () => foam.Length > 0 ? 1f : 0f, v => { for (int i = 0; i < sea.Length; i++) { var c = foam[i]; sea[i].SetColor("_FoamCol", v == 1f ? c : new Color(c.r * v, c.g * v, c.b * v, c.a)); } }, "海の白い泡の明るさ");
            g = "滝";
            Add("fall", "落ちる速さ", "ドット/秒", 165f, 130f, 190f, 1f, () => fallV.x, v => { var f = fallV; if (v != 165f) { f.x = v; f.y = fallV.y * (v / 165f); } fall.SetVector("_FallV", f); }, "滝の水の筋が、落ちる速さ");
            Add("mist", "水けむりの濃さ", "倍", 1f, 0.5f, 1.5f, 0.05f, () => 1f, v => mist.dense = dense * v, "滝つぼの水けむりの濃さ");
            Add("mistUp", "水けむりの上がる速さ", "倍", 1f, 0.5f, 1.5f, 0.05f, () => 1f, v => mist.rise = rise * v, "水けむりが、わき上がる速さ。速いほど、高くまで上がる");
            Add("mistBlow", "水けむりが風で流れる速さ", "倍", 1f, 0.5f, 1.5f, 0.05f, () => 1f, v => mist.blow = blow * v, "水けむりが、風下へ流れる速さ");
            // 段2 その4（2027-01-01）：はじめの値は、その4 で作った見え方
            if (lamps != null)
            {
                g = "明かり"; var l = lamps;
                Add("lamp", "ランタンの明るさ", "倍", 1f, 0f, 2f, 0.05f, () => l.lamp, v => l.lamp = v, "ランタンの明かり・光の輪・まわりの地面と壁に当たる光の、明るさ");
                Add("lampReach", "ランタンの光が届く広さ", "P", 1.6f, 0.8f, 2.6f, 0.05f, () => l.reach, v => l.reach = v, "ランタンの光が、地面と壁に届く半径。人の背丈は 0.7P");
                Add("lampFlicker", "ゆらぎの大きさ", "%", 5f, 0f, 20f, 1f, () => l.flicker * 100f, v => l.flicker = v / 100f, "光の輪が、明るくなったり暗くなったりする幅。0 で、ゆらがない");
                Add("window", "窓の明るさ", "倍", 1f, 0.3f, 2f, 0.05f, () => l.window, v => l.window = v, "点いている窓の明るさ（灯台は、のぞく）");
                Add("windowSpill", "窓のもれる光の強さ", "倍", 1f, 0f, 2.5f, 0.05f, () => l.spill, v => l.spill = v, "窓のまわりの壁と、窓の下の地面に当たる光の強さ");
                Add("glint", "映り込みの濃さ", "倍", 1f, 0f, 1.6f, 0.05f, () => l.glint, v => l.glint = v, "水面に映る、ランタンと窓の光の濃さ");
                Add("glintLong", "映り込みの長さ", "倍", 2.2f, 1f, 3.5f, 0.1f, () => l.glintLong, v => l.glintLong = v, "映り込みが、手前へ伸びる長さ。明かりの高さの何倍か");
            }
            if (smoke != null && smoke.Length > 0)
            {
                g = "煙"; void Each(Action<CapeSmoke> f) { foreach (var s in smoke) f(s); }
                Add("smoke", "煙の量", "粒/秒", 2.5f, 0f, 3.5f, 0.1f, () => smoke[0].rate, v => Each(s => s.rate = Mathf.Max(0.01f, v)), "煙突1本から、1秒に出る煙のかたまりの数。0 で、煙なし");
                Add("smokeUp", "上がる速さ", "倍", 1f, 0.4f, 2f, 0.05f, () => smoke[0].up, v => Each(s => s.up = v), "煙が上がる速さ。速いほど、高くまで上がる");
                Add("smokeLife", "消えるまでの秒", "秒", 6f, 3f, 8f, 0.1f, () => smoke[0].life, v => Each(s => s.life = v), "煙のかたまりが、うすくなって消えるまでの時間");
            }
        }
        /// <summary>風の時計を直して、波の場所が飛ばないようにする（時刻を決めて撮っているときは、しない）。</summary>
        void Keep(Func<float, float> f) { if (wind.Hold < 0f && wind.Time > 0f) wind.SetTime(f(wind.Time)); }
        /// <summary>画面のまん中あたり（中の段の草地）の、風の向きに沿った場所（マス）。波の間隔を変えたとき、ここの揺れが、続く。</summary>
        float Middle() { var d = wind.Direction; var p = walker != null ? walker.transform.position : Vector3.zero; return p.x * d.x + p.z * d.z; }

        // ================= 始まりと終わり =================
        void Awake()
        {
            if (dusk == null || water == null || mist == null || wind == null || sky == null || beam == null || fall == null || plant == null) { Debug.LogWarning("[PixelCity] 調整の画面：つなぐ物が足りない（メニュー 5 で足し直す）"); enabled = false; return; }
            Table(); Load(); foreach (var i in Items) { i.now = i.saved; if (i.saved != i.first) Show(i, i.saved); } _panel = gameObject.AddComponent<CapeTuningPanel>(); _panel.hideFlags = HideFlags.DontSave; _panel.tuning = this; _panel.enabled = false; if (walker != null) walker.more = "T：調整の画面を開く・閉じる";
        }
        void OnDisable() { if (Open) SetOpen(false); }
        void OnDestroy() { foreach (var b in _back) b(); _back.Clear(); }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return; if (kb[OpenKey].wasPressedThisFrame) SetOpen(!Open); else if (Open && kb[CompareKey].wasPressedThisFrame) Compare(!ShowSaved);
        }

        // ================= 操作（画面のボタンも、確かめの道具も、ここを呼ぶ） =================
        public void SetOpen(bool on) { if (on == Open || _panel == null) return; if (!on) Compare(false); Open = on; _panel.enabled = on; if (walker != null && !on) { walker.mouseBusy = false; walker.coverHelp = false; } }
        /// <summary>撮る道具用：帯と、左下の説明が写らないようにする。元に戻す手続きを返す。</summary>
        public Action HideForShot() { bool open = Open; if (open) _panel.enabled = false; bool help = walker != null && walker.ShowHelp; if (walker != null) walker.ShowHelp = false; return () => { if (_panel != null && open) _panel.enabled = Open; if (walker != null) walker.ShowHelp = help; }; }
        /// <summary>この組は、今、動かせるか。</summary>
        public bool Live(int group) => group >= DuskGroups && Groups[group] != "明かり" || dusk.on;
        public bool Live(Item i) => Live(Array.IndexOf(Groups, i.group)) && (i.key != "swell" && i.key != "period" || water.Running);
        public Item Find(string key) => Items.First(i => i.key == key);
        void Show(Item i, float v) { i.shown = v; i.set(v); if (i.group == "光") dusk.Refresh(); }
        /// <summary>動かす。保存してある値を見ている間と、動かせない組は、何もしない。</summary>
        public void Set(Item i, float v) { if (ShowSaved || !Live(i)) return; v = i.Fit(v); if (v == i.now) return; i.now = v; Show(i, v); Message = ""; }
        public void Set(string key, float v) => Set(Find(key), v);
        /// <summary>true＝保存してある値、false＝動かした値を、画面に入れる。</summary>
        public void Compare(bool saved) { if (saved == ShowSaved) return; ShowSaved = saved; foreach (var i in Items) { float v = saved ? i.saved : i.now; if (v != i.shown) Show(i, v); } }
        public void ResetGroup(int group) { Compare(false); int n = 0; foreach (var i in Items.Where(i => i.group == Groups[group] && i.now != i.saved)) { i.now = i.saved; Show(i, i.now); n++; } Message = $"「{Groups[group]}」を、保存してある値に戻した（{n}個）"; }
        public void ResetAll() { Compare(false); int n = 0; foreach (var i in Items.Where(i => i.now != i.first)) { i.now = i.first; Show(i, i.now); n++; } Message = $"全部を、はじめの値に戻した（{n}個）。残すときは「保存」"; }

        // ================= ファイル =================
        void Load()
        {
            string text = file != null ? file.text : "";
#if UNITY_EDITOR
            if (File.Exists(FilePath)) text = File.ReadAllText(FilePath);
#endif
            foreach (var l in text.Split('\n')) { var c = l.Trim('\r', ' ').Split('\t'); if (c.Length < 2 || l[0] == '#') continue; var i = Items.FirstOrDefault(x => x.key == c[0]); if (i == null || !float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || float.IsNaN(v)) { Debug.LogWarning("[PixelCity] 調整の画面：読めない行 " + l); continue; } i.saved = i.Fit(v); }
        }
        public string Save()
        {
            Compare(false);
#if UNITY_EDITOR
            try
            {
                var s = new StringBuilder("# 岬（Cape_Phase4）の調整の画面で、保存した値。次に再生したときの、始まりの値になる。書くのは CapeTuning.Save\n"); foreach (var i in Items) s.Append($"{i.key}\t{i.now.ToString("R", CultureInfo.InvariantCulture)}\t{i.group}：{i.name}\n"); File.WriteAllText(FilePath, s.ToString(), new UTF8Encoding(false)); foreach (var i in Items) i.saved = i.now; File.WriteAllText(NotePath, Note(DateTime.Now), new UTF8Encoding(false)); Message = $"保存した（{DateTime.Now:HH:mm}）。はじめの値と違う数字：{Items.Count(i => i.saved != i.first)}個"; Debug.Log("[PixelCity] 調整の画面：" + Message);
            }
            catch (Exception e) { Message = "保存できなかった：" + e.Message; Debug.LogException(e); }
#else
            Message = "保存は、エディタの中だけ";
#endif
            return Message;
        }
        /// <summary>本人と相談役が読む表。</summary>
        public string Note(DateTime at)
        {
            var s = new StringBuilder("# 調整 Phase 4 段1：保存した値\n\n"); s.Append($"- 保存した日時：{at:yyyy-MM-dd HH:mm}\n- はじめの値（2026-12-30 の岬）から変えた数字：**{Items.Count(i => i.saved != i.first)}個**（{Items.Count}個のうち）。変えた物に ★\n- 岬のシーン（`Cape_Phase4`）の調整の画面で「保存」を押すたびに、書き直される。手で直しても、岬には効かない（岬が読むのは `{FilePath}`）\n\n| 組 | 数字 | はじめの値 | 保存した値 | 変えた | 動かせる幅 |\n| --- | --- | --- | --- | --- | --- |\n");
            foreach (var i in Items) { bool c = i.saved != i.first; s.Append($"| {i.group} | {i.name} | {i.Text(i.first)}{i.unit} | {(c ? "**" : "")}{i.Text(i.saved)}{i.unit}{(c ? "**" : "")} | {(c ? "★" : "")} | {i.Text(i.min)}〜{i.Text(i.max)} |\n"); } return s.ToString();
        }
        /// <summary>点検：表の「はじめの値」が、シーンと材質に書いてある値と同じか（違う物の一覧。なければ空）。</summary>
        public string Differs() => string.Join("、", Items.Where(i => i.shown == i.first && Mathf.Abs(i.read() - i.first) > 1e-3f * Mathf.Max(1f, Mathf.Abs(i.first))).Select(i => $"{i.group}の{i.name} 表 {i.first}・シーン {i.read()}"));
    }
}
