# 2026-12-31 PixelCityLab（指示：Phase 4 段2 その3 港の物）：Claude Code が書いた。岬の港の物（桟橋・階段の壁）の絵。1マス＝128ドット（1mあたり32ドット）。
#   python make_textures.py <出力のフォルダ> [見本の png]
# 元：Codex の原案（p4d2-boards-codex-20261231.png〔岬の、古い縦の板。その2 で使った物〕、p4d3-rope-codex-20261231.png）。防波堤と階段の壁の石は、岸壁の絵（cape_quaywall.png）を、そのまま使う。
#   cape_har_plank  120×120  桟橋の床板・梁：縦の板 12枚、1枚 10ドット（左の 9ドットが板、右の 1ドットが継ぎ目。形の側は、板の 9ドットだけを使う）
#   cape_har_pile    64×64   杭：板の継ぎ目を外した木肌（縦）。板ごとの明るさの差は、半分に弱める。海の中の杭にも使う（正方形にしてある）
#   cape_har_end     16×16   杭の頭（切り口の輪）。計算で描く
#   cape_har_rope    32×32   杭に巻いたロープ（1本 4ドット、8本）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; OUT = Path(sys.argv[1]); OUT.mkdir(parents=True, exist_ok=True)
lum = lambda c: c @ np.array([.2126, .7152, .0722])
def load(n): return np.asarray(Image.open(SRC / n).convert('RGB')).astype(float)
def read(a, w, h, keep=.5):
    """原案の1ドットぶんの四角の、真ん中の色（中央値）。"""
    H, W = a.shape[:2]; o = np.zeros((h, w, 3))
    for y in range(h):
        y0, y1 = (y + .5 - keep / 2) * H / h, (y + .5 + keep / 2) * H / h; r = a[int(y0):max(int(y0) + 1, int(np.ceil(y1)))]
        for x in range(w): x0, x1 = (x + .5 - keep / 2) * W / w, (x + .5 + keep / 2) * W / w; o[y, x] = np.median(r[:, int(x0):max(int(x0) + 1, int(np.ceil(x1)))].reshape(-1, 3), 0)
    return o
def quant(a, n): return np.asarray(Image.fromarray(a.clip(0, 255).round().astype('uint8')).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')).astype(float)
out = {}; src = load('p4d2-boards-codex-20261231.png')
bd = quant(read(src, 120, 120), 28); out['cape_har_plank'] = np.clip(bd * np.array([1.40, 1.36, 1.30]), 0, 255)
# 杭：原案の板 12枚から、継ぎ目と、その隣を外した 6列ずつをつなぐ。板ごとの明るさを、全体の平均へ半分寄せる
p8 = read(src, 96, 96); mean = np.median(p8.reshape(-1, 3), 0); cols = []
for k in (0, 1, 3, 5, 6, 7, 8, 9, 10, 11, 2):
    c = p8[:, k * 8 + 1:k * 8 + 7]; cols.append(c * (.45 + .55 * mean / np.median(c.reshape(-1, 3), 0)))
pile = np.concatenate(cols, 1)[:, :64]; dark = lum(pile) < 62; pile[dark] = pile[dark] * .4 + mean * .45; pile = quant(pile[8:72], 18); out['cape_har_pile'] = np.clip(pile * np.array([1.26, 1.20, 1.12]), 0, 255)
yy, xx = np.mgrid[0:16, 0:16] - 7.5; r = np.hypot(xx, yy) + .5 * np.sin(np.arctan2(yy, xx) * 3); ring = np.floor(r / 1.6).astype(int) % 2; light, deep = np.array([0xC8, 0x9A, 0x6A], float), np.array([0xA8, 0x7A, 0x50], float); end = np.where(ring[..., None] == 0, light, deep); end[r > 5.6] = [0x86, 0x5E, 0x40]; end[(np.abs(xx + yy * .2) < .6) & (yy > 0) & (r < 5)] = [0x70, 0x4C, 0x34]; out['cape_har_end'] = end
f = SRC / 'p4d3-rope-codex-20261231.png'
if f.exists(): out['cape_har_rope'] = quant(read(load(f.name), 32, 32, .4), 16)
for k, v in out.items(): Image.fromarray(np.round(v).clip(0, 255).astype('uint8')).save(OUT / f'{k}.png'); print(k, v.shape[1], 'x', v.shape[0], '色', len(np.unique(np.round(v).reshape(-1, 3), axis=0)), '平均', v.reshape(-1, 3).mean(0).round())
if len(sys.argv) > 2:
    o = Image.new('RGB', (1500, 620), (30, 30, 40)); x = 0
    for k, v in out.items(): i = Image.fromarray(np.round(v).clip(0, 255).astype('uint8')); z = 5 if i.width > 40 else 8; o.paste(i.resize((i.width * z, i.height * z), 0), (x, 0)); x += i.width * z + 8
    o.save(sys.argv[2])
