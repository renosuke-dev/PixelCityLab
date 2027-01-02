# 2027-01-02（Phase 4 試し9）：4通りと目標の絵を、1枚に並べる。使い方：python compose.py 絵のフォルダ 出す絵.png（a0〜a3＝基準の位置、t0〜t3＝3人称視点）
import sys, os
from PIL import Image, ImageDraw, ImageFont
import measure as M
D, OUT = sys.argv[1:3]; N = ['案0　今のまま', '案1　明暗を段に分ける', '案2　段＋縁の線', '案3　段＋縁の線＋色のまとめ', '目標の絵']
F = lambda s: ImageFont.truetype('C:/Windows/Fonts/YuGothB.ttc', s); g = lambda n: Image.open(os.path.join(D, n + '.png')).convert('RGB'); A = [g(f'a{i}') for i in range(4)]; T3 = [g(f't{i}') for i in range(4)]; T = Image.open(M.TARGET).convert('RGB'); G, H = 8, 52; W = 3840 + G * 4; BG = (24, 24, 30)
im = Image.new('RGB', (W, 9000), BG); d = ImageDraw.Draw(im); y = 0
def head(x, y, s, size=30): d.text((x + 8, y + 8), s, font=F(size), fill=(240, 240, 240))
# 上の段：基準の位置（5枚とも 1280×720。目標の絵だけ、縮めた）
top = A + [T.resize((1280, 720), Image.LANCZOS)]; cw = (W - G * 2) // 3
for i, p in enumerate(top): x = (i % 3) * (cw + G); yy = (i // 3) * (720 + H + G); head(x, yy, N[i]); im.paste(p, (x + (cw - 1280) // 2, yy + H))
y = 2 * (720 + H + G) + 16
# 中の段：3つの場所を 3倍（にじませない）。目標の絵は、元の画素のまま切り出した
for c, (t, o) in M.CROPS.items():
    for i in range(5): x = i * (768 + G); head(x, y, N[i], 26); im.paste((T if i == 4 else A[i]).crop((*(t if i == 4 else o), (t if i == 4 else o)[0] + M.W, (t if i == 4 else o)[1] + M.H)).resize((768, 384), Image.NEAREST), (x, y + H))
    y += 384 + H + G
y += 16
# 下の段：3人称視点（岸壁。画面のまん中の 956×620 画素を、そのままの大きさで）
w = (W - G * 3) // 4
for i in range(4): x = i * (w + G); head(x, y, N[i]); im.paste(T3[i].crop((640 - w // 2, 60, 640 - w // 2 + w, 680)), (x, y + H))
y += 620 + H; im.crop((0, 0, W, y)).save(OUT, optimize=True); print(OUT, (W, y), os.path.getsize(OUT) // 1024, 'KB')
