# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その6 「放課後の練習の風景」に、仮の人物と小物を足す）：練習の小物。Claude Code が書いた。
# 架空の、学校の陸上部の練習の小物：コーン（四角い台と、白い帯）、ハードル（今ある「積んだハードル」〔Dan2Stadium.Props の Sea2_Hurdles の 1台〕と同じ寸法を、立てた向きで）、
# スターティングブロック（レールと、傾いた足の台 2つ）、ボトルのかご（ふちのある箱と、ボトル 6本）、ミニハードル（低い練習用。足・支柱・横の棒）、たたんだ上着（角の丸い板。上の面に白い線）。
# 作り方は ../waiting_area/waiting_props.py（その3）と同じ流れ：Python の計算で閉じた角柱・回転体を並べ、面の向きは部品の中心から外へそろえ、OBJ と PNG を自分で書き出す。
# 輪郭の線の形は作らない。文字・数字・ロゴ・メーカー名・型番は、どこにも入れない。実在の製品の形は写さない。
# 細い物（ハードルの支柱 4cm・横の板の厚み 3.2cm、ミニハードルの棒 3.5cm、ブロックのレール 7cm）は、近景（約 75画素/m）で 2.4〜5画素になる値にした。
"""Create original, fictional track-practice props for a school team (cone, standing hurdle, starting block, bottle crate with six bottles, mini hurdle, folded jacket).
blender -b --factory-startup --python-exit-code 1 -P practice_props.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width, Y up, Z depth, in metres. Pivot at the ground at the centre of each object.
Front is Blender -Y (= OBJ +Z): the hurdle's feet point both ways, the starting block's front (start line side) is -Y. No logos, maker names, model numbers, digits or other text anywhere.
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
OBJS = ('Cone', 'Hurdle', 'StartBlock', 'BottleCrate', 'MiniHurdle', 'Jacket')
NAMES = tuple(f'{o}.obj' for o in OBJS) + ('PracticeProps.mtl', 'PracticePropsAtlas.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError("Choose a fresh --out directory")

DPM = 64  # dots per metre (equipment rule)

# ---------------- sizes (metres) ----------------
# cone: square base plate, 8-sided body with one white band
CB, CBT = 0.22, 0.025                       # base plate width, thickness
CR0, CR1, CR2, CR3 = 0.085, 0.052, 0.040, 0.016   # radii at the base top, band bottom, band top, tip
CZ1, CZ2, CZ3 = 0.17, 0.22, 0.31            # heights: band bottom, band top, tip
# hurdle (the stacked one in Dan2Stadium.Props, standing): width 1.2, top board 0.72-0.82, uprights 4 cm, feet 0.64 long
HW, HB0, HB1, HBT = 1.20, 0.72, 0.82, 0.032     # width, board bottom / top, board thickness
HU, HFL, HFH = 0.04, 0.64, 0.048                 # upright section, foot length, foot height
HSEG = 6                                          # board stripes (white / black)
# starting block
SRL, SRW, SRH = 0.80, 0.07, 0.035           # rail length, width, height
SPW, SPD, SPH = 0.11, 0.13, 0.16            # pedal width, depth (along the rail), height
SPEDALS = [(-0.09, -0.16), (0.09, 0.12)]    # (x, y front edge) of the two pedals
# bottle crate (open top) and six bottles
KW, KD, KH, KT = 0.40, 0.27, 0.17, 0.015    # outer width, depth, height, wall thickness
BR, BH, CPR, CPH = 0.034, 0.22, 0.022, 0.03 # bottle radius, body height (from the crate floor), cap radius, cap height
BXY = [(x, y) for y in (-0.065, 0.065) for x in (-0.12, 0.0, 0.12)]
BCAP = [5, 4, 0, 4, 5, 0]                   # cap colour family per bottle
# mini hurdle
MW, MH, MS, MFL = 0.60, 0.20, 0.035, 0.24   # width, height (top of the bar), bar / post section, foot length
# folded jacket
JW, JD, JH, JR = 0.36, 0.28, 0.06, 0.05     # width, depth, height, corner radius
NSEG = 2

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('8A3A0E', 'B8521A', 'E06F26', 'F08F45'),  # 0 orange: cone
    ('8E9296', 'B4B8BC', 'D8DCDE', 'F0F2F2'),  # 1 white: cone band, hurdle stripes, bottles
    ('141619', '232629', '363A3F', '52575E'),  # 2 charcoal: hurdle stripes, block pedals, mini hurdle feet
    ('3A4046', '5E666C', '8A9298', 'B8C0C4'),  # 3 steel: hurdle uprights and feet, block rail
    ('14284E', '1F3D73', '2E5A9E', '4A7CC0'),  # 4 blue: crate, jacket, caps
    ('7A5A0A', 'A8800F', 'D4A818', 'ECC848'),  # 5 yellow: mini hurdle bar, caps
]
pal = [[bytes.fromhex(s) for s in row] for row in colors]

# ---------------- atlas 128 x 128 ----------------
AW, AH = 128, 128
pixels = [[pal[3][2] for u in range(AW)] for v in range(AH)]


def zone(img, x, y, w, h, fn, pad=2):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))


# Jacket top: 0.36 x 0.28 m = 23 x 18 dots (column 0 at x = -0.18, row 0 at y = -0.14 = the front). Navy, a white stripe along the sleeve fold, a collar fold line.
JTOP = (70, 4, 24, 19)
def jacket_top(x, y):
    p = pal[4]
    if y in (4, 5) and 1 <= x <= 21: return pal[1][3] if y == 4 else pal[1][2]   # white stripe (2 dots)
    if y == 13 and 2 <= x <= 20: return p[1]                                       # collar fold line
    if y >= 14 and 6 <= x <= 16: return p[3]                                       # collar catches the light
    if x in (0, 22) or y in (0, 18): return p[1]                                   # rounded edge
    return p[2]
zone(pixels, *JTOP, jacket_top)
JSIDE = (70, 30, 24, 6)
def jacket_side(x, y):
    p = pal[4]
    if y == 2: return p[0]          # the fold between the layers
    if y == 5: return p[2]
    return p[1]
zone(pixels, *JSIDE, jacket_side)


# Colour swatches: 6 materials x 4 steps, 11 x 11 each.
def cell(f, s): return (4 + 14 * s + 5, 4 + 14 * f + 5)
for f in range(len(colors)):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 5, v - 5, 11, 11, lambda x, y, f=f, s=s: pal[f][s], 0)
assert cell(5, 3)[0] + 6 <= JTOP[0] - 2 and cell(5, 3)[1] + 6 <= AH and JSIDE[1] + JSIDE[3] + 2 < AH


def chunk(tag, b):
    return struct.pack(">I", len(b)) + tag + b + struct.pack(">I", binascii.crc32(tag + b) & 0xffffffff)


def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


write_png(out / 'PracticePropsAtlas.png', pixels, AW, AH)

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
            if style == 'jacket' and axis == 2 and n.z > 0:
                u, v = JTOP[0] + (x + JW / 2) * DPM, JTOP[1] + (y + JD / 2) * DPM
            elif style == 'jacket' and axis in (0, 1):
                along = (y + JD / 2) if axis == 0 else (x + JW / 2)
                u, v = JSIDE[0] + along * DPM, JSIDE[1] + z * DPM
            else:
                f, s = {'jacket': (4, 0)}.get(style, style)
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


def ring(cx, cy, r, z, n=8, rot=22.5):
    return [(cx + r * math.cos(math.radians(rot + 360 * k / n)), cy + r * math.sin(math.radians(rot + 360 * k / n)), z) for k in range(n)]


def loft(part, rings, style):
    m = len(rings[0]); pts = [p for r in rings for p in r]
    polys = [list(range(m))[::-1], list(range(m * (len(rings) - 1), m * len(rings)))]
    for k in range(len(rings) - 1):
        for j in range(m):
            polys.append((k * m + j, k * m + (j + 1) % m, (k + 1) * m + (j + 1) % m, (k + 1) * m + j))
    add(part, pts, polys, style)


def rrect(hx, hy, r, z):
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for k in range(NSEG + 1):
            a = math.radians(a0 + 90 * k / NSEG)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a), z))
    return pts


# ---- cone: square base plate, body in three closed pieces (orange / white band / orange tip) ----
CUR = 'Cone'
box('base', (-CB / 2, -CB / 2, 0.0), (CB / 2, CB / 2, CBT), (0, 1))
loft('body', [ring(0, 0, CR0, CBT), ring(0, 0, CR1, CZ1)], (0, 2))
loft('band', [ring(0, 0, CR1, CZ1), ring(0, 0, CR2, CZ2)], (1, 2))
loft('tip', [ring(0, 0, CR2, CZ2), ring(0, 0, CR3, CZ3)], (0, 2))

# ---- hurdle: two feet (T: the upright stands at the middle of each foot), two uprights, a top board in six stripes ----
CUR = 'Hurdle'
ux0, ux1 = HW / 2 - HU, HW / 2
for sx in (-1, 1):
    lo, hi = sorted((sx * ux0, sx * ux1))
    box('feet', (lo, -HFL / 2, 0.0), (hi, HFL / 2, HFH), (3, 1))
    box('uprights', (lo, -HU / 2, HFH), (hi, HU / 2, HB1 - 0.02), (3, 2))
bw = (HW - 0.01) / HSEG
for k in range(HSEG):
    x0 = -(HW - 0.01) / 2 + k * bw
    box('board', (x0, -HBT / 2, HB0), (x0 + bw, HBT / 2, HB1), (1, 2) if k % 2 == 0 else (2, 1))

# ---- starting block: rail along y, two wedge pedals (inclined face toward +y = behind the runner) ----
CUR = 'StartBlock'
box('rail', (-SRW / 2, -SRL / 2, 0.0), (SRW / 2, SRL / 2, SRH), (3, 2))
for px, py in SPEDALS:
    x0, x1 = px - SPW / 2, px + SPW / 2
    prof = [(py, 0.0), (py + SPD, 0.0), (py, SPH)]   # (y, z): the pedal leans back
    prism('pedals', [(x0, y, z) for y, z in prof], (SPW, 0, 0), (2, 2))
    assert abs(px) - SPW / 2 >= SRW / 2 - 0.001, 'pedal overlaps the rail sideways'

# ---- bottle crate: floor and four walls (open top), six bottles with caps ----
CUR = 'BottleCrate'
box('crate', (-KW / 2, -KD / 2, 0.0), (KW / 2, KD / 2, KT), (4, 1))
box('crate', (-KW / 2, -KD / 2, KT), (KW / 2, -KD / 2 + KT, KH), (4, 2))
box('crate', (-KW / 2, KD / 2 - KT, KT), (KW / 2, KD / 2, KH), (4, 2))
box('crate', (-KW / 2, -KD / 2 + KT, KT), (-KW / 2 + KT, KD / 2 - KT, KH), (4, 2))
box('crate', (KW / 2 - KT, -KD / 2 + KT, KT), (KW / 2, KD / 2 - KT, KH), (4, 2))
for (x, y), fc in zip(BXY, BCAP):
    loft('bottles', [ring(x, y, BR, KT), ring(x, y, BR, KT + BH - 0.03), ring(x, y, CPR + 0.004, KT + BH)], (1, 2))
    loft('caps', [ring(x, y, CPR, KT + BH - 0.004), ring(x, y, CPR, KT + BH + CPH)], (fc, 2))
    assert abs(x) + BR <= KW / 2 - KT and abs(y) + BR <= KD / 2 - KT, 'bottle outside the crate'
for i in range(len(BXY)):
    for j in range(i + 1, len(BXY)):
        assert math.dist(BXY[i], BXY[j]) > 2 * BR + 0.004, (i, j)

# ---- mini hurdle: two feet, two posts, a top bar ----
CUR = 'MiniHurdle'
for sx in (-1, 1):
    lo, hi = sorted((sx * (MW / 2 - MS), sx * MW / 2))
    box('feet', (lo, -MFL / 2, 0.0), (hi, MFL / 2, 0.025), (2, 1))
    box('posts', (lo, -MS / 2, 0.025), (hi, MS / 2, MH - MS), (2, 2))
box('bar', (-(MW - 0.01) / 2, -MS / 2, MH - MS), ((MW - 0.01) / 2, MS / 2, MH), (5, 2))

# ---- folded jacket: one rounded slab, slightly lower at the front edge ----
CUR = 'Jacket'
rings = [rrect(JW / 2 - 0.01, JD / 2 - 0.01, JR - 0.01, 0.0), rrect(JW / 2, JD / 2, JR, 0.012), rrect(JW / 2, JD / 2, JR, JH - 0.012), rrect(JW / 2 - 0.012, JD / 2 - 0.012, JR - 0.012, JH)]
loft('jacket', rings, 'jacket')

# ---------------- export: OBJ per object (Y up), one shared material, flat per-face normals ----------------
to_obj = lambda p: (p[0], p[2], -p[1])
def fmt(v): return " ".join(f"{k:.8f}" for k in v)
meta_objs = {}
for name in OBJS:
    V, F, counts = OB[name]['V'], OB[name]['F'], OB[name]['counts']
    lines = [f'# original fictional track-practice prop ({name}), in metres, Y up', 'mtllib PracticeProps.mtl', f'o {name}']
    lines.extend("v " + fmt(to_obj(p)) for p in V)
    for f in F: lines.extend("vt " + fmt(uv) for uv in f[1])
    lines.extend("vn " + fmt(to_obj(f[2])) for f in F)
    lines.append('s off'); lines.append('usemtl PracticeProps')
    edges = Counter()
    for k, (tri, st, norm, part) in enumerate(F):
        a, b, c = (V[t] for t in tri)
        assert (b - a).cross(c - a).dot(norm) > 1e-12, (name, part)
        for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
        lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
    assert all(cnt == 1 and edges[(b, a)] == 1 for (a, b), cnt in edges.items()), name
    (out / f'{name}.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
    lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
    meta_objs[name] = dict(
        triangles=len(F), triangles_by_part=dict(counts),
        size_m_width_height_depth=[round(hi[0] - lo[0], 4), round(hi[2] - lo[2], 4), round(hi[1] - lo[1], 4)],
        ground_z_min_m=round(lo[2], 5), closed_parts=True)
(out / 'PracticeProps.mtl').write_text("newmtl PracticeProps\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd PracticePropsAtlas.png\n", encoding='ascii', newline='\n')


def ncolors(img): return len({px for row in img for px in row})


meta = dict(
    blender=bpy.app.version_string, objects=meta_objs,
    triangles_total=sum(m['triangles'] for m in meta_objs.values()),
    cone_m=dict(base=[CB, CBT], radii=[CR0, CR1, CR2, CR3], heights=[CZ1, CZ2, CZ3]),
    hurdle_m=dict(width=HW, board=[HB0, HB1, HBT], upright=HU, foot=[HFL, HFH], stripes=HSEG),
    start_block_m=dict(rail=[SRL, SRW, SRH], pedal=[SPW, SPD, SPH], pedals=SPEDALS),
    crate_m=dict(size=[KW, KD, KH], wall=KT, bottle=[BR, BH, CPR, CPH], bottles=len(BXY)),
    mini_hurdle_m=dict(width=MW, height=MH, section=MS, foot=MFL),
    jacket_m=dict(size=[JW, JD, JH], corner=JR),
    material_slots=1, outline_triangles=0, front='-Y in Blender (+Z in OBJ)',
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=ncolors(pixels), palette_srgb=colors),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='ascii', newline='\n')
print(json.dumps(dict(triangles_total=meta['triangles_total'], per_object={k: v['triangles'] for k, v in meta_objs.items()}, colours=meta['atlas']['colours'])))
