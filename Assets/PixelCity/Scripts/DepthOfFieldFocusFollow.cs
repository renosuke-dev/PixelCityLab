using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity
{
    /// <summary>
    /// 鑑賞用のボケ（Depth of Field）の扱い。同じ GameObject の Volume の Depth of Field を、再生中だけ次のように動かす。
    /// 1. 焦点距離を、カメラから CameraRig の注視点（リグの位置）までの距離に合わせる。ズームしても注視点（住宅）にピントが合ったままにするため。
    ///    URP の Depth of Field（Bokeh）は焦点距離が Volume の固定値で、カメラの距離に追従しない（L1 では画面全体がぼける）。
    /// 2. キー（標準は V）で、ボケのあり・なしを切り替える（2026-12-07 Phase 1の締め）。始めは dofOnAtStart（標準はあり）。
    ///    Bloom・Vignette・色調整・SSAO は切り替えない。
    /// 再生中は Volume.profile の複製を書き換えるので、プロファイルのアセット（編集中の値＝L2の距離、ボケあり）は変わらない。
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class DepthOfFieldFocusFollow : MonoBehaviour
    {
        [SerializeField] CameraRig rig;

        [Tooltip("ボケのあり・なしを切り替えるキー（CameraRig の操作キー Q・E・W・A・S・D・R・1・2 とは別のキーにする）")]
        [SerializeField] Key toggleKey = Key.V;

        [Tooltip("再生を始めたときにボケをありにする")]
        [SerializeField] bool dofOnAtStart = true;

        DepthOfField _dof;

        /// <summary>今ボケがありか（再生中の値）。</summary>
        public bool DofOn => _dof != null && _dof.active;

        void Start()
        {
            if (rig == null) rig = FindFirstObjectByType<CameraRig>();
            var volume = GetComponent<Volume>();
            if (volume.profile != null) volume.profile.TryGet(out _dof); // 再生中の profile は sharedProfile の複製
            if (_dof != null) _dof.active = dofOnAtStart;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (_dof != null && keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
                _dof.active = !_dof.active;
        }

        void LateUpdate()
        {
            if (_dof == null || rig == null || rig.TargetCamera == null) return;
            _dof.focusDistance.value = Vector3.Distance(rig.TargetCamera.transform.position, rig.transform.position);
        }
    }
}
