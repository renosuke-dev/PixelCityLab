# 2026-12-23 PixelCityLab（指示：Phase 2 人の目線での描き込みの試し）：Codex の原案（SourceArt/テクスチャ原案/pbt-*.png）を、版 PA・PB の絵に整形する。Claude Code が書いた。
# - 原案の 1ドットを読み取り（1枚＝256×256 マス。マスごとに中央の値）、「まわりとの明るさの差」だけを段（−2〜+2）にする。色は、今の絵の色から作った 5段だけを使う。
# - 今の絵の割り付け（板・瓦の継ぎ目の暗い線、上の明るい列）は、そのまま残す。
# - 細い部材の帯（strip）：幅ごとに、縁の線と木目・塗りのむらを描いた帯を並べた絵。UV は、形を作る側（C#・Blender）が、面の幅に合う帯へ合わせる。
#   python make_textures.py <出力フォルダ>   （今あるファイルには上書きしない名前 pbt_*）
import sys, json
from pathlib import Path
import numpy as np
from PIL import Image
ROOT = Path(__file__).resolve().parents[2]
SRC, TEX = ROOT / 'SourceArt/テクスチャ原案', ROOT / 'Assets/PixelCity/Art/Textures'
N = 256
def cells(name):
    a = np.asarray(Image.open(SRC / f'pbt-{name}-codex-20261223.png').convert('RGB')).astype(float); s = a.shape[0] / N
    c = ((np.arange(N) + .5) * s).astype(int); return np.median(np.stack([a[np.ix_(np.clip(c + d, 0, a.shape[0] - 1), np.clip(c + e, 0, a.shape[1] - 1))] for d in (-1, 0, 1) for e in (-1, 0, 1)]), 0)
def lum(a): return a @ np.array([.299, .587, .114])
def box(a, ry, rx):
    for ax, r in ((0, ry), (1, rx)): a = sum(np.roll(a, k, ax) for k in range(-r, r + 1)) / (2 * r + 1)
    return a
def steps(l, ry, rx, cut=(6, 26, 84, 97)):
    """まわりとの明るさの差を、割合で −2〜+2 の段にする（cut：下から何 % までが −2・−1、上から +1・+2）。"""
    d = l - box(l, ry, rx); q = np.percentile(d, cut); return np.digitize(d, q) - 2
def rows_inside(l, thr=.72):
    """板の継ぎ目の線を除いた、板の中の行の番号。"""
    m = np.median(l, 1); ref = np.array([np.median(m[max(0, i - 12):i + 13]) for i in range(len(m))]); ok = m > ref * thr; ok &= np.roll(ok, 1) & np.roll(ok, -1); return np.flatnonzero(ok)
def hexrgb(s): return np.array([int(s[i:i + 2], 16) for i in (0, 2, 4)], float)
def ramp(base, f=(.70, .86, 1., 1.09, 1.2)): return np.clip(np.stack([hexrgb(base) * k if isinstance(base, str) else np.asarray(base, float) * k for k in f]), 0, 255)

def grain(name, ry=3, rx=10, cut=(5, 24, 86, 97)):
    """横に流れる木目の段（板の継ぎ目の行を抜いて、詰めた物）。"""
    l = lum(cells(name)); r = rows_inside(l); g = steps(l[r], ry, rx, cut); return g

# ---------------- 帯（strip） ----------------
WID = [2, 3, 4, 6, 8, 10, 12, 16]      # 帯の幅（ドット）
LEN = 128
def layout():
    """帯の置き場所：{(向き, 幅): 下の行}。向き H＝横の部材（上の縁が明るく、下の縁が暗い）、V＝縦の部材（両方の縁が暗い）。板を並べた広い面は、別の絵（planks）。"""
    y, at = 0, {}
    for o in 'HV':
        for w in WID: at[(o, w)] = y; y += w
        y = (y + 3) // 4 * 4 if o == 'H' else y
    assert y <= 128; return at
def strips(g, seam=True, seed=3):
    """段の番号（0〜4）の絵 128×128（行 0 が下）。"""
    at = layout(); idx = np.full((128, LEN), 2); rng = np.random.default_rng(seed)
    def crop(w): y = rng.integers(0, g.shape[0] - w); x = rng.integers(0, N); return np.roll(g, -x, 1)[y:y + w, :LEN]
    for (o, w), y in at.items():
        b = crop(w).copy()
        if w <= 3: b = np.clip(b, -1, 1)
        if o == 'H': b[0] = -2 if w > 2 else -1; b[-1] = np.where(b[-1] < 0, 0, 1)
        elif w >= 3: b[0] = b[-1] = np.where(np.minimum(b[0], b[-1]) < -1, -2, -1) if w < 6 else -2
        if seam and w >= 4: b[:, 0] = -2; b[1:-1, 1] = 1
        idx[y:y + w] = np.clip(b + 2, 0, 4)
    return idx
def planks(g, seed=4, bh=8):
    """幅の広い面（軒の裏など）：8ドットの板 8枚（128×64）。"""
    rng = np.random.default_rng(seed); idx = np.zeros((64, LEN), int)
    for k in range(64 // bh):
        y = rng.integers(0, g.shape[0] - bh); b = np.roll(g, -rng.integers(0, N), 1)[y:y + bh, :LEN] + rng.choice([0, 0, -1, 0]); b[0] = -2; b[-1] = np.maximum(b[-1], 0); b[:, rng.integers(0, LEN)] = -2; idx[k * bh:k * bh + bh] = np.clip(b + 2, 0, 4)
    return idx
def save(out, name, rgb_bottom_up):
    p = Path(out) / name; assert not p.exists(), p; p.parent.mkdir(parents=True, exist_ok=True); a = np.clip(np.rint(rgb_bottom_up), 0, 255).astype(np.uint8)[::-1]; Image.fromarray(a).save(p); return f'{name} {a.shape[1]}x{a.shape[0]} 色 {len(np.unique(a.reshape(-1, 3), axis=0))}'

# ---------------- 住宅 ----------------
def tex(rel): return np.asarray(Image.open(TEX / rel).convert('RGB'))[::-1].astype(float)     # 行 0 が下
def wall(g):
    """外壁の板張り：今の絵の板の割り付け（1段 8ドット）・継ぎ目の線・上の明るい列はそのまま。板 1枚の中に、原案の木目を段で入れる。"""
    a = tex('Sample4/wall_wood_s4e.png'); key = {tuple(hexrgb(k)): v for k, v in {'875A3D': 1, '976545': 2, 'A2704E': 3, '9B755B': 2}.items()}; T = np.stack([hexrgb(h) for h in ('6E4830', '875A3D', '976545', 'A2704E', 'B07E5A')]); gray = np.stack([hexrgb(h) for h in ('705341', '86634C', '9B755B', 'A67F64', 'B38C70')]); o = a.copy()
    for r in range(16):
        y0 = 8 * r; band = np.roll(g, 37 * r, 1)[(r * 11) % (g.shape[0] - 8):][:8, :128]
        for y in range(8):
            for x in range(128):
                c = tuple(a[y0 + y, x])
                if c in key: i = int(np.clip(key[c] + band[y, x], 0, 4)); o[y0 + y, x] = (gray if c == tuple(hexrgb('9B755B')) else T)[i]
    return o
def roof(l):
    """屋根の瓦：今の絵の 1枚ごとの色と継ぎ目の線はそのまま。1枚の中に、原案の石のはがれ・欠けを段で入れる。"""
    a = tex('Sample4/roof_slate_s4e.png'); tones = [hexrgb(h) for h in ('3E4054', '494B60', '55566D', '5D5F77', '6E6F81')]; key = {tuple(t): i for i, t in enumerate(tones)}
    g = steps(l, 6, 6, (6, 20, 88, 97)); m = l < np.median(l) * .68; m |= np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1); g[m] = 0; o = a.copy()
    for y in range(256):
        for x in range(256):
            c = tuple(a[y, x])
            if c in key: o[y, x] = tones[int(np.clip(key[c] + g[y, x], 0, 4))]
    return o
def overlay(rel, g, pick, f=(.74, .87, 1., 1.09)):
    """1枚の絵（扉・窓の枠）の、pick に合う色の所だけに、木目の段を掛ける。"""
    a = tex(rel); o = a.copy(); h, w = a.shape[:2]; s = np.clip(g[:h, :w], -2, 1)
    for y in range(h):
        for x in range(w):
            if pick(a[y, x]): o[y, x] = a[y, x] * f[int(s[y, x]) + 2]
    return o

def match(rgb, target):
    """絵の平均の色（光の量で）を、今の絵の平均の色に合わせる（段の数は変わらない）。"""
    f = lambda a: np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4); g = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)
    l = f(np.asarray(rgb, float)[..., :3] / 255); t = f(np.array(target) / 255); return np.round(np.clip(g(l * (t / l.reshape(-1, 3).mean(0))), 0, 1) * 255).astype(np.uint8)
def gate_fields(path):
    """東口の門（Blender のスクリプトが読む）：鉄の塗りのむらの段・さびの印・石の段・板の段。行 0 が下。"""
    c = cells('steel')[::-1]; l = lum(c); red = c[..., 0] - c[..., 2]; rust = np.where(red > 34, 2, np.where(red > 11, 1, 0)); g = steps(l, 2, 2, (.5, 6, 97, 99.7)); g[rust > 0] = 0; print('rust', [(rust == i).mean().round(4) for i in (1, 2)])      # 塗りのむらは、小さく少なく（広い点は、迷彩の柄に見える）
    s = cells('stone')[::-1][::2, ::2]; sl = lum(s); st = np.digitize(sl, np.percentile(sl, (5, 22, 50, 92)))
    b = lum(cells('board'))[::-1]; bd = steps(b, 9, 9, (.8, 14, 90, 100)); bd = np.vstack([bd[:20], bd[-12:]])      # 下の 20 行と、雨だれのある上の 12 行
    np.savez(path, steel=g, rust=rust, stone=st, board=bd)

if __name__ == '__main__':
    if sys.argv[1] == '--gate': gate_fields(sys.argv[2]); sys.exit()
    out = Path(sys.argv[1]); log = []
    paint, plank, timber, deck = grain('paint-wood', cut=(4, 20, 88, 97)), grain('wood-plank'), None, grain('deck')
    tl = lum(cells('timber')).T; timber = steps(tl[rows_inside(tl)], 3, 10, (6, 25, 85, 96))              # 縦の木目を、横に
    steel = steps(lum(cells('steel')), 5, 5, (5, 18, 88, 97)).T                                              # 縦のすり傷・しみを、横に（長さの向き）
    gray = np.stack([np.full(3, 255 * k) for k in (.62, .80, .90, .96, 1.)])                                 # 帯は灰色で作り、部材の色は材質の色で掛ける（いちばん多い段＝0.90）
    log.append(save(out, 'pbt_strip_wood.png', gray[strips(paint)])); log.append(save(out, 'pbt_strip_metal.png', gray[strips(steel, seam=False, seed=5)]))
    log.append(save(out, 'pbt_planks_wood.png', gray[planks(paint)])); log.append(save(out, 'pbt_planks_metal.png', gray[planks(steel, bh=32)]))
    log.append(save(out, 'pbt_house_wall.png', wall(plank))); log.append(save(out, 'pbt_house_roof.png', roof(lum(cells('slate')))))
    log.append(save(out, 'door_pbt_house.png', overlay('Sample4/door_house_s4e.png', timber[8:].T[:, ::-1][:64, :32], lambda c: c[0] - c[2] > 34 and c[0] < 170 and c[1] < 115)))
    log.append(save(out, 'window_pbt_frame.png', overlay('Sample4/windowframe_cafe.png', paint[20:], lambda c: c[0] > 190, (.86, .93, 1., 1.03))))
    # ---------------- 橋 ----------------
    T = np.stack([hexrgb(h) for h in ('55402D', '745238', '8E6848', 'A67C57', 'BC9470')]); gap = hexrgb('2B2119')
    # 床板：今の絵と同じ約16cm（5ドット）の板を 16枚と、6ドットの板を 8枚（合わせて 128ドット＝4m）。継ぎ目の線・上の明るい列・釘 2本
    rng = np.random.default_rng(11); o = np.zeros((128, 128, 3)); y = 0; hs = [5] * 16 + [6] * 8; rng.shuffle(hs)
    for k, h in enumerate(hs):
        x0 = rng.integers(0, 256); b = np.roll(deck, -x0, 1)[rng.integers(0, deck.shape[0] - h):][:h, :128] + rng.choice([-1, 0, 0, 0, 1]) + 2; b = np.clip(b, 0, 4); q = T[b]; q[0] = gap
        if k % 3 == 0: q[-1] = T[np.clip(b[-1] + 1, 0, 4)]
        j = int(rng.integers(0, 128)); q[1:, j] = gap                                                       # 板の突き合わせ
        for nx in ((j - 3) % 128, (j + 3) % 128): q[h // 2, nx] = hexrgb('3A332E'); q[h // 2, (nx + 1) % 128] = T[3]
        o[y:y + h] = q; y += h
    assert y == 128; log.append(save(out, 'pbt_bridge_deck.png', match(o, (153.6, 113.4, 79.9))))     # br_wood_deck.png の平均
    log.append(save(out, 'pbt_bridge_rail.png', match(T[strips(timber, seam=False, seed=9)], (148.1, 110.0, 79.2))))      # br_wood_rail.png の平均
    st = lum(cells('stone')); S = np.stack([hexrgb(h) for h in ('5B5751', '7C776D', '8F8778', 'A79E8B', 'C0B49B')]); g = steps(st, 14, 14, (8, 30, 80, 95)); log.append(save(out, 'pbt_bridge_stone.png', S[g[::2, ::2] + 2]))
    json.dump({f'{o}{w}': y for (o, w), y in layout().items()}, open(out / 'pbt_strips.json', 'w')); print('\n'.join(log))
