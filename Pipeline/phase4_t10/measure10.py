# 2027-01-03（Phase 4 試し10）：倉庫の壁と扉・石畳・屋根を、試し9 と同じ物差しで測る。目地の間隔（部品の大きさ）と、線の太さも。使い方：python measure10.py view|home 名前=絵.png …（1280×720）
import sys, os
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'phase4_t9')); import measure as M
# 左上 x, y, 幅, 高さ：目標の絵（1672×941 の画素）／見る位置（人 46画素）／基準の位置（人 22画素。同じ場所なので、画面では半分の広さ）
AREA = {'壁と扉': ((890, 548, 190, 84), (506, 288, 190, 84), (762, 460, 90, 40)), '石畳': ((868, 652, 100, 44), (540, 396, 100, 44), (778, 510, 60, 22)), '屋根': ((985, 462, 180, 70), (545, 180, 180, 70), (780, 402, 100, 44))}
def cut(im, r): x, y, w, h = r; return np.asarray(im.crop((x, y, x + w, y + h)))
def gaps(Y, axis, deep=16):
    """暗い線（両側 4画素の中に、どちらも deep 段以上明るい所がある、谷）どうしの間の中央値と、線の太さ（谷の半分の深さの幅）"""
    a = Y if axis == 1 else Y.T; g, t = [], []
    for r in a:
        p = []
        for x in range(1, len(r) - 1):
            l, q = r[max(0, x - 4):x].max(), r[x + 1:x + 5].max(); d = min(l, q) - r[x]
            if d >= deep and r[x] <= r[x - 1] and r[x] < r[x + 1]:
                p.append(x); h = r[x] + d / 2; i = j = x
                while i > 0 and r[i - 1] < h: i -= 1
                while j < len(r) - 1 and r[j + 1] < h: j += 1
                t.append(j - i + 1)
        g += [b - c for c, b in zip(p[:-1], p[1:]) if b - c >= 3]
    return (np.median(g) if g else 0, np.mean(t) if t else 0)
def parts(a): Y = M.lum(a); w, tw = gaps(Y, 1); h, th = gaps(Y, 0); return w, h, tw, th
if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); k = {'view': 1, 'home': 2}[sys.argv[1]]; T = Image.open(M.TARGET).convert('RGB'); ims = [(n, Image.open(p).convert('RGB')) for n, p in (a.split('=', 1) for a in sys.argv[2:])]; allm = {}
    for c, r in AREA.items():
        print('■', c)
        for n, im, q in [('目標の絵', T, r[0])] + [(n, im, r[k]) for n, im in ims]: a = cut(im, q); m = M.measure(a); m['部品'] = parts(a); allm.setdefault(n, []).append(m); print(M.row(n, m) + '  たての線の間 %.0f 横の線の間 %.0f 太さ %.1f/%.1f' % m['部品'])
    print('■ 3つの平均')
    for n, ms in allm.items(): m = M.average(ms); print(M.row(n, m))
