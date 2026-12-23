# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その3c-4。東口の門 C を作り直す〔太い柱・デザインを変える・旗は1つ〕）：Claude Code が書いた。
# 東口の門の C2・C3 の 2つの版が共有する道具と部品（版ごとのスクリプト east_gate_c2.py・east_gate_c3.py が読む）。east_gate.py（その3c-3 の C）は、変えていない。
# - 形：Python の計算で閉じた立体（箱・角柱・回転体・斜めの角柱）を並べ、OBJ と PNG を自分で書き出す（Blender の機能は、形の点検 BMesh だけ）。
# - 軸：原型の座標は（東・北・上。m）。原点は門の中心（柵の線の上、地面）。OBJ は（−東, 上, 北）。Unity の OBJ の取り込みが左右を戻す（east_gate.py と同じ）。
# - 絵：自分の絵（EastGate2Atlas.png。512×512、1m＝64ドット。1材料1色・明暗4段）と、石だけは、北の門の柱と同じ絵（Steps.png。北側のつなぎの stair_kit.py の石の区画。1m＝32ドット）。
#   石の面は、別の OBJ（…Stone.obj）にして、Unity では北側のつなぎの材質（M_Sea2_NorthLinkKit）を使う。
# - 輪郭の線の形は作らない（縁は、絵の 1ドットの明暗と、面ごとの明暗の段と、形の厚み・へこみで見せる）。文字・数字・ロゴ・模様なし。実在の施設の形は写していない。
import argparse
from collections import Counter, defaultdict
from pathlib import Path
import binascii
import hashlib
import json
import math
import struct
import sys
import zlib

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'north_link'))
sys.dont_write_bytecode = True
import stair_kit as sk   # 石の区画の位置（CHARTS）と、石の絵の明暗（stone_tile）。Steps.png は作らない（今ある物を使う）

try:
    import bpy, bmesh
    INSIDE = True
except ImportError:
    INSIDE = False

DPM = 64                 # 設備：1m＝64ドット
SDPM = 32                # 石（Steps.png）：1m＝32ドット
AW = AH = 512            # 自分の絵
SW, SH = sk.W, sk.H      # Steps.png（512×512）

def out_dir(names):
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', required=True)
    args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:])
    out = Path(args.out).expanduser().resolve()
    out.mkdir(parents=True, exist_ok=True)
    if any((out / k).exists() for k in names):
        raise FileExistsError('Choose a fresh --out directory')
    return out

# ---------------- 色：1材料1色・明暗4段 ----------------
COLORS = [
    ('24282D', '363C43', '4E555D', '6E767F'),  # 0 鉄（暗い灰色。その3c-3 の C と同じ）：柱・梁・袖の柵・ポール・車止め
    ('8E8A7C', 'B6B1A1', 'D6D1C0', 'EDE9DB'),  # 1 無地の帯（明るい象牙色。C と同じ）：帯の板、車止めの輪
    ('0C4046', '145B62', '207880', '38979C'),  # 2 旗（青緑。C の旗 A と同じ）★
    ('50555B', '6D737A', '8D939A', 'B0B5BA'),  # 3 ボルトとナット（亜鉛めっきの灰色。C と同じ）
    ('4A161C', '6E2229', '92343A', 'B85A5C'),  # 4 えんじ色（待機所のテントと同じ）：差し色の細い帯 ★
]
PAL = [[bytes.fromhex(s) for s in row] for row in COLORS]
STEEL, IVORY, FLAG, BOLT, MAROON = range(5)

# ---------------- 自分の絵（行 0 が下。UV の原点と同じ） ----------------
pixels = [[PAL[STEEL][2] for u in range(AW)] for v in range(AH)]
def zone(x, y, w, h, fn, pad=2):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            pixels[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))
def cell(f, s): return (4 + 14 * s + 5, 4 + 14 * f + 5)       # 1色の区画（11×11）の中心
for f in range(len(COLORS)):
    for s in range(4):
        u, v = cell(f, s)
        zone(u - 5, v - 5, 11, 11, lambda x, y, f=f, s=s: PAL[f][s], 0)
# 旗の帯：1色×4段、8列ずつ、絵の縦いっぱい（どの v でも同じ色。v を SG_PixelWindLit の揺れの重みに使う）
FS_X = 448
for s in range(4):
    for v in range(AH):
        for i in range(8): pixels[v][FS_X + 8 * s + i] = PAL[FLAG][s]
# 箱の梁（C3）の正面と後ろの面：1区間 81×49 ドット（1.2633×0.76m）。上の縁 1ドット明るい、下の縁 1ドット暗い、区間の左右の端 1ドット暗い（板の継ぎ目）
BOXB = (90, 8, 81, 49)
zone(*BOXB, lambda x, y: PAL[STEEL][3] if y == BOXB[3] - 1 else PAL[STEEL][0] if y == 0 else PAL[STEEL][1] if x in (0, BOXB[2] - 1) else PAL[STEEL][2])
# 明るい無地の面（C3 の梁の正面。4.40×0.45m＝282×29 ドット）：縁 1ドット、上と左は 1段明るく、下と右は 1段暗く（浅い枠）
PANEL = (90, 64, 282, 29)
zone(*PANEL, lambda x, y: PAL[IVORY][3] if (y == PANEL[3] - 1 or x == 0) else PAL[IVORY][1] if (y == 0 or x == PANEL[2] - 1) else PAL[IVORY][2])
# 骨組みの梁（C2）の帯の板（4.32×0.50m＝277×32 ドット）：縁 1ドット、上は 1段明るく、下は 1段暗く
BOARD = (90, 104, 277, 32)
zone(*BOARD, lambda x, y: PAL[IVORY][3] if y == BOARD[3] - 1 else PAL[IVORY][1] if y == 0 else PAL[IVORY][2])
assert cell(4, 3)[0] + 6 < BOXB[0] and BOXB[0] + BOXB[2] + 2 < FS_X and PANEL[0] + PANEL[2] + 2 < FS_X and BOARD[0] + BOARD[2] + 2 < FS_X
assert BOXB[1] + BOXB[3] + 2 < PANEL[1] - 2 and PANEL[1] + PANEL[3] + 2 < BOARD[1] - 2 and BOARD[1] + BOARD[3] + 2 < AH

def chunk(tag, b): return struct.pack('>I', len(b)) + tag + b + struct.pack('>I', binascii.crc32(tag + b) & 0xffffffff)
def write_png(path):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(pixels))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', AW, AH, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))

# ---------------- ベクトル ----------------
def vsub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def vadd(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def vmul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def vdot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def vcross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def vlen(a): return math.sqrt(vdot(a, a))
def vunit(a): l = vlen(a); return (a[0] / l, a[1] / l, a[2] / l)

# ---------------- 形を集める ----------------
class Obj:
    """1つの OBJ（1つの絵）。shells は閉じた立体の数。faces は (頂点の番号 3つ, UV 3つ〔0〜1〕, 法線, 部品の名前)。"""
    def __init__(self, name, atlas):
        self.name, self.atlas = name, atlas            # atlas: 'own'（EastGate2Atlas）か 'steps'（Steps.png）
        self.V, self.F, self.counts = [], [], Counter()
        self.shells = 0

    def _tri(self, base, ids, uv, n, part):
        self.F.append(([base + i for i in ids], uv, n, part)); self.counts[part] += 1

    def shell(self, part, pts, polys, uvfn):
        """閉じた立体を 1つ足す。polys は頂点の番号の並び（向きは、立体の中心から外へ直す）。uvfn(pts, ids, n) は各頂点の UV（画素）。"""
        pts = [tuple(map(float, p)) for p in pts]; base = len(self.V); self.V.extend(pts); self.shells += 1
        center = tuple(sum(p[k] for p in pts) / len(pts) for k in range(3))
        size = (AW, AH) if self.atlas == 'own' else (SW, SH)
        for ids in polys:
            ids = list(ids)
            a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]
            n = vunit(vcross(vsub(b, a), vsub(c, a)))
            fc = tuple(sum(pts[i][k] for i in ids) / len(ids) for k in range(3))
            if vdot(n, vsub(fc, center)) < 0: ids.reverse(); n = vmul(n, -1)
            uv = uvfn(pts, ids, n)
            for (u, v) in uv: assert -0.5 <= u <= size[0] + 0.5 and -0.5 <= v <= size[1] + 0.5, (self.name, part, u, v)
            uv = [(u / size[0], v / size[1]) for u, v in uv]
            for j in range(1, len(ids) - 1):
                ii = (0, j, j + 1)
                self._tri(base, [ids[k] for k in ii], [uv[k] for k in ii], n, part)

    def shell_wound(self, part, pts, groups):
        """向きが作りで決まっている立体（回転体など）。groups: {uvfn: [polys]}。"""
        pts = [tuple(map(float, p)) for p in pts]; base = len(self.V); self.V.extend(pts); self.shells += 1
        size = (AW, AH) if self.atlas == 'own' else (SW, SH)
        for uvfn, polys in groups.items():
            for ids in polys:
                ids = list(ids)
                a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]
                n = vunit(vcross(vsub(b, a), vsub(c, a)))
                uv = [(u / size[0], v / size[1]) for u, v in uvfn(pts, ids, n)]
                for j in range(1, len(ids) - 1):
                    ii = (0, j, j + 1)
                    self._tri(base, [ids[k] for k in ii], [uv[k] for k in ii], n, part)

# ---------------- UV の作り方 ----------------
def shade(base, n): return max(0, min(3, base + (1 if n[2] > .45 else -1 if n[2] < -.45 else 0)))
def flat(f, base=2, by_normal=True):
    """1色の区画（面の長さ 1m＝2画素で、区画の中心のまわり。色はほぼ 1色）。by_normal：上向きは 1段明るく、下向きは 1段暗く。"""
    def fn(pts, ids, n):
        ax = max(range(3), key=lambda j: abs(n[j]))
        s = shade(base, n) if by_normal else base
        u0, v0 = cell(f, s)
        c = tuple(sum(pts[i][k] for i in ids) / len(ids) for k in range(3))
        return [(u0 + (pts[i][(ax + 1) % 3] - c[(ax + 1) % 3]) * 2, v0 + (pts[i][(ax + 2) % 3] - c[(ax + 2) % 3]) * 2) for i in ids]
    return fn
def by_side(fns):
    """面の向きで UV の作り方を分ける：fns = {'top','bottom','side'}（なければ side）。"""
    def fn(pts, ids, n):
        k = 'top' if n[2] > .45 else 'bottom' if n[2] < -.45 else 'side'
        return fns.get(k, fns['side'])(pts, ids, n)
    return fn
def metric(zone_rect, axis_u, axis_v, u0=0.0, v0=0.0, dpm=DPM):
    """面の実際の長さで UV（1m＝dpm 画素）：u は点の axis_u 成分 − u0、v は axis_v 成分 − v0。zone_rect の左下から。"""
    x, y, w, h = zone_rect
    def fn(pts, ids, n):
        return [(x + (pts[i][axis_u] - u0) * dpm, y + (pts[i][axis_v] - v0) * dpm) for i in ids]
    return fn

# ---------------- 形の部品 ----------------
def box_pts(lo, hi):
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    assert x1 > x0 and y1 > y0 and z1 > z0, (lo, hi)
    pts = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    polys = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return pts, polys
def box(o, part, lo, hi, uvfn):
    pts, polys = box_pts(lo, hi); o.shell(part, pts, polys, uvfn)
def prism(o, part, ring, delta, uvfn):
    """平らな多角形 ring を delta だけ押し出した、閉じた角柱（斜めの角柱にも使う）。"""
    m = len(ring); pts = list(ring) + [vadd(a, delta) for a in ring]
    sides = [(j, (j + 1) % m, (j + 1) % m + m, j + m) for j in range(m)]
    o.shell(part, pts, [list(range(m)), list(range(m, 2 * m))] + sides, uvfn)
def stacked(o, part, ring_at, levels, uvfns):
    """縦に重ねた輪（ring_at(z) が、その高さの多角形〔上から見て反時計回り〕）を、側面でつないだ閉じた立体。uvfns：区間ごとの UV（下と上のふたは、最初と最後）。"""
    rings = [ring_at(z) for z in levels]; m = len(rings[0])
    pts = [p for rg in rings for p in rg]
    groups = defaultdict(list)
    groups[uvfns[0]].append(list(range(m))[::-1])
    groups[uvfns[-1]].append(list(range(m * (len(rings) - 1), m * len(rings))))
    for k in range(len(rings) - 1):
        for j in range(m):
            groups[uvfns[k]].append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    o.shell_wound(part, pts, groups)
def loft(o, part, cx, cy, levels, sides, uvfns, rot=0.0):
    """縦の回転体（levels: [(z, r)]、uvfns: 区間ごと）。"""
    rings = [[(cx + r * math.cos(rot + 2 * math.pi * k / sides), cy + r * math.sin(rot + 2 * math.pi * k / sides), z) for k in range(sides)] for z, r in levels]
    pts = [p for rg in rings for p in rg]; m = sides
    groups = defaultdict(list)
    groups[uvfns[0]].append(list(range(m))[::-1])
    groups[uvfns[-1]].append(list(range(m * (len(rings) - 1), m * len(rings))))
    for k in range(len(rings) - 1):
        for j in range(m):
            groups[uvfns[k]].append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    o.shell_wound(part, pts, groups)
NUT_R, NUT_H = 0.016, 0.022
def hexnut(o, part, x, y, z0):
    prism(o, part, [(x + NUT_R * math.cos(math.radians(30 + 60 * k)), y + NUT_R * math.sin(math.radians(30 + 60 * k)), z0) for k in range(6)], (0, 0, NUT_H), flat(BOLT))

# ---------------- 石（Steps.png の石の区画。北の門の柱と同じ絵。1m＝32ドット） ----------------
SIDE, UPPER = sk.CHARTS['side'], sk.CHARTS['upper']
COURSE = 9                                       # 石の段（9ドット＝0.28125m）。side の区画の目地は v % 9 == 5、縦の目地は (u + (v // 9) * 13) % 27 == 0
def stone_side(axis_u, u0, z0, split=None):
    """石の縦の面：u は面に沿う長さ、v は地面（z0）からの高さ（1m＝32ドット）。split：(区画の高さの上限 m) を超える所は、目地の位相を保って区画の下の方へ移す。"""
    x, y, w, h = SIDE
    def fn(pts, ids, n):
        out = []
        top = max(pts[i][2] for i in ids) - z0; bot = min(pts[i][2] for i in ids) - z0
        shift_v = shift_u = 0
        if split is not None and bot >= split - 1e-9:
            k = int((bot * SDPM - 6) // COURSE)          # 下の 6行（暗い段）を避けて、COURSE の倍数だけ下げる
            shift_v = k * COURSE; shift_u = (k * 13) % 27
        for i in ids:
            p = pts[i]
            ua = abs(p[axis_u] - u0) if axis_u is not None else 0.0
            out.append((x + ua * SDPM + shift_u, y + (p[2] - z0) * SDPM - shift_v))
        for (u, v) in out: assert x - 1e-6 <= u <= x + w + 1e-6 and y - 1e-6 <= v <= y + h + 1e-6, ('stone side chart', u - x, v - y)
        return out
    return fn
def stone_block(o, part, x0, x1, y0, y1, z0, z1, split_at=None):
    """石の箱（縦の面は side、上は upper、下は side の 1点）。split_at：この高さ（m。z0 から）で、縦の面を分ける（区画の高さ 2.75m を超える柱）。"""
    levels = [z0] + ([z0 + split_at] if split_at is not None and z1 - z0 > split_at else []) + [z1]
    ring = lambda z: [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
    rings = [ring(z) for z in levels]; m = 4
    pts = [p for rg in rings for p in rg]
    groups = defaultdict(list)
    def bottom(pts, ids, n): x, y, w, h = SIDE; return [(x + 1, y + 1)] * len(ids)        # 見えない下の面：暗い段の 1点
    def top(pts, ids, n):                                                                 # 上の面：upper の区画（1m＝32ドット。縁の明るい行 v=0 を、北の縁に）
        x, y, w, h = UPPER
        return [(x + (pts[i][0] - x0) * SDPM, y + (y1 - pts[i][1]) * SDPM) for i in ids]
    groups[bottom].append([0, 3, 2, 1])
    top_ids = list(range(m * (len(rings) - 1), m * len(rings)))
    groups[top].append(top_ids)
    for k in range(len(rings) - 1):
        for j in range(m):
            q = (k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j)
            axis_u = 0 if j in (0, 2) else 1                       # 南北の面（j 0・2）は東西に沿う、東西の面（j 1・3）は南北に沿う
            u0 = x0 if axis_u == 0 else y0
            groups[stone_side(axis_u, u0, z0, split_at)].append(q)
    o.shell_wound(part, pts, groups)

# ---------------- 2つの版が共有する部品：旗のポール 1・旗 1・車止め ----------------
POLE_R, POLE_H = 0.045, 6.00          # 8角・角の間 9cm（平らな面の間 8.3cm）。C は 7cm
POLE_PLATE = 0.22
FLAG_L, FLAG_H, FLAG_T = 1.20, 0.80, 0.012
FLAG_TOP = 5.85
FLAG_OFF = 0.055                      # 旗の端とポールの軸
FLAG_SEG, FLAG_WAVE = 6, 0.05
BOL_R, BOL_H = 0.08, 0.80             # 車止め：8角・角の間 0.16（C は 0.12）

def pole(o):
    box(o, 'plate', (-POLE_PLATE / 2, -POLE_PLATE / 2, 0.0), (POLE_PLATE / 2, POLE_PLATE / 2, 0.02), flat(STEEL, 1))
    for bx in (-0.08, 0.08):
        for by in (-0.08, 0.08): hexnut(o, 'nuts', bx, by, 0.02)
    st = flat(STEEL, 2); dk = flat(STEEL, 1); lt = flat(STEEL, 3)
    loft(o, 'pole', 0.0, 0.0, [(0.02, 0.065), (0.12, 0.065), (0.12, POLE_R), (POLE_H, POLE_R), (POLE_H, 0.055), (POLE_H + 0.025, 0.055), (POLE_H + 0.07, 0.014)], 8,
         [dk, dk, st, st, lt, lt], rot=math.pi / 8)
    for zc in (FLAG_TOP - 0.03, FLAG_TOP - FLAG_H):
        box(o, 'clips', (-0.009, POLE_R * math.cos(math.pi / 8), zc), (0.009, FLAG_OFF, zc + 0.03), flat(BOLT))

def flag(o):
    """旗（止まった形は、ゆるい波）。+y（北）へ。v はポールの側 0 → 先 1（SG_PixelWindLit の揺れの重み）。"""
    pts = []
    for k in range(FLAG_SEG + 1):
        t = k / FLAG_SEG; y = FLAG_OFF + FLAG_L * t; x = FLAG_WAVE * math.sin(1.8 * math.pi * t)
        for (dx, z) in ((-FLAG_T / 2, FLAG_TOP - FLAG_H), (FLAG_T / 2, FLAG_TOP - FLAG_H), (FLAG_T / 2, FLAG_TOP), (-FLAG_T / 2, FLAG_TOP)):
            pts.append((x + dx, y, z))
    polys = [[0, 1, 2, 3], [4 * FLAG_SEG + i for i in range(4)]]
    for k in range(FLAG_SEG):
        a = 4 * k; b = a + 4
        for j in range(4): polys.append((a + j, a + (j + 1) % 4, b + (j + 1) % 4, b + j))
    pts = [tuple(map(float, p)) for p in pts]; base = len(o.V); o.V.extend(pts); o.shells += 1
    for ids in polys:
        ids = list(ids)
        a, b, cc = pts[ids[0]], pts[ids[1]], pts[ids[2]]
        n = vunit(vcross(vsub(b, a), vsub(cc, a)))
        fc = tuple(sum(pts[i][k] for i in ids) / 4 for k in range(3))
        k0 = min(ids) // 4; k1 = max(ids) // 4
        if k0 == k1: ref = (0.0, -1.0 if k0 == 0 else 1.0, 0.0)
        else:
            sec = tuple(sum(pts[4 * kk + j][q] for kk in (k0, k1) for j in range(4)) / 8 for q in range(3))
            ref = vsub(fc, sec)
        if vdot(n, ref) < 0: ids.reverse(); n = vmul(n, -1)
        s = 3 if n[2] > .45 else 1 if n[2] < -.45 else 2
        u = FS_X + 8 * s + 4
        uv = [(u / AW, (pts[i][1] - FLAG_OFF) / FLAG_L) for i in ids]
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            o._tri(base, [ids[q] for q in ii], [uv[q] for q in ii], n, 'flag')

def bollard(o):
    dk, st, lt, ring = flat(STEEL, 1), flat(STEEL, 2), flat(STEEL, 3), flat(IVORY, 2)
    loft(o, 'bollard', 0.0, 0.0, [(0.0, 0.095), (0.014, 0.095), (0.014, BOL_R), (0.60, BOL_R), (0.66, BOL_R), (BOL_H - 0.045, BOL_R), (BOL_H - 0.012, 0.06), (BOL_H, 0.025)], 8,
         [dk, dk, st, ring, st, lt, lt], rot=math.pi / 8)

# ---------------- 袖の柵（柱・台座の外の面 → 門の外の端 3.80。棒は 5cm） ----------------
OUTER = 3.80
SIDE_BAR = 0.05
def side_panel(o, y_face, height, top_rail):
    """y_face：柱・台座の外の面（北の側の +y。南は鏡に）。height：端の柱の高さ。top_rail：(下, 上) の高さ。"""
    st = flat(STEEL, 2)
    for sy in (-1, 1):
        e0, e1 = OUTER - 0.05, OUTER                         # 端の柱（5cm 角）
        def Y(a, b): return (min(sy * a, sy * b), max(sy * a, sy * b))
        ya, yb = Y(e0, e1); box(o, 'side_post', (-0.025, ya, 0.0), (0.025, yb, height), st)
        ya, yb = Y(y_face, e0)
        box(o, 'side_rails', (-0.02, ya, top_rail[0]), (0.02, yb, top_rail[1]), st)
        box(o, 'side_rails', (-0.02, ya, 0.10), (0.02, yb, 0.14), st)
        yc = (y_face + e0) / 2                               # 棒 1本（柱と端の柱の間のまん中）
        ya, yb = Y(yc - SIDE_BAR / 2, yc + SIDE_BAR / 2)
        box(o, 'side_bars', (-SIDE_BAR / 2, ya, 0.14), (SIDE_BAR / 2, yb, top_rail[0]), st)
    return (e0 - y_face - SIDE_BAR) / 2                      # 棒と柱・棒と端の柱のすき間（m）

# ---------------- 書き出し ----------------
def objxyz(p): return (-p[0], p[2], p[1])
def num(x): return '%.8f' % (x if abs(x) >= 0.5e-8 else 0.0)
def fmt(v): return ' '.join(num(k) for k in v)

def export(out, objs, mtl_name, atlas_name, open_ok=()):
    """open_ok：見えない面を省いた（閉じていない）形の名前。柵のように、たくさん並べる物だけ。"""
    meta = {}
    for o in objs:
        mat = 'EastGate2' if o.atlas == 'own' else 'Steps'
        lines = [f'# original fictional town stadium east gate part ({o.name}), metres, Y up, OBJ = (-east, up, north)', f'mtllib {mtl_name}', f'o {o.name}']
        lines.extend('v ' + fmt(objxyz(p)) for p in o.V)
        for f in o.F: lines.extend('vt ' + fmt(uv) for uv in f[1])
        lines.extend('vn ' + fmt(objxyz(f[2])) for f in o.F)
        lines.append('s off'); lines.append(f'usemtl {mat}')
        edges = Counter()
        for k, (tri, st, norm, part) in enumerate(o.F):
            a, b, c = (o.V[t] for t in tri)
            cr = vcross(vsub(b, a), vsub(c, a))
            assert vlen(cr) > 1e-12 and vdot(cr, norm) > 0, (o.name, part)
            p, q = (st[1][0] - st[0][0], st[1][1] - st[0][1]), (st[2][0] - st[0][0], st[2][1] - st[0][1])
            for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
            lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
        open_edges = sum(1 for (a, b), cnt in edges.items() if cnt != 1 or edges[(b, a)] != 1)
        assert open_edges == 0 or o.name in open_ok, (o.name, open_edges)
        path = out / f'{o.name}.obj'
        path.write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
        lo = [min(v[i] for v in o.V) for i in range(3)]; hi = [max(v[i] for v in o.V) for i in range(3)]
        meta[o.name] = dict(atlas=o.atlas, triangles=len(o.F), shells=o.shells, triangles_by_part=dict(sorted(o.counts.items())), open_edges=open_edges,
                            min_east_north_up=[round(x, 5) for x in lo], max_east_north_up=[round(x, 5) for x in hi],
                            sha256=hashlib.sha256(path.read_bytes()).hexdigest())
    (out / mtl_name).write_text(f'newmtl EastGate2\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd {atlas_name}\n\nnewmtl Steps\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd Steps.png\n', encoding='ascii', newline='\n')
    write_png(out / atlas_name)
    if INSIDE:
        for o in objs:
            me = bpy.data.meshes.new(o.name); me.from_pydata(o.V, [], [f[0] for f in o.F]); me.update()
            assert not me.validate(verbose=False), 'repair ' + o.name
            bm = bmesh.new()
            try:
                bm.from_mesh(me)
                if o.name in open_ok: continue
                assert all(e.is_manifold and e.is_contiguous for e in bm.edges), 'bad edge ' + o.name
                assert bm.calc_volume(signed=True) > 0, 'inside out ' + o.name
                meta[o.name]['bmesh'] = dict(manifold=True, volume_m3=round(bm.calc_volume(signed=True), 6), loose_parts=o.shells)
            finally: bm.free()
    atlas = dict(size=[AW, AH], dots_per_m=DPM, colours=len({px for row in pixels for px in row}), palette_srgb=COLORS,
                 sha256=hashlib.sha256((out / atlas_name).read_bytes()).hexdigest(), stone='Steps.png (north_link/stair_kit.py, 1m = 32 dots), not written here')
    return meta, atlas

def mark_east(o, zlo, zhi, yhalf):
    """左右の印：高さ zlo〜zhi、門の軸から yhalf 以内の頂点の、東西の範囲のまん中（m。正なら東＝門の外。頂点の数の重みによらない）。Unity の点検で、置いたあとの値と比べる。"""
    vs = [v for v in o.V if zlo < v[2] < zhi and abs(v[1]) < yhalf]
    return round((min(v[0] for v in vs) + max(v[0] for v in vs)) / 2, 6), len(vs)
