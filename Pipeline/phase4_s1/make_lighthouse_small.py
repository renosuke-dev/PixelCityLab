# 2026-12-31 PixelCityLab（指示：Phase 4 段1 その5 の D3）：Claude Code が書いた。灯台の石を、目標の絵に近い大きさへ。前と同じ原案（p4s1-lhwall、p4s1-quaywall）から、小さいドット数で切り出し直す。
#   python make_lighthouse_small.py <出力のフォルダ>
#   cape_lhwall_s / cape_lhred_s  72×72  灯台の壁（12段。1段 6ドット。前は 8）と、赤い帯。目標の絵の壁は、目地がほとんど見えない（白く塗った面に、小さいかけ）ので、目地の色を、石の色へ寄せる
#   cape_lhfoot_s                 48×48  灯台の足もとの石（8段。1段 6ドット。前は 12）
import sys
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]; SRC = ROOT / 'SourceArt/テクスチャ原案'; OUT = Path(sys.argv[1]); lum = lambda c: c @ np.array([.2126, .7152, .0722])
def read(name, w, h, keep=.5):
    a = np.asarray(Image.open(SRC / f'p4s1-{name}-codex-20261226.png').convert('RGB')).astype(float); H, W = a.shape[:2]; o = np.zeros((h, w, 3))
    for y in range(h):
        for x in range(w): o[y, x] = np.median(a[int((y + .5 - keep / 2) * H / h):int(np.ceil((y + .5 + keep / 2) * H / h)), int((x + .5 - keep / 2) * W / w):int(np.ceil((x + .5 + keep / 2) * W / w))].reshape(-1, 3), 0)
    return o
def quant(a, n): return np.asarray(Image.fromarray(a.clip(0, 255).round().astype('uint8')).quantize(n, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')).astype(float)
w = read('lhwall', 72, 72); l = lum(w); joint = l < .74 * np.median(l); keep = np.random.default_rng(20261231).random(joint.shape) < .30   # 目地：3割は、かけとして残し、ほかは、石の色へ 85% 寄せる
stone = np.median(w[~joint], 0); soft = joint & ~keep; w[soft] = w[soft] * .15 + stone * .85; w[~(joint & keep)] = stone + (w[~(joint & keep)] - stone) * .5   # 石ごとの色の差も、半分に
print('目地', round(float(joint.mean()), 3), '残した', round(float((joint & keep).mean()), 3))
w = quant(w, 24); l = lum(w) / lum(w).max(); red = np.clip(np.array([0xA2, 0x30, 0x30]) * (l[..., None] ** 1.15) * 1.02, 0, 255); red[joint & keep] = [0x5E, 0x22, 0x22]
for k, v in {'cape_lhwall_s': w, 'cape_lhred_s': quant(red, 16), 'cape_lhfoot_s': quant(read('quaywall', 48, 48), 24)}.items(): Image.fromarray(np.round(v).clip(0, 255).astype('uint8')).save(OUT / f'{k}.png'); print(k, v.shape[:2], v.reshape(-1, 3).mean(0).round())
