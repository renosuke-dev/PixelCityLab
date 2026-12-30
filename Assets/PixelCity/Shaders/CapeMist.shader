// 2026-12-30（指示：Phase 4 段1 その3d 滝の直し）：Claude Code が書いた。岬の滝つぼの、水けむりだけに使う。標準と海辺の町には、入れない。
// 足した理由：海のシェーダー（CapeSea）と標準の材質は、面の上の絵しか描けない。どの向きから見ても板に見えない、立体のもやには、「目から画素への線が、もやの中をどれだけ通るか」の計算が要るため。
// - もやは、中心と半径と濃さを持つ、丸いかたまりの集まり（Scripts/Cape/CapeMist が、時刻と風から計算して渡す）。丸いかたまりを線が通る量は、線と中心の距離だけで決まる（1回の計算）。それを全部足す。
// - 面は、カメラの方を向く3枚（奥・中・手前）。それぞれが、近い奥行きのかたまりだけを受け持つので、岩や滝の、手前と奥に、もやが分かれる。
// - ドット絵：濃さを 4段にし、段の間を、画面に固定した網点（2×2 の並び）でつなぐ。網点は動かない。動くのは、濃さの方。
// - 色の数字は、この Properties の1か所。
Shader "PixelCity/CapeMist"
{
    Properties
    {
        [NoScaleOffset] _Noise("むら（G を使う。CapeSea と同じ絵）", 2D) = "gray" {}
        [Header(Colour)]
        _MistLit("光の当たる所の色", Color) = (0.93,0.97,0.98,1)
        _MistShade("かげの色", Color) = (0.62,0.76,0.84,1)
        _MistLight("明るさ：環境光、太陽", Vector) = (1.15,0.55,0,0)
        _Warm("光の色みを受ける割合（0＝明るさだけ）", Range(0,1)) = 0.35
        _Steps("4つの段の、すけ具合（1＝すけない）", Vector) = (0.12,0.25,0.39,0.54)
        [Header(Shape)]
        _Thick("濃さ（倍）", Range(0,4)) = 1.0
        _Half("面の半分の大きさ：横、縦、奥行きの間（P）", Vector) = (1.65,1.30,0.30,0)
        _Billow("わき立つ形：むらの細かさ、ふちを崩す強さ、段の間の網点の幅（1＝ずっと網点）", Vector) = (0.085,0.82,0.45,0)
        _Lift("面のまん中の高さ（P）", Float) = 0.95
        _Dot("網点の1つの大きさ（世界のドット。画面では、1画素より小さくしない）", Float) = 0.85
        _IdColor("計るとき用（A 1＝段の番号と濃さ）", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define N 21
            CBUFFER_START(UnityPerMaterial)
                half4 _MistLit, _MistShade; float4 _MistLight, _Steps, _Half, _Billow, _IdColor; half _Warm; float _Thick, _Lift, _Dot;
            CBUFFER_END
            float4 _Puff[N], _PuffA[N], _MistC; TEXTURE2D(_Noise);
            struct A { float3 p : POSITION; float4 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; nointerpolation float3 k : TEXCOORD1; half fog : TEXCOORD2; };
            V Vert(A v)
            {
                V o; float one = _MistC.w; float3 c = _MistC.xyz + float3(0, _Lift * one, 0), f = -UNITY_MATRIX_V[2].xyz, eye = GetCameraPositionWS(); float dist = dot(c - eye, f); float3 to = normalize(c - eye);
                // 面は、もやのまん中へ向かう線に直角。奥・中・手前に、_Half.z ずつずらす
                float3 r = normalize(cross(float3(0, 1, 0), to)), u = cross(to, r); float3 w = c + r * (v.uv.x * _Half.x * one) + u * (v.uv.y * _Half.y * one) + to * (v.uv.z * _Half.z * one);
                o.wp = w; o.pos = TransformWorldToHClip(w); if (dist < 0.05) o.pos = float4(2, 2, 2, 1); float px = abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y * 0.5 / max(dist, 0.05) / 128.0; o.k = float3(max(1, round(px * _Dot)), v.uv.z, length(c - eye)); o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            half Sun(float3 p)
            {
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc = mul(_MainLightWorldToShadow[(int)ComputeCascadeIndex(p)], float4(p, 1)); sc.w = 1; return lerp(MainLightRealtimeShadow(sc), 1, GetMainLightShadowFade(p));
                #else
                    return 1;
                #endif
            }
            half4 Frag(V i) : SV_Target
            {
                float n = i.k.x; float2 cell = floor(i.pos.xy / n), at = (cell + 0.5) * n - i.pos.xy; float3 wp = i.wp + ddx(i.wp) * at.x + ddy(i.wp) * at.y, eye = GetCameraPositionWS(), d = normalize(wp - eye); Light sun = GetMainLight(); float one = _MistC.w, mid = i.k.z, gap = _Half.z * one; float sum = 0, lit = 0; float3 ax = normalize(cross(float3(0, 1, 0), d)), ay = cross(d, ax);
                [loop] for (int k = 0; k < N; k++)
                {
                    float3 c = _Puff[k].xyz - eye; float r2 = _Puff[k].w * _Puff[k].w, t = dot(c, d), m = dot(c, c) - t * t; float layer = (t - mid) / gap; layer = i.k.y > 0.5 ? saturate(layer) : i.k.y < -0.5 ? saturate(-layer) : saturate(1 - abs(layer)); float a = _PuffA[k].x * layer; if (a < 0.003 || m > r2 * 4) continue;
                    float3 near = d * t - c; float2 u = float2(dot(near, ax), dot(near, ay)) / _Puff[k].w; // かたまりの中の場所（むらは、かたまりと一緒に動く。かたまりごとに、違う所を読む）
                    float g = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u * _Billow.x + _PuffA[k].yz, 0).g * 0.65 + SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u * _Billow.x * 2.3 + _PuffA[k].zy, 0).g * 0.35;
                    float body = exp(-m / r2 * 1.5), e = a * max(0, body * 1.35 - (1 - g) * _Billow.y * (1 - body * 0.55)); sum += e; float3 h = c + sun.direction * (_Puff[k].w * 0.7); float th = dot(h, d); lit += e * exp(-(dot(h, h) - th * th) / r2 * 1.6) / max(body, 0.05);
                }
                sum *= _Thick; lit *= _Thick; clip(sum - 0.03); float lv = (1 - exp(-sum)) * 4.4; float2 q = cell - 2 * floor(cell * 0.5); float th = q.x < 0.5 ? (q.y < 0.5 ? 0.125 : 0.875) : (q.y < 0.5 ? 0.625 : 0.375); float fl = floor(lv), fr = saturate((lv - fl - 0.5) / _Billow.z + 0.5), s = min(fl + (fr > th ? 1 : 0), 4); clip(s - 0.5); half a = s < 1.5 ? _Steps.x : s < 2.5 ? _Steps.y : s < 3.5 ? _Steps.z : _Steps.w;
                // 明るさ：太陽の側のふちほど明るい（3段）。太陽の当たらない所は、かげの色
                half sh = Sun(wp - d * 0.02), side = saturate(0.5 + (lit - sum) / max(sum, 0.15) * 1.1); side = floor(side * 2.99) * 0.5; half up = saturate(0.35 + (wp.y - _MistC.y) / one * 0.45); half3 l = SampleSH(half3(0, 1, 0)) * _MistLight.x * lerp(0.86, 1.05, up) + sun.color * (_MistLight.y * sh * (0.45 + 0.75 * side)); l = lerp(dot(l, half3(0.30, 0.59, 0.11)).xxx, l, _Warm); half3 col = lerp(_MistShade.rgb, _MistLit.rgb, saturate(0.25 + 0.5 * side * (0.4 + 0.6 * sh) + 0.35 * up)) * l;
                if (_IdColor.a > 0.5) return half4(s * 0.25, a, i.k.y * 0.5 + 0.5, 1); return half4(MixFogColor(col * a, unity_FogColor.rgb * a, i.fog), a);
            }
            ENDHLSL
        }
    }
}
