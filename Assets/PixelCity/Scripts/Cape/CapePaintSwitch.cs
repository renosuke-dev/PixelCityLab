using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2027-01-03（指示：Phase 4 試し10 絵の描き込み。倉庫と岸壁の石畳の絵を、4通りで比べる）：試し用のシーン（Cape_T11_Paint）だけで使う。再生中に、キーで切り替える。
    /// 0＝今のまま、1＝版ア（描き込みを増やす。1mあたり 32ドット）、2＝版イ（同じ。1mあたり 16ドット）、3＝版ウ（ア＋凹凸の絵）、4＝日かげの光（今 ↔ 茶寄り）、5＝「見る位置」へ寄せる ↔ 基準へ戻る、6＝版ウの絵から、明るい縁を抜く ↔ 戻す。
    /// - 替えるのは、倉庫と石畳の、材質と、倉庫の部品の絵の貼り方（UV）だけ。形・場所・明かりは、同じ。版0 は、岬の材質と形そのもの。再生を止めると、元へ戻る。
    /// - 茶寄りの光：環境の光（球面調和）に、試し9 の案3 の色を掛けた物を、陸の物（標準の Lit と、草木の PlantMix）だけに、物ごとに渡す。海・空・人・明かりは、そのまま。シェーダーは、足していない。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(230)]
    public sealed class CapePaintSwitch : MonoBehaviour
    {
        public static readonly string[] Names = { "版0 今のまま", "版ア 描き込み（32ドット）", "版イ 描き込み（16ドット）", "版ウ アに、凹凸の絵を足す" };
        [System.Serializable] public sealed class Part { public MeshFilter filter; public MeshRenderer render; [Tooltip("版0・ア・イ・ウ・ウ（縁を抜いた物）の順")] public Mesh[] mesh; public Look[] look; }
        [System.Serializable] public sealed class Look { public Material[] mats; }
        public CapeWalker walker; public Part[] parts = new Part[0];
        [Tooltip("日かげに当たる光（環境の光）に掛ける色。試し9 の案3 と同じ")] public Color shade = new Color(1.04f, 1.08f, 0.75f);
        [Header("見る位置（人が 約46画素）：画面の右・上へ動く量（マス）と、寄せる量（マス）")] public Vector2 viewPan; public float viewIn;
        public int Index { get; private set; } = -1; public bool Warm { get; private set; } public bool NoEdge { get; private set; }

        readonly List<(Renderer r, LightProbeUsage u)> _land = new List<(Renderer, LightProbeUsage)>(); MaterialPropertyBlock _b;

        void Start() => Set(0);
        void OnDestroy() { if (Warm) SetWarm(false); Put(0); }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) Set(0); if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Set(1);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Set(2); if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Set(3);
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SetWarm(!Warm); if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) View(walker.AtHome); if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) Set(3, !NoEdge);
        }

        /// <summary>版を切り替える（0〜3）。noEdge＝版ウで、明るい縁を絵から抜いた物。</summary>
        public void Set(int i, bool noEdge = false) { Index = Mathf.Clamp(i, 0, 3); NoEdge = noEdge && Index == 3; Put(NoEdge ? 4 : Index); Note(); }
        void Put(int k) { foreach (var p in parts) if (p.render != null) { p.filter.sharedMesh = p.mesh[k]; p.render.sharedMaterials = p.look[k].mats; } }

        /// <summary>「見る位置」へ寄せる（false で、基準の位置へ戻る）。固定アングルのときだけ。</summary>
        public void View(bool on) { if (walker == null || walker.ThirdPerson) return; if (!on) { walker.ViewHome(true); return; } walker.Zoom.Set(viewPan, viewIn); walker.Zoom.Put(walker.cam); }

        /// <summary>日かげの光を、茶へ寄せる。陸の物の、物ごとの環境の光として渡す。</summary>
        public void SetWarm(bool on)
        {
            if (on == Warm) return; Warm = on; _b ??= new MaterialPropertyBlock();
            if (on)
            {
                var h = RenderSettings.ambientProbe; for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) h[c, k] *= shade[c]; _sh = new[] { h }; _land.Clear();
                foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    bool land = false; foreach (var m in r.sharedMaterials) if (m != null && (m.shader.name == "Universal Render Pipeline/Lit" && m.renderQueue <= 2500 || m.shader.name == "PixelCity/PlantMix")) land = true; if (!land) continue;
                    _land.Add((r, r.lightProbeUsage)); r.GetPropertyBlock(_b); _b.CopySHCoefficientArraysFrom(_sh); r.lightProbeUsage = LightProbeUsage.CustomProvided; r.SetPropertyBlock(_b);
                }
            }
            else { foreach (var (r, u) in _land) if (r != null) { r.lightProbeUsage = u; r.SetPropertyBlock(null); } _land.Clear(); }
            Note();
        }
        /// <summary>窓と扉の面は、窓の点灯（CapeLamps）が、面ごとに値を渡していて、物ごとの環境の光が届かない（真っ黒になる）。毎コマ、その値に、茶寄りの光を足す。</summary>
        void LateUpdate()
        {
            if (!Warm) return; if (_lamps == null) _lamps = FindFirstObjectByType<CapeLamps>(); if (_lamps == null) return; foreach (var p in _lamps.panes) if (p.r != null) Slot(p.r, p.slot); if (_lamps.bodies != null && _lamps.core >= 0) Slot(_lamps.bodies, _lamps.core);
        }
        void Slot(Renderer r, int slot) { r.GetPropertyBlock(_b, slot); if (_b.isEmpty) return; _b.CopySHCoefficientArraysFrom(_sh); r.SetPropertyBlock(_b, slot); }
        CapeLamps _lamps; SphericalHarmonicsL2[] _sh;
        void Note() { if (walker != null) { walker.note = $"0・1・2・3：倉庫と石畳の絵（今：{Names[Mathf.Max(0, Index)]}{(NoEdge ? "。明るい縁なし" : "")}）　4：日かげの光（今：{(Warm ? "茶寄り" : "今の光")}）　5：見る位置　6：版ウの明るい縁"; walker.more = ""; } }
    }
}
