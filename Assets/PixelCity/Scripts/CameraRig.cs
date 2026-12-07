using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity
{
    /// <summary>
    /// 検証用のカメラ。このオブジェクトの位置（注視点）のまわりを水平に360度回る。
    /// ズームは L1（俯瞰）と L2（街角）の固定アングルの間を、画角・俯角・距離ごと連続でつなぐ。
    /// どちらか一方だけ平行投影にした場合は、連続ではなく切り替えになる。
    ///
    /// 操作：右ドラッグ または Q/E で回転、ホイールでズーム、中ドラッグ または WASD でパン、
    ///       1 で L1、2 で L2、R で基準の位置と向きに戻る。
    ///       （V のボケのあり・なしは DepthOfFieldFocusFollow が受け持つ）
    /// 再生しなくても、コンポーネントのメニュー（︙）から固定アングルを当てられる。
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        [System.Serializable]
        public class ViewPreset
        {
            [Tooltip("平行投影にする")] public bool orthographic;
            [Tooltip("縦の画角（透視投影）")] [Range(1f, 90f)] public float fieldOfView = 30f;
            [Tooltip("画面の縦の半分の大きさ（平行投影、unit）")] [Min(0.1f)] public float orthographicSize = 5f;
            [Tooltip("俯角（水平から見下ろす角度）")] [Range(0f, 90f)] public float pitch = 30f;
            [Tooltip("注視点からカメラまでの距離（unit）")] [Min(0.5f)] public float distance = 10f;
        }

        [SerializeField] Camera targetCamera;

        [Header("固定アングル")]
        [Tooltip("L1：俯瞰")]
        public ViewPreset overview = new ViewPreset { fieldOfView = 18f, orthographicSize = 10f, pitch = 45f, distance = 60f };
        [Tooltip("L2：街角")]
        public ViewPreset street = new ViewPreset { fieldOfView = 30f, orthographicSize = 3f, pitch = 25f, distance = 10f };

        [Header("基準の位置と向き（R キーと固定アングルのメニューで戻る）")]
        public Vector3 homeFocus;
        public float homeYaw = 25f;
        [Tooltip("L1 のときの注視点のずれ（基準の注視点からの差）。ズームに合わせて L2 では0になる。2026-12-08 まとめ作業：32棟の街で、L2 はカフェの角、L1 は街の中心を見るため。既定は0（GraphicsLab などは変わらない）")]
        public Vector3 overviewFocusOffset;

        [Header("現在の状態")]
        [Tooltip("0＝L1、1＝L2")] [Range(0f, 1f)] public float zoom = 1f;
        [Tooltip("水平方向の向き（度）")] public float yaw = 25f;

        [Header("操作の速さ")]
        [Tooltip("Q/E キーの回転（度/秒）")] public float keyRotateSpeed = 90f;
        [Tooltip("右ドラッグの回転（度/ピクセル）")] public float mouseRotateSpeed = 0.25f;
        [Tooltip("ホイール1目盛りのズーム量（0〜1の範囲に対して）")] public float zoomStep = 0.1f;
        [Tooltip("ズームの追従の時間（秒）")] public float zoomSmoothTime = 0.15f;
        [Tooltip("WASD のパン（画面の縦幅の何倍を1秒で動くか）")] public float keyPanSpeed = 0.75f;

        float _zoomTarget;
        float _zoomVelocity;
        float _frameHeight = 1f; // 注視点の位置で画面の縦に映る長さ（パンの速さに使う）

        /// <summary>ズームの目標値（0＝L1、1＝L2）。現在値はここへなめらかに近づく。</summary>
        public float ZoomTarget
        {
            get => _zoomTarget;
            set => _zoomTarget = Mathf.Clamp01(value);
        }

        public Camera TargetCamera => targetCamera;

        bool IsMixedProjection => overview.orthographic != street.orthographic;

        void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponentInChildren<Camera>();
            _zoomTarget = zoom;
        }

        void Start()
        {
            Apply();
        }

        void Update()
        {
            HandleInput(Time.unscaledDeltaTime);

            if (IsMixedProjection)
                zoom = _zoomTarget >= 0.5f ? 1f : 0f;
            else
                zoom = Mathf.SmoothDamp(zoom, _zoomTarget, ref _zoomVelocity, zoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            Apply();
        }

        void HandleInput(float dt)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard != null)
            {
                if (keyboard.qKey.isPressed) yaw += keyRotateSpeed * dt;
                if (keyboard.eKey.isPressed) yaw -= keyRotateSpeed * dt;
                if (keyboard.digit1Key.wasPressedThisFrame) _zoomTarget = 0f;
                if (keyboard.digit2Key.wasPressedThisFrame) _zoomTarget = 1f;
                if (keyboard.rKey.wasPressedThisFrame) ResetToHome();

                Vector2 move = Vector2.zero;
                if (keyboard.wKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed) move.x -= 1f;
                if (move != Vector2.zero) Pan(move.normalized * (keyPanSpeed * _frameHeight * dt));
            }

            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (mouse.rightButton.isPressed) yaw += delta.x * mouseRotateSpeed;
                if (mouse.middleButton.isPressed && Screen.height > 0)
                    Pan(-delta * (_frameHeight / Screen.height));

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) >= 60f) scroll /= 120f; // 1目盛り＝120で届く環境に合わせる
                if (scroll != 0f)
                {
                    _zoomTarget = Mathf.Clamp01(_zoomTarget + scroll * zoomStep);
                    if (IsMixedProjection) _zoomTarget = scroll > 0f ? 1f : 0f;
                }
            }
        }

        /// <summary>画面上の向きで注視点を地面に沿って動かす（x：右、y：奥）。</summary>
        void Pan(Vector2 screenMove)
        {
            Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
            float pitch = Mathf.Lerp(overview.pitch, street.pitch, zoom);
            float depthScale = 1f / Mathf.Max(Mathf.Sin(pitch * Mathf.Deg2Rad), 0.3f); // 斜めに見た地面は奥行きが縮んで見えるため
            transform.position += flat * new Vector3(screenMove.x, 0f, screenMove.y * depthScale);
        }

        /// <summary>現在の zoom と yaw からカメラの位置・向き・画角を決める。</summary>
        public void Apply()
        {
            if (targetCamera == null) return;

            float t = Mathf.Clamp01(zoom);
            if (IsMixedProjection) t = t >= 0.5f ? 1f : 0f;
            var a = overview;
            var b = street;

            float pitch = Mathf.Lerp(a.pitch, b.pitch, t);
            bool ortho = t >= 0.5f ? b.orthographic : a.orthographic;
            float distance;
            if (ortho)
            {
                float size = Mathf.Exp(Mathf.Lerp(Mathf.Log(a.orthographicSize), Mathf.Log(b.orthographicSize), t));
                targetCamera.orthographic = true;
                targetCamera.orthographicSize = size;
                distance = Mathf.Lerp(a.distance, b.distance, t);
                _frameHeight = size * 2f;
            }
            else
            {
                // 画面に映る縦幅が一定の割合で変わるように距離を決める（ズームの速さが途中で変わらないように）
                float fov = Mathf.Lerp(a.fieldOfView, b.fieldOfView, t);
                float hA = a.distance * Mathf.Tan(a.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float hB = b.distance * Mathf.Tan(b.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float h = Mathf.Exp(Mathf.Lerp(Mathf.Log(hA), Mathf.Log(hB), t));
                distance = h / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                targetCamera.orthographic = false;
                targetCamera.fieldOfView = fov;
                _frameHeight = h * 2f;
            }

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = transform.position + overviewFocusOffset * (1f - t);
            targetCamera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        }

        /// <summary>注視点と向きを基準に戻す。</summary>
        public void ResetToHome()
        {
            transform.position = homeFocus;
            yaw = homeYaw;
        }

        /// <summary>基準の位置と向きで、L1（俯瞰）にする。</summary>
        [ContextMenu("L1（俯瞰）を当てる")]
        public void ApplyOverview() => ApplyFixedView(0f);

        /// <summary>基準の位置と向きで、L2（街角）にする。</summary>
        [ContextMenu("L2（街角）を当てる")]
        public void ApplyStreet() => ApplyFixedView(1f);

        void ApplyFixedView(float zoomValue)
        {
            if (targetCamera == null) targetCamera = GetComponentInChildren<Camera>();
#if UNITY_EDITOR
            bool record = !Application.isPlaying && targetCamera != null;
            var changed = record ? new Object[] { this, transform, targetCamera, targetCamera.transform } : null;
            if (record) UnityEditor.Undo.RecordObjects(changed, "固定アングル");
#endif
            ResetToHome();
            zoom = zoomValue;
            _zoomTarget = zoomValue;
            _zoomVelocity = 0f;
            Apply();
#if UNITY_EDITOR
            if (record)
            {
                // Undo.RecordObjects だけでは、Prefabのインスタンスの変更（シーンに保存される差分）が
                // エディタのフレームの終わりまで記録されない。スクリプトから当てて同じ処理の中でシーンを保存すると
                // 古い値が保存されるため、ここで記録を済ませ、シーンを未保存の状態にする。
                UnityEditor.Undo.FlushUndoRecordObjects();
                foreach (var o in changed) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(o);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
#endif
        }
    }
}
