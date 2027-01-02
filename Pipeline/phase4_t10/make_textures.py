# 2027-01-03 PixelCityLab（指示：Phase 4 試し10 絵の描き込み）：Claude Code が書いた。倉庫と岸壁の石畳の、試し用の絵。
#   python make_textures.py <面の一覧 quads.tsv> <絵を出すフォルダ> <貼り方 uv を出すフォルダ> [a b e]
# 元：Codex の原案 4枚（SourceArt/テクスチャ原案/p4t10-*-codex-20270103.png）。1枚 8段（8枚）、1ドット＝幅の 1/96。
# 作り方：原案から、石・瓦・板を1つずつ切り出す → 目標の絵で測った大きさで、並べ直す（くり返しが出ないように、広い絵にする） → 目地・重なりの暗い線と、上の縁の明るい線を、決まりで引く → 色を、目標の絵の同じ所の色の組（平均との比）へ寄せる。平均の色は、今の岬の絵と同じにする（夕方の光の下での、全体の明るさと色みを変えないため）。
# 版：a＝1ドット 1（1mあたり 32ドット）、b＝1ドットが 2倍（1mあたり 16ドット。屋根だけ、瓦の段 11ドットを 6つに割るので 1.83倍）。ウは、a の絵に、凹凸の絵（_n）を足す。e＝a から、明るい縁だけを抜いた物。
# 太陽による明暗と、落ち影は、描かない（線は、左右で同じ。上の縁＝明るい、下の縁＝少し暗い、だけ）。
import sys
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage as nd
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; TEX = ROOT / 'Assets/PixelCity/Art/Textures'; TARGET = ROOT / 'Docs/相談_Phase4の目標の絵_全部入り_ChatGPT_20261218.jpg'
QUADS, OUT, UVD = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]); OUT.mkdir(parents=True, exist_ok=True); UVD.mkdir(parents=True, exist_ok=True)
lum = lambda c: c @ np.array([.2126, .7152, .0722]); lin = lambda x: np.where(x / 255 <= .04045, x / 255 / 12.92, ((np.maximum(x, 0) / 255 + .055) / 1.055) ** 2.4); gam = lambda y: 255 * np.where(np.clip(y, 0, 1) <= .0031308, np.clip(y, 0, 1) * 12.92, 1.055 * np.clip(y, 1e-9, 1) ** (1 / 2.4) - .055)
def lab(a): l = lin(a); x = l @ np.array([[.4124, .3576, .1805], [.2126, .7152, .0722], [.0193, .1192, .9505]]).T / np.array([.9505, 1, 1.089]); f = np.where(x > .008856, np.cbrt(x), 7.787 * x + 16 / 116); return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)
def load(p): return np.asarray(Image.open(p).convert('RGB')).astype(float)
T = load(TARGET)
def kmeans(x, k, seed=3, it=14):
    g = np.random.default_rng(seed); x = x[g.choice(len(x), min(len(x), 6000), replace=False)]; L = lab(x); c = L[g.choice(len(L), k, replace=False)]
    for _ in range(it): n = ((L[:, None] - c[None]) ** 2).sum(-1).argmin(1); c = np.array([L[n == i].mean(0) if (n == i).any() else c[i] for i in range(k)])
    return np.array([x[n == i].mean(0) for i in range(k) if (n == i).any()])
# 目標の絵の同じ所（x, y, 幅, 高さ）。窓・花・明かりの真下は、入れない
AREA = {'wall': [(892, 548, 42, 86), (1014, 566, 40, 86), (1078, 590, 12, 50), (1120, 600, 22, 34)], 'pave': [(1010, 690, 90, 30), (800, 700, 70, 40), (880, 655, 70, 30), (740, 690, 50, 30)], 'roof': [(1000, 470, 140, 60)], 'wood': [(937, 573, 76, 70)]}
def relpal(n, k):
    """目標の絵の色の組を、その場所のふつうの明るさ（暗い線を除いた平均）との比（直線の値）で返す"""
    p = np.concatenate([T[y:y + h, x:x + w].reshape(-1, 3) for x, y, w, h in AREA[n]]); y = lum(p); m = lin(p[y > np.percentile(y, 35)]).mean(0); return lin(kmeans(p, k)) / m
# ---- 原案を読む ----
class Sheet:
    """原案を、暗い線で囲まれた所（石・瓦・板）に分けて、1つずつ、幅の 1/n を1ドットとして読む（升の真ん中の中央値）"""
    def __init__(s, name, n):
        a = load(SRC / f'p4t10-{name}-codex-20270103.png'); N = a.shape[0]; Y = nd.uniform_filter(lum(a), 3); lo = np.percentile(Y, 1); th = lo + (np.percentile(Y, 50) - lo) * .30; d = nd.binary_closing(Y < th, np.ones((5, 5))); lb, _ = nd.label(nd.binary_erosion(~d, np.ones((7, 7)))); k = N / n; s.p = []; s.n = n; s.more = []
        for b in nd.find_objects(lb):
            y0, x0 = b[0].start - 3, b[1].start - 3; h, w = b[0].stop + 3 - y0, b[1].stop + 3 - x0
            if min(h, w) < N / 22 or x0 < 0 or y0 < 0 or x0 + w > N or y0 + h > N or (h > N / 4 or w > N / 3) and name != 'woodplank': continue
            H, W = int(h / k), int(w / k); q = np.array([[np.median(a[int(y0 + (y + .25) * h / H):int(y0 + (y + .75) * h / H) + 1, int(x0 + (x + .25) * w / W):int(x0 + (x + .75) * w / W) + 1].reshape(-1, 3), 0) for x in range(W)] for y in range(H)]); e = lum(q) < th; m = np.median(q[~e], 0); c = np.zeros((H, W), bool); c[:2] = c[-2:] = True; c[:, :2] = c[:, -2:] = True; q[e & c] = m * .85; s.p.append(q)   # 縁に残った目地は、石の色にする（面の中の細いひびは、残す）
        s.mean = lin(np.concatenate([q.reshape(-1, 3) for q in s.p])).mean(0); print(name, n, '切り出した数', len(s.p), '大きさ（ドット）', np.median([q.shape[0] for q in s.p]), np.median([q.shape[1] for q in s.p]))
    def take(s, g, w, h, last=[None]):
        s = next((q for q in [s] + s.more if sum(p.shape[0] >= h and p.shape[1] >= w for p in q.p) >= 6), ([s] + s.more)[-1]); return s._take(g, w, h, last)
    def _take(s, g, w, h, last):
        """w×h ドットの面。足りないときは、折り返してつなぐ。左右を、でたらめに裏返す"""
        fit = [i for i, q in enumerate(s.p) if q.shape[0] >= h * .7 and q.shape[1] >= w * .7] or sorted(range(len(s.p)), key=lambda i: -s.p[i].shape[0] * s.p[i].shape[1])[:12]; i = int(g.choice([k for k in fit if k != last[0]] or fit)); last[0] = i; q = s.p[i]
        if g.random() < .5: q = q[:, ::-1]
        ph, pw = max(0, h - q.shape[0]), max(0, w - q.shape[1]); q = np.pad(q, ((0, ph), (0, pw), (0, 0)), mode='symmetric') if ph or pw else q; y, x = int(g.integers(q.shape[0] - h + 1)), int(g.integers(q.shape[1] - w + 1)); r = lin(q[y:y + h, x:x + w]) / s.mean; l = lum(r)[..., None]; return tones(r * np.maximum(l, 1e-3) ** -.18)
def sheets(f):
    global WALL, PAVE, ROOF, WOOD; n = (92, 100, 92, 96) if f == 1 else (56, 60, 52, 60); WALL, PAVE, ROOF, WOOD = (Sheet(k, v) for k, v in zip(('wallstone', 'pavestone', 'slateroof', 'woodplank'), n)); WALL.more = [Sheet('wallstone', int(n[0] * k)) for k in (1.45, 2.0)]; PAVE.more = [Sheet('pavestone', int(n[1] * 1.45))]
def mean_of(p): a = load(TEX / p); y = lum(a); return lin(a[y >= np.percentile(y, 30)]).mean(0)   # 今の岬の絵の、目地を除いた平均（直線の値）
M = {'wall': mean_of('Cape1/cape_bld_stone.png'), 'pave': mean_of('Cape1/cape_paving.png'), 'roof': mean_of('Cape1/cape_bld_tile11_dark.png'), 'wood': mean_of('Cape1/cape_bld_beam.png'), 'door': mean_of('Cape1/cape_bld_doors.png') * 2.6, 'quoin': mean_of('Cape1/cape_quaywall.png') * np.array([1, .94, .84]) * 1.06, 'cap': mean_of('Cape1/cape_bld_cap.png') * np.array([1.08, 1, .88])}
PAL = {'wall': relpal('wall', 44), 'pave': relpal('pave', 44), 'roof': relpal('roof', 30), 'wood': relpal('wood', 30)}
def snap(r, pal, mean, pull=.88):
    """比 r（直線の値）を、目標の絵の色の組へ寄せて（pull の割合）、平均の色を掛ける → 0〜255"""
    a = gam(np.clip(r * mean, 0, 1)); b = gam(np.clip(pal * mean, 0, 1)); A, B = lab(a.reshape(-1, 3)), lab(b); k = np.array([1, 1.5, 1.5]); n = (((A[:, None] - B[None]) * k) ** 2).sum(-1).argmin(1); return a * (1 - pull) + b[n].reshape(a.shape) * pull
JOINT = {'wall': np.array([62, 37, 14.]), 'pave': np.array([66, 39, 15.]), 'roof': np.array([27, 25, 27.]), 'wood': np.array([54, 30, 10.])}   # 目標の絵の目地は、赤みの茶（色相 15〜25°）。日かげの光は青が強いので、青を引いた色にしておく
# ---- 並べ方（番号の絵）。番号が変わる所が、目地 ----
def courses(g, W, H, hs, ws, split=0., merge=0.):
    L = np.zeros((H, W), int); y = 0; n = 1; rows = []
    while y < H:
        h = int(g.choice(hs)); rest = H - y
        if rest - h < min(hs): h = rest if rest <= max(hs) + 1 else rest - min(hs)
        x0 = int(g.integers(0, max(ws))); x = 0; cells = []
        while x < W:
            w = int(g.integers(ws[0], ws[1] + 1)); left = W - x
            if left - w < ws[0]: w = left if left <= ws[1] + 2 else left - ws[0]
            xs = (x0 + x + np.arange(w)) % W; cut = h >= 10 and w >= 8 and g.random() < split; k = h // 2 + int(g.integers(0, 2)) if cut else h; L[y:y + k][:, xs] = n; n += 1
            if cut: L[y + k:y + h][:, xs] = n; n += 1
            cells.append((xs, n - 1, cut)); x += w
        rows.append((y, h, cells)); y += h
    for (y, h, cells), (y2, h2, _) in zip(rows[:-1], rows[1:]):   # 2段ぶんの、大きい石
        for xs, i, cut in cells:
            if cut or len(xs) < 9 or g.random() >= merge: continue
            under = L[y2 + h2 // 2, xs]; L[y2:y2 + h2][:, xs] = i
            for j in np.unique(under):   # 細く残った切れはしは、となりの石へ
                m = L == j; c = np.flatnonzero(m.any(0))
                if 0 < len(c) < 5: q = [v for v in np.unique(L[y2:y2 + h2, (c[0] - 1) % W]) if v != i] + [v for v in np.unique(L[y2:y2 + h2, (c[-1] + 1) % W]) if v != i]; L[m] = q[0] if q else i
    return L
def wobble(g, L, amp):
    """石の縁を、少しいびつにする（上下左右で、つながる）"""
    H, W = L.shape; n = lambda: nd.gaussian_filter(g.standard_normal((H, W)), 2.6, mode='wrap'); a, b = n(), n(); a, b = a / np.abs(a).max() * amp, b / np.abs(b).max() * amp; y, x = np.mgrid[:H, :W]; return L[np.round(y + a).astype(int) % H, np.round(x + b).astype(int) % W]
# 明るい縁の強さ（面の平均の明るさの何倍か。直線の値）と、縁を明るくする余地のために、面を暗くする割合
EDGE = {'wall': 2.6, 'pave': 1.6, 'roof': 3.4}; BODY = {'wall': .74, 'pave': .86, 'roof': .90}; WARM = np.array([1.06, 1.02, .82])
def paint(g, L, sheet, pal, mean, joint, mode, wrap=True, edge=True, tone=.13):
    """番号の絵に、石を描く。mode：wall＝上の縁に明るい線、pave＝目地は濃い線＋中間の線、縁の全周に、うすい明るい線、roof＝段の下と、たての継ぎ目に濃い線、上の縁に明るい線"""
    H, W = L.shape; up = np.roll(L, 1, 0); lf = np.roll(L, 1, 1)
    if not wrap: up[0] = -1; lf[:, 0] = L[:, 0]
    J = (L != up) | (L != lf) if mode != 'roof' else (L != np.roll(L, -1, 0)) | (L != lf); r = np.ones((H, W, 3))
    R = lambda m, dy, dx: np.roll(np.roll(m, dy, 0), dx, 1)
    for i in np.unique(L):
        m = L == i; ys, xs = np.flatnonzero(m.any(1)), np.flatnonzero(m.any(0)); oy = ox = 0
        if wrap and len(ys) and ys[-1] - ys[0] > H * .6: oy = H // 2; ys = np.flatnonzero(np.roll(m, oy, 0).any(1))
        if wrap and len(xs) and xs[-1] - xs[0] > W * .6: ox = W // 2; xs = np.flatnonzero(np.roll(m, ox, 1).any(0))
        h, w = ys[-1] - ys[0] + 1, xs[-1] - xs[0] + 1; q = sheet.take(g, w, h) * (1 + tone * g.uniform(-1, 1)); yy = (np.arange(ys[0], ys[0] + h) - oy) % H; xx = (np.arange(xs[0], xs[0] + w) - ox) % W; b = np.ix_(yy, xx); s = m[b]; r[b] = np.where(s[..., None], q, r[b])
    near = lambda m: R(m, 1, 0) | R(m, -1, 0) | R(m, 0, 1) | R(m, 0, -1)
    if mode == 'wall': c = (R(J, 1, 0) & R(J, 0, 1) | R(J, 1, 0) & R(J, 0, -1) | R(J, -1, 0) & R(J, 0, 1) | R(J, -1, 0) & R(J, 0, -1)) & ~J & (g.random((H, W)) < (.3 if BIG else .75)); J = J | c   # 角を丸く
    hi = R(J, 1, 0) & ~J if mode == 'wall' else R(L != up, 0, 0) & ~J if mode == 'roof' else None; mid = np.zeros((H, W), bool); low = R(J, -1, 0) & ~J
    if mode == 'pave': mid = (R(J, -1, 0) | R(J, 0, -1)) & ~J & (not BIG); hi = near(J | mid) & ~(J | mid)
    k = np.full((H, W), BODY[mode]); k[low & ~hi] *= .82 if mode != 'pave' else 1; k[mid] = .33
    o = snap(r * k[..., None], pal, mean)
    if edge:   # 明るい線：石ごとの色のむらを残し、少しあたたかい色で。すり減った所（2割）は、線を弱くする
        v = r[hi]; v = v * .6 + v.mean(-1, keepdims=True) * .4; w = np.where(g.random((int(hi.sum()), 1)) < .2, .7, 1.); o[hi] = gam(np.clip(v * mean * WARM * EDGE[mode] * BODY[mode] * w, 0, .93))
    o[J] = joint * (1 + .25 * g.uniform(-1, 1, (int(J.sum()), 1))); h = np.where(J, 0., np.where(mid, .5, 1.)); f = ~J & ~mid; Y = lum(o) / 255; loc = nd.median_filter(Y, 7, mode='wrap' if wrap else 'nearest'); h[f] += (.5 * (Y - loc))[f] if edge is not None else 0
    if wrap and mode != 'roof':   # 苔：目地にそって、ところどころ（1か所 4〜14ドット。まとまりを、離して置く）
        m = np.random.default_rng(H * 7 + W); y, x = np.nonzero(J); f = 2 if BIG else 1
        for q in m.choice(len(y), 24, replace=False):
            cy, cx = y[q], x[q]
            for _ in range(int(m.integers(5, 15)) // f): dy, dx = int(round(m.normal(0, 1.1 / f))), int(round(m.normal(0, 2.4 / f))); o[(cy + dy) % H, (cx + dx) % W] = np.array([[138, 140, 60], [108, 112, 48], [124, 122, 50.]])[m.integers(3)]
    return o, h
def tones(q, k=5):
    """1つの石・板の中の色を、明るさの k 段（それぞれの平均の色）へまとめる"""
    y = lum(q); e = np.quantile(y, np.arange(1, k) / k); i = np.searchsorted(e, y); o = q.copy()
    for j in range(k):
        m = i == j
        if m.any(): o[m] = q[m].mean(0)
    return o
def quant(a, n): return np.asarray(Image.fromarray(np.round(a).clip(0, 255).astype('uint8')).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE, kmeans=3).convert('RGB')).astype(float)
def normal(h, slope=2.0):
    """Pipeline/src/Normal.cs の FromHeight と同じ式（中央差分、端はつなげる、画像の上が +G）"""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5 * slope; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5 * slope; n = np.stack([-dx, dy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); return ((n + 1) * 127.5).round().clip(0, 255)
def save(n, a): Image.fromarray(np.round(a).clip(0, 255).astype('uint8')).save(OUT / f'{n}.png', optimize=True)
# ---- 木 ----
def plank(g, w, h):
    """木目が縦の板 w×h（比）"""
    p = [q for q in WOOD.p if q.shape[0] >= WOOD.n * .5] or WOOD.p; q = p[int(g.integers(len(p)))]; q = q[:, ::-1] if g.random() < .5 else q; q = q[:, 1:-1] if q.shape[1] > w + 2 else q
    while q.shape[0] < h: q = np.concatenate([q, q[::-1]], 0)
    if q.shape[1] < w: q = np.pad(q, ((0, 0), (0, w - q.shape[1]), (0, 0)), mode='symmetric')
    y, x = int(g.integers(q.shape[0] - h + 1)), int(g.integers(q.shape[1] - w + 1)); return tones(lin(q[y:y + h, x:x + w]) / WOOD.mean) * (1 + .16 * g.uniform(-1, 1))
def door(g, f, edge=True):
    W, H = 72 // f, 66 // f; r = np.ones((H, W, 3)); J = np.zeros((H, W), bool); hi = J.copy(); hgt = np.ones((H, W)); ws = ([6] * 6) * 2 if f == 1 else [4, 5, 4, 5] * 2; x = 0
    for w in ws: r[:, x:x + w] = plank(g, w, H); J[:, x + w - 1] = True; hi[0, x:x + w - 1] = True; x += w
    J[:, -1] = J[:, 0] = True; J[:, W // 2 - 1] = J[:, W // 2] = True if f == 1 else False; J[:, W // 2 - 1] = True; k = np.ones((H, W)); k[-max(1, 3 // f):] = .7; iron = np.zeros((H, W), bool); bt = max(2, 6 // f)
    for lx, out_ in ((1, 1), (W // 2 + 1, -1)):   # 左右の扉：横の桟と、鉄の帯（外から内へ）
        lw = W // 2 - 2
        for y in (H // 6, H * 3 // 4): r[y:y + bt, lx:lx + lw] = plank(g, bt, lw).transpose(1, 0, 2); J[y:y + bt, lx:lx + lw] = False; hi[y, lx:lx + lw] = True; J[y + bt, lx:lx + lw] = True; il = int(lw * .68); a = lx if out_ > 0 else lx + lw - il; t = max(1, 3 // f); iron[y + bt // 2 - t // 2:y + bt // 2 - t // 2 + t, a:a + il] = True
        hx = W // 2 - 1 - max(2, 5 // f) if out_ > 0 else W // 2 + max(2, 5 // f) - (1 if f == 1 else 0); hs = max(2, 6 // f); iron[H // 2 - hs // 2:H // 2 + hs - hs // 2, hx:hx + max(1, 3 // f)] = True
    o = snap(r * np.where(hi & edge, 2.1, k)[..., None], PAL['wood'], M['door'], .6); o[J] = JOINT['wood'] * (1 + .2 * g.uniform(-1, 1, (int(J.sum()), 1))); hgt[J] = 0; o[iron] = np.array([66, 62, 70.]) * (1 + .22 * g.uniform(-1, 1, (int(iron.sum()), 1))); e = iron & ~np.roll(iron, 1, 0); o[e] = np.array([118, 108, 108.]) if edge else o[e]; e = np.roll(iron, 1, 0) & ~iron; o[e] = JOINT['wood']; hgt[iron] = 1.3; s = np.zeros((128 // f, 128 // f, 3)) + JOINT['wood']; s[:H, :W] = o; z = np.ones(s.shape[:2]); z[:H, :W] = hgt; return s, z
# ---- 部品（角の石・土台・木の枠・棟とけらばの瓦）：面ごとに、絵の場所を1つずつ割り当てる ----
ROWS = [l.split('\t') for l in QUADS.read_text().splitlines() if l.strip()]; PART = {1: 'foot', 2: 'wood', 5: 'cap', 8: 'quoin'}; SHEETW = {1: 512, 2: 256}
def slot(g, kind, w, h, face, f, edge):
    """1つの面の絵 w×h（ドット）。face：v＝立った面（上が上）、t＝寝た面"""
    if kind == 'wood':
        tall = h >= w; q = plank(g, w, h) if tall else plank(g, h, w).transpose(1, 0, 2); k = np.ones((h, w)); a, b = (w, h) if tall else (h, w); z = np.ones((h, w))
        if a * f >= 4.5 and a >= 3:
            if tall: k[:, 0] = k[:, -1] = .30; z[:, 0] = z[:, -1] = .4
            else: k[-1] = .22; z[-1] = .4
        if edge and face == 'v' and h >= 3: k[0] = np.where(k[0] < 1, k[0] * 1.3, 1.9)
        return snap(q * k[..., None], PAL['wood'], M['wood'], .6), z
    mean = M['cap' if kind == 'cap' else 'quoin' if kind == 'quoin' else 'wall']
    if kind in ('foot', 'quoin') and (w > 24 // f or h > 18 // f) and h >= 4 // f and w >= 8 // f: L = courses(g, w, h, [h] if h <= 16 // f else [9, 10, 11] if f == 1 else [5, 6], (min(w, 10 // f), min(w, 20 // f))); return paint(g, L, WALL, PAL['wall'], mean, JOINT['wall'], 'wall', False, edge)
    q = WALL.take(g, w, h) * (1 + .15 * g.uniform(-1, 1)); k = np.ones((h, w)); z = np.ones((h, w)); J = np.zeros((h, w), bool)
    if min(w, h) * f >= 4.5 and min(w, h) >= 3:
        k *= .84; J[-1] = True; J[:, -1] = True; z[J] = 0; k[:, 0] = .6
        if kind == 'cap' and face == 't' and f == 1: k[:, 0] = .6
        if edge: k[0, :] = np.where(k[0] < 1, k[0] * 1.5, 1.95); k[0, -1] = 1
    o = snap(q * k[..., None], PAL['wall'], mean, .7); o[J] = JOINT['wall'] * (1 + .2 * g.uniform(-1, 1, (int(J.sum()), 1))); return o, z
def atlas(f, edge, seed):
    g = np.random.default_rng(seed); slots = {}; use = []
    for c in ROWS:
        s = int(c[0])
        if s not in PART: continue
        w, h, uy, ry = (float(v) for v in c[2:6]); ny = abs(float(c[7])); rot = abs(ry) > .5 and abs(uy) < .5 and PART[s] != 'cap'; a, b = (h, w) if rot else (w, h); face = 'v' if ny < .75 else 't'; n = {'foot': 1, 'wood': 4, 'cap': 9, 'quoin': 9}[PART[s]]; A, B = max(1, round(a / f)), max(1, round(b / f)); key = (PART[s], A, B, face); v = slots.setdefault(key, []); i = len(v) if len(v) < n else int(g.integers(n))
        if i == len(v): v.append(None)
        use.append((int(c[1]), key, i, rot, (ry if rot else uy) < -.01))
    todo = sorted([(k, i) for k, v in slots.items() for i in range(len(v))], key=lambda t: (-t[0][2], -t[0][1], t[0][0], t[1])); W = SHEETW[f]; x = y = mh = 0; at = {}
    for k, i in todo:
        if x + k[1] > W: x = 0; y += mh; mh = 0
        at[k, i] = (x, y); x += k[1]; mh = max(mh, k[2])
    H = int(np.ceil((y + mh) / 16) * 16); im = np.zeros((H, W, 3)) + 110; z = np.ones((H, W))
    for k, i in todo: o, h = slot(np.random.default_rng(seed + hash((PART_N[k[0]], k[1], k[2], k[3] == 'v', i)) % 99991), k[0], k[1], k[2], k[3], f, edge); X, Y = at[k, i]; im[Y:Y + k[2], X:X + k[1]] = o; z[Y:Y + k[2], X:X + k[1]] = h
    uv = []; e = .02
    for b, k, i, rot, flip in use:
        X, Y = at[k, i]; u0, u1, v0, v1 = (X + e) / W, (X + k[1] - e) / W, 1 - (Y + k[2] - e) / H, 1 - (Y + e) / H
        if flip: v0, v1 = v1, v0
        p = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)] if rot else [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]; uv.append(f'{b}\t' + '\t'.join(f'{a:.6f}' for q in p for a in q))
    return im, z, uv
PART_N = {'foot': 1, 'wood': 2, 'cap': 3, 'quoin': 4}
# ---- 全部作る ----
def build(tag, f, edge=True):
    global BIG; BIG = f > 1; sheets(f); G = lambda s: np.random.default_rng(20270103 + s); o = {}
    L = courses(G(1), 256 // f, 192 // f, [8, 9, 10, 10, 11] if f == 1 else [5, 6, 6], (7, 15) if f == 1 else (6, 9), .13 if f == 1 else 0, .10 if f == 1 else .06); o['wall'] = paint(G(2), L, WALL, PAL['wall'], M['wall'], JOINT['wall'], 'wall', True, edge)
    L = wobble(G(3), courses(G(4), 384 // f, 384 // f, [10, 11, 12, 13] if f == 1 else [5, 6, 7], (10, 19) if f == 1 else (5, 10)), 1.3 if f == 1 else .8); o['pave'] = paint(G(5), L, PAVE, PAL['pave'], M['pave'], JOINT['pave'], 'pave', True, edge)
    n = 11 if f == 1 else 6; W = 352 if f == 1 else 192; L = courses(G(6), W, n * 16, [n], (7, 12) if f == 1 else (4, 7)); o['roof'] = paint(G(7), L, ROOF, PAL['roof'], M['roof'], JOINT['roof'], 'roof', True, edge, .2)
    o['door'] = door(G(8), f, edge); im, z, uv = atlas(f, edge, 20270110); o['parts'] = (im, z)
    N = {'wall': 96, 'pave': 96, 'roof': 64, 'door': 48, 'parts': 128}; L0 = {'wall': 1}
    for k, (a, h) in o.items():
        a = quant(a, N[k])
        save(f't10_{k}_{tag}', a)
        if tag == 'a': save(f't10_{k}_{tag}_n', normal(h, 1.0 if k == 'roof' else 2.0))
        print(tag, k, a.shape[1], 'x', a.shape[0], '色', len(np.unique(np.round(a).reshape(-1, 3), axis=0)), '平均', a.reshape(-1, 3).mean(0).round())
    if edge: (UVD / f'uv_{tag}.tsv').write_text('\n'.join(uv))
    return o
if __name__ == '__main__':
    A = {'a': ('a', 1), 'b': ('b', 2), 'e': ('e', 1, False)}
    for t in sys.argv[4:] or A: build(*A[t])   # 版ごとに、別の処理で同時に作れる
