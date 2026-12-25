# 2026-12-26 PixelCityLab（指示：Phase 4 試し4 家1軒の作り込み）：Claude Code が書いた。小さい家（軒まで 54ドット）に合う大きさの、瓦・腰の石・煙突のレンガの絵。
#   python make_house_textures.py <出力のフォルダ> [見本の png]
# 元：Codex の原案（SourceArt/テクスチャ原案/p4t4-*-codex-20261226.png）。1枚（1個）ずつ、色・幅・角の欠け・上の明るい線の色を読み取り、決めたドット数で組み直す。
# 色の決まり（Docs/決まり_建物の作り.md 2-1「絵」）：1枚1色・4段。継ぎ目は、いちばん暗い色×0.7。上の明るい線の強さは半分（決まりは 3個に1個。今回は、指示のとおり全部に入れる）。
#   ds2_roof_tile     128×64   瓦 8×8（横16枚・8段。段ごとに半分ずらす。行の下の1ドットが継ぎ目。奇数の段（下から0始まり）の縦の継ぎ目は、8で割った余り7の列）
#   ds2_foot_stone    128×20   石：下から、高さ 8（基礎）・6・6（腰の帯の2段）
#   ds2_chimney_brick 120×40   レンガ 10×5（横12個・8段）。煙突の上の端（104ドット）が、段の境目になるように、ずらしてある
#   ds2_wall_h3       376×96   塗り壁：表・右・裏・左の4面を1枚に（横＝家のまわりの長さ）。色は今の絵（kit_renderwall）。上下のごく弱い段と、角・窓・扉のまわりの暗い線
#   ds2_window_glow   32×48    窓の明かり（発光の絵）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; TEX = ROOT / 'Assets/PixelCity/Art/Textures'; OUT = Path(sys.argv[1]); OUT.mkdir(parents=True, exist_ok=True)
load = lambda p: np.asarray(Image.open(p).convert('RGB')).astype(float); lum = lambda c: c @ np.array([.2126, .7152, .0722]); rng = np.random.default_rng(20261226)
JOINT, HI = .70, .50
def runs(m, least):
    """真が続く区間（始め, 終わり）。least より短い物は捨てる。"""
    e = np.flatnonzero(np.diff(np.r_[0, m.astype(int), 0])); return [(a, b) for a, b in zip(e[::2], e[1::2]) if b - a >= least]
def pieces(name, rows):
    """原案の、段と、段の中の1個ずつの範囲・面の色・上の線の色・下の角が欠けているか。"""
    a = load(SRC / f'p4t4-{name}-codex-20261226.png'); n = a.shape[0]; L = lum(a); th = (np.percentile(L, 3) + np.percentile(L, 40)) / 2; pitch = n / rows; out = []
    for (y0, y1) in runs((L < th).mean(1) < .6, pitch * .5):
        mid = L[int(y0 + (y1 - y0) * .35):int(y0 + (y1 - y0) * .8)]; row = []
        for x0, x1 in runs((mid < th).mean(0) < .6, pitch * .35):
            w, h = x1 - x0, y1 - y0; body = np.median(a[y0 + int(h * .22):y1 - int(h * .12), x0 + int(w * .1):x1 - int(w * .1)].reshape(-1, 3), 0); hi = np.median(a[y0 + 2:y0 + max(4, int(h * .07)), x0 + int(w * .2):x1 - int(w * .2)].reshape(-1, 3), 0)
            q = max(3, int(pitch / 24)); notch = [bool((L[y1 - q:y1, x0:x0 + q] < th).mean() > .4), bool((L[y1 - q:y1, x1 - q:x1] < th).mean() > .4)]; row.append(dict(w=w / pitch, body=body, hi=hi, notch=notch, cut=x0 < 3 or x1 > n - 3))
        out.append(row)
    assert len(out) >= rows, (name, len(out)); return out[:rows]
def tones(rows, mean, k=4, sat=1.0):
    """1個1色・4段：面の色を k 段へまとめ、平均が mean（今の絵の面の色）になるように合わせる。返り値：(段ごとの面, 上の線, 継ぎ目)"""
    p = [q for r in rows for q in r]; b = np.array([q['body'] for q in p]); hi = np.array([q['hi'] for q in p]); o = np.argsort(lum(b)); lab = np.empty(len(p), int); lab[o] = np.arange(len(p)) * k // len(p)
    c = np.array([b[lab == i].mean(0) for i in range(k)]); h = np.array([hi[lab == i].mean(0) for i in range(k)]); m = b.mean(0); f = np.array(mean, float) / m; g = lambda v: np.clip(v * f, 0, 255)
    c, h = g(c), g(h); c = lum(c)[:, None] + (c - lum(c)[:, None]) * sat
    for q, i in zip(p, lab): q['t'] = int(i)
    return np.round(c), np.round(c * (1 - HI) + h * HI), np.round(c[0] * JOINT)
def stamp(im, x, y, w, h, q, pal, joint_right=True):
    """1個：左上 (x, y)、大きさ w×h（下の1行と右の1列が継ぎ目）。横は巻く。"""
    c, hi, j = pal; W = im.shape[1]
    for i in range(h):
        for k in range(w): im[(y + i) % im.shape[0], (x + k) % W] = j if i == h - 1 or k == w - 1 else hi[q['t']] if i == 0 else c[q['t']]
    for side, kx in ((0, 0), (1, w - 2)):
        if q['notch'][side]: im[(y + h - 2) % im.shape[0], (x + kx) % W] = j
rep = []
# ---- 瓦 ----
r = pieces('rooftile', 8); r = [[q for q in row if not q['cut']] or row for row in r]; pal = tones(r, (0x8D, 0x57, 0x4A)); im = np.zeros((64, 128, 3)); allp = [q for row in r for q in row]; last = None
for v in range(8):                                    # v：下から数えた段
    y = 64 - 8 * (v + 1); prev = -1
    for i in range(16):
        while True:
            q = allp[rng.integers(len(allp))]
            if q['t'] != prev: break
        prev = q['t']; stamp(im, i * 8 + (0 if v % 2 else 4), y, 8, 8, q, pal)
roof = im; rep.append(('瓦', [len(x) for x in r], pal))
# ---- 腰の石 ----
r = pieces('footstone', 8); pal = tones(r, (0xB1, 0xA2, 0x8F), sat=1.0); im = np.zeros((20, 128, 3)); y = 20; src = 0
for h in (8, 6, 6):
    y -= h; row = [q for q in r[src] + r[src + 1] if not q['cut']]; src += 2; w = np.array([q['w'] for q in row]) * 8 * (1.0 if h == 8 else .82); row = (row + row)[:]; w = np.r_[w, w]; n = int(np.searchsorted(np.cumsum(w), 128)) + 1; e = np.round(np.cumsum(w[:n]) * 128 / w[:n].sum()).astype(int); x = [37, 5, 71][src // 2 - 1]
    for i in range(n): x0 = e[i - 1] if i else 0; stamp(im, x + x0, y, e[i] - x0, h, row[i], pal)
stone = im; rep.append(('腰の石', [len(x) for x in r], pal))
# ---- レンガ ----
r = pieces('chimneybrick', 12); pal = tones(r, (0x9A, 0x50, 0x3B), sat=.92); im = np.zeros((40, 120, 3)); allp = [q for row in r for q in row if not q['cut']]
for v in range(8):
    prev = -1
    for i in range(12):
        while True:
            q = dict(allp[rng.integers(len(allp))], notch=[False, False])
            if q['t'] != prev: break
        prev = q['t']; stamp(im, i * 10 + (0 if v % 2 else 5), 40 - 5 * (v + 1) - 4, 10, 5, q, pal)   # −4：104ドットの所が、段の境目
brick = im; rep.append(('レンガ', [len(x) for x in r], pal))
# ---- 塗り壁（H3：間口 112・奥行き 76。位置は DensitySample の H3 と同じ） ----
b = load(TEX / 'Sample4/kit_renderwall.png').reshape(-1, 3); base = b[np.argsort(lum(b))[len(b) // 2 + len(b) // 4]]; W, Dp, H = 112, 76, 96; wall = np.zeros((H, 2 * (W + Dp), 3)); dark = np.round(base * .94 * JOINT)
yy = np.arange(H); f = np.where(yy < 23, .94, np.where(yy < 29, .97, 1.)); wall[:] = np.round(base * f[::-1, None, None])
kd, kw = .7 * 54 / 64, .4 * 54 / 48; dw, dh, ww, wh = 32 * kd, 37.8, 32 * kw, 21.6
def box(x0, x1, y0, y1): wall[H - y1:H - y0, x0:x1] = dark
def around(c, w, y0, y1):
    """穴のまわりの、幅1ドットの線（穴の辺が半分より多くかかる列は、その外の列にする）。"""
    a, z = c - w / 2, c + w / 2; l = int(np.floor(a - .5)); rr = int(np.ceil(z + .5)) - 1; t = int(np.ceil(y1 + .5)) - 1; lo = int(np.floor(y0)); box(l, l + 1, lo, t + 1); box(rr, rr + 1, lo, t + 1); box(l, rr + 1, t, t + 1)
u = 0
for L, eave, ops in ((W, True, [(28, dw, 8, 8 + dh), (60, ww, 24.2, 45.8), (90, ww, 24.2, 45.8)]), (Dp, False, [(38, ww, 24.2, 45.8)]), (W, True, [(56, ww, 24.2, 45.8)]), (Dp, False, [(38, ww, 24.2, 45.8)])):
    if eave: wall[H - 54:H - 47, u:u + L] = np.round(base * .97)
    box(u + 6, u + 7, 8, 54); box(u + L - 7, u + L - 6, 8, 54)
    for c, w, y0, y1 in ops:
        around(u + c, w, y0, y1)
        if w == ww: box(int(np.floor(u + c - w / 2 - 2)), int(np.ceil(u + c + w / 2 + 2)), 21, 22)   # 窓台の下
    u += L
# ---- 窓の明かり：今の窓の明かり（TownEffectsBuilder.GlowTexture）と同じ色・同じ上の暗がり。ガラスの絵の暗い所（家具）は、弱く光らせる ----
g = load(TEX / 'Sample4/window_cafe_w4.png'); l = lum(g); glow = np.array([255, 186, 104.]) * np.where(l < np.percentile(l, 45), .78, 1.)[..., None]; glow[:10] *= .75
for k, v in dict(ds2_roof_tile=roof, ds2_foot_stone=stone, ds2_chimney_brick=brick, ds2_wall_h3=wall, ds2_window_glow=glow).items(): Image.fromarray(np.clip(np.round(v), 0, 255).astype('uint8')).save(OUT / f'{k}.png'); print(k, v.shape[1], 'x', v.shape[0], '色', len(np.unique(v.reshape(-1, 3), axis=0)), '平均', v.reshape(-1, 3).mean(0).round())
for n, c, p in rep: print(n, '読み取った個数', c, '面', ['%02X%02X%02X' % tuple(int(v) for v in q) for q in p[0]], '上の線', ['%02X%02X%02X' % tuple(int(v) for v in q) for q in p[1]], '継ぎ目 %02X%02X%02X' % tuple(int(v) for v in p[2]))
if len(sys.argv) > 2:
    o = Image.new('RGB', (1540, 820), (20, 20, 20)); y = 5
    for v, k in ((roof, 6), (stone, 6), (brick, 6), (wall, 4)): i = Image.fromarray(np.clip(v, 0, 255).astype('uint8')); o.paste(i.resize((i.width * k, i.height * k), 0), (5, y)); y += i.height * k + 8
    o.paste(Image.fromarray(np.clip(glow, 0, 255).astype('uint8')).resize((192, 288), 0), (900, 5)); o.save(sys.argv[2])
