// 見た目の上限テスト2 塊B の S2（試験用のシーンだけで使う。標準には入れない）。画面全体への後処理（URP の Full Screen Pass で、画面効果のあとに掛ける）。
// Palette：画面の色を、色の表（P4-A の48色）のいちばん近い色にする（sRGB の値で比べる）。
// Dither：色の表に寄せる前に、4×4 の点の並び（Bayer）で色を少しずらし、明暗の変わり目を点の並びにする。
// Outline：となりの画素（上下左右1画素）が、奥行きで5%より遠いとき、その画素を暗くする（物の輪郭に1画素の線）。
#ifndef LOOKTEST_SCREENPOST_INCLUDED
#define LOOKTEST_SCREENPOST_INCLUDED

float LookTestEyeDepth(float2 uv)
{
#ifdef SHADERGRAPH_PREVIEW
    return 1.0;
#else
    return LinearEyeDepth(SHADERGRAPH_SAMPLE_SCENE_DEPTH(uv), _ZBufferParams);
#endif
}

void LookTestScreenPost_float(float4 Source, float2 ScreenUV, float CenterDepth, UnityTexture2D PaletteTex, float PaletteSize, float Palette, float Dither, float Outline, float OutlineDark, out float3 Color)
{
    float3 c = Source.rgb;
#ifndef SHADERGRAPH_PREVIEW
    float2 px = _ScaledScreenParams.xy;
    if (Outline > 0.5)
    {
        float2 d = 1.0 / px;
        float dc = LookTestEyeDepth(ScreenUV);
        float far = 0.0;
        far = max(far, LookTestEyeDepth(ScreenUV + float2(d.x, 0)) - dc);
        far = max(far, LookTestEyeDepth(ScreenUV - float2(d.x, 0)) - dc);
        far = max(far, LookTestEyeDepth(ScreenUV + float2(0, d.y)) - dc);
        far = max(far, LookTestEyeDepth(ScreenUV - float2(0, d.y)) - dc);
        if (far > dc * 0.05) c *= OutlineDark;
    }
    if (Palette > 0.5)
    {
        float3 s = LinearToSRGB(saturate(c));
        if (Dither > 0.5)
        {
            uint2 p = (uint2)floor(ScreenUV * px) & 3;
            const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            s += (bayer[p.y * 4 + p.x] / 16.0 - 0.5) * 0.09;
        }
        float best = 1e9; float3 pick = s;
        int n = (int)PaletteSize;
        for (int i = 0; i < 64; i++)
        {
            if (i >= n) break;
            float3 q = LinearToSRGB(SAMPLE_TEXTURE2D_LOD(PaletteTex.tex, PaletteTex.samplerstate, float2((i + 0.5) / PaletteSize, 0.5), 0).rgb);
            float3 dd = q - s;
            float dl = dot(q - s, float3(0.2126, 0.7152, 0.0722));
            float e = dot(dd, dd) + 2.0 * dl * dl;
            if (e < best) { best = e; pick = q; }
        }
        c = SRGBToLinear(pick);
    }
#endif
    Color = c;
}
#endif
