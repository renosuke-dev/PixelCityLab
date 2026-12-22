using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>決まったカメラの位置1つ（CameraRig の注視点・向き・俯角・距離・画角）。</summary>
    [Serializable]
    public class Sample4View
    {
        public string name;
        public Vector3 focus;
        public float yaw, pitch, distance, fov;
    }

    /// <summary>見本の物1つ（商店・車・自動販売機）。同じ場所に、版 A〜D（無い版は null）を重ねて置き、1つだけ表示する。</summary>
    [Serializable]
    public class Sample4Item
    {
        public string name;
        [Tooltip("A〜D（同じ位置と向き。無い版は null）")] public GameObject[] versions = new GameObject[4];
        [Tooltip("横に4つ並べた場所の A〜D（無ければ空）")] public GameObject[] row = new GameObject[0];
        public Sample4View[] views = new Sample4View[0];
        public Sample4View rowView;
        [Tooltip("大きさの目安の人物（物の横に立つ）")] public GameObject person;
        [Tooltip("版の表示の名前（空なら A・B・C・D・E1・E2）。2026-12-12：車は 5番目が D の白")] public string[] labels = new string[0];
        [Tooltip("灰色の確かめの光の向き（水平。物の正面から左へ60°の方向へ進む光）")] public float lightYaw;
        [Tooltip("2026-12-12：選んでいるときだけ表示する（走りの板。ほかの物のカメラに写り込まないように）")] public bool onlyWhenSelected;
        [Tooltip("2026-12-17：同じ場所に置いた物の名前（カフェは商店と同じ場所）。この物を選んでいるときは、その物を隠す")] public string sharesPlaceWith = "";
    }

    /// <summary>
    /// 2026-12-11 作り込みの見本（4枚比べ）塊A：試験用のシーン（Sample4_Town）で、同じカメラのまま物だけを切り替える。
    /// - Z：版 A→B→C→D（Shift で逆）、X：物（商店 → 車 → 自動販売機 → カフェ → 走り）、C：カメラの位置（Shift で逆。順に、ふつうの距離・近景の斜め前（左）・近景の斜め前（右）・人物の目線・真横・正面）、
    ///   T：灰色の確かめ（物を灰色一色にし、縁の線を消し、横からの低い光1つ。かすみ・色調整・まわりの物を外す）、Y：市松模様の確かめ、U：横に4つ並べた場所へ（もう一度で戻る）、H：表示。
    /// - ボケは、なしに固定する（4枚比べの決まり）。B キーの候補は、このシーンでは効かない。
    /// - 編集中も、同じ Apply で切り替えられる（撮影のスクリプトが使う。シーンは保存しない）。
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class Sample4Switcher : MonoBehaviour
    {
        public static readonly string[] VersionNames = { "A", "B", "C", "D", "E1", "E2" }; // 2026-12-12：商店の E1・E2

        public CameraRig rig;
        public Volume volume;
        public Sample4Item[] items = new Sample4Item[0];
        public int item, version, view;
        public bool gray, checker, atRow, showLabel = true;
        [Tooltip("ボケを、なしに固定する")] public bool forceNoDof = true;

        [Header("灰色の確かめ")]
        public Material grayMaterial;
        [Tooltip("切り抜きの絵の材質と、その形（透明の所）だけを残した灰色の材質")] public Material[] cutoutSources = new Material[0], cutoutGrays = new Material[0];
        public Light sun, grayLight;
        public GameObject grayFloor;
        [Tooltip("灰色の確かめのときに隠す物（街の物、空気感、太陽、画面効果）")] public GameObject[] environment = new GameObject[0];
        public Color grayBackground = new Color(0.62f, 0.62f, 0.62f), grayAmbient = new Color(0.16f, 0.16f, 0.16f);

        [Header("市松模様の確かめ")]
        public Material[] checkerSources = new Material[0], checkerMaterials = new Material[0];

        readonly Dictionary<Renderer, Material[]> _orig = new Dictionary<Renderer, Material[]>();
        DepthOfField _dof;
        bool _envSaved; bool[] _envActive; AmbientMode _amb; Color _ambCol; float _refl; bool _fog; CameraClearFlags _clear; Color _bg;
        bool _grayApplied;

        public Sample4Item Current => items != null && item >= 0 && item < items.Length ? items[item] : null;

        void Start()
        {
            if (!Application.isPlaying) return;
            if (volume != null && volume.profile != null) volume.profile.TryGet(out _dof);
            Apply(true);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (forceNoDof && _dof != null) _dof.active = false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current; if (kb == null) return;
            bool shift = kb.shiftKey.isPressed; bool changed = false, cam = false;
            if (kb.zKey.wasPressedThisFrame) { version = NextVersion(shift ? -1 : 1); changed = true; }
            if (kb.xKey.wasPressedThisFrame && items.Length > 0) { item = (item + 1) % items.Length; version = FirstVersion(); changed = cam = true; }
            if (kb.cKey.wasPressedThisFrame && Current != null && Current.views.Length > 0) { int n = Current.views.Length; view = ((view + (shift ? -1 : 1)) % n + n) % n; atRow = false; cam = true; }
            if (kb.tKey.wasPressedThisFrame) { gray = !gray; changed = true; }
            if (kb.yKey.wasPressedThisFrame) { checker = !checker; changed = true; }
            if (kb.uKey.wasPressedThisFrame) { atRow = !atRow; cam = true; }
            if (kb.hKey.wasPressedThisFrame) showLabel = !showLabel;
            if (changed || cam) Apply(cam);
        }

        int FirstVersion() => Current != null ? FirstVersionOf(Current) : 0;
        static int FirstVersionOf(Sample4Item it) { for (int i = 0; i < it.versions.Length; i++) if (it.versions[i] != null) return i; return 0; }
        int NextVersion(int dir)
        {
            var it = Current; if (it == null) return version;
            int n = it.versions.Length; for (int k = 1; k <= n; k++) { int v = ((version + dir * k) % n + n) % n; if (v < it.versions.Length && it.versions[v] != null) return v; }
            return version;
        }

        /// <summary>今の状態（物・版・灰色・市松模様）を当てる。moveCamera：カメラを今の位置へ動かす。</summary>
        public void Apply(bool moveCamera)
        {
            // 見ている物は今の版だけ。ほかの物は、街の一部として A を表示する（灰色の確かめのときは隠す）
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                bool covered = i != item && Current != null && !string.IsNullOrEmpty(Current.sharesPlaceWith) && Current.sharesPlaceWith == it.name; // 同じ場所の物は隠す
                int show = i == item ? version : (gray || it.onlyWhenSelected || covered ? -1 : FirstVersionOf(it));
                for (int v = 0; v < it.versions.Length; v++) if (it.versions[v] != null) it.versions[v].SetActive(v == show);
                if (it.person != null) it.person.SetActive(i == item || (!gray && !it.onlyWhenSelected && !covered));
            }
            ApplyGrayEnvironment(gray);
            if (gray && grayLight != null && Current != null) grayLight.transform.rotation = Quaternion.Euler(20f, Current.lightYaw, 0f);
            // 灰色・市松模様は、見ている物（と、その横に4つ並べた物）だけに当てる
            for (int i = 0; i < items.Length; i++)
            {
                bool on = i == item;
                foreach (var go in items[i].versions) if (go != null) Paint(go, on && gray, on && checker);
                foreach (var go in items[i].row) if (go != null) Paint(go, on && gray, on && checker);
            }
            if (moveCamera) ApplyCamera();
        }

        void Paint(GameObject root, bool gray, bool checker)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                bool edge = IsEdge(r.transform, root.transform);
                if (edge) { r.enabled = !(gray || checker); continue; }
                if (!_orig.TryGetValue(r, out var orig)) { orig = r.sharedMaterials; _orig[r] = orig; }
                if (!gray && !checker) { r.sharedMaterials = orig; continue; }
                var mats = new Material[orig.Length];
                for (int i = 0; i < orig.Length; i++) mats[i] = gray ? GrayFor(orig[i]) : CheckerFor(orig[i]);
                r.sharedMaterials = mats;
            }
        }

        static bool IsEdge(Transform t, Transform root)
        {
            for (var p = t; p != null && p != root.parent; p = p.parent) if (p.name == "縁の線") return true;
            return false;
        }

        Material GrayFor(Material m)
        {
            if (m == null) return grayMaterial;
            int i = Array.IndexOf(cutoutSources, m);
            return i >= 0 && i < cutoutGrays.Length && cutoutGrays[i] != null ? cutoutGrays[i] : grayMaterial;
        }

        Material CheckerFor(Material m)
        {
            int i = m != null ? Array.IndexOf(checkerSources, m) : -1;
            return i >= 0 && i < checkerMaterials.Length && checkerMaterials[i] != null ? checkerMaterials[i] : m;
        }

        void ApplyGrayEnvironment(bool on)
        {
            if (on == _grayApplied) return;
            var camera = rig != null ? rig.TargetCamera : null;
            if (on)
            {
                _envActive = new bool[environment.Length];
                for (int i = 0; i < environment.Length; i++) if (environment[i] != null) { _envActive[i] = environment[i].activeSelf; environment[i].SetActive(false); }
                _amb = RenderSettings.ambientMode; _ambCol = RenderSettings.ambientLight; _refl = RenderSettings.reflectionIntensity; _fog = RenderSettings.fog;
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = grayAmbient; RenderSettings.reflectionIntensity = 0f; RenderSettings.fog = false;
                if (camera != null) { _clear = camera.clearFlags; _bg = camera.backgroundColor; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = grayBackground; }
                if (grayLight != null) grayLight.gameObject.SetActive(true);
                if (grayFloor != null) grayFloor.SetActive(true);
                _envSaved = true;
            }
            else if (_envSaved)
            {
                for (int i = 0; i < environment.Length; i++) if (environment[i] != null) environment[i].SetActive(_envActive[i]);
                RenderSettings.ambientMode = _amb; RenderSettings.ambientLight = _ambCol; RenderSettings.reflectionIntensity = _refl; RenderSettings.fog = _fog;
                if (camera != null) { camera.clearFlags = _clear; camera.backgroundColor = _bg; }
                if (grayLight != null) grayLight.gameObject.SetActive(false);
                if (grayFloor != null) grayFloor.SetActive(false);
            }
            _grayApplied = on;
        }

        /// <summary>今の位置の値（横に4つ並べた場所なら、その位置）。</summary>
        public Sample4View CurrentView()
        {
            var it = Current; if (it == null) return null;
            if (atRow && it.rowView != null && it.row.Length > 0) return it.rowView;
            return it.views.Length > 0 ? it.views[Mathf.Clamp(view, 0, it.views.Length - 1)] : null;
        }

        public void ApplyCamera()
        {
            var v = CurrentView(); if (rig == null || v == null) return;
            rig.transform.position = v.focus; rig.yaw = v.yaw;
            rig.street = new CameraRig.ViewPreset { fieldOfView = v.fov, pitch = v.pitch, distance = v.distance, orthographicSize = 3f };
            rig.zoom = 1f; rig.ZoomTarget = 1f; rig.Apply();
        }

        void OnGUI()
        {
            if (!showLabel || !Application.isPlaying) return;
            var it = Current; var v = CurrentView();
            string s = $"見本：{(it != null ? it.name : "-")}（X）／版 {(it != null && it.labels != null && version < it.labels.Length ? it.labels[version] : VersionNames[Mathf.Clamp(version, 0, VersionNames.Length - 1)])}（Z）／位置：{(v != null ? v.name : "-")}（C）／灰色の確かめ {(gray ? "入" : "切")}（T）／市松模様 {(checker ? "入" : "切")}（Y）／横並び（U）／ボケなし";
            ScreenLabel.Draw("見本", new Rect(10, ScreenLabel.TopNext, 1400, 24), s);
        }
    }
}
