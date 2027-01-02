# 2027-01-02（Phase 4 試し9）：目標の絵と、岬の絵を、同じ物差しで測る。使い方：python measure.py 名前=絵.png …（1280×720 の岬の絵）
# 目標の絵は、元の画素（1672×941）のまま、同じ画素数（256×128）で切り出す。場所は CROPS。
import sys, os, colorsys
import numpy as np
from PIL import Image
from scipy import ndimage as nd
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
TARGET = os.path.join(ROOT, 'Docs', '相談_Phase4の目標の絵_全部入り_ChatGPT_20261218.jpg')
W, H = 256, 128
# 左上の角：目標の絵（1672×941 の画素）、岬（1280×720 の画素）
CROPS = {'岸壁と倉庫の前': ((905, 560), (700, 432)), '中の段の家と階段': ((650, 318), (478, 244)), '崖の面と木': ((60, 150), (500, 110))}
SEA = {'目標の海': (440, 756, 256, 80), '岬の海（砂浜の前）': (572, 590, 256, 80)}   # 砂や岸壁が入らない、水だけの所
# 1つの面（x, y, w, h）。目標の絵の画素／岬の画素
FACES = {'石畳': ((800, 705, 90, 34), (640, 520, 90, 34)), '倉庫の壁': ((1022, 582, 34, 34), (761, 466, 17, 26)), '屋根': ((1010, 455, 90, 40), (775, 400, 90, 30)), '崖': ((130, 270, 90, 90), (90, 340, 90, 90))}

def lab(a):
    a = a.astype(np.float64) / 255; l = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    x = l @ np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]]).T / np.array([0.9505, 1.0, 1.089])
    f = np.where(x > 0.008856, np.cbrt(x), 7.787 * x + 16 / 116); return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)
def lum(a): return a.astype(np.float64) @ np.array([0.299, 0.587, 0.114])
def hsv(a):
    a = a.astype(np.float64) / 255; mx, mn = a.max(-1), a.min(-1); d = mx - mn + 1e-9; r, g, b = a[..., 0], a[..., 1], a[..., 2]
    h = np.where(mx == r, (g - b) / d % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60; return h, (mx - mn) / (mx + 1e-9), mx
NAMES = ['紫', '赤', '茶・橙', '黄', '緑', '青', '灰']
def hues(a, mask=None):
    h, s, v = hsv(a); k = np.full(h.shape, 6)
    for i, (lo, hi) in enumerate([(250, 335), (335, 375), (15, 45), (45, 70), (70, 165), (165, 250)]): k[((h >= lo) & (h < hi) | (h + 360 >= lo) & (h + 360 < hi)) & (s >= 0.12)] = i
    if mask is not None: k = k[mask]
    return [100 * np.mean(k == i) for i in range(7)] if k.size else [0] * 7
def colours(a):
    q = np.floor(lab(a) / 6).astype(int).reshape(-1, 3); _, n = np.unique(q, axis=0, return_counts=True); n = np.sort(n)[::-1]; t = n.sum()
    return int((n >= t * 0.001).sum()), int(np.searchsorted(np.cumsum(n), t * 0.9) + 1)
def smooth(a):
    L = lab(a)[..., 0]; d = np.concatenate([np.abs(np.diff(L, axis=0)).ravel(), np.abs(np.diff(L, axis=1)).ravel()]); return 100 * np.mean(d <= 0.8), 100 * np.mean((d > 0.8) & (d <= 4)), 100 * np.mean(d > 4)
def steps(a):
    # 明るさの段の数：絵のもよう（石の目など）をならした明るさ（中央値 7画素）を、L* 5 ごとに分け、5% 以上ある段を数える
    L = nd.median_filter(lab(a)[..., 0], 7); n = np.bincount((L / 5).astype(int).ravel(), minlength=21); return int((n >= n.sum() * 0.05).sum())
def lines(a):
    Y = lum(a); S = nd.gaussian_filter(Y, 1.2); g = np.hypot(nd.sobel(S, 0), nd.sobel(S, 1)) / 8; edge = g > 9
    dark = np.zeros(Y.shape, bool); light = dark.copy()
    for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1)):
        for w in (1, 2):   # 幅 1・2画素の線：線のむこう側（両側）が、どちらも 30段以上、明るい（暗い）
            a0 = nd.shift(Y, (dy * 2, dx * 2), order=0, mode='nearest'); b0 = nd.shift(Y, (-dy * (w + 1), -dx * (w + 1)), order=0, mode='nearest'); o = np.minimum(a0, b0) - Y; p = Y - np.maximum(a0, b0); dark |= o >= 30; light |= p >= 30
    k = np.ones((3, 3)); D, B = nd.binary_dilation(dark, k), nd.binary_dilation(light, k); return 100 * np.mean(D[edge]), 100 * np.mean(B[edge]), 100 * edge.mean(), 100 * dark.mean(), 100 * light.mean()
def grain(a):
    # 同じ色（L*a*b* の差 5 まで）が、横と縦に続く長さ（画素）
    l = lab(a); out = []
    for m in (l, l.transpose(1, 0, 2)):
        same = np.sqrt(((m[:, 1:] - m[:, :-1]) ** 2).sum(-1)) < 5
        for r in same:
            e = np.flatnonzero(~r); out.append(np.diff(np.concatenate([[-1], e, [len(r)]])))
    o = np.concatenate(out); return float(np.mean(o)), 100 * float(o[o == 1].sum() / o.sum())
def dither(a):
    # 網点（1〜3画素の点）：点の升目ごとに見て、まわりとの明るさの差が、2点ごとに（横も縦も）同じ形で繰り返す所。7×7点の窓で、2点ずらしたときの似かた（相関）が 0.6 より大きく、差の大きさが 1.5段より大きい所。市松も、4つに1つの点も数え、でたらめな粒は数えない
    Y = lum(a); hit = np.zeros(Y.shape, bool); f = lambda z: nd.uniform_filter(z, 7)
    for n in (1, 2, 3):
        A = nd.uniform_filter(Y, n, origin=-(n // 2)) if n > 1 else Y
        for oy in range(n):
            for ox in range(n):
                s = A[oy::n, ox::n]; r = s - nd.uniform_filter(s, (4, 4)); v = f(r * r) + 1e-6; c = np.minimum(f(r * np.roll(r, 2, 1)), f(r * np.roll(r, 2, 0))) / v; one = np.maximum(f(r * np.roll(r, 1, 1)), f(r * np.roll(r, 1, 0))) / v; m = (c > 0.6) & (one < 0.3) & (v > 2.25)
                u = np.repeat(np.repeat(m, n, 0), n, 1)[:Y.shape[0] - oy, :Y.shape[1] - ox]; hit[oy:oy + u.shape[0], ox:ox + u.shape[1]] |= u
    return 100 * hit.mean()
def crop(im, at, w=W, h=H): x, y = at[:2]; return np.asarray(im.crop((x, y, x + w, y + h)))
def measure(a):
    Y = lum(a); lo, hi = np.percentile(Y, [5, 95]); n, n90 = colours(a); f, s, j = smooth(a); d, b, e, dp, bp = lines(a); g, one = grain(a); return dict(色の数=n, 色9割=n90, 同じ=f, なめらか=s, はっきり=j, 暗い線=d, 明るい線=b, 線の画素=dp, 粒=g, 粒1=one, 暗5=lo, 明95=hi, 幅=hi - lo, 網点=dither(a), 色相=hues(a), 日かげ=hues(a, Y < 90), 平均=tuple(a.reshape(-1, 3).mean(0).round(0).astype(int)))
def row(n, m): return f"{n:<16} 色 {m['色の数']:>3}（9割 {m['色9割']:>3}） 同じ/なめらか/はっきり {m['同じ']:4.0f}/{m['なめらか']:4.0f}/{m['はっきり']:4.0f}  線 暗 {m['暗い線']:4.0f} 明 {m['明るい線']:4.0f}（暗い線の画素 {m['線の画素']:4.1f}） 粒 {m['粒']:4.2f}（1画素 {m['粒1']:3.0f}%） 明暗 {m['暗5']:3.0f}〜{m['明95']:3.0f}（{m['幅']:3.0f}） 網点 {m['網点']:4.1f}  色相 " + ' '.join(f'{k}{v:.0f}' for k, v in zip(NAMES, m['色相'])) + ' ／日かげ ' + ' '.join(f'{k}{v:.0f}' for k, v in zip(NAMES, m['日かげ'])) + f"  平均 {tuple(int(x) for x in m['平均'])}"
def average(ms):
    o = {}
    for k in ms[0]: o[k] = [float(np.mean([m[k][i] for m in ms])) for i in range(len(ms[0][k]))] if isinstance(ms[0][k], (list, tuple)) else float(np.mean([m[k] for m in ms]))
    o['色の数'] = round(o['色の数']); o['色9割'] = round(o['色9割']); return o
if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); T = Image.open(TARGET).convert('RGB'); shots = [a.split('=', 1) for a in sys.argv[1:]]; ims = [(n, Image.open(p).convert('RGB')) for n, p in shots]
    allm = {'目標の絵': []}; allm.update({n: [] for n, _ in ims})
    for c, (t, o) in CROPS.items():
        print('■', c); m = measure(crop(T, t)); allm['目標の絵'].append(m); print(row('目標の絵', m))
        for n, im in ims: m = measure(crop(im, o)); allm[n].append(m); print(row(n, m))
    print('■ 3か所の平均')
    for n, ms in allm.items(): print(row(n, average(ms)))
    print('■ 海'); print(row('目標の絵の海', measure(crop(T, SEA['目標の海'], 256, 80))))
    for n, im in ims: print(row(n + ' の海', measure(crop(im, SEA['岬の海（砂浜の前）'], 256, 80))))
    print('■ 1つの面：明るさの段の数、となりの画素と 同じ/なめらか/はっきり（%）')
    for f, (t, o) in FACES.items():
        for n, im, r in [('目標の絵', T, t)] + [(n, im, o) for n, im in ims]: a = crop(im, r, r[2], r[3]); print(f"  {f:<5} {n:<10} 段 {steps(a)}  {'/'.join(f'{x:.0f}' for x in smooth(a))}  明るさ {lum(a).mean():.0f} 平均の色 {tuple(int(x) for x in a.reshape(-1, 3).mean(0))}")
