# -*- coding: utf-8 -*-
"""
2026-12-20 PixelCityLab（指示：Phase 2 陸上競技場 その6 放課後の練習の風景）：走る仮の人物（2人目・アニメ調の試しのコマ）の、服の色の入れ替え。
コマは作り直さない。シャツの紫の 4段（役割 PURPLE。char_run.py --char anime1 の色）だけを、同じ明るさの段のまま、ほかの色に入れ替える。
ほかの色（肌・髪・目・パンツ・靴・輪郭）は、そのまま。文字・数字・ロゴは足さない。

  python Pipeline/blender/practice/runner_colors.py --src Assets/PixelCity/Art/Textures/person_runner3d_anime_pix.png --out <新しいフォルダ>

書き出す物：person_runner3d_anime_pix_blue.png（青）、person_runner3d_anime_pix_white.png（白）、runner_colors.json（入れ替えた色の表・数）。
新しいフォルダにだけ書く（同じ名前のファイルがあれば止まる）。
"""
import argparse, json, colorsys
from pathlib import Path
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument('--src', required=True)
ap.add_argument('--out', required=True)
a = ap.parse_args()
out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
NAMES = ['person_runner3d_anime_pix_blue.png', 'person_runner3d_anime_pix_white.png', 'runner_colors.json']
if any((out / n).exists() for n in NAMES):
    raise FileExistsError('新しいフォルダを選ぶ')

SHIRT = ['7049B3', '6D47AE', '6542A1', '5C3C93']   # シャツの紫（明るい → 暗い）。数えた画素：5511・2209・102・53


def hexrgb(s): return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))
def rgbhex(c): return '%02X%02X%02X' % c


def recolor(hue, sat, vmul, vadd):
    """紫の段の明るさ（v）を保ったまま、色み（hue, 度）と鮮やかさ（sat）を替える。v は vmul 倍＋vadd（白は明るく）。"""
    m = {}
    for s in SHIRT:
        r, g, b = (x / 255 for x in hexrgb(s)); h, s_, v = colorsys.rgb_to_hsv(r, g, b)
        v2 = min(1.0, v * vmul + vadd)
        c = tuple(int(round(x * 255)) for x in colorsys.hsv_to_rgb(hue / 360.0, sat, v2))
        m[s] = rgbhex(c)
    return m


VARIANTS = {
    'blue': recolor(212, 0.62, 1.0, 0.0),     # 青（学校の練習着の青。明るさは紫と同じ段）
    'white': recolor(215, 0.04, 0.55, 0.52),   # 白（少し青みの白。明るい段 0.90 前後・暗い段は灰）
}

src = Image.open(a.src).convert('RGBA'); W, H = src.size
px = src.load()
meta = {'src': Path(a.src).name, 'size': [W, H], 'shirt_purple': SHIRT, 'variants': {}}
for name, m in VARIANTS.items():
    img = src.copy(); q = img.load(); cnt = {k: 0 for k in m}
    lut = {hexrgb(k): hexrgb(v) for k, v in m.items()}
    for y in range(H):
        for x in range(W):
            r, g, b, al = q[x, y]
            if al == 0: continue
            t = lut.get((r, g, b))
            if t is not None: q[x, y] = t + (al,); cnt[rgbhex((r, g, b))] += 1
    fn = f'person_runner3d_anime_pix_{name}.png'
    img.save(out / fn, optimize=False)
    cols = len({q[x, y][:3] for y in range(H) for x in range(W) if q[x, y][3] > 0})
    meta['variants'][name] = {'file': fn, 'map': m, 'pixels': cnt, 'colours': cols}
(out / 'runner_colors.json').write_text(json.dumps(meta, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps(meta['variants'], ensure_ascii=False))
