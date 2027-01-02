using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2027-01-02（指示：Phase 4 試し9 絵の作り方。陸の物の描き方を、4通りで比べる）：試し用のシーン（Cape_T10_Style）だけで使う。再生中に、キー 0・1・2・3 で切り替える。
    /// 0＝今のまま（岬の材質そのもの）、1＝明暗を段に分ける（境は網点）、2＝1＋縁の線、3＝2＋色のまとめと、日かげの光の色。
    /// - 材質のファイルは、変えない。陸の材質（標準の Lit と、草木の PlantMix）を、再生中だけの写しに作り直して（シェーダーだけを替える）、物に付け替える。案 0 と、再生を止めたときは、元の材質に戻す。
    /// - 海・空・煙・水けむり・光の輪・映り込み・人は、どの案でも、そのまま。ランタンと窓の光が、陸に当たる所だけは、案 1〜3 で、同じ段と網点にする（CapeStyleLamp）。
    /// - 固定アングル（ズーム・パンも）でも、3人称視点でも、効く。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(220)]
    public sealed class CapeStyleSwitch : MonoBehaviour
    {
        public static readonly string[] Names = { "案0 今のまま", "案1 明暗を段に分ける", "案2 段＋縁の線", "案3 段＋縁の線＋色のまとめ" };
        public CapeWalker walker; public Shader lit, plant, lamp; [Tooltip("色のまとめの表（CapeStyle_Lut。Pipeline/phase4_t9 で作る）")] public TextAsset lut;
        [Header("段（案 1〜3）")] [Tooltip("段の境 3つ（光の明るさ。環境の光＋太陽）。2027-01-02 に測った、陸の光の分布の谷に置いた（平らな面が、網点だらけにならないように）。4つ目は、網点でつなぐ幅（2 の何乗か）")] public Vector4 edge = new Vector4(0.19f, 0.386f, 0.78f, 0.22f); [Tooltip("段の明るさ 4つ")] public Vector4 step = new Vector4(0.165f, 0.265f, 0.565f, 0.92f); [Tooltip("網点の点の、いちばん小さい大きさ（画素）")] public float dot = 1.5f;
        [Header("縁の線（案 2・3）")] [Tooltip("暗い線の明るさ（倍）")] public float dark = 0.28f; [Tooltip("明るい縁の明るさ（倍）と、足す色の割合")] public Vector2 rim = new Vector2(1.6f, 0.16f); [Tooltip("輪郭とする奥行きの差（マス）：物、葉")] public Vector2 gap = new Vector2(0.03f, 0.22f); [Tooltip("折れ目とする、面の向きの違い（度）")] public float fold = 35f;
        [Header("色のまとめ（案 3）")] [Tooltip("日かげに当たる光（環境の光）に掛ける色")] public Color shade = new Color(1.04f, 1.08f, 0.75f); [Tooltip("色の組へ寄せる割合")] [Range(0f, 1f)] public float snap = 1f; [Tooltip("網点で、となりの色とまぜる強さ")] public float mix = 0f;

        public int Index { get; private set; } = -1;
        readonly List<(Renderer r, Material[] now, Material[] style)> _parts = new List<(Renderer, Material[], Material[])>(); readonly Dictionary<Material, Material> _copy = new Dictionary<Material, Material>(); Texture3D _lut; float _lutMax = 1f;
        static int Id(string n) => Shader.PropertyToID(n); static readonly int On = Id("_StyleOn"), Edge = Id("_StyleEdge"), Step = Id("_StyleStep"), Dot = Id("_StyleDot"), Shade = Id("_StyleShade"), Rim = Id("_StyleRim"), Gap = Id("_StyleGap"), LutP = Id("_StyleLutP"), Lut = Id("_StyleLut");

        void Start() { Collect(); ReadLut(); Set(0); }
        void OnDestroy() { Put(false); foreach (var m in _copy.Values) if (m != null) Destroy(m); if (_lut != null) Destroy(_lut); }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) Set(0); if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Set(1);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Set(2); if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Set(3);
        }
        void LateUpdate() { if (Index > 0) Push(); }

        /// <summary>陸の物（Lit と PlantMix の、不透明の材質）と、明かりが当たる所を、集める。</summary>
        void Collect()
        {
            _parts.Clear(); foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var now = r.sharedMaterials; Material[] style = null; for (int i = 0; i < now.Length; i++) { var c = Copy(now[i]); if (c == null) continue; style ??= (Material[])now.Clone(); style[i] = c; } if (style != null) _parts.Add((r, now, style));
            }
        }
        Material Copy(Material m)
        {
            if (m == null) return null; if (_copy.TryGetValue(m, out var c)) return c; string n = m.shader.name; var s = n == "Universal Render Pipeline/Lit" && m.renderQueue <= 2500 ? lit : n == "PixelCity/PlantMix" ? plant : n == "PixelCity/CapeDusk" && m.IsKeywordEnabled("_LAMP") ? lamp : null; if (s == null) return null;
            int q = m.renderQueue; c = new Material(m) { name = m.name + "（試し9）", hideFlags = HideFlags.HideAndDontSave, shader = s, renderQueue = q }; return _copy[m] = c;
        }
        void ReadLut()
        {
            // 表の中身：1辺の数（int）、上限（float）、そのあと RGB（half 3つ）× 1辺の3乗
            if (lut == null) return; var b = lut.bytes; int n = System.BitConverter.ToInt32(b, 0); _lutMax = System.BitConverter.ToSingle(b, 4); var px = new ushort[n * n * n * 4]; for (int i = 0, at = 8; i < n * n * n; i++) { for (int k = 0; k < 3; k++, at += 2) px[i * 4 + k] = System.BitConverter.ToUInt16(b, at); px[i * 4 + 3] = Mathf.FloatToHalf(1f); }
            _lut = new Texture3D(n, n, n, TextureFormat.RGBAHalf, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; _lut.SetPixelData(px, 0); _lut.Apply(false, true);
        }
        void Put(bool style) { foreach (var (r, now, s) in _parts) if (r != null) r.sharedMaterials = style ? s : now; }

        /// <summary>描き方を切り替える（0〜3）。</summary>
        public void Set(int i)
        {
            i = Mathf.Clamp(i, 0, 3); bool was = Index > 0; Index = i; if (i > 0) { foreach (var (m, c) in _copy) { var s = c.shader; int q = m.renderQueue; c.CopyPropertiesFromMaterial(m); c.shader = s; c.renderQueue = q; } Push(); } if (was != i > 0) Put(i > 0);
            if (walker != null) { walker.note = $"0・1・2・3：陸の描き方（今：{Names[i]}）"; walker.more = ""; }
        }
        /// <summary>値を、シェーダーへ渡す。</summary>
        public void Push()
        {
            float L(float v) => Mathf.Log(Mathf.Max(v, 1e-4f), 2f); var cam = walker != null ? walker.cam : Camera.main; var sun = RenderSettings.sun != null ? RenderSettings.sun.transform : null; if (TownSunLight.Find() != null) sun = TownSunLight.Find().transform;
            Shader.SetGlobalVector(On, new Vector4(1f, Index >= 2 ? 1f : 0f, Index >= 3 && _lut != null ? snap : 0f, Mathf.Max(1f, Mathf.Round((cam != null ? cam.pixelHeight : 720) / 720f)))); Shader.SetGlobalVector(Edge, new Vector4(L(edge.x), L(edge.y), L(edge.z), edge.w)); Shader.SetGlobalVector(Step, step); Shader.SetGlobalVector(Dot, new Vector4(dot, dark, rim.x, rim.y)); Shader.SetGlobalVector(Shade, Index >= 3 ? shade : Color.white);
            Vector3 to = sun != null ? -sun.forward : Vector3.up; to.y = 0f; to = (to.normalized + Vector3.up * 1.1f).normalized; /* 光の来る側：夕日の側と、空（上） */ Shader.SetGlobalVector(Rim, new Vector4(to.x, to.y, to.z, Mathf.Cos(fold * Mathf.Deg2Rad))); Shader.SetGlobalVector(Gap, gap); if (_lut != null) { Shader.SetGlobalTexture(Lut, _lut); Shader.SetGlobalVector(LutP, new Vector4(_lut.width, _lutMax, mix, 0f)); }
        }
    }
}
