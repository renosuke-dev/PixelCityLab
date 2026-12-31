using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2027-01-01（指示：Phase 4 段2 その4 明かり）：岬の、ランタンと窓の明かり。岬のシーンに1つ、「日没直後の光」に付ける。日没直後の光（CapeDusk）が入っているときだけ働く。
    /// - 窓：建物ごとに、決めた秒（動画の 0秒＝海の時計の 14秒＝再生を始めた時）に、3段で明るくなり、そのあとは点いたまま。点く前は、暗い青灰。窓と扉の材質は、ほかの場所と共通なので、材質のファイルは変えず、この建物にだけ値を渡す（MaterialPropertyBlock）。
    /// - ランタン：はじめから点いている。地面と壁に当たる光、光の輪、水面の映り込みは、シェーダー（CapeDusk の _LAMP・_GLOW、CapeSea の映り込み）が描く。ここは、数字を渡すだけ。本物の光源は、使わない。
    /// - 時刻は、海の時計。同じ時刻なら、いつも同じ絵。場所と形は Editor/Cape/CapeLantern.cs。
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(220)]
    public sealed class CapeLamps : MonoBehaviour
    {
        /// <summary>動画の 0秒が、海の時計の何秒か（CapeMovie.From、再生を始めた時の時計と同じ）。</summary>
        public const float From = 14f;
        [System.Serializable] public struct Pane { public Renderer r; public int slot; [Tooltip("点く秒の番号")] public int group; }
        [Tooltip("建物の名前と、点く秒（動画の秒）")] public string[] names = new string[0]; public float[] at = new float[0]; [Tooltip("明るくなるまでの秒")] public float ramp = 0.25f; public Pane[] panes = new Pane[0];
        [Tooltip("点く前の窓の色（窓の絵に掛ける）")] public Color dark = new Color(0.33f, 0.46f, 0.80f); [Tooltip("ランタンの、明かりの所")] public Renderer bodies; public int core = -1; public Color coreGlow = new Color(2.7f, 1.62f, 0.66f);
        [Header("調整の画面で動かす数字")] [Tooltip("ランタンの明るさ（倍）")] public float lamp = 1f; [Tooltip("ランタンの光が届く広さ（半径。P）")] public float reach = 1.6f; [Tooltip("光の輪のゆらぎ（±。0.05＝95・100・105%）")] public float flicker = 0.05f; [Tooltip("窓の明るさ（倍）")] public float window = 1f; [Tooltip("窓からもれる光（倍）")] public float spill = 1f; [Tooltip("水面の映り込みの濃さ（倍）")] public float glint = 1f; [Tooltip("映り込みの長さ（明かりの高さの何倍か）")] public float glintLong = 2.2f;
        public float unit = 0.421875f;

        CapeDusk _dusk; CapeSeaClock _clock; MaterialPropertyBlock _b; bool _put; static readonly int A = Shader.PropertyToID("_CapeLampA"), B = Shader.PropertyToID("_CapeLampB"), On0 = Shader.PropertyToID("_CapeOn0"), On1 = Shader.PropertyToID("_CapeOn1"), Em = Shader.PropertyToID("_EmissionColor"), Ba = Shader.PropertyToID("_BaseColor");
        /// <summary>今の、動画の秒。</summary>
        public float Seconds { get { if (_clock == null) _clock = FindFirstObjectByType<CapeSeaClock>(); return (_clock != null ? (_clock.Hold >= 0f ? _clock.Hold : _clock.Now) : From) - From; } }
        /// <summary>建物 g の窓の明るさ（0〜1。3段で上がる）。</summary>
        public float On(int g) { float x = (Seconds - at[g]) / Mathf.Max(0.01f, ramp); return x < 0f ? 0f : x < 0.34f ? 0.3f : x < 0.67f ? 0.65f : 1f; }

        void OnDisable() => Clear();
        void Clear() { if (!_put) return; _put = false; foreach (var p in panes) if (p.r != null) p.r.SetPropertyBlock(null, p.slot); if (bodies != null && core >= 0) bodies.SetPropertyBlock(null, core); }
        void LateUpdate()
        {
            if (_dusk == null) _dusk = GetComponent<CapeDusk>(); if (_dusk == null || !_dusk.Applied) { Clear(); return; } _put = true; _b ??= new MaterialPropertyBlock(); var on = new Vector4[2]; for (int g = 0; g < at.Length && g < 8; g++) on[g / 4][g % 4] = On(g);
            foreach (var p in panes) { if (p.r == null) continue; float k = on[p.group / 4][p.group % 4]; var m = p.r.sharedMaterials[p.slot]; _b.Clear(); _b.SetColor(Em, m.GetColor(Em) * (k * window)); if (!m.name.Contains("Doors")) _b.SetColor(Ba, Color.Lerp(dark, m.GetColor(Ba), k)); /* 扉の絵は、暗くしない */ p.r.SetPropertyBlock(_b, p.slot); }
            if (bodies != null && core >= 0) { _b.Clear(); _b.SetColor(Em, coreGlow * lamp); bodies.SetPropertyBlock(_b, core); }
            Shader.SetGlobalVector(A, new Vector4(lamp, reach * unit, flicker, spill)); Shader.SetGlobalVector(B, new Vector4(glint, glintLong, Seconds + From, 0f)); Shader.SetGlobalVector(On0, on[0]); Shader.SetGlobalVector(On1, on[1]);
        }
    }
}
