# -*- coding: utf-8 -*-
"""
2026-12-12 Phase 2 AIの形の試し（車1台）：Meshy で作った GLB を取り込み、向きと大きさを今の車（Sport01 の C）にそろえ、
形を数字で調べ、元の版（三角形そのまま）と軽くした版（Decimate で約14,000）を FBX で書き出す。絵は付けない（形だけを比べる）。

使い方（PixelCityLab のフォルダから。Blender の設定を読まない・変えない。アドオンは足さない）：
  blender --background --factory-startup --python Pipeline/blender/ai_shape_import.py -- \
    --glb <GLB> --fbx_orig <FBX> --fbx_lite <FBX> --report <JSON> [--length 4.781] [--tris 14000] [--smooth_deg 36]

決まり：
- GLB は読むだけ（上書きしない）。
- 向き：GLB を Blender で読むと、前が −X、上が +Z。Z のまわりに −90° 回して、前を +Y にする（pcl_lib の決まり：X＝右、Y＝前、Z＝上）。
  元の絵（斜め前）に写っていたのは、車の右の側面（+X。Unity でも +X）。左の側面・後ろ・下の面は、AI が補った所。
- 大きさ：長さ（前後）を今の車 C の長さに合わせ、同じ倍率で全体を拡大する（幅と高さを別々に伸ばさない）。
- 原点：前後と左右は外枠の中心、上下は いちばん低い所（タイヤの下）＝ 0。
- 法線：角度で分けて付け直す（smooth_deg。今の車の作りと同じ 36°）。元の GLB には法線が無い。
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import pcl_lib as L

A = L.parse_args()
GLB = A["glb"]
LENGTH = float(A.get("length", "4.781"))   # 今の車 C（Sport01_S4C）の長さ（m）。Unity の外枠 z −0.5867〜0.6087（0.25＝1m）
TRIS = int(A.get("tris", "14000"))
SMOOTH = float(A.get("smooth_deg", "36"))
R = {"glb": os.path.basename(GLB), "length_target_m": LENGTH, "tris_target": TRIS, "smooth_deg": SMOOTH}
t0 = time.time()

# ---------------------------------------------------------------- 取り込み
L.reset_scene()
bpy.ops.import_scene.gltf(filepath=GLB)
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
assert len(meshes) == 1, "メッシュが1つでない：%d" % len(meshes)
ob = meshes[0]
for o in list(bpy.context.scene.objects):
    if o != ob:
        bpy.data.objects.remove(o)
ob.parent = None
ob.data.transform(ob.matrix_world); ob.matrix_world = Matrix.Identity(4)
ob.name = "AI_Orig"; ob.data.name = "AI_Orig"
co0 = np.array([tuple(v.co) for v in ob.data.vertices])
R["glb_in_blender"] = {"verts": len(co0), "tris": len(ob.data.polygons), "materials": len(ob.data.materials), "uv_layers": len(ob.data.uv_layers),
                       "min": co0.min(0).round(4).tolist(), "max": co0.max(0).round(4).tolist()}

# 向き：前 −X → +Y（Z のまわりに −90°）
ob.data.transform(Matrix.Rotation(-math.pi / 2, 4, 'Z'))
co = np.array([tuple(v.co) for v in ob.data.vertices])
mn, mx = co.min(0), co.max(0)
s = LENGTH / (mx[1] - mn[1])
ob.data.transform(Matrix.Scale(s, 4))
co = np.array([tuple(v.co) for v in ob.data.vertices]); mn, mx = co.min(0), co.max(0)
off = Vector((-(mn[0] + mx[0]) / 2, -(mn[1] + mx[1]) / 2, -mn[2]))
ob.data.transform(Matrix.Translation(off))
ob.data.update()
co = np.array([tuple(v.co) for v in ob.data.vertices]); mn, mx = co.min(0), co.max(0)
R["scale"] = round(s, 5)
R["dims_m"] = {"length": round(mx[1] - mn[1], 4), "width": round(mx[0] - mn[0], 4), "height": round(mx[2] - mn[2], 4)}
R["dims_m"]["width_below_0_85m"] = round(2 * float(np.abs(co[co[:, 2] < 0.85, 0]).max()), 4)   # ドアミラーを除いた幅（ミラーは高さ 約1m）
R["dims_m"]["roof_top_center"] = round(float(co[(np.abs(co[:, 0]) < 0.3) & (np.abs(co[:, 1] + 0.3) < 0.3), 2].max()), 4)
L.log("倍率 %.4f、長さ %.3f 幅 %.3f 高さ %.3f m" % (s, mx[1] - mn[1], mx[0] - mn[0], mx[2] - mn[2]))


# ---------------------------------------------------------------- 点検（穴・重なり・裏返り・面積0・かたまり）
def topo_check(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    open_e = [e for e in bm.edges if len(e.link_faces) == 1]
    nonman = [e for e in bm.edges if len(e.link_faces) > 2]
    flipped = 0
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        v0, v1 = e.verts
        d = []
        for f in e.link_faces:
            vs = list(f.verts); k = vs.index(v0)
            d.append(1 if vs[(k + 1) % len(vs)] == v1 else -1)
        if d[0] == d[1]:
            flipped += 1
    areas = np.array([f.calc_area() for f in bm.faces])
    zero = int((areas < 1e-12).sum()); tiny = int((areas < 1e-6).sum())   # 1e-6 ㎡ ＝ 1mm²
    # 同じ位置の頂点（つながっていない）
    tmp = bm.copy(); nv = len(tmp.verts)
    bmesh.ops.remove_doubles(tmp, verts=tmp.verts[:], dist=1e-6); dup = nv - len(tmp.verts); tmp.free()
    # かたまり（辺でつながる頂点の組）
    comp = [-1] * len(bm.verts); sizes = []
    for v in bm.verts:
        if comp[v.index] >= 0:
            continue
        cid = len(sizes); stack = [v]; comp[v.index] = cid; n = 0
        while stack:
            x = stack.pop(); n += 1
            for e in x.link_edges:
                w = e.other_vert(x)
                if comp[w.index] < 0:
                    comp[w.index] = cid; stack.append(w)
        sizes.append(n)
    # かたまりごとの三角形・外枠・体積
    info = [{"verts": n, "tris": 0, "vol": 0.0, "min": [1e9] * 3, "max": [-1e9] * 3} for n in sizes]
    for f in bm.faces:
        c = comp[f.verts[0].index]; it = info[c]
        it["tris"] += len(f.verts) - 2
        vs = [v.co for v in f.verts]
        for i in range(1, len(vs) - 1):
            it["vol"] += vs[0].dot(vs[i].cross(vs[i + 1])) / 6.0
    for v in bm.verts:
        it = info[comp[v.index]]
        for k in range(3):
            it["min"][k] = min(it["min"][k], v.co[k]); it["max"][k] = max(it["max"][k], v.co[k])
    order = sorted(range(len(info)), key=lambda i: -info[i]["tris"])
    comps = []
    for i in order:
        it = info[i]
        comps.append({"tris": it["tris"], "verts": it["verts"], "volume_m3": round(it["vol"], 5),
                      "min": [round(x, 3) for x in it["min"]], "max": [round(x, 3) for x in it["max"]]})
    def at(es, lim=8):
        out = []
        for e in es[:lim]:
            c = (e.verts[0].co + e.verts[1].co) / 2
            out.append([round(c.x, 3), round(c.y, 3), round(c.z, 3)])
        return out
    res = {"tris": sum(len(f.verts) - 2 for f in bm.faces), "verts": len(bm.verts),
           "open_edges": len(open_e), "open_at": at(open_e), "nonmanifold_edges": len(nonman), "nonmanifold_at": at(nonman),
           "flipped_edges": flipped, "zero_area_tris": zero, "tris_under_1mm2": tiny, "duplicate_verts": dup,
           "components": len(sizes), "components_small_under_100tris": sum(1 for c in comps if c["tris"] < 100),
           "components_list": comps[:12], "comp_of_vert": comp}
    bm.free()
    return res


chk = topo_check(ob)
comp_of = chk.pop("comp_of_vert")
R["check_orig"] = chk
L.log("点検（元）：三角形 %d、開いた辺 %d、3枚以上 %d、裏返り %d、面積0 %d、かたまり %d" % (chk["tris"], chk["open_edges"], chk["nonmanifold_edges"], chk["flipped_edges"], chk["zero_area_tris"], chk["components"]))

# ---------------------------------------------------------------- 法線（角度で分ける）
L.smooth_by_angle(ob, SMOOTH)
ob.data.update()
nrm = np.array([tuple(v.normal) for v in ob.data.vertices])


def bvh_of(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    t = BVHTree.FromBMesh(bm); bm.free(); return t


bvh = bvh_of(ob)


# ---------------------------------------------------------------- 左右（反転して重ねたずれ）
def symmetry(o, tree, plane=0.0, sample=None):
    pts = np.array([tuple(v.co) for v in o.data.vertices])
    if sample is not None:
        pts = pts[::max(1, len(pts) // sample)]
    d = np.empty(len(pts))
    for i, p in enumerate(pts):
        q = Vector((2 * plane - p[0], p[1], p[2]))
        hit = tree.find_nearest(q)
        d[i] = (hit[0] - q).length if hit[0] is not None else 1.0
    return pts, d


best = (1e9, 0.0)
for k in range(-20, 21):
    c = k * 0.002
    _, d = symmetry(ob, bvh, c, sample=6000)
    if d.mean() < best[0]:
        best = (d.mean(), c)
pts, d = symmetry(ob, bvh, 0.0)
pts_b, d_b = symmetry(ob, bvh, best[1])


def regions(p, dist, thr=0.02):
    """2cm を超える所を、20cm の格子でまとめた上位（どこが左右で違うか）。"""
    m = dist > thr
    cells = {}
    for q, dd in zip(p[m], dist[m]):
        key = (round(abs(q[0]) / 0.2) * 0.2, round(q[1] / 0.2) * 0.2, round(q[2] / 0.2) * 0.2)
        c = cells.setdefault(key, [0, 0.0]); c[0] += 1; c[1] = max(c[1], dd)
    top = sorted(cells.items(), key=lambda kv: -kv[1][0])[:10]
    return [{"abs_x": round(k[0], 1), "y": round(k[1], 1), "z": round(k[2], 1), "verts": v[0], "max_cm": round(v[1] * 100, 1)} for k, v in top]


R["symmetry"] = {
    "plane_bbox_center": {"mean_cm": round(d.mean() * 100, 2), "p95_cm": round(np.percentile(d, 95) * 100, 2), "max_cm": round(d.max() * 100, 2),
                          "over_1cm_pct": round((d > 0.01).mean() * 100, 1), "over_2cm_pct": round((d > 0.02).mean() * 100, 1),
                          "max_at": [round(x, 3) for x in pts[int(d.argmax())]]},
    "plane_best_offset_cm": round(best[1] * 100, 1),
    "plane_best": {"mean_cm": round(d_b.mean() * 100, 2), "p95_cm": round(np.percentile(d_b, 95) * 100, 2), "max_cm": round(d_b.max() * 100, 2)},
    "regions_over_2cm": regions(pts, d),
    "by_part": {},
}
# 部位ごと（前後の位置で）
for name, (y0, y1) in {"前（前輪より前）": (1.6, 9), "前輪のまわり": (0.9, 1.6), "室内の前半": (0.0, 0.9), "室内の後半": (-0.9, 0.0), "後輪のまわり": (-1.6, -0.9), "後ろ（後輪より後ろ）": (-9, -1.6)}.items():
    m = (pts[:, 1] >= y0) & (pts[:, 1] < y1)
    if m.sum():
        R["symmetry"]["by_part"][name] = {"verts": int(m.sum()), "mean_cm": round(d[m].mean() * 100, 2), "max_cm": round(d[m].max() * 100, 2)}
L.log("左右：平均 %.2f cm、最大 %.2f cm（面の中心）／最もそろう面 %.1f cm ずらし：平均 %.2f cm" % (d.mean() * 100, d.max() * 100, best[1] * 100, d_b.mean() * 100))


# ---------------------------------------------------------------- 車輪
def ray_hits(tree, origin, direction, maxd=3.0):
    hits = []; o = Vector(origin); dv = Vector(direction).normalized(); travelled = 0.0
    for _ in range(40):
        loc, n, idx, dist = tree.ray_cast(o, dv, maxd - travelled)
        if loc is None:
            break
        travelled += dist + 1e-5
        hits.append((round(travelled, 4), round(n.dot(dv), 3)))   # n·d < 0 ＝ 外から入る面、> 0 ＝ 内から出る面
        o = loc + dv * 1e-5
        if travelled >= maxd:
            break
    return hits


def kasa(y, z):
    A_ = np.c_[2 * y, 2 * z, np.ones(len(y))]
    c, *_ = np.linalg.lstsq(A_, y ** 2 + z ** 2, rcond=None)
    return c[0], c[1], math.sqrt(c[2] + c[0] ** 2 + c[1] ** 2)


def fit_circle_robust(y, z, it=5):
    """円を当て、外れた点（ずれが 1cm と 中央値の2.5倍 の大きいほうを超える点）を除いて当て直す。"""
    keep = np.ones(len(y), bool)
    for _ in range(it):
        yc, zc, r = kasa(y[keep], z[keep])
        res = np.abs(np.hypot(y - yc, z - zc) - r)
        keep = res < max(0.01, 2.5 * float(np.median(res[keep])))
    yc, zc, r = kasa(y[keep], z[keep])
    res = np.abs(np.hypot(y[keep] - yc, z[keep] - zc) - r)
    return yc, zc, r, float(np.sqrt((res ** 2).mean())), float(res.max()), int(keep.sum()), len(y)


def section_points(o, plane_co, plane_no):
    """面で切った切り口の線の上の点（辺ごとに 4点）。"""
    bm = bmesh.new(); bm.from_mesh(o.data)
    res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-6, plane_co=plane_co, plane_no=plane_no)
    pts = []
    for e in res["geom_cut"]:
        if isinstance(e, bmesh.types.BMEdge):
            a, b = e.verts[0].co, e.verts[1].co
            for t in (0.0, 0.25, 0.5, 0.75):
                pts.append(tuple(a.lerp(b, t)))
    bm.free()
    return np.array(pts) if pts else np.zeros((0, 3))


def first_hit(tree, origin, direction, maxd):
    loc, n, idx, dist = tree.ray_cast(Vector(origin), Vector(direction).normalized(), maxd)
    return (dist, loc, n) if loc is not None else (None, None, None)


wheels = {}
low = co[:, 2] < 0.10   # 地面から 10cm より下は、タイヤだけ（車体の下の面は 約0.21m）
ANGLES = (30, 60, 90, 120, 150)   # 車輪の中心から見た向き：0°＝前、90°＝真上、180°＝後ろ
for key, sx, sy in (("FL", -1, 1), ("FR", 1, 1), ("RL", -1, -1), ("RR", 1, -1)):
    m = low & (np.sign(co[:, 0]) == sx) & (np.sign(co[:, 1]) == sy)
    if m.sum() < 10:
        wheels[key] = {"found": False}; continue
    xs = co[m, 0]; ys = co[m, 1]
    xmid = float(xs.min() + xs.max()) / 2; ymid = float(ys.min() + ys.max()) / 2
    # 中心と半径：タイヤの幅の中ほど（x＝xmid）で前後に切った切り口のうち、高さ 0.19m より下（車体の下の面より下＝接地面の側の弧）に円を当てる
    # 切り口には、タイヤの内側の円や車体の線も入る。地面に接する円（中心の高さ＝半径）のうち、切り口の点が最も多く乗る円を探し（0.4cm 以内）、
    # 乗った点で当て直す（中心を自由に）。あわせて、下の弧（高さ 0.19m より下、前後 1cm ごとの いちばん低い点）だけに当てた円の半径も記録する（タイヤの下の平たさ）
    sp = section_points(ob, (xmid, 0, 0), (1, 0, 0))
    sp = sp[(np.abs(sp[:, 1] - ymid) < 0.5) & (sp[:, 2] < 0.85)]
    best_c = (-1, 0.0, 0.0)
    for rr in np.arange(0.25, 0.42, 0.002):
        for yy in np.arange(ymid - 0.03, ymid + 0.0301, 0.005):
            n_on = int((np.abs(np.hypot(sp[:, 1] - yy, sp[:, 2] - rr) - rr) < 0.004).sum())
            if n_on > best_c[0]:
                best_c = (n_on, yy, rr)
    _, yy, rr = best_c
    on = np.abs(np.hypot(sp[:, 1] - yy, sp[:, 2] - rr) - rr) < 0.006
    yc, zc, r, rms, rmax, nk, nall = fit_circle_robust(sp[on, 1], sp[on, 2])
    ang_on = np.degrees(np.arctan2(sp[on, 2] - zc, sp[on, 1] - yc)) % 360
    coverage = sorted({int(a_ // 30) * 30 for a_ in ang_on})   # 外周の点がある向き（30°ごと。0°＝前、90°＝上、270°＝下）
    sel = (sp[:, 2] < 0.19) & (np.abs(sp[:, 1] - ymid) < 0.30)
    bins = np.round(sp[sel, 1] / 0.01).astype(int); prof = {}
    for b_, z_ in zip(bins, sp[sel, 2]):
        if b_ not in prof or z_ < prof[b_]:
            prof[b_] = z_
    by = np.array(sorted(prof), dtype=float); bz = np.array([prof[int(b_)] for b_ in by]); by *= 0.01
    _, zc_low, r_low, *_ = fit_circle_robust(by, bz)
    # 車輪の外の面：中心を通る左右の切り口で、中心の高さ ±5cm の、いちばん外
    sq = section_points(ob, (0, yc, 0), (0, 1, 0))
    sq = sq[(np.abs(sq[:, 2] - zc) < 0.05) & (np.sign(sq[:, 0]) == sx) & (np.abs(sq[:, 0]) > 0.4)]
    x_face = float(np.abs(sq[:, 0]).max()) if len(sq) else float("nan")
    # 車体の横の面（車輪の上、高さ 中心＋半径＋15cm の所の いちばん外）
    sb = section_points(ob, (0, yc, 0), (0, 1, 0))
    sb = sb[(np.abs(sb[:, 2] - (zc + r + 0.15)) < 0.02) & (np.sign(sb[:, 0]) == sx)]
    x_body = float(np.abs(sb[:, 0]).max()) if len(sb) else float("nan")
    # すき間 ①横から：タイヤの外周より dr 外の点に、横（外）から水平に光線。当たった所の |x|（車輪の外の面より 5cm 以上 奥なら、すき間が見える）
    side_depth = {}
    for ang in ANGLES:
        a = math.radians(ang); row = []
        for dr in (0.01, 0.02, 0.03, 0.05, 0.08):
            y_ = yc + (r + dr) * math.cos(a); z_ = zc + (r + dr) * math.sin(a)
            dist, loc, n = first_hit(bvh, (sx * 2.5, y_, z_), (-sx, 0, 0), 5.0)
            row.append(round(abs(loc.x), 3) if loc is not None else None)
        side_depth[str(ang)] = row
    # すき間 ②タイヤの幅の中ほどで、タイヤの外周の すぐ外から、外へ向かって（車輪の中心から放射の向き）。最初に当たる面（フェンダーの内側）までの長さ
    radial = {}
    for ang in ANGLES:
        a = math.radians(ang); dv = (0, math.cos(a), math.sin(a))
        o_ = (xmid, yc + (r + 0.004) * dv[1], zc + (r + 0.004) * dv[2])
        dist, loc, n = first_hit(bvh, o_, dv, 1.0)
        radial[str(ang)] = [round(dist + 0.004, 3), "出る（始めの点は形の中＝埋まっている）" if n.dot(Vector(dv)) > 0 else "入る（すき間）"] if dist is not None else None
    vi = np.where(m)[0][int(np.argmin(co[m, 2]))]
    wheels[key] = {"found": True, "center": [round(xmid, 3), round(float(yc), 3), round(float(zc), 3)],
                   "center_y": round(float(yc), 4), "center_z": round(float(zc), 4), "radius": round(float(r), 4),
                   "fit_rms_cm": round(rms * 100, 2), "fit_max_cm": round(rmax * 100, 2), "fit_points": [nk, nall], "outline_coverage_deg": coverage, "bottom_arc_radius": round(float(r_low), 4),
                   "contact_x": [round(float(xs.min()), 3), round(float(xs.max()), 3)], "wheel_face_abs_x": round(x_face, 3), "body_side_abs_x_above": round(x_body, 3),
                   "side_ray_abs_x_by_angle_dr_1_2_3_5_8cm": side_depth, "radial_gap_m_by_angle": radial, "component": comp_of[vi]}
roof_vi = int(np.argmax(co[:, 2]))
R["wheels"] = wheels
R["roof_component"] = comp_of[roof_vi]
if all(w.get("found") for w in wheels.values()):
    yf = (wheels["FL"]["center_y"] + wheels["FR"]["center_y"]) / 2; yr = (wheels["RL"]["center_y"] + wheels["RR"]["center_y"]) / 2
    zf = (wheels["FL"]["center_z"] + wheels["FR"]["center_z"]) / 2; zr = (wheels["RL"]["center_z"] + wheels["RR"]["center_z"]) / 2
    R["wheelbase_m"] = round(yf - yr, 4)
    R["front_minus_rear_center_height_cm"] = round((zf - zr) * 100, 2)
    R["track_center_m"] = {"front": round(wheels["FR"]["center"][0] - wheels["FL"]["center"][0], 4), "rear": round(wheels["RR"]["center"][0] - wheels["RL"]["center"][0], 4)}
    L.log("車輪：前 y %.3f z %.3f、後 y %.3f z %.3f、半径 %s、ホイールベース %.3f" % (yf, zf, yr, zr, [wheels[k]["radius"] for k in wheels], yf - yr))
    for k, w in wheels.items():
        L.log("  %s 中心 %s 半径 %.3f（当てた点 %s、ずれ rms %.2f 最大 %.2f cm）、車輪の外の面 |x| %.3f、上の車体 |x| %.3f、横から %s、放射 %s" % (
            k, w["center"], w["radius"], w["fit_points"], w["fit_rms_cm"], w["fit_max_cm"], w["wheel_face_abs_x"], w["body_side_abs_x_above"],
            w["side_ray_abs_x_by_angle_dr_1_2_3_5_8cm"], w["radial_gap_m_by_angle"]))
else:
    yf, yr = 1.4, -1.3


# ---------------------------------------------------------------- 表面のでこぼこ（★）
def flatness(tree, name, rect, axis, sign, step=0.015, nmin=0.8):
    """★ 測り方：調べる範囲（rect：残りの2つの軸の範囲）に 1.5cm おきの格子を置き、外から axis の向きに光線を当てて、表面の点を取る
    （外向きの面だけ：当たった面の法線の axis 成分 × sign が nmin より大きい）。
    その点に 2次の曲面（a＋b·u＋c·v＋d·u²＋e·u·v＋f·v²）を最小二乗で当て、当てた面からのずれ（axis の向き）を測る。
    丸み（ゆるやかな曲がり）は2次の曲面に吸わせ、残りを「でこぼこ」とする。頂点ではなく面の上の点で測る（AI の形は平らな所の頂点が少ない）。"""
    uv = [i for i in range(3) if i != axis]
    (u0, u1), (v0, v1) = rect
    P = []
    for u in np.arange(u0, u1 + 1e-9, step):
        for v in np.arange(v0, v1 + 1e-9, step):
            o_ = [0.0, 0.0, 0.0]; o_[uv[0]] = u; o_[uv[1]] = v; o_[axis] = sign * 3.0
            d_ = [0.0, 0.0, 0.0]; d_[axis] = -sign
            dist, loc, n = first_hit(tree, o_, d_, 6.0)
            if loc is None or n[axis] * sign < nmin:
                continue
            P.append(tuple(loc))
    if len(P) < 30:
        return {"name": name, "points": len(P)}
    P = np.array(P)
    u, v, w = P[:, uv[0]], P[:, uv[1]], P[:, axis]
    Am = np.c_[np.ones(len(u)), u, v, u * u, u * v, v * v]
    c, *_ = np.linalg.lstsq(Am, w, rcond=None)
    res = w - Am @ c
    return {"name": name, "points": int(len(P)), "size_m": [round(float(u1 - u0), 2), round(float(v1 - v0), 2)],
            "rms_cm": round(float(np.sqrt((res ** 2).mean())) * 100, 3), "p95_cm": round(float(np.percentile(np.abs(res), 95)) * 100, 3),
            "max_cm": round(float(np.abs(res).max()) * 100, 3)}


# 範囲（x, y, z の順で、axis 以外の2つ）。前のドア：前輪の中心より 0.75〜1.15m 後ろ、高さ 0.45〜0.80m（取っ手と窓より下、敷居より上）
FLAT = [
    ("前のドア（左。写っていない側）", ((yf - 1.15, yf - 0.75), (0.45, 0.80)), 0, -1, 0.8),
    ("前のドア（右。元の絵に写っていた側）", ((yf - 1.15, yf - 0.75), (0.45, 0.80)), 0, 1, 0.8),
    ("後ろのドア（左）", ((yr + 0.55, yr + 0.95), (0.45, 0.80)), 0, -1, 0.8),
    ("後ろのドア（右）", ((yr + 0.55, yr + 0.95), (0.45, 0.80)), 0, 1, 0.8),
    ("ボンネット（左の半分。中央の盛り上がりを除く）", ((-0.60, -0.32), (yf - 0.20, yf + 0.25)), 2, 1, 0.6),
    ("ボンネット（右の半分）", ((0.32, 0.60), (yf - 0.20, yf + 0.25)), 2, 1, 0.6),
    ("屋根", ((-0.30, 0.30), (-0.45, 0.05)), 2, 1, 0.85),
]
R["flat"] = [flatness(bvh, n_, r_, a_, s_, nmin=m_) for n_, r_, a_, s_, m_ in FLAT]
for f in R["flat"]:
    L.log("表面：%s %s" % (f["name"], {k: v for k, v in f.items() if k != "name"}))


# 高さの地図（調べる範囲の確かめ。中央の線と、ボンネットの横の線）
R["profile_center_top"] = []
for y in np.arange(-2.4, 2.45, 0.1):
    m = (np.abs(co[:, 0]) < 0.05) & (np.abs(co[:, 1] - y) < 0.05)
    m2 = (np.abs(co[:, 0] - 0.45) < 0.05) & (np.abs(co[:, 1] - y) < 0.05)
    R["profile_center_top"].append([round(float(y), 1), round(float(co[m, 2].max()), 3) if m.sum() else None, round(float(co[m2, 2].max()), 3) if m2.sum() else None])

# ---------------------------------------------------------------- 軽くした版（Decimate）
src_tris = len(ob.data.polygons)
lite = None
ratio = TRIS / src_tris
for attempt in range(4):
    if lite is not None:
        bpy.data.objects.remove(lite)
    lite = ob.copy(); lite.data = ob.data.copy(); lite.name = "AI_Lite"; lite.data.name = "AI_Lite"
    bpy.context.scene.collection.objects.link(lite)
    md = lite.modifiers.new("dec", 'DECIMATE'); md.decimate_type = 'COLLAPSE'; md.ratio = ratio; md.use_collapse_triangulate = True
    L.apply_modifiers(lite)
    n = len(lite.data.polygons)
    L.log("Decimate：比 %.5f → 三角形 %d" % (ratio, n))
    if abs(n - TRIS) <= TRIS * 0.01:
        break
    ratio *= TRIS / max(1, n)
L.triangulate(lite)
L.smooth_by_angle(lite, SMOOTH)
lite.data.update()
R["decimate_ratio"] = round(ratio, 6)
chk_l = topo_check(lite); chk_l.pop("comp_of_vert")
R["check_lite"] = chk_l
L.log("点検（軽）：三角形 %d、開いた辺 %d、3枚以上 %d、裏返り %d、面積0 %d、かたまり %d" % (chk_l["tris"], chk_l["open_edges"], chk_l["nonmanifold_edges"], chk_l["flipped_edges"], chk_l["zero_area_tris"], chk_l["components"]))
bvh_l = bvh_of(lite)
# 元と軽のずれ（両方向）
co_l = np.array([tuple(v.co) for v in lite.data.vertices])
d_lo = np.array([(bvh.find_nearest(Vector(p))[0] - Vector(p)).length for p in co_l])
d_ol = np.array([(bvh_l.find_nearest(Vector(p))[0] - Vector(p)).length for p in co])
R["lite_vs_orig"] = {"lite_to_orig_mean_cm": round(d_lo.mean() * 100, 3), "lite_to_orig_max_cm": round(d_lo.max() * 100, 2),
                     "orig_to_lite_mean_cm": round(d_ol.mean() * 100, 3), "orig_to_lite_p95_cm": round(np.percentile(d_ol, 95) * 100, 2),
                     "orig_to_lite_max_cm": round(d_ol.max() * 100, 2), "orig_to_lite_over_1cm_pct": round((d_ol > 0.01).mean() * 100, 2),
                     "regions_over_1cm": regions(co, d_ol, 0.01)}
L.log("元と軽のずれ：元→軽 平均 %.3f cm、95%% %.2f cm、最大 %.2f cm" % (d_ol.mean() * 100, np.percentile(d_ol, 95) * 100, d_ol.max() * 100))
pts_l, d_sl = symmetry(lite, bvh_l, 0.0)
R["symmetry_lite"] = {"mean_cm": round(d_sl.mean() * 100, 2), "max_cm": round(d_sl.max() * 100, 2)}
R["flat_lite"] = [flatness(bvh_l, n_, r_, a_, s_, nmin=m_) for n_, r_, a_, s_, m_ in FLAT]
for f in R["flat_lite"]:
    L.log("表面（軽）：%s %s" % (f["name"], {k: v for k, v in f.items() if k != "name"}))

# ---------------------------------------------------------------- 書き出し（材質の枠は 1つ「Gray」。絵なし、UV なし）
for o in (ob, lite):
    if len(o.data.materials) == 0:
        o.data.materials.append(L.ensure_material("Gray"))
    for p in o.data.polygons:
        p.material_index = 0
if "fbx_orig" in A:
    L.export_fbx(A["fbx_orig"], [ob])
if "fbx_lite" in A:
    L.export_fbx(A["fbx_lite"], [lite])
R["fbx"] = {k: os.path.basename(A[k]) for k in ("fbx_orig", "fbx_lite") if k in A}
R["seconds"] = round(time.time() - t0, 1)
if "report" in A:
    L.write_json(A["report"], R)
L.log("終わり %.1f 秒" % R["seconds"])
