using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>
    /// 2026-12-11（指示：海辺の町 段1b 塊D-5）：人物の目線のカメラ。カメラの寄せ（俯瞰 → 街角 → 近景）の先の、人が立って見る高さ（地面から約 1.5m）の位置。
    /// - I：次の位置へ（はじめは 1番目）、Shift+I：前の位置、Esc：もとのカメラ（CameraRig）に戻す。F1〜F9・N・R（NewTownViews）を押したときも戻す。
    /// - 右ドラッグ：その位置で見回す（左右は自由、上下は ±pitchRange 度まで）。前へ歩く操作はない。
    /// - この間は CameraRig を止めて、カメラの位置と向きをここで決める。ボケは切る（人物を写す画面の決まりと同じ「なし」）。
    /// - 位置は、エディタの作り方（海辺の町の SeasidePersonEye）が入れる。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class PersonEyeViews : MonoBehaviour
    {
        [System.Serializable]
        public struct Point
        {
            public string name;
            [Tooltip("目の位置（地面から約 0.375 マス＝1.5m）")] public Vector3 eye;
            [Tooltip("はじめの向き（度）")] public float yaw;
            [Tooltip("はじめの俯角（度。下向きが正）")] public float pitch;
        }

        public CameraRig rig;
        public Volume volume;
        public Point[] points = new Point[0];
        [Tooltip("縦の画角（度）")] public float fieldOfView = 45f;
        [Tooltip("上下に見回せる幅（度）")] public float pitchRange = 8f;
        [Tooltip("右ドラッグの回転（度/画素）")] public float mouseRotateSpeed = 0.2f;
        public int current = -1;
        public bool showLabel = true;

        float _yaw, _pitch, _savedFov; bool _savedDof, _hadDof; DepthOfField _dof;

        public bool Active => current >= 0 && current < points.Length;

        void Start()
        {
            if (!Application.isPlaying) return;
            if (volume != null && volume.profile != null) volume.profile.TryGet(out _dof);
        }

        public void Enter(int i)
        {
            if (points.Length == 0 || rig == null || rig.TargetCamera == null) return;
            if (!Active) { _savedFov = rig.TargetCamera.fieldOfView; _hadDof = _dof != null; if (_hadDof) _savedDof = _dof.active; }
            current = ((i % points.Length) + points.Length) % points.Length;
            _yaw = points[current].yaw; _pitch = points[current].pitch;
            rig.enabled = false; Place();
        }

        public void Exit()
        {
            if (!Active) return;
            current = -1;
            if (rig != null) { if (rig.TargetCamera != null) rig.TargetCamera.fieldOfView = _savedFov; rig.enabled = true; rig.Apply(); }
            if (_hadDof && _dof != null) _dof.active = _savedDof;
        }

        void Place()
        {
            var cam = rig.TargetCamera; var p = points[current];
            cam.transform.SetPositionAndRotation(p.eye, Quaternion.Euler(_pitch, _yaw, 0f));
            cam.fieldOfView = fieldOfView;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; var mouse = Mouse.current; if (kb == null) return;
            if (kb.iKey.wasPressedThisFrame)
            {
                bool back = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                Enter(Active ? current + (back ? -1 : 1) : (back ? points.Length - 1 : 0));
            }
            if (!Active) return;
            if (kb.escapeKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.nKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame || kb.f2Key.wasPressedThisFrame || kb.f3Key.wasPressedThisFrame
                || kb.f4Key.wasPressedThisFrame || kb.f5Key.wasPressedThisFrame || kb.f6Key.wasPressedThisFrame || kb.f7Key.wasPressedThisFrame || kb.f8Key.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame) { Exit(); return; }
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var d = mouse.delta.ReadValue();
                _yaw += d.x * mouseRotateSpeed;
                _pitch = Mathf.Clamp(_pitch - d.y * mouseRotateSpeed * 0.5f, points[current].pitch - pitchRange, points[current].pitch + pitchRange);
            }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || !Active || rig == null || rig.TargetCamera == null) return;
            Place();
            if (_dof != null) _dof.active = false; // 人物の目線は、ボケなし（NewTownViews のあとに書く）
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !showLabel || !Active) return;
            ScreenLabel.Draw("人物の目線", new Rect(10, ScreenLabel.TopNext, 1000, 24), $"人物の目線 {current + 1}/{points.Length}：{points[current].name}（I＝次、Shift+I＝前、Esc＝戻る、右ドラッグ＝見回す）");
        }
    }
}
