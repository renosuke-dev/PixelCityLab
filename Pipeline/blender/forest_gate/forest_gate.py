# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その4）：Claude Code が書いた。架空の、町の森の入口の門 3つの「原型」。実在の門・施設の形は写していない。鳥居の形にしない（屋根・方づえ・石の柱・片側 2本の柱）。
# 文字・数字・ロゴ・さび・塗りのはがれ・しみは、描かない。金具は、黒い鉄。1m＝64ドット。
#   ForestM1：屋根のある木の門（角材の柱 2本・梁・腕木と方づえ・板ぶきの切妻屋根・自然石の台・無地の木の札）
#   ForestM2：自然石を積んだ低い門柱 2本（上の梁なし）と、両わきから森の中へ続く木の柵、屋根付きの案内板（地図の絵は、色の面だけ）
#   ForestM3：皮を残した丸太の門（柱 片側 2本ずつ・太い梁 1本・斜めの方づえ・足もとの石・ランタン形の灯り）。ForestM3_Glass：灯りの光る板
# 軸：（外〔南〕の向き, 門の線に沿う向き, 上。m）。原点は、門の中心（今の門と同じ位置）。門は斜面に建つ（外から森へ、1m で 0.5〜0.6m 上がる）：地面の高さ H(x) は、Unity の地形を測った値。
#   blender --background --factory-startup --python-exit-code 1 --python forest_gate.py -- --fields <make_textures4.py が作る npz> --out <新しいフォルダ>
import argparse, json, math, sys, zlib, random
from pathlib import Path
HERE = Path(__file__).resolve().parent; sys.path.insert(0, str(HERE.parent / 'east_gate')); sys.dont_write_bytecode = True
import east_gate_kit2 as k
import gate_kit3 as g3
ap = argparse.ArgumentParser(); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
g3.init(args.fields, 1024, 1024); F = g3.F; hx = bytes.fromhex; crc = lambda *a: zlib.crc32(repr(a).encode())
sky = [146 if x < 490 else 2 for x in range(k.AW)]; objs, info = [], {}
def pack(key, w, h, fn, pad=1):
    if key not in g3.zones:
        W = w + 2 * pad; y, x = min((max(sky[x:x + W]), x) for x in range(2, k.AW - W - 1, 2)); assert y + h + 2 * pad <= k.AH, ('atlas is full', key, w, h, y)
        sky[x:x + W] = [y + h + 2 * pad] * W; k.zone(x + pad, y + pad, w, h, fn, pad); g3.zones[key] = (x + pad, y + pad, w, h); g3.cur[0] = max(g3.cur[0], y + h + 2 * pad)
    return g3.zones[key]
g3.alloc = pack
def new(n): o = k.Obj(n, 'own'); objs.append(o); return o
def Y(s, a, b): return (min(s * a, s * b), max(s * a, s * b))
def H(x):
    """門のまわりの地面の高さ（門の中心の地面から m。x は外の向き）。"""
    t = [(-5, 2.22), (-4, 2.09), (-3, 1.79), (-2, 1.28), (-1, .71), (0, .06), (1, -.46), (2, -.81), (3, -1.01), (9, -1.01)]; x = max(-5, min(9, x))
    for (a, p), (b, q) in zip(t, t[1:]):
        if a <= x <= b: return p + (q - p) * (x - a) / (b - a)
# ---------------- 絵 ----------------
W1 = [hx(h) for h in ('33211A', '55382A', '74503A', '8E6749', 'AB8460')]; W2 = [hx(h) for h in ('553A28', '7D583D', '9E7652', 'B78F68', 'D0AC82')]; W3 = [hx(h) for h in ('43352A', '6A5644', '89725A', 'A48C70', 'BFA98A')]   # 柱と梁・札・柵（色のちがう木）
IRON = len(k.PAL); k.PAL.append([hx(h) for h in ('17181B', '222428', '2E3136', '43474E')]); k.COLORS.append(('17181B', '222428', '2E3136', '43474E'))
for s in range(4): u, v = k.cell(IRON, s); k.zone(u - 5, v - 5, 11, 11, lambda x, y, s=s: k.PAL[IRON][s], 0)
Z = g3.paint(IRON, 2); BARK, BP = F['bark'], [bytes(int(c) for c in q) for q in F['bark_pal']]; FS, FP = F['fieldstone'], [bytes(int(c) for c in q) for q in F['fieldstone_pal']]; SH, SP = F['shingle'], [bytes(int(c) for c in q) for q in F['shingle_pal']]
WF = F['wood'].astype(int); CH = F['chisel'].astype(int)
def grain(pal, w, h, vert, seed):
    """木の面：長さの向きの木目、両方の縁の暗い線と内の明るい線、長い割れ目 1本、節（だ円の暗い芯と、まわりの明るい輪）。"""
    ln, wd = (h, w) if vert else (w, h); y0 = crc(seed, w, h) % 90; cr = 3 + crc(seed, 'c') % max(1, wd - 6); kn = [(20 + crc(seed, 'k', i) % 40 + i * 97, 4 + crc(seed, 'q', i) % max(1, wd - 8)) for i in range(max(0, ln // 97 + 1))] if wd >= 10 else []
    def px(x, y):
        a, b = (y, x) if vert else (x, y); q = int(WF[(y0 + b) % WF.shape[0], (a + 37 * seed) % 256]); s = 2 + q
        for ka, kb in kn:
            d = ((a - ka) / 3.2) ** 2 + ((b - kb) / 1.7) ** 2
            if d < .45: s = 0
            elif d < 1.3: s = 1
            elif d < 2.6: s = 3
        if b in (0, wd - 1): s = 0 if wd > 5 else 1
        elif not vert and b == wd - 2 or vert and b == 1: s = 3 + max(0, q)
        elif wd > 12 and b == cr and (a + seed * 53) % 190 < 74: s = 0
        elif wd > 12 and b == cr + 1 and (a + seed * 53) % 190 < 74: s = 3
        if a in (0, ln - 1): s = 0
        return pal[max(0, min(4, s))]
    return px
def rings(pal, w, h, seed=0, bark=False):
    """木口：年輪（中心から 2〜3ドットおきの輪）と、中心からの細い割れ目 1本。bark：外の 2ドットは皮。"""
    cx, cy = w * .46, h * .53; R = min(w, h) / 2; th = crc(seed) % 628 / 100
    def px(x, y):
        dx, dy = x + .5 - cx, y + .5 - cy; e = math.hypot(x + .5 - w / 2, y + .5 - h / 2); d = math.hypot(dx, dy) + .5 * math.sin(math.atan2(dy, dx) * 3 + seed)
        if bark and e > R - 2: return BP[0 if e > R - 1 else 2]
        if not bark and (x in (0, w - 1) or y in (0, h - 1)): return pal[1]
        if d > 2 and abs(math.sin(math.atan2(dy, dx) - th)) * d < .5 and math.cos(math.atan2(dy, dx) - th) > 0 and d < R * .8: return pal[0]
        return pal[1 if d < 1.2 else 2 if int(d / 1.35) % 2 else 4 if d < R * .55 else 3]
    return px
def rect_uv(z, w, h, u0, v0, U, V, fu=1, fv=1): return lambda p: (z[0] + max(0, min(w, (p[U] - u0) * 64 * fu)), z[1] + max(0, min(h, (p[V] - v0) * 64 * fv)))
def bx(o, part, lo, hi, uv): k.box(o, part, lo, hi, uv)
def timber(o, part, lo, hi, pal, seed=0):
    """角材：面ごとに、その大きさの木目。端の面は、年輪の木口。"""
    d = [hi[i] - lo[i] for i in range(3)]; ax = max(range(3), key=lambda i: d[i])
    def uv(pts, ids, n):
        m = max(range(3), key=lambda i: abs(n[i])); a, b = [i for i in range(3) if i != m] if m != 2 else (1, 0); w, h = max(1, round(d[a] * 64)), max(1, round(d[b] * 64)); vert = ax == b
        z = pack(('ring', id(pal), w, h), w, h, rings(pal, w, h, w)) if m == ax and min(w, h) >= 6 else pack((id(pal), w, h, vert, (m + seed) % 3), w, h, grain(pal, w, h, vert, 1 + (m + seed) % 3)); return [(z[0] + (pts[i][a] - lo[a]) / d[a] * w, z[1] + (pts[i][b] - lo[b]) / d[b] * h) for i in ids]
    bx(o, part, lo, hi, uv)
def strut(o, part, ring, delta, pal, seed=0):
    """斜めの角材（平らな四角 ring を delta へ押し出す）：いちばん長い辺の向きの木目。"""
    L0 = max(k.vlen(k.vsub(ring[(i + 1) % 4], ring[i])) for i in range(4))
    def uv(pts, ids, n):
        P = [pts[i] for i in ids]; e = max((k.vsub(P[(j + 1) % len(P)], P[j]) for j in range(len(P))), key=k.vlen); d = k.vunit(e); a = k.vcross(n, d); us = [k.vdot(p, d) * 64 for p in P]; vs = [k.vdot(p, a) * 64 for p in P]; L, W = max(us) - min(us), max(vs) - min(vs); w, h = max(2, round(max(L, L0 * 64 * .8) if L > 24 else L)), max(2, round(W)); z = pack((id(pal), w, h, False, seed), w, h, grain(pal, w, h, False, 2 + seed)); return [(z[0] + (u - min(us)) / L * min(w, L), z[1] + (v - min(vs)) / max(W, 1e-6) * h) for u, v in zip(us, vs)]
    k.prism(o, part, ring, delta, uv)
def mesh(o, part, pts, faces):
    """faces：(頂点の番号の並び, その UV)。向きは、並びのまま。"""
    o.shell_wound(part, pts, {(lambda uv: lambda p, i, n: uv)(uv): [ids] for ids, uv in faces})
def log(o, part, a, b, r0, r1, N=10, end='WW', rot=.3, bark=True, pal=W3, seg=3.5, v0=0):
    """丸太（a から b へ）。皮の絵は 0.875m のくり返しなので、seg（0.875 の倍数）ごとに切っても、つながる。"""
    ax = k.vsub(b, a); L = k.vlen(ax); d = k.vunit(ax); e1 = k.vunit(k.vcross((0, 1, 0) if abs(d[1]) < .7 else (0, 0, 1), d)); e2 = k.vcross(d, e1); cuts = [0.0]
    while cuts[-1] + seg < L - 1e-6: cuts.append(cuts[-1] + seg)
    cuts.append(L); w = round(2 * math.pi * max(r0, r1) * 64); h = 224 if bark else round(min(seg, L) * 64)
    if bark: off = crc(w) % 40; z = pack(('bark', w), w, h, lambda x, y: BP[int(BARK[y % 56, (x + off) % 56])])
    else: z = pack(('pole', id(pal), w, h), w, h, grain(pal, w, h, True, 3))
    pts = []
    for c in cuts: r = r0 + (r1 - r0) * c / L; pts += [k.vadd(k.vadd(a, k.vmul(d, c)), k.vadd(k.vmul(e1, r * math.cos(rot + 2 * math.pi * j / N)), k.vmul(e2, r * math.sin(rot + 2 * math.pi * j / N)))) for j in range(N)]
    fs = []; T = lambda r: pack(('end', bark, round(r * 128)), round(r * 128), round(r * 128), rings(W2 if bark else pal, round(r * 128), round(r * 128), 5, bark))
    for i, (c0, c1) in enumerate(zip(cuts, cuts[1:])):
        for j in range(N): q = (j + 1) % N; hh = (c1 - c0) * 64; fs.append(((i * N + j, i * N + q, (i + 1) * N + q, (i + 1) * N + j), [(z[0] + w * j / N, z[1]), (z[0] + w * (j + 1) / N, z[1]), (z[0] + w * (j + 1) / N, z[1] + hh), (z[0] + w * j / N, z[1] + hh)]))
    for base, r, sg in ((0, r0, -1), (N * (len(cuts) - 1), r1, 1)):
        t = T(r); R = t[2] / 2; ids = [base + j for j in range(N)]; uv = [(t[0] + R + (R - .3) * math.cos(rot + 2 * math.pi * j / N) * sg, t[1] + R + (R - .3) * math.sin(rot + 2 * math.pi * j / N)) for j in range(N)]; fs.append((ids, uv) if sg > 0 else (ids[::-1], uv[::-1]))
    mesh(o, part, pts, fs)
def ringband(o, part, c, d, r, hw, N=10, rot=.3):
    """丸太を巻く、黒い鉄の帯。"""
    d = k.vunit(d); e1 = k.vunit(k.vcross((0, 1, 0) if abs(d[1]) < .7 else (0, 0, 1), d)); e2 = k.vcross(d, e1); pts = [k.vadd(k.vadd(c, k.vmul(d, s * hw)), k.vadd(k.vmul(e1, r * math.cos(rot + 2 * math.pi * j / N)), k.vmul(e2, r * math.sin(rot + 2 * math.pi * j / N)))) for s in (-1, 1) for j in range(N)]
    o.shell_wound(part, pts, {Z: [(j, (j + 1) % N, N + (j + 1) % N, N + j) for j in range(N)] + [tuple(range(N))[::-1], tuple(range(N, 2 * N))]})
def stones(o, part, ring, levels, key, u0=0):
    """自然石を積んだ柱・台：上から見た多角形 ring（反時計回り）を、levels（高さ, 倍率）で重ねる。絵は、まわりに沿って巻く（継ぎ目は、始めの角）。"""
    cx, cy = sum(p[0] for p in ring) / len(ring), sum(p[1] for p in ring) / len(ring); N = len(ring); per = [0.0]
    for i in range(N): per.append(per[-1] + math.dist(ring[i], ring[(i + 1) % N]))
    w = round(per[-1] * 64); z0 = levels[0][0]; h = round((levels[-1][0] - z0) * 64); z = pack(('fs', key), w, h, lambda x, y: FP[int(FS[(y + u0) % 56, (x + u0 * 3) % 56])]); pts = [(cx + (p[0] - cx) * s, cy + (p[1] - cy) * s, zz) for zz, s in levels for p in ring]; fs = []
    for i in range(len(levels) - 1):
        for j in range(N): q = (j + 1) % N; v = [(levels[i + a][0] - z0) * 64 for a in (0, 1)]; u = [per[j] * 64, per[j + 1] * 64]; fs.append(((i * N + j, i * N + q, (i + 1) * N + q, (i + 1) * N + j), [(z[0] + u[0], z[1] + v[0]), (z[0] + u[1], z[1] + v[0]), (z[0] + u[1], z[1] + v[1]), (z[0] + u[0], z[1] + v[1])]))
    fl = ROCK(max(math.dist(p, (cx, cy)) for p in ring) * 2); m = N * (len(levels) - 1); fs.append((tuple(range(m, m + N)), [fl(pts[i], cx, cy) for i in range(m, m + N)])); fs.append((tuple(range(N))[::-1], [fl(pts[i], cx, cy) for i in range(N)][::-1])); mesh(o, part, pts, fs)
RK = [hx(h) for h in ('47433D', '625D54', '7B7569', '938B7C', 'B0A794')]
def ROCK(size=1.2):
    """1つの大きな石の面：割れた面の、色の段（目地なし）と、細い割れ線 2本。"""
    n = 80
    sd = [(crc('rk', i) % n, crc('rq', i) % n, (2, 3, 1, 2, 3, 2, 1)[i % 7]) for i in range(16)]
    def px(x, y):                                                                                     # 割れた面：いちばん近い点ごとに 1段。面の境の上の側は明るく、下の側は暗い
        d = sorted((((x - a + 40) % 80 - 40) ** 2 + (((y - b + 40) % 80 - 40) * 1.35) ** 2, q, a, b) for a, b, q in sd); s = d[0][1]
        if math.sqrt(d[1][0]) - math.sqrt(d[0][0]) < 1.0: s = max(0, min(d[0][1], d[1][1]) - 1) if (y - d[0][3]) < 0 else min(4, s + 1)
        return RK[max(0, min(4, s + (int(CH[(y * 2) % CH.shape[0], (x * 2) % CH.shape[1]]) if (x // 3 + y // 2) % 5 == 0 else 0)))]
    z = pack(('rock',), n, n, px); return lambda p, cx, cy: (z[0] + max(1, min(n - 1, n / 2 + (p[0] - cx) * 52)), z[1] + max(1, min(n - 1, n / 2 + (p[1] - cy) * 52)))
def boulder(o, part, cx, cy, z, r, h, seed, N=6):
    """足もとの、丸みのある石 1つ（z は地面）。"""
    rnd = random.Random(seed); rad = [r * rnd.uniform(.8, 1.18) for _ in range(N)]; zc = ROCK(); pts, fs = [], []
    for zz, s in ((z - .20, .94), (z + h * .35, 1.0), (z + h * .9, .62)): pts += [(cx + rad[j] * s * math.cos(2 * math.pi * j / N), cy + rad[j] * s * .90 * math.sin(2 * math.pi * j / N), zz + (rnd.uniform(-.12, .12) * h if s < 1 and zz > z else 0)) for j in range(N)]
    t = pack(('rock',), 80, 80, None); w = 2 * math.pi * r * 64
    for i in range(2):
        for j in range(N): q = (j + 1) % N; u = [(seed * 17 % 20) + min(58, w) * a / N for a in (j, j + 1)]; vv = [8 + (pts[a * N][2] - z + .16) * 64 for a in (i, i + 1)]; fs.append(((i * N + j, i * N + q, (i + 1) * N + q, (i + 1) * N + j), [(t[0] + u[0], t[1] + vv[0]), (t[0] + u[1], t[1] + vv[0]), (t[0] + u[1], t[1] + vv[1]), (t[0] + u[0], t[1] + vv[1])]))
    c = (cx, cy); top = 2 * N; apex = len(pts); pts.append((cx, cy, z + h * 1.12)); fs += [((top + j, top + (j + 1) % N, apex), [zc(pts[top + j], *c), zc(pts[top + (j + 1) % N], *c), zc(pts[apex], *c)]) for j in range(N)]; fs.append((tuple(range(N))[::-1], [zc(pts[i], *c) for i in range(N)][::-1])); mesh(o, part, pts, fs)
def roof(o, part, cy, L, cx, zr, run, rise, t, courses, pal, seg=2):
    """板ぶきの切妻屋根（棟は y に沿う）：割り板の段 courses を、少しずつ重ねる。上は割り板の絵、下と端は木。zr：棟の、板の下の面の高さ。"""
    sl = math.hypot(run, rise); cw = sl / courses
    for s in (-1, 1):
        d = (s * run / sl, 0, -rise / sl); nn = (s * rise / sl, 0, run / sl)
        for c in range(courses):
            a, b = max(0, c * cw - .05), (c + 1) * cw; up = .012 + .0
            for g in range(seg):
                y0, y1 = cy - L / 2 + L * g / seg, cy - L / 2 + L * (g + 1) / seg; P = lambda q, n: (cx + d[0] * q + nn[0] * n, y0, zr + d[2] * q + nn[2] * n); ring = [P(a, 0), P(b, 0), P(b, t + .02), P(a, t)]
                wz = round((y1 - y0) * 64); hz = round((b - a) * 64) + 1; key = ('sh', wz, hz, c % 3, g % 2); z = pack(key, wz, hz, lambda x, y, c=c, g=g: SP[int(SH[(y + 1 + 13 * (c * 2 + g)) % 64, (x + 23 * c + 31 * g) % 64])]); e = pack(('edge', wz), wz, 5, lambda x, y: pal[0 if x % 11 == 0 else 1 + (x // 11 * 7) % 3])
                pl = pack(('under', wz, hz), wz, hz, grain(pal, wz, hz, False, 4))
                def uv(pts, ids, n, a=a, b=b, y0=y0, z=z, e=e, pl=pl, P0=P(0, 0)):
                    sc = lambda p: ((p[0] - P0[0]) * d[0] + (p[2] - P0[2]) * d[2] - a) * 64
                    if k.vdot(n, nn) > .7: return [(z[0] + (pts[i][1] - y0) * 64, z[1] + max(0, hz - 1 - sc(pts[i]))) for i in ids]
                    if k.vdot(n, nn) < -.7: return [(pl[0] + (pts[i][1] - y0) * 64, pl[1] + max(0, hz - 1 - sc(pts[i]))) for i in ids]
                    if abs(n[1]) > .7: return [(e[0] + min(wz, max(0, sc(pts[i]))), e[1] + (0 if j in (0, 3) else 5)) for j, i in enumerate(ids)]
                    zz = [pts[i][2] for i in ids]; m = (min(zz) + max(zz)) / 2; return [(e[0] + (pts[i][1] - y0) * 64, e[1] + (0 if pts[i][2] < m else 5)) for i in ids]
                k.prism(o, part, ring, (0, y1 - y0, 0), uv)
def gable_frame(o, cy, L, cx, zr, run, rise, t, pal, w=.17, th=.05):
    """棟の押さえの木と、切妻の端の板（破風板）。"""
    sl = math.hypot(run, rise); d = lambda s: (s * run / sl, -rise / sl); n = lambda s: (s * rise / sl, run / sl)
    for e in (-1, 1):
        y0, y1 = Y(e, L / 2, L / 2 + th); y0, y1 = y0 + cy, y1 + cy
        for s in (-1, 1): p = lambda q, m: (cx + d(s)[0] * q + n(s)[0] * m, y0, zr + d(s)[1] * q + n(s)[1] * m); strut(o, 'barge', [p(.02 if s > 0 else -.02, t + .045), p(sl + .04, t + .05), p(sl + .04, t + .05 - w), p(.02 if s > 0 else -.02, t + .045 - w)], (0, y1 - y0, 0), pal, 1)
    for s in (-1, 1): p = lambda q, m: (cx + d(s)[0] * q + n(s)[0] * m, cy - L / 2 - th - .02, zr + d(s)[1] * q + n(s)[1] * m); strut(o, 'ridge_cap', [p(-.015, t + .02), p(.17, t + .035), p(.17, t + .075), p(-.015, t + .075)], (0, L + 2 * th + .04, 0), pal, 2)
def bolt(o, x, y, z, s, ax=0, r=.022, t=.02):
    lo = [x - r, y - r, z - r]; hi = [x + r, y + r, z + r]; lo[ax], hi[ax] = Y(s, abs((x, y, z)[ax]) if ax != 0 else x * s, (abs((x, y, z)[ax]) if ax != 0 else x * s) + t); bx(o, 'bolts', tuple(lo), tuple(hi), Z)

# ================= M1：屋根のある木の門 =================
g = new('ForestM1'); PW = .155; CY = 3.17
for s in (-1, 1):
    y = s * CY; ring = [(-.42, y - .37), (-.32, y - .405), (.32, y - .405), (.42, y - .36), (.42, y + .36), (.32, y + .41), (-.32, y + .41), (-.42, y + .37)]; stones(g, 'base', ring, [(-.85, 1.0), (.10, 1.0), (.58, .93)], 'm1', 5)
    k.stacked(g, 'base_cap', lambda z, q=iter([.25, .265, .24]): (lambda h: [(-h, y - h, z), (h, y - h, z), (h, y + h, z), (-h, y + h, z)])(next(q)), [.56, .62, .67], [g3.stone_trim(2)] * 2)
    timber(g, 'post', (-PW, y - PW, .66), (PW, y + PW, 3.20), W1, 1 + s); g3.taper_on(g, 'shoe', 0, y, [(.67, PW + .012), (.84, PW + .012)], Z)
    for sx in (-1, 1): bolt(g, sx * (PW + .010), y - .08, .755, sx); bolt(g, sx * (PW + .010), y + .08, .755, sx)
    timber(g, 'arm', (-1.02, y - .085, 3.44), (1.02, y + .085, 3.62), W1, 2)                                                            # 腕木（屋根を受ける、前後の材）
    for sx in (-1, 1):
        strut(g, 'arm_brace', [(sx * (PW - .02), y - .06, 2.62), (sx * (PW - .02), y - .06, 2.80), (sx * .72, y - .06, 3.45), (sx * .90, y - .06, 3.45)], (0, .12, 0), W1, 1)
        bx(g, 'plates', (min(sx * PW, sx * (PW + .014)), y - .05, 3.02), (max(sx * PW, sx * (PW + .014)), y + .05, 3.42), Z); bolt(g, sx * (PW + .012), y, 3.09, sx); bolt(g, sx * (PW + .012), y, 3.34, sx)
    strut(g, 'brace', [(-.06, y - s * (PW - .02), 2.36), (-.06, y - s * (PW - .02), 2.55), (-.06, y - s * .72, 3.135), (-.06, y - s * .93, 3.135)], (.12, 0, 0), W1, 1)
    timber(g, 'king', (-.075, y - .075, 3.60), (.075, y + .075, 4.06), W1, 1)
timber(g, 'beam', (-.135, -3.72, 3.13), (.135, 3.72, 3.45), W1, 1); timber(g, 'king', (-.075, -.075, 3.44), (.075, .075, 4.06), W1, 1)
for sx in (-1, 1): x0, x1 = Y(sx, .82, .95); timber(g, 'purlin', (x0, -3.86, 3.60), (x1, 3.86, 3.74), W1, 0)
timber(g, 'ridge', (-.075, -3.86, 4.04), (.075, 3.86, 4.22), W1, 0)
RUN, RISE = 1.28, .70; sl = math.hypot(RUN, RISE); ZR = 4.335                                                                            # 屋根の板の下の面の、棟の高さ
for i in range(12):
    y = -3.74 + 7.48 * i / 11 - .035
    for sx in (-1, 1): p = lambda x, dz: (sx * x, y, ZR - RISE / RUN * x + dz); strut(g, 'rafter', [p(.0, -.125), p(1.20, -.125), p(1.20, -.004), p(.0, -.004)], (0, .07, 0), W3, 1)
roof(g, 'roof', 0, 7.76, 0, ZR, RUN, RISE, .045, 4, W3); gable_frame(g, 0, 7.76, 0, ZR, RUN, RISE, .045, W1)
bx(g, 'sign', (-.03, -.72, 2.50), (.03, .72, 2.92), g3.facing(lambda pts, ids, n: (lambda z: [(z[0] + (pts[i][1] + .72) * 64, z[1] + (pts[i][2] - 2.50) * 64) for i in ids])(pack(('sign',), 92, 27, grain(W2, 92, 27, False, 6))), Z))
for y in (-.52, .52): bx(g, 'sign_iron', (-.045, y - .025, 2.88), (.045, y + .025, 3.14), Z)
info['M1'] = dict(post=2 * PW, clear=min(abs(v[1]) for v in g.V if v[2] < 2.1), under=2.50, top=max(v[2] for v in g.V))

# ================= M2：自然石の低い門柱と、木の柵 =================
g = new('ForestM2'); HP = 1.60
for s in (-1, 1):
    y = s * 3.26; ring = [(-.41, y - .31), (-.30, y - .42), (.29, y - .435), (.40, y - .33), (.42, y + .30), (.31, y + .41), (-.29, y + .42), (-.42, y + .32)]
    stones(g, 'pillar', ring, [(-.90, 1.0), (.55, .995), (1.10, .965), (HP - .12, .93)], 'm2', 2 if s > 0 else 2)
    N = 8; t = ROCK(); cap = [(p[0] * 1.13, y + (p[1] - y) * 1.13) for p in ring]; pts = [(p[0] * q, y + (p[1] - y) * q, z + dz) for z, q in ((HP - .125, .96), (HP - .06, 1.0), (HP + .035, .95), (HP + .075, .62)) for j, p in enumerate(cap) for dz in [.012 * math.sin(j * 2.1 + s) if z > HP - .1 else 0]]
    r80 = pack(('rock',), 80, 80, None); fs = []
    for i in range(3):
        for j in range(N): q = (j + 1) % N; u = (j * 9 % 66 + 2, j * 9 % 66 + 11); v = [(pts[a * N][2] - HP + .125) * 64 * 1.5 + 14 * j % 50 for a in (i, i + 1)]; fs.append(((i * N + j, i * N + q, (i + 1) * N + q, (i + 1) * N + j), [(r80[0] + u[0], r80[1] + v[0]), (r80[0] + u[1], r80[1] + v[0]), (r80[0] + u[1], r80[1] + v[1]), (r80[0] + u[0], r80[1] + v[1])]))
    fs.append((tuple(range(3 * N, 4 * N)), [t(pts[i], 0, y) for i in range(3 * N, 4 * N)])); fs.append((tuple(range(N))[::-1], [t(pts[i], 0, y) for i in range(N)][::-1])); mesh(g, 'cap', pts, fs)
    # 柵：門の線に沿って 2区間、そこから斜めに森の中へ 3区間（地面に沿って上る）
    line = [(0, 3.66), (0, 4.77), (0, 5.88)] + [(-1.02 * i, 5.88 + .62 * i) for i in (1, 2, 3)]
    for i, (x, yy) in enumerate(line):
        if i: gz = H(x); log(g, 'fence_post', (x, s * yy, gz - .45), (x, s * yy, gz + 1.06), .072, .066, 7, rot=.2, bark=False, pal=W3, seg=9)
        if i == 0: continue
        (xa, ya), zb = line[i - 1], H(x); za = H(xa); dx, dy = x - xa, yy - ya; L = math.hypot(dx, dy); nx, ny = -dy / L, dx / L
        for zz, hh in ((.36, .10), (.78, .11)): w = .032; a = [(xa + nx * q, s * (ya + ny * q), za + zz + e) for q, e in ((-w, 0), (w, 0), (w, hh), (-w, hh))]; strut(g, 'rail', a, (dx, s * dy, zb - za), W3, 1 + i % 2)
# 案内板（屋根付き。無地：地図の絵は、色の面だけ）
BX, BY = 1.75, 5.35; gz = H(BX); LEAF = [hx(h) for h in ('4C6B3C', '5F8048', '7C9A58', '3F7E93', 'C9A56A', 'E3D9BC', '8A5A3C')]
def mapart(x, y):
    if x < 2 or y < 2 or x > 93 or y > 53: return LEAF[5]
    if abs(x - 24 - 9 * math.sin(y * .10) - y * .12) < 3.2: return LEAF[3]
    if abs(y - 27 - 9 * math.sin(x * .075 + .6)) < 1.6 and x > 8 or abs(x - 62 - 6 * math.sin(y * .12)) < 1.6 and y > 24: return LEAF[4]
    if 68 < x < 76 and 34 < y < 40: return LEAF[6]
    return LEAF[0 if (x * .7 + 13 * math.sin(y * .16)) % 38 < 13 else 2 if (y + 9 * math.sin(x * .09)) % 34 < 9 else 1]
for y in (-.86, .86): timber(g, 'board_post', (BX - .06, BY + y - .06, gz - .5), (BX + .06, BY + y + .06, gz + 2.02), W1, 1)
mz = pack(('map',), 96, 56, mapart); back = pack(('mapback',), 96, 56, grain(W2, 96, 56, False, 5))
def muv(pts, ids, n): z = mz if n[0] > 0 else back; return [(z[0] + (pts[i][1] - BY + .75) * 64, z[1] + (pts[i][2] - gz - .92) * 64) for i in ids]
bx(g, 'board', (BX - .025, BY - .75, gz + .92), (BX + .025, BY + .75, gz + 1.795), g3.facing(muv, Z))
for z0, z1 in ((.83, .93), (1.785, 1.885)): timber(g, 'board_frame', (BX - .045, BY - .80, gz + z0), (BX + .045, BY + .80, gz + z1), W1, 0)
for y in (-.78, .78): timber(g, 'board_frame', (BX - .043, BY + y - .04, gz + .85), (BX + .043, BY + y + .04, gz + 1.86), W1, 0)
roof(g, 'board_roof', BY, 2.18, BX, gz + 2.27, .46, .27, .035, 2, W3, 1); gable_frame(g, BY, 2.18, BX, gz + 2.27, .46, .27, .035, W1, .12, .04)
for y in (-.86, .86): strut(g, 'board_arm', [(BX - .36, BY + y - .04, gz + 1.96), (BX + .36, BY + y - .04, gz + 1.96), (BX + .10, BY + y - .04, gz + 2.22), (BX - .10, BY + y - .04, gz + 2.22)], (0, .08, 0), W1, 1)
info['M2'] = dict(pillar=[.82, HP - H(0)], clear=min(abs(v[1]) for v in g.V if v[2] < 2.1), fence=sum(math.dist(a, b) for a, b in zip(line, line[1:])), top=max(v[2] for v in g.V))

# ================= M3：丸太を組んだ門 =================
g = new('ForestM3'); gl = new('ForestM3_Glass'); YI, YO = 3.04, 3.98; ZB = 3.78; RB = .235
for s in (-1, 1):
    for y, x, rt in ((YI, 0, .3), (YO, 0, 1.0)):
        log(g, 'post', (x, s * y, -.875), (x, s * y, 3.62), .215, .19, 10, rot=rt, seg=3.5); ringband(g, 'band', (x, s * y, 3.34), (0, 0, 1), .204, .035, 10, rt)
        for sx in (-1, 1): bolt(g, sx * .200, s * y, 3.34, sx, 0, .026, .024)
    log(g, 'tie', (0, s * (YI - .265), 1.14), (0, s * (YO + .40), 1.14), .105, .10, 8, seg=3.5)                                                    # 2本の柱をつなぐ、低い丸太
    log(g, 'brace', (0, s * (YI - .06), 2.42), (0, s * (YI - .98), 3.66), .105, .10, 8, seg=3.5); log(g, 'brace', (0, s * (YO - .04), 1.62), (0, s * (YI + .06), 3.02), .095, .09, 8, seg=3.5)
    log(g, 'brace', (0, s * (YO + .05), 2.62), (0, s * (YO + .72), 3.66), .095, .09, 8, seg=3.5)
    rnd = random.Random(3 + s)
    for i, (dx, dy, r, h) in enumerate(((.46, .02, .33, .24), (.42, .58, .24, .16), (.44, 1.10, .31, .22), (-.42, .34, .26, .17), (.80, .40, .19, .11))):
        yy = s * (YI + dy + .10); boulder(g, 'rocks', dx, yy, H(dx), r, h, 7 * i + s)
log(g, 'beam', (0, -4.98, ZB), (0, 4.98, ZB), RB, RB - .02, 12, rot=.26, seg=3.5)
for s in (-1, 1):
    for y in (YI, YO): ringband(g, 'band', (0, s * y, ZB), (0, 1, 0), RB + .012, .035, 12, .26)
# ランタン形の灯り（黒い鉄のわくと、光る板）
LZ = 2.66; bx(g, 'lamp', (-.018, -.018, LZ + .56), (.018, .018, ZB - RB + .03), Z); bx(g, 'lamp', (-.135, -.135, LZ), (.135, .135, LZ + .035), Z); g3.taper_on(g, 'lamp', 0, 0, [(LZ + .375, .155), (LZ + .40, .155), (LZ + .52, .05), (LZ + .575, .035)], Z)
for a in (-1, 1):
    for b in (-1, 1): bx(g, 'lamp', (min(a * .098, a * .122), min(b * .098, b * .122), LZ + .03), (max(a * .098, a * .122), max(b * .098, b * .122), LZ + .38), Z)
bx(g, 'lamp', (-.05, -.05, ZB - RB - .012), (.05, .05, ZB - RB + .05), Z)
q = [(-.105, -.105), (.105, -.105), (.105, .105), (-.105, .105)]
for i in range(4): (a, b), (c, d) = q[i], q[(i + 1) % 4]; gl.shell_wound('glass', [(a, b, LZ + .035), (c, d, LZ + .035), (c, d, LZ + .376), (a, b, LZ + .376)], {k.flat(g3.IVORY, 3, False): [(0, 1, 2, 3)]})
info['M3'] = dict(post=.43, beam=2 * RB, clear=min(abs(v[1]) for v in g.V if v[2] < 2.1), lamp=LZ, top=max(v[2] for v in g.V))

meta_objs, atlas = k.export(OUT, objs, 'forest_gate.mtl', 'ForestGates4_Atlas.png', ('ForestM3_Glass',))
(OUT / 'counts_forest4.json').write_text(json.dumps(dict(blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta_objs, atlas=dict(atlas, rows=g3.cur[0], zones=len(g3.zones)), info=info), indent=1, sort_keys=True) + '\n', encoding='ascii', newline='\n')
for o in objs: m = meta_objs[o.name]; print(o.name, m['triangles'], m['triangles_by_part'], m['min_east_north_up'], m['max_east_north_up'])
print('rows', g3.cur[0], 'of', k.AH, 'colours', atlas['colours'], json.dumps(info))
