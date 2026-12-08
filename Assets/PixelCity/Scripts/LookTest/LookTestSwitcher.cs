using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PixelCity.LookTest
{
    /// <summary>写り方の候補（2026-12-08 見た目の上限テスト2。指示 Docs/指示_Phase2_見た目の上限テスト2と街の形の候補_20261208.md）。</summary>
    public enum LookCandidate
    {
        P0 = 0,          // 今のまま（標準）
        P1 = 1,          // ボケなし、光のにじみを弱く、MSAA なし（SSAO あり）
        P1_NoSSAO = 2,   // P1 で SSAO なし
        P2_Half = 3,     // 640×360 で描いて2倍（点で拡大）。ボケと MSAA なし
        P2_Third = 4,    // 427×240 で描いて3倍（点で拡大）。ボケと MSAA なし
        P3 = 5,          // 丸めた面の法線を面ごとに、法線マップを弱く、影の縁をはっきり
        P4_A = 6,        // 絵の側：色の表（多い方）、1ドットの縁の線、段の明暗
        P4_B = 7,        // 絵の側：色の表（少ない方）
        P5_A = 8,        // 組み合わせ A：P1＋P3＋P4_A
        P5_B = 9,        // 組み合わせ B：P1＋P2_Half＋P3＋P4_A
        S1_3 = 10,       // 塊B：光の明暗を3段（自作シェーダー）
        S1_2 = 11,       // 塊B：光の明暗を2段
        S2_Palette = 12, // 塊B：画面全体の色の数を絞る
        S2_Dither = 13,  // 塊B：明暗の変わり目を点の並びに
        S2_Outline = 14, // 塊B：物の輪郭に1ドットの線
        S3_A = 15,       // 塊B：組み合わせ A：P1＋P3＋P4_A＋S1（3段）＋S2 の輪郭
        S3_B = 16,       // 塊B：組み合わせ B：S3_A＋P2（640×360）＋S2 の色の表
    }

    /// <summary>候補1つ分の中身。</summary>
    [Serializable]
    public struct LookRecipe
    {
        public bool dof;            // ボケ
        public float bloomScale;    // 光のにじみの強さ（標準に掛ける）
        public bool msaa;           // MSAA（カメラごとの許可）
        public bool ssao;           // SSAO
        public float renderScale;   // 描く解像度（1＝1280×720）
        public bool flatNormals;    // 丸めた面の法線を面ごとに
        public float bumpScale;     // 法線マップの強さに掛ける（1＝そのまま）
        public bool hardShadows;    // 影の縁をはっきり（Light の Hard Shadows）
        public int art;             // 0＝今の絵、1＝P4_A の絵、2＝P4_B の絵
        public int toon;            // 0＝なし、2・3＝光の明暗の段の数（塊B S1）
        public int post;            // 画面全体への後処理（塊B S2）：ビットで 1＝色を絞る、2＝点の並び、4＝輪郭

        public static LookRecipe Standard => new LookRecipe { dof = true, bloomScale = 1f, msaa = true, ssao = true, renderScale = 1f, bumpScale = 1f };

        public static LookRecipe For(LookCandidate c)
        {
            var r = Standard;
            void Soft() { r.dof = false; r.bloomScale = 0.3f; r.msaa = false; }
            void Flat() { r.flatNormals = true; r.bumpScale = 0.4f; r.hardShadows = true; }
            switch (c)
            {
                case LookCandidate.P1: Soft(); break;
                case LookCandidate.P1_NoSSAO: Soft(); r.ssao = false; break;
                case LookCandidate.P2_Half: r.dof = false; r.msaa = false; r.renderScale = 0.5f; break;
                case LookCandidate.P2_Third: r.dof = false; r.msaa = false; r.renderScale = ThirdScale; break;
                case LookCandidate.P3: Flat(); break;
                case LookCandidate.P4_A: r.art = 1; break;
                case LookCandidate.P4_B: r.art = 2; break;
                case LookCandidate.P5_A: Soft(); Flat(); r.art = 1; break;                       // P1＋P3＋P4_A（解像度はそのまま）
                case LookCandidate.P5_B: Soft(); Flat(); r.art = 1; r.renderScale = 0.5f; break; // P1＋P2（640×360）＋P3＋P4_A
                case LookCandidate.S1_3: r.toon = 3; break;
                case LookCandidate.S1_2: r.toon = 2; break;
                case LookCandidate.S2_Palette: r.post = 1; break;
                case LookCandidate.S2_Dither: r.post = 1 | 2; break;
                case LookCandidate.S2_Outline: r.post = 4; break;
                case LookCandidate.S3_A: Soft(); Flat(); r.art = 1; r.toon = 3; r.post = 4; break;                         // P5-A ＋ S1（3段）＋ S2 の輪郭
                case LookCandidate.S3_B: Soft(); Flat(); r.art = 1; r.toon = 3; r.post = 1 | 4; r.renderScale = 0.5f; break; // S3-A を 640×360 で描き、S2 の色の表も掛ける
            }
            return r;
        }

        /// <summary>427×240（1280 × この値 ＝ 427）。720 × この値 ＝ 240.2 → 240。</summary>
        public const float ThirdScale = 427f / 1280f;
    }

    /// <summary>カメラの位置1つ（注視点・向き・俯角・距離・画角）。</summary>
    [Serializable]
    public class LookView
    {
        public string name;
        [Tooltip("true なら CameraRig の L1（俯瞰）をそのまま使う")] public bool rigOverview;
        [Tooltip("true なら CameraRig の L2（街角）をそのまま使う")] public bool rigStreet;
        public Vector3 focus;
        public float yaw, pitch, distance, fov = 30f;
    }

    /// <summary>
    /// 見た目の上限テスト2の試験用シーンで、カメラの位置（K1〜K6）と写り方の候補（P0〜P5、塊B の S1〜S3）を切り替える。
    /// 標準の設定のアセット（URP の設定、レンダラー、画面効果の設定、マテリアル、Prefab）は変えない：
    /// - URP の設定は、複製（lookAsset）を、この部品が有効な間だけ QualitySettings に当てる（P0 のときは当てない）。無効にすると元に戻す。
    /// - 画面効果は、編集中は設定の複製を Volume に入れ、再生中は Volume.profile（再生中の複製）を書き換える。
    /// - 法線を面ごとにした形と、法線マップを弱めたマテリアルは、その場で作った複製（保存しない）に差し替える。
    /// - P4 の絵は、試験用に作った別の Prefab（p4Roots の下に置いてある）と、元の物（p4Originals）の表示を入れ替える。
    /// 操作（再生中）：F1〜F6 で K1〜K6、C で次の候補、Shift＋C で前の候補。左上に名前を出す（H で消す）。
    /// </summary>
    public class LookTestSwitcher : MonoBehaviour
    {
        public CameraRig rig;
        public Light sun;
        public Volume volume;
        [Tooltip("URP の設定の複製。レンダラーの一覧：0＝PC_Renderer、1＝PixelCity_Renderer（標準と同じ物）、2＝SSAO なし、3＝塊B の後処理あり")]
        public UniversalRenderPipelineAsset lookAsset;
        public int rendererSsao = 1, rendererNoSsao = 2, rendererPost = 3;

        public LookView[] views = new LookView[0];
        [Header("P4（絵の側の候補）")]
        [Tooltip("P4 の絵の物に入れ替える、元の物")] public GameObject[] p4Originals = new GameObject[0];
        [Tooltip("0＝P4_A の絵の物、1＝P4_B の絵の物（どちらも普段は表示しない）")] public GameObject[] p4Roots = new GameObject[0];
        [Header("塊B（自作シェーダー。試験用のシーンだけ）")]
        [Tooltip("光の明暗を段にするマテリアルの元（Shader Graph）。標準の Lit のマテリアルから、絵と色を写して使う")] public Material toonTemplate;
        [Tooltip("画面全体への後処理のマテリアル（Full Screen Pass の物。レンダラー rendererPost に入れてある）")] public Material postMaterial;

        [Header("今の状態")]
        public LookCandidate candidate = LookCandidate.P0;
        [Tooltip("-1＝CameraRig のまま")] public int view = -1;
        public bool showLabel = true;

        // ---- 元に戻すための値 ----
        bool _saved;
        RenderPipelineAsset _origPipeline;
        CameraRig.ViewPreset _origStreet;
        Vector3 _origRigPos; float _origYaw; float _origZoom; Vector3 _origOffset;
        LightShadows _origShadows;
        int _origRenderer = 1;
        bool _origMsaa;
        VolumeProfile _origProfile, _editCopy;
        float _origBloom;
        bool _origDof;
        readonly Dictionary<MeshFilter, Mesh> _meshSwaps = new Dictionary<MeshFilter, Mesh>();
        readonly Dictionary<Mesh, Mesh> _flatCache = new Dictionary<Mesh, Mesh>();
        readonly Dictionary<Renderer, Material[]> _matSwaps = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<(Material, int), Material> _matCache = new Dictionary<(Material, int), Material>();
        bool[] _origP4Active;

        public LookRecipe Recipe => LookRecipe.For(candidate);

        Camera Cam => rig != null ? rig.TargetCamera : Camera.main;

        void SaveOriginals()
        {
            if (_saved) return;
            _saved = true;
            _origPipeline = QualitySettings.renderPipeline;
            if (rig != null)
            {
                _origStreet = Clone(rig.street); _origRigPos = rig.transform.position; _origYaw = rig.yaw; _origZoom = rig.zoom; _origOffset = rig.overviewFocusOffset;
            }
            if (sun != null) _origShadows = sun.shadows;
            var cam = Cam;
            if (cam != null)
            {
                _origMsaa = cam.allowMSAA;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null)
                {
                    var so = typeof(UniversalAdditionalCameraData).GetField("m_RendererIndex", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (so != null) _origRenderer = (int)so.GetValue(data);
                }
            }
            if (volume != null)
            {
                _origProfile = volume.sharedProfile;
                if (_origProfile != null)
                {
                    if (_origProfile.TryGet<Bloom>(out var b)) _origBloom = b.intensity.value;
                    if (_origProfile.TryGet<DepthOfField>(out var d)) _origDof = d.active;
                }
            }
            _origP4Active = new bool[p4Originals.Length];
            for (int i = 0; i < p4Originals.Length; i++) _origP4Active[i] = p4Originals[i] != null && p4Originals[i].activeSelf;
        }

        static CameraRig.ViewPreset Clone(CameraRig.ViewPreset p) => new CameraRig.ViewPreset { orthographic = p.orthographic, fieldOfView = p.fieldOfView, orthographicSize = p.orthographicSize, pitch = p.pitch, distance = p.distance };

        void Start()
        {
            if (Application.isPlaying) Apply();
        }

        void OnDisable() => ResetAll();

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            Key[] fk = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6 };
            for (int i = 0; i < fk.Length && i < views.Length; i++) if (kb[fk[i]].wasPressedThisFrame) { view = i; Apply(); }
            if (kb.cKey.wasPressedThisFrame)
            {
                int n = Enum.GetValues(typeof(LookCandidate)).Length;
                int step = kb.shiftKey.isPressed ? -1 : 1;
                do { candidate = (LookCandidate)(((int)candidate + step + n) % n); } while (!Available(candidate));
                Apply();
            }
            if (kb.hKey.wasPressedThisFrame) showLabel = !showLabel;
        }

        /// <summary>この シーンで使える候補か（塊B の候補は、マテリアルが入っているときだけ）。</summary>
        public bool Available(LookCandidate c)
        {
            var r = LookRecipe.For(c);
            if (r.toon > 0 && toonTemplate == null) return false;
            if (r.post != 0 && postMaterial == null) return false;
            if (r.art > 0 && p4Roots.Length < r.art) return false;
            return true;
        }

        /// <summary>今の candidate と view を当てる（何度呼んでもよい。前の候補の変更は元に戻してから当てる）。</summary>
        public void Apply()
        {
            SaveOriginals();
            ResetLook();
            ApplyView();
            ApplyLook(Recipe);
        }

        public void Set(LookCandidate c, int v) { candidate = c; view = v; Apply(); }

        // ---- カメラの位置 ----
        void ApplyView()
        {
            if (rig == null) return;
            rig.street = Clone(_origStreet);
            rig.transform.position = _origRigPos; rig.yaw = _origYaw; rig.overviewFocusOffset = _origOffset;
            if (view < 0 || view >= views.Length) { rig.zoom = _origZoom; rig.ZoomTarget = _origZoom; rig.Apply(); return; }
            var v = views[view];
            float z = 1f;
            if (v.rigOverview) { rig.ResetToHome(); z = 0f; }
            else if (v.rigStreet) rig.ResetToHome();
            else
            {
                rig.transform.position = v.focus; rig.yaw = v.yaw;
                rig.street = new CameraRig.ViewPreset { fieldOfView = v.fov, pitch = v.pitch, distance = v.distance, orthographicSize = 3f };
            }
            rig.zoom = z; rig.ZoomTarget = z;
            rig.Apply();
        }

        /// <summary>今のカメラの、注視点までの距離（ボケの焦点を合わせる距離）。</summary>
        public float FocusDistance => rig != null && rig.TargetCamera != null ? Vector3.Distance(rig.TargetCamera.transform.position, rig.transform.position + rig.overviewFocusOffset * (1f - rig.zoom)) : 10f;

        // ---- 写り方 ----
        void ApplyLook(LookRecipe r)
        {
            bool needAsset = r.renderScale < 0.999f || !r.ssao || r.post != 0;
            if (needAsset && lookAsset != null)
            {
                lookAsset.renderScale = r.renderScale;
                lookAsset.upscalingFilter = UpscalingFilterSelection.Point;
                QualitySettings.renderPipeline = lookAsset;
            }
            var cam = Cam;
            if (cam != null)
            {
                cam.allowMSAA = r.msaa && _origMsaa;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null && needAsset && lookAsset != null) data.SetRenderer(r.post != 0 ? rendererPost : r.ssao ? rendererSsao : rendererNoSsao);
            }
            if (postMaterial != null)
            {
                postMaterial.SetFloat("_Palette", (r.post & 1) != 0 ? 1f : 0f);
                postMaterial.SetFloat("_Dither", (r.post & 2) != 0 ? 1f : 0f);
                postMaterial.SetFloat("_Outline", (r.post & 4) != 0 ? 1f : 0f);
            }
            var profile = WorkingProfile();
            if (profile != null)
            {
                if (profile.TryGet<Bloom>(out var b)) b.intensity.value = _origBloom * r.bloomScale;
                if (profile.TryGet<DepthOfField>(out var d))
                {
                    d.active = r.dof && _origDof;
                    if (!Application.isPlaying) { d.focusDistance.overrideState = true; d.focusDistance.value = FocusDistance; }
                }
            }
            if (sun != null) sun.shadows = r.hardShadows ? LightShadows.Hard : _origShadows;
            if (r.art > 0)
            {
                foreach (var o in p4Originals) if (o != null) o.SetActive(false);
                for (int i = 0; i < p4Roots.Length; i++) if (p4Roots[i] != null) p4Roots[i].SetActive(i == r.art - 1);
            }
            if (r.flatNormals) FlattenScene();
            if (Mathf.Abs(r.bumpScale - 1f) > 1e-4f || r.toon > 0) SwapMaterials(r.bumpScale, r.toon);
        }

        VolumeProfile WorkingProfile()
        {
            if (volume == null || _origProfile == null) return null;
            if (Application.isPlaying) return volume.profile;
            if (_editCopy == null)
            {
                _editCopy = ScriptableObject.CreateInstance<VolumeProfile>();
                _editCopy.hideFlags = HideFlags.HideAndDontSave;
                foreach (var c in _origProfile.components)
                {
                    var cc = Instantiate(c); cc.hideFlags = HideFlags.HideAndDontSave; _editCopy.components.Add(cc);
                }
                volume.sharedProfile = _editCopy;
            }
            return _editCopy;
        }

        /// <summary>前の候補で変えた物を、すべて元に戻す（カメラの位置は戻さない）。</summary>
        void ResetLook()
        {
            if (!_saved) return;
            if (QualitySettings.renderPipeline != _origPipeline) QualitySettings.renderPipeline = _origPipeline;
            if (lookAsset != null) { lookAsset.renderScale = 1f; }
            var cam = Cam;
            if (cam != null)
            {
                cam.allowMSAA = _origMsaa;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) data.SetRenderer(_origRenderer);
            }
            if (volume != null)
            {
                if (Application.isPlaying)
                {
                    var p = volume.profile;
                    if (p.TryGet<Bloom>(out var b)) b.intensity.value = _origBloom;
                    if (p.TryGet<DepthOfField>(out var d)) d.active = _origDof;
                }
                else if (_editCopy != null)
                {
                    if (volume.sharedProfile == _editCopy) volume.sharedProfile = _origProfile;
                    foreach (var c in _editCopy.components) DestroyImmediate(c);
                    DestroyImmediate(_editCopy);
                    _editCopy = null;
                }
            }
            if (sun != null) sun.shadows = _origShadows;
            for (int i = 0; i < p4Originals.Length; i++) if (p4Originals[i] != null) p4Originals[i].SetActive(_origP4Active[i]);
            foreach (var r in p4Roots) if (r != null) r.SetActive(false);
            foreach (var kv in _meshSwaps) if (kv.Key != null) kv.Key.sharedMesh = kv.Value;
            _meshSwaps.Clear();
            foreach (var kv in _matSwaps) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            _matSwaps.Clear();
        }

        /// <summary>すべてを元に戻す（カメラの位置を含む）。編集中に撮ったあとと、部品を無効にしたときに呼ぶ。</summary>
        public void ResetAll()
        {
            if (!_saved) return;
            ResetLook();
            if (rig != null)
            {
                rig.street = Clone(_origStreet); rig.transform.position = _origRigPos; rig.yaw = _origYaw; rig.overviewFocusOffset = _origOffset;
                rig.zoom = _origZoom; rig.ZoomTarget = _origZoom; rig.Apply();
            }
            foreach (var m in _flatCache.Values) if (m != null && (m.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(m);
            _flatCache.Clear();
            foreach (var m in _matCache.Values) if (m != null && (m.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(m); // 元のマテリアル（アセット）は消さない
            _matCache.Clear();
            _saved = false;
        }

        // ---- P3：法線を面ごとに ----
        static readonly string[] FlatRoots = { "建物", "設備", "車", "LookTest_P4A", "LookTest_P4B" };

        void FlattenScene()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (Array.IndexOf(FlatRoots, root.name) < 0) continue;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh;
                    if (src == null || !src.isReadable) continue;
                    if (!_flatCache.TryGetValue(src, out var flat)) { flat = MeshFlatten.Flat(src); _flatCache[src] = flat; }
                    if (flat == null) continue;
                    _meshSwaps[mf] = src;
                    mf.sharedMesh = flat;
                }
            }
        }

        // ---- P3 の法線マップ、塊B の段の光：マテリアルの複製に差し替える ----
        void SwapMaterials(float bump, int toon)
        {
            int key = toon * 1000 + Mathf.RoundToInt(bump * 100f);
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    var next = new Material[mats.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        next[i] = m;
                        if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Lit") continue;
                        if (!_matCache.TryGetValue((m, key), out var copy))
                        {
                            copy = MakeVariant(m, bump, toon);
                            _matCache[(m, key)] = copy;
                        }
                        if (copy != null && copy != m) { next[i] = copy; changed = true; }
                    }
                    if (!changed) continue;
                    _matSwaps[r] = mats;
                    r.sharedMaterials = next;
                }
            }
        }

        Material MakeVariant(Material m, float bump, int toon)
        {
            bool hasBump = m.IsKeywordEnabled("_NORMALMAP") && m.HasProperty("_BumpScale");
            if (toon <= 0 && !hasBump) return m;
            Material copy;
            // 発光のある素材（街灯の灯具、窓の明かり）は、段の光にしない（S1 のシェーダーは発光を扱わない）
            if (toon > 0 && m.IsKeywordEnabled("_EMISSION")) toon = 0;
            if (toon <= 0 && !hasBump) return m;
            if (toon > 0 && toonTemplate != null)
            {
                copy = new Material(toonTemplate) { name = m.name + "_Toon", hideFlags = HideFlags.HideAndDontSave };
                foreach (var p in new[] { "_BaseMap", "_BumpMap", "_EmissionMap" }) if (m.HasProperty(p) && copy.HasProperty(p)) { copy.SetTexture(p, m.GetTexture(p)); copy.SetTextureScale(p, m.GetTextureScale("_BaseMap")); copy.SetTextureOffset(p, m.GetTextureOffset("_BaseMap")); }
                if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                if (copy.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION")) copy.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                else if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", Color.black);
                if (copy.HasProperty("_BumpScale")) copy.SetFloat("_BumpScale", hasBump ? m.GetFloat("_BumpScale") * bump : 0f);
                if (copy.HasProperty("_Steps")) copy.SetFloat("_Steps", toon);
                if (copy.HasProperty("_Cutoff") && m.HasProperty("_Cutoff")) copy.SetFloat("_Cutoff", m.IsKeywordEnabled("_ALPHATEST_ON") ? m.GetFloat("_Cutoff") : 0f);
                copy.renderQueue = m.renderQueue;
                return copy;
            }
            copy = new Material(m) { name = m.name + "_Bump", hideFlags = HideFlags.HideAndDontSave };
            copy.SetFloat("_BumpScale", m.GetFloat("_BumpScale") * bump);
            return copy;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !showLabel) return;
            string v = view >= 0 && view < views.Length ? views[view].name : "CameraRig";
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            GUI.Label(new Rect(12, 8, 900, 24), $"{candidate}  /  {v}    （C：次の候補、Shift+C：前、F1〜F6：K1〜K6、H：この表示を消す）", style);
        }
    }

    /// <summary>形の法線を、三角形ごとの向きにした複製を作る（P3）。頂点を三角形ごとに分ける。</summary>
    public static class MeshFlatten
    {
        public static Mesh Flat(Mesh src)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var t = src.tangents; var col = src.colors32;
            if (v.Length == 0) return null;
            // なめらかな面（頂点の法線が三角形の向きと違う）が1つも無ければ、作らない
            bool smooth = false;
            for (int s = 0; s < src.subMeshCount && !smooth; s++)
            {
                var tri = src.GetTriangles(s);
                for (int i = 0; i + 2 < tri.Length && !smooth; i += 3)
                {
                    var fn = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]);
                    if (fn.sqrMagnitude < 1e-14f || n.Length == 0) continue;
                    fn.Normalize();
                    for (int k = 0; k < 3; k++) if (Vector3.Dot(n[tri[i + k]], fn) < 0.9995f) { smooth = true; break; }
                }
            }
            if (!smooth) return null;
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nt = new List<Vector4>(); var nc = new List<Color32>();
            var subs = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                var outTri = new int[tri.Length];
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    var fn = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]);
                    fn = fn.sqrMagnitude < 1e-14f ? n[tri[i]] : fn.normalized;
                    // 元の頂点の法線と逆向きにならないように（裏返った三角形はそのまま）
                    for (int k = 0; k < 3; k++)
                    {
                        int a = tri[i + k];
                        outTri[i + k] = nv.Count;
                        nv.Add(v[a]); nn.Add(fn);
                        if (uv.Length > 0) nuv.Add(uv[a]);
                        if (t.Length > 0) nt.Add(t[a]);
                        if (col.Length > 0) nc.Add(col[a]);
                    }
                }
                subs.Add(outTri);
            }
            var m = new Mesh { name = src.name + "_Flat", hideFlags = HideFlags.HideAndDontSave };
            if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(nv); m.SetNormals(nn);
            if (nuv.Count > 0) m.SetUVs(0, nuv);
            if (nt.Count > 0) m.SetTangents(nt);
            if (nc.Count > 0) m.SetColors(nc);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            return m;
        }
    }
}
