# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その4a。スタンドの試しの区画）：Claude Code が書いた。
# 架空の、町の小さな競技場のスタンドの「原型」（場所を変えても同じ形の物）。実在の施設の形は写していない。文字・数字・ロゴ・席の番号なし。
# - StandBench4：4人掛けの長い椅子 1組（座面と背は 1枚の L字の断面〔ChatGPT の作図の 6点〕を幅 1.96 に押し出した物、脚 3組〔柱・座面の下の腕・背の支え・足の板・ナット 2〕、
#   座面の下の横の材 2本）。各人の境は、絵の 1ドットの線（3か所）。原点は接地面のまん中（前後 0.46 のまん中）。前（座る人が向く方）が +北。
# - StandRailFoot：手すりの柱の足（足の板と、つば。柱の棒と管は C# が作る）。原点は接地面のまん中。
# - StandPostBase：屋根の柱（0.20 角。柱は C# が作る）の足：足の板 0.40 角・ナット 4・リブ 4。原点は接地面のまん中。
# - StandBeamJoint：屋根の梁と柱のつなぎ：梁の両側の三角の板 2枚とボルト。原点は、柱の北の面・梁の上の端（屋根の板の下の面）。梁は +北。
# - 2026-12-20（その4b）：StandBench4L＝足の板のナットを省き、足の板の上の面にナットの絵（2×2ドット）を貼った軽い版。StandRailFootL＝ボルトを省き、角を 6 にした軽い版。椅子の色を明るめの青に。
# - StandEave：軒の先の断面（前の縁の板と、水切り）を 1m の長さで。C# が軒の長さに並べる。原点は屋根の板の前の縁・板の上の面。前が +北。
# 形：Python の計算で閉じた立体を並べ、OBJ と PNG を自分で書き出す（Blender の機能は、形の点検 BMesh だけ）。
# 軸：原型の座標は（東・北・上。m）。OBJ は（−東, 上, 北）。Unity の OBJ の取り込みが左右を戻す（east_gate と同じ）。
# 絵：StandAtlas.png（256×256、1m＝64ドット。1材料1色・明暗4段）。輪郭の線の形は作らない。
#   blender --background --factory-startup --python-exit-code 1 --python Pipeline/blender/stand/stand_parts.py -- --out <新しいフォルダ>
"""Original, fictional stand parts (bench, rail foot, post base, beam joint, eave) for the town stadium. Writes into a fresh --out only."""
import argparse
from collections import Counter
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

DPM = 64
AW = AH = 256
NAMES = ['StandBench4.obj', 'StandBench4L.obj', 'StandRailFoot.obj', 'StandRailFootL.obj', 'StandPostBase.obj', 'StandBeamJoint.obj', 'StandEave.obj', 'Stand.mtl', 'StandAtlas.png', 'counts.json']

ap = argparse.ArgumentParser()
ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:])
out = Path(args.out).expanduser().resolve(); out.mkdir(parents=True, exist_ok=True)
if any((out / k).exists() for k in NAMES): raise FileExistsError('Choose a fresh --out directory')

# ---------------- 色：1材料1色・明暗4段（★椅子と屋根は Claude Code が決めた） ----------------
COLORS = [
    ('2E6098', '4A82C2', '6AA2E0', '96C4EE'),  # 0 椅子（2026-12-20 その4b：本人の決定「明るめの青」。夕方の後ろからの光でも、走路のえんじ・芝の緑と分かれる明るさ）★
    ('24282D', '363C43', '4E555D', '6E767F'),  # 1 鉄（東口の門 C2 と同じ暗い灰色）：屋根の柱・梁・椅子の脚・手すり
    ('4A161C', '6E2229', '92343A', 'B85A5C'),  # 2 えんじ（待機所のテント・門 C2 の差し色と同じ）：屋根の上の面・軒の先の板 ★
    ('8E8A7C', 'B6B1A1', 'D6D1C0', 'EDE9DB'),  # 3 明るい象牙色（門 C2 の帯と同じ）：屋根の裏（客席に光を返す明るさ）★
    ('50555B', '6D737A', '8D939A', 'B0B5BA'),  # 4 ボルトとナット（亜鉛めっきの灰色）
]
PAL = [[bytes.fromhex(s) for s in row] for row in COLORS]
SEAT, STEEL, MAROON, IVORY, BOLT = range(5)

pixels = [[PAL[STEEL][2] for u in range(AW)] for v in range(AH)]   # 行 0 が下（UV の原点と同じ）
def zone(x, y, w, h, fn, pad=2):
    for j in range(-pad, h + pad):
        for i in range(-pad, w + pad):
            pixels[y + j][x + i] = fn(min(w - 1, max(i, 0)), min(h - 1, max(j, 0)))
def cell(f, s): return (4 + 14 * s + 5, 4 + 14 * f + 5)          # 1色の区画（11×11）の中心（C# も同じ式）
for f in range(len(COLORS)):
    for s in range(4):
        u, v = cell(f, s); zone(u - 5, v - 5, 11, 11, lambda x, y, f=f, s=s: PAL[f][s], 0)
# 座面の上の面・背の前の面（1組 2.0m＝128ドット：0〜125 が 1.96m の椅子、126・127 が組の間のすき間〔遠くの形で使う〕）。
# 各人の境（0.49m ごと＝31・63・94 列目）は 1段暗い 1ドット。座面は前の縁の行を 1段明るく、背は上の縁の行を 1段明るく。
SEAT_TOP = (70, 8, 128, 26)       # 0.40m（26ドット）
SEAT_BACK = (70, 40, 128, 22)     # 背の前の面の斜めの長さ 0.344m（22ドット）
BORDERS = (31, 63, 94)
def seat_px(x, y, h, light_row):
    if x >= 126: return PAL[SEAT][0]
    if x in BORDERS: return PAL[SEAT][1]
    if y == light_row: return PAL[SEAT][3]
    return PAL[SEAT][2]
zone(*SEAT_TOP, lambda x, y: seat_px(x, y, SEAT_TOP[3], SEAT_TOP[3] - 1))
# 2026-12-20（その4b）：椅子の脚の足の板の上の面（0.10×0.30m＝6.4×19.2ドット）。ナット 2つ（直径 2.4cm）を、形ではなく、明るい 2×2ドットの絵にする（軽い版の椅子 StandBench4L）
PLATE_TOP = (8, 84, 8, 22)
NUT_DOTS = {(2, 2), (3, 2), (2, 3), (3, 3), (2, 16), (3, 16), (2, 17), (3, 17)}
def plate_px(x, y): return PAL[BOLT][2] if (x, y) in NUT_DOTS else PAL[STEEL][1]
zone(*SEAT_BACK, lambda x, y: seat_px(x, y, SEAT_BACK[3], SEAT_BACK[3] - 1))
zone(*PLATE_TOP, plate_px)
assert PLATE_TOP[1] - 2 > cell(4, 3)[1] + 6 and PLATE_TOP[0] + PLATE_TOP[2] + 2 < SEAT_TOP[0]
assert cell(4, 3)[0] + 6 < SEAT_TOP[0] - 2 and SEAT_TOP[0] + SEAT_TOP[2] + 2 < AW and SEAT_TOP[1] + SEAT_TOP[3] + 2 < SEAT_BACK[1] - 2 and SEAT_BACK[1] + SEAT_BACK[3] + 2 < AH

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

class Obj:
    def __init__(self, name): self.name, self.V, self.F, self.counts, self.shells = name, [], [], Counter(), 0
    def add(self, part, pts, faces):
        """閉じた立体。faces：(頂点の番号の並び, 外向きの法線, uvfn)。多角形は、番号 0 から扇で三角形に（凸の面だけを渡す）。"""
        pts = [tuple(map(float, p)) for p in pts]; base = len(self.V); self.V.extend(pts); self.shells += 1
        for ids, nrm, uvfn in faces:
            ids = list(ids); a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]
            n = vunit(vcross(vsub(b, a), vsub(c, a)))
            if vdot(n, nrm) < 0: ids.reverse(); n = vmul(n, -1)
            uv = [(u / AW, v / AH) for (u, v) in uvfn(pts, ids, n)]
            for (u, v) in uv: assert -1e-6 <= u <= 1 + 1e-6 and -1e-6 <= v <= 1 + 1e-6, (self.name, part)
            for j in range(1, len(ids) - 1):
                ii = (0, j, j + 1); self.F.append(([base + ids[k] for k in ii], [uv[k] for k in ii], n, part)); self.counts[part] += 1

def shade(base, n): return max(0, min(3, base + (1 if n[2] > .45 else -1 if n[2] < -.45 else 0)))
def flat(f, base=2):
    def fn(pts, ids, n):
        u0, v0 = cell(f, shade(base, n)); return [(u0, v0)] * len(ids)
    return fn

def prism(o, part, ring, delta, uvfn, side_uv=None):
    """凸の多角形 ring（平ら）を delta だけ押し出した、閉じた角柱。外向きは、立体の中心から。"""
    m = len(ring); pts = list(ring) + [vadd(a, delta) for a in ring]
    cen = tuple(sum(p[k] for p in pts) / len(pts) for k in range(3))
    faces = []
    for ids in [list(range(m)), list(range(m, 2 * m))] + [[j, (j + 1) % m, (j + 1) % m + m, j + m] for j in range(m)]:
        fc = tuple(sum(pts[i][k] for i in ids) / len(ids) for k in range(3))
        a, b, c = pts[ids[0]], pts[ids[1]], pts[ids[2]]; n = vunit(vcross(vsub(b, a), vsub(c, a)))
        if vdot(n, vsub(fc, cen)) < 0: n = vmul(n, -1)
        faces.append((ids, n, uvfn if (side_uv is None or len(ids) == m and ids[0] in (0, m)) else side_uv))
    o.add(part, pts, faces)
def box(o, part, lo, hi, uvfn):
    (x0, y0, z0), (x1, y1, z1) = lo, hi; assert x1 > x0 and y1 > y0 and z1 > z0, (part, lo, hi)
    prism(o, part, [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, z1 - z0), uvfn)
def ngon(cx, cy, z, r, k, rot=0.0): return [(cx + r * math.cos(rot + 2 * math.pi * i / k), cy + r * math.sin(rot + 2 * math.pi * i / k), z) for i in range(k)]
NUT_R, NUT_H = 0.012, 0.016
def nut_up(o, part, x, y, z0): prism(o, part, ngon(x, y, z0, NUT_R, 6, math.pi / 6), (0, 0, NUT_H), flat(BOLT))

# ---------------- 4人掛けの椅子 ----------------
W = 1.96
D_FRONT = 0.23                      # 原点から前の縁（前後 0.46 のまん中が原点）
# L字の断面（北 y・上 z）：ChatGPT の作図（前の縁からの距離 d、床からの高さ）(0,.37)(.40,.37)(.46,.77)(.40,.77)(.35,.43)(0,.43) → y = 0.23 − d
PROF = [(D_FRONT - d, h) for d, h in [(0, .37), (.40, .37), (.46, .77), (.40, .77), (.35, .43), (0, .43)]]
SEAT_UNDER, SEAT_TOPZ = 0.37, 0.43
LEG_X = (-0.82, 0.0, 0.82)
LEG_Y = -0.03                       # 脚の柱の芯（前後）
LEG_S = 0.05

def seat_shell(o):
    """座面と背（L字の断面を x −0.98〜0.98 に押し出す）。ふたは、へこんだ角（4番）から扇（凹の多角形を正しく三角形に）。"""
    m = len(PROF); x0, x1 = -W / 2, W / 2
    pts = [(x0, y, z) for y, z in PROF] + [(x1, y, z) for y, z in PROF]
    area = sum(PROF[i][0] * PROF[(i + 1) % m][1] - PROF[(i + 1) % m][0] * PROF[i][1] for i in range(m)) / 2   # y-z の符号付き面積
    faces = []
    st = flat(SEAT, 1)
    for k in range(m - 2):                                  # ふた：4,5,0 / 4,0,1 / 4,1,2 / 4,2,3（へこんだ角 4 から全部の点が見える）
        tri = [4, (5 + k) % m, (6 + k) % m]
        faces.append((tri, (-1, 0, 0), st)); faces.append(([i + m for i in tri], (1, 0, 0), st))
    def top_uv(pts, ids, n):                                # 座面の上：u＝x（1m＝64）、v＝前の縁からの奥行
        x, y, w, h = SEAT_TOP; return [(x + (pts[i][0] - x0) * DPM, y + h - (D_FRONT - pts[i][1]) * DPM * (h / (0.40 * DPM))) for i in ids]
    def back_uv(pts, ids, n):                               # 背の前の面：u＝x、v＝下の端（4番）からの斜めの長さ
        x, y, w, h = SEAT_BACK; a = PROF[4]; b = PROF[3]; L = math.hypot(b[0] - a[0], b[1] - a[1])
        return [(x + (pts[i][0] - x0) * DPM, y + (math.hypot(pts[i][1] - a[0], pts[i][2] - a[1]) / L) * h) for i in ids]
    for j in range(m):
        a, b = PROF[j], PROF[(j + 1) % m]
        dy, dz = b[0] - a[0], b[1] - a[1]
        nrm = (0, dz, -dy) if area > 0 else (0, -dz, dy)    # y-z で反時計回りなら、外向きは（dz, −dy）
        ids = [j, (j + 1) % m, (j + 1) % m + m, j + m]
        uv = top_uv if j == 4 else back_uv if j == 3 else flat(SEAT, 1)   # 4→5 が座面の上、3→4 が背の前の面
        faces.append((ids, nrm, uv))
    o.add('seat_back', pts, faces)

def bench(lite=False):
    """lite（2026-12-20 その4b）：足の板のナット 6つ（120三角形）を省き、足の板の上の面に、ナットの絵（明るい 2×2ドット）を貼る。ほかは同じ。"""
    o = Obj('StandBench4L' if lite else 'StandBench4')
    seat_shell(o)
    st, dk = flat(STEEL, 2), flat(STEEL, 1)
    for lx in LEG_X:
        if lite:
            def plate_uv(pts, ids, n, lx=lx):
                if n[2] < 0.9: return dk(pts, ids, n)
                x, y, w, h = PLATE_TOP; return [(x + (pts[i][0] - (lx - 0.05)) * DPM, y + (pts[i][1] - (LEG_Y - 0.15)) * DPM) for i in ids]
            box(o, 'leg_plate', (lx - 0.05, LEG_Y - 0.15, 0.0), (lx + 0.05, LEG_Y + 0.15, 0.012), plate_uv)
        else:
            box(o, 'leg_plate', (lx - 0.05, LEG_Y - 0.15, 0.0), (lx + 0.05, LEG_Y + 0.15, 0.012), dk)
            for by in (LEG_Y - 0.11, LEG_Y + 0.11): nut_up(o, 'fasteners', lx, by, 0.012)
        box(o, 'legs', (lx - LEG_S / 2, LEG_Y - LEG_S / 2, 0.012), (lx + LEG_S / 2, LEG_Y + LEG_S / 2, SEAT_UNDER - 0.04), st)
        box(o, 'seat_arms', (lx - 0.02, -0.15, SEAT_UNDER - 0.04), (lx + 0.02, 0.19, SEAT_UNDER), st)          # 座面の下の腕（前後）
        # 背の支え：背の外の面（1→2）の 2.5cm 後ろを、腕の後ろの端から背の上の近くまで（斜めの角柱）
        a, b = PROF[1], PROF[2]; t = 0.025
        p0 = (lx - 0.018, a[0], SEAT_UNDER - 0.04); p1 = (lx - 0.018, a[0] + (b[0] - a[0]) * 0.85, a[1] + (b[1] - a[1]) * 0.85)
        ring = [p0, (p0[0], p0[1] - t, p0[2]), (p1[0], p1[1] - t, p1[2]), p1]
        prism(o, 'back_struts', ring, (0.036, 0, 0), st)
    for xa, xb in ((LEG_X[0] + LEG_S / 2, LEG_X[1] - LEG_S / 2), (LEG_X[1] + LEG_S / 2, LEG_X[2] - LEG_S / 2)):
        box(o, 'cross_rails', (xa, LEG_Y - 0.02, SEAT_UNDER - 0.10), (xb, LEG_Y + 0.02, SEAT_UNDER - 0.06), dk)     # 座面の下の横の材（脚の間）
    return o

# ---------------- 手すりの柱の足 ----------------
def rail_foot(lite=False):
    """lite（2026-12-20 その4b）：ボルト 4つ（80三角形。遠くから見えない）を省き、足の板とつばの角を 8 → 6 にする。"""
    o = Obj('StandRailFootL' if lite else 'StandRailFoot'); dk, st = flat(STEEL, 1), flat(STEEL, 2)
    k6 = 6 if lite else 8
    prism(o, 'plate', ngon(0, 0, 0.0, 0.075, k6, math.pi / k6), (0, 0, 0.014), dk)
    prism(o, 'collar', ngon(0, 0, 0.014, 0.038, k6, math.pi / k6), (0, 0, 0.09), st)
    if lite: return o
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2; nut_up(o, 'bolts', 0.054 * math.cos(a), 0.054 * math.sin(a), 0.014)
    return o

# ---------------- 屋根の柱の足 ----------------
POST = 0.20
def post_base():
    o = Obj('StandPostBase'); dk, st = flat(STEEL, 1), flat(STEEL, 2)
    box(o, 'plate', (-0.20, -0.20, 0.0), (0.20, 0.20, 0.025), dk)
    for sx in (-1, 1):
        for sy in (-1, 1): nut_up(o, 'nuts', sx * 0.15, sy * 0.15, 0.025)
    h = POST / 2
    for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):     # リブ：柱の面のまん中から外へ 0.09、高さ 0.16 の三角の板（厚さ 1.2cm）
        if dx: ring = [(dx * h, -0.006, 0.025), (dx * (h + 0.09), -0.006, 0.025), (dx * h, -0.006, 0.185)]; d = (0, 0.012, 0)
        else: ring = [(-0.006, dy * h, 0.025), (-0.006, dy * (h + 0.09), 0.025), (-0.006, dy * h, 0.185)]; d = (0.012, 0, 0)
        prism(o, 'ribs', ring, d, st)
    return o

# ---------------- 梁と柱のつなぎ ----------------
BEAM_W, BEAM_D0 = 0.12, 0.40
BEAM_BOTTOM_SLOPE = 0.088   # 梁の下の端の上り（北へ 1m で）：屋根の勾配 0.25/5.6＝0.0446 ＋ 梁の細り 0.22/5.07＝0.0434（数字の正は C# の Dan2StandTrial）
def beam_joint():
    """柱の北の面（y＝0）・梁の上の端（z＝0）が原点。梁（幅 0.12、柱の所で深さ 0.40）の両側に、三角の板（厚さ 1.2cm）。下は柱の面に沿って 0.55 下まで、北へ 0.55（上の辺は梁の下の端に沿う）。"""
    o = Obj('StandBeamJoint'); st, lt = flat(STEEL, 2), flat(STEEL, 3)
    for sx in (-1, 1):
        x0 = sx * BEAM_W / 2 if sx > 0 else -BEAM_W / 2 - 0.012
        ring = [(x0, 0.0, -BEAM_D0), (x0, 0.0, -BEAM_D0 - 0.55), (x0, 0.55, -BEAM_D0 + 0.55 * BEAM_BOTTOM_SLOPE)]
        prism(o, 'gussets', ring, (0.012, 0, 0), st)
        xf = x0 + (0.012 if sx > 0 else 0.0)                 # ボルトの頭：板の外の面に 3つ
        for (yy, zz) in ((0.06, -BEAM_D0 - 0.08), (0.06, -BEAM_D0 - 0.30), (0.24, -BEAM_D0 - 0.08)):
            ring = [(xf, yy + NUT_R * math.cos(a), zz + NUT_R * math.sin(a)) for a in [math.pi / 6 + i * math.pi / 3 for i in range(6)]]
            prism(o, 'bolts', ring, (sx * 0.010, 0, 0), flat(BOLT))
    return o

# ---------------- 軒の先（1m） ----------------
def eave():
    """屋根の板の前の縁（y＝0）・板の上の面（z＝0）が原点。前の縁の板（厚さ 4cm、板の上 4cm 〜 下 16cm）と、水切り（前へ 2cm・高さ 3cm）。x −0.5〜0.5。"""
    o = Obj('StandEave'); mr, lt = flat(MAROON, 2), flat(IVORY, 2)
    box(o, 'fascia', (-0.5, 0.0, -0.16), (0.5, 0.04, 0.04), mr)
    box(o, 'drip', (-0.5, 0.04, -0.16), (0.5, 0.06, -0.13), lt)
    return o

# ---------------- 書き出し ----------------
def objxyz(p): return (-p[0], p[2], p[1])
def num(x): return '%.8f' % (x if abs(x) >= 0.5e-8 else 0.0)
def fmt(v): return ' '.join(num(k) for k in v)

objs = [bench(), bench(True), rail_foot(), rail_foot(True), post_base(), beam_joint(), eave()]
meta = {}
for o in objs:
    lines = [f'# original fictional town stadium stand part ({o.name}), metres, Y up, OBJ = (-east, up, north)', 'mtllib Stand.mtl', f'o {o.name}']
    lines.extend('v ' + fmt(objxyz(p)) for p in o.V)
    for f in o.F: lines.extend('vt ' + fmt(uv) for uv in f[1])
    lines.extend('vn ' + fmt(objxyz(f[2])) for f in o.F)
    lines.append('s off'); lines.append('usemtl Stand')
    edges = Counter()
    for k, (tri, st, norm, part) in enumerate(o.F):
        a, b, c = (o.V[t] for t in tri); cr = vcross(vsub(b, a), vsub(c, a))
        assert vlen(cr) > 1e-12 and vdot(cr, norm) > 0, (o.name, part)
        for m in range(3): edges[(tri[m], tri[(m + 1) % 3])] += 1
        lines.append('f ' + ' '.join(f'{idx + 1}/{3 * k + j + 1}/{k + 1}' for j, idx in enumerate(tri)))
    open_edges = sum(1 for (a, b), cnt in edges.items() if cnt != 1 or edges[(b, a)] != 1)
    assert open_edges == 0, (o.name, open_edges)
    path = out / f'{o.name}.obj'; path.write_text('\n'.join(lines) + '\n', encoding='ascii', newline='\n')
    lo = [min(v[i] for v in o.V) for i in range(3)]; hi = [max(v[i] for v in o.V) for i in range(3)]
    meta[o.name] = dict(triangles=len(o.F), shells=o.shells, triangles_by_part=dict(sorted(o.counts.items())), open_edges=open_edges,
                        min_east_north_up=[round(x, 5) for x in lo], max_east_north_up=[round(x, 5) for x in hi], sha256=hashlib.sha256(path.read_bytes()).hexdigest())
(out / 'Stand.mtl').write_text('newmtl Stand\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd StandAtlas.png\n', encoding='ascii', newline='\n')
write_png(out / 'StandAtlas.png')
if INSIDE:
    for o in objs:
        me = bpy.data.meshes.new(o.name); me.from_pydata(o.V, [], [f[0] for f in o.F]); me.update()
        assert not me.validate(verbose=False), 'repair ' + o.name
        bm = bmesh.new()
        try:
            bm.from_mesh(me)
            assert all(e.is_manifold and e.is_contiguous for e in bm.edges), 'bad edge ' + o.name
            assert bm.calc_volume(signed=True) > 0, 'inside out ' + o.name
            # 立体ごと（つながった部分ごと）に体積が正（裏返りがない）
            seen, parts_ok = set(), 0
            for f0 in bm.faces:
                if f0.index in seen: continue
                stack, comp = [f0], []
                while stack:
                    f = stack.pop()
                    if f.index in seen: continue
                    seen.add(f.index); comp.append(f)
                    for e in f.edges:
                        for g in e.link_faces:
                            if g.index not in seen: stack.append(g)
                vol = sum(f.verts[0].co.dot(f.verts[1].co.cross(f.verts[2].co)) for f in comp) / 6
                assert vol > 0, ('inside out part', o.name, vol)
                parts_ok += 1
            meta[o.name]['bmesh'] = dict(manifold=True, volume_m3=round(bm.calc_volume(signed=True), 6), parts_positive_volume=parts_ok)
        finally: bm.free()
meta['_atlas'] = dict(size=[AW, AH], dots_per_m=DPM, colours=len({px for row in pixels for px in row}), palette_srgb=COLORS, seat_top=SEAT_TOP, seat_back=SEAT_BACK, plate_top=PLATE_TOP,
                      cell='centre (4+14*shade+5, 4+14*colour+5) px', sha256=hashlib.sha256((out / 'StandAtlas.png').read_bytes()).hexdigest())
meta['_dims'] = dict(bench_width=W, bench_profile_north_up=PROF, seat_under=SEAT_UNDER, seat_top=SEAT_TOPZ, legs_x=LEG_X, post=POST, beam_w=BEAM_W, beam_d0=BEAM_D0, beam_bottom_slope=BEAM_BOTTOM_SLOPE)
(out / 'counts.json').write_text(json.dumps(meta, ensure_ascii=False, indent=1, sort_keys=True) + '\n', encoding='utf-8', newline='\n')
print('stand parts:', {k: v['triangles'] for k, v in meta.items() if not k.startswith('_')})
