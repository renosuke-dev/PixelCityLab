using UnityEngine;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 信号機1基の灯り（2026-12-08 まとめ作業 塊F）。TownLifeDriver の時刻から、交差点の東西か南北の灯り（Signals）を読み、
    /// MeshRenderer のマテリアルを、青・黄・赤の点いた組に差し替える（どれも Prefab と同じマテリアルのアセットで、アセットは変えない）。
    /// </summary>
    public class TownSignalHead : MonoBehaviour
    {
        public TownLifeDriver driver;
        [Tooltip("交差点の中心（道路の中心の交点）")] public Vector2 crossing;
        [Tooltip("東西へ走る車のための灯りか（false は南北）")] public bool eastWest;
        public Material[] green, yellow, red;
        int _index = -2; SignalLight _shown = (SignalLight)(-1);
        MeshRenderer _renderer;

        void LateUpdate() => Refresh();

        /// <summary>今の時刻の灯りにする（撮影のときに、フレームを待たずに呼ぶ）。</summary>
        public void Refresh()
        {
            if (driver == null || driver.Town == null) return;
            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>();
            var sig = driver.Town.Traffic.Signals;
            if (_index == -2) _index = sig.IndexOf(crossing.x, crossing.y);
            if (_index < 0) return;
            var light = sig.Light(_index, eastWest, driver.Town.Time);
            if (light == _shown) return;
            _shown = light;
            _renderer.sharedMaterials = light == SignalLight.Green ? green : light == SignalLight.Yellow ? yellow : red;
        }
    }
}
