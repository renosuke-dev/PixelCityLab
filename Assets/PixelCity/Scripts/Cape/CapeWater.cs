using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3c 動く水。案24）：岬の海の水を、そのものとして動かす。シーンに1つ、「海の水面」に付ける。
    /// - 計算は Shaders/CapeWater.compute（GPU）。ここでは、いつも同じ刻み（1/60秒）で進めること、沖から来るうねりを決めること、答えの絵を海のシェーダー（CapeSea）へ渡すことをする。
    /// - 時刻は CapeSeaClock（海の時計）に合わせる。時刻 0 で、水は止まっていて平ら。ある時刻の水の形は、「0 から何刻み進めたか」だけで決まる（同じ時刻なら、いつも同じ）。時計が前へもどったら、0 からやり直す。
    /// - 再生中だけ動く。moving を切るか、再生を止めると、前の面（式で動く海）にもどす。
    /// - 水が注ぐ所（pours）：滝などを足すための所。注いだ分は、沖の縁が吸いとるので、海の水は増えつづけない。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(50)]
    public sealed class CapeWater : MonoBehaviour
    {
        /// <summary>1刻み（秒）。</summary>
        public const float Dt = 1f / 60f;
        [System.Serializable] public struct Pour { [Tooltip("場所（割り付けの横・奥。P）")] public Vector2 at; [Tooltip("水が入る広さ（P）")] public float radius; [Tooltip("まん中で、1秒に増える水の厚み（ドット）")] public float rate; [Tooltip("強くなる・弱くなるの周期（秒）と、振れ幅（0〜1）")] public float period, swing; [Tooltip("泡が生まれる広さ（P）と、強さ")] public float foamRadius, foam; }

        [Tooltip("水を動かす（海 B＋動く水）")] public bool moving;
        public ComputeShader compute; [Tooltip("底の高さの絵（R 底の高さ〔ドット〕、G 沖の縁の強さ〔−1＝岩〕、BA いちばん近い水のます）")] public Texture2D bed; [Tooltip("岸からの距離の絵（CapeSea と同じ物）")] public Texture2D coast;
        [Tooltip("動かないときの海の面")] public Renderer still; [Tooltip("動く水のときだけ描く物（海の面、岸壁の水に当たる所）")] public Renderer[] moved;
        [Header("割り付け（ます目の左手前の角、1ますのドット、画面の右と奥の向き、1P のドットとマス）")]
        public Vector2 origin; public float cell = 4f; public Vector3 right, forward; public float dotsPerP = 54f, unitsPerP = 0.421875f;
        [Header("水")] public float gravity = 330f; public float drag = 0.015f; [Tooltip("ゆっくりした潮の流れ（ドット/秒。右、奥）")] public Vector2 drift = new Vector2(8f, 2f);
        [Header("うねり")] public float period = 6f; [Tooltip("周期の、早い・遅い（秒）")] public float jitter = 0.5f; [Tooltip("高さ（沖。ドット）：小さい波、大きい波")] public Vector2 height = new Vector2(2.8f, 6.8f); [Tooltip("向きの、ゆらぎ（度）")] public float sway = 9f; [Tooltip("うねりの時刻の、基準の所（ます目の左手前の角から。ドット）。0 なら、手前の縁のまん中")] public Vector2 swellMid;
        [Header("泡")] [Tooltip("生まれる目安：前の面の傾き、岩ぎわの上がる速さ（ドット/秒）、浅い所の速さ")] public Vector3 foamFrom = new Vector3(0.09f, 1.2f, 20f); [Tooltip("消える時間（秒）、生まれる強さ、集まってこくなる強さ、砂が乾く時間")] public Vector4 foamLife = new Vector4(4.2f, 6f, 1.4f, 9f);
        [Tooltip("泡の模様が水と一緒に動く、1回の長さ（秒）。2枚が半分ずつ遅れて交代する")] public float carry = 5f;
        public Pour[] pours = new Pour[0];

        /// <summary>時刻 0 から進めた刻みの数。</summary>
        public int Steps { get; private set; }
        /// <summary>今の水の時刻（秒）。</summary>
        public float Seconds => Steps * Dt;
        /// <summary>時計に追いついているか（長く進めるときは、数コマに分ける）。</summary>
        public bool Ready { get; private set; }
        public RenderTexture State => _w[_a]; public RenderTexture FoamMap => _f[_fa]; public RenderTexture Shown => _show; public bool Running => _w != null;
        /// <summary>1コマで進める、いちばん多い刻みの数（時刻をとばすとき）。</summary>
        public const int Burst = 480; /// <summary>途中で切り替えたときに、先に進めておく長さ（秒）。</summary>
        public const float Warm = 14f;

        [System.NonSerialized] RenderTexture[] _w, _f, _d; [System.NonSerialized] RenderTexture _show; int _a, _fa, _nx, _ny, _late; readonly Vector4[] _swell = new Vector4[8], _pour = new Vector4[4], _pourB = new Vector4[4]; CapeSeaClock _clock; int _kFlow, _kLevel, _kFoam, _kShow;
        static readonly int MoveId = Shader.PropertyToID("_CapeSeaMove"), NowId = Shader.PropertyToID("_SeaNow"), FoamId = Shader.PropertyToID("_SeaFoam"), UvId = Shader.PropertyToID("_SeaUv"), WId = Shader.PropertyToID("_W"), WOutId = Shader.PropertyToID("_WOut"), FId = Shader.PropertyToID("_F"), FOutId = Shader.PropertyToID("_FOut"), DId = Shader.PropertyToID("_D"), DOutId = Shader.PropertyToID("_DOut"), FreshId = Shader.PropertyToID("_Fresh"), CarryId = Shader.PropertyToID("_SeaCarry"), WeightId = Shader.PropertyToID("_SeaCarryW");

        static RenderTexture Make(int w, int h, RenderTextureFormat f, string n) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false, name = n, hideFlags = HideFlags.DontSave }; t.Create(); return t; }
        void OnEnable() { _clock = GetComponent<CapeSeaClock>(); if (moving) Begin(); else Shader.SetGlobalFloat(MoveId, 0f); }
        void OnDisable() => End();
        /// <summary>水を動かす・止める。</summary>
        public void Set(bool on) { moving = on; if (!Application.isPlaying) return; if (on && isActiveAndEnabled) Begin(); else End(); }

        void Begin()
        {
            if (_w != null || compute == null || bed == null || !SystemInfo.supportsComputeShaders) return; _nx = bed.width; _ny = bed.height; _w = new[] { Make(_nx, _ny, RenderTextureFormat.ARGBFloat, "水 1"), Make(_nx, _ny, RenderTextureFormat.ARGBFloat, "水 2") }; _f = new[] { Make(_nx * 2, _ny * 2, RenderTextureFormat.RGHalf, "泡 1"), Make(_nx * 2, _ny * 2, RenderTextureFormat.RGHalf, "泡 2") }; _d = new[] { Make(_nx * 2, _ny * 2, RenderTextureFormat.ARGBHalf, "模様のずれ 1"), Make(_nx * 2, _ny * 2, RenderTextureFormat.ARGBHalf, "模様のずれ 2") }; _show = Make(_nx, _ny, RenderTextureFormat.ARGBHalf, "見せる水");
            _kFlow = compute.FindKernel("Flow"); _kLevel = compute.FindKernel("Level"); _kFoam = compute.FindKernel("Foam"); _kShow = compute.FindKernel("Show"); Restart(); /* 途中で切り替えたとき：時刻 0 からではなく、直前の Warm 秒ぶんだけ進めて始める（撮るとき〔Hold〕は、いつも時刻 0 から） */ _late = _clock != null && _clock.Hold < 0f ? Mathf.Max(0, Mathf.FloorToInt((_clock.Now - Warm) / Dt)) : 0; Faces(true); Tick();
        }
        void End()
        {
            Shader.SetGlobalFloat(MoveId, 0f); if (_w == null) return; Faces(false); foreach (var t in new[] { _w[0], _w[1], _f[0], _f[1], _d[0], _d[1], _show }) if (t != null) { t.Release(); Destroy(t); } _w = _f = _d = null; _show = null;
        }
        void Faces(bool on) { if (still != null) still.enabled = !on; if (moved != null) foreach (var r in moved) if (r != null) { r.enabled = on; if (on) { var b = r.GetComponent<MeshFilter>().sharedMesh.bounds; b.Expand(new Vector3(0f, 0.6f, 0f)); r.localBounds = b; } else r.ResetLocalBounds(); } }

        /// <summary>時刻 0（平らな水）にもどす。</summary>
        public void Restart()
        {
            Steps = 0; _shift = 0f; _a = _fa = 0; var keep = RenderTexture.active; foreach (var t in new[] { _f[0], _f[1], _d[0], _d[1] }) { RenderTexture.active = t; GL.Clear(false, true, Color.clear); } var px = bed.GetPixels(); var flat = new Texture2D(_nx, _ny, TextureFormat.RGBAFloat, false, true); for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].g < 0f ? 0f : Mathf.Max(0f, -px[i].r), 0, 0, 0); flat.SetPixels(px); flat.Apply(); foreach (var t in _w) Graphics.Blit(flat, t); Destroy(flat); RenderTexture.active = keep;
        }

        /// <summary>うねりの周期を変える。動いている途中なら、今の波の続きから、新しい周期になる（_shift。時刻 0 からやり直すと、0 にもどる）。</summary>
        public void SetPeriod(float p) { float t = Steps * Dt; if (_w != null && Steps > 0) _shift = t - (t - _shift) * p / Mathf.Max(0.1f, period); period = p; }
        float _shift;

        static float Hash(int k) { float s = Mathf.Sin(k * 12.9898f + 4.137f) * 43758.5453f; return s - Mathf.Floor(s); }
        /// <summary>n 番目のうねり：基準の所（手前の縁のまん中）を通る時刻、高さ、向きのずれ（度）。</summary>
        public (float at, float high, float turn) Swell(int n) { float a = Hash(n * 3 + 1), b = Hash(n * 7 + 5); /* 大きい波のあとは、小さい波 */ float big = Mathf.Clamp01(0.7f * a + 0.3f * ((n & 1) == 0 ? 1f : 0f)); return (n * period + _shift + (Hash(n * 5 + 2) * 2f - 1f) * jitter, Mathf.Lerp(height.x, height.y, big), (b * 2f - 1f) * sway); }

        void Constants()
        {
            compute.SetInts("_N", _nx, _ny); compute.SetInts("_FN", _nx * 2, _ny * 2); compute.SetFloat("_Dt", Dt); compute.SetFloat("_Dx", cell); compute.SetFloat("_G", gravity); compute.SetFloat("_Drag", drag); compute.SetVector("_Drift", new Vector4(drift.x, drift.y, drift.x * 0.8f, drift.y * 0.8f)); compute.SetFloat("_FoamDt", Dt * 2f); compute.SetVector("_FoamK", foamFrom); compute.SetVector("_FoamS", foamLife);
            foreach (int k in new[] { _kFlow, _kLevel, _kFoam, _kShow }) compute.SetTexture(k, "_Bed", bed); compute.SetTexture(_kFoam, "_Coast", coast); compute.SetVector("_CoastK", new Vector4(_nx * cell / (coast.width * 2f), _ny * cell / (coast.height * 2f), 0, 0));
        }
        Vector2 Wind() { var d = PixelWind.TryGet(out var w) ? w.Direction : new Vector3(0.94f, 0f, 0.342f); return new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, forward)).normalized; }

        /// <summary>1刻み進める。</summary>
        void Step(Vector2 wind)
        {
            float t = Steps * Dt, c = Mathf.Sqrt(gravity * 26f); int n0 = Mathf.FloorToInt((t - _shift - 6f) / period), used = 0; var mid = swellMid != Vector2.zero ? swellMid : new Vector2(_nx * 0.5f, 40f) * cell; float a0 = Mathf.Atan2(wind.y, wind.x);
            for (int n = n0; n <= n0 + 4 && used < 8; n++) { if (n < 0) continue; var (at, high, turn) = Swell(n); float a = a0 + turn * Mathf.Deg2Rad; var s = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) / c; _swell[used++] = new Vector4(s.x, s.y, t - at + Vector2.Dot(s, mid) - 1.5f, high * Mathf.Clamp01(t)); }
            compute.SetVectorArray("_Swell", _swell); compute.SetInt("_Swells", used); int np = Mathf.Min(pours != null ? pours.Length : 0, 4); for (int i = 0; i < np; i++) { var p = pours[i]; var q = (p.at - origin) * dotsPerP; float k = 1f; if (p.period > 0f) { /* 短く、強く注ぐ：0.16秒ほどの山を、周期ごとに。平均は 1 のまま */ float x = (Mathf.Repeat(t / p.period, 1f) - 0.5f) * p.period / 0.16f; k = 1f + p.swing * (Mathf.Exp(-x * x) * p.period / (0.16f * 1.7725f) - 1f); } _pour[i] = new Vector4(q.x, q.y, p.radius * dotsPerP, p.rate * k); _pourB[i] = new Vector4(p.foamRadius * dotsPerP, p.foam, 0, 0); }
            compute.SetVectorArray("_Pour", _pour); compute.SetVectorArray("_PourB", _pourB); compute.SetInt("_Pours", np);
            Run(_kFlow); Run(_kLevel); Steps++; if ((Steps & 1) == 0) { compute.SetTexture(_kFoam, WId, _w[_a]); compute.SetTexture(_kFoam, FId, _f[_fa]); compute.SetTexture(_kFoam, FOutId, _f[1 - _fa]); compute.SetTexture(_kFoam, DId, _d[_fa]); compute.SetTexture(_kFoam, DOutId, _d[1 - _fa]); /* 交代の時：0 にもどす */ int turn = Mathf.Max(4, Mathf.RoundToInt(carry / Dt / 2f)), at2 = Steps / 2; compute.SetVector(FreshId, new Vector4(at2 % turn == 0 ? 0 : 1, at2 % turn == 0 ? 0 : 1, (at2 + turn / 2) % turn == 0 ? 0 : 1, (at2 + turn / 2) % turn == 0 ? 0 : 1)); compute.Dispatch(_kFoam, (_nx * 2 + 7) / 8, (_ny * 2 + 7) / 8, 1); _fa = 1 - _fa; }
            void Run(int k) { compute.SetTexture(k, WId, _w[_a]); compute.SetTexture(k, WOutId, _w[1 - _a]); compute.Dispatch(k, (_nx + 7) / 8, (_ny + 7) / 8, 1); _a = 1 - _a; }
        }
        /// <summary>決まった刻みの数だけ進める（計るとき用にも使う）。</summary>
        public void Advance(int steps) { Constants(); var w = Wind(); for (int i = 0; i < steps; i++) Step(w); Present(); }
        void Present()
        {
            compute.SetInts("_N", _nx, _ny); compute.SetTexture(_kShow, "_Bed", bed); compute.SetTexture(_kShow, WId, _w[_a]); compute.SetTexture(_kShow, "_Out", _show); compute.Dispatch(_kShow, (_nx + 7) / 8, (_ny + 7) / 8, 1);
            // 世界の場所（x・z）→ 絵の場所
            Vector4 Row(Vector3 axis, float o, int n) => new Vector4(axis.x / unitsPerP * dotsPerP / (cell * n), axis.z / unitsPerP * dotsPerP / (cell * n), -o * dotsPerP / (cell * n), 0); var u = Row(right, origin.x, _nx); var v = Row(forward, origin.y, _ny); Shader.SetGlobalMatrix(UvId, new Matrix4x4(u, v, new Vector4(1f / _nx, 1f / _ny, cell, 0), new Vector4(right.x, right.z, forward.x, forward.z)).transpose); Shader.SetGlobalTexture(NowId, _show); Shader.SetGlobalTexture(FoamId, _f[_fa]); Shader.SetGlobalTexture(CarryId, _d[_fa]); { int turn = Mathf.Max(4, Mathf.RoundToInt(carry / Dt / 2f)), at2 = Steps / 2; float Up(int k) { float x = k % turn / (float)turn; return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - Mathf.Abs(2f * x - 1f)) * 1.6f)); } Shader.SetGlobalVector(WeightId, new Vector4(Up(at2), Up(at2 + turn / 2), 0, 0)); } Shader.SetGlobalFloat(MoveId, 1f);
        }
        void Tick()
        {
            float now = _clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : Time.time; if (_late != 0 && _clock != null && _clock.Hold >= 0f) { _late = 0; Restart(); } int want = Mathf.FloorToInt(now / Dt + 0.01f) - _late; if (want < Steps) { if (want < 0) { _late = 0; want = Mathf.FloorToInt(now / Dt + 0.01f); } Restart(); } int n = Mathf.Min(want - Steps, Burst); if (n > 0 || !Ready) Advance(Mathf.Max(n, 0)); Ready = Steps >= want;
        }
        void LateUpdate() { if (_w != null) Tick(); }
    }
}
