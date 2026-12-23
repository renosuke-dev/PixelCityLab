# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その3）：Claude Code が書いた。
# 東口の門 G2（east_gate_g.py）の、レンガ・石・塗った鉄の描き方を、ほかの門・柵・照明塔でも使えるように、切り出した道具（中身は同じ。east_gate_g.py も、これを読む）。
# 使い方：init(段の npz, 絵の幅, 絵の高さ) のあと、alloc・strip・paint・ashlar・bricks・masonry・stone_trim を使う。絵は k.pixels（行 0 が下。1m＝64ドット）。
import math, sys, zlib
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
import numpy as np
import east_gate_kit2 as k
F = PAINT = CHISEL = BRICKF = BOARDF = None
def init(fields, aw=512, ah=1024):
    global F, PAINT, CHISEL, BRICKF, BOARDF
    F = np.load(fields); PAINT, CHISEL, BRICKF, BOARDF = F['paint'], F['chisel'], F['brick'], F['board']       # どれも段（−1〜+1。行 0 が下）
    fill = k.PAL[k.STEEL][2]; k.pixels[:] = [list(r) + [fill] * (aw - k.AW) for r in k.pixels] + [[fill] * aw for _ in range(ah - k.AH)]; k.AW, k.AH = aw, ah
hx = bytes.fromhex
STONE = [hx(h) for h in ('635E56', '8F887A', 'A89F8C', 'B8AE99', 'DAD3BE')]                                    # PB の台座と同じ 5段
BRICK = [hx(h) for h in ('4E2023', '6E2C2E', '823738', '95463F', 'A85A4E')]; MORTAR = hx('85796B')
STEEL, IVORY, TEAL, BOLT, MAROON = range(5)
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
def sq(cx, cy, h): return lambda z: [(cx - h, cy - h, z), (cx + h, cy - h, z), (cx + h, cy + h, z), (cx - h, cy + h, z)]
def taper_on(o, part, cx, cy, levels, uv):
    """四角の輪を重ねた立体（levels：(高さ, 半分の幅)）。"""
    rings = [sq(cx, cy, h)(z) for z, h in levels]; it = iter(rings); k.stacked(o, part, lambda z: next(it), list(range(len(levels))), [uv] * (len(levels) - 1))
