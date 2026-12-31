// 2026-12-30（指示：Phase 4 段1 その4a 光）：Claude Code が書いた。岬のシーンの、日没直後の光だけに使う。標準と海辺の町には、入れない。
// 足した理由：今ある空（Skybox/Panoramic＋計算で作る絵）では、①見下ろす固定アングルの画面に、水平線と夕日を入れられない（空を、画面の傾きの分だけ、下げて写す必要がある）、②色の帯の境を、画面のドットでそろえた、ぎざぎざと網点にできない、③同じ空の色へ、遠い物を寄せられない、ため。
// 1つのシェーダーを、4つの使い方で使う：
// - _SKY：空と、沖の海（水平線の下）、夕日、雲、沖の海の光の道。
// - _HAZE：遠くのもや。カメラのすぐ前の面1枚。画面の奥行きの絵を読み、遠い物ほど、その画素の空の色へ寄せる（3段。なめらかにしない）。空には、かけない。
// - _BEAM：灯台の光の帯。軸に沿った細長い面。いつもカメラの方を向く。先へ行くほど、うすく、広い。カメラの方を向くほど、弱い。
// 2026-12-31（段1 その5、段2 その1c）：_BEAM は、うしろに空か海がある画素では、そのままの濃さ、物（木・崖・建物・草地）がある画素では、_DuskBeam 倍に弱める（灯室から 1P ほどは、そのまま）。画面の奥行きの絵から、うしろの物の高さを求める。濃さの段は、幅の向きだけ（帯に沿う）。長さの向きは、段をなくした。_SKY に、遠くの岬と、沖の小さな岩（下の Far）を足した。
// - _LAMP：ランタンと窓の光が、地面・壁・階段などに当たる所（段2 その4。2027-01-01）。
// - _GLOW：明かりのにじみ（灯室のまわりの光の輪、窓の外の壁と地面に、もれる光）。4段。
// 値は、Scripts/Cape/CapeDusk.cs が渡す（_Dusk で始まる値）。色は、この Properties の1か所。
Shader "PixelCity/CapeDusk"
{
    Properties
    {
        [NoScaleOffset] _Noise("むら（CapeSea と同じ絵）", 2D) = "gray" {}
        [Header(Sky bands from the horizon up)]
        _B0("帯1 水平線", Color) = (1.05,0.66,0.34,1)
        _B1("帯2", Color) = (0.84,0.40,0.25,1)
        _B2("帯3", Color) = (0.60,0.245,0.255,1)
        _B3("帯4", Color) = (0.37,0.155,0.27,1)
        _B4("帯5", Color) = (0.215,0.105,0.245,1)
        _B5("帯6", Color) = (0.125,0.076,0.200,1)
        _B6("帯7", Color) = (0.088,0.066,0.168,1)
        _B7("帯8 上", Color) = (0.064,0.054,0.140,1)
        _BandA("帯の境の高さ（度）1〜4", Vector) = (1.3,3.4,6.2,9.8)
        _BandB("帯の境の高さ（度）5〜7、太陽の反対側で、上の帯へずれる量", Vector) = (14.5,20.5,28,3.2)
        _Edge("境：ぎざぎざの強さ、網点の幅、太陽のまわりで下の帯へずれる量、その広がり（度）", Vector) = (0.30,0.42,2.6,9)
        _Cloud("雲：横の細かさ、縦の細かさ、多さ、流れる速さ", Vector) = (0.0105,0.060,0.62,0.00035)
        _CloudLit("雲の、太陽の側の色", Color) = (0.74,0.31,0.28,1)
        _CloudDim("雲の、反対の側の色", Color) = (0.20,0.118,0.27,1)
        [Header(Sun and far sea)]
        _Sun("夕日の色", Color) = (2.05,1.42,0.74,1)
        _S0("沖の海 水平線", Color) = (0.36,0.165,0.20,1)
        _S1("沖の海 2", Color) = (0.165,0.092,0.185,1)
        _S2("沖の海 3", Color) = (0.112,0.080,0.178,1)
        _S3("沖の海 4", Color) = (0.082,0.070,0.154,1)
        _S4("沖の海 5 下", Color) = (0.064,0.058,0.128,1)
        _SeaB("沖の海の帯の境（水平線からの下がり。度）", Vector) = (0.9,2.6,5.5,11)
        _FarPath("沖の海の光の道：幅（夕日の半径の何倍か）、広がり、消え始める・消える下がり（度）", Vector) = (0.62,0.05,13,22)
        _Gold("光の道の色（内）", Color) = (1.22,0.70,0.34,1)
        _Gold2("光の道の色（外）", Color) = (0.72,0.33,0.22,1)
        _FarCol("遠くの岬と沖の岩の、もやがないときの色", Color) = (0.070,0.050,0.115,1)
        [Header(Haze)]
        _HazeCol("もやに混ぜる色（A＝空の色との割合）", Color) = (0.22,0.135,0.27,0.45)
        [Header(Beam and glow)]
        _Light("光の色", Color) = (1.0,0.62,0.24,1)
        _Power("強さ", Float) = 1
        _Shape("にじみの形：0 丸、1 角の丸い四角", Float) = 0
        [HideInInspector] _Src("Src", Float) = 1
        [HideInInspector] _Dst("Dst", Float) = 0
        [HideInInspector] _ZT("ZTest", Float) = 4
        [HideInInspector] _ZW("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "PreviewType" = "Skybox" "IgnoreProjector" = "True" }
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
            #pragma shader_feature_local _SKY _HAZE _BEAM _GLOW _LAMP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            TEXTURE2D(_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _B0, _B1, _B2, _B3, _B4, _B5, _B6, _B7, _BandA, _BandB, _Edge, _Cloud, _CloudLit, _CloudDim, _Sun, _S0, _S1, _S2, _S3, _S4, _SeaB, _FarPath, _Gold, _Gold2, _FarCol, _HazeCol, _Light; float _Power, _Shape;
            CBUFFER_END
            float4x4 _DuskTurn;   // 世界の向き → 空の向き（固定アングルでは、空を、画面に入る高さまで下げる）
            float4 _DuskSun;      // 太陽の方位（世界の x・z）、半径（度）、水平線からの高さ（度）
            float4 _DuskView;     // 空の高さの倍率（固定アングルは、狭い画面に全部の帯を入れる）、画面のドットの大きさ（画素）、時刻（秒）、光の帯の弱まり
            float4 _DuskFar;      // 遠くの岬と沖の岩：大きさ（倍）、岬の長さ（倍）、もやの濃さ（岬、岩。0〜1）
            float _DuskBeam;      // 灯台の光の帯の、物の手前での濃さ（空と海の上に対する割合。0〜1）
            float4 _DuskFar2;     // 岬の左の端（下の Ridge の番号。固定アングルは、崖のうしろまで続ける）
            float4 _DuskBack, _DuskSlide; // 固定アングルのズームとパン（段2 その1b）：空は、台の奥の縁の所に立てた絵として写す。Back：見る向きと、その絵までの、今の奥行き（マス）。Slide：基準の位置からのカメラのずれ（マス）、w＝1 で使う
            float4 _DuskHaze, _DuskHazeA; // もやの始まる奥行き（1〜3段。マス）、段ごとの濃さ
            float4 _CapeLampA, _CapeLampB, _CapeOn0, _CapeOn1; // 段2 その4：Scripts/Cape/CapeLamps が渡す。A：ランタンの明るさ、届く半径（マス）、輪のゆらぎ、窓からもれる光。B.z：時刻。On0・On1：建物ごとの、窓の点きぐあい
            struct A { float3 p : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 d : TEXCOORD0; float4 uv : TEXCOORD1; float3 ax : TEXCOORD2; };
            float Hash(float k) { return frac(sin(k * 12.9898 + 4.137) * 43758.5453); }
            float Ami(float2 c) { c -= 2 * floor(c * 0.5); return c.x < 0.5 ? (c.y < 0.5 ? 0.125 : 0.875) : (c.y < 0.5 ? 0.625 : 0.375); }
            V Vert(A v)
            {
                V o; o.uv = v.uv; o.ax = 0;
            #if defined(_SKY)
                o.d = v.p; o.pos = TransformObjectToHClip(v.p);
            #elif defined(_HAZE)
                o.pos = float4(v.uv.xy, UNITY_NEAR_CLIP_VALUE, 1); float4 w = mul(UNITY_MATRIX_I_VP, float4(v.uv.xy, UNITY_NEAR_CLIP_VALUE, 1)); o.d = w.xyz / w.w - GetCameraPositionWS(); if (_ProjectionParams.x < 0) o.pos.y = -o.pos.y;
            #elif defined(_BEAM)
                float3 w = TransformObjectToWorld(v.p), ax = normalize(TransformObjectToWorldDir(v.n)); o.ax = ax; float3 side = normalize(cross(ax, GetCameraPositionWS() - w)); w += side * (v.uv.x * v.uv.z); o.uv.x = v.uv.x * v.uv.z; /* 幅で割るのは、画素ごと（先へ広がる面で、横の場所が、三角形の境で折れないように） */ o.d = w; o.pos = TransformWorldToHClip(w);
            #elif defined(_LAMP)
                // 明かり1つ＝四角1枚。まん中 v.p、uv：xy 角、z 半径（ランタンは、_CapeLampA.y の何倍か。窓は、マス）、w 0＝ランタン、1〜＝窓（建物の番号）。n：窓の外への向き
                float id = v.uv.w; float3 w = TransformObjectToWorld(v.p), eye = GetCameraPositionWS(); float R = id < 0.5 ? _CapeLampA.y * v.uv.z : v.uv.z, on = id < 0.5 ? _CapeLampA.x : _CapeLampA.w * (id < 4.5 ? _CapeOn0[(int)(id - 0.5)] : _CapeOn1[(int)(id - 4.5)]), d = distance(eye, w); o.d = w; o.ax = v.n; o.uv = float4(0, 0, R, on * (id < 0.5 ? 1 : -0.8)); /* 窓は、ランタンより弱い */
                if (abs(on) < 0.003 || dot(w - eye, -UNITY_MATRIX_V[2].xyz) < -R) o.pos = float4(2, 2, 2, 1); else if (d < R * 1.25) { o.pos = float4(v.uv.xy, UNITY_NEAR_CLIP_VALUE, 1); } else { float s = R * d / sqrt(d * d - R * R); o.pos = TransformWorldToHClip(w + (UNITY_MATRIX_V[0].xyz * v.uv.x + UNITY_MATRIX_V[1].xyz * v.uv.y) * s * 1.05); }
            #else
                float3 w = TransformObjectToWorld(v.p); if (_Shape < 0.5 && v.uv.w > 0) { /* ランタンの輪：明るさだけが、1秒に 3.3回まで、−1・0・＋1 段に変わる（ランタンごとに、時刻をずらす） */ float h = Hash(floor(_CapeLampB.z * 3.3 + v.uv.w * 7.13) + v.uv.w * 3.7); o.ax = float3((h < 0.33 ? -1 : h < 0.67 ? 0 : 1) * _CapeLampA.z, _CapeLampA.x - 1, 0); w += normalize(GetCameraPositionWS() - w) * 0.09; } if (v.uv.z > 0 && _Shape < 0.5) w += (UNITY_MATRIX_V[0].xyz * v.uv.x + UNITY_MATRIX_V[1].xyz * v.uv.y) * v.uv.z; o.d = w; o.pos = TransformWorldToHClip(w);
            #endif
                return o;
            }
            float4 Band(float i) { return i < 1 ? _B0 : i < 2 ? _B1 : i < 3 ? _B2 : i < 4 ? _B3 : i < 5 ? _B4 : i < 6 ? _B5 : i < 7 ? _B6 : _B7; }
            float4 SeaBand(float i) { return i < 1 ? _S0 : i < 2 ? _S1 : i < 3 ? _S2 : i < 4 ? _S3 : _S4; }
            float Seg(float x, float a, float b) { return saturate((x - a) / (b - a)); }
            // 空の高さ（度）と、太陽からの方位の差（度）→ 帯の番号（小数つき）
            float BandAt(float e, float a, float near) { float t = Seg(e, 0, _BandA.x) + Seg(e, _BandA.x, _BandA.y) + Seg(e, _BandA.y, _BandA.z) + Seg(e, _BandA.z, _BandA.w) + Seg(e, _BandA.w, _BandB.x) + Seg(e, _BandB.x, _BandB.y) + Seg(e, _BandB.y, _BandB.z); return t + _BandB.w * smoothstep(12, 150, abs(a)) - _Edge.z * near; }
            // 見る向き → x 太陽からの方位の差（度）、y 高さ（度）
            float2 SkyAt(float3 d) { if (_DuskSlide.w > 0.5) d = d * (_DuskBack.w / max(dot(_DuskBack.xyz, d), 1e-3)) + _DuskSlide.xyz; /* 今のカメラから見て、空の絵のどこか → 基準の位置から見た向き */ d = normalize(mul((float3x3)_DuskTurn, d)); float2 s = _DuskSun.xy, h = d.xz; return float2(atan2(s.x * h.y - s.y * h.x, dot(s, h)), asin(clamp(d.y, -1, 1))) * 57.29578; }
            float Near(float2 q) { float2 k = float2(q.x, (q.y - _DuskSun.w)); return exp(-length(k) / _Edge.w); }
            float3 Smooth(float2 q) { float e = q.y * _DuskView.x; if (e < 0) { float u = Seg(-e, 0, _SeaB.x) + Seg(-e, _SeaB.x, _SeaB.y) + Seg(-e, _SeaB.y, _SeaB.z) + Seg(-e, _SeaB.z, _SeaB.w), f0 = floor(u); return lerp(SeaBand(f0), SeaBand(f0 + 1), u - f0).rgb; } float t = clamp(BandAt(e, q.x, Near(q)), 0, 6.99), f = floor(t); return lerp(Band(f), Band(f + 1), t - f).rgb; }

            // ---- 遠くの岬と、沖の岩 ---- 場所は、夕日のまん中からの度（固定アングルの大きさ。左が正）。絵は、画面のドットのまん中で計算するので、動かない
            static const float Ridge[13] = { 0.20, 0.38, 0.42, 0.43, 0.56, 0.59, 0.58, 0.68, 0.74, 0.73, 0.77, 0.76, 0.78 }, Behind[13] = { 0, 0, 0.45, 0.58, 0.61, 0.75, 0.78, 0.77, 0.88, 0.91, 0.90, 0.94, 0.94 };
            static const float4 Isle[3] = { float4(2.92, -1.04, 0.27, 0.34), float4(2.36, -0.92, 0.17, 0.21), float4(1.93, -1.20, 0.10, 0.13) };  // まん中、水ぎわの高さ、幅の半分、高さ
            float RidgeAt(int a) { return a < 13 ? Ridge[min(a, 12)] : 0.58 + 0.26 * Hash(a * 3.7 + 2); }
            float BehindAt(int a) { return a < 13 ? Behind[min(a, 12)] : RidgeAt(a) + 0.05 + 0.15 * Hash(a * 5.3 + 7); }
            float3 FarMix(float2 q, float k) { return lerp(_FarCol.rgb, lerp(Smooth(float2(q.x, 0.5)), _HazeCol.rgb, _HazeCol.a), k); }
            void Far(inout float3 c, float2 q, float th)
            {
                float2 p = q / _DuskFar.x; if (p.y >= 0)
                {
                    float last = _DuskFar2.x, u = (p.x - 2.30) / (4.4 * _DuskFar.y) * 12; if (u < 0 || u > last) return; float2 st = float2(floor(u * 5), 0); float h1 = 0.030 * (Hash(st.x) - 0.5) + 0.05 * (Hash(floor(u * 1.7) + 9) - 0.5), k = min(u, last - 0.01); int a = (int)k; float f = lerp(RidgeAt(a), RidgeAt(a + 1), smoothstep(0.25, 0.75, k - a)) + h1, b = lerp(BehindAt(a), BehindAt(a + 1), smoothstep(0.25, 0.75, k - a)) + h1 * 0.6, z = 1 - _DuskFar.z, end = smoothstep(last, last - 1.8, u); f *= end; b *= end;
                    // 3段：奥の尾根（いちばんうすい）、手前の岬、岬の下の方（海の近くの、もや）
                    if (p.y < f) c = FarMix(q, 1 - z * (p.y + (th - 0.5) * 0.12 < 0.15 ? 0.70 : 1)); else if (p.y < b) c = FarMix(q, 1 - z * 0.52); return;
                }
                for (int j = 0; j < 3; j++)
                {
                    float4 r = Isle[j]; float x = (p.x - r.x) / r.z, y = (p.y - r.y) / r.w; if (abs(x) > 1.25 || y < -0.16 || y > 1.2) continue; float top = (1 - pow(abs(x + 0.18 * (j - 1)), 1.7)) * (0.86 + 0.28 * Hash(floor(x * 4) + j * 7));
                    if (y >= 0 && y < top) c = FarMix(q, 1 - (1 - _DuskFar.w) * (x + (th - 0.5) * 0.3 < -0.25 && y > top * 0.35 ? 0.74 : 1)); /* 夕日の側の面は、明るい */ else if (y < 0 && abs(x) < 1.12 && Hash(floor(x * 6) + j * 5) > 0.3) c = lerp(c, FarMix(q, 0.75), 0.40); /* 水ぎわの線 */
                }
            }

            float4 Frag(V i) : SV_Target
            {
            #if defined(_SKY)
                float n = _DuskView.y; float2 cell = floor(i.pos.xy / n), at = (cell + 0.5) * n - i.pos.xy; float2 q = SkyAt(i.d + ddx(i.d) * at.x + ddy(i.d) * at.y); float e = q.y * _DuskView.x, near = Near(q), th = Ami(cell), tm = _DuskView.z; float4 nz = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_PointRepeat, (floor(cell * float2(0.34, 1)) + 0.5) / 128.0, 0);
                if (e >= 0)
                {
                    float t = BandAt(e, q.x, near) + (nz.g - 0.5) * _Edge.x, f = floor(t), fr = saturate((t - f - 0.5) / _Edge.y + 0.5); float s = clamp(f + (fr > th ? 1 : 0), 0, 7); float3 c = Band(s).rgb;
                    // 雲：横に長い帯。下のふちほど明るい
                    float2 u = float2(q.x * _Cloud.x + tm * _Cloud.w, e * _Cloud.y); float m = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u, 0).b * 0.62 + SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u * float2(2.7, 2.1) + 0.37, 0).b * 0.38, thin = saturate((e - 1.2) / 3) * saturate((30 - e) / 12); float body = (m - lerp(1.02, _Cloud.z, thin)) * 9 + (nz.r - 0.5) * 0.5;
                    if (body > th * 0.9) { float under = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u - float2(0, 0.045), 0).b * 0.62 + 0.19; float3 lit = lerp(_CloudDim.rgb, _CloudLit.rgb, saturate(exp(-abs(q.x) / 38) * 1.15)); c = lerp(c, lit * (under < _Cloud.z ? 1.25 : 0.80), body > 0.9 + th * 0.9 ? 0.85 : 0.50); }
                    // 夕日：水平線に、半分沈んだ円と、そのまわりの明るい輪（2段）
                    float r = length(float2(q.x, q.y - _DuskSun.w)) / _DuskSun.z; if (r < 1) c = _Sun.rgb; else if (r < 1.45 + 0.2 * th) c = lerp(c, _Sun.rgb * 0.62, 0.75); else if (r < 2.1 + 0.6 * th) c = lerp(c, _B0.rgb, 0.55); Far(c, q, th); return float4(c, 1);
                }
                // 沖の海：下ほど暗い。横長の細い波。夕日の下に、光の道
                float dp = -e, row = floor(dp < 1.2 ? dp * 5 : 6 + (dp - 1.2) * 2.4), sg = floor((q.x + Hash(row) * 40) / (1.0 + 0.16 * dp)), h = Hash(row * 3.1 + sg * 1.7), t2 = Seg(dp, 0, _SeaB.x) + Seg(dp, _SeaB.x, _SeaB.y) + Seg(dp, _SeaB.y, _SeaB.z) + Seg(dp, _SeaB.z, _SeaB.w) + (nz.g - 0.5) * _Edge.x + 0.7 * smoothstep(20, 130, abs(q.x)) - 0.9 * exp(-abs(q.x) / 9) * exp(-dp / 5) + (h > 0.80 ? -0.45 : h < 0.16 ? 0.4 : 0) * saturate(1.2 - dp / 14), f2 = floor(t2); float3 c2 = SeaBand(clamp(f2 + (saturate((t2 - f2 - 0.5) / _Edge.y + 0.5) > th ? 1 : 0), 0, 4)).rgb;
                float qx = q.x + q.y * _DuskHazeA.w, wd = _DuskSun.z * (_FarPath.x + _FarPath.y * dp), x = abs(qx) / wd, on = Hash(row * 7.7 + floor((qx + Hash(row * 1.9) * 9) / (0.35 + 0.05 * dp)) * 2.3 + (h > 0.90 ? floor(tm / 5 + h * 9) : 0) * 5.1); float gapRow = frac(dp < 1.2 ? dp * 5 : (dp - 1.2) * 2.4); if (x < 1 && on > 0.22 + 0.60 * x + 1.1 * Seg(dp, _FarPath.z, _FarPath.w) && gapRow < 0.62) c2 = x < 0.45 ? _Gold.rgb : _Gold2.rgb; Far(c2, q, th); return float4(c2, 1);
            #elif defined(_HAZE)
                float raw = LoadSceneDepth(uint2(i.pos.xy)); if (raw == UNITY_RAW_FAR_CLIP_VALUE) discard; float z = LinearEyeDepth(raw, _ZBufferParams), th = Ami(floor(i.pos.xy / _DuskView.y)); z += (th - 0.5) * _DuskHaze.w; float a = z > _DuskHaze.z ? _DuskHazeA.z : z > _DuskHaze.y ? _DuskHazeA.y : z > _DuskHaze.x ? _DuskHazeA.x : 0; clip(a - 0.002);
                float2 q = SkyAt(i.d); q.y = max(q.y, 0.4); return float4(lerp(Smooth(q), _HazeCol.rgb, _HazeCol.a), a);
            #elif defined(_BEAM)
                // uv：x 横（幅を掛けた物。マス）、y 道のり（0〜1）、z その所の半分の幅（マス）
                // うしろの物：海の面より 9ドット高い物（建物・崖・階段・草地・岩・木）の前では、灯室から 1P より先を、弱める（_DuskBeam。0 なら消える）
                float keep = 1, raw = LoadSceneDepth(uint2(i.pos.xy)); if (raw != UNITY_RAW_FAR_CLIP_VALUE) { float3 back = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(i.pos), raw, UNITY_MATRIX_I_VP); if (back.y > 9.0 / 128.0) keep = lerp(1, _DuskBeam, smoothstep(0.030, lerp(0.060, 0.20, saturate(_DuskBeam * 2.2)), i.uv.y)); }
                float2 c = floor(i.pos.xy / _DuskView.y); float al = abs(dot(i.ax, normalize(GetCameraPositionWS() - i.d))); /* 帯に沿って見るとき（前からも、うしろからも）は、弱める */ float x = abs(i.uv.x / max(i.uv.z, 1e-4)), l = i.uv.y;
                // 濃さ：幅の向きは 5段（段の境は網点で、帯に沿う）。長さの向きは、段をつけない（段をつけると、帯を横切る、斜めの線になる）
                float m = pow(saturate(1 - l), 1.25) * lerp(1.25, 1, saturate(l * 12)) * _Power * _DuskView.w * (1 - smoothstep(0.86, 0.985, al)); m = m * keep * smoothstep(0.035, 0.115, _DuskBeam > 0 ? m : m * keep); /* 前の、いちばん下の段が消えた濃さで、消える。物の手前でも、空の上と同じ所まで続く（0 のときは、その5 と同じ式） */ float k = saturate((1 - x * x) * 1.25) * 5, f = floor(k), s = (f + (saturate((k - f - 0.5) / 0.7 + 0.5) > Ami(c) ? 1 : 0)) / 5 * m; clip(s - 0.002); return float4(_Light.rgb * s, 0);
            #elif defined(_LAMP)
                // 段2 その4：地面・壁・階段・杭・人に当たる、明かりの光。画面の深さの絵から、うしろの物の場所と向きを求めて、明かりまでの距離で明るくする（材質を問わず、当たる。本物の光源は使わない）。場所は、1ドット単位にそろえる
                float raw = LoadSceneDepth(uint2(i.pos.xy)); clip(raw == UNITY_RAW_FAR_CLIP_VALUE ? -1 : 1); float3 q = ComputeWorldSpacePosition(GetNormalizedScreenSpaceUV(i.pos), raw, UNITY_MATRIX_I_VP), n = LoadSceneNormals(uint2(i.pos.xy)); clip(q.y - 0.3 / 128.0); /* 海の面より下には、当てない（水面の映り込みは、別に描く） */ q = (floor(q * 128.0) + 0.5) / 128.0; float3 e = i.d - q; bool win = i.uv.w < 0; float pow1 = abs(i.uv.w);
                float3 g = e; g.y *= win ? 0.7 : 0.5; /* 足もとまで、よく届くように、縦の距離を縮める */ float r = length(g) / i.uv.z; clip(1 - r); float a = 1 - r * r; a = a * a; float3 l = e / max(length(e), 1e-4); float nl = dot(n, n) > 0.25 ? saturate(dot(normalize(n), l) * 0.75 + 0.25) : 0.6; if (win) { float f = dot(-e, i.ax); a *= smoothstep(-0.03, 0.02, f); /* 窓の内がわ（うしろの壁の中）へは、もれない */ nl = max(nl, 0.55); } else a *= smoothstep(0.045, 0.085, length(e)); /* 明かりそのものは、のぞく */
                float s = a * nl * pow1 * _Power; clip(s - 0.004); return float4(_Light.rgb * s, 0);
            #else
                // uv：xy −1〜1、z 丸：半径（マス）、w 四角：角の丸み
                float2 u = i.uv.xy; float r = _Shape < 0.5 ? length(u) : length(max(abs(u) - i.uv.w, 0)) / (1 - i.uv.w); float2 c = _Shape < 0.5 ? floor(i.pos.xy / _DuskView.y) : floor(float2(i.d.x + i.d.z, i.d.y + i.d.z) * 128); float s = saturate(1 - r); s = s * s * (1.6 - 0.6 * s); float k = s * 5, f = floor(k); s = (f + (saturate((k - f - 0.5) / 0.6 + 0.5) > Ami(c) ? 1 : 0)) / 5 * _Power; if (_Shape < 0.5) s *= (1 + i.ax.x) * (1 + i.ax.y); clip(s - 0.01); return float4(_Light.rgb * s, 0);
            #endif
            }
            ENDHLSL
        }
    }
}
