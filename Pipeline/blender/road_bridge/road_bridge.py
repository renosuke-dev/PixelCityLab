# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その4）：Claude Code が書いた。架空の、町の車道の橋 2つの「原型」。実在の橋の形は写していない。
# 文字・数字・ロゴ・さび・塗りのはがれ・しみは、描かない。1m＝64ドット。
#   B1：下路式アーチ（太い補剛桁と箱形のリブ、H形の吊り材、門の形の枠、上の横つなぎとななめの材、床の下の横桁と縦桁、橋台・翼の壁・支承）
#   B2：桁橋（I形の主桁 4本を、中央の橋脚 1基で 2径間に。横桁とななめの材、縦の補剛材、地覆と高欄の柱、小判形の橋脚と張り出しの梁・水切り）
# 出す物：B?_Steel（塗った鉄。自分の絵）・B?_Near（近くだけの細部：ボルト・継ぎ目の金物・排水の口。同じ絵）・B?_Stone・B?_Conc（石・コンクリート。UV は Unity の側で、面の向きから付ける）
# 軸：（橋の長さの向き, 横の向き, 上。m）。z＝0 は、道の計画の面。反りと横の傾きは、Unity の側で、道の計画の高さを足して付ける。床・縁石・歩道・街灯は、今の橋の物を使う。
#   blender --background --factory-startup --python-exit-code 1 --python road_bridge.py -- --fields <make_textures4.py が作る npz> --out <新しいフォルダ>
import argparse, json, math, sys, zlib
from pathlib import Path
HERE = Path(__file__).resolve().parent; sys.path.insert(0, str(HERE.parent / 'east_gate')); sys.dont_write_bytecode = True
import east_gate_kit2 as k
import gate_kit3 as g3
ap = argparse.ArgumentParser(); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); OUT = Path(args.out).resolve(); OUT.mkdir(parents=True, exist_ok=True)
if any(OUT.iterdir()): raise FileExistsError('Choose a fresh --out directory')
g3.init(args.fields, 1024, 1024); hx = bytes.fromhex; objs, info = [], {}
def new(n): o = k.Obj(n, 'own'); objs.append(o); return o
def color(*c): k.PAL.append([hx(h) for h in c]); k.COLORS.append(c); f = len(k.PAL) - 1; [k.zone(k.cell(f, s)[0] - 5, k.cell(f, s)[1] - 5, 11, 11, lambda x, y, s=s: k.PAL[f][s], 0) for s in range(4)]; return f
TEAL = color('22424A', '305A62', '3E6B71', '5B8A8D'); IRON = color('24282D', '363C43', '4E555D', '6E767F'); Z = g3.paint(TEAL, 2); ZI = g3.paint(IRON, 2); IV = k.flat(g3.IVORY, 2); G = lambda pts, ids, n: [(8, 8)] * len(ids)   # G：石・コンクリート（UV は、あとで付ける）
C4 = k.PAL[TEAL]
def bolts(px, pts):
    """絵の上のボルト（3×3 ドット。左上が明るく、右下が暗い）。"""
    m = {}
    for bx, by in pts:
        for i in range(3):
            for j in range(3): m[(bx + i, by + j)] = C4[3] if (i, j) in ((0, 2), (0, 1), (1, 2)) else C4[0] if (i, j) in ((2, 0), (1, 0), (2, 1)) else C4[2]
        for i in range(3): m.setdefault((bx + 3, by + i - 1), C4[1]); m.setdefault((bx + i, by - 1), C4[1])
    return lambda x, y: m.get((x, y)) or px(x, y)
def plate(w, h, s=2, edge=True):
    """塗った板：上と左の縁が明るく、下と右の縁が暗い。面は、ごく弱い筋。"""
    seed = zlib.crc32(repr((w, h, s)).encode())
    def px(x, y):
        if edge and y in (0, h - 1): return C4[0 if y == 0 else 3]
        if edge and x in (0, w - 1): return C4[1]
        return g3.tint(C4[s], g3.WEAK[int(g3.PAINT[(y + seed) % 256, (x + seed // 7) % 256])])
    return px
def tri_ring(ring):
    """平らな多角形（反時計回り。へこみがあってもよい）を、三角形に分ける（耳を切る）。"""
    ids = list(range(len(ring))); out = []; cr = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    for _ in range(400):
        if len(ids) == 3: out.append(tuple(ids)); return out
        for q in range(len(ids)):
            a, b, c = ids[q - 1], ids[q], ids[(q + 1) % len(ids)]; A, B, C = ring[a], ring[b], ring[c]
            if cr(A, B, C) > 1e-9 and not any(cr(A, B, ring[i]) >= -1e-9 and cr(B, C, ring[i]) >= -1e-9 and cr(C, A, ring[i]) >= -1e-9 for i in ids if i not in (a, b, c)): out.append((a, b, c)); ids.remove(b); break
        else: raise ValueError('ear')
    raise ValueError('ear loop')
def sweep(o, part, frames, ring, uv, cap=None):
    """断面 ring（(e1, e2) の座標。t＝e1×e2 から見て反時計回り）を、frames（原点, e1, e2）に沿ってつなぐ。uv：1つか、{辺の番号: 塗り方}（-1 はその他）。"""
    m = len(ring); assert sum(ring[i][0] * ring[(i + 1) % m][1] - ring[(i + 1) % m][0] * ring[i][1] for i in range(m)) > 0
    pts = [k.vadd(p, k.vadd(k.vmul(a, q[0]), k.vmul(b, q[1]))) for p, a, b in frames for q in ring]; get = (lambda j: uv.get(j, uv.get(-1))) if isinstance(uv, dict) else (lambda j: uv); groups = {}
    for s in range(len(frames) - 1):
        for j in range(m): q = (j + 1) % m; groups.setdefault(get(j), []).append((s * m + j, s * m + q, (s + 1) * m + q, (s + 1) * m + j))
    e = (len(frames) - 1) * m; c = cap or get(-1)                                                                # cap＝False：端が、ほかの部材の中に隠れる物（ふたを省く）
    for t in tri_ring(ring) if cap is not False else (): groups.setdefault(c, []).append(t[::-1]); groups[c].append(tuple(e + i for i in t))
    o.shell_wound(part, pts, groups)
def alongx(xs, y=0, z=0): return [((x, y, z), (0, 1, 0), (0, 0, 1)) for x in xs]                                 # t＝+x
def alongy(ys, x=0, z=0): return [((x, y, z), (0, 0, 1), (1, 0, 0)) for y in ys]                                 # t＝+y。断面は（高さ, 長さの向き）
def alongz(zs, x=0, y=0): return [((x, y, z), (1, 0, 0), (0, 1, 0)) for z in zs]                                 # t＝+z
def I(w, z0, z1, tf, tw, w2=None):
    """I形の断面（横, 高さ）。w：フランジの幅、tw：ウェブの厚み。"""
    a, b, c = w / 2, tw / 2, (w2 or w) / 2; return [(-a, z0), (a, z0), (a, z0 + tf), (b, z0 + tf), (b, z1 - tf), (c, z1 - tf), (c, z1), (-c, z1), (-c, z1 - tf), (-b, z1 - tf), (-b, z0 + tf), (-a, z0 + tf)]
swap = lambda ring: [(z, y) for y, z in ring][::-1]
def bx(o, part, lo, hi, uv): k.box(o, part, tuple(min(a, b) for a, b in zip(lo, hi)), tuple(max(a, b) for a, b in zip(lo, hi)), uv)
def stick(o, part, a, b, w, h, uv, up=(0, 0, 1), cuts=1):
    """a から b への角材（w：横、h：up に近い向き）。長い物は、cuts に切る（絵の長さの都合）。"""
    d = k.vunit(k.vsub(b, a)); e1 = k.vunit(k.vcross(up, d)); e2 = k.vcross(d, e1); fr = [(k.vadd(a, k.vmul(k.vsub(b, a), i / cuts)), e1, e2) for i in range(cuts + 1)]; sweep(o, part, fr, [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], uv, False)
def bolt(o, p, ax, sg, r=.024, t=.020):
    """形のボルト（四角いとんがり 4面。裏は開いている）。p：板の面の点、ax：向きの軸。"""
    a, b = [i for i in range(3) if i != ax]; q = []
    for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1)): c = list(p); c[a] += r * u; c[b] += r * v; q.append(tuple(c))
    c = list(p); c[ax] += sg * t; flip = (sg < 0) != (ax == 1); o.shell_wound('bolts', q + [tuple(c)], {k.flat(TEAL, 3, False): [((i + 1) % 4, i, 4) if flip else (i, (i + 1) % 4, 4) for i in range(4)]})
def obx(o, part, lo, hi, uv, skip):
    """見えない面（skip：'x'・'X'〔−/＋〕、'y'・'Y'、'z'・'Z'）を省いた箱。"""
    lo, hi = tuple(min(a, b) for a, b in zip(lo, hi)), tuple(max(a, b) for a, b in zip(lo, hi)); pts, _ = k.box_pts(lo, hi)
    F_ = {'z': (3, 2, 1, 0), 'Z': (4, 5, 6, 7), 'y': (0, 1, 5, 4), 'X': (1, 2, 6, 5), 'Y': (2, 3, 7, 6), 'x': (3, 0, 4, 7)}; o.shell_wound(part, pts, {uv: [f for q, f in F_.items() if q not in skip]})
XZ = lambda z, x0, z0, w, h: lambda pts, ids, n: [(z[0] + max(0, min(w, (pts[i][0] - x0) * 64)), z[1] + max(0, min(h, (pts[i][2] - z0) * 64))) for i in ids]

# ================= 両方で使う物 =================
S1, SN = 17.90, 18.33                                                                                              # 翼の壁の先・親柱の芯（長さの向き）
L, WALK, ROAD = 19.2532, .016, -.116                                                                               # 橋の床の端（今と同じ）・歩道と車道の面
def abutment(st, co, seat, steel, near, S0):
    """橋台（川岸に食い込む厚い台、支承の座、胸壁、翼の壁）・石の高欄・親柱と銘板・伸縮の継ぎ目。seat：支承の座の高さ。S0：支承の芯。SF：橋台の前の面、SB：胸壁の前の面。"""
    SF, SB = S0 - .60, S0 + .62
    for s in (-1, 1):
        b = lambda o, p, x0, x1, y0, y1, z0, z1, uv=G: bx(o, p, (s * x0, y0, z0), (s * x1, y1, z1), uv)
        b(st, 'abutment', SF, 17.6, -6.50, 6.50, -4.4, seat - .26); b(co, 'seat', SF - .10, SB, -6.499, 6.499, seat - .26, seat); b(co, 'backwall', SB, SB + .40, -5.86, 5.86, seat - .02, -.137); b(co, 'approach', SB + .38, L, -5.70, 5.70, -.62, -.137)
        for t in (-1, 1):
            w = [(s * SF, -4.4), (s * S1, -4.4), (s * S1, -.03), (s * (SB - .10), -.03), (s * SF, seat + .30)]; w = w if s > 0 else w[::-1]; y0, y1 = sorted((t * 6.50, t * 6.92)); sweep(st, 'wing', [((0, y1, 0), (1, 0, 0), (0, 0, 1)), ((0, y0, 0), (1, 0, 0), (0, 0, 1))], w, G)     # t＝−y
            c = [(s * (SF - .05), seat + .25), (s * (SB - .10), -.045), (s * (S1 + .04), -.045), (s * (S1 + .04), .055), (s * (SB - .13), .055), (s * (SF - .05), seat + .36)]; c = c if s > 0 else c[::-1]; y0, y1 = sorted((t * 6.46, t * 6.97)); sweep(st, 'wing_cap', [((0, y1, 0), (1, 0, 0), (0, 0, 1)), ((0, y0, 0), (1, 0, 0), (0, 0, 1))], c, G)
            y0, y1 = sorted((t * 5.84, t * 6.50)); b(st, 'wing_fill', SB, S1, y0, y1, seat - .02, -.004)
            y0, y1 = sorted((t * 5.92, t * 6.30)); b(st, 'parapet', SB + .02, SN - .50, y0, y1, -.02, .93); y0, y1 = sorted((t * 5.86, t * 6.36)); b(st, 'parapet_cap', SB - .02, SN - .50, y0, y1, .93, 1.06)
            y = t * 5.99; k.stacked(st, 'newel', lambda z, it=iter([.60, .60, .52, .52, .60, .60, .50]): (lambda h: [(s * SN - h, y - h, z), (s * SN + h, y - h, z), (s * SN + h, y + h, z), (s * SN - h, y + h, z)])(next(it)), [-.75, .34, .40, 1.62, 1.72, 1.93, 2.016], [G] * 6)
            xf = s * (SN + .52); bx(steel, 'plate', (xf, y - .30, .72), (xf + s * .035, y + .30, 1.42), ZI); bx(steel, 'plate', (xf + s * .02, y - .25, .77), (xf + s * .050, y + .25, 1.37), k.flat(g3.IVORY, 2, False))
        for e, w in ((-.035, .07), (.055, .07)):                                                                    # 伸縮の継ぎ目：車道・縁石と歩道の、2本の鉄の帯
            for y0, y1, z in ((-3.5, -1.75, ROAD), (-1.75, 0, ROAD), (0, 1.75, ROAD), (1.75, 3.5, ROAD), (3.5, 5.70, WALK), (-5.70, -3.5, WALK)): x = s * (SB + e); near.shell_wound('joint', [(x - w / 2, y0, z + .006), (x + w / 2, y0, z + .006), (x + w / 2, y1, z + .006), (x - w / 2, y1, z + .006)], {ZI: [(0, 1, 2, 3)]})
def deck(co, near, slab_y, xs):
    """床版（上の面は、今の床の下）と、歩道の外の縁、排水の口。"""
    sweep(co, 'slab', alongx(xs), [(-slab_y, -.35), (slab_y, -.35), (slab_y, -.137), (-slab_y, -.137)], G)
    for t in (-1, 1):
        for i in range(-2, 3):
            x = i * 6.4 + 1.6; y = t * 3.30
            near.shell_wound('drain', [(x - .22, y - .14, ROAD + .003), (x + .22, y - .14, ROAD + .003), (x + .22, y + .14, ROAD + .003), (x - .22, y + .14, ROAD + .003)], {k.flat(IRON, 1, False): [(0, 1, 2, 3)]})
            for q in range(5): u = x - .18 + q * .09; near.shell_wound('drain', [(u - .018, y - .115, ROAD + .007), (u + .018, y - .115, ROAD + .007), (u + .018, y + .115, ROAD + .007), (u - .018, y + .115, ROAD + .007)], {k.flat(IRON, 3, False): [(0, 1, 2, 3)]})
def bearing(o, co, x, y, z0, z1, a=.27, b=.27):
    """支承：桁の下の板・本体・下の板と、コンクリートの座（z0：座の面、z1：桁の下）。"""
    h = z1 - z0; bx(co, 'bearing_seat', (x - a - .12, y - b - .12, z0 - .03), (x + a + .12, y + b + .12, z0 + h * .25), G); bx(o, 'bearing', (x - a - .04, y - b - .04, z0 + h * .22), (x + a + .04, y + b + .04, z0 + h * .42), ZI); obx(o, 'bearing', (x - a * .7, y - b * .7, z0 + h * .40), (x + a * .7, y + b * .7, z0 + h * .80), ZI, 'zZ'); bx(o, 'bearing', (x - a - .02, y - b - .02, z0 + h * .78), (x + a + .02, y + b + .02, z1 + .004), Z)

# ================= B1：下路式アーチ =================
st, nr, so, co = new('B1_Steel'), new('B1_Near'), new('B1_Stone'), new('B1_Conc'); S0 = 12.8; SB = S0 + .62; YA, P, RISE, ZC, GB, GT = 6.10, 3.2, 5.8, -.125, -.75, .50; END = S0 + .50; SEAT1 = GB - .28; HX = [(i + .5) * P for i in range(-3, 3)]; PX = 1.5 * P; PB = 4.64     # HX：吊り材、PX：門の形の枠の位置、PB：枠の下
rib = lambda s: RISE * (1 - (s / S0) ** 2) + ZC; th = lambda s: math.atan(2 * RISE * s / S0 ** 2)
CX = [(i + .5) * P for i in range(-4, 4)]; XS = [-END] + CX + [END]
# 補剛桁：箱形（ウェブ 0.50m、上下のフランジ 0.64m）。側面は、吊り材ごとの区間の絵（縦の線は、中の補剛材の位置。1つおきに、継ぎ目の添接板とボルト）
gw, gh = round(3.24 * 64), round((GT - GB - .10) * 64)
def gpx(x, y):
    b = plate(gw, gh)(x, y); q = x % 102
    if q == 0: return C4[1]
    if q == 1: return C4[3]
    return b
gz = g3.alloc(('girder',), gw, gh, gpx)
def guv(pts, ids, n): x0 = min(pts[i][0] for i in ids); return [(gz[0] + min(gw, (pts[i][0] - x0) * 64), gz[1] + min(gh, max(0, (pts[i][2] - GB - .05) * 64))) for i in ids]
sec = [(-.32, GB), (.32, GB), (.32, GB + .05), (.25, GB + .05), (.25, GT - .05), (.32, GT - .05), (.32, GT), (-.32, GT), (-.32, GT - .05), (-.25, GT - .05), (-.25, GB + .05), (-.32, GB + .05)]
sw, sh = 58, gh - 6; sz = g3.alloc(('splice',), sw, sh, bolts(plate(sw, sh), [(x, y) for x in (4, 13, 22, 33, 42, 51) for y in range(4, sh - 5, 9)]))
RX = [i * 1.6 for i in range(-7, 8)]; SE = S0 * math.sqrt(1 - (GT - .04 - ZC) / RISE); cut_ = lambda s, t: ((s, t * YA, GT - .04), (0, 1, 0), (1 / math.sin(th(s)), 0, 0))     # リブの足：桁の上の面のすぐ下で、水平に切る（足の太い板の中に隠れる）
rf = lambda t: [cut_(-SE, t)] + [((s, t * YA, rib(s)), (0, 1, 0), (math.sin(th(s)), 0, math.cos(th(s)))) for s in RX] + [cut_(SE, t)]
rsec = [(-.33, -.35), (.33, -.35), (.33, -.31), (.30, -.31), (.30, .31), (.33, .31), (.33, .35), (-.33, .35), (-.33, .31), (-.30, .31), (-.30, -.31), (-.33, -.31)]
K0 = 9.70; KN = [(9.75, GT - .07), (END - .02, GT - .07), (END - .02, .62), (12.60, .73), (10.55, 2.26), (10.08, 1.61)]; kw, kh = round((END - K0) * 64), round((2.28 - GT + .08) * 64)                     # 足の太い板（桁とリブを、がっちりつなぐ）
def on(a, b, m, d, e=.12):
    """辺 a→b から内へ d の所の、ボルトの並び。"""
    v = (b[0] - a[0], b[1] - a[1]); q = math.hypot(*v); u = (v[0] / q, v[1] / q); w = (-u[1], u[0]); c = max(2, int((q - 2 * e) / m) + 1); return [(a[0] + u[0] * (e + (q - 2 * e) * i / (c - 1)) + w[0] * d, a[1] + u[1] * (e + (q - 2 * e) * i / (c - 1)) + w[1] * d) for i in range(c)]
KB = on(KN[0], KN[1], .14, .10) + on(KN[0], KN[1], .14, .22) + on(KN[3], KN[4], .14, .09) + on(KN[4], KN[5], .15, .09)
kz = g3.alloc(('knuckle',), kw, kh, bolts(plate(kw, kh, 2, False), [(round((x - K0) * 64) - 1, round((z - GT + .08) * 64) - 1) for x, z in KB]))
def kuv(pts, ids, n): return [(kz[0] + max(0, min(kw, (abs(pts[i][0]) - K0) * 64)), kz[1] + max(0, min(kh, (pts[i][2] - GT + .08) * 64))) for i in ids]
hz = g3.alloc(('hplate',), 24, 32, bolts(plate(24, 32), [(x, y) for x in (4, 17) for y in (5, 14, 23)]))
def huv(z0, h, x0): return lambda pts, ids, n: [(hz[0] + max(0, min(24, (pts[i][0] - x0) * 64)), hz[1] + (pts[i][2] - z0) / h * 32) for i in ids] if abs(n[1]) > .9 else Z(pts, ids, n)
bz = g3.alloc(('rsplice',), 44, 40, bolts(plate(44, 40), [(x, y) for x in (4, 13, 28, 37) for y in (5, 13, 23, 31)]))
for t in (-1, 1):
    sweep(st, 'girder', alongx(XS, t * YA), sec, {3: guv, 9: guv, -1: Z}); sweep(st, 'rib', rf(t), rsec, Z)
    for s in (-1, 1):
        w = [(s * x, z) for x, z in KN]; w = w if s > 0 else w[::-1]; fr = [((0, t * YA + .345, 0), (1, 0, 0), (0, 0, 1)), ((0, t * YA - .345, 0), (1, 0, 0), (0, 0, 1))]; sweep(st, 'knuckle', fr, w, Z, kuv)
        bearing(st, co, s * S0, t * YA, SEAT1, GB, .30, .24)
        for x in (3.2, 6.4):                                                                                 # リブの継ぎ目の添接板（箱の外を巻く）
            a, c = s * x, th(s * x); d = (math.cos(c), 0, -math.sin(c)); u = (math.sin(c), 0, math.cos(c)); p = (a, t * YA, rib(a)); z_ = lambda pts, ids, n, d=d, u=u, p=p: [(bz[0] + 22 + max(-22, min(22, k.vdot(k.vsub(pts[i], p), d) * 64)), bz[1] + 20 + max(-20, min(20, k.vdot(k.vsub(pts[i], p), u) * 64 * .9))) for i in ids] if abs(n[1]) > .9 else Z(pts, ids, n)
            sweep(st, 'rib_splice', [(k.vadd(p, k.vmul(d, q)), (0, 1, 0), u) for q in (-.34, .34)], [(-.35, -.37), (.35, -.37), (.35, .37), (-.35, .37)], z_)
    for x in HX:
        zt = rib(x) - .35 / math.cos(th(x)); z0 = GT; portal = abs(abs(x) - PX) < .01
        if portal: bx(st, 'portal_post', (x - .17, t * YA - .19, z0 - .02), (x + .17, t * YA + .19, zt + .12), Z)
        else: sweep(st, 'hanger', alongz([z0 - .02, zt + .12], x, t * YA), [(-.10, -.11), (.10, -.11), (.10, -.085), (.012, -.085), (.012, .085), (.10, .085), (.10, .11), (-.10, .11), (-.10, .085), (-.012, .085), (-.012, -.085), (-.10, -.085)], Z, False)
        if abs(x) < 12: hh = .46; q = .215 if portal else .135; [bx(st, 'hanger_plate', (x - .1875, t * YA - q, a), (x + .1875, t * YA + q, a + hh), huv(a, hh, x - .1875)) for a in (z0 - .01, zt - .40)]
        else: bx(st, 'hanger_plate', (x - .15, t * YA - .135, zt - .30), (x + .15, t * YA + .135, zt + .06), Z)
    for x in (-9.0, -3.2, 3.2, 9.0):                                                                              # 桁の継ぎ目の添接板（外と内）
        for q in (-1, 1): y = t * YA + q * .25; bx(st, 'girder_splice', (x - sw / 128, y - .02, GB + .10), (x + sw / 128, y + .02, GB + .10 + sh / 64), (lambda x_: lambda pts, ids, n: XZ(sz, x_ - sw / 128, GB + .10, sw, sh)(pts, ids, n) if abs(n[1]) > .9 else Z(pts, ids, n))(x))
    # 手すり（桁の上の、内の側）：上の管・中の管・柱
    y = t * 5.885; XR = [-9.72, -8.0, -4.8, -1.6, 1.6, 4.8, 8.0, 9.72]
    for z, a, c in ((1.09, .05, .035), (.80, .028, .025)): sweep(st, 'handrail', alongx(XR, y, z), [(-a, -c), (a, -c), (a, c), (-a, c)], Z)
    for i in range(13): x = -9.6 + 1.6 * i; obx(st, 'rail_post', (x - .03, y - .035, GT - .01), (x + .03, y + .035, 1.08), Z, 'zZ'); i % 2 == 0 and obx(nr, 'rail_foot', (x - .07, y - .075, GT), (x + .07, y + .075, GT + .022), Z, 'z')
    sweep(co, 'edge', alongx([-L, -12.8, -6.4, 0, 6.4, 12.8, L], t * 5.80), [(-.10, -.36), (.10, -.36), (.10, .012), (-.10, .012)], G)       # 歩道の外の縁（桁との間）
# 門の形の枠（橋門構）と、上の横つなぎ・ななめの材
for s in (-1, 1):
    x = s * PX; sweep(st, 'portal_beam', alongy([-5.82, 0, 5.82], x), swap(I(.36, PB, PB + .52, .05, .20)), Z, False)
    for t in (-1, 1):
        kn = [(t * 5.93, PB - .95), (t * 5.93, PB - .67), (t * 5.02, PB + .02), (t * 4.68, PB + .02)]; sweep(st, 'portal_knee', [((x - .09, 0, 0), (0, 1, 0), (0, 0, 1)), ((x + .09, 0, 0), (0, 1, 0), (0, 0, 1))], kn if t > 0 else kn[::-1], Z)
        for q in (-1, 1): [bolt(nr, (x + q * .10, t * yy, zz), 0, q) for yy in (5.45, 5.62) for zz in (PB + .13, PB + .26, PB + .39)]
for x in (-P / 2, P / 2): sweep(st, 'strut', alongy([-5.82, 0, 5.82], x, rib(x)), [(-.17, -.15), (.17, -.15), (.17, .15), (-.17, .15)], Z, False)
for a, b in ((-1.5, -.5), (-.5, .5), (.5, 1.5)):
    xa, xb = a * P, b * P; xm, zm = (xa + xb) / 2, (rib(xa) + rib(xb)) / 2
    for x, z in ((xa, rib(xa)), (xb, rib(xb))):
        for t in (-1, 1): e = .10 if x == xa else -.10; stick(st, 'lateral', (x + e, t * 5.80, z), (xm, 0, zm), .13, .15, Z)
    bx(st, 'lateral_plate', (xm - .24, -.24, zm - .05 - .05), (xm + .24, .24, zm + .10), Z)
# 床の下：横桁（吊り材ごとと、両端）と、縦桁 4本
for x in CX + [-S0 + .02, S0 - .02]: e = abs(x) > 12; sweep(st, 'crossbeam', alongy([-5.86, 0, 5.86], x), swap(I(.32 if not e else .40, -.945 if not e else -.90, -.345, .035, .03 if not e else .20)), Z, False)
for y in (-4.35, -1.45, 1.45, 4.35): sweep(st, 'stringer', alongx([-12.7, -6.4, 0, 6.4, 12.7], y), I(.20, -.72, -.345, .03, .024), Z, False)
# 近くだけの細部：吊り材の足と頭・足の太い板・桁の継ぎ目のボルト
for t in (-1, 1):
    for x in HX:
        if abs(x) > 12: continue
        zt = rib(x) - .35 / math.cos(th(x)); q = .215 if abs(abs(x) - PX) < .01 else .135
        for sg in (-1, 1): [bolt(nr, (x + dx, t * YA + sg * q, z), 1, sg) for dx in (-.10, .10) for z in (GT + .10, GT + .33)]
    for s in (-1, 1):
        for sg in (-1, 1): [bolt(nr, (s * xx, t * YA + sg * .345, zz), 1, sg, .028, .022) for xx, zz in on(KN[0], KN[1], .36, .10) + on(KN[3], KN[4], .36, .09)]
XD = [-SB] + CX + [SB]; deck(co, nr, 5.72, XD); abutment(so, co, SEAT1, st, nr, S0)
info['B1'] = dict(span=2 * S0, rise=RISE, rise_ratio=2 * S0 / RISE, rib=[.60, .70], girder=[.50, GT - GB], girder_ratio=2 * S0 / (GT - GB), hangers=dict(size=[.20, .22], pitch=P, per_side=len(HX)), portal_under=PB - ROAD, crossbeam=.60, stringer=.375, under=GB, slab_under=-.35, seat=SEAT1, top=rib(0) + .35)

# ================= B2：桁橋 =================
st, nr, so, co = new('B2_Steel'), new('B2_Near'), new('B2_Stone'), new('B2_Conc'); S0 = 12.8; SB = S0 + .62; END = S0 + .50; GY = (-4.35, -1.45, 1.45, 4.35); T2, B2 = -.345, -1.06; SEAT2 = B2 - .15; TF = .04; CAP = SEAT2
pw, ph = round(4.80 * 64), round((T2 - B2 - 2 * TF) * 64); pz = g3.alloc(('web2',), pw, ph, lambda x, y: C4[1] if x % 137 == 0 else C4[3] if x % 137 == 1 else plate(pw, ph)(x, y)); XG = [-END, -S0 * 2 / 3, -S0 / 3, 0, S0 / 3, S0 * 2 / 3, END]
def wuv(pts, ids, n): x0 = min(pts[i][0] for i in ids); return [(pz[0] + min(pw, (pts[i][0] - x0) * 64), pz[1] + min(ph, max(0, (pts[i][2] - B2 - TF) * 64))) for i in ids]
tw2, th2 = 58, ph - 8; tz = g3.alloc(('splice2',), tw2, th2, bolts(plate(tw2, th2), [(x, y) for x in (4, 13, 22, 33, 42, 51) for y in range(4, th2 - 5, 9)]))
for y in GY:
    outer = abs(y) > 3; sweep(st, 'girder', alongx(XG, y), I(.42, B2, T2, TF, .05, .36), {3: wuv, 9: wuv, -1: Z})
    for i in range(13):                                                                                            # 縦の補剛材（2.13m ごと。外の桁は両面、内の桁は支点だけ）
        x = -S0 + S0 / 6 * i; sup = i in (0, 6, 12)
        for q in (-1, 1):
            if outer or sup: a, b = y + q * .02, y + q * (.17 if sup else .145); obx(st, 'stiffener', (x - (.018 if sup else .010), a, B2 + TF - .005), (x + (.018 if sup else .010), b, T2 - TF + .005), Z, 'zZ' + ('y' if q > 0 else 'Y'))
    for x in (-S0 * .75, -S0 * 5 / 12, S0 * 5 / 12, S0 * .75):
        for q in (-1, 1):
            if outer and q * y > 0: bx(st, 'girder_splice', (x - tw2 / 128, y + q * .02, B2 + TF + .06), (x + tw2 / 128, y + q * .045, B2 + TF + .06 + th2 / 64), (lambda x_: lambda pts, ids, n: XZ(tz, x_ - tw2 / 128, B2 + TF + .06, tw2, th2)(pts, ids, n) if abs(n[1]) > .9 else Z(pts, ids, n))(x)); [bolt(nr, (x + dx, y + q * .045, B2 + TF + .06 + dz), 1, q) for dx in (-.36, -.09, .09, .36) for dz in (.09, .27, .45)]
    for s in (-1, 1): bearing(st, co, s * S0, y, SEAT2, B2, .24, .20)
    bearing(st, co, 0, y, CAP, B2, .26, .22)
for s in (-1, 1):                                                                                                  # 座の両端の、低い石の壁（土手の草を、座へ入れない）
    for t in (-1, 1): bx(so, 'seat_cheek', (s * (S0 - .62), t * 5.15, SEAT2 - .30), (s * (SB + .02), t * 6.52, -.66), G)
for i in range(7):                                                                                                 # 横桁（上下の材と、ななめの材）
    x = -S0 + S0 / 3 * i
    for a, b in zip(GY, GY[1:]):
        for z in (T2 - .12, B2 + .13): obx(st, 'crossframe', (x - .045, a, z - .045), (x + .045, b, z + .045), Z, 'yY')
        for z0, z1, dx in ((T2 - .14, B2 + .15, -.03), (B2 + .15, T2 - .14, .03)): stick(st, 'crossframe', (x + dx, a + .04, z0), (x + dx, b - .04, z1), .05, .08, Z)
XK = [-SB + .02] + XG[1:-1] + [SB - .02]
for t in (-1, 1):
    sweep(co, 'kerb', alongx(XK, t * 5.95), [(-.25, -.36), (.25, -.36), (.25, .20), (.21, .26), (-.21, .26), (-.25, .20)], G)          # 地覆（歩道の外の縁）
    [bx(co, 'edge', (s * (SB - .01), t * 5.70, -.36), (s * L, t * 5.86, .012), G) for s in (-1, 1)]
    y = t * 5.96; sweep(st, 'handrail', alongx(XK, y, 1.145), [(-.075, -.035), (.075, -.035), (.075, .015), (.045, .035), (-.045, .035), (-.075, .015)], Z)
    for i in range(10): x = -SB + .08 + 2 * (SB - .08) * i / 9; obx(st, 'rail_post', (x - .055, y - .06, .25), (x + .055, y + .06, 1.13), Z, 'zZ'); obx(nr, 'rail_foot', (x - .10, y - .10, .255), (x + .10, y + .10, .285), Z, 'z')
    for x in (-10.0, -5.0, 5.0, 10.0): obx(nr, 'scupper', (x - .05, t * 5.28 - .05, -.62), (x + .05, t * 5.28 + .05, -.34), ZI, 'Z')
# 橋脚：小判形の柱・張り出しの梁・水切り（川の流れの向き＝横の向きに長い）
def oval(hx_, hy, n=6): return [(hx_ * math.cos(a), sg * (hy - hx_) + hx_ * math.sin(a)) for sg, a0 in ((1, 0), (-1, math.pi)) for a in [a0 + math.pi * i / n for i in range(n + 1)]]
col = oval(.62, 3.55); k.stacked(co, 'pier', lambda z: [(x, y, z) for x, y in col], [-4.8, CAP - .52], [G])
capr = [(-5.35, CAP - .30), (-3.45, CAP - .62), (3.45, CAP - .62), (5.35, CAP - .30), (5.35, CAP), (-5.35, CAP)]; sweep(co, 'pier_cap', [((-.78, 0, 0), (0, 1, 0), (0, 0, 1)), ((.78, 0, 0), (0, 1, 0), (0, 0, 1))], capr, G)
cut = [(0, -6.0), (.86, -4.55), (.86, 4.55), (0, 6.0), (-.86, 4.55), (-.86, -4.55)]; k.stacked(so, 'cutwater', lambda z, it=iter([1, 1, .93]): (lambda q: [(x * q, y * q, z) for x, y in cut])(next(it)), [-4.8, -2.80, -2.70], [G, G])
deck(co, nr, 5.72, [-SB] + XG[1:-1] + [SB]); abutment(so, co, SEAT2, st, nr, S0)
info['B2'] = dict(spans=[S0, S0], girders=len(GY), girder=[.42, T2 - B2], girder_ratio=S0 / (T2 - B2), under=B2, seat=SEAT2, pier=[1.24, 7.1], cap=[1.56, 10.7], cutwater=[1.72, 12.0], stiffener_pitch=S0 / 6, crossframe_pitch=S0 / 3, depth_from_slab=-.345 - B2)

def joined(key):
    """部材のつながり：立体ごとに、ほかの立体と面が交わる（または 1mm 以内で触れる）かを調べ、橋台・橋脚からたどって、届かない立体（浮き）を数える。近くだけの細部は、いちばん近い面までの距離。"""
    from mathutils.bvhtree import BVHTree; from mathutils import Vector
    sh = []
    for o in objs:
        if not o.name.startswith(key) or o.name.endswith('Near'): continue
        par = list(range(len(o.V)))
        def f(a):
            while par[a] != a: par[a] = par[par[a]]; a = par[a]
            return a
        for t, _, _, _ in o.F: par[f(t[1])] = f(t[0]); par[f(t[2])] = f(t[0])
        by = {}
        for t, _, _, part in o.F: by.setdefault(f(t[0]), [part, []])[1].append(t)
        for part, ts in by.values(): ids = sorted({i for t in ts for i in t}); m = {a: b for b, a in enumerate(ids)}; vs = [Vector(o.V[i]) for i in ids]; sh.append((part, BVHTree.FromPolygons(vs, [[m[i] for i in t] for t in ts], epsilon=.001), [min(v[a] for v in vs) - .002 for a in range(3)], [max(v[a] for v in vs) + .002 for a in range(3)]))
    seen = {i for i, q in enumerate(sh) if q[0] in ('abutment', 'pier', 'cutwater')}; todo = list(seen)
    while todo:
        a = todo.pop()
        for b in range(len(sh)):
            if b not in seen and all(sh[a][2][x] <= sh[b][3][x] and sh[b][2][x] <= sh[a][3][x] for x in range(3)) and sh[a][1].overlap(sh[b][1]): seen.add(b); todo.append(b)
    loose = Counter(sh[i][0] for i in range(len(sh)) if i not in seen); near = next(o for o in objs if o.name == key + '_Near'); far = Counter()
    base = {}
    for t, _, _, part in near.F:
        if part in ('bolts', 'rail_foot', 'scupper'): c = sum((Vector(near.V[i]) for i in t), Vector()) / 3; base.setdefault((part, t[0] if part != 'bolts' else min(t)), []).append(min(q[1].find_nearest(c, .3)[3] or 9 for q in sh))
    return dict(shells=len(sh), loose=dict(loose), near_max_gap={p_: round(max(min(v) for (q, _), v in base.items() if q == p_), 4) for p_ in sorted({q for q, _ in base})})
from collections import Counter
if k.INSIDE: info['joined'] = {q: joined(q) for q in ('B1', 'B2')}; print('joined', json.dumps(info['joined']))
meta, atlas = k.export(OUT, objs, 'road_bridge.mtl', 'RoadBridge4_Atlas.png', ('B1_Near', 'B2_Near', 'B1_Steel', 'B2_Steel'))
(OUT / 'counts_bridge4.json').write_text(json.dumps(dict(blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta, atlas=dict(atlas, rows=g3.cur[0], zones=len(g3.zones)), info=info), indent=1, sort_keys=True) + '\n', encoding='ascii', newline='\n')
for o in objs: m = meta[o.name]; print(o.name, m['triangles'], m['triangles_by_part'], m['min_east_north_up'], m['max_east_north_up'])
print('rows', g3.cur[0], 'of', k.AH, 'colours', atlas['colours'], json.dumps(info))
