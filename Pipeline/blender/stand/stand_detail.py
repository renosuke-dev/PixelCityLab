# 2026-12-23 PixelCityLab（指示：Phase 2 描き込み その2。スタンドの描き込み）：Claude Code が書いた。
# スタンドの「描き込みの版」の絵 2枚と、原型の部品 5つ。形の数字は stand_parts.py（その4b）と同じで、面ごとに絵を貼る。前の絵と部品（StandAtlas・StandConcrete・StandBench4L など）は、変えない。
# - StandDetailAtlas.png（512×512、1m＝64ドット）：座席（座面・背の前・背の裏・前の縁。1人ずつの区切り、縁の明るい線、へこみの輪かく、水抜き）、鉄の帯（縁の暗い線と、塗りのごく弱い筋）、
#   屋根の上（0.5m ごとの板の継ぎ目、3枚の重ね、留め具の列）と裏（桟の線）、つなぎの板（ボルト 4つ）、入口の縁取り。
# - StandDetailConcrete.png（128×192、1m＝32ドット、横は 4m でくり返す）：型枠の継ぎ目、打ち継ぎの線、型枠の穴、水の流れたあとのごく弱い暗さ、段の先の明るい縁、すべり止めの帯。
# さび・塗りのはがれ・茶色のしみ・粒（ざらつき）は、描かない。線と面だけ。どの区画も、平均の色を、前の絵の同じ所に合わせる。
# 塗りの筋とコンクリートの面の濃淡は、Codex の原案（SourceArt/テクスチャ原案/pbt2-paint・pbt2-concrete）から読む（Pipeline/detail_trial/make_textures2.py の関数）。
#   python stand_detail.py --fields <npz>          原案から段を読む（numpy・Pillow の入った Python で）
#   blender --background --factory-startup --python-exit-code 1 --python stand_detail.py -- --npz <npz> --tmp <新しいフォルダ> --out <新しいフォルダ>
import argparse, json, math, sys, zlib
from pathlib import Path
import numpy as np
HERE = Path(__file__).resolve().parent; sys.dont_write_bytecode = True
if '--fields' in sys.argv:
    sys.path.insert(0, str(HERE.parents[1] / 'detail_trial')); import make_textures as m, make_textures2 as m2
    l = m.lum(m2.cells('pbt2-concrete', 128)); med = np.median(l)
    for _ in range(3): l = np.median(np.stack([np.roll(l, d, 1) for d in range(-3, 4)] + [np.roll(l, d, 0) for d in range(-3, 4)]), 0)      # 線と穴を消し、面の濃淡だけにする
    s = m.box(l, 5, 1); a, b = np.percentile(s, (24, 82)); np.savez(sys.argv[sys.argv.index('--fields') + 1], area=np.where(s <= a, -1, np.where(s >= b, 1, 0)), paint=m2.paint()); sys.exit()
ap = argparse.ArgumentParser(); ap.add_argument('--npz', required=True); ap.add_argument('--tmp', required=True); ap.add_argument('--out', required=True); args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:])
F = np.load(args.npz); AREA, PAINT = F['area'], F['paint']; OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
sys.path.insert(0, str(HERE)); sys.argv = [sys.argv[0], '--', '--out', args.tmp]; import stand_parts as p                                 # 前の部品の道具と、前の絵の区画を使う（書き出しは tmp へ）
S = 512; A = np.zeros((S, S, 3)); old = np.array([[list(c) for c in row] for row in p.pixels], float); A[:] = list(p.PAL[p.STEEL][2]); A[:256, :256] = old
PAL = np.array([[list(c) for c in row] for row in p.PAL], float); SEAT, STEEL, MAROON, IVORY, BOLT = range(5); DPM = 64
def tone(mat, v): v = np.clip(v, 0, 3); i = np.floor(v).astype(int); j = np.minimum(i + 1, 3); return PAL[mat][i] * (1 - (v - i))[..., None] + PAL[mat][j] * (v - i)[..., None]          # 段の間の色
def put(z, px, mean, pad=2):
    """px（行 0 が下）を、平均の色を mean にそろえて置く。まわりの pad ドットは、縁の色を伸ばす。"""
    x, y, w, h = z; assert px.shape[:2] == (h, w), (z, px.shape); c = px * (np.asarray(mean, float) / px.reshape(-1, 3).mean(0)); c = np.clip(np.round(c), 0, 255); A[y - pad:y + h + pad, x - pad:x + w + pad] = np.pad(c, ((pad, pad), (pad, pad), (0, 0)), 'edge')
def oldmean(z): x, y, w, h = z; return old[y:y + h, x:x + w].reshape(-1, 3).mean(0)
def seat(w, h, rows, frame=True):
    """座席の面：段の数の配列。rows：行ごとの段（上書き）。4人分（境 31・63・94 列目）、組の間のすき間 126・127。"""
    g = np.full((h, w), 2.0); g += .10 * PAINT[:h, :w]
    if frame:
        for a, b in ((0, 31), (32, 63), (64, 94), (95, 126)):
            x0, x1, y0, y1 = a + 4, b - 4, 4, h - 5; g[y0, x0 + 1:x1] = 2.7; g[y1, x0 + 1:x1] = 1.45; g[y0 + 1:y1, x0] = 1.6; g[y0 + 1:y1, x1] = 1.6; m = (x0 + x1) // 2; g[h // 2 - 1:h // 2 + 1, m:m + 2] = 1.1       # へこみの輪かくと、水抜き
    for r, v in rows.items(): g[r] = v
    for b in (31, 63, 94): g[:, b] = np.minimum(g[:, b], 1.0); g[:, b + 1] = np.maximum(g[:, b + 1], 2.5)
    g[:, 126:] = 0; return g
Z = dict(SEAT_TOP=p.SEAT_TOP, SEAT_BACK=p.SEAT_BACK, SEAT_REAR=(70, 70, 128, 26), SEAT_FRONT=(70, 104, 128, 4), SEAT_EDGE=(70, 114, 128, 4), FOOT=(26, 84, 10, 10), ROOF_TOP=(250, 4, 128, 360), ROOF_UNDER=(382, 4, 128, 360),
         POST=(4, 372, 300, 13), BEAM=(4, 390, 500, 26), EDGE=(4, 421, 500, 13), BOTTOM=(4, 439, 500, 8), SPLICE=(4, 452, 23, 16), TRIM=(40, 452, 200, 8), EAVE=(250, 452, 66, 13), DRIP=(250, 470, 66, 2))
put(Z['SEAT_TOP'], tone(SEAT, seat(128, 26, {25: 3, 24: 2.6, 0: 1.2, 1: 1.7})), oldmean(p.SEAT_TOP)); put(Z['SEAT_BACK'], tone(SEAT, seat(128, 22, {21: 3, 20: 2.6, 0: 1.1})), oldmean(p.SEAT_BACK))
put(Z['SEAT_REAR'], tone(SEAT, seat(128, 26, {25: 2.4, 8: 1.5, 9: 2.3, 17: 1.5, 18: 2.3, 0: 1.3}, False)), PAL[SEAT][1]); put(Z['SEAT_FRONT'], tone(SEAT, seat(128, 4, {3: 2.6, 0: 1.4}, False)), PAL[SEAT][1]); put(Z['SEAT_EDGE'], tone(SEAT, seat(128, 4, {}, False)), PAL[SEAT][2])
def steel(w, h, s, o, k=.22):
    """塗った鉄の帯：両方の縁が暗い（V）、または上の縁が明るく下の縁が暗い（H）。中は、ごく弱い筋。"""
    g = s + k * np.tile(PAINT, (1, 2))[:h, :w].astype(float)
    if h >= 3:
        g[0] = s - 1
        g[h - 1] = s + .8 if o == 'H' else s - 1
        if h >= 12: g[1] = s - .3; g[h - 2] = s + .3 if o == 'V' else s
    return g
for n, s, o in (('POST', 2, 'V'), ('BEAM', 2, 'H'), ('EDGE', 2, 'H'), ('BOTTOM', 1, 'V')): x, y, w, h = Z[n]; put(Z[n], tone(STEEL, steel(w, h, s, o)), PAL[STEEL][s])
def dots(g, pts, v, sh): 
    for x, y in pts: g[y:y + 2, x:x + 2] = v; g[y - 1, x:x + 2] = sh
g = np.full((16, 23), 2.0); g[0] = 1; g[-1] = 2.8; g[:, 0] = g[:, -1] = 1.4; px = tone(STEEL, g)
for x in (4, 17):
    for y in (4, 10): px[y:y + 2, x:x + 2] = PAL[BOLT][2]; px[y - 1, x:x + 2] = PAL[STEEL][1]
put(Z['SPLICE'], px, px.reshape(-1, 3).mean(0))
g = np.full((10, 10), 1.0); g[0] = .4; g[-1] = 1.6; px = tone(STEEL, g)
for x in (1, 7):
    for y in (1, 7): px[y:y + 2, x:x + 2] = PAL[BOLT][1]
put(Z['FOOT'], px, px.reshape(-1, 3).mean(0), 2)
for n, mat, s, o in (('TRIM', MAROON, 2, 'V'), ('EAVE', MAROON, 2, 'H'), ('DRIP', IVORY, 2, 'H')):
    x, y, w, h = Z[n]; g = steel(w, h, s, o, .12)
    if n != 'TRIM': g[:, w // 2 - 32] = s - .8                                                                                    # 軒の板の継ぎ目（1m ごと）
    put(Z[n], tone(mat, g), PAL[mat][s])
def roof(mat, top):
    """屋根の面（横 2m＝128、縦 5.6m＝360。行 0 が裏〔南〕の縁）。上：0.5m ごとの板の継ぎ目（明・暗の 2本の線）、1.87m ごとの重ね、留め具の列。裏：0.93m ごとの桟、板の継ぎ目。"""
    h, w = 360, 128; g = np.full((h, w), 2.0) + (.10 if top else .07) * np.tile(PAINT.T, (2, 1))[:h, :w]
    for i, x in enumerate(range(0, w, 32)): g[:, x + 1:x + 32] += (-.10, .06, -.04, .10)[i]                                        # 板ごとの、ごく弱い差
    if top:
        for y in range(24, h, 48): g[y:y + 1, 8::16] = 1.2; g[y + 1:y + 2, 8::16] = 2.5                                              # 留め具（25cm ごと、75cm おきの列）
        for y in (120, 240): g[y] = 2.8; g[y - 1] = 1.1; g[y - 2] = 1.6
        g[0] = 1.2; g[-1] = 2.8
        for x in range(0, w, 32): g[:, x] = 1.05; g[:, (x + 1) % w] = 2.75
    else:
        for y in range(30, h, 60): g[y:y + 3] = 2.35; g[y - 1] = 1.2; g[y + 3] = 1.7
        for x in range(0, w, 32): g[:, x] = np.minimum(g[:, x], 1.5)
    return tone(mat, g)
put(Z['ROOF_TOP'], roof(MAROON, True), PAL[MAROON][2]); put(Z['ROOF_UNDER'], roof(IVORY, False), PAL[IVORY][2])
for n in ('ROOF_TOP', 'ROOF_UNDER'):                                                                                             # 横は 2m でくり返すので、余白は反対の縁の色
    x, y, w, h = Z[n]; A[y:y + h, x - 2:x] = A[y:y + h, x + w - 2:x + w]; A[y:y + h, x + w:x + w + 2] = A[y:y + h, x:x + 2]
# ---- 部品の面に貼る、短い帯（椅子の脚・足の板・軒） ----
cur = [130, 4]; made = {}
def strip(mat, s, o, w):
    k = (mat, s, o, w)
    if k not in made:
        if cur[1] + 60 > 246: cur[0] += 32; cur[1] = 4
        z = (cur[1] + 2, cur[0] + 2, 56, w); cur[1] += 62; assert w <= 28 and cur[0] + 32 < 368; put(z, tone(mat, steel(56, w, s, o)), PAL[mat][s]); made[k] = z
    return made[k]
def st(mat, base):
    old_fn = p.flat(mat, base)
    def fn(pts, ids, n):
        P = [pts[i] for i in ids]; e = max((p.vsub(P[(j + 1) % len(P)], P[j]) for j in range(len(P))), key=p.vlen); d = p.vunit(e); a = p.vunit(p.vcross(n, d)); o = 'V' if abs(d[2]) > .5 else 'H'
        if (d[2] if o == 'V' else d[0] + d[1]) < 0: d = p.vmul(d, -1)
        if a[2] < -1e-6 or (abs(a[2]) < 1e-6 and a[0] + a[1] < 0): a = p.vmul(a, -1)
        us = [p.vdot(q, d) * 64 for q in P]; vs = [p.vdot(q, a) * 64 for q in P]; L, W = max(us) - min(us), max(vs) - min(vs)
        if W < 1.6 or len(ids) == 3: return old_fn(pts, ids, n)
        z = strip(mat, p.shade(base, n), 'V' if abs(n[2]) > .45 else o, max(2, round(W))); f = min(1, 54 / L); return [(z[0] + 1 + (u - min(us)) * f, z[1] + (v - min(vs)) / W * z[3]) for u, v in zip(us, vs)]
    return fn
def zone_uv(z, u, v): x, y, w, h = z; return (x + u * w, y + v * h)
def bench():
    o = p.Obj('StandBench4D'); m = len(p.PROF); x0, x1 = -p.W / 2, p.W / 2; pts = [(x0, y, z) for y, z in p.PROF] + [(x1, y, z) for y, z in p.PROF]; faces = []; side = p.flat(SEAT, 1)
    for k in range(m - 2): tri = [4, (5 + k) % m, (6 + k) % m]; faces.append((tri, (-1, 0, 0), side)); faces.append(([i + m for i in tri], (1, 0, 0), side))
    area = sum(p.PROF[i][0] * p.PROF[(i + 1) % m][1] - p.PROF[(i + 1) % m][0] * p.PROF[i][1] for i in range(m))
    zones = {4: ('SEAT_TOP', lambda i: 1 - (p.D_FRONT - i[1]) / .40), 3: ('SEAT_BACK', lambda i: (i[2] - .43) / .34), 1: ('SEAT_REAR', lambda i: (i[2] - .37) / .40), 5: ('SEAT_FRONT', lambda i: (i[2] - .37) / .06), 2: ('SEAT_EDGE', lambda i: (i[1] + .23) / .06)}
    for j in range(m):
        a, b = p.PROF[j], p.PROF[(j + 1) % m]; dy, dz = b[0] - a[0], b[1] - a[1]; nrm = (0, dz, -dy) if area > 0 else (0, -dz, dy)
        uv = side if j == 0 else (lambda q, ids, n, z=Z[zones[j][0]], v=zones[j][1]: [(z[0] + (q[i][0] - x0) * DPM, z[1] + v(q[i]) * z[3]) for i in ids]); faces.append(([j, (j + 1) % m, (j + 1) % m + m, j + m], nrm, uv))
    o.add('seat_back', pts, faces); s2, s1 = st(STEEL, 2), st(STEEL, 1); LY, LS, SU = p.LEG_Y, p.LEG_S, p.SEAT_UNDER
    for lx in p.LEG_X:
        def plate(q, ids, n, lx=lx): return s1(q, ids, n) if n[2] < .9 else [(p.PLATE_TOP[0] + (q[i][0] - lx + .05) * DPM, p.PLATE_TOP[1] + (q[i][1] - LY + .15) * DPM) for i in ids]
        p.box(o, 'leg_plate', (lx - .05, LY - .15, 0), (lx + .05, LY + .15, .012), plate); p.box(o, 'legs', (lx - LS / 2, LY - LS / 2, .012), (lx + LS / 2, LY + LS / 2, SU - .04), s2); p.box(o, 'seat_arms', (lx - .02, -.15, SU - .04), (lx + .02, .19, SU), s2)
        a, b = p.PROF[1], p.PROF[2]; t = .025; p0 = (lx - .018, a[0], SU - .04); p1 = (lx - .018, a[0] + (b[0] - a[0]) * .85, a[1] + (b[1] - a[1]) * .85); p.prism(o, 'back_struts', [p0, (p0[0], p0[1] - t, p0[2]), (p1[0], p1[1] - t, p1[2]), p1], (.036, 0, 0), s2)
    for xa, xb in ((p.LEG_X[0] + LS / 2, p.LEG_X[1] - LS / 2), (p.LEG_X[1] + LS / 2, p.LEG_X[2] - LS / 2)): p.box(o, 'cross_rails', (xa, LY - .02, SU - .10), (xb, LY + .02, SU - .06), s1)
    return o
def rail_foot():
    """足の板 13cm 角（ボルト 4つは絵）と、2段のつば。"""
    o = p.Obj('StandRailFootD'); z = Z['FOOT']; dk = st(STEEL, 1); p.box(o, 'plate', (-.065, -.065, 0), (.065, .065, .014), lambda q, ids, n: [zone_uv(z, (q[i][0] + .065) / .13, (q[i][1] + .065) / .13) for i in ids] if n[2] > .9 else dk(q, ids, n))
    p.prism(o, 'collar', p.ngon(0, 0, .014, .040, 6, math.pi / 6), (0, 0, .055), p.flat(STEEL, 2)); p.prism(o, 'collar', p.ngon(0, 0, .069, .034, 6, math.pi / 6), (0, 0, .035), p.flat(STEEL, 3)); return o
def post_base():
    o = p.Obj('StandPostBaseD'); dk, s2 = st(STEEL, 1), st(STEEL, 2); p.box(o, 'plate', (-.20, -.20, 0), (.20, .20, .025), dk); h = p.POST / 2
    for sx in (-1, 1):
        for sy in (-1, 1): p.nut_up(o, 'nuts', sx * .15, sy * .15, .025)
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ring = [(dx * h, -.006, .025), (dx * (h + .09), -.006, .025), (dx * h, -.006, .185)] if dx else [(-.006, dy * h, .025), (-.006, dy * (h + .09), .025), (-.006, dy * h, .185)]; p.prism(o, 'ribs', ring, (0, .012, 0) if dx else (.012, 0, 0), p.flat(STEEL, 2))
    for z0, z1, w in ((.205, .245, .118), (.245, .262, .108)): p.box(o, 'foot_band', (-w, -w, z0), (w, w, z1), s2)                    # 足の帯（リブの上）
    return o
def post_head():
    """柱の頭（原点は、柱の芯・梁の下の端）：2段の帯。"""
    o = p.Obj('StandPostHeadD'); s2 = st(STEEL, 2)
    for z0, z1, w in ((-.19, -.165, .108), (-.10, -.055, .118), (-.055, 0, .138)): p.box(o, 'head', (-w, -w, z0), (w, w, z1), s2)
    return o
def joint():
    o = p.beam_joint(); o.name = 'StandBeamJointD'; return o
def eave():
    o = p.Obj('StandEaveD')
    def uv(z, za, zb): return lambda q, ids, n: [(z[0] + 1 + (q[i][0] + .5) * 64, z[1] + (q[i][2] - za) / (zb - za) * z[3]) for i in ids]
    mr, iv = p.flat(MAROON, 2), p.flat(IVORY, 2); pick = lambda f, r: lambda q, ids, n: f(q, ids, n) if n[1] > .9 else r(q, ids, n)
    p.box(o, 'fascia', (-.5, 0, -.16), (.5, .04, .04), pick(uv(Z['EAVE'], -.16, .04), mr)); p.box(o, 'drip', (-.5, .04, -.16), (.5, .06, -.13), pick(uv(Z['DRIP'], -.16, -.13), iv)); return o
# 前の梁のつなぎの絵の座標は、色の区画（前の絵の場所のまま）だけを使う
p.AW = p.AH = S; objs = [bench(), rail_foot(), post_base(), post_head(), joint(), eave()]; meta = {}
for o in objs:
    L = [f'# original fictional town stadium stand part ({o.name}), metres, Y up, OBJ = (-east, up, north)', f'o {o.name}'] + ['v ' + p.fmt(p.objxyz(q)) for q in o.V]
    for f in o.F: L += ['vt ' + p.fmt(uv) for uv in f[1]]
    L += ['vn ' + p.fmt(p.objxyz(f[2])) for f in o.F] + ['s off', 'usemtl Stand']; edges = p.Counter()
    for i, (tri, _, norm, part) in enumerate(o.F):
        a, b, c = (o.V[t] for t in tri); cr = p.vcross(p.vsub(b, a), p.vsub(c, a)); assert p.vlen(cr) > 1e-12 and p.vdot(cr, norm) > 0, (o.name, part)
        for q in range(3): edges[(tri[q], tri[(q + 1) % 3])] += 1
        L.append('f ' + ' '.join(f'{t + 1}/{3 * i + j + 1}/{i + 1}' for j, t in enumerate(tri)))
    assert all(c == 1 and edges[(b, a)] == 1 for (a, b), c in edges.items()), o.name
    (OUT / f'{o.name}.obj').write_text('\n'.join(L) + '\n', encoding='ascii', newline='\n'); meta[o.name] = dict(triangles=len(o.F), by_part=dict(sorted(o.counts.items())))
def png(path, a):
    h, w = a.shape[:2]; b = np.clip(np.round(a), 0, 255).astype(np.uint8)[::-1]; raw = b''.join(b'\0' + r.tobytes() for r in b)
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + p.chunk(b'IHDR', p.struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) + p.chunk(b'IDAT', zlib.compress(raw, 9)) + p.chunk(b'IEND', b''))
png(OUT / 'StandDetailAtlas.png', A)
# ================= コンクリート（倍率の絵。1.0 が土台の色） =================
C = json.loads((HERE / 'concrete.json').read_text(encoding='utf-8')); base = np.array([int(C['palette_srgb'][2][i:i + 2], 16) for i in (0, 2, 4)], float); SC = C['scale']; W = 128; H = 192; T = np.ones((H, W)); AR = np.tile(AREA, (2, 1))
def band(name, start, rows, slot, g):
    if name in C['band_stats']: g = g * (sum(SC[int(k)] * v for k, v in C['band_stats'][name]['share'].items()) / g.mean())           # 前の絵の、同じ帯の平均に合わせる
    T[start:start + rows] = g; T[start + rows:start + slot] = g[-1]
def area(rows, y0, k=.028): return 1 + k * AR[y0:y0 + rows, :W]
def joints(g, xs):
    for x in xs: g[:, x % W] = .84; g[:, (x + 1) % W] = np.maximum(g[:, (x + 1) % W], 1.055)
g = area(28, 0)                                                                                                                  # 段の床：行 0＝先の縁。椅子の下は少し暗く、脚の足の板のまわりに暗い縁
g[12:26] *= .975
for b in (0, 64):
    for lx in (.18, 1.0, 1.82): x = b + round(lx * 32); g[15:26, [i % W for i in range(x - 3, x + 4)]] *= .93; g[14, [i % W for i in range(x - 2, x + 3)]] *= .965
joints(g, (0, 64)); g[0] = 1.12; g[1] = 1.06; g[4] = .955; g[26:] = .86; band('tread', 0, 28, 32, g)
g = area(14, 40); joints(g, (0,)); g[0] = 1.12; g[1] = 1.06; g[4] = .955; g[13] = .88; band('stair', 32, 14, 16, g)
g = area(11, 60); joints(g, (0, 64)); g[0] = .82; g[1] = .93; g[10] = 1.08; band('riser', 48, 11, 16, g)
g = area(52, 70); joints(g, (0, 64)); g[0] = 1.12; g[1] = 1.05; g[3] = .95; g[27] = .87; g[28] = np.maximum(g[28], 1.05); band('aisle', 64, 52, 56, g)
g = area(48, 10)                                                                                                                 # 縦の面：型枠 2m×0.9m、打ち継ぎの線（0.9m）、型枠の穴、水の流れたあと、地面ぎわの暗い所
for x, w, y in ((9, 4, 16), (27, 3, 30), (43, 5, 8), (71, 3, 22), (90, 5, 12), (112, 4, 33)): g[y:29, x:x + w] *= .972; g[34 + y % 9:, x + 5:x + 5 + w] *= .975
g[24:29] *= .975; g[29] = .85; g[30] = 1.06; joints(g, (0, 64))
for x in (15, 47, 79, 111):
    for y in (7, 21, 38): g[y:y + 2, x:x + 2] = .82; g[y - 1, x:x + 2] = 1.05
g[0] = .80; g[1] = .90; g[2:4] *= .95; band('vert', 120, 48, 56, g)
g = np.array([.66, .80, .70, .84])[:, None] * np.ones((1, W)); band('nose', 176, 4, 16, g)                                         # すべり止めの帯（5cm）：長さの向きの線だけ
C2 = np.round(T / .0125) * .0125; png(OUT / 'StandDetailConcrete.png', base * C2[..., None])
meta['_zones'] = Z; meta['_atlas'] = dict(size=[S, S], colours=len(np.unique(np.round(A).reshape(-1, 3), axis=0)), strips=len(made)); meta['_concrete'] = dict(size=[W, H], colours=len(np.unique(C2)), neighbour_diff={n: round(float(np.mean(np.abs(np.diff(C2[a:b], axis=1)) > .001)), 3) for n, a, b in (('tread', 0, 28), ('riser', 48, 59), ('aisle', 64, 116), ('vert', 120, 168))}, before=C['band_stats'])
(OUT / 'counts_detail.json').write_text(json.dumps(meta, indent=1, sort_keys=True) + '\n', encoding='utf-8', newline='\n'); print({k: v['triangles'] for k, v in meta.items() if k[0] != '_'}, meta['_atlas'], {k: v for k, v in meta['_concrete'].items() if k != 'before'})
