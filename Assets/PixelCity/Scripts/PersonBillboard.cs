using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 人物の板（2026-12-08 まとめ作業 塊C）。立った人物の絵（4つの向きを横に並べた1枚の絵：前・後ろ・左・右）を、縦軸のまわりにだけカメラへ向けた板に貼って描く。
    /// - 描き方は草の房（PixelBillboards）と同じ：URP がカメラを1台描く直前に、Graphics.RenderMesh でそのカメラにだけ描く（影を落とす。シーンのファイルは変わらない）。
    /// - 向きの切り替え：人物の向き（このオブジェクトの Y の回転）と、人物からカメラへの向きの角度で、4枚のうち1枚を選ぶ。
    ///   正面から ±45° 以内は「前」、135° より後ろは「後ろ」、カメラが人物の右手の側なら「右向き」（画面の右を向く絵）、左手の側なら「左向き」。
    /// - 座った姿（sitting）：絵は「前」と「右向き」の2つだけ（2つの区画：cellFront・cellRight）。カメラが正面から ±60° 以内は前、それ以外は横（左手の側からは右向きの絵を左右反転）。
    /// - 板の法線は、カメラ側へ少し倒した上向き（光の向きで真っ暗にならないように。草の房と同じ考え方）。
    /// 足元が原点。板の大きさは cellSize（1マス128ドット：64ドットのマスなら0.5）。
    /// </summary>
    [ExecuteAlways]
    public class PersonBillboard : MonoBehaviour
    {
        public Material material;
        [Tooltip("絵の中のマスの数（横に並ぶ）")] [Min(1)] public int cells = 4;
        [Tooltip("1つのマスの大きさ（unit）。64ドットのマスなら 0.5")] public float cellSize = 0.5f;
        [Tooltip("前・後ろ・左向き・右向きのマスの番号")] public Vector4 cellIndex = new Vector4(0, 1, 2, 3);
        public bool sitting;
        public ShadowCastingMode castShadows = ShadowCastingMode.On;

        /// <summary>最後に選んだ絵（0＝前、1＝後ろ、2＝左向き、3＝右向き）。確かめる用。</summary>
        public int LastView { get; private set; }

        static Mesh s_quad;
        static readonly List<PersonBillboard> s_all = new List<PersonBillboard>();
        static bool s_hooked;
        static MaterialPropertyBlock s_mpb;
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

        void OnEnable()
        {
            s_all.Add(this);
            if (!s_hooked) { RenderPipelineManager.beginCameraRendering += OnBeginCamera; s_hooked = true; }
        }

        void OnDisable()
        {
            s_all.Remove(this);
            if (s_all.Count == 0 && s_hooked) { RenderPipelineManager.beginCameraRendering -= OnBeginCamera; s_hooked = false; }
        }

        static Mesh Quad()
        {
            if (s_quad != null) return s_quad;
            s_quad = new Mesh { name = "PersonBillboardQuad", hideFlags = HideFlags.HideAndDontSave };
            s_quad.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) };
            s_quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var n = new Vector3(0f, 0.8f, -0.6f).normalized; // 板の表（−Z）の側へ倒した上向き
            s_quad.normals = new[] { n, n, n, n };
            s_quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            s_quad.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));
            return s_quad;
        }

        /// <summary>カメラの位置 camPos から見たときの絵（0＝前、1＝後ろ、2＝左向き、3＝右向き）と、左右反転するか。</summary>
        public int ViewFor(Vector3 toCamFlat, out bool mirror)
        {
            mirror = false;
            var facing = transform.forward; facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
            float a = Vector3.SignedAngle(facing.normalized, toCamFlat, Vector3.up); // 正：カメラが人物の右手の側
            if (sitting)
            {
                if (Mathf.Abs(a) <= 60f) return 0;
                mirror = a < 0f;
                return 3;
            }
            if (Mathf.Abs(a) <= 45f) return 0;
            if (Mathf.Abs(a) >= 135f) return 1;
            return a > 0f ? 3 : 2;
        }

        static void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (s_mpb == null) s_mpb = new MaterialPropertyBlock();
            var quad = Quad();
            for (int i = 0; i < s_all.Count; i++)
            {
                var p = s_all[i];
                if (p == null || !p.isActiveAndEnabled || p.material == null) continue;
                if ((cam.cullingMask & (1 << p.gameObject.layer)) == 0) continue;
                if (cam.scene.IsValid() && cam.scene != p.gameObject.scene) continue;
                p.Draw(cam, quad);
            }
        }

        void Draw(Camera cam, Mesh quad)
        {
            var pos = transform.position;
            Vector3 toCam = cam.orthographic ? -cam.transform.forward : cam.transform.position - pos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 1e-6f) toCam = -cam.transform.forward;
            toCam.y = 0f; toCam.Normalize();
            int view = ViewFor(toCam, out bool mirror);
            LastView = view;
            int cell = Mathf.RoundToInt(cellIndex[view]);
            float w = 1f / cells;
            s_mpb.SetVector(BaseMapST, mirror ? new Vector4(-w, 1f, w * (cell + 1), 0f) : new Vector4(w, 1f, w * cell, 0f));
            // 板の表（−Z）をカメラへ向ける
            var rot = Quaternion.LookRotation(-toCam, Vector3.up);
            float s = cellSize * transform.lossyScale.y;
            var m = Matrix4x4.TRS(pos, rot, new Vector3(s, s, s));
            var rp = new RenderParams(material)
            {
                camera = cam,
                layer = gameObject.layer,
                shadowCastingMode = castShadows,
                receiveShadows = true,
                matProps = s_mpb,
                worldBounds = new Bounds(pos + Vector3.up * s * 0.5f, new Vector3(s, s, s)),
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
            };
            Graphics.RenderMesh(rp, quad, 0, m);
        }
    }
}
