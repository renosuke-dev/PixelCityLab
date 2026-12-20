# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その3c-3 A。東口の門を C〔鉄のフレーム〕で作り直す）：Claude Code が書いた。
# 架空の、町の小さな競技場の東口の門の「原型」。鉄の四角い柱 2本と梁、梁の下の無地の帯（文字・数字・ロゴ・模様なし）、
# 柱と柵の間をふさぐ袖の柵、旗のポール（旗は無地の 2色。止まった形）、車止め。実在の施設の形は写していない。
# 置く位置・門の中心・扉（北側のつなぎの GateDoorStadium を流用）は、Unity の C#（Dan2EastSide）が持つ。
# 作り方は ../waiting_area/waiting_props.py と同じ流れ：Python の計算で閉じた角柱を並べ、OBJ と PNG を自分で書き出す（Blender の機能は、形の点検 BMesh だけ）。
# 軸は ../north_link/stair_kit.py と同じ：原型の座標は（東・北・上。m）、OBJ は（−東, 上, 北）。Unity の OBJ の取り込みが左右を戻す。
# 輪郭の線の形は作らない（縁は、絵の 1ドットの明暗と、形の厚み・へこみで見せる）。1m＝64ドット。1材料1色・明暗4段。
# 旗の絵の座標：v は旗の長さの向き（ポールの側 0 → 先 1）。旗の色は、絵の縦いっぱいの帯（どの v でも同じ色）なので、
#   v を、風のシェーダー（SG_PixelWindLit。揺れの重みを UV の v で取る）の重みに使える（2026-12-20 追記の指示：本人の決定「イとウ」）。
"""Create the original, fictional east gate (steel frame) parts for the town stadium.
blender -b --factory-startup --python-exit-code 1 -P east_gate.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files. No text, digits, logos or patterns anywhere.
"""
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

try:
    import bpy, bmesh
    INSIDE = True
except ImportError:
    INSIDE = False

ap = argparse.ArgumentParser()
ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:])
out = Path(args.out).expanduser().resolve()
out.mkdir(parents=True, exist_ok=True)
OBJS = ('EastGateFrame', 'EastGatePole', 'EastGateFlagA', 'EastGateFlagB', 'EastGateBollard')
NAMES = tuple(f'{o}.obj' for o in OBJS) + ('EastGate.mtl', 'EastGateAtlas.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError('Choose a fresh --out directory')

DPM = 64  # dots per metre (equipment rule)

# ---------------- sizes (metres). x = east (outside of the stadium), y = north, z = up. Origin: gate centre on the fence line, at the ground ----------------
CLEAR = 5.50                      # clear width between the pillar inner faces (unchanged from the old gate)
PS = 0.25                         # pillar section (square)
PH = 4.20                         # pillar height (top = beam bottom)
BH = 22 / DPM                     # beam height 0.34375 (22 dots)
BD = 0.30                         # beam depth (east-west). Proud of the pillars by 2.5 cm on both faces
BO = 0.30                         # beam overhang beyond the pillar outer faces
OUTER = 3.80                      # gate outer half width at the fence line (= SeasideCompact.GateOuterHalf 0.95 unit). The fence end post face is 1.6 cm further
PLATE_T, PLATE_LIP = 0.02, 0.06   # pillar base plate thickness, lip beyond the pillar (east, west and outer side; flush with the inner face)
NUT_R, NUT_H = 0.013, 0.018       # hex nut (across corners), height
BAND_W, BAND_H, BAND_T = 3.60, 0.60, 0.03   # plain band board (no text)
BAND_RIM, BAND_RIM_D = 0.04, 0.06           # steel rim round the band (width in the face, depth)
BAND_TOP = PH - 0.04                         # band rim top (hangers 4 cm up to the beam)
BAND_EAST = 0.03                             # band centre is 3 cm to the east (outside): the left-right mark checked after the Unity import
SIDE_H = 1.00                     # side panel (closes pillar -> fence): same height as the stadium fence
SIDE_BAR = 0.016
POLE_R, POLE_H = 0.035, 6.00      # flag pole (8 sides), top of the tube
FLAG_L, FLAG_H, FLAG_T = 1.20, 0.80, 0.012
FLAG_TOP = 5.85
FLAG_OFF = 0.045                  # flag edge from the pole axis
FLAG_SEG, FLAG_WAVE = 6, 0.05     # static wave: x = FLAG_WAVE * sin(1.8 pi t)
BOL_R, BOL_H = 0.06, 0.80         # bollard (8 sides, diameter 0.12 across corners)

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('24282D', '363C43', '4E555D', '6E767F'),  # 0 steel (dark grey, a little blue): frame, side panels, poles, bollards
    ('8E8A7C', 'B6B1A1', 'D6D1C0', 'EDE9DB'),  # 1 band (plain light ivory): the band board, a ring on the bollards
    ('0C4046', '145B62', '207880', '38979C'),  # 2 flag A (teal)
    ('1B2C5C', '293F7C', '3A559D', '5470BC'),  # 3 flag B (blue)
    ('50555B', '6D737A', '8D939A', 'B0B5BA'),  # 4 bolts and nuts (galvanised)
]
pal = [[bytes.fromhex(s) for s in row] for row in colors]

# ---------------- atlas 256 x 256 (row 0 = bottom, like the UV origin) ----------------
AW = AH = 256
pixels = [[pal[0][2] for u in range(AW)] for v in range(AH)]
def zone(img, x, y, w, h, fn, pad=2):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))
def cell(f, s): return (4 + 14 * s + 5, 4 + 14 * f + 5)
for f in range(len(colors)):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 5, v - 5, 11, 11, lambda x, y, f=f, s=s: pal[f][s], 0)
# pillar faces: 16 columns across the 0.25 m face, the two vertical edges one step lighter (the rounded corners of a square hollow section)
PU = (80, 8, 16, 8)
zone(pixels, *PU, lambda x, y: pal[0][3] if x in (0, 15) else pal[0][2])
# beam front and back: 22 rows across the beam height, the top edge lighter, the bottom edge darker
BV = (110, 8, 8, 22)
zone(pixels, *BV, lambda x, y: pal[0][3] if y == 21 else pal[0][1] if y == 0 else pal[0][2])
# flag strips: 2 colours x 4 steps, 8 columns each, the whole height (any v gives the same colour)
FS_X = 192
for c in range(2):
    for s in range(4):
        x0 = FS_X + 8 * (c * 4 + s)
        for v in range(AH):
            for i in range(8): pixels[v][x0 + i] = pal[2 + c][s]
assert cell(4, 3)[0] + 6 < PU[0] and PU[0] + PU[2] + 2 < BV[0] and BV[0] + BV[2] + 2 < FS_X

def chunk(tag, b): return struct.pack('>I', len(b)) + tag + b + struct.pack('>I', binascii.crc32(tag + b) & 0xffffffff)
def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
write_png(out / 'EastGateAtlas.png', pixels, AW, AH)

# ---------------- shapes ----------------
def vsub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def vadd(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def vmul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def vdot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def vcross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def vlen(a): return math.sqrt(vdot(a, a))
def vunit(a): l = vlen(a); return (a[0] / l, a[1] / l, a[2] / l)

OB = {o: dict(V=[], F=[], counts=Counter()) for o in OBJS}
CUR = None

def shade(base, n): return max(0, min(3, base + (1 if n[2] > .45 else -1 if n[2] < -.45 else 0)))

def face_uv(style, pts, ids, n, center):
    """UV (pixels) of each corner of one face."""
    kind = style[0]
    ax = max(range(3), key=lambda j: abs(n[j]))
    out_uv = []
    if kind == 'pillar' and ax != 2:           # vertical faces: across the width (16 columns), v constant
        h = 1 if ax == 0 else 0                # horizontal axis in this face
        lo = min(pts[i][h] for i in ids); hi = max(pts[i][h] for i in ids)
        for i in ids: out_uv.append((PU[0] + (pts[i][h] - lo) / (hi - lo) * PU[2], PU[1] + PU[3] / 2))
        return out_uv
    if kind == 'beam' and ax == 0:             # front and back: across the height (22 rows), u constant
        lo = min(pts[i][2] for i in ids); hi = max(pts[i][2] for i in ids)
        for i in ids: out_uv.append((BV[0] + BV[2] / 2, BV[1] + (pts[i][2] - lo) / (hi - lo) * BV[3]))
        return out_uv
    if kind == 'flag':                         # v: along the flag (pole side 0 -> free end 1); u: the strip of the colour and step
        c = style[1]; s = 3 if n[2] > .45 else 1 if n[2] < -.45 else 2
        u = FS_X + 8 * (c * 4 + s) + 4
        for i in ids: out_uv.append((u, (pts[i][1] - FLAG_Y0) / FLAG_L * AH))
        return out_uv
    f, base = (0, 2) if kind in ('pillar', 'beam') else (style[1], style[2])
    if kind in ('pillar', 'beam'): base = 3 if n[2] > .45 else 1 if n[2] < -.45 else 2
    u, v = cell(f, shade(base, n) if kind == 'sw' else base)
    for i in ids:
        p = pts[i]
        out_uv.append((u + (p[(ax + 1) % 3] - center[(ax + 1) % 3]) * 2, v + (p[(ax + 2) % 3] - center[(ax + 2) % 3]) * 2))
    return out_uv

def add(part, points, polys, style):
    V, F, counts = OB[CUR]['V'], OB[CUR]['F'], OB[CUR]['counts']
    pts = [tuple(map(float, p)) for p in points]; base = len(V); V.extend(pts)
    center = tuple(sum(p[k] for p in pts) / len(pts) for k in range(3))
    for ids in polys:
        ids = list(ids)
        a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]
        n = vunit(vcross(vsub(b, a), vsub(c, a)))
        fc = tuple(sum(pts[i][k] for i in ids) / len(ids) for k in range(3))
        if vdot(n, vsub(fc, center)) < 0: ids.reverse(); n = vmul(n, -1)
        uv = face_uv(style, pts, ids, n, center)
        for (u, v) in uv: assert -0.5 <= u <= AW + 0.5 and -0.5 <= v <= AH + 0.5, (part, style, u, v)
        uv = [(u / AW, v / AH) for u, v in uv]
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n, part))
            counts[part] += 1

def prism(part, ring, delta, style):
    m = len(ring); pts = list(ring) + [vadd(a, delta) for a in ring]
    sides = [(j, (j + 1) % m, (j + 1) % m + m, j + m) for j in range(m)]
    add(part, pts, [list(range(m)), list(range(m, m * 2))] + sides, style)

def box(part, lo, hi, style):
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    assert x1 > x0 and y1 > y0 and z1 > z0, part
    prism(part, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0), style)

def loft(part, cx, cy, levels, sides, styles, rot=0.0):
    """Closed vertical body of revolution (rings of `sides` corners). levels: [(z, r)], styles: one per segment."""
    rings = [[(cx + r * math.cos(rot + 2 * math.pi * k / sides), cy + r * math.sin(rot + 2 * math.pi * k / sides), z) for k in range(sides)] for z, r in levels]
    pts = [p for rg in rings for p in rg]; m = sides
    # the winding gives the outward side by construction: rings counter-clockwise from above, quads (k j, k j+1, k+1 j+1, k+1 j)
    # -> side faces point away from the axis, a ring step inward at one height points up, outward points down. Bottom cap reversed, top cap as is
    groups = defaultdict(list)
    groups[styles[0]].append(list(range(m))[::-1])
    groups[styles[-1]].append(list(range(m * (len(rings) - 1), m * len(rings))))
    for k in range(len(rings) - 1):
        for j in range(m):
            groups[styles[k]].append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    add_shared(part, pts, groups)

def add_shared(part, pts, groups):
    """Like add(), but faces of different styles share one vertex list (so the part is one closed shell). Faces keep their winding."""
    V, F, counts = OB[CUR]['V'], OB[CUR]['F'], OB[CUR]['counts']
    base = len(V); V.extend(pts)
    for style, polys in groups.items():
        for ids in polys:
            ids = list(ids)
            a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]
            n = vunit(vcross(vsub(b, a), vsub(c, a)))
            fc = tuple(sum(pts[i][k] for i in ids) / len(ids) for k in range(3))
            uv = face_uv(style, pts, ids, n, fc)
            uv = [(u / AW, v / AH) for u, v in uv]
            for j in range(1, len(ids) - 1):
                ii = (0, j, j + 1)
                F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n, part))
                counts[part] += 1

def hexnut(part, x, y, z0):
    prism(part, [(x + NUT_R * math.cos(math.radians(30 + 60 * k)), y + NUT_R * math.sin(math.radians(30 + 60 * k)), z0) for k in range(6)], (0, 0, NUT_H), ('sw', 4, 2))

STEEL = ('sw', 0, 2)
# ---- frame: two pillars (base plate, nuts), beam, band (steel rim, plain board, hangers), side panels ----
CUR = 'EastGateFrame'
for sy in (-1, 1):
    y_in, y_out = sy * CLEAR / 2, sy * (CLEAR / 2 + PS)
    ya, yb = min(y_in, y_out), max(y_in, y_out)
    # plate: flush with the inner face (nothing enters the clear width), lips east, west and outside
    pa, pb = (ya, yb + PLATE_LIP) if sy > 0 else (ya - PLATE_LIP, yb)
    box('plates', (-PS / 2 - PLATE_LIP, pa, 0.0), (PS / 2 + PLATE_LIP, pb, PLATE_T), ('sw', 0, 1))
    box('pillars', (-PS / 2, ya, PLATE_T), (PS / 2, yb, PH), ('pillar',))
    for bx in (-PS / 2 - PLATE_LIP / 2, PS / 2 + PLATE_LIP / 2):
        for by in (y_in + sy * 0.04, y_out + sy * PLATE_LIP / 2):
            hexnut('nuts', bx, by, PLATE_T)
    # side panel: pillar outer face -> OUTER (top and bottom rails, the end post, 5 bars)
    s0, s1 = sorted((y_out, sy * OUTER))
    e0, e1 = (s1 - 0.04, s1) if sy > 0 else (s0, s0 + 0.04)            # end post (4 cm) at the fence side
    r0, r1 = (s0, e0) if sy > 0 else (e1, s1)                            # rails between the pillar and the end post
    box('side_post', (-0.02, e0, 0.0), (0.02, e1, SIDE_H), STEEL)
    box('side_rails', (-0.015, r0, SIDE_H - 0.05), (0.015, r1, SIDE_H - 0.01), STEEL)
    box('side_rails', (-0.015, r0, 0.10), (0.015, r1, 0.14), STEEL)
    for k in range(1, 6):
        yc = r0 + (r1 - r0) * k / 6
        box('side_bars', (-SIDE_BAR / 2, yc - SIDE_BAR / 2, 0.14), (SIDE_BAR / 2, yc + SIDE_BAR / 2, SIDE_H - 0.05), STEEL)
yb_end = CLEAR / 2 + PS + BO
box('beam', (-BD / 2, -yb_end, PH), (BD / 2, yb_end, PH + BH), ('beam',))
# band: steel rim (4 boxes), plain board recessed 1.5 cm behind the rim faces, 2 hangers up to the beam
bx0, bx1 = BAND_EAST - BAND_RIM_D / 2, BAND_EAST + BAND_RIM_D / 2
bz0, bz1 = BAND_TOP - BAND_H, BAND_TOP
box('band_rim', (bx0, -BAND_W / 2, bz1 - BAND_RIM), (bx1, BAND_W / 2, bz1), STEEL)
box('band_rim', (bx0, -BAND_W / 2, bz0), (bx1, BAND_W / 2, bz0 + BAND_RIM), STEEL)
box('band_rim', (bx0, -BAND_W / 2, bz0 + BAND_RIM), (bx1, -BAND_W / 2 + BAND_RIM, bz1 - BAND_RIM), STEEL)
box('band_rim', (bx0, BAND_W / 2 - BAND_RIM, bz0 + BAND_RIM), (bx1, BAND_W / 2, bz1 - BAND_RIM), STEEL)
box('band_board', (BAND_EAST - BAND_T / 2, -BAND_W / 2 + BAND_RIM, bz0 + BAND_RIM), (BAND_EAST + BAND_T / 2, BAND_W / 2 - BAND_RIM, bz1 - BAND_RIM), ('sw', 1, 2))
for hy in (-1.30, 1.30):
    box('hangers', (BAND_EAST - 0.02, hy - 0.02, bz1), (BAND_EAST + 0.02, hy + 0.02, PH), STEEL)

# ---- flag pole: base plate, nuts, collar, 8-sided tube, finial, two clips toward +y (north) ----
CUR = 'EastGatePole'
box('plate', (-0.10, -0.10, 0.0), (0.10, 0.10, PLATE_T), ('sw', 0, 1))
for bx in (-0.07, 0.07):
    for by in (-0.07, 0.07): hexnut('nuts', bx, by, PLATE_T)
loft('pole', 0.0, 0.0, [(PLATE_T, 0.05), (0.10, 0.05), (0.10, POLE_R), (POLE_H, POLE_R), (POLE_H, 0.045), (POLE_H + 0.02, 0.045), (POLE_H + 0.06, 0.012)], 8,
     [('sw', 0, 1), ('sw', 0, 1), ('sw', 0, 2), ('sw', 0, 2), ('sw', 0, 3), ('sw', 0, 3)], rot=math.pi / 8)
for zc in (FLAG_TOP - 0.03, FLAG_TOP - FLAG_H):   # from the pole's flat north face (apothem) to the flag's pole edge: touching, not entering
    box('clips', (-0.008, POLE_R * math.cos(math.pi / 8), zc), (0.008, FLAG_OFF, zc + 0.03), ('sw', 4, 2))

# ---- flags (static wave, plain colour). One closed thin shell along +y ----
FLAG_Y0 = FLAG_OFF
for name, c in (('EastGateFlagA', 0), ('EastGateFlagB', 1)):
    CUR = name
    pts = []
    for k in range(FLAG_SEG + 1):
        t = k / FLAG_SEG; y = FLAG_Y0 + FLAG_L * t; x = FLAG_WAVE * math.sin(1.8 * math.pi * t)
        for (dx, z) in ((-FLAG_T / 2, FLAG_TOP - FLAG_H), (FLAG_T / 2, FLAG_TOP - FLAG_H), (FLAG_T / 2, FLAG_TOP), (-FLAG_T / 2, FLAG_TOP)):
            pts.append((x + dx, y, z))
    polys = [[0, 1, 2, 3], [4 * FLAG_SEG + i for i in range(4)]]
    for k in range(FLAG_SEG):
        a = 4 * k; b = a + 4
        for j in range(4): polys.append((a + j, a + (j + 1) % 4, b + (j + 1) % 4, b + j))
    # outward for a thin bent sheet: per face, compare with the local section centre
    V, F, counts = OB[CUR]['V'], OB[CUR]['F'], OB[CUR]['counts']
    base = len(V); V.extend(pts)
    for ids in polys:
        ids = list(ids)
        a, b, cc = pts[ids[0]], pts[ids[1]], pts[ids[2]]
        n = vunit(vcross(vsub(b, a), vsub(cc, a)))
        fc = tuple(sum(pts[i][k] for i in ids) / 4 for k in range(3))
        k0 = min(ids) // 4; k1 = max(ids) // 4
        if k0 == k1: ref = (0.0, -1.0 if k0 == 0 else 1.0, 0.0)          # end caps: the pole end faces -y, the free end +y
        else:
            sec = tuple(sum(pts[4 * kk + j][q] for kk in (k0, k1) for j in range(4)) / 8 for q in range(3))
            ref = vsub(fc, sec)
        if vdot(n, ref) < 0: ids.reverse(); n = vmul(n, -1)
        uv = [(u / AW, v / AH) for u, v in face_uv(('flag', c), pts, ids, n, fc)]
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            F.append(([base + ids[q] for q in ii], [uv[q] for q in ii], n, 'flag'))
            counts['flag'] += 1

# ---- bollard: flange, body, a plain ring of the band colour, body, rounded cap ----
CUR = 'EastGateBollard'
loft('bollard', 0.0, 0.0, [(0.0, 0.075), (0.012, 0.075), (0.012, BOL_R), (0.60, BOL_R), (0.65, BOL_R), (BOL_H - 0.04, BOL_R), (BOL_H - 0.01, 0.045), (BOL_H, 0.02)], 8,
     [('sw', 0, 1), ('sw', 0, 1), ('sw', 0, 2), ('sw', 1, 2), ('sw', 0, 2), ('sw', 0, 3), ('sw', 0, 3)], rot=math.pi / 8)

# ---------------- export: OBJ per object, one shared material, flat per-face normals, axis like stair_kit ----------------
def objxyz(p): return (-p[0], p[2], p[1])     # determinant +1; Unity's OBJ import mirrors X back to (east, up, north)
def num(x): return '%.8f' % (x if abs(x) >= 0.5e-8 else 0.0)
def fmt(v): return ' '.join(num(k) for k in v)
meta_objs = {}
for name in OBJS:
    V, F, counts = OB[name]['V'], OB[name]['F'], OB[name]['counts']
    lines = [f'# original fictional town stadium east gate part ({name}), metres, Y up, OBJ = (-east, up, north)', 'mtllib EastGate.mtl', f'o {name}']
    lines.extend('v ' + fmt(objxyz(p)) for p in V)
    for f in F: lines.extend('vt ' + fmt(uv) for uv in f[1])
    lines.extend('vn ' + fmt(objxyz(f[2])) for f in F)
    lines.append('s off'); lines.append('usemtl EastGate')
    edges = Counter(); shells = defaultdict(float)
    for k, (tri, st, norm, part) in enumerate(F):
        a, b, c = (V[t] for t in tri)
        cr = vcross(vsub(b, a), vsub(c, a))
        assert vlen(cr) > 1e-12 and vdot(cr, norm) > 0, (name, part)
        p, q = (st[1][0] - st[0][0], st[1][1] - st[0][1]), (st[2][0] - st[0][0], st[2][1] - st[0][1])
        for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
        lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
    open_edges = sum(1 for (a, b), cnt in edges.items() if cnt != 1 or edges[(b, a)] != 1)
    assert open_edges == 0, (name, open_edges)
    (out / f'{name}.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
    lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
    meta_objs[name] = dict(triangles=len(F), triangles_by_part=dict(sorted(counts.items())), open_edges=open_edges,
                           min_east_north_up=[round(x, 5) for x in lo], max_east_north_up=[round(x, 5) for x in hi],
                           sha256=hashlib.sha256((out / f'{name}.obj').read_bytes()).hexdigest())
(out / 'EastGate.mtl').write_text('newmtl EastGate\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd EastGateAtlas.png\n', encoding='ascii', newline='\n')

# ---------------- Blender check (BMesh): no repair needed, manifold and contiguous edges, positive volume per object ----------------
if INSIDE:
    for name in OBJS:
        V, F = OB[name]['V'], OB[name]['F']
        me = bpy.data.meshes.new(name); me.from_pydata(V, [], [f[0] for f in F]); me.update()
        assert not me.validate(verbose=False), 'repair ' + name
        bm = bmesh.new()
        try:
            bm.from_mesh(me)
            assert all(e.is_manifold and e.is_contiguous for e in bm.edges), 'bad edge ' + name
            assert bm.calc_volume(signed=True) > 0, 'inside out ' + name
        finally: bm.free()

meta = dict(
    blender=bpy.app.version_string if INSIDE else 'python only', objects=meta_objs,
    triangles_total=sum(m['triangles'] for m in meta_objs.values()),
    gate_m=dict(clear=CLEAR, pillar=[PS, PS, PH], beam=[BD, round(2 * yb_end, 4), round(BH, 5)], beam_overhang=BO, outer_half=OUTER,
                plate=[PS + 2 * PLATE_LIP, PS + PLATE_LIP, PLATE_T], band=[BAND_W, BAND_H], band_bottom=round(BAND_TOP - BAND_H, 4), band_east=BAND_EAST,
                side_panel=dict(height=SIDE_H, bars=5, bar=SIDE_BAR)),
    pole_m=dict(radius=POLE_R, sides=8, top=POLE_H, finial_top=POLE_H + 0.06, plate=0.20),
    flag_m=dict(length=FLAG_L, height=FLAG_H, top=FLAG_TOP, thickness=FLAG_T, from_axis=FLAG_OFF, wave=FLAG_WAVE, segments=FLAG_SEG, uv_v='0 at the pole side -> 1 at the free end'),
    bollard_m=dict(radius=BOL_R, sides=8, height=BOL_H, ring=[0.60, 0.65]),
    left_right_mark='band centre east +%.2f m (outside)' % BAND_EAST,
    material_slots=1, outline_triangles=0,
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=len({px for row in pixels for px in row}), palette_srgb=colors,
               sha256=hashlib.sha256((out / 'EastGateAtlas.png').read_bytes()).hexdigest()),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2, sort_keys=True) + '\n', encoding='ascii', newline='\n')
print(json.dumps(dict(triangles_total=meta['triangles_total'], per_object={k: v['triangles'] for k, v in meta_objs.items()}, colours=meta['atlas']['colours'])))
