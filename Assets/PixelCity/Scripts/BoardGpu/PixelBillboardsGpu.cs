using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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

        [Tooltip("2026-12-11（海辺の町を軽くする）：板が画面で小さく映るとき（1マスあたりの画素がこれより少ない）は、ふくらみの格子のない形（板1枚＝三角形2つ）で描く。" +
                 "ふくらみは頂点を目に向かって前へ出すだけで、画面の上の位置と陰影は変えない（奥行きだけ）。0 なら使わない（前と同じ）")]
        public float lowBelowPixelsPerUnit = 0f;

        public static readonly List<PixelBillboardsGpu> All = new List<PixelBillboardsGpu>();
        public static bool On { get; private set; } = true;

        PixelBillboards _src;
        GameObject _child; MeshRenderer _mr; Mesh _mesh;
        GameObject _childLow; MeshRenderer _mrLow; Mesh _meshLow; // 遠く用（ふくらみの格子なし）。lowBelowPixelsPerUnit が 0 なら作らない
        float[] _groupBend = new float[0];
        bool _followersMoved;

        public int VertexCount => _mesh != null ? _mesh.vertexCount : 0;

        void OnEnable()
        {
            _src = GetComponent<PixelBillboards>();
            All.Add(this);
            BoardGpuCamera.Ensure();
            Apply();
            if (Application.isPlaying && _src != null && _src.groupFollowers.Count > 0) BoardFollowerRunner.Add(this); // 2026-12-11 軽くする：芯はまとめて動かす
        }

        void OnDisable()
        {
            All.Remove(this);
            BoardFollowerRunner.Remove(this);
            if (_src != null) _src.enabled = true;
            if (_child != null) { if (Application.isPlaying) Destroy(_child); else DestroyImmediate(_child); _child = null; }
            if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); _mesh = null; }
            if (_childLow != null) { if (Application.isPlaying) Destroy(_childLow); else DestroyImmediate(_childLow); _childLow = null; }
            if (_meshLow != null) { if (Application.isPlaying) Destroy(_meshLow); else DestroyImmediate(_meshLow); _meshLow = null; }
            _mrLow = null;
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
                if (_childLow != null) _childLow.SetActive(true);
            }
            else
            {
                if (_child != null) _child.SetActive(false);
                if (_childLow != null) _childLow.SetActive(false);
                if (_src.drawWithRenderer) { var r = _src.GetComponent<MeshRenderer>(); if (r != null) r.enabled = true; }
                _src.enabled = true;
                ResetFollowers();
            }
        }

        /// <summary>板の並びを1度だけメッシュにする（PixelBillboards.BuildFull と同じ並び）。</summary>
        void Build()
        {
            var s = _src;
            bool bulge = s.depthBulge > 0f;
            int g = bulge ? Mathf.Max(1, s.grid) : 1;
            _mesh = BuildMesh(g, "_BoardGpu");
            _child = MakeChild("板（GPU）", _mesh, out _mr); _offKnown = false;
            // 2026-12-11 軽くする：遠く用（格子なし。四隅はふくらみが 0 なので、画面の上の板の形と色は同じ。奥行きだけ平ら）
            if (lowBelowPixelsPerUnit > 0f && g > 1)
            {
                _meshLow = BuildMesh(1, "_BoardGpuLow");
                _childLow = MakeChild("板（GPU。遠く用）", _meshLow, out _mrLow); _lowOffKnown = false;
            }
        }

        GameObject MakeChild(string childName, Mesh mesh, out MeshRenderer mr)
        {
            var s = _src;
            var child = new GameObject(childName) { hideFlags = HideFlags.DontSave };
            child.transform.SetParent(transform, false);
            child.layer = gameObject.layer;
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            mr = child.AddComponent<MeshRenderer>();
            mr.sharedMaterials = gpuMaterials;
            mr.shadowCastingMode = s.castShadows;
            mr.receiveShadows = s.receiveShadows;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return child;
        }

        Mesh BuildMesh(int g, string suffix)
        {
            var s = _src;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uv0 = new List<Vector2>();
            var b1 = new List<Vector4>(); var b2 = new List<Vector4>(); var b3 = new List<Vector4>(); var b4 = new List<Vector4>(); var b5 = new List<Vector4>();
            int matCount = s.materials.Length;
            var tris = new List<int>[matCount]; for (int m = 0; m < matCount; m++) tris[m] = new List<int>();
            bool bulge = s.depthBulge > 0f;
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
            var mesh = new Mesh { name = name + suffix, hideFlags = HideFlags.HideAndDontSave };
            mesh.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, b1); mesh.SetUVs(2, b2); mesh.SetUVs(3, b3); mesh.SetUVs(4, b4); mesh.SetUVs(5, b5);
            mesh.subMeshCount = matCount;
            for (int m = 0; m < matCount; m++) mesh.SetTriangles(tris[m], m, false);
            // 頂点が届きうる範囲：板の範囲に、板の大きさ・ふくらみ・風の揺れの分を足す（ゆとりを持たせる）
            var bnd = s.localBounds;
            float windReach = (s.windSwayDots + s.windGroupDots * 2f + s.windAmplitudeDots) / dpu * 3f;
            float sgReach = 0f; for (int m = 0; m < sgWindParams.Length && m < sgWind.Length; m++) if (sgWind[m]) sgReach = Mathf.Max(sgReach, sgWindParams[m].x / Mathf.Max(sgWindParams[m].y, 1f) * 3f);
            bnd.Expand(maxCard * 2f + windReach * 2f + sgReach * 2f);
            mesh.bounds = bnd;
            mesh.UploadMeshData(true); // CPU 側の写しを捨てる（もう書き換えない）
            return mesh;
        }

        /// <summary>カメラ1台の値（2026-12-11 軽くする：板ごとに、カメラの位置・向き・画角を読み直さない。式と答えは前と同じ）。</summary>
        public struct CamInfo
        {
            public bool ortho; public float orthoSize, tanHalf; public Vector3 pos, fwd;
            public static CamInfo Of(Camera cam)
            {
                var t = cam.transform;
                return new CamInfo { ortho = cam.orthographic, orthoSize = cam.orthographicSize, pos = t.position, fwd = t.forward, tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) };
            }
        }

        /// <summary>カメラごと（カリングの前）：小さく映るなら描かない（PixelBillboards の hideBelowPixelsPerUnit と同じ）。</summary>
        public void BeforeCamera(Camera cam) => BeforeCamera(CamInfo.Of(cam));

        public void BeforeCamera(in CamInfo c)
        {
            if (_mr == null || _src == null || !On) return;
            bool hide = _src.hideBelowPixelsPerUnit > 0f;
            if (!hide && _mrLow == null) { SetRenderingOff(false); return; }
            var center = transform.TransformPoint(_src.localBounds.center);
            float ppu;
            if (c.ortho) ppu = 720f / (2f * c.orthoSize);
            else { float d = Vector3.Dot(center - c.pos, c.fwd); ppu = d <= 0.01f ? float.MaxValue : 720f / (2f * d * c.tanHalf); }
            bool off = hide && ppu < _src.hideBelowPixelsPerUnit;
            if (_mrLow == null) { SetRenderingOff(off); return; }
            bool low = !off && ppu < lowBelowPixelsPerUnit; // 2026-12-11 軽くする：小さく映るときは、遠く用の形で描く
            SetRenderingOff(off || low); SetLowOff(off || !low);
        }

        // 2026-12-11 軽くする：forceRenderingOff は、値が変わるときだけ書く（毎フレーム・カメラごとに同じ値を書いていた）
        bool _offKnown, _off, _lowOffKnown, _lowOff;
        void SetRenderingOff(bool v)
        {
            if (_offKnown && _off == v) return;
            _mr.forceRenderingOff = v; _off = v; _offKnown = true;
        }
        void SetLowOff(bool v)
        {
            if (_lowOffKnown && _lowOff == v) return;
            _mrLow.forceRenderingOff = v; _lowOff = v; _lowOffKnown = true;
        }

        // 2026-12-11 軽くする：芯の計算に使う、動かない値（木の位置、組の中心の位置、風の向きの親の座標での向き）を覚える。
        // 木（このオブジェクト）の位置・回転・大きさか、風の向きが変わったときだけ、計算し直す（式と答えは前と同じ）。
        bool _cacheOk; Matrix4x4 _cacheM; Vector3 _cacheDir, _cachePos;
        Vector3[] _cacheAnchors = new Vector3[0], _cacheDirParent = new Vector3[0];

        /// <summary>影を落とす見えない芯（BoardFollowerRunner が、まとめて書き込む）。</summary>
        internal List<Transform> Followers => _src != null ? _src.groupFollowers : null;

        // 影を落とす見えない芯：PixelBillboards.LateUpdate と同じ式。
        // 2026-12-11 軽くする：前は、この中で芯の Transform に1つずつ書いていた（LateUpdate）。今は、位置を outPos に入れ、
        // BoardFollowerRunner が、すべての木の芯を、まとめて書く。idx は、芯の番号（null でない物）の並び。
        internal void ComputeFollowers(PixelWind wind, Vector3 dir, float strength, List<int> idx, Vector3[] outPos, int offset)
        {
            if (!On || _src == null || _src.groupFollowers.Count == 0) return;
            var m = transform.localToWorldMatrix;
            int na = _src.groupAnchors.Count, nf = _src.groupFollowers.Count;
            if (!_cacheOk || !m.Equals(_cacheM) || !dir.Equals(_cacheDir) || _cacheAnchors.Length != na || _cacheDirParent.Length != nf)
            {
                _cachePos = transform.position;
                if (_cacheAnchors.Length != na) _cacheAnchors = new Vector3[na];
                for (int gi = 0; gi < na; gi++) _cacheAnchors[gi] = transform.TransformPoint(_src.groupAnchors[gi]);
                if (_cacheDirParent.Length != nf) _cacheDirParent = new Vector3[nf];
                for (int i = 0; i < nf; i++) { var f = _src.groupFollowers[i]; _cacheDirParent[i] = f != null && f.parent != null ? f.parent.InverseTransformDirection(dir) : dir; }
                _cacheM = m; _cacheDir = dir; _cacheOk = true;
            }
            // 2026-12-11 軽くする：芯は影を落とすだけの物なので、影が描かれる範囲（カメラから影の距離＋ゆとり）の外の木は、動かさない。
            // 芯の位置は、その時刻だけで決まる（前のフレームに左右されない）ので、範囲に入ったフレームで、その時刻の位置になる（見え方は同じ）。
            if (!ShadowReach.Near(_cachePos)) return;
            float tree = wind.Bend(_cachePos);
            if (_groupBend.Length != na) _groupBend = new float[na];
            for (int gi = 0; gi < na; gi++) _groupBend[gi] = wind.Bend(_cacheAnchors[gi], gi < _src.groupDelays.Count ? _src.groupDelays[gi] : 0f);
            for (int k = 0; k < idx.Count; k++)
            {
                int i = idx[k]; if (i >= nf) continue;
                int gr = i < _src.followerGroups.Count ? _src.followerGroups[i] : -1;
                float sway = i < _src.followerSway.Count ? _src.followerSway[i] : 1f;
                float dots = _src.windSwayDots * sway * tree; if (gr >= 0 && gr < _groupBend.Length) dots += _src.windGroupDots * _groupBend[gr];
                float meters = dots / _src.dotsPerUnit * strength;
                outPos[offset + k] = _cacheDirParent[i] * meters;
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

    /// <summary>
    /// 2026-12-11（海辺の町を軽くする）：影を落とすだけの芯を、動かす必要があるか。有効なゲームのカメラのどれかから、
    /// 影の距離（URP の設定）＋ゆとり（Margin。木の大きさと、夕方の長い影の分）より近ければ、動かす。カメラがなければ、いつも動かす。
    /// </summary>
    public static class ShadowReach
    {
        public const float Margin = 32f; // 夕方の長い影（木の高さ 3マスで約 5マス）と、画面の隅の向き（影の段の球は、真正面の距離より広い）のゆとり
        static int s_frame = -1; static float s_r2; static bool s_all;
        static readonly List<Vector3> s_cams = new List<Vector3>();
        static Camera[] s_buf = new Camera[8];

        public static bool Near(Vector3 p)
        {
            if (s_frame != Time.frameCount) Refresh();
            if (s_all) return true;
            for (int i = 0; i < s_cams.Count; i++) if ((p - s_cams[i]).sqrMagnitude <= s_r2) return true;
            return false;
        }

        static void Refresh()
        {
            s_frame = Time.frameCount; s_cams.Clear();
            int n = Camera.allCamerasCount; if (s_buf.Length < n) s_buf = new Camera[n];
            n = Camera.GetAllCameras(s_buf);
            for (int i = 0; i < n; i++) { var c = s_buf[i]; if (c != null && c.cameraType == CameraType.Game) s_cams.Add(c.transform.position); }
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            s_all = urp == null || s_cams.Count == 0;
            float r = urp != null ? urp.shadowDistance + Margin : 0f; s_r2 = r * r;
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
            var info = PixelBillboardsGpu.CamInfo.Of(cam); // 2026-12-11 軽くする：カメラの値は1度だけ読む
            for (int i = 0; i < PixelBillboardsGpu.All.Count; i++) { var g = PixelBillboardsGpu.All[i]; if (g != null) g.BeforeCamera(in info); }
        }
    }

}
