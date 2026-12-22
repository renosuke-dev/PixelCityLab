using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>ボケの候補（指示の追加2-2。焦点は人物、または見ている所）。</summary>
    public enum PersonDof { 前の標準 = 0, なし = 1, 弱い = 2, 中くらい = 3, 強い = 4 } // 2026-12-11：0 の名前を「今の標準」から「前の標準」に（標準は「なし」になった。値は変えていない）

    /// <summary>
    /// 2026-12-09 塊E（新しい街の候補）：カメラの位置 K1〜K6（新しい街で決め直した）と、人物を写す位置 C1〜C3（指示の追加2-1）、ボケの候補。
    /// - F1〜F9：K1〜K6・C1〜C3、N：次の位置（塊F のシーンの10番目より後も順に）、R：基準（CameraRig）、B：ボケの候補を順に、V：位置ごとの仮の候補に戻す、P：今の人物 ↔ 2倍の細かさの人物（C1〜C3 の人物）、H：左上の表示。
    /// - 位置ごとの始めの値（defaultDof）：2026-12-11 本人の決定「ボケは、なしが標準でよい」で、どの位置も「なし」（標準の街・街の暮らし・海辺の町）。それまでは、俯瞰と街角は「前の標準」、近景・目の高さは「弱い」、人物を写す位置は「なし」。B で候補を順に切り替える（残した）。R・N で基準に戻るときも「なし」。
    /// - 焦点：位置に人物（target）があれば、カメラから人物までの距離（人物が動いても付いていく）。なければ注視点までの距離。
    /// - 候補の値：前の標準＝絞り 5.6、弱い＝絞り 22（遠くの背景だけ少しぼける）、中くらい＝絞り 9（数 m 後ろからぼけ始める）、強い＝絞り 2.8（人物だけはっきり。手前もぼける）。焦点距離は今の設定のまま。
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class NewTownViews : MonoBehaviour
    {
        public CameraRig rig;
        public Volume volume;
        public LookView[] views = new LookView[0];
        public Transform[] targets = new Transform[0];
        public PersonDof[] defaultDof = new PersonDof[0];
        public GameObject[] persons1x = new GameObject[0], persons2x = new GameObject[0];
        public int view = -1;
        public PersonDof dof = PersonDof.なし;
        public bool showLabel = true, use2x;

        DepthOfField _dof;
        CameraRig.ViewPreset _origStreet; Vector3 _origRigPos; float _origYaw; bool _saved;

        public static (bool active, float aperture) Settings(PersonDof c) => c switch
        {
            PersonDof.なし => (false, 5.6f),
            PersonDof.弱い => (true, 22f),
            PersonDof.中くらい => (true, 9f),
            PersonDof.強い => (true, 2.8f),
            _ => (true, 5.6f),
        };

        /// <summary>焦点の距離（人物がいればカメラから人物の胸まで、なければ注視点まで）。</summary>
        public float FocusDistance(Camera cam)
        {
            var t = view >= 0 && view < targets.Length ? targets[view] : null;
            if (cam != null && t != null && t.gameObject.activeInHierarchy) return Vector3.Distance(cam.transform.position, t.position + Vector3.up * 0.25f);
            return rig != null && rig.TargetCamera != null ? Vector3.Distance(rig.TargetCamera.transform.position, rig.transform.position) : 10f;
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (volume != null && volume.profile != null) volume.profile.TryGet(out _dof);
            Set(view);
        }

        public void Set(int v)
        {
            view = v;
            if (v >= 0 && v < defaultDof.Length) dof = defaultDof[v];
            ApplyView();
        }

        public void SetPersons(bool twoX)
        {
            use2x = twoX;
            foreach (var p in persons1x) if (p != null) p.SetActive(!twoX);
            foreach (var p in persons2x) if (p != null) p.SetActive(twoX);
        }

        static CameraRig.ViewPreset Clone(CameraRig.ViewPreset p) => new CameraRig.ViewPreset { orthographic = p.orthographic, fieldOfView = p.fieldOfView, orthographicSize = p.orthographicSize, pitch = p.pitch, distance = p.distance };

        public void ApplyView()
        {
            if (rig == null) return;
            if (!_saved) { _saved = true; _origStreet = Clone(rig.street); _origRigPos = rig.transform.position; _origYaw = rig.yaw; }
            rig.street = Clone(_origStreet); rig.transform.position = _origRigPos; rig.yaw = _origYaw;
            if (view < 0 || view >= views.Length) { rig.Apply(); return; }
            var lv = views[view]; float z = 1f;
            if (lv.rigOverview) { rig.ResetToHome(); z = 0f; }
            else if (lv.rigStreet) rig.ResetToHome();
            else { rig.transform.position = lv.focus; rig.yaw = lv.yaw; rig.street = new CameraRig.ViewPreset { fieldOfView = lv.fov, pitch = lv.pitch, distance = lv.distance, orthographicSize = 3f }; }
            rig.zoom = z; rig.ZoomTarget = z; rig.Apply();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _dof == null || rig == null) return;
            var s = Settings(dof);
            _dof.active = s.active; _dof.focusDistance.overrideState = true; _dof.focusDistance.value = FocusDistance(rig.TargetCamera);
            _dof.aperture.overrideState = true; _dof.aperture.value = s.aperture;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            Key[] fk = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9 };
            for (int i = 0; i < fk.Length && i < views.Length; i++) if (kb[fk[i]].wasPressedThisFrame) Set(i);
            if (kb.rKey.wasPressedThisFrame) { view = -1; dof = PersonDof.なし; ApplyView(); }
            if (kb.bKey.wasPressedThisFrame) dof = (PersonDof)(((int)dof + 1) % 5);
            if (kb.vKey.wasPressedThisFrame && view >= 0 && view < defaultDof.Length) dof = defaultDof[view];
            if (kb.pKey.wasPressedThisFrame) SetPersons(!use2x);
            if (kb.hKey.wasPressedThisFrame) showLabel = !showLabel;
            // 2026-12-09 人物と車の直し 塊A：人物の光の受け方の候補（今まで → P1 → P2 → P3）
            if (kb.jKey.wasPressedThisFrame)
            {
                var plm = FindFirstObjectByType<PersonLightingMode>();
                if (plm == null) plm = gameObject.AddComponent<PersonLightingMode>();
                plm.Set((PersonLighting)(((int)PersonBillboard.Mode + 1) % 4));
            }
            // 2026-12-09 塊F：10番目より後の位置（学校・川・丘・海の場所）は N で順に（最後の次は基準 R に戻る）
            if (kb.nKey.wasPressedThisFrame && views.Length > 0) { if (view + 1 >= views.Length) { view = -1; dof = PersonDof.なし; ApplyView(); } else Set(view + 1); }
        }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) { ScreenLabel.TopHidden(); return; }
            string v = view >= 0 && view < views.Length ? views[view].name : "CameraRig";
            ScreenLabel.Top("位置", $"位置：{v}（F1〜F9、N＝次、R）／ボケ：{dof}（B、V＝位置の仮の候補）／人物：{(use2x ? "2倍の細かさ" : "今の人物")}（P）・光 {PersonBillboard.Mode}（J）／街灯：L 光源・O 光の輪／設備の光：K");
        }
    }
}
