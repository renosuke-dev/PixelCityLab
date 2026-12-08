using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>ボケの候補（塊B-5）。</summary>
    public enum DofCandidate { 今の標準 = 0, 距離に合わせる = 1, 見ている物に合わせる = 2, なし = 3 }

    /// <summary>
    /// 塊B（2026-12-08 Phase 2 光の反映と街角の作り込み）：街角1つ分の作り込みの試験用のシーン（Scenes/Candidates/CornerDetail_Town.unity）の切り替え。
    /// - X：今の街 ↔ 今回の街角（作り込んだ建物・設備と、地面の絵）を切り替える。
    /// - B：ボケの候補（今の標準 → 距離に合わせる → 見ている物に合わせる → なし）。
    /// - F1〜F6：カメラの位置 K1〜K6（見た目の上限テスト2で登録した位置）。R：基準の位置（CameraRig）。H：左上の表示を消す。
    /// ボケの候補（カメラから注視点までの距離 d、標準の L2 の距離 10、標準の絞り 5.6）：
    /// - 今の標準：焦点＝d、絞り 5.6（DepthOfFieldFocusFollow と同じ）。
    /// - 距離に合わせる：焦点＝d、絞り＝5.6×(10/d)²（d が 10 より近いときだけ。上限 32）。寄るほどボケが弱く、K5（d 3.5）でほぼなくなる。
    /// - 見ている物に合わせる：焦点＝画面の中心の物までの距離（中心の光線が当たる、いちばん近い物の外枠。外枠が大きすぎる地面などは、地面の高さの面で求める）。
    ///   絞りは「距離に合わせる」と同じ（街角より近い所では弱める）。
    /// - なし：ボケを使わない。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CornerDetailSwitcher : MonoBehaviour
    {
        public CameraRig rig;
        public Volume volume;
        [Tooltip("今の街の物（今回の街角のときは隠す）")] public GameObject[] originals = new GameObject[0];
        [Tooltip("今回の街角の物（今の街のときは隠す）")] public GameObject[] details = new GameObject[0];
        [Tooltip("地面（今回の街角のときだけ、絵を差し替える）")] public Renderer[] groundRenderers = new Renderer[0];
        public Material[] groundOriginal = new Material[0];
        public Material[] groundDetail = new Material[0];
        public LookView[] views = new LookView[0];
        public bool showDetail = true;
        public DofCandidate dof = DofCandidate.今の標準;
        [Tooltip("-1＝CameraRig のまま")] public int view = -1;
        public bool showLabel = true;

        public const float BaseDistance = 10f, BaseAperture = 5.6f, MaxAperture = 32f;

        DepthOfField _dof;
        CameraRig.ViewPreset _origStreet; Vector3 _origRigPos; float _origYaw; bool _saved;

        void Start()
        {
            if (!Application.isPlaying) return;
            if (volume != null && volume.profile != null) volume.profile.TryGet(out _dof);
            Apply();
        }

        public void Apply()
        {
            foreach (var o in originals) if (o != null) o.SetActive(!showDetail);
            foreach (var d in details) if (d != null) d.SetActive(showDetail);
            for (int i = 0; i < groundRenderers.Length; i++)
            {
                var r = groundRenderers[i]; if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length && k < groundOriginal.Length && k < groundDetail.Length; k++)
                    for (int m = 0; m < mats.Length; m++)
                        if (mats[m] == groundOriginal[k] || mats[m] == groundDetail[k]) mats[m] = showDetail ? groundDetail[k] : groundOriginal[k];
                r.sharedMaterials = mats;
            }
            ApplyView();
        }

        public void Set(bool detail, int v) { showDetail = detail; view = v; Apply(); }

        static CameraRig.ViewPreset Clone(CameraRig.ViewPreset p) => new CameraRig.ViewPreset { orthographic = p.orthographic, fieldOfView = p.fieldOfView, orthographicSize = p.orthographicSize, pitch = p.pitch, distance = p.distance };

        void ApplyView()
        {
            if (rig == null) return;
            if (!_saved) { _saved = true; _origStreet = Clone(rig.street); _origRigPos = rig.transform.position; _origYaw = rig.yaw; }
            rig.street = Clone(_origStreet); rig.transform.position = _origRigPos; rig.yaw = _origYaw;
            if (view < 0 || view >= views.Length) { rig.Apply(); return; }
            var v = views[view];
            float z = 1f;
            if (v.rigOverview) { rig.ResetToHome(); z = 0f; }
            else if (v.rigStreet) rig.ResetToHome();
            else { rig.transform.position = v.focus; rig.yaw = v.yaw; rig.street = new CameraRig.ViewPreset { fieldOfView = v.fov, pitch = v.pitch, distance = v.distance, orthographicSize = 3f }; }
            rig.zoom = z; rig.ZoomTarget = z;
            rig.Apply();
        }

        /// <summary>候補の焦点と絞り（active＝false ならボケなし）。cam＝描くカメラ、rigDistance＝カメラから注視点までの距離。</summary>
        public static (bool active, float focus, float aperture) Settings(DofCandidate c, Camera cam, float rigDistance)
        {
            float weak = BaseAperture * Mathf.Max(1f, (BaseDistance / Mathf.Max(0.1f, rigDistance)) * (BaseDistance / Mathf.Max(0.1f, rigDistance)));
            switch (c)
            {
                case DofCandidate.なし: return (false, rigDistance, BaseAperture);
                case DofCandidate.距離に合わせる: return (true, rigDistance, Mathf.Min(MaxAperture, weak));
                case DofCandidate.見ている物に合わせる: return (true, CenterDistance(cam, rigDistance), Mathf.Min(MaxAperture, weak));
                default: return (true, rigDistance, BaseAperture);
            }
        }

        /// <summary>画面の中心の光線が当たる、いちばん近い物までの距離（物の外枠で。大きすぎる外枠は地面の面で）。</summary>
        public static float CenterDistance(Camera cam, float fallback)
        {
            if (cam == null) return fallback;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            float best = float.MaxValue;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                if (b.size.x > 8f || b.size.z > 8f) continue; // 地面など
                if (b.IntersectRay(ray, out float d) && d > 0.3f && d < best) best = d;
            }
            if (ray.direction.y < -1e-3f)
            {
                float g = (0.03f - ray.origin.y) / ray.direction.y;
                if (g > 0f && g < best) best = g;
            }
            return best < float.MaxValue ? best : fallback;
        }

        public float RigDistance => rig != null && rig.TargetCamera != null ? Vector3.Distance(rig.TargetCamera.transform.position, rig.transform.position) : BaseDistance;

        void LateUpdate()
        {
            if (!Application.isPlaying || _dof == null || rig == null) return;
            var s = Settings(dof, rig.TargetCamera, RigDistance);
            _dof.active = s.active; _dof.focusDistance.value = s.focus; _dof.aperture.overrideState = true; _dof.aperture.value = s.aperture;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.xKey.wasPressedThisFrame) { showDetail = !showDetail; Apply(); }
            if (kb.bKey.wasPressedThisFrame) dof = (DofCandidate)(((int)dof + 1) % 4);
            Key[] fk = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };
            for (int i = 0; i < fk.Length && i < views.Length; i++) if (kb[fk[i]].wasPressedThisFrame) { view = i; ApplyView(); }
            if (kb.rKey.wasPressedThisFrame) { view = -1; ApplyView(); }
            if (kb.hKey.wasPressedThisFrame) showLabel = !showLabel;
        }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            string v = view >= 0 && view < views.Length ? views[view].name : "CameraRig";
            GUI.Label(new Rect(10, 10, 900, 24), $"{(showDetail ? "今回の街角" : "今の街")}（X）／ボケ：{dof}（B）／位置：{v}（F1〜F6、R）");
        }
    }
}
