# 2026-12-24 PixelCityLab（指示：Phase 2 描き込み その3）：Claude Code が書いた。make_textures.py・make_textures2.py の道具と、前に作った Codex の原案（pbt2-paint・pbt2-ashlar・pbt2-brick・paint-wood）を使う。
#   python make_textures3.py --set <npz>       門・柵・照明塔（Pipeline/blender/stadium_set/stadium_set.py）が読む段（塗り・のみの跡・レンガ・板・木目）
#   python make_textures3.py <出力フォルダ>     車道の橋の絵：コンクリート（型枠の継ぎ目・打ち継ぎの線）、欄干（前と同じ形。64ドット/m。さび色・欠けなし）
import sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent)); sys.dont_write_bytecode = True
import make_textures as m
import make_textures2 as t2

def tile(g, h, w): return np.tile(g, (h // g.shape[0] + 1, w // g.shape[1] + 1))[:h, :w]
def conc():
    """1マス 256ドット（1m＝64ドット）の型枠コンクリート：板 1枚 128×64、継ぎ目は暗い 1本と明るい 1本、板ごとの弱い明暗、留め具の跡 4つ。粒は描かない（段の弱いむらだけ）。"""
    c = np.array([146, 145, 137.]); f = tile(t2.paint(6, 94), 256, 256); rng = np.random.default_rng(6); k = np.ones((256, 256)); k += np.where(f > 0, .018, np.where(f < 0, -.022, 0))
    for r in range(4):
        for q in range(2):
            y, x = r * 64, (q * 128 + (64 if r % 2 else 0)) % 256; ys = np.arange(y, y + 64); xs = np.arange(x, x + 128) % 256; k[np.ix_(ys, xs)] *= rng.choice([.975, 1., 1.02]); k[ys, x] = .76; k[ys, (x + 1) % 256] = 1.07
            for a in (13, 50):
                for b in (24, 103): k[y + a:y + a + 2, (x + b) % 256] = .74; k[y + a:y + a + 2, (x + b + 1) % 256] = .84
        k[r * 64] = .74; k[r * 64 + 1] = 1.08
    return np.clip(c * k[..., None], 0, 255)
def railing():
    """欄干 1枚 176×72（前の絵と同じ並び：両端の束 16、下の腰石、鉄の格子と、上下の横の材）。"""
    im = np.zeros((72, 176, 4)); st = np.array([166, 162, 148.]); fe = [np.array(v, float) for v in ((30, 58, 63), (44, 84, 90), (62, 107, 113), (92, 140, 144))]; f = tile(t2.chisel(), 72, 176); p = tile(t2.paint(), 72, 176)
    def stone(y0, y1, x0, x1):
        a = st * (1 + .04 * f[y0:y1, x0:x1, None]); a[0] = st * .66; a[-1] = st * 1.16; a[:, 0] = st * .78; a[:, -1] = st * .72; im[y0:y1, x0:x1, :3] = a; im[y0:y1, x0:x1, 3] = 255
    def iron(y0, y1, x0, x1, s=2, edge='H'):
        a = np.stack([np.where(p[y0:y1, x0:x1] < 0, fe[s][c] * .93, np.where(p[y0:y1, x0:x1] > 0, fe[s][c] * 1.06, fe[s][c])) for c in range(3)], -1)
        if edge == 'H': a[0] = fe[0]; a[-1] = fe[3]
        else: a[:, 0] = fe[3]; a[:, -1] = fe[0]
        im[y0:y1, x0:x1, :3] = a; im[y0:y1, x0:x1, 3] = 255
    stone(0, 20, 16, 160); stone(0, 72, 0, 16); stone(0, 72, 160, 176); stone(18, 24, 14, 162)
    for x in (52, 88, 124): im[2:18, x, :3] = st * .72; im[2:18, x + 1, :3] = st * 1.08
    for i in range(12): x = 22 + i * 12; iron(26, 62, x - 2, x + 2, 2, 'V'); iron(40, 45, x - 3, x + 3, 2)
    iron(24, 29, 16, 160); iron(62, 68, 16, 160)
    for x in (18, 156): im[25:28, x:x + 2, :3] = fe[3]; im[64:67, x:x + 2, :3] = fe[3]
    return im

if __name__ == '__main__':
    if sys.argv[1] == '--set':
        P = t2.paint(); board = np.tile(t2.paint(5, 95)[:64, :64], (1, 4)); wood = np.clip(t2.thin(m.grain('paint-wood', cut=(4, 20, 88, 97))), -2, 2)
        np.savez(sys.argv[2], paint=P, chisel=t2.chisel(), brick=t2.brick(), board=board, wood=wood); print('wood', wood.shape, np.unique(wood, return_counts=True)); sys.exit()
    from PIL import Image
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    Image.fromarray(conc()[::-1].round().astype('uint8'), 'RGB').save(out / 'pbt_bridge_conc.png'); Image.fromarray(np.clip(railing(), 0, 255)[::-1].round().astype('uint8'), 'RGBA').save(out / 'part_pbt_bridge_rail.png'); print('ok', out)
