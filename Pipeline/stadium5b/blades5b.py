# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その5b 芝に、風で揺れる草の板）：Claude Code が書いた。
# 競技場の芝の上の、低い草の板の絵を、計算で作る（同じ命令で、同じ物が出る。乱数の種を固定）。
#   python Pipeline/stadium5b/blades5b.py --out <新しいフォルダ>
# 出す物（1m＝64ドット。Point。今あるファイルは上書きしない。新しい名前）：
#   sea2_turfblade5b.png  64×32。下から 0〜6 行＝低い板 4つ（16×7 ドット＝幅 0.25m・高さ 0.109m）、16〜27 行＝やや高い板 4つ（16×12＝幅 0.25m・高さ 0.1875m）。
#                         葉は、1本ずつの細い筋（根元の 1/3 は 2ドット、上は 1ドット）。先は、数本に分かれて見える（葉の先どうしの間を空ける）。輪郭の線は付けない。
#                         色は、芝の絵 sea2_turf5.png の 5つの段の色だけ（暗い段 0 〜 明るい段 4）。根元ほど暗い段、先ほど明るい段（上下の明暗。光の向きの陰影は描かない）。
#                         低い板・やや高い板、それぞれの葉の色の平均（光の強さ）を、芝の絵の平均と同じにする（±0.5%）。シェーダーが、根元の位置の芝と同じ倍率を掛ける。
#   blades5b.json          数字（段の色、段の割合、平均の色）。
"""Turf blade sheet for stadium step 5b. Deterministic. Writes into a fresh --out only."""
import argparse, json
from pathlib import Path
import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument('--out', required=True)
ap.add_argument('--root', default=str(Path(__file__).resolve().parents[2]))
args = ap.parse_args()
out = Path(args.out).resolve(); out.mkdir(parents=True, exist_ok=True)
NAMES = ['sea2_turfblade5b.png', 'blades5b.json']
if any((out / n).exists() for n in NAMES): raise FileExistsError('Choose a fresh --out directory')
TEX = Path(args.root) / 'Assets/PixelCity/Art/Textures/Seaside2'

def srgb2lin(c): c = np.asarray(c, float) / 255.0; return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def luma(a): a = np.asarray(a, float); return 0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2]

# ---- 芝の段の色（暗い順）と、芝の絵の平均（光の強さ） ----
turf = np.asarray(Image.open(TEX / 'sea2_turf5.png').convert('RGB')).astype(float)
cols, counts = np.unique(turf.reshape(-1, 3), axis=0, return_counts=True)
order = np.argsort(luma(cols)); PAL = cols[order].astype(int); SHARE = counts[order] / counts.sum()
assert len(PAL) == 5, f'芝の段の色が 5つでない：{len(PAL)}'
TURF_LIN = srgb2lin(turf.reshape(-1, 3)).mean(0)

W, SHEET_W, SHEET_H = 16, 64, 32
SETS = {'low': {'h': 7, 'row': 0, 'seed': 520}, 'tall': {'h': 12, 'row': 16, 'seed': 521}}

def leaves(rng, H):
    """1つの板の葉（段の番号。−1＝透明）。y＝0 が根元（下）。"""
    c = np.full((H, W), -1, int)
    n = int(rng.integers(4, 7))                                  # 4〜6本
    xs = np.sort(rng.choice(np.arange(1, W - 2), size=n, replace=False))
    tall_ones = set(rng.choice(n, size=2, replace=False).tolist())  # 2本は、板の高さいっぱい（またはその 1ドット下）
    for i in rng.permutation(n):
        hL = H - int(rng.integers(0, 2)) if i in tall_ones else int(round(H * rng.uniform(0.5, 0.9)))
        hL = max(3, min(H, hL))
        lean = int(rng.choice([-1, 0, 1])); bend_from = int(round(hL * rng.uniform(0.45, 0.7)))
        shift = int(rng.choice([-1, 0, 0, 1]))                    # 葉ごとの明るさのちがい（段 ±1）
        x0 = int(xs[i])
        for y in range(hL):
            dx = lean * ((y - bend_from) // 2 + 1) if (lean != 0 and y >= bend_from) else 0
            x = x0 + dx
            wdt = 2 if y < max(1, int(hL * 0.34)) else 1
            t = y / max(hL - 1, 1)
            st = 1 if t < 0.3 else (2 if t < 0.72 else 3)
            if y == hL - 1 and rng.random() < 0.5: st = 4 if st == 3 else st + 1
            st = int(np.clip(st + shift, 0, 4))
            for xx in range(x, x + wdt):
                if 0 <= xx < W: c[H - 1 - y, xx] = st          # 絵の行は上から
    return c

def mean_lin(cells):
    px = np.concatenate([PAL[c[c >= 0]] for c in cells]); return srgb2lin(px).mean(0), px.shape[0]

sheet = np.zeros((SHEET_H, SHEET_W, 4), np.uint8)
info = {'palette': ['%02X%02X%02X' % tuple(p) for p in PAL], 'turf_shares': [round(float(s), 4) for s in SHARE],
        'turf_mean_lin': [round(float(x), 5) for x in TURF_LIN], 'dots_per_m': 64, 'sets': {}}
for name, S in SETS.items():
    rng = np.random.default_rng(S['seed']); H = S['h']
    cells = [leaves(rng, H) for _ in range(4)]
    # 平均（光の強さ。緑の成分で見る）を、芝の平均に合わせる：ずれている間、根元から遠すぎない画素の段を 1つずつ動かす（2,000回まで）
    target = TURF_LIN[1]
    for it in range(2000):
        m, npx = mean_lin(cells); r = m[1] / target
        if abs(r - 1) < 0.005: break
        up = r < 1
        ci = int(rng.integers(0, 4)); c = cells[ci]
        ys, xs_ = np.nonzero((c >= 0) & ((c < 4) if up else (c > 0)))
        if len(ys) == 0: continue
        k = int(rng.integers(0, len(ys))); c[ys[k], xs_[k]] += 1 if up else -1
    m, npx = mean_lin(cells)
    allc = np.concatenate([c[c >= 0] for c in cells])
    info['sets'][name] = {'cell_dots': [W, H], 'size_m': [W / 64, round(H / 64, 4)], 'leaf_pixels': int(npx), 'iterations': it,
                          'mean_lin': [round(float(x), 5) for x in m], 'ratio_to_turf': [round(float(m[i] / TURF_LIN[i]), 4) for i in range(3)],
                          'step_shares': [round(float((allc == s).mean()), 4) for s in range(5)]}
    for v, c in enumerate(cells):
        y0 = SHEET_H - S['row'] - H                                # 絵の上からの行（UV の v＝row が下の端）
        for yy in range(H):
            for xx in range(W):
                if c[yy, xx] >= 0: sheet[y0 + yy, v * W + xx] = [*PAL[c[yy, xx]], 255]
Image.fromarray(sheet, 'RGBA').save(out / 'sea2_turfblade5b.png')
(out / 'blades5b.json').write_text(json.dumps(info, ensure_ascii=False, indent=1), encoding='utf-8')
print(json.dumps(info, ensure_ascii=False))
