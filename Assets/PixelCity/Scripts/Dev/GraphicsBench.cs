using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Profiling;
using Debug = UnityEngine.Debug;

namespace PixelCity.Dev
{
    /// <summary>
    /// 基準の計測（2026-12-07 まとめ作業の塊C、提案書 3-3「性能の測り方」）。
    /// 起動の引数に -pixelBench があるときだけ動く。エディタの再生や、引数なしの起動では何もしない。
    ///
    /// 測る動作：L2静止、L2回転（30秒で一周）、L2からL1へのズーム（30秒）、L1静止。条件：ボケあり（標準）、ボケなし。
    /// 1回＝準備10秒のあと30秒。3回くり返す（回 → ボケ → 動作 の順に回し、時間による変化が条件の差に出にくいようにする）。
    /// 結果は -benchOut のフォルダ（省略時は persistentDataPath）に bench_results.csv と bench_env.txt を書き、終了する。
    /// 引数：-benchReps 回数、-benchPrep 秒、-benchMeasure 秒（試しに短く動かすとき用）。
    /// 2026-12-08 重さの対策 塊B で追加：-benchActions 動作（カンマ区切り。名前か番号。例 L2静止,L1静止 または 0,3）、-benchDof on／off／both（省略時は both）。省略時は前と同じ。
    /// 2026-12-24 Phase 3 で追加：-benchSet phase3（動作を Phase3Cam の 10か所・回転 2通り・ズームに替える。ボケは標準の「なし」だけ。-benchActions で選べる）、-benchRenderScale 倍率（ビルドのメモリの上だけで Render Scale を変える。GPU と CPU のどちらが限界かを見るとき用）。結果に Batches・SetPass・三角形の平均を足した。
    /// </summary>
    public class GraphicsBench : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pixelBench") < 0) return;
            var go = new GameObject("GraphicsBench");
            DontDestroyOnLoad(go);
            go.AddComponent<GraphicsBench>();
            // 2026-12-09 人物と車の直し 塊E：-benchHour 時刻（例 21）。静止の街は、その時刻の光（TownSun）を当てる。街の暮らしは、2日目のその時刻から始める
            float hour = ArgFloat("-benchHour", -1f);
            if (hour >= 0f) ApplyHour(hour);
        }

        /// <summary>静止の街：TownSun の時刻の光（太陽・環境光・街灯の灯具の発光・窓の明かり）を当てる。エディタの LightPresets.Apply と同じ値。街の暮らし：始める時刻を2日目のその時刻にする。</summary>
        static void ApplyHour(float hour)
        {
            var driver = FindFirstObjectByType<PixelCity.Behavior.TownLifeDriver>();
            if (driver != null) { driver.startHour = 24f + hour; return; }
            var mark = FindFirstObjectByType<TownSunLight>(); if (mark == null) return;
            TownClock.ShotHour = hour; // 2026-12-09 空気感 塊E：時刻で値を変える物（色調整・空中の粒・かすみの色・学校の時計）にも、その時刻を渡す
            var sun = mark.GetComponent<Light>(); var st = TownSun.Evaluate(hour); var s = st.setting;
            sun.transform.rotation = Quaternion.Euler(s.sunEuler); sun.useColorTemperature = true; sun.colorTemperature = s.kelvin; sun.color = Color.white; sun.intensity = s.intensity; sun.shadowStrength = st.shadowStrength;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = s.sky; RenderSettings.ambientEquatorColor = s.equator; RenderSettings.ambientGroundColor = s.ground;
            var mats = new HashSet<Material>(); if (mark.lampMaterial != null) mats.Add(mark.lampMaterial);
            var ll = FindFirstObjectByType<PixelCity.LookTest.LampLights>(); if (ll != null && ll.lampMaterial != null) mats.Add(ll.lampMaterial);
            foreach (var m in mats) m.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * s.lamps);
            var w = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "窓の明かり");
            if (w != null) TownSun.ApplyWindows(w, s.windows);
        }

        static readonly string[] Actions = { "L2静止", "L2回転", "L2からL1へズーム", "L1静止" };

        Phase3Cam _cam3; // -benchSet phase3 のときだけ
        ProfilerRecorder _batches, _setpass, _tris; double _bSum, _sSum, _tSum; int _cN;
        CameraRig _rig;
        DepthOfField _dof;
        string _action;
        float _t, _measure;
        bool _measuring;
        readonly List<float> _frames = new List<float>();
        // 2026-12-10 塊C：メインスレッド・描画スレッド・GPU の1コマの時間（FrameTimingManager。ビルドでは Player Settings の Frame Timing Stats が要る。取れないと 0）
        double _mainSum, _renderSum, _gpuSum; int _timingN, _gpuN;
        readonly FrameTiming[] _timing = new FrameTiming[1];
        int _fgFrames, _checkedFrames;
        long _maxWorkingSet, _maxPrivate, _maxAllocated, _maxReserved;
        float _nextMemSample;

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            while (!SplashScreen.isFinished) yield return null;
            yield return new WaitForSecondsRealtime(2f);

            int reps = ArgInt("-benchReps", 3);
            float prep = ArgFloat("-benchPrep", 10f);
            _measure = ArgFloat("-benchMeasure", 30f);
            string outDir = ArgString("-benchOut", Application.persistentDataPath);
            Directory.CreateDirectory(outDir);

            _rig = FindFirstObjectByType<CameraRig>();
            var follow = FindFirstObjectByType<DepthOfFieldFocusFollow>();
            if (follow != null) follow.GetComponent<Volume>().profile.TryGet(out _dof);
            bool phase3 = ArgString("-benchSet", "") == "phase3"; if (phase3) _cam3 = new Phase3Cam();
            var names = phase3 ? Phase3Cam.Names : Actions;
            float scale = ArgFloat("-benchRenderScale", 0f); if (scale > 0f && !Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset ua) ua.renderScale = scale;
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"); _setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            WriteEnv(Path.Combine(outDir, "bench_env.txt"));

            var actions = ArgString("-benchActions", null)?.Split(',')
                .Select(a => int.TryParse(a, out int i) && i >= 0 && i < names.Length ? names[i] : a).Where(a => Array.IndexOf(names, a) >= 0).ToArray();
            if (actions == null || actions.Length == 0) actions = names;
            string dofArg = ArgString("-benchDof", "both");
            var dofs = phase3 ? new[] { false } : dofArg == "on" ? new[] { true } : dofArg == "off" ? new[] { false } : new[] { true, false };

            var csv = new StringBuilder();
            csv.AppendLine("rep,dof,action,frames,seconds,avg_fps,p95_ms,p99_ms,max_ms,working_set_mb,private_mb,unity_allocated_mb,unity_reserved_mb,foreground_pct,screen,main_ms,render_ms,gpu_ms,timing_frames,batches,setpass,triangles");
            for (int rep = 1; rep <= reps; rep++)
                foreach (bool dofOn in dofs)
                    foreach (var action in actions)
                    {
                        if (_dof != null) _dof.active = dofOn;
                        _action = action;
                        _t = 0;
                        _measuring = false;
                        Pose(0f);
                        yield return new WaitForSecondsRealtime(prep);

                        _bSum = _sSum = _tSum = 0; _cN = 0; _frames.Clear(); _mainSum = _renderSum = _gpuSum = 0; _timingN = _gpuN = 0;
                        _fgFrames = _checkedFrames = 0;
                        _maxWorkingSet = _maxPrivate = _maxAllocated = _maxReserved = 0;
                        _nextMemSample = 0;
                        _t = 0;
                        _measuring = true;
                        var sw = Stopwatch.StartNew();
                        while (_t < _measure) yield return null;
                        _measuring = false;
                        double seconds = sw.Elapsed.TotalSeconds;
                        SampleMemory();

                        var sorted = _frames.OrderBy(f => f).ToList();
                        float P(double q) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * q))] * 1000f;
                        double avgFps = _frames.Count / _frames.Sum();
                        csv.AppendLine(string.Join(",", rep, dofOn ? "on" : "off", action, _frames.Count, seconds.ToString("0.00"),
                            avgFps.ToString("0.0"), P(0.95).ToString("0.00"), P(0.99).ToString("0.00"), P(1.0).ToString("0.00"),
                            Mb(_maxWorkingSet), Mb(_maxPrivate), Mb(_maxAllocated), Mb(_maxReserved),
                            (_checkedFrames > 0 ? 100.0 * _fgFrames / _checkedFrames : -1).ToString("0"), Screen.width + "x" + Screen.height,
                            (_timingN > 0 ? _mainSum / _timingN : 0).ToString("0.00"), (_timingN > 0 ? _renderSum / _timingN : 0).ToString("0.00"), (_gpuN > 0 ? _gpuSum / _gpuN : 0).ToString("0.00"), _timingN, (_bSum / Math.Max(1, _cN)).ToString("0"), (_sSum / Math.Max(1, _cN)).ToString("0"), (_tSum / Math.Max(1, _cN)).ToString("0")));
                        File.WriteAllText(Path.Combine(outDir, "bench_results.csv"), csv.ToString(), new UTF8Encoding(true));
                    }
            File.WriteAllText(Path.Combine(outDir, "bench_done.txt"), DateTime.Now.ToString("s"));
            Application.Quit();
        }

        void Update()
        {
            if (_rig == null || _action == null) return;
            float dt = Time.unscaledDeltaTime;
            if (_measuring)
            {
                _frames.Add(dt); _bSum += _batches.LastValue; _sSum += _setpass.LastValue; _tSum += _tris.LastValue; _cN++;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
                {
                    var ft = _timing[0];
                    if (ft.cpuMainThreadFrameTime > 0) { _mainSum += ft.cpuMainThreadFrameTime; _renderSum += ft.cpuRenderThreadFrameTime; _timingN++; }
                    if (ft.gpuFrameTime > 0) { _gpuSum += ft.gpuFrameTime; _gpuN++; }
                }
                _t += dt;
                if (Time.frameCount % 10 == 0)
                {
                    _checkedFrames++;
                    if (IsForeground()) _fgFrames++;
                }
                if (_t >= _nextMemSample)
                {
                    SampleMemory();
                    _nextMemSample = _t + 1f;
                }
            }
            Pose(_measuring ? Mathf.Clamp01(_t / _measure) : 0f);
        }

        /// <summary>動作ごとのカメラの位置。u は計測の進み具合（0〜1）。</summary>
        void Pose(float u)
        {
            if (_cam3 != null) { _cam3.Pose(_action, u); return; }
            _rig.ResetToHome();
            float zoom = _action == "L1静止" ? 0f : _action == "L2からL1へズーム" ? 1f - u : 1f;
            if (_action == "L2回転") _rig.yaw = _rig.homeYaw + 360f * u;
            _rig.zoom = zoom;
            _rig.ZoomTarget = zoom;
            _rig.Apply();
        }

        void SampleMemory()
        {
            // Mono の Process.WorkingSet64 は 0 を返したので（2026-12-07 に確認）、Windows の関数で取る
            var (workingSet, privateBytes) = ProcessMemory();
            _maxWorkingSet = Math.Max(_maxWorkingSet, workingSet);
            _maxPrivate = Math.Max(_maxPrivate, privateBytes);
            _maxAllocated = Math.Max(_maxAllocated, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
            _maxReserved = Math.Max(_maxReserved, UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong());
        }

        void WriteEnv(string path)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var sb = new StringBuilder();
            sb.AppendLine("time=" + DateTime.Now.ToString("s"));
            sb.AppendLine("unity=" + Application.unityVersion);
            sb.AppendLine("screen=" + Screen.width + "x" + Screen.height + " mode=" + Screen.fullScreenMode);
            sb.AppendLine("quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " vSync=" + QualitySettings.vSyncCount + " targetFrameRate=" + Application.targetFrameRate);
            if (urp != null) sb.AppendLine("urp=" + urp.name + " renderScale=" + urp.renderScale + " msaa=" + urp.msaaSampleCount + " hdr=" + urp.supportsHDR);
            sb.AppendLine("gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceType + " vram=" + SystemInfo.graphicsMemorySize + "MB");
            sb.AppendLine("cpu=" + SystemInfo.processorType + " cores=" + SystemInfo.processorCount + " ram=" + SystemInfo.systemMemorySize + "MB");
            sb.AppendLine("cameraRig=" + (_rig != null) + " dof=" + (_dof != null) + " wind=" + (FindFirstObjectByType<PixelWind>() != null));
            sb.AppendLine("args=" + string.Join(" ", Environment.GetCommandLineArgs().Skip(1)));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        static string Mb(long bytes) => (bytes / 1048576.0).ToString("0");

        static string ArgString(string name, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        static int ArgInt(string name, int fallback) => int.TryParse(ArgString(name, null), out int v) ? v : fallback;
        static float ArgFloat(string name, float fallback) =>
            float.TryParse(ArgString(name, null), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        static bool IsForeground()
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct ProcessMemoryCounters
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
                QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);

        /// <summary>作業セット（実際にメモリに載っている量）と、確保済みの専用メモリ（PagefileUsage）。</summary>
        static (long, long) ProcessMemory()
        {
            var c = new ProcessMemoryCounters { cb = (uint)System.Runtime.InteropServices.Marshal.SizeOf<ProcessMemoryCounters>() };
            if (!K32GetProcessMemoryInfo(GetCurrentProcess(), ref c, c.cb)) return (0, 0);
            return ((long)c.WorkingSetSize.ToUInt64(), (long)c.PagefileUsage.ToUInt64());
        }
#else
        static bool IsForeground() => true;
        static (long, long) ProcessMemory() => (0, 0);
#endif
    }
}
