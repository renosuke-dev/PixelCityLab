# 2026-12-24 PixelCityLab（指示：Phase 2 森の入口を作り直す）：Claude Code が書いた。架空の、町の森の入口と山道の「原型」。実在の門・施設の形は写していない。鳥居の形にしない。
# 文字・数字・ロゴ・さび・塗りのはがれ・しみは、描かない。金具は、黒い鉄。1m＝64ドット。絵の元は、Codex の原案（樹皮・自然石。描き込み その4 と同じ）。
#   山道：TrailStepA〜C（丸太の段鼻と杭）、TrailBar（水切りの丸太）、TrailRail（階段の片側の手すり）、TrailStone1〜4、TrailRoot1〜3
#   入口：EntryN1（丸太の親柱・自然石の袖の壁・ランタン形の灯り。EntryN1_Glass は光る板）、EntryN2（人の大きさの木の門と、丸太の低い柵）、EntryN3（短い親柱・低い石積み・道しるべ・ベンチ・泥落としの石）
#   2026-12-24（森の入口 その2）：門は N1 に決まった。EntryN2・EntryN3 の obj は、町で使わないので Unity から消した（絵の並びが変わらないように、作る行は残す。書き出したら、この2つは取り込まない）
# 軸：（外〔南〕の向き, 東, 上。m）。入口と手すりの原点は、階段の中心の線が、駐車場の舗装を出る所（舗装の面）。階段の数字は、Unity の SeasideTrail と同じ。
#   blender --background --factory-startup --python-exit-code 1 --python forest_entry.py -- --fields <make_textures4.py が作る npz> --out <新しいフォルダ>
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
from forest_kit import *
import forest_kit as fk
S0, RISE, TREAD, NSTEP, HALF = .70, .178, .36, 17, 1.15                      # 階段：始めの段鼻まで、蹴上げ、踏み面、段の数、丸太の見える半分の長さ（SeasideTrail と同じ）
def ground(x, y=0):
    """入口のまわりの地面（舗装の面から m。x は南が正）：駐車場の北の縁からの距離で決まる（Unity の地形を測った値）。"""
    t = [(0, -.05), (.18, 0), (1.82, .64), (3.82, 1.94), (5.82, 2.94), (7.82, 3.24)]; d = max(0, -x)
    for (a, p), (b, q) in zip(t, t[1:]):
        if a <= d <= b: return p + (q - p) * (d - a) / (b - a)
    return 3.3

# ================= 山道 =================
for n, r, rt in (('A', .100, .2), ('B', .106, .9), ('C', .096, 1.5)):                                       # 段鼻：原点は、段の先の、踏み面の高さ
    g = new('TrailStep' + n); log(g, 'log', (-r, -HALF - .03, -r), (-r, HALF + .03, -r), r, r - .006, 9, rot=rt)
    for y in (-.72 + .05 * r * 9, .76): log(g, 'stake', (.034, y, -.34), (.034, y, -.045), .036, .032, 5, rot=rt, bark=False, pal=W3)
g = new('TrailBar'); log(g, 'log', (0, -1.12, -.025), (0, 1.12, -.03), .070, .064, 7, rot=.4)
for y in (-.92, .95): log(g, 'stake', (.10, y, -.25), (.10, y, .03), .030, .028, 5, bark=False, pal=W3)
line = lambda s: (s - S0) / TREAD * RISE + RISE                                                              # 段の先をつないだ線の高さ
g = new('TrailRail'); YR = HALF + .13; posts = [.92, 2.36, 3.80, 5.24, 6.68]
for i, s in enumerate(posts): zt = min(line(s), RISE * NSTEP); log(g, 'post', (-s, YR, zt - .62), (-s, YR, zt + .97), .060, .054, 7, rot=.3 * i)
for h, r in ((.86, .047), (.46, .040)): log(g, 'rail', (-.62, YR - .015, line(.62) + h), (-6.98, YR - .015, line(6.98) + h), r, r - .003, 7, rot=.5, bark=False, pal=W2)
for i, (r, h) in enumerate(((.13, .10), (.18, .13), (.23, .17), (.30, .24))): g = new(f'TrailStone{i + 1}'); boulder(g, 'stone', 0, 0, 0, r, h, 5 + 3 * i, 6 if i < 2 else 7)
ROOTS = ([(0, 0, -.06), (.10, .32, .035), (.02, .72, .028), (.12, 1.08, .008), (.08, 1.40, -.05)], [(0, 0, -.06), (-.08, .28, .040), (.05, .60, .022), (.02, .92, -.04)], [(0, 0, -.05), (.12, .36, .030), (.32, .70, .012), (.40, 1.02, -.04)])
for i, P in enumerate(ROOTS):                                                                                # 木の根：外（森の側）から道へ。原点は、森の側の端
    g = new(f'TrailRoot{i + 1}'); n = len(P) - 1; R = lambda j: .062 * (1 - j / (n + .6))
    for j in range(n): log(g, 'root', P[j], P[j + 1], R(j), R(j + 1), 6, rot=.5)
    a = P[1]; log(g, 'root', a, (a[0] - .26, a[1] + .26, -.03), .034, .020, 5)

# ================= 道具 =================
def chamfer_post(o, part, cx, cy, h, z0, z1, pal=W1, c=.045, cap=.07, seed=0):
    """角を落とした太い柱：四つの面の木目と、角の面。頭は、低い四角すい（水が切れる形）。"""
    ring = lambda q, z: [(cx + a * q, cy + b * q, z) for a, b in ((h, -h + c), (h, h - c), (h - c, h), (-h + c, h), (-h, h - c), (-h, -h + c), (-h + c, -h), (h - c, -h))]
    zs = [(z0, 1.), (z1, 1.), (z1 + cap, .30)]; pts = [p for z, q in zs for p in ring(q, z)]; w, hh, cw = round(2 * (h - c) * 64), round((z1 - z0) * 64), 4; fs = []
    ends = pack(('ring', id(pal), 2 * w // 2 + 8, 0), w + 8, w + 8, rings(pal, w + 8, w + 8, 3)); fl = lambda p: (ends[0] + (p[0] - cx + h) / (2 * h) * (w + 8), ends[1] + (p[1] - cy + h) / (2 * h) * (w + 8))
    for j in range(8):
        q = (j + 1) % 8; main = j % 2 == 0; ww = w if main else cw; z = pack((id(pal), 'cp', ww, hh, (j // 2 + seed) % 3 if main else 0), ww, hh, grain(pal, ww, hh, True, 1 + (j // 2 + seed) % 3) if main else (lambda x, y: pal[3 if (y // 23) % 5 else 2]))
        fs.append(((j, q, 8 + q, 8 + j), [(z[0], z[1]), (z[0] + ww, z[1]), (z[0] + ww, z[1] + hh), (z[0], z[1] + hh)])); fs.append(((8 + j, 8 + q, 16 + q, 16 + j), [fl(pts[i]) for i in (8 + j, 8 + q, 16 + q, 16 + j)]))
    fs.append((tuple(range(16, 24)), [fl(pts[i]) for i in range(16, 24)])); fs.append((tuple(range(8))[::-1], [fl(pts[i]) for i in range(8)][::-1])); mesh(o, part, pts, fs)
def lantern(o, gl, x, y, z, k_=1.0):
    """ランタン形の灯り（黒い鉄のわくと、光る板）。z：下の台の高さ。"""
    q = lambda v: v * k_; bx(o, 'lamp', (x - q(.13), y - q(.13), z), (x + q(.13), y + q(.13), z + q(.035)), Z); g3.taper_on(o, 'lamp', x, y, [(z + q(.335), q(.15)), (z + q(.36), q(.15)), (z + q(.46), q(.05)), (z + q(.51), q(.03))], Z)
    for a in (-1, 1):
        for b in (-1, 1): bx(o, 'lamp', (x + min(a * q(.095), a * q(.118)), y + min(b * q(.095), b * q(.118)), z + q(.03)), (x + max(a * q(.095), a * q(.118)), y + max(b * q(.095), b * q(.118)), z + q(.34)), Z)
    s = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    for i in range(4): (a, b), (c, d) = s[i], s[(i + 1) % 4]; w = q(.102); gl.shell_wound('glass', [(x + a * w, y + b * w, z + q(.035)), (x + c * w, y + d * w, z + q(.035)), (x + c * w, y + d * w, z + q(.336)), (x + a * w, y + b * w, z + q(.336))], {k.flat(g3.IVORY, 3, False): [(0, 1, 2, 3)]})
def wall(o, part, y0, y1, x0, x1, h, key, seed, u0=0):
    """自然石を積んだ低い壁（y0〜y1。前の面が x1、後ろの面が x0）と、上の平たい石の列。"""
    a, b = min(y0, y1), max(y0, y1); m = (a + b) / 2; rnd = random.Random(seed); ring = [(x0, a), (x1 - .02, a), (x1 + .02, m), (x1 - .01, b), (x0, b), (x0 - .02, m)]
    stones(o, part, ring, [(-.42, 1.0), (h, .985)], key, u0); y = a - .03; i = 0
    while y < b - .05:
        w = min(b + .03 - y, rnd.uniform(.42, .66)); w = b + .03 - y if b + .03 - y - w < .30 else w; t = rnd.uniform(.085, .125); c = ((x0 + x1) / 2, y + w / 2); hx_, hy_ = (x1 - x0) / 2 + .035, w / 2 - .012; j = [rnd.uniform(-.025, .025) for _ in range(8)]
        r4 = [(c[0] - hx_ + j[0], c[1] - hy_), (c[0] + hx_ + j[1], c[1] - hy_ + .02), (c[0] + hx_ + j[2], c[1] + hy_ - .02), (c[0] - hx_ + j[3], c[1] + hy_)]; stones(o, 'cap', r4, [(h - .02, 1.0), (h + t * .7, 1.0), (h + t, .90)], ('cp', key, i % 4, round(w * 64)), 3 * i); y += w; i += 1

# ================= N1：階段の上り口を、門にする（丸太の親柱と、自然石の袖の壁） =================
g = new('EntryN1'); gl = new('EntryN1_Glass'); YP, XP, RP = 1.42, -.30, .20; HP = 1.40
for s in (-1, 1):
    log(g, 'newel', (XP, s * YP, -.45), (XP, s * YP, HP), RP + .01, RP - .005, 12, rot=.26 + s * .2); ringband(g, 'band', (XP, s * YP, HP - .13), (0, 0, 1), RP + .010, .032, 12, .26 + s * .2); ringband(g, 'band', (XP, s * YP, .20), (0, 0, 1), RP + .018, .032, 12, .26 + s * .2)
    lantern(g, gl, XP, s * YP, HP)
    wall(g, 'wall', s * 1.66, s * 3.10, -.60, -.16, .74, 'n1a%d' % s, 11 + s, 3); wall(g, 'wall', s * 3.12, s * 4.40, -.60, -.16, .50, 'n1b%d' % s, 21 + s, 9)
    boulder(g, 'rocks', -.20, s * 4.60, ground(-.2) - .02, .20, .20, 40 + s); boulder(g, 'rocks', -.42, s * 4.86, ground(-.42) - .02, .14, .12, 44 + s)
fk.info['N1'] = dict(clear=2 * (YP - RP - .018), newel_d=2 * RP, newel_h=HP, wall=[2.76, .74, .50], lamp_top=HP + .51)

# ================= N2：人の大きさの、簡素な木の門 =================
g = new('EntryN2'); PH = .14; YP = 1.42; XP = -.30; BZ = (2.56, 2.78)
for s in (-1, 1):
    y = s * YP; chamfer_post(g, 'post', XP, y, PH, -.55, 2.80, seed=1 + s)
    ring = [(XP - .30, y - .20), (XP - .20, y - .29), (XP + .21, y - .30), (XP + .31, y - .19), (XP + .30, y + .20), (XP + .19, y + .30), (XP - .21, y + .29), (XP - .31, y + .20)]; stones(g, 'foot', ring, [(-.45, 1.0), (.26, .97), (.40, .80)], 'n2f%d' % s, 4)
    for zz in (BZ[0] + .05, BZ[1] - .05): bolt(g, XP + PH + .001, y, zz, 1, 0, .020, .018) if False else bx(g, 'bolts', (XP + PH, y - .02, zz - .02), (XP + PH + .018, y + .02, zz + .02), Z)
    yi = s * (YP - PH + .01); strut(g, 'brace', [(XP - .05, yi, 2.14), (XP - .05, yi, 2.29), (XP - .05, yi - s * .30, BZ[0] + .01), (XP - .05, yi - s * .43, BZ[0] + .01)], (.10, 0, 0), W1, 1)
    # 丸太の低い柵：斜面の裾に沿って 3.5m（駐車場の縁と平行）
    for i in range(4):
        yy = s * (1.86 + 1.14 * i); gz = ground(-.36); log(g, 'fence_post', (-.36, yy, gz - .45), (-.36, yy, .80), .070, .064, 8, rot=.3 * i, bark=True)
    for zz, r in ((.62, .050), (.30, .045)): log(g, 'fence_rail', (-.36 + .05, s * 1.72, zz), (-.36 + .05, s * 5.42, zz + .01), r, r - .004, 7, rot=.4, bark=False, pal=W3)
timber(g, 'beam', (XP - .09, -YP + PH - .01, BZ[0]), (XP + .09, YP - PH + .01, BZ[1]), W1, 1)
SW_, SZ = .56, (2.31, 2.49); timber(g, 'sign', (XP - .025, -SW_, SZ[0]), (XP + .025, SW_, SZ[1]), W2, 6)
for y in (-.40, .40):                                                                                       # 鎖（たがいちがいの輪を、小さい角材で）
    bx(g, 'chain', (XP - .008, y - .020, 2.485), (XP + .008, y + .020, 2.530), Z); bx(g, 'chain', (XP - .020, y - .008, 2.520), (XP + .020, y + .008, 2.565), Z)
fk.info['N2'] = dict(clear=2 * (YP - PH), clear_foot=2 * (YP - .30), post=2 * PH, post_h=2.87, beam_under=BZ[0], sign_under=SZ[0], fence=3.70)

# ================= N3：門をやめて、入口の広場にする =================
g = new('EntryN3'); XP = -.32; YP = 1.38
for s in (-1, 1):
    log(g, 'newel', (XP, s * YP, -.45), (XP, s * YP, .90), .130, .124, 10, rot=.3 + s * .2); ringband(g, 'band', (XP, s * YP, .80), (0, 0, 1), .138, .026, 10, .3 + s * .2)
    wall(g, 'wall', s * 1.60, s * 3.30, -.56, -.18, .36, 'n3%d' % s, 31 + s, 5); boulder(g, 'rocks', -.24, s * 3.52, ground(-.24) - .02, .19, .17, 50 + s); boulder(g, 'rocks', -.40, s * 3.80, ground(-.4) - .02, .14, .11, 54 + s)
bxx = .62                                                                                                    # 丸太のベンチ（半割りの丸太と、短い丸太の脚 2つ）
BY = 1.25                                                                                                    # ベンチの始まり（道の縁のすぐ外。区画の白線〔2.98m〕の手前まで）
for y in (BY + .35, BY + 1.35): log(g, 'bench_leg', (bxx, y, -.02), (bxx, y, .30), .135, .130, 9, rot=.4)
N = 8; ring = [(bxx + .19 * math.cos(math.pi + math.pi * j / (N - 1)), BY, .42 + .15 * math.sin(math.pi + math.pi * j / (N - 1)) * 1.0) for j in range(N)]
def bench_uv(pts, ids, n):
    top = n[2] > .9; w, h = round(1.7 * 64), 24
    if abs(n[1]) > .9: t = pack(('bend',), 26, 14, rings(W2, 26, 14, 5)); return [(t[0] + (pts[i][0] - bxx + .19) / .38 * 26, t[1] + (pts[i][2] - .27) / .15 * 14) for i in ids]
    if top: z = pack(('btop',), w, h, grain(W2, w, h, False, 4)); return [(z[0] + (pts[i][1] - BY) * 64, z[1] + (pts[i][0] - bxx + .19) / .38 * h) for i in ids]
    z = pack(('bbark',), w, 40, lambda x, y: BP[int(BARK[x % 56, y % 56])]); a = [math.atan2(.42 - pts[i][2], pts[i][0] - bxx) / math.pi * 40 for i in ids]; return [(z[0] + (pts[i][1] - BY) * 64, z[1] + max(0, min(40, q))) for i, q in zip(ids, a)]
k.prism(g, 'bench', ring, (0, 1.7, 0), bench_uv)
sx, sy = .10, -2.35                                                                                          # 小さい道しるべ：角材 1本と、先のとがった無地の板 2枚
chamfer_post(g, 'signpost', sx, sy, .055, -.02, 1.36, W1, .016, .04, 2)
for z0, d, L in ((1.06, 1, .62), (.80, -1, .54)):
    y0 = sy - d * .12; pr = [(sx + .055, y0, z0), (sx + .055, y0 + d * L, z0), (sx + .055, y0 + d * (L + .10), z0 + .085), (sx + .055, y0 + d * L, z0 + .17), (sx + .055, y0, z0 + .17)]
    def arrow_uv(pts, ids, n, y0=y0, z0=z0, d=d, L=L): w, h = round((L + .1) * 64), 11; z = pack(('arrow', w), w, h, grain(W2, w, h, False, 2)); return [(z[0] + max(0, min(w, abs(pts[i][1] - y0) * 64)), z[1] + max(0, min(h, (pts[i][2] - z0) * 64))) for i in ids]
    k.prism(g, 'arrow', pr, (.032, 0, 0), arrow_uv)
r = [(.42, -2.00), (.78, -2.02), (.84, -1.70), (.80, -1.34), (.44, -1.32), (.38, -1.66)]; stones(g, 'boot_stone', r, [(-.02, 1.0), (.07, 1.0), (.095, .94)], 'boot', 2)   # 泥落としの石：平たい石と、黒い鉄の低い棒
for y in (-1.88, -1.46): bx(g, 'scraper', (.60, y - .014, .08), (.63, y + .014, .25), Z)
bx(g, 'scraper', (.608, -1.90, .235), (.622, -1.44, .262), Z)
fk.info['N3'] = dict(clear=2 * (YP - .138), newel_h=.90, newel_d=.26, wall=[1.70, .36], bench=[1.7, .42], signpost_h=1.40)

meta, atlas = k.export(fk.OUT, fk.objs, 'forest_entry.mtl', 'ForestEntry_Atlas.png', ('EntryN1_Glass',))
(fk.OUT / 'counts_forest_entry.json').write_text(json.dumps(dict(blender=k.bpy.app.version_string if k.INSIDE else 'python only', objects=meta, atlas=dict(atlas, rows=g3.cur[0], zones=len(g3.zones)), info=fk.info, stair=dict(s0=S0, rise=RISE, tread=TREAD, steps=NSTEP)), indent=1, sort_keys=True) + '\n', encoding='ascii', newline='\n')
for o in fk.objs: m = meta[o.name]; print(o.name, m['triangles'], m['triangles_by_part'], m['min_east_north_up'], m['max_east_north_up'])
print('rows', g3.cur[0], 'of', k.AH, 'colours', atlas['colours'], json.dumps(fk.info))
