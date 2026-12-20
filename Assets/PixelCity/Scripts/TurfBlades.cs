using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その5b 芝に、風で揺れる草の板）：競技場の芝の上の、低い草の板（試し）。
    /// - 板の並びは、決まった種（seed）から、ここで作る（シーンには、作り方の数だけを保存する。メッシュは保存しない）。同じ数なら、いつも同じ並び。
    /// - 置き方：芝の長方形（area）の中を、0.5m の升でずらした点で見て、かたまりの濃さ（刈り目の向き＝南北に長い、ゆっくり変わる模様）が高い所に、束（2〜5枚）を置く。
    ///   束ごとの数 u が density より小さい束だけを出す（数を変えても、残る束の位置は変わらない）。避ける所（物の足もとの長方形・人物のまわりの円）と、芝の縁から margin の内には置かない。
    /// - 板は、縦の軸のまわりにだけカメラを向く（頂点で計算。シェーダー SG_PixelTurfBlade）。揺れも頂点で計算（SG_PixelWindLit と同じ式）。
    /// - 描き方：区画（chunks）ごとに 1つの MeshRenderer（子。保存しない）。カメラごとに、区画のいちばん近い所で 1m が hidePpm 画素より小さく映るなら、その区画は描かない。
    /// - 2026-12-20（その6 A）：混ぜる。同じ種・同じ数の 2つの物（低い板・やや高い板）が、束を mixPart（0・1）で分け合う（MixValue。かたまりの模様＋束ごとの乱数）。合わせた束は、分けない 1つの物と同じ。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TurfBlades : MonoBehaviour
    {
        public Material material;
        [Header("置く所（マス）")]
        public Rect area;
        [Tooltip("芝の縁から、根元を置かない幅（マス）")] public float margin = 0.0375f;
        [Tooltip("根元の高さ（芝の面。マス）")] public float rootY;
        [Tooltip("置かない長方形（物の足もと。マス）")] public Rect[] avoidRects = new Rect[0];
        [Tooltip("置かない円（x, z, 半径。マス。人物の足もと・目線の位置）")] public Vector3[] avoidCircles = new Vector3[0];
        [Header("数")]
        public int seed = 20261220;
        [Tooltip("升の大きさ（マス）")] public float cell = 0.125f;
        [Tooltip("出す束の割合（0〜1）")] [Range(0f, 1f)] public float density = 0.5f;
        [Tooltip("束の半径（マス）")] public float bundleRadius = 0.03f;
        [Tooltip("かたまりの模様の大きさ（m。x＝東西、y＝南北）")] public Vector2 clumpScaleM = new Vector2(3f, 7f);
        [Tooltip("かたまりの濃さの境（模様の値 0〜1。この間で 0 → 1）")] public Vector2 clumpEdge = new Vector2(0.42f, 0.72f);
        [Header("混ぜる（2026-12-20 その6 A）")]
        [Tooltip("−1：束をぜんぶ出す。0・1：同じ種の束を 2つに分けた、どちらの側を出すか（同じ種・同じ数の 2つの物で、低い板と、やや高い板を混ぜる）")] public int mixPart = -1;
        [Tooltip("1 の側に入る割合の目安（0〜1）")] [Range(0f, 1f)] public float mixShare = 0.5f;
        [Tooltip("分ける模様の大きさ（m。x＝東西、y＝南北）。かたまりごとに、どちらかへ寄る")] public Vector2 mixScaleM = new Vector2(3f, 7f);
        [Tooltip("分ける値のうち、模様の重み（残りは束ごとの乱数）")] [Range(0f, 1f)] public float mixPatternWeight = 0.6f;
        [Header("板")]
        [Tooltip("板の大きさ（マス。幅・高さ）")] public Vector2 size = new Vector2(0.0625f, 0.02734375f);
        [Tooltip("絵の中の 1つ目の板の UV（u0, v0, 幅, 高さ）。2つ目からは右へ並ぶ")] public Vector4 sheetCell = new Vector4(0f, 0f, 0.25f, 7f / 32f);
        public int variants = 4;
        [Header("芝（下の地面）と合わせる数")]
        [Tooltip("芝の絵の UV ＝ 世界の (x, z) × (x, y) ＋ (z, w)")] public Vector4 turfUV = new Vector4(4f / 3f, 4f / 3f, 0f, 0f);
        [Tooltip("刈り目の縞の、西の端の x（マス）と幅（マス）。偶数番目が明るい帯（+1）")] public Vector2 stripe = new Vector2(0f, 1f);
        [Header("描き方")]
        public Vector2Int chunks = new Vector2Int(2, 2);
        [Tooltip("区画のいちばん近い所で、1m がこの画素より小さく映るカメラでは、その区画を描かない（シェーダーの消える境と同じ）")] public float hidePpm = 24f;

        public struct Blade { public Vector3 p; public int variant; public bool mirror; public float rank, sign; }

        public int Count { get; private set; }
        readonly List<MeshRenderer> _rs = new List<MeshRenderer>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        readonly List<Bounds> _bounds = new List<Bounds>();
        int _builtHash;
        static readonly List<TurfBlades> All = new List<TurfBlades>();
        static bool _hooked;

        void OnEnable()
        {
            All.Add(this);
            if (!_hooked) { RenderPipelineManager.beginCameraRendering += OnBeginCamera; _hooked = true; }
            if (_rs.Count == 0 || _builtHash != ParamHash()) Rebuild();
        }

        /// <summary>前に作った区画（保存しない子）が残っていたら消す（コードの読み直しのあとは、覚えていた一覧が消えるため）。</summary>
        void RemoveStrayChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject; if ((c.hideFlags & HideFlags.DontSave) == 0 || !c.name.StartsWith(ChunkPrefix)) continue;
                var mf = c.GetComponent<MeshFilter>(); var m = mf != null ? mf.sharedMesh : null;
                if (Application.isPlaying) { Destroy(c); if (m != null) Destroy(m); } else { DestroyImmediate(c); if (m != null) DestroyImmediate(m); }
            }
        }
        const string ChunkPrefix = "芝の板の区画 ";

        void OnDisable() { All.Remove(this); }

        void OnDestroy() { Clear(); }

        int ParamHash()
        {
            unchecked
            {
                int h = seed; h = h * 31 + density.GetHashCode(); h = h * 31 + area.GetHashCode(); h = h * 31 + margin.GetHashCode(); h = h * 31 + rootY.GetHashCode();
                h = h * 31 + cell.GetHashCode(); h = h * 31 + size.GetHashCode(); h = h * 31 + sheetCell.GetHashCode(); h = h * 31 + chunks.GetHashCode(); h = h * 31 + (material != null ? material.GetInstanceID() : 0);
                h = h * 31 + bundleRadius.GetHashCode(); h = h * 31 + clumpScaleM.GetHashCode(); h = h * 31 + clumpEdge.GetHashCode(); h = h * 31 + turfUV.GetHashCode(); h = h * 31 + stripe.GetHashCode();
                h = h * 31 + mixPart; h = h * 31 + mixShare.GetHashCode(); h = h * 31 + mixScaleM.GetHashCode(); h = h * 31 + mixPatternWeight.GetHashCode();
                foreach (var r in avoidRects) h = h * 31 + r.GetHashCode(); foreach (var c in avoidCircles) h = h * 31 + c.GetHashCode();
                return h;
            }
        }

        void Clear()
        {
            foreach (var r in _rs) if (r != null) { if (Application.isPlaying) Destroy(r.gameObject); else DestroyImmediate(r.gameObject); }
            foreach (var m in _meshes) if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
            _rs.Clear(); _meshes.Clear(); _bounds.Clear(); Count = 0;
        }

        // ================= 並び =================
        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static float ValueNoise(float x, float y, int s)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy, s), b = Hash(ix + 1, iy, s), c = Hash(ix, iy + 1, s), d = Hash(ix + 1, iy + 1, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        /// <summary>かたまりの濃さ（0〜1）。x・z はマス。</summary>
        public float Clump(float x, float z)
        {
            float mx = x * 4f, mz = z * 4f;
            float v = 0.75f * ValueNoise(mx / clumpScaleM.x, mz / clumpScaleM.y, seed) + 0.25f * ValueNoise(mx / (clumpScaleM.x * 0.4f), mz / (clumpScaleM.y * 0.3f), seed + 7);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(clumpEdge.x, clumpEdge.y, v));
        }

        /// <summary>根元を置けない理由（null なら置ける）。点検も同じ式を使う。</summary>
        public string Forbidden(Vector2 q)
        {
            if (q.x < area.xMin + margin || q.x > area.xMax - margin || q.y < area.yMin + margin || q.y > area.yMax - margin) return "芝の縁";
            foreach (var r in avoidRects) if (r.Contains(q)) return "物の足もと";
            foreach (var c in avoidCircles) if ((q - new Vector2(c.x, c.y)).sqrMagnitude < c.z * c.z) return "人物・目線のまわり";
            return null;
        }

        /// <summary>束を 2つに分ける値（0〜1）。かたまりの模様（mixScaleM）と、升ごとの乱数を混ぜる。この値が mixShare より小さい束が 1 の側。乱数の列は使わない（並びは変わらない）。</summary>
        public float MixValue(int ix, int iz, float x, float z)
        {
            float pat = ValueNoise(x * 4f / Mathf.Max(mixScaleM.x, 1e-3f), z * 4f / Mathf.Max(mixScaleM.y, 1e-3f), seed + 101);
            return mixPatternWeight * pat + (1f - mixPatternWeight) * Hash(ix, iz, seed + 202);
        }

        public float StripeSign(float x) =>(Mathf.FloorToInt((x - stripe.x) / Mathf.Max(stripe.y, 1e-4f)) & 1) == 0 ? 1f : -1f;

        /// <summary>板の並び（決まった種から。同じ数なら同じ）。</summary>
        public List<Blade> Generate()
        {
            var list = new List<Blade>();
            var rng = new System.Random(seed);
            int nx = Mathf.CeilToInt(area.width / cell), nz = Mathf.CeilToInt(area.height / cell);
            if (nx <= 0 || nz <= 0 || nx * nz > 4000000) return list; // 数の上限（400万升）
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    // 升ごとに、使う・使わないにかかわらず同じ数の乱数を引く（density を変えても、ほかの束の位置が変わらない）
                    float jx = (float)rng.NextDouble(), jz = (float)rng.NextDouble(), acc = (float)rng.NextDouble(), keep = (float)rng.NextDouble(); int n = 2 + rng.Next(4);
                    float cx = area.xMin + (ix + jx) * cell, cz = area.yMin + (iz + jz) * cell;
                    bool on = acc < Clump(cx, cz) && keep < density;
                    if (on && mixPart >= 0) on = (MixValue(ix, iz, cx, cz) < mixShare ? 1 : 0) == mixPart;
                    for (int b = 0; b < 5; b++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f, rr = Mathf.Sqrt((float)rng.NextDouble()) * bundleRadius; int v = rng.Next(Mathf.Max(1, variants)); bool mir = rng.Next(2) == 1; float rk = (float)rng.NextDouble();
                        if (!on || b >= n) continue;
                        var q = new Vector2(cx + Mathf.Cos(a) * rr, cz + Mathf.Sin(a) * rr);
                        if (Forbidden(q) != null) continue;
                        list.Add(new Blade { p = new Vector3(q.x, rootY, q.y), variant = v, mirror = mir, rank = rk, sign = StripeSign(q.x) });
                    }
                }
            return list;
        }

        // ================= メッシュ =================
        public void Rebuild()
        {
            Clear(); RemoveStrayChildren();
            if (material == null) return;
            var blades = Generate(); Count = blades.Count;
            int cxN = Mathf.Max(1, chunks.x), czN = Mathf.Max(1, chunks.y);
            var groups = new List<Blade>[cxN * czN]; for (int i = 0; i < groups.Length; i++) groups[i] = new List<Blade>();
            foreach (var b in blades)
            {
                int gx = Mathf.Clamp(Mathf.FloorToInt((b.p.x - area.xMin) / area.width * cxN), 0, cxN - 1), gz = Mathf.Clamp(Mathf.FloorToInt((b.p.z - area.yMin) / area.height * czN), 0, czN - 1);
                groups[gz * cxN + gx].Add(b);
            }
            float hw = size.x * 0.5f, h = size.y;
            for (int gi = 0; gi < groups.Length; gi++)
            {
                var g = groups[gi]; if (g.Count == 0) continue;
                int nv = g.Count * 4;
                var pos = new Vector3[nv]; var nrm = new Vector3[nv]; var uv0 = new Vector2[nv]; var uv1 = new Vector4[nv]; var uv2 = new Vector4[nv]; var uv3 = new Vector4[nv];
                var tri = new int[g.Count * 6];
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int i = 0; i < g.Count; i++)
                {
                    var b = g[i]; float u0 = sheetCell.x + b.variant * sheetCell.z, u1 = u0 + sheetCell.z, v0 = sheetCell.y, v1 = v0 + sheetCell.w; if (b.mirror) (u0, u1) = (u1, u0);
                    var turf = new Vector4(b.p.x * turfUV.x + turfUV.z, b.p.z * turfUV.y + turfUV.w, b.sign, 0f);
                    var root = new Vector4(b.p.x, b.p.y, b.p.z, b.rank);
                    for (int k = 0; k < 4; k++)
                    {
                        int sx = (k & 1) == 0 ? -1 : 1, sy = (k & 2) == 0 ? -1 : 1, vi = i * 4 + k;
                        pos[vi] = b.p; nrm[vi] = Vector3.up;
                        uv0[vi] = new Vector2(sx < 0 ? u0 : u1, sy < 0 ? v0 : v1);
                        uv1[vi] = new Vector4(sx, sy, hw, h); uv2[vi] = turf; uv3[vi] = root;
                    }
                    int i0 = i * 4, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3; int t = i * 6;
                    tri[t] = i0; tri[t + 1] = i2; tri[t + 2] = i3; tri[t + 3] = i0; tri[t + 4] = i3; tri[t + 5] = i1;
                    min = Vector3.Min(min, b.p); max = Vector3.Max(max, b.p);
                }
                var mesh = new Mesh { name = $"{name}_{gi}", hideFlags = HideFlags.HideAndDontSave };
                mesh.indexFormat = nv > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetUVs(2, uv2); mesh.SetUVs(3, uv3);
                mesh.SetTriangles(tri, 0, false);
                float reach = hw + 0.02f; // 板の幅の半分と揺れ（ゆとり）
                var bnd = new Bounds((min + max) * 0.5f, max - min); bnd.Expand(new Vector3(reach * 2f, 0f, reach * 2f)); bnd.max = new Vector3(bnd.max.x, bnd.max.y + h + 0.02f, bnd.max.z);
                mesh.bounds = bnd;
                mesh.UploadMeshData(true);
                var go = new GameObject(ChunkPrefix + gi) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false); go.layer = gameObject.layer;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // 頂点は世界の座標（親の大きさは 1 の前提。作る処理が確かめる）
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = material;
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
                _rs.Add(mr); _meshes.Add(mesh); _bounds.Add(bnd);
            }
            _builtHash = ParamHash();
        }

        public int RendererCount => _rs.Count;
        public int VisibleRenderers { get { int n = 0; foreach (var r in _rs) if (r != null && !r.forceRenderingOff) n++; return n; } }

        // ================= カメラごとに、遠い区画を描かない =================
        static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            var cp = cam.transform.position; var fwd = cam.transform.forward;
            float k = cam.orthographic ? 0f : cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            for (int t = 0; t < All.Count; t++)
            {
                var tb = All[t]; if (tb == null) continue;
                for (int i = 0; i < tb._rs.Count; i++)
                {
                    var r = tb._rs[i]; if (r == null) continue;
                    float ppm;
                    if (cam.orthographic) ppm = cam.pixelHeight / (2f * Mathf.Max(cam.orthographicSize, 1e-4f)) * 0.25f;
                    else
                    {
                        // 区画の箱の 8つの角の、カメラの向きの奥行きのいちばん小さい値（箱の中のいちばん近い奥行き）
                        var b = tb._bounds[i]; float d = float.MaxValue;
                        for (int c = 0; c < 8; c++) { var q = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z); d = Mathf.Min(d, Vector3.Dot(q - cp, fwd)); }
                        ppm = k / Mathf.Max(d, 0.01f) * 0.25f;
                    }
                    bool off = ppm < tb.hidePpm;
                    if (r.forceRenderingOff != off) r.forceRenderingOff = off;
                }
            }
        }
    }
}
