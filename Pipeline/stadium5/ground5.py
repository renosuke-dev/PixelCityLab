# 2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その5 芝・走路・内側の縁）：Claude Code が書いた。
# 競技場の地面の絵を、計算で作る（芝や走路のように向きのない絵は、計算で作る＝絵柄仕様 8-2）。同じ命令で、同じ物が出る（乱数の種を固定）。
#   python Pipeline/stadium5/ground5.py --out <新しいフォルダ>
# 出す物（どれも 1m＝32ドット。Point。今あるファイルは上書きしない。新しい名前）：
#   sea2_track5.png       走路と半円の舗装（128×128＝4m でくり返す）。1色・明暗5段。平均の色は今の sea2_track.png と同じ（各色 ±0.5 以内）。
#                         明るい橙の粒（いちばん明るい段）は、面の 3.5%（今の「明るい粒」7.0% の半分）。粒は 2〜4ドットのかたまり。
#   sea2_track5_wear.png  第1レーンの擦れ（走路と同じ 128×128、同じ格子。RGB＝その画素の走路の色を 1段明るく・2割くすませた色、A＝かたまりの順位）。
#                         材質の切り抜きの値で、出す画素の割合を決める（うすい所 15%・濃い所 35%）。
#   sea2_turf5.png        芝（96×96＝3m でくり返す）。1色・明暗5段（となりの段との比は、光の強さで 1.15 倍＝見た目で約 6.5%）。平均の色は今の sea2_turf.png と同じ。
#                         A＝試しのシェーダー（SG_PixelTurf）が、段を上げ下げするときの、かたまりの順位（URP Lit では使われない）。
#   sea2_turf5_field.png  芝の長方形ぜんぶに 1枚（2ドット＝6.25cm の升。1335×1160）。色の倍率（光の強さで。128＝1倍。URP Lit の Detail の ×2）。
#                         淡い色の面 4か所（黄緑・灰緑・緑・黄緑。幅 9〜18m）と、舗装に接する東西の端 1〜2m の黄ばみ、周回板のまわりの踏み跡。縞は入れない（縞は材質で）。
#   sea2_trackedge5.png   内側の縁の絵（32×24。u＝走る向き 1m でくり返し、v＝帯）。行 0〜7：排水のふた（幅 0.25m＝8ドット。すき間を絵で）、8〜15：縁石の上、16〜23：縁石の横。
#   ground5.json          数字（色の段、割合、となりの画素との差、升の位置）。
"""Stadium ground textures for step 5 (track, wear, turf, turf field map, inner-edge atlas). Deterministic. Writes into a fresh --out only."""
import argparse, json, sys
from pathlib import Path
import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument('--out', required=True)
ap.add_argument('--root', default=str(Path(__file__).resolve().parents[2]))
args = ap.parse_args()
out = Path(args.out).resolve(); out.mkdir(parents=True, exist_ok=True)
NAMES = ['sea2_track5.png', 'sea2_track5_wear.png', 'sea2_turf5.png', 'sea2_turf5_field.png', 'sea2_trackedge5.png', 'ground5.json']
if any((out / n).exists() for n in NAMES): raise FileExistsError('Choose a fresh --out directory')
TEX = Path(args.root) / 'Assets/PixelCity/Art/Textures/Seaside2'
info = {}

def srgb2lin(c): c = np.asarray(c, float) / 255.0; return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def lin2srgb(l): l = np.clip(np.asarray(l, float), 0, 1); return 255.0 * np.where(l <= 0.0031308, l * 12.92, 1.055 * l ** (1 / 2.4) - 0.055)
def luma(a): return 0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2]
def ndiff(a):
    """となりの画素（右・下。輪を回す）との明るさの差の平均。"""
    L = luma(np.asarray(a, float)); return float((np.abs(L - np.roll(L, -1, 1)).mean() + np.abs(L - np.roll(L, -1, 0)).mean()) / 2)

def periodic_blur(a, r, n=2):
    """輪を回す箱のならし（半径 r を n 回）。"""
    for _ in range(n):
        for ax in (0, 1):   # 縦と横に分けて（同じ結果で速い）
            s = np.zeros_like(a)
            for d in range(-r, r + 1): s += np.roll(a, d, ax)
            a = s / (2 * r + 1)
    return a

def cluster_noise(rng, h, w, mix):
    """かたまりのある雑音（輪を回す）：(半径, 重み) の和。"""
    f = np.zeros((h, w))
    for r, wt in mix:
        z = rng.standard_normal((h, w)); b = periodic_blur(z, r) if r > 0 else z; f += wt * b / max(1e-9, b.std())
    return f

def rank01(f):
    """値の順位を 0〜1 に（同じ値はない前提）。"""
    o = np.argsort(f, axis=None, kind='stable'); r = np.empty(f.size); r[o] = (np.arange(f.size) + 0.5) / f.size; return r.reshape(f.shape)

def quantize(f, shares):
    """順位で段に分ける（shares：暗い段から）。"""
    r = rank01(f); edges = np.cumsum(shares)[:-1]; return np.searchsorted(edges, r, side='right')

def palette_fit(idx, factors, mean_target):
    """段の色＝基の色×倍率（sRGB）。できた絵の平均が mean_target になる基の色を、くり返して決める（10回まで）。"""
    base = np.asarray(mean_target, float); F = np.asarray(factors, float)
    for _ in range(10):
        pal = np.clip(np.round(base[None, :] * F[:, None]), 0, 255)
        img = pal[idx]; m = img.reshape(-1, 3).mean(0)
        if np.all(np.abs(m - mean_target) < 0.5): break
        base = base * (np.asarray(mean_target) / np.maximum(m, 1e-6))
    return pal.astype(np.uint8), img.astype(np.uint8), m

def read_rgb(name): return np.asarray(Image.open(TEX / name).convert('RGB')).astype(float)

# ================= 1. 走路（128×128） =================
old = read_rgb('sea2_track.png'); old_mean = old.reshape(-1, 3).mean(0); oL = luma(old)
BRIGHT_T = float(oL.mean() + 1.5 * oL.std())       # 「明るい粒」：今の絵の明るさの平均＋1.5×ばらつき より明るい画素
old_bright = float((oL > BRIGHT_T).mean())
rng = np.random.default_rng(20261220)
N = 128
f = cluster_noise(rng, N, N, [(0, 2.2), (1, 1.0), (3, 0.5)])
TRACK_F = (0.83, 0.915, 1.00, 1.085, 1.27)              # sRGB の倍率（暗い段から）。いちばん上＝明るい橙の粒
TRACK_S = (0.10, 0.24, 0.39, 0.235, 0.035)           # 段の割合
tidx = quantize(f, TRACK_S)
tpal, timg, tmean = palette_fit(tidx, TRACK_F, old_mean)
Image.fromarray(timg, 'RGB').save(out / 'sea2_track5.png')
tL = luma(timg.astype(float))
info['track'] = {
    'old': {'size': list(old.shape[:2]), 'colors': int(len(np.unique(old.reshape(-1, 3), axis=0))), 'mean': [round(x, 2) for x in old_mean], 'hex': '%02X%02X%02X' % tuple(np.round(old_mean).astype(int)),
            'ndiff': round(ndiff(old), 2), 'bright_threshold_luma': round(BRIGHT_T, 1), 'bright_share': round(old_bright, 4)},
    'new': {'size': [N, N], 'colors': int(len(np.unique(timg.reshape(-1, 3), axis=0))), 'palette': ['%02X%02X%02X' % tuple(p) for p in tpal], 'factors': TRACK_F, 'shares': TRACK_S,
            'mean': [round(float(x), 2) for x in tmean], 'ndiff': round(ndiff(timg), 2), 'bright_share': round(float((tL > BRIGHT_T).mean()), 4), 'top_step_share': round(float((tidx == 4).mean()), 4)}}

# ================= 2. 擦れ（走路と同じ格子） =================
lin = srgb2lin(timg)
up = np.minimum(tidx + 1, 4); worn = tpal[up].astype(float)                       # 1段明るく
wl = luma(worn)[..., None]; worn = np.round(worn * 0.8 + wl * 0.2)                 # 2割くすませる
wf = cluster_noise(np.random.default_rng(20261221), N, N, [(0, 0.35), (1, 1.0), (2, 0.6)])
alpha = np.round(rank01(wf) * 255).astype(np.uint8)                                 # 順位（高いほど、うすい擦れでも出る）
Image.fromarray(np.dstack([worn.astype(np.uint8), alpha]), 'RGBA').save(out / 'sea2_track5_wear.png')
info['wear'] = {'cutoff_light': 0.85, 'cutoff_dense': 0.65, 'note': 'alpha >= cutoff の画素だけ出る（うすい 15%・濃い 35%）'}

# ================= 3. 芝（96×96） =================
oldt = read_rgb('sea2_turf.png'); oldt_mean = oldt.reshape(-1, 3).mean(0)
M = 96
STEP_LIN = 1.15
TURF_F = tuple(round(STEP_LIN ** (k / 2.2), 4) for k in (-2, -1, 0, 1, 2))   # 光の強さで 1.15 倍ずつ（sRGB の倍率に直した）
TURF_S = (0.08, 0.24, 0.38, 0.24, 0.06)
g = cluster_noise(np.random.default_rng(20261222), M, M, [(0, 0.9), (1, 1.0), (2, 0.4)])
gidx = quantize(g, TURF_S)
gpal, gimg, gmean = palette_fit(gidx, TURF_F, oldt_mean)
dith = cluster_noise(np.random.default_rng(20261223), M, M, [(0, 0.3), (1, 1.0)])
galpha = np.round(rank01(dith) * 255).astype(np.uint8)
Image.fromarray(np.dstack([gimg, galpha]), 'RGBA').save(out / 'sea2_turf5.png')
info['turf'] = {'old': {'size': list(oldt.shape[:2]), 'colors': int(len(np.unique(oldt.reshape(-1, 3), axis=0))), 'mean': [round(x, 2) for x in oldt_mean], 'ndiff': round(ndiff(oldt), 2)},
                'new': {'size': [M, M], 'colors': int(len(np.unique(gimg.reshape(-1, 3), axis=0))), 'palette': ['%02X%02X%02X' % tuple(p) for p in gpal], 'factors_srgb': TURF_F, 'step_linear': STEP_LIN,
                        'shares': TURF_S, 'mean': [round(float(x), 2) for x in gmean], 'ndiff': round(ndiff(gimg), 2)}}

# ================= 4. 芝の長方形の色の倍率（2ドットの升） =================
# 芝の長方形（その5 のあと）：x 15.9375〜36.796875 マス（2ドット＝1/64 マスの格子に合わせて外へ広げた）、z は C.y−RInf〜C.y+RInf。
# 位置は C# の Dan2Ground5.FieldRect と同じ数（C# が材質の Detail の倍率・ずれを、この数から決める）。
CELL = 1.0 / 64.0                     # マス（2ドット）
FX0, FZ0, FW, FH = 1020, 3742, 1335, 1160   # 升の番号（x0/CELL, z0/CELL, 幅, 高さ）
TURF_X0_M, TURF_X1_M = 15.93875 * 4, 36.78625 * 4     # 芝の西・東の端（m。世界の x）
TURF_Z0_M, TURF_Z1_M = (67.53125 - (9.1125 - 0.0625)) * 4, (67.53125 + (9.1125 - 0.0625)) * 4
xs = (FX0 + np.arange(FW) + 0.5) * CELL * 4; zs = (FZ0 + np.arange(FH) + 0.5) * CELL * 4   # 升の中心（m）
X, Z = np.meshgrid(xs, zs)            # [z, x]
u = X - TURF_X0_M; v = Z - TURF_Z0_M  # 芝の南西の角から（m）
Wt, Ht = TURF_X1_M - TURF_X0_M, TURF_Z1_M - TURF_Z0_M
rng = np.random.default_rng(20261224)
# 升ごとの、かたまりのある「しきい値」（同じ色の点をまとめる）
thr = rank01(cluster_noise(rng, FH, FW, [(0, 0.35), (1, 1.0), (3, 0.45)]))
# 大きな、ゆるいゆがみ（面の縁を丸い形にしない）
warp = cluster_noise(np.random.default_rng(20261225), FH, FW, [(12, 1.0), (32, 0.8)]) / 3.0
def blob(cx, cy, rx, ry, soft):
    """楕円（cx, cy, 半径 rx, ry m）。中は 1、縁は soft m で 0 へ。ゆがみ付き。"""
    d = np.sqrt(((u - cx) / rx) ** 2 + ((v - cy) / ry) ** 2) * (1.0 + 0.5 * warp)
    edge = soft / max(rx, ry)
    return np.clip((1.0 - d) / edge + 0.5, 0, 1)
mean_lin = srgb2lin(oldt_mean)
def factor(target_srgb): return srgb2lin(target_srgb) / mean_lin    # 光の強さの倍率（芝の平均の色を、目標の色に）
o = np.array([float(x) for x in oldt_mean])
PATCHES = [  # 名前, 中心 u,v（m。芝の南西の角から）, 幅 m, 奥行 m, 目標の色（sRGB。芝の平均の色 688B3D からの差は 4〜9。差 3〜6 では、画面でほとんど見えなかった）
    ('黄緑', 15.0, 52.0, 14.0, 10.0, o + (9, 5, -9)),
    ('灰緑', 62.0, 17.0, 18.0, 12.0, o + (4, -8, 8)),
    ('緑', 66.5, 57.0, 10.0, 8.0, o + (-8, 0, -4)),
    ('黄緑', 23.0, 15.0, 9.0, 12.0, o + (8, 5, -7)),
]
fac = np.ones((FH, FW, 3))
for name, cx, cy, w_, h_, tgt in PATCHES:
    m = blob(cx, cy, w_ / 2, h_ / 2, 2.5)
    on = m > thr
    fac[on] = factor(tgt)
# 東西の端（舗装に接する所）の黄ばみ：幅 1〜2m（場所でゆらぐ）。端ほど濃い
wiggle = cluster_noise(np.random.default_rng(20261226), FH, 1, [(20, 1.0)])[:, 0]
wiggle = (wiggle - wiggle.min()) / max(1e-9, wiggle.max() - wiggle.min())
wid = 1.0 + 1.0 * wiggle[:, None]                                  # m
de = np.minimum(u, Wt - u)                                         # 東西の端からの距離（m）
wear = np.clip(1.0 - de / wid, 0, 1) ** 0.8
# 周回板と係の人の立つ所（芝の南東の角。周回板の中心は、フィニッシュの線の 3.5m 手前、走路の縁から約 1.1m）：3×2m の踏み跡
lap_u = Wt + 1.0 - 3.5; lap_v = (9.1125 - 0.0625) * 4 - (36.5 - 1.13)
wear = np.maximum(wear, np.clip(1.0 - np.sqrt(((u - lap_u) / 2.4) ** 2 + ((v - lap_v) / 1.6) ** 2), 0, 1) * 1.2)
WEAR_TGT = o + (15, 3, -9)                                         # 黄ばんだ芝（sRGB）
won = np.clip(wear, 0, 1) * 0.9 > thr
fac[won] = factor(WEAR_TGT)
field = np.clip(np.round(fac * 128.0), 0, 255).astype(np.uint8)    # 128＝1倍（光の強さで。URP の Detail は ×2）
Image.fromarray(field[::-1], 'RGB').save(out / 'sea2_turf5_field.png')   # 絵の上＝北（v が大きい）
info['field'] = {'cell_units': CELL, 'cells_origin': [FX0, FZ0], 'size': [FW, FH], 'turf_m': [round(Wt, 3), round(Ht, 3)],
                 'patches': [{'name': n, 'center_m': [cx, cy], 'size_m': [w_, h_], 'target_srgb': [round(float(t), 1) for t in tgt], 'factor_linear': [round(float(x), 4) for x in factor(tgt)]} for n, cx, cy, w_, h_, tgt in PATCHES],
                 'edge_wear': {'width_m': [1.0, 2.0], 'target_srgb': [round(float(t), 1) for t in WEAR_TGT], 'factor_linear': [round(float(x), 4) for x in factor(WEAR_TGT)], 'lap_board_center_m': [round(lap_u, 2), round(lap_v, 2)]},
                 'share_patch': round(float(np.any(fac != 1.0, axis=2).mean()), 4), 'share_wear': round(float(won.mean()), 4)}

# ================= 5. 内側の縁（縁石と排水のふた） =================
E = np.zeros((24, 32, 3), np.uint8)    # [v, u]（v=0 が下の行）
grey_frame, grey_bar, slot, slot_deep = (0xA8, 0xA5, 0x9E), (0x92, 0x8F, 0x89), (0x62, 0x5F, 0x5B), (0x4E, 0x4B, 0x48)   # すき間の色が暗すぎると、ふたが黒い帯に見えた（1回目 4A4744・343230）
white, white2, white_low = (0xE6, 0xE4, 0xDC), (0xDA, 0xD8, 0xCF), (0xB8, 0xB5, 0xAC)
for vv in range(8):                    # 排水のふた：行 0＝芝の側の縁、7＝縁石の側の縁
    for uu in range(32):
        if vv in (0, 7): c = grey_frame
        elif uu % 32 in (0, 1): c = grey_frame if vv not in (1, 6) else grey_bar      # 1m ごとの、ふたの継ぎ目の太い桟
        elif uu % 2 == 0: c = grey_bar
        else: c = slot_deep if vv in (3, 4) else slot                                  # すき間（奥ほど暗い）
        E[vv, uu] = c
rngE = np.random.default_rng(20261227)
for vv in range(8, 16):                # 縁石の上
    for uu in range(32): E[vv, uu] = white2 if rngE.random() < 0.18 else white
for vv in range(16, 24):               # 縁石の横（行 16＝下の端：地面に接する暗い線）
    for uu in range(32): E[vv, uu] = white_low if vv == 16 else (white2 if rngE.random() < 0.18 else white)
Image.fromarray(E[::-1], 'RGB').save(out / 'sea2_trackedge5.png')
info['edge'] = {'size': [32, 24], 'bands': {'drain': [0, 7], 'curb_top': [8, 15], 'curb_side': [16, 23]}, 'u_repeat_m': 1.0,
                'colors': {'frame': '%02X%02X%02X' % grey_frame, 'bar': '%02X%02X%02X' % grey_bar, 'slot': '%02X%02X%02X' % slot, 'curb': '%02X%02X%02X' % white}}

(out / 'ground5.json').write_text(json.dumps(info, ensure_ascii=False, indent=1), encoding='utf-8')
print(json.dumps({k: (v['new'] if isinstance(v, dict) and 'new' in v else v) for k, v in info.items()}, ensure_ascii=False)[:3000])
print(json.dumps({'track_old': info['track']['old'], 'turf_old': info['turf']['old']}, ensure_ascii=False))
