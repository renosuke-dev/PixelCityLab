// 2026-12-29（指示：Phase 4 段1 その3a 海の見せ方）：Claude Code が書いた。岬のシーン（Cape_Phase4 と、その写し）の海だけに使う。標準と海辺の町には、入れない。
// 足した理由：標準の Lit では、①岸からの距離で動く波の線・泡・濡れた砂、②水の厚みで段になる色と、その下に透ける底、③世界に固定したドットのます目の上で、点いたり消えたりする模様、が作れないため。
// 1つのシェーダーを、2つの使い方で使う（_SURFACE の有無）：
// - 水の中の物（不透明）：海の底、岩・崖・岸壁の、海の面から下。自分の深さで、水の色の段を重ねる。浅い所には、光の網を足す。
// - 海の面（透明）：沖の波の明暗、寄せる波の線、岸の泡、砂浜に上がる水、濡れた砂、台の縁の水の断面。
// 岸からの距離と水の厚みは、作るときに計算して、絵（_Map）に焼いてある（Editor/Cape/CapeSea.cs）。画面の深さの絵・不透明の絵は、読まない。
// 模様は、1マス128ドットのます目のまん中で計算する。1画素に何ドットも入る遠い所（固定アングルなど）では、画素の中の4点を平均して、ちらつきを抑える。
// 2026-12-30（その3c 動く水。案24）：_CapeSeaMove＝1 のとき（再生中の「海 B＋動く水」だけ）、水の中の物は、動く水位（_SeaNow）で、水の色と水ぎわを決める。海の面は、_MOVE の材質が描く（形も水位で上下する）。0 のときの絵は、その3a と同じ。水を動かす計算は CapeWater.compute。
// 2026-12-30（その3b 滝）：_FALL の材質で、滝（水たまりの面、落ちる水、濡れた岩、しぶき、水けむり）も描く。形は Editor/Cape/CapeFall.cs。水の中の物の w＝−10−厚み は、海の面とは別の高さの水（滝の口の水たまり）。_CapeFall＝1（滝がある）のとき、海 A・海 B では、滝の落ちる所に、泡のかたまりを描く（動く水では、水の計算が作る）。
// 2026-12-30（その3d 滝の直し）：_FALL の材質に、使い方を4つ足した。uv.x が 2＝沢の水の面、5.25＝泉の濡れた崖と割れ目、8＝落ちる水の筋（いつもカメラの方を向く）、9＝束から離れて落ちる粒。形は CapeStream.cs・CapeFallBundle.cs。水けむりは、別のシェーダー（CapeMist）。
// 時計（_CapeSeaTime）と、海 A・B の切り替え（_CapeSeaB。0＝A 段がはっきり分かれる、1＝B 段の境を網点でつなぐ）は、Scripts/Cape/CapeSeaClock.cs が渡す。
Shader "PixelCity/CapeSea"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _Sand("海の底の砂", 2D) = "white" {}
        [NoScaleOffset] _Rock("海の中の岩", 2D) = "white" {}
        [NoScaleOffset] _Net("光の網", 2D) = "black" {}
        [NoScaleOffset] _Foam("泡（消える順番）", 2D) = "black" {}
        [NoScaleOffset] _Noise("むら（R 細かい、G 中、B 大きい、A 沖の波）", 2D) = "gray" {}
        [NoScaleOffset] _Map("距離と厚み（R 全部の岸まで、G 大きい岸まで、B 水の厚み、A 岸の種類。人の背丈＝1）", 2D) = "black" {}
        [NoScaleOffset] _Map2("暗さと岩（R 屋根の下の暗さ、G 底が岩の割合）", 2D) = "black" {}
        _Size("絵の大きさ（ドット）：砂・岩・網・泡", Vector) = (208,132,160,176)
        _MapU("絵の横（x・z・ずらし）", Vector) = (1,0,0,0)
        _MapV("絵の縦（x・z・ずらし）", Vector) = (0,1,0,0)
        _Fold("形の深さと見せる深さ：同じ所まで、その先の縮め方", Vector) = (0.30,0.2185,0,0)
        [Header(Colour steps by thickness)]
        _C0("段1 いちばん浅い（A＝濃さ）", Color) = (0.60,0.95,0.84,0.17)
        _C1("段2", Color) = (0.40,0.88,0.74,0.42)
        _C2("段3", Color) = (0.18,0.78,0.60,0.58)
        _C3("段4", Color) = (0.06,0.67,0.53,0.76)
        _C4("段5", Color) = (0.03,0.60,0.48,0.92)
        _C5("段6 沖", Color) = (0.02,0.44,0.41,1)
        _C6("段7 広げた海の、深い所（段2 その1b）", Color) = (0.016,0.335,0.355,1)
        _E("段の境 1〜4（厚み。人の背丈＝1）", Vector) = (0.035,0.12,0.30,0.62)
        _E5("段の境 5", Float) = 1.5
        _Rag("境のぎざぎざ（ドット）", Range(0,16)) = 5
        _Mesh("海 B：網点でつなぐ幅（段の幅に対する割合）", Range(0,1)) = 0.75
        _MeshDot("海 B：網点の1つの大きさ（ドット）", Float) = 2
        _WaterSun("水の色が受ける太陽の割合", Range(0,1)) = 0.35
        _WaterAmb("水の色が受ける環境光（倍）", Range(0,3)) = 1
        _Warm("水と泡が受ける、光の色みの割合（0＝明るさだけ）", Range(0,1)) = 0.35
        [Header(Light net)]
        _NetPower("光の網の強さ", Range(0,3)) = 0.9
        _NetDeep("光の網が見える厚み", Range(0,1)) = 0.5
        _NetSpeed("光の網の速さ（1秒のドット）：1枚目 xy、2枚目 zw", Vector) = (3.0,1.6,-2.2,2.6)
        [Header(Waves)]
        _Period("波の周期（秒）", Float) = 6
        _Gap("波の線の間隔（人の背丈＝1）", Float) = 0.9
        _Reach("波の線が見える、岸からの距離", Float) = 2.6
        _Run("砂浜を上がる幅：小さい波、大きい波", Vector) = (0.32,0.60,0,0)
        _WetBed("水の中の物の明るさ（濡れて暗い分）", Range(0,1)) = 0.64
        _DryTime("濡れた砂が乾く速さ（周期の数）", Float) = 1.5
        _FoamCol("泡の色", Color) = (0.88,0.97,0.95,1)
        _FoamLight("泡の明るさ（環境光・太陽）", Vector) = (1.3,0.6,0,0)
        _Ring("岩・崖のまわりの泡の幅：引いた時、寄せた時（人の背丈＝1）", Vector) = (0.07,0.30,0,0)
        _LineCol("沖の波の線の色（A＝濃さ）", Color) = (0.62,0.88,0.86,0.6)
        [Header(Open water)]
        _Lit("波の明るい所（A＝濃さ）", Color) = (0.30,0.76,0.76,0.28)
        _Dim("波の暗い所（A＝濃さ）", Color) = (0.01,0.19,0.24,0.30)
        _Glow("波の明るい所に混ぜる、太陽の光の色の割合", Range(0,1)) = 0.18
        _Cut0("断面：上の縁の線（A＝濃さ）", Color) = (0.70,0.95,0.90,0.85)
        _Cut1("断面：上（A＝濃さ）", Color) = (0.30,0.72,0.68,0.45)
        _Cut2("断面：下（A＝濃さ）", Color) = (0.08,0.34,0.44,0.62)
        _IdColor("計るとき用（A 0＝使わない、1＝1色、2＝底は段の番号・海の面は泡と波の線と砂の濡れ、3＝底は光の網だけ・海の面は出さない）", Vector) = (0,0,0,0)
        [Header(Moving water)]
        _Swell2("動く水：うねりの明暗の強さ、色の段の動き（倍）、波の頭の線が出る傾き、岸で面を平らにする幅（P）", Vector) = (9,1.8,0.085,0.45)
        _FoamCut("動く水：泡（出始める量、いちばんこい量、こいドットの広がり、うすいドットの広がり）", Vector) = (0.06,0.70,0.72,0.84)
        _FoamRock("動く水：岩のまわりの泡（こいドット・うすいドットが点く、いちばん低い順番、効く幅の終わり始め・終わり〔岩からの距離。P〕）", Vector) = (0.77,0.66,0.45,0.60)
        [Header(Waterfall)]
        _FallT("滝：面に沿った向き（世界の x・z）、面から外への向き", Vector) = (1,0,0,1)
        _FallO("滝：まん中の場所（世界の x・z）、落ち口の幅の半分、水の面の高さ（ドット）", Vector) = (0,0,12.5,204)
        _FallR0("滝：水が当たる岩 1（横、落ち口からの下がり、幅の半分）", Vector) = (0,0,1,0)
        _FallR1("滝：水が当たる岩 2", Vector) = (0,0,1,0)
        _FallV("滝：落ちる速さ（ドット/秒。手前の筋、うしろの筋）、落ち口での割合、筋の多さ", Vector) = (165,122,0.80,0.30)
        _FallC0("滝：白い筋", Color) = (0.93,0.98,0.97,0.96)
        _FallC1("滝：水色の筋", Color) = (0.60,0.85,0.87,0.86)
        _FallC2("滝：うすい水", Color) = (0.24,0.55,0.62,0.52)
        _FallL("滝の束：線の長さ、落ち口の高さ（ドット）", Vector) = (210,192,0,0)
        [Header(Stream)]
        _StreamS("沢：段差の場所 3つ（泉からの道のり。ドット）、長さ", Vector) = (50,100,150,200)
        _StreamV("沢：流れの速さ（1秒のドット）、筋の多さ、泡の多さ", Vector) = (32,0.5,0.5,0)
        [Toggle(_SURFACE)] _Surface("海の面（透明）", Float) = 0
        [HideInInspector] _Src("Src", Float) = 1
        [HideInInspector] _Dst("Dst", Float) = 0
        [HideInInspector] _ZW("ZWrite", Float) = 1
        [HideInInspector] _Off("Offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Sand); SAMPLER(sampler_Sand); TEXTURE2D(_Rock); SAMPLER(sampler_Rock); TEXTURE2D(_Net); TEXTURE2D(_Foam); TEXTURE2D(_Noise); TEXTURE2D(_Map); TEXTURE2D(_Map2);
        CBUFFER_START(UnityPerMaterial)
            float4 _Size, _MapU, _MapV, _Fold;
            half4 _C0, _C1, _C2, _C3, _C4, _C5, _C6;
            float4 _E; float _E5, _Rag, _Mesh, _MeshDot; half _WaterSun, _WaterAmb, _Warm;
            half _NetPower; float _NetDeep; float4 _NetSpeed;
            float _Period, _Gap, _Reach, _DryTime, _WetBed; float4 _Run, _FoamLight, _Ring;
            half4 _FoamCol, _LineCol, _Lit, _Dim, _Cut0, _Cut1, _Cut2; float4 _IdColor, _Swell2, _FoamCut, _FoamRock, _FallT, _FallO, _FallR0, _FallR1, _FallV, _FallL, _StreamS, _StreamV; half4 _FallC0, _FallC1, _FallC2; half _Glow, _Surface;
        CBUFFER_END
        float4 _CapeLampA, _CapeLampB, _CapeOn0, _CapeOn1; /* 段2 その4：Scripts/Cape/CapeLamps が渡す（B：映り込みの濃さ、長さ〔明かりの高さの何倍か〕） */ float _DuskOn; float4 _DuskWater, _DuskPath, _DuskPathW, _DuskPathC0, _DuskPathC1; // 2026-12-30（その4a 日没直後の光）：Scripts/Cape/CapeDusk が渡す。_DuskOn＝0（前の光）のときは、何も変わらない
        float _CapeSeaTime, _CapeSeaB, _CapeSeaMove, _CapeFall; float4 _CapeFallAt; /* 滝の落ちる所（世界の x・z）と、面に沿った向き */ TEXTURE2D(_SeaNow); TEXTURE2D(_SeaFoam); TEXTURE2D(_SeaCarry); float4 _SeaCarryW; float4x4 _SeaUv; // 動く水：R 水位（ドット）、G 水の厚み（ドット）、BA 流れ（ドット/秒。割り付けの右・奥）／ 泡の量、砂の濡れ
        float2 SeaUv(float2 xz) { return float2(dot(_SeaUv[0].xyz, float3(xz, 1)), dot(_SeaUv[1].xyz, float3(xz, 1))); }
        float4 SeaAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_SeaNow, sampler_LinearClamp, SeaUv(xz), 0); }
        float SeaLevel(float2 xz) { return _CapeSeaMove > 0.5 ? SeaAt(xz).r : 0; }
        // 水の中の物を、どの高さで切るか（マス）：動く水では、上がった水位まで。水位が下がった所は、切らずに、濡れた岩として描く。底（w＝−2）は、いつも海の面まで（その上の砂は、海の面の側が描く）
        float CutAt(float eta, float code) { return code < -1.5 ? 0.0010 : 0.0010 + max(eta, 0) / 128.0; }
        #define ONE 0.421875     // 人の背丈（マス）。54ドット
        // 台の縁の、内がわの壁（w が 0 以上）の上の端は、動く水の水位まで上げる（上がった水ごしに、台のむこうが透けないように）
        float3 WallTop(float3 w, float code) { if (_CapeSeaMove > 0.5 && code >= 0 && w.y > -0.001 && w.y < 0.001) w.y += SeaLevel(w.xz) / 128.0; return w; }
        struct A { float3 p : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // 水の中の物の uv：xy 面の上の場所（マス）、z 岩の割合（−1＝絵で決める）、w 水の厚み（−3＝水の外、−2＝絵で決める、−1＝高さから決める、0 以上＝その値）
        // 海の面の uv：x 0＝水面、1＝砂浜の上、2＝台の縁の断面、y 縁に沿った場所（マス）
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            Offset [_Off], [_Off]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma shader_feature_local _SURFACE
            #pragma shader_feature_local _ _MOVE _FALL
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct V { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float3 wp : TEXCOORD1; half4 n : TEXCOORD2; };
            #if defined(_MOVE)
            float Lift(float2 xz) { float4 m = SAMPLE_TEXTURE2D_LOD(_Map, sampler_LinearClamp, float2(dot(_MapU.xyz, float3(xz, 1)), dot(_MapV.xyz, float3(xz, 1))), 0); return SeaLevel(xz) / 128.0 * lerp(1, smoothstep(0, _Swell2.w, m.g), saturate((m.a - 0.75) * 4)); }
            #endif
            float Hash(float k) { return frac(sin(k * 12.9898 + 4.137) * 43758.5453); }
            V Vert(A v) { V o; float hitN = 0; UNITY_SETUP_INSTANCE_ID(v); o.wp = TransformObjectToWorld(v.p);
            #if !defined(_SURFACE)
                o.wp = WallTop(o.wp, v.uv.w);
            #endif
            #if defined(_FALL)
                if (v.uv.x > 7.9 && v.uv.x < 8.95) { float ln = length(v.n); hitN = ln - 1; float3 side = cross(v.n / ln, GetCameraPositionWS() - o.wp); o.wp += side * (v.uv.y / 128.0 / max(length(side), 1e-4)); }
                else if (v.uv.x > 29.5)
                {
                    // 段2 その4：明かりの、水面への映り込み。v.p＝明かりの真下の水面、uv：y 横（ドット）、z 道のり（0〜1）、w 明かりの高さ（ドット）、n.x 0＝ランタン・1〜＝窓（建物の番号）、n.y 番号。いつも、カメラの側へ伸びる
                    float3 to = GetCameraPositionWS() - o.wp; float2 dir = normalize(to.xz), side = float2(dir.y, -dir.x); float len = v.uv.w * _CapeLampB.y; o.wp.xz += (dir * (v.uv.z * len) + side * v.uv.y) / 128.0; o.wp.y = (SeaLevel(o.wp.xz) + 0.35) / 128.0; float id = v.n.x, on = id < 0.5 ? 1 : id < 4.5 ? _CapeOn0[(int)(id - 0.5)] : _CapeOn1[(int)(id - 4.5)];
                    o.pos = TransformWorldToHClip(o.wp); o.uv = float4(30, v.uv.y, v.uv.z * len, len); o.n = half4(on * _CapeLampB.x, v.n.y, 0, ComputeFogFactor(o.pos.z)); if (o.n.x < 0.01) o.pos = float4(2, 2, 2, 1); return o;
                }
                else if (v.uv.x > 19.5)
                {
                    // 段2 その3b：防波堤の、波を消す石に当たって上がるしぶき。v.n.xz＝沖への向き、uv.y＝粒の番号。沖の側の水位が高いときだけ、高く上がる（水位が下がると、消える）
                    float no = v.uv.y, hit = _CapeSeaMove > 0.5 ? saturate((SeaLevel(o.wp.xz + v.n.xz * (14.0 / 128.0)) - 1.6) / 4.2) : 0, life = lerp(0.55, 1.0, Hash(no * 3.1 + 1)), at = _CapeSeaTime / life + Hash(no * 7.7 + 2), k = floor(at), age = (at - k) * life, r1 = Hash(no * 5.3 + k * 1.9 + 3), r2 = Hash(no * 2.9 + k * 3.7 + 4), r3 = Hash(no * 8.3 + k * 2.3 + 5), up = lerp(45, 172, r1 * r1) * hit, y = up * age - 165 * age * age; float2 side = float2(-v.n.z, v.n.x);
                    o.wp.xz += (side * ((r2 - 0.5) * 34 * age + (r3 - 0.5) * 9) + v.n.xz * ((r3 - 0.35) * 26 * age + (r2 - 0.5) * 14)) / 128.0; o.wp.y += (SeaLevel(o.wp.xz) + y) / 128.0; o.wp = (floor(o.wp * 128.0) + 0.5) / 128.0; float size = y < 1 || hit < 0.08 ? 0 : (r1 > 0.75 ? 3 : r3 > 0.6 ? 5 : r3 > 0.3 ? 4 : 3) * (1 - 0.4 * age / life); o.wp += (UNITY_MATRIX_V[0].xyz * v.uv.z + UNITY_MATRIX_V[1].xyz * v.uv.w) * size / 128.0;
                }
                else if (v.uv.x > 8.95)
                {
                    // 束から離れて落ちる粒：始めの高さから、海の面まで。場所は、1ドット単位にそろえる
                    float y0 = o.wp.y * 128.0, end = (-130 + sqrt(130 * 130 + 2 * 170 * y0)) / 170, no = v.uv.y, at = _CapeSeaTime / (end * lerp(1.2, 1.9, Hash(no * 3.3 + 1))) + Hash(no * 6.1 + 2), age = frac(at) * end * lerp(1.2, 1.9, Hash(no * 3.3 + 1)), k = floor(at), r1 = Hash(no * 4.7 + k * 1.3), y = 130 * age + 85 * age * age; o.wp.xz += (v.n.xz * age * (0.7 + 0.6 * r1) + (r1 - 0.5) * 8 * _FallT.xy) / 128.0; o.wp.y -= y / 128.0; o.wp = (floor(o.wp * 128.0) + 0.5) / 128.0;
                    float on = age < end ? 1 : 0; o.wp += (UNITY_MATRIX_V[0].xyz * v.uv.z * (r1 > 0.7 ? 2 : 1) + UNITY_MATRIX_V[1].xyz * v.uv.w * (r1 > 0.35 ? 3 : 2)) * on / 128.0;
                }
                if (v.uv.x > 5.9 && v.uv.x < 6.9)
                {
                    float no = v.uv.y, power = (v.uv.x - 6) * 2, life = lerp(0.42, 0.78, Hash(no * 3.1 + 1)), at = _CapeSeaTime / life + Hash(no * 7.7 + 2), k = floor(at), age = (at - k) * life, r1 = Hash(no * 5.3 + k * 1.9 + 3), r2 = Hash(no * 2.9 + k * 3.7 + 4), r3 = Hash(no * 8.3 + k * 2.3 + 5), up = lerp(55, 128, r1 * r1) * power; float y = up * age - 165 * age * age; float2 go = _FallT.xy * ((r2 - 0.5) * 74 * power) + _FallT.zw * (8 + r3 * 40) * power + float2(0.94, 0.342) * 4; o.wp.xz += go * age / 128.0; if (no < 99) o.wp.y += SeaLevel(o.wp.xz) / 128.0; o.wp = (floor(o.wp * 128.0) + 0.5) / 128.0; o.wp.y += floor(y) / 128.0;
                    float size = y < -1 ? 0 : (r3 > 0.55 ? 2 : 1); o.wp += (UNITY_MATRIX_V[0].xyz * v.uv.z + UNITY_MATRIX_V[1].xyz * v.uv.w) * size / 128.0;
                }
            #endif
            #if defined(_MOVE)
                if (v.uv.x < 0.5 || v.uv.x > 1.5 && o.wp.y > -0.001) o.wp.y += Lift(o.wp.xz);
            #endif
                o.pos = TransformWorldToHClip(o.wp); o.uv = v.uv; o.n = half4(TransformObjectToWorldNormal(v.n), ComputeFogFactor(o.pos.z)); if (hitN > 0) o.n.x = 4 + hitN; return o; }

            half SunShadow(float3 p)
            {
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc = mul(_MainLightWorldToShadow[(int)ComputeCascadeIndex(p)], float4(p, 1)); sc.w = 1; return lerp(MainLightRealtimeShadow(sc), 1, GetMainLightShadowFade(p));
                #else
                    return 1;
                #endif
            }
            static const float2 Tap[4] = { float2(-0.125, -0.375), float2(0.375, -0.125), float2(0.125, 0.375), float2(-0.375, 0.125) };
            float2 MapUv(float2 xz) { return float2(dot(_MapU.xyz, float3(xz, 1)), dot(_MapV.xyz, float3(xz, 1))); }
            half3 Tone(half3 l) { return lerp(dot(l, half3(0.30, 0.59, 0.11)).xxx, l, _DuskOn > 0.5 ? _DuskWater.x : _Warm); }
            half WAmb() { return _DuskOn > 0.5 ? _WaterAmb * _DuskWater.y : _WaterAmb; }
            half2 FLight() { return _DuskOn > 0.5 ? _FoamLight.xy * _DuskWater.zw : _FoamLight.xy; }
            float4 MapAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_Map, sampler_LinearClamp, MapUv(xz), 0); }
            half4 Mura(float2 cell, float lod) { return SAMPLE_TEXTURE2D_LOD(_Noise, sampler_PointRepeat, cell / 128.0, lod); }
            half4 MuraSoft(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, uv, 0); }
            // 水の厚み → 段（0〜5 の整数が、段の番号。小数は、段の中の位置）
            float Step6(float v)
            {
                return v < _E.x ? v / _E.x : v < _E.y ? 1 + (v - _E.x) / (_E.y - _E.x) : v < _E.z ? 2 + (v - _E.y) / (_E.z - _E.y) : v < _E.w ? 3 + (v - _E.z) / (_E.w - _E.z) : v < _E5 ? 4 + (v - _E.w) / (_E5 - _E.w) : v < _E5 * 2.1111 ? 5 + (v - _E5) / _E5 * 0.9 : 6 + saturate((v - _E5 * 2.1111) / _E5) * 0.9;
            }
            half4 StepCol(float s) { return s < 1 ? _C0 : s < 2 ? _C1 : s < 3 ? _C2 : s < 4 ? _C3 : s < 5 ? _C4 : s < 6 ? _C5 : _C6; }
            // 海 B の網点：2×2 の決まった並び（4分の1、市松、4分の3 の3通りになる）。動かない
            float Ami(float2 cell) { float2 q = floor(cell / _MeshDot); q -= 2 * floor(q * 0.5); return q.x < 0.5 ? (q.y < 0.5 ? 0.125 : 0.875) : (q.y < 0.5 ? 0.625 : 0.375); }
            half4 WaterCol(float v, float2 cell) { float s = Step6(max(v, 0)); if (_CapeSeaB > 0.5) s += (Ami(cell) - 0.5) * _Mesh; return StepCol(clamp(s, 0, 6.99)); }

        #if !defined(_SURFACE)
            // ================= 水の中の物 =================
            half4 Frag(V i) : SV_Target
            {
                float code = i.uv.w; bool pond = code < -9; if (pond) code = -10 - code; float eta = pond ? 0 : SeaLevel(i.wp.xz), etaP = eta / 54.0; if (code > -2.5 && !pond) clip(CutAt(eta, code) - i.wp.y); bool wet = code > -2.5; /* 海の面より上（0.13ドットまで）は、切る */ float2 g = i.uv.xy * 128.0, gx = ddx(g), gy = ddy(g); float yx = ddx(i.wp.y), yy = ddy(i.wp.y), det = gx.x * gy.y - gx.y * gy.x; float2 slope = abs(det) > 1e-9 ? float2(yx * gy.y - yy * gx.y, yy * gx.x - yx * gy.x) / det : 0;
                half2 m2 = SAMPLE_TEXTURE2D_LOD(_Map2, sampler_LinearClamp, MapUv(i.wp.xz), 0).rg; float size = max(length(gx), length(gy)), lod = max(0, log2(max(size * 0.5, 1e-3)));
                // 絵：砂か岩か。境は、ドットごとに決める
                half pick = i.uv.z < -0.5 ? m2.g : i.uv.z; float2 c0 = floor(g) + 0.5; half4 nz = Mura(c0, 0); half rock = pick > 0.02 && pick < 0.98 ? saturate((pick + (nz.g - 0.5) * 0.5 + (nz.r - 0.5) * 0.2 - 0.5) * 24 + 0.5) : pick > 0.5;
                half3 tex = lerp(SAMPLE_TEXTURE2D_BIAS(_Sand, sampler_Sand, g / _Size.x, -0.5).rgb, SAMPLE_TEXTURE2D_BIAS(_Rock, sampler_Rock, g / _Size.y, -0.5).rgb, rock);
                // 光：水の中の物は、視線が海の面に入った所の影を使う（岩の影と、海の面の影を、ずらさない）
                float3 view = normalize(GetWorldSpaceViewDir(i.wp)), at = i.wp; if (wet && !pond) at += view * ((eta / 128.0 - i.wp.y) / max(view.y, 0.12)); Light sun = GetMainLight(); half sh = SunShadow(at + float3(0, 0.004, 0)), ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.pos)).indirectAmbientOcclusion;
                #endif
                half3 n = normalize(i.n.xyz), lit = (SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sh)) * ao; half dark = 1 - 0.80 * m2.r; half3 body = (SampleSH(half3(0, 1, 0)) * WAmb() + sun.color * (_WaterSun * sh)) * dark; body = Tone(body);
                if (!wet) { if (_IdColor.a > 0.5) return half4(_IdColor.rgb, 1); return half4(MixFog(tex * lit, i.n.w), 1); }
                half3 water = 0, thru = 0; float t = _CapeSeaTime; [loop] for (int k = 0; k < 4; k++)
                {
                    float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5; half4 mu = Mura(q, 0); float v; float2 rag = _CapeSeaB > 0.5 ? 0 : (mu.rg - 0.5) * _Rag;
                    if (code < -1.5) v = MapAt((q + rag) / 128.0).b + etaP * lerp(1, _Swell2.y, saturate((0.0 - i.wp.y) * 6.0)); else if (code < -0.5) { float dy = dot(slope, q - g); if (_CapeSeaMove > 0.5) dy = clamp(dy, -0.02, 0.02); /* 急な面で、とびすぎないように */ float z = -(i.wp.y + dy + rag.x * 0.35 / 128.0) / ONE + etaP; v = z <= _Fold.x ? z : _Fold.x - _Fold.y * log(max(1 - (z - _Fold.x) / _Fold.y, 1e-4)); } else v = code + etaP;
                    half4 w = WaterCol(v, q); half net = 0; if (_CapeSeaMove > 0.5) w.a *= saturate(v * 60); /* 水が引いた所は、濡れた底だけ */
                    if (v < _NetDeep)
                    {
                        float2 w0 = floor((i.wp.xz + (q - g) / 128.0) * 128.0) + 0.5; if (code < -1.5) w0 = q; half a = SAMPLE_TEXTURE2D_LOD(_Net, sampler_PointRepeat, (w0 + _NetSpeed.xy * t) / _Size.z, 0).r, b = SAMPLE_TEXTURE2D_LOD(_Net, sampler_PointRepeat, (w0.yx + 57 + _NetSpeed.zw * t) / _Size.z, 0).r; half s = a + b * 0.75;
                        net = (s > 0.95 ? 1.0 : s > 0.6 ? 0.55 : s > 0.3 ? 0.28 : 0) * saturate((_NetDeep - v) / _NetDeep * 3) * saturate(v * 30);
                    }
                    water += w.rgb * w.a; thru += (1 - w.a) * (1 + net * _NetPower * (0.35 + sh) * dark);
                }
                if (_IdColor.a > 2.5) return half4((thru * 0.25).ggg - 0, 1); if (_IdColor.a > 1.5) { float2 q = floor(g) + 0.5; half4 mu = Mura(q, 0); float v; float2 rag = _CapeSeaB > 0.5 ? 0 : (mu.rg - 0.5) * _Rag; if (code < -1.5) v = MapAt((q + rag) / 128.0).b + etaP * lerp(1, _Swell2.y, saturate((0.0 - i.wp.y) * 6.0)); else if (code < -0.5) { float dy = dot(slope, q - g); if (_CapeSeaMove > 0.5) dy = clamp(dy, -0.02, 0.02); /* 急な面で、とびすぎないように */ float z = -(i.wp.y + dy + rag.x * 0.35 / 128.0) / ONE + etaP; v = z <= _Fold.x ? z : _Fold.x - _Fold.y * log(max(1 - (z - _Fold.x) / _Fold.y, 1e-4)); } else v = code + etaP; float s6 = Step6(max(v, 0)); if (_CapeSeaB > 0.5) s6 += (Ami(q) - 0.5) * _Mesh; return half4((floor(clamp(s6, 0, 5.99)) + 1) * 0.125, saturate(v / 2.4), 0, 1); }
                water *= 0.25; thru *= 0.25; half3 col = tex * lit * (thru * dark * _WetBed) + water * body; if (_IdColor.a > 0.5) return half4(_IdColor.rgb, 1); return half4(MixFog(col, i.n.w), 1);
            }
        #else
            // ================= 海の面 =================
            void Over(inout half4 c, half3 col, half a) { c.rgb = col * a + c.rgb * (1 - a); c.a = a + c.a * (1 - a); }
            // ---- その4a：夕日の光の道。太陽の方から手前へ、短い横の線が並ぶ（場所は動かない）。一部の線だけが、点いたり消えたりする。crest：うねりの明るい所 ----
            void PathOn(inout half4 c, float2 cell, float crest, float open)
            {
                /* 段2 その3：桟橋の下（_Map2 の暗さ）には、夕日が映らない */ open *= saturate(1 - 1.4 * SAMPLE_TEXTURE2D_LOD(_Map2, sampler_LinearClamp, float2(dot(_MapU.xyz, float3(cell / 128.0, 1)), dot(_MapV.xyz, float3(cell / 128.0, 1))), 0).r); float2 r = cell - _DuskPath.xy * 128.0; float p = dot(r, _DuskPath.zw), q = dot(r, float2(_DuskPath.w, -_DuskPath.z)), wide = _DuskPathW.x + max(p, 0) * _DuskPathW.y * 0.01, x = abs(q) / wide; if (p < -40 || x > 1 || open < 0.05) return;
                float row = floor(p / 6), h0 = Hash(row * 1.7 + 0.3), len = lerp(13, 34, h0), sq = (q + h0 * 97) / len, sg = floor(sq), h = Hash(row * 3.1 + sg * 7.7), h2 = Hash(row * 5.9 + sg * 2.3 + 11); if (h2 < _DuskPathW.w) h = Hash(row * 3.1 + sg * 7.7 + floor(_CapeSeaTime / 5 + h2 * 37) * 1.9);
                float dens = _DuskPathW.z * (1 - 0.75 * x * x) * (0.82 + 0.35 * saturate(crest)), in1 = frac(sq), thick = 2 + (h2 > 0.55 ? 1 : 0); if (h > dens || in1 > 0.55 + 0.4 * h2 || p - row * 6 > thick) return; bool core = x < 0.42 + 0.25 * (h2 - 0.5) || crest > 0.9; Over(c, core ? _DuskPathC0.rgb : _DuskPathC1.rgb, (core ? 0.92 : 0.78) * saturate(open * 3));
            }
            // 砂浜を上がる幅（波ごと、場所ごとに違う）と、上がり下がり（0〜1）
            float RunAt(float2 xz, float k) { float r = Hash(k); return lerp(_Run.x, _Run.y, saturate(0.45 * Hash(k + 31) + 0.75 * MuraSoft(xz * 0.62 + r * 7.31).g - 0.1)); }
            float UpDown(float c) { return c < 0.28 ? sin(c / 0.28 * HALF_PI) : 1 - smoothstep(0.28, 0.95, c); }
            half4 Layers(float2 xz, bool sheet, float lod, half3 foamL, half3 bodyL, half3 sunL)
            {
                float2 cell = xz * 128.0; float4 m = MapAt(xz); float d = m.r, g = m.g, v = m.b; half beach = saturate((m.a - 0.75) * 4), rocky = saturate(1 - abs(m.a - 0.5) * 2); half4 n = Mura(cell, 0), big = MuraSoft(xz * 0.21); half4 c = 0; float one = 1.0 / 54.0;
                float base = _CapeSeaTime / _Period + (big.b - 0.5) * 0.8 + dot(xz, float2(0.10, -0.07)); half foam = 0, line1 = 0, wetId = 0; half4 f0 = SAMPLE_TEXTURE2D_LOD(_Foam, sampler_PointRepeat, cell / _Size.w, 0); half lace = f0.r;

                if (g < 0.12 && beach > 0.01)
                {
                    // ---- 砂浜：上がって引く水、残る泡、濡れた砂 ----
                    float s = g + (n.r - 0.5) * 0.035, k0 = floor(base), c0 = base - k0, run = RunAt(xz, k0), front = -run * UpDown(c0); bool up = c0 < 0.28;
                    if (sheet)
                    {
                        float damp = 0; for (int j = 0; j < 3; j++) { float r = j == 0 ? run : RunAt(xz, k0 - j), y = -s / r; if (y > 1) continue; y = saturate(y); float x = 0.5 - sin(asin(1 - 2 * (1 - y)) / 3.0), since = c0 + j - (0.28 + 0.67 * x); if (j == 0 && s < front && up) continue; damp = max(damp, exp(-max(since, 0) / _DryTime)); }
                        damp += (n.r - 0.5) * 0.10; half w = damp > 0.60 ? 0.39 : damp > 0.36 ? 0.30 : damp > 0.20 ? 0.17 : 0; Over(c, half3(0.085, 0.040, 0.014) * bodyL, w);
                        wetId = s > front ? 1 : w > 0 ? 0.5 : 0; if (s > front) Over(c, _C0.rgb * bodyL, _C0.a);
                    }
                    float back = s - front; half th = lerp(0.42, 1.02, saturate(back / (up ? 0.34 : 0.42))) + (up ? 0 : (c0 - 0.28) * 0.75);
                    if (back > 0) foam = max(foam, lace > th ? 0.92 : 0); if (back > 0 && back < (up ? 2.6 : 1.3) * one && n.g > (up ? 0.22 : 0.30 + 0.5 * c0)) foam = 1;
                    if (sheet && !up && abs(s + run) < 0.8 * one && n.g > 0.45 + 0.6 * (c0 - 0.28)) foam = max(foam, 0.75);
                }
                if (!sheet && g > -0.05)
                {
                    // ---- 沖の波の明暗 ----
                    float open = saturate((v - 0.16) * 3.2), t = _CapeSeaTime; float2 e = xz / ONE; float h = 0.5 * sin(dot(e, float2(1.35, 0.62)) - t * 0.85) + 0.5 * sin(dot(e, float2(0.55, 1.75)) - t * 0.62 + 1.7 + big.b * 5); half r = Mura(floor(cell + float2(3.0, 1.3) * t) + 0.5, 0).a;
                    float hh = h + (n.r - 0.5) * 0.22 + (n.g - 0.5) * 0.5; if (hh > 0.42) Over(c, _Lit.rgb * bodyL, 0.13 * open); else if (hh < -0.42) Over(c, _Dim.rgb * bodyL, 0.16 * open);
                    if (r > 0.970 - (0.045 + 0.045 * h) * open) Over(c, lerp(_Lit.rgb * bodyL, sunL, _Glow * (hh > 0.30 ? 2.2 : 0.6)), _Lit.a * (0.4 + 0.6 * open) * (hh > 0.30 ? 1.5 : 1)); else if (r < (0.12 - 0.12 * h) * open) Over(c, _Dim.rgb * bodyL, _Dim.a); if (_DuskOn > 0.5) PathOn(c, cell, hh, open);

                    // ---- 岸へ寄せる波の線：岸からの距離が同じ所をつないだ線が、沖から岸へ動く ----
                    float gw = g + (n.g - 0.5) * 0.11 + (n.r - 0.5) * 0.035, p = gw / _Gap + base, k = floor(p), cw = p - k, u = cw * _Gap, near = saturate(1 - g / _Reach); half q = MuraSoft(xz * 0.8 + Hash(k) * 5.17).g;
                    if (u < lerp(1.2, 3.0, near * near) * one && q > lerp(0.72, 0.20, near)) { line1 = 1; if (near > 0.62) foam = max(foam, near > 0.8 ? 1 : 0.8); else Over(c, _LineCol.rgb * foamL, _LineCol.a * saturate(near * 4)); }
                    if (near > 0.55 && beach > 0.01) { float tail = (near - 0.55) * 0.9; if (u < tail && lace > lerp(0.50, 1.0, u / tail)) foam = max(foam, 0.85); }

                    // ---- 岸に当たる泡：波が着くと広がり、模様でちぎれて消える ----
                    float hit = exp(-3.0 * cw), rk = lerp(0.55, 1, rocky) * (1 - beach), wide = lerp(_Ring.x, _Ring.y, hit) * rk, ds = d + (n.r - 0.5) * 0.03;
                    if (ds > -0.02 && ds < wide && lace > lerp(0.22, 0.95, saturate(ds / wide)) + (1 - hit) * 0.14) foam = max(foam, 0.92);
                    if (beach < 0.5 && ds > -0.03 && ds < lerp(1.0, 2.0, hit) * one && n.g > lerp(0.40, 0.26, rocky) + 0.50 * cw) foam = 1;
                    /* 岩に当たって返る輪：外へ広がりながら、ちぎれて消える */ if (rocky > 0.5 && beach < 0.5 && abs(ds - 0.07 - 0.36 * cw) < (cw < 0.4 ? 1.0 : 0.6) * one && n.g > 0.38 + 0.55 * cw) foam = max(foam, 0.80);
                }
                if (_CapeFall > 0.5) { float2 e = xz - _CapeFallAt.xy; float a = dot(e, _CapeFallAt.zw) / (0.42 * ONE), b = dot(e, float2(-_CapeFallAt.w, _CapeFallAt.z)) / (0.27 * ONE), r = sqrt(a * a + b * b) + (n.g - 0.5) * 0.35; half pl = Mura(floor(cell + float2(3 * sin(_CapeSeaTime * 2.1), 3 * cos(_CapeSeaTime * 1.7) + _CapeSeaTime * 9)) + 0.5, 0).g; if (r < 1.3 && pl > lerp(0.12, 0.86, saturate(r / 1.3))) foam = max(foam, 0.92); }
                if (_IdColor.a > 1.5) return half4(foam > 0 ? 1 : 0, line1, wetId, 1); if (foam > 0) Over(c, _FoamCol.rgb * foamL, foam); return c;
            }
        #if defined(_MOVE)
            half2 FoamAt(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_SeaFoam, sampler_LinearClamp, SeaUv(xz), 0).rg; }
            // 水と一緒に動く、泡の模様：動いた量だけ、元の場所へもどって読む（ドットごとに、1ドット単位）。2枚を、点くドットの数で入れ替える
            half LaceAt(float2 cell, float2 d) { float2 w = _SeaUv[3].xy * d.x + _SeaUv[3].zw * d.y; return SAMPLE_TEXTURE2D_LOD(_Foam, sampler_PointRepeat, (floor(cell - w) + 0.5) / _Size.w, 0).r; }
            half2 LaceFlow(float2 xz, float2 cell) { float4 d = SAMPLE_TEXTURE2D_LOD(_SeaCarry, sampler_LinearClamp, SeaUv(xz), 0); return half2(LaceAt(cell, d.xy) - (1 - _SeaCarryW.x) * 1.1, LaceAt(cell + 61, d.zw) - (1 - _SeaCarryW.y) * 1.1); }
            // 動く水の面：水位・泡・濡れは、計算の答えを、ドットのまん中で読む。形はなめらかなまま読み、段と「消える順番の絵」で、ドットの点いた・消えたに直す
            half4 LayersMove(float2 xz, bool sheet, half3 foamL, half3 bodyL, half3 sunL, float2 light)
            {
                float2 cell = xz * 128.0; float4 m = MapAt(xz), s = SeaAt(xz); float g = m.g, v = m.b; half4 n = Mura(cell, 0); half2 fo = FoamAt(xz); half2 flow = LaceFlow(xz, cell); half lace = max(flow.x, flow.y); half4 c = 0; half foam = 0, line1 = 0, wetId = 0; const float e = 3.0 / 128.0;
                float4 sx = SeaAt(xz + float2(e, 0)), sz = SeaAt(xz + float2(0, e)); float2 tilt = float2(sx.r - s.r, sz.r - s.r) / 3.0; // 水の面の傾き（世界の x・z）
                if (sheet)
                {
                    // ---- 砂浜：水のある所は、厚みで段の色。水が引いた所は、濡れた砂（3段で乾く） ----
                    float h = s.g + (n.r - 0.5) * 0.5; if (h > 0.45) { half4 w = WaterCol(s.g / 54.0, cell); c.rgb = w.rgb * w.a * bodyL; c.a = 1 - (1 - w.a) * lerp(1, _WetBed, 0.9); wetId = 1; float v1 = s.g / 54.0, t1 = _CapeSeaTime;
                        // 光の網（水の中の物の側と、同じ絵・同じ動き）
                        half na = SAMPLE_TEXTURE2D_LOD(_Net, sampler_PointRepeat, (cell + _NetSpeed.xy * t1) / _Size.z, 0).r, nb = SAMPLE_TEXTURE2D_LOD(_Net, sampler_PointRepeat, (cell.yx + 57 + _NetSpeed.zw * t1) / _Size.z, 0).r, ns = na + nb * 0.75; c.rgb += half3(0.26, 0.15, 0.05) * foamL * ((ns > 0.95 ? 1.0 : ns > 0.6 ? 0.55 : ns > 0.3 ? 0.28 : 0) * saturate(v1 * 30)); }
                    else { float damp = fo.g + (n.r - 0.5) * 0.10; half w = damp > 0.60 ? 0.39 : damp > 0.36 ? 0.30 : damp > 0.20 ? 0.17 : 0; Over(c, half3(0.085, 0.040, 0.014) * bodyL, w); wetId = w > 0 ? 0.5 : 0; }
                    // 水の先の、泡の細い線：進んでいる所はこく、引いている所はちぎれる
                    float go = saturate(length(s.ba) / 26), far = (s.g - 0.45) * 3.0 / max(length(float2(sx.g - s.g, sz.g - s.g)), 0.05); /* 水ぎわからの、およその距離（ドット） */ if (h > 0.45 && far < 1.2 + 1.4 * go && n.g > lerp(0.62, 0.20, go)) foam = 1;
                }
                else
                {
                    // ---- 沖の明暗：うねりの、太陽を向いた面と、うらの面。細かい光の点は、その3a と同じ ----
                    float open = saturate((v - 0.16) * 3.2), t = _CapeSeaTime; half4 big = MuraSoft(xz * 0.21); float2 q = xz / ONE; float hs = 0.30 * sin(dot(q, float2(1.35, 0.62)) - t * 0.85) + 0.30 * sin(dot(q, float2(0.55, 1.75)) - t * 0.62 + 1.7 + big.b * 5); float face = -dot(tilt, light) * _Swell2.x; half r = Mura(floor(cell + float2(3.0, 1.3) * t) + 0.5, 0).a;
                    float hh = hs + face + s.r * 0.07 + (n.r - 0.5) * 0.22 + (n.g - 0.5) * 0.5; half amp = max(open, saturate(abs(face) * 2) * 0.45); if (hh > 0.42) Over(c, _Lit.rgb * bodyL, (hh > 0.80 ? 0.34 : 0.15) * amp); else if (hh < -0.42) Over(c, _Dim.rgb * bodyL, (hh < -0.80 ? 0.38 : 0.18) * amp);
                    if (r > 0.970 - (0.045 + 0.045 * saturate(hh)) * open) Over(c, lerp(_Lit.rgb * bodyL, sunL, _Glow * (hh > 0.30 ? 2.2 : 0.6)), _Lit.a * (0.4 + 0.6 * open) * (hh > 0.30 ? 1.5 : 1)); else if (r < (0.12 - 0.12 * hh) * open) Over(c, _Dim.rgb * bodyL, _Dim.a); if (_DuskOn > 0.5) PathOn(c, cell, hh, open);
                    // ---- 波の頭の線：水の面が急になった所の上の縁 ----
                    float st = length(tilt) + (n.g - 0.5) * 0.07 + (n.r - 0.5) * 0.05; half edge = lerp(1, saturate(g / 0.32), saturate((m.a - 0.75) * 4)); /* 砂浜の波打ちぎわでは、ちぎれて消える（その先は、水の先の泡の線が続ける） */ if (st > _Swell2.z && s.r > 0.3 && s.g > 0.6 && n.g > lerp(0.85, 0.22, edge)) { bool hot = st > _Swell2.z * 1.7 && lace > 0.34; line1 = 1; Over(c, _LineCol.rgb * foamL, hot ? 0.66 : lace > 0.5 ? 0.34 : 0.20); }
                }
                // ---- 泡：量の多い所ほど、多くのドットが点く。縁に、こい線 ----
                if (s.g > 0.45 || !sheet && g < 0) { half f = saturate((fo.r - _FoamCut.x) / (_FoamCut.y - _FoamCut.x)), on = lace + (n.r - 0.5) * 0.12, rim = saturate(1.6 - abs(m.a - 0.5) * 4) * (1 - smoothstep(_FoamRock.z, _FoamRock.w, m.r)); /* 岩のまわり（段1 その5）：太いかたまりにせず、網の線だけを残す。離れた所の、流れに運ばれる泡は、前のまま */ if (_CapeFall > 0.5) { float2 e1 = xz - _CapeFallAt.xy; float fr = length(float2(dot(e1, _CapeFallAt.zw) / (0.42 * ONE), dot(e1, float2(-_CapeFallAt.w, _CapeFallAt.z)) / (0.27 * ONE))); on += f * 0.50 * saturate(1.45 - fr + (n.g - 0.5) * 0.9); /* 滝の落ちる所は、すき間の少ない、泡のかたまり */ rim *= saturate((fr - 1.2) * 2); } if (f > 0 && on > max(1.02 - f * _FoamCut.z, rim * _FoamRock.x)) foam = max(foam, 0.94); else if (f > 0 && on > max(0.90 - f * _FoamCut.w, rim * _FoamRock.y)) foam = max(foam, 0.34); }
                if (_IdColor.a > 1.5) return half4(foam > 0.35 ? 1 : 0, line1, wetId, 1); if (foam > 0) Over(c, _FoamCol.rgb * foamL, foam); return c;
            }
        #endif
        #if defined(_FALL)
            // ================= 滝 =================
            // 落ち口からの道のり s（ドット）を、「流れにかかる時間 × 速さ」に直す：落ち口では遅く、35ドットほどで、決まった速さになる
            float Fallen(float s) { float k = 1 - _FallV.z; return s + 35 * log(max(1 - k * exp(-max(s, 0) / 35), 0.05)) - 35 * log(1 - k); }
            float FallHalf(float s) { return lerp(21.5, _FallO.z, pow(saturate(1 - (s - 6) / _FallO.w), 1.25)); }
            // 岩に当たる所：x＝岩の上で白くはねる強さ、y＝岩のかげ（水がうすい）の強さ
            float2 Hit(float4 r, float2 q) { float d = q.y - r.y, x = abs(q.x - r.x) / r.z; return float2(saturate(1.35 - x) * saturate(1 - abs(d + 3) / 9.0), saturate(1.15 - x) * saturate(d / 8) * saturate(1 - (d - 8) / 34.0)); }
            half4 FallAt(float2 q, bool front, half3 foamL, half3 bodyL, half3 sunL)
            {
                float t = _CapeSeaTime, h = FallHalf(q.y) * (front ? 0.86 : 1.12), low = saturate((q.y - 40) / 160); half col = Hash(floor(q.x) * 1.37 + (front ? 0 : 50)); q.x += sin(q.y * 0.045 - t * 1.3) * 1.6 * low; float x = abs(q.x) / h;
                // 筋：縦に長くのばした、むらの絵を2枚。違う速さで落とす。列ごとに、上下にずらす（同じ模様が並ばないように）
                float f = Fallen(q.y), v1 = front ? _FallV.x : _FallV.x * 0.86, v2 = _FallV.y; float y1 = floor(f - v1 * t + col * 23), y2 = floor(f - v2 * t + 311 + col * 11), px = floor(q.x) + (front ? 0.5 : 64.5); half4 a = Mura(float2(px, floor(y1 / 7) + 0.5), 0), b = Mura(float2(px * 0.5 + 37, floor(y2 / 13) + 0.5), 0), c = Mura(float2(px + 9, floor(y1 / 3) + 0.5), 0);
                float2 k0 = Hit(_FallR0, q), k1 = Hit(_FallR1, q); float hit = max(k0.x, k1.x), lee = max(k0.y, k1.y), lip = saturate(1 - q.y / 16), foot = saturate((q.y - _FallO.w + 12) / 26);
                /* むらの絵は、0〜1 に同じ割合でちらばる。m は、まん中 0・ばらつき 0.8 ほど。下のしきい値で、白・水色・うすい水・すき間の割合が決まる */ float m = (a.g - 0.5) * 2.15 + (b.g - 0.5) * 1.18 + (c.r - 0.5) * 1.45 + (_FallV.w - 0.3) * 3; m += hit * 1.15 + lip * 0.55 + foot * 0.70 - lee * 1.30 - saturate((x - 0.45) / 0.55) * 0.95; if (x > 1) return 0; if (q.y > _FallO.w + 21 - 11 * c.g - 5 * x * x) return 0; /* 下の端：筋ごとに、長さが違う */
                float3 cut = front ? float3(0.66, 0.10, -0.24) : float3(1.15, 0.40, -0.05); half4 w = m > cut.x ? _FallC0 : m > cut.y ? _FallC1 : m > cut.z ? _FallC2 : 0; return half4(w.rgb * w.a * lerp(bodyL, foamL, m > cut.y ? 1 : 0.4), w.a);
            }
            half4 PondAt(float2 xz, float2 q, half3 foamL, half3 bodyL, half3 sunL)
            {
                float t = _CapeSeaTime; float2 cell = xz * 128.0, dir = _FallT.zw; half4 n = Mura(cell, 0), c = 0; half r = Mura(floor(cell - dir * 7 * t) + 0.5, 0).a, r2 = Mura(floor(cell * 0.7 - dir * 11 * t) + 0.5, 0).g; if (r > 0.94) Over(c, lerp(_Lit.rgb * bodyL * 1.5, sunL, 0.25), 0.62); else if (r2 > 0.66) Over(c, _Lit.rgb * bodyL * 1.3, 0.26); else if (r2 < 0.30) Over(c, _Dim.rgb * bodyL, 0.22);
                float2 e = float2(q.x / 23, (q.y + 33) / 28); float rim = length(e) + (n.g - 0.5) * 0.20, out1 = saturate((q.y + 14) / 14); half lace = SAMPLE_TEXTURE2D_LOD(_Foam, sampler_PointRepeat, (floor(cell - dir * 9 * t) + 0.5) / _Size.w, 0).r; if (rim > 0.93 && q.y < -10 && lace > 0.55 || out1 > 0 && lace > 0.95 - out1 * 0.55) Over(c, _FallC0.rgb * foamL, 0.88); return c;
            }
            // ---- 段2 その4：明かりの映り込み。q＝(横, 明かりの真下からの道のり)。光の道と同じ描き方：短い横の線が並び、一部が、点いたり消えたりする。水のゆれで、横に少しずれる ----
            half4 GlintAt(float2 q, float len, float no)
            {
                float row = floor(q.y / 5), h0 = Hash(row * 1.9 + no * 13.1), sway = sin(_CapeSeaTime * 1.7 + row * 0.9 + no * 2.1) * (1.2 + 2.2 * q.y / len), x = q.x - sway - (h0 - 0.5) * 5, u = q.y / len, wide = lerp(6.5, 9.5, u) * lerp(0.6, 1.15, Hash(row * 4.3 + no)); float beat = Hash(row * 2.7 + no * 5.3), h = beat < 0.45 ? Hash(row * 3.1 + no * 7.7 + floor(_CapeSeaTime * 1.1 + beat * 9) * 1.9) : h0;
                if (u < 0 || u > 1 || abs(x) > wide || q.y - row * 5 > (h0 > 0.45 ? 3 : 2) || h > lerp(1.05, 0.42, u)) return 0; bool core = abs(x) < wide * 0.62 && u < 0.72; half a = (core ? 0.95 : 0.80) * saturate((1 - u) * 5 + 0.25); return half4((core ? half3(2.10, 0.86, 0.20) : half3(1.25, 0.36, 0.08)) * a, a);
            }
            // ---- その3d：落ちる水の筋。q＝(筋の横, 道のり)、h＝幅の半分、id＝筋の番号、shade＝うしろの筋ほど大きい、hit＝出っぱりに当たる強さ ----
            half4 StrandAt(float2 q, float h, float id, float shade, float hit, half3 foamL, half3 bodyL)
            {
                bool loose = h < 2.7 && id < 59; float t = _CapeSeaTime, s = q.y, low = saturate((s - 40) / 150), x = abs(q.x + sin(s * 0.06 - t * 1.5 + id) * 0.8 * low) / max(h, 0.5); if (x > 1) return 0; half col = Hash(floor(q.x) * 1.37 + id * 7.3); float v1 = _FallV.x * (0.90 + 0.13 * Hash(id)), v2 = _FallV.y; if (id > 59) { v1 = 46; v2 = 34; }
                float f = id > 59 ? s : Fallen(s), y1 = floor(f - v1 * t + col * 19 + id * 57), y2 = floor(f - v2 * t + 311 + col * 9 + id * 31), px = floor(q.x) + 0.5 + id * 23; half4 a = Mura(float2(px, floor(y1 / 7) + 0.5), 0), b = Mura(float2(px * 0.5 + 37, floor(y2 / 13) + 0.5), 0), c = Mura(float2(px + 9, floor(y1 / 3) + 0.5), 0);
                float lip = saturate(1 - s / 20), foot = saturate((s - _FallL.x + 22) / 24) * (id < 59), m = (a.g - 0.5) * 2.05 + (b.g - 0.5) * 1.15 + (c.r - 0.5) * 1.35 + hit * 1.2 + lip * 0.45 + foot * 0.55 - saturate((x - 0.35) / 0.65) * 1.05; if (loose) m = (b.g - 0.5) * 2.4 + (c.r - 0.5) * 1.6 - 0.05 - x * 0.4; if (id < 59 && s > _FallL.x + 2 - 9 * c.g - 4 * x * x) return 0;
                float3 cut = lerp(float3(0.50, 0.03, -0.52), float3(1.35, 0.38, -0.42), shade); half4 w = m > cut.x ? _FallC0 : m > cut.y ? _FallC1 : m > cut.z ? _FallC2 : 0; if (loose && m < cut.y) return 0; return half4(w.rgb * w.a * lerp(bodyL, foamL, m > cut.y ? 1 : 0.4) * lerp(1.02, 0.80, shade), w.a);
            }
            // ---- その3d：沢の水の面。q＝(横, 道のり)。流れの筋は、沢の線に沿って下る ----
            half4 StreamAt(float2 cell, float2 q, float hw, half3 foamL, half3 bodyL, half3 sunL)
            {
                float t = _CapeSeaTime, edge = abs(q.x) / hw; half4 n = Mura(cell, 0), c = 0; float fast = _StreamV.x * lerp(1, 0.72, edge * edge), y = q.y - fast * t; half r = Mura(float2(floor(q.x) + 0.5, floor(y / 6) + 0.5), 0).g, r2 = Mura(float2(floor(q.x / 2) + 40.5, floor((q.y - fast * 0.7 * t) / 9) + 0.5), 0).g, gl = Mura(float2(floor(q.x) + 11.5, floor(y / 3) + 0.5), 0).a;
                if (r > 0.86) Over(c, _FallC1.rgb * foamL, 0.62 * _StreamV.y + 0.12); else if (r2 > 0.70) Over(c, _Lit.rgb * bodyL * 1.4, 0.34); else if (r2 < 0.24) Over(c, _Dim.rgb * bodyL, 0.24); if (gl > 0.965) Over(c, lerp(_FallC0.rgb * foamL, sunL, 0.3), 0.75);
                // 段差：落ちる線と、その下の白い泡。岸ぎわの、細い泡
                float foam = 0; [unroll] for (int k = 0; k < 3; k++) { float d = q.y - _StreamS[k] + (n.g - 0.5) * 3 + 2 * sin(q.x * 0.7 + k * 2); foam = max(foam, d > -2 && d < 1.5 ? 1 : d >= 1.5 ? 0.80 - d / 15 : 0); } foam = max(foam, saturate(1 - (q.y + 1) / 9) * 0.75); foam = max(foam, saturate((q.y - _StreamS.w + 16) / 16) * 0.72); foam *= 0.55 + 0.9 * _StreamV.z; half p = Mura(float2(floor(q.x) + 70.5, floor((q.y - fast * 0.8 * t) / 3) + 0.5), 0).g; half la = SAMPLE_TEXTURE2D_LOD(_Foam, sampler_PointRepeat, float2(floor(q.x) + 0.5, floor(q.y - fast * 0.6 * t) + 0.5) / _Size.w, 0).r; if (foam > 0.02 && (p > 1.06 - foam * 0.85 || la > 1.0 - foam * 0.55)) Over(c, _FallC0.rgb * foamL, foam > 0.7 ? 0.92 : 0.74); else if (edge > 0.84 && p > 0.70 && n.r > 0.35) Over(c, _FallC1.rgb * foamL, 0.45); return c;
            }
            // ---- その3d：泉の上の、濡れた崖。q＝(横, 草地からの高さ)：まん中ほど、下ほど暗い（3段）。水のしみ出す、割れ目の暗い線 ----
            half4 SeepAt(float2 q, half3 bodyL, half3 foamL)
            {
                half4 n = Mura(q, 0), n2 = Mura(floor(q / float2(3, 9)) + 0.5, 0); float up = saturate(q.y / 88), d = abs(q.x + 5 * sin(q.y * 0.055 + 0.6)) - lerp(17, 3.5, sqrt(up)) + (n2.g - 0.5) * 11 + (n.r - 0.5) * 3; half a = q.y > 88 + 8 * (n2.r - 0.5) ? 0 : d < -3 ? 0.58 : d < 3 ? 0.44 : d < 7 ? 0.28 : d < 10 ? 0.14 : 0; float crack = abs(q.x + 1.6 * sin(q.y * 0.21) + 0.8 * sin(q.y * 0.6)) - lerp(3.2, 0.4, saturate(q.y / 40)); if (q.y < 40 && crack < 0) a = 0.90; bool shine = a > 0.4 && a < 0.8 && n2.r > 0.78 && n.g > 0.55; return half4(half3(0.015, 0.030, 0.042) * bodyL * a + (shine ? _FallC1.rgb * foamL * 0.12 : 0), a);
            }
        #endif
            half4 Frag(V i) : SV_Target
            {
            #if defined(_FALL)
                { Light s0 = GetMainLight(); half sh0 = SunShadow(i.wp + normalize(i.n.xyz) * 0.01); half3 am = SampleSH(half3(0, 1, 0)), da = s0.color * sh0, bo = Tone(am * WAmb() + da * _WaterSun), fo = Tone(am * FLight().x + da * FLight().y); half4 c = 0; float kind = i.uv.x; if (_IdColor.a > 0.5) { if (_IdColor.a > 2.5) discard; if (kind > 4.9 && kind < 5.5 || kind > 6.9 && kind < 7.9 || kind < 2.5) discard; }
                    if (kind > 29.5)
                    {
                        // 出さない所：桟橋の下・洞窟（_Map2 の暗さ）、岩・石・杭・陸の上（_Map の、岸までの距離が 0 より小さい所。それより高い物の上は、深さで隠れる）
                        float2 g = i.uv.yz, gx = ddx(g), gy = ddy(g); [loop] for (int k = 0; k < 4; k++) c += GlintAt(floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5, i.uv.w, i.n.y) * 0.25; half dark = SAMPLE_TEXTURE2D_LOD(_Map2, sampler_LinearClamp, MapUv(i.wp.xz), 0).r; c *= saturate(i.n.x) * saturate(1 - 1.6 * dark) * (MapAt(i.wp.xz).r > 0.015 ? 1 : 0); c.rgb *= max(i.n.x, 1);
                    }
                    else if (kind > 7.9 && kind < 8.95) { float2 g = i.uv.yz, gx = ddx(g), gy = ddy(g); float id = floor(i.uv.w), h = frac(i.uv.w) * 100, hit = i.n.x > 3.5 ? i.n.x - 4 : 0, shade = (kind - 8) / 0.9; [loop] for (int k = 0; k < 4; k++) { float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5; half4 w = StrandAt(q, h, id, shade, hit, fo, bo); c += (_IdColor.a > 1.5 ? half4(w.a > 0.93, w.a > 0.6 && w.a <= 0.93, w.a > 0.1 && w.a <= 0.6, w.a > 0.1) : w) * 0.25; } }
                    else if (kind > 8.95) c = half4(_FallC0.rgb * fo, 1) * 0.92;
                    else if (kind < 2.5) { float2 g = i.wp.xz * 128.0, gx = ddx(g), gy = ddy(g), l = i.uv.yz, lx = ddx(l), ly = ddy(l); float det = gx.x * gy.y - gx.y * gy.x; det = abs(det) > 1e-9 ? 1 / det : 0; [loop] for (int k = 0; k < 4; k++) { float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5, e = q - g, m = float2(e.x * gy.y - e.y * gy.x, gx.x * e.y - gx.y * e.x) * det; c += StreamAt(q, l + lx * m.x + ly * m.y, i.uv.w, fo, bo, da) * 0.25; } }
                    else if (kind > 5.1 && kind < 5.5) { float2 g = i.uv.yz, gx = ddx(g), gy = ddy(g); [loop] for (int k = 0; k < 4; k++) c += SeepAt(floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5, bo, fo) * 0.25; }
                    else
                    if (kind < 3.5) { float2 g = i.wp.xz * 128.0, gx = ddx(g), gy = ddy(g), l = i.uv.yz, lx = ddx(l), ly = ddy(l); [loop] for (int k = 0; k < 4; k++) c += PondAt((floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5) / 128.0, l + lx * Tap[k].x + ly * Tap[k].y, fo, bo, da) * 0.25; }
                    else if (kind < 4.5) { float2 g = i.uv.yz, gx = ddx(g), gy = ddy(g); [loop] for (int k = 0; k < 4; k++) { float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5; half4 w = FallAt(q, kind > 4.1, fo, bo, da); c += (_IdColor.a > 1.5 ? half4(w.a > 0.93, w.a > 0.6 && w.a <= 0.93, w.a > 0.1 && w.a <= 0.6, w.a > 0.1) : w) * 0.25; } }
                    else if (kind < 5.5)
                    {
                        // 濡れた岩：落ちる水のうしろと、両わき 0.2〜0.4P。3段で、外へうすくなる。下ほど、はねた水で広い
                        float2 g = i.uv.yz, gx = ddx(g), gy = ddy(g); [loop] for (int k = 0; k < 4; k++) { float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5; half4 n = Mura(q, 0), n2 = Mura(floor(q / float2(3, 9)) + 0.5, 0); float d = abs(q.x) - FallHalf(_FallO.w - q.y) - saturate((34 - q.y) / 34) * 9 + (n2.g - 0.5) * 13 + (n.r - 0.5) * 3; half a = d < -1 ? 0.62 : d < 8 ? 0.50 : d < 14 ? 0.34 : d < 19 ? 0.18 : 0; if (q.y > _FallO.w - 4) a *= 0.6; bool shine = d < 8 && n2.r > 0.80 && n.g > 0.5; c += half4(half3(0.015, 0.030, 0.042) * bo * a + (shine ? _FallC1.rgb * fo * 0.10 : 0), a) * 0.25; }
                    }
                    else if (kind < 6.9) c = half4(_FallC0.rgb * fo, 1) * 0.95;
                    else
                    {
                        // 水けむり：外形だけが、ゆっくり変わる。点の並び（網点）は、動かない
                        float2 q = floor(i.uv.yz) + 0.5, e = float2(q.x / 31, (q.y - 20) / 22); float s1 = 1 - dot(e, e) + (MuraSoft(q / 150 + float2(_CapeSeaTime * 0.013, -_CapeSeaTime * 0.021)).g - 0.5) * 0.8; float2 dt = q - 0.5; dt -= 2 * floor(dt * 0.5); float th = dt.x < 0.5 ? (dt.y < 0.5 ? 0.15 : 0.85) : (dt.y < 0.5 ? 0.62 : 0.38); if (s1 > th * 0.95 + 0.05) c = half4(_FallC0.rgb * fo, 1) * 0.20;
                    }
                    clip(c.a - 0.004); if (_IdColor.a > 0.5) { if (_IdColor.a < 1.5) return half4(_IdColor.rgb, 1); return kind > 5.5 && kind < 7.9 || kind > 8.95 ? half4(0, 0, 0, 1) + half4(1, 1, 1, 0) * 0.99 : half4(c.rgb, 1); } c.rgb = MixFogColor(c.rgb, unity_FogColor.rgb * c.a, i.n.w); return c; }
            #else
                Light sun = GetMainLight(); half sh = SunShadow(i.wp + float3(0, 0.004, 0)), dark = 1 - 0.80 * SAMPLE_TEXTURE2D_LOD(_Map2, sampler_LinearClamp, MapUv(i.wp.xz), 0).r; half3 amb = SampleSH(half3(0, 1, 0)) * dark, day = sun.color * (sh * dark); half3 body = Tone(amb * WAmb() + day * _WaterSun), foamL = Tone(amb * FLight().x + day * FLight().y); half4 c = 0;
                if (_IdColor.a > 2.5) discard; if (_IdColor.a > 0.5 && (_IdColor.a < 1.5 || i.uv.x > 1.5)) return half4(_IdColor.rgb, 1);
                if (i.uv.x > 1.5)
                {
                    // 台の縁の、水の断面：上の縁に明るい線、下ほど濃い（段の境は、ドットのぎざぎざ）
                    float2 g = float2(i.uv.y, i.wp.y - SeaLevel(i.wp.xz) / 128.0) * 128.0, gx = ddx(g), gy = ddy(g); for (int k = 0; k < 4; k++) { float2 q = floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5; float y = -q.y + (Mura(float2(q.x, 3.5), 0).g - 0.5) * 5; half4 w = -q.y < 2 ? _Cut0 : y < 9 ? _Cut1 : y < 18 ? half4(lerp(_Cut1.rgb, _Cut2.rgb, 0.5), lerp(_Cut1.a, _Cut2.a, 0.5)) : _Cut2; c += half4(w.rgb * (-q.y < 2 ? foamL : body) * w.a, w.a) * 0.25; }
                }
                else
                {
                    float2 g = i.wp.xz * 128.0, gx = ddx(g), gy = ddy(g); bool sheet = i.uv.x > 0.5; if (sheet) clip(i.wp.y);
                #if defined(_MOVE)
                    float2 light = normalize(sun.direction.xz + 1e-4); [loop] for (int k = 0; k < 4; k++) c += LayersMove((floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5) / 128.0, sheet, foamL, body, day, light) * 0.25;
                #else
                    [loop] for (int k = 0; k < 4; k++) c += Layers((floor(g + gx * Tap[k].x + gy * Tap[k].y) + 0.5) / 128.0, sheet, 0, foamL, body, day) * 0.25;
                #endif
                }
                clip(c.a - 0.004); c.rgb = MixFogColor(c.rgb, unity_FogColor.rgb * c.a, i.n.w); return c;
            #endif
            }
        #endif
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
            struct V { float4 pos : SV_POSITION; float4 up : TEXCOORD0; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 w = WallTop(TransformObjectToWorld(v.p), v.uv.w); o.pos = TransformWorldToHClip(w); o.up = float4(w, v.uv.w); return o; }
            half Frag(V i) : SV_Target { if (i.up.w > -2.5) clip(CutAt(SeaLevel(i.up.xz), i.up.w) - i.up.y); return i.pos.z; }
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
            struct V { float4 pos : SV_POSITION; half3 n : TEXCOORD0; float4 up : TEXCOORD1; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float3 w = WallTop(TransformObjectToWorld(v.p), v.uv.w); o.pos = TransformWorldToHClip(w); o.n = TransformObjectToWorldNormal(v.n); o.up = float4(w, v.uv.w); return o; }
            half4 Frag(V i) : SV_Target { if (i.up.w > -2.5) clip(CutAt(SeaLevel(i.up.xz), i.up.w) - i.up.y); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
