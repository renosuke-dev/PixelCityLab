# 2026-12-26 PixelCityLab（指示：Phase 4 試し6 草木を、育つ過程の計算で作る）：Claude Code が書いた。Codex の原案 5枚（SourceArt/テクスチャ原案/p4t6-*-codex-20261226.png）を、草木の絵 1枚（512×256ドット）にまとめる。
#   python make_textures.py [見本の png]
# 原案の1ドットぶんの四角の、色（背景の桃色と混ざった画素を除いた、残りの中央値）を読む（原案は 128×128ドット。縮めない・伸ばさない）。背景の桃色は透明にする。絵ごとに色の数をまとめ、彩度を下げる（絵柄仕様 3-1）。
#   左上から（px）：y 0 葉のかたまり 16個（32×32）／y 32 花のかたまり 16個／y 64 針葉樹の枝 16個（長い枝 8・正面 4・てっぺん 2・短い枝 2）／y 96 草 32個（16×32。短い 8・中 8・長い 8・花 8。根元を、ますの下の端のまん中にそろえる）
#   y 128〜：x 0 つる 4本（32×96）、その下 つるの葉と花 8個（16×32）／x 128・256・384 樹皮（今ある tree_bark_02 を、広葉樹・花の咲く木・針葉樹の色にした物。128×128）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; TEX = ROOT / 'Assets/PixelCity/Art/Textures'; OUT = TEX / 'Cape_T6'; OUT.mkdir(parents=True, exist_ok=True)
W = np.array([.2126, .7152, .0722])
def read(name, colors, sat, mix=60, need=.45):
    # 1ドットぶんの四角（まん中の 8割）のうち、背景（桃色）と、背景が混ざった画素を除いた残りが need より多ければ、そのドットを描く。色は、残りの中央値
    a = np.asarray(Image.open(SRC / f'p4t6-{name}-codex-20261226.png').convert('RGB')).astype(float); n = 128; s = a.shape[0] / n; o = np.zeros((n, n, 4))
    bg = (np.minimum(a[..., 0], a[..., 2]) - a[..., 1] > mix) & (a[..., 0] > 125) & (a[..., 2] > 125)
    for y in range(n):
        for x in range(n):
            q = np.s_[int((y + .1) * s):int((y + .9) * s) + 1, int((x + .1) * s):int((x + .9) * s) + 1]; k = ~bg[q].reshape(-1)
            if k.mean() > need: o[y, x, :3] = np.median(a[q].reshape(-1, 3)[k], 0); o[y, x, 3] = 255
    m = o[..., 3] > 0; px = o[m][:, :3]; q = Image.fromarray(px.reshape(1, -1, 3).round().astype('uint8')).quantize(colors, method=Image.Quantize.MAXCOVERAGE, kmeans=8, dither=Image.Dither.NONE).convert('RGB'); px = np.asarray(q).astype(float).reshape(-1, 3)
    l = (px @ W)[:, None]; o[m, :3] = (l + (px - l) * sat).clip(0, 255); return o
at = np.zeros((256, 512, 4)); leaf, blossom, conifer, grass, vine = read('leaf', 16, .88), read('blossom', 24, .70, 90), read('conifer', 18, .92), read('grass', 32, .90, 72, .40), read('vine', 32, .88, 45)
# 花：つぼみの黄土色は、枝の色にする。全体を、少し明るい桃色へ寄せる（夕方の光で、赤くなりすぎないように）
b = blossom[blossom[..., 3] > 0]; c = b[:, :3]; tan = (c[:, 1] > c[:, 2] + 12) & (c[:, 0] > c[:, 1]); c[tan] = (104, 62, 60); l = (c @ W)[:, None]; soft = l + (c - l) * (.62 + .30 * (l / 255)); c[~tan] = (soft * .80 + np.array([255, 226, 232]) * .20)[~tan]; b[:, :3] = c; blossom[blossom[..., 3] > 0] = b
# 草：短い草ほど、明暗を弱める（遠くから見たときに、ざらつかないように）。花の列は、そのまま
for r, k in enumerate((.30, .24, .10)): q = grass[r * 32:r * 32 + 32]; m = q[..., 3] > 0; q[m, :3] += (q[m][:, :3].mean(0) - q[m][:, :3]) * k
def cell(img, x, y, w, h, X, Y, root=False):
    c = img[y:y + h, x:x + w]; m = c[..., 3] > 0; ys, xs = np.nonzero(m); assert len(ys), (x, y); c = c[ys.min():ys.max() + 1, xs.min():xs.max() + 1]; ch, cw = c.shape[:2]
    if root: rx = np.nonzero(c[-1, :, 3])[0].mean(); ox = int(np.clip(round(w / 2 - rx - .5), 0, w - cw)); oy = h - ch
    else: ox, oy = (w - cw) // 2, (h - ch) // 2
    at[Y + oy:Y + oy + ch, X + ox:X + ox + cw] = c
for i in range(16):
    x, y = i % 4 * 32, i // 4 * 32; cell(leaf, x, y, 32, 32, i * 32, 0); cell(blossom, x, y, 32, 32, i * 32, 32); cell(conifer, x, y, 32, 32, i * 32, 64)
for i in range(32): cell(grass, i % 8 * 16, i // 8 * 32, 16, 32, i * 16, 96, True)
at[128:224, 0:128] = vine[0:96]
for i in range(8): cell(vine, i * 16, 96, 16, 32, i * 16, 224)
bark = np.asarray(Image.open(TEX / 'tree_bark_02.png').convert('RGB')).astype(float)
for k, m in enumerate([(.86, .93, .92), (.60, .58, .60), (.78, .76, .72)]): at[128:256, 128 + k * 128:256 + k * 128, :3] = (bark * m).clip(0, 255); at[128:256, 128 + k * 128:256 + k * 128, 3] = 255
im = Image.fromarray(at.round().astype('uint8'), 'RGBA'); im.save(OUT / 'tree_clump_cape_t6.png'); g = np.asarray(Image.open(TEX / 'ground_grass_02_fine.png').convert('RGB')).reshape(-1, 3).mean(0); q = grass[:32]; print('短い草の平均', q[q[..., 3] > 0][:, :3].mean(0).round(), '地面の絵の平均', g.round(), '比', (q[q[..., 3] > 0][:, :3].mean(0) / g).round(2)); print(im.size, '色', [len({tuple(c) for c in s[s[..., 3] > 0][:, :3].round().astype(int)}) for s in (leaf, blossom, conifer, grass, vine)])
if len(sys.argv) > 1: b = Image.new('RGBA', im.size, (110, 110, 118, 255)); b.alpha_composite(im); b.convert('RGB').resize((1536, 768), 0).save(sys.argv[1])
