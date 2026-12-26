# 2026-12-26（指示：Phase 4 試し6b 草木の組み合わせ）：Claude Code が書いた。組み合わせ A・B の草木の絵と、草地の地面の絵を作る。
#   python make_textures.py [見本の png]
# どちらも、同じ物の表（SLOTS）から作る。物ごとの、この縮尺での大きさは、A と B で同じ。違うのは、1ドットの大きさだけ。
#   A：今の草木の原案を、今と同じ細かさのドット（この縮尺のドットの 0.41〜1.0倍）で組み直した絵
#   B：この縮尺のドット（人・崖と同じ）の絵。葉の房は、今の原案から。花・針葉樹・草花の株は、足りないので、新しい原案（p4t6b-*-codex-20261226.png）から
# つると樹皮は、A も B も、試し6 の絵を、そのまま写す。色は、今の絵（PNG）の、明るさの順位ごとの色に合わせる。
# 出す物：Art/Textures/Cape_T6b/tree_clump_cape_t6b_{a,b}.png、sheet_{a,b}.txt（絵の場所の表）、ground_grass_cape_t6b.png（不透明度には、風の波で明るくなる順番を入れる）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; TEX = ROOT / 'Assets/PixelCity/Art/Textures'; OUT = TEX / 'Cape_T6b'; OUT.mkdir(parents=True, exist_ok=True)
W = np.array([.2126, .7152, .0722]); rgb = lambda p: np.asarray(Image.open(p).convert('RGB')).astype(np.int32)
def cells(name, nx, ny):
    """原案を区画に分け、背景（桃色）を除いた四角を切り出す。戻り値は (色, 描いてある所)。"""
    a = rgb(SRC / f'{name}.png'); H, WW = a.shape[:2]; bg = (np.minimum(a[..., 0], a[..., 2]) - a[..., 1] > 70) & (a[..., 0] > 120) & (a[..., 2] > 120); out = []
    for j in range(ny):
        for i in range(nx):
            s = np.s_[j * H // ny:(j + 1) * H // ny, i * WW // nx:(i + 1) * WW // nx]; m = ~bg[s]; c = a[s]; r = m.sum(1) > 4; q = m.sum(0) > 4; ys, xs = np.nonzero(r)[0], np.nonzero(q)[0]; t = np.s_[ys[0]:ys[-1] + 1, xs[0]:xs[-1] + 1]; out.append((c[t], m[t]))
    return out
def palette(cs, n):
    px = np.concatenate([c[m] for c, m in cs]); px = px[::max(1, len(px) // 40000)]; q = Image.fromarray(px.reshape(1, -1, 3).astype('uint8')).quantize(n, method=Image.Quantize.MAXCOVERAGE, kmeans=10, dither=Image.Dither.NONE); return np.array(q.getpalette()[:n * 3]).reshape(-1, 3).astype(float)
is_pink = lambda c: (c[..., 0] > c[..., 1] + 18) & (c[..., 2] > 90)
def match(cs, pal, now, k, pink=False):
    """色の数をまとめた表 pal を、今の絵の、明るさの順位が同じ所の色へ、k の割合だけ寄せる。pink：桃色の所だけ（葉の緑と、花の真ん中の黄色は、そのまま）。"""
    if now is None: return pal
    b = np.asarray(Image.open(TEX / f'{now}.png').convert('RGBA')); t = b[b[..., 3] > 127][:, :3].astype(float); t = t[is_pink(t)] if pink else t; t = t[np.argsort(t @ W)]; px = np.concatenate([c[m] for c, m in cs]); px = px[::max(1, len(px) // 40000)].astype(float); px = px[is_pink(px)] if pink else px; lab = ((px[:, None] - pal[None]) ** 2).sum(2).argmin(1); n = np.bincount(lab, minlength=len(pal)); o = np.argsort(pal @ W); cum = 0; out = pal.copy()
    for i in o:
        if pink and not is_pink(pal[i]): continue
        a0, a1 = cum / len(px), (cum + n[i]) / len(px); cum += n[i]; s = t[int(a0 * len(t)):max(int(a1 * len(t)), int(a0 * len(t)) + 1)]; out[i] = pal[i] * (1 - k) + s.mean(0) * k
    return out
def tables(c, m, pal):
    H, WW = m.shape; lab = np.where(m, np.stack([((c - p) ** 2).sum(2) for p in pal.astype(np.float32)]).argmin(0), -1); return np.stack([np.pad((lab == k).astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0))) for k in range(len(pal))])
def fit(I, w, h, pal, clean, need=.5):
    """w×h ドットに組み直す。1ドットの四角の中で、いちばん多い色を取る。原案のドットの境目と合うように、始まりを少しずつずらして、いちばん色のそろう所を選ぶ。"""
    H, WW = I.shape[1] - 1, I.shape[2] - 1; best = None
    for oy in np.linspace(-.4, .4, 5):
        for ox in np.linspace(-.4, .4, 5):
            y = np.clip(((np.arange(h + 1) + oy) * H / h).round().astype(int), 0, H); x = np.clip(((np.arange(w + 1) + ox) * WW / w).round().astype(int), 0, WW); n = I[:, y[1:], :][:, :, x[1:]] - I[:, y[:-1], :][:, :, x[1:]] - I[:, y[1:], :][:, :, x[:-1]] + I[:, y[:-1], :][:, :, x[:-1]]; area = np.maximum(1, (y[1:] - y[:-1])[:, None] * (x[1:] - x[:-1])[None]); pure = n.max(0).sum() / max(1, n.sum())
            if best is None or pure > best[0]: best = (pure, np.where(n.sum(0) / area > need, n.argmax(0), -1))
    o = best[1]
    for _ in range(clean):  # 1つだけ離れたドットを、まわりの色にする（花の真ん中の黄色は、残す）
        p = np.pad(o, 1, constant_values=-1); q = o.copy()
        for yy in range(h):
            for xx in range(w):
                nb = [p[yy, xx + 1], p[yy + 2, xx + 1], p[yy + 1, xx], p[yy + 1, xx + 2]]; v = o[yy, xx]
                if v >= 0 and v in nb or v >= 0 and pal[v][0] > 195 and pal[v][1] > 140 and pal[v][2] < 130: continue
                g = [b for b in nb if b >= 0]
                if v < 0: q[yy, xx] = max(set(g), key=g.count) if len(g) == 4 else -1
                else: q[yy, xx] = -1 if len(g) <= 1 else max(set(g), key=g.count)
        o = q
    out = np.zeros((h, w, 4)); out[o >= 0, :3] = pal[o[o >= 0]]; out[o >= 0, 3] = 255; return out
class Set:
    def __init__(s, name, nx, ny, colors, now=None, k=1.0, only=None, pink=False): s.cs = cells(name, nx, ny); s.cs = s.cs if only is None else [s.cs[i] for i in only]; s.src = palette(s.cs, colors); s.pal = match(s.cs, s.src, now, k, pink); s.tab = {}
    def __call__(s, i, wide, dot, clean, tone=None):
        """i 番の絵を、この縮尺で幅 wide ドットになるように、1ドット＝dot（この縮尺のドットの何倍か）で組み直す。"""
        c, m = s.cs[i]; w = max(4, round(wide / dot)); h = max(3, round(w * m.shape[0] / m.shape[1]))
        if i not in s.tab: s.tab[i] = tables(c, m, s.src)
        o = trim(fit(s.tab[i], w, h, s.pal, clean)); return tone(o) if tone else o
def soft(a, k):
    """花：夕方の光で赤くなりすぎないように、桃色だけ、少し明るくする。"""
    m = (a[..., 3] > 0) & (a[..., 0] > a[..., 1] + 18) & (a[..., 2] > a[..., 1] - 40) & (a[..., 2] > 90); c = a[m][:, :3]; l = (c @ W)[:, None]; a[m, :3] = ((l + (c - l) * .86) * (1 - k) + np.array([255, 226, 232]) * k); return a
def calm(a):
    """B の草花：緑を、今の草の絵の緑へ寄せ、花の鮮やかさを、少し下げる。"""
    m = a[..., 3] > 0; c = a[m][:, :3]; gr = (c[:, 1] > c[:, 0] * 1.02) & (c[:, 1] > c[:, 2] * 1.15); c[gr] *= np.array([.80, .94, 1.12]); l = (c @ W)[:, None]; c[~gr] = (l + (c - l) * .86)[~gr]; a[m, :3] = c.clip(0, 255); return a
def paste(base, im, x, y):
    h, w = im.shape[:2]; m = im[..., 3] > 0; base[y:y + h, x:x + w][m] = im[m]
def trim(a): ys, xs = np.nonzero(a[..., 3] > 0); return a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
now = lambda n: np.asarray(Image.open(TEX / f'{n}.png').convert('RGBA')).astype(float)
def png(a, i, n): w = a.shape[1] // n; return trim(a[:, i * w:(i + 1) * w])

leafB, leafD = Set('leafclump-bright-gen-20261206', 2, 2, 9, 'tree_clump_bright_01'), Set('leafclump-dark-gen-20261206', 2, 2, 7, 'tree_clump_dark_01', .6)
bloomA, bloomB = Set('blossom-clump-codex-20261207', 2, 2, 12), Set('p4t6b-blossom-codex-20261226', 3, 3, 12, 'tree_clump_blossom_01', .45, pink=True)
needleA, needleD, needleB = Set('conifer-clump-bright-codex-20261207', 2, 2, 8, 'tree_clump_conifer_bright_01'), Set('conifer-clump-dark-codex-20261207', 2, 2, 7, 'tree_clump_conifer_dark_01'), Set('p4t6b-conifer-codex-20261226', 4, 4, 8, 'tree_clump_conifer_bright_01', .55)
for q in (needleA, needleD, needleB): q.pal = q.pal.mean(0) + (q.pal - q.pal.mean(0)) * .82
tuftB = Set('p4t6b-tuft-codex-20261226', 4, 4, 18)
def bough(long, tall, dot, seed):
    """A の、横から見た枝：今の針葉樹の房（細かいドット）を、付け根から先へ、3つ重ねる。"""
    g = np.random.default_rng(seed); w, h = round(long / dot), round(tall / dot); o = np.zeros((h + 24, w + 24, 4)); n = 3 if long > 20 else 2
    for j in range(n):
        t = j / (n - 1); k = [.74, .66, .54][j] if n == 3 else [.86, .66][j]; s = (needleD if j == 0 else needleA)([[2, 2, 0], [3, 0, 2]][seed % 2][j], long * k, dot, 0); x = round(t * (w - s.shape[1]) + g.integers(-1, 2)); y = round((.0 + .26 * t) * h + g.integers(-1, 2)); paste(o, s, max(0, x), max(0, y))
    return trim(o)
# 物の表：（種類, A の絵, B の絵）。大きさは、この縮尺のドット。A の 1ドットは、今の木・低木・草花と同じ細かさ（木 0.45〜0.54、低木 0.60、草 0.46、花の株 0.75〜1.0）
S = []; add = lambda kind, a, da, b: S.append((kind, a, da, b, 1.0))
for w4 in ((35, 29, 34, 32), (30, 25, 29, 27)):
    for i, w in enumerate(w4): add('leaf', leafB(i, w, .45, 0), .45, leafB(i, w, 1, 1))
for i, w in enumerate((33, 30, 28, 34)): add('leafLow', leafD(i, w, .45, 0), .45, leafD(i, w, 1, 1))
for i, w in enumerate((23, 19, 22, 20)): add('shrub', leafB(i, w, .60, 0), .60, leafB(i, w, 1, 1))
for j, (i, a, w) in enumerate(((0, 0, 31), (1, 1, 27), (2, 2, 31), (3, 3, 28), (4, 1, 25), (5, 2, 32), (6, 2, 31), (7, 0, 32), (8, 3, 30))): add('blossom', soft(bloomA(a, w * .96, .60, 0), .14), .60, soft(bloomB(i, w, 1, 1), .14))
for i in range(8): b = needleB(i, 28 + i % 2 * 2, 1, 1); add('bough', bough(b.shape[1], b.shape[0], .47, i), .47, b)
for i in range(4): add('fan', needleA((0, 3, 2, 3)[i], (28, 26, 28, 25)[i], .47, 0), .47, needleB(8 + i, (27, 26, 26, 26)[i], 1, 1))
for i in range(2): b = needleB(12 + i, 16, 1, 1); s = needleA(1, 19, .47, 0); add('spire', s, .47, b)
for i in range(2): b = needleB(14 + i, 18, 1, 1); add('twig', bough(b.shape[1], b.shape[0], .47, 20 + i), .47, b)
G, F1, F2, FE = now('grass_tuft_02'), now('flower_bed_01'), now('flower_bed_02'), now('Seaside1b/fern_1b')
for i in range(4): b = calm(tuftB(i, (18, 16, 19, 17)[i], 1, 0)); add('grassS', png(G, 0, 4), (.44, .40, .46, .42)[i], b)
for i in range(2): add('grassM', png(G, 1, 4), (.38, .42)[i], calm(tuftB(4 + i, (22, 24)[i], 1, 0)))
for i in range(2): add('fern', png(FE, (1, 0)[i], 4), (.58, .42)[i], calm(tuftB(6 + i, (23, 26)[i], 1, 0)))
for i in range(4): add('white' if i < 2 else 'yellow', png(G, 2 + i // 2, 4), (.42, .46)[i % 2], calm(tuftB(8 + i, (19, 20)[i % 2], 1, 0)))
for i in range(4): add(('red', 'gold', 'cream', 'violet')[i], png(F2, i, 4), .85, calm(tuftB(12 + i, 23, 1, 0)))
for i in range(4): add(('red', 'gold', 'cream', 'violet')[i], png(F1, i, 4), .80, calm(tuftB(12 + i, 19, 1, 0)))
OLD = now('Cape_T6/tree_clump_cape_t6')
for i in range(4): add('vine', trim(OLD[128:224, i * 32:i * 32 + 32]), 1, trim(OLD[128:224, i * 32:i * 32 + 32]))
for i in range(8): p = trim(OLD[224:256, i * 16:i * 16 + 16]); add('vineLeaf' if i < 2 else 'vinePink' if i < 5 else 'vineWhite', p, 1, p)
def pack(items, width, gap):
    """高い物から順に、横に並べる。"""
    o = sorted(range(len(items)), key=lambda i: -items[i].shape[0]); x = y = gap; row = 0; at = {}
    for i in o:
        h, w = items[i].shape[:2]
        if x + w + gap > width: x, y, row = gap, y + row + gap, 0
        at[i] = (x, y); x += w + gap; row = max(row, h)
    return at, y + row + gap
for v, (aw, ah, gap) in {'a': (1024, 512, 4), 'b': (512, 512, 3)}.items():
    ims = [s[1 if v == 'a' else 3] for s in S]; at, used = pack(ims, aw, gap); top = ah - 130; assert used <= top, (v, used, top); im = np.zeros((ah, aw, 4)); rows = []
    for i, (kind, _, da, _, db) in enumerate(S):
        x, y = at[i]; p = ims[i]; paste(im, p, x, y); b = p[-1, :, 3] > 0; d = da if v == 'a' else db; rx = np.nonzero(b)[0].mean() + .5; lx = p[:, :2, 3] > 0; ry = np.nonzero(lx.any(1))[0].mean() + .5; rows.append(f'{kind}\t{x}\t{y}\t{p.shape[1]}\t{p.shape[0]}\t{d:.4f}\t{rx:.2f}\t{ry:.2f}')
    im[top + 1:top + 129, 0:384] = OLD[128:256, 128:512]; rows += [f'bark\t{k * 128}\t{top + 1}\t128\t128\t1\t0\t0' for k in range(3)]
    Image.fromarray(im.clip(0, 255).round().astype('uint8'), 'RGBA').save(OUT / f'tree_clump_cape_t6b_{v}.png'); (OUT / f'sheet_{v}.txt').write_text(f'size\t{aw}\t{ah}\n' + '\n'.join(rows) + '\n', encoding='utf-8'); print(v, (aw, ah), '使った高さ', used, '／', top)
# ---- 草地の地面の絵 ---- 今の芝の原案（grass-gen）を、256ドットで読み、色の差を弱めて、明るい黄緑へ寄せる。まだらは大きく、短い草の印だけが残る
a = rgb(SRC / 'grass-gen-20261206.png'); full = np.ones(a.shape[:2], bool); pal = palette([(a, full)], 9); g = fit(tables(a, full, pal), 256, 256, pal, 0); lum = (g[..., :3] @ W); base = np.median(g[..., :3].reshape(-1, 3), 0); flat = base + (g[..., :3] - base) * .36; flat = flat * np.array([1.18, 1.02, 1.25])
r = np.argsort(np.argsort(lum.reshape(-1))).reshape(lum.shape) / lum.size  # 明るいまだらほど、早く、風の波で明るくなる
im = np.dstack([flat.clip(0, 255), (255 * (1 - .75 * r)).clip(8, 255)]); Image.fromarray(im.round().astype('uint8'), 'RGBA').save(OUT / 'ground_grass_cape_t6b.png'); print('地面の色の平均', flat.reshape(-1, 3).mean(0).round(), '色の数', len({tuple(c) for c in flat.round().astype(int).reshape(-1, 3)}))
if len(sys.argv) > 1:
    # 見本：同じ物の、A（左）と B（右）を、同じ大きさで並べる
    Z = 6; cols = 8; cw, ch = 38 * Z, 34 * Z; use = [s for s in S if not s[0].startswith('vine')]; n = (len(use) + cols - 1) // cols; c = Image.new('RGB', (cols * cw, n * ch * 2 + 8), (92, 96, 88))
    for k, (kind, pa, da, pb, db) in enumerate(use):
        for v, (p, d) in enumerate(((pa, da), (pb, db))): q = Image.fromarray(p.clip(0, 255).round().astype('uint8'), 'RGBA').resize((max(1, round(p.shape[1] * d * Z)), max(1, round(p.shape[0] * d * Z))), 0); c.paste(q, (k % cols * cw + 4, k // cols * ch + 4 + v * (n * ch + 8)), q)
    c.save(sys.argv[1]); print('見本', c.size)
