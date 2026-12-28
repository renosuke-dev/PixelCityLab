# 2026-12-29（指示：Phase 4 段1 その3a 海の見せ方）：Codex の原案4枚を、ドットの絵に直す。むらの絵（計算で作る）も、ここで作る。
#   python make_textures.py
# 出来る絵（Assets/PixelCity/Art/Textures/Cape1/）：
#   cape_sea_net.png    160×160  光の網の模様（0・90・180・255 の4段。計算に使う値）
#   cape_sea_foam.png   176×176  泡の模様。0＝泡がない。1〜255＝消える順番（大きいほど、あとまで残る）
#   cape_sea_noise.png  128×128  むら。R 細かい（2〜3ドット）、G 中くらい（14ドット）、B 大きい（45ドット）、A 今の沖の水面の絵（sea_sea_deep）の明るさの順番
#   cape_seabed.png     208×208  海の底の砂
#   cape_shelf.png      132×132  海の中の岩
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter as blur
R = Path(__file__).resolve().parents[2]; A = R / 'SourceArt/テクスチャ原案'; T = R / 'Assets/PixelCity/Art/Textures'; O = T / 'Cape1'
rng = np.random.default_rng(20261229)

def read(k, n):  # 原案を n×n のます目に分け、ますのまん中の、中央の値を読む
    a = np.asarray(Image.open(A / f'p4s3-{k}-codex-20261229.png').convert('RGB')).astype(float); s = a.shape[0] / n; o = np.zeros((n, n, 3))
    for y in range(n):
        for x in range(n):
            y0, y1, x0, x1 = int((y + .28) * s), int((y + .72) * s) + 1, int((x + .28) * s), int((x + .72) * s) + 1; o[y, x] = np.median(a[y0:y1, x0:x1].reshape(-1, 3), axis=0)
    return o
def seam(a):  # 左右・上下のつなぎ目の、となりどうしの差（中の差と比べる）
    d = lambda p, q: float(np.abs(p - q).mean()); return f'つなぎ目 横 {d(a[:, 0], a[:, -1]):.1f}（中 {d(a[:, 1:], a[:, :-1]):.1f}） 縦 {d(a[0], a[-1]):.1f}（中 {d(a[1:], a[:-1]):.1f}）'
def rank(v, m=None):  # 小さい順に並べた番号（0〜1）
    m = np.ones(v.shape, bool) if m is None else m; o = np.zeros(v.shape); i = np.argsort(v[m], kind='stable'); r = np.empty(len(i)); r[i] = (np.arange(len(i)) + .5) / len(i); o[m] = r; return o
def quant(a, n):  # 色を n 色に減らす（中央値で分ける）
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).quantize(n, method=Image.Quantize.MEDIANCUT, kmeans=4, dither=Image.Dither.NONE); return np.asarray(im.convert('RGB'))
def tidy(m):  # まわり8つに仲間がいない、1ドットの点を消す
    n = sum(np.roll(np.roll(m, i, 0), j, 1).astype(int) for i in (-1, 0, 1) for j in (-1, 0, 1) if i or j); return m & (n > 0)
save = lambda a, n: Image.fromarray(a.astype(np.uint8)).save(O / n)

# 光の網
a = read('caustic', 160).mean(2); print('光の網', seam(a)); v = np.where(a > 215, 255, np.where(a > 125, 180, np.where(a > 45, 90, 0))); m = tidy(v > 0); v = np.where(m, v, 0); save(v, 'cape_sea_net.png'); print('  点く割合 %.1f%%（白 %.1f%%）' % (100 * (v > 0).mean(), 100 * (v == 255).mean()))
# 泡：こみあった所ほど、あとまで残る。順番のむらは、なめらかな値で付ける（まとまって消える）
a = read('foam', 176).mean(2); print('泡', seam(a)); m = tidy(a > 45); dense = blur(m.astype(float), 9, mode='wrap'); wob = blur(rng.normal(size=m.shape), 2.2, mode='wrap'); wob /= wob.std(); s = rank(dense, m) + 0.13 * wob + 0.12 * (a / 255.); v = np.where(m, 1 + np.round(254 * rank(s, m)), 0); save(v, 'cape_sea_foam.png'); print('  泡の割合 %.1f%%' % (100 * m.mean()))
# むら
def noise(s, n=128): return rank(blur(rng.normal(size=(n, n)), s, mode='wrap'))
sea = np.asarray(Image.open(T / 'SeaTown/sea_sea_deep.png').convert('RGB')).astype(float) @ np.array([.3, .59, .11]); assert sea.shape == (128, 128)
save(np.dstack([np.round(255 * c) for c in (noise(1.1), noise(5), noise(15), rank(sea))]), 'cape_sea_noise.png')
# 底の砂と、海の中の岩
for k, n, c, name in (('seabed', 208, 22, 'cape_seabed.png'), ('shelf', 132, 24, 'cape_shelf.png')): a = read(k, n); print(k, seam(a)); q = quant(a, c); save(q, name); print('  平均の色', q.reshape(-1, 3).mean(0).round(), '色の数', len(np.unique(q.reshape(-1, 3), axis=0)))
