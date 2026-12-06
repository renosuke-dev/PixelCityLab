using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 実験B（B-1）のシミュレーションを、再生中に動かし、住民の円柱を動かす。
    /// 時間の進め方：等速（×1）で、ゲーム内の1分が実時間の1秒。シミュレーションは決まった刻み（10秒）でだけ進めるので、
    /// 速さを変えても、フレームの速さが変わっても、判断の結果は記録（Docs/B-1_行動の記録_*.md）と同じになる。
    ///
    /// 操作：Space で一時停止・再開、↑↓ で速さ、Tab で詳しく見る住民を切り替える（画面左上のボタンでも同じ）。
    /// カメラの操作は CameraRig のまま（右ドラッグ・Q/E で回転、ホイールでズーム、WASD でパン）。
    /// </summary>
    public class BehaviorLabDriver : MonoBehaviour
    {
        [Tooltip("乱数の種。記録と同じにするには 20261207")]
        public long seed = 20261207;
        [Tooltip("再生を始めたときに表示する、ゲーム内の時刻（時）。1日目 0:00 からこの時刻まで一気に進めてから表示する")]
        [Range(0f, 47f)] public float startHour = 6f;
        [Tooltip("速さの段階（等速＝ゲーム内1分が実時間1秒）")]
        public float[] speeds = { 1f, 5f, 20f, 60f };
        [Tooltip("始めの速さ（speeds の番号）")]
        public int speedIndex = 1;
        public bool paused;

        [Header("住民の見た目（灰色の円柱）")]
        public float residentHeight = 0.6f;
        public float residentRadius = 0.18f;
        public Material residentMaterial;

        /// <summary>1フレームで進める計算の回数の上限（重くなったときに止まらないように）。</summary>
        const int MaxStepsPerFrame = 4000;
        /// <summary>住民ごとに残す、最近の判断の数（画面用）。</summary>
        const int HistoryLength = 4;

        public Simulation Simulation { get; private set; }
        public float Speed => speeds[Mathf.Clamp(speedIndex, 0, speeds.Length - 1)];
        public int SelectedResident { get; set; }
        public IReadOnlyList<Transform> Views => _views;

        readonly List<Transform> _views = new List<Transform>();
        readonly List<Queue<Decision>> _history = new List<Queue<Decision>>();
        Vec2[] _previous;
        double _pendingSeconds;

        void Awake()
        {
            Restart();
        }

        /// <summary>1日目 0:00 から作り直し、startHour まで進める。</summary>
        public void Restart()
        {
            Simulation = LabLayout.CreateSimulation(new SimulationSettings { Seed = (ulong)seed, KeepLog = false });
            _history.Clear();
            foreach (var r in Simulation.Residents)
            {
                var q = new Queue<Decision>();
                if (r.LastDecision != null) q.Enqueue(r.LastDecision);
                _history.Add(q);
            }
            Simulation.Decided += OnDecided;
            Simulation.RunUntil((long)(startHour * GameTime.SecondsPerHour));
            _pendingSeconds = 0;
            CreateViews();
            SnapViews();
        }

        /// <summary>指定の時刻まで進める（戻すときは作り直してから進める）。記録用の連続画像を撮るときにも使う。</summary>
        public void JumpTo(long time)
        {
            if (time < Simulation.Time)
            {
                float keep = startHour;
                startHour = 0;
                Restart();
                startHour = keep;
            }
            Simulation.RunUntil(time);
            _pendingSeconds = 0;
            SnapViews();
        }

        public IEnumerable<Decision> History(int residentIndex) => _history[residentIndex];

        void OnDecided(Decision d)
        {
            var q = _history[d.Resident.Id];
            q.Enqueue(d);
            while (q.Count > HistoryLength) q.Dequeue();
        }

        void CreateViews()
        {
            foreach (var v in _views)
                if (v != null) Destroy(v.gameObject);
            _views.Clear();

            var parent = transform.Find("Residents");
            if (parent == null)
            {
                parent = new GameObject("Residents").transform;
                parent.SetParent(transform, false);
            }
            foreach (var r in Simulation.Residents)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = r.Name;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localScale = new Vector3(residentRadius * 2f, residentHeight * 0.5f, residentRadius * 2f);
                if (residentMaterial != null) go.GetComponent<MeshRenderer>().sharedMaterial = residentMaterial;
                _views.Add(go.transform);
            }
            _previous = new Vec2[Simulation.Residents.Count];
        }

        void Update()
        {
            HandleInput();
            if (!paused)
            {
                _pendingSeconds += Time.unscaledDeltaTime * 60.0 * Speed;
                long step = Simulation.Settings.StepSeconds;
                int steps = 0;
                while (_pendingSeconds >= step && steps < MaxStepsPerFrame)
                {
                    for (int i = 0; i < _previous.Length; i++) _previous[i] = Simulation.Residents[i].Position;
                    Simulation.Step();
                    _pendingSeconds -= step;
                    steps++;
                }
                if (steps == MaxStepsPerFrame) _pendingSeconds = 0;
            }
            UpdateViews(Mathf.Clamp01((float)(_pendingSeconds / Simulation.Settings.StepSeconds)));
        }

        void HandleInput()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) paused = !paused;
            if (k.upArrowKey.wasPressedThisFrame) speedIndex = Mathf.Min(speedIndex + 1, speeds.Length - 1);
            if (k.downArrowKey.wasPressedThisFrame) speedIndex = Mathf.Max(speedIndex - 1, 0);
            if (k.tabKey.wasPressedThisFrame) SelectedResident = (SelectedResident + 1) % Simulation.Residents.Count;
        }

        /// <summary>計算の刻みの間を補って、なめらかに動かす（等速のときに10秒刻みの段差が見えないように）。</summary>
        void UpdateViews(float t)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                var r = Simulation.Residents[i];
                var p = r.Traveling ? Vec2.Lerp(_previous[i], r.Position, t) : r.Position;
                _views[i].position = BehaviorLabGeometry.ToWorld(p, BehaviorLabGeometry.SidewalkHeight + residentHeight * 0.5f);
            }
        }

        void SnapViews()
        {
            for (int i = 0; i < _previous.Length; i++) _previous[i] = Simulation.Residents[i].Position;
            UpdateViews(1f);
        }
    }
}
