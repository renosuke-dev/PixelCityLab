using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity.Air
{
    /// <summary>
    /// 2026-12-09 空気感 塊E：全部入りの「減らした版」（★）。足元の小物（塊C）を、俯瞰（L1。カメラから見ている地面の点まで 30マスより遠い）では描かない。
    /// 全部入りの L1 が、新しい標準から −3 fps を少し超えたため（小物の S1 を切ると −1.0 fps）。俯瞰では小物は数画素にしか映らない。
    /// - カメラごと（URP がカメラを1台描く直前）に、小物の Renderer の forceRenderingOff を切り替える。オブジェクトの有効・無効は変えない（シーンを書き換えない）。
    /// - 空中の粒（AirMotes）と同じ決まり（見ている地面の点までの距離）。enabled を切ると、いつも描く（全部入りのまま）。
    /// </summary>
    [ExecuteAlways]
    public class AirPropsOverviewCull : MonoBehaviour
    {
        public AirSwitcher switcher;
        [Tooltip("この距離（マス）より遠くの地面を見ているカメラでは、足元の小物を描かない")] public float overviewDistance = 30f;

        readonly List<Renderer> _rs = new List<Renderer>();
        int _cachedLevel = -1; bool _off;

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnCam; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnCam; Set(false); }

        void OnCam(ScriptableRenderContext ctx, Camera cam)
        {
            if (switcher == null || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (_cachedLevel != switcher.propLevel) { Set(false); _rs.Clear(); _cachedLevel = switcher.propLevel; if (_cachedLevel > 0 && _cachedLevel <= switcher.props.Length && switcher.props[_cachedLevel - 1] != null) switcher.props[_cachedLevel - 1].GetComponentsInChildren(true, _rs); }
            var t = cam.transform; var f = t.forward;
            float g = f.y > -0.05f ? 8f : Mathf.Clamp(t.position.y / -f.y, 2f, 500f);
            Set(g > overviewDistance);
        }

        void Set(bool off)
        {
            if (off == _off) return; _off = off;
            for (int i = 0; i < _rs.Count; i++) if (_rs[i] != null) _rs[i].forceRenderingOff = off;
        }
    }
}
