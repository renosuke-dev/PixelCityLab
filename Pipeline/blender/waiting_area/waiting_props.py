# 2026-12-19 PixelCityLab（指示：Phase 2 陸上競技場 その3 門からの道と待機のテント）：待機所の小物（長い机・折りたたみ椅子・スポーツバッグ 3色・水筒 4本の組）。Claude Code が書いた。
# 架空の、学校の部活の待機所の小物。折りたたみ机（天板の厚み・脚4本・両端の脚をつなぐ下の横の棒・まん中の長い棒）、
# 折りたたみ椅子（座面と背もたれの厚み、横から見て交差する脚、前と後ろの下の横の棒）、スポーツバッグ（角の丸い箱、持ち手2本〔形〕、口の線と縫い目〔絵〕）、
# 水筒（6角の胴とふた。4本を1組）。
# 作り方は ../high_jump/high_jump.py（その2）と同じ流れ：Python の計算で閉じた角柱を並べ、面の向きは部品の中心から外へそろえ、OBJ と PNG を自分で書き出す。
# 輪郭の線の形は作らない。文字・数字・ロゴ・メーカー名・型番は、どこにも入れない。実在の製品の形は写さない。
# 細い物（机と椅子の脚、横の棒、バッグの持ち手）の太さは、待機所の近景（距離 4.5マス＝18m・画角 30°・1280×720。約 75画素/m）で 2.6〜3.4画素になる値にした（実物より太い）。
# 使い回した所：add・prism・box・rrect・loft（角の丸い箱）・zone・cell・PNG と OBJ の書き出し・閉じた形の確かめ（high_jump.py）。足した所：向きの自由な棒（bar）、物ごとの OBJ（同じ絵と材質を共有）。
"""Create original, fictional waiting-area props for a school track team (folding table, folding chair, sports bag in three colours, a set of four water bottles).
blender -b --factory-startup --python-exit-code 1 -P waiting_props.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width, Y up, Z depth, in metres. Pivot at the ground at the centre of each object.
Front (the sitter's side for the chair, the long front edge for the table) faces Blender -Y (= OBJ +Z). No logos, maker names, model numbers, digits or other text anywhere.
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
OBJS = ('Desk', 'Chair', 'BagA', 'BagB', 'BagC', 'Bottles')
NAMES = tuple(f'{o}.obj' for o in OBJS) + ('WaitProps.mtl', 'WaitPropsAtlas.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError("Choose a fresh --out directory")

DPM = 64  # dots per metre (equipment rule)

# ---------------- sizes (metres) ----------------
# table (the proposal 1.8 x 0.6 x 0.7)
TW, TD, TH, TT = 1.80, 0.60, 0.70, 0.04       # width, depth, height (top surface), top thickness
TLEG = 0.045                                   # table leg section (3 dots; 3.4 px in the near view)
TLX, TLY = 0.80, 0.22                          # leg centres at +-x, +-y
TBAR, TBZ = 0.04, 0.06                         # lower bars: section, bottom height
# chair
SW, SY0, SY1, SZ0, SZ1 = 0.41, -0.19, 0.17, 0.43, 0.46     # seat: width, y front/back, z bottom/top (0.03 thick)
CLEG = 0.04                                    # chair leg section (3.0 px in the near view)
LX1, LX2 = 0.225, 0.18                         # leg 1 (front foot -> backrest top) at +-0.225, leg 2 (back foot -> under the seat front) at +-0.18
L1A, L1B = (-0.20, 0.0), (0.18, 0.82)          # leg 1 from (y, z) to (y, z)
L2A, L2B = (0.26, 0.0), (-0.15, SZ0)           # leg 2
BKZ0, BKZ1, BKT = 0.62, 0.80, 0.025            # backrest panel: z range along leg 1, thickness
CBAR = 0.035                                   # chair lower bars
# bag (the proposal width about 0.45)
BW, BDP, BH = 0.45, 0.26, 0.26                 # width, depth, height
BR = 0.07                                      # vertical edges rounded
NSEG = 2                                       # facets per rounded corner
HW, HT = 0.04, 0.015                           # handle strap: width (2.9 px in the near view), thickness
HX, HY, HZ = 0.08, 0.06, 0.10                  # handle feet at +-HX, at y = +-HY on the top, rising HZ above the top
# bottles (the proposal height 0.28)
BTR, BTH, BCR, BCH = 0.036, 0.235, 0.030, 0.045   # body radius / height, cap radius / height (total 0.28)
BOTTLES = [(-0.075, 0.015, 1, 4), (0.008, -0.035, 2, 0), (0.088, 0.02, 3, 4), (0.0, 0.06, 0, 2)]   # (x, y, body family, cap family)

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('6E6A62', '9A958A', 'C6C0B2', 'E4DFD2'),  # 0 light laminate: table top, a bottle
    ('3A4046', '5E666C', '8A9298', 'B8C0C4'),  # 1 steel: table and chair frames, a bottle
    ('141C36', '22305A', '33477F', '5068A6'),  # 2 navy: chair seat and back, bag A, a bottle
    ('4E1212', '7E1E1C', 'A82E2A', 'CC4A40'),  # 3 red: bag B, a bottle
    ('141619', '232629', '363A3F', '52575E'),  # 4 charcoal: table edge, bag C, caps
]
pal = [[bytes.fromhex(s) for s in row] for row in colors]

# ---------------- atlas 256 x 256 ----------------
AW, AH = 256, 256
pixels = [[pal[1][2] for u in range(AW)] for v in range(AH)]


def zone(img, x, y, w, h, fn, pad=2):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))


def hsh(i, j):
    return (i * 73856093 ^ j * 19349663) & 0xffff


# Table top: 1.80 x 0.60 m = 115 x 38 dots (column 0 at x = -0.90, row 0 at y = -0.30 = the front). Edge banding 1 dot, a few speckles.
TOPZ = (4, 4, 116, 39)
def top_px(x, y):
    if x in (0, TOPZ[2] - 1) or y in (0, TOPZ[3] - 1): return pal[0][1]
    if y == 1 or x == 1: return pal[0][3]
    k = hsh(x, y) % 53
    if k == 0: return pal[0][1]
    if k == 1: return pal[0][3]
    return pal[0][2]
zone(pixels, *TOPZ, top_px)

# Bags: per colour, the top (0.45 x 0.26 = 29 x 17 dots; zipper along the middle = the mouth line), the long sides (29 x 17; darker base panel, a seam), the ends (17 x 17; an end panel seam).
BZ = []
for c, fam in enumerate((2, 3, 4)):
    y0 = 50 + c * 24
    top, side, end = (4, y0, 30, 18), (40, y0, 30, 18), (76, y0, 18, 18)
    BZ.append((top, side, end))
    p = pal[fam]
    def bag_top(x, y, p=p):
        if y in (8, 9): return p[0] if x % 2 == 0 else p[1]            # zipper (the mouth line), 2 dots
        if y in (7, 10): return p[3]                                   # zipper tape edges catch the light
        if x in (4, 5) and y in (8, 9): return p[3]                    # never reached (kept for clarity)
        if x in (0, 29) or y in (0, 17): return p[1]                   # seam to the sides
        return p[2]
    def bag_top_pull(x, y, p=p):
        if 5 <= x <= 6 and 7 <= y <= 10: return pal[1][3]              # zipper pull (steel), 2 x 4 dots
        return bag_top(x, y)
    def bag_side(x, y, p=p):
        if y <= 3: return p[1]                                         # darker base panel
        if y == 4: return p[0]                                         # its seam
        if y >= 16: return p[3]                                        # top edge catches the light
        if y == 12 and 4 <= x <= 25: return p[1]                       # a long seam (pocket line)
        return p[2]
    def bag_end(x, y, p=p):
        if x in (2, 15) and 2 <= y <= 15 or y in (2, 15) and 2 <= x <= 15: return p[1]   # end panel seam
        if y <= 1: return p[1]
        return p[2]
    zone(pixels, *top, bag_top_pull)
    zone(pixels, *side, bag_side)
    zone(pixels, *end, bag_end)


# Colour swatches: 5 materials x 4 steps, 11 x 11 each.
def cell(f, s): return (140 + 14 * s + 5, 6 + 14 * f + 5)
for f in range(len(colors)):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 5, v - 5, 11, 11, lambda x, y, f=f, s=s: pal[f][s], 0)
assert cell(4, 3)[0] + 6 <= AW and cell(4, 3)[1] + 6 <= AH and TOPZ[0] + TOPZ[2] + 2 < 140


def chunk(tag, b):
    return struct.pack(">I", len(b)) + tag + b + struct.pack(">I", binascii.crc32(tag + b) & 0xffffffff)


def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


write_png(out / 'WaitPropsAtlas.png', pixels, AW, AH)

# ---------------- shapes: closed parts (Blender space until export), one list per object ----------------
OB = {o: dict(V=[], F=[], counts=Counter()) for o in OBJS}
CUR = None


def add(part, points, polys, style):
    V, F, counts = OB[CUR]['V'], OB[CUR]['F'], OB[CUR]['counts']
    pts = list(map(Vector, points)); base = len(V); V.extend(pts)
    center = sum(pts, Vector()) / len(pts)
    for ids in polys:
        ids = list(ids)
        a, b, c = [pts[i] for i in ids[:3]]
        n = (b - a).cross(c - a).normalized()
        if n.dot(a - center) < 0: ids.reverse(); n = -n
        uv = []
        axis = max(range(3), key=lambda j: abs(n[j]))
        for i in ids:
            x, y, z = pts[i]
            if style == 'tabletop' and axis == 2 and n.z > 0:
                u, v = TOPZ[0] + (x + TW / 2) * DPM, TOPZ[1] + (y + TD / 2) * DPM
            elif isinstance(style, tuple) and style[0] == 'bag':
                top, side, end = BZ[style[1]]
                if axis == 2 and n.z > 0: u, v = top[0] + (x + BW / 2) * DPM, top[1] + (y + BDP / 2) * DPM
                elif axis == 1: u, v = side[0] + (x + BW / 2) * DPM, side[1] + z * DPM
                elif axis == 0: u, v = end[0] + (y + BDP / 2) * DPM, end[1] + z * DPM
                else:
                    u, v = cell((2, 3, 4)[style[1]], 0)
                    u += (pts[i][(axis + 1) % 3] - center[(axis + 1) % 3]) * 2; v += (pts[i][(axis + 2) % 3] - center[(axis + 2) % 3]) * 2
            else:
                f, s = {'tabletop': (4, 2)}.get(style, style)
                s = max(0, min(3, s + (1 if n.z > .45 else -1 if n.z < -.45 else 0)))
                u, v = cell(f, s)
                u += (pts[i][(axis + 1) % 3] - center[(axis + 1) % 3]) * 2
                v += (pts[i][(axis + 2) % 3] - center[(axis + 2) % 3]) * 2
            assert -0.5 <= u <= AW + 0.5 and -0.5 <= v <= AH + 0.5, (part, style, u, v)
            uv.append((u / AW, v / AH))
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n.copy(), part))
            counts[part] += 1


def prism(part, ring, delta, style):
    m = len(ring); pts = [Vector(a) for a in ring]
    sides = [(j, (j + 1) % m, (j + 1) % m + m, j + m) for j in range(m)]
    add(part, pts + [a + Vector(delta) for a in pts], [list(range(m)), list(range(m, m * 2))] + sides, style)


def box(part, lo, hi, style):
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    assert x1 > x0 and y1 > y0 and z1 > z0, part
    prism(part, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0), style)


def bar(part, a, b, w, t, style, up=(0, 0, 1)):
    """Closed bar from a to b, section w (across, in the plane with 'up') x t."""
    a, b = Vector(a), Vector(b); d = b - a
    s = d.cross(Vector(up))
    if s.length < 1e-9: s = d.cross(Vector((1, 0, 0)))
    s = s.normalized() * (w / 2); q = d.cross(s).normalized() * (t / 2)
    prism(part, [a + i * s + j * q for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], d, style)


def leg(part, x, a, b, w, t, style):
    """Closed slanted leg in the plane x = const, from a = (y, z) to b = (y, z), section w (along x) x t (across the leg).
    Both ends are cut horizontally (the foot stands flat on the ground, the top meets the seat or ends level)."""
    dy, dz = b[0] - a[0], b[1] - a[1]; L = math.hypot(dy, dz); h = t / 2 * L / dz
    ring = [(x - w / 2, a[0] - h, a[1]), (x + w / 2, a[0] - h, a[1]), (x + w / 2, a[0] + h, a[1]), (x - w / 2, a[0] + h, a[1])]
    prism(part, ring, (0, dy, dz), style)


def rrect(hx, hy, r, z):
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for k in range(NSEG + 1):
            a = math.radians(a0 + 90 * k / NSEG)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a), z))
    return pts


def loft(part, rings, style):
    m = len(rings[0]); pts = [p for r in rings for p in r]
    polys = [list(range(m))[::-1], list(range(m * (len(rings) - 1), m * len(rings)))]
    for k in range(len(rings) - 1):
        for j in range(m):
            polys.append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    add(part, pts, polys, style)


def hprism(part, x, y, r, z0, z1, style, n=6):
    prism(part, [(x + r * math.cos(math.radians(30 + 60 * k)), y + r * math.sin(math.radians(30 + 60 * k)), z0) for k in range(n)], (0, 0, z1 - z0), style)


# ---- table: top (thickness, edge band), 4 legs, a lower bar at each end joining its two legs, a long bar joining the two end bars ----
CUR = 'Desk'
box('top', (-TW / 2, -TD / 2, TH - TT), (TW / 2, TD / 2, TH), 'tabletop')
for sx in (-1, 1):
    for sy in (-1, 1):
        box('legs', (sx * TLX - TLEG / 2, sy * TLY - TLEG / 2, 0.0), (sx * TLX + TLEG / 2, sy * TLY + TLEG / 2, TH - TT), (1, 2))
    box('end_bars', (sx * TLX - TBAR / 2, -TLY + TLEG / 2, TBZ), (sx * TLX + TBAR / 2, TLY - TLEG / 2, TBZ + TBAR), (1, 2))
box('long_bar', (-TLX + TBAR / 2, -TBAR / 2, TBZ), (TLX - TBAR / 2, TBAR / 2, TBZ + TBAR), (1, 2))

# ---- chair: seat, backrest (along leg 1), crossing legs on both sides, lower bars front and back ----
CUR = 'Chair'
box('seat', (-SW / 2, SY0, SZ0), (SW / 2, SY1, SZ1), (2, 2))
def on_leg1(z):  # y of leg 1 at height z
    t = (z - L1A[1]) / (L1B[1] - L1A[1]); return L1A[0] + (L1B[0] - L1A[0]) * t
yk0, yk1 = on_leg1(BKZ0), on_leg1(BKZ1)
prism('back', [(-SW / 2, yk0 - BKT / 2, BKZ0), (SW / 2, yk0 - BKT / 2, BKZ0), (SW / 2, yk0 + BKT / 2, BKZ0), (-SW / 2, yk0 + BKT / 2, BKZ0)], (0, yk1 - yk0, BKZ1 - BKZ0), (2, 2))
for sx in (-1, 1):
    leg('legs', sx * LX1, L1A, L1B, CLEG, CLEG, (1, 2))   # feet cut flat on the ground (2026-12-19: a square bar tilted with the leg dipped 1.4 cm below)
    leg('legs', sx * LX2, L2A, L2B, CLEG, CLEG, (1, 2))
bar('bars', (-LX1 + CLEG / 2, on_leg1(0.06 + CBAR / 2), 0.06 + CBAR / 2), (LX1 - CLEG / 2, on_leg1(0.06 + CBAR / 2), 0.06 + CBAR / 2), CBAR, CBAR, (1, 2), up=(0, 0, 1))
y2 = L2A[0] + (L2B[0] - L2A[0]) * ((0.06 + CBAR / 2) / L2B[1])
bar('bars', (-LX2 + CLEG / 2, y2, 0.06 + CBAR / 2), (LX2 - CLEG / 2, y2, 0.06 + CBAR / 2), CBAR, CBAR, (1, 2), up=(0, 0, 1))

# ---- bags: rounded box (vertical edges rounded, top edges rounded, bottom edges chamfered), two arched handles (strap) ----
for c, name in enumerate(('BagA', 'BagB', 'BagC')):
    CUR = name; fam = (2, 3, 4)[c]
    s45 = math.sin(math.radians(45)); c45 = math.cos(math.radians(45))
    RT = 0.05
    spec = [(0.015, 0.0), (0.0, 0.015), (0.0, BH - RT), (RT, BH)]
    rings = [rrect(BW / 2 - ins, BDP / 2 - ins, max(BR - ins, 0.02), z) for ins, z in spec]
    loft('body', rings, ('bag', c))
    for sy in (-1, 1):
        y = sy * HY; ztop = BH - 0.004   # feet sink 4 mm into the top so the strap meets the cloth
        a0, a1, a2, a3 = (-HX, y, ztop), (-HX + 0.02, y, ztop + HZ), (HX - 0.02, y, ztop + HZ), (HX, y, ztop)
        bar('handles', a0, a1, HW, HT, (fam, 1), up=(0, 1, 0))
        bar('handles', a1, a2, HW, HT, (fam, 1), up=(0, 1, 0))
        bar('handles', a2, a3, HW, HT, (fam, 1), up=(0, 1, 0))

# ---- bottles: hexagonal body and cap, four in a group ----
CUR = 'Bottles'
for x, y, fb, fc in BOTTLES:
    hprism('body', x, y, BTR, 0.0, BTH, (fb, 2))
    hprism('cap', x, y, BCR, BTH, BTH + BCH, (fc, 1))
for i in range(len(BOTTLES)):
    for j in range(i + 1, len(BOTTLES)):
        assert math.dist(BOTTLES[i][:2], BOTTLES[j][:2]) > 2 * BTR + 0.004, (i, j)

# ---------------- export: OBJ per object (Y up), one shared material, flat per-face normals ----------------
to_obj = lambda p: (p[0], p[2], -p[1])
def fmt(v): return " ".join(f"{k:.8f}" for k in v)
meta_objs = {}
for name in OBJS:
    V, F, counts = OB[name]['V'], OB[name]['F'], OB[name]['counts']
    lines = [f'# original fictional waiting-area prop ({name}), in metres, Y up', 'mtllib WaitProps.mtl', f'o {name}']
    lines.extend("v " + fmt(to_obj(p)) for p in V)
    for f in F: lines.extend("vt " + fmt(uv) for uv in f[1])
    lines.extend("vn " + fmt(to_obj(f[2])) for f in F)
    lines.append('s off'); lines.append('usemtl WaitProps')
    edges = Counter(); ranges = {}
    for k, (tri, st, norm, part) in enumerate(F):
        a, b, c = (V[t] for t in tri)
        assert (b - a).cross(c - a).dot(norm) > 1e-12, (name, part)
        for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
        lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
        rl = ranges.setdefault(part, [])
        if rl and rl[-1][1] == k - 1: rl[-1][1] = k
        else: rl.append([k, k])
    assert all(cnt == 1 and edges[(b, a)] == 1 for (a, b), cnt in edges.items()), name
    (out / f'{name}.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
    lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
    used = set()
    meta_objs[name] = dict(
        triangles=len(F), triangles_by_part=dict(counts), ranges_in_obj_order=ranges,
        size_m_width_height_depth=[round(hi[0] - lo[0], 4), round(hi[2] - lo[2], 4), round(hi[1] - lo[1], 4)],
        ground_z_min_m=round(lo[2], 5), closed_parts=True)
(out / 'WaitProps.mtl').write_text("newmtl WaitProps\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd WaitPropsAtlas.png\n", encoding='ascii', newline='\n')


def ncolors(img): return len({px for row in img for px in row})


meta = dict(
    blender=bpy.app.version_string, objects=meta_objs,
    triangles_total=sum(m['triangles'] for m in meta_objs.values()),
    table_m=dict(size=[TW, TD, TH], top_thickness=TT, leg=TLEG, legs_at=[TLX, TLY], lower_bars=dict(section=TBAR, bottom=TBZ)),
    chair_m=dict(seat=[SW, round(SY1 - SY0, 3), SZ1], seat_thickness=round(SZ1 - SZ0, 3), back=[BKZ0, BKZ1, BKT], leg=CLEG, leg1=[L1A, L1B], leg2=[L2A, L2B], lower_bars=CBAR),
    bag_m=dict(size=[BW, BDP, BH], round_vertical=BR, handle=dict(width=HW, thickness=HT, feet_x=HX, y=HY, rise=HZ)),
    bottles_m=dict(body=[2 * BTR, BTH], cap=[2 * BCR, BCH], count=len(BOTTLES)),
    material_slots=1, outline_triangles=0, front='-Y in Blender (+Z in OBJ)',
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=ncolors(pixels), palette_srgb=colors),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='ascii', newline='\n')
print(json.dumps(dict(triangles_total=meta['triangles_total'], per_object={k: v['triangles'] for k, v in meta_objs.items()}, colours=meta['atlas']['colours'])))
