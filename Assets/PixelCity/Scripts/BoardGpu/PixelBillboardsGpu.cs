using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PixelCity.BoardGpu
{
    /// <summary>
    /// 2026-12-09 塊F（カメラを向く板と風の計算を、GPU の側へ移せるかの調査）の試作。試験用のシーン BoardGpu_Town だけで使う。標準には入れない。
    /// 同じオブジェクトの PixelBillboards（毎フレーム CPU で頂点を作り直して送る）の代わりに、板の並びを1度だけメッシュにし、
    /// 板の向き・奥行きのふくらみ・風の揺れを、頂点の側（シェーダー PixelCity/BoardGpuLit。2026-12-10 に PixelCity/Test/BoardGpuLit から名前を変えた。BoardGpu.hlsl）で計算する。
    /// - 板ごとの値（基準点、大きさ、格子の位置、しなりの効き方、組の位置と遅れ、位相）は頂点に持たせる。メッシュは毎フレーム送り直さない。
    /// - 子「板（GPU）」の MeshRenderer で描く（カメラごとの見えるかどうかは、Unity のカリング）。
    /// - 影を落とす見えない芯（groupFollowers）は、PixelBillboards と同じ式で、CPU で動かす（数が少ないため）。
    /// - 切り替え：BoardGpuSwitch（9キー、起動の引数 -boardGpu on/off）。切ると PixelBillboards に戻る。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class PixelBillboardsGpu : MonoBehaviour
    {
        [Tooltip("元の素材ごとの、試作のシェーダーの素材（同じ順番）。エディタの BoardGpuBuilder が作る")] public Material[] gpuMaterials = new Material[0];
        [Tooltip("草の風のシェーダーの素材だったか（同じ順番。その揺れも頂点の側で計算する）")] public bool[] sgWind = new bool[0];
        [Tooltip("草の風のシェーダーの、揺れの大きさ（ドット）・ドット数・速さ（同じ順番）")] public Vector3[] sgWindParams = new Vector3[0];

        public static readonly List<PixelBillboardsGpu> All = new List<PixelBillboardsGpu>();
        public static bool On { get; private set; } = true;

        PixelBillboards _src;
        GameObject _child; MeshRenderer _mr; Mesh _mesh;
        float[] _groupBend = new float[0];
        bool _followersMoved;

        public int VertexCount => _mesh != null ? _mesh.vertexCount : 0;

        void OnEnable()
        {
            _src = GetComponent<PixelBillboards>();
            All.Add(this);
            BoardGpuCamera.Ensure();
            Apply();
        }

        void OnDisable()
        {
            All.Remove(this);
            if (_src != null) _src.enabled = true;
            if (_child != null) { if (Application.isPlaying) Destroy(_child); else DestroyImmediate(_child); _child = null; }
            if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); _mesh = null; }
        }

        public static void SetOn(bool on)
        {
            On = on;
            foreach (var g in All) if (g != null) g.Apply();
        }

        void Apply()
        {
            if (_src == null) return;
            if (On && gpuMaterials.Length == _src.materials.Length)
            {
                if (_mesh == null) Build();
                _src.enabled = false;
                if (_src.drawWithRenderer) { var r = _src.GetComponent<MeshRenderer>(); if (r != null) r.enabled = false; }
                if (_child != null) _child.SetActive(true);
            }
            else
            {
                if (_child != null) _child.SetActive(false);
                if (_src.drawWithRenderer) { var r = _src.GetComponent<MeshRenderer>(); if (r != null) r.enabled = true; }
                _src.enabled = true;
                ResetFollowers();
            }
        }

        /// <summary>板の並びを1度だけメッシュにする（PixelBillboards.BuildFull と同じ並び）。</summary>
        void Build()
        {
            var s = _src;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uv0 = new List<Vector2>();
            var b1 = new List<Vector4>(); var b2 = new List<Vector4>(); var b3 = new List<Vector4>(); var b4 = new List<Vector4>(); var b5 = new List<Vector4>();
            int matCount = s.materials.Length;
            var tris = new List<int>[matCount]; for (int m = 0; m < matCount; m++) tris[m] = new List<int>();
            bool bulge = s.depthBulge > 0f;
            int g = bulge ? Mathf.Max(1, s.grid) : 1;
            float dpu = s.dotsPerUnit;
            bool windAny = s.windSwayDots > 0f || s.windGroupDots > 0f || s.windAmplitudeDots > 0f;
            float maxCard = 0f;
            for (int c = 0; c < s.cards.Count; c++)
            {
                var card = s.cards[c];
                int m = Mathf.Clamp(card.material, 0, matCount - 1);
                bool hasGroup = card.group >= 0 && card.group < s.groupAnchors.Count;
                Vector3 anchor = hasGroup ? transform.TransformPoint(s.groupAnchors[card.group]) : Vector3.zero;
                float delay = hasGroup ? (card.group < s.groupDelays.Count ? s.groupDelays[card.group] : 0f) : -1f;
                var w2 = windAny ? new Vector4(s.windSwayDots * card.sway / dpu, hasGroup ? s.windGroupDots / dpu : 0f, s.windAmplitudeDots / dpu, card.phase) : Vector4.zero;
                var w3 = new Vector4(anchor.x, anchor.z, delay, s.windFrequency);
                float hw = card.size.x * 0.5f, h = card.size.y;
                maxCard = Mathf.Max(maxCard, Mathf.Max(card.size.x, card.size.y));
                float bulgeRadius = bulge ? s.depthBulge * Mathf.Min(card.size.x, card.size.y) * 0.5f : 0f;
                var w4 = new Vector4(bulgeRadius, s.facing == PixelBillboards.FacingMode.VerticalAxis ? 1f : 0f, s.pivot == PixelBillboards.PivotMode.Bottom ? 1f : 0f, 0f);
                var w5 = m < sgWind.Length && sgWind[m] && m < sgWindParams.Length ? new Vector4(sgWindParams[m].x / Mathf.Max(sgWindParams[m].y, 1f), sgWindParams[m].z, 0f, 0f) : Vector4.zero;
                int start = verts.Count;
                for (int iy = 0; iy <= g; iy++)
                {
                    float fy = (float)iy / g;
                    for (int ix = 0; ix <= g; ix++)
                    {
                        float fx = (float)ix / g;
                        verts.Add(card.position); norms.Add(card.normal);
                        uv0.Add(new Vector2(Mathf.Lerp(card.uvRect.x, card.uvRect.z, fx), Mathf.Lerp(card.uvRect.y, card.uvRect.w, fy)));
                        b1.Add(new Vector4(fx * 2f - 1f, fy * 2f - 1f, hw, h)); b2.Add(w2); b3.Add(w3); b4.Add(w4); b5.Add(w5);
                    }
                }
                int row = g + 1; var t = tris[m];
                for (int iy = 0; iy < g; iy++)
                    for (int ix = 0; ix < g; ix++)
                    {
                        int i0 = start + iy * row + ix, i1 = i0 + 1, i2 = i0 + row, i3 = i2 + 1;
                        t.Add(i0); t.Add(i2); t.Add(i3); t.Add(i0); t.Add(i3); t.Add(i1);
                    }
            }
            _mesh = new Mesh { name = name + "_BoardGpu", hideFlags = HideFlags.HideAndDontSave };
            _mesh.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetVertices(verts); _mesh.SetNormals(norms); _mesh.SetUVs(0, uv0);
            _mesh.SetUVs(1, b1); _mesh.SetUVs(2, b2); _mesh.SetUVs(3, b3); _mesh.SetUVs(4, b4); _mesh.SetUVs(5, b5);
            _mesh.subMeshCount = matCount;
            for (int m = 0; m < matCount; m++) _mesh.SetTriangles(tris[m], m, false);
            // 頂点が届きうる範囲：板の範囲に、板の大きさ・ふくらみ・風の揺れの分を足す（ゆとりを持たせる）
            var bnd = s.localBounds;
            float windReach = (s.windSwayDots + s.windGroupDots * 2f + s.windAmplitudeDots) / dpu * 3f;
            float sgReach = 0f; for (int m = 0; m < sgWindParams.Length && m < sgWind.Length; m++) if (sgWind[m]) sgReach = Mathf.Max(sgReach, sgWindParams[m].x / Mathf.Max(sgWindParams[m].y, 1f) * 3f);
            bnd.Expand(maxCard * 2f + windReach * 2f + sgReach * 2f);
            _mesh.bounds = bnd;
            _mesh.UploadMeshData(true); // CPU 側の写しを捨てる（もう書き換えない）

            _child = new GameObject("板（GPU）") { hideFlags = HideFlags.DontSave };
            _child.transform.SetParent(transform, false);
            _child.layer = gameObject.layer;
            _child.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _mr = _child.AddComponent<MeshRenderer>();
            _mr.sharedMaterials = gpuMaterials;
            _mr.shadowCastingMode = s.castShadows;
            _mr.receiveShadows = s.receiveShadows;
            _mr.lightProbeUsage = LightProbeUsage.Off;
            _mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }

        /// <summary>カメラごと（カリングの前）：小さく映るなら描かない（PixelBillboards の hideBelowPixelsPerUnit と同じ）。</summary>
        public void BeforeCamera(Camera cam)
        {
            if (_mr == null || _src == null || !On) return;
            if (_src.hideBelowPixelsPerUnit <= 0f) { _mr.forceRenderingOff = false; return; }
            var center = transform.TransformPoint(_src.localBounds.center);
            float ppu;
            if (cam.orthographic) ppu = 720f / (2f * cam.orthographicSize);
            else { float d = Vector3.Dot(center - cam.transform.position, cam.transform.forward); ppu = d <= 0.01f ? float.MaxValue : 720f / (2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)); }
            _mr.forceRenderingOff = ppu < _src.hideBelowPixelsPerUnit;
        }

        // 影を落とす見えない芯：PixelBillboards.LateUpdate と同じ式
        void LateUpdate()
        {
            if (!On || _src == null || !Application.isPlaying || _src.groupFollowers.Count == 0) return;
            if (!PixelWind.TryGet(out var wind) || wind.Strength <= 0f) { ResetFollowers(); return; }
            float tree = wind.Bend(transform.position);
            if (_groupBend.Length != _src.groupAnchors.Count) _groupBend = new float[_src.groupAnchors.Count];
            for (int gi = 0; gi < _src.groupAnchors.Count; gi++) _groupBend[gi] = wind.Bend(transform.TransformPoint(_src.groupAnchors[gi]), gi < _src.groupDelays.Count ? _src.groupDelays[gi] : 0f);
            for (int i = 0; i < _src.groupFollowers.Count; i++)
            {
                var f = _src.groupFollowers[i]; if (f == null) continue;
                int gr = i < _src.followerGroups.Count ? _src.followerGroups[i] : -1;
                float sway = i < _src.followerSway.Count ? _src.followerSway[i] : 1f;
                float dots = _src.windSwayDots * sway * tree; if (gr >= 0 && gr < _groupBend.Length) dots += _src.windGroupDots * _groupBend[gr];
                float meters = dots / _src.dotsPerUnit * wind.Strength;
                Vector3 dirParent = f.parent != null ? f.parent.InverseTransformDirection(wind.Direction) : wind.Direction;
                f.localPosition = dirParent * meters;
            }
            _followersMoved = true;
        }

        void ResetFollowers()
        {
            if (!_followersMoved || _src == null) return;
            foreach (var f in _src.groupFollowers) if (f != null) f.localPosition = Vector3.zero;
            _followersMoved = false;
        }
    }

    /// <summary>カメラの向きを、カメラごとにシェーダーへ渡す（URP がカメラを1台描く直前）。</summary>
    public static class BoardGpuCamera
    {
        static bool _hooked;
        static readonly int PosId = Shader.PropertyToID("_BoardCamPosWS"), RightId = Shader.PropertyToID("_BoardCamRightWS"), UpId = Shader.PropertyToID("_BoardCamUpWS"), FwdId = Shader.PropertyToID("_BoardCamFwdWS");

        public static void Ensure()
        {
            if (_hooked) return;
            RenderPipelineManager.beginCameraRendering += OnBegin; _hooked = true;
        }

        static void OnBegin(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            var t = cam.transform;
            Shader.SetGlobalVector(PosId, new Vector4(t.position.x, t.position.y, t.position.z, cam.orthographic ? 1f : 0f));
            Shader.SetGlobalVector(RightId, t.right); Shader.SetGlobalVector(UpId, t.up); Shader.SetGlobalVector(FwdId, t.forward);
            for (int i = 0; i < PixelBillboardsGpu.All.Count; i++) { var g = PixelBillboardsGpu.All[i]; if (g != null) g.BeforeCamera(cam); }
        }
    }

}
