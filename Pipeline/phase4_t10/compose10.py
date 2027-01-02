# 2027-01-03（Phase 4 試し10）：4通りと目標の絵を、1枚に並べる。使い方：python compose10.py 絵のフォルダ 出す絵.png（v＝見る位置、h＝基準、t＝3人称視点。後ろに w＝日かげの光を茶へ）
import sys, os
from PIL import Image, ImageDraw, ImageFont
D, OUT = sys.argv[1:3]; ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'); T = Image.open(os.path.join(ROOT, 'Docs', '相談_Phase4の目標の絵_全部入り_ChatGPT_20261218.jpg')).convert('RGB'); N = ['版0　今のまま', '版ア　描き込み（32ドット）', '版イ　描き込み（16ドット）', '版ウ　ア＋凹凸の絵', '目標の絵', '版ウ　明るい縁を抜いた物']
F = lambda s: ImageFont.truetype('C:/Windows/Fonts/YuGothB.ttc', s); g = lambda n: Image.open(os.path.join(D, n + '.png')).convert('RGB'); G, H, BG = 8, 46, (24, 24, 30); cw, ch = 760, 470; W = cw * 5 + G * 4; im = Image.new('RGB', (W, 6000), BG); d = ImageDraw.Draw(im); y = 0
def head(x, y, s, size=28): d.text((x + 6, y + 6), s, font=F(size), fill=(240, 240, 240))
V = (285, 90, 285 + cw, 90 + ch); TV = (700, 400, 700 + cw, 400 + ch)   # 見る位置と、目標の絵の同じ所（どちらも、元の画素のまま）
for suf, note in (('', '　今の光'), ('w', '　日かげの光を茶へ')):
    for i in range(5): x = i * (cw + G); head(x, y, N[i]); im.paste((T.crop(TV) if i == 4 else g(f'v{i}{suf}').crop(V)), (x, y + H))
    y += H + ch + G
# 3段目：3倍の拡大
z = 3; zw = (W - G * 5) // 6 // z; A = [((890, 538, zw, 100), (506, 278, zw, 100)), ((850, 645, zw, 62), (500, 388, zw, 62)), ((985, 462, zw, 70), (545, 180, zw, 70))]
for j, (t, o) in enumerate(A):
    for i, n in enumerate((0, 1, 2, 3, 5, 4)):
        x = i * (zw * z + G); q = t if n == 4 else o; s = T if n == 4 else g('v4' if n == 5 else f'v{n}')
        if j == 0: head(x, y, N[n])
        im.paste(s.crop((q[0], q[1], q[0] + q[2], q[1] + q[3])).resize((q[2] * z, q[3] * z), Image.NEAREST), (x, y + (H if j == 0 else 0)))
    y += (H if j == 0 else 0) + A[j][0][3] * z + G
# 4段目：基準の位置と、3人称視点
w4 = (W - G * 3) // 4
for k, c, note in (('h', (640 - 320, 250, 960, 610), '　基準の位置'), ('t', None, '　3人称視点')):
    for i in range(4): x = i * (w4 + G); s = g(f'{k}{i}'); c2 = (min(1280 - w4, 420), 250, min(1280 - w4, 420) + w4, 720) if k == 'h' else (640 - w4 // 2, 110, 640 - w4 // 2 + w4, 680); head(x, y, N[i]); im.paste(s.crop(c2), (x, y + H)); h4 = c2[3] - c2[1]
    y += H + h4 + G
im.crop((0, 0, W, y)).save(OUT, optimize=True); print(OUT, (W, y), os.path.getsize(OUT) // 1024, 'KB')
