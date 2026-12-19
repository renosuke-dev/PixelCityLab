# 2026-12-19（指示：Phase 2 陸上競技場 その3c-1 北側のつなぎ）：Claude Code が書いた。
# 坂の手すり・落ちない柵・学校の透ける柵・門（G2・G3）の「原型」を、1個ずつ OBJ に書き出す（並べる・つなぐのは Unity の C#）。
# - 形と絵の座標は、同じフォルダの stair_kit.py（ChatGPT の ZIP の、手すり付き階段のスクリプト。変えていない）の
#   Mesh（閉じた立体の点検つき）・絵（Steps.png。4材料×明暗4段）・OBJ の書き出し（左右の向きも同じ）を、そのまま使う。絵は新しく作らない（Steps.png を共有）。
# - 原型の座標：東・北・上（m）。原点は接地面のまん中（柱）か、左の端（パネル・扉）か、管の端（端の返し）。OBJ は stair_kit と同じく (−東, 上, 北)。
# - 画面なしの Blender 5.2.5 で動かす（--background --factory-startup）。ふつうの Python 3 でも、形と点検の値は同じに出る（Blender の中では、BMesh の点検を足す）。
#   blender --background --factory-startup --python-exit-code 1 --python north_link_parts.py -- --out <出力のフォルダ>
from pathlib import Path
from math import pi, sin, cos
import argparse, hashlib, json, sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.dont_write_bytecode = True
import stair_kit as sk

STEEL, PAINT, BRASS = 1, 2, 3   # stair_kit の PALETTES の番号（1 金属の青緑、2 塗った管の明るい色、3 真鍮）

# ---------------- 形の部品 ----------------
def box(m, name, a, b, mat):
    """軸にそろった箱（閉じた立体）。面の明暗：上 3、東西 2、南北 1、下 0。"""
    m.new(name)
    x0, y0, z0 = a; x1, y1, z1 = b
    P = [m.vertex(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    for ids, lv in [((0, 3, 2, 1), 0), ((4, 5, 6, 7), 3), ((0, 1, 5, 4), 1), ((1, 2, 6, 5), 2), ((2, 3, 7, 6), 1), ((3, 0, 4, 7), 2)]:
        m.quad([P[i] for i in ids], (mat, lv))

def stone_box(m, name, a, b):
    """石の箱（絵は stair_kit の石の区画：側面は side、上は upper、下は base。1m＝32ドット）。"""
    m.new(name)
    x0, y0, z0 = a; x1, y1, z1 = b
    P = [m.vertex(p) for p in [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]]
    dx, dy, dz = x1 - x0, y1 - y0, z1 - z0
    def q(ids, key, w, h): m.quad([P[i] for i in ids], key, [(0, 0), (w, 0), (w, h), (0, h)])
    q((0, 3, 2, 1), 'base', dy, dx); q((4, 5, 6, 7), 'upper', dx, dy)
    q((0, 1, 5, 4), 'side', dx, dz); q((1, 2, 6, 5), 'side', dy, dz); q((2, 3, 7, 6), 'side', dx, dz); q((3, 0, 4, 7), 'side', dy, dz)

def rings_connect(m, rings, key_of, cap_keys):
    """輪の列を側面でつなぎ、両端をふたで閉じる（stair_kit の connect_rings と同じ向き）。"""
    n = len(rings[0])
    for j in range(len(rings) - 1):
        a, b = rings[j], rings[j + 1]
        for k in range(n):
            m.quad([a[k - 1], a[k], b[k], b[k - 1]], key_of(j, k, n))
    for k in range(1, n - 1):
        m.tri([rings[0][i] for i in (0, k + 1, k)], cap_keys[0])
        m.tri([rings[-1][i] for i in (0, k, k + 1)], cap_keys[1])

def vpost(m, name, x, y, levels, mats, sides=12):
    """縦の柱（stair_kit の post と同じ作り）。levels は（高さ、半径）の並び。"""
    m.new(name)
    rings = [[m.vertex((x + r * cos(2 * pi * k / sides), y + r * sin(2 * pi * k / sides), z)) for k in range(sides)] for z, r in levels]
    def key(j, k, n):
        if j == 0: lv = 0
        elif levels[j + 1][1] < levels[j][1]: lv = 3
        else: lv = 2 if k % 3 else 1
        return (mats[j], lv)
    rings_connect(m, rings, key, [(mats[0], 1), (mats[-1], 3)])

def path_tube(m, name, path, radius, mat, sides=12):
    """東と上の面の中の線（x, z）に沿う管（断面は線に直角。stair_kit の tube と同じ作りを、東・上の面に）。"""
    m.new(name)
    rings = []
    def unit2(v):
        l = (v[0] ** 2 + v[1] ** 2) ** 0.5
        return (v[0] / l, v[1] / l)
    for j, (x, z) in enumerate(path):
        if j == 0: d = unit2((path[1][0] - x, path[1][1] - z))
        elif j == len(path) - 1: d = unit2((x - path[-2][0], z - path[-2][1]))
        else:
            a = unit2((x - path[j - 1][0], z - path[j - 1][1])); b = unit2((path[j + 1][0] - x, path[j + 1][1] - z)); d = unit2((a[0] + b[0], a[1] + b[1]))
        # 断面の 2つの向き：北（y）と、線に直角な東・上の面の向き (−d.z, d.x)
        rings.append([m.vertex((x - d[1] * radius * sin(2 * pi * k / sides), radius * cos(2 * pi * k / sides), z + d[0] * radius * sin(2 * pi * k / sides))) for k in range(sides)])
    def key(j, k, n):
        s = sin(2 * pi * (k - .5) / n)
        return (mat, 1 if s > .4 else (3 if s < -.47 else 2))
    rings_connect(m, rings, key, [(mat, 1), (mat, 3)])

def blend(points, rad):
    """折れ線の角を、半径 rad の円弧で丸める（stair_kit の blend_polyline と同じ）。"""
    from math import atan2, tan, ceil
    out = [points[0]]
    for i in range(1, len(points) - 1):
        pt = points[i]; a = sk.unit(sk.sub(pt, points[i - 1])); b = sk.unit(sk.sub(points[i + 1], pt))
        ang = atan2(a[0] * b[1] - a[1] * b[0], sk.dot(a, b))
        if abs(ang) < 1e-8: out.append(pt); continue
        u = abs(rad * tan(ang / 2)); start = sk.sub(pt, sk.mul(a, u))
        normal = sk.mul((-a[1], a[0]), rad if ang > 0 else -rad)
        cen = sk.add(start, normal); v = sk.mul(normal, -1.)
        steps = max(2, ceil(abs(ang) / (pi / 8)))
        for k in range(steps + 1):
            ca, sa = cos(ang * k / steps), sin(ang * k / steps)
            out.append(sk.add(cen, (ca * v[0] - sa * v[1], sa * v[0] + ca * v[1])))
    out.append(points[-1]); return out

# ---------------- 原型 ----------------
RAIL_R, BAR_R = .035, .018        # 手すりの上の管と中の棒の半径（stair_kit と同じ）
def post_levels(top):
    """手すりの柱（stair_kit の近景の柱と同じ断面の並び。足の板・つば・柱・上のつば）。top は管の中心の高さ。"""
    z = 0.0
    return [(z, .081), (z + .016, .081), (z + .024, .068), (z + .025, .045), (z + .104, .045), (z + .115, .035), (z + .116, .028),
            (top - .089, .028), (top - .086, .034), (top - .065, .034), (top - .060, .025), (top, .025)]
POST_MATS = [STEEL, STEEL, STEEL, STEEL, BRASS, STEEL, STEEL, BRASS, BRASS, BRASS, STEEL]

def rail_post(top, name):
    m = sk.Mesh()
    vpost(m, name, 0., 0., post_levels(top), POST_MATS, 12)
    for dx in (-.042, .042):
        for dy in (-.042, .042):
            vpost(m, name + f'_bolt_{dx}_{dy}', dx, dy, [(.019, .008), (.030, .008), (.032, .006)], [STEEL, PAINT], 6)
    # 東（+x）の側だけの小さな金具（取り込んだあと、左右が鏡写しでないかを確かめる印。stair_kit の east_fastener と同じ作り）
    vpost(m, name + '_east_mark', .031, 0., [(.213, .013), (.231, .013), (.234, .011)], [BRASS, BRASS], 8)
    return m

def end_return():
    """端の返し：柱の上（管の中心＝原点）から +x へ水平に 0.30m、半径 0.095 で下へ曲げ、0.17m 下で閉じる（stair_kit の上の管の端と同じ寸法）。"""
    m = sk.Mesh()
    path_tube(m, 'end_return', blend([(0., 0.), (.34, 0.), (.34, -.17)], .095), RAIL_R, PAINT, 12)
    return m

def sleeve():
    """継ぎ手：管の向きが変わる所に付ける、真鍮の短い輪（x の向き。原点が中心）。"""
    m = sk.Mesh()
    path_tube(m, 'sleeve', [(-.03, 0.), (.03, 0.)], .041, BRASS, 12)
    return m

SCHOOL_H = 1.80
def school_post():
    """学校の透ける柵の柱（角 6cm、高さ 1.80m、上にふた）。原点は接地面のまん中。"""
    m = sk.Mesh()
    box(m, 'post', (-.03, -.03, 0.), (.03, .03, SCHOOL_H - .02), STEEL)
    box(m, 'cap', (-.038, -.038, SCHOOL_H - .021), (.038, .038, SCHOOL_H), STEEL)
    return m

PANEL_W = 2.0
def school_panel():
    """標準のパネル 1枚（幅 2.0m。左の柱の中心が x＝0、右の柱の中心が x＝2.0）。上と下の横の棒、縦の棒 15本（12.5cm おき）、柱に留める金具 4つ。
    C# が、地面の勾配に合わせて、縦の棒をまっすぐ上のまま、横の棒を斜めにずらす（x に比例して上下へ動かす）。"""
    m = sk.Mesh()
    x0, x1 = .031, PANEL_W - .031
    box(m, 'rail_top', (x0, -.012, 1.70), (x1, .012, 1.73), STEEL)
    box(m, 'rail_bottom', (x0, -.012, .08), (x1, .012, .11), STEEL)
    nb = 15
    for i in range(nb):
        x = (i + .5) * PANEL_W / nb
        box(m, f'bar_{i}', (x - .008, -.008, .095), (x + .008, .008, 1.715), STEEL)
    for xe in (x0, x1 - .03):
        for z in (.08, 1.70):
            box(m, f'clip_{xe:.3f}_{z:.2f}', (xe, -.02, z - .012), (xe + .03, .02, z + .042), BRASS)
    return m

def gate_pillar():
    """門の柱（石。35cm 角、高さ 1.95m、上に 44cm 角・8cm の笠）。原点は接地面のまん中。"""
    m = sk.Mesh()
    stone_box(m, 'pillar', (-.175, -.175, 0.), (.175, .175, 1.95))
    stone_box(m, 'cap', (-.22, -.22, 1.9501), (.22, .22, 2.03))
    return m

DOOR_W, DOOR_H = 2.10, 1.60
def gate_door(mat, name):
    """引き戸の扉 1枚（幅 2.10m、高さ 1.60m。左の下の端が原点）。枠・縦の棒 13本・下の車 2つ。"""
    m = sk.Mesh()
    box(m, 'frame_bottom', (0., -.02, .10), (DOOR_W, .02, .14), mat)
    box(m, 'frame_top', (0., -.02, DOOR_H - .04), (DOOR_W, .02, DOOR_H), mat)
    box(m, 'stile_left', (0.0001, -.0201, .1401), (.04, .0201, DOOR_H - .0401), mat)
    box(m, 'stile_right', (DOOR_W - .04, -.0201, .1401), (DOOR_W - .0001, .0201, DOOR_H - .0401), mat)
    nb = 13
    for i in range(nb):
        x = .04 + (i + .5) * (DOOR_W - .08) / nb
        box(m, f'bar_{i}', (x - .009, -.009, .13), (x + .009, .009, DOOR_H - .03), mat)
    for x in (.25, DOOR_W - .25):
        m.new(f'wheel_{x:.2f}')
        sides = 12; r = .05
        rings = [[m.vertex((x + r * cos(2 * pi * k / sides), y, .05 + r * sin(2 * pi * k / sides))) for k in range(sides)] for y in (.015, -.015)]
        rings_connect(m, rings, lambda j, k, n: (STEEL, 1 if k % 2 else 0), [(STEEL, 0), (STEEL, 1)])
    return m

PARTS = {
    'RampPost': lambda: rail_post(.85, 'ramp_post'),      # 坂の手すり（管の中心 0.85m）
    'GuardPost': lambda: rail_post(1.10, 'guard_post'),   # 落ちない柵（管の中心 1.10m）
    'RailEndReturn': end_return,
    'RailSleeve': sleeve,
    'SchoolPost': school_post,
    'SchoolPanel': school_panel,
    'GatePillar': gate_pillar,
    'GateDoorSchool': lambda: gate_door(STEEL, 'door_school'),
    'GateDoorStadium': lambda: gate_door(BRASS, 'door_stadium'),
}

def bmesh_check(name, mesh):
    import bpy, bmesh
    me = bpy.data.meshes.new(name); me.from_pydata(mesh.v, [], mesh.f); me.update()
    sk.require(not me.validate(verbose=False), 'Mesh required repair ' + name)
    bm = bmesh.new()
    try:
        bm.from_mesh(me)
        sk.require(all(e.is_manifold and e.is_contiguous for e in bm.edges), 'Bad edge in ' + name)
        sk.require(bm.calc_volume(signed=True) > 0, 'Inside out ' + name)
    finally: bm.free()

def main():
    inside = False
    try:
        import bpy; inside = True
    except ImportError: pass
    ap = argparse.ArgumentParser(); ap.add_argument('--out', type=Path, default=HERE / 'Parts')
    a = ap.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else ([] if inside else sys.argv[1:]))
    out = a.out.resolve(); out.mkdir(parents=True, exist_ok=True)
    report = {'schema': 1, 'units': 'm', 'axis': 'OBJ = (-east, up, north) like stair_kit; Unity import mirrors X back', 'atlas': 'Steps.png (stair_kit)', 'parts': {}}
    for stem, make in PARTS.items():
        mesh = make(); chk = mesh.check()
        if inside: bmesh_check(stem, mesh)
        tris = sk.save_obj(out / (stem + '.obj'), [mesh])
        chk['trianglesObj'] = tris; chk['sha256'] = hashlib.sha256((out / (stem + '.obj')).read_bytes()).hexdigest()
        marks = [sk.unity(v) for v, p in zip(mesh.v, [None] * len(mesh.v))]
        report['parts'][stem] = chk
    # 左右の印：柱の東の金具の中心（Unity のローカル座標で +x にあるはず）
    report['eastMarkUnity'] = [0.031, 0.234, 0.0]
    sk.write_json(out / 'Parts.json', report)
    print('PASS parts:', ', '.join(f"{k} {v['triangles']}" for k, v in report['parts'].items()), out)

if __name__ == '__main__':
    main()
