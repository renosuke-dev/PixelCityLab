# 2026-12-24 PixelCityLab（指示：Phase 2 森の入口を作り直す）：Claude Code が書いた。森の山道の絵（1m＝32ドット）。
#   python make_trail_textures.py <出力のフォルダ（Art/Textures/SeaTown）> [見本の png]
# 元：土は Codex の原案（SourceArt/テクスチャ原案/trail-dirt-codex-20261224.png。1ドット 約8画素）。落ち葉は、今ある森の地面の絵（sea_forest_floor.png）、小石は sea_gravel.png。
#   sea_trail_dirt   128×128  踏み固めた土（くり返し。階段の踏み面）
#   sea_trail_strip  512×128  道の帯（横＝道に沿って 16m のくり返し、縦＝道の幅の向き 4m。まん中が道の中心）。まん中の土が明るく、縁へ、落ち葉と小石が混ざって、透けて消える
#   sea_trail_fade   320×128  見晴らし台への道の始めの 10m（右へ行くほど、細くなって消える）
#   sea_trail_patch  128×128  踊り場・小屋の前の平らな所（まわりは、同じように消える）
# 道の幅の式 half(u) は、Unity の SeasideTrail.HalfW と同じ（地面を平らに切り込む幅）。
import sys, math
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; sys.path.insert(0, str(ROOT / 'Pipeline/detail_trial')); sys.dont_write_bytecode = True
import make_textures4 as t4
OUT = Path(sys.argv[1]); SEA = ROOT / 'Assets/PixelCity/Art/Textures/SeaTown'
def half(m): return .93 + .10 * math.sin(2 * math.pi * m / 16 + .6) + .06 * math.sin(2 * math.pi * 3 * m / 16 + 2.0)
# ---- 土：原案のドットを読み取り、16色へ。上下左右に巻く ----
a = np.asarray(Image.open(ROOT / 'SourceArt/テクスチャ原案/trail-dirt-codex-20261224.png').convert('RGB')).astype(float); n = round(a.shape[0] / 7.98); s = a.shape[0] / n; c = ((np.arange(n) + .5) * s).astype(int)
px = np.median(np.stack([a[np.ix_(np.clip(c + i, 0, a.shape[0] - 1), np.clip(c + j, 0, a.shape[1] - 1))] for i in (-2, 0, 2) for j in (-2, 0, 2)]), 0)[10:146, 10:146]
ix, pal = t4.kmeans(px, 14); ix = t4.wrap(t4.wrap(t4.clean(ix), pal), pal, axis=0); dirt = pal[ix].astype(int); assert dirt.shape == (128, 128, 3), dirt.shape
floor = np.asarray(Image.open(SEA / 'sea_forest_floor.png').convert('RGB')).astype(int); grav = np.asarray(Image.open(SEA / 'sea_gravel.png').convert('RGB')).astype(int)
rng = np.random.default_rng(20261224)
def noise(h, w, cell, wrapx=True):
    """なめらかなむら（0〜1）。横は、くり返す。"""
    gh, gw = h // cell + 2, w // cell; g = rng.random((gh, gw + 1)); g[:, -1] = g[:, 0] if wrapx else g[:, -1]
    y, x = np.mgrid[0:h, 0:w] / cell; j, i = y.astype(int), np.minimum(x.astype(int), gw - 1); f = lambda t: t * t * (3 - 2 * t); ty, tx = f(y - j), f(np.clip(x - i, 0, 1))
    return (g[j, i] * (1 - tx) + g[j, i + 1] * tx) * (1 - ty) + (g[j + 1, i] * (1 - tx) + g[j + 1, i + 1] * tx) * ty
def tone(rgb, k): return np.clip(np.round(rgb * k), 0, 255).astype(int)
def compose(h, w, edge, wrapx=True):
    """edge(y, x)：道の縁までの距離（ドット。正＝道の中）。"""
    y, x = np.mgrid[0:h, 0:w]; d = edge(y, x); big, mid, sm = noise(h, w, 32, wrapx), noise(h, w, 8, wrapx), noise(h, w, 4, wrapx); T = lambda t, ox=0, oy=0: t[(y + oy) % 128, (x + ox) % 128]
    e = d + (mid - .5) * 20 + (sm - .5) * 9 + (noise(h, w, 16, wrapx) - .5) * 10; rgb = T(dirt).copy()
    lit = np.where(d + (big - .5) * 14 > 15, 1.13, np.where(d + (big - .5) * 14 > 7, 1.0, .86)); rgb = tone(rgb, lit[..., None])                  # まん中ほど、踏まれて明るい（段は 3つ）
    leaf = (e < 6) & (mid * .55 + sm * .45 > .47); peb = (e < 9) & (e > -4) & (noise(h, w, 8, wrapx) > .70); rgb = np.where(peb[..., None], T(grav, 17, 40), rgb); rgb = np.where(leaf[..., None], T(floor, 40, 13), rgb)
    on = (e > 0) | (leaf & (e > -9)) | (peb & (e > -5)); out = np.dstack([rgb, np.where(on, 255, 0)]).astype('uint8')
    nb = sum(np.roll(on, q, (0, 1)).astype(int) for q in ((1, 0), (-1, 0), (0, 1), (0, -1))); out[..., 3] = np.where(on & (nb == 0), 0, np.where(~on & (nb == 4), 255, out[..., 3])); return out   # 1ドットだけの点・穴は、なくす
strip = compose(128, 512, lambda y, x: np.vectorize(half)(x / 32) * 32 - np.abs(y + .5 - 64)); strip[[0, 1, -1, -2], :, 3] = 0
fade = compose(128, 320, lambda y, x: np.vectorize(half)(x / 32) * 32 * (1 - np.clip((x - 90) / 225, 0, 1) ** 1.3 * 1.25) - np.abs(y + .5 - 64), False); fade[[0, 1, -1, -2], :, 3] = 0; fade[:, -3:, 3] = 0
patch = compose(128, 128, lambda y, x: 50 + 4 * np.sin(np.arctan2(y - 64, x - 64) * 3 + 1) - np.hypot(y + .5 - 64, x + .5 - 64), False); patch[[0, 1, -1, -2], :, 3] = 0; patch[:, [0, 1, -1, -2], 3] = 0
for nme, im in (('sea_trail_dirt', dirt.astype('uint8')), ('sea_trail_strip', strip), ('sea_trail_fade', fade), ('sea_trail_patch', patch)): Image.fromarray(im).save(OUT / f'{nme}.png'); print(nme, im.shape, 'opaque %.2f' % (im[..., 3] > 0).mean() if im.shape[2] == 4 else '')
if len(sys.argv) > 2:
    g = Image.new('RGB', (1040, 4 * 270), (70, 90, 50)); fl = Image.fromarray(np.tile(floor, (10, 10, 1)).astype('uint8')).crop((0, 0, 520, 540)); base = fl.copy(); base.paste(Image.fromarray(strip), (4, 4), Image.fromarray(strip)); base.paste(Image.fromarray(fade), (4, 140), Image.fromarray(fade)); base.paste(Image.fromarray(patch), (340, 140), Image.fromarray(patch)); base.paste(Image.fromarray(dirt.astype('uint8')), (4, 280)); base.resize((1560, 1230), 0, (0, 0, 520, 410)).save(sys.argv[2])
