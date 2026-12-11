using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-09 車の窓とミラー 塊C：校舎の時計（School02_C3 の子「時計（針が動く）」）。長い針と短い針を、街の時刻に合わせて回す。
    /// 時刻は TownClock（上から順に）：
    ///  1. 撮影の光の時刻（TownClock.ShotHour。エディタの LightPresets が、朝・昼・夕方・夜の光を当てる間だけ入れる）
    ///  2. 街の暮らし（TownLifeDriver があれば、シミュレーションの時刻。時刻を速く進めると、針も速く回る）
    ///  3. 静止の街のシーンの光の時刻（TownSunLight.hour。夕方 16:30 など）
    /// 針は、色が一様な小さな板（形の縁で針の形が決まる）なので、回してもドットがにじまず、欠けない。
    /// 夜は、設備の光（PropGlows）と同じ明るさの決まりで、文字盤をうっすら明るくする（発光。MaterialPropertyBlock で、マテリアルは変えない）。
    /// カメラが描く前に毎回あてる（編集中の撮影でも、その時刻を指す）。
    /// </summary>
    [ExecuteAlways]
    public class SchoolClock : MonoBehaviour
    {
        public Transform hourHand, minuteHand;
        public Renderer face;
        [Tooltip("夜の文字盤の明るさ（発光の色。設備の光の強さ 1 のとき）")] public Color nightGlow = new Color(0.42f, 0.40f, 0.34f);

        public float CurrentHour { get; private set; }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb;

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCam; Apply(); }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; }
        void OnCam(ScriptableRenderContext ctx, Camera cam) => Apply();
        void LateUpdate() => Apply();

        /// <summary>時刻（時）から、短い針と長い針の角度（12時から右回り、度）。</summary>
        public static (float hour, float minute) Angles(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            float minutes = (hour - Mathf.Floor(hour)) * 60f;
            return (Mathf.Repeat(hour, 12f) / 12f * 360f, minutes / 60f * 360f);
        }

        public void Apply()
        {
            CurrentHour = TownClock.Hour();
            var (ah, am) = Angles(CurrentHour);
            // 文字盤は校舎の表（−z）を向く。見る人から右回り＝ z 軸まわりに負の角度
            if (hourHand != null) hourHand.localRotation = Quaternion.AngleAxis(-ah, Vector3.forward);
            if (minuteHand != null) minuteHand.localRotation = Quaternion.AngleAxis(-am, Vector3.forward);
            if (face != null)
            {
                var pg = SceneFind.First<LookTest.PropGlows>(); // 2026-12-11 軽くする：再生中は答えを覚える
                float lv = pg != null ? pg.Level : 0f;
                _mpb ??= new MaterialPropertyBlock();
                face.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, nightGlow * lv);
                face.SetPropertyBlock(_mpb);
            }
        }
    }
}
