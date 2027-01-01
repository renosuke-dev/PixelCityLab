# 2026-12-26 PixelCityLab（指示：Phase 4 段1 その1 土台）：Claude Code が書いた。Codex の原案 6枚（SourceArt/テクスチャ原案/p4s1-*-codex-20261226.png）を、1マス＝128ドットの絵に組み直す。
#   python make_textures.py <出力のフォルダ> [見本の png]
# 原案の1ドットぶんの四角の、真ん中の色（中央値）を読み、色の数をまとめる。
#   cape_rock          1024×704  岩のかたまり：12種 × 幅 5通り（24〜48）× 高さ 3通り（40・50・60）を、50×66 の格子に並べた物。大きさは縮めず、真ん中を切り詰めて合わせる（まわりの割れ目と、上の明るい線が、どの大きさでも残る）。y=600 から、横の暗い面 8枚（48×62）、y=664 から、段の上の面 16枚（48×32。半分は、こけ）
#   grass_tuft_cape_fringe 128×128  崖の上の縁から垂れる草 4段（1段 32ドット。背景は透明）
#   cape_paving        130×130   岸壁の敷石（10列）
#   cape_quaywall      96×96     石垣（8段。1段 12ドット）。cape_step は、色を変える前の、同じ絵（階段の段）
#   cape_section       96×34     台の断面（橙の土・濃い土・岩）
#   cape_lhwall / cape_lhred  96×96  灯台の壁（12段。1段 8ドット）と、赤い帯
#   cape_slate         128×64    付属の建物と灯台の屋根の瓦（試し4 の瓦の絵の色ちがい）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; TEX = ROOT / 'Assets/PixelCity/Art/Textures'; OUT = Path(sys.argv[1]); OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(20261226); lum = lambda c: c @ np.array([.2126, .7152, .0722])
def read(name, w, h, keep=.5):
    a = np.asarray(Image.open(SRC / f'p4s1-{name}-codex-20261226.png').convert('RGB')).astype(float); H, W = a.shape[:2]; o = np.zeros((h, w, 3))
    for y in range(h):
        y0, y1 = (y + .5 - keep / 2) * H / h, (y + .5 + keep / 2) * H / h; r = a[int(y0):max(int(y0) + 1, int(np.ceil(y1)))]
        for x in range(w): x0, x1 = (x + .5 - keep / 2) * W / w, (x + .5 + keep / 2) * W / w; o[y, x] = np.median(r[:, int(x0):max(int(x0) + 1, int(np.ceil(x1)))].reshape(-1, 3), 0)
    return o
def quant(a, n): return np.asarray(Image.fromarray(a.clip(0, 255).round().astype('uint8')).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')).astype(float)
def sat(a, k): l = lum(a)[..., None]; return l + (a - l) * k
# 段2 その6（2027-01-02）：日没直後の光（紫がかって、緑が弱い）の下で、茶・だいだい寄りに見えるように、石を、あたたかい灰茶へ寄せる。明るさの差（石ごとのむら）は残し、色みは 55% を1つの色 to へそろえる（青みの石が、緑に見えないように）。to＝平均の色（sRGB）
def warm(a, to):
    L = lambda x: np.where(x / 255 <= .04045, x / 255 / 12.92, ((x / 255 + .055) / 1.055) ** 2.4); G = lambda x: 255 * np.where(np.clip(x, 0, 1) <= .0031308, np.clip(x, 0, 1) * 12.92, 1.055 * np.clip(x, 0, 1) ** (1 / 2.4) - .055)
    c, t = L(a), L(np.array(to, float)); m = c.reshape(-1, 3).mean(0); y = lum(c)[..., None] / lum(m); o = c * (t / m) * .45 + y * t * .55
    return np.round(G(o))
out = {}
# ---- 岩 ----
r = read('cliffrock', 192, 192); chunk = []
for j in range(3):
    for i in range(4):
        c = quant(r[j * 64:(j + 1) * 64, i * 48:(i + 1) * 48], 12); m = c.reshape(-1, 3).mean(0); chunk.append(sat(c, .62) if m[2] > m[1] + 2 else sat(c, .92))
crack = np.array([0x38, 0x2C, 0x2A], float); atlas = np.zeros((704, 1024, 3)) + crack; WS, HS = (24, 30, 36, 42, 48), (40, 50, 60)
def fit(c, w, h): a, b = w // 2, h // 3; c = np.concatenate([c[:, :a], c[:, 48 - (w - a):]], 1); return np.concatenate([c[:b], c[64 - (h - b):]], 0)
def put(a, x, y): h, w = a.shape[:2]; p = np.pad(a, ((1, 1), (1, 1), (0, 0)), 'edge'); atlas[y:y + h + 2, x:x + w + 2] = p
for k in range(180): t, s = divmod(k, 15); y, x = divmod(k, 20); put(fit(chunk[t], WS[s % 5], HS[s // 5]), x * 50, y * 66)
for k in range(8): c = chunk[(k * 5) % 12]; put(np.concatenate([c[3:61, 24:45], c[3:61, 3:30]], 1) * .66, k * 50, 600)
moss = [np.array(v, float) for v in ((0x45, 0x6B, 0x2C), (0x5F, 0x8A, 0x34), (0x7F, 0xA6, 0x3C))]
def blob(h, w, s):   # なめらかな、まだら（0〜1）
    g = rng.random((h // s + 2, w // s + 2)); y, x = np.mgrid[0:h, 0:w] / s; i, j = y.astype(int), x.astype(int); u, v = y - i, x - j; u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v); return g[i, j] * (1 - u) * (1 - v) + g[i + 1, j] * u * (1 - v) + g[i, j + 1] * (1 - u) * v + g[i + 1, j + 1] * u * v
for k in range(16):
    c = chunk[(k * 7) % 12][16:48, 0:48].copy(); c[:, :3] = c[:, 3:6]; c[:, 45:] = c[:, 42:45]; c = c * 1.10
    if k % 2: b = blob(32, 48, 7); c[b > .52] = moss[0]; c[b > .60] = moss[1]; c[b > .74] = moss[2]
    put(c[:, :], k * 50, 664) if k * 50 + 50 <= 1024 else None
out['cape_rock'] = atlas
# ---- 草の縁 ----
g = read('cliffgrass', 128, 128, .4); key = (g[..., 0] > 150) & (g[..., 2] > 150) & (g[..., 1] < 110); gq = quant(np.where(key[..., None], [0x33, 0x52, 0x2A], g), 28); out['grass_tuft_cape_fringe'] = np.dstack([gq, np.where(key, 0, 255)])
# ---- 敷石・石垣・断面・灯台 ----
out['cape_paving'] = warm(quant(read('paving', 130, 130), 28), (178, 150, 107)); out['cape_step'] = quant(read('quaywall', 96, 96), 28); out['cape_quaywall'] = warm(out['cape_step'], (163, 137, 99))   # cape_step：階段の段だけ、前の色のまま
s = read('section', 96, 96); s = np.concatenate([s[23:34], s[47:58], s[71:83]], 0); s[:11] = sat(s[:11], .55) * .72; s[11:22] = sat(s[11:22], .7) * .82; out['cape_section'] = quant(s, 24)
w = quant(read('lhwall', 96, 96), 24); out['cape_lhwall'] = w; l = lum(w) / lum(w).max(); red = np.clip(np.array([0xA2, 0x30, 0x30]) * (l[..., None] ** 1.15) * 1.02, 0, 255); joint = l < .62; red[joint] = [0x5E, 0x22, 0x22]; out['cape_lhred'] = quant(red, 16)
t = np.asarray(Image.open(TEX / 'DensitySample2/ds2_roof_tile.png').convert('RGB')).astype(float); l = lum(t); out['cape_slate'] = np.clip(np.array([0x5C, 0x66, 0x7C]) * (l / l.mean())[..., None], 0, 255)
for k, v in out.items(): Image.fromarray(np.round(v).clip(0, 255).astype('uint8')).save(OUT / f'{k}.png'); print(k, v.shape[1], 'x', v.shape[0], '色', len(np.unique(v[..., :3].reshape(-1, 3), axis=0)), '平均', v[..., :3].reshape(-1, 3).mean(0).round())
if len(sys.argv) > 2:
    o = Image.new('RGB', (1540, 1400), (200, 60, 200)); o.paste(Image.fromarray(atlas.astype('uint8')).crop((0, 0, 512, 200)).resize((1536, 600), 0), (0, 0)); o.paste(Image.fromarray(atlas.astype('uint8')).crop((0, 598, 512, 700)).resize((1024, 204), 0), (0, 606)); x = 0
    for k in ('grass_tuft_cape_fringe', 'cape_paving', 'cape_quaywall', 'cape_lhwall', 'cape_lhred'): i = Image.fromarray(np.round(out[k]).astype('uint8')); i = i.resize((i.width * 2 + i.width // 2, i.height * 2 + i.height // 2), 0); o.paste(i, (x, 820), i if i.mode == 'RGBA' else None); x += i.width + 6
    i = Image.fromarray(out['cape_section'].astype('uint8')); i = Image.fromarray(np.tile(np.asarray(i), (1, 3, 1))); o.paste(i.resize((i.width * 4, i.height * 4), 0), (0, 1160)); i = Image.fromarray(out['cape_slate'].astype('uint8')); o.paste(i.resize((384, 192), 0), (1156, 1160)); o.save(sys.argv[2])
