"""灯台の岬：割り付け（CapePlan.cs の数字）を読んで、上から見た図・カメラから見た箱の絵・大きさの確かめを出す。
  python plan_map.py check [CapePlan.cs]            大きさ、すき間、画面への収まり
  python plan_map.py map 出力.png [CapePlan.cs]     上から見た図（ます＝人の背丈1つ分）
  python plan_map.py box 出力.png [CapePlan.cs]     固定アングルから見た箱の絵
  python plan_map.py relief 出力.png 線の表.txt     上から見た図に、彫った崖の線（削れた縁、岩のいちばん外、草花）を重ねる
  python plan_map.py plants 出力.png 線の表.txt [Cape_Plants.txt]  上の図に、組み合わせ A の草木（場所の表。段1 その2b）を重ねる
    線の表は、Unity のメニュー「灯台の岬（Phase 4 段1）/4 上から見た図の線を書き出す」が、Logs/cape_relief_lines.txt に書く
CapePlan.cs の代わりに「git:コミット」と書くと、そのコミットの版を読む。数字は、このファイルには書かない。
"""
import math, os, re, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
CS = 'Assets/PixelCity/Editor/Cape/CapePlan.cs'
NUM = r'-?\d*\.?\d+'


def load(src=None):
    if src and src.startswith('git:'):
        t = subprocess.run(['git', '-C', ROOT, 'show', f'{src[4:]}:{CS}'], capture_output=True, check=True).stdout.decode('utf-8')
    else:
        t = open(src or os.path.join(ROOT, CS), encoding='utf-8').read()
    fl = lambda s: [float(v) for v in re.findall(NUM, re.sub(r'(?<=\d)f\b', '', s))]
    pairs = lambda v: [(v[i], v[i + 1]) for i in range(0, len(v) - 1, 2)]
    p = {}
    for n in ('Base', 'Beach', 'QuayP', 'MidP', 'UpP'):
        m = re.search(r'Vector2\[\] ' + n + r' = (Round\()?P\(([^)]*)\)', t)
        if not m: q = smooth(pairs(fl(re.search(r'Vector2\[\] Shore = P\(([^)]*)\)', t)[1]))); p['Shore'] = q; p[n] = q + pairs(fl(re.search(r'BeachBack = P\(([^)]*)\)', t)[1])); continue
        q = pairs(fl(m[2]))
        if m[1]:
            for _ in range(3):
                q = [(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k) for a, b in zip(q, q[1:] + q[:1]) for k in (.25, .75)]
        p[n] = q
    for n in ('LowStair', 'HighStair', 'Lighthouse', 'Annex', 'PersonQuay', 'PersonUp', 'PersonRef'):
        p[n] = tuple(fl(re.search(r'\b' + n + r' = new Vector2\(([^)]*)\)', t)[1]))
    for n in ('LowAng', 'HighAng', 'LandL', 'LandDepth', 'Quay', 'Mid', 'Up', 'Bottom', 'Tread', 'StairW', 'RefPx', 'Riser'):
        p[n] = float(re.search(r'\b' + n + r' = (' + NUM + ')', t)[1])
    p['Look'] = fl(re.search(r'Look = new Vector3\(([^)]*)\)', t)[1])
    for n in ('FallFace', 'CaveFace'):
        m = re.search(r'\b' + n + r' = P\(([^)]*)\)', t)
        if m: p[n] = pairs(fl(m[1]))
    for n in ('CaveH', 'BeachStairEdge', 'BeachStairAt', 'BeachStairW', 'BeachTop', 'BeachRun'):
        m = re.search(r'\b' + n + r' = (' + NUM + ')', t)
        if m: p[n] = float(m[1])
    lv = {'Sea': 0., 'Quay': p['Quay'], 'Mid': p['Mid'], 'Up': p['Up']}
    p['Keeps'] = [(m[1], lv[m[2]], *fl(m[3])) for m in re.finditer(r'\bK\("([^"]+)", (\w+), ([^)]*)\)', t)]
    p['Sea'] = [k for k in p['Keeps'] if k[1] == 0]; p['Keeps'] = [k for k in p['Keeps'] if k[1] > 0]
    p['Circles'] = [(v[0], v[1], v[2], lv['Mid']) for v in [fl(x) for x in re.findall(r'new Vector3\(([^)]*)\)', (re.search(r'KeepMid = \{(.*?)\};', t) or [0, ''])[1])]]
    m = re.search(r'KeepQuay = new Vector3\(([^)]*)\)', t)
    if m: v = fl(m[1]); p['Circles'].append((v[0], v[1], v[2], lv['Quay']))
    p['Trees'], p['Shrubs'] = [], []
    for n in ('UpTrees', 'MidTrees'):
        m = re.search(n + r' =\s*\{(.*?)\};', t, re.S)
        if m: p['Trees'] += [(n[:-5], *fl(x)) for x in re.findall(r'\(([^)]*)\)', m[1])]
    for n in ('UpShrubs', 'MidShrubs', 'QuayShrubs'):
        m = re.search(n + r' = \{(.*?)\};', t, re.S)
        if m: p['Shrubs'] += [(n[:-6], *fl(x)) for x in re.findall(r'Vector3\(([^)]*)\)', m[1])]
    p['nLow'], p['nHigh'] = round((p['Mid'] - p['Quay']) / p['Riser']), round((p['Up'] - p['Mid']) / p['Riser'])
    return p


def smooth(q):  # 開いた線の角を、3回まるめる（CapePlan.Smooth と同じ）
    for _ in range(3): q = q[:1] + [(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k) for a, b in zip(q, q[1:]) for k in (.25, .75)] + q[-1:]
    return q


def sand(p, q): return min(p['BeachTop'], -2 + (p['BeachTop'] + 2) * min(seg(q, a, b) for a, b in zip(p['Shore'], p['Shore'][1:])) / p['BeachRun'])


def beach_steps(p, n=2):  # 岸壁から砂浜へ下りる階段の、踏み面の四角（上から）
    a, b = p['QuayP'][int(p['BeachStairEdge'])], p['QuayP'][int(p['BeachStairEdge']) + 1]; L = math.dist(a, b); t = ((b[0] - a[0]) / L, (b[1] - a[1]) / L); o = (t[1], -t[0]); c = (a[0] + (b[0] - a[0]) * p['BeachStairAt'], a[1] + (b[1] - a[1]) * p['BeachStairAt']); w = p['BeachStairW'] / 108
    f = lambda x, z: (c[0] + t[0] * x + o[0] * z / 54, c[1] + t[1] * x + o[1] * z / 54)
    return [[f(-w, i * p['Tread']), f(-w, (i + 1) * p['Tread']), f(w, (i + 1) * p['Tread']), f(w, i * p['Tread'])] for i in range(n)]


def turn(at, d, ang, x, z):
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return at[0] + d * (c * x - s * z) / 54, at[1] + (s * x + c * z) / 54


def quad(p, low, x0, x1, z0, z1):
    f = (lambda x, z: turn(p['LowStair'], 1, p['LowAng'], x, z)) if low else (lambda x, z: turn(p['HighStair'], -1, p['HighAng'], x, z))
    return [f(x0, z0), f(x1, z0), f(x1, z1), f(x0, z1)]


def run(p, low): return ((p['nLow'] if low else p['nHigh']) - 1) * p['Tread'] + 4


def rect(k):
    _, _, r, f, w, d, a = k
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return [(r + i * w / 2 * c - j * d / 2 * s, f + i * w / 2 * s + j * d / 2 * c) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]


def annex(p):  # 世界の軸に平行（画面では 45°）。半分の大きさは 56×38 ドット
    q = math.sqrt(.5)
    return [(p['Annex'][0] + (x + z * -1) * q, p['Annex'][1] + (x + z) * q) for x, z in ((-56 / 54, -38 / 54), (56 / 54, -38 / 54), (56 / 54, 38 / 54), (-56 / 54, 38 / 54))]


def seg(q, a, b):
    q, a, b = map(np.asarray, (q, a, b)); ab = b - a
    return float(np.linalg.norm(q - a - ab * np.clip(np.dot(q - a, ab) / np.dot(ab, ab), 0, 1)))


def edge(q, poly): return min(seg(q, poly[i - 1], poly[i]) for i in range(len(poly)))


def inside(q, poly):
    c = False
    for i in range(len(poly)):
        a, b = poly[i], poly[i - 1]
        if (a[1] > q[1]) != (b[1] > q[1]) and q[0] < (b[0] - a[0]) * (q[1] - a[1]) / (b[1] - a[1]) + a[0]: c = not c
    return c


GX, GY, GS = -15., -11., .05  # ますの表（0.05 ごと）


def mask(q):  # 多角形の中のます
    im = Image.new('1', (600, 400)); ImageDraw.Draw(im).polygon([((a - GX) / GS - .5, (b - GY) / GS - .5) for a, b in q], fill=1); return np.asarray(im)


def dist(q, closed=True):  # それぞれのますから、線までの距離
    X, Y = np.meshgrid(GX + (np.arange(600) + .5) * GS, GY + (np.arange(400) + .5) * GS); o = np.full(X.shape, 99.)
    for a, b in zip(q, q[1:] + (q[:1] if closed else [])): d = (b[0] - a[0], b[1] - a[1]); k = np.clip(((X - a[0]) * d[0] + (Y - a[1]) * d[1]) / (d[0] ** 2 + d[1] ** 2 + 1e-12), 0, 1); o = np.minimum(o, np.hypot(X - a[0] - d[0] * k, Y - a[1] - d[1] * k))
    return o


def gap(a, b):  # 2つの多角形のすき間（重なれば 0）
    if any(inside(q, b) for q in a) or any(inside(q, a) for q in b): return 0.
    return min(min(edge(q, b) for q in a), min(edge(q, a) for q in b))


class Cam:
    def __init__(s, look, d): s.k, s.d = look, d
    def __call__(s, r, f, h):
        df, dh, z30 = f - s.k[2], h - s.k[1], math.cos(math.pi / 6)
        z = s.d + df * z30 - dh * .5; px = 360 / math.tan(math.radians(15))
        return 640 + (r - s.k[0]) / z * px, 360 - (df * .5 + dh * z30) / z * px, z


def camera(p):
    lo, hi = 10., 80.; (r, f), m = p['PersonRef'], p['Mid'] / 54
    for _ in range(50):
        d = (lo + hi) / 2; c = Cam(p['Look'], d)
        if c(r, f, m)[1] - c(r, f, m + 1)[1] > p['RefPx']: lo = d
        else: hi = d
    return Cam(p['Look'], lo)


def check(p):
    c = camera(p); up, mid, quay, base = p['UpP'], p['MidP'], p['QuayP'], p['Base']; H = {k: p[k] / 54 for k in ('Quay', 'Mid', 'Up', 'Bottom')}
    pts = [(r, f, h) for r, f in base for h in (0, H['Bottom'])] + [(r, f, H['Up'] + .15) for r, f in up] + [(*p['Lighthouse'], H['Up'] + 194 / 54), (*p['Annex'], H['Up'] + 2)] + [(t[2], t[3], H[t[0]] + t[4]) for t in p['Trees']]
    s = [c(*q) for q in pts]; x0, x1, y0, y1 = min(a[0] for a in s), max(a[0] for a in s), min(a[1] for a in s), max(a[1] for a in s)
    print(f'カメラの距離 {c.d:.3f}、画面 x {x0:.0f}〜{x1:.0f}（{(x1 - x0) / 12.8:.1f}%）、y {y0:.0f}〜{y1:.0f}（{(y1 - y0) / 7.2:.1f}%）、いちばん上は {pts[min(range(len(s)), key=lambda i: s[i][1])]}')
    for n, l in (('PersonQuay', 'Quay'), ('PersonUp', 'Up'), ('PersonRef', 'Mid')): print(n, f'{c(*p[n], H[l])[1] - c(*p[n], H[l] + 1)[1]:.1f}画素')
    low, high = quad(p, True, 0, run(p, True) + p['LandL'] + 7, -17, 60), quad(p, False, 0, run(p, False), -13, 84)
    for k in p['Keeps']:
        q = rect(k); own, over = {p['Quay']: (quay, [mid, up]), p['Mid']: (mid, [up]), p['Up']: (up, [])}[k[1]]
        thick = {p['Quay']: 13, p['Mid']: 13, p['Up']: 0}[k[1]]
        row = [f'縁まで {min(edge(a, own) if inside(a, own) else -edge(a, own) for a in q):.2f}'] + ([f"上の崖まで {min(gap(q, o) for o in over):.2f}"] if over else [])
        if k[1] == p['Quay']: row.append(f'下の階段まで {gap(q, low):.2f}')
        else: row.append(f'上の階段まで {gap(q, high):.2f}')
        row.append('木 %.2f' % min([9.] + [max(edge((t[2], t[3]), q) * (0 if inside((t[2], t[3]), q) else 1) - .3, 0) for t in p['Trees'] if p[t[0]] == k[1]] + [max(edge((t[1], t[2]), q) * (0 if inside((t[1], t[2]), q) else 1) - t[3] * .6, 0) for t in p['Shrubs'] if p[t[0]] == k[1]]))
        print('  ' + k[0], f'{k[4]}×{k[5]}', '、'.join(row))
    an, lh = annex(p), p['Lighthouse']
    if 'FallFace' in p:
        solid = [up, mid, quay]; shore = p['Beach']
        for k in p['Sea']: q = rect(k); print('  ' + k[0], f'{k[4]}×{k[5]}', f"崖・岸壁まで {min(gap(q, o) for o in solid):.2f}、砂浜まで {gap(q, shore):.2f}、台の縁まで {min(edge(a, base) if inside(a, base) else -edge(a, base) for a in q):.2f}")
        (a, b), (e, g) = p['FallFace'], p['CaveFace']; m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2); dn = lambda q, polys: next((s for s in np.arange(.02, 12, .02) if any(inside((q[0], q[1] - s), o) for o in polys)), 99)
        print(f"  滝の崖 幅 {math.dist(a, b):.2f}、洞窟の場所 幅 {math.dist(e, g):.2f}、滝の崖の前の海（左端・中・右端） {', '.join(f'{dn(q, [quay, shore, up]):.2f}' for q in ((a[0] + .1, a[1]), m, (b[0] - .1, b[1])))}")
        for f in (-1.8, -2.5, -3.2, -3.9): xs = np.arange(-9, 0, .02); w = [x for x in xs if not any(inside((x, f), o) for o in (up, mid, quay))]; print(f'  入り江の幅（奥 {f}）：{len(w) * .02:.2f}（砂浜を除くと {len([x for x in w if not inside((x, f), shore)]) * .02:.2f}）')
        h = np.minimum(p['BeachTop'], -2 + (p['BeachTop'] + 2) * dist(p['Shore'], False) / p['BeachRun']); m = mask(shore) & ~mask(quay) & (h > .5); col = m.sum(0) * GS; col = col[col > 0]
        print(f'  砂浜 横 {len(col) * GS:.2f}、奥行き 最大 {col.max():.2f}・真ん中の値 {np.median(col):.2f}、面積 {m.sum() * GS * GS:.1f}、段の下の砂の高さ {[round(sand(p, q), 1) for q in beach_steps(p)[-1][1:3]]}')
        st = [q for s in beach_steps(p) for q in s]; print('  砂浜への階段から、空けておく所まで', {k[0]: round(gap(st[:4], rect(k)), 2) for k in p['Keeps'] if k[1] == p['Quay']})
    flat = [(mask(o) & (dist(o) > .1) & ~np.any([mask(v) | (dist(v) < .2) for v in n], 0)).sum() * GS * GS for o, n in ((quay, [mid, low]), (mid, [up, high]))]; print(f'  面積の見込み：岸壁 {flat[0]:.1f}、中の段 {flat[1]:.1f}')
    print(f"  灯台のまわり {edge(lh, up) - 41 / 54:.2f}、付属の建物のまわり {min(edge(a, up) for a in an):.2f}、2つの間 {edge(lh, an) - 41 / 54:.2f}")
    near = [(round(min(math.dist(t[2:4], lh) - 41 / 54, edge(t[2:4], an)), 2), t[2:4]) for t in p['Trees'] if t[0] == 'Up'] + [(round(min(math.dist(t[1:3], lh) - 41 / 54, edge(t[1:3], an)), 2), t[1:3]) for t in p['Shrubs'] if t[0] == 'Up']
    if near: print('  建物に近い木（幹まで）', sorted(near)[:4])
    fs = np.arange(-12, 9, .05)
    for r in np.arange(-12, 10.1, 2):
        col = {n: [f for f in fs if inside((r, f), p[n])] for n in ('Base', 'QuayP', 'MidP', 'UpP')}
        q = [f for f in col['QuayP'] if not inside((r, f), mid) and not inside((r, f), up)]; m = [f for f in col['MidP'] if not inside((r, f), up)]; land = col['QuayP'] + col['MidP'] + col['UpP']
        if not land or not col['Base']: continue
        print(f'  横 {r:+.0f}：手前の海 {min(land) - min(col["Base"]):.2f}、岸壁 {len(q) * .05:.2f}、中の段 {len(m) * .05:.2f}、上の段 {len(col["UpP"]) * .05:.2f}、うしろの余り {max(col["Base"]) - max(land):.2f}')


def draw(p, scale=44, view=(-14.4, 12.6, -10.0, 8.4)):
    x0, x1, y0, y1 = view; ss = 2; s = scale * ss; W, H = round((x1 - x0) * s), round((y1 - y0) * s)
    im = Image.new('RGB', (W, H), (24, 26, 32)); d = ImageDraw.Draw(im, 'RGBA'); T = lambda q: ((q[0] - x0) * s, (y1 - q[1]) * s)
    def poly(q, fill, line=(0, 0, 0, 255), w=2):
        d.polygon([T(a) for a in q], fill=fill)
        if line: d.line([T(a) for a in q + q[:1]], fill=line, width=w * ss)
    poly(p['Base'], (44, 84, 124, 255)); poly(p['Beach'], (214, 178, 116, 255)); poly(p['QuayP'], (158, 142, 124, 255)); poly(p['MidP'], (92, 124, 66, 255)); poly(p['UpP'], (128, 160, 84, 255))
    for low in (True, False):
        n, r = (p['nLow'] if low else p['nHigh']), run(p, low); poly(quad(p, low, 0, r, 0, p['StairW']), (212, 200, 178, 255))
        for i in range(1, n): q = quad(p, low, i * p['Tread'], i * p['Tread'], 0, p['StairW']); d.line([T(q[0]), T(q[3])], fill=(90, 80, 70, 255), width=ss)
    r = run(p, True); poly(quad(p, True, r, r + p['LandL'], 0, p['LandDepth']), (196, 184, 162, 255))
    for g in range(math.ceil(x0), int(x1) + 1): d.line([T((g, y0)), T((g, y1))], fill=(255, 255, 255, 46), width=ss)
    for g in range(math.ceil(y0), int(y1) + 1): d.line([T((x0, g)), T((x1, g))], fill=(255, 255, 255, 46), width=ss)
    col = {p['Quay']: (255, 150, 60), p['Mid']: (255, 226, 70), p['Up']: (120, 220, 255)}
    for k in p['Keeps']: poly(rect(k), col[k[1]] + (120,), col[k[1]] + (255,), 3)
    for a, b, q, y in p['Circles']: d.ellipse([T((a - q, b + q)), T((a + q, b - q))], fill=col[y] + (120,), outline=col[y] + (255,), width=3 * ss)
    if 'FallFace' in p:
        for q in beach_steps(p): poly(q, (212, 200, 178, 255), w=1)
        for k in p['Sea']: poly(rect(k), (90, 235, 225, 110), (90, 235, 225, 255), 3)
        for n, c in (('FallFace', (80, 220, 255, 255)), ('CaveFace', (255, 90, 220, 255))): d.line([T(q) for q in p[n]], fill=(0, 0, 0, 255), width=11 * ss); d.line([T(q) for q in p[n]], fill=c, width=7 * ss)
    for t in p['Trees']: d.ellipse([T((t[2] - .3, t[3] + .3)), T((t[2] + .3, t[3] - .3))], fill=(40, 90, 50, 255) if t[1] != 1 else (226, 130, 170, 255))
    lh, R = p['Lighthouse'], 41 / 54; d.ellipse([T((lh[0] - R, lh[1] + R)), T((lh[0] + R, lh[1] - R))], fill=(244, 240, 232, 255), outline=(170, 30, 40, 255), width=4 * ss); poly(annex(p), (222, 160, 118, 255))
    for n in ('PersonQuay', 'PersonUp'): q = p[n]; d.ellipse([T((q[0] - .17, q[1] + .17)), T((q[0] + .17, q[1] - .17))], fill=(235, 40, 40, 255), outline=(255, 255, 255, 255), width=ss)
    ft = ImageFont.truetype('C:/Windows/Fonts/meiryo.ttc', round(s * .27))
    def text(q, w, body):  # 長方形の幅 w に入るように、折り返す
        n = max(2, int(w / .29)); rows = [body[i:i + n] for i in range(0, len(body), n)]; x, y = T(q)
        for i, row in enumerate(rows): d.text((x, y + (i - (len(rows) - 1) / 2) * s * .33), row, font=ft, fill=(255, 255, 255, 255), stroke_width=2 * ss, stroke_fill=(0, 0, 0, 255), anchor='mm')
    for k in p['Sea']: text((k[2], k[3]), 2.8, k[0].split('：')[1])
    if 'FallFace' in p: (a, b), (e, g) = p['FallFace'], p['CaveFace']; text(((a[0] + b[0]) / 2 + .1, a[1] - .42), 3, '滝の崖'); text(((e[0] + g[0]) / 2, e[1] - .42), 3, '洞窟')
    for k in p['Keeps']: b = k[0].split('：')[1]; text((k[2] + (-3.6 if b == '道' else 0), k[3] - (.45 if b == '道' else 0)), min(k[4], 3) - .2, b)
    for q, b in ((p['Lighthouse'], '灯台'), (p['Annex'], '付属の建物'), ((sum(a[0] for a in p['Beach']) / len(p['Beach']), min(a[1] for a in p['Beach']) + .6), '砂浜')): text((q[0], q[1] - (1.05 if b == '灯台' else 1.5 if b == '付属の建物' else 0)), 3, b)
    return im.resize((W // ss, H // ss), Image.LANCZOS)


RELIEF = {'lawn': (250, 250, 250), 'rock': (232, 84, 46), 'flat': (255, 64, 200), 'green': (40, 200, 70), 'vine': (150, 255, 60)}


def relief(p, path, scale=88, view=(-14.4, 12.6, -10.0, 8.4), cards=True):  # 上から見た図に、彫った崖の線を重ねる。cards：前の草木（板）の場所も
    im = draw(p, scale, view); d = ImageDraw.Draw(im); T = lambda q: ((q[0] - view[0]) * scale, (view[3] - q[1]) * scale); w = scale / 88
    rows = [ln.rstrip('\n').split('\t') for ln in open(path, encoding='utf-8-sig') if '\t' in ln]; rows = [(n, [tuple(float(v) for v in q.split(',')) for q in s.split()]) for n, s in rows]
    deep = lambda q, o, m: inside(q, o) and edge(q, o) > m

    def path_(q, col, wide, skip=lambda v: False, jump=.8, least=1):  # 飛んだ所と、下にかくれる所で、線を切る
        run_ = []
        for v in q + [None]:
            cut = v is None or skip(v)
            if run_ and (cut or math.dist(run_[-1], v) > jump):
                if len(run_) > least: d.line([T(a) for a in run_], fill=col, width=max(1, round(wide * w)), joint='curve')
                run_ = []
            if not cut: run_.append(v)

    def dense(q): return [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for a, b in zip(q, q[1:] + q[:1]) for n in [max(1, round(math.dist(a, b) / .05))] for i in range(n)] + q[:1]
    up, mid = p['UpP'], p['MidP']
    for n, q in rows:
        if n == 'lawn_up': path_(dense(q), RELIEF['lawn'], 5)
        elif n == 'lawn_mid': path_(dense(q), RELIEF['lawn'], 5, lambda v: inside(v, up) or edge(v, up) < .12)
        elif n.startswith('rock_'): path_(q, RELIEF['rock'], 6, lambda v: deep(v, up, .45) or n == 'rock_mid' and (inside(v, up) or deep(v, mid, .45)), .45, 5)
    for n, q in rows:
        if n.startswith('flat_'): path_(q, RELIEF['flat'], 13)
    for n, q in rows:
        if cards and n in ('green', 'vine'):
            r = (6 if n == 'green' else 8) * w
            for a in q: x, y = T(a); d.ellipse((x - r, y - r, x + r, y + r), fill=RELIEF[n], outline=(0, 0, 0))
    return im


TABLE = 'Assets/PixelCity/Art/Models/Cape1/Cape_Plants.txt'
BLOOM = {'violet': (160, 110, 220), 'cream': (250, 215, 180), 'white': (250, 250, 240), 'gold': (245, 170, 40), 'yellow': (250, 230, 70), 'red': (225, 60, 50), 'fern': (40, 130, 60)}


def plants(p, path, table=None, scale=88, view=(-14.4, 12.6, -10.0, 8.4)):  # 彫った崖の図に、草木の表を重ねる
    rows = [ln.rstrip('\n').split('\t') for ln in open(table or os.path.join(ROOT, TABLE), encoding='utf-8-sig') if ln[0] != '#' and '\t' in ln][1:]
    rows = [(r[0], r[1], *[float(v) for v in r[2:9]]) for r in rows]; lv = lambda y: 'Up' if abs(y - p['Up']) < 4 else 'Mid' if abs(y - p['Mid']) < 4 else 'Quay' if abs(y - p['Quay']) < 4 else None
    p['Trees'], p['Shrubs'] = [], []; im = relief(p, path, scale, view, cards=False); d = ImageDraw.Draw(im); T = lambda x, y: ((x - view[0]) * scale, (view[3] - y) * scale); f = ImageFont.truetype('C:/Windows/Fonts/meiryo.ttc', round(scale * .2))
    def oval(x, y, rx, ry, turn=0., **k): c, s = math.cos(turn), math.sin(turn); d.polygon([T(x + rx * math.cos(a) * c - ry * math.sin(a) * s, y + rx * math.cos(a) * s + ry * math.sin(a) * c) for a in [i * math.pi / 14 for i in range(28)]], **k)
    for k, n, r, q, y, a, b, c, e in rows:
        if k == '草の群れ': oval(r, q, a / 54, b / 54, c, fill=(150, 200, 60), outline=(70, 110, 20))
    for k, n, r, q, y, a, b, c, e in rows:
        if k == '縁の束': oval(r, q, a / 108, .11, fill=(60, 190, 70), outline=(0, 60, 0))
        elif k == '棚の株': oval(r, q, .06, .06, fill=(90, 220, 90), outline=(0, 60, 0))
        elif k == 'つる': g = math.radians(a); d.line([T(r, q), T(r + math.cos(g) * b / 160, q + math.sin(g) * b / 160)], fill=(150, 255, 60), width=max(2, round(scale * .035)))
        elif k == '草花の群れ':
            for i in range(round(a)): g, w = b + i * 2.39996, (11.5 / 54) * math.sqrt(i + .25); oval(r + math.cos(g) * w * 1.15, q + math.sin(g) * w * 1.05, .1, .1, fill=BLOOM[n], outline=(60, 40, 40))
    for k, n, r, q, y, a, b, c, e in rows:
        if k == '低木': w = a * .8; oval(r, q, w, w, fill=(110, 170, 40) if lv(y) else (150, 210, 70), outline=(20, 50, 10))
    for k, n, r, q, y, a, b, c, e in rows:
        if k == '木': w = a * (.3 if n == '針葉樹' else .6); oval(r, q, w, w, outline=(20, 70, 30) if n != '花の咲く木' else (220, 60, 130), width=max(2, round(scale * .04))); oval(r, q, .1, .1, fill=(80, 40, 20)); d.text(T(r + .12, q + .12), f'{a:.2f}', font=f, fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))
    return im


def box(p):
    c = camera(p); Z = np.zeros((720, 1280)); C = np.full((720, 1280, 3), (236, 190, 110), np.uint8)
    def tri(a, b, e, col):
        a, b, e = c(*a), c(*b), c(*e); x0, x1 = int(max(0, min(a[0], b[0], e[0]))), int(min(1279, max(a[0], b[0], e[0]) + 1)); y0, y1 = int(max(0, min(a[1], b[1], e[1]))), int(min(719, max(a[1], b[1], e[1]) + 1))
        D = (b[0] - a[0]) * (e[1] - a[1]) - (e[0] - a[0]) * (b[1] - a[1])
        if x1 <= x0 or y1 <= y0 or abs(D) < 1e-6: return
        X, Y = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5); u = ((X - a[0]) * (e[1] - a[1]) - (e[0] - a[0]) * (Y - a[1])) / D; v = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / D
        z = 1 / a[2] + (1 / b[2] - 1 / a[2]) * u + (1 / e[2] - 1 / a[2]) * v; s = np.s_[y0:y1 + 1, x0:x1 + 1]; m = (u >= 0) & (v >= 0) & (u + v <= 1) & (z > Z[s]); Z[s][m] = z[m]; C[s][m] = col
    def ear(q):
        ids = list(range(len(q)))
        if sum(q[i - 1][0] * q[i][1] - q[i][0] * q[i - 1][1] for i in ids) < 0: ids.reverse()
        cr = lambda a, b, e: (q[b][0] - q[a][0]) * (q[e][1] - q[a][1]) - (q[b][1] - q[a][1]) * (q[e][0] - q[a][0]); o = []
        while len(ids) > 3:
            for k in range(len(ids)):
                a, b, e = ids[k - 1], ids[k], ids[(k + 1) % len(ids)]
                if cr(a, b, e) > 1e-9 and not any(cr(a, b, w) >= 0 and cr(b, e, w) >= 0 and cr(e, a, w) >= 0 for w in ids if w not in (a, b, e)): o.append((a, b, e)); ids.pop(k); break
            else: break
        return o + [tuple(ids[:3])]
    def prism(q, y0, y1, top, side):
        y0, y1 = y0 / 54, y1 / 54
        for i, j, k in ear(q): tri((*q[i], y1), (*q[j], y1), (*q[k], y1), top)
        for a, b in zip(q, q[1:] + q[:1]): g = .7 + .3 * abs(b[0] - a[0]) / (math.dist(a, b) + 1e-9); e = tuple(int(v * g) for v in side); tri((*a, y0), (*a, y1), (*b, y1), e); tri((*a, y0), (*b, y1), (*b, y0), e)
    prism(p['Base'], p['Bottom'], 0, (50, 90, 140), (120, 80, 60)); prism(p['QuayP'], 0, p['Quay'], (165, 145, 125), (120, 105, 95)); prism(p['MidP'], 0, p['Mid'], (95, 125, 65), (130, 105, 90)); prism(p['UpP'], 0, p['Up'], (110, 145, 75), (140, 110, 90))
    if 'Shore' in p:
        g = .15; h = lambda x, y: sand(p, (x, y)) / 54
        for x in np.arange(-7, 1.5, g):
            for y in np.arange(-8.5, -2.5, g):
                if inside((x + g / 2, y + g / 2), p['Beach']): a, b, e, f = [(u, v, h(u, v)) for u, v in ((x, y), (x + g, y), (x + g, y + g), (x, y + g))]; s = (214, 178, 116) if h(x, y) > 3 / 54 else (170, 130, 90); tri(a, b, e, s); tri(a, e, f, s)
        for i, q in enumerate(beach_steps(p)): prism(q, 0, p['Quay'] - 8 * (i + 1), (225, 215, 200) if i % 2 else (205, 195, 180), (150, 130, 120))
        (a, b), (e, k) = p['FallFace'], p['CaveFace']; o = .03
        for u, v, y1, c1 in ((a, b, p['Mid'] / 54, (80, 220, 255)), (e, k, p['CaveH'], (255, 90, 220))): u, v = (u[0], u[1] - o), (v[0], v[1] - o); tri((*u, 0), (*u, y1), (*v, y1), c1); tri((*u, 0), (*v, y1), (*v, 0), c1)
        for k in p['Sea']: prism(rect(k), 0, 1, (90, 235, 225), (90, 235, 225))
    else: prism(p['Beach'], 0, 9, (214, 178, 116), (200, 160, 100))
    for low, y in ((True, p['Quay']), (False, p['Mid'])):
        for i in range(p['nLow'] if low else p['nHigh']): prism(quad(p, low, i * p['Tread'], (i + 1) * p['Tread'], 0, p['StairW']), y, y + (i + 1) * p['Riser'], (225, 215, 200) if i % 2 else (205, 195, 180), (150, 130, 120))
    r = run(p, True); prism(quad(p, True, r, r + p['LandL'], 0, p['LandDepth']), p['Quay'], p['Mid'] + 1, (200, 190, 175), (150, 130, 120))
    ring = lambda q, R: [(q[0] + R * math.cos(t * math.pi / 12), q[1] + R * math.sin(t * math.pi / 12)) for t in range(24)]
    prism(ring(p['Lighthouse'], .6), p['Up'], p['Up'] + 194, (150, 60, 60), (235, 225, 215)); prism(annex(p), p['Up'], p['Up'] + 86, (90, 90, 130), (230, 190, 150))
    for k in p['Keeps']: prism(rect(k), k[1], k[1] + 2, (250, 205, 80), (250, 205, 80))
    for t in p['Trees']: prism(ring(t[2:4], .3), p[t[0]], p[t[0]] + t[4] * 54, (50, 110, 60), (40, 90, 50) if t[1] != 1 else (226, 130, 170))
    for n, l in (('PersonQuay', 'Quay'), ('PersonUp', 'Up')): prism(ring(p[n], .15), p[l], p[l] + 54, (220, 30, 30), (220, 30, 30))
    return Image.fromarray(C)


if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == 'check': check(load(a[1] if len(a) > 1 else None))
    elif a[0] == 'relief': relief(load(), a[2]).save(a[1])
    elif a[0] == 'plants': plants(load(), a[2], a[3] if len(a) > 3 else None).save(a[1])
    else: (draw if a[0] == 'map' else box)(load(a[2] if len(a) > 2 else None)).save(a[1])
