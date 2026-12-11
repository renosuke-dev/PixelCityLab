using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 街のシーン（StandardTown、TownLife）の太陽に付ける印（2026-12-08 Phase 2 光の反映 塊A）。
    /// - シーンに保存してある太陽と環境光は、TownSun の hour（夕方 16:30）の値。撮影の光（エディタの LightPresets）は、この印があれば TownSun の時刻の光を使う。
    /// - 街灯の灯具のマテリアルは共通のアセット（発光あり）なので、シーンを開いただけでは光って見える。hour の時刻に街灯が消えているとき（16:30 は日の入りの前）は、
    ///   編集中だけ、灯具の描画に発光 0 の上書き（MaterialPropertyBlock。シーンにもアセットにも保存されない）を掛ける。
    ///   撮影の光を当てる間（LightPresets）と、再生中（TownTimeOfDay が時刻で点ける）は、上書きを外す。
    /// </summary>
    [ExecuteAlways]
    public class TownSunLight : MonoBehaviour
    {
        [Tooltip("シーンに保存してある光の時刻（時）")] public float hour = TownSun.EveningHour;
        [Tooltip("街灯の灯具のマテリアル（発光の上書きを掛ける相手）")] public Material lampMaterial;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static MaterialPropertyBlock _off;
        bool _applied;

        /// <summary>撮影の光を当てる間は false にする（LightPresets が使う）。</summary>
        public static bool AllowEditOverride = true;

        void OnEnable() => Refresh();
        void OnDisable() => SetOverride(false);

        void Update()
        {
            bool want = WantOverride();
            if (want != _applied) SetOverride(want);
        }

        bool WantOverride() => !Application.isPlaying && AllowEditOverride && lampMaterial != null && TownSun.At(hour).lamps < 0.01f;

        public void Refresh() => SetOverride(WantOverride());

        void SetOverride(bool on)
        {
            if (lampMaterial == null) { _applied = false; return; }
            if (_off == null) { _off = new MaterialPropertyBlock(); _off.SetColor(EmissionId, Color.black); }
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == lampMaterial) { if (on) r.SetPropertyBlock(_off, i); else r.SetPropertyBlock(null, i); }
            }
            _applied = on;
        }

        /// <summary>開いているシーンの印（無ければ null）。</summary>
        public static TownSunLight Find() => SceneFind.First<TownSunLight>(); // 2026-12-11 軽くする：再生中は答えを覚える（編集中は前と同じ）
    }
}
