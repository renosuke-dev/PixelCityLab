# -*- coding: utf-8 -*-
"""
塊B：乗用車（Blender で作る。2026-12-10）。名前 Car01_B、色は 赤（Red）と 青（Blue）。
形の大もとの数字は、このファイルの先頭の S にまとめた（変えて、Unity のメニュー「PixelCity > 車 > Blenderで作る > 乗用車」で作り直す）。
長さはメートル。Y＝前、X＝右、Z＝上。原点＝車の中心の地面。大きさは今の乗用車（C#）と同じ：長さ 4.38・幅 1.69・高さ 1.44。
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car_lib as C

YF, YR = 2.19, -2.19          # 前の端・後ろの端
Y_WSB, Y_RF, Y_RR, Y_RWB = 1.00, 0.10, -0.95, -1.58  # 前の窓の下・屋根の前・屋根の後ろ・後ろの窓の下
S = {
    "name": "Car01_B",
    "y_front": YF, "y_rear": YR, "y_wsb": Y_WSB,
    "axles": [(1.33, 0.30), (-1.26, 0.30)],               # 車軸の位置（y）と車輪の半径
    "wheel": {"r": 0.30, "rim_r": 0.205, "width": 0.19, "inset": 0.035, "seg": 18},
    "arch_r": 0.37, "arch_in": 0.30, "arch_dz": 0.02,      # 車輪のまわりのくり抜き（半径、車体の横から内への深さ）
    "flare": 0.012, "flare_len": 0.42,                     # 車輪のまわりのふくらみ
    "tumble": 0.06, "shoulder": 0.05,                      # 窓の面の内への傾き、肩の線
    "max_gap": 0.42, "nose_r": 0.05, "tail_r": 0.05, "end_inset": 0.04, "end_zshrink": 0.08, "end_bulge": 0.015, "end_crease": 0.35,
    "subsurf": 1, "smooth_deg": 38,
    "feature_y": [YF - 0.18, 1.62, 1.33, Y_WSB, 0.86, 0.45, Y_RF, 0.02, -0.06, -0.50, -0.92, Y_RR, -1.26, Y_RWB, YR + 0.18],
    # 長さの位置（y）ごとの高さと幅（キーの間はなめらかに補間）
    "curves": {
        "bottom": [(YF, 0.30), (2.05, 0.24), (1.8, 0.20), (-1.8, 0.20), (-2.05, 0.25), (YR, 0.32)],
        "hw":     [(YF, 0.78), (2.05, 0.815), (1.7, 0.835), (0.0, 0.845), (-1.7, 0.84), (-2.05, 0.82), (YR, 0.79)],
        "belt":   [(YF, 0.70), (2.0, 0.80), (1.5, 0.84), (Y_WSB, 0.89), (0.0, 0.925), (-0.95, 0.955), (Y_RWB, 0.975), (-2.10, 0.96), (YR, 0.915)],
        "wintop": [(YF, 0.72), (2.0, 0.83), (1.5, 0.86), (Y_WSB, 0.915), (0.7, 1.05), (0.35, 1.21), (Y_RF, 1.30), (-0.45, 1.315), (Y_RR, 1.29), (-1.30, 1.13), (Y_RWB, 0.995), (-2.10, 0.98), (YR, 0.935)],
        "edge":   [(YF, 0.73), (2.0, 0.845), (1.5, 0.875), (Y_WSB, 0.925), (0.7, 1.07), (0.35, 1.235), (Y_RF, 1.33), (-0.45, 1.35), (Y_RR, 1.32), (-1.30, 1.15), (Y_RWB, 1.015), (-2.10, 0.99), (YR, 0.95)],
        "top":    [(YF, 0.74), (2.0, 0.86), (1.5, 0.895), (Y_WSB, 0.94), (0.7, 1.10), (0.35, 1.28), (Y_RF, 1.40), (-0.42, 1.44), (Y_RR, 1.40), (-1.30, 1.20), (Y_RWB, 1.04), (-2.10, 1.01), (YR, 0.965)],
        "hwtop":  [(YF, 0.62), (2.0, 0.70), (1.1, 0.72), (Y_WSB, 0.70), (Y_RF, 0.62), (Y_RR, 0.62), (Y_RWB, 0.69), (-2.0, 0.70), (YR, 0.64)],
    },
    # ガラス：横（窓の下〜上の帯）と上（前の窓・後ろの窓）。（前の y、後ろの y）
    "glass": {"side": [(0.86, 0.02), (-0.06, -0.92)], "side_trim": [(Y_WSB, 0.86), (0.02, -0.06)], "top": [(Y_WSB, Y_RF), (Y_RR, Y_RWB)]},
    "glass_inset": 0.018, "glass_depth": 0.008,
    "mirror": {"y": 0.88, "z": 0.99, "arm": 0.035, "w": 0.13, "d": 0.07, "h": 0.095},
}

# 合わせ目の溝（面の近くの点の列、面へ投影する向き）。右だけ書き、左は映す
def _seams():
    out = []
    def vline(y, z0, z1, n=9):
        return [(0.9, y, z0 + (z1 - z0) * i / (n - 1)) for i in range(n)]
    side = [vline(0.95, 0.30, 0.86), vline(-0.02, 0.30, 0.90), vline(-0.94, 0.55, 0.93)]
    for p in side:
        out.append((p, (1, 0, 0)))
        out.append(([(-x, y, z) for (x, y, z) in p], (-1, 0, 0)))
    hood_side = [(0.66, 2.04 - i * (2.04 - 1.05) / 8, 0.9) for i in range(9)]
    out.append((hood_side, (0, 0, 1), "paint")); out.append(([(-x, y, z) for (x, y, z) in hood_side], (0, 0, 1), "paint"))
    out.append(([(-0.66 + i * 1.32 / 10, 1.05, 0.9) for i in range(11)], (0, 0, 1)))
    out.append(([(-0.64 + i * 1.28 / 10, 2.06, 0.8) for i in range(11)], (0, 0.5, 0.86)))
    trunk_side = [(0.66, -1.66 - i * (2.10 - 1.66) / 5, 1.0) for i in range(6)]
    out.append((trunk_side, (0, 0, 1), "paint")); out.append(([(-x, y, z) for (x, y, z) in trunk_side], (0, 0, 1), "paint"))
    out.append(([(-0.66 + i * 1.32 / 10, -1.66, 1.0) for i in range(11)], (0, 0, 1)))
    return out
S["seams"] = _seams()

# 面に沿わせる部品（外から見た平面の上の輪郭。c は右側の中心。左は映す）
FRONT = {"u": (-1, 0, 0), "v": (0, 0, 1), "d": (0, 1, 0)}
BACK = {"u": (1, 0, 0), "v": (0, 0, 1), "d": (0, -1, 0)}
RIGHT = {"u": (0, 1, 0), "v": (0, 0, 1), "d": (1, 0, 0)}
S["patches"] = [
    dict(name="前照灯", c=(0.585, YF, 0.635), outline=[(-0.205, -0.07), (0.16, -0.078), (0.205, -0.02), (0.2, 0.06), (-0.17, 0.078), (-0.205, 0.03)], role="Light", side_role="Trim", out=0.004, subdiv=1, **FRONT),
    dict(name="グリル", c=(0.0, YF, 0.60), outline=C.rounded_rect(0.50, 0.135, 0.03), role="Bumper", side_role="Trim", out=0.003, mirror=False, **FRONT),
    dict(name="前のバンパー", c=(0.0, YF, 0.43), outline=C.rounded_rect(1.50, 0.30, 0.08, 2), role="Paint", out=0.016, in_=0.01, mirror=False, subdiv=0, **FRONT),
    dict(name="尾灯", c=(0.62, YR, 0.83), outline=[(-0.17, -0.07), (0.15, -0.095), (0.17, -0.06), (0.17, 0.095), (-0.15, 0.08), (-0.17, 0.04)], role="Light", side_role="Trim", out=0.004, subdiv=1, **BACK),
    dict(name="後ろのバンパー", c=(0.0, YR, 0.45), outline=C.rounded_rect(1.50, 0.30, 0.08, 2), role="Paint", out=0.016, mirror=False, subdiv=0, **BACK),
    dict(name="前のドアの取っ手", c=(0.9, 0.40, 0.84), outline=C.rounded_rect(0.125, 0.032, 0.012, 2), role="Chrome", out=0.012, in_=0.006, subdiv=0, **RIGHT),
    dict(name="後ろのドアの取っ手", c=(0.9, -0.55, 0.86), outline=C.rounded_rect(0.125, 0.032, 0.012, 2), role="Chrome", out=0.012, in_=0.006, subdiv=0, **RIGHT),
]
for p in S["patches"]:
    if "in_" in p:
        p["in"] = p.pop("in_")
# 右の取っ手は、右の面の平面で u が前（+Y）。左に映すとき u の x だけ反転するので、左は u＝+Y のまま（外から見て右が後ろ）になる。輪郭は左右対称なので問題ない


# ---- 絵（塊B-2）
S["colors"] = [("Red", "#AA4034"), ("Blue", "#38588C")]   # 今の乗用車（C#）の赤と青と同じ色
S["wheel"].update({"sprite": "wh_sedan", "tread": "wh_tread"})
S["step"] = 0.055               # 明暗の段の幅（★塊E で 0.045 → 0.055。段を見えやすく）
S.update({"horizon": 0.07, "horizon_at": 0.56, "grain": 0.025, "flake": 0.03, "dither_w": 0.40})  # ★塊E：側面の映り込みの帯、細かいむら、明暗の点、ディザの幅
S.update({"sh_up": 0.14, "sh_low": 0.12, "sh_ao": 0.6, "sh_edge": 0.22, "tuck": 0.04})  # 陰影の強さ（上向きの明るさ、下ほど暗く、AO、角の明るい線）、下のすぼまり
S["body_lines"] = [dict(**{"from": "belt"}, dz=-0.055, y=(1.95, -2.05)), dict(z=0.47, y=(0.92, -0.90), hi=1.08, lo=0.85)]
S["ao_dist"] = 0.6; S["ao_samples"] = 48
TOP = {"u": (1, 0, 0), "v": (0, 1, 0), "n": (0, 0, 1)}
FRONTd = {"u": (-1, 0, 0), "v": (0, 0, 1), "n": (0, 1, 0)}
BACKd = {"u": (1, 0, 0), "v": (0, 0, 1), "n": (0, -1, 0)}
RIGHTd = {"u": (0, 1, 0), "v": (0, 0, 1), "n": (1, 0, 0)}
S["decals"] = [
    dict(img="dt_fbumper", c=(0.0, YF, 0.43), mode="tint", roles=["Paint", "Bumper", "Under"], mirror=False, **FRONTd),
    dict(img="ca_plate", c=(0.0, YF, 0.40), roles=["Paint", "Bumper"], mirror=False, **FRONTd),
    dict(img="sa_grille", c=(0.0, YF, 0.60), roles=["Bumper", "Trim", "Paint"], mirror=False, **FRONTd),
    dict(img="sa_head", c=(0.585, YF, 0.635), roles=["Light", "Trim"], **FRONTd),
    dict(img="dt_rbumper", c=(0.0, YR, 0.45), mode="tint", roles=["Paint", "Bumper", "Under"], mirror=False, **BACKd),
    dict(img="ca_plate", c=(0.0, YR, 0.66), roles=["Paint"], mirror=False, **BACKd),
    dict(img="sa_tail", c=(0.62, YR, 0.83), roles=["Light", "Trim"], **BACKd),
    dict(img="ca_handle", c=(0.9, 0.40, 0.84), roles=["Chrome", "Paint"], **RIGHTd),
    dict(img="ca_handle", c=(0.9, -0.55, 0.86), roles=["Chrome", "Paint"], **RIGHTd),
    dict(img="dt_fuel", c=(0.9, -1.72, 0.86), roles=["Paint"], mode="tint", mirror=False, **RIGHTd),
    dict(img="dt_rocker", c=(0.9, 0.42, 0.27), roles=["Paint", "Under", "Bumper"], depth=0.2, **RIGHTd),
    dict(img="dt_rocker", c=(0.9, -0.33, 0.27), roles=["Paint", "Under", "Bumper"], depth=0.2, **RIGHTd),
    dict(img="dt_wiper", c=(0.24, Y_WSB - 0.07, 0.97), roles=["Glass", "Trim"], depth=0.2, **TOP),
    dict(img="dt_cowl", c=(0.0, Y_WSB + 0.035, 0.95), roles=["Paint", "Glass", "Trim"], mirror=False, depth=0.15, **TOP),
]
# 線の飾り：窓の下のモール（めっき色、1ドット）、トランクの飾りの帯（めっき色）
S["belt_molding"] = {"color": "#B9C0C6", "dark": "#1E2024", "y": (0.86, -0.92)}
S["rects"] = [
    dict(c=(0.0, YR, 0.79), w=0.80, h=0.03, color="#B4BAC0", roles=["Paint"], mirror=False, **BACKd),
]

if __name__ == "__main__":
    C.run(S, __file__)
