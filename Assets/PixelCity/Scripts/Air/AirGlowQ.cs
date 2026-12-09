using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-10 塊D：空中の粒の、別の表し方の候補（試験用のシーン AirGround_Town だけ。標準は P0＝なし）。
    /// 前回の P1・P2（絵の 1〜2ドットの四角）は、近景では絵の1ドットが画面の約5画素になり、大きく明るい点（ホタルのよう）に見えた（推測）。
    /// - Q1 細かいちり：画面の 1画素の大きさ（Particle System の大きさの上限と下限を、画面の高さの 1/720 にそろえる。距離によらず 1画素）。
    ///   うすい足し合わせ。数は多く、ゆっくり漂う。夕方は、低い太陽の光が当たる所（建物の外枠で、太陽の向きの影を調べる）にだけ、夜は、街灯の光の円すいの中にだけ出す。
    /// - Q2 光の筋：粒を使わない。夕方は、低い太陽の光が建物のすき間から差す所（影の縁の、光が当たる側）に、太陽の向きに沿ったうすい光の帯（カメラを向く細い板。足し合わせ）。
    ///   夜は、街灯の下に、うすい光の円すい。帯と円すいの絵は、端へ消える明るさを 4段に丸め、4×4 の網点でつないだドット絵の絵。
    /// - Q3：Q1 と Q2 の両方。Q0：なし。
    /// - 俯瞰（見ている地面の点まで 30マスより遠い）では出さない。カメラから 3マスより近い帯・円すい・粒は出さない（画面をふさがない）。
    /// - 朝・昼：なし（夕方＝15:30〜18:00、夜＝街灯が点いている間）。時刻は TownClock。
    /// </summary>
    [ExecuteAlways]
    public class AirGlowQ : MonoBehaviour
    {
        public enum Level { Q0 = 0, Q1 = 1, Q2 = 2, Q3 = 3 }
        public Level level = Level.Q0;
        public ParticleSystem dust;
        public Material shaftMaterial, coneMaterial;
        public Light sun;
        public Transform[] lampAnchors = new Transform[0];
        public Color lampColor = new Color(1f, 0.82f, 0.55f);
        [Tooltip("見ている地面の点のまわりの箱（横・高さ・奥行きの半分）")] public Vector3 box = new Vector3(9f, 2.5f, 9f);
        public float dustRateEvening = 700f, dustPerLampNight = 40f, dustLife = 12f, dustAlpha = 0.16f, nightDustAlpha = 0.22f;
        public float shaftAlpha = 0.11f, coneAlpha = 0.07f, l1Distance = 30f, nearCut = 3f;
        public int seed = 20261210;
        [Tooltip("影を作る物（建物の外枠）")] public Bounds[] blockers = new Bounds[0];

        System.Random _rng; float _acc;
        readonly List<Vector3> _near = new List<Vector3>();
        Mesh _mesh; MaterialPropertyBlock _mpb;
        readonly List<(Vector3 p, float w)> _shafts = new List<(Vector3, float)>(); Vector3 _shaftFocus = new Vector3(1e9f, 0, 0); float _shaftHour = -1f;

        void OnEnable() { ResetSeed(); RenderPipelineManager.beginCameraRendering += OnCam; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; if (dust != null) dust.Clear(); }
        public void ResetSeed() { _rng = new System.Random(seed); _acc = 0f; if (dust != null) dust.Clear(); }
        float R() => (float)_rng.NextDouble();

        static float GroundDistance(Vector3 pos, Vector3 fwd) => fwd.y > -0.05f ? 8f : Mathf.Clamp(pos.y / -fwd.y, 2f, 500f);

        Vector3 ToSun()
        {
            if (sun != null) return -sun.transform.forward;
            TownSun.Position(TownClock.Hour(), out float az, out float alt);
            return Quaternion.Euler(-alt, az, 0f) * Vector3.forward;
        }

        static bool Evening(float hour) => hour >= 15.5f && hour <= 18f;

        /// <summary>太陽の向きに、建物の外枠がないか（影でないか）。</summary>
        public bool Lit(Vector3 p, Vector3 toSun)
        {
            var ray = new Ray(p, toSun);
            foreach (var b in blockers) if (b.IntersectRay(ray, out float d) && d < 60f) return false;
            return true;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var cam = Camera.main; if (cam == null) return;
            Step(cam.transform.position, cam.transform.forward, Time.deltaTime, false);
        }

        /// <summary>編集中の撮影：種を戻し、seconds 秒ぶん進める。</summary>
        public void Prewarm(Vector3 camPos, Vector3 camForward, float seconds, float dt = 1f / 15f) { ResetSeed(); for (float t = 0f; t < seconds; t += dt) Step(camPos, camForward, dt, true); }

        public void Step(Vector3 camPos, Vector3 camForward, float dt, bool simulate)
        {
            if (dust == null) return; if (_rng == null) ResetSeed();
            bool on = level == Level.Q1 || level == Level.Q3;
            float g = GroundDistance(camPos, camForward);
            if (!on || g > l1Distance) { if (dust.particleCount > 0) dust.Clear(); return; }
            var focus = camPos + camForward * g; float hour = TownClock.Hour(); float lamps = TownSun.At(hour).lamps;
            if (Evening(hour))
            {
                var ts = ToSun(); Color col = new Color(1f, 0.8f, 0.6f);
                if (sun != null) { col = sun.color * Mathf.Clamp01(sun.intensity); if (sun.useColorTemperature) col *= Mathf.CorrelatedColorTemperatureToRGB(sun.colorTemperature); }
                Emit(dustRateEvening * dt, () => focus + new Vector3((R() * 2f - 1f) * box.x, R() * box.y * 2f, (R() * 2f - 1f) * box.z), p => Lit(p, ts), col, dustAlpha, camPos);
            }
            else if (lamps > 0.05f)
            {
                _near.Clear();
                foreach (var a in lampAnchors) if (a != null && Mathf.Abs(a.position.x - focus.x) < box.x && Mathf.Abs(a.position.z - focus.z) < box.z) _near.Add(a.position);
                if (_near.Count > 0)
                    Emit(dustPerLampNight * _near.Count * dt * lamps, () =>
                    {
                        var a = _near[_rng.Next(_near.Count)]; float t = Mathf.Sqrt(R()); float h = a.y; float r = 0.55f * h * t * Mathf.Sqrt(R()); float th = R() * Mathf.PI * 2f;
                        return a + new Vector3(Mathf.Cos(th) * r, -h * t, Mathf.Sin(th) * r);
                    }, null, lampColor * Mathf.Clamp01(lamps), nightDustAlpha, camPos);
            }
            if (simulate) dust.Simulate(dt, true, false, false);
        }

        void Emit(float amount, System.Func<Vector3> pos, System.Func<Vector3, bool> ok, Color col, float alpha, Vector3 camPos)
        {
            _acc += amount; var ep = new ParticleSystem.EmitParams();
            while (_acc >= 1f)
            {
                _acc -= 1f; var p = pos();
                if (Vector3.Distance(p, camPos) < nearCut || (ok != null && !ok(p))) continue;
                ep.position = p; ep.velocity = new Vector3((R() - 0.5f) * 0.05f, (R() - 0.4f) * 0.02f, (R() - 0.5f) * 0.05f);
                ep.startLifetime = dustLife * (0.6f + 0.8f * R()); ep.startSize = 0.01f; ep.startColor = new Color(col.r, col.g, col.b, alpha * (0.6f + 0.8f * R()));
                dust.Emit(ep, 1);
            }
        }

        // ---------------- 光の筋と円すい（カメラごとに作る） ----------------
        void OnCam(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (level != Level.Q2 && level != Level.Q3) return;
            var t = cam.transform; float g = GroundDistance(t.position, t.forward); if (g > l1Distance) return;
            var focus = t.position + t.forward * g; float hour = TownClock.Hour(); float lamps = TownSun.At(hour).lamps;
            if (_mesh == null) { _mesh = new Mesh { name = "光の筋と円すい（実行中に作る）", hideFlags = HideFlags.HideAndDontSave }; _mesh.MarkDynamic(); }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();
            Material mat = null;
            if (Evening(hour) && shaftMaterial != null)
            {
                var ts = ToSun(); FindShafts(focus, ts, hour);
                Color c = new Color(1f, 0.8f, 0.6f); if (sun != null) { c = sun.color * Mathf.Clamp01(sun.intensity); if (sun.useColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(sun.colorTemperature); }
                c *= shaftAlpha; c.a = 1f;
                foreach (var (p, w) in _shafts)
                {
                    float len = 5f; var top = p + ts * len; var mid = (p + top) * 0.5f;
                    if (Vector3.Distance(mid, t.position) < nearCut + len * 0.5f && Vector3.Distance(p, t.position) < nearCut * 2f) continue;
                    var side = Vector3.Cross(ts, t.position - mid).normalized * (w * 0.5f);
                    int i0 = v.Count; v.Add(p - side); v.Add(p + side); v.Add(top + side); v.Add(top - side);
                    uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                    for (int k = 0; k < 4; k++) col.Add(c);
                    tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
                mat = shaftMaterial;
            }
            else if (lamps > 0.05f && coneMaterial != null)
            {
                Color c = lampColor * Mathf.Clamp01(lamps) * coneAlpha; c.a = 1f; const int N = 12;
                foreach (var a in lampAnchors)
                {
                    if (a == null || Mathf.Abs(a.position.x - focus.x) > box.x * 1.4f || Mathf.Abs(a.position.z - focus.z) > box.z * 1.4f) continue;
                    if (Vector3.Distance(a.position, t.position) < nearCut) continue;
                    float h = a.position.y; float r = 0.55f * h; int i0 = v.Count;
                    for (int k = 0; k <= N; k++) { float th = k * Mathf.PI * 2f / N; v.Add(a.position); uv.Add(new Vector2(k / (float)N, 1f)); col.Add(c); v.Add(a.position + new Vector3(Mathf.Cos(th) * r, -h + 0.01f, Mathf.Sin(th) * r)); uv.Add(new Vector2(k / (float)N, 0f)); col.Add(c); }
                    for (int k = 0; k < N; k++) { int a0 = i0 + k * 2; tri.AddRange(new[] { a0, a0 + 1, a0 + 3, a0, a0 + 3, a0 + 2 }); }
                }
                mat = coneMaterial;
            }
            if (mat == null || v.Count == 0) return;
            _mesh.Clear(); _mesh.SetVertices(v); _mesh.SetUVs(0, uv); _mesh.SetColors(col); _mesh.SetTriangles(tri, 0); _mesh.RecalculateBounds();
            var rp = new RenderParams(mat) { camera = cam, layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(focus, Vector3.one * 200f) };
            Graphics.RenderMesh(rp, _mesh, 0, Matrix4x4.identity);
        }

        /// <summary>光の筋の位置：見ている所のまわりの地面で、光が当たり、太陽の向きに直角な横 0.9 の所が影の所（影の縁の、光の側）。8本まで、1.6 以上離す。</summary>
        void FindShafts(Vector3 focus, Vector3 ts, float hour)
        {
            if ((focus - _shaftFocus).sqrMagnitude < 4f && Mathf.Abs(hour - _shaftHour) < 0.05f) return;
            _shaftFocus = focus; _shaftHour = hour; _shafts.Clear();
            var rng = new System.Random(seed + 17); var perp = Vector3.Cross(Vector3.up, new Vector3(ts.x, 0f, ts.z)).normalized;
            var cand = new List<Vector3>();
            for (float x = -box.x; x <= box.x; x += 0.75f) for (float z = -box.z; z <= box.z; z += 0.75f)
                {
                    var p = new Vector3(Mathf.Round((focus.x + x) / 0.75f) * 0.75f, 0.02f, Mathf.Round((focus.z + z) / 0.75f) * 0.75f);
                    if (!Lit(p + Vector3.up * 0.05f, ts)) continue;
                    if (Lit(p + perp * 0.9f + Vector3.up * 0.05f, ts) && Lit(p - perp * 0.9f + Vector3.up * 0.05f, ts)) continue;
                    cand.Add(p);
                }
            for (int i = cand.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (cand[i], cand[j]) = (cand[j], cand[i]); }
            foreach (var p in cand) { if (_shafts.Count >= 8) break; bool far = true; foreach (var s in _shafts) if ((s.p - p).sqrMagnitude < 1.6f * 1.6f) far = false; if (far) _shafts.Add((p, 0.35f + (float)rng.NextDouble() * 0.3f)); }
        }
    }
}
