// 2027-01-02（指示：Phase 4 試し9 絵の作り方）：草木のシェーダー（PlantMix）の写し。試し用のシーン（Cape_T10_Style）だけに使う。形・風・光の式は、PlantMix と同じ。違う所は「試し9」と書いた行（光を段に分ける、輪郭の線、色のまとめ、向きの絵の w に「葉」の印）。
Shader "PixelCity/CapeStylePlant"
{
    Properties
    {
        [MainTexture] _BaseMap("絵", 2D) = "white" {}
        [MainColor] _BaseColor("色", Color) = (1,1,1,1)
        _Cutoff("切り抜きの境", Range(0,1)) = 0.5
        _Wrap("葉：光の回りこみ", Range(0,1)) = 0.5
        _WrapSolid("幹・枝・草の下地：光の回りこみ", Range(0,1)) = 0.12
        _Through("葉を通る光", Range(0,2)) = 0.7
        _Ambient("環境光の強さ", Range(0,3)) = 1
        _ShadeLeft("葉：影の中に残る太陽の光", Range(0,1)) = 0.28
        _Round("葉のかたまりの丸み（光の付き方）", Range(0,2)) = 0.7
        [Header(Wind)]
        _WindTree("木全体のしなり（倍）", Range(0,4)) = 1
        _WindLimb("枝ごとの揺れ（倍）", Range(0,4)) = 1
        _WindLeaf("葉のごく小さい揺れ（倍）", Range(0,4)) = 1
        _WindGrass("草の倒れ方（倍）", Range(0,4)) = 1
        _WaveLight("草・地面：風の波が通る所の明るさ", Range(0,1)) = 0.3
        [Header(Ground and screen AO)]
        _AoKeep("画面の陰影の効果を受ける割合", Range(0,1)) = 0.3
        [Toggle(_GROUND)] _Ground("草地の地面（1枚の絵）", Float) = 0
        _IdColor("計るとき用の色（A が 0 なら、使わない）", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseMap_TexelSize;
            half4 _BaseColor;
            half _Cutoff, _Wrap, _WrapSolid, _Through, _Ambient, _ShadeLeft, _Round;
            half _WindTree, _WindLimb, _WindLeaf, _WindGrass, _WaveLight, _AoKeep, _Ground;
            half4 _IdColor;
        CBUFFER_END
        float4 _PixelWind;      // (強さ, 時間, 突風の強さ, 丸めの単位)  PixelWind.cs
        float4 _PixelWindDir;   // (向き x, 向き z, 波の速さ, 波の間隔)

        struct A
        {
            float3 p     : POSITION;    // 付く所（形は頂点そのもの。板は中心か根元。枝に沿う板は軸の上の点）
            float3 n     : NORMAL;
            half4  c     : COLOR;       // rgb 色の倍率（0〜1 が 0〜2倍）、a 空の見える割合
            float4 uv    : TEXCOORD0;   // xy 絵の場所、zw 板を広げる量（横・縦。マス。枝に沿う板は、z だけ＝軸と直角）
            float4 w     : TEXCOORD1;   // x 木全体のしなり（ドット。草は、先の倒れる量）、y 枝の揺れ（ドット）、z 葉の揺れ（ドット）、w 位相（0〜1）
            float4 limb  : TEXCOORD2;   // xyz 枝の付け根（オブジェクトの座標。草は、x に背丈〔マス〕）、w 遅れ（秒）
            float4 axis  : TEXCOORD3;   // xyz 枝の向き（カメラを向く板では、x に、手前へふくらませる量〔マス〕）、w 種類
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        // 種類：0 形（幹・枝）、1 カメラを向く板、2 縦の軸のまわりだけ向く板、3 軸に沿う板（つる・垂れる草）、4 枝に沿う板（横から見えるときだけ。上下を保つ）、5 カメラを向く板（枝がこちらかむこうを向くときだけ）、6 草（2 と同じ向け方。揺れが草の式）

        float BendAt(float2 xz, float t)
        {
            float x = dot(xz, _PixelWindDir.xy), wl = max(_PixelWindDir.w, 0.01);
            float w = sin(TWO_PI * (x - _PixelWindDir.z * t) / wl), g = sin(TWO_PI * (x - _PixelWindDir.z * t * 0.8) / (wl * 4.3));
            return (1.0 + _PixelWind.z * pow(max(g, 0.0), 4.0)) * (0.35 + 0.65 * w);
        }

        // 位置と法線。grass：草の倒れ方（0〜1 くらい。明るさに使う）
        void Place(A v, out float3 pos, out float3 nrm, out float3 centre, out half grass)
        {
            pos = 0; centre = 0;
            float kind = v.axis.w; float3 p = TransformObjectToWorld(v.p); nrm = TransformObjectToWorldDir(v.n); grass = 0;
            float3 R = UNITY_MATRIX_V[0].xyz, U = UNITY_MATRIX_V[1].xyz, F = -UNITY_MATRIX_V[2].xyz, up = float3(0, 1, 0);
            float3 fl = float3(F.x, 0, F.z); if (dot(fl, fl) < 1e-5) fl = float3(U.x, 0, U.z); float3 side = normalize(cross(up, fl));
            float s = _PixelWind.x, t = _PixelWind.y; float3 dir = float3(_PixelWindDir.x, 0, _PixelWindDir.y); const float D = 1.0 / 128.0;

            if (kind > 5.5)     // 草花の株：群れのまん中の位置の風。大きい波のなかに、細かい波（間隔が 0.3倍。向きと速さは同じ）。種類 7（地面）は、形を動かさず、波の強さだけを出す
            {
                bool ground = kind > 6.5; float2 at = ground ? p.xz : p.xz + v.limb.yz;
                centre = p; float3 q = ground ? p : p + side * v.uv.z + up * v.uv.w; float k = ground ? 0 : v.w.x;
                if (s > 0)
                {
                    float x = dot(at, _PixelWindDir.xy), wl = max(_PixelWindDir.w, 0.01), b = BendAt(at, t);
                    float r = sin(TWO_PI * ((x - _PixelWindDir.z * t) / (wl * 0.3) + v.w.w * 0.35));
                    b = b * 0.72 + r * (0.16 + 0.16 * saturate(b)); grass = saturate(b) * s;
                    if (k > 0) { float a = b * k * D * s * _WindGrass, h = max(v.limb.x, 1e-3); a = clamp(a, -h * 0.8, h * 0.8); q += dir * a; q.y -= h - sqrt(max(h * h - a * a, 0.0)); }
                }
                pos = q; return;
            }
            if (s > 0)
            {
                float bt = BendAt(UNITY_MATRIX_M._m03_m23, t); float3 lp = TransformObjectToWorld(v.limb.xyz); float bl = BendAt(lp.xz, t - v.limb.w), bv = BendAt(lp.xz, t - v.limb.w - 0.45);
                float f = sin(TWO_PI * (t * 0.7 + v.w.w)) * v.w.z * _WindLeaf;
                p += dir * ((v.w.x * _WindTree * bt + v.w.y * _WindLimb * bl + f) * D * s); p.y += (-0.45 * v.w.y * _WindLimb * bv + 0.6 * f) * D * s;
            }
            centre = p; float2 o = v.uv.zw;
            if (kind < 0.5) { }
            else if (kind < 1.5) { nrm = normalize(nrm + (R * o.x + U * o.y) * (_Round * 128.0 / 11.0)); p += R * o.x + U * o.y - F * v.axis.x; }
            else if (kind < 2.5) p += side * o.x + up * o.y;
            else
            {
                float3 ax = TransformObjectToWorldDir(v.axis.xyz); float2 h = ax.xz; float turn = abs(dot(h, side.xz)) / max(length(h), 1e-4);
                if (kind < 3.5) p += normalize(cross(F, ax) + side * 1e-4) * o.x;
                else if (kind < 4.5) { float3 q = normalize(cross(ax, F) + U * 1e-4); if (dot(q, U) < 0) q = -q; p += q * (o.x * smoothstep(0.28, 0.55, turn)); }
                else p += (R * o.x + U * o.y) * (1.0 - smoothstep(0.55, 0.85, turn));
            }
            pos = p;
        }
        half4 Pic(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma shader_feature_local _GROUND
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct V
            {
                float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 light : TEXCOORD1; half4 tint : TEXCOORD4; float3 at : TEXCOORD5; half3 nrm : TEXCOORD6; /* 試し9 */
                #if defined(_GROUND)
                    float4 wp : TEXCOORD2; half4 sun : TEXCOORD3;   // xyz 場所、w 風の波／太陽の分（影を掛ける前）
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            #include "CapeStyle.hlsl"
            half SunShadow(float3 p)
            {
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc = mul(_MainLightWorldToShadow[(int)ComputeCascadeIndex(p)], float4(p, 1)); sc.w = 1; return lerp(MainLightRealtimeShadow(sc), 1, GetMainLightShadowFade(p));
                #else
                    return 1;
                #endif
            }

            V Vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p, n, c; half g; Place(v, p, n, c, g); o.pos = TransformWorldToHClip(p); o.uv = v.uv.xy;
                bool leaf = v.axis.w > 0.5; half wrap = leaf ? _Wrap : _WrapSolid, ao = v.c.a;
                // 太陽：影は、かたまりの中心を、太陽のほうへ少し寄せた所で読む（自分の影を、自分に落とさない）。地面は、画素ごとに読む
                Light sun = GetMainLight(); half sh = 1;
                #if !defined(_GROUND)
                    sh = SunShadow(lerp(c, p, 0.5) + sun.direction * (leaf ? 0.085 : 0.02) + (leaf ? 0 : n * 0.012));
                #endif
                if (leaf) sh = lerp(_ShadeLeft, 1, sh);
                half nl = saturate((dot(n, sun.direction) + wrap) / (1 + wrap)); half3 view = normalize(GetWorldSpaceViewDir(p));
                half back = leaf ? _Through * pow(saturate(dot(view, -sun.direction) * 0.5 + 0.5), 3) * 0.6 : 0;
                half3 l = SampleSH(n) * _StyleShade.rgb * (_Ambient * ao), day = sun.color * (nl * lerp(0.55, 1, ao) + back * ao);
                #if !defined(_GROUND)
                    l += day * sh;
                #endif
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                    InputData inputData = (InputData)0; inputData.positionWS = c; float2 suv = o.pos.xy / max(o.pos.w, 1e-4) * 0.5 + 0.5; suv.y = _ProjectionParams.x < 0 ? 1 - suv.y : suv.y; inputData.normalizedScreenSpaceUV = saturate(suv);
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light a = GetAdditionalLight(lightIndex, c); l += a.color * (a.distanceAttenuation * saturate((dot(n, a.direction) + 0.6) / 1.6));
                    LIGHT_LOOP_END
                #endif
                half3 tint = v.c.rgb * 2 * _BaseColor.rgb * 0.96; half fog = ComputeFogFactor(o.pos.z);
                #if defined(_GROUND)
                    o.light = half4(l, fog); o.sun = half4(day, 1); o.wp = float4(p, g); o.tint = half4(tint, 0);
                #else
                    o.light = half4(l, fog); o.tint = half4(tint, _WaveLight * g); // 試し9：絵の色の倍率と、風の波の明るさは、段に分けたあとに掛ける
                #endif
                o.at = p; o.nrm = n;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half4 t = Pic(i.uv); half3 l = i.light.rgb; half wave = i.tint.a;
                #if defined(_GROUND)
                    float3 q = i.wp.xyz; q.xz = (floor(q.xz * 128.0) + 0.5) / 128.0; Light sun = GetMainLight(); half sh = lerp(_ShadeLeft, 1, SunShadow(q + float3(0, 0.012, 0) + sun.direction * 0.02));
                    l = l + i.sun.rgb * sh; wave = _WaveLight * smoothstep(t.a - 0.06, t.a + 0.06, i.wp.w);
                #else
                    clip(t.a - _Cutoff);
                #endif
                if (_IdColor.a > 0.5) return half4(_IdColor.rgb, 1);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    l *= lerp(1, GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos)).directAmbientOcclusion, _AoKeep);
                #endif
                // 試し9
                #if defined(_GROUND)
                    half th = StyleDither(i.wp.xz * 128.0); bool leaf = false;
                #else
                    half th = StyleDither(i.uv * _BaseMap_TexelSize.zw); bool leaf = true;
                #endif
                if (_StyleShow.x > 0.5) return half4((_StyleShow.x > 1.5 ? 0.5 : StyleLum(l) * _StyleShow.y).xxx, 1);
                half3 albedo = t.rgb * i.tint.rgb, c = albedo * l * (StyleSteps(StyleLum(l), th) * (1 + wave)); c = StyleLine(c, albedo, StyleLines(i.pos, i.at, normalize(i.nrm), leaf)); return half4(StyleSnap(MixFog(c, i.light.a), th), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); float3 p, n, c; half g; Place(v, p, n, c, g);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 L = normalize(_LightPosition - p);
                #else
                    float3 L = _LightDirection;
                #endif
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, v.axis.w > 0.5 ? L : n, L))); o.uv = v.uv.xy; return o;
            }
            half4 Frag(V i) : SV_Target { clip(Pic(i.uv).a + _Ground - _Cutoff); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 p, n, c; half g; Place(v, p, n, c, g); o.pos = TransformWorldToHClip(p); o.uv = v.uv.xy; return o; }
            half Frag(V i) : SV_Target { clip(Pic(i.uv).a + _Ground - _Cutoff); return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half3 n : TEXCOORD1; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 p, n, c; half g; Place(v, p, n, c, g); o.pos = TransformWorldToHClip(p); o.uv = v.uv.xy; o.n = n; return o; }
            half4 Frag(V i) : SV_Target { clip(Pic(i.uv).a + _Ground - _Cutoff); return half4(normalize(i.n), 1 - _Ground); /* 試し9：w に、葉の印 */ }
            ENDHLSL
        }
    }
}
