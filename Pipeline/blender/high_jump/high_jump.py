# 2026-12-19 PixelCityLab（指示：Phase 2 陸上競技場 その2 高跳び）：高跳びの一式（マット・支柱2本・バー1本）。Claude Code が書いた。
# 架空の、学校の練習用の高跳びの一式：厚いクッションのマット（6.0×3.0×高さ 0.70m。角は丸く、上の面に覆いの布の継ぎ目、側面に持ち手とつなぎの帯〔絵〕）を、
# 低い台（すのこ。高さ 0.10m）に載せる。マットの前（バーの側）に支柱2本（足の板・柱・バーを載せる受け。柱に高さの目盛りの帯〔絵。数字なし、同じ間隔の短い線だけ〕）、
# 支柱の受けにバー1本（長さ 4.0m。白と赤の縞。両端は四角い端）。助走面（地面の舗装）は Unity の C#（Dan2HighJump）で作る。
# 作り方は ../led_timer/led_timer.py（その1d）と同じ流れ：Python の計算で閉じた角柱を並べ、面の向きは部品の中心から外へそろえ、OBJ と PNG を自分で書き出す。
# 輪郭の線の形は作らない。文字・数字・ロゴ・メーカー名・型番は、どこにも入れない。実在の製品の形は写さない。
# 使い回した所：add・prism・box・bar（角柱と UV）、zone（絵の区画と、まわりへの引き延ばし）、色見本と面の向きの明暗の段、PNG と OBJ の書き出し、閉じた形の確かめ、counts.json（部品ごとの三角形の範囲）。
# 足した所：丸みのある箱（角を丸めた四角の輪を、高さを変えて重ねてつなぐ。loft）、絵の区画への面の向きごとの写し方（上・長い側面・短い側面）、材質は1つ。
"""Create an original, fictional school high-jump set (landing mat on a low pallet, two uprights, one crossbar), without add-ons or external input.
blender -b --factory-startup --python-exit-code 1 -P high_jump.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width (along the bar), Y up, Z depth, in metres. Pivot at the ground at the centre of the mat.
Front (bar / run-up side) faces Blender -Y. No logos, maker names, model numbers, digits or other text anywhere.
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
NAMES = ('HighJump.obj', 'HighJump.mtl', 'HighJumpAtlas.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError("Choose a fresh --out directory")

DPM = 64  # dots per metre (equipment rule)

# ---------------- sizes (metres) ----------------
MW, MD = 6.0, 3.0                    # mat footprint: width along the bar x depth (the proposal 6.0 x 3.0)
ZB, ZT = 0.10, 0.80                  # cushion bottom (= pallet top) / top: cushion 0.70 thick (the proposal 0.70) on a 0.10 pallet
RV = 0.12                            # vertical edges rounded, radius
RT = 0.10                            # top edges rounded, radius
CB = 0.03                            # bottom edges chamfer
NSEG = 3                             # facets per rounded corner
PIN = 0.05                           # pallet inset under the cushion (each side)
PAVE = 0.0                           # base-plate bottom above the pallet bottom. 2026-12-19 (2c): 0, the plates stand on the paving like the pallet (was 0.006 for the 2 run-up paving, turf +6 mm)
POLE = 4 / DPM                       # upright section 0.0625 (the proposal 0.05-0.07); 4 dots, room for the scale band
PH = 2.28                            # upright top (cap to 2.31; the proposal 2.2-2.5)
CLEAR = 0.10                         # gap between the uprights and the mat front
XIN = 2.02                           # inner faces of the uprights at +-2.02 (bar 4.00 + a little play)
XS = XIN + POLE / 2                  # upright centre x
YS = -MD / 2 - CLEAR - POLE / 2      # upright centre y (front of the mat is -MD/2)
PLX, PLY0, PLY1, PLT = 0.25, -2.15, -1.55, 0.025   # base plate: x half 0.25 (0.5 wide), y -2.15..-1.55 (0.6 deep, all in front of the mat), 0.025 thick
BAR_TOP = 1.60                       # bar height (the proposal 1.60)
BD = 0.05                            # bar thickness (the proposal 0.03-0.05; the top of the range, for 2-3 px in the near and eye views)
BL = 4.0                             # bar length (the reference value about 4.0)
BEND = 0.15                          # square end pieces, length
CAR = 0.012                          # carriage wall around the upright
SUP = 0.06                           # bar support length (from the carriage inwards), 0.04 wide
assert PLY1 < -MD / 2 and YS + POLE / 2 <= -MD / 2 - CLEAR + 1e-9

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('1C2C5E', '2C468C', '3E5EAA', '5A7AC6'),  # 0 blue cover (same hue as the old mat, sea2_mat 3E5EAA)
    ('121212', '222222', '343434', '4C4C4C'),  # 1 black webbing / pallet / carriage
    ('3A4046', '5E666C', '8A9298', 'B8C0C4'),  # 2 steel (aluminium): uprights, plates, supports
    ('8E8E88', 'B9B9B2', 'DADAD2', 'F2F2EA'),  # 3 white: bar, scale band
    ('5E1810', '962818', 'C23A22', 'E25A38'),  # 4 red: bar stripes
]
pal = [[bytes.fromhex(s) for s in row] for row in colors]

# ---------------- atlas 512 x 512 ----------------
AW, AH = 512, 512
pixels = [[pal[0][2] for u in range(AW)] for v in range(AH)]


def zone(img, x, y, w, h, fn, pad=4):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))


def hsh(i, j):
    return (i * 73856093 ^ j * 19349663) & 0xffff


# Cushion top: 6.0 x 3.0 m = 384 x 192 dots (column 0 at x = -3, row 0 at y = -1.5 = the front).
TOP = (8, 8, 384, 192)
SEAM_X = (128, 256)            # cover panel seams across the mat at x = -1, +1 (3 panels of 2 m)
SEAM_Y = 32                    # a front strip of 0.5 m (seam at y = -1.0)
PIPE = 6                       # piping line 6 dots in from the edge (where the top meets the rounded edge)
def top_px(x, y):
    if x in (PIPE, TOP[2] - 1 - PIPE) and PIPE <= y <= TOP[3] - 1 - PIPE: return pal[0][3]
    if y in (PIPE, TOP[3] - 1 - PIPE) and PIPE <= x <= TOP[2] - 1 - PIPE: return pal[0][3]
    if PIPE < y < TOP[3] - 1 - PIPE:
        if x in SEAM_X: return pal[0][1]
        if x - 1 in SEAM_X: return pal[0][3]
    if PIPE < x < TOP[2] - 1 - PIPE:
        if y == SEAM_Y: return pal[0][1]
        if y == SEAM_Y + 1: return pal[0][3]
    k = hsh(x, y) % 61
    if k == 0: return pal[0][3]
    if k == 1: return pal[0][1]
    return pal[0][2]
zone(pixels, *TOP, top_px)

# Cushion long sides (front and back): 6.0 x 0.70 m = 384 x 45 dots (row 0 at z = ZB). Connecting straps at the panel joins, handles at the panel centres.
LS = (8, 212, 384, 45)
HANDLE_X = (64, 192, 320)
def side_px(x, y, straps, handles):
    if y <= 2: return pal[0][1]                                         # darker base fabric
    if y >= 43: return pal[0][3]                                        # top edge catches light (piping)
    for s in straps:
        if abs(x - s) <= 1: return pal[1][2] if abs(x - s) == 0 else pal[1][1]   # vertical connecting strap (black webbing)
    for hx in handles:
        if hx - 6 <= x <= hx + 5 and y in (27, 28): return pal[1][2]      # handle: strap stitched along the side
        if hx - 4 <= x <= hx + 3 and y == 25: return pal[1][0]           # its loop hanging below
    k = hsh(x + 1000, y) % 61
    if k == 0: return pal[0][3]
    return pal[0][2]
zone(pixels, *LS, lambda x, y: side_px(x, y, SEAM_X, HANDLE_X))

# Cushion short sides (ends): 3.0 x 0.70 m = 192 x 45 dots, one handle in the middle.
SS = (8, 268, 192, 45)
zone(pixels, *SS, lambda x, y: side_px(x, y, (), (96,)))

# Pallet sides: 5.9 x 0.10 m = 378 x 7 dots, 2.9 x 0.10 m = 186 x 7 dots. Slats with dark gaps every 16 dots.
PL = (8, 324, 378, 7)
PS = (8, 340, 186, 7)
def pallet_px(x, y):
    if y == 6: return pal[1][2]
    if x % 16 in (0, 1) and 1 <= y <= 5: return pal[1][0]
    return pal[1][1]
zone(pixels, *PL, pallet_px)
zone(pixels, *PS, pallet_px)

# Bar: 4.0 m = 256 dots along the bar, stripes 16 dots (0.25 m), white and red.
BAR = (8, 356, 256, 4)
zone(pixels, *BAR, lambda x, y: pal[3][3] if (x // 16) % 2 == 0 else pal[4][2])

# Upright front face: the height scale band (no digits): 4 dots wide x 148 dots high (z from the plate top to PH).
SC = (404, 8, 4, 148)
SC_Z0 = PAVE + PLT
def scale_px(x, y):
    if x == 0: return pal[2][3]                                         # bright edge of the aluminium
    if y % 4 == 0 and x in (1, 2): return pal[1][1]                     # short lines at equal intervals (every 4 dots = 0.0625 m)
    return pal[3][2]                                                    # white band
zone(pixels, *SC, scale_px)

# Colour swatches: 5 materials x 4 steps, 21 x 21 each.
def cell(f, s): return (430 + 23 * s, 18 + 23 * f)
for f in range(len(colors)):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 10, v - 10, 21, 21, lambda x, y, f=f, s=s: pal[f][s], 0)
assert cell(len(colors) - 1, 3)[0] + 11 <= AW and cell(len(colors) - 1, 3)[1] + 11 <= AH and SC[0] + SC[2] + 4 < 430 - 10


def chunk(tag, b):
    return struct.pack(">I", len(b)) + tag + b + struct.pack(">I", binascii.crc32(tag + b) & 0xffffffff)


def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


write_png(out / 'HighJumpAtlas.png', pixels, AW, AH)

# ---------------- shape: closed parts (Blender space until export) ----------------
V = []; F = []; counts = Counter()
EPS = 1e-6


def add(part, points, polys, style):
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
            if style == 'cushion' and axis == 2 and n.z > 0:
                u, v = TOP[0] + (x + MW / 2) * DPM, TOP[1] + (y + MD / 2) * DPM
            elif style == 'cushion' and axis == 1:
                u, v = LS[0] + (x + MW / 2) * DPM, LS[1] + (z - ZB) * DPM
            elif style == 'cushion' and axis == 0:
                u, v = SS[0] + (y + MD / 2) * DPM, SS[1] + (z - ZB) * DPM
            elif style == 'pallet' and axis == 1:
                u, v = PL[0] + (x + MW / 2 - PIN) * DPM, PL[1] + z * DPM
            elif style == 'pallet' and axis == 0:
                u, v = PS[0] + (y + MD / 2 - PIN) * DPM, PS[1] + z * DPM
            elif style == 'bar':
                u, v = BAR[0] + (x + BL / 2) * DPM, BAR[1] + 2.0
            elif style == 'upright' and axis == 1 and n.y < 0:
                xl = x - (center.x - POLE / 2)
                u, v = SC[0] + xl * DPM, SC[1] + (z - SC_Z0) * DPM
            else:
                f, s = {'cushion': (0, 1), 'pallet': (1, 1), 'upright': (2, 2), 'bar': (3, 3)}.get(style, style)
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
    """Axis-aligned closed box from corner lo to corner hi."""
    (x0, y0, z0), (x1, y1, z1) = lo, hi
    assert x1 > x0 and y1 > y0 and z1 > z0, part
    prism(part, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0), style)


def rrect(hx, hy, r, z):
    """Rounded rectangle (half sizes hx, hy, corner radius r) at height z, counter-clockwise seen from above, NSEG facets per corner."""
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for k in range(NSEG + 1):
            a = math.radians(a0 + 90 * k / NSEG)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a), z))
    return pts


def loft(part, rings, style):
    """Closed shape from rings with the same number of points (bottom ring first): bands between rings, a cap at each end."""
    m = len(rings[0]); pts = [p for r in rings for p in r]
    polys = [list(range(m))[::-1], list(range(m * (len(rings) - 1), m * len(rings)))]
    for k in range(len(rings) - 1):
        for j in range(m):
            polys.append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    add(part, pts, polys, style)


# ---- mat: pallet, then the cushion (rounded vertical edges, rounded top edges, chamfered bottom edges) ----
box('pallet', (-MW / 2 + PIN, -MD / 2 + PIN, 0.0), (MW / 2 - PIN, MD / 2 - PIN, ZB), 'pallet')
s45 = math.sin(math.radians(45)); c45 = math.cos(math.radians(45))
ring_spec = [(CB, ZB), (0.0, ZB + CB), (0.0, ZT - RT), (RT * (1 - c45), ZT - RT + RT * s45), (RT, ZT)]   # (inset, z)
rings = [rrect(MW / 2 - ins, MD / 2 - ins, max(RV - ins, 0.02), z) for ins, z in ring_spec]
loft('cushion', rings, 'cushion')

# ---- uprights: base plate, upright with the scale band on its front face, cap, carriage at the bar height, bar support ----
for sx in (-1, 1):
    xc = sx * XS
    box('plate', (xc - PLX, PLY0, PAVE), (xc + PLX, PLY1, PAVE + PLT), (2, 1))
    box('upright', (xc - POLE / 2, YS - POLE / 2, PAVE + PLT), (xc + POLE / 2, YS + POLE / 2, PH), 'upright')
    box('cap', (xc - POLE / 2 - .005, YS - POLE / 2 - .005, PH), (xc + POLE / 2 + .005, YS + POLE / 2 + .005, PH + .03), (1, 2))
    cz0, cz1 = BAR_TOP - BD - .08, BAR_TOP - BD + .02
    box('carriage', (xc - POLE / 2 - CAR, YS - POLE / 2 - CAR, cz0), (xc + POLE / 2 + CAR, YS + POLE / 2 + CAR, cz1), (1, 2))
    xi = xc - sx * (POLE / 2 + CAR)                    # carriage inner face
    xa, xb = sorted((xi, xi - sx * SUP))
    box('support', (xa, YS - .02, BAR_TOP - BD - .012), (xb, YS + .02, BAR_TOP - BD), (2, 3))

# ---- bar: an 8-sided tube with a flat underside resting on the supports, square end pieces ----
ap8 = BD / 2; R8 = ap8 / math.cos(math.pi / 8); zc = BAR_TOP - BD / 2
ring = [(-BL / 2 + BEND, YS + R8 * math.cos(math.pi / 8 + k * math.pi / 4), zc + R8 * math.sin(math.pi / 8 + k * math.pi / 4)) for k in range(8)]
prism('bar', ring, (BL - 2 * BEND, 0, 0), 'bar')
for sx in (-1, 1):
    xa, xb = sorted((sx * (BL / 2 - BEND), sx * BL / 2))
    box('bar_ends', (xa, YS - BD / 2, BAR_TOP - BD), (xb, YS + BD / 2, BAR_TOP), (3, 2))
assert abs(min(p[2] for p in ring) - (BAR_TOP - BD)) < 1e-9          # flat underside on the supports

# ---------------- export: OBJ (Y up), one material, flat per-face normals ----------------
to_obj = lambda p: (p[0], p[2], -p[1])
def fmt(v): return " ".join(f"{k:.8f}" for k in v)
lines = ['# original fictional school high-jump set (mat on a pallet, two uprights, a crossbar), in metres, Y up', 'mtllib HighJump.mtl', 'o HighJump']
lines.extend("v " + fmt(to_obj(p)) for p in V)
for f in F: lines.extend("vt " + fmt(uv) for uv in f[1])
lines.extend("vn " + fmt(to_obj(f[2])) for f in F)
lines.append('s off'); lines.append('usemtl HighJump')
edges = Counter(); ranges = {}
for k, (tri, st, norm, part) in enumerate(F):
    a, b, c = (V[t] for t in tri)
    assert (b - a).cross(c - a).dot(norm) > 1e-12, part
    for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
    lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
    rl = ranges.setdefault(part, [])
    if rl and rl[-1][1] == k - 1: rl[-1][1] = k
    else: rl.append([k, k])
assert all(cnt == 1 and edges[(b, a)] == 1 for (a, b), cnt in edges.items())
(out / 'HighJump.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
(out / 'HighJump.mtl').write_text("newmtl HighJump\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd HighJumpAtlas.png\n", encoding='ascii', newline='\n')


def ncolors(img): return len({px for row in img for px in row})


def bbox(part):
    ps = [V[i] for f in F if f[3] == part for i in f[0]]
    return [round(min(p[j] for p in ps), 4) for j in range(3)] + [round(max(p[j] for p in ps), 4) for j in range(3)]


lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
groups = {'mat': ['pallet', 'cushion'], 'uprights': ['plate', 'upright', 'cap', 'carriage', 'support'], 'bar': ['bar', 'bar_ends']}
meta = dict(
    blender=bpy.app.version_string,
    dimensions_m_width_height_depth=[round(hi[0] - lo[0], 4), round(hi[2] - lo[2], 4), round(hi[1] - lo[1], 4)],
    mat_m=[MW, MD, ZT - ZB], pallet_m=[MW - 2 * PIN, MD - 2 * PIN, ZB], mat_top_m=ZT, rounding_m=dict(vertical=RV, top=RT, bottom_chamfer=CB, facets=NSEG),
    upright_m=dict(section=POLE, top=PH + .03, centre_x=round(XS, 5), centre_y=round(YS, 5), gap_to_mat=CLEAR, inner_faces=XIN, plate=[2 * PLX, PLY1 - PLY0, PLT]),
    bar_m=dict(length=BL, thickness=BD, top=BAR_TOP, ends=BEND, y=round(YS, 5), stripe=16 / DPM), paving_top_above_turf_m=PAVE,
    triangles=len(F), triangles_by_part=dict(counts),
    triangles_by_group={g: sum(counts[p] for p in ps) for g, ps in groups.items()},
    bbox_by_part_blender_m={p: bbox(p) for p in counts},
    ranges_in_obj_order=ranges, material_slots=1, outline_triangles=0, closed_parts=True, ground_z_min_m=round(lo[2], 5),
    front='-Y in Blender (+Z in OBJ before Unity mirrors X)',
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=ncolors(pixels), palette_srgb=colors),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='ascii', newline='\n')
print(json.dumps(meta))
