// 2026-12-20（指示：Phase 2 陸上競技場 その5b 芝に風で揺れる板）：Claude Code が書いた。SG_PixelTurfBlade（URP Lit の Shader Graph）の Custom Function から呼ぶ。
// 使う所：海辺の町の競技場の芝の上の、低い草の板だけ（材質 M_Sea2_TurfBlade5bLow・M_Sea2_TurfBlade5bTall）。町のほかの草地・草の板・芝の地面には使わない。
// 足した理由：板の色を、下の芝（SG_PixelTurf）と同じに見せるため。芝の色は、見る向き・光の向きで変わる刈り目（効果1）と、世界の位置から作る色のむら（効果2）を持つので、
//   板の絵や材質の色に焼いておけない。板の根元の位置で、芝と同じ式（PixelTurf.hlsl と同じ数）を計算する。板の向きと揺れは、頂点で計算する（下）。
// 頂点（PixelTurfBladeVertex）：
//   - 縦の軸のまわりにだけカメラを向く板（町の草の板＝PixelBillboards の VerticalAxis・根元が下端、と同じ向け方。BoardGpu.hlsl と同じ式）。
//   - 揺れは SG_PixelWindLit と同じ式（PixelWind.BendAt＋細かい揺れ）。根元（板の下の端）は動かず、先ほど大きく、風の向きにだけ動く。
//   - 遠く（1m が画面で ZeroPpm 画素より小さい）では、描かない。FullPpm〜ZeroPpm の間で、板ごとの順位（Root.w）で、順に小さくして消す（出る・消える境目を目立たせない）。
// 画素（PixelTurfBlade）：
//   色 ＝ 板の絵（芝の段の 5色で描いた葉）× 芝の材質の色の倍率 × 芝の長方形の色の倍率の絵（根元）× 段の倍率（StepGain の k 乗。k は根元で、芝と同じ式）× 色の差（根元）。
//   段の端数は、根元のドットのかたまりの順位で、上げる・上げない（芝のそのドットと同じ）。
#ifndef PIXELTURFBLADE_INCLUDED
#define PIXELTURFBLADE_INCLUDED

#include "Assets/PixelCity/Shaders/PixelTurf.hlsl" // _PixelWind・_PixelWindDir・PixelTurf_Noise（芝と同じ物を使う）

// Card ＝ (sx, sy, 幅の半分〔マス〕, 高さ〔マス〕)。sx・sy は −1 か 1（板の四隅）。Root ＝ (根元の世界の x, y, z, 順位 0〜1)
void PixelTurfBladeVertex_float(float4 Card, float4 Root, float AmplitudeDots, float DotsPerUnit, float Frequency, float FullPpm, float ZeroPpm,
    out float3 PositionOS, out float3 NormalOS)
{
    float3 root = Root.xyz;
    float3 camPos = _WorldSpaceCameraPos;
    float3 fwd = -UNITY_MATRIX_V[2].xyz;
    float3 flat = float3(fwd.x, 0.0, fwd.z);
    if (dot(flat, flat) < 1e-6) { float3 cu = UNITY_MATRIX_V[1].xyz; flat = float3(cu.x, 0.0, cu.z); }
    if (dot(flat, flat) < 1e-6) flat = float3(0.0, 0.0, 1.0);
    flat = normalize(flat);
    float3 right = normalize(cross(float3(0.0, 1.0, 0.0), flat));

    // 画面での大きさ（1m あたりの画素。1マス＝4m）
    float ppu;
    if (unity_OrthoParams.w > 0.5) ppu = _ScreenParams.y / (2.0 * max(unity_OrthoParams.y, 1e-4));
    else { float d = max(dot(root - camPos, fwd), 0.01); ppu = _ScreenParams.y * abs(UNITY_MATRIX_P._m11) / (2.0 * d); }
    float ppm = ppu * 0.25;
    float f = saturate((ppm - ZeroPpm) / max(FullPpm - ZeroPpm, 1e-3));
    float s = saturate((f - Root.w * 0.7) / 0.3);   // f＝1 で全部が元の大きさ、f＝0 で全部が 0。間では、順位の小さい板から残る

    float hh = Card.y * 0.5 + 0.5;                   // 0＝根元、1＝先
    float3 p = root + right * (Card.x * Card.z * s) + float3(0.0, 1.0, 0.0) * (hh * Card.w * s);

    // 揺れ（SG_PixelWindLit と同じ式。強さは、再生していないとき 0）
    float strength = _PixelWind.x;
    if (strength > 0.0)
    {
        float t = _PixelWind.y;
        float2 dir = _PixelWindDir.xy;
        float x = dot(p.xz, dir);
        float wl = max(_PixelWindDir.w, 0.01);
        float w = sin(6.2831853 * (x - _PixelWindDir.z * t) / wl);
        float g = sin(6.2831853 * (x - _PixelWindDir.z * t * 0.8) / (wl * 4.3));
        float env = 1.0 + _PixelWind.z * pow(max(g, 0.0), 4.0);
        float bend = env * (0.35 + 0.65 * w);
        float flutter = 0.15 * sin(6.2831853 * (t * Frequency + dot(p.xz, float2(1.7, 2.3))));
        float amount = AmplitudeDots / max(DotsPerUnit, 1.0) * strength * hh * (bend + flutter);
        if (_PixelWind.w > 0.0) { float stepU = _PixelWind.w / max(DotsPerUnit, 1.0); amount = round(amount / stepU) * stepU; }
        p.xz += dir * (amount * s);
    }
    PositionOS = TransformWorldToObject(p);
    NormalOS = TransformWorldToObjectDir(float3(0.0, 1.0, 0.0));
}

// Turf ＝ (根元の、芝の絵の UV〔芝の地面のメッシュの UV と同じ〕, 刈り目の向き〔明るい帯 +1・暗い帯 −1〕, 0)。Root ＝ (根元の世界の位置, 順位)
// TexFullPpm・TexFlatPpm：板の中の段の明暗（葉の根元が暗く、先が明るい）を、1m が TexFullPpm 画素以上ならそのまま、TexFlatPpm 画素以下なら芝の絵の平均の色にする
//   （遠くの芝の地面は、縮小画像で平均の色に近くなる。板だけが段の明暗を持つと、明るい点が散って見えた〔席から〕）。
void PixelTurfBlade_float(UnityTexture2D BaseMap, UnityTexture2D BladeMap, UnityTexture2D DetailMap, float4 DetailST, float4 BaseColor, float StepGain,
    float StripeView, float StripeLight, float PatchAmount, float PatchScale, float PatchHue, float WindAmount, float TexFullPpm, float TexFlatPpm,
    float2 UV, float4 Turf, float4 Root, out float3 Color, out float Alpha)
{
    float4 bl = SAMPLE_TEXTURE2D(BladeMap.tex, BladeMap.samplerstate, UV);
    float2 tuv = Turf.xy;
    float4 base = SAMPLE_TEXTURE2D_LOD(BaseMap.tex, BaseMap.samplerstate, tuv, 0);
    float3 detail = SAMPLE_TEXTURE2D_LOD(DetailMap.tex, DetailMap.samplerstate, tuv * DetailST.xy + DetailST.zw, 0).rgb * 2.0;
#ifdef SHADERGRAPH_PREVIEW
    float c = 1.0;
#else
    float3 camFwd = -UNITY_MATRIX_V[2].xyz;
    float dd = max(dot(Root.xyz - _WorldSpaceCameraPos, camFwd), 0.01);
    float ppmT = (unity_OrthoParams.w > 0.5 ? _ScreenParams.y / (2.0 * max(unity_OrthoParams.y, 1e-4)) : _ScreenParams.y * abs(UNITY_MATRIX_P._m11) / (2.0 * dd)) * 0.25;
    float c = saturate((ppmT - TexFlatPpm) / max(TexFullPpm - TexFlatPpm, 1e-3));
#endif
    float3 turfMean = SAMPLE_TEXTURE2D_LOD(BaseMap.tex, BaseMap.samplerstate, float2(0.5, 0.5), 12).rgb; // 芝の絵のいちばん小さい縮小画像（1×1）＝平均の色
    float3 albedo = lerp(turfMean, bl.rgb, c) * BaseColor.rgb * detail;

    // 根元のドット（芝の絵のドット）。PixelTurf_float と同じ数
    float2 tc = tuv * BaseMap.texelSize.zw;
    float2 pm = (floor(tc) + 0.5) / 32.0;
    float thr = base.a;

#ifdef SHADERGRAPH_PREVIEW
    float3 V = float3(0.0, -0.5, 1.0); float3 L = float3(0.3, 0.5, -0.8);
#else
    float3 V = Root.xyz - _WorldSpaceCameraPos; float3 L = _MainLightPosition.xyz;
#endif
    float2 lean = float2(0.0, Turf.z);
    float2 vh = V.xz / max(length(V), 1e-4);
    float k = StripeView * dot(vh, lean) + StripeLight * dot(-L.xz, lean);
    float n = PixelTurf_Noise(pm / max(PatchScale, 0.1)) * 0.65 + PixelTurf_Noise(pm / max(PatchScale * 0.43, 0.1) + 17.3) * 0.35;
    k += PatchAmount * n;
    float2 pu = pm * 0.25;
    float wl = max(_PixelWindDir.w, 0.1) * 3.0;
    float sw = sin(6.2831853 * (dot(pu, _PixelWindDir.xy) - _PixelWind.y * _PixelWindDir.z) / wl);
    k += WindAmount * _PixelWind.x * pow(saturate(sw), 3.0);

    float kf = floor(k);
    float kq = kf + step(thr + 1e-5, k - kf);
    float hueAmt = saturate(abs(n) * PatchHue);
    float hueOn = step(frac(thr + 0.5) + 1e-5, hueAmt);
    float3 tint = n > 0.0 ? float3(1.06, 1.03, 0.88) : float3(1.02, 0.96, 1.10);
    Color = albedo * pow(max(StepGain, 1e-3), kq) * lerp(float3(1, 1, 1), tint, hueOn);
    Alpha = bl.a;
}
#endif
