# 2026-12-23 PixelCityLab（指示：Phase 2 描き込み その2。東口の門を、鉄骨に見えない形に）：Claude Code が書いた。
# 版 G1〜G3 の「原型」。架空の、町の小さな競技場の東口の門。実在の施設の形は写していない。文字・数字・ロゴ・さび・塗りのはがれ・しみは、描かない。
# - G1：切り石を積んだ門柱 2本（胴 0.97 角・足の台 1.05 角・笠石）、青緑に塗った箱形の梁（斜め材なし）、梁の正面に、縁の付いた象牙色の板。門柱の東と西の面に、角形の灯り。
# - G2：えんじ寄りのレンガの門柱（胴 0.94 角。石の足・帯 2本・笠石・玉）、塗った黒い鉄の、ゆるい弓形の梁（太い上下の材と、縦の細い桟。斜め材なし）、まん中に、無地の盾の板。
# - G3：今の C2 の石の台座の上に、えんじの板で包んだ柱（0.60 角。角に象牙色の縁、足と頭に帯）、梁は、象牙色の板の前に、えんじの板を重ね、斜めの材は、くり抜きの模様としてだけ見せる。正面のまん中に、縁の付いた象牙色の板。
# 変えない物：通れる幅 5.50、外の端 ±3.80（柵の端の柱へ）、梁の下 4.10、旗のポール・旗・車止め・扉（引き戸 3枚）。
# 引き戸は、門の西側（柵の線から −0.43〜−0.59）を通るので、G1・G2 の太い門柱は、芯を東へ寄せる（西の面 −0.41）。
# 軸・書き出し・点検は east_gate_kit2.py と同じ（東・北・上。m）。絵は 1枚（512×1024、1m＝64ドット）。灯りのガラスだけ、別の OBJ（Unity で、街灯と同じ光る材質を使う）。
#   blender --background --factory-startup --python-exit-code 1 --python east_gate_g.py -- --ver G1 --fields <make_textures2.py --gate が作る npz> --out <新しいフォルダ>
import argparse, json, math, sys, zlib
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import east_gate_kit2 as k
import gate_kit3 as g3
ap = argparse.ArgumentParser(); ap.add_argument('--ver', required=True, choices=['G1', 'G2', 'G3']); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); VER = args.ver; OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
g3.init(args.fields)
from gate_kit3 import *

fr = k.Obj(f'EastGate{VER}_Frame', 'own'); gl = k.Obj(f'EastGate{VER}_Glass', 'own')
def Y(sy, a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
def taper(part, cx, cy, levels, uv): taper_on(fr, part, cx, cy, levels, uv)
def lantern(cx, cy, z, sx):
    """角形の灯り：壁の板、屋根と底の板、四隅の細い棒、中の光る箱。sx：東（+1）か西（−1）の面。cx は柱の面。"""
    dk, st = paint(STEEL, 1), paint(STEEL, 2); D = lambda a, b: (min(cx + sx * a, cx + sx * b), max(cx + sx * a, cx + sx * b)); H = .40
    x0, x1 = D(-.01, .025); k.box(fr, 'lamp_plate', (x0, cy - .09, z - .04), (x1, cy + .09, z + H + .04), dk)
    x0, x1 = D(.02, .20); k.box(fr, 'lamp_top', (x0, cy - .125, z + H - .03), (x1, cy + .125, z + H), st); k.box(fr, 'lamp_bottom', (x0, cy - .11, z), (x1, cy + .11, z + .03), dk)
    x0, x1 = D(.05, .16); k.box(fr, 'lamp_cap', (x0, cy - .08, z + H), (x1, cy + .08, z + H + .035), dk)
    for a in (.17, .035):
        for b in (-.10, .08): x0, x1 = D(a, a + .02); k.box(fr, 'lamp_bars', (x0, cy + b, z + .03), (x1, cy + b + .02, z + H - .03), st)
    x0, x1 = D(.045, .165); k.box(gl, 'glass', (x0, cy - .078, z + .03), (x1, cy + .078, z + H - .03), k.flat(IVORY, 3, False))

BOT, YP = 4.10, 3.275
info = {}
if VER in ('G1', 'G2'):
    CX = .115; BASE = .525; BODY = .485 if VER == 'G1' else .46875; ZB = .50
    shaft_top = 4.86 if VER == 'G1' else 4.70; wd = round(BODY * 128)
    for sy in (-1, 1):
        cy = sy * YP; tr = stone_trim(2)
        baseuv = masonry('base', lambda s, w, h: ashlar(s + 1, w, h, 32), 67, 36, CX - BASE, cy - BASE, -.06)
        k.box(fr, 'base', (CX - BASE, cy - BASE, -.06), (CX + BASE, cy + BASE, ZB), top_side(tr, baseuv))
        taper('base_slope', CX, cy, [(ZB, BASE - .004), (ZB + .06, BODY + .006)], tr)
        mk = ashlar if VER == 'G1' else bricks; z0 = ZB + .02; hdots = round((shaft_top - z0) * 64) + 1
        k.box(fr, 'shaft', (CX - BODY, cy - BODY, z0), (CX + BODY, cy + BODY, shaft_top), top_side(tr, masonry('shaft', mk, wd, hdots, CX - BODY, cy - BODY, z0)))
        T = shaft_top
        if VER == 'G1':
            taper('neck', CX, cy, [(T - .16, BODY + .012), (T - .13, BODY + .03), (T - .10, BODY + .012)], tr)
            taper('cap', CX, cy, [(T, BODY + .02), (T + .08, BODY + .06), (T + .20, BODY + .06), (T + .235, BODY + .03), (T + .42, .12), (T + .46, .12)], tr)
            for sx in (1, -1): lantern(CX + sx * BODY, cy, 2.55, sx)
        else:
            for zb in (1.72, 3.10): k.box(fr, 'bands', (CX - BODY - .025, cy - BODY - .025, zb), (CX + BODY + .025, cy + BODY + .025, zb + .1875), tr)
            taper('cap', CX, cy, [(T, BODY + .02), (T + .07, BODY + .065), (T + .20, BODY + .065), (T + .23, BODY + .03), (T + .36, .15), (T + .40, .15)], tr)
            k.loft(fr, 'ball', CX, cy, [(T + .39, .085), (T + .42, .085), (T + .47, .135), (T + .54, .155), (T + .61, .135), (T + .66, .08), (T + .685, .02)], 8, [tr] * 6, rot=math.pi / 8)
    info['pillar'] = dict(body=round(2 * BODY, 4), base=2 * BASE, centre=[CX, YP], shaft_top=shaft_top)
if VER == 'G1':
    IN = YP - BODY + .03; TL, DK, LT = paint(TEAL, 2), paint(TEAL, 1), paint(TEAL, 3)
    for part, h0, h1, d, uv in (('beam_flange', BOT + .01, BOT + .07, .23, TL), ('beam', BOT + .07, 4.74, .18, TL), ('beam_flange', 4.74, 4.80, .23, TL), ('beam_cornice', 4.80, 4.85, .24, LT)): k.box(fr, part, (CX - d, -IN, h0), (CX + d, IN, h1), uv)
    def rect(part, xa, xb, y0, y1, z0, z1, b, uv):
        for lo, hi in (((y0, z0), (y1, z0 + b)), ((y0, z1 - b), (y1, z1)), ((y0, z0 + b), (y0 + b, z1 - b)), ((y1 - b, z0 + b), (y1, z1 - b))): k.box(fr, part, (xa, lo[0], lo[1]), (xb, hi[0], hi[1]), uv)
    W2, Z0, Z1 = 2.05, BOT + .105, 4.705
    k.box(fr, 'board', (CX + .175, -W2 + .06, Z0 + .055), (CX + .200, W2 - .06, Z1 - .055), facing(board_uv(-W2 + .06, Z0 + .055, 2 * W2 - .12, Z1 - Z0 - .11), DK))
    rect('board_frame', CX + .175, CX + .225, -W2, W2, Z0, Z1, .06, LT)
    for a, b in ((-2.70, -2.15), (2.15, 2.70)): rect('panels', CX + .175, CX + .20, a, b, Z0 + .02, Z1 - .02, .05, LT)
    for a, b in ((-2.70, -.95), (-.85, .85), (.95, 2.70)): rect('panels', CX - .20, CX - .175, a, b, Z0 + .02, Z1 - .02, .05, LT)
    for sy in (-1, 1):                                                                                          # 梁の端の、一段太い受け（門柱の面から 9cm 出る）
        a, b = Y(sy, IN - .12, IN); k.box(fr, 'beam_ends', (CX - .25, a, BOT), (CX + .25, b, 4.86), LT)
    info.update(beam=dict(bottom=BOT, top=4.85, depth=.46), top=shaft_top + .46, mark=[CX + .225, CX - .20])
if VER == 'G2':
    IN = YP - BODY + .03; ST, DK, LT = paint(STEEL, 2), paint(STEEL, 1), paint(STEEL, 3); N = 14
    bow = lambda y, base, rise: base + rise * (1 - (y / IN) ** 2)
    def arc(part, base, rise, t, hd, uv):
        ys = [-IN + 2 * IN * i / N for i in range(N + 1)]; pts = [p for y in ys for z in [bow(y, base, rise)] for p in ((CX - hd, y, z), (CX + hd, y, z), (CX + hd, y, z + t), (CX - hd, y, z + t))]
        polys = [(3, 2, 1, 0), tuple(4 * N + j for j in range(4))] + [(4 * i + j, 4 * i + (j + 1) % 4, 4 * i + 4 + (j + 1) % 4, 4 * i + 4 + j) for i in range(N) for j in range(4)]
        k_uv = defaultdict_uv(uv); o = fr; o.shell_wound(part, pts, {k_uv: orient(pts, polys, lambda c: (c[0] - CX, 0, c[2] - bow(c[1], base, rise) - t / 2) if abs(abs(c[1]) - IN) > 1e-6 else (0, c[1], 0))})
    def orient(pts, polys, ref):
        out = []
        for ids in polys:
            a, b, c = (pts[i] for i in ids[:3]); n = k.vcross(k.vsub(b, a), k.vsub(c, a)); m = tuple(sum(pts[i][q] for i in ids) / len(ids) for q in range(3)); out.append(ids if k.vdot(n, ref(m)) > 0 else ids[::-1])
        return out
    def defaultdict_uv(uv): return lambda pts, ids, n: uv(pts, ids, n)
    R = .46; arc('arch_low', BOT, R, .15, .11, ST); arc('arch_low_lip', BOT + .15, R, .025, .13, LT); arc('arch_top', 4.48, R + .06, .13, .11, ST); arc('arch_top_lip', 4.61, R + .06, .035, .145, LT)
    ys = [i * .19 for i in range(-14, 15) if abs(i * .19) > .42]
    for y in ys: z0, z1 = bow(y, BOT + .14, R), bow(y, 4.50, R + .06); k.box(fr, 'bars', (CX - .02, y - .02, z0), (CX + .02, y + .02, z1), ST)
    for sy in (-1, 1):                                                                                          # 弓の端を留める、鉄の受けの板
        for z0, z1 in ((4.08 + .02, 4.32), (4.46, 4.68)): a, b = Y(sy, IN - .055, IN); k.box(fr, 'arch_shoes', (CX - .16, a, z0), (CX + .16, b, z1), DK)
    def shield(w, top, tip): return [(0, tip), (w * .62, tip + (top - tip) * .22), (w, tip + (top - tip) * .52), (w, top), (-w, top), (-w, tip + (top - tip) * .52), (-w * .62, tip + (top - tip) * .22)]
    for part, w, top, tip, hd, m, s in (('shield_rim', .42, 5.32, 4.36, .125, MAROON, 2), ('shield_line', .365, 5.265, 4.43, .135, STEEL, 1), ('shield', .335, 5.235, 4.47, .143, IVORY, 2)):
        k.prism(fr, part, [(CX - hd, y, z) for y, z in shield(w, top, tip)], (2 * hd, 0, 0), paint(m, s, by_normal=m != IVORY))
    k.box(fr, 'shield_top', (CX - .15, -.45, 5.31), (CX + .15, .45, 5.36), paint(MAROON, 3))
    info.update(beam=dict(bottom=BOT, top=round(4.61 + R + .06 + .035, 3), depth=.29), top=shaft_top + .685, mark=None)
if VER == 'G3':
    PC, HALF, ZP = 3.14, .30, .90; MR, MD, ML, IV, ID = paint(MAROON, 2), paint(MAROON, 1), paint(MAROON, 3), paint(IVORY, 2), paint(IVORY, 1); tr = stone_trim(2)
    for sy in (-1, 1):
        cy = sy * PC; k.box(fr, 'plinth', (-.35, cy - .35, -.06), (.35, cy + .35, .82), top_side(tr, masonry('plinth', lambda s, w, h: ashlar(s + 1, w, h, 27), 45, 56, -.35, cy - .35, -.06)))
        k.box(fr, 'plinth_cap', (-.39, cy - .39, .82), (.39, cy + .39, ZP), tr)
        k.box(fr, 'core', (-HALF + .015, cy - HALF + .015, ZP), (HALF - .015, cy + HALF - .015, BOT), MR)          # えんじの板の面
        for a in (-1, 1):
            for b in (-1, 1): x0, x1 = Y(a, HALF - .075, HALF); y0, y1 = Y(b, HALF - .075, HALF); k.box(fr, 'corners', (x0, cy + y0, ZP), (x1, cy + y1, BOT), IV)
        taper('foot', 0, cy, [(ZP, HALF + .045), (ZP + .16, HALF + .045), (ZP + .20, HALF + .012)], MD); taper('foot_line', 0, cy, [(ZP + .20, HALF + .02), (ZP + .24, HALF + .02)], IV)
        taper('mid_band', 0, cy, [(2.44, HALF + .012), (2.56, HALF + .012)], MR)
        taper('head', 0, cy, [(3.76, HALF + .02), (3.80, HALF + .02)], IV); taper('head', 0, cy, [(3.88, HALF + .012), (3.98, HALF + .055), (BOT, HALF + .055)], IV)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):                                                       # 板の面の、一段出た細長い板（上と下の 2枚ずつ）
            for z0, z1 in ((1.24, 2.36), (2.64, 3.68)):
                p = HALF - .015; lo = (dx * p if dx > 0 else dx * (p + .02) if dx else -.155, cy + (dy * p if dy > 0 else dy * (p + .02) if dy else -.155), z0); hi = (dx * (p + .02) if dx > 0 else dx * p if dx else .155, cy + (dy * (p + .02) if dy > 0 else dy * p if dy else .155), z1); k.box(fr, 'raised', lo, hi, ML)
    k.side_panel(fr, 3.49, ZP, (.78, .82)); fix = [i for i, f in enumerate(fr.F) if f[3].startswith('side_')]
    E, T = 3.74, 4.80; IVD = paint(IVORY, 1)
    k.box(fr, 'beam_core', (-.15, -E + .02, BOT + .02), (.15, E - .02, T - .02), IVD)                              # くり抜きの奥に見える、象牙色の板
    for s in (1, -1):
        def B(part, y0, y1, z0, z1, uv, d=.21): x0, x1 = Y(s, .148, d); k.box(fr, part, (x0, y0, z0), (x1, y1, z1), uv)
        B('rails', -E, E, BOT + .01, BOT + .13, MR); B('rails', -E, E, T - .13, T, MR); zb, zt = BOT + .13, T - .13; BW = 1.90 if s > 0 else 0
        posts = [E - .06, PC - .30 + .0, PC + .20]; posts += [BW + .05] if s > 0 else [.62, 1.86]
        for yp in posts:
            for sy in (-1, 1): a, b = Y(sy, yp - .06, yp + .06); B('posts', a, b, zb, zt, MR)
        cells = ([(BW + .11, PC - .36)] if s > 0 else [(-.56, .56), (.68, 1.80), (1.92, PC - .36)]) + [(PC - .24, PC + .14)]
        for a, b in cells:
            for sy in ((1,) if a < 0 else (-1, 1)):
                ya, yb = Y(sy, a, b); m = (ya + yb) / 2; hw = .055                                                 # くり抜きの模様：1区画に、斜めの材 2本（山の形）
                x0 = .148 * s; d = (.045 * s, 0, 0)
                if b - a > .6:
                    for q, r in ((ya, m), (yb, m)): sg = 1 if r > q else -1; k.prism(fr, 'fret', [(x0, q, zb), (x0, q + sg * 2 * hw, zb), (x0, r + sg * hw * .9, zt), (x0, r - sg * hw * 1.1, zt)], d, ML)
                else: k.prism(fr, 'fret', [(x0, ya, zb), (x0, ya + 2 * hw, zb), (x0, yb, zt), (x0, yb - 2 * hw, zt)], d, ML)
        if s > 0:
            k.box(fr, 'board', (.148, -BW, zb), (.185, BW, zt), facing(board_uv(-BW, zb, 2 * BW, zt - zb), IV))
            for z0, z1 in ((zb, zb + .03), (zt - .03, zt)): B('board_rims', -BW, BW, z0, z1, ML, .20)
    k.box(fr, 'cornice', (-.26, -E - .04, T), (.26, E + .04, T + .05), IV); k.box(fr, 'cornice', (-.235, -E - .02, T + .05), (.235, E + .02, T + .09), MR)
    k.box(fr, 'under', (-.235, -E - .015, BOT + .0), (.235, E + .015, BOT + .03), IV)
    info.update(pillar=dict(body=.60, plinth=.70, centre=[0, PC], shaft_top=BOT), beam=dict(bottom=BOT, top=T + .09, depth=.47), top=T + .09)
# 旗のポールと車止め（形は今と同じ。絵は、さびのない帯）
k.flat = paint
po = k.Obj(f'EastGate{VER}_Pole', 'own'); k.pole(po); bo = k.Obj(f'EastGate{VER}_Bollard', 'own'); k.bollard(bo); k.flat = kit_flat
objs = [fr, po, bo] + ([gl] if gl.F else [])
meta_objs, atlas = k.export(OUT, objs, f'EastGate{VER}.mtl', f'EastGate{VER}_Atlas.png')
low = [v for v in fr.V if v[2] < BOT - 1e-6]; clear = min(abs(v[1]) for v in low); west = min(v[0] for v in low if v[2] < 2.2); tris = {n: m['triangles'] for n, m in meta_objs.items()}
total = sum(tris.values()) + 3 * tris[bo.name]                                                                   # 車止めは 4本
xs = [v[0] for v in fr.V if 4.2 < v[2] < 4.7 and abs(v[1]) < 2.3]
meta = dict(version=VER, blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta_objs, triangles_placed=total, clear_half=round(clear, 4), west_face_below_2_2m=round(west, 4), top=round(max(v[2] for v in fr.V), 4), outer_half=round(max(abs(v[1]) for v in fr.V if v[2] < 1), 4),
            left_right_mark=round((min(xs) + max(xs)) / 2, 6) if xs else None, atlas=dict(atlas, rows=cur[0], strips=len(zones)), info=info)
(OUT / f'counts_{VER}.json').write_text(json.dumps(meta, indent=1, sort_keys=True) + '\n', encoding='ascii', newline='\n')
assert clear >= 2.75 - 1e-6 and total <= 3192, (clear, total)
print(VER, 'tris', total, tris, dict(fr.counts), 'clear', clear, 'west', west, 'top', meta['top'], 'outer', meta['outer_half'], 'mark', meta['left_right_mark'], 'rows', cur[0], 'colours', atlas['colours'])
