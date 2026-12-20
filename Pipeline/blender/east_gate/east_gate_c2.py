# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その3c-4。東口の門 C を作り直す）：Claude Code が書いた。
# 版 C2：石の台座と、鉄の骨組みの梁。架空の、町の小さな競技場の東口の門の「原型」。実在の施設の形は写していない。文字・数字・ロゴ・模様なし。
# - 台座：石（北の門の柱と同じ絵 Steps.png）0.70 角・高さ 0.82、上に笠 0.78 角・8cm（上の端 0.90）。★笠の内の面の間を、通れる幅 5.50 にする（台座の内の面の間は 5.58）。
# - 柱：鉄 0.40 角（角を 3cm 落とした 8角）。足に板 0.52 角とナット 4、上に受けの板 0.52 角。
# - 梁：鉄の骨組み（上と下の横の材 0.10、間の斜めの材 6cm 角、柱の上と端の縦の材）。高さ 0.70・奥行 0.40・柱の外へ 0.40。上の端 4.80。
#   ★下の横の材を、えんじ色（待機所のテントと同じ）。
# - 無地の帯：梁の正面（東）の、上と下の横の材の間に、板 4.32×0.50（左右に鉄の縁 4cm）。板の面は、横の材の面から 0.5cm だけ引っこむ（吊らない）。
#   板の裏に隠れる、正面の斜めの材 6本は、作らない。
# - 袖の柵：台座の外の面 3.49 → 門の外の端 3.80。高さ 0.90（台座の上の端にそろえる）、棒 5cm。
# - 旗のポール 1・旗 1（青緑）・車止め（0.16）は、east_gate_kit2.py の共有の部品（C3 と同じ形）。
# 置く位置・扉（北側のつなぎの GateDoorStadium を 3枚）は、Unity の C#（Dan2EastSide）が持つ。
#   blender --background --factory-startup --python-exit-code 1 --python east_gate_c2.py -- --out <新しいフォルダ>
"""Original, fictional east gate version C2 (stone plinths, steel truss beam) for the town stadium. Writes into a fresh --out only."""
import json
import math
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
import east_gate_kit2 as k

NAMES = ['EastGateC2Frame.obj', 'EastGateC2Stone.obj', 'EastGate2Pole.obj', 'EastGate2Flag.obj', 'EastGate2Bollard.obj', 'EastGate2.mtl', 'EastGate2Atlas.png', 'counts_c2.json']
out = k.out_dir(NAMES)

CLEAR = 5.50
CAP_OV = 0.04
BODY_IN, BODY_W, BODY_D = CLEAR / 2 + CAP_OV, 0.70, 0.70          # 台座の内の面 2.79、幅（南北）0.70、奥行（東西）0.70
BODY_H, CAP_H = 0.82, 0.08
YC = BODY_IN + BODY_W / 2                                         # 台座と柱の芯 3.14
PS, CH = 0.40, 0.03                                               # 鉄の柱、角の落とし
PL, PL_T = 0.52, 0.025                                            # 足の板・受けの板
BEAM_BOT, BEAM_TOP, BD = 4.10, 4.80, 0.40
CHORD = 0.10
P_TOP = BEAM_BOT - PL_T                                           # 柱の上の端（受けの板の下）
BEAM_END = YC + PS / 2 + 0.40                                     # 3.74
DIAG = 0.06                                                       # 斜めの材（面に直角の太さ）
DX0, DX1 = 0.10, 0.16                                             # 斜めの材の面（東西。正面は +、後ろは −）
BOARD_W, BOARD_RIM, BOARD_REC, BOARD_T = 4.32, 0.04, 0.005, 0.03

fr = k.Obj('EastGateC2Frame', 'own'); stn = k.Obj('EastGateC2Stone', 'steps')
ST = k.flat(k.STEEL, 2)

def octa_uv(pts, ids, n):
    if abs(n[2]) > .45: return k.flat(k.STEEL, 2)(pts, ids, n)
    diag = abs(abs(n[0]) - abs(n[1])) < 0.3                        # 落とした角の面：1段明るい（角の光）
    return k.flat(k.STEEL, 3 if diag else 2, by_normal=False)(pts, ids, n)
def octa(cx, cy, half, ch):
    return lambda z: [(cx + half, cy - half + ch, z), (cx + half, cy + half - ch, z), (cx + half - ch, cy + half, z), (cx - half + ch, cy + half, z),
                      (cx - half, cy + half - ch, z), (cx - half, cy - half + ch, z), (cx - half + ch, cy - half, z), (cx + half - ch, cy - half, z)]

for sy in (-1, 1):
    def Y(a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
    # 台座（石）と笠
    y0, y1 = Y(BODY_IN, BODY_IN + BODY_W); k.stone_block(stn, 'plinth', -BODY_D / 2, BODY_D / 2, y0, y1, 0.0, BODY_H)
    y0, y1 = Y(CLEAR / 2, CLEAR / 2 + BODY_W + 2 * CAP_OV); k.stone_block(stn, 'plinth_cap', -BODY_D / 2 - CAP_OV, BODY_D / 2 + CAP_OV, y0, y1, BODY_H, BODY_H + CAP_H)
    yc = sy * YC; z0 = BODY_H + CAP_H
    # 足の板とナット、柱（8角）、受けの板
    k.box(fr, 'plates', (-PL / 2, yc - PL / 2, z0), (PL / 2, yc + PL / 2, z0 + PL_T), k.flat(k.STEEL, 1))
    for bx in (-0.21, 0.21):
        for by in (-0.21, 0.21): k.hexnut(fr, 'nuts', bx, yc + by, z0 + PL_T)
    k.stacked(fr, 'pillars', octa(0.0, yc, PS / 2, CH), [z0 + PL_T, P_TOP], [octa_uv])
    k.box(fr, 'plates', (-PL / 2, yc - PL / 2, P_TOP), (PL / 2, yc + PL / 2, BEAM_BOT), k.flat(k.STEEL, 1))
    # 骨組みの縦の材：柱の上と、梁の端
    for (a, b) in ((YC - 0.05, YC + 0.05), (BEAM_END - 0.10, BEAM_END)):
        ya, yb = Y(a, b); k.box(fr, 'truss_posts', (-BD / 2, ya, BEAM_BOT + CHORD), (BD / 2, yb, BEAM_TOP - CHORD), ST)
    # 帯の左右の鉄の縁
    ya, yb = Y(BOARD_W / 2, BOARD_W / 2 + BOARD_RIM); k.box(fr, 'board_rims', (BD / 2 - 0.04, ya, BEAM_BOT + CHORD), (BD / 2, yb, BEAM_TOP - CHORD), ST)

# 袖の柵（南北とも）
gap = k.side_panel(fr, BODY_IN + BODY_W, BODY_H + CAP_H, (BODY_H - 0.04, BODY_H))
# 上と下の横の材（下は、えんじ色★）
k.box(fr, 'chord_top', (-BD / 2, -BEAM_END, BEAM_TOP - CHORD), (BD / 2, BEAM_END, BEAM_TOP), ST)
k.box(fr, 'chord_bottom', (-BD / 2, -BEAM_END, BEAM_BOT), (BD / 2, BEAM_END, BEAM_BOT + CHORD), k.flat(k.MAROON, 2))
# 斜めの材：柱の上の縦の材の間を 10区間（ジグザグ）、外の区間は 1本ずつ。正面（+x）は、帯の板の裏に隠れる区間を作らない
zb, zt = BEAM_BOT + CHORD, BEAM_TOP - CHORD; H = zt - zb
def diag(x0, x1, ya, yb, up):
    """ya→yb（ya<yb）の区間に、斜めの材 1本。up：ya の下から yb の上へ（False は ya の上から yb の下へ）。"""
    run = yb - ya; alpha = math.atan2(H, run); wh = DIAG / math.sin(alpha)
    if up: ring = [(x0, ya, zb), (x1, ya, zb), (x1, ya + wh, zb), (x0, ya + wh, zb)]; d = (0.0, run - wh, H)
    else: ring = [(x0, yb - wh, zb), (x1, yb - wh, zb), (x1, yb, zb), (x0, yb, zb)]; d = (0.0, -(run - wh), H)
    k.prism(fr, 'diagonals', ring, d, ST)
    return wh
inner0, inner1 = -(YC - 0.05), YC - 0.05; NP = 10; p = (inner1 - inner0) / NP
hidden = 0; wh_in = None
for face, (x0, x1) in (('front', (DX0, DX1)), ('back', (-DX1, -DX0))):
    for i in range(NP):
        ya, yb = inner0 + i * p, inner0 + (i + 1) * p
        if face == 'front' and ya >= -BOARD_W / 2 and yb <= BOARD_W / 2: hidden += 1; continue
        wh_in = diag(x0, x1, ya, yb, i % 2 == 0)
    for sy in (-1, 1):                                             # 外の区間（柱の上の縦の材 → 端の縦の材）。外へ上がる
        a, b = YC + 0.05, BEAM_END - 0.10
        if sy > 0: diag(x0, x1, a, b, True)
        else: diag(x0, x1, -b, -a, False)
# 無地の帯の板（★横の材の面から 0.5cm 引っこむ。吊らない）
bx1 = BD / 2 - BOARD_REC; bx0 = bx1 - BOARD_T
board_front = k.metric(k.BOARD, 1, 2, u0=-BOARD_W / 2, v0=BEAM_BOT + CHORD)
k.box(fr, 'board', (bx0, -BOARD_W / 2, BEAM_BOT + CHORD), (bx1, BOARD_W / 2, BEAM_TOP - CHORD),
      lambda pts, ids, n: board_front(pts, ids, n) if n[0] > .9 else ST(pts, ids, n))    # ★正面だけ象牙色。裏と縁は鉄の色（門の内から、骨組みの間に見える板の裏）
assert bx0 > DX1, 'board hits the front diagonals'

po = k.Obj('EastGate2Pole', 'own'); k.pole(po)
fl = k.Obj('EastGate2Flag', 'own'); k.flag(fl)
bo = k.Obj('EastGate2Bollard', 'own'); k.bollard(bo)
objs = [fr, stn, po, fl, bo]
meta_objs, atlas = k.export(out, objs, 'EastGate2.mtl', 'EastGate2Atlas.png')
mark, nmark = k.mark_east(fr, BEAM_BOT + CHORD - 0.01, BEAM_TOP - CHORD + 0.01, 2.3)
assert abs(mark) > 0.01, mark
meta = dict(
    version='C2 stone plinths + steel truss beam', blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta_objs,
    triangles_total=sum(m['triangles'] for m in meta_objs.values()),
    gate_m=dict(clear_at_caps=CLEAR, plinth=dict(body=[BODY_D, BODY_W, BODY_H], inner_face=BODY_IN, cap=[BODY_D + 2 * CAP_OV, BODY_W + 2 * CAP_OV, CAP_H], top=BODY_H + CAP_H),
                pillar=dict(section=PS, chamfer=CH, centre_y=YC, bottom=BODY_H + CAP_H + PL_T, top=P_TOP, plate=[PL, PL, PL_T]),
                beam=dict(bottom=BEAM_BOT, top=BEAM_TOP, depth=BD, length=round(2 * BEAM_END, 4), chord=CHORD, diagonal=DIAG, panels_inner=NP, panel=round(p, 4),
                          diagonal_horizontal_width=round(wh_in, 4), front_diagonals_hidden_not_made=hidden),
                band=dict(board=[BOARD_W, BEAM_TOP - BEAM_BOT - 2 * CHORD], rim=BOARD_RIM, recess=BOARD_REC, face_x=bx1),
                side_panel=dict(from_y=BODY_IN + BODY_W, to_y=k.OUTER, height=BODY_H + CAP_H, bar=k.SIDE_BAR, bars=1, gap=round(gap, 4)),
                passage_height=BEAM_BOT),
    shared=dict(pole=dict(radius=k.POLE_R, sides=8, top=k.POLE_H, plate=k.POLE_PLATE), flag=dict(length=k.FLAG_L, height=k.FLAG_H, top=k.FLAG_TOP, colour='teal (flag A of C)', uv_v='0 at the pole side -> 1 at the free end'),
                bollard=dict(radius=k.BOL_R, sides=8, height=k.BOL_H)),
    left_right_mark=dict(east_mean_m=mark, vertices=nmark, where='frame vertices %.2f-%.2f m high within 2.3 m of the axis' % (BEAM_BOT + CHORD - 0.01, BEAM_TOP - CHORD + 0.01)),
    material_slots=dict(own='EastGate2Atlas.png', stone='Steps.png (M_Sea2_NorthLinkKit)'), outline_triangles=0, atlas=atlas,
)
(out / 'counts_c2.json').write_text(json.dumps(meta, indent=2, sort_keys=True) + '\n', encoding='ascii', newline='\n')
print(json.dumps(dict(triangles_total=meta['triangles_total'], per_object={k2: v['triangles'] for k2, v in meta_objs.items()}, mark=mark, colours=atlas['colours'], side_gap=round(gap, 4))))
