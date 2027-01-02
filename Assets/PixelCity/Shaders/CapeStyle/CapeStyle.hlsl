// 2027-01-02（指示：Phase 4 試し9 絵の作り方）：Claude Code が書いた。試し用のシーン（Cape_T10_Style）だけで使う。岬・標準・海辺の町には、入れない。
// 陸の物の描き方（案 1〜3）の、共通の計算。Lit の写し（CapeStyleLit）と、草木の写し（CapeStylePlant）と、明かりが当たる所の写し（CapeStyleLamp）が読む。
// 足した理由：標準の Lit では、①光の明暗を段に分けて、段の境を網点でつなぐ、②輪郭と折れ目に、1画素の線を入れる、③画面の色を、決まった色の組へ寄せる、が作れないため。
// 独自のレンダリング機能（Renderer Feature）は、使わない。線は、画面の奥行きと向きの絵（SSAO のために、先に描かれている）を、物を描く途中で読んで決める。
// 値は、Scripts/Cape/CapeStyleSwitch.cs が渡す（_Style で始まる値）。
#ifndef CAPE_STYLE_INCLUDED
#define CAPE_STYLE_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
float4 _StyleOn;    // x 段、y 線、z 色のまとめ（0〜1）、w 線の太さ（画素。縦 720 で 1）
float4 _StyleEdge;  // 段の境 3つ（光の明るさの log2）、w 網点でつなぐ幅（log2 の幅）
float4 _StyleStep;  // 段の明るさ 4つ（光の明るさ）
float4 _StyleDot;   // x 網点の点の、いちばん小さい大きさ（画素）、y 暗い線の明るさ（倍）、z 明るい縁の明るさ（倍）、w 明るい縁に足す色の割合
float4 _StyleShade; // 日かげに当たる光（環境の光）に掛ける色
float4 _StyleRim;   // xyz 明るい縁が付く向き（世界。光の来る側）、w 面の折れ目とする向きの違い（内積）
float4 _StyleGap;   // 輪郭とする奥行きの差（マス）：x 物、y 葉
float4 _StyleShow;  // 計るとき用：x 1＝光の明るさ（×y）を灰色で出す、2＝物の種類を灰色で出す（草木 0.5、ほか 0.1）。ふだんは 0
float4 _StyleLutP;  // x 表の1辺、y 入れられる明るさの上限、z 網点で色をまぜる強さ
TEXTURE3D(_StyleLut);
float4 LoadSceneNormals4(uint2 uv) { return LOAD_TEXTURE2D_X(_CameraNormalsTexture, uv); } // w：1＝葉（CapeStylePlant が書く）、0＝ほか

half StyleAmi(float2 c) { c -= 2 * floor(c * 0.5); return c.x < 0.5 ? (c.y < 0.5 ? 0.125 : 0.875) : (c.y < 0.5 ? 0.625 : 0.375); }
// 網点：tx＝面の上の場所（ドット）。面に貼り付くので、カメラが動いても、面の上では動かない。1点が画面で小さくなりすぎるときは、2・4・8ドットをまとめて1点にする（縦と横は、別々に決める）
half StyleDither(float2 tx)
{
    float2 gx = ddx(tx), gy = ddy(tx), r = sqrt(gx * gx + gy * gy), n = exp2(clamp(ceil(log2(max(r * _StyleDot.x, 1e-3))), 0, 5)); return StyleAmi(floor(tx / n));
}
// 面の向きから、面の上の場所（ドット）を決める（絵のドットの升目が使えない物）
float2 StylePlane(float3 p, float3 n) { n = abs(n); return (n.y > n.x && n.y > n.z ? p.xz : n.x > n.z ? p.zy : p.xy) * 128.0; }
// 光の明るさ → 段の明るさとの倍率
half StyleSteps(half L, half th)
{
    float l = log2(max(L, 1e-4)); float3 f = saturate((l - _StyleEdge.xyz) / max(_StyleEdge.w, 1e-3) + 0.5); int k = (f.x > th ? 1 : 0) + (f.y > th ? 1 : 0) + (f.z > th ? 1 : 0); return lerp(1, _StyleStep[k] / max(L, 1e-4), _StyleOn.x);
}
half StyleLum(half3 c) { return dot(c, half3(0.30, 0.59, 0.11)); }

// 輪郭と折れ目。返す値：x 暗い線、y 明るい縁
// 輪郭：手前の物の、いちばん外の1画素。光の来る側（上と、夕日の側）は明るい縁（そのすぐ外の、うしろの物に暗い線）、反対の側は暗い線。両側が輪郭の細い物（柵の横木など）は、そのまま
// 折れ目（葉には入れない）：出っぱった角は、光の側の面の端に、明るい縁。へこんだ角は、暗い線
float2 StyleLines(float4 sv, float3 p, float3 n, bool leaf)
{
    if (_StyleOn.y < 0.5) return 0;
    int w = max(1, (int)_StyleOn.w); float gap = (leaf ? _StyleGap.y : _StyleGap.x) + sv.w * 0.0008; float3 R = UNITY_MATRIX_V[0].xyz, U = UNITY_MATRIX_V[1].xyz; if (dot(n, GetCameraPositionWS() - p) < 0) n = -n;
    float lx = dot(_StyleRim.xyz, R), ly = dot(_StyleRim.xyz, U); int2 o[4] = { int2(w, 0), int2(-w, 0), int2(0, w), int2(0, -w) }; bool far[4], near[4]; float dark = 0, light = 0, mine = dot(n, _StyleRim.xyz);
    [unroll] for (int i = 0; i < 4; i++)
    {
        int2 at = clamp(int2(sv.xy) + o[i], 0, int2(_ScreenSize.xy) - 1); float raw = LoadSceneDepth(at); float z = raw == UNITY_RAW_FAR_CLIP_VALUE ? 1e4 : LinearEyeDepth(raw, _ZBufferParams); far[i] = false; near[i] = false;
        if (z > 9e3) { far[i] = true; continue; }
        float3 q = ComputeWorldSpacePosition((at + 0.5) * _ScreenSize.zw, raw, UNITY_MATRIX_I_VP); float off = dot(q - p, n);
        if (z > sv.w + gap && off < -gap) { far[i] = true; continue; }
        if (leaf) continue; float4 m = LoadSceneNormals4(at); if (z < sv.w - max(gap, 0.06) && off > gap) { near[i] = m.w < 0.5; continue; } if (abs(z - sv.w) > gap * 3) continue;
        if (m.w > 0.5 || dot(m.xyz, m.xyz) < 0.25) continue; float3 k = normalize(m.xyz); if (dot(k, n) > _StyleRim.w) continue;
        float other = dot(k, _StyleRim.xyz); if (dot(k - n, q - p) > 0) { if (mine > other + 0.05) light = max(light, 0.7); } else if (mine < other || mine == other && i % 2 == 0) dark = max(dark, 0.75);
    }
    // 画面の上下は、グラフィックスの設定で逆になることがある：_ProjectionParams.x
    bool up = _ProjectionParams.x < 0 ? far[3] : far[2], dn = _ProjectionParams.x < 0 ? far[2] : far[3];
    if (far[0] != far[1]) { bool lit = far[0] ? lx > 0.12 : lx < -0.12; if (lit) light = 1; else dark = 1; }
    if (up != dn) { bool lit = up ? ly > 0.12 : ly < -0.12; if (lit) light = 1; else if (light < 1) dark = 1; }
    // 明るい縁が付く側の輪郭：そのすぐ外（うしろの物の側）に、暗い線（うしろが空か海のときは、付かない）
    bool nu = _ProjectionParams.x < 0 ? near[3] : near[2], nd = _ProjectionParams.x < 0 ? near[2] : near[3]; if (near[1] && lx > 0.12 || near[0] && lx < -0.12 || nd && ly > 0.12 || nu && ly < -0.12) { dark = 1; light = 0; }
    return light >= 1 ? float2(0, light) : dark > 0 ? float2(dark, 0) : float2(0, light);
}
half3 StyleLine(half3 c, half3 albedo, float2 e) { c *= lerp(1, _StyleDot.y, e.x); return c * lerp(1, _StyleDot.z, e.y) + albedo * (_StyleDot.w * e.y) * half3(1.0, 0.62, 0.36); }

// 色のまとめ：画面の仕上げ（明るさ・彩度）を通したあとに、目標の絵の色の組の、いちばん近い色になる色へ、置きかえる（表は CapeStyle_Lut。Pipeline/phase4_t9 で作る）
half3 StyleSnap(half3 c, half th)
{
    if (_StyleOn.z <= 0) return c; float3 u = pow(saturate(c * (1 + (th - 0.5) * _StyleLutP.z) / _StyleLutP.y), 1.0 / 2.2) * (_StyleLutP.x - 1); return lerp(c, LOAD_TEXTURE3D(_StyleLut, int3(u + 0.5)).rgb, _StyleOn.z);
}
#endif
