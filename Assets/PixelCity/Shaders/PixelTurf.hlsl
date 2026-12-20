// 2026-12-20（指示の追記：その5 芝に試しのシェーダー）：Claude Code が書いた。SG_PixelTurf（URP Lit の Shader Graph）の Custom Function から呼ぶ。
// 使う所：海辺の町の競技場の芝だけ（材質 M_Sea2_Turf5SG・M_Sea2_Turf5SGDark）。町のほかの草地・草の板（SG_PixelWindLit）には使わない。
// 足した理由：URP Lit の材質では、①刈り目の明るさを、見る向きと光の向きで変える ②世界の位置から、絵のくり返しとは別の大きな色のむらを作る ③明るさの弱い波を流す、ができない。
// 色の決め方：
//   色 ＝ 芝の絵（sea2_turf5）× 色の倍率（_BaseColor：縞の明・暗）× 芝の長方形の色の倍率の絵（sea2_turf5_field。×2）× 段の倍率（StepGain の k 乗）× 色の差（効果2）
//   効果の強さ（StripeView・StripeLight・PatchAmount・PatchHue・WindAmount）をぜんぶ 0 にすると、URP Lit（M_Sea2_Turf5／Turf5Dark）と同じ色になる。
// ドット絵の見え方を保つ：効果は、絵の段（光の強さで 1.15 倍ずつ）を、ドットごとに上げ下げする形にする（段の数の端数は、絵の A に入れた、かたまりの順位で、ドットを選んで上げる）。
//   世界の位置は、ドットの中心で測る（1マス＝128ドット）。ドットが画面の 1画素より小さい遠くでは、選ばずに、平均の明るさにする（縮小画像と同じ考え。ちらつかないため）。
#ifndef PIXELTURF_INCLUDED
#define PIXELTURF_INCLUDED

float4 _PixelWind;     // PixelWind が送る：x＝強さ（再生中だけ。編集中は 0）、y＝時間（秒）
float4 _PixelWindDir;  // x, y＝風下の向き（xz）、z＝速さ（マス／秒）、w＝波の長さ（マス）

float PixelTurf_Hash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float PixelTurf_Noise(float2 x)
{
    float2 i = floor(x); float2 f = frac(x); float2 u = f * f * (3.0 - 2.0 * f);
    float a = PixelTurf_Hash(i), b = PixelTurf_Hash(i + float2(1, 0)), c = PixelTurf_Hash(i + float2(0, 1)), d = PixelTurf_Hash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) * 2.0 - 1.0;
}

void PixelTurf_float(UnityTexture2D BaseMap, UnityTexture2D DetailMap, float4 DetailST, float4 BaseColor, float StripeSign, float StepGain,
    float StripeView, float StripeLight, float PatchAmount, float PatchScale, float PatchHue, float WindAmount,
    float2 UV, float3 PositionWS, out float3 Color)
{
    float4 base = SAMPLE_TEXTURE2D(BaseMap.tex, BaseMap.samplerstate, UV);
    float3 detail = SAMPLE_TEXTURE2D(DetailMap.tex, DetailMap.samplerstate, UV * DetailST.xy + DetailST.zw).rgb * 2.0;
    float3 albedo = base.rgb * BaseColor.rgb * detail;

    // ドットの格子：tc＝絵のドットの番号（続いた値）。UV は世界の xz × (128 / 絵の幅) なので、ドットの中心の世界の位置（m）＝(番号＋0.5) / 128 × 4
    float2 tc = UV * BaseMap.texelSize.zw;
    float2 pm = (floor(tc) + 0.5) / 32.0;
    float thr = base.a;                                   // かたまりの順位（0〜1）

#ifdef SHADERGRAPH_PREVIEW
    float3 V = float3(0.0, -0.5, 1.0); float3 L = float3(0.3, 0.5, -0.8);
#else
    float3 V = PositionWS - _WorldSpaceCameraPos; float3 L = _MainLightPosition.xyz;
#endif
    // 1. 刈り目：明るい帯の葉は北（+z）へ、暗い帯の葉は南へ倒れている、とする。葉の倒れる向きに見る（向こうへ倒れている）と明るく、逆は暗い。
    //    見る向きは、水平の成分（真上から見ると 0）。光は、光の進む向き（−L）の水平の成分。
    float2 lean = float2(0.0, StripeSign);
    float2 vh = V.xz / max(length(V), 1e-4);
    float k = StripeView * dot(vh, lean) + StripeLight * dot(-L.xz, lean);
    // 2. 広い色のむら（世界の位置から。周期 PatchScale m と、その 0.43 倍）
    float n = PixelTurf_Noise(pm / max(PatchScale, 0.1)) * 0.65 + PixelTurf_Noise(pm / max(PatchScale * 0.43, 0.1) + 17.3) * 0.35;
    k += PatchAmount * n;
    // 3. 風：明るさの弱い波（風の波の 3倍の長さ）が、風の速さで流れる。山の所だけ明るい
    float2 pu = pm * 0.25;
    float wl = max(_PixelWindDir.w, 0.1) * 3.0;
    float s = sin(6.2831853 * (dot(pu, _PixelWindDir.xy) - _PixelWind.y * _PixelWindDir.z) / wl);
    k += WindAmount * _PixelWind.x * pow(saturate(s), 3.0);

    // 段に丸める：端数は、かたまりの順位でドットを選ぶ。遠く（ドットが 1画素より小さい）では、選ばずに平均（続いた k）
    float kf = floor(k); float fr = k - kf;
    float tpp = max(length(ddx(tc)), length(ddy(tc)));    // 1画素あたりのドットの数
    float wD = saturate(2.0 - 2.0 * tpp);                 // ドットが 2画素以上：1、1画素以下：0
    float kq = kf + step(thr + 1e-5, fr);
    float kk = lerp(k, kq, wD);
    // 色の差（効果2）：むらの値の大きい所で、黄緑（＋）・灰緑（−）のドットを、かたまりで混ぜる
    float hueAmt = saturate(abs(n) * PatchHue);
    float hueOn = lerp(hueAmt, step(frac(thr + 0.5) + 1e-5, hueAmt), wD);
    float3 tint = n > 0.0 ? float3(1.06, 1.03, 0.88) : float3(1.02, 0.96, 1.10);
    Color = albedo * pow(max(StepGain, 1e-3), kk) * lerp(float3(1, 1, 1), tint, hueOn);
}
#endif
