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
import os, sys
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
    # ボンネットの空気の取り入れ口：盛り上がりの前に、口の切り欠き（箱を置かない。くり抜く）
    "cutouts": [((0.0, 1.80, 0.835), (0.34, 0.16, 0.028))],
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
S["patches"] = [
    dict(name="前照灯", c=(0.555, YF, 0.535), outline=HEAD, role="Light", side_role="Trim", out=0.004, subdiv=1, **FRONT),
    dict(name="下のグリル", c=(0.0, YF, 0.36), outline=C.rounded_rect(0.86, 0.25, 0.06, 2), role="Bumper", side_role="Trim", out=0.003, mirror=False, subdiv=0, **FRONT),
    dict(name="尾灯", c=(0.56, YR, 0.765), outline=TAIL, role="Light", side_role="Trim", out=0.004, subdiv=1, **BACK),
    dict(name="ディフューザー", c=(0.0, YR, 0.29), outline=C.rounded_rect(1.10, 0.13, 0.03, 2), role="Bumper", side_role="Trim", out=0.012, mirror=False, subdiv=0, **BACK),
    dict(name="排気管", c=(0.50, YR, 0.29), outline=C.rounded_rect(0.24, 0.085, 0.035, 2), role="Chrome", side_role="Trim", out=0.03, subdiv=0, **BACK),
    dict(name="前のドアの取っ手", c=(0.95, 0.38, 0.79), outline=C.rounded_rect(0.12, 0.028, 0.012, 2), role="Chrome", out=0.009, in_=0.006, subdiv=0, **RIGHT),
    dict(name="後ろのドアの取っ手", c=(0.95, -0.58, 0.82), outline=C.rounded_rect(0.12, 0.028, 0.012, 2), role="Chrome", out=0.009, in_=0.006, subdiv=0, **RIGHT),
]
for p in S["patches"]:
    if "in_" in p:
        p["in"] = p.pop("in_")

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

if __name__ == "__main__":
    C.run(S, __file__)
