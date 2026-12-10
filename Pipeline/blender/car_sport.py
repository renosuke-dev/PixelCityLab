# -*- coding: utf-8 -*-
"""
塊C：スポーツ寄りの乗用車（Blender で作る。2026-12-10）。名前 Sport01_B、色は 青（Blue）と 白（White）。
実在の車種には似せない。「低くて幅の広い、スポーツ寄りの4ドアの乗用車」という一般的な型として、このプロジェクトの車として作る。
エンブレム・文字・車名・メーカー名は入れない。ナンバーは今の車と同じ読めない模様。
前回（C#、Sport01_C3）の数字を土台にした：長さ 4.59・幅 1.84（車輪のまわりの張り出しを含む。張り出しのない所 1.75）・高さ 1.38、車輪の半径 0.32、前後の車軸の間 2.67。
形の向き（指示の表）：横から見て前から後ろへ1本の流れる線／鼻先を低く丸く／ライトは細く外へ向かって上がる／ボンネットの中央がゆるく盛り上がり、
口は切り欠きで作る（箱を置かない）／屋根は弓なり、後ろの窓は長く寝る／肩の線が後ろへ上がる、ドアの下にくびれ、車輪のまわりは曲面でふくらむ／
トランクの端が少し跳ね上がる（★羽根は付けず、トランクの形で跳ね上げた）／大きめのホイール、うすいタイヤ、車体と車輪のすき間は小さく。
"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import car_lib as C

YF, YR = 2.295, -2.295
Y_WSB, Y_RF, Y_RR, Y_RWB = 0.95, -0.05, -0.80, -1.70   # 前の窓の下・屋根の前・屋根の後ろ・後ろの窓の下（前の窓は 1.0m、後ろの窓は 0.9m の長さで寝る）
S = {
    "name": "Sport01_B",
    "y_front": YF, "y_rear": YR, "y_wsb": Y_WSB,
    "axles": [(1.38, 0.32), (-1.29, 0.32)],
    "wheel": {"r": 0.32, "rim_r": 0.238, "width": 0.235, "inset": 0.022, "seg": 18},
    "arch_r": 0.352, "arch_in": 0.33, "arch_dz": 0.012,      # すき間を小さく（タイヤの上 3cm）
    "flare": 0.045, "flare_len": 0.40,                        # 車輪のまわりのふくらみ（4.5cm）。間（ドアの下）は細く＝くびれ
    "tumble": 0.075, "shoulder": 0.04,
    "max_gap": 0.50, "nose_r": 0.05, "tail_r": 0.05, "end_inset": 0.045, "end_zshrink": 0.12, "end_bulge": 0.03, "end_crease": 0.25,
    "subsurf": 1, "smooth_deg": 38, "tuck": 0.05,
    "feature_y": [YF - 0.20, 1.70, 1.38, Y_WSB, 0.80, Y_RF, -0.12, -0.19, Y_RR, -0.95, -1.29, Y_RWB, -2.05, YR + 0.16],
    "curves": {
        "bottom": [(YF, 0.24), (2.15, 0.17), (1.9, 0.15), (-1.9, 0.15), (-2.15, 0.20), (YR, 0.27)],
        "hw":     [(YF, 0.80), (2.15, 0.85), (1.8, 0.868), (0.0, 0.875), (-1.8, 0.872), (-2.15, 0.855), (YR, 0.82)],
        "belt":   [(YF, 0.60), (2.1, 0.70), (1.6, 0.765), (Y_WSB, 0.84), (0.0, 0.875), (-0.95, 0.91), (Y_RWB, 0.935), (-2.15, 0.925), (YR, 0.865)],
        "wintop": [(YF, 0.62), (2.1, 0.72), (1.6, 0.785), (Y_WSB, 0.862), (0.5, 1.06), (0.15, 1.215), (Y_RF, 1.265), (-0.45, 1.275), (Y_RR, 1.24), (-1.2, 1.08), (Y_RWB, 0.955), (-2.15, 0.945), (YR, 0.885)],
        "edge":   [(YF, 0.63), (2.1, 0.735), (1.6, 0.795), (Y_WSB, 0.872), (0.5, 1.075), (0.15, 1.24), (Y_RF, 1.295), (-0.45, 1.305), (Y_RR, 1.265), (-1.2, 1.10), (Y_RWB, 0.968), (-2.15, 0.962), (YR, 0.895)],
        "top":    [(YF, 0.645), (2.1, 0.775), (1.6, 0.845), (1.2, 0.878), (Y_WSB, 0.89), (0.5, 1.10), (0.15, 1.29), (Y_RF, 1.355), (-0.40, 1.38), (Y_RR, 1.35), (-1.2, 1.15), (Y_RWB, 0.99), (-2.0, 0.975), (-2.20, 0.995), (YR, 0.91)],
        "hwtop":  [(YF, 0.62), (2.1, 0.72), (1.4, 0.74), (Y_WSB, 0.70), (Y_RF, 0.60), (Y_RR, 0.60), (Y_RWB, 0.70), (-2.15, 0.73), (YR, 0.66)],
    },
    "glass": {"side": [(0.80, -0.12), (-0.19, -0.95)], "side_trim": [(Y_WSB, 0.80), (-0.12, -0.19)], "top": [(Y_WSB, Y_RF), (Y_RR, Y_RWB)]},
    "glass_inset": 0.016, "glass_depth": 0.008,
    "mirror": {"y": 0.82, "z": 0.93, "arm": 0.03, "w": 0.13, "d": 0.065, "h": 0.085},
    "symmetrize": True,
    # ★2026-12-10 スポーツ寄りの描き込み：ボンネットの空気の取り入れ口は、切り欠きをやめ、面のふくらみと奥へへこんだ口（scoop）にした
    "cutouts": [],
}


def _seams():
    out = []
    def vline(y, z0, z1, n=9):
        return [(0.95, y, z0 + (z1 - z0) * i / (n - 1)) for i in range(n)]
    for p in [vline(0.98, 0.26, 0.80), vline(-0.155, 0.24, 0.85), vline(-0.98, 0.55, 0.89)]:
        out.append((p, (1, 0, 0)))
        out.append(([(-x, y, z) for (x, y, z) in p], (-1, 0, 0)))
    hood_side = [(0.68, 2.12 - i * (2.12 - 1.00) / 8, 0.85) for i in range(9)]
    out.append((hood_side, (0, 0, 1), "paint")); out.append(([(-x, y, z) for (x, y, z) in hood_side], (0, 0, 1), "paint"))
    out.append(([(-0.68 + i * 1.36 / 10, 1.00, 0.88) for i in range(11)], (0, 0, 1)))
    out.append(([(-0.62 + i * 1.24 / 10, 2.17, 0.72) for i in range(11)], (0, 0.5, 0.86)))
    trunk_side = [(0.68, -1.76 - i * (2.20 - 1.76) / 5, 0.98) for i in range(6)]
    out.append((trunk_side, (0, 0, 1), "paint")); out.append(([(-x, y, z) for (x, y, z) in trunk_side], (0, 0, 1), "paint"))
    out.append(([(-0.68 + i * 1.36 / 10, -1.76, 0.98) for i in range(11)], (0, 0, 1)))
    return out
S["seams"] = _seams()

FRONT = {"u": (-1, 0, 0), "v": (0, 0, 1), "d": (0, 1, 0)}
BACK = {"u": (1, 0, 0), "v": (0, 0, 1), "d": (0, -1, 0)}
RIGHT = {"u": (0, 1, 0), "v": (0, 0, 1), "d": (1, 0, 0)}
# 前照灯：細く、外（右のライトでは u の −）へ向かって上がる
HEAD = [(-0.235, 0.03), (-0.205, 0.062), (0.0, 0.035), (0.205, 0.0), (0.235, -0.032), (0.20, -0.05), (0.0, -0.022), (-0.215, 0.006)]
TAIL = [(-0.22, -0.035), (0.20, -0.05), (0.225, -0.02), (0.22, 0.05), (-0.20, 0.05), (-0.225, 0.02)]
# ---- 2026-12-10 スポーツ寄りの描き込み 塊B：部品を形で足す（★形と並べ方は自分で決めた。実在の車種には似せない。エンブレム・文字はなし）
# 前の面の並び（高さ）：鼻先の上 0.645 → 前照灯 0.48〜0.60（外ほど高い）→ 上のグリル 0.43〜0.49 → 下の大きな開口・左右の小さな開口 0.28〜0.40 → 黒い樹脂の張り出し 0.22〜0.25
FRONT_IN = {"u": (-1, 0, 0), "v": (0, 0, 1), "d": (0, 1, 0)}   # 右の部品：絵の右＝内側（車の中央）。左は鏡に映す
BACK_IN = {"u": (-1, 0, 0), "v": (0, 0, 1), "d": (0, -1, 0)}    # 右の尾灯：絵の右＝内側（後ろから見て）
HEAD2 = [(u * 1.06, v * 1.12) for (u, v) in HEAD]                  # 前照灯のへこみ（横 0.50 × 縦 0.125m ＝ 32×8 ドット）
TAIL2 = [(-0.235, 0.055), (0.225, 0.0), (0.235, -0.015), (0.225, -0.05), (-0.225, -0.055), (-0.235, -0.04)]   # 尾灯のへこみ（外が高く、内へ細い。30×7 ドット）
TAIL_LINE = [(-0.215, 0.036), (0.205, -0.006), (0.205, -0.020), (-0.215, 0.020)]                               # 尾灯の中の、光る線（形）
LOWER = [(-0.40, 0.06), (0.40, 0.06), (0.45, 0.0), (0.42, -0.06), (-0.42, -0.06), (-0.45, 0.0)]                # 下の大きな開口（下が少し広い六角形）
S["recesses"] = [
    dict(name="前照灯", c=(0.555, YF, 0.535), outline=HEAD2, depth=0.035, wall="Trim", back="Light", flat="curve", **FRONT_IN),
    dict(name="上のグリル", c=(0.0, YF, 0.46), outline=C.rounded_rect(0.56, 0.06, 0.02, 2), depth=0.03, wall="Trim", back="Bumper", mirror=False, **FRONT_IN),
    dict(name="下の大きな開口", c=(0.0, YF, 0.34), outline=LOWER, depth=0.045, wall="Trim", back="Bumper", mirror=False, **FRONT_IN),
    dict(name="横の小さな開口", c=(0.63, YF, 0.34), outline=C.rounded_rect(0.18, 0.12, 0.03, 2), depth=0.035, wall="Trim", back="Bumper", **FRONT_IN),
    dict(name="尾灯", c=(0.56, YR, 0.765), outline=TAIL2, depth=0.03, wall="Trim", back="Light", **BACK_IN),
    dict(name="ナンバーの台", c=(0.0, YR, 0.56), outline=C.rounded_rect(0.375, 0.19, 0.02, 2), depth=0.02, wall="Trim", back="Bumper", mirror=False, **BACK_IN),
]
# 車輪のまわりの黒い樹脂の縁取り（弧の帯）：車軸のまわりの、−25°〜205°（前の下 → 上 → 後ろの下）
def arch_band(r_in, r_out, a0=-25.0, a1=205.0, n=14):
    outer = [(r_out * math.cos(math.radians(a0 + (a1 - a0) * i / n)), r_out * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
    inner = [(r_in * math.cos(math.radians(a1 - (a1 - a0) * i / n)), r_in * math.sin(math.radians(a1 - (a1 - a0) * i / n))) for i in range(n + 1)]
    return outer + inner
ARCH = arch_band(S["arch_r"] + 0.004, S["arch_r"] + 0.042)
ZA = S["wheel"]["r"] + S["arch_dz"]
WS_N = (0.0, 0.351, 0.936); WS_V = (0.0, -0.936, 0.351)        # 前の窓の面の向きと、窓に沿って上
RW_N = (0.0, -0.302, 0.953); RW_V = (0.0, 0.953, 0.302)        # 後ろの窓
S["patches"] = [
    # 前
    dict(name="前照灯のレンズ（外）", c=(0.672, YF, 0.548), outline=C.ellipse(0.022, 0.022, 8), role="Light", side_role="Chrome", out=0.016, in_=0.004, subdiv=0, **FRONT_IN),
    dict(name="前照灯のレンズ（内）", c=(0.592, YF, 0.540), outline=C.ellipse(0.020, 0.020, 8), role="Light", side_role="Chrome", out=0.016, in_=0.004, subdiv=0, **FRONT_IN),
    dict(name="横の開口の灯り", c=(0.665, YF, 0.315), outline=C.ellipse(0.026, 0.026, 8), role="Light", side_role="Chrome", out=0.016, in_=0.004, subdiv=0, **FRONT_IN),
    dict(name="前のナンバー", c=(0.0, YF, 0.335), outline=C.rounded_rect(0.33, 0.165, 0.012, 2), role="Bumper", side_role="Trim", out=0.038, in_=0.004, mirror=False, subdiv=0, **FRONT_IN),
    dict(name="黒い樹脂の張り出し（前）", c=(0.0, YF, 0.235), outline=C.rounded_rect(1.56, 0.03, 0.01, 2), role="Bumper", side_role="Bumper", out=0.042, in_=0.01, mirror=False, subdiv=2, **FRONT_IN),
    # ボンネット：前の窓の手前の黒い帯と、ワイパー2本
    dict(name="前の窓の手前の黒い帯", c=(0.0, Y_WSB + 0.035, 0.89), outline=C.rounded_rect(1.30, 0.07, 0.01, 2), role="Trim", out=0.004, in_=0.006, mirror=False, subdiv=2, u=(1, 0, 0), v=(0, 1, 0), d=(0, 0, 1)),
    dict(name="ワイパー（左）", c=(-0.20, 0.895, 0.915), outline=C.rounded_rect(0.50, 0.016, 0.006, 1), role="Trim", out=0.014, in_=0.004, mirror=False, subdiv=1, rot=5.0, asym=True, u=(1, 0, 0), v=WS_V, d=WS_N),
    dict(name="ワイパー（右）", c=(0.33, 0.895, 0.915), outline=C.rounded_rect(0.46, 0.016, 0.006, 1), role="Trim", out=0.014, in_=0.004, mirror=False, subdiv=1, rot=5.0, asym=True, u=(1, 0, 0), v=WS_V, d=WS_N),
    # 側面：車輪のまわりの縁取り、ドアの下の帯（サイドスカート）、ドアの取っ手
    dict(name="前の車輪のまわりの縁取り", c=(0.93, S["axles"][0][0], ZA), outline=ARCH, role="Trim", side_role="Trim", out=0.012, in_=0.008, subdiv=0, **RIGHT),
    dict(name="後ろの車輪のまわりの縁取り", c=(0.93, S["axles"][1][0], ZA), outline=ARCH, role="Trim", side_role="Trim", out=0.012, in_=0.008, subdiv=0, **RIGHT),
    dict(name="ドアの下の帯", c=(0.92, 0.045, 0.215), outline=C.rounded_rect(1.86, 0.07, 0.015, 1), role="Trim", side_role="Trim", out=0.018, in_=0.008, subdiv=2, **RIGHT),
    dict(name="前のドアの取っ手", c=(0.95, 0.38, 0.79), outline=C.rounded_rect(0.12, 0.028, 0.012, 2), role="Chrome", out=0.009, in_=0.006, subdiv=0, **RIGHT),
    dict(name="後ろのドアの取っ手", c=(0.95, -0.58, 0.82), outline=C.rounded_rect(0.12, 0.028, 0.012, 2), role="Chrome", out=0.009, in_=0.006, subdiv=0, **RIGHT),
    # 後ろ：尾灯の中の光る線、トランクの端の跳ね上げ、後ろのワイパー、ディフューザー、中央の赤い灯り
    dict(name="尾灯の光る線", c=(0.56, YR, 0.765), outline=TAIL_LINE, role="Light", side_role="Light", out=0.012, in_=0.004, subdiv=0, **BACK_IN),
    dict(name="トランクの端の跳ね上げ", c=(0.0, -2.17, 0.99), outline=C.rounded_rect(1.24, 0.05, 0.015, 2), role="Paint", side_role="Paint", out=0.022, in_=0.006, mirror=False, subdiv=2, u=(1, 0, 0), v=(0, 1, 0), d=(0, 0, 1)),
    dict(name="後ろのワイパー", c=(0.05, -1.60, 0.99), outline=C.rounded_rect(0.42, 0.014, 0.006, 1), role="Trim", out=0.012, in_=0.004, mirror=False, subdiv=1, rot=-8.0, asym=True, u=(1, 0, 0), v=RW_V, d=RW_N),
    dict(name="ディフューザー", c=(0.0, YR, 0.29), outline=C.rounded_rect(1.12, 0.13, 0.03, 2), role="Bumper", side_role="Trim", out=0.012, mirror=False, subdiv=0, **BACK),
    dict(name="後ろの中央の赤い灯り", c=(0.0, YR, 0.255), outline=C.rounded_rect(0.10, 0.035, 0.008, 1), role="Light", side_role="Trim", out=0.022, in_=0.004, mirror=False, subdiv=0, **BACK_IN),
]
for p in S["patches"]:
    if "in_" in p:
        p["in"] = p.pop("in_")
# 閉じた形の部品
S["scoop"] = {"y_back": 1.46, "y_front": 1.80, "w_back": 0.30, "w_front": 0.42, "h": 0.035, "lip": 0.025, "nu": 6, "nv": 5}
S["fins"] = [dict(x=x, y=YR, z0=0.225, z1=0.335, h=0.05, t=0.012) for x in (0.08, 0.20, 0.32)]
S["exhausts"] = [dict(x=x, y=YR + 0.10, z=0.265, r_out=0.034, r_in=0.026, len=0.14, hole=0.05, seg=10) for x in (0.45, 0.57)]
S["antenna"] = {"y": -0.62, "w": 0.045, "h": 0.055, "profile": [(-0.075, -0.008), (0.09, -0.008), (0.085, 0.004), (0.02, 0.030), (-0.045, 0.055), (-0.075, 0.045)]}
# 車輪：細いスポーク 10本（すき間は奥へ抜ける）、うすいタイヤ（ホイールの半径 0.25、タイヤの厚み 7cm）、奥にブレーキの円盤と色の付いた部品
S["wheel"].update({"rim_r": 0.25, "seg": 20, "spokes": 10, "hub_r": 0.06, "spoke_t": 0.018, "spoke_w0": 0.026, "spoke_w1": 0.030, "barrel_in": 0.014, "back_x": 0.045})
S["brake"] = {"disc_r": 0.195, "disc_t": 0.026, "disc_x": 0.03, "cal_t": 0.055, "cal_l": 0.13, "cal_h": 0.075, "caliper_deg": 35.0, "cal_dx": 0.01, "seg": 20}
S["glass_inset"] = 0.022   # 窓のまわりの黒い枠を太く（1.6cm → 2.2cm）

# ---- 絵
S["colors"] = [("Blue", "#244C94"), ("White", "#E4E6E4")]   # 前回の C# のスポーツ寄りと同じ色
S["wheel"].update({"sprite": "wh_sport", "tread": "wh_tread_s", "strip_red": True})  # ★赤いブレーキの絵は、回すと一緒に回るので、暗い色にした
S["step"] = 0.055               # 明暗の段の幅（★塊E で 0.045 → 0.055。段を見えやすく）
S.update({"horizon": 0.07, "horizon_at": 0.56, "grain": 0.025, "flake": 0.03, "dither_w": 0.40})  # ★塊E：側面の映り込みの帯、細かいむら、明暗の点、ディザの幅
S.update({"sh_up": 0.15, "sh_low": 0.12, "sh_ao": 0.6, "sh_edge": 0.24})
S["body_lines"] = [dict(**{"from": "belt"}, dz=-0.045, y=(2.05, -2.15)), dict(z=0.40, y=(0.98, -0.95), hi=1.06, lo=0.84)]
S["ao_dist"] = 0.6; S["ao_samples"] = 48
S["dirt"] = 0.55
TOP = {"u": (1, 0, 0), "v": (0, 1, 0), "n": (0, 0, 1)}
FRONTd = {"u": (-1, 0, 0), "v": (0, 0, 1), "n": (0, 1, 0)}
BACKd = {"u": (1, 0, 0), "v": (0, 0, 1), "n": (0, -1, 0)}
RIGHTd = {"u": (0, 1, 0), "v": (0, 0, 1), "n": (1, 0, 0)}
S["decals"] = [
    dict(img="sp_grille", c=(0.0, YF, 0.36), roles=["Bumper", "Trim", "Paint"], mirror=False, **FRONTd),
    dict(img="ca_plate", c=(0.0, YF, 0.36), roles=["Bumper"], mirror=False, **FRONTd),
    dict(img="sp_head", c=(0.555, YF, 0.535), roles=["Light", "Trim"], **FRONTd),
    dict(img="sp_vent", c=(0.55, YF, 0.30), roles=["Paint", "Bumper", "Under"], **FRONTd),
    dict(img="sp_diffuser", c=(0.0, YR, 0.29), roles=["Bumper", "Trim", "Paint"], mirror=False, **BACKd),
    dict(img="sp_exhaust", c=(0.50, YR, 0.29), roles=["Chrome", "Trim"], depth=0.2, **BACKd),
    dict(img="ca_plate", c=(0.0, YR, 0.55), roles=["Paint"], mirror=False, **BACKd),
    dict(img="sp_tail", c=(0.56, YR, 0.765), roles=["Light", "Trim"], **BACKd),
    dict(img="ca_handle", c=(0.95, 0.38, 0.79), roles=["Chrome", "Paint"], **RIGHTd),
    dict(img="ca_handle", c=(0.95, -0.58, 0.82), roles=["Chrome", "Paint"], **RIGHTd),
    dict(img="sp_sidevent", c=(0.95, 0.88, 0.55), roles=["Paint"], **RIGHTd),
    dict(img="dt_fuel", c=(0.95, -1.80, 0.80), roles=["Paint"], mode="tint", mirror=False, **RIGHTd),
    dict(img="dt_rocker", c=(0.95, 0.48, 0.21), roles=["Paint", "Under", "Bumper"], depth=0.2, **RIGHTd),
    dict(img="dt_rocker", c=(0.95, -0.27, 0.21), roles=["Paint", "Under", "Bumper"], depth=0.2, **RIGHTd),
    dict(img="dt_wiper", c=(0.24, Y_WSB - 0.08, 0.915), roles=["Glass", "Trim"], depth=0.2, **TOP),
    dict(img="dt_cowl", c=(0.0, Y_WSB + 0.035, 0.89), roles=["Paint", "Glass", "Trim"], mirror=False, depth=0.15, **TOP),
]
S["belt_molding"] = {"color": "#2A2C30", "dark": "#1E2024", "y": (0.80, -0.95)}   # ★スポーツ寄りは、窓の下の帯を黒にした
S["rects"] = []

# ---- 2026-12-10 スポーツ寄りの描き込み 塊C：高精細ドット絵（car_gloss.py。★数字はすべて自分で決めた）
# 塗装のつや：面の向き（焼いた法線）と高さから、映り込みの帯を決める（太陽の向きは使わない）。値は明るさ（1＝塗装の色。1 より上は空の色へ、1.42 以上は白へ）
S["gloss"] = {
    "bend": 0.30,                     # 帯の高さを、面の上下の向き（法線の z）× 0.30m だけ曲げる（フェンダーのふくらみで帯が曲がる）
    "crease": (0.050, 0.081),         # 窓の下の線から下へ 5.0〜8.1cm：肩の折れ目の、いちばん明るい線（2ドット）。その上は空の帯
    "sky_band": 1.36, "crease_v": 1.60, "under_crease": 0.80,
    "mid_edges": [0.115, 0.165, 0.225, 0.29], "mid_vals": [1.22, 1.13, 1.05, 0.98, 0.92],   # 中くらいの色を 4段（上ほど明るい。境目はディザ）
    "horizon": 0.42,                  # 地平線の高さ（下の縁から窓の下の線までの 42%）。ここで急に暗い帯（地面の映り込み）
    "ground_edges": [-0.13, -0.075, -0.03, 0.0], "ground_vals": [0.80, 0.72, 0.64, 0.56, 1.0], "ground_w": [0.05, 0.04, 0.03, 0.0],
    "bot_line": (0.075, 0.105), "bot_v": 0.93, "under": 0.60,   # 下の縁の、少し明るい線（2ドット）と、その下へ回り込む暗い面
    "top_nz": 0.62, "top_edges": [0.70, 0.79, 0.87, 0.935], "top_vals": [0.98, 1.05, 1.12, 1.19, 1.27],   # 上の面：端へ段で暗く
    "press": [dict(z=0.40, y=(0.98, -0.95), hi=1.22, lo=0.76), dict(x=0.68, y=(2.10, 1.02), hi=1.18, lo=0.80), dict(x=0.66, y=(-1.78, -2.18), hi=1.18, lo=0.80)],
    "edge": 0.18, "grain": 0.03, "flake": 0.006, "flake_amp": 0.08, "nrm_blur": 6,
    "sky": "#C6D8EC", "white": "#F4F8FC", "deep": (0.94, 0.90, 1.10),
    "env_up": "#A4C2EA", "env_front": "#E8D4BC", "env_back": "#A8BCDC", "env_side": "#C4CCD8", "env_ground": "#5C4E44", "ground_mix": 0.22,
    "skyline_cols": ["#8A5A44", "#5E6A74", "#4E6A44", "#6E6258", "#7A8894"], "skyline_mix": 0.30,   # 映り込む物：れんが・灰色の建物・木・土色の建物・空に近い灰青
    "glass": "#1C2634", "glass_haze": "#7E96B0", "glass_period": 46,
    "glass_edges": [0.22, 0.42, 0.62, 0.82], "glass_vals": [0.0, 0.10, 0.19, 0.29, 0.40],   # 窓：上から下へ 5段で明るくなる映り込み
}
S["dirt"] = 0.38                       # 汚れは控えめ（前回 0.55）
# 網目（グリルと開口の奥。Codex の網目の絵を並べる）。face＝前の面のおよその位置（それより 1.2cm 以上奥だけ）
S["mesh_regions"] = [
    dict(x=0.0, hw=0.29, z=0.46, hh=0.035, n=(0, 1, 0), face=2.29, mirror=False),
    dict(x=0.0, hw=0.46, z=0.34, hh=0.065, n=(0, 1, 0), face=2.29, mirror=False),
    dict(x=0.63, hw=0.10, z=0.34, hh=0.065, n=(0, 1, 0), face=2.28),
]
S["plates"] = [dict(hw=0.17, z=0.335, hh=0.07, n=(0, 1, 0), face=2.29), dict(hw=0.19, z=0.56, hh=0.095, n=(0, -1, 0), face=-2.285)]
S["lenses"] = [dict(c=(0.672, YF, 0.548), r=0.022, n=(0, 1, 0), color="#DCE6EE"), dict(c=(0.592, YF, 0.540), r=0.020, n=(0, 1, 0), color="#D2DEE8"),
                dict(c=(0.665, YF, 0.315), r=0.026, n=(0, 1, 0), color="#EEEBDA", ring="#6E747A")]
S["light_lines"] = [dict(x=0.56, z=0.765, hw=0.25, hh=0.065, n=(0, -1, 0), color="#E8463E", color2="#FF7062")]
S["spot_lights"] = [dict(c=(0.0, YR, 0.255), hw=0.055, hh=0.022, color="#B8282A", hi="#E85048")]
S["handle_shadows"] = [dict(y=0.38, z=0.79, hw=0.06, hh=0.014), dict(y=-0.58, z=0.82, hw=0.06, hh=0.014)]
F_ = dict(u=(-1, 0, 0), v=(0, 0, 1), n=(0, 1, 0)); B_ = dict(u=(-1, 0, 0), v=(0, 0, 1), n=(0, -1, 0)); RT_ = dict(u=(0, 1, 0), v=(0, 0, 1), n=(1, 0, 0)); TP_ = dict(u=(1, 0, 0), v=(0, 1, 0), n=(0, 0, 1))
S["gloss_decals"] = [
    dict(img="s2_head", c=(0.555, YF, 0.535), roles=["Light"], depth=0.15, **F_),
    dict(img="s2_tail", c=(0.56, YR, 0.765), roles=["Light"], depth=0.12, **B_),
    dict(img="s2_diffuser", c=(0.0, YR, 0.29), roles=["Bumper"], mirror=False, depth=0.03, **B_),
    dict(img="s2_platebase", c=(0.0, YR, 0.56), roles=["Bumper"], mirror=False, depth=0.06, **B_),
    dict(img="s2_scoop", c=(0.0, 1.775, 0.842), roles=["Bumper"], mirror=False, depth=0.03, **F_),
    dict(img="s2_skirt", c=(0.90, 0.515, 0.215), roles=["Trim"], depth=0.06, **RT_),
    dict(img="s2_skirt", c=(0.90, -0.425, 0.215), roles=["Trim"], depth=0.06, **RT_),
    dict(img="ca_handle", c=(0.87, 0.38, 0.79), roles=["Chrome"], depth=0.08, **RT_),
    dict(img="ca_handle", c=(0.87, -0.58, 0.82), roles=["Chrome"], depth=0.08, **RT_),
    dict(img="dt_cowl", c=(0.0, Y_WSB + 0.035, 0.89), roles=["Trim"], mirror=False, depth=0.05, **TP_),
]

if __name__ == "__main__":
    C.run(S, __file__)
