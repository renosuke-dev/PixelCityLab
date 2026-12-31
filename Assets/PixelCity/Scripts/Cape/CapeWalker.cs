using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1b 歩いて見る仕組み）：岬のシーン（Cape_Phase4）と、その写しの試し（試し8）だけで使う。人物をキーで動かし、カメラを、固定アングルと3人称視点で切り替える。
    /// - W・A・S・D／矢印：動かす（カメラの向きが基準）、Q・E：カメラを回す、U・J：見下ろしを上げる・下げる、ホイール：寄せる・引く、C：固定アングル ⇔ 3人称、R：始まりの位置へ、H：説明を出す・消す。
    /// - 人物：町の人物と同じ板（PersonBillboard。光と影も同じ）に、走りの10コマ（4つの向き）。コマは、進んだ距離で送る（足がすべらない）。止まると、立ち姿にいちばん近い1コマ。
    /// - 歩ける所・足もとの高さ：CapeWalkMap（表）。物理の仕組みで動かさない。
    /// - 3人称のカメラ（2026-12-28、その1f で作り直した。向き・見下ろしは CapeCamera）：人物の後ろ斜め上の、いつも同じ位置（距離と見下ろしが、変わらない）。遅れて追わない。物に隠れても、よけない・寄らない。
    ///   高さは、人物の足もとについていく。平らな段の上では、道の土の厚み（1ドットまで）で上下しないように、段の高さ（levels）に固定する。
    ///   カメラが崖や地面の中に入るときだけ（CapeSolid）、入らない所まで、人物の方へ近づける。近づくときと戻るときは、PullTime（0.3秒）ほどで、なめらかに（2026-12-28、その1g）。
    /// - 固定アングルのカメラの値は、変えない（始まりの値を覚えておき、そのまま戻す）。
    /// - 固定アングルのズームとパン（2026-12-31。段2 その1b）：ホイール＝見ている向きに寄せる・引く、右ボタンを押したまま動かす／I（上）・M（下）・N（左）・,（右）＝画面を動かす、Z＝基準の位置（ズームなし・パンなし）へ戻す。中身は CapeZoom。人は、追わない。（G・K・L・O は、町から写した街灯・小物の光の切り替え〔LampLights・PropGlows〕が、このシーンでも使っているので、使わない）
    /// - 今までの見る仕組み（CameraRig など。quiet）は、キーが重なるので、再生の1コマ目のあとに止める。
    /// - 長さの単位は P（1P＝54ドット＝0.421875マス。CapePlan の注）。人の大きさ（person。背丈が何P か）は、岬では 0.7。速さ・半径・歩幅・カメラの距離が、いっしょに変わる（下の数字は、背丈 1P のときの値）。再生中に変えるのは、試し8 だけ（SetScale）。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CapeWalker : MonoBehaviour
    {
        public TextAsset map;
        public PersonBillboard board;
        public Camera cam;
        [Tooltip("キーが重なるので、再生中は止める物（CameraRig、NewTownViews など）")] public Behaviour[] quiet = new Behaviour[0];

        [Header("人物（長さは P。背丈 1P のときの値）")]
        [Tooltip("人の大きさ（背丈が何P か。岬では、CapePlan.Human の 0.7）")] public float person = 1f;
        [Tooltip("始まりの位置（割り付けの、横・奥）")] public Vector2 start;
        [Tooltip("始まりの向き（度。0＝固定アングルの奥、90＝画面の右）")] public float startHeading;
        [Tooltip("平らな所の速さ（1秒に、背丈の何倍か）")] public float speed = 2.8f;
        [Tooltip("階段の速さ（平らな所の何倍か）")] public float stairSpeed = 0.75f;
        public float acceleration = 14f, radius = 0.2f;
        [Tooltip("1周期（10コマ）で進む距離。海辺の町の走る人と同じ 3.42m")] public float stride = 3.42f * 0.25f / 0.421875f;
        public int frames = 10, idleFrame = 4;

        [Header("3人称のカメラ")]
        [Tooltip("見下ろしの、始まりの角度（自動では変わらない。U・J で変える）")] public float pitch = 35f;
        public float fieldOfView = 50f;
        [Tooltip("人物の背丈（縦 720 の画面での画素）：始まり、いちばん引いたとき、いちばん寄せたとき")] public float startPx = 105f, farPx = 92f, nearPx = 160f;
        [Tooltip("Q・E の速さ（度/秒）")] public float turnSpeed = 110f;
        [Tooltip("横へ進むときに、後ろへ回りこむ速さ（度/秒。0 で回りこまない）")] public float followTurn = 40f;
        [Tooltip("平らな段の高さ（ドット。海面＝0）")] public float[] levels = new float[0];
        [Tooltip("崖と地面の形（カメラが、この中に入らないようにする）")] public MeshFilter[] solid = new MeshFilter[0]; [Tooltip("建物（固定アングルのズームで、近づきすぎないようにする）")] public MeshFilter[] tall = new MeshFilter[0];

        public bool ThirdPerson { get; private set; }
        public bool ShowHelp { get; set; } = true;
        public Vector2 Plan { get; private set; }
        public float Heading { get; private set; }
        public float CameraYaw => _eye.Yaw;
        public float CameraPitch => _eye.Pitch;
        /// <summary>人物までのカメラの距離（マス）。</summary>
        public float Distance { get; private set; }
        /// <summary>崖や地面の中に入るので、近づけているか（人物が、ふだんより 1% 以上大きく写っている。寄る途中・戻る途中も）。</summary>
        public bool PulledIn => _pull < 0.99f;
        /// <summary>ホイールで決めた、人物の大きさ（縦 720 の画面での画素）。</summary>
        public float WantSize { get; private set; }
        public float Speed => _vel.magnitude;
        public CapeWalkMap Map => _map;
        /// <summary>今の、人の大きさ（背丈が何P か）。</summary>
        public float Scale { get; private set; } = 1f;
        /// <summary>左下の説明に足す行（試し8 の、今の比）。</summary>
        [System.NonSerialized] public string note = "";
        /// <summary>左下の説明の、終わりに足す行（調整の画面のキー）。</summary>
        [System.NonSerialized] public string more = "";
        /// <summary>マウスが調整の画面の上にある間は、ホイールで、カメラを寄せない。左下の説明を、調整の画面と重なる間だけ、隠す。</summary>
        [System.NonSerialized] public bool mouseBusy, coverHelp;
        /// <summary>確かめ用：キーの代わりに、割り付けの向きで動かす（null でキーに戻る）。</summary>
        [System.NonSerialized] public Vector2? scripted;

        // ---- 固定アングルのズームとパン ----
        CapeZoom _zoom; Vector2 _drag; bool _dragging;
        /// <summary>固定アングルの、基準の位置（ズームなし・パンなし）のカメラの場所。基準の位置にいるか。</summary>
        public Vector3 HomeEye => _zoom != null ? _zoom.Home : cam.transform.position; public bool AtHome => _zoom == null || _zoom.AtHome;
        /// <summary>ズームとパンの今の値（確かめの道具も使う）。最初に使う前は null。</summary>
        public CapeZoom Zoom { get { SetHome(false); return _zoom; } }
        /// <summary>今のカメラの場所を、固定アングルの基準の位置にする。again＝false は、まだ決めていないときだけ。</summary>
        public void SetHome(bool again = true) { if (_zoom != null && !again || ThirdPerson) return; _zoom = new CapeZoom(cam, _map.person * Scale, solid, tall); }
        /// <summary>基準の位置へ戻す。now＝true は、すぐに。</summary>
        public void ViewHome(bool now) { if (_zoom == null) return; _zoom.GoHome(now); if (now && !ThirdPerson) _zoom.Put(cam); }
        /// <summary>撮る道具用：基準の位置にする。元のズームとパンに戻す手続きを返す。</summary>
        public System.Action KeepView() { if (AtHome) return () => { }; var (p, z) = (_zoom.Pan, _zoom.In); ViewHome(true); return () => { _zoom.Set(p, z); if (!ThirdPerson) _zoom.Put(cam); }; }
        void MoveView(float dt)
        {
            var kb = Keyboard.current; var m = Mouse.current; if (kb != null && kb.zKey.wasPressedThisFrame) ViewHome(false);
            if (kb != null) { var d = new Vector2((kb.commaKey.isPressed ? 1 : 0) - (kb.nKey.isPressed ? 1 : 0), (kb.iKey.isPressed ? 1 : 0) - (kb.mKey.isPressed ? 1 : 0)); if (d != Vector2.zero) Zoom.Move(d.normalized * (KeyPan * dt), false); }
            if (m != null)
            {
                var at = m.position.ReadValue(); bool over = !mouseBusy && at.x >= 0 && at.y >= 0 && at.x < Screen.width && at.y < Screen.height; float s = m.scroll.ReadValue().y; if (Mathf.Abs(s) >= 60f) s /= 120f; if (s != 0 && over) Zoom.Wheel(s);
                if (m.rightButton.wasPressedThisFrame) { _dragging = over; _drag = at; } if (!m.rightButton.isPressed) _dragging = false; if (_dragging) { if (at != _drag) Zoom.Move((_drag - at) / Screen.height, true); _drag = at; }
            }
            if (_zoom != null) { _zoom.Tick(dt); _zoom.Put(cam); }
        }
        /// <summary>キーで画面を動かす速さ（1秒に、画面の高さの何倍か）。</summary>
        const float KeyPan = 0.7f;

        CapeWalkMap _map; CapeSolid _solid; readonly CapeCamera _eye = new CapeCamera(); Vector2 _vel; float _phase, _height, _pull = 1f, _pullVel; int _view = -1; bool _quieted;
        Vector3 _fixedPos; Quaternion _fixedRot; float _fixedFov, _fixedNear; GUIStyle _style;
        static readonly float[] Center = { 0f, 180f, -90f, 90f }; // 絵ごとの、体の向きからカメラの向きまでの角度（PersonBillboard.ViewFor と同じ：前・後ろ・左向き・右向き）

        void Awake() { _map = new CapeWalkMap(map.bytes); _solid = new CapeSolid(solid); _eye.SetPitch(pitch, true); Scale = person; }

        void Start()
        {
            WantSize = startPx; ResetPerson(); Picture();
        }

        /// <summary>人物の背丈（マス）。</summary>
        float Tall => _map.person * Scale;

        /// <summary>見下ろし p のとき、人物の背丈が、縦 720 の画面で px 画素に写る距離（カメラは、背丈の 0.6 の高さを見る）。</summary>
        public float DistanceFor(float px, float p)
        {
            float f = 360f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad), s = Mathf.Sin(p * Mathf.Deg2Rad), c = Mathf.Cos(p * Mathf.Deg2Rad), a = 0.4f * Tall, b = -0.6f * Tall, lo = 0.5f * Tall, hi = 90f * Tall;
            float Px(float d) => (a * c / (d - a * s) - b * c / (d - b * s)) * f;
            for (int i = 0; i < 40; i++) { float d = (lo + hi) * 0.5f; if (Px(d) > px) lo = d; else hi = d; }
            return lo;
        }

        public void ResetPerson() => Teleport(start, startHeading, startHeading);

        /// <summary>人物を、割り付けの場所へ移す。カメラは、すぐに cameraYaw の向きへ付く。</summary>
        public void Teleport(Vector2 at, float heading, float cameraYaw)
        {
            Plan = at; Heading = heading; _vel = Vector2.zero; _phase = idleFrame; _height = _map.Height(at); _view = -1;
            transform.position = Foot(); _eye.Snap(cameraYaw, WantSize); if (ThirdPerson) Place();
        }

        public void SetThirdPerson(bool on)
        {
            if (on == ThirdPerson) return;
            ThirdPerson = on;
            if (on) { ThirdPerson = false; SetHome(false); ThirdPerson = true; _fixedPos = cam.transform.position; _fixedRot = cam.transform.rotation; _fixedFov = cam.fieldOfView; _fixedNear = cam.nearClipPlane; _eye.Snap(CameraYaw, WantSize); Place(); }
            else { cam.transform.SetPositionAndRotation(_fixedPos, _fixedRot); cam.fieldOfView = _fixedFov; cam.nearClipPlane = _fixedNear; }
            _view = -1;
        }

        /// <summary>見下ろしの角度を決める（15〜60°）。now＝true は、すぐに。</summary>
        public void SetPitch(float p, bool now = false) { _eye.SetPitch(p, now); if (now && ThirdPerson) Place(); }

        /// <summary>人の大きさを変える（試し8）。足もとの場所は、そのまま。大きくして物に近すぎるときは、離れる所まで動かす。</summary>
        public void SetScale(float k)
        {
            Scale = k; transform.localScale = Vector3.one * k; Plan = _map.Settle(Plan, radius * k); _height = _map.Height(Plan); _vel = Vector2.zero; transform.position = Foot(); if (ThirdPerson) Place();
        }

        Vector3 Foot() => _map.DirToWorld(Plan) * _map.person + Vector3.up * (_height / 128f);
        /// <summary>カメラが見る点（人物の、背丈の 0.6 の高さ）。</summary>
        Vector3 Aim() => _map.DirToWorld(Plan) * _map.person + Vector3.up * (Level(_height) / 128f + 0.6f * Tall);
        /// <summary>足もとの高さ（ドット）→ カメラの高さの元。平らな段の上（道の土や、縁の石の分の、段の高さ −0.5〜＋1.6）では、段の高さのまま。階段に出たら、10ドットの間に、足もとの高さへつながる。</summary>
        float Level(float h)
        {
            foreach (float l in levels) { if (h <= l - 6f || h >= l + 12f) continue; return h < l - 0.5f ? l - 6f + (h - l + 6f) * (6f / 5.5f) : h <= l + 1.6f ? l : l + (h - l - 1.6f) * (12f / 10.4f); }
            return h;
        }
        /// <summary>割り付けの角度（0＝奥、90＝右）→ 世界の、縦の軸の角度。</summary>
        float WorldYaw(float a) => a + _map.yaw;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f); var kb = Keyboard.current; var move = Vector2.zero; float turn = 0;
            if (kb != null)
            {
                if (kb.cKey.wasPressedThisFrame) SetThirdPerson(!ThirdPerson);
                if (kb.rKey.wasPressedThisFrame) ResetPerson();
                if (kb.hKey.wasPressedThisFrame) ShowHelp = !ShowHelp;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
                if (ThirdPerson)
                {
                    if (kb.qKey.isPressed) turn += 1; if (kb.eKey.isPressed) turn -= 1;
                    if (kb.uKey.wasPressedThisFrame) SetPitch(_eye.WantPitch + CapeCamera.PitchStep); if (kb.jKey.wasPressedThisFrame) SetPitch(_eye.WantPitch - CapeCamera.PitchStep);
                }
            }
            if (ThirdPerson && !mouseBusy && Mouse.current != null) { float s = Mouse.current.scroll.ReadValue().y; if (Mathf.Abs(s) >= 60f) s /= 120f; if (s != 0) WantSize = Mathf.Clamp(WantSize * Mathf.Exp(0.12f * s), farPx, nearPx); }
            if (!ThirdPerson && _quieted) MoveView(Mathf.Min(Time.unscaledDeltaTime, 0.1f)); Step(move, dt); Turn(turn, dt);
        }

        void Step(Vector2 move, float dt)
        {
            Vector2 want;
            if (scripted.HasValue) want = Vector2.ClampMagnitude(scripted.Value, 1f);
            else if (move == Vector2.zero) want = Vector2.zero;
            else { float a = (ThirdPerson ? CameraYaw : 0f) * Mathf.Deg2Rad; move.Normalize(); want = new Vector2(move.x * Mathf.Cos(a) + move.y * Mathf.Sin(a), -move.x * Mathf.Sin(a) + move.y * Mathf.Cos(a)); }

            // 階段（坂）では、少しおそく
            var ahead = _vel.sqrMagnitude > 0.01f ? _vel.normalized : want.normalized; float slope = Mathf.Abs(_map.Height(Plan + ahead * 0.1f) - _map.Height(Plan - ahead * 0.1f)) / (0.2f * 54f);
            float k = Mathf.Lerp(1f, stairSpeed, Mathf.InverseLerp(0.2f, 0.7f, slope)), accel = acceleration * Scale; _vel = Vector2.MoveTowards(_vel, want * (speed * Scale * k), accel * dt);
            if (want != Vector2.zero) Heading = Mathf.MoveTowardsAngle(Heading, Mathf.Atan2(want.x, want.y) * Mathf.Rad2Deg, 720f * dt);

            var before = Plan; float hBefore = _height; Plan = _map.Move(Plan, _vel * dt, radius * Scale); var moved = Plan - before; _height = _map.Height(Plan);
            if (dt > 0 && _vel.sqrMagnitude > 0.01f) { float real = moved.magnitude / dt; if (real < _vel.magnitude * 0.98f) _vel = moved.sqrMagnitude > 1e-10f ? Vector2.MoveTowards(_vel, moved / dt, accel * 2f * dt) : _vel * 0.5f; }
            float len = new Vector2(moved.magnitude, (_height - hBefore) / 54f).magnitude / Scale;
            if (dt > 0 && len / dt > 0.25f) _phase = Mathf.Repeat(_phase + len / stride * frames, frames); else if (want == Vector2.zero || len / Mathf.Max(dt, 1e-4f) < 0.1f) _phase = idleFrame;
            transform.position = Foot();
        }

        void Turn(float turn, float dt)
        {
            if (!ThirdPerson) return; _eye.manualTurn = turnSpeed; _eye.followTurn = followTurn; _eye.Tick(dt, Heading, Speed > 0.5f * Scale, turn, WantSize);
        }

        void LateUpdate()
        {
            if (!_quieted) { _quieted = true; foreach (var q in quiet) if (q != null) q.enabled = false; SetHome(false); }
            if (ThirdPerson) Place(Mathf.Min(Time.deltaTime, 0.1f));
            Picture();
        }

        /// <summary>カメラを置く：人物から、決まった向き・見下ろし・距離の所。そこが崖や地面の中のときだけ、近い面（写り始める所までの長さ）を狭めて、入らない所まで近づける。
        /// 近づくとき・戻るときは、PullTime ほどで、なめらかに。dt＝0（始まり、C・R、見下ろしや人の大きさを、すぐに決めたとき）は、すぐに。
        /// 寄る途中では、カメラが崖の中を通る（いつもの所と、入らない所の間に、岩があるため）。その間は、写り始める所を、岩の手前まで進める。岩の内側は写らず、人物は見えたままになる。</summary>
        void Place(float dt = 0f)
        {
            cam.fieldOfView = fieldOfView; var r = Quaternion.Euler(CameraPitch, WorldYaw(CameraYaw), 0); Vector3 at = Aim(), back = r * Vector3.back; float want = DistanceFor(_eye.Size, CameraPitch), near = _fixedNear, room = 1f;
            bool In(float d) => _solid.Inside(at + back * d, r, near, Half(near)); float Free(float d) => _solid.Free(at, back, d, r, near, Half(near)); // 今の near で調べる
            bool hit = In(want); if (hit) { near = CloseNear; room = Free(want) / want; }
            if (dt <= 0f || Mathf.Abs(_pull - room) < 5e-4f) { _pull = room; if (dt <= 0f || room == 1f) _pullVel = 0f; } else _pull = Mathf.SmoothDamp(_pull, room, ref _pullVel, PullTime * 0.42f, Mathf.Infinity, dt); // 0.42：PullTime で、変わる量の 95% が済む
            Distance = want * _pull; if (hit || _pull < 1f) { near = _fixedNear; if (In(Distance)) { near = CloseNear; if (In(Distance)) near += Distance - Free(Distance); } }
            cam.nearClipPlane = near; cam.transform.SetPositionAndRotation(at + back * Distance, r);
        }
        /// <summary>崖や地面の中に入るコマの、近い面までの長さ（マス）と、近づくとき・戻るときにかける時間（秒）。</summary>
        const float CloseNear = 0.05f, PullTime = 0.3f;
        /// <summary>近い面の、横と縦の半分の大きさ。</summary>
        Vector2 Half(float near) { float h = near * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad); return new Vector2(h * cam.aspect, h); }

        /// <summary>コマと、4つの向きの絵。進む向きとカメラの向きから、いちばん近い絵を選ぶ。境目で行ったり来たりしないように、今の絵から 55° 離れるまでは変えない。</summary>
        void Picture()
        {
            int f = Mathf.FloorToInt(_phase) % frames; board.cellIndex = new Vector4(f, frames + f, 2 * frames + f, 3 * frames + f);
            var to = cam.transform.position - transform.position; to.y = 0; if (to.sqrMagnitude < 1e-6f) return; to.Normalize();
            float a = Vector3.SignedAngle(Quaternion.Euler(0, WorldYaw(Heading), 0) * Vector3.forward, to, Vector3.up);
            if (_view < 0 || Mathf.Abs(Mathf.DeltaAngle(a, Center[_view])) > 55f) { float best = 999; for (int i = 0; i < 4; i++) { float d = Mathf.Abs(Mathf.DeltaAngle(a, Center[i])); if (d < best) { best = d; _view = i; } } }
            transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(-Center[_view], Vector3.up) * to, Vector3.up);
        }

        void OnGUI()
        {
            if (!ShowHelp || coverHelp || Event.current.type != EventType.Repaint) return;
            _style ??= new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 6, 6), normal = { textColor = Color.white } };
            var text = new GUIContent($"{(note != "" ? note + "\n" : "")}今：{(ThirdPerson ? "3人称視点" : "固定アングル")}（C で切り替え）\nW A S D・矢印：歩く　R：始まりの位置へ\nQ・E：カメラを回す　ホイール：寄せる・引く（3人称のとき）\nU・J：見下ろしを上げる・下げる（3人称のとき。今 {_eye.WantPitch:F0}°）\n固定アングルのとき…ホイール：寄せる・引く　Z：基準の位置へ戻す\n　　画面を動かす…右ボタンを押したまま動かす、または I（上）M（下）N（左）,（右）\nH：この説明を消す・出す{(more != "" ? "\n" + more : "")}");
            var size = _style.CalcSize(text); _style.Draw(new Rect(10, Screen.height - size.y - 10, size.x, size.y), text, false, false, false, false);
        }
    }
}
