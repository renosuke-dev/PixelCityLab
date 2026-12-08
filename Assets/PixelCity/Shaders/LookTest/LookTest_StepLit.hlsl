// 見た目の上限テスト2 塊B の S1（試験用のシーンだけで使う。標準には入れない）。
// 光の明暗を段に丸める：太陽の光の当たり方（面の向き × 影）を Steps 段（0 を含む）に丸める。光の向き・影の位置・光の色（時間帯の色）・環境光・SSAO はそのまま。
// 発光（街灯の灯具、窓の明かり）は扱わない（発光のある素材は、標準の Lit のまま残す）。
// SG_LookTest_StepLit（Unlit の Shader Graph）の Custom Function から呼ぶ。
#ifndef LOOKTEST_STEPLIT_INCLUDED
#define LOOKTEST_STEPLIT_INCLUDED

#ifndef SHADERGRAPH_PREVIEW
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif

void LookTestStepLit_float(UnityTexture2D BaseMap, UnityTexture2D BumpMap, float4 BaseColor, float BumpScale, float Steps,
    float2 UV, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 PositionWS, float2 ScreenUV, out float3 Color, out float Alpha)
{
    float4 albedo = SAMPLE_TEXTURE2D(BaseMap.tex, BaseMap.samplerstate, UV) * BaseColor;
    Alpha = albedo.a;
#ifdef SHADERGRAPH_PREVIEW
    Color = albedo.rgb;
#else
    float3 nT = UnpackNormalScale(SAMPLE_TEXTURE2D(BumpMap.tex, BumpMap.samplerstate, UV), BumpScale);
    float3 n = normalize(nT.x * normalize(TangentWS) + nT.y * normalize(BitangentWS) + nT.z * normalize(NormalWS));
    float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
    Light mainLight = GetMainLight(shadowCoord);
    float lit = saturate(dot(n, mainLight.direction)) * mainLight.shadowAttenuation * mainLight.distanceAttenuation;
    float levels = max(Steps, 2.0) - 1.0;
    lit = floor(lit * levels + 0.5) / levels;
    float3 ambient = SampleSH(n);
    #if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(ScreenUV);
    ambient *= ao.indirectAmbientOcclusion;
    lit *= ao.directAmbientOcclusion;
    #endif
    Color = albedo.rgb * (mainLight.color * lit + ambient);
#endif
}
#endif
