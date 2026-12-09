// 2026-12-09 塊F（板の計算を GPU の側へ移せるかの調査）の試験用。PixelBoardGpuLit.shader から読む。
// PixelBillboards（CPU で毎フレーム頂点を作り直す）と同じ決まりで、板の向き・奥行きのふくらみ・風の揺れを、頂点の側で計算する。
// メッシュは作ったあと送り直さない。板ごとの値は頂点に持たせる（PixelBillboardsGpu.cs が作る）。
//   POSITION  ＝ 板の基準点（風で動かす前。オブジェクトの座標）    NORMAL ＝ 陰影の法線（板ごとに固定）    TEXCOORD0 ＝ 絵の UV
//   TEXCOORD1 ＝ (sx, sy, 幅の半分, 高さ)  sx・sy は −1〜1（格子の位置）
//   TEXCOORD2 ＝ (全体のしなり, 組の揺れ, 細かい揺れ, 位相)  大きさはオブジェクトの座標の長さ（ドット ÷ dotsPerUnit）
//   TEXCOORD3 ＝ (組の位置 x, 組の位置 z（世界）, 組の遅れ（秒。負なら組なし）, 細かい揺れの速さ)
//   TEXCOORD4 ＝ (ふくらみの半径, 向け方（0＝カメラ、1＝縦軸）, 基準点（0＝中心、1＝下端）, 0)
//   TEXCOORD5 ＝ (草の風のシェーダーの揺れの大きさ（長さ。0 なら無し）, その速さ, 0, 0)
// カメラの向きは、PixelBillboardsGpu がカメラごとに渡す（_BoardCam*）。影を描くときも、今の板と同じく、そのカメラを向いた形で影を落とす。
#ifndef PIXELCITY_BOARD_GPU_INCLUDED
#define PIXELCITY_BOARD_GPU_INCLUDED

float4 _BoardCamPosWS;    // xyz ＝ カメラの位置、w ＝ 1 なら正射影
float4 _BoardCamRightWS;
float4 _BoardCamUpWS;
float4 _BoardCamFwdWS;
float4 _PixelWind;        // (強さ, 時間, 突風の強さ, 丸めの単位)  PixelWind.cs
float4 _PixelWindDir;     // (向き x, 向き z, 波の速さ, 波の間隔)

struct BoardAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 texcoord   : TEXCOORD0;
    float4 b1         : TEXCOORD1;
    float4 b2         : TEXCOORD2;
    float4 b3         : TEXCOORD3;
    float4 b4         : TEXCOORD4;
    float4 b5         : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// PixelWind.BendAt と同じ式
float BoardBendAt(float2 xz, float t)
{
    const float TwoPi = 6.2831853;
    float x = dot(xz, _PixelWindDir.xy);
    float wl = max(_PixelWindDir.w, 0.01);
    float w = sin(TwoPi * (x - _PixelWindDir.z * t) / wl);
    float g = sin(TwoPi * (x - _PixelWindDir.z * t * 0.8) / (wl * 4.3));
    float env = 1.0 + _PixelWind.z * pow(max(g, 0.0), 4.0);
    return env * (0.35 + 0.65 * w);
}

float3 BoardPositionOS(BoardAttributes b)
{
    float3 eye = TransformWorldToObject(_BoardCamPosWS.xyz);
    float3 camRight = normalize(TransformWorldToObjectDir(_BoardCamRightWS.xyz, false));
    float3 camUp = normalize(TransformWorldToObjectDir(_BoardCamUpWS.xyz, false));
    float3 camFwd = normalize(TransformWorldToObjectDir(_BoardCamFwdWS.xyz, false));
    bool ortho = _BoardCamPosWS.w > 0.5;

    float3 right, up;
    if (b.b4.y < 0.5) { right = camRight; up = camUp; }
    else
    {
        up = float3(0.0, 1.0, 0.0);
        float3 flat = float3(camFwd.x, 0.0, camFwd.z);
        if (dot(flat, flat) < 1e-6) flat = float3(camUp.x, 0.0, camUp.z);
        if (dot(flat, flat) < 1e-6) flat = float3(0.0, 0.0, 1.0);
        flat = normalize(flat);
        right = normalize(cross(float3(0.0, 1.0, 0.0), flat));
    }

    float3 p = b.positionOS.xyz;
    float strength = _PixelWind.x;
    float t = _PixelWind.y;
    float3 windOS = normalize(TransformWorldToObjectDir(float3(_PixelWindDir.x, 0.0, _PixelWindDir.y), false));
    if (strength > 0.0 && (b.b2.x != 0.0 || b.b2.y != 0.0 || b.b2.z != 0.0))
    {
        float3 rootWS = UNITY_MATRIX_M._m03_m13_m23;
        float treeBend = BoardBendAt(rootWS.xz, t);
        float groupBend = b.b3.z >= 0.0 ? BoardBendAt(b.b3.xy, t - b.b3.z) : 0.0;
        float amount = b.b2.x * treeBend + b.b2.y * groupBend + b.b2.z * sin((t * b.b3.w + b.b2.w) * 6.2831853);
        p += windOS * (amount * strength);
    }

    float sx = b.b1.x, sy = b.b1.y, hw = b.b1.z, h = b.b1.w;
    float3 center = b.b4.z < 0.5 ? p : p + up * (h * 0.5);
    float3 v = center + right * (sx * hw) + up * (sy * h * 0.5);
    if (b.b4.x > 0.0)
    {
        float k = sqrt(max(0.0, 1.0 - (sx * sx + sy * sy)));
        if (k > 0.0)
        {
            float3 toEye = ortho ? -camFwd : normalize(eye - v);
            v += toEye * (b.b4.x * k);
        }
    }

    // 草の風のシェーダー（SG_PixelWindLit）の揺れと同じ式（その素材で描いていた板だけ）
    if (b.b5.x > 0.0 && strength > 0.0)
    {
        float hh = saturate(b.texcoord.y);
        float3 posWS = TransformObjectToWorld(v);
        float x = dot(posWS.xz, _PixelWindDir.xy);
        float wl = max(_PixelWindDir.w, 0.01);
        float w = sin(6.2831853 * (x - _PixelWindDir.z * t) / wl);
        float g = sin(6.2831853 * (x - _PixelWindDir.z * t * 0.8) / (wl * 4.3));
        float env = 1.0 + _PixelWind.z * pow(max(g, 0.0), 4.0);
        float bend = env * (0.35 + 0.65 * w);
        float flutter = 0.15 * sin(6.2831853 * (t * b.b5.y + dot(posWS.xz, float2(1.7, 2.3))));
        float3 dirSG = TransformWorldToObjectDir(float3(_PixelWindDir.x, 0.0, _PixelWindDir.y), false); // 草のシェーダーと同じく、長さをそろえない
        v += dirSG * (b.b5.x * strength * hh * (bend + flutter));
    }
    return v;
}

#endif
