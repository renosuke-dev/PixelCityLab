// 2027-01-02（指示：Phase 4 試し9 絵の作り方）：CapeDusk の _LAMP（ランタンと窓の光が、地面・壁などに当たる所）の写し。試し用のシーン（Cape_T10_Style）の、案 1〜3 だけに使う。
// 明かりの場所・色・強さ・届く広さは、CapeDusk と同じ。違う所は、明るさを 4段に分けて、段の境を、陸の物と同じ網点でつなぐ所だけ（陸に当たる光の明暗なので）。
Shader "PixelCity/CapeStyleLamp"
{
    Properties
    {
        _Light("光の色", Color) = (1.0,0.62,0.24,1)
        _Power("強さ", Float) = 1
        [HideInInspector] _Src("Src", Float) = 1
        [HideInInspector] _Dst("Dst", Float) = 0
        [HideInInspector] _ZT("ZTest", Float) = 4
        [HideInInspector] _ZW("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            ZTest [_ZT]
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CapeStyle.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Light; float _Power;
            CBUFFER_END
            float4 _CapeLampA, _CapeLampB, _CapeOn0, _CapeOn1;
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 d : TEXCOORD0; float4 uv : TEXCOORD1; float3 ax : TEXCOORD2; };
            V Vert(A v)
            {
                V o; o.uv = v.uv; o.ax = 0;
                float id = v.uv.w; float3 w = TransformObjectToWorld(v.p), eye = GetCameraPositionWS(); float R = id < 0.5 ? _CapeLampA.y * v.uv.z : v.uv.z, on = id < 0.5 ? _CapeLampA.x : _CapeLampA.w * (id < 4.5 ? _CapeOn0[(int)(id - 0.5)] : _CapeOn1[(int)(id - 4.5)]), d = distance(eye, w); o.d = w; o.ax = v.n; o.uv = float4(0, 0, R, on * (id < 0.5 ? 1 : -0.8)); /* 窓は、ランタンより弱い */
                if (abs(on) < 0.003 || dot(w - eye, -UNITY_MATRIX_V[2].xyz) < -R) o.pos = float4(2, 2, 2, 1); else if (d < R * 1.25) { o.pos = float4(v.uv.xy, UNITY_NEAR_CLIP_VALUE, 1); } else { float s = R * d / sqrt(d * d - R * R); o.pos = TransformWorldToHClip(w + (UNITY_MATRIX_V[0].xyz * v.uv.x + UNITY_MATRIX_V[1].xyz * v.uv.y) * s * 1.05); }
                return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float raw = LoadSceneDepth(uint2(i.pos.xy)); clip(raw == UNITY_RAW_FAR_CLIP_VALUE ? -1 : 1); float3 q = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(i.pos), raw, UNITY_MATRIX_I_VP), n = LoadSceneNormals(uint2(i.pos.xy)); clip(q.y - 0.3 / 128.0); /* 海の面より下には、当てない（水面の映り込みは、別に描く） */ q = (floor(q * 128.0) + 0.5) / 128.0; float3 e = i.d - q; bool win = i.uv.w < 0; float pow1 = abs(i.uv.w);
                float3 g = e; g.y *= win ? 0.7 : 0.5; /* 足もとまで、よく届くように、縦の距離を縮める */ float r = length(g) / i.uv.z; clip(1 - r); float a = 1 - r * r; a = a * a; float3 l = e / max(length(e), 1e-4); float nl = dot(n, n) > 0.25 ? saturate(dot(normalize(n), l) * 0.75 + 0.25) : 0.6; if (win) { float f = dot(-e, i.ax); a *= smoothstep(-0.03, 0.02, f); /* 窓の内がわ（うしろの壁の中）へは、もれない */ nl = max(nl, 0.55); } else a *= smoothstep(0.045, 0.085, length(e)); /* 明かりそのものは、のぞく */
                float s = a * nl * pow1 * _Power; clip(s - 0.004);
                // 4段に分ける。網点の点の大きさは、奥行きから決める（ドットの升目は、面に貼り付いている）
                float dot1 = max(1, exp2(ceil(log2(LinearEyeDepth(raw, _ZBufferParams) * 2 / (UNITY_MATRIX_P._m11 * sign(UNITY_MATRIX_P._m11) * _ScreenParams.y) * 128.0 * _StyleDot.x)))); float k = s * 4, f = floor(k); s = (f + (saturate((k - f - 0.5) / 0.5 + 0.5) > StyleAmi(floor(StylePlane(q, n) / dot1)) ? 1 : 0)) / 4; clip(s - 0.01); return float4(_Light.rgb * s, 0);
            }
            ENDHLSL
        }
    }
}
