# 2026-12-31 PixelCityLab（指示：Phase 4 段2 その2 建物）：Claude Code が書いた。岬の建物（家3軒・石の倉庫・低い建物）の絵。1マス＝128ドット（1mあたり32ドット）。
#   python make_textures.py <出力のフォルダ> [見本の png]
# 元：Codex の原案（p4d2-*-codex-20261231.png 4枚、p4t4-rooftile-codex-20261226.png、p4s1-quaywall-codex-20261226.png）。瓦の読み取りと組み直しは、試し4（Pipeline/phase4_t4/make_house_textures.py）と同じ決まり（1枚1色・4段、継ぎ目＝いちばん暗い色×0.7、上の線の強さは半分）。
#   cape_bld_tile8_slate  128×64   家1：青みの灰色の瓦 8×8（横16枚・8段。段ごとに半分ずらす。行の下の1ドットが継ぎ目）。夕方の日かげでは青く見えるので、付属の建物の瓦（cape_slate）より、灰色に寄せた
#   cape_bld_tile8_red    128×64   家2：赤茶の瓦 8×8
#   cape_bld_tile10_brown 160×80   家3：くすんだ茶の瓦 10×10
#   cape_bld_tile11_dark  176×88   倉庫：濃い青灰の瓦 11×11
#   cape_bld_tile6_dark   120×48   低い建物：濃い青灰の瓦 6×6
#   cape_bld_cap          128×16   棟とけらばの、うすい灰色の瓦（9×8 ドットの面の色）
#   cape_bld_stone        128×128  倉庫と低い建物の石積み（1段 8ドット、16段。岸壁の石の絵を、縮めて読み直し、段の順と横の位置を入れ替えた物）
#   cape_bld_plaster      96×96    しっくいの塗り壁
#   cape_bld_boards       96×96    縦の板（1枚 8ドット）
#   cape_bld_beam         96×96    柱・梁・窓の枠の木（縦の板の絵を明るくした物。板1枚ぶんを使う）
#   cape_bld_doors        128×128  扉：左上から、倉庫の両開き 72×66、家の扉ア 24×44（x 76）、扉イ 24×44（x 102）
#   cape_bld_doors_glow   128×128  扉イの小窓の明かり（発光の絵）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; OUT = Path(sys.argv[1]); OUT.mkdir(parents=True, exist_ok=True)
lum = lambda c: c @ np.array([.2126, .7152, .0722]); rng = np.random.default_rng(20261231); JOINT, HI = .70, .50
def load(n): return np.asarray(Image.open(SRC / n).convert('RGB')).astype(float)
def read(a, w, h, keep=.5):
    """原案の1ドットぶんの四角の、真ん中の色（中央値）。"""
    H, W = a.shape[:2]; o = np.zeros((h, w, 3))
    for y in range(h):
        y0, y1 = (y + .5 - keep / 2) * H / h, (y + .5 + keep / 2) * H / h; r = a[int(y0):max(int(y0) + 1, int(np.ceil(y1)))]
        for x in range(w): x0, x1 = (x + .5 - keep / 2) * W / w, (x + .5 + keep / 2) * W / w; o[y, x] = np.median(r[:, int(x0):max(int(x0) + 1, int(np.ceil(x1)))].reshape(-1, 3), 0)
    return o
def quant(a, n): return np.asarray(Image.fromarray(a.clip(0, 255).round().astype('uint8')).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')).astype(float)
def sat(a, k): l = lum(a)[..., None]; return l + (a - l) * k
# ---- 瓦：原案の1枚ずつの色を読む（試し4 と同じ） ----
def runs(m, least): e = np.flatnonzero(np.diff(np.r_[0, m.astype(int), 0])); return [(a, b) for a, b in zip(e[::2], e[1::2]) if b - a >= least]
def pieces(a, rows):
    n = a.shape[0]; L = lum(a); th = (np.percentile(L, 3) + np.percentile(L, 40)) / 2; pitch = n / rows; out = []
    for y0, y1 in runs((L < th).mean(1) < .6, pitch * .5):
        for x0, x1 in runs((L[int(y0 + (y1 - y0) * .35):int(y0 + (y1 - y0) * .8)] < th).mean(0) < .6, pitch * .35):
            if x0 < 3 or x1 > n - 3: continue
            w, h = x1 - x0, y1 - y0; q = max(3, int(pitch / 24)); out.append(dict(body=np.median(a[y0 + int(h * .22):y1 - int(h * .12), x0 + int(w * .1):x1 - int(w * .1)].reshape(-1, 3), 0), hi=np.median(a[y0 + 2:y0 + max(4, int(h * .07)), x0 + int(w * .2):x1 - int(w * .2)].reshape(-1, 3), 0), notch=[bool((L[y1 - q:y1, x0:x0 + q] < th).mean() > .4), bool((L[y1 - q:y1, x1 - q:x1] < th).mean() > .4)]))
    return out
P = pieces(load('p4t4-rooftile-codex-20261226.png'), 8)
def tones(mean, mono, wide):
    """1枚1色・4段。mono＝原案の色みを残す割合（0 なら mean の色みだけ）。wide＝4段の明るさの差（倍）。"""
    b = np.array([q['body'] for q in P]); hi = np.array([q['hi'] for q in P]); o = np.argsort(lum(b)); lab = np.empty(len(P), int); lab[o] = np.arange(len(P)) * 4 // len(P); mean = np.array(mean, float); lb = lum(b).mean(); f = mean / b.mean(0); c = []; h = []
    for i in range(4):
        cb = b[lab == i].mean(0); ch = hi[lab == i].mean(0); g = lambda v: (1 + (lum(v) / lb - 1) * wide); c.append(cb * f * mono + mean * g(cb) * (1 - mono)); h.append(ch * f * mono + mean * g(ch) * (1 - mono))
    c, h = np.clip(np.array(c), 0, 255), np.clip(np.array(h), 0, 255); return lab, np.round(c), np.round(c * (1 - HI) + h * HI), np.round(c[0] * JOINT)
def tile(s, mean, mono=0., wide=1., cols=16, rows=8):
    lab, c, hi, j = tones(mean, mono, wide); W, H = cols * s, rows * s; im = np.zeros((H, W, 3)); 
    for v in range(rows):   # v：下から数えた段
        y = H - s * (v + 1); prev = -1; first = -1
        for i in range(cols):
            while True:
                k = rng.integers(len(P)); t = lab[k]
                if t != prev and not (i == cols - 1 and t == first): break
            prev = t; first = t if i == 0 else first; x = i * s + (0 if v % 2 else s // 2)
            for yy in range(s):
                for xx in range(s): im[y + yy, (x + xx) % W] = j if yy == s - 1 or xx == s - 1 else hi[t] if yy == 0 else c[t]
            for side, kx in ((0, 0), (1, s - 2)):
                if P[k]['notch'][side]: im[y + s - 2, (x + kx) % W] = j
    return im
# 段2 その6（2027-01-02）：日没直後の光（紫がかって、緑が弱い）の下で、茶・だいだい寄りに見えるように、石を、あたたかい灰茶へ寄せる。明るさの差（石ごとのむら）は残し、色みは 55% を1つの色 to へそろえる（青みの石が、緑に見えないように）。to＝平均の色（sRGB）
def warm(a, to):
    L = lambda x: np.where(x / 255 <= .04045, x / 255 / 12.92, ((x / 255 + .055) / 1.055) ** 2.4); G = lambda x: 255 * np.where(np.clip(x, 0, 1) <= .0031308, np.clip(x, 0, 1) * 12.92, 1.055 * np.clip(x, 0, 1) ** (1 / 2.4) - .055)
    c, t = L(a), L(np.array(to, float)); m = c.reshape(-1, 3).mean(0); y = lum(c)[..., None] / lum(m); o = c * (t / m) * .45 + y * t * .55
    return np.round(G(o))
out = {'cape_bld_tile8_slate': tile(8, (0x68, 0x6C, 0x76), 0, 1.1), 'cape_bld_tile8_red': tile(8, (0xB2, 0x56, 0x3E), .35, 1.05), 'cape_bld_tile10_brown': tile(10, (0x88, 0x6E, 0x5A), .15, 1.1), 'cape_bld_tile11_dark': tile(11, (0x52, 0x56, 0x60), 0, 1.15), 'cape_bld_tile6_dark': tile(6, (0x52, 0x56, 0x60), 0, .85, 20)}
cap = np.zeros((16, 128, 3)); base = np.array([0x9A, 0x90, 0x86], float)
for y in range(0, 16, 8):
    prev = -1
    for x in range(0, 128, 8):
        t = rng.choice([k for k in range(4) if k != prev]); prev = t; c = base * (.80, .92, 1.04, 1.16)[t]; cap[y:y + 8, x:x + 8] = c; cap[y, x:x + 8] = c * 1.14; cap[y + 7, x:x + 8] = c * .72; cap[y:y + 8, x + 7] = c * .72
out['cape_bld_cap'] = cap
# ---- 石積み：岸壁の原案（8段）を、1段 8ドットで読み直し、段を入れ替えて 16段・128ドット幅に ----
q = quant(read(load('p4s1-quaywall-codex-20261226.png'), 64, 64), 26); q = np.clip(sat(q, .95) * np.array([1.22, 1.17, 1.08]), 0, 255); st = np.zeros((128, 128, 3)); order = [0, 3, 6, 1, 4, 7, 2, 5, 3, 0, 5, 7, 1, 6, 4, 2]
for k, r in enumerate(order): st[k * 8:k * 8 + 8] = np.roll(np.tile(q[r * 8:r * 8 + 8], (1, 2, 1)), int(rng.integers(0, 64)), 1)
out['cape_bld_stone'] = warm(st, (200, 166, 119))
pl = read(load('p4d2-plaster-codex-20261231.png'), 96, 96); dk = lum(pl) < 185; a1, a2 = pl.copy(), pl.copy(); a1[dk] = np.median(pl[~dk], 0); a2[~dk] = np.median(pl[dk], 0); out['cape_bld_plaster'] = np.where(dk[..., None], quant(a2, 10), quant(a1, 12))   # はがれた所の石は、色の数を別に取る（まとめると、1色につぶれる）
bd = quant(read(load('p4d2-boards-codex-20261231.png'), 96, 96), 24); out['cape_bld_boards'] = bd * 1.12; out['cape_bld_beam'] = np.clip(bd * np.array([1.42, 1.38, 1.32]), 0, 255)
# ---- 扉 ----
big = quant(read(load('p4d2-bigdoor-codex-20261231.png'), 72, 66), 24); hd = load('p4d2-housedoor-codex-20261231.png'); w = hd.shape[1]; a = quant(read(hd[:, :int(w * .487)], 24, 44), 18); b = quant(read(hd[:, int(w * .503):], 24, 44), 20)
d = np.zeros((128, 128, 3)) + np.array([0x4A, 0x30, 0x22]); lit = (b[..., 0] > 235) & (b[..., 1] > 140) & (b[..., 2] < 130); lit[:4] = False; d[:66, :72] = big * 1.25; d[:44, 76:100] = a * 1.35; d[:44, 102:126] = np.where(lit[..., None], b, b * 1.15); d = d.clip(0, 255); out['cape_bld_doors'] = d; g = np.zeros((128, 128, 3)); g[:44, 102:126][lit] = [255, 186, 104]; out['cape_bld_doors_glow'] = g; print('小窓の点', lit.sum())
for k, v in out.items(): Image.fromarray(np.round(v).clip(0, 255).astype('uint8')).save(OUT / f'{k}.png'); print(k, v.shape[1], 'x', v.shape[0], '色', len(np.unique(np.round(v).reshape(-1, 3), axis=0)), '平均', v.reshape(-1, 3).mean(0).round())
if len(sys.argv) > 2:
    o = Image.new('RGB', (1580, 1000), (30, 30, 40)); x = y = m = 0
    for k, v in out.items():
        i = Image.fromarray(np.round(v).clip(0, 255).astype('uint8')); i = i.resize((i.width * 3, i.height * 3), 0)
        if x + i.width > 1580: x = 0; y += m + 6; m = 0
        o.paste(i, (x, y)); x += i.width + 6; m = max(m, i.height)
    o.save(sys.argv[2])
