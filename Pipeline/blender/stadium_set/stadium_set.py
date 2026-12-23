# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その3）：Claude Code が書いた。架空の、町の学校と小さな競技場の、門・柵・照明塔・森の門の「原型」。実在の施設の形は写していない。
# 文字・数字・ロゴ・さび・塗りのはがれ・茶色のしみは、描かない。輪郭の線の形は作らない（縁は、絵の 1ドットの明暗と、形の厚みで見せる）。
#   gates ：学校の正門（SchoolGate）・通用門（SideGate）・北の門（NorthGate）・南口（SouthGate）。東口 G2 とそろいの、レンガの柱・石の帯と笠石・黒い鉄の扉。絵は 1枚を 4つで使う。
#   fence ：競技場の柵 F1・F2 の、柱・1区間・端の柱・遠くの格子（透ける絵 1枚）。
#   tower ：ナイターの照明塔（下が太い鉄の柱・基礎・はしご・足場・台・灯具 10）。
#   forest：森の門（木。前と同じ位置と太さに、木目・金具・石の足・柱の頭）。
# 軸：（外の向き, 門の線に沿う向き, 上。m）。原点は、門の中心（柵の線の上、地面）。置く向きは Unity の側（StadiumSet.cs）。1m＝64ドット。
#   blender --background --factory-startup --python-exit-code 1 --python stadium_set.py -- --set gates --fields <make_textures3.py --set が作る npz> --out <新しいフォルダ>
import argparse, json, math, sys, zlib
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'east_gate')); sys.dont_write_bytecode = True
import east_gate_kit2 as k
import gate_kit3 as g3
ap = argparse.ArgumentParser(); ap.add_argument('--set', required=True, choices=['gates', 'fence', 'tower', 'forest']); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
SET = args.set; g3.init(args.fields, *dict(gates=(1024, 512), fence=(512, 512), tower=(1024, 512), forest=(1024, 512))[SET])
sky = [146 if x < 490 else 2 for x in range(k.AW)]
def pack(key, w, h, fn, pad=1):
    """絵の区画を、いちばん低く置ける所へ詰める（門の絵は、大きさの差が大きいので、棚の並べ方では入りきらない）。"""
    if key not in g3.zones:
        W = w + 2 * pad; y, x = min((max(sky[x:x + W]), x) for x in range(2, k.AW - W - 1, 2)); assert y + h + 2 * pad <= k.AH, ('atlas is full', key, w, h, y)
        sky[x:x + W] = [y + h + 2 * pad] * W; k.zone(x + pad, y + pad, w, h, fn, pad); g3.zones[key] = (x + pad, y + pad, w, h); g3.cur[0] = max(g3.cur[0], y + h + 2 * pad)
    return g3.zones[key]
g3.alloc = pack
from gate_kit3 import *
objs, open_ok, info = [], [], {}
def new(name, is_open=False): o = k.Obj(name, 'own'); objs.append(o); open_ok.extend([name] if is_open else []); return o
def add_mat(*hexes):
    f = len(k.PAL); k.PAL.append([bytes.fromhex(h) for h in hexes]); k.COLORS.append(hexes)
    for s in range(4): u, v = k.cell(f, s); k.zone(u - 5, v - 5, 11, 11, lambda x, y: k.PAL[f][s], 0)
    return f
FACES = dict(b=0, t=1, s=2, e=3, n=4, w=5)                                                                      # 下・上・−y・+x・+y・−x
def bx(o, part, lo, hi, uv, omit=''):
    pts, polys = k.box_pts(lo, hi); o.shell(part, pts, [p for i, p in enumerate(polys) if i not in [FACES[c] for c in omit]], uv)
def Y(sy, a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
def rect_taper(o, part, r, levels, uv):
    """長方形の輪を重ねた立体。r：(x0, x1, y0, y1)、levels：(高さ, 外へ出す幅)。"""
    x0, x1, y0, y1 = r; rings = [[(x0 - e, y0 - e, z), (x1 + e, y0 - e, z), (x1 + e, y1 + e, z), (x0 - e, y1 + e, z)] for z, e in levels]; it = iter(rings); k.stacked(o, part, lambda z: next(it), list(range(len(levels))), [uv] * (len(levels) - 1))
def oriented(o, part, pts, polys, ref, uv):
    """輪・弓のような、まん中が空いた立体。ref(面の中心) が、外の向き。"""
    out = []
    for ids in polys:
        a, b, c = (pts[i] for i in ids[:3]); n = k.vcross(k.vsub(b, a), k.vsub(c, a)); m = tuple(sum(pts[i][q] for i in ids) / len(ids) for q in range(3)); out.append(ids if k.vdot(n, ref(m)) > 0 else ids[::-1])
    o.shell_wound(part, pts, {uv: out})
def bow(o, part, cx, f, y1, t, hd, uv, N=12):
    ys = [-y1 + 2 * y1 * i / N for i in range(N + 1)]; pts = [p for y in ys for z in [f(y)] for p in ((cx - hd, y, z), (cx + hd, y, z), (cx + hd, y, z + t), (cx - hd, y, z + t))]
    polys = [(3, 2, 1, 0), tuple(4 * N + j for j in range(4))] + [(4 * i + j, 4 * i + (j + 1) % 4, 4 * i + 4 + (j + 1) % 4, 4 * i + 4 + j) for i in range(N) for j in range(4)]
    oriented(o, part, pts, polys, lambda c: (c[0] - cx, 0, c[2] - f(c[1]) - t / 2) if abs(abs(c[1]) - y1) > 1e-6 else (0, c[1], 0), uv)
def hoop(o, part, cx, cy, cz, r, t, hd, uv, N=8):
    """縦の面の輪（外の半径 r、太さ t、厚みの半分 hd）。"""
    pts = []
    for i in range(N):
        a = 2 * math.pi * (i + .5) / N; c, s = math.cos(a), math.sin(a); pts += [(cx - hd, cy + (r - t) * c, cz + (r - t) * s), (cx + hd, cy + (r - t) * c, cz + (r - t) * s), (cx + hd, cy + r * c, cz + r * s), (cx - hd, cy + r * c, cz + r * s)]
    polys = [(4 * i + j, 4 * i + (j + 1) % 4, 4 * ((i + 1) % N) + (j + 1) % 4, 4 * ((i + 1) % N) + j) for i in range(N) for j in range(4)]
    def ref(c): d = math.hypot(c[1] - cy, c[2] - cz); q = 1 if d > (r - t / 2) * math.cos(math.pi / N) else -1; return (c[0] - cx, 0, 0) if abs(c[0] - cx) > hd * .9 else (0, q * (c[1] - cy), q * (c[2] - cz))
    oriented(o, part, pts, polys, ref, uv)
def disc(o, part, x0, x1, cy, cz, r, uv, N=8): k.prism(o, part, [(x0, cy + r * math.cos(2 * math.pi * (i + .5) / N), cz + r * math.sin(2 * math.pi * (i + .5) / N)) for i in range(N)], (x1 - x0, 0, 0), uv)
def face(key, w, h, maker, y0, z0):
    """東か西を向く長い面（幅 w・高さ h ドット）：u は y に沿う。"""
    zs = alloc(key, w, h, maker); return lambda pts, ids, n: [(zs[0] + min(w, max(0, (pts[i][1] - y0) * 64)), zs[1] + min(h, max(0, (pts[i][2] - z0) * 64))) for i in ids]
def panel(mat, s, grid=0):
    """広い面：その大きさの絵。縁の線（上と左が明るく、下と右が暗い）と、弱い筋。grid：この間かくの、すべり止めの線。"""
    c = k.PAL[mat]
    def fn(pts, ids, n):
        m = max(range(3), key=lambda i: abs(n[i])); u, v = [(1, 2), (0, 2), (1, 0)][m]; P = [pts[i] for i in ids]; u0, v0 = min(p[u] for p in P), min(p[v] for p in P); W, H = max(p[u] for p in P) - u0, max(p[v] for p in P) - v0; w, h = max(2, round(W * 64)), max(2, round(H * 64)); q = max(0, min(3, s + (1 if n[2] > .45 else -1 if n[2] < -.45 else 0)))
        def px(x, y):
            if h > 3 and (y == h - 1 or x == 0): return c[min(3, q + 1)]
            if h > 3 and (y == 0 or x == w - 1): return c[max(0, q - 1)]
            if grid and m == 2 and (x % grid == 0 or y % grid == 0): return c[max(0, q - 1)]
            return tint(c[q], {-1: .96, 0: 1., 1: 1.03}[int(PAINT[(y * 2 + w) % 256, x % 256])])
        zs = alloc(('panel', mat, q, w, h, grid if m == 2 else 0), w, h, px); return [(zs[0] + (p[u] - u0) / W * w, zs[1] + (p[v] - v0) / H * h) for p in P]
    return fn
ST, DK, LT = paint(STEEL, 2), paint(STEEL, 1), paint(STEEL, 3)

# ================= レンガの柱（門と柵で使う） =================
def pier(o, key, r, sy, base_h, top, bands, cap, fl, foot=.10, ball=False, bfl=.022, omit=''):
    """r：胴（x0, x1, 内の面, 外の面。y は軸からの距離）。fl：足の石の出（−x, +x, 内, 外）。bands：石の帯の高さ。cap：笠石の出と高さ。"""
    x0, x1, ya, yb = r; y0, y1 = Y(sy, ya, yb); fi, fo = (fl[2], fl[3]) if sy > 0 else (fl[3], fl[2]); tr = stone_trim(2); a = (x0 - fl[0], y0 - fi, -foot); b = (x1 + fl[1], y1 + fo, base_h)
    w = round(max(b[0] - a[0], b[1] - a[1]) * 64); bx(o, 'base', a, b, top_side(tr, masonry(key + 'base', lambda s, w_, h: ashlar(s + 1, w_, h, 24 if base_h > .3 else 20), w, round((base_h + foot) * 64), a[0], a[1], -foot)), omit)
    w = round(max(x1 - x0, yb - ya) * 64); bx(o, 'shaft', (x0, y0, base_h - .002), (x1, y1, top), top_side(tr, masonry(key + 'shaft', bricks, w, round((top - base_h) * 64) + 1, x0, y0, base_h - .002)), omit + ('t' if omit else ''))
    bi, bo = (bfl, min(bfl, fl[3])) if sy > 0 else (min(bfl, fl[3]), bfl)
    for z in bands: bx(o, 'bands', (x0 - min(bfl, fl[0]), y0 - bi, z), (x1 + bfl, y1 + bo, z + .125), tr)
    e, h = cap; rect_taper(o, 'cap', (x0, x1, y0, y1), [(top - .002, e * .3), (top + h * .35, e), (top + h, e), (top + h + .05, e * .3), (top + h + .05 + min(x1 - x0, y1 - y0) * .22, -min(x1 - x0, y1 - y0) * .36)], tr)
    zt = top + h + .05 + min(x1 - x0, y1 - y0) * .22; c = ((x0 + x1) / 2, (y0 + y1) / 2)
    if ball: q = ball; k.loft(o, 'ball', *c, [(zt - .01, .45 * q), (zt + .03, .45 * q), (zt + .03 + .5 * q, .9 * q), (zt + .03 + q, q), (zt + .03 + 1.5 * q, .85 * q), (zt + .03 + 1.95 * q, .15 * q)], 8, [tr] * 5, rot=math.pi / 8); zt += .03 + 1.95 * q
    return c, zt
def leaf(o, x, sy, y0, front):
    """引き戸 1枚（幅 2.10・高さ 1.60。前と同じ大きさと場所）：下と上の横の材・両端の縦の材・先のとがった桟 11（うしろの板は 9）・戸車 2。front：いちばん手前の 1枚に、取っ手と落とし棒。"""
    W = 2.10
    for z0, z1 in ((.10, .16), (1.36, 1.41)): a, b = Y(sy, y0, y0 + W); bx(o, 'door_rails', (x - .02, a, z0), (x + .02, b, z1), ST)
    for q in (0, W - .05): a, b = Y(sy, y0 + q, y0 + q + .05); bx(o, 'door_stiles', (x - .022, a, .098), (x + .022, b, 1.56), ST)
    nb = 11 if front else 9
    for i in range(nb): c = sy * (y0 + .05 + (W - .10) * (i + 1) / (nb + 1)); taper_on(o, 'door_bars', x, c, [(.158, .0105), (1.50, .0105), (1.60, .002)], DK)
    for q in (.22, W - .22): disc(o, 'door_wheels', x - .014, x + .014, sy * (y0 + q), .055, .055, LT)
    if front:
        s = -1 if front < 0 else 1; e = y0 + .085                                                              # 取っ手（縦の握り）と、地面に落とす棒
        a, b = Y(sy, e, e + .03); xa, xb = sorted((x + s * .055, x + s * .08)); bx(o, 'door_handle', (xa, a, .92), (xb, b, 1.18), LT)
        for z in (.93, 1.145): xa, xb = sorted((x + s * .015, x + s * .06)); bx(o, 'door_handle', (xa, a, z), (xb, b, z + .025), DK)
        a, b = Y(sy, y0 + .012, y0 + .036); xa, xb = sorted((x + s * .021, x + s * .045)); bx(o, 'door_bolt', (xa, a, .0), (xb, b, .72), LT)
        for z in (.20, .56): a, b = Y(sy, y0 + .002, y0 + .046); xa, xb = sorted((x + s * .02, x + s * .052)); bx(o, 'door_bolt', (xa, a, z), (xb, b, z + .05), DK)

if SET == 'gates':
    # ---- 学校の正門：いちばん立派（柱 0.96 角・灯りまで 5.9m）。柱は、柵の線の外（東）に立ち、うしろの低い控え柱が、柵の端につながる ----
    g = new('SchoolGate'); gl = new('SchoolGate_Glass'); R = (.055, 1.015, 3.035, 3.995)
    for sy in (-1, 1):
        c, zt = pier(g, 'main', R, sy, .62, 4.62, (1.60, 3.30), (.075, .13), (.033, .033, .033, .033), foot=.25)
        pier(g, 'back', (-.07, .06, 3.03, 3.389), sy, .40, 2.02, (), (.025, .06), (.020, 0, .025, .006), foot=.10)
        z = zt - .03; q = c                                                                                     # 笠の上の灯り：台・底の板・四隅の棒・光る箱・屋根・先
        rect_taper(g, 'lamp', (q[0] - .10, q[0] + .10, q[1] - .10, q[1] + .10), [(z, .02), (z + .05, .02), (z + .12, -.04), (z + .17, .07), (z + .21, .07)], DK); z += .21
        for a in (-1, 1):
            for b in (-1, 1): x0, x1 = Y(a, .125, .150); y0, y1 = Y(b, .125, .150); bx(g, 'lamp_bars', (q[0] + x0, q[1] + y0, z - .002), (q[0] + x1, q[1] + y1, z + .46), ST)
        bx(gl, 'glass', (q[0] - .118, q[1] - .118, z + .004), (q[0] + .118, q[1] + .118, z + .452), k.flat(IVORY, 3, False))
        rect_taper(g, 'lamp_roof', (q[0] - .15, q[0] + .15, q[1] - .15, q[1] + .15), [(z + .455, .01), (z + .49, .05), (z + .52, .05), (z + .68, -.09), (z + .72, -.09), (z + .82, -.146)], DK); top = z + .82
    CX = (R[0] + R[1]) / 2; IN = R[2] + .02; low, rise = 4.13, .74; f = lambda y: low + .10 + rise * (1 - (y / IN) ** 2)       # 弓形の飾り：まっすぐな下の材と、弓の上の材の間に、大きさのちがう輪（東口の縦の桟と、形を変える）
    a = (CX - .05, -IN, low); bx(g, 'arch_tie', a, (CX + .05, IN, low + .10), ST); bx(g, 'arch_tie', (CX - .065, -IN, low + .098), (CX + .065, IN, low + .118), LT); bow(g, 'arch', CX, f, IN, .09, .05, ST); bow(g, 'arch', CX, lambda y: f(y) + .088, IN, .022, .068, LT)
    y, n = 0.0, 0; r = (f(0) - low - .118) / 2; rs = [(0.0, r)]
    while n < 12:
        n += 1; y0, r0 = rs[-1]; r1 = r0
        for _ in range(20): r1 = max(.0, (f(y0 + r0 + r1) - low - .118) / 2)
        if r1 < .085: break
        rs.append((y0 + r0 + r1 - .012, r1))
    for y, r in rs:
        for s in ((1,) if y == 0 else (-1, 1)): hoop(g, 'hoops', CX, s * y, low + .118 + r - .004, r, .03, .018, ST, 8 if r > .17 else 6)
    k.loft(g, 'finial', CX, 0, [(f(0) + .10, .05), (f(0) + .16, .05), (f(0) + .20, .025), (f(0) + .27, .06), (f(0) + .33, .06), (f(0) + .50, .006)], 5, [LT] * 5)
    for sy in (-1, 1):
        for z0, z1 in ((low - .03, low + .22),): a, b = Y(sy, IN - .05, IN + .01); bx(g, 'arch_shoes', (CX - .11, a, z0), (CX + .11, b, z1), DK)
    a, b = 3.27, 3.76; bx(g, 'plate', (1.0, a, 1.92), (1.030, b, 2.94), DK); bx(g, 'plate', (1.01, a + .035, 1.955), (1.036, b - .035, 2.905), facing(board_uv(a + .035, 1.955, b - a - .07, .95), paint(IVORY, 1)))      # 無地の銘板（北の柱の、外の面）
    for i, x in enumerate((-.13, -.19, -.25)): leaf(g, x, 1, 3.495, -1 if i == 2 else 0)
    info['SchoolGate'] = dict(clear=3.002, top=round(top, 3), arch_bottom=low - .03, hoops=2 * len(rs) - 1)
    # ---- 小ぶりの 3つ：柱と扉だけ。胴の外の面が、柵の端の柱に付く ----
    for name, h, xs, dy in (('SideGate', 2.22, (-.13, -.19), 1), ('NorthGate', 2.05, (-.16, -.22), -1)):
        g = new(name)
        for sy in (-1, 1): c, zt = pier(g, 'small', (-.072, .378, 2.045, 2.389), sy, .40, h, (1.45,), (.043, .08), (.024, .03, .040, .006), foot=.45)
        for i, x in enumerate(xs): leaf(g, x, dy, 2.495, -1 if i == 1 else 0)
        info[name] = dict(clear=2.002, top=round(zt, 3))
    g = new('SouthGate')
    for sy in (-1, 1):
        c, zt = pier(g, 'south', (-.075, .585, 2.817, 3.455), sy, .46, 2.78, (1.62,), (.055, .10), (.03, .033, .040, 0), foot=.12, ball=.115)
        a, b = Y(sy, 3.45, 3.794); tr = stone_trim(2); bx(g, 'wing', (-.06, a, -.10), (.20, b, .92), masonry('wing', bricks, 22, 66, -.06, a, -.10)); a, b = Y(sy, 3.452, 3.80); bx(g, 'wing_cap', (-.085, a, .918), (.225, b, 1.0), tr)
    for i, x in enumerate((-.16, -.22, -.28)): leaf(g, x, 1, 3.90, -1 if i == 2 else 0)
    info['SouthGate'] = dict(clear=2.762, top=round(zt, 3))
    # 扉の、上の材の下 4.10・通れる幅の確かめ
    for o in objs:
        if o is gl: continue
        c = min(abs(v[1]) for v in o.V if v[2] < 4.0); assert abs(c - info[o.name]['clear']) < .004, (o.name, c)

if SET == 'fence':
    L, NB = 6.66, 36; P = new('FencePier', True); tr = stone_trim(2); WD = 22
    def stone_long(w, h, seed): 
        def px(x, y):
            j = (x + seed) % 64
            if y == 0: return STONE[0]
            if j == 0: return STONE[1]
            if y == h - 1 or j == 1: return STONE[4]
            return STONE[max(1, min(4, 2 + int(CHISEL[(y + seed) % CHISEL.shape[0], x % CHISEL.shape[1]])))]
        return px
    c, zt = pier(P, 'fp', (-.17, .17, -.17, .17), 1, .22, 1.08, (), (.035, .055), (.03, .03, .03, .03), foot=.35, omit='b'); info['pier_top'] = round(zt, 3)
    def bars(o, z0, z1):
        for i in range(NB): y = L * (i + 1) / (NB + 1); r = [(.011, y - .012), (.011, y + .012), (-.012, y)]; m = [(a, b, z0) for a, b in r] + [(a * .5, y + (b - y) * .4, z1) for a, b in r]; o.shell('bars', m, [(0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], DK)
    def rail(o, z0, z1, d=.02): bx(o, 'rails', (-d, 0, z0), (d, L, z1), ST, 'sn')
    def low1(o): u = face(('curb',), 426, 28, stone_long(426, 28, 9), 0, -.30); t = face(('curbtop',), 426, 15, stone_long(426, 15, 9), 0, 0); bx(o, 'curb', (-.12, 0, -.30), (.12, L, .12), lambda pts, ids, n: u(pts, ids, n) if abs(n[0]) > .5 else [(a, b + (pts[i][0] + .12) * 64) for (a, b), i in zip(t(pts, ids, n), ids)], 'bsn')
    def low2(o):
        w = face(('wall',), 426, 54, bricks(1, 426, 54), 0, -.30); bx(o, 'wall', (-.11, 0, -.30), (.11, L, .535), w, 'btsn'); u = face(('cope',), 426, 5, stone_long(426, 5, 9), 0, .53); t = face(('copetop',), 426, 19, stone_long(426, 19, 9), 0, 0)
        bx(o, 'cope', (-.15, 0, .53), (.15, L, .60), lambda pts, ids, n: u(pts, ids, n) if abs(n[0]) > .5 else [(a, b + (pts[i][0] + .15) * 64) for (a, b), i in zip(t(pts, ids, n), ids)], 'sn')
    a = new('Fence1', True); low1(a); rail(a, .17, .205); rail(a, .855, .895); bars(a, .118, 1.0)
    a = new('Fence1Far', True); low1(a); rail(a, .17, .205); rail(a, .855, .895)
    a = new('Fence2', True); low2(a); rail(a, .87, .91); bars(a, .598, 1.0)
    a = new('Fence2Far', True); low2(a); rail(a, .87, .91)
    a = new('Fence1End'); bx(a, 'end_post', (-.028, -.056, -.20), (.028, 0, 1.0), ST)
    a = new('Fence2End'); bx(a, 'end_wall', (-.114, -.09, -.30), (.114, 0, .532), face(('wall',), 426, 54, bricks(1, 426, 54), -.09, -.30)); bx(a, 'end_cope', (-.154, -.094, .528), (.154, 0, .604), tr); bx(a, 'end_post', (-.028, -.056, .602), (.028, 0, 1.0), ST)
    # 遠くの格子：透ける絵 1枚（426×64。横いっぱい＝1区間、縦 64＝1m）。桟の幅の割合を、そのまま透け方にする。遠くでは、縮めた絵が、うすい灰色の面に落ち着く
    W, H = 426, 64; sp = L / (NB + 1) * W / L; rows = []
    for y in range(H):
        row = bytearray()
        for x in range(W):
            cov = 0.0
            for i in range(NB): c0 = (i + 1) * sp; cov = max(cov, min(x + 1, c0 + .92) - max(x, c0 - .92))
            row += k.PAL[STEEL][1] + bytes([max(0, min(255, round(255 * cov)))])
        rows.append(bytes(row))
    raw = b''.join(b'\0' + r for r in reversed(rows)); (OUT / 'StadiumFence_Grille.png').write_bytes(b'\x89PNG\r\n\x1a\n' + k.chunk(b'IHDR', k.struct.pack('>2I5B', W, H, 8, 6, 0, 0, 0)) + k.chunk(b'IDAT', zlib.compress(raw, 9)) + k.chunk(b'IEND', b''))
    info.update(length=L, bars=NB)

if SET == 'tower':
    Z = add_mat('6B7277', '8A9297', 'A7AFB3', 'C3CACD'); C = add_mat('6C6961', '8D8980', 'A9A599', 'C3BFB2'); Z1, Z2, Z3, C2 = paint(Z, 1), paint(Z, 2), paint(Z, 3), panel(C, 2)
    b = new('Tower'); fi = new('TowerFine', True); gl = new('Tower_Glass', True); TOP = 21.4
    rect_taper(b, 'footing', (-.70, .70, -.70, .70), [(-.40, 0), (.34, 0), (.40, -.06)], C2); bx(b, 'plate', (-.47, -.47, .398), (.47, .47, .44), top_side(panel(Z, 1), Z1))
    rad = lambda z: .33 - (.33 - .15) * z / 20.0; lv = [(.438, rad(0) + .05), (.52, rad(0) + .05), (.60, rad(.6)), (6.90, rad(6.9)), (6.90, rad(6.9) + .045), (7.02, rad(7) + .045), (7.02, rad(7)), (13.60, rad(13.6)), (13.60, rad(13.6) + .04), (13.70, rad(13.7) + .04), (13.70, rad(13.7)), (20.0, .15)]
    k.loft(b, 'pole', 0, 0, lv, 10, [Z1, Z1, Z2, Z3, Z3, Z3, Z2, Z3, Z3, Z3, Z2], rot=math.pi / 10)
    for q in range(4): c, s = math.cos(math.pi / 2 * q + math.pi / 4), math.sin(math.pi / 2 * q + math.pi / 4); n = (-s * .015, c * .015); k.prism(b, 'ribs', [(c * d - n[0], s * d - n[1], z) for d, z in ((.30, .438), (.56, .438), (.31, .80))], (2 * n[0], 2 * n[1], 0), Z1)
    for q in range(8): a = math.pi / 4 * q; m = .40 / max(abs(math.cos(a)), abs(math.sin(a))); bx(fi, 'nuts', (m * math.cos(a) - .024, m * math.sin(a) - .024, .43), (m * math.cos(a) + .024, m * math.sin(a) + .024, .50), Z3)
    bx(b, 'hatch', (.20, -.11, 1.0), (.345, .11, 1.55), Z3); bx(b, 'box', (-.13, .24, 1.05), (.13, .46, 1.75), Z1)
    # はしご（うしろの面）：縦の材 2本・横の棒・柱への受け
    lx = lambda z: -(rad(z) + .17); zs = [2.4, 7.6, 13.0, 18.95]
    for s in (-1, 1):
        for z0, z1 in zip(zs, zs[1:]): x0, x1 = lx(z0), lx(z1); y0, y1 = Y(s, .17, .205); fi.shell('ladder', [(x0 - .02, y0, z0), (x0 + .02, y0, z0), (x0 + .02, y1, z0), (x0 - .02, y1, z0), (x1 - .02, y0, z1), (x1 + .02, y0, z1), (x1 + .02, y1, z1), (x1 - .02, y1, z1)], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], Z2)
    n = 35
    for i in range(n): z = 2.6 + (18.9 - 2.6) * i / n; x = lx(z); fi.shell('rungs', [(x - .012, -.17, z), (x + .012, -.17, z), (x, -.17, z + .024), (x - .012, .17, z), (x + .012, .17, z), (x, .17, z + .024)], [(0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], Z1)
    for z in (3.0, 6.0, 9.2, 13.4, 17.0): bx(fi, 'stays', (lx(z), -.02, z), (-rad(z) + .02, .02, z + .05), Z1, 'ew')
    def deck(z, x0, x1, hw, rails, part, sides):
        bx(b, part, (x0, -hw, z), (x1, hw, z + .07), top_side(panel(Z, 1, 5), Z1))
        for zz in rails:
            for sd in sides:
                if sd == 'w': bx(fi, 'rail', (x0, -hw, z + zz), (x0 + .035, hw, z + zz + .035), Z3)
                else: y0, y1 = Y(1 if sd == 'n' else -1, hw - .035, hw); bx(fi, 'rail', (x0, y0, z + zz), (x1, y1, z + zz + .035), Z3)
        for x in (x0, (x0 + x1) / 2, x1 - .035):
            for s in (-1, 1): y0, y1 = Y(s, hw - .035, hw); bx(fi, 'rail_posts', (x, y0, z + .07), (x + .035, y1, z + rails[-1]), Z2, 'bt')
    deck(10.2, -.95, .45, .55, (.55, 1.05), 'mid_deck', 'wns'); deck(18.9, -.85, .30, 2.15, (.55, 1.05), 'top_deck', 'wns')
    for s in (-1, 1): k.prism(b, 'brackets', [(-.05, s * .12, 17.7), (-.05, s * .22, 17.7), (-.05, s * 1.6, 18.9), (-.05, s * 1.45, 18.9)], (.10, 0, 0), Z2)
    # 灯具の台：横の材 2段・縦の材 2本（うしろの配線の箱 3つと、管）
    rows = (19.98, 20.88)
    for z in rows: bx(b, 'head', (.14, -2.05, z - .06), (.26, 2.05, z + .06), Z1)
    for y in (-1.0, 1.0): bx(b, 'head', (.06, y - .06, 18.96), (.16, y + .06, 21.15), Z2)
    bx(b, 'head', (-.10, -.10, 19.9), (.15, .10, 21.05), Z2)
    for y in (-1.45, 0.0, 1.45): bx(b, 'wire_box', (-.16 if y == 0 else -.06, y - .20, 19.35), (.02 if y == 0 else .12, y + .20, 19.85), Z3)
    bx(b, 'conduit', (-.02, -1.45, 19.21), (.04, 1.45, 19.27), Z1)
    for z in rows:
        for j in range(5):
            y = -1.64 + .82 * j; T = math.radians(26); ct, st_ = math.cos(T), math.sin(T); c0 = (.50, z + .06)
            def pt(d, w, h): return (c0[0] + d * ct + h * st_, y + w, c0[1] - d * st_ + h * ct)                     # d：前へ、h：上へ（26° 下向き）
            back, front = [pt(-.20, a * .20, q * .15) for a, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [pt(.12, a * .345, q * .27) for a, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            b.shell('lamp', back + front, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], paint(STEEL, 2))
            hood = [pt(.10, a * .355, .272) for a in (-1, 1)] + [pt(.32, a * .355, .272) for a in (1, -1)]; k.prism(b, 'lamp_hood', hood, k.vmul((st_, 0, ct), .02), paint(STEEL, 1))
            q = [pt(.124, a * .31, h * .235) for a, h in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; gl.shell_wound('glass', q, {k.flat(IVORY, 3, False): [(0, 1, 2, 3)]})
            bx(b, 'lamp_arm', (.24, y - .035, z - .035), (.36, y + .035, z + .045), Z1)
    f = gl.F[0][2]; assert f[0] > .8 and f[2] < -.3, f
    top = max(v[2] for v in b.V); info.update(top=round(top, 3), halo=[.62, 0, sum(rows) / 2 + .05]); assert top <= TOP + .02, top

if SET == 'forest':
    WF = F['wood'].astype(int); W1 = [hx(h) for h in ('3B2016', '5C3522', '7C4B30', '96603F', 'B27E55')]; W2 = [hx(h) for h in ('5A3826', '825437', 'A5714A', 'BC8A60', 'D3A77B')]; STO = stone_trim(2)
    def wood(pal, w, h, vert, seed, joint=0):
        """木の面：長さの向きの木目（段は原案の絵から）、両方の縁の暗い線と、その内の明るい線、長い割れ目 1〜2本。joint：この長さごとに、継ぎ目。"""
        ln, wd = (h, w) if vert else (w, h); y0 = zlib.crc32(repr((seed, w, h)).encode()) % 90; cr = 3 + zlib.crc32(repr((seed, 'c')).encode()) % max(1, wd - 6)
        def px(x, y):
            a, b = (y, x) if vert else (x, y); q = int(WF[(y0 + b) % WF.shape[0], (a + 37 * seed) % 256]); s = 2 + q
            if b in (0, wd - 1): s = 0 if wd > 5 else 1
            elif not vert and b == wd - 2 or vert and b == 1: s = 3 + max(0, q)
            elif wd > 12 and b == cr and (a + seed * 53) % 190 < 74: s = 0
            elif wd > 12 and b == cr + 1 and (a + seed * 53) % 190 < 74: s = 3
            if a in (0, ln - 1) or joint and a % joint == 0: s = 0
            return pal[max(0, min(4, s))]
        return px
    seedn = [0]
    def timber(o, part, lo, hi, pal, joint=0):
        """角材。面ごとに、その大きさの絵（長い向きに木目）。"""
        d = [hi[i] - lo[i] for i in range(3)]; ax = max(range(3), key=lambda i: d[i]); seedn[0] += 1
        def uv(pts, ids, n):
            m = max(range(3), key=lambda i: abs(n[i])); oth = [i for i in range(3) if i != m]; u, v = (oth[0], oth[1]) if m != 2 else (1, 0); w, h = max(1, round(d[u] * 64)), max(1, round(d[v] * 64)); vert = ax == v or (ax != u and h > w)
            zs = alloc((part, w, h, vert, m == 2), w, h, wood(pal, w, h, vert, 1 + (m == 2) + len(part) % 5, joint)); return [(zs[0] + (pts[i][u] - lo[u]) * 64 * w / (d[u] * 64), zs[1] + (pts[i][v] - lo[v]) * 64 * h / (d[v] * 64)) for i in ids]
        bx(o, part, lo, hi, uv)
    BR = add_mat('5C3522', '7C4B30', '96603F', 'B27E55'); g = new('ForestGate'); H = .226; CY = 3.0
    for sy in (-1, 1):
        y = sy * CY; ya, yb = Y(sy, 2.762, 3.33); bx(g, 'stone', (-.33, ya, -.30), (.33, yb, .20), top_side(STO, masonry('st', lambda s, w, h: ashlar(s + 1, w, h, 16), 42, 32, -.33, ya, -.30))); rect_taper(g, 'stone', (-.33, .33, ya, yb), [(.198, -.002), (.245, -.012)], STO)
        timber(g, 'post', (-H, y - H, .24), (H, y + H, 3.40), W1); taper_on(g, 'shoe', 0, y, [(.245, H + .012), (.47, H + .012)], DK)                                          # 足の鉄の帯
        taper_on(g, 'strap', 0, y, [(2.70, H + .010), (2.78, H + .010)], DK)
        for sx in (-1, 1):
            for z in (.36, 2.74):
                for b in (-.13, .13): x0, x1 = Y(sx, H + .008, H + .028); bx(g, 'bolts', (x0, y + b - .02, z - .02), (x1, y + b + .02, z + .02), LT)
            x0, x1 = Y(sx, H - .002, H + .014); bx(g, 'plates', (x0, y - .06, 3.12), (x1, y + .06, 3.72), DK)                                                                        # 柱と梁を留める鉄の板
            for z in (3.22, 3.60): x0, x1 = Y(sx, H + .012, H + .032); bx(g, 'bolts', (x0, y - .02, z - .02), (x1, y + .02, z + .02), LT)
        k.prism(g, 'brace', [(-.07, y - sy * (H - .01), 2.16), (-.07, y - sy * (H - .01), 2.36), (-.07, y - sy * (H + .52), 2.885), (-.07, y - sy * (H + .72), 2.885)], (.14, 0, 0), paint(BR, 1))
    timber(g, 'beam', (-H - .002, -3.80, 3.40), (H + .002, 3.80, 3.80), W1, 243); timber(g, 'low_beam', (-.16, -(CY - H) - .01, 2.88), (.16, CY - H + .01, 3.04), W1)
    for s in (-1, 1): y0, y1 = Y(s, 3.80, 3.83); bx(g, 'beam_caps', (-H - .012, y0 - .06 if s > 0 else y0, 3.39), (H + .012, y1 if s > 0 else y1 + .06, 3.812), DK)
    for s in (1, -1):
        x0, x1 = Y(s, .165, .225); timber(g, 'board', (x0, -1.2, 3.02), (x1, 1.2, 3.40), W2, 77)
        for y in (-1.08, 1.04): x0, x1 = Y(s, .22, .236); bx(g, 'board_iron', (x0, y, 3.0), (x1, y + .045, 3.42), DK)
    info['ForestGate'] = dict(clear=round(min(abs(v[1]) for v in g.V if v[2] < 2.1), 3))

name = {'gates': 'StadiumGates', 'fence': 'StadiumFence', 'tower': 'StadiumTower', 'forest': 'ForestGate'}[SET] + '_Atlas.png'
meta_objs, atlas = k.export(OUT, objs, SET + '.mtl', name, open_ok)
meta = dict(set=SET, blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta_objs, atlas=dict(atlas, rows=cur[0], strips=len(zones)), info=info)
(OUT / f'counts_{SET}.json').write_text(json.dumps(meta, indent=1, sort_keys=True) + '\n', encoding='ascii', newline='\n')
for o in objs: m = meta_objs[o.name]; print(o.name, m['triangles'], m['triangles_by_part'], m['min_east_north_up'], m['max_east_north_up'])
print('rows', cur[0], 'of', k.AH, 'colours', atlas['colours'], info)
