using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PixelCity.LookTest;
using Debug = UnityEngine.Debug;

namespace PixelCity.Dev
{
    /// <summary>
    /// 2026-12-21（指示：Phase 2 陸上競技場 その7 B 海辺の町を、ビルドで確かめる）：エディタの再生と、ビルドで、同じ手順を動かして、画像と数字を書き出す。
    /// 動くのは、ビルドの起動の引数に「-seasideCheck 出力のフォルダ」があるとき、またはエディタで、プロジェクトの Temp/SeasideBuildCheck.txt（中身＝出力のフォルダ）があるときだけ。ふだんの再生・起動では何もしない。
    /// 1. 止めた絵（still_*.png）：1コマ＝1/30秒に固定した時計（Time.captureDeltaTime）で、見る位置ごとに決まった時刻で撮る。走る人は決まった時刻に止める（hold）。
    ///    水の絵のずれ（WaterScroll）は、場面を読んでからの時刻に合わせる（ビルドでは、始めのロゴの間も Time.time が進むため）。→ エディタとビルドで、同じ時刻の絵になる。
    /// 2. 動く物（move_*_0/1.png）：同じ時計のまま、走る人を動かして、0.5秒あけて 2枚。
    /// 3. 重さ（fps.csv）：時計を戻し（実時間）、見る位置ごとに 2.5秒待って、3秒×2回。Batches・SetPass・三角形は ProfilerRecorder（取れないときは −1）。前面の割合。スプリントの人の、いちばん速い所のコマ送り（sprint_frames.txt）。
    /// 4. キー（ビルドで -seasideKeys のときだけ）：外からキーを押してもらい、キーで変わる物の状態の変化を keys.log に書く（変わるたびに画像も）。keys_done.txt が置かれたら終わる。
    /// 5. 2026-12-24 Phase 3：引数 -seasideSet phase3（エディタでは、印のファイルの 2行目に phase3）のときは、上の 1〜4 の代わりに、判定で見る 10か所・回転 12コマ×2・ズーム 8コマの止めた絵だけを撮る（p3_*.png。画面の文字は消す）。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class SeasideBuildCheck : MonoBehaviour
    {
        public const string EditorFlag = "Temp/SeasideBuildCheck.txt";
        const float Dt = 1f / 30f;

        string _out, _set; bool _keys;
        bool _fixWater;
        StringBuilder _progress = new StringBuilder();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string outDir = null, set = null; bool keys = false;
#if UNITY_EDITOR
            var f = Path.Combine(Application.dataPath, "..", EditorFlag);
            if (File.Exists(f)) { var l = File.ReadAllLines(f); if (l.Length > 0) outDir = l[0].Trim(); if (l.Length > 1) set = l[1].Trim(); }
#else
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-seasideCheck");
            if (i >= 0 && i + 1 < a.Length) outDir = a[i + 1];
            keys = Array.IndexOf(a, "-seasideKeys") >= 0; int j = Array.IndexOf(a, "-seasideSet"); if (j >= 0 && j + 1 < a.Length) set = a[j + 1];
#endif
            if (string.IsNullOrEmpty(outDir)) return;
            Time.captureDeltaTime = Dt;
            UnityEngine.Random.InitState(20261221);
            var go = new GameObject("SeasideBuildCheck"); DontDestroyOnLoad(go);
            var c = go.AddComponent<SeasideBuildCheck>(); c._out = outDir; c._keys = keys; c._set = set;
        }

        // ================= 見る位置 =================
        /// <summary>(名前の短い印, 名前, NewTownViews の番号〔−2＝競技場の全体の斜め上、−3＝L1、−4＝L2〕, 走る人を止める時刻)</summary>
        static readonly (string key, string name, int view, float hold)[] Views =
        {
            ("oblique", "競技場の全体の斜め上", -2, 6.5f),
            ("v35", "35 席から", 34, 6.5f),
            ("v41", "41 芝の上の目線", 40, 6.5f),
            ("v42", "42 候補A", 41, 2.4f),
            ("v43", "43 候補B", 42, 9.6f),
            ("v28", "28 東口の門", 27, 6.5f),
            ("f1", "F1 町の俯瞰", 0, 6.5f),
        };
        static readonly (string key, string name, int view)[] FpsExtra = { ("l1", "L1 基準の俯瞰（12-11 と同じ位置）", -3), ("l2", "L2 基準の街角（12-11 と同じ位置）", -4) };

        NewTownViews _views; CameraRig _rig; PracticeRunners[] _runners; PracticeRunners _main;

        void Pose(int view)
        {
            if (_views == null || _rig == null) return;
            _views.dof = PersonDof.なし;
            if (view >= 0) { _views.Set(view); return; }
            _views.view = -1; _views.ApplyView();
            if (view == -2)
            {
                var c = _main != null ? _main.center : Vector2.zero; float y = _main != null ? _main.y : 0f;
                _rig.transform.position = new Vector3(c.x, y, c.y); _rig.yaw = 0f;
                _rig.street = new CameraRig.ViewPreset { fieldOfView = 60f, pitch = 40f, distance = 30f, orthographicSize = 3f };
                _rig.zoom = 1f; _rig.ZoomTarget = 1f; _rig.Apply();
            }
            else
            {
                float z = view == -3 ? 0f : 1f;
                _rig.ResetToHome(); _rig.zoom = z; _rig.ZoomTarget = z; _rig.Apply();
            }
        }

        void Hold(bool on, float t) { foreach (var p in _runners) { p.hold = on; p.holdTime = t; } }

        void LateUpdate()
        {
            if (!_fixWater) return;
            foreach (var w in FindObjectsByType<WaterScroll>(FindObjectsSortMode.None)) w.SetTime(Time.timeSinceLevelLoad);
        }

        static IEnumerator UntilT(float t) { int n = 0; while (Time.timeSinceLevelLoad < t - 1e-4f && n++ < 100000) yield return null; }
        static IEnumerator Realtime(float s) { float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < s) yield return null; }

        void Log(string s)
        {
            var line = $"{DateTime.Now:HH:mm:ss} t {Time.timeSinceLevelLoad:F3} f {Time.frameCount} {s}";
            _progress.AppendLine(line); File.WriteAllText(Path.Combine(_out, "progress.txt"), _progress.ToString(), new UTF8Encoding(true));
        }

        IEnumerator Capture(string name)
        {
            var p = Path.Combine(_out, name); if (File.Exists(p)) File.Delete(p);
            ScreenCapture.CaptureScreenshot(p);
            yield return null; // 撮るのは、このコマの終わり
            float t0 = Time.realtimeSinceStartup; while (!File.Exists(p) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_out);
            Log("start " + (Application.isEditor ? "editor" : "player"));
            while (!SplashScreen.isFinished) yield return null;
#if !UNITY_EDITOR
            Application.runInBackground = true; // ビルドだけ（エディタでは設定のファイルに書かれるので触らない）
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
#endif
            yield return null;
            _views = FindFirstObjectByType<NewTownViews>(); _rig = _views != null ? _views.rig : FindFirstObjectByType<CameraRig>();
            _runners = FindObjectsByType<PracticeRunners>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            _main = _runners.FirstOrDefault(p => p.name.StartsWith("走る人（仮"));
            WriteEnv(); WriteShaders();

            _fixWater = true;
            if (_set == "phase3") { yield return Phase3(); yield break; }
            // ===== 1. 止めた絵（1/30秒の時計） =====
            float T = 3f;
            yield return UntilT(T);
            for (int k = 0; k < Views.Length; k++)
            {
                var v = Views[k]; float t0 = T + k * 4f;
                yield return UntilT(t0); Pose(v.view); Hold(true, v.hold);
                yield return UntilT(t0 + 3f); Log("still " + v.key); yield return Capture($"still_{v.key}.png");
            }
            // ===== 2. 動く物（同じ時計。走る人を動かす。0.5秒あけて 2枚） =====
            Hold(false, 0f);
            var moving = new[] { ("v28", 27), ("v30", 29), ("v41", 40), ("v42", 41) }; // 30＝前庭から東口の門を見上げる（旗が写る）
            float T2 = T + Views.Length * 4f + 1f;
            for (int k = 0; k < moving.Length; k++)
            {
                float t0 = T2 + k * 4f;
                yield return UntilT(t0); Pose(moving[k].Item2);
                // 42：走る人の時計を、見る位置 42 の時刻（2.4秒。集団が画面に入る）から動くようにずらす
                foreach (var p in _runners) p.timeOffset = moving[k].Item1 == "v42" ? 2.4f - (t0 + 2.5f) : 0f;
                yield return UntilT(t0 + 2.5f); Log("move0 " + moving[k].Item1); yield return Capture($"move_{moving[k].Item1}_0.png");
                yield return UntilT(t0 + 3.0f); Log("move1 " + moving[k].Item1); yield return Capture($"move_{moving[k].Item1}_1.png");
            }
            foreach (var p in _runners) p.timeOffset = 0f;
#if !UNITY_EDITOR
            // ===== 2b. ビルドだけ：止まった場面（28）の 2コマの差が、画面の陰影の効果（SSAO）のノイズかを見る。SSAO を、メモリの上だけで切って、同じ 2枚を撮る（設定のファイルは変わらない） =====
            {
                float t0 = T2 + moving.Length * 4f;
                yield return UntilT(t0); Pose(27); Hold(true, 6.5f);
                yield return UntilT(t0 + 2.5f); Log("ao on 0"); yield return Capture("ao_on_0.png");
                yield return UntilT(t0 + 3.0f); Log("ao on 1"); yield return Capture("ao_on_1.png");
                var ao = AoFeatures(); foreach (var f in ao) f.SetActive(false);
                yield return UntilT(t0 + 3.5f); Log($"ao off 0（切った SSAO {ao.Count}）"); yield return Capture("ao_off_0.png");
                yield return UntilT(t0 + 4.0f); Log("ao off 1"); yield return Capture("ao_off_1.png");
                foreach (var f in ao) f.SetActive(true);
                Hold(false, 0f);
            }
#endif
            _fixWater = false;

            // ===== 3. 重さ（実時間） =====
            Time.captureDeltaTime = 0f;
            Log("fps start");
            yield return Fps();
            Log("fps end");

            // ===== 4. キー（ビルドで -seasideKeys のとき） =====
            if (_keys) yield return Keys();

            Log("done");
            File.WriteAllText(Path.Combine(_out, "done.txt"), DateTime.Now.ToString("s"));
#if !UNITY_EDITOR
            Application.Quit();
#endif
        }

        /// <summary>Phase 3：10か所（1か所 4秒の、3秒め）と、回転・ズームの各コマ（1コマ 1.5秒の、終わり。草や木の、遠近の切り替わりが落ち着いてから）。</summary>
        IEnumerator Phase3()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var f = mb != null ? mb.GetType().GetField("showLabel") : null; if (f != null && f.FieldType == typeof(bool)) f.SetValue(mb, false); } // 画面の文字を消す（メモリの上だけ）
            var cam = new Phase3Cam(); Hold(true, 6.5f); float t = 3f; yield return UntilT(t);
            foreach (var n in Phase3Cam.Stills) { cam.Pose(n, 0f); yield return UntilT(t + 3f); Log(n); yield return Capture($"p3_{n}.png"); t += 4f; yield return UntilT(t); }
            foreach (var (name, key, count, last) in new[] { (Phase3Cam.RotOblique, "rot", 12, 12f), (Phase3Cam.RotEye, "eye", 12, 12f), (Phase3Cam.Zoom, "zoom", 8, 7f) })
                for (int i = 0; i < count; i++) { cam.Pose(name, i / last); yield return UntilT(t + 1.4f); Log($"{name} {i}"); yield return Capture($"p3_{key}_{i:D2}.png"); t += 1.5f; yield return UntilT(t); }
            Log("done"); File.WriteAllText(Path.Combine(_out, "done.txt"), DateTime.Now.ToString("s"));
#if !UNITY_EDITOR
            Application.Quit();
#endif
        }

        /// <summary>今の URP の設定の、レンダラーの一覧の中の、画面の陰影の効果（SSAO）の機能。</summary>
        static List<ScriptableRendererFeature> AoFeatures()
        {
            var res = new List<ScriptableRendererFeature>();
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (asset == null) return res;
            var list = asset.rendererDataList;
            for (int i = 0; i < list.Length; i++) { var d = list[i]; if (d == null) continue; foreach (var f in d.rendererFeatures) if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion" && f.isActive) res.Add(f); }
            return res;
        }

        // ================= 重さ =================
        ProfilerRecorder _batches, _setpass, _tris, _draws;
        int _fg, _fgN;
        readonly List<float> _frames = new List<float>();
        // スプリントの人の、いちばん速い所のコマ送り（描いたコマごとに、絵のコマが進んだ数）
        readonly int[] _adv = new int[12]; int _advN;
        readonly int[] _lastCell = Enumerable.Repeat(-1, 8).ToArray();

        IEnumerator Fps()
        {
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var csv = new StringBuilder("view,name,rep,frames,seconds,avg_fps,p95_ms,max_ms,batches,setpass,triangles,draw_calls,foreground_pct,screen\n");
            var list = Views.Select(v => (v.key, v.name, v.view)).Concat(FpsExtra).ToList();
            Pose(0); yield return Realtime(4f); // 温める（再生の始めの俯瞰は遅い）
            foreach (var v in list)
            {
                Pose(v.view); yield return Realtime(2.5f);
                for (int rep = 1; rep <= 2; rep++)
                {
                    _frames.Clear(); _fg = _fgN = 0; long b = 0, sp = 0, tr = 0, dc = 0; int n = 0;
                    float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < 3f)
                    {
                        yield return null;
                        _frames.Add(Time.unscaledDeltaTime);
                        if (_batches.Valid) b += _batches.LastValue; if (_setpass.Valid) sp += _setpass.LastValue; if (_tris.Valid) tr += _tris.LastValue; if (_draws.Valid) dc += _draws.LastValue; n++;
                        if (Time.frameCount % 10 == 0) { _fgN++; if (IsForeground()) _fg++; }
                        SprintFrames();
                    }
                    float sec = Time.realtimeSinceStartup - t0; var s = _frames.OrderBy(x => x).ToList();
                    float P(double q) => s.Count == 0 ? 0 : s[Math.Min(s.Count - 1, (int)(s.Count * q))] * 1000f;
                    string Avg(ProfilerRecorder r, long sum) => r.Valid ? (sum / Math.Max(1, n)).ToString() : "-1";
                    csv.AppendLine(string.Join(",", v.key, v.name, rep, _frames.Count, sec.ToString("F2"), (_frames.Count / Math.Max(0.001f, _frames.Sum())).ToString("F1"), P(0.95).ToString("F2"), P(1.0).ToString("F2"),
                        Avg(_batches, b), Avg(_setpass, sp), Avg(_tris, tr), Avg(_draws, dc), (_fgN > 0 ? 100 * _fg / _fgN : -1), Screen.width + "x" + Screen.height));
                    File.WriteAllText(Path.Combine(_out, "fps.csv"), csv.ToString(), new UTF8Encoding(true));
                }
            }
            _batches.Dispose(); _setpass.Dispose(); _tris.Dispose(); _draws.Dispose();
            var sb = new StringBuilder($"スプリントの人が、いちばん速い所（速さの 98% 以上）にいた、描いたコマの数 {_advN}。描いたコマごとに、絵のコマが進んだ数：\n");
            for (int i = 0; i < _adv.Length; i++) if (_adv[i] > 0) sb.AppendLine($"  {i}コマ進んだ：{_adv[i]}（{100f * _adv[i] / Math.Max(1, _advN):F1}%）");
            File.WriteAllText(Path.Combine(_out, "sprint_frames.txt"), sb.ToString(), new UTF8Encoding(true));
        }

        void SprintFrames()
        {
            if (_main == null) return;
            for (int i = 0; i < _main.runners.Length && i < _lastCell.Length; i++)
            {
                var r = _main.runners[i]; if (r.path != 1 || r.board == null) continue;
                _main.SprintAt(r.speed, _main.CurrentTime, out _, out _, out _, out float v);
                int cell = Mathf.RoundToInt(r.board.cellIndex.x);
                if (v >= 0.98f * r.speed && _lastCell[i] >= 0) { int d = (cell - _lastCell[i] + _main.frames) % _main.frames; _adv[Mathf.Min(d, _adv.Length - 1)]++; _advN++; }
                _lastCell[i] = v >= 0.98f * r.speed ? cell : -1;
            }
        }

        // ================= キー =================
        static readonly string[] KeyTypes = { "NewTownViews", "PersonEyeViews", "StadiumFinishToggle", "HqTentVersions", "KeyVersions", "AirSwitcher", "BoardGpuSwitch", "CornerDetailSwitcher", "HighJumpToggle", "LampLights", "LampLightTest", "LookTestSwitcher", "PropGlows", "Sample4Ao", "Sample4Switcher" };
        List<MonoBehaviour> _keyComps;

        string Snapshot()
        {
            var sb = new StringBuilder();
            _keyComps ??= FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).Where(m => m != null && Array.IndexOf(KeyTypes, m.GetType().Name) >= 0).ToList();
            foreach (var mb in _keyComps)
            {
                if (mb == null) continue;
                sb.Append(mb.GetType().Name).Append('(').Append(mb.name).Append(")");
                foreach (var f in mb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (f.FieldType == typeof(int) || f.FieldType == typeof(bool) || f.FieldType.IsEnum) sb.Append(' ').Append(f.Name).Append('=').Append(f.GetValue(mb));
                sb.Append(" active=").Append(mb.isActiveAndEnabled).Append('\n');
            }
            return sb.ToString();
        }

        IEnumerator Keys()
        {
            if (_views != null) { _views.view = -1; _views.ApplyView(); }
            var log = new StringBuilder(); string path = Path.Combine(_out, "keys.log");
            string prev = Snapshot(); log.AppendLine("始めの状態：\n" + prev);
            File.WriteAllText(path, log.ToString(), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(_out, "keys_ready.txt"), DateTime.Now.ToString("s"));
            float t0 = Time.realtimeSinceStartup; int shots = 0;
            while (Time.realtimeSinceStartup - t0 < 180f && !File.Exists(Path.Combine(_out, "keys_done.txt")))
            {
                yield return null;
                var now = Snapshot(); if (now == prev) continue;
                var a = prev.Split('\n'); var b = now.Split('\n');
                log.AppendLine($"{DateTime.Now:HH:mm:ss.fff} 変わった：");
                for (int i = 0; i < Math.Max(a.Length, b.Length); i++) { string x = i < a.Length ? a[i] : "", y = i < b.Length ? b[i] : ""; if (x != y) log.AppendLine("  " + y); }
                prev = now; File.WriteAllText(path, log.ToString(), new UTF8Encoding(true));
                if (shots < 40) { yield return Realtime(1.0f); yield return Capture($"key_{shots++:D2}.png"); }
            }
            yield return Capture("key_end.png");
        }

        // ================= 書き出し =================
        void WriteEnv()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var sb = new StringBuilder();
            sb.AppendLine("time=" + DateTime.Now.ToString("s"));
            sb.AppendLine("mode=" + (Application.isEditor ? "editor" : "player") + " unity=" + Application.unityVersion);
            sb.AppendLine("screen=" + Screen.width + "x" + Screen.height + " fullScreenMode=" + Screen.fullScreenMode);
            sb.AppendLine("quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " vSync=" + QualitySettings.vSyncCount + " targetFrameRate=" + Application.targetFrameRate + " runInBackground=" + Application.runInBackground);
            if (urp != null) sb.AppendLine("urp=" + urp.name + " renderScale=" + urp.renderScale + " msaa=" + urp.msaaSampleCount + " hdr=" + urp.supportsHDR);
            sb.AppendLine("gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceType);
            sb.AppendLine("views=" + (_views != null ? _views.views.Length : -1) + " runners=" + _runners.Length + " main=" + (_main != null ? _main.runners.Length : -1));
            if (!Application.isEditor) sb.AppendLine("args=" + string.Join(" ", Environment.GetCommandLineArgs().Skip(1))); // エディタの引数には、ログインの情報が入るので書かない
            File.WriteAllText(Path.Combine(_out, "env.txt"), sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>場面の材質（描く物の材質と、PixelCity の部品が持つ材質）の、シェーダーの名前・使えるか・材質の keyword。</summary>
        void WriteShaders()
        {
            var mats = new HashSet<Material>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Namespace == null || !mb.GetType().Namespace.StartsWith("PixelCity")) continue;
                foreach (var f in mb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.FieldType == typeof(Material)) { var m = f.GetValue(mb) as Material; if (m != null) mats.Add(m); }
                    else if (f.FieldType == typeof(Material[])) { if (f.GetValue(mb) is Material[] a) foreach (var m in a) if (m != null) mats.Add(m); }
                }
            }
            var sb = new StringBuilder("shader,supported,passes,materials,keywords(例)\n");
            foreach (var g in mats.GroupBy(m => m.shader).OrderBy(g => g.Key != null ? g.Key.name : ""))
            {
                var s = g.Key; var kw = g.SelectMany(m => m.shaderKeywords).Distinct().OrderBy(x => x).Take(12);
                sb.AppendLine(string.Join(",", s != null ? s.name : "(null)", s != null && s.isSupported, s != null ? s.passCount : 0, g.Count(), string.Join(" ", kw)));
            }
            // 自作シェーダーの材質の、描き方（pass）の有効・無効と、霧の設定（ビルドで外された物がないかを見る）
            sb.AppendLine("\nmaterial,shader,DepthOnly,DepthNormals,ShadowCaster");
            foreach (var m in mats.Where(m => m.shader != null && (m.shader.name.Contains("SG_") || m.shader.name.StartsWith("PixelCity"))).OrderBy(m => m.name))
                sb.AppendLine(string.Join(",", m.name, m.shader.name, m.GetShaderPassEnabled("DepthOnly"), m.GetShaderPassEnabled("DepthNormals"), m.GetShaderPassEnabled("ShadowCaster")));
            sb.AppendLine($"\nfog（場面を読んだ直後）={RenderSettings.fog} mode={RenderSettings.fogMode}");
            File.WriteAllText(Path.Combine(_out, "shaders.csv"), sb.ToString(), new UTF8Encoding(true));
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        static bool IsForeground() { GetWindowThreadProcessId(GetForegroundWindow(), out uint pid); return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }
#else
        static bool IsForeground() => true;
#endif
    }
}
