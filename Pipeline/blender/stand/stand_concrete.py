# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その4b の A-2）：Claude Code が書いた。
# スタンドの段・通路・階段の「落ち着いたコンクリート」の絵（StandConcrete.png、64×176、1m＝32ドット）。
# 原案：海辺の町のコンクリート（Codex の原案の見本の表から、整形の道具が 64×64 に読み取った sea2_concrete.png。読むだけで、上書きしない）。
# 整え方（計算）：原案の明るさを、輪を回して大きくならし（半径 3 の箱を 2回）、明るさの順位で「ならした 1〜2段」に分ける。粒は、ならした面の中の、原案の暗い点・明るい点のうち、
#   まわりと 1段だけちがう物を、少しだけ残す（となりの画素との差は 1段まで。明るい点と暗い点を、となりに置かない）。
# 形を見せる線（規則的な線なので計算で描く）：段の鼻に明るい 1ドット、段の付け根に暗い線、通路の 2m ごとの継ぎ目、階段の踏む面の先の明るい 1ドット、縦の面の下の端の暗い 1ドット。
# 1色・明暗4段（原案の平均の色から。0 が暗い）。帯ごとに、u（横）は 64ドット＝2m でくり返す（C# は横だけ Repeat、縦は帯の中に収める）。
#   python Pipeline/blender/stand/stand_concrete.py --src Assets/PixelCity/Art/Textures/Seaside2/sea2_concrete.png --out <新しいフォルダ>
#   （Blender の Python でも同じ物が出る：blender --background --factory-startup --python-exit-code 1 --python この.py -- --src … --out …）
"""Calm stand concrete atlas (64x176, 32 dots/m) derived from the town's concrete tile. Writes into a fresh --out only."""
import argparse, binascii, hashlib, json, struct, sys, zlib
from pathlib import Path

ap = argparse.ArgumentParser()
ap.add_argument('--src', required=True)
ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:])
out = Path(args.out).expanduser().resolve(); out.mkdir(parents=True, exist_ok=True)
NAMES = ['StandConcrete.png', 'concrete.json']
if any((out / k).exists() for k in NAMES): raise FileExistsError('Choose a fresh --out directory')

# ---------------- PNG を読む（8bit の RGB・RGBA、インターレースなし） ----------------
def read_png(path):
    b = Path(path).read_bytes(); assert b[:8] == b'\x89PNG\r\n\x1a\n'
    i, idat, w = 8, b'', None
    while i < len(b):
        n = struct.unpack('>I', b[i:i + 4])[0]; tag = b[i + 4:i + 8]; data = b[i + 8:i + 8 + n]; i += 12 + n
        if tag == b'IHDR': w, h, depth, ctype, _, _, inter = struct.unpack('>2I5B', data); assert depth == 8 and ctype in (2, 6) and inter == 0
        elif tag == b'IDAT': idat += data
    bpp = 3 if ctype == 2 else 4; raw = zlib.decompress(idat); stride = w * bpp; rows, prev, p = [], bytearray(stride), 0
    for y in range(h):
        f = raw[p]; line = bytearray(raw[p + 1:p + 1 + stride]); p += 1 + stride
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0; up = prev[x]; c = prev[x - bpp] if x >= bpp else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + up) & 255
            elif f == 3: line[x] = (line[x] + ((a + up) >> 1)) & 255
            elif f == 4:
                pa, pb, pc = abs(up - c), abs(a - c), abs(a + up - 2 * c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else up if pb <= pc else c)) & 255
        rows.append([tuple(line[k * bpp:k * bpp + 3]) for k in range(w)]); prev = line
    return w, h, rows   # rows[0] が画像の上の行

sw, sh, src = read_png(args.src)
assert (sw, sh) == (64, 64), (sw, sh)
lum = [[0.2126 * r + 0.7152 * g + 0.0722 * b for (r, g, b) in row] for row in src]
mean_rgb = [sum(p[k] for row in src for p in row) / (sw * sh) for k in range(3)]

# ---------------- 色：1色・明暗4段（原案の平均の色に、倍率を掛ける） ----------------
SCALE = (0.80, 0.90, 1.00, 1.10)
PAL = [tuple(max(0, min(255, round(c * s))) for c in mean_rgb) for s in SCALE]
HEX = ['%02X%02X%02X' % p for p in PAL]

# ---------------- ならした明るさ（輪を回す箱のならし 2回） ----------------
def box(a, r):
    o = [[0.0] * sw for _ in range(sh)]
    for y in range(sh):
        for x in range(sw):
            s = 0.0
            for dy in range(-r, r + 1):
                for dx in range(-r, r + 1): s += a[(y + dy) % sh][(x + dx) % sw]
            o[y][x] = s / (2 * r + 1) ** 2
    return o
smooth = box(box(lum, 3), 3)
order = sorted(smooth[y][x] for y in range(sh) for x in range(sw))
def pct(q): return order[min(len(order) - 1, int(len(order) * q))]
LOW, HIGH = pct(0.12), pct(0.92)     # ならした面：下の 12% を 1段暗く（平らな面）／上の 8% を 1段明るく（縦の面）。22%・12% では、近くで暗いしみが目立った
# 粒：原案の明るさと、ならした明るさの差（細かい凹凸）の、いちばん大きい・小さい物を少しだけ
#   原案には、横 1行に細かい点が並ぶ所（継ぎ目の名残り）があるので、粒どうしを 5ドット以上（輪を回して）離して選び、1行に 2つまでにする
detail = sorted(((lum[y][x] - smooth[y][x]), x, y) for y in range(sh) for x in range(sw))
def spaced(cands, share, taken):
    pick, per_row, want = [], {}, int(sw * sh * share)
    for _, x, y in cands:
        if len(pick) >= want: break
        if per_row.get(y, 0) >= 2: continue
        if any(min(abs(x - px), sw - abs(x - px)) ** 2 + min(abs(y - py), sh - abs(y - py)) ** 2 < 25 for px, py in taken + pick): continue
        pick.append((x, y)); per_row[y] = per_row.get(y, 0) + 1
    return pick
DARK_GRAIN = spaced(detail, 0.010, [])
LIGHT_GRAIN = spaced(list(reversed(detail)), 0.006, DARK_GRAIN)
DARK_GRAIN, LIGHT_GRAIN = set(DARK_GRAIN), set(LIGHT_GRAIN)

def field(kind):
    """64×64 のくり返しの面。kind＝'flat'（土台 2、ならした暗い所 1、粒 1 と 3）／'vert'（土台 1、ならした明るい所 2、粒 0 と 2）。"""
    g = [[0] * sw for _ in range(sh)]
    for y in range(sh):
        for x in range(sw):
            if kind == 'flat': g[y][x] = 1 if smooth[y][x] < LOW else 2
            else: g[y][x] = 2 if smooth[y][x] > HIGH else 1
    # ならした所の縁のぎざぎざ（1画素の出っ張り・へこみ）を、まわりの多い方にそろえる（2回）
    for _ in range(2):
        h2 = [row[:] for row in g]
        for y in range(sh):
            for x in range(sw):
                nb = [g[(y + dy) % sh][(x + dx) % sw] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
                same = sum(1 for v in nb if v == g[y][x])
                if same <= 1: h2[y][x] = max(set(nb), key=nb.count)
        g = h2
    base = 2 if kind == 'flat' else 1
    lo, hi = (1, 3) if kind == 'flat' else (0, 2)
    for (x, y) in sorted(DARK_GRAIN):
        if g[y][x] == base: g[y][x] = lo
    for (x, y) in sorted(LIGHT_GRAIN):
        if g[y][x] == base: g[y][x] = hi
    fix_adjacent(g, sw, sh, wrap=True)
    return g

def fix_adjacent(g, w, h, wrap):
    """となりの画素との差が 2段以上の所を、土台に近い方へ 1段寄せる（数の上限つき）。"""
    for _ in range(8):
        changed = 0
        for y in range(h):
            for x in range(w):
                for dx, dy in ((1, 0), (0, 1)):
                    xx, yy = x + dx, y + dy
                    if wrap: xx %= w; yy %= h
                    elif xx >= w or yy >= h: continue
                    a, b = g[y][x], g[yy][xx]
                    if abs(a - b) >= 2:
                        # 粒の方（土台から遠い方）を 1段戻す
                        if a in (0, 3) or (a == 1 and b == 3): g[y][x] = a + (1 if b > a else -1)
                        else: g[yy][xx] = b + (1 if a > b else -1)
                        changed += 1
        if changed == 0: return
    raise RuntimeError('fix_adjacent did not settle')

FLAT, VERT = field('flat'), field('vert')

# ---------------- 帯（UV の行 0 が下。帯の始まりは 8 の倍数） ----------------
W, H = 64, 176
grid = [[2] * W for _ in range(H)]
BANDS = {}
def band(name, start, rows, fn, pad_to):
    for r in range(pad_to):
        rr = min(r, rows - 1)
        for x in range(W): grid[start + r][x] = fn(x, rr)
    BANDS[name] = dict(start=start, rows=rows, slot=pad_to)
def flat_at(x, r, src_row0): return FLAT[(src_row0 + r) % sh][x]
def vert_at(x, r, src_row0): return VERT[(src_row0 + r) % sh][x]

# T：段の床（奥行 0.85m＝27.2ドット）。行 0＝前の縁（段の鼻）明るい 1ドット、行 26・27＝後ろの縁（付け根）暗い線（いちばん上の段は、後ろの通路との継ぎ目の線になる）
def tread(x, r):
    if r == 0: return 3
    if r >= 26: return 1
    v = flat_at(x, r, 0)
    if r == 1 and v == 1: v = 2          # 鼻の明るい線（3）のとなりに、暗い所（1）を置かない
    if r == 25 and v == 3: v = 2          # 付け根の暗い線（1）のとなりに、明るい粒（3）を置かない
    return v
band('tread', 0, 28, tread, 32)
# S：階段の踏む面（0.425m＝13.6ドット）。行 0＝先の明るい 1ドット
def stair(x, r):
    if r == 0: return 3
    v = flat_at(x, r, 30)
    if r == 1 and v == 1: v = 2
    return v
band('stair', 32, 14, stair, 16)
# R：けあげ（縦。0.32m＝10.24ドット・階段 0.16m）。行 0＝下の端（付け根）暗い 1ドット
def riser(x, r):
    if r == 0: return 0
    v = vert_at(x, r, 12)
    if r == 1 and v == 2: v = 1
    return v
band('riser', 48, 11, riser, 16)
# A：通路の床（前の通路 1.5m・後ろの通路 1.2m・通り抜けの床 1.5m）。行 0＝縁の明るい 1ドット、列 0＝継ぎ目（2m ごと）暗い 1ドット
def aisle(x, r):
    if r == 0: return 3 if x != 0 else 2
    if x == 0: return 1
    v = flat_at(x, r, 40)
    if r == 1 and v == 1: v = 2
    if x in (1, 63) and v == 3: v = 2
    return v
band('aisle', 64, 52, aisle, 56)
# V：縦の面（後ろの面・端の面・前の通路の前の面）。行 0＝地面との境の暗い 1ドット。v＝地面からの高さ
def vert(x, r):
    if r == 0: return 0
    v = vert_at(x, r, 0)
    if r == 1 and v == 2: v = 1
    return v
band('vert', 120, 48, vert, 56)
assert 120 + 56 == H
# となりの差の確かめ（帯の中。横は輪を回す）
for name, b in BANDS.items():
    for r in range(b['rows']):
        for x in range(W):
            y = b['start'] + r
            assert abs(grid[y][x] - grid[y][(x + 1) % W]) <= 1, (name, r, x)
            if r + 1 < b['rows']: assert abs(grid[y][x] - grid[y + 1][x]) <= 1, (name, r, x)

def chunk(tag, b): return struct.pack('>I', len(b)) + tag + b + struct.pack('>I', binascii.crc32(tag + b) & 0xffffffff)
raw = b''.join(b'\0' + b''.join(bytes(PAL[v]) for v in row) for row in reversed(grid))
png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', W, H, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b'')
(out / 'StandConcrete.png').write_bytes(png)

# 数（帯ごとの段の割合、となりと差のある組の割合）
def stats(name):
    b = BANDS[name]; cells = [grid[b['start'] + r][x] for r in range(b['rows']) for x in range(W)]
    pairs = [(grid[b['start'] + r][x], grid[b['start'] + r][(x + 1) % W]) for r in range(b['rows']) for x in range(W)]
    return dict(share={str(k): round(cells.count(k) / len(cells), 4) for k in range(4)}, neighbour_diff_pairs=round(sum(1 for a, c in pairs if a != c) / len(pairs), 4))
src_pairs = [abs(lum[y][x] - lum[y][(x + 1) % sw]) for y in range(sh) for x in range(sw)]
meta = dict(size=[W, H], dots_per_m=32, palette_srgb=HEX, scale=SCALE, source=str(Path(args.src).as_posix()), source_mean_rgb=[round(c, 2) for c in mean_rgb],
            source_luma_neighbour_diff_mean=round(sum(src_pairs) / len(src_pairs), 3), bands=BANDS, band_stats={k: stats(k) for k in BANDS},
            smooth=dict(box_radius=3, passes=2, flat_dark_share=0.12, vert_light_share=0.08, dark_grain=0.010, light_grain=0.006, grain_min_spacing=5, grain_per_row=2),
            sha256=hashlib.sha256(png).hexdigest())
(out / 'concrete.json').write_text(json.dumps(meta, ensure_ascii=False, indent=1, sort_keys=True) + '\n', encoding='utf-8', newline='\n')
print('stand concrete:', HEX, {k: v['share'] for k, v in meta['band_stats'].items()})
