# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その4）：Claude Code が書いた。Codex の原案（SourceArt/テクスチャ原案/pbt4-*-codex-20261224.png）を、森の門の絵の元にする。
#   python make_textures4.py <npz>     森の門（Pipeline/blender/forest_gate/forest_gate.py）が読む：木の皮・板ぶきの屋根・自然石（どれも、色の番号の絵と色の表。行 0 が下）と、前の回の段（木目・のみの跡・塗り）
# - 原案の 1ドット（画像の幅の 1/64）を読み取り（1枚＝64×64。マスごとに中央の値）、少ない色の表へ丸める。粒の1ドット（まわりの8つと違う色）は、まわりの色へ直す（点の模様にしない）。
# - 皮と石は、横に巻けるよう、左右の端の 8ドットを、暗い割れ目・目地に沿ってつなぐ（いちばん差の小さい線で切り替える）。
import sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
import make_textures as m
import make_textures2 as t2

def cells(name, n):
    a = np.asarray(Image.open(m.SRC / f'pbt4-{name}-codex-20261224.png').convert('RGB')).astype(float); s = a.shape[0] / n; c = ((np.arange(n) + .5) * s).astype(int); d = max(1, int(s * .22))
    return np.median(np.stack([a[np.ix_(np.clip(c + i, 0, a.shape[0] - 1), np.clip(c + j, 0, a.shape[1] - 1))] for i in (-d, 0, d) for j in (-d, 0, d)]), 0)[::-1]
def bark(n=64, k=5):
    """皮：原案のドットは、頼んだ大きさの半分だったので、マスの中の平均の色にし、割れ目（暗い画素が 4割より多いマス）は、いちばん暗い色にそろえる。"""
    a = np.asarray(Image.open(m.SRC / 'pbt4-bark-codex-20261224.png').convert('RGB')).astype(float); e = np.linspace(0, a.shape[0], n + 1).astype(int); l = m.lum(a); dark = l < np.percentile(l, 17); av = np.zeros((n, n, 3)); cr = np.zeros((n, n), bool)
    for y in range(n):
        for x in range(n): q = np.s_[e[y]:e[y + 1], e[x]:e[x + 1]]; d = dark[q]; cr[y, x] = d.mean() > .40; av[y, x] = a[q][~d].mean(0) if (~d).any() else a[q].reshape(-1, 3).mean(0)
    cr = cr[::-1]; av = av[::-1]; ix, pal = kmeans(np.where(cr[..., None], av[~cr].mean(0), av), k); ix = clean(ix) + 1; ix[cr] = 0; return ix, np.vstack([[a[dark].mean(0)], pal]).round()
def kmeans(px, k, seed=1):
    """明るさの順に並べた k 色（始めの色は、明るさの等しい割合から）。"""
    p = px.reshape(-1, 3); l = m.lum(p); c = np.stack([p[np.argsort(l)[int((i + .5) / k * len(p))]] for i in range(k)])
    for _ in range(25):
        i = np.argmin(((p[:, None] - c[None]) ** 2).sum(2), 1); c = np.stack([p[i == q].mean(0) if (i == q).any() else c[q] for q in range(k)])
    o = np.argsort(m.lum(c)); r = np.empty(k, int); r[o] = np.arange(k); return r[i].reshape(px.shape[:2]), np.round(c[o])
def clean(ix):
    """まわりの 8つのどれとも違う 1ドットを、いちばん多い色へ。"""
    out = ix.copy(); h, w = ix.shape
    for y in range(h):
        for x in range(w):
            nb = [ix[(y + a) % h, (x + b) % w] for a in (-1, 0, 1) for b in (-1, 0, 1) if a or b]
            if ix[y, x] not in nb: out[y, x] = np.bincount(nb).argmax()
    return out
def wrap(ix, pal, b=8, axis=1):
    """横に巻ける絵：右の端の b 列と左の端の b 列を重ね、差のいちばん小さい縦の線で切り替える（幅は b 減る）。"""
    if axis == 0: return wrap(ix.T, pal, b).T
    L = m.lum(pal)[ix]; h, w = ix.shape; d = np.abs(L[:, w - b:] - L[:, :b]) + (L[:, w - b:] + L[:, :b]) * .15; c = d.copy()
    for y in range(1, h):
        for x in range(b): c[y, x] += c[y - 1, max(0, x - 1):x + 2].min()
    x = int(np.argmin(c[-1])); out = ix[:, :w - b].copy()
    for y in range(h - 1, -1, -1):
        out[y, :b] = np.where(np.arange(b) < x, ix[y, w - b:], ix[y, :b])
        if y: lo = max(0, x - 1); x = lo + int(np.argmin(c[y - 1, lo:x + 2]))
    return out

if __name__ == '__main__':
    out = dict(paint=t2.paint(), chisel=t2.chisel(), brick=t2.brick(), board=np.tile(t2.paint(5, 95)[:64, :64], (1, 4)), wood=np.clip(t2.thin(m.grain('paint-wood', cut=(4, 20, 88, 97))), -2, 2))
    for n, k in (('bark', 6), ('fieldstone', 14), ('shingle', 8)):
        ix, pal = bark() if n == 'bark' else kmeans(cells(n, 64), k); ix = wrap(wrap(clean(ix), pal), pal, axis=0) if n != 'shingle' else clean(ix); out[n], out[n + '_pal'] = ix, pal; print(n, ix.shape, [('%02X%02X%02X' % tuple(int(v) for v in c)) for c in pal])
    np.savez(sys.argv[1], **out)
    if len(sys.argv) > 2: Image.fromarray(np.concatenate([np.pad(np.tile(out[n + '_pal'][out[n]], (2, 2, 1)), ((0, 128 - 2 * out[n].shape[0]), (0, 132 - 2 * out[n].shape[1]), (0, 0))) for n in ('bark', 'fieldstone', 'shingle')], 1)[::-1].astype('uint8')).resize((396 * 4, 128 * 4), 0).save(sys.argv[2])
