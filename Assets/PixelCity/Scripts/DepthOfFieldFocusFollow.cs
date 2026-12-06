using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity
{
    /// <summary>
    /// 見た目の上限テスト（GraphicsLab_LookTest）用。再生中だけ、同じ GameObject の Volume の Depth of Field の焦点距離を、
    /// カメラから CameraRig の注視点（リグの位置）までの距離に合わせる。ズームしても注視点（住宅）にピントが合ったままにするため。
    /// URP の Depth of Field（Bokeh）は焦点距離が Volume の固定値で、カメラの距離に追従しない（L1 では画面全体がぼける）。
    /// 再生中は Volume.profile の複製を書き換えるので、プロファイルのアセット（編集中の値＝L2の距離）は変わらない。
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class DepthOfFieldFocusFollow : MonoBehaviour
    {
        [SerializeField] CameraRig rig;

        DepthOfField _dof;

        void Start()
        {
            if (rig == null) rig = FindFirstObjectByType<CameraRig>();
            var volume = GetComponent<Volume>();
            if (volume.profile != null) volume.profile.TryGet(out _dof); // 再生中の profile は sharedProfile の複製
        }

        void LateUpdate()
        {
            if (_dof == null || rig == null || rig.TargetCamera == null) return;
            _dof.focusDistance.value = Vector3.Distance(rig.TargetCamera.transform.position, rig.transform.position);
        }
    }
}
