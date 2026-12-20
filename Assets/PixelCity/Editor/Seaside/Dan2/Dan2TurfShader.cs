using UnityEditor;
using UnityEngine;
using G = PixelCity.EditorTools.LookTestShaderGraphs;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-20（指示の追記：その5 芝に試しのシェーダー）：競技場の芝だけの、試しのシェーダー SG_PixelTurf（URP Lit の Shader Graph）を、スクリプトで作る
    /// （Shader Graph の内部の API をリフレクションで呼ぶ。LookTestShaderGraphs と同じ作り）。
    /// 中身は Custom Function（Shaders/PixelTurf.hlsl）。入れた効果（材質の数字で強さを決め、0 で効かない）：
    ///   1 刈り目の見え方が、見る向きと光の向きで変わる（_StripeView・_StripeLight。段の数）
    ///   2 世界の位置から作る、大きな周期の色のむら（_PatchAmount＝明るさの段の数、_PatchScale＝周期 m、_PatchHue＝黄緑・灰緑の色の差）
    ///   3 風：明るさの弱い波が流れる（_WindAmount。PixelWind の強さを掛ける。編集中は 0）
    /// 影を受ける・SSAO・霧は、URP Lit の Shader Graph の標準のまま。メニュー「PixelCity > 海辺の町（段2） > 芝の試しのシェーダーを作る（その5）」。
    /// </summary>
    public static class Dan2TurfShader
    {
        public const string Path = "Assets/PixelCity/Shaders/SG_PixelTurf.shadergraph";
        public const string Hlsl = "Assets/PixelCity/Shaders/PixelTurf.hlsl";

        [MenuItem("PixelCity/海辺の町（段2）/芝の試しのシェーダーを作る（その5。SG_PixelTurf）")]
        static void Menu() => Debug.Log("[PixelCity] " + Build());

        public static string Build()
        {
            var g = G.NewGraph(G.T(G.URP, "UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget"), t =>
            {
                G.Set(t, "castShadows", true);
                G.Set(t, "receiveShadows", true);
            }, out _);
            var baseMap = g.Prop(G.Prop("Texture2DShaderProperty", "Base Map", null, 0), "_BaseMap");
            var detail = g.Prop(G.Prop("Texture2DShaderProperty", "Field Map (x2)", null, 1), "_DetailMap");
            var detailST = g.Prop(G.Prop("Vector4ShaderProperty", "Field Map Scale Offset", new Vector4(1, 1, 0, 0)), "_DetailST");
            var color = g.Prop(G.Prop("ColorShaderProperty", "Base Color", Color.white), "_BaseColor");
            var smooth = g.Prop(G.Prop("Vector1ShaderProperty", "Smoothness", 0.04f), "_Smoothness");
            var sign = g.Prop(G.Prop("Vector1ShaderProperty", "Stripe Sign (+1 light, -1 dark)", 1f), "_StripeSign");
            var gain = g.Prop(G.Prop("Vector1ShaderProperty", "Step Gain (linear)", 1.15f), "_StepGain");
            var sView = g.Prop(G.Prop("Vector1ShaderProperty", "1 Stripe by View (steps)", 0f), "_StripeView");
            var sLight = g.Prop(G.Prop("Vector1ShaderProperty", "1 Stripe by Light (steps)", 0f), "_StripeLight");
            var pAmt = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Amount (steps)", 0f), "_PatchAmount");
            var pScale = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Scale (m)", 40f), "_PatchScale");
            var pHue = g.Prop(G.Prop("Vector1ShaderProperty", "2 Patch Hue", 0f), "_PatchHue");
            var wAmt = g.Prop(G.Prop("Vector1ShaderProperty", "3 Wind Amount (steps)", 0f), "_WindAmount");
            var uv = g.Node("UnityEditor.ShaderGraph.UVNode");
            var pos = g.Node("UnityEditor.ShaderGraph.PositionNode"); // 空間は既定の World
            var cf = G.CustomFunction(g, "PixelTurf", Hlsl,
                new[] { ("BaseMap", "tex"), ("DetailMap", "tex"), ("DetailST", "v4"), ("BaseColor", "v4"), ("StripeSign", "f"), ("StepGain", "f"),
                        ("StripeView", "f"), ("StripeLight", "f"), ("PatchAmount", "f"), ("PatchScale", "f"), ("PatchHue", "f"), ("WindAmount", "f"),
                        ("UV", "v2"), ("PositionWS", "v3") },
                new[] { ("Color", "v3") });
            object[] ins = { baseMap, detail, detailST, color, sign, gain, sView, sLight, pAmt, pScale, pHue, wAmt, uv, pos };
            for (int i = 0; i < ins.Length; i++) g.Connect(ins[i], 0, cf, i);
            g.Connect(cf, ins.Length, g.Block("BaseColor"), 0);
            g.Connect(smooth, 0, g.Block("Smoothness"), 0);
            return G.Write(g, Path);
        }
    }
}
