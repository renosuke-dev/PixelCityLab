using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 実験B Phase B-2（2026-12-08 まとめ作業 塊F）：32棟の街で、住民と車を動かす。シーンは Scenes/TownLife.unity（StandardTown の複製。StandardTown は静止の街のまま）。
    /// - 思考と車は TownSimulation（Unity に依存しない。B-1 と同じ思考のコード）。決まった刻み（ゲーム内10秒）で進めるので、速さを変えても結果は同じ（E6）。
    /// - 時間：等速（×1）でゲーム内の1分が実時間の1秒（1日＝実時間24分）。↑↓ で ×1・×5・×20・×60、Space で一時停止。
    /// - 住民の絵：人物の板（PersonBillboard）。歩く絵はないので、立った絵のまま、進む向きに合わせて4つの向きの絵が切り替わる。
    ///   歩道で重ならないように、歩くときは進む向きの横へ、住民ごとに少しずらす（±0.16。思考の結果は変えない）。
    ///   家と職場の中にいる住民は隠す（hideIndoors）。外食の店では、店の前に立つ。
    /// - 車：Prefab を、経路の上の位置と向きに置く。信号機は TownSignalHead が灯りを切り替える。
    /// </summary>
    public class TownLifeDriver : MonoBehaviour
    {
        [Tooltip("街の定義（TownSpec_StandardTown.txt）")] public TextAsset townSpec;
        [Tooltip("乱数の種。記録と同じにするには 20261208")] public long seed = 20261208;
        [Tooltip("住民の数（標準30。重さの確認で100・300）")] public int residentCount = 30;
        [Tooltip("再生を始めたときの時刻（時）。1日目 0:00 からこの時刻まで一気に進めてから表示する")] [Range(0f, 47f)] public float startHour = 7f;
        public float[] speeds = { 1f, 5f, 20f, 60f };
        public int speedIndex = 1;
        public bool paused;
        [Tooltip("家と職場の中にいる住民を隠す")] public bool hideIndoors = true;
        public List<GameObject> personPrefabs = new List<GameObject>();
        public List<GameObject> carPrefabs = new List<GameObject>();
        [Header("2026-12-08 重さの対策と作り込みの見本 塊E")]
        [Tooltip("街の暮らしの追加（曜日、子ども、買い物・公園・カフェ・人に会う、バス、天気）。OFF なら足す前と同じ")] public bool townLife = true;
        [Tooltip("座った絵（女性・男性）。ベンチとカフェの席に座っているとき")] public GameObject sitWoman, sitMan;

        const int MaxStepsPerFrame = 4000;
        public TownSimulation Town { get; private set; }
        public Simulation Simulation => Town?.Sim;
        public float Speed => speeds[Mathf.Clamp(speedIndex, 0, speeds.Length - 1)];
        public int SelectedResident { get; set; } = -1;
        /// <summary>補間を含めた今の時刻（ゲーム内の秒、小数）。光の変化に使う。</summary>
        public double SmoothTime => Town == null ? 0 : Town.Time + _pendingSeconds;
        public IReadOnlyList<Transform> ResidentViews => _residentViews;
        public IReadOnlyList<Transform> CarViews => _carViews;

        readonly List<Transform> _residentViews = new List<Transform>(), _carViews = new List<Transform>();
        readonly List<Transform> _sitViews = new List<Transform>();
        Vec2[] _prevRes, _prevCar; Vec2[] _prevCarDir;
        double _pendingSeconds;

        void Awake() => Restart();

        public void Restart()
        {
            var spec = TownSpec.Parse(townSpec.text);
            Town = new TownSimulation(spec, (ulong)seed, residentCount, false, townLife);
            Town.RunUntil((long)(startHour * GameTime.SecondsPerHour));
            _pendingSeconds = 0;
            CreateViews();
            Snap();
        }

        /// <summary>指定の時刻まで進める（戻すときは作り直す）。連続画像を撮るときにも使う。</summary>
        public void JumpTo(long time)
        {
            if (time < Town.Time) { float keep = startHour; startHour = 0; Restart(); startHour = keep; }
            Town.RunUntil(time);
            _pendingSeconds = 0;
            Snap();
        }

        GameObject Prefab(List<GameObject> list, string name)
        {
            foreach (var p in list) if (p != null && p.name == name) return p;
            return list.Count > 0 ? list[0] : null;
        }

        void CreateViews()
        {
            foreach (var v in _residentViews) if (v != null) Destroy(v.gameObject);
            foreach (var v in _carViews) if (v != null) Destroy(v.gameObject);
            foreach (var v in _sitViews) if (v != null) Destroy(v.gameObject);
            _residentViews.Clear(); _carViews.Clear(); _sitViews.Clear();
            var people = new GameObject("住民").transform; people.SetParent(transform, false);
            var cars = new GameObject("車").transform; cars.SetParent(transform, false);
            foreach (var info in Town.Infos)
            {
                var go = Instantiate(Prefab(personPrefabs, info.Sprite), people);
                go.name = info.Resident.Name;
                _residentViews.Add(go.transform);
                // 座った絵（女性の絵の人は女性、ほかは男性。子どもは男性の絵を使う）
                var sit = info.Sprite.Contains("Woman") ? sitWoman : sitMan;
                Transform sv = null;
                if (sit != null) { var s = Instantiate(sit, people); s.name = info.Resident.Name + "（座る）"; s.SetActive(false); sv = s.transform; }
                _sitViews.Add(sv);
            }
            foreach (var car in Town.Traffic.Cars)
            {
                var go = Instantiate(Prefab(carPrefabs, car.Kind), cars);
                go.name = $"{car.Kind}（{car.Route.Name}）";
                _carViews.Add(go.transform);
            }
            _prevRes = new Vec2[Town.Sim.Residents.Count];
            _prevCar = new Vec2[Town.Traffic.Cars.Count]; _prevCarDir = new Vec2[Town.Traffic.Cars.Count];
        }

        void Update()
        {
            HandleInput();
            if (!paused)
            {
                _pendingSeconds += Time.unscaledDeltaTime * 60.0 * Speed;
                long step = Town.Sim.Settings.StepSeconds; int steps = 0;
                while (_pendingSeconds >= step && steps < MaxStepsPerFrame)
                {
                    Remember();
                    Town.Step();
                    _pendingSeconds -= step; steps++;
                }
                if (steps == MaxStepsPerFrame) _pendingSeconds = 0;
            }
            UpdateViews(Mathf.Clamp01((float)(_pendingSeconds / Town.Sim.Settings.StepSeconds)));
        }

        void HandleInput()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) paused = !paused;
            if (k.upArrowKey.wasPressedThisFrame) speedIndex = Mathf.Min(speedIndex + 1, speeds.Length - 1);
            if (k.downArrowKey.wasPressedThisFrame) speedIndex = Mathf.Max(speedIndex - 1, 0);
            if (k.tabKey.wasPressedThisFrame) SelectedResident = (SelectedResident + 1) % Town.Sim.Residents.Count;
            if (k.escapeKey.wasPressedThisFrame) SelectedResident = -1;
            if (k.iKey.wasPressedThisFrame) hideIndoors = !hideIndoors;
            // 2026-12-08 塊E：N＝次の日の同じ時刻へ、W＝天気（自動→晴れ→くもり→雨→自動）
            if (k.nKey.wasPressedThisFrame) JumpTo(Town.Time + GameTime.SecondsPerDay);
            if (k.wKey.wasPressedThisFrame && Town.Weather != null)
                Town.Weather.Override = Town.Weather.Override == null ? WeatherKind.Sunny : Town.Weather.Override == WeatherKind.Sunny ? WeatherKind.Cloudy
                    : Town.Weather.Override == WeatherKind.Cloudy ? WeatherKind.Rain : (WeatherKind?)null;
        }

        void Remember()
        {
            for (int i = 0; i < _prevRes.Length; i++) _prevRes[i] = Town.Sim.Residents[i].Position;
            for (int i = 0; i < _prevCar.Length; i++) { _prevCar[i] = Town.Traffic.Cars[i].Position; _prevCarDir[i] = Town.Traffic.Cars[i].Direction; }
        }

        void Snap() { Remember(); UpdateViews(1f); }

        /// <summary>住民が建物の中にいるか（家と職場。外食の店は外に立つ）。</summary>
        public bool Indoors(Resident r) =>
            r.Bus == BusPhase.Riding // バスに乗っている（2026-12-08 塊E）
            || (r.Traveling && r.Target != null && r.Target.Elevation > 0 && r.Route != null && r.Route.OnLastSegment) // 屋上の席へ上がる途中
            || (!r.Traveling && r.At != null && (r.At.Kind == PlaceKind.Home || r.At.Kind == PlaceKind.Work));

        /// <summary>座っているか（ベンチとカフェの席で、行き先の行動をしている）。</summary>
        public static bool Sitting(Resident r) => !r.Traveling && r.At != null && r.At.Sitting;

        void UpdateViews(float t)
        {
            var res = Town.Sim.Residents;
            for (int i = 0; i < _residentViews.Count; i++)
            {
                var r = res[i]; var v = _residentViews[i];
                bool show = !(hideIndoors && Indoors(r));
                var sv = i < _sitViews.Count ? _sitViews[i] : null;
                bool sit = show && sv != null && Sitting(r);
                if (sv != null && sv.gameObject.activeSelf != sit) sv.gameObject.SetActive(sit);
                if (sit)
                {
                    // 座った絵：席の位置（屋上は高さも）。ベンチは前を、テーブルの席はテーブルを向く
                    var at = r.At; var sp = r.Position;
                    var face = at.FaceCenter ? at.Door - sp : at.Outward;
                    sv.position = new Vector3((float)sp.X, (float)at.Elevation + TownHeightField.Road(sp.X, sp.Z), (float)sp.Z); // 2026-12-09 塊G：高低差のある街では道の高さを足す
                    if (face.Length > 1e-6) sv.rotation = Quaternion.LookRotation(new Vector3((float)face.X, 0f, (float)face.Z), Vector3.up);
                    show = false;
                }
                if (v.gameObject.activeSelf != show) v.gameObject.SetActive(show);
                if (!show) continue;
                var p = r.Traveling ? Vec2.Lerp(_prevRes[i], r.Position, t) : r.Position;
                Vector3 facing;
                if (r.Traveling)
                {
                    var d = r.Position - _prevRes[i];
                    if (d.Length < 1e-6 && r.Route != null) d = r.Route.Position - p;
                    facing = d.Length > 1e-6 ? new Vector3((float)d.X, 0f, (float)d.Z).normalized : v.forward;
                    // 歩道の中で、進む向きの横へ住民ごとに少しずらす
                    var side = new Vector3(facing.z, 0f, -facing.x) * (((r.Id % 5) - 2) * 0.08f);
                    v.position = new Vector3((float)p.X, TownHeightField.Road(p.X, p.Z), (float)p.Z) + side;
                }
                else
                {
                    // 立って過ごす所（公園の小道）とバス停では、外向き（道路・小道の側）を向く。建物の前では建物を向く
                    bool outwardFacing = r.At != null && (r.At.Kind == PlaceKind.Park || r.At.Kind == PlaceKind.BusStop);
                    facing = r.At != null ? new Vector3((float)r.At.Outward.X, 0f, (float)r.At.Outward.Z) * (outwardFacing ? 1f : -1f) : Quaternion.Euler(0f, r.Id * 47f, 0f) * Vector3.forward;
                    v.position = new Vector3((float)p.X, TownHeightField.Road(p.X, p.Z), (float)p.Z);
                }
                if (r.Bus == BusPhase.Waiting && r.BusFrom >= 0 && Town.Bus != null)
                {
                    var o = Town.Bus.Stop(r.BusFrom).Outward; facing = new Vector3((float)o.X, 0f, (float)o.Z); // バス停で待つ：道路を向く
                }
                if (facing.sqrMagnitude > 1e-6) v.rotation = Quaternion.LookRotation(facing, Vector3.up);
            }
            var cars = Town.Traffic.Cars;
            for (int i = 0; i < _carViews.Count; i++)
            {
                var c = cars[i];
                bool jumped = Vec2.Distance(_prevCar[i], c.Position) > 2.0; // 通り抜けの経路で始めへ戻った
                var p = jumped ? c.Position : Vec2.Lerp(_prevCar[i], c.Position, t);
                var d = jumped ? c.Direction : Vec2.Lerp(_prevCarDir[i], c.Direction, t);
                var cp = new Vector3((float)p.X, TownHeightField.Road(p.X, p.Z), (float)p.Z); // 2026-12-09 塊G：道の高さと、坂の傾き
                _carViews[i].SetPositionAndRotation(cp, TownHeightField.CarRotation(cp, new Vector3((float)d.X, 0f, (float)d.Z)));
            }
        }
    }
}
