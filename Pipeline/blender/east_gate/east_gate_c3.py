# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その3c-4。東口の門 C を作り直す）：Claude Code が書いた。
# 版 C3：太い門柱と、箱の梁。架空の、町の小さな競技場の東口の門の「原型」。実在の施設の形は写していない。文字・数字・ロゴ・模様なし。鉄の柱は使わない。
# - 門柱：石（北の門の柱と同じ絵 Steps.png。目地は絵）0.70 角・高さ 3.32、上に笠 0.78 角・8cm（上の端 3.40）。★笠の内の面の間を、通れる幅 5.50 にする（門柱の内の面の間は 5.58）。
#   石の区画の高さ（2.75m）を超えるので、縦の面を 2.53m（9段）で分け、上は、目地の位相を保ったまま区画の下の方を使う（絵の倍率は変えない）。
# - 箱の梁：暗い金属の板。高さ 0.76（下の端 3.40＝門柱の笠の上）・奥行 0.60・柱の外へ 0.30。正面と後ろの面は 6区間（1.26m）の板で、継ぎ目と上下の縁は絵の 1ドット。
#   上に薄い笠（4cm、3cm 張り出す。上の端 4.20）、★下の縁に、えんじ色の細い帯（5cm、1cm 張り出す。正面・後ろ・両端）。
# - 無地の面：箱の梁の正面（東）に、明るい無地の面 4.40×0.45 を、梁の面から 0.5cm 出して入れる（★出す側の段にして、SSAO のまだらを避ける。縁は絵の 1ドット）。
# - 袖の柵：門柱の外の面 3.49 → 門の外の端 3.80。高さ 1.00（競技場の柵と同じ）、棒 5cm。
# - 旗のポール 1・旗 1（青緑）・車止め（0.16）は、east_gate_kit2.py の共有の部品（C2 と同じ形）。
# 置く位置・扉（北側のつなぎの GateDoorStadium を 3枚）は、Unity の C#（Dan2EastSide）が持つ。
#   blender --background --factory-startup --python-exit-code 1 --python east_gate_c3.py -- --out <新しいフォルダ>
"""Original, fictional east gate version C3 (thick stone gate posts, box beam) for the town stadium. Writes into a fresh --out only."""
import json
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
import east_gate_kit2 as k

NAMES = ['EastGateC3Frame.obj', 'EastGateC3Stone.obj', 'EastGate2Pole.obj', 'EastGate2Flag.obj', 'EastGate2Bollard.obj', 'EastGate2.mtl', 'EastGate2Atlas.png', 'counts_c3.json']
out = k.out_dir(NAMES)

CLEAR = 5.50
CAP_OV = 0.04
BODY_IN, BODY_W, BODY_D = CLEAR / 2 + CAP_OV, 0.70, 0.70
POST_H, CAP_H = 3.32, 0.08
SPLIT = 81 / k.SDPM                                               # 2.53125m（9段）で縦の面を分ける
BEAM_BOT = POST_H + CAP_H                                         # 3.40
BEAM_H, BD = 0.76, 0.60
BEAM_END = BODY_IN + BODY_W + 0.30                                # 3.79
NSEG = 6
CAP_T, CAP_OVB = 0.04, 0.03
RIM_H, RIM_P = 0.05, 0.01
PANEL_W, PANEL_H, PANEL_P = 4.40, 0.45, 0.005

fr = k.Obj('EastGateC3Frame', 'own'); stn = k.Obj('EastGateC3Stone', 'steps')
ST = k.flat(k.STEEL, 2)

for sy in (-1, 1):
    def Y(a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
    y0, y1 = Y(BODY_IN, BODY_IN + BODY_W); k.stone_block(stn, 'posts', -BODY_D / 2, BODY_D / 2, y0, y1, 0.0, POST_H, split_at=SPLIT)
    y0, y1 = Y(CLEAR / 2, CLEAR / 2 + BODY_W + 2 * CAP_OV); k.stone_block(stn, 'post_caps', -BODY_D / 2 - CAP_OV, BODY_D / 2 + CAP_OV, y0, y1, POST_H, POST_H + CAP_H)
gap = k.side_panel(fr, BODY_IN + BODY_W, 1.00, (0.95, 0.99))

# 箱の梁：y に沿って 6区間の輪でつないだ、閉じた箱（正面と後ろの面は、区間ごとに BOXB の絵）
zt = BEAM_BOT + BEAM_H; seg = 2 * BEAM_END / NSEG
ys = [-BEAM_END + i * seg for i in range(NSEG + 1)]
rings = [[(-BD / 2, y, BEAM_BOT), (BD / 2, y, BEAM_BOT), (BD / 2, y, zt), (-BD / 2, y, zt)] for y in ys]
pts = [p for rg in rings for p in rg]
from collections import defaultdict
groups = defaultdict(list)
# 輪は、+y から見て（x 東, z 上）の順に (−x,下) (+x,下) (+x,上) (−x,上)。側面の四角 (i j, i j+1, i+1 j+1, i+1 j) の向き：辺 j→j+1 と +y の外積
def face_uv(i):
    y_lo = ys[i]
    return k.metric(k.BOXB, 1, 2, u0=y_lo, v0=BEAM_BOT)
for i in range(NSEG):
    for j in range(4):
        q = (i * 4 + j, i * 4 + (j + 1) % 4, (i + 1) * 4 + (j + 1) % 4, (i + 1) * 4 + j)
        # j=0：下の面、j=1：正面（+x）、j=2：上の面、j=3：後ろ（−x）
        if j in (1, 3): groups[face_uv(i)].append(q)
        elif j == 0: groups[k.flat(k.STEEL, 1, by_normal=False)].append(q)
        else: groups[k.flat(k.STEEL, 2, by_normal=False)].append(q)
# 向きを確かめてから足す（辺 j→j+1 × +y が外向き：j=0 (−x,下)→(+x,下) は +x × +y = +z …… 内向きなので、四角の順を逆にする）
fixed = defaultdict(list)
for fn, polys in groups.items():
    for q in polys: fixed[fn].append(tuple(reversed(q)))
fixed[k.flat(k.STEEL, 2)].append((0, 1, 2, 3))                        # −y の端（向きは下で確かめる）
last = NSEG * 4
fixed[k.flat(k.STEEL, 2)].append((last + 3, last + 2, last + 1, last))
fr.shell_wound('beam', pts, fixed)
# 向きの確かめ：この立体の、面の法線と中心から面への向き
cen = (0.0, 0.0, (BEAM_BOT + zt) / 2)
base = len(fr.V) - len(pts)
for (tri, uv, n, part) in fr.F[-(NSEG * 8 + 4):]:
    fc = tuple(sum(fr.V[t][c] for t in tri) / 3 for c in range(3))
    assert k.vdot(n, k.vsub(fc, cen)) > 0, ('beam winding', fc, n)
# 上の薄い笠、下の縁（えんじ色★。正面・後ろ・両端）
k.box(fr, 'beam_cap', (-BD / 2 - CAP_OVB, -BEAM_END - CAP_OVB, zt), (BD / 2 + CAP_OVB, BEAM_END + CAP_OVB, zt + CAP_T), ST)
MR = k.flat(k.MAROON, 2)
for sx in (-1, 1):
    xa, xb = sorted((sx * BD / 2, sx * (BD / 2 + RIM_P)))
    k.box(fr, 'beam_rim', (xa, -BEAM_END, BEAM_BOT), (xb, BEAM_END, BEAM_BOT + RIM_H), MR)
for sy in (-1, 1):
    ya, yb = sorted((sy * BEAM_END, sy * (BEAM_END + RIM_P)))
    k.box(fr, 'beam_rim', (-BD / 2 - RIM_P, ya, BEAM_BOT), (BD / 2 + RIM_P, yb, BEAM_BOT + RIM_H), MR)
# 明るい無地の面（正面。梁の面から 0.5cm 出す。縁と下の縁の帯の間に入る）
face_lo = BEAM_BOT + RIM_H; face_hi = zt
pz0 = (face_lo + face_hi) / 2 - PANEL_H / 2
pf = k.metric(k.PANEL, 1, 2, u0=-PANEL_W / 2, v0=pz0)
k.box(fr, 'panel', (BD / 2, -PANEL_W / 2, pz0), (BD / 2 + PANEL_P, PANEL_W / 2, pz0 + PANEL_H),
      lambda pts, ids, n: pf(pts, ids, n) if n[0] > .9 else k.flat(k.IVORY, 2)(pts, ids, n))

po = k.Obj('EastGate2Pole', 'own'); k.pole(po)
fl = k.Obj('EastGate2Flag', 'own'); k.flag(fl)
bo = k.Obj('EastGate2Bollard', 'own'); k.bollard(bo)
objs = [fr, stn, po, fl, bo]
meta_objs, atlas = k.export(out, objs, 'EastGate2.mtl', 'EastGate2Atlas.png')
mark, nmark = k.mark_east(fr, pz0 - 0.01, pz0 + PANEL_H + 0.01, 2.3)
assert abs(mark) > 0.01, mark
meta = dict(
    version='C3 thick stone gate posts + box beam', blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta_objs,
    triangles_total=sum(m['triangles'] for m in meta_objs.values()),
    gate_m=dict(clear_at_caps=CLEAR, post=dict(body=[BODY_D, BODY_W, POST_H], inner_face=BODY_IN, cap=[BODY_D + 2 * CAP_OV, BODY_W + 2 * CAP_OV, CAP_H], top=POST_H + CAP_H, face_split=SPLIT),
                beam=dict(bottom=BEAM_BOT, height=BEAM_H, depth=BD, length=round(2 * BEAM_END, 4), segments=NSEG, segment=round(seg, 4), cap=[CAP_T, CAP_OVB], top=round(zt + CAP_T, 4),
                          rim=dict(height=RIM_H, proud=RIM_P, colour='maroon')),
                band=dict(panel=[PANEL_W, PANEL_H], proud=PANEL_P, bottom=round(pz0, 4)),
                side_panel=dict(from_y=BODY_IN + BODY_W, to_y=k.OUTER, height=1.00, bar=k.SIDE_BAR, bars=1, gap=round(gap, 4)),
                passage_height=BEAM_BOT),
    shared=dict(pole=dict(radius=k.POLE_R, sides=8, top=k.POLE_H, plate=k.POLE_PLATE), flag=dict(length=k.FLAG_L, height=k.FLAG_H, top=k.FLAG_TOP, colour='teal (flag A of C)', uv_v='0 at the pole side -> 1 at the free end'),
                bollard=dict(radius=k.BOL_R, sides=8, height=k.BOL_H)),
    left_right_mark=dict(east_mean_m=mark, vertices=nmark, where='frame vertices %.3f-%.3f m high within 2.3 m of the axis' % (pz0 - 0.01, pz0 + PANEL_H + 0.01)),
    material_slots=dict(own='EastGate2Atlas.png', stone='Steps.png (M_Sea2_NorthLinkKit)'), outline_triangles=0, atlas=atlas,
)
(out / 'counts_c3.json').write_text(json.dumps(meta, indent=2, sort_keys=True) + '\n', encoding='ascii', newline='\n')
print(json.dumps(dict(triangles_total=meta['triangles_total'], per_object={k2: v['triangles'] for k2, v in meta_objs.items()}, mark=mark, colours=atlas['colours'], side_gap=round(gap, 4))))
