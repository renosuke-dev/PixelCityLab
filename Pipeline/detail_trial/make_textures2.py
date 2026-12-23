# 2026-12-23 PixelCityLab（指示：Phase 2 描き込み その2）：Claude Code が書いた。make_textures.py の道具を使う（あちらは変えない）。
# - さび・塗りのはがれ・茶色のしみを描かない絵に、描き直す：金物の帯（pbt_strip_metal・pbt_planks_metal）は、塗り直した鉄の原案（pbt2-paint）の、ごく弱い筋だけにする。
#   白く塗った縁材の帯（pbt_strip_wood・pbt_planks_wood）は、木目の細い線を残し、塗りがはがれた形の、太い暗い所をなくす。
# - 東口の門（Blender のスクリプトが読む）の、塗り・のみの跡・レンガの面・板の段。
#   python make_textures2.py <出力フォルダ>        帯の絵 4枚（名前は同じ）
#   python make_textures2.py --gate <npz>          門の段（east_gate_g.py）と、PB の門（east_gate_c2_detail.py）の段
import sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
import make_textures as m

def cells(name, n):
    """原案の 1ドットを読む（n×n マス。マスごとに、中央の 3×3 点の中央値）。行 0 が下。"""
    a = np.asarray(Image.open(m.SRC / f'{name}-codex-20261223.png').convert('RGB')).astype(float); s = a.shape[0] / n; c = ((np.arange(n) + .5) * s).astype(int)
    return np.median(np.stack([a[np.ix_(np.clip(c + d * 2, 0, a.shape[0] - 1), np.clip(c + e * 2, 0, a.shape[1] - 1))] for d in (-1, 0, 1) for e in (-1, 0, 1)]), 0)[::-1]
def level(l, ry, rx, lo, hi, mask=None):
    """まわりとの差を −1・0・+1 に（lo %・hi % まで）。mask の所は 0。"""
    d = l - m.box(l, ry, rx); ok = np.ones_like(l, bool) if mask is None else ~mask; a, b = np.percentile(d[ok], (lo, hi)); g = np.where(d <= a, -1, np.where(d >= b, 1, 0)); g[~ok] = 0; return g
def grow(k): return k | np.roll(k, 1, 0) | np.roll(k, -1, 0) | np.roll(k, 1, 1) | np.roll(k, -1, 1)
def paint(lo=9, hi=92): return np.tile(level(m.lum(cells('pbt2-paint', 64)), 4, 4, lo, hi).T, (4, 4))      # 刷毛の筋を、横（部材の長さの向き）へ
def chisel(): l = m.lum(cells('pbt2-ashlar', 128)); j = grow(grow(l < np.median(l) * .80) | (l > np.median(l) * 1.17)); return level(l, 3, 3, 9, 95, j)
def brick(): l = m.lum(cells('pbt2-brick', 128)); med = np.median(l); j = grow((l > med * 1.6) | (l < med * .55)); return level(l, 1, 3, 7, 95, j)
def thin(g):
    """太い暗い所（2×3 以上のかたまり＝塗りのはがれに見える所）をなくし、細い木目の線だけを残す。暗さは 1段まで。"""
    d = g < 0; e = d & np.roll(d, -1, 0); core = e.copy()
    for k in (1, 2): core &= np.roll(e, -k, 1)
    fat = np.zeros_like(d)
    for a in (0, 1):
        for b in (0, 1, 2): fat |= np.roll(np.roll(core, a, 0), b, 1)
    for _ in range(3): fat = grow(fat) & d
    return np.where(fat, 0, np.clip(g, -1, 1))

if __name__ == '__main__':
    P = paint()
    if sys.argv[1] == '--gate':
        board = np.tile(paint(5, 95)[:64, :64], (1, 4)); stone = 2 + np.tile(chisel(), (2, 2))
        np.savez(sys.argv[2], paint=P, chisel=chisel(), brick=brick(), board=board, steel=P, rust=np.zeros((256, 256), int), stone=stone); sys.exit()
    out = Path(sys.argv[1]); wood = thin(m.grain('pbt2-x' if False else 'paint-wood', cut=(4, 20, 88, 97)))
    gm = np.stack([np.full(3, 255 * k) for k in (.66, .86, .90, .94, 1.)]); gw = np.stack([np.full(3, 255 * k) for k in (.62, .81, .90, .96, 1.)])        # いちばん多い段＝0.90（前と同じ）
    print(m.save(out, 'pbt_strip_metal.png', gm[m.strips(P, seam=False, seed=5)])); print(m.save(out, 'pbt_planks_metal.png', gm[m.planks(P, bh=32)]))
    print(m.save(out, 'pbt_strip_wood.png', gw[m.strips(wood)])); print(m.save(out, 'pbt_planks_wood.png', gw[m.planks(wood)]))
