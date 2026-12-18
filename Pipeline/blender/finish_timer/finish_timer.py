# 2026-12-19 PixelCityLab（指示：Phase 2 陸上競技場 その1c）：電光のタイマー（架空の横長の箱1台）の形と絵を作る。Claude Code が書いた。
# 作り方は ../hq_tent/tent_study_notext.py（ChatGPT の本部テントのスクリプト）と同じ流れ：Python の計算で閉じた角柱を並べ、
# 面の向きは角柱の中心から外へそろえ、OBJ と PNG を自分で書き出す（Blender の書き出しは使わない）。輪郭の線の形は作らない。
# 使い回した所：add・prism・block・bar（角柱と UV）、zone（絵の区画と、まわりへの引き延ばし）、PNG の書き出し、閉じた形の確かめ、counts.json。
# 変えた所：材質が2つ（筐体の絵 TimerBody と、表示の面 TimerDisplay）。表示の面は、3つの版×8コマの絵を、1枚に並べる（Unity で、絵の位置をずらして切り替える）。
"""Create an original, fictional LED practice timer (one wide box on two legs), without add-ons or external input.
blender -b --factory-startup --python-exit-code 1 -P finish_timer.py -- --out <fresh dir>
Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width, Y up, Z depth, in metres. Pivot at ground centre. Front (display) faces Blender -Y.
No digits, letters, logos or seven-segment shapes anywhere: the display shows dots, a ring with a moving dot, and two bars.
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
ap.add_argument('--leg', type=float, default=.065)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
if not (.045 <= args.leg <= .095):
    ap.error("leg .045 to .095 (metres)")
out = Path(args.out).expanduser().resolve()
out.mkdir(parents=True, exist_ok=True)
NAMES = ('Timer.obj', 'Timer.mtl', 'TimerAtlas.png', 'TimerDisplayBase.png', 'TimerDisplayEmit.png', 'counts.json')
if any((out / k).exists() for k in NAMES):
    raise FileExistsError("Choose a fresh --out directory")

DPM = 64  # dots per metre (equipment rule, same as the tent)

# ---------------- sizes (metres) ----------------
W, H, D = 1.10, 0.32, 0.13          # box
ZC = 1.05                           # display centre height
Z0, Z1 = ZC - H / 2, ZC + H / 2     # 0.89 .. 1.21
YF, YB = -D / 2, D / 2              # front plane of the frame, back plane of the body
RECESS = 0.025                      # display sits this far behind the frame front
YR = -0.030                         # back of the frame ring = front of the body block
YD = YF + RECESS                    # display front (-0.040)
WIN_W, WIN_H = 63 / DPM, 14 / DPM   # window 0.984 x 0.219 (whole dots)
WX = WIN_W / 2
WZ0, WZ1 = ZC - WIN_H / 2, ZC + WIN_H / 2
VISOR_OUT = 0.045
LEG = args.leg
LX = 0.38                           # legs at x = -LX, +LX
FOOT = (0.12, 0.40, 0.03)           # foot plate (x, y, z)

# ---------------- palette: one hue, four steps per material ----------------
colors = [
    ('20262B', '343C43', '4F5961', '76838C'),  # 0 housing (painted metal, dark slate)
    ('303D47', '637787', '9AACB4', 'D9E2DE'),  # 1 steel (legs, handles) - same as the tent
    ('192129', '2A343D', '425058', '5E7078'),  # 2 joints, feet, cable gland - same as the tent
]
disp_colors = ('120E0A', '3A2C1C', 'C8761E', 'FFC45C')  # display: window, unlit dot, lit edge, lit core (amber)
pal = [[bytes.fromhex(s) for s in row] for row in colors]
dpal = [bytes.fromhex(s) for s in disp_colors]
BLACK = b'\x00\x00\x00'

# ---------------- body atlas 256 x 128 ----------------
AW, AH = 256, 128
pixels = [[pal[0][1] for u in range(AW)] for v in range(AH)]


def zone(img, x, y, w, h, fn, pad=4):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            img[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))


# Frame front: 71 x 22 dots. Window spans columns 4..66 and rows 4..17 (covered by the display, never seen on the frame).
FR = (8, 8)
FR_LEFT = WX * DPM - 4      # dots from x=-WX back to the zone's column 0 edge (u = 4 at x = -WX)
def frame_uv(x, z):
    return FR[0] + 4 + (x + WX) * DPM, FR[1] + 4 + (z - WZ0) * DPM
def frame_px(x, y):
    if y >= 20: return pal[0][3]                       # top edge catches light (the zone ends 0.24 dot into row 21)
    if y <= 1: return pal[0][1]                        # bottom edge (row 0 is only 0.24 dot)
    if 4 <= x <= 66 and y in (3, 18): return pal[0][1]  # lip line under / over the window
    if y in range(4, 18) and x in (3, 67): return pal[0][1]  # lip line beside the window
    return pal[0][2]
zone(pixels, FR[0], FR[1], 71, 22, frame_px)

# Back lid: 0.90 x 0.22 m -> 58 x 15 dots. A darker gap all round, a light top edge.
LID = (8, 44)
LID_W, LID_H = 0.90, 0.22
LID_Z0 = ZC - LID_H / 2
def lid_px(x, y):
    if x in (0, 57) or y in (0, 14): return pal[0][0]
    if y == 13: return pal[0][3]
    return pal[0][2]
zone(pixels, LID[0], LID[1], 58, 15, lid_px)

# Leg: LEG*64 dots around, from the foot top (z 0.03) to the mounting plate (z 0.878).
LEG_Z0, LEG_Z1 = FOOT[2], Z0 - 0.012
leg_dots = max(3, round(LEG * DPM))
LG = (92, 8)
def leg_px(x, y):
    if y < 3: return pal[1][1]
    return pal[1][3 if x == 0 else 2]
zone(pixels, LG[0], LG[1], leg_dots, round((LEG_Z1 - LEG_Z0) * DPM) + 1, leg_px)

# Colour swatches: 3 materials x 4 steps, 21 x 21 each.
def cell(f, s): return (140 + 23 * s, 14 + 23 * f)
for f in range(3):
    for s in range(4):
        u, v = cell(f, s)
        zone(pixels, u - 10, v - 10, 21, 21, lambda x, y, f=f, s=s: pal[f][s], 0)

# ---------------- display atlas 256 x 256: 3 versions (columns) x 8 frames (rows) ----------------
DW, DH = 256, 256
SLOT_W, SLOT_H = 72, 24          # slot origins on multiples of 8 (mip levels up to 3 stay inside a slot)
WIN_X, WIN_Y = 4, 5              # window inside the slot
NW, NH = 63, 14                  # window in dots
FRAMES = 8
SECONDS = (0.5, 0.5, 0.75)       # seconds per frame for T1, T2, T3 (chosen here)
base_img = [[dpal[0] for u in range(DW)] for v in range(DH)]
emit_img = [[BLACK for u in range(DW)] for v in range(DH)]


def disk(g, cx, cy, r, rcore, lit):
    """Round dot: texel centres within r of (cx, cy). Lit: core inside rcore, edge outside. Unlit: dim."""
    for j in range(NH):
        for i in range(NW):
            d = math.hypot(i + .5 - cx, j + .5 - cy)
            if d <= r:
                g[j][i] = (3 if d <= rcore else 2) if lit else max(g[j][i], 1)


def frame_t1(f):
    """T1: a row of 7 dots that fills from left to right (frame f lights f dots; 0 = none), and a round lamp blinking every frame."""
    g = [[0] * NW for _ in range(NH)]
    for k in range(7):
        disk(g, 3 + 7 * k + 2, 7, 2.0, 1.0, k < f)
    disk(g, 54 + 3, 7, 3.0, 2.0, f % 2 == 0)
    return g


def frame_t2(f):
    """T2: a plain ring (no ticks) and one dot going round it clockwise, 8 steps; the previous step stays as a dim edge-coloured trail."""
    g = [[0] * NW for _ in range(NH)]
    cx, cy, rr = 31.5, 7.0, 5.5
    for j in range(NH):
        for i in range(NW):
            if abs(math.hypot(i + .5 - cx, j + .5 - cy) - rr) <= .55: g[j][i] = 1
    for k, shade in ((f - 1, 2), (f, 3)):
        a = math.radians(90 - 45 * (k % FRAMES))
        # Snap to a texel corner and take the 4 texels around it: a 2 x 2 dot (a radius around a texel centre gives a '+' shape).
        px, py = round(cx + rr * math.cos(a)), round(cy + rr * math.sin(a))
        for j in range(NH):
            for i in range(NW):
                if math.hypot(i + .5 - px, j + .5 - py) <= 1.0: g[j][i] = max(g[j][i], shade)
    return g


def frame_t3(f):
    """T3: two bars. The upper bar grows in 8 steps; the lower bar stays at the same length. The unlit rest of each bar is dim."""
    g = [[0] * NW for _ in range(NH)]
    x0, n = 3, 57
    up = round(n * (f + 1) / FRAMES)
    low = 40
    for rows, length in (((8, 9, 10), up), ((3, 4, 5), low)):
        for j in rows:
            for i in range(n):
                if i < length: g[j][x0 + i] = 3 if j == rows[1] else 2
                else: g[j][x0 + i] = 1
    return g


makers = (frame_t1, frame_t2, frame_t3)
for col, mk in enumerate(makers):
    for f in range(FRAMES):
        g = mk(f)
        sx, sy = col * SLOT_W, f * SLOT_H
        zone(base_img, sx + WIN_X, sy + WIN_Y, NW, NH, lambda x, y, g=g: dpal[g[y][x]], 4)
        zone(emit_img, sx + WIN_X, sy + WIN_Y, NW, NH, lambda x, y, g=g: dpal[g[y][x]] if g[y][x] >= 2 else BLACK, 4)


def chunk(tag, b):
    return struct.pack(">I", len(b)) + tag + b + struct.pack(">I", binascii.crc32(tag + b) & 0xffffffff)


def write_png(path, img, w, h):
    raw = b''.join(b'\0' + b''.join(row) for row in reversed(img))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


write_png(out / 'TimerAtlas.png', pixels, AW, AH)
write_png(out / 'TimerDisplayBase.png', base_img, DW, DH)
write_png(out / 'TimerDisplayEmit.png', emit_img, DW, DH)

# ---------------- shape: closed prisms (Blender space until export) ----------------
V = []; F = []; counts = Counter(); mats = Counter()


def add(part, points, polys, style):
    pts = list(map(Vector, points)); base = len(V); V.extend(pts)
    center = sum(pts, Vector()) / len(pts)
    for ids in polys:
        ids = list(ids)
        a, b, c = [pts[i] for i in ids[:3]]
        n = (b - a).cross(c - a).normalized()
        if n.dot(a - center) < 0: ids.reverse(); n = -n
        uv = []; mat = 'TimerBody'
        for i in ids:
            x, y, z = pts[i]
            if style == 'display' and n.y < -.95:
                mat = 'TimerDisplay'
                u = WIN_X + (x + WX) * DPM; v = WIN_Y + (z - WZ0) * DPM
                assert -1e-6 <= u - WIN_X <= NW + 1e-6 and -1e-6 <= v - WIN_Y <= NH + 1e-6
                uv.append((u / DW, v / DH)); continue
            if style == 'frame' and n.y < -.95:
                u, v = frame_uv(x, z)
            elif style == 'lid' and n.y > .95:
                u = LID[0] + (x + LID_W / 2) / LID_W * 58; v = LID[1] + (z - LID_Z0) / LID_H * 15
            elif style == 'leg' and abs(n.z) < .2:
                u = LG[0] + ((x - center.x if abs(n.y) > .5 else y - center.y) / LEG + .5) * leg_dots
                v = LG[1] + (z - LEG_Z0) * DPM
            else:
                f, s = {'frame': (0, 2), 'lid': (0, 2), 'leg': (1, 2), 'display': (0, 0)}.get(style, style)
                s = max(0, min(3, s + (1 if n.z > .45 else -1 if n.z < -.45 else 0)))
                u, v = cell(f, s)
                axis = max(range(3), key=lambda j: abs(n[j]))
                u += (pts[i][(axis + 1) % 3] - center[(axis + 1) % 3]) * 2
                v += (pts[i][(axis + 2) % 3] - center[(axis + 2) % 3]) * 2
            assert 0 <= u < AW and 0 <= v < AH, (part, u, v)
            uv.append((u / AW, v / AH))
        for j in range(1, len(ids) - 1):
            ii = (0, j, j + 1)
            F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n.copy(), mat))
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


# Box: body behind, frame ring in front (the window is a real 0.025 m recess), display panel at the back of the recess.
box('body', (-W / 2, YR, Z0), (W / 2, YB, Z1), (0, 1))
box('frame', (-W / 2, YF, WZ1), (W / 2, YR, Z1), 'frame')        # top bar
box('frame', (-W / 2, YF, Z0), (W / 2, YR, WZ0), 'frame')        # bottom bar
box('frame', (-W / 2, YF, WZ0), (-WX, YR, WZ1), 'frame')         # left bar
box('frame', (WX, YF, WZ0), (W / 2, YR, WZ1), 'frame')           # right bar
box('display', (-WX, YD, WZ0), (WX, YR, WZ1), 'display')         # only its front face uses the display material
# Visor: a roof plate over the whole top, 0.045 m out in front of the frame.
box('visor', (-W / 2 - .02, YF - VISOR_OUT, Z1), (W / 2 + .02, YB + .01, Z1 + .02), (0, 2))
# Back: raised service lid and a carrying handle on two stand-offs.
box('lid', (-LID_W / 2, YB, LID_Z0), (LID_W / 2, YB + .012, LID_Z0 + LID_H), 'lid')
for sx in (-.17, .17):
    box('handle', (sx - .014, YB + .012, 1.105), (sx + .014, YB + .047, 1.133), (1, 2))
box('handle', (-.20, YB + .047, 1.105), (.20, YB + .075, 1.133), (1, 2))
# Sides: an upright grip on two stand-offs, each side.
for sg in (-1, 1):
    xa, xb = (W / 2, W / 2 + .035) if sg > 0 else (-W / 2 - .035, -W / 2)
    for zz in (.99, 1.11):
        box('grip', (xa, -.012, zz - .012), (xb, .012, zz + .012), (1, 2))
    xc, xd = (W / 2 + .035, W / 2 + .06) if sg > 0 else (-W / 2 - .06, -W / 2 - .035)
    box('grip', (xc, -.0125, .975), (xd, .0125, 1.125), (1, 2))
# Cable gland under the back edge (right end, seen from the front) and a cable down to the ground behind the leg.
box('gland', (.20, .025, Z0 - .045), (.26, YB, Z0), (2, 1))
bar('cable', (.23, .045, Z0 - .04), (.33, .32, .011), .022, (2, 0))
# Two legs with joints (mounting plate + sleeve at the top, socket at the bottom), foot plates and a low cross bar.
for sx in (-LX, LX):
    box('pads', (sx - FOOT[0] / 2, -FOOT[1] / 2, 0), (sx + FOOT[0] / 2, FOOT[1] / 2, FOOT[2]), (2, 1))
    box('leg', (sx - LEG / 2, -LEG / 2, LEG_Z0), (sx + LEG / 2, LEG / 2, LEG_Z1), 'leg')
    s = LEG + .03
    box('socket', (sx - s / 2, -s / 2, LEG_Z0), (sx + s / 2, s / 2, .15), (2, 2))
    s = LEG + .035
    box('socket', (sx - s / 2, -s / 2, Z0 - .10), (sx + s / 2, s / 2, LEG_Z1), (2, 2))
    box('socket', (sx - .085, -.06, LEG_Z1), (sx + .085, .06, Z0), (2, 1))
box('brace', (-LX + LEG / 2, -.018, .26), (LX - LEG / 2, .018, .30), (1, 2))

# ---------------- export: OBJ (Y up), two materials, flat per-face normals ----------------
to_obj = lambda p: (p[0], p[2], -p[1])
def fmt(v): return " ".join(f"{k:.8f}" for k in v)
order = sorted(range(len(F)), key=lambda i: (F[i][3] != 'TimerBody', i))   # body first, display last
lines = ['# original fictional LED practice timer, in metres, Y up', 'mtllib Timer.mtl', 'o PracticeTimer']
lines.extend("v " + fmt(to_obj(p)) for p in V)
for i in order: lines.extend("vt " + fmt(uv) for uv in F[i][1])
lines.extend("vn " + fmt(to_obj(F[i][2])) for i in order)
lines.append('s off')
edges = Counter(); cur = None
for k, i in enumerate(order):
    tri, st, norm, mat = F[i]
    a, b, c = (V[t] for t in tri)
    assert (b - a).cross(c - a).dot(norm) > 1e-10
    for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
    if mat != cur: lines.append('usemtl ' + mat); cur = mat
    lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
assert all(cnt == 1 and edges[(b, a)] == 1 for (a, b), cnt in edges.items())
(out / 'Timer.obj').write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
(out / 'Timer.mtl').write_text("newmtl TimerBody\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd TimerAtlas.png\n\n"
                               "newmtl TimerDisplay\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd TimerDisplayBase.png\nmap_Ke TimerDisplayEmit.png\n",
                               encoding='ascii', newline='\n')


def ncolors(img): return len({px for row in img for px in row})


lo = [min(v[i] for v in V) for i in range(3)]; hi = [max(v[i] for v in V) for i in range(3)]
meta = dict(
    blender=bpy.app.version_string,
    dimensions_m_width_height_depth=[round(hi[0] - lo[0], 4), round(hi[2] - lo[2], 4), round(hi[1] - lo[1], 4)],
    box_m_width_height_depth=[W, H, D], display_centre_height_m=ZC, window_m=[round(WIN_W, 5), round(WIN_H, 5)],
    window_recess_m=RECESS, visor_out_m=VISOR_OUT, leg_m=LEG, legs_x_m=[-LX, LX], foot_m=list(FOOT),
    triangles=len(F), triangles_by_part=dict(counts), triangles_by_material=dict(mats), material_slots=2,
    outline_triangles=0, closed_parts=True, ground_y_min_m=round(lo[2], 5),
    front='-Y in Blender (+Z in OBJ before Unity mirrors X)',
    atlas=dict(size=[AW, AH], dots_per_m=DPM, colours=ncolors(pixels), palette_srgb=colors),
    display=dict(size=[DW, DH], slot=[SLOT_W, SLOT_H], window_in_slot=[WIN_X, WIN_Y, NW, NH],
                 versions=['T1 dot row + blinking lamp', 'T2 ring + moving dot', 'T3 two bars'], frames=FRAMES,
                 seconds_per_frame=list(SECONDS), colours_base=ncolors(base_img), colours_emit=ncolors(emit_img),
                 palette_srgb=list(disp_colors)),
)
(out / 'counts.json').write_text(json.dumps(meta, indent=2) + '\n', encoding='ascii', newline='\n')
print(json.dumps(meta))
