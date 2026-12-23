# 2026-12-23 PixelCityLab（指示：Phase 2 人の目線での描き込みの試し）：東口の門 C2 の、描き込みを足した版 PA・PB の原型。Claude Code が書いた。
# east_gate_kit2.py・east_gate_c2.py は変えない。C2 のスクリプトをそのまま走らせ、絵の貼り方（flat・stone_block・帯の板）と、書き出しだけを差し替える。
# - PA：形は C2 と同じ。鉄の部材は、面ごとに「幅に合う帯」を貼る（1m＝64ドット。縁の暗い線・塗りのむら・さびとはがれ）。石は、切り石の目地と欠け。象牙色の板は、雨のしみ。
#   絵の元は Codex の原案（SourceArt/テクスチャ原案/pbt-steel・pbt-stone・pbt-board）。色は C2 の色の段だけ（さびだけ 2色を足す）。
# - PB：PA ＋ 足の板の下の板・リブ、柱の継ぎ手の帯、骨組みの節の板、リベット、帯の板の上の水切り。
# - 2026-12-23（描き込み その2）：さび・塗りのはがれ・しみをなくした。塗りのむらは、段の半分より小さい弱い筋（TINT）。段の npz は make_textures2.py --gate が作る（rust はすべて 0）。
# 旗（揺れる物）は、C2 の物をそのまま使うので、書き出さない。
#   blender --background --factory-startup --python-exit-code 1 --python east_gate_c2_detail.py -- --ver PA --fields <make_textures.py --gate が作る npz> --out <新しいフォルダ>
import argparse, json, math, runpy, shutil, sys, zlib
from pathlib import Path
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE)); sys.dont_write_bytecode = True
import numpy as np
import east_gate_kit2 as k
ap = argparse.ArgumentParser(); ap.add_argument('--ver', required=True, choices=['PA', 'PB']); ap.add_argument('--fields', required=True); ap.add_argument('--out', required=True)
args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:]); VER = args.ver; OUT = Path(args.out).resolve(); F = np.load(args.fields)
STEEL_G, RUST, STONE_I, BOARD_G = F['steel'], F['rust'], F['stone'], F['board']        # 段（−2〜+2。行 0 が下）、さびの印（0〜2）、石の段（0〜4）、板の段
RUST_C = [bytes.fromhex('5E3A2C'), bytes.fromhex('7A4A34')]; STONE_C = [bytes.fromhex(h) for h in ('635E56', '8F887A', 'A89F8C', 'B8AE99', 'DAD3BE')]
base_flat = k.flat; X0, PAD = 4, 1
k.AH = 1024; k.pixels.extend([k.PAL[k.STEEL][2]] * k.AW for _ in range(512)); k.pixels[:] = [list(r) for r in k.pixels]      # 帯が 512 行に入らないので、縦 1024 に
cur = [146]; zones = {}
def alloc(key, w, h, fn):
    """絵の区画（下から順に積む。まわり 1画素は縁の色）。"""
    if key not in zones:
        y = cur[0] + PAD; cur[0] = y + h + PAD; assert cur[0] <= k.AH, 'atlas is full'
        k.zone(X0, y, w, h, fn, PAD); zones[key] = (X0, y, w, h)
    return zones[key]
TINT = {-1: .93, 0: 1., 1: 1.06}
def tint(c, q): return bytes(max(0, min(255, round(v * q))) for v in c)
def strip(mat, s, o, w):
    """鉄の部材の帯：長さ 500 ドット、幅 w。o：H 横の部材（上の縁が明るく、下の縁が暗い）、V 縦の部材（両方の縁が暗い）。"""
    seed = zlib.crc32(f'{mat}{s}{o}{w}'.encode()); g, r = (STEEL_G, RUST) if o == 'H' else (STEEL_G.T[:, ::-1], RUST.T[:, ::-1]); y0 = seed % 200; x0 = (seed >> 8) % 256; r2 = np.maximum(np.roll(r, (90, 131), (0, 1)), r) if w >= 5 else r
    def fn(x, y):
        a, b = (y0 + y) % 256, (x0 + x) % 256; q = r2[a, b]
        if q and mat == k.STEEL and 0 < y < w - 1: return RUST_C[q - 1]
        i = s
        if w >= 3:
            if o == 'H': i = s - 1 if y == 0 else min(3, s + 1) if y == w - 1 else i
            elif y in (0, w - 1): i = s - 1
            elif w < 5: i = max(s, i) if y == w // 2 else i
        c = k.PAL[mat][max(0, min(3, i))]; return c if i != s else tint(c, TINT[int(np.clip(g[a, b], -1, 1))])
    return alloc((mat, s, o, w), 500, w, fn)
def flat(f, base=2, by_normal=True):
    old = base_flat(f, base, by_normal)
    if f not in (k.STEEL, k.MAROON): return old
    def fn(pts, ids, n):
        P = [pts[i] for i in ids]; e = max((k.vsub(P[(j + 1) % len(P)], P[j]) for j in range(len(P))), key=k.vlen); d = k.vunit(e)
        o = 'V' if abs(d[2]) > .5 else 'H'
        if (d[2] if o == 'V' else d[0] + d[1]) < 0: d = k.vmul(d, -1)
        a = k.vcross(n, d)
        if a[2] < -1e-6 or (abs(a[2]) < 1e-6 and a[0] + a[1] < 0): a = k.vmul(a, -1)
        us = [k.vdot(p, d) * k.DPM for p in P]; vs = [k.vdot(p, a) * k.DPM for p in P]; L, W = max(us) - min(us), max(vs) - min(vs)
        if L < 3.5 or W < 1.2 and L < 8: return old(pts, ids, n)
        w = max(2, round(W)); s = k.shade(base, n) if by_normal else base
        x, y, zw, zh = strip(f, s, 'V' if abs(n[2]) > .45 else o, w); c = tuple(round(sum(p[i] for p in P) / len(P) * 50) for i in range(3)); off = zlib.crc32(repr(c).encode()) % max(1, int(498 - L)); assert L < 498, L
        return [(x + 1 + off + u - min(us), y + (v - min(vs)) / W * w) for u, v in zip(us, vs)]
    return fn
k.flat = flat
# 石：1m＝64ドット。胴の面は、目地のある絵の区画から、面ごとに場所を変えて取る。笠の厚みの面は、上が明るく下が暗い帯
def stone_block(o, part, x0, x1, y0, y1, z0, z1, split_at=None):
    o.atlas = 'own'; wx, wy, wz = (x1 - x0) * 64, (y1 - y0) * 64, (z1 - z0) * 64
    body = alloc('stone', 128, 60, lambda x, y: STONE_C[STONE_I[y, x]]); capside = alloc('capside', 128, 5, lambda x, y: STONE_C[1 if y == 0 else 4 if y == 4 else STONE_I[34 + y, x]])
    top = alloc('captop', 50, 50, lambda x, y: STONE_C[4 if min(x, y, 49 - x, 49 - y) == 0 else max(1, STONE_I[(64 + y) % 128, 60 + x])])
    def fn(pts, ids, n):
        if abs(n[2]) > .45: x, y, w, h = top; return [(x + (pts[i][0] - x0) * min(64, 50 / (x1 - x0)), y + (pts[i][1] - y0) * min(64, 50 / (y1 - y0))) for i in ids]
        ax = 1 if abs(n[0]) > .5 else 0; o0 = (y0, x0)[1 - ax] if False else (x0 if ax == 0 else y0); side = (n[0] + n[1] > 0) * 2 + ax + (4 if y0 > 0 else 0)
        x, y, w, h = capside if wz < 8 else body; off = (side * 23) % int(max(1, w - max(wx, wy)))
        return [(x + off + (pts[i][ax] - o0) * 64, y + min(h, (pts[i][2] - z0) * 64 * (5 / wz if wz < 8 else 1))) for i in ids]
    k.box(o, part, (x0, y0, z0), (x1, y1, z1), fn)
k.stone_block = stone_block
# 象牙色の板：上と下の縁の線は C2 と同じ。中に、塗りのごく弱い筋（雨のしみは、なくした）
bx, by, bw, bh = k.BOARD
k.zone(bx, by, bw, bh, lambda x, y: k.PAL[k.IVORY][3] if y == bh - 1 else k.PAL[k.IVORY][1] if y == 0 else tint(k.PAL[k.IVORY][2], {-1: .97, 0: 1., 1: 1.02}[int(BOARD_G[y, x % 256])]))

def rivet(o, c, n, r=.019, h=.013):
    """リベットの頭（低い四角すい。閉じた立体）。c は面の上の点、n は面の外の向き。"""
    t = (0, 1, 0) if abs(n[0]) > .5 else (1, 0, 0); b = (0, 0, 1)
    base = [k.vadd(c, k.vadd(k.vmul(t, r * p), k.vmul(b, r * q))) for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    o.shell('rivets', base + [k.vadd(c, k.vmul(n, h))], [(0, 1, 2, 3), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], base_flat(k.STEEL, 3))
def add_pb(fr):
    ST, DK, LT = flat(k.STEEL, 2), flat(k.STEEL, 1), flat(k.STEEL, 3); YC, PS, BD, z0, plt, pbot, bbot, btop, end = 3.14, .40, .40, .90, .025, 4.075, 4.10, 4.80, 3.74
    for sy in (-1, 1):
        yc = sy * YC; k.box(fr, 'pads', (-.31, yc - .31, z0), (.31, yc + .31, z0 + .012), DK)                       # 足の板の下の、ひとまわり大きい板
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):                                                         # 柱の足と頭のリブ
            for zb, up in ((z0 + plt, 1), (pbot, -1)):
                p = lambda out, z, t: (dx * (PS / 2 + out) + dy * t, yc + dy * (PS / 2 + out) + dx * t, zb + up * z)
                k.prism(fr, 'ribs', [p(0, 0, -.011), p(.052, 0, -.011), p(0, .17, -.011)], k.vsub(p(0, 0, .011), p(0, 0, -.011)), LT)
        h = PS / 2 + .012; ch = .034; ring = lambda z: [(h, yc - h + ch, z), (h, yc + h - ch, z), (h - ch, yc + h, z), (-h + ch, yc + h, z), (-h, yc + h - ch, z), (-h, yc - h + ch, z), (-h + ch, yc - h, z), (h - ch, yc - h, z)]
        k.stacked(fr, 'splices', ring, [2.40, 2.56], [ST])                                                         # 柱の継ぎ手の帯と、リベット
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            for t in (-.11, .11): rivet(fr, (dx * h + dy * t, yc + dy * h + dx * t, 2.48), (dx, dy, 0), .022, .014)
        for y in (YC, end - .05):                                                                                 # 骨組みの節の板（正面）と、リベット
            for zc in (bbot + .09, btop - .09):
                yy = sy * y; k.box(fr, 'gussets', (BD / 2 - .004, yy - .085 if y == YC else min(sy * (end - .17), sy * end), zc - .088), (BD / 2 + .009, yy + .085 if y == YC else max(sy * (end - .17), sy * end), zc + .088), ST)
                m = yy if y == YC else sy * (end - .085)
                for a in (-.05, .05):
                    for b in (-.05, .05): rivet(fr, (BD / 2 + .009, m + a, zc + b), (1, 0, 0))
    for i in range(6):                                                                                            # 上と下の横の材に、等間隔のリベット
        for zc in (bbot + .05, btop - .05): rivet(fr, (BD / 2, -2.0 + .8 * i, zc), (1, 0, 0))
    k.box(fr, 'drip', (BD / 2 - .02, -2.16, btop - .10 - .022), (BD / 2 + .022, 2.16, btop - .10), LT)               # 帯の板の上の水切り

base_export = k.export
def export(out, objs, mtl, atlas):
    fr, stn, po, fl, bo = objs
    if VER == 'PB': add_pb(fr)
    for o, n in ((fr, 'Frame'), (stn, 'Stone'), (po, 'Pole'), (bo, 'Bollard')): o.name = f'EastGateC2{VER}_{n}'
    m = base_export(out, [fr, stn, po, bo], f'EastGateC2{VER}.mtl', f'EastGateC2{VER}_Atlas.png'); print('atlas rows', cur[0], 'strips', len(zones)); return m
k.export = export
sys.argv = ['x', '--', '--out', str(OUT)]
runpy.run_path(str(HERE / 'east_gate_c2.py'), run_name='__main__')
(OUT / 'counts_c2.json').rename(OUT / f'counts_c2_{VER}.json')
