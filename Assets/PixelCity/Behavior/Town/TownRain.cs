using UnityEngine;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 雨の粒（2026-12-08 重さの対策と作り込みの見本 塊E）。Unity 標準の Particle System。街の暮らし（TownLife）の中だけ。
    /// - 粒の絵：計算で作る 2×8 ドット（線は1ドット幅）の縦の線（明るい青灰色）。Point フィルター、ぼかしなし。マテリアルは Particles/Unlit の切り抜き（Alpha Clipping 0.5）。
    /// - 粒は、カメラの注視点のまわり（縦横 16 マス、高さ 9 マス）から下へ落とす。L1 では範囲を広げる（粒の数は同じ割合）。
    /// - 雨（TownSimulation.Weather が Rain）の間だけ出す。光の変化は TownTimeOfDay。
    /// 濡れた路面、水たまり、傘の絵は作らない（自作シェーダーや新しい絵が要るため）。
    /// </summary>
    [RequireComponent(typeof(TownLifeDriver))]
    public class TownRain : MonoBehaviour
    {
        public TownLifeDriver driver;
        [Tooltip("1秒あたりの粒の数（L2 の範囲）")] public float rate = 3500f;
        [Tooltip("落ちる速さ（マス／実時間の秒）")] public float speed = 9f;
        [Tooltip("横に流れる速さ（風下の向きに。マス／実時間の秒）")] public float windDrift = 0.65f;
        /// <summary>横の流れ（確認用）。</summary>
        public Vector3 Drift { get; private set; }

        ParticleSystem _ps;
        Material _mat;
        Texture2D _tex;
        CameraRig _rig;

        /// <summary>雨が降っているか（画面の表示と記録用）。</summary>
        public bool Raining { get; private set; }

        void Start()
        {
            if (driver == null) driver = GetComponent<TownLifeDriver>();
            _rig = FindFirstObjectByType<CameraRig>();
            // 粒の絵：2×8 ドット（左の1列だけ。下の2ドットは少し明るい）
            _tex = new Texture2D(2, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "雨の粒" };
            for (int y = 0; y < 8; y++) for (int x = 0; x < 2; x++)
                _tex.SetPixel(x, y, x == 0 ? (y < 2 ? new Color(0.92f, 0.95f, 1f, 1f) : new Color(0.8f, 0.85f, 0.92f, 1f)) : new Color(0, 0, 0, 0));
            _tex.Apply();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _mat = new Material(shader) { name = "雨の粒" };
            _mat.SetTexture("_BaseMap", _tex);
            _mat.SetFloat("_AlphaClip", 1f); _mat.SetFloat("_Cutoff", 0.5f); _mat.EnableKeyword("_ALPHATEST_ON");
            _mat.SetColor("_BaseColor", Color.white);

            var go = new GameObject("雨");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = 0.016f; main.startSizeY = 0.0625f; main.startSizeZ = 1f; // 2×8 ドット（絵は 2×6 を縦に引き伸ばさないよう、絵も 2×8 にする）
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var vel = _ps.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            // 2026-12-08 光の反映 塊A-2：横の流れを、風（PixelWind の風下の向き）× windDrift にする（前は (-0.6, -0.3) で、風と逆だった）
            Vector3 drift = (PixelWind.TryGet(out var wind) ? wind.Direction : new Vector3(Mathf.Cos(20f * Mathf.Deg2Rad), 0f, Mathf.Sin(20f * Mathf.Deg2Rad))) * windDrift;
            Drift = drift;
            vel.x = new ParticleSystem.MinMaxCurve(drift.x); vel.y = new ParticleSystem.MinMaxCurve(-speed); vel.z = new ParticleSystem.MinMaxCurve(drift.z);
            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 0.1f, 16f);
            var em = _ps.emission; em.rateOverTime = rate;
            var r = _ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (_ps == null || driver == null || driver.Town == null || driver.Town.Weather == null) return;
            bool rain = driver.Town.Weather.At(driver.Town.Time) == WeatherKind.Rain;
            Raining = rain;
            // 注視点のまわり。L1（遠い）では範囲を広げ、粒の数も同じ割合で増やす
            Vector3 focus = _rig != null && _rig.TargetCamera != null ? _rig.TargetCamera.transform.position + _rig.TargetCamera.transform.forward * 10f : Vector3.zero;
            float zoom = _rig != null ? _rig.zoom : 1f;
            float size = Mathf.Lerp(40f, 16f, zoom);
            focus.y = 9f;
            _ps.transform.position = focus;
            var shape = _ps.shape; shape.scale = new Vector3(size, 0.1f, size);
            var em = _ps.emission; em.rateOverTime = rate * (size * size) / (16f * 16f);
            var main = _ps.main; main.maxParticles = Mathf.CeilToInt(rate * (size * size) / 256f * 1.3f);
            if (rain && !_ps.isPlaying) _ps.Play();
            else if (!rain && _ps.isPlaying) _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }
    }
}
