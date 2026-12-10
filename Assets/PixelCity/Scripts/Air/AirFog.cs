using UnityEngine;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-09 空気感 塊A-1：遠くのかすみ（Unity 標準の霧。距離による直線の霧）。候補 F0（なし）・F1（弱い）・F2（中くらい）。
    /// - 霧の色：その時刻の地平の空の色（空だけを画面効果なしで描いて測った色。AirGroundBuilder が、朝・昼・夕方・夜の4つを測って入れる）。
    ///   時刻のつなぎ方は、太陽の色のキー（TownSun.Keys）と同じ時刻（0・5・7.5・12・16.5・17.6・18.75・24 時）。時刻は TownClock。
    /// - 霧の始まりと終わり：カメラが見ている地面の点（画面の中央の線が地面 y=0 と交わる所）までの距離に、start・end を足す。
    ///   注視点のまわり（街角の手前の建物）は変わらず、その向こうだけが空の色へ寄る。俯瞰（L1）でも、注視点のまわりはそのまま、外周がかすむ。
    /// - 霧の値は、描き始める前にエンジンが読むので（カメラごとに描く直前に変えても、その描画には間に合わなかった）、
    ///   再生中は毎コマ LateUpdate でメインのカメラから入れる。撮影の一時カメラは、撮る前に Prepare(カメラの位置と向き) を呼ぶ。
    /// </summary>
    [ExecuteAlways]
    public class AirFog : MonoBehaviour
    {
        public enum Level { F0 = 0, F1 = 1, F2 = 2 }
        public Level level = Level.F1;
        [Tooltip("F1：見ている地面の点から先の、霧の始まりと終わり（マス）")] public Vector2 f1 = new Vector2(10f, 160f);
        [Tooltip("F2：同上")] public Vector2 f2 = new Vector2(4f, 80f);
        [Tooltip("地平の空の色（画面効果の前の色）：朝 7:30、昼 12:00、夕方 16:30、夜 21:00")] public Color morning = new Color(0.6f, 0.7f, 0.8f), day = new Color(0.6f, 0.7f, 0.85f), evening = new Color(0.8f, 0.7f, 0.6f), night = new Color(0.05f, 0.06f, 0.1f);

        [Tooltip("俯瞰のときだけ、かすみを遠くする（2026-12-11 海辺の町 段1b）：見ている地面の点がこの距離（マス）より遠いとき、超えた分に overviewPerUnit を掛けて、始まりと終わりに足す。0 なら使わない（街角の距離の見え方は変わらない）")] public float overviewFrom = 0f;
        [Tooltip("上の、始まり（x）と終わり（y）に足す割合")] public Vector2 overviewPerUnit = Vector2.zero;
        public static float GroundDistance(Vector3 pos, Vector3 fwd) => fwd.y > -0.05f ? 8f : Mathf.Clamp(pos.y / -fwd.y, 2f, 500f);

        public Color HorizonColor(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            (float h, Color c)[] k = { (0f, night), (5f, night), (TownSun.MorningHour, morning), (TownSun.DayHour, day), (TownSun.EveningHour, evening), (17.6f, evening), (18.75f, night), (24f, night) };
            for (int i = 0; i + 1 < k.Length; i++) if (hour >= k[i].h && hour <= k[i + 1].h) return Color.Lerp(k[i].c, k[i + 1].c, Mathf.InverseLerp(k[i].h, k[i + 1].h, hour));
            return night;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null) return;
            Apply(cam.transform.position, cam.transform.forward);
        }

        void OnDisable() { if (RenderSettings.fog) RenderSettings.fog = false; }

        /// <summary>このカメラの位置と向きで、霧の値を入れる（値が変わるときだけ書く）。</summary>
        public void Apply(Vector3 pos, Vector3 fwd)
        {
            if (!isActiveAndEnabled || level == Level.F0) { if (RenderSettings.fog) RenderSettings.fog = false; return; }
            var d = level == Level.F1 ? f1 : f2; float g = GroundDistance(pos, fwd);
            if (!RenderSettings.fog) RenderSettings.fog = true;
            if (RenderSettings.fogMode != FogMode.Linear) RenderSettings.fogMode = FogMode.Linear;
            float extra = overviewFrom > 0f && g > overviewFrom ? g - overviewFrom : 0f; // 俯瞰のときだけ（overviewFrom が 0 のシーンは、前と同じ）
            float st = g + d.x + extra * overviewPerUnit.x, en = g + d.y + extra * overviewPerUnit.y;
            if (Mathf.Abs(RenderSettings.fogStartDistance - st) > 1e-3f) RenderSettings.fogStartDistance = st;
            if (Mathf.Abs(RenderSettings.fogEndDistance - en) > 1e-3f) RenderSettings.fogEndDistance = en;
            var c = HorizonColor(TownClock.Hour());
            if (((Vector4)(RenderSettings.fogColor - c)).sqrMagnitude > 1e-8f) RenderSettings.fogColor = c;
        }

        /// <summary>撮影の前に、シーンの霧（あれば）に、このカメラの位置と向きを入れる。</summary>
        public static void Prepare(Vector3 pos, Vector3 fwd)
        {
            var f = FindFirstObjectByType<AirFog>(); if (f != null) f.Apply(pos, fwd);
        }
        public static void Prepare(Camera cam) => Prepare(cam.transform.position, cam.transform.forward);
    }
}
