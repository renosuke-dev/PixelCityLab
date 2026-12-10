# -*- coding: utf-8 -*-
"""
PixelCityLab：Blender で車を作る共通の処理（2026-12-10 塊B・C）。乗用車とスポーツ寄りの乗用車で使う。

形（Blender の道具）：
  1. 車体の右半分の「かご」（断面の輪を長さの向きに並べ、前と後ろの端は格子でふさぐ）を、先頭の数字から作る（bmesh）
  2. 左右対称（Mirror モディファイア、中央で頂点をつなぐ）→ 曲面の細分化（Subdivision Surface、窓の縁などは折り目の強さ crease）
  3. 車輪のまわりの くり抜き（Boolean の差。くり抜いた面は「底」の色）、ドアとボンネットとトランクの合わせ目の細い溝（Boolean の差）
  4. 窓：ガラスの面を内側へ入れ、まわりに黒い縁を作る（inset_region）
  5. ライト・グリル・バンパーの段・ドアの取っ手：車体の面に沿わせた薄い部品（面に投影して、外へ数mm出す閉じた形）
  6. ドアミラー（別の物）、車輪4つ（別の物。原点＝車軸の中心。タイヤは断面を回して作る）
絵：UV（1m＝64ドット、格子を車の向きに）→ Cycles で焼く（AO、出っ張りの角、法線、位置、面の役割）
  → 陰影を作る（太陽の向きは入れない）→ 1ドット単位の段とディザ → 部品の絵を重ねる → 色むらと汚れ。色違いは色の指定だけ。
"""
import os, sys, math, json, time
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import pcl_lib as L

ROLES = ["Paint", "Glass", "Trim", "Light", "Bumper", "Wheel", "Under", "Chrome", "Rim", "Brake"]  # Rim・Brake は 2026-12-10 スポーツ寄りの描き込みで足した（後ろに足したので、前の番号は変わらない）
R = {n: i for i, n in enumerate(ROLES)}
PARTS_DIR = None  # car_*.py が入れる（Assets/PixelCity/Art/Textures/Vehicles/Form/Parts）


# ================================================================ なめらかな折れ線（PCHIP：行き過ぎない3次の補間）
def pchip(keys):
    xs = np.array([k[0] for k in keys], dtype=np.float64)
    ys = np.array([k[1] for k in keys], dtype=np.float64)
    order = np.argsort(xs); xs = xs[order]; ys = ys[order]
    n = len(xs)
    h = np.diff(xs); d = np.diff(ys) / h
    m = np.zeros(n)
    for i in range(1, n - 1):
        if d[i - 1] * d[i] <= 0:
            m[i] = 0
        else:
            w1 = 2 * h[i] + h[i - 1]; w2 = h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    m[0] = d[0] if n > 1 else 0; m[-1] = d[-1] if n > 1 else 0

    def f(x):
        if x <= xs[0]: return float(ys[0])
        if x >= xs[-1]: return float(ys[-1])
        i = int(np.searchsorted(xs, x) - 1)
        t = (x - xs[i]) / h[i]
        h00 = 2 * t ** 3 - 3 * t ** 2 + 1; h10 = t ** 3 - 2 * t ** 2 + t; h01 = -2 * t ** 3 + 3 * t ** 2; h11 = t ** 3 - t ** 2
        return float(h00 * ys[i] + h10 * h[i] * m[i] + h01 * ys[i + 1] + h11 * h[i] * m[i + 1])
    return f


# ================================================================ 断面
class Shape:
    """先頭の数字（S：dict）から、長さの位置 y ごとの断面の右半分（14点）を返す。"""
    NK = 12  # k0 底の中央, k1, k2 底の角, k3 ロッカー, k4 下, k5 中, k6 肩, k7 窓の下, k8 窓の上, k9 屋根の縁, k10, k11 上の中央

    def __init__(self, S):
        self.S = S
        self.f = {k: pchip(v) for k, v in S["curves"].items()}

    def flare(self, y):
        s = 0.0
        for (ya, r) in self.S["axles"]:
            s += self.S.get("flare", 0.0) * math.exp(-((y - ya) / self.S.get("flare_len", 0.42)) ** 2)
        return s

    def ring(self, y):
        f = self.f; S = self.S
        zb = f["bottom"](y); hw = f["hw"](y); zbelt = f["belt"](y); zwin = f["wintop"](y); zedge = f["edge"](y); ztop = f["top"](y)
        hwT = f["hwtop"](y); fl = self.flare(y)
        tumble = S.get("tumble", 0.06)
        zlow = zb + 0.30 * (zbelt - zb); zmid = zb + 0.62 * (zbelt - zb)
        shoulder = S.get("shoulder", 0.05)
        hwb = hw - S.get("tuck", 0.045)
        pts = [
            (0.0, zb), (0.60 * hwb, zb), (hwb, zb + 0.025),
            (hw - 0.016 + fl * 0.5, zb + 0.09),
            (hw + fl, zlow), (hw + fl * 0.55, zmid),
            (hw - 0.004, zbelt - shoulder),
            (hw - 0.02 - 0.15 * tumble, zbelt),
            (hwT + tumble, zwin),
            (hwT, zedge),
            (0.62 * hwT, ztop - (ztop - zedge) * 0.32),
            (0.0, ztop),
        ]
        return pts


def section_ys(S):
    ys = set(S["feature_y"])
    ys.add(S["y_front"]); ys.add(S["y_rear"])
    ys.add(S["y_front"] - S.get("nose_r", 0.06)); ys.add(S["y_rear"] + S.get("tail_r", 0.06))
    ys = sorted(ys, reverse=True)
    out = [ys[0]]
    for y in ys[1:]:
        prev = out[-1]; gap = prev - y
        n = max(1, int(math.ceil(gap / S.get("max_gap", 0.24) - 1e-6)))
        for i in range(1, n):
            out.append(prev - gap * i / n)
        out.append(y)
    # 重なりを除く
    res = []
    for y in out:
        if not res or abs(res[-1] - y) > 1e-4:
            res.append(y)
    return res


def face_role_side(S, k, ymid):
    """かごの面（断面の k〜k+1、長さの ymid）の役割。"""
    if k <= 1:
        return R["Under"]
    if k == 7:
        g = S["glass"]
        for (a, b) in g["side"]:
            if b <= ymid <= a:
                return R["Glass"]
        for (a, b) in g.get("side_trim", []):
            if b <= ymid <= a:
                return R["Trim"]
        return R["Paint"]
    if k >= 9:
        g = S["glass"]
        for (a, b) in g["top"]:
            if b <= ymid <= a:
                return R["Glass"]
        return R["Paint"]
    return R["Paint"]


def build_cage(S, shape):
    """右半分のかご（x≥0）。返り値：bmesh、断面の y の一覧。"""
    ys = section_ys(S)
    bm = bmesh.new()
    crease = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
    NK = Shape.NK
    rings = []
    for bi, y in enumerate(ys):
        pts = shape.ring(y)
        # 端の輪は、内へ縮める（前と後ろの角の丸み）
        if bi == 0 or bi == len(ys) - 1:
            inset = S.get("end_inset", 0.05)
            cz = 0.5 * (pts[0][1] + pts[-1][1])
            pts = [(max(0.0, x - inset) if x > 0 else 0.0, z + (cz - z) * S.get("end_zshrink", 0.10)) for (x, z) in pts]
        rings.append([bm.verts.new((x, y, z)) for (x, z) in pts])
    # 側面（外向き：y は前が +。断面の k は下から上）
    for bi in range(len(ys) - 1):
        ymid = 0.5 * (ys[bi] + ys[bi + 1])
        for k in range(NK - 1):
            a, b, c, d = rings[bi][k], rings[bi][k + 1], rings[bi + 1][k + 1], rings[bi + 1][k]
            f = bm.faces.new((a, d, c, b))
            f.material_index = face_role_side(S, k, ymid)
    # 端（前 bi=0、後ろ bi=-1）：右半分の格子 3（横）× 7（縦）
    def cap(ring, yend, sign):
        NA, NC = 2, 7
        grid = {}
        P = lambda v: Vector(v.co)
        for i in range(NA + 1):
            grid[(i, 0)] = ring[i]
            grid[(i, NC)] = ring[11 - i]
        for j in range(NC + 1):
            grid[(NA, j)] = ring[2 + j]
        # 中央の列（x=0）
        z0, z1 = ring[0].co.z, ring[11].co.z
        zs3, zs10 = ring[2].co.z, ring[9].co.z
        for j in range(1, NC):
            t = (ring[2 + j].co.z - zs3) / max(1e-6, zs10 - zs3)
            grid[(0, j)] = bm.verts.new((0.0, yend, z0 + (z1 - z0) * t))
        bulge = S.get("end_bulge", 0.03)
        for i in range(1, NA):
            for j in range(1, NC):
                u, v = i / NA, j / NC
                B = P(grid[(i, 0)]); T = P(grid[(i, NC)]); Lf = P(grid[(0, j)]); Rt = P(grid[(NA, j)])
                c00 = P(grid[(0, 0)]); c10 = P(grid[(NA, 0)]); c01 = P(grid[(0, NC)]); c11 = P(grid[(NA, NC)])
                p = (1 - v) * B + v * T + (1 - u) * Lf + u * Rt - ((1 - u) * (1 - v) * c00 + u * (1 - v) * c10 + (1 - u) * v * c01 + u * v * c11)
                p.y = yend + sign * bulge * (1 - u * u) * (4 * v * (1 - v)) ** 0.5
                grid[(i, j)] = bm.verts.new(p)
        for i in range(NA):
            for j in range(NC):
                a, b, c, d = grid[(i, j)], grid[(i + 1, j)], grid[(i + 1, j + 1)], grid[(i, j + 1)]
                f = bm.faces.new((a, b, c, d) if sign > 0 else (a, d, c, b))
                f.material_index = R["Under"] if j == 0 else (R["Bumper"] if j == 1 and S.get("cap_lip", True) else R["Paint"])
    cap(rings[0], ys[0], +1)
    # 端の角（端の輪の辺）に、少し折り目を付ける（丸すぎないように）
    for ring in (rings[0], rings[-1]):
        for k in range(len(ring) - 1):
            e = bm.edges.get((ring[k], ring[k + 1]))
            if e is not None and k >= 2:
                e[crease] = S.get("end_crease", 0.0)
    cap(rings[-1], ys[-1], -1)
    bm.normal_update()
    # 外向きにそろえる（念のため）
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # 折り目：ガラスと、ほかの面の境目
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) == 2 and (lf[0].material_index == R["Glass"]) != (lf[1].material_index == R["Glass"]):
            e[crease] = S.get("glass_crease", 0.85)
        if len(lf) == 2 and abs(e.verts[0].co.y - S["y_wsb"]) < 1e-4 and abs(e.verts[1].co.y - S["y_wsb"]) < 1e-4 and e.verts[0].co.z > S["curves"]["belt"][0][1] - 0.2:
            e[crease] = max(e[crease], S.get("cowl_crease", 0.6))
    return bm, ys


# ================================================================ 面に沿わせる部品（ライト・グリル・取っ手など）
class Surface:
    def __init__(self, ob):
        dg = bpy.context.evaluated_depsgraph_get()
        self.bvh = BVHTree.FromObject(ob, dg)

    def hit(self, origin, direction):
        loc, nrm, idx, dist = self.bvh.ray_cast(Vector(origin), Vector(direction).normalized(), 10.0)
        return loc, nrm


def surface_patch(bm, surf, outline, plane_origin, ax_u, ax_v, d, out_off, in_off, mat, subdiv=2, side_mat=None):
    """outline：平面（plane_origin + u*ax_u + v*ax_v）の上の輪郭（メートル）。それを d の向きから車体の面へ投影し、
    外へ out_off、内へ in_off の厚みの閉じた形にする。返り値：新しい面の一覧。"""
    tmp = bmesh.new()
    vs = [tmp.verts.new((u, v, 0)) for (u, v) in outline]
    for i in range(len(vs)):
        tmp.edges.new((vs[i], vs[(i + 1) % len(vs)]))
    bmesh.ops.triangle_fill(tmp, use_beauty=True, use_dissolve=False, edges=tmp.edges[:])
    if subdiv > 0:
        inner = [e for e in tmp.edges if not e.is_boundary]
        bmesh.ops.subdivide_edges(tmp, edges=tmp.edges[:], cuts=subdiv, use_grid_fill=True)
        bmesh.ops.triangulate(tmp, faces=tmp.faces[:])
    tmp.normal_update()
    O = Vector(plane_origin); U = Vector(ax_u); V = Vector(ax_v); D = Vector(d).normalized()
    outer = {}; inn = {}
    for v in tmp.verts:
        p = O + U * v.co.x + V * v.co.y
        loc, nrm = surf.hit(p + D * 2.0, -D)
        if loc is None:
            loc, nrm = p, D
        outer[v] = bm.verts.new(loc + nrm * out_off)
        inn[v] = bm.verts.new(loc - nrm * in_off)
    new_faces = []
    # 表の向き：外（D の側）から見て反時計回り
    for f in tmp.faces:
        vv = list(f.verts)
        # tmp の面の向き（+Z が表）を、U×V の向きと比べる
        nz = f.normal.z
        Wn = U.cross(V)
        flip = (nz > 0) != (Wn.dot(D) > 0)
        o = [outer[x] for x in vv]; i_ = [inn[x] for x in vv]
        if flip:
            o = o[::-1]
        else:
            i_ = i_[::-1]
        fo = bm.faces.new(o); fo.material_index = mat; new_faces.append(fo)
        fi = bm.faces.new(i_); fi.material_index = side_mat if side_mat is not None else mat; new_faces.append(fi)
    # 側面（輪郭の辺）
    bnd = [e for e in tmp.edges if e.is_boundary]
    for e in bnd:
        f = e.link_faces[0]
        a, b = e.verts
        # 面の中での向き（f の頂点の並びで a→b か）
        lv = list(f.verts); ia = lv.index(a); ib = lv.index(b)
        forward = (ib - ia) % len(lv) == 1
        nz = f.normal.z; Wn = U.cross(V); flip = (nz > 0) != (Wn.dot(D) > 0)
        if forward != flip:
            a, b = b, a
        fs = bm.faces.new((outer[b], outer[a], inn[a], inn[b]))
        fs.material_index = side_mat if side_mat is not None else mat
        new_faces.append(fs)
    tmp.free()
    return new_faces


def rounded_rect(w, h, r, n=3):
    """中心が原点の角丸の四角（反時計回り）。"""
    r = min(r, w / 2 - 1e-4, h / 2 - 1e-4)
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


# ================================================================ 溝（Boolean の差に使う、面に沿った細い板）
def groove_cutter(bm, surf, path, normal_dir, width=0.012, depth=0.009, out=0.04):
    """path：面の近くの点の列（メートル）。各点を normal_dir の向きから面へ投影し、面に沿った細い板（閉じた形）を作る。"""
    pts = []
    for p in path:
        loc, nrm = surf.hit(Vector(p) + Vector(normal_dir) * 1.5, -Vector(normal_dir))
        if loc is not None:
            pts.append((loc, nrm))
    if len(pts) < 2:
        return 0
    rings = []
    for i, (loc, nrm) in enumerate(pts):
        a = pts[max(0, i - 1)][0]; b = pts[min(len(pts) - 1, i + 1)][0]
        t = (b - a).normalized()
        side = t.cross(nrm).normalized() * (width / 2)
        rings.append([bm.verts.new(loc + side + nrm * out), bm.verts.new(loc - side + nrm * out),
                      bm.verts.new(loc - side - nrm * depth), bm.verts.new(loc + side - nrm * depth)])
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(4):
            bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    return len(pts)


def boolean_diff(ob, cutter, transfer=True):
    mod = ob.modifiers.new("cut", 'BOOLEAN')
    mod.operation = 'DIFFERENCE'; mod.solver = 'EXACT'; mod.object = cutter
    mod.material_mode = 'TRANSFER' if transfer else 'INDEX'
    mod.use_self = True; mod.use_hole_tolerant = True  # 切る形どうしが重なる（溝が交わる）ため
    L.apply_modifiers(ob)
    bpy.data.objects.remove(cutter, do_unlink=True)
    # 切り口の後始末：同じ位置の頂点をつなぎ、潰れた面と辺を除く（3枚以上の面が付く辺が出ないように）
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=2e-5)
    # 2026-12-10 スポーツ寄りの描き込み：面の付かない辺と頂点、切り口でできた小さなかけら（いちばん大きい形のほかの形）を除く
    loose = [e for e in bm.edges if not e.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="EDGES")
    lv = [v for v in bm.verts if not v.link_edges]
    if lv:
        bmesh.ops.delete(bm, geom=lv, context="VERTS")
    bm.verts.index_update()
    comps = []; seen = set()
    for v in bm.verts:
        if v.index in seen: continue
        st = [v]; seen.add(v.index); comp = [v]
        while st:
            x = st.pop()
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index); st.append(o); comp.append(o)
        comps.append(comp)
    if len(comps) > 1:
        comps.sort(key=len, reverse=True)
        frag = [v for c in comps[1:] for v in c]
        bmesh.ops.delete(bm, geom=frag, context="VERTS")
        ob["pcl_fragments_removed"] = len(comps) - 1
    bm.to_mesh(ob.data); bm.free()


# ================================================================ 車輪
def build_wheel(name, S, ya, side, mats):
    """車輪1つ（原点＝車軸の中心。X が車軸）。タイヤは断面を回して作る（spin）。外の面にホイール（スポークは絵）、内の面は暗い色。"""
    W = S["wheel"]; Rt = W["r"]; Rr = W["rim_r"]; w = W["width"]; sgn = 1.0 if side > 0 else -1.0
    seg = W.get("seg", 24)
    # 断面（x、半径）：外の縁 → 外の横 → 接地面 → 内の横 → 内の縁
    prof = [
        (w / 2 - 0.012, Rr), (w / 2 + 0.004, Rr + 0.03), (w / 2 + 0.006, Rt - 0.05), (w / 2 - 0.02, Rt),
        (-w / 2 + 0.02, Rt), (-w / 2 - 0.006, Rt - 0.05), (-w / 2 + 0.004, Rr + 0.03), (-w / 2 + 0.012, Rr),
    ]
    tread_rows = {3}  # prof[3]→prof[4] が接地面
    bm = bmesh.new()
    uvc = bm.faces.layers.int.new("uvc")
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ca, sa = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((sgn * x, -sa * r, ca * r)) for (x, r) in prof])
    faces_tread = []
    for i in range(seg):
        j = (i + 1) % seg
        for k in range(len(prof) - 1):
            a, b, c, d = rings[i][k], rings[i][k + 1], rings[j][k + 1], rings[j][k]
            f = bm.faces.new((a, b, c, d))
            f.material_index = mats["Wheel"]
            xm = (prof[k][0] + prof[k + 1][0]) / 2
            if k in tread_rows:
                f[uvc] = 7  # X：接地面
                faces_tread.append(f)
            else:
                f[uvc] = 1 if sgn * xm > 0 else 2  # R/L：外か内か（向きは後で法線から）
    # 外の面（ホイール）：中心のハブを少し出し、皿の形
    def disk(k_ring, x_face, hub_out, inner):
        ring = [rings[i][k_ring] for i in range(seg)]
        mid = [bm.verts.new((sgn * (x_face - 0.004 if not inner else x_face), -math.sin(2 * math.pi * i / seg) * Rr * 0.45, math.cos(2 * math.pi * i / seg) * Rr * 0.45)) for i in range(seg)]
        cen = bm.verts.new((sgn * (x_face + hub_out), 0, 0))
        for i in range(seg):
            j = (i + 1) % seg
            fa = bm.faces.new((ring[i], ring[j], mid[j], mid[i]) if not inner else (ring[i], mid[i], mid[j], ring[j]))
            fb = bm.faces.new((mid[i], mid[j], cen) if not inner else (mid[i], cen, mid[j]))
            for f in (fa, fb):
                f.material_index = mats["Wheel"]
                f[uvc] = 0
    disk(0, w / 2 - 0.022, 0.012, False)
    disk(len(prof) - 1, -w / 2 + 0.03, 0.0, True)
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # 外か内か：法線の x の符号で R/L
    for f in bm.faces:
        if f[uvc] != 7:
            f[uvc] = 1 if f.normal.x > 0 else 2
    # 接地面の輪を1か所で切る（UV を開くため）、横の面も同じ所で切る
    for e in bm.edges:
        if all(abs(v.co.y) < 1e-6 and v.co.z < 0 for v in e.verts):
            e.seam = True
    ob = L.mesh_object(name, bm, location=(0, ya, Rt), mats=ROLES)
    ob["pcl_side"] = side
    return ob


# ================================================================ 2026-12-10 スポーツ寄りの描き込み 塊B：形の部品
def densify(outline, max_seg=0.02):
    """輪郭の点の間を、max_seg 以下になるように足す。"""
    out = []
    n = len(outline)
    for i in range(n):
        a = outline[i]; b = outline[(i + 1) % n]
        d = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(math.ceil(d / max_seg)))
        for j in range(k):
            t = j / k
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def ellipse(rx, ry, n=10, cx=0.0, cy=0.0):
    return [(cx + rx * math.cos(2 * math.pi * i / n), cy + ry * math.sin(2 * math.pi * i / n)) for i in range(n)]


def mirrored_frames(spec):
    """左右の組（右だけ、または右と左）。左は x を反転した中心と軸。"""
    out = []
    for sx in ((1, -1) if spec.get("mirror", True) and abs(spec["c"][0]) > 1e-6 else (1,)):
        c = Vector((sx * spec["c"][0], spec["c"][1], spec["c"][2]))
        U = Vector(spec["u"]); V = Vector(spec["v"]); D = Vector(spec["d"])
        if sx < 0:
            U = Vector((-U.x, U.y, U.z)); V = Vector((-V.x, V.y, V.z)); D = Vector((-D.x, D.y, D.z))
        out.append((sx, c, U, V, D))
    return out


def recess_cutter(cbm, surf, outline, c, U, V, D, depth, wall_mat, back_mat, out=0.15, flat=False):
    """へこみ（Boolean の差に使う、閉じた柱）：輪郭を D の向きから車体の面へ投影し、面から外へ out、面から奥へ depth（D の向きに）。
    へこみの壁は wall_mat、奥の面は back_mat（Boolean の TRANSFER で、切り口の面に移る）。返り値：点の数。"""
    pts = densify(outline, 0.03)
    if abs(c.x) < 1e-6:
        # 中央をまたぐへこみ：車体の中央の線（x＝0）の近くに、切る形の点を置かない（中央の線と重なると、切り口が壊れることがあった）
        pts = [p for p in pts if abs(p[0]) > 0.012]
    outer = []; inner = []
    for (u, v) in pts:
        p = c + U * u + V * v
        loc, nrm = surf.hit(p + D * 2.0, -D)
        if loc is None:
            loc = p
        outer.append(cbm.verts.new(loc + D * out))
        inner.append(cbm.verts.new(loc - D * depth))
    n = len(pts)
    # 奥の面を平らにする（★面に沿って曲がった奥の面だと、Boolean の切り口が壊れた）。奥の面は、奥の点に合わせた傾きの平面（最小二乗）を、
    # どの点でも depth より浅くならない所まで下げた物。外の面は D に直角な平面。壁は D の向きにまっすぐ（どの面も平ら）。
    uv = np.array([[(v.co - c).dot(U), (v.co - c).dot(V)] for v in inner])
    dd = np.array([v.co.dot(D) for v in inner])
    if flat == "curve":
        coef = None   # 奥の面は、面に沿って曲がったまま（★前照灯：平らにすると、上のグリルのへこみと触れて壊れた）
    elif flat:
        coef = np.array([dd.min(), 0.0, 0.0])
    else:
        Amat = np.c_[np.ones(len(dd)), uv]
        coef, *_ = np.linalg.lstsq(Amat, dd, rcond=None)
        fit = Amat @ coef
        coef[0] -= max(0.0, float((fit - dd).max()))
    dmax = max(v.co.dot(D) for v in outer)
    for v, (u_, v_) in zip(inner, uv if coef is not None else []):
        target = coef[0] + coef[1] * u_ + coef[2] * v_
        v.co = v.co - D * (v.co.dot(D) - target)
    for v in outer:
        v.co = v.co + D * (dmax - v.co.dot(D))
    fo = cbm.faces.new(outer); fo.material_index = wall_mat
    fi = cbm.faces.new(inner[::-1]); fi.material_index = back_mat
    for i in range(n):
        j = (i + 1) % n
        f = cbm.faces.new((outer[j], outer[i], inner[i], inner[j])); f.material_index = wall_mat
    bmesh.ops.triangulate(cbm, faces=[fo, fi], quad_method='BEAUTY', ngon_method='EAR_CLIP')
    return n


def loft_shell(bm, rows, mats_rows, cap_mat):
    """rows：列（u）ごとの、閉じた断面の点の列（同じ数）。列の間を四角でつなぎ、両端を断面の面でふさぐ。mats_rows：断面の辺 k ごとのマテリアル。"""
    vs = [[bm.verts.new(p) for p in r] for r in rows]
    m = len(rows[0])
    faces = []
    for a in range(len(rows) - 1):
        for k in range(m):
            k2 = (k + 1) % m
            f = bm.faces.new((vs[a][k], vs[a][k2], vs[a + 1][k2], vs[a + 1][k])); f.material_index = mats_rows[k]; faces.append(f)
    f0 = bm.faces.new(vs[0][::-1]); f0.material_index = cap_mat
    f1 = bm.faces.new(vs[-1]); f1.material_index = cap_mat
    faces += [f0, f1]
    res = bmesh.ops.triangulate(bm, faces=[f0, f1], quad_method='BEAUTY', ngon_method='EAR_CLIP')
    faces = list({f for f in faces if f.is_valid} | set(res["faces"]))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def scoop_shell(bm, surf, sp):
    """ボンネットの空気の取り入れ口：面のふくらみ（後ろから前へ高くなる）と、前の口（上の縁が張り出し、口は奥へへこむ）。
    sp：y_back・y_front・w_back・w_front・h（前の高さ）・lip（口の奥行き）・nu（横の分け方）・nv（長さの分け方）。"""
    nu, nv = sp.get("nu", 6), sp.get("nv", 5)
    yb, yf, H, lip, sink = sp["y_back"], sp["y_front"], sp["h"], sp.get("lip", 0.025), sp.get("sink", 0.012)
    rows = []
    for iu in range(nu + 1):
        u = iu / nu
        prof = []
        def at(y, h, x_scale=1.0):
            v = (y - yb) / (yf - yb)
            w = sp["w_back"] + (sp["w_front"] - sp["w_back"]) * min(1.0, max(0.0, v))
            x = (u - 0.5) * w * x_scale
            loc, nrm = surf.hit((x, y, 3.0), (0, 0, -1))
            z0 = loc.z if loc is not None else sp.get("z", 0.8)
            return (x, y, z0 + h)
        edge = 1.0 - 0.55 * abs(2 * u - 1) ** 3       # 横の縁は、少し低く（丸み）
        prof.append(at(yb - 0.01, -sink))
        for k in range(nv + 1):
            v = k / nv
            y = yb + (yf - yb) * v
            prof.append(at(y, max(0.002, H * edge * (v ** 0.9))))
        prof.append(at(yf, H * edge - 0.008))
        prof.append(at(yf - lip, H * edge - 0.008))
        prof.append(at(yf - lip, -sink))
        rows.append(prof)
    m = len(rows[0])
    mats = [R["Paint"]] * m
    # 辺 k：0 = 後ろの下 → 上の面の始まり … 上の面 … 前の縁の下（Bumper）・口の上の天井（Bumper）・口の奥の壁（Bumper）・底（Under）
    mats[nv + 1] = R["Bumper"]; mats[nv + 2] = R["Bumper"]; mats[nv + 3] = R["Bumper"]; mats[m - 1] = R["Under"]
    return loft_shell(bm, rows, mats, R["Paint"])


def fin_shell(bm, surf, base_pts, ndir, height, thick, mat):
    """後ろのバンパーの下の羽根：base_pts（面の近くの点の列。縦の線）を ndir の向きから面に投影し、面から height だけ外へ出す板（厚み thick）。"""
    rows = []
    for p in base_pts:
        loc, nrm = surf.hit(Vector(p) + Vector(ndir) * 1.0, -Vector(ndir))
        if loc is None:
            loc = Vector(p)
        side = Vector((1, 0, 0)) * (thick / 2)
        d = Vector(ndir).normalized()
        rows.append([loc - side - d * 0.01, loc + side - d * 0.01, loc + side + d * height, loc - side + d * height])
    return loft_shell(bm, rows, [mat] * 4, mat)


def tube_shell(bm, c, axis, r_out, r_in, length, hole, seg, mat_out, mat_in):
    """排気管：axis の向きへ出る、口の開いた管（閉じた形：外の筒・口の縁・内の筒・奥の底）。c＝付け根の中心（車体の中）。"""
    A = Vector(axis).normalized()
    t1 = A.orthogonal().normalized(); t2 = A.cross(t1)
    prof = [(0.0, 0.0), (r_out, 0.0), (r_out, length), (r_in, length), (r_in, length - hole), (0.0, length - hole)]
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        dirv = t1 * math.cos(a) + t2 * math.sin(a)
        rings.append([bm.verts.new(Vector(c) + A * h + dirv * r) for (r, h) in prof[1:5]])
    p0 = bm.verts.new(Vector(c)); p1 = bm.verts.new(Vector(c) + A * (length - hole))
    faces = []
    mats = [mat_out, mat_out, mat_in]
    for i in range(seg):
        j = (i + 1) % seg
        for k in range(3):
            f = bm.faces.new((rings[i][k], rings[j][k], rings[j][k + 1], rings[i][k + 1])); f.material_index = mats[k]; faces.append(f)
        f = bm.faces.new((p0, rings[j][0], rings[i][0])); f.material_index = mat_out; faces.append(f)
        f = bm.faces.new((p1, rings[i][3], rings[j][3])); f.material_index = mat_in; faces.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def antenna_shell(bm, surf, sp):
    """屋根の小さなアンテナ（ひれの形）：横から見た輪郭（y、高さ）を、幅 w で押し出す（上ほど細く）。"""
    prof = sp["profile"]  # [(dy, h)]（後ろ → 前 → の閉じた輪郭。h は屋根の面からの高さ）
    rows = []
    for s in (-1, 1):
        r = []
        for (dy, h) in prof:
            y = sp["y"] + dy
            loc, nrm = surf.hit((0.0, y, 3.0), (0, 0, -1))
            z0 = loc.z if loc is not None else sp.get("z", 1.3)
            w = sp["w"] * (1.0 - 0.55 * max(0.0, h) / sp["h"])
            r.append((s * w / 2, y, z0 + h))
        rows.append(r)
    return loft_shell(bm, rows, [sp.get("mat", R["Trim"])] * len(prof), sp.get("mat", R["Trim"]))


def build_wheel_spoked(name, S, ya, side, mats):
    """2026-12-10 スポーツ寄りの描き込み：細いスポークが何本もあるホイール（スポークのすき間は、奥へ抜ける）。原点＝車軸の中心、X が車軸。
    タイヤと、ホイールの縁と、奥の筒（内側）と、奥の底（暗い）を、1つの閉じた形として断面を回して作る。スポークと中心のハブは、別の閉じた形。"""
    W = S["wheel"]; Rt = W["r"]; Rr = W["rim_r"]; w = W["width"]; sgn = 1.0 if side > 0 else -1.0
    seg = W.get("seg", 24)
    bi = W.get("barrel_in", 0.014)          # ホイールの縁の厚み（奥の筒の半径＝Rr − bi）
    xb = -w / 2 + W.get("back_x", 0.045)     # 奥の底の位置
    # 断面（x、半径）：奥の底の中心 → 奥の筒 → 外の縁 → タイヤ（外の横 → 接地面 → 内の横）→ 内の縁 → 裏の中心
    prof = [
        (xb, Rr - bi), (w / 2 - 0.010, Rr - bi), (w / 2 - 0.004, Rr + 0.004),
        (w / 2 + 0.004, Rr + 0.022), (w / 2 + 0.006, Rt - 0.035), (w / 2 - 0.016, Rt),
        (-w / 2 + 0.016, Rt), (-w / 2 - 0.006, Rt - 0.035), (-w / 2 + 0.004, Rr + 0.022), (-w / 2 + 0.010, Rr),
        (-w / 2 + 0.010, Rr * 0.35),
    ]
    kmat = ["Rim", "Rim", "Rim", "Wheel", "Wheel", "Wheel", "Wheel", "Wheel", "Wheel", "Under"]
    kcls = [7, 0, 0, 0, 0, 7, 0, 0, 0, 0]   # 7：まわりの長さに沿う（奥の筒・接地面）、0：法線から
    bm = bmesh.new()
    uvc = bm.faces.layers.int.new("uvc")
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ca, sa = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((sgn * x, -sa * r, ca * r)) for (x, r) in prof])
    pole_front = bm.verts.new((sgn * xb, 0, 0))
    pole_back = bm.verts.new((sgn * (-w / 2 + 0.010), 0, 0))
    for i in range(seg):
        j = (i + 1) % seg
        for k in range(len(prof) - 1):
            f = bm.faces.new((rings[i][k], rings[i][k + 1], rings[j][k + 1], rings[j][k]))
            f.material_index = R[kmat[k]]; f[uvc] = kcls[k]
        f = bm.faces.new((pole_front, rings[i][0], rings[j][0])); f.material_index = R["Under"]; f[uvc] = 0
        f = bm.faces.new((pole_back, rings[j][-1], rings[i][-1])); f.material_index = R["Under"]; f[uvc] = 0
    # スポーク（ns 本）：ハブの縁から、ホイールの縁の内側まで。外の面はやや皿の形（ハブが少し外へ）
    ns = W["spokes"]; r0 = W.get("hub_r", 0.06); r1 = Rr - bi + 0.004
    xs_hub = w / 2 - 0.004; xs_rim = w / 2 - 0.016; th = W.get("spoke_t", 0.018)
    w0, w1 = W.get("spoke_w0", 0.03), W.get("spoke_w1", 0.024)
    for s in range(ns):
        a = 2 * math.pi * (s + 0.5) / ns
        rd = Vector((0, -math.sin(a), math.cos(a))); tg = Vector((0, -math.cos(a), -math.sin(a)))
        pts = []
        for (r, xf, ww) in ((r0 - 0.01, xs_hub, w0), (r1, xs_rim, w1)):
            for (dx, dw) in ((0.0, -1), (0.0, 1), (-th, 1), (-th, -1)):
                pts.append(Vector((sgn * (xf + dx), 0, 0)) + rd * r + tg * (dw * ww / 2))
        v = [bm.verts.new(p) for p in pts]
        quads = [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0), (4, 5, 6, 7)]
        fs = []
        for q in quads:
            f = bm.faces.new([v[k] for k in q]); f.material_index = R["Rim"]; f[uvc] = 0; fs.append(f)
        bmesh.ops.recalc_face_normals(bm, faces=fs)
    # 中心のハブ（ふたの円盤）
    hs = 12; hr = r0; hx0 = w / 2 - 0.04; hx1 = w / 2 + 0.002
    ring0 = []; ring1 = []
    for i in range(hs):
        a = 2 * math.pi * i / hs
        ring0.append(bm.verts.new((sgn * hx0, -math.sin(a) * hr, math.cos(a) * hr)))
        ring1.append(bm.verts.new((sgn * hx1, -math.sin(a) * hr * 0.92, math.cos(a) * hr * 0.92)))
    fs = []
    for i in range(hs):
        j = (i + 1) % hs
        f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i])); f.material_index = R["Rim"]; f[uvc] = 0; fs.append(f)
    f = bm.faces.new(ring1); f.material_index = R["Rim"]; f[uvc] = 0; fs.append(f)
    f = bm.faces.new(ring0[::-1]); f.material_index = R["Rim"]; f[uvc] = 0; fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])   # 断面を回した形も、外向きにそろえる（閉じた形ごと）
    bm.normal_update()
    for f in bm.faces:
        if f[uvc] == 0 and abs(f.normal.x) > 0.6:
            f[uvc] = 1 if f.normal.x > 0 else 2
    for e in bm.edges:
        if all(abs(v.co.y) < 1e-6 and v.co.z < 0 for v in e.verts):
            e.seam = True
    ob = L.mesh_object(name, bm, location=(0, ya, Rt), mats=ROLES)
    ob["pcl_side"] = side
    return ob


def build_brake(name, S, ya, side, front):
    """ブレーキの円盤と、色の付いた部品（キャリパー）。回らない（Unity では車輪の軸の子）。原点＝車軸の中心。"""
    W = S["wheel"]; B = S["brake"]; w = W["width"]; sgn = 1.0 if side > 0 else -1.0
    bm = bmesh.new()
    # 円盤
    seg = B.get("seg", 20); rd = B["disc_r"]; x0 = B["disc_x"] - B["disc_t"] / 2; x1 = B["disc_x"] + B["disc_t"] / 2
    r0 = [bm.verts.new((sgn * x0, -math.sin(2 * math.pi * i / seg) * rd, math.cos(2 * math.pi * i / seg) * rd)) for i in range(seg)]
    r1 = [bm.verts.new((sgn * x1, -math.sin(2 * math.pi * i / seg) * rd, math.cos(2 * math.pi * i / seg) * rd)) for i in range(seg)]
    fs = []
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((r0[i], r0[j], r1[j], r1[i])); f.material_index = R["Brake"]; fs.append(f)
    f = bm.faces.new(r1); f.material_index = R["Brake"]; fs.append(f)
    f = bm.faces.new(r0[::-1]); f.material_index = R["Brake"]; fs.append(f)
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    # キャリパー（角を丸めた箱。円盤の縁をまたぐ。前輪も後輪も、上の後ろ寄り）
    ang = math.radians(B.get("caliper_deg", 35.0))   # 真上から、後ろへ
    cr = rd - B["cal_h"] * 0.25
    cen = Vector((sgn * (B["disc_x"] + B.get("cal_dx", 0.012)), -math.sin(ang) * cr, math.cos(ang) * cr))
    res = bmesh.ops.create_cube(bm, size=1.0); vs = res["verts"]
    bmesh.ops.scale(bm, vec=(B["cal_t"], B["cal_l"], B["cal_h"]), verts=vs)
    bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(ang, 3, 'X'))
    bmesh.ops.translate(bm, vec=cen, verts=vs)
    cf = list({f for v in vs for f in v.link_faces})
    for f in cf:
        f.material_index = R["Light"]
    bmesh.ops.bevel(bm, geom=list({e for v in vs for e in v.link_edges}), offset=B.get("cal_bevel", 0.012), segments=1, affect="EDGES", profile=0.5)
    bm.normal_update()
    for f in bm.faces:
        if f.material_index != R["Brake"]:
            f.material_index = R["Light"]
    ob = L.mesh_object(name, bm, location=(0, ya, W["r"]), mats=ROLES)
    ob["pcl_side"] = side
    return ob


def build_extras(S, body, surf):
    """へこみのあとに足す、閉じた形の部品（取り入れ口・羽根・排気管・アンテナ）。返り値：記録。"""
    bm = bmesh.new(); bm.from_mesh(body.data)
    rec = {}
    if S.get("scoop"):
        rec["scoop"] = len(scoop_shell(bm, surf, S["scoop"]))
    for fn in S.get("fins", []):
        for sx in ((1, -1) if fn.get("mirror", True) and abs(fn["x"]) > 1e-6 else (1,)):
            x = sx * fn["x"]
            pts = [(x, fn["y"], fn["z0"] + (fn["z1"] - fn["z0"]) * i / 3) for i in range(4)]
            fin_shell(bm, surf, pts, (0, -1, 0), fn["h"], fn["t"], R["Bumper"])
        rec["fins"] = rec.get("fins", 0) + 1
    for ex in S.get("exhausts", []):
        for sx in (1, -1):
            c = (sx * ex["x"], ex["y"], ex["z"])
            tube_shell(bm, c, (0, -1, 0), ex["r_out"], ex["r_in"], ex["len"], ex["hole"], ex.get("seg", 10), R["Chrome"], R["Under"])
        rec["exhausts"] = rec.get("exhausts", 0) + 2
    if S.get("antenna"):
        antenna_shell(bm, surf, S["antenna"]); rec["antenna"] = 1
    bm.to_mesh(body.data); bm.free()
    return rec


# ================================================================ 1台を作る
def apply_mirror_subsurf(ob, levels=1):
    m = ob.modifiers.new("mirror", 'MIRROR'); m.use_axis[0] = True; m.use_clip = True; m.use_mirror_merge = True; m.merge_threshold = 1e-4
    s = ob.modifiers.new("subsurf", 'SUBSURF'); s.levels = levels; s.render_levels = levels; s.subdivision_type = 'CATMULL_CLARK'
    s.use_limit_surface = True; s.boundary_smooth = 'ALL'
    L.apply_modifiers(ob)


def inset_glass(ob, thick=0.016, depth=0.008):
    """ガラスの面のまとまりを、縁から thick 内へ縮め、depth 奥へ入れる。できた縁の面は黒い樹脂（Trim）。"""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    glass = [f for f in bm.faces if f.material_index == R["Glass"]]
    res = bmesh.ops.inset_region(bm, faces=glass, thickness=thick, depth=-depth, use_even_offset=True, use_boundary=True)
    for f in res["faces"]:
        f.material_index = R["Trim"]
    bm.to_mesh(ob.data); bm.free()


def make_cutter_cylinders(specs, name="cutter"):
    """specs：[(中心 (x,y,z)、半径、x の幅)]。X を軸とする円柱をまとめた物（くり抜き用。マテリアルは Under）。"""
    bm = bmesh.new()
    for (c, r, wx) in specs:
        res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=40, radius1=r, radius2=r, depth=wx)
        vs = res["verts"]
        bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'Y'))
        bmesh.ops.translate(bm, verts=vs, vec=c)
    for f in bm.faces:
        f.material_index = 0
    return L.mesh_object(name, bm, mats=["Under"])


def join_into(target, others):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in others:
        o.select_set(True)
    target.select_set(True)
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()


def build_car(S, log):
    """形を作る。返り値：(Body, Mirror, [車輪4つ])"""
    t0 = time.time()
    shape = Shape(S)
    bm, ys = build_cage(S, shape)
    log["sections"] = len(ys)
    body = L.mesh_object("Body", bm, mats=ROLES)
    log["cage_faces_half"] = len(body.data.polygons)
    apply_mirror_subsurf(body, S.get("subsurf", 1))
    v0 = L.check_mesh(body)
    if v0["volume_m3"] < 0:  # 半分のかごは開いた形なので、表の向きが内向きにそろうことがある → 裏返す
        _bm = bmesh.new(); _bm.from_mesh(body.data); bmesh.ops.reverse_faces(_bm, faces=_bm.faces[:]); _bm.to_mesh(body.data); _bm.free()
    log["after_subsurf_check"] = L.check_mesh(body)
    log["after_subsurf_tris"] = sum(len(p.vertices) - 2 for p in body.data.polygons)
    # くり抜き（Boolean の差を1回で）：車輪のまわりの円柱・合わせ目の溝・口の切り欠きを、1つの切る形にまとめる
    # （★別々に切ると、2回目の Boolean が1回目の切り口に「3枚以上の面が付く辺」を作った。1回にまとめて直した）
    surf = Surface(body)
    cbm = bmesh.new(); n = 0
    for (ya, r) in S["axles"]:
        hw = shape.f["hw"](ya) + shape.flare(ya)
        for sx in (1, -1):
            x0 = hw - S["arch_in"]; x1 = hw + 0.4
            res = bmesh.ops.create_cone(cbm, cap_ends=True, cap_tris=False, segments=40, radius1=S["arch_r"], radius2=S["arch_r"], depth=x1 - x0)
            vs = res["verts"]
            bmesh.ops.rotate(cbm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'Y'))
            bmesh.ops.translate(cbm, verts=vs, vec=(sx * (x0 + x1) / 2, ya, S["wheel"]["r"] + S.get("arch_dz", 0.0)))
    for sm in S.get("seams", []):
        path, ndir = sm[0], sm[1]
        if len(sm) > 2 and sm[2] == "paint":
            continue  # 絵の線だけ（形の溝は作らない）
        n += groove_cutter(cbm, surf, path, ndir, S.get("groove_w", 0.012), S.get("groove_d", 0.008))
    for (cc, sz) in S.get("cutouts", []):
        r_ = bmesh.ops.create_cube(cbm, size=1.0); vv = r_["verts"]
        bmesh.ops.scale(cbm, vec=sz, verts=vv); bmesh.ops.translate(cbm, vec=cc, verts=vv)
    # 2026-12-10 スポーツ寄りの描き込み：へこんだ箱（ライト・グリル・開口・ナンバーの台）も、同じ1回の Boolean で切る
    nrc = 0
    for rc in S.get("recesses", []):
        frames = mirrored_frames(rc)
        if S.get("symmetrize"):
            frames = frames[:1]   # 右だけ切り、あとで右半分を左へ写す
        for (sx, c, U, V, D) in frames:
            nrc += recess_cutter(cbm, surf, rc["outline"], c, U, V, D, rc["depth"], R[rc.get("wall", "Trim")], R[rc.get("back", "Bumper")], flat=rc.get("flat", abs(c.x) < 1e-6))  # flat：True＝D に直角、"curve"＝面に沿う、False＝傾きを合わせた平面
    log["recess_points"] = nrc
    bmesh.ops.recalc_face_normals(cbm, faces=cbm.faces[:])
    cob = L.mesh_object("cutter", cbm, mats=ROLES)   # 枠を全部（へこみの壁と奥の面の役割を、切り口へ移すため）
    log["cutter_check"] = L.check_mesh(cob); log["cutter_bad"] = L.bad_edges(cob)
    boolean_diff(body, cob)
    log["after_bool_bad"] = L.bad_edges(body)
    if S.get("symmetrize"):
        # 2026-12-10 スポーツ寄りの描き込み：くり抜いたあと、右半分（x≥0）を左へ写して、左右をそろえる（Boolean の切り口の三角形の分け方が、左右で違わないように）
        _bm = bmesh.new(); _bm.from_mesh(body.data)
        bmesh.ops.symmetrize(_bm, input=_bm.verts[:] + _bm.edges[:] + _bm.faces[:], direction="X", dist=1e-5)  # "X"＝+X の側を −X へ写す
        bmesh.ops.remove_doubles(_bm, verts=_bm.verts[:], dist=2e-5)
        _bm.to_mesh(body.data); _bm.free()
    log["after_cut_check"] = L.check_mesh(body)
    log["after_cut_bad"] = L.bad_edges(body)
    log["groove_points"] = n
    surf = Surface(body)
    # 窓
    inset_glass(body, S.get("glass_inset", 0.016), S.get("glass_depth", 0.008))
    # 面に沿わせる部品（左右で同じ形の物）
    def add_patches(plist):
        bm = bmesh.new(); bm.from_mesh(body.data)
        for p in plist:
            for sx in ((1, -1) if p.get("mirror", True) and abs(p["c"][0]) > 1e-6 else (1,)):
                c = Vector((sx * p["c"][0], p["c"][1], p["c"][2]))
                U = Vector(p["u"]); V = Vector(p["v"]); D = Vector(p["d"])
                if sx < 0:
                    U = Vector((-U.x, U.y, U.z)); V = Vector((-V.x, V.y, V.z)); D = Vector((-D.x, D.y, D.z))
                if p.get("rot"):  # 輪郭を面の中で回す（ワイパーの傾きなど。度）
                    ca, sa = math.cos(math.radians(p["rot"])), math.sin(math.radians(p["rot"]))
                    U, V = U * ca + V * sa, V * ca - U * sa
                pf = surface_patch(bm, surf, p["outline"], c, U, V, D, p.get("out", 0.004), p.get("in", 0.01), R[p["role"]], p.get("subdiv", 2), R[p["side_role"]] if p.get("side_role") else None)
                bmesh.ops.recalc_face_normals(bm, faces=pf)
        bm.to_mesh(body.data); bm.free()
    add_patches([p for p in S["patches"] if not p.get("asym")])
    # 2026-12-10 スポーツ寄りの描き込み：閉じた形の部品（取り入れ口・羽根・排気管・アンテナ）
    log["extras"] = build_extras(S, body, surf)
    if S.get("symmetrize"):
        # 部品を足したあと、もう一度、右半分を左へ写す（面への投影の、左右の 0.2mm ほどの違いをなくす）
        _bm = bmesh.new(); _bm.from_mesh(body.data)
        bmesh.ops.symmetrize(_bm, input=_bm.verts[:] + _bm.edges[:] + _bm.faces[:], direction="X", dist=1e-5)
        _bm.to_mesh(body.data); _bm.free()
    log["symmetry_before_asym"] = L.check_symmetry(body); log["symmetry_before_asym_at"] = L.symmetry_missing_at(body, limit=6)
    # 左右で形の違う部品（ワイパー）
    add_patches([p for p in S["patches"] if p.get("asym")])
    # ドアミラー（別の物）
    mirror = build_mirror(S, shape)
    wheels = []; brakes = []
    for (ya, r), tag in zip(S["axles"], ("F", "R")):
        hw = shape.f["hw"](ya) + shape.flare(ya)
        for sx, side in ((1, "R"), (-1, "L")):
            if S["wheel"].get("spokes"):
                w = build_wheel_spoked(f"Wheel_{tag}{side}", S, ya, sx, R)
            else:
                w = build_wheel(f"Wheel_{tag}{side}", S, ya, sx, R)
            w.location.x = sx * (hw - S["wheel"]["inset"] - S["wheel"]["width"] / 2)
            wheels.append(w)
            if S.get("brake"):
                b = build_brake(f"Brake_{tag}{side}", S, ya, sx, tag == "F")
                b.location.x = w.location.x
                brakes.append(b)
    for ob in [body, mirror] + wheels + brakes:
        L.triangulate(ob)
        L.smooth_by_angle(ob, S.get("smooth_deg", 36))
    log["build_s"] = round(time.time() - t0, 2)
    return body, mirror, wheels + brakes


def build_mirror(S, shape):
    """ドアミラー（左右。腕＝黒い樹脂、箱＝車体の色、後ろの面＝鏡）。"""
    M = S["mirror"]; bm = bmesh.new()
    for sx in (1, -1):
        y = M["y"]; z = M["z"]
        hw = shape.f["hw"](y)
        x_in = hw - 0.06; x_box = hw + M["arm"]
        # 腕
        res = bmesh.ops.create_cube(bm, size=1.0); vs = res["verts"]
        bmesh.ops.scale(bm, vec=(x_box - x_in + 0.02, 0.05, 0.03), verts=vs)
        bmesh.ops.translate(bm, vec=(sx * (x_in + x_box) / 2, y + 0.01, z - 0.035), verts=vs)
        for f in {f for v in vs for f in v.link_faces}:
            f.material_index = R["Trim"]
        # 箱（角を丸めた箱：細分化した立方体）
        res = bmesh.ops.create_cube(bm, size=1.0); vs = res["verts"]
        bmesh.ops.scale(bm, vec=(M["w"], M["d"], M["h"]), verts=vs)
        bmesh.ops.translate(bm, vec=(sx * (x_box + M["w"] / 2), y, z), verts=vs)
        faces = list({f for v in vs for f in v.link_faces})
        for f in faces:
            f.material_index = R["Paint"]
            if f.normal.y < -0.9:
                f.material_index = R["Glass"]
        bmesh.ops.bevel(bm, geom=[e for e in {e for v in vs for e in v.link_edges}], offset=0.02, segments=S["mirror"].get("seg", 1), affect="EDGES", profile=0.5)
    bm.normal_update()
    for f in bm.faces:
        if f.material_index == R["Glass"] and f.normal.y > -0.5:
            f.material_index = R["Paint"]
    return L.mesh_object("Mirror", bm, mats=ROLES)


# ================================================================ 試しの絵（Workbench）
def preview(objs, path, views, size=(560, 320)):
    """形の確かめ用（Workbench、面の役割の色）。views：[(方位角, 仰角, 距離)]。"""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_cavity = True
    sc.render.resolution_x, sc.render.resolution_y = size
    cols = {"Paint": (0.75, 0.15, 0.12, 1), "Glass": (0.12, 0.18, 0.28, 1), "Trim": (0.05, 0.05, 0.06, 1), "Light": (0.95, 0.9, 0.7, 1), "Bumper": (0.12, 0.12, 0.13, 1), "Wheel": (0.3, 0.3, 0.32, 1), "Under": (0.03, 0.03, 0.03, 1), "Chrome": (0.8, 0.82, 0.85, 1), "Rim": (0.7, 0.72, 0.75, 1), "Brake": (0.45, 0.45, 0.47, 1)}
    for n, c in cols.items():
        m = bpy.data.materials.get(n)
        if m: m.diffuse_color = c
    cam_data = bpy.data.cameras.new("pv"); cam = bpy.data.objects.new("pv", cam_data); sc.collection.objects.link(cam); sc.camera = cam
    cam_data.lens = 50
    tiles = []
    for i, vw in enumerate(views):
        az, el, dist = vw[:3]
        a = math.radians(az); e = math.radians(el)
        tgt = Vector(vw[3]) if len(vw) > 3 else Vector((0, 0, 0.6))
        cam.location = tgt + Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e))) * dist
        cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
        p = path.replace(".png", f"_{i}.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        tiles.append(p)
    bpy.data.objects.remove(cam)
    return tiles


# ================================================================ 走らせる
def run(S, script_path):
    args = L.parse_args()
    global PARTS_DIR
    root = os.path.abspath(os.path.join(os.path.dirname(script_path), "..", ".."))
    PARTS_DIR = os.path.join(root, "Assets", "PixelCity", "Art", "Textures", "Vehicles", "Form", "Parts")
    L.reset_scene()
    log = {"name": S["name"]}
    t0 = time.time()
    body, mirror, wheels = build_car(S, log)
    objs = [body, mirror] + wheels
    chk = {o.name: L.check_mesh(o) for o in objs}
    chk["Body_symmetry_missing"] = L.check_symmetry(body)
    chk["Mirror_symmetry_missing"] = L.check_symmetry(mirror)
    tris = sum(c["tris"] for k, c in chk.items() if isinstance(c, dict))
    log["tris_total"] = tris
    log["check"] = chk
    dims = np.array([tuple(body.matrix_world @ Vector(b)) for b in body.bound_box])
    log["dims_m"] = [round(float(v), 3) for v in (dims.max(0) - dims.min(0))]
    L.log("形", json.dumps({k: log[k] for k in log if k != "check"}, ensure_ascii=False))
    L.log("点検", json.dumps(chk, ensure_ascii=False))
    if "preview" in args:
        views = [(35, 18, 9), (90, 4, 9), (0, 6, 8), (150, 22, 9), (35, 60, 9), (0, 89, 10)]
        if args.get("closeup"):  # 近くから（車輪・前・後ろ）
            views = [(70, 8, 2.2, (0.9, 1.38, 0.32)), (20, 10, 3.2, (0.0, 2.2, 0.45)), (160, 12, 3.2, (0.0, -2.2, 0.5)), (110, 5, 2.2, (0.9, -1.29, 0.32)), (30, 45, 3.0, (0.0, 1.5, 0.8)), (120, 40, 3.0, (0.0, -1.5, 1.0))]
        preview(objs, args["preview"], views)
        return
    import car_paint as P
    P.paint_and_export(S, objs, args, log, PARTS_DIR)
    log["total_s"] = round(time.time() - t0, 1)
    L.write_json(args["report"], log)
    L.log("done", log["total_s"], "秒")
