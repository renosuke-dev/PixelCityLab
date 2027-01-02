# 2027-01-02（Phase 4 試し9 案3）：目標の絵の陸の色の組（K色）を作り、「画面の仕上げを通したあとに、いちばん近い組の色になる色」の表（CapeStyle_Lut.bytes）を書く。
# 使い方：python make_lut.py [K] [明るさの重み] [色相の重み]（近い色を探すときの、差の数え方。あざやかさの差を 1 として、何倍か）   元：grade_44.npy＝仕上げ（入れる色 → 画面の色）を、44×44×44 色で、再生中に測った物（[青][緑][赤]。入れる色＝(番号/43)^2.2×0.8）
import sys, os, struct
import numpy as np
from PIL import Image
from scipy.ndimage import map_coordinates
from scipy.spatial import cKDTree
import measure as M
HERE = os.path.dirname(os.path.abspath(__file__)); K = int(sys.argv[1]) if len(sys.argv) > 1 else 256; WL = float(sys.argv[2]) if len(sys.argv) > 2 else 1.6; WH = float(sys.argv[3]) if len(sys.argv) > 3 else 2.5; OUT = os.path.join(HERE, '..', '..', 'Assets', 'PixelCity', 'Shaders', 'CapeStyle', 'CapeStyle_Lut.bytes')
# 目標の絵の、陸だけの四角（空と海を、なるべく入れない）：左、上、右、下
LAND = [(70, 240, 1040, 470), (430, 330, 1150, 480), (620, 500, 1180, 790), (240, 130, 430, 220), (560, 150, 940, 230), (60, 300, 250, 560)]
F = np.load(os.path.join(HERE, 'grade_44.npy')).astype(np.float64); N = F.shape[0]; MAX = 0.8
def palette(k):
    im = np.asarray(Image.open(M.TARGET).convert('RGB')); px = np.concatenate([im[t:b, l:r].reshape(-1, 3) for l, t, r, b in LAND]); rng = np.random.default_rng(9); px = px[rng.choice(len(px), 60000, replace=False)]; L = M.lab(px); c = [L[rng.integers(len(L))]]; d = ((L - c[0]) ** 2).sum(1)
    for _ in range(k - 1): c.append(L[rng.choice(len(L), p=d ** 0.5 / (d ** 0.5).sum())]); d = np.minimum(d, ((L - c[-1]) ** 2).sum(1))   # はじめの組は、少ない色も入るように選ぶ
    c = np.array(c)
    for _ in range(25):
        j = cKDTree(c).query(L)[1]; n = np.bincount(j, minlength=k); s = np.stack([np.bincount(j, L[:, a], minlength=k) for a in range(3)], 1); c = np.where(n[:, None] > 0, s / np.maximum(n, 1)[:, None], c)
    return c
def grade(u): return np.stack([map_coordinates(F[..., a], [u[:, 2], u[:, 1], u[:, 0]], order=1, mode='nearest') for a in range(3)], 1)   # u：番号（赤・緑・青。小数）
def inverse(P):
    g = np.stack(np.meshgrid(*[np.arange(N)] * 3, indexing='ij'), -1).reshape(-1, 3)[:, ::-1].astype(float); u = g[cKDTree(M.lab(F.reshape(-1, 3))).query(P)[1]]; best = ((M.lab(grade(u)) - P) ** 2).sum(1)
    for r in (0.5, 0.25, 0.12, 0.06):
        for _ in range(6):
            for a in range(3):
                for s in (-r, r): v = u.copy(); v[:, a] = np.clip(v[:, a] + s, 0, N - 1); e = ((M.lab(grade(v)) - P) ** 2).sum(1); k = e < best; u[k] = v[k]; best[k] = e[k]
    return u, np.sqrt(best)
def nearest(G, R):
    # いちばん近い組の色：明るさの差 WL 倍、あざやかさの差 1倍、色相の差 WH 倍で数える（緑は緑、赤は赤のまま、近い色へ）
    cr = np.hypot(R[:, 1], R[:, 2]); out = np.zeros(len(G), int)
    for i in range(0, len(G), 4000): g = G[i:i + 4000]; cg = np.hypot(g[:, 1], g[:, 2])[:, None]; dc = cg - cr; dab = ((g[:, None, 1:] - R[None, :, 1:]) ** 2).sum(-1); out[i:i + 4000] = ((WL * (g[:, :1] - R[:, 0])) ** 2 + dc ** 2 + WH ** 2 * np.maximum(dab - dc ** 2, 0)).argmin(1)
    return out
if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); P = palette(K); u, err = inverse(P); real = M.lab(grade(u)); print(f'{K}色。仕上げを通して出せる色との差：平均 {err.mean():.1f}、5 より大きい色 {(err > 5).sum()}'); pre = (u / (N - 1)) ** 2.2 * MAX
    k = nearest(M.lab(F.reshape(-1, 3)), real); G = M.lab(F.reshape(-1, 3)); print('置きかえで動く色の差（全部の色の平均）', round(np.sqrt(((real[k] - G) ** 2).sum(1)).mean(), 1)); out = pre[k].astype('<f2')   # 並び：赤がいちばん速い
    with open(OUT, 'wb') as f: f.write(struct.pack('<if', N, MAX)); f.write(out.tobytes())
    sw = grade(u)[np.argsort(real[:, 0])].round().astype(np.uint8); w = 32; im = np.zeros(((K + w - 1) // w, w, 3), np.uint8); im.reshape(-1, 3)[:K] = sw; Image.fromarray(im).resize((w * 20, im.shape[0] * 20), 0).save(os.path.join(HERE, 'palette.png')); print(OUT, os.path.getsize(OUT))
