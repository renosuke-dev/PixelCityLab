using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 絵を貼った板の集まりを、カメラごとにカメラのほうへ向けて描く（2026-12-06 自然物の作り込み1、2回目で風と描き方を追加）。
    /// 樹木の葉の房（全方向にカメラを向く）と、草の房（縦軸のまわりにだけカメラを向く）に使う。
    ///
    /// しくみ
    /// - 自作シェーダーは使わない（草の房は、風のシェーダー SG_PixelWindLit のマテリアルでも描ける）。
    /// - URP がカメラを1台描く直前（RenderPipelineManager.beginCameraRendering。カリングの前）に、
    ///   そのカメラ用に頂点を作り直す。再生していないとき（編集中の Scene ビュー、Game ビュー、撮影用のカメラ）も同じように向く。
    /// - 描き方は2つ
    ///   - drawWithRenderer＝OFF：Graphics.RenderMesh でそのカメラにだけ描く。メッシュはカメラごとに1つ持つ。
    ///   - drawWithRenderer＝ON：同じオブジェクトの MeshFilter・MeshRenderer で描く（LOD Group に入れて少しずつ消せる）。
    ///     MeshFilter のメッシュ（アセット）の頂点を、カメラごとにメモリの上だけで書き換える（ファイルには保存しない）。
    /// - 陰影の法線は板ごとに固定（cards の normal）。板がカメラを向いて回っても変わらない。
    /// - 板の並びは、エディタの TreeBuilder などが設定値から作る。手で編集するものではない。
    ///
    /// 奥行きのふくらみ（depthBulge）：板の頂点を、画面上の位置を変えずにカメラのほうへ寄せ、板の奥行きを半球のようにする。
    /// 重なった房どうしの前後が、カメラを回したときに一度に入れ替わらず、境目が少しずつ動くようにするため。
    ///
    /// 風（再生中だけ。PixelWind）：揺れはすべて風の向きに沿う（上下には動かさない）。3つを足す。
    /// 1. 全体のしなり：根元の位置の風で、sway（高い所ほど大きい）に比例して風下へ傾く。
    /// 2. 組ごとの揺れ：房を枝ごとの組に分け、組の位置（groupAnchors）の風で、組ごとに同じ向き・同じタイミングで動く。groupDelays だけ少し遅らせる。
    /// 3. 房ごとの細かい揺れ：ごく小さく。
    /// 影を落とす見えない芯（groupFollowers）も、組と全体のしなりに合わせて動かす。
    ///
    /// 速い作り方（2026-12-08 重さの対策と作り込みの見本 塊B。Graphics.RenderMesh で描く物だけ。見た目は変えない）
    /// 1. 板の並び（三角形、法線、UV）と、頂点ごとの決まった値は、板の設定が変わったときだけ作る。毎回は頂点の位置だけを計算して送る
    ///    （位置と、法線・UV を別の頂点の流れに分け、位置の流れだけを送り直す）。
    /// 2. 影を落とさない物は、頂点が届きうる範囲（板の大きさ・ふくらみ・風の揺れの最大を足した箱）が画面の外なら、作らず描かない。
    /// 3. カメラ・位置・風の揺れが前のフレームと同じなら、作り直さない（風が止まっていて、カメラも動いていないとき）。
    /// 4. 頂点の位置の計算は、前の作り方（BuildFull）と同じ式を同じ順番で、Vector3 を使わずに1つずつ計算する（同じ値＝ビットまで同じになることを確かめた）。
    ///    Burst でコンパイルする切り替え（UseBurst）。2026-12-09 から標準で ON（値がビットまで同じことを確かめた）。
    /// 前の作り方は BuildFull に残す（drawWithRenderer、エディタの BuildDefaultMesh、切り替えを OFF にしたとき）。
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
            [Tooltip("細かい揺れの位相（0〜1）")] public float phase;
            [Tooltip("枝ごとの組の番号（groupAnchors の何番目か）。範囲外なら組の揺れなし")] public int group;
            [Tooltip("全体のしなりの効き方（0＝根元、1＝いちばん上）")] public float sway;
        }

        [Tooltip("板の向け方")] public FacingMode facing = FacingMode.Camera;
        [Tooltip("板の基準点")] public PivotMode pivot = PivotMode.Center;
        public List<Card> cards = new List<Card>();
        public Material[] materials = new Material[0];

        [Header("描き方")]
        [Tooltip("ON：同じオブジェクトの MeshFilter・MeshRenderer で描く（LOD Group で少しずつ消せる。影の設定は MeshRenderer のもの）。OFF：Graphics.RenderMesh で描く")]
        public bool drawWithRenderer;

        [Header("影（drawWithRenderer が OFF のとき）")]
        public ShadowCastingMode castShadows = ShadowCastingMode.Off;
        [Tooltip("Graphics.RenderMesh に渡すが、URP Lit では効かない（影を受けるかはマテリアルの Receive Shadows で決まる。2026-12-06 確認）")]
        public bool receiveShadows = true;

        [Header("奥行きのふくらみ")]
        [Tooltip("板の中心をカメラのほうへ寄せる量（板の幅と高さの小さいほうの半分に対する割合）。0で平らな板")]
        [Range(0f, 1.5f)] public float depthBulge;
        [Tooltip("板1枚の分割数（ふくらみを付けるときの格子。縦横とも）")]
        [Range(1, 8)] public int grid = 4;

        [Header("遠いときに描かない（drawWithRenderer が OFF のとき）")]
        [Tooltip("1unitが画面の何画素より小さく映ったら描かない（0なら常に描く）。画面の高さ720画素のときの値")]
        [Min(0f)] public float hideBelowPixelsPerUnit;

        [Header("風（再生中だけ。風の向き・速さ・波・強さは PixelWind）")]
        [Tooltip("全体のしなりの大きさ（ドット。sway＝1、風の強さ1、しなり1のとき）")] [Min(0f)] public float windSwayDots;
        [Tooltip("枝ごとの組の揺れの大きさ（ドット）")] [Min(0f)] public float windGroupDots;
        [Tooltip("房ごとの細かい揺れの大きさ（ドット）")] [Min(0f)] public float windAmplitudeDots;
        [Tooltip("房ごとの細かい揺れの速さ（往復/秒）")] [Min(0f)] public float windFrequency = 0.8f;
        [Tooltip("揺れを、画面のドットの格子にそろえてよいか。実際にそろえるのは PixelWind の Snap To Dots がONのときだけ（単位は PixelWind の Snap Step Dots）")]
        public bool windSnapToDots = true;
        [Tooltip("1unitあたりのドット数（揺れの大きさとドットの格子に使う）")] [Min(1)] public int dotsPerUnit = 128;
        [Tooltip("枝ごとの組の位置（ローカル座標）。組の揺れは、この位置の風で決まる")] public List<Vector3> groupAnchors = new List<Vector3>();
        [Tooltip("組ごとの遅れ（秒）。組どうしのタイミングを少しずらす")] public List<float> groupDelays = new List<float>();
        [Tooltip("組と一緒に動かす物（影を落とす見えない芯など）。再生中だけ動かす")] public List<Transform> groupFollowers = new List<Transform>();
        [Tooltip("groupFollowers の組の番号")] public List<int> followerGroups = new List<int>();
        [Tooltip("groupFollowers の全体のしなりの効き方")] public List<float> followerSway = new List<float>();

        [Header("範囲（カリング用。ローカル座標）")]
        public Bounds localBounds = new Bounds(Vector3.zero, Vector3.one);

        readonly Dictionary<Camera, Mesh> _meshes = new Dictionary<Camera, Mesh>();
        Mesh _rendererMesh;
        MeshFilter _filter;
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        List<int>[] _tris = new List<int>[0];
        float[] _groupBend = new float[0];
        bool _followersMoved;

        /// <summary>今描いている板の枚数（確認用）。</summary>
        public int CardCount => cards.Count;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            if (drawWithRenderer && !IsPrefabPreview())
            {
                // MeshFilter のメッシュ（エディタの LabDecorBuilder が作ったアセット。板を決まった向きに並べたもの）の頂点を、
                // カメラごとにメモリの上だけで書き換える。MeshFilter の参照は変えない（シーンや Prefab に差分を出さないため）。
                // 書き換えたことはエディタの「保存が必要」の印に残さない（ファイルには最初の向きのまま残る）
                _filter = GetComponent<MeshFilter>();
                _rendererMesh = _filter != null ? _filter.sharedMesh : null;
            }
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            foreach (var mesh in _meshes.Values) DestroyMesh(mesh);
            _meshes.Clear();
            foreach (var view in _views.Values) view.Dispose();
            _views.Clear();
            DisposeTopology();
            _rendererMesh = null;
            ResetFollowers();
        }

        /// <summary>インスペクターなどで値が変わったら、板の並びを作り直す。</summary>
        void OnValidate() => _topologyReady = false;

        /// <summary>板の並び（cards）を、コードから書き換えたあとに呼ぶ（編集中は、呼ばなくても中身の変化を見つける）。</summary>
        public void MarkCardsChanged() => _topologyReady = false;

        /// <summary>Prefab の中身を編集用に読み込んだとき（プレビュー用のシーン）は、実行時のメッシュを入れない。</summary>
        bool IsPrefabPreview()
        {
#if UNITY_EDITOR
            return gameObject.scene.IsValid() && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene);
#else
            return false;
#endif
        }

        static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        // ---- 風 ----

        bool WindActive(out PixelWind wind) => PixelWind.TryGet(out wind) && wind.Strength > 0f;

        /// <summary>全体のしなり（根元の位置の風）と、組ごとのしなりを求める。</summary>
        float ComputeBends(PixelWind wind)
        {
            float tree = wind.Bend(transform.position);
            if (_groupBend.Length != groupAnchors.Count) _groupBend = new float[groupAnchors.Count];
            for (int g = 0; g < groupAnchors.Count; g++)
            {
                float delay = g < groupDelays.Count ? groupDelays[g] : 0f;
                _groupBend[g] = wind.Bend(transform.TransformPoint(groupAnchors[g]), delay);
            }
            return tree;
        }

        /// <summary>揺れの大きさ（ドット）。風の向きに沿う。</summary>
        float SwayDots(float sway, int group, float treeBend)
        {
            float dots = windSwayDots * sway * treeBend;
            if (group >= 0 && group < _groupBend.Length) dots += windGroupDots * _groupBend[group];
            return dots;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || groupFollowers.Count == 0) return;
            if (!WindActive(out var wind)) { ResetFollowers(); return; }
            float tree = ComputeBends(wind);
            for (int i = 0; i < groupFollowers.Count; i++)
            {
                var f = groupFollowers[i];
                if (f == null) continue;
                int g = i < followerGroups.Count ? followerGroups[i] : -1;
                float sway = i < followerSway.Count ? followerSway[i] : 1f;
                float meters = SwayDots(sway, g, tree) / dotsPerUnit * wind.Strength;
                Vector3 dirParent = f.parent != null ? f.parent.InverseTransformDirection(wind.Direction) : wind.Direction;
                f.localPosition = dirParent * meters;
            }
            _followersMoved = true;
        }

        void ResetFollowers()
        {
            if (!_followersMoved) return;
            foreach (var f in groupFollowers) if (f != null) f.localPosition = Vector3.zero;
            _followersMoved = false;
        }

        // ---- 描画 ----

        /// <summary>
        /// 板を決まった向き（+Z から見て、右が +X、上が +Y）に並べたメッシュを作る。drawWithRenderer のメッシュのアセット用（エディタから呼ぶ）。
        /// </summary>
        public void BuildDefaultMesh(Mesh mesh)
        {
            var go = new GameObject("PixelBillboardsDefaultView") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                go.transform.SetPositionAndRotation(transform.TransformPoint(localBounds.center + Vector3.back * 50f), transform.rotation);
                // 頂点の並び（使う欄）も作り直す。前のメッシュの接線の欄が残ると、そこに初期化されていない値が入り、
                // 作り直すたびにアセットの中身が変わるため（2026-12-07 確認。見た目には使っていない欄）
                mesh.Clear(false);
                BuildFull(cam, mesh);
            }
            finally { DestroyImmediate(go); }
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (this == null || !isActiveAndEnabled || cards.Count == 0 || materials.Length == 0) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
            // 別のシーン（Prefabの編集画面など）のカメラには描かない
            if (cam.scene.IsValid() && cam.scene != gameObject.scene) return;

            if (drawWithRenderer)
            {
                // LOD Group と MeshRenderer が見えるかを決める。頂点だけをこのカメラ向けに作り直す
                if (_rendererMesh != null)
                {
                    BuildFull(cam, _rendererMesh);
#if UNITY_EDITOR
                    UnityEditor.EditorUtility.ClearDirty(_rendererMesh);
#endif
                }
                return;
            }

            var worldBounds = TransformBounds(transform.localToWorldMatrix, localBounds);
            if (hideBelowPixelsPerUnit > 0f && PixelsPerUnit(cam, worldBounds.center) < hideBelowPixelsPerUnit) return;

            bool fast = FastBuild;
            bool topology = (FastBuild || SkipOffscreen) && EnsureTopology();
            // 影を落とさない物は、頂点が届きうる箱が画面の外なら、作らず描かない（画面に映る画素は変わらない）
            if (SkipOffscreen && topology && castShadows == ShadowCastingMode.Off && !InView(cam, ReachBounds())) return;

            Mesh mesh;
            if (fast && topology)
            {
                var view = ViewFor(cam);
                BuildFast(cam, view);
                mesh = view.mesh;
            }
            else
            {
                fast = false;
                mesh = MeshFor(cam);
                BuildFull(cam, mesh);
            }

            for (int m = 0; m < materials.Length; m++)
            {
                if (materials[m] == null || (fast ? _subCount[m] : _tris[m].Count) == 0) continue;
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

        /// <summary>前の作り方（2026-12-08 までの Build。中身は変えていない）。メッシュの頂点・法線・UV・三角形を、毎回すべて作り直す。</summary>
        void BuildFull(Camera cam, Mesh mesh)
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
            bool windOn = false;
            float treeBend = 0f, time = 0f, scale = 0f;
            bool snap = windSnapToDots;
            float snapStep = 1f;
            Vector3 windDir = Vector3.right;
            if ((windSwayDots > 0f || windGroupDots > 0f || windAmplitudeDots > 0f) && WindActive(out var wind))
            {
                windOn = true;
                treeBend = ComputeBends(wind);
                time = wind.Time;
                scale = wind.Strength / dotsPerUnit;
                windDir = toLocal.MultiplyVector(wind.Direction).normalized;
                snap &= wind.snapToDots;
                snapStep = Mathf.Max(0.01f, wind.snapStepDots);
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

                if (windOn)
                {
                    float dots = SwayDots(card.sway, card.group, treeBend)
                                 + windAmplitudeDots * Mathf.Sin((time * windFrequency + card.phase) * Mathf.PI * 2f);
                    Vector3 off = windDir * (dots * scale);
                    if (snap)
                    {
                        // 画面のドットの格子（板の右と上の向き）に、snapStep ドット単位でそろえる
                        float s = dot * snapStep;
                        float ox = Mathf.Round(Vector3.Dot(off, right) / s) * s;
                        float oy = Mathf.Round(Vector3.Dot(off, up) / s) * s;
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

        // ---- 速い作り方（2026-12-08 重さの対策 塊B） ----

        /// <summary>
        /// 対策ごとの切り替え（計測と見た目の比べのため。標準はすべて ON。保存はしない）。
        /// すべて OFF にすると、2026-12-08 までの作り方（BuildFull を毎回）と同じ動きになる。
        /// </summary>
        public static bool FastBuild = true, SkipOffscreen = true, SkipUnchanged = true;

        /// <summary>
        /// 頂点の位置の計算を Burst でコンパイルする。
        /// 2026-12-08 の確認では、ふくらませた頂点の約2.5%で値が最下位の桁だけ違ったので、標準では OFF にしていた。
        /// 2026-12-09 人物と車の直し 塊E：同じ確かめをし直すと、違う頂点は 0（新しい標準の街の再生中・風の時刻を固定して 316,700 頂点、編集中 87,725 頂点。
        /// Burst を同期でコンパイルして確かめた）、K1〜K6 と GraphicsLab の画面も全画素一致だったので、標準を ON にした（俯瞰 L1 の fps 37 → 48.5、エディタ）。
        /// </summary>
        public static bool UseBurst = true;

        /// <summary>この描き方で、頂点の位置を計算して送った回数・作り直しを省いた回数・画面の外で省いた回数（確認用。再生のたびに 0 から）。</summary>
        public static int StatBuilt, StatUnchanged, StatOffscreen;

        const MeshUpdateFlags QuietUpdate = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
                                            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        /// <summary>頂点ごとの決まった値。a＝横のずれ（sx×板の幅の半分）、b＝縦のずれ（sy×板の高さ×0.5）、c＝ふくらみの量、bulge＝ふくらませるか。</summary>
        struct VertexConst { public float a, b, c; public int bulge; }

        struct NormalUv { public Vector3 normal; public Vector2 uv; }

        /// <summary>カメラ1台分のメッシュと、前に作ったときの状態。</summary>
        sealed class View
        {
            public Mesh mesh;
            public Vector3[] positions, centers;
            public int topology = -1;
            public bool valid, ortho;
            public Vector3 eye, right, up, back;

            public void Dispose()
            {
                DestroyMesh(mesh);
            }
        }

        readonly Dictionary<Camera, View> _views = new Dictionary<Camera, View>();
        bool _topologyReady;
        int _topology, _topoCards, _topoGrid, _topoMats, _topoHash, _vertsPerCard;
        float _topoBulge;
        PivotMode _topoPivot;
        VertexConst[] _vconst;
        NormalUv[] _normalUv;
        Vector3[] _centers;
        NativeArray<VertexConst> _vconstN; // Burst のときだけ使う（_vconst の写し）
        NativeArray<Vector3> _centersN, _positionsN;
        ushort[] _indices16;
        int[] _indices32;
        int[] _subStart = new int[0], _subCount = new int[0];
        Bounds _reachBox; // 板の位置に、板の大きさとふくらみで届く範囲を足した箱（ローカル座標。風の揺れは含まない）
        float _maxSway;

        void DisposeTopology()
        {
            if (_vconstN.IsCreated) _vconstN.Dispose();
            if (_centersN.IsCreated) _centersN.Dispose();
            if (_positionsN.IsCreated) _positionsN.Dispose();
            _topologyReady = false;
        }

        int CardsHash()
        {
            unchecked
            {
                int h = 17;
                for (int i = 0; i < cards.Count; i++)
                {
                    var c = cards[i];
                    h = h * 31 + c.position.GetHashCode();
                    h = h * 31 + c.size.GetHashCode();
                    h = h * 31 + c.uvRect.GetHashCode();
                    h = h * 31 + c.normal.GetHashCode();
                    h = h * 31 + c.material;
                    h = h * 31 + c.sway.GetHashCode();
                }
                return h;
            }
        }

        /// <summary>板の並びと、頂点ごとの決まった値を用意する（変わったときだけ作る）。作れないときは false（前の作り方で描く）。</summary>
        bool EnsureTopology()
        {
            int matCount = materials.Length;
            if (matCount == 0 || cards.Count == 0) return false;
            bool bulge = depthBulge > 0f;
            int g = bulge ? Mathf.Max(1, grid) : 1;
            if (_topologyReady && cards.Count == _topoCards && g == _topoGrid && matCount == _topoMats && depthBulge == _topoBulge && pivot == _topoPivot
                && (Application.isPlaying || CardsHash() == _topoHash)) // 編集中は、板の中身の変化も毎回確かめる
                return true;

            DisposeTopology();
            int row = g + 1, vpc = row * row, n = cards.Count * vpc;
            _vconst = new VertexConst[n];
            _normalUv = new NormalUv[n];
            _centers = new Vector3[cards.Count];
            var tris = new List<int>[matCount];
            for (int m = 0; m < matCount; m++) tris[m] = new List<int>();
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            _maxSway = 0f;

            // BuildFull と同じ式・同じ順番で、頂点ごとの決まった値を作る
            for (int c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                int m = Mathf.Clamp(card.material, 0, matCount - 1);
                float hw = card.size.x * 0.5f, h = card.size.y;
                float bulgeRadius = depthBulge * Mathf.Min(card.size.x, card.size.y) * 0.5f;
                int start = c * vpc;
                for (int iy = 0; iy <= g; iy++)
                {
                    float fy = (float)iy / g;
                    for (int ix = 0; ix <= g; ix++)
                    {
                        float fx = (float)ix / g;
                        float sx = fx * 2f - 1f, sy = fy * 2f - 1f;
                        var k = new VertexConst { a = sx * hw, b = sy * h * 0.5f };
                        if (bulge)
                        {
                            float r2 = sx * sx + sy * sy;
                            float kk = Mathf.Sqrt(Mathf.Max(0f, 1f - r2));
                            if (kk > 0f) { k.c = bulgeRadius * kk; k.bulge = 1; }
                        }
                        _vconst[start + iy * row + ix] = k;
                        _normalUv[start + iy * row + ix] = new NormalUv
                        {
                            normal = card.normal,
                            uv = new Vector2(Mathf.Lerp(card.uvRect.x, card.uvRect.z, fx), Mathf.Lerp(card.uvRect.y, card.uvRect.w, fy)),
                        };
                    }
                }
                var list = tris[m];
                for (int iy = 0; iy < g; iy++)
                    for (int ix = 0; ix < g; ix++)
                    {
                        int i0 = start + iy * row + ix, i1 = i0 + 1, i2 = i0 + row, i3 = i2 + 1;
                        list.Add(i0); list.Add(i2); list.Add(i3);
                        list.Add(i0); list.Add(i3); list.Add(i1);
                    }
                // 届く範囲：板の中心から横 hw・縦 h/2・ふくらみ。下端が基準なら中心は上へ h/2
                float reach = hw + h * 0.5f + bulgeRadius + (pivot == PivotMode.Bottom ? h * 0.5f : 0f);
                var r3 = new Vector3(reach, reach, reach);
                lo = Vector3.Min(lo, card.position - r3);
                hi = Vector3.Max(hi, card.position + r3);
                _maxSway = Mathf.Max(_maxSway, Mathf.Abs(card.sway));
            }
            _reachBox = new Bounds((lo + hi) * 0.5f, hi - lo);

            int total = 0;
            if (_subStart.Length != matCount) { _subStart = new int[matCount]; _subCount = new int[matCount]; }
            for (int m = 0; m < matCount; m++) { _subStart[m] = total; _subCount[m] = tris[m].Count; total += tris[m].Count; }
            _indices16 = null; _indices32 = null;
            if (n > 65535) _indices32 = new int[total]; else _indices16 = new ushort[total];
            for (int m = 0, o = 0; m < matCount; m++)
                foreach (int i in tris[m])
                {
                    if (_indices32 != null) _indices32[o++] = i; else _indices16[o++] = (ushort)i;
                }

            _vertsPerCard = vpc; _topoCards = cards.Count; _topoGrid = g; _topoMats = matCount; _topoBulge = depthBulge; _topoPivot = pivot;
            _topoHash = CardsHash();
            _topology++;
            _topologyReady = true;
            return true;
        }

        /// <summary>頂点が届きうる箱（ワールド座標）。板の大きさ・ふくらみに、今の風の揺れの最大を足す。</summary>
        Bounds ReachBounds()
        {
            var box = _reachBox;
            if ((windSwayDots > 0f || windGroupDots > 0f || windAmplitudeDots > 0f) && WindActive(out var wind))
            {
                float bendMax = 1f + wind.gust; // Bend の絶対値の最大（−0.3〜1 に、突風の倍率 1〜1＋gust）
                float dots = (windSwayDots * _maxSway + windGroupDots) * bendMax + windAmplitudeDots + 2f * Mathf.Max(0.01f, wind.snapStepDots);
                box.Expand(2f * dots * wind.Strength / dotsPerUnit);
            }
            return TransformBounds(transform.localToWorldMatrix, box);
        }

        static readonly Plane[] _planes = new Plane[6];
        static Camera _planesCamera;
        static Matrix4x4 _planesMatrix;

        static bool InView(Camera cam, Bounds worldBounds)
        {
            var m = cam.cullingMatrix;
            if (cam != _planesCamera || !m.Equals(_planesMatrix)) // Equals は値がまったく同じかを比べる（== は少しの差を同じとみなす）
            {
                GeometryUtility.CalculateFrustumPlanes(m, _planes);
                _planesCamera = cam; _planesMatrix = m;
            }
            bool inside = GeometryUtility.TestPlanesAABB(_planes, worldBounds);
            if (!inside) StatOffscreen++;
            return inside;
        }

        View ViewFor(Camera cam)
        {
            if (_views.TryGetValue(cam, out var view) && view.mesh != null) return view;
            if (_views.Count > 8)
            {
                var dead = new List<Camera>();
                foreach (var pair in _views) if (pair.Key == null) dead.Add(pair.Key);
                foreach (var c in dead) { _views[c].Dispose(); _views.Remove(c); }
            }
            view?.Dispose();
            view = new View { mesh = new Mesh { name = $"{name}_Billboards_{cam.name}", hideFlags = HideFlags.HideAndDontSave } };
            view.mesh.MarkDynamic();
            _views[cam] = view;
            return view;
        }

        static bool Same(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;

        /// <summary>頂点の位置だけを計算して送る。板の向き・風の揺れ・中心の求め方は BuildFull と同じ式。</summary>
        void BuildFast(Camera cam, View view)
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
                if (flat.sqrMagnitude < 1e-6f) flat = new Vector3(camUp.x, 0f, camUp.z);
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
                flat.Normalize();
                right = Vector3.Cross(Vector3.up, flat).normalized;
            }
            Vector3 back = -camForward;

            bool windOn = false;
            float treeBend = 0f, time = 0f, scale = 0f;
            bool snap = windSnapToDots;
            float snapStep = 1f;
            Vector3 windDir = Vector3.right;
            if ((windSwayDots > 0f || windGroupDots > 0f || windAmplitudeDots > 0f) && WindActive(out var wind))
            {
                windOn = true;
                treeBend = ComputeBends(wind);
                time = wind.Time;
                scale = wind.Strength / dotsPerUnit;
                windDir = toLocal.MultiplyVector(wind.Direction).normalized;
                snap &= wind.snapToDots;
                snapStep = Mathf.Max(0.01f, wind.snapStepDots);
            }

            // 板ごとの中心（風の揺れを足した位置）
            float dot = 1f / dotsPerUnit;
            for (int c = 0; c < cards.Count; c++)
            {
                var card = cards[c];
                Vector3 p = card.position;
                if (windOn)
                {
                    float dots = SwayDots(card.sway, card.group, treeBend)
                                 + windAmplitudeDots * Mathf.Sin((time * windFrequency + card.phase) * Mathf.PI * 2f);
                    Vector3 off = windDir * (dots * scale);
                    if (snap)
                    {
                        float s = dot * snapStep;
                        float ox = Mathf.Round(Vector3.Dot(off, right) / s) * s;
                        float oy = Mathf.Round(Vector3.Dot(off, up) / s) * s;
                        off = right * ox + up * oy;
                    }
                    p += off;
                }
                float h = card.size.y;
                _centers[c] = pivot == PivotMode.Center ? p : p + up * (h * 0.5f);
            }

            int n = cards.Count * _vertsPerCard;
            bool newTopology = view.topology != _topology;
            if (newTopology) SetupMesh(view, n);

            // カメラの向き・位置と、板の中心が、前に作ったときとまったく同じなら、作り直さない
            if (SkipUnchanged && view.valid && !newTopology && view.ortho == ortho && Same(view.eye, eye) && Same(view.right, right) && Same(view.up, up) && Same(view.back, back))
            {
                bool same = true;
                for (int c = 0; c < _centers.Length && same; c++) same = Same(_centers[c], view.centers[c]);
                if (same) { StatUnchanged++; return; }
            }

            if (UseBurst) PositionsBurst(view.positions, eye, right, up, back, ortho);
            else Positions(_centers, _vconst, view.positions, cards.Count, _vertsPerCard, eye, right, up, back, ortho);
            view.mesh.SetVertexBufferData(view.positions, 0, 0, n, 0, QuietUpdate);
            Array.Copy(_centers, view.centers, _centers.Length);
            view.eye = eye; view.right = right; view.up = up; view.back = back; view.ortho = ortho;
            view.valid = true;
            StatBuilt++;
        }

        /// <summary>カメラ1台分のメッシュに、板の並び（法線・UV・三角形）を入れる。位置は流れ0、法線とUVは流れ1。</summary>
        void SetupMesh(View view, int n)
        {
            var mesh = view.mesh;
            mesh.Clear();
            mesh.SetVertexBufferParams(n,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, 1));
            mesh.SetVertexBufferData(_normalUv, 0, 0, n, 1, QuietUpdate);
            if (_indices32 != null)
            {
                mesh.SetIndexBufferParams(_indices32.Length, IndexFormat.UInt32);
                mesh.SetIndexBufferData(_indices32, 0, 0, _indices32.Length, QuietUpdate);
            }
            else
            {
                mesh.SetIndexBufferParams(_indices16.Length, IndexFormat.UInt16);
                mesh.SetIndexBufferData(_indices16, 0, 0, _indices16.Length, QuietUpdate);
            }
            mesh.subMeshCount = _subCount.Length;
            for (int m = 0; m < _subCount.Length; m++)
                mesh.SetSubMesh(m, new SubMeshDescriptor(_subStart[m], _subCount[m], MeshTopology.Triangles), QuietUpdate);
            mesh.bounds = localBounds;
            view.positions = new Vector3[n];
            view.centers = new Vector3[cards.Count];
            view.topology = _topology;
            view.valid = false;
        }

        /// <summary>
        /// 頂点の位置（標準。Mono のまま計算する）。BuildFull の「center + right × (sx×hw) + up × (sy×h×0.5)、ふくらみ toEye × c」と同じ式を、
        /// 同じ順番で1つずつ計算する（Vector3 の演算と同じく、掛け算と足し算のたびに float に丸める）。BuildFull と、ビットまで同じ値になる（2026-12-08 確認）。
        /// </summary>
        static void Positions(Vector3[] centers, VertexConst[] k, Vector3[] positions, int cardCount, int vertsPerCard,
            Vector3 eye, Vector3 right, Vector3 up, Vector3 back, bool ortho)
        {
            for (int c = 0; c < cardCount; c++)
            {
                Vector3 cen = centers[c];
                int start = c * vertsPerCard;
                for (int j = 0; j < vertsPerCard; j++)
                {
                    var kv = k[start + j];
                    float ax = right.x * kv.a, ay = right.y * kv.a, az = right.z * kv.a;
                    float vx = cen.x + ax, vy = cen.y + ay, vz = cen.z + az;
                    float bx = up.x * kv.b, by = up.y * kv.b, bz = up.z * kv.b;
                    vx = vx + bx; vy = vy + by; vz = vz + bz;
                    if (kv.bulge != 0)
                    {
                        float tx, ty, tz;
                        if (ortho) { tx = back.x; ty = back.y; tz = back.z; }
                        else
                        {
                            float dx = eye.x - vx, dy = eye.y - vy, dz = eye.z - vz;
                            float sq = dx * dx + dy * dy + dz * dz;
                            float mag = (float)Math.Sqrt(sq);
                            if (mag > 1E-05f) { tx = dx / mag; ty = dy / mag; tz = dz / mag; }
                            else { tx = 0f; ty = 0f; tz = 0f; }
                        }
                        float cx = tx * kv.c, cy = ty * kv.c, cz = tz * kv.c;
                        vx = vx + cx; vy = vy + cy; vz = vz + cz;
                    }
                    positions[start + j] = new Vector3(vx, vy, vz);
                }
            }
        }

        /// <summary>UseBurst のとき：同じ計算を Burst の VertexJob で行う（配列を NativeArray に写して渡し、結果を写し戻す）。</summary>
        void PositionsBurst(Vector3[] positions, Vector3 eye, Vector3 right, Vector3 up, Vector3 back, bool ortho)
        {
            int n = _vconst.Length;
            if (!_vconstN.IsCreated || _vconstN.Length != n)
            {
                if (_vconstN.IsCreated) _vconstN.Dispose();
                if (_positionsN.IsCreated) _positionsN.Dispose();
                if (_centersN.IsCreated) _centersN.Dispose();
                _vconstN = new NativeArray<VertexConst>(_vconst, Allocator.Persistent);
                _positionsN = new NativeArray<Vector3>(n, Allocator.Persistent);
                _centersN = new NativeArray<Vector3>(_centers.Length, Allocator.Persistent);
            }
            else _vconstN.CopyFrom(_vconst);
            _centersN.CopyFrom(_centers);
            new VertexJob
            {
                centers = _centersN, k = _vconstN, positions = _positionsN,
                eye = eye, right = right, up = up, back = back, vertsPerCard = _vertsPerCard, cardCount = _centers.Length, ortho = ortho,
            }.Run();
            _positionsN.CopyTo(positions);
        }

        /// <summary>
        /// 頂点の位置（UseBurst のとき。比べるために残す）。BuildFull の「center + right × (sx×hw) + up × (sy×h×0.5)、ふくらみ toEye × c」と同じ式を、同じ順番で1つずつ計算する
        /// （Vector3 の演算と同じく、掛け算と足し算のたびに float に丸める）。
        /// </summary>
        [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct VertexJob : IJob
        {
            [ReadOnly] public NativeArray<Vector3> centers;
            [ReadOnly] public NativeArray<VertexConst> k;
            [WriteOnly] public NativeArray<Vector3> positions;
            public Vector3 eye, right, up, back;
            public int vertsPerCard, cardCount;
            public bool ortho;

            public void Execute()
            {
                for (int c = 0; c < cardCount; c++)
                {
                    Vector3 cen = centers[c];
                    int start = c * vertsPerCard;
                    for (int j = 0; j < vertsPerCard; j++)
                    {
                        var kv = k[start + j];
                        float ax = right.x * kv.a, ay = right.y * kv.a, az = right.z * kv.a;
                        float vx = cen.x + ax, vy = cen.y + ay, vz = cen.z + az;
                        float bx = up.x * kv.b, by = up.y * kv.b, bz = up.z * kv.b;
                        vx = vx + bx; vy = vy + by; vz = vz + bz;
                        if (kv.bulge != 0)
                        {
                            float tx, ty, tz;
                            if (ortho) { tx = back.x; ty = back.y; tz = back.z; }
                            else
                            {
                                float dx = eye.x - vx, dy = eye.y - vy, dz = eye.z - vz;
                                float sq = dx * dx + dy * dy + dz * dz;
                                float mag = (float)Math.Sqrt(sq);
                                if (mag > 1E-05f) { tx = dx / mag; ty = dy / mag; tz = dz / mag; }
                                else { tx = 0f; ty = 0f; tz = 0f; }
                            }
                            float cx = tx * kv.c, cy = ty * kv.c, cz = tz * kv.c;
                            vx = vx + cx; vy = vy + cy; vz = vz + cz;
                        }
                        positions[start + j] = new Vector3(vx, vy, vz);
                    }
                }
            }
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
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
            foreach (var a in groupAnchors) Gizmos.DrawWireSphere(a, 0.05f);
        }
    }
}
