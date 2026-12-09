using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCity
{
    /// <summary>
    /// 人物の光の受け方（2026-12-09 Phase 2 人物と車の直し 塊A）。
    /// 今まで：板の法線は、カメラ側へ倒した上向き（0, 0.8, −0.6）。この法線が板の面と直角でないため、画面の陰影（SSAO）が、板が自分自身を物陰にしていると判定し、寄りの画面で人物が黒くなっていた（原因は Docs/報告_20261209.md 塊A）。
    /// P1：法線を、上と太陽の向きの間（二等分）に固定する（カメラの向きに左右されない）。SSAO は受けない（半透明の扱いの切り抜きで描く。SSAO は不透明の物だけに掛かる）。
    /// P2：法線を、板と直角で、太陽の側を向く向きにする（表と裏が同じように光を受ける）。SSAO は受けない（P1 と同じ）。
    /// P3：法線を、板と直角で、カメラの側を向く向きにする（SSAO の自分への陰がなくなる。不透明のまま）。暗くなりすぎない下限として、絵の色×まわりの光の色（地平の環境光）×floor を発光で足す。
    /// </summary>
    public enum PersonLighting { 今まで = 0, P1_上と太陽の間 = 1, P2_太陽の側 = 2, P3_カメラ側と下限 = 3 }

    /// <summary>
    /// 人物の板（2026-12-08 まとめ作業 塊C）。立った人物の絵（4つの向きを横に並べた1枚の絵：前・後ろ・左・右）を、縦軸のまわりにだけカメラへ向けた板に貼って描く。
    /// - 描き方は草の房（PixelBillboards）と同じ：URP がカメラを1台描く直前に、Graphics.RenderMesh でそのカメラにだけ描く（影を落とす。シーンのファイルは変わらない）。
    /// - 向きの切り替え：人物の向き（このオブジェクトの Y の回転）と、人物からカメラへの向きの角度で、4枚のうち1枚を選ぶ。
    ///   正面から ±45° 以内は「前」、135° より後ろは「後ろ」、カメラが人物の右手の側なら「右向き」（画面の右を向く絵）、左手の側なら「左向き」。
    /// - 座った姿（sitting）：絵は「前」と「右向き」の2つだけ（2つの区画：cellFront・cellRight）。カメラが正面から ±60° 以内は前、それ以外は横（左手の側からは右向きの絵を左右反転）。
    /// - 板の法線：Mode（PersonLighting）で選ぶ。今まで＝カメラ側へ少し倒した上向き（草の房と同じ考え方）。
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

        /// <summary>人物の光の受け方（全部の人物で共通）。シーンの PersonLightingMode が決める。無ければ「今まで」。</summary>
        public static PersonLighting Mode = PersonLighting.今まで;
        /// <summary>P3 の下限の強さ（絵の色×地平の環境光×この値を、発光で足す）。</summary>
        public static float Floor = 0.6f;

        /// <summary>最後に選んだ絵（0＝前、1＝後ろ、2＝左向き、3＝右向き）。確かめる用。</summary>
        public int LastView { get; private set; }

        static Mesh s_quad;
        static readonly List<PersonBillboard> s_all = new List<PersonBillboard>();
        static bool s_hooked;
        static MaterialPropertyBlock s_mpb;
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly Dictionary<(Material, PersonLighting), Material> s_variants = new Dictionary<(Material, PersonLighting), Material>();
        static Light s_sun;
        Mesh _quad; // 法線を人物ごとに変えるとき（今まで以外）の板

        void OnEnable()
        {
            s_all.Add(this);
            if (!s_hooked) { RenderPipelineManager.beginCameraRendering += OnBeginCamera; s_hooked = true; }
        }

        void OnDisable()
        {
            s_all.Remove(this);
            if (s_all.Count == 0 && s_hooked) { RenderPipelineManager.beginCameraRendering -= OnBeginCamera; s_hooked = false; }
            if (_quad != null) { DestroyImmediate(_quad); _quad = null; }
        }

        static Mesh NewQuad(string name, Vector3 n)
        {
            var q = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            q.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) };
            q.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            q.normals = new[] { n, n, n, n };
            q.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            q.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));
            return q;
        }

        static Mesh Quad()
        {
            if (s_quad != null) return s_quad;
            s_quad = NewQuad("PersonBillboardQuad", new Vector3(0f, 0.8f, -0.6f).normalized); // 板の表（−Z）の側へ倒した上向き
            return s_quad;
        }

        /// <summary>太陽（RenderSettings.sun、無ければ最初の平行光）。夜は月の光の向き。</summary>
        static Light Sun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            if (s_sun != null && s_sun.isActiveAndEnabled) return s_sun;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.InstanceID)) if (l.type == LightType.Directional && l.isActiveAndEnabled) { s_sun = l; return l; }
            return null;
        }

        /// <summary>
        /// 候補ごとの材料（実行中に作る複製。アセットは変えない）。P1・P2：半透明の扱いの切り抜き（SSAO と、深さの前描きから外れる。深さは書く）。P3：発光（絵と同じ絵）を足す。
        /// </summary>
        /// <summary>候補の素材を、アセットの物に決める（PersonLightingMode が呼ぶ）。</summary>
        public static void Register(Material src, PersonLighting mode, Material variant)
        {
            if (src == null || variant == null) return;
            if (s_variants.TryGetValue((src, mode), out var old) && old != null && old != variant && (old.hideFlags & HideFlags.DontSave) != 0) DestroyImmediate(old);
            s_variants[(src, mode)] = variant;
        }

        public static Material Variant(Material src, PersonLighting mode)
        {
            if (src == null || mode == PersonLighting.今まで) return src;
            if (s_variants.TryGetValue((src, mode), out var m) && m != null) return m;
            m = new Material(src) { name = src.name + "（人物の光 " + mode + "）", hideFlags = HideFlags.HideAndDontSave };
            if (mode == PersonLighting.P1_上と太陽の間 || mode == PersonLighting.P2_太陽の側)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetTexture("_EmissionMap", src.GetTexture("_BaseMap"));
                m.SetColor("_EmissionColor", Color.black);
            }
            s_variants[(src, mode)] = m;
            return m;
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
            var sun = Mode == PersonLighting.今まで ? null : Sun();
            Vector3 toSun = sun != null ? -sun.transform.forward : Vector3.up;
            Color amb = RenderSettings.ambientMode == AmbientMode.Trilight ? RenderSettings.ambientEquatorColor : RenderSettings.ambientLight;
            for (int i = 0; i < s_all.Count; i++)
            {
                var p = s_all[i];
                if (p == null || !p.isActiveAndEnabled || p.material == null) continue;
                if ((cam.cullingMask & (1 << p.gameObject.layer)) == 0) continue;
                if (cam.scene.IsValid() && cam.scene != p.gameObject.scene) continue;
                p.Draw(cam, quad, toSun, amb);
            }
        }

        void Draw(Camera cam, Mesh quad, Vector3 toSun, Color amb)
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
            s_mpb.Clear();
            s_mpb.SetVector(BaseMapST, mirror ? new Vector4(-w, 1f, w * (cell + 1), 0f) : new Vector4(w, 1f, w * cell, 0f));
            // 板の表（−Z）をカメラへ向ける
            var rot = Quaternion.LookRotation(-toCam, Vector3.up);
            var mesh = quad; var mat = material;
            if (Mode != PersonLighting.今まで)
            {
                Vector3 nWorld;
                if (Mode == PersonLighting.P1_上と太陽の間) { var l = toSun; if (l.y < 0f) l.y = 0f; nWorld = (Vector3.up + l.normalized).normalized; }
                else if (Mode == PersonLighting.P2_太陽の側) nWorld = Vector3.Dot(toCam, toSun) < 0f ? -toCam : toCam;
                else nWorld = toCam;
                var nLocal = Quaternion.Inverse(rot) * nWorld;
                if (_quad == null) _quad = NewQuad("PersonBillboardQuad（人物ごと）", nLocal);
                else _quad.SetNormals(new List<Vector3> { nLocal, nLocal, nLocal, nLocal });
                mesh = _quad;
                mat = Variant(material, Mode);
                if (Mode == PersonLighting.P3_カメラ側と下限) s_mpb.SetColor(EmissionColor, new Color(amb.r, amb.g, amb.b, 1f) * Floor);
            }
            float s = cellSize * transform.lossyScale.y;
            var m = Matrix4x4.TRS(pos, rot, new Vector3(s, s, s));
            var rp = new RenderParams(mat)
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
            Graphics.RenderMesh(rp, mesh, 0, m);
        }
    }
}
