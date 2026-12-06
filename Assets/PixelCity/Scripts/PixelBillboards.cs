using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 絵を貼った板の集まりを、カメラごとにカメラのほうへ向けて描く（2026-12-06 自然物の作り込み1）。
    /// 樹木の葉の房（全方向にカメラを向く）と、草の房（縦軸のまわりにだけカメラを向く）に使う。
    ///
    /// しくみ
    /// - 自作シェーダーは使わない。標準の URP Lit のマテリアルで描く。
    /// - URP がカメラを1台描く直前（RenderPipelineManager.beginCameraRendering。カリングの前）に、
    ///   そのカメラ用のメッシュの頂点を作り直し、Graphics.RenderMesh でそのカメラにだけ描く。
    ///   再生していないとき（編集中の Scene ビュー、Game ビュー、撮影用の一時的なカメラ）も同じように向く。
    /// - メッシュはカメラごとに1つ持つ（保存しない）。シーンとPrefabには、板の一覧（下の cards）だけが保存される。
    /// - 陰影の法線は板ごとに固定（cards の normal）。板がカメラを向いて回っても変わらない。
    /// - 板の並びは、エディタの TreeBuilder などが設定値から作る。手で編集するものではない。
    ///
    /// 奥行きのふくらみ（depthBulge）：板の頂点を、画面上の位置を変えずにカメラのほうへ寄せ、
    /// 板の奥行きを半球のようにする。重なった房どうしの前後が、カメラを回したときに一度に入れ替わらず、
    /// 境目が少しずつ動くようにするため（深度だけが変わり、絵の形と大きさは変わらない）。
    /// </summary>
    [ExecuteAlways]
    public class PixelBillboards : MonoBehaviour
    {
        public enum FacingMode
        {
            /// <summary>板の面をカメラの画面と平行にする（全方向にカメラを向く）。</summary>
            Camera,
            /// <summary>板を縦に立てたまま、縦軸のまわりにだけカメラを向く。</summary>
            VerticalAxis,
        }

        public enum PivotMode
        {
            /// <summary>板の中心が position。</summary>
            Center,
            /// <summary>板の下端の中央が position（草など、根元を地面に付ける物）。</summary>
            Bottom,
        }

        [Serializable]
        public struct Card
        {
            [Tooltip("板の基準点（このオブジェクトのローカル座標）。pivot が Center なら中心、Bottom なら下端の中央")]
            public Vector3 position;
            [Tooltip("板の幅と高さ（unit）")] public Vector2 size;
            [Tooltip("絵の範囲（UVの左下 x,y と右上 z,w）。左右反転は x と z を入れ替える")] public Vector4 uvRect;
            [Tooltip("陰影に使う法線（ローカル座標）。板が回っても変えない")] public Vector3 normal;
            [Tooltip("マテリアルの番号（materials の何番目で描くか）")] public int material;
            [Tooltip("揺れの位相（0〜1）。板ごとに揺れ方をずらす")] public float phase;
        }

        [Tooltip("板の向け方")] public FacingMode facing = FacingMode.Camera;
        [Tooltip("板の基準点")] public PivotMode pivot = PivotMode.Center;
        public List<Card> cards = new List<Card>();
        public Material[] materials = new Material[0];

        [Header("影")]
        public ShadowCastingMode castShadows = ShadowCastingMode.Off;
        public bool receiveShadows = true;

        [Header("奥行きのふくらみ")]
        [Tooltip("板の中心をカメラのほうへ寄せる量（板の幅と高さの小さいほうの半分に対する割合）。0で平らな板")]
        [Range(0f, 1.5f)] public float depthBulge;
        [Tooltip("板1枚の分割数（ふくらみを付けるときの格子。縦横とも）")]
        [Range(1, 8)] public int grid = 4;

        [Header("遠いときに描かない")]
        [Tooltip("1unitが画面の何画素より小さく映ったら描かない（0なら常に描く）。画面の高さ720画素のときの値")]
        [Min(0f)] public float hideBelowPixelsPerUnit;

        [Header("風（再生中だけ。強さは PixelWind）")]
        [Tooltip("揺れの大きさ（ドット）。PixelWind の強さ1のとき")] [Min(0f)] public float windAmplitudeDots = 1f;
        [Tooltip("揺れの速さ（往復/秒）。PixelWind の強さ1のとき")] [Min(0f)] public float windFrequency = 0.25f;
        [Tooltip("揺れを、画面のドットの格子にそろえる（1ドットずつ動く）。OFFなら滑らかに動く")]
        public bool windSnapToDots = true;
        [Tooltip("1unitあたりのドット数（揺れをドットの格子にそろえるときに使う）")] [Min(1)] public int dotsPerUnit = 128;

        [Header("範囲（カリング用。ローカル座標）")]
        public Bounds localBounds = new Bounds(Vector3.zero, Vector3.one);

        readonly Dictionary<Camera, Mesh> _meshes = new Dictionary<Camera, Mesh>();
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        List<int>[] _tris = new List<int>[0];

        /// <summary>今描いている板の枚数（確認用）。</summary>
        public int CardCount => cards.Count;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            foreach (var mesh in _meshes.Values) DestroyMesh(mesh);
            _meshes.Clear();
        }

        static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (this == null || !isActiveAndEnabled || cards.Count == 0 || materials.Length == 0) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
            // 別のシーン（Prefabの編集画面など）のカメラには描かない
            if (cam.scene.IsValid() && cam.scene != gameObject.scene) return;

            var worldBounds = TransformBounds(transform.localToWorldMatrix, localBounds);
            if (hideBelowPixelsPerUnit > 0f && PixelsPerUnit(cam, worldBounds.center) < hideBelowPixelsPerUnit) return;

            var mesh = MeshFor(cam);
            Build(cam, mesh);

            for (int m = 0; m < materials.Length; m++)
            {
                if (materials[m] == null || _tris[m].Count == 0) continue;
                var rp = new RenderParams(materials[m])
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = castShadows,
                    receiveShadows = receiveShadows,
                    worldBounds = worldBounds,
                    lightProbeUsage = LightProbeUsage.Off,
                    reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
                };
                Graphics.RenderMesh(rp, mesh, m, transform.localToWorldMatrix);
            }
        }

        Mesh MeshFor(Camera cam)
        {
            if (_meshes.TryGetValue(cam, out var mesh) && mesh != null) return mesh;
            // 撮影用の一時的なカメラが消えたあとのメッシュを片付ける
            if (_meshes.Count > 8)
            {
                var dead = new List<Camera>();
                foreach (var pair in _meshes) if (pair.Key == null) dead.Add(pair.Key);
                foreach (var c in dead) { DestroyMesh(_meshes[c]); _meshes.Remove(c); }
            }
            mesh = new Mesh { name = $"{name}_Billboards_{cam.name}", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            _meshes[cam] = mesh;
            return mesh;
        }

        /// <summary>画面の高さ720画素に換算した、点 p での1unitの画素数。</summary>
        static float PixelsPerUnit(Camera cam, Vector3 p)
        {
            if (cam.orthographic) return 720f / (2f * cam.orthographicSize);
            float d = Vector3.Dot(p - cam.transform.position, cam.transform.forward);
            if (d <= 0.01f) return float.MaxValue;
            return 720f / (2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        }

        void Build(Camera cam, Mesh mesh)
        {
            var toLocal = transform.worldToLocalMatrix;
            Vector3 eye = toLocal.MultiplyPoint3x4(cam.transform.position);
            Vector3 camRight = toLocal.MultiplyVector(cam.transform.right).normalized;
            Vector3 camUp = toLocal.MultiplyVector(cam.transform.up).normalized;
            Vector3 camForward = toLocal.MultiplyVector(cam.transform.forward).normalized;
            bool ortho = cam.orthographic;

            Vector3 right, up;
            if (facing == FacingMode.Camera)
            {
                right = camRight;
                up = camUp;
            }
            else
            {
                up = Vector3.up;
                Vector3 flat = new Vector3(camForward.x, 0f, camForward.z);
                if (flat.sqrMagnitude < 1e-6f) flat = new Vector3(camUp.x, 0f, camUp.z); // 真上から見下ろすとき
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
                flat.Normalize();
                right = Vector3.Cross(Vector3.up, flat).normalized;
            }

            // 風：再生中だけ。強さ0なら動かない
            float windAmount = 0f, time = 0f;
            Vector3 windDir = Vector3.right;
            if (Application.isPlaying && PixelWind.TryGet(out var wind) && wind.Strength > 0f)
            {
                windAmount = windAmplitudeDots / dotsPerUnit * wind.Strength;
                time = wind.Time;
                windDir = toLocal.MultiplyVector(wind.Direction).normalized;
            }

            int matCount = materials.Length;
            if (_tris.Length != matCount)
            {
                _tris = new List<int>[matCount];
                for (int m = 0; m < matCount; m++) _tris[m] = new List<int>();
            }
            for (int m = 0; m < matCount; m++) _tris[m].Clear();
            _v.Clear(); _n.Clear(); _uv.Clear();

            int g = Mathf.Max(1, grid);
            bool bulge = depthBulge > 0f;
            if (!bulge) g = 1;
            float dot = 1f / dotsPerUnit;

            for (int c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                int m = Mathf.Clamp(card.material, 0, matCount - 1);
                Vector3 p = card.position;

                if (windAmount > 0f)
                {
                    float w = WindWave(time * windFrequency + card.phase);
                    Vector3 off = windDir * (windAmount * w);
                    if (windSnapToDots)
                    {
                        // 画面のドットの格子（板の右と上の向き）にそろえる
                        float ox = Mathf.Round(Vector3.Dot(off, right) / dot) * dot;
                        float oy = Mathf.Round(Vector3.Dot(off, up) / dot) * dot;
                        off = right * ox + up * oy;
                    }
                    p += off;
                }

                float hw = card.size.x * 0.5f, h = card.size.y;
                Vector3 center = pivot == PivotMode.Center ? p : p + up * (h * 0.5f);
                float bulgeRadius = depthBulge * Mathf.Min(card.size.x, card.size.y) * 0.5f;
                int start = _v.Count;
                for (int iy = 0; iy <= g; iy++)
                {
                    float fy = (float)iy / g; // 0＝下端、1＝上端
                    for (int ix = 0; ix <= g; ix++)
                    {
                        float fx = (float)ix / g; // 0＝左端、1＝右端
                        float sx = fx * 2f - 1f, sy = fy * 2f - 1f;
                        Vector3 v = center + right * (sx * hw) + up * (sy * h * 0.5f);
                        if (bulge)
                        {
                            float r2 = sx * sx + sy * sy;
                            float k = Mathf.Sqrt(Mathf.Max(0f, 1f - r2));
                            if (k > 0f)
                            {
                                Vector3 toEye = ortho ? -camForward : (eye - v).normalized;
                                v += toEye * (bulgeRadius * k);
                            }
                        }
                        _v.Add(v);
                        _n.Add(card.normal);
                        _uv.Add(new Vector2(Mathf.Lerp(card.uvRect.x, card.uvRect.z, fx), Mathf.Lerp(card.uvRect.y, card.uvRect.w, fy)));
                    }
                }
                // 表はカメラ側。マテリアルは両面表示なので、向きは陰影に影響しない
                var tris = _tris[m];
                int row = g + 1;
                for (int iy = 0; iy < g; iy++)
                {
                    for (int ix = 0; ix < g; ix++)
                    {
                        int i0 = start + iy * row + ix, i1 = i0 + 1, i2 = i0 + row, i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i3);
                        tris.Add(i0); tris.Add(i3); tris.Add(i1);
                    }
                }
            }

            mesh.Clear();
            mesh.indexFormat = _v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = matCount;
            for (int m = 0; m < matCount; m++) mesh.SetTriangles(_tris[m], m, false);
            mesh.bounds = localBounds;
        }

        /// <summary>ゆっくりした揺れ（−1〜1）。周期の違う2つの波を足して、規則的に見えないようにする。</summary>
        static float WindWave(float t)
        {
            float a = Mathf.Sin(t * Mathf.PI * 2f);
            float b = Mathf.Sin(t * Mathf.PI * 2f * 0.37f + 1.3f);
            return Mathf.Clamp(a * 0.7f + b * 0.3f, -1f, 1f);
        }

        static Bounds TransformBounds(Matrix4x4 m, Bounds b)
        {
            var center = m.MultiplyPoint3x4(b.center);
            var e = b.extents;
            var ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f));
            var ay = m.MultiplyVector(new Vector3(0f, e.y, 0f));
            var az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            var ext = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(center, ext * 2f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireCube(localBounds.center, localBounds.size);
        }
    }
}
