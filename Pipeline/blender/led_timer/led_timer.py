# 2026-12-19 PixelCityLab（指示：Phase 2 陸上競技場 その1d）：電光のタイマーを作り直す。Claude Code が書いた。
# 架空の大きなタイマー1台：横に長い黄色の箱（幅 2.0×高さ 0.60×奥行 0.25m）を、車輪の付いた低い台車に載せ、横に押すための縦の柱、地面を這う線。
# 表示は「00:00.00」で止まったまま。数字は光の点（LED）の格子で、字の形はこのスクリプトが点で組む（実在の書体・製品の字は写さない）。
# 作り方は ../finish_timer/finish_timer.py（その1c）と同じ流れ：Python の計算で閉じた角柱を並べ、面の向きは角柱の中心から外へそろえ、
# OBJ と PNG を自分で書き出す（Blender の書き出しは使わない）。輪郭の線の形は作らない。ロゴ・メーカー名・型番・文字の列は、どこにも入れない。
# 使い回した所：add・prism・box・bar（角柱と UV）、zone（絵の区画と、まわりへの引き延ばし）、PNG と OBJ の書き出し、閉じた形の確かめ、counts.json。
# 変えた所：表示の絵は1枚（コマなし）。数字の点の格子。車輪（8角の柱）。部品ごとの三角形の並びの範囲を counts.json に書く（Unity での測定用）。
"""Create an original, fictional large LED timer (wide yellow box on a low wheeled cart), without add-ons or external input.
blender -b --factory-startup --python-exit-code 1 -P led_timer.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width, Y up, Z depth, in metres. Pivot at ground centre. Front (display) faces Blender -Y.
The display shows only the fixed reading 00:00.00 as a dot grid; no logos, maker names, model numbers or other text anywhere.
"""
import argparse
from collections import Counter
from pathlib import Path
import binascii
import json
import math
import struct
import sys
import zlib
import bpy
from mathutils import Vector

ap = argparse.ArgumentParser()
ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
out = Path(args.out).expanduser().resolve()
out.mkdir(parents=True, exist_ok=True)
NAMES = ('LedTimer.obj', 'LedTimer.mtl', 'LedTimerAtlas.png', 'LedTimerDisplayBase.png', 'LedTimerDisplayEmit.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError("Choose a fresh --out directory")

DPM = 64  # dots per metre (equipment rule)

# ---------------- sizes (metres) ----------------
W, H, D = 2.0, 0.60, 0.25            # box (the adviser's proposal)
Z0, Z1 = 0.27, 0.87                  # box bottom / top above the ground (0.20-0.30 / 0.85-0.95)
YF, YB = -D / 2, D / 2               # front of the bezel, back of the rear lip
BEZ = 0.04                           # bezel (front frame) depth
YBZ = YF + BEZ                       # back of the bezel = front of the body
LIP = 0.02                           # rear lip depth
YLP = YB - LIP
INSET = 0.012                        # the body between bezel and rear lip is this much smaller all round (a step seen from side and top)
RECESS = 0.025                       # display sits this far behind the bezel front
YD = YF + RECESS
PITCH = 3                            # LED pitch in dots (2 x 2 dot, 1 dot gap)
COLS, ROWS = 39, 9                   # 6 digits x 5 + ':' + '.' + 7 gaps = 39 columns; 7 rows + 1 empty row above and below
NW, NH = COLS * PITCH + 1, ROWS * PITCH + 1   # window in dots: 118 x 28
WIN_W, WIN_H = NW / DPM, NH / DPM    # 1.84375 x 0.4375 m
WX = WIN_W / 2
SIDE_DOTS = round((W - WIN_W) / 2 * DPM)       # 5 dots (0.078 m) each side
BOT_DOTS = 7                                   # bottom frame 7 dots (0.109 m); top frame is the rest (0.053 m): bottom wider
WZ0 = Z0 + BOT_DOTS / DPM
WZ1 = WZ0 + WIN_H
VISOR_OUT, VISOR_T = 0.05, 0.018
# cart
CX, CY = 1.08, 0.28                  # cart frame half size (outer)
TUBE = 0.05
CZ0, CZ1 = 0.15, 0.20                # cart rail bottom / top
WR, WT = 0.06, 0.03                  # wheel radius (corner), wheel thickness
WAPO = WR * math.cos(math.pi / 8)    # 8-gon apothem: wheel centre height, flat face on the ground
WXC = 0.97                           # caster x
WYC = CY - TUBE / 2                  # caster y (under the long rails)
POLE = 0.06                          # push handle (upright) thickness
PX = -(CX - TUBE / 2)                # pole on the left end seen from the front (Blender -X)
PZ1 = 1.20                           # pole top
assert 0.20 <= Z0 <= 0.30 and 0.85 <= Z1 <= 0.95 and WZ1 < Z1

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('6A4706', 'B07A10', 'E0A81C', 'FFD040'),  # 0 yellow (slightly orange): box, cart, pole
    ('121212', '222222', '343434', '4C4C4C'),  # 1 black rubber: wheels, grip, cable, handles
    ('3A4046', '5E666C', '8A9298', 'B8C0C4'),  # 2 steel: caster forks and plates, cable gland
]
disp_colors = ('0C0A08', '2A2218', '9A6410', 'FFB224')  # display: window, unlit LED, (spare), lit LED (orange yellow)
pal = [[bytes.fromhex(s) for s in row] for row in colors]
dpal = [bytes.fromhex(s) for s in disp_colors]
BLACK = b'\x00\x00\x00'

# ---------------- body atlas 256 x 128 ----------------
AW, AH = 256, 128
pixels = [[pal[0][2] for u in range(AW)] for v in range(AH)]


def zone(img, x, y, w, h, fn, pad=4):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))


# Bezel front: 2.0 x 0.6 m = 128 x 38.4 dots (zone 129 x 39; column 0 starts at x = -W/2, row 0 at z = Z0).
BZ = (8, 8)
W0, W1 = SIDE_DOTS, SIDE_DOTS + NW - 1          # window columns 5..122
R0, R1 = BOT_DOTS, BOT_DOTS + NH - 1            # window rows 7..34
def bezel_px(x, y):
    if y >= 37: return pal[0][3]                                   # top edge catches light
    if y <= 0: return pal[0][1]                                    # bottom edge
    if W0 - 1 <= x <= W1 + 1 and y in (R0 - 1, R1 + 1): return pal[0][1]   # lip line under / over the window
    if R0 - 1 <= y <= R1 + 1 and x in (W0 - 1, W1 + 1): return pal[0][1]   # lip line beside the window
    return pal[0][2]
zone(pixels, BZ[0], BZ[1], 129, 39, bezel_px)

# Back lid: 102 x 28 dots (1.594 x 0.4375 m). A darker gap all round, two groups of thin vent slots, a light top edge.
LID = (8, 64)
LW, LH = 102, 28
LID_W, LID_H = LW / DPM, LH / DPM
LID_Z0 = (Z0 + Z1) / 2 - LID_H / 2
def lid_px(x, y):
    if x in (0, LW - 1) or y in (0, LH - 1): return pal[0][1]
    if y == LH - 2: return pal[0][3]
    if (8 <= x <= 27 or LW - 28 <= x <= LW - 9) and y in (6, 9, 12, 15, 18, 21): return pal[0][0]
    return pal[0][2]
zone(pixels, LID[0], LID[1], LW, LH, lid_px)

# Box ends (the body between bezel and rear lip): 0.19 x 0.576 m = 13 x 37 dots. A recessed hand grip with a finger slot.
EN = (124, 64)
EBW, EBH = 13, 37
END_Y0, END_Z0 = YBZ, Z0 + INSET
def end_px(x, y):
    if 3 <= x <= 9 and 21 <= y <= 27: return pal[0][0] if y == 26 else pal[0][1]
    return pal[0][2]
zone(pixels, EN[0], EN[1], EBW, EBH, end_px)

# Colour swatches: 3 materials x 4 steps, 21 x 21 each.
def cell(f, s): return (160 + 23 * s, 14 + 23 * f)
for f in range(3):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 10, v - 10, 21, 21, lambda x, y, f=f, s=s: pal[f][s], 0)

# ---------------- display 128 x 64: the fixed reading 00:00.00 as a dot grid ----------------
DW, DH = 128, 64
WIN_X, WIN_Y = 5, 4
ZERO = ('.###.',
        '#...#',
        '#...#',
        '#...#',
        '#...#',
        '#...#',
        '.###.')
COLON = ('.', '.', '#', '.', '#', '.', '.')
POINT = ('.', '.', '.', '.', '.', '.', '#')
TEXT = [ZERO, ZERO, COLON, ZERO, ZERO, POINT, ZERO, ZERO]
lit = set()
col = 0
for k, g in enumerate(TEXT):
    for r, row in enumerate(g):
        for c, ch in enumerate(row):
            if ch == '#': lit.add((col + c, ROWS - 2 - r))     # glyph row 0 = top = grid row 7 (rows 0 and 8 stay empty)
    col += len(g[0]) + 1
assert col - 1 == COLS, col
grid = [[0] * NW for _ in range(NH)]
for j in range(ROWS):
    for i in range(COLS):
        for dy in (0, 1):
            for dx in (0, 1):
                grid[1 + PITCH * j + dy][1 + PITCH * i + dx] = 3 if (i, j) in lit else 1
base_img = [[dpal[0] for u in range(DW)] for v in range(DH)]
emit_img = [[BLACK for u in range(DW)] for v in range(DH)]
zone(base_img, WIN_X, WIN_Y, NW, NH, lambda x, y: dpal[grid[y][x]], 4)
zone(emit_img, WIN_X, WIN_Y, NW, NH, lambda x, y: dpal[grid[y][x]] if grid[y][x] >= 2 else BLACK, 4)
# Digit boxes in the window (dots, for measuring in Unity): each 0 is 5 x 7 LEDs = 14 x 20 dots.
digit_cols = [0, 6, 14, 20, 28, 34]


def chunk(tag, b):
    return struct.pack(">I", len(b)) + tag + b + struct.pack(">I", binascii.crc32(tag + b) & 0xffffffff)


def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


write_png(out / 'LedTimerAtlas.png', pixels, AW, AH)
write_png(out / 'LedTimerDisplayBase.png', base_img, DW, DH)
write_png(out / 'LedTimerDisplayEmit.png', emit_img, DW, DH)

# ---------------- shape: closed prisms (Blender space until export) ----------------
V = []; F = []; counts = Counter(); mats = Counter()
EPS = 1e-6


def add(part, points, polys, style):
    pts = list(map(Vector, points)); base = len(V); V.extend(pts)
    center = sum(pts, Vector()) / len(pts)
    for ids in polys:
        ids = list(ids)
        a, b, c = [pts[i] for i in ids[:3]]
        n = (b - a).cross(c - a).normalized()
        if n.dot(a - center) < 0: ids.reverse(); n = -n
        fp = [pts[i] for i in ids]
        st = style
        if style == 'bezel' and n.y > -.95:               # window reveal (the bezel's faces on the window edge, inside the recess): one step darker
            zs = {round(p.z, 6) for p in fp}; xs = {round(abs(p.x), 6) for p in fp}
            if (abs(n.z) > .95 and len(zs) == 1 and min(abs(fp[0].z - WZ0), abs(fp[0].z - WZ1)) < EPS) or \
               (abs(n.x) > .95 and len(xs) == 1 and abs(abs(fp[0].x) - WX) < EPS):
                st = (0, 1)
        uv = []; mat = 'LedTimerBody'
        for i in ids:
            x, y, z = pts[i]
            if st == 'display' and n.y < -.95:
                mat = 'LedTimerDisplay'
                u = WIN_X + (x + WX) * DPM; v = WIN_Y + (z - WZ0) * DPM
                assert -1e-6 <= u - WIN_X <= NW + 1e-6 and -1e-6 <= v - WIN_Y <= NH + 1e-6
                uv.append((u / DW, v / DH)); continue
            if st == 'bezel' and n.y < -.95:
                u, v = BZ[0] + (x + W / 2) * DPM, BZ[1] + (z - Z0) * DPM
            elif st == 'lid' and n.y > .95:
                u = LID[0] + (x + LID_W / 2) * DPM; v = LID[1] + (z - LID_Z0) * DPM
            elif st == 'body' and abs(n.x) > .95:
                u = EN[0] + (y - END_Y0) * DPM; v = EN[1] + (z - END_Z0) * DPM
            else:
                f, s = {'bezel': (0, 2), 'lid': (0, 2), 'body': (0, 2), 'display': (0, 1)}.get(st, st)
                s = max(0, min(3, s + (1 if n.z > .45 else -1 if n.z < -.45 else 0)))
                u, v = cell(f, s)
                axis = max(range(3), key=lambda j: abs(n[j]))
                u += (pts[i][(axis + 1) % 3] - center[(axis + 1) % 3]) * 2
                v += (pts[i][(axis + 2) % 3] - center[(axis + 2) % 3]) * 2
            assert 0 <= u < AW and 0 <= v < AH, (part, u, v)
            uv.append((u / AW, v / AH))
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n.copy(), mat, part))
            counts[part] += 1; mats[mat] += 1


def prism(part, ring, delta, style):
    m = len(ring); pts = [Vector(a) for a in ring]
    sides = [(j, (j + 1) % m, (j + 1) % m + m, j + m) for j in range(m)]
    add(part, pts + [a + Vector(delta) for a in pts], [list(range(m)), list(range(m, m * 2))] + sides, style)


def box(part, lo, hi, style):
    """Axis-aligned closed box from corner lo to corner hi."""
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    assert x1 > x0 and y1 > y0 and z1 > z0, part
    prism(part, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0), style)


def bar(part, start, end, thick, style):
    d = Vector(end) - Vector(start)
    p = d.cross(Vector((0, 0, 1))).normalized() * thick * .5
    q = d.cross(p).normalized() * thick * .5
    assert p.length > 0
    prism(part, [Vector(start) + i * p + j * q for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], d, style)


# ---- the box: bezel ring in front (window recessed 0.025), inset body, rear lip; visor; back lid with handles; cable gland ----
box('bezel', (-W / 2, YF, WZ1), (W / 2, YBZ, Z1), 'bezel')              # top bar
box('bezel', (-W / 2, YF, Z0), (W / 2, YBZ, WZ0), 'bezel')              # bottom bar (wider)
box('bezel', (-W / 2, YF, WZ0), (-WX, YBZ, WZ1), 'bezel')               # left bar
box('bezel', (WX, YF, WZ0), (W / 2, YBZ, WZ1), 'bezel')                 # right bar
box('display', (-WX, YD, WZ0), (WX, YBZ, WZ1), 'display')               # only its front face uses the display material
box('body', (-W / 2 + INSET, YBZ, Z0 + INSET), (W / 2 - INSET, YLP, Z1 - INSET), 'body')
box('lip', (-W / 2, YLP, Z0), (W / 2, YB, Z1), (0, 2))
box('visor', (-W / 2 - .01, YF - VISOR_OUT, Z1), (W / 2 + .01, YF + .065, Z1 + VISOR_T), (0, 2))
box('lid', (-LID_W / 2, YB, LID_Z0), (LID_W / 2, YB + .012, LID_Z0 + LID_H), 'lid')
for sx in (-1, 1):                                                       # two grab handles on the lid (stand-offs + bar)
    xa, xb = sx * .40, sx * .70
    lo, hi = min(xa, xb), max(xa, xb)
    for xs in (lo, hi - .03):
        box('handles', (xs, YB + .012, .735), (xs + .03, YB + .045, .765), (1, 2))
    box('handles', (lo, YB + .045, .735), (hi, YB + .07, .765), (1, 2))
box('gland', (.42, YB - .005, Z0 + .015), (.50, YB + .04, Z0 + .07), (2, 1))   # cable outlet, back bottom (right end seen from the front)

# ---- cart: rectangular frame of square tube, two bearers under the box, four casters ----
box('cart', (-CX, -CY, CZ0), (CX, -CY + TUBE, CZ1), (0, 2))             # front rail
box('cart', (-CX, CY - TUBE, CZ0), (CX, CY, CZ1), (0, 2))               # back rail
box('cart', (-CX, -CY + TUBE, CZ0), (-CX + TUBE, CY - TUBE, CZ1), (0, 2))   # end rails
box('cart', (CX - TUBE, -CY + TUBE, CZ0), (CX, CY - TUBE, CZ1), (0, 2))
for bx in (-.70, .70):                                                   # bearers from the rails up to the box bottom
    box('cart', (bx - TUBE / 2, -CY + TUBE, CZ1 - .02), (bx + TUBE / 2, CY - TUBE, Z0), (0, 2))
for sx in (-1, 1):
    for sy in (-1, 1):
        cx, cy = sx * WXC, sy * WYC
        box('caster', (cx - .04, cy - .04, .138), (cx + .04, cy + .04, CZ0), (2, 2))          # swivel plate
        for fy in (-1, 1):                                                                       # fork plates either side of the wheel
            y0 = cy + fy * (WT / 2 + .004)
            box('caster', (cx - .03, min(y0, y0 + fy * .006), WAPO - .012), (cx + .03, max(y0, y0 + fy * .006), .138), (2, 1))
        ring = [(cx + WR * math.cos(math.pi / 8 + k * math.pi / 4), cy - WT / 2, WAPO + WR * math.sin(math.pi / 8 + k * math.pi / 4)) for k in range(8)]
        prism('wheel', ring, (0, WT, 0), (1, 1))                       # 8-sided wheel, a flat side on the ground

# ---- push handle: an upright on the left end rail, a bracket to the box side, a black grip at the top ----
box('pole', (PX - POLE / 2, -POLE / 2, CZ1), (PX + POLE / 2, POLE / 2, 1.06), (0, 2))
box('pole', (PX - POLE / 2 - .005, -POLE / 2 - .005, 1.06), (PX + POLE / 2 + .005, POLE / 2 + .005, PZ1), (1, 2))
box('pole', (PX + POLE / 2, -.02, .70), (-W / 2, .02, .74), (0, 2))     # bracket to the box end

# ---- cable: down from the gland inside the cart frame, then along the ground, away from the front ----
CR = .022
box('cable', (.46 - CR / 2, YB + .005, CR), (.46 + CR / 2, YB + .005 + CR, Z0 + .015), (1, 0))
bar('cable', (.46, YB + .005 + CR / 2, CR / 2), (.46, 1.30, CR / 2), CR, (1, 0))
bar('cable', (.46 + CR / 2, 1.30, CR / 2), (-.94, 1.30, CR / 2), CR, (1, 0))      # turns to the left end (away from the track when placed)

# ---------------- export: OBJ (Y up), two materials, flat per-face normals ----------------
to_obj = lambda p: (p[0], p[2], -p[1])
def fmt(v): return " ".join(f"{k:.8f}" for k in v)
order = sorted(range(len(F)), key=lambda i: (F[i][3] != 'LedTimerBody', i))   # body first, display last
lines = ['# original fictional large LED timer on a cart, in metres, Y up', 'mtllib LedTimer.mtl', 'o LedTimer']
lines.extend("v " + fmt(to_obj(p)) for p in V)
for i in order: lines.extend("vt " + fmt(uv) for uv in F[i][1])
lines.extend("vn " + fmt(to_obj(F[i][2])) for i in order)
lines.append('s off')
edges = Counter(); cur = None
ranges = {}
for k, i in enumerate(order):
    tri, st, norm, mat, part = F[i]
    a, b, c = (V[t] for t in tri)
    assert (b - a).cross(c - a).dot(norm) > 1e-10
    for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
    if mat != cur: lines.append('usemtl ' + mat); cur = mat
    lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
    if mat == 'LedTimerBody':
        rl = ranges.setdefault(part, [])
        if rl and rl[-1][1] == k - 1: rl[-1][1] = k
        else: rl.append([k, k])
assert all(cnt == 1 and edges[(b, a)] == 1 for (a, b), cnt in edges.items())
(out / 'LedTimer.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
(out / 'LedTimer.mtl').write_text("newmtl LedTimerBody\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd LedTimerAtlas.png\n\n"
                                  "newmtl LedTimerDisplay\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd LedTimerDisplayBase.png\nmap_Ke LedTimerDisplayEmit.png\n",
                                  encoding='ascii', newline='\n')


def ncolors(img): return len({px for row in img for px in row})


lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
meta = dict(
    blender=bpy.app.version_string,
    dimensions_m_width_height_depth=[round(hi[0] - lo[0], 4), round(hi[2] - lo[2], 4), round(hi[1] - lo[1], 4)],
    box_m_width_height_depth=[W, H, D], box_bottom_top_m=[Z0, Z1], window_m=[round(WIN_W, 5), round(WIN_H, 5)],
    window_bottom_top_m=[round(WZ0, 5), round(WZ1, 5)], frame_m_side_bottom_top=[round(SIDE_DOTS / DPM, 4), round(BOT_DOTS / DPM, 4), round(Z1 - WZ1, 4)],
    window_recess_m=RECESS, visor_out_m=VISOR_OUT, cart_m=[2 * CX, 2 * CY, CZ1], wheel_m=[2 * WR, WT], pole_m=[POLE, PZ1],
    triangles=len(F), triangles_by_part=dict(counts), triangles_by_material=dict(mats), material_slots=2,
    body_ranges_in_obj_order=ranges, outline_triangles=0, closed_parts=True, ground_y_min_m=round(lo[2], 5),
    front='-Y in Blender (+Z in OBJ before Unity mirrors X)',
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=ncolors(pixels), palette_srgb=colors),
    display=dict(size=[DW, DH], window_in_image=[WIN_X, WIN_Y, NW, NH], led_pitch_dots=PITCH, led_dot=[2, 2], grid=[COLS, ROWS],
                 reading='00:00.00', digit_led=[5, 7], digit_first_columns=digit_cols, lit_leds=len(lit),
                 colours_base=ncolors(base_img), colours_emit=ncolors(emit_img), palette_srgb=list(disp_colors)),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='ascii', newline='\n')
print(json.dumps(meta))
