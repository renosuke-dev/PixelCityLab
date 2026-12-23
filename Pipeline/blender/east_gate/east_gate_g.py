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
import numpy as np
import east_gate_kit2 as k
ap = argparse.ArgumentParser(); ap.add_argument('--ver', required=True, choices=['G1', 'G2', 'G3']); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); VER = args.ver; OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
F = np.load(args.fields); PAINT, CHISEL, BRICKF, BOARDF = F['paint'], F['chisel'], F['brick'], F['board']       # どれも段（−1〜+1。行 0 が下）
hx = bytes.fromhex
STONE = [hx(h) for h in ('635E56', '8F887A', 'A89F8C', 'B8AE99', 'DAD3BE')]                                    # PB の台座と同じ 5段
BRICK = [hx(h) for h in ('4E2023', '6E2C2E', '823738', '95463F', 'A85A4E')]; MORTAR = hx('85796B')
STEEL, IVORY, TEAL, BOLT, MAROON = range(5)
k.AH = 1024; k.pixels.extend([k.PAL[k.STEEL][2]] * k.AW for _ in range(512)); k.pixels[:] = [list(r) for r in k.pixels]
cur = [146]; zones = {}; shelves = []
def alloc(key, w, h, fn, pad=1):
    """絵の区画を、棚に並べる（まわり 1画素は縁の色）。棚は、高さの近い区画どうしで使う。"""
    if key not in zones:
        sh = next((q for q in shelves if q[1] >= h >= q[1] * .7 - 1 and q[2] + w + 2 * pad <= k.AW - 2), None)
        if sh is None: sh = [cur[0], h, 2]; shelves.append(sh); cur[0] += h + 2 * pad; assert cur[0] <= k.AH, ('atlas is full', [(q[1], q[2]) for q in shelves])
        x, y = sh[2] + pad, sh[0] + pad; sh[2] += w + 2 * pad; k.zone(x, y, w, h, fn, pad); zones[key] = (x, y, w, h)
    return zones[key]
def tint(c, q): return bytes(max(0, min(255, round(v * q))) for v in c)
WEAK = {-1: .93, 0: 1.0, 1: 1.06}                                                                               # 塗りの、ごく弱い筋（段の半分より小さい差）
WIDE = 26; kit_flat = k.flat
def strip(mat, s, o, w, ln=500):
    """塗った部材の帯（長さ ln ドット、幅 w）。o：H 横（上の縁が明るく、下の縁が暗い）、V 縦（両方の縁が暗い）。w＝0 は、広い面（縁の線なし。64 行のくり返し）。"""
    seed = zlib.crc32(f'{mat}{s}{o}{w}'.encode()); y0, x0 = seed % 200, (seed >> 8) % 256; h = w or 64; c = k.PAL[mat]
    def fn(x, y):
        a, b = (y0 + y) % 256, (x0 + x) % 256; q = int(PAINT[a, b])                                             # 筋は、長さの向きに流れる
        if w >= 3:
            if o == 'H':
                if y == 0: return c[max(0, s - 1)]
                if y == w - 1: return c[min(3, s + 1)]
            elif y in (0, w - 1): return c[max(0, s - 1)]
        return tint(c[s], WEAK[q])
    return alloc((mat, s, o, w, ln), ln, h, fn)
def paint(f, base=2, by_normal=True):
    old = kit_flat(f, base, by_normal)
    def fn(pts, ids, n):
        P = [pts[i] for i in ids]; e = max((k.vsub(P[(j + 1) % len(P)], P[j]) for j in range(len(P))), key=k.vlen); d = k.vunit(e); o = 'V' if abs(d[2]) > .5 else 'H'
        if (d[2] if o == 'V' else d[0] + d[1]) < 0: d = k.vmul(d, -1)
        a = k.vcross(n, d)
        if a[2] < -1e-6 or (abs(a[2]) < 1e-6 and a[0] + a[1] < 0): a = k.vmul(a, -1)
        us = [k.vdot(p, d) * 64 for p in P]; vs = [k.vdot(p, a) * 64 for p in P]; L, W = max(us) - min(us), max(vs) - min(vs)
        if L < 3.5 or (W < 1.2 and L < 8): return old(pts, ids, n)
        assert L < 497 and W < 64, (L, W); s = k.shade(base, n) if by_normal else base; w = 0 if W > WIDE else max(2, round(W))
        ln = 500 if L > 240 else 247 if L > 118 else 121; x, y, zw, zh = strip(f, s, 'V' if abs(n[2]) > .45 else o, w, ln); off = zlib.crc32(repr(tuple(round(sum(p[i] for p in P) / len(P) * 50) for i in range(3))).encode()) % max(1, int(ln - 2 - L))
        return [(x + 1 + off + u - min(us), y + ((v - min(vs)) / W * w if w else v - min(vs))) for u, v in zip(us, vs)]
    return fn
# ---- 石・レンガ（面ごとに、柱の左下から 1m＝64ドット。4つの面は、別の絵） ----
def ashlar(side, wd, h, course=24):
    """切り石：1段 24ドット（37.5cm）。段ごとに、2つ割り・1つ半割りを入れ替える。石 1つに、上と左の明るい縁・下と右の暗い縁・目地。面の中は、のみの跡（原案から）。"""
    def fn(x, y):
        x = min(x, wd - 1); r = y // course; yy = y % course; cut = wd // 2 if (r + side) % 2 else (wd * 3 // 10 if r % 4 < 2 else wd * 7 // 10); left = x < cut; xx = x if left else x - cut; ww = cut if left else wd - cut
        if yy == 0 or (not left and xx == 0): return STONE[0]
        q = zlib.crc32(f'{side}{r}{left}'.encode()) % 5; b = 3 if q == 0 else 2; hh = min(course, h - r * course)
        if yy == hh - 1 or xx == (0 if left else 1): return STONE[min(4, b + 1)]
        if yy == 1 or xx == ww - 1: return STONE[1]
        return STONE[max(1, min(4, b + int(CHISEL[(y + 31 * side) % CHISEL.shape[0], (x + 47 * side) % CHISEL.shape[1]])))]
    return fn
def bricks(side, wd, h):
    """レンガ：1段 5ドット（7.8cm）、1個 15ドット（目地こみ 23cm）、段ごとに半分ずらす。"""
    def fn(x, y):
        x = min(x, wd - 1); r = y // 5; yy = y % 5; xo = x + (7 if (r + side) % 2 else 0); c = xo // 15; xx = xo % 15
        if yy == 0 or (xx == 0 and x > 0): return MORTAR
        q = zlib.crc32(f'{side}{r}{c}b'.encode()) % 10; b = 1 if q < 3 else 3 if q > 7 else 2
        if yy == 4: b += 1
        return BRICK[max(0, min(4, b + int(BRICKF[(y + 57 * side) % BRICKF.shape[0], (x + 23 * side) % BRICKF.shape[1]])))]
    return fn
def masonry(key, maker, wd, h, x0, y0, z0):
    """箱の縦の 4面へ、面ごとの絵。wd・h はドット。"""
    zs = alloc(key, 4 * (wd + 2), h, lambda x, y: maker(min(3, x // (wd + 2)), wd, h)(max(0, min(wd - 1, x % (wd + 2) - 1)), y))
    def fn(pts, ids, n):
        ax = 1 if abs(n[0]) > .5 else 0; side = (0 if n[0] > 0 else 1) if ax == 1 else (2 if n[1] > 0 else 3); o0 = y0 if ax else x0; sg = side in (1, 2)
        return [(zs[0] + side * (wd + 2) + 1 + max(0, min(wd, (wd - (pts[i][ax] - o0) * 64) if sg else (pts[i][ax] - o0) * 64)), zs[1] + min(h, max(0, (pts[i][2] - z0) * 64))) for i in ids]
    return fn
def stone_trim(base=2):
    """石の帯・笠・足の面：上が明るく、下が暗い。長さ 1m ごとに目地。幅は面に合わせる。"""
    def fn(pts, ids, n):
        P = [pts[i] for i in ids]; s = max(1, min(4, base + (1 if n[2] > .45 else 0)))
        if n[2] < -.45: s = 1
        e = max((k.vsub(P[(j + 1) % len(P)], P[j]) for j in range(len(P))), key=lambda v: math.hypot(v[0], v[1])); d = k.vunit((e[0], e[1], 0)); a = k.vcross(n, d); a = k.vmul(a, -1) if (a[2] < -1e-6 or abs(a[2]) < 1e-6 and a[0] + a[1] < 0) else a
        us = [k.vdot(p, d) * 64 for p in P]; vs = [k.vdot(p, a) * 64 for p in P]; L, W = max(us) - min(us), max(vs) - min(vs); w = min(34, max(2, round(W))); cut = (max(us) - min(us)) / 2
        def px(x, y):
            if w >= 4 and y == 0: return STONE[0 if s < 3 else 1]
            if w >= 4 and y == w - 1: return STONE[min(4, s + 1)]
            if x in (0, 45) and w >= 4: return STONE[1]
            return STONE[max(1, min(4, s + int(CHISEL[(y + 13 * w) % CHISEL.shape[0], x % CHISEL.shape[1]])))]
        zs = alloc(('trim', s, w), 90, w, px); off = max(0.0, 45 - cut)
        return [(zs[0] + min(90, off + u - min(us)), zs[1] + (v - min(vs)) / max(W, 1e-6) * w) for u, v in zip(us, vs)]
    return fn
def board_uv(x0w, z0w, wm, hm, mirror=False):
    """象牙色の無地の板：縁の線（上と左が明るく、下と右が暗い）、ごく弱い筋。しみ・雨だれは、描かない。"""
    w, h = round(wm * 64), round(hm * 64)
    def px(x, y):
        c = k.PAL[IVORY]
        if y == h - 1 or x == 0: return c[3]
        if y == 0 or x == w - 1: return c[1]
        return tint(c[2], {-1: .97, 0: 1., 1: 1.02}[int(BOARDF[y % BOARDF.shape[0], x % BOARDF.shape[1]])])
    zs = alloc(('board', w, h), w, h, px); return lambda pts, ids, n: [(zs[0] + ((pts[i][1] - x0w) * 64 if not mirror else w - (pts[i][1] - x0w) * 64), zs[1] + (pts[i][2] - z0w) * 64) for i in ids]
def facing(front, rest):
    """東か西を向く面だけ front、ほかは rest。"""
    return lambda pts, ids, n: front(pts, ids, n) if abs(n[0]) > .9 else rest(pts, ids, n)
def top_side(top, side): return lambda pts, ids, n: top(pts, ids, n) if abs(n[2]) > .45 else side(pts, ids, n)

fr = k.Obj(f'EastGate{VER}_Frame', 'own'); gl = k.Obj(f'EastGate{VER}_Glass', 'own')
def Y(sy, a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
def sq(cx, cy, h): return lambda z: [(cx - h, cy - h, z), (cx + h, cy - h, z), (cx + h, cy + h, z), (cx - h, cy + h, z)]
def taper(part, cx, cy, levels, uv):
    """四角の輪を重ねた立体（levels：(高さ, 半分の幅)）。"""
    rings = [sq(cx, cy, h)(z) for z, h in levels]; it = iter(rings); k.stacked(fr, part, lambda z: next(it), list(range(len(levels))), [uv] * (len(levels) - 1))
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
